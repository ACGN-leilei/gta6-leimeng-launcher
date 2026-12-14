using System.Diagnostics;

namespace LeiMeng.Core;

public static class LauncherActions
{
    /// <param name="minimize">v1.12.0：只对控制台进程（cmd.exe / darner.exe）用 —— 窗口直接最小化到任务栏，别盖在游戏上。</param>
    /// <param name="hideConsole">v1.14.0：干脆不要控制台窗口（Darner 的加载/日志界面完全不出现，桌面上只剩 Americas 游戏画面）。
    /// 做法是 CreateNoWindow + 重定向 stdout/stderr 后异步读掉 —— 不读会把子进程的管道堵死；Darner 自己的日志照旧写 DARNER_HOME\logs。</param>
    public static (bool ok, string message, Process? process) Start(string exe, string args, string? workDir, IDictionary<string, string>? env = null, bool minimize = false, bool hideConsole = false)
    {
        try
        {
            if (!File.Exists(exe)) return (false, LeiMeng.Core.I18n.T("找不到可执行文件：") + exe, null);
            var psi = new ProcessStartInfo
            {
                FileName = exe,
                Arguments = args,
                WorkingDirectory = workDir ?? Path.GetDirectoryName(exe)!,
                UseShellExecute = false,
                CreateNoWindow = hideConsole
            };
            if (hideConsole)
            {
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
            }
            else if (minimize)
            {
                psi.WindowStyle = ProcessWindowStyle.Minimized;
            }
            if (env != null)
                foreach (var kv in env) psi.Environment[kv.Key] = kv.Value;

            var p = Process.Start(psi);
            if (hideConsole && p != null)
            {
                // v1.14.0：重定向后必须异步读掉，否则管道缓冲满了 Darner 会写阻塞、卡在加载界面。
                try
                {
                    p.OutputDataReceived += (_, _) => { };
                    p.ErrorDataReceived += (_, _) => { };
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                }
                catch (Exception ex)
                {
                    Logger.Warn(LeiMeng.Core.I18n.T("隐藏控制台后接管输出失败（不影响游戏）：") + ex.Message);
                }
            }
            return (true, LeiMeng.Core.I18n.F("已启动 {0}", (Path.GetFileName(exe))) + (string.IsNullOrWhiteSpace(args) ? "" : " " + args), p);
        }
        catch (Exception ex)
        {
            return (false, LeiMeng.Core.I18n.T("启动失败：") + ex.Message, null);
        }
    }

    public static (bool ok, string message, Process? process) StartFoxhound(AppConfig cfg)
    {
        var exe = Path.Combine(cfg.FoxhoundDir, "Foxhound.exe");
        ModInjector.DisarmForFoxhound(LeiMeng.Core.I18n.T("Foxhound 层"));
        // v1.14.0：先把 launcher.ini 的 game_dir 写成真实路径（Foxhound 自己写的那行会丢一个反斜杠），
        // 它就不再弹「欢迎 / 浏览游戏目录」；下面 FoxhoundAutoStart 再替用户点「开始游戏」。
        FoxhoundSettings.EnsureGameDir(cfg.ResolvedGameDir());
        // v1.24.0：进层前先把「通用存档库」合并进来（各层 + 通用库取最新一份），换层不掉进度
        SaveManager.SyncAll(cfg);
        var res = Start(exe, "", cfg.FoxhoundDir);
        if (res.ok) { FoxhoundAutoStart.Start(cfg); ImeGuard.Start(cfg); ModInjector.Start(cfg); PlayTime.Begin("Foxhound"); }
        return res;
    }

    public static (bool ok, string message, Process? process) StartVictory(AppConfig cfg, string args)
    {
        var exe = Path.Combine(cfg.VictoryDir, "target", "release", "victory.exe");
        if (!File.Exists(exe)) exe = Path.Combine(cfg.VictoryDir, "victory.exe");
        var env = new Dictionary<string, string>
        {
            ["VICTORY_HOME"] = cfg.VictoryHome
        };
        return Start(exe, args, Path.GetDirectoryName(exe), env);
    }

    public static (bool ok, string message, Process? process) StartGameDirect(AppConfig cfg)
    {
        var game = cfg.ResolvedGameDir();
        if (!GameLocator.LooksLikeGame(game)) return (false, LeiMeng.Core.I18n.T("游戏目录未识别"), null);
        return Start(Path.Combine(game, AppPaths.GameExeName), "", game);
    }

