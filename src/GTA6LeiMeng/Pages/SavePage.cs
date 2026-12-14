using System.Drawing.Drawing2D;
using LeiMeng.Controls;
using LeiMeng.Core;

namespace LeiMeng.Pages;

public sealed class SavePage : PageBase
{
    private readonly UiButton _tabSaves, _tabBackups;
    private readonly UiButton _refresh, _openDir, _backup, _delete, _export, _import;
    // v1.34.2：删掉「当前显示层」下拉与「复制到目标层」——所有兼容层跑的是同一个游戏本体、同一份存档，
    // 存档按游戏内加载界面的「存档槽」列一遍就够了，不需要按层筛选、也不需要往别的层复制。
    private readonly UiButton _restoreBk, _deleteBk;
    private readonly SlotList _saves;
    private readonly BackupList _backups;
    private readonly Panel _side;
    private bool _showBackups;
    // v1.34.28：监听各层 data 根，游戏里删除/新增存档后自动刷新列表并保留选中
    private readonly Dictionary<string, FileSystemWatcher> _watchers = new(StringComparer.OrdinalIgnoreCase);
    private System.Windows.Forms.Timer? _watchTimer;
    private volatile bool _savesDirty;
    private long _lastSaveEvent;


    public SavePage(MainForm host) : base(host)
    {
        Title = "存档管理器";
        Subtitle = "同一个游戏本体的存档 · 按游戏内加载界面的存档槽列出（时间与游戏内一致，游戏内删除会自动刷新）· 查看 / 备份 / 导出 / 删除";

        _tabSaves = new UiButton { Text = "当前存档", Style = UiButton.Kind.Primary, IconKind = "box", Height = 38, MinWidth = 120 };
        _tabSaves.Click += (_, _) => Switch(false);
        _tabBackups = new UiButton { Text = "备份列表", Style = UiButton.Kind.Ghost, IconKind = "folder", Height = 38, MinWidth = 120 };
        _tabBackups.Click += (_, _) => Switch(true);
        Controls.Add(_tabSaves);
        Controls.Add(_tabBackups);

        _saves = new SlotList { BackColor = Theme.Panel };
        _saves.SelectionChanged += (_, _) => Invalidate();
        _backups = new BackupList { BackColor = Theme.Panel, Visible = false };
        _backups.SelectionChanged += (_, _) => Invalidate();
        Controls.Add(_saves);
        Controls.Add(_backups);

        _refresh = Btn("刷新", "refresh", UiButton.Kind.Soft, 92, () =>
        {
            Reload();
            Logger.Info($"存档扫描：{_saves.Items.Count} 个存档槽 / {_backups.Items.Count} 份备份");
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
            if (e == null) { Host.SetStatus(LeiMeng.Core.I18n.T("先选中一个存档槽")); return; }
            var (ok, msg) = SaveManager.Backup(Host.Config, SaveManager.EntryOf(Host.Config, e));
            if (ok) Logger.Ok(msg); else Logger.Error(msg);
            Host.SetStatus(msg);
            Reload();
        });
        _delete = Btn("一键删除", "undo", UiButton.Kind.Danger, 108, () =>
        {
            var e = Selected;
            if (e == null) { Host.SetStatus(LeiMeng.Core.I18n.T("先选中一个存档槽")); return; }
            if (MessageBox.Show(LeiMeng.Core.I18n.F("确定删除这个存档？\n\n{0} · {1} · {2}\n{3}\n\n删除前会先自动备份一份。", (e.SlotLabel), (e.TimeText), (e.SizeText), (e.Container)),
                    "删除存档", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
            var (ok, msg) = SaveManager.DeleteSlot(Host.Config, e);
            if (ok) Logger.Ok(msg); else Logger.Error(msg);
            Host.SetStatus(msg);
            Reload();
        });
        // v1.34.28：导出/导入前先选范围 —— 全部存档（整份容器）或单个存档槽
        _export = Btn("导出存档", "download", UiButton.Kind.Soft, 108, () =>
        {
            var e = Selected;
            if (e == null) { Host.SetStatus(LeiMeng.Core.I18n.T("先选中一个存档槽")); return; }
            var inContainer = _saves.Items
                .Where(s => string.Equals(s.Container, e.Container, StringComparison.OrdinalIgnoreCase))
                .OrderBy(s => s.Index).ToList();
            if (inContainer.Count == 0) inContainer.Add(e);
            var picks = new List<SaveScopePick>
            {
                new()
                {
                    All = true,
                    Label = LeiMeng.Core.I18n.F("全部存档（{0} 个槽，整份容器）", inContainer.Count)
                }
            };
            foreach (var s in inContainer)
                picks.Add(new SaveScopePick
                {
                    SlotKey = s.SlotKey,
                    Label = LeiMeng.Core.I18n.F("{0} · {1} · {2}", s.SlotKey, s.SlotLabel, s.TimeText)
                });
            using var scope = new SaveScopeDialog("导出存档",
                "选择要导出的范围：全部存档（整份容器，含全部存档槽）或单个存档槽", picks);
            if (scope.ShowDialog(FindForm()) != DialogResult.OK || scope.Pick == null) return;
            var pick = scope.Pick;
            using var dlg = new SaveFileDialog
            {
                Title = "导出存档",
                Filter = "存档压缩包 (*.zip)|*.zip",
                FileName = (pick.All ? $"{e.ProfileId}-all" : pick.SlotKey) + $"-{DateTime.Now:yyyyMMdd-HHmmss}.zip",
                InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
            };
            if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
            var (ok, msg, _) = SaveManager.ExportSlots(e.Container, pick.All ? null : pick.SlotKey, dlg.FileName);
            if (ok) Logger.Ok(msg); else Logger.Error(msg);
            Host.SetStatus(msg);
        });
        _import = Btn("导入存档", "box", UiButton.Kind.Soft, 108, () =>
        {
            var e = Selected;
            if (e == null) { Host.SetStatus(LeiMeng.Core.I18n.T("先在列表里选一个存档槽")); return; }
            using var dlg = new OpenFileDialog
            {
                Title = "导入存档",
                Filter = "存档压缩包 (*.zip)|*.zip"
            };
            if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
            var info = SaveManager.InspectSaveZip(dlg.FileName);
            if (!info.Ok) { Logger.Error(info.Error); Host.SetStatus(info.Error); return; }
            var picks = new List<SaveScopePick>
            {
                new()
                {
                    All = true,
                    Label = LeiMeng.Core.I18n.F("全部存档（{0} 个槽{1}）", info.Slots.Count,
                        info.FullContainer ? LeiMeng.Core.I18n.T("，整份容器") : "")
                }
            };
            foreach (var s in info.Slots)
                picks.Add(new SaveScopePick
                {
                    SlotKey = s.Key,
                    Label = LeiMeng.Core.I18n.F("{0} · {1} · {2}", s.Key, SaveManager.SlotLabelOfKey(s.Key), s.TimeText)
                });
            using var scope = new SaveScopeDialog("导入存档",
                "选择要导入的范围：全部存档或单个存档槽；覆盖前自动备份", picks);
            if (scope.ShowDialog(FindForm()) != DialogResult.OK || scope.Pick == null) return;
            var pick = scope.Pick;
            var target = SaveManager.EntryOf(Host.Config, e);
            var (ok, msg) = pick.All
                ? SaveManager.ImportAll(Host.Config, target, dlg.FileName)
                : SaveManager.ImportSlot(Host.Config, target, dlg.FileName, pick.SlotKey);
            if (ok) Logger.Ok(msg); else Logger.Error(msg);
            Host.SetStatus(msg);
            Reload();
        });

        // v1.29.4：备份页的「一键还原」「一键删除」—— 只在备份页显示
        _restoreBk = Btn("一键还原", "check", UiButton.Kind.Primary, 108, () => RestoreBackup());
        _deleteBk = Btn("一键删除", "undo", UiButton.Kind.Danger, 108, () => DeleteBackup());
        _restoreBk.Visible = false;
        _deleteBk.Visible = false;

        _side = new Panel { BackColor = Theme.Panel };
        Controls.Add(_side);
    }


    private UiButton Btn(string text, string icon, UiButton.Kind kind, int minW, Action onClick)
    {
        var b = new UiButton { Text = text, IconKind = icon, Style = kind, Height = 38, MinWidth = minW };
        b.Click += (_, _) => { UiSound.Click(); onClick(); };
        Controls.Add(b);
        return b;
    }

    private SaveSlot? Selected => _saves.Selected;
    private SaveBackup? bSelected => _backups.Selected;

    private IEnumerable<UiButton> Actions => new[] { _refresh, _openDir, _backup, _export, _import, _delete };

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        LayoutContent();
    }

    // v1.34.2：详情卡贴右边，列表宽度按剩余空间算（DPI 缩放下也不会算到窗口外）
    private int SideX => Math.Max(Pad + 240, Width - Pad - 332);

    private void LayoutContent()
    {
        if (Width < 400) return;
        int y = ContentTop;
        _tabSaves.SyncWidth(); _tabBackups.SyncWidth();
        _tabSaves.SetBounds(Pad, y, _tabSaves.Width, 38);
        _tabBackups.SetBounds(Pad + _tabSaves.Width + 8, y, _tabBackups.Width, 38);

        _side.Visible = false;
        int actionY = y + 48;
        int x = Pad;
        // v1.34.2：两页各排一行 —— 存档页没有「复制到目标层」了，6 个按钮一排放得下
        var row = _showBackups
            ? new[] { _refresh, _openDir, _restoreBk, _deleteBk }
            : new[] { _refresh, _openDir, _backup, _export, _import, _delete };
        foreach (var b in row)
        {
            b.SyncWidth();
            b.SetBounds(x, actionY, b.Width, 38);
            x += b.Width + 8;
        }

        int listTop = actionY + 46 + 16;
        int sideX = SideX;
        int listW = sideX - 16 - Pad;
        _saves.SetBounds(Pad, listTop, listW, Math.Max(120, Height - listTop - 12));
        _backups.SetBounds(Pad, listTop, listW, Math.Max(120, Height - listTop - 12));

        _side.SetBounds(sideX, listTop, 332, Math.Min(320, Math.Max(160, Height - listTop - 12)));
    }

    private void Switch(bool backups)
    {
        _showBackups = backups;
        _saves.Visible = !backups;
        _backups.Visible = backups;
        ToggleBtn(_tabSaves, !backups);
        ToggleBtn(_tabBackups, backups);
        foreach (var b in new[] { _backup, _export, _import, _delete }) b.Visible = !backups;
        _restoreBk.Visible = backups;
        _deleteBk.Visible = backups;
        LayoutContent();
        Invalidate();
    }

    public override void OnShown()
    {
        Switch(_showBackups);
        Reload();
        LayoutContent();
        StartSavesWatch();
    }

    private void StartSavesWatch()
    {
        if (_watchTimer == null)
        {
            _watchTimer = new System.Windows.Forms.Timer { Interval = 600 };
            _watchTimer.Tick += (_, _) =>
            {
                EnsureWatchers();
                if (_savesDirty && Environment.TickCount64 - _lastSaveEvent >= 800)
                {
                    _savesDirty = false;
                    Reload(true);
                }
            };
        }
        EnsureWatchers();
        _watchTimer.Start();
    }

    private void EnsureWatchers()
    {
        foreach (var r in SaveManager.RootsOf(Host.Config))
        {
            string full;
            try
            {
                if (!Directory.Exists(r.data)) continue;
                full = Path.GetFullPath(r.data);
            }
            catch { continue; }
            if (_watchers.ContainsKey(full)) continue;
            try
            {
                var w = new FileSystemWatcher(full)
                {
                    IncludeSubdirectories = true,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName |
                                   NotifyFilters.LastWrite | NotifyFilters.Size
                };
                w.Changed += OnSaveFsEvent;
                w.Created += OnSaveFsEvent;
                w.Deleted += OnSaveFsEvent;
                w.Renamed += OnSaveFsRenamed;
                w.Error += OnSaveFsError;
                w.EnableRaisingEvents = true;
                _watchers[full] = w;
            }
            catch (Exception ex) { Logger.Warn("监听存档目录失败：" + ex.Message); }
        }
    }

    private void OnSaveFsEvent(object sender, FileSystemEventArgs e)
    {
        _lastSaveEvent = Environment.TickCount64;
        _savesDirty = true;
    }

    private void OnSaveFsRenamed(object sender, RenamedEventArgs e) => OnSaveFsEvent(sender, e);

    private void OnSaveFsError(object sender, ErrorEventArgs e)
    {
        _lastSaveEvent = Environment.TickCount64;
        _savesDirty = true;
    }

    private void StopSavesWatch()
    {
        try { _watchTimer?.Stop(); } catch { }
        foreach (var w in _watchers.Values)
        {
            try { w.EnableRaisingEvents = false; w.Dispose(); } catch { }
        }
        _watchers.Clear();
        _savesDirty = false;
    }

    public override void OnHidden()
    {
        StopSavesWatch();
        base.OnHidden();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            StopSavesWatch();
            _watchTimer?.Dispose();
            _watchTimer = null;
        }
        base.Dispose(disposing);
    }

