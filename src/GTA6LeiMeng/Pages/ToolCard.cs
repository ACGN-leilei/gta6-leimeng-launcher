using LeiMeng.Controls;
using LeiMeng.Core;

namespace LeiMeng.Pages;

/// <summary>
/// v1.33.3：修改器 / 联机工具的一张工具卡。
/// 左边是工具本体，右边是四按钮（与开源兼容层同一套顺序：检查更新 / 立即更新 / 历史版本 / 还原上个版本），
/// 下面每个兼容层一行，各带一个开关。
/// </summary>
internal sealed class ToolCard : Control
{
    private sealed class Row
    {
        public ToolTarget T = new();
        public UiButton Btn = null!;
    }

    private enum Upd { Unknown, Latest, Newer, Failed }

    private readonly MainForm _host;
    private readonly ToolBase _tool;
    private readonly List<Row> _rows = new();
    private readonly UiButton _pickDir, _check, _download, _history, _restore;
    private float _btnLeft;   // v1.33.8：按钮组左边界，OnPaint 用它算标题可用宽度
    private Upd _state = Upd.Unknown;
    private string _latest = "";
    private string _status = "";
    private bool _busy;

    /// <summary>开关 / 版本变化后通知外面重排。</summary>
    public event EventHandler? Changed;

    public ToolCard(MainForm host, ToolBase tool)
    {
        _host = host;
        _tool = tool;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

        foreach (var t in tool.Targets(host.Config))
        {
            var tt = t;
            var b = new UiButton { Text = "开启", Style = UiButton.Kind.Soft, IconKind = "check", Height = 32, Width = 96 };
            b.Click += (_, _) => Toggle(tt);
            _rows.Add(new Row { T = t, Btn = b });
            Controls.Add(b);
        }

        // v1.33.8（用户 m33409 第 3 条）：检查更新左边加「安装位置」，改这个工具的包目录
        _pickDir = new UiButton { Text = "安装位置", Style = UiButton.Kind.Ghost, IconKind = "folder", Height = 34, MinWidth = 96 };
        _pickDir.Click += (_, _) => PickDir();
        _check = new UiButton { Text = "检查更新", Style = UiButton.Kind.Soft, IconKind = "refresh", Height = 34, MinWidth = 104 };
        _check.Click += (_, _) => CheckUpdate();
        _download = new UiButton { Text = "立即更新", Style = UiButton.Kind.Ghost, IconKind = "download", Height = 34, MinWidth = 104 };
        _download.Click += (_, _) => UpdateNow();
        _history = new UiButton { Text = "历史版本", Style = UiButton.Kind.Ghost, IconKind = "download", Height = 34, MinWidth = 104 };
        _history.Click += (_, _) => ShowHistory();
        _restore = new UiButton { Text = "还原上个版本", Style = UiButton.Kind.Ghost, IconKind = "undo", Height = 34, MinWidth = 104 };
        _restore.Click += (_, _) => RestorePrev();
        // v1.33.8：5 个按钮要挤在一行且不盖住标题，默认 PadH=44 太肥，压到 16
        foreach (var b in new[] { _pickDir, _check, _download, _history, _restore })
        {
            b.PadH = 16;
            b.MinWidth = 88;
            // 去图标：卡片里一行放五个按钮，图标每个占 28 px，去掉后标题才有位置（用户 m33409 第 3 条）
            b.IconKind = "";
            Controls.Add(b);
        }

        SyncButtons();
        RefreshRows();
    }

    public int CardHeight => 112 + _rows.Count * 54 + 102;

    /// <summary>层的位置变了（换目录 / 删层）后重建行。</summary>
    public void Rebuild()
    {
        foreach (var r in _rows) Controls.Remove(r.Btn);
        _rows.Clear();
        foreach (var t in _tool.Targets(_host.Config))
        {
            var tt = t;
            var b = new UiButton { Text = "开启", Style = UiButton.Kind.Soft, IconKind = "check", Height = 32, Width = 96 };
            b.Click += (_, _) => Toggle(tt);
            _rows.Add(new Row { T = t, Btn = b });
            Controls.Add(b);
        }
        RefreshRows();
        OnResize(EventArgs.Empty);
    }

