using LeiMeng.Controls;
using LeiMeng.Core;

namespace LeiMeng.Pages;

public sealed class DarnerPage : PageBase
{
    private readonly ToggleSwitch _seriesS, _preload;
    private readonly ComboField _res, _dlss, _fg, _fps, _fgType;
    private readonly UiTextBox _preview;
    // v1.29.5：按钮顺序与 larp 页对齐（启动 → 保存 → 复制 → 按键 → 程序目录 → 数据目录 → 着色器堆 → 清空缓存 → 自检）
    private readonly UiButton _launch, _save, _copy, _keys, _openApp, _openHome, _heap, _cache, _doctor;

    private int _col1, _col2, _colW, _toggleY, _buttonsBottom;

    public DarnerPage(MainForm host) : base(host)
    {
        Title = "Darner";
        Subtitle = "tyr0nsur/Darner · Xbox Series 模拟器 · DLSS 超分 + 帧生成";

        _seriesS = new ToggleSwitch();
        _preload = new ToggleSwitch();
        Controls.Add(_seriesS);
        Controls.Add(_preload);

        _res = Combo("输出分辨率", new[] { "1440", "1080to1440", "4k" });
        _dlss = Combo("DLSS 模式", new[] { "quality", "dlaa", "balanced", "performance", "ultraperformance", "off" });
        _fg = Combo("帧生成倍数", new[] { "关", "2", "3", "4" });
        _fps = Combo("帧率上限", new[] { "1000", "30", "60", "120" });
        _fgType = Combo("帧生成类型", new[] { "auto", "dlss", "fsr", "fsr4" });

        _preview = new UiTextBox { Height = 44 };
        _preview.Inner.ReadOnly = true;
        _preview.Inner.Font = Theme.Mono(9f);
        Controls.Add(_preview);

        // v1.28.6：还原成 Darner 自己的 Start-Darner.cmd（-SeriesS/-Res/-Dlss/-FrameGen 一套原生开关）
        _launch = new UiButton { Text = "原生启动 Darner", Style = UiButton.Kind.Primary, IconKind = "play", Height = 44 };
        _launch.Click += (_, _) => Launch();
        _save = new UiButton { Text = "保存参数", Style = UiButton.Kind.Ghost, IconKind = "check", Height = 44 };
        _save.Click += (_, _) => { SaveArgs(); Logger.Ok(LeiMeng.Core.I18n.T("Darner 参数已保存：") + Host.Config.DarnerArgs); Host.SetStatus(LeiMeng.Core.I18n.T("Darner 参数已保存")); };
        _copy = new UiButton { Text = "复制命令", Style = UiButton.Kind.Soft, IconKind = "box", Height = 44 };
        _copy.Click += (_, _) => { try { Clipboard.SetText(BuildCommandLine()); Logger.Ok(LeiMeng.Core.I18n.T("命令行已复制")); } catch { } };
        _openHome = new UiButton { Text = "数据目录", Style = UiButton.Kind.Ghost, IconKind = "folder", Height = 44 };
        _openHome.Click += (_, _) => LauncherActions.OpenFolder(Host.Config.DarnerHome);
        _openApp = new UiButton { Text = "程序目录", Style = UiButton.Kind.Ghost, IconKind = "folder", Height = 44 };
        _openApp.Click += (_, _) => LauncherActions.OpenFolder(Host.Config.DarnerDir);
        // v1.28.5：层页内补齐三件事 —— 按键设置（不再回启动页）、修复管线库、进游戏前自检
        // v1.28.6：按键设置还原成 Darner 自己的 bindings.ini（另有游戏内 F1 → CONTROLS）
        _keys = new UiButton { Text = "原生按键设置", Style = UiButton.Kind.Ghost, IconKind = "sliders", Height = 44 };
        _keys.Click += (_, _) => OpenKeys();
        _heap = new UiButton { Text = "修复着色器堆", Style = UiButton.Kind.Ghost, IconKind = "spark", Height = 44 };
        _heap.Click += (_, _) => FixHeap();
        // v1.29.5：与 larp 页同位置的「清空管线缓存」（删 <DarnerHome>\cache）
        _cache = new UiButton { Text = "清空管线缓存", Style = UiButton.Kind.Ghost, IconKind = "trash", Height = 44 };
        _cache.Click += (_, _) => ClearCache();
        _doctor = new UiButton { Text = "进游戏前自检", Style = UiButton.Kind.Ghost, IconKind = "check", Height = 44 };
        _doctor.Click += (_, _) => ShowDoctor();

        foreach (var b in new[] { _launch, _save, _copy, _keys, _openApp, _openHome, _heap, _cache, _doctor }) Controls.Add(b);

        _seriesS.CheckedChanged += (_, _) => UpdatePreview();
        _preload.CheckedChanged += (_, _) => UpdatePreview();
        foreach (var c in new[] { _res, _dlss, _fg, _fps, _fgType })
            c.ValueChanged += (_, _) => UpdatePreview();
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
        _seriesS.SetBounds(_col1 + 312, y + 3, 46, 24);
        _preload.SetBounds(_col2 + 312, y + 3, 46, 24);
        y += 42;

        _res.SetBounds(_col1, y, _colW, 62);
        _dlss.SetBounds(_col2, y, _colW, 62);
        y += 66;
        _fg.SetBounds(_col1, y, _colW, 62);
        _fps.SetBounds(_col2, y, _colW, 62);
        y += 66;
        _fgType.SetBounds(_col1, y, _colW, 62);
        y += 72;

        _preview.SetBounds(Pad, y + 20, Width - Pad * 2, 44);
        y += 20 + 44 + 14;

        int bx = Pad;
        foreach (var b in new[] { _launch, _save, _copy, _keys, _openApp, _openHome, _heap, _cache, _doctor })
        {
            b.MinWidth = 96;
            b.SyncWidth();
            if (bx + b.Width > Width - Pad) { bx = Pad; y += 52; }
            b.SetBounds(bx, y, b.Width, 44);
            bx += b.Width + 10;
        }
        // v1.28.5：按钮会换行（8 个），底部两行说明从按钮区底部接着排，不再用写死的 Height-54
        _buttonsBottom = y + 44;
    }

