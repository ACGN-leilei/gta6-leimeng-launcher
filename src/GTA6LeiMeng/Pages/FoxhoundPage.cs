using LeiMeng.Controls;
using LeiMeng.Core;

namespace LeiMeng.Pages;

public sealed class FoxhoundPage : PageBase
{
    private readonly FieldRow _game, _streamline, _fidelity, _cache, _profile;
    // v1.29.4：删掉「推荐设置」，剩下五个按钮排成一排
    private readonly UiButton _save, _clear, _loadProfile, _openData;
    private readonly ComboField _resolution, _dlss, _framegen, _fps, _textures, _vram, _water;
    private readonly List<FieldRow> _left = new();
    private readonly List<ComboField> _right = new();

    public FoxhoundPage(MainForm host) : base(host)
    {
        Title = "Foxhound 层";
        Subtitle = "与 Foxhound.exe 共用 launcher.ini · 已汉化界面 · title profile 实时检测";

        _game = Row("游戏目录", true);
        _streamline = Row("Streamline", true);
        _fidelity = Row("FidelityFX", true);
        _cache = Row("缓存目录", true);
        _profile = Row("title profile", true);
        _profile.Box.Inner.ReadOnly = true;
        _fidelity.Box.Placeholder = "(未设置：无 FSR)";

        _game.ButtonClick += (_, _) => Pick(_game, "选择游戏目录");
        _streamline.ButtonClick += (_, _) => Pick(_streamline, "选择 Streamline 目录");
        _fidelity.ButtonClick += (_, _) => Pick(_fidelity, "选择 FidelityFX 目录");
        _cache.ButtonClick += (_, _) => Pick(_cache, "选择缓存目录");
        _profile.ButtonClick += (_, _) => LoadProfile();

        _save = new UiButton { Text = "保存并启动", Style = UiButton.Kind.Primary, IconKind = "play", Height = 42 };
        _save.Click += (_, _) => { SaveAll(); Launch(); };
        _clear = new UiButton { Text = "清理缓存", Style = UiButton.Kind.Soft, IconKind = "refresh", Height = 42 };
        _clear.Click += (_, _) => { FoxhoundSettings.ClearCache(_cache.Value); Logger.Ok(LeiMeng.Core.I18n.T("已清理缓存：") + _cache.Value); Host.SetStatus(LeiMeng.Core.I18n.T("缓存已清理")); };
        _loadProfile = new UiButton { Text = "加载 profile…", Style = UiButton.Kind.Soft, IconKind = "download", Height = 42 };
        _loadProfile.Click += (_, _) => LoadProfile();
        _openData = new UiButton { Text = "程序目录", Style = UiButton.Kind.Ghost, IconKind = "folder", Height = 38 };
        _openData.Click += (_, _) => LauncherActions.OpenFolder(Host.Config.FoxhoundDir);

        foreach (var b in new[] { _save, _clear, _loadProfile, _openData }) Controls.Add(b);

        _resolution = Combo("分辨率", new[] { "720", "1080", "1440", "2160" });
        _dlss = Combo("DLSS 模式", new[] { "off", "dlaa", "quality", "balanced", "performance", "ultraperformance" });
        _framegen = Combo("帧生成倍数", new[] { "0（关）", "2", "3", "4" });
        _fps = Combo("帧率上限", new[] { "title", "30", "60", "120", "1000" });
        _textures = Combo("纹理质量", new[] { "auto", "low", "medium", "high", "ultra" });
        _vram = Combo("显存预算", new[] { "auto", "6", "8", "10", "12", "16" });
        _water = Combo("水面质量", new[] { "light", "medium", "high" });

        // v1.14.0：这一页的「启动行为…」按需求删掉了 —— 启动流程全部固定为
        // 「跳过 Foxhound 欢迎 → 自动认路径 → 自动点开始游戏 → 等着色器翻译完进游戏」，
        // 不再需要用户在这里调 直跑 / 自动点开始 / 跳过编译。
    }

    private static readonly string[] SkipLabels =
    {
        "不跳过", "剩 5 分钟以上跳", "剩 10 分钟以上跳", "剩 15 分钟以上跳", "剩 20 分钟以上跳"
    };

    private static readonly int[] SkipMinutes = { 0, 5, 10, 15, 20 };

    private static int SkipIndexOf(int minutes)
    {
        var i = Array.IndexOf(SkipMinutes, minutes);
        return i < 0 ? 2 : i;
    }

    private static int SkipIndexOf(string label)
    {
        var i = Array.IndexOf(SkipLabels, label);
        return i < 0 ? 2 : i;
    }

    private FieldRow Row(string label, bool button)
    {
        var r = new FieldRow { Label = label, ShowButton = button };
        Controls.Add(r);
        _left.Add(r);
        return r;
    }

    private ComboField Combo(string label, string[] items)
    {
        var c = new ComboField { Label = label };
        c.SetItems(items);
        Controls.Add(c);
        _right.Add(c);
        return c;
    }

    private void Pick(FieldRow row, string title)
    {
        using var dlg = new FolderBrowserDialog { Description = title, UseDescriptionForTitle = true };
        if (Directory.Exists(row.Value)) dlg.SelectedPath = row.Value;
        if (dlg.ShowDialog(this) == DialogResult.OK) row.Value = dlg.SelectedPath;
    }

