using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32;

namespace LeiMeng.Core;

/// <summary>v1.34.6（用户 m37756）：「诊断」按钮的体检表。
/// 参考 Vodka 启动器的电脑检查与运行库面板 —— 系统 / 硬件 / 驱动与运行库 / 游戏与兼容层 / 磁盘 五组，
/// 每项给结论 + 一句怎么办。只读不写：所有修复动作仍走原来的按钮（着色器堆、重新识别目录等）。</summary>
public static class HealthCheck
{
    public sealed class Item
    {
        public string Group = "";
        public string Label = "";
        public string Value = "";
        public bool Ok = true;
        public string Hint = "";
    }

    public sealed class Report
    {
        public readonly List<Item> Items = new();
        public int Warnings;

        public bool Ok => Warnings == 0;

        public int Passed => Items.Count - Warnings;

        public string Summary => Ok
            ? I18n.F("{0} 项全部通过", Items.Count)
            : I18n.F("{0} 项通过 · {1} 项要注意", Passed, Warnings);

        public string Text()
        {
            var sb = new StringBuilder();
            sb.Append(I18n.T("GTA6 蕾萌启动器 · 电脑体检")).Append('\n');
            sb.Append(I18n.T("版本 ")).Append(AppPaths.LauncherVersion).Append(" · ").Append(DateTime.Now.ToString("yy/MM/dd HH:mm")).Append('\n');
            sb.Append(Summary).Append('\n');
            string group = "";
            foreach (var it in Items)
            {
                if (!string.Equals(it.Group, group, StringComparison.Ordinal))
                {
                    group = it.Group;
                    sb.Append('\n').Append("── ").Append(group).Append(" ──").Append('\n');
                }
                sb.Append(it.Ok ? "[OK] " : "[!] ").Append(it.Label).Append('\uFF1A').Append(it.Value).Append('\n');
                if (!it.Ok && it.Hint.Length > 0) sb.Append("      → ").Append(it.Hint).Append('\n');
            }
            return sb.ToString();
        }
    }

    private static void Add(Report r, string group, bool ok, string label, string value, string hint = "")
    {
        r.Items.Add(new Item { Group = group, Ok = ok, Label = label, Value = value, Hint = ok ? "" : hint });
        if (!ok) r.Warnings++;
    }

