using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace LeiMeng.Core;

/// <summary>
/// Foxhound 首次（或换驱动后）编译管线可能要十几到二十几分钟。
/// 读到「约剩 N 分钟」，只要剩余时间还超过用户设的阈值，就替用户点「跳过：边玩边编译」，
/// 让游戏先跑起来、后续随场景编译。阈值 0 = 从不跳过。
/// </summary>
public static class FoxhoundCompileSkip
{
    [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] private static extern void mouse_event(uint flags, int dx, int dy, uint data, nint extra);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(nint hWnd);
    [DllImport("user32.dll")] private static extern bool ShowWindow(nint hWnd, int cmd);

    private const uint MouseDown = 0x0002;
    private const uint MouseUp = 0x0004;

    private static int _busy;

    public static void Start(AppConfig cfg, int watchSeconds = 2400)
    {
        if (cfg.AutoSkipCompileMinutes <= 0)
        {
            Logger.Info(LeiMeng.Core.I18n.T("[编译跳过] 已关闭（编译剩余多久都等它跑完）"));
            return;
        }
        if (Interlocked.Exchange(ref _busy, 1) == 1) return;
        var minRemain = cfg.AutoSkipCompileMinutes;
        Task.Run(() =>
        {
            try { RunCore(minRemain, watchSeconds); }
            catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("[编译跳过] 失败：") + ex.Message); }
            finally { Interlocked.Exchange(ref _busy, 0); }
        });
    }

    private static void RunCore(int minRemain, int watchSeconds)
    {
        var script = Path.Combine(Path.GetTempPath(), "leimeng-fh-skip.ps1");
        try { File.WriteAllText(script, Script, new UTF8Encoding(true)); }
        catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("[编译跳过] 写临时脚本失败：") + ex.Message); return; }

        var psi = new ProcessStartInfo("powershell.exe",
            "-NoProfile -ExecutionPolicy Bypass -File \"" + script + "\" -MinRemain " + minRemain + " -WatchSec " + watchSeconds)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        using var p = Process.Start(psi);
        if (p == null) { Logger.Warn(LeiMeng.Core.I18n.T("[编译跳过] 起不来 powershell.exe")); return; }
        var text = p.StandardOutput.ReadToEnd().Trim();
        p.WaitForExit(15000);

        if (text.Contains("NOVIEW"))
        {
            Logger.Info(LeiMeng.Core.I18n.T("[编译跳过] 没有出现编译进度页，管线已经是热的"));
            return;
        }

        var m = Regex.Match(text, @"CLICK=(-?\d+),(-?\d+)\s+HWND=(\d+)\s+REMAIN=(\d+)");
        if (!m.Success)
        {
            Logger.Info(LeiMeng.Core.I18n.T("[编译跳过] 结束：") + (text.Length == 0 ? LeiMeng.Core.I18n.T("无输出") : text));
            return;
        }

        var x = int.Parse(m.Groups[1].Value);
        var y = int.Parse(m.Groups[2].Value);
        var hwnd = (nint)long.Parse(m.Groups[3].Value);
        var remain = m.Groups[4].Value;

        ShowWindow(hwnd, 9);
        SetForegroundWindow(hwnd);
        Thread.Sleep(400);
        SetCursorPos(x, y);
        Thread.Sleep(150);
        mouse_event(MouseDown, 0, 0, 0, 0);
        Thread.Sleep(70);
        mouse_event(MouseUp, 0, 0, 0, 0);

        Logger.Ok(LeiMeng.Core.I18n.T("[编译跳过] 管线还约剩 ") + remain + LeiMeng.Core.I18n.T(" 分钟，已替你点「跳过：边玩边编译」，游戏先跑起来（已编译的部分保留，剩下的随场景补）"));
    }

    private const string Script = """
param([int]$MinRemain = 12, [int]$WatchSec = 2400)
$ErrorActionPreference = "SilentlyContinue"
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public class LeimengDpi2 { [DllImport("user32.dll")] public static extern bool SetThreadDpiAwarenessContext(IntPtr c); }
"@
[LeimengDpi2]::SetThreadDpiAwarenessContext([IntPtr](-4)) | Out-Null
$deadline = (Get-Date).AddSeconds($WatchSec)
$sawView = $false
while ((Get-Date) -lt $deadline) {
    $p = Get-Process Foxhound | Sort-Object StartTime -Descending | Select-Object -First 1
    if ($p -and $p.MainWindowHandle -ne 0) {
        $root = [System.Windows.Automation.AutomationElement]::FromHandle($p.MainWindowHandle)
        if ($root) {
            $all = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
            $skip = $null
            $remain = -1
            foreach ($e in $all) {
                $n = $e.Current.Name
                if (-not $n) { continue }
                if ($n -like "*跳过*边玩边编译*") { $skip = $e }
                $sm = [regex]::Match($n, "约剩\s*(\d+)\s*分钟")
                if ($sm.Success) { $remain = [int]$sm.Groups[1].Value }
            }
            if ($null -eq $skip) {
                if ($sawView) { Write-Output "DONE"; exit 0 }
            } else {
                $sawView = $true
                $r = $skip.Current.BoundingRectangle
                $hit = ($remain -ge $MinRemain)
                if ($remain -lt 0) { $hit = $false }
                if ($hit -and $r.Width -gt 20 -and $r.X -gt -2000 -and $skip.Current.IsEnabled) {
                    $cx = [int]($r.X + $r.Width / 2)
                    $cy = [int]($r.Y + $r.Height / 2)
                    Write-Output ("CLICK=" + $cx + "," + $cy + " HWND=" + $p.MainWindowHandle + " REMAIN=" + $remain)
                    exit 0
                }
            }
        }
    }
    Start-Sleep -Milliseconds 2000
}
if ($sawView) { Write-Output "TIMEOUT" } else { Write-Output "NOVIEW" }
""";
}
