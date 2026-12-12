using System.Drawing.Drawing2D;
using System.Windows.Forms;
using LeiMeng.Controls;
using LeiMeng.Core;

namespace LeiMeng.Pages;

public sealed class TrainerPage : PageBase
{
    private readonly FeatureList _features = new();
    private readonly UiButton _inject, _unlockAll, _lockAll, _openPlugins, _refresh;
    private readonly System.Windows.Forms.Timer _poll;
    private string _lastKey = "";
    private readonly PluginManager _pluginMgr = new();
    private GameProcessStatus _proc = new();
    private BootPick _pick = new();
    private string _hint = "";

    public TrainerPage(MainForm host) : base(host)
    {
        Title = "内置修改器";
        Subtitle = "功能开关 · 写入 trainer.json 由插件执行 · 内置菜单按层热键（雷萌桥 LarpCity / Vodka F3 · Darner F5 · Kerosene LarpCity F5 / Vodka F4）";

        _inject = new UiButton { Text = "注入兼容层", Style = UiButton.Kind.Soft, IconKind = "download", Height = 40 };
        _inject.Click += (_, _) => InjectNow();
        _unlockAll = new UiButton { Text = "作弊码全部解锁", Style = UiButton.Kind.Soft, IconKind = "spark", Height = 30 };
        _unlockAll.Click += (_, _) =>
        {
            var (ok, msg) = CheatCodes.UnlockAll();
            if (ok) Logger.Ok(msg); else Logger.Error(msg);

            // v1.7.1：解锁后立刻注入运行中的游戏；没有插件就说清楚「游戏内不会生效」，不再假装成功
            var dlls = _pluginMgr.EnabledInjectable().Select(p => p.Path).ToList();
            var st = TrainerService.Query();
            if (ModInjector.Available)
            {
                // v1.7.2：内置菜单随启动器自带，不再要求用户往 plugins 放 dll
                _hint = "";
                Logger.Ok(LeiMeng.Core.I18n.T("[作弊码] 已写进 trainer.json · 内置菜单（雷萌桥）会在游戏内实时同步，LarpCity / Vodka 层按 F3 呼出菜单"));
                Host.SetStatus(st.Running
                    ? "作弊码已解锁 · 游戏内按 F3 打开菜单看效果（Darner 层是 F5）"
                    : "作弊码已解锁 · 游戏启动时会自动加载内置菜单");
            }
            else if (dlls.Count == 0)
            {
                _hint = "已写进 trainer.json，但没找到 plugins\\mod-sdk\\gta6-mod-sdk.dll —— 游戏内不会有任何效果";
                Logger.Warn(LeiMeng.Core.I18n.T("[作弊码] ") + _hint);
                Host.SetStatus(LeiMeng.Core.I18n.T("作弊码已解锁 · 缺内置菜单 mod-sdk，游戏内不生效"));
            }
            else if (!st.Running)
            {
                _hint = "";
                Host.SetStatus(LeiMeng.Core.I18n.F("作弊码已解锁（{0} 个插件）· 游戏启动时会自动加载", (dlls.Count)));
            }
            else
            {
                _hint = "";
                int done = 0;
                foreach (var dll in dlls)
                {
                    var (iok, imsg) = TrainerService.Inject(dll);
                    if (iok) done++; else Logger.Error(LeiMeng.Core.I18n.T("注入失败：") + imsg);
                }
                Logger.Ok(LeiMeng.Core.I18n.F("[作弊码] 解锁后自动注入：成功 {0}/{1} → PID {2}", (done), (dlls.Count), (st.Pid)));
                Host.SetStatus(done > 0
                    ? LeiMeng.Core.I18n.F("作弊码已解锁并注入 {0} 个插件（PID {1}）· 回游戏按插件热键呼出菜单", (done), (st.Pid))
                    : "作弊码已解锁，但注入失败，详见日志");
            }
            Reload();
        };
        _lockAll = new UiButton { Text = "作弊码全部关闭", Style = UiButton.Kind.Ghost, IconKind = "close", Height = 30 };
        _lockAll.Click += (_, _) =>
        {
            var (ok, msg) = CheatCodes.LockAll();
            if (ok) Logger.Ok(msg); else Logger.Error(msg);
            Host.SetStatus(msg);
            Reload();
        };
        _openPlugins = new UiButton { Text = "插件目录", Style = UiButton.Kind.Ghost, IconKind = "folder", Height = 40 };
        _openPlugins.Click += (_, _) => { PluginManager.EnsureDir(); LauncherActions.OpenFolder(PluginManager.Dir); };
        _refresh = new UiButton { Text = "刷新", Style = UiButton.Kind.Ghost, IconKind = "refresh", Height = 40 };
        _refresh.Click += (_, _) => Reload();

        // v1.13.0：按需求删掉「启动并注入」（启动游戏到「启动游戏吧」页，这里只留注入与作弊码开关）
        foreach (var b in new[] { _inject, _lockAll, _unlockAll, _openPlugins, _refresh }) Controls.Add(b);

        _features.Toggled += f =>
        {
            var map = TrainerStore.Load();
            map[f.Key] = !(map.TryGetValue(f.Key, out var v) && v);
            TrainerStore.Save(map);
            _features.SetState(map);
            Logger.Info(LeiMeng.Core.I18n.F("修改器：{0} → {1}", (f.Name), ((map[f.Key] ? LeiMeng.Core.I18n.T("开") : LeiMeng.Core.I18n.T("关")))));
            Host.SetStatus(LeiMeng.Core.I18n.F("修改器：{0} {1}（游戏内由插件生效）", (f.Name), ((map[f.Key] ? LeiMeng.Core.I18n.T("已开启") : LeiMeng.Core.I18n.T("已关闭")))));
        };
        _features.SetState(TrainerStore.Load());
        Controls.Add(_features);


        // v1.7.0：游戏可能在「启动游戏吧」里刚拉起来，这里每 2 秒自己查一次进程，不用手动刷新
        _poll = new System.Windows.Forms.Timer { Interval = 2000 };
        _poll.Tick += (_, _) => RefreshStatus();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        LayoutContent();
    }

