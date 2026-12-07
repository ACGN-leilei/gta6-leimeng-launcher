using LeiMeng.Controls;
using LeiMeng.Core;

namespace LeiMeng.Pages;

/// <summary>v1.25.0：「按模型找纹理」命中多个纹理槽时，让用户挑一个再去写回。</summary>
public sealed class SlotPickDialog : Form
{
    public PedBinding Picked { get; private set; } = new PedBinding();

    private readonly ListBox _list;
    private readonly string _keyword;
    private readonly Font _titleFont = Theme.Font(15f, true);

    public SlotPickDialog(List<PedBinding> hits, string keyword)
    {
        _keyword = keyword ?? "";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(780, 486);
        BackColor = Theme.Panel;
        DoubleBuffered = true;
        Font = Theme.Font(9.5f);
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);

        _list = new ListBox
        {
            Location = new Point(20, 96),
            Size = new Size(740, 320),
            BackColor = Theme.Bg,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.None,
            Font = Theme.Mono(9f),
            DrawMode = DrawMode.OwnerDrawFixed,
            ItemHeight = 24,
            IntegralHeight = false,
            SelectionMode = SelectionMode.One,
        };
        _list.DrawItem += DrawRow;
        _list.DoubleClick += (_, _) => Accept();
        foreach (var h in hits) _list.Items.Add(h);
        if (_list.Items.Count > 0) _list.SelectedIndex = 0;

        var ok = new UiButton { Text = "用这一条", Style = UiButton.Kind.Primary, Height = 36, MinWidth = 150 };
        ok.SetBounds(20, ClientSize.Height - 62, 150, 36);
        ok.Click += (_, _) => Accept();

        var cancel = new UiButton { Text = "取消", Style = UiButton.Kind.Ghost, Height = 36, MinWidth = 96 };
        cancel.SetBounds(ClientSize.Width - 116, ClientSize.Height - 62, 96, 36);
        cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };

        Controls.AddRange(new Control[] { _list, ok, cancel });
    }

    private void DrawRow(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _list.Items.Count) return;
        if (_list.Items[e.Index] is not PedBinding b) return;
        var g = e.Graphics;
        var r = e.Bounds;
        var sel = (e.State & DrawItemState.Selected) != 0;
        using (var bg = new SolidBrush(sel ? Color.FromArgb(54, 40, 96) : (e.Index % 2 == 0 ? Theme.Panel : Theme.Bg)))
            g.FillRectangle(bg, r);
        // v1.25.2：把 drawable 名带进列表 —— 同一个部件族有 fr1（女）/ mr1（男）几十个变体，
        // 只显示库名+序号根本分不清哪条对应身上那件，名字是唯一的判断依据。
        var nm = b.Drawable ?? "";
        if (nm.Length > 40) nm = nm.Substring(0, 40);
        var text = b.Store.Replace(".ttpf", "") + "  #" + b.Index + "\u2003" + b.Width + "x" + b.Height + "  " + b.Format +
                   (b.Writable ? "" : "（写不了）") + "\u2003" + nm + "\u2003" + b.Slot;
        var color = sel ? Theme.Text : (b.Writable ? Theme.Dim : Theme.Mute);
        Theme.DrawText(g, text, Theme.Mono(9f), color, new RectangleF(r.X + 8, r.Y + 3, r.Width - 16, r.Height - 4));
        if (sel)
        {
            using var pen = new Pen(Theme.Accent, 2f);
            g.DrawLine(pen, r.Left, r.Bottom - 1, r.Right, r.Bottom - 1);
        }
    }

    private void Accept()
    {
        if (_list.SelectedItem is not PedBinding b) return;
        Picked = b;
        DialogResult = DialogResult.OK;
        Close();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Quality(g);
        Theme.FillRound(g, new RectangleF(0, 0, ClientSize.Width, ClientSize.Height), 14, Theme.Panel);
        Theme.DrawText(g, "按模型找纹理 · " + _keyword, _titleFont, Theme.Text, new RectangleF(24, 20, 600, 30));
        Theme.DrawText(g, "下面这些纹理库槽位就是这条 drawable 的材质真正读的图（同一 hash 命中就一定是它）。挑一条，工具会自动切到那个库并选中。",
            Theme.Font(9f), Theme.Dim, new RectangleF(24, 54, 730, 20));
        Theme.DrawText(g, "名字里的 _mr1 = 男角色 / _fr1 = 女角色；只想看男款就把关键字写成 tanktopcasual_mr1 再点一次。", Theme.Font(8.6f), Theme.Mute,
            new RectangleF(24, 74, 730, 18));
        base.OnPaint(e);
    }
}
