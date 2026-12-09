using LeiMeng.Controls;
using LeiMeng.Core;

namespace LeiMeng.Pages;

public sealed class ModPage : PageBase
{
    private static readonly ModCategory[] Cats =
    {
        ModCategory.CharactersMale, ModCategory.CharactersFemale, ModCategory.CharactersBoth, ModCategory.Vehicles
    };

    private const int TabCount = 6;   // v1.33.3：原 4 个模组分类 + 修改器 + 联机工具
    private readonly UiButton[] _tabs = new UiButton[TabCount];
    private readonly List<ToolCard> _tools = new();
    private int _toolIdx = -1;        // -1 = 模组列表页；0/1 = 工具页
    private readonly ModList _list = new();
    private readonly UiButton _importZip, _importFolder, _build, _texture, _revertAll, _openDir, _refresh;
    private readonly List<ModEntry> _current = new();
    private ModCategory _cat = ModCategory.CharactersMale;
    private string _hint = "";
    private string _verdict = "";   // v1.7.7：应用模组后的生效判定
    private int _listTop = 92;       // v1.8.5：按钮行数变化后，提示卡与列表一起下移

    public ModPage(MainForm host) : base(host)
    {
        Title = "模组管理器";
        Subtitle = "文件级覆盖 + 自动备份 · 男主角 / 女主角 / 双主角 / 车辆载具一键替换与还原";

        for (int i = 0; i < TabCount; i++)
        {
            int idx = i;
            var b = new UiButton
            {
                Text = TabTitle(i),
                Style = i == 0 ? UiButton.Kind.Primary : UiButton.Kind.Ghost,
                Height = 38
            };
            b.Click += (_, _) => SelectCategory(idx);
            _tabs[i] = b;
            Controls.Add(b);
        }

        _importZip = new UiButton { Text = "导入模组", Style = UiButton.Kind.Primary, IconKind = "download", Height = 38 };
        _importZip.Click += (_, _) => ImportZip();
        _importFolder = new UiButton { Text = "导入文件夹", Style = UiButton.Kind.Soft, IconKind = "folder", Height = 38 };
        _importFolder.Click += (_, _) => ImportFolder();
        _refresh = new UiButton { Text = "刷新", Style = UiButton.Kind.Ghost, IconKind = "refresh", Height = 38 };
        _refresh.Click += (_, _) => Reload();
        _revertAll = new UiButton { Text = "全部还原", Style = UiButton.Kind.Danger, IconKind = "undo", Height = 38 };
        _revertAll.Click += (_, _) => RevertAll();
        _build = new UiButton { Text = "RPF 打包工具", Style = UiButton.Kind.Soft, IconKind = "wrench", Height = 38 };
        _build.Click += (_, _) => OpenBuilder();
        _openDir = new UiButton { Text = "目录", Style = UiButton.Kind.Ghost, IconKind = "box", Height = 38 };
        _openDir.Click += (_, _) => LauncherActions.OpenFolder(AppPaths.ModsDir);
        // v1.8.0：MMD 贴图直接换进 *.ttpf 纹理库（RDS5 直写，不依赖 forge9）
        _texture = new UiButton { Text = "贴图替换工具", Style = UiButton.Kind.Soft, IconKind = "image", Height = 38 };
        _texture.Click += (_, _) => OpenTextureSwap();

        foreach (var b in new[] { _importZip, _importFolder, _build, _texture, _refresh, _revertAll, _openDir }) Controls.Add(b);

        _list.Location = new Point(Pad, ContentTop + 92);
        _list.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
        Controls.Add(_list);

        // v1.33.3：修改器 / 联机工具两页 —— 每页一张工具卡，卡里每个兼容层一个开关
        foreach (var tool in ToolCatalog.Tools)
        {
            var card = new ToolCard(host, tool) { Visible = false, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            Controls.Add(card);
            _tools.Add(card);
        }
    }

    private static readonly string[] ToolTabs = { "修改器", "联机工具" };

    private static string TabTitle(int i) =>
        i < Cats.Length ? Cats[i].Title() : ToolTabs[Math.Min(i - Cats.Length, ToolTabs.Length - 1)];

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        LayoutContent();
    }

