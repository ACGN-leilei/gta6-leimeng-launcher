using System.Text;
using LeiMeng.Controls;
using LeiMeng.Core;

namespace LeiMeng.Pages;

/// <summary>v1.30.0：把 GitHub Release 的 markdown 正文压成能直接显示的行（去掉井号、引用符、星号与代码围栏，保留小标题文字）。</summary>
internal static class MdText
{
    private static readonly string Fence = new((char)96, 3);
    private static readonly string Tick = ((char)96).ToString();

    public static List<string> Lines(string? body, int max = 800)
    {
        var list = new List<string>();
        if (string.IsNullOrWhiteSpace(body)) return list;
        foreach (var raw in body.Replace("\r\n", "\n").Split('\n'))
        {
            var s = raw.TrimEnd();
            if (s.TrimStart().StartsWith(Fence, StringComparison.Ordinal)) continue;
            var t = s.Trim();
            if (t.Length == 0) { if (list.Count > 0 && list[^1].Length > 0) list.Add(""); continue; }
            t = t.TrimStart('#', '>').Trim();
            t = t.Replace("**", "").Replace("__", "").Replace(Tick, "");
            while (true)
            {
                var i = t.IndexOf("](", StringComparison.Ordinal);
                if (i < 0) break;
                var start = t.LastIndexOf('[', i);
                if (start < 0) break;
                var end = t.IndexOf(')', i);
                if (end < 0) break;
                t = t.Substring(0, start) + t.Substring(start + 1, i - start - 1) + " (" + t.Substring(i + 2, end - i - 2) + ")" + t.Substring(end + 1);
            }
            if (t.StartsWith("- ", StringComparison.Ordinal) || t.StartsWith("* ", StringComparison.Ordinal)) t = "· " + t.Substring(2);
            list.Add(t);
            if (list.Count >= max) break;
        }
        while (list.Count > 0 && list[^1].Length == 0) list.RemoveAt(list.Count - 1);
        return list;
    }

    /// <summary>挑出命中关键词的行（用于「更新结束弹窗」里的 优化 / 修复 / 已知问题 三段）。</summary>
    public static List<string> Pick(string? body, string[] keys, int max = 40)
    {
        var hit = new List<string>();
        foreach (var l in Lines(body))
        {
            if (l.Length < 4) continue;
            foreach (var k in keys)
            {
                if (l.Contains(k, StringComparison.OrdinalIgnoreCase)) { hit.Add(l); break; }
            }
            if (hit.Count >= max) break;
        }
        return hit;
    }

    public static readonly string[] KeysAdd = { "新增", "添加", "支持", "优化", "改进", "提升", "added", "add ", "new ", "improve", "support", "faster" };
    public static readonly string[] KeysFix = { "修复", "解决", "修正", "fixed", "fix ", "fixes", "solve", "resolved" };
    public static readonly string[] KeysRisk = { "已知", "问题", "可能", "崩溃", "闪退", "不稳定", "known", "issue", "bug", "broken", "crash", "workaround", "limitation" };