    public static (bool ok, string message, Process? process) StartDarner(AppConfig cfg, string args)
    {
        var exe = DarnerExe(cfg);
        // v1.8.9：darner 的命令必须是 play "<游戏 exe>" + 原参数，否则进程起来就退（Darner 自己会报 no game_scarlett_master.exe）
        var gameExe = Path.Combine(cfg.ResolvedGameDir(), AppPaths.GameExeName);
        var full = (args ?? "").Contains("play ") ? args! : ("play \"" + gameExe + "\" " + (args ?? "")).TrimEnd();
        // v1.8.9：Darner 的鼠标键盘补丁读的是 settings（不是环境变量），必须用 --set 打开，否则鼠标控不了视角
        if (cfg.DarnerMnk && !full.Contains("DARNER_MNK")) full += " --set DARNER_MNK=1";
        // v1.9.3：Darner 默认不开帧生成，Foxhound 那边是 6x —— 参数里没写就补上，否则帧数只有渲染帧
        if (!full.Contains("--framegen") && cfg.DarnerFramegen >= 2) full += " --framegen " + cfg.DarnerFramegen;
        // v1.14.0：显存预算每次强制补上 —— 界面「保存参数」会把 DarnerArgs 整条重写，手工加的参数会丢
        // v1.23.1：默认不再补（cfg.DarnerVramMb 默认 0）。手传 6144 会把贴图 park 线压到 5529 MB，
        //   8 GB 卡上贴图常态 4 GB，等于提前把贴图踢出去 → 开船 / 换场景时黑闪；不传则由 darner 自己算余量。
        if (!full.Contains("DARNER_VRAM_BUDGET_MB") && cfg.DarnerVramMb > 0) full += " --set DARNER_VRAM_BUDGET_MB=" + cfg.DarnerVramMb;
        var env = new Dictionary<string, string>
        {
            ["DARNER_HOME"] = cfg.DarnerHome,
            ["DARNER_GAME_DIR"] = cfg.ResolvedGameDir(),
            ["DARNER_STREAMLINE_DIR"] = Path.Combine(cfg.DarnerHome, "nvidia-sdk", "Streamline", "bin", "x64"),
            // v1.8.9：Darner 自带的键鼠补丁（ItsMK1），开了鼠标才能控视角、光标不会再跑出窗口
            ["DARNER_MNK"] = cfg.DarnerMnk ? "1" : "0"
        };
        ModInjector.Configure(cfg.DarnerHome);
        ModInjector.ArmForDarner();
        // v1.20.1：上一把要是崩在 0x887A0006 / 管线库报 0x80070057，先把坏库丢开，别让它接着把 GPU 拖死
        DarnerGuard.Repair(cfg);
        // v1.21.0：v1.15.0 导入 PS5 存档留下的 PPSA 容器会让游戏读档报「无法加载」、之后再也存不上，先挪走
        DarnerGuard.CleanForeignSaves(cfg);
        // v1.23.0：TdrDelay 太小 → GPU 提交超时被驱动复位，游戏直接 device removed 闪退
        // v1.23.5：实测存档那一下卡了 63.9 秒，60 秒的线差 3.9 秒就把整个进度判死 → 自动提到 120 秒
        DarnerGuard.EnsureTdr();
        // v1.24.0：进层前先把「通用存档库」合并进来（各层 + 通用库取最新一份），换层不掉进度
        SaveManager.SyncAll(cfg);
        // v1.12.0：darner.exe 的日志窗口直接最小化到任务栏
        // v1.14.0：控制台窗口完全不出现，桌面只剩 Americas 游戏画面
        var dan = Start(exe, full, Path.GetDirectoryName(exe), env, false, true);
        if (dan.ok) { ImeGuard.Start(cfg); ModInjector.Start(cfg); PlayTime.Begin("Darner"); }
        return dan;
    }

    public static string DarnerExe(AppConfig cfg)
    {
        var exe = Path.Combine(cfg.DarnerDir, "darner.exe");
        if (File.Exists(exe)) return exe;
        var alt = Path.Combine(cfg.DarnerDir, "target", "release", "darner.exe");
        return File.Exists(alt) ? alt : exe;
    }

    public static string VictoryExe(AppConfig cfg)
    {
        var exe = Path.Combine(cfg.VictoryDir, "target", "release", "victory.exe");
        return File.Exists(exe) ? exe : Path.Combine(cfg.VictoryDir, "victory.exe");
    }

    // ---------------- ReVIctory ----------------

    public static string RevictoryExe(AppConfig cfg)
    {
        var exe = Path.Combine(cfg.RevictoryDir, "target", "release", "victory.exe");
        return File.Exists(exe) ? exe : Path.Combine(cfg.RevictoryDir, "victory.exe");
    }

    /// <summary>ReVIctory 的 play / shaders / warm 是 Start-ReVIctory.cmd 的封装，胜利体本身只认 run。</summary>
    public static string RevictoryCmd(AppConfig cfg)
    {
        var cmd = Path.Combine(cfg.RevictoryDir, "Start-ReVIctory.cmd");
        return File.Exists(cmd) ? cmd : "";
    }

    public static (bool ok, string message, Process? process) StartRevictory(AppConfig cfg, string args, string? extraStreamline = null)
    {
        ModInjector.DisarmForFoxhound(LeiMeng.Core.I18n.T("ReVIctory 层"));
        // v1.24.0：进层前先把「通用存档库」合并进来（各层 + 通用库取最新一份），换层不掉进度
        SaveManager.SyncAll(cfg);
        var env = new Dictionary<string, string>
        {
            ["VICTORY_HOME"] = cfg.RevictoryHome,
            ["VICTORY_GAME_DIR"] = cfg.ResolvedGameDir(),
            ["VICTORY_CACHE_DIR"] = Path.Combine(cfg.RevictoryHome, "cache"),
            ["VICTORY_DATA_DIR"] = Path.Combine(cfg.RevictoryHome, "data"),
            ["VICTORY_CONFIG"] = Path.Combine(cfg.RevictoryDir, "victory.toml")
        };
        if (!string.IsNullOrWhiteSpace(extraStreamline)) env["VICTORY_STREAMLINE_DIR"] = extraStreamline;

        // victory.exe 只认 run/shaders/warm 等子命令；-Fsr3 / -FrameGen 这些参数由 scripts\play.ps1 翻译。
        var cmd = RevictoryCmd(cfg);
        if (cmd.Length > 0)
        {
            var q = (char)34;
            var line = "/c " + q + cmd + q + " play" + (string.IsNullOrWhiteSpace(args) ? "" : " " + args);
            // v1.12.0：ReVIctory 走 .cmd，cmd 窗口最小化到任务栏
            var res = Start(Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe", line, cfg.RevictoryDir, env, true);
            if (res.ok) { ImeGuard.Start(cfg); ModInjector.Start(cfg); PlayTime.Begin("ReVIctory"); }
            return (res.ok, res.ok ? LeiMeng.Core.I18n.T("已启动 ReVIctory（Start-ReVIctory.cmd play ") + args + "）" : res.message, res.process);
        }

        var exe = RevictoryExe(cfg);
        var runArgs = "run --execute \"" + Path.Combine(cfg.ResolvedGameDir(), AppPaths.GameExeName) + "\" --console series-x";
        var r2 = Start(exe, runArgs, Path.GetDirectoryName(exe), env);
        if (r2.ok) { ImeGuard.Start(cfg); ModInjector.Start(cfg); PlayTime.Begin("ReVIctory"); }
        return (r2.ok, r2.ok ? LeiMeng.Core.I18n.T("已启动 ReVIctory（victory.exe run --execute）") : r2.message, r2.process);
    }

    /// <summary>ReVIctory 的 -Fsr3 / -FrameGen 要 AMD FidelityFX SDK 的 DLL；缺了会以退出码 1 秒退，必须先问一声。</summary>
    public static bool FsrAvailable(AppConfig cfg)
    {
        var dir = Path.Combine(cfg.RevictoryHome, "fidelityfx-2.4.0");
        return File.Exists(Path.Combine(dir, "amd_fidelityfx_upscaler_dx12.dll"));
    }

    /// <summary>Streamline（DLSS 的 NVIDIA SDK）目录是否就位：Foxhound 目录下 streamline\*.dll。</summary>
    public static bool StreamlineReady(AppConfig cfg)
    {
        try
        {
            var dir = Path.Combine(cfg.FoxhoundDir, "streamline");
            return Directory.Exists(dir) && Directory.GetFiles(dir, "*.dll", SearchOption.AllDirectories).Length > 0;
        }
        catch { return false; }
    }

    /// <summary>
    /// 融合层由 Foxhound 执行，不是 ReVIctory。
    /// 实测：ReVIctory 的 victory.exe 是另一支可执行体，既没有 title profile（bcpack-tables 纹理表，
    /// 人物皮肤靠它解包）也没有着色器翻译 / 管线预热缓存 → 皮肤不加载、帧率反而更低；
    /// Foxhound 的 victory.exe 两者都有，而且自带 DLSS / FSR / 帧生成。
    /// 所以这里先把 launcher.ini 的渲染项补齐到本机最优，再交给 Foxhound.exe（它会先跑「Getting ready」预热）。
    /// </summary>
    public static (bool ok, string message, Process? process) StartFusion(AppConfig cfg)
    {
        var fh = FoxhoundSettings.Load();
        bool changed = fh.Repair(cfg);

        if (string.IsNullOrWhiteSpace(fh.GameExe) || !File.Exists(fh.GameExe))
        {
            var exe = Path.Combine(cfg.ResolvedGameDir(), AppPaths.GameExeName);
            if (File.Exists(exe)) { fh.GameExe = exe; changed = true; }
        }
        if (AutoBoot.HasRtx && StreamlineReady(cfg) &&
            fh.Dlss.Equals("off", StringComparison.OrdinalIgnoreCase))
        {
            fh.Dlss = "performance";
            changed = true;
        }
        if (changed)
        {
            try { fh.Save(); }
            catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("写 Foxhound launcher.ini 失败：") + ex.Message); }
        }