    public static Report Run(AppConfig cfg)
    {
        var r = new Report();

        // ══ 系统
        var (winName, winVer) = WindowsVersion();
        Add(r, I18n.T("系统"), winName.Length > 0, I18n.T("Windows"), winName + (winVer.Length > 0 ? " · " + winVer : ""),
            I18n.T("读不到系统版本；不影响游戏，只是这一项没有结论"));
        Add(r, I18n.T("系统"), Environment.Is64BitOperatingSystem, I18n.T("64 位系统"),
            Environment.Is64BitOperatingSystem ? I18n.T("是（x64）") : I18n.T("不是 —— 这套兼容层只有 x64，跑不起来"),
            I18n.T("必须是 64 位 Windows 10 1909 以上"));
        // 普通用户不算不通过 —— 要管理员的那几步启动器自己走 runas 提权，这里只报当前状态
        var admin = IsAdmin();
        Add(r, I18n.T("系统"), true, I18n.T("管理员权限"),
            admin ? I18n.T("当前是管理员") : I18n.T("当前是普通用户 · 装宿主 / 改着色器堆时会弹 UAC 提权"),
            "");

        // ══ 硬件（读 hardware.json 缓存；没采过就提示去点「重新检测」）
        var hw = HardwareInfo.Load();
        var hwCached = hw.CpuName.Length > 0 || hw.CpuBrand.Length > 0;
        Add(r, I18n.T("硬件"), hwCached, I18n.T("CPU"),
            hwCached ? hw.CpuLine : I18n.T("还没采集过"),
            I18n.T("回「启动游戏吧」点硬件卡右上角「重新检测」采一次"));
        Add(r, I18n.T("硬件"), hwCached, I18n.T("显卡"),
            hwCached ? hw.GpuLine : I18n.T("还没采集过"),
            I18n.T("回「启动游戏吧」点「重新检测」"));

        double ramGb = Num(hw.RamSize);
        var ramOk = ramGb <= 0 || ramGb >= 15.5;
        Add(r, I18n.T("硬件"), ramOk, I18n.T("内存"),
            hw.RamSize.Length > 0 ? (hw.RamLine + (ramOk ? "" : I18n.T(" · 建议 16 GB 以上"))) : I18n.T("还没采集过"),
            I18n.T("这套兼容层在 8 GB 机器上实测只有 3–5 fps；16 GB 起步，32 GB 才舒服"));

        var hzText = hw.MonitorHz.Length == 0 ? "" : (hw.MonitorHz.EndsWith("Hz", StringComparison.OrdinalIgnoreCase) ? " · " + hw.MonitorHz : " · " + hw.MonitorHz + " Hz");
        Add(r, I18n.T("硬件"), hwCached, I18n.T("显示器"),
            hw.MonitorRes.Length > 0 ? (hw.MonitorBrand + " " + hw.MonitorName + " · " + hw.MonitorRes + hzText) : I18n.T("还没采集过"),
            I18n.T("回「启动游戏吧」点「重新检测」"));
        var diskText = (hw.DiskBrand + " " + hw.DiskName).Trim();
        if (hw.DiskSize.Length > 0) diskText += " · " + (hw.DiskSize.Contains("GB") ? hw.DiskSize : hw.DiskSize + " GB");
        if (hw.DiskSpeed.Length > 0) diskText += " · " + hw.DiskSpeed;
        Add(r, I18n.T("硬件"), hwCached, I18n.T("硬盘"),
            hw.DiskSize.Length > 0 ? diskText : I18n.T("还没采集过"),
            I18n.T("游戏本体 + 管线缓存要 100 GB 上下；回「启动游戏吧」点「重新检测」"));

        // ══ 驱动与运行库
        var (drvVer, drvDate) = GpuDriver();
        Add(r, I18n.T("驱动与运行库"), drvVer.Length > 0, I18n.T("显卡驱动"),
            drvVer.Length > 0 ? (drvVer + (drvDate.Length > 0 ? " · " + drvDate : "")) : I18n.T("读不到驱动版本"),
            I18n.T("用 NVIDIA 官方驱动（Studio 或 Game Ready 都行）；老驱动会在长时段玩到一半 Device Removed"));

        var net = RuntimeInformation.FrameworkDescription;
        Add(r, I18n.T("驱动与运行库"), true, ".NET 运行时",
            net + " · " + Environment.Version.ToString(),
            "");

        var sys32 = Environment.SystemDirectory;
        var vc = SafeVersion(System.IO.Path.Combine(sys32, "vcruntime140.dll"));
        var vc1 = SafeVersion(System.IO.Path.Combine(sys32, "vcruntime140_1.dll"));
        var vcPp = SafeVersion(System.IO.Path.Combine(sys32, "msvcp140.dll"));
        var vcOk = vc.Length > 0 && vcPp.Length > 0;
        Add(r, I18n.T("驱动与运行库"), vcOk, "Visual C++ 运行库",
            vcOk ? ("vcruntime140 " + vc + (vc1.Length > 0 ? " · _1 " + vc1 : "") + " · msvcp140 " + vcPp) : I18n.T("没找到 vcruntime140.dll / msvcp140.dll"),
            I18n.T("装一次「Microsoft Visual C++ 2015-2022 可再发行组件包 (x64)」；缺了 Kerosene / ViceHook 这类 asi 会加载失败"));

        var wv2 = WebView2Version();
        Add(r, I18n.T("驱动与运行库"), wv2.Length > 0, "WebView2 运行时",
            wv2.Length > 0 ? wv2 : I18n.T("没装（Vodka 的启动器界面用它）"),
            I18n.T("装 Microsoft Edge WebView2 Runtime（Evergreen）；缺了 vodka-launcher.exe 只会弹一句 Could not find the WebView2 Runtime"));

        var d3d12 = SafeVersion(System.IO.Path.Combine(sys32, "d3d12.dll"));
        Add(r, I18n.T("驱动与运行库"), d3d12.Length > 0, "DirectX 12",
            d3d12.Length > 0 ? ("d3d12.dll " + d3d12) : I18n.T("没找到 d3d12.dll"),
            I18n.T("装 DirectX 最终用户运行时；Agility SDK 由各层自己带（缺了会报 0x887E0003）"));

        // ══ 游戏与兼容层
        var gameDir = cfg.ResolvedGameDir();
        var gameExe = System.IO.Path.Combine(gameDir, AppPaths.GameExeName);
        var hasGame = File.Exists(gameExe);
        Add(r, I18n.T("游戏与兼容层"), hasGame, I18n.T("游戏目录"),
            hasGame ? gameExe : I18n.T("没找到 ") + gameExe,
            I18n.T("回「启动游戏吧」点「重新识别目录」指到放 ") + AppPaths.GameExeName + I18n.T(" 的文件夹"));

        var installed = new List<string>();
        foreach (var c in AutoBoot.Choices)
        {
            try { if (AutoBoot.Available(c.mode, cfg)) installed.Add(c.name); } catch { }
        }
        Add(r, I18n.T("游戏与兼容层"), installed.Count > 0, I18n.T("已装兼容层"),
            installed.Count > 0 ? string.Join(" · ", installed) : I18n.T("一层都没装"),
            I18n.T("去「开源兼容层」页给至少一层点「安装」"));

        var heap = LarpGuard.Query(cfg);
        Add(r, I18n.T("游戏与兼容层"), heap.ok, I18n.T("NVIDIA 着色器堆"),
            heap.ok ? (LarpGuard.HeapMb + I18n.T(" MiB 已就位（larp + vodka）")) : I18n.T("没设上（驱动默认 512 MiB）"),
            I18n.T("到「开源兼容层 · LarpCity」点「修复着色器堆」（会弹一次 UAC）；不设长时段必 0x887A0005"));

        var (tdrDelay, tdrDdi) = ReadTdr();
        Add(r, I18n.T("游戏与兼容层"), tdrDelay >= 60 && tdrDdi >= 60, I18n.T("TDR 超时"),
            "TdrDelay = " + tdrDelay + I18n.T(" 秒 · TdrDdiDelay = ") + tdrDdi + I18n.T(" 秒"),
            I18n.T("启动游戏时启动器会自动提到 120 秒；一直是 2 秒说明提权被拒绝过"));

        // ══ 运行库环境（v1.34.9 用户 m38729：清单与 Vodka 启动器的「运行库」页一致，逐项看当前层里装没装）
        var layerKey = (cfg.BootChoice ?? "vodka").ToLowerInvariant();
        var layerName = AutoBoot.Label(layerKey);
        var layerDir = Runtimes.LayerDir(cfg, layerKey);
        if (layerDir.Length == 0 || !Directory.Exists(layerDir))
        {
            Add(r, I18n.T("运行库环境"), false, I18n.F("{0} 的运行库", layerName),
                I18n.T("这一层还没装（没有程序目录）"),
                I18n.T("先在「开源兼容层」里把这一层装好，再回来看运行库"));
        }
        else
        {
            foreach (var rt in Runtimes.All)
            {
                var rtDir = Runtimes.DirOf(cfg, layerKey, rt);
                var (rtOk, rtDetail) = Runtimes.Check(rtDir, rt);
                Add(r, I18n.T("运行库环境"), rtOk, rt.Title,
                    rtOk ? rtDetail : I18n.F("缺 · 该目录下没有 {0}", rt.DirText),
                    I18n.T("点「运行库下载器」一键装；也可以用 Vodka 启动器「运行库」页的「导入」"));
            }
            Add(r, I18n.T("运行库环境"), true, I18n.T("目标目录"), layerDir, "");

            // v1.34.12（玩家 m39104）：装过哪些运行库、出问题能不能退回去
            int manCnt = RuntimeInstaller.InstalledCount(layerDir);
            Add(r, I18n.T("运行库环境"), true, I18n.T("启动器装过的运行库"),
                manCnt > 0 ? I18n.F("{0} 项 · 有安装记录", manCnt) : I18n.T("没装过（用游戏自带的那套）"),
                manCnt > 0 ? I18n.T("崩在 nvngx_dlss.dll 这类组件上时，在「运行库下载器」里点「还原运行库」退回去") : "");

            // DLSS 超分与光线重建必须同版本，混版本就是 0xC0000005 的常见来源
            var dlssDir = System.IO.Path.Combine(layerDir, "dlss");
            var srPath = System.IO.Path.Combine(dlssDir, "nvngx_dlss.dll");
            var rrPath = System.IO.Path.Combine(dlssDir, "nvngx_dlssd.dll");
            if (File.Exists(srPath) || File.Exists(rrPath))
            {
                var vSr = File.Exists(srPath) ? SafeVersion(srPath) : "";
                var vRr = File.Exists(rrPath) ? SafeVersion(rrPath) : "";
                bool paired = vSr.Length == 0 || vRr.Length == 0 || vSr == vRr;
                Add(r, I18n.T("运行库环境"), paired, I18n.T("DLSS 组件配套"),
                    I18n.F("超分 {0} · 光线重建 {1}",
                        vSr.Length > 0 ? vSr : I18n.T("（无）"),
                        vRr.Length > 0 ? vRr : I18n.T("（无）")),
                    I18n.T("两份要同一版本；混版本会让游戏在 dlss 里报访问冲突（退出码 0xC0000005）"));
            }
        }

        // v1.34.13（玩家 m39527：驱动更到最新仍然崩）：上一次启动到底是哪一边崩的
        // —— Breakpad 上报 = 游戏本体自己抛异常；崩溃栈里有 Dlss/SDL3 这类 = 启动器装的运行库
        var playLog = layerKey == "larp" ? LauncherActions.LarpLogPath(cfg) : LauncherActions.VodkaLogPath(cfg);
        string crashTail = "";
        try
        {
            if (File.Exists(playLog))
                crashTail = GameCrashHint.StripAnsi(string.Join("\n", File.ReadLines(playLog).TakeLast(120)));
        }
        catch { }
        if (crashTail.Length > 0)
        {
            var gc = GameCrashHint.Analyze(crashTail);
            if (gc.Found)
            {
                Add(r, I18n.T("运行库环境"), false, I18n.T("上次启动"),
                    I18n.T("游戏本体崩溃上报（Breakpad）") + (gc.Line().Length > 0 ? " · " + gc.Line() : ""),
                    I18n.T("崩的是游戏自己的代码 —— 先在这层的「运行库下载器」里点「还原运行库」再试；还崩就是这份游戏与这一层不配套"));
            }
            else
            {
                var crashHits = CrashHint.Analyze(crashTail);
                var crashSum = CrashHint.Summary(crashHits);
                if (crashSum.Length > 0)
                {
                    Add(r, I18n.T("运行库环境"), false, I18n.T("上次启动"),
                        I18n.T("崩溃栈里有运行库组件：") + crashSum,
                        I18n.T("在「运行库下载器」里点「还原运行库」把这些组件换回游戏自带的那套"));
                }
            }
        }


        // ══ 联机（Menyoo Online）—— v1.34.20（玩家：游戏里进 Menyoo 在线联机「创建房间失败」，没有任何窗口）
        //    房间号要先去中转站（relay）注册；官方三个区域域名在国内 DNS 上解析不到，注册不了就只剩一句 Failed。
        var online = OnlineCheck.Cached();
        var onlineTested = online.At != DateTime.MinValue;
        Add(r, I18n.T("联机（Menyoo Online）"), online.HasMenyoo, I18n.T("联机组件"),
            online.HasMenyoo ? I18n.T("已装（dxgi.dll + menyooStuff）") : I18n.T("这一层没有 dxgi.dll / menyooStuff"),
            I18n.T("到「模组管理器」把 Menyoo 装进这一层；没有联机组件的层进游戏开不出 Online 菜单"));

        Add(r, I18n.T("联机（Menyoo Online）"), !onlineTested || online.AnyRelay, I18n.T("官方中转站"),
            !onlineTested
                ? I18n.T("还没测（马上会测一次，稍等填上来）")
                : online.AnyRelay
                    ? string.Join(" · ", online.Relays.Where(x => x.Ok).Select(x => x.Region + " " + x.Ip))
                    : I18n.T("三个区域域名都解析不到（us-east / eu-central / ap-east .relay.menyoo.net）"),
            I18n.T("房间号要靠中转站注册，域名解析不到就一定 Create Room Failed：游戏里把 Region 改成 Custom 填自己的地址，或点下面「联机自检」一键开本机 relay"));

        Add(r, I18n.T("联机（Menyoo Online）"), !onlineTested || online.StunOk, I18n.T("UDP 出网（STUN）"),
            !onlineTested ? I18n.T("还没测") : online.StunOk ? I18n.T("通 · 公网 ") + online.PublicEnd : I18n.T("拿不到公网地址"),
            I18n.T("UDP 出不去时连自建 relay 也进不来；关掉杀毒 / 防火墙的 UDP 拦截，或者换一张网"));

        // v1.34.21：relay 开着还不够 —— 要看「有没有人真的连进来」，这是「同位置看不到他」的唯一判据
        var rs = OnlineCheck.Stats();
        Add(r, I18n.T("联机（Menyoo Online）"), online.RelayOn || rs.On, I18n.T("本机 relay"),
            online.RelayOn || rs.On
                ? (rs.Rooms >= 0
                    ? I18n.F("27019 已开 · 房间 {0} · {1} 人在线 · 别人填 {2}", rs.Rooms, rs.Peers, online.End)
                    : I18n.F("27019 已开 · 别人填 {0}", online.End))
                : online.RelayExe.Length > 0 ? I18n.T("没开（可以一键开）") : I18n.T("这一层没带 menyoo-relay.exe"),
            rs.On
                ? OnlineCheck.RelayHint(rs, online.LanIp)
                : I18n.T("点下面「联机自检」里的「开本机 relay」，把「局域网 IP:27019」发给队友，他 Region 选 Custom 填这个地址就能进"));
        // ══ 磁盘
        var installDrive = DriveOf(AppPaths.BaseDir);
        var gameDrive = hasGame ? DriveOf(gameDir) : "";
        Add(r, I18n.T("磁盘"), installDrive.Length > 0, I18n.T("安装盘剩余"),
            installDrive.Length > 0 ? installDrive : I18n.T("读不到"),
            I18n.T("启动器本体和更新包要 1 GB 上下；空间不够时自更新会解压失败"));
        if (gameDrive.Length > 0)
        {
            Add(r, I18n.T("磁盘"), true, I18n.T("游戏盘剩余"), gameDrive, "");
        }

        var updates = Cleanup.TotalBytes();
        Add(r, I18n.T("磁盘"), true, I18n.T("下载与备份占用"),
            updates > 0 ? ("updates · " + Cleanup.Human(updates)) : I18n.T("空的"),
            "");

        // ══ 更新与下载通道（v1.34.7：玩家反馈「开源兼容层里更新报下载失败」——
        //    这一组直接把「哪条通道现在真能下」摊开，省得玩家只能一遍遍点重试）
        var chs = GitHubService.Channels;
        if (chs.Count == 0)
        {
            Add(r, I18n.T("更新与下载通道"), true, I18n.T("下载通道"), I18n.T("还没测（马上会测一次，稍等填上来）"), "");
        }
        else
        {
            var good = chs.Where(c => c.Ok).ToList();
            var bad = chs.Where(c => !c.Ok).ToList();
            Add(r, I18n.T("更新与下载通道"), good.Count > 0, I18n.T("下载通道"),
                good.Count > 0
                    ? I18n.F("{0} 条可用 · {1}", good.Count, string.Join(" · ", good.Select(c => c.Who + " " + c.SpeedText)))
                    : I18n.T("直连与内置镜像都不通"),
                I18n.T("换网络 / 开代理，或在「关于」里填自己的镜像前缀（形如 https://ghfast.top/）；下载时会按这一组实测结果排优先顺序"));
            if (bad.Count > 0)
            {
                Add(r, I18n.T("更新与下载通道"), true, I18n.T("不通的通道"), string.Join(" · ", bad.Select(c => c.Who)), "");
            }
        }

        var dlDir = AppPaths.DownloadDir();
        var inTemp = dlDir.StartsWith(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "GTA6LeiMeng"), StringComparison.OrdinalIgnoreCase);
        Add(r, I18n.T("更新与下载通道"), !inTemp, I18n.T("更新包存放目录"),
            dlDir + (inTemp ? I18n.T(" · 安装目录写不进去，已改到临时目录") : ""),
            I18n.T("别把启动器放在 Program Files 或只读的压缩包目录里；那种位置下载与自更新都会失败"));

