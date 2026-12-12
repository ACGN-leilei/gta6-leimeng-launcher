using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace LeiMeng.Core;

/// <summary>
/// v1.34.0：更新说明按本机语言自动翻译（用户 m35363 第 1 条）。
/// 顺序：环境变量 LEIMENG_TRANSLATE_URL（自建/镜像，模板里 {q} 与 {lang}）→ Google 免费端点 → MyMemory
/// → 都拿不到就用内置 changelog 词表做术语级翻译（离线，永远有中文可看）。
/// 结果按内容哈希缓存在 cache\translate\&lt;lang&gt;，同一份说明第二次打开是瞬间的。
/// </summary>
public static class Translator
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(9) };
    private static readonly Dictionary<string, string> Mem = new(StringComparer.Ordinal);
    private static string _mode = "";
    private static DateTime _onlineDead = DateTime.MinValue;

    /// <summary>界面语言不是英文时才翻（英文用户看原文最准）。</summary>
    public static bool Enabled
    {
        get
        {
            var l = I18n.Language ?? "zh";
            return !l.StartsWith("en", StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>目标语言：中文统一 zh-CN，其它语言原样给（ja / ko / pt-br …）。</summary>
    public static string Target
    {
        get
        {
            var l = (I18n.Language ?? "zh").Trim().ToLowerInvariant();
            if (l.Length == 0) return "zh-CN";
            if (l.StartsWith("zh", StringComparison.Ordinal)) return "zh-CN";
            return l;
        }
    }

    /// <summary>上一次翻译用的通道（online / glossary），给界面标注用。</summary>
    public static string ModeText =>
        _mode == "online" ? I18n.T("在线翻译") :
        _mode == "glossary" ? I18n.T("本机词表翻译") : "";

    /// <summary>这段要不要翻：含英文字母、且整段没有汉字。</summary>
    public static bool Needs(string? text)
    {
        if (!Enabled || string.IsNullOrWhiteSpace(text)) return false;
        // 上游说明常带我们自己加的「更新内容 / 已修问题」中文小标题，正文却还是英文，
        // 所以不能「见一个汉字就算中文」——比比例：英文字母明显多于汉字才翻。
        int cjk = 0, latin = 0;
        foreach (var c in text)
        {
            if (c >= 0x4E00 && c <= 0x9FFF) cjk++;
            else if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z')) latin++;
        }
        return latin > cjk * 2;
    }

    /// <summary>把一段说明翻成本机语言。</summary>
    public static async Task<string> ToLocalAsync(string? text, CancellationToken ct = default)
    {
        if (!Needs(text)) return text ?? "";
        var src = text!.Replace("\r\n", "\n");
        var key = Sha(src + "|" + Target);
        if (Mem.TryGetValue(key, out var memo)) return memo;
        var file = Path.Combine(AppPaths.BaseDir, "cache", "translate", Target, key + ".txt");
        try
        {
            if (File.Exists(file))
            {
                var cached = File.ReadAllText(file);
                if (cached.Length > 0) { Mem[key] = cached; return cached; }
            }
        }
        catch
        {
        }

        var online = await TryOnlineAsync(src, ct);
        if (online.Length > 0)
        {
            Mem[key] = online;
            try
            {
                var dir = Path.GetDirectoryName(file);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(file, online);
            }
            catch
            {
            }
            _mode = "online";
            return online;
        }
        _mode = "glossary";
        return Glossary(src);
    }

    /// <summary>
    /// 只走在线通道（Google → MyMemory）：任一整块拿不到就整体放弃并静默 30 分钟，
    /// 免得说明里几十行每行都等一次超时。返回空串表示「这次没网，用词表」。
    /// </summary>
    public static async Task<string> TryOnlineAsync(string? text, CancellationToken ct = default)
    {
        if (!Needs(text)) return "";
        if (DateTime.Now < _onlineDead) return "";
        var src = text!.Replace("\r\n", "\n");
        var blocks = Blocks(src);
        var got = new string[blocks.Count];
        int fail = 0;
        for (int i = 0; i < blocks.Count; i += 3)
        {
            var batch = new List<Task>();
            for (int k = i; k < Math.Min(i + 3, blocks.Count); k++)
            {
                int idx = k;
                batch.Add(Task.Run(async () =>
                {
                    if (!Needs(blocks[idx])) { got[idx] = blocks[idx]; return; }
                    var one = await OnlineAsync(blocks[idx], ct).ConfigureAwait(false);
                    if (one.Length > 0) got[idx] = one;
                    else { got[idx] = Glossary(blocks[idx]); Interlocked.Increment(ref fail); }
                }, ct));
            }
            try
            {
                await Task.WhenAll(batch).ConfigureAwait(false);
            }
            catch
            {
                _onlineDead = DateTime.Now.AddMinutes(30);
                return "";
            }
        }
        Logger.Info("[i18n] 在线翻译：" + blocks.Count + " 块 · 失败 " + fail);
        if (fail * 2 > blocks.Count)
        {
            _onlineDead = DateTime.Now.AddMinutes(30);
            Logger.Info(I18n.T("[i18n] 在线翻译不可用（限流或不通），改用本机词表翻译"));
            return "";
        }
        var sb = new StringBuilder();
        for (int i = 0; i < got.Length; i++)
        {
            if (i > 0) sb.Append((char)10);
            sb.Append(got[i] ?? "");
        }
        _mode = "online";
        return sb.ToString();
    }

    private static List<string> Blocks(string src)
    {
        var list = new List<string>();
        var cur = new StringBuilder();
        foreach (var line in src.Split('\n'))
        {
            if (cur.Length > 0 && cur.Length + line.Length + 1 > 700)
            {
                list.Add(cur.ToString());
                cur.Clear();
            }
            if (cur.Length > 0) cur.Append('\n');
            cur.Append(line);
        }
        if (cur.Length > 0 || list.Count == 0) list.Add(cur.ToString());
        return list;
    }

    // ── 在线通道 ────────────────────────────────────────────────

    private static async Task<string> OnlineAsync(string text, CancellationToken ct)
    {
        var custom = Environment.GetEnvironmentVariable("LEIMENG_TRANSLATE_URL") ?? "";
        if (custom.Trim().Length > 0)
        {
            var u = custom.Replace("{q}", Uri.EscapeDataString(text)).Replace("{lang}", Uri.EscapeDataString(Target));
            var c = await GetTextAsync(u, ct);
            if (c.Length > 0) return c;
        }
        // MyMemory 带 de（邮箱）走独立配额，匿名共享 IP 常被 429；Google 免费端点在本机长期 429，放最后
        var my = await MyMemoryAsync(text, ct);
        if (my.Length > 0) return my;
        return await GoogleAsync(text, ct);
    }

    private static async Task<string> GetTextAsync(string url, CancellationToken ct)
    {
        try
        {
            using var res = await Http.GetAsync(url, ct);
            if (!res.IsSuccessStatusCode) return "";
            return (await res.Content.ReadAsStringAsync(ct)).Trim();
        }
        catch
        {
            return "";
        }
    }

    private static async Task<string> GoogleAsync(string text, CancellationToken ct)
    {
        try
        {
            var url = "https://translate.googleapis.com/translate_a/single?client=gtx&sl=auto&tl="
                      + Uri.EscapeDataString(Target) + "&dt=t&q=" + Uri.EscapeDataString(text);
            using var res = await Http.GetAsync(url, ct);
            if (!res.IsSuccessStatusCode) return "";
            var body = await res.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Array || root.GetArrayLength() == 0) return "";
            var segs = root[0];
            if (segs.ValueKind != JsonValueKind.Array) return "";
            var sb = new StringBuilder();
            foreach (var seg in segs.EnumerateArray())
            {
                if (seg.ValueKind != JsonValueKind.Array || seg.GetArrayLength() == 0) continue;
                var piece = seg[0];
                if (piece.ValueKind == JsonValueKind.String) sb.Append(piece.GetString());
            }
            return sb.ToString();
        }
        catch
        {
            return "";
        }
    }

    /// <summary>MyMemory 单次 q 上限 500 字节 —— 先切块再并发翻（并发 4），一半以上失败就当没网。</summary>
    private static async Task<string> MyMemoryAsync(string text, CancellationToken ct)
    {
        var mail = (Environment.GetEnvironmentVariable("LEIMENG_TRANSLATE_EMAIL") ?? "").Trim();
        if (mail.Length == 0) mail = "leimeng.launcher@gmail.com";

        // 1) 按 450 字切块（MyMemory 对超长 q 会截断）
        var parts = new List<string>();
        var cur = new StringBuilder();
        foreach (var line in text.Split((char)10))
        {
            var piece = line;
            while (piece.Length > 450)
            {
                if (cur.Length > 0) { parts.Add(cur.ToString()); cur.Clear(); }
                parts.Add(piece.Substring(0, 450));
                piece = piece.Substring(450);
            }
            if (cur.Length > 0 && cur.Length + piece.Length + 1 > 450) { parts.Add(cur.ToString()); cur.Clear(); }
            if (cur.Length > 0) cur.Append((char)10);
            cur.Append(piece);
        }
        if (cur.Length > 0) parts.Add(cur.ToString());
        if (parts.Count == 0) return "";

        // 2) 并发 4 请求，少量块失败用本机词表补，一半以上失败彻底放弃
        var got = new string[parts.Count];
        int fail = 0;
        for (int i = 0; i < parts.Count; i += 4)
        {
            var batch = new List<Task>();
            for (int k = i; k < Math.Min(i + 4, parts.Count); k++)
            {
                int idx = k;
                batch.Add(Task.Run(async () =>
                {
                    if (!Needs(parts[idx])) { got[idx] = parts[idx]; return; }
                    var one = await MyMemoryOneAsync(parts[idx], mail, ct).ConfigureAwait(false);
                    if (one.Length > 0) got[idx] = one;
                    else { got[idx] = Glossary(parts[idx]); Interlocked.Increment(ref fail); }
                }, ct));
            }
            try
            {
                await Task.WhenAll(batch).ConfigureAwait(false);
            }
            catch
            {
                return "";
            }
        }
        if (fail * 2 > parts.Count) return "";

        var sb = new StringBuilder();
        for (int i = 0; i < got.Length; i++)
        {
            if (i > 0) sb.Append((char)10);
            sb.Append(got[i] ?? "");
        }
        return sb.ToString();
    }

    private static async Task<string> MyMemoryOneAsync(string text, string mail, CancellationToken ct)
    {
        try
        {
            var url = "https://api.mymemory.translated.net/get?q=" + Uri.EscapeDataString(text)
                      + "&langpair=" + Uri.EscapeDataString("en|" + Target)
                      + "&de=" + Uri.EscapeDataString(mail);
            using var res = await Http.GetAsync(url, ct);
            if (!res.IsSuccessStatusCode) return "";
            var body = await res.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(body);
            if (!doc.RootElement.TryGetProperty("responseData", out var rd)) return "";
            if (!rd.TryGetProperty("translatedText", out var tt)) return "";
            var s = System.Net.WebUtility.HtmlDecode(tt.GetString() ?? "");
            if (s.Length == 0) return "";
            if (s.Contains("MYMEMORY WARNING", StringComparison.OrdinalIgnoreCase)) return "";
            if (s.Contains("QUERY LENGTH LIMIT", StringComparison.OrdinalIgnoreCase)) return "";
            if (s.StartsWith("PLEASE SELECT", StringComparison.OrdinalIgnoreCase)) return "";
            return s.Trim();
        }
        catch
        {
            return "";
        }
    }

    // ── 离线词表（changelog 常见措辞）────────────────────────────

    private static Regex? _re;

    private static Regex Re()
    {
        if (_re != null) return _re;
        var keys = Words.Keys.OrderByDescending(k => k.Length).Select(Regex.Escape);
        _re = new Regex(@"\b(" + string.Join("|", keys) + @")\b",
            RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);
        return _re;
    }

    /// <summary>词表翻译：逐行把常见的更新说明措辞换成中文，词表没收录的保持原样（宁可夹英文也不瞎编）。</summary>
    public static string Glossary(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return text ?? "";
        var re = Re();
        var sb = new StringBuilder();
        var lines = text.Replace("\r\n", "\n").Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            if (!Needs(line)) { sb.Append(line); if (i < lines.Length - 1) sb.Append('\n'); continue; }
            var done = re.Replace(line, m => Words.TryGetValue(m.Value.ToLowerInvariant(), out var zh) ? zh : m.Value);
            sb.Append(Tidy(done));
            if (i < lines.Length - 1) sb.Append('\n');
        }
        return sb.ToString();
    }

    /// <summary>收拾「中文之间被英文字符撑开的空格」，让术语级译文读起来不那么碎。</summary>
    private static string Tidy(string s)
    {
        var t = s.Replace("  ", " ").TrimEnd();
        t = Regex.Replace(t, @"\s*([，。：；！？、（）])\s*", "$1");
        t = Regex.Replace(t, @"(?<=[\u4e00-\u9fff])\s+(?=[\u4e00-\u9fff])", "");
        return t;
    }

    private static readonly Dictionary<string, string> Words = new(StringComparer.OrdinalIgnoreCase)
    {
        ["fixed a crash when"] = "修复崩溃：",
        ["fixed a crash"] = "修复一处崩溃",
        ["fixed crash"] = "修复崩溃",
        ["known issues"] = "已知问题",
        ["known issue"] = "已知问题",
        ["breaking change"] = "破坏性变更",
        ["added support for"] = "新增支持",
        ["support for"] = "支持",
        ["no longer"] = "不再",
        ["in-game"] = "游戏内",
        ["mouse and keyboard"] = "鼠标键盘",
        ["frame rate"] = "帧率",
        ["frame pacing"] = "帧生成节奏",
        ["memory leak"] = "内存泄漏",
        ["loading screen"] = "加载画面",
        ["save game"] = "存档",
        ["save file"] = "存档文件",
        ["wanted level"] = "通缉等级",
        ["mod loader"] = "模组加载器",
        ["game pad"] = "手柄",
        ["up to"] = "最多",
        ["fixed"] = "修复",
        ["fixes"] = "修复",
        ["fix"] = "修复",
        ["added"] = "新增",
        ["add"] = "新增",
        ["improved"] = "改进",
        ["improve"] = "改进",
        ["optimized"] = "优化",
        ["optimize"] = "优化",
        ["updated"] = "更新",
        ["update"] = "更新",
        ["removed"] = "移除",
        ["remove"] = "移除",
        ["changed"] = "调整",
        ["change"] = "调整",
        ["reverted"] = "回退",
        ["revert"] = "回退",
        ["renamed"] = "重命名",
        ["bumped"] = "升级",
        ["bump"] = "升级",
        ["reduced"] = "降低",
        ["increased"] = "提升",
        ["performance"] = "性能",
        ["stability"] = "稳定性",
        ["compatibility"] = "兼容性",
        ["behavior"] = "行为",
        ["support"] = "支持",
        ["crash"] = "崩溃",
        ["crashes"] = "崩溃",
        ["hang"] = "卡死",
        ["freeze"] = "卡死",
        ["stutter"] = "卡顿",
        ["loading"] = "加载",
        ["load"] = "加载",
        ["saving"] = "保存",
        ["saves"] = "存档",
        ["save"] = "存档",
        ["controller"] = "手柄",
        ["gamepad"] = "手柄",
        ["keyboard"] = "键盘",
        ["mouse"] = "鼠标",
        ["binding"] = "按键绑定",
        ["bindings"] = "按键绑定",
        ["input"] = "输入",
        ["sensitivity"] = "灵敏度",
        ["menu"] = "菜单",
        ["overlay"] = "覆盖层",
        ["window"] = "窗口",
        ["fullscreen"] = "全屏",
        ["borderless"] = "无边框",
        ["resolution"] = "分辨率",
        ["fps"] = "帧数",
        ["shader"] = "着色器",
        ["shaders"] = "着色器",
        ["pipeline"] = "管线",
        ["compiling"] = "编译中",
        ["compile"] = "编译",
        ["gpu"] = "显卡",
        ["driver"] = "驱动",
        ["audio"] = "音频",
        ["sound"] = "声音",
        ["cutscene"] = "过场动画",
        ["cutscenes"] = "过场动画",
        ["startup"] = "启动",
        ["launch"] = "启动",
        ["installer"] = "安装程序",
        ["config"] = "配置",
        ["configuration"] = "配置",
        ["settings"] = "设置",
        ["mods"] = "模组",
        ["mod"] = "模组",
        ["script"] = "脚本",
        ["plugin"] = "插件",
        ["plugins"] = "插件",
        ["hook"] = "钩子",
        ["injection"] = "注入",
        ["inject"] = "注入",
        ["debug"] = "调试",
        ["log"] = "日志",
        ["logs"] = "日志",
        ["network"] = "网络",
        ["multiplayer"] = "联机",
        ["session"] = "会话",
        ["host"] = "房主",
        ["player"] = "玩家",
        ["players"] = "玩家",
        ["vehicle"] = "载具",
        ["vehicles"] = "载具",
        ["weapon"] = "武器",
        ["weapons"] = "武器",
        ["weather"] = "天气",
        ["money"] = "金钱",
        ["health"] = "生命值",
        ["armor"] = "护甲",
        ["police"] = "警察",
        ["teleport"] = "传送",
        ["spawn"] = "生成",
        ["workaround"] = "临时解决办法",
        ["limitation"] = "限制",
        ["limitations"] = "限制",
        ["requires"] = "需要",
        ["required"] = "需要",
        ["recommended"] = "推荐",
        ["minimum"] = "最低",
        ["issue"] = "问题",
        ["issues"] = "问题",
        ["bug"] = "缺陷",
        ["bugs"] = "缺陷",
        ["error"] = "错误",
        ["errors"] = "错误",
        ["the game"] = "游戏",
        ["game"] = "游戏",
        ["thanks"] = "感谢",
    };

    private static string Sha(string s)
    {
        var bytes = SHA1.HashData(Encoding.UTF8.GetBytes(s));
        return Convert.ToHexString(bytes).ToLowerInvariant().Substring(0, 20);
    }
}
