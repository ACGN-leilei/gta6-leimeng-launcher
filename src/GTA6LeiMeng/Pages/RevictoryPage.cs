using LeiMeng.Controls;
using LeiMeng.Core;

namespace LeiMeng.Pages;

public sealed class RevictoryPage : PageBase
{
    private readonly ComboField _fsr3, _fsr4;
    private readonly ToggleSwitch _frameGen, _rayTracing, _borderless, _safe, _noSoftPages;
    private readonly UiTextBox _preview;
    private readonly UiButton _launch, _gui, _save, _copy, _openHome;
    private int _col1, _col2, _colW, _toggleY;

    public RevictoryPage(MainForm host) : base(host)
    {
        Title = "ReVIctory";
        Subtitle = "本地构建 · victory.exe · FSR 3 / FSR 4 超分 + 帧生成 + 光追";

        _fsr3 = Combo("FSR 3 档位", new[] { "关闭", "quality", "balanced", "performance" });
        _fsr4 = Combo("FSR 4 档位", new[] { "关闭", "quality", "balanced", "performance" });
        _frameGen = new ToggleSwitch();
        _rayTracing = new ToggleSwitch();
        _borderless = new ToggleSwitch();
        _safe = new ToggleSwitch();
        _noSoftPages = new ToggleSwitch();
        foreach (var t in new[] { _frameGen, _rayTracing, _borderless, _safe, _noSoftPages }) Controls.Add(t);

        _preview = new UiTextBox { Height = 44 };
        _preview.Inner.ReadOnly = true;
        _preview.Inner.Font = Theme.Mono(9f);
        Controls.Add(_preview);

        _launch = new UiButton { Text = "启动 ReVIctory", Style = UiButton.Kind.Primary, IconKind = "play", Height = 44 };
        _launch.Click += (_, _) => Launch(false);
        _gui = new UiButton { Text = "启动器窗口", Style = UiButton.Kind.Soft, IconKind = "box", Height = 44 };
        _gui.Click += (_, _) => Launch(true);
        _save = new UiButton { Text = "保存参数", Style = UiButton.Kind.Ghost, IconKind = "check", Height = 44 };
        _save.Click += (_, _) =>
        {
            Host.Config.RevictoryArgs = BuildArgs();
            Host.Config.Save();
            UpdatePreview();
            Logger.Ok(LeiMeng.Core.I18n.T("ReVIctory 参数已保存：") + Host.Config.RevictoryArgs);
            Host.SetStatus(LeiMeng.Core.I18n.T("ReVIctory 参数已保存"));
        };
        _copy = new UiButton { Text = "复制命令", Style = UiButton.Kind.Ghost, IconKind = "box", Height = 44 };
        _copy.Click += (_, _) => { try { Clipboard.SetText(BuildCommandLine()); Logger.Ok(LeiMeng.Core.I18n.T("命令行已复制")); } catch { } };
        _openHome = new UiButton { Text = "数据目录", Style = UiButton.Kind.Ghost, IconKind = "folder", Height = 44 };
        _openHome.Click += (_, _) => LauncherActions.OpenFolder(Host.Config.RevictoryHome);
        foreach (var b in new[] { _launch, _gui, _save, _copy, _openHome }) Controls.Add(b);

        _fsr3.ValueChanged += (_, _) => UpdatePreview();
        _fsr4.ValueChanged += (_, _) => UpdatePreview();
        foreach (var t in new[] { _frameGen, _rayTracing, _borderless, _safe, _noSoftPages })
            t.CheckedChanged += (_, _) => UpdatePreview();
    }

    private ComboField Combo(string label, string[] items)
    {
        var c = new ComboField { Label = label };
        c.SetItems(items);
        Controls.Add(c);
        return c;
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
        _col1 = Pad;
        _colW = Math.Min(420, Math.Max(300, (Width - Pad * 2 - 40) / 2));
        _col2 = _col1 + _colW + 40;

        int y = ContentTop + 6;
        _toggleY = y;
        _frameGen.SetBounds(_col1 + 312, y + 3, 46, 24);
        _rayTracing.SetBounds(_col2 + 312, y + 3, 46, 24);
        y += 36;
        _borderless.SetBounds(_col1 + 312, y + 3, 46, 24);
        _safe.SetBounds(_col2 + 312, y + 3, 46, 24);
        y += 36;
        _noSoftPages.SetBounds(_col1 + 312, y + 3, 46, 24);
        y += 40;

        _fsr3.SetBounds(_col1, y, _colW, 62);
        _fsr4.SetBounds(_col2, y, _colW, 62);
        y += 72;

        _preview.SetBounds(Pad, y + 18, Width - Pad * 2, 44);
        y += 18 + 44 + 14;

        int bx = Pad;
        foreach (var b in new[] { _launch, _gui, _save, _copy, _openHome })
        {
            b.MinWidth = 96;
            b.SyncWidth();
            if (bx + b.Width > Width - Pad) { bx = Pad; y += 52; }
            b.SetBounds(bx, y, b.Width, 44);
            bx += b.Width + 10;
        }
    }