    private void LoadProfile()
    {
        using var dlg = new OpenFileDialog
        {
            Title = "选择 title profile（profile.toml 或它所在的目录）",
            Filter = "Foxhound title profile (profile.toml)|profile.toml|所有文件|*.*",
            CheckFileExists = true
        };
        var profiles = FoxhoundSettings.InstalledProfiles();
        if (profiles.Count > 0) dlg.InitialDirectory = profiles[0];
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        var (ok, msg) = FoxhoundSettings.InstallProfile(dlg.FileName);
        if (ok) Logger.Ok(msg); else Logger.Error(msg);
        RefreshProfile();
        Host.SetStatus(msg);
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
        int rightW = 300;
        int leftW = Math.Max(360, Width - Pad * 2 - rightW - 40);

        int y = ContentTop;
        foreach (var r in _left) { r.SetBounds(Pad, y, leftW, 44); y += 54; }

        int rx = Width - Pad - rightW;
        int ry = ContentTop;
        foreach (var c in _right) { c.SetBounds(rx, ry, rightW, 62); ry += 64; }

        // v1.29.5：删掉「profile 目录」，按钮组位置还原成老位置（v1.29.4 的 Max(...)+14 把整排下移了）
        int by = ContentTop + 5 * 54 + 10;
        int bx = Pad;
        foreach (var b in new[] { _save, _clear, _loadProfile, _openData })
        {
            b.Height = 40;
            b.MinWidth = 96;
            b.PadH = 26;
            b.SyncWidth();
            b.SetBounds(bx, by, b.Width, 40);
            bx += b.Width + 10;
        }
    }

    public override void OnShown()
    {
        var s = FoxhoundSettings.Load();
        if (s.Repair(Host.Config))
        {
            s.Save();
            Logger.Warn(LeiMeng.Core.I18n.T("launcher.ini 的路径丢了反斜杠，已按本机目录修正并写回"));
        }
        var game = Host.Config.ResolvedGameDir();
        if (string.IsNullOrWhiteSpace(s.GameExe) && !string.IsNullOrWhiteSpace(game))
            s.GameExe = Path.Combine(game, AppPaths.GameExeName);
        WriteToUi(s);
        LayoutContent();
        RefreshProfile();
    }

    private void RefreshProfile()
    {
        _profile.Value = FoxhoundSettings.ProfileStatus();
    }

    private void WriteToUi(FoxhoundSettings s)
    {
        _game.Value = Path.GetDirectoryName(s.GameExe) ?? "";
        _streamline.Value = s.StreamlineDir;
        _fidelity.Value = s.FidelityFxDir;
        _cache.Value = s.CacheDir;
        _profile.Value = FoxhoundSettings.ProfileStatus();
        Select(_resolution, s.Resolution);
        Select(_dlss, s.Dlss);
        Select(_framegen, s.FrameGen == "0" ? "0（关）" : s.FrameGen);
        Select(_fps, s.Fps);
        Select(_textures, s.Textures);
        Select(_vram, s.Vram);
        Select(_water, s.Water);
    }

    private static void Select(ComboField field, string value)
    {
        if (string.IsNullOrEmpty(value)) return;
        var items = field.Combo.Inner.Items;
        for (int i = 0; i < items.Count; i++)
        {
            var text = items[i]?.ToString() ?? "";
            if (text == value || text.Split('（')[0].Trim() == value)
            {
                field.Combo.Inner.SelectedIndex = i;
                return;
            }
        }
    }

    private static string Unwrap(string s) => s.Split('（')[0].Trim();

    private void SaveAll()
    {
        var s = FoxhoundSettings.Load();
        if (_game.Value.Length > 0) s.GameExe = Path.Combine(_game.Value, AppPaths.GameExeName);
        s.StreamlineDir = _streamline.Value;
        s.FidelityFxDir = _fidelity.Value;
        s.CacheDir = _cache.Value;
        s.Resolution = Unwrap(_resolution.Value);
        s.Dlss = Unwrap(_dlss.Value);
        s.FrameGen = Unwrap(_framegen.Value);
        s.Fps = Unwrap(_fps.Value);
        s.Textures = Unwrap(_textures.Value);
        s.Vram = Unwrap(_vram.Value);
        s.Water = Unwrap(_water.Value);
        s.Save();
        if (_game.Value.Length > 0) { Host.Config.GameDir = _game.Value; Host.Config.Save(); }
        Logger.Ok(LeiMeng.Core.I18n.T("Foxhound 配置已保存（launcher.ini）"));
        Host.SetStatus(LeiMeng.Core.I18n.T("Foxhound 配置已保存 · ") + _dlss.Value + " / " + _resolution.Value + "p");
    }

    private void Launch()
    {
        var res = LauncherActions.StartFoxhound(Host.Config);
        if (res.ok) { Logger.Ok(res.message); Host.SetStatus(res.message); }
        else { Logger.Error(res.message); Host.SetStatus(res.message); }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        Theme.Quality(g);
        // v1.14.0：启动行为按钮删了，这里不再画它的坐标与说明
    }
}
