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
            new SchemeAction("", "目标/小地图", "↓"),
            new SchemeAction("", "引爆炸药", "→"),
            new SchemeAction("", "奔跑", "F"),
            new SchemeAction("", "移动", "W", "A", "S", "D"),
            right: new[]
            {
                new SchemeAction("Menu", "暂停", "Esc"),
                new SchemeAction("RB", "找掩护", "C"),
                new SchemeAction("RT", "开枪", "鼠标左键"),
                new SchemeAction("Y", "互动", "Y"),
                new SchemeAction("X", "近战", "X"),
                new SchemeAction("B", "蹲下", "LCtrl"),
                new SchemeAction("A", "跳跃/攀爬", "Space"),
                new SchemeAction("", "向后看", "H"),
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
            new SchemeAction("", "喇叭/氮气加速", "F"),
            new SchemeAction("", "转向", "W", "A", "S", "D"),
            right: new[]
            {
                new SchemeAction("", "暂停", "Esc"),
                new SchemeAction("RT", "开枪", "E") { Slot = "shoot" },
                new SchemeAction("RT", "加速", "C") { Slot = "accel" },
                new SchemeAction("Y", "离开载具", "Y"),
                new SchemeAction("X", "近战", "X"),
                new SchemeAction("B", "大灯", "B"),
                new SchemeAction("A", "手刹", "Space"),
                new SchemeAction("", "向后看", "H"),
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
                new SchemeAction("RT", "开枪", "E") { Slot = "shoot" },
                new SchemeAction("RT", "加速", "C") { Slot = "accel" },
                new SchemeAction("Y", "离开载具", "Y"),
                new SchemeAction("LB", "左偏航", "X"),
                new SchemeAction("RB", "右偏航", "B"),
                new SchemeAction("", "向后看", "H"),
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
                new SchemeAction("RT", "开枪", "E") { Slot = "shoot" },
                new SchemeAction("RT", "蹬车/向前移动", "C") { Slot = "accel" },
                new SchemeAction("Y", "下车", "Y"),
                new SchemeAction("X", "近战", "X"),
                new SchemeAction("B", "连跳", "Space"),
                new SchemeAction("A", "冲刺", "LShift"),
                new SchemeAction("", "向后看", "H"),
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
                new SchemeAction("", "向后看", "H"),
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
                new SchemeAction("RT", "开枪", "E") { Slot = "shoot" },
                new SchemeAction("RT", "拉右伞绳", "C") { Slot = "accel" },
                new SchemeAction("Y", "脱离降落伞", "Y"),
                new SchemeAction("A", "打开降落伞", "Space"),
                new SchemeAction("", "向后看", "H"),
                new SchemeAction("", "环顾四周", "K", "L"),
            }),
    };


    private static ControlScheme Make(string id, string name, SchemeAction first, SchemeAction second, SchemeAction third,
        SchemeAction fourth, SchemeAction fifth, SchemeAction sixth, SchemeAction seventh, SchemeAction eighth,
        SchemeAction ninth, SchemeAction[] right)
        => Build(id, name, new[] { first, second, third, fourth, fifth, sixth, seventh, eighth, ninth }, right);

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
                    return list;
            }
        }
        catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("读取 input.schemes.json 失败，用默认方案：") + ex.Message); }
        return Defaults().ToList();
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
        var seen = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var s in schemes)
            foreach (var a in s.All)
            {
                var key = KeyOfPad(a.Xbox);
                if (key.Length == 0) continue;
                if (a.Keys.Count == 0) { if (!seen.ContainsKey(key)) seen[key] = new List<string>(); continue; }
                if (!seen.ContainsKey(key) || seen[key].Count == 0) seen[key] = a.Keys;
            }
        foreach (var kv in seen) map.XboxMap[kv.Key] = kv.Value.Count > 0 ? kv.Value[0] : "未绑定";
    }

    /// <summary>v1.22.0：改一个动作的键位 = 改这个手柄按钮在八套方案里的全部同按钮动作（游戏里只有一个槽位）。</summary>
    public void ApplyPadKeys(string pad, List<string> keys)
    {
        if (pad.Length == 0) return;
        foreach (var a in All)
            if (string.Equals(a.Xbox, pad, StringComparison.OrdinalIgnoreCase))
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
            if (a.Slot.Length > 0) continue;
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
