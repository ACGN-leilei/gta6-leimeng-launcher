using System.Drawing.Drawing2D;
using LeiMeng.Controls;
using LeiMeng.Core;

namespace LeiMeng.Pages;

/// <summary>MOD 制作工具：从文件夹打包 / 从游戏现有文件提取基线。</summary>
public sealed class ModBuilderDialog : Form
{
    private static readonly ModCategory[] Cats =
    {
        ModCategory.CharactersMale, ModCategory.CharactersFemale, ModCategory.Vehicles
    };

    private readonly UiButton _tabFolder, _tabGame;
    private readonly UiButton _pick, _ok, _cancel;
    private readonly UiTextBox _name, _path;
    private readonly Label _status, _hint;
    private readonly Font _titleFont = Theme.Font(17f, true);
    private int _mode;
    private ModCategory _cat;

    public string CreatedDir { get; private set; } = "";

    public ModBuilderDialog(ModCategory initial)
    {
        _cat = initial;
        Text = "模组制作工具";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(660, 500);
        BackColor = Theme.Bg;
        DoubleBuffered = true;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw, true);
        Font = Theme.Font(9.5f);

        _name = new UiTextBox { Placeholder = "例如：男主角-西装替换", Location = new Point(110, 150), Size = new Size(526, 38) };
        _path = new UiTextBox { Placeholder = "选择来源目录", Location = new Point(110, 276), Size = new Size(352, 38) };
        _path.Inner.ReadOnly = true;

        _pick = new UiButton { Text = "选择目录…", Style = UiButton.Kind.Soft, IconKind = "folder", Height = 38 };
        _pick.MinWidth = 118;
        _pick.SyncWidth();
        _pick.SetBounds(636 - _pick.Width, 276, _pick.Width, 38);
        _pick.Click += (_, _) => PickFolder();

        _tabFolder = ModeBtn("从文件夹打包", 1);
        _tabGame = ModeBtn("从游戏文件提取", 2);

        int tabX = 24;
        foreach (var b in new[] { _tabFolder, _tabGame })
        {
            b.SyncWidth();
            b.SetBounds(tabX, 226, b.Width, 36);
            tabX += b.Width + 8;
        }

        _ok = new UiButton { Text = "生成模组", Style = UiButton.Kind.Primary, IconKind = "check", Height = 42 };
        _ok.MinWidth = 118;
        _ok.SyncWidth();
        _ok.SetBounds(660 - 24 - _ok.Width, 424, _ok.Width, 42);
        _ok.Click += (_, _) => Build();

