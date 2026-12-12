using System.Text.RegularExpressions;

namespace LeiMeng.Core;

/// <summary>
/// 按本机硬件评估能否跑动 GTA6，并给出建议画质与预估帧率。
/// 规则是经验表：显卡型号分档 + 显存 / 核心 / 内存加成，再按 DLSS 与帧生成折算。
/// </summary>
/// <summary>v1.33.8：一档分辨率下的最高 / 平均 / low 帧。</summary>
public sealed class PerfRow
{
    public string Name { get; }
    public int High { get; }
    public int Avg { get; }
    public int Low { get; }
    public PerfRow(string name, int avg)
    {
        Name = name;
        Avg = Math.Max(5, avg);
        High = (int)Math.Round(Avg * 1.30);
        Low = (int)Math.Round(Avg * 0.70);
    }
    public override string ToString() => LeiMeng.Core.I18n.F("最高 {0} / 平均 {1} / low {2}", High, Avg, Low);
}

public sealed class PerfVerdict
{
    public bool Ok { get; set; }
    public string Grade { get; set; } = LeiMeng.Core.I18n.T("未评估");      // 达标 / 勉强达标 / 不达标
    public int Score { get; set; }
    public string Quality { get; set; } = "—";
    public string Short { get; set; } = "—";
    public string Fps { get; set; } = "—";
    public string Reason { get; set; } = "";
    /// <summary>v1.33.8：1080p / 2K / 4K 三档帧数（最高 / 平均 / low）。</summary>
    public List<PerfRow> Rows { get; } = new();
    public Color Color => Ok ? (Score >= 70 ? Theme.Ok : Theme.Accent3) : Theme.Err;

    /// <summary>v1.33.8：只要「达标 / 勉强达标 / 不达标」这半句，画质细节不再挤在首页那条窄条里。</summary>
    public string Status
    {
        get
        {
            int i = Grade.IndexOf(" · ", StringComparison.Ordinal);
            return i > 0 ? Grade[..i] : Grade;
        }
    }

    private static readonly (string key, int score)[] GpuTable =
    {
        ("5090", 100), ("5080", 93), ("5070 Ti", 86), ("5070", 79), ("5060 Ti", 70), ("5060", 64),
        ("4090", 96), ("4080", 88), ("4070 Ti", 81), ("4070", 73), ("4060 Ti", 65), ("4060", 57),
        ("3090", 78), ("3080", 72), ("3070 Ti", 66), ("3070", 62), ("3060 Ti", 55), ("3060", 47),
        ("2080", 58), ("2070", 50), ("1660", 34), ("1650", 27), ("1060", 24),
        ("7900 XTX", 82), ("7900 XT", 78), ("7800 XT", 70), ("7700 XT", 63), ("7600", 50),
        ("6900 XT", 70), ("6800 XT", 65), ("6700 XT", 54), ("6600", 42),
        ("Arc A770", 46), ("Arc A750", 42), ("Arc B580", 52)
    };

    /// <summary>v1.33.8：各层同机实测的相对帧数与 larp 的比值，取已装层里最高的那层参与打分。</summary>
    private static readonly (string mode, double k)[] LayerBoost =
    {
        ("vodka", 1.08), ("foxhound", 1.04), ("darner", 1.02), ("larp", 1.00), ("revictory", 0.90)
    };

    public enum ItemState { Ok, Warn, Bad }

    /// <summary>单项是否达标：gpu / cpu / ram / disk / monitor。</summary>
    public static ItemState StateOf(HardwareInfo h, string item)
    {
        if (!h.Collected) return ItemState.Warn;
        switch (item)
        {
            case "gpu":
            {
                double vram = ParseNumber(h.GpuVram);
                int g = GpuScoreOf(h, "");
                if (vram > 0 && vram < 6) return ItemState.Warn;
                return g >= 45 ? ItemState.Ok : g >= 28 ? ItemState.Warn : ItemState.Bad;
            }
            case "cpu":
            {
                int c = CpuScoreOf(h);
                return c >= 70 ? ItemState.Ok : c >= 50 ? ItemState.Warn : ItemState.Bad;
            }
            case "ram":
            {
                int r = RamScoreOf(h);
                return r >= 74 ? ItemState.Ok : r >= 50 ? ItemState.Warn : ItemState.Bad;
            }
            case "disk":
            {
                double ds = ParseNumber(h.DiskSize);
                if (h.DiskSize.ToUpperInvariant().Contains("TB")) ds *= 1024;
                return ds >= 200 ? ItemState.Ok : ds >= 64 ? ItemState.Warn : ItemState.Bad;
            }
            case "monitor":
            {
                var m = Regex.Match(h.MonitorRes ?? "", @"(\d{3,5})");
                int w = m.Success && int.TryParse(m.Groups[1].Value, out var ww) ? ww : 0;
                return w >= 1920 ? ItemState.Ok : w >= 1280 ? ItemState.Warn : ItemState.Bad;
            }
        }
        return ItemState.Warn;
    }

