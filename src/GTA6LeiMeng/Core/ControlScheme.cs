using System.Text.Json;
using System.Text.Json.Serialization;

namespace LeiMeng.Core;

/// <summary>一个控制方案里的一行：Xbox 按钮（可空）+ 动作名 + 键鼠键位（可多键）。</summary>
public sealed class SchemeAction
{
    /// <summary>手柄按钮名：A / B / X / Y / LB / RB / LT / RT / LS / RS / View / Menu / DpadUp / DpadDown / DpadLeft / DpadRight。空 = 这个动作在游戏里没有独立按钮。</summary>
    public string Xbox { get; set; } = "";

    public string Name { get; set; } = "";

    /// <summary>键鼠键位，允许一个动作挂多个键（GTA5 PC 版那种，例如「移动 = W A S D」）。</summary>
    public List<string> Keys { get; set; } = new();

    /// <summary>v1.29.0：同一个手柄按钮在一套方案里承载多个动作时（RT = 开枪 / 加速、蹬车、拉右伞绳），
    /// 用 Slot 把这几条拆成独立可编辑的行 —— 编辑只改同 Slot 的动作，不再连坐同按钮的其他动作。</summary>
    public string Slot { get; set; } = "";

    public SchemeAction() { }
    public SchemeAction(string xbox, string name, params string[] keys)
    {
        Xbox = xbox;
        Name = name;
        Keys = keys.ToList();
    }
}

