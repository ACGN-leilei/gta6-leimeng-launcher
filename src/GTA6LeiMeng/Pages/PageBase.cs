using System.Drawing.Drawing2D;
using LeiMeng.Controls;
using LeiMeng.Core;

namespace LeiMeng.Pages;

public abstract class PageBase : UserControl
{
    protected readonly MainForm Host;
    protected const int Pad = 30;

    protected PageBase(MainForm host)
    {
        Host = host;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.SupportsTransparentBackColor |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Bg;
        DoubleBuffered = true;
    }

    // v1.32.0：标题与副标题在赋值时过词典（页里都是中文原文写的）
    private string _title = "", _subtitle = "";
    public string Title { get => _title; protected set => _title = I18n.T(value ?? ""); }
    public string Subtitle { get => _subtitle; protected set => _subtitle = I18n.T(value ?? ""); }

    /// <summary>内嵌到容器页时不画大标题，内容从顶部开始（省掉 104px 标题区）。</summary>
    public bool Compact { get; set; }

    protected int ContentTop => Compact ? 8 : 104;
    protected int ContentWidth => Math.Max(600, Width - Pad * 2);

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Quality(g);
        if (Compact)
        {
            g.Clear(Theme.Bg);
            return;
        }
        using var br = new LinearGradientBrush(new Rectangle(0, 0, Math.Max(1, Width), Math.Max(1, Height)),
            Color.FromArgb(17, 10, 27), Theme.Bg, 90f);
        g.FillRectangle(br, ClientRectangle);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Quality(g);

        if (!Compact)
        {
            // 顶部标题
            Theme.DrawText(g, Title, Theme.Font(22f, true), Theme.Text, new RectangleF(Pad, 22, Width - Pad * 2 - 240, 40));
            Theme.DrawText(g, Subtitle, Theme.Font(9f), Theme.Dim, new RectangleF(Pad, 64, Width - Pad * 2 - 240, 26));

            using (var pen = new Pen(Color.FromArgb(60, Theme.Line)))
                g.DrawLine(pen, Pad, 96, Width - Pad, 96);
        }

        base.OnPaint(e);
    }

    public virtual void OnShown() { }
    public virtual void OnHidden() { }

    protected static void ToggleBtn(UiButton b, bool active)
    {
        b.Style = active ? UiButton.Kind.Primary : UiButton.Kind.Ghost;
        b.Invalidate();
    }
}
