using System.Text.Json;
using System.Text.Json.Serialization;

namespace LeiMeng.Core;

public sealed class InputAction
{
    public string Key = "";
    public string Name = "";
    public string Group = "";
    public InputAction() { }
    public InputAction(string key, string name, string group) { Key = key; Name = name; Group = group; }
}

/// <summary>
/// 按键设置：键鼠 / Xbox 手柄映射到键鼠 / PS 手柄映射到键鼠。
/// 键盘表与 Foxhound 的 controls.txt 双向互通（导入导出），三套表都存在 input.map.json。
/// </summary>
public sealed class InputMap
{
    public const string Keyboard = "keyboard";
    public const string Xbox = "xbox";
    public const string PlayStation = "ps";

    public static readonly InputAction[] Actions =
    {
        new("move_up",    "前进",        "移动"),
        new("move_down",  "后退",        "移动"),
        new("move_left",  "左移",        "移动"),
        new("move_right", "右移",        "移动"),
        new("look_up",    "视角上",      "视角"),
        new("look_down",  "视角下",      "视角"),
        new("look_left",  "视角左",      "视角"),
        new("look_right", "视角右",      "视角"),
        new("menu",       "菜单 / 暂停", "界面"),
        new("view",       "切换视角",    "界面"),
        new("up",         "向上",        "界面"),
        new("down",       "向下",        "界面"),
        new("left",       "向左",        "界面"),
        new("right",      "向右",        "界面"),
        new("a",          "确认 / 互动", "动作"),
        new("b",          "取消 / 返回", "动作"),
        new("x",          "动作 X",      "动作"),
        new("y",          "动作 Y",      "动作"),
        new("lb",         "左肩键",      "扳机"),
        new("rb",         "右肩键",      "扳机"),
        new("lt",         "左扳机",      "扳机"),
        new("rt",         "右扳机",      "扳机"),
        new("ls",         "左摇杆按下",  "摇杆"),
        new("rs",         "右摇杆按下",  "摇杆"),
    };

    /// <summary>Xbox 手柄：把每个手柄按钮映射到一个键鼠输入。</summary>
    public static readonly InputAction[] XboxActions =
    {
        new("xA",      "A",             "按钮"),
        new("xB",      "B",             "按钮"),
        new("xX",      "X",             "按钮"),
        new("xY",      "Y",             "按钮"),
        new("xLB",     "LB 左肩键",     "肩键扳机"),
        new("xRB",     "RB 右肩键",     "肩键扳机"),
        new("xLT",     "LT 左扳机",     "肩键扳机"),
        new("xRT",     "RT 右扳机",     "肩键扳机"),
        new("xLS",     "LS 左摇杆按下", "摇杆"),
        new("xRS",     "RS 右摇杆按下", "摇杆"),
        new("xStart",  "Start / 菜单",  "系统"),
        new("xBack",   "Back / 视角",   "系统"),
        new("xDpadUp", "方向键 上",     "方向键"),
        new("xDpadDn", "方向键 下",     "方向键"),
        new("xDpadLf", "方向键 左",     "方向键"),
        new("xDpadRt", "方向键 右",     "方向键"),
        new("xStickL", "左摇杆 推杆",   "摇杆"),
        new("xStickR", "右摇杆 推杆",   "摇杆"),
    };

    /// <summary>PS 手柄：把每个 DualSense 按钮映射到一个键鼠输入。</summary>
    public static readonly InputAction[] PsActions =
    {
        new("pCross",    "× 交叉",       "按钮"),
        new("pCircle",   "○ 圆圈",       "按钮"),
        new("pSquare",   "□ 方块",       "按钮"),
        new("pTriangle", "△ 三角",       "按钮"),
        new("pL1",       "L1",           "肩键扳机"),
        new("pR1",       "R1",           "肩键扳机"),
        new("pL2",       "L2",           "肩键扳机"),
        new("pR2",       "R2",           "肩键扳机"),
        new("pL3",       "L3 左摇杆按下", "摇杆"),
        new("pR3",       "R3 右摇杆按下", "摇杆"),
        new("pOptions",  "Options",      "系统"),
        new("pCreate",   "Create",       "系统"),
        new("pDpadUp",   "方向键 上",    "方向键"),
        new("pDpadDn",   "方向键 下",    "方向键"),
        new("pDpadLf",   "方向键 左",    "方向键"),
        new("pDpadRt",   "方向键 右",    "方向键"),
        new("pStickL",   "左摇杆 推杆",  "摇杆"),
        new("pStickR",   "右摇杆 推杆",  "摇杆"),
    };

    /// <summary>键鼠可选输入。</summary>
    public static readonly string[] KeyCandidates =
    {
        "未绑定", "鼠标移动", "鼠标左键", "鼠标右键", "鼠标中键", "鼠标侧键1", "鼠标侧键2", "滚轮上", "滚轮下",
        "W", "A", "S", "D", "Q", "E", "R", "F", "V", "T", "G", "X", "Y", "Z", "C", "P",
        "1", "2", "3", "4", "5", "6",
        "LShift", "LCtrl", "LAlt", "Space", "Tab", "Enter", "Esc", "Backspace",
        "↑", "↓", "←", "→", "Home", "End", "PgUp", "PgDn",
    };

    public Dictionary<string, string> KeyboardMap { get; set; } = new();
    public Dictionary<string, string> XboxMap { get; set; } = new();
    /// <summary>v1.33.2-hotfix：每个手柄按钮「最后被改的是哪条动作」，形如 "drive#加速"（方案 Id + 动作名）。
    /// 层文件（bindings.ini / controls.txt）一个按钮只有一个键位槽，写回时按它取键 —— 否则载具方案里改的键
    /// 永远被徒步方案的开枪键顶掉，写回层就等于没改。</summary>
    public Dictionary<string, string> PadOwner { get; set; } = new();

    /// <summary>v1.33.2-hotfix2：按键设置页里「用户改过的动作」翻成 larp controls.ini 的项（jump / crouch / sprint …）。
    /// 每次保存时由 ControlScheme.BuildLarpOverrides 重建，不写进 json。</summary>
    [JsonIgnore]
    public Dictionary<string, string> LarpOverrides { get; set; } = new();

    public Dictionary<string, string> PsMap { get; set; } = new();
    public double Sensitivity { get; set; } = 1.0;
    public double Deadzone { get; set; } = 0.2;
    public bool InvertY { get; set; }
    public bool MouseLook { get; set; } = true;

    /// <summary>v1.34.25：键位迁移版本号（2 = Y 键已从 P 改回 F）。</summary>
    public int Rev { get; set; }

    private static readonly JsonSerializerOptions Opts = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static string File => Path.Combine(AppPaths.BaseDir, "input.map.json");

