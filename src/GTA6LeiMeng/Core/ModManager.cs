using System.Text.Json;

namespace LeiMeng.Core;

public enum ModCategory
{
    CharactersMale,
    CharactersFemale,
    CharactersBoth,
    Vehicles
}

public static class ModCategoryInfo
{
    public static string Key(this ModCategory c) => c switch
    {
        ModCategory.CharactersMale => "characters_male",
        ModCategory.CharactersFemale => "characters_female",
        ModCategory.CharactersBoth => "characters_both",
        ModCategory.Vehicles => "vehicles",
        _ => "vehicles"
    };

    public static string Title(this ModCategory c) => c switch
    {
        ModCategory.CharactersMale => LeiMeng.Core.I18n.T("男主角"),
        ModCategory.CharactersFemale => LeiMeng.Core.I18n.T("女主角"),
        ModCategory.CharactersBoth => LeiMeng.Core.I18n.T("双主角"),
        ModCategory.Vehicles => LeiMeng.Core.I18n.T("车辆载具"),
        _ => LeiMeng.Core.I18n.T("模组")
    };

    public static string ShortTitle(this ModCategory c) => c switch
    {
        ModCategory.CharactersMale => LeiMeng.Core.I18n.T("男主"),
        ModCategory.CharactersFemale => LeiMeng.Core.I18n.T("女主"),
        ModCategory.CharactersBoth => LeiMeng.Core.I18n.T("双主"),
        ModCategory.Vehicles => LeiMeng.Core.I18n.T("载具"),
        _ => LeiMeng.Core.I18n.T("模组")
    };

    public static ModCategory FromKey(string key) => key switch
    {
        "characters_male" => ModCategory.CharactersMale,
        "characters_female" => ModCategory.CharactersFemale,
        "characters_both" => ModCategory.CharactersBoth,
        _ => ModCategory.Vehicles
    };
}

public sealed class ModEntry
{
    public string Id = "";
    public string Name = "";
    public string Author = "";
    public string Version = "";
    public string Description = "";
    public string Dir = "";
    public ModCategory Category;
    public int FileCount;
    public long TotalBytes;
    public string? PreviewImage;
    public List<string> Targets = new();
    public DateTime InstalledAt;
    public bool Enabled;
    public int Plugins;      // v1.7.8：包内 .dll / .asi 数量
    public int RpfCount;     // v1.7.8：包内 .rpf / .rpf2 数量
    public bool HasMmd;      // v1.7.8：包内 .pmx / .pmd（MMD 模型，游戏读不到）

    public string CategoryKey => Category.Key();
    public string SizeText => TotalBytes > 1024L * 1024 * 1024
        ? $"{TotalBytes / 1024.0 / 1024 / 1024:F1} GB"
        : TotalBytes > 1024 * 1024 ? $"{TotalBytes / 1024.0 / 1024:F1} MB" : $"{TotalBytes / 1024.0:F0} KB";
}

public sealed class ModStateItem
{
    public string Category { get; set; } = "";
    public string Mod { get; set; } = "";
    public List<ModStateFile> Files { get; set; } = new();
    public string AppliedAt { get; set; } = "";
}

public sealed class ModStateFile
{
    public string Rel { get; set; } = "";
    public bool Existed { get; set; }
}

public sealed class ModState
{
    public List<ModStateItem> Installed { get; set; } = new();
}

public sealed class ModApplyResult
{
    public bool Ok;
    public string Message = "";
    public int Files;
    public int BackedUp;
    public int Replaced;            // v1.7.7：覆盖掉游戏里已有文件的数量
    public string Verdict = "";     // v1.7.7：生效判定（这份模组能不能被游戏读到）
}