        // v1.7.6：直跑 victory.exe 前先把 mod 宿主暂存成 .off —— 它会自己扫 mods 目录加载，加载即闪退
        ModInjector.DisarmForFoxhound(LeiMeng.Core.I18n.T("Foxhound 层"));

        // v1.15.0：预热挪到界面层 —— Pages/LaunchPage.RunWarmupIfNeeded 先弹「正在翻译程序的着色器」进度板，
        // 跑完 FoxhoundDirect.PreWarm 才走到这里。这里不再重复预热（否则会等两遍）。

        // v1.6.7：默认直跑 victory.exe，跳过 Foxhound 的「欢迎 → 浏览游戏目录 → 确认」三步
        if (cfg.DirectLaunch && FoxhoundDirect.Available(cfg))
        {
            var direct = FoxhoundDirect.Start(cfg, fh);
            if (direct.ok)
            {
                Logger.Info(LeiMeng.Core.I18n.T("直跑没有 Foxhound 的「正在准备」进度条：管线编译在后台跑，游戏窗口会空白 12–16 分钟（和走界面时的编译是同一件事，CPU 一直满载），编完画面自动出现；这段不想等就在「启动行为」里关掉直跑，改走界面点「跳过：边玩边编译」"));
                ImeGuard.Start(cfg);
                ModInjector.Start(cfg);
                PlayTime.Begin("Foxhound");
                return direct;
            }
            Logger.Warn(LeiMeng.Core.I18n.T("直跑 victory.exe 没成，回退 Foxhound 界面：") + direct.message);
        }

