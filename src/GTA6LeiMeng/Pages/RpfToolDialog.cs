using System.Drawing.Drawing2D;
using LeiMeng.Controls;
using LeiMeng.Core;

namespace LeiMeng.Pages;

/// <summary>
/// RPF 打包工具：读游戏归档 → 选条目 → 换成自己的文件 → 重打包（重加密目录表）→ 写回游戏。
/// 引擎是 forge9，密钥素材由 RpfKeys 从玩家自己的游戏本体提取。
/// </summary>
public sealed class RpfToolDialog : Form
{
    private readonly UiTextBox _archive, _filter;
    private readonly ListBox _list;
    private readonly UiButton _pickArchive, _reload, _checkUpdate, _updateEngine;
    private readonly UiButton _pickReplace, _clearPatches, _pack, _apply, _close;
    private readonly Label _status;
    private readonly Font _titleFont = Theme.Font(17f, true);
    private readonly List<RpfEntry> _entries = new();
    private readonly Dictionary<int, string> _patches = new();
    private string _engineText = "引擎状态：未检查";
    private string _output = "";
    private bool _busy;

    public RpfToolDialog()
    {
        Text = "RPF 打包工具";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(900, 620);
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Theme.Bg;
        DoubleBuffered = true;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw, true);
        Font = Theme.Font(9.5f);

        _archive = new UiTextBox { Placeholder = "选择游戏归档（*.rpf）", Location = new Point(96, 138), Size = new Size(530, 38) };
        _archive.Inner.ReadOnly = true;

        _pickArchive = Btn("选择归档…", UiButton.Kind.Soft, 636, 138, 130);
        _pickArchive.Click += (_, _) => PickArchive();

        _reload = Btn("载入条目", UiButton.Kind.Primary, 774, 138, 102);
        _reload.Click += async (_, _) => await LoadEntriesAsync();

        _checkUpdate = Btn("检测更新", UiButton.Kind.Ghost, 636, 88, 130);
        _checkUpdate.Click += async (_, _) => await CheckEngineAsync(false);

        _updateEngine = Btn("更新引擎", UiButton.Kind.Soft, 774, 88, 102);
        _updateEngine.Click += async (_, _) => await CheckEngineAsync(true);

        _filter = new UiTextBox { Placeholder = "过滤：扩展名或序号，例如 png / ttp / 12", Location = new Point(96, 184), Size = new Size(360, 34) };
        _filter.Inner.TextChanged += (_, _) => RefreshList();

        _list = new ListBox
        {
            Location = new Point(24, 226),
            Size = new Size(852, 196),
            BackColor = Theme.Panel,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.None,
            Font = Theme.Mono(9f),
            DrawMode = DrawMode.OwnerDrawFixed,
            ItemHeight = 22,
            IntegralHeight = false,
            SelectionMode = SelectionMode.One,
        };
        _list.DrawItem += DrawRow;

        _pickReplace = Btn("替换选中条目…", UiButton.Kind.Primary, 24, 432, 172);
        _pickReplace.Click += (_, _) => PickReplace();

        _clearPatches = Btn("清空待替换", UiButton.Kind.Ghost, 204, 432, 118);
        _clearPatches.Click += (_, _) =>
        {
            _patches.Clear();
            foreach (var e in _entries) e.ReplaceSource = "";
            RefreshList();
            SetStatus(LeiMeng.Core.I18n.T("已清空待替换列表。"), Theme.Dim);
        };

        _apply = Btn("写回游戏", UiButton.Kind.Danger, 748, 432, 118);
        _apply.Click += async (_, _) => await ApplyToGameAsync();

        _pack = Btn("开始打包", UiButton.Kind.Primary, 630, 432, 110);
        _pack.Click += async (_, _) => await PackAsync();

        _status = new Label
        {
            Location = new Point(24, 478),
            Size = new Size(852, 62),
            ForeColor = Theme.Dim,
            BackColor = Color.Transparent,
            Font = Theme.Font(8.6f),
            Text = "选一个 *.rpf → 载入条目 → 选一行点「替换选中条目…」→ 开始打包 → 写回游戏。",
        };

