using System.Drawing.Drawing2D;
using LeiMeng.Controls;
using LeiMeng.Core;

namespace LeiMeng.Pages;

public sealed class LaunchPage : PageBase
{
    private readonly HeroBanner _hero;
    private readonly UiButton _boot, _detect, _editKeys, _refreshHw;
    private readonly UiButton _full;          // v1.8.4 全屏开关（v1.9.0 删掉帧率开关）
    private readonly UiButton _diag, _clean;  // v1.34.6（用户 m37756）：诊断（电脑体检）/ 清理（下载与备份）—— 顶掉原来的「开场」按钮
    private readonly UiCombo _mode;
    private readonly TextBox _log;
    private readonly PluginManager _pluginMgr = new();
    private InputMap _input = InputMap.Load();
    private BootPick _pick = new();
    private GameVersionInfo _ver = new();
    private HardwareInfo _hw = HardwareInfo.Load();
    private PerfVerdict _perf = new();
    private int _saves;
    private int _compatOk;
    private string _compatLine = "—";
    private static readonly string[] CompatAll = AutoBoot.Choices.Select(c => c.name).ToArray();
    private bool _hwBusy;
    private static readonly Dictionary<string, string> ModeByName =
        AutoBoot.Choices.ToDictionary(c => c.name, c => c.mode);

    private const int HeroH = 130;   // v1.33.8：窗口按屏幕算高（用户 m33056 第 1 条），几块固定高度一起压，给日志腾地方
    private const int RightW = 320;
    // v1.33.8（用户 m33409 第 1 条）：硬件 5 行画到 y+181，190 的卡高会把性能条压在「硬盘」上，
    // 卡加高到 228、性能条贴卡底（HwH-42 = 186），看起来就落回下方了。
    private const int HwH = 228;
    private const int KeysH = 50;

    public LaunchPage(MainForm host) : base(host)
    {
        Title = "启动游戏吧";
        Subtitle = "按本机硬件评估能不能跑 · 自动选兼容层 · 按键按 GTA6 控制方案复刻";

        _hero = new HeroBanner(host);
        Controls.Add(_hero);

        _boot = new UiButton { Text = "启动游戏", Style = UiButton.Kind.Primary, IconKind = "play", Height = 44 };
        _boot.Click += (_, _) => AutoLaunch();
        Controls.Add(_boot);

        _detect = new UiButton { Text = "重新识别目录", Style = UiButton.Kind.Soft, IconKind = "refresh", Height = 44 };
        // v1.33.8：自动识别成功就照旧；没找到（或找到的目录不像游戏目录）就直接转手动选择，
        // 按用户 m33056 第 2 条，页面上不再单独放「手动选择」按钮。
        _detect.Click += (_, _) =>
        {
            var found = GameLocator.Detect();
            if (GameLocator.LooksLikeGame(found))
            {
                Host.Config.GameDir = found;
                Host.Config.Save();
                Logger.Info(LeiMeng.Core.I18n.T("重新识别游戏目录：") + found);
                RefreshData();
                return;
            }
            Logger.Warn(LeiMeng.Core.I18n.T("自动识别没找到游戏目录，转手动选择"));
            Host.SetStatus(LeiMeng.Core.I18n.T("自动识别没找到游戏目录 · 请手动选一个"));
            Host.Alert(LeiMeng.Core.I18n.T("自动识别没在常见位置找到 GTA6 游戏目录。\n\n接下来会打开文件夹选择框，选中那个放着 ") + AppPaths.GameExeName + LeiMeng.Core.I18n.T(" 的文件夹就行。"));
            PickGameDir();
        };
        Controls.Add(_detect);

        // v1.14.0：启动行为按钮按需求删掉 —— 每层只剩一条固定流程：
        // Darner = 静默起（控制台不出现）；Foxhound = 跳过欢迎/自动认路径/自动点开始游戏，等翻译完进游戏。
        // v1.20.0：全屏按钮从封面右上角挪到「重新识别目录」右边，和启动按钮同一行
        _full = new UiButton { Text = "全屏", Style = UiButton.Kind.Ghost, Height = 44, MinWidth = 84 };
        _full.Click += (_, _) => ToggleFull();
        Controls.Add(_full);

        // v1.34.6（用户 m37756）：开场按钮从这一页删掉（Vodka / LarpCity 两页各自还留着开场开关），
        // 换成「诊断」（电脑体检 + 运行库）与「清理」（下载器留下的版本包与旧备份）
        _diag = new UiButton { Text = "诊断", Style = UiButton.Kind.Ghost, Height = 44, MinWidth = 84 };
        _diag.Click += (_, _) => OpenDiagnose();
        Controls.Add(_diag);

        _clean = new UiButton { Text = "清理", Style = UiButton.Kind.Ghost, Height = 44, MinWidth = 84 };
        _clean.Click += (_, _) => OpenCleanup();
        Controls.Add(_clean);



        _refreshHw = new UiButton { Text = "重新检测", Style = UiButton.Kind.Ghost, IconKind = "refresh", Height = 28, MinWidth = 96 };
        _refreshHw.Click += (_, _) => LoadHardwareAsync(true);
        Controls.Add(_refreshHw);

        // v1.33.8：默认启动方式改 vodka —— 老配置里存着 larp 的一次性迁过来（vodka 已装才迁，否则保留玩家选的那层）
        var bootCfg = Host.Config;
        // v1.33.8 hotfix：加一次性标记 —— 否则每次启动都把玩家手动选的 Larp 改回 vodka
        if (!bootCfg.BootVodkaMigrated && string.Equals(bootCfg.BootChoice, "larp", StringComparison.OrdinalIgnoreCase) && AutoBoot.Available("vodka", bootCfg))
        {
            bootCfg.BootChoice = "vodka";
            bootCfg.BootVodkaMigrated = true;
            bootCfg.Save();
            Logger.Info(LeiMeng.Core.I18n.T("启动方式默认值改为 vodka（v1.33.8）"));
        }

        _mode = new UiCombo();
        _mode.Items(AutoBoot.Choices.Select(c => c.name));
        _mode.Value = AutoBoot.NameOf(Host.Config.BootChoice);
        _mode.ValueChanged += (_, _) =>
        {
            if (ModeByName.TryGetValue(_mode.Value, out var mode))
            {
                Host.Config.BootChoice = mode;
                // v1.15.0：用户要求「不弹 Foxhound 界面，直接开始游戏」—— 改回直跑 victory.exe，
                // 着色器翻译与管线编译由启动器自己的「正在翻译程序的着色器」进度板显示（Pages/WarmupDialog.cs）。
                if (mode == "foxhound")
                {
                    Host.Config.DirectLaunch = true;
                    Host.Config.PreWarmBeforeDirect = true;
                    Logger.Info(LeiMeng.Core.I18n.T("启动方式改为：Foxhound · 不弹 Foxhound 界面，直跑 victory.exe；先翻译着色器再进游戏"));
                }
                else
                {
                    Logger.Info(LeiMeng.Core.I18n.T("启动方式改为：") + _mode.Value);
                }
                Host.Config.Save();
                RefreshData();
            }
        };
        Controls.Add(_mode);

        _editKeys = new UiButton { Text = "编辑按键", Style = UiButton.Kind.Primary, IconKind = "sliders", Height = 30, MinWidth = 104 };
        _editKeys.Click += (_, _) =>
        {
            try
            {
                Logger.Info(LeiMeng.Core.I18n.T("[按键] 打开按键设置窗口"));
                using var dlg = new InputDialog(_input, Host);
                Logger.Info(LeiMeng.Core.I18n.T("[按键] 窗口已构造，开始 ShowDialog"));
                var r = dlg.ShowDialog(FindForm());
                Logger.Info(LeiMeng.Core.I18n.T("[按键] 窗口返回 ") + r);
                if (r == DialogResult.OK)
                {
                    _input = InputMap.Load();
                    Invalidate();
                }
            }
            catch (Exception ex)
            {
                Logger.Error(LeiMeng.Core.I18n.T("[按键] 打开按键设置失败：") + ex);
                Host.SetStatus(LeiMeng.Core.I18n.T("打开按键设置失败，详见日志窗口"));
            }
        };
        Controls.Add(_editKeys);

        // v1.33.8：按要求删掉「键位同步」按钮与功能（入口只在「编辑按键」）

        _log = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Panel,
            ForeColor = Color.FromArgb(150, Theme.Dim),
            Font = Theme.Mono(8.5f),
            ScrollBars = ScrollBars.Vertical,
            TabStop = false
        };
        Controls.Add(_log);

