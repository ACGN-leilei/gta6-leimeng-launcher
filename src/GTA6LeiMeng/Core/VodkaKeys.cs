using System.Text;

namespace LeiMeng.Core;

/// <summary>v1.33.12：vodka 的按键表（bindings.ini）—— 以 larp 的 controls.ini 为准生成。
/// 两套模型不同构：larp 是「语义动作 = 键」（move_up = W、cover = G, C …），
/// vodka 是「虚拟手柄按钮 = 键/鼠标」（RT = Mouse1、A = Shift, Enter …）。
/// 所以这里只维护一张有明确对应关系的换算表；没对应关系的 larp 项列成清单写进注释块，不瞎猜；
/// vodka 自己独有的项（Handbrake / VehicleAim / NativeActions / Sensitivity …）原样保留。</summary>
public static class VodkaKeys
{
    /// <summary>vodka 槽 ← 一条或多条 larp 语义项（一个槽取多条时按顺序拼成「A, B」）。</summary>
    private static readonly (string Slot, string[] Larp)[] Map =
    {
        ("MoveUp", new[] { "move_up" }),
        ("MoveDown", new[] { "move_down" }),
        ("MoveLeft", new[] { "move_left" }),
        ("MoveRight", new[] { "move_right" }),
        // v1.34.27：vodka 自己的虚拟按钮语义（vodka.exe 内置 Controls 说明）：
        // A=疾跑/确认、B=换弹/取消、X=跳跃/近战、Y=互动/上下车、LS=蹲下/潜行、
        // RB=掩护、RS=向后看/投掷弧线、D-pad Right=切换人物。larp controls.ini 的键位分布与之相反
        // （crouch=Shift 疾跑、jump=X,R 近战/换弹、sprint=Space 跳跃、reload=Ctrl 蹲下），
        // 所以这里按语义拆槽：A←crouch+confirm、B←jump 第二键(R)+cancel、X←sprint+jump 第一键(X)、
        // LS←reload；jump#0/#1 表示取该 larp 项逗号分隔的第 0/1 个键。
        ("Sprint", new[] { "crouch" }),
        ("RT", new[] { "shoot_key" }),
        ("LT", new[] { "aim_key" }),
        ("A", new[] { "crouch", "confirm" }),
        ("B", new[] { "jump#1", "cancel" }),
        ("X", new[] { "sprint", "jump#0" }),
        ("Y", new[] { "enter_vehicle" }),
        ("LB", new[] { "weapon_wheel" }),
        ("RB", new[] { "cover" }),
        ("LS", new[] { "reload" }),
        ("RS", new[] { "look_behind" }),
        // v1.34.1（用户 m36584）：Menu 槽就是 vodka 的「Pause / Menu (Start)」，内置说明原文
        // "MenuPause / Menu (Start)Open pause menu.Esc" —— 默认键本来就是 Esc，自带模板也写 Menu = Esc。
        // 以前只吃 larp 的 pause（F11），而 larp 里对着 Esc 的是 menu 项 → 按 Esc 一个槽都没命中，游戏不弹暂停菜单。
        ("Menu", new[] { "menu", "pause" }),
        ("View", new[] { "view" }),
        ("Headlights", new[] { "headlights" }),
        ("Focus", new[] { "focus" }),
        ("DpadUp", new[] { "dpad_up" }),
        ("DpadDown", new[] { "dpad_down" }),
        ("DpadLeft", new[] { "dpad_left" }),
        // v1.34.27：D-pad Right = 切换人物（P）；方向键右仍保留，供菜单/车载使用。
        ("DpadRight", new[] { "interact", "dpad_right" }),
    };

    /// <summary>v1.34.5（用户 m37555）：固定补在最前的键 —— vodka 只把手柄按键交给游戏。
    /// 地面武器开镜是虚拟 LT，而 larp 的 controls.ini 里 aim_key 只是「虚拟 LT」的 fallback
    /// （larp 层游戏自己认鼠标右键，见 ControlScheme「LT 瞄准/互动 = 鼠标右键」），
    /// 所以 LT 必须硬绑 Mouse2，否则拿手枪按鼠标右键不开镜、按 Q 反而开镜。
    /// Fixed 的键排最前，larp 里的键跟在后面保留；载具里 LT 是刹车/倒车，绑上右键也会带一下刹车
    /// （与 vodka 自己的 VehicleAim = Mouse2 一致，不额外占键）。</summary>
    private static readonly (string Slot, string[] Keys)[] Fixed =
    {
        ("LT", new[] { "Mouse2" }),
    };

