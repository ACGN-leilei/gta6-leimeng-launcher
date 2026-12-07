using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Reflection;

namespace LeiMeng;

public static class Theme
{
    public static readonly Color Bg = Color.FromArgb(10, 6, 16);
    public static readonly Color Bg2 = Color.FromArgb(21, 12, 34);
    public static readonly Color Side = Color.FromArgb(16, 10, 26);
    public static readonly Color Panel = Color.FromArgb(23, 16, 33);
    public static readonly Color PanelAlt = Color.FromArgb(30, 21, 41);
    public static readonly Color PanelHover = Color.FromArgb(40, 28, 56);
    public static readonly Color Line = Color.FromArgb(46, 35, 64);
    public static readonly Color LineSoft = Color.FromArgb(36, 27, 50);
    public static readonly Color Text = Color.FromArgb(247, 242, 255);
    public static readonly Color Dim = Color.FromArgb(172, 158, 194);
    public static readonly Color Mute = Color.FromArgb(110, 97, 131);
    public static readonly Color Accent = Color.FromArgb(177, 108, 255);
    public static readonly Color Accent2 = Color.FromArgb(255, 95, 162);
    public static readonly Color Accent3 = Color.FromArgb(255, 159, 69);
    public static readonly Color Ok = Color.FromArgb(74, 222, 128);
    public static readonly Color Warn = Color.FromArgb(251, 191, 36);
    public static readonly Color Err = Color.FromArgb(251, 113, 133);

    public static Font Font(float size, bool bold = false)
        => new Font("Microsoft YaHei UI", size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Point);

    public static Font Mono(float size) => new Font("Consolas", size, FontStyle.Regular, GraphicsUnit.Point);

    private static Image? _logo;
    private static Image? _splash;

    public static Image? Logo => _logo ??= LoadAsset("logo.png");
    public static Image? Splash => _splash ??= LoadAsset("splash.png");

    private static Image? LoadAsset(string name)
    {
        try
        {
            using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
            if (s == null) return null;
            var ms = new MemoryStream();
            s.CopyTo(ms);
            ms.Position = 0;
            return Image.FromStream(ms);
        }
        catch { return null; }
    }

