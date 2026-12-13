using LeiMeng.Controls;
using LeiMeng.Core;

namespace LeiMeng.Pages;

/// <summary>
/// v1.34.14（玩家 m39674 反馈「解压后立即更新 Vodka 和 LarpCity 都下载失败」）：
/// 镜像全挂时给玩家一条自己动手的路 —— 把任意一个能用的下载链接贴进来，启动器直接用它下。
/// </summary>
public sealed class LinkDialog : Form
{
    private readonly UiTextBox _url;
    private readonly UiButton _ok, _cancel;

    /// <summary>玩家贴进来的地址（取消时为空）。</summary>
    public string Url => _url.Text.Trim();

    public LinkDialog(string fileName)
    {
        Text = I18n.T("粘贴下载链接");
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        ClientSize = new Size(720, 262);

        var l1 = new Label
        {
            Text = I18n.F("要下的文件：{0}", fileName),
            ForeColor = Theme.Text,
            Font = Theme.Font(9.4f),
            AutoSize = true,
            Location = new Point(24, 20)
        };
        var l2 = new Label
        {
            Text = I18n.T("把任意一个能用的下载链接贴进来 —— 别的镜像、网盘直链、别人传给你的地址都行；\n下好的文件名会自动改成上面这个，装完能直接用。"),
            ForeColor = Theme.Dim,
            Font = Theme.Font(8.6f),
            AutoSize = false,
            Location = new Point(24, 50),
            Size = new Size(672, 74)
        };
        _url = new UiTextBox { Placeholder = "https://" };
        _url.SetBounds(24, 130, 672, 40);

        _ok = new UiButton { Text = I18n.T("用这个链接下载"), Style = UiButton.Kind.Primary, IconKind = "download", Height = 44, MinWidth = 160 };
        _cancel = new UiButton { Text = I18n.T("取消"), Style = UiButton.Kind.Ghost, Height = 44, MinWidth = 96 };
        _ok.SyncWidth();
        _cancel.SyncWidth();
        _cancel.SetBounds(ClientSize.Width - 24 - _cancel.Width, 196, _cancel.Width, 44);
        _ok.SetBounds(_cancel.Left - 10 - _ok.Width, 196, _ok.Width, 44);
        _ok.Click += (_, _) =>
        {
            var u = Url;
            if (u.Length == 0) { _url.Focus(); return; }
            if (!u.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !u.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                u = "https://" + u;
            _url.Text = u;
            DialogResult = DialogResult.OK;
            Close();
        };
        _cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };

        Controls.AddRange(new Control[] { l1, l2, _url, _ok, _cancel });
        AcceptButton = null;
        Shown += (_, _) => _url.Focus();
    }
}