    private void RefreshRows()
    {
        foreach (var r in _rows)
        {
            bool on = _tool.IsOn(r.T);
            bool ready = r.T.Ready;
            r.Btn.Text = on ? "关闭" : "开启";
            r.Btn.IconKind = on ? "undo" : "check";
            r.Btn.Style = on ? UiButton.Kind.Soft : ready ? UiButton.Kind.Primary : UiButton.Kind.Ghost;
            r.Btn.Enabled = ready || on;
            r.Btn.SyncWidth();
            r.Btn.Invalidate();
        }
        SyncButtons();
        Invalidate();
    }

    private void SyncButtons()
    {
        _download.Text = _state == Upd.Latest ? "无需更新" : "立即更新";
        _download.Style = _state switch
        {
            Upd.Latest => UiButton.Kind.Ghost,
            Upd.Newer => UiButton.Kind.Primary,
            _ => UiButton.Kind.Soft
        };
        foreach (var b in new[] { _pickDir, _check, _download, _history, _restore })
        {
            b.Enabled = !_busy;
            b.SyncWidth();
            b.Invalidate();
        }
        OnResize(EventArgs.Empty);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        int right = Width - 20;
        for (int i = 4; i >= 0; i--)
        {
            var b = new[] { _pickDir, _check, _download, _history, _restore }[i];
            b.SyncWidth();
            b.SetBounds(right - b.Width, 22, b.Width, 34);
            right -= b.Width + 8;
        }
        _btnLeft = right + 8;
        for (int i = 0; i < _rows.Count; i++)
            _rows[i].Btn.SetBounds(Width - 20 - 96, 112 + i * 54 + 11, 96, 32);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Quality(g);
        g.Clear(Theme.Bg);

        var r = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        Theme.FillRound(g, r, 14, Theme.Panel);
        Theme.StrokeRound(g, r, 14, Theme.LineSoft);

        var icon = new RectangleF(20, 20, 48, 48);
        int onCount = _tool.OnLayers(_host.Config).Count;
        bool anyOn = onCount > 0;
        Theme.FillRound(g, icon, 14, anyOn ? Color.FromArgb(56, Theme.Accent) : Theme.PanelHover);
        Theme.Glyph(g, RectangleF.Inflate(icon, -13, -13), _tool.Id == "menyoo" ? "cloud" : "sliders", anyOn ? Theme.Accent : Theme.Dim);

        // v1.33.8（用户 m33409 第 3 条）：标题宽度按按钮组实测总宽算，别再写死 590 —— 5 个按钮时会把标题盖住
        float btnW = 0;
        foreach (var bb in new[] { _pickDir, _check, _download, _history, _restore }) btnW += bb.Width + 8;
        float tx = 84, tw = Math.Max(120, Width - 20 - btnW - 84 - 12);
        Theme.DrawText(g, _tool.Title, Theme.Font(13f, true), Theme.Text, new RectangleF(tx, 18, tw, 26));
        var sub = I18n.F("{0} · {1} · 已装 {2}/{3} 层", (_tool.Repo), (VerText()), (onCount), (_rows.Count));
        Theme.DrawText(g, sub, Theme.Font(8.5f), Theme.Mute, new RectangleF(tx, 44, tw, 20));
        if (_status.Length > 0)
            Theme.DrawText(g, _status, Theme.Font(8.5f),
                _state == Upd.Newer ? Theme.Accent3 : _state == Upd.Failed ? Theme.Err : Theme.Dim,
                new RectangleF(tx, 64, tw, 22));

        using (var pen = new Pen(Color.FromArgb(56, Theme.Line)))
            g.DrawLine(pen, 20, 108, Width - 20, 108);

        for (int i = 0; i < _rows.Count; i++)
        {
            var t = _rows[i].T;
            float y = 112 + i * 54;
            bool on = _tool.IsOn(t);
            var dot = on ? Theme.Ok : t.Ready ? Theme.Mute : Color.FromArgb(90, Theme.Mute);
            using (var br = new SolidBrush(dot)) g.FillEllipse(br, 26, y + 21, 8, 8);

            Theme.DrawText(g, AutoBoot.Label(t.Layer), Theme.Font(10f, on), on ? Theme.Text : Theme.Dim,
                new RectangleF(44, y + 10, 180, 22));

            var st = on
                ? I18n.T("已开启") + (Hot(t).Length > 0 ? " · " + Hot(t) + I18n.T(" 呼出菜单") : "")
                : t.Ready ? I18n.T("未开启") : I18n.T("这一层还没装，开关不可用");
            Theme.DrawText(g, st, Theme.Font(8.4f), on ? Theme.Ok : t.Ready ? Theme.Dim : Theme.Mute,
                new RectangleF(44, y + 30, Math.Max(160, Width - 44 - 140), 20));

            if (i < _rows.Count - 1)
                using (var pen = new Pen(Color.FromArgb(34, Theme.Line)))
                    g.DrawLine(pen, 26, y + 53, Width - 26, y + 53);
        }

        float fy = 112 + _rows.Count * 54 + 8;
        Theme.DrawText(g, FootText(), Theme.Font(8.4f), Theme.Mute, new RectangleF(24, fy, Width - 48, 20));
        var f2 = FootText2();
        if (f2.Length > 0)
            Theme.DrawText(g, f2, Theme.Font(8.4f), Theme.Mute, new RectangleF(24, fy + 18, Width - 48, 20));
        Theme.DrawText(g, I18n.F("包目录 {0}", (_tool.ResolveHome(_host.Config))), Theme.Font(8f), Color.FromArgb(150, Theme.Mute), new RectangleF(24, fy + (f2.Length > 0 ? 38 : 22), Width - 48, 20));
    }

