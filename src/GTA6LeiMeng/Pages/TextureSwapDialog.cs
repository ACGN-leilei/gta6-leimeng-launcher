using System.Drawing.Drawing2D;
using LeiMeng.Controls;
using LeiMeng.Core;

namespace LeiMeng.Pages;

/// <summary>
/// 贴图替换工具：把一张图片（PNG/JPG）换进游戏 *.ttpf 纹理库里某条纹理的 mip0。
/// 走 RDS5 chunk 重写（TtpFSwap），写回前自动备份 .orig；BC1 / BC4 / BC7 都能写回（BC7 由 texconv 编码）。
/// </summary>
public sealed class TextureSwapDialog : Form
{
    private readonly UiTextBox _store, _filter;
    private readonly ListBox _list;
    private readonly UiButton _pickStore, _reload, _pickImage, _partBtn, _mmdBtn, _locate, _apply, _close;
    private readonly Label _status, _count;
    private readonly Font _titleFont = Theme.Font(17f, true);
    private readonly List<TtpTexture> _textures = new();
    private string _storePath = "";
    private string _imagePath = "";
    private bool _busy;

    public TextureSwapDialog()
    {
        Text = "贴图替换工具";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(900, 660);
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Theme.Bg;
        DoubleBuffered = true;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw, true);
        Font = Theme.Font(9.5f);

        _store = new UiTextBox { Placeholder = "选择贴图库（data/ttdb/**/*.ttpf）", Location = new Point(96, 138), Size = new Size(530, 38) };
        _store.Inner.ReadOnly = true;

        _pickStore = Btn("选择贴图库…", UiButton.Kind.Soft, 636, 138, 130);
        _pickStore.Click += (_, _) => PickStore();

        _reload = Btn("载入纹理", UiButton.Kind.Primary, 774, 138, 102);
        _reload.Click += async (_, _) => await LoadAsync();

        _filter = new UiTextBox { Placeholder = "过滤：序号 / 尺寸 / BC1　或在这里填模型名（tanktopcasual）点「按模型找纹理…」", Location = new Point(96, 184), Size = new Size(360, 34) };
        _filter.Inner.TextChanged += (_, _) => RefreshList();

        _count = new Label
        {
            Location = new Point(470, 192), Size = new Size(406, 20),
            ForeColor = Theme.Dim, BackColor = Color.Transparent,
            Font = Theme.Font(8.6f), Text = "还没有载入纹理库。",
        };

        _list = new ListBox
        {
            Location = new Point(24, 226),
            Size = new Size(852, 230),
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
        _list.SelectedIndexChanged += (_, _) => ShowPicked();

        _pickImage = Btn("选择图片…", UiButton.Kind.Primary, 24, 470, 160);
        _pickImage.Click += (_, _) => PickImage();

        // v1.8.1：按部件名找纹理（数据来自 forge9 的材质解包）
        _partBtn = Btn("按部件找纹理", UiButton.Kind.Soft, 192, 470, 168);
        _partBtn.Click += async (_, _) => await FindByPartAsync();

        // v1.8.1：一个 MMD 包里的贴图一次对上多个部位
        _mmdBtn = Btn("MMD 包批量…", UiButton.Kind.Soft, 368, 470, 168);
        _mmdBtn.Click += async (_, _) => await MmdBatchAsync();

        // v1.25.0：drawable → 纹理库 index 一键定位（forge9 解材质 + 本机库 hash 反查）
        _locate = Btn("按模型找纹理…", UiButton.Kind.Soft, 544, 470, 196);
        _locate.Click += async (_, _) => await LocateByDrawableAsync();

        _apply = Btn("写回游戏", UiButton.Kind.Danger, 748, 470, 128);
        _apply.Click += async (_, _) => await ApplyToGameAsync();

        _status = new Label
        {
            Location = new Point(24, 518), Size = new Size(852, 80),
            ForeColor = Theme.Dim, BackColor = Color.Transparent,
            Font = Theme.Font(8.6f),
            Text = "选贴图库 → 载入纹理 → 选一条 → 选择图片 → 写回游戏。列表只显示能直接写回的纹理（BC1 / BC4 / BC7），库很大、载入要等十几秒。",
        };

        _close = Btn("关闭", UiButton.Kind.Ghost, 786, 606, 90);
        _close.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };

        Controls.AddRange(new Control[]
        {
            _store, _pickStore, _reload, _filter, _count, _list, _pickImage, _partBtn, _mmdBtn, _locate, _apply, _status, _close
        });
    }

    private static UiButton Btn(string text, UiButton.Kind kind, int x, int y, int w, int h = 38)
    {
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
            var peds = Path.Combine(game, "data", "ttdb", "peds", "ttdb_peds_1_3.ttpf");
            if (File.Exists(peds)) { _storePath = peds; _store.Text = peds; }
        }
        Invalidate();
        if (_storePath.Length > 0) await LoadAsync();
        else SetStatus(LeiMeng.Core.I18n.T("先点「选择贴图库…」指定一个 *.ttpf 文件（游戏里在 data\\ttdb\\peds\\ 下）。"), Theme.Dim);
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

    private void PickStore()
    {
        var dir = Path.Combine(GameDir(), "data", "ttdb", "peds");
        using var dlg = new OpenFileDialog
        {
            Title = "选择贴图库",
            Filter = "贴图库 (*.ttpf)|*.ttpf|所有文件 (*.*)|*.*",
            InitialDirectory = Directory.Exists(dir) ? dir : GameDir(),
            CheckFileExists = true,
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        _storePath = dlg.FileName;
        _store.Text = dlg.FileName;
        _textures.Clear();
        _list.Items.Clear();
        _count.Text = "还没有载入纹理库。";
        Invalidate();
        _ = LoadAsync();
    }

    private async Task LoadAsync()
    {
        if (_busy) return;
        var path = _storePath.Trim();
        if (path.Length == 0 || !File.Exists(path)) { SetStatus(LeiMeng.Core.I18n.T("先选一个存在的 *.ttpf 贴图库。"), Theme.Err); return; }

        SetBusy(true);
        SetStatus(LeiMeng.Core.I18n.T("正在读取 ") + Path.GetFileName(path) + LeiMeng.Core.I18n.T(" 的纹理目录（大库要十几秒）…"), Theme.Dim);
        try
        {
            var list = await Task.Run(() =>
            {
                using var store = TtpFStore.Open(path);
                var outp = new List<TtpTexture>();
                foreach (var t in store.Textures)
                    if (t.Supported) outp.Add(t);
                outp.Sort((a, b) =>
                {
                    var c = b.Width.CompareTo(a.Width);
                    return c != 0 ? c : a.Index.CompareTo(b.Index);
                });
                return outp;
            });
            _textures.Clear();
            _textures.AddRange(list);
            RefreshList();
            var total = 0;
            try { using var s = TtpFStore.Open(path); total = s.Textures.Count; } catch { }
            SetStatus(LeiMeng.Core.I18n.T("已载入 ") + Path.GetFileName(path) + LeiMeng.Core.I18n.T("：共 ") + total + LeiMeng.Core.I18n.T(" 条纹理，其中 ") + _textures.Count + LeiMeng.Core.I18n.T(" 条可直接替换（BC1/BC4/BC7，且 mip0 没被 bcpack 压住）。"), Theme.Ok);
        }
        catch (Exception ex)
        {
            SetStatus(LeiMeng.Core.I18n.T("读取失败：") + ex.Message, Theme.Err);
            Logger.Error(LeiMeng.Core.I18n.T("[贴图] 读取 ") + path + LeiMeng.Core.I18n.T(" 失败：") + ex.Message);
        }
        finally { SetBusy(false); }
    }

    private void RefreshList()
    {
        var f = _filter.Text.Trim().ToLowerInvariant();
        _list.BeginUpdate();
        _list.Items.Clear();
        var shown = 0;
        foreach (var t in _textures)
        {
            if (f.Length > 0)
            {
                var hay = t.Label.ToLowerInvariant() + " " + t.Index;
                if (!hay.Contains(f)) continue;
            }
            _list.Items.Add(t);
            shown++;
        }
        _list.EndUpdate();
        _count.Text = f.Length > 0 ? "过滤后 " + shown + " / " + _textures.Count + " 条" : "可替换 " + _textures.Count + " 条";
        _count.ForeColor = _textures.Count > 0 ? Theme.Accent3 : Theme.Dim;
    }

    private void DrawRow(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _list.Items.Count) return;
        if (_list.Items[e.Index] is not TtpTexture t) return;
        var g = e.Graphics;
        var r = e.Bounds;
        var sel = (e.State & DrawItemState.Selected) != 0;
        using (var bg = new SolidBrush(sel ? Color.FromArgb(54, 40, 96) : (e.Index % 2 == 0 ? Theme.Panel : Theme.Bg)))
            g.FillRectangle(bg, r);
        var color = sel ? Theme.Text : (t.Width >= 1024 ? Theme.Text : Theme.Dim);
        Theme.DrawText(g, t.Label, Theme.Mono(9f), color, new RectangleF(r.X + 8, r.Y + 3, r.Width - 16, r.Height - 4));
        if (sel)
        {
            using var pen = new Pen(Theme.Accent, 2f);
            g.DrawLine(pen, r.Left, r.Bottom - 1, r.Right, r.Bottom - 1);
        }
    }

    private void ShowPicked()
    {
        if (_list.SelectedItem is not TtpTexture t) return;
        var img = _imagePath.Length > 0 ? "　待替换图片：" + Path.GetFileName(_imagePath) : "";
        SetStatus(LeiMeng.Core.I18n.T("已选中 ") + t.Label + img + LeiMeng.Core.I18n.T("　点「选择图片…」挑一张，再点「写回游戏」。"), Theme.Accent3);
    }

    private void PickImage()
    {
        using var dlg = new OpenFileDialog
        {
            Title = "选择要换进去的图片",
            Filter = "图片 (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp|所有文件 (*.*)|*.*",
            CheckFileExists = true,
            InitialDirectory = Path.Combine(AppPaths.BaseDir, "MODS"),
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        _imagePath = dlg.FileName;
        var size = "";
        try { using var bmp = new Bitmap(_imagePath); size = bmp.Width + "x" + bmp.Height; } catch { }
        var tex = _list.SelectedItem as TtpTexture;
        var fit = tex == null ? "" : "　目标纹理 " + tex.Width + "x" + tex.Height + "，会等比缩放后编码成 " + tex.Format + "。";
        SetStatus(LeiMeng.Core.I18n.T("已选图片：") + Path.GetFileName(_imagePath) + (size.Length > 0 ? "（" + size + "）" : "") + fit, Theme.Accent3);
    }

    private async Task ApplyToGameAsync()
    {
        if (_busy) return;
        if (_list.SelectedItem is not TtpTexture tex) { SetStatus(LeiMeng.Core.I18n.T("先在列表里选一条纹理。"), Theme.Err); return; }
        if (_imagePath.Length == 0 || !File.Exists(_imagePath)) { SetStatus(LeiMeng.Core.I18n.T("先点「选择图片…」挑一张图片。"), Theme.Err); return; }
        var cur = _storePath;
        if (!File.Exists(cur)) { SetStatus(LeiMeng.Core.I18n.T("贴图库不存在：") + cur, Theme.Err); return; }

        var tmp = cur + ".leimeng-new";
        SetBusy(true);
        SetStatus(LeiMeng.Core.I18n.T("正在写入 · ") + Path.GetFileName(cur) + " #" + tex.Index + LeiMeng.Core.I18n.T("（库很大，要等十几秒）…"), Theme.Dim);
        try
        {
            var r = await Task.Run(() => TtpFSwap.Replace(cur, tex.Index, _imagePath, tmp));
            if (!r.ok) { SetStatus(r.message, Theme.Err); Logger.Info(LeiMeng.Core.I18n.T("[贴图] 失败：") + r.message); return; }

            var lenCur = new FileInfo(cur).Length;
            var lenNew = new FileInfo(tmp).Length;
            if (lenCur != lenNew)
            {
                SetStatus(LeiMeng.Core.I18n.T("尺寸校验失败：原档 ") + lenCur + LeiMeng.Core.I18n.T(" 字节，新档 ") + lenNew + LeiMeng.Core.I18n.T(" 字节。长度必须一致才能写回，已放弃。"), Theme.Err);
                Logger.Info(LeiMeng.Core.I18n.T("[贴图] 长度不一致，放弃写回 ") + cur);
                TryDelete(tmp);
                return;
            }

            var bak = cur + ".orig";
            if (!File.Exists(bak)) File.Move(cur, bak);
            else File.Delete(cur);
            File.Move(tmp, cur);

            SetStatus(LeiMeng.Core.I18n.T("已写回 · ") + Path.GetFileName(cur) + LeiMeng.Core.I18n.T(" 纹理 ") + tex.Label +
                      "　原档备份 " + Path.GetFileName(bak) + "（改回原名即可恢复）· 进游戏才看得到变化", Theme.Ok);
            Logger.Ok(LeiMeng.Core.I18n.T("[贴图] 已写回 ") + cur + " #" + tex.Index + " · " + r.message);
        }
        catch (Exception ex)
        {
            SetStatus(LeiMeng.Core.I18n.T("写回失败：") + ex.Message, Theme.Err);
            Logger.Error(LeiMeng.Core.I18n.T("[贴图] 写回异常：") + ex.Message);
        }
        finally
        {
            TryDelete(tmp);
            SetBusy(false);
        }
    }

    /// <summary>v1.8.1：按部件名（jason 夹克 / jacket / fullbody）在部件表里找纹理，自动切库并选中</summary>
    private async Task FindByPartAsync()
    {
        var kw = _filter.Text.Trim();
        if (kw.Length == 0)
        {
            SetStatus(LeiMeng.Core.I18n.T("先在「纹理」过滤框里输入部件名：jason 夹克 / jason 身体 / jason 头 / jacket / fullbody。"), Theme.Err);
            return;
        }
        var hits = PedMap.Search(kw);
        if (hits.Count == 0)
        {
            SetStatus(LeiMeng.Core.I18n.T("部件表里没有匹配「") + kw + LeiMeng.Core.I18n.T("」的条目。内置只有 jason 的 5 个部位（夹克 / 身体 / 头 / 眼睛 / 妈妈眼睛）。"), Theme.Err);
            return;
        }
        var hit = hits[0];
        var want = Path.GetFileName(hit.Store);
        var path = ResolveStore(want);
        if (path.Length == 0)
        {
            SetStatus(LeiMeng.Core.I18n.T("找不到 ") + want + LeiMeng.Core.I18n.T("：确认游戏目录已识别，data\\ttdb\\peds\\ 下应该有它。"), Theme.Err);
            return;
        }
        // 过滤框同时负责筛纹理列表，这里搜完要清空，否则列表被 "jason" 滤成 0 条、选中看不见
        if (_filter.Text.Trim().Length > 0)
        {
            _filter.Text = "";
            await Task.Delay(80);
        }
        if (!string.Equals(_storePath, path, StringComparison.OrdinalIgnoreCase))
        {
            _storePath = path;
            _store.Text = path;
            await LoadAsync();
        }
        SelectIndex(hit.Index);
        var note = hit.Writable
            ? "可写回：点「选择图片…」挑图，再点「写回游戏」。"
            : "这条是 " + hit.Format + "，RDS5 直写只能编码 BC1 / BC4，换不了这一条。";
        SetStatus(LeiMeng.Core.I18n.T("部件 ") + hit.Label + "　" + note, hit.Writable ? Theme.Accent3 : Theme.Err);
    }

    /// <summary>
    /// v1.25.0：按模型名（drawable）一键定位纹理槽。
    /// 关键字填在「纹理」过滤框里，走 forge9 search --drawable → model --materials-json → 本机 *.ttpf 的 hash 反查。
    /// 定位成功会自动切到目标库、选中那条纹理，并把结果写进部件表缓存。
    /// </summary>
    private async Task LocateByDrawableAsync()
    {
        if (_busy) return;
        var kw = _filter.Text.Trim();
        if (kw.Length == 0)
        {
            SetStatus(LeiMeng.Core.I18n.T("先在「纹理」过滤框里填模型名关键字（tanktopcasual / hoodiepullover / shirtcasual / pantsjeans / shoessneakers），再点「按模型找纹理…」。"), Theme.Err);
            return;
        }
        var game = GameDir();
        if (game.Length == 0) { SetStatus(LeiMeng.Core.I18n.T("还没识别游戏目录，先回启动页点「重新识别目录」。"), Theme.Err); return; }
        if (!RpfEngine.Ready)
        {
            SetStatus(LeiMeng.Core.I18n.T("forge9 引擎或密钥素材还没就位：先去模组管理器点一次「RPF 打包工具」，让它把引擎准备好。"), Theme.Err);
            return;
        }

        SetBusy(true);
        SetStatus(LeiMeng.Core.I18n.T("正在定位「") + kw + LeiMeng.Core.I18n.T("」：搜 drawable → 解材质 → 反查纹理库（第一次要建 hash 表，可能一两分钟）…"), Theme.Dim);
        try
        {
            var hits = await Task.Run(() => PedLocate.Locate(game, kw, s => Logger.Info(LeiMeng.Core.I18n.T("[定位] ") + s)));
            if (hits.Count == 0)
            {
                SetStatus(LeiMeng.Core.I18n.T("没定位到「") + kw + LeiMeng.Core.I18n.T("」的纹理槽。常见原因：名字写错（要填 drawable 里的词，不是中文）、") +
                          "或这套模型的贴图在 packs.rpf 内嵌库里（工具只查 data\\ttdb\\peds 下的 *.ttpf）。", Theme.Err);
                Logger.Info(LeiMeng.Core.I18n.T("[定位] ") + kw + LeiMeng.Core.I18n.T(" 无命中"));
                return;
            }
            var pick = hits[0];
            if (hits.Count > 1)
            {
                using var picker = new SlotPickDialog(hits, kw);
                if (picker.ShowDialog(this) != DialogResult.OK) { SetStatus(LeiMeng.Core.I18n.T("已取消选择。"), Theme.Dim); return; }
                pick = picker.Picked;
            }
            SetBusy(false);
            await ApplyPickAsync(pick, hits.Count);
        }
        catch (Exception ex)
        {
            SetStatus(LeiMeng.Core.I18n.T("定位失败：") + ex.Message, Theme.Err);
            Logger.Error(LeiMeng.Core.I18n.T("[定位] ") + ex.Message);
        }
        finally { SetBusy(false); }
    }

    private async Task ApplyPickAsync(PedBinding pick, int total)
    {
        var path = ResolveStore(pick.Store);
        if (path.Length == 0)
        {
            SetStatus(LeiMeng.Core.I18n.T("定位到 ") + pick.Store + " #" + pick.Index + LeiMeng.Core.I18n.T("，但游戏目录里找不到 ") + pick.Store + "。", Theme.Err);
            return;
        }
        if (_filter.Text.Trim().Length > 0) { _filter.Text = ""; await Task.Delay(80); }
        if (!string.Equals(_storePath, path, StringComparison.OrdinalIgnoreCase))
        {
            _storePath = path;
            _store.Text = path;
            await LoadAsync();
        }
        SelectIndex(pick.Index);
        PedMap.AddCache(new[] { pick });
        var note = pick.Writable
            ? "可写回：点「选择图片…」挑图，再点「写回游戏」。"
            : "这条是 " + pick.Format + "，写不了（只支持 BC1 / BC4 / BC7）。";
        SetStatus(LeiMeng.Core.I18n.T("定位 ") + pick.Drawable + LeiMeng.Core.I18n.T(" · 槽 ") + pick.Slot + " → " + pick.Store + " #" + pick.Index +
                  "（" + pick.Width + "x" + pick.Height + " " + pick.Format + "，共 " + total + " 个候选）　" + note,
                  pick.Writable ? Theme.Accent3 : Theme.Err);
        Logger.Ok(LeiMeng.Core.I18n.T("[定位] ") + pick.Drawable + " · " + pick.Slot + " → " + pick.Store + " #" + pick.Index);
    }

    private void SelectIndex(int index)
    {
        for (int i = 0; i < _list.Items.Count; i++)
        {
            if (_list.Items[i] is TtpTexture t && t.Index == index)
            {
                _list.SelectedIndex = i;
                _list.TopIndex = Math.Max(0, i - 3);
                return;
            }
        }
        SetStatus(LeiMeng.Core.I18n.T("这条纹理不在可替换列表里（它落在 bcpack 压缩的 chunk 上，写不了）。"), Theme.Err);
    }

    private string ResolveStore(string name)
    {
        var dir = Path.Combine(GameDir(), "data", "ttdb", "peds");
        var p = Path.Combine(dir, name);
        if (File.Exists(p)) return p;
        var ttdb = Path.Combine(GameDir(), "data", "ttdb");
        try
        {
            if (Directory.Exists(ttdb))
                foreach (var f in Directory.GetFiles(ttdb, name, SearchOption.AllDirectories))
                    return f;
        }
        catch { }
        return "";
    }

    /// <summary>v1.8.1：一个 MMD 包里的贴图一次对上多个部位（按文件名归类，写回前二次确认）</summary>
    private async Task MmdBatchAsync()
    {
        if (_busy) return;
        // 选包里的任意一张 png 就行：取它所在目录（若是 textures 就上退一层）下的全部 png。
        // 比「选择文件夹」对话框省事，也不挑系统版本。
        using var dlg = new OpenFileDialog
        {
            Title = "选 MMD 包里的任意一张贴图（会用它所在目录下的全部 png）",
            Filter = "贴图 (*.png)|*.png|全部文件 (*.*)|*.*",
            CheckFileExists = true,
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        var dir = Path.GetDirectoryName(dlg.FileName) ?? "";
        if (dir.Length == 0) { SetStatus(LeiMeng.Core.I18n.T("没取到目录。"), Theme.Err); return; }
        if (string.Equals(Path.GetFileName(dir), "textures", StringComparison.OrdinalIgnoreCase))
            dir = Path.GetDirectoryName(dir) ?? dir;

        string[] files;
        try { files = Directory.GetFiles(dir, "*.png", SearchOption.AllDirectories); }
        catch (Exception ex) { SetStatus(LeiMeng.Core.I18n.T("读目录失败：") + ex.Message, Theme.Err); return; }
        if (files.Length == 0) { SetStatus(LeiMeng.Core.I18n.T("这个目录里没有 png 贴图（MMD 包一般在 textures\\*.png）。"), Theme.Err); return; }

        // v1.8.4：先选打给谁——男主角 / 女主角 / 双主角（两个都换）
        using var pickActor = new ActorPickDialog();
        if (pickActor.ShowDialog(this) != DialogResult.OK) return;
        var actor = pickActor.Actor;

        var plan = new List<KeyValuePair<string, PedBinding>>();
        var skip = new List<string>();
        foreach (var f in files)
        {
            var cls = PedMap.Plan(f, actor);
            if (cls.targets.Count == 0) { skip.Add(Path.GetFileName(f) + "（" + cls.why + "）"); continue; }
            foreach (var t in cls.targets) plan.Add(new KeyValuePair<string, PedBinding>(f, t));
        }
        // 一个部位被多张贴图指到时只留第一张，其余跳过——否则后写的会把先写的盖掉，用户还不知道
        var owner = new Dictionary<string, string>();
        var kept = new List<KeyValuePair<string, PedBinding>>();
        foreach (var p in plan)
        {
            if (owner.TryGetValue(p.Value.Key, out var first))
            {
                skip.Add(Path.GetFileName(p.Key) + "（和 " + first + " 指向同一个部位，只能留一张）");
                continue;
            }
            owner[p.Value.Key] = Path.GetFileName(p.Key);
            kept.Add(p);
        }
        plan = kept;
        if (plan.Count == 0)
        {
            SetStatus(LeiMeng.Core.I18n.T("这个包 ") + files.Length + LeiMeng.Core.I18n.T(" 张贴图都对不上可写回的部件：") + string.Join("、", skip.GetRange(0, Math.Min(4, skip.Count))), Theme.Err);
            return;
        }

        var msg = "将替换 " + plan.Count + " 个部位：";
        foreach (var p in plan) msg += "\n· " + Path.GetFileName(p.Key) + "  →  " + p.Value.Label;
        if (skip.Count > 0)
        {
            msg += "\n\n跳过 " + skip.Count + " 张：";
            for (int i = 0; i < Math.Min(4, skip.Count); i++) msg += "\n· " + skip[i];
        }
        msg += "\n\n注意：模型仍是游戏里的那个人，这里换的是皮肤 / 衣服的贴图。";
        msg += "\n写回前会自动备份原库（*.orig）。继续吗？";
        if (MessageBox.Show(this, msg, LeiMeng.Core.I18n.T("MMD 贴图批量替换"), MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;

        SetBusy(true);
        var doneParts = new List<string>();
        var failed = new List<string>();
        try
        {
            foreach (var g in plan.GroupBy(p => p.Value.Store.ToLowerInvariant()))
            {
                var group = g.ToList();
                var storePath = ResolveStore(Path.GetFileName(g.Key));
                if (storePath.Length == 0)
                {
                    foreach (var p in group) failed.Add(p.Value.Part + "（找不到 " + g.Key + "）");
                    continue;
                }
                var storeLen = new FileInfo(storePath).Length;
                var tmpBase = storePath + ".leimeng-new";
                TryDelete(tmpBase);
                var made = new List<string>();
                var parts = new List<string>();
                string src = storePath;
                for (int i = 0; i < group.Count; i++)
                {
                    var p = group[i];
                    var dst = i == 0 ? tmpBase : tmpBase + "." + i;
                    SetStatus(LeiMeng.Core.I18n.T("正在写 ") + Path.GetFileName(p.Key) + " → " + p.Value.Part +
                              "（" + (i + 1) + "/" + group.Count + "，库很大要等十几秒）…", Theme.Dim);
                    var item = p;
                    var target = dst;
                    var from = src;
                    var res = await Task.Run(() => TtpFSwap.Replace(from, item.Value.Index, item.Key, target));
                    if (!res.ok)
                    {
                        // 单条写不进去（比如 mip0 落在 bcpack 压过的 chunk）不该拖累同库其它部位：
                        // 丢掉这半成品，src 保持上一个成功结果，继续写下一张。
                        TryDelete(dst);
                        failed.Add(p.Value.Part + "：" + res.message);
                        continue;
                    }
                    if (!string.Equals(src, storePath, StringComparison.OrdinalIgnoreCase)) TryDelete(src);
                    src = dst;
                    made.Add(dst);
                    parts.Add(p.Value.Part);
                }
                if (made.Count == 0)
                {
                    continue;
                }
                var newLen = new FileInfo(src).Length;
                if (newLen != storeLen)
                {
                    failed.Add(Path.GetFileName(storePath) + "（长度 " + newLen + " ≠ " + storeLen + "，已放弃）");
                    foreach (var f in made) TryDelete(f);
                    continue;
                }
                var bak = storePath + ".orig";
                if (!File.Exists(bak)) File.Move(storePath, bak);
                else File.Delete(storePath);
                File.Move(src, storePath);
                doneParts.AddRange(parts);
                foreach (var f in made)
                    if (!string.Equals(f, src, StringComparison.OrdinalIgnoreCase)) TryDelete(f);
            }
        }
        catch (Exception ex)
        {
            failed.Add(ex.Message);
            Logger.Error(LeiMeng.Core.I18n.T("[贴图] MMD 批量异常：") + ex.Message);
        }
        finally
        {
            SetBusy(false);
            var head = doneParts.Count > 0
                ? "已批量替换 " + doneParts.Count + " 个部位：" + string.Join("、", doneParts) + "　原库备份 .orig（改回原名即可恢复）· 进游戏才看得到变化"
                : "没有替换成功。";
            if (skip.Count > 0) head += "　跳过 " + skip.Count + " 张（眼球/裙摆/鞋袜这类这个角色没有）。";
            if (failed.Count > 0) head += "　失败 " + failed.Count + " 项：" + string.Join("；", failed.GetRange(0, Math.Min(3, failed.Count)));
            SetStatus(head, doneParts.Count > 0 ? Theme.Ok : Theme.Err);
            Logger.Info(LeiMeng.Core.I18n.T("[贴图] MMD 批量：") + head);
        }
    }

    private static void TryDelete(string file)
    {
        try { if (File.Exists(file)) File.Delete(file); } catch { }
    }

    private void SetStatus(string text, Color color)
    {
        _status.ForeColor = color;
        _status.Text = text;
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        _pickStore.Enabled = !busy;
        _reload.Enabled = !busy;
        _pickImage.Enabled = !busy;
        _partBtn.Enabled = !busy;
        _mmdBtn.Enabled = !busy;
        _locate.Enabled = !busy;
        _apply.Enabled = !busy;
        Cursor = busy ? Cursors.WaitCursor : Cursors.Default;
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

        Theme.DrawText(g, "贴图替换工具", _titleFont, Theme.Text, new RectangleF(24, 18, 460, 36));
        Theme.DrawText(g, "把一张图片换进 *.ttpf 纹理库的某条纹理（只改 mip0）· 写回前自动备份 · 进游戏才生效",
            Theme.Font(9f), Theme.Dim, new RectangleF(24, 56, 720, 22));
        using (var pen = new Pen(Color.FromArgb(60, Theme.Line)))
            g.DrawLine(pen, 24, 88, Width - 24, 88);

        Theme.DrawText(g, "定位：forge9 解材质 + 本机纹理库按 hash 反查（模型名 → 槽号一键搞定）· 写回：RDS5 直写，只改 mip0", Theme.Font(8.8f), Theme.Mute, new RectangleF(24, 100, 820, 24));
        Theme.DrawText(g, "贴图库", Theme.Font(9f), Theme.Dim, new RectangleF(24, 146, 66, 22));
        Theme.DrawText(g, "纹理", Theme.Font(9f), Theme.Dim, new RectangleF(24, 190, 66, 22));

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
