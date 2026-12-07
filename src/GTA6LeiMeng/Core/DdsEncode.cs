using System.Diagnostics;
using System.IO;

namespace LeiMeng.Core;

/// <summary>
/// v1.8.4：BC7 / BC4 编码。启动器自己只写得动 BC1，BC7 交给微软的 texconv（DirectXTex）。
/// 找不到就按镜像下载一份放到 MODS\_state\texconv.exe，之后复用。
/// </summary>
public static class DdsEncode
{
    const string Url = "https://github.com/microsoft/DirectXTex/releases/download/may2026/texconv.exe";

    public static string TexconvPath()
    {
        var cand = new[]
        {
            Path.Combine(AppPaths.BaseDir, "bin", "texconv.exe"),
            Path.Combine(AppPaths.StateDir, "texconv.exe"),
            @"E:\GTA6LeiMengLauncher\work\bin\texconv.exe",
        };
        foreach (var c in cand) if (File.Exists(c)) return c;

        try
        {
            AppPaths.EnsureDirs();
            var dst = Path.Combine(AppPaths.StateDir, "texconv.exe");
            var mirror = AppConfig.Load().Mirror;
            var url = (string.IsNullOrWhiteSpace(mirror) ? "" : mirror.TrimEnd('/') + "/") + Url;
            Logger.Info(LeiMeng.Core.I18n.T("[贴图] 下载 texconv：") + url);
            using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
            var bytes = http.GetByteArrayAsync(url).GetAwaiter().GetResult();
            File.WriteAllBytes(dst, bytes);
            Logger.Ok(LeiMeng.Core.I18n.T("[贴图] texconv 已就位：") + dst + "（" + bytes.Length + LeiMeng.Core.I18n.T(" 字节）"));
            return dst;
        }
        catch (Exception ex)
        {
            Logger.Error(LeiMeng.Core.I18n.T("[贴图] texconv 下载失败：") + ex.Message);
            return "";
        }
    }

    public static string FormatOf(int dxgi) => dxgi switch
    {
        70 or 71 => "BC1_UNORM",
        72 => "BC1_UNORM_SRGB",
        73 or 74 => "BC4_UNORM",
        75 => "BC4_UNORM_SRGB",
        98 => "BC7_UNORM",
        99 => "BC7_UNORM_SRGB",
        _ => "",
    };

    public static int BlockBytes(int dxgi) => dxgi is 70 or 71 or 72 or 73 or 74 or 75 ? 8 : 16;

    /// <summary>把任意图片编码成目标格式的 mip0 块数据。</summary>
    public static (bool ok, byte[] blocks, string message) Encode(string imagePath, int w, int h, int dxgi)
    {
        var fmt = FormatOf(dxgi);
        if (fmt.Length == 0) return (false, null!, "dxgi " + dxgi + LeiMeng.Core.I18n.T(" 没有对应编码器"));
        var exe = TexconvPath();
        if (exe.Length == 0) return (false, null!, LeiMeng.Core.I18n.T("缺少 texconv.exe（没下载下来）"));

        // 用启动器自己的 state 目录当临时区：系统 temp 在部分机器上不可写
        AppPaths.EnsureDirs();
        var dir = Path.Combine(AppPaths.StateDir, "bc7-" + Guid.NewGuid().ToString("N").Substring(0, 8));
        Directory.CreateDirectory(dir);
        try
        {
            var src = Path.Combine(dir, "in.png");
            using (var bmp = new Bitmap(imagePath))
            using (var fit = new Bitmap(w, h))
            {
                using (var g = System.Drawing.Graphics.FromImage(fit))
                {
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                    g.DrawImage(bmp, new Rectangle(0, 0, w, h));
                }
                fit.Save(src, System.Drawing.Imaging.ImageFormat.Png);
            }

            var psi = new ProcessStartInfo(exe)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                WorkingDirectory = dir,
            };
            foreach (var a in new[] { "-y", "-f", fmt, "-m", "1", "-w", w.ToString(), "-h", h.ToString(), "-o", dir, "-ft", "dds", src })
                psi.ArgumentList.Add(a);
            using var p = Process.Start(psi)!;
            var std = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
            p.WaitForExit(120000);

            var dds = Path.Combine(dir, "in.dds");
            if (!File.Exists(dds)) return (false, null!, LeiMeng.Core.I18n.T("texconv 没产出 dds：") + std.Trim().Split('\n').LastOrDefault());
            var bytes = File.ReadAllBytes(dds);
            if (bytes.Length < 128 || bytes[0] != (byte)'D' || bytes[1] != (byte)'D' || bytes[2] != (byte)'S')
                return (false, null!, LeiMeng.Core.I18n.T("dds 头不对"));
            int header = 128;
            var fourcc = System.Text.Encoding.ASCII.GetString(bytes, 84, 4);
            if (fourcc == "DX10") header = 148;
            int bw = (w + 3) / 4, bh = (h + 3) / 4;
            int need = bw * bh * BlockBytes(dxgi);
            if (bytes.Length - header < need) return (false, null!, LeiMeng.Core.I18n.T("dds 数据不足（") + (bytes.Length - header) + " < " + need + "）");
            var mip0 = new byte[need];
            Buffer.BlockCopy(bytes, header, mip0, 0, need);
            return (true, mip0, "texconv " + fmt + " " + w + "x" + h);
        }
        catch (Exception ex)
        {
            return (false, null!, ex.Message);
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }
}