/// <summary>
/// 文件级 MOD 管理器：把 MOD 包里的文件按相对路径覆盖进游戏目录，原文件备份后可一键还原。
/// </summary>
public sealed class ModManager
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private static readonly string[] ReservedNames = { "mod.json", "readme.txt", "readme.md", "preview.png", "preview.jpg", LeiMeng.Core.I18n.T("说明.txt") };

    public IReadOnlyList<ModEntry> Scan()
    {
        AppPaths.EnsureDirs();
        var state = LoadState();
        var list = new List<ModEntry>();
        foreach (ModCategory cat in Enum.GetValues(typeof(ModCategory)))
        {
            var dir = Path.Combine(AppPaths.ModsDir, cat.Key());
            if (!Directory.Exists(dir)) continue;
            foreach (var modDir in Directory.GetDirectories(dir))
            {
                var e = Read(modDir, cat);
                if (e == null) continue;
                e.Enabled = state.Installed.Any(i =>
                    i.Category.Equals(cat.Key(), StringComparison.OrdinalIgnoreCase) &&
                    i.Mod.Equals(e.Id, StringComparison.OrdinalIgnoreCase));
                list.Add(e);
            }
        }
        return list.OrderBy(m => m.Category).ThenBy(m => m.Name).ToList();
    }

    private ModEntry? Read(string modDir, ModCategory cat)
    {
        try
        {
            var e = new ModEntry
            {
                Id = Path.GetFileName(modDir),
                Name = Path.GetFileName(modDir),
                Dir = modDir,
                Category = cat,
                InstalledAt = Directory.GetCreationTime(modDir)
            };

            var meta = Path.Combine(modDir, "mod.json");
            if (File.Exists(meta))
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(meta));
                var r = doc.RootElement;
                if (r.TryGetProperty("name", out var n)) e.Name = n.GetString() ?? e.Name;
                if (r.TryGetProperty("author", out var a)) e.Author = a.GetString() ?? "";
                if (r.TryGetProperty("version", out var v)) e.Version = v.GetString() ?? "";
                if (r.TryGetProperty("description", out var d)) e.Description = d.GetString() ?? "";
                if (r.TryGetProperty("targets", out var t) && t.ValueKind == JsonValueKind.Array)
                    foreach (var item in t.EnumerateArray())
                        if (item.GetString() is { Length: > 0 } s) e.Targets.Add(s.Replace('/', '\\'));
            }

            var preview = new[] { "preview.png", "preview.jpg" }
                .Select(f => Path.Combine(modDir, f)).FirstOrDefault(File.Exists);
            e.PreviewImage = preview;

            foreach (var f in EnumerateModFiles(e.Dir))
            {
                e.FileCount++;
                try { e.TotalBytes += new FileInfo(f).Length; } catch { }
                var ext = Path.GetExtension(f).ToLowerInvariant();
                if (ext is ".dll" or ".asi") e.Plugins++;
                else if (ext is ".rpf" or ".rpf2") e.RpfCount++;
                else if (ext is ".pmx" or ".pmd") e.HasMmd = true;
            }
            return e;
        }
        catch (Exception ex)
        {
            Logger.Warn($"读取模组失败 {modDir}: {ex.Message}");
            return null;
        }
    }

    /// <summary>MOD 内容根：优先 files/ 子目录，否则 MOD 根目录（排除元数据）。</summary>
    public static string ContentRoot(ModEntry e)
    {
        var filesDir = Path.Combine(e.Dir, "files");
        return Directory.Exists(filesDir) ? filesDir : e.Dir;
    }

    public static IEnumerable<string> EnumerateModFiles(string root)
    {
        if (!Directory.Exists(root)) yield break;
        foreach (var f in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
        {
            var name = Path.GetFileName(f).ToLowerInvariant();
            if (ReservedNames.Contains(name)) continue;
            yield return f;
        }
    }

    public ModState LoadState()
    {
        try
        {
            if (File.Exists(AppPaths.StateFile))
                return JsonSerializer.Deserialize<ModState>(File.ReadAllText(AppPaths.StateFile)) ?? new ModState();
        }
        catch { }
        return new ModState();
    }

    private void SaveState(ModState s)
    {
        AppPaths.EnsureDirs();
        File.WriteAllText(AppPaths.StateFile, JsonSerializer.Serialize(s, JsonOpts));
    }

    public ModApplyResult Apply(ModEntry mod, string gameDir, Action<string>? log = null)
    {
        var result = new ModApplyResult();
        if (!GameLocator.LooksLikeGame(gameDir))
        {
            result.Message = LeiMeng.Core.I18n.T("游戏目录未识别，先在「启动」页设置");
            return result;
        }

        var state = LoadState();
        var previous = state.Installed.FirstOrDefault(i => i.Category == mod.CategoryKey);
        if (previous != null)
        {
            log?.Invoke(LeiMeng.Core.I18n.F("先还原同分类已启用项：{0}", (previous.Mod)));
            RevertInternal(previous, state, gameDir, log);
        }

        var root = ContentRoot(mod);
        var files = EnumerateModFiles(root).ToList();
        if (files.Count == 0 && mod.Targets.Count > 0)
        {
            files = Directory.EnumerateFiles(mod.Dir, "*", SearchOption.AllDirectories)
                .Where(f => !ReservedNames.Contains(Path.GetFileName(f).ToLowerInvariant())).ToList();
        }
        if (files.Count == 0)
        {
            result.Message = LeiMeng.Core.I18n.T("模组包里没有可部署的文件");
            return result;
        }

        var entry = new ModStateItem
        {
            Category = mod.CategoryKey,
            Mod = mod.Id,
            AppliedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
        };

        foreach (var file in files)
        {
            var rel = Path.GetRelativePath(root, file);
            if (mod.Targets.Count == 1 && files.Count == 1 && Path.HasExtension(mod.Targets[0]))
                rel = mod.Targets[0];
            if (rel.StartsWith("..")) continue;

            var dest = Path.Combine(gameDir, rel);
            var existed = File.Exists(dest);

            if (existed)
            {
                var backup = Path.Combine(AppPaths.BackupDir, mod.CategoryKey, mod.Id, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(backup)!);
                File.Copy(dest, backup, true);
                result.BackedUp++;
                result.Replaced++;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            File.Copy(file, dest, true);
            entry.Files.Add(new ModStateFile { Rel = rel, Existed = existed });
            result.Files++;
        }

        state.Installed.Add(entry);
        SaveState(state);
        // v1.7.7：部署完给出「能不能被游戏读到」的判定，避免用户以为已经改好了
        result.Verdict = Judge(files, result.Files, result.Replaced);
        log?.Invoke(LeiMeng.Core.I18n.F("已部署 {0} 个文件，备份 {1} 个", (result.Files), (result.BackedUp)));
        log?.Invoke(result.Verdict);
        result.Ok = true;
        result.Message = LeiMeng.Core.I18n.F("已启用「{0}」", (mod.Name));
        return result;
    }

    /// v1.7.7：判断这份模组能不能被游戏读到。
    /// GTA6 的资源都在 *.rpf 归档里，落在游戏根目录的松散文件不进资源索引；
    /// 只有 .rpf / .rpf2 覆盖，或 .dll / .asi 这类由加载器读取的文件才可能生效。
    private static string Judge(List<string> files, int total, int replaced)
    {
        int added = Math.Max(0, total - replaced);
        var exts = files.Select(f => Path.GetExtension(f).ToLowerInvariant())
            .Where(x => x.Length > 1)
            .GroupBy(x => x).OrderByDescending(g => g.Count()).Take(4)
            .Select(g => g.Key + "×" + g.Count()).ToList();
        var extText = exts.Count > 0 ? string.Join("、", exts) : LeiMeng.Core.I18n.T("无扩展名");
        if (files.Any(f => f.EndsWith(".rpf", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".rpf2", StringComparison.OrdinalIgnoreCase)))
            return LeiMeng.Core.I18n.F("判定：替换了游戏归档（{0}）· 进游戏会生效", (extText));
        if (files.Any(f => f.EndsWith(".pmx", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".pmd", StringComparison.OrdinalIgnoreCase)))
            return LeiMeng.Core.I18n.F("判定：MMD 模型包（{0}）· 游戏不认 .pmx，用「RPF 工具」把贴图换进 textures.rpf", (extText));
        if (files.Any(f => f.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".asi", StringComparison.OrdinalIgnoreCase)))
            return LeiMeng.Core.I18n.F("判定：含 {0} 插件 · 把文件放进兼容层 mods 目录，加载器才读", (extText));
        if (replaced == 0)
            return LeiMeng.Core.I18n.F("判定：{0} 个松散文件，游戏里原本没有（{1}）· 只读 *.rpf，进游戏不会有变化", (added), (extText));
        return LeiMeng.Core.I18n.F("判定：替换 {0} 个、新增 {1} 个（{2}）· 松散覆盖不一定生效", (replaced), (added), (extText));
    }

    /// v1.7.8：兼容层真正会扫描的插件目录（Darner / Foxhound 的 mods）。
    public static string[] PluginTargets()
    {
        var list = new List<string>();
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        foreach (var name in new[] { "darner", "victory", "foxhound" })
        {
            var dir = Path.Combine(local, name, "mods");
            if (Directory.Exists(dir)) list.Add(dir);
        }
        try
        {
            var fh = AppConfig.Load().FoxhoundDir;
            if (!string.IsNullOrWhiteSpace(fh) && Directory.Exists(fh)) list.Add(Path.Combine(fh, "mods"));
        }
        catch { }
        return list.ToArray();
    }

    /// v1.7.8：把包里的 .dll / .asi 复制到插件目录（游戏内菜单、ASI 加载器都只从这些目录读）。
    public (bool ok, string message) InstallPlugins(ModEntry mod)
    {
        var files = EnumerateModFiles(ContentRoot(mod))
            .Where(f => f.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".asi", StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (files.Count == 0) return (false, LeiMeng.Core.I18n.T("这个模组里没有 .dll / .asi 插件"));
        var targets = PluginTargets();
        if (targets.Length == 0)
            return (false, "没找到插件目录（%LOCALAPPDATA%\\darner\\mods 等），先启动一次兼容层再试");
        int n = 0;
        var done = new List<string>();
        foreach (var target in targets)
        {
            try
            {
                Directory.CreateDirectory(target);
                foreach (var f in files) { File.Copy(f, Path.Combine(target, Path.GetFileName(f)), true); n++; }
                done.Add(target);
            }
            catch (Exception ex) { Logger.Warn($"装插件到 {target} 失败：{ex.Message}"); }
        }
        if (n == 0) return (false, LeiMeng.Core.I18n.T("插件复制失败，详见日志"));
        return (true, LeiMeng.Core.I18n.F("已把 {0} 个插件复制到 {1} 个插件目录：{2}", (files.Count), (done.Count), (string.Join("、", done))));
    }

    public ModApplyResult Revert(ModCategory category, string gameDir, Action<string>? log = null)
    {
        var state = LoadState();
        var entry = state.Installed.FirstOrDefault(i => i.Category == category.Key());
        if (entry == null) return new ModApplyResult { Message = LeiMeng.Core.I18n.T("该分类当前没有已启用的模组") };
        var n = RevertInternal(entry, state, gameDir, log);
        SaveState(state);
        return new ModApplyResult { Ok = true, Files = n, Message = LeiMeng.Core.I18n.F("已还原 {0} 个文件", (n)) };
    }

    public int RevertAll(string gameDir, Action<string>? log = null)
    {
        var state = LoadState();
        int total = 0;
        foreach (var entry in state.Installed.ToList())
            total += RevertInternal(entry, state, gameDir, log);
        SaveState(state);
        return total;
    }

    private int RevertInternal(ModStateItem entry, ModState state, string gameDir, Action<string>? log)
    {
        int n = 0;
        foreach (var f in entry.Files.AsEnumerable().Reverse())
        {
            try
            {
                var dest = Path.Combine(gameDir, f.Rel);
                if (f.Existed)
                {
                    var backup = Path.Combine(AppPaths.BackupDir, entry.Category, entry.Mod, f.Rel);
                    if (File.Exists(backup))
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                        File.Copy(backup, dest, true);
                        n++;
                    }
                }
                else
                {
                    if (File.Exists(dest)) { File.Delete(dest); n++; }
                    PruneEmptyDirs(Path.GetDirectoryName(dest), gameDir);
                }
            }
            catch (Exception ex)
            {
                log?.Invoke(LeiMeng.Core.I18n.F("还原失败 {0}: {1}", (f.Rel), (ex.Message)));
            }
        }
        state.Installed.Remove(entry);
        log?.Invoke(LeiMeng.Core.I18n.F("已还原「{0}」", (entry.Mod)));
        return n;
    }

    private static void PruneEmptyDirs(string? dir, string root)
    {
        try
        {
            while (dir != null && dir.Length > root.Length && Directory.Exists(dir) &&
                   !Directory.EnumerateFileSystemEntries(dir).Any())
            {
                Directory.Delete(dir);
                dir = Path.GetDirectoryName(dir);
            }
        }
        catch { }
    }

    /// <summary>把 zip 或文件夹导入到对应分类目录。</summary>
    public (bool ok, string message, string modId) Import(string source, ModCategory cat)
    {
        try
        {
            AppPaths.EnsureDirs();
            var destRoot = Path.Combine(AppPaths.ModsDir, cat.Key());
            Directory.CreateDirectory(destRoot);

            if (Directory.Exists(source))
            {
                var name = Path.GetFileName(source.TrimEnd('\\'));
                var dest = UniqueDir(destRoot, name);
                CopyDir(source, dest);
                EnsureMeta(dest, name, cat);
                return (true, LeiMeng.Core.I18n.T("已导入文件夹模组"), Path.GetFileName(dest));
            }

            if (File.Exists(source) && source.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                var name = Path.GetFileNameWithoutExtension(source);
                var dest = UniqueDir(destRoot, name);
                Directory.CreateDirectory(dest);
                System.IO.Compression.ZipFile.ExtractToDirectory(source, dest, true);
                FlattenSingleRoot(dest);
                EnsureMeta(dest, name, cat);
                return (true, LeiMeng.Core.I18n.T("已导入 zip 模组"), Path.GetFileName(dest));
            }

            return (false, LeiMeng.Core.I18n.T("请选择模组文件夹或 .zip 包"), "");
        }
        catch (Exception ex)
        {
            return (false, LeiMeng.Core.I18n.T("导入失败：") + ex.Message, "");
        }
    }

    private static void FlattenSingleRoot(string dir)
    {
        var dirs = Directory.GetDirectories(dir);
        var files = Directory.GetFiles(dir);
        if (dirs.Length == 1 && files.Length == 0)
        {
            var inner = dirs[0];
            foreach (var f in Directory.GetFiles(inner, "*", SearchOption.AllDirectories))
            {
                var rel = Path.GetRelativePath(inner, f);
                var target = Path.Combine(dir, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Move(f, target, true);
            }
            try { Directory.Delete(inner, true); } catch { }
        }
    }

    private static string UniqueDir(string root, string name)
    {
        var safe = string.Join("_", name.Split(Path.GetInvalidFileNameChars()));
        var dest = Path.Combine(root, safe);
        int i = 2;
        while (Directory.Exists(dest)) dest = Path.Combine(root, $"{safe}_{i++}");
        return dest;
    }

    private static void CopyDir(string src, string dst)
    {
        Directory.CreateDirectory(dst);
        foreach (var f in Directory.GetFiles(src, "*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(src, f);
            var target = Path.Combine(dst, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(f, target, true);
        }
    }

    private static void EnsureMeta(string dir, string name, ModCategory cat)
    {
        var meta = Path.Combine(dir, "mod.json");
        if (File.Exists(meta)) return;
        var obj = new
        {
            name,
            author = LeiMeng.Core.I18n.T("未知"),
            version = "1.0",
            category = cat.Key(),
            description = LeiMeng.Core.I18n.T("导入的模组，可在 mod.json 里补充说明与 targets 映射。"),
            targets = Array.Empty<string>()
        };
        File.WriteAllText(meta, JsonSerializer.Serialize(obj, JsonOpts));
    }

    public static void EnsureSampleLayout()
    {
        AppPaths.EnsureDirs();
        var readme = Path.Combine(AppPaths.ModsDir, LeiMeng.Core.I18n.T("使用说明.txt"));
        if (File.Exists(readme)) return;
        File.WriteAllText(readme, """
GTA6 蕾萌启动器 · 模组目录说明
================================

目录结构：
  MODS\characters_male\<模组名>\     男主角模组
  MODS\characters_female\<模组名>\   女主角模组
  MODS\vehicles\<模组名>\            车辆载具

每个模组文件夹里：
  mod.json      元数据（name / author / version / description / targets）
  files\...     要覆盖进游戏目录的文件，按游戏内相对路径摆放

说明：
  1. 启用时启动器会备份被覆盖的原文件到 MODS\_backup\<分类>\<模组名>\；
  2. 同一分类只保留一个生效模组，启用新的会先还原旧的（一键替换）；
  3. 点「还原」即可把该分类恢复成原始文件；
  4. 游戏资源若打包在 .rpf 里，松散文件能否生效取决于该层是否支持覆盖加载；
     不支持时请用支持 rpf 重打包的模组工具产出松散文件后再导入。

示例 mod.json：
{
  "name": LeiMeng.Core.I18n.T("示例 · 男主外观"),
  "author": LeiMeng.Core.I18n.T("你"),
  "version": "1.0",
  "category": "characters_male",
  "description": LeiMeng.Core.I18n.T("把 files 里的文件覆盖到游戏目录同名路径。"),
  "targets": []
}
""");
    }
}
