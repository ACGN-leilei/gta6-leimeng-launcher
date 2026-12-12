using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace LeiMeng.Core;

public sealed class TrainerFeature
{
    public string Key = "";
    public string Name = "";
    public string Desc = "";
}

/// <summary>风灵月影风格的修改器功能表；每项由内置菜单插件在游戏内落地。</summary>
public static class TrainerFeatures
{
    public static readonly TrainerFeature[] All =
    {
        new() { Key = "health",   Name = LeiMeng.Core.I18n.T("无限生命"),     Desc = LeiMeng.Core.I18n.T("玩家血量锁定，摔车/中枪不掉血") },
        new() { Key = "god",      Name = LeiMeng.Core.I18n.T("无敌模式"),     Desc = LeiMeng.Core.I18n.T("忽略全部伤害判定") },
        new() { Key = "ammo",     Name = LeiMeng.Core.I18n.T("无限弹药"),     Desc = LeiMeng.Core.I18n.T("弹匣与备弹不减少") },
        new() { Key = "noreload", Name = LeiMeng.Core.I18n.T("无需装弹"),     Desc = LeiMeng.Core.I18n.T("跳过换弹动作") },
        new() { Key = "money",    Name = LeiMeng.Core.I18n.T("无限金钱"),     Desc = LeiMeng.Core.I18n.T("账户余额锁定在高位") },
        new() { Key = "stamina",  Name = LeiMeng.Core.I18n.T("无限体力"),     Desc = LeiMeng.Core.I18n.T("奔跑/游泳不消耗体力") },
        new() { Key = "oxygen",   Name = LeiMeng.Core.I18n.T("无限氧气"),     Desc = LeiMeng.Core.I18n.T("水下不闷气") },
        new() { Key = "vehgod",   Name = LeiMeng.Core.I18n.T("载具无敌"),     Desc = LeiMeng.Core.I18n.T("当前载具不损毁") },
        new() { Key = "durability",Name = LeiMeng.Core.I18n.T("载具无损"),    Desc = LeiMeng.Core.I18n.T("引擎与轮胎磨损冻结") },
        new() { Key = "weapons",  Name = LeiMeng.Core.I18n.T("全武器解锁"),   Desc = LeiMeng.Core.I18n.T("武器轮盘全开") },
        new() { Key = "wanted",   Name = LeiMeng.Core.I18n.T("通缉清零"),     Desc = LeiMeng.Core.I18n.T("立即清除通缉星级") },
        new() { Key = "police",   Name = LeiMeng.Core.I18n.T("关闭警察"),     Desc = LeiMeng.Core.I18n.T("不再生成警力") },
        new() { Key = "stealth",  Name = LeiMeng.Core.I18n.T("潜行模式"),     Desc = LeiMeng.Core.I18n.T("NPC 不主动敌对") },
        new() { Key = "time",     Name = LeiMeng.Core.I18n.T("时间定格"),     Desc = LeiMeng.Core.I18n.T("锁定当前游戏内时间") },
        new() { Key = "weather",  Name = LeiMeng.Core.I18n.T("天气切换"),     Desc = LeiMeng.Core.I18n.T("在插件菜单里选择天气") },
        new() { Key = "teleport", Name = LeiMeng.Core.I18n.T("传送至航点"),   Desc = LeiMeng.Core.I18n.T("瞬移到地图标记点") },

        // v1.7.3：原「存档管理器 → 存档修改」的四项搬到这里，和其余开关一起同步进游戏内菜单
        new() { Key = "body_full",     Name = LeiMeng.Core.I18n.T("身体状态全满"), Desc = LeiMeng.Core.I18n.T("生命 / 护甲 / 体力 / 氧气 置满（雷萌桥用伤害拦截保持）") },
    };

    public static TrainerFeature? Find(string key) => All.FirstOrDefault(f => f.Key == key);
}

