using LeiMeng.Controls;
using LeiMeng.Core;

namespace LeiMeng.Pages;

/// <summary>v1.8.4：MMD 包要换到谁身上 —— jason / lucia / 双主角。</summary>
public sealed class ActorPickDialog : Form
{
    public PedMap.Actor Actor { get; private set; } = PedMap.Actor.Jason;

    public ActorPickDialog()
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(420, 226);
        BackColor = Theme.Panel;
        DoubleBuffered = true;

        var jason = Make("jason（男主角）", 24, 78);
        var lucia = Make("lucia（女主角）", 24, 122);
        var both = Make("双主角（两个都换）", 24, 166);
        jason.Click += (_, _) => Pick(PedMap.Actor.Jason);
        lucia.Click += (_, _) => Pick(PedMap.Actor.Lucia);
        both.Click += (_, _) => Pick(PedMap.Actor.Both);
        Controls.Add(jason);
        Controls.Add(lucia);
        Controls.Add(both);

        var cancel = new UiButton { Text = "取消", Style = UiButton.Kind.Ghost, Height = 30, MinWidth = 78 };
        cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        cancel.SetBounds(ClientSize.Width - 102, ClientSize.Height - 44, 78, 30);
        Controls.Add(cancel);
    }

    private UiButton Make(string text, int x, int y)
    {
        var b = new UiButton { Text = text, Style = UiButton.Kind.Soft, Height = 34 };
        b.SetBounds(x, y, ClientSize.Width - 48, 34);
        return b;
    }

    private void Pick(PedMap.Actor a)
    {
        Actor = a;
        DialogResult = DialogResult.OK;
        Close();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.FillRound(g, new RectangleF(0, 0, ClientSize.Width, ClientSize.Height), 14, Theme.Panel);
        Theme.DrawText(g, "换到哪个角色身上", Theme.Font(15f, true), Theme.Text, new RectangleF(24, 22, 360, 28));
        Theme.DrawText(g, "双主角会把同一张贴图同时写进 jason 与 lucia 的对应部位", Theme.Font(9f), Theme.Dim,
            new RectangleF(24, 52, 372, 20));
        base.OnPaint(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left && e.Y < 56) { base.OnMouseDown(e); return; }
        base.OnMouseDown(e);
    }
}