    private void LayoutContent()
    {
        if (Width < 500) return;
        int x = Pad;
        for (int i = 0; i < TabCount; i++)
        {
            _tabs[i].MinWidth = 88;
            _tabs[i].SyncWidth();
            _tabs[i].SetBounds(x, ContentTop, _tabs[i].Width, 38);
            x += _tabs[i].Width + 8;
        }

        int by = ContentTop + 46;
        const int Gap = 8;
        var flow = new[] { _importZip, _importFolder, _build, _texture, _openDir };
        var flowTight = new[] { _importZip, _importFolder, _build, _texture };
        foreach (var b in flow) { b.Height = 38; b.MinWidth = 72; b.PadH = 20; b.SyncWidth(); }
        _revertAll.MinWidth = 72; _revertAll.PadH = 20; _revertAll.SyncWidth();
        _refresh.MinWidth = 72; _refresh.PadH = 20; _refresh.SyncWidth();

        int Sum(UiButton[] arr)
        {
            int s = Gap * (arr.Length - 1);
            foreach (var b in arr) s += b.Width;
            return s;
        }

        int Avail() => Width - Pad * 2;
        int RowNeed() => Sum(flow) + Gap + _refresh.Width + Gap + _revertAll.Width;

        // v1.8.5：窗口一窄，右对齐的「刷新 / 全部还原」会压在上排按钮上面（v1.12.0 删掉「装为插件」后按钮更少）
        // → 先压缩内边距；还不够就把「目录 / 刷新 / 全部还原」整行挪到第二行
        if (RowNeed() > Avail())
        {
            foreach (var b in flow) { b.PadH = 12; b.MinWidth = 64; b.SyncWidth(); }
            _revertAll.PadH = 12; _refresh.PadH = 12;
            _revertAll.SyncWidth(); _refresh.SyncWidth();
        }

        int listTop;
        if (RowNeed() <= Avail())
        {
            int bx0 = Pad;
            foreach (var b in flow) { b.SetBounds(bx0, by, b.Width, 38); bx0 += b.Width + Gap; }
            _revertAll.SetBounds(Width - Pad - _revertAll.Width, by, _revertAll.Width, 38);
            _refresh.SetBounds(_revertAll.Left - Gap - _refresh.Width, by, _refresh.Width, 38);
            listTop = by + 46;
        }
        else
        {
            int bx0 = Pad;
            foreach (var b in flowTight) { b.SetBounds(bx0, by, b.Width, 38); bx0 += b.Width + Gap; }
            int by2 = by + 46;
            _openDir.SetBounds(Pad, by2, _openDir.Width, 38);
            _revertAll.SetBounds(Width - Pad - _revertAll.Width, by2, _revertAll.Width, 38);
            _refresh.SetBounds(_revertAll.Left - Gap - _refresh.Width, by2, _refresh.Width, 38);
            listTop = by2 + 46;
        }
        _listTop = listTop;

        // v1.7.7：底部留 140px 给生效判定横幅与路径说明（列表是不透明子控件，会盖住父级 OnPaint）
        _list.SetBounds(Pad, listTop, Width - Pad * 2, Math.Max(120, Height - listTop - 140));
        if (_toolIdx >= 0 && _toolIdx < _tools.Count)
        {
            var card = _tools[_toolIdx];
            int ch = Math.Min(card.CardHeight, Math.Max(240, Height - ContentTop - 70));
            card.SetBounds(Pad, ContentTop + 46, Width - Pad * 2, ch);
        }
        ArrangeCards();
    }

    private void SelectCategory(int index)
    {
        for (int i = 0; i < TabCount; i++) ToggleBtn(_tabs[i], i == index);
        if (index >= Cats.Length)
        {
            _toolIdx = index - Cats.Length;
            ApplyToolMode();
            return;
        }
        _toolIdx = -1;
        _cat = Cats[index];
        ApplyToolMode();
        Reload();
    }

    /// <summary>v1.33.3：切到工具页时藏起模组列表与那一排导入按钮，只留工具卡。</summary>
    private void ApplyToolMode()
    {
        bool tool = _toolIdx >= 0;
        foreach (var b in new[] { _importZip, _importFolder, _build, _texture, _refresh, _revertAll, _openDir })
            b.Visible = !tool;
        _list.Visible = !tool && _current.Count > 0;
        for (int i = 0; i < _tools.Count; i++)
        {
            _tools[i].Visible = tool && _toolIdx == i;
            if (_tools[i].Visible)
            {
                _tools[i].Rebuild();
                _tools[i].BringToFront();
            }
        }
        if (tool) Host.SetStatus(TabTitle(Cats.Length + _toolIdx) + LeiMeng.Core.I18n.T(" · 每层一个开关，更新走上游发布页"));
        LayoutContent();
        Invalidate();
    }

    public override void OnShown()
    {
        LayoutContent();
        Reload();
    }

