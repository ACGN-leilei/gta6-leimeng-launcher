using System.Drawing.Drawing2D;
using LeiMeng.Controls;
using LeiMeng.Core;

namespace LeiMeng.Pages;

public sealed class SavePage : PageBase
{
    private readonly UiButton _tabSaves, _tabBackups;
    private readonly UiButton _refresh, _openDir, _backup, _delete, _restore, _export, _import;
    // v1.29.2：删掉「升级为通用存档」；新增「显示层」下拉，列表只显示所选兼容层自己的存档
    // v1.29.3：删掉「应用备份替换」「从目标层删除」与导入存档右边的层下拉；「复制到目标层」自带层下拉
    private readonly UiCombo _layerFilter;
    // v1.29.4：备份页的一键还原 / 一键删除（只动备份副本）
    private readonly UiButton _restoreBk, _deleteBk;
    private readonly SaveList _saves;
    private readonly BackupList _backups;
    private readonly Panel _side;
    private bool _showBackups;


    public SavePage(MainForm host) : base(host)
    {
        Title = "存档管理器";
        Subtitle = "扫描所选兼容层的 Xbox 存档容器 · 查看 / 备份 / 导出 / 分发到别的层（存档修改已搬到「内置修改器」）";

        _tabSaves = new UiButton { Text = "当前存档", Style = UiButton.Kind.Primary, IconKind = "box", Height = 38, MinWidth = 120 };
        _tabSaves.Click += (_, _) => Switch(false);
        _tabBackups = new UiButton { Text = "备份列表", Style = UiButton.Kind.Ghost, IconKind = "folder", Height = 38, MinWidth = 120 };
        _tabBackups.Click += (_, _) => Switch(true);
        Controls.Add(_tabSaves);
        Controls.Add(_tabBackups);

        _saves = new SaveList { BackColor = Theme.Panel };
        _saves.SelectionChanged += (_, _) => Invalidate();
        _backups = new BackupList { BackColor = Theme.Panel, Visible = false };
        _backups.SelectionChanged += (_, _) => Invalidate();
        Controls.Add(_saves);
        Controls.Add(_backups);

        _refresh = Btn("刷新", "refresh", UiButton.Kind.Soft, 92, () =>
        {
            Reload();
            Logger.Info($"存档扫描：{_saves.Items.Count} 个存档容器 / {_backups.Items.Count} 份备份");
        });
        _openDir = Btn("打开目录", "folder", UiButton.Kind.Ghost, 104, () =>
        {
            var e = Selected;
            var back = bSelected;
            var dir = e != null ? e.Container : (back != null ? back.Dir : SaveManager.BackupRoot(Host.Config));
            LauncherActions.OpenFolder(dir);
        });
        _backup = Btn("一键备份", "download", UiButton.Kind.Primary, 108, () =>
        {
            var e = Selected;
            if (e == null) { Host.SetStatus(LeiMeng.Core.I18n.T("先选中一个存档")); return; }
            var (ok, msg) = SaveManager.Backup(Host.Config, e);
            if (ok) Logger.Ok(msg); else Logger.Error(msg);
            Host.SetStatus(msg);
            Reload();
        });
        _delete = Btn("一键删除", "undo", UiButton.Kind.Danger, 108, () =>
        {
            var e = Selected;
            if (e == null) { Host.SetStatus(LeiMeng.Core.I18n.T("先选中一个存档")); return; }
            if (MessageBox.Show(LeiMeng.Core.I18n.F("确定删除这个存档？\\n\\n{0} · {1} · {2}\\n{3}\\n\\n删除前会先自动备份一份。", (AutoBoot.Label(e.Source)), (e.ProfileId), (e.SizeText), (e.Container)),
                    "删除存档", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
            var (bok, bmsg) = SaveManager.Backup(Host.Config, e);
            if (!bok) { Logger.Error(LeiMeng.Core.I18n.T("删除前备份失败：") + bmsg); return; }
            var (ok, msg) = SaveManager.Delete(e);
            if (ok) Logger.Ok(msg + LeiMeng.Core.I18n.T("（已自动备份：") + bmsg + "）"); else Logger.Error(msg);
            Host.SetStatus(msg);
            Reload();
        });
        // v1.24.0：复制到「目标层」—— 目标可以是 Darner / Foxhound / ReVIctory，也可以是启动器「通用库」
        _restore = Btn("复制到目标层", "download", UiButton.Kind.Ghost, 132, () =>
        {
            var e = Selected;
            if (e == null) { Host.SetStatus(LeiMeng.Core.I18n.T("先选中一个存档")); return; }
            // v1.29.4：点按钮直接弹层菜单，选哪层就复制到哪层（按钮右边的下拉删掉了）
            ShowCopyMenu(e);
        });
        // v1.12.0：导出成 zip / 从 zip 导回（导入前会先把当前存档自动备份一份）
        _export = Btn("导出存档", "download", UiButton.Kind.Soft, 108, () =>
        {
            var e = Selected;
            if (e == null) { Host.SetStatus(LeiMeng.Core.I18n.T("先选中一个存档")); return; }
            using var dlg = new SaveFileDialog
            {
                Title = "导出存档",
                Filter = "存档压缩包 (*.zip)|*.zip",
                FileName = $"{e.Source}-{e.ProfileId}-{DateTime.Now:yyyyMMdd-HHmmss}.zip",
                InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
            };
            if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
            var (ok, msg, _) = SaveManager.Export(e, dlg.FileName);
            if (ok) Logger.Ok(msg); else Logger.Error(msg);
            Host.SetStatus(msg);
        });
        _import = Btn("导入存档", "box", UiButton.Kind.Soft, 108, () =>
        {
            var e = Selected;
            if (e == null) { Host.SetStatus(LeiMeng.Core.I18n.T("先在「当前存档」里选一个要覆盖的存档")); return; }
            using var dlg = new OpenFileDialog
            {
                Title = "导入存档（会覆盖选中的存档，覆盖前自动备份）",
                Filter = "存档压缩包 (*.zip)|*.zip"
            };
            if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
            var (ok, msg) = SaveManager.Import(Host.Config, e, dlg.FileName);
            if (ok) Logger.Ok(msg); else Logger.Error(msg);
            Host.SetStatus(msg);
            Reload();
        });

        // v1.29.4：备份页的「一键还原」「一键删除」—— 只在备份页显示
        _restoreBk = Btn("一键还原", "check", UiButton.Kind.Primary, 108, () => RestoreBackup());
        _deleteBk = Btn("一键删除", "undo", UiButton.Kind.Danger, 108, () => DeleteBackup());
        _restoreBk.Visible = false;
        _deleteBk.Visible = false;

        // v1.29.2：显示层筛选 —— 只显示所选兼容层自己的存档，默认跟随启动方式
        _layerFilter = new UiCombo();
        _layerFilter.Items(AutoBoot.Choices.Select(c => c.name));
        _layerFilter.Value = AutoBoot.NameOf(Host.Config.BootChoice);
        _layerFilter.ValueChanged += (_, _) => Reload();
        Controls.Add(_layerFilter);

        _side = new Panel { BackColor = Theme.Panel };
        Controls.Add(_side);

        // v1.7.3：原来的「存档修改」四项已搬到「游戏修改器」页，这里只做存档本身的增删备份

    }


    private UiButton Btn(string text, string icon, UiButton.Kind kind, int minW, Action onClick)
    {
        var b = new UiButton { Text = text, IconKind = icon, Style = kind, Height = 38, MinWidth = minW };
        b.Click += (_, _) => { UiSound.Click(); onClick(); };
        Controls.Add(b);
        return b;
    }

    private SaveEntry? Selected => _saves.Selected;
    private SaveBackup? bSelected => _backups.Selected;

    private IEnumerable<UiButton> Actions => new[] { _refresh, _openDir, _backup, _export, _import, _restore, _delete };

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        LayoutContent();
    }

    private void LayoutContent()
    {
        if (Width < 400) return;
        int y = ContentTop;
        _tabSaves.SyncWidth(); _tabBackups.SyncWidth();
        _tabSaves.SetBounds(Pad, y, _tabSaves.Width, 38);
        _tabBackups.SetBounds(Pad + _tabSaves.Width + 8, y, _tabBackups.Width, 38);

        _side.Visible = false;
        int actionY = y + 48;
        // v1.29.4：两页各排自己的行 —— 存档页两行，备份页一行
        int x = Pad;
        if (_showBackups)
        {
            foreach (var b in new[] { _refresh, _openDir, _restoreBk, _deleteBk })
            {
                b.SyncWidth();
                b.SetBounds(x, actionY, b.Width, 38);
                x += b.Width + 8;
            }
        }
        else
        {
            // 第一行：查看 / 备份 / 归档
            foreach (var b in new[] { _refresh, _openDir })
            {
                b.SyncWidth();
                b.SetBounds(x, actionY, b.Width, 38);
                x += b.Width + 8;
            }
            x += 16;
            _backup.SyncWidth();
            _backup.SetBounds(x, actionY, _backup.Width, 38);
            x += _backup.Width + 16;
            foreach (var b in new[] { _export, _import })
            {
                b.SyncWidth();
                b.SetBounds(x, actionY, b.Width, 38);
                x += b.Width + 8;
            }

            // 第二行：复制到目标层（点按钮弹层菜单）+ 一键删除
            int x2 = Pad;
            _restore.SyncWidth();
            _restore.SetBounds(x2, actionY + 46, _restore.Width, 38);
            x2 += _restore.Width + 16;
            _delete.SyncWidth();
            _delete.SetBounds(x2, actionY + 46, _delete.Width, 38);
        }

        // v1.29.2：显示层筛选放在标题行右侧（标签由 OnPaint 画）
        _layerFilter.SetBounds(Width - Pad - 150, y + 6, 150, 26);

        int listTop = actionY + 96;
        int listW = Width - Pad * 2 - 348;
        _saves.SetBounds(Pad, listTop, listW, Math.Max(120, Height - listTop - 12));
        _backups.SetBounds(Pad, listTop, listW, Math.Max(120, Height - listTop - 12));

        // v1.7.4：详情卡不再拉满整列，高度按内容收敛（320），下方露出统一页面底色，避免深浅两块。
        _side.SetBounds(Pad + listW + 16, listTop, 332, Math.Min(320, Math.Max(160, Height - listTop - 12)));


    }

    private void Switch(bool backups)
    {
        _showBackups = backups;
        _saves.Visible = !backups;
        _backups.Visible = backups;
        ToggleBtn(_tabSaves, !backups);
        ToggleBtn(_tabBackups, backups);
        // v1.29.4：备份页只留 刷新 / 打开目录 / 一键还原 / 一键删除；存档页反过来
        foreach (var b in Actions) b.Visible = backups ? (b == _refresh || b == _openDir) : true;
        _restoreBk.Visible = backups;
        _deleteBk.Visible = backups;
        // v1.29.4：切页后必须重排 —— 否则新按钮保留上一页的坐标（一键还原会跑到标题上）
        LayoutContent();
        Invalidate();
    }

    public override void OnShown()
    {
        Switch(_showBackups);
        // v1.29.2：回到本页时把显示层对齐当前启动方式（用户可能刚在启动页改过）
        _layerFilter.Value = AutoBoot.NameOf(Host.Config.BootChoice);
        Reload();
        LayoutContent();
    }

    // v1.29.4：点「复制到目标层」弹层菜单 —— 选哪层就复制到哪层（按钮右边的下拉删掉了）
    private void ShowCopyMenu(SaveEntry e)
    {
        var menu = new ContextMenuStrip { BackColor = Theme.Panel, ForeColor = Theme.Text, ShowImageMargin = false };
        var cur = AutoBoot.NameOf(Host.Config.BootChoice);
        foreach (var name in AutoBoot.Choices.Select(c => c.name).Append("通用库"))
        {
            var text = name == "通用库"
                ? "通用库 · 所有层共用，下次进层自动同步"
                : name + (string.Equals(name, cur, StringComparison.OrdinalIgnoreCase) ? "（当前启动层）" : "");
            var it = new ToolStripMenuItem(text) { ForeColor = Theme.Text };
            if (string.Equals(name, cur, StringComparison.OrdinalIgnoreCase)) it.Font = new Font(it.Font, FontStyle.Bold);
            var target = name;
            it.Click += (_, _) =>
            {
                // v1.33.8：菜单里显示 LarpCity，SaveManager 的 roots 表里仍是 larp —— 传内部键
                var (ok, msg) = SaveManager.CopyToTarget(Host.Config, e, AutoBoot.Key(target));
                if (ok) Logger.Ok(msg); else Logger.Error(msg);
                Host.SetStatus(msg);
                Reload();
            };
            menu.Items.Add(it);
        }
        menu.Show(_restore, new Point(0, _restore.Height + 4));
    }

    // v1.29.4：备份的所属层 —— 老备份没有层字段时用目录名前缀兜底
    // v1.32.1：详情卡的标签单独翻译（值保持原样，整串拼接句命中不了词典）
    internal static string L(string s) => LeiMeng.Core.I18n.T(s);  // internal：同文件的列表类也要用

    private static string LayerOf(SaveBackup b)
    {
        if (!string.IsNullOrWhiteSpace(b.Source)) return b.Source;
        var name = System.IO.Path.GetFileName(b.Dir) ?? "";
        foreach (var layer in AutoBoot.Choices.Select(c => AutoBoot.Key(c.name)).Append("通用库"))
            if (name.StartsWith(layer + "-", StringComparison.OrdinalIgnoreCase)) return layer;
        return "未知";
    }

    // v1.29.4：一键还原 —— 把选中的备份写回它所属层的存档容器（写之前先自动备份当前存档）
    private void RestoreBackup()
    {
        var b = bSelected;
        if (b == null) { Host.SetStatus(LeiMeng.Core.I18n.T("先在列表里选中一份备份")); return; }
        var layer = LayerOf(b);
        var target = SaveManager.Scan(Host.Config).FirstOrDefault(x =>
            string.Equals(x.Source, layer, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(x.ProfileId, b.ProfileId, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(x.TitleId, b.TitleId, StringComparison.OrdinalIgnoreCase));
        if (target == null)
        {
            Host.SetStatus(LeiMeng.Core.I18n.F("{0} 下找不到对应存档容器 —— 先在 {1} 进一次游戏让它生成容器，再回来还原", (layer), (layer)));
            return;
        }
        if (MessageBox.Show(LeiMeng.Core.I18n.F("用这份备份还原 {0} 的存档？\\n\\n备份时间 {1} · {2} / {3} 个文件\\n{4}\\n\\n→ 覆盖 {5}\\n覆盖前会自动把当前存档再备份一份。", (layer), (b.TimeText), (b.SizeText), (b.Files), (b.Dir), (target.Container)),
                "一键还原", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
        var (ok, msg) = SaveManager.Restore(Host.Config, b, target);
        if (ok) Logger.Ok(msg); else Logger.Error(msg);
        Host.SetStatus(msg);
        Reload();
    }

    // v1.29.4：一键删除 —— 只删 saves-backup 里的这份副本，存档本体不受影响
    private void DeleteBackup()
    {
        var b = bSelected;
        if (b == null) { Host.SetStatus(LeiMeng.Core.I18n.T("先在列表里选中一份备份")); return; }
        if (MessageBox.Show(LeiMeng.Core.I18n.F("删除这份备份？\\n\\n{0} · {1} · {2}\\n{3}\\n\\n只删备份副本，存档本体不受影响。", (AutoBoot.Label(LayerOf(b))), (b.TimeText), (b.SizeText), (b.Dir)),
                "删除备份", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
        var (ok, msg) = SaveManager.DeleteBackup(Host.Config, b);
        if (ok) Logger.Ok(msg); else Logger.Error(msg);
        Host.SetStatus(msg);
        Reload();
    }

    private void Reload()
    {
        // v1.29.2：只显示「当前显示层」自己的存档；通用库那份由 SaveManager.SyncAll 在进层前同步进各层
        var all = SaveManager.Scan(Host.Config);
        // v1.33.8：下拉里是显示名（LarpCity），比较和过滤要用内部键（larp）
        var layer = AutoBoot.Key((_layerFilter?.Value ?? "").Trim());
        var mine = layer.Length == 0
            ? all
            : all.Where(x => string.Equals(x.Source, layer, StringComparison.OrdinalIgnoreCase)).ToList();
        _saves.SetItems(mine);
        // v1.29.4：备份也只显示「当前选择层」的（层字段优先，老备份用目录名前缀兜底）
        var backs = SaveManager.Backups(Host.Config);
        var mineBacks = layer.Length == 0
            ? backs
            : backs.Where(x => string.Equals(LayerOf(x), layer, StringComparison.OrdinalIgnoreCase)).ToList();
        _backups.SetItems(mineBacks);
        var e = Selected;
        Host.SetStatus(e != null
            ? LeiMeng.Core.I18n.F("存档：{0} · {1} · {2} · {3}", (AutoBoot.Label(e.Source)), (e.Platform), (e.TimeText), (e.SizeText))
            : layer.Length > 0
                ? LeiMeng.Core.I18n.F("{0} 下没有存档容器 · 备份目录 {1}", (layer), (SaveManager.BackupRoot(Host.Config)))
                : LeiMeng.Core.I18n.F("未找到存档容器 · 备份目录 {0}", (SaveManager.BackupRoot(Host.Config))));
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        Theme.Quality(g);

        // v1.29.2：显示层筛选的标签；v1.32.1 加宽到 152 —— 英文 "Displayed layer" 比中文长，98 会截成 "Displaye…"
        Theme.DrawText(g, _showBackups ? "备份所属层" : "当前显示层", Theme.Font(8.5f), Theme.Dim,
            new RectangleF(_layerFilter.Left - 158, _layerFilter.Top + 5, 152, 18));
        // v1.29.3：第二行里「复制到目标层」右边的下拉就是目标层，标签由按钮文字本身说明，不再另画

        int listW = Width - Pad * 2 - 348;
        var side = new RectangleF(Pad + listW + 16, _side.Top, 332, _side.Height);
        // v1.7.4：原来用竖直渐变（上深下浅），看起来像「下面换了一块颜色」；统一成和列表卡片一致的纯色。
        Theme.FillRound(g, side, 14, Theme.Panel);
        Theme.StrokeRound(g, side, 14, Theme.LineSoft);

        var b = bSelected;
        var e2 = Selected;
        Theme.DrawText(g, _showBackups ? "备份详情" : "存档详情", Theme.Font(10.5f, true), Theme.Text,
            new RectangleF(side.X + 18, side.Y + 14, 240, 24));

        var head = _showBackups
            ? (b == null ? "未选择备份" : (string.IsNullOrWhiteSpace(b.Source) ? System.IO.Path.GetFileName(b.Dir) : AutoBoot.Label(b.Source) + " · " + b.ProfileId))
            : (e2 == null ? "未选择存档" : $"{AutoBoot.Label(e2.Source)} · {e2.ProfileId}");
        Theme.DrawText(g, head, Theme.Font(9f, true), Theme.Accent2, new RectangleF(side.X + 18, side.Y + 38, 300, 20));

        var lines = _showBackups
            ? new[]
            {
                // v1.32.1：标签单独过 I18n.T，值保持原样（拼接句整串命中不了词典）
                b == null ? "—" : L("平台") + "    Xbox Series X|S",
                b == null ? "—" : L("时间") + "    " + b.TimeText,
                b == null ? "—" : L("大小") + "    " + b.SizeText + " / " + b.Files + L(" 个文件"),
                b == null ? "—" : L("版本") + "    " + (string.IsNullOrEmpty(b.GameVersion) ? "—" : b.GameVersion),
                b == null ? "—" : L("目录") + "    " + b.Dir,
            }
            : new[]
            {
                e2 == null ? "—" : L("平台") + "    " + e2.Platform + L("（GDK 容器）"),
                e2 == null ? "—" : L("标题") + "    " + e2.TitleId,
                e2 == null ? "—" : L("时间") + "    " + e2.TimeText,
                e2 == null ? "—" : L("大小") + "    " + e2.SizeText + " / " + e2.Files + L(" 个文件"),
                e2 == null ? "—" : L("版本") + "    " + (string.IsNullOrEmpty(e2.GameVersion) ? "—" : e2.GameVersion),
                e2 == null ? "—" : L("游玩时间") + " " + e2.PlayLine,
            };
        float ly = side.Y + 66;
        foreach (var l in lines)
        {
            Theme.DrawText(g, l, Theme.Font(8.5f), l.StartsWith("目录") ? Theme.Mute : Theme.Dim,
                new RectangleF(side.X + 18, ly, side.Width - 36, 20));
            ly += 20;
        }

        if (_showBackups)
        {
            Theme.DrawText(g, "备份是完整目录副本（含 backup.json）。要还原就把该目录内容复制回对应兼容层的存档容器目录，覆盖前建议先「一键备份」",
                Theme.Font(8f), Theme.Mute, new RectangleF(side.X + 18, side.Y + 176, side.Width - 36, 60));
        }
        else if (e2 != null && e2.HasProgress)
        {
            // v1.9.0：删掉「当前章节 / 通关情况」两行，说明只留游玩时间口径
            Theme.DrawText(g, "游玩时间来自启动器计时（累计到该存档保存时间）；进度细节在 SARC 加密归档内，客户端读不到",
                Theme.Font(8f), Theme.Mute, new RectangleF(side.X + 18, side.Y + 234, side.Width - 36, 56));
        }

    }
}

internal sealed class SaveList : Control
{
    public event EventHandler? SelectionChanged;
    public List<SaveEntry> Items { get; private set; } = new();
    public SaveEntry? Selected => _sel >= 0 && _sel < Items.Count ? Items[_sel] : null;
    private int _sel = -1;
    private const int RowH = 84;

    public SaveList()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw, true);
        DoubleBuffered = true;
        Cursor = Cursors.Hand;
    }

    public void SetItems(List<SaveEntry> items)
    {
        Items = items;
        _sel = items.Count > 0 ? 0 : -1;
        SelectionChanged?.Invoke(this, EventArgs.Empty);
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
            SelectionChanged?.Invoke(this, EventArgs.Empty);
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
            Theme.DrawText(g, "没有找到存档容器 · 先启动一次游戏让兼容层生成存档", Theme.Font(9f), Theme.Mute,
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

            Theme.DrawText(g, AutoBoot.Label(it.Source), Theme.Font(10f, true), Theme.Text, new RectangleF(r.X + 16, r.Y + 8, 160, 22));
            Theme.DrawText(g, it.Platform, Theme.Font(8f), Theme.Ok, new RectangleF(r.X + 160, r.Y + 10, 160, 20));
            Theme.DrawText(g, $"{it.TimeText} · {it.SizeText} · {it.Files}" + SavePage.L(" 个文件") + " · " + SavePage.L("累计") + " " + it.TotalText, Theme.Font(8.5f), Theme.Dim,
                new RectangleF(r.X + 16, r.Y + 32, Width - 60, 20));
            Theme.DrawText(g, it.Container, Theme.Font(7.5f), Theme.Mute, new RectangleF(r.X + 16, r.Y + 52, Width - 40, 18));
            y += RowH;
        }
    }
}

internal sealed class BackupList : Control
{
    public event EventHandler? SelectionChanged;
    public List<SaveBackup> Items { get; private set; } = new();
    public SaveBackup? Selected => _sel >= 0 && _sel < Items.Count ? Items[_sel] : null;
    private int _sel = -1;
    private const int RowH = 76;

    public BackupList()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw, true);
        DoubleBuffered = true;
        Cursor = Cursors.Hand;
    }

    public void SetItems(List<SaveBackup> items)
    {
        Items = items;
        _sel = items.Count > 0 ? 0 : -1;
        SelectionChanged?.Invoke(this, EventArgs.Empty);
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
            SelectionChanged?.Invoke(this, EventArgs.Empty);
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
            Theme.DrawText(g, "还没有备份 · 在「当前存档」里点「一键备份」", Theme.Font(9f), Theme.Mute,
                new RectangleF(16, 20, Width - 32, 24));
            return;
        }

        int y = 8;
        for (int i = 0; i < Items.Count && y < Height; i++)
        {
            var it = Items[i];
            var r = new RectangleF(6, y, Width - 12, RowH - 8);
            bool on = i == _sel;
            Theme.FillRound(g, r, 12, on ? Color.FromArgb(60, Theme.Accent2) : Color.FromArgb(30, 255, 255, 255));
            if (on) Theme.StrokeRound(g, r, 12, Color.FromArgb(150, Theme.Accent2));
            // v1.29.3：旧备份的 backup.json 可能没有 Source，用目录名兜底，避免行首只剩一个「·」
            var title = string.IsNullOrWhiteSpace(it.Source) ? System.IO.Path.GetFileName(it.Dir) : AutoBoot.Label(it.Source) + " · " + it.ProfileId;
            Theme.DrawText(g, title, Theme.Font(9.5f, true), Theme.Text, new RectangleF(r.X + 16, r.Y + 8, 300, 22));
            Theme.DrawText(g, $"{it.TimeText} · {it.SizeText} · {it.Files}" + SavePage.L(" 个文件"), Theme.Font(8.5f), Theme.Dim, new RectangleF(r.X + 16, r.Y + 30, Width - 40, 20));
            Theme.DrawText(g, it.Dir, Theme.Font(7.5f), Theme.Mute, new RectangleF(r.X + 16, r.Y + 48, Width - 40, 18));
            y += RowH;
        }
    }
}
