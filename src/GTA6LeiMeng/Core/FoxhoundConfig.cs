using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace LeiMeng.Core;

/// <summary>与 Foxhound 启动器共用的 launcher.ini（%LOCALAPPDATA%\foxhound\launcher.ini）。</summary>
public sealed class FoxhoundSettings
{
    public string GameExe = "";
    public string StreamlineDir = "";
    public string FidelityFxDir = "";
    public string CacheDir = "";
    public string Resolution = "1080";
    public string Dlss = "ultraperformance";
    public string FrameGen = "0";
    public string Fps = "title";
    public string Textures = "auto";
    public string Vram = "auto";
    public string Water = "light";
    public string Ambient = "0.8";
    public string Extra = "";

    public string IniPath => AppPaths.FoxhoundIni;

    public static FoxhoundSettings Load()
    {
        var s = new FoxhoundSettings();
        var ini = IniFile.Load(s.IniPath);
        s.GameExe = Fix(ini.Get("game_exe", s.GameExe));
        s.StreamlineDir = Fix(ini.Get("streamline_dir", s.StreamlineDir));
        s.FidelityFxDir = Fix(ini.Get("fidelityfx_dir", ""));
        s.CacheDir = Fix(ini.Get("cache_dir", s.CacheDir));
        s.Resolution = ini.Get("resolution", s.Resolution);
        s.Dlss = ini.Get("dlss", s.Dlss);
        s.FrameGen = ini.Get("framegen", s.FrameGen);
        s.Fps = ini.Get("fps", s.Fps);
        s.Textures = ini.Get("textures", s.Textures);
        s.Vram = ini.Get("vram", s.Vram);
        s.Water = ini.Get("water", s.Water);
        s.Ambient = ini.Get("ambient", s.Ambient);
        s.Extra = ini.Get("extra", "");
        return s;
    }

