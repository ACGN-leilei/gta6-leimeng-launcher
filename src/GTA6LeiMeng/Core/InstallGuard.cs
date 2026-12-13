using System.Diagnostics;
using System.IO.Compression;

namespace LeiMeng.Core;

/// <summary>
/// v1.34.16（玩家 m40105：Vodka / LarpCity 点「用本地包」选完文件，弹窗只说「安装失败」）：
/// 以前装不上就把 ex.Message 原样甩出来 —— 「Access to the path 'D:\Vodka\vodka.exe' is denied」
/// 玩家看不懂，也不知道下一步该关游戏还是换目录。
/// 这里补三件事：装之前先查能不能装（包是否完整、盘够不够、目录写不写得进、exe 是否还在跑）；
/// 解压 / 复制允许部分条目失败，别因为一个被杀软拦掉的文件整体报废；
/// 失败时把异常翻成中文原因加一句怎么办，并留一份明细日志。
/// </summary>
public static class InstallGuard
{
    public sealed class Check
    {
        /// <summary>ok / missing / broken / space / perm / running / dir</summary>
        public string Code = "ok";
        public string Reason = "";
        public string Advice = "";
        /// <summary>可写的替代安装目录（只有 perm 才有值）—— 问过玩家就能直接换过去。</summary>
        public string FixDir = "";
        public bool Ok => Code == "ok";

        public string Text()
        {
            if (Reason.Length == 0) return "";
            return Advice.Length == 0 ? Reason : Reason + "\n\n" + Advice;
        }
    }

