using System.Text.Json;

namespace LeiMeng.Core;

/// <summary>v1.30.0：版本快照里记录的一个文件。Rel = 在快照目录里的相对路径，Abs = 原来的（也是要还原到的）绝对路径。</summary>
public sealed class BackupFile
{
    public string Rel { get; set; } = "";
    public string Abs { get; set; } = "";
    public long Size { get; set; }
}

/// <summary>v1.30.0：一次「更新前备份」的清单，落在快照目录的 manifest.json 里。</summary>
public sealed class BackupManifest
{
    public string Layer { get; set; } = "";
    public string Tag { get; set; } = "";
    public string Time { get; set; } = "";
    public string InstallDir { get; set; } = "";
    public string Note { get; set; } = "";
    public int Files { get; set; }
    public long Bytes { get; set; }
    /// <summary>版本文件（exe / dll / ini / ps1 …），Rel 相对 InstallDir，存在快照的 files\ 下。</summary>
    public List<BackupFile> VersionFiles { get; set; } = new();
    /// <summary>设置文件（options.ini / settings.ini / bindings.ini …），Rel 相对快照的 settings\ 目录。</summary>
    public List<BackupFile> Settings { get; set; } = new();
}

/// <summary>
/// v1.30.0：兼容层「更新前备份 / 版本还原」。
/// 用户需求原文：「确定更新前先备份当前版本文件和设置」「读取已备份的版本文件和设置，点还原即还原」。
/// 只备份会随版本变化的东西 —— 可执行文件与配置，不碰存档（data\）、管线缓存（cache\）、日志、mods。
/// 目录：&lt;启动器目录&gt;\layer-backup\&lt;层名&gt;\&lt;tag&gt;-&lt;时间戳&gt;\
///   manifest.json      清单
///   files\...          版本文件（按安装目录里的相对路径平铺）
///   settings\...       设置文件
/// </summary>
public static class LayerBackup
{
    /// <summary>备份根目录。</summary>
    public static string Root => Path.Combine(AppPaths.BaseDir, "layer-backup");

    public static string DirOf(string layer) => Path.Combine(Root, Sanitize(layer));

    // 不备份的目录：存档、缓存、日志、mod、临时解压、源码构建产物
    private static readonly string[] SkipDirs =
    {
        "cache", "data", "logs", "log", "mods", "MODS", "updates", "layer-backup",
        ".git", "target", "node_modules", "_install", "_backup-v118", "_shader-water-off",
        "__pycache__", "screenshots", "shots"
    };

    // 只备份这些扩展名（版本文件）—— shader 的 .dxil / .views 之类不备份（它们由「清空管线缓存」重编）
    private static readonly string[] Exts =
    {
        ".exe", ".dll", ".ini", ".cfg", ".toml", ".json", ".txt", ".md", ".yml", ".yaml",
        ".ps1", ".bat", ".cmd", ".pdb", ".so", ".sh"
    };

    private const long MaxFile = 128L * 1024 * 1024;    // 单文件 128 MB
    private const long MaxTotal = 1024L * 1024 * 1024;  // 单次快照 1 GB
    private const int MaxCount = 900;

    public static bool IsSkippedDir(string name)
    {
        foreach (var d in SkipDirs) if (string.Equals(d, name, StringComparison.OrdinalIgnoreCase)) return true;
        return name.StartsWith(".", StringComparison.Ordinal);
    }