    public static int GpuScoreOf(HardwareInfo h, string gpuFallback)
    {
        string gpu = (h.GpuName.Length > 0 ? h.GpuName : gpuFallback).ToUpperInvariant();
        int gpuScore = 30;
        foreach (var (key, sc) in GpuTable)
        {
            if (gpu.Contains(key.ToUpperInvariant())) { gpuScore = sc; break; }
        }
        if (gpu.Contains("LAPTOP") || gpu.Contains("NOTEBOOK") || gpu.Contains("MOBILE")) gpuScore -= 6;
        if (gpu.Contains("INTEL") && !gpu.Contains("ARC")) gpuScore = Math.Min(gpuScore, 18); // 核显
        double vram = ParseNumber(h.GpuVram);
        gpuScore += vram >= 16 ? 6 : vram >= 12 ? 3 : vram >= 8 ? 0 : vram > 0 ? -8 : 0;
        return Math.Clamp(gpuScore, 5, 100);
    }

    public static int CpuScoreOf(HardwareInfo h)
    {
        int cores = (int)ParseNumber(h.CpuCores);
        int threads = (int)ParseNumber(h.CpuThreads);
        int cpuScore = cores >= 20 ? 96 : cores >= 16 ? 90 : cores >= 12 ? 84 : cores >= 10 ? 78
                     : cores >= 8 ? 70 : cores >= 6 ? 58 : cores >= 4 ? 44 : 30;
        if (threads >= 24) cpuScore = Math.Min(100, cpuScore + 4);
        return cpuScore;
    }

    public static int RamScoreOf(HardwareInfo h)
    {
        double ram = ParseNumber(h.RamSize);
        return ram >= 64 ? 95 : ram >= 32 ? 88 : ram >= 24 ? 82 : ram >= 16 ? 74 : ram >= 12 ? 62 : ram >= 8 ? 50 : 30;
    }

    public static PerfVerdict Evaluate(HardwareInfo h, string gpuFallback, IEnumerable<string>? installedModes = null)
    {
        if (!h.Collected)
        {
            return new PerfVerdict
            {
                Ok = true,
                Score = 0,
                Grade = LeiMeng.Core.I18n.T("检测中"),
                Quality = LeiMeng.Core.I18n.T("正在读取本机硬件…"),
                Short = LeiMeng.Core.I18n.T("硬件采集完成后给出画质与帧率建议"),
                Fps = LeiMeng.Core.I18n.T("请稍等")
            };
        }

        string gpu = (h.GpuName.Length > 0 ? h.GpuName : gpuFallback).ToUpperInvariant();
        int gpuScore = GpuScoreOf(h, gpuFallback);
        double vram = ParseNumber(h.GpuVram);
        int cpuScore = CpuScoreOf(h);
        double ram = ParseNumber(h.RamSize);
        int ramScore = RamScoreOf(h);

        int score = (int)Math.Round(gpuScore * 0.62 + cpuScore * 0.23 + ramScore * 0.15);

        // v1.33.8：五层综合 —— 取已装的几层里实测最好的那层系数（都装了就按最高的算）
        double mult = 1.0;
        foreach (var m in installedModes ?? Array.Empty<string>())
            foreach (var (mode, k) in LayerBoost)
                if (mode == m && k > mult) mult = k;
        score = Math.Clamp((int)Math.Round(score * mult), 5, 100);

        var v = new PerfVerdict { Score = score };
        v.Ok = score >= 45 && vram >= 6 && ram >= 8;

        if (score >= 82)
        {
            v.Grade = LeiMeng.Core.I18n.T("达标 · 高画质");
            v.Quality = "高 · 1440p + DLSS 质量 + 2×";
            v.Short = "高 · 1440p + 质量";
            v.Fps = LeiMeng.Core.I18n.T("1080p 高画质");
        }
        else if (score >= 62)
        {
            v.Grade = LeiMeng.Core.I18n.T("达标");
            v.Quality = "中高 · 1080p→1440p + DLSS 均衡";
            v.Short = LeiMeng.Core.I18n.T("中高 · 1080p→1440p");
            v.Fps = LeiMeng.Core.I18n.T("1080p 中高画质");
        }
        else if (score >= 45 && v.Ok)
        {
            v.Grade = LeiMeng.Core.I18n.T("勉强达标");
            v.Quality = "中低 · 720p→1080p + DLSS 性能";
            v.Short = LeiMeng.Core.I18n.T("中低 · 720p→1080p");
            v.Fps = LeiMeng.Core.I18n.T("1080p 中低画质");
        }
        else
        {
            v.Grade = LeiMeng.Core.I18n.T("不达标");
            v.Quality = "最低画质 + 关光追";
            v.Short = LeiMeng.Core.I18n.T("最低画质");
            v.Fps = LeiMeng.Core.I18n.T("1080p 最低画质");
        }

        int a1080 = Math.Max(8, (int)Math.Round(score * 0.68));
        v.Rows.Add(new PerfRow("1080p", a1080));
        v.Rows.Add(new PerfRow("2K", (int)Math.Round(a1080 * 0.72)));
        v.Rows.Add(new PerfRow("4K", (int)Math.Round(a1080 * 0.45)));

        v.Reason = LeiMeng.Core.I18n.F("显卡 {0} · 处理器 {1} · 内存 {2}", (gpuScore), (cpuScore), (ramScore)) +
                   (vram > 0 ? LeiMeng.Core.I18n.F(" · 显存 {0:0.#} GB", (vram)) : "") +
                   (ram > 0 ? LeiMeng.Core.I18n.F(" · 内存 {0:0} GB", (ram)) : "");
        return v;
    }

    private static double ParseNumber(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return 0;
        var m = Regex.Match(text.Replace(",", ""), @"(\d+(\.\d+)?)");
        return m.Success && double.TryParse(m.Groups[1].Value, out var d) ? d : 0;
    }
}
