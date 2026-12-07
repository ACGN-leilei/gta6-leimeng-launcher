using System.Text.RegularExpressions;

namespace LeiMeng.Core;

/// <summary>
/// 按本机硬件评估能否跑动 GTA6，并给出建议画质与预估帧率。
/// 规则是经验表：显卡型号分档 + 显存 / 核心 / 内存加成，再按 DLSS 与帧生成折算。
/// </summary>
public sealed class PerfVerdict
{
    public bool Ok { get; set; }
    public string Grade { get; set; } = LeiMeng.Core.I18n.T("未评估");      // 达标 / 勉强达标 / 不达标
    public int Score { get; set; }
    public string Quality { get; set; } = "—";
    public string Short { get; set; } = "—";
    public string Fps { get; set; } = "—";
    public string Reason { get; set; } = "";
    public Color Color => Ok ? (Score >= 70 ? Theme.Ok : Theme.Accent3) : Theme.Err;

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

    public static PerfVerdict Evaluate(HardwareInfo h, string gpuFallback)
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
        var v = new PerfVerdict { Score = score };
        v.Ok = score >= 45 && vram >= 6 && ram >= 8;

        if (score >= 82)
        {
            v.Grade = LeiMeng.Core.I18n.T("达标 · 高画质");
            v.Quality = "高 · 1440p + DLSS 质量 + 2×";
            v.Short = "高 · 1440p + 质量";
            v.Fps = LeiMeng.Core.I18n.T("约 55–75 fps");
        }
        else if (score >= 62)
        {
            v.Grade = LeiMeng.Core.I18n.T("达标");
            v.Quality = "中高 · 1080p→1440p + DLSS 均衡";
            v.Short = LeiMeng.Core.I18n.T("中高 · 1080p→1440p");
            v.Fps = LeiMeng.Core.I18n.T("约 40–60 fps");
        }
        else if (score >= 45 && v.Ok)
        {
            v.Grade = LeiMeng.Core.I18n.T("勉强达标");
            v.Quality = "中低 · 720p→1080p + DLSS 性能";
            v.Short = LeiMeng.Core.I18n.T("中低 · 720p→1080p");
            v.Fps = LeiMeng.Core.I18n.T("约 30–45 fps");
        }
        else
        {
            v.Grade = LeiMeng.Core.I18n.T("不达标");
            v.Quality = "最低画质 + 关光追";
            v.Short = LeiMeng.Core.I18n.T("最低画质");
            v.Fps = LeiMeng.Core.I18n.T("20 fps 以下");
        }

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
