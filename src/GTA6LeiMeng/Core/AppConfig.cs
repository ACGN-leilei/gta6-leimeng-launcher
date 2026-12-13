using System.Text.Json;
using System.Text.Json.Serialization;

namespace LeiMeng.Core;

public sealed class AppConfig
{
    public string GameDir { get; set; } = "";
    public string FoxhoundDir { get; set; } = AppPaths.LayerDir("Foxhound");
    public string VictoryDir { get; set; } = AppPaths.LayerDir("VIctory-NVIDIA");
    public string VictoryHome { get; set; } = AppPaths.LayerDir("VIctory-Data");
    public string DarnerDir { get; set; } = AppPaths.LayerDir("Darner");
    public string DarnerHome { get; set; } = AppPaths.LayerDir("Darner-Data");
    public string DarnerArgs { get; set; } = "--series-s --res 1080to1440 --dlss balanced";
    public string RevictoryDir { get; set; } = AppPaths.LayerDir("ReVIctory");
    public string RevictoryHome { get; set; } = AppPaths.LayerDir("ReVIctory-Data");
    public string RevictoryArgs { get; set; } = "";

    // ---- v1.27.0：larp 层（gamingwithhomie/larp，VIctory 的社区增强 fork，Series S/X 双档）----
    /// <summary>larp 的程序目录：bin\larp.exe、bin\launch.ps1、options.ini、series-s.cmd 都在这一层。</summary>
    public string LarpDir { get; set; } = AppPaths.LayerDir("Larp");
    /// <summary>larp 的数据目录：data\ 存档、cache\ 着色器缓存、logs\play.log、controls.ini。
    /// 默认跟程序目录同一层（larp 的 launch.ps1 把 cache/data 放在自己目录下）。</summary>
    public string LarpHome { get; set; } = AppPaths.LayerDir("Larp");
    /// <summary>true = 按 Xbox Series S 跑（--console series-s，显存预算 3977 MB 那一档，8 GB 卡更稳）；false = Series X。</summary>
    public bool LarpSeriesS { get; set; } = true;
    /// <summary>true = 保留开场动画（启动参数不加 -skipToIIS）。</summary>
    public bool LarpIntro { get; set; } = false;

    /// <summary>v1.28.7：larp 自带 mods\ DLL/ASI 加载器（上游 README「Built-in mods\ DLL/ASI Loader」），
    /// 开启后启动器把蕾萌修改器装进 &lt;larp&gt;\mods\，游戏内按 F3 呼出（与 Darner 层同一套菜单、同一份 trainer.json）。</summary>
    public bool LarpTrainer { get; set; } = true;

    /// <summary>v1.28.14：锁住 larp 版本、不跟上游更新（v1.1.11 起会强制把游戏 TAA 压成 0，画面出马赛克 / 环境黑闪）。</summary>
    public bool LarpLock { get; set; } = true;

    // ---------------- v1.33.12：vodka（第五层，skuza-oss/vodka —— larp 的 skuza 分支）----------------

    /// <summary>vodka 的程序目录：vodka.exe（runner）、vodka-launcher.exe、D3D12/dlss/fsr/xess 等运行时目录、bindings.ini 都在这一层。</summary>
    public string VodkaDir { get; set; } = AppPaths.LayerDir("Vodka");
    /// <summary>vodka 的数据目录：data\（存档与 settings.ini）、cache\（管线缓存）、logs\play.log。默认与程序目录同一层。</summary>
    public string VodkaHome { get; set; } = AppPaths.LayerDir("Vodka");
    /// <summary>true = 按 Xbox Series S 跑（--console series-s，显存预算小的那一档，8 GB 卡更稳）；false = Series X。</summary>
    public bool VodkaSeriesS { get; set; } = true;
    /// <summary>v1.24.0：Foxhound 层的数据目录（存档、缓存都在这）。跟 FoxhoundDir 是两回事：那是程序目录。</summary>
    public string FoxhoundHome { get; set; } = AppPaths.LayerDir("Foxhound-Data");
    /// <summary>v1.24.0：启动器「通用存档库」目录（各层共用的那一份）。空 = 用 启动器目录\saves-universal。</summary>
    /// <summary>v1.33.8：修改器 / 联机工具的包目录覆盖（键 = 工具 Id，如 kerosene / menyoo），用户在「安装位置」里改。</summary>
    public Dictionary<string, string> ToolHomes { get; set; } = new();

