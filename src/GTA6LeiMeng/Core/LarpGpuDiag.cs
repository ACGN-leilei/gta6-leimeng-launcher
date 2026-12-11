using System.Diagnostics;
using System.IO;
using System.Text;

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
    /// <summary>v1.33.11：larp v1.3.1 起官方把「自己的启动设置」搬到 Larp\user.ps1 —— bin\launch.ps1 每次更新
    /// 都被整份替换（README：Do not edit bin\launch.ps1），而 user.ps1 不在任何 zip 里，启动时读、读在脚本自己的
    /// 设置之后。所以 DRED 优先写这里：没有就新建（带 BOM，PowerShell 5.1 才不把注释读成乱码），有就补一行。</summary>
    public static (bool ok, string message) PatchUserPs1(string? larpHome)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(larpHome)) return (false, I18n.T("没有 larp 目录"));
            var dir = larpHome!;
            var ps1 = Path.Combine(dir, "user.ps1");
            var line = "$env:" + DredVar + " = '1'";
            var bom = new UTF8Encoding(true);
            if (File.Exists(ps1))
            {
                var text = File.ReadAllText(ps1);
                if (text.Contains(DredVar, StringComparison.Ordinal)) return (true, I18n.T("user.ps1 已带 DRED"));
                var bak = ps1 + ".before-dred";
                if (!File.Exists(bak)) File.Copy(ps1, bak, false);
                var nl = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
                var tail = nl + "# Leimeng launcher: a device-removed then names the command and shader it stopped on." + nl + line + nl;
                File.WriteAllText(ps1, text.TrimEnd() + tail, bom);
                return (true, I18n.T("user.ps1 已补上 DRED 取证"));
            }
            // 这一版还不认识 user.ps1（v1.3.0 及更早）：交给 launch.ps1 的补丁去处理。
            if (!File.Exists(Path.Combine(dir, "user.example.ps1")))
                return (false, I18n.T("这一版还没有 user.ps1 入口"));
            var head = "# Leimeng launcher: launch settings that survive an update (no zip carries user.ps1)." + "\r\n"
                     + "# DRED: a device-removed then names the command and shader it stopped on." + "\r\n"
                     + line + "\r\n";
            File.WriteAllText(ps1, head, bom);
            return (true, I18n.T("已新建 user.ps1 并写入 DRED 取证"));
        }
        catch (System.Exception ex) { return (false, I18n.T("写 user.ps1 失败：") + ex.Message); }
    }

    public static (bool ok, string message) PatchLaunchScript(string? larpHome)
    {
        // v1.33.11：先写 user.ps1 —— 那是更新不会碰的入口；老版本没有这个入口时才回退去改 launch.ps1。
        var viaUser = PatchUserPs1(larpHome);
        if (viaUser.ok) return viaUser;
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
