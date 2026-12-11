using LeiMeng.Controls;
using LeiMeng.Core;

namespace LeiMeng.Pages;

/// <summary>v1.33.12：vodka 层（skuza-oss/vodka —— larp 的 skuza 分支，自带 Tauri 启动器与 9 项运行时校验）。
/// v1.33.8：按用户 m32813 第 9 条，把 vodka 自己启动器里最常用的三块（PC 设置 / 运行时 / 设置）接到这一页，
/// 并把 RTXMFG-Universal.status.json 的校验结果直接读出来显示，不用再切窗口找。</summary>
public sealed class VodkaPage : PageBase
{
    private readonly ToggleSwitch _seriesS;
    private readonly UiTextBox _preview, _keysInfo, _status;
    private readonly UiButton _launch, _launcher, _pc, _runtime, _settings, _keys, _save, _openDir, _openHome, _openIni;
    private int _colW;

    public VodkaPage(MainForm host) : base(host)
    {
        Title = "vodka";
        Subtitle = "larp 的 skuza 分支 · run --execute · 键位直接复用 larp（bindings.ini 由 controls.ini 生成）";

        _seriesS = new ToggleSwitch();
        Controls.Add(_seriesS);
        _seriesS.CheckedChanged += (_, _) => UpdatePreview();

        _preview = new UiTextBox { Height = 44 };
        _preview.Inner.ReadOnly = true;
        _preview.Inner.Font = Theme.Mono(8.6f);
        Controls.Add(_preview);

        // v1.33.8：运行时校验摘要（vodka 每次进游戏都会重写这个文件）
        _status = new UiTextBox { Height = 92 };
        _status.Inner.ReadOnly = true;
        _status.Inner.Multiline = true;
        _status.Inner.ScrollBars = ScrollBars.Vertical;
        _status.Inner.Font = Theme.Mono(8.2f);
        Controls.Add(_status);

        _keysInfo = new UiTextBox { Height = 88 };
        _keysInfo.Inner.ReadOnly = true;
        _keysInfo.Inner.Multiline = true;
        _keysInfo.Inner.ScrollBars = ScrollBars.Vertical;
        _keysInfo.Inner.Font = Theme.Mono(8.4f);
        Controls.Add(_keysInfo);

        _launch = new UiButton { Text = "启动 vodka", Style = UiButton.Kind.Primary, IconKind = "play", Height = 44 };
        _launch.Click += (_, _) => Launch();
        _launcher = new UiButton { Text = "打开 vodka 启动器", Style = UiButton.Kind.Ghost, IconKind = "spark", Height = 44 };
        _launcher.Click += (_, _) => OpenLauncher();
        // v1.33.8：三块常用功能都走 vodka 自己的启动器（它没有命令行分页参数，直接开主界面并给出说明）
        _pc = new UiButton { Text = "PC 设置", Style = UiButton.Kind.Ghost, IconKind = "sliders", Height = 44 };
        _pc.Click += (_, _) => OpenLauncher("PC 设置");
        _runtime = new UiButton { Text = "运行时", Style = UiButton.Kind.Ghost, IconKind = "box", Height = 44 };
        _runtime.Click += (_, _) => OpenLauncher("运行时");
        _settings = new UiButton { Text = "启动器设置", Style = UiButton.Kind.Ghost, IconKind = "check", Height = 44 };
        _settings.Click += (_, _) => OpenLauncher("设置");
        _keys = new UiButton { Text = "同步按键（larp → vodka）", Style = UiButton.Kind.Ghost, IconKind = "sliders", Height = 44 };
        _keys.Click += (_, _) => SyncKeys(true);
        _save = new UiButton { Text = "保存参数", Style = UiButton.Kind.Ghost, IconKind = "check", Height = 44 };
        _save.Click += (_, _) => SaveAll(true);
        _openDir = new UiButton { Text = "程序目录", Style = UiButton.Kind.Ghost, IconKind = "folder", Height = 44 };
        _openDir.Click += (_, _) => LauncherActions.OpenFolder(Host.Config.VodkaDir);
        _openHome = new UiButton { Text = "数据目录", Style = UiButton.Kind.Ghost, IconKind = "folder", Height = 44 };
        _openHome.Click += (_, _) => LauncherActions.OpenFolder(Host.Config.VodkaHome);
        _openIni = new UiButton { Text = "打开 bindings.ini", Style = UiButton.Kind.Ghost, IconKind = "box", Height = 44 };
        _openIni.Click += (_, _) =>
        {
            var p = VodkaKeys.BindingsPath(Host.Config);
            if (File.Exists(p)) { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(p) { UseShellExecute = true }); } catch { } }
            else Host.SetStatus(LeiMeng.Core.I18n.T("没找到 bindings.ini：") + p);
        };
        foreach (var b in new[] { _launch, _launcher, _pc, _runtime, _settings, _keys, _save, _openDir, _openHome, _openIni }) Controls.Add(b);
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
        _colW = Math.Min(420, Math.Max(300, (Width - Pad * 2 - 40) / 2));

        int y = ContentTop + 6;
        _seriesS.SetBounds(Pad + 300, y + 3, 46, 24);
        y += 40;

        _preview.SetBounds(Pad, y, Width - Pad * 2, 44);
        y += 44 + 12;

        int bx = Pad;
        foreach (var btn in new[] { _launch, _launcher, _pc, _runtime, _settings, _keys, _save, _openDir, _openHome, _openIni })
        {
            btn.MinWidth = 96;
            btn.SyncWidth();
            if (bx + btn.Width > Width - Pad) { bx = Pad; y += 52; }
            btn.SetBounds(bx, y, btn.Width, 44);
            bx += btn.Width + 10;
        }
        y += 52 + 8;
        _status.SetBounds(Pad, y, Width - Pad * 2, 92);
        y += 92 + 8;
        _keysInfo.SetBounds(Pad, y, Width - Pad * 2, 88);
    }

    public override void OnShown()
    {
        _seriesS.Checked = Host.Config.VodkaSeriesS;
        LayoutContent();
        UpdatePreview();
        RefreshStatus();
        SyncKeys(false);
        if (!File.Exists(LauncherActions.VodkaExe(Host.Config)))
            Logger.Warn(LeiMeng.Core.I18n.T("没找到 vodka.exe：") + LauncherActions.VodkaExe(Host.Config));
    }

    /// <summary>v1.33.8：读 vodka 的运行时校验记录，压成三行显示。</summary>
    private void RefreshStatus()
    {
        var cfg = Host.Config;
        var p = Path.Combine(string.IsNullOrWhiteSpace(cfg.VodkaDir) ? cfg.VodkaHome : cfg.VodkaDir, "RTXMFG-Universal.status.json");
        if (!File.Exists(p))
        {
            _status.Text = LeiMeng.Core.I18n.T("还没有运行时校验记录。进一次游戏，vodka 会在程序目录写 RTXMFG-Universal.status.json，这里就会显示钩子 / 兼容层 / Streamline 的结果。");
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
                + "\r\n" + LeiMeng.Core.I18n.T("画质、帧生成、DLSS / FSR / XeSS 的细项在 vodka 自己的启动器里：点上面「PC 设置」「运行时」「启动器设置」就能打开。");
        }
        catch (Exception ex)
        {
            _status.Text = LeiMeng.Core.I18n.T("读状态文件失败：") + ex.Message;
        }
    }

    private void SaveAll(bool loud)
    {
        var cfg = Host.Config;
        cfg.VodkaSeriesS = _seriesS.Checked;
        cfg.Save();
        if (loud) { Logger.Ok(LeiMeng.Core.I18n.T("vodka 参数已保存")); Host.SetStatus(LeiMeng.Core.I18n.T("vodka 参数已保存")); }
        UpdatePreview();
    }

    private void UpdatePreview()
    {
        var cfg = Host.Config;
        var parts = new List<string> { "vodka.exe", "run", "\"<游戏目录>\\" + AppPaths.GameExeName + "\"", "--execute" };
        if (_seriesS.Checked) { parts.Add("--console"); parts.Add("series-s"); }
        _preview.Text = string.Join(" ", parts) + "   ·   " + cfg.VodkaDir;
    }

    /// <summary>键位以 larp 为准：先按启动器这套按键表刷 larp 的 controls.ini，再换算进 vodka 的 bindings.ini。</summary>
    private void SyncKeys(bool loud)
    {
        var cfg = Host.Config;
        InputMap.LarpDir = string.IsNullOrWhiteSpace(cfg.LarpDir) ? cfg.LarpHome : cfg.LarpDir;
        InputMap.VodkaDir = string.IsNullOrWhiteSpace(cfg.VodkaDir) ? cfg.VodkaHome : cfg.VodkaDir;
        var (cok, cmsg) = InputMap.EnsureLarpControls(InputMap.LarpDir);
        if (!cok) Logger.Warn("[vodka] " + cmsg);
        try { InputMap.Load().ExportLarp(); } catch (Exception ex) { Logger.Warn("[vodka] 写 larp 键位失败：" + ex.Message); }

        var (ok, msg) = VodkaKeys.SyncFromLarp(cfg);
        if (ok) { Logger.Ok(msg); if (loud) Host.SetStatus(msg); }
        else { Logger.Warn(msg); if (loud) Host.SetStatus(msg); }

        var (rok, rmsg) = VodkaKeys.ReadBack(cfg);
        _keysInfo.Text = (ok ? "已从 larp 同步到 bindings.ini。" : "同步未完成：" + msg) + "\r\n"
            + "映射：移动 / 冲刺 / 射击(RT) / 瞄准(LT) / 跳跃+确认(A) / 取消(B) / 装弹(X) / 上下车+互动(Y) / 武器轮盘(LB) / 掩护(RB) / 蹲下(LS) / 右摇杆拖拽(RS) / 暂停(Menu) / 视角(View) / 大灯 / 聚焦(Focus)。\r\n"
            + "vodka 这版没有对应槽（保持 vodka 原值）：方向键、喇叭、飞行油门与开火、左摇杆拖拽、近战键、灵敏度等。\r\n"
            + (rok ? rmsg : rmsg);
    }

    private void Launch()
    {
        var cfg = Host.Config;
        Logger.Info(LeiMeng.Core.I18n.T("▶ 点击：启动 vodka"));
        SaveAll(false);
        var (ok, msg, _) = LauncherActions.StartVodka(cfg);
        if (ok) { Logger.Ok(msg); Host.SetStatus(msg); }
        else { Logger.Error(msg); Host.SetStatus(msg); Host.Alert(LeiMeng.Core.I18n.T("vodka 没能启动：\n") + msg); }
    }

    private void OpenLauncher(string? page = null)
    {
        var (ok, msg, _) = LauncherActions.StartVodkaLauncher(Host.Config);
        if (ok) Logger.Ok(msg); else Logger.Warn(msg);
        Host.SetStatus(page == null ? msg : LeiMeng.Core.I18n.F("已打开 vodka 启动器 · 在左侧点「{0}」", page));
    }
}