        return r;
    }

    // ── 小工具

    private static double Num(string s)
    {
        try { return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0; } catch { return 0; }
    }

    private static (string name, string ver) WindowsVersion()
    {
        try
        {
            using var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            if (k == null) return ("", "");
            var name = (k.GetValue("ProductName") as string ?? "").Trim();
            var disp = (k.GetValue("DisplayVersion") as string ?? "").Trim();
            var build = (k.GetValue("CurrentBuild") as string ?? "").Trim();
            var ubr = k.GetValue("UBR") is object u ? Convert.ToInt32(u) : 0;
            var ver = new StringBuilder();
            if (disp.Length > 0) ver.Append(disp);
            if (build.Length > 0) ver.Append(ver.Length > 0 ? " · " : "").Append("build ").Append(build);
            if (ubr > 0) ver.Append('.').Append(ubr);
            return (name, ver.ToString());
        }
        catch { return ("", ""); }
    }

    private static bool IsAdmin()
    {
        try
        {
            using var id = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch { return false; }
    }

    private static string SafeVersion(string path)
    {
        try
        {
            if (!File.Exists(path)) return "";
            var v = FileVersionInfo.GetVersionInfo(path);
            return v.FileVersion ?? v.ProductVersion ?? "";
        }
        catch { return ""; }
    }

    private static (string ver, string date) GpuDriver()
    {
        try
        {
            using var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\0000");
            if (k == null) return ("", "");
            var ver = (k.GetValue("DriverVersion") as string ?? "").Trim();
            var date = (k.GetValue("DriverDate") as string ?? "").Trim();
            return (ver, date);
        }
        catch { return ("", ""); }
    }

    private static string WebView2Version()
    {
        const string guid = "{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}";
        string[] paths =
        {
            @"SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\" + guid,
            @"SOFTWARE\Microsoft\EdgeUpdate\Clients\" + guid
        };
        foreach (var p in paths)
        {
            try
            {
                using var k = Registry.LocalMachine.OpenSubKey(p);
                if (k?.GetValue("pv") is string pv && pv.Trim().Length > 0) return pv.Trim();
            }
            catch { }
        }
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\EdgeUpdate\Clients\" + guid);
            if (k?.GetValue("pv") is string pv2 && pv2.Trim().Length > 0) return pv2.Trim();
        }
        catch { }
        return "";
    }

    private static (int delay, int ddi) ReadTdr()
    {
        try
        {
            using var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\GraphicsDrivers");
            int delay = k?.GetValue("TdrDelay") is object a ? Convert.ToInt32(a) : 2;
            int ddi = k?.GetValue("TdrDdiDelay") is object b ? Convert.ToInt32(b) : 5;
            return (delay, ddi);
        }
        catch { return (2, 5); }
    }

    private static string DriveOf(string dir)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(dir)) return "";
            var root = System.IO.Path.GetPathRoot(System.IO.Path.GetFullPath(dir));
            if (string.IsNullOrEmpty(root)) return "";
            var d = new DriveInfo(root);
            if (!d.IsReady) return "";
            return d.Name.TrimEnd('\\') + I18n.T(" 盘 · 剩余 ") + Cleanup.Human(d.AvailableFreeSpace) + " / " + Cleanup.Human(d.TotalSize);
        }
        catch { return ""; }
    }
}
