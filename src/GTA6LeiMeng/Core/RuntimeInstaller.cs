using System.IO.Compression;
using System.Security.Cryptography;

namespace LeiMeng.Core;

/// <summary>v1.34.9（用户 m38729）：运行库的下载与落地。
/// 下载走启动器自己的下载器（GitHubService.DownloadAsync：直连 8 秒 → 镜像续传 → 按实测速度排序），
/// 拿到的 zip / nupkg 解压后把这一项要的文件复制进「层目录\子目录」；
/// raw 目录型（DLSS / DLSS-RR / FSR）按文件名逐个取。装完就能被 Runtimes.Check 认出来。</summary>
public static class RuntimeInstaller
{
    /// <summary>下载缓存：<可写的 updates 目录>\runtimes，同名包留着下次直接用。</summary>
    public static string CacheDir => Path.Combine(AppPaths.DownloadDir(), "runtimes");

    public static async Task<(bool ok, string message)> InstallAsync(
        AppConfig cfg, string layer, Runtimes.Rt rt,
        Action<string>? note = null, IProgress<double>? progress = null, CancellationToken ct = default)
    {
        var dir = Runtimes.DirOf(cfg, layer, rt);
        if (dir.Length == 0)
            return (false, I18n.T("这一层还没装 —— 先在「开源兼容层」里把它装好再回来"));
        try { Directory.CreateDirectory(dir); }
        catch (Exception ex) { return (false, I18n.T("建不了目标目录：") + ex.Message); }

        try { Directory.CreateDirectory(CacheDir); } catch { }
        // v1.34.11（玩家反馈「运行库全部装完，启动游戏没反应」）：层根目录放的是游戏自己会加载的原生 DLL
        //（SDL3.dll 这类），被换掉后游戏可能一声不响地起不来；覆盖之前先留一份 .bak-runtime，随时能还原。
        bool backup = rt.Dir == ".";
        // v1.34.12：把「装了哪些文件」记到层根目录，崩溃时才能一键还原回装之前的样子
        var root = Runtimes.LayerDir(cfg, layer);
        return rt.IsZip
            ? await InstallZipAsync(rt, root, dir, backup, note, progress, ct)
            : await InstallFilesAsync(rt, root, dir, backup, note, progress, ct);
    }

    /// <summary>zip / nupkg：先看缓存，没有就下载（带 SHA-256 校验），解压后按 Pick 挑文件复制。</summary>
    private static async Task<(bool ok, string message)> InstallZipAsync(
        Runtimes.Rt rt, string root, string dir, bool backup, Action<string>? note, IProgress<double>? progress, CancellationToken ct)
    {
        var zip = Path.Combine(CacheDir, rt.File);
        if (!File.Exists(zip) || new FileInfo(zip).Length < 4096)
        {
            note?.Invoke(I18n.F("正在下载 {0} …", rt.Title));
            var (okDl, err) = await GitHubService.DownloadAsync(rt.Url, zip, progress, ct);
            if (!okDl)
            {
                Logger.Warn(I18n.F("运行库 {0} 下载失败：{1}", rt.Title, err));
                // v1.34.10（用户 m38816）：大包（Streamline 276 MB）一次下不完是常态，.part 留着续传；
                // 这里把「已经下了多少」说出来，玩家知道再点一次能接着下，不会以为要从头再来
                long part = PartSize(zip);
                return (false, part > 4096
                    ? I18n.F("下载没走完（已收到 {0}）：再点一次「下载安装」会接着下，不用重来 · {1}", Cleanup.Human(part), err)
                    : I18n.F("下载失败：{0}", err));
            }
        }
        else
        {
            note?.Invoke(I18n.F("用已有的包 {0}", rt.File));
        }

        if (rt.Sha.Length == 64)
        {
            note?.Invoke(I18n.T("校验 SHA-256 …"));
            var sha = Sha256(zip);
            if (!string.Equals(sha, rt.Sha, StringComparison.OrdinalIgnoreCase))
            {
                try { File.Delete(zip); } catch { }
                return (false, I18n.F("包和官方 SHA-256 不一致（{0}），已删掉重下一遍", sha.Substring(0, 8)));
            }
        }

        var temp = Path.Combine(CacheDir, "unpack-" + rt.Id);
        try
        {
            if (Directory.Exists(temp)) Directory.Delete(temp, true);
            Directory.CreateDirectory(temp);
            note?.Invoke(I18n.T("解压 …"));
            ZipFile.ExtractToDirectory(zip, temp, true);
        }
        catch (Exception ex)
        {
            return (false, I18n.T("解压失败：") + ex.Message);
        }

        int n = 0;
        long bytes = 0;
        foreach (var pick in rt.Pick)
        {
            string[] hits;
            try { hits = Directory.GetFiles(temp, pick, SearchOption.AllDirectories); }
            catch { continue; }
            foreach (var f in hits)
            {
                try
                {
                    var dest = Path.Combine(dir, Path.GetFileName(f));
                    if (backup) KeepBackup(dest);
                    File.Copy(f, dest, true);
                    Record(root, rt.Id, dest);
                    n++;
                    bytes += new FileInfo(dest).Length;
                }
                catch (Exception ex) { Logger.Warn(I18n.T("复制失败：") + ex.Message); }
            }
        }
        try { Directory.Delete(temp, true); } catch { }

        if (n == 0)
        {
            Logger.Warn(I18n.F("运行库 {0} 的包里没找到要落地的文件", rt.Title));
            return (false, I18n.T("包解开了，但里面没找到要装的文件（上游改了目录结构）"));
        }
        Logger.Info(I18n.F("运行库 {0} 已装到 {1}：{2} 个文件 · {3}", rt.Title, dir, n, Cleanup.Human(bytes)));
        return (true, I18n.F("已装 {0} 个文件 · {1}", n, Cleanup.Human(bytes)));
    }

