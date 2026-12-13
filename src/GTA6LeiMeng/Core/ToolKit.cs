using System.IO.Compression;
using System.Text.Json;

namespace LeiMeng.Core;

/// <summary>v1.33.3：一个外部工具（Kerosene / Menyoo）在某个兼容层上的一个部署点。</summary>
public sealed class ToolTarget
{
    public string Layer { get; set; } = "";
    public string Icon { get; set; } = "spark";
    /// <summary>部署根：Kerosene 是这一层的 mods 目录，Menyoo 是 runner 的 exe 目录。</summary>
    public string Dir { get; set; } = "";
    /// <summary>额外的单文件目标（Kerosene 在 larp 上还要 bin\\xinput1_4.dll）。</summary>
    public string Extra { get; set; } = "";
    public string Hotkey { get; set; } = "";
    public string Note { get; set; } = "";

    /// <summary>这一层装了吗（Dir 的父级存在就算层在位）。</summary>
    public bool Ready => Directory.Exists(Dir) || (Dir.Length > 0 && Directory.Exists(Path.GetDirectoryName(Dir) ?? ""));
}

public sealed class ToolBackup
{
    public string Version { get; set; } = "";
    public string Time { get; set; } = "";
    public string Dir { get; set; } = "";
    public List<string> Layers { get; set; } = new();
}

/// <summary>一个工具在本机的落盘状态（tools.json）。</summary>
public sealed class ToolState
{
    public string Version { get; set; } = "";
    public List<string> Layers { get; set; } = new();
    public List<ToolBackup> Backups { get; set; } = new();
}

public static class ToolStore
{
    public static string StoreFile => Path.Combine(AppPaths.BaseDir, "tools.json");

    private static readonly JsonSerializerOptions Opts = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private static Dictionary<string, ToolState> LoadAll()
    {
        try
        {
            if (!File.Exists(StoreFile)) return new Dictionary<string, ToolState>(StringComparer.OrdinalIgnoreCase);
            var d = JsonSerializer.Deserialize<Dictionary<string, ToolState>>(File.ReadAllText(StoreFile), Opts);
            return d ?? new Dictionary<string, ToolState>(StringComparer.OrdinalIgnoreCase);
        }
        catch (Exception ex)
        {
            Logger.Warn(LeiMeng.Core.I18n.T("读取 tools.json 失败：") + ex.Message);
            return new Dictionary<string, ToolState>(StringComparer.OrdinalIgnoreCase);
        }
    }

    public static ToolState Get(string id)
    {
        var all = LoadAll();
        return all.TryGetValue(id, out var st) ? st : new ToolState();
    }

    public static void Save(string id, ToolState state)
    {
        try
        {
            var all = LoadAll();
            all[id] = state;
            File.WriteAllText(StoreFile, JsonSerializer.Serialize(all, Opts));
        }
        catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("保存 tools.json 失败：") + ex.Message); }
    }
}

/// <summary>
/// v1.33.3：Kerosene / Menyoo 这类「装在兼容层旁边」的工具。
/// 一层一个开关（装了 = 这一层的 runner 会加载它），更新走各自的 GitHub 发布页。
/// </summary>
public abstract class ToolBase
{
    public abstract string Id { get; }
    public abstract string Title { get; }
    public abstract string Repo { get; }
    /// <summary>本机留存目录（放各版本解压包与备份）。</summary>
    public abstract string Home { get; }

    // v1.33.8：用户在「安装位置」里改过的包目录（用户 m33409 第 3 条）；空 = 用默认 Home。
    private string _homeOverride = "";

    /// <summary>实际生效的包目录：改过安装位置就用新的。</summary>
    /// <summary>v1.34.17：工具的默认包目录。老玩家机器上原来的位置（E:\Kerosene 这种）还在就沿用，
    /// 没有、或者本机根本没有 E 盘，就用 启动器目录\tools\名字 —— 以前写死 E 盘，单盘机器一装就失败。</summary>
    protected static string LegacyHome(string legacy, string folder) => AppPaths.FallbackDir(legacy, folder);

    public string HomePath => _homeOverride.Length > 0 ? _homeOverride : Home;