    // v1.29.4：备份的所属层 —— 老备份没有层字段时用目录名前缀兜底
    // v1.32.1：详情卡的标签单独翻译（值保持原样，整串拼接句命中不了词典）
    internal static string L(string s) => LeiMeng.Core.I18n.T(s);

    private static string LayerOf(SaveBackup b)
    {
        if (!string.IsNullOrWhiteSpace(b.Source)) return b.Source;
        var name = System.IO.Path.GetFileName(b.Dir) ?? "";
        foreach (var layer in AutoBoot.Choices.Select(c => AutoBoot.Key(c.name)).Append("通用库"))
            if (name.StartsWith(layer + "-", StringComparison.OrdinalIgnoreCase)) return layer;
        return "未知";
    }

    private void RestoreBackup()
    {
        var b = bSelected;
        if (b == null) { Host.SetStatus(LeiMeng.Core.I18n.T("先在列表里选中一份备份")); return; }
        // v1.34.3：不再问「还原到哪一层」—— 所有层共用同一份存档，覆盖就一起覆盖
        var targets = SaveManager.TargetsOf(Host.Config, b);
        var where = targets.Count == 0
            ? LeiMeng.Core.I18n.T("（还没有存档容器，先启动一次游戏）")
            : string.Join(" / ", targets.Select(t => AutoBoot.Label(t.Source)));
        if (MessageBox.Show(LeiMeng.Core.I18n.F("用这份备份还原存档？\n\n备份时间 {0} · {1} · {2}\n{3}\n\n→ 覆盖 {4}\n\n所有层共用同一份存档，这里会一起覆盖；覆盖前会自动把当前存档再备份一份。", (b.TimeText), (b.SizeText), (b.SlotText), (b.Dir), (where)),
                "一键还原", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
        var (ok, msg) = SaveManager.RestoreAll(Host.Config, b);
        if (ok) Logger.Ok(msg); else Logger.Error(msg);
        Host.SetStatus(msg);
        Reload();
    }

    private void DeleteBackup()
    {
        var b = bSelected;
        if (b == null) { Host.SetStatus(LeiMeng.Core.I18n.T("先在列表里选中一份备份")); return; }
        if (MessageBox.Show(LeiMeng.Core.I18n.F("删除这份备份？\n\n{0} · {1} · {2}\n{3}\n\n只删备份副本，存档本体不受影响。", (b.TitleText), (b.SizeText), (b.SlotText), (b.Dir)),
                "删除备份", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
        var (ok, msg) = SaveManager.DeleteBackup(Host.Config, b);
        if (ok) Logger.Ok(msg); else Logger.Error(msg);
        Host.SetStatus(msg);
        Reload();
    }

    private void Reload(bool slotsOnly = false)
    {
        // v1.34.2：不再按层筛选 —— 所有层共用同一份存档，列表就是游戏内加载界面的那些存档槽
        var slots = SaveManager.ScanSlots(Host.Config);
        _saves.SetItems(slots);
        if (!slotsOnly) _backups.SetItems(SaveManager.Backups(Host.Config));
        var e = Selected;
        Host.SetStatus(e != null
            ? LeiMeng.Core.I18n.F("存档：{0} · {1} · {2}", (e.SlotLabel), (e.TimeText), (e.SizeText))
            : LeiMeng.Core.I18n.F("未找到存档容器 · 备份目录 {0}", (SaveManager.BackupRoot(Host.Config))));
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        Theme.Quality(g);

        var side = new RectangleF(SideX, _side.Top, 332, _side.Height);
        Theme.FillRound(g, side, 14, Theme.Panel);
        Theme.StrokeRound(g, side, 14, Theme.LineSoft);

        var b = bSelected;
        var s = Selected;
        Theme.DrawText(g, _showBackups ? "备份详情" : "存档详情", Theme.Font(10.5f, true), Theme.Text,
            new RectangleF(side.X + 18, side.Y + 14, 240, 24));

        var head = _showBackups
            ? (b == null ? "未选择备份" : b.TitleText)
            : (s == null ? "未选择存档" : s.SlotLabel + " · " + s.TimeText);
        Theme.DrawText(g, head, Theme.Font(9f, true), Theme.Accent2, new RectangleF(side.X + 18, side.Y + 38, 300, 20));

        var lines = _showBackups
            ? new[]
            {
                b == null ? "—" : L("平台") + "    Xbox Series X|S",
                b == null ? "—" : L("时间") + "    " + b.TimeText,
                b == null ? "—" : L("大小") + "    " + b.SizeText + " / " + b.Files + L(" 个文件"),
                b == null ? "—" : L("槽") + "    " + (string.IsNullOrEmpty(b.SlotKeys) ? b.SlotText : b.SlotKeys),
                b == null ? "—" : L("来源层") + "    " + AutoBoot.Label(LayerOf(b)),
                b == null ? "—" : L("目录") + "    " + b.Dir,
            }
            : new[]
            {
                s == null ? "—" : L("平台") + "    " + s.Platform,
                s == null ? "—" : L("时间") + "    " + s.TimeText,
                s == null ? "—" : L("大小") + "    " + s.SizeText + " / " + s.Files + L(" 个文件"),
                s == null ? "—" : L("槽") + "    " + s.SlotKey + "（" + s.Version + "）",
                s == null ? "—" : L("目录") + "    " + s.Container,
            };
        float ly = side.Y + 66;
        foreach (var l in lines)
        {
            Theme.DrawText(g, l, Theme.Font(8.5f), l.StartsWith(L("目录")) ? Theme.Mute : Theme.Dim,
                new RectangleF(side.X + 18, ly, side.Width - 36, 20));
            ly += 20;
        }

        if (_showBackups)
        {
            // 备份列表比存档多一行（来源层），说明段要再下移一行，否则压住目录行
            Theme.DrawText(g, "备份是一整份存档容器的副本（含里面的全部存档槽）。所有层跑的是同一个游戏本体、共用同一份存档，所以「一键还原」会一起覆盖每一层里的那份（含通用库），覆盖前自动再把当前存档备份一次",
                Theme.Font(8f), Theme.Mute, new RectangleF(side.X + 18, side.Y + 196, side.Width - 36, 120), StringAlignment.Near, StringAlignment.Near, true);
        }
        else
        {
            Theme.DrawText(g, "存档名、进度百分比与缩略图都在游戏自己的 ASAV 加密归档里，外部工具读不出；这里的时间取自存档槽文件，与游戏内加载界面一致。缩略图是启动器在你玩的时候抓的游戏画面",
                Theme.Font(8f), Theme.Mute, new RectangleF(side.X + 18, side.Y + 176, side.Width - 36, 120), StringAlignment.Near, StringAlignment.Near, true);
        }
    }
}

/// <summary>v1.34.2：存档槽列表 —— 一行 = 游戏内加载界面的一条存档（自动保存 / 手动槽）。</summary>
internal sealed class SlotList : Control
{
    public event EventHandler? SelectionChanged;
    public List<SaveSlot> Items { get; private set; } = new();
    public SaveSlot? Selected => _sel >= 0 && _sel < Items.Count ? Items[_sel] : null;
    private int _sel = -1;
    private const int RowH = 100;
    private readonly Dictionary<string, Image?> _thumbs = new();

    public SlotList()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw, true);
        DoubleBuffered = true;
        Cursor = Cursors.Hand;
    }

    private static string KeyOf(SaveSlot s) => (s.Container ?? "") + "|" + (s.SlotKey ?? "");

    public void SetItems(List<SaveSlot> items)
    {
        // v1.34.28：自动刷新时按「容器 + 槽编号」保留选中；选中的槽被删了就落在原位置附近
        var oldKey = Selected != null ? KeyOf(Selected) : null;
        int oldIdx = _sel;
        Items = items;
        _sel = -1;
        if (oldKey != null) _sel = items.FindIndex(s => KeyOf(s) == oldKey);
        if (_sel < 0 && items.Count > 0) _sel = Math.Clamp(oldIdx, 0, items.Count - 1);
        _thumbs.Clear();
        SelectionChanged?.Invoke(this, EventArgs.Empty);
        Invalidate();
    }

    private Image? ThumbOf(SaveSlot s)
    {
        var path = SaveManager.ThumbOf(s);
        if (_thumbs.TryGetValue(path, out var cached)) return cached;
        Image? img = null;
        try { if (System.IO.File.Exists(path)) img = Image.FromFile(path); } catch { }
        _thumbs[path] = img;
        return img;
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
            Theme.DrawText(g, "没有找到存档槽 · 先启动一次游戏让兼容层生成存档容器", Theme.Font(9f), Theme.Mute,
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

            var thumb = new RectangleF(r.X + 12, r.Y + 12, 112, 63);
            var img = ThumbOf(it);
            if (img != null)
            {
                g.DrawImage(img, thumb);
            }
            else
            {
                Theme.FillRound(g, thumb, 8, Color.FromArgb(46, 255, 255, 255));
                Theme.DrawText(g, SavePage.L("无缩略图"), Theme.Font(7.5f), Theme.Mute,
                    new RectangleF(thumb.X, thumb.Y, thumb.Width, thumb.Height), StringAlignment.Center);
            }

            float tx = thumb.Right + 14;
            Theme.DrawText(g, it.SlotLabel, Theme.Font(10f, true), Theme.Text, new RectangleF(tx, r.Y + 10, 200, 22));
            Theme.DrawText(g, it.TimeText, Theme.Font(9f, true), Theme.Accent2, new RectangleF(tx + 150, r.Y + 12, 160, 20));
            Theme.DrawText(g, it.SizeText + " · " + it.Files + SavePage.L(" 个文件") + " · " + it.Version, Theme.Font(8.5f), Theme.Dim,
                new RectangleF(tx, r.Y + 34, Width - tx - 20, 20));
            Theme.DrawText(g, it.LayerText, Theme.Font(7.5f), Theme.Mute, new RectangleF(tx, r.Y + 56, Width - tx - 20, 18));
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
            // v1.34.3：一条备份 = 游戏里那一整份存档（含全部槽），不再按层分条
            Theme.DrawText(g, it.TitleText, Theme.Font(9.5f, true), Theme.Text, new RectangleF(r.X + 16, r.Y + 6, 300, 22));
            Theme.DrawText(g, it.SizeText + " · " + it.SlotText + " · " + it.Files + SavePage.L(" 个文件"), Theme.Font(8.5f), Theme.Dim, new RectangleF(r.X + 16, r.Y + 28, Width - 40, 20));
            Theme.DrawText(g, AutoBoot.Label(it.Source) + " · " + it.Dir, Theme.Font(7.5f), Theme.Mute, new RectangleF(r.X + 16, r.Y + 46, Width - 40, 22));
            y += RowH;
        }
    }
}