    /// <summary>v1.34.27：必须关掉的 native 槽。QuickThrow 会抢 H，而 H 现在给 look_behind（显示投掷弧线），
    /// 这里显式写 none；vodka 解析器认 none（默认模板里 Sprint = none）。</summary>
    private static readonly string[] Disabled = { "QuickThrow" };

    /// <summary>larp 有、而 vodka 这版 bindings.ini 没有对应槽的语义项 —— 只在注释里列出来，不动 vodka 的值。</summary>
    private static readonly string[] NoSlot =
    {
        "map", "horn", "lmb_melee", "left_stick_drag", "stick_drag_range", "right_stick_drag",
        "flight_throttle_up", "flight_throttle_down", "flight_fire",
        "profile", "sensitivity", "invert_y", "wheel_invert", "vehicle_auto_center", "keyboard_driving",
    };

    public static string BindingsPath(AppConfig cfg) =>
        Path.Combine(string.IsNullOrWhiteSpace(cfg.VodkaDir) ? cfg.VodkaHome : cfg.VodkaDir, "bindings.ini");

    private static string ControlsOf(AppConfig cfg) =>
        Path.Combine(string.IsNullOrWhiteSpace(cfg.LarpDir) ? cfg.LarpHome : cfg.LarpDir, "controls.ini");

