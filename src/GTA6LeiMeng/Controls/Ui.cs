using System.Drawing.Drawing2D;
using LeiMeng.Core;

namespace LeiMeng.Controls;

public class UiButton : Control
{
    public enum Kind { Primary, Ghost, Soft, Danger }

    private bool _hover, _down;
    private string? _iconKind;
    public Kind Style { get; set; } = Kind.Ghost;

    public string? IconKind
    {
        get => _iconKind;
        set { _iconKind = value; SyncWidth(); Invalidate(); }
    }

    public int Radius { get; set; } = 10;

    /// <summary>v1.32.0：赋值时就翻译（英文界面下 SyncWidth 也按译文算宽）。</summary>
    public override string Text
    {
        get => base.Text;
        set => base.Text = I18n.T(value ?? "");
    }

    /// <summary>按文字宽度自动调整 Width（默认开）。</summary>
    public bool FitToText { get; set; } = true;
    /// <summary>文字左右内边距合计。</summary>
    public int PadH { get; set; } = 44;
    /// <summary>自适应时的最小宽度。</summary>
    public int MinWidth { get; set; } = 74;

    /// <summary>按当前文字 / 字体 / 图标重新计算宽度。</summary>
    public void SyncWidth()
    {
        if (!FitToText || string.IsNullOrEmpty(Text)) return;
        var sz = TextRenderer.MeasureText(Text, Font ?? SystemFonts.DefaultFont);
        int icon = string.IsNullOrEmpty(_iconKind) ? 0 : 28;
        int w = Math.Max(MinWidth, sz.Width + icon + PadH);
        if (w != Width) Width = w;
    }

    public UiButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.SupportsTransparentBackColor |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
        SetStyle(ControlStyles.Selectable, false);
        Font = Theme.Font(9.5f, true);
        ForeColor = Theme.Text;
        Cursor = Cursors.Hand;
        Size = new Size(120, 38);
        BackColor = Color.Transparent;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { _down = true; UiSound.Click(); Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnTextChanged(EventArgs e) { SyncWidth(); Invalidate(); base.OnTextChanged(e); }
    protected override void OnFontChanged(EventArgs e) { SyncWidth(); Invalidate(); base.OnFontChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Quality(g);
        var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        bool enabled = Enabled;
        Color textColor = enabled ? ForeColor : Theme.Mute;

        switch (Style)
        {
            case Kind.Primary:
                if (enabled)
                {
                    var a = _down ? Color.FromArgb(150, 88, 225) : (_hover ? Color.FromArgb(196, 128, 255) : Theme.Accent);
                    var b = _down ? Color.FromArgb(225, 70, 140) : (_hover ? Color.FromArgb(255, 120, 178) : Theme.Accent2);
                    Theme.Gradient(g, r, Radius, a, b);
                    Theme.Glow(g, new PointF(Width * 0.5f, Height * 0.5f), Height * 0.9f, Theme.Accent2, _hover ? 60 : 30);
                }
                else Theme.FillRound(g, r, Radius, Theme.PanelAlt);
                textColor = enabled ? Color.White : Theme.Mute;
                break;
            case Kind.Soft:
                Theme.FillRound(g, r, Radius, _hover ? Theme.PanelHover : Theme.PanelAlt);
                Theme.StrokeRound(g, r, Radius, Theme.LineSoft);
                break;
            case Kind.Danger:
                Theme.FillRound(g, r, Radius, _hover ? Color.FromArgb(70, 251, 113, 133) : Color.FromArgb(38, 30, 40));
                Theme.StrokeRound(g, r, Radius, Color.FromArgb(_hover ? 160 : 90, Theme.Err));
                textColor = Theme.Err;
                break;
            default:
                Theme.FillRound(g, r, Radius, _hover ? Theme.PanelHover : Theme.Panel);
                Theme.StrokeRound(g, r, Radius, _hover ? Theme.Accent : Theme.Line);
                break;
        }

        // v1.33.8：IconKind 传空字符串等于「不要图标」（SyncWidth 早就按 IsNullOrEmpty 算宽度，
        // 这里以前只判 null，空串会画出一个占位小方框）
        bool hasIcon = !string.IsNullOrEmpty(IconKind);
        float iconW = hasIcon ? 16 : 0;
        var sz = TextRenderer.MeasureText(Text, Font);
        float contentW = iconW + (hasIcon && Text.Length > 0 ? 8 : 0) + sz.Width;
        float startX = (Width - contentW) / 2f;

        if (hasIcon)
            Theme.Glyph(g, new RectangleF(startX, (Height - 16) / 2f, 16, 16), IconKind!, textColor);

        var tr = new RectangleF(startX + iconW + (hasIcon && Text.Length > 0 ? 8 : 0), 0, sz.Width + 2, Height);
        Theme.DrawText(g, Text, Font, textColor, tr);
    }
}

public class UiTextBox : Control
{
    private readonly TextBox _inner = new();
    private bool _focus;
    public string Placeholder { get; set; } = "";

