using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace LeiMeng.Core;

/// <summary>v1.28.0：larp 进游戏前自检。
/// 把这一轮实机踩到的坑都编成可复现的检查项：着色器堆（没设就 Device Removed）、
/// 管线缓存（有没有编过决定是 2 分钟还是 20 分钟）、前台焦点（Raw Input 只认前台窗口，
/// SendKeys 进不去）、TDR 时限、游戏目录、options.ini、辅助脚本、上一次运行怎么收的尾。</summary>
public static class LarpDoctor
{
    public sealed class Item
    {
        public string Label = "";
        public string Value = "";
        public bool Ok = true;
        public string Hint = "";
    }

    public sealed class Report
    {
        public readonly List<Item> Items = new();
        public int Warnings;

        public bool Ok => Warnings == 0;

        public string Text()
        {
            var sb = new StringBuilder();
            foreach (var it in Items)
            {
                sb.Append(it.Ok ? "[OK] " : "[!] ").Append(it.Label).Append("：").Append(it.Value).Append('\n');
                if (!it.Ok && it.Hint.Length > 0) sb.Append("      → ").Append(it.Hint).Append('\n');
            }
            sb.Append('\n').Append(Ok ? LeiMeng.Core.I18n.T("全部通过，可以直接启动。") : LeiMeng.Core.I18n.T("有 ") + Warnings + " 项要处理（见上面标 [!] 的行）。");
            return sb.ToString();
        }
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern int GetWindowThreadProcessId(IntPtr hWnd, out int pid);

