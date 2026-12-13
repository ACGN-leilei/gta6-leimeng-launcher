using LeiMeng.Controls;
using LeiMeng.Core;

namespace LeiMeng.Pages;

/// <summary>v1.34.20（玩家：游戏里进 Menyoo 在线联机点「创建房间」失败，没有任何窗口）。
/// 房间号要先向中转站（relay）注册，官方三个区域域名解析不到就一定失败。
/// 这一窗把「为什么连不上」摊开，并给一条能马上走通的路：本机开一个 relay，
/// 把局域网地址发给队友，他 Region 选 Custom 填这个地址，就能创建 / 加入房间。</summary>
public sealed class OnlineDialog : Form
{
    private readonly AppConfig _cfg;
    private readonly Panel _scroll;
    private readonly Body _body;
    private readonly UiButton _start, _copy, _again, _close;
    private OnlineCheck.Result _r;
    private string _state = "";
    private bool _busy;

    public OnlineDialog(AppConfig cfg)
    {
        _cfg = cfg;
        // 先用「不联网」的那份：局域网地址 / relay 有没有在跑 / 这一层装没装联机组件，
        // 开窗就有内容；DNS 与 STUN 交给 Load 里的 Probe 慢慢补（以前直接取 Cached()，
        // 预热没跑完就是一屏空态，看着像坏了）
        _r = OnlineCheck.Run(cfg, probe: false);

        FormBorderStyle = FormBorderStyle.None;
        AutoScaleMode = AutoScaleMode.None;
        // 固定按屏幕居中（CenterParent 在本机实测会把 700 高的窗贴到诊断窗顶部，
        // 玩家点底部按钮就点空），高度也按工作区收一下，小屏不至于超出
        StartPosition = FormStartPosition.Manual;
        var wa = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1280, 800);
        Size = new Size(Math.Min(940, wa.Width - 80), Math.Min(700, wa.Height - 80));
        BackColor = Theme.Bg;
        DoubleBuffered = true;
        KeyPreview = true;

        _scroll = new Panel { AutoScroll = true, BackColor = Theme.Panel, BorderStyle = BorderStyle.None };
        _body = new Body();
        _scroll.Controls.Add(_body);
        Controls.Add(_scroll);

        _start = new UiButton { Text = "开本机 relay", Style = UiButton.Kind.Primary, Height = 42, MinWidth = 130 };
        _start.Click += (_, _) => StartRelay();
        _copy = new UiButton { Text = "复制地址", Style = UiButton.Kind.Soft, Height = 42, MinWidth = 110 };
        _copy.Click += (_, _) => CopyAddr();
        _again = new UiButton { Text = "重新检测", Style = UiButton.Kind.Ghost, Height = 42, MinWidth = 120 };
        _again.Click += (_, _) => Probe();
        _close = new UiButton { Text = "关闭", Style = UiButton.Kind.Ghost, Height = 42, MinWidth = 110 };
        _close.Click += (_, _) => Close();
        Controls.Add(_start);
        Controls.Add(_copy);
        Controls.Add(_again);
        Controls.Add(_close);

