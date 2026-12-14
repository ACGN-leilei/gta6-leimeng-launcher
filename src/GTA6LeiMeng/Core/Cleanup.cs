using System.Text;

namespace LeiMeng.Core;

/// <summary>v1.34.6（用户 m37756）：清理「下载器自己留下的」东西 —— 已下载的版本包、备份的旧启动器、替换脚本。
/// 只碰 updates 目录，不碰游戏本体、不碰各层、不碰存档。</summary>
public static class Cleanup
{
    public sealed class Item
    {
        public string Group = "";
        public string Name = "";
        public string Path = "";
        public bool IsDir;
        public long Bytes;
        public long Files;
        public DateTime Time = DateTime.MinValue;

        public string SizeText => Cleanup.Human(Bytes);

        public string TimeText => Time == DateTime.MinValue ? "—" : Time.ToString("yy/MM/dd HH:mm");
    }

    public static string Human(long bytes)
    {
        if (bytes >= 1024L * 1024 * 1024) return (bytes / (1024.0 * 1024 * 1024)).ToString("0.00") + " GB";
        if (bytes >= 1024L * 1024) return (bytes / (1024.0 * 1024)).ToString("0.0") + " MB";
        if (bytes >= 1024) return (bytes / 1024.0).ToString("0") + " KB";
        return bytes + " B";
    }

