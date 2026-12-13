using System.IO.Compression;
using LeiMeng.Controls;
using LeiMeng.Core;

namespace LeiMeng.Pages;

/// <summary>
/// v1.31.0：添加层 —— 粘贴 GitHub 链接，直接读最新 Release 下载解压，探出 exe 与配置文件后生成设置页。
/// 用户需求原文：「添加层弹窗粘贴 GitHub 链接直接下载安装；根据层的原生界面生成与其他层一样的设置界面」。
/// </summary>
public sealed class AddLayerDialog : Form
{
    private readonly UiTextBox _url, _dir;
    private readonly UiButton _ok, _cancel, _browse, _local;
    private readonly Label _status;
    private readonly AppConfig _cfg;

    /// <summary>安装成功后的层定义（取消/失败时为 null）。</summary>
    public CustomLayer? Result { get; private set; }

    public AddLayerDialog(MainForm host)
    {
        _cfg = host.Config;
        Text = "添加兼容层";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = Theme.Bg;
        ForeColor = Theme.Text;
        ClientSize = new Size(660, 300);

        var l1 = new Label { Text = "GitHub 链接（owner/repo 或 https://github.com/owner/repo）", ForeColor = Theme.Dim, Font = Theme.Font(8.8f), AutoSize = true, Location = new Point(24, 18) };
        _url = new UiTextBox { Placeholder = "https://github.com/owner/repo" };
        _url.SetBounds(24, 42, 612, 40);

        var l2 = new Label { Text = "安装目录（点输入框或「选目录…」选本机目录；留空 = 启动器目录\\layers\\<仓库名>）", ForeColor = Theme.Dim, Font = Theme.Font(8.8f), AutoSize = true, Location = new Point(24, 94) };
        _dir = new UiTextBox { Placeholder = @"<启动器目录>\layers\<仓库名>" };
        _dir.SetBounds(24, 118, 494, 40);
        _dir.Inner.ReadOnly = true;
        _dir.Inner.Cursor = Cursors.Hand;
        _dir.Cursor = Cursors.Hand;
        _dir.MouseDown += (_, _) => PickDir();
        _dir.Inner.MouseDown += (_, _) => PickDir();
        _browse = new UiButton { Text = "选目录…", Style = UiButton.Kind.Ghost, IconKind = "folder", Height = 40, MinWidth = 104 };
        _browse.SyncWidth();
        _browse.SetBounds(528, 118, _browse.Width, 40);
        _browse.Click += (_, _) => PickDir();
        // v1.31.2：本地添加 —— 已经装好的层直接登记，不下载
        _local = new UiButton { Text = "本地添加", Style = UiButton.Kind.Ghost, IconKind = "folder", Height = 44, MinWidth = 116 };
        _local.Click += (_, _) => AddLocal();

        _status = new Label
        {
            Text = "会读这一层的最新 Release，优先下 Windows 的 zip 附件；没附件时退回源码包。",
            ForeColor = Theme.Mute,
            Font = Theme.Font(8.4f),
            AutoSize = false,
            Location = new Point(24, 168),
            Size = new Size(612, 56)
        };

        _ok = new UiButton { Text = "下载并添加", Style = UiButton.Kind.Primary, IconKind = "download", Height = 44, MinWidth = 140 };
        _ok.Click += (_, _) => Install();
        _cancel = new UiButton { Text = "取消", Style = UiButton.Kind.Ghost, Height = 44, MinWidth = 96 };
        _cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        // v1.31.1：先 SyncWidth 再从右往左排，否则按钮自带宽度会把两个按钮叠在一起
        // v1.31.1：先 SyncWidth 再从右往左排，否则按钮自带宽度会把两个按钮叠在一起
        // v1.31.2：「本地添加」排在「下载并添加」右边（用户要求），三颗一起从右往左排
        _ok.SyncWidth();
        _local.SyncWidth();
        _cancel.SyncWidth();
        _cancel.SetBounds(ClientSize.Width - 24 - _cancel.Width, 236, _cancel.Width, 44);
        _local.SetBounds(_cancel.Left - 10 - _local.Width, 236, _local.Width, 44);
        _ok.SetBounds(_local.Left - 10 - _ok.Width, 236, _ok.Width, 44);

        Controls.AddRange(new Control[] { l1, _url, l2, _dir, _browse, _status, _ok, _local, _cancel });
        AcceptButton = null;
    }

    /// <summary>v1.31.1：点目录框弹本机目录选择（只能选已存在的目录，不能手打了）。</summary>
    private void PickDir()
    {
        using var dlg = new FolderBrowserDialog
        {
            Description = "选这一层的安装目录（已有目录会直接装进去）",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = true
        };
        var cur = _dir.Text.Trim();
        if (cur.Length > 0 && Directory.Exists(cur)) dlg.SelectedPath = cur;
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        _dir.Text = dlg.SelectedPath;
        Identify();
    }

    /// <summary>v1.31.2：选完目录就地识别（exe / 仓库 / 版本 / 设置项），贴在提示行上。</summary>
    private void Identify()
    {
        var dir = _dir.Text.Trim();
        if (dir.Length == 0 || !Directory.Exists(dir)) { Say("这个目录不存在", true); return; }
        var p = LayerStore.Probe(dir);
        var tail = (p.FieldCount > 0 ? " · " + p.FieldCount + " 个设置项" : " · 没扫到设置项")
                   + (p.Repo.Length > 0 ? " · 仓库 " + p.Repo : " · 没读到仓库地址");
        Say(p.Message + tail);
    }

