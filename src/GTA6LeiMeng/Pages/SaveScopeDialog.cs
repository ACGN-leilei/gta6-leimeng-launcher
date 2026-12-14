using LeiMeng.Controls;
using LeiMeng.Core;

namespace LeiMeng.Pages;

public sealed class SaveScopePick
{
    public bool All;
    public string SlotKey = "";
    public string Label = "";
}

/// <summary>v1.34.28：导出/导入存档时选择范围 —— 全部存档或单个存档槽。</summary>
public sealed class SaveScopeDialog : Form
{
    public SaveScopePick? Pick { get; private set; }

    public SaveScopeDialog(string title, string subtitle, List<SaveScopePick> picks)
    {
        Text = I18n.T(title);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        Font = Theme.Font(9.5f);
        int w = 660;
        int rowsH = Math.Min(360, Math.Max(46, picks.Count * 46));
        ClientSize = new Size(w, 176 + rowsH);
        var head = new Label
        {
            Text = I18n.T(title),
            Font = Theme.Font(12f, true),
            ForeColor = Theme.Text,
            AutoSize = true,
            Location = new Point(24, 18)
        };
        var sub = new Label
        {
            Text = I18n.T(subtitle),
            Font = Theme.Font(8.8f),
            ForeColor = Theme.Dim,
            Location = new Point(24, 52),
            Size = new Size(w - 48, 44)
        };
        var list = new Panel
        {
            Location = new Point(20, 104),
            Size = new Size(w - 40, rowsH),
            BackColor = Theme.Bg,
            AutoScroll = picks.Count * 46 > rowsH
        };
        int y = 0;
        foreach (var it in picks)
        {
            var p = it;
            var b = new UiButton
            {
                Text = it.Label,
                Style = it.All ? UiButton.Kind.Soft : UiButton.Kind.Ghost,
                FitToText = false,
                Height = 38
            };
            b.SetBounds(4, y, w - 72, 38);
            b.Click += (_, _) => { Pick = p; DialogResult = DialogResult.OK; Close(); };
            list.Controls.Add(b);
            y += 46;
        }
        var cancel = new UiButton { Text = "取消", Style = UiButton.Kind.Ghost, Height = 38, MinWidth = 96 };
        cancel.SyncWidth();
        cancel.SetBounds(w - 24 - cancel.Width, 104 + rowsH + 14, cancel.Width, 38);
        cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        Controls.AddRange(new Control[] { head, sub, list, cancel });
        KeyPreview = true;
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); }
        };
    }
}
