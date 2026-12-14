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
        // v1.34.26：Vodka 的按键是「虚拟手柄按钮 = 键」，语义与 larp 不同构；
        // A = 疾跑/确认（larp 的 crouch 项发 LS，按住 Shift 在游戏里是疾跑；同时保留 Enter 确认）
        ("Sprint", new[] { "crouch" }),
        ("RT", new[] { "shoot_key" }),
        ("LT", new[] { "aim_key" }),
        // v1.33.8-hotfix：槽位必须按「larp 项名 = 它发的虚拟按钮」换算，不能按同名对同名。
        // larp 的 F10 -> Controls 面板写得明明白白：Sprint(A) / Jump(X) / Reload+Cancel(B) /
        // Crouch+Horn(LS) / Enter+CarFire(Y) / Interact(D-pad Right) / WeaponWheel(LB) / Cover(RB)。
        // 以前按同名写，于是 A 槽拿到 jump（近战键 X）、B 槽拿到 cancel（Backspace）、
        // X 槽拿到 reload（Ctrl）—— 玩家按空格不跳、按 Ctrl 不蹲、按 X 反而跳。
        ("A", new[] { "crouch", "confirm" }),
        ("B", new[] { "reload", "cancel" }),
        ("X", new[] { "sprint", "jump" }),
        ("Y", new[] { "enter_vehicle" }),
        ("LB", new[] { "weapon_wheel" }),
        ("RB", new[] { "cover" }),
        // v1.34.26：LS = 蹲/潜行，取 larp reload 项的第一键 Ctrl（第二键 R 归 B 槽）
        ("LS", new[] { "reload" }),
        ("RS", new[] { "right_stick_drag" }),
        // v1.34.26：投掷（显示弧线）= larp cover 项的第二个键（H），进 Vodka 的 QuickThrow 槽
        ("QuickThrow", new[] { "cover" }),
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
        // v1.34.26：互动是 D-pad Right（E），和方向键右一起写进这一槽 —— vodka 默认也是 E, Right。
        ("DpadRight", new[] { "dpad_right", "interact" }),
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

    /// <summary>larp 有、而 vodka 这版 bindings.ini 没有对应槽的语义项 —— 只在注释里列出来，不动 vodka 的值。</summary>
    private static readonly string[] NoSlot =
    {
        "look_behind", "map", "horn", "quick_throw", "lmb_melee", "left_stick_drag", "stick_drag_range", "cancel",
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
                if (!larp.TryGetValue(lk, out var raw) || raw.Length == 0) continue;
                foreach (var part in raw.Split(','))
                {
                    var v = Normalize(part);
                    if (v.Length > 0 && !values.Contains(v)) values.Add(v);
                }
            }
            // v1.34.26：同一个 larp 动作拆给多个 Vodka 槽 —— 先按槽挑出属于自己的键：
            //   B（Reload/Cancel）只吃 R/Backspace，Ctrl 归 LS（蹲/潜行）
            //   X（Jump/Melee）只吃 Space/X，R 归 B（换弹）
            //   LS（Crouch/Gear）= reload 第一键 Ctrl；RB（Cover）= cover 第一键 C
            //   QuickThrow（投掷）= cover 第二键 H
            if (slot == "B") values.RemoveAll(v => v.Equals("Ctrl", StringComparison.OrdinalIgnoreCase));
            else if (slot == "X") values.RemoveAll(v => v.Equals("R", StringComparison.OrdinalIgnoreCase));
            else if (slot == "LS" || slot == "RB") { if (values.Count > 1) values.RemoveRange(1, values.Count - 1); }
            else if (slot == "QuickThrow")
            {
                var q = values.Count >= 2 ? values[1] : "";
                values.Clear();
                if (q.Length > 0) values.Add(q);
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
            if (!Map.Any(m => m.Slot.Equals(key, StringComparison.OrdinalIgnoreCase))) return false;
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
