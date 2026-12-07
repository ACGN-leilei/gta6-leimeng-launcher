using System.Drawing.Drawing2D;
using LeiMeng.Controls;
using LeiMeng.Core;

namespace LeiMeng.Pages;

/// <summary>关于启动器：游戏本体版本 + 兼容层名单 + 启动器名单 + 启动器自身版本。</summary>
public sealed class AboutPage : PageBase
{
    private string _selfState = "启动器 · 当前 v" + "1.0.0";
    // v1.32.0：界面语言下拉（跟随系统 / 中文 / English），写进配置后重启生效
    private readonly UiCombo _lang = new();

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

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        LayoutContent();
    }

    private void LayoutContent()
    {
        // v1.32.0：语言下拉摆在大标题右侧（其余页面这一带是空出来的）
        _lang.SetBounds(Width - Pad - 196, ContentTop - 82, 196, 32);
    }

    public override void OnShown()
    {
        LayoutContent();
        _lang.Value = LangLabel(Host.Config.UiLanguage);
        _selfState = I18n.T("启动器 · 当前 v") + AppPaths.LauncherVersion + I18n.T(" · 全部功能离线可用");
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
                "darner" => LauncherActions.DarnerExe(cfg),
                "foxhound" => Path.Combine(cfg.FoxhoundDir, "Foxhound.exe"),
                "revictory" => LauncherActions.RevictoryExe(cfg),
                _ => LayerStore.Find(mode)?.ExePath ?? ""
            };
            string repo = mode switch
            {
                "larp" => "gamingwithhomie/larp",
                "darner" => "tyr0nsur/Darner",
                "foxhound" => "readmet3xt-lab/foxhound",
                "revictory" => "ReTerryDavis/ReVIctory",
                _ => LayerStore.Find(mode)?.Repo ?? ""
            };
            bool probe = mode is "larp" or "darner" or "revictory";
            var layerVer = string.IsNullOrWhiteSpace(exe) ? "未标注" : ComponentVersions.LocalTag(name, exe, probe);
            layers.Add((name, repo, layerVer, exe));
        }
        foreach (var (name, repo, verText, exe) in layers)
        {
            if (y > Height - 140) break;   // v1.31.0：层多了放不下就截断，别压到底部那条
            var r = new RectangleF(Pad, y, Width - Pad * 2, 56);
            Theme.FillRound(g, r, 12, Color.FromArgb(120, Theme.Panel));
            bool ok = File.Exists(exe);
            Theme.DrawText(g, name, Theme.Font(9.5f, true), Theme.Text, new RectangleF(r.X + 16, r.Y + 8, 160, 20));
            Theme.DrawText(g, repo, Theme.Font(8f), Theme.Mute, new RectangleF(r.X + 16, r.Y + 30, 260, 16));
            Theme.DrawText(g, verText, Theme.Font(8.5f), Theme.Dim, new RectangleF(r.X + 300, r.Y + 18, 200, 20));
            Theme.DrawText(g, ok ? "已安装" : "未安装", Theme.Font(9f, true), ok ? Theme.Ok : Theme.Warn,
                new RectangleF(r.X + r.Width - 110, r.Y + 18, 90, 20), StringAlignment.Far);
            y += 62;
        }

        // v1.32.0：界面语言标签（下拉本身是原生控件，挂在上面）
        Theme.DrawText(g, "界面语言", Theme.Font(8.5f), Theme.Dim,
            new RectangleF(Width - Pad - 344, ContentTop - 82, 138, 32));

        // 底部：启动器自身
        var bar = new RectangleF(Pad, Height - 56, Width - Pad * 2, 40);
        Theme.FillRound(g, bar, 12, Color.FromArgb(120, Theme.Panel));
        Theme.DrawText(g, _selfState, Theme.Font(8.5f), Theme.Dim,
            new RectangleF(bar.X + 16, bar.Y + 2, bar.Width - 32, 18), StringAlignment.Near, StringAlignment.Near);
        Theme.DrawText(g, "GTA6 蕾萌启动器 · " + Host.Config.SelfRepo, Theme.Font(7.8f), Theme.Mute,
            new RectangleF(bar.X + 16, bar.Y + 21, bar.Width - 32, 16), StringAlignment.Near, StringAlignment.Near);
    }
}