    /// <summary>用之前先调一次，把配置里保存的安装位置装进来。</summary>
    public string ResolveHome(AppConfig cfg)
    {
        var v = cfg.ToolHomes != null && cfg.ToolHomes.TryGetValue(Id, out var d) ? d : "";
        _homeOverride = string.IsNullOrWhiteSpace(v) ? "" : v;
        return HomePath;
    }
    /// <summary>包内变体目录名；单包工具返回一个空串。</summary>
    public abstract string[] Variants { get; }
    public abstract string VariantOf(ToolTarget t);
    public abstract List<ToolTarget> Targets(AppConfig cfg);
    public abstract bool IsOn(ToolTarget t);
    public abstract (bool ok, string msg) InstallTo(ToolTarget t, string pkgDir);
    public abstract (bool ok, string msg) Uninstall(ToolTarget t);

    /// <summary>v1.33.5：内嵌离线包目录（有就先用，联网只补没有的）。</summary>
    protected virtual string OfflineVariant(string variant) => "";

    /// <summary>v1.33.3-hotfix：层行显示的热键以磁盘上的实际配置为准（用户可能在游戏里改过）。</summary>
    public virtual string HotkeyOf(ToolTarget t) => t.Hotkey;

    /// <summary>VK 数字 → 按键名（Menyoo 的 open_key 两种写法都认：118 或 F7）。</summary>
    protected static string VkName(string raw)
    {
        var s = (raw ?? "").Trim();
        if (!int.TryParse(s, out int vk)) return s;
        if (vk >= 112 && vk <= 123) return "F" + (vk - 111);
        return vk switch
        {
            45 => "Insert",
            46 => "Del",
            36 => "Home",
            35 => "End",
            33 => "PgUp",
            34 => "PgDn",
            _ => "VK" + vk
        };
    }

    /// <summary>从 ini 里取一个键值（找不到返回空）。</summary>
    protected static string IniValue(string file, string key)
    {
        try
        {
            if (!File.Exists(file)) return "";
            foreach (var line in File.ReadAllLines(file))
            {
                var s = line.Trim();
                if (s.Length == 0 || s[0] == ';' || s[0] == '#' || s[0] == '[') continue;
                int i = s.IndexOf('=');
                if (i <= 0) continue;
                if (!string.Equals(s.Substring(0, i).Trim(), key, StringComparison.OrdinalIgnoreCase)) continue;
                return s.Substring(i + 1).Trim();
            }
        }
        catch { }
        return "";
    }

    /// <summary>已装的这一层清单（以实际文件为准，tools.json 只用来记版本）。</summary>
    public List<string> OnLayers(AppConfig cfg) => Targets(cfg).Where(IsOn).Select(t => t.Layer).ToList();

    public string InstalledVersion => ToolStore.Get(Id).Version;

    /// <summary>这一层记录的版本（没装就是空）。</summary>
    public string VersionOf(AppConfig cfg, ToolTarget t)
    {
        if (!IsOn(t)) return "";
        var st = ToolStore.Get(Id);
        return string.IsNullOrWhiteSpace(st.Version) ? "" : st.Version;
    }

    /// <summary>找本地解压包目录：Home\v*\{variant}，tag 三种写法都试。</summary>
    public string PkgDir(string tag, string variant)
    {
        if (string.IsNullOrWhiteSpace(tag)) return "";
        var names = new List<string> { tag };
        if (!tag.StartsWith("v", StringComparison.OrdinalIgnoreCase)) names.Add("v" + tag);
        else names.Add(tag.Substring(1));
        foreach (var n in names)
        {
            var p = Path.Combine(HomePath, n);
            if (variant.Length > 0) p = Path.Combine(p, variant);
            if (HasFiles(p)) return p;
        }
        return "";
    }