    public static bool IsVersionFile(string path)
    {
        var ext = Path.GetExtension(path);
        foreach (var e in Exts) if (string.Equals(e, ext, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    /// <summary>
    /// 备份当前版本：版本文件 + 指定的设置文件。
    /// settings 里的空项 / 不存在的路径会被跳过（比如某层还没有生成 settings.ini）。
    /// </summary>
    public static (bool ok, string dir, string message) Create(string layer, string installDir, string tag, IEnumerable<string>? settings = null)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(installDir) || !Directory.Exists(installDir))
                return (false, "", LeiMeng.Core.I18n.F("安装目录不存在：{0}", (installDir)));

            var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            var name = (string.IsNullOrWhiteSpace(tag) ? "unknown" : Sanitize(tag)) + "-" + stamp;
            var snap = Path.Combine(DirOf(layer), name);
            var filesDir = Path.Combine(snap, "files");
            var setDir = Path.Combine(snap, "settings");
            Directory.CreateDirectory(filesDir);
            Directory.CreateDirectory(setDir);

            var man = new BackupManifest
            {
                Layer = layer,
                Tag = tag ?? "",
                Time = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                InstallDir = Path.GetFullPath(installDir)
            };

            long total = 0;
            int count = 0;
            var stack = new Stack<string>();
            stack.Push(man.InstallDir);
            while (stack.Count > 0)
            {
                var dir = stack.Pop();
                IEnumerable<string> subs;
                IEnumerable<string> fs;
                try
                {
                    subs = Directory.GetDirectories(dir);
                    fs = Directory.GetFiles(dir);
                }
                catch { continue; }

                foreach (var sub in subs)
                {
                    var nm = Path.GetFileName(sub);
                    if (IsSkippedDir(nm)) continue;
                    stack.Push(sub);
                }

                foreach (var f in fs)
                {
                    if (count >= MaxCount) break;
                    var nm = Path.GetFileName(f);
                    if (nm.StartsWith(".", StringComparison.Ordinal)) continue;
                    if (!IsVersionFile(f)) continue;
                    long size;
                    try { size = new FileInfo(f).Length; } catch { continue; }
                    if (size <= 0 || size > MaxFile) continue;
                    if (total + size > MaxTotal) break;

                    var rel = Path.GetRelativePath(man.InstallDir, f);
                    var dst = Path.Combine(filesDir, rel);
                    var pd = Path.GetDirectoryName(dst);
                    if (!string.IsNullOrEmpty(pd)) Directory.CreateDirectory(pd);
                    try
                    {
                        File.Copy(f, dst, true);
                        man.VersionFiles.Add(new BackupFile { Rel = rel, Abs = f, Size = size });
                        total += size;
                        count++;
                    }
                    catch { }
                }
            }

            int ns = 0;
            foreach (var s in settings ?? Array.Empty<string>())
            {
                if (string.IsNullOrWhiteSpace(s) || !File.Exists(s)) continue;
                long size;
                try { size = new FileInfo(s).Length; } catch { continue; }
                var rel = (++ns).ToString("00") + "-" + Path.GetFileName(s);
                var dst = Path.Combine(setDir, rel);
                try
                {
                    File.Copy(s, dst, true);
                    man.Settings.Add(new BackupFile { Rel = rel, Abs = s, Size = size });
                    total += size;
                }
                catch { }
            }

            man.Files = man.VersionFiles.Count + man.Settings.Count;
            man.Bytes = total;
            man.Note = LeiMeng.Core.I18n.F("版本文件 {0} 个 · 设置文件 {1} 个", (man.VersionFiles.Count), (man.Settings.Count));
            File.WriteAllText(Path.Combine(snap, "manifest.json"),
                JsonSerializer.Serialize(man, new JsonSerializerOptions { WriteIndented = true }));

            Logger.Ok($"[{layer}] 已备份到 {snap}（{man.Note} · {GitHubService.HumanSize(total)}）");
            return (true, snap, $"{man.Note} · {GitHubService.HumanSize(total)}");
        }
        catch (Exception ex)
        {
            Logger.Error($"[{layer}] 备份失败：{ex.Message}");
            return (false, "", LeiMeng.Core.I18n.T("备份失败：") + ex.Message);
        }
    }

    /// <summary>列出某层的所有快照（按时间倒序）。</summary>
    public static List<(string dir, BackupManifest man)> List(string layer)
    {
        var list = new List<(string, BackupManifest)>();
        var root = DirOf(layer);
        if (!Directory.Exists(root)) return list;
        foreach (var d in Directory.GetDirectories(root))
        {
            var mf = Path.Combine(d, "manifest.json");
            if (!File.Exists(mf)) continue;
            try
            {
                var man = JsonSerializer.Deserialize<BackupManifest>(File.ReadAllText(mf));
                if (man != null) list.Add((d, man));
            }
            catch { }
        }
        list.Sort((a, b) => string.CompareOrdinal(b.Item2.Time, a.Item2.Time));
        return list;
    }

