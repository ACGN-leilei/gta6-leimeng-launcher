using System.Diagnostics;
using System.Drawing.Drawing2D;
using LeiMeng.Controls;
using LeiMeng.Core;

namespace LeiMeng.Pages;

/// <summary>v1.34.9（用户 m38729）：「运行库下载器」。
/// 清单与 Vodka 启动器「运行库」页一致（9 项），顶部选层，逐项显示装到哪、现在是什么状态；
/// 每行可以直接下载安装 / 打开目标文件夹，底部能一次把推荐项或全部补齐。</summary>
public sealed class RuntimeDialog : Form
{
    private readonly AppConfig _cfg;
    private readonly RtList _list;
    private readonly Panel _scroll;
    private readonly UiButton _all, _rec, _restore, _refresh, _open, _close;
    private readonly List<(string key, string name, UiButton btn)> _layerBtns = new();
    private string _layer;
    private string _state = "";
    private bool _busy;

    public RuntimeDialog(AppConfig cfg, string? layer = null)
    {
        _cfg = cfg;
        _layer = string.IsNullOrWhiteSpace(layer) ? (cfg.BootChoice ?? "vodka") : layer!;

        FormBorderStyle = FormBorderStyle.None;
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(1000, 780);
        BackColor = Theme.Bg;
        DoubleBuffered = true;
        KeyPreview = true;

        _scroll = new Panel { AutoScroll = true, BackColor = Theme.Panel };
        _list = new RtList();
        _list.Download += (_, rt) => _ = InstallOne(rt);
        _list.OpenDir += (_, rt) => OpenDirOf(rt);
        _scroll.Controls.Add(_list);
        Controls.Add(_scroll);

        foreach (var c in AutoBoot.Choices)
        {
            var key = c.mode;
            var btn = new UiButton { Text = c.name, Style = UiButton.Kind.Ghost, Height = 36, MinWidth = 40 };
            btn.Click += (_, _) => { _layer = key; SyncLayerButtons(); _list.Reload(_cfg, _layer); Relayout(); Invalidate(); };
            _layerBtns.Add((key, c.name, btn));
            Controls.Add(btn);
        }

        _all = new UiButton { Text = "全部下载", Style = UiButton.Kind.Primary, Height = 42, MinWidth = 130 };
        _all.Click += (_, _) => _ = InstallAll(false);
        _rec = new UiButton { Text = "补齐推荐项", Style = UiButton.Kind.Ghost, Height = 42, MinWidth = 130 };
        _rec.Click += (_, _) => _ = InstallAll(true);
        // v1.34.12（玩家 m39104）：装完运行库游戏起不来时，用这一键退回游戏自带的那套
        _restore = new UiButton { Text = "还原运行库", Style = UiButton.Kind.Ghost, Height = 42, MinWidth = 130 };
        _restore.Click += (_, _) => RestoreRuntime();
        _refresh = new UiButton { Text = "重新检测", Style = UiButton.Kind.Ghost, Height = 42, MinWidth = 110 };
        _refresh.Click += (_, _) => { _list.Reload(_cfg, _layer); _state = ""; Relayout(); Invalidate(); };
        _open = new UiButton { Text = "打开层目录", Style = UiButton.Kind.Ghost, Height = 42, MinWidth = 120 };
        _open.Click += (_, _) => OpenLayerDir();
        _close = new UiButton { Text = "关闭", Style = UiButton.Kind.Primary, Height = 42, MinWidth = 110 };
        _close.Click += (_, _) => Close();
        Controls.Add(_all);
        Controls.Add(_rec);
        Controls.Add(_restore);
        Controls.Add(_refresh);
        Controls.Add(_open);
        Controls.Add(_close);

        _list.Reload(_cfg, _layer);
        Load += (_, _) => { SyncLayerButtons(); Relayout(); };
        Resize += (_, _) => Relayout();
    }

    private void SyncLayerButtons()
    {
        foreach (var (key, _, btn) in _layerBtns)
            btn.Style = string.Equals(key, _layer, StringComparison.OrdinalIgnoreCase) ? UiButton.Kind.Primary : UiButton.Kind.Ghost;
    }

