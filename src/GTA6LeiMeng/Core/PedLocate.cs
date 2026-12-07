using System.Globalization;
using System.Text.Json;

namespace LeiMeng.Core;

/// <summary>
/// v1.25.0：drawable → 纹理库 index 的一键定位（贴图工具「按模型找纹理」用的就是这套）。
///
/// 三步全部真机实证过：
///   1) forge9 search &lt;归档&gt; --drawable --grep 关键字    → drawable 明文名 + 嵌套条目号
///   2) forge9 model  &lt;归档&gt; &lt;条目号&gt; --materials-json  → parameter_name / texture_key
///   3) 本机各 *.ttpf 的 TtpTexture.Hash 反查            → texture_key 落在哪个库、第几号
///
/// 关键点：GTA6 的 drawable 名不带目录，同一个物件有 LOD0/LOD1/小件三条，
/// 所以按名字去重只留第一条；材质槽里真正的主色图在 parameter_name = speculartex（不是 diffusetex）。
/// </summary>
public static class PedLocate
{
    private sealed class SlotInfo
    {
        public string Store = "";
        public int Index;
        public int W;
        public int H;
        public int Dxgi;
    }

    /// <summary>纹理库 hash 表的磁盘缓存（库文件 长度+时间 变了才重建，省掉每次十几秒的目录解析）。</summary>
    public static string CacheDir => Path.Combine(AppPaths.StateDir, "texhash");

    private static Dictionary<ulong, SlotInfo> _index = new();

    public static void Reset() { _index = new Dictionary<ulong, SlotInfo>(); }

