using System.Drawing.Drawing2D;
using LeiMeng.Controls;
using LeiMeng.Core;

namespace LeiMeng.Pages;

/// <summary>关于启动器：游戏本体版本 + 兼容层名单 + 启动器自更新（v1.33.0）。</summary>
public sealed class AboutPage : PageBase
{
    private string _selfState = "";
    // v1.32.0：界面语言下拉（跟随系统 / 中文 / English），写进配置后重启生效
    private readonly UiCombo _lang = new();

    // v1.33.1：自更新入口复用「开源兼容层」更新条那四个按钮 —— 左起 版本还原 · 历史版本 · 检查更新 · 立即更新
    private readonly UiButton _restoreSelf = new() { Text = "版本还原", Style = UiButton.Kind.Ghost, IconKind = "undo", Height = 34, MinWidth = 104 };
    private readonly UiButton _historySelf = new() { Text = "历史版本", Style = UiButton.Kind.Ghost, IconKind = "download", Height = 34, MinWidth = 104 };
    private readonly UiButton _checkSelf = new() { Text = "检查更新", Style = UiButton.Kind.Soft, IconKind = "refresh", Height = 34, MinWidth = 104 };
    private readonly UiButton _updateSelf = new() { Text = "立即更新", Style = UiButton.Kind.Primary, IconKind = "download", Height = 34, MinWidth = 104 };
    private readonly ToggleSwitch _autoSelf = new();
    private string _selfMsg = "";
    private bool _selfBusy;
    private bool _selfChecked;
    private bool _selfNewer;
    private bool _selfError;
    private ReleaseInfo? _selfInfo;
    private ReleaseAsset? _selfAsset;

    public AboutPage(MainForm host) : base(host)
    {
        Title = "关于启动器";
        Subtitle = "游戏本体版本 · 开源兼容层 · 启动器自身版本";
        _selfState = "启动器 · 当前 v" + AppPaths.LauncherVersion;

        _lang.Items(I18n.IsChinese
            ? new[] { "跟随系统", "中文", "English" }
            : new[] { "Follow system", "Chinese", "English" });
        _lang.Value = LangLabel(Host.Config.UiLanguage);
        _lang.ValueChanged += (_, _) => PickLanguage();
        Controls.Add(_lang);

        _autoSelf.Checked = Host.Config.AutoSelfUpdate;
        _autoSelf.CheckedChanged += (_, _) =>
        {
            Host.Config.AutoSelfUpdate = _autoSelf.Checked;
            Host.Config.Save();
            Host.SetStatus(I18n.F("启动时自动更新 = {0}", (_autoSelf.Checked ? I18n.T("开") : I18n.T("关"))));
        };

        _checkSelf.Click += (_, _) => _ = CheckSelfAsync();
        _updateSelf.Click += (_, _) => _ = RunInstallAsync();
        _historySelf.Click += (_, _) => ShowSelfHistory();
        _restoreSelf.Click += (_, _) => ShowSelfRestore();
        foreach (var b in new[] { _restoreSelf, _historySelf, _checkSelf, _updateSelf }) Controls.Add(b);
        Controls.Add(_autoSelf);
    }

    private static string LangLabel(string code)
    {
        var c = (code ?? "auto").Trim().ToLowerInvariant();
        var zh = I18n.IsChinese;
        if (c == "en") return "English";
        if (c.StartsWith("zh", StringComparison.Ordinal)) return zh ? "中文" : "Chinese";
        return zh ? "跟随系统" : "Follow system";
    }