/// <summary>v1.16.0：GTA6 的 9 页 Xbox 控制方案（徒步 / 瞄准 / 近战 / 陆地·水上载具 / 飞行载具 / 自行车 / 游泳 / 跳伞）。
/// 数据照抄游戏内「设置 → 控制方案 → 预览」的 8 张截屏（桌面「GTA6 XBOX控制方案默认截屏」），
/// 一行 = 一个动作：手柄按钮 + 中文动作名 + 游戏默认的键鼠键位。用户可以改键、加键（最多 4 个），存到 input.schemes.json。</summary>
public sealed class ControlScheme
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";

    /// <summary>手柄图左边的动作表（键盘功能键：地图 / 收枪 / 手机 / 电台 …）。</summary>
    public List<SchemeAction> Left { get; set; } = new();

    /// <summary>手柄图右边的动作表（A B X Y 这几个按钮 + 辅助键）。</summary>
    public List<SchemeAction> Right { get; set; } = new();

    [JsonIgnore]
    public IEnumerable<SchemeAction> All => Left.Concat(Right);

    /// <summary>GTA6 默认的 8 套方案（截屏逐行抄录）。第 1 页「默认」在游戏里只是方案组名，这里从徒步开始。</summary>
    public static ControlScheme[] Defaults() => new[]
    {
        Make("foot", "徒步",
            new SchemeAction("", "地图", "Tab"),
            new SchemeAction("", "收枪", "Q"),
            new SchemeAction("LT", "瞄准/互动", "鼠标右键"),
            new SchemeAction("", "手机", "↑"),
            new SchemeAction("", "电台操作", "←"),
            new SchemeAction("DpadRight", "角色切换", "P"),
            new SchemeAction("", "引爆炸药", "→"),
            new SchemeAction("LS", "奔跑", "LShift"),
            new SchemeAction("", "移动", "W", "A", "S", "D"),
            // v1.34.27：撬锁用 larp 的 left_stick_drag（按住 + 移动鼠标驱动左摇杆）；
            // 投掷 H 显示投掷弧线 = 虚拟 RS（look_behind），C = 找掩护（RB），两者不再共用。
            new SchemeAction("", "撬锁", "鼠标中键"),
            new SchemeAction("", "投掷", "H"),
            right: new[]
            {
                new SchemeAction("Menu", "暂停", "Esc"),
                new SchemeAction("RB", "找掩护", "C"),
                new SchemeAction("RT", "开枪", "鼠标左键"),
                new SchemeAction("Y", "互动", "E"),
                new SchemeAction("Y", "上/下车", "F"),
                new SchemeAction("X", "近战", "X"),
                new SchemeAction("X", "换弹", "R"),
                new SchemeAction("B", "蹲下", "LCtrl"),
                new SchemeAction("A", "跳跃/攀爬", "Space"),
                new SchemeAction("", "向后看", "G"),
                new SchemeAction("", "环顾四周", "K", "L"),
            }),

        Make("aim", "瞄准",
            new SchemeAction("", "地图", "Tab"),
            new SchemeAction("", "收枪", "Q"),
            new SchemeAction("LT", "瞄准/互动", "Z"),
            new SchemeAction("", "瞄准镜放大", "↑"),
            new SchemeAction("", "换肩", "←"),
            new SchemeAction("", "瞄准镜缩小", "↓"),
            new SchemeAction("", "引爆炸药", "→"),
            new SchemeAction("", "奔跑", "F"),
            new SchemeAction("", "移动", "W", "A", "S", "D"),
            right: new[]
            {
                new SchemeAction("Menu", "暂停", "Esc"),
                new SchemeAction("RB", "找掩护", "C"),
                new SchemeAction("RT", "开枪", "C"),
                new SchemeAction("Y", "快速切换武器", "Y"),
                new SchemeAction("X", "近战", "X"),
                new SchemeAction("B", "换弹", "R"),
                new SchemeAction("B", "蹲下", "LCtrl"),
                new SchemeAction("", "缩放/投掷轨迹", "H"),
                new SchemeAction("", "环顾四周", "K", "L"),
            }),

        Make("melee", "近战",
            new SchemeAction("", "地图", "Tab"),
            new SchemeAction("", "锁定/水平移动", "Z"),
            new SchemeAction("", "移动", "W", "A", "S", "D"),
            right: new[]
            {
                new SchemeAction("Menu", "暂停", "Esc"),
                new SchemeAction("", "擒抱", "C"),
                new SchemeAction("X", "挥拳/踢击", "X"),
                new SchemeAction("", "格挡/躲闪", "J"),
                new SchemeAction("", "环顾四周", "K", "L"),
            }),

        Make("drive", "陆地/水上载具",
            new SchemeAction("", "地图", "Tab"),
            new SchemeAction("", "收枪", "Q"),
            new SchemeAction("LT", "刹车/倒车", "Z"),
            new SchemeAction("", "手机", "↑"),
            new SchemeAction("", "打左转灯", "←"),
            new SchemeAction("", "目标/小地图", "↓"),
            new SchemeAction("", "打右转灯", "→"),
            new SchemeAction("", "喇叭/氮气加速", "B"),
            new SchemeAction("", "转向", "W", "A", "S", "D"),
            right: new[]
            {
                new SchemeAction("", "暂停", "Esc"),
                new SchemeAction("RT", "开枪", "E") { Slot = "drive.shoot" },
                // v1.33.7-hotfix：加速回到鼠标左键（= RT 油门）。Shift 只留给 crouch（疾跑 / 侧倾），
                // 一个键只做一个动作 —— 否则 Shift 会同时发 LS 与 RT，游戏里就成了快速攻击 + 投掷一起触发。
                new SchemeAction("RT", "加速", "鼠标左键") { Slot = "drive.boost" },
                new SchemeAction("Y", "离开载具", "F"),
                new SchemeAction("X", "近战", "X"),
                new SchemeAction("B", "大灯", "J"),
                new SchemeAction("A", "手刹", "Space"),
                new SchemeAction("", "向后看", "G"),
                new SchemeAction("", "环顾四周", "K", "L"),
            }),

        Make("fly", "飞行载具",
            new SchemeAction("", "地图", "Tab"),
            new SchemeAction("", "收枪", "Q"),
            new SchemeAction("LT", "减速", "Z"),
            new SchemeAction("", "手机", "↑"),
            new SchemeAction("", "电台操作", "←"),
            new SchemeAction("", "目标/小地图", "↓"),
            new SchemeAction("", "伴侣菜单", "→"),
            new SchemeAction("", "起落架", "F"),
            new SchemeAction("", "俯仰/侧滚", "W", "A", "S", "D"),
            right: new[]
            {
                new SchemeAction("", "暂停", "Esc"),
                new SchemeAction("RT", "开枪", "鼠标左键") { Slot = "fly.shoot" },
                new SchemeAction("RT", "加速", "LShift") { Slot = "fly.boost" },
                new SchemeAction("Y", "离开载具", "Y"),
                new SchemeAction("LB", "左偏航", "X"),
                new SchemeAction("RB", "右偏航", "B"),
                new SchemeAction("", "向后看", "G"),
                new SchemeAction("", "环顾四周", "K", "L"),
            }),

        Make("bike", "自行车",
            new SchemeAction("", "地图", "Tab"),
            new SchemeAction("", "收枪", "Q"),
            new SchemeAction("LT", "刹车/倒车", "Z"),
            new SchemeAction("", "手机", "↑"),
            new SchemeAction("", "目标/小地图", "↓"),
            new SchemeAction("", "伴侣菜单", "→"),
            new SchemeAction("", "车铃", "F"),
            new SchemeAction("", "转向/侧压", "W", "A", "S", "D"),
            right: new[]
            {
                new SchemeAction("", "暂停", "Esc"),
                new SchemeAction("RT", "开枪", "E") { Slot = "bike.shoot" },
                new SchemeAction("RT", "蹬车/向前移动", "C") { Slot = "bike.boost" },
                new SchemeAction("Y", "下车", "Y"),
                new SchemeAction("X", "近战", "X"),
                new SchemeAction("B", "连跳", "Space"),
                new SchemeAction("A", "冲刺", "LShift"),
                new SchemeAction("", "向后看", "G"),
                new SchemeAction("", "环顾四周", "K", "L"),
            }),

        Make("swim", "游泳",
            new SchemeAction("", "地图", "Tab"),
            new SchemeAction("", "收枪", "Q"),
            new SchemeAction("", "瞄准/水平移动", "Z"),
            new SchemeAction("", "电台操作", "←"),
            new SchemeAction("", "目标/小地图", "↓"),
            new SchemeAction("", "伴侣菜单", "→"),
            new SchemeAction("", "快速游泳", "F"),
            new SchemeAction("", "移动", "W", "A", "S", "D"),
            right: new[]
            {
                new SchemeAction("", "暂停", "Esc"),
                new SchemeAction("LT", "下潜", "E"),
                new SchemeAction("RT", "开枪", "C"),
                new SchemeAction("X", "近战", "X"),
                new SchemeAction("A", "上浮", "Space"),
                new SchemeAction("", "向后看", "G"),
                new SchemeAction("", "环顾四周", "K", "L"),
            }),

        Make("chute", "跳伞",
            new SchemeAction("", "地图", "Tab"),
            new SchemeAction("", "收枪", "Q"),
            new SchemeAction("LT", "拉左伞绳", "Z"),
            new SchemeAction("", "手机", "↑"),
            new SchemeAction("", "电台操作", "←"),
            new SchemeAction("", "目标/小地图", "↓"),
            new SchemeAction("", "伴侣菜单", "→"),
            new SchemeAction("", "转向", "W", "A", "S", "D"),
            right: new[]
            {
                new SchemeAction("", "暂停", "Esc"),
                new SchemeAction("RT", "开枪", "E") { Slot = "chute.shoot" },
                new SchemeAction("RT", "拉右伞绳", "C") { Slot = "chute.boost" },
                new SchemeAction("Y", "脱离降落伞", "Y"),
                new SchemeAction("A", "打开降落伞", "Space"),
                new SchemeAction("", "向后看", "G"),
                new SchemeAction("", "环顾四周", "K", "L"),
            }),
    };


    private static ControlScheme Make(string id, string name, SchemeAction first, SchemeAction second, SchemeAction third,
        SchemeAction fourth, SchemeAction fifth, SchemeAction sixth, SchemeAction seventh, SchemeAction eighth,
        SchemeAction ninth, SchemeAction[] right)
        => Build(id, name, new[] { first, second, third, fourth, fifth, sixth, seventh, eighth, ninth }, right);

    /// <summary>v1.33.7-hotfix3：徒步方案加了「撬锁」「投掷」两条，左列 11 项。</summary>
    private static ControlScheme Make(string id, string name, SchemeAction first, SchemeAction second, SchemeAction third,
        SchemeAction fourth, SchemeAction fifth, SchemeAction sixth, SchemeAction seventh, SchemeAction eighth,
        SchemeAction ninth, SchemeAction tenth, SchemeAction eleventh, SchemeAction[] right)
        => Build(id, name, new[] { first, second, third, fourth, fifth, sixth, seventh, eighth, ninth, tenth, eleventh }, right);

    private static ControlScheme Make(string id, string name, SchemeAction first, SchemeAction second,
        SchemeAction third, SchemeAction[] right)
        => Build(id, name, new[] { first, second, third }, right);

    private static ControlScheme Make(string id, string name, SchemeAction first, SchemeAction second,
        SchemeAction third, SchemeAction fourth, SchemeAction fifth, SchemeAction sixth,
        SchemeAction seventh, SchemeAction eighth, SchemeAction[] right)
        => Build(id, name, new[] { first, second, third, fourth, fifth, sixth, seventh, eighth }, right);

    private static ControlScheme Build(string id, string name, SchemeAction[] left, SchemeAction[] right)
        => new() { Id = id, Name = name, Left = left.ToList(), Right = right.ToList() };

    // ---------------- 持久化 ----------------

    public static string File => Path.Combine(AppPaths.BaseDir, "input.schemes.json");

    private static readonly JsonSerializerOptions Opts = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>读用户改过的方案；没有文件或读坏了就用默认 8 套。</summary>
    public static List<ControlScheme> Load()
    {
        try
        {
            if (System.IO.File.Exists(File))
            {
                var list = JsonSerializer.Deserialize<List<ControlScheme>>(System.IO.File.ReadAllText(File), Opts);
                if (list is { Count: > 0 } && list.All(s => s.Left.Count + s.Right.Count > 0))
                {
                    // v1.33.2：老数据里的 Slot 是全局的 shoot / accel（改一行会连带另外三套载具），
                    // 加载时统一补成「本方案前缀」，并给完全没有 Slot 的历史数据补上。
                    if (NormalizeSlots(list)) SaveAll(list);
                    if (MigrateReloadKey(list)) SaveAll(list);
                    if (MigrateVehicleKeys(list)) SaveAll(list);
                    if (MigrateFootKeys(list)) SaveAll(list);
                    return list;
                }
            }
        }
        catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("读取 input.schemes.json 失败，用默认方案：") + ex.Message); }
        return Defaults().ToList();
    }

    /// <summary>v1.34.26：R 单独做「换弹」（larp 的 reload 项 = 虚拟 B），X 只做「近战」（jump 项 = 虚拟 X）。
    /// 老方案里「近战/换弹 = X, R」拆成「近战 = X」并补一行「换弹 = R」（徒步 / 瞄准两套方案）。幂等。</summary>
    private static bool MigrateReloadKey(List<ControlScheme> list)
    {
        bool changed = false;
        foreach (var s in list)
        {
            bool wantReload = string.Equals(s.Id, "foot", StringComparison.OrdinalIgnoreCase)
                           || string.Equals(s.Id, "aim", StringComparison.OrdinalIgnoreCase);
            foreach (var a in s.All)
            {
                if (a.Name == "近战/换弹")
                {
                    a.Name = "近战";
                    a.Keys.RemoveAll(k => string.Equals(k, "R", StringComparison.OrdinalIgnoreCase));
                    if (a.Keys.Count == 0) a.Keys.Add("X");
                    changed = true;
                }
                else if (a.Name == "近战" && string.Equals(a.Xbox, "X", StringComparison.OrdinalIgnoreCase)
                         && a.Keys.RemoveAll(k => string.Equals(k, "R", StringComparison.OrdinalIgnoreCase)) > 0)
                    changed = true;
            }
            if (wantReload && s.Right.All(a => a.Name != "换弹"))
            {
                int at = s.Right.FindIndex(a => a.Name == "近战");
                var reload = new SchemeAction("X", "换弹", "R");
                if (at >= 0) s.Right.Insert(at + 1, reload); else s.Right.Add(reload);
                changed = true;
            }
        }
        return changed;
    }

    /// <summary>v1.34.25：v1.34.18 把 Y 键默认改成 P 时把「互动」也带偏了，这里把老方案改回 v1.34.17 的键位：
    /// 徒步「互动」F/P → E；陆地载具「离开载具」P → F（F 上车、方向键下 P 切人物）。幂等。</summary>
    private static bool MigrateVehicleKeys(List<ControlScheme> list)
    {
        bool changed = false;
        foreach (var s in list)
        {
            bool foot = string.Equals(s.Id, "foot", StringComparison.OrdinalIgnoreCase);
            bool drive = string.Equals(s.Id, "drive", StringComparison.OrdinalIgnoreCase);
            if (!foot && !drive) continue;
            foreach (var a in s.All)
            {
                if (!string.Equals(a.Xbox, "Y", StringComparison.OrdinalIgnoreCase) || a.Keys.Count != 1) continue;
                var k = a.Keys[0];
                if (foot && a.Name == "互动" && (string.Equals(k, "F", StringComparison.OrdinalIgnoreCase) || string.Equals(k, "P", StringComparison.OrdinalIgnoreCase)))
                { a.Keys[0] = "E"; changed = true; }
                if (drive && a.Name == "离开载具" && string.Equals(k, "P", StringComparison.OrdinalIgnoreCase))
                { a.Keys[0] = "F"; changed = true; }
            }
        }
        return changed;
    }


    /// <summary>v1.34.26：用户定稿的 LarpCity 键位 —— 空格跳、Shift 跑、R 换弹、Ctrl 潜行、C 掩护、X 近战、
    /// H 投掷（显示弧线）、P 切人物、E 互动。老方案里「互动」挂在 Y 上（所以界面显示成 Y=E），
    /// 这里把互动挪到方向键右（虚拟 D-pad Right），Y 回归上/下车 F；「目标/小地图」改成「角色切换」P；
    /// 投掷 G→H，向后看 H→G。幂等，只改默认值与旧默认值，玩家自己改过的不抢。</summary>
    private static bool MigrateFootKeys(List<ControlScheme> list)
    {
        bool changed = false;
        foreach (var s in list)
        {
            bool foot = string.Equals(s.Id, "foot", StringComparison.OrdinalIgnoreCase);
            foreach (var a in s.All)
            {
                if (foot && a.Name == "目标/小地图")
                {
                    a.Name = "角色切换";
                    a.Xbox = "DpadDown";
                    if (a.Keys.Count == 1 && a.Keys[0] == "↓") { a.Keys[0] = "P"; changed = true; }
                    else if (!a.Keys.Contains("P")) { a.Keys.Clear(); a.Keys.Add("P"); changed = true; }
                    changed = true;
                }
                // v1.34.27：P = 切换人物 -> D-pad Right（larp interact）；互动 E -> Y（enter_vehicle）；
                // 换弹 R = 虚拟 X（larp jump）；奔跑 = 虚拟 LS（larp crouch）。只改旧默认值。
                if (foot && a.Name == "角色切换" && string.Equals(a.Xbox, "DpadDown", StringComparison.OrdinalIgnoreCase))
                { a.Xbox = "DpadRight"; changed = true; }
                if (foot && a.Name == "互动" && string.Equals(a.Xbox, "DpadRight", StringComparison.OrdinalIgnoreCase))
                {
                    a.Xbox = "Y";
                    if (a.Keys.Count == 1 && (a.Keys[0] == "F" || a.Keys[0] == "P" || a.Keys[0] == "E")) a.Keys[0] = "E";
                    changed = true;
                }
                if (foot && a.Name == "换弹" && string.Equals(a.Xbox, "B", StringComparison.OrdinalIgnoreCase))
                { a.Xbox = "X"; changed = true; }
                if (foot && a.Name == "奔跑" && a.Xbox.Length == 0)
                { a.Xbox = "LS"; changed = true; }
                if (a.Name == "找掩护")
                {
                    if (a.Keys.RemoveAll(k => string.Equals(k, "H", StringComparison.OrdinalIgnoreCase)) > 0) changed = true;
                    if (!a.Keys.Any(k => string.Equals(k, "C", StringComparison.OrdinalIgnoreCase)))
                    {
                        if (a.Keys.Count == 1 && string.Equals(a.Keys[0], "G", StringComparison.OrdinalIgnoreCase)) a.Keys[0] = "C";
                        else a.Keys.Add("C");
                        changed = true;
                    }
                }
                if (a.Name == "向后看" && a.Keys.Count == 1 && string.Equals(a.Keys[0], "H", StringComparison.OrdinalIgnoreCase))
                { a.Keys[0] = "G"; changed = true; }
                if (foot && a.Name == "投掷" && a.Keys.Count == 1 && string.Equals(a.Keys[0], "G", StringComparison.OrdinalIgnoreCase))
                { a.Keys[0] = "H"; changed = true; }
            }
            if (foot && !s.All.Any(a => a.Name == "上/下车"))
            {
                s.Right.Add(new SchemeAction("Y", "上/下车", "F"));
                changed = true;
            }
        }
        return changed;
    }

    public static void SaveAll(IEnumerable<ControlScheme> list)
    {
        try { System.IO.File.WriteAllText(File, JsonSerializer.Serialize(list.ToList(), Opts)); }
        catch (Exception ex) { Logger.Error(LeiMeng.Core.I18n.T("保存 input.schemes.json 失败：") + ex.Message); }
    }

    // ---------------- 与 InputMap 的手柄按钮表互通 ----------------

    /// <summary>本表的手柄按钮名 → InputMap 的按键名（xA / xLB / xDpadUp …）。</summary>
    public static readonly (string Pad, string Key)[] PadPairs =
    {
        ("A", "xA"), ("B", "xB"), ("X", "xX"), ("Y", "xY"),
        ("LB", "xLB"), ("RB", "xRB"), ("LT", "xLT"), ("RT", "xRT"),
        ("LS", "xLS"), ("RS", "xRS"), ("View", "xBack"), ("Menu", "xStart"),
        ("DpadUp", "xDpadUp"), ("DpadDown", "xDpadDn"), ("DpadLeft", "xDpadLf"), ("DpadRight", "xDpadRt"),
    };

    public static string KeyOfPad(string pad)
    {
        foreach (var p in PadPairs) if (p.Pad == pad) return p.Key;
        return "";
    }

    public static string PadOfKey(string key)
    {
        foreach (var p in PadPairs) if (p.Key == key) return p.Pad;
        return "";
    }

    /// <summary>把手柄图上每个按钮当前生效的键鼠键读出来（用于在按钮旁边显示小字）。</summary>
    public static Dictionary<string, string> PadKeyMap(InputMap map, ControlScheme scheme)
    {
        var result = new Dictionary<string, string>();
        foreach (var a in scheme.All)
        {
            if (a.Xbox.Length == 0) continue;
            var key = KeyOfPad(a.Xbox);
            string text = a.Keys.Count > 0 ? string.Join(" / ", a.Keys) : "未绑定";
            if (key.Length > 0 && map.XboxMap.TryGetValue(key, out var v) && !string.IsNullOrWhiteSpace(v) && v != "未绑定")
                text = v;
            result[a.Xbox] = text;
        }
        return result;
    }

    /// <summary>把手柄图上的按钮键位写回 InputMap（取该动作的第一个键）。</summary>
    public void SyncToXboxMap(InputMap map)
    {
        foreach (var a in All)
        {
            if (a.Xbox.Length == 0) continue;
            var key = KeyOfPad(a.Xbox);
            if (key.Length == 0) continue;
            map.XboxMap[key] = a.Keys.Count > 0 ? a.Keys[0] : "未绑定";
        }
    }

    /// <summary>v1.22.0：Darner 的 bindings.ini 每个手柄按钮只有一个键位槽，而一套方案里常常多个动作共用一个按钮
    /// （B = 蹲下/找掩护，RT = 开枪/加速 …）。这里按「方案顺序 + 动作顺序」给每个按钮取第一个非空键位，先到先得，
    /// 消除旧版「后出现的动作把先出现的覆盖掉」——之前就是这么把蹲下(LCtrl) 写成 E 的。</summary>
    public static void SyncAllToXboxMap(IEnumerable<ControlScheme> schemes, InputMap map)
    {
        var list = schemes as IList<ControlScheme> ?? schemes.ToList();
        var seen = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var s in list)
            foreach (var a in s.All)
            {
                var key = KeyOfPad(a.Xbox);
                if (key.Length == 0) continue;
                if (a.Keys.Count == 0) { if (!seen.ContainsKey(key)) seen[key] = new List<string>(); continue; }
                if (!seen.ContainsKey(key) || seen[key].Count == 0) seen[key] = a.Keys;
            }
        // v1.33.2-hotfix：上面「先到先得」会让徒步方案的开枪键永远压住载具方案的加速键，
        // 用户改完载具键写回层时 RT 还是旧值 —— 用户最后一次改的那条动作说了算。
        foreach (var kv in map.PadOwner)
        {
            if (kv.Value.Length == 0) continue;
            var act = FindOwner(list, kv.Value);
            if (act == null) continue;
            seen[kv.Key] = act.Keys;
        }
        foreach (var kv in seen) map.XboxMap[kv.Key] = kv.Value.Count > 0 ? kv.Value[0] : "未绑定";
    }