    /// <summary>raw 目录型：远端是一个目录，按名字逐个下到目标目录。</summary>
    private static async Task<(bool ok, string message)> InstallFilesAsync(
        Runtimes.Rt rt, string root, string dir, bool backup, Action<string>? note, IProgress<double>? progress, CancellationToken ct)
    {
        int n = 0;
        long bytes = 0;
        var errs = new List<string>();
        foreach (var name in rt.Files)
        {
            ct.ThrowIfCancellationRequested();
            var dest = Path.Combine(dir, name);
            if (File.Exists(dest) && new FileInfo(dest).Length > 4096)
            {
                Record(root, rt.Id, dest);
                n++; bytes += new FileInfo(dest).Length; continue;
            }
            if (backup) KeepBackup(dest);
            note?.Invoke(I18n.F("正在下载 {0} · {1} …", rt.Title, name));
            var (okDl, err) = await GitHubService.DownloadAsync(rt.Url + "/" + name, dest, progress, ct);
            if (!okDl)
            {
                long part = PartSize(dest);
                errs.Add(part > 4096
                    ? I18n.F("{0} 已收到 {1}（再点一次接着下）", name, Cleanup.Human(part))
                    : name + " " + err);
                continue;
            }
            Record(root, rt.Id, dest);
            n++;
            try { bytes += new FileInfo(dest).Length; } catch { }
        }
        if (n == 0)
        {
            var why = errs.Count > 0 ? string.Join("；", errs.Take(2)) : I18n.T("上游目录里没有这些文件");
            Logger.Warn(I18n.F("运行库 {0} 下载失败：{1}", rt.Title, why));
            return (false, I18n.F("下载失败：{0}", why));
        }
        Logger.Info(I18n.F("运行库 {0} 已装到 {1}：{2} 个文件 · {3}", rt.Title, dir, n, Cleanup.Human(bytes)));
        return (true, I18n.F("已装 {0} 个文件 · {1}", n, Cleanup.Human(bytes)));
    }

    /// <summary>v1.34.11：覆盖层根目录里的原生 DLL 之前留一份（只留最早那份原始版本，不反复覆盖）。</summary>
    private static void KeepBackup(string dest)
    {
        try
        {
            if (!File.Exists(dest)) return;
            var bak = dest + ".bak-runtime";
            if (!File.Exists(bak)) File.Copy(dest, bak, false);
        }
        catch { }
    }

    /// <summary>安装记录：层根目录下的隐藏文本，一行「项 Id + TAB + 相对路径」（v1.34.12）。</summary>
    public static string ManifestPath(string root) => Path.Combine(root, ".leimeng-runtime.txt");

    /// <summary>记一条安装记录（写不进去也不影响安装本身）。</summary>
    private static void Record(string root, string id, string full)
    {
        try
        {
            if (root.Length == 0) return;
            var rel = Path.GetRelativePath(root, full);
            if (rel.StartsWith("..") || Path.IsPathRooted(rel)) return;
            var man = ManifestPath(root);
            var lines = File.Exists(man) ? new List<string>(File.ReadAllLines(man)) : new List<string>();
            var line = id + "\t" + rel;
            if (lines.Contains(line)) return;
            lines.Add(line);
            File.WriteAllLines(man, lines);
        }
        catch { }
    }