        _close = Btn("关闭", UiButton.Kind.Ghost, 786, 558, 90);
        _close.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };

        Controls.AddRange(new Control[]
        {
            _archive, _pickArchive, _reload, _checkUpdate, _updateEngine, _filter, _list,
            _pickReplace, _clearPatches, _pack, _apply, _status, _close
        });
    }

    private static UiButton Btn(string text, UiButton.Kind kind, int x, int y, int w, int h = 38)
    {
        // 固定宽度：不按文字自动加宽，否则相邻按钮会互相压住
        var b = new UiButton { Text = text, Style = kind, Height = h, MinWidth = 0 };
        b.SetBounds(x, y, w, h);
        return b;
    }

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        var game = GameDir();
        if (game.Length > 0)
        {
            var common = Path.Combine(game, "common.rpf");
            if (File.Exists(common)) _archive.Text = common;
        }

        SetStatus(LeiMeng.Core.I18n.T("正在准备引擎与密钥素材…"), Theme.Dim);
        var p0 = EngineProgress();
        var r = await Task.Run(() => RpfEngine.PrepareAsync(s => BeginInvoke(new Action(() => _engineText = "引擎状态：" + s)), p0));
        _engineText = "引擎状态：" + r.message;
        SetStatus(r.message, r.ok ? Theme.Ok : Theme.Err);
        if (r.ok && _archive.Text.Trim().Length > 0) await LoadEntriesAsync();
        Invalidate();
    }

    private string GameDir()
    {
        try
        {
            var cfg = AppConfig.Load();
            var dir = cfg.ResolvedGameDir();
            if (GameLocator.LooksLikeGame(dir)) return dir.TrimEnd('\\');
            var d = GameLocator.Detect();
            return string.IsNullOrWhiteSpace(d) ? "" : d.TrimEnd('\\');
        }
        catch { return ""; }
    }

    private void PickArchive()
    {
        using var dlg = new OpenFileDialog
        {
            Title = "选择游戏归档",
            Filter = "游戏归档 (*.rpf)|*.rpf|所有文件 (*.*)|*.*",
            InitialDirectory = GameDir(),
            CheckFileExists = true,
        };
        if (dlg.ShowDialog(this) == DialogResult.OK)
        {
            _archive.Text = dlg.FileName;
            _patches.Clear();
            _entries.Clear();
            _list.Items.Clear();
            _output = "";
            _ = LoadEntriesAsync();
        }
    }

    private async Task LoadEntriesAsync()
    {
        if (_busy) return;
        var path = _archive.Text.Trim();
        if (path.Length == 0 || !File.Exists(path)) { SetStatus(LeiMeng.Core.I18n.T("先选一个存在的 *.rpf 归档。"), Theme.Err); return; }

        SetBusy(true);
        SetStatus(LeiMeng.Core.I18n.T("正在读取归档条目 · ") + Path.GetFileName(path) + LeiMeng.Core.I18n.T("（大归档要等几十秒）…"), Theme.Dim);
        var r = await Task.Run(() => RpfEngine.List(path));
        SetBusy(false);
        if (!r.ok) { SetStatus(LeiMeng.Core.I18n.T("读取失败：") + r.message, Theme.Err); Logger.Error(LeiMeng.Core.I18n.T("RPF 读取失败：") + r.message); return; }

        _entries.Clear();
        _entries.AddRange(r.entries);
        foreach (var e in _entries)
            if (_patches.TryGetValue(e.Index, out var src)) e.ReplaceSource = src;
        RefreshList();
        SetStatus(LeiMeng.Core.I18n.T("已载入 ") + Path.GetFileName(path) + " · " + r.message + LeiMeng.Core.I18n.T("（双击一行也能替换）"), Theme.Ok);
        Logger.Ok(LeiMeng.Core.I18n.T("RPF 已载入 ") + Path.GetFileName(path) + " · " + r.message);
    }

    private void RefreshList()
    {
        var key = _filter.Text.Trim().ToLowerInvariant();
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var e in _entries)
        {
            if (key.Length > 0)
            {
                var hay = (e.Index + " " + e.Ext + " " + e.Size).ToLowerInvariant();
                if (!hay.Contains(key)) continue;
            }
            _list.Items.Add(e.Describe());
        }
        _list.EndUpdate();
        Invalidate();
    }

    private void DrawRow(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _list.Items.Count) return;
        var text = _list.Items[e.Index]?.ToString() ?? "";
        bool sel = (e.State & DrawItemState.Selected) != 0;
        using (var br = new SolidBrush(sel ? Theme.PanelHover : Theme.Panel))
            e.Graphics.FillRectangle(br, e.Bounds);
        var color = text.Contains("待替换") ? Theme.Accent3 : (sel ? Theme.Text : Theme.Dim);
        using var f = Theme.Mono(9f);
        e.Graphics.DrawString(text, f, new SolidBrush(color), e.Bounds.X + 6, e.Bounds.Y + 3);
    }

    private void PickReplace()
    {
        if (_list.SelectedIndex < 0) { SetStatus(LeiMeng.Core.I18n.T("先在列表里选一行。"), Theme.Warn); return; }
        var label = _list.SelectedItem?.ToString() ?? "";
        var idx = ParseIndex(label);
        if (idx < 0) { SetStatus(LeiMeng.Core.I18n.T("这一行没有可用序号。"), Theme.Err); return; }

        using var dlg = new OpenFileDialog
        {
            Title = "选择替换用的文件（内容会放进这一条）",
            Filter = "所有文件 (*.*)|*.*",
            CheckFileExists = true,
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        var entry = _entries.FirstOrDefault(x => x.Index == idx);
        var len = new FileInfo(dlg.FileName).Length;
        if (entry != null && entry.Size > 0 && len != entry.Size)
        {
            SetStatus(LeiMeng.Core.I18n.T("尺寸不符：#") + idx + LeiMeng.Core.I18n.T(" 这条要 ") + entry.SizeText + LeiMeng.Core.I18n.T("，选的文件是 ") + GitHubService.HumanSize(len)
                + "。写回只能同尺寸原地替换，请换成恰好 " + entry.Size + " 字节的文件。", Theme.Err);
            Logger.Warn(LeiMeng.Core.I18n.T("RPF 尺寸不符：#") + idx + LeiMeng.Core.I18n.T(" 需要 ") + entry.Size + LeiMeng.Core.I18n.T(" 字节 · 选中 ") + len);
            return;
        }

        _patches[idx] = dlg.FileName;
        if (entry != null) entry.ReplaceSource = dlg.FileName;
        RefreshList();
        SetStatus(LeiMeng.Core.I18n.T("已排入打包队列：") + _patches.Count + LeiMeng.Core.I18n.T(" 条 · 最后一条 #") + idx + " ← " + Path.GetFileName(dlg.FileName), Theme.Ok);
    }

    private static int ParseIndex(string text)
    {
        var t = text.TrimStart('#');
        int n = 0;
        var digits = new string(t.TakeWhile(char.IsDigit).ToArray());
        return int.TryParse(digits, out n) ? n : -1;
    }

    private async Task PackAsync()
    {
        if (_busy) return;
        var path = _archive.Text.Trim();
        if (path.Length == 0 || !File.Exists(path)) { SetStatus(LeiMeng.Core.I18n.T("先选一个存在的 *.rpf 归档。"), Theme.Err); return; }
        if (_patches.Count == 0) { SetStatus(LeiMeng.Core.I18n.T("还没有要替换的条目：选一行点「替换选中条目…」。"), Theme.Warn); return; }

        var dir = Path.GetDirectoryName(path) ?? "";
        var output = Path.Combine(dir, Path.GetFileNameWithoutExtension(path) + ".mod.rpf");
        try
        {
            var need = new FileInfo(path).Length;
            var drive = new DriveInfo(Path.GetPathRoot(path) ?? "E:\\");
            if (drive.AvailableFreeSpace < need + 64L * 1024 * 1024)
            {
                SetStatus(LeiMeng.Core.I18n.T("磁盘空间不足：打包要再占 ") + GitHubService.HumanSize(need) + LeiMeng.Core.I18n.T("，当前可用 ") + GitHubService.HumanSize(drive.AvailableFreeSpace), Theme.Err);
                return;
            }
        }
        catch { }

        SetBusy(true);
        SetStatus(LeiMeng.Core.I18n.T("正在打包 · 替换 ") + _patches.Count + LeiMeng.Core.I18n.T(" 条 · 重加密目录表…"), Theme.Dim);
        var snapshot = new Dictionary<int, string>(_patches);
        var r = await Task.Run(() => RpfEngine.Repack(path, snapshot, output, s => BeginInvoke(new Action(() => SetStatus(s, Theme.Dim)))));
        SetBusy(false);
        if (!r.ok) { SetStatus(LeiMeng.Core.I18n.T("打包失败：") + r.message, Theme.Err); Logger.Error(LeiMeng.Core.I18n.T("RPF 打包失败：") + r.message); return; }

        _output = output;
        SetStatus(LeiMeng.Core.I18n.T("已生成重打包副本 ") + Path.GetFileName(output) + LeiMeng.Core.I18n.T("（替换 ") + snapshot.Count + LeiMeng.Core.I18n.T(" 条 · 共 ") + _entries.Count + LeiMeng.Core.I18n.T(" 条重加密）。注意：重排目录表的归档游戏侧不认，这个副本只作备份/外部分发；写回请直接点「写回游戏」，它走同尺寸原地替换。"), Theme.Ok);
        Logger.Ok(LeiMeng.Core.I18n.T("RPF 打包完成：") + output + " · " + r.message);
    }

    /// <summary>
    /// 写回游戏：逐条走 forge9 replace（同尺寸原地替换，目录表一个字节都不动）。
    /// 不用 repack 产物 —— 实测重排后的目录表会让游戏在初始化阶段断言崩溃。
    /// </summary>
    private async Task ApplyToGameAsync()
    {
        var path = _archive.Text.Trim();
        if (path.Length == 0 || !File.Exists(path)) { SetStatus(LeiMeng.Core.I18n.T("先选一个存在的 *.rpf 归档。"), Theme.Err); return; }
        if (_patches.Count == 0) { SetStatus(LeiMeng.Core.I18n.T("还没有要替换的条目：选一行点「替换选中条目…」。"), Theme.Warn); return; }
        if (_busy) return;
        var running = TrainerService.Query();
        if (running.Running) { SetStatus(LeiMeng.Core.I18n.T("游戏正在运行（PID ") + running.Pid + LeiMeng.Core.I18n.T("），先关掉游戏再写回。"), Theme.Err); return; }

        foreach (var kv in _patches)
        {
            var e = _entries.FirstOrDefault(x => x.Index == kv.Key);
            if (e == null || e.Size <= 0) continue;
            var len = new FileInfo(kv.Value).Length;
            if (len != e.Size)
            {
                SetStatus(LeiMeng.Core.I18n.T("写回中止：#") + kv.Key + LeiMeng.Core.I18n.T(" 要 ") + e.Size + LeiMeng.Core.I18n.T(" 字节，待替换文件 ") + len + LeiMeng.Core.I18n.T(" 字节。"), Theme.Err);
                Logger.Warn(LeiMeng.Core.I18n.T("RPF 写回中止：#") + kv.Key + LeiMeng.Core.I18n.T(" 尺寸不符 ") + len + " / " + e.Size);
                return;
            }
        }

        SetBusy(true);
        var tmp = path + ".leimeng-new";
        var cur = path;
        var made = new List<string>();
        try
        {
            var n = 0;
            foreach (var kv in _patches)
            {
                n++;
                SetStatus(LeiMeng.Core.I18n.T("原地替换 #") + kv.Key + "（" + n + "/" + _patches.Count + LeiMeng.Core.I18n.T("）· 目录表不动…"), Theme.Dim);
                var outFile = n == _patches.Count ? tmp : tmp + "." + n;
                var step = await Task.Run(() => RpfEngine.Replace(cur, kv.Key, kv.Value, outFile));
                if (!step.ok)
                {
                    SetStatus(LeiMeng.Core.I18n.T("写回失败：#") + kv.Key + " · " + step.message, Theme.Err);
                    Logger.Error(LeiMeng.Core.I18n.T("RPF 原地替换失败：#") + kv.Key + " · " + step.message);
                    return;
                }
                made.Add(outFile);
                if (!cur.Equals(path, StringComparison.OrdinalIgnoreCase)) TryDelete(cur);
                cur = outFile;
            }

            var bak = path + ".orig";
            if (File.Exists(bak)) File.Delete(bak);
            File.Move(path, bak);
            File.Move(cur, path);
            _output = "";
            SetStatus(LeiMeng.Core.I18n.T("已写回游戏 · 原地替换 ") + _patches.Count + LeiMeng.Core.I18n.T(" 条 · 原档备份 ") + Path.GetFileName(bak) + LeiMeng.Core.I18n.T("（改回原名即可恢复）"), Theme.Ok);
            Logger.Ok(LeiMeng.Core.I18n.T("RPF 已写回游戏（原地替换）：") + path + LeiMeng.Core.I18n.T(" · 替换 ") + _patches.Count + LeiMeng.Core.I18n.T(" 条 · 备份 ") + bak);
        }
        catch (Exception ex)
        {
            SetStatus(LeiMeng.Core.I18n.T("写回失败：") + ex.Message, Theme.Err);
            Logger.Error(LeiMeng.Core.I18n.T("RPF 写回失败：") + ex.Message);
        }
        finally
        {
            foreach (var f in made) TryDelete(f);
            TryDelete(tmp);
            SetBusy(false);
        }
    }

    private static void TryDelete(string file)
    {
        try { if (File.Exists(file)) File.Delete(file); } catch { }
    }

    private async Task CheckEngineAsync(bool force)
    {
        if (_busy) return;
        SetBusy(true);
        SetStatus(force ? LeiMeng.Core.I18n.T("正在下载/更新 forge9 引擎…") : LeiMeng.Core.I18n.T("正在检测 forge9 版本…"), Theme.Dim);
        bool ok; string msg;
        if (force)
        {
            var prog = EngineProgress();
            var u = await Task.Run(() => RpfEngine.UpdateAsync(s => BeginInvoke(new Action(() => _engineText = "引擎状态：" + s)), prog));
            ok = u.ok; msg = u.message;
        }
        else
        {
            var prog2 = EngineProgress();
            var c = await Task.Run(() => RpfEngine.CheckAsync(s => BeginInvoke(new Action(() => _engineText = "引擎状态：" + s)), prog2));
            ok = c.ok; msg = c.message;
        }
        SetBusy(false);
        _engineText = "引擎状态：" + msg;
        SetStatus(msg, ok ? Theme.Ok : Theme.Err);
        Invalidate();
    }

    /// <summary>v1.33.4-hotfix：下载进度（百分比 + 已下/总量），断点续传时也能看到字节在涨。</summary>
    private Progress<double> EngineProgress()
    {
        return new Progress<double>(p =>
        {
            var extra = GitHubService.DlTotal > 0
                ? " · " + GitHubService.HumanSize(GitHubService.DlBytes) + " / " + GitHubService.HumanSize(GitHubService.DlTotal)
                : "";
            _engineText = "引擎状态：" + LeiMeng.Core.I18n.F("下载中 {0:F0}%", (p * 100)) + extra;
            Invalidate();
        });
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        foreach (var c in new Control[] { _pickArchive, _reload, _checkUpdate, _updateEngine, _pickReplace, _clearPatches, _pack, _apply })
            c.Enabled = !busy;
        Cursor = busy ? Cursors.WaitCursor : Cursors.Default;
    }

    private void SetStatus(string text, Color color)
    {
        _status.ForeColor = color;
        _status.Text = text;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Quality(g);
        g.Clear(Theme.Bg);
        using (var br = new LinearGradientBrush(new Rectangle(0, 0, Math.Max(1, Width), Math.Max(1, Height)),
                   Color.FromArgb(24, 14, 38), Theme.Bg, 60f))
            g.FillRectangle(br, ClientRectangle);
        Theme.Glow(g, new PointF(Width - 40, -10), 190, Theme.Accent, 24);

        Theme.DrawText(g, "RPF 打包工具", _titleFont, Theme.Text, new RectangleF(24, 18, 460, 36));
        Theme.DrawText(g, "读游戏归档 · 把 *.rpf 里的资源换成自己的文件 · 打包时重加密目录表，游戏端才认",
            Theme.Font(9f), Theme.Dim, new RectangleF(24, 56, 700, 22));
        using (var pen = new Pen(Color.FromArgb(60, Theme.Line)))
            g.DrawLine(pen, 24, 88, Width - 24, 88);

        Theme.DrawText(g, _engineText, Theme.Font(8.8f), Theme.Mute, new RectangleF(24, 100, 600, 24));
        Theme.DrawText(g, "归档", Theme.Font(9f), Theme.Dim, new RectangleF(24, 146, 66, 22));
        Theme.DrawText(g, "条目", Theme.Font(9f), Theme.Dim, new RectangleF(24, 190, 66, 22));
        Theme.DrawText(g, "待替换 " + _patches.Count + " 条", Theme.Font(8.8f, true),
            _patches.Count > 0 ? Theme.Accent3 : Theme.Mute, new RectangleF(640, 190, 240, 22), StringAlignment.Far);

        using (var pen = new Pen(Color.FromArgb(80, Theme.Line)))
            g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }

    protected override void WndProc(ref Message m)
    {
        const int WM_NCHITTEST = 0x84, HTCAPTION = 2;
        if (m.Msg == WM_NCHITTEST)
        {
            var pos = PointToClient(new Point((short)(m.LParam.ToInt64() & 0xFFFF), (short)((m.LParam.ToInt64() >> 16) & 0xFFFF)));
            if (pos.Y < 90) { m.Result = (IntPtr)HTCAPTION; return; }
        }
        base.WndProc(ref m);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