    /// <summary>目录存在且里面真有文件（递归）。空壳目录说明上次下载/解压断在半路，不算有包。</summary>
    private static bool HasFiles(string dir)
    {
        try
        {
            return Directory.Exists(dir)
                && Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).Any();
        }
        catch { return false; }
    }

    /// <summary>Home 下最新的一个版本目录名（拿不到发布信息时的兜底）。</summary>
    public string LatestLocalTag()
    {
        try
        {
            if (!Directory.Exists(HomePath)) return "";
            return Directory.GetDirectories(HomePath)
                .Select(Path.GetFileName)
                .Where(n => !string.IsNullOrEmpty(n) && n!.StartsWith("v", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(n => n, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault() ?? "";
        }
        catch { return ""; }
    }

    /// <summary>确保本机有这一版的解压包；没有就从发布页下。progress 回报下载比例（0–1）。</summary>
    public async Task<(bool ok, string msg)> FetchAsync(string tag, IProgress<double>? progress = null, CancellationToken ct = default)
    {
        var need = Variants.Where(v => PkgDir(tag, v).Length == 0).ToList();
        if (need.Count == 0) return (true, "");

        // v1.33.5：先凭随 exe 分发的离线包补齐，补不上的才联网
        var home = Path.Combine(HomePath, tag);
        foreach (var v in need.ToList())
        {
            var off = OfflineVariant(v);
            if (off.Length == 0) continue;
            try
            {
                CopyDir(off, v.Length > 0 ? Path.Combine(home, v) : home);
                need.Remove(v);
                Logger.Ok(LeiMeng.Core.I18n.F("{0}：用内置离线文件补齐 {1}（{2}）", Id, v.Length > 0 ? v : "默认", tag));
            }
            catch (Exception ex) { Logger.Warn("离线补包失败：" + ex.Message); }
        }
        if (need.Count == 0) return (true, "");

        var (list, err) = await GitHubService.GetReleasesAsync(Repo, 30, ct);
        var rel = list.FirstOrDefault(r => string.Equals(r.Tag, tag, StringComparison.OrdinalIgnoreCase));
        if (rel == null) return (false, err.Length > 0 ? err : LeiMeng.Core.I18n.T("发布页里没有这一版：") + tag);
        if (rel.Assets.Count == 0)
        {
            var full = await GitHubService.GetReleaseByTagAsync(Repo, rel.Tag, ct);
            if (full != null) rel = full;
        }
        if (rel.Assets.Count == 0) return (false, LeiMeng.Core.I18n.T("这一版没有附件"));

        // v1.33.6：以前这里先建目录，下载一失败就留下空壳，下次被当成「已下载」——
        // Menyoo 的 v3.5.0 空目录就是这么来的，点更新一路「成功」但包里什么都没有。
        var dest = Path.Combine(HomePath, rel.Tag);
        int got = 0;
        foreach (var a in rel.Assets.Where(a => a.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)))
        {
            var variant = Variants.FirstOrDefault(v => v.Length > 0 && a.Name.Contains(v, StringComparison.OrdinalIgnoreCase)) ?? (Variants.Length == 1 ? Variants[0] : "");
            if (variant.Length > 0 && need.Contains(variant) == false && PkgDir(rel.Tag, variant).Length > 0) continue;
            var zip = Path.Combine(AppPaths.BaseDir, "cache", rel.Tag + "-" + a.Name);
            Directory.CreateDirectory(Path.GetDirectoryName(zip)!);
            var (ok, derr) = await GitHubService.DownloadAsync(a.Url, zip, progress, ct);
            if (!ok)
            {
                // v1.33.5：以前只往弹框写一行，日志里什么都留不下，排查全靠猜
                Logger.Warn(Id + "：" + a.Name + " 下载失败（" + derr + "）");
                return (false, LeiMeng.Core.I18n.T("下载失败：") + derr);
            }
            var target = variant.Length > 0 ? Path.Combine(dest, variant) : dest;
            try
            {
                Directory.CreateDirectory(target);
                var work = Path.Combine(dest, "_unpack-" + Guid.NewGuid().ToString("N").Substring(0, 6));
                Directory.CreateDirectory(work);
                ZipFile.ExtractToDirectory(zip, work, true);
                var subs = Directory.GetDirectories(work);
                var root = (subs.Length == 1 && Directory.GetFiles(work).Length == 0) ? subs[0] : work;
                CopyDir(root, target);
                try { Directory.Delete(work, true); } catch { }
                got++;
            }
            catch (Exception ex)
            {
                Logger.Warn("解压失败：" + a.Name + " · " + ex.Message);
                return (false, LeiMeng.Core.I18n.T("解压失败：") + ex.Message);
            }
        }
        Logger.Ok($"{Id}：已下载 {rel.Tag}（{got} 个包）到 {dest}");
        return (got > 0, got > 0 ? rel.Tag : LeiMeng.Core.I18n.T("发布页里没有可用的 zip 附件"));
    }

    /// <summary>把当前已部署的文件备份一份（更新 / 卸载前调用）。</summary>
    public ToolBackup Backup(AppConfig cfg, string reason)
    {
        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        var ver = string.IsNullOrWhiteSpace(InstalledVersion) ? "unknown" : InstalledVersion;
        var dir = Path.Combine(HomePath, "_backup", ver + "-" + stamp);
        var layers = new List<string>();
        try
        {
            foreach (var t in Targets(cfg).Where(IsOn))
            {
                CopyDir(t.Dir, Path.Combine(dir, t.Layer));
                layers.Add(t.Layer);
            }
            var st = ToolStore.Get(Id);
            st.Backups.Insert(0, new ToolBackup { Version = ver, Time = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), Dir = dir, Layers = layers });
            while (st.Backups.Count > 8) st.Backups.RemoveAt(st.Backups.Count - 1);
            ToolStore.Save(Id, st);
            Logger.Info($"{Id}：备份 {layers.Count} 层到 {dir}（{reason}）");
        }
        catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("备份失败：") + ex.Message); }
        return new ToolBackup { Version = ver, Time = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), Dir = dir, Layers = layers };
    }

    /// <summary>v1.33.3-hotfix：安装包里的默认配置不该盖掉用户改过的设置（Menyoo 的热键、Kerosene 的语言都在这儿）。</summary>
    protected static Dictionary<string, byte[]> KeepFiles(string dir, params string[] names)
    {
        var keep = new Dictionary<string, byte[]>();
        foreach (var n in names)
        {
            var p = Path.Combine(dir, n);
            if (!File.Exists(p)) continue;
            try { keep[n] = File.ReadAllBytes(p); } catch { }
        }
        return keep;
    }

    /// <summary>把 ini 里的一个键改成指定值（没有就追加）。</summary>
    protected static void SetIniValue(string file, string key, string value)
    {
        try
        {
            if (!File.Exists(file)) return;
            var lines = File.ReadAllLines(file).ToList();
            bool hit = false;
            for (int i = 0; i < lines.Count; i++)
            {
                var s = lines[i].Trim();
                if (s.Length == 0 || s[0] == ';' || s[0] == '#' || s[0] == '[') continue;
                int e = s.IndexOf('=');
                if (e <= 0) continue;
                if (!string.Equals(s.Substring(0, e).Trim(), key, StringComparison.OrdinalIgnoreCase)) continue;
                lines[i] = key + " = " + value;
                hit = true;
                break;
            }
            if (!hit) lines.Add(key + " = " + value);
            File.WriteAllLines(file, lines.ToArray());
        }
        catch { }
    }

    protected static void RestoreFiles(string dir, Dictionary<string, byte[]> keep)
    {
        foreach (var kv in keep)
        {
            try { File.WriteAllBytes(Path.Combine(dir, kv.Key), kv.Value); } catch { }
        }
    }

    public static void CopyDir(string src, string dst)
    {
        if (!Directory.Exists(src)) return;
        Directory.CreateDirectory(dst);
        foreach (var f in Directory.GetFiles(src, "*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(src, f);
            var d = Path.Combine(dst, rel);
            var p = Path.GetDirectoryName(d);
            if (!string.IsNullOrEmpty(p)) Directory.CreateDirectory(p);
            File.Copy(f, d, true);
        }
    }
}

