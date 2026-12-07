using LeiMeng.Controls;
using LeiMeng.Core;

namespace LeiMeng.Pages;

/// <summary>启动行为：直跑 victory.exe 还是走 Foxhound 界面、要不要替用户点开始游戏、编译管线剩太久要不要跳过。</summary>
public sealed class StartBehaviourDialog : Form
{
    private static readonly string[] Labels = { "不跳过", "剩 5 分钟以上跳", "剩 10 分钟以上跳", "剩 15 分钟以上跳", "剩 20 分钟以上跳" };
    private static readonly int[] Minutes = { 0, 5, 10, 15, 20 };

    private readonly MainForm _host;

    public StartBehaviourDialog(MainForm host)
    {
        _host = host;
        Logger.Info(LeiMeng.Core.I18n.T("[启动行为] 构造进入"));
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(584, 440);
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Color.FromArgb(23, 16, 33);
        DoubleBuffered = true;
        SetStyle(ControlStyles.Opaque, false);

        var direct = new ToggleSwitch { Checked = host.Config.DirectLaunch };
        direct.SetBounds(30, 112, 46, 26);
        direct.CheckedChanged += (_, _) =>
        {
            host.Config.DirectLaunch = direct.Checked;
            host.Config.Save();
            Logger.Info(LeiMeng.Core.I18n.T("直跑 victory.exe（跳过 Foxhound 三步）：") + (direct.Checked ? LeiMeng.Core.I18n.T("开") : LeiMeng.Core.I18n.T("关")));
        };
        Controls.Add(direct);

        var auto = new ToggleSwitch { Checked = host.Config.AutoClickStart };
        auto.SetBounds(30, 182, 46, 26);
        auto.CheckedChanged += (_, _) =>
        {
            host.Config.AutoClickStart = auto.Checked;
            host.Config.Save();
            Logger.Info(LeiMeng.Core.I18n.T("启动后自动点「开始游戏」：") + (auto.Checked ? LeiMeng.Core.I18n.T("开") : LeiMeng.Core.I18n.T("关")));
        };
        Controls.Add(auto);

        var skip = new UiCombo();
        skip.SetBounds(30, 276, 220, 30);
        skip.Items(Labels);
        skip.Value = Labels[IndexOf(host.Config.AutoSkipCompileMinutes)];
        skip.ValueChanged += (_, _) =>
        {
            host.Config.AutoSkipCompileMinutes = Minutes[IndexOf(skip.Value ?? "")];
            host.Config.Save();
            Logger.Info(LeiMeng.Core.I18n.T("[编译跳过] 阈值：") + (host.Config.AutoSkipCompileMinutes <= 0
                ? "不跳过"
                : "剩余 " + host.Config.AutoSkipCompileMinutes + " 分钟以上就跳"));
        };
        Controls.Add(skip);

        var ok = new UiButton { Text = "完成", Style = UiButton.Kind.Primary, IconKind = "check", Height = 36, MinWidth = 96, PadH = 26 };
        ok.SyncWidth();
        ok.SetBounds(Width - 30 - ok.Width, Height - 28 - 36, ok.Width, 36);
        ok.Click += (_, _) => Close();
        Controls.Add(ok);

        var surface = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(23, 16, 33) };
        surface.Paint += (_, pe) => DrawSurface(pe.Graphics);
        Controls.Add(surface);
        surface.SendToBack();

        Logger.Info(LeiMeng.Core.I18n.T("[启动行为] 控件就绪 ") + Width + "x" + Height);
    }

    private static int IndexOf(int minutes)
    {
        var i = Array.IndexOf(Minutes, minutes);
        return i < 0 ? 2 : i;
    }

    private static int IndexOf(string label)
    {
        var i = Array.IndexOf(Labels, label);
        return i < 0 ? 2 : i;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
    }

    private void DrawSurface(Graphics g)
    {
        Theme.Quality(g);
        using (var bg = new SolidBrush(Color.FromArgb(23, 16, 33))) g.FillRectangle(bg, 0, 0, Width, Height);
        using (var pen = new Pen(Theme.Line, 1)) g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        Theme.DrawText(g, "启动行为", Theme.Font(15f, true), Theme.Text, new RectangleF(30, 26, 320, 34));
        Theme.DrawText(g, "点完「启动游戏」之后的动作 · 写入 launcher.config.json",
            Theme.Font(8.5f), Theme.Mute, new RectangleF(30, 62, 520, 24));

        Theme.DrawText(g, "直接启动游戏", Theme.Font(9.5f), Theme.Accent3, new RectangleF(88, 112, 400, 26));
        Theme.DrawText(g, "跳过 Foxhound 的欢迎 → 浏览游戏目录 → 确认，一步进游戏",
            Theme.Font(8.5f), Theme.Mute, new RectangleF(88, 132, 470, 22));
        using (var pen = new Pen(Theme.Line, 1)) g.DrawLine(pen, 30, 166, Width - 60, 166);

        Theme.DrawText(g, "自动点 Foxhound 的「开始游戏」", Theme.Font(9.5f), Theme.Text, new RectangleF(88, 182, 400, 26));
        Theme.DrawText(g, "只在关掉直跑、走 Foxhound 界面时才需要", Theme.Font(8.5f), Theme.Mute, new RectangleF(88, 202, 440, 22));
        using (var pen = new Pen(Theme.Line, 1)) g.DrawLine(pen, 30, 236, Width - 60, 236);

        Theme.DrawText(g, "编译管线剩余多久就自动跳过", Theme.Font(9.5f), Theme.Text, new RectangleF(30, 248, 400, 24));
        Theme.DrawText(g, "只在走 Foxhound 界面时生效。首次或换显卡驱动后 Foxhound 要重编管线（本机实测约剩 12-16 分钟），超过这个值就替你点「跳过：边玩边编译」。",
            Theme.Font(8.5f), Theme.Mute, new RectangleF(30, 316, 524, 44), StringAlignment.Near, StringAlignment.Near, true);
    }

    protected override void WndProc(ref Message m)
    {
        const int WM_NCHITTEST = 0x0084;
        const int HTCLIENT = 1;
        const int HTCAPTION = 2;
        const int WM_LBUTTONDOWN = 0x0201;
        const int WM_NCLBUTTONDOWN = 0x00A1;

        if (m.Msg == WM_NCHITTEST && m.Result == (IntPtr)HTCLIENT)
        {
            var p = PointToClient(new Point(m.LParam.ToInt32() & 0xFFFF, m.LParam.ToInt32() >> 16));
            if (p.Y < 96) { m.Result = (IntPtr)HTCAPTION; return; }
        }
        if (m.Msg == WM_LBUTTONDOWN)
        {
            var p = PointToClient(new Point(m.LParam.ToInt32() & 0xFFFF, m.LParam.ToInt32() >> 16));
            if (p.Y < 96)
            {
                ReleaseCapture();
                SendMessage(Handle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);
                return;
            }
        }
        base.WndProc(ref m);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
}
