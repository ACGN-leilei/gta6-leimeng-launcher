using System.Text;

namespace LeiMeng.Core;

/// <summary>
/// v1.20.1：Darner 的「管线库」一旦坏掉，每次进游戏都会刷
/// <c>pipeline library: made [...] (the library did not load it: 参数错误。 (0x80070057))</c>，
/// 等它把自己的库整份存回去（一次重写两百多 MB）时就把 GPU 拖到
/// <c>device removed (0x887A0006)</c> —— 表现就是第一章闪图、剧情格斗阶段闪退。
/// 启动前看一眼最近的 darner 日志：只要最新那份日志里有 0x80070057 / device removed，
/// 并且管线库的写入时间不晚于它（说明这份库就是那次崩掉时写坏的），
/// 就把 <c>cache\pipelines\adapters\*\host-pipelines.bin</c> 改名成 .bad，
/// 让 Darner 从空库重建（日志里会写 <c>no host pipeline library yet</c>，重建只要几百毫秒）。
/// 注意：darner 的 stderr 被启动器重定向时它不再另写日志文件，
/// 所以「日志比库新」是判断这次库坏没坏的唯一可靠依据，不能只看日志内容。
/// </summary>
public static class DarnerGuard
{
    private const long TailBytes = 3L * 1024 * 1024;
    private const int LookBackLogs = 4;

    private const int TdrWant = 120;

    /// <summary>
    /// v1.23.0：GPU 单次提交一旦超过 Windows 的 TDR 时限（默认 10 秒），驱动会复位设备，
    /// darner 报 <c>device removed (0x887A0006)</c> 直接退出 —— 表现就是玩几分钟突然闪退。
    /// v1.23.5：60 秒还是不够。实测「第一章结束在家里存档」那一刻，darner 日志写的是
    /// <c>the submitting thread was between submissions … for 63916.0 ms</c> —— 卡了 63.9 秒，
    /// 比 60 秒的线多出 3.9 秒就被驱动判死；同一时刻 System 日志里出现 nvlddmkm id=153。
    /// 所以这里把 TdrDelay / TdrDdiDelay 提到 120 秒（改这两个值不需要重启，下一次检查就生效），
    /// 卡一下能自己缓过来，而不是直接丢掉整个进度。写入要管理员权限，走一次 UAC。
    /// </summary>
    public static void EnsureTdr()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\GraphicsDrivers");
            int delay = key?.GetValue("TdrDelay") is object a ? Convert.ToInt32(a) : 2;
            int ddi = key?.GetValue("TdrDdiDelay") is object b ? Convert.ToInt32(b) : 5;
            if (delay >= TdrWant && ddi >= TdrWant) return;

            Logger.Warn(LeiMeng.Core.I18n.T("TDR 超时现在是 ") + delay + " / " + ddi + LeiMeng.Core.I18n.T(" 秒，低于 ") + TdrWant + LeiMeng.Core.I18n.T(" 秒 —— 提权改一下（弹 UAC 时点「是」）"));
            const string path = @"HKLM\SYSTEM\CurrentControlSet\Control\GraphicsDrivers";
            var cmd = "reg add \"" + path + "\" /v TdrDelay /t REG_DWORD /d " + TdrWant + " /f & reg add \"" + path
                + "\" /v TdrDdiDelay /t REG_DWORD /d " + TdrWant + " /f";
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("powershell.exe",
                "-NoProfile -WindowStyle Hidden -Command \"" + cmd + "\"")
            {
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden
            })?.Dispose();
            Logger.Info(LeiMeng.Core.I18n.T("已请求把 TDR 超时提到 ") + TdrWant + LeiMeng.Core.I18n.T(" 秒（不需要重启，下一次检查即生效）"));
        }
        catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("TdrDelay 处理失败（不影响进游戏）：") + ex.Message); }
    }

    public static string? Repair(AppConfig cfg)
    {
        try
        {
            var home = cfg.DarnerHome;
            if (string.IsNullOrWhiteSpace(home) || !Directory.Exists(home)) return null;

            var brokenAt = BrokenAt(Path.Combine(home, "logs"));
            if (brokenAt == null) return null;

            var dir = Path.Combine(home, "cache", "pipelines", "adapters");
            if (!Directory.Exists(dir)) return null;

            int count = 0;
            long bytes = 0;
            foreach (var file in Directory.GetFiles(dir, "host-pipelines.bin", SearchOption.AllDirectories))
            {
                try
                {
                    if (File.GetLastWriteTimeUtc(file) > brokenAt.Value) continue; // 这把之后重建过，是干净的
                    bytes += new FileInfo(file).Length;
                    File.Move(file, file + ".bad", true);
                    count++;
                }
                catch { /* 被占用就下次再说 */ }
            }
            if (count == 0) return null;

            var msg = LeiMeng.Core.I18n.T("Darner 管线库是上次崩掉时写坏的（0x80070057 → device removed），已丢弃 ") + count +
                      LeiMeng.Core.I18n.T(" 份（") + (bytes / (1024 * 1024)) + LeiMeng.Core.I18n.T(" MB），这次重建");
            Logger.Warn(msg);
            return msg;
        }
        catch (Exception ex)
        {
            Logger.Warn(LeiMeng.Core.I18n.T("Darner 管线库自检失败：") + ex.Message);
            return null;
        }
    }


    /// <summary>
    /// v1.21.0：v1.15.0 那次「导入 PS5 存档」把 <c>PPSA38500~…</c> 容器塞进了 Xbox 存档目录，
    /// 游戏读档时报「无法加载 / 您的游戏未能正确保存」，之后一次都存不上（存档文件 mtime 一直不动）。
    /// 启动前把存档目录里不像 Xbox 容器的目录挪到 <c>work\save-junk-&lt;时间&gt;</c>，游戏就能正常读写。
    /// </summary>