    private void Relayout()
    {
        int x = 24;
        foreach (var (_, name, btn) in _layerBtns)
        {
            int w = Math.Max(96, 34 + name.Length * 13);
            if (x + w > Width - 24) break;
            btn.SetBounds(x, 92, w, 36);
            x += w + 8;
        }
        _scroll.SetBounds(24, 142, Width - 48, Height - 142 - 74);
        _list.Width = Math.Max(200, _scroll.ClientSize.Width - 2);
        _list.Build();
        _list.Invalidate();
        int by = Height - 62;
        _close.SetBounds(Width - 24 - 110, by, 110, 42);
        _open.SetBounds(_close.Left - 10 - 120, by, 120, 42);
        _refresh.SetBounds(_open.Left - 10 - 110, by, 110, 42);
        _all.SetBounds(_refresh.Left - 10 - 130, by, 130, 42);
        _rec.SetBounds(_all.Left - 10 - 130, by, 130, 42);
        _restore.SetBounds(_rec.Left - 10 - 130, by, 130, 42);
    }


    /// <summary>v1.34.12：把这层装过的运行库还原回装之前的样子（有备份改回来、其余删掉）。</summary>
    private void RestoreRuntime()
    {
        if (_busy) return;
        var root = Runtimes.LayerDir(_cfg, _layer);
        int cnt = root.Length > 0 ? RuntimeInstaller.InstalledCount(root) : 0;
        var text = cnt > 0
            ? I18n.F("把这一层装的运行库（记录里 {0} 项）还原回装之前的样子？\n\n" +
                     "有备份的原生 DLL 会改回来，其余装进来的文件会删掉。\n" +
                     "游戏本体、存档、层本身都不动。", cnt)
            : I18n.T("这一层没有安装记录。\n\n会按清单把 D3D12、dlss、xess 等目录清掉，层根目录的原生 DLL 用 .bak-runtime 还原。\n继续吗？");
        if (MessageBox.Show(this, text, I18n.T("还原运行库"), MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;

        var (n, msg) = RuntimeInstaller.Restore(_cfg, _layer);
        Logger.Ok(I18n.T("运行库还原：") + msg);
        _state = msg;
        _list.Reload(_cfg, _layer);
        Relayout();
        Invalidate();
        MessageBox.Show(this, msg, I18n.T("还原运行库"), MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private async Task<bool> InstallOne(Runtimes.Rt rt)
    {
        if (_busy) return false;
        _busy = true;
        string note = "";
        var prog = new Progress<double>(p =>
        {
            _state = I18n.F("正在装 {0} · {1}%", rt.Title, (int)Math.Round(p * 100));
            Invalidate();
        });
        try
        {
            _state = I18n.F("正在装 {0} …", rt.Title);
            Invalidate();
            var (ok, msg) = await Task.Run(() => RuntimeInstaller.InstallAsync(_cfg, _layer, rt, s => note = s, prog));
            if (ok && rt.Dir == ".") msg += I18n.T("（换掉的原生 DLL 已备份成 .bak-runtime）");
            _state = I18n.F("{0}：{1}", rt.Title, msg);
            _list.Reload(_cfg, _layer);
            Relayout();
            return ok;
        }
        catch (Exception ex)
        {
            _state = I18n.T("装的时候出错了：") + ex.Message;
            return false;
        }
        finally
        {
            _busy = false;
            Invalidate();
            _list.Invalidate();
        }
    }

    private async Task InstallAll(bool recommendedOnly)
    {
        if (_busy) return;
        int done = 0;
        foreach (var rt in Runtimes.All)
        {
            if (recommendedOnly && !rt.Recommended) continue;
            var (ok, _) = Runtimes.Check(Runtimes.DirOf(_cfg, _layer, rt), rt);
            if (ok) continue;
            if (await InstallOne(rt)) done++;
        }
        _state = done > 0
            ? I18n.F("补齐 {0} 项", done)
            : I18n.T("这一组已经都就位了");
        Invalidate();
    }

    private void OpenDirOf(Runtimes.Rt rt)
    {
        var dir = Runtimes.DirOf(_cfg, _layer, rt);
        if (dir.Length > 0 && Directory.Exists(dir)) { Shell(dir); return; }
        var root = Runtimes.LayerDir(_cfg, _layer);
        if (root.Length > 0 && Directory.Exists(root)) { Shell(root); return; }
        _state = I18n.T("还没有这个目录 —— 先下载安装一次");
        Invalidate();
    }

    private void OpenLayerDir()
    {
        var root = Runtimes.LayerDir(_cfg, _layer);
        if (root.Length > 0 && Directory.Exists(root)) { Shell(root); return; }
        _state = I18n.T("这一层还没装（没有程序目录）");
        Invalidate();
    }

    private void Shell(string dir)
    {
        try { Process.Start(new ProcessStartInfo("explorer.exe", dir) { UseShellExecute = true }); }
        catch (Exception ex) { _state = I18n.T("打不开文件夹：") + ex.Message; Invalidate(); }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        Theme.Quality(g);
        Theme.DrawText(g, I18n.T("运行库下载器"), Theme.Font(15f, true), Theme.Text, new RectangleF(24, 18, Width - 48, 30));

        var root = Runtimes.LayerDir(_cfg, _layer);
        int okN = Runtimes.Installed(_cfg, _layer);
        var sub = _state.Length > 0
            ? _state
            : I18n.F("与 Vodka 启动器的运行库清单一致（9 项）· {0} 已就位 {1}/{2} · 装到 {3}",
                LabelOf(_layer), okN, Runtimes.All.Count, root.Length > 0 ? root : I18n.T("（这一层还没装）"));
        Theme.DrawText(g, sub, Theme.Font(8.6f), _state.Length > 0 ? Theme.Accent3 : Theme.Dim,
            new RectangleF(24, 52, Width - 48, 20));
        // v1.34.11：目录里没有 exe 说明选错层了（玩家把 Vodka 的运行库装到 D:\GTA6LeiMengLauncher\Vodka 这种空壳目录里）
        if (root.Length > 0 && !HasExe(root))
            Theme.DrawText(g, I18n.T("⚠ 这个目录里没有 exe —— 装到这儿的运行库游戏多半用不上，先在上面换一层。"),
                Theme.Font(8.6f), Theme.Accent3, new RectangleF(24, 74, Width - 48, 18));

        Theme.DrawText(g, I18n.T("选层："), Theme.Font(8.6f), Theme.Mute, new RectangleF(24, 100, 60, 20));
    }

    /// <summary>这一层的目录里有没有可执行文件（没有就是选错目录了）。</summary>
    private static bool HasExe(string dir)
    {
        try { return Directory.Exists(dir) && Directory.GetFiles(dir, "*.exe").Length > 0; }
        catch { return true; }
    }

    private string LabelOf(string key)
    {
        foreach (var c in AutoBoot.Choices)
            if (string.Equals(c.mode, key, StringComparison.OrdinalIgnoreCase)) return c.name;
        return key;
    }

    /// <summary>9 项一行的清单：组标题 + 每项状态、目标目录、说明，右侧两个小按钮。</summary>
    private sealed class RtList : Control
    {
        private sealed class Row
        {
            public bool IsGroup;
            public string Group = "";
            public Runtimes.Rt? Rt;
            public bool Ok;
            public string Detail = "";
            public string Dir = "";
            public int Y;
            public int H;
        }

        private readonly List<Row> _rows = new();
        public event EventHandler<Runtimes.Rt>? Download;
        public event EventHandler<Runtimes.Rt>? OpenDir;

        private const int RowH = 88;

        public RtList()
        {
            DoubleBuffered = true;
            BackColor = Theme.Panel;
        }

        public void Reload(AppConfig cfg, string layer)
        {
            _rows.Clear();
            string group = "";
            foreach (var rt in Runtimes.All)
            {
                var gname = rt.Recommended ? I18n.T("为你的显卡推荐") : I18n.T("其他下载");
                if (!string.Equals(gname, group, StringComparison.Ordinal))
                {
                    group = gname;
                    _rows.Add(new Row { IsGroup = true, Group = group });
                }
                var dir = Runtimes.DirOf(cfg, layer, rt);
                var (ok, detail) = Runtimes.Check(dir, rt);
                _rows.Add(new Row { Rt = rt, Ok = ok, Detail = detail, Dir = dir });
            }
            Build();
            Invalidate();
        }

        public void Build()
        {
            int y = 8;
            foreach (var r in _rows)
            {
                r.Y = y;
                r.H = r.IsGroup ? 36 : RowH;
                y += r.H;
            }
            Height = Math.Max(y + 12, 200);
        }

        private Rectangle BtnInstall(int y) => new(Width - 236, y + 28, 108, 34);
        private Rectangle BtnFolder(int y) => new(Width - 120, y + 28, 96, 34);

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            foreach (var r in _rows)
            {
                if (r.Rt == null) continue;
                if (BtnInstall(r.Y).Contains(e.Location)) { Download?.Invoke(this, r.Rt); return; }
                if (BtnFolder(r.Y).Contains(e.Location)) { OpenDir?.Invoke(this, r.Rt); return; }
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool hand = false;
            foreach (var r in _rows)
            {
                if (r.Rt == null) continue;
                if (BtnInstall(r.Y).Contains(e.Location) || BtnFolder(r.Y).Contains(e.Location)) { hand = true; break; }
            }
            Cursor = hand ? Cursors.Hand : Cursors.Default;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Quality(g);
            using var bg = new SolidBrush(Theme.Panel);
            g.FillRectangle(bg, ClientRectangle);

            foreach (var r in _rows)
            {
                if (r.IsGroup)
                {
                    Theme.FillRound(g, new RectangleF(18, r.Y + 14, 3, 16), 1.5f, Theme.Accent);
                    Theme.DrawText(g, r.Group, Theme.Font(10.5f, true), Theme.Text, new RectangleF(30, r.Y + 10, Width - 60, 24));
                    continue;
                }
                var rt = r.Rt!;
                Theme.FillRound(g, new RectangleF(30, r.Y + 16, 8, 8), 4f, r.Ok ? Theme.Ok : Theme.Warn);
                Theme.DrawText(g, Fit(rt.Title, Width - 420, Theme.Font(9.6f, true)), Theme.Font(9.6f, true), Theme.Text,
                    new RectangleF(48, r.Y + 8, Width - 300, 22));
                var meta = I18n.T(rt.Tag) + " · " + rt.DirText;
                Theme.DrawText(g, Fit(meta, Width - 420, Theme.Font(8.4f)), Theme.Font(8.4f), Theme.Accent2,
                    new RectangleF(48, r.Y + 30, Width - 300, 18));
                Theme.DrawText(g, Fit(I18n.T(rt.Desc), Width - 300, Theme.Font(8.2f)), Theme.Font(8.2f), Theme.Mute,
                    new RectangleF(48, r.Y + 50, Width - 300, 18));
                Theme.DrawText(g, Fit(r.Detail, 220, Theme.Font(8.4f)), Theme.Font(8.4f), r.Ok ? Theme.Ok : Theme.Warn,
                    new RectangleF(48, r.Y + 66, Width - 300, 18));

                var bi = BtnInstall(r.Y);
                Theme.FillRound(g, bi, 8f, r.Ok ? Theme.PanelAlt : Theme.Accent);
                Theme.DrawText(g, r.Ok ? I18n.T("重装") : I18n.T("下载安装"), Theme.Font(8.6f, r.Ok == false),
                    r.Ok ? Theme.Dim : Color.White, bi, StringAlignment.Center);
                var bf = BtnFolder(r.Y);
                Theme.StrokeRound(g, bf, 8f, Theme.Line, 1.2f);
                Theme.DrawText(g, I18n.T("文件夹"), Theme.Font(8.6f), Theme.Dim, bf, StringAlignment.Center);
            }
        }

        private static string Fit(string text, int width, Font font)
        {
            if (string.IsNullOrEmpty(text) || width <= 20) return text;
            if (TextRenderer.MeasureText(text, font).Width <= width) return text;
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