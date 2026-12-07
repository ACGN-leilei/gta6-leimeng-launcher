using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace LeiMeng.Core
{
    /// <summary>
    /// v1.8.1：角色部件 → 纹理的映射条目。
    /// 数据取自 forge9 的解包结果（model --materials-json），不是猜的：
    /// 例如 cs_jason_jacketbomber 的 diffusetex 就是 ttdb_peds_1_3.ttpf 第 4892 条。
    /// </summary>
    public sealed class PedBinding
    {
        public string Drawable { get; set; } = "";
        public string Part { get; set; } = "";
        public string Store { get; set; } = "";
        public int Index { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public int Dxgi { get; set; }
        public string Slot { get; set; } = "diffusetex";

        public string Format => Dxgi switch
        {
            70 or 71 or 72 => "BC1",
            73 or 74 or 75 => "BC4",
            76 or 77 or 78 => "BC5",
            82 or 83 or 84 => "BC6H",
            94 or 95 or 96 => "BC3",
            97 or 98 or 99 => "BC7",
            _ => "dxgi" + Dxgi
        };

        /// BC1 / BC4 自己编码；BC7 走 texconv（v1.8.4）
        public bool Writable => Dxgi is 70 or 71 or 72 or 73 or 74 or 75 or 97 or 98 or 99;

        public string Key => Store.ToLowerInvariant() + "#" + Index;

        public string Label => Part + " · " + Store + " #" + Index + "　" + Width + "x" + Height +
                               "　" + Format + (Writable ? "" : LeiMeng.Core.I18n.T("（格式写不了）"));

        public string Haystack => (Part + " " + Drawable + " " + Store + " " + Index + " " + Format).ToLowerInvariant();
    }

    /// <summary>v1.8.1：部件映射表 + MMD 贴图归类。表分两层：内置（已解包确认的名角）+ 缓存（用户扫描后追加）。</summary>
    public static class PedMap
    {
        public static readonly List<PedBinding> BuiltIn = new()
        {
            new PedBinding { Drawable = "cs_jason_jacketbomber_mr1_000_regular_h_hl_long_full", Part = LeiMeng.Core.I18n.T("jason 夹克"),  Store = "ttdb_peds_1_3.ttpf", Index = 4892, Width = 1024, Height = 1024, Dxgi = 72 },
            new PedBinding { Drawable = "cs_jason_legacypedcs_mr1_000_fullbody_ws00_full",     Part = LeiMeng.Core.I18n.T("jason 身体"),  Store = "ttdb_peds_2_3.ttpf", Index = 1673, Width = 256,  Height = 256,  Dxgi = 72 },
            new PedBinding { Drawable = "cs_jason_legacyheadcs_mr1_000_regular_ws00_full",    Part = LeiMeng.Core.I18n.T("jason 头"),    Store = "ttdb_peds_1_3.ttpf", Index = 2611, Width = 256,  Height = 256,  Dxgi = 72 },
            new PedBinding { Drawable = "cs_jason_old_head_mr1_cau_000_o_eyes_full",          Part = LeiMeng.Core.I18n.T("jason 眼睛"),  Store = "ttdb_peds_1_3.ttpf", Index = 884,  Width = 512,  Height = 512,  Dxgi = 99 },
            new PedBinding { Drawable = "cs_lucia_legacypedcs_fr1_000_fullbody_ws00_full",    Part = LeiMeng.Core.I18n.T("lucia 身体"),  Store = "ttdb_peds_2_3.ttpf", Index = 3861, Width = 256,  Height = 256,  Dxgi = 72 },
            new PedBinding { Drawable = "cs_lucia_jacketbiker_fr1_000_regular_c_hl_long_full",  Part = LeiMeng.Core.I18n.T("lucia 夹克"),  Store = "ttdb_peds_1_3.ttpf", Index = 6162, Width = 1024, Height = 1024, Dxgi = 98, Slot = "speculartex" },
            new PedBinding { Drawable = "cs_lucia_legacyheadcs_fr1_001_regular_ws00_full",    Part = LeiMeng.Core.I18n.T("lucia 头"),    Store = "ttdb_peds_2_3.ttpf", Index = 2777, Width = 256,  Height = 256,  Dxgi = 72 },
            new PedBinding { Drawable = "cs_lucia_old_head_fr1_lat_000_o_eyes_full",          Part = LeiMeng.Core.I18n.T("lucia 眼睛"),  Store = "ttdb_peds_0_3.ttpf", Index = 1766, Width = 512,  Height = 512,  Dxgi = 99 },
        };

        public static string CachePath => Path.Combine(AppPaths.StateDir, "pedmap.json");

        private static readonly object Gate = new();
        private static List<PedBinding>? _cache;

        private static List<PedBinding> Cache()
        {
            lock (Gate)
            {
                if (_cache != null) return _cache;
                var list = new List<PedBinding>();
                try
                {
                    if (File.Exists(CachePath))
                        list = JsonSerializer.Deserialize<List<PedBinding>>(File.ReadAllText(CachePath)) ?? new List<PedBinding>();
                }
                catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("读部件表失败：") + ex.Message); }
                _cache = list;
                return _cache;
            }
        }

        /// 内置表 + 缓存表（同一路径去重）
        public static List<PedBinding> All()
        {
            var list = new List<PedBinding>(BuiltIn);
            var seen = new HashSet<string>(list.Select(x => x.Key));
            foreach (var x in Cache())
                if (seen.Add(x.Key)) list.Add(x);
            return list;
        }

        public static PedBinding? Find(string store, int index)
        {
            return All().FirstOrDefault(x => x.Index == index && string.Equals(x.Store, store, StringComparison.OrdinalIgnoreCase));
        }

        /// 按部件名 / drawable 名 / store / 序号查（空格分隔多个关键字，全部命中）
        public static List<PedBinding> Search(string keyword, int max = 80)
        {
            var list = All();
            var kw = (keyword ?? "").Trim().ToLowerInvariant();
            if (kw.Length == 0) return list;
            var parts = kw.Split(new[] { ' ', '\t', ',' }, StringSplitOptions.RemoveEmptyEntries);
            var hit = list.Where(x => parts.All(p => x.Haystack.Contains(p))).ToList();
            // 可写回的排前面，再按尺寸从大到小
            hit.Sort((a, b) =>
            {
                var c = b.Writable.CompareTo(a.Writable);
                if (c != 0) return c;
                c = b.Width.CompareTo(a.Width);
                return c != 0 ? c : a.Index.CompareTo(b.Index);
            });
            return hit.Count > max ? hit.Take(max).ToList() : hit;
        }

        /// <summary>MMD 贴图文件名 → 能换的部件。按包路径判断换谁（characters_male → jason，characters_female → lucia）。</summary>
        public static (PedBinding? target, string why) Classify(string file)
        {
            var full = file.ToLowerInvariant().Replace('/', '\\');
            var female = full.Contains("female") || full.Contains("lucia");
            return Classify(file, female);
        }

        /// <summary>v1.8.3：指定角色归类。male 包里想打 lucia 也能直接指过来。</summary>
        public static (PedBinding? target, string why) Classify(string file, bool female)
        {
            var n = Path.GetFileNameWithoutExtension(file).ToLowerInvariant().Replace('_', ' ').Replace('-', ' ');
            var head = female ? Find("ttdb_peds_2_3.ttpf", 2777) : Find("ttdb_peds_1_3.ttpf", 2611);
            var skin = female ? Find("ttdb_peds_2_3.ttpf", 3861) : Find("ttdb_peds_1_3.ttpf", 4892);
            var body = female ? Find("ttdb_peds_2_3.ttpf", 3861) : Find("ttdb_peds_2_3.ttpf", 1673);
            var eye = female ? Find("ttdb_peds_0_3.ttpf", 1766) : Find("ttdb_peds_1_3.ttpf", 884);
            if (n.Contains("eyebrow")) return (head, LeiMeng.Core.I18n.T("眉毛并进头部贴图"));
            if (n.Contains("eye")) return (eye, LeiMeng.Core.I18n.T("眼睛是 BC7，改不了"));
            if (n.Contains("mouth") || n.Contains("head") || n.Contains("face")) return (head, LeiMeng.Core.I18n.T("头部贴图"));
            if (n.Contains("skirt") || n.Contains("dress"))
                return female ? (skin, LeiMeng.Core.I18n.T("下装贴图")) : (null, LeiMeng.Core.I18n.T("jason 身上没有裙子，这张用不上"));
            if (n.Contains("upper") || n.Contains("jacket") || n.Contains("shirt") || n.Contains("cloth") || n.Contains("top"))
                return (skin, LeiMeng.Core.I18n.T("上衣贴图"));
            if (n.Contains("body") || n.Contains("skin") || n.Contains("leg") || n.Contains("pantyhose"))
                return (body, LeiMeng.Core.I18n.T("身体贴图"));
            return (null, female
                ? LeiMeng.Core.I18n.T("lucia 身上没有这个部位（发饰 / 围裙 / 鞋袜这些在模型里是独立件）")
                : LeiMeng.Core.I18n.T("jason 身上没有这个部位（发饰 / 围裙 / 鞋袜这些在模型里是独立件）"));
        }

        /// <summary>v1.8.4：一张 MMD 贴图要换到谁身上。</summary>
        public enum Actor { Jason, Lucia, Both }

        /// <summary>某个角色身上四个可写的部位：头 / 上衣 / 身体 / 眼睛。</summary>
        private static (PedBinding? head, PedBinding? top, PedBinding? body, PedBinding? eye) Slots(bool female)
        {
            return female
                ? (Find("ttdb_peds_2_3.ttpf", 2777), Find("ttdb_peds_1_3.ttpf", 6162),
                   Find("ttdb_peds_2_3.ttpf", 3861), Find("ttdb_peds_0_3.ttpf", 1766))
                : (Find("ttdb_peds_1_3.ttpf", 2611), Find("ttdb_peds_1_3.ttpf", 4892),
                   Find("ttdb_peds_2_3.ttpf", 1673), Find("ttdb_peds_1_3.ttpf", 884));
        }

        /// <summary>
        /// v1.8.4：一张 MMD 贴图 → 要写回的部件（双主角同时给两个角色）。
        /// 上衣类打到「衣服那张颜色图」上：jason 夹克 #4892 / lucia 夹克 #6162。
        /// </summary>
        public static (List<PedBinding> targets, string why) Plan(string file, Actor actor)
        {
            var list = new List<PedBinding>();
            var n = Path.GetFileNameWithoutExtension(file).ToLowerInvariant().Replace('_', ' ').Replace('-', ' ');
            var hairHit = n.Contains("hair");
            var headHit = n.Contains("eyebrow") || n.Contains("mouth") || n.Contains("head") || n.Contains("face");
            var eyeHit = n.Contains("eye");
            var topHit = n.Contains("upper") || n.Contains("jacket") || n.Contains("shirt") || n.Contains("cloth") ||
                         n.Contains("top") || n.Contains("dress") || n.Contains("skirt") || n.Contains("apron") ||
                         n.Contains("sleeve") || n.Contains("coat");
            var bodyHit = n.Contains("body") || n.Contains("skin") || n.Contains("leg") || n.Contains("pantyhose") || n.Contains("shoe");
            if (hairHit) return (list, LeiMeng.Core.I18n.T("发型在模型里是独立件，没有对应贴图"));
            if (!headHit && !eyeHit && !topHit && !bodyHit)
                return (list, LeiMeng.Core.I18n.T("文件名看不出部位（含 head / upper / body 这类词才行）"));
            if (eyeHit && !headHit && !topHit && !bodyHit)
                return (list, LeiMeng.Core.I18n.T("眼睛是张虹膜小图，MMD 的眼睛贴图对不上"));

            void Take(bool female)
            {
                var s = Slots(female);
                var b = headHit ? s.head : topHit ? s.top : bodyHit ? s.body : null;
                if (b == null || !b.Writable) return;
                if (list.Any(x => x.Key == b.Key)) return;
                list.Add(b);
            }
            if (actor != Actor.Lucia) Take(false);
            if (actor != Actor.Jason) Take(true);
            return list.Count > 0 ? (list, "") : (list, LeiMeng.Core.I18n.T("对上的部位这条贴图写不了（格式或尺寸不支持）"));
        }

        /// 把扫描出来的部件追加进缓存
        public static int AddCache(IEnumerable<PedBinding> list)
        {
            lock (Gate)
            {
                var cur = Cache();
                var seen = new HashSet<string>(All().Select(x => x.Key));
                var added = 0;
                foreach (var x in list)
                {
                    if (string.IsNullOrWhiteSpace(x.Store)) continue;
                    if (!seen.Add(x.Key)) continue;
                    cur.Add(x);
                    added++;
                }
                if (added > 0)
                {
                    try
                    {
                        AppPaths.EnsureDirs();
                        File.WriteAllText(CachePath, JsonSerializer.Serialize(cur, new JsonSerializerOptions
                        {
                            WriteIndented = true,
                            Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
                        }));
                    }
                    catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("写部件表失败：") + ex.Message); }
                }
                return added;
            }
        }
    }
}