    /// <summary>拼「完整版本说明」文本（对比窗 / 历史版本详情用）。</summary>
    public static string Render(ReleaseInfo? info, string fallback = "（这一版没有写更新说明）")
    {
        if (info == null) return fallback;
        var sb = new StringBuilder();
        sb.AppendLine(info.Tag + (string.IsNullOrWhiteSpace(info.Title) ? "" : "  " + info.Title));
        if (info.PublishedAt != null) sb.AppendLine("发布 " + info.PublishedAt.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm"));
        sb.AppendLine(new string('-', 46));
        var lines = Lines(info.Body);
        if (lines.Count == 0) sb.AppendLine(fallback);
        foreach (var l in lines) sb.AppendLine(l);
        if (info.Assets.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("附件：");
            foreach (var a in info.Assets.Take(8)) sb.AppendLine("· " + a.Name + "  " + GitHubService.HumanSize(a.Size));
        }
        return sb.ToString();
    }

    /// <summary>更新结束后的报告：优化内容 / 解决的问题 / 可能出现的 BUG。上游没写的段落给一句说明。</summary>
    public static string Report(string layer, string fromTag, ReleaseInfo to)
    {
        var sb = new StringBuilder();
        sb.AppendLine(layer + " 已从 " + (string.IsNullOrWhiteSpace(fromTag) ? "未标注" : fromTag) + " 更新到 " + to.Tag);
        if (to.PublishedAt != null) sb.AppendLine("上游发布于 " + to.PublishedAt.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm"));
        sb.AppendLine();

        void Section(string head, string[] keys, string empty)
        {
            sb.AppendLine("【" + head + "】");
            var hit = Pick(to.Body, keys);
            if (hit.Count == 0) sb.AppendLine(empty);
            else foreach (var l in hit) sb.AppendLine(l);
            sb.AppendLine();
        }

        Section("这一版的优化 / 新增", KeysAdd, "· 上游这版没写优化项");
        Section("这一版解决的问题", KeysFix, "· 上游这版没写修复项");
        Section("可能出现的 BUG / 已知问题", KeysRisk, "· 上游这版没写已知问题（不等于没问题，进游戏先跑一圈看看）");
        sb.AppendLine("【完整说明】");
        foreach (var l in Lines(to.Body).Take(120)) sb.AppendLine(l);
        return sb.ToString();
    }
}

/// <summary>v1.30.0：深色只读文本窗（版本说明 / 更新结果报告都用它）。</summary>
public sealed class TextDialog : Form
{
    private readonly string _title = "";
    private readonly string _subtitle = "";
    private readonly TextBox _box;
    private readonly string _raw = "";
    private string _trState = "";

    public TextDialog(string title, string subtitle, string body, string okText = "知道了")
    {
        _title = title;
        _subtitle = subtitle;
        FormBorderStyle = FormBorderStyle.None;
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(900, 660);
        BackColor = Theme.Bg;
        DoubleBuffered = true;

        // v1.34.0（用户 m35363）：报告里上游写的是英文，照样按本机语言翻一份
        _box = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            BorderStyle = BorderStyle.None,
            BackColor = Theme.Panel,
            ForeColor = Theme.Text,
            Font = Theme.Font(9f),
            Text = body.Replace("\r\n", "\n").Replace("\n", "\r\n")
        };
        _raw = _box.Text;
        var ok = new UiButton { Text = okText, Style = UiButton.Kind.Primary, Height = 42, MinWidth = 130 };
        ok.Click += (_, _) => { DialogResult = DialogResult.OK; Close(); };
        Controls.Add(_box);
        Load += (_, _) => KickTranslate();
        Controls.Add(ok);

        void Place()
        {
            _box.SetBounds(24, 78, Width - 48, Height - 78 - 72);
            ok.SetBounds(Width - 24 - 130, Height - 62, 130, 42);
        }
        Place();
        Resize += (_, _) => Place();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        Theme.Quality(g);
        Theme.DrawText(g, _title, Theme.Font(15f, true), Theme.Text, new RectangleF(24, 18, Width - 48, 30));
        if (_subtitle.Length > 0)
            Theme.DrawText(g, _subtitle + (_trState.Length > 0 ? "   ·   " + _trState : ""),
                Theme.Font(8.6f), _trState.Length > 0 ? Theme.Accent3 : Theme.Dim, new RectangleF(24, 48, Width - 48, 20));
    }

    private async void KickTranslate()
    {
        if (!Translator.Enabled || !Translator.Needs(_raw)) return;
        _trState = I18n.F("正在按本机语言（{0}）翻译…", (Translator.Target));
        Invalidate();
        try
        {
            var local = Translator.Glossary(_raw);
            if (!string.Equals(local, _raw, StringComparison.Ordinal))
            {
                _box.Text = local.Replace("\r\n", "\n").Replace("\n", "\r\n");
                _trState = I18n.F("已按本机语言（{0}）翻译 · 本机词表", (Translator.Target));
            }
            var online = await Translator.TryOnlineAsync(_raw);
            if (IsDisposed || online.Length == 0) return;
            _box.Text = online.Replace("\r\n", "\n").Replace("\n", "\r\n");
            _trState = I18n.F("已按本机语言（{0}）自动翻译 · {1}", (Translator.Target), (Translator.ModeText));
        }
        catch (Exception ex)
        {
            _trState = I18n.T("自动翻译没成功，显示原文：") + ex.Message;
        }
        if (!IsDisposed) Invalidate();
    }
}

/// <summary>
/// v1.30.0：「要不要更新」对比窗 —— 左当前版本、右新版本，两边都是上游写的更新内容 / 已修问题 / 已知问题。
/// 点确认就等于同意「先备份当前版本与设置，再下载覆盖」。
/// </summary>
public sealed class UpdateDiffDialog : Form
{
    private readonly string _layer;
    private readonly ReleaseInfo _target;
    private readonly TextBox _leftBox;
    private readonly TextBox _rightBox;
    private readonly UiButton _lang;
    private readonly string _rawLeft = "";
    private readonly string _rawRight = "";
    private string _trLeft = "";
    private string _trRight = "";
    private string _trState = "";
    private bool _showTranslated = true;

