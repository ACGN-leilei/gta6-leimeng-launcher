using System.Text.Json;

namespace LeiMeng.Core;

/// <summary>各开源组件的「最近安装版本」记录：更新成功后写入，关于页读它显示真实版本。</summary>
public static class ComponentVersions
{
    private static string File => Path.Combine(AppPaths.StateDir, "components.json");
    private static readonly JsonSerializerOptions Opts = new() { WriteIndented = true };

    public static Dictionary<string, string> Load()
    {
        try
        {
            if (System.IO.File.Exists(File))
                return JsonSerializer.Deserialize<Dictionary<string, string>>(System.IO.File.ReadAllText(File), Opts)
                       ?? new Dictionary<string, string>();
        }
        catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("读取 components.json 失败：") + ex.Message); }
        return new Dictionary<string, string>();
    }

    public static string Get(string name) => Load().TryGetValue(name, out var v) ? v : "";

    public static void Set(string name, string version)
    {
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(version)) return;
        var map = Load();
        map[name] = version;
        try
        {
            Directory.CreateDirectory(AppPaths.StateDir);
            System.IO.File.WriteAllText(File, JsonSerializer.Serialize(map, Opts));
        }
        catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("写入 components.json 失败：") + ex.Message); }
    }

    /// <summary>v1.30.0：删掉某层的版本记录 —— 版本还原之后用，让界面回到文件里的真实版本（Set 会忽略空串，所以另开一个）。</summary>
    public static void Remove(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return;
        var map = Load();
        if (!map.Remove(name)) return;
        try
        {
            Directory.CreateDirectory(AppPaths.StateDir);
            System.IO.File.WriteAllText(File, JsonSerializer.Serialize(map, Opts));
        }
        catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("写入 components.json 失败：") + ex.Message); }
    }

    /// <summary>
    /// 统一口径的「当前版本」：更新记录 &gt; exe 文件版本 &gt; 本地构建日期。
    /// 兼容层页与关于页共用它，避免一处显示 v2026.12.01.02、另一处显示「本地 12-02」。
    /// 只读版本资源，不执行 exe（Foxhound 的 victory.exe 一跑就会进游戏）。
    /// </summary>
    public static string LocalTag(string name, string exe, bool probeCli = false)
    {
        // v1.28.14：BUILD.txt 先于 components.json。
        // 原来 components.json（更新成功后写入）优先，手动把 larp 回退到 v1.1.8 后界面仍显示 v1.1.12，
        // 让人以为回退没生效。文件里写的是真相，记录只是历史。
        var buildTag = ReadBuildTag(exe);
        if (buildTag.Length > 0) return buildTag;
        var saved = Get(name);
        if (saved.Length > 0) return saved;
        try
        {
            if (!string.IsNullOrWhiteSpace(exe) && System.IO.File.Exists(exe))
            {
                var vi = System.Diagnostics.FileVersionInfo.GetVersionInfo(exe);
                var v = (vi.ProductVersion ?? vi.FileVersion ?? "").Trim();
                if (v.Length > 0 && v != "0.0.0.0" && v != "1.0.0.0") return "v" + v.Split('+')[0];
                if (probeCli)
                {
                    var probed = ProbeCli(exe);
                    if (probed.Length > 0) return probed;
                }
                return LeiMeng.Core.I18n.T("本地 ") + System.IO.File.GetLastWriteTime(exe).ToString("MM-dd");
            }
        }
        catch { }
        return LeiMeng.Core.I18n.T("本地构建");
    }

    /// <summary>读 exe 所在目录或其上一级目录里的 BUILD.txt，取首行形如 v1.1.7 的版本号。</summary>
    private static string ReadBuildTag(string exe)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(exe)) return "";
            var binDir = System.IO.Path.GetDirectoryName(exe) ?? "";
            if (binDir.Length == 0) return "";
            var rootDir = System.IO.Path.GetDirectoryName(binDir) ?? "";
            foreach (var dir in new[] { rootDir, binDir })
            {
                if (dir.Length == 0) continue;
                var f = System.IO.Path.Combine(dir, "BUILD.txt");
                if (!System.IO.File.Exists(f)) continue;
                var head = System.IO.File.ReadLines(f).FirstOrDefault() ?? "";
                var m = System.Text.RegularExpressions.Regex.Match(head, @"v\d+(\.\d+)+");
                if (m.Success) return m.Value;
            }
        }
        catch { }
        return "";
    }

    /// <summary>跑一次 exe --version 取自报版本（带 1.5 秒超时，不留给它继续跑）。</summary>
    private static string ProbeCli(string exe)
    {
        try
        {
            var psi = new System.Diagnostics.ProcessStartInfo(exe, "--version")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                WorkingDirectory = System.IO.Path.GetDirectoryName(exe) ?? ""
            };
            using var p = System.Diagnostics.Process.Start(psi);
            if (p == null) return "";
            if (!p.WaitForExit(1500)) { try { p.Kill(true); } catch { } return ""; }
            var text = p.StandardOutput.ReadToEnd() + " " + p.StandardError.ReadToEnd();
            var m = System.Text.RegularExpressions.Regex.Match(text, @"v?(\d+\.\d+(?:\.\d+)*)");
            if (m.Success) return "v" + m.Groups[1].Value;
        }
        catch { }
        return "";
    }
}
