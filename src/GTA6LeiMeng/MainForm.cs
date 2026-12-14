using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using LeiMeng.Controls;
using LeiMeng.Core;
using LeiMeng.Pages;

namespace LeiMeng;

public sealed class MainForm : Form
{
    public AppConfig Config { get; }
    public ModManager Mods { get; } = new();

    private readonly Sidebar _sidebar;
    private readonly Panel _host;
    private readonly List<NavItem> _navs = new();
    private readonly Dictionary<int, PageBase> _pages = new();
    private readonly CapButton _min, _max, _close;
    private int _page = -1;
    private readonly int _startPage;
    private string _statusText = I18n.T("就绪");
    private readonly System.Windows.Forms.Timer _playTimer;   // v1.7.7：游玩时长结算
    private readonly System.Windows.Forms.Timer _fxTimer;     // v1.8.4：全屏跟随

    public MainForm(int startPage = -1)
    {
        _startPage = startPage;
        Config = AppConfig.Load();
        AppPaths.EnsureDirs();
        ModManager.EnsureSampleLayout();
        // v1.34.18 / v1.34.19：手柄 Y（切换人物）以前是 F，和奔跑 / 离开载具撞键；P 又和方向键下同键 ——
        // 老玩家的层键位在这里一次性换成 Y = P、方向键下 = N
        InputMap.MigrateLayerKeys(Config);

        Text = I18n.T("GTA6 蕾萌启动器");
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        // v1.33.8：按页面按钮排版调窗口比例（用户 m33056 第 1 条）—— 右侧卡 320 固定、
        // 左边内容区至少留 620，1240x800 时按钮行（4 个按钮约 540px）、日志卡和右卡都不会挤在一起。
        var wa = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1320, 880);
        // v1.33.8：贴左上摆（居中在带缩放的屏上会把右卡顶出屏幕，用户 m33056 第 1 条反馈的就是这个）
        // v1.33.8（用户 m33409 第 1 条）：再放大一档 —— 1320x900，右侧卡、日志卡、按钮行都宽松
        int winW = Math.Min(1320, wa.Width - 80);
        int winH = Math.Min(900, wa.Height - 60);
        ClientSize = new Size(winW, winH);
        MinimumSize = new Size(Math.Min(1160, wa.Width - 80), Math.Min(780, wa.Height - 60));
        Location = new Point(wa.X + 20, wa.Y + 10);
        DoubleBuffered = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Bg;
        Font = Theme.Font(9.5f);
        AutoScaleMode = AutoScaleMode.None;

        _sidebar = new Sidebar(this) { Dock = DockStyle.Left, Width = 244 };
        Controls.Add(_sidebar);

        _host = new Panel { BackColor = Theme.Bg, Location = new Point(244, 52), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom };
        Controls.Add(_host);

        _min = new CapButton(CapButton.Kind.Min);
        _max = new CapButton(CapButton.Kind.Max);
        _close = new CapButton(CapButton.Kind.Close);
        foreach (var b in new[] { _min, _max, _close }) { b.Anchor = AnchorStyles.Top | AnchorStyles.Right; Controls.Add(b); b.BringToFront(); }
        _min.Click += (_, _) => WindowState = FormWindowState.Minimized;
        _max.Click += (_, _) => WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
        _close.Click += (_, _) => Close();

        BuildNav();
        LayoutChrome();
        Resize += (_, _) => LayoutChrome();
        Logger.Line += line => { if (_host.IsHandleCreated) BeginInvoke(() => SetStatus(line)); };
        Logger.Info(LeiMeng.Core.I18n.T("启动器已就绪 · 版本 ") + AppPaths.LauncherVersion);
        Logger.Info(LeiMeng.Core.I18n.T("游戏目录：") + (string.IsNullOrWhiteSpace(Config.ResolvedGameDir()) ? LeiMeng.Core.I18n.T("未识别") : Config.ResolvedGameDir()));

        // v1.7.7：检查游戏进程是否已退出，退出就把本次游玩时长结算进 state/playtime.json
        // v1.8.1：15 秒 → 6 秒，崩溃/强退时少丢时长
        _playTimer = new System.Windows.Forms.Timer { Interval = 6000 };
        _playTimer.Tick += (_, _) => PlayTime.Tick();
        _playTimer.Start();

