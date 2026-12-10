using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace LeiMeng.Core;

/// <summary>归档里的一条条目（解析 forge9 list 的输出）。</summary>
public sealed class RpfEntry
{
    public int Index { get; init; }
    public long Offset { get; init; }
    public long Size { get; init; }
    public string Ext { get; init; } = "";
    public bool Zlib { get; init; }
    public string ReplaceSource { get; set; } = "";

    public string SizeText => Size < 1024 ? Size + " B" : GitHubService.HumanSize(Size);

    public string Title => "#" + Index + "   " + (Ext.Length > 0 ? Ext : LeiMeng.Core.I18n.T("(无扩展)")) + "   " + SizeText + (Zlib ? " · zlib" : LeiMeng.Core.I18n.T(" · 原始"));

    public string Describe()
    {
        var s = Title + "   @0x" + Offset.ToString("X");
        if (ReplaceSource.Length > 0) s += LeiMeng.Core.I18n.T("   ← 待替换 ") + Path.GetFileName(ReplaceSource);
        return s;
    }
}

/// <summary>v1.25.0：归档里的一条 drawable（明文名 + 嵌套条目号），给「按模型找纹理」定位用。</summary>
public sealed class DrawableHit
{
    public string Archive { get; init; } = "";
    /// <summary>嵌套条目号，形如 "149/237"，可直接递给 forge9 model。</summary>
    public string Entry { get; init; } = "";
    public string Name { get; init; } = "";
}

/// <summary>
/// forge9 引擎封装：下载 / 版本检测 / 在线更新 / 列条目 / 重打包（重加密目录表）。
/// 用到的密钥素材由 RpfKeys 从玩家自己的游戏本体提取，不随启动器分发。
/// </summary>
public static class RpfEngine
{
    public const string Repo = "nineforge0/forge9";
    public const string AssetName = "forge9-x86_64-pc-windows-msvc.exe";

    private static string? _version;

    public static string ToolDir => Path.Combine(AppPaths.BaseDir, "tools", "forge9");
    public static string ExePath => Path.Combine(ToolDir, "forge9.exe");
    public static string WorkDir => Path.Combine(ToolDir, "work");
    public static string DataDir => RpfKeys.Dir;
    public static bool Ready => File.Exists(ExePath) && RpfKeys.Ready;

    public static string LocalVersion()
    {
        if (_version != null) return _version;
        if (!File.Exists(ExePath)) return "";
        var r = Run(ExePath, new[] { "--version" }, null, 20000);
        var m = Regex.Match(r.text, @"(\d+\.\d+\.\d+)");
        _version = m.Success ? m.Groups[1].Value : "";
        return _version;
    }

