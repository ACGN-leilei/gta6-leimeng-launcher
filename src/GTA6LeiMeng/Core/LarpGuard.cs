using System.Diagnostics;

namespace LeiMeng.Core;

/// <summary>v1.27.0 / v1.34.1：NVIDIA 着色器堆自检 —— larp.exe 与 vodka.exe 两层都管。
/// 不设时拿到的是驱动默认 512 MiB，玩着玩着就被撑爆：exit -2005270523 / 0x887A0005 Device Removed。
/// 实测（用户 m36377）：Vodka 用默认 512 MiB 玩 10 多分钟崩，larp 用 1024 MiB 玩 30 多分钟崩 —— 同一条路。
/// 官方帮助写明只接受 1024 或 2048 MiB，长时段玩要 2048。
/// 设它需要管理员权限，所以启动前查一次、之后复查即可。</summary>
public static class LarpGuard
{
    /// <summary>要设到的堆大小：官方只接受 1024 或 2048，长时段玩用 2048。</summary>
    public const int HeapMb = 2048;

    /// <summary>驱动默认值（从没设过 profile 时就是这个，撑不住长时段）。</summary>
    public const int DriverDefaultMb = 512;

    /// <summary>查询：larp.exe 与（装了的话）vodka.exe 两个 profile 一起看。不需要管理员。</summary>
    public static (bool ok, string text) Query(AppConfig cfg)
    {
        var exe = LauncherActions.LarpExe(cfg);
        if (!File.Exists(exe)) return (false, LeiMeng.Core.I18n.T("没找到 larp.exe：") + exe);
        var vod = LauncherActions.VodkaExe(cfg);
        var hasVod = File.Exists(vod);
        var args = hasVod ? "nv-profile --exe \"" + vod + "\"" : "nv-profile";
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = exe,
                Arguments = args,
                WorkingDirectory = Path.GetDirectoryName(exe)!,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            using var p = Process.Start(psi);
            if (p == null) return (false, LeiMeng.Core.I18n.T("起不来 larp.exe"));
            var text = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
            if (!p.WaitForExit(8000))
            {
                try { p.Kill(); } catch { }
                return (false, LeiMeng.Core.I18n.T("查询着色器堆超时"));
            }
            var okLarp = LineSays(text, "larp.exe: profile", HeapMb);
            var okVod = !hasVod || LineSays(text, "vodka.exe: profile", HeapMb);
            return (okLarp && okVod, text.Trim());
        }
        catch (Exception ex) { return (false, LeiMeng.Core.I18n.T("查询着色器堆失败：") + ex.Message); }
    }

    /// <summary>在输出里找形如 "vodka.exe: profile ... shader heap 2048 MiB" 的那一行，判断堆是不是 mb。</summary>
    private static bool LineSays(string text, string tag, int mb)
    {
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.IndexOf(tag, StringComparison.OrdinalIgnoreCase) < 0) continue;
            return line.Contains("shader heap " + mb + " MiB", StringComparison.OrdinalIgnoreCase);
        }
        return false;
    }

    /// <summary>确保堆是 2048 MiB（larp 与 vodka 一起设）：没设就提权设一次，再复查。返回 (是否已就位, 说明)。</summary>
    public static (bool ok, string message) Ensure(AppConfig cfg)
    {
        var first = Query(cfg);
        if (first.ok) return (true, I18n.T("着色器堆已就位（") + HeapMb + " MiB · larp + vodka)");

        var exe = LauncherActions.LarpExe(cfg);
        if (!File.Exists(exe)) return (false, LeiMeng.Core.I18n.T("没找到 larp.exe：") + exe);
        var vod = LauncherActions.VodkaExe(cfg);
        var hasVod = File.Exists(vod);
        // --mb 按 basename 安装：主 exe（larp.exe）+ --exe 指定的额外 exe（vodka.exe）一起写
        var args = "nv-profile --mb " + HeapMb + (hasVod ? " --exe \"" + vod + "\"" : "");
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = exe,
                Arguments = args,
                WorkingDirectory = Path.GetDirectoryName(exe)!,
                UseShellExecute = true,
                Verb = "runas"
            };
            using var p = Process.Start(psi);
            p?.WaitForExit(30000);
        }
        catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("提权设置着色器堆失败（可能取消了 UAC）：") + ex.Message); }

        var again = Query(cfg);
        if (again.ok)
            return (true, LeiMeng.Core.I18n.T("已把 NVIDIA 着色器堆设为 ") + HeapMb + " MiB"
                + (hasVod ? LeiMeng.Core.I18n.T("（larp.exe 与 vodka.exe 都已写入）") : ""));
        return (false, LeiMeng.Core.I18n.T("着色器堆还没设上：") + again.text);
    }
}
