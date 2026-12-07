namespace LeiMeng.Core;

/// <summary>v1.28.9：larp 自己的 settings.ini（[picture] 段，103 个选项，F10 菜单写的就是这份）。
/// 与 options.ini 不同，这份文件带大量注释、且 larp 在 F10 里改任何一项都会重写它（保留注释）。
/// 启动器只碰 taa / texture_detail 两个键：逐行原地改、注释与顺序原样保留、LF 换行。
///
/// 为什么要有这两个键：
/// · taa —— larp 的 layer 默认把标题的 TAA 压成 0（play.log 每局都写 `taa 0 (the title's 2)`），
///   TAA 一关，光照与阴影边缘的抖动画出来就是方块状的马赛克。
/// · texture_detail —— 走 Series S 时流送预算只有 3977 MB（Series X 是 6236），
///   预算紧的时候贴图反复装载/丢弃，未落地的那一瞬拿中性灰顶上去 = 场景里闪灰块。
///   每降一档，近处贴图占的显存少约四分之三。</summary>
public static class LarpSettings
{
    /// <summary>taa 的值域（settings.ini:78 的注释：Values: default, 0, 1, 2）。0 是关，1 是标题默认，2 更强。</summary>
    public static readonly string[] Taa = { "default", "0", "1", "2" };

    /// <summary>texture_detail 的值域（settings.ini:62 的注释：default, full, 1 level down, 2 levels down）。</summary>
    public static readonly string[] TextureDetails = { "default", "full", "1 level down", "2 levels down" };

    public static string NormalizeTaa(string? v)
    {
        var s = (v ?? "").Trim();
        foreach (var x in Taa) if (string.Equals(x, s, StringComparison.OrdinalIgnoreCase)) return x;
        return "default";
    }

    public static string NormalizeTextureDetail(string? v)
    {
        var s = (v ?? "").Trim();
        foreach (var x in TextureDetails) if (string.Equals(x, s, StringComparison.OrdinalIgnoreCase)) return x;
        return "default";
    }

    /// <summary>title id 子目录不写死（本机是 data\7952987A，换游戏版本就变）：取 data 下第一个带 settings.ini 的目录。
    /// 找不到返回 null（larp 还没跑过一次时这份文件不存在）。</summary>
    public static string? FileOf(AppConfig cfg)
    {
        foreach (var root in new[] { cfg.LarpHome, cfg.LarpDir })
        {
            if (string.IsNullOrWhiteSpace(root)) continue;
            var data = Path.Combine(root, "data");
            if (!Directory.Exists(data)) continue;
            try
            {
                foreach (var sub in Directory.GetDirectories(data))
                {
                    var f = Path.Combine(sub, "settings.ini");
                    if (File.Exists(f)) return f;
                }
            }
            catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("列 larp data 目录失败：") + ex.Message); }
        }
        return null;
    }

    public static (string taa, string textureDetail, bool exists) Read(AppConfig cfg)
    {
        var taa = "default";
        var td = "default";
        var path = FileOf(cfg);
        if (path == null) return (taa, td, false);
        try
        {
            foreach (var raw in File.ReadAllLines(path))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith(";") || line.StartsWith("#") || line.StartsWith("[")) continue;
                var eq = line.IndexOf('=');
                if (eq <= 0) continue;
                var key = line.Substring(0, eq).Trim().ToLowerInvariant();
                var val = line.Substring(eq + 1).Trim();
                if (key == "taa") taa = NormalizeTaa(val);
                else if (key == "texture_detail") td = NormalizeTextureDetail(val);
            }
        }
        catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("读取 larp settings.ini 失败：") + ex.Message); }
        return (taa, td, true);
    }

    public static (bool ok, string message) Write(AppConfig cfg, string taa, string textureDetail)
    {
        try
        {
            var t = NormalizeTaa(taa);
            var d = NormalizeTextureDetail(textureDetail);
            var path = FileOf(cfg);
            if (path == null) return (false, LeiMeng.Core.I18n.T("还没找到 larp 的 settings.ini（larp 至少跑过一次后才会生成）"));

            var lines = File.ReadAllLines(path).ToList();
            bool tSet = false, dSet = false;
            for (int i = 0; i < lines.Count; i++)
            {
                var line = lines[i].Trim();
                if (line.Length == 0 || line.StartsWith(";") || line.StartsWith("#") || line.StartsWith("[")) continue;
                var eq = line.IndexOf('=');
                if (eq <= 0) continue;
                var key = line.Substring(0, eq).Trim().ToLowerInvariant();
                if (key == "taa") { lines[i] = "taa = " + t; tSet = true; }
                else if (key == "texture_detail") { lines[i] = "texture_detail = " + d; dSet = true; }
            }

            // 缺键时插进 [picture] 段内最后一个键之后（插到文件末尾会落到别的段里，larp 会当成未知键忽略）
            if (!tSet || !dSet)
            {
                int segStart = -1, segEnd = lines.Count;
                for (int i = 0; i < lines.Count; i++)
                {
                    var l = lines[i].Trim();
                    if (!l.StartsWith("[")) continue;
                    if (segStart < 0) { if (string.Equals(l, "[picture]", StringComparison.OrdinalIgnoreCase)) segStart = i; }
                    else { segEnd = i; break; }
                }
                var add = new List<string>();
                if (!tSet) add.Add("taa = " + t);
                if (!dSet) add.Add("texture_detail = " + d);
                if (segStart < 0)
                {
                    lines.Add("");
                    lines.Add("[picture]");
                    lines.AddRange(add);
                }
                else
                {
                    int at = segEnd;
                    while (at > segStart + 1 && lines[at - 1].Trim().Length == 0) at--;
                    lines.InsertRange(at, add);
                }
            }

            File.Copy(path, path + ".leimeng.bak", true);
            // larp 自己写的是 LF，这里保持一致（WriteAllLines 会变 CRLF）
            File.WriteAllText(path, string.Join("\n", lines).TrimEnd('\r', '\n') + "\n");
            return (true, LeiMeng.Core.I18n.T("已写入 larp 画质：taa = ") + t + " · texture_detail = " + d + LeiMeng.Core.I18n.T("（下次启动生效）"));
        }
        catch (Exception ex) { return (false, LeiMeng.Core.I18n.T("写 larp settings.ini 失败：") + ex.Message); }
    }
}