    /// <summary>每次安装一份明细：哪一条没写成、为什么。失败弹窗里可以打开它。</summary>
    public static string ReportPath()
    {
        try { return Path.Combine(AppPaths.DownloadDir(), "install-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".log"); }
        catch { return Path.Combine(AppPaths.BaseDir, "install.log"); }
    }

    /// <summary>装之前先查一遍。destRel 是裸文件（darner.exe 这类）在层目录里的相对路径。</summary>
    public static Check Preflight(string archive, string targetDir, string destRel)
    {
        var c = new Check();
        if (archive.Length == 0 || !File.Exists(archive))
        {
            c.Code = "missing";
            c.Reason = I18n.T("这个文件已经不在了（可能刚被移走或删掉）。");
            c.Advice = I18n.T("重新点「用本地包」再选一次，或者点「下载」让启动器自己下。");
            return c;
        }

        long pack = 0, expand = 0;
        try { pack = new FileInfo(archive).Length; } catch { }
        var isZip = archive.EndsWith(".zip", StringComparison.OrdinalIgnoreCase);
        if (isZip)
        {
            try
            {
                using var z = ZipFile.OpenRead(archive);
                if (z.Entries.Count == 0)
                {
                    c.Code = "broken";
                    c.Reason = I18n.T("这个压缩包是空的。");
                    c.Advice = I18n.T("重新下一次；文件大小不对就是没下完。");
                    return c;
                }
                foreach (var e in z.Entries) expand += e.Length;
            }
            catch (Exception ex)
            {
                c.Code = "broken";
                c.Reason = I18n.T("这个压缩包打不开 —— 多半是没下完，或者下坏了。");
                c.Advice = I18n.T("包的完整大小") + "：" + Human(pack) + "\n" +
                           I18n.T("Vodka 的包约 18 MB，LarpCity 的完整包约 128 MB；大小不对就重新下。") + "\n" +
                           Explain(ex);
                return c;
            }
        }

        // 目标目录：能不能建、能不能写
        if (targetDir.Length == 0)
        {
            c.Code = "dir";
            c.Reason = I18n.T("这一层还没有安装目录。");
            c.Advice = I18n.T("先在「安装位置」里选一个目录（比如 D 盘的 Vodka 目录），再来装。");
            return c;
        }
        try
        {
            Directory.CreateDirectory(targetDir);
            var probe = Path.Combine(targetDir, ".leimeng-write.tmp");
            File.WriteAllText(probe, "1");
            File.Delete(probe);
        }
        catch (Exception ex)
        {
            c.Code = "perm";
            c.Reason = I18n.F("装不进去：{0} 这个目录写不了。", targetDir);
            c.Advice = I18n.T("常见原因是 Windows 安全中心的「受控文件夹访问」或杀毒软件把这个目录当成了受保护位置；") + "\n" +
                       I18n.T("也可能这一层装在 Program Files、OneDrive 同步的桌面、或者只读的压缩包目录里。");
            // 「路径根本不存在」这类不用再解释一遍 —— 上面两句已经说清了，多一句只是噪音
            if (ex is not DirectoryNotFoundException) c.Advice += "\n\n" + Explain(ex);
            c.FixDir = Path.Combine(AppPaths.BaseDir, "layers", SafeName(Path.GetFileName(targetDir.TrimEnd('\\'))));
            return c;
        }

        // 盘还够不够（解压 + 备份要 2 倍空间，再留 200 MB 余量）
        try
        {
            var root = Path.GetPathRoot(Path.GetFullPath(targetDir));
            if (!string.IsNullOrEmpty(root))
            {
                var d = new DriveInfo(root);
                if (d.IsReady)
                {
                    long need = (long)(Math.Max(expand, pack) * 2.0) + 200L * 1024 * 1024;
                    if (d.AvailableFreeSpace < need)
                    {
                        c.Code = "space";
                        c.Reason = I18n.F("{0} 只剩 {1}，装这个包要 {2}。", root, Human(d.AvailableFreeSpace), Human(need));
                        c.Advice = I18n.T("清一点空间，或者把这一层的安装位置换到别的盘。");
                        return c;
                    }
                }
            }
        }
        catch { }

        // 层目录里的 exe 还在跑 —— 覆盖肯定失败
        var busy = Running(targetDir, destRel);
        if (busy.Length > 0)
        {
            c.Code = "running";
            c.Reason = I18n.F("{0} 还在运行，文件被占用，覆盖不了。", busy);
            c.Advice = I18n.T("先把这个程序（和它的启动器窗口）关掉，再点一次「用本地包」。");
            return c;
        }

        return c;
    }

    /// <summary>层目录里正在运行的进程（只看顶层 + AssetDest 那个 exe，避免误报）。</summary>
    public static string Running(string targetDir, string destRel)
    {
        var names = new List<string>();
        try
        {
            foreach (var f in Directory.GetFiles(targetDir, "*.exe", SearchOption.TopDirectoryOnly))
            {
                var n = Path.GetFileNameWithoutExtension(f);
                // v1.34.16：名字一看就是这一层的本体就不看大小（有的层 exe 只有几百 KB）；
                // 其它小工具不参与，避免把随包带的辅助程序当成游戏占着文件
                if (new FileInfo(f).Length < 256 * 1024 && !LooksLikeLayerExe(n)) continue;
                names.Add(n);
            }
            if (destRel.Length > 0 && destRel.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                names.Add(Path.GetFileNameWithoutExtension(destRel));
        }
        catch { }
        foreach (var n in names.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                var ps = Process.GetProcessesByName(n);
                if (ps.Length > 0) { foreach (var p in ps) p.Dispose(); return n + ".exe"; }
            }
            catch { }
        }
        // v1.34.16：进程名未必等于文件名（有的层会改进程标题）—— 再按「可执行文件就在这层目录里」确认一遍
        try
        {
            foreach (var p in Process.GetProcesses())
            {
                try
                {
                    var fn = p.MainModule?.FileName;
                    if (!string.IsNullOrEmpty(fn) && fn.StartsWith(targetDir, StringComparison.OrdinalIgnoreCase)
                        && fn.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                        return Path.GetFileName(fn);
                }
                catch { }
                finally { p.Dispose(); }
            }
        }
        catch { }
        return "";
    }

    private static bool LooksLikeLayerExe(string name)
    {
        var n = name.ToLowerInvariant();
        foreach (var k in new[] { "vodka", "larp", "victory", "darner", "foxhound", "scarlett" })
            if (n.Contains(k)) return true;
        return false;
    }

    /// <summary>把安装异常翻成「原因 + 下一步」。</summary>
    public static string Explain(Exception ex)
    {
        var code = ex.HResult & 0xFFFF;
        if (ex is UnauthorizedAccessException || code == 5)
            return I18n.T("系统拒绝写入（没有权限）：受控文件夹访问、杀毒软件，或者文件被设成只读。");
        if (ex is PathTooLongException || code == 206 || code == 111)
            return I18n.T("路径太长：把这一层装到更靠上层的目录，比如 D 盘的 Vodka 目录，别套太多层文件夹。");
        if (ex is InvalidDataException)
            return I18n.T("压缩包内容坏了（校验不过）：重新下一次。");
        if (ex is DirectoryNotFoundException)
            return I18n.T("安装目录不存在，而且建不出来：换一个目录。");
        if (code == 32 || code == 33)
            return I18n.T("文件正在被别的程序使用（游戏、启动器或杀毒软件）—— 关掉它们再装。");
        if (code == 112 || code == 39)
            return I18n.T("磁盘空间不够：清一点空间，或者换一个盘。");
        var m = (ex.Message ?? "").Trim();
        return m.Length == 0 ? ex.GetType().Name : m;
    }

    /// <summary>
    /// 逐条解压：一个条目失败（被杀软拦、名字奇怪）不影响其它条目。
    /// 返回成功条数、失败条数、失败样本（最多 5 条）；明细写进 report。
    /// </summary>
    public static (int ok, int bad, List<string> sample) ExtractZip(string zip, string work, string report)
    {
        int ok = 0, bad = 0;
        var sample = new List<string>();
        Directory.CreateDirectory(work);
        using var z = ZipFile.OpenRead(zip);
        foreach (var e in z.Entries)
        {
            if (string.IsNullOrEmpty(e.Name)) continue;   // 目录条目
            var rel = e.FullName.Replace('/', '\\');
            if (rel.Contains("..")) { bad++; Note(report, sample, rel, I18n.T("包里有可疑路径，跳过")); continue; }
            var dst = Path.Combine(work, rel);
            try
            {
                var dir = Path.GetDirectoryName(dst);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                using (var si = e.Open())
                using (var so = File.Create(dst))
                    si.CopyTo(so);
                ok++;
            }
            catch (Exception ex)
            {
                bad++;
                Note(report, sample, rel, Explain(ex));
            }
        }
        return (ok, bad, sample);
    }

    private static void Note(string report, List<string> sample, string name, string why)
    {
        var line = DateTime.Now.ToString("HH:mm:ss") + "  " + name + "  ->  " + why;
        if (sample.Count < 5) sample.Add(line);
        try
        {
            var dir = Path.GetDirectoryName(report);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.AppendAllText(report, line + "\r\n");
        }
        catch { }
    }

    public static string Human(long bytes)
    {
        if (bytes >= 1024L * 1024 * 1024) return (bytes / 1024.0 / 1024 / 1024).ToString("0.0") + " GB";
        if (bytes >= 1024L * 1024) return (bytes / 1024.0 / 1024).ToString("0") + " MB";
        if (bytes >= 1024) return (bytes / 1024.0).ToString("0") + " KB";
        return bytes + " B";
    }

    private static string SafeName(string s)
    {
        foreach (var ch in Path.GetInvalidFileNameChars()) s = s.Replace(ch, '_');
        return s.Length == 0 ? "layer" : s;
    }
}