    public static Report Run(AppConfig cfg)
    {
        var r = new Report();

        // ── 1. 程序本体
        var larpExe = LauncherActions.LarpExe(cfg);
        var hasExe = File.Exists(larpExe);
        Add(r, hasExe, "larp.exe", hasExe ? larpExe : (LeiMeng.Core.I18n.T("没找到 ") + larpExe),
            "先把「程序目录」指到 larp 安装目录（里面要有 bin\\larp.exe）");

        // ── 2. 版本
        var build = ReadBuild(cfg);
        Add(r, build.Length > 0, LeiMeng.Core.I18n.T("版本"), build.Length > 0 ? build : LeiMeng.Core.I18n.T("没读到 BUILD.txt"),
            LeiMeng.Core.I18n.T("缺 BUILD.txt 一般是旧包或解压不完整；用 UPDATE / FULL 包再覆盖一次"));

        // ── 3. 游戏目录
        var gameDir = cfg.ResolvedGameDir();
        var gameExe = Path.Combine(gameDir, AppPaths.GameExeName);
        var hasGame = File.Exists(gameExe);
        Add(r, hasGame, LeiMeng.Core.I18n.T("游戏"), hasGame ? gameExe : (LeiMeng.Core.I18n.T("没找到 ") + gameExe),
            LeiMeng.Core.I18n.T("回「启动游戏吧」点「重新识别目录」"));

        // ── 4. options.ini
        var (fr, sb, oExists) = LarpOptions.Read(cfg);
        Add(r, oExists, "options.ini",
            oExists ? ("frame_rate = " + fr + " · stream_budget = " + sb) : (LeiMeng.Core.I18n.T("缺 ") + LarpOptions.FileOf(cfg)),
            LeiMeng.Core.I18n.T("点「保存参数」会照 larp 的格式新建一份（只认 frame_rate / stream_budget 两行）"));

        // ── 5. 着色器堆（larp.exe 与 vodka.exe 两层一起看）
        var heap = LarpGuard.Query(cfg);
        Add(r, heap.ok, LeiMeng.Core.I18n.T("NVIDIA 着色器堆"),
            heap.ok
                ? (LarpGuard.HeapMb + LeiMeng.Core.I18n.T(" MiB 已就位（larp + vodka）"))
                : LeiMeng.Core.I18n.T("没设上（驱动默认 512 MiB，长时段会被撑爆）"),
            LeiMeng.Core.I18n.T("点「修复着色器堆」（会弹一次 UAC）；不设进世界必 exit -2005270523 / 0x887A0005 Device Removed"));

        // ── 6. 管线缓存
        var cache = Path.Combine(cfg.LarpDir, "cache");
        long cacheBytes = 0;
        int cacheFiles = 0;
        if (Directory.Exists(cache))
        {
            try
            {
                foreach (var f in Directory.EnumerateFiles(cache, "*", SearchOption.AllDirectories))
                {
                    cacheFiles++;
                    try { cacheBytes += new FileInfo(f).Length; } catch { }
                }
            }
            catch { }
        }
        Add(r, cacheFiles > 0, LeiMeng.Core.I18n.T("管线缓存"),
            cacheFiles > 0 ? (cacheFiles + LeiMeng.Core.I18n.T(" 个文件 / ") + Human(cacheBytes)) : (LeiMeng.Core.I18n.T("空（") + cache + "）"),
            LeiMeng.Core.I18n.T("第一次进游戏要编 60619 条（约 11 分钟），进世界还要再补 1.8 万条；跑过一次以后每次只补 5000 条左右、约 2 分钟"));

        // ── 7. TDR 时限
        var (tdrDelay, tdrDdi) = ReadTdr();
        var tdrOk = tdrDelay >= 60 && tdrDdi >= 60;
        Add(r, tdrOk, LeiMeng.Core.I18n.T("TDR 时限"), "TdrDelay = " + tdrDelay + LeiMeng.Core.I18n.T(" 秒 · TdrDdiDelay = ") + tdrDdi + LeiMeng.Core.I18n.T(" 秒"),
            LeiMeng.Core.I18n.T("启动 larp 时启动器会自动提到 120 秒；日志里出现 Device Removed 就是这里太短"));

        // ── 8. 前台焦点
        var (fgName, fgPid) = Foreground();
        using var larpProc = FindProcess("larp");
        bool focusOk;
        string focusValue;
        if (larpProc == null)
        {
            focusOk = true;
            focusValue = LeiMeng.Core.I18n.T("larp 还没在跑 · 当前前台是 ") + fgName;
        }
        else
        {
            focusOk = larpProc.Id == fgPid;
            focusValue = focusOk
                ? LeiMeng.Core.I18n.T("larp 窗口在前台（PID ") + larpProc.Id + "）"
                : LeiMeng.Core.I18n.T("前台是 ") + fgName + "，larp（PID " + larpProc.Id + LeiMeng.Core.I18n.T("）不在前台");
        }
        Add(r, focusOk, LeiMeng.Core.I18n.T("前台焦点"), focusValue,
            "larp 用 Raw Input 收键盘：窗口不在前台时按键全部无效，画面只剩底部提示条、看着像卡死。用 bin\\fg.ps1 抢回前台，再用 bin\\larp-realinput.ps1 发真实按键（SendKeys 无效）");

        // ── 8b. 运行实例（v1.28.2：两个 larp.exe 同时跑会把 GPU 分掉，实测 30 fps 掉到 1–4 fps，
        //      看着像「降了 stream_budget 把帧数搞崩」，其实是自己开了两份）
        var instances = Process.GetProcessesByName("larp").Length;
        Add(r, instances <= 1, LeiMeng.Core.I18n.T("运行实例"),
            instances == 0 ? LeiMeng.Core.I18n.T("没在跑") : (LeiMeng.Core.I18n.T("当前 ") + instances + LeiMeng.Core.I18n.T(" 个 larp.exe") + (instances > 1 ? LeiMeng.Core.I18n.T("（在互相抢 GPU）") : "")),
            "两个 larp.exe 同时跑会把 GPU 分掉，实测只剩 1–4 fps；启动前先关掉多余的那个（taskkill 或 Get-Process larp | Kill）");

        // ── 9. 辅助脚本
        var tools = new[] { "larp-realinput.ps1", "fg.ps1", "larp-shot.ps1" };
        var missing = tools.Where(n => !File.Exists(Path.Combine(cfg.LarpDir, "bin", n))).ToList();
        Add(r, missing.Count == 0, LeiMeng.Core.I18n.T("辅助脚本"),
            missing.Count == 0 ? string.Join(" · ", tools) : (LeiMeng.Core.I18n.T("缺 ") + string.Join(" · ", missing)),
            LeiMeng.Core.I18n.T("这三个脚本用来发真实按键 / 抢前台 / 截图；从启动器目录的 bin 里再拷一份到 larp 的 bin"));

        // ── 10. 上一次运行
        var (lastOk, lastText, lastHint) = LastRun(cfg);
        Add(r, lastOk, LeiMeng.Core.I18n.T("上次运行"), lastText, lastHint);

        return r;
    }