    /// <summary>这层装过几项运行库（读安装记录，没记录就是 0）。</summary>
    public static int InstalledCount(string root)
    {
        try
        {
            var man = ManifestPath(root);
            if (!File.Exists(man)) return 0;
            var ids = new List<string>();
            foreach (var line in File.ReadAllLines(man))
            {
                var tab = line.IndexOf('\t');
                if (tab <= 0) continue;
                var id = line.Substring(0, tab);
                if (!ids.Contains(id)) ids.Add(id);
            }
            return ids.Count;
        }
        catch { return 0; }
    }

    /// <summary>v1.34.12（玩家 m39104）：把这层装过的运行库还原回装之前的样子。
    /// 有安装记录：逐个文件处理 —— 有 .bak-runtime 的改回来，没有的删掉；
    /// 没记录（v1.34.9~v1.34.11 装的）：按清单里的已知目录与文件名清，根目录的原生 DLL 优先用 .bak-runtime 还原。</summary>
    public static (int files, string message) Restore(AppConfig cfg, string layer)
    {
        var root = Runtimes.LayerDir(cfg, layer);
        if (root.Length == 0 || !Directory.Exists(root))
            return (0, I18n.T("这一层还没有程序目录 —— 先在「开源兼容层」里把它装好"));

        int n = 0;
        var dirs = new List<string>();
        var man = ManifestPath(root);

        if (File.Exists(man))
        {
            foreach (var line in File.ReadAllLines(man))
            {
                var tab = line.IndexOf('\t');
                if (tab <= 0) continue;
                var rel = line.Substring(tab + 1).Trim();
                if (rel.Length == 0) continue;
                var full = Path.Combine(root, rel);
                var d = Path.GetDirectoryName(full);
                if (d != null && !dirs.Contains(d)) dirs.Add(d);
                n += RestoreOne(full);
            }
            try { File.Delete(man); } catch { }
        }
        else
        {
            foreach (var rt in Runtimes.All)
            {
                var dir = Runtimes.DirOf(cfg, layer, rt);
                if (dir.Length == 0) continue;
                if (rt.Dir == ".")
                {
                    foreach (var name in rt.Pick)
                        if (name.IndexOf('*') < 0) n += RestoreOne(Path.Combine(root, name));
                    foreach (var name in rt.Files)
                        n += RestoreOne(Path.Combine(root, name));
                    continue;
                }
                if (!Directory.Exists(dir)) continue;
                try { Directory.Delete(dir, true); dirs.Add(dir); n++; } catch { }
            }
        }

        // 清掉因此变空的子目录（层根目录本身不动）
        foreach (var d in dirs)
        {
            try
            {
                if (d.Length > root.Length && Directory.Exists(d)
                    && Directory.GetFiles(d).Length == 0 && Directory.GetDirectories(d).Length == 0)
                    Directory.Delete(d, true);
            }
            catch { }
        }

        if (n == 0) return (0, I18n.T("这层没有装过运行库，没东西可还原"));
        Logger.Info(I18n.F("运行库已还原：{0}（{1} 个文件）", root, n));
        return (n, I18n.F("已还原 {0} 个文件，这层的运行库回到装之前的样子", n));
    }

    /// <summary>一个文件：有备份就改回来，没备份就删。返回动过的文件数。</summary>
    private static int RestoreOne(string full)
    {
        try
        {
            var bak = full + ".bak-runtime";
            if (File.Exists(bak)) { File.Copy(bak, full, true); File.Delete(bak); return 1; }
            if (File.Exists(full)) { File.Delete(full); return 1; }
        }
        catch (Exception ex) { Logger.Warn(I18n.T("还原失败：") + ex.Message); }
        return 0;
    }

    /// <summary>断点文件有多大（DownloadAsync 下不完会把数据留在 .part 里，下次带 Range 续传）。</summary>
    private static long PartSize(string dest)
    {
        try { var f = dest + ".part"; return File.Exists(f) ? new FileInfo(f).Length : 0; }
        catch { return 0; }
    }

    private static string Sha256(string path)
    {
        try
        {
            using var fs = File.OpenRead(path);
            using var sha = SHA256.Create();
            var hash = sha.ComputeHash(fs);
            var sb = new System.Text.StringBuilder(hash.Length * 2);
            foreach (var b in hash) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }
        catch { return ""; }
    }
}