using LeiMeng.Controls;
using LeiMeng.Core;

namespace LeiMeng.Pages;

/// <summary>v1.14.0：键位同步 —— 把「编辑按键」里那套键鼠映射在各兼容层之间读进来、写回去。
/// v1.34.23：每层的键位文件互相独立 —— 读 / 写只碰这一层自己的文件，不跨层同步。
/// 各层格式不同：Foxhound 与 ReVIctory 是 victory 的「name VK 00」，Darner 是「按钮 = 键1, 键2」，
/// Vodka 是「PascalCase 按钮 = 键」，larp 是「语义动作 = 键」。</summary>
public sealed class KeySyncDialog : Form
{
    private readonly InputMap _map;
    private readonly MainForm _host;
    private readonly List<UiButton> _reads = new();
    private readonly List<UiButton> _writes = new();
    private readonly UiButton _close;

    private static readonly string[] LayerNames = { "Vodka", "LarpCity", "Foxhound", "Darner", "ReVIctory" };

    private static readonly string[] LayerHints =
    {
        "读写 E:\\Vodka\\bindings.ini（虚拟手柄按钮 → 键）—— 独立配置，不从 larp 换算",
        "读写 E:\\Larp\\controls.ini（语义动作 = 键，例如 jump = SPACE）—— 独立配置",
        "读写 %LOCALAPPDATA%\\foxhound\\controls.txt —— 独立配置",
        "读写 Darner 数据目录的 bindings.ini（Darner 用 Mouse1 / Mouse2 这套叫法）—— 独立配置",
        "读写 %LOCALAPPDATA%\\revictory\\controls.txt —— 独立配置"
    };

    public KeySyncDialog(InputMap map, MainForm host)
    {
        _map = map;
        _host = host;
        Text = "键位同步";
        FormBorderStyle = FormBorderStyle.None;
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(760, 512);
        BackColor = Theme.Bg;
        DoubleBuffered = true;
        KeyPreview = true;

        for (int i = 0; i < LayerNames.Length; i++)
        {
            var idx = i;
            _reads.Add(Btn("读取", "download", UiButton.Kind.Soft, 96, () => Do(idx, reading: true)));
            _writes.Add(Btn("写入", "check", UiButton.Kind.Soft, 96, () => Do(idx, reading: false)));
        }

        _close = Btn("关闭", "check", UiButton.Kind.Primary, 108, Close);
        Controls.Add(_close);

        InputMap.DarnerHome = host.Config.DarnerHome;
        InputMap.LarpDir = string.IsNullOrWhiteSpace(host.Config.LarpDir) ? host.Config.LarpHome : host.Config.LarpDir;
        InputMap.VodkaDir = string.IsNullOrWhiteSpace(host.Config.VodkaDir) ? host.Config.VodkaHome : host.Config.VodkaDir;
        LayoutAll();
    }

    private UiButton Btn(string text, string? icon, UiButton.Kind kind, int minW, Action onClick)
    {
        var b = new UiButton { Text = text, IconKind = icon, Style = kind, Height = 36, MinWidth = minW };
        b.Click += (_, _) => { UiSound.Click(); onClick(); };
        Controls.Add(b);
        return b;
    }

    private void Do(int layer, bool reading)
    {
        var (ok, msg) = layer switch
        {
            0 => reading ? _map.ImportXboxFromLayerName("vodka") : VodkaKeys.Export(InputMap.VodkaBindingsPath, _map.XboxMap),
            1 => reading ? _map.ImportLarp() : _map.ExportLarp(),
            2 => reading ? _map.ImportFoxhound() : _map.ExportFoxhound(),
            3 => reading ? _map.ImportDarner() : _map.ExportDarner(),
            4 => reading ? _map.ImportRevictory() : _map.ExportRevictory(),
            _ => (false, "")
        };
        if (ok) Logger.Ok(msg); else Logger.Error(msg);
        _host.SetStatus(msg);
        Invalidate();
    }

    private void LayoutAll()
    {
        int y = 108;
        for (int i = 0; i < LayerNames.Length; i++)
        {
            int rowY = y + i * 88;
            _reads[i].SyncWidth();
            _writes[i].SyncWidth();
            _writes[i].SetBounds(Width - 28 - _writes[i].Width, rowY + 12, _writes[i].Width, 36);
            _reads[i].SetBounds(_writes[i].Left - 8 - _reads[i].Width, rowY + 12, _reads[i].Width, 36);
        }
        _close.SyncWidth();
        _close.SetBounds((Width - _close.Width) / 2, Height - 62, _close.Width, 38);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Quality(g);
        Theme.DrawText(g, "键位同步", Theme.Font(15f, true), Theme.Text, new RectangleF(28, 22, Width - 56, 32));
        Theme.DrawText(g, "把「编辑按键」里这套键鼠映射读进 / 写回到各层的键位文件 · 写之前都会备份原文件",
            Theme.Font(9f), Theme.Mute, new RectangleF(28, 56, Width - 56, 24));

        for (int i = 0; i < LayerNames.Length; i++)
        {
            int rowY = 108 + i * 88;
            Theme.DrawText(g, LayerNames[i], Theme.Font(11.5f, true), Theme.Text, new RectangleF(28, rowY, 320, 26));
            Theme.DrawText(g, LayerHints[i], Theme.Font(8.4f), Theme.Mute, new RectangleF(28, rowY + 28, Width - 260, 22));
        }
        base.OnPaint(e);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x84) { m.Result = (IntPtr)2; return; }   // 无边框窗口：拖标题区=拖窗口
        base.WndProc(ref m);
    }
}