    /// <summary>larp 的键名写法（W / SPACE / MOUSE4 / LMB）→ vodka 的写法（W / Space / Mouse4 / Mouse1）。</summary>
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
            case "CTRL": case "CONTROL": return "Ctrl";
            case "SHIFT": case "LSHIFT": case "RSHIFT": return "Shift";
            case "ENTER": case "RETURN": return "Enter";
            case "BACKSPACE": return "Backspace";
            case "CAPSLOCK": return "CapsLock";
            case "ESC": case "ESCAPE": return "Esc";
            case "TAB": return "Tab";
            case "UP": return "Up";
            case "DOWN": return "Down";
            case "LEFT": return "Left";
            case "RIGHT": return "Right";
            case "DEL": case "DELETE": return "Delete";
            case "INS": case "INSERT": return "Insert";
            case "PGUP": return "PageUp";
            case "PGDN": return "PageDown";
        }
        return t.Length == 1 ? t.ToUpperInvariant() : t;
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

    /// <summary>把 larp 的 controls.ini 换算进 vodka 的 bindings.ini（原地覆盖对应槽，其余行与注释不动，先备份 .bak）。</summary>
    public static (bool ok, string message) SyncFromLarp(AppConfig cfg)
    {
        var controls = ControlsOf(cfg);
        var bindings = BindingsPath(cfg);
        if (!File.Exists(controls)) return (false, I18n.T("没找到 larp 的 controls.ini：") + controls);
        if (!File.Exists(bindings)) return (false, I18n.T("没找到 vodka 的 bindings.ini：") + bindings);

        var larp = ReadIni(controls);
        List<string> lines;
        try { lines = File.ReadAllLines(bindings).ToList(); }
        catch (Exception ex) { return (false, I18n.T("读 vodka 键位失败：") + ex.Message); }

        try { File.Copy(bindings, bindings + ".bak", true); }
        catch (Exception ex) { Logger.Warn("[vodka] 备份 bindings.ini 失败：" + ex.Message); }

        var mapped = new List<string>();
        var absent = new List<string>();
        foreach (var (slot, keys) in Map)
        {
            var values = new List<string>();
            foreach (var lk in keys)
            {
                var item = lk;
                var pick = -1;
                var hash = lk.IndexOf('#');
                if (hash > 0 && int.TryParse(lk.Substring(hash + 1), out var pickNo)) { item = lk.Substring(0, hash); pick = pickNo; }
                if (!larp.TryGetValue(item, out var raw) || raw.Length == 0) continue;
                var parts = raw.Split(',');
                if (pick >= 0)
                {
                    if (pick >= parts.Length) continue;
                    var v = Normalize(parts[pick]);
                    if (v.Length > 0 && !values.Contains(v)) values.Add(v);
                }
                else
                {
                    foreach (var part in parts)
                    {
                        var v = Normalize(part);
                        if (v.Length > 0 && !values.Contains(v)) values.Add(v);
                    }
                }
            }
            // v1.34.5：Fixed 的键插到最前 —— 即使 larp 里没有对应项也要写进去
            foreach (var (fslot, fkeys) in Fixed)
            {
                if (!fslot.Equals(slot, StringComparison.OrdinalIgnoreCase)) continue;
                foreach (var fk in fkeys)
                    if (!values.Contains(fk)) values.Insert(0, fk);
            }
            if (values.Count == 0) { absent.Add(slot); continue; }
            var text = string.Join(", ", values);
            // v1.33.12：原来按 "Slot=" 前缀匹配，可是 vodka 自己写的是 "Slot = 值"（等号前有空格），
            // 于是每次都认成「没有这一行」→ 追加一条重复定义（vodka 到底读哪条不确定）。
            // 现在按「键名 trim 后等于 slot」匹配，并保留原行的分隔写法。
            var idx = -1;
            for (var i = 0; i < lines.Count; i++)
            {
                var t = lines[i].Trim();
                if (t.Length == 0 || t[0] == '#' || t[0] == ';') continue;
                var eq0 = t.IndexOf('=');
                if (eq0 <= 0) continue;
                if (!t.Substring(0, eq0).Trim().Equals(slot, StringComparison.OrdinalIgnoreCase)) continue;
                idx = i;
                break;
            }
            if (idx >= 0)
            {
                var t = lines[idx].Trim();
                lines[idx] = t.Substring(0, t.IndexOf('=') + 1) + " " + text;
            }
            else lines.Add(slot + " = " + text);
            mapped.Add(slot + " = " + text);
        }

        // v1.34.27：关闭会抢键的 native 槽（QuickThrow = none），显式写入与 mapped 列表。
        foreach (var slot in Disabled)
        {
            const string none = "none";
            var idx = -1;
            for (var i = 0; i < lines.Count; i++)
            {
                var t = lines[i].Trim();
                if (t.Length == 0 || t[0] == '#' || t[0] == ';') continue;
                var eq0 = t.IndexOf('=');
                if (eq0 <= 0) continue;
                if (!t.Substring(0, eq0).Trim().Equals(slot, StringComparison.OrdinalIgnoreCase)) continue;
                idx = i;
                break;
            }
            if (idx >= 0)
            {
                var t = lines[idx].Trim();
                lines[idx] = t.Substring(0, t.IndexOf('=') + 1) + " " + none;
            }
            else lines.Add(slot + " = " + none);
            mapped.Add(slot + " = " + none);
        }

        // v1.33.8-hotfix2：vodka 自己的 native 动作槽会抢走同一个键，虚拟按钮槽就收不到那一下。
        // 实测 Dive = Ctrl 时按 Ctrl 不蹲（B 槽拿不到），SwitchShoulder = X 时按 X 不近战（X 槽拿不到）。
        // 把这两个动作槽挪到空键，Ctrl 与 X 还给虚拟按钮（README 里 Dive 是下潜、SwitchShoulder 是换肩瞄准）。
        foreach (var (slot, val) in new[] { ("Dive", "V"), ("SwitchShoulder", "Z") })
        {
            var hit = -1;
            for (var i = 0; i < lines.Count; i++)
            {
                var t = lines[i].Trim();
                if (t.Length == 0 || t[0] == '#' || t[0] == ';') continue;
                var eq1 = t.IndexOf('=');
                if (eq1 <= 0) continue;
                if (!t.Substring(0, eq1).Trim().Equals(slot, StringComparison.OrdinalIgnoreCase)) continue;
                hit = i;
                break;
            }
            if (hit >= 0)
            {
                var t = lines[hit].Trim();
                lines[hit] = t.Substring(0, t.IndexOf('=') + 1) + " " + val;
            }
            else lines.Add(slot + " = " + val);
            mapped.Add(slot + " = " + val);
        }

        // 顺手清掉同一个槽的重复定义（老版本追加出来的那些），保留第一条
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        lines.RemoveAll(l =>
        {
            var t = l.Trim();
            if (t.Length == 0 || t[0] == '#' || t[0] == ';') return false;
            var eq = t.IndexOf('=');
            if (eq <= 0) return false;
            var key = t.Substring(0, eq).Trim();
            var known = Map.Any(m => m.Slot.Equals(key, StringComparison.OrdinalIgnoreCase))
                        || Disabled.Any(d => d.Equals(key, StringComparison.OrdinalIgnoreCase));
            if (!known) return false;
            return !seen.Add(key);
        });

        // 上一次生成的注释块先去掉，再写新的（重复点「写入」不会越堆越多）
        // v1.33.8：注释行原来用分号开头，vodka 的解析器只认 # —— 遇到 ; 直接整份 bindings.ini 作废
        // （play.log: "mouse and keyboard: off, bindings.ini failed to parse: line 49"），游戏里按键全无效。
        lines.RemoveAll(l =>
        {
            var t = l.TrimStart();
            return t.StartsWith("; [", StringComparison.Ordinal)
                || t.StartsWith("# [", StringComparison.Ordinal)
                || t.Contains("[蕾萌]", StringComparison.Ordinal)
                || t.Contains("[LeiMeng]", StringComparison.Ordinal);
        });
        while (lines.Count > 0 && lines[lines.Count - 1].Trim().Length == 0) lines.RemoveAt(lines.Count - 1);
        var stamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm");
        lines.Add("# [LeiMeng] generated by LeiMeng Launcher from larp controls.ini at " + stamp);
        lines.Add("# [LeiMeng] source: " + controls);
        lines.Add("# [LeiMeng] mapped " + mapped.Count + " slots: " + string.Join(", ", mapped.Select(s => s.Split('=')[0].Trim())));
        if (absent.Count > 0) lines.Add("# [LeiMeng] not in larp, kept vodka default: " + string.Join(", ", absent));
        lines.Add("# [LeiMeng] no slot in this vodka build: " + string.Join(", ", NoSlot));
        lines.Add("# [LeiMeng] in-game F10 -> Controls rewrites this file; next launch regenerates it from larp.");

        try
        {
            File.WriteAllLines(bindings, lines, new UTF8Encoding(false));
        }
        catch (Exception ex) { return (false, I18n.T("写 vodka 键位失败：") + ex.Message); }

        // 写完自检：任何非注释、非空行都必须含 =，否则 vodka 会整份拒绝解析 —— 回滚备份并明确报错。
        var bad = lines.FirstOrDefault(l =>
        {
            var t = l.Trim();
            return t.Length > 0 && t[0] != '#' && !t.Contains('=');
        });
        if (bad != null)
        {
            try { if (File.Exists(bindings + ".bak")) File.Copy(bindings + ".bak", bindings, true); } catch { }
            return (false, I18n.T("生成的 bindings.ini 有非法行（vodka 会整份忽略），已回滚：") + bad);
        }

        var msg = I18n.F("已按 larp 更新 vodka 键位：{0} 项（bindings.ini 备份为 .bak）", mapped.Count.ToString());
        if (absent.Count > 0) msg += I18n.T(" · larp 里没这几项，保持原值：") + string.Join("、", absent);
        return (true, msg);
    }

    /// <summary>读回 vodka 当前按键（键位同步对话框里点「读取 vodka」用 —— 只是看现状，写入永远以 larp 为准）。</summary>
    public static (bool ok, string message) ReadBack(AppConfig cfg)
    {
        var bindings = BindingsPath(cfg);
        if (!File.Exists(bindings)) return (false, I18n.T("没找到 vodka 的 bindings.ini：") + bindings);
        var ini = ReadIni(bindings);
        var parts = new List<string>();
        foreach (var (slot, _) in Map)
            if (ini.TryGetValue(slot, out var v) && v.Length > 0) parts.Add(slot + " = " + v);
        if (parts.Count == 0) return (false, I18n.T("vodka 的 bindings.ini 里没有可识别的槽：") + bindings);
        return (true, I18n.T("vodka 当前按键：") + string.Join(" · ", parts) + I18n.T("（写入方向永远以 larp 为准）"));
    }
}
