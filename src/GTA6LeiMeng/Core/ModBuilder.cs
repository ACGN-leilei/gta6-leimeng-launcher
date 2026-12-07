namespace LeiMeng.Core;

/// <summary>
/// MOD 制作工具：生成标准 MOD 包（files/ + mod.json），
/// 既可以从空模板做，也可以把现有文件或游戏内松散文件打包成可一键替换的 MOD。
/// </summary>
public static class ModBuilder
{
    /// <summary>单个文件超过这个大小就跳过，避免把几十 GB 的 rpf 复制进来。</summary>
    public const long MaxFileBytes = 512L * 1024 * 1024;

    public static (bool ok, string message, string dir, int files) CreateTemplate(ModCategory cat, string name)
    {
        var (dir, err) = PrepareDir(cat, name);
        if (dir.Length == 0) return (false, err, "", 0);
        try
        {
            Directory.CreateDirectory(Path.Combine(dir, "files"));
            var readme = Path.Combine(dir, "files", LeiMeng.Core.I18n.T("把替换文件按游戏内相对路径放到这里.txt"));
            File.WriteAllText(readme,
                "这个文件只是占位说明，应用 MOD 时会被覆盖到游戏目录对应位置。\r\n" +
                "真正的替换文件请按游戏内相对路径放进 files 目录，例如：\r\n" +
                "  files\\data\\characters\\xxx.ytd\r\n" +
                "建好后回到启动器按「刷新」，再点「应用」即可。\r\n");
            WriteMeta(dir, name, cat, Array.Empty<string>(), LeiMeng.Core.I18n.T("由蕾萌启动器 MOD 制作工具生成的空模板"));
            Logger.Ok(LeiMeng.Core.I18n.T("已生成 MOD 模板：") + dir);
            return (true, LeiMeng.Core.I18n.T("已生成空模板，把替换文件放进 files 后按刷新"), dir, 0);
        }
        catch (Exception ex)
        {
            return (false, LeiMeng.Core.I18n.T("生成模板失败：") + ex.Message, "", 0);
        }
    }

    /// <summary>把文件夹内容打包成 MOD；relativeRoot 为空则直接放到 files 根。</summary>
    public static (bool ok, string message, string dir, int files) FromFolder(ModCategory cat, string name, string sourceDir, string? relativeRoot = null)
    {
        if (!Directory.Exists(sourceDir)) return (false, LeiMeng.Core.I18n.T("源文件夹不存在"), "", 0);
        var (dir, err) = PrepareDir(cat, name);
        if (dir.Length == 0) return (false, err, "", 0);

        var filesRoot = Path.Combine(dir, "files");
        var targets = new List<string>();
        int copied = 0, skipped = 0;
        try
        {
            foreach (var f in Directory.EnumerateFiles(sourceDir, "*", SearchOption.AllDirectories))
            {
                try
                {
                    var len = new FileInfo(f).Length;
                    if (len > MaxFileBytes) { skipped++; continue; }
                    var rel = Path.GetRelativePath(sourceDir, f);
                    var relFull = string.IsNullOrWhiteSpace(relativeRoot) ? rel : Path.Combine(relativeRoot, rel);
                    var dest = Path.Combine(filesRoot, relFull);
                    Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                    File.Copy(f, dest, true);
                    targets.Add(relFull.Replace('/', '\\'));
                    copied++;
                }
                catch (Exception ex) { Logger.Warn($"跳过 {Path.GetFileName(f)}：{ex.Message}"); skipped++; }
            }

            WriteMeta(dir, name, cat, targets, LeiMeng.Core.I18n.F("从文件夹打包：{0}", (Path.GetFileName(sourceDir.TrimEnd('\\')))));
            var msg = LeiMeng.Core.I18n.F("已打包 {0} 个文件", (copied)) + (skipped > 0 ? LeiMeng.Core.I18n.F("，跳过 {0} 个（超大或占用中）", (skipped)) : "");
            Logger.Ok(LeiMeng.Core.I18n.T("MOD 制作：") + msg);
            return (true, msg, dir, copied);
        }
        catch (Exception ex)
        {
            return (false, LeiMeng.Core.I18n.T("打包失败：") + ex.Message, dir, copied);
        }
    }