    public UpdateDiffDialog(string layer, string curTag, string curBody, ReleaseInfo target, string backupHint)
    {
        _layer = layer;
        _target = target;
        FormBorderStyle = FormBorderStyle.None;
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(1180, 720);
        BackColor = Theme.Bg;
        DoubleBuffered = true;

        var lh = Head("当前版本  " + (string.IsNullOrWhiteSpace(curTag) ? "未标注" : curTag) + "  ·  本机");
        var rh = Head("新版本  " + target.Tag + "  ·  " + (target.PublishedAt?.ToLocalTime().ToString("yyyy-MM-dd") ?? "未标注日期"));
        // v1.34.0（用户 m35363）：上游说明基本是英文 —— 按本机语言自动翻一份，原文留着随时切回
        _leftBox = Box(string.IsNullOrWhiteSpace(curBody) ? "（本机这个版本没有对应的上传说明）" : curBody);
        _rightBox = Box(MdText.Render(target));
        _rawLeft = _leftBox.Text;
        _rawRight = _rightBox.Text;
        _lang = new UiButton { Text = I18n.T("看原文"), Style = UiButton.Kind.Ghost, Height = 34, MinWidth = 96, Visible = false };
        _lang.Click += (_, _) => { _showTranslated = !_showTranslated; ApplyLang(); };
        var left = _leftBox;
        var right = _rightBox;
        var tip = new Label
        {
            Text = backupHint,
            ForeColor = Theme.Dim,
            BackColor = Theme.Bg,
            Font = Theme.Font(8.6f),
            AutoSize = false,
            TextAlign = ContentAlignment.MiddleLeft
        };
        var go = new UiButton { Text = "备份并更新到 " + target.Tag, Style = UiButton.Kind.Primary, Height = 44, MinWidth = 280 };
        go.Click += (_, _) => { DialogResult = DialogResult.OK; Close(); };
        var no = new UiButton { Text = "先不更新", Style = UiButton.Kind.Ghost, Height = 44, MinWidth = 120 };
        no.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        foreach (var c in new Control[] { lh, rh, left, right, tip, go, no, _lang }) Controls.Add(c);
        void Place()
        {
            int pad = 24, w = (Width - pad * 3) / 2, top = 96;
            lh.SetBounds(pad, 66, w, 22);
            rh.SetBounds(pad * 2 + w, 66, w, 22);
            left.SetBounds(pad, top, w, Height - top - 108);
            right.SetBounds(pad * 2 + w, top, w, Height - top - 108);
            tip.SetBounds(pad, Height - 104, Width - pad * 2 - 440, 44);
            _lang.SetBounds(pad, Height - 62, 110, 34);
            go.SetBounds(Width - pad - go.MinWidth - 130, Height - 62, go.MinWidth, 44);
            no.SetBounds(Width - pad - 120, Height - 62, 120, 44);
        }
        Place();
        Resize += (_, _) => Place();
    }

    private static Label Head(string text) => new()
    {
        Text = text, ForeColor = Theme.Accent3, BackColor = Theme.Bg,
        Font = Theme.Font(9.6f, true), AutoSize = false, TextAlign = ContentAlignment.MiddleLeft
    };

