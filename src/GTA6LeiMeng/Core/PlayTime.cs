using System.Diagnostics;
using System.Text.Json;

namespace LeiMeng.Core;

/// <summary>
/// v1.7.7：游玩时长统计。
/// GTA6 的存档是 ASAV 加密容器（SARC0015 / Player 的正文加密），读不到「这份存档玩了多少小时」。
/// 这里由启动器记录每次游戏进程的起止时间，再用「会话结束时间 <= 该存档保存时间」的累计值，
/// 给每份存档一个真实可核对的游玩时长，而不是编一个数字。
/// </summary>
public static class PlayTime
{
    public sealed class Session
    {
        public string Start { get; set; } = "";
        public string End { get; set; } = "";
        public double Seconds { get; set; }
        public string Layer { get; set; } = "";
        /// v1.8.1：最后一次确认「进程还在」的时间；结算用它，而不是「发现进程不见了」的这一刻
        public string LastSeen { get; set; } = "";
        /// v1.8.1：开始计时时抓到的进程 PID，之后靠 PID 判活
        public List<int> Pids { get; set; } = new();
    }

    public sealed class Store
    {
        public List<Session> Sessions { get; set; } = new();
    }

    private static readonly object Gate = new();
    private static readonly JsonSerializerOptions Opts = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private static string StatePath => Path.Combine(AppPaths.StateDir, "playtime.json");

