using System.Text.RegularExpressions;

namespace LeiMeng.Core;

/// <summary>v1.34.13（玩家 m39527：显卡驱动更到最新之后仍然崩）：
/// 这一次 play.log 末尾没有 DLL 栈，而是 Breakpad 的崩溃上报日志（http_upload.cc 一串参数）。
/// 也就是说游戏本体自己抛了 C++ 未捕获异常（退出码 0xE06D7363），并准备把 minidump 发回发行方。
/// 这里把它认出来，再把 TitleID / 机型 / dump 路径 / 上报地址挑出来，弹窗直接说清
/// 「崩的是游戏自己的代码，不是启动器装进去的那套运行库」，避免玩家继续瞎换驱动。</summary>
public static class GameCrashHint
{
    public sealed class GameCrash
    {
        public bool Found;
        public string TitleId = "";
        public string Device = "";
        public string Os = "";
        public string Dump = "";
        public string Context = "";
        public string Upload = "";
        public long Payload;
        public int MemPercent = -1;

        /// <summary>一句话摘要（没有可说的就返回空串）。</summary>
        public string Line()
        {
            var parts = new List<string>();
            if (TitleId.Length > 0) parts.Add("TitleID " + TitleId);
            if (Device.Length > 0) parts.Add(Device);
            if (Os.Length > 0) parts.Add("Xbox OS " + Os);
            if (MemPercent >= 0) parts.Add(I18n.F("崩溃时内存占用 {0}%", MemPercent));
            return string.Join(" · ", parts);
        }

        /// <summary>弹窗正文：讲清这是游戏本体崩、文件在哪、接下来该做什么。</summary>
        public string Text()
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine(I18n.T("日志末尾是 Breakpad 的崩溃上报（http_upload.cc），说明这次是游戏本体自己抛异常退出的，"));
            sb.AppendLine(I18n.T("不是启动器装进去的那套运行库崩的 —— 换驱动、换 DLSS 版本都改不动它。"));
            var line = Line();
            if (line.Length > 0) sb.AppendLine().AppendLine(line);
            if (Context.Length > 0 || Dump.Length > 0)
            {
                sb.AppendLine().AppendLine(I18n.T("它留下的两份文件："));
                if (Context.Length > 0) sb.AppendLine("· " + Context);
                if (Dump.Length > 0) sb.AppendLine("· " + Dump);
            }
            if (Upload.Length > 0)
            {
                sb.AppendLine().AppendLine(Payload > 0
                    ? I18n.F("游戏已经把这个 {0} 的 minidump 传到发行方的收集点（{1}），所以这份崩溃发行方自己也能看到。",
                        Cleanup.Human(Payload), HostOf(Upload))
                    : I18n.T("游戏已经把这个 minidump 传到发行方的收集点，所以这份崩溃发行方自己也能看到。"));
            }
            sb.AppendLine();
            sb.Append(I18n.T("接下来：先点下面的「是」把这层装的运行库还原回游戏自带的那套，再启动一次；还是崩，就说明这份游戏与这一层不配套 —— 在「开源兼容层」里换回上一个版本，或者换一层（LarpCity / Darner）跑。"));
            return sb.ToString();
        }

        private static string HostOf(string url)
        {
            try { return new Uri(url).Host; } catch { return url; }
        }
    }

    private const string Tick = "\u0060";

    private static readonly Regex RxTitle = new(
        "parameter " + Tick + "TitleID" + Tick + @", value: " + Tick + "([^" + Tick + "]+)" + Tick,
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex RxDevice = new(
        "parameter " + Tick + "device.model" + Tick + @", value: " + Tick + "([^" + Tick + "]+)" + Tick,
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex RxOs = new(
        "parameter " + Tick + "xbox.os.version" + Tick + @", value: " + Tick + "([^" + Tick + "]+)" + Tick,
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex RxMem = new(
        "parameter " + Tick + "memory.load_percent" + Tick + @", value: " + Tick + "([0-9]+)" + Tick,
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex RxDump = new(@"'upload_file_minidump'\s*\(([^)]+)\)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex RxContext = new(@"'crashcontext\.log'\s*\(([^)]+)\)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex RxUpload = new(@"URL:\s*(https?://\S+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex RxPayload = new(@"Payload size:\s*([0-9]+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>从日志尾巴里认出 Breakpad 上报；没认出来返回 Found = false。</summary>
    public static GameCrash Analyze(string logTail)
    {
        var g = new GameCrash();
        if (string.IsNullOrWhiteSpace(logTail)) return g;
        if (logTail.IndexOf("BacktraceBreakpad", StringComparison.OrdinalIgnoreCase) < 0
            && logTail.IndexOf("upload_file_minidump", StringComparison.OrdinalIgnoreCase) < 0
            && logTail.IndexOf("crashcontext.log", StringComparison.OrdinalIgnoreCase) < 0)
            return g;

        g.Found = true;
        g.TitleId = Pick(RxTitle, logTail);
        g.Device = Pick(RxDevice, logTail);
        g.Os = Pick(RxOs, logTail);
        g.Dump = Pick(RxDump, logTail);
        g.Context = Pick(RxContext, logTail);
        g.Upload = Pick(RxUpload, logTail);
        var mem = Pick(RxMem, logTail);
        if (mem.Length > 0 && int.TryParse(mem, out var v)) g.MemPercent = v;
        var pay = Pick(RxPayload, logTail);
        if (pay.Length > 0 && long.TryParse(pay, out var p)) g.Payload = p;
        return g;
    }

    private static string Pick(Regex rx, string text)
    {
        var m = rx.Match(text);
        return m.Success ? m.Groups[1].Value.Trim() : "";
    }

    /// <summary>把 tracing 的 ANSI 颜色码剥掉（玩家日志里满是 ESC[2m ESC[0m，弹窗看着一团乱）。</summary>
    public static string StripAnsi(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        return Regex.Replace(text, "\u001b\\[[0-9;]*[A-Za-z]", "");
    }
}