    /// <summary>v1.14.0：Foxhound 自己会把 launcher.ini 的 game_dir 写成「E:GTA6.Xbox…」（反斜杠丢了一个），
    /// 下次启动它以为没设目录 → 又弹「欢迎 / 浏览游戏目录」。启动器在拉起 Foxhound.exe 之前把这一行写成真实路径，
    /// 就能一直跳过 Welcome，直接停在主界面等着被点「开始游戏」。</summary>
    public static void EnsureGameDir(string gameDir)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(gameDir) || !Directory.Exists(gameDir)) return;
            var want = Path.GetFullPath(gameDir).TrimEnd((char)92);
            var ini = IniFile.Load(AppPaths.FoxhoundIni);
            var cur = Fix(ini.Get("game_dir", ""));
            if (string.Equals(cur.TrimEnd((char)92), want, StringComparison.OrdinalIgnoreCase)) return;
            // v1.14.0：Foxhound 读 ini 时把「单反斜杠」当转义符，E:\GTA6… 会被截断成 "E:" —— 必须写成双反斜杠
            ini.Set("game_dir", Esc(want));
            ini.Set("game_exe", Esc(Path.Combine(want, AppPaths.GameExeName)));
            ini.Save(AppPaths.FoxhoundIni);
            Logger.Info(LeiMeng.Core.I18n.T("[Foxhound] launcher.ini 的游戏目录修正为 ") + want + LeiMeng.Core.I18n.T("（原值：") + cur + "）");
        }
        catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("[Foxhound] 修正 launcher.ini 游戏目录失败：") + ex.Message); }
    }

    public void Save()
    {
        var ini = IniFile.Load(IniPath);
        ini.Set("game_exe", Esc(GameExe));
        ini.Set("streamline_dir", Esc(StreamlineDir));
        if (!string.IsNullOrWhiteSpace(FidelityFxDir)) ini.Set("fidelityfx_dir", Esc(FidelityFxDir));
        ini.Set("cache_dir", Esc(CacheDir));
        ini.Set("resolution", Resolution);
        ini.Set("dlss", Dlss);
        ini.Set("framegen", FrameGen);
        ini.Set("fps", Fps);
        ini.Set("textures", Textures);
        ini.Set("vram", Vram);
        ini.Set("water", Water);
        ini.Set("ambient", Ambient);
        ini.Set("extra", Extra);
        ini.Set("recommended_asked", "1");
        ini.Save(IniPath);
    }

    /// <summary>v1.14.0：写回 launcher.ini 前把单反斜杠双写 —— Foxhound 把单反斜杠当转义，路径会被截断成盘符。</summary>
    private static string Esc(string? v)
    {
        if (string.IsNullOrEmpty(v)) return "";
        var one = new string((char)92, 1);
        var two = new string((char)92, 2);
        return v.Replace(one, two);
    }

    /// <summary>launcher.ini 里的路径是双反斜杠写法（E:\\Foxhound\\cache），显示与使用前归一化成单反斜杠。</summary>
    private static string Fix(string? v)
    {
        if (string.IsNullOrEmpty(v)) return "";
        var s = v.Trim();
        if (s.Length >= 2 && s[0] == '"' && s[s.Length - 1] == '"') s = s.Substring(1, s.Length - 2);
        var one = new string((char)92, 1);
        var two = new string((char)92, 2);
        while (s.Contains(two)) s = s.Replace(two, one);
        return s;
    }

    /// <summary>
    /// launcher.ini 的路径被其它工具写坏（反斜杠丢失，如 E:Foxhoundcache）时按本机目录修正。
    /// 返回是否发生了修正。
    /// </summary>
    public bool Repair(AppConfig cfg)
    {
        bool changed = false;
        var game = cfg.ResolvedGameDir();
        if (!string.IsNullOrWhiteSpace(game))
        {
            var exe = Path.Combine(game, AppPaths.GameExeName);
            if (string.IsNullOrWhiteSpace(GameExe) || !GameExe.Contains((char)92) || !File.Exists(GameExe))
            {
                if (File.Exists(exe)) { GameExe = exe; changed = true; }
            }
        }
        if (string.IsNullOrWhiteSpace(StreamlineDir) || !StreamlineDir.Contains((char)92))
        {
            StreamlineDir = Path.Combine(cfg.FoxhoundDir, "streamline");
            changed = true;
        }
        // v1.7.2：E:Foxhound 是 Foxhound 源码仓库（有 Cargo.toml / .victory-root），
        // victory.exe 会拒绝把游戏衍生数据写进源码树（asset-policy），所以缓存必须放到仓库外。
        if (string.IsNullOrWhiteSpace(CacheDir) || !CacheDir.Contains((char)92) || InsideRepo(cfg, CacheDir))
        {
            CacheDir = SafeCacheDir(cfg);
            changed = true;
        }
        if (!string.IsNullOrWhiteSpace(FidelityFxDir) && !FidelityFxDir.Contains((char)92))
        {
            FidelityFxDir = "";
            changed = true;
        }
        return changed;
    }

    /// <summary>Foxhound 目录是不是它自己的源码仓库（有 Cargo.toml 或 .victory-root）。</summary>
    public static bool IsSourceTree(AppConfig cfg)
    {
        try
        {
            return File.Exists(Path.Combine(cfg.FoxhoundDir, "Cargo.toml"))
                || File.Exists(Path.Combine(cfg.FoxhoundDir, ".victory-root"));
        }
        catch { return false; }
    }

    /// <summary>缓存目录：源码树里就用同级 Foxhound-Data\cache，否则仍用 FoxhoundDir\cache。</summary>
    public static string SafeCacheDir(AppConfig cfg)
    {
        if (!IsSourceTree(cfg)) return Path.Combine(cfg.FoxhoundDir, "cache");
        var parent = Path.GetDirectoryName(cfg.FoxhoundDir.TrimEnd((char)92)) ?? cfg.FoxhoundDir;
        return Path.Combine(parent, "Foxhound-Data", "cache");
    }

    /// <summary>给定路径是否落在 Foxhound 源码树内（会被 victory.exe 拒绝）。</summary>
    public static bool InsideRepo(AppConfig cfg, string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !IsSourceTree(cfg)) return false;
        var root = cfg.FoxhoundDir.TrimEnd((char)92);
        return path.TrimEnd((char)92).StartsWith(root, StringComparison.OrdinalIgnoreCase);
    }

    public void ApplyRecommend(AppConfig cfg)
    {
        var game = cfg.ResolvedGameDir();
        if (!string.IsNullOrWhiteSpace(game))
            GameExe = Path.Combine(game, AppPaths.GameExeName);
        if (string.IsNullOrWhiteSpace(StreamlineDir))
            StreamlineDir = Path.Combine(cfg.FoxhoundDir, "streamline");
        if (string.IsNullOrWhiteSpace(CacheDir) || InsideRepo(cfg, CacheDir))
            CacheDir = SafeCacheDir(cfg);
        Resolution = "1080";
        Dlss = "ultraperformance";
        FrameGen = "0";
        Fps = "title";
        Textures = "auto";
        Vram = "auto";
        Water = "light";
        Ambient = "0.8";
    }

    public static string ProfileStatus()
    {
        try
        {
            if (!Directory.Exists(AppPaths.FoxhoundProfiles)) return LeiMeng.Core.I18n.T("未安装");
            var dirs = Directory.GetDirectories(AppPaths.FoxhoundProfiles)
                .Where(d => File.Exists(Path.Combine(d, "profile.toml"))).ToList();
            return dirs.Count == 0 ? LeiMeng.Core.I18n.T("未安装") : $"loaded ({dirs.Count})";
        }
        catch { return LeiMeng.Core.I18n.T("未知"); }
    }

    public static List<string> InstalledProfiles()
    {
        var list = new List<string>();
        try
        {
            if (!Directory.Exists(AppPaths.FoxhoundProfiles)) return list;
            foreach (var d in Directory.GetDirectories(AppPaths.FoxhoundProfiles))
                if (File.Exists(Path.Combine(d, "profile.toml"))) list.Add(d);
        }
        catch { }
        return list;
    }

    /// <summary>把选中目录/文件里的 profile 装到 profiles\&lt;blake3&gt;（目录名取 profile.toml 的 blake3）。</summary>
    public static (bool ok, string message) InstallProfile(string selectedPath)
    {
        try
        {
            string toml;
            string folder;
            if (File.Exists(selectedPath) && selectedPath.EndsWith(".toml", StringComparison.OrdinalIgnoreCase))
            {
                toml = selectedPath;
                folder = Path.GetDirectoryName(selectedPath)!;
            }
            else if (Directory.Exists(selectedPath))
            {
                toml = Directory.GetFiles(selectedPath, "profile.toml").FirstOrDefault() ?? "";
                folder = selectedPath;
            }
            else return (false, LeiMeng.Core.I18n.T("请选择 profile.toml 或它所在的文件夹"));

            if (toml == "") return (false, LeiMeng.Core.I18n.T("目录里没有 profile.toml"));

            var text = File.ReadAllText(toml);
            var m = Regex.Match(text, "blake3\\s*=\\s*\"([0-9a-fA-F]{16,})\"");
            var key = m.Success ? m.Groups[1].Value.ToLowerInvariant() : Path.GetFileName(folder);
            var dest = Path.Combine(AppPaths.FoxhoundProfiles, key);
            Directory.CreateDirectory(dest);
            File.Copy(toml, Path.Combine(dest, "profile.toml"), true);

            var tables = Path.Combine(folder, "bcpack-tables.bin");
            if (File.Exists(tables)) File.Copy(tables, Path.Combine(dest, "bcpack-tables.bin"), true);

            return (true, LeiMeng.Core.I18n.F("已安装 title profile：{0}", (key)) + (File.Exists(tables) ? "" : LeiMeng.Core.I18n.T("（缺少 bcpack-tables.bin）")));
        }
        catch (Exception ex)
        {
            return (false, LeiMeng.Core.I18n.T("安装 profile 失败：") + ex.Message);
        }
    }

    public static void ClearCache(string cacheDir)
    {
        if (string.IsNullOrWhiteSpace(cacheDir) || !Directory.Exists(cacheDir)) return;
        foreach (var f in Directory.GetFiles(cacheDir, "*", SearchOption.AllDirectories))
        {
            try { File.Delete(f); } catch { }
        }
        foreach (var d in Directory.GetDirectories(cacheDir, "*", SearchOption.AllDirectories).OrderByDescending(x => x.Length))
        {
            try { if (!Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d); } catch { }
        }
    }
}
