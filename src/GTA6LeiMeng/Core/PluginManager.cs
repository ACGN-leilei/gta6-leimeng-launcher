using System.Text.Json;

namespace LeiMeng.Core;

public sealed class PluginInfo
{
    public string File = "";
    public string Path = "";
    public string Name = "";
    public string Version = "";
    public string Author = "";
    public string Desc = "";
    public string Kind = "内置菜单";
    public long Bytes;
    public bool Enabled;

    public string SizeText => Bytes > 1024 * 1024 ? $"{Bytes / 1024.0 / 1024:F1} MB" : $"{Bytes / 1024.0:F0} KB";
    public string SubLine => string.Join(" · ", new[] { Kind, Version.Length > 0 ? "v" + Version : "", Author, SizeText }.Where(s => s.Length > 0));
}

/// <summary>内置菜单插件：plugins 目录下的 dll/asi，按 plugins.json 记录启用状态。</summary>
public sealed class PluginManager
{
    private static readonly JsonSerializerOptions Opts = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static string Dir => Path.Combine(AppPaths.BaseDir, "plugins");
    public static string StateFile => Path.Combine(Dir, "plugins.json");
    public static readonly string[] Exts = { ".dll", ".asi" };

    /// <summary>plugins 目录里可注入的插件数量（*.dll / *.asi）。</summary>
    public static int CountInjectable()
    {
        try
        {
            EnsureDir();
            int n = 0;
            foreach (var ext in Exts) n += Directory.GetFiles(Dir, "*" + ext).Length;
            return n;
        }
        catch { return 0; }
    }

    public IReadOnlyList<PluginInfo> Scan()
    {
        EnsureDir();
        var enabled = LoadState();
        var list = new List<PluginInfo>();
        foreach (var f in Directory.EnumerateFiles(Dir, "*", SearchOption.TopDirectoryOnly))
        {
            var ext = Path.GetExtension(f).ToLowerInvariant();
            if (!Exts.Contains(ext)) continue;
            var e = new PluginInfo
            {
                File = Path.GetFileName(f),
                Path = f,
                Name = Path.GetFileNameWithoutExtension(f),
                Enabled = enabled.Contains(Path.GetFileName(f), StringComparer.OrdinalIgnoreCase)
            };
            try { e.Bytes = new FileInfo(f).Length; } catch { }

            var meta = Path.Combine(Dir, Path.GetFileNameWithoutExtension(f) + ".json");
            if (File.Exists(meta))
            {
                try
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(meta));
                    var r = doc.RootElement;
                    if (r.TryGetProperty("name", out var n)) e.Name = n.GetString() ?? e.Name;
                    if (r.TryGetProperty("version", out var v)) e.Version = v.GetString() ?? "";
                    if (r.TryGetProperty("author", out var a)) e.Author = a.GetString() ?? "";
                    if (r.TryGetProperty("description", out var d)) e.Desc = d.GetString() ?? "";
                    if (r.TryGetProperty("kind", out var k)) e.Kind = k.GetString() ?? e.Kind;
                }
                catch { }
            }
            list.Add(e);
        }
        return list.OrderByDescending(p => p.Enabled).ThenBy(p => p.Name).ToList();
    }

    private static List<string> LoadState()
    {
        try
        {
            if (File.Exists(StateFile))
            {
                var s = JsonSerializer.Deserialize<PluginState>(File.ReadAllText(StateFile));
                if (s?.Enabled != null) return s.Enabled;
            }
        }
        catch { }
        return new List<string>();
    }

    public void SetEnabled(string file, bool on)
    {
        var list = LoadState();
        list.RemoveAll(f => f.Equals(file, StringComparison.OrdinalIgnoreCase));
        if (on) list.Add(file);
        EnsureDir();
        File.WriteAllText(StateFile, JsonSerializer.Serialize(new PluginState { Enabled = list }, Opts));
    }

    public IReadOnlyList<PluginInfo> EnabledInjectable() =>
        Scan().Where(p => p.Enabled).ToList();

    public static void EnsureDir()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            var readme = Path.Combine(Dir, "说明-中文.txt");
            if (!File.Exists(readme))
                File.WriteAllText(readme,
                    "内置菜单插件目录\r\n" +
                    "================\r\n" +
                    "1. 把修改器/内置菜单插件（.dll 或 .asi）放进本目录；\r\n" +
                    "2. 同名 .json 可写 name / version / author / description / kind；\r\n" +
                    "3. 在「游戏修改器」页打开开关，启动游戏时会自动注入（CreateRemoteThread + LoadLibraryA）；\r\n" +
                    "4. 插件读启动器目录下的 trainer.json 决定开启哪些功能；\r\n" +
                    "5. 注入需要与游戏同权限，游戏用管理员跑时启动器也要管理员。\r\n");
        }
        catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("初始化插件目录失败：") + ex.Message); }
    }
}

internal sealed class PluginState
{
    public List<string> Enabled { get; set; } = new();
}