    /// <summary>v1.32.0：选完写配置；词典在启动时装配，所以要重启。</summary>
    private void PickLanguage()
    {
        var v = _lang.Value ?? "";
        var code = v == "English" ? "en" : (v == "中文" || v == "Chinese" ? "zh" : "auto");
        if (string.Equals((Host.Config.UiLanguage ?? "auto").Trim(), code, StringComparison.OrdinalIgnoreCase)) return;
        Host.Config.UiLanguage = code;
        Host.Config.Save();
        Host.SetStatus(LeiMeng.Core.I18n.F("界面语言 = {0} · 重启启动器后生效", (v)));
        MessageBox.Show(LeiMeng.Core.I18n.F("界面语言已保存为「{0}」。\n\n关掉启动器再打开，新的语言才会生效（词典只在启动时装配）。", (v)),
            LeiMeng.Core.I18n.T("界面语言"), MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    /// <summary>v1.33.0：查 GitHub 最新 Release，跟本机版本比。</summary>
    private async Task CheckSelfAsync()
    {
        if (_selfBusy) return;
        SetSelfBusy(true);
        _selfMsg = I18n.T("正在检查启动器更新…");
        _selfError = false;
        LayoutContent();
        Invalidate();
        try
        {
            var (ok, info, asset, newer, error) = await SelfUpdate.CheckAsync();
            _selfInfo = info;
            _selfAsset = asset;
            _selfChecked = true;
            _selfNewer = ok && newer && asset != null;
            _selfError = !ok || info == null;
            if (!ok || info == null)
            {
                _selfMsg = I18n.F("检查失败：{0}", error);
            }
            else if (!newer)
            {
                _selfMsg = I18n.F("已是最新（{0}）", info.Tag);
            }
            else if (asset == null)
            {
                _selfMsg = I18n.F("发现新版本 {0}，但这个 Release 没有 zip 附件", info.Tag);
            }
            else
            {
                _selfMsg = I18n.F("发现新版本 {0}（当前 {1}）", info.Tag, AppPaths.LauncherVersion);
            }
            Host.SetStatus(_selfMsg);
        }
        catch (Exception ex)
        {
            _selfError = true;
            _selfMsg = I18n.F("检查失败：{0}", ex.Message);
        }
        finally
        {
            SetSelfBusy(false);
            SyncUpdateButton();
            Invalidate();
        }
    }

    /// <summary>v1.33.1：四个按钮的可用性统一在这里切，别散着写。</summary>
    private void SetSelfBusy(bool busy)
    {
        _selfBusy = busy;
        _checkSelf.Enabled = _historySelf.Enabled = _restoreSelf.Enabled = _updateSelf.Enabled = !busy;
    }

    /// <summary>v1.33.1：四按钮状态跟检查结果走 —— 没新版时「立即更新」变灰字「无需更新」，跟兼容层那条一致。</summary>
    private void SyncUpdateButton()
    {
        if (_selfChecked && !_selfNewer)
        {
            _updateSelf.Text = "无需更新";
            _updateSelf.Style = UiButton.Kind.Ghost;
        }
        else
        {
            _updateSelf.Text = "立即更新";
            _updateSelf.Style = _selfNewer ? UiButton.Kind.Primary : UiButton.Kind.Soft;
        }
        _updateSelf.SyncWidth();
        _updateSelf.Invalidate();
        LayoutContent();
    }

    /// <summary>v1.33.0：下载 → 解压 → 弹一句确认 → 退出并让替换脚本接手。v1.33.1：真正干活的是 InstallPickedAsync。</summary>
    private async Task RunInstallAsync()
    {
        if (_selfBusy) return;
        if (!_selfChecked)
        {
            MessageBox.Show(I18n.T("还没查过版本：先点「检查更新」。"), I18n.T("立即更新"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var info = _selfInfo;
        var asset = _selfAsset;
        if (info == null || asset == null || !_selfNewer)
        {
            MessageBox.Show(I18n.T("现在已经是最高版本，没有可更新的内容。"), I18n.T("立即更新"),
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var ask = MessageBox.Show(
            I18n.F("把启动器更新到 {0}？\n\n会下载 zip（{1}）、解压，然后替换当前 exe 并自动重启。\n现在这份会先备份到 updates\\backup\\，出问题点「版本还原」挑回来。",
                info.Tag, GitHubService.HumanSize(asset.Size)),
            I18n.T("立即更新"), MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (ask != DialogResult.Yes) return;
        await InstallPickedAsync(info, asset, "立即更新");
    }

    /// <summary>v1.33.1：下载 + 解压 + 备份当前 exe + 交给替换脚本。「立即更新」与「历史版本」共用。</summary>
    private async Task InstallPickedAsync(ReleaseInfo info, ReleaseAsset asset, string kind)
    {
        SetSelfBusy(true);
        var prog = new Progress<double>(p =>
        {
            _selfMsg = I18n.F("正在下载 {0} · {1}%", info.Tag, (int)Math.Round(p * 100));
            Invalidate();
        });
        try
        {
            var bak = SelfUpdate.CreateBackup();
            if (bak.Length > 0) Logger.Info(I18n.F("替换前已备份：{0}", bak));
            _selfMsg = I18n.F("正在准备 {0}…", info.Tag);
            Invalidate();
            var (ok, msg, newExe) = await SelfUpdate.InstallAsync(info, asset, Host.Config.Mirror, prog, s => Logger.Info(s));
            _selfMsg = msg;
            _selfError = !ok;
            Invalidate();
            if (!ok)
            {
                // v1.33.5：失败时别只报一句「下载失败」——把手动安装的路直接写出来（老版本玩家升级就卡在这）
                MessageBox.Show(msg + I18n.F(
                        "\n\n网络一直不通就不用反复点了，直接手动装：\n{0}\n单文件包 win-x64-fx.zip（约 22 MB）：解压后把里面的 exe 覆盖到启动器所在目录，配置和存档都不用动。\n如果开机提示要装 .NET、或者装完 .NET 还是打不开，改下 win-x64-standalone.zip（约 83 MB）：整个文件夹解压到同一目录全部覆盖，它自带运行时，不用装 .NET。\nGitHub 打不开时用镜像：\n{1}",
                        "https://github.com/" + SelfUpdate.Repo + "/releases/latest",
                        "https://ghfast.top/https://github.com/" + SelfUpdate.Repo + "/releases/latest"),
                    I18n.T(kind), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            MessageBox.Show(
                I18n.F("新版本 {0} 已下载并解压完成。\n\n点「确定」后启动器会退出，替换脚本接手把新的 exe 换上去并重新打开；重启后版本号应变成 {0}。\n现在这份已备份进 updates\\backup\\，出问题点「版本还原」挑回来。", info.Tag),
                I18n.T(kind), MessageBoxButtons.OK, MessageBoxIcon.Information);
            Host.RestartForUpdate(newExe);
        }
        catch (Exception ex)
        {
            _selfError = true;
            _selfMsg = I18n.F("更新失败：{0}", ex.Message);
        }
        finally
        {
            SetSelfBusy(false);
            SyncUpdateButton();
            Invalidate();
        }
    }

    /// <summary>v1.33.1：「历史版本」—— 列上游 Release，挑一版装回来（装前照样先备份现在这份）。</summary>
    private async void ShowSelfHistory()
    {
        if (_selfBusy) return;
        _selfMsg = I18n.T("读取历史版本列表…");
        Invalidate();
        var (list, err) = await GitHubService.GetReleasesAsync(SelfUpdate.Repo, 50);
        if (list.Count == 0)
        {
            _selfMsg = I18n.T("取不到历史版本：") + err;
            _selfError = true;
            Invalidate();
            MessageBox.Show(I18n.T("取不到历史版本：\n") + err, I18n.T("历史版本"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        var cur = AppPaths.LauncherVersion;
        var items = list.Select(r => (
            head: r.Tag + (GitHubService.CompareVersions(r.Tag, cur) == 0 ? "   （当前装的）" : "")
                  + (string.IsNullOrWhiteSpace(r.Title) ? "" : "   " + r.Title),
            sub: (r.PublishedAt?.ToLocalTime().ToString("yyyy-MM-dd HH:mm") ?? I18n.T("未标注时间"))
                 + I18n.T(" · 附件 ") + r.Assets.Count + I18n.T(" 个")
                 + (SelfUpdate.PickAsset(r) == null ? I18n.T(" · 没有 zip 附件，装不了") : ""),
            key: r.Tag)).ToList();

        using var dlg = new PickDialog(I18n.T("启动器 · 历史版本"),
            I18n.F("挑一版装回来（装之前会先把现在这份 v{0} 备份到 updates\\backup\\）", (cur)), items, I18n.T("备份并安装这一版"));
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
        var pick = list.FirstOrDefault(r => string.Equals(r.Tag, dlg.SelectedKey, StringComparison.OrdinalIgnoreCase));
        if (pick == null) return;
        if (GitHubService.CompareVersions(pick.Tag, cur) == 0)
        {
            MessageBox.Show(I18n.F("现在装的就是 {0}，不用重装。", (cur)), I18n.T("历史版本"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var asset = SelfUpdate.PickAsset(pick);
        if (asset == null)
        {
            MessageBox.Show(I18n.F("{0} 这一版没有 zip 附件，装不了。", (pick.Tag)), I18n.T("历史版本"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (MessageBox.Show(
                I18n.F("把启动器换成 {0}？\n\n会下载它、解压，把现在这份 v{1} 备份进 updates\\backup\\，然后替换并重启。", (pick.Tag), (cur)),
                I18n.T("历史版本"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        await InstallPickedAsync(pick, asset, "历史版本");
    }

    /// <summary>v1.33.1：「版本还原」—— 从 updates\backup\ 或 *.previous.exe 里挑一份换回去。</summary>
    private void ShowSelfRestore()
    {
        if (_selfBusy) return;
        var list = SelfUpdate.Backups();
        if (list.Count == 0)
        {
            MessageBox.Show(I18n.T("updates\\backup\\ 下还没有备份。\n\n每次「立即更新」/「历史版本」替换前都会自动备份一份，装过一次就会有。"),
                I18n.T("版本还原"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var items = list.Select(b => (
            head: b.Tag + "   ·   " + b.Time,
            sub: GitHubService.HumanSize(b.Bytes) + " · " + b.Note + " · " + b.Path,
            key: b.Path)).ToList();
        using var dlg = new PickDialog(I18n.T("启动器 · 版本还原"),
            I18n.T("选一份备份换回去：现在的 exe 会先留成 <exe>.previous.exe，然后重新打开"), items, I18n.T("还原这一份"));
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
        if (MessageBox.Show(
                I18n.T("用这份备份替换现在的启动器？\n\n替换后立刻重新打开，左下角版本号应变成这份备份的版本。"),
                I18n.T("版本还原"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        var (ok, msg, _) = SelfUpdate.StartSwap(dlg.SelectedKey);
        if (!ok)
        {
            MessageBox.Show(msg, I18n.T("版本还原"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        Application.Exit();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        LayoutContent();
    }

    private void LayoutContent()
    {
        // v1.32.0：语言下拉摆在大标题右侧（其余页面这一带是空出来的）
        _lang.SetBounds(Width - Pad - 196, ContentTop - 82, 196, 32);

        // v1.33.1：底部卡片 —— 四个按钮跟兼容层那条更新条同序（左起 版本还原 · 历史版本 · 检查更新 · 立即更新），整体靠右
        int barY = Height - 104;
        int bx = Width - Pad - 16;
        foreach (var b in new[] { _updateSelf, _checkSelf, _historySelf, _restoreSelf })
        {
            b.SyncWidth();
            bx -= b.Width;
            b.SetBounds(bx, barY + 10, b.Width, 34);
            bx -= 8;
        }
        _autoSelf.SetBounds(Width - Pad - 16 - 46, barY + 52, 46, 24);
    }

    public override void OnShown()
    {
        LayoutContent();
        _lang.Value = LangLabel(Host.Config.UiLanguage);
        _autoSelf.Checked = Host.Config.AutoSelfUpdate;
        _selfState = I18n.F("启动器 · 当前 v{0} · 全部功能离线可用", AppPaths.LauncherVersion);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        Theme.Quality(g);
        int y = ContentTop + 52;

        var game = Host.Config.ResolvedGameDir();
        var ver = GameVersion.Detect(game);

        // 游戏本体卡
        var gc = new RectangleF(Pad, y, Width - Pad * 2, 92);
        Theme.FillRound(g, gc, 14, Theme.Panel);
        Theme.StrokeRound(g, gc, 14, Theme.LineSoft);
        var ic = new RectangleF(gc.X + 16, gc.Y + 22, 46, 46);
        Theme.FillRound(g, ic, 12, Color.FromArgb(70, Theme.Accent));
        Theme.Glyph(g, ic, "play", Theme.Accent);
        Theme.DrawText(g, "游戏本体", Theme.Font(11f, true), Theme.Text, new RectangleF(gc.X + 76, gc.Y + 14, 300, 24));
        // v1.32.0：这一行是插值串，分段过词典
        Theme.DrawText(g, I18n.T("当前") + " " + ver.Version + I18n.T(" · 最新 ") + GameVersion.KnownLatest + " · " + (ver.UpToDate ? I18n.T("已是最高版本") : I18n.T("有新版本")),
            Theme.Font(9f), ver.UpToDate ? Theme.Ok : Theme.Warn, new RectangleF(gc.X + 76, gc.Y + 38, 420, 20));
        Theme.DrawText(g, string.IsNullOrWhiteSpace(game) ? I18n.T("游戏目录未识别") : game, Theme.Font(8f), Theme.Mute,
            new RectangleF(gc.X + 76, gc.Y + 60, gc.Width - 100, 18));

        // 兼容层名单
        y += 108;
        Theme.DrawText(g, "开源兼容层", Theme.Font(11f, true), Theme.Text, new RectangleF(Pad, y, 300, 24));
        Theme.DrawText(g, "把 Xbox Series 可执行文件跑在 PC 上", Theme.Font(7.8f), Theme.Mute, new RectangleF(Pad + 252, y + 4, 340, 20));
        y += 32;
        // v1.11.0：Mandy 下线、Foxhound / ReVIctory 从「开源启动器」名单并入兼容层名单（侧栏那一页已删）
        // v1.28.3：顺序与「启动游戏吧」的启动方式下拉一致（larp → Darner → Foxhound → ReVIctory）
        // v1.31.0：读层表 —— 用户自己加的层也列进来
        var cfg = Host.Config;
        var layers = new System.Collections.Generic.List<(string name, string repo, string ver, string exe)>();
        foreach (var (mode, name) in AutoBoot.Choices)
        {
            string exe = mode switch
            {
                "larp" => LauncherActions.LarpExe(cfg),
                // v1.33.8：版本号读 vodka-launcher.exe（vodka.exe 的 FileVersion 是 0.1.0，和兼容层页的 v0.5.5 对不上）
                "vodka" => File.Exists(LauncherActions.VodkaLauncherExe(cfg)) ? LauncherActions.VodkaLauncherExe(cfg) : LauncherActions.VodkaExe(cfg),
                "darner" => LauncherActions.DarnerExe(cfg),
                "foxhound" => Path.Combine(cfg.FoxhoundDir, "Foxhound.exe"),
                "revictory" => LauncherActions.RevictoryExe(cfg),
                _ => LayerStore.Find(mode)?.ExePath ?? ""
            };
            string repo = mode switch
            {
                "larp" => "gamingwithhomie/larp",
                "vodka" => "skuza-oss/vodka",
                "darner" => "tyr0nsur/Darner",
                "foxhound" => "readmet3xt-lab/foxhound",
                "revictory" => "ReTerryDavis/ReVIctory",
                _ => LayerStore.Find(mode)?.Repo ?? ""
            };
            bool probe = mode is "larp" or "vodka" or "darner" or "revictory";
            var layerVer = string.IsNullOrWhiteSpace(exe) ? "未标注" : ComponentVersions.LocalTag(name, exe, probe);
            layers.Add((name, repo, layerVer, exe));
        }
        // v1.33.8：5 层改成两列网格 —— 原来单列 56 高、窗口一矮第 5 个就被 break 掉（用户 m33056 第 8 条）；
        // 每格再补一行「安装目录」（第 9 条）。
        {
            float gw = (Width - Pad * 2 - 12) / 2f;
            const int cellH = 66, cellGap = 72;   // v1.33.8：窗口变矮，格子跟着收，不能让底部卡片压住第 5 层
            int gi = 0;
            foreach (var (name, repo, verText, exe) in layers)
            {
                var r = new RectangleF(Pad + (gi % 2) * (gw + 12), y + (gi / 2) * cellGap, gw, cellH);
                Theme.FillRound(g, r, 12, Color.FromArgb(120, Theme.Panel));
                bool ok = File.Exists(exe);
                Theme.DrawText(g, name, Theme.Font(9.5f, true), Theme.Text, new RectangleF(r.X + 14, r.Y + 8, r.Width - 104, 20));
                Theme.DrawText(g, ok ? "已安装" : "未安装", Theme.Font(8.6f, true), ok ? Theme.Ok : Theme.Warn,
                    new RectangleF(r.Right - 92, r.Y + 8, 78, 18), StringAlignment.Far);
                Theme.DrawText(g, verText, Theme.Font(8.2f), Theme.Dim, new RectangleF(r.X + 14, r.Y + 28, 150, 16));
                Theme.DrawText(g, repo, Theme.Font(7.8f), Theme.Mute, new RectangleF(r.X + 166, r.Y + 28, r.Width - 180, 16));
                string dir = string.IsNullOrWhiteSpace(exe) ? "—" : (Path.GetDirectoryName(exe) ?? "—");
                Theme.DrawText(g, HardwareInfo.Fit(dir, Theme.Font(7.4f), r.Width - 28), Theme.Font(7.4f), Theme.Mute,
                    new RectangleF(r.X + 14, r.Y + 46, r.Width - 28, 16));
                gi++;
            }
            y += ((layers.Count + 1) / 2) * cellGap + 2;
        }

        // v1.33.8（用户 m33409 第 4 条）：兼容层下面接「内置修改器」—— 版本 / 目录 / 状态，版式同兼容层。
        {
            y += 16;
            Theme.DrawText(g, "内置修改器", Theme.Font(11f, true), Theme.Text, new RectangleF(Pad, y, 300, 24));
            Theme.DrawText(g, "随启动器分发或装进各层 mods · 与兼容层同源", Theme.Font(7.8f), Theme.Mute,
                new RectangleF(Pad + 190, y + 4, 420, 20));
            y += 32;

            var mods = new System.Collections.Generic.List<(string name, string repo, string ver, string dir, string state, bool ok)>
            {
                // Darner 修改器 = 随启动器分发的雷萌桥 + 作弊菜单，由 ModInjector 部署到 Darner 的 mods
                ("Darner 修改器", "内置 · 雷萌桥 + 作弊菜单", "v" + AppPaths.LauncherVersion, ModInjector.ModsRoot,
                    File.Exists(ModInjector.HostInMods) ? I18n.T("已注入 Darner") : I18n.T("待启用"),
                    File.Exists(ModInjector.HostInMods)),
            };
            foreach (var tool in ToolCatalog.Tools)
            {
                string home = tool.ResolveHome(cfg);
                string mver = string.IsNullOrWhiteSpace(tool.InstalledVersion) ? tool.LatestLocalTag() : tool.InstalledVersion;
                int onCount = tool.OnLayers(cfg).Count;
                int targetCount = tool.Targets(cfg).Count;
                string state = onCount > 0
                    ? I18n.F("已装 {0}/{1} 层", (onCount), (targetCount))
                    : mver.Length > 0 ? I18n.T("本地有包") : I18n.T("未安装");
                mods.Add((tool.Title, tool.Repo, mver, home, state, onCount > 0));
            }

            float mw = (Width - Pad * 2 - 12) / 2f;
            const int mH = 66, mGap = 68;
            for (int mi = 0; mi < mods.Count; mi++)
            {
                var m = mods[mi];
                var r2 = new RectangleF(Pad + (mi % 2) * (mw + 12), y + (mi / 2) * mGap, mw, mH);
                Theme.FillRound(g, r2, 12, Color.FromArgb(120, Theme.Panel));
                Theme.DrawText(g, m.name, Theme.Font(9.5f, true), Theme.Text, new RectangleF(r2.X + 14, r2.Y + 8, r2.Width - 118, 20));
                Theme.DrawText(g, m.state, Theme.Font(8.6f, true), m.ok ? Theme.Ok : Theme.Warn,
                    new RectangleF(r2.Right - 116, r2.Y + 8, 102, 18), StringAlignment.Far);
                Theme.DrawText(g, m.ver.Length > 0 ? m.ver : "未标注", Theme.Font(8.2f), Theme.Dim,
                    new RectangleF(r2.X + 14, r2.Y + 28, 150, 16));
                Theme.DrawText(g, m.repo, Theme.Font(7.8f), Theme.Mute, new RectangleF(r2.X + 166, r2.Y + 28, r2.Width - 180, 16));
                Theme.DrawText(g, HardwareInfo.Fit(m.dir, Theme.Font(7.4f), r2.Width - 28), Theme.Font(7.4f), Theme.Mute,
                    new RectangleF(r2.X + 14, r2.Y + 46, r2.Width - 28, 16));
            }
            y += ((mods.Count + 1) / 2) * mGap;
        }

        // v1.32.0：界面语言标签（下拉本身是原生控件，挂在上面）
        Theme.DrawText(g, "界面语言", Theme.Font(8.5f), Theme.Dim,
            new RectangleF(Width - Pad - 344, ContentTop - 82, 138, 32));

        // v1.33.0：底部启动器卡片（自更新入口）
        var bar = new RectangleF(Pad, Height - 104, Width - Pad * 2, 84);
        Theme.FillRound(g, bar, 12, Color.FromArgb(120, Theme.Panel));
        float textW = Math.Max(160, _restoreSelf.Left - bar.X - 30);
        Theme.DrawText(g, _selfState, Theme.Font(8.5f, true), Theme.Dim,
            new RectangleF(bar.X + 16, bar.Y + 8, textW, 18), StringAlignment.Near, StringAlignment.Near);
        var msg = string.IsNullOrWhiteSpace(_selfMsg) ? I18n.T("点「检查更新」查最新版本") : _selfMsg;
        var msgColor = _selfError ? Theme.Err : _selfNewer ? Theme.Warn : Theme.Accent;
        Theme.DrawText(g, msg, Theme.Font(8.2f), msgColor,
            new RectangleF(bar.X + 16, bar.Y + 30, textW, 20), StringAlignment.Near, StringAlignment.Near);
        Theme.DrawText(g, I18n.T("GTA6 蕾萌启动器 · ") + SelfUpdate.Repo, Theme.Font(7.6f), Theme.Mute,
            new RectangleF(bar.X + 16, bar.Y + 56, textW, 16), StringAlignment.Near, StringAlignment.Near);

        // 自动更新开关的文字标签（开关本身是控件）
        Theme.DrawText(g, "启动时自动更新", Theme.Font(8.2f), Theme.Dim,
            new RectangleF(_autoSelf.Left - 196, _autoSelf.Top + 3, 184, 18), StringAlignment.Far);
    }
}