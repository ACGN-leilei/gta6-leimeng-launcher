using Microsoft.Win32;

namespace LeiMeng.Core;

public sealed class BootPick
{
    public string Mode = "";          // fusion | revictory | foxhound | victory | darner | mandy | none
    public string Title = LeiMeng.Core.I18n.T("不可用");
    public string Reason = "";
    public string Gpu = LeiMeng.Core.I18n.T("未识别显卡");
    public int Score;
    public bool Ok => Mode.Length > 0;
}

/// <summary>
/// 启动方式清单与选择。v1.28.0：默认层改成 larp（社区增强 fork），
/// 自动排序 larp → Darner → 显卡品牌推荐层（英伟达 Foxhound / AMD ReVIctory）→ 另一个已装的层，
/// 下拉里可以手动选任意一层。
/// </summary>
public static class AutoBoot
{
    /// <summary>v1.31.0：内置四层 + 用户自己加的层（layers.json）—— 启动方式下拉、侧栏「已连接」、关于页都读这里。</summary>
    public static (string mode, string name)[] Choices
    {
        get
        {
            var list = new List<(string mode, string name)>
            {
                // v1.33.8：vodka 排第一（同机实测帧数比 larp 高，且已内置离线包）
                ("vodka", "Vodka"),
                // v1.33.8：显示名按用户要求改成 LarpCity（内部键、目录、进程名仍是 larp）
                ("larp", "LarpCity"),
                ("darner", "Darner"),
                ("foxhound", "Foxhound"),
                ("revictory", "ReVIctory"),
            };
            foreach (var c in LayerStore.Choices()) list.Add(c);
            // v1.31.2：被隐藏的内置层不出现在启动方式 / 侧栏「已连接」/ 关于页里（文件还在）
            var hidden = AppConfig.Load().HiddenLayers ?? new List<string>();
            if (hidden.Count > 0) list.RemoveAll(c => hidden.Contains(c.name, StringComparer.OrdinalIgnoreCase));
            return list.ToArray();
        }
    }

    private static string[]? _gpus;

