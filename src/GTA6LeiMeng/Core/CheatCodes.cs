using System.Text.Json;

namespace LeiMeng.Core;

public sealed class CheatCode
{
    public string Key = "";
    public string Name = "";
    public string Desc = "";
    public string Group = "";
    public CheatCode() { }
    public CheatCode(string key, string name, string desc, string group) { Key = key; Name = name; Desc = desc; Group = group; }
}

/// <summary>
/// 作弊码集合（风灵月影式「全部解锁」）：一次性把所有功能开关写进 trainer.json，
/// 并落一份 cheats-unlocked.json 供内置菜单插件读取。
/// </summary>
public static class CheatCodes
{
    public static readonly CheatCode[] All =
    {
        new("veh_spawn_all",  "解锁全部载具",     "车库 / 车辆生成器全开",       "载具"),
        new("veh_upgrade",    "载具满改",         "当前载具性能与外观件全满",     "载具"),
        new("veh_invincible", "载具无敌",         "撞击、爆炸、落水都不损毁",     "载具"),
        new("weapon_all",     "解锁全部武器",     "武器轮盘与改装件全开",         "武器"),
        new("weapon_ammo",    "无限弹药",         "弹匣与备弹不减少",             "武器"),
        new("weapon_upgrade", "武器满改",         "全部配件与涂装解锁",           "武器"),
        new("money_max",      "金钱最大化",       "账户余额锁定在高位",           "经济"),
        new("shop_free",      "商店免费",         "所有商店 0 元结算",            "经济"),
        new("property_all",   "解锁全部产业",     "房产 / 车库 / 生意全开",       "经济"),
        new("wardrobe_all",   "解锁全部服装",     "男女主全部服装与配饰",         "角色"),
        new("skill_max",      "能力全满",         "体力 / 射击 / 驾驶 / 潜行满级", "角色"),
        new("body_full",      "身体状态全满",     "血量护甲体力氧气全满",         "角色"),
        new("wanted_off",     "通缉清零",         "立即清除通缉星级",             "通缉"),
        new("police_off",     "关闭警察",         "不再生成警力与直升机",         "通缉"),
        new("skip_prologue",  "跳过序章",         "直接从自由探索开始",           "世界"),
        new("time_set",       "时间与天气",       "锁定时间、切换天气",           "世界"),
        new("radio_all",      "解锁全部电台",     "所有电台与曲目可听",           "世界"),
        new("teleport",       "传送至航点",       "瞬移到地图标记点",             "世界"),
        new("no_ragdoll",     "不倒地",           "被撞不进入布娃娃状态",         "趣味"),
        new("photo_mode",     "拍照模式全开",     "滤镜、镜头、姿势全部解锁",     "趣味"),
        new("debug_menu",     "调试菜单",         "内置菜单插件的高级面板",       "趣味"),
    };

    public static string File => Path.Combine(AppPaths.BaseDir, "cheats-unlocked.json");

    private static readonly JsonSerializerOptions Opts = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    /// <summary>一键解锁：trainer.json 全开 + 生成 cheats-unlocked.json。</summary>
    public static (bool ok, string message) UnlockAll()
    {
        try
        {
            var map = TrainerStore.Load();
            foreach (var f in TrainerFeatures.All) map[f.Key] = true;
            foreach (var c in All) map[c.Key] = true;
            TrainerStore.Save(map);

            var payload = new
            {
                unlocked = true,
                time = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                version = AppPaths.LauncherVersion,
                cheats = All.Select(c => new { c.Key, c.Name, c.Group }).ToArray(),
                features = TrainerFeatures.All.Select(f => f.Key).ToArray()
            };
            System.IO.File.WriteAllText(File, JsonSerializer.Serialize(payload, Opts));
            return (true, LeiMeng.Core.I18n.F("已解锁 {0} 条作弊码 + {1} 项功能开关", (All.Length), (TrainerFeatures.All.Length)));
        }
        catch (Exception ex) { return (false, "解锁失败：" + ex.Message); }
    }

    /// <summary>一键关闭：trainer.json 全部置 false + cheats-unlocked.json 标记 unlocked=false。</summary>
    public static (bool ok, string message) LockAll()
    {
        try
        {
            var map = TrainerStore.Load();
            foreach (var f in TrainerFeatures.All) map[f.Key] = false;
            foreach (var c in All) map[c.Key] = false;
            TrainerStore.Save(map);

            var payload = new
            {
                unlocked = false,
                time = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                version = AppPaths.LauncherVersion,
                cheats = Array.Empty<object>(),
                features = Array.Empty<string>()
            };
            System.IO.File.WriteAllText(File, JsonSerializer.Serialize(payload, Opts));
            return (true, LeiMeng.Core.I18n.F("已关闭 {0} 条作弊码 + {1} 项功能开关", (All.Length), (TrainerFeatures.All.Length)));
        }
        catch (Exception ex) { return (false, "关闭失败：" + ex.Message); }
    }

    public static bool IsUnlocked()
    {
        try
        {
            if (!System.IO.File.Exists(File)) return false;
            using var doc = JsonDocument.Parse(System.IO.File.ReadAllText(File));
            return doc.RootElement.TryGetProperty("unlocked", out var v) && v.ValueKind == JsonValueKind.True;
        }
        catch { return false; }
    }

    public static int UnlockedCount()
    {
        if (!IsUnlocked()) return 0;
        try
        {
            var map = TrainerStore.Load();
            return All.Count(c => map.TryGetValue(c.Key, out var v) && v);
        }
        catch { return All.Length; }
    }
}
