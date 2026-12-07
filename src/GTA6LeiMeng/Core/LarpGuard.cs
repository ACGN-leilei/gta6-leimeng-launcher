using System.Diagnostics;

namespace LeiMeng.Core;

/// <summary>v1.27.0：larp 的 NVIDIA 着色器堆自检。
/// larp 不做这件事时拿到的是驱动的默认 512 MiB —— 一进世界就 exit -2005270523（0x887A0005 Device Removed）。
/// 设好之后 larp.exe nv-profile 会回一行 profile "Larp (shader heap)", shader heap 1024 MiB。
/// 设它需要管理员权限，所以这一步在启动前做一次、之后复查即可。</summary>
public static class LarpGuard
{
    public const int HeapMb = 1024;

    /// <summary>查询当前着色器堆（不需要管理员）。</summary>
    public static (bool ok, string text) Query(AppConfig cfg)
    {
        var exe = LauncherActions.LarpExe(cfg);
        if (!File.Exists(exe)) return (false, LeiMeng.Core.I18n.T("没找到 larp.exe：") + exe);
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = exe,
                Arguments = "nv-profile",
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
            var ok = text.Contains("shader heap " + HeapMb + " MiB", StringComparison.OrdinalIgnoreCase);
            return (ok, text.Trim());
        }
        catch (Exception ex) { return (false, LeiMeng.Core.I18n.T("查询着色器堆失败：") + ex.Message); }
    }

    /// <summary>确保堆是 1024 MiB：没设就提权设一次，再复查。返回 (是否已就位, 说明)。</summary>
    public static (bool ok, string message) Ensure(AppConfig cfg)
    {
        var first = Query(cfg);
        if (first.ok) return (true, I18n.T("着色器堆已就位（") + HeapMb + " MiB)");

        var exe = LauncherActions.LarpExe(cfg);
        if (!File.Exists(exe)) return (false, LeiMeng.Core.I18n.T("没找到 larp.exe：") + exe);
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = exe,
                Arguments = "nv-profile --mb " + HeapMb,
                WorkingDirectory = Path.GetDirectoryName(exe)!,
                UseShellExecute = true,
                Verb = "runas"
            };
            using var p = Process.Start(psi);
            p?.WaitForExit(30000);
        }
        catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("提权设置着色器堆失败（可能取消了 UAC）：") + ex.Message); }

        var again = Query(cfg);
        if (again.ok) return (true, LeiMeng.Core.I18n.T("已把 NVIDIA 着色器堆设为 ") + HeapMb + " MiB");
        return (false, LeiMeng.Core.I18n.T("着色器堆还没设上：") + again.text);
    }
}