    [System.Diagnostics.CodeAnalysis.AllowNull]
    public override string Text
    {
        get => _inner.Text;
        set => _inner.Text = value ?? string.Empty;
    }

    public TextBox Inner => _inner;
    public new event EventHandler? TextChanged;

    public UiTextBox()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.SupportsTransparentBackColor |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Size = new Size(320, 38);
        BackColor = Theme.Panel;
        _inner.BorderStyle = BorderStyle.None;
        _inner.BackColor = Theme.PanelAlt;
        _inner.ForeColor = Theme.Text;
        _inner.Font = Theme.Font(9.5f);
        _inner.AutoSize = false;
        Controls.Add(_inner);
        _inner.TextChanged += (_, _) => { TextChanged?.Invoke(this, EventArgs.Empty); Invalidate(); };
        _inner.GotFocus += (_, _) => { _focus = true; Invalidate(); };
        _inner.LostFocus += (_, _) => { _focus = false; Invalidate(); };
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        _inner.SetBounds(12, (Height - _inner.PreferredHeight) / 2, Width - 24, _inner.PreferredHeight);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Quality(g);
        var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        Theme.FillRound(g, r, 9, Theme.PanelAlt);
        Theme.StrokeRound(g, r, 9, _focus ? Theme.Accent : Theme.Line);
        if (_inner.Text.Length == 0 && Placeholder.Length > 0)
            TextRenderer.DrawText(g, Placeholder, _inner.Font, new Rectangle(12, 0, Width - 24, Height), Theme.Mute,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        base.OnPaint(e);
    }
}

public class DarkCombo : ComboBox
{
    public DarkCombo()
    {
        DropDownStyle = ComboBoxStyle.DropDownList;
        FlatStyle = FlatStyle.Flat;
        DrawMode = DrawMode.OwnerDrawFixed;
        ItemHeight = 24;
        BackColor = Theme.PanelAlt;
        ForeColor = Theme.Text;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg != 0x000F) return;
        try
        {
            using var g = Graphics.FromHwnd(Handle);
            var rc = ClientRectangle;
            using (var b = new SolidBrush(Theme.PanelAlt)) g.FillRectangle(b, rc);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, rc.Width, rc.Height), Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }
        catch { }
    }
}

public class UiCombo : Control
{
    private readonly DarkCombo _box = new();
    public event EventHandler? ValueChanged;

    public ComboBox Inner => _box;

    public string Value
    {
        get => _box.SelectedItem?.ToString() ?? "";
        set
        {
            var idx = _box.Items.IndexOf(value);
            if (idx >= 0) _box.SelectedIndex = idx;
            else if (_box.Items.Count == 0) { _box.Items.Add(value); _box.SelectedIndex = 0; }
        }
    }

    public void Items(IEnumerable<string> items)
    {
        var current = _box.SelectedItem?.ToString();
        _box.Items.Clear();
        foreach (var i in items) _box.Items.Add(i);
        if (current != null && _box.Items.Contains(current)) _box.SelectedItem = current;
        else if (_box.Items.Count > 0) _box.SelectedIndex = 0;
    }

