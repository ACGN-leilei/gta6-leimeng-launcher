using System.Diagnostics;
using LeiMeng.Controls;
using LeiMeng.Core;

namespace LeiMeng.Pages;

/// <summary>
/// v1.31.0：自定义层的设置页 —— 按这一层自己配置文件里的 key = value 自动生成，跟 larp / Darner 那几页一样是「开关 + 下拉 + 输入框」。
/// bool → 开关；有 Values: 提示的 → 下拉；其余 → 输入框。改完点「保存参数」原地写回配置文件（不动注释与其它行）。
/// </summary>
public sealed class CustomLayerPage : PageBase
{
    private readonly CustomLayer _layer;
    private readonly List<(LayerField f, Control c)> _rows = new();
    private readonly UiButton _launch, _save, _openDir, _rescan;
    private int _rowsTop;

    public CustomLayerPage(MainForm host, CustomLayer layer) : base(host)
    {
        _layer = layer;
        Title = layer.Name;
        Subtitle = LeiMeng.Core.I18n.F("自定义层 · {0} · 设置项由这层自己的配置文件生成", (layer.Repo.Length > 0 ? layer.Repo : LeiMeng.Core.I18n.T("无发布源")));

        _launch = new UiButton { Text = LeiMeng.Core.I18n.F("启动 {0}", (layer.Name)), Style = UiButton.Kind.Primary, IconKind = "play", Height = 44, MinWidth = 150 };
        _launch.Click += (_, _) => Launch();
        _save = new UiButton { Text = "保存参数", Style = UiButton.Kind.Ghost, IconKind = "check", Height = 44 };
        _save.Click += (_, _) => SaveAll();
        _openDir = new UiButton { Text = "程序目录", Style = UiButton.Kind.Ghost, IconKind = "folder", Height = 44 };
        _openDir.Click += (_, _) => LauncherActions.OpenFolder(_layer.InstallDir);
        _rescan = new UiButton { Text = "重新读取设置", Style = UiButton.Kind.Ghost, IconKind = "refresh", Height = 44 };
        _rescan.Click += (_, _) => Rescan();
        foreach (var b in new[] { _launch, _save, _openDir, _rescan }) Controls.Add(b);

        BuildRows();
    }

    private void BuildRows()
    {
        foreach (var (_, c) in _rows) { Controls.Remove(c); c.Dispose(); }
        _rows.Clear();

        foreach (var f in _layer.Fields)
        {
            Control c;
            if (f.Kind == "bool")
            {
                var t = new ToggleSwitch();
                t.Checked = f.Value is "1" or "true" or "on" or "yes";
                c = t;
            }
            else if (f.Kind == "enum" && f.Options.Count > 0)
            {
                var cf = new ComboField { Label = "" };
                cf.SetItems(f.Options);
                cf.Value = f.Value;
                c = cf;
            }
            else
            {
                var tb = new UiTextBox { Height = 36 };
                tb.Text = f.Value;
                c = tb;
            }
            Controls.Add(c);
            _rows.Add((f, c));
        }
        LayoutContent();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        LayoutContent();
    }

    private void LayoutContent()
    {
        if (Width < 500) return;
        int colW = Math.Max(260, (ContentWidth - 30) / 2);
        int x0 = Pad, x1 = Pad + colW + 30;
        _rowsTop = ContentTop + 40;
        const int rowH = 48;
        int half = Math.Max(1, (_rows.Count + 1) / 2);
        for (int i = 0; i < _rows.Count; i++)
        {
            bool left = i < half;
            int x = left ? x0 : x1;
            int y = _rowsTop + (left ? i : i - half) * rowH;
            var c = _rows[i].c;
            if (c is ToggleSwitch)
                c.SetBounds(x + 156, y + 6, 46, 24);
            else
                c.SetBounds(x + 156, y, colW - 156, c is ComboField ? 50 : 36);
        }
        int by = _rowsTop + half * rowH + 10;
        int bx = Pad;
        foreach (var b in new[] { _launch, _save, _openDir, _rescan })
        {
            b.SyncWidth();
            b.SetBounds(bx, by, b.Width, 44);
            bx += b.Width + 10;
        }
    }