    private void LayoutContent()
    {
        if (Width < 500) return;
        int w = Width - Pad * 2;
        // v1.29.4：五个按钮按顺序排成一排（原来主按钮靠右、两个作弊码按钮单独占第二行）
        int rowY = ContentTop + 70;
        int rowX = Pad;
        foreach (var b in new[] { _inject, _openPlugins, _refresh, _unlockAll, _lockAll })
        {
            b.Height = 40;
            b.MinWidth = 96;
            b.SyncWidth();
            b.SetBounds(rowX, rowY, b.Width, 40);
            rowX += b.Width + 8;
        }

        int top = ContentTop + 175;
        int listH = Math.Max(200, Height - top - 46);
        // v1.13.0：右栏「内置菜单插件」已删，功能开关独占整行（原来只占 60% 宽）
        _features.SetBounds(Pad, top, w, listH);
    }

    public override void OnShown()
    {
        LayoutContent();
        Reload();
        _poll.Start();
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (Visible) { RefreshStatus(); _poll.Start(); }
        else _poll.Stop();
    }

    /// <summary>只查进程并重绘状态条，不动列表（Timer 每 2 秒调一次）。</summary>
    /// <summary>v1.7.2：内置菜单（mod-sdk + 雷萌桥）状态，取代原来只数 plugins 目录的「插件 n 个」。</summary>
    private static string ModStatus => ModInjector.Available
        ? "内置菜单按层启用（Darner 层 F5）· 雷萌桥 " + CheatCodes.UnlockedCount() + " 项同步"
        : "缺内置菜单 mod-sdk";

    private void RefreshStatus()
    {
        var st = TrainerService.Query();
        string key = st.Running ? "run|" + st.Pid + "|" + st.Layer : "idle";
        bool changed = key != _lastKey;
        _proc = st;
        if (!changed) return;
        _lastKey = key;
        Invalidate();
        Host.SetStatus(st.Running
            ? "修改器已运行 · " + st.Layer + " · " + st.Name + ".exe · PID " + st.Pid + " · " + ModStatus
            : "修改器未运行 · 在「启动游戏吧」点启动游戏后这里会自动变绿");
    }

