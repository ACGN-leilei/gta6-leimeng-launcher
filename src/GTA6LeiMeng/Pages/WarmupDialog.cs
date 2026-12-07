using System.Text.RegularExpressions;
using LeiMeng.Controls;
using LeiMeng.Core;

namespace LeiMeng.Pages;

/// <summary>v1.15.0：直跑 Foxhound 时的「正在翻译程序的着色器」进度板。
/// 直跑 victory.exe 不会自己翻着色器、编管线（那是 Foxhound.exe 界面「正在准备」干的事），
/// 所以启动器先跑 victory.exe shaders + warm，把两阶段进度逐行显示在这块板上，跑完自动关闭直接进游戏。</summary>
public sealed class WarmupDialog : Form
{
    private static readonly Regex OfPattern = new Regex(@"(\d+)\s+of\s+(\d+)", RegexOptions.Compiled);

    private readonly AppConfig _cfg;
    private readonly UiButton _skip;
    private readonly System.Windows.Forms.Timer _tick;
    private readonly DateTime _started = DateTime.Now;
    private readonly object _gate = new object();

    private string _stage = "正在准备…";
    private string _line = "正在读取 victory.exe 的着色器缓存…";
    private int _percent = -1;

    /// <summary>预热跑完了（含失败）。</summary>
    public bool Succeeded { get; private set; }

    /// <summary>用户点了「跳过等待」——预热还在后台跑，但界面已经收起来。</summary>
    public bool Skipped { get; private set; }

    public WarmupDialog(AppConfig cfg)
    {
        _cfg = cfg;
        Text = "正在翻译程序的着色器";
        FormBorderStyle = FormBorderStyle.None;
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(640, 268);
        BackColor = Theme.Bg;
        DoubleBuffered = true;
        KeyPreview = true;

        _skip = new UiButton { Text = "跳过等待", IconKind = "play", Style = UiButton.Kind.Soft, Height = 34, MinWidth = 128 };
        _skip.Click += (_, _) => { Skipped = true; Close(); };
        Controls.Add(_skip);

        _tick = new System.Windows.Forms.Timer { Interval = 1000 };
        _tick.Tick += (_, _) => { Invalidate(); };
        _tick.Start();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Task.Run(() =>
        {
            var (ok, message) = FoxhoundDirect.PreWarm(_cfg, Report);
            Finish(ok, message);
        });
    }

    /// <summary>FoxhoundDirect.PreWarm 的进度回调（后台线程）。</summary>
    public void Report(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        lock (_gate)
        {
            _line = text;
            var cut = text.IndexOf(" · ", StringComparison.Ordinal);
            if (cut > 0) _stage = text.Substring(0, cut);
            var m = OfPattern.Match(text);
            if (m.Success &&
                int.TryParse(m.Groups[1].Value, out var cur) &&
                int.TryParse(m.Groups[2].Value, out var all) && all > 0)
                _percent = Math.Clamp((int)(cur * 100L / all), 0, 100);
        }
        try { if (IsHandleCreated) BeginInvoke(new Action(Invalidate)); } catch { }
    }

    private void Finish(bool ok, string message)
    {
        Succeeded = ok;
        lock (_gate)
        {
            _stage = ok ? "已完成" : "没做成";
            _line = message;
            if (ok) _percent = 100;
        }
        if (ok) Logger.Ok(LeiMeng.Core.I18n.T("[预热] ") + message); else Logger.Warn(LeiMeng.Core.I18n.T("[预热] ") + message);
        try { if (IsHandleCreated) BeginInvoke(new Action(Close)); } catch { }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x84) { m.Result = (IntPtr)1; return; }   // HTCAPTION，可拖动
        base.WndProc(ref m);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _tick.Stop();
        _tick.Dispose();
        base.OnFormClosed(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Quality(g);

        Theme.Glow(g, new PointF(Width / 2f, -40), 320, Theme.Accent, 70);
        using (var border = new Pen(Theme.Line))
            g.DrawRectangle(border, 0, 0, Width - 1, Height - 1);

        Theme.DrawText(g, "正在翻译程序的着色器", Theme.Font(15f, true), Theme.Text,
            new RectangleF(28, 24, Width - 56, 30));
        Theme.DrawText(g, "直跑 victory.exe 前先把着色器与管线翻好，完成就自动进游戏（只在新版本第一次启动时等一次）",
            Theme.Font(8.6f), Theme.Mute, new RectangleF(28, 56, Width - 56, 20));

        string stage, line;
        int pct;
        lock (_gate) { stage = _stage; line = _line; pct = _percent; }

        Theme.DrawText(g, stage, Theme.Font(10.6f, true), Theme.Accent2, new RectangleF(28, 92, Width - 56, 24));
        Theme.DrawText(g, line, Theme.Mono(8.6f), Theme.Dim, new RectangleF(28, 118, Width - 56, 20));

        var bar = new RectangleF(28, 150, Width - 56, 10);
        Theme.FillRound(g, bar, 5f, Theme.PanelAlt);
        int w = pct < 0 ? 90 : Math.Max(6, (int)(bar.Width * pct / 100.0));
        Theme.FillRound(g, new RectangleF(bar.X, bar.Y, w, bar.Height), 5f, Theme.Accent);
        if (pct < 0)
            Theme.FillRound(g, new RectangleF(bar.X, bar.Y, 90, bar.Height), 5f, Theme.Accent2);

        var span = DateTime.Now - _started;
        var elapsed = LeiMeng.Core.I18n.F("已用时 {0:D2}:{1:D2}", ((int)span.TotalMinutes), (span.Seconds)) + (pct >= 0 ? $"　·　{pct}%" : "");
        Theme.DrawText(g, elapsed, Theme.Font(8.8f), Theme.Mute, new RectangleF(28, 168, Width - 56, 20));

        _skip.SyncWidth();
        _skip.SetBounds(Width - 28 - _skip.Width, Height - 56, _skip.Width, 34);
    }
}
