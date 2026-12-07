using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace LeiMeng.Core;

/// <summary>自定义层的一个设置项（从这一层自己的配置文件里读出来的 key = value 行）。</summary>
public sealed class LayerField
{
    public string Label { get; set; } = "";
    public string Key { get; set; } = "";
    /// <summary>绝对路径：设置项所在的配置文件。</summary>
    public string File { get; set; } = "";
    /// <summary>bool / enum / text。</summary>
    public string Kind { get; set; } = "text";
    public string Value { get; set; } = "";
    public List<string> Options { get; set; } = new();
}

/// <summary>v1.31.0：用户自己加进来的兼容层（GitHub 链接 → 下载安装 → 生成设置页）。</summary>
public sealed class CustomLayer
{
    public string Name { get; set; } = "";
    public string Repo { get; set; } = "";
    public string InstallDir { get; set; } = "";
    /// <summary>相对 InstallDir 的可执行文件。</summary>
    public string ExeName { get; set; } = "";
    /// <summary>v1.31.2：源码层的启动脚本（相对 InstallDir 的 .cmd / .bat）；ExeName 为空时用它启动。</summary>
    public string LaunchScript { get; set; } = "";
    public string AddedAt { get; set; } = "";
    public List<LayerField> Fields { get; set; } = new();

    [System.Text.Json.Serialization.JsonIgnore]
    public string ExePath => string.IsNullOrWhiteSpace(ExeName) ? "" : Path.Combine(InstallDir, ExeName);

    [System.Text.Json.Serialization.JsonIgnore]
    public string LaunchScriptPath => string.IsNullOrWhiteSpace(LaunchScript) ? "" : Path.Combine(InstallDir, LaunchScript);
}

/// <summary>
/// v1.31.0：自定义层的仓库（layers.json）+ 配置文件字段的自动探测与原地改写。
/// 用户需求原文：「添加层弹窗粘贴 GitHub 链接直接下载安装；根据层的原生界面生成与其他层一样的设置界面」。
/// </summary>
public static class LayerStore
{
    public static string StoreFile => Path.Combine(AppPaths.BaseDir, "layers.json");

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    // 「key = value」/「key: value」/ JSON 的 「"key": value」三种都吃
    private static readonly Regex LineRx =
        new("^\\s*[\"']?([A-Za-z_][A-Za-z0-9_.\\-]{0,48})[\"']?\\s*[=:]\\s*(.+?)\\s*$", RegexOptions.Compiled);