    public override void OnShown()
    {
        var args = Host.Config.DarnerArgs ?? "";
        var tokens = args.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        _seriesS.Checked = tokens.Contains("--series-s");
        _preload.Checked = tokens.Contains("--preload");
        _res.Value = ValueOf(tokens, "--res") ?? "1080to1440";
        _dlss.Value = ValueOf(tokens, "--dlss") ?? "quality";
        var fg = ValueOf(tokens, "--framegen");
        _fg.Value = fg ?? "关";
        _fps.Value = ValueOf(tokens, "--fps") ?? "1000";
        _fgType.Value = ValueOf(tokens, "--fg-type") ?? "auto";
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
        if (_seriesS.Checked) parts.Add("--series-s");
        parts.Add("--res"); parts.Add(_res.Value);
        parts.Add("--dlss"); parts.Add(_dlss.Value);
        if (_fg.Value != "关") { parts.Add("--framegen"); parts.Add(_fg.Value); }
        if (_fg.Value != "关") { parts.Add("--fg-type"); parts.Add(_fgType.Value); }
        if (_fps.Value != "1000") { parts.Add("--fps"); parts.Add(_fps.Value); }
        if (_preload.Checked) parts.Add("--preload");
        // v1.23.0：黑闪的真因是 darner.exe 自带的贴图回收线对 8 GB 卡太紧 ——
        //   它默认 DARNER_TEXTURE_SOFT_MB=3000，贴图一过 3 GB 就把「闲置一会儿」的丢掉；
        //   这张卡常态跑到 4 GB，于是贴图被反复丢掉又重传，上传完之前槽位是空的 = 人物皮肤和场景黑闪。
        //   下面几条把回收线整体放宽，并取消手传显存预算：让 darner 按 Windows 给的预算留 512 MB 余量
        //   （手传 6144 时 park 线被压到 5529，反而更容易把贴图踢出去）。实测只有这一组做到「不黑」。
        //   另外 DARNER_SHOW_NEW_LATER 必须留在默认 on：设 0 等于新贴图没上传完时槽位也不保留旧贴图 → 黑块。
        //   DARNER_RIPE_BLOCKS 每个 64 MB，设太大会挤爆 8 GB 卡，v1.21.0 已从 12 降到 4。
        // v1.23.1：开船 / 结束载具时还会闪黑 —— 那是「从没显示过的贴图」（水面、整条海岸线一次涌进来）在首次上传
        //   完成前槽位本来就是空的，KEEP_SHOWN 没有旧贴图可留。darner 为此专门留了首传余量（默认 128 MB 已经顶满 512），
        //   另有一块只给首传用的固定余量 DARNER_FACE_HEADROOM_MB（默认 256，上限 512），把它也顶满。
        //   SOFT_MB 顺带 6000 → 6400：不手传预算时 Windows 给 7123、留 512 余量后 park 线是 6410，
        //   6000 比这条线低 400 MB，等于白白提前丢贴图。
        // v1.23.3：上面这两条在 v1.23.1/1.23.2 里顶得太满，8 GB 卡反而被挤爆 ——
        //   运行日志实测 in use 6940 MB，而 Windows 给的预算在 6725–7115 之间来回抖，
        //   于是「no room for」2571 次、逐出 268 次（贴图被踢掉重传 = 皮肤又黑闪），
        //   最后 23:53:43 一次提交卡了 64239 ms 被 TDR 判死（0x887A0006）= 开车未响应。
        //   现在总天花板压到 5000 + 256 + 256 ≈ 5.5 GB，逐出线回到 90% / 84%，
        //   让贴图始终待在预算下方，宁可偶尔糊一点，也不要踢出去重传再卡死。
        // v1.23.5：第一章结束回家存档时卡死 —— 崩溃日志里卡的是 63916 ms（被 60 秒 TDR 判死），
        //   崩溃那一刻实测卡上 6713/7108 MB（94%）、PC 侧共享显存 10421 MB，等于一直在逐出与分页之间打转。
        //   SOFT 5000 → 4600：留住常用的、少留闲置的，把 PC 侧那 10 GB 副本压下来，减少存档那一瞬的换入换出。
        //   天花板仍在 4600 + 256 + 256 ≈ 5.1 GB，比 v1.23.3 的 5.5 GB 更保守，逐出线 93/86 不动（那组不黑）。
        parts.Add("--set"); parts.Add("DARNER_TEXTURE_SOFT_MB=4600");
        parts.Add("--set"); parts.Add("DARNER_FACE_HEADROOM_MB=256");
        // v1.23.2：植物（细碎 alpha 面片）闪烁 —— 逐条排除后的结论是 DLSS 重建那一侧：
        //   balanced / quality 都闪，--dlss off 立刻不闪；换到最新一代 transformer 模型（preset k）就稳了。
        //   preset 只影响用哪代 DLSS 模型，不动分辨率，因此不损失帧数。
        parts.Add("--set"); parts.Add("DARNER_DLSS_PRESET=k");
        // v1.23.4：减小天花板之后仍有 no room for 563 次 / 逐出 309 次（皮肤照旧黑闪）——
        //   因为瓶颈不在「软线」，而在首传额度：DARNER_TEXTURE_FIRST_UPLOAD_WINDOW_MB 默认取
        //   「卡的空闲余量」，卡一满余量≈0，于是每帧只肯放一点点首传，人脸/皮肤贴图就长时间黑着等。
        //   现在固定给 768 MB / 1000 ms 的窗口（原来 5 秒摊一点点），并收回 256 MB 预留余量、
        //   打开小贴图 4 KB 步长打包，逐出线回到 93 / 86 少踢一点。
        parts.Add("--set"); parts.Add("DARNER_TEXTURE_FIRST_UPLOAD_WINDOW_MB=768");
        parts.Add("--set"); parts.Add("DARNER_TEXTURE_FIRST_UPLOAD_WINDOW_MS=1000");
        parts.Add("--set"); parts.Add("DARNER_SMALL_CARD_HEADROOM_MB=256");
        parts.Add("--set"); parts.Add("DARNER_POOL_SMALL=1");
        parts.Add("--set"); parts.Add("DARNER_SLOT_EVICT_PERCENT=93");
        parts.Add("--set"); parts.Add("DARNER_SLOT_EVICT_LOW_PERCENT=86");
        parts.Add("--set"); parts.Add("DARNER_KEEP_SHOWN=2");
        parts.Add("--set"); parts.Add("DARNER_TEXTURE_FIRST_UPLOAD_MB=256");
        parts.Add("--set"); parts.Add("DARNER_TEXTURE_CATCHUP_FULL=1");
        parts.Add("--set"); parts.Add("DARNER_TEXTURE_AWAY_MS=8000");
        parts.Add("--set"); parts.Add("DARNER_RIPE_BLOCKS=4");
        return string.Join(' ', parts);
    }

