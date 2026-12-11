using LeiMeng;
using LeiMeng.Core;

namespace LeiMeng;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        UiSound.Init();

        // v1.33.6：界面异常要让人看见。以前只写日志，玩家看到的是「点了没反应」。
        bool alerted = false;
        void ShowOnce(Exception ex)
        {
            if (alerted) return;
            alerted = true;
            try
            {
                MessageBox.Show(
                    LeiMeng.Core.I18n.T("这一步出错了，已经写进日志：") + AppPaths.LogFile + Environment.NewLine + Environment.NewLine + ex.Message,
                    LeiMeng.Core.I18n.T("GTA6 蕾萌启动器 · 出错"),
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch { }
        }
        Application.ThreadException += (_, e) =>
        {
            Logger.Error(LeiMeng.Core.I18n.T("界面异常：") + e.Exception);
            ShowOnce(e.Exception);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            Logger.Error(LeiMeng.Core.I18n.T("未处理异常：") + e.ExceptionObject);
            if (e.ExceptionObject is Exception ux) ShowOnce(ux);
        };

        int startPage = -1;
        bool builder = false;
        bool rpfKeys = false;
        bool texture = false;
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i].Equals("--builder", StringComparison.OrdinalIgnoreCase) || args[i].Equals("--rpf", StringComparison.OrdinalIgnoreCase)) builder = true;
            if (args[i].Equals("--rpfkeys", StringComparison.OrdinalIgnoreCase)) rpfKeys = true;
            if (args[i].Equals("--texture", StringComparison.OrdinalIgnoreCase)) texture = true;
            if (args[i].Equals("--page", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                int.TryParse(args[i + 1], out startPage);
        }

        try
        {
            // v1.32.1：语言要在任何窗体之前定好（贴图工具 / RPF 工具也走这里）
            var bootCfg = AppConfig.Load();
            I18n.Init(bootCfg.UiLanguage);
            GitHubService.Token = bootCfg.GitHubToken;
            GitHubService.DownloadMirror = bootCfg.GitHubMirror;   // v1.33.5：直连太慢时自动换镜像下载
            ModPack.Ensure();
            _ = Task.Run(OfflinePack.Ensure);   // v1.33.5：forge9 / victory.exe / Kerosene / Menyoo 的离线包，后台释放   // v1.33.4：内置修改器的两支 DLL 嵌在 exe 里，开机补到 plugins\mod-sdk   // v1.33.2：填了 Token 就不会被 GitHub 每小时 60 次的匿名额度卡住
            if (args.Length >= 3 && args[0].Equals("--pick-asset", StringComparison.OrdinalIgnoreCase))
            {
                // v1.33.10：打印「同一个 tag 里会取哪个包」，与界面按钮共用 ContainerPage.PickAsset。
                var repo = args[1];
                var tag = args[2];
                var (relList, relErr) = GitHubService.GetReleasesAsync(repo, 40).GetAwaiter().GetResult();
                var rel = relList?.FirstOrDefault(r => string.Equals(r.Tag, tag, StringComparison.OrdinalIgnoreCase));
                if (rel == null)
                {
                    Console.WriteLine("没找到 tag " + tag + " · " + relErr);
                    Environment.ExitCode = 1;
                    return;
                }
                var cliTab = new Pages.TabDef
                {
                    Name = "larp(cli)", Repo = repo,
                    AssetFilter = Pages.ContainerPage.LarpWindowsAsset,
                    LocalExe = () => LauncherActions.LarpExe(bootCfg)
                };
                var pick = Pages.ContainerPage.PickAsset(cliTab, rel, out int pickHits, out string pickWhy);
                Console.WriteLine("tag=" + tag + " · 过过滤=" + pickHits + " · " + pickWhy);
                Console.WriteLine("选中=" + (pick?.Name ?? "(无)"));
                // WinExe 没有控制台，Console.Out 是 Null：也写一份到 logs\launcher.log，命令行验证才看得到。
                Logger.Info("--pick-asset " + tag + " · 过过滤=" + pickHits + " · " + pickWhy + " · 选中=" + (pick?.Name ?? "(无)"));
                Environment.ExitCode = pick == null ? 1 : 0;
                return;
            }
            if (args.Length > 0 && args[0].Equals("--ttpfswap", StringComparison.OrdinalIgnoreCase) && args.Length >= 5)
            {
                var rr = Core.TtpFSwap.Replace(args[1], int.Parse(args[2]), args[3], args[4]);
                Console.WriteLine(rr.message);
                Environment.ExitCode = rr.ok ? 0 : 1;
                return;
            }
            if (args.Length >= 4 && args[0].Equals("--ttpfbatch", StringComparison.OrdinalIgnoreCase))
            {
                // v1.26.0：批量换一个库里的多个槽。manifest 每行 "index<TAB>png"（# 开头是注释）
                var list = new List<(int, string)>();
                foreach (var line in File.ReadAllLines(args[2]))
                {
                    var t = line.Trim();
                    if (t.Length == 0 || t.StartsWith("#")) continue;
                    var sp = t.Split('\t');
                    if (sp.Length < 2) continue;
                    if (!int.TryParse(sp[0].Trim(), out int idx)) continue;
                    list.Add((idx, sp[1].Trim()));
                }
                var rb = Core.TtpFSwap.ReplaceMany(args[1], list, args[3]);
                Console.WriteLine(rb.message);
                Environment.ExitCode = rb.ok ? 0 : 1;
                return;
            }
            if (rpfKeys)
            {
                var rr = RpfKeys.Ensure(true);
                Logger.Info("[RPF] " + rr.message);
                Console.WriteLine(rr.message);
                Environment.ExitCode = rr.ok ? 0 : 1;
                return;
            }
            if (texture)
            {
                // v1.8.0：贴图替换工具（*.ttpf 纹理库直写）
                using var tdlg = new Pages.TextureSwapDialog();
                Application.Run(tdlg);
                return;
            }
            if (builder)
            {
                // v1.7.8：「模组制作工具」换成 RPF 打包工具
                using var dlg = new Pages.RpfToolDialog();
                Application.Run(dlg);
                return;
            }
            Application.Run(new MainForm(startPage));
            // v1.32.1：退出时把这一轮没翻到的中文写进 lang-missing.txt，下一版照着补词典
            I18n.DumpMissing();
        }
        catch (Exception ex)
        {
            Logger.Error(LeiMeng.Core.I18n.T("启动失败：") + ex);
            MessageBox.Show(ex.ToString(), "GTA6 蕾萌启动器 · 启动失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