    public static InputMap Load()
    {
        InputMap? m = null;
        try
        {
            if (System.IO.File.Exists(File))
                m = JsonSerializer.Deserialize<InputMap>(System.IO.File.ReadAllText(File), Opts);
        }
        catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("读取 input.map.json 失败：") + ex.Message); }
        m ??= new InputMap();
        m.FillMissing();
        if (m.Migrate()) m.Save();
        return m;
    }

    /// <summary>v1.34.25：v1.34.18 把 Y 键默认改成 P（xY / pTriangle），现在按用户要求改回 F —— 老配置里还是 P 的这里自动换过来，自己改成别的键就不动。</summary>
    public bool Migrate()
    {
        if (Rev >= 2) return false;
        Rev = 2;
        bool changed = false;
        if (XboxMap.TryGetValue("xY", out var xy) && string.Equals(xy, "P", StringComparison.OrdinalIgnoreCase))
        { XboxMap["xY"] = "F"; changed = true; }
        if (PsMap.TryGetValue("pTriangle", out var pt) && string.Equals(pt, "P", StringComparison.OrdinalIgnoreCase))
        { PsMap["pTriangle"] = "F"; changed = true; }
        return changed;
    }

    /// <summary>v1.34.25：把 LarpCity 的 controls.ini 改回「F 上车、P 切人物」——
    /// enter_vehicle（手柄 Y）P → F；dpad_down（方向键下）N → P；jump（手柄 X，近战/换弹）只有 X 的补上 R。
    /// 逐项独立判断，只改「原值确实是错误默认值」的那一项（玩家自己改过的键不动）；改完备份 .bak，
    /// 再按新值重生成 vodka 的 bindings.ini（v1.34.20 的行为：Vodka 键位跟 LarpCity 同步），界面与游戏里立刻一致。</summary>
    public static string? MigrateLayerKeys(AppConfig cfg)
    {
        try
        {
            var dir = string.IsNullOrWhiteSpace(cfg.LarpDir) ? cfg.LarpHome : cfg.LarpDir;
            if (string.IsNullOrWhiteSpace(dir)) return null;
            var path = System.IO.Path.Combine(dir, "controls.ini");
            if (!System.IO.File.Exists(path)) return null;
            var lines = System.IO.File.ReadAllLines(path);
            bool changed = false;
            var notes = new List<string>();
            for (int i = 0; i < lines.Length; i++)
            {
                var t = lines[i].Trim();
                if (t.Length == 0 || t[0] == '#' || t[0] == ';') continue;
                int eq = t.IndexOf('=');
                if (eq <= 0) continue;
                var name = t.Substring(0, eq).Trim();
                var v = t.Substring(eq + 1).Trim();
                if (name.Equals("enter_vehicle", StringComparison.OrdinalIgnoreCase) && v.Equals("P", StringComparison.OrdinalIgnoreCase))
                {
                    lines[i] = name + " = F";
                    changed = true;
                    notes.Add("手柄 Y（上车）从 P 改回 F");
                    continue;
                }
                if (name.Equals("dpad_down", StringComparison.OrdinalIgnoreCase) && v.Equals("N", StringComparison.OrdinalIgnoreCase))
                {
                    lines[i] = name + " = P";
                    changed = true;
                    notes.Add("方向键下（切换人物）从 N 改回 P");
                    continue;
                }
                var cu = v.Replace(" ", "").ToUpperInvariant();
                if (name.Equals("jump", StringComparison.OrdinalIgnoreCase) && (cu == "X" || cu == "X,R" || cu == "R,X"))
                {
                    // v1.34.26：R 属于虚拟 B（reload），不属于虚拟 X（jump/近战）—— X 只留近战
                    lines[i] = "jump = X";
                    changed = true;
                    notes.Add("近战回到 X（R 移到 B 槽做换弹）");
                    continue;
                }
                if (name.Equals("reload", StringComparison.OrdinalIgnoreCase) && (cu == "CTRL" || cu == "R" || cu == "CTRL,R" || cu == "R,CTRL"))
                {
                    // v1.34.26：B 槽（Reload/Crouch/Back）同时承载 Ctrl 蹲/潜行与 R 换弹
                    lines[i] = "reload = CTRL, R";
                    changed = true;
                    notes.Add("换弹写进 B 槽：reload = CTRL, R（Ctrl 蹲/潜行、R 换弹）");
                    continue;
                }
                // v1.34.26：LarpCity 定稿 —— 找掩护 C、投掷/显示弧线 H（两者都发虚拟 RB，写成 "C, H"）；
                // 向后看原来在 H，与投掷撞键，挪到 G。只改旧默认值，玩家自定义的不动。
                if (name.Equals("cover", StringComparison.OrdinalIgnoreCase) && (cu == "Q" || cu == "G,C" || cu == "C,G"))
                {
                    lines[i] = "cover = C, H";
                    changed = true;
                    notes.Add("找掩护/投掷（手柄 RB）改成 C, H");
                    continue;
                }
                if (name.Equals("look_behind", StringComparison.OrdinalIgnoreCase) && cu == "H")
                {
                    lines[i] = "look_behind = G";
                    changed = true;
                    notes.Add("向后看从 H 挪到 G（H 让给投掷）");
                }
            }
            if (changed)
            {
                try { System.IO.File.Copy(path, path + ".bak", true); } catch { }
                System.IO.File.WriteAllLines(path, lines);
                foreach (var n in notes) Logger.Info("[keys] " + n + " 已写回：" + path);
            }
            try { VodkaKeys.SyncFromLarp(cfg); } catch (Exception ex) { Logger.Warn("[keys] 同步 vodka 键位失败：" + ex.Message); }
            return changed ? path : null;
        }
        catch (Exception ex) { Logger.Warn("[keys] 改层键位失败：" + ex.Message); return null; }
    }

    public void Save()
    {
        try { System.IO.File.WriteAllText(File, JsonSerializer.Serialize(this, Opts)); }
        catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("保存 input.map.json 失败：") + ex.Message); }
    }

    public static InputAction[] ActionsOf(string device) => device switch
    {
        Xbox => XboxActions,
        PlayStation => PsActions,
        _ => Actions
    };

    public Dictionary<string, string> MapOf(string device)
    {
        var map = device switch
        {
            Xbox => XboxMap,
            PlayStation => PsMap,
            _ => KeyboardMap
        };
        return map;
    }

    public static string DeviceName(string device) => device switch
    {
        Xbox => "Xbox 手柄",
        PlayStation => "PS 手柄",
        _ => "键鼠"
    };

    private void FillMissing()
    {
        var kd = FoxhoundDefaults();
        foreach (var a in Actions)
            if (!KeyboardMap.ContainsKey(a.Key)) KeyboardMap[a.Key] = kd.TryGetValue(a.Key, out var v) ? v : "未绑定";

        var xd = new Dictionary<string, string>
        {
            // v1.34.18：Y（游戏里是「切换人物」）原来默认绑 F，和奔跑 / 离开载具撞键，改成 P
            ["xA"] = "Enter", ["xB"] = "Esc", ["xX"] = "R", ["xY"] = "F",
            ["xLB"] = "Q", ["xRB"] = "E", ["xLT"] = "鼠标右键", ["xRT"] = "鼠标左键",
            ["xLS"] = "LShift", ["xRS"] = "V", ["xStart"] = "Esc", ["xBack"] = "Tab",
            ["xDpadUp"] = "↑", ["xDpadDn"] = "↓", ["xDpadLf"] = "←", ["xDpadRt"] = "→",
            ["xStickL"] = "W", ["xStickR"] = "鼠标移动"
        };
        foreach (var a in XboxActions)
            if (!XboxMap.ContainsKey(a.Key)) XboxMap[a.Key] = xd.TryGetValue(a.Key, out var v) ? v : "未绑定";

        var pd = new Dictionary<string, string>
        {
            ["pCross"] = "Enter", ["pCircle"] = "Esc", ["pSquare"] = "R", ["pTriangle"] = "F",
            ["pL1"] = "Q", ["pR1"] = "E", ["pL2"] = "鼠标右键", ["pR2"] = "鼠标左键",
            ["pL3"] = "LShift", ["pR3"] = "V", ["pOptions"] = "Esc", ["pCreate"] = "Tab",
            ["pDpadUp"] = "↑", ["pDpadDn"] = "↓", ["pDpadLf"] = "←", ["pDpadRt"] = "→",
            ["pStickL"] = "W", ["pStickR"] = "鼠标移动"
        };
        foreach (var a in PsActions)
            if (!PsMap.ContainsKey(a.Key)) PsMap[a.Key] = pd.TryGetValue(a.Key, out var v) ? v : "未绑定";
    }

    public void ResetDevice(string device)
    {
        MapOf(device).Clear();
        FillMissing();
    }

    // ---------------- Foxhound controls.txt 互通 ----------------

    /// <summary>Foxhound controls.txt 里的手柄按钮名 → 本表按键名。</summary>
    public static readonly (string Game, string Key)[] FoxhoundXboxPairs =
    {
        ("a", "xA"), ("b", "xB"), ("x", "xX"), ("y", "xY"),
        ("lb", "xLB"), ("rb", "xRB"), ("lt", "xLT"), ("rt", "xRT"),
        ("ls", "xLS"), ("rs", "xRS"), ("menu", "xStart"), ("view", "xBack"),
        ("up", "xDpadUp"), ("down", "xDpadDn"), ("left", "xDpadLf"), ("right", "xDpadRt"),
    };

    /// <summary>从游戏（Foxhound controls.txt）读出手柄按键 → 键鼠的实际绑定。</summary>
    public (bool ok, string message) ImportXboxFromGame()
    {
        try
        {
            if (!System.IO.File.Exists(FoxhoundControlsPath))
                return (false, "没找到游戏键位文件：" + FoxhoundControlsPath);
            int n = 0;
            foreach (var raw in System.IO.File.ReadAllLines(FoxhoundControlsPath))
            {
                var parts = raw.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 2) continue;
                var key = "";
                foreach (var pair in FoxhoundXboxPairs)
                    if (pair.Game == parts[0]) { key = pair.Key; break; }
                if (key.Length == 0) continue;
                if (!int.TryParse(parts[1], System.Globalization.NumberStyles.HexNumber, null, out var vk)) continue;
                XboxMap[key] = VkName(vk);
                n++;
            }
            if (n == 0) return (false, "文件里没有手柄按键行");
            Save();
            return (true, LeiMeng.Core.I18n.F("已从游戏读取 {0} 项 Xbox 按键", (n)));
        }
        catch (Exception ex) { return (false, "读取失败：" + ex.Message); }
    }

    /// <summary>把手柄映射写回游戏 controls.txt（先备份），只改 VK，保留第三列标志位。</summary>
    public (bool ok, string message) ExportXboxToGame()
    {
        try
        {
            if (!System.IO.File.Exists(FoxhoundControlsPath))
                return (false, "没找到游戏键位文件：" + FoxhoundControlsPath);
            var lines = System.IO.File.ReadAllLines(FoxhoundControlsPath).ToList();
            System.IO.File.Copy(FoxhoundControlsPath, FoxhoundControlsPath + ".leimeng.bak", true);
            int n = 0;
            for (int i = 0; i < lines.Count; i++)
            {
                var parts = lines[i].Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 2) continue;
                var key = "";
                foreach (var pair in FoxhoundXboxPairs)
                    if (pair.Game == parts[0]) { key = pair.Key; break; }
                if (key.Length == 0) continue;
                if (!XboxMap.TryGetValue(key, out var name) || string.IsNullOrWhiteSpace(name) || name == "未绑定") continue;
                if (!KeyToVk.TryGetValue(name, out var vk)) continue;
                parts[1] = vk.ToString("X2");
                lines[i] = string.Join(' ', parts);
                n++;
            }
            System.IO.File.WriteAllLines(FoxhoundControlsPath, lines);
            return n > 0
                ? (true, LeiMeng.Core.I18n.F("已写回 {0} 项 Xbox 按键到游戏（原文件备份 controls.txt.leimeng.bak）", (n)))
                : (false, "没有可写回的按键");
        }
        catch (Exception ex) { return (false, "写回失败：" + ex.Message); }
    }

    private static readonly Dictionary<string, int> KeyToVk = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Backspace"] = 0x08, ["Tab"] = 0x09, ["Enter"] = 0x0D, ["Esc"] = 0x1B, ["Space"] = 0x20,
        ["↑"] = 0x26, ["↓"] = 0x28, ["←"] = 0x25, ["→"] = 0x27,
        ["LShift"] = 0x10, ["LCtrl"] = 0x11, ["LAlt"] = 0x12,
        // v1.34.18：字母补全 —— 原来缺 B I J K L M N O P U，写回层时这些键会变成 0x00（未绑定）
        ["Q"] = 0x51, ["W"] = 0x57, ["E"] = 0x45, ["R"] = 0x52, ["T"] = 0x54, ["Y"] = 0x59,
        ["U"] = 0x55, ["I"] = 0x49, ["O"] = 0x4F, ["P"] = 0x50, ["A"] = 0x41, ["S"] = 0x53, ["D"] = 0x44,
        ["F"] = 0x46, ["G"] = 0x47, ["H"] = 0x48, ["J"] = 0x4A, ["K"] = 0x4B, ["L"] = 0x4C,
        ["X"] = 0x58, ["C"] = 0x43, ["V"] = 0x56, ["Z"] = 0x5A, ["B"] = 0x42, ["N"] = 0x4E, ["M"] = 0x4D,
        ["1"] = 0x31, ["2"] = 0x32, ["3"] = 0x33, ["4"] = 0x34, ["5"] = 0x35, ["6"] = 0x36,
        ["Home"] = 0x24, ["End"] = 0x23, ["PgUp"] = 0x21, ["PgDn"] = 0x22,
        ["鼠标左键"] = 0x01, ["鼠标右键"] = 0x02, ["鼠标中键"] = 0x04, ["鼠标移动"] = 0x00
    };

    public static string VkName(int vk)
    {
        foreach (var kv in KeyToVk)
            if (kv.Value == vk && vk != 0x00) return kv.Key;
        return vk == 0 ? "未绑定" : "VK_" + vk.ToString("X2");
    }

    public static string FoxhoundControlsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "foxhound", "controls.txt");

    /// <summary>默认键位来自 Foxhound controls.txt；读不到时用内置默认。</summary>
    public static Dictionary<string, string> FoxhoundDefaults()
    {
        var map = FallbackDefaults();
        try
        {
            if (!System.IO.File.Exists(FoxhoundControlsPath)) return map;
            foreach (var raw in System.IO.File.ReadAllLines(FoxhoundControlsPath))
            {
                var parts = raw.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 2) continue;
                if (parts[0] is "mouse" or "sensitivity" or "invert_y" or "deadzone" or "curve" or "full_at") continue;
                if (!int.TryParse(parts[1], System.Globalization.NumberStyles.HexNumber, null, out var vk)) continue;
                map[parts[0]] = VkName(vk);
            }
        }
        catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("读取 Foxhound 键位失败：") + ex.Message); }
        return map;
    }

    private static Dictionary<string, string> FallbackDefaults() => new()
    {
        ["menu"] = "Esc", ["view"] = "Tab", ["a"] = "Enter", ["b"] = "Backspace",
        ["x"] = "X", ["y"] = "Y", ["up"] = "↑", ["down"] = "↓", ["left"] = "←", ["right"] = "→",
        ["lb"] = "Q", ["rb"] = "E", ["ls"] = "F", ["rs"] = "H", ["lt"] = "Z", ["rt"] = "C",
        ["move_up"] = "W", ["move_down"] = "S", ["move_left"] = "A", ["move_right"] = "D",
        ["look_up"] = "I", ["look_down"] = "K", ["look_left"] = "J", ["look_right"] = "L"
    };

    /// <summary>把 Foxhound 的 26 行键位读进键盘表。</summary>
    public (bool ok, string message) ImportFoxhound()
    {
        try
        {
            if (!System.IO.File.Exists(FoxhoundControlsPath)) return (false, "没有找到 Foxhound 键位文件：" + FoxhoundControlsPath);
            var map = FoxhoundDefaults();
            int n = 0;
            foreach (var a in Actions)
                if (map.TryGetValue(a.Key, out var v)) { KeyboardMap[a.Key] = v; n++; }
            Save();
            return (true, LeiMeng.Core.I18n.F("已从 Foxhound 读取 {0} 项键位", (n)));
        }
        catch (Exception ex) { return (false, "导入失败：" + ex.Message); }
    }

    /// <summary>把键盘表写回 Foxhound controls.txt，让 Foxhound 层也用同一套键位。</summary>
    public (bool ok, string message) ExportFoxhound()
    {
        try
        {
            var lines = new List<string>();
            foreach (var a in Actions)
            {
                if (!KeyboardMap.TryGetValue(a.Key, out var name)) continue;
                if (!KeyToVk.TryGetValue(name, out var vk)) vk = 0;
                lines.Add($"{a.Key} {vk:X2} 00");
            }
            lines.Add("mouse " + (MouseLook ? "1" : "0"));
            lines.Add("sensitivity " + Sensitivity.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
            lines.Add("invert_y " + (InvertY ? "1" : "0"));
            lines.Add("deadzone " + Deadzone.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
            lines.Add("curve 1");
            lines.Add("full_at 1200");

            var dir = Path.GetDirectoryName(FoxhoundControlsPath)!;
            Directory.CreateDirectory(dir);
            if (System.IO.File.Exists(FoxhoundControlsPath))
                System.IO.File.Copy(FoxhoundControlsPath, FoxhoundControlsPath + ".leimeng.bak", true);
            System.IO.File.WriteAllLines(FoxhoundControlsPath, lines);
            return (true, "已写入 Foxhound 键位（原文件备份为 controls.txt.leimeng.bak）");
        }
        catch (Exception ex) { return (false, "写入失败：" + ex.Message); }
    }

    // ---------------- v1.27.0：larp controls.ini 互通 ----------------
    // larp 的键位文件是 E:\Larp\controls.ini，格式「name = value」，值是 SHIFT / CTRL / SPACE 这类大写记号或单字母；
    // 和 victory 的「name VK 00」完全不同，也和 Darner 的「按钮 = 键1, 键2」不同，所以单独一套读写。

    /// <summary>larp 的程序目录；对话框读到 AppConfig.LarpDir 后同步过来（默认 E:\Larp）。</summary>
    public static string LarpDir { get; set; } = AppPaths.FallbackDir(@"E:\Larp", "Larp");

    public static string LarpControlsPath => Path.Combine(LarpDir, "controls.ini");

    // v1.33.12：vodka 的按键文件 —— 与 larp 不同构（PascalCase 虚拟手柄按钮 → 键/鼠标），
    // 由 Core/VodkaKeys.cs 从 larp 的 controls.ini 生成，以 larp 为准。
    public static string VodkaDir { get; set; } = AppPaths.FallbackDir(@"E:\Vodka", "Vodka");
    public static string VodkaBindingsPath => Path.Combine(VodkaDir, "bindings.ini");

    /// <summary>v1.28.4：larp 的语义项 → 本表键名。只保留语义真的对得上的几项 ——
    /// 以前 jump→x（近战）、crouch→ls、sprint→rs、reload→rb 都是硬凑，写进去会把 larp 自带的
    /// jump=SPACE / crouch=CTRL / sprint=SHIFT / reload=R 顶成怪键，用户按空格就不跳了。
    /// 没列进来的（confirm / cancel / enter_vehicle / weapon_wheel / look_behind / pause / map …）
    /// 一律保留 controls.example.ini 的默认值，按 M 出地图靠的就是这一条。</summary>
    public static readonly (string Game, string Key)[] LarpPairs =
    {
        ("move_up", "move_up"), ("move_down", "move_down"), ("move_left", "move_left"), ("move_right", "move_right"),
        ("dpad_up", "up"), ("dpad_left", "left"), ("dpad_right", "right"),
        // v1.33.2-hotfix4：语义项（sprint / jump / reload / crouch / interact / cover / aim_key / menu）
        // 一律不再按「Xbox 按钮 → 同名项」机械写 —— larp 的项名是虚拟按钮的标签（sprint = A、
        // jump = X、reload = B、crouch = LS …），跟游戏动作全错位。这些项改由
        // ControlScheme.BuildLarpOverrides 按「游戏动作」写，在 ExportLarp 里后写、覆盖这里。
        // view / shoot_key / weapon_wheel / look_behind 也不在这里写：保留 larp 自带 V / X / TAB / C。
    };

    /// <summary>v1.28.4：larp 认的全部键（等于它自带 controls.example.ini 的内容）。
    /// controls.example.ini 不在时用它兜底生成 controls.ini。</summary>
    public static readonly (string Name, string Value)[] LarpDefaults =
    {
        // v1.33.7：喇叭 / 大灯 / 载具里 W-S 油门刹车都挂在 keyboard_driving 上，不开这个开关它们全不生效
        ("keyboard_driving", "1"),
        // v1.33.7-hotfix：鼠标左键在徒手时也打拳（虚拟 X = 快速攻击），有枪时仍是 RT 开火。
        ("lmb_melee", "1"),
        ("sensitivity", "1.0"), ("invert_y", "0"), ("wheel_invert", "0"), ("vehicle_auto_center", "1"),
        ("move_up", "W"), ("move_down", "S"), ("move_left", "A"), ("move_right", "D"),
        ("sprint", "SPACE"), ("confirm", "ENTER"), ("jump", "X"), ("reload", "CTRL, R"),
        // v1.33.7-hotfix6：武器轮（切手雷的唯一入口）从 TAB 换到鼠标侧键 —— 按住侧键拨轮盘比 TAB+鼠标顺手，
        // 拇指就在鼠标上，选完松手即装备，之后按 G（虚拟 RB）连扔。
        // v1.34.25：enter_vehicle（手柄 Y）改回 F = 上车；方向键下（切人物）改回 P —— 与 LarpCity 用户要求一致
        ("cancel", "BACKSPACE"), ("enter_vehicle", "F"), ("interact", "E"), ("weapon_wheel", "MOUSE4"),
        ("cover", "C"), ("crouch", "SHIFT"), ("look_behind", "G"), ("view", "V"),
        ("menu", "ESC"), ("pause", "F11"), ("map", "M"), ("aim_key", "Z"), ("shoot_key", "X"),
        ("dpad_up", "UP"), ("dpad_down", "P"), ("dpad_left", "LEFT"), ("dpad_right", "RIGHT"),
        // v1.33.7-hotfix7：撬锁到底是左摇杆还是右摇杆说不准，两条都备好 —— 左 = 撬锁键（鼠标中键），
        // 右 = 鼠标侧键 1，按着不动就试另一个；larp 的示例里这两个拖动项本来就分别占 Mouse4 / Mouse5。
        ("right_stick_drag", "MOUSE5"),
    };

    /// <summary>v1.28.4：确保 larp 的 controls.ini 存在 —— larp 没有这个文件就不读键鼠映射，
    /// 直接退回内置默认（M 不是地图、空格不跳）。已有就不动，绝不覆盖用户改过的键。
    /// 基底优先用 larp 自带的 controls.example.ini（连注释一起搬），没有就用 LarpDefaults。</summary>
    public static (bool ok, string message) EnsureLarpControls(string? dir = null)
    {
        try
        {
            var d = string.IsNullOrWhiteSpace(dir) ? LarpDir : dir!;
            var path = Path.Combine(d, "controls.ini");
            if (System.IO.File.Exists(path)) return (true, "controls.ini 已存在，没动它");
            Directory.CreateDirectory(d);
            var example = Path.Combine(d, "controls.example.ini");
            if (System.IO.File.Exists(example))
            {
                System.IO.File.Copy(example, path, false);
                return (true, "已按 controls.example.ini 生成 controls.ini（map = M / jump = SPACE 全在）");
            }
            var lines = new List<string> { "; larp controls.ini（由蕾萌启动器生成，基底 = larp 自带默认键位）" };
            foreach (var (n, v) in LarpDefaults) lines.Add(n + " = " + v);
            System.IO.File.WriteAllText(path, string.Join("\n", lines) + "\n");
            return (true, "已生成默认 controls.ini（共 " + LarpDefaults.Length + " 项）");
        }
        catch (Exception ex) { return (false, "生成 larp controls.ini 失败：" + ex.Message); }
    }

    private static string FromLarpToken(string v)
    {
        var t = (v ?? "").Trim();
        var up = t.ToUpperInvariant();
        switch (up)
        {
            case "SHIFT": return "LShift";
            case "CTRL": case "CONTROL": return "LCtrl";
            case "ALT": return "LAlt";
            case "SPACE": return "Space";
            case "ENTER": case "RETURN": return "Enter";
            case "TAB": return "Tab";
            case "ESC": case "ESCAPE": return "Esc";
            case "BACKSPACE": return "Backspace";
            case "UP": return "↑";
            case "DOWN": return "↓";
            case "LEFT": return "←";
            case "RIGHT": return "→";
            case "LMB": case "MOUSE1": return "鼠标左键";
            case "RMB": case "MOUSE2": return "鼠标右键";
            case "MMB": case "MOUSE3": return "鼠标中键";
        }
        return t.Length == 1 ? t.ToUpperInvariant() : "";
    }

    /// <summary>v1.33.2-hotfix2：把本表键名转成 larp 记号的公开入口（ControlScheme 要把方案里的键翻成 controls.ini）。</summary>
    public static string? LarpToken(string ours) => ToLarpToken(ours);

    /// <summary>本表键名 → larp 的记号；返回 null 表示 larp 认不了（滚轮上下滚动、没有对应项的动作名）。</summary>
    private static string? ToLarpToken(string name)
    {
        switch (name)
        {
            case "LShift": return "SHIFT";
            case "LCtrl": return "CTRL";
            case "LAlt": return "ALT";
            case "Space": return "SPACE";
            case "Enter": return "ENTER";
            case "Tab": return "TAB";
            case "Esc": return "ESC";
            case "Backspace": return "BACKSPACE";
            case "↑": return "UP";
            case "↓": return "DOWN";
            case "←": return "LEFT";
            case "→": return "RIGHT";
            case "鼠标左键": return "LMB";
            case "鼠标右键": return "RMB";
            // v1.33.7-hotfix3：larp 认 Mouse1..Mouse5（示例与 F10 面板都这么写），中键 = Mouse3、
            // 侧键 = Mouse4 / Mouse5；滚轮上下滚动没有可绑项，只能绑滚轮按下（中键）。
            case "鼠标中键": return "MOUSE3";
            case "鼠标侧键1": return "MOUSE4";
            case "鼠标侧键2": return "MOUSE5";
        }
        return name.Length == 1 ? name.ToUpperInvariant() : null;
    }

    public (bool ok, string message) ImportLarp()
    {
        try
        {
            // v1.28.4：缺文件先按 controls.example.ini 生成，再读
            EnsureLarpControls();
            if (!System.IO.File.Exists(LarpControlsPath))
                return (false, "larp 的 controls.ini 生成失败，路径：" + LarpControlsPath);
            int n = 0;
            foreach (var raw in System.IO.File.ReadAllLines(LarpControlsPath))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
                var eq = line.IndexOf('=');
                if (eq <= 0) continue;
                var name = line.Substring(0, eq).Trim().ToLowerInvariant();
                var val = line.Substring(eq + 1).Trim();
                if (name == "sensitivity")
                {
                    if (double.TryParse(val, System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out var s) && s > 0) Sensitivity = s;
                    continue;
                }
                if (name == "invert_y") { InvertY = val == "1" || val.Equals("true", StringComparison.OrdinalIgnoreCase); continue; }
                var key = "";
                foreach (var pair in LarpPairs)
                    if (pair.Game == name) { key = pair.Key; break; }
                if (key.Length == 0) continue;
                var ours = FromLarpToken(val);
                if (ours.Length == 0) continue;
                KeyboardMap[key] = ours;
                n++;
            }
            Save();
            return (true, "已从 larp 读取 " + n + " 项键位（controls.ini）");
        }
        catch (Exception ex) { return (false, "导入 larp 键位失败：" + ex.Message); }
    }

    public (bool ok, string message) ExportLarp()
    {
        try
        {
            // v1.28.4：文件不存在时先以 larp 自带 controls.example.ini 为基底生成 ——
            // 只写我们这几项会把 map / pause / enter_vehicle / weapon_wheel / look_behind / sensitivity 全丢掉
            EnsureLarpControls();
            var lines = new List<string>();
            if (System.IO.File.Exists(LarpControlsPath))
                lines.AddRange(System.IO.File.ReadAllLines(LarpControlsPath));
            else
                lines.Add("; larp controls.ini");

            int n = 0;
            foreach (var pair in LarpPairs)
            {
                if (!KeyboardMap.TryGetValue(pair.Key, out var ours)) continue;
                if (string.IsNullOrWhiteSpace(ours) || ours == "未绑定") continue;
                var token = ToLarpToken(ours);
                if (token == null) continue;
                var newLine = pair.Game + " = " + token;
                var idx = lines.FindIndex(l => l.Trim().Length > 0 && !l.Trim().StartsWith("#") && !l.Trim().StartsWith(";")
                    && l.Substring(0, Math.Max(0, l.IndexOf('='))).Trim().Equals(pair.Game, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0) lines[idx] = newLine; else lines.Add(newLine);
                n++;
            }
            // larp 认 sensitivity / invert_y 这两行，顺手写回去
            void Put(string name, string val)
            {
                var idx = lines.FindIndex(l => l.Trim().Length > 0 && !l.Trim().StartsWith("#") && !l.Trim().StartsWith(";")
                    && l.Substring(0, Math.Max(0, l.IndexOf('='))).Trim().Equals(name, StringComparison.OrdinalIgnoreCase));
                if (idx >= 0) lines[idx] = name + " = " + val; else lines.Add(name + " = " + val);
            }
            Put("sensitivity", Sensitivity.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
            Put("invert_y", InvertY ? "1" : "0");

            // v1.33.2-hotfix3：larp 只有在文件里写了 profile = custom 时，才把整份 controls.ini
            // 当成一套完整绑定来读。缺这一行它会拿内置 modern 布局（sprint=SPACE / jump=MOUSE3,B /
            // crouch=SHIFT / reload=CTRL / map 空）补齐并覆盖掉文件里的值 ——
            // 现象就是「启动器里改了键，游戏里按新键没反应，还是老键」。
            Put("profile", "custom");

            // v1.33.7：喇叭（horn）和大灯（headlights）是 larp 的 «keyboard driving» 附加项，
            // 只有 keyboard_driving = 1 时 F10 面板才会把它们列出来并生效。
            Put("keyboard_driving", "1");

            // v1.33.7-hotfix7：谜题拖拽的灵敏度 —— 400 是 larp 默认（从中心到满摇杆 400 计数），
            // 转锁芯这种小幅操作手感太钝，压到 200 让鼠标动一点就能把锁芯带动起来。
            Put("stick_drag_range", "200");

            // v1.33.7-hotfix：用户要「鼠标左键 = 开火 + 快速攻击」。有枪时 LMB 是 RT 开火，
            // 空手时同一个键也出拳（虚拟 X）。larp 认 lmb_melee / LARP_LMB_MELEE。
            Put("lmb_melee", "1");

            // v1.33.7-hotfix6：武器轮（切手雷的唯一入口）默认从 TAB 换到鼠标侧键。老玩家的
            // controls.ini 里早就有 weapon_wheel = TAB 这一行，下面的 LarpDefaults 只补缺项、
            // 不会覆盖已有行 —— 所以这里做一次性迁移：值仍是 larp 出厂默认的 TAB 才改成 MOUSE4，
            // 玩家自己挪过武器轮就别动。
            var wiOld = Idx("weapon_wheel");
            if (wiOld >= 0 && Val(lines[wiOld]).Equals("TAB", StringComparison.OrdinalIgnoreCase))
                lines[wiOld] = "weapon_wheel = MOUSE4";

            // v1.33.2-hotfix3：同样地，文件缺项也会继续沿用内置 modern 的怪键，
            // 所以把 larp 认的全部项一次写全，缺的按它 self 的 classic 默认补。
            foreach (var (dn, dv) in LarpDefaults)
            {
                if (dn == "sensitivity" || dn == "invert_y") continue;
                if (Idx(dn) >= 0) continue;
                lines.Add(dn + " = " + dv);
            }

            // v1.33.2-hotfix2：按键设置页改的是「动作级」（蹲下 / 跳跃 / 奔跑 / 向后看 …），
            // 而 LarpPairs 只覆盖键位表那几项 —— 不写这一段，用户在启动器改完、游戏里毫无变化。
            int extra = 0;
            foreach (var kv in LarpOverrides)
            {
                if (string.IsNullOrWhiteSpace(kv.Value)) continue;
                Put(kv.Key, kv.Value);
                extra++;
            }

            // v1.28.4：清理早期版本写坏的冲突项 —— 同一个键被两个语义项抢，
            // 按下去只可能触发其中一个，必须交回 larp 自己的默认值
            string Val(string line) { var i = line.IndexOf('='); return i < 0 ? "" : line.Substring(i + 1).Trim(); }
            int Idx(string name) => lines.FindIndex(l => l.Trim().Length > 0 && !l.Trim().StartsWith("#") && !l.Trim().StartsWith(";")
                && l.Substring(0, Math.Max(0, l.IndexOf('='))).Trim().Equals(name, StringComparison.OrdinalIgnoreCase));
            var vi = Idx("view"); var wi = Idx("weapon_wheel");
            if (vi >= 0 && wi >= 0 && Val(lines[vi]).Length > 0 && Val(lines[vi]).Equals(Val(lines[wi]), StringComparison.OrdinalIgnoreCase))
                lines[vi] = "view = V";
            var si = Idx("shoot_key"); var li = Idx("look_behind");
            if (si >= 0 && li >= 0 && Val(lines[si]).Length > 0 && Val(lines[si]).Equals(Val(lines[li]), StringComparison.OrdinalIgnoreCase))
                lines[si] = "shoot_key = X";

            var dir = Path.GetDirectoryName(LarpControlsPath)!;
            Directory.CreateDirectory(dir);
            if (System.IO.File.Exists(LarpControlsPath))
                System.IO.File.Copy(LarpControlsPath, LarpControlsPath + ".leimeng.bak", true);
            System.IO.File.WriteAllText(LarpControlsPath, string.Join("\n", lines) + "\n");
            return (true, "已写回 larp " + n + " 项键位（controls.ini，原文件备份 .leimeng.bak）"
                + (extra > 0 ? LeiMeng.Core.I18n.T(" · 另含方案动作 ") + extra + LeiMeng.Core.I18n.T(" 项") : ""));
        }
        catch (Exception ex) { return (false, "写回 larp 键位失败：" + ex.Message); }
    }

    // ---------------- v1.14.0：ReVIctory / Darner 键位互通 ----------------

    /// <summary>ReVIctory 与 Foxhound 是同一份 victory 二进制，controls.txt 格式完全一样（name VK 00），
    /// 只是按程序名放在自己目录下：%LOCALAPPDATA%\revictory\controls.txt。</summary>
    public static string RevictoryControlsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "revictory", "controls.txt");

    /// <summary>Darner 的数据目录；启动器读到 DarnerHome 后同步过来（默认 E:\Darner-Data）。</summary>
    public static string DarnerHome { get; set; } = AppPaths.FallbackDir(@"E:\Darner-Data", "Darner-Data");

    /// <summary>Darner 的键位文件：每行「按钮 = 键1, 键2」，另有 Sensitivity 一行。</summary>
    public static string DarnerBindingsPath => Path.Combine(DarnerHome, "bindings.ini");

    /// <summary>Darner bindings.ini 的按钮名 → 本表键位名（Darner 没有独立视角键，鼠标本身就控视角）。</summary>
    public static readonly (string Game, string Key)[] DarnerPairs =
    {
        ("MoveUp", "move_up"), ("MoveDown", "move_down"), ("MoveLeft", "move_left"), ("MoveRight", "move_right"),
        ("A", "a"), ("B", "b"), ("X", "x"), ("Y", "y"),
        ("LB", "lb"), ("RB", "rb"), ("LT", "lt"), ("RT", "rt"), ("LS", "ls"), ("RS", "rs"),
        ("Menu", "menu"), ("View", "view"),
        ("DpadUp", "up"), ("DpadDown", "down"), ("DpadLeft", "left"), ("DpadRight", "right"),
    };

    /// <summary>本表的按键名 → Darner 的叫法（大小写与拼写都不一样）。</summary>
    private static readonly Dictionary<string, string> ToDarnerName = new(StringComparer.OrdinalIgnoreCase)
    {
        ["鼠标左键"] = "Mouse1", ["鼠标右键"] = "Mouse2", ["鼠标中键"] = "Mouse3",
        ["LShift"] = "Shift", ["LCtrl"] = "Ctrl", ["LAlt"] = "Alt",
        ["↑"] = "Up", ["↓"] = "Down", ["←"] = "Left", ["→"] = "Right",
    };

    private static string? ToDarner(string ours)
    {
        if (ours == "鼠标移动" || ours == "未绑定") return null;   // Darner 没有「鼠标移动」这个键位
        return ToDarnerName.TryGetValue(ours, out var v) ? v : ours;
    }

    private static string? FromDarner(string game)
    {
        foreach (var kv in ToDarnerName)
            if (string.Equals(kv.Value, game, StringComparison.OrdinalIgnoreCase)) return kv.Key;
        return game;
    }

    /// <summary>把 Darner bindings.ini 的键位读进键盘表。</summary>
    public (bool ok, string message) ImportDarner()
    {
        try
        {
            if (!System.IO.File.Exists(DarnerBindingsPath)) return (false, "没有找到 Darner 键位文件：" + DarnerBindingsPath);
            int n = 0;
            foreach (var raw in System.IO.File.ReadAllLines(DarnerBindingsPath))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                var name = line.Substring(0, eq).Trim();
                string key = "";
                foreach (var pair in DarnerPairs)
                    if (string.Equals(pair.Game, name, StringComparison.OrdinalIgnoreCase)) { key = pair.Key; break; }
                if (key.Length == 0) continue;
                var first = line.Substring(eq + 1).Split(',')[0].Trim();
                var ours = FromDarner(first);
                if (ours == null) continue;
                KeyboardMap[key] = ours;
                n++;
            }
            if (n == 0) return (false, "bindings.ini 里没有能识别的按键行");
            Save();
            return (true, "已从 Darner 读取 " + n + " 项键位");
        }
        catch (Exception ex) { return (false, "读取失败：" + ex.Message); }
    }

    /// <summary>把键盘表写回 Darner bindings.ini（先备份，注释与其他行原样保留）。</summary>
    public (bool ok, string message) ExportDarner()
    {
        try
        {
            if (!System.IO.File.Exists(DarnerBindingsPath)) return (false, "没有找到 Darner 键位文件：" + DarnerBindingsPath);
            var lines = System.IO.File.ReadAllLines(DarnerBindingsPath).ToList();
            System.IO.File.Copy(DarnerBindingsPath, DarnerBindingsPath + ".leimeng.bak", true);
            int n = 0;
            for (int i = 0; i < lines.Count; i++)
            {
                var line = lines[i].Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                var name = line.Substring(0, eq).Trim();
                string key = "";
                foreach (var pair in DarnerPairs)
                    if (string.Equals(pair.Game, name, StringComparison.OrdinalIgnoreCase)) { key = pair.Key; break; }
                if (key.Length == 0) continue;
                if (!KeyboardMap.TryGetValue(key, out var ours) || string.IsNullOrWhiteSpace(ours) || ours == "未绑定") continue;
                var dn = ToDarner(ours);
                if (dn == null) continue;
                lines[i] = name + " = " + dn;
                n++;
            }
            System.IO.File.WriteAllLines(DarnerBindingsPath, lines);
            return n > 0
                ? (true, "已写回 " + n + " 项到 Darner（备份 bindings.ini.leimeng.bak）")
                : (false, "没有可写回的按键");
        }
        catch (Exception ex) { return (false, "写回失败：" + ex.Message); }
    }

    // ---------------- v1.19.0：按「当前生效的层」读写手柄键位 ----------------

    /// <summary>bindings.ini 的按钮名 → 本表手柄按键名（xA / xLB / xDpadUp …）。</summary>
    public static readonly (string Game, string Key)[] DarnerPadPairs =
    {
        ("A", "xA"), ("B", "xB"), ("X", "xX"), ("Y", "xY"),
        ("LB", "xLB"), ("RB", "xRB"), ("LT", "xLT"), ("RT", "xRT"),
        ("LS", "xLS"), ("RS", "xRS"), ("Menu", "xStart"), ("View", "xBack"),
        ("DpadUp", "xDpadUp"), ("DpadDown", "xDpadDn"), ("DpadLeft", "xDpadLf"), ("DpadRight", "xDpadRt"),
    };

    /// <summary>当前启动方式用的是哪个层：darner / foxhound / revictory。</summary>
    public static string LayerOf(AppConfig cfg) => cfg.BootChoice switch
    {
        "foxhound" => "foxhound",
        "revictory" => "revictory",
        "larp" => "larp",
        "vodka" => "vodka",
        _ => "darner",
    };

    public static string LayerLabel(string layer) => layer switch
    {
        "foxhound" => "Foxhound",
        "revictory" => "ReVIctory",
        "larp" => "larp",
        "vodka" => "vodka",
        _ => "Darner",
    };

    /// <summary>当前层实际读的是哪个键位文件（给界面显示用）。</summary>
    public static string LayerPath(string layer) => layer switch
    {
        "foxhound" => FoxhoundControlsPath,
        "revictory" => RevictoryControlsPath,
        "larp" => LarpControlsPath,
        "vodka" => VodkaBindingsPath,
        _ => DarnerBindingsPath,
    };

    /// <summary>v1.19.0：从「当前生效的层」读手柄按钮键位 —— 界面显示必须等于游戏实际。
    /// 之前一直只读 Foxhound 的 controls.txt，而用户在 Darner 层玩，两边永远对不上。</summary>
    public (bool ok, string message) ImportXboxFromLayer(AppConfig cfg) => ImportXboxFromLayerName(LayerOf(cfg));

    /// <summary>v1.28.5：按层名读手柄键位 —— 按键设置里的「读取兼容层方案」用它，
    /// 不用先把启动方式切过去。层名取 larp / darner / foxhound / revictory。</summary>
    public (bool ok, string message) ImportXboxFromLayerName(string layer)
    {
        // larp 没有手柄按钮表：它的 controls.ini 是「语义动作 = 键」的键鼠映射，走 ImportLarp
        if (layer == "larp") return (false, "larp 层读的是 controls.ini 的键鼠映射，请用「从 larp 读」那一项");
        try
        {
            int n = 0;
            if (layer == "darner")
            {
                if (!System.IO.File.Exists(DarnerBindingsPath)) return (false, "没找到 Darner 键位文件：" + DarnerBindingsPath);
                foreach (var raw in System.IO.File.ReadAllLines(DarnerBindingsPath))
                {
                    var line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    var name = line.Substring(0, eq).Trim();
                    var key = "";
                    foreach (var pair in DarnerPadPairs)
                        if (string.Equals(pair.Game, name, StringComparison.OrdinalIgnoreCase)) { key = pair.Key; break; }
                    if (key.Length == 0) continue;
                    var first = line.Substring(eq + 1).Split(',')[0].Trim();
                    var ours = FromDarner(first);
                    XboxMap[key] = string.IsNullOrWhiteSpace(ours) ? "未绑定" : ours;
                    n++;
                }
            }
            else
            {
                var path = LayerPath(layer);
                if (!System.IO.File.Exists(path)) return (false, "没找到 " + LayerLabel(layer) + " 键位文件：" + path);
                var map = ReadVictoryControls(path);
                foreach (var pair in FoxhoundXboxPairs)
                    if (map.TryGetValue(pair.Game, out var v)) { XboxMap[pair.Key] = v; n++; }
            }
            if (n == 0) return (false, "键位文件里没有能识别的手柄按键行");
            Save();
            return (true, "已从 " + LayerLabel(layer) + " 读取 " + n + " 项手柄按键");
        }
        catch (Exception ex) { return (false, "读取失败：" + ex.Message); }
    }

    /// <summary>v1.33.12：larp 是键位主档 —— 写完 controls.ini 顺手换算进 vodka 的 bindings.ini，
    /// 这样点一次「写回游戏」两个层都对齐（vodka 页与启动流程里也会各自再同步一次，重复执行等价）。</summary>
    private (bool ok, string message) ExportLarpAndVodka(AppConfig cfg)
    {
        var main = ExportLarp();
        if (!main.ok) return main;
        try
        {
            var (vok, vmsg) = VodkaKeys.SyncFromLarp(cfg);
            return (true, vok ? main.message + " · vodka 键位已同步" : main.message + " · vodka 键位未同步：" + vmsg);
        }
        catch (Exception ex) { return (true, main.message + " · vodka 键位未同步：" + ex.Message); }
    }

    /// <summary>v1.19.0：把手柄映射写回「当前生效的层」，并顺手镜像到另外两层
    /// （切启动方式之后键位不会丢）。</summary>
    public (bool ok, string message) ExportXboxToLayer(AppConfig cfg)
    {
        var layer = LayerOf(cfg);
        var main = layer switch
        {
            // v1.33.2-hotfix：larp 层原来落到 default 去写 Darner 的 bindings.ini —— 启动方式选 larp 时
            // 点「写回游戏」改的是别的层的文件，游戏里自然一点变化都没有。
            "larp" => ExportLarpAndVodka(cfg),
            "foxhound" => ExportXboxToVictoryControls(FoxhoundControlsPath, "Foxhound"),
            "revictory" => ExportXboxToVictoryControls(RevictoryControlsPath, "ReVIctory"),
            _ => ExportXboxToDarner(),
        };
        if (!main.ok) return main;
        var extra = new List<string>();
        foreach (var other in new[] { "darner", "foxhound", "revictory" })
        {
            if (other == layer) continue;
            var r = other switch
            {
                "foxhound" => ExportXboxToVictoryControls(FoxhoundControlsPath, "Foxhound"),
                "revictory" => ExportXboxToVictoryControls(RevictoryControlsPath, "ReVIctory"),
                _ => ExportXboxToDarner(),
            };
            if (r.ok) extra.Add(LayerLabel(other));
        }
        var msg = main.message + (extra.Count > 0 ? " · 已同步 " + string.Join(" / ", extra) : "");
        return (true, msg);
    }

    /// <summary>Darner bindings.ini：只换第一个键，后面原有的键保留（A = Shift, Enter 不会把 Enter 抹掉）。</summary>
    private (bool ok, string message) ExportXboxToDarner()
    {
        try
        {
            if (!System.IO.File.Exists(DarnerBindingsPath)) return (false, "没找到 Darner 键位文件：" + DarnerBindingsPath);
            var lines = System.IO.File.ReadAllLines(DarnerBindingsPath).ToList();
            System.IO.File.Copy(DarnerBindingsPath, DarnerBindingsPath + ".leimeng.bak", true);
            int n = 0;
            for (int i = 0; i < lines.Count; i++)
            {
                var line = lines[i].Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                var name = line.Substring(0, eq).Trim();
                var key = "";
                foreach (var pair in DarnerPadPairs)
                    if (string.Equals(pair.Game, name, StringComparison.OrdinalIgnoreCase)) { key = pair.Key; break; }
                if (key.Length == 0) continue;
                if (!XboxMap.TryGetValue(key, out var ours) || string.IsNullOrWhiteSpace(ours) || ours == "未绑定") continue;
                var dn = ToDarner(ours);
                if (dn == null) continue;
                var rest = line.Substring(eq + 1).Split(',', StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => s.Trim()).Where(s => s.Length > 0).Skip(1);
                var tail = string.Join(", ", rest);
                lines[i] = name + " = " + dn + (tail.Length > 0 ? ", " + tail : "");
                n++;
            }
            // bindings.ini 是 LF 换行，用 WriteAllLines 会变成 CRLF（多出 27 个字节），这里原样保留
            System.IO.File.WriteAllText(DarnerBindingsPath, string.Join("\n", lines) + "\n");
            return n > 0
                ? (true, "已写回 Darner " + n + " 项（bindings.ini）")
                : (false, "Darner 里没有可写回的按键");
        }
        catch (Exception ex) { return (false, "写回 Darner 失败：" + ex.Message); }
    }

    /// <summary>Foxhound / ReVIctory 是同一份 controls.txt 格式（name VK 00）：只改 VK，保留第三列。</summary>
    private (bool ok, string message) ExportXboxToVictoryControls(string path, string label)
    {
        try
        {
            if (!System.IO.File.Exists(path)) return (false, "没找到 " + label + " 键位文件：" + path);
            var lines = System.IO.File.ReadAllLines(path).ToList();
            System.IO.File.Copy(path, path + ".leimeng.bak", true);
            int n = 0;
            for (int i = 0; i < lines.Count; i++)
            {
                var parts = lines[i].Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 2) continue;
                var key = "";
                foreach (var pair in FoxhoundXboxPairs)
                    if (pair.Game == parts[0]) { key = pair.Key; break; }
                if (key.Length == 0) continue;
                if (!XboxMap.TryGetValue(key, out var ours) || string.IsNullOrWhiteSpace(ours) || ours == "未绑定") continue;
                if (!KeyToVk.TryGetValue(ours, out var vk)) continue;
                parts[1] = vk.ToString("X2");
                lines[i] = string.Join(' ', parts);
                n++;
            }
            System.IO.File.WriteAllLines(path, lines);
            return n > 0
                ? (true, "已写回 " + label + " " + n + " 项（controls.txt）")
                : (false, label + " 里没有可写回的按键");
        }
        catch (Exception ex) { return (false, "写回 " + label + " 失败：" + ex.Message); }
    }

    /// <summary>把 ReVIctory 的 controls.txt 读进键盘表。</summary>
    public (bool ok, string message) ImportRevictory()
    {
        try
        {
            if (!System.IO.File.Exists(RevictoryControlsPath)) return (false, "没有找到 ReVIctory 键位文件：" + RevictoryControlsPath);
            var map = ReadVictoryControls(RevictoryControlsPath);
            int n = 0;
            foreach (var a in Actions)
                if (map.TryGetValue(a.Key, out var v)) { KeyboardMap[a.Key] = v; n++; }
            Save();
            return (true, "已从 ReVIctory 读取 " + n + " 项键位");
        }
        catch (Exception ex) { return (false, "导入失败：" + ex.Message); }
    }

    /// <summary>把键盘表写回 ReVIctory controls.txt（文件不存在时新建）。</summary>
    public (bool ok, string message) ExportRevictory()
    {
        try
        {
            var lines = new List<string>();
            foreach (var a in Actions)
            {
                if (!KeyboardMap.TryGetValue(a.Key, out var name)) continue;
                if (!KeyToVk.TryGetValue(name, out var vk)) vk = 0;
                lines.Add(a.Key + " " + vk.ToString("X2") + " 00");
            }
            lines.Add("mouse " + (MouseLook ? "1" : "0"));
            lines.Add("sensitivity " + Sensitivity.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
            lines.Add("invert_y " + (InvertY ? "1" : "0"));
            lines.Add("deadzone " + Deadzone.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
            lines.Add("curve 1");
            lines.Add("full_at 1200");

            var dir = Path.GetDirectoryName(RevictoryControlsPath)!;
            Directory.CreateDirectory(dir);
            if (System.IO.File.Exists(RevictoryControlsPath))
                System.IO.File.Copy(RevictoryControlsPath, RevictoryControlsPath + ".leimeng.bak", true);
            System.IO.File.WriteAllLines(RevictoryControlsPath, lines);
            return (true, "已写入 ReVIctory 键位（原文件备份 controls.txt.leimeng.bak）");
        }
        catch (Exception ex) { return (false, "写入失败：" + ex.Message); }
    }

    private static Dictionary<string, string> ReadVictoryControls(string path)
    {
        var map = FallbackDefaults();
        try
        {
            if (!System.IO.File.Exists(path)) return map;
            foreach (var raw in System.IO.File.ReadAllLines(path))
            {
                var parts = raw.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 2) continue;
                if (parts[0] is "mouse" or "sensitivity" or "invert_y" or "deadzone" or "curve" or "full_at") continue;
                if (!int.TryParse(parts[1], System.Globalization.NumberStyles.HexNumber, null, out var vk)) continue;
                map[parts[0]] = VkName(vk);
            }
        }
        catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("读取键位失败：") + ex.Message); }
        return map;
    }

    public string Summary(string device)
    {
        var map = MapOf(device);
        var acts = ActionsOf(device);
        int bound = acts.Count(a => map.TryGetValue(a.Key, out var v) && v != "未绑定");
        return LeiMeng.Core.I18n.F("{0}/{1} 已绑定", (bound), (acts.Length));
    }
}
