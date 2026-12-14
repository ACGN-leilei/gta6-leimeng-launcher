using System.Text;

namespace LeiMeng.Core;

/// <summary>v1.34.23：vodka 的键位表（bindings.ini）独立配置 —— 不再从 larp 的 controls.ini 换算。
/// vodka 是「虚拟手柄按钮 = 键/鼠标」模型：A / B / X / Y / LB / RB / LT / RT / LS / RS / Menu / View / Dpad*。
/// 每层各读各的文件：写这里只改 Vodka 的 bindings.ini，不碰 larp / Darner / Foxhound / ReVIctory。</summary>
public static class VodkaKeys
{
    /// <summary>bindings.ini 的按钮名 → 本启动器手柄表的键名（xA / xLB / xDpadUp …）。</summary>
    public static readonly (string Slot, string Key)[] PadPairs =
    {
        ("A", "xA"), ("B", "xB"), ("X", "xX"), ("Y", "xY"),
        ("LB", "xLB"), ("RB", "xRB"), ("LT", "xLT"), ("RT", "xRT"),
        ("LS", "xLS"), ("RS", "xRS"), ("Menu", "xStart"), ("View", "xBack"),
        ("DpadUp", "xDpadUp"), ("DpadDown", "xDpadDn"), ("DpadLeft", "xDpadLf"), ("DpadRight", "xDpadRt"),
    };

    private static readonly Dictionary<string, string> ToVodkaName = new(StringComparer.OrdinalIgnoreCase)
    {
        ["鼠标左键"] = "Mouse1", ["鼠标右键"] = "Mouse2", ["鼠标中键"] = "Mouse3",
        ["鼠标侧键1"] = "Mouse4", ["鼠标侧键2"] = "Mouse5",
        ["LShift"] = "Shift", ["LCtrl"] = "Ctrl", ["LAlt"] = "Alt",
        ["↑"] = "Up", ["↓"] = "Down", ["←"] = "Left", ["→"] = "Right",
        ["PgUp"] = "PageUp", ["PgDn"] = "PageDown",
    };

    public static string BindingsPath(AppConfig cfg) =>
        Path.Combine(string.IsNullOrWhiteSpace(cfg.VodkaDir) ? cfg.VodkaHome : cfg.VodkaDir, "bindings.ini");

    /// <summary>本启动器的键名写法（LShift / LCtrl / 鼠标左键 / ↑ / PgUp …）→ vodka 的写法。</summary>
    public static string Normalize(string token)
    {
        var t = token.Trim();
        if (t.Length == 0) return "";
        var u = t.ToUpperInvariant();
        switch (u)
        {
            case "LMB": case "MOUSE1": case "MOUSELEFT": return "Mouse1";
            case "RMB": case "MOUSE2": case "MOUSERIGHT": return "Mouse2";
            case "MOUSE3": case "MOUSEMIDDLE": return "Mouse3";
            case "MOUSE4": return "Mouse4";
            case "MOUSE5": return "Mouse5";
            case "SPACE": return "Space";
            case "CTRL": case "CONTROL": case "LCTRL": case "LEFTCTRL": return "Ctrl";
            case "SHIFT": case "LSHIFT": case "RSHIFT": return "Shift";
            case "ALT": case "LALT": return "Alt";
            case "ENTER": case "RETURN": return "Enter";
            case "BACKSPACE": return "Backspace";
            case "CAPSLOCK": return "CapsLock";
            case "ESC": case "ESCAPE": return "Esc";
            case "TAB": return "Tab";
            case "UP": case "↑": return "Up";
            case "DOWN": case "↓": return "Down";
            case "LEFT": case "←": return "Left";
            case "RIGHT": case "→": return "Right";
            case "DEL": case "DELETE": return "Delete";
            case "INS": case "INSERT": return "Insert";
            case "PGUP": case "PAGEUP": return "PageUp";
            case "PGDN": case "PAGEDOWN": return "PageDown";
        }
        return t.Length == 1 ? t.ToUpperInvariant() : t;
    }

    /// <summary>本启动器键名 → vodka 写法；鼠标移动这类 vodka 不认的返回 null。</summary>
    public static string? ToVodka(string ours)
    {
        if (string.IsNullOrWhiteSpace(ours) || ours == "未绑定" || ours == "鼠标移动") return null;
        if (ToVodkaName.TryGetValue(ours, out var v)) return v;
        return Normalize(ours);
    }

    /// <summary>vodka 写法 → 本启动器键名（读回来显示用）。</summary>
    public static string FromVodka(string game)
    {
        foreach (var kv in ToVodkaName)
            if (string.Equals(kv.Value, game, StringComparison.OrdinalIgnoreCase)) return kv.Key;
        return game;
    }

