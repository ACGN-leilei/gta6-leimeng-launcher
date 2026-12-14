using System.Diagnostics;
using System.IO.Compression;

namespace LeiMeng.Core;

/// <summary>
/// v1.33.0：启动器自更新 —— 认 GitHub 仓库的最新 Release，下载 win-x64-fx.zip，解压后把新的 exe
/// 换掉正在运行的自己，再重新拉起来。替换交给一个纯 ASCII 的 .cmd（路径全部走命令行参数，正文含中文会
/// 被 cmd 按 OEM 代码页读坏）；进程没退干净之前它一直等，退出那一刻才 copy，失败会重试 15 次并写 swap.log。
/// </summary>
public static class SelfUpdate
{
    /// <summary>固定仓库。配置里的 SelfRepo 可能是老默认值（leimeng-lab/...），所以自更新不读配置。</summary>
    public const string Repo = "ACGN-leilei/gta6-leimeng-launcher";

    public static string Root => Path.Combine(AppPaths.BaseDir, "updates");

    /// <summary>v1.33.1：每次替换前把现在这份 exe 存这里，「版本还原」从这里面挑。</summary>
    public static string BackupDir => Path.Combine(Root, "backup");

    /// <summary>正在运行的这个 exe（替换目标）。</summary>
    public static string ExePath
    {
        get
        {
            try
            {
                var p = Process.GetCurrentProcess().MainModule?.FileName;
                if (!string.IsNullOrWhiteSpace(p) && File.Exists(p)) return p;
            }
            catch { }
            return Path.Combine(AppPaths.BaseDir, "GTA6蕾萌启动器.exe");
        }
    }

    /// <summary>
    /// v1.34.0：本机装法三态 —— 自更新必须挑「同一形态」的包，否则升完级起来的方式就变了：
    /// 整目录换成单文件会让自带运行时失效，单文件换成整包又得解压，自包含单文件被当成 fx 则会要求装 .NET。
    /// </summary>
    public enum InstallForm
    {
        /// <summary>解压出来的一整目录，自带运行时（旁边有 启动器.dll / coreclr.dll）。</summary>
        Folder,
        /// <summary>框架依赖单文件（约 50 MB），要 .NET 8 Desktop Runtime。</summary>
        SingleFile,
        /// <summary>自包含单文件（约 100 MB），免 .NET，双击即用。</summary>
        SelfContainedSingle,
    }

    /// <summary>
    /// 自包含单文件与框架依赖单文件的体积差很大（100 MB vs 50 MB），按体积区分最稳：
    /// 单文件形态的目录里没有可参照的 dll，文件头也不带这个信息。
    /// </summary>
    private const long SelfContainedBytes = 70L * 1024 * 1024;

    /// <summary>v1.34.0：本机是哪种装法。</summary>
    public static InstallForm Form
    {
        get
        {
            try
            {
                var dir = AppPaths.BaseDir;
                // 整目录 = 旁边躺着程序集本身或运行时（apphost 只有 390 KB，体积判据对它无效）。
                // 注意不能反过来用 hostfxr.dll 的存在否掉 —— 自带运行时的目录里也有它，会把整目录误判成单文件。
                bool folder = File.Exists(Path.Combine(dir, "GTA6蕾萌启动器.dll"))
                    || File.Exists(Path.Combine(dir, "coreclr.dll"))
                    || File.Exists(Path.Combine(dir, "GTA6蕾萌启动器.deps.json"));
                if (folder) return InstallForm.Folder;
                var exe = ExePath;
                if (File.Exists(exe) && new FileInfo(exe).Length >= SelfContainedBytes) return InstallForm.SelfContainedSingle;
                return InstallForm.SingleFile;
            }
            catch { return InstallForm.SingleFile; }
        }
    }

    /// <summary>v1.33.5 / v1.34.0：兼容旧调用点 —— 整目录形态为真。</summary>
    public static bool InstalledAsFolder => Form == InstallForm.Folder;

    /// <summary>给人看的形态名。</summary>
    public static string FormName(InstallForm form) => form switch
    {
        InstallForm.Folder => I18n.T("整目录（自带运行时）"),
        InstallForm.SelfContainedSingle => I18n.T("自包含单文件（免 .NET）"),
        _ => I18n.T("单文件"),
    };

    /// <summary>整包替换时要一起盖过去的目录（空 = 只换 exe）。</summary>
    public static string StagedDir = "";

