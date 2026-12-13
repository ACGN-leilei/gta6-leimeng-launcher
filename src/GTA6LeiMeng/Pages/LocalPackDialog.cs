using LeiMeng.Controls;
using LeiMeng.Core;

namespace LeiMeng.Pages;

/// <summary>
/// v1.34.15（玩家 m39929「还是下载失败」）：给玩家一个「用你电脑上已经有的包」的出口 ——
/// 自动在下载 / 桌面 / 文档 / 各盘根目录找 .zip 与 .exe，按文件名与大小打分列出来，选一个直接装。
/// 找不到也能自己浏览挑文件。
/// </summary>
public sealed class LocalPackDialog : Form
{
    private readonly PackList _list;
    private readonly UiButton _use, _browse, _cancel;
    private readonly Label _hint;

    /// <summary>玩家选中的文件（取消时为空）。</summary>
    public string Picked = "";

    private LocalPackDialog(string layer, string wantName, List<LocalPack> packs)
    {
        Text = I18n.F("{0} 更新失败 · 找本机的包", layer);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        ClientSize = new Size(880, 560);

        _hint = new Label
        {
            Text = packs.Count > 0
                ? I18n.F("下载没成功。我在下载 / 桌面 / 文档 / 各个盘的根目录里找到 {0} 个可能是它的文件 —— 选一个直接用，不用再下。", packs.Count)
                : I18n.F("下载没成功，我在常见位置没找到 {0}。你之前下过的话，点「浏览其他文件…」自己挑一个 zip 或 exe。", wantName),
            ForeColor = Theme.Dim,
            Font = Theme.Font(8.8f),
            AutoSize = false,
            Location = new Point(24, 18),
            Size = new Size(832, 52)
        };

        _list = new PackList();
        _list.SetBounds(24, 76, 832, 396);
        _list.SetItems(packs);

        _use = new UiButton { Text = I18n.T("用这个安装"), Style = UiButton.Kind.Primary, IconKind = "download", Height = 44, MinWidth = 150 };
        _browse = new UiButton { Text = I18n.T("浏览其他文件…"), Style = UiButton.Kind.Soft, IconKind = "box", Height = 44, MinWidth = 150 };
        _cancel = new UiButton { Text = I18n.T("取消"), Style = UiButton.Kind.Ghost, Height = 44, MinWidth = 96 };
        foreach (var b in new[] { _use, _browse, _cancel }) b.SyncWidth();
        _cancel.SetBounds(ClientSize.Width - 24 - _cancel.Width, 496, _cancel.Width, 44);
        _browse.SetBounds(_cancel.Left - 10 - _browse.Width, 496, _browse.Width, 44);
        _use.SetBounds(_browse.Left - 10 - _use.Width, 496, _use.Width, 44);
        _use.Enabled = packs.Count > 0;

        _use.Click += (_, _) =>
        {
            var it = _list.Selected;
            if (it == null) return;
            Picked = it.Path;
            DialogResult = DialogResult.OK;
            Close();
        };
        _list.Picked += (_, _) =>
        {
            var it = _list.Selected;
            if (it == null) return;
            Picked = it.Path;
            DialogResult = DialogResult.OK;
            Close();
        };
        _browse.Click += (_, _) => Browse();
        _cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };

        Controls.AddRange(new Control[] { _hint, _list, _use, _browse, _cancel });
    }

    private void Browse()
    {
        using var dlg = new OpenFileDialog
        {
            Title = I18n.T("选一个更新包（zip 或 exe）"),
            Filter = I18n.T("更新包 (*.zip;*.7z;*.rar;*.exe)|*.zip;*.7z;*.rar;*.exe|所有文件 (*.*)|*.*"),
            CheckFileExists = true
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        Picked = dlg.FileName;
        DialogResult = DialogResult.OK;
        Close();
    }

    /// <summary>扫一遍并弹窗；返回玩家选中的文件路径，取消返回 null。</summary>
    public static string? Ask(IWin32Window owner, string layer, string repo, string wantName)
    {
        List<LocalPack> packs;
        try { packs = LocalPacks.Find(layer, repo, wantName); }
        catch { packs = new List<LocalPack>(); }
        using var dlg = new LocalPackDialog(layer, wantName, packs);
        return dlg.ShowDialog(owner) == DialogResult.OK && dlg.Picked.Length > 0 ? dlg.Picked : null;
    }
}

/// <summary>本机候选包列表（自绘行：文件名 / 大小 · 时间 · 从哪看出像 / 完整路径）。</summary>
internal sealed class PackList : Control
{
    public event EventHandler? Picked;
    public List<LocalPack> Items { get; private set; } = new();
    public LocalPack? Selected => _sel >= 0 && _sel < Items.Count ? Items[_sel] : null;
    private int _sel = -1;
    private const int RowH = 64;

    public PackList()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw, true);
        DoubleBuffered = true;
        Cursor = Cursors.Hand;
    }

    public void SetItems(List<LocalPack> items)
    {
        Items = items;
        _sel = items.Count > 0 ? 0 : -1;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        int idx = (e.Y - 8) / RowH;
        if (e.Y >= 8 && idx >= 0 && idx < Items.Count)
        {
            UiSound.Click();
            _sel = idx;
            if (e.Clicks >= 2) Picked?.Invoke(this, EventArgs.Empty);
            Invalidate();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Quality(g);
        g.Clear(Theme.Panel);

        if (Items.Count == 0)
        {
            Theme.DrawText(g, I18n.T("没找到 · 点下面的「浏览其他文件…」自己挑"), Theme.Font(9f), Theme.Mute,
                new RectangleF(16, 20, Width - 32, 24));
            return;
        }

        int y = 8;
        for (int i = 0; i < Items.Count && y < Height; i++)
        {
            var it = Items[i];
            var r = new RectangleF(6, y, Width - 12, RowH - 8);
            bool on = i == _sel;
            Theme.FillRound(g, r, 12, on ? Color.FromArgb(60, Theme.Accent) : Color.FromArgb(30, 255, 255, 255));
            if (on) Theme.StrokeRound(g, r, 12, Color.FromArgb(150, Theme.Accent));

            Theme.DrawText(g, it.Name, Theme.Font(9.6f, true), Theme.Text, new RectangleF(r.X + 16, r.Y + 8, r.Width - 220, 22));
            Theme.DrawText(g, it.SizeText + "  " + it.TimeText, Theme.Font(8.6f), Theme.Accent2,
                new RectangleF(r.Right - 210, r.Y + 10, 194, 20), StringAlignment.Far);
            Theme.DrawText(g, it.Why + "  ·  " + it.Path, Theme.Font(8f), Theme.Dim,
                new RectangleF(r.X + 16, r.Y + 32, r.Width - 32, 20));
            y += RowH;
        }
    }
}