    private static TextBox Box(string text) => new()
    {
        Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BorderStyle = BorderStyle.None,
        BackColor = Theme.Panel, ForeColor = Theme.Text, Font = Theme.Font(8.8f),
        Text = (string.IsNullOrWhiteSpace(text) ? "（没有说明）" : text).Replace("\r\n", "\n").Replace("\n", "\r\n")
    };

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        KickTranslate();
    }

    /// <summary>v1.34.0：窗口先照原样打开，翻译在后台跑，回来再替换成译文（不卡开窗）。</summary>
    private async void KickTranslate()
    {
        Logger.Info("[i18n] 对比窗：语言=" + I18n.Language + " enabled=" + Translator.Enabled
            + " left=" + Translator.Needs(_rawLeft) + " right=" + Translator.Needs(_rawRight));
        if (!Translator.Enabled) return;
        if (!Translator.Needs(_rawLeft) && !Translator.Needs(_rawRight)) return;
        _trState = I18n.F("正在按本机语言（{0}）翻译上游说明…", (Translator.Target));
        Invalidate();
        try
        {
            // 先用本机词表秒出一版，再尝试在线译文替换（限流/不通就停在词表版）
            _trLeft = Translator.Glossary(_rawLeft);
            _trRight = Translator.Glossary(_rawRight);
            Logger.Info("[i18n] 词表结果 left " + _rawLeft.Length + "→" + _trLeft.Length
                + " right " + _rawRight.Length + "→" + _trRight.Length
                + " | " + (_trLeft.Length > 70 ? _trLeft.Substring(0, 70) : _trLeft).Replace("\n", " "));
            _showTranslated = true;
            _lang.Visible = true;
            ApplyLang();
            _trState = I18n.F("已按本机语言（{0}）翻译 · 本机词表 · 正在尝试在线译文…", (Translator.Target));
            Invalidate();
            var l = await Translator.TryOnlineAsync(_rawLeft);
            var r = await Translator.TryOnlineAsync(_rawRight);
            if (IsDisposed) return;
            if (l.Length > 0) _trLeft = l;
            if (r.Length > 0) _trRight = r;
            ApplyLang();
            _trState = I18n.F("已按本机语言（{0}）自动翻译 · {1} · 要看上游原文点左下「看原文」", (Translator.Target), (Translator.ModeText));
        }
        catch (Exception ex)
        {
            _trState = I18n.T("自动翻译没成功，显示上游原文：") + ex.Message;
        }
        if (!IsDisposed) Invalidate();
    }

    private void ApplyLang()
    {
        _leftBox.Text = Norm(_showTranslated && _trLeft.Length > 0 ? _trLeft : _rawLeft);
        _rightBox.Text = Norm(_showTranslated && _trRight.Length > 0 ? _trRight : _rawRight);
        _lang.Text = I18n.T(_showTranslated ? "看原文" : "看译文");
        Invalidate();
    }

    private static string Norm(string s) => (s ?? "").Replace("\r\n", "\n").Replace("\n", "\r\n");

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        Theme.Quality(g);
        Theme.DrawText(g, "更新前对比 · " + AutoBoot.Label(_layer), Theme.Font(15f, true), Theme.Text, new RectangleF(24, 18, Width - 48, 30));
        var sub = _trState.Length > 0
            ? _trState
            : "左边是本机现在的版本说明，右边是要升到的版本 " + _target.Tag + "。确认后先备份当前版本文件与设置，再下载覆盖。";
        Theme.DrawText(g, sub, Theme.Font(8.6f), _trState.Length > 0 ? Theme.Accent3 : Theme.Dim, new RectangleF(24, 44, Width - 48, 20));
    }
}

/// <summary>v1.30.0：通用挑选窗 —— 历史版本（挑 tag）/ 版本还原（挑本机快照）都用它。</summary>
public sealed class PickDialog : Form
{
    public string SelectedKey = "";