    private static readonly Regex ValuesHintRx =
        new("(values|可选|options|取值)\\s*[:：]\\s*(.+)$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static List<CustomLayer> All()
    {
        try
        {
            if (!File.Exists(StoreFile)) return new List<CustomLayer>();
            var list = JsonSerializer.Deserialize<List<CustomLayer>>(File.ReadAllText(StoreFile), JsonOpts);
            return list ?? new List<CustomLayer>();
        }
        catch (Exception ex)
        {
            Logger.Warn(LeiMeng.Core.I18n.T("读取 layers.json 失败：") + ex.Message);
            return new List<CustomLayer>();
        }
    }

    public static void SaveAll(List<CustomLayer> list)
    {
        try { File.WriteAllText(StoreFile, JsonSerializer.Serialize(list, JsonOpts)); }
        catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("保存 layers.json 失败：") + ex.Message); }
    }

    public static List<string> Names() => All().Select(l => l.Name).ToList();

    public static CustomLayer? Find(string name) =>
        All().FirstOrDefault(l => string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase));

    public static bool Exists(string name) => Find(name) != null;

    public static bool Available(string name)
    {
        var l = Find(name);
        if (l == null) return false;
        // v1.31.2：只有启动脚本的层（源码编译型，如 Mandy）也算已装，否则侧栏会报「缺失」
        return File.Exists(l.ExePath) ||
               (l.LaunchScriptPath.Length > 0 && File.Exists(l.LaunchScriptPath));
    }

    /// <summary>下拉/侧栏用的 (mode, name) —— 模式名就是层名本身。</summary>
    public static (string mode, string name)[] Choices() =>
        All().Select(l => (l.Name, l.Name)).ToArray();

    /// <summary>加一层（同名覆盖）。</summary>
    public static (bool ok, string message) Add(CustomLayer layer)
    {
        if (string.IsNullOrWhiteSpace(layer.Name)) return (false, LeiMeng.Core.I18n.T("层名不能为空"));
        if (string.IsNullOrWhiteSpace(layer.InstallDir)) return (false, LeiMeng.Core.I18n.T("安装目录不能为空"));
        var list = All();
        list.RemoveAll(l => string.Equals(l.Name, layer.Name, StringComparison.OrdinalIgnoreCase));
        list.Add(layer);
        SaveAll(list);
        Logger.Ok($"[{layer.Name}] 已登记自定义层：{layer.Repo} → {layer.InstallDir}");
        return (true, LeiMeng.Core.I18n.T("已添加 ") + layer.Name);
    }

    public static (bool ok, string message) Remove(string name)
    {
        var list = All();
        var hit = list.RemoveAll(l => string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase));
        if (hit == 0) return (false, LeiMeng.Core.I18n.T("没有这一层：") + name);
        SaveAll(list);
        // 启动方式指向被删的层时退回 larp，免得点启动就报错
        var cfg = AppConfig.Load();
        if (string.Equals(cfg.BootChoice, name, StringComparison.OrdinalIgnoreCase))
        {
            cfg.BootChoice = "larp";
            cfg.Save();
        }
        Logger.Info($"[{name}] 已从自定义层列表移除（程序目录没有删除）");
        return (true, LeiMeng.Core.I18n.T("已删除 ") + name + LeiMeng.Core.I18n.T("（程序文件仍留在 ") + LeiMeng.Core.I18n.T("该目录，需要的话手动删）"));
    }

    /// <summary>从用户粘贴的 GitHub 链接里取 owner/repo（兼容 https://github.com/a/b、.../tree/x、带 .git）。</summary>
    public static string ParseRepo(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var m = Regex.Match(text, "github\\.com[/:]([A-Za-z0-9_.\\-]+)/([A-Za-z0-9_.\\-]+)",
            RegexOptions.IgnoreCase);
        if (m.Success)
        {
            var repo = m.Groups[1].Value + "/" + m.Groups[2].Value;
            return repo.EndsWith(".git", StringComparison.OrdinalIgnoreCase) ? repo[..^4] : repo;
        }
        // 也接受直接写 owner/repo
        var m2 = Regex.Match(text.Trim(), "^([A-Za-z0-9_.\\-]+)/([A-Za-z0-9_.\\-]+)$");
        return m2.Success ? m2.Groups[1].Value + "/" + m2.Groups[2].Value : "";
    }

    /// <summary>安装目录里最像「启动器」的 exe：名字含仓库名优先，其次体积最大的。</summary>
    public static string DetectExe(string dir, string repo)
    {
        if (!Directory.Exists(dir)) return "";
        var name = repo.Split('/').Last();
        var files = Directory.GetFiles(dir, "*.exe", SearchOption.AllDirectories)
            .Where(f => !f.Contains("unins", StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (files.Count == 0) return "";
        var hit = files.FirstOrDefault(f => Path.GetFileName(f).Contains(name, StringComparison.OrdinalIgnoreCase))
                  ?? files.OrderByDescending(f => new FileInfo(f).Length).First();
        return Path.GetRelativePath(dir, hit);
    }

    public static List<string> ConfigCandidates(string dir)
    {
        var list = new List<string>();
        if (!Directory.Exists(dir)) return list;
        void Take(string d, string[] pats)
        {
            foreach (var pat in pats)
                foreach (var f in Directory.GetFiles(d, pat, SearchOption.TopDirectoryOnly))
                {
                    var n = Path.GetFileName(f).ToLowerInvariant();
                    if (n is "layers.json" or "launcher.config.json" or "cheats-unlocked.json") continue;
                    if (IsBuildFile(f)) continue;
                    try { if (new FileInfo(f).Length > 512 * 1024) continue; } catch { continue; }
                    if (!list.Contains(f)) list.Add(f);
                }
        }
        Take(dir, new[] { "*.ini", "*.toml", "*.cfg", "*.conf", "*.json" });
        // v1.31.2：源码层（lea 这类）的配置常在 d3d12 / runtime / scripts 里
        foreach (var sub in new[] { "bin", "config", "cfg", "settings", "d3d12", "runtime", "scripts", "apps" })
        {
            var d = Path.Combine(dir, sub);
            if (Directory.Exists(d)) Take(d, new[] { "*.ini", "*.toml", "*.cfg", "*.conf", "*.json" });
        }
        return list;
    }

    /// <summary>v1.31.2：构建/工具链文件不是这一层的运行设置（Cargo.toml、global.json 这些别做进设置页）。</summary>
    private static bool IsBuildFile(string path)
    {
        var n = Path.GetFileName(path).ToLowerInvariant();
        return n is "cargo.toml" or "cargo.lock" or "rust-toolchain.toml" or "rustfmt.toml"
            or "global.json" or "package.json" or "package-lock.json" or "pnpm-lock.yaml"
            or "tsconfig.json" or "cmakelists.txt" or "makefile" or "deno.json" or "go.mod"
            || n.EndsWith(".csproj") || n.EndsWith(".sln") || n.EndsWith(".props") || n.EndsWith(".targets");
    }

    private static string Clean(string v)
    {
        v = v.Trim();
        // 去掉行尾注释
        foreach (var sep in new[] { " #", " ;", "\t#" })
        {
            var i = v.IndexOf(sep, StringComparison.Ordinal);
            if (i > 0) v = v[..i].Trim();
        }
        if (v.Length >= 2 && ((v[0] == '"' && v[^1] == '"') || (v[0] == '\'' && v[^1] == '\'')))
            v = v[1..^1];
        return v.Trim();
    }

    private static bool LooksBool(string v) =>
        v is "0" or "1" or "true" or "false" or "on" or "off" or "yes" or "no" ||
        v.ToLowerInvariant() is "true" or "false" or "on" or "off" or "yes" or "no";

    /// <summary>扫配置文件的 key = value 生成设置项（保留文件里的顺序，最多 24 项）。</summary>
    public static List<LayerField> ReadFields(string dir)
    {
        var fields = new List<LayerField>();
        foreach (var file in ConfigCandidates(dir))
        {
            string[] lines;
            try { lines = File.ReadAllLines(file); } catch { continue; }
            for (int i = 0; i < lines.Length; i++)
            {
                var m = LineRx.Match(lines[i]);
                if (!m.Success) continue;
                var key = m.Groups[1].Value;
                var val = Clean(m.Groups[2].Value);
                if (key.Length == 0 || val.Length == 0 || val.Length > 60) continue;
                if (fields.Any(f => f.Key == key && f.File == file)) continue;

                var f = new LayerField { Label = key, Key = key, File = file, Value = val };
                if (LooksBool(val))
                {
                    f.Kind = "bool";
                    f.Value = val is "1" or "true" or "on" or "yes" ? "on" : "off";
                }
                else
                {
                    // 上一行里如果写了「Values: a, b, c」就做成下拉
                    var opts = new List<string>();
                    for (int k = Math.Max(0, i - 3); k < i; k++)
                    {
                        var hint = ValuesHintRx.Match(lines[k]);
                        if (!hint.Success) continue;
                        foreach (var o in hint.Groups[2].Value.Split(new[] { ',', '/', '|' }))
                        {
                            var t = Clean(o);
                            if (t.Length is > 0 and <= 24 && !opts.Contains(t)) opts.Add(t);
                        }
                    }
                    if (opts.Count >= 2 && opts.Count <= 12)
                    {
                        f.Kind = "enum";
                        f.Options = opts;
                        if (!opts.Contains(f.Value)) f.Options.Insert(0, f.Value);
                    }
                    else f.Kind = "text";
                }
                fields.Add(f);
                if (fields.Count >= 24) return fields;
            }
        }
        return fields;
    }

    /// <summary>原地改一行（不动注释与其它行）；没有这一行就追加到文件末尾。</summary>
    public static bool WriteValue(LayerField f, string value)
    {
        if (string.IsNullOrWhiteSpace(f.File)) return false;
        try
        {
            var lines = File.Exists(f.File) ? File.ReadAllLines(f.File).ToList() : new List<string>();
            bool done = false;
            for (int i = 0; i < lines.Count; i++)
            {
                var m = LineRx.Match(lines[i]);
                if (!m.Success || !string.Equals(m.Groups[1].Value, f.Key, StringComparison.OrdinalIgnoreCase)) continue;
                var idx = lines[i].IndexOfAny(new[] { '=', ':' });
                lines[i] = lines[i][..(idx + 1)] + " " + value;
                done = true;
                break;
            }
            if (!done) lines.Add(f.Key + " = " + value);
            File.WriteAllLines(f.File, lines, new UTF8Encoding(false));
            f.Value = value;
            return true;
        }
        catch (Exception ex)
        {
            Logger.Warn($"写入 {Path.GetFileName(f.File)} 的 {f.Key} 失败：{ex.Message}");
            return false;
        }
    }

    /// <summary>重新扫一遍某一层的配置（安装完成后或用户手动改了文件时用）。</summary>
    public static void RefreshFields(CustomLayer layer)
    {
        var found = ReadFields(layer.InstallDir);
        foreach (var f in found)
        {
            var old = layer.Fields.FirstOrDefault(x => x.Key == f.Key && x.File == f.File);
            if (old != null) { old.Value = f.Value; old.Kind = f.Kind; if (f.Options.Count > 0) old.Options = f.Options; }
            else layer.Fields.Add(f);
        }
        var list = All();
        var i = list.FindIndex(l => string.Equals(l.Name, layer.Name, StringComparison.OrdinalIgnoreCase));
        if (i >= 0) { list[i] = layer; SaveAll(list); }
    }

    /// <summary>
    /// v1.31.2：本机已有目录的识别结果 —— 用户需求「安装目录除了保存下载链接增加识别本地兼容层功能」。
    /// </summary>
    public sealed class LocalProbe
    {
        public string Dir { get; set; } = "";
        public string Name { get; set; } = "";
        public string Repo { get; set; } = "";
        /// <summary>相对 Dir 的可执行文件；空 = 没找到（可能靠脚本启动）。</summary>
        public string Exe { get; set; } = "";
        public string Version { get; set; } = "";
        public List<string> Configs { get; set; } = new();
        public int FieldCount { get; set; }
        /// <summary>根目录里的 .cmd / .bat 启动脚本（lea 这类源码层常常没有 exe）。</summary>
        public string Script { get; set; } = "";
        public string Message { get; set; } = "";
        public bool Found => Exe.Length > 0 || Configs.Count > 0;
        /// <summary>内置四层名不能用（会盖掉硬编码的启动逻辑）。</summary>
        public bool NameTaken => Name.ToLowerInvariant() is "larp" or "darner" or "foxhound" or "revictory";
    }

    private static bool IsNoisyExe(string path)
    {
        var n = Path.GetFileName(path).ToLowerInvariant();
        if (n.Contains("unins") || n.Contains("update") || n.Contains("setup") || n.Contains("install")) return true;
        if (n.StartsWith("build-script") || n.StartsWith("build_script")) return true;
        var f = path.Replace('/', '\\').ToLowerInvariant();
        if (f.Contains(@"\target\build\") || f.Contains(@"\target\diag\build\")) return true;
        return false;
    }

    /// <summary>浅层找 exe（跳过 .git / node_modules / target 这些构建目录）。</summary>
    private static string DeepFindExe(string dir, int depth)
    {
        var queue = new Queue<(string dir, int d)>();
        queue.Enqueue((dir, 0));
        var best = "";
        long bestLen = -1;
        int guard = 0;
        while (queue.Count > 0 && guard++ < 2000)
        {
            var (d, lv) = queue.Dequeue();
            string[] files;
            try { files = Directory.GetFiles(d, "*.exe", SearchOption.TopDirectoryOnly); } catch { continue; }
            foreach (var f in files)
            {
                if (IsNoisyExe(f)) continue;
                long len = 0;
                try { len = new FileInfo(f).Length; } catch { }
                if (len > bestLen) { bestLen = len; best = f; }
            }
            if (lv >= depth) continue;
            string[] subs;
            try { subs = Directory.GetDirectories(d); } catch { continue; }
            foreach (var s in subs)
            {
                var n = Path.GetFileName(s).ToLowerInvariant();
                if (n is ".git" or "node_modules" or "target" or ".vs" or "obj" or "__pycache__") continue;
                queue.Enqueue((s, lv + 1));
            }
        }
        return best;
    }

    /// <summary>
    /// v1.31.2：识别一个本机目录是哪个层 —— 仓库（.git 或 README）、层名、exe、版本、配置文件与设置项数。
    /// 用户点「本地添加」时用它，选完目录也会先跑一次把结果显示出来。
    /// </summary>
    public static LocalProbe Probe(string dir)
    {
        var p = new LocalProbe { Dir = dir ?? "" };
        if (p.Dir.Length == 0 || !Directory.Exists(p.Dir))
        {
            p.Message = LeiMeng.Core.I18n.T("目录不存在：") + p.Dir;
            return p;
        }

        // 1) 仓库：.git\config 的 remote，其次 README 里的 github 链接
        try
        {
            var gitCfg = Path.Combine(p.Dir, ".git", "config");
            if (File.Exists(gitCfg))
                foreach (var line in File.ReadAllLines(gitCfg))
                {
                    var m = Regex.Match(line, "url\\s*=\\s*(.+)$", RegexOptions.IgnoreCase);
                    if (!m.Success) continue;
                    p.Repo = ParseRepo(m.Groups[1].Value);
                    if (p.Repo.Length > 0) break;
                }
            if (p.Repo.Length == 0)
                foreach (var readme in Directory.GetFiles(p.Dir, "README*", SearchOption.TopDirectoryOnly))
                {
                    var head = File.ReadAllText(readme);
                    if (head.Length > 8192) head = head[..8192];
                    var m = Regex.Match(head, "github\\.com/([A-Za-z0-9_.\\-]+)/([A-Za-z0-9_.\\-]+)", RegexOptions.IgnoreCase);
                    if (!m.Success) continue;
                    p.Repo = m.Groups[1].Value + "/" + m.Groups[2].Value.TrimEnd('.');
                    break;
                }
        }
        catch { }

        // 2) 层名：仓库名优先（E:\\Mandy 会认成 Mandy），否则目录名
        var leaf = new DirectoryInfo(p.Dir).Name;
        p.Name = p.Repo.Length > 0 ? p.Repo.Split('/').Last() : leaf;
        // 仓库名常常是全小写（mandy），目录名的大小写更好看 —— 两者只差大小写时用目录名
        if (p.Name.Equals(leaf, StringComparison.OrdinalIgnoreCase)) p.Name = leaf;

        // 3) exe：根 → bin/build/dist → target\\release|debug（含一层子目录）→ 浅层兜底
        var spots = new List<string> { p.Dir };
        foreach (var sub in new[] { "bin", "build", "dist", @"target\release", @"target\debug" })
        {
            var d = Path.Combine(p.Dir, sub);
            if (Directory.Exists(d)) spots.Add(d);
        }
        try
        {
            foreach (var sub in Directory.GetDirectories(p.Dir))
                foreach (var rel in new[] { @"target\release", @"target\debug" })
                {
                    var d = Path.Combine(sub, rel);
                    if (Directory.Exists(d)) spots.Add(d);
                }
        }
        catch { }

        string Pick(IEnumerable<string> files)
        {
            var list = files.Where(f => !IsNoisyExe(f)).ToList();
            if (list.Count == 0) return "";
            return list.OrderByDescending(f => Path.GetFileName(f).Contains(p.Name, StringComparison.OrdinalIgnoreCase))
                       .ThenByDescending(f => { try { return new FileInfo(f).Length; } catch { return 0L; } })
                       .First();
        }

        foreach (var d in spots)
        {
            try
            {
                var hit = Pick(Directory.GetFiles(d, "*.exe", SearchOption.TopDirectoryOnly));
                if (hit.Length > 0) { p.Exe = Path.GetRelativePath(p.Dir, hit); break; }
            }
            catch { }
        }
        if (p.Exe.Length == 0)
        {
            var deep = DeepFindExe(p.Dir, 3);
            if (deep.Length > 0) p.Exe = Path.GetRelativePath(p.Dir, deep);
        }

        // 4) 版本：BUILD.txt / VERSION 首行里的 v1.2.3，否则 exe 版本信息，否则「本地构建」
        foreach (var bf in new[] { "BUILD.txt", "build.txt", "VERSION", "version.txt" })
        {
            var path = Path.Combine(p.Dir, bf);
            if (!File.Exists(path)) continue;
            try
            {
                var first = File.ReadAllLines(path).FirstOrDefault(l => l.Trim().Length > 0) ?? "";
                var m = Regex.Match(first, "v?\\d+(\\.\\d+){1,3}([\\w.\\-]*)");
                if (m.Success) { p.Version = m.Value; break; }
            }
            catch { }
        }
        if (p.Version.Length == 0 && p.Exe.Length > 0)
        {
            try
            {
                var vi = System.Diagnostics.FileVersionInfo.GetVersionInfo(Path.Combine(p.Dir, p.Exe));
                if (!string.IsNullOrWhiteSpace(vi.FileVersion)) p.Version = vi.FileVersion.Trim();
            }
            catch { }
        }
        if (p.Version.Length == 0) p.Version = LeiMeng.Core.I18n.T("本地构建");

        // 5) 配置与设置项（这一层的界面就由这些 key 生成）
        p.Configs = ConfigCandidates(p.Dir);
        try { p.FieldCount = ReadFields(p.Dir).Count; } catch { }

        // 6) 启动脚本：源码层常常没有 exe，靠 cmd 脚本调 cargo
        try
        {
            var scripts = Directory.GetFiles(p.Dir, "*.cmd", SearchOption.TopDirectoryOnly)
                .Concat(Directory.GetFiles(p.Dir, "*.bat", SearchOption.TopDirectoryOnly)).ToList();
            var hit = scripts.FirstOrDefault(s => Path.GetFileNameWithoutExtension(s).Contains(p.Name, StringComparison.OrdinalIgnoreCase))
                      ?? scripts.FirstOrDefault();
            if (hit != null) p.Script = Path.GetFileName(hit);
        }
        catch { }

        p.Message = LeiMeng.Core.I18n.T("识别到 ") + p.Name + " · " + p.Version
                    + (p.Exe.Length > 0 ? " · " + p.Exe
                       : p.Script.Length > 0 ? LeiMeng.Core.I18n.T(" · 靠脚本启动（") + p.Script + "）"
                       : LeiMeng.Core.I18n.T(" · 没找到可执行文件"));
        return p;
    }

    /// <summary>v1.31.2：把识别结果变成 layers.json 里的一条。</summary>
    public static CustomLayer ToLayer(LocalProbe p) => new()
    {
        Name = p.Name,
        Repo = p.Repo,
        InstallDir = p.Dir,
        ExeName = p.Exe,
        LaunchScript = p.Script,
        AddedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
        Fields = ReadFields(p.Dir)
    };

}