        Load += (_, _) =>
        {
            var area = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1280, 800);
            int w = Math.Min(940, area.Width - 80), h = Math.Min(700, area.Height - 80);
            SetBounds(area.Left + (area.Width - w) / 2, area.Top + (area.Height - h) / 2, w, h);
            Logger.Info(I18n.F("[联机] 窗口 {0}x{1} @ {2},{3}（工作区 {4}x{5}）", Width, Height, Left, Top, area.Width, area.Height));
            Relayout();
            if (_r.At == DateTime.MinValue) Probe(); else Refresh_();
        };
        Resize += (_, _) => Relayout();

        void Relayout()
        {
            _scroll.SetBounds(24, 84, Width - 48, Height - 84 - 74);
            _body.Width = Math.Max(200, _scroll.ClientSize.Width - 2);
            _body.Rebuild(_r);
            _body.Invalidate();
            int by = Height - 62;
            _close.SetBounds(Width - 24 - 110, by, 110, 42);
            _again.SetBounds(_close.Left - 10 - 120, by, 120, 42);
            _copy.SetBounds(_again.Left - 10 - 110, by, 110, 42);
            _start.SetBounds(_copy.Left - 10 - 130, by, 130, 42);
        }
    }

    private void Refresh_()
    {
        try
        {
            _body.Rebuild(_r);
            _body.Invalidate();
            Invalidate();
        }
        catch { }
    }

    /// <summary>DNS + STUN 要真连一次网，后台跑完再刷。</summary>
    private void Probe()
    {
        if (_busy) return;
        _busy = true;
        _state = I18n.T("正在连一次官方中转站和 STUN…");
        Invalidate();
        Task.Run(() =>
        {
            OnlineCheck.Result r;
            try { r = OnlineCheck.Run(_cfg, true); }
            catch { r = _r; }
            try
            {
                if (!IsHandleCreated) return;
                BeginInvoke(new Action(() =>
                {
                    _r = r;
                    _state = "";
                    _busy = false;
                    Refresh_();
                }));
            }
            catch { }
        });
    }

    private void StartRelay()
    {
        var (ok, msg) = OnlineCheck.StartRelay(_cfg);
        _state = msg + (ok ? I18n.T(" · 把下面的局域网地址发给队友") : "");
        var local = OnlineCheck.Run(_cfg, probe: false);
        local.Relays = _r.Relays;       // 别把刚测出来的三个区域刷回「测试中」
        local.StunOk = _r.StunOk;       // STUN 只在真探测里跑，这里刷掉会变成「拿不到公网地址」
        local.PublicEnd = _r.PublicEnd;
        local.StunNote = _r.StunNote;
        local.At = _r.At;
        _r = local;
        Refresh_();
    }

    private void CopyAddr()
    {
        var text = I18n.F("Region 选 Custom，地址填 {0}", _r.End);
        try
        {
            Clipboard.SetText(text);
            _state = I18n.T("已复制：") + text;
        }
        catch (Exception ex) { _state = I18n.T("复制没成功：") + ex.Message; }
        Invalidate();
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        // Windows 把滚轮消息发给「有焦点的窗口」，这一窗的焦点在底部按钮上，
        // 不转一手的话鼠标悬在列表上也滚不动（v1.34.20 实测滚不动）
        try
        {
            int y = -_scroll.AutoScrollPosition.Y - e.Delta;
            _scroll.AutoScrollPosition = new Point(0, Math.Max(0, y));
        }
        catch { }
        base.OnMouseWheel(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        Theme.Quality(g);
        Theme.DrawText(g, I18n.T("联机自检（Menyoo Online）"), Theme.Font(15f, true), Theme.Text, new RectangleF(24, 18, Width - 48, 30));
        var sub = _state.Length > 0 ? _state : I18n.T("官方中转站解析不了就会「创建房间失败」；这里给你一条能走通的路");
        Theme.DrawText(g, sub, Theme.Font(8.6f), _state.Length > 0 ? Theme.Accent3 : Theme.Dim, new RectangleF(24, 50, Width - 48, 20));
    }

    /// <summary>正文：组标题 + 条目 + 说明段。</summary>
    private sealed class Body : Control
    {
        private readonly List<Row> _rows = new();

        private sealed class Row
        {
            public bool IsHead;
            public string Head = "";
            public string Label = "", Value = "", Hint = "";
            public bool Ok;
            public int Y, H;
        }

        public Body()
        {
            DoubleBuffered = true;
            BackColor = Theme.Panel;
        }

        public void Rebuild(OnlineCheck.Result r)
        {
            _rows.Clear();
            int y = 10;

            void Head(string t)
            {
                _rows.Add(new Row { IsHead = true, Head = t, Y = y, H = 40 });
                y += 40;
            }
            void Line(string label, string value, bool ok, string hint = "")
            {
                int h = ok && hint.Length == 0 ? 58 : 80;
                _rows.Add(new Row { Label = label, Value = value, Ok = ok, Hint = hint, Y = y, H = h });
                y += h;
            }
            void Note(string text)
            {
                int lines = Math.Max(1, text.Length / 78 + 1);
                int h = 14 + lines * 20;
                _rows.Add(new Row { IsHead = true, Head = "", Label = "", Value = text, Ok = true, Hint = "", Y = y, H = h });
                y += h;
            }

            bool tested = r.At != DateTime.MinValue;

            Head(I18n.T("官方中转站（游戏里 Region 下拉的那三个）"));
            if (r.Relays.Count == 0)
                Line(I18n.T("还没测"), I18n.T("点右下角「重新检测」"), true);
            foreach (var one in r.Relays)
            {
                var val = !tested ? I18n.T("测试中…")
                        : one.Ok ? one.Ip : I18n.T("解析不到（DNS 被拦 / 域名下线）");
                Line(one.Region, val, !tested || one.Ok,
                    tested && !one.Ok ? I18n.T("域名解析不到，就注册不上房间号 —— 这一项红了，Region 选它必然 Create Room Failed") : "");
            }

            Head(I18n.T("本机与外网"));
            Line(I18n.T("UDP 出网（STUN）"),
                !tested ? I18n.T("还没测") : r.StunOk ? I18n.T("通 · 公网 ") + r.PublicEnd : I18n.T("拿不到公网地址"),
                !tested || r.StunOk,
                r.StunOk ? "" : I18n.T("UDP 出不去时连自建 relay 也进不来；先关杀毒 / 防火墙的 UDP 拦截"));
            Line(I18n.T("局域网地址（发给队友用这个）"),
                r.LanIp.Length > 0 ? r.LanIp + ":" + OnlineCheck.RelayPort : I18n.T("没读到网卡地址"),
                r.LanIp.Length > 0);
            Line(I18n.T("本机 relay"),
                r.RelayOn ? I18n.F("已开 · UDP {0} 在监听", OnlineCheck.RelayPort)
                          : (r.RelayExe.Length > 0 ? I18n.T("没开（点左下角「开本机 relay」）") : I18n.T("没找到 menyoo-relay.exe（各层目录与启动器目录都没有）")),
                r.RelayOn, r.RelayOn || r.RelayExe.Length == 0 ? "" : r.RelayExe);
            Line(I18n.T("Direct LAN 直连"),
                I18n.F("UDP {0} · 同一局域网（或同一个虚拟局域网）时可以不经过 relay", OnlineCheck.LanPort), true);

            Head(I18n.T("怎么走通"));
            Note(I18n.T("1. 点左下角「开本机 relay」—— 它只监听本机 UDP 27019，不联网、不改游戏。"));
            Note(I18n.T("2. 点「复制地址」，把局域网地址发给你要一起玩的人。"));
            Note(I18n.T("3. 队友进游戏 → Menyoo 在线联机 → Region 选 Custom → 填这个地址——然后由你点「创建房间」，6 位房号才会出来。"));
            Note(I18n.T("另一条路：两人在同一个局域网 / 同一个虚拟局域网（如 ZeroTier、蒲公英）时，直接用「Direct LAN」互连，不依赖任何中转站。"));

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
                if (row.IsHead)
                {
                    if (row.Head.Length == 0)
                    {
                        Theme.DrawText(g, row.Value, Theme.Font(8.6f), Theme.Dim,
                            new RectangleF(30, row.Y + 6, Width - 60, row.H - 8));
                        continue;
                    }
                    Theme.FillRound(g, new RectangleF(18, row.Y + 14, 3, 16), 1.5f, Theme.Accent);
                    Theme.DrawText(g, row.Head, Theme.Font(10.5f, true), Theme.Text,
                        new RectangleF(30, row.Y + 10, Width - 60, 24));
                    continue;
                }
                var dot = row.Ok ? Theme.Ok : Theme.Warn;
                Theme.FillRound(g, new RectangleF(30, row.Y + 14, 8, 8), 4f, dot);
                Theme.DrawText(g, row.Label, Theme.Font(9.4f, true), Theme.Text,
                    new RectangleF(46, row.Y + 6, Width - 90, 22));
                Theme.DrawText(g, row.Value, Theme.Font(8.8f), Theme.Dim,
                    new RectangleF(46, row.Y + 26, Width - 90, 20));
                if (row.Hint.Length > 0)
                    Theme.DrawText(g, "→ " + row.Hint, Theme.Font(8.4f), Theme.Accent3,
                        new RectangleF(46, row.Y + 48, Width - 90, 20));
            }
        }
    }
}