        // v1.8.4：设了「全屏」就等游戏窗口出来再套全屏，关掉就还原
        _fxTimer = new System.Windows.Forms.Timer { Interval = 1500 };
        // v1.15.0：Fullscreen 优先；否则按 GameWindowed 把层自己铺满的窗口改回带标题栏的窗口
        _fxTimer.Tick += (_, _) => WindowFx.Tick(Config.Fullscreen, Config.GameWindowed);
        _fxTimer.Start();
        PlayTime.Tick();

        // v1.33.0：启动后自动查启动器更新（About 页「启动时自动更新」关掉就不查）
        Shown += async (_, _) => await AutoSelfUpdateAsync();
    }

    private void BuildNav()
    {
        // v1.11.0：侧栏删掉「开源启动器」页（Foxhound / ReVIctory 的配置搬进「开源兼容层」当子页签）
        string[] titles = { "启动游戏吧", "开源兼容层", "内置修改器", "存档管理器", "模组管理器", "关于启动器" };
        // v1.32.0：英文界面侧栏用短标签（全称放不进 244px 的侧栏）
        string[] navEn = { "Play", "Layers", "Trainer", "Saves", "Mods", "About" };
        string[] icons = { "play", "chip", "wrench", "box", "sliders", "cloud" };
        for (int i = 0; i < titles.Length; i++)
        {
            var item = new NavItem { Text = I18n.IsChinese ? titles[i] : navEn[i], IconKind = icons[i], Tag = i };
            item.Click += (_, _) => { UiSound.Nav(); ShowPage((int)((NavItem)item).Tag!); };
            _sidebar.Controls.Add(item);
            _navs.Add(item);
        }
    }

    private void LayoutChrome()
    {
        _sidebar.Width = 244;
        _sidebar.Height = ClientSize.Height;
        _sidebar.LayoutItems(_navs);

        _host.SetBounds(244, 52, ClientSize.Width - 244, ClientSize.Height - 52 - 30);
        int bw = 46, bh = 30, top = 8;
        _close.SetBounds(ClientSize.Width - bw - 8, top, bw, bh);
        _max.SetBounds(ClientSize.Width - bw * 2 - 8, top, bw, bh);
        _min.SetBounds(ClientSize.Width - bw * 3 - 8, top, bw, bh);
        Invalidate();
    }

    /// <summary>v1.33.0：发现新版就静默下载、解压、替换并重启（About 页「启动时自动更新」可关）。</summary>
    private async Task AutoSelfUpdateAsync()
    {
        if (!Config.AutoSelfUpdate)
        {
            Logger.Info(I18n.T("启动时自动更新已关闭，跳过启动器更新检查"));
            return;
        }
        await Task.Delay(1500);   // 先把主界面画出来，别让网络请求卡着启动
        try
        {
            var (ok, info, asset, newer, error) = await SelfUpdate.CheckAsync();
            if (!ok || info == null)
            {
                Logger.Info(I18n.F("启动器更新检查失败：{0}", error));
                return;
            }
            if (!newer)
            {
                Logger.Ok(I18n.F("启动器已是最新（{0}）", AppPaths.LauncherVersion));
                return;
            }
            if (asset == null)
            {
                var noAsset = I18n.F("发现新版本 {0}，但 Release 没有 zip 附件", info.Tag);
                Logger.Warn(noAsset);
                SetStatus(noAsset);
                return;
            }

            Logger.Info(I18n.F("发现启动器新版本 {0}（当前 {1}），开始自动更新", info.Tag, AppPaths.LauncherVersion));
            SetStatus(I18n.F("发现新版本 {0}，正在下载…", info.Tag));
            var prog = new Progress<double>(p => SetStatus(I18n.F("正在下载启动器 {0} · {1}%", info.Tag, (int)Math.Round(p * 100))));
            var (iok, msg, newExe) = await SelfUpdate.InstallAsync(info, asset, Config.Mirror, prog, s => Logger.Info(s));
            if (!iok)
            {
                Logger.Warn(I18n.F("自动更新失败：{0}", msg));
                SetStatus(I18n.F("自动更新失败：{0}", msg));
                return;
            }

            MessageBox.Show(
                I18n.F("启动器已自动更新到 {0}。\n\n现在重启完成替换，重启后右下角版本号应显示 {0}。", info.Tag),
                I18n.T("自动更新"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            RestartForUpdate(newExe);
        }
        catch (Exception ex)
        {
            Logger.Warn(I18n.F("自动更新异常：{0}", ex.Message));
        }
    }

    /// <summary>v1.33.0：把替换交给脚本再退出 —— 脚本等本进程结束才 copy，所以退出必须在启动脚本之后。</summary>
    public void RestartForUpdate(string newExe)
    {
        var (ok, msg, script) = SelfUpdate.StartSwap(newExe);
        if (!ok)
        {
            Logger.Error(msg);
            SetStatus(msg);
            MessageBox.Show(msg, I18n.T("自动更新"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        Logger.Ok(I18n.F("启动器即将退出，替换脚本接手：{0}", script));
        Application.Exit();
    }

    public void ShowPage(int index)
    {
        // v1.11.0：页数从 7 变 6，旧配置里的 LastPage 可能越界，钳回第一页
        if (index < 0 || index >= _navs.Count) index = 0;
        if (index == _page) return;
        if (!_pages.TryGetValue(index, out var page))
        {
            page = index switch
            {
                0 => new LaunchPage(this),
                1 => ContainerPage.CompatLayers(this),
                2 => new TrainerPage(this),
                3 => new SavePage(this),
                4 => new ModPage(this),
                5 => new AboutPage(this),
                _ => new LaunchPage(this)
            };
            _pages[index] = page;
        }

        // v1.34.28：切页前通知旧页收尾（存档页停掉 FileSystemWatcher）
        if (_page >= 0 && _pages.TryGetValue(_page, out var oldPage)) oldPage.OnHidden();
        _host.SuspendLayout();
        _host.Controls.Clear();
        page.Dock = DockStyle.Fill;
        _host.Controls.Add(page);
        _host.ResumeLayout();
        _page = index;
        for (int i = 0; i < _navs.Count; i++) { _navs[i].Selected = i == index; _navs[i].Invalidate(); }
        page.OnShown();
        if (_startPage < 0) { Config.LastPage = index; Config.Save(); }
    }

    public void SetStatus(string text)
    {
        _statusText = text;
        _sidebar.Invalidate();
    }

    /// <summary>v1.33.6：动作失败一定要弹框。以前只把原因写进左下角状态栏，
    /// 玩家看不到，反馈统一是「点了没反应」。</summary>
    public void Alert(string text)
    {
        try { MessageBox.Show(this, text, I18n.T("GTA6 蕾萌启动器"), MessageBoxButtons.OK, MessageBoxIcon.Information); }
        catch { /* 弹框失败不影响流程 */ }
    }

    public string StatusText => _statusText;

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Quality(g);
        using (var br = new LinearGradientBrush(new Rectangle(0, 0, Width, Height), Color.FromArgb(18, 11, 28), Theme.Bg, 35f))
            g.FillRectangle(br, ClientRectangle);

        if (Theme.Splash is { } splash)
        {
            // 右下角海报作为低透明度底纹
            float scale = Math.Max((float)Width / splash.Width, (float)Height / splash.Height);
            float w = splash.Width * scale, h = splash.Height * scale;
            float x = Width - w + 60, y = Height - h + 40;
            var state = g.Save();
            using var attrs = new System.Drawing.Imaging.ImageAttributes();
            var cm = new System.Drawing.Imaging.ColorMatrix { Matrix33 = 0.16f };
            attrs.SetColorMatrix(cm);
            g.DrawImage(splash, new Rectangle((int)x, (int)y, (int)w, (int)h), 0, 0, splash.Width, splash.Height, GraphicsUnit.Pixel, attrs);
            g.Restore(state);
        }

        Theme.Glow(g, new PointF(Width * 0.78f, -40), 420, Theme.Accent, 46);
        Theme.Glow(g, new PointF(Width * 0.2f, Height + 80), 380, Theme.Accent2, 22);

        // 顶栏底线
        using (var pen = new Pen(Color.FromArgb(60, Theme.Line)))
            g.DrawLine(pen, 244, 51, Width, 51);

        // 主体描边
        using (var pen = new Pen(Color.FromArgb(140, Theme.Line)))
            g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);

        // 状态栏
        using (var br = new SolidBrush(Color.FromArgb(120, 0, 0, 0)))
            g.FillRectangle(br, 244, Height - 30, Width - 244, 30);
        // v1.32.4：长日志按可用宽度截断，不再压住右下角的版本号
        string st = _statusText ?? "";
        float avail = Math.Max(80, Width - 258 - 320);
        var f8 = Theme.Font(8.5f);
        if (g.MeasureString(st, f8).Width > avail)
        {
            int n = st.Length;
            while (n > 0 && g.MeasureString(st.Substring(0, n) + "…", f8).Width > avail) n -= 2;
            st = n > 0 ? st.Substring(0, n) + "…" : "";
        }
        Theme.DrawText(g, st, f8, Theme.Mute, new RectangleF(258, Height - 30, avail, 30));
        Theme.DrawText(g, LeiMeng.Core.I18n.F("GTA6 蕾萌启动器  v{0}", (AppPaths.LauncherVersion)), Theme.Font(8.5f), Theme.Mute,
            new RectangleF(Width - 300, Height - 30, 286, 30), StringAlignment.Far);

        base.OnPaint(e);
    }

    protected override void WndProc(ref Message m)
    {
        const int WM_NCHITTEST = 0x84, HTCAPTION = 2;
        if (m.Msg == WM_NCHITTEST)
        {
            var pos = PointToClient(new Point((short)(m.LParam.ToInt64() & 0xFFFF), (short)((m.LParam.ToInt64() >> 16) & 0xFFFF)));
            bool overChrome = pos.Y < 52 && !(pos.X > ClientSize.Width - 152 && pos.Y < 40);
            if (overChrome) { m.Result = (IntPtr)HTCAPTION; return; }
        }
        base.WndProc(ref m);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        ShowPage(_startPage >= 0 ? _startPage : Math.Clamp(Config.LastPage, 0, 6));
    }
}

internal sealed class CapButton : Control
{
    public enum Kind { Min, Max, Close }
    private readonly Kind _kind;
    private bool _hover;

    public CapButton(Kind kind)
    {
        _kind = kind;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer, true);
        SetStyle(ControlStyles.Selectable, false);
        Size = new Size(46, 30);
        BackColor = Color.Transparent;
        Cursor = Cursors.Hand;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { UiSound.Click(); base.OnMouseDown(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Quality(g);
        if (_hover)
        {
            var c = _kind == Kind.Close ? Color.FromArgb(110, 251, 113, 133) : Color.FromArgb(40, 255, 255, 255);
            Theme.FillRound(g, new RectangleF(0, 0, Width, Height), 8, c);
        }
        var color = _kind == Kind.Close && _hover ? Color.White : Theme.Dim;
        using var pen = new Pen(color, 1.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        float cx = Width / 2f, cy = Height / 2f;
        switch (_kind)
        {
            case Kind.Min:
                g.DrawLine(pen, cx - 6, cy, cx + 6, cy);
                break;
            case Kind.Max:
                g.DrawRectangle(pen, cx - 6, cy - 6, 12, 12);
                break;
            default:
                g.DrawLine(pen, cx - 5, cy - 5, cx + 5, cy + 5);
                g.DrawLine(pen, cx + 5, cy - 5, cx - 5, cy + 5);
                break;
        }
    }
}

internal sealed class Sidebar : Control
{
    private readonly MainForm _form;
    private readonly List<UiTag> _tags = new();

    public Sidebar(MainForm form)
    {
        _form = form;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.SupportsTransparentBackColor |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        DoubleBuffered = true;
    }

    public void LayoutItems(List<NavItem> navs)
    {
        int y = 168;
        foreach (var n in navs)
        {
            n.SetBounds(0, y, Width, 44);
            y += 48;
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Quality(g);
        using (var br = new LinearGradientBrush(new Rectangle(0, 0, Width, Height),
                   Color.FromArgb(26, 16, 40), Color.FromArgb(11, 7, 17), 90f))
            g.FillRectangle(br, ClientRectangle);

        using (var pen = new Pen(Color.FromArgb(90, Theme.Line)))
            g.DrawLine(pen, Width - 1, 0, Width - 1, Height);

        Theme.Glow(g, new PointF(Width * 0.35f, 70), 160, Theme.Accent, 40);

        // Logo
        int lx = 24, ly = 26, lsz = 56;
        var lr = new RectangleF(lx, ly, lsz, lsz);
        if (Theme.Logo is { } logo)
        {
            var state = g.Save();
            using var path = Theme.Round(lr, 16);
            g.SetClip(path);
            g.DrawImage(logo, lr);
            g.Restore(state);
            Theme.StrokeRound(g, lr, 16, Color.FromArgb(120, Theme.Accent));
        }

        // v1.12.0：中文标题与英文副标题统一居中在 logo 右侧那块宽度里，原来三行各用不同 x/宽度，看起来是歪的
        float tx = lx + lsz + 14;
        float tw = Math.Max(80, Width - tx - 6);
        Theme.DrawText(g, "GTA6", Theme.Font(9f, true), Theme.Accent3, new RectangleF(tx, ly + 2, tw, 18), StringAlignment.Center);
        Theme.DrawText(g, "蕾萌启动器", Theme.Font(12f, true), Theme.Text, new RectangleF(tx, ly + 19, tw, 26), StringAlignment.Center);
        Theme.DrawText(g, "LEIMENG LAUNCHER", Theme.Font(5.2f, true), Theme.Mute, new RectangleF(tx, ly + 47, tw, 13), StringAlignment.Center);

        // 分隔
        using (var pen = new Pen(Color.FromArgb(70, Theme.Line)))
            g.DrawLine(pen, 20, 118, Width - 20, 118);

        Theme.DrawText(g, "导航", Theme.Font(8f, true), Theme.Mute, new RectangleF(26, 128, 120, 18));

        // v1.34.10（用户 m38816）：这块原来是「每层一行：已连接 / 缺失」，玩家看着一堆缺失像没装好。
        // 改成「内置修改器已连接」—— 只列真的装了内置修改器（Kerosene / Menyoo）的层，没装的不显示。
        var cfg = _form.Config;
        var ker = new KeroseneTool();
        var men = new MenyooTool();
        var kerT = ker.Targets(cfg);
        var menT = men.Targets(cfg);
        var onRows = new List<string>();
        foreach (var t in kerT)
        {
            var mt = menT.FirstOrDefault(x => x.Layer == t.Layer);
            bool k = false, m = false;
            try { k = ker.IsOn(t); } catch { }
            try { m = mt != null && men.IsOn(mt); } catch { }
            if (!k && !m) continue;
            var key = k ? ker.HotkeyOf(t) : (mt != null ? men.HotkeyOf(mt) : "");
            onRows.Add(AutoBoot.Label(t.Layer) + (key.Length > 0 ? "  " + key : ""));
        }

        // v1.33.8：块高按行数算，块底固定留出 30 给版本号（原来写死 112 高、行距 15，5 层时最后一行压住版本号）
        int layerRows = 1 + Math.Max(1, onRows.Count);
        int blockH = 76 + layerRows * 14 + 8;
        int by = Height - 30 - blockH;
        Theme.FillRound(g, new RectangleF(16, by, Width - 32, blockH), 12, Color.FromArgb(120, 26, 18, 38));
        Theme.StrokeRound(g, new RectangleF(16.5f, by + 0.5f, Width - 33, blockH - 1), 12, Color.FromArgb(80, Theme.Line));

        var game = _form.Config.ResolvedGameDir();
        bool ok = GameLocator.LooksLikeGame(game);
        using (var dot = new SolidBrush(ok ? Theme.Ok : Theme.Warn))
            g.FillEllipse(dot, 28, by + 17, 7, 7);
        Theme.DrawText(g, ok ? "游戏目录已识别" : "游戏目录待设置", Theme.Font(8.5f, true),
            ok ? Theme.Ok : Theme.Warn, new RectangleF(42, by + 10, Width - 60, 20));
        Theme.DrawText(g, Path.GetFileName(game.TrimEnd('\\')) is { Length: > 0 } n ? n : "—",
            Theme.Font(8f), Theme.Dim, new RectangleF(28, by + 32, Width - 50, 18));

        // v1.34.10：标题 + 只列已连接的层（层名 + 菜单键），未连接的层整行不画
        Theme.DrawText(g, I18n.T("内置修改器已连接"), Theme.Font(7.8f, true), Theme.Mute,
            new RectangleF(28, by + 64, Width - 50, 14));
        if (onRows.Count == 0)
        {
            Theme.DrawText(g, I18n.T("还没有层装内置修改器"), Theme.Font(7.8f), Theme.Mute,
                new RectangleF(28, by + 80, Width - 50, 14));
        }
        else
        {
            for (int i = 0; i < onRows.Count; i++)
                Theme.DrawText(g, onRows[i], Theme.Font(7.8f), Theme.Dim,
                    new RectangleF(28, by + 80 + i * 14, Width - 50, 14));
        }

        Theme.DrawText(g, $"v{AppPaths.LauncherVersion} · " + I18n.T("本机版"), Theme.Font(7.5f), Color.FromArgb(120, Theme.Mute),
            new RectangleF(0, Height - 24, Width - 20, 16), StringAlignment.Far);
    }
}