    private string BuildCommandLine()
    {
        var exe = LauncherActions.DarnerExe(Host.Config);
        return "set DARNER_HOME=" + Host.Config.DarnerHome + " && \"" + exe + "\" play " + BuildArgs();
    }

    private void UpdatePreview() => _preview.Text = "darner.exe play " + BuildArgs();

    private void SaveArgs()
    {
        Host.Config.DarnerArgs = BuildArgs();
        Host.Config.Save();
        UpdatePreview();
    }

    private void Launch()
    {
        var cfg = Host.Config;
        var exe = LauncherActions.DarnerExe(cfg);
        if (!File.Exists(exe))
        {
            Logger.Error(LeiMeng.Core.I18n.T("未找到 darner.exe：") + exe);
            Host.SetStatus(LeiMeng.Core.I18n.T("Darner 未安装 · 看「游戏与工具更新」里的下载"));
            return;
        }
        SaveArgs();
        // v1.28.6：走 Darner 自己的 Start-Darner.cmd —— 它自己设 DARNER_HOME / DARNER_GAME_DIR /
        // STREAMLINE 目录并拼 darner.exe play，启动器只把这页的选项翻成它的原生开关。
        var dir = string.IsNullOrWhiteSpace(cfg.DarnerDir) ? AppPaths.LayerDir("Darner") : cfg.DarnerDir;
        var script = System.IO.Path.Combine(dir, "Start-Darner.cmd");
        // --set NAME=VALUE 不能走 .cmd 的传参（cmd 会把等号吃掉，变成 --set NAME VALUE），
        // 改写成临时 .cmd 里的 set "NAME=VALUE" —— darner 读环境变量的优先级最高，与 --set 等价。
        var (argsText, envPairs) = SplitDarnerArgs(cfg.DarnerArgs);
        var (nok, nmsg) = NativeLaunch.RunScriptWithEnv(script, argsText, envPairs, "darner");
        if (nok) { Logger.Ok(nmsg); Host.SetStatus(LeiMeng.Core.I18n.T("Darner 原生启动已开始（Start-Darner.cmd）")); }
        else { Logger.Error(nmsg); Host.SetStatus(nmsg); }
    }