/// <summary>Kerosene 修改菜单：解析器放各层 mods 目录，larp 额外要 bin\\xinput1_4.dll。</summary>
public sealed class KeroseneTool : ToolBase
{
    public override string Id => "kerosene";
    public override string Title => LeiMeng.Core.I18n.T("Kerosene 修改器");
    public override string Repo => "ACDevkit/Kerosene";
    public override string Home => LegacyHome(@"E:\Kerosene", "Kerosene");
    public override string[] Variants => new[] { "victory-darner", "larp" };
    // v1.33.12：vodka 是 larp 的同源分支，同样用 larp 那份包（带 xinput 转发的那套）
    public override string VariantOf(ToolTarget t) =>
        t.Layer is "larp" or "vodka" ? "larp" : "victory-darner";

    public override List<ToolTarget> Targets(AppConfig cfg) => new()
    {
// v1.33.8（用户 m35032）：Vodka 层的雷萌桥菜单占了 F3，Kerosene 让到 F4
        new ToolTarget { Layer = "vodka", Icon = "spark", Hotkey = "F4",
            Dir = Path.Combine(cfg.VodkaDir, "mods"),
            Note = LeiMeng.Core.I18n.T("Vodka 自己在启动时加载 vodka.exe 旁的 mods\\（不需要 xinput 转发）") },
        // v1.33.8（用户 m34670）：larp 的雷萌桥菜单占了 F4，Kerosene 回到 auto 的落点 F5
        new ToolTarget { Layer = "larp", Icon = "spark", Hotkey = "F5",
            Dir = Path.Combine(cfg.LarpDir, "mods"),
            Extra = Path.Combine(cfg.LarpDir, "bin", "xinput1_4.dll"),
            Note = LeiMeng.Core.I18n.T("LarpCity 走 bin\\xinput1_4.dll 转发手柄再加载 mods") },
        new ToolTarget { Layer = "Darner", Icon = "spark", Hotkey = "F6",
            Dir = Path.Combine(cfg.DarnerHome, "mods") },
        new ToolTarget { Layer = "Foxhound", Icon = "chip", Hotkey = "F7",
            Dir = Path.Combine(cfg.VictoryHome, "mods"),
            Note = LeiMeng.Core.I18n.T("foxhound 读 VIctory 家目录，与 VIctory 共用这一份") },
        new ToolTarget { Layer = "ReVIctory", Icon = "spark", Hotkey = "F7",
            Dir = Path.Combine(cfg.RevictoryHome, "mods") },

    };