/// <summary>v1.33.2-hotfix2：按键设置页右边那一栏（手柄按钮 + 动作）改过的键，必须落进 larp 的 controls.ini。
    /// 以前只把方案写进 XboxMap（按钮级），而 larp 那份是语义项级（jump / crouch / sprint / look_behind …），
    /// 于是用户在启动器里改完、游戏里按新键一点反应都没有。这里只导出「与默认值不同」的动作 ——
    /// 否则会把 larp 自带的 SHIFT / CTRL / C 顶成我们表里的默认值。</summary>
    public static Dictionary<string, string> BuildLarpOverrides(IEnumerable<ControlScheme> schemes, IReadOnlyDictionary<string, string>? baseline = null)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var list = schemes as IList<ControlScheme> ?? schemes.ToList();

        // v1.34.27：只导出本次打开按键设置后「实际改过」的方案动作对应的 larp 项。
        // 否则未改的 aim_key / headlights / flight_throttle_down / enter_vehicle 会被方案默认值覆盖。
        static string Sig(SchemeAction a) => string.Join("\u0001", a.Keys);
        bool Changed(ControlScheme sc, SchemeAction a)
        {
            if (baseline == null) return true;
            return !baseline.TryGetValue(sc.Id + "#" + a.Name, out var old)
                || !string.Equals(old, Sig(a), StringComparison.Ordinal);
        }
        var games = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (baseline != null)
        {
            foreach (var s in list)
            {
                bool foot0 = string.Equals(s.Id, "foot", StringComparison.OrdinalIgnoreCase);
                bool drive0 = string.Equals(s.Id, "drive", StringComparison.OrdinalIgnoreCase);
                bool fly0 = string.Equals(s.Id, "fly", StringComparison.OrdinalIgnoreCase);
                if (!foot0 && !drive0 && !fly0) continue;
                foreach (var a in s.All)
                {
                    if (!Changed(s, a)) continue;
                    if (foot0)
                    {
                        var g = LarpNameOf(a.Name);
                        if (g != null) games.Add(g);
                    }
                    else if (fly0)
                    {
                        switch (a.Name)
                        {
                            case "加速": games.Add("flight_throttle_up"); break;
                            case "减速": games.Add("flight_throttle_down"); break;
                            case "开枪": games.Add("flight_fire"); break;
                        }
                    }
                    else
                    {
                        switch (a.Name)
                        {
                            case "离开载具": games.Add("enter_vehicle"); break;
                            case "喇叭/氮气加速": games.Add("horn"); break;
                            case "大灯": games.Add("headlights"); break;
                            case "加速":
                            case "开枪": games.Add("shoot_key"); break;
                        }
                    }
                }
            }
        }

        static string[] Parts(string t) => t.Split(", ", StringSplitOptions.RemoveEmptyEntries);
        void Merge(string k, string t)
        {
            if (string.IsNullOrEmpty(t)) return;
            if (!result.TryGetValue(k, out var prev) || prev.Length == 0) { result[k] = t; return; }
            var have = new HashSet<string>(Parts(prev), StringComparer.OrdinalIgnoreCase);
            var parts = prev;
            foreach (var x in Parts(t))
                if (have.Add(x)) parts += ", " + x;
            result[k] = parts;
        }

        static string? Tok(SchemeAction a)
        {
            // v1.34.22：一个动作可以挂多个键（近战/换弹 = X, R），全部导出给 larp，不能只取第一个
            var toks = new List<string>();
            foreach (var k in a.Keys)
            {
                var t = InputMap.LarpToken(k);
                if (!string.IsNullOrEmpty(t) && !toks.Contains(t, StringComparer.OrdinalIgnoreCase)) toks.Add(t);
            }
            return toks.Count == 0 ? null : string.Join(", ", toks);    // larp 认不了（鼠标侧键之类）
        }

        foreach (var s in list)
        {
            // v1.33.2-hotfix5：larp 只有一份 controls.ini，没有 per-mode，所以整套方案的键只能共用
            // 同一个按钮槽。徒步方案的语义项先写，载具方案再补它自己那几个。
            bool foot = string.Equals(s.Id, "foot", StringComparison.OrdinalIgnoreCase);
            bool drive = string.Equals(s.Id, "drive", StringComparison.OrdinalIgnoreCase);
            // v1.33.7-hotfix2：飞行载具也要参与映射 —— larp 的油门在飞行里是独立项 flight_throttle_up，
            // 不写它，界面上的「加速」就只是摆设（飞行时只有鼠标左键 = RT 能加油门）。
            bool fly = string.Equals(s.Id, "fly", StringComparison.OrdinalIgnoreCase);
            if (!foot && !drive && !fly) continue;

            foreach (var a in s.All)
            {
                if (foot)
                {
                    // v1.34.27：互动 E 与上/下车 F 都走虚拟 Y（enter_vehicle），在下面按同项合并成 "E, F"。
                    var game = LarpNameOf(a.Name);
                    if (game == null) continue;
                    if (baseline != null && !games.Contains(game)) continue;
                    var token = Tok(a);
                    if (token == null) continue;
                    // v1.33.7-hotfix4：两个动作可能落到同一个虚拟按钮（找掩护 C 与投掷 G 都是 RB），
                    // 以前直接赋值会把前一个顶掉，这里合并成 larp 认的逗号多键 "C, G"。
                    Merge(game, token);
                    continue;
                }

                // v1.33.7-hotfix2：飞行载具（pilot 座才生效的 flight_* 项）。
                // 加速 → flight_throttle_up（RT，实测 F10 面板 `Aircraft: throttle up / climb`），
                // 减速 → flight_throttle_down（LT）。这两项绑上以后，那个键在飞行中只做这两个动作。
                if (fly)
                {
                    switch (a.Name)
                    {
                        case "加速":
                        {
                            if (baseline != null && !games.Contains("flight_throttle_up")) break;
                            var t = Tok(a);
                            if (t != null) result["flight_throttle_up"] = t;
                            break;
                        }
                        case "减速":
                        {
                            if (baseline != null && !games.Contains("flight_throttle_down")) break;
                            var t = Tok(a);
                            if (t != null) result["flight_throttle_down"] = t;
                            break;
                        }
                        // v1.33.7-hotfix3：飞机武器 = flight_fire（RB）。绑上以后 LMB 在飞行座里只开火，
                        // 落地仍是 shoot_key（RT）。
                        case "开枪":
                        {
                            if (baseline != null && !games.Contains("flight_fire")) break;
                            var t = Tok(a);
                            if (t != null) result["flight_fire"] = t;
                            break;
                        }
                    }
                    continue;
                }

                // v1.33.7：载具这三项在 larp 里是独立项，不再跟徒步抢同一个槽 ——
                // 离开载具 → enter_vehicle（Enter / Hijack (Y)）
                // 喇叭 / 氮气加速 → horn（Horn (in vehicle)，要先开 keyboard_driving）
                // 加速（RT 油门）→ shoot_key，而 RT 同时是开枪，所以两个键都写上
                switch (a.Name)
                {
                    case "离开载具":
                    {
                        if (baseline != null && !games.Contains("enter_vehicle")) break;
                        var t = Tok(a);
                        if (t != null) Merge("enter_vehicle", t);
                        break;
                    }
                    case "喇叭/氮气加速":
                    {
                        if (baseline != null && !games.Contains("horn")) break;
                        var t = Tok(a);
                        if (t != null) result["horn"] = t;
                        break;
                    }
                    case "大灯":
                    {
                        if (baseline != null && !games.Contains("headlights")) break;
                        var t = Tok(a);
                        if (t != null) result["headlights"] = t;
                        break;
                    }
                    case "加速":
                    {
                        if (baseline != null && !games.Contains("shoot_key")) break;
                        // v1.33.7-hotfix：一个键只做一个动作。以前这里把加速键和开枪键拼成
                        // `shoot_key = SHIFT, LMB`，而 Shift 同时还是 crouch（疾跑 / 侧倾）——
                        // 一按 Shift 就同时发出 LS + RT，游戏里表现为「快速攻击 + 投掷」一起触发。
                        // 载具里 RT 本来就是油门，LMB 已经是 RT，所以只写开枪键，Shift 不再参与。
                        var fire = s.All.FirstOrDefault(x => x.Name == "开枪");
                        var f = fire == null ? null : Tok(fire);
                        var t = Tok(a);
                        var only = f ?? t;
                        if (only != null) result["shoot_key"] = only;
                        break;
                    }
                }
            }
        }
        return result;
    }

    /// <summary>本表动作名 → larp controls.ini 的项名；null = larp 里没有对应项（地图 / 收枪 / 开枪 …）。</summary>
    private static string? LarpNameOf(string act) => act switch
    {
        // v1.33.2-hotfix4：larp 的项名是它自己给「虚拟手柄按钮」起的标签，不是游戏里的动作名。
        // larp 的 F10 → Controls 面板把对应关系全写出来了：
        //   Sprint / Handbrake (A)      Jump / Melee (X)        Reload / Cancel (B)
        //   Enter / Hijack (Y)          Interact (D-pad Right)  Weapon wheel (LB)
        //   Cover / Car fire (RB)       Crouch / Horn (LS)      Look behind (RS)
        //   Focus (LS+RS)               Pause (Start)           Camera (Back)
        // 括号里才是游戏真正按下去的按钮，而 GTA6 里 A = 跳跃、B = 蹲下、X = 近战、
        // LS = 奔跑、Y = 上下车、RB = 找掩护、LB = 武器轮盘。
        // 所以「按动作名找同名项」整张表都是错位的 —— 用户按 Shift（sprint=A）在跳、
        // 按空格（jump=X）只是近战、按 Ctrl（crouch=LS）在跑，正是他报的那三条。
        "跳跃/攀爬" => "sprint",        // 虚拟 A
        "蹲下" => "reload",             // 虚拟 B
        "近战" => "jump",               // 虚拟 X（X 键 = 近战）
        "换弹" => "jump",               // v1.34.27：R 也走虚拟 X（与近战合并成 "X, R"）
        "奔跑" => "crouch",             // 虚拟 LS
        "找掩护" => "cover",            // 虚拟 RB
        "互动" => "enter_vehicle",       // v1.34.27：E 走虚拟 Y（Interact / Enter / Exit）
        "上/下车" => "enter_vehicle",     // F 走虚拟 Y
        "角色切换" => "interact",         // v1.34.27：P 走方向键右；按住 P + C（RB）切换人物
        "瞄准/互动" => "aim_key",       // 虚拟 LT（fallback，主输入还是鼠标右键）
        "暂停" => "menu",               // 虚拟 Start
        "向后看" => "look_behind",      // 虚拟 RS
        // v1.33.2-hotfix5：larp 的 F10 面板里根本没有 map 这一行 —— 写 map = TAB 它当没看见，
        // 真正出地图的是 view 项（面板写作 Camera / View (Back)）。用户实测「按 M 是暂停、按 V 才是地图」，
        // 因为 view 默认就是 V。所以地图一律写 view。
        "地图" => "view",
        "手机" => "dpad_up",
        "电台操作" => "dpad_left",
        "引爆炸药" => "dpad_right",
        // 撬锁 = 谜题拖拽（hold + 移动鼠标驱动左摇杆）；v1.34.27：投掷 H 是「显示投掷弧线」，
        // 走虚拟 RS（look_behind），与「向后看」G 合并成 "H, G"；掩护只留 C。
        "撬锁" => "left_stick_drag",
        "投掷" => "look_behind",
        _ => null
    };

    /// <summary>v1.33.2-hotfix：按 "方案 Id#动作名" 找到那一条动作（PadOwner 的值）。</summary>
    public static SchemeAction? FindOwner(IEnumerable<ControlScheme> schemes, string owner)
    {
        int cut = owner.IndexOf('#');
        if (cut <= 0 || cut >= owner.Length - 1) return null;
        var id = owner.Substring(0, cut);
        var name = owner.Substring(cut + 1);
        foreach (var s in schemes)
        {
            if (!string.Equals(s.Id, id, StringComparison.OrdinalIgnoreCase)) continue;
            foreach (var a in s.All)
                if (string.Equals(a.Name, name, StringComparison.Ordinal)) return a;
        }
        return null;
    }

    /// <summary>v1.22.0：改一个动作的键位 = 改这个手柄按钮在八套方案里的全部同按钮动作（游戏里只有一个槽位）。
    /// v1.33.2：带独立 Slot 的动作（RT 的开枪 / 加速）不参与，否则两行又会被刷成同一个键。</summary>
    public void ApplyPadKeys(string pad, List<string> keys)
    {
        if (pad.Length == 0) return;
        foreach (var a in All)
            if (string.Equals(a.Xbox, pad, StringComparison.OrdinalIgnoreCase) && a.Slot.Length == 0)
                a.Keys = new List<string>(keys);
    }

    /// <summary>v1.29.0：按 Slot 改键 —— 只改各套方案里同 Slot 的动作（RT 的开枪与加速互不牵连）。</summary>
    public void ApplySlotKeys(string slot, List<string> keys)
    {
        if (slot.Length == 0) return;
        foreach (var a in All)
            if (string.Equals(a.Slot, slot, StringComparison.OrdinalIgnoreCase))
                a.Keys = new List<string>(keys);
    }

    /// <summary>v1.33.2：把「一个按钮管多件事」的动作 Slot 唯一化到本方案（drive.shoot / drive.boost …）。
    /// 旧数据里的全局 shoot/accel 一并换掉，没有 Slot 的历史数据补齐 —— 否则改一行会连坐同按钮的其他动作。
    /// 单独占一个按钮的动作则清掉 Slot（保持按钮级联动）。返回是否改动过。</summary>
    public static bool NormalizeSlots(IEnumerable<ControlScheme> list)
    {
        bool changed = false;
        var defs = Defaults();
        foreach (var s in list)
        {
            var def = defs.FirstOrDefault(d => d.Id == s.Id);
            foreach (var group in s.All.Where(a => a.Xbox.Length > 0)
                         .GroupBy(a => a.Xbox, StringComparer.OrdinalIgnoreCase))
            {
                var acts = group.ToList();
                if (acts.Count < 2)
                {
                    foreach (var one in acts)
                        if (one.Slot.Length > 0) { one.Slot = ""; changed = true; }
                    continue;
                }
                // v1.33.2：旧数据是「一个按钮一个键」时代留下的 —— 同按钮几行的键完全一样，
                // 说明当年被连坐刷成了同一个键。第一行保留用户值，其余行按默认方案恢复自己的键。
                if (acts.All(x => x.Slot.Length == 0) && acts[0].Keys.Count > 0
                    && acts.All(x => x.Keys.SequenceEqual(acts[0].Keys)) && def != null)
                {
                    var defActs = def.All.Where(x => string.Equals(x.Xbox, acts[0].Xbox, StringComparison.OrdinalIgnoreCase)).ToList();
                    if (defActs.Count == acts.Count)
                        for (int i = 1; i < acts.Count; i++)
                        {
                            acts[i].Keys = new List<string>(defActs[i].Keys);
                            changed = true;
                        }
                }
                for (int i = 0; i < acts.Count; i++)
                {
                    var want = s.Id + "." + SlotTag(acts[i].Name, i);
                    if (!string.Equals(acts[i].Slot, want, StringComparison.Ordinal))
                    {
                        acts[i].Slot = want;
                        changed = true;
                    }
                }
            }
        }
        return changed;
    }

    /// <summary>同按钮多动作里的一行取个稳定的槽名后缀：开枪 → shoot；加速 / 蹬车 / 拉右伞绳 → boost；其它 aN。</summary>
    private static string SlotTag(string name, int index)
    {
        if (name.Contains("开枪")) return "shoot";
        if (name.Contains("加速") || name.Contains("蹬车") || name.Contains("伞绳")) return "boost";
        return "a" + index;
    }

    /// <summary>v1.22.0：同一个手柄按钮在八套方案里被哪些动作复用（用于提示「改一个全变」）。</summary>
    public static List<string> PadOwners(IEnumerable<ControlScheme> schemes, string pad)
    {
        var names = new List<string>();
        if (pad.Length == 0) return names;
        foreach (var s in schemes)
            foreach (var a in s.All)
                if (string.Equals(a.Xbox, pad, StringComparison.OrdinalIgnoreCase) && !names.Contains(a.Name))
                    names.Add(a.Name);
        return names;
    }

    /// <summary>从 InputMap（= 游戏内读出来的绑定）反向刷新方案里的手柄按钮动作，返回改动条数。</summary>
    public int SyncFromXboxMap(InputMap map)
    {
        int n = 0;
        foreach (var a in All)
        {
            if (a.Xbox.Length == 0) continue;
            // v1.29.1：有 Slot 的动作（RT 的开枪 / 加速）各自独立，不从「一个按钮一个槽」的层表反推 ——
            // 否则每读一次层键位，两行又会被刷成同一个键。
            // v1.33.2-hotfix：只有「这个按钮最后改的那条」才跟着层走（PadOwner），其余同按钮动作保持不动。
            if (a.Slot.Length > 0)
            {
                var pk = KeyOfPad(a.Xbox);
                if (pk.Length == 0) continue;
                if (!map.PadOwner.TryGetValue(pk, out var own)) continue;
                if (!string.Equals(own, Id + "#" + a.Name, StringComparison.Ordinal)) continue;
            }
            var key = KeyOfPad(a.Xbox);
            if (key.Length == 0) continue;
            if (!map.XboxMap.TryGetValue(key, out var v) || string.IsNullOrWhiteSpace(v) || v == "未绑定") continue;
            if (a.Keys.Count == 1 && a.Keys[0] == v) continue;
            a.Keys = new List<string> { v };
            n++;
        }
        return n;
    }
}