        Logger.Line += OnLogLine;
        Disposed += (_, _) => Logger.Line -= OnLogLine;

        _perf = PerfVerdict.Evaluate(_hw, AutoBoot.GpuPrimary, InstalledModes());
    }

    /// <summary>v1.33.8：已装的层（给性能评估取最好的那一层用）。</summary>
    private IEnumerable<string> InstalledModes() =>
        AutoBoot.Choices.Where(c => AutoBoot.Available(c.mode, Host.Config)).Select(c => c.mode);

    private void OnLogLine(string line)
    {
        if (!IsHandleCreated) return;
        BeginInvoke(() =>
        {
            _log.AppendText(line + Environment.NewLine);
            if (_log.Lines.Length > 200)
            {
                var kept = _log.Lines.Skip(_log.Lines.Length - 120).ToArray();
                _log.Lines = kept;
            }
        });
    }

    private int BtnY => ContentTop + HeroH + 10;
    private int HwY => BtnY + 54;
    private int KeysY => HwY + HwH + 10;
    private int LogY => KeysY + KeysH + 10;
    private int HeroW => Width - Pad * 2 - RightW - 20;

    // ---- v1.8.4：全屏 / 帧率 ----

    private void ToggleFull()
    {
        Host.Config.Fullscreen = !Host.Config.Fullscreen;
        Host.Config.Save();
        var r = WindowFx.ApplyFullscreen(Host.Config.Fullscreen);
        Logger.Info(LeiMeng.Core.I18n.T("[显示] 全屏 ") + (Host.Config.Fullscreen ? LeiMeng.Core.I18n.T("开") : LeiMeng.Core.I18n.T("关")) + " · " + r.message);
        Host.SetStatus((Host.Config.Fullscreen ? LeiMeng.Core.I18n.T("全屏已开 · ") : LeiMeng.Core.I18n.T("全屏已关 · ")) + r.message);
        RefreshToggles();
    }


    // v1.34.6（用户 m37756）：诊断按钮 —— 电脑体检 + 运行库，报告窗里可以复制全文
    private void OpenDiagnose()
    {
        try
        {
            using var dlg = new DiagnoseDialog(Host.Config);
            dlg.ShowDialog(FindForm());
            Logger.Info(LeiMeng.Core.I18n.T("[诊断] 体检完成"));
            Host.SetStatus(LeiMeng.Core.I18n.T("体检完成 · 报告里标着 [!] 的就是要处理的"));
        }
        catch (Exception ex)
        {
            Logger.Warn(LeiMeng.Core.I18n.T("[诊断] 体检失败：") + ex.Message);
            Host.SetStatus(LeiMeng.Core.I18n.T("体检没做完：") + ex.Message);
        }
    }

    // v1.34.6（用户 m37756）：清理按钮 —— updates 目录里的已下载版本包与旧备份，勾选删除
    private void OpenCleanup()
    {
        try
        {
            using var dlg = new CleanupDialog();
            dlg.ShowDialog(FindForm());
        }
        catch (Exception ex)
        {
            Logger.Warn(LeiMeng.Core.I18n.T("[清理] 打开失败：") + ex.Message);
            Host.SetStatus(LeiMeng.Core.I18n.T("清理窗没打开：") + ex.Message);
        }
    }

    /// <summary>v1.33.8：手动选游戏目录 —— 选完立刻校验是不是 GTA6 的目录，不像就提示但仍保留（有人目录结构怪）。</summary>
    private void PickGameDir()
    {
        using var dlg = new FolderBrowserDialog
        {
            Description = "选 GTA6 游戏目录（里面有 " + AppPaths.GameExeName + " 的那个文件夹）",
            UseDescriptionForTitle = true
        };
        var cur = Host.Config.GameDir;
        if (!string.IsNullOrWhiteSpace(cur) && Directory.Exists(cur)) dlg.SelectedPath = cur;
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
        Host.Config.GameDir = dlg.SelectedPath;
        Host.Config.Save();
        var looks = GameLocator.LooksLikeGame(dlg.SelectedPath);
        Logger.Info(LeiMeng.Core.I18n.T("[目录] 手动选定游戏目录：") + dlg.SelectedPath + (looks ? " · 已识别" : " · 没看到 " + AppPaths.GameExeName));
        Host.SetStatus(looks ? LeiMeng.Core.I18n.T("游戏目录已识别 · ") + dlg.SelectedPath : LeiMeng.Core.I18n.T("目录里没找到游戏 exe，确认一下：") + dlg.SelectedPath);
        if (!looks)
            Host.Alert(LeiMeng.Core.I18n.T("这个目录里没看到 ") + AppPaths.GameExeName + LeiMeng.Core.I18n.T("：\n") + dlg.SelectedPath
                + LeiMeng.Core.I18n.T("\n\n如果这是游戏的上一级文件夹，请再往里选一层（放 exe 的那个目录）。"));
        RefreshData();
    }

    private void RefreshToggles()
    {
        _full.Style = Host.Config.Fullscreen ? UiButton.Kind.Primary : UiButton.Kind.Ghost;
    }

    private void LayoutContent()
    {
        if (Width < 500) return;
        int heroW = HeroW;
        _hero.SetBounds(Pad, ContentTop, heroW, HeroH);

        _boot.MinWidth = 158;
        _boot.SyncWidth();
        _boot.SetBounds(Pad, BtnY, _boot.Width, 44);

        _detect.MinWidth = 128;
        _detect.SyncWidth();
        _detect.SetBounds(Pad + _boot.Width + 10, BtnY, _detect.Width, 44);

        // v1.20.0：全屏紧跟「重新识别目录」，高度与启动按钮对齐
        _full.SyncWidth();
        _full.SetBounds(_detect.Right + 10, BtnY, _full.Width, 44);

        // v1.34.6（用户 m37756）：诊断 / 清理 接在全屏右边（原来是「开场」）；窄窗口放不下就先藏「清理」再藏「诊断」
        _diag.SyncWidth();
        _clean.SyncWidth();
        int rightLimit = Pad + heroW - 4;
        int bx = _full.Right + 10;
        if (bx + _diag.MinWidth > rightLimit) _diag.Visible = false;
        else { _diag.Visible = true; _diag.SetBounds(bx, BtnY, _diag.Width, 44); bx = _diag.Right + 10; }
        if (!_diag.Visible || bx + _clean.MinWidth > rightLimit) _clean.Visible = false;
        else { _clean.Visible = true; _clean.SetBounds(bx, BtnY, Math.Min(_clean.Width, rightLimit - bx), 44); }

        _refreshHw.SyncWidth();
        _refreshHw.SetBounds(Pad + heroW - _refreshHw.Width - 16, HwY + 9, _refreshHw.Width, 28);
        RefreshToggles();

        int keysRight = Pad + heroW - 16;
        _editKeys.SyncWidth();
        _editKeys.SetBounds(keysRight - _editKeys.Width, KeysY + 8, _editKeys.Width, 30);

        int cardX = Width - Pad - RightW;
        _mode.SetBounds(cardX + 16, ContentTop + 74, RightW - 32, 30);

        _log.SetBounds(Pad + 14, LogY + 26, heroW - 28, Math.Max(26, Height - LogY - 20));
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        LayoutContent();
    }

    public override void OnShown()
    {
        _input = InputMap.Load();
        _mode.Value = AutoBoot.NameOf(Host.Config.BootChoice);
        RefreshData();
        LayoutContent();
        if (!_hw.Collected) LoadHardwareAsync(false);
    }

    private void LoadHardwareAsync(bool force)
    {
        if (_hwBusy) return;
        _hwBusy = true;
        _refreshHw.Text = "检测中…";
        Invalidate();
        Task.Run(() =>
        {
            var hw = HardwareInfo.Collect();
            BeginInvoke(() =>
            {
                _hwBusy = false;
                _refreshHw.Text = "重新检测";
                if (hw.Collected)
                {
                    hw.Save();
                    _hw = hw;
                    _perf = PerfVerdict.Evaluate(_hw, AutoBoot.GpuPrimary, InstalledModes());
                    Logger.Info(LeiMeng.Core.I18n.T("硬件信息已更新：") + _hw.CpuLine + " / " + _hw.GpuLine);
                }
                else
                {
                    Logger.Warn(LeiMeng.Core.I18n.T("硬件信息读取失败：") + (hw.Error.Length > 0 ? hw.Error : LeiMeng.Core.I18n.T("未知原因")));
                }
                Invalidate();
            });
        });
    }

    private void RefreshData()
    {
        var cfg = Host.Config;
        var game = cfg.ResolvedGameDir();
        cfg.GameDir = game;
        _ver = GameVersion.Detect(game);
        _pick = AutoBoot.Pick(cfg);
        try { _saves = SaveManager.Scan(cfg).Count; } catch { _saves = 0; }
        // v1.11.0：Mandy 下线，Foxhound / ReVIctory 并入「开源兼容层」一起统计（三项）
        // v1.33.8：按启动方式顺序统计（vodka 第一），已装的名字直接列出来，超出宽度只留前四个
        var installed = AutoBoot.Choices.Where(c => AutoBoot.Available(c.mode, cfg)).Select(c => c.name).ToList();
        _compatOk = installed.Count;
        _compatLine = installed.Count == 0
            ? LeiMeng.Core.I18n.T("还没有装兼容层 · 去「开源兼容层」页装一个")
            : string.Join(" · ", installed);   // v1.33.8：全部列出来，绘制时按宽度折行（用户 m33056 第 4 条）
        _perf = PerfVerdict.Evaluate(_hw, AutoBoot.GpuPrimary, InstalledModes());
        _hero.GameDir = game;
        _hero.Version = _ver.Version;
        _hero.Invalidate();
        _log.AppendText(LeiMeng.Core.I18n.F("· 游戏目录：{0}{1}", ((string.IsNullOrEmpty(game) ? LeiMeng.Core.I18n.T("未识别") : game)), (Environment.NewLine)));
        _log.AppendText(LeiMeng.Core.I18n.F("· 游戏版本：{0}（{1}）{2}", (_ver.Version), ((_ver.Source.Length > 0 ? _ver.Source : LeiMeng.Core.I18n.T("未识别"))), (Environment.NewLine)));
        _log.AppendText(LeiMeng.Core.I18n.F("· 启动层：{0}{1}", (_pick.Title), (Environment.NewLine)));
        _log.AppendText(LeiMeng.Core.I18n.F("· 性能评估：{0} · {1}{2}", (_perf.Grade), (_perf.Quality), (Environment.NewLine)));
        Invalidate();
        Host.SetStatus(string.IsNullOrEmpty(game) ? LeiMeng.Core.I18n.T("游戏目录未识别") : LeiMeng.Core.I18n.F("游戏 {0} · {1} · {2}", (_ver.Version), (_pick.Title), (_perf.Grade)));
    }

    /// <summary>v1.15.0：直跑 Foxhound 前先跑一遍 victory.exe shaders + warm，
    /// 用 WarmupDialog 显示「正在翻译程序的着色器」；Foxhound 换版本后只等这一次，跑完写标记文件。</summary>
    private void RunWarmupIfNeeded(AppConfig cfg)
    {
        if (!cfg.DirectLaunch || !cfg.PreWarmBeforeDirect) return;
        if (!FoxhoundDirect.Available(cfg) || !FoxhoundDirect.WarmNeeded(cfg)) return;
        Logger.Info(LeiMeng.Core.I18n.T("[预热] Foxhound 换过版本或还没预热过：先翻译着色器、编译管线，进度显示在「正在翻译程序的着色器」窗口里"));
        using var dlg = new WarmupDialog(cfg);
        dlg.ShowDialog(FindForm());
        if (dlg.Skipped) Logger.Warn(LeiMeng.Core.I18n.T("[预热] 用户选了「跳过等待」：预热在后台继续跑，游戏照常启动（画面可能还会闪）"));
    }

    private void AutoLaunch()
    {
        // v1.33.6：点了要留痕 —— 玩家说「没反应」时，日志里有没有这一行决定问题在界面还是在启动逻辑。
        Logger.Info(LeiMeng.Core.I18n.T("▶ 点击：启动游戏"));
        var cfg = Host.Config;
        var game = cfg.ResolvedGameDir();
        if (!GameLocator.LooksLikeGame(game))
        {
            Logger.Error(LeiMeng.Core.I18n.T("游戏目录未识别，请点「重新识别目录」或在 Foxhound 页设置"));
            Host.SetStatus(LeiMeng.Core.I18n.T("游戏目录未识别 · 先重新识别"));
            Host.Alert(LeiMeng.Core.I18n.T("还没有识别到游戏目录。\n\n点上面的「重新识别目录」，或者在「开源兼容层」页里手动指定游戏目录，再回来点「启动游戏」。"));
            return;
        }

        _pick = AutoBoot.Pick(cfg);
        if (!_pick.Ok)
        {
            Logger.Error(_pick.Reason);
            Host.SetStatus(_pick.Reason);
            Host.Alert(_pick.Reason + LeiMeng.Core.I18n.T("\n\n还没有可用的兼容层。\n去「开源兼容层」页，选一个层点「立即更新」装下来（推荐 larp：体积最小、最接近原版），\n装完回到这一页再点「启动游戏」。"));
            Host.ShowPage(1);
            return;
        }

        Logger.Info($"启动层：{_pick.Title} · {_pick.Reason}");
        Logger.Info($"性能评估：{_perf.Grade} · 建议 {_perf.Quality} · {_perf.Fps}");
        if (_pick.Mode is "fusion" or "foxhound")
            Logger.Info(LeiMeng.Core.I18n.T("Foxhound 直跑：先翻译着色器、编译管线（进度显示在「正在翻译程序的着色器」窗口里），完成后直接进游戏，不弹 Foxhound 自己的界面"));
        var dlls = _pluginMgr.EnabledInjectable().Select(p => p.Path).ToList();
        if (dlls.Count > 0)
        {
            Logger.Info($"将随游戏注入 {dlls.Count} 个内置菜单插件");
            TrainerService.LaunchAndInject(cfg, _pick.Mode, dlls);
            Host.SetStatus(_pick.Title + LeiMeng.Core.I18n.T(" · 已排队注入插件"));
            AfterLaunched();
            return;
        }

        // v1.15.0：Foxhound 直跑前先把着色器与管线翻好（只在新版本第一次启动时等一次）
        RunWarmupIfNeeded(cfg);

        // v1.31.0：自定义层 —— 直接起它自己的 exe（没有统一的参数约定）
        if (LayerStore.Find(_pick.Mode) is { } customLayer)
        {
            var (cok, cmsg, _) = LauncherActions.StartCustom(customLayer.ExePath, customLayer.InstallDir, customLayer.Name);
            if (cok) { Logger.Ok(cmsg); Host.SetStatus(cmsg); AfterLaunched(); }
            else { Logger.Error(cmsg); Host.SetStatus(cmsg); Host.Alert(LeiMeng.Core.I18n.T("自定义层没能启动：\n") + cmsg); }
            return;
        }

        var res = _pick.Mode switch
        {
            "fusion" => LauncherActions.StartFusion(cfg),
            "foxhound" => LauncherActions.StartFusion(cfg),
            "revictory" => LauncherActions.StartRevictory(cfg, cfg.RevictoryArgs),
            "larp" => LauncherActions.StartLarp(cfg),
            "vodka" => LauncherActions.StartVodka(cfg),   // v1.33.12：第五层
            "darner" => LauncherActions.StartDarner(cfg, cfg.DarnerArgs),
            "victory" => LauncherActions.StartVictory(cfg, cfg.VictoryArgs),
            _ => LauncherActions.StartFoxhound(cfg)
        };

        if (res.ok)
        {
            Logger.Ok(res.message);
            Host.SetStatus(res.message);
            WatchEarlyExit(res.process);   // v1.34.11：进程秒退也要让玩家看见原因
            AfterLaunched();
        }
        else
        {
            Logger.Error(res.message);
            Host.SetStatus(res.message);
            Host.Alert(LeiMeng.Core.I18n.T("游戏没能启动：\n") + res.message
                + LeiMeng.Core.I18n.T("\n\n常见原因：这一层的安装目录不对、文件被杀软删了、或者还没装完。\n日志：") + LeiMeng.Core.AppPaths.LogFile);
        }
    }

    /// <summary>v1.33.2：游戏起来之后 —— 配了「启动后关闭启动器」就关掉，否则缩到任务栏，别挡游戏窗口。</summary>
    private void AfterLaunched()
    {
        var form = FindForm();
        if (form == null) return;
        if (Host.Config.CloseAfterLaunch)
        {
            form.Close();
            return;
        }
        Logger.Info(LeiMeng.Core.I18n.T("启动器已缩到任务栏"));
        form.WindowState = FormWindowState.Minimized;
    }

    /// <summary>v1.34.11（玩家反馈「运行库全部装完，启动游戏没反应、也没弹窗」）：
    /// Start 成功只代表进程起来了 —— 被原生 DLL 顶掉、参数不对时会秒退，而界面已经缩到任务栏，
    /// 看起来就是「点了没反应」。这里盯住进程，一分钟内退出就把窗口亮回来，报退出码 + 日志末尾。</summary>
    private void WatchEarlyExit(System.Diagnostics.Process? p)
    {
        if (p == null) return;
        var layer = _pick.Mode ?? "";
        var self = this;
        var started = DateTime.UtcNow;
        var timer = new System.Windows.Forms.Timer { Interval = 1500 };
        void StopTimer() { try { timer.Stop(); timer.Dispose(); } catch { } }

        timer.Tick += (_, _) =>
        {
            int span = (int)(DateTime.UtcNow - started).TotalSeconds;
            if (span > 60) { StopTimer(); return; }

            bool gone;
            int code = 0;
            try { gone = p.HasExited; if (gone) code = p.ExitCode; }
            catch { gone = true; }
            if (!gone) return;
            StopTimer();
            if (!self.IsHandleCreated || self.IsDisposed) return;

            try
            {
                self.BeginInvoke((Action)(() =>
                {
                    var form = self.FindForm();
                    if (form != null && !form.IsDisposed)
                    {
                        if (form.WindowState == FormWindowState.Minimized) form.WindowState = FormWindowState.Normal;
                        form.Show();
                        form.Activate();
                    }
                    var logFile = layer == "vodka" ? LauncherActions.VodkaLogPath(self.Host.Config)
                        : layer == "larp" ? LauncherActions.LarpLogPath(self.Host.Config)
                        : AppPaths.LogFile;
                    Logger.Error(I18n.F("层在启动后 {0} 秒退出了（退出码 {1}）· 日志 {2}", span, code, logFile));
                    Host.SetStatus(I18n.T("游戏启动几秒就退出了"));
                    var tail = LeiMeng.Core.GameCrashHint.StripAnsi(Tail(logFile, 24));
                    // v1.34.12（玩家 m39104 截图：退出码 0xC0000005，栈全在 nvngx_dlss.dll）：
                    // 把崩溃栈翻成人话，崩在运行库组件上时直接给「一键还原运行库」的选项
                    var hits = LeiMeng.Core.CrashHint.Analyze(tail);
                    var gc = LeiMeng.Core.GameCrashHint.Analyze(tail);   // v1.34.13：Breakpad 崩溃上报 = 游戏本体自己崩
                    var where = LeiMeng.Core.CrashHint.Summary(hits);
                    var advice = LeiMeng.Core.CrashHint.Advice(hits);
                    var ids = LeiMeng.Core.CrashHint.RtIds(hits);
                    var codeText = LeiMeng.Core.CrashHint.CodeText(code);
                    var root = LeiMeng.Core.Runtimes.LayerDir(self.Host.Config, layer);
                    if (!gc.Found) Logger.Info(I18n.T("崩溃模块：") + (where.Length > 0 ? where : I18n.T("没认出来")));

                    var sb = new System.Text.StringBuilder();
                    sb.Append(I18n.F("游戏启动后 {0} 秒就退出了（退出码 {1}）。\n\n", span, code));
                    if (codeText.Length > 0) sb.Append(codeText).Append("\n\n");
                    if (gc.Found)
                    {
                        // 日志里是 Breakpad 的 http_upload 参数 —— 崩的是游戏自己的代码
                        Logger.Info(I18n.T("游戏本体崩溃上报：") + (gc.Line().Length > 0 ? gc.Line() : I18n.T("（没有机型信息）")));
                        sb.Append(gc.Text()).Append("\n\n");
                    }
                    else
                    {
                        if (where.Length > 0) sb.Append(I18n.T("崩溃位置：")).Append(where).Append("\n\n");
                        if (advice.Length > 0) sb.Append(advice).Append("\n\n");
                        else sb.Append(I18n.T("最常见的原因：这一层的安装目录不对、显卡驱动太旧，或者装运行库时换掉了层根目录里的原生 DLL。\n\n"));
                    }
                    sb.Append(tail.Length > 0 ? I18n.T("日志末尾：\n") + tail : I18n.T("日志：") + logFile);

                    bool canRestore = root.Length > 0 && Directory.Exists(root)
                        && (ids.Count > 0
                            || File.Exists(LeiMeng.Core.RuntimeInstaller.ManifestPath(root))
                            || Directory.GetFiles(root, "*.bak-runtime").Length > 0);
                    if (canRestore)
                    {
                        sb.Append("\n\n").Append(I18n.T("要现在把这层装的运行库还原回去（改回游戏自带的那套）吗？"));
                        var ans = MessageBoxOwned(sb.ToString(), I18n.T("游戏没能启动"),
                            MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                        if (ans == DialogResult.Yes)
                        {
                            var (cnt, msg) = LeiMeng.Core.RuntimeInstaller.Restore(self.Host.Config, layer);
                            Logger.Ok(I18n.T("运行库还原：") + msg);
                            self.Host.SetStatus(msg);
                            MessageBoxOwned(msg + "\n\n" + I18n.T("现在重新点「启动游戏」试试。"), I18n.T("运行库还原"));
                        }
                        return;
                    }
                    Host.Alert(sb.ToString());
                }));
            }
            catch { }
        };
        timer.Start();
    }


    /// <summary>v1.34.12：带 owner 的弹窗，居中在启动器窗口里（不带 owner 会居中屏幕，右侧可能被裁掉）。</summary>
    private DialogResult MessageBoxOwned(string text, string caption,
        MessageBoxButtons buttons = MessageBoxButtons.OK, MessageBoxIcon icon = MessageBoxIcon.Information,
        MessageBoxDefaultButton def = MessageBoxDefaultButton.Button1)
    {
        var owner = FindForm();
        if (owner != null) return MessageBox.Show(owner, text, caption, buttons, icon, def);
        return MessageBox.Show(text, caption, buttons, icon, def);
    }

    /// <summary>读文本文件末尾几行（读不出来就返回空串）。</summary>
    private static string Tail(string path, int lines)
    {
        try
        {
            if (!File.Exists(path)) return "";
            return string.Join("\n", File.ReadLines(path).TakeLast(lines));
        }
        catch { return ""; }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        Theme.Quality(g);

        int heroW = HeroW;
        int cardX = Width - Pad - RightW;

        // ── 硬件信息卡
        var hwCard = new RectangleF(Pad, HwY, heroW, HwH);
        Theme.FillRound(g, hwCard, 14, Theme.Panel);
        Theme.StrokeRound(g, hwCard, 14, Theme.LineSoft);
        Theme.DrawText(g, "硬件信息", Theme.Font(10.5f, true), Theme.Text, new RectangleF(hwCard.X + 16, hwCard.Y + 8, 120, 22));
        string hwNote = _hw.Collected ? "WMI 实时读取" : (_hwBusy ? "正在读取…" : "尚未读取");
        Theme.DrawText(g, hwNote, Theme.Font(7.6f), Theme.Mute,
            new RectangleF(hwCard.Right - _refreshHw.Width - 150, hwCard.Y + 13, 120, 16));

        (string k, string v, string key)[] hwRows =
        {
            ("屏幕", _hw.MonitorLine, "monitor"),
            ("CPU", _hw.CpuLine, "cpu"),
            ("GPU", _hw.GpuShort, "gpu"),
            ("内存", _hw.RamShort, "ram"),
            ("硬盘", _hw.DiskShort, "disk"),
        };
        int hy = (int)hwCard.Y + 34;
        var valFont = Theme.Font(8.2f);
        for (int i = 0; i < hwRows.Length; i++)
        {
            Theme.DrawText(g, hwRows[i].k, Theme.Font(8f), Theme.Mute, new RectangleF(hwCard.X + 16, hy, 40, 22));
            Theme.DrawText(g, HardwareInfo.Fit(hwRows[i].v, valFont, heroW - 112), valFont, Theme.Text,
                new RectangleF(hwCard.X + 58, hy, heroW - 112, 22));

            var st = PerfVerdict.StateOf(_hw, hwRows[i].key);
            var sc = st == PerfVerdict.ItemState.Ok ? Theme.Ok
                   : st == PerfVerdict.ItemState.Warn ? Theme.Accent3 : Theme.Err;
            if (st == PerfVerdict.ItemState.Warn)
            {
                Theme.DrawText(g, "!", Theme.Font(10f, true), sc,
                    new RectangleF(hwCard.Right - 40, hy - 2, 16, 22), StringAlignment.Center);
            }
            else
            {
                Theme.Glyph(g, new RectangleF(hwCard.Right - 40, hy + 3, 15, 15),
                    st == PerfVerdict.ItemState.Ok ? "check" : "close", sc, 1.9f);
            }
            hy += 25;
        }

        var perf = new RectangleF(hwCard.X + 12, hwCard.Y + HwH - 42, heroW - 24, 34);
        Theme.FillRound(g, perf, 10, Color.FromArgb(36, _perf.Ok ? Theme.Accent : Theme.Err));
        Theme.StrokeRound(g, perf, 10, Color.FromArgb(90, _perf.Ok ? Theme.Accent : Theme.Err));
        Theme.Glyph(g, new RectangleF(perf.X + 10, perf.Y + 9, 16, 16), _perf.Ok ? "check" : "info", _perf.Color, 1.6f);
        // v1.33.8：按用户 m33056 第 3 条，这一条只留「达标情况」+ 1080p 的最高 / 平均 / low，
        // 画质细节留在右侧卡片里（那里完整）。
        Theme.DrawText(g, LeiMeng.Core.I18n.T("性能评估 ") + _perf.Status, Theme.Font(8.4f, true), _perf.Color,
            new RectangleF(perf.X + 32, perf.Y, 150, perf.Height));
        if (_perf.Rows.Count > 0)
        {
            var r0 = _perf.Rows[0];
            Theme.DrawText(g, r0.Name + "  " + r0.ToString(), Theme.Font(8.2f, true), Theme.Accent3,
                new RectangleF(perf.Right - 312, perf.Y, 300, perf.Height), StringAlignment.Far);
        }

        // ── 按键设置卡
        var keys = new RectangleF(Pad, KeysY, heroW, KeysH);
        Theme.FillRound(g, keys, 14, Theme.Panel);
        Theme.StrokeRound(g, keys, 14, Theme.LineSoft);
        Theme.DrawText(g, "按键设置", Theme.Font(9.4f, true), Theme.Text, new RectangleF(keys.X + 16, keys.Y + 8, 120, 20));
        Theme.DrawText(g, "Xbox 按钮 ↔ 键鼠多键位 · 对照游戏内控制方案", Theme.Font(7.6f), Theme.Mute,
            new RectangleF(keys.X + 16, keys.Y + 30, 220, 16));
        // v1.7.3：按设备列出的「n/m 已绑定」那一排已按要求删掉，绑定详情只在编辑按键窗口里看

        // ── 日志卡
        var logCard = new RectangleF(Pad, LogY, heroW, Height - LogY - 12);
        Theme.FillRound(g, logCard, 14, Theme.Panel);
        Theme.StrokeRound(g, logCard, 14, Theme.LineSoft);
        Theme.DrawText(g, "运行日志", Theme.Font(8.8f, true), Theme.Dim, new RectangleF(logCard.X + 16, logCard.Y + 6, 160, 18));

        // ── 右侧：启动方式
        // v1.33.8：卡片高度跟着窗口走（原来写死 560，窗口一高下面就是大片空白）
        var card = new RectangleF(cardX, ContentTop, RightW, Math.Max(560, Height - ContentTop - 12));
        Theme.FillRound(g, card, 14, Theme.Panel);
        Theme.StrokeRound(g, card, 14, Theme.LineSoft);
        Theme.DrawText(g, "启动方式", Theme.Font(10.5f, true), Theme.Text, new RectangleF(card.X + 16, card.Y + 14, 200, 24));
        Theme.DrawText(g, "默认 vodka · 按显卡自动推荐", Theme.Font(8f), Theme.Mute, new RectangleF(card.X + 16, card.Y + 50, RightW - 32, 16));

        var pick = _pick;
        var badge = new RectangleF(card.X + 16, card.Y + 112, RightW - 32, 86);
        Theme.FillRound(g, badge, 12, pick.Ok ? Color.FromArgb(46, 40, 18, 60) : Color.FromArgb(46, 60, 24, 24));
        Theme.StrokeRound(g, badge, 12, Color.FromArgb(120, pick.Ok ? Theme.Accent : Theme.Err));
        Theme.Glyph(g, new RectangleF(badge.X + 12, badge.Y + 10, 20, 20), pick.Ok ? "check" : "info",
            pick.Ok ? Theme.Accent : Theme.Err, 1.8f);
        Theme.DrawText(g, pick.Title, Theme.Font(9.8f, true), pick.Ok ? Theme.Text : Theme.Err,
            new RectangleF(badge.X + 40, badge.Y + 10, badge.Width - 54, 22));
        Theme.DrawText(g, pick.Reason, Theme.Font(7.9f), pick.Ok ? Theme.Dim : Theme.Err,
            new RectangleF(badge.X + 14, badge.Y + 38, badge.Width - 28, 40), StringAlignment.Near, StringAlignment.Near, true);

        // 游戏版本
        int ry = (int)card.Y + 210;
        Theme.DrawText(g, "游戏版本", Theme.Font(10.5f, true), Theme.Text, new RectangleF(card.X + 16, ry, 160, 22));
        // v1.13.0：这一格显示 Xbox.v1.0.2.1，与游戏本体文件夹名的写法一致
        Theme.DrawText(g, _ver.Display, Theme.Font(9.6f, true), Theme.Text, new RectangleF(card.X + 16, ry + 26, 170, 20));
        Theme.DrawText(g, _ver.Badge, Theme.Font(8.4f, true), _ver.UpToDate ? Theme.Ok : Theme.Accent3,
            new RectangleF(card.X + 120, ry + 26, RightW - 140, 20), StringAlignment.Far);
        using (var pen = new Pen(Color.FromArgb(50, Theme.Line))) g.DrawLine(pen, card.X + 16, ry + 54, card.Right - 16, ry + 54);

        // 存档数量（v1.33.8：按用户 m33056 第 5 条删掉「模组数量」，这一行只剩存档）
        int my = ry + 66;
        Theme.DrawText(g, "存档数量", Theme.Font(10.5f, true), Theme.Text, new RectangleF(card.X + 16, my, RightW - 32, 22));
        Theme.DrawText(g, LeiMeng.Core.I18n.F("{0} 个", _saves), Theme.Font(10f, true), Theme.Text, new RectangleF(card.X + 16, my + 26, RightW - 32, 22));
        using (var pen = new Pen(Color.FromArgb(50, Theme.Line))) g.DrawLine(pen, card.X + 16, my + 58, card.Right - 16, my + 58);

        // 性能结论
        int py = my + 70;
        Theme.DrawText(g, "性能评估", Theme.Font(10.5f, true), Theme.Text, new RectangleF(card.X + 16, py, 160, 22));
        Theme.DrawText(g, _perf.Grade + " · " + LeiMeng.Core.I18n.F("{0} 分", _perf.Score), Theme.Font(9.6f, true), _perf.Color,
            new RectangleF(card.X + 16, py + 26, RightW - 32, 20));
        // v1.33.8：这一行可能是「达标 · 高画质 · 1440p + 质量…」，宽度不够必需截断，否则会压到下面的三档
        Theme.DrawText(g, HardwareInfo.Fit(_perf.Short, Theme.Font(8f), RightW - 32), Theme.Font(8f), Theme.Dim,
            new RectangleF(card.X + 16, py + 48, RightW - 32, 16));
        // v1.33.8：1080p / 2K / 4K 三档（最高 / 平均 / low）
        for (int i = 0; i < _perf.Rows.Count; i++)
        {
            var row = _perf.Rows[i];
            int ry2 = py + 68 + i * 15;
            // v1.33.8：名字（1080p / 2K / 4K）要留够宽度，否则会被截成「108…」
            Theme.DrawText(g, row.Name, Theme.Font(7.4f, true), Theme.Dim, new RectangleF(card.X + 16, ry2, 62, 14));
            Theme.DrawText(g, row.ToString(), Theme.Font(7.4f), Theme.Accent3,
                new RectangleF(card.X + 82, ry2, RightW - 98, 14), StringAlignment.Far);
        }

        // 开源兼容层安装情况（v1.11.0：Foxhound / ReVIctory 并入这里，原来的「开源启动器」一块删掉）
        int oy = py + 118;
        using (var pen = new Pen(Color.FromArgb(50, Theme.Line))) g.DrawLine(pen, card.X + 16, oy, card.Right - 16, oy);
        int ty = oy + 12;
        Theme.DrawText(g, "开源兼容层", Theme.Font(10.5f, true), Theme.Text, new RectangleF(card.X + 16, ty, 160, 22));
        Theme.DrawText(g, LeiMeng.Core.I18n.F("{0}/5 已装", _compatOk), Theme.Font(8.8f, true),
            _compatOk >= 5 ? Theme.Ok : Theme.Accent3,
            new RectangleF(card.X + 16, ty + 26, RightW - 32, 18));
        // v1.33.8：按启动方式顺序列已装的层（Vodka 第一），名字要显示全 —— 一行放不下就折到下一行
        {
            var lf = Theme.Font(7.6f);
            float lx = card.X + 16, ly = ty + 46, lmax = card.Right - 16;
            var words = _compatLine.Split(" · ");
            for (int wi = 0; wi < words.Length; wi++)
            {
                float ww = TextRenderer.MeasureText(words[wi], lf).Width;
                if (lx + ww > lmax && lx > card.X + 16) { lx = card.X + 16; ly += 15; }
                Theme.DrawText(g, words[wi], lf, Theme.Dim, new RectangleF(lx, ly, ww + 4, 14));
                lx += ww + 4;
                if (wi < words.Length - 1) { Theme.DrawText(g, "·", lf, Theme.Mute, new RectangleF(lx + 1, ly, 8, 14)); lx += 10; }
            }
        }
    }
}