    /// <summary>v1.33.3-hotfix：热键以各层 ini 里的实际值为准，不写死。</summary>
    private string Hot(ToolTarget t) => _tool.HotkeyOf(t);

    private string FootText()
    {
        if (_tool.Id == "kerosene")
            return I18n.T("Kerosene：装进各层 mods 目录，进游戏按热键开关菜单；larp 还要 bin\\xinput1_4.dll 转发手柄输入。");
        return I18n.T("Menyoo DX12：dxgi.dll 放在 runner 的 exe 目录，进游戏按这一层显示的热键开菜单；P2P 联机在菜单里建房，双方填同一个房间码。");
    }

    /// <summary>v1.33.2-hotfix7：Kerosene 的语言只在插件加载时读一次，得提醒重开游戏。</summary>
    private string FootText2()
    {
        if (_tool.Id == "kerosene")
            return I18n.T("菜单语言在游戏内 Settings 里选，改完要重开游戏才生效（中文翻译覆盖约七成，其余回落英文）。");
        return "";
    }

    /// <summary>v1.33.8（用户 m33409 第 3 条）：安装位置 —— 改这个修改器的包目录（各版本解压包与备份放这里）。</summary>
    private void PickDir()
    {
        string cur = _tool.ResolveHome(_host.Config);
        using var dlg = new FolderBrowserDialog
        {
            Description = I18n.F("选择 {0} 的安装位置（解压包与备份都放这里）", (TitleText())),
            SelectedPath = Directory.Exists(cur) ? cur : "",
            ShowNewFolderButton = true,
        };
        var owner = FindForm();
        if ((owner != null ? dlg.ShowDialog(owner) : dlg.ShowDialog()) != DialogResult.OK) return;
        if (dlg.SelectedPath.Length == 0) return;
        _host.Config.ToolHomes[_tool.Id] = dlg.SelectedPath;
        _host.Config.Save();
        _tool.ResolveHome(_host.Config);
        _status = I18n.F("安装位置已改到 {0}", (dlg.SelectedPath));
        Logger.Info(I18n.F("{0}：安装位置改为 {1}", (TitleText()), (dlg.SelectedPath)));
        Invalidate();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private string VerText()
    {
        _tool.ResolveHome(_host.Config);
        var v = string.IsNullOrWhiteSpace(_tool.InstalledVersion) ? _tool.LatestLocalTag() : _tool.InstalledVersion;
        if (string.IsNullOrWhiteSpace(v)) return I18n.T("未装");
        return v + (_tool.OnLayers(_host.Config).Count == 0 ? I18n.T(" · 本地有包") : "");
    }

    // ── 每层开关 ───────────────────────────────────────────────

    private async void Toggle(ToolTarget t)
    {
        if (_busy) return;
        var cfg = _host.Config;
        _tool.ResolveHome(cfg);
        if (_tool.IsOn(t))
        {
            if (MessageBox.Show(this, I18n.F("关闭 {0} 上的 {1}？\n\n只删这个工具自己的文件（{2}），层本体和存档不动。", (AutoBoot.Label(t.Layer)), (TitleText()), (t.Dir)),
                    I18n.F("{0} · 关闭 {1}", (TitleText()), (AutoBoot.Label(t.Layer))), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            var (ok, msg) = _tool.Uninstall(t);
            _status = msg;
            Logger.Info(msg);
            if (ok)
            {
                var left = _tool.OnLayers(cfg);
                var st = ToolStore.Get(_tool.Id);
                st.Layers = left;
                if (left.Count == 0) st.Version = "";
                ToolStore.Save(_tool.Id, st);
            }
            RefreshRows();
            Changed?.Invoke(this, EventArgs.Empty);
            return;
        }

        if (!t.Ready)
        {
            MessageBox.Show(this, I18n.F("{0} 这一层没找到（{1}）。\n先去「开源兼容层」把这一层装上，再回来开这个工具。", (AutoBoot.Label(t.Layer)), (t.Dir)),
                TitleText(), MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        _busy = true;
        SyncButtons();
        try
        {
            var pkg = _tool.PkgDir(_tool.InstalledVersion, _tool.VariantOf(t));
            if (pkg.Length == 0) pkg = _tool.PkgDir(_tool.LatestLocalTag(), _tool.VariantOf(t));
            if (pkg.Length == 0)
            {
                var tag = _tool.InstalledVersion.Length > 0 ? _tool.InstalledVersion : _tool.LatestLocalTag();
                _status = I18n.T("本机没包，正在从发布页取…");
                Invalidate();
                var (fok, fmsg) = await _tool.FetchAsync(tag);
                if (!fok)
                {
                    _state = Upd.Failed;
                    _status = fmsg;
                    MessageBox.Show(this, I18n.T("取不到安装包：\n") + fmsg, TitleText(), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                pkg = _tool.PkgDir(tag, _tool.VariantOf(t));
            }
            var (ok, msg) = _tool.InstallTo(t, pkg);
            _status = msg;
            if (ok)
            {
                var st = ToolStore.Get(_tool.Id);
                st.Layers = _tool.OnLayers(cfg);
                if (st.Version.Length == 0) st.Version = _tool.LatestLocalTag();
                ToolStore.Save(_tool.Id, st);
                Logger.Ok(I18n.F("{0}：{1}", (TitleText()), (msg)));
            }
            else Logger.Warn(msg);
            if (!ok) MessageBox.Show(this, msg, TitleText(), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            _busy = false;
            RefreshRows();
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    private static string Short(string s, int max = 46) => s.Length <= max ? s : s.Substring(0, max) + "…";

    private string TitleText() => _tool.Id == "kerosene" ? I18n.T("Kerosene 修改器") : I18n.T("Menyoo 联机修改器");

    // ── 四按钮 ───────────────────────────────────────────────

    private async void CheckUpdate()
    {
        if (_busy) return;
        _busy = true;
        _status = I18n.T("读发布页…");
        SyncButtons();
        try
        {
            var (info, lerr) = await GitHubService.GetLatestAsync(_tool.Repo, true);
            if (info == null)
            {
                _state = Upd.Failed;
                _status = I18n.T("取不到发布信息") + (lerr.Length > 0 ? " · " + Short(lerr) : GitHubService.Cooling ? " · " + GitHubService.QuotaShort() : "");
                MessageBox.Show(this, _status, TitleText() + I18n.T(" · 检查更新"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            _latest = info.Tag;
            var cur = _tool.InstalledVersion.Length > 0 ? _tool.InstalledVersion : _tool.LatestLocalTag();
            int cmp = cur.Length == 0 ? 1 : GitHubService.CompareVersions(info.Tag, cur);
            _state = cmp > 0 ? Upd.Newer : Upd.Latest;
            _status = cmp > 0
                ? I18n.F("发现新版本 {0} · 点「立即更新」才会下载", (info.Tag))
                : I18n.F("已是最新（{0}）", (info.Tag));
            var on = _tool.OnLayers(_host.Config).Count;
            MessageBox.Show(this,
                I18n.F("本机版本：{0}\n发布页最新：{1}{2}\n\n需要更新：{3}\n\n已开启 {4} 个兼容层。",
                    (cur.Length == 0 ? I18n.T("未装") : cur), (info.Tag),
                    (info.PreRelease ? I18n.T(" · 预发布") : ""),
                    (cmp > 0 ? I18n.T("是") : I18n.T("否 · 不用动")), (on)),
                TitleText() + I18n.T(" · 检查更新"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        finally
        {
            _busy = false;
            SyncButtons();
        }
    }

    private async void UpdateNow()
    {
        if (_busy) return;
        if (_latest.Length == 0) { CheckUpdate(); return; }
        var cur = _tool.InstalledVersion.Length > 0 ? _tool.InstalledVersion : _tool.LatestLocalTag();
        if (cur.Length > 0 && GitHubService.CompareVersions(_latest, cur) <= 0)
        {
            MessageBox.Show(this, I18n.F("现在就是最新的 {0}，不用更新。", (cur)), TitleText(), MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var targets = _tool.Targets(_host.Config).Where(_tool.IsOn).ToList();
        if (targets.Count == 0)
        {
            MessageBox.Show(this, I18n.T("还没有在任何兼容层上开启它，先点下面的「开启」再更新。"), TitleText(), MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        // v1.34.0（用户 m35363）：立即更新前先摆「本机这版 vs 新版本」的说明，并按本机语言自动翻译
        _status = I18n.T("读取更新说明…");
        Invalidate();
        var (diffInfo, _) = await GitHubService.GetLatestAsync(_tool.Repo, true);
        if (diffInfo != null && string.Equals(diffInfo.Tag, _latest, StringComparison.OrdinalIgnoreCase))
        {
            string curBody = "";
            if (cur.Length > 0)
            {
                var hit = await GitHubService.GetReleaseByTagAsync(_tool.Repo, cur);
                if (hit != null) curBody = MdText.Render(hit);
            }
            var hint = I18n.F("确认后先把 {0} 备份到 {1}\\_backup，再覆盖 {2} 个兼容层。右边写的已知问题请自己判断能不能接受。",
                (TitleText()), (_tool.ResolveHome(_host.Config)), (targets.Count));
            using var diff = new UpdateDiffDialog(TitleText(), cur, curBody, diffInfo, hint);
            if (diff.ShowDialog(this) != DialogResult.OK)
            {
                _status = I18n.F("已跳过 {0}", (_latest));
                Invalidate();
                return;
            }
        }
        else if (MessageBox.Show(this, I18n.F("把 {0} 更新到 {1}？\n\n会先把现在这份备份到 {2}\\_backup，再覆盖 {3} 个兼容层。",
                (TitleText()), (_latest), (_tool.ResolveHome(_host.Config)), (targets.Count)),
                TitleText() + I18n.T(" · 立即更新"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

        _busy = true;
        _status = I18n.T("下载中…");
        SyncButtons();
        try
        {
            _tool.Backup(_host.Config, I18n.T("更新前"));
            // v1.33.6：Menyoo 的包 80 MB，镜像慢的时候要几分钟，没有反馈就像卡死
            var prog = new Progress<double>(p =>
            {
                _status = I18n.F("下载中… {0}%", ((int)(p * 100)));
                Invalidate();
            });
            using var tick = new System.Windows.Forms.Timer { Interval = 800 };
            tick.Tick += (_, _) =>
            {
                if (GitHubService.DlTotal > 0) return;   // 知道总长就交给百分比
                if (GitHubService.DlBytes > 0)
                {
                    _status = I18n.F("下载中… {0}", GitHubService.HumanSize(GitHubService.DlBytes));
                    Invalidate();
                }
            };
            tick.Start();
            var (fok, fmsg) = await _tool.FetchAsync(_latest, prog);
            tick.Stop();
            if (!fok)
            {
                _state = Upd.Failed;
                _status = I18n.T("下载失败：") + fmsg;
                Logger.Warn(I18n.F("{0}：下载 {1} 失败（{2}）", (TitleText()), (_latest), (fmsg)));
                MessageBox.Show(this, _status + I18n.F("\n\n网络到 GitHub 太慢或不通时，可以自己下载：\n{0}\n解压后放进 {1}，再点「开启」。",
                        ("https://github.com/" + _tool.Repo + "/releases"), (_tool.ResolveHome(_host.Config))),
                    TitleText(), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            int okCount = 0;
            var msgs = new List<string>();
            foreach (var t in targets)
            {
                var pkg = _tool.PkgDir(_latest, _tool.VariantOf(t));
                var (ok, msg) = _tool.InstallTo(t, pkg);
                if (ok) okCount++; else msgs.Add(msg);
            }
            var st = ToolStore.Get(_tool.Id);
            st.Version = _latest;
            st.Layers = _tool.OnLayers(_host.Config);
            ToolStore.Save(_tool.Id, st);
            _state = Upd.Latest;
            _status = I18n.F("已更新到 {0} · {1} 层", (_latest), (okCount));
            RefreshRows();
            Update();   // v1.33.5：弹框是模态的，先把新状态画出来，别让背景还停在「下载中…」
            Logger.Ok(I18n.F("{0}：更新到 {1}，{2} 层成功", (TitleText()), (_latest), (okCount)));
            MessageBox.Show(this, _status + (msgs.Count > 0 ? "\n\n" + string.Join("\n", msgs) : ""), TitleText() + I18n.T(" · 立即更新"),
                MessageBoxButtons.OK, msgs.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
        }
        finally
        {
            _busy = false;
            RefreshRows();
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    private async void ShowHistory()
    {
        if (_busy) return;
        _busy = true;
        _status = I18n.T("读历史版本…");
        SyncButtons();
        try
        {
            var (list, err) = await GitHubService.GetReleasesAsync(_tool.Repo, 50);
            if (list.Count == 0)
            {
                _status = I18n.T("取不到历史版本：") + err;
                MessageBox.Show(this, _status, TitleText() + I18n.T(" · 历史版本"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            var cur = _tool.InstalledVersion.Length > 0 ? _tool.InstalledVersion : _tool.LatestLocalTag();
            var items = list.Select(x => (
                head: x.Tag + (string.Equals(x.Tag, cur, StringComparison.OrdinalIgnoreCase) ? "   " + I18n.T("（当前装的）") : ""),
                sub: (x.PublishedAt?.ToLocalTime().ToString("yyyy-MM-dd HH:mm") ?? I18n.T("未标注时间"))
                     + I18n.T(" · 附件 ") + x.Assets.Count + I18n.T(" 个"),
                key: x.Tag)).ToList();
            using var dlg = new PickDialog(TitleText() + I18n.T(" · 历史版本"),
                I18n.T("挑一版装回来（覆盖已开启的兼容层，装之前先备份）"), items, I18n.T("备份并安装这一版"));
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            var pick = dlg.SelectedKey;
            if (string.Equals(pick, cur, StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show(this, I18n.F("现在装的就是 {0}，不用重装。", (cur)), TitleText(), MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            _status = I18n.T("下载 ") + pick;
            var (fok, fmsg) = await _tool.FetchAsync(pick);
            if (!fok)
            {
                _state = Upd.Failed;
                _status = I18n.T("下载失败：") + fmsg;
                MessageBox.Show(this, _status, TitleText(), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            _tool.Backup(_host.Config, I18n.T("换版本前"));
            int okCount = 0;
            foreach (var t in _tool.Targets(_host.Config).Where(_tool.IsOn))
            {
                var pkg = _tool.PkgDir(pick, _tool.VariantOf(t));
                if (_tool.InstallTo(t, pkg).ok) okCount++;
            }
            var st = ToolStore.Get(_tool.Id);
            if (okCount > 0) st.Version = pick;
            ToolStore.Save(_tool.Id, st);
            _status = I18n.F("已装回 {0} · {1} 层", (pick), (okCount));
            Logger.Ok(I18n.F("{0}：换到 {1}，{2} 层成功", (TitleText()), (pick), (okCount)));
            _state = Upd.Unknown;
        }
        finally
        {
            _busy = false;
            RefreshRows();
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    private void RestorePrev()
    {
        if (_busy) return;
        var st = ToolStore.Get(_tool.Id);
        if (st.Backups.Count == 0)
        {
            MessageBox.Show(this,
                I18n.T("还没有备份。\n\n每次「立即更新」或「历史版本」换版之前都会自动备份一份，\n换过一次就会有。"),
                TitleText() + I18n.T(" · 还原上个版本"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var items = st.Backups.Select(b => (
            head: b.Version + "   ·   " + b.Time,
            sub: I18n.F("{0} 层 · {1}", (b.Layers.Count), (b.Dir)),
            key: b.Dir)).ToList();
        using var dlg = new PickDialog(TitleText() + I18n.T(" · 还原上个版本"),
            I18n.T("用这份备份覆盖现在已开启的兼容层（只覆盖工具自己的文件）"), items, I18n.T("还原这一份"), true);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        var bak = st.Backups.FirstOrDefault(b => b.Dir == dlg.SelectedKey);
        if (bak == null) return;
        if (MessageBox.Show(this, I18n.F("把 {0} 还原到 {1}（{2} 的备份）？", (TitleText()), (bak.Version), (bak.Time)),
                TitleText() + I18n.T(" · 还原上个版本"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;

        int n = 0;
        foreach (var t in _tool.Targets(_host.Config))
        {
            var src = Path.Combine(bak.Dir, t.Layer);
            if (!Directory.Exists(src)) continue;
            if (!Directory.Exists(t.Dir)) Directory.CreateDirectory(t.Dir);
            ToolBase.CopyDir(src, t.Dir);
            n++;
        }
        st.Version = bak.Version;
        ToolStore.Save(_tool.Id, st);
        _state = Upd.Unknown;
        _status = I18n.F("已还原到 {0} · {1} 层", (bak.Version), (n));
        Logger.Ok(I18n.F("{0}：还原到 {1}，{2} 层", (TitleText()), (bak.Version), (n)));
        RefreshRows();
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
