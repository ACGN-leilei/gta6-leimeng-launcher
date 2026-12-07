using LeiMeng.Controls;
using LeiMeng.Core;

namespace LeiMeng.Pages;

/// <summary>
/// v1.31.1：删除自定义层 —— 先问删到什么程度（只删登记 / 连程序目录一起删），并单独问要不要先备份。
/// v1.31.2：删除层按钮直接作用于当前选中的层（不再弹菜单挑层）；内置层删不掉，改成「隐藏这一层」。
/// 用户需求原文：「删除层按钮直接删除现在所选中的兼容层，不弹出需要选择的菜单；而且里面那四个兼容层也需要能够删掉」。
/// </summary>
public sealed class DeleteLayerDialog : Form
{
    public enum Mode { Cancel, RegistryOnly, WithDirectory, Hide }

    public Mode Choice { get; private set; } = Mode.Cancel;
    public bool Backup => _backup.Checked;

    /// <summary>v1.31.2：内置层选「隐藏并清程序目录」时为 true（只清程序目录内容，保留 data\ 存档）。</summary>
    public bool Wipe { get; private set; }

    private readonly CheckBox _backup;

    public DeleteLayerDialog(CustomLayer layer) : this(layer.Name, layer.InstallDir, layer.Repo, false) { }

    /// <summary>builtin = 内置四层（larp / Darner / Foxhound / ReVIctory）：只给「隐藏」，绝不删文件。</summary>
    public DeleteLayerDialog(string name, string installDir, string repo, bool builtin)
    {
        Text = builtin ? "隐藏内置层" : "删除自定义层";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        ClientSize = new Size(640, builtin ? 348 : 286);

        var title = new Label
        {
            Text = builtin ? "内置层「" + name + "」" : "要删除「" + name + "」",
            Font = Theme.Font(12f, true),
            ForeColor = Theme.Text,
            AutoSize = true,
            Location = new Point(24, 18)
        };
        var info = new Label
        {
            Text = builtin
                ? "程序目录：" + installDir + Environment.NewLine
                  + "内置层的启动逻辑写在启动器里（启动方式、注入、存档同步都按名字走），没有「登记」可删。" + Environment.NewLine
                  + "可以让它从页签和侧栏「已连接」里隐藏；要腾磁盘就选「隐藏并清程序目录」（保留 data\\ 存档）。"
                : "程序目录：" + installDir + Environment.NewLine + "仓库：" + repo,
            Font = Theme.Font(8.6f),
            ForeColor = Theme.Dim,
            Location = new Point(24, 50),
            Size = new Size(592, builtin ? 64 : 46)
        };
        var ask = new Label
        {
            Text = builtin ? "选一种方式（隐藏只动界面；清目录会删掉除 data\\ 外的文件）：" : "选一种删除方式（内置四层不受影响）：",
            Font = Theme.Font(8.8f),
            ForeColor = Theme.Dim,
            AutoSize = true,
            Location = new Point(24, builtin ? 118 : 106)
        };

        int by = builtin ? 152 : 140;
        var only = new UiButton { Text = "只删启动器登记", Style = UiButton.Kind.Ghost, Height = 44, MinWidth = 150 };
        var all = new UiButton { Text = "删登记 + 程序目录", Style = UiButton.Kind.Danger, Height = 44, MinWidth = 176 };
        var hide = new UiButton { Text = "隐藏这一层", Style = UiButton.Kind.Primary, Height = 44, MinWidth = 140 };
        var wipe = new UiButton { Text = "隐藏并清程序目录", Style = UiButton.Kind.Danger, Height = 44, MinWidth = 176 };
        var cancel = new UiButton { Text = "取消", Style = UiButton.Kind.Ghost, Height = 44, MinWidth = 96 };
        only.SyncWidth();
        all.SyncWidth();
        hide.SyncWidth();
        wipe.SyncWidth();
        cancel.SyncWidth();
        int bx = 24;
        if (builtin)
        {
            hide.SetBounds(bx, by, hide.Width, 44);
            bx += hide.Width + 10;
            wipe.SetBounds(bx, by, wipe.Width, 44);
            bx += wipe.Width + 10;
        }
        else
        {
            only.SetBounds(bx, by, only.Width, 44);
            bx += only.Width + 10;
            all.SetBounds(bx, by, all.Width, 44);
            bx += all.Width + 10;
        }
        cancel.SetBounds(bx, by, cancel.Width, 44);

        _backup = new CheckBox
        {
            Text = (builtin ? "隐藏前先备份" : "删除前先备份") + "这个层的版本文件与设置（存到 layer-backup\\" + name + "\\）",
            ForeColor = Theme.Text,
            BackColor = Theme.Bg,
            Font = Theme.Font(8.8f),
            Checked = !builtin,
            AutoSize = true,
            Location = new Point(24, builtin ? 216 : 200)
        };
        var hint = new Label
        {
            Text = builtin
                ? LeiMeng.Core.I18n.T(@"隐藏只影响界面：页签、侧栏「已连接」、启动方式下拉里暂时看不到它；点「恢复层」随时装回来。") + Environment.NewLine
                  + LeiMeng.Core.I18n.T(@"「隐藏并清程序目录」会删掉安装目录里除 data\ 存档之外的全部文件（含 cache、mods），会再确认一次，删了要重装。")
                : LeiMeng.Core.I18n.T(@"备份只含 exe / dll / ini 这些随版本变的东西，不碰 data\\、cache\\、mods\\；需要时用「版本还原」找回。"),
            Font = Theme.Font(8.2f),
            ForeColor = Theme.Mute,
            Location = new Point(24, builtin ? 240 : 224),
            Size = new Size(600, builtin ? 78 : 56)
        };

        only.Click += (_, _) => Finish(Mode.RegistryOnly);
        all.Click += (_, _) => Finish(Mode.WithDirectory);
        hide.Click += (_, _) => Finish(Mode.Hide);
        wipe.Click += (_, _) => { Wipe = true; Finish(Mode.Hide); };
        cancel.Click += (_, _) => Finish(Mode.Cancel);

        if (builtin) Controls.AddRange(new Control[] { title, info, ask, hide, wipe, cancel, _backup, hint });
        else Controls.AddRange(new Control[] { title, info, ask, only, all, cancel, _backup, hint });
    }

    private void Finish(Mode m)
    {
        Choice = m;
        DialogResult = m == Mode.Cancel ? DialogResult.Cancel : DialogResult.OK;
        Close();
    }
}