    private static void Add(Report r, bool ok, string label, string value, string hint)
    {
        r.Items.Add(new Item { Ok = ok, Label = label, Value = value, Hint = ok ? "" : hint });
        if (!ok) r.Warnings++;
    }

    private static string ReadBuild(AppConfig cfg)
    {
        try
        {
            foreach (var dir in new[] { cfg.LarpDir, Path.Combine(cfg.LarpDir, "bin") })
            {
                var f = Path.Combine(dir, "BUILD.txt");
                if (!File.Exists(f)) continue;
                var first = File.ReadLines(f).FirstOrDefault() ?? "";
                var line = first.Trim();
                // BUILD.txt 首行形如 “larp v1.1.8 [Windows NVIDIA / Stable] - main 33974a0 - bin/larp.exe SHA-256 …”，
                // 弹窗里只要版本与分支提交，后面的 exe 校验串截掉。
                int cut = line.IndexOf(" - bin", System.StringComparison.Ordinal);
                if (cut > 0) line = line.Substring(0, cut);
                if (line.Length > 0) return line;
            }
        }
        catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("读 larp BUILD.txt 失败：") + ex.Message); }
        return "";
    }

    private static (int delay, int ddi) ReadTdr()
    {
        int a = 0, b = 0;
        try
        {
            using var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\GraphicsDrivers");
            a = ToInt(k?.GetValue("TdrDelay"));
            b = ToInt(k?.GetValue("TdrDdiDelay"));
        }
        catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("读 TDR 时限失败：") + ex.Message); }
        return (a, b);
    }

    private static int ToInt(object? v)
    {
        try { return v == null ? 0 : Convert.ToInt32(v); } catch { return 0; }
    }

    private static (string name, int pid) Foreground()
    {
        try
        {
            var h = GetForegroundWindow();
            GetWindowThreadProcessId(h, out var pid);
            if (pid <= 0) return (LeiMeng.Core.I18n.T("未知"), 0);
            using var p = Process.GetProcessById(pid);
            return (p.ProcessName, pid);
        }
        catch { return (LeiMeng.Core.I18n.T("未知"), 0); }
    }

    private static Process? FindProcess(string name)
    {
        try
        {
            var all = Process.GetProcessesByName(name);
            if (all.Length == 0) return null;
            var keep = all[0];
            for (int i = 1; i < all.Length; i++) all[i].Dispose();
            return keep;
        }
        catch { return null; }
    }

    private static (bool ok, string text, string hint) LastRun(AppConfig cfg)
    {
        var path = LauncherActions.LarpLogPath(cfg);
        if (!File.Exists(path)) return (true, LeiMeng.Core.I18n.T("还没跑过（没有 play.log）"), "");
        try
        {
            var lines = File.ReadAllLines(path);
            var tail = lines.Length > 400 ? lines.Skip(lines.Length - 400).ToArray() : lines;
            var joined = string.Join("\n", tail);
            if (joined.Contains("panicked at"))
                return (false, LeiMeng.Core.I18n.T("上次是 panic 退出（日志里有 panicked at）"),
                    LeiMeng.Core.I18n.T("看 ") + path + LeiMeng.Core.I18n.T(" 里最后一段 panicked 的原因；常见是着色器堆 / 显存 / 缺 ttdb_graphics.ttpf"));
            if (joined.Contains("device removed", StringComparison.OrdinalIgnoreCase))
                return (false, LeiMeng.Core.I18n.T("上次 Device Removed（GPU 被复位）"),
                    LeiMeng.Core.I18n.T("着色器堆没设或 TDR 太短：先点「修复着色器堆」，再把 TDR 提到 120 秒"));
            if (joined.Contains("window closed"))
                return (true, LeiMeng.Core.I18n.T("上次正常收尾（window closed · 退出码 0）"), "");
            return (true, LeiMeng.Core.I18n.T("上次没有明显错误"), "");
        }
        catch (Exception ex) { return (true, LeiMeng.Core.I18n.T("读日志失败：") + ex.Message, ""); }
    }

    private static string Human(long bytes)
    {
        if (bytes >= 1073741824L) return (bytes / 1073741824d).ToString("0.0") + " GB";
        if (bytes >= 1048576L) return (bytes / 1048576d).ToString("0") + " MB";
        if (bytes >= 1024L) return (bytes / 1024d).ToString("0") + " KB";
        return bytes + " B";
    }
}