    public void Reload()
    {
        _proc = TrainerService.Query();
        _pick = AutoBoot.Pick(Host.Config);
        _features.SetState(TrainerStore.Load());
        _features.Invalidate();
        Invalidate();
        _lastKey = _proc.Running ? "run|" + _proc.Pid + "|" + _proc.Layer : "idle";
        Host.SetStatus(_proc.Running
            ? LeiMeng.Core.I18n.F("修改器已运行 · {0} · {1}.exe · PID {2} · {3}", (_proc.Layer), (_proc.Name), (_proc.Pid), (ModStatus))
            : "修改器未运行 · 在「启动游戏吧」点启动游戏后这里会自动变绿");
    }

    // v1.8.5：不管成功还是失败，都弹一个结论框（用户要求「点完要提示注入是否成功」）
    // v1.29.0：按钮改名「注入兼容层」，点击先选层 —— larp 是进程内加载（装进 mods），Darner 是运行时注入。
    private void InjectNow() => ShowLayerMenu();

    private void ShowLayerMenu()
    {
        var st = TrainerService.Query();
        var menu = new ContextMenuStrip { BackColor = Theme.Panel, ForeColor = Theme.Text, ShowImageMargin = false };
        void Add(string layer, string text)
        {
            var it = new ToolStripMenuItem(text) { ForeColor = Theme.Text };
            it.Click += (_, _) => InjectInto(layer);
            if (string.Equals(st.Layer, layer, StringComparison.OrdinalIgnoreCase))
                it.Font = new Font(it.Font, FontStyle.Bold);
            menu.Items.Add(it);
        }
        Add("larp", LeiMeng.Core.I18n.T("LarpCity · 装进 mods\\ 目录（启动器每次起 LarpCity 都会装好 · 进世界按 F3，菜单画在游戏画面里）"));
        Add("vodka", LeiMeng.Core.I18n.T("vodka · 装进 mods\\ 目录（进世界按 F3 —— 菜单在独立小窗（Vodka 层不 hook D3D12，否则设备移除闪退）；Kerosene 是 F4）"));
        Add("Darner", LeiMeng.Core.I18n.T("Darner · 注入正在运行的 darner.exe"));
        // v1.31.0：用户自己加的层 —— 有 mods\ 加载器的按 larp 的方式装进去
        foreach (var l in LayerStore.All()) Add(l.Name, LeiMeng.Core.I18n.F("{0} · 装进 mods\\ 目录（原生启动后按 F5）", (l.Name)));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(new ToolStripMenuItem(LeiMeng.Core.I18n.T("Foxhound / ReVIctory：不支持，注入会让游戏闪退")) { Enabled = false });
        menu.Show(_inject, new Point(0, _inject.Height + 4));
    }

