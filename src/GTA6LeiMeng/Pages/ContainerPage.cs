using System.IO.Compression;
using LeiMeng.Controls;
using LeiMeng.Core;

namespace LeiMeng.Pages;

public sealed class TabDef
{
    public string Name = "";
    /// <summary>v1.33.8：界面显示名（larp 层显示成 LarpCity）；Name 仍是内部键，日志 / 备份目录 / 隐藏层都用它。</summary>
    public string Label = "";
    public string Show => string.IsNullOrEmpty(Label) ? Name : Label;
    public string Icon = "box";
    public string Repo = "";        // owner/name；空 = 没有独立发布源
    public string Version = "";
    /// <summary>Version 为空时用来探测本地版本（返回空则显示「未标注」）。</summary>
    public Func<string>? LocalVersion = null;
    /// <summary>更新包覆盖安装的目标目录；null = 只下载不覆盖。</summary>
    public Func<string>? InstallDir = null;
    /// <summary>v1.33.8：改这一层的安装目录（自定义层为 null，它在添加时确定）。</summary>
    public Action<string>? SetDir = null;
    /// <summary>发布包里挑得出 Windows 包才算有可用更新（larp 的 tag 有时只发 linux-proton）。</summary>
    public Func<string, bool>? AssetFilter = null;
    /// <summary>true = 跳过「完整源码包」，优先用 Release 附件（larp 的源码包里没有 bin\larp.exe）。</summary>
    public bool PreferReleaseAsset = false;
    /// <summary>v1.33.5：Release 附件是裸文件（darner.exe / Foxhound.exe / victory.exe）时，相对安装目录的落地路径。</summary>
    public Func<string, string>? AssetDest = null;
    /// <summary>v1.30.0：本机安装的可执行文件 —— 判断「到底装没装」：没装就直接下最新包装上，不走版本对比。</summary>
    public Func<string>? LocalExe = null;
    /// <summary>v1.30.0：更新前要一起备份的设置文件（options.ini / settings.ini / bindings.ini …）。</summary>
    public Func<string[]>? SettingsFiles = null;
    public Func<PageBase> Create = null!;
}

/// <summary>
/// 「开源兼容层」/「开源启动器」容器页：顶部 tab 切换子页，下面是该工具的 GitHub 更新条。
/// </summary>
public sealed class ContainerPage : PageBase
{
    private enum Upd { Unknown, Latest, Newer, NoRelease, NoSource, Failed }

    private readonly List<TabDef> _tabs;
    private readonly List<UiButton> _tabButtons = new();
    private readonly Panel _body;
    private readonly UiButton _check, _download, _history, _restore, _local;
    // v1.31.0：添加层 / 删除层 + 层表的工厂（加删层后按工厂重建页签）
    private readonly Func<TabDef[]> _factory;
    private readonly UiButton _addLayer, _delLayer, _restoreLayer, _pickDir;
    private string _lastBackup = "";   // v1.30.0：本次更新前的备份目录（更新报告里告诉用户）
    private readonly Dictionary<int, PageBase> _pages = new();
    private int _active = -1;
    private string _updateText = I18n.T("尚未检查");
    private ReleaseInfo? _release;
    private Upd _state = Upd.Unknown;
    private int _barTop;
    private double _progress = -1;   // 0..1：当前下载/安装进度；<0 表示没有进行中的任务
    private int _installed;          // 上一次覆盖安装的文件数
    private readonly HashSet<int> _autoChecked = new();   // 已经自动查过更新的 tab（每个会话一次）
    private const int BarH = 110;   // v1.33.8：安装位置并回第一行（用户 m33409 第 2 条）

    private ContainerPage(MainForm host, string title, string subtitle, Func<TabDef[]> factory) : base(host)
    {
        Title = title;
        Subtitle = subtitle;
        _factory = factory;
        _tabs = factory().ToList();

        for (int i = 0; i < _tabs.Count; i++)
        {
            var idx = i;
            var b = new UiButton { Text = _tabs[i].Show, IconKind = _tabs[i].Icon, Style = UiButton.Kind.Ghost, Height = 38, MinWidth = 124 };
            b.Click += (_, _) => { if (_active != idx) { UiSound.Click(); Activate(idx); } };
            Controls.Add(b);
            _tabButtons.Add(b);
        }

        _body = new Panel { BackColor = Theme.Bg };
        Controls.Add(_body);

        _check = new UiButton { Text = "检查更新", Style = UiButton.Kind.Soft, IconKind = "refresh", Height = 34, MinWidth = 104 };
        _check.Click += (_, _) => CheckUpdate();
        _download = new UiButton { Text = "立即更新", Style = UiButton.Kind.Primary, IconKind = "download", Height = 34, MinWidth = 104 };
        _download.Click += (_, _) => Download();
        // v1.30.0：「历史版本」挑一版装回来，「版本还原」从本机备份还原 —— 都挂在这条更新条上
        _history = new UiButton { Text = "历史版本", Style = UiButton.Kind.Ghost, IconKind = "download", Height = 34, MinWidth = 104 };
        _history.Click += (_, _) => ShowHistory();
        // v1.33.2：一键退回上一个版本；右键打开完整备份列表
        _restore = new UiButton { Text = "还原上个版本", Style = UiButton.Kind.Ghost, IconKind = "undo", Height = 34, MinWidth = 104 };
        _restore.Click += (_, _) => RestorePrev();
        _restore.MouseUp += (_, e) => { if (e.Button == MouseButtons.Right) ShowRestore(); };
        // v1.34.15（玩家 m39929）：下载一直失败时，玩家手里通常已经有包（浏览器下好的）——
        // 加一个「用本地包」：扫本机 zip/exe，选一个直接装，完全不碰网络
        _local = new UiButton { Text = "用本地包", Style = UiButton.Kind.Soft, IconKind = "box", Height = 34, MinWidth = 104 };
        _local.Click += (_, _) => PickLocalPack();
        // v1.33.8：一行放五个按钮，内边距收窄，别把左边的层名/版本号挤掉（_pickDir 在下面才建，这里只放四个）
        foreach (var b in new[] { _check, _download, _history, _restore, _local }) Controls.Add(b);

        // v1.31.0：添加层 / 删除层（靠右，跟页签同一行）
        _addLayer = new UiButton { Text = "添加层", Style = UiButton.Kind.Ghost, IconKind = "download", Height = 34, MinWidth = 96 };
        _addLayer.Click += (_, _) => AddLayer();
        _delLayer = new UiButton { Text = "删除层", Style = UiButton.Kind.Ghost, IconKind = "trash", Height = 34, MinWidth = 96 };
        _delLayer.Click += (_, _) => RemoveLayer();
        // v1.31.2：隐藏了内置层之后从这里恢复（只在真有隐藏层时显示）
        _restoreLayer = new UiButton { Text = "恢复层", Style = UiButton.Kind.Ghost, IconKind = "undo", Height = 34, MinWidth = 96 };
        _restoreLayer.Click += (_, _) => RestoreLayer();
        Controls.Add(_addLayer);
        Controls.Add(_delLayer);
        Controls.Add(_restoreLayer);

        // v1.33.8：玩家反馈「兼容层安装无法选择安装位置」—— 给当前选中的层一个改目录的入口
        _pickDir = new UiButton { Text = "安装位置", Style = UiButton.Kind.Ghost, IconKind = "folder", Height = 34, MinWidth = 96 };
        _pickDir.Click += (_, _) => PickInstallDir();
        Controls.Add(_pickDir);
        // v1.33.8（用户 m33409 第 2 条）：这五个按钮要挤在一行、还不能压住左边的层信息，
        // 默认 PadH=44 太肥（合计 800+），压到 16 后合计约 540，1320 窗口下正好排在「当前 v…」右侧。
        foreach (var b in new[] { _check, _download, _history, _restore, _pickDir })
        {
            b.PadH = 16;
            b.MinWidth = 92;
        }
    }

    public static ContainerPage CompatLayers(MainForm host) => new(host, "开源兼容层",
        "把 Xbox Series 可执行文件跑在 PC 上的几个层 · 每个层一套参数、一条更新源",
        () => TabDefs(host));

    /// <summary>v1.31.0：内置四层 + 用户自己加的层（layers.json）。加层/删层后按这张表重建页签。</summary>
    /// <summary>
    /// v1.33.9：larp 从 v1.3.0 起同一个 tag 里同时发 amd-windows-amd / linux / windows 三套包，
    /// 而旧的过滤条件只判断名字里有没有 "windows" —— amd-windows-amd-FULL.zip 也含 "windows"，
    /// 且它的资产顺序排在第一位，点「立即更新」就会把 AMD 版覆盖到 NVIDIA 安装目录上。
    /// 这里把 amd / linux / arc 明确排除，只留 NVIDIA 的 Windows 包。
    /// v1.33.11：v1.3.1 起又多了 arc-windows-arc（Intel Arc B 系列），同样含 "windows" 且排在
    /// windows-FULL/UPDATE 之前；「已装过优先 UPDATE」一命中就取到 arc-UPDATE，等于把 Arc 版
    /// 覆盖到 NVIDIA 目录上。三种非 NVIDIA 平台都必须排除。
    /// </summary>
    internal static bool LarpWindowsAsset(string name)
    {
        if (!name.Contains("windows", StringComparison.OrdinalIgnoreCase)) return false;
        if (name.Contains("amd", StringComparison.OrdinalIgnoreCase)) return false;
        if (name.Contains("linux", StringComparison.OrdinalIgnoreCase)) return false;
        if (name.Contains("arc", StringComparison.OrdinalIgnoreCase)) return false;
        return true;
    }