    public void Reload()
    {
        _list.SuspendLayout();
        foreach (Control c in _list.Controls.Cast<Control>().ToList())
        {
            _list.Controls.Remove(c);
            c.Dispose();
        }
        _current.Clear();

        IReadOnlyList<ModEntry> all;
        try { all = Host.Mods.Scan(); }
        catch (Exception ex)
        {
            _hint = "扫描模组目录失败：" + ex.Message;
            _list.ResumeLayout();
            Invalidate();
            return;
        }

        foreach (var e in all.Where(e => e.Category == _cat)) _current.Add(e);
        foreach (var e in _current)
        {
            var card = new ModCard(e);
            card.ApplyClicked += (_, _) => Apply(e);
            card.RevertClicked += (_, _) => RevertOne(e);
            card.DeleteClicked += (_, _) => Delete(e);
            _list.Controls.Add(card);
        }

        // v1.7.8：MMD 模型包优先给出可执行的下一步（优先于空目录提示）
        var mmd = _current.FirstOrDefault(m => m.HasMmd);
        if (mmd != null)
            _hint = LeiMeng.Core.I18n.F("「{0}」是 MMD 模型包：.pmx 游戏读不到，贴图请用「RPF 打包工具」换进 textures.rpf 里的 .ttpf 条目。", (mmd.Name));
        else
            _hint = _current.Count == 0
                ? LeiMeng.Core.I18n.F("「{0}」还没有模组。点右上「导入模组 (.zip)」或把文件夹拖进 MODS\\{1} 后按刷新。", (_cat.Title()), (_cat.Key()))
                : "";
        _list.Visible = _toolIdx < 0 && _current.Count > 0;
        ArrangeCards();
        _list.ResumeLayout();
        Invalidate();

        var enabled = all.Count(m => m.Enabled);
        Host.SetStatus(LeiMeng.Core.I18n.F("模组：{0} 个已安装 · {1} 个生效 · 目录 {2}", (all.Count), (enabled), (AppPaths.ModsDir)));
    }

    private void ArrangeCards()
    {
        if (_list.Width < 50) return;
        int w = Math.Max(320, _list.ClientSize.Width - 22);
        int y = 4;
        foreach (ModCard card in _list.Controls.OfType<ModCard>())
        {
            card.SetBounds(2, y, w, card.Height);
            y += card.Height + 10;
        }
        _list.AutoScrollMinSize = new Size(0, y + 4);
    }

    private string GameDir()
    {
        var dir = Host.Config.ResolvedGameDir();
        if (!string.IsNullOrWhiteSpace(dir) && Directory.Exists(dir)) return dir;
        return "";
    }

    private void Apply(ModEntry e)
    {
        var game = GameDir();
        if (game.Length == 0)
        {
            Logger.Error(LeiMeng.Core.I18n.T("未定位到游戏目录，无法应用模组"));
            Host.SetStatus(LeiMeng.Core.I18n.T("未定位到游戏目录 · 回首页点「重新识别」"));
            return;
        }
        var r = Host.Mods.Apply(e, game, msg => Logger.Info(msg));
        if (r.Ok)
        {
            Logger.Ok(r.Message);
            _verdict = r.Verdict;
            if (_verdict.Length > 0) Logger.Warn(_verdict);
            Host.SetStatus(_verdict.Length > 0 ? _verdict : r.Message);
        }
        else { Logger.Error(r.Message); Host.SetStatus(r.Message); _verdict = ""; }
        Reload();
    }

    private void RevertOne(ModEntry e)
    {
        var game = GameDir();
        if (game.Length == 0) { Host.SetStatus(LeiMeng.Core.I18n.T("未定位到游戏目录")); return; }
        var r = Host.Mods.Revert(e.Category, game, msg => Logger.Info(msg));
        if (r.Ok) { Logger.Ok(r.Message); Host.SetStatus(r.Message); }
        else { Logger.Error(r.Message); Host.SetStatus(r.Message); }
        Reload();
    }