    /// <summary>v1.28.6：把 darner.exe 的开关翻成 Start-Darner.cmd 认的 -SeriesS / -Res / -Dlss / -Fps /
    /// -FrameGen / -FgType / -Preload；--set NAME=VALUE 单独拎出来走环境变量（cmd 传参会吃掉等号），
    /// 认不出的原样接在 darner.exe 后面。</summary>
    private static (string args, List<(string Name, string Value)> env) SplitDarnerArgs(string? args)
    {
        var outp = new List<string>();
        var env = new List<(string, string)>();
        var t = (args ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < t.Length; i++)
        {
            switch (t[i])
            {
                case "--set":
                    if (i + 1 < t.Length)
                    {
                        var kv = t[++i];
                        var eq = kv.IndexOf('=');
                        if (eq > 0) env.Add((kv.Substring(0, eq), kv.Substring(eq + 1)));
                        else outp.Add(kv);
                    }
                    break;
                case "--series-s": outp.Add("-SeriesS"); break;
                case "--series-x": break;
                case "--res": if (i + 1 < t.Length) { outp.Add("-Res"); outp.Add(t[++i]); } break;
                case "--dlss": if (i + 1 < t.Length) { outp.Add("-Dlss"); outp.Add(t[++i]); } break;
                case "--fps": if (i + 1 < t.Length) { outp.Add("-Fps"); outp.Add(t[++i]); } break;
                case "--framegen": if (i + 1 < t.Length) { outp.Add("-FrameGen"); outp.Add(t[++i]); } break;
                case "--fg-type": if (i + 1 < t.Length) { outp.Add("-FgType"); outp.Add(t[++i]); } break;
                case "--preload": outp.Add("-Preload"); break;
                default: outp.Add(t[i]); break;
            }
        }
        return (string.Join(" ", outp), env);
    }

    /// <summary>v1.28.6：还原成 Darner 自己的原生按键设置 —— bindings.ini 用系统默认编辑器打开，
    /// 游戏内还有它自己的 F1 → CONTROLS 页。启动器不再套自己的手柄对话框。</summary>
    private void OpenKeys()
    {
        try
        {
            // v1.28.6：还原成 Darner 自己的 bindings.ini（数据目录里那份优先，其次程序目录）
            var cfg = Host.Config;
            var path = NativeLaunch.FirstExisting(
                System.IO.Path.Combine(cfg.DarnerHome ?? "", "bindings.ini"),
                System.IO.Path.Combine(cfg.DarnerDir ?? "", "bindings.ini"));
            if (path == null)
            {
                Logger.Error(LeiMeng.Core.I18n.T("没找到 Darner 的 bindings.ini（数据目录与程序目录都没有）"));
                Host.SetStatus(LeiMeng.Core.I18n.T("没找到 Darner 原生键位 bindings.ini"));
                return;
            }
            var (fok, fmsg) = NativeLaunch.OpenFile(path);
            Logger.Write((fok ? "✓ " : "× ") + fmsg);
            Host.SetStatus(fok ? LeiMeng.Core.I18n.T("已打开 Darner 原生键位 bindings.ini · 游戏内 F1 → CONTROLS 也能改") : fmsg);
        }
        catch (Exception ex)
        {
            Logger.Error(LeiMeng.Core.I18n.T("打开按键设置失败：") + ex);
            Host.SetStatus(LeiMeng.Core.I18n.T("打开按键设置失败，详见日志窗口"));
        }
    }