    public string SaveUniversalDir { get; set; } = "";
    /// <summary>启动方式：darner（默认）/ foxhound / revictory。v1.12.0 起去掉「自动（融合）」与 Mandy 层。</summary>
    // v1.33.8：默认启动方式改成 vodka（larp 的 skuza 分支，同机实测帧数更高）
    public string BootChoice { get; set; } = "vodka";
    /// <summary>v1.33.8：默认值改成 vodka 时的一次性迁移标记 —— 迁过一次就不再动，玩家之后手动选 Larp 不会被重置回 vodka。</summary>
    public bool BootVodkaMigrated { get; set; }
    public string SaveBackupDir { get; set; } = "";
    public string Mirror { get; set; } = "https://ghfast.top/";
    /// <summary>v1.33.0：自更新的仓库地址（About 页显示用；真正的仓库常量在 SelfUpdate.Repo）。</summary>
    public string SelfRepo { get; set; } = SelfUpdate.Repo;
    /// <summary>v1.31.2：被隐藏的内置层（索引 4 层里的名字）—— 界面不显示，文件不动，随时可恢复。</summary>
    public List<string> HiddenLayers { get; set; } = new();
    /// <summary>v1.32.0：界面语言。auto = 跟随系统显示语言；zh = 中文；en = English。环境变量 LEIMENG_UI_LANG 优先。</summary>
    public string UiLanguage { get; set; } = "auto";

    /// <summary>v1.33.2：可选 GitHub Token —— 匿名每小时只有 60 次 API，填了能到 5000 次（releases 检查更新才用得上）。</summary>
    public string GitHubToken { get; set; } = "";

    /// <summary>v1.33.5：下载 release 资产用的镜像前缀，比如 https://ghfast.top/ 。留空就自动按内置顺序试。</summary>
    public string GitHubMirror { get; set; } = "";
    /// <summary>v1.33.0：启动时自动检查更新 —— 发现新版就静默下载、解压、替换并重启（About 页可关）。</summary>
    public bool AutoSelfUpdate { get; set; } = true;
    public bool AutoDetectGame { get; set; } = true;
    public int LastPage { get; set; } = 0;
    public string DefaultBoot { get; set; } = "foxhound";   // foxhound | victory | direct
    public string VictoryArgs { get; set; } = "--series-s --dlss quality --res 1080to1440";
    public bool CloseAfterLaunch { get; set; } = false;
    /// <summary>启动 Foxhound 后自动点它窗口里的「开始游戏」。</summary>
    public bool AutoClickStart { get; set; } = true;

    /// <summary>v1.8.4：启动后把游戏窗口切成无边框全屏（启动器套的，随时能关）。</summary>
    public bool Fullscreen { get; set; } = false;

    /// <summary>v1.8.4：游戏窗口标题里显示帧率（对应 Foxhound 的 fps = title / off）。</summary>
    public bool ShowFps { get; set; } = true;

    /// <summary>v1.8.9：Darner 层启用自带键鼠补丁（DARNER_MNK=1），鼠标才能控视角。</summary>
    public bool DarnerMnk { get; set; } = true;

    /// <summary>v1.9.3：Darner 的 DLSS 帧生成倍数（2-6，0 = 不补参数）。实测 --framegen 6 在这套 relay 上必崩（device removed 0x887A002B），默认保持关闭。</summary>
    public int DarnerFramegen { get; set; } = 0;

    /// <summary>v1.23.1：显存预算（MB），0 = 不传这条参数（默认）。
    /// 手传 6144 会把 darner 的贴图 park 线压到 5529 MB（预算 × 0.9），比不传更容易把贴图踢出去 ——
    /// 不传时 darner 按 Windows 给的预算（本机 7123 MB）自己留 512 MB 余量，park 线 6410 MB。
    /// v1.14.0 起这里默认 6144，是当时为「过场皮肤闪」下的判断，v1.23.0/1.23.1 已证伪：真正的黑闪是贴图被反复丢弃重传。</summary>
    public int DarnerVramMb { get; set; } = 0;

