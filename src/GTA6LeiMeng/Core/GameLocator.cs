namespace LeiMeng.Core;

public static class GameLocator
{
    public const string KnownFolder = "GTA6.Xbox.v1.0.2.1-CYBERLEEK";

    public static bool LooksLikeGame(string? dir)
    {
        if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) return false;
        if (File.Exists(Path.Combine(dir, AppPaths.GameExeName))) return true;
        return File.Exists(Path.Combine(dir, "common.rpf")) && File.Exists(Path.Combine(dir, "data.rpf"));
    }

    /// <summary>先找固定名目录，再按盘符扫 GTA6* 目录。</summary>
    public static string Detect()
    {
        var cfg = AppConfig.Load();
        if (LooksLikeGame(cfg.GameDir)) return cfg.GameDir.TrimEnd('\\');

        var roots = new List<string>();
        foreach (var drive in DriveInfo.GetDrives())
        {
            try
            {
                if (!drive.IsReady) continue;
                if (drive.DriveType is DriveType.CDRom or DriveType.Removable or DriveType.NoRootDirectory) continue;
                roots.Add(drive.RootDirectory.FullName);
            }
            catch { }
        }

        // 1) 固定目录名
        foreach (var r in roots)
        {
            var candidate = Path.Combine(r, KnownFolder);
            if (LooksLikeGame(candidate)) return candidate;
        }

        // 2) 任意 GTA6* 目录
        foreach (var r in roots)
        {
            try
            {
                foreach (var d in Directory.EnumerateDirectories(r, "*GTA6*", SearchOption.TopDirectoryOnly))
                    if (LooksLikeGame(d)) return d;
            }
            catch { }
        }
        return "";
    }

    public static string Describe(string dir)
    {
        if (string.IsNullOrWhiteSpace(dir)) return LeiMeng.Core.I18n.T("未找到游戏目录");
        if (!Directory.Exists(dir)) return LeiMeng.Core.I18n.T("目录不存在");
        var exe = Path.Combine(dir, AppPaths.GameExeName);
        return File.Exists(exe) ? LeiMeng.Core.I18n.T("已识别 · 可执行文件就绪") : LeiMeng.Core.I18n.T("目录存在 · 缺少可执行文件");
    }
}
