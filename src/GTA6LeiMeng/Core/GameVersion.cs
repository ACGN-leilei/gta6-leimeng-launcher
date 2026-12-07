using System.Diagnostics;
using System.Text.RegularExpressions;

namespace LeiMeng.Core;

public sealed class GameVersionInfo
{
    public string Version = LeiMeng.Core.I18n.T("未知");
    public string Latest = GameVersion.KnownLatest;
    public string Source = "";
    public string ExePath = "";
    public string DirName = "";

    public int Compare => GameVersion.CompareVersions(Version, Latest);
    public bool UpToDate => Compare >= 0;
    public string Badge => Version == LeiMeng.Core.I18n.T("未知") ? LeiMeng.Core.I18n.T("未识别") : UpToDate ? LeiMeng.Core.I18n.T("已是最新") : LeiMeng.Core.I18n.T("有新版本");

    /// <summary>v1.13.0：启动游戏吧页显示成 Xbox.v1.0.2.1（Version 本身不带 v 前缀）。</summary>
    public string Display => Version == LeiMeng.Core.I18n.T("未知") ? LeiMeng.Core.I18n.T("未知") : "Xbox.v" + Version;
}

/// <summary>本机游戏版本识别：v1.12.0 起先取游戏本体文件夹名里的 vX.Y.Z.W，读不到才退回可执行文件版本信息。</summary>
public static class GameVersion
{
    /// <summary>当前公开的最新版本（游戏本体 1.0.2.1）。</summary>
    public const string KnownLatest = "1.0.2.1";

    private static readonly Regex VerRx = new(@"(\d+\.\d+(?:\.\d+){0,2})", RegexOptions.Compiled);

    public static GameVersionInfo Detect(string? gameDir)
    {
        var info = new GameVersionInfo();
        if (string.IsNullOrWhiteSpace(gameDir) || !Directory.Exists(gameDir)) return info;

        var dir = gameDir.TrimEnd('\\');
        info.DirName = Path.GetFileName(dir);
        info.ExePath = Path.Combine(dir, AppPaths.GameExeName);

        // 1) 目录名优先（v1.12.0：版本号直接取本体文件夹名，例如 GTA6.Xbox.v1.0.2.1-CYBERLEEK）
        var m = Regex.Match(info.DirName, @"[vV](\d+\.\d+(?:\.\d+){0,2})");
        if (m.Success)
        {
            info.Version = Normalize(m.Groups[1].Value);
            info.Source = LeiMeng.Core.I18n.T("游戏目录名");
            return info;
        }

        // 2) 可执行文件版本信息（目录名没带版本号时才用）
        var exe = info.ExePath;
        if (File.Exists(exe))
        {
            try
            {
                var vi = FileVersionInfo.GetVersionInfo(exe);
                var raw = !string.IsNullOrWhiteSpace(vi.FileVersion) ? vi.FileVersion
                        : !string.IsNullOrWhiteSpace(vi.ProductVersion) ? vi.ProductVersion : "";
                var hit = VerRx.Match(raw ?? "");
                if (hit.Success)
                {
                    info.Version = Normalize(hit.Groups[1].Value);
                    info.Source = LeiMeng.Core.I18n.T("可执行文件版本信息");
                    return info;
                }
            }
            catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("读取游戏文件版本失败：") + ex.Message); }
        }

        // 3) 目录里任意版本文件名的兜底
        var loose = Regex.Match(dir, @"(\d+\.\d+\.\d+(?:\.\d+)?)");
        if (loose.Success)
        {
            info.Version = Normalize(loose.Groups[1].Value);
            info.Source = LeiMeng.Core.I18n.T("安装路径");
        }
        return info;
    }

    private static string Normalize(string v)
    {
        var parts = v.Split('.');
        return parts.Length switch
        {
            1 => parts[0] + ".0.0",
            2 => parts[0] + "." + parts[1] + ".0",
            _ => string.Join(".", parts.Take(4))
        };
    }

    /// <summary>a &gt; b 返回正数。</summary>
    public static int CompareVersions(string a, string b)
    {
        var pa = Parts(a);
        var pb = Parts(b);
        for (int i = 0; i < Math.Max(pa.Length, pb.Length); i++)
        {
            int va = i < pa.Length ? pa[i] : 0;
            int vb = i < pb.Length ? pb[i] : 0;
            if (va != vb) return va - vb;
        }
        return 0;
    }

    private static int[] Parts(string s)
    {
        var clean = new string((s ?? "").Where(ch => char.IsDigit(ch) || ch == '.').ToArray()).Trim('.');
        if (clean.Length == 0) return Array.Empty<int>();
        return clean.Split('.').Select(p => int.TryParse(p, out var n) ? n : 0).ToArray();
    }
}