    /// <summary>v1.33.5：两个变体都随 exe 分发，装的时候不用联网。</summary>
    protected override string OfflineVariant(string variant) =>
        variant.Equals("larp", StringComparison.OrdinalIgnoreCase) ? OfflinePack.KeroseneDir(true) : OfflinePack.KeroseneDir(false);

    /// <summary>菜单热键读 mods\Kerosene\settings.ini 的 menu_key；auto 表示插件自己按层挑，回落默认。</summary>
    public override string HotkeyOf(ToolTarget t)
    {
        var v = IniValue(Path.Combine(t.Dir, "Kerosene", "settings.ini"), "menu_key");
        if (v.Length == 0 || v.Equals("auto", StringComparison.OrdinalIgnoreCase)) return t.Hotkey;
        return VkName(v);
    }

    /// <summary>v1.33.8（用户 m34400 / m34480）：Kerosene 的 menu_key=auto 会按层避开模拟器自己占用的键，
    /// 落点不一定是界面上写的那个。启动层之前把 auto 落成具体键；装 / 更新 Kerosene 会把 settings.ini
    /// 覆盖回 auto，所以每次启动都校一遍（手改成别的键则尊重手改，不动）。
    /// v1.33.8（用户 m35032）：两层的雷萌桥菜单都落 F3（宿主 dll 读 LEIMENG_MENU_KEY，启动器设 F3）。
    /// Vodka：Kerosene 让到 F4（auto 在 Vodka 上会避开 F5-F10）。
    /// Larp：Kerosene 回 auto 的落点 F5。</summary>
    public static string EnsureVodkaMenuKey(AppConfig cfg) =>
        EnsureMenuKey(string.IsNullOrWhiteSpace(cfg.VodkaDir) ? cfg.VodkaHome : cfg.VodkaDir, "F4", "Vodka", "F3");