    public static string[] Gpus
    {
        get
        {
            if (_gpus != null) return _gpus;
            var list = new List<string>();
            try
            {
                using var root = Registry.LocalMachine.OpenSubKey(
                    @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
                if (root != null)
                {
                    foreach (var sub in root.GetSubKeyNames())
                    {
                        if (sub.Length != 4 || !sub.All(char.IsDigit)) continue;
                        using var k = root.OpenSubKey(sub);
                        if (k?.GetValue("DriverDesc") is string name && name.Trim().Length > 0 && !list.Contains(name.Trim()))
                            list.Add(name.Trim());
                    }
                }
            }
            catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("读取显卡信息失败：") + ex.Message); }
            if (list.Count == 0) list.Add(LeiMeng.Core.I18n.T("未识别显卡"));
            _gpus = list.ToArray();
            return _gpus;
        }
    }

    public static string GpuSummary => string.Join(" / ", Gpus);

    public static string GpuPrimary =>
        Gpus.FirstOrDefault(g => g.Contains("RTX", StringComparison.OrdinalIgnoreCase))
        ?? Gpus.FirstOrDefault(g => g.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase))
        ?? Gpus[0];

    public static bool HasNvidia => Gpus.Any(g => g.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase));
    public static bool HasRtx => Gpus.Any(g => g.Contains("RTX", StringComparison.OrdinalIgnoreCase));

    public static bool Available(string mode, AppConfig cfg) => mode switch
    {
        "fusion" => File.Exists(Path.Combine(cfg.FoxhoundDir, "Foxhound.exe")),
        "foxhound" => File.Exists(Path.Combine(cfg.FoxhoundDir, "Foxhound.exe")),
        "revictory" => File.Exists(LauncherActions.RevictoryExe(cfg)),
        "victory" => false,   // 界面已移除 VIctory-NVIDIA，保留模式名只为兼容旧配置
        "darner" => File.Exists(LauncherActions.DarnerExe(cfg)),
        "larp" => File.Exists(LauncherActions.LarpExe(cfg)),
        "vodka" => File.Exists(LauncherActions.VodkaExe(cfg)),
        _ => LayerStore.Available(mode)
    };

    /// <summary>v1.28.0：默认层固定是 larp；显卡品牌只在 larp 与 Darner 都不可用时用来挑备选
    /// （英伟达 → Foxhound，AMD / 其它 → ReVIctory）。</summary>
    public static string Recommend()
    {
        if (HasNvidia) return "foxhound";
        if (Gpus.Any(g => g.Contains("AMD", StringComparison.OrdinalIgnoreCase) ||
                          g.Contains("Radeon", StringComparison.OrdinalIgnoreCase))) return "revictory";
        return "foxhound";
    }

    public static string RecommendName => NameOf(Recommend());

    public static string NameOf(string mode)
    {
        foreach (var c in Choices) if (c.mode == mode) return c.name;
        return mode;
    }

    /// <summary>v1.33.8：内部键 → 界面显示名（larp 层显示成 LarpCity，用户 m35159）；v1.34.0 补 vodka → Vodka（用户 m35363 第 2 条）。</summary>
    public static string Label(string key)
    {
        if (string.Equals(key, "larp", StringComparison.OrdinalIgnoreCase)) return "LarpCity";
        if (string.Equals(key, "vodka", StringComparison.OrdinalIgnoreCase)) return "Vodka";
        return key;
    }

    /// <summary>v1.33.8：界面显示名 → 内部键（存档目录 / 控制方案 / roots 表里都还是 larp）。</summary>
    public static string Key(string name) =>
        string.Equals(name, "LarpCity", StringComparison.OrdinalIgnoreCase) ? "larp" : name;

    /// <summary>自动排序（v1.28.0）：larp 优先 → Darner → 显卡品牌推荐层 → 另一个已装的层。</summary>
    public static BootPick Auto(AppConfig cfg)
    {
        var gpu = GpuSummary;
        bool rtx = HasRtx;

        // v1.33.8：默认层改成 vodka（larp 的 skuza 分支，同机实测 21.7 ms vs 28–29 ms）
        if (Available("vodka", cfg))
            return new BootPick
            {
                Mode = "vodka",
                Title = "Vodka",
                Reason = LeiMeng.Core.I18n.T("默认层 · larp 的 skuza 分支 · 同机实测帧数更高 · 自带运行时校验"),
                Gpu = gpu,
                Score = 112
            };

        if (Available("larp", cfg))
            return new BootPick
            {
                Mode = "larp",
                Title = "LarpCity",
                Reason = LeiMeng.Core.I18n.T("vodka 未装 · 社区增强 fork · DLSS / FSR / 内置修改器"),
                Gpu = gpu,
                Score = 110
            };

        if (Available("darner", cfg))
            return new BootPick
            {
                Mode = "darner",
                Title = "Darner",
                Reason = rtx ? "larp 未装 · 用 Darner（超分 + 帧生成全开）" : LeiMeng.Core.I18n.T("larp 未装 · 用 Darner"),
                Gpu = gpu,
                Score = rtx ? 104 : 96
            };

        var rec = Recommend();
        if (Available(rec, cfg))
            return new BootPick
            {
                Mode = rec,
                Title = NameOf(rec),
                Reason = rec == "foxhound" ? LeiMeng.Core.I18n.T("larp / Darner 未装 · 英伟达显卡推荐 Foxhound") : LeiMeng.Core.I18n.T("larp / Darner 未装 · AMD 显卡推荐 ReVIctory"),
                Gpu = gpu,
                Score = 92
            };

        var other = rec == "foxhound" ? "revictory" : "foxhound";
        if (Available(other, cfg))
            return new BootPick
            {
                Mode = other,
                Title = NameOf(other),
                Reason = LeiMeng.Core.I18n.T("推荐层未装 · 用另一个已装的层"),
                Gpu = gpu,
                Score = 88
            };

        return new BootPick
        {
            Mode = "",
            Title = LeiMeng.Core.I18n.T("没有可用启动层"),
            Reason = LeiMeng.Core.I18n.T("兼容层都没找到，先在「开源兼容层」页设置安装目录"),
            Gpu = gpu,
            Score = 0
        };
    }

    /// <summary>下拉里手选了就用手选的（v1.28.0：larp / Darner / Foxhound / ReVIctory 四项）；不可用才回落自动排序。</summary>
    public static BootPick Pick(AppConfig cfg)
    {
        var choice = string.IsNullOrWhiteSpace(cfg.BootChoice) ? "vodka" : cfg.BootChoice;
        if (Choices.Any(c => c.mode == choice) && Available(choice, cfg))
            return new BootPick
            {
                Mode = choice,
                Title = NameOf(choice),
                Reason = LeiMeng.Core.I18n.T("手动选择 · 直接启动该层"),
                Gpu = GpuSummary,
                Score = 120
            };
        return Auto(cfg);
    }
}
