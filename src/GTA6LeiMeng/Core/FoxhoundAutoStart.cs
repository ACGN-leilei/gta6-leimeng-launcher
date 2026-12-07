using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace LeiMeng.Core;

/// <summary>
/// Foxhound 启动后，等它窗口里的「开始游戏」可用，再替用户点一下。
/// Foxhound 的按钮是自绘的（UIA 里只有 Pane），所以用 UIA 读它的屏幕矩形，再用真实鼠标点。
/// </summary>
public static class FoxhoundAutoStart
{
    [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] private static extern void mouse_event(uint flags, int dx, int dy, uint data, nint extra);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(nint hWnd);
    [DllImport("user32.dll")] private static extern bool ShowWindow(nint hWnd, int cmd);

    private const uint MouseDown = 0x0002;
    private const uint MouseUp = 0x0004;

    private static int _busy;

    public static void Start(AppConfig cfg, int waitSeconds = 150)
    {
        if (!cfg.AutoClickStart)
        {
            Logger.Info(LeiMeng.Core.I18n.T("[自动开始] 已在设置里关闭自动点「开始游戏」"));
            return;
        }
        if (Interlocked.Exchange(ref _busy, 1) == 1) return;
        Task.Run(() =>
        {
            try { RunCore(cfg, waitSeconds); }
            catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("[自动开始] 失败：") + ex.Message); }
            finally { Interlocked.Exchange(ref _busy, 0); }
        });
    }

    private static void RunCore(AppConfig cfg, int waitSeconds)
    {
        var script = Path.Combine(Path.GetTempPath(), "leimeng-fh-click.ps1");
        try { File.WriteAllText(script, Script, new UTF8Encoding(true)); }
        catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("[自动开始] 写临时脚本失败：") + ex.Message); return; }

        var psi = new ProcessStartInfo("powershell.exe",
            "-NoProfile -ExecutionPolicy Bypass -File \"" + script + "\" -WaitSec " + waitSeconds)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        using var p = Process.Start(psi);
        if (p == null) { Logger.Warn(LeiMeng.Core.I18n.T("[自动开始] 起不来 powershell.exe")); return; }
        var text = p.StandardOutput.ReadToEnd().Trim();
        if (!p.WaitForExit(10000)) return;

        var m = Regex.Match(text, @"CLICK=(-?\d+),(-?\d+)\s+HWND=(\d+)");
        if (!m.Success)
        {
            Logger.Info(LeiMeng.Core.I18n.T("[自动开始] 没等到 Foxhound 的「开始游戏」：") + (text.Length == 0 ? LeiMeng.Core.I18n.T("无输出") : text));
            return;
        }

        var x = int.Parse(m.Groups[1].Value);
        var y = int.Parse(m.Groups[2].Value);
        var hwnd = (nint)long.Parse(m.Groups[3].Value);

        ShowWindow(hwnd, 9);
        SetForegroundWindow(hwnd);
        Thread.Sleep(500);
        SetCursorPos(x, y);
        Thread.Sleep(150);
        mouse_event(MouseDown, 0, 0, 0, 0);
        Thread.Sleep(70);
        mouse_event(MouseUp, 0, 0, 0, 0);

        Logger.Ok(LeiMeng.Core.I18n.T("[自动开始] 已替你在 Foxhound 点「开始游戏」（") + x + "," + y + "）");

        // 点完开始游戏后可能进入「正在编译管线」—— 剩余时间太长就替用户跳过
        FoxhoundCompileSkip.Start(cfg);
    }

    private const string Script = """
param([int]$WaitSec = 150)
$ErrorActionPreference = "SilentlyContinue"
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public class LeimengDpi { [DllImport("user32.dll")] public static extern bool SetThreadDpiAwarenessContext(IntPtr c); }
"@
[LeimengDpi]::SetThreadDpiAwarenessContext([IntPtr](-4)) | Out-Null
$deadline = (Get-Date).AddSeconds($WaitSec)
while ((Get-Date) -lt $deadline) {
    $p = Get-Process Foxhound | Sort-Object StartTime -Descending | Select-Object -First 1
    if ($p -and $p.MainWindowHandle -ne 0) {
        $root = [System.Windows.Automation.AutomationElement]::FromHandle($p.MainWindowHandle)
        if ($root) {
            $cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, LeiMeng.Core.I18n.T("开始游戏"))
            $el = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
            if ($el -and $el.Current.IsEnabled) {
                $r = $el.Current.BoundingRectangle
                if ($r.Width -gt 20 -and $r.X -gt -2000) {
                    $cx = [int]($r.X + $r.Width / 2)
                    $cy = [int]($r.Y + $r.Height / 2)
                    Write-Output ("CLICK=" + $cx + "," + $cy + " HWND=" + $p.MainWindowHandle)
                    exit 0
                }
            }
        }
    }
    Start-Sleep -Milliseconds 700
}
Write-Output "TIMEOUT"
""";
}