    public static string EnsureLarpMenuKey(AppConfig cfg) =>
        EnsureMenuKey(string.IsNullOrWhiteSpace(cfg.LarpDir) ? cfg.LarpHome : cfg.LarpDir, "F5", "LarpCity", "F3");

    private static string EnsureMenuKey(string dir, string key, string layer, params string[] stale)
    {
        if (string.IsNullOrWhiteSpace(dir)) return "";
        var ini = Path.Combine(dir, "mods", "Kerosene", "settings.ini");
        if (!File.Exists(ini)) return "";
        string text;
        try { text = File.ReadAllText(ini); } catch { return ""; }
        var nl = text.Contains("\r\n") ? "\r\n" : "\n";
        var lines = text.Replace("\r\n", "\n").Split('\n').ToList();
        var i = lines.FindIndex(l => l.TrimStart().StartsWith("menu_key=", StringComparison.OrdinalIgnoreCase));
        if (i < 0) return "";
        var val = lines[i].Substring(lines[i].IndexOf('=') + 1).Trim();
        // 上一版我们写进去的旧值（stale）也一并纠正；玩家手改成别的键则尊重
        if (val.Length > 0 && !val.Equals("auto", StringComparison.OrdinalIgnoreCase) && !stale.Any(s => val.Equals(s, StringComparison.OrdinalIgnoreCase))) return "";
        lines[i] = "menu_key=" + key;
        try { File.WriteAllText(ini, string.Join(nl, lines)); } catch { return ""; }
        return "Kerosene（" + layer + " 层）的菜单键原来是 " + (val.Length == 0 ? "空" : val) + "，已落成 " + key;
    }

    public override bool IsOn(ToolTarget t) =>
        File.Exists(Path.Combine(t.Dir, "Kerosene.asi")) && File.Exists(Path.Combine(t.Dir, "ViceHook.dll"));

    public override (bool ok, string msg) InstallTo(ToolTarget t, string pkgDir)
    {
        var src = Path.Combine(pkgDir, "mods");
        if (!Directory.Exists(src)) return (false, LeiMeng.Core.I18n.T("包里没有 mods 目录：") + pkgDir);
        Directory.CreateDirectory(t.Dir);
        var kerDir = Path.Combine(t.Dir, "Kerosene");
        var keep = KeepFiles(kerDir, "settings.ini", "state.ini");
        CopyDir(src, t.Dir);
        RestoreFiles(kerDir, keep);
        if (t.Extra.Length > 0)
        {
            var xi = Path.Combine(pkgDir, "bin", "xinput1_4.dll");
            if (File.Exists(xi))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(t.Extra)!);
                File.Copy(xi, t.Extra, true);
            }
            else if (!File.Exists(t.Extra))
                return (false, LeiMeng.Core.I18n.T("包里没有 bin\\xinput1_4.dll，larp 不会加载这个菜单"));
        }
        return (true, LeiMeng.Core.I18n.T("已开启 · ") + t.Layer);
    }

    public override (bool ok, string msg) Uninstall(ToolTarget t)
    {
        try
        {
            foreach (var f in new[] { "Kerosene.asi", "ViceHook.dll" })
            {
                var p = Path.Combine(t.Dir, f);
                if (File.Exists(p)) File.Delete(p);
            }
            var d = Path.Combine(t.Dir, "Kerosene");
            if (Directory.Exists(d)) Directory.Delete(d, true);
            if (t.Extra.Length > 0 && File.Exists(t.Extra)) File.Delete(t.Extra);
            return (true, LeiMeng.Core.I18n.T("已关闭 · ") + t.Layer);
        }
        catch (Exception ex) { return (false, LeiMeng.Core.I18n.T("关闭失败：") + ex.Message); }
    }
}

/// <summary>Menyoo DX12：dxgi.dll + menyooStuff 放在 runner 的 exe 目录，自带 P2P 联机。</summary>
public sealed class MenyooTool : ToolBase
{
    public override string Id => "menyoo";
    public override string Title => LeiMeng.Core.I18n.T("Menyoo 联机修改器");
    public override string Repo => "joeplenty/menyoo-dx12";
    public override string Home => LegacyHome(@"E:\Menyoo-DX12", "Menyoo-DX12");
    public override string[] Variants => new[] { "" };
    public override string VariantOf(ToolTarget t) => "";

