using System.IO.Compression;
using System.Reflection;

namespace LeiMeng.Core;

/// <summary>
/// v1.33.5：随 exe 一起分发的离线文件。
/// 玩家从 GitHub 下启动器后，forge9 / Kerosene / Menyoo / victory.exe 这几样都要再从上游 release 拉，
/// 国内网络经常拉不动，于是「缺文件用不了」。这些都只有几 MB，直接嵌进 exe：
/// 第一次用到时释放到 plugins\offline，之后断网也能装齐。
/// </summary>
public static class OfflinePack
{
    public static string Dir => Path.Combine(AppPaths.BaseDir, "plugins", "offline");

    private static readonly (string Res, string File)[] Files =
    {
        ("offline/forge9.exe", "forge9.exe"),
        ("offline/victory.exe", "victory.exe"),
        ("offline/kerosene-larp.zip", "kerosene-larp.zip"),
        ("offline/kerosene-victory-darner.zip", "kerosene-victory-darner.zip"),
        ("offline/menyoo-core.zip", "menyoo-core.zip"),
        ("offline/vodka-win64.zip", "vodka-win64.zip"),   // v1.33.8：vodka 层（skuza-oss/vodka）的官方包
    };

    private static int _done;
    private static readonly object Gate = new();

    /// <summary>把内嵌的离线文件释放到磁盘；已存在且大小一致就跳过。返回这次写了几个。</summary>
    public static int Ensure()
    {
        if (Volatile.Read(ref _done) != 0) return 0;
        // v1.33.6：UI 线程可能顺手调到这里（页面取值），绝不能等后台那 30 MB 释放完 ——
        // 拿不到锁就先返回，文件齐不齐由调用方自己判断，绝不让界面卡住。
        if (!Monitor.TryEnter(Gate, 300)) return 0;
        try
        {
            if (_done != 0) return 0;
            _done = 1;
            int wrote = 0;
            try
            {
                Directory.CreateDirectory(Dir);
                var asm = Assembly.GetExecutingAssembly();
                foreach (var item in Files)
                {
                    using var s = asm.GetManifestResourceStream(item.Res);
                    if (s == null) continue;
                    var dst = Path.Combine(Dir, item.File);
                    try { if (File.Exists(dst) && new FileInfo(dst).Length == s.Length) continue; } catch { }
                    var tmp = dst + ".new";
                    using (var f = File.Create(tmp)) s.CopyTo(f);
                    try { File.Delete(dst); } catch { }
                    File.Move(tmp, dst, true);
                    wrote++;
                }
                if (wrote > 0)
                    Logger.Info(I18n.F("离线文件已随启动器释放：{0} 个 → {1}", wrote, Dir));
            }
            catch (Exception ex)
            {
                Logger.Warn(I18n.T("释放离线文件失败：") + ex.Message);
            }
            return wrote;
        }
        finally
        {
            Monitor.Exit(Gate);
        }
    }

    /// <summary>内嵌的 forge9 引擎（真的存在才返回路径）。</summary>
    public static string Forge9
    {
        get
        {
            Ensure();
            var p = Path.Combine(Dir, "forge9.exe");
            return File.Exists(p) ? p : "";
        }
    }

    /// <summary>内嵌的 victory.exe（Foxhound / ReVIctory 的 runner）。</summary>
    public static string VictoryExe
    {
        get
        {
            Ensure();
            var p = Path.Combine(Dir, "victory.exe");
            return File.Exists(p) ? p : "";
        }
    }

    /// <summary>Kerosene 的离线包目录（larp / victory-darner），没有就返回空。</summary>
    public static string KeroseneDir(bool larp)
    {
        Ensure();
        var name = larp ? "larp" : "victory-darner";
        var zip = Path.Combine(Dir, "kerosene-" + name + ".zip");
        var outDir = Path.Combine(Dir, "kerosene", name);
        return Unzip(zip, outDir, Path.Combine(outDir, "mods", "Kerosene.asi"));
    }

    /// <summary>Menyoo 的离线包目录（dxgi.dll + menyooStuff），没有就返回空。</summary>
    public static string MenyooDir()
    {
        Ensure();
        var zip = Path.Combine(Dir, "menyoo-core.zip");
        var outDir = Path.Combine(Dir, "menyoo");
        return Unzip(zip, outDir, Path.Combine(outDir, "dxgi.dll"));
    }

    /// <summary>v1.33.8：vodka 层的官方包目录（vodka.exe / vodka-launcher.exe / D3D12 / dlss …），没有就返回空。</summary>
    public static string VodkaDir()
    {
        Ensure();
        var zip = Path.Combine(Dir, "vodka-win64.zip");
        var outDir = Path.Combine(Dir, "vodka");
        return Unzip(zip, outDir, Path.Combine(outDir, "vodka.exe"));
    }

    private static string Unzip(string zip, string outDir, string marker)
    {
        try
        {
            if (File.Exists(marker)) return outDir;
            if (!File.Exists(zip)) return "";
            if (Directory.Exists(outDir)) { try { Directory.Delete(outDir, true); } catch { } }
            Directory.CreateDirectory(outDir);
            ZipFile.ExtractToDirectory(zip, outDir, true);
            return File.Exists(marker) ? outDir : "";
        }
        catch (Exception ex)
        {
            Logger.Warn(I18n.T("解压离线包失败：") + Path.GetFileName(zip) + " · " + ex.Message);
            return "";
        }
    }
}