    public override void OnShown() => LayoutContent();

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        Theme.Quality(g);

        if (_layer.Fields.Count == 0)
        {
            Theme.DrawText(g, "这一层没找到可改的配置文件（扫过 *.ini / *.toml / *.cfg / *.json）", Theme.Font(9f), Theme.Mute,
                new RectangleF(Pad, ContentTop + 40, ContentWidth, 22));
        }

        int colW = Math.Max(260, (ContentWidth - 30) / 2);
        int half = Math.Max(1, (_rows.Count + 1) / 2);
        const int rowH = 48;
        for (int i = 0; i < _rows.Count; i++)
        {
            bool left = i < half;
            int x = left ? Pad : Pad + colW + 30;
            int y = _rowsTop + (left ? i : i - half) * rowH;
            var f = _rows[i].f;
            Theme.DrawText(g, f.Label, Theme.Font(8.8f), Theme.Dim, new RectangleF(x, y + 10, 150, 20));
        }

        Theme.DrawText(g, "配置文件：" + (_layer.Fields.Count > 0 ? _layer.Fields[0].File : "—"), Theme.Font(7.8f), Theme.Mute,
            new RectangleF(Pad, Height - 30, ContentWidth, 18));
    }

    private static string BoolToken(string original, bool on)
    {
        var o = original.Trim().ToLowerInvariant();
        if (o is "1" or "0") return on ? "1" : "0";
        if (o is "true" or "false") return on ? "true" : "false";
        if (o is "yes" or "no") return on ? "yes" : "no";
        return on ? "on" : "off";
    }

    private void SaveAll()
    {
        int ok = 0, fail = 0;
        foreach (var (f, c) in _rows)
        {
            string v = f.Kind switch
            {
                "bool" => BoolToken(f.Value, c is ToggleSwitch { Checked: true }),
                "enum" => c is ComboField cf ? cf.Value : f.Value,
                _ => c.Text
            };
            if (v == f.Value) { ok++; continue; }
            if (LayerStore.WriteValue(f, v)) ok++; else fail++;
        }
        LayerStore.Add(_layer);
        var msg = fail == 0
            ? LeiMeng.Core.I18n.F("[{0}] 参数已保存：{1} 项", (_layer.Name), (ok))
            : LeiMeng.Core.I18n.F("[{0}] 保存完成：{1} 项成功、{2} 项失败", (_layer.Name), (ok), (fail));
        if (fail == 0) Logger.Ok(msg); else Logger.Warn(msg);
        Host.SetStatus(msg);
    }

    private void Rescan()
    {
        LayerStore.RefreshFields(_layer);
        BuildRows();
        Invalidate();
        Logger.Info($"[{_layer.Name}] 已重新读取设置：{_layer.Fields.Count} 项");
    }

    private void Launch()
    {
        var exe = _layer.ExePath;
        // v1.31.2：源码层（lea 这类）没有 exe，靠根目录的 .cmd / .bat 脚本启动
        var script = _layer.LaunchScriptPath;
        var target = File.Exists(exe) ? exe : (script.Length > 0 && File.Exists(script) ? script : "");
        if (target.Length == 0)
        {
            Logger.Error($"[{_layer.Name}] 找不到可执行文件或启动脚本：{exe}");
            Host.SetStatus(LeiMeng.Core.I18n.F("{0} 找不到可执行文件（也没找到启动脚本）", (_layer.Name)));
            return;
        }
        try
        {
            Process.Start(new ProcessStartInfo { FileName = target, WorkingDirectory = _layer.InstallDir, UseShellExecute = true });
            Logger.Ok($"[{_layer.Name}] 已启动：{target}");
            Host.SetStatus(LeiMeng.Core.I18n.F("{0} 已启动", (_layer.Name)));
        }
        catch (Exception ex)
        {
            Logger.Error($"[{_layer.Name}] 启动失败：{ex.Message}");
            Host.SetStatus(LeiMeng.Core.I18n.T("启动失败：") + ex.Message);
        }
    }
}
