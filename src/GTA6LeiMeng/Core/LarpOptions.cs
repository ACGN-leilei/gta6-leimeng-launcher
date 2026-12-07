namespace LeiMeng.Core;

/// <summary>v1.27.0：larp 的 options.ini —— 全文件只认 frame_rate 与 stream_budget 两行。
/// larp 自己的 launch.ps1 见到任何别的键都会直接 throw（"not an option"），
/// 所以写回时逐行原地改、绝不追加未知键，注释与顺序原样保留。</summary>
public static class LarpOptions
{
    public static readonly string[] FrameRates = { "30", "40", "60" };

    /// <summary>stream_budget 的第一项是 default（交给 larp 自己按显卡挑），其余按 MB 传。
    /// 3977 是 larp 给 Series S 的完整预算（等于它就不改），8 GB 卡要压住贴图灰块就用它。</summary>
    public static readonly string[] StreamBudgets = { "default", "2500", "3000", "3500", "3977", "4000" };

    public static string FileOf(AppConfig cfg) => Path.Combine(cfg.LarpDir, "options.ini");

    public static string NormalizeFrameRate(string? v)
    {
        var s = (v ?? "").Trim();
        return FrameRates.Contains(s) ? s : "60";
    }

    public static string NormalizeBudget(string? v)
    {
        var s = (v ?? "").Trim().ToLowerInvariant();
        if (StreamBudgets.Contains(s)) return s;
        // v1.28.15: 手写在 options.ini 里的任意 MB 数都是 larp 认可的合法值，
        // 以前这里不认识就把 3977 静默改写成 2500，等于把满额预算砍掉 1477 MB。
        int mb;
        if (s.Length <= 7 && int.TryParse(s, out mb) && mb >= 256) return s;
        return "default";
    }

    /// <summary>读 options.ini（缺文件就报默认值，exists=false）。</summary>
    public static (string frameRate, string streamBudget, bool exists) Read(AppConfig cfg)
    {
        var fr = "60";
        var sb = "default";
        var path = FileOf(cfg);
        if (!File.Exists(path)) return (fr, sb, false);
        try
        {
            foreach (var raw in File.ReadAllLines(path))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith(";") || line.StartsWith("#")) continue;
                var eq = line.IndexOf('=');
                if (eq <= 0) continue;
                var key = line.Substring(0, eq).Trim().ToLowerInvariant();
                var val = line.Substring(eq + 1).Trim();
                if (key == "frame_rate") fr = NormalizeFrameRate(val);
                else if (key == "stream_budget") sb = NormalizeBudget(val);
            }
        }
        catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("读取 larp options.ini 失败：") + ex.Message); }
        return (fr, sb, true);
    }

    public static (bool ok, string message) Write(AppConfig cfg, string frameRate, string streamBudget)
    {
        try
        {
            var fr = NormalizeFrameRate(frameRate);
            var sb = NormalizeBudget(streamBudget);
            var path = FileOf(cfg);
            var lines = File.Exists(path)
                ? File.ReadAllLines(path).ToList()
                : new List<string> { "; larp options.in", "; frame_rate = 30 | 40 | 60, stream_budget = default | megabytes" };

            bool frSet = false, sbSet = false;
            for (int i = 0; i < lines.Count; i++)
            {
                var line = lines[i].Trim();
                if (line.Length == 0 || line.StartsWith(";") || line.StartsWith("#")) continue;
                var eq = line.IndexOf('=');
                if (eq <= 0) continue;
                var key = line.Substring(0, eq).Trim().ToLowerInvariant();
                if (key == "frame_rate") { lines[i] = "frame_rate = " + fr; frSet = true; }
                else if (key == "stream_budget") { lines[i] = "stream_budget = " + sb; sbSet = true; }
            }
            if (!frSet) lines.Add("frame_rate = " + fr);
            if (!sbSet) lines.Add("stream_budget = " + sb);

            if (File.Exists(path)) File.Copy(path, path + ".leimeng.bak", true);
            // larp 自己写的是 LF 换行，这里保持 LF（WriteAllLines 会变 CRLF）
            File.WriteAllText(path, string.Join("\n", lines).TrimEnd('\r', '\n') + "\n");
            return (true, LeiMeng.Core.I18n.T("已写入 larp 参数：frame_rate = ") + fr + " · stream_budget = " + sb);
        }
        catch (Exception ex) { return (false, LeiMeng.Core.I18n.T("写 options.ini 失败：") + ex.Message); }
    }
}
