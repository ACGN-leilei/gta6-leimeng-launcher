using LeiMeng.Controls;
using LeiMeng.Core;

namespace LeiMeng.Pages;

/// <summary>v1.33.12：Vodka 层（skuza-oss/vodka —— Larp 的 skuza 分支，自带 Tauri 启动器与 9 项运行时校验）。
/// v1.33.8：按用户 m33056 第 7 条，页内只留「启动 Vodka / 启动器窗口 / 保存参数 / 程序目录 / 数据目录」，
/// 中间那个来路不明的开关、PC 设置 / 运行时 / 启动器设置 / 同步按键 / 打开 bindings.ini 全部删掉；
/// 键位在打开页面时静默同步一次，不再单独给按钮。</summary>
public sealed class VodkaPage : PageBase
{
    private readonly UiTextBox _preview, _status;
    private readonly UiButton _launch, _launcher, _save, _openDir, _openHome, _intro, _f10;

    public VodkaPage(MainForm host) : base(host)
    {
        Title = "Vodka";
        Subtitle = "Larp 的 skuza 分支 · run --execute · 键位直接复用 Larp（bindings.ini 由 controls.ini 生成）";

        _preview = new UiTextBox { Height = 44 };
        _preview.Inner.ReadOnly = true;
        _preview.Inner.Font = Theme.Mono(8.6f);
        Controls.Add(_preview);

        _status = new UiTextBox { Height = 96 };
        _status.Inner.ReadOnly = true;
        _status.Inner.Multiline = true;
        _status.Inner.ScrollBars = ScrollBars.Vertical;
        _status.Inner.Font = Theme.Mono(8.2f);
        Controls.Add(_status);

        _launch = new UiButton { Text = "启动 Vodka", Style = UiButton.Kind.Primary, IconKind = "play", Height = 44 };
        _launch.Click += (_, _) => Launch();
        _launcher = new UiButton { Text = "启动器窗口", Style = UiButton.Kind.Ghost, IconKind = "spark", Height = 44 };
        _launcher.Click += (_, _) => OpenLauncher();
        _save = new UiButton { Text = "保存参数", Style = UiButton.Kind.Ghost, IconKind = "check", Height = 44 };
        _save.Click += (_, _) => SaveAll(true);
        // v1.33.8（用户 m34287）：跳过开场动画必须由启动器把 -skipToIIS 传给游戏（放在 -- 之后），
        // vodka 启动器里勾了不顶用 —— 我们走的是命令行 run，不读它的界面设置。
        _intro = new UiButton { Text = "开场动画", Style = UiButton.Kind.Ghost, Height = 44 };
        _intro.Click += (_, _) => ToggleIntro();
        _openDir = new UiButton { Text = "程序目录", Style = UiButton.Kind.Ghost, IconKind = "folder", Height = 44 };
        _openDir.Click += (_, _) => LauncherActions.OpenFolder(Host.Config.VodkaDir);
        _openHome = new UiButton { Text = "数据目录", Style = UiButton.Kind.Ghost, IconKind = "folder", Height = 44 };
        _openHome.Click += (_, _) => LauncherActions.OpenFolder(Host.Config.VodkaHome);
        // v1.34.4（用户 m37232）：F10 面板是模拟器自带的英文界面，overlay 字体只带英文字形（改成中文会画成方框），
        // 改字这条路走不通，就把面板里每一项的中文名与说明列出来对照。
        _f10 = new UiButton { Text = "F10 设置中文对照", Style = UiButton.Kind.Ghost, IconKind = "spark", Height = 44 };
        _f10.Click += (_, _) => ShowSettingsDoc();
        foreach (var b in new[] { _launch, _launcher, _save, _intro, _openDir, _openHome, _f10 }) Controls.Add(b);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        LayoutContent();
        Invalidate();
    }

    private void LayoutContent()
    {
        if (Width < 400) return;
        int y = ContentTop + 6;
        _preview.SetBounds(Pad, y, Width - Pad * 2, 44);
        y += 44 + 12;

        int bx = Pad;
        foreach (var btn in new[] { _launch, _launcher, _save, _intro, _openDir, _openHome, _f10 })
        {
            btn.MinWidth = 110;
            btn.SyncWidth();
            if (bx + btn.Width > Width - Pad) { bx = Pad; y += 52; }
            btn.SetBounds(bx, y, btn.Width, 44);
            bx += btn.Width + 10;
        }
        y += 52 + 10;
        _status.SetBounds(Pad, y, Width - Pad * 2, Math.Min(120, Math.Max(96, Height - y - 16)));
    }

    public override void OnShown()
    {
        LayoutContent();
        UpdatePreview();
        RefreshStatus();
        SyncKeys();
        if (!File.Exists(LauncherActions.VodkaExe(Host.Config)))
            Logger.Warn(LeiMeng.Core.I18n.T("没找到 vodka.exe：") + LauncherActions.VodkaExe(Host.Config));
    }