    private void InjectInto(string layer)
    {
        var cfg = Host.Config;
        var st = TrainerService.Query();
        if (!st.Running)
        {
            ReportInject(false, "游戏没在运行，没法注入", "先点「启动游戏」把游戏开起来，再回来点这个按钮。");
            return;
        }

        // larp 自带 mods\ 的 DLL 加载器，不需要注入进程 —— 把宿主与桥接拷进 mods 即可，
        // 下一局原生启动时 larp 自己加载，进世界按 F5 出菜单。
        if (string.Equals(layer, "larp", StringComparison.OrdinalIgnoreCase))
        {
            var (lok, lmsg) = ModInjector.DeployToLarp(cfg.LarpDir);
            if (lok) { cfg.LarpTrainer = true; cfg.Save(); }
            Reload();
            ReportInject(lok,
                lok ? "已把蕾萌修改器装进 " + Path.Combine(cfg.LarpDir, "mods") : "装进 LarpCity 失败",
                lok ? "LarpCity 在启动时加载 mods 里的 DLL —— 这一局已经在跑的话，要先退出 LarpCity 再点「原生启动 LarpCity」，之后进世界按 F3 呼出菜单。" + "\n" +
                      "启动器每次起 LarpCity 都会自动把宿主装好（「装蕾萌修改器」开关已删）。" : lmsg);
            return;
        }

        // v1.33.12：vodka 和 larp 一个路子 —— vodka.exe 启动时自己加载它旁边的 mods\，
        // 不用注入进程，也不像 larp 那样需要 xinput 转发。
        if (string.Equals(layer, "vodka", StringComparison.OrdinalIgnoreCase))
        {
            var (vok, vmsg) = ModInjector.DeployToLarp(cfg.VodkaDir);
            Reload();
            ReportInject(vok,
                vok ? "已把蕾萌修改器装进 " + Path.Combine(cfg.VodkaDir, "mods") : "装进 vodka 失败",
                vok ? "vodka 在启动时加载 mods 里的 DLL —— 这一局已经在跑的话，要先退出 vodka 再点「启动 vodka」，之后进世界按 F4 呼出菜单（Vodka 层的雷萌桥是 F4，Kerosene 是 F3）。" : vmsg);
            return;
        }

        // v1.31.0：自定义层 —— 跟 larp 一样往它的 mods\ 目录里放宿主，下一局原生启动时自己加载
        var custom = LayerStore.Find(layer);
        if (custom != null)
        {
            var (cok, cmsg) = ModInjector.DeployToLarp(custom.InstallDir);
            Reload();
            ReportInject(cok,
                cok ? LeiMeng.Core.I18n.F("已把蕾萌修改器装进 {0}", (Path.Combine(custom.InstallDir, "mods"))) : LeiMeng.Core.I18n.F("{0} 装修改器失败", (layer)),
                cok ? LeiMeng.Core.I18n.F("{0} 原生启动时会加载 mods 里的 DLL —— 这一局已经在跑就先退出再启动，进世界按 F5。\n这层如果自己没有 mods 加载器，F5 不会出来。", (layer)) : cmsg);
            return;
        }

        var dlls = _pluginMgr.EnabledInjectable().Select(p => p.Path).ToList();
        bool bundled = false;
        if (dlls.Count == 0)
        {
            dlls = BundledMenus();
            bundled = dlls.Count > 0;
        }
        if (dlls.Count == 0)
        {
            ReportInject(false, LeiMeng.Core.I18n.T("没有可注入的插件"),
                LeiMeng.Core.I18n.T("plugins 目录里没有 *.dll / *.asi，也没找到自带的内置菜单（plugins\\mod-sdk）。"));
            return;
        }

        // v1.8.6：Foxhound / ReVIctory 层不注入（宿主 hook D3D12，首帧就设备移除 0x887A0004）。
        if (!string.Equals(layer, "Darner", StringComparison.OrdinalIgnoreCase))
        {
            ModInjector.DisarmForFoxhound(layer);
            ReportInject(false, layer + " 层不能注入内置菜单（会让游戏闪退）",
                "原因：gta6-mod-sdk 宿主会 hook D3D12，而 " + layer + " 层自己也在 hook 同一套接口，首帧就设备移除（0x887A0004）。" + "\n" +
                "要用 F3 菜单：把启动方式切到 LarpCity（mods 加载，不用注入）或 Darner（运行时注入）。" + "\n" +
                "（这次已把宿主在 mods 里暂存成 .off，游戏本身不受影响。）");
            return;
        }
        ModInjector.Configure(cfg.DarnerHome);
        ModInjector.Deploy(false);

        int okCount = 0;
        var oks = new List<string>();
        var fails = new List<string>();
        foreach (var dll in dlls)
        {
            var (ok, msg) = TrainerService.InjectInto(st.Pid, dll);
            if (ok) { okCount++; oks.Add(msg); Logger.Ok(msg); } else { fails.Add(msg); Logger.Error(msg); }
        }

        // v1.8.6：注入成功就把作弊码真的写进 trainer.json —— 顶部「作弊码 x/N」才会动，
        // 之前只改内存状态不落盘、也不刷新，用户看到的永远是 0/N。
        bool unlockedNow = false;
        if (fails.Count == 0 && !CheatCodes.IsUnlocked())
        {
            var (uok, umsg) = CheatCodes.UnlockAll();
            unlockedNow = uok;
            if (uok) Logger.Ok(LeiMeng.Core.I18n.T("[注入] ") + umsg); else Logger.Warn(LeiMeng.Core.I18n.T("[注入] ") + umsg);
        }
        Reload();

        string summary = fails.Count == 0
            ? LeiMeng.Core.I18n.F("注入成功 · {0}/{1} 个插件 → {2} · {3}.exe（PID {4}）", (okCount), (dlls.Count), (st.Layer), (st.Name), (st.Pid))
            : LeiMeng.Core.I18n.F("注入完成 · 成功 {0} 个，失败 {1} 个", (okCount), (fails.Count));
        var detail = new List<string>();
        if (bundled) detail.Add("这次用的是随启动器自带的内置菜单（plugins\\mod-sdk），插件列表里没开任何一项。");
        detail.AddRange(fails.Count > 0 ? fails : oks);
        if (fails.Count == 0)
        {
            detail.Add("菜单模式：原生 overlay（Darner 层）。回游戏后按 F5 显示或隐藏菜单。");
            detail.Add("菜单文字是英文：宿主的 Dear ImGui 用内置点阵字体、不含中文字形，写中文会显示成问号。");
            detail.Add("菜单里实际有：上帝模式 / 无限弹药 / 通缉 / 加钱 / 传送到航点 / 刷载具 —— 没有「跳过章节」这类进度功能。");
        }
        if (unlockedNow)
            detail.Add(LeiMeng.Core.I18n.F("并把 {0} 条作弊码 + {1} 项功能开关写进了 trainer.json，顶部计数会变成 {2}/{3}。", (CheatCodes.All.Length), (TrainerFeatures.All.Length), (CheatCodes.All.Length), (CheatCodes.All.Length)));
        ReportInject(fails.Count == 0, summary, string.Join("\n", detail));
    }