    private static Store Load()
    {
        try
        {
            if (File.Exists(StatePath))
                return JsonSerializer.Deserialize<Store>(File.ReadAllText(StatePath), Opts) ?? new Store();
        }
        catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("读游玩时长失败：") + ex.Message); }
        return new Store();
    }

    private static void Save(Store s)
    {
        try
        {
            AppPaths.EnsureDirs();
            File.WriteAllText(StatePath, JsonSerializer.Serialize(s, Opts));
        }
        catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("写游玩时长失败：") + ex.Message); }
    }

    private static void CloseOpen(Store s)
    {
        var open = s.Sessions.LastOrDefault(x => string.IsNullOrEmpty(x.End));
        if (open == null) return;
        if (!DateTime.TryParse(open.Start, out var st)) { open.End = open.Start; open.Seconds = 0; return; }
        // v1.8.1：结算到「最后一次看到进程还在」的时刻，避免把退出的空档算成没玩
        var end = DateTime.Now;
        if (DateTime.TryParse(open.LastSeen, out var ls) && ls > st && ls <= end.AddMinutes(1)) end = ls;
        open.End = end.ToString("yyyy-MM-dd HH:mm:ss");
        open.Seconds = Math.Max(0, (end - st).TotalSeconds);
        if (open.Seconds < 1) open.Seconds = 0;
    }

    /// 启动游戏成功后调用，开始一段新的计时
    public static void Begin(string layer)
    {
        lock (Gate)
        {
            var s = Load();
            CloseOpen(s);
            var now = DateTime.Now;
            s.Sessions.Add(new Session
            {
                Start = now.ToString("yyyy-MM-dd HH:mm:ss"),
                LastSeen = now.ToString("yyyy-MM-dd HH:mm:ss"),
                Layer = layer,
                Pids = SnapshotPids(),
            });
            if (s.Sessions.Count > 600) s.Sessions.RemoveRange(0, s.Sessions.Count - 600);
            Save(s);
        }
        Logger.Info(LeiMeng.Core.I18n.T("[游玩时长] 开始计时 · ") + layer);
    }

    /// 游戏进程已经退出时结算当前会话（由主窗口定时器调用）
    public static void Tick()
    {
        lock (Gate)
        {
            var s = Load();
            var open = s.Sessions.LastOrDefault(x => string.IsNullOrEmpty(x.End));
            if (open == null) return;
            var now = DateTime.Now;
            var alive = AnyAlive(open.Pids) || GameRunning();
            if (alive)
            {
                open.LastSeen = now.ToString("yyyy-MM-dd HH:mm:ss");
                foreach (var id in SnapshotPids())
                    if (!open.Pids.Contains(id)) open.Pids.Add(id);
                Save(s);
                return;
            }
            // v1.8.1：启动宽限 180 秒——刚点启动时进程可能还没建起来/刚换层，
            // 之前这里直接结算，把一次两小时的游玩截成几十秒。
            if (DateTime.TryParse(open.Start, out var started) && (now - started).TotalSeconds < 180) return;
            CloseOpen(s);
            Save(s);
            if (open.Seconds >= 20)
                Logger.Info($"[游玩时长] 本次 {Human(open.Seconds)} 已记入统计（{open.Layer}）");
            else
                Logger.Info(LeiMeng.Core.I18n.T("[游玩时长] 本次不足 20 秒，不计入统计（") + open.Layer + "）");
        }
    }

    /// 兼容层常见可执行名（直跑 victory.exe、Darner 的 game_scarlett_master、Leonida 等）
    private static readonly string[] ExtraNames = { "victory", "game_scarlett_master", "darner", "foxhound" };

    private static IEnumerable<string> Names()
    {
        foreach (var n in TrainerService.Candidates) yield return n;
        foreach (var n in ExtraNames) yield return n;
    }

    /// v1.8.1：阈值从 256MB 降到 64MB，并且有主窗口也算在跑——
    /// 游戏刚起来那几分钟内存还没涨上去，旧逻辑会误判成「已经退出」。
    private static bool GameRunning()
    {
        foreach (var name in Names())
        {
            Process[] ps;
            try { ps = Process.GetProcessesByName(name); } catch { continue; }
            foreach (var p in ps)
            {
                try
                {
                    if (p.HasExited) continue;
                    if (p.WorkingSet64 > 64L * 1024 * 1024) return true;
                    if (p.MainWindowHandle != IntPtr.Zero) return true;
                }
                catch { }
                finally { p.Dispose(); }
            }
        }
        return false;
    }

    /// v1.8.1：记下当前在跑的游戏 PID，之后靠 PID 判活，名字对不上也不会提前结算
    private static List<int> SnapshotPids()
    {
        var list = new List<int>();
        foreach (var name in Names())
        {
            Process[] ps;
            try { ps = Process.GetProcessesByName(name); } catch { continue; }
            foreach (var p in ps)
            {
                try { if (!p.HasExited) list.Add(p.Id); }
                catch { }
                finally { p.Dispose(); }
            }
        }
        return list;
    }

    private static bool AnyAlive(List<int> pids)
    {
        if (pids == null) return false;
        foreach (var id in pids)
        {
            try
            {
                using var p = Process.GetProcessById(id);
                if (!p.HasExited) return true;
            }
            catch { }
        }
        return false;
    }

    /// 全部已结算的游玩时长（秒）
    public static double Total()
    {
        lock (Gate) return Load().Sessions.Sum(x => x.Seconds);
    }

    /// 截止到某个时间点为止累计玩了多少秒（用于按存档保存时间回溯）
    public static double Before(DateTime t)
    {
        if (t == DateTime.MinValue) return 0;
        lock (Gate)
        {
            double sum = 0;
            foreach (var x in Load().Sessions)
            {
                if (!DateTime.TryParse(x.Start, out var st)) continue;
                var end = DateTime.TryParse(x.End, out var e) ? e : DateTime.Now;
                if (end <= t) sum += x.Seconds > 0 ? x.Seconds : Math.Max(0, (end - st).TotalSeconds);
                else if (st < t) sum += Math.Max(0, (t - st).TotalSeconds);
            }
            return sum;
        }
    }

    public static string Human(double seconds)
    {
        // v1.32.1：时长单位走 I18n.F，英文界面显示 1.5h / 42m
        if (seconds < 60) return I18n.F("{0} 秒", Math.Round(seconds));
        int m = (int)Math.Round(seconds / 60.0);
        if (m < 60) return I18n.F("{0} 分钟", m);
        int h = m / 60, mm = m % 60;
        return mm == 0 ? I18n.F("{0} 小时", h) : I18n.F("{0} 小时 {1} 分", h, mm);
    }
}