    /// <summary>
    /// 挑附件：跟本机装法保持一致 —— 整目录形态继续拿 standalone，单文件形态拿 fx。
    /// v1.33.5 之前一律优先 fx，结果自带运行时的玩家被换成「要装 .NET」的那份，装了 .NET 也起不来。
    /// </summary>
    public static ReleaseAsset? PickAsset(ReleaseInfo info)
    {
        var form = Form;
        var zips = info.Assets.Where(a => a.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)).ToList();
        var single = info.Assets.FirstOrDefault(a => a.Name.EndsWith("-single.exe", StringComparison.OrdinalIgnoreCase))
            ?? info.Assets.FirstOrDefault(a => a.Name.Contains("standalone-single", StringComparison.OrdinalIgnoreCase));
        if (zips.Count == 0) return single;
        var fx = zips.FirstOrDefault(a => a.Name.Contains("win-x64-fx", StringComparison.OrdinalIgnoreCase))
            ?? zips.FirstOrDefault(a => a.Name.Contains("fx", StringComparison.OrdinalIgnoreCase));
        var sc = zips.FirstOrDefault(a => a.Name.Contains("standalone", StringComparison.OrdinalIgnoreCase));
        // v1.34.0：自包含单文件优先拿同形态的 single.exe；这一版没发它，就退回整包 standalone
        // （整包会连运行时一起铺开，变回「整目录」形态，之后自更新就一路拿 standalone，不会掉进要装 .NET 的坑）。
        if (form == InstallForm.SelfContainedSingle && single != null) return single;
        if (form == InstallForm.Folder) return sc ?? fx;
        if (form == InstallForm.SelfContainedSingle) return sc ?? fx;
        return fx ?? sc ?? zips[0];
    }

    /// <summary>v1.34.25：atom 兜底或旧缓存里的 Release 没有附件列表 —— 启动器发布包的命名是固定的，
    /// 按 tag 拼出 4 个标准附件（Size=0 = 不知道大小）。检查更新与历史版本在限流时也能认出包并给出下载。</summary>
    public static ReleaseInfo Enrich(ReleaseInfo info)
    {
        if (info == null) return info!;
        if (!string.Equals(info.Repo, Repo, StringComparison.OrdinalIgnoreCase)) return info;
        if (info.Assets.Count > 0 || string.IsNullOrWhiteSpace(info.Tag)) return info;
        var tag = info.Tag;
        var baseUrl = $"https://github.com/{Repo}/releases/download/{Uri.EscapeDataString(tag)}/";
        var names = new[]
        {
            $"GTA6LeiMengLauncher-{tag}-win-x64-fx.zip",
            $"GTA6LeiMengLauncher-{tag}-win-x64-standalone.zip",
            $"GTA6LeiMengLauncher-{tag}-win-x64-standalone-single.exe",
            $"GTA6LeiMengLauncher-{tag}-SHA256SUMS.txt",
        };
        foreach (var n in names)
            info.Assets.Add(new ReleaseAsset { Name = n, Url = baseUrl + Uri.EscapeDataString(n) });
        return info;
    }

    /// <summary>v1.34.25：「历史版本」列表 —— API + releases.atom 合并，缺附件的按命名规范补齐。</summary>
    public static async Task<(List<ReleaseInfo> list, string error)> GetHistoryAsync(int count = 50, CancellationToken ct = default)
    {
        var (list, err) = await GitHubService.GetReleasesWithAtomAsync(Repo, count, ct);
        foreach (var r in list) Enrich(r);
        return (list, err);
    }

    /// <summary>查最新版。newer = 上游 tag 比本机版本新（按 1.2.3 四段比）。</summary>
    public static async Task<(bool ok, ReleaseInfo? info, ReleaseAsset? asset, bool newer, string error)> CheckAsync(CancellationToken ct = default)
    {
        var (info, error) = await GitHubService.GetLatestAsync(Repo, ct);
        if (info == null) return (false, null, null, false, string.IsNullOrWhiteSpace(error) ? I18n.T("拿不到 Release") : error);
        info = Enrich(info);
        bool newer = GitHubService.CompareVersions(info.Tag, AppPaths.LauncherVersion) > 0;
        var asset = PickAsset(info);
        if (asset != null)
            Logger.Info(I18n.F("本机装法：{0} · 取更新包：{1}", FormName(Form), asset.Name));
        return (true, info, asset, newer, "");
    }

    /// <summary>下载 → 解压 → 把新 exe 挑到 updates\&lt;tag&gt;\new\ 下。替换在 StartSwap 里做。</summary>
    public static async Task<(bool ok, string message, string newExe)> InstallAsync(
        ReleaseInfo info, ReleaseAsset asset, string mirror = "",
        IProgress<double>? progress = null, Action<string>? log = null, CancellationToken ct = default)
    {
        try
        {
            var tag = Sanitize(info.Tag);
            var dir = Path.Combine(Root, tag);
            var zip = Path.Combine(dir, Sanitize(asset.Name));
            var unpack = Path.Combine(dir, "unpack");
            Directory.CreateDirectory(dir);

            if (File.Exists(zip) && asset.Size > 0 && new FileInfo(zip).Length != asset.Size) File.Delete(zip);
            if (!File.Exists(zip))
            {
                log?.Invoke(I18n.F("下载 {0}（{1}）→ {2}", asset.Name, GitHubService.HumanSize(asset.Size), zip));
                // v1.33.4-hotfix：镜像 / 直连 / 内置镜像与断点续传都在 DownloadAsync 内完成，不再自己拼镜像再回退
                var (ok, err) = await GitHubService.DownloadAsync(asset.Url, zip, progress, ct, mirror);
                if (!ok) return (false, I18n.F("下载失败：{0}", err), "");
            }
            else
            {
                log?.Invoke(I18n.F("压缩包已在本地，跳过下载：{0}", zip));
                progress?.Report(1);
            }

            // v1.34.0：附件可能是 .exe（自包含单文件）—— 它不用解压，直接摆进 new\ 等替换脚本 copy 上去。
            if (!asset.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                var singleDir = Path.Combine(dir, "new");
                if (Directory.Exists(singleDir)) Directory.Delete(singleDir, true);
                Directory.CreateDirectory(singleDir);
                var single = Path.Combine(singleDir, Path.GetFileName(asset.Name));
                File.Copy(zip, single, true);
                StagedDir = "";
                log?.Invoke(I18n.F("已下载新版本单文件：{0}（{1}）", single, GitHubService.HumanSize(new FileInfo(single).Length)));
                return (true, I18n.F("已准备好 {0}，可替换", info.Tag), single);
            }

            if (Directory.Exists(unpack)) Directory.Delete(unpack, true);
            ZipFile.ExtractToDirectory(zip, unpack, true);
            progress?.Report(1);

            var exe = FindExe(unpack);
            if (exe.Length == 0) return (false, I18n.T("压缩包里没找到启动器 exe"), "");

            var newDir = Path.Combine(dir, "new");
            if (Directory.Exists(newDir)) Directory.Delete(newDir, true);
            Directory.CreateDirectory(newDir);
            // v1.33.5：自带运行时的包只拿 exe 没用，旁边那堆 dll 要一起换；单文件包照旧只换 exe。
            // v1.34.0：只有「zip 且整目录形态 / standalone 包」才整包铺开；-single.exe 永远只换 exe。
            bool whole = asset.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)
                && (Form == InstallForm.Folder || asset.Name.Contains("standalone", StringComparison.OrdinalIgnoreCase));
            var newExe = Path.Combine(newDir, Path.GetFileName(exe));
            if (whole)
            {
                var root = Path.GetDirectoryName(exe) ?? unpack;
                CopyAll(root, newDir);
                StagedDir = newDir;
                log?.Invoke(I18n.F("已解压整包（{0} 个文件），替换时连同运行时一起覆盖", CountFiles(newDir)));
            }
            else
            {
                File.Copy(exe, newExe, true);
                StagedDir = "";
                log?.Invoke(I18n.F("已解压并取出新版本：{0}", newExe));
            }

            try
            {
                var doc = Directory.GetFiles(unpack, "*.txt", SearchOption.AllDirectories)
                    .FirstOrDefault(f => Path.GetFileName(f).Contains("使用说明"));
                if (doc != null) File.Copy(doc, Path.Combine(AppPaths.BaseDir, Path.GetFileName(doc)), true);
            }
            catch (Exception ex) { log?.Invoke(I18n.F("说明书没更新成（不影响使用）：{0}", ex.Message)); }

            return (true, I18n.F("已准备好 {0}，可替换", info.Tag), newExe);
        }
        catch (Exception ex)
        {
            return (false, I18n.F("解压/准备失败：{0}", ex.Message), "");
        }
    }

    /// <summary>在解压目录里找启动器 exe：先找名字带「蕾萌」的，再退而求其次取最大的那个。</summary>
    private static string FindExe(string unpack)
    {
        try
        {
            var all = Directory.GetFiles(unpack, "*.exe", SearchOption.AllDirectories);
            if (all.Length == 0) return "";
            var hit = all.FirstOrDefault(f => Path.GetFileName(f).Contains("蕾萌"));
            if (hit != null) return hit;
            return all.OrderByDescending(f => new FileInfo(f).Length).First();
        }
        catch { return ""; }
    }

    /// <summary>把 src 下的文件与子目录整体拷到 dst（整包替换用）。</summary>
    private static void CopyAll(string src, string dst)
    {
        Directory.CreateDirectory(dst);
        foreach (var f in Directory.GetFiles(src)) File.Copy(f, Path.Combine(dst, Path.GetFileName(f)), true);
        foreach (var d in Directory.GetDirectories(src)) CopyAll(d, Path.Combine(dst, Path.GetFileName(d)));
    }

    private static int CountFiles(string dir) =>
        Directory.Exists(dir) ? Directory.GetFiles(dir, "*", SearchOption.AllDirectories).Length : 0;

    /// <summary>写替换脚本并启动它：脚本等本进程退出 → 备份旧 exe → copy 新的盖上去 → 重新启动。</summary>
    public static (bool ok, string message, string script) StartSwap(string newExe)
    {
        try
        {
            var target = ExePath;
            if (!File.Exists(newExe)) return (false, I18n.F("新版本文件不见了：{0}", newExe), "");
            if (string.IsNullOrWhiteSpace(target)) return (false, I18n.T("找不到正在运行的 exe 路径"), "");

            Directory.CreateDirectory(Root);
            var script = Path.Combine(Root, "swap-" + DateTime.Now.ToString("HHmmss") + ".cmd");
            File.WriteAllText(script, SwapScript.Replace("\n", "\r\n"), System.Text.Encoding.ASCII);

            var psi = new ProcessStartInfo("cmd.exe")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                WorkingDirectory = AppPaths.BaseDir,
            };
            psi.ArgumentList.Add("/c");
            psi.ArgumentList.Add(script);
            psi.ArgumentList.Add(target);
            psi.ArgumentList.Add(newExe);
            psi.ArgumentList.Add(Environment.ProcessId.ToString());
            psi.ArgumentList.Add(StagedDir ?? "");
            Process.Start(psi);
            Logger.Info(I18n.F("替换脚本已启动：{0}", script));
            return (true, "", script);
        }
        catch (Exception ex)
        {
            return (false, I18n.F("无法启动替换脚本：{0}", ex.Message), "");
        }
    }
    /// <summary>纯 ASCII：%1=目标 exe，%2=新 exe，%3=本进程 PID，%4=整包目录（可空）。执行痕迹写 updates\swap.log。</summary>
    private const string SwapScript = """
@echo off
setlocal
set "LOG=%~dp0swap.log"
set "TGT=%~1"
set "NEW=%~2"
set "PID=%~3"
set "STAGE=%~4"
echo === %DATE% %TIME% start >> "%LOG%"
echo TGT=[%TGT%] >> "%LOG%"
echo NEW=[%NEW%] >> "%LOG%"
echo PID=[%PID%] >> "%LOG%"
echo STAGE=[%STAGE%] >> "%LOG%"
:wait
tasklist /FI "PID eq %PID%" 2>nul | find "%PID%" >nul
if not errorlevel 1 (
  timeout /t 1 /nobreak >nul
  goto wait
)
echo process gone >> "%LOG%"
if not "%STAGE%"=="" if exist "%STAGE%" (
  echo whole folder replace >> "%LOG%"
  xcopy /y /e /i /q "%STAGE%\*" "%~dp1" >> "%LOG%" 2>&1
)
if exist "%NEW%" (echo NEW ok >> "%LOG%") else (echo NEW MISSING >> "%LOG%")
if exist "%TGT%.previous.exe" del /q "%TGT%.previous.exe" >> "%LOG%" 2>&1
copy /y "%TGT%" "%TGT%.previous.exe" >> "%LOG%" 2>&1
set /a TRY=0
:retry
copy /y "%NEW%" "%TGT%" >> "%LOG%" 2>&1
if not errorlevel 1 goto ok
set /a TRY+=1
echo copy failed, retry %TRY% >> "%LOG%"
if %TRY% GEQ 15 (
  echo retry via rename >> "%LOG%"
  move /y "%TGT%" "%TGT%.lock-old" >> "%LOG%" 2>&1
  copy /y "%NEW%" "%TGT%" >> "%LOG%" 2>&1
  if not errorlevel 1 goto ok
) 
if %TRY% GEQ 60 goto fail
timeout /t 1 /nobreak >nul
goto retry
:ok
echo replaced >> "%LOG%"
start "" "%TGT%"
del /q "%~f0" >> "%LOG%" 2>&1
exit /b 0
:fail
echo FAILED after retries >> "%LOG%"
start "" "%TGT%"
exit /b 1
""";

    /// <summary>v1.33.1：把正在运行的 exe 复制到 updates\backup\v{版本}-{时间}.exe。返回新文件路径，失败返回空串。</summary>
    public static string CreateBackup(string note = "")
    {
        try
        {
            var src = ExePath;
            if (!File.Exists(src)) return "";
            Directory.CreateDirectory(BackupDir);
            var dst = Path.Combine(BackupDir, "v" + AppPaths.LauncherVersion + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".exe");
            File.Copy(src, dst, true);
            Logger.Info(I18n.F("已备份当前启动器到 {0}", dst));
            return dst;
        }
        catch (Exception ex)
        {
            Logger.Warn(I18n.F("备份当前启动器失败：{0}", ex.Message));
            return "";
        }
    }

    /// <summary>一条可还原的本机备份。</summary>
    public sealed class SelfBackup
    {
        public string Path = "";
        public string Tag = "";
        public string Time = "";
        public long Bytes;
        public string Note = "";
    }

    /// <summary>v1.33.1：列出所有能还原的启动器备份 —— updates\backup\*.exe 与替换脚本留下的 *.previous.exe，按时间倒序。</summary>
    public static List<SelfBackup> Backups()
    {
        var list = new List<SelfBackup>();
        try
        {
            if (Directory.Exists(BackupDir))
            {
                foreach (var f in Directory.GetFiles(BackupDir, "*.exe"))
                {
                    var fi = new FileInfo(f);
                    var name = Path.GetFileNameWithoutExtension(f);
                    var tag = name;
                    var time = fi.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss");
                    var parts = name.Split('-');
                    if (parts.Length >= 3 && parts[0].Length > 1)
                    {
                        tag = parts[0];
                        var stamp = parts[1] + parts[2];
                        if (DateTime.TryParseExact(stamp, "yyyyMMddHHmmss", null, System.Globalization.DateTimeStyles.None, out var dt))
                            time = dt.ToString("yyyy-MM-dd HH:mm:ss");
                    }
                    list.Add(new SelfBackup { Path = f, Tag = tag, Time = time, Bytes = fi.Length, Note = I18n.T("更新前自动备份") });
                }
            }
            foreach (var f in Directory.GetFiles(AppPaths.BaseDir, "*.previous.exe"))
            {
                var fi = new FileInfo(f);
                var tag = "";
                try { tag = System.Diagnostics.FileVersionInfo.GetVersionInfo(f).FileVersion ?? ""; } catch { }
                list.Add(new SelfBackup
                {
                    Path = f,
                    Tag = string.IsNullOrWhiteSpace(tag) ? I18n.T("上一次的版本") : "v" + tag,
                    Time = fi.LastWriteTime.ToString("yyyy-MM-dd HH:mm:ss"),
                    Bytes = fi.Length,
                    Note = I18n.T("替换脚本留下的旧文件"),
                });
            }
        }
        catch (Exception ex) { Logger.Warn(I18n.F("列举启动器备份失败：{0}", ex.Message)); }
        return list.OrderByDescending(x => x.Time, StringComparer.Ordinal).ToList();
    }

    /// <summary>v1.33.1：「历史版本」用 —— 按指定 Release 装（不动 latest 判断）。</summary>
    public static async Task<(bool ok, string message, string newExe)> InstallVersionAsync(
        ReleaseInfo info, string mirror = "", IProgress<double>? progress = null,
        Action<string>? log = null, CancellationToken ct = default)
    {
        var asset = PickAsset(info);
        if (asset == null) return (false, I18n.T("这一版没有 zip 附件，装不了"), "");
        return await InstallAsync(info, asset, mirror, progress, log, ct);
    }

    private static string Sanitize(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "x";
        var bad = Path.GetInvalidFileNameChars();
        var chars = s.Trim().Select(c => bad.Contains(c) ? '_' : c).ToArray();
        return new string(chars);
    }
}
