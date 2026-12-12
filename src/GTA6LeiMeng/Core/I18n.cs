using System.Globalization;

namespace LeiMeng.Core;

/// <summary>
/// v1.32.0：界面语言（用户需求「启动器自动识别本机语言并且翻译的功能」）。
/// 启动时按「环境变量 LEIMENG_UI_LANG &gt; 配置 UiLanguage &gt; 系统显示语言」定语言；
/// 非中文时把界面上出现的文本走一次内置词典 Core/I18nEn.cs，词条没收录就原样回退中文。
/// </summary>
public static class I18n
{
    public const string Auto = "auto";

    private static string _lang = "zh";
    private static Dictionary<string, string>? _map;
    private static readonly HashSet<string> _missing = new();

    /// <summary>当前界面语言（zh / en / 其它小写语言标签）。</summary>
    public static string Language => _lang;
    public static bool IsChinese => _lang.StartsWith("zh", StringComparison.OrdinalIgnoreCase);

    /// <summary>启动时调一次。configured 来自 AppConfig.UiLanguage（auto / zh / en）。</summary>
    public static void Init(string configured)
    {
        var env = Environment.GetEnvironmentVariable("LEIMENG_UI_LANG");
        var want = string.IsNullOrWhiteSpace(env) ? configured : env;
        if (string.IsNullOrWhiteSpace(want)) want = Auto;
        want = want.Trim().ToLowerInvariant();
        var sys = DetectSystem();
        if (want == Auto || want.Length == 0) want = sys;
        _lang = want.StartsWith("zh", StringComparison.OrdinalIgnoreCase) ? "zh" : want;
        _map = _lang == "en" ? I18nEn.Map : null;
        Logger.Info("[i18n] 界面语言 = " + _lang + "（系统 " + sys + " · 配置 " + (string.IsNullOrWhiteSpace(configured) ? "auto" : configured) + " · 环境 " + (string.IsNullOrWhiteSpace(env) ? "-" : env) + "）");
    }

    /// <summary>系统显示语言（取 InstalledUICulture，比 CurrentUICulture 更贴近「本机语言」）。</summary>
    public static string DetectSystem()
    {
        try
        {
            var c = CultureInfo.InstalledUICulture;
            if (c != null && !string.IsNullOrWhiteSpace(c.Name)) return c.Name.ToLowerInvariant();
        }
        catch
        {
        }
        return "zh-cn";
    }

    /// <summary>翻译一条界面文本。中文模式下直接返回；英文缺词条时回退中文并记进 missing。</summary>
    public static string T(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        var map = _map;
        if (map == null) return text;
        if (map.TryGetValue(text, out var hit)) return hit;
        var key = text.Trim();
        if (key.Length > 0 && key.Length < text.Length && map.TryGetValue(key, out var hit2))
            return text.Replace(key, hit2);
        // v1.34.0：日志行（[层名] …）不参与补词表 —— 它们几乎都是运行时拼出来的，
        // 原样显示更清楚，也不该把 lang-missing.txt 灌成噪音。
        if (HasChinese(text) && !text.StartsWith("[", StringComparison.Ordinal))
        {
            lock (_missing) _missing.Add(text);
        }
        return text;
    }

    /// <summary>
    /// v1.32.1：带占位符的界面句（词典键里写 {0} {1}）。中文模式或其他语言直接用原文 format。
    /// 用法：I18n.F("已从游戏读取 {0} 项按键", n) —— 词典里存「已从游戏读取 {0} 项按键」→ "Read {0} keys from the game"。
    /// </summary>
    public static string F(string format, params object?[] args)
    {
        var t = T(format);
        if (args == null || args.Length == 0) return t;
        try
        {
            return string.Format(t, args);
        }
        catch (FormatException)
        {
            return t;
        }
    }

    private static bool HasChinese(string s)
    {
        foreach (var ch in s)
            if (ch >= 0x4e00 && ch <= 0x9fa5) return true;
        return false;
    }

    /// <summary>给原生控件树做一次翻译（Label / CheckBox / RadioButton / Button / GroupBox / TabPage）；输入框和下拉项不动。</summary>
    public static void Apply(Control root)
    {
        if (_map == null || root == null) return;
        foreach (Control c in root.Controls)
        {
            if (c is Label || c is CheckBox || c is RadioButton || c is Button || c is GroupBox || c is TabPage)
            {
                if (!string.IsNullOrEmpty(c.Text)) c.Text = T(c.Text);
            }
            Apply(c);
        }
    }

    /// <summary>把这一轮没翻到的中文串写到 lang-missing.txt，方便下一版补词典。</summary>
    public static void DumpMissing()
    {
        try
        {
            if (_map == null) return;
            lock (_missing)
            {
                if (_missing.Count == 0) return;
                File.WriteAllLines(Path.Combine(AppPaths.BaseDir, "lang-missing.txt"), _missing.OrderBy(x => x, StringComparer.Ordinal));
            }
        }
        catch
        {
        }
    }
}
