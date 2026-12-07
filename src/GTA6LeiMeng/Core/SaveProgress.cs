namespace LeiMeng.Core;

/// <summary>
/// v1.7.7：存档进度探测。
/// GTA6 的进度存在 ASAV 容器里（`SARC0015~*` 大类归档 + `Player~*` 玩家 blob），
/// 正文是加密的，客户端只读得到文件头（41 53 41 56 = "ASAV" + 版本 + 长度 + 时间戳）。
/// 所以「当前章节」「通关情况」只能如实报读不到，不编假数据；能确定的是这份存档里到底有没有进度。
/// </summary>
public static class SaveProgress
{
    public sealed class Info
    {
        public bool HasArc;        // 有 SARC 大类归档（真正的进度数据）
        public bool HasPlayer;     // 有 Player 玩家 blob
        public long ArcBytes;
        public string Note = "";
    }

    public static Info Inspect(string container)
    {
        var info = new Info();
        try
        {
            if (!Directory.Exists(container)) { info.Note = LeiMeng.Core.I18n.T("容器目录不存在"); return info; }
            foreach (var f in Directory.EnumerateFiles(container, "*", SearchOption.AllDirectories))
            {
                long len = 0;
                try { len = new FileInfo(f).Length; } catch { }
                if (f.Contains("SARC0015", StringComparison.OrdinalIgnoreCase))
                {
                    if (len > 64 * 1024) { info.HasArc = true; if (len > info.ArcBytes) info.ArcBytes = len; }
                }
                else if (f.Contains("Player~", StringComparison.OrdinalIgnoreCase) && len > 512)
                {
                    info.HasPlayer = true;
                }
            }
        }
        catch (Exception ex) { info.Note = ex.Message; }
        return info;
    }

    public static string ChapterText(Info i) =>
        i.HasArc ? LeiMeng.Core.I18n.T("读不到 · 存档正文加密") : LeiMeng.Core.I18n.T("这份容器还没有进度");

    public static string ClearText(Info i) =>
        i.HasArc ? LeiMeng.Core.I18n.T("读不到 · 存档正文加密") : LeiMeng.Core.I18n.T("未开始 · 空存档");
}