/// <summary>v1.28.5：「修复着色器堆」按钮用 —— 不管日志怎么说，直接把管线库丢掉，
    /// 让 darner 下次从空库重建（日志会写 <c>no host pipeline library yet</c>）。
    /// 覆盖 Repair() 认不出来的那几种：库是 0 字节、被 deny 写权限（os error 5 拒绝访问）、
    /// 上次整份重写时被打断。丢库不丢存档，重建约 1–2 分钟（3400+ 条管线）。</summary>
    public static string? ForceRebuild(AppConfig cfg)
    {
        try
        {
            var home = cfg.DarnerHome;
            if (string.IsNullOrWhiteSpace(home) || !Directory.Exists(home)) return LeiMeng.Core.I18n.T("数据目录不存在：") + home;
            var dir = Path.Combine(home, "cache", "pipelines");
            if (!Directory.Exists(dir)) return LeiMeng.Core.I18n.T("还没有管线库（首次启动会自己建）：") + dir;

            int count = 0;
            long bytes = 0;
            foreach (var file in Directory.GetFiles(dir, "host-pipelines*", SearchOption.AllDirectories))
            {
                if (file.EndsWith(".bad", StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    bytes += new FileInfo(file).Length;
                    File.Move(file, file + ".bad", true);
                    count++;
                }
                catch (Exception ex)
                {
                    Logger.Warn(LeiMeng.Core.I18n.T("丢不掉 ") + file + "：" + ex.Message + LeiMeng.Core.I18n.T("（darner 是不是还在跑？先关掉它）"));
                }
            }
            if (count == 0) return LeiMeng.Core.I18n.T("没有可丢弃的管线库（大概本来就没建过）");
            return LeiMeng.Core.I18n.T("已丢弃 ") + count + LeiMeng.Core.I18n.T(" 份管线库（") + (bytes / (1024 * 1024)) + LeiMeng.Core.I18n.T(" MB），下次启动 darner 会从头建（约 1–2 分钟）");
        }
        catch (Exception ex) { return LeiMeng.Core.I18n.T("修复失败：") + ex.Message; }
    }

    public static string? CleanForeignSaves(AppConfig cfg)
    {
        try
        {
            var home = cfg.DarnerHome;
            if (string.IsNullOrWhiteSpace(home) || !Directory.Exists(home)) return null;
            var dataDir = Path.Combine(home, "data");
            if (!Directory.Exists(dataDir)) return null;

            int moved = 0;
            string? trash = null;
            foreach (var sav in Directory.GetDirectories(dataDir, "saves", SearchOption.AllDirectories))
            {
                foreach (var title in Directory.GetDirectories(sav))
                {
                    foreach (var cont in Directory.GetDirectories(title))
                    {
                        var name = Path.GetFileName(cont);
                        if (!IsForeignContainer(name)) continue;
                        try
                        {
                            trash ??= Path.Combine(AppPaths.BaseDir, "work", "save-junk-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
                            Directory.CreateDirectory(trash);
                            Directory.Move(cont, Path.Combine(trash, name));
                            moved++;
                        }
                        catch { /* 占用就下次再说 */ }
                    }
                }
            }
            if (moved == 0) return null;

            var msg = LeiMeng.Core.I18n.T("存档目录里有 ") + moved + LeiMeng.Core.I18n.T(" 个非 Xbox 层的存档容器（PS5 导入残留），已挪到 ") + trash + LeiMeng.Core.I18n.T(" —— 不移走游戏读档会报「无法加载」并且存不上");
            Logger.Warn(msg);
            return msg;
        }
        catch (Exception ex)
        {
            Logger.Warn(LeiMeng.Core.I18n.T("存档目录自检失败：") + ex.Message);
            return null;
        }
    }

    private static bool IsForeignContainer(string name)
    {
        if (name.StartsWith("PPSA", StringComparison.OrdinalIgnoreCase)) return true;
        foreach (var key in new[] { "sdimg", "sce_sdmemory", "SAVEDATA", "PS5" })
            if (name.Contains(key, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    /// <summary>最近几份 darner 日志里，最新一份含崩溃 / 坏库痕迹的时间；没有就 null。</summary>
    private static DateTime? BrokenAt(string dir)
    {
        if (!Directory.Exists(dir)) return null;
        var logs = Directory.GetFiles(dir, "darner-*.log");
        Array.Sort(logs, (a, b) => File.GetLastWriteTimeUtc(b).CompareTo(File.GetLastWriteTimeUtc(a)));
        int seen = 0;
        foreach (var log in logs)
        {
            if (seen++ >= LookBackLogs) break;
            string tail;
            try { tail = Tail(log, TailBytes); } catch { continue; }
            bool bad = tail.Contains("did not load it", StringComparison.Ordinal)
                       || tail.Contains("0x80070057", StringComparison.Ordinal)
                       || tail.Contains("device removed", StringComparison.Ordinal);
            if (bad) return File.GetLastWriteTimeUtc(log);
        }
        return null;
    }

    private static string Tail(string path, long bytes)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        long from = Math.Max(0, fs.Length - bytes);
        fs.Seek(from, SeekOrigin.Begin);
        using var reader = new StreamReader(fs, Encoding.UTF8);
        return reader.ReadToEnd();
    }
}