    /// <summary>文件或目录（递归）的字节数。</summary>
    public static long BytesOf(string path)
    {
        try
        {
            if (File.Exists(path)) return new FileInfo(path).Length;
            if (!Directory.Exists(path)) return 0;
            long sum = 0;
            foreach (var f in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
            {
                try { sum += new FileInfo(f).Length; } catch { }
            }
            return sum;
        }
        catch { return 0; }
    }

    /// <summary>updates 目录总占用 —— 给按钮上的小字用。</summary>
    public static long TotalBytes() => BytesOf(SelfUpdate.Root);

    public static List<Item> Scan()
    {
        var list = new List<Item>();
        string root;
        try { root = SelfUpdate.Root; } catch { return list; }
        if (!Directory.Exists(root)) return list;

        var staged = SelfUpdate.StagedDir ?? "";

        // ── 1. 已下载的版本包：updates/<tag>/ 整个目录（里面有 zip / unpack / new）
        foreach (var dir in Dirs(root))
        {
            var name = System.IO.Path.GetFileName(dir);
            if (string.Equals(name, "backup", StringComparison.OrdinalIgnoreCase)) continue;
            // 正在准备替换的那份先别动
            if (staged.Length > 0 && (dir.StartsWith(staged, StringComparison.OrdinalIgnoreCase) || staged.StartsWith(dir, StringComparison.OrdinalIgnoreCase))) continue;

            long bytes = 0, files = 0;
            var time = DateTime.MinValue;
            try
            {
                foreach (var f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
                {
                    try
                    {
                        var fi = new FileInfo(f);
                        bytes += fi.Length;
                        files++;
                        if (fi.LastWriteTime > time) time = fi.LastWriteTime;
                    }
                    catch { }
                }
                if (time == DateTime.MinValue) time = Directory.GetLastWriteTime(dir);
            }
            catch { }

            // updates 根下两种目录：<tag>（下载的版本包）与 backup-<时间戳>（更新前备份的旧安装）
            var isBackup = name.StartsWith("backup", StringComparison.OrdinalIgnoreCase);
            var label = isBackup ? name.Substring(6).TrimStart('-', '_') : name;
            if (label.Length == 0) label = name;
            list.Add(new Item
            {
                Group = isBackup ? I18n.T("更新时备份的旧安装") : I18n.T("已下载的版本包"),
                Name = isBackup ? I18n.F("旧安装备份 {0}", label) : I18n.F("版本包 {0}", label),
                Path = dir,
                IsDir = true,
                Bytes = bytes,
                Files = files,
                Time = time
            });
        }

        // ── 1b. 直接落在 updates 根下的包（v1.34.7 修）：层更新把 Release 附件原样放这里
        //     （larp-v1.2.3-windows-FULL.zip、vodka-win64.zip、victory.exe …）。
        //     之前只扫子目录，根下这二十来个包算进了「占用 1.7 GB」却一条都列不出来。
        foreach (var f in Files(root, "*"))
        {
            var ext = System.IO.Path.GetExtension(f).ToLowerInvariant();
            if (ext != ".zip" && ext != ".7z" && ext != ".rar" && ext != ".exe") continue;
            if (f.EndsWith(".previous.exe", StringComparison.OrdinalIgnoreCase)) continue;
            if (staged.Length > 0 && f.StartsWith(staged, StringComparison.OrdinalIgnoreCase)) continue;
            try
            {
                var fi = new FileInfo(f);
                list.Add(new Item
                {
                    Group = I18n.T("已下载的版本包"),
                    Name = System.IO.Path.GetFileName(f),
                    Path = f,
                    IsDir = false,
                    Bytes = fi.Length,
                    Files = 1,
                    Time = fi.LastWriteTime
                });
            }
            catch { }
        }

        // ── 2. 备份的旧启动器：updates/backup/*.exe
        var backup = SelfUpdate.BackupDir;
        if (Directory.Exists(backup))
        {
            foreach (var f in Files(backup, "*.exe"))
            {
                try
                {
                    var fi = new FileInfo(f);
                    list.Add(new Item
                    {
                        Group = I18n.T("备份的旧启动器"),
                        Name = System.IO.Path.GetFileNameWithoutExtension(f),
                        Path = f,
                        Bytes = fi.Length,
                        Files = 1,
                        Time = fi.LastWriteTime
                    });
                }
                catch { }
            }
        }

        // ── 3. 替换脚本留下的旧 exe（*.previous.exe）
        foreach (var f in Files(root, "*.previous.exe"))
        {
            try
            {
                var fi = new FileInfo(f);
                list.Add(new Item
                {
                    Group = I18n.T("替换留下的旧文件"),
                    Name = System.IO.Path.GetFileName(f),
                    Path = f,
                    Bytes = fi.Length,
                    Files = 1,
                    Time = fi.LastWriteTime
                });
            }
            catch { }
        }

        // ── 4. 已经跑完的替换脚本（swap-*.cmd）
        foreach (var f in Files(root, "swap-*.cmd"))
        {
            try
            {
                var fi = new FileInfo(f);
                list.Add(new Item
                {
                    Group = I18n.T("替换脚本"),
                    Name = System.IO.Path.GetFileName(f),
                    Path = f,
                    Bytes = fi.Length,
                    Files = 1,
                    Time = fi.LastWriteTime
                });
            }
            catch { }
        }


        // ── 5. v1.34.26：启动器目录里除兼容层 / 修改器 / 着色器 / 管线缓存之外的体积大头。
        //    只列出白名单里的目录与文件，绝不遍历 Vodka / Larp / Darner / Foxhound / ReVIctory / layers /
        //    MODS / plugins / saves-* / 各层 cache（着色器、管线）等运行必需与保护内容。
        var home = AppPaths.BaseDir;
        void AddDir(string group, string label, string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path)) return;
            long bytes = 0, files = 0;
            var time = DateTime.MinValue;
            try
            {
                foreach (var f in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
                {
                    try { var fi = new FileInfo(f); bytes += fi.Length; files++; if (fi.LastWriteTime > time) time = fi.LastWriteTime; }
                    catch { }
                }
            }
            catch { }
            if (time == DateTime.MinValue) time = Directory.GetLastWriteTime(path);
            list.Add(new Item { Group = I18n.T(group), Name = label, Path = path, IsDir = true, Bytes = bytes, Files = files, Time = time });
        }
        foreach (var f in Files(home, "old-*.exe"))
        {
            try
            {
                var fi = new FileInfo(f);
                list.Add(new Item
                {
                    Group = I18n.T("旧启动器残留"),
                    Name = System.IO.Path.GetFileName(f),
                    Path = f,
                    Bytes = fi.Length,
                    Files = 1,
                    Time = fi.LastWriteTime
                });
            }
            catch { }
        }
        foreach (var f in Files(home, "*.previous.exe"))
        {
            try
            {
                var fi = new FileInfo(f);
                list.Add(new Item { Group = I18n.T("替换留下的旧文件"), Name = System.IO.Path.GetFileName(f), Path = f, Bytes = fi.Length, Files = 1, Time = fi.LastWriteTime });
            }
            catch { }
        }
        foreach (var dir in Dirs(home))
        {
            var n = System.IO.Path.GetFileName(dir);
            if (n.StartsWith("_pub", StringComparison.OrdinalIgnoreCase))
                AddDir("构建中间产物", I18n.F("构建中间目录 {0}", n), dir);
        }
        AddDir("兼容层备份（整层副本，删了不影响现有层）", "layer-backup", System.IO.Path.Combine(home, "layer-backup"));
        AddDir("开发与实验残留", "work（纹理/管线实验输出）", System.IO.Path.Combine(home, "work"));
        AddDir("开发与实验残留", "shots（截图）", System.IO.Path.Combine(home, "shots"));
        AddDir("开发与实验残留", "repo（本地源码副本）", System.IO.Path.Combine(home, "repo"));
        AddDir("开发与实验残留", "tools-tmp（临时脚本与测试输出）", System.IO.Path.Combine(home, "tools-tmp"));
        AddDir("开发与实验残留", "release（本地发布包）", System.IO.Path.Combine(home, "release"));
        var cache = System.IO.Path.Combine(home, "cache");
        if (Directory.Exists(cache))
        {
            foreach (var pat in new[] { "*.zip", "*.7z", "*.rar", "*.exe" })
                foreach (var f in Files(cache, pat))
                {
                    try
                    {
                        var fi = new FileInfo(f);
                        list.Add(new Item { Group = I18n.T("下载缓存里的安装包"), Name = System.IO.Path.GetFileName(f), Path = f, Bytes = fi.Length, Files = 1, Time = fi.LastWriteTime });
                    }
                    catch { }
                }
        }

        return list.OrderBy(i => i.Group, StringComparer.Ordinal).ThenByDescending(i => i.Time).ToList();
    }

    /// <summary>删除选中项；返回（成功条数、释放字节、失败条数）。失败一般是文件正被占用。</summary>
    public static (int ok, long bytes, int failed) Delete(IEnumerable<Item> items)
    {
        int ok = 0, failed = 0;
        long bytes = 0;
        foreach (var it in items)
        {
            try
            {
                if (it.IsDir)
                {
                    if (Directory.Exists(it.Path)) Directory.Delete(it.Path, true);
                }
                else if (File.Exists(it.Path))
                {
                    File.Delete(it.Path);
                }
                ok++;
                bytes += it.Bytes;
            }
            catch (Exception ex)
            {
                failed++;
                Logger.Warn(I18n.T("清理失败：") + it.Path + " · " + ex.Message);
            }
        }
        if (ok > 0) Logger.Info(I18n.F("清理完成：删掉 {0} 项，释放 {1}{2}", ok, Human(bytes), failed > 0 ? I18n.F(" · {0} 项没删掉（文件占用）", failed) : ""));
        return (ok, bytes, failed);
    }

    private static List<string> Dirs(string root)
    {
        try { return Directory.EnumerateDirectories(root).ToList(); } catch { return new List<string>(); }
    }

    private static List<string> Files(string dir, string pattern)
    {
        try { return Directory.EnumerateFiles(dir, pattern, SearchOption.TopDirectoryOnly).ToList(); } catch { return new List<string>(); }
    }
}
