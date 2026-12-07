using System.Text;

namespace LeiMeng.Core;

/// <summary>v1.28.5：Darner 进游戏前自检。
/// 把这一层实机踩过的坑编成可复现的检查项：程序本体、游戏目录、数据目录、
/// 管线库（坏库一次重写两百多 MB 会把 GPU 拖到 device removed）、
/// TDR 时限（低于 120 秒时「第一章结束回家存档」会卡 63.9 秒被判死）、
/// 手传显存预算（会把 park 线压低、贴图更容易被踢出去）、存档目录、运行实例。</summary>
public static class DarnerDoctor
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

    public static Report Run(AppConfig cfg)
    {
        var r = new Report();

        // ── 1. 程序本体
        var exe = LauncherActions.DarnerExe(cfg);
        var hasExe = File.Exists(exe);
        Add(r, hasExe, "darner.exe", hasExe ? exe : (LeiMeng.Core.I18n.T("没找到 ") + exe),
            LeiMeng.Core.I18n.T("把「程序目录」指到 Darner 安装目录（里面要有 darner.exe）"));

        // ── 2. 游戏目录
        var gameDir = cfg.ResolvedGameDir();
        var gameExe = Path.Combine(gameDir, AppPaths.GameExeName);
        var hasGame = File.Exists(gameExe);
        Add(r, hasGame, LeiMeng.Core.I18n.T("游戏"), hasGame ? gameExe : (LeiMeng.Core.I18n.T("没找到 ") + gameExe),
            LeiMeng.Core.I18n.T("回「启动游戏吧」点「重新识别目录」"));

        // ── 3. 数据目录
        var home = cfg.DarnerHome;
        var hasHome = !string.IsNullOrWhiteSpace(home) && Directory.Exists(home);
        Add(r, hasHome, LeiMeng.Core.I18n.T("数据目录"), hasHome ? home : (LeiMeng.Core.I18n.T("没找到 ") + home),
            LeiMeng.Core.I18n.T("数据目录放 logs / cache / data（存档与管线库都在这里），路径不对等于全部丢"));

        // ── 4. 管线库（v1.20.1：坏库整份重写时把 GPU 拖到 device removed）
        long pipeBytes = 0; int pipeFiles = 0; int badFiles = 0;
        var pipeDir = Path.Combine(home ?? "", "cache", "pipelines", "adapters");
        if (Directory.Exists(pipeDir))
        {
            try
            {
                foreach (var f in Directory.EnumerateFiles(pipeDir, "host-pipelines*", SearchOption.AllDirectories))
                {
                    if (f.EndsWith(".bad", StringComparison.OrdinalIgnoreCase) ||
                        f.Contains(".bad", StringComparison.OrdinalIgnoreCase)) { badFiles++; continue; }
                    pipeFiles++;
                    try { pipeBytes += new FileInfo(f).Length; } catch { }
                }
            }
            catch { }
        }
        var pipeOk = pipeFiles > 0 && pipeBytes > 1024 * 1024;
        Add(r, pipeOk, LeiMeng.Core.I18n.T("管线库"),
            pipeOk ? (pipeFiles + LeiMeng.Core.I18n.T(" 份 / ") + Human(pipeBytes)) : (pipeFiles == 0 ? LeiMeng.Core.I18n.T("还没有（首次启动要现建）") : LeiMeng.Core.I18n.T("只有 ") + Human(pipeBytes) + LeiMeng.Core.I18n.T("，像是不完整")),
            "首次启动要编 3000+ 条管线（一两分钟、黑屏不动是正常），之后直接从库加载；"
            + LeiMeng.Core.I18n.T("如果是 0 字节或报「拒绝访问 / 0x80070057」，点「修复着色器堆」把它丢掉重建"));

        // ── 5. TDR 时限
        var (tdrDelay, tdrDdi) = ReadTdr();
        var tdrOk = tdrDelay >= 120 && tdrDdi >= 120;
        Add(r, tdrOk, LeiMeng.Core.I18n.T("TDR 时限"), "TdrDelay = " + tdrDelay + LeiMeng.Core.I18n.T(" 秒 · TdrDdiDelay = ") + tdrDdi + LeiMeng.Core.I18n.T(" 秒"),
            LeiMeng.Core.I18n.T("低于 120 秒会在卡一下时被判 device removed（第一章结束回家存档实测卡 63.9 秒）；启动 Darner 时启动器会自动提权改到 120 秒"));

        // ── 6. 手传显存预算（v1.23.1：手传会把 park 线压到 5529，反而更容易踢贴图）
        var args = cfg.DarnerArgs ?? "";
        var hasBudget = args.Contains("DARNER_VRAM_BUDGET_MB", StringComparison.OrdinalIgnoreCase);
        Add(r, !hasBudget, LeiMeng.Core.I18n.T("显存预算"),
            hasBudget ? LeiMeng.Core.I18n.T("参数里手传了 DARNER_VRAM_BUDGET_MB") : LeiMeng.Core.I18n.T("不手传（让 darner 按 Windows 给的预算自己留余量）"),
            LeiMeng.Core.I18n.T("点「保存参数」会重写成一整套推荐参数，手传的那条会被去掉；手传会把 park 线压低，贴图更容易被踢出去 = 黑闪"));

        // ── 7. 存档目录
        var dataDir = Path.Combine(home ?? "", "data");
        int saves = 0;
        if (Directory.Exists(dataDir))
        {
            try
            {
                foreach (var sav in Directory.EnumerateDirectories(dataDir, "saves", SearchOption.AllDirectories))
                    foreach (var title in Directory.EnumerateDirectories(sav))
                        saves += Directory.GetDirectories(title).Length;
            }
            catch { }
        }
        Add(r, true, LeiMeng.Core.I18n.T("存档"), saves > 0 ? (saves + LeiMeng.Core.I18n.T(" 个容器（") + dataDir + "）") : LeiMeng.Core.I18n.T("还没有存档容器"),
            "");

        // ── 8. 运行实例
        int instances = 0;
        try { instances = System.Diagnostics.Process.GetProcessesByName("darner").Length; } catch { }
        Add(r, instances <= 1, LeiMeng.Core.I18n.T("运行实例"),
            instances == 0 ? LeiMeng.Core.I18n.T("没在跑") : (LeiMeng.Core.I18n.T("当前 ") + instances + LeiMeng.Core.I18n.T(" 个 darner.exe") + (instances > 1 ? LeiMeng.Core.I18n.T("（在互相抢 GPU）") : "")),
            LeiMeng.Core.I18n.T("两个 darner.exe 同时跑会把 GPU 分掉，帧数直接腰斩；启动前先关掉多余的那个"));

        return r;
    }

    private static void Add(Report r, bool ok, string label, string value, string hint)
    {
        r.Items.Add(new Item { Ok = ok, Label = label, Value = value, Hint = ok ? "" : hint });
        if (!ok) r.Warnings++;
    }

    private static (int delay, int ddi) ReadTdr()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\GraphicsDrivers");
            int delay = key?.GetValue("TdrDelay") is object a ? Convert.ToInt32(a) : 2;
            int ddi = key?.GetValue("TdrDdiDelay") is object b ? Convert.ToInt32(b) : 5;
            return (delay, ddi);
        }
        catch { return (2, 5); }
    }

    private static string Human(long bytes)
    {
        if (bytes >= 1024L * 1024 * 1024) return (bytes / 1024.0 / 1024 / 1024).ToString("0.0") + " GB";
        if (bytes >= 1024 * 1024) return (bytes / 1024.0 / 1024).ToString("0.0") + " MB";
        if (bytes >= 1024) return (bytes / 1024.0).ToString("0.0") + " KB";
        return bytes + " B";
    }
}