    /// <param name="items">每项：(主标题, 副标题, 附带的键)</param>
    public PickDialog(string title, string subtitle, IEnumerable<(string head, string sub, string key)> items,
        string okText = "确定", bool allowDelete = false)
    {
        FormBorderStyle = FormBorderStyle.None;
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(980, 620);
        BackColor = Theme.Bg;
        DoubleBuffered = true;
        _title = title;
        _subtitle = subtitle;

        _list = new ListBox
        {
            BackColor = Theme.Panel,
            ForeColor = Theme.Text,
            BorderStyle = BorderStyle.None,
            Font = Theme.Font(9f),
            DrawMode = DrawMode.OwnerDrawFixed,
            ItemHeight = 46,
            IntegralHeight = false
        };
        foreach (var it in items) _list.Items.Add(it);
        _list.DrawItem += (_, e) =>
        {
            if (e.Index < 0 || e.Index >= _list.Items.Count) return;
            var it = ((string head, string sub, string key))_list.Items[e.Index];
            bool sel = (e.State & DrawItemState.Selected) != 0;
            using (var bg = new SolidBrush(sel ? Color.FromArgb(60, Theme.Accent) : Theme.Panel))
                e.Graphics.FillRectangle(bg, e.Bounds);
            Theme.Quality(e.Graphics);
            Theme.DrawText(e.Graphics, it.head, Theme.Font(9.4f, true), sel ? Theme.Accent3 : Theme.Text,
                new RectangleF(e.Bounds.X + 12, e.Bounds.Y + 5, e.Bounds.Width - 24, 20));
            Theme.DrawText(e.Graphics, it.sub, Theme.Font(8.2f), Theme.Dim,
                new RectangleF(e.Bounds.X + 12, e.Bounds.Y + 25, e.Bounds.Width - 24, 18));
        };
        _list.DoubleClick += (_, _) => Accept();

        var ok = new UiButton { Text = okText, Style = UiButton.Kind.Primary, Height = 42, MinWidth = 150 };
        ok.Click += (_, _) => Accept();
        var cancel = new UiButton { Text = "取消", Style = UiButton.Kind.Ghost, Height = 42, MinWidth = 110 };
        cancel.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        Controls.Add(_list);
        Controls.Add(ok);
        Controls.Add(cancel);
        if (allowDelete)
        {
            _del = new UiButton { Text = "删除这份备份", Style = UiButton.Kind.Danger, Height = 42, MinWidth = 150 };
            _del.Click += (_, _) =>
            {
                if (_list.SelectedIndex < 0) return;
                var it = ((string head, string sub, string key))_list.Items[_list.SelectedIndex];
                if (MessageBox.Show(LeiMeng.Core.I18n.T("删掉这份备份？\n\n") + it.head, LeiMeng.Core.I18n.T("删除备份"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
                var (okd, msg) = LayerBackup.Delete(it.key);
                MessageBox.Show(msg, LeiMeng.Core.I18n.T("删除备份"), MessageBoxButtons.OK, okd ? MessageBoxIcon.Information : MessageBoxIcon.Error);
                if (okd) _list.Items.RemoveAt(_list.SelectedIndex);
            };
            Controls.Add(_del);
        }

        void Place()
        {
            int pad = 22;
            _list.SetBounds(pad, 96, Width - pad * 2, Height - 96 - 74);
            int bx = Width - pad;
            cancel.SetBounds(bx - 110, Height - 60, 110, 42);
            bx -= 110 + 8;
            ok.SetBounds(bx - ok.MinWidth, Height - 60, ok.MinWidth, 42);
            if (_del != null) _del.SetBounds(pad, Height - 60, 150, 42);
        }
        Place();
        Resize += (_, _) => Place();
    }

    private readonly string _title;
    private readonly string _subtitle;
    private readonly ListBox _list;
    private readonly UiButton? _del;

    private void Accept()
    {
        if (_list.SelectedIndex < 0) { MessageBox.Show(LeiMeng.Core.I18n.T("先选一项"), _title, MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
        var it = ((string head, string sub, string key))_list.Items[_list.SelectedIndex];
        SelectedKey = it.key;
        DialogResult = DialogResult.OK;
        Close();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        Theme.Quality(g);
        Theme.DrawText(g, _title, Theme.Font(15f, true), Theme.Text, new RectangleF(22, 16, Width - 44, 30));
        Theme.DrawText(g, _subtitle, Theme.Font(8.6f), Theme.Dim, new RectangleF(22, 48, Width - 44, 20));
        Theme.DrawText(g, "双击也能确定", Theme.Font(8f), Theme.Mute, new RectangleF(22, 68, Width - 44, 18));
    }
}