    private static Dictionary<string, string> ReadIni(string path)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var raw in File.ReadAllLines(path))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith(";") || line.StartsWith("#") || line.StartsWith("[")) continue;
                var i = line.IndexOf('=');
                if (i <= 0) continue;
                var k = line.Substring(0, i).Trim();
                var v = line.Substring(i + 1).Trim();
                if (k.Length > 0) map[k] = v;
            }
        }
        catch (Exception ex) { Logger.Warn("[vodka] 读键位文件失败：" + ex.Message); }
        return map;
    }

    private static int FindSlot(List<string> lines, string slot)
    {
        for (var i = 0; i < lines.Count; i++)
        {
            var t = lines[i].Trim();
            if (t.Length == 0 || t[0] == '#' || t[0] == ';') continue;
            var eq = t.IndexOf('=');
            if (eq <= 0) continue;
            if (t.Substring(0, eq).Trim().Equals(slot, StringComparison.OrdinalIgnoreCase)) return i;
        }
        return -1;
    }

    /// <summary>写一行「Slot = 值」，保留原来的「Slot =」写法。</summary>
    private static string WithValue(string oldLine, string value)
    {
        var t = oldLine.Trim();
        var eq = t.IndexOf('=');
        return t.Substring(0, eq + 1) + " " + value;
    }

    /// <summary>读 vodka 的各虚拟按钮（取第一个键）进手柄表。</summary>
    public static (bool ok, string message) Import(string bindings, Dictionary<string, string> xboxMap)
    {
        try
        {
            if (!File.Exists(bindings)) return (false, I18n.T("没找到 vodka 的 bindings.ini：") + bindings);
            var ini = ReadIni(bindings);
            int n = 0;
            foreach (var (slot, key) in PadPairs)
            {
                if (!ini.TryGetValue(slot, out var raw) || raw.Length == 0) continue;
                var first = raw.Split(',')[0].Trim();
                if (first.Length == 0) continue;
                xboxMap[key] = FromVodka(first);
                n++;
            }
            if (n == 0) return (false, I18n.T("vodka 的 bindings.ini 里没有能识别的按钮行：") + bindings);
            return (true, I18n.F("已从 vodka 读取 {0} 项手柄按键", n.ToString()));
        }
        catch (Exception ex) { return (false, I18n.T("读取失败：") + ex.Message); }
    }

    /// <summary>写回 vodka 虚拟按钮（第一个键替换成表里的值，后面的备用键保留；先备份，注释与其他行不动）。</summary>
    public static (bool ok, string message) Export(string bindings, Dictionary<string, string> xboxMap)
    {
        try
        {
            if (!File.Exists(bindings)) return (false, I18n.T("没找到 vodka 的 bindings.ini：") + bindings);
            var lines = File.ReadAllLines(bindings).ToList();
            try { File.Copy(bindings, bindings + ".leimeng.bak", true); } catch { }
            int n = 0;
            foreach (var (slot, key) in PadPairs)
            {
                if (!xboxMap.TryGetValue(key, out var ours) || string.IsNullOrWhiteSpace(ours) || ours == "未绑定") continue;
                var v = ToVodka(ours);
                if (v == null) continue;
                var idx = FindSlot(lines, slot);
                if (idx < 0) { lines.Add(slot + " = " + v); n++; continue; }
                var t = lines[idx].Trim();
                var eq = t.IndexOf('=');
                var tail = t.Substring(eq + 1).Split(',', StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => s.Trim()).Where(s => s.Length > 0).Skip(1)
                    .Where(s => !s.Equals(v, StringComparison.OrdinalIgnoreCase));
                var text = v + string.Concat(tail.Select(s => ", " + s));
                lines[idx] = WithValue(t, text);
                n++;
            }
            // 顺手清掉同一槽的重复定义（保留第一条）
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            lines.RemoveAll(l =>
            {
                var t = l.Trim();
                if (t.Length == 0 || t[0] == '#' || t[0] == ';') return false;
                var eq = t.IndexOf('=');
                if (eq <= 0) return false;
                var key = t.Substring(0, eq).Trim();
                if (!PadPairs.Any(p => p.Slot.Equals(key, StringComparison.OrdinalIgnoreCase))) return false;
                return !seen.Add(key);
            });
            File.WriteAllText(bindings, string.Join("\n", lines) + "\n", new UTF8Encoding(false));
            return n > 0
                ? (true, I18n.T("已写回 Vodka ") + n + I18n.T(" 项（bindings.ini）"))
                : (false, I18n.T("Vodka 里没有可写回的按键"));
        }
        catch (Exception ex) { return (false, I18n.T("写回 Vodka 失败：") + ex.Message); }
    }

    /// <summary>读回 vodka 当前按键（键位同步对话框里点「读取 vodka」用）。</summary>
    public static (bool ok, string message) ReadBack(AppConfig cfg)
    {
        var bindings = BindingsPath(cfg);
        if (!File.Exists(bindings)) return (false, I18n.T("没找到 vodka 的 bindings.ini：") + bindings);
        var ini = ReadIni(bindings);
        var parts = new List<string>();
        foreach (var (slot, _) in PadPairs)
            if (ini.TryGetValue(slot, out var v) && v.Length > 0) parts.Add(slot + " = " + v);
        if (parts.Count == 0) return (false, I18n.T("vodka 的 bindings.ini 里没有可识别的槽：") + bindings);
        return (true, I18n.T("vodka 当前按键：") + string.Join(" · ", parts));
    }
}