    public override List<ToolTarget> Targets(AppConfig cfg) => new()
    {
new ToolTarget { Layer = "vodka", Icon = "spark", Hotkey = "F8",
            Dir = cfg.VodkaDir },
new ToolTarget { Layer = "larp", Icon = "spark", Hotkey = "F8",
            Dir = Path.Combine(cfg.LarpDir, "bin") },
        new ToolTarget { Layer = "Darner", Icon = "spark", Hotkey = "F8",
            Dir = cfg.DarnerDir },
        new ToolTarget { Layer = "Foxhound", Icon = "chip", Hotkey = "F8",
            Dir = cfg.FoxhoundDir },
        new ToolTarget { Layer = "ReVIctory", Icon = "spark", Hotkey = "F8",
            Dir = Path.Combine(cfg.RevictoryDir, "target", "release") },

    };

    /// <summary>v1.33.5：dxgi.dll + menyooStuff 随 exe 分发，装的时候不用联网。</summary>
    protected override string OfflineVariant(string variant) => OfflinePack.MenyooDir();

    /// <summary>菜单热键读 menyooStuff\menyooConfig.ini 的 open_key（VK 数字或键名）。</summary>
    public override string HotkeyOf(ToolTarget t)
    {
        var v = IniValue(Path.Combine(t.Dir, "menyooStuff", "menyooConfig.ini"), "open_key");
        return v.Length == 0 ? t.Hotkey : VkName(v);
    }

    public override bool IsOn(ToolTarget t) =>
        File.Exists(Path.Combine(t.Dir, "dxgi.dll")) && Directory.Exists(Path.Combine(t.Dir, "menyooStuff"));

    public override (bool ok, string msg) InstallTo(ToolTarget t, string pkgDir)
    {
        var dll = Path.Combine(pkgDir, "dxgi.dll");
        if (!File.Exists(dll)) return (false, LeiMeng.Core.I18n.T("解压包里没有 dxgi.dll，这份包不完整，点「立即更新」重下一份：") + pkgDir);
        Directory.CreateDirectory(t.Dir);
        File.Copy(dll, Path.Combine(t.Dir, "dxgi.dll"), true);
        var stuff = Path.Combine(t.Dir, "menyooStuff");
        var keep = KeepFiles(stuff, "menyooConfig.ini", "names.json");
        CopyDir(Path.Combine(pkgDir, "menyooStuff"), stuff);
        RestoreFiles(stuff, keep);
        // 包里的默认是 open_key = 118（F7），启动器统一按 F8：只有首次安装（没有用户配置可保留）才写成 119。
        if (keep.Count == 0) SetIniValue(Path.Combine(stuff, "menyooConfig.ini"), "open_key", "119");
        var relay = Path.Combine(pkgDir, "relay");
        if (Directory.Exists(relay)) CopyDir(relay, Path.Combine(t.Dir, "relay"));
        return (true, LeiMeng.Core.I18n.T("已开启 · ") + t.Layer);
    }

    public override (bool ok, string msg) Uninstall(ToolTarget t)
    {
        try
        {
            var dll = Path.Combine(t.Dir, "dxgi.dll");
            if (File.Exists(dll)) File.Delete(dll);
            foreach (var d in new[] { "menyooStuff", "relay" })
            {
                var p = Path.Combine(t.Dir, d);
                if (Directory.Exists(p)) Directory.Delete(p, true);
            }
            return (true, LeiMeng.Core.I18n.T("已关闭 · ") + t.Layer);
        }
        catch (Exception ex) { return (false, LeiMeng.Core.I18n.T("关闭失败：") + ex.Message); }
    }
}

public static class ToolCatalog
{
    private static readonly ToolBase[] All = { new KeroseneTool(), new MenyooTool() };
    public static IReadOnlyList<ToolBase> Tools => All;
    public static ToolBase? Find(string id) =>
        All.FirstOrDefault(t => string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase));
}
