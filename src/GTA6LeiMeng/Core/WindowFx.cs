using System.Diagnostics;
using System.Runtime.InteropServices;

namespace LeiMeng.Core;

/// <summary>v1.8.4：无边框全屏 —— 把游戏窗口的标题栏与边框去掉，按显示器铺满。</summary>
public static class WindowFx
{
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    public struct MONITORINFO { public int cbSize; public RECT rcMonitor; public RECT rcWork; public uint dwFlags; }

    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int idx);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int idx, int val);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
    [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr mon, ref MONITORINFO mi);

    const int GWL_STYLE = -16;
    const int WS_CAPTION = 0x00C00000, WS_THICKFRAME = 0x00040000, WS_SYSMENU = 0x00080000,
              WS_MINIMIZEBOX = 0x00020000, WS_MAXIMIZEBOX = 0x00010000;
    const uint SWP_FRAMECHANGED = 0x0020, SWP_SHOWWINDOW = 0x0040, SWP_NOZORDER = 0x0004;

    static IntPtr _hwnd;
    static int _pid;                 // v1.34.26：_hwnd 属于哪个进程（HWND 复用也不会误判成旧窗口）
    static IntPtr _windowedFor;      // v1.15.0：已经改成带标题栏窗口的那个 hwnd（同一个窗口只处理一次）
    static int _windowedPid;
    static int _savedStyle;
    static RECT _savedRect;
    static bool _applied;

    public static bool Applied => _applied;

    /// <summary>找游戏窗口（victory / game_scarlett_master / darner 都算）。</summary>
    public static IntPtr FindGame()
    {
        foreach (var p in Process.GetProcesses())
        {
            try
            {
                var mh = p.MainWindowHandle;
                if (mh == IntPtr.Zero || !IsWindow(mh)) continue;
                var n = p.ProcessName.ToLowerInvariant();
                // v1.28.4：larp 层自己就是窗口进程（larp.exe），不认它全屏永远套不上
                // v1.33.8：Vodka 层是 vodka.exe（原生启动器 vodka-launcher.exe 不算）
                if (n.Contains("victory") || n.Contains("scarlett") || n.Contains("darner") || n.Contains("larp")
                    || (n.Contains("vodka") && !n.Contains("launcher")))
                    return mh;
            }
            catch { }
        }
        return IntPtr.Zero;
    }

    public static (bool ok, string message) ApplyFullscreen(bool on)
    {
        try
        {
            var h = FindGame();
            if (h == IntPtr.Zero)
            {
                if (!on) return (true, LeiMeng.Core.I18n.T("游戏还没起来，退出全屏不用做"));
                return (false, LeiMeng.Core.I18n.T("还没找到游戏窗口（游戏加载中，稍后会自己套上）"));
            }

            if (on)
            {
                var pid = PidOf(h);
                if (_applied && _hwnd == h && _pid == pid) return (true, LeiMeng.Core.I18n.T("已经全屏"));
                _hwnd = h;
                _pid = pid;
                _savedStyle = GetWindowLong(h, GWL_STYLE);
                GetWindowRect(h, out _savedRect);
                int style = _savedStyle & ~(WS_CAPTION | WS_THICKFRAME | WS_SYSMENU | WS_MINIMIZEBOX | WS_MAXIMIZEBOX);
                SetWindowLong(h, GWL_STYLE, style);
                var mi = new MONITORINFO();
                mi.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
                var mon = MonitorFromWindow(h, 2);
                RECT r;
                if (mon != IntPtr.Zero && GetMonitorInfo(mon, ref mi)) r = mi.rcMonitor;
                else { GetWindowRect(h, out r); }
                SetWindowPos(h, IntPtr.Zero, r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top,
                             SWP_FRAMECHANGED | SWP_SHOWWINDOW | SWP_NOZORDER);
                _applied = true;
                return (true, LeiMeng.Core.I18n.T("已切成无边框全屏 ") + (r.Right - r.Left) + "x" + (r.Bottom - r.Top));
            }

            if (!_applied) return (true, LeiMeng.Core.I18n.T("当前不是启动器切的全屏，不用还原"));
            SetWindowLong(_hwnd, GWL_STYLE, _savedStyle);
            SetWindowPos(_hwnd, IntPtr.Zero, _savedRect.Left, _savedRect.Top,
                         _savedRect.Right - _savedRect.Left, _savedRect.Bottom - _savedRect.Top,
                         SWP_FRAMECHANGED | SWP_SHOWWINDOW | SWP_NOZORDER);
            _applied = false;
            return (true, LeiMeng.Core.I18n.T("已还原窗口边框"));
        }
        catch (Exception ex)
        {
            return (false, LeiMeng.Core.I18n.T("全屏切换失败：") + ex.Message);
        }
    }

    /// <summary>v1.15.0：把游戏窗口改成带标题栏的普通窗口（1600x900 居中，能拖动 / 最小化 / 拉大小）。
    /// 层自己按显示器铺满且去掉了边框，只能在外面把 WS_CAPTION 家族加回来。同一个 hwnd 只动一次。</summary>
    public static (bool ok, string message) ApplyWindowed()
    {
        try
        {
            var h = FindGame();
            if (h == IntPtr.Zero) return (false, LeiMeng.Core.I18n.T("还没找到游戏窗口"));
            var wpid = PidOf(h);
            if (_windowedFor == h && _windowedPid == wpid) return (true, "");   // 这个窗口已经处理过，用户自己再调就不再抢

            int style = GetWindowLong(h, GWL_STYLE);
            if ((style & WS_CAPTION) != 0)
            {
                _windowedFor = h; _windowedPid = wpid;          // 本来就有标题栏
                return (true, "");
            }

            SetWindowLong(h, GWL_STYLE, style | WS_CAPTION | WS_THICKFRAME | WS_SYSMENU | WS_MINIMIZEBOX | WS_MAXIMIZEBOX);
            var mi = new MONITORINFO();
            mi.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
            var mon = MonitorFromWindow(h, 2);
            RECT r;
            if (mon != IntPtr.Zero && GetMonitorInfo(mon, ref mi)) r = mi.rcWork;   // rcWork 避开任务栏
            else GetWindowRect(h, out r);

            int w = Math.Min(1600, r.Right - r.Left), ht = Math.Min(900, r.Bottom - r.Top);
            int x = r.Left + ((r.Right - r.Left) - w) / 2, y = r.Top + ((r.Bottom - r.Top) - ht) / 2;
            SetWindowPos(h, IntPtr.Zero, x, y, w, ht, SWP_FRAMECHANGED | SWP_SHOWWINDOW | SWP_NOZORDER);
            _windowedFor = h; _windowedPid = wpid;
            _applied = false;                                    // 启动器自己的「无边框全屏」状态已不成立
            return (true, LeiMeng.Core.I18n.T("已改成带标题栏的窗口 ") + w + "x" + ht);
        }
        catch (Exception ex)
        {
            return (false, LeiMeng.Core.I18n.T("窗口化失败：") + ex.Message);
        }
    }

    /// <summary>v1.34.26：游戏退出后它的 HWND 已经失效，但 _applied / _windowedFor 还留着 ——
    /// 于是下一次进游戏时 Tick 看 _applied=true 直接 return，新窗口永远套不上全屏（第一次进是全屏，退出再进就变窗口）。
    /// 每拍先把已经关掉的窗口忘掉，新窗口才会重新 ApplyFullscreen / ApplyWindowed。</summary>
    private static int PidOf(IntPtr h)
    {
        uint pid; GetWindowThreadProcessId(h, out pid); return (int)pid;
    }

    private static void ForgetClosed()
    {
        if (_hwnd != IntPtr.Zero && (!IsWindow(_hwnd) || PidOf(_hwnd) != _pid)) { _hwnd = IntPtr.Zero; _pid = 0; _applied = false; }
        if (_windowedFor != IntPtr.Zero && (!IsWindow(_windowedFor) || PidOf(_windowedFor) != _windowedPid)) { _windowedFor = IntPtr.Zero; _windowedPid = 0; }
    }

    /// <summary>由主界面定时器调用：想要全屏就套上，不想要就还原；想要带标题栏的窗口就加回边框。</summary>
    public static void Tick(bool wantFullscreen, bool wantWindowed)
    {
        ForgetClosed();
        if (wantFullscreen)
        {
            // 同一个窗口已套过就跳过；换了窗口（退出再进）_hwnd != h，会重新套。
            var h = FindGame();
            if (h == IntPtr.Zero) return;
            if (_applied && _hwnd == h && _pid == PidOf(h)) return;
            var rf = ApplyFullscreen(true);
            if (rf.ok && rf.message.Length > 0) Logger.Info(LeiMeng.Core.I18n.T("[显示] ") + rf.message);
            return;
        }

        if (_applied)
        {
            var r = ApplyFullscreen(false);
            if (r.ok) Logger.Info(LeiMeng.Core.I18n.T("[显示] ") + r.message);
        }
        if (!wantWindowed) return;
        var rw = ApplyWindowed();
        if (rw.ok && rw.message.Length > 0) Logger.Info(LeiMeng.Core.I18n.T("[显示] ") + rw.message);
    }
}