/// <summary>修改器开关持久化：供内置菜单插件读取（trainer.json）。</summary>
public static class TrainerStore
{
    private static readonly JsonSerializerOptions Opts = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static string File => Path.Combine(AppPaths.BaseDir, "trainer.json");

    public static Dictionary<string, bool> Load()
    {
        var map = new Dictionary<string, bool>();
        try
        {
            if (System.IO.File.Exists(File))
            {
                var loaded = JsonSerializer.Deserialize<Dictionary<string, bool>>(System.IO.File.ReadAllText(File), Opts);
                if (loaded != null)
                {
                    // v1.7.3：新增功能（body_full 等）首次运行时要补键，
                    // 否则桥接和 trainer.json 都看不到这几个开关。
                    var added = false;
                    foreach (var f in TrainerFeatures.All)
                        if (!loaded.ContainsKey(f.Key)) { loaded[f.Key] = false; added = true; }
                    if (added) Save(loaded);
                    return loaded;
                }
            }
        }
        catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("读取 trainer.json 失败：") + ex.Message); }
        return map;
    }

    public static void Save(Dictionary<string, bool> map)
    {
        try { System.IO.File.WriteAllText(File, JsonSerializer.Serialize(map, Opts)); }
        catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("保存 trainer.json 失败：") + ex.Message); }
    }
}

public sealed class GameProcessStatus
{
    public bool Running;
    public int Pid;
    public string Name = "";
    public string Layer = "";
    public string Base = "";
    public string Note = "";
    public int Modules;
    public long Memory;
}

/// <summary>
/// 修改器运行期：定位游戏进程、注入内置菜单插件 DLL（LoadLibraryA 远程线程），
/// 并把开关状态写进 trainer.json 让插件读。
/// </summary>
public static class TrainerService
{
    private const uint PROCESS_ALL_ACCESS = 0x1F0FFF;
    private const uint MEM_COMMIT_RESERVE = 0x3000;
    private const uint PAGE_READWRITE = 0x04;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr VirtualAllocEx(IntPtr proc, IntPtr addr, int size, uint type, uint protect);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool VirtualFreeEx(IntPtr proc, IntPtr addr, int size, uint type);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool WriteProcessMemory(IntPtr proc, IntPtr addr, byte[] buffer, int size, out IntPtr written);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr CreateRemoteThread(IntPtr proc, IntPtr attrs, int stack, IntPtr start, IntPtr param, uint flags, out IntPtr tid);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint WaitForSingleObject(IntPtr handle, uint ms);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetExitCodeThread(IntPtr handle, out uint code);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)]
    private static extern IntPtr GetProcAddress(IntPtr module, string name);
    [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true)]
    private static extern IntPtr GetModuleHandleA(string name);
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool ReadProcessMemory(IntPtr proc, IntPtr addr, byte[] buffer, int size, out IntPtr read);

    public static string ProcessName => Path.GetFileNameWithoutExtension(AppPaths.GameExeName);

    /// <summary>可能承载游戏的可执行体：融合层/直跑是 victory.exe，Darner 是 darner.exe。</summary>
    public static readonly string[] Candidates = { "game_scarlett_master", "victory", "darner", "larp", "vodka" };

    public static GameProcessStatus Query()
    {
        var st = new GameProcessStatus();
        try
        {
            Process? best = null;
            long bestWs = 0;
            foreach (var name in Candidates)
            {
                Process[] list;
                try { list = Process.GetProcessesByName(name); }
                catch { continue; }
                foreach (var p in list)
                {
                    long ws;
                    try { ws = p.WorkingSet64; }
                    catch { ws = 0; }
                    if (ws < 256L * 1024 * 1024) continue;   // 空的壳子或残留进程不算在跑游戏
                    if (best == null || ws > bestWs) { best = p; bestWs = ws; }
                }
            }
            if (best == null)
            {
                st.Note = LeiMeng.Core.I18n.T("未运行");
                return st;
            }
            st.Running = true;
            st.Pid = best.Id;
            st.Name = best.ProcessName;
            st.Memory = bestWs;
            st.Layer = LayerOf(best);
            try
            {
                st.Base = "0x" + (best.MainModule?.BaseAddress.ToInt64() ?? 0).ToString("X");
                st.Modules = best.Modules.Count;
            }
            catch (Exception ex)
            {
                st.Base = LeiMeng.Core.I18n.T("需管理员");
                st.Note = ex.GetType().Name;
            }
            return st;
        }
        catch (Exception ex)
        {
            st.Note = ex.Message;
            return st;
        }
    }

    /// <summary>按可执行体所在目录判断游戏跑在哪个层上（ReVIctory 与 Foxhound 都叫 victory.exe）。</summary>
    public static string LayerOf(Process p)
    {
        var n = p.ProcessName.ToLowerInvariant();
        if (n == "darner") return "Darner";
        if (n == "larp") return "larp";   // v1.27.0：larp 层（bin\larp.exe）
        if (n == "vodka") return "vodka"; // v1.33.12：第五层（vodka.exe 同时是 runner 与游戏宿主）
        if (n == "leonida") return "Leonida";
        if (n == "game_scarlett_master") return LeiMeng.Core.I18n.T("原生");
        string path = "";
        try { path = p.MainModule?.FileName ?? ""; } catch { }
        if (path.IndexOf("foxhound", StringComparison.OrdinalIgnoreCase) >= 0) return "Foxhound";
        if (path.IndexOf("revictory", StringComparison.OrdinalIgnoreCase) >= 0) return "ReVIctory";
        if (path.IndexOf("victory-nvidia", StringComparison.OrdinalIgnoreCase) >= 0) return "VIctory-NVIDIA";
        if (path.IndexOf("\\larp\\", StringComparison.OrdinalIgnoreCase) >= 0) return "larp";
        return LeiMeng.Core.I18n.T("兼容层");
    }

    /// <summary>把内置菜单插件 DLL 注入到游戏进程（CreateRemoteThread + LoadLibraryA）。</summary>
    public static (bool ok, string message) InjectInto(int pid, string dllPath)
    {
        if (!System.IO.File.Exists(dllPath)) return (false, LeiMeng.Core.I18n.T("插件文件不存在：") + dllPath);
        var full = Path.GetFullPath(dllPath);
        IntPtr proc = IntPtr.Zero, mem = IntPtr.Zero, thread = IntPtr.Zero;
        try
        {
            proc = OpenProcess(PROCESS_ALL_ACCESS, false, pid);
            if (proc == IntPtr.Zero) return (false, LeiMeng.Core.I18n.T("OpenProcess 失败，错误 ") + Marshal.GetLastWin32Error() + LeiMeng.Core.I18n.T("（试试以管理员运行）"));

            var bytes = System.Text.Encoding.Default.GetBytes(full + "\0");
            mem = VirtualAllocEx(proc, IntPtr.Zero, bytes.Length, MEM_COMMIT_RESERVE, PAGE_READWRITE);
            if (mem == IntPtr.Zero) return (false, LeiMeng.Core.I18n.T("VirtualAllocEx 失败，错误 ") + Marshal.GetLastWin32Error());

            if (!WriteProcessMemory(proc, mem, bytes, bytes.Length, out _))
                return (false, LeiMeng.Core.I18n.T("WriteProcessMemory 失败，错误 ") + Marshal.GetLastWin32Error());

            var kernel = GetModuleHandleA("kernel32.dll");
            var loadLibrary = GetProcAddress(kernel, "LoadLibraryA");
            if (loadLibrary == IntPtr.Zero) return (false, LeiMeng.Core.I18n.T("无法解析 LoadLibraryA"));

            thread = CreateRemoteThread(proc, IntPtr.Zero, 0, loadLibrary, mem, 0, out _);
            if (thread == IntPtr.Zero) return (false, LeiMeng.Core.I18n.T("CreateRemoteThread 失败，错误 ") + Marshal.GetLastWin32Error());

            // v1.8.5：真正确认 LoadLibraryA 是否成功——远线程返回 0 就是模块没加载进去
            var wait = WaitForSingleObject(thread, 8000);
            if (wait == 0x102) return (false, LeiMeng.Core.I18n.T("注入超时：LoadLibraryA 8 秒没返回 → ") + Path.GetFileName(full) + " → PID " + pid);
            if (!GetExitCodeThread(thread, out var code))
                return (true, LeiMeng.Core.I18n.T("已注入 ") + Path.GetFileName(full) + " → PID " + pid + LeiMeng.Core.I18n.T("（读不到远线程返回值，按成功处理）"));
            if (code == 0)
                return (false, LeiMeng.Core.I18n.T("LoadLibraryA 返回 0：模块没被加载（多半缺依赖 DLL，或架构不对）→ ") + Path.GetFileName(full));
            return (true, LeiMeng.Core.I18n.T("已注入 ") + Path.GetFileName(full) + " → PID " + pid + LeiMeng.Core.I18n.T(" · 模块基址 0x") + code.ToString("X"));
        }
        catch (Exception ex)
        {
            return (false, LeiMeng.Core.I18n.T("注入异常：") + ex.Message);
        }
        finally
        {
            if (thread != IntPtr.Zero) CloseHandle(thread);
            if (mem != IntPtr.Zero) VirtualFreeEx(proc, mem, 0, 0x8000);
            if (proc != IntPtr.Zero) CloseHandle(proc);
        }
    }

    /// <summary>注入到当前运行的第一个游戏进程。</summary>
    public static (bool ok, string message) Inject(string dllPath)
    {
        var st = Query();
        if (!st.Running) return (false, LeiMeng.Core.I18n.T("游戏没在运行，先启动游戏再注入"));
        return InjectInto(st.Pid, dllPath);
    }

    /// <summary>启动游戏并在进程出现后自动注入每个已启用的插件。</summary>
    public static void LaunchAndInject(AppConfig cfg, string mode, IEnumerable<string> dlls, int waitSeconds = 90)
    {
        var plugins = dlls.ToList();
        var (ok, message, proc) = mode switch
        {
            "fusion" => LauncherActions.StartFusion(cfg),
            "revictory" => LauncherActions.StartRevictory(cfg, cfg.RevictoryArgs),
            "darner" => LauncherActions.StartDarner(cfg, cfg.DarnerArgs),
            "vodka" => LauncherActions.StartVodka(cfg),
            "victory" => LauncherActions.StartVictory(cfg, cfg.VictoryArgs),

            _ => LauncherActions.StartFoxhound(cfg)
        };
        if (!ok) { Logger.Error(message); return; }
        Logger.Ok(message);

        Task.Run(() =>
        {
            if (plugins.Count == 0) return;
            var deadline = DateTime.Now.AddSeconds(waitSeconds);
            while (DateTime.Now < deadline)
            {
                Thread.Sleep(1500);
                var st = Query();
                if (!st.Running) continue;
                Thread.Sleep(2500);
                foreach (var dll in plugins)
                {
                    var (iok, imsg) = InjectInto(st.Pid, dll);
                    if (iok) Logger.Ok(imsg); else Logger.Error(imsg);
                }
                return;
            }
            Logger.Warn(LeiMeng.Core.I18n.T("等待游戏进程超时，插件未注入（可在修改器页手动注入）"));
        });
    }

    /// <summary>读取一段内存（供插件/特征码调试使用）。</summary>
    public static byte[]? Read(int pid, long address, int size)
    {
        IntPtr proc = IntPtr.Zero;
        try
        {
            proc = OpenProcess(0x0410, false, pid);
            if (proc == IntPtr.Zero) return null;
            var buf = new byte[size];
            return ReadProcessMemory(proc, (IntPtr)address, buf, size, out var read) ? buf[..(int)read] : null;
        }
        catch { return null; }
        finally { if (proc != IntPtr.Zero) CloseHandle(proc); }
    }
}
