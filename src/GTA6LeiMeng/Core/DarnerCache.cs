using System;
using System.IO;

namespace LeiMeng.Core;

/// <summary>
/// v1.29.5：Darner 层的管线 / 着色器缓存（默认 <DarnerHome>\cache，实测约 1.5 G）。
/// 与 LarpCache 同一套口径：能统计大小、能判断是否比 darner.exe 旧、能整目录删除。
/// </summary>
public static class DarnerCache
{
    public static string DirOf(AppConfig cfg)
    {
        var home = (cfg.DarnerHome ?? "").Trim();
        if (home.Length == 0 || home.IndexOf('\\') < 0) home = AppPaths.FallbackDir(@"E:\Darner-Data", "Darner-Data");
        return Path.Combine(home, "cache");
    }

    public static (long mb, DateTime newest, bool exists) Inspect(AppConfig cfg)
    {
        var dir = DirOf(cfg);
        if (!Directory.Exists(dir)) return (0, DateTime.MinValue, false);
        long bytes = 0;
        var newest = DateTime.MinValue;
        try
        {
            foreach (var f in new DirectoryInfo(dir).EnumerateFiles("*", SearchOption.AllDirectories))
            {
                bytes += f.Length;
                if (f.LastWriteTimeUtc > newest) newest = f.LastWriteTimeUtc;
            }
        }
        catch { }
        return (bytes / (1024 * 1024), newest, true);
    }

    /// <summary>cache 比 darner.exe 旧 ＝ 换过 Darner 版本或驱动，缓存里的旧 blob 会让画面出问题。</summary>
    public static bool IsStale(AppConfig cfg, out string detail)
    {
        var (mb, newest, exists) = Inspect(cfg);
        var exe = Path.Combine(cfg.DarnerDir ?? "", "darner.exe");
        if (!exists)
        {
            detail = LeiMeng.Core.I18n.T("缓存目录还不存在：") + DirOf(cfg);
            return false;
        }
        if (!File.Exists(exe))
        {
            detail = LeiMeng.Core.I18n.F("缓存 {0} MB · 找不到 darner.exe，无法比较新旧", (mb));
            return false;
        }
        var exeTime = File.GetLastWriteTimeUtc(exe);
        var stale = newest < exeTime;
        detail = stale
            ? LeiMeng.Core.I18n.F("缓存 {0} MB，比 darner.exe 旧（cache {1:yyyy-MM-dd HH:mm} < exe {2:yyyy-MM-dd HH:mm}）", (mb), (newest.ToLocalTime()), (exeTime.ToLocalTime()))
            : LeiMeng.Core.I18n.F("缓存 {0} MB，比 darner.exe 新（{1:yyyy-MM-dd HH:mm}）", (mb), (newest.ToLocalTime()));
        return stale;
    }

    public static (bool ok, string message) Clear(AppConfig cfg)
    {
        var dir = DirOf(cfg);
        if (!Directory.Exists(dir))
            return (true, LeiMeng.Core.I18n.T("缓存目录还不存在（") + dir + LeiMeng.Core.I18n.T("），不用清。"));
        var (mb, _, _) = Inspect(cfg);
        try
        {
            foreach (var f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
            {
                try { File.SetAttributes(f, FileAttributes.Normal); } catch { }
            }
            Directory.Delete(dir, true);
            return (true, LeiMeng.Core.I18n.F("已清空 Darner 管线缓存（释放约 {0} MB）· 下次启动会重新编译着色器，头几十秒可能卡顿，之后恢复正常", (mb)));
        }
        catch (Exception ex)
        {
            return (false, LeiMeng.Core.I18n.T("清空失败：") + ex.Message + LeiMeng.Core.I18n.T("（先关掉 Darner 再试）"));
        }
    }
}
