using System.Reflection;

namespace LeiMeng.Core;

/// <summary>
/// v1.33.4：内置修改器（gta6-mod-sdk 宿主 + 雷萌桥）随 exe 一起分发。
/// 以前这两支 DLL 只放在开发机的 plugins\mod-sdk 里，开源后玩家手上没有 ——
/// 修改器页全灰、游戏里按 F5 也不出菜单。现在把它们嵌进 exe，启动时缺什么补什么。
/// </summary>
public static class ModPack
{
    /// <summary>(嵌入资源名, 释放到 plugins\mod-sdk 下的文件名)</summary>
    public static readonly (string Res, string File)[] Files =
    {
        ("mod-sdk/gta6-mod-sdk.dll", "gta6-mod-sdk.dll"),
        ("mod-sdk/LeimengBridge.dll", "LeimengBridge.dll"),
    };

    /// <summary>plugins\mod-sdk 的绝对路径（启动器目录下）。</summary>
    public static string Dir => Path.Combine(AppPaths.BaseDir, "plugins", "mod-sdk");

    private static int _done;

    /// <summary>
    /// 把缺失或大小不对的 DLL 从 exe 里释放到 plugins\mod-sdk\。返回这次写出了几个。
    /// 只在第一次调用时做事（后面直接返回 0），可以放心在属性里调。
    /// </summary>
    public static int Ensure()
    {
        if (Interlocked.Exchange(ref _done, 1) == 1) return 0;
        int wrote = 0;
        try
        {
            var asm = Assembly.GetExecutingAssembly();
            Directory.CreateDirectory(Dir);
            foreach (var (res, file) in Files)
            {
                using var src = asm.GetManifestResourceStream(res);
                if (src == null) continue;
                var dst = Path.Combine(Dir, file);
                if (File.Exists(dst) && new FileInfo(dst).Length == src.Length) continue;
                try
                {
                    // 游戏把 DLL 映射住时覆盖会抛 IOException：先挪成 .old 再写新文件
                    if (File.Exists(dst))
                    {
                        var old = dst + ".old";
                        try { if (File.Exists(old)) File.Delete(old); File.Move(dst, old); } catch { }
                    }
                    using var fs = File.Create(dst);
                    src.CopyTo(fs);
                    wrote++;
                }
                catch (Exception ex)
                {
                    Logger.Warn(LeiMeng.Core.I18n.T("释放内置修改器失败：") + file + " · " + ex.Message);
                }
            }
            if (wrote > 0)
                Logger.Info(LeiMeng.Core.I18n.T("内置修改器已随启动器释放：") + wrote + LeiMeng.Core.I18n.T(" 个文件 → ") + Dir);
        }
        catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("释放内置修改器失败：") + ex.Message); }
        return wrote;
    }
}