    /// <summary>v1.33.10：「同一个 tag 里挑哪个包」抽成纯函数 —— 界面按钮与 --pick-asset 命令行跑的是同一段逻辑，
    /// 这样不点那个自绘的对比对话框也能验证过滤规则。</summary>
    internal static ReleaseAsset? PickAsset(TabDef tab, ReleaseInfo release, out int hits, out string why)
    {
        why = "";
        var picks = tab.AssetFilter == null
            ? new List<ReleaseAsset>()
            : release.Assets.Where(a => tab.AssetFilter(a.Name) &&
                (a.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) ||
                 a.Name.EndsWith(".7z", StringComparison.OrdinalIgnoreCase))).ToList();
        hits = picks.Count;
        if (picks.Count > 1)
        {
            var installed = tab.LocalExe != null && File.Exists(tab.LocalExe());
            var want = installed ? "update" : "full";
            why = installed ? "本机已装过 → 优先 UPDATE 包" : "本机没装过 → 优先 FULL 包";
            var ordered = picks.Where(a => a.Name.Contains(want, StringComparison.OrdinalIgnoreCase)).ToList();
            if (ordered.Count > 0) picks = ordered;
        }
        if (picks.Count > 0)
            why = (why.Length > 0 ? why + "；" : "") + LeiMeng.Core.I18n.F("过 Windows 过滤的包共 {0} 个", hits);
        else if (tab.AssetFilter != null)
            why = "没有任何包过 Windows 过滤（这个 tag 只有 AMD / Linux 包）";
        return picks.FirstOrDefault();
    }

    private static TabDef[] TabDefs(MainForm host)
    {
        var list = new List<TabDef>
        {
            // v1.28.3：页签顺序与「启动游戏吧」的启动方式下拉一致（larp → Darner → Foxhound → ReVIctory）
            new TabDef
            {
                Name = "Vodka", Icon = "spark", Repo = "skuza-oss/vodka",
                SetDir = v => { var c = host.Config; host.Config.VodkaDir = v; c.Save(); },
                AssetFilter = VodkaWindowsAsset,
                PreferReleaseAsset = true,
                InstallDir = () => host.Config.VodkaDir,
                LocalExe = () => LauncherActions.VodkaExe(host.Config),
                SettingsFiles = () => VodkaSettings(host),
                // v1.33.8：vodka.exe 没有版本资源，读 vodka-launcher.exe 的（0.5.5）—— 之前一直显示「本地构建」
                LocalVersion = () => ComponentVersions.LocalTag("vodka", LauncherActions.VodkaLauncherExe(host.Config), true),
                Create = () => new VodkaPage(host)
            },
            new TabDef
            {
                Name = "Larp", Label = "LarpCity", Icon = "spark", Repo = "gamingwithhomie/larp",
                SetDir = v => { var c = host.Config; host.Config.LarpDir = v; c.Save(); },
                AssetFilter = LarpWindowsAsset,
                PreferReleaseAsset = true,
                InstallDir = () => host.Config.LarpDir,
                LocalExe = () => LauncherActions.LarpExe(host.Config),
                SettingsFiles = () => LarpSettings(host),
                LocalVersion = () => ComponentVersions.LocalTag("larp", LauncherActions.LarpExe(host.Config), true),
                Create = () => new LarpPage(host)
            },
            // v1.33.12：vodka（larp 的 skuza 分支）—— Release 只有一个 vodka-win64.zip，整包解压到程序目录
            new TabDef
            {
                Name = "Darner", Icon = "spark", Repo = "tyr0nsur/Darner",
                SetDir = v => { var c = host.Config; host.Config.DarnerDir = v; c.Save(); },
                InstallDir = () => host.Config.DarnerDir,
                AssetDest = n => "darner.exe",
                LocalExe = () => LauncherActions.DarnerExe(host.Config),
                SettingsFiles = () => DirSettings(host.Config.DarnerHome),
                LocalVersion = () => ComponentVersions.LocalTag("Darner", LauncherActions.DarnerExe(host.Config), true),
                Create = () => new DarnerPage(host)
            },
            new TabDef
            {
                Name = "Foxhound", Icon = "chip", Repo = "readmet3xt-lab/foxhound",
                SetDir = v => { var c = host.Config; host.Config.FoxhoundDir = v; c.Save(); },
                InstallDir = () => host.Config.FoxhoundDir,
                AssetDest = n => "Foxhound.exe",
                LocalExe = () => Path.Combine(host.Config.FoxhoundDir, "Foxhound.exe"),
                SettingsFiles = () => DirSettings(host.Config.FoxhoundDir),
                LocalVersion = () => ComponentVersions.LocalTag("Foxhound", Path.Combine(host.Config.FoxhoundDir, "Foxhound.exe")),
                Create = () => new FoxhoundPage(host)
            },
            new TabDef
            {
                Name = "ReVIctory", Icon = "spark", Repo = "ReTerryDavis/ReVIctory",
                SetDir = v => { var c = host.Config; host.Config.RevictoryDir = v; c.Save(); },
                InstallDir = () => host.Config.RevictoryDir,
                AssetDest = n => Path.Combine("target", "release", "victory.exe"),
                LocalExe = () => LauncherActions.RevictoryExe(host.Config),
                SettingsFiles = () => DirSettings(host.Config.RevictoryDir),
                LocalVersion = () => ComponentVersions.LocalTag("ReVIctory", LauncherActions.RevictoryExe(host.Config), true),
                Create = () => new RevictoryPage(host)
            },
        };

        // v1.31.0：用户自己加的层 —— 设置页由这层自己的配置文件生成
        foreach (var l in LayerStore.All())
        {
            var layer = l;
            list.Add(new TabDef
            {
                Name = layer.Name, Icon = "chip", Repo = layer.Repo,
                PreferReleaseAsset = true,
                InstallDir = () => layer.InstallDir,
                LocalExe = () => layer.ExePath,
                SettingsFiles = () => LayerStore.ConfigCandidates(layer.InstallDir).ToArray(),
                LocalVersion = () => ComponentVersions.LocalTag(layer.Name, layer.ExePath),
                Create = () => new CustomLayerPage(host, layer)
            });
        }
        // v1.31.2：被隐藏的内置层不在页签里出现（自定义层不受影响）
        var hidden = host.Config.HiddenLayers ?? new List<string>();
        if (hidden.Count > 0) list.RemoveAll(t => hidden.Contains(t.Name, StringComparer.OrdinalIgnoreCase));
        return list.ToArray();
    }


    // v1.31.0：添加层 —— 粘贴 GitHub 链接，下载安装后按这层自己的配置文件生成设置页
    private void AddLayer()
    {
        using var dlg = new AddLayerDialog(Host);
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
        RebuildTabs(_tabs.Count);
        Host.SetStatus(LeiMeng.Core.I18n.T("已添加层：") + (dlg.Result?.Name ?? ""));
    }

    /// <summary>
    /// v1.31.2：删除层直接作用于当前选中的层（不再弹菜单挑层）。
    /// 自定义层 → 三选一对话框（只删登记 / 连程序目录 / 取消）+ 是否先备份；
    /// 内置四层 → 只能「隐藏」（启动逻辑硬编码在启动器里），文件一个都不动，点「恢复层」随时回来。
    /// </summary>
    private void RemoveLayer()
    {
        var tab = Current;
        if (tab == null) return;
        var custom = LayerStore.Find(tab.Name);
        var isBuiltin = custom == null;
        var installDir = custom?.InstallDir ?? tab.InstallDir?.Invoke() ?? "";
        var repo = custom?.Repo ?? tab.Repo;

        using var dlg = new DeleteLayerDialog(tab.Name, installDir, repo, isBuiltin);
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;

        var notes = new List<string>();
        if (dlg.Backup && installDir.Length > 0)
        {
            var (bok, bdir, bmsg) = LayerBackup.Create(tab.Name, installDir, "删除前", LayerStore.ConfigCandidates(installDir));
            if (bok) { Logger.Ok("[" + tab.Name + "] " + bmsg); notes.Add(LeiMeng.Core.I18n.T("已备份：") + bdir); }
            else { Logger.Error("[" + tab.Name + "] " + bmsg); notes.Add(LeiMeng.Core.I18n.T("备份失败：") + bmsg); }
        }

        if (dlg.Choice == DeleteLayerDialog.Mode.Hide)
        {
            // v1.31.2：内置层除了「隐藏」，还可以顺手把程序目录清掉（保留 data\ 存档），用户要求「四个官方层也要能删」
            if (dlg.Wipe && installDir.Length > 0)
            {
                var ans = MessageBoxOwned(
                    LeiMeng.Core.I18n.F("「{0}」的程序目录里，除了 data\\（存档）以外的文件都会被删掉：\n{1}\n\n这一层要重新装一遍才能再用，确定吗？", (tab.Name), (installDir)),
                    LeiMeng.Core.I18n.T("清程序目录"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                if (ans == DialogResult.Yes)
                {
                    var wiped = WipeDir(installDir);
                    notes.Add(wiped);
                    Logger.Ok("[" + tab.Name + "] " + wiped);
                }
                else notes.Add("已跳过清程序目录");
            }
            var cfg = Host.Config;
            if (!cfg.HiddenLayers.Contains(tab.Name, StringComparer.OrdinalIgnoreCase)) cfg.HiddenLayers.Add(tab.Name);
            cfg.Save();
            notes.Add("已隐藏 " + tab.Name + "（点「恢复层」随时装回来）");
            Logger.Info("[" + tab.Name + LeiMeng.Core.I18n.T("] 内置层已隐藏"));
            Host.SetStatus(string.Join(" · ", notes));
            RebuildTabs(0);
            return;
        }

        if (dlg.Choice == DeleteLayerDialog.Mode.WithDirectory && installDir.Length > 0)
        {
            try
            {
                if (Directory.Exists(installDir))
                {
                    Directory.Delete(installDir, true);
                    notes.Add("已删除程序目录：" + installDir);
                    Logger.Ok("[" + tab.Name + LeiMeng.Core.I18n.T("] 已删除程序目录 ") + installDir);
                }
            }
            catch (Exception ex) { notes.Add(LeiMeng.Core.I18n.T("删目录失败：") + ex.Message); Logger.Error("[" + tab.Name + "] " + ex.Message); }
        }

        if (custom != null)
        {
            var (ok, msg) = LayerStore.Remove(tab.Name);
            if (ok) Logger.Ok(msg); else Logger.Error(msg);
            notes.Insert(0, msg);
        }
        Host.SetStatus(string.Join(" · ", notes));
        RebuildTabs(0);
    }

    /// <summary>v1.31.2：清掉某层的程序目录内容，但保留 data\\（存档）。返回一句摘要给状态栏。</summary>
    private static string WipeDir(string dir)
    {
        if (dir.Length == 0 || !Directory.Exists(dir)) return "程序目录不存在，跳过";
        int items = 0, keeps = 0, failed = 0;
        foreach (var sub in Directory.GetFileSystemEntries(dir))
        {
            if (string.Equals(Path.GetFileName(sub), "data", StringComparison.OrdinalIgnoreCase)) { keeps++; continue; }
            try
            {
                if (Directory.Exists(sub)) Directory.Delete(sub, true);
                else File.Delete(sub);
                items++;
            }
            catch (Exception ex)
            {
                failed++;
                Logger.Warn(LeiMeng.Core.I18n.T("清 ") + sub + LeiMeng.Core.I18n.T(" 失败：") + ex.Message);
            }
        }
        return LeiMeng.Core.I18n.F("已清程序目录 {0} 项", (items)) + (keeps > 0 ? LeiMeng.Core.I18n.F(" · 保留 data\\ {0} 项", (keeps)) : "") + (failed > 0 ? LeiMeng.Core.I18n.F(" · {0} 项删不掉", (failed)) : "");
    }

    /// <summary>v1.33.8：改当前这一层的安装目录（更新包会覆盖到这里，data\ 存档不动）。</summary>
    private void PickInstallDir()
    {
        var tab = Current;
        if (tab == null) return;
        if (tab.SetDir == null)
        {
            Host.SetStatus(LeiMeng.Core.I18n.T("自定义层的安装目录在「添加层」时确定，改不了"));
            return;
        }
        var cur = tab.InstallDir?.Invoke() ?? "";
        using var dlg = new FolderBrowserDialog
        {
            Description = "选「" + tab.Name + "」的安装目录（更新包解压到这里，data\\ 存档目录会被保留）",
            UseDescriptionForTitle = true
        };
        if (cur.Length > 0 && Directory.Exists(cur)) dlg.SelectedPath = cur;
        if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
        var idx = _tabs.IndexOf(tab);
        tab.SetDir(dlg.SelectedPath);
        // v1.34.8（玩家 m38202）：数据目录（data\ cache\ logs\）原来那块的盘可能已经不在，
        // 换了安装位置就顺手把它也搬过来，否则启动时建 data\ 照样失败。
        var moved = LauncherActions.AdoptInstallDir(Host.Config, tab.Name, dlg.SelectedPath);
        Logger.Info("[" + tab.Name + LeiMeng.Core.I18n.T("] 安装目录改成 ") + dlg.SelectedPath);
        Host.SetStatus(LeiMeng.Core.I18n.T("已改安装目录：") + dlg.SelectedPath + (moved.Length > 0 ? " · " + moved : ""));
        RebuildTabs(idx < 0 ? 0 : idx);
    }

    /// <summary>v1.31.2：把隐藏过的内置层放回界面。</summary>
    private void RestoreLayer()
    {
        var cfg = Host.Config;
        var hidden = cfg.HiddenLayers ?? new List<string>();
        if (hidden.Count == 0) { Host.SetStatus(LeiMeng.Core.I18n.T("没有隐藏的层")); return; }
        var menu = new ContextMenuStrip { BackColor = Theme.Panel, ForeColor = Theme.Text, ShowImageMargin = false };
        foreach (var name in hidden.ToList())
        {
            var n = name;
            var it = new ToolStripMenuItem("恢复 " + n) { ForeColor = Theme.Text };
            it.Click += (_, _) =>
            {
                cfg.HiddenLayers.RemoveAll(x => string.Equals(x, n, StringComparison.OrdinalIgnoreCase));
                cfg.Save();
                Logger.Info("[" + n + LeiMeng.Core.I18n.T("] 已恢复显示"));
                Host.SetStatus(LeiMeng.Core.I18n.T("已恢复 ") + n);
                RebuildTabs(0);
            };
            menu.Items.Add(it);
        }
        menu.Show(_restoreLayer, new Point(0, _restoreLayer.Height + 4));
    }

    /// <summary>v1.31.0：加/删层后重建页签 —— 旧页与旧按钮全部释放，再按最新的层表建一遍。</summary>
    private void RebuildTabs(int select)
    {
        foreach (var b in _tabButtons) { Controls.Remove(b); b.Dispose(); }
        _tabButtons.Clear();
        foreach (var p in _pages.Values) { _body.Controls.Remove(p); p.Dispose(); }
        _pages.Clear();
        _tabs.Clear();
        _tabs.AddRange(_factory());

        for (int i = 0; i < _tabs.Count; i++)
        {
            var idx = i;
            var b = new UiButton { Text = _tabs[i].Show, IconKind = _tabs[i].Icon, Style = UiButton.Kind.Ghost, Height = 38, MinWidth = 124 };
            b.Click += (_, _) => { if (_active != idx) { UiSound.Click(); Activate(idx); } };
            Controls.Add(b);
            _tabButtons.Add(b);
        }
        _active = -1;
        if (_tabs.Count > 0) Activate(Math.Clamp(select, 0, _tabs.Count - 1));
        LayoutContent();
    }

    private TabDef? Current => _active >= 0 && _active < _tabs.Count ? _tabs[_active] : null;

    /// <summary>
    /// v1.7.4：比较对象改成界面显示的「当前版本」（VerText：更新记录 → exe 版本 → 本地日期）。
    /// 原来拿 tab.Version（通常为空）比较，导致版本一致也永远提示「发现新版本」。
    /// </summary>
    private bool IsNewer(TabDef tab, string tag)
    {
        var cur = VerText(tab);
        if (string.IsNullOrWhiteSpace(cur) || cur == "未标注" || cur == "本地构建") return true;
        return GitHubService.CompareVersions(tag, cur) > 0;
    }

    private string VerText(TabDef tab)
    {
        if (!string.IsNullOrWhiteSpace(tab.Version)) return tab.Version;
        var local = tab.LocalVersion?.Invoke() ?? "";
        return string.IsNullOrWhiteSpace(local) ? "未标注" : local;
    }

    /// <summary>把下载到的更新包解压覆盖到安装目录；旧文件先备份到 updates\backup-时间戳。</summary>
    private static (int copied, string msg) InstallArchive(string archive, string targetDir, IProgress<(int done, int total)>? progress = null, string destRel = "")
    {
        if (string.IsNullOrWhiteSpace(targetDir)) return (0, "没有配置安装目录");
        if (!File.Exists(archive)) return (0, "更新包不存在");

        // v1.34.16（玩家 m40105）：7z / rar 以前被当成「单文件」直接复制进层目录，装完等于没装。
        // 与其悄悄放一个压缩包进去，不如当场说清只认 zip 与 exe。
        var ext = Path.GetExtension(archive).ToLowerInvariant();
        if (ext is ".7z" or ".rar" or ".tar" or ".gz" or ".bz2" or ".xz")
            return (0, LeiMeng.Core.I18n.F("只认 zip 压缩包和 exe 单文件；{0} 请先解压成文件夹，或者换一个 zip 包。", ext));

        // v1.33.5：Darner / Foxhound / ReVIctory 的 Release 只有一个裸 exe（不是 zip）。
        // 以前这里一律判成「附件不是 zip」直接放弃，玩家点完更新仍然缺文件 —— 现在按 AssetDest 落到安装目录里。
        if (!archive.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            var rel = destRel.Length > 0 ? destRel : Path.GetFileName(archive);
            var one = Path.Combine(targetDir, rel);
            try
            {
                var odir = Path.GetDirectoryName(one);
                if (!string.IsNullOrEmpty(odir)) Directory.CreateDirectory(odir);
                if (File.Exists(one))
                {
                    var bstamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
                    var obak = Path.Combine(AppPaths.BaseDir, "updates", "backup-" + bstamp, rel);
                    var obdir = Path.GetDirectoryName(obak);
                    if (!string.IsNullOrEmpty(obdir)) Directory.CreateDirectory(obdir);
                    File.Copy(one, obak, true);
                }
                File.Copy(archive, one, true);
                progress?.Report((1, 1));
                Logger.Ok("单文件安装到 " + one + "（" + new FileInfo(one).Length + " 字节）");
                return (1, LeiMeng.Core.I18n.T("单文件已放到 ") + rel);
            }
            catch (Exception ex)
            {
                var why1 = InstallGuard.Explain(ex);
                Logger.Error(LeiMeng.Core.I18n.T("安装单文件失败：") + why1);
                return (0, LeiMeng.Core.I18n.T("安装失败：") + why1);
            }
        }

        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        var work = Path.Combine(AppPaths.BaseDir, "updates", "extract-" + stamp);
        var backup = Path.Combine(AppPaths.BaseDir, "updates", "backup-" + stamp);
        try
        {
            Directory.CreateDirectory(work);
            // v1.34.16（玩家 m40105）：改为逐条解压 —— 被杀软拦掉一个文件不至于整次安装报废，
            // 解不出来的条目写进 install-*.log，弹窗里能打开看。
            var report = InstallGuard.ReportPath();
            var (unzipped, badZip, badSample) = InstallGuard.ExtractZip(archive, work, report);
            if (unzipped == 0)
            {
                Logger.Error(I18n.T("压缩包一个文件都没解出来：") + archive);
                return (0, I18n.T("压缩包里的文件一个都没解出来 —— 包可能损坏，或者被杀毒软件拦了。") + "\n\n" +
                    string.Join("\n", badSample) + "\n" + I18n.F("明细：{0}", report));
            }
            var root = work;
            var subs = Directory.GetDirectories(work);
            if (subs.Length == 1 && Directory.GetFiles(work).Length == 0) root = subs[0];

            Directory.CreateDirectory(targetDir);
            var allFiles = Directory.GetFiles(root, "*", SearchOption.AllDirectories);
            int copied = 0, badCopy = 0, total = allFiles.Length;
            progress?.Report((0, total));
            foreach (var src in allFiles)
            {
                var rel = Path.GetRelativePath(root, src);
                var dst = Path.Combine(targetDir, rel);
                try
                {
                    var dir = Path.GetDirectoryName(dst);
                    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                    if (File.Exists(dst))
                    {
                        var bak = Path.Combine(backup, rel);
                        var bdir = Path.GetDirectoryName(bak);
                        if (!string.IsNullOrEmpty(bdir)) Directory.CreateDirectory(bdir);
                        File.Copy(dst, bak, true);
                    }
                    File.Copy(src, dst, true);
                    copied++;
                }
                catch (Exception ex)
                {
                    // v1.34.16：被占用 / 被拦下的单个文件不该拖垮整次安装
                    badCopy++;
                    var why = InstallGuard.Explain(ex);
                    if (badCopy <= 5) Logger.Warn(I18n.F("没写成 {0}：{1}", rel, why));
                    try
                    {
                        File.AppendAllText(report, DateTime.Now.ToString("HH:mm:ss") + "  " + rel + "  ->  " + why + "\r\n");
                    }
                    catch { }
                }
                progress?.Report((copied, total));
            }
            try { Directory.Delete(work, true); } catch { }
            if (copied == 0)
            {
                Logger.Error(I18n.F("覆盖安装 {0} 一个文件都没写成", targetDir));
                return (0, I18n.T("目标目录里一个文件都没写成 —— 多半是目录没有写权限，或者文件全被占用了。") + "\n" + I18n.F("明细：{0}", report));
            }
            Logger.Ok($"覆盖安装到 {targetDir}：{copied} 个文件（失败 {badZip + badCopy}）· 旧文件备份在 {backup}");
            if (badZip + badCopy > 0)
                return (copied, I18n.F("有 {0} 个文件没写成（明细 {1}）· 旧文件已备份到 updates\\backup-{2}", (badZip + badCopy), report, stamp));
            return (copied, LeiMeng.Core.I18n.T("旧文件已备份到 ") + "updates\\backup-" + stamp);
        }
        catch (Exception ex)
        {
            var why = InstallGuard.Explain(ex);
            Logger.Error(LeiMeng.Core.I18n.T("覆盖安装失败：") + why);
            return (0, LeiMeng.Core.I18n.T("覆盖失败：") + why);
        }
    }

    private void Activate(int index)
    {
        if (index < 0 || index >= _tabs.Count) return;
        if (!_pages.TryGetValue(index, out var page))
        {
            page = _tabs[index].Create();
            page.Compact = true;
            page.Dock = DockStyle.Fill;
            _pages[index] = page;
        }
        _body.SuspendLayout();
        _body.Controls.Clear();
        _body.Controls.Add(page);
        _body.ResumeLayout();
        _active = index;
        _release = null;
        _state = string.IsNullOrWhiteSpace(_tabs[index].Repo) ? Upd.NoSource : Upd.Unknown;
        _updateText = _state == Upd.NoSource ? I18n.T("没有独立发布源，直接看本地版本") : I18n.T("尚未检查");
        for (int i = 0; i < _tabButtons.Count; i++)
        {
            ToggleBtn(_tabButtons[i], i == index);
            _tabButtons[i].Invalidate();
        }
        SyncDownloadButton();
        page.OnShown();
        Invalidate();
        Host.SetStatus($"{Title} · {_tabs[index].Show}");

        // v1.7.1：进页面就自动查更新（每个 tab 每会话只自动查一次，之后点「检查更新」手动重查）
        if (!_autoChecked.Contains(index) && !string.IsNullOrWhiteSpace(_tabs[index].Repo))
        {
            _autoChecked.Add(index);
            _updateText = "自动检查更新…";
            Invalidate();
            Logger.Info($"自动检查 {_tabs[index].Name} 更新（静默，不弹对比窗）");
            BeginInvoke(new Action(() => { _ = CheckUpdateCore(false); }));
        }
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        LayoutContent();
    }

    private void LayoutContent()
    {
        if (Width < 400) return;
        int y = ContentTop;
        // v1.31.0：添加层 / 删除层 靠右，跟页签同一行；v1.31.2 多一个「恢复层」（有隐藏层时才显示）
        _restoreLayer.Visible = (Host.Config.HiddenLayers?.Count ?? 0) > 0;
        // v1.31.2：先把右侧按钮的宽度算出来当边界，页签排到边界就换行，否则层一多就会盖住「添加层」
        var tail = new List<UiButton>();
        foreach (var b in new[] { _delLayer, _restoreLayer, _addLayer })
        {
            if (!b.Visible) continue;
            b.SyncWidth();
            tail.Add(b);
        }
        int limit = Width - Pad;
        foreach (var b in tail) limit -= b.Width + 8;
        int x = Pad;
        foreach (var b in _tabButtons)
        {
            b.SyncWidth();
            if (x > Pad && x + b.Width > limit) { x = Pad; y += 38 + 6; }
            b.SetBounds(x, y, b.Width, 38);
            x += b.Width + 8;
        }
        int lx = Width - Pad;
        foreach (var b in tail)
        {
            lx -= b.Width;
            b.SetBounds(lx, ContentTop + 2, b.Width, 34);
            lx -= 8;
        }
        _barTop = y + 46;

        // v1.33.8（用户 m33409 第 2 条）：安装位置并进这一行，紧挨在「还原上个版本」左边
        // v1.33.8（用户 m33677 第 1 条）：顺序跟模组管理器的工具卡完全一致 ——
        // 从左到右 安装位置｜检查更新｜立即更新｜历史版本｜还原上个版本（数组倒着喂，从右往左摆）
        int bx = Width - Pad - 16;
        foreach (var b in new[] { _restore, _history, _download, _check, _pickDir, _local })
        {
            b.SyncWidth();
            bx -= b.Width;
            b.SetBounds(bx, _barTop + 24, b.Width, 34);
            bx -= 8;
        }

        int bodyTop = _barTop + BarH + 8;
        _body.SetBounds(Pad, bodyTop, Width - Pad * 2, Math.Max(120, Height - bodyTop - 8));
    }

    public override void OnShown()
    {
        if (_active < 0) Activate(0);
        LayoutContent();
        if (_pages.TryGetValue(_active, out var p)) p.OnShown();
    }

    private void SyncDownloadButton()
    {
        // v1.33.2：larp 被锁定时上游有新版本、只是故意不装 —— 按钮不能写「无需更新」
        var tabNow = Current;
        bool lockedNewer = _state == Upd.Latest && _release != null && tabNow != null
            && string.Equals(tabNow.Name, "larp", StringComparison.OrdinalIgnoreCase)
            && Host.Config.LarpLock
            && GitHubService.CompareVersions(_release.Tag, VerText(tabNow)) > 0;
        if (lockedNewer)
        {
            _download.Text = "立即更新";
            _download.Style = UiButton.Kind.Soft;
        }
        else { switch (_state)
        {
            case Upd.Latest:
                _download.Text = "无需更新";
                _download.Style = UiButton.Kind.Ghost;
                break;
            case Upd.Newer:
                _download.Text = "立即更新";
                _download.Style = UiButton.Kind.Primary;
                break;
            default:
                _download.Text = "立即更新";
                _download.Style = UiButton.Kind.Soft;
                break;
        } }
        _download.SyncWidth();
        _download.Invalidate();
        LayoutContent();
    }

    // v1.30.0：点按钮 = 手动检查（会弹版本对比窗）；进页面自动查 = 静默，只改状态文字
    private void CheckUpdate() => _ = CheckUpdateCore(true);

    private async Task CheckUpdateCore(bool interactive)
    {
        var tab = Current;
        if (tab == null) return;
        if (string.IsNullOrWhiteSpace(tab.Repo))
        {
            _state = Upd.NoSource;
            _updateText = "没有独立发布源";
            SyncDownloadButton();
            Invalidate();
            return;
        }
        _updateText = I18n.T("检查中…");
        Invalidate();

        string err = "";
        ReleaseInfo? info = null;
        for (int attempt = 0; attempt < 3 && info == null; attempt++)
        {
            (info, err) = await GitHubService.GetLatestAsync(tab.Repo);
            if (info == null && (err.Contains("404") || err.Contains("403") || err.Contains("429") || err.Contains("451"))) break;
            if (info == null && attempt < 2) await Task.Delay(700);
        }

        if (info == null)
        {
            _release = null;
            if (err.Contains("404"))
            {
                _state = Upd.NoRelease;
                _updateText = "仓库没有 Release 记录";
            }
            else if (GitHubService.Cooling || err.Contains("限流") || err.Contains("403") || err.Contains("429"))
            {
                _state = Upd.Failed;
                _updateText = GitHubService.QuotaShort();
            }
            else if (err.Contains("451"))
            {
                _state = Upd.Failed;
                _updateText = "451 · 法律限制，点「仓库页」查看";
            }
            else
            {
                _state = Upd.Failed;
                _updateText = "检查失败：" + Short(err);
            }
            Logger.Warn($"{tab.Name} 检查更新失败：{err}");
            // v1.33.2：手动点检查更新撞上限流时，把恢复时间和解法说清楚（卡片上只放得下一行）
            if (interactive && GitHubService.Cooling) ShowQuotaBox(tab.Name);
        }
        else
        {
            _release = info;
            bool newer = IsNewer(tab, info.Tag);
            // v1.28.14：larp 版本锁定 —— 上游 v1.1.11 起会把游戏 TAA 强制压成 0，
            // 画面出现大块灰紫马赛克与环境黑闪（play.log 的 ours put in 行会多出 taa 0）。
            // 锁定后只提示、不自动升级；真要升级在「立即更新」上二次确认。
            if (newer && string.Equals(tab.Name, "larp", StringComparison.OrdinalIgnoreCase) && Host.Config.LarpLock)
            {
                _state = Upd.Latest;
                _updateText = LeiMeng.Core.I18n.F("未更新 · 最新版本 {0}（锁定在 {1} · 上游会强制关 TAA，画面出马赛克）", (TagText(info)), (VerText(tab)));
            }
            // 上游有时只发非 Windows 包（比如 larp 的 v1.1.8 只有 linux-proton），这时别报「发现新版本」
            else if (newer && tab.AssetFilter != null && info.Assets.Count > 0 && !info.Assets.Any(a => tab.AssetFilter(a.Name)))
                {
                newer = false;
                _state = Upd.Latest;
                _updateText = LeiMeng.Core.I18n.F("上游 {0} 只有 AMD / Linux 包 · Windows NVIDIA 版停在 {1}", (info.Tag), (VerText(tab)));
            }
            else
            {
                _state = newer ? Upd.Newer : Upd.Latest;
                _updateText = newer ? I18n.T("发现新版本") + " " + info.Tag : I18n.T("已是最新") + " (" + info.Tag + ")";
            }
            if (GitHubService.LastWasCached) _updateText += GitHubService.LastNote;
            else if (info.Assets.Count == 0) _updateText += I18n.T(" · Release 无附件，可去仓库页手动取");
            Logger.Info(LeiMeng.Core.I18n.F("{0}：当前 {1} → 最新 {2}（{3}）", (tab.Name), (VerText(tab)), (info.Tag), (_updateText)));
        }
        Host.SetStatus(tab.Name + " · " + _updateText);
        SyncDownloadButton();
        Invalidate();
        if (interactive) await AfterManualCheck(tab, info);
    }

    /// <summary>v1.33.2：版本号后面标出预发布，免得把 v1.2.6-rc.2 当成正式版。</summary>
    private static string TagText(ReleaseInfo i) => i.PreRelease ? i.Tag + I18n.T(" · 预发布") : i.Tag;

    /// <summary>v1.33.2：GitHub 匿名额度（60 次/小时）刚用完时的说明框。</summary>
    private void ShowQuotaBox(string layer)
    {
        var at = DateTime.Now.AddSeconds(GitHubService.CooldownSeconds).ToString("HH:mm");
        var mins = Math.Max(1, GitHubService.CooldownSeconds / 60);
        var text = LeiMeng.Core.I18n.F("GitHub 匿名额度每小时 60 次，刚用完。\n大约 {1} 分钟后（{0}）恢复。\n\n这段时间点「检查更新」\n都会是这个提示。\n\n想马上用：在 launcher.config.json 里\n填 GitHubToken（GitHub 设置里建令牌，\n公开仓库只读即可），重启启动器，\n额度变成 5000 次/小时。\n\n这次没有改动任何文件。", at, mins);
        MessageBoxOwned(text, layer + " · " + I18n.T("检查更新"));
    }

    /// <summary>v1.33.2：弹窗要带 owner 才居中在启动器窗口里；不带 owner 会居中屏幕，1000 宽窗口会把右半边裁掉。</summary>
    private DialogResult MessageBoxOwned(string text, string caption, MessageBoxButtons buttons = MessageBoxButtons.OK, MessageBoxIcon icon = MessageBoxIcon.Information, MessageBoxDefaultButton def = MessageBoxDefaultButton.Button1)
    {
        var owner = FindForm();
        if (owner != null) return MessageBox.Show(owner, text, caption, buttons, icon, def);
        return MessageBox.Show(text, caption, buttons, icon, def);
    }

    private static string Short(string err, int max = 58)
    {
        if (string.IsNullOrWhiteSpace(err)) return "未知错误";
        var s = err.Replace("\r", " ").Replace("\n", " ").Trim();
        return s.Length > max ? s.Substring(0, max) + "…" : s;
    }

    private async void Download()
    {
        var tab = Current;
        if (tab == null) return;

        if (_state == Upd.Latest)
        {
            // v1.28.14：larp 被锁定时「已是最新」其实是「被锁定」，点它要能二次确认升级（默认否）
            if (string.Equals(tab.Name, "larp", StringComparison.OrdinalIgnoreCase) && Host.Config.LarpLock && _release != null
                && !string.Equals(_release.Tag, VerText(tab), StringComparison.OrdinalIgnoreCase))
            {
                var ans = MessageBoxOwned(
                    LeiMeng.Core.I18n.F("larp 当前 {0}，上游 {1} 会强制把游戏的 TAA 关掉，", (VerText(tab)), (_release.Tag)) +
                    "画面出现大块灰紫色马赛克与环境黑闪（v1.1.11 版引入，v1.1.8 没有这项）。\n\n" +
                    LeiMeng.Core.I18n.F("真要升级到 {0} 吗？升级后想恢复，得再回退一次 v1.1.8。", (_release.Tag)),
                    "larp 版本锁定", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (ans != DialogResult.Yes)
                {
                    Host.SetStatus(LeiMeng.Core.I18n.F("larp 保持 {0}（版本锁定）", (VerText(tab))));
                    return;
                }
                _state = Upd.Newer;
                SyncDownloadButton();
            }
            else
            {
                Host.SetStatus(LeiMeng.Core.I18n.F("{0} 已是最新版本 {1}", (tab.Name), (VerText(tab))));
                return;
            }
        }
        if (_state == Upd.Unknown)
        {
            _updateText = "先检查版本…";
            Invalidate();
            var (info, err) = await GitHubService.GetLatestAsync(tab.Repo);
            if (info == null)
            {
                _state = err.Contains("404") ? Upd.NoRelease : Upd.Failed;
                _updateText = err.Contains("404") ? "仓库没有 Release 记录"
                    : err.Contains("451") ? "451 · 法律限制，点「仓库页」查看"
                    : GitHubService.Cooling ? GitHubService.QuotaShort()
                    : "检查失败：" + Short(err, 40);
                SyncDownloadButton();
                Invalidate();
                return;
            }
            _release = info;
            bool newer = IsNewer(tab, info.Tag);
            _state = newer ? Upd.Newer : Upd.Latest;
            SyncDownloadButton();
            Invalidate();
            if (!newer)
            {
                _updateText = I18n.T("已是最新") + " (" + info.Tag + ")";
                Invalidate();
                return;
            }
        }

        if (_state == Upd.NoRelease || _state == Upd.NoSource || _state == Upd.Failed || _release == null)
        {
            // v1.12.0：「仓库页」按钮已按需求删掉，失败只给提示，不再自动弹浏览器
            _updateText = LeiMeng.Core.I18n.F("{0} 没有可用的发布源 · 手动下载后放进安装目录", (tab.Name));
            Invalidate();
            return;
        }

        // v1.33.2：检查更新可能是用发布页（Atom）兜底的，没有附件列表 —— 真下载前补一次
        if (_release.Assets.Count == 0) _release = await GitHubService.GetReleaseByTagAsync(tab.Repo, _release.Tag) ?? _release;
        if (_release.Assets.Count == 0)
        {
            _state = Upd.Failed;
            _updateText = I18n.T("拿不到附件列表（GitHub 限流）· 稍等或去仓库页手动下");
            SyncDownloadButton();
            Invalidate();
            return;
        }

        // v1.33.2：动手前先把两版说明摆出来 —— 检查更新只比对，确认这步挪到真正下载这里
        if (!await ConfirmDiffAsync(tab, _release, VerText(tab))) return;

        // v1.30.0：下载安装这段抽进 InstallAsync —— 「立即更新」「历史版本」「本机未安装自动装」三条路都走它，
        // 它负责「先备份当前版本与设置 → 下载覆盖 → 完成后弹报告」。
        await InstallAsync(tab, _release, VerText(tab));
    }

    /// <summary>v1.30.0：一个层在本机目录里能找到的设置文件（*.ini / *.toml / *.json / *.cfg，只看该目录一层）。</summary>
    private static string[] DirSettings(string? dir)
    {
        var list = new List<string>();
        try
        {
            if (string.IsNullOrWhiteSpace(dir) || !Directory.Exists(dir)) return list.ToArray();
            foreach (var pat in new[] { "*.ini", "*.toml", "*.json", "*.cfg" })
                foreach (var f in Directory.GetFiles(dir, pat))
                    if (!list.Contains(f)) list.Add(f);
        }
        catch { }
        return list.ToArray();
    }

    /// <summary>v1.30.0：larp 的设置文件 —— options.ini / controls.ini / data\&lt;title&gt;\settings.ini（存档目录不碰）。</summary>
    private static string[] LarpSettings(MainForm host)
    {
        var list = DirSettings(host.Config.LarpDir).ToList();
        try
        {
            var data = Path.Combine(host.Config.LarpDir, "data");
            if (Directory.Exists(data))
                foreach (var d in Directory.GetDirectories(data))
                {
                    var f = Path.Combine(d, "settings.ini");
                    if (File.Exists(f) && !list.Contains(f)) list.Add(f);
                }
        }
        catch { }
        return list.ToArray();
    }

    /// <summary>v1.33.12：vodka 的设置文件 —— bindings.ini / RTX40MFG-UI.ini / data\&lt;title&gt;\settings.ini。</summary>
    private static string[] VodkaSettings(MainForm host)
    {
        var list = DirSettings(host.Config.VodkaDir).ToList();
        try
        {
            var data = Path.Combine(host.Config.VodkaDir, "data");
            if (Directory.Exists(data))
                foreach (var d in Directory.GetDirectories(data))
                {
                    var f = Path.Combine(d, "settings.ini");
                    if (File.Exists(f) && !list.Contains(f)) list.Add(f);
                }
        }
        catch { }
        return list.ToArray();
    }

    /// <summary>v1.33.12：vodka 的 Release 附件叫 vodka-win64.zip —— 名字里带 win 的 zip，排除 AMD / Linux / Arc 包。</summary>
    internal static bool VodkaWindowsAsset(string name)
    {
        if (!name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) return false;
        if (!name.Contains("win", StringComparison.OrdinalIgnoreCase)) return false;
        if (name.Contains("amd", StringComparison.OrdinalIgnoreCase)) return false;
        if (name.Contains("linux", StringComparison.OrdinalIgnoreCase)) return false;
        if (name.Contains("arc", StringComparison.OrdinalIgnoreCase)) return false;
        return true;
    }

    /// <summary>
    /// v1.30.0：装一个指定版本。顺序是用户要的那一套 ——
    /// ① 先把当前版本文件与设置备份到 layer-backup\&lt;层&gt;\&lt;tag&gt;-&lt;时间&gt;（备份失败会问要不要继续）
    /// ② 下载（源码包优先，否则 Release 附件）并覆盖安装
    /// ③ 完成后弹「优化 / 修复 / 可能的 BUG」报告。
    /// </summary>
    private async Task<bool> InstallAsync(TabDef tab, ReleaseInfo release, string? fromTag = null)
    {
        if (release == null) { Logger.Warn(tab.Name + LeiMeng.Core.I18n.T(" 没有可安装的版本")); return false; }
        var dir = tab.InstallDir?.Invoke() ?? "";
        var cur = string.IsNullOrWhiteSpace(fromTag) ? VerText(tab) : fromTag!;
        _lastBackup = "";

        if (!string.IsNullOrWhiteSpace(dir) && Directory.Exists(dir))
        {
            Host.SetStatus(LeiMeng.Core.I18n.F("{0} 更新前备份当前版本…", (tab.Name)));
            _updateText = "更新前备份当前版本与设置…";
            Invalidate();
            var (bok, bdir, bmsg) = LayerBackup.Create(tab.Name, dir, cur, tab.SettingsFiles?.Invoke() ?? Array.Empty<string>());
            if (!bok)
            {
                var ans = MessageBoxOwned(LeiMeng.Core.I18n.F("备份失败：{0}\\n\\n还继续更新吗？不备份就更新，出问题只能自己重下旧版。", (bmsg)),
                    tab.Name + " · 备份失败", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (ans != DialogResult.Yes)
                {
                    _updateText = "已取消更新（备份失败）";
                    Invalidate();
                    return false;
                }
            }
            else
            {
                _lastBackup = bdir;
                Logger.Info($"[{tab.Name}] 更新前已备份 {cur}：{bdir}（{bmsg}）");
            }
        }

        _release = release;
        _state = Upd.Newer;
        SyncDownloadButton();

        // 源码包优先（PreferReleaseAsset 的层跳过这步：源码里没有 bin\exe）
        var tag = release.Tag ?? "";
        // v1.34.7：先探一次下载通道 —— 只有几十 KB/s 时，几十 MB 的源码整包会连着几轮被时间片切断，
        // 玩家干等三四分钟才看到「下载失败」；这种情况直接取小的 Release 附件
        if (tag.Length > 0 && !tab.PreferReleaseAsset && (GitHubService.Channels.Count == 0 || DateTimeOffset.Now - GitHubService.ChannelsAt > TimeSpan.FromMinutes(10)))
        {
            try { await GitHubService.ProbeChannelsAsync(GitHubService.ProbeUrl); } catch { }
        }
        var slowLink = GitHubService.BestKbps > 0 && GitHubService.BestKbps < 150;
        if (slowLink) Logger.Warn(I18n.F("下载通道最快只有 {0} KB/s，跳过源码整包，改取 Release 附件", GitHubService.BestKbps));
        if (tag.Length > 0 && !tab.PreferReleaseAsset && !slowLink)
        {
            Host.SetStatus(LeiMeng.Core.I18n.F("{0} 正在获取 {1} 的完整源码包…", (tab.Name), (tag)));
            var zipName = tab.Repo.Replace('/', '-') + "-" + tag.Replace('/', '_') + ".zip";
            var zipPath = Path.Combine(AppPaths.DownloadDir(), zipName);
            if (await FetchAndInstall(tab, GitHubService.SourceZipUrl(tab.Repo, tag), zipPath, "源码包"))
            {
                EnsureRunner(tab);
                FinishUpdate(tab, "源码包");
                ReportAfterUpdate(tab, cur, release);
                return true;
            }
            Logger.Warn($"{tab.Name} 源码包没下成，回退 Release 附件");
        }

        // v1.33.9：先在过滤命中的包里挑，并且明确拒绝「只有 AMD / Linux 包」的版本 ——
        // 老代码在这个分支上会 ?? 回退到任意 zip，等于把 linux / amd 包覆盖进 Windows 安装目录。
        // 同一个 tag 里 FULL 与 UPDATE 并存时：已装过就取 UPDATE（17 MB，只覆盖改动文件，
        // 不碰 bin\dlss / fsr / D3D12），没装过才取 FULL。
        var asset = PickAsset(tab, release, out int pickHits, out string pickWhy);
        if (asset != null) Logger.Info(tab.Name + " 取包：" + asset.Name + "（" + pickWhy + "）");
        else Logger.Info(tab.Name + " 取包：" + pickWhy);
        if (asset == null && tab.AssetFilter != null)
        {
            _updateText = LeiMeng.Core.I18n.F("{0} 只有 AMD / Linux 包 · 不覆盖当前 Windows 安装", (release.Tag));
            _download.Text = "重试下载";
            _progress = -1;
            _download.SyncWidth();
            LayoutContent();
            Invalidate();
            Logger.Warn(tab.Name + "：" + release.Tag + " 没有 Windows 包，已拒绝自动覆盖");
            return false;
        }
        asset ??= release.Assets.FirstOrDefault(a =>
            a.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) ||
            a.Name.EndsWith(".7z", StringComparison.OrdinalIgnoreCase)) ?? release.Assets.FirstOrDefault(a =>
            a.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase));
        if (asset == null)
        {
            _updateText = LeiMeng.Core.I18n.F("{0} 没有可下载附件 · 手动下载后放进安装目录", (release.Tag));
            _download.Text = "重试下载";
            _progress = -1;
            _download.SyncWidth();
            LayoutContent();
            Invalidate();
            Logger.Warn(tab.Name + LeiMeng.Core.I18n.T(" 没有可下载附件"));
            return false;
        }

        // v1.34.7：安装目录只读时改下到 %TEMP%，否则玩家只会看到「下载失败」
        var dest = Path.Combine(AppPaths.DownloadDir(), asset.Name);
        if (await FetchAndInstall(tab, asset.Url, dest, "Release 附件", asset.ApiUrl))
        {
            EnsureRunner(tab);
            FinishUpdate(tab, "Release 附件");
            ReportAfterUpdate(tab, cur, release);
            return true;
        }

        _updateText = "下载失败 · 手动下载后放进安装目录";
        _download.Text = "重试下载";
        _progress = -1;
        _download.SyncWidth();
        LayoutContent();
        Invalidate();
        Logger.Warn(tab.Name + LeiMeng.Core.I18n.T(" 下载失败"));
        return false;
    }

    /// <summary>v1.33.2：手动点「检查更新」= 只比对版本、回答需不需要更新，绝不自动下载安装；真要换版本走「立即更新」。</summary>
    private async Task AfterManualCheck(TabDef tab, ReleaseInfo? info)
    {
        if (info == null) return;
        var exe = tab.LocalExe?.Invoke() ?? "";
        bool installed = !string.IsNullOrWhiteSpace(exe) && File.Exists(exe);

        if (!installed)
        {
            var target = tab.InstallDir?.Invoke() ?? "（未配置安装目录）";
            var ans = MessageBoxOwned(
                LeiMeng.Core.I18n.F("本机没有检测到 {0}（找的是 {1}）。\\n\\n直接下载最新版 {2} 并解压安装到\\n{3}\\n吗？", (tab.Name), (exe), (info.Tag), (target)),
                tab.Name + " · 本机未安装", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (ans == DialogResult.Yes) await InstallAsync(tab, info, "未安装");
            return;
        }

        var cur = VerText(tab);
        // v1.33.2：larp 版本锁定时不能说「不用动」—— 上游确实有更新的版本没装，只是这里故意锁着
        if (string.Equals(tab.Name, "larp", StringComparison.OrdinalIgnoreCase) && Host.Config.LarpLock && GitHubService.CompareVersions(info.Tag, cur) > 0)
        {
            _updateText = LeiMeng.Core.I18n.F("未更新 · 最新版本 {0}（锁定在 {1}）", (TagText(info)), (cur));
            Invalidate();
            Host.SetStatus(tab.Name + " · " + _updateText);
            MessageBoxOwned(
                LeiMeng.Core.I18n.F("当前版本：{0}\n最新版本：{1}\n\n需要更新：是 · 有新版本没装。\n\nlarp 被锁定在当前版本：\n上游会强制关 TAA，画面出马赛克。\n真要升级请点右上「立即更新」，\n会先摆两版说明再二次确认。", (cur), (TagText(info))),
                tab.Name + " · " + I18n.T("检查更新"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (_state == Upd.Newer)
        {
            _updateText = I18n.T("发现新版本") + " " + info.Tag + I18n.T(" · 点「立即更新」才会下载");
            Invalidate();
            Host.SetStatus(tab.Name + " · " + _updateText);
            MessageBoxOwned(
                LeiMeng.Core.I18n.F("当前版本：{0}\n最新版本：{1}\n\n需要更新：是。\n\n检查更新只做版本比对，不会自动下载安装 —— 要换版本请点右上「立即更新」，那里会先给你看两版的说明再确认。", (cur), (info.Tag)),
                tab.Name + " · " + I18n.T("检查更新"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        // 已是最新 / larp 被锁定 / 上游只有非 Windows 包 —— 结论一样：不用动
        _updateText = I18n.T("已是最新") + " (" + info.Tag + ")";
        Invalidate();
        Host.SetStatus(tab.Name + " · " + _updateText);
        MessageBoxOwned(
            LeiMeng.Core.I18n.F("当前版本：{0}\n最新版本：{1}\n\n需要更新：否 · 不用动。", (cur), (info.Tag)),
            tab.Name + " · " + I18n.T("检查更新"), MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    /// <summary>v1.33.2：动手前先把「当前版说明 vs 新版本说明」摆出来，确认了才装（原来这步挂在「检查更新」上）。</summary>
    private async Task<bool> ConfirmDiffAsync(TabDef tab, ReleaseInfo info, string cur)
    {
        _updateText = LeiMeng.Core.I18n.F("读取 {0} 的更新说明…", (cur));
        Invalidate();
        string curBody = "";
        var (list, _) = await GitHubService.GetReleasesAsync(tab.Repo, 40);
        var hit = list.FirstOrDefault(r => string.Equals(r.Tag, cur, StringComparison.OrdinalIgnoreCase));
        if (hit != null) curBody = MdText.Render(hit);
        var dir = tab.InstallDir?.Invoke() ?? "";
        using var dlg = new UpdateDiffDialog(tab.Name, cur, curBody, info,
            LeiMeng.Core.I18n.F("确认后先把 {0} 的版本文件与设置备份到 layer-backup\\{1}\\，再下载 {2} 覆盖到 {3}。右边写的已知问题请自己判断能不能接受。", (cur), (tab.Name), (info.Tag), (dir)));
        if (dlg.ShowDialog(this) != DialogResult.OK)
        {
            _updateText = LeiMeng.Core.I18n.F("已跳过 {0} · 保持 {1}", (info.Tag), (cur));
            Host.SetStatus(LeiMeng.Core.I18n.F("{0} 保持 {1}", (tab.Name), (cur)));
            Invalidate();
            return false;
        }
        return true;
    }

    /// <summary>v1.30.0：更新结束后的报告弹窗（优化 / 修复 / 可能的 BUG + 完整说明 + 本机备份位置）。</summary>
    private void ReportAfterUpdate(TabDef tab, string fromTag, ReleaseInfo rel)
    {
        var text = MdText.Report(tab.Name, fromTag, rel);
        if (!string.IsNullOrWhiteSpace(_lastBackup))
            text += "\n" + LeiMeng.Core.I18n.T("【本机备份】") + _lastBackup + "\n" + LeiMeng.Core.I18n.T("想回去就点「版本还原」，选这一份。");
        try
        {
            using var dlg = new TextDialog(LeiMeng.Core.I18n.F("{0} 更新完成", (tab.Name)),
                LeiMeng.Core.I18n.T("优化内容 / 解决的问题 / 可能出现的 BUG（取自上游发布说明）"), text);
            dlg.ShowDialog(this);
        }
        catch (Exception ex)
        {
            Logger.Warn(LeiMeng.Core.I18n.T("更新报告弹窗失败：") + ex.Message);
            MessageBoxOwned(text, tab.Name + LeiMeng.Core.I18n.T(" 更新完成"));
        }
    }

    /// <summary>v1.30.0：「历史版本」—— 列出上游全部版本，挑一版装回来（装之前照样先备份）。</summary>
    private async void ShowHistory()
    {
        var tab = Current;
        if (tab == null) return;
        if (string.IsNullOrWhiteSpace(tab.Repo))
        {
            MessageBoxOwned(LeiMeng.Core.I18n.T("这一层没有独立发布源，装不了历史版本。"), tab.Name + LeiMeng.Core.I18n.T(" · 历史版本"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        _updateText = "读取历史版本列表…";
        Invalidate();
        var (list, err) = await GitHubService.GetReleasesAsync(tab.Repo, 50);
        if (list.Count == 0)
        {
            _updateText = "取不到历史版本：" + Short(err);
            Invalidate();
            MessageBoxOwned(LeiMeng.Core.I18n.T("取不到历史版本：\n") + err, tab.Name + LeiMeng.Core.I18n.T(" · 历史版本"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        var cur = VerText(tab);
        _updateText = I18n.T("历史版本") + " " + list.Count + I18n.T(" 条 · 当前 ") + cur;
        Invalidate();

        var items = list.Select(r => (
            head: r.Tag + (string.Equals(r.Tag, cur, StringComparison.OrdinalIgnoreCase) ? "   （当前装的）" : "")
                  + (string.IsNullOrWhiteSpace(r.Title) ? "" : "   " + r.Title),
            sub: (r.PublishedAt?.ToLocalTime().ToString("yyyy-MM-dd HH:mm") ?? "未标注时间")
                 + LeiMeng.Core.I18n.F(" · 附件 {0} 个", r.Assets.Count) + (r.Body.Length > 0 ? " · " + FirstLine(r.Body) : ""),
            key: r.Tag)).ToList();

        using var dlg = new PickDialog(tab.Name + " · 历史版本",
            "挑一版装回来（下载安装前会先把现在这份备份到 layer-backup\\" + tab.Name + "\\）", items, "备份并安装这一版");
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        var pick = list.FirstOrDefault(r => string.Equals(r.Tag, dlg.SelectedKey, StringComparison.OrdinalIgnoreCase));
        if (pick == null) return;
        if (string.Equals(pick.Tag, cur, StringComparison.OrdinalIgnoreCase))
        {
            MessageBoxOwned(LeiMeng.Core.I18n.F("现在装的就是 {0}，不用重装。", (cur)), tab.Name + LeiMeng.Core.I18n.T(" · 历史版本"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        await InstallAsync(tab, pick, cur);
    }

    private static string FirstLine(string body)
    {
        foreach (var l in MdText.Lines(body, 40))
            if (l.Length > 6) return l.Length > 54 ? l.Substring(0, 54) + "…" : l;
        return "";
    }

    /// <summary>v1.30.0：「版本还原」—— 从本机 layer-backup 里挑一份，把版本文件与设置还原回去。</summary>
    private void ShowRestore()
    {
        var tab = Current;
        if (tab == null) return;
        var snaps = LayerBackup.List(tab.Name);
        if (snaps.Count == 0)
        {
            MessageBoxOwned(LeiMeng.Core.I18n.F("layer-backup\\\\{0}\\\\ 下还没有备份。\\n\\n每次「立即更新」/「历史版本」安装前都会自动备份一份，装过一次就会有。", (tab.Name)),
                LeiMeng.Core.I18n.F("{0} · 版本还原", (tab.Name)), MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var items = snaps.Select(s => (
            head: s.man.Tag + "   ·   " + s.man.Time,
            sub: s.man.Note + " · " + GitHubService.HumanSize(s.man.Bytes) + " · " + s.dir,
            key: s.dir)).ToList();
        using var dlg = new PickDialog(tab.Name + " · 版本还原",
            "选一份备份还原：先把你现在的同名文件另存成 *.before-restore-时间戳，再覆盖回去", items, "还原这一份", true);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        if (MessageBoxOwned(LeiMeng.Core.I18n.T("用这份备份覆盖现在的版本文件与设置？\n\n设置文件也会一起还原（options.ini / settings.ini 等）。"),
                tab.Name + " · 版本还原", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        var (ok, msg) = LayerBackup.Restore(dlg.SelectedKey);
        MessageBoxOwned(msg, tab.Name + LeiMeng.Core.I18n.T(" · 版本还原"), MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Error);
        if (!ok) return;
        // 还原后组件记录里那条「更新到 X」已经不对了，删掉让它重新读文件里的真实版本
        ComponentVersions.Remove(tab.Name);
        tab.Version = "";
        _state = Upd.Unknown;
        _updateText = "已还原备份 · 点「检查更新」重新核对版本";
        SyncDownloadButton();
        Invalidate();
    }

    /// <summary>v1.33.2：「还原上个版本」—— 从 layer-backup 里取最近一份与当前版本不同的快照，一键退回。</summary>
    private void RestorePrev()
    {
        var tab = Current;
        if (tab == null) return;
        var snaps = LayerBackup.List(tab.Name);
        if (snaps.Count == 0)
        {
            MessageBoxOwned(LeiMeng.Core.I18n.T("还没有备份。\n\n更新过一次、或在「立即更新」里备份成功\n后继续，才会留下快照。\n现在装的就是最原始的版本，没东西可退。"),
                LeiMeng.Core.I18n.F("{0} · 还原上个版本", (tab.Name)), MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var cur = VerText(tab);
        int idx = snaps.FindIndex(s => !string.Equals(s.man.Tag, cur, StringComparison.OrdinalIgnoreCase));
        if (idx < 0)
        {
            MessageBoxOwned(LeiMeng.Core.I18n.F("备份里只有 {0} 这一版（就是现在装的），\n没有更早的版本可退。\n\n想换上游别的版本，用「历史版本」。", (cur)),
                LeiMeng.Core.I18n.F("{0} · 还原上个版本", (tab.Name)), MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        var prev = snaps[idx];
        var pick = MessageBoxOwned(
            LeiMeng.Core.I18n.F("把 {0} 还原到上一个版本 {1}\n（{2} 的备份）？\n\n「是」立刻还原；「否」打开备份列表自己挑；\n「取消」什么都不做。\n现在这一份的文件会先另存成 *.before-restore-时间戳。", (tab.Name), (prev.man.Tag), (prev.man.Time)),
            LeiMeng.Core.I18n.F("{0} · 还原上个版本", (tab.Name)), MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        if (pick == DialogResult.No) { ShowRestore(); return; }
        if (pick != DialogResult.Yes) return;
        var (ok, msg) = LayerBackup.Restore(prev.dir);
        MessageBoxOwned(msg, LeiMeng.Core.I18n.F("{0} · 还原上个版本", (tab.Name)), MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Error);
        if (!ok) return;
        ComponentVersions.Remove(tab.Name);
        tab.Version = "";
        _state = Upd.Unknown;
        _updateText = LeiMeng.Core.I18n.T("已还原到上一个版本 · 点「检查更新」重新核对版本");
        SyncDownloadButton();
        Invalidate();
    }

    /// <summary>下载一个包（带百分比），下完解压覆盖到安装目录（带 N/M 进度）。成功返回 true。</summary>
    /// <summary>v1.33.8：把内嵌的 vodka 官方包装进这一层的安装目录（data\\ / cache\\ / bindings.ini 不动）。</summary>
    private bool TryInstallOffline(TabDef tab)
    {
        var src = OfflinePack.VodkaDir();
        if (src.Length == 0) return false;
        var dst = tab.InstallDir?.Invoke() ?? "";
        if (dst.Length == 0) return false;
        try
        {
            ToolBase.CopyDir(src, dst);
            Logger.Ok("[vodka] " + LeiMeng.Core.I18n.T("用内置离线包安装到 ") + dst);
            return true;
        }
        catch (Exception ex)
        {
            Logger.Warn("[vodka] " + LeiMeng.Core.I18n.T("内置离线包安装失败：") + ex.Message);
            return false;
        }
    }

    private async Task<bool> FetchAndInstall(TabDef tab, string url, string dest, string kind, string altUrl = "")
    {
        var name = Path.GetFileName(dest);
        _progress = 0.02;
        _updateText = LeiMeng.Core.I18n.F("下载{0} 0% · {1}", (kind), (name));
        _download.Text = "下载 0%";
        _download.SyncWidth();
        LayoutContent();
        Invalidate();

        var dl = new Progress<double>(p =>
        {
            _progress = Math.Min(0.7, p * 0.7);
            _updateText = LeiMeng.Core.I18n.F("下载{0} {1:F0}% · {2}", (kind), (p * 100), (name));
            _download.Text = LeiMeng.Core.I18n.F("下载 {0:F0}%", (p * 100));
            Invalidate();
        });
        // v1.34.7（玩家 m38022）：这个包已经在下载目录里了 —— 玩家按提示手动下好放进来，
        // 或者上一次下完没装上。直接拿来装，不再走网络。
        long have = 0;
        try { var fi = new FileInfo(dest); if (fi.Exists) have = fi.Length; } catch { }
        bool ok;
        string error;
        if (have > 256 * 1024)
        {
            ok = true;
            error = "";
            _progress = 0.7;
            _updateText = I18n.F("用已经下载好的{0} · {1}", kind, GitHubService.HumanSize(have));
            _download.Text = "开始安装";
            _download.SyncWidth();
            LayoutContent();
            Invalidate();
            Logger.Ok(I18n.F("{0} 直接用已有的包：{1}（{2}）", tab.Name, dest, GitHubService.HumanSize(have)));
        }
        else
        {
            // v1.33.4-hotfix：传原始链接 + 优先镜像，镜像 / 直连 / 各镜像站由 DownloadAsync 统一排队重试
            var (ok2, err2) = await GitHubService.DownloadAsync(url, dest, dl, preferMirror: Host.Config.Mirror, altUrl: altUrl);
            ok = ok2;
            error = err2;
        }
        if (!ok)
        {
            Logger.Error($"{tab.Name} {kind}下载失败：{error}");
            // v1.34.15（玩家 m39929）：玩家的包常常已经在自己硬盘上（浏览器下好没进启动器）——
            // 失败第一件事是扫本机的 zip / exe，找到就用，比让他再开一次浏览器靠谱
            string? local = null;
            try { local = LocalPackDialog.Ask(this, tab.Name, tab.Repo, name); } catch { }
            if (local != null)
            {
                dest = local;
                ok = true;
                Logger.Ok(I18n.F("{0} 用本机的包：{1}", tab.Name, local));
            }
        }
        if (!ok)
        {
            // v1.33.8：vodka 的官方包已经随 exe 内嵌 —— 停网时直接用内置包，别让玩家卡在「本地构建」
            if (tab.Name.Equals("vodka", StringComparison.OrdinalIgnoreCase) && TryInstallOffline(tab))
            {
                _progress = 1;
                _updateText = LeiMeng.Core.I18n.T("网络不通 · 已用启动器内置的 vodka 包装好");
                _download.Text = "已装好";
                _download.SyncWidth();
                LayoutContent();
                Invalidate();
                return true;
            }
            // v1.34.7：失败不再只留一句文案 —— 直接给出路：打开下载链接 + 打开下载目录，
            // 放进去再点「重试下载」就会走上面那条「用已有的包」分支
            try
            {
                var dlDir = Path.GetDirectoryName(dest) ?? AppPaths.BaseDir;
                var raw = GitHubService.UnwrapMirror(url);
                // v1.34.14（玩家 m39674）：三条出路都给 —— 自己下（我开浏览器 + 目录）、或者干脆把
                // 一个能用的链接贴进来（别的镜像、网盘直链、朋友传的地址都行），不用离开界面
                var ans = MessageBoxOwned(
                    I18n.F("下载{0}失败。\n\n试过的通道：{1}\n\n「是」我打开两样东西：\n· 浏览器里的下载链接\n· 下载目录 {2}\n包放进去、文件名保持 {3}，再点「重试下载」就直接装，不再走网络。\n\n「取消」= 我给你一个输入框，把手上的任意下载链接贴进来，我直接用它下。",
                        kind, error, dlDir, name),
                    tab.Name + I18n.T(" · 下载失败"), MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning);
                if (ans == DialogResult.Yes)
                {
                    try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(raw) { UseShellExecute = true }); } catch { }
                    try { Directory.CreateDirectory(dlDir); System.Diagnostics.Process.Start("explorer.exe", "\"" + dlDir + "\""); } catch { }
                }
                else if (ans == DialogResult.Cancel)
                {
                    using var linkDlg = new LinkDialog(name);
                    if (linkDlg.ShowDialog(this) == DialogResult.OK && linkDlg.Url.Length > 0)
                    {
                        Logger.Info(tab.Name + I18n.T(" 换用你给的链接：") + linkDlg.Url);
                        _updateText = I18n.T("用你给的链接下载…");
                        Invalidate();
                        var (ok3, err3) = await GitHubService.DownloadAsync(linkDlg.Url, dest, dl, preferMirror: Host.Config.Mirror);
                        if (ok3) { ok = true; Logger.Ok(tab.Name + I18n.T(" 用你给的链接下好了：") + dest); }
                        else
                        {
                            Logger.Error(tab.Name + I18n.T(" 你给的链接也没下成：") + err3);
                            MessageBoxOwned(I18n.F("这个链接也没下成：{0}\n\n换一个地址再试，或者先把包下到 {1} 再点「重试下载」。", err3, dlDir),
                                tab.Name + I18n.T(" · 下载失败"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        }
                    }
                }
            }
            catch { }

            if (!ok)
            {
                _progress = -1;
                Invalidate();
                return false;
            }
        }

        long size = 0;
        try { size = new FileInfo(dest).Length; } catch { }
        Logger.Ok($"{tab.Name} {kind}已下载：{dest}（{GitHubService.HumanSize(size)}）");

        if (tab.InstallDir == null)
        {
            _progress = 1;
            _updateText = LeiMeng.Core.I18n.F("{0}已下载 → {1}", (kind), (dest));
            _download.Text = "已下载";
            Invalidate();
            return true;
        }

        var dir = tab.InstallDir();
        _updateText = LeiMeng.Core.I18n.F("解压{0}并覆盖到 {1}…", (kind), (dir));
        _download.Text = "解压中…";
        Invalidate();

        var iv = new Progress<(int done, int total)>(p =>
        {
            var frac = p.total <= 0 ? 0 : (double)p.done / p.total;
            _progress = 0.7 + frac * 0.3;
            _updateText = LeiMeng.Core.I18n.F("覆盖安装 {0}/{1} 个文件 → {2}", (p.done), (p.total), (dir));
            _download.Text = LeiMeng.Core.I18n.F("安装 {0:F0}%", (frac * 100));
            Invalidate();
        });
        var destRel = tab.AssetDest?.Invoke(Path.GetFileName(dest)) ?? "";
        // v1.34.16：在线更新同样先预检 —— 下载成功却装不上，九成是目录写不进去、盘满了、或者游戏还开着
        if (dir.Length > 0)
        {
            var chk = InstallGuard.Preflight(dest, dir, destRel);
            if (!chk.Ok)
            {
                Logger.Warn(I18n.F("[{0}] 预检没过（{1}）：{2}", tab.Name, chk.Code, chk.Reason));
                _progress = -1;
                _download.Text = "装不上";
                _download.SyncWidth();
                _updateText = chk.Reason;
                Invalidate();
                MessageBoxOwned(chk.Text(), tab.Name + I18n.T(" · 安装失败"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
        }
        var (installed, note) = await Task.Run(() => InstallArchive(dest, dir, iv, destRel));
        if (installed <= 0)
        {
            Logger.Error($"{tab.Name} {kind}覆盖失败：{note}");
            _updateText = LeiMeng.Core.I18n.F("{0}已下载，覆盖失败：{1}", (kind), (note));
            _download.Text = "覆盖失败";
            _progress = -1;
            Invalidate();
            return false;
        }

        _installed = installed;
        _progress = 1;
        _updateText = LeiMeng.Core.I18n.F("已用{0}覆盖 {1} 个文件 · {2}", (kind), (installed), (note));
        Invalidate();
        return true;
    }

    /// <summary>v1.34.15：手动点「用本地包」—— 扫本机、选一个、直接覆盖安装（不走网络）。</summary>
    private void PickLocalPack()
    {
        var tab = Current;
        if (tab == null) return;
        string? picked;
        try { picked = LocalPackDialog.Ask(this, tab.Name, tab.Repo, ""); }
        catch (Exception ex) { Logger.Warn(I18n.T("找本机的包失败：") + ex.Message); return; }
        if (picked == null) return;
        _ = InstallFromLocalAsync(tab, picked);
    }

    /// <summary>v1.34.15：用玩家自己硬盘上的包覆盖安装（先备份当前版本，流程跟在线更新一致）。</summary>
    private async Task InstallFromLocalAsync(TabDef tab, string file)
    {
        var dirPath = tab.InstallDir?.Invoke() ?? "";
        if (dirPath.Length == 0)
        {
            MessageBoxOwned(I18n.F("这一层没有安装目录，没法覆盖安装：\n{0}", file), tab.Name,
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        long size = 0;
        try { size = new FileInfo(file).Length; } catch { }
        Logger.Info(I18n.F("[{0}] 用本机的包安装：{1}（{2}）", tab.Name, file, GitHubService.HumanSize(size)));

        // v1.34.16（玩家 m40105）：先查一遍能不能装 —— 包坏没坏、盘够不够、目录写不写得进、exe 还在不在跑。
        // 写不进去时直接提议改装到启动器目录下的 layers，别让玩家卡在「安装失败」四个字上。
        var destRel = tab.AssetDest?.Invoke(Path.GetFileName(file)) ?? "";
        var chk = InstallGuard.Preflight(file, dirPath, destRel);
        if (!chk.Ok)
        {
            Logger.Warn(I18n.F("[{0}] 本地包预检没过（{1}）：{2}", tab.Name, chk.Code, chk.Reason));
            if (chk.Code == "perm" && chk.FixDir.Length > 0 && tab.SetDir != null)
            {
                var ans = MessageBoxOwned(chk.Text() + "\n\n" + I18n.F("要改装到 {0} 吗？这一层会记住新位置。", chk.FixDir),
                    tab.Name + I18n.T(" · 没有写权限"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (ans != DialogResult.Yes) return;
                tab.SetDir(chk.FixDir);
                dirPath = chk.FixDir;
                Logger.Info(I18n.F("[{0}] 安装目录改到 {1}", tab.Name, dirPath));
            }
            else
            {
                MessageBoxOwned(I18n.F("这个文件装不上：{0}\n\n{1}", Path.GetFileName(file), chk.Text()),
                    tab.Name + I18n.T(" · 安装失败"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
        }

        if (Directory.Exists(dirPath))
        {
            Host.SetStatus(I18n.F("{0} 更新前备份当前版本…", tab.Name));
            var (bok, bdir, bmsg) = LayerBackup.Create(tab.Name, dirPath, VerText(tab),
                tab.SettingsFiles?.Invoke() ?? Array.Empty<string>());
            if (bok) { _lastBackup = bdir; Logger.Info($"[{tab.Name}] 更新前已备份：{bdir}（{bmsg}）"); }
            else Logger.Warn("[{0}] ".Replace("{0}", tab.Name) + I18n.T("备份失败（照样装）:") + bmsg);
        }

        _progress = 0.05;
        _updateText = I18n.F("用本机的包覆盖到 {0}…", dirPath);
        _download.Text = I18n.T("安装中…");
        _download.SyncWidth();
        LayoutContent();
        Invalidate();

        var iv = new Progress<(int done, int total)>(p =>
        {
            var frac = p.total <= 0 ? 0 : (double)p.done / p.total;
            _progress = 0.05 + frac * 0.95;
            _updateText = I18n.F("覆盖安装 {0}/{1} 个文件 → {2}", p.done, p.total, dirPath);
            Invalidate();
        });
        var (installed, note) = await Task.Run(() => InstallArchive(file, dirPath, iv, destRel));
        if (installed <= 0)
        {
            _progress = -1;
            _download.Text = "覆盖失败";
            _download.SyncWidth();
            Invalidate();
            Logger.Error($"{tab.Name} 本机的包覆盖失败：{note}");
            MessageBoxOwned(I18n.F("这个文件装不上：{0}\n\n{1}", Path.GetFileName(file), note),
                tab.Name + I18n.T(" · 安装失败"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _installed = installed;
        _progress = 1;
        _updateText = I18n.F("已用本机的包覆盖 {0} 个文件 · {1}", installed, note);
        _download.Text = "已安装";
        _download.SyncWidth();
        LayoutContent();
        Invalidate();
        Logger.Ok(_updateText);
        Host.SetStatus(_updateText);
    }

    /// <summary>
    /// v1.33.5：ReVIctory / Foxhound 的 Release 里没有 runner（victory.exe）——
    /// 上游要么让你 cargo build，要么单独下 117 MB 的附件，玩家装完就是「缺文件用不了」。
    /// 这里用手边的 victory.exe（VIctory 层目录，其次是随 exe 分发的离线包）补上。
    /// </summary>
    private void EnsureRunner(TabDef tab)
    {
        try
        {
            var cfg = Host.Config;
            string dst;
            if (tab.Name == "ReVIctory") dst = LauncherActions.RevictoryExe(cfg);
            else if (tab.Name == "Foxhound") dst = Path.Combine(cfg.FoxhoundDir, "victory.exe");
            else return;
            if (File.Exists(dst)) return;

            var src = OfflinePack.VictoryExe;
            if (src.Length == 0)
            {
                var alt = Path.Combine(cfg.VictoryDir, "target", "release", "victory.exe");
                if (File.Exists(alt)) src = alt;
            }
            if (src.Length == 0) return;

            var dir = Path.GetDirectoryName(dst);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.Copy(src, dst, true);
            Logger.Ok(tab.Name + LeiMeng.Core.I18n.T(" 补上 runner：") + dst);
        }
        catch (Exception ex) { Logger.Warn(tab.Name + LeiMeng.Core.I18n.T(" 补 runner 失败：") + ex.Message); }
    }

    private void FinishUpdate(TabDef tab, string kind)
    {
        tab.Version = _release?.Tag ?? tab.Version;
        if (!string.IsNullOrWhiteSpace(tab.Version)) ComponentVersions.Set(tab.Name, tab.Version);
        _state = Upd.Latest;
        _progress = -1;
        _updateText = LeiMeng.Core.I18n.F("已更新到 {0} · {1} · 覆盖 {2} 个文件", (tab.Version), (kind), (_installed));
        _download.Text = "已更新";
        Logger.Ok(_updateText);
        _download.SyncWidth();
        LayoutContent();
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        Theme.Quality(g);
        var tab = Current;
        if (tab == null) return;

        var bar = new RectangleF(Pad, _barTop, Width - Pad * 2, BarH);
        Theme.FillRound(g, bar, 14, Theme.Panel);
        Theme.StrokeRound(g, bar, 14, Theme.LineSoft);

        var iconRect = new RectangleF(bar.X + 16, bar.Y + 30, 34, 34);
        Theme.FillRound(g, iconRect, 10, Color.FromArgb(70, Theme.Accent));
        Theme.Glyph(g, iconRect, tab.Icon, Theme.Accent);

        Theme.DrawText(g, tab.Name, Theme.Font(10.5f, true), Theme.Text, new RectangleF(bar.X + 62, bar.Y + 12, 260, 22));
        Theme.DrawText(g, I18n.T("当前") + " " + VerText(tab), Theme.Font(9f, true), Theme.Accent3,
            new RectangleF(bar.X + 62, bar.Y + 35, 240, 20));
        Theme.DrawText(g, string.IsNullOrWhiteSpace(tab.Repo) ? "无独立发布源" : tab.Repo, Theme.Font(7.6f), Theme.Mute,
            new RectangleF(bar.X + 62, bar.Y + 58, 300, 18));

        var color = _state == Upd.Failed ? Theme.Err : _state == Upd.Newer ? Theme.Ok : Theme.Dim;
        Theme.DrawText(g, _updateText, Theme.Font(8.6f), color,
            new RectangleF(bar.X + 62, bar.Y + 80, Math.Max(180, bar.Width - 62 - 8), 18));

        // 下载 / 安装进度条
        if (_progress >= 0)
        {
            var track = new RectangleF(bar.X + 62, bar.Y + 100, Math.Max(60, bar.Width - 78), 4);
            Theme.FillRound(g, track, 2f, Color.FromArgb(45, Theme.Accent));
            var w = Math.Max(3f, track.Width * (float)Math.Min(1, _progress));
            Theme.FillRound(g, new RectangleF(track.X, track.Y, w, track.Height), 2f, Theme.Accent);
        }
    }
}