    /// <summary>v1.28.5：管线库坏了（0 字节 / 拒绝访问 / 上次崩掉时写坏）就丢掉重建。</summary>
    private void ClearCache()
    {
        var cfg = Host.Config;
        DarnerCache.IsStale(cfg, out var detail);
        var q = MessageBox.Show(
            "要清空 Darner 的管线 / 着色器缓存吗？\n\n" + detail + "\n\n" +
            "换 Darner 版本或显卡驱动之后旧缓存会让画面出灰块、方块阴影，删掉最省事。\n" +
            "删完下次启动要重新编译着色器，头几十秒会卡。存档在 Darner-Data\\data，不受影响。\n\n清空前请先关掉 Darner。",
            "清空 Darner 管线缓存", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
        if (q != DialogResult.Yes) return;
        var (ok, msg) = DarnerCache.Clear(cfg);
        if (ok) Logger.Write("✓ [Darner] " + msg); else Logger.Warn("× [Darner] " + msg);
        MessageBox.Show(msg, LeiMeng.Core.I18n.T("清空 Darner 管线缓存"), MessageBoxButtons.OK,
            ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        Invalidate();
    }

    private void FixHeap()
    {
        var r = MessageBox.Show(
            "把 Darner 的管线库丢掉、下次启动从头重建？\n\n"
            + "重建约 1–2 分钟（3400+ 条管线），这期间画面可能黑着不动，是正常的。\n"
            + "只删 cache 里的管线库，不动存档。",
            "修复 Darner 着色器堆", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (r != DialogResult.Yes) return;
        var msg = DarnerGuard.ForceRebuild(Host.Config);
        if (msg != null && msg.StartsWith(LeiMeng.Core.I18n.T("已丢弃"))) { Logger.Warn(msg); Host.SetStatus(msg); }
        else { Logger.Info(msg ?? LeiMeng.Core.I18n.T("没有动管线库")); Host.SetStatus(msg ?? LeiMeng.Core.I18n.T("没有动管线库")); }
        Invalidate();
    }

    /// <summary>v1.28.5：进游戏前自检（仿 larp 的十项，换成这一层真正会踩的坑）。</summary>
    private void ShowDoctor()
    {
        SaveArgs();
        var rep = DarnerDoctor.Run(Host.Config);
        if (rep.Ok) { Logger.Ok(LeiMeng.Core.I18n.T("Darner 自检：全部通过")); Host.SetStatus(LeiMeng.Core.I18n.T("自检通过 · 可以启动")); }
        else { Logger.Warn(LeiMeng.Core.I18n.T("Darner 自检发现 ") + rep.Warnings + LeiMeng.Core.I18n.T(" 项问题")); Host.SetStatus(LeiMeng.Core.I18n.T("自检发现 ") + rep.Warnings + LeiMeng.Core.I18n.T(" 项要处理")); }
        MessageBox.Show(rep.Text(), LeiMeng.Core.I18n.T("Darner 进游戏前自检"), MessageBoxButtons.OK,
            rep.Ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        Theme.Quality(g);

        Theme.DrawText(g, "Series S 模式（720p 内部渲染）", Theme.Font(9f), Theme.Dim, new RectangleF(_col1, _toggleY + 4, 300, 24));
        Theme.DrawText(g, "启动前预编译着色器", Theme.Font(9f), Theme.Dim, new RectangleF(_col2, _toggleY + 4, 300, 24));

        int y = _toggleY + 42;
        int labelY = y + 3 * 66 + 2;
        Theme.DrawText(g, "命令预览（实际传给 darner.exe 的参数）", Theme.Font(8.5f), Theme.Mute, new RectangleF(Pad, labelY, 400, 18));

        int by = _buttonsBottom > 0 ? Math.Max(_buttonsBottom + 10, Height - 54) : Height - 54;
        Theme.DrawText(g, "提示：Darner 是同一引擎改名后的新版，设置项与存档兼容；F1 是游戏内设置菜单，F3 是统计面板。",
            Theme.Font(8.5f), Theme.Mute, new RectangleF(Pad, by, Width - Pad * 2, 20));
        Theme.DrawText(g, "DARNER_HOME = " + Host.Config.DarnerHome + "   ·   DARNER_GAME_DIR = " + Host.Config.ResolvedGameDir(),
            Theme.Mono(8.5f), Theme.Mute, new RectangleF(Pad, by + 20, Width - Pad * 2, 18));
    }
}