internal sealed class HeroBanner : Control
{
    public string GameDir { get; set; } = "";
    public string Version { get; set; } = GameVersion.KnownLatest;

    public HeroBanner(MainForm host)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.SupportsTransparentBackColor |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Panel;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Quality(g);
        var r = new RectangleF(0, 0, Width, Height);
        using (var path = Theme.Round(r, 16))
        {
            g.SetClip(path);
            g.Clear(Theme.Panel);
            if (Theme.Splash is { } splash)
            {
                float scale = Math.Max(r.Width / splash.Width, r.Height / splash.Height);
                float w = splash.Width * scale, h = splash.Height * scale;
                g.DrawImage(splash, (r.Width - w) / 2f, (r.Height - h) / 2f, w, h);
            }
            // v1.7.4：原来渐变矩形只到 85% 宽，LinearGradientBrush 默认 WrapMode.Tile 会把渐变在右侧重复一遍，
            // 看起来是一条浅黑竖带。WrapMode.Clamp 在线性渐变上会抛 ArgumentException，改用整宽 + 三段 ColorBlend。
            using (var shade = new LinearGradientBrush(r,
                       Color.FromArgb(235, 9, 5, 15), Color.FromArgb(0, 9, 5, 15), 0f))
            {
                shade.InterpolationColors = new System.Drawing.Drawing2D.ColorBlend
                {
                    Positions = new[] { 0f, 0.85f, 1f },
                    Colors = new[]
                    {
                        Color.FromArgb(235, 9, 5, 15), Color.FromArgb(0, 9, 5, 15), Color.FromArgb(0, 9, 5, 15)
                    }
                };
                g.FillRectangle(shade, r);
            }
            using (var bottom = new LinearGradientBrush(new RectangleF(0, Height * 0.5f, Width, Height * 0.5f),
                       Color.FromArgb(0, 8, 4, 14), Color.FromArgb(230, 8, 4, 14), 90f))
                g.FillRectangle(bottom, 0, Height * 0.5f, Width, Height * 0.5f);
        }

