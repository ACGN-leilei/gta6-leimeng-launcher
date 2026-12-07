using System.Diagnostics;
using System.Runtime.InteropServices;

namespace LeiMeng.Core;

/// <summary>
/// v1.7.0：启动游戏后把游戏窗口的输入法上下文摘掉（ImmAssociateContext(hwnd, NULL)），
/// 中文输入法就不会在游戏里弹候选框抢按键。
/// 游戏窗口可能晚几十秒才建出来，也可能重建（分辨率/切屏），所以按固定间隔复查，直到超时。
/// </summary>
public static class ImeGuard
{
    [DllImport("imm32.dll")]
    private static extern IntPtr ImmAssociateContext(IntPtr hWnd, IntPtr hIMC);

    [DllImport("imm32.dll")]
    private static extern bool ImmAssociateContextEx(IntPtr hWnd, IntPtr hIMC, uint flags);

    private static int _busy;
    private static readonly HashSet<IntPtr> Done = new();

    /// <summary>后台守着游戏窗口出现，出现一次就摘一次输入法。重复调用不会叠加线程。</summary>
    public static void Start(AppConfig cfg, int seconds = 300)
    {
        if (!cfg.SuppressIme) return;
        if (Interlocked.Exchange(ref _busy, 1) == 1) return;
        Task.Run(() =>
        {
            try { Run(seconds); }
            finally { Interlocked.Exchange(ref _busy, 0); }
        });
    }

    private static void Run(int seconds)
    {
        var deadline = DateTime.UtcNow.AddSeconds(seconds);
        while (DateTime.UtcNow < deadline)
        {
            foreach (var name in TrainerService.Candidates)
            {
                Process[] list;
                try { list = Process.GetProcessesByName(name); }
                catch { continue; }
                foreach (var p in list)
                {
                    IntPtr h;
                    try { h = p.MainWindowHandle; }
                    catch { continue; }
                    if (h == IntPtr.Zero) continue;
                    if (Suppress(h)) Logger.Info($"[输入法] 已关闭 {p.ProcessName}.exe 的中文输入法（窗口 {h}）");
                }
            }
            Thread.Sleep(1500);
        }
    }

    private static bool Suppress(IntPtr hwnd)
    {
        lock (Done)
        {
            if (Done.Contains(hwnd)) return false;
        }
        try
        {
            ImmAssociateContext(hwnd, IntPtr.Zero);
            ImmAssociateContextEx(hwnd, IntPtr.Zero, 0);
        }
        catch { return false; }
        lock (Done) { Done.Add(hwnd); }
        return true;
    }
}