    public override void OnShown()
    {
        var tokens = (Host.Config.RevictoryArgs ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        _fsr3.Value = ValueOf(tokens, "-Fsr3") ?? "关闭";
        _fsr4.Value = ValueOf(tokens, "-Fsr4K") ?? "关闭";
        _frameGen.Checked = tokens.Contains("-FrameGen");
        _rayTracing.Checked = tokens.Contains("-RayTracing");
        _borderless.Checked = tokens.Contains("-Borderless");
        _safe.Checked = tokens.Contains("-Safe");
        _noSoftPages.Checked = tokens.Contains("-NoSoftPages");
        LayoutContent();
        UpdatePreview();
    }

    private static string? ValueOf(string[] tokens, string key)
    {
        for (int i = 0; i < tokens.Length - 1; i++)
            if (tokens[i].Equals(key, StringComparison.OrdinalIgnoreCase)) return tokens[i + 1];
        return null;
    }

    private string BuildArgs()
    {
        var parts = new List<string>();
        // 没有 AMD FidelityFX SDK 的 DLL 时，play.ps1 会以退出码 1 秒退，这里直接不给这两个开关。
        var fsr = LauncherActions.FsrAvailable(Host.Config);
        if (fsr && _fsr4.Value != "关闭") { parts.Add("-Fsr4K"); parts.Add(_fsr4.Value); parts.Add("-FsrVersion"); parts.Add("4"); }
        else if (fsr && _fsr3.Value != "关闭") { parts.Add("-Fsr3"); parts.Add(_fsr3.Value); }
        if (fsr && _frameGen.Checked) parts.Add("-FrameGen");
        if (_rayTracing.Checked) parts.Add("-RayTracing");
        if (_borderless.Checked) parts.Add("-Borderless");
        if (_safe.Checked) parts.Add("-Safe");
        if (_noSoftPages.Checked) parts.Add("-NoSoftPages");
        return string.Join(' ', parts);
    }

    private string BuildCommandLine()
    {
        var args = BuildArgs();
        return "Start-ReVIctory.cmd play" + (args.Length == 0 ? "" : " " + args);
    }

    private void UpdatePreview()
    {
        var args = BuildArgs();
        _preview.Text = "Start-ReVIctory.cmd play" + (args.Length == 0 ? "   （无额外参数）" : " " + args);
    }

    private void Launch(bool gui)
    {
        var cfg = Host.Config;
        var exe = LauncherActions.RevictoryExe(cfg);
        if (!File.Exists(exe))
        {
            Logger.Error(LeiMeng.Core.I18n.T("未找到 victory.exe：") + exe);
            Host.SetStatus(LeiMeng.Core.I18n.T("ReVIctory 未构建 · 看项目记忆里的 cargo 构建命令"));
            return;
        }
        if (gui)
        {
            var g = LauncherActions.Start(exe, "", Path.GetDirectoryName(exe), new Dictionary<string, string>
            {
                ["VICTORY_HOME"] = cfg.RevictoryHome,
                ["VICTORY_GAME_DIR"] = cfg.ResolvedGameDir()
            });
            if (g.ok) { Logger.Ok(LeiMeng.Core.I18n.T("已打开 ReVIctory 启动器窗口")); Host.SetStatus(LeiMeng.Core.I18n.T("ReVIctory 启动器窗口已打开")); }
            else { Logger.Error(g.message); Host.SetStatus(g.message); }
            return;
        }
        cfg.RevictoryArgs = BuildArgs();
        cfg.Save();
        UpdatePreview();
        var res = LauncherActions.StartRevictory(cfg, cfg.RevictoryArgs);
        if (res.ok) { Logger.Ok(res.message); Host.SetStatus(res.message); }
        else { Logger.Error(res.message); Host.SetStatus(res.message); }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        Theme.Quality(g);

        int y = _toggleY;
        Theme.DrawText(g, "帧生成（FSR FG）", Theme.Font(9f), Theme.Dim, new RectangleF(_col1, y + 4, 300, 24));
        Theme.DrawText(g, "光追（标题自带，约慢 1/3）", Theme.Font(9f), Theme.Dim, new RectangleF(_col2, y + 4, 320, 24));
        y += 36;
        Theme.DrawText(g, "无边框窗口", Theme.Font(9f), Theme.Dim, new RectangleF(_col1, y + 4, 300, 24));
        Theme.DrawText(g, "安全模式（关掉较新的快路径）", Theme.Font(9f), Theme.Dim, new RectangleF(_col2, y + 4, 320, 24));
        y += 36;
        Theme.DrawText(g, "旧版流式加载路径（-NoSoftPages）", Theme.Font(9f), Theme.Dim, new RectangleF(_col1, y + 4, 320, 24));

        Theme.DrawText(g, "ReVIctory 独立启动没有 Foxhound 的 title profile 与着色器预热：人物皮肤可能加载不出来、首帧更慢；画质与帧率请走「启动游戏吧」的融合层",
            Theme.Font(8.5f), Theme.Mute, new RectangleF(Pad, Height - 78, Width - Pad * 2, 18));

        if (!LauncherActions.FsrAvailable(Host.Config))
            Theme.DrawText(g, "未装 AMD FidelityFX SDK（fidelityfx-2.4.0\\amd_fidelityfx_upscaler_dx12.dll）：-Fsr3 / -FrameGen 自动省掉，游戏走引擎自带升频",
                Theme.Font(8.5f), Theme.Accent3, new RectangleF(Pad, Height - 56, Width - Pad * 2, 18));

        Theme.DrawText(g, "VICTORY_HOME = " + Host.Config.RevictoryHome + "    VICTORY_CONFIG = " +
                          Path.Combine(Host.Config.RevictoryDir, "victory.toml"), Theme.Font(8f), Theme.Mute,
            new RectangleF(Pad, Height - 34, Width - Pad * 2, 18));
    }
}