    /// <summary>v1.6.7：直跑 Foxhound 的 victory.exe，跳过「欢迎 / 浏览目录 / 确认」三步。
    /// v1.10.0：默认关闭。直跑会连 Foxhound 的「Getting ready」着色器/管线预热一起跳过，
    /// 管线变成边玩边编，贴图上传排队时被灰纹理顶替（victory 日志每秒约 98 次 neutral texture），
    /// 过场人物贴图就闪。走界面预热完再进游戏（v1.8.4 前的行为）不闪。</summary>
    public bool DirectLaunch { get; set; } = true;

    /// <summary>v1.10.0：直跑前先补跑 Foxhound 的预热（victory.exe shaders + warm）。
    /// 首次约 20 分钟，之后按 victory.exe 的版本只跑一次；关掉就完全直跑（画面会闪）。</summary>
    public bool PreWarmBeforeDirect { get; set; } = true;

    /// <summary>v1.15.0：游戏窗口显示方式 —— true = 带标题栏的普通窗口（1600x900 居中，默认）；
    /// false = 保持层给的无边框铺满。与 Fullscreen 互斥：Fullscreen 优先。</summary>
    public bool GameWindowed { get; set; } = true;

    /// <summary>v1.7.0：启动游戏后摘掉游戏窗口的输入法上下文（ImmAssociateContext），避免中文输入法抢按键。</summary>
    public bool SuppressIme { get; set; } = true;

    /// <summary>v1.7.2：启动游戏后注入 gta6-mod-sdk 宿主，让 trainer.json 的作弊开关与游戏内 F5 菜单真的生效。</summary>
    public bool InjectModSdk { get; set; } = true;

