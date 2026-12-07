using System;
using System.IO;

namespace LeiMeng.Core
{
    /// <summary>
    /// larp 的着色器 / 管线缓存（&lt;LarpDir&gt;\cache）。
    /// 上游文档 setup-and-quickstart.md:99 写明：换显卡驱动或换 larp.exe 之后必须删掉它，
    /// 旧的 DXIL / 管线 blob 会被继续加载，画面出现阶梯状马赛克、灰块与明暗跳。
    /// </summary>
    public static class LarpCache
    {
        public static string DirOf(AppConfig cfg) => Path.Combine(cfg.LarpDir, "cache");

        /// <summary>缓存规模与最新写入时间。</summary>
        public static (long mb, DateTime newest, bool exists) Inspect(AppConfig cfg)
        {
            var dir = DirOf(cfg);
            if (!Directory.Exists(dir)) return (0, DateTime.MinValue, false);
            long bytes = 0;
            var newest = DateTime.MinValue;
            try
            {
                foreach (var f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
                {
                    var fi = new FileInfo(f);
                    bytes += fi.Length;
                    if (fi.LastWriteTimeUtc > newest) newest = fi.LastWriteTimeUtc;
                }
            }
            catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("读 larp 缓存失败：") + ex.Message); }
            return (bytes / (1024 * 1024), newest, true);
        }

        /// <summary>
        /// 缓存比 larp.exe 旧 ⇒ 是别的版本编的，larp 会边玩边重编，画面降级。
        /// </summary>
        public static bool IsStale(AppConfig cfg, out string detail)
        {
            detail = "";
            var (mb, newest, exists) = Inspect(cfg);
            if (!exists) { detail = LeiMeng.Core.I18n.T("缓存不存在（下次启动会重新编译，约 10–15 分钟）"); return false; }
            var exe = Path.Combine(cfg.LarpDir, "bin", "larp.exe");
            if (!File.Exists(exe)) { detail = LeiMeng.Core.I18n.T("缓存 ") + mb + " MB"; return false; }
            var exeTime = File.GetLastWriteTimeUtc(exe);
            if (newest < exeTime)
            {
                detail = LeiMeng.Core.I18n.T("缓存 ") + mb + LeiMeng.Core.I18n.T(" MB，比 larp.exe 旧（") + newest.ToLocalTime().ToString("MM-dd HH:mm")
                       + " < " + exeTime.ToLocalTime().ToString("MM-dd HH:mm") + LeiMeng.Core.I18n.T("）→ 建议清空后第一次进游戏等进度条走完");
                return true;
            }
            detail = LeiMeng.Core.I18n.T("缓存 ") + mb + LeiMeng.Core.I18n.T(" MB，与 larp.exe 同版本");
            return false;
        }

        /// <summary>删掉整个 cache 目录（不碰 data 里的存档与设置）。</summary>
        public static (bool ok, string message) Clear(AppConfig cfg)
        {
            var dir = DirOf(cfg);
            if (!Directory.Exists(dir)) return (true, LeiMeng.Core.I18n.T("缓存本来就不存在"));
            var (mb, _, _) = Inspect(cfg);
            try
            {
                Directory.Delete(dir, true);
                return (true, LeiMeng.Core.I18n.T("已清空 larp 管线缓存（释放 ") + mb + LeiMeng.Core.I18n.T(" MB）· 下次启动会重新编译约 8 万条，窗口顶部有进度条，编完才接受输入"));
            }
            catch (Exception ex)
            {
                return (false, LeiMeng.Core.I18n.T("清空失败（可能 larp 还开着）：") + ex.Message);
            }
        }
    }
}