    /// <summary>
    /// v1.31.2：本地添加 —— 不下载，把已经装好的这一层直接登记进来：
    /// 认 exe、认仓库、读配置生成设置页。用户需求原文：「安装目录除了保存下载链接增加识别本地兼容层功能」。
    /// </summary>
    private void AddLocal()
    {
        var dir = _dir.Text.Trim();
        if (dir.Length == 0 || !Directory.Exists(dir)) { Say("先点目录框选一个已装好的层目录，再点「本地添加」", true); return; }
        var p = LayerStore.Probe(dir);
        if (p.NameTaken) { Say("「" + p.Name + "」是内置层名 —— 换个目录名，或先删掉同名层再试", true); return; }
        if (LayerStore.Exists(p.Name)) { Say("已经登记过同名层「" + p.Name + "」—— 先在开源兼容层里删掉它，或把目录改个名", true); return; }
        var layer = LayerStore.ToLayer(p);
        var (ok, msg) = LayerStore.Add(layer);
        if (!ok) { Say("登记失败：" + msg, true); return; }
        Logger.Ok("[" + p.Name + LeiMeng.Core.I18n.T("] 本地添加：") + p.Message + " · " + p.FieldCount + LeiMeng.Core.I18n.T(" 个设置项 → ") + dir);
        Result = layer;
        DialogResult = DialogResult.OK;
        Close();
    }

    private void Say(string text, bool err = false)
    {
        _status.Text = text;
        _status.ForeColor = err ? Theme.Warn : Theme.Dim;
        _status.Refresh();
        Application.DoEvents();
    }

    private async void Install()
    {
        var repo = LayerStore.ParseRepo(_url.Text);
        if (repo.Length == 0)
        {
            Say("链接里没解析出 owner/repo，例如 https://github.com/owner/repo", true);
            return;
        }
        var name = repo.Split('/').Last();
        var dir = _dir.Text.Trim();
        if (dir.Length == 0) dir = AppPaths.LayerDir(name);

        _ok.Enabled = false;
        _cancel.Enabled = false;
        try
        {
            Say(LeiMeng.Core.I18n.F("读取 {0} 的发布信息…", (repo)));
            var (info, err) = await GitHubService.GetLatestAsync(repo);
            if (info == null)
            {
                Say("读不到发布信息：" + err, true);
                return;
            }

            var asset = info.Assets.FirstOrDefault(a => a.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) &&
                                                        a.Name.Contains("windows", StringComparison.OrdinalIgnoreCase))
                        ?? info.Assets.FirstOrDefault(a => a.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase));
            var url = asset?.Url ?? GitHubService.SourceZipUrl(repo, info.Tag);
            var cache = Path.Combine(AppPaths.BaseDir, "updates", name + "-" + info.Tag + ".zip");
            Directory.CreateDirectory(Path.GetDirectoryName(cache)!);

            Say(LeiMeng.Core.I18n.F("{0} · 下载 {1}（{2}）…", (info.Tag), ((asset != null ? asset.Name : "源码包")), (GitHubService.HumanSize(asset?.Size ?? 0))));
            // v1.33.4-hotfix：镜像 / 断点续传 / 45 秒时间片统一由 DownloadAsync 处理
            var (dok, derr) = await GitHubService.DownloadAsync(url, cache, null, _cfg.Mirror);
            if (!dok)
            {
                Say("下载失败：" + derr, true);
                return;
            }

            Say("解压到 " + dir + " …");
            var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            var work = Path.Combine(AppPaths.BaseDir, "updates", "add-" + stamp);
            Directory.CreateDirectory(work);
            ZipFile.ExtractToDirectory(cache, work, true);
            var root = work;
            var subs = Directory.GetDirectories(work);
            if (subs.Length == 1 && Directory.GetFiles(work).Length == 0) root = subs[0];

            Directory.CreateDirectory(dir);
            int copied = 0;
            foreach (var src in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
            {
                var dst = Path.Combine(dir, Path.GetRelativePath(root, src));
                Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
                File.Copy(src, dst, true);
                copied++;
            }
            try { Directory.Delete(work, true); } catch { }

            var exe = LayerStore.DetectExe(dir, name);
            var fields = LayerStore.ReadFields(dir);
            var layer = new CustomLayer
            {
                Name = name,
                Repo = repo,
                InstallDir = dir,
                ExeName = exe,
                AddedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                Fields = fields
            };
            var (aok, amsg) = LayerStore.Add(layer);
            if (!aok)
            {
                Say("登记失败：" + amsg, true);
                return;
            }

            Logger.Ok($"[{name}] 已添加自定义层：{repo} {info.Tag} → {dir}（{copied} 个文件，发现 {fields.Count} 个设置项）");
            Result = layer;
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (Exception ex)
        {
            Logger.Error($"[{name}] 添加层失败：{ex}");
            Say("添加失败：" + ex.Message, true);
        }
        finally
        {
            _ok.Enabled = true;
            _cancel.Enabled = true;
        }
    }
}
