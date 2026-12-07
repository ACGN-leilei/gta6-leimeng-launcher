using LeiMeng;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace LeiMeng.Core
{
    /// <summary>v1.8.0：把一张图片换成 .ttpf 里指定纹理的 mip0（尺寸不同会自动缩放）。</summary>
    public static class TtpFSwap
    {
        public static (bool ok, string message) Replace(string storePath, int index, string imagePath, string outPath)
        {
            try
            {
                var many = ReplaceMany(storePath, new List<(int, string)> { (index, imagePath) }, outPath);
                if (!many.ok) return (false, many.message);
                Logger.Info($"[贴图] {Path.GetFileName(storePath)} #{index} ← {Path.GetFileName(imagePath)} · {many.message}");
                return (true, LeiMeng.Core.I18n.T("已替换 #") + index + " · " + many.message);
            }
            catch (Exception ex)
            {
                Logger.Error(LeiMeng.Core.I18n.T("[贴图] 替换失败：") + ex);
                return (false, ex.Message);
            }
        }

        /// <summary>
        /// v1.26.0：一次把多张图写进同一个库的多个槽（只整库重压一次）。
        /// items = (纹理下标, PNG 路径)。
        /// </summary>
        public static (bool ok, string message, long bytes) ReplaceMany(string storePath, List<(int index, string imagePath)> items, string outPath)
        {
            try
            {
                // v1.26.0：Repack 是「就地改写已存在的库」，所以目标没有（或大小不符）时先复制一份出来
                try
                {
                    if (!File.Exists(outPath) || new FileInfo(outPath).Length != new FileInfo(storePath).Length)
                    {
                        if (File.Exists(outPath)) File.Delete(outPath);
                        File.Copy(storePath, outPath, true);
                    }
                }
                catch (Exception ex)
                {
                    return (false, LeiMeng.Core.I18n.T("准备目标文件失败：") + ex.Message, 0);
                }
                using var st = TtpFStore.Open(storePath);
                var work = new List<(TtpTexture tex, byte[] blocks)>();
                foreach (var (index, imagePath) in items)
                {
                    if (index < 0 || index >= st.Textures.Count) return (false, LeiMeng.Core.I18n.F("索引越界：库里只有 {0} 条纹理", (st.Textures.Count)), 0);
                    var tex = st.Textures[index];
                    if (!tex.Patchable) return (false, LeiMeng.Core.I18n.F("#{0} {1} 暂时不支持写入（能换 BC1 / BC4 / BC7）", (index), (tex.Format)), 0);
                    byte[] blocks;
                    if (tex.Dxgi is 97 or 98 or 99)
                    {
                        // v1.8.4：BC7 自己不编码，交给 texconv 出 DDS 再取 mip0
                        var enc = DdsEncode.Encode(imagePath, tex.Width, tex.Height, tex.Dxgi);
                        if (!enc.ok) return (false, $"#{index} " + enc.message, 0);
                        blocks = enc.blocks;
                    }
                    else
                    {
                        blocks = TtpFStore.Bc1Encode(LoadRgba(imagePath, tex.Width, tex.Height), tex.Width, tex.Height);
                    }
                    work.Add((tex, blocks));
                }
                var r = st.WriteMany(work, outPath);
                if (!r.ok) return (false, r.message, 0);
                Logger.Info($"[贴图] {Path.GetFileName(storePath)} 批量写入 {work.Count} 条 · {r.message}");
                return (true, LeiMeng.Core.I18n.F("批量写入 {0} 条 · {1}", (work.Count), (r.message)), r.bytes);
            }
            catch (Exception ex)
            {
                Logger.Error(LeiMeng.Core.I18n.T("[贴图] 批量替换失败：") + ex);
                return (false, ex.Message, 0);
            }
        }

        /// <summary>把任意图片缩放成目标尺寸的 32bpp ARGB 原始像素（BC1 编码用）。</summary>
        static byte[] LoadRgba(string imagePath, int width, int height)
        {
            using var src = new Bitmap(imagePath);
            using var bmp = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(src, new Rectangle(0, 0, width, height));
            }
            var rect = new Rectangle(0, 0, width, height);
            var data = bmp.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            int stride = data.Stride;
            var rgba = new byte[width * height * 4];
            var row = new byte[Math.Abs(stride)];
            for (int y = 0; y < height; y++)
            {
                System.Runtime.InteropServices.Marshal.Copy(IntPtr.Add(data.Scan0, y * stride), row, 0, Math.Abs(stride));
                Buffer.BlockCopy(row, 0, rgba, y * width * 4, width * 4);
            }
            bmp.UnlockBits(data);
            return rgba;
        }
    }
}