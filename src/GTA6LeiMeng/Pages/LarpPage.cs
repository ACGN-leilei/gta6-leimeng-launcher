using LeiMeng.Controls;
using LeiMeng.Core;

namespace LeiMeng.Pages;

/// <summary>v1.27.0：larp 层（gamingwithhomie/larp —— VIctory 的社区增强 fork）。
/// 它自己的启动方式是 bin\launch.ps1：run "&lt;游戏 exe&gt;" --execute + 一套 LARP_* 环境变量 +
/// options.ini 里只有 frame_rate / stream_budget 两个键。这一页把那些开关搬到界面上，
/// 顺手把两件常被漏掉的前置做掉：NVIDIA 着色器堆（不做就 Device Removed）和通用存档同步。</summary>
public sealed class LarpPage : PageBase
{
    private readonly ComboField _fps, _budget;
    // v1.28.9：larp 自己 settings.ini 里的两项 —— 抗锯齿与贴图档位（这份文件启动器以前没有接口）
    private readonly ComboField _taa, _texDetail;
    private readonly ToggleSwitch _seriesS, _intro, _trainer;
    private readonly UiTextBox _preview;
    private readonly UiButton _launch, _save, _copy, _keys, _openDir, _openHome, _heap, _cache, _doctor;
    private int _col1, _col2, _colW, _toggleY, _buttonsBottom;
    private string _heapText = "着色器堆：未查询";

    public LarpPage(MainForm host) : base(host)
    {
        Title = "larp";
        Subtitle = "社区增强层 · run --execute · Series S / X 双档 · 画质与贴图档位直连 settings.ini";

        _fps = Combo("帧率上限（frame_rate）", LarpOptions.FrameRates);
        _budget = Combo("显存预算（stream_budget）", LarpOptions.StreamBudgets);
        _taa = Combo("抗锯齿（taa）", LarpSettings.Taa);
        _texDetail = Combo("贴图档位（texture_detail）", LarpSettings.TextureDetails);
        _seriesS = new ToggleSwitch();
        _intro = new ToggleSwitch();
        _trainer = new ToggleSwitch();   // v1.28.7：larp 自己的 mods\ loader 能加载蕾萌修改器（F5）
        foreach (var t in new[] { _seriesS, _intro, _trainer }) Controls.Add(t);

        _preview = new UiTextBox { Height = 44 };
        _preview.Inner.ReadOnly = true;
        _preview.Inner.Font = Theme.Mono(8.6f);
        Controls.Add(_preview);

        // v1.28.6：还原成 larp 自己的原生入口（series-s.cmd / series-x.cmd）
        _launch = new UiButton { Text = "原生启动 larp", Style = UiButton.Kind.Primary, IconKind = "play", Height = 44 };
        _launch.Click += (_, _) => Launch();
        _save = new UiButton { Text = "保存参数", Style = UiButton.Kind.Ghost, IconKind = "check", Height = 44 };
        _save.Click += (_, _) => SaveAll(true);
        _copy = new UiButton { Text = "复制命令", Style = UiButton.Kind.Ghost, IconKind = "box", Height = 44 };
        _copy.Click += (_, _) => { try { Clipboard.SetText(BuildCommandLine()); Logger.Ok(LeiMeng.Core.I18n.T("larp 命令行已复制")); } catch { } };
        // v1.28.5：本页直接开按键设置（窗口锁定 larp 层：先确保 controls.ini 存在，读进来，改完写回去）
        // v1.28.6：按键设置也还原成 larp 自己的 controls.ini，不再用启动器的手柄对话框代改
        _keys = new UiButton { Text = "原生按键设置", Style = UiButton.Kind.Ghost, IconKind = "sliders", Height = 44 };
        _keys.Click += (_, _) => OpenKeys();
        _openDir = new UiButton { Text = "程序目录", Style = UiButton.Kind.Ghost, IconKind = "folder", Height = 44 };
        _openDir.Click += (_, _) => LauncherActions.OpenFolder(Host.Config.LarpDir);
        _openHome = new UiButton { Text = "数据目录", Style = UiButton.Kind.Ghost, IconKind = "folder", Height = 44 };
        _openHome.Click += (_, _) => LauncherActions.OpenFolder(Host.Config.LarpHome);
        _heap = new UiButton { Text = "修复着色器堆", Style = UiButton.Kind.Ghost, IconKind = "spark", Height = 44 };
        _heap.Click += (_, _) => FixHeap();
        // v1.28.0：进游戏前自检 —— 着色器堆 / 管线缓存 / 前台焦点 / TDR / 游戏目录 / options.ini
        _doctor = new UiButton { Text = "进游戏前自检", Style = UiButton.Kind.Ghost, IconKind = "check", Height = 44 };
        _cache = new UiButton { Text = "清空管线缓存", Style = UiButton.Kind.Ghost, IconKind = "trash", Height = 44 };
        _cache.Click += (_, _) => ClearCache();
        _doctor.Click += (_, _) => ShowDoctor();
        foreach (var btn in new[] { _launch, _save, _copy, _keys, _openDir, _openHome, _heap, _cache, _doctor }) Controls.Add(btn);

        _fps.ValueChanged += (_, _) => UpdatePreview();
        _budget.ValueChanged += (_, _) => UpdatePreview();
        _taa.ValueChanged += (_, _) => UpdatePreview();
        _texDetail.ValueChanged += (_, _) => UpdatePreview();
        foreach (var t in new[] { _seriesS, _intro, _trainer }) t.CheckedChanged += (_, _) => UpdatePreview();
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
        int cy = y;
        _seriesS.SetBounds(_col1 + 300, y + 3, 46, 24);
        y += 36;
        _intro.SetBounds(_col1 + 300, y + 3, 46, 24);
        y += 36;
        _trainer.SetBounds(_col1 + 300, y + 3, 46, 24);
        y += 40;

        // v1.28.9：抗锯齿 / 贴图档位摆在开关区右边那一列，不额外占纵向高度
        //（窗口只有 820 高，往下多插一行会把底部按钮和说明挤出可视区）
        _taa.SetBounds(_col2, cy, _colW, 62);
        _texDetail.SetBounds(_col2, cy + 62, _colW, 62);
        y = Math.Max(y, cy + 124) + 8;

        _fps.SetBounds(_col1, y, _colW, 62);
        _budget.SetBounds(_col2, y, _colW, 62);
        y += 72;

        _preview.SetBounds(Pad, y + 18, Width - Pad * 2, 44);
        y += 18 + 44 + 14;

        int bx = Pad;
        foreach (var btn in new[] { _launch, _save, _copy, _keys, _openDir, _openHome, _heap, _cache, _doctor })
        {
            btn.MinWidth = 96;
            btn.SyncWidth();
            if (bx + btn.Width > Width - Pad) { bx = Pad; y += 52; }
            btn.SetBounds(bx, y, btn.Width, 44);
            bx += btn.Width + 10;
        }
        // 按钮可能换行，下面几行说明文字从按钮区底部接着排，不再用写死的算术
        _buttonsBottom = y + 44;
    }

    public override void OnShown()
    {
        var cfg = Host.Config;
        _seriesS.Checked = cfg.LarpSeriesS;
        _intro.Checked = cfg.LarpIntro;
        _trainer.Checked = cfg.LarpTrainer;
        var (fr, sb, exists) = LarpOptions.Read(cfg);
        _fps.Value = fr;
        _budget.Value = sb;
        var (taa, texDetail, sExists) = LarpSettings.Read(cfg);
        _taa.Value = taa;
        _texDetail.Value = texDetail;
        if (!sExists) Logger.Warn(LeiMeng.Core.I18n.T("没找到 larp 的 settings.ini（larp 至少跑过一次后才会生成，画质两项改不到）"));
        var (ok, _) = LarpGuard.Query(cfg);
        _heapText = ok ? "着色器堆：已就位（1024 MiB）" : "着色器堆：未设置 → 点「修复着色器堆」，否则进游戏必 Device Removed";
        LayoutContent();
        UpdatePreview();
        if (!exists)
            Logger.Warn(LeiMeng.Core.I18n.T("没找到 ") + LarpOptions.FileOf(cfg) + LeiMeng.Core.I18n.T("（点「保存参数」会照 larp 的格式新建一份）"));
    }

