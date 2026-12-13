using System.Diagnostics;

namespace LeiMeng.Core;

/// <summary>
/// v1.7.2：把 gta6-mod-sdk 宿主 + 雷萌桥 + Cheat Menu 部署到兼容层的 mods 目录。
/// v1.7.5：不再向任何游戏进程注入 DLL。实测 Foxhound / ReVIctory 的 victory.exe 一旦加载
/// mod-sdk 宿主，D3D12 设备会在首帧被移除（0x887A0004 device removed），游戏直接闪退；
/// victory.exe 自己会扫描 %LOCALAPPDATA%\victory\mods，那个目录里放宿主同样会闪退。
/// 所以宿主只部署到 Darner 的 mods 目录（Darner 原生加载，F5 菜单可用），
/// Foxhound 层保持干净：画面正常、不闪退。
/// </summary>
public static class ModInjector
{
    private static int _busy;

    /// <summary>随启动器分发的 mod-sdk 目录。</summary>
    /// v1.33.4：这些 DLL 现在嵌在 exe 里，取路径前先补一次（开源版玩家机器上原来是空的）。
    public static string PackDir { get { ModPack.Ensure(); return ModPack.Dir; } }

    public static string HostDll => Path.Combine(PackDir, "gta6-mod-sdk.dll");

    /// <summary>
    /// v1.8.7：启动器启动 Darner 时会设 DARNER_HOME，而 Darner 的 home() 优先用它 ——
    /// 这时 load_mods() 读 %DARNER_HOME%\mods，不是 %LOCALAPPDATA%\darner\mods。
    /// 所以两个目录都要部署：手工启动（没设 DARNER_HOME）与启动器启动都能加载。
    /// </summary>
    public static string DarnerHome { get; set; } = AppPaths.FallbackDir(@"E:\Darner-Data", "Darner-Data");

    public static void Configure(string darnerHome)
    {
        if (!string.IsNullOrWhiteSpace(darnerHome)) DarnerHome = darnerHome;
    }