        _cancel = new UiButton { Text = "取消", Style = UiButton.Kind.Ghost, Height = 42 };
        _cancel.MinWidth = 88;
        _cancel.SyncWidth();
        _cancel.SetBounds(660 - 24 - _ok.Width - 10 - _cancel.Width, 424, _cancel.Width, 42);
        _cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };

        _hint = new Label
        {
            Location = new Point(24, 322),
            Size = new Size(612, 44),
            ForeColor = Theme.Mute,
            BackColor = Color.Transparent,
            Font = Theme.Font(8.5f)
        };
        _status = new Label
        {
            Location = new Point(24, 380),
            Size = new Size(612, 34),
            ForeColor = Theme.Dim,
            BackColor = Color.Transparent,
            Font = Theme.Font(9f)
        };

        Controls.AddRange(new Control[] { _name, _path, _pick, _tabFolder, _tabGame, _ok, _cancel, _hint, _status });
        SetMode(1);
    }

    private UiButton ModeBtn(string text, int mode)
    {
        var b = new UiButton { Text = text, Style = UiButton.Kind.Ghost, Height = 36, MinWidth = 96 };
        b.SyncWidth();
        b.Click += (_, _) => SetMode(mode);
        return b;
    }

    private void SetMode(int mode)
    {
        _mode = mode;
        ToggleBtn(_tabFolder, mode == 1);
        ToggleBtn(_tabGame, mode == 2);
        _pick.Enabled = true;
        _path.Enabled = true;
        if (mode == 1)
        {
            _hint.Text = "从文件夹打包：目录里的全部文件会按相对路径原样放进 files\\，应用模组时覆盖到游戏目录。";
        }
        else
        {
            _hint.Text = "从游戏文件提取：选游戏目录里的一个子目录（例如 data），把其中现有文件复制成基线模组，改完再应用。";
        }
        Invalidate();
    }

    private void PickFolder()
    {
        using var dlg = new FolderBrowserDialog
        {
            Description = _mode == 2 ? "选择游戏目录里的子目录（例如 data）" : "选择要打包成模组的文件夹",
            UseDescriptionForTitle = true
        };
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            _path.Text = dlg.SelectedPath;
            if (_name.Text.Trim().Length == 0)
                _name.Text = Path.GetFileName(dlg.SelectedPath.TrimEnd('\\'));
        }
    }

    private void Build()
    {
        var name = _name.Text.Trim();
        if (name.Length == 0)
        {
            _status.ForeColor = Theme.Err;
            _status.Text = "先给模组起个名字。";
            return;
        }

        (bool ok, string message, string dir, int files) r;
        {
            var src = _path.Text.Trim();
            if (src.Length == 0 || !Directory.Exists(src))
            {
                _status.ForeColor = Theme.Err;
                _status.Text = "先选一个存在的来源目录。";
                return;
            }
            string rel = "";
            if (_mode == 2)
            {
                var game = Host_GameDir();
                if (game.Length > 0 && src.StartsWith(game, StringComparison.OrdinalIgnoreCase))
                {
                    var relPath = Path.GetRelativePath(game, src);
                    rel = relPath == "." ? "" : relPath;
                }
            }
            r = ModBuilder.FromFolder(_cat, name, src, rel);
        }

        if (r.ok)
        {
            CreatedDir = r.dir;
            _status.ForeColor = Theme.Ok;
            _status.Text = r.message + "\r\n" + r.dir;
            Logger.Ok(LeiMeng.Core.I18n.T("模组制作完成：") + r.dir);
            DialogResult = DialogResult.OK;
            Close();
        }
        else
        {
            _status.ForeColor = Theme.Err;
            _status.Text = r.message;
            Logger.Error(LeiMeng.Core.I18n.T("模组制作失败：") + r.message);
        }
    }

    private string Host_GameDir()
    {
        try
        {
            var cfg = AppConfig.Load();
            var dir = cfg.ResolvedGameDir();
            return GameLocator.LooksLikeGame(dir) ? dir.TrimEnd('\\') : "";
        }
        catch { return ""; }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Quality(g);
        g.Clear(Theme.Bg);
        using (var br = new LinearGradientBrush(new Rectangle(0, 0, Math.Max(1, Width), Math.Max(1, Height)),
                   Color.FromArgb(26, 15, 40), Theme.Bg, 60f))
            g.FillRectangle(br, ClientRectangle);

        Theme.Glow(g, new PointF(Width - 40, -10), 190, Theme.Accent, 24);

        Theme.DrawText(g, "模组制作工具", _titleFont, Theme.Text, new RectangleF(24, 18, 400, 36));
        Theme.DrawText(g, "生成标准模组包：mod.json + files/ 目录，建好即可回列表一键应用", Theme.Font(9f), Theme.Dim,
            new RectangleF(24, 52, 600, 22));
        using (var pen = new Pen(Color.FromArgb(60, Theme.Line)))
            g.DrawLine(pen, 24, 82, Width - 24, 82);

        Theme.DrawText(g, "分类", Theme.Font(9f), Theme.Dim, new RectangleF(24, 102, 80, 22));
        Theme.DrawText(g, "名称", Theme.Font(9f), Theme.Dim, new RectangleF(24, 152, 80, 22));
        Theme.DrawText(g, "来源", Theme.Font(9f), Theme.Dim, new RectangleF(24, 198, 80, 22));
        Theme.DrawText(g, "路径", Theme.Font(9f), Theme.Dim, new RectangleF(24, 278, 80, 22));

        // 分类切条（自绘，点击区在下方 OnMouseDown 处理）
        var seg = new RectangleF(110, 98, 330, 38);
        Theme.FillRound(g, seg, 9, Theme.PanelAlt);
        Theme.StrokeRound(g, seg, 9, Theme.Line);
        for (int i = 0; i < Cats.Length; i++)
        {
            var cell = new RectangleF(seg.X + 3 + i * 108, seg.Y + 3, 108, seg.Height - 6);
            bool on = Cats[i] == _cat;
            if (on) { Theme.FillRound(g, cell, 7, Theme.Accent); }
            Theme.DrawText(g, Cats[i].Title(), Theme.Font(9f, true), on ? Color.White : Theme.Dim, cell, StringAlignment.Center);
        }

        using (var pen = new Pen(Color.FromArgb(80, Theme.Line)))
            g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.X >= 110 && e.X <= 443 && e.Y >= 98 && e.Y <= 136)
        {
            int idx = Math.Clamp((e.X - 113) / 108, 0, Cats.Length - 1);
            if (_cat != Cats[idx]) UiSound.Click();
            _cat = Cats[idx];
            Invalidate();
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Cursor = e.Y < 84 || (e.X >= 110 && e.X <= 443 && e.Y >= 98 && e.Y <= 136) ? Cursors.Default : Cursors.Default;
    }

    protected override void WndProc(ref Message m)
    {
        const int WM_NCHITTEST = 0x84, HTCAPTION = 2;
        if (m.Msg == WM_NCHITTEST)
        {
            var pos = PointToClient(new Point((short)(m.LParam.ToInt64() & 0xFFFF), (short)((m.LParam.ToInt64() >> 16) & 0xFFFF)));
            if (pos.Y < 84) { m.Result = (IntPtr)HTCAPTION; return; }
        }
        base.WndProc(ref m);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private static void ToggleBtn(UiButton b, bool active)
    {
        b.Style = active ? UiButton.Kind.Primary : UiButton.Kind.Ghost;
        b.Invalidate();
    }
}