    private void RevertAll()
    {
        var game = GameDir();
        if (game.Length == 0) { Host.SetStatus(LeiMeng.Core.I18n.T("未定位到游戏目录")); return; }
        if (MessageBox.Show(this, LeiMeng.Core.I18n.T("还原所有已应用模组覆盖的文件？\n（游戏文件将回到替换前状态）"), LeiMeng.Core.I18n.T("全部还原"),
                MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
        int n = Host.Mods.RevertAll(game, msg => Logger.Info(msg));
        Logger.Ok($"已还原 {n} 个分类");
        Host.SetStatus(LeiMeng.Core.I18n.F("已还原 {0} 个分类", (n)));
        Reload();
    }

    private void Delete(ModEntry e)
    {
        if (e.Enabled)
        {
            MessageBox.Show(this, LeiMeng.Core.I18n.T("该模组正在生效，请先「还原」再移除。"), LeiMeng.Core.I18n.T("无法移除"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (MessageBox.Show(this, LeiMeng.Core.I18n.F("从模组库移除「{0}」？\\n（只删除模组库里的文件，不动游戏）", (e.Name)), LeiMeng.Core.I18n.T("移除模组"),
                MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
        try
        {
            if (Directory.Exists(e.Dir)) Directory.Delete(e.Dir, true);
            Logger.Ok(LeiMeng.Core.I18n.T("已移除模组：") + e.Name);
        }
        catch (Exception ex) { Logger.Error(LeiMeng.Core.I18n.T("移除失败：") + ex.Message); }
        Reload();
    }

    private void ImportZip()
    {
        using var dlg = new OpenFileDialog
        {
            Title = "选择模组压缩包（内含 files/ 或任意文件，会自动规范化）",
            Filter = "模组压缩包|*.zip;*.7z;*.rar|所有文件|*.*"
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        if (!dlg.FileName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show(this, LeiMeng.Core.I18n.T("当前版本只解压 .zip。请先解压成文件夹再用「导入文件夹」。"), LeiMeng.Core.I18n.T("格式提示"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var (ok, msg, _) = Host.Mods.Import(dlg.FileName, _cat);
        if (ok) { Logger.Ok(msg); Host.SetStatus(msg); } else { Logger.Error(msg); Host.SetStatus(msg); }
        Reload();
    }

    private void OpenBuilder()
    {
        // v1.7.8：「模组制作工具」换成 RPF 打包工具（forge9 引擎，TOC 重加密，可直接写回游戏）
        try { using var dlg = new RpfToolDialog(); dlg.ShowDialog(FindForm()); }
        catch (Exception ex) { Logger.Error(LeiMeng.Core.I18n.T("打开 RPF 打包工具失败：") + ex.Message); }
        Reload();
    }

    private void OpenTextureSwap()
    {
        // v1.8.0：MMD 贴图 → *.ttpf 纹理库（BC1/BC4 可自编码，写回自动备份 .orig）
        try { using var dlg = new TextureSwapDialog(); dlg.ShowDialog(FindForm()); }
        catch (Exception ex) { Logger.Error(LeiMeng.Core.I18n.T("打开贴图替换工具失败：") + ex.Message); }
        Reload();
    }

    private void ImportFolder()
    {
        using var dlg = new FolderBrowserDialog { Description = "选择模组文件夹（里面的文件按相对路径覆盖到游戏目录）", UseDescriptionForTitle = true };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        var (ok, msg, _) = Host.Mods.Import(dlg.SelectedPath, _cat);
        if (ok) { Logger.Ok(msg); Host.SetStatus(msg); } else { Logger.Error(msg); Host.SetStatus(msg); }
        Reload();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;

        if (_toolIdx >= 0) return;   // v1.33.3：工具页只画工具卡

        if (_hint.Length > 0)
        {
            var r = new RectangleF(Pad, _listTop, Width - Pad * 2, 96);
            Theme.FillRound(g, r, 14, Theme.Panel);
            Theme.StrokeRound(g, r, 14, Theme.LineSoft);
            Theme.Glyph(g, new RectangleF(r.X + 24, r.Y + 33, 30, 30), "box", Theme.Mute);
            Theme.DrawText(g, _hint, Theme.Font(9f), Theme.Dim, new RectangleF(r.X + 68, r.Y + 33, r.Width - 96, 40));
        }

        // v1.7.7：应用后的生效判定横幅（红=不会生效，黄=可能，绿=会生效）
        if (_verdict.Length > 0)
        {
            var vr = new RectangleF(Pad, Height - 132, Width - Pad * 2, 42);
            var tone = _verdict.Contains("不会有变化") ? Theme.Err : _verdict.Contains("会生效") ? Theme.Ok : Theme.Warn;
            Theme.FillRound(g, vr, 12, Color.FromArgb(44, tone));
            Theme.StrokeRound(g, vr, 12, Color.FromArgb(170, tone));
            Theme.DrawText(g, _verdict, Theme.Font(8.4f), Theme.Text, new RectangleF(vr.X + 16, vr.Y + 12, vr.Width - 32, 20));
        }

        var tip = "覆盖路径示例：MODS\\vehicles\\我的车\\files\\<相对游戏目录的路径>。应用时自动备份原文件到 MODS\\_backup，还原时按备份写回；被覆盖但原本不存在的文件会被删除。";
        Theme.DrawText(g, tip, Theme.Font(8.5f), Theme.Mute, new RectangleF(Pad, Height - 82, Width - Pad * 2, 40));
    }

    internal sealed class ModList : Panel
    {
        public ModList()
        {
            DoubleBuffered = true;
            AutoScroll = true;
            BackColor = Theme.Bg;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        }
    }
}

internal sealed class ModCard : Control
{
    public readonly ModEntry Entry;
    public event EventHandler? ApplyClicked, RevertClicked, DeleteClicked;
    private readonly UiButton _act, _del;

    public ModCard(ModEntry e)
    {
        Entry = e;
        Height = 96;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.SupportsTransparentBackColor |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

        _act = new UiButton
        {
            Text = e.Enabled ? "还原" : "应用",
            Style = e.Enabled ? UiButton.Kind.Soft : UiButton.Kind.Primary,
            IconKind = e.Enabled ? "undo" : "check",
            Height = 36,
            Width = 104
        };
        _act.Click += (_, _) => { if (e.Enabled) RevertClicked?.Invoke(this, EventArgs.Empty); else ApplyClicked?.Invoke(this, EventArgs.Empty); };
        _del = new UiButton { Text = "移除", Style = UiButton.Kind.Danger, IconKind = "box", Height = 36, Width = 78 };
        _del.Click += (_, _) => DeleteClicked?.Invoke(this, EventArgs.Empty);
        Controls.Add(_act);
        Controls.Add(_del);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (Controls.Count < 2) return;
        _act.SetBounds(Width - 20 - 78 - 8 - 104, Height - 36 - 30, 104, 36);
        _del.SetBounds(Width - 20 - 78, Height - 36 - 30, 78, 36);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Quality(g);
        g.Clear(Theme.Bg);

        var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        Theme.FillRound(g, r, 12, Entry.Enabled ? Theme.PanelAlt : Theme.Panel);
        Theme.StrokeRound(g, r, 12, Entry.Enabled ? Color.FromArgb(140, Theme.Accent) : Theme.LineSoft);

        var icon = new RectangleF(16, (Height - 46) / 2f, 46, 46);
        Theme.FillRound(g, icon, 12, Entry.Enabled ? Color.FromArgb(56, Theme.Accent) : Theme.PanelHover);
        Theme.Glyph(g, RectangleF.Inflate(icon, -14, -14),
            Entry.Category == ModCategory.Vehicles ? "car" : "user",
            Entry.Enabled ? Theme.Accent : Theme.Dim);

        float tx = 78, tw = Math.Max(120, Width - 78 - 236);
        Theme.DrawText(g, Entry.Name, Theme.Font(12f, true), Theme.Text, new RectangleF(tx, 14, tw, 26));
        var sub = LeiMeng.Core.I18n.F("{0} · v{1} · {2} 个文件 · {3} · {4:MM-dd HH:mm}", (Entry.Author), (Entry.Version), (Entry.FileCount), (Entry.SizeText), (Entry.InstalledAt));
        Theme.DrawText(g, sub, Theme.Font(8.5f), Theme.Mute, new RectangleF(tx, 40, tw, 20));
        // v1.7.8：MMD 包与插件包在卡片上直接给出可执行的下一步
        var special = Entry.HasMmd || Entry.Plugins > 0;
        var desc = Entry.HasMmd
            ? "MMD 模型包（.pmx + 贴图）：贴图用「RPF 打包工具」换进 textures.rpf 里的 .ttpf 条目"
            : Entry.Plugins > 0
                ? LeiMeng.Core.I18n.F("含 {0} 个插件（.dll/.asi）：把文件放进兼容层 mods 目录，加载器才读", (Entry.Plugins))
                : string.IsNullOrWhiteSpace(Entry.Description) ? Entry.Id : Entry.Description;
        Theme.DrawText(g, desc, Theme.Font(8.5f), special ? Theme.Accent3 : Theme.Dim, new RectangleF(tx, 62, tw, 22));

        // 状态点
        var c = Entry.Enabled ? Theme.Ok : Theme.Mute;
        using var br = new SolidBrush(c);
        g.FillEllipse(br, Width - 232, 20, 8, 8);
        Theme.DrawText(g, Entry.Enabled ? "生效中" : "未启用", Theme.Font(8.5f), c,
            new RectangleF(Width - 220, 13, 100, 20));
    }
}
