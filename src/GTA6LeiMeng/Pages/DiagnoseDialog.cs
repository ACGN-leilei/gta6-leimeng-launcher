using System.Drawing.Drawing2D;
using LeiMeng.Controls;
using LeiMeng.Core;

namespace LeiMeng.Pages;

/// <summary>v1.34.6（用户 m37756）：「诊断」按钮弹的电脑体检窗。
/// 五组逐项给结论，不通过的行带一句怎么办；底部可以复制整份报告发给别人看。</summary>
public sealed class DiagnoseDialog : Form
{
    private readonly AppConfig _cfg;
    private readonly ReportBody _body;
    private readonly Panel _scroll;
    private readonly UiButton _again, _copy, _close, _rt, _net;
    private HealthCheck.Report _report;
    private string _state = "";

    public DiagnoseDialog(AppConfig cfg)
    {
        _cfg = cfg;
        _report = HealthCheck.Run(cfg);

        FormBorderStyle = FormBorderStyle.None;
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(940, 700);
        BackColor = Theme.Bg;
        DoubleBuffered = true;
        KeyPreview = true;

        _scroll = new Panel
        {
            AutoScroll = true,
            BackColor = Theme.Panel,
            BorderStyle = BorderStyle.None
        };
        _body = new ReportBody { Report = _report };
        _scroll.Controls.Add(_body);
        Controls.Add(_scroll);

        _rt = new UiButton { Text = "运行库下载器", Style = UiButton.Kind.Primary, Height = 42, MinWidth = 130 };
        _rt.Click += (_, _) => OpenRuntimes();
        Controls.Add(_rt);
        // v1.34.20：联机（Menyoo Online）单独一窗 —— 官方中转站、UDP 出网、本机 relay 都在这
        _net = new UiButton { Text = "联机自检", Style = UiButton.Kind.Soft, Height = 42, MinWidth = 120 };
        _net.Click += (_, _) => OpenOnline();
        Controls.Add(_net);
        _again = new UiButton { Text = "重新检测", Style = UiButton.Kind.Ghost, Height = 42, MinWidth = 120 };
        _again.Click += (_, _) => { _report = HealthCheck.Run(_cfg); _body.Report = _report; _body.Build(); _state = ""; Invalidate(); KickChannels(); };
        _copy = new UiButton { Text = "复制报告", Style = UiButton.Kind.Ghost, Height = 42, MinWidth = 120 };
        _copy.Click += (_, _) => CopyReport();
        _close = new UiButton { Text = "关闭", Style = UiButton.Kind.Primary, Height = 42, MinWidth = 110 };
        _close.Click += (_, _) => Close();
        Controls.Add(_again);
        Controls.Add(_copy);
        Controls.Add(_close);

        Load += (_, _) => { Relayout(); KickChannels(); };
        Resize += (_, _) => Relayout();

        void Relayout()
        {
            _scroll.SetBounds(24, 84, Width - 48, Height - 84 - 74);
            _body.Width = Math.Max(200, _scroll.ClientSize.Width - 2);
            _body.Build();
            _body.Invalidate();
            int by = Height - 62;
            _close.SetBounds(Width - 24 - 110, by, 110, 42);
            _copy.SetBounds(_close.Left - 10 - 120, by, 120, 42);
            _again.SetBounds(_copy.Left - 10 - 120, by, 120, 42);
            _rt.SetBounds(_again.Left - 10 - 130, by, 130, 42);
            _net.SetBounds(_rt.Left - 10 - 120, by, 120, 42);
        }
    }

    /// <summary>v1.34.7：下载通道要真连一次网才知道，不能卡着窗口打开 —— 先按缓存画，后台测完再刷新这一组。</summary>
    private void KickChannels()
    {
        System.Threading.Tasks.Task.Run(async () =>
        {
            try { OnlineCheck.Preheat(_cfg); } catch { }   // v1.34.20：DNS / STUN 与通道探测并发跑
            try { await GitHubService.ProbeChannelsAsync(GitHubService.ProbeUrl, true); } catch { }
            try
            {
                BeginInvoke(new Action(() =>
                {
                    _report = HealthCheck.Run(_cfg);
                    _body.Report = _report;
                    _body.Build();
                    _body.Invalidate();
                    Invalidate();
                }));
            }
            catch { }
        });
    }

    /// <summary>v1.34.9（用户 m38729）：从体检直接进运行库下载器；关掉后重跑一遍，缺的那几项应该就变绿了。</summary>
    private void OpenRuntimes()
    {
        using var dlg = new RuntimeDialog(_cfg, _cfg.BootChoice);
        dlg.ShowDialog(this);
        _report = HealthCheck.Run(_cfg);
        _body.Report = _report;
        _body.Build();
        _body.Invalidate();
        _state = "";
        Invalidate();
    }

