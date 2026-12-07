using System.Diagnostics;

namespace LeiMeng.Core;

/// <summary>
/// 直跑 Foxhound 的 victory.exe。
/// Foxhound GUI 每次启动都要「欢迎 → 浏览游戏目录 → 确认」三步，这三步只是在生成
/// %LOCALAPPDATA%\foxhound\prepared.txt 里那串 VICTORY_* 环境变量。
/// 这个类直接把 prepared.txt 的调优 + launcher.ini 的渲染项拼成环境变量，
/// 用 victory.exe run --execute 起游戏，三步全跳过，画质与帧率不变。
/// </summary>
public static class FoxhoundDirect
{
    public static string PreparedPath => Path.Combine(AppPaths.FoxhoundLocalDir, "prepared.txt");

    public static string VictoryExe(AppConfig cfg) => Path.Combine(cfg.FoxhoundDir, "victory.exe");

    public static bool Available(AppConfig cfg) =>
        File.Exists(VictoryExe(cfg)) && File.Exists(PreparedPath);

    /// <summary>读 prepared.txt：一行文本，元数据后面是空格分隔的 VICTORY_KEY=VALUE。</summary>
    public static Dictionary<string, string> ReadPrepared()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (!File.Exists(PreparedPath)) return map;
            var text = File.ReadAllText(PreparedPath);
            foreach (var token in text.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!token.StartsWith("VICTORY_", StringComparison.OrdinalIgnoreCase)) continue;
                int eq = token.IndexOf('=');
                if (eq <= 0 || eq >= token.Length - 1) continue;
                map[token.Substring(0, eq)] = token.Substring(eq + 1);
            }
        }
        catch (Exception ex)
        {
            Logger.Warn(LeiMeng.Core.I18n.T("读 prepared.txt 失败：") + ex.Message);
        }
        return map;
    }

    /// <summary>ini 的 fps 键（title / 30 / 60 / 120 / 1000）→ 帧间隔毫秒，0 = 不限。</summary>
    public static string FrameInterval(string? fps)
    {
        var s = (fps ?? "title").Trim().ToLowerInvariant();
        return s switch
        {
            "30" => "33.333",
            "60" => "16.666",
            "120" => "8.333",
            "144" => "6.944",
            _ => "0"
        };
    }

    /// <summary>prepared.txt 的调优优先，缺的用 launcher.ini 补。</summary>
    static Dictionary<string, string> BuildEnv(AppConfig cfg, FoxhoundSettings fh)
    {
        var env = ReadPrepared();

        void Fill(string key, string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            if (!env.ContainsKey(key)) env[key] = value!;
        }

        var gameDir = Path.GetDirectoryName(fh.GameExe ?? "");
        if (string.IsNullOrEmpty(gameDir)) gameDir = cfg.ResolvedGameDir();
        Fill("VICTORY_GAME_DIR", gameDir);
        // 缓存路径强制覆盖 prepared.txt 的旧值：E:Foxhound 是源码仓库，写进去会被 asset-policy 拒绝启动。
        env["VICTORY_CACHE_DIR"] = string.IsNullOrWhiteSpace(fh.CacheDir) || FoxhoundSettings.InsideRepo(cfg, fh.CacheDir)
            ? FoxhoundSettings.SafeCacheDir(cfg)
            : fh.CacheDir;
        Fill("VICTORY_DATA_DIR", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "victory", "data"));
        Fill("VICTORY_STREAMLINE_DIR", string.IsNullOrWhiteSpace(fh.StreamlineDir) ? Path.Combine(cfg.FoxhoundDir, "streamline") : fh.StreamlineDir);
        Fill("VICTORY_FIDELITYFX_DIR", fh.FidelityFxDir);
        Fill("VICTORY_CONTROLS_FILE", Path.Combine(AppPaths.FoxhoundLocalDir, "controls.txt"));
        Fill("VICTORY_DISPLAY", fh.Resolution);

        var dlss = (fh.Dlss ?? "").Trim().ToLowerInvariant();
        Fill("VICTORY_DLSS", dlss.Length == 0 || dlss == "off" ? "0" : "1");
        Fill("VICTORY_DLSS_MODE", dlss.Length == 0 ? "off" : dlss);

        var fg = (fh.FrameGen ?? "0").Trim();
        bool fgOn = fg.Length > 0 && fg != "0";
        Fill("VICTORY_FRAMEGEN", fgOn ? "1" : "0");
        if (fgOn) Fill("VICTORY_FRAMEGEN_FRAMES", fg);

        Fill("VICTORY_FRAME_INTERVAL_MS", FrameInterval(fh.Fps));

        // v1.9.4 加过、v1.9.5 撤掉的三项（过场人物贴图闪动）：
        //   VICTORY_VRAM_BUDGET_MB —— 卡自己的预算是 7123 MB（日志 "the card's memory: budget 7123 MB"），
        //                             按 ini 的 vram=8 传 8192 会让层以为有 8 GB，超分配后由驱动强制逐出，
        //                             过场里就是「贴图闪一下才对」。不传 = 层自己按卡的预算走。
        //   VICTORY_MAP_THREADS / VICTORY_WIDE_THREADS —— 换页并发，改大以后页在抖动时来回抢。
        // 只保留不影响纹理驻留的两项：提交线程分档（CPU 侧）与间接光强度（画质）。
        Fill("VICTORY_PRIORITY_TIERS", "2,1,0");
        // v1.9.6：撤掉 VICTORY_NATIVE_1440P（强制不按 1440p 走会让场景缩到 0.5 再让 DLSS 重建，
        // 过场镜头切换时重建输入太少，画面会闪）。让层自己按显示器高度决定。
        Fill("VICTORY_AMBIENT", fh.Ambient);

        // v1.10.1：过场人物贴图闪的直接开关。prepared.txt 自带 VICTORY_TEXTURE_NO_WAIT=1（贴图还没上传完就先拿
        // 中性纹理顶上，日志里是 neutral texture in the place of one not there … as its upload waited）与
        // VICTORY_TEXTURE_CATCHUP=0（不追赶已错过的上传）。改成「等上传」+「追赶」，特写镜头不再被灰/低 mip 顶替。
        // 用下标赋值而不是 Fill：这两项 prepared.txt 里已有值，Fill 只补缺，改不动。
        env["VICTORY_TEXTURE_NO_WAIT"] = "0";
        env["VICTORY_TEXTURE_CATCHUP"] = "1";
        // v1.10.2：真正的主开关。prepared.txt 自带 VICTORY_SHOW_AFTER=1 / VICTORY_SHOW_NEW_LATER=1，含义是「贴图
        // 还没上传完时先拿中性灰纹理顶上，上传完成后翻回真图」—— 过场人物皮肤/衣服一闪一糊就是这个。
        // 两个层是同一份上游代码（Darner 侧对应的 DARNER_SHOW_AFTER），昨天的更新把这个移植来的开关默认打开了。
        env["VICTORY_SHOW_AFTER"] = "0";
        env["VICTORY_SHOW_NEW_LATER"] = "0";
        // v1.10.3：闪的真身是「中性纹理」本身。noneutral.rs 的模块注释原话：中性替身是 gray 0x80，
        // 光照后会变白 —— "discussion 4669's one-frame white faces and white-cube bushes"，即人物脸白一帧。
        // DARNER_NO_NEUTRAL 的 2 档：会保留另一张贴图的槽位改成显示它自己的微小副本，而不是别人的图。
        // KEEP_SHOWN=3：槽位继续显示原来那张，并催促它的上传赶在下次取用之前落地。
        env["VICTORY_NO_NEUTRAL"] = "2";
        // 不设 KEEP_SHOWN=3：它会为每次槽位改写催一次上传，实测把帧数从 23 压到 15。
        return env;
    }

    /// <summary>v1.10.0：预热标记（内容 = victory.exe 的长度与修改时间）。Foxhound 换版本后缓存失效，必须重跑。</summary>
    public static string WarmStamp => Path.Combine(AppPaths.FoxhoundLocalDir, "leimeng-warmed.txt");

    /// <summary>v1.10.0：需要预热吗（没预热过，或 victory.exe 换过）。</summary>
    public static bool WarmNeeded(AppConfig cfg)
    {
        var exe = VictoryExe(cfg);
        if (!File.Exists(exe)) return false;
        try
        {
            var fi = new FileInfo(exe);
            var stamp = fi.Length.ToString() + ":" + fi.LastWriteTimeUtc.Ticks.ToString();
            return !File.Exists(WarmStamp) || File.ReadAllText(WarmStamp).Trim() != stamp;
        }
        catch { return true; }
    }

    /// <summary>v1.10.0：Foxhound 界面的「Getting ready」= victory.exe shaders + warm。
    /// 直跑 victory.exe run 会跳过这两步：着色器现翻、管线边玩边编，贴图上传排队时被灰纹理顶替，
    /// 过场人物贴图就闪（victory 日志每秒约 98 次 neutral texture）。
    /// shaders 缓存命中时约 10 秒；warm 首次约 20 分钟（本机 88683 个管线）。</summary>
    public static (bool ok, string message) PreWarm(AppConfig cfg, Action<string>? progress = null, int warmSeconds = 2700)
    {
        var exe = VictoryExe(cfg);
        if (!File.Exists(exe)) return (false, LeiMeng.Core.I18n.T("没找到 victory.exe：") + exe);
        var env = BuildEnv(cfg, FoxhoundSettings.Load());
        Logger.Info(LeiMeng.Core.I18n.T("[预热] 着色器翻译（缓存命中时十几秒）…"));
        var sh = RunTool(exe, "shaders", env, 900,
            progress == null ? null : l => progress(LeiMeng.Core.I18n.T("正在翻译着色器 · ") + l));
        Logger.Info(LeiMeng.Core.I18n.T("[预热] 着色器：") + sh.summary);
        if (!sh.ok) return (false, LeiMeng.Core.I18n.T("着色器翻译没成：") + sh.summary);
        Logger.Info(LeiMeng.Core.I18n.T("[预热] 管线预编译（首次约 20 分钟，进度写在启动日志里）…"));
        var warm = RunTool(exe, "warm", env, warmSeconds,
            progress == null ? null : l => progress(LeiMeng.Core.I18n.T("正在编译管线 · ") + l));
        Logger.Info(LeiMeng.Core.I18n.T("[预热] 管线：") + warm.summary);
        if (warm.ok)
        {
            try
            {
                var fi = new FileInfo(exe);
                File.WriteAllText(WarmStamp, fi.Length.ToString() + ":" + fi.LastWriteTimeUtc.Ticks.ToString());
            }
            catch { }
        }
        return (warm.ok, warm.summary);
    }

    private static (bool ok, string summary) RunTool(string exe, string args, Dictionary<string, string> env, int seconds, Action<string>? progress = null)
    {
        try
        {
            var psi = new ProcessStartInfo(exe, args)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                WorkingDirectory = Path.GetDirectoryName(exe) ?? AppContext.BaseDirectory
            };
            foreach (var kv in env) psi.Environment[kv.Key] = kv.Value;
            using var p = Process.Start(psi);
            if (p == null) return (false, LeiMeng.Core.I18n.T("进程没起来"));
            string last = "";
            p.OutputDataReceived += (_, e) =>
            {
                if (e.Data is { Length: > 0 } line)
                {
                    last = line;
                    if (line.Contains(" of ") || line.Contains("pipelines known") || line.Contains("shaders in the cache"))
                    {
                        Logger.Info(LeiMeng.Core.I18n.T("[预热] ") + line.Trim());
                        progress?.Invoke(line.Trim());
                    }
                }
            };
            p.ErrorDataReceived += (_, e) => { if (e.Data is { Length: > 0 } line) last = line; };
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            if (!p.WaitForExit(seconds * 1000))
            {
                try { p.Kill(true); } catch { }
                return (false, LeiMeng.Core.I18n.T("超时 ") + seconds + LeiMeng.Core.I18n.T(" 秒"));
            }
            return (p.ExitCode == 0, string.IsNullOrEmpty(last) ? LeiMeng.Core.I18n.T("退出码 ") + p.ExitCode : last.Trim());
        }
        catch (Exception ex) { return (false, ex.Message); }
    }

    /// <summary>v1.15.0：直跑时把进程对象留在静态字段里。重定向了 stdout/stderr 之后，Process 一旦被 GC
    /// 就会关掉那两个管，victory 再写日志就堵死在里面（症状：游戏起来几十秒到几分钟后自己消失、日志一行都没有）。
    /// 同时挂 Exited 把退出码记下来。</summary>
    private static Process? _victoryProc;

    public static (bool ok, string message, Process? process) Start(AppConfig cfg, FoxhoundSettings fh)
    {
        var exe = VictoryExe(cfg);
        if (!File.Exists(exe)) return (false, LeiMeng.Core.I18n.T("没找到 Foxhound 的 victory.exe：") + exe, null);

        var gameExe = (!string.IsNullOrWhiteSpace(fh.GameExe) && File.Exists(fh.GameExe))
            ? fh.GameExe
            : Path.Combine(cfg.ResolvedGameDir(), AppPaths.GameExeName);
        if (!File.Exists(gameExe)) return (false, LeiMeng.Core.I18n.T("没找到游戏主程序：") + gameExe, null);

        var env = BuildEnv(cfg, fh);
        try
        {
            var psi = new ProcessStartInfo(exe)
            {
                UseShellExecute = false,
                // v1.15.0：直跑时不再弹黑控制台（用户要求「无需弹出任何界面，直接开始游戏」）。
                // victory 的 --console 输出改成重定向；不把行读掉会把管道写满、游戏卡住，所以下面挂了读行钩子。
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                WorkingDirectory = cfg.FoxhoundDir
            };
            psi.ArgumentList.Add("run");
            psi.ArgumentList.Add(gameExe);
            psi.ArgumentList.Add("--console");
            psi.ArgumentList.Add("series-s");
            psi.ArgumentList.Add("--execute");
            foreach (var kv in env) psi.Environment[kv.Key] = kv.Value;

            var proc = Process.Start(psi);
            _victoryProc = proc;
            if (proc != null)
            {
                try
                {
                    proc.EnableRaisingEvents = true;
                    proc.Exited += (_, _) =>
                    {
                        try { Logger.Warn(LeiMeng.Core.I18n.T("[victory] 进程退出，代码 ") + proc.ExitCode); } catch { }
                    };
                }
                catch { }
                // v1.15.0：把 victory 的控制台行读掉（管道不成堵点）。前 400 行全留在日志里（直跑看不到
                // 它自己的窗口，崩了只能靠这些行定位），之后只留帧率与报错行；stderr 一律记下来。
                int seen = 0;
                proc.OutputDataReceived += (_, e) =>
                {
                    var t = (e.Data ?? "").Trim();
                    if (t.Length == 0) return;
                    seen++;
                    if (seen <= 400 || t.Contains(" fps,") || t.Contains("rror") || t.Contains("device removed"))
                        Logger.Info("[victory] " + t);
                };
                proc.ErrorDataReceived += (_, e) =>
                {
                    var t = (e.Data ?? "").Trim();
                    if (t.Length > 0) Logger.Warn("[victory!] " + t);
                };
                proc.BeginOutputReadLine();
                proc.BeginErrorReadLine();
            }
            // v1.7.5：不注入宿主（实测加载 mod-sdk 会让 victory.exe 的 D3D12 设备被移除、游戏闪退），
            // 内置菜单只在 Darner 层由 Darner 自己从 mods 目录加载。
            Logger.Ok(LeiMeng.Core.I18n.T("直跑 Foxhound victory.exe · 跳过欢迎/选目录/确认 · ") + env.Count + LeiMeng.Core.I18n.T(" 个 VICTORY_* 变量"));
            return (true, LeiMeng.Core.I18n.T("直跑 victory.exe（跳过 Foxhound 界面）· ") + LauncherActions.FusionSummary(fh), proc);
        }
        catch (Exception ex)
        {
            Logger.Error(LeiMeng.Core.I18n.T("直跑 victory.exe 失败：") + ex.Message);
            return (false, LeiMeng.Core.I18n.T("直跑 victory.exe 失败：") + ex.Message, null);
        }
    }
}