    /// <summary>界面上的开关 → options.ini（只写 frame_rate / stream_budget 两行）+ 配置里的 Series S / 开场动画。</summary>
    private string SaveAll(bool loud)
    {
        var cfg = Host.Config;
        cfg.LarpSeriesS = _seriesS.Checked;
        cfg.LarpIntro = _intro.Checked;
        cfg.LarpTrainer = _trainer.Checked;
        cfg.Save();
        var (ok, msg) = LarpOptions.Write(cfg, _fps.Value, _budget.Value);
        if (ok) { if (loud) { Logger.Ok(msg); Host.SetStatus(msg); } }
        else { Logger.Error(msg); Host.SetStatus(msg); }
        // v1.28.9：抗锯齿与贴图档位写 larp 自己的 settings.ini（那份文件 F10 菜单也在改，逐行原地写）
        var (sok, smsg) = LarpSettings.Write(cfg, _taa.Value, _texDetail.Value);
        if (sok) Logger.Write("✓ " + smsg); else Logger.Warn("× " + smsg);
        // v1.33.2-hotfix7：手动点「保存参数」就按开关把修改器装上 / 撤走 ——
        // 关掉开关的人多半不会再点启动，等启动那一下太晚了。
        if (loud)
        {
            var modsDir = string.IsNullOrWhiteSpace(cfg.LarpDir) ? cfg.LarpHome : cfg.LarpDir;
            var (tok, tmsg) = cfg.LarpTrainer ? ModInjector.DeployToLarp(modsDir) : ModInjector.RemoveFromLarp(modsDir);
            Logger.Write((tok ? "✓ " : "× ") + "[larp] " + tmsg);
        }
        UpdatePreview();
        return msg;
    }

    private string BuildCommandLine()
    {
        var cfg = Host.Config;
        return "larp.exe " + BuildArgs();
    }

    private string BuildArgs()
    {
        var title = Path.Combine(Host.Config.ResolvedGameDir(), AppPaths.GameExeName);
        var parts = new List<string> { "run", "\"" + title + "\"", "--execute" };
        if (_seriesS.Checked) { parts.Add("--console"); parts.Add("series-s"); }
        if (!string.Equals(_budget.Value, "default", StringComparison.OrdinalIgnoreCase))
        {
            parts.Add("--stream-budget");
            parts.Add(_budget.Value);
        }
        parts.Add("--");
        if (!_intro.Checked) parts.Add("-skipToIIS");
        return string.Join(" ", parts);
    }

    private void UpdatePreview()
    {
        _preview.Text = BuildCommandLine();
    }