    /// <summary>Darner 的 mods 根目录（宿主默认在这里找 mod）。</summary>
    public static string ModsRoot => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "darner", "mods");

    /// <summary>启动器启动 Darner 时的 mods 根目录（DARNER_HOME 下）。</summary>
    public static string DataModsRoot => Path.Combine(DarnerHome, "mods");

    public static string ModSubDir => Path.Combine(ModsRoot, "gta6-mod-sdk");

    /// <summary>所有要部署的 mods 根目录（去重，主目录排最前）。</summary>
    public static List<string> Roots()
    {
        var list = new List<string>();
        foreach (var r in new[] { ModsRoot, DataModsRoot })
        {
            if (string.IsNullOrWhiteSpace(r)) continue;
            var full = r.TrimEnd('\\');
            if (!list.Any(x => string.Equals(x, full, StringComparison.OrdinalIgnoreCase))) list.Add(full);
        }
        return list;
    }

    /// <summary>Foxhound / ReVIctory 的 mods 目录：这里放宿主会让游戏闪退，必须保持干净。</summary>
    public static string VictoryMods => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "victory", "mods");

    public static bool Available { get { ModPack.Ensure(); return File.Exists(HostDll); } }

    /// <summary>mods 目录里宿主的实际位置。注意 %LOCALAPPDATA%\victory 是 %LOCALAPPDATA%\darner 的 junction，
    /// 两个路径指向同一份文件 —— 所以「Foxhound 层」与「Darner 层」共享同一个 mods 目录。</summary>
    public static string HostInMods => Path.Combine(ModsRoot, "gta6-mod-sdk.dll");

    private static string HostOffPath => HostInMods + ".off";

    private static string SubOffDir => ModSubDir + ".off";

    /// <summary>
    /// v1.8.6：外部窗口模式标记。宿主读到它就不 hook D3D12/DXGI，菜单画在自己开的小窗口里
    /// （宿主原话 "External window mode: no D3D12/DXGI hooks; the menu is drawn in a window of its own"）。
    /// 这是唯一能在 Foxhound / ReVIctory 层跑菜单又不触发设备移除（0x887A0004）的办法。
    /// </summary>
    public static string ExternalFlag => Path.Combine(ModSubDir, "external-window.txt");

    public static bool ExternalWindowOn => File.Exists(ExternalFlag);

    public static void SetExternalWindow(bool on)
    {
        try
        {
            Directory.CreateDirectory(ModSubDir);
            if (on)
            {
                if (!File.Exists(ExternalFlag)) File.WriteAllText(ExternalFlag, "external-window\r\n1\r\n");
            }
            else if (File.Exists(ExternalFlag))
            {
                File.Delete(ExternalFlag);
            }
        }
        catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("[插件] 外部窗口模式切换失败：") + ex.Message); }
    }

        /// <summary>
    /// v1.8.7：把 plugins\mod-sdk 里的宿主与 mod 复制到**每个** Darner mods 目录。
    /// 宿主读 <root>\gta6-mod-sdk.dll，mod 必须放在 <root>\gta6-mod-sdk\ 子目录里（官方 README 结构），
    /// 只放根目录会报 "No mods found"。
    /// </summary>
    public static bool Deploy(bool externalWindow = false)
    {
        if (!Available) return false;
        bool any = false;
        foreach (var root in Roots())
        {
            var sub = Path.Combine(root, "gta6-mod-sdk");
            try
            {
                Directory.CreateDirectory(root);
                Directory.CreateDirectory(sub);
                File.Copy(HostDll, Path.Combine(root, "gta6-mod-sdk.dll"), true);
                foreach (var dll in Directory.GetFiles(PackDir, "*.dll"))
                {
                    var name = Path.GetFileName(dll);
                    if (string.Equals(name, "gta6-mod-sdk.dll", StringComparison.OrdinalIgnoreCase)) continue;
                    File.Copy(dll, Path.Combine(sub, name), true);
                }
                any = true;
                Logger.Info(LeiMeng.Core.I18n.T("[插件] 内置菜单已部署到 ") + root + LeiMeng.Core.I18n.T("（宿主 gta6-mod-sdk.dll + gta6-mod-sdk\\ 子目录里的 mod）"));
            }
            catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("[插件] 部署到 ") + root + LeiMeng.Core.I18n.T(" 失败：") + ex.Message); }
        }
        // v1.8.6：外部窗口模式由调用方按层决定 —— Foxhound / ReVIctory 层必须开（否则设备移除闪退），
        // Darner 层关掉（原生 overlay 更自然）。
        SetExternalWindow(externalWindow);
        if (externalWindow)
            Logger.Info(LeiMeng.Core.I18n.T("[插件] 外部窗口模式已开启：宿主不 hook D3D12，菜单画在独立窗口里（F5 显示/隐藏）"));
        else
            Logger.Info(LeiMeng.Core.I18n.T("[插件] 使用原生 overlay（D3D12 hook），只适合 Darner 层"));
        return any;
    }

    /// <summary>v1.28.7：larp 有自己的 mods\ DLL/ASI 加载器（上游 README「Built-in mods\ DLL/ASI Loader +
    /// Z-ROX Controller Hold (LARP_TRAINER=1)」），把宿主演进 &lt;larp&gt;\mods\ 就能在 larp 层按 F5 呼出菜单。
    /// 实测：宿主 + 雷萌桥放进去后 larp 正常进世界（31 fps / 7498 draws），F5 弹出 26 行中文菜单，
    /// 切一项会写 E:\GTA6LeiMengLauncher\trainer.json（vehgod false→true 已验证），与启动器修改器页同一份开关。
    /// 注意这不是注入 —— 注入（CreateRemoteThread）在 larp 上必 0x887A0004 闪退，走它的 loader 才没事。</summary>
    public static string LarpModsRoot(string larpDir) => Path.Combine(larpDir, "mods");

    /// <summary>v1.33.8（用户 m34848）：externalWindow = 宿主不 hook D3D12/DXGI，菜单画在自己的窗口里。
    /// Vodka 层必须开 —— 实测原生 overlay 一加载就 0x887A0005 / 0x887A002B 设备移除闪退。</summary>
    public static (bool ok, string message) DeployToLarp(string larpDir, bool externalWindow = false)
    {
        if (string.IsNullOrWhiteSpace(larpDir)) return (false, LeiMeng.Core.I18n.T("larp 目录没填，装不了修改器"));
        if (!File.Exists(HostDll)) return (false, LeiMeng.Core.I18n.T("缺 ") + HostDll + LeiMeng.Core.I18n.T("，内置菜单装不上"));
        try
        {
            var root = LarpModsRoot(larpDir);
            var sub = Path.Combine(root, "gta6-mod-sdk");
            Directory.CreateDirectory(root);
            Directory.CreateDirectory(sub);
            File.Copy(HostDll, Path.Combine(root, "gta6-mod-sdk.dll"), true);
            int n = 0;
            foreach (var dll in Directory.GetFiles(PackDir, "*.dll"))
            {
                var name = Path.GetFileName(dll);
                if (string.Equals(name, "gta6-mod-sdk.dll", StringComparison.OrdinalIgnoreCase)) continue;
                File.Copy(dll, Path.Combine(sub, name), true); n++;
            }
            // v1.33.8（用户 m34848）：这个标记决定宿主 hook 不 hook D3D12。Vodka 层写它，Larp 层删它。
            var flag = Path.Combine(sub, "external-window.txt");
            try
            {
                if (externalWindow) File.WriteAllText(flag, "external-window\r\n1\r\n");
                else if (File.Exists(flag)) File.Delete(flag);
            }
            catch (Exception ex) { return (false, LeiMeng.Core.I18n.T("写 external-window.txt 失败：") + ex.Message); }
            return (true, LeiMeng.Core.I18n.T("已把蕾萌修改器装进 ") + root + "（宿主 + " + n + LeiMeng.Core.I18n.T(" 个 mod") +
                          LeiMeng.Core.I18n.T(externalWindow ? "，外部窗口模式：菜单在独立小窗里" : "，原生 overlay") +
                          LeiMeng.Core.I18n.T("）· 游戏内按 F3 呼出"));
        }
        catch (Exception ex) { return (false, LeiMeng.Core.I18n.T("装到 larp mods 失败：") + ex.Message); }
    }

    public static (bool ok, string message) RemoveFromLarp(string larpDir)
    {
        var root = LarpModsRoot(larpDir);
        var host = Path.Combine(root, "gta6-mod-sdk.dll");
        var sub = Path.Combine(root, "gta6-mod-sdk");
        // v1.33.2-hotfix7：.off 残留也算「还有」，不然删干净了又被当成没装
        if (!File.Exists(host) && !Directory.Exists(sub) && !File.Exists(host + ".off") && !Directory.Exists(sub + ".off"))
            return (true, LeiMeng.Core.I18n.T("larp mods 里本来就没有蕾萌修改器"));
        try
        {
            if (File.Exists(host)) File.Delete(host);
            if (Directory.Exists(sub)) Directory.Delete(sub, true);
            if (File.Exists(host + ".off")) File.Delete(host + ".off");
            if (Directory.Exists(sub + ".off")) Directory.Delete(sub + ".off", true);
            return (true, LeiMeng.Core.I18n.T("已从 larp mods 移除蕾萌修改器（游戏内不再有 F5 菜单）"));
        }
        catch (Exception ex)
        {
            // 游戏还开着时 DLL 被映射住删不掉 —— 退一步改名成 .off，larp 的 loader 只认 .dll
            try
            {
                if (File.Exists(host))
                {
                    if (File.Exists(host + ".off")) File.Delete(host + ".off");
                    File.Move(host, host + ".off");
                }
                if (Directory.Exists(sub))
                {
                    if (Directory.Exists(sub + ".off")) Directory.Delete(sub + ".off", true);
                    Directory.Move(sub, sub + ".off");
                }
                return (true, LeiMeng.Core.I18n.T("larp 还占着文件，已改名成 .off 暂存（下次启动不会被加载）"));
            }
            catch { return (false, LeiMeng.Core.I18n.T("移除失败（文件被占用）· 关掉 larp 再点一次：") + ex.Message); }
        }
    }

    /// <summary>
    /// v1.7.6：Foxhound / ReVIctory 层启动前调用 —— 把宿主与 mod 子目录改成 *.off。
    /// 实测：victory.exe 会自己扫描 mods 目录加载 DLL，一旦加载宿主，D3D12 设备首帧就被移除
    /// （0x887A0004 device removed / 0x887A002B），游戏闪退；改名成 .off 后同参数跑 60 秒无错误。
    /// </summary>
    public static void DisarmForFoxhound(string layer)
    {
        int moved = 0;
        foreach (var root in Roots())
        {
            var host = Path.Combine(root, "gta6-mod-sdk.dll");
            var sub = Path.Combine(root, "gta6-mod-sdk");
            try
            {
                if (File.Exists(host))
                {
                    if (File.Exists(host + ".off")) File.Delete(host + ".off");
                    File.Move(host, host + ".off");
                    moved++;
                }
                if (Directory.Exists(sub))
                {
                    if (Directory.Exists(sub + ".off")) Directory.Delete(sub + ".off", true);
                    Directory.Move(sub, sub + ".off");
                    moved++;
                }
            }
            catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("[插件] 暂存 ") + root + LeiMeng.Core.I18n.T(" 失败：") + ex.Message); }
        }
        if (moved > 0)
            Logger.Info(LeiMeng.Core.I18n.T("[插件] ") + layer + LeiMeng.Core.I18n.T("不加载内置菜单：gta6-mod-sdk 已暂存为 .off（加载它会让 D3D12 设备移除、游戏闪退）"));
    }

    /// <summary>v1.7.6：Darner 层启动前调用 —— 把 *.off 恢复成正常文件名，让 Darner 加载内置菜单（F5）。</summary>
    public static void ArmForDarner()
    {
        foreach (var root in Roots())
        {
            var host = Path.Combine(root, "gta6-mod-sdk.dll");
            var sub = Path.Combine(root, "gta6-mod-sdk");
            try
            {
                if (File.Exists(host + ".off"))
                {
                    if (File.Exists(host)) File.Delete(host);
                    File.Move(host + ".off", host);
                }
                if (Directory.Exists(sub + ".off"))
                {
                    if (Directory.Exists(sub)) Directory.Delete(sub, true);
                    Directory.Move(sub + ".off", sub);
                }
            }
            catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("[插件] 恢复 ") + root + LeiMeng.Core.I18n.T(" 失败：") + ex.Message); }
        }
        Deploy();
        Logger.Info(LeiMeng.Core.I18n.T("[插件] Darner 层已启用内置菜单（mods\\gta6-mod-sdk.dll + mods\\gta6-mod-sdk\\*.dll）· 游戏内按 F5 呼出"));
    }

    /// <summary>
    /// v1.7.5：不再注入。Foxhound 层加载宿主会让 D3D12 设备被移除（游戏闪退），
    /// Darner 层本来就会自己从 mods 目录加载，所以这里只做清理与说明。
    /// </summary>
    public static bool TryInjectNow(Process proc)
    {
        DisarmForFoxhound(LeiMeng.Core.I18n.T("Foxhound 层"));
        Logger.Info(LeiMeng.Core.I18n.T("[插件] ") + proc.ProcessName + LeiMeng.Core.I18n.T(".exe 层不加载 mod 宿主（会和 Foxhound 的 D3D12 渲染冲突、设备移除导致闪退）；内置菜单只在 Darner 层加载，游戏内 F5"));
        return false;
    }

    /// <summary>启动游戏后调一次：把内置菜单部署到 Darner 的 mods 目录（Darner 自己加载，不需要注入）。</summary>
    public static void Start(AppConfig cfg, int seconds = 300)
    {
        if (!cfg.InjectModSdk) return;
        if (!Available)
        {
            Logger.Warn(LeiMeng.Core.I18n.T("[插件] 没找到 plugins\\mod-sdk\\gta6-mod-sdk.dll，游戏内菜单不会出现"));
            return;
        }
        if (Interlocked.Exchange(ref _busy, 1) == 1) return;
        Task.Run(() =>
        {
            try
            {
                // v1.7.6：这里不再无条件部署。启用/暂存由启动分支按层调用 ArmForDarner / DisarmForFoxhound。
                Logger.Info(LeiMeng.Core.I18n.T("[插件] 内置菜单按层切换：Darner 层启用 F5 菜单 · Foxhound / ReVIctory 层暂存宿主（避免设备移除闪退）"));
            }
            finally { Interlocked.Exchange(ref _busy, 0); }
        });
    }
}