    /// <summary>准备引擎：先确保密钥素材，再确保 forge9.exe 在位。</summary>
    public static async Task<(bool ok, string message)> PrepareAsync(Action<string>? log = null, IProgress<double>? progress = null)
    {
        var k = RpfKeys.Ensure();
        if (!k.ok) return k;
        // v1.33.5：引擎随 exe 分发，先用内置那份，没有再联网下
        if (!File.Exists(ExePath))
        {
            var off = OfflinePack.Forge9;
            if (off.Length > 0)
            {
                try
                {
                    Directory.CreateDirectory(ToolDir);
                    File.Copy(off, ExePath, true);
                    _version = null;
                    Logger.Ok(LeiMeng.Core.I18n.T("forge9 引擎已用内置离线文件就位：") + ExePath);
                }
                catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("释放内置 forge9 失败：") + ex.Message); }
            }
        }
        if (File.Exists(ExePath))
        {
            var v = LocalVersion();
            return (true, LeiMeng.Core.I18n.T("引擎 forge9 ") + (v.Length > 0 ? "v" + v : "") + LeiMeng.Core.I18n.T(" 就绪 · 密钥素材已在位"));
        }
        log?.Invoke(LeiMeng.Core.I18n.T("首次使用，正在下载 forge9 引擎…"));
        return await UpdateAsync(log, progress);
    }

    /// <summary>检测更新；force=false 时已是最新就只回报版本。</summary>
    public static async Task<(bool ok, string message, bool updated)> CheckAsync(Action<string>? log = null, IProgress<double>? progress = null)
    {
        var (info, err) = await GitHubService.GetLatestAsync(Repo);
        if (info == null) return (false, LeiMeng.Core.I18n.T("查不到 forge9 版本：") + err, false);
        var cur = LocalVersion();
        if (cur.Length > 0 && GitHubService.CompareVersions(info.Tag, cur) <= 0)
            return (true, LeiMeng.Core.I18n.T("forge9 已是最新（v") + cur + "）", false);
        var r = await UpdateAsync(log, progress);
        return (r.ok, r.message, r.ok);
    }

    public static async Task<(bool ok, string message)> UpdateAsync(Action<string>? log = null, IProgress<double>? progress = null)
    {
        Directory.CreateDirectory(ToolDir);
        var (info, err) = await GitHubService.GetLatestAsync(Repo);
        if (info == null) return (false, LeiMeng.Core.I18n.T("查不到 forge9 版本：") + err);
        var asset = info.Assets.FirstOrDefault(a => a.Name.Equals(AssetName, StringComparison.OrdinalIgnoreCase));
        if (asset == null || asset.Url.Length == 0) return (false, LeiMeng.Core.I18n.T("最新版本里没有 Windows 版引擎"));

        log?.Invoke(LeiMeng.Core.I18n.T("正在下载 forge9 ") + info.Tag + "（" + GitHubService.HumanSize(asset.Size) + "）…");
        var tmp = ExePath + ".new";
        // v1.33.4-hotfix：镜像（ghfast.top / gh-proxy.com）、断点续传、单源 45 秒时间片全部由 DownloadAsync 承担。
        // 这里再自己轮询镜像的话，每个镜像的 URL 又会被展开一遍，死源（ghproxy.net）还要白等 45 秒 × 3 轮。
        var (ok, e) = await GitHubService.DownloadAsync(asset.Url, tmp, progress);
        if (!ok) return (false, LeiMeng.Core.I18n.T("下载 forge9 失败：") + e);

        long size = 0;
        try { size = new FileInfo(tmp).Length; } catch { }
        if (size <= 1_000_000)
            return (false, LeiMeng.Core.I18n.T("下载的引擎不完整：") + GitHubService.HumanSize(size));

        try { File.Move(tmp, ExePath, true); }
        catch (Exception ex) { return (false, LeiMeng.Core.I18n.T("替换引擎失败：") + ex.Message); }

        _version = null;
        var v = LocalVersion();
        Logger.Ok(LeiMeng.Core.I18n.T("forge9 引擎已就绪：") + ExePath + "（" + info.Tag + "）");
        return (true, LeiMeng.Core.I18n.T("forge9 已就绪（") + (v.Length > 0 ? "v" + v : info.Tag) + "）");
    }

    /// <summary>列出归档条目。</summary>
    public static (bool ok, string message, List<RpfEntry> entries) List(string rpf)
    {
        if (!File.Exists(ExePath)) return (false, LeiMeng.Core.I18n.T("引擎还没下载，点「更新引擎」"), new List<RpfEntry>());
        if (!File.Exists(rpf)) return (false, LeiMeng.Core.I18n.T("归档不存在：") + rpf, new List<RpfEntry>());
        var r = Run(ExePath, new[] { "--data-dir", DataDir, "list", rpf }, WorkDir, 600000);
        if (r.code != 0) return (false, FirstError(r.text), new List<RpfEntry>());

        var list = new List<RpfEntry>();
        foreach (Match m in Regex.Matches(r.text, @"#(\d+)\s+0x([0-9A-Fa-f]+)\s+(\d+) bytes\s+(\S+)(\s+zlib)?"))
        {
            list.Add(new RpfEntry
            {
                Index = int.Parse(m.Groups[1].Value),
                Offset = long.Parse(m.Groups[2].Value, NumberStyles.HexNumber),
                Size = long.Parse(m.Groups[3].Value),
                Ext = m.Groups[4].Value,
                Zlib = m.Groups[5].Success,
            });
        }
        return (true, LeiMeng.Core.I18n.T("共 ") + list.Count + LeiMeng.Core.I18n.T(" 个条目"), list);
    }

    /// <summary>把若干条目替换成新文件后重打包（会重加密目录表并 --verify 复查）。</summary>
    public static (bool ok, string message) Repack(string rpf, IReadOnlyDictionary<int, string> patches, string output, Action<string>? log = null)
    {
        if (!File.Exists(ExePath)) return (false, LeiMeng.Core.I18n.T("引擎还没下载"));
        if (patches.Count == 0) return (false, LeiMeng.Core.I18n.T("没有要替换的条目"));
        var args = new List<string> { "--data-dir", DataDir, "repack", rpf };
        foreach (var kv in patches)
        {
            args.Add("--patch");
            args.Add(kv.Key + "=" + kv.Value);
        }
        args.Add("-o");
        args.Add(output);
        args.Add("--verify");

        log?.Invoke(LeiMeng.Core.I18n.T("正在重打包（重加密目录表，条目多时会比较久）…"));
        var r = Run(ExePath, args, WorkDir, 0, log);
        if (r.code != 0) return (false, FirstError(r.text));

        foreach (Match m in Regex.Matches(r.text, @"unexpected difference\(s\)"))
        {
            // 有校验差异时整体判失败
        }
        var bad = Regex.Match(r.text, @"(\d+) unexpected difference");
        if (bad.Success && bad.Groups[1].Value != "0")
            return (false, LeiMeng.Core.I18n.T("校验没通过：") + bad.Value + LeiMeng.Core.I18n.T("，别写回游戏"));

        var line = r.text.Split('\n').FirstOrDefault(x => x.Contains("repacked ")) ?? "";
        var outPath = output;
        if (!File.Exists(outPath)) return (false, LeiMeng.Core.I18n.T("打包没有生成文件"));
        return (true, (line.Trim().Length > 0 ? line.Trim() + " · " : "") + LeiMeng.Core.I18n.T("输出 ") + GitHubService.HumanSize(new FileInfo(outPath).Length));
    }

    /// <summary>
    /// 同尺寸原地替换一条条目：目录表一个字节都不动。
    /// 实测（v1.7.8 真机）：repack 出来的归档游戏在初始化阶段断言崩溃，replace 出来的能正常加载，
    /// 所以「写回游戏」只走这条路径，替换素材必须与条目解码后尺寸一致。
    /// </summary>
    public static (bool ok, string message) Replace(string rpf, int index, string file, string output)
    {
        if (!File.Exists(ExePath)) return (false, LeiMeng.Core.I18n.T("引擎还没下载"));
        if (!File.Exists(rpf)) return (false, LeiMeng.Core.I18n.T("归档不存在：") + rpf);
        if (!File.Exists(file)) return (false, LeiMeng.Core.I18n.T("替换文件不存在：") + file);
        var r = Run(ExePath, new[] { "--data-dir", DataDir, "replace", rpf, index.ToString(), "-f", file, "-o", output }, WorkDir, 600000);
        if (r.code != 0) return (false, FirstError(r.text));
        if (!File.Exists(output)) return (false, LeiMeng.Core.I18n.T("replace 没有生成文件"));
        var line = r.text.Split('\n').FirstOrDefault(x => x.Contains("eplace")) ?? "";
        return (true, line.Trim().Length > 0 ? line.Trim() : LeiMeng.Core.I18n.T("已原地替换 #") + index + " · " + GitHubService.HumanSize(new FileInfo(output).Length));
    }

    /// <summary>
    /// v1.25.0：按关键字找 drawable（forge9 search --drawable --grep）。
    /// 输出行实测形如：packs.rpf#149#237   0x001ab010   155088 bytes .bin LOD0: 1 meshes  tanktopcasual_mr1_001_regular_tu_full.#dr
    /// </summary>
    public static (bool ok, string message, List<DrawableHit> hits) SearchDrawables(string rpf, string keyword, int max = 300)
    {
        var none = new List<DrawableHit>();
        if (!File.Exists(ExePath)) return (false, LeiMeng.Core.I18n.T("引擎还没下载，点「更新引擎」"), none);
        if (!File.Exists(rpf)) return (false, LeiMeng.Core.I18n.T("归档不存在：") + rpf, none);
        if (string.IsNullOrWhiteSpace(keyword)) return (false, LeiMeng.Core.I18n.T("关键字为空"), none);

        var r = Run(ExePath, new[] { "--data-dir", DataDir, "search", rpf, "--drawable", "--grep", keyword.Trim() }, WorkDir, 900000);
        if (r.code != 0) return (false, FirstError(r.text), none);

        var list = new List<DrawableHit>();
        foreach (var raw in r.text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0) continue;
            var sp = line.IndexOf(' ');
            if (sp <= 0) continue;
            var lead = line.Substring(0, sp);
            // v1.25.1：forge9 实测行首是**完整归档路径**（E:/…/packs.rpf#105#38），
            // 不是「文件名#」，所以只认第一个 # 之后的条目号，别再拿文件名去 StartsWith。
            var hashAt = lead.IndexOf('#');
            if (hashAt < 0) continue;
            var name = line.Substring(line.LastIndexOf(' ') + 1);
            if (!name.EndsWith(".#dr", StringComparison.OrdinalIgnoreCase)) continue;
            list.Add(new DrawableHit
            {
                Archive = rpf,
                Entry = lead.Substring(hashAt + 1).Replace('#', '/'),
                Name = name.Substring(0, name.Length - 4),
            });
            if (list.Count >= max) break;
        }
        return (true, list.Count == 0 ? LeiMeng.Core.I18n.T("没找到匹配的 drawable") : LeiMeng.Core.I18n.T("匹配到 ") + list.Count + LeiMeng.Core.I18n.T(" 条 drawable"), list);
    }

    /// <summary>v1.25.0：读一条 drawable 的材质绑定（槽名 → 纹理 key），给「按模型找纹理」用。</summary>
    public static (bool ok, string message, List<(string Slot, string Key)> binds) Materials(string rpf, string entry)
    {
        var none = new List<(string, string)>();
        if (!File.Exists(ExePath)) return (false, LeiMeng.Core.I18n.T("引擎还没下载"), none);
        var r = Run(ExePath, new[] { "--data-dir", DataDir, "model", rpf, entry, "--materials-json" }, WorkDir, 300000);
        if (r.code != 0) return (false, FirstError(r.text), none);

        var list = new List<(string, string)>();
        try
        {
            var s = r.text;
            var at = s.IndexOf('{');
            if (at > 0) s = s.Substring(at);
            using var doc = JsonDocument.Parse(s);
            if (doc.RootElement.TryGetProperty("materials", out var mats) && mats.ValueKind == JsonValueKind.Array)
                foreach (var mat in mats.EnumerateArray())
                    if (mat.TryGetProperty("bindings", out var binds) && binds.ValueKind == JsonValueKind.Array)
                        foreach (var b in binds.EnumerateArray())
                        {
                            var slot = b.TryGetProperty("parameter_name", out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() ?? "" : "";
                            var key = b.TryGetProperty("texture_key", out var k) && k.ValueKind == JsonValueKind.String ? k.GetString() ?? "" : "";
                            if (slot.Length > 0 && key.Length == 16) list.Add((slot, key));
                        }
        }
        catch (Exception ex) { return (false, LeiMeng.Core.I18n.T("解析材质失败：") + ex.Message, list); }
        return (list.Count > 0, list.Count == 0 ? LeiMeng.Core.I18n.T("这条 drawable 没有纹理绑定") : LeiMeng.Core.I18n.T("读到 ") + list.Count + LeiMeng.Core.I18n.T(" 个纹理槽"), list);
    }

    private static string FirstError(string text)
    {
        foreach (var line in text.Split('\n'))
        {
            var t = line.Trim();
            if (t.StartsWith("Error:", StringComparison.OrdinalIgnoreCase)) return t;
        }
        var lines = text.Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
        return lines.Count > 0 ? lines[^1] : LeiMeng.Core.I18n.T("未知错误");
    }

    private static (int code, string text) Run(string exe, IEnumerable<string> args, string? cwd, int timeoutMs, Action<string>? log = null)
    {
        var psi = new ProcessStartInfo(exe)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        if (!string.IsNullOrWhiteSpace(cwd))
        {
            Directory.CreateDirectory(cwd);
            psi.WorkingDirectory = cwd;
        }
        foreach (var a in args) psi.ArgumentList.Add(a);

        try
        {
            using var p = Process.Start(psi);
            if (p == null) return (-1, LeiMeng.Core.I18n.T("启动引擎失败"));
            var sb = new StringBuilder();
            p.OutputDataReceived += (_, e) => { if (e.Data != null) { lock (sb) sb.AppendLine(e.Data); log?.Invoke(e.Data); } };
            p.ErrorDataReceived += (_, e) => { if (e.Data != null) { lock (sb) sb.AppendLine(e.Data); } };
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            if (timeoutMs <= 0) p.WaitForExit();
            else if (!p.WaitForExit(timeoutMs)) { try { p.Kill(true); } catch { } return (-1, LeiMeng.Core.I18n.T("引擎超时")); }
            p.WaitForExit();
            string text;
            lock (sb) text = sb.ToString();
            return (p.ExitCode, text);
        }
        catch (Exception ex) { return (-1, ex.Message); }
    }
}