    /// <summary>自带的内置菜单：mod-sdk 加载器排最前，其余菜单按文件名。</summary>
    private static List<string> BundledMenus()
    {
        var list = new List<string>();
        try
        {
            var dir = Path.Combine(PluginManager.Dir, "mod-sdk");
            if (!Directory.Exists(dir)) return list;
            var files = Directory.GetFiles(dir, "*.dll")
                .OrderBy(f => Path.GetFileName(f).StartsWith("gta6-mod-sdk", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                .ThenBy(f => Path.GetFileName(f));
            list.AddRange(files);
        }
        catch { }
        return list;
    }

    private void ReportInject(bool ok, string summary, string detail)
    {
        if (ok) Logger.Ok(LeiMeng.Core.I18n.T("[注入] ") + summary); else Logger.Warn(LeiMeng.Core.I18n.T("[注入] ") + summary);
        Host.SetStatus(summary);
        MessageBox.Show(this,
            (ok ? LeiMeng.Core.I18n.T("✅ 注入成功\n\n") : LeiMeng.Core.I18n.T("⚠️ 注入没有成功\n\n")) + summary + (detail.Length > 0 ? "\n\n" + detail : ""),
            LeiMeng.Core.I18n.T("注入结果"), MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        Theme.Quality(g);
        int w = Width - Pad * 2;

        // 顶部状态条
        var bar = new RectangleF(Pad, ContentTop, w, 58);
        Theme.FillRound(g, bar, 12, Theme.Panel);
        Theme.StrokeRound(g, bar, 12, Theme.LineSoft);

        bool on = _proc.Running;
        using (var dot = new SolidBrush(on ? Theme.Ok : Theme.Warn))
            g.FillEllipse(dot, bar.X + 16, bar.Y + 15, 8, 8);
        string stateText = on ? LeiMeng.Core.I18n.F("修改器已运行 · {0} · {1}.exe · PID {2}", (_proc.Layer), (_proc.Name), (_proc.Pid)) : "修改器未运行";
        Theme.DrawText(g, stateText, Theme.Font(9.5f, true), on ? Theme.Ok : Theme.Warn,
            new RectangleF(bar.X + 32, bar.Y + 9, 520, 22));

        // v1.32.1：插值句走 I18n.F（键里用 {0}/{1}，英文按语序重排）
        string meta = on
            ? LeiMeng.Core.I18n.F("基址 {0} · 模块 {1} · 自动启动层：{2}", _proc.Base, _proc.Modules, _pick.Title)
            : LeiMeng.Core.I18n.F("自动启动层：{0}", _pick.Title);
        Theme.DrawText(g, meta, Theme.Font(8.5f), Theme.Mute, new RectangleF(bar.X + 32, bar.Y + 32, bar.Width - 48, 18));

        // 两列标题
        int top = ContentTop + 175;
        int featW = _features.Width;
        // v1.32.1：标题宽度按译文实测，右侧说明跟着挪 —— 否则英文标题会压在说明上
        var featFont = Theme.Font(10.5f, true);
        string featLabel = LeiMeng.Core.I18n.T("功能开关");
        int featLabelW = TextRenderer.MeasureText(featLabel, featFont).Width;
        Theme.DrawText(g, featLabel, featFont, Theme.Text, new RectangleF(Pad + 4, top - 30, featLabelW + 10, 24));
        Theme.DrawText(g, "写入 trainer.json，由插件执行", Theme.Font(8.5f), Theme.Mute,
            new RectangleF(Pad + 4 + featLabelW + 14, top - 28, Math.Max(120, featW - featLabelW - 40), 22));
        Theme.DrawText(g, LeiMeng.Core.I18n.F("作弊码 {0}/{1} 已解锁", CheatCodes.UnlockedCount(), CheatCodes.All.Length),
            Theme.Font(8.5f), CheatCodes.IsUnlocked() ? Theme.Ok : Theme.Mute,
            new RectangleF(bar.X + bar.Width - 340, bar.Y + 19, 322, 20), StringAlignment.Far);  // v1.32.1：英文 "Cheat codes 0/21 unlocked" 比中文长，232 会截断

        if (_hint.Length > 0)
            Theme.DrawText(g, _hint, Theme.Font(8.5f), Theme.Err, new RectangleF(Pad, ContentTop + 114, w, 20));

        // 底部提示
        Theme.DrawText(g,
            LeiMeng.Core.I18n.T("「注入兼容层」下拉可选：LarpCity / Vodka（把宿主装进各自 mods 目录，下一局原生启动后按 F3）/ Darner（注入正在运行的 darner.exe）· Foxhound 与 ReVIctory 注入会让 D3D12 设备移除、游戏闪退，这两层直接拒绝"),
            Theme.Font(8.5f), Theme.Mute, new RectangleF(Pad, Height - 26, w, 20));
    }
}

/// <summary>功能开关列表（自绘 + 滚动）。</summary>
internal sealed class FeatureList : ScrollableControl
{
    private readonly Dictionary<string, bool> _state = new();
    private int _hover = -1;
    private const int RowH = 46;

    public event Action<TrainerFeature>? Toggled;

    public FeatureList()
    {
        AutoScroll = true;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Bg;
        AutoScrollMinSize = new Size(0, TrainerFeatures.All.Length * RowH + 8);
    }

    public void SetState(Dictionary<string, bool> map)
    {
        _state.Clear();
        foreach (var kv in map) _state[kv.Key] = kv.Value;
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int idx = (e.Y - AutoScrollPosition.Y) / RowH;
        if (idx != _hover) { _hover = idx; Invalidate(); }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hover = -1;
        Invalidate();
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        int idx = (e.Y - AutoScrollPosition.Y) / RowH;
        if (idx >= 0 && idx < TrainerFeatures.All.Length) { UiSound.Click(); Toggled?.Invoke(TrainerFeatures.All[idx]); }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Quality(g);
        g.Clear(Theme.Bg);
        int oy = AutoScrollPosition.Y;
        int w = ClientSize.Width - 8;

        for (int i = 0; i < TrainerFeatures.All.Length; i++)
        {
            var f = TrainerFeatures.All[i];
            int y = oy + i * RowH;
            if (y + RowH < 0 || y > ClientSize.Height) continue;

            var r = new RectangleF(0, y + 2, w, RowH - 6);
            bool on = _state.TryGetValue(f.Key, out var v) && v;
            bool hover = i == _hover;

            Theme.FillRound(g, r, 10, on ? Color.FromArgb(46, 40, 18, 60) : hover ? Theme.Panel : Color.FromArgb(120, 22, 15, 32));
            Theme.StrokeRound(g, r, 10, on ? Color.FromArgb(140, Theme.Accent) : Theme.LineSoft);

            Theme.DrawText(g, f.Name, Theme.Font(9.5f, true), on ? Theme.Text : Theme.Dim,
                new RectangleF(r.X + 16, r.Y + 6, r.Width - 96, 20));
            Theme.DrawText(g, f.Desc, Theme.Font(8f), Theme.Mute, new RectangleF(r.X + 16, r.Y + 24, r.Width - 96, 18));

            // 胶囊开关
            var sw = new RectangleF(r.Right - 56, r.Y + (r.Height - 22) / 2f, 40, 22);
            Theme.FillRound(g, sw, 11, on ? Theme.Accent : Theme.PanelHover);
            float kx = on ? sw.Right - 19 : sw.X + 2;
            using (var kb = new SolidBrush(Color.White))
                g.FillEllipse(kb, kx, sw.Y + 2, 18, 18);
        }
    }
}

/// <summary>插件卡片列表（自绘 + 滚动，点击右侧开关启用）。</summary>
internal sealed class PluginList : ScrollableControl
{
    private readonly List<PluginInfo> _items = new();
    private int _hover = -1;
    private const int CardH = 92;

    public event Action<PluginInfo>? Toggled;
    public int Count => _items.Count;

    public PluginList()
    {
        AutoScroll = true;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.SupportsTransparentBackColor | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Bg;
    }

    public void SetItems(IReadOnlyList<PluginInfo> items)
    {
        _items.Clear();
        _items.AddRange(items);
        AutoScrollMinSize = new Size(0, Math.Max(0, _items.Count * (CardH + 10) + 8));
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int idx = (e.Y - AutoScrollPosition.Y) / (CardH + 10);
        if (idx != _hover) { _hover = idx; Invalidate(); }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hover = -1;
        Invalidate();
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        int idx = (e.Y - AutoScrollPosition.Y) / (CardH + 10);
        if (idx >= 0 && idx < _items.Count) { UiSound.Click(); Toggled?.Invoke(_items[idx]); }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Quality(g);
        g.Clear(Theme.Bg);
        int oy = AutoScrollPosition.Y;
        int w = ClientSize.Width - 8;

        if (_items.Count == 0)
        {
            var r = new RectangleF(0, 4, w, 96);
            Theme.FillRound(g, r, 12, Theme.Panel);
            Theme.StrokeRound(g, r, 12, Theme.LineSoft);
            Theme.Glyph(g, new RectangleF(r.X + 20, r.Y + 32, 30, 30), "box", Theme.Mute);
            Theme.DrawText(g, "内置菜单已随启动器自带：gta6-mod-sdk + 雷萌桥 + Cheat Menu",
                Theme.Font(9f), Theme.Dim, new RectangleF(r.X + 62, r.Y + 22, r.Width - 90, 22));
            Theme.DrawText(g, "启动游戏时自动注入 · 游戏内按 F5 呼出菜单",
                Theme.Font(9f), Theme.Mute, new RectangleF(r.X + 62, r.Y + 46, r.Width - 90, 22));
            return;
        }

        for (int i = 0; i < _items.Count; i++)
        {
            var p = _items[i];
            int y = oy + i * (CardH + 10);
            if (y + CardH < 0 || y > ClientSize.Height) continue;
            var r = new RectangleF(0, y + 2, w, CardH - 4);
            bool hover = i == _hover;

            Theme.FillRound(g, r, 12, hover ? Theme.PanelHover : Theme.Panel);
            Theme.StrokeRound(g, r, 12, p.Enabled ? Color.FromArgb(150, Theme.Accent) : Theme.LineSoft);

            var icon = new RectangleF(r.X + 14, r.Y + 14, 38, 38);
            Theme.FillRound(g, icon, 10, Theme.PanelHover);
            Theme.Glyph(g, RectangleF.Inflate(icon, -10, -10), "spark", p.Enabled ? Theme.Accent : Theme.Mute);

            Theme.DrawText(g, p.Name, Theme.Font(10f, true), Theme.Text, new RectangleF(r.X + 62, r.Y + 12, r.Width - 130, 22));
            Theme.DrawText(g, p.SubLine, Theme.Font(8f), Theme.Mute, new RectangleF(r.X + 62, r.Y + 34, r.Width - 130, 18));
            string desc = p.Desc.Length > 0 ? p.Desc : "未提供说明（可放同名 .json 写 name/version/author/description）";
            Theme.DrawText(g, desc, Theme.Font(8f), Theme.Dim, new RectangleF(r.X + 62, r.Y + 54, r.Width - 130, 18));

            var sw = new RectangleF(r.Right - 56, r.Y + (r.Height - 22) / 2f, 40, 22);
            Theme.FillRound(g, sw, 11, p.Enabled ? Theme.Accent : Theme.PanelHover);
            float kx = p.Enabled ? sw.Right - 19 : sw.X + 2;
            using (var kb = new SolidBrush(Color.White))
                g.FillEllipse(kb, kx, sw.Y + 2, 18, 18);
        }
    }
}