        var res = StartFoxhound(cfg);
        var note = FusionSummary(fh);
        return (res.ok,
            res.ok ? "Foxhound 执行（title profile + 着色器预热）· " + note : res.message,
            res.process);
    }

    /// <summary>融合层实际生效的渲染开关摘要（全部读自 launcher.ini）。</summary>
    public static string FusionSummary(FoxhoundSettings fh)
    {
        var parts = new List<string>();
        var dlss = (fh.Dlss ?? "").Trim().ToLowerInvariant();
        parts.Add(dlss.Length == 0 || dlss == "off" ? LeiMeng.Core.I18n.T("超分 关") : "DLSS " + dlss);
        var fg = (fh.FrameGen ?? "0").Trim();
        parts.Add(fg.Length == 0 || fg == "0" ? LeiMeng.Core.I18n.T("帧生成 关") : LeiMeng.Core.I18n.T("帧生成 ") + fg + "x");
        var tex = (fh.Textures ?? "auto").Trim();
        parts.Add(tex.Equals("auto", StringComparison.OrdinalIgnoreCase) ? LeiMeng.Core.I18n.T("纹理 自动") : LeiMeng.Core.I18n.T("纹理 ") + tex);
        return string.Join(" · ", parts);
    }

    // ---------------- larp（v1.27.0：第四层，gamingwithhomie/larp）----------------

    /// <summary>larp 的程序位置：bin\larp.exe（旁边有 launch.ps1 与 configure.cmd）。</summary>
    public static string LarpExe(AppConfig cfg) => Path.Combine(cfg.LarpDir, "bin", "larp.exe");

    /// <summary>v1.31.0：自定义层（layers.json）—— 直接起它自己的 exe，工作目录设成它的安装目录。</summary>
    public static (bool ok, string message, Process? process) StartCustom(string exe, string workDir, string name = "")
    {
        if (string.IsNullOrWhiteSpace(exe) || !File.Exists(exe))
            return (false, LeiMeng.Core.I18n.T("找不到可执行文件：") + exe, null);
        try
        {
            var psi = new ProcessStartInfo { FileName = exe, UseShellExecute = true };
            if (Directory.Exists(workDir)) psi.WorkingDirectory = workDir;
            var proc = Process.Start(psi);
            return (true, (name.Length > 0 ? name : Path.GetFileNameWithoutExtension(exe)) + LeiMeng.Core.I18n.T(" 已启动 · ") + exe, proc);
        }
        catch (Exception ex)
        {
            return (false, LeiMeng.Core.I18n.T("启动失败：") + ex.Message, null);
        }
    }

    public static string LarpLogPath(AppConfig cfg) => Path.Combine(LarpHome(cfg), "logs", "play.log");

    /// <summary>v1.34.8：数据目录（data\ cache\ logs\）所在的家目录。</summary>
    private static string LarpHome(AppConfig cfg)
    {
        var h = ResolveHome(cfg.LarpHome, cfg.LarpDir, AppPaths.LayerDir("Larp"));
        if (h.Length > 0 && !string.Equals(h, cfg.LarpHome, StringComparison.OrdinalIgnoreCase))
        {
            Logger.Warn(LeiMeng.Core.I18n.F("[larp] 数据目录 {0} 的盘不在了，改用 {1}", cfg.LarpHome ?? "", h));
            cfg.LarpHome = h;
            try { cfg.Save(); } catch { }
        }
        return h;
    }

    /// <summary>
    /// v1.34.8（玩家反馈 m38202「兼容层安装目录选择后还是启动失败」）：玩家把「安装位置」改到别的盘之后，
    /// 数据目录仍是配置里那个老默认值（E:\Vodka / E:\Larp）。一旦那个盘或那个目录不在了，
    /// 建 data\ cache\ logs 会抛 DirectoryNotFoundException，启动直接失败 ——
    /// 玩家看到的就是「Could not find a part of the path 'E:\Vodka\logs\play.log'」。
    /// 这里统一裁决：目录已经在就用它；它的盘都不在就跟着安装目录走。
    /// </summary>
    private static string ResolveHome(string? home, string? installDir, string fallback)
    {
        var h = (home ?? "").Trim();
        var d = (installDir ?? "").Trim();
        if (h.Length > 0 && Directory.Exists(h)) return h;     // 数据目录已经在，尊重它（存档在里面）
        // 玩家把这一层整个搬到新目录时，data\ 也跟着搬过去了 —— 这时明确跟安装目录走
        if (d.Length > 0 && Directory.Exists(Path.Combine(d, "data"))) return d;
        if (h.Length > 0 && VolumeAlive(h)) return h;          // 盘在、目录还没建 —— 首装就是这种
        if (d.Length > 0 && (Directory.Exists(d) || VolumeAlive(d))) return d;   // home 的盘没了 → 跟安装目录
        if (fallback.Length > 0 && VolumeAlive(fallback)) return fallback;
        // 连安装目录的盘都没了：落到启动器自己目录下，至少能起来（日志与缓存有地方写）
        var name = Path.GetFileName(h.Length > 0 ? h : d);
        if (name.Length == 0) name = "Layer";
        return Path.Combine(AppPaths.BaseDir, "layers", name);
    }

    /// <summary>这一层所在的盘还在不在（不要求目录已存在 —— 首装时 data\ 还没建出来）。</summary>
    private static bool VolumeAlive(string path)
    {
        try
        {
            var root = Path.GetPathRoot(path);
            return !string.IsNullOrEmpty(root) && Directory.Exists(root);
        }
        catch { return false; }
    }

    /// <summary>
    /// v1.34.8：玩家在「安装位置」里换了目录 —— 如果这一层的数据目录（home）在另一块已经不在的盘上，
    /// 顺手把它也搬到新目录，免得下次启动又因为建不出 data\ 失败。返回一句给界面用的说明（不用改则空）。
    /// </summary>
    public static string AdoptInstallDir(AppConfig cfg, string layer, string dir)
    {
        if (string.IsNullOrWhiteSpace(dir)) return "";
        var isVodka = string.Equals(layer, "Vodka", StringComparison.OrdinalIgnoreCase);
        var isLarp = string.Equals(layer, "Larp", StringComparison.OrdinalIgnoreCase);
        if (!isVodka && !isLarp) return "";
        var home = (isVodka ? cfg.VodkaHome : cfg.LarpHome) ?? "";
        if (home.Length > 0 && Directory.Exists(home)) return "";
        if (home.Length > 0 && VolumeAlive(home)) return "";
        if (isVodka) cfg.VodkaHome = dir; else cfg.LarpHome = dir;
        cfg.Save();
        var msg = LeiMeng.Core.I18n.F("数据目录也改到 {0}（原来那个盘不在了）", dir);
        Logger.Info("[" + layer + "] " + msg);
        return msg;
    }

    // ---------------- vodka（v1.33.12：第五层，skuza-oss/vodka —— larp 的 skuza 分支）----------------

    /// <summary>vodka 的 runner：vodka.exe（命令行 run "&lt;游戏 exe&gt;" --execute [--console series-s]）。</summary>
    public static string VodkaExe(AppConfig cfg) => Path.Combine(cfg.VodkaDir, "vodka.exe");

    /// <summary>vodka 自带的 Tauri 启动器 —— 管设置与 9 项运行时校验，真正跑游戏还是 vodka.exe。</summary>
    public static string VodkaLauncherExe(AppConfig cfg) => Path.Combine(cfg.VodkaDir, "vodka-launcher.exe");

    private static string VodkaHome(AppConfig cfg)
    {
        var h = ResolveHome(cfg.VodkaHome, cfg.VodkaDir, AppPaths.LayerDir("Vodka"));
        if (h.Length > 0 && !string.Equals(h, cfg.VodkaHome, StringComparison.OrdinalIgnoreCase))
        {
            // v1.34.8：老配置指着一块不存在的盘 —— 落成实际能用的目录，存档页 / 数据目录按钮都跟着对
            Logger.Warn(LeiMeng.Core.I18n.F("[vodka] 数据目录 {0} 的盘不在了，改用 {1}", cfg.VodkaHome ?? "", h));
            cfg.VodkaHome = h;
            try { cfg.Save(); } catch { }
        }
        return h;
    }
    public static string VodkaDataDir(AppConfig cfg) => Path.Combine(VodkaHome(cfg), "data");
    public static string VodkaCacheDir(AppConfig cfg) => Path.Combine(VodkaHome(cfg), "cache");
    public static string VodkaLogPath(AppConfig cfg) => Path.Combine(VodkaHome(cfg), "logs", "play.log");

    public static string VodkaArgs(AppConfig cfg)
    {
        var title = Path.Combine(cfg.ResolvedGameDir(), AppPaths.GameExeName);
        var parts = new List<string> { "run", "\"" + title + "\"", "--execute" };
        if (cfg.VodkaSeriesS) { parts.Add("--console"); parts.Add("series-s"); }
        // v1.33.8（用户 m34287）：跳过开场动画是「给游戏」的参数，必须放在 -- 之后；
        // 之前只拼 --execute --console，vodka 启动器里勾的「跳过开场动画」根本传不进来，
        // 所以进游戏照播开场。语法见 vodka README：run <EXE> --execute --console series-s -- <TITLE_ARGS>
        if (!cfg.LarpIntro)
        {
            parts.Add("--");
            parts.Add("-skipToIIS");
        }
        return string.Join(" ", parts);
    }

    /// <summary>vodka 认的是 LARP_* 环境变量（同源分支）：缓存、数据、DLSS / Streamline / MFG / FSR 路径。
    /// 继承来的旧值一律先清掉，否则外面残留的 larp 路径会顶掉本层设定。</summary>
    private static void ApplyVodkaEnv(AppConfig cfg, ProcessStartInfo psi)
    {
        foreach (var key in psi.Environment.Keys.ToList())
            if (key.StartsWith("LARP_", StringComparison.OrdinalIgnoreCase)) psi.Environment.Remove(key);
        // v1.33.8（用户 m35032）：雷萌桥菜单（宿主 dll）的呼出键统一 F3，Vodka 的 Kerosene 让到 F4
        psi.Environment["LEIMENG_MENU_KEY"] = "F3";
        // v1.33.8（用户 m35159）：Vodka 层宿主是独立分层窗口，菜单收起时不要留任何字（左下角小框很丑）
        psi.Environment["LEIMENG_HIDE_IDLE_TEXT"] = "1";
        psi.Environment["LARP_CACHE_DIR"] = VodkaCacheDir(cfg);
        psi.Environment["LARP_DATA_DIR"] = VodkaDataDir(cfg);
        var dlss = Path.Combine(cfg.VodkaDir, "dlss");
        if (Directory.Exists(dlss)) psi.Environment["LARP_DLSS_PATH"] = dlss;
        var sl = Path.Combine(cfg.VodkaDir, "streamline");
        if (Directory.Exists(sl)) psi.Environment["LARP_STREAMLINE_DIR"] = sl;
        var mfg = Path.Combine(cfg.VodkaDir, "mfg", "MFGUnlocker.dll");
        if (File.Exists(mfg)) psi.Environment["LARP_MFG_UNLOCKER"] = mfg;
        var fsr = Path.Combine(cfg.VodkaDir, "fsr");
        if (Directory.Exists(fsr)) psi.Environment["LARP_FSR_PATH"] = fsr;
        LarpGpuDiag.ApplyEnv(psi);
    }

    /// <summary>v1.34.1（用户 m36377）：着色器堆自检 —— 没设到 2048 就提权设一次（larp.exe 与 vodka.exe 一起写）。
    /// 证据：Vodka 用驱动默认 512 MiB 玩 10 多分钟崩，larp 用 1024 MiB 玩 30 多分钟崩，都是 0x887A0005 Device Removed。</summary>
    private static void EnsureShaderHeap(AppConfig cfg, string layer)
    {
        try
        {
            var (ok, _) = LarpGuard.Query(cfg);
            if (ok)
            {
                Logger.Info("[" + layer + "] " + LeiMeng.Core.I18n.T("着色器堆已就位（") + LarpGuard.HeapMb + " MiB · larp + vodka)");
                return;
            }
            var r = LarpGuard.Ensure(cfg);
            Logger.Write((r.ok ? "✓ " : "× ") + "[" + layer + "] " + r.message);
        }
        catch (Exception ex) { Logger.Warn("[" + layer + "] " + LeiMeng.Core.I18n.T("着色器堆自检失败：") + ex.Message); }
    }

    /// <summary>v1.33.12：启动 vodka。流程照 StartLarp —— 已经在跑就不起第二个、装修改器、同步存档、
    /// 键位以 larp 为准（先刷 larp 的 controls.ini，再换算成 vodka 的 bindings.ini）、环境变量与日志全在启动器里管。</summary>
    public static (bool ok, string message, Process? process) StartVodka(AppConfig cfg)
    {
        var exe = VodkaExe(cfg);
        // v1.33.8（用户 m33677 第 4 条）：先自愈。配置里的 vodka 目录指错（或盘符路径丢了根反斜杠，
        // 变成 E:Vodka 这种相对路径）时，按「配置的 home → E:\Vodka → 其他常见位置」找一遍，
        // 找到就写回配置再启动 —— 否则只会弹一句「没找到 vodka.exe」然后什么都没有。
        if (!File.Exists(exe))
        {
            foreach (var d in new[] { cfg.VodkaHome, cfg.VodkaDir, AppPaths.LayerDir("Vodka"), @"D:\Vodka", @"C:\Vodka" })
            {
                if (string.IsNullOrWhiteSpace(d)) continue;
                var cand = Path.Combine(d, "vodka.exe");
                if (!File.Exists(cand)) continue;
                Logger.Ok(LeiMeng.Core.I18n.T("vodka 目录按配置找不到，改用 ") + d);
                cfg.VodkaDir = d;
                if (string.IsNullOrWhiteSpace(cfg.VodkaHome) || !Directory.Exists(Path.Combine(cfg.VodkaHome, "data")))
                    cfg.VodkaHome = d;
                cfg.Save();
                exe = cand;
                break;
            }
        }
        if (!File.Exists(exe))
        {
            // 兜底：vodka.exe 真的不在，但原生启动器在 —— 直接把启动器打开（等同「绑定原生启动器的开始游戏」），
            // 启动器自己会用同一套 LARP_* 环境变量去拉游戏。
            var launcherExe = VodkaLauncherExe(cfg);
            if (File.Exists(launcherExe))
            {
                var (lok, lmsg, lp) = StartVodkaLauncher(cfg);
                return (lok, lok
                    ? LeiMeng.Core.I18n.T("没找到 vodka.exe，已打开 vodka 原生启动器 · 在「开始游戏」页点一下就行")
                    : lmsg, lp);
            }
            return (false, LeiMeng.Core.I18n.T("没找到 vodka.exe：") + exe, null);
        }

        var already = Process.GetProcessesByName("vodka");
        if (already.Length > 0)
            return (false, LeiMeng.Core.I18n.T("vodka 已经在跑（PID ") + already[0].Id +
                   LeiMeng.Core.I18n.T("）· 先关掉再启动：两个实例会把 GPU 分掉"), null);

        // v1.34.1（用户 m36377）：Vodka 层从来没设过着色器堆 —— 驱动默认 512 MiB，玩 10 多分钟就
        // 0x887A0005 Device Removed。抬到 2048（larp.exe 与 vodka.exe 一起写，提权一次）。
        EnsureShaderHeap(cfg, "vodka");

        var trainerDir = string.IsNullOrWhiteSpace(cfg.VodkaDir) ? VodkaHome(cfg) : cfg.VodkaDir;
        // v1.33.8（用户 m34848）：雷萌桥菜单按 F4 没反应 —— 真因是这一层压根没装过宿主。
        // 以前 cfg.LarpTrainer 为 false 时这里反而调 RemoveFromLarp 把宿主删掉，所以「按 F4」根本没有菜单。
        // 现在启动这一层时总是幂等部署宿主（宿主 dll 读 LEIMENG_MENU_KEY，启动器写 F3）。
        {
            // Vodka 层必须走外部窗口模式：宿主 hook D3D12 会让这台机器的设备移除（0x887A0005 / 0x887A002B）
            var (tok, tmsg) = ModInjector.DeployToLarp(trainerDir, externalWindow: true);
            Logger.Write((tok ? "✓ " : "× ") + "[vodka] " + tmsg);
        }

        SaveManager.SyncAll(cfg);

        InputMap.LarpDir = string.IsNullOrWhiteSpace(cfg.LarpDir) ? cfg.LarpHome : cfg.LarpDir;
        InputMap.VodkaDir = string.IsNullOrWhiteSpace(cfg.VodkaDir) ? VodkaHome(cfg) : cfg.VodkaDir;
        var (controlsOk, controlsMsg) = InputMap.EnsureLarpControls(InputMap.LarpDir);
        if (controlsOk) Logger.Info("[vodka] " + controlsMsg); else Logger.Warn("[vodka] " + controlsMsg);
        try
        {
            var (lok, lmsg) = InputMap.Load().ExportLarp();
            if (lok) Logger.Info("[vodka] larp 键位 · " + lmsg); else Logger.Warn("[vodka] larp 键位 · " + lmsg);
        }
        catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("[vodka] 同步 larp 键位失败：") + ex.Message); }
        try
        {
            var (vok, vmsg) = VodkaKeys.SyncFromLarp(cfg);
            if (vok) Logger.Info("[vodka] " + vmsg); else Logger.Warn("[vodka] " + vmsg);
        }
        catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("[vodka] 换算 vodka 键位失败：") + ex.Message); }

        // v1.33.8（用户 m35032）：Vodka 层的雷萌桥菜单占了 F3，Kerosene 让到 F4。
        // 每次启动前把 ini 的 menu_key 从 auto（或上一版写进去的 F3）落成 F4；玩家手改成别的键则不动。
        try
        {
            var km = KeroseneTool.EnsureVodkaMenuKey(cfg);
            if (km.Length > 0) Logger.Info("[vodka] " + km);
        }
        catch (Exception ex) { Logger.Warn("[vodka] 检查 Kerosene 菜单键失败：" + ex.Message); }

        DarnerGuard.EnsureTdr();

        try
        {
            Directory.CreateDirectory(VodkaHome(cfg));
            Directory.CreateDirectory(VodkaCacheDir(cfg));
            Directory.CreateDirectory(VodkaDataDir(cfg));
            var logs = Path.GetDirectoryName(VodkaLogPath(cfg));
            if (!string.IsNullOrEmpty(logs)) Directory.CreateDirectory(logs);
        }
        catch (Exception ex)
        {
            // v1.34.8（玩家 m38202）：数据目录那块的盘没了 —— 把 home 落到安装目录再试一次
            Logger.Warn(LeiMeng.Core.I18n.T("建 vodka 数据目录失败：") + ex.Message);
            var fallbackDir = (cfg.VodkaDir ?? "").Trim();
            if (fallbackDir.Length > 0 && (Directory.Exists(fallbackDir) || VolumeAlive(fallbackDir)))
            {
                cfg.VodkaHome = fallbackDir;
                try { cfg.Save(); } catch { }
                Logger.Info(LeiMeng.Core.I18n.T("[vodka] 数据目录改到安装目录：") + fallbackDir);
                try
                {
                    Directory.CreateDirectory(VodkaCacheDir(cfg));
                    Directory.CreateDirectory(VodkaDataDir(cfg));
                    var logs2 = Path.GetDirectoryName(VodkaLogPath(cfg));
                    if (!string.IsNullOrEmpty(logs2)) Directory.CreateDirectory(logs2);
                }
                catch (Exception ex2) { Logger.Warn(LeiMeng.Core.I18n.T("仍旧建不出 vodka 数据目录：") + ex2.Message); }
            }
        }

        var psi = new ProcessStartInfo
        {
            FileName = exe,
            Arguments = VodkaArgs(cfg),
            WorkingDirectory = VodkaHome(cfg),
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        ApplyVodkaEnv(cfg, psi);

        StreamWriter? sw = null;
        try { sw = new StreamWriter(VodkaLogPath(cfg), false, new System.Text.UTF8Encoding(false)) { AutoFlush = true }; }
        catch (Exception ex)
        {
            // v1.34.8：日志文件写不了不该拦着启动 —— 游戏照跑，只是这一局没有 play.log
            Logger.Warn(LeiMeng.Core.I18n.T("vodka 的日志文件写不了（照样启动）：") + ex.Message);
        }
        var logW = sw;
        try
        {
            var p = new Process { StartInfo = psi, EnableRaisingEvents = true };
            p.OutputDataReceived += (_, e) => { if (e.Data != null) { try { logW?.WriteLine(e.Data); } catch { } } };
            p.ErrorDataReceived += (_, e) => { if (e.Data != null) { try { logW?.WriteLine(e.Data); } catch { } } };
            p.Exited += (_, _) => { try { logW?.Flush(); logW?.Dispose(); } catch { } try { SaveShot.Commit(cfg); } catch { } };
            if (!p.Start()) return (false, LeiMeng.Core.I18n.T("vodka.exe 起不来（Start 返回 false）"), null);
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            ImeGuard.Start(cfg);
            PlayTime.Begin("vodka");
            SaveShot.Watch(p);
            return (true, LeiMeng.Core.I18n.T("已启动 vodka（") + (cfg.VodkaSeriesS ? "Series S" : "Series X") +
                   LeiMeng.Core.I18n.T("）· 日志 ") + VodkaLogPath(cfg), p);
        }
        catch (Exception ex)
        {
            return (false, LeiMeng.Core.I18n.T("启动 vodka 失败：") + ex.Message, null);
        }
    }

    /// <summary>只打开 vodka 自带的启动器（PC Setup / Runtimes / Settings 都在它里面）。</summary>
    public static (bool ok, string message, Process? process) StartVodkaLauncher(AppConfig cfg)
    {
        var exe = VodkaLauncherExe(cfg);
        if (!File.Exists(exe)) return (false, LeiMeng.Core.I18n.T("没找到 vodka-launcher.exe：") + exe, null);
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = exe,
                UseShellExecute = false,
                WorkingDirectory = VodkaHome(cfg)
            };
            // 启动器的 Play 页靠这些环境变量认出游戏目录与运行时目录（不带就是「5 runtimes missing」）
            ApplyVodkaEnv(cfg, psi);
            var p = Process.Start(psi);
            return (true, LeiMeng.Core.I18n.T("已打开 vodka 启动器 · ") + exe, p);
        }
        catch (Exception ex)
        {
            return (false, LeiMeng.Core.I18n.T("打开 vodka 启动器失败：") + ex.Message, null);
        }
    }


    /// <summary>larp 的启动命令行。界面预览与实际启动共用这一份拼法，避免「预览和跑起来不一样」。
    /// 顺序照 bin\launch.ps1：run "&lt;游戏 exe&gt;" --execute [--console series-s] [--stream-budget N] -- [-skipToIIS]。</summary>
    public static string LarpArgs(AppConfig cfg)
    {
        var title = Path.Combine(cfg.ResolvedGameDir(), AppPaths.GameExeName);
        var (_, budget, _) = LarpOptions.Read(cfg);
        var parts = new List<string> { "run", "\"" + title + "\"", "--execute" };
        if (cfg.LarpSeriesS) { parts.Add("--console"); parts.Add("series-s"); }
        if (!string.Equals(budget, "default", StringComparison.OrdinalIgnoreCase))
        {
            parts.Add("--stream-budget");
            parts.Add(budget);
        }
        parts.Add("--");
        if (!cfg.LarpIntro) parts.Add("-skipToIIS");
        return string.Join(" ", parts);
    }

    /// <summary>v1.27.0：启动 larp。等价于 series-s.cmd / series-x.cmd，但环境变量、目录、日志全在启动器里控制。</summary>
    public static (bool ok, string message, Process? process) StartLarp(AppConfig cfg)
    {
        var exe = LarpExe(cfg);
        if (!File.Exists(exe)) return (false, LeiMeng.Core.I18n.T("没找到 larp.exe：") + exe, null);

        // v1.28.2：已经在跑就别再起一个 —— 两个实例分掉 GPU，实测 30 fps 直接掉到 1–4 fps
        var already = Process.GetProcessesByName("larp");
        if (already.Length > 0)
            return (false, LeiMeng.Core.I18n.T("larp 已经在跑（PID ") + already[0].Id + LeiMeng.Core.I18n.T("）· 先关掉再启动：两个实例会把 GPU 分掉，帧数掉到个位数"), null);

        // v1.33.2-hotfix7：larp 自带 mods\ DLL/ASI 加载器 —— 装了就进游戏按 F5 出菜单，
        // 关掉「装蕾萌修改器」时必须真的把文件撤走（删掉，删不掉就改名 .off），
        // 否则从「启动游戏吧」这条路启动时它照样被加载，开关等于没关。
        var trainerDir = string.IsNullOrWhiteSpace(cfg.LarpDir) ? cfg.LarpHome : cfg.LarpDir;
        // v1.33.8（用户 m34848）：雷萌桥菜单按 F4 没反应 —— 真因是这一层压根没装过宿主。
        // 以前 cfg.LarpTrainer 为 false 时这里反而调 RemoveFromLarp 把宿主删掉，所以「按 F4」根本没有菜单。
        // 现在启动这一层时总是幂等部署宿主（宿主 dll 读 LEIMENG_MENU_KEY，启动器写 F3）。
        {
            var (tok, tmsg) = ModInjector.DeployToLarp(trainerDir);
            Logger.Write((tok ? "✓ " : "× ") + "[larp] " + tmsg);
        }
        // 进层前把「通用存档库」合并进来，换层不掉进度
        SaveManager.SyncAll(cfg);
        // v1.28.4：larp 只在 controls.ini 存在时才认自定义键鼠 —— 缺文件就退回内置默认（按 M 不出地图、空格不跳）
        InputMap.LarpDir = string.IsNullOrWhiteSpace(cfg.LarpDir) ? cfg.LarpHome : cfg.LarpDir;
        var (controlsOk, controlsMsg) = InputMap.EnsureLarpControls(InputMap.LarpDir);
        if (controlsOk) Logger.Info("[larp] " + controlsMsg); else Logger.Warn("[larp] " + controlsMsg);
        // 再把启动器这套键位写进去（移动 / 跳跃 / 互动 / 瞄准 / 开枪 / 蹲下 / 找掩护 / 方向键），
        // map / pause / enter_vehicle / weapon_wheel 等 larp 独有的语义项保留它自己的默认值
        try
        {
            var (eok, emsg) = InputMap.Load().ExportLarp();
            if (eok) Logger.Info("[larp] " + emsg); else Logger.Warn("[larp] " + emsg);
        }
        catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("[larp] 同步键位失败：") + ex.Message); }

        // v1.33.8（用户 m35032）：larp 层的雷萌桥菜单占了 F3，Kerosene 回到 auto 的落点 F5；
        // 每次都校一遍（重装会覆盖回 auto，上一版写进去的 F3 也一并纠正）。
        try
        {
            var km = KeroseneTool.EnsureLarpMenuKey(cfg);
            if (km.Length > 0) Logger.Info("[larp] " + km);
        }
        catch (Exception ex) { Logger.Warn("[larp] 检查 Kerosene 菜单键失败：" + ex.Message); }
        // larp 一次提交卡超过 TdrDelay 会被驱动判死（同样的 0x887A0006 坑）
        DarnerGuard.EnsureTdr();
        // v1.34.1（用户 m36377）：着色器堆 —— 1024 MiB 下 larp 玩 30 多分钟就被撑爆，
        // 抬到 2048（larp.exe 与 vodka.exe 一起写，提权一次，之后每次只查询）
        EnsureShaderHeap(cfg, "larp");

        var home = LarpHome(cfg);
        if (home.Length > 0 && !string.Equals(home, cfg.LarpHome, StringComparison.OrdinalIgnoreCase))
        {
            // v1.34.8：老配置指着一块不存在的盘 —— 落成实际能用的目录
            Logger.Warn(LeiMeng.Core.I18n.F("[larp] 数据目录 {0} 的盘不在了，改用 {1}", cfg.LarpHome ?? "", home));
            cfg.LarpHome = home;
            try { cfg.Save(); } catch { }
        }
        var bin = Path.GetDirectoryName(exe)!;
        var (frameRate, _, _) = LarpOptions.Read(cfg);
        var cache = Path.Combine(home, "cache");
        var data = Path.Combine(home, "data");
        var logs = Path.Combine(home, "logs");
        try
        {
            Directory.CreateDirectory(cache);
            Directory.CreateDirectory(data);
            Directory.CreateDirectory(logs);
        }
        catch (Exception ex)
        {
            // v1.34.8（玩家 m38202）：数据目录那块的盘没了 —— 把 home 落到安装目录再试一次
            Logger.Warn(LeiMeng.Core.I18n.T("建 larp 数据目录失败：") + ex.Message);
            var fallbackDir = (cfg.LarpDir ?? "").Trim();
            if (fallbackDir.Length > 0 && (Directory.Exists(fallbackDir) || VolumeAlive(fallbackDir)))
            {
                home = fallbackDir;
                cache = Path.Combine(home, "cache");
                data = Path.Combine(home, "data");
                logs = Path.Combine(home, "logs");
                cfg.LarpHome = home;
                try { cfg.Save(); } catch { }
                Logger.Info(LeiMeng.Core.I18n.T("[larp] 数据目录改到安装目录：") + fallbackDir);
                try
                {
                    Directory.CreateDirectory(cache);
                    Directory.CreateDirectory(data);
                    Directory.CreateDirectory(logs);
                }
                catch (Exception ex2) { Logger.Warn(LeiMeng.Core.I18n.T("仍旧建不出 larp 数据目录：") + ex2.Message); }
            }
        }

        var psi = new ProcessStartInfo
        {
            FileName = exe,
            Arguments = LarpArgs(cfg),
            WorkingDirectory = home,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        // launch.ps1 的第一步是把继承来的 LARP_* 全清掉，这里等价做一遍（外面残留的旧值会顶掉本层设定）
        foreach (var key in psi.Environment.Keys.ToList())
            if (key.StartsWith("LARP_", StringComparison.OrdinalIgnoreCase)) psi.Environment.Remove(key);
        psi.Environment["LARP_CACHE_DIR"] = cache;
        psi.Environment["LARP_DATA_DIR"] = data;
        psi.Environment["LARP_FRAME_RATE"] = LarpOptions.NormalizeFrameRate(frameRate);
        psi.Environment["LARP_DLSS_PATH"] = Path.Combine(bin, "dlss");
        psi.Environment["LARP_FSR_PATH"] = Path.Combine(bin, "fsr");
        psi.Environment["LARP_DS_TRIGGERS"] = "1";
        psi.Environment["LARP_PROMPTS"] = "auto";
        psi.Environment["LARP_TRAINER"] = "1";
        // v1.33.8（用户 m35032）：雷萌桥菜单的呼出键统一 F3（larp 的 Kerosene 仍 F5）
        psi.Environment["LEIMENG_MENU_KEY"] = "F3";
        // v1.33.7 补丁8：设备被移除时让驱动留下 DRED 面包屑（哪条命令、哪个地址），闪退才能定性
        LarpGpuDiag.ApplyEnv(psi);

        var logPath = LarpLogPath(cfg);
        try
        {
            var sw = new StreamWriter(logPath, false, new System.Text.UTF8Encoding(false)) { AutoFlush = true };
            var p = new Process { StartInfo = psi, EnableRaisingEvents = true };
            p.OutputDataReceived += (_, e) => { if (e.Data != null) { try { sw.WriteLine(e.Data); } catch { } } };
            p.ErrorDataReceived += (_, e) => { if (e.Data != null) { try { sw.WriteLine(e.Data); } catch { } } };
            p.Exited += (_, _) => { try { sw.Flush(); sw.Dispose(); } catch { } try { SaveShot.Commit(cfg); } catch { } };
            if (!p.Start()) return (false, LeiMeng.Core.I18n.T("larp.exe 起不来（Start 返回 false）"), null);
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            ImeGuard.Start(cfg);
            PlayTime.Begin("larp");
            SaveShot.Watch(p);
            return (true, LeiMeng.Core.I18n.T("已启动 larp（") + (cfg.LarpSeriesS ? "Series S 8G" : "Series X 16G") + LeiMeng.Core.I18n.T("）· 日志 ") + logPath, p);
        }
        catch (Exception ex) { return (false, LeiMeng.Core.I18n.T("启动 larp 失败：") + ex.Message, null); }
    }

    public static void OpenFolder(string path)
    {
        try
        {
            if (!Directory.Exists(path)) Directory.CreateDirectory(path);
            Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
        }
        catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("打开目录失败：") + ex.Message); }
    }

    public static void OpenUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true }); }
        catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("打开链接失败：") + ex.Message); }
    }
}
