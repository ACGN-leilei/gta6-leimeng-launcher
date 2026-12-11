using System.Diagnostics;
using System.IO;

namespace LeiMeng.Core;

/// <summary>v1.33.7 补丁8：闪退取证。larp 自己的设备移除日志里就写着
/// 「no breadcrumbs: device-removed data is off (LARP_D3D12_DRED=1 records the command each list
/// stopped at and the faulting address)」—— 不开这个变量，0x887A0005 / 0x887A0006 闪退只留下
/// 「设备被移除」，没有出错的那条 GPU 命令。启动器给两条启动路径都带上它：
/// 「启动游戏吧」直跑 larp.exe（ApplyEnv），兼容层页的 series-x.cmd（PatchLaunchScript）。</summary>
public static class LarpGpuDiag
{
    public const string DredVar = "LARP_D3D12_DRED";

    /// <summary>直跑 larp.exe 的路径：环境变量直接塞进进程，开销可以忽略（只在设备移除时取数据）。</summary>
    public static void ApplyEnv(ProcessStartInfo psi)
    {
        try
        {
            psi.Environment[DredVar] = "1";
            Logger.Info("[larp] 已开启 DRED 取证（闪退时驱动会记下出错的那条 GPU 命令）");
        }
        catch (System.Exception ex) { Logger.Warn("[larp] DRED 环境变量设置失败：" + ex.Message); }
    }

    /// <summary>原生入口（series-x.cmd → bin\launch.ps1）：脚本第一步就把继承来的 LARP_* 全删掉，
    /// 外面设的环境变量进不去，只能往脚本里补一行。找不到锚点行就原样不动。</summary>
    public static (bool ok, string message) PatchLaunchScript(string? larpHome)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(larpHome)) return (false, I18n.T("没有 larp 目录"));
            var ps1 = Path.Combine(larpHome!, "bin", "launch.ps1");
            if (!File.Exists(ps1)) return (false, I18n.T("没有 bin\\launch.ps1"));
            var text = File.ReadAllText(ps1);
            if (text.Contains(DredVar, System.StringComparison.Ordinal))
                return (true, I18n.T("launch.ps1 已带 DRED"));
            const string anchor = "$env:LARP_TRAINER = '1'";
            if (!text.Contains(anchor, System.StringComparison.Ordinal))
                return (false, I18n.T("launch.ps1 里没找到 LARP_TRAINER 行，没动它"));
            var nl = text.Contains("\r\n", System.StringComparison.Ordinal) ? "\r\n" : "\n";
            var bak = ps1 + ".before-dred";
            if (!File.Exists(bak)) File.Copy(ps1, bak, false);
            var patched = text.Replace(anchor, anchor + nl + "$env:" + DredVar + " = '1'",
                System.StringComparison.Ordinal);
            File.WriteAllText(ps1, patched);
            return (true, I18n.T("launch.ps1 已补上 DRED 取证"));
        }
        catch (System.Exception ex) { return (false, I18n.T("改 launch.ps1 失败：") + ex.Message); }
    }
}