    /// <summary>还原一个快照：先备份当前状态（*.before-restore-时间戳），再覆盖回版本文件与设置文件。</summary>
    public static (bool ok, string message) Restore(string snapshotDir)
    {
        try
        {
            var mf = Path.Combine(snapshotDir, "manifest.json");
            if (!File.Exists(mf)) return (false, LeiMeng.Core.I18n.T("快照里没有 manifest.json"));
            var man = JsonSerializer.Deserialize<BackupManifest>(File.ReadAllText(mf));
            if (man == null) return (false, LeiMeng.Core.I18n.T("清单读不出来"));

            var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            int okV = 0, okS = 0, keep = 0;
            var filesDir = Path.Combine(snapshotDir, "files");
            var setDir = Path.Combine(snapshotDir, "settings");

            foreach (var bf in man.VersionFiles)
            {
                var src = Path.Combine(filesDir, bf.Rel);
                if (!File.Exists(src)) continue;
                var dst = string.IsNullOrWhiteSpace(bf.Abs) ? Path.Combine(man.InstallDir, bf.Rel) : bf.Abs;
                var pd = Path.GetDirectoryName(dst);
                if (!string.IsNullOrEmpty(pd)) Directory.CreateDirectory(pd);
                try
                {
                    if (File.Exists(dst)) { File.Copy(dst, dst + ".before-restore-" + stamp, true); keep++; }
                    File.Copy(src, dst, true);
                    okV++;
                }
                catch { }
            }

            foreach (var bf in man.Settings)
            {
                var src = Path.Combine(setDir, bf.Rel);
                if (!File.Exists(src) || string.IsNullOrWhiteSpace(bf.Abs)) continue;
                var dst = bf.Abs;
                var pd = Path.GetDirectoryName(dst);
                if (!string.IsNullOrEmpty(pd)) Directory.CreateDirectory(pd);
                try
                {
                    if (File.Exists(dst)) { File.Copy(dst, dst + ".before-restore-" + stamp, true); keep++; }
                    File.Copy(src, dst, true);
                    okS++;
                }
                catch { }
            }

            var msg = LeiMeng.Core.I18n.F("已还原 {0} {1}：版本文件 {2} 个 · 设置文件 {3} 个", (man.Layer), (man.Tag), (okV), (okS));
            if (keep > 0) msg += LeiMeng.Core.I18n.F("；被覆盖的 {0} 个原文件另存为 *.before-restore-{1}", (keep), (stamp));
            Logger.Ok(msg + $"（快照 {snapshotDir}）");
            return (okV + okS > 0, msg);
        }
        catch (Exception ex)
        {
            Logger.Error(LeiMeng.Core.I18n.T("还原失败：") + ex.Message);
            return (false, LeiMeng.Core.I18n.T("还原失败：") + ex.Message);
        }
    }

    /// <summary>删掉一个快照目录。</summary>
    public static (bool ok, string message) Delete(string snapshotDir)
    {
        try
        {
            var full = Path.GetFullPath(snapshotDir);
            if (!full.StartsWith(Path.GetFullPath(Root), StringComparison.OrdinalIgnoreCase))
                return (false, LeiMeng.Core.I18n.T("这个目录不在 layer-backup 下，不删"));
            Directory.Delete(full, true);
            return (true, LeiMeng.Core.I18n.T("已删除快照 ") + Path.GetFileName(full));
        }
        catch (Exception ex) { return (false, LeiMeng.Core.I18n.T("删除失败：") + ex.Message); }
    }

    private static string Sanitize(string s)
    {
        var bad = Path.GetInvalidFileNameChars();
        var chars = s.Trim().Select(c => bad.Contains(c) || c == ' ' ? '_' : c).ToArray();
        var r = new string(chars);
        return r.Length == 0 ? "unknown" : r;
    }
}
