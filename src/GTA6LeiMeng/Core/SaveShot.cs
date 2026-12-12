using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace LeiMeng.Core;

/// <summary>
/// v1.34.2：游戏内存档缩略图读不出（在游戏自己的 ASAV 加密归档里），
/// 改为游戏运行期间定时抓一张游戏画面，退出时贴给最新那个存档槽，让存档列表里有图可看。
/// </summary>
public static class SaveShot
{
    private static readonly object Gate = new();
    private static bool _watching;

    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr h);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    public static string LivePath => Path.Combine(AppPaths.BaseDir, "saves-thumbs", "live.png");

    /// <summary>进程启动后挂上：每 40 秒抓一次游戏画面，最后一张留到游戏退出。</summary>
    public static void Watch(Process p)
    {
        if (p == null) return;
        lock (Gate)
        {
            if (_watching) return;
            _watching = true;
        }
        Task.Run(() =>
        {
            try
            {
                while (!p.HasExited)
                {
                    Thread.Sleep(40000);
                    Capture(p);
                }
            }
            catch { }
            finally { lock (Gate) _watching = false; }
        });
    }

    private static void Capture(Process p)
    {
        try
        {
            p.Refresh();
            var h = p.MainWindowHandle;
            if (h == IntPtr.Zero || !IsWindowVisible(h) || IsIconic(h)) return;
            if (!GetWindowRect(h, out var r)) return;
            int w = r.Right - r.Left, ht = r.Bottom - r.Top;
            if (w < 320 || ht < 180) return;

            using var full = new Bitmap(w, ht);
            using (var g = Graphics.FromImage(full))
                g.CopyFromScreen(r.Left, r.Top, 0, 0, new Size(w, ht), CopyPixelOperation.SourceCopy);

            var dir = Path.GetDirectoryName(LivePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            using var small = new Bitmap(320, 180);
            using (var g2 = Graphics.FromImage(small))
            {
                g2.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g2.DrawImage(full, 0, 0, 320, 180);
            }
            if (TooFlat(small)) return; // 加载黑屏 / 纯色帧不覆盖（否则缩略图是黑的）
            var tmp = LivePath + ".tmp.png";
            small.Save(tmp, ImageFormat.Png);
            File.Copy(tmp, LivePath, true);
            File.Delete(tmp);
        }
        catch { }
    }

    /// <summary>整张几乎一个颜色（加载黑屏、纯色过场）就当作没抓到。</summary>
    private static bool TooFlat(Bitmap b)
    {
        try
        {
            var first = b.GetPixel(b.Width / 2, b.Height / 2);
            for (int x = 4; x < b.Width; x += b.Width / 8)
                for (int y = 4; y < b.Height; y += b.Height / 8)
                {
                    var q = b.GetPixel(x, y);
                    if (Math.Abs(q.R - first.R) + Math.Abs(q.G - first.G) + Math.Abs(q.B - first.B) > 24) return false;
                }
            return true;
        }
        catch { return false; }
    }

    /// <summary>游戏退出时调用：把最后一张画面贴到最新存档槽的缩略图上。</summary>
    public static string Commit(AppConfig cfg)
    {
        try
        {
            if (!File.Exists(LivePath)) return "";
            var slot = SaveManager.ScanSlots(cfg).FirstOrDefault();
            if (slot == null) return "";
            var dest = SaveManager.ThumbOf(slot);
            var dir = Path.GetDirectoryName(dest);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.Copy(LivePath, dest, true);
            var msg = I18n.F("已把最后一次游戏画面存成缩略图：{0}", slot.SlotLabel);
            Logger.Info(msg);
            return msg;
        }
        catch (Exception ex) { Logger.Warn("存存档缩略图失败：" + ex.Message); return ""; }
    }
}
