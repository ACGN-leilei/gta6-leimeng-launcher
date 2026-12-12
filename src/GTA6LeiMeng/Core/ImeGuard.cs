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

    // v1.33.8：光摘上下文还不够 —— 中文输入法会重新挂上，顺手把窗口线程的输入法切到英文
    [DllImport("user32.dll")]
    private static extern IntPtr PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern IntPtr LoadKeyboardLayout(string pwszKLID, uint flags);

    private const uint WM_INPUTLANGCHANGEREQUEST = 0x0050;
    private const uint KLF_ACTIVATE = 0x0001;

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
                    if (Suppress(h)) Logger.Info($"[输入法] 已关闭 {p.ProcessName}.exe 的中文输入法、并切到英文（窗口 {h}）");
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
            // v1.33.8：把这一窗口的输入法切到英文（ENG），中文输入法就不会在游戏里弹候选框
            var hkl = LoadKeyboardLayout("00000409", KLF_ACTIVATE);
            if (hkl != IntPtr.Zero) PostMessage(hwnd, WM_INPUTLANGCHANGEREQUEST, IntPtr.Zero, hkl);
        }
        catch { return false; }
        lock (Done) { Done.Add(hwnd); }
        return true;
    }
}