    /// <summary>从游戏目录里的现有文件建立基线 MOD（用于先备份原文件、再改出自己的版本）。</summary>
    public static (bool ok, string message, string dir, int files) FromGameFiles(ModCategory cat, string name, string gameDir, IEnumerable<string> relFiles)
    {
        var (dir, err) = PrepareDir(cat, name);
        if (dir.Length == 0) return (false, err, "", 0);
        var filesRoot = Path.Combine(dir, "files");
        var targets = new List<string>();
        int copied = 0, skipped = 0;
        try
        {
            foreach (var rel in relFiles)
            {
                var src = Path.Combine(gameDir, rel);
                if (!File.Exists(src)) { skipped++; continue; }
                if (new FileInfo(src).Length > MaxFileBytes) { skipped++; continue; }
                var dest = Path.Combine(filesRoot, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                File.Copy(src, dest, true);
                targets.Add(rel);
                copied++;
            }
            WriteMeta(dir, name, cat, targets, LeiMeng.Core.I18n.F("从游戏文件提取的基线：{0}", (Path.GetFileName(gameDir.TrimEnd('\\')))));
            return (true, LeiMeng.Core.I18n.F("已从游戏提取 {0} 个文件", (copied)) + (skipped > 0 ? LeiMeng.Core.I18n.F("，跳过 {0} 个", (skipped)) : ""), dir, copied);
        }
        catch (Exception ex)
        {
            return (false, LeiMeng.Core.I18n.T("提取失败：") + ex.Message, dir, copied);
        }
    }

    /// <summary>列出游戏目录里可作为素材的松散文件（顶层与两个层级内）。</summary>
    public static List<(string Rel, long Bytes)> Candidates(string gameDir, int max = 400)
    {
        var list = new List<(string, long)>();
        if (!Directory.Exists(gameDir)) return list;
        try
        {
            foreach (var f in Directory.EnumerateFiles(gameDir, "*", SearchOption.AllDirectories))
            {
                var rel = Path.GetRelativePath(gameDir, f);
                if (rel.Count(c => c == '\\') > 1) continue;
                long len = 0;
                try { len = new FileInfo(f).Length; } catch { continue; }
                if (len > MaxFileBytes) continue;
                list.Add((rel, len));
                if (list.Count >= max) break;
            }
        }
        catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("枚举游戏文件失败：") + ex.Message); }
        return list;
    }

    private static (string dir, string err) PrepareDir(ModCategory cat, string name)
    {
        var clean = Sanitize(name);
        if (clean.Length == 0) return ("", LeiMeng.Core.I18n.T("MOD 名称不能为空"));
        var root = Path.Combine(AppPaths.ModsDir, cat.Key());
        Directory.CreateDirectory(root);
        var dir = UniqueDir(root, clean);
        Directory.CreateDirectory(dir);
        return (dir, "");
    }

    private static string Sanitize(string name)
    {
        var bad = Path.GetInvalidFileNameChars();
        var s = new string((name ?? "").Trim().Where(c => !bad.Contains(c)).ToArray());
        return s.Length > 60 ? s[..60] : s;
    }

    public static string UniqueDir(string root, string name)
    {
        var dir = Path.Combine(root, name);
        if (!Directory.Exists(dir)) return dir;
        for (int i = 2; i < 200; i++)
        {
            var alt = Path.Combine(root, $"{name} ({i})");
            if (!Directory.Exists(alt)) return alt;
        }
        return Path.Combine(root, name + " " + DateTime.Now.ToString("HHmmss"));
    }

    private static void WriteMeta(string dir, string name, ModCategory cat, IEnumerable<string> targets, string desc)
    {
        var meta = new
        {
            name,
            author = LeiMeng.Core.I18n.T("蕾萌启动器"),
            version = "1.0",
            description = desc,
            category = cat.Key(),
            targets = targets.ToArray()
        };
        var json = System.Text.Json.JsonSerializer.Serialize(meta, new System.Text.Json.JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        });
        File.WriteAllText(Path.Combine(dir, "mod.json"), json);
    }
}