        Theme.StrokeRound(g, new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), 16, Color.FromArgb(120, Theme.Accent));

        Theme.DrawText(g, "GRAND THEFT AUTO", Theme.Font(8.5f, true), Theme.Accent3, new RectangleF(26, 12, 400, 20));
        Theme.DrawText(g, "GTA VI", Theme.Font(30f, true), Color.White, new RectangleF(24, 28, 420, 48));
        Theme.DrawText(g, $"Xbox Series · v{Version} · CYBERLEEK", Theme.Font(9f), Theme.Dim, new RectangleF(26, 78, 460, 22));

        bool ok = GameLocator.LooksLikeGame(GameDir);
        var badge = new RectangleF(26, 104, ok ? 150 : 170, 26);
        Theme.FillRound(g, badge, 13, ok ? Color.FromArgb(40, Theme.Ok) : Color.FromArgb(40, Theme.Warn));
        Theme.StrokeRound(g, badge, 13, Color.FromArgb(110, ok ? Theme.Ok : Theme.Warn));
        Theme.Glyph(g, new RectangleF(badge.X + 10, badge.Y + 5, 16, 16), ok ? "check" : "info", ok ? Theme.Ok : Theme.Warn, 1.5f);
        Theme.DrawText(g, ok ? "目录已识别" : "目录待设置", Theme.Font(8.5f, true), ok ? Theme.Ok : Theme.Warn,
            new RectangleF(badge.X + 32, badge.Y, 120, badge.Height));

        Theme.DrawText(g, GameDir.Length > 0 ? GameDir : "尚未找到 GTA6.Xbox.v1.0.2.1-CYBERLEEK",
            Theme.Font(8.5f), Theme.Mute, new RectangleF(26, 138, Width - 60, 20));
    }
}