    public static GraphicsPath Round(RectangleF r, float radius)
    {
        var p = new GraphicsPath();
        if (radius <= 0.1f) { p.AddRectangle(r); return p; }
        float d = radius * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    public static void FillRound(Graphics g, RectangleF r, float radius, Color c)
    {
        using var p = Round(r, radius);
        using var b = new SolidBrush(c);
        g.FillPath(b, p);
    }

    public static void FillRound(Graphics g, RectangleF r, float radius, Brush b)
    {
        using var p = Round(r, radius);
        g.FillPath(b, p);
    }

    public static void StrokeRound(Graphics g, RectangleF r, float radius, Color c, float w = 1f)
    {
        using var p = Round(r, radius);
        using var pen = new Pen(c, w);
        g.DrawPath(pen, p);
    }

    public static void Gradient(Graphics g, RectangleF r, float radius, Color a, Color b, float angle = 0f)
    {
        using var p = Round(r, radius);
        using var br = new LinearGradientBrush(r, a, b, angle);
        g.FillPath(br, p);
    }

    public static void Glow(Graphics g, PointF center, float radius, Color color, int alpha)
    {
        using var path = new GraphicsPath();
        path.AddEllipse(center.X - radius, center.Y - radius, radius * 2, radius * 2);
        using var br = new PathGradientBrush(path)
        {
            CenterColor = Color.FromArgb(alpha, color),
            SurroundColors = new[] { Color.FromArgb(0, color) }
        };
        g.FillPath(br, path);
    }

    public static void Quality(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
    }

    public static void DrawText(Graphics g, string text, Font font, Color color, RectangleF rect,
        StringAlignment align = StringAlignment.Near, StringAlignment line = StringAlignment.Center, bool wrap = false)
    {
        text = LeiMeng.Core.I18n.T(text);
        using var br = new SolidBrush(color);
        using var sf = new StringFormat
        {
            Alignment = align,
            LineAlignment = line,
            Trimming = StringTrimming.EllipsisCharacter,
            FormatFlags = wrap ? 0 : StringFormatFlags.NoWrap
        };
        g.DrawString(text, font, br, rect, sf);
    }

    /// <summary>简单矢量图标，避免依赖图标字体。</summary>
    public static void Glyph(Graphics g, RectangleF r, string kind, Color color, float weight = 1.6f)
    {
        using var pen = new Pen(color, weight) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        using var br = new SolidBrush(color);
        float x = r.X, y = r.Y, w = r.Width, h = r.Height;
        switch (kind)
        {
            case "play":
                using (var p = new GraphicsPath())
                {
                    p.AddPolygon(new[]
                    {
                        new PointF(x + w * 0.28f, y + h * 0.16f),
                        new PointF(x + w * 0.84f, y + h * 0.5f),
                        new PointF(x + w * 0.28f, y + h * 0.84f)
                    });
                    g.FillPath(br, p);
                }
                break;
            case "sliders":
                g.DrawLine(pen, x + w * 0.12f, y + h * 0.28f, x + w * 0.88f, y + h * 0.28f);
                g.DrawLine(pen, x + w * 0.12f, y + h * 0.5f, x + w * 0.88f, y + h * 0.5f);
                g.DrawLine(pen, x + w * 0.12f, y + h * 0.72f, x + w * 0.88f, y + h * 0.72f);
                g.FillEllipse(br, x + w * 0.30f, y + h * 0.20f, w * 0.16f, w * 0.16f);
                g.FillEllipse(br, x + w * 0.56f, y + h * 0.42f, w * 0.16f, w * 0.16f);
                g.FillEllipse(br, x + w * 0.42f, y + h * 0.64f, w * 0.16f, w * 0.16f);
                break;
            case "chip":
                Theme.StrokeRound(g, new RectangleF(x + w * 0.22f, y + h * 0.22f, w * 0.56f, h * 0.56f), 3, color, weight);
                Theme.FillRound(g, new RectangleF(x + w * 0.40f, y + h * 0.40f, w * 0.20f, h * 0.20f), 2, color);
                for (int i = 0; i < 3; i++)
                {
                    float o = 0.30f + i * 0.20f;
                    g.DrawLine(pen, x + w * 0.22f, y + h * o, x + w * 0.10f, y + h * o);
                    g.DrawLine(pen, x + w * 0.78f, y + h * o, x + w * 0.90f, y + h * o);
                }
                break;
            case "box":
                g.DrawRectangle(pen, x + w * 0.16f, y + h * 0.16f, w * 0.68f, h * 0.68f);
                g.DrawLine(pen, x + w * 0.16f, y + h * 0.38f, x + w * 0.84f, y + h * 0.38f);
                g.DrawLine(pen, x + w * 0.40f, y + h * 0.38f, x + w * 0.40f, y + h * 0.84f);
                break;
            case "cloud":
                using (var p = new GraphicsPath())
                {
                    p.AddArc(x + w * 0.14f, y + h * 0.40f, w * 0.34f, h * 0.34f, 150, 240);
                    p.AddArc(x + w * 0.36f, y + h * 0.24f, w * 0.36f, h * 0.36f, 180, 200);
                    p.AddArc(x + w * 0.56f, y + h * 0.42f, w * 0.32f, h * 0.32f, 270, 220);
                    p.AddLine(x + w * 0.22f, y + h * 0.74f, x + w * 0.74f, y + h * 0.74f);
                    g.DrawPath(pen, p);
                }
                break;
            case "info":
                g.DrawEllipse(pen, x + w * 0.14f, y + h * 0.14f, w * 0.72f, h * 0.72f);
                g.FillEllipse(br, x + w * 0.46f, y + h * 0.30f, w * 0.09f, h * 0.09f);
                g.DrawLine(pen, x + w * 0.5f, y + h * 0.46f, x + w * 0.5f, y + h * 0.72f);
                break;
            case "folder":
                using (var p = new GraphicsPath())
                {
                    p.AddPolygon(new[]
                    {
                        new PointF(x + w * 0.12f, y + h * 0.30f),
                        new PointF(x + w * 0.42f, y + h * 0.30f),
                        new PointF(x + w * 0.50f, y + h * 0.40f),
                        new PointF(x + w * 0.88f, y + h * 0.40f),
                        new PointF(x + w * 0.88f, y + h * 0.80f),
                        new PointF(x + w * 0.12f, y + h * 0.80f)
                    });
                    g.DrawPolygon(pen, p.PathPoints);
                }
                break;
            case "refresh":
                g.DrawArc(pen, x + w * 0.16f, y + h * 0.16f, w * 0.68f, h * 0.68f, -40, 280);
                using (var p = new GraphicsPath())
                {
                    p.AddPolygon(new[]
                    {
                        new PointF(x + w * 0.74f, y + h * 0.06f),
                        new PointF(x + w * 0.92f, y + h * 0.28f),
                        new PointF(x + w * 0.66f, y + h * 0.32f)
                    });
                    g.FillPath(br, p);
                }
                break;
            case "user":
                g.DrawEllipse(pen, x + w * 0.34f, y + h * 0.14f, w * 0.32f, h * 0.32f);
                g.DrawArc(pen, x + w * 0.18f, y + h * 0.50f, w * 0.64f, h * 0.56f, 200, 140);
                break;
            case "car":
                using (var p = new GraphicsPath())
                {
                    p.AddLines(new[]
                    {
                        new PointF(x + w * 0.10f, y + h * 0.62f),
                        new PointF(x + w * 0.22f, y + h * 0.40f),
                        new PointF(x + w * 0.70f, y + h * 0.40f),
                        new PointF(x + w * 0.88f, y + h * 0.62f),
                        new PointF(x + w * 0.88f, y + h * 0.74f),
                        new PointF(x + w * 0.10f, y + h * 0.74f)
                    });
                    g.DrawPath(pen, p);
                }
                g.FillEllipse(br, x + w * 0.20f, y + h * 0.66f, w * 0.16f, h * 0.16f);
                g.FillEllipse(br, x + w * 0.64f, y + h * 0.66f, w * 0.16f, h * 0.16f);
                break;
            case "power":
                g.DrawArc(pen, x + w * 0.18f, y + h * 0.20f, w * 0.64f, h * 0.64f, 110, 320);
                g.DrawLine(pen, x + w * 0.5f, y + h * 0.10f, x + w * 0.5f, y + h * 0.46f);
                break;
            case "download":
                g.DrawLine(pen, x + w * 0.5f, y + h * 0.14f, x + w * 0.5f, y + h * 0.66f);
                g.DrawLine(pen, x + w * 0.26f, y + h * 0.44f, x + w * 0.5f, y + h * 0.68f);
                g.DrawLine(pen, x + w * 0.74f, y + h * 0.44f, x + w * 0.5f, y + h * 0.68f);
                g.DrawLine(pen, x + w * 0.18f, y + h * 0.86f, x + w * 0.82f, y + h * 0.86f);
                break;
            case "close":
                g.DrawLine(pen, x + w * 0.26f, y + h * 0.26f, x + w * 0.74f, y + h * 0.74f);
                g.DrawLine(pen, x + w * 0.74f, y + h * 0.26f, x + w * 0.26f, y + h * 0.74f);
                break;
            case "check":
                g.DrawLines(pen, new[]
                {
                    new PointF(x + w * 0.18f, y + h * 0.54f),
                    new PointF(x + w * 0.42f, y + h * 0.78f),
                    new PointF(x + w * 0.84f, y + h * 0.24f)
                });
                break;
            case "undo":
                g.DrawArc(pen, x + w * 0.16f, y + h * 0.20f, w * 0.68f, h * 0.62f, 40, 280);
                using (var p = new GraphicsPath())
                {
                    p.AddPolygon(new[]
                    {
                        new PointF(x + w * 0.10f, y + h * 0.24f),
                        new PointF(x + w * 0.34f, y + h * 0.16f),
                        new PointF(x + w * 0.30f, y + h * 0.44f)
                    });
                    g.FillPath(br, p);
                }
                break;
            case "spark":
                using (var p = new GraphicsPath())
                {
                    p.AddPolygon(new[]
                    {
                        new PointF(x + w * 0.5f, y + h * 0.08f),
                        new PointF(x + w * 0.63f, y + h * 0.37f),
                        new PointF(x + w * 0.92f, y + h * 0.5f),
                        new PointF(x + w * 0.63f, y + h * 0.63f),
                        new PointF(x + w * 0.5f, y + h * 0.92f),
                        new PointF(x + w * 0.37f, y + h * 0.63f),
                        new PointF(x + w * 0.08f, y + h * 0.5f),
                        new PointF(x + w * 0.37f, y + h * 0.37f)
                    });
                    g.DrawPolygon(pen, p.PathPoints);
                }
                break;
            case "wrench":
                using (var p = new GraphicsPath())
                {
                    p.AddArc(x + w * 0.42f, y + h * 0.06f, w * 0.5f, h * 0.5f, 150, 240);
                    g.DrawPath(pen, p);
                }
                g.DrawLine(pen, x + w * 0.46f, y + h * 0.30f, x + w * 0.20f, y + h * 0.74f);
                g.DrawLine(pen, x + w * 0.30f, y + h * 0.86f, x + w * 0.16f, y + h * 0.72f);
                break;
            default:
                g.DrawRectangle(pen, x + w * 0.2f, y + h * 0.2f, w * 0.6f, h * 0.6f);
                break;
        }
    }
}