    public UiCombo()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.SupportsTransparentBackColor |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Size = new Size(220, 38);
        _box.DropDownStyle = ComboBoxStyle.DropDownList;
        _box.FlatStyle = FlatStyle.Flat;
        _box.BackColor = Theme.PanelAlt;
        _box.ForeColor = Theme.Text;
        _box.Font = Theme.Font(9.5f);
        _box.DrawMode = DrawMode.OwnerDrawFixed;
        _box.ItemHeight = 24;
        _box.DrawItem += (s, e) =>
        {
            if (e.Index < 0) return;
            var bg = (e.State & DrawItemState.Selected) != 0 ? Theme.PanelHover : Theme.PanelAlt;
            using var b = new SolidBrush(bg);
            e.Graphics.FillRectangle(b, e.Bounds);
            TextRenderer.DrawText(e.Graphics, _box.Items[e.Index]?.ToString() ?? "", _box.Font,
                e.Bounds, Theme.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        };
        _box.DropDown += (_, _) => UiSound.Click();
        // SelectionChangeCommitted 只在用户选定后触发（程序赋值不响），避免页面初始化时连响。
        _box.SelectionChangeCommitted += (_, _) => UiSound.Click();
        _box.SelectedIndexChanged += (_, _) => ValueChanged?.Invoke(this, EventArgs.Empty);
        Controls.Add(_box);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        _box.SetBounds(10, (Height - 24) / 2, Width - 34, 24);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Quality(g);
        var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        Theme.FillRound(g, r, 9, Theme.PanelAlt);
        Theme.StrokeRound(g, r, 9, Theme.Line);
        using var pen = new Pen(Theme.Dim, 1.6f);
        float cx = Width - 18, cy = Height / 2f;
        g.DrawLines(pen, new[] { new PointF(cx - 4, cy - 2), new PointF(cx, cy + 2.5f), new PointF(cx + 4, cy - 2) });
        base.OnPaint(e);
    }
}

public class UiCard : Panel
{
    public int Radius { get; set; } = 14;
    public Color Fill { get; set; } = Theme.Panel;
    public Color Border { get; set; } = Theme.LineSoft;

    public UiCard()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.SupportsTransparentBackColor |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Color.Transparent;
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Quality(g);
        var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        Theme.FillRound(g, r, Radius, Fill);
        Theme.StrokeRound(g, r, Radius, Border);
    }
}

public class NavItem : Control
{
    private bool _hover;
    public bool Selected { get; set; }
    public string IconKind { get; set; } = "box";

    public NavItem()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.SupportsTransparentBackColor |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, false);
        Font = Theme.Font(10f);
        Height = 44;
        Cursor = Cursors.Hand;
        BackColor = Color.Transparent;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Quality(g);
        var r = new RectangleF(10, 3, Width - 20, Height - 6);
        if (Selected)
        {
            Theme.FillRound(g, r, 10, Color.FromArgb(52, 177, 108, 255));
            using var glow = new SolidBrush(Theme.Accent);
            Theme.FillRound(g, new RectangleF(0, Height / 2f - 9, 3, 18), 2, Theme.Accent);
        }
        else if (_hover)
        {
            Theme.FillRound(g, r, 10, Color.FromArgb(24, 255, 255, 255));
        }

        var color = Selected ? Theme.Text : (_hover ? Theme.Text : Theme.Dim);
        Theme.Glyph(g, new RectangleF(24, (Height - 17) / 2f, 17, 17), IconKind, Selected ? Theme.Accent : color, 1.5f);
        Theme.DrawText(g, Text, Font, color, new RectangleF(52, 0, Width - 60, Height));
    }
}

public class ToggleSwitch : Control
{
    private bool _checked;
    private bool _hover;
    public bool Checked
    {
        get => _checked;
        set { _checked = value; Invalidate(); CheckedChanged?.Invoke(this, EventArgs.Empty); }
    }
    public event EventHandler? CheckedChanged;

    public ToggleSwitch()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.SupportsTransparentBackColor |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, false);
        Size = new Size(46, 24);
        Cursor = Cursors.Hand;
        BackColor = Color.Transparent;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnClick(EventArgs e) { UiSound.Click(); Checked = !Checked; base.OnClick(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Quality(g);
        var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        if (_checked) Theme.Gradient(g, r, Height / 2f, Theme.Accent, Theme.Accent2, 0);
        else Theme.FillRound(g, r, Height / 2f, _hover ? Theme.PanelHover : Theme.PanelAlt);
        if (!_checked) Theme.StrokeRound(g, r, Height / 2f, Theme.Line);
        float d = Height - 8;
        float x = _checked ? Width - d - 4 : 4;
        using var b = new SolidBrush(Color.White);
        g.FillEllipse(b, x, 4, d, d);
    }
}