    /// <summary>编译管线剩余分钟数超过它，就自动点 Foxhound 的「跳过：边玩边编译」。0 = 从不跳过。</summary>
    public int AutoSkipCompileMinutes { get; set; } = 0;   // v1.14.0：默认不跳过 —— 让「正在翻译着色器」跑完再进游戏

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static AppConfig Load()
    {
        try
        {
            if (File.Exists(AppPaths.ConfigFile))
            {
                var cfg = JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(AppPaths.ConfigFile), JsonOpts);
                if (cfg != null)
                {
                    // v1.33.0：老配置里存着错的默认仓库（leimeng-lab/…），自更新按它查不到 Release，改回真地址
                    if (string.IsNullOrWhiteSpace(cfg.SelfRepo) ||
                        cfg.SelfRepo.StartsWith("leimeng-lab/", StringComparison.OrdinalIgnoreCase))
                        cfg.SelfRepo = SelfUpdate.Repo;

                    // v1.33.8（用户 m33677 第 4 条）：路径里的「盘符根反斜杠」被吃掉过一次 ——
                    // 配置存成 E:Vodka（不是 E:\Vodka），Path.Combine 拼出 E:Vodka\vodka.exe，
                    // 那是「E 盘当前目录 relativ」→ File.Exists=false → 侧栏显示「缺失」、
                    // 点启动只弹一句「没找到 vodka.exe」就退出。读配置时统一补回来。
                    cfg.FixDrivePaths();
                    // v1.34.17：配置里的盘不在了（典型：默认的 E 盘）就改到 启动器目录\layers\名字 并写回
                    if (cfg.HealMissingDrives()) { try { cfg.Save(); } catch { } }
                    return cfg;
                }
            }
        }
        catch (Exception ex)
        {
            Logger.Warn(LeiMeng.Core.I18n.T("读取配置失败，使用默认值：") + ex.Message);
        }
        return new AppConfig();
    }

    /// <summary>v1.33.8：把 "E:Vodka" 这种「盘符 + 缺根反斜杠」的路径修成 "E:\Vodka"。
    /// 只动盘符后紧跟非分隔符的情况，正常路径原样返回；ToolHomes 里的值一并修。</summary>
    public void FixDrivePaths()
    {
        string F(string? p)
        {
            if (string.IsNullOrWhiteSpace(p)) return p ?? "";
            p = p.Trim();
            if (p.Length > 2 && p[1] == ':' && p[2] != '\\' && p[2] != '/') return p.Substring(0, 2) + "\\" + p.Substring(2);
            return p;
        }
        GameDir = F(GameDir);
        FoxhoundDir = F(FoxhoundDir);
        FoxhoundHome = F(FoxhoundHome);
        VictoryDir = F(VictoryDir);
        VictoryHome = F(VictoryHome);
        DarnerDir = F(DarnerDir);
        DarnerHome = F(DarnerHome);
        RevictoryDir = F(RevictoryDir);
        RevictoryHome = F(RevictoryHome);
        LarpDir = F(LarpDir);
        LarpHome = F(LarpHome);
        VodkaDir = F(VodkaDir);
        VodkaHome = F(VodkaHome);
        SaveUniversalDir = F(SaveUniversalDir);
        SaveBackupDir = F(SaveBackupDir);
        if (ToolHomes != null)
            foreach (var k in ToolHomes.Keys.ToList()) ToolHomes[k] = F(ToolHomes[k]);
    }

    /// <summary>v1.34.17（玩家反馈：本机没有 E 盘）：以前所有层的默认目录写死 E:\Vodka、E:\Larp……，
    /// 单盘机器上一装/一更新就写不进去。现在默认是 启动器目录\layers\名字，
    /// 老配置里指向的盘不在了（或值是空的）也在这里改过来 —— 只判断「盘还在不在」，
    /// 玩家手选的、盘存在的目录一律不动。</summary>
    public bool HealMissingDrives()
    {
        bool changed = false;

        string H(string? p, string folder)
        {
            var alt = AppPaths.LayerDir(folder);
            if (string.IsNullOrWhiteSpace(p)) { changed = true; return alt; }
            if (AppPaths.DriveOk(p)) return p;
            Logger.Warn(LeiMeng.Core.I18n.F("{0} 的盘不在了，改用 {1}", p, alt));
            changed = true;
            return alt;
        }

        VodkaDir = H(VodkaDir, "Vodka");
        VodkaHome = H(VodkaHome, "Vodka");
        LarpDir = H(LarpDir, "Larp");
        LarpHome = H(LarpHome, "Larp");
        DarnerDir = H(DarnerDir, "Darner");
        DarnerHome = H(DarnerHome, "Darner-Data");
        FoxhoundDir = H(FoxhoundDir, "Foxhound");
        FoxhoundHome = H(FoxhoundHome, "Foxhound-Data");
        VictoryDir = H(VictoryDir, "VIctory-NVIDIA");
        VictoryHome = H(VictoryHome, "VIctory-Data");
        RevictoryDir = H(RevictoryDir, "ReVIctory");
        RevictoryHome = H(RevictoryHome, "ReVIctory-Data");

        if (!string.IsNullOrWhiteSpace(GameDir) && !AppPaths.DriveOk(GameDir))
        {
            Logger.Warn(LeiMeng.Core.I18n.F("游戏目录 {0} 的盘也不在了 —— 到「启动游戏吧」重新识别一下", GameDir));
            GameDir = "";
            changed = true;
        }

        if (ToolHomes != null)
        {
            var dead = ToolHomes.Keys.Where(k => !string.IsNullOrWhiteSpace(ToolHomes[k]) && !AppPaths.DriveOk(ToolHomes[k])).ToList();
            foreach (var k in dead)
            {
                Logger.Warn(LeiMeng.Core.I18n.F("工具 {0} 的目录 {1} 的盘不在了，改回默认位置", k, ToolHomes[k]));
                ToolHomes.Remove(k);
                changed = true;
            }
        }

        if (!string.IsNullOrWhiteSpace(SaveUniversalDir) && !AppPaths.DriveOk(SaveUniversalDir)) { SaveUniversalDir = ""; changed = true; }
        if (!string.IsNullOrWhiteSpace(SaveBackupDir) && !AppPaths.DriveOk(SaveBackupDir)) { SaveBackupDir = ""; changed = true; }
        return changed;
    }

    public void Save()    {
        try
        {
            File.WriteAllText(AppPaths.ConfigFile, JsonSerializer.Serialize(this, JsonOpts));
        }
        catch (Exception ex)
        {
            Logger.Warn(LeiMeng.Core.I18n.T("保存配置失败：") + ex.Message);
        }
    }

    public string ResolvedGameDir()
    {
        if (!string.IsNullOrWhiteSpace(GameDir) && GameLocator.LooksLikeGame(GameDir))
            return GameDir.TrimEnd('\\');
        if (!AutoDetectGame) return GameDir;
        var found = GameLocator.Detect();
        if (!string.IsNullOrWhiteSpace(found)) { GameDir = found; return found; }
        return GameDir;
    }
}