    /// <summary>v1.34.20：联机自检窗（玩家：游戏里创建房间失败）。关掉后重跑一遍体检。</summary>
    private void OpenOnline()
    {
        using var dlg = new OnlineDialog(_cfg);
        dlg.ShowDialog(this);
        _report = HealthCheck.Run(_cfg);
        _body.Report = _report;
        _body.Build();
        _body.Invalidate();
        _state = "";
        Invalidate();
    }

    private void CopyReport()
    {
        try
        {
            Clipboard.SetText(_report.Text());
            _state = I18n.T("整份报告已复制到剪贴板");
        }
        catch (Exception ex)
        {
            _state = I18n.T("复制没成功：") + ex.Message;
        }
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        Theme.Quality(g);
        Theme.DrawText(g, I18n.T("电脑体检"), Theme.Font(15f, true), Theme.Text, new RectangleF(24, 18, Width - 48, 30));
        var sub = _state.Length > 0
            ? _state
            : I18n.T("参考 Vodka 启动器的电脑检查和运行库 · 逐项给结论");
        Theme.DrawText(g, _report.Summary + "   ·   " + sub, Theme.Font(8.6f),
            _state.Length > 0 ? Theme.Accent3 : (_report.Ok ? Theme.Dim : Theme.Accent3),
            new RectangleF(24, 50, Width - 48, 20));
    }

    /// <summary>报告正文：自己滚（Panel.AutoScroll），组标题一条竖线，不通过的行多一行提示。</summary>
    private sealed class ReportBody : Control
    {
        public HealthCheck.Report? Report;
        private readonly List<Row> _rows = new();

        private sealed class Row
        {
            public bool IsGroup;
            public string Group = "";
            public HealthCheck.Item? Item;
            public int Y;
            public int H;
        }

        public ReportBody()
        {
            DoubleBuffered = true;
            BackColor = Theme.Panel;
        }

        public void Build()
        {
            _rows.Clear();
            int y = 10;
            string group = "";
            var items = Report?.Items ?? new List<HealthCheck.Item>();
            foreach (var it in items)
            {
                if (!string.Equals(it.Group, group, StringComparison.Ordinal))
                {
                    group = it.Group;
                    _rows.Add(new Row { IsGroup = true, Group = group, Y = y, H = 40 });
                    y += 40;
                }
                int h = it.Ok ? 58 : 80;
                _rows.Add(new Row { Item = it, Y = y, H = h });
                y += h;
            }
            Height = Math.Max(y + 12, 200);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Quality(g);
            using var bg = new SolidBrush(Theme.Panel);
            g.FillRectangle(bg, ClientRectangle);

            foreach (var row in _rows)
            {
                if (row.IsGroup)
                {
                    var bar = new RectangleF(18, row.Y + 14, 3, 16);
                    Theme.FillRound(g, bar, 1.5f, Theme.Accent);
                    Theme.DrawText(g, row.Group, Theme.Font(10.5f, true), Theme.Text,
                        new RectangleF(30, row.Y + 10, Width - 60, 24));
                    continue;
                }
                var it = row.Item!;
                Color dot = it.Ok ? Theme.Ok : Theme.Warn;
                Theme.FillRound(g, new RectangleF(30, row.Y + 14, 8, 8), 4f, dot);
                Theme.DrawText(g, it.Label, Theme.Font(9.4f, true), Theme.Text,
                    new RectangleF(46, row.Y + 6, Width - 90, 22));
                Theme.DrawText(g, Fit(it.Value, Width - 100, Theme.Font(8.8f)), Theme.Font(8.8f), Theme.Dim,
                    new RectangleF(46, row.Y + 26, Width - 90, 20));
                if (!it.Ok && it.Hint.Length > 0)
                    Theme.DrawText(g, Fit("→ " + it.Hint, Width - 100, Theme.Font(8.4f)), Theme.Font(8.4f), Theme.Accent3,
                        new RectangleF(46, row.Y + 48, Width - 90, 20));
            }
        }

        /// <summary>一行放不下就截断加省略号（原文本在复制的报告里是全的）。</summary>
        private static string Fit(string text, int width, Font font)
        {
            if (string.IsNullOrEmpty(text) || width <= 20) return text;
            var size = TextRenderer.MeasureText(text, font);
            if (size.Width <= width) return text;
            var s = text;
            while (s.Length > 4)
            {
                s = s.Substring(0, s.Length - 4);
                if (TextRenderer.MeasureText(s + "…", font).Width <= width) return s + "…";
            }
            return text;
        }
    }
}