    private void Launch()
    {
        var cfg = Host.Config;
        Logger.Info(LeiMeng.Core.I18n.T("▶ 点击：原生启动 larp"));
        if (!File.Exists(LauncherActions.LarpExe(cfg)))
        {
            Logger.Error(LeiMeng.Core.I18n.T("没找到 larp.exe：") + LauncherActions.LarpExe(cfg) + LeiMeng.Core.I18n.T("（先在下面填对程序目录）"));
            Host.SetStatus(LeiMeng.Core.I18n.T("larp 未就位 · 检查程序目录"));
            Host.Alert(LeiMeng.Core.I18n.T("这个目录里没有 larp.exe：\n") + LauncherActions.LarpExe(cfg)
                + LeiMeng.Core.I18n.T("\n\n先在下面把「程序目录」填对，或者回上一页点「立即更新」自动装一份。"));
            return;
        }
        SaveAll(false);
        // 着色器堆没设就先设（需要一次 UAC），否则进世界就 exit -2005270523
        var (heapOk, heapMsg) = LarpGuard.Query(cfg);
        if (!heapOk)
        {
            Logger.Warn(LeiMeng.Core.I18n.T("着色器堆没设：") + heapMsg);
            heapOk = LarpGuard.Ensure(cfg).ok;
            _heapText = heapOk ? "着色器堆：已就位（1024 MiB）" : "着色器堆：设置失败（可手动跑 larp.exe nv-profile --mb 1024）";
            Invalidate();
        }
        // v1.28.6：走 larp 自己的 series-s.cmd / series-x.cmd（bin\launch.ps1），
        // 参数与 LARP_* 环境变量都由它自己按 options.ini 决定，启动器不再代拼命令行。
        var dir = string.IsNullOrWhiteSpace(cfg.LarpDir) ? cfg.LarpHome : cfg.LarpDir;
        // v1.28.7：larp 自带 mods\ DLL/ASI 加载器 —— 开了「装蕾萌修改器」就把宿主 + 雷萌桥摆进去，
        // 游戏内按 F5 呼出（实测可用；走注入会 0x887A0004 闪退，走它自己的 loader 不会）。
        var (mok, mmsg) = _trainer.Checked ? ModInjector.DeployToLarp(dir) : ModInjector.RemoveFromLarp(dir);
        Logger.Write((mok ? "✓ " : "× ") + "[larp] " + mmsg);
        var script = System.IO.Path.Combine(dir, cfg.LarpSeriesS ? "series-s.cmd" : "series-x.cmd");
        // v1.33.7 补丁8：launch.ps1 会先删掉继承来的 LARP_*，DRED 只有写进脚本才留得住
        var (dok, dmsg) = LarpGpuDiag.PatchLaunchScript(dir);
        Logger.Write((dok ? "✓ " : "× ") + "[larp] " + dmsg);
        var (nok, nmsg) = NativeLaunch.RunScript(script);
        if (nok) { Logger.Ok(nmsg); Host.SetStatus(LeiMeng.Core.I18n.T("larp 原生启动已开始（") + System.IO.Path.GetFileName(script) + "）"); }
        else { Logger.Error(nmsg); Host.SetStatus(nmsg); Host.Alert(LeiMeng.Core.I18n.T("larp 没能启动：\n") + nmsg); }
    }