public class UiProgress : Control
{
    private double _value;
    public double Value
    {
        get => _value;
        set { _value = Math.Clamp(value, 0, 1); Invalidate(); }
    }

    public UiProgress()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.SupportsTransparentBackColor |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Height = 6;
        BackColor = Color.Transparent;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Quality(g);
        Theme.FillRound(g, new RectangleF(0, 0, Width, Height), Height / 2f, Theme.PanelAlt);
        if (_value > 0.005)
            Theme.Gradient(g, new RectangleF(0, 0, (float)(Width * _value), Height), Height / 2f, Theme.Accent, Theme.Accent2);
    }
}

/// <summary>标签 + 输入框 + 可选按钮的一行（Foxhound 设置风格）。</summary>
public class FieldRow : Control
{
    private readonly UiTextBox _box = new();
    private readonly UiButton _btn = new();
    public string Label { get; set; } = "";
    public bool ShowButton { get; set; } = true;
    public string ButtonText { get; set; } = "更改…";

    public string Value { get => _box.Text; set => _box.Text = value; }
    public UiTextBox Box => _box;
    public UiButton Button => _btn;
    public event EventHandler? ButtonClick;
    public event EventHandler? ValueChanged;

    public FieldRow()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.SupportsTransparentBackColor |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Height = 44;
        BackColor = Color.Transparent;
        Controls.Add(_box);
        Controls.Add(_btn);
        _btn.Style = UiButton.Kind.Soft;
        _btn.Text = "更改…";
        _btn.Click += (_, _) => ButtonClick?.Invoke(this, EventArgs.Empty);
        _box.TextChanged += (_, _) => ValueChanged?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        int labelW = 126;
        int btnW = ShowButton ? 92 : 0;
        _box.SetBounds(labelW, 3, Width - labelW - (btnW > 0 ? btnW + 8 : 0), 38);
        _btn.Visible = ShowButton;
        if (ShowButton) _btn.SetBounds(Width - btnW, 3, btnW, 38);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Theme.Quality(e.Graphics);
        Theme.DrawText(e.Graphics, Label, Theme.Font(9f), Theme.Dim, new RectangleF(0, 0, 120, Height));
    }
}

/// <summary>小标签，用背景色区分状态。</summary>
public class UiTag : Control
{
    public Color TagColor { get; set; } = Theme.Ok;
    public UiTag()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.SupportsTransparentBackColor |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Font = Theme.Font(8.5f, true);
        Size = new Size(70, 24);
        BackColor = Color.Transparent;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Quality(g);
        var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        Theme.FillRound(g, r, 12, Color.FromArgb(38, TagColor));
        Theme.StrokeRound(g, r, 12, Color.FromArgb(90, TagColor));
        Theme.DrawText(g, Text, Font, TagColor, r, StringAlignment.Center);
    }
}

/// <summary>标签在上、下拉在下的组合控件（Foxhound 右列设置风格）。</summary>
public class ComboField : Control
{
    private readonly UiCombo _combo = new();
    public string Label { get; set; } = "";
    public UiCombo Combo => _combo;
    public string Value { get => _combo.Value; set => _combo.Value = value; }
    public void SetItems(IEnumerable<string> items) => _combo.Items(items);
    public event EventHandler? ValueChanged
    {
        add => _combo.ValueChanged += value;
        remove => _combo.ValueChanged -= value;
    }

    public ComboField()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.SupportsTransparentBackColor |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Height = 62;
        BackColor = Color.Transparent;
        Controls.Add(_combo);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        _combo.SetBounds(0, 22, Width, 38);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Theme.Quality(e.Graphics);
        Theme.DrawText(e.Graphics, Label, Theme.Font(8.8f), Theme.Mute, new RectangleF(0, 0, Width, 20));
    }
}