    /// <summary>v1.33.8：读 Vodka 的运行时校验记录，压成三行显示。</summary>
    private void RefreshStatus()
    {
        var cfg = Host.Config;
        var p = Path.Combine(string.IsNullOrWhiteSpace(cfg.VodkaDir) ? cfg.VodkaHome : cfg.VodkaDir, "RTXMFG-Universal.status.json");
        if (!File.Exists(p))
        {
            _status.Text = LeiMeng.Core.I18n.T("还没有运行时校验记录。进一次游戏，Vodka 会在程序目录写 RTXMFG-Universal.status.json，这里就会显示钩子 / 兼容层 / Streamline 的结果。");
            return;
        }
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(p));
            var r = doc.RootElement;
            string S(string k) => r.TryGetProperty(k, out var v)
                ? (v.ValueKind == System.Text.Json.JsonValueKind.True ? "开"
                   : v.ValueKind == System.Text.Json.JsonValueKind.False ? "关"
                   : v.ToString())
                : "—";
            string when = File.GetLastWriteTime(p).ToString("MM-dd HH:mm");
            _status.Text =
                LeiMeng.Core.I18n.F("运行时校验 · {0} 写入：注入钩子 {1} · NVIDIA 兼容 {2} · 桥接 {3} · Streamline {4}.{5}.{6}",
                    when, S("liveHookInstalled"), S("nvidiaCompatibilityResolved"), S("bridgeReady"),
                    S("streamlineHostVersionMajor"), S("streamlineHostVersionMinor"), S("streamlineHostVersionBuild"))
                + "\r\n" + LeiMeng.Core.I18n.F("清单条目 {0} 条 · 路线 {1} · 原生倍率上限 {2}", S("nvidiaCompatibilityManifestEntries"), S("route"), S("wrapperNativeMaximumMultiplier"))
                + "\r\n" + LeiMeng.Core.I18n.T("画质、帧生成、DLSS / FSR / XeSS 的细项在 Vodka 自己的启动器窗口里改（点「启动器窗口」）。");
        }
        catch (Exception ex)
        {
            _status.Text = LeiMeng.Core.I18n.T("读状态文件失败：") + ex.Message;
        }
    }

    private void SaveAll(bool loud)
    {
        Host.Config.Save();
        if (loud) { Logger.Ok(LeiMeng.Core.I18n.T("Vodka 参数已保存")); Host.SetStatus(LeiMeng.Core.I18n.T("Vodka 参数已保存")); }
        UpdatePreview();
    }

    private void UpdatePreview()
    {
        var cfg = Host.Config;
        var parts = new List<string> { "vodka.exe", "run", "\"<游戏目录>\\" + AppPaths.GameExeName + "\"", "--execute" };
        if (cfg.VodkaSeriesS) { parts.Add("--console"); parts.Add("series-s"); }
        if (!cfg.LarpIntro) { parts.Add("--"); parts.Add("-skipToIIS"); }
        _preview.Text = string.Join(" ", parts) + "   ·   " + cfg.VodkaDir;
        _intro.Style = cfg.LarpIntro ? UiButton.Kind.Primary : UiButton.Kind.Ghost;
        _intro.Text = cfg.LarpIntro ? LeiMeng.Core.I18n.T("开场：保留") : LeiMeng.Core.I18n.T("开场：跳过");
    }

    /// <summary>v1.33.8：开场动画开关（与「启动游戏吧」的「开场」按钮共用 LarpIntro，两层一致）。</summary>
    private void ToggleIntro()
    {
        Host.Config.LarpIntro = !Host.Config.LarpIntro;
        Host.Config.Save();
        UpdatePreview();
        var msg = Host.Config.LarpIntro
            ? LeiMeng.Core.I18n.T("开场动画已开 · 下次启动会先播开场")
            : LeiMeng.Core.I18n.T("开场动画已关 · 下次启动直接进游戏（已加到 -- 之后：-skipToIIS）");
        Logger.Info(msg);
        Host.SetStatus(msg);
    }

    /// <summary>键位以 Larp 为准：先刷 Larp 的 controls.ini，再换算进 Vodka 的 bindings.ini（打开页面时静默做一次）。</summary>
    private void SyncKeys()
    {
        var cfg = Host.Config;
        InputMap.LarpDir = string.IsNullOrWhiteSpace(cfg.LarpDir) ? cfg.LarpHome : cfg.LarpDir;
        InputMap.VodkaDir = string.IsNullOrWhiteSpace(cfg.VodkaDir) ? cfg.VodkaHome : cfg.VodkaDir;
        var (cok, cmsg) = InputMap.EnsureLarpControls(InputMap.LarpDir);
        if (!cok) Logger.Warn("[Vodka] " + cmsg);
        try { InputMap.Load().ExportLarp(); } catch (Exception ex) { Logger.Warn("[Vodka] 写 Larp 键位失败：" + ex.Message); }

        var (ok, msg) = VodkaKeys.SyncFromLarp(cfg);
        if (ok) Logger.Ok(msg); else Logger.Warn(msg);
    }

    private void Launch()
    {
        var cfg = Host.Config;
        Logger.Info(LeiMeng.Core.I18n.T("▶ 点击：启动 Vodka"));
        SaveAll(false);
        var (ok, msg, _) = LauncherActions.StartVodka(cfg);
        if (ok) { Logger.Ok(msg); Host.SetStatus(msg); }
        else { Logger.Error(msg); Host.SetStatus(msg); Host.Alert(LeiMeng.Core.I18n.T("Vodka 没能启动：\n") + msg); }
    }

    /// <summary>v1.34.4（用户 m37232）：把 F10 面板的每一项翻成中文列出来 —— 面板字体没有中文字形，改字不行。</summary>
    private void ShowSettingsDoc()
    {
        using var dlg = new TextDialog(
            I18n.T("Vodka 的 F10 设置面板 · 中文对照"),
            I18n.T("面板是英文界面，字体没有中文字形 · 下面逐项给中文名和说明"),
            VodkaSettingsDoc.Render());
        dlg.ShowDialog(FindForm());
    }

    private void OpenLauncher()
    {
        var (ok, msg, _) = LauncherActions.StartVodkaLauncher(Host.Config);
        if (ok) Logger.Ok(msg); else Logger.Warn(msg);
        Host.SetStatus(msg);
    }
}