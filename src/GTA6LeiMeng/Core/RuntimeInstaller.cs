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
        return rt.IsZip
            ? await InstallZipAsync(rt, dir, backup, note, progress, ct)
            : await InstallFilesAsync(rt, dir, backup, note, progress, ct);
    }

    /// <summary>zip / nupkg：先看缓存，没有就下载（带 SHA-256 校验），解压后按 Pick 挑文件复制。</summary>
    private static async Task<(bool ok, string message)> InstallZipAsync(
        Runtimes.Rt rt, string dir, bool backup, Action<string>? note, IProgress<double>? progress, CancellationToken ct)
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
        Runtimes.Rt rt, string dir, bool backup, Action<string>? note, IProgress<double>? progress, CancellationToken ct)
    {
        int n = 0;
        long bytes = 0;
        var errs = new List<string>();
        foreach (var name in rt.Files)
        {
            ct.ThrowIfCancellationRequested();
            var dest = Path.Combine(dir, name);
            if (File.Exists(dest) && new FileInfo(dest).Length > 4096) { n++; bytes += new FileInfo(dest).Length; continue; }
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