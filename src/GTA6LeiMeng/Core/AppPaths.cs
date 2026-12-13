using System.Reflection;

namespace LeiMeng.Core;

/// <summary>启动器固定的本地路径约定。</summary>
public static class AppPaths
{
    public static string BaseDir => AppContext.BaseDirectory.TrimEnd('\\');

    public static string ConfigFile => Path.Combine(BaseDir, "launcher.config.json");
    public static string LogDir => Path.Combine(BaseDir, "logs");
    public static string LogFile => Path.Combine(LogDir, "launcher.log");

    public static string ModsDir => Path.Combine(BaseDir, "MODS");
    public static string BackupDir => Path.Combine(ModsDir, "_backup");
    public static string StateDir => Path.Combine(ModsDir, "_state");
    public static string StateFile => Path.Combine(StateDir, "state.json");

    public static string FoxhoundLocalDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "foxhound");

    public static string FoxhoundIni => Path.Combine(FoxhoundLocalDir, "launcher.ini");
    public static string FoxhoundProfiles => Path.Combine(FoxhoundLocalDir, "profiles");

    public static string GameExeName => "game_scarlett_master.exe";

    /// <summary>
    /// v1.34.7（玩家反馈 m38022：层更新报「下载失败」）：更新包下到哪。
    /// 安装目录可能写不进去 —— 放在 Program Files、OneDrive 同步的桌面、或压缩包解出来的只读目录，
    /// 这时下载会在建文件那一步失败，界面却只报一句「下载失败」，玩家只能自己去下。
    /// 先试 &lt;安装目录&gt;\updates，写测试文件失败就退到 %TEMP%\GTA6LeiMeng\updates。
    /// </summary>
    public static string DownloadDir()
    {
        var local = Path.Combine(BaseDir, "updates");
        var temp = Path.Combine(Path.GetTempPath(), "GTA6LeiMeng", "updates");
        foreach (var d in new[] { local, temp })
        {
            try
            {
                Directory.CreateDirectory(d);
                var probe = Path.Combine(d, ".writable");
                File.WriteAllText(probe, "1");
                File.Delete(probe);
                return d;
            }
            catch { }
        }
        return local;
    }

    public static string LauncherVersion
    {
        get
        {
            var v = Assembly.GetExecutingAssembly().GetName().Version;
            return v == null ? "1.0.0" : $"{v.Major}.{v.Minor}.{v.Build}";
        }
    }

    /// <summary>v1.34.17（玩家反馈：本机没有 E 盘）：层的默认安装目录。
    /// 以前默认写死 E:\Vodka / E:\Larp，单盘机器上「立即更新」和「用本地包」全都写成失败。
    /// 现在跟 InstallGuard 的改装目标一致：启动器目录\layers\名字。</summary>
    public static string LayerDir(string name) => Path.Combine(BaseDir, "layers", name);

    /// <summary>v1.34.17：旧默认目录还在就用旧目录（老玩家 E:\Kerosene 这种），否则用 启动器目录\layers\名字。
    /// 以前默认写死 E 盘，单盘机器一装/一更新就写不进去。</summary>
    public static string FallbackDir(string legacy, string folder)
    {
        try { if (DriveOk(legacy) && Directory.Exists(legacy)) return legacy; } catch { }
        return LayerDir(folder);
    }

    /// <summary>v1.34.17：路径所在的盘还在不在。取不到盘符（相对路径）时当可用，交给 FixDrivePaths 处理。</summary>
    public static bool DriveOk(string? path)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path)) return false;
            var root = Path.GetPathRoot(path);
            if (string.IsNullOrEmpty(root) || root.Length < 2) return true;
            return Directory.Exists(root);
        }
        catch { return true; }
    }

    public static void EnsureDirs()
    {
        Directory.CreateDirectory(LogDir);
        Directory.CreateDirectory(ModsDir);
        Directory.CreateDirectory(BackupDir);
        Directory.CreateDirectory(StateDir);
        foreach (var sub in new[] { "characters_male", "characters_female", "characters_both", "vehicles" })
            Directory.CreateDirectory(Path.Combine(ModsDir, sub));
    }
}