    private static void BuildIndex(string gameDir, Action<string>? log)
    {
        var map = new Dictionary<ulong, SlotInfo>();
        var dir = Path.Combine(gameDir, "data", "ttdb", "peds");
        if (!Directory.Exists(dir)) { _index = map; return; }
        try { Directory.CreateDirectory(CacheDir); } catch { }

        foreach (var f in Directory.GetFiles(dir, "*.ttpf").OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
        {
            var name = Path.GetFileName(f);
            string stamp;
            try
            {
                var info = new FileInfo(f);
                stamp = info.Length + "|" + info.LastWriteTimeUtc.Ticks;
            }
            catch { continue; }
            var cache = Path.Combine(CacheDir, name + ".json");
            var one = ReadCache(cache, stamp);

            if (one == null)
            {
                log?.Invoke(LeiMeng.Core.I18n.T("正在读 ") + name + LeiMeng.Core.I18n.T(" 的纹理目录（大库要十几秒）…"));
                one = new Dictionary<ulong, SlotInfo>();
                try
                {
                    using var store = TtpFStore.Open(f);
                    foreach (var t in store.Textures)
                        one[t.Hash] = new SlotInfo { Store = name, Index = t.Index, W = t.Width, H = t.Height, Dxgi = t.Dxgi };
                }
                catch (Exception ex)
                {
                    Logger.Warn(LeiMeng.Core.I18n.T("[定位] 读 ") + name + LeiMeng.Core.I18n.T(" 失败：") + ex.Message);
                    continue;
                }
                WriteCache(cache, stamp, one);
            }
            foreach (var kv in one) map[kv.Key] = kv.Value;
        }
        _index = map;
    }

    private static Dictionary<ulong, SlotInfo>? ReadCache(string cache, string stamp)
    {
        try
        {
            if (!File.Exists(cache)) return null;
            using var doc = JsonDocument.Parse(File.ReadAllText(cache));
            if (!doc.RootElement.TryGetProperty("stamp", out var st) || st.ValueKind != JsonValueKind.String) return null;
            if (!string.Equals(st.GetString(), stamp, StringComparison.Ordinal)) return null;
            if (!doc.RootElement.TryGetProperty("map", out var mp) || mp.ValueKind != JsonValueKind.Object) return null;
            var one = new Dictionary<ulong, SlotInfo>();
            foreach (var p in mp.EnumerateObject())
            {
                if (!ulong.TryParse(p.Name, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var h)) continue;
                var parts = (p.Value.GetString() ?? "").Split('|');
                if (parts.Length < 4) continue;
                one[h] = new SlotInfo
                {
                    Store = Path.GetFileName(cache).Substring(0, Path.GetFileName(cache).Length - 5),
                    Index = int.TryParse(parts[0], out var i) ? i : 0,
                    W = int.TryParse(parts[1], out var w) ? w : 0,
                    H = int.TryParse(parts[2], out var hh) ? hh : 0,
                    Dxgi = int.TryParse(parts[3], out var d) ? d : 0,
                };
            }
            return one.Count > 0 ? one : null;
        }
        catch { return null; }
    }

    private static void WriteCache(string cache, string stamp, Dictionary<ulong, SlotInfo> one)
    {
        try
        {
            var obj = new Dictionary<string, object>
            {
                ["stamp"] = stamp,
                ["map"] = one.ToDictionary(kv => kv.Key.ToString("x16"),
                    kv => kv.Value.Index + "|" + kv.Value.W + "|" + kv.Value.H + "|" + kv.Value.Dxgi),
            };
            File.WriteAllText(cache, JsonSerializer.Serialize(obj));
        }
        catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("[定位] 写 hash 缓存失败：") + ex.Message); }
    }

    /// <summary>一个纹理槽的定位结果（PedBinding 便于直接复用部件表 / MMD 批量那套）。</summary>
    public static List<PedBinding> Locate(string gameDir, string keyword, Action<string>? log = null)
    {
        var hits = new List<PedBinding>();
        if (string.IsNullOrWhiteSpace(gameDir)) return hits;

        var drawables = new List<DrawableHit>();
        var scanned = new List<string>();
        foreach (var archName in new[] { "packs.rpf", "data.rpf" })
        {
            var arch = Path.Combine(gameDir.TrimEnd('\\'), archName);
            if (!File.Exists(arch)) continue;
            var r = RpfEngine.SearchDrawables(arch, keyword);
            scanned.Add(archName + (r.ok ? " " + r.hits.Count + LeiMeng.Core.I18n.T(" 条") : "：" + r.message));
            if (r.ok) drawables.AddRange(r.hits);
        }
        log?.Invoke(LeiMeng.Core.I18n.T("drawable 搜索 —— ") + string.Join(" · ", scanned));
        if (drawables.Count == 0) return hits;

        // 同一物件有 LOD0/LOD1/小件三条同名 drawable，只读第一条
        var uniq = new List<DrawableHit>();
        var seenName = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var d in drawables)
            if (seenName.Add(d.Name)) uniq.Add(d);

        var rebuilt = false;
        var seenSlot = new HashSet<string>();
        var tried = 0;
        foreach (var d in uniq)
        {
            if (hits.Count >= 200) break;   // v1.25.3：60 条容易被 fr1（女款）占满，mr1（男款）挤不进来
            if (_index.Count == 0 && !rebuilt) { BuildIndex(gameDir, log); rebuilt = true; }
            tried++;
            var m = RpfEngine.Materials(d.Archive, d.Entry);
            if (!m.ok) continue;
            foreach (var (slot, key) in m.binds)
            {
                if (!ulong.TryParse(key, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var h)) continue;
                if (!_index.TryGetValue(h, out var at)) continue;
                if (!seenSlot.Add(at.Store.ToLowerInvariant() + "#" + at.Index)) continue;
                hits.Add(new PedBinding
                {
                    Drawable = d.Name,
                    Part = d.Name,
                    Store = at.Store,
                    Index = at.Index,
                    Width = at.W,
                    Height = at.H,
                    Dxgi = at.Dxgi,
                    Slot = slot,
                });
            }
        }
        log?.Invoke(LeiMeng.Core.I18n.T("读了 ") + tried + "/" + uniq.Count + LeiMeng.Core.I18n.T(" 条 drawable，定位到 ") + hits.Count + LeiMeng.Core.I18n.T(" 个纹理槽"));
        hits.Sort((a, b) =>
        {
            var c = b.Writable.CompareTo(a.Writable);
            if (c != 0) return c;
            c = b.Width.CompareTo(a.Width);
            return c != 0 ? c : a.Index.CompareTo(b.Index);
        });
        return hits;
    }
}