    /// <summary>v1.28.0：一键自检。着色器堆没设、缓存是空的、窗口不在前台、TDR 太短，
    /// 这四件事任何一件都会让人以为「进游戏卡死了」，所以放在启动前一键看清。</summary>
    private void ShowDoctor()
    {
        SaveAll(false);
        var rep = LarpDoctor.Run(Host.Config);
        if (rep.Ok) { Logger.Ok(LeiMeng.Core.I18n.T("larp 自检：全部通过")); Host.SetStatus(LeiMeng.Core.I18n.T("自检通过 · 可以启动")); }
        else { Logger.Warn(LeiMeng.Core.I18n.T("larp 自检发现 ") + rep.Warnings + LeiMeng.Core.I18n.T(" 项问题")); Host.SetStatus(LeiMeng.Core.I18n.T("自检发现 ") + rep.Warnings + LeiMeng.Core.I18n.T(" 项要处理")); }
        MessageBox.Show(rep.Text(), LeiMeng.Core.I18n.T("larp 进游戏前自检"), MessageBoxButtons.OK,
            rep.Ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        Invalidate();
    }

    /// <summary>v1.28.6：还原成 larp 自己的原生按键设置 —— 它没有独立界面，原生入口就是 controls.ini。
    /// 文件不在就按 controls.example.ini 生成（缺了它 larp 退回内置默认，按 M 不出地图、空格不跳），
    /// 然后用系统默认编辑器打开给用户改；启动器不再套自己的手柄对话框。</summary>
    private void OpenKeys()
    {
        try
        {
            var dir = string.IsNullOrWhiteSpace(Host.Config.LarpDir) ? Host.Config.LarpHome : Host.Config.LarpDir;
            InputMap.LarpDir = dir;
            var (eok, emsg) = InputMap.EnsureLarpControls(dir);
            Logger.Write((eok ? "✓ " : "× ") + emsg);
            // v1.28.6：还原成 larp 自己的键位文件（它没有独立的按键界面，controls.ini 就是它的原生入口）
            var ini = System.IO.Path.Combine(dir, "controls.ini");
            var (fok, fmsg) = NativeLaunch.OpenFile(ini);
            Logger.Write((fok ? "✓ " : "× ") + fmsg);
            Host.SetStatus(fok ? LeiMeng.Core.I18n.T("已打开 larp 原生键位 controls.ini · 游戏内 F10 是画质设置") : fmsg);
        }
        catch (Exception ex)
        {
            Logger.Error(LeiMeng.Core.I18n.T("打开按键设置失败：") + ex);
            Host.SetStatus(LeiMeng.Core.I18n.T("打开按键设置失败，详见日志窗口"));
        }
    }

    private void ClearCache()
    {
        var cfg = Host.Config;
        LarpCache.IsStale(cfg, out var detail);
        var q = MessageBox.Show(
            LeiMeng.Core.I18n.F("要清空 larp 的着色器 / 管线缓存吗？\n\n{0}\n\n上游文档写明：换显卡驱动或换 larp.exe 之后必须删掉 cache，否则旧的管线 blob 会让画面出现阶梯状马赛克、灰块和明暗跳。\n删完下次启动要重新编译约 8 万条管线（10–15 分钟），窗口顶部有进度条，编完之前游戏不接受按键。\n存档在 data\\，不受影响。\n\n清空前请先关掉 larp。", (detail)),
            LeiMeng.Core.I18n.T("清空 larp 管线缓存"), MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
        if (q != DialogResult.Yes) return;
        var (ok, msg) = LarpCache.Clear(cfg);
        if (ok) Logger.Write("✓ [larp] " + msg); else Logger.Warn("× [larp] " + msg);
        MessageBox.Show(msg, LeiMeng.Core.I18n.T("清空 larp 管线缓存"), MessageBoxButtons.OK,
            ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        Invalidate();
    }

    private void FixHeap()
    {
        var (ok, msg) = LarpGuard.Ensure(Host.Config);
        _heapText = ok ? "着色器堆：已就位（1024 MiB）" : "着色器堆：" + msg;
        if (ok) { Logger.Ok(msg); Host.SetStatus(msg); } else { Logger.Error(msg); Host.SetStatus(msg); }
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        Theme.Quality(g);

        int y = _toggleY;
        Theme.DrawText(g, "按 Series S 跑（8 G 卡更稳）", Theme.Font(9f), Theme.Dim, new RectangleF(_col1, y + 4, 288, 24));
        y += 36;
        Theme.DrawText(g, "保留开场动画（默认跳过）", Theme.Font(9f), Theme.Dim, new RectangleF(_col1, y + 4, 288, 24));
        y += 36;
        Theme.DrawText(g, "装蕾萌修改器（游戏内 F5）", Theme.Font(9f), Theme.Dim, new RectangleF(_col1, y + 4, 288, 24));

        int hy = _buttonsBottom > 0 ? _buttonsBottom : ContentTop + 300;
        Theme.DrawText(g, _heapText, Theme.Font(8.4f), _heapText.Contains("已就位") ? Theme.Ok : Theme.Warn,
            new RectangleF(Pad, hy + 14, Width - Pad * 2, 20));
        Theme.DrawText(g, I18n.T("游戏内：F9 性能面板 · F10 设置菜单 · F7 第一人称 · 键位写 ") + Path.Combine(Host.Config.LarpHome, "controls.ini"),
            Theme.Font(8f), Theme.Mute, new RectangleF(Pad, hy + 34, Width - Pad * 2, 20));
        Theme.DrawText(g, I18n.T("日志：") + LauncherActions.LarpLogPath(Host.Config),
            Theme.Font(7.6f), Theme.Dim, new RectangleF(Pad, hy + 52, Width - Pad * 2, 18));
    }
}
