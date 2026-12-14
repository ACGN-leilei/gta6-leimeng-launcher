using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace LeiMeng.Core;

/// <summary>v1.34.20（玩家反馈：游戏里进 Menyoo 在线联机点「创建房间」失败，没有任何窗口）。
/// 真因是中转站（relay）连不上：官方三个区域域名 us-east / eu-central / ap-east .relay.menyoo.net
/// 在国内 DNS 上全部解析不到（同期 baidu / github 正常、到 Google 与 Cloudflare 的 STUN 正常），
/// 房间号要靠 relay 注册，注册不上就只剩一句 Create Room Failed。
/// 这里把「能不能联机」拆成玩家看得懂的几项：官方中转站能不能解析、UDP 出不出得去（顺手拿到公网地址）、
/// 本机 relay 有没有在跑、这一层装没装联机组件。诊断窗与「联机自检」窗都用这一份结果。</summary>
public static class OnlineCheck
{
    public const int RelayPort = 27019;
    public const int LanPort = 7788;

    /// <summary>官方区域中转站（Menyoo 的 Region 下拉里就是这三个 + Custom）。</summary>
    public static readonly (string region, string host)[] Official =
    {
        ("us-east", "us-east.relay.menyoo.net"),
        ("eu-central", "eu-central.relay.menyoo.net"),
        ("ap-east", "ap-east.relay.menyoo.net"),
    };

    public sealed class Relay
    {
        public string Region = "", Host = "";
        public int Port = RelayPort;
        public bool Ok;
        public string Ip = "";
        public string Text() => Ok ? Ip : I18n.T("解析不到");
    }

    public sealed class Result
    {
        public List<Relay> Relays = new();
        public bool StunOk;
        public string PublicEnd = "";
        public string StunNote = "";
        public bool RelayOn;
        public string LanIp = "";
        public string RelayExe = "";
        public string LayerDir = "";
        public bool HasMenyoo;
        /// <summary>探测时间；DateTime.MinValue = 还没测过（界面上就显示「马上会测一次」）。</summary>
        public DateTime At = DateTime.MinValue;

        public bool AnyRelay => Relays.Exists(r => r.Ok);
        /// <summary>本机能给别人的联机地址（局域网优先，拿不到就用公网）。</summary>
        public string End => LanIp.Length > 0 ? LanIp + ":" + RelayPort
            : PublicEnd.Length > 0 ? PublicEnd : "<本机 IP>:" + RelayPort;
    }

    private static Result? _cache;

    /// <summary>后台预热（诊断窗开的时候顺手跑一遍，别让 DNS / STUN 卡住界面）。</summary>
    public static void Preheat(AppConfig cfg)
    {
        Task.Run(() =>
        {
            try { _cache = Run(cfg, probe: true); } catch { }
        });
    }

    public static Result Cached() => _cache ?? new Result();

    public static Result Run(AppConfig cfg, bool probe)
    {
        var r = new Result();
        var layer = (cfg.BootChoice ?? "vodka").ToLowerInvariant();
        r.LayerDir = Runtimes.LayerDir(cfg, layer);
        r.HasMenyoo = HasMenyoo(r.LayerDir);
        r.RelayExe = FindRelayExe(cfg);
        r.LanIp = LanAddress();
        r.RelayOn = UdpListening(RelayPort, out _);

        if (probe)
        {
            // 三个区域并行解析：串行最坏 3 x 1.5 秒，玩家会盯着空窗口等（v1.34.20 实测三个都超时）
            for (int i = 0; i < Official.Length; i++)
                r.Relays.Add(new Relay { Region = Official[i].region, Host = Official[i].host });
            var jobs = new Task<Relay>[Official.Length];
            for (int i = 0; i < Official.Length; i++)
            {
                var (region, host) = Official[i];
                jobs[i] = Task.Run(() =>
                {
                    var one = new Relay { Region = region, Host = host };
                    one.Ok = Resolve(host, out var p, 1500);
                    one.Ip = p;
                    return one;
                });
            }
            Task.WaitAll(jobs, 3500);
            for (int i = 0; i < jobs.Length; i++)
            {
                if (!jobs[i].IsCompletedSuccessfully || jobs[i].Result == null) continue;
                r.Relays[i].Ok = jobs[i].Result!.Ok;
                r.Relays[i].Ip = jobs[i].Result!.Ip;
            }
            var (stunOk, end, note) = Stun(2000);
            r.StunOk = stunOk;
            r.PublicEnd = end;
            r.StunNote = note;
            r.At = DateTime.Now;
            _cache = r;
        }
        else
        {
            foreach (var (region, host) in Official)
                r.Relays.Add(new Relay { Region = region, Host = host });
        }
        return r;
    }

    /// <summary>这一层有没有 Menyoo 联机组件（dxgi.dll + menyooStuff）。</summary>
    public static bool HasMenyoo(string dir)
    {
        try
        {
            if (dir.Length == 0 || !Directory.Exists(dir)) return false;
            if (!File.Exists(Path.Combine(dir, "dxgi.dll"))) return false;
            return Directory.Exists(Path.Combine(dir, "menyooStuff"))
                || Directory.Exists(Path.Combine(dir, "bin", "menyooStuff"));
        }
        catch { return false; }
    }

    /// <summary>DNS 带超时（污染时 GetHostAddresses 会卡好几秒，不能拖住界面）。</summary>
    public static bool Resolve(string host, out string ip, int timeoutMs = 2500)
    {
        ip = "";
        try
        {
            var t = Task.Run(() => Dns.GetHostAddresses(host));
            if (!t.Wait(timeoutMs)) return false;
            var v4 = t.Result?.Where(a => a.AddressFamily == AddressFamily.InterNetwork).FirstOrDefault();
            if (v4 == null) return false;
            ip = v4.ToString();
            return true;
        }
        catch { return false; }
    }

    /// <summary>STUN binding：能拿到回包就说明 UDP 出得去，顺便得到公网 IP:端口。</summary>
    public static (bool ok, string end, string note) Stun(int timeoutMs = 2500)
    {
        var hosts = new[] { ("stun.l.google.com", 19302), ("stun.cloudflare.com", 3478) };
        var notes = new List<string>();
        foreach (var (host, port) in hosts)
        {
            try
            {
                using var udp = new UdpClient(AddressFamily.InterNetwork);
                udp.Client.ReceiveTimeout = timeoutMs;
                var pkt = new byte[20];
                pkt[1] = 0x01;
                pkt[4] = 0x21; pkt[5] = 0x12; pkt[6] = 0xA4; pkt[7] = 0x42;
                var tid = Guid.NewGuid().ToByteArray();
                Buffer.BlockCopy(tid, 0, pkt, 8, 12);
                udp.Send(pkt, pkt.Length, host, port);
                IPEndPoint? from = new IPEndPoint(IPAddress.Any, 0);
                var t = Task.Run(() => { try { return udp.Receive(ref from); } catch { return null; } });
                if (!t.Wait(timeoutMs) || t.Result == null)
                {
                    notes.Add(host + " 没回包");
                    continue;
                }
                var (ip, pport) = ParseXor(t.Result);
                if (ip.Length > 0 && pport > 0)
                    return (true, ip + ":" + pport, host);
                notes.Add(host + " 回包里没有映射地址");
            }
            catch (Exception ex) { notes.Add(host + " " + ex.GetType().Name); }
        }
        return (false, "", string.Join(" · ", notes));
    }

    private static (string ip, int port) ParseXor(byte[] data)
    {
        int off = 20;
        while (off + 4 <= data.Length)
        {
            int type = (data[off] << 8) | data[off + 1];
            int len = (data[off + 2] << 8) | data[off + 3];
            int val = off + 4;
            if (val + len > data.Length) break;
            if ((type == 0x0020 || type == 0x0001) && len >= 8 && data[val + 1] == 0x01)
            {
                int port = ((data[val + 2] << 8) | data[val + 3]) ^ 0x2112;
                var magic = new byte[] { 0x21, 0x12, 0xA4, 0x42 };
                var ipb = new byte[4];
                for (int i = 0; i < 4; i++)
                    ipb[i] = (byte)(data[val + 4 + i] ^ (type == 0x0020 ? magic[i] : (byte)0));
                return (new IPAddress(ipb).ToString(), port);
            }
            off = val + len + ((4 - (len % 4)) % 4);
        }
        return ("", 0);
    }

    /// <summary>本机有没有在监听这个 UDP 端口（relay 是否已开）。</summary>
    public static bool UdpListening(int port, out int pid)
    {
        pid = 0;
        try
        {
            foreach (var l in IPGlobalProperties.GetIPGlobalProperties().GetActiveUdpListeners())
                if (l.Port == port) return true;
        }
        catch { }
        return false;
    }

    /// <summary>本机局域网地址（给别人填的那个）。</summary>
    public static string LanAddress()
    {
        try
        {
            var best = "";
            NetworkInterface[] all;
            try { all = NetworkInterface.GetAllNetworkInterfaces(); } catch { return ""; }
            foreach (var ni in all)
            {
                // 每张网卡各自兜住：Hyper-V / WSL / vEthernet 这类虚拟网卡读属性会抛，
                // 以前一个 try 包住整个循环，一张虚拟网卡抛异常就整段返回空（实测就是这么空着）
                try
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        var s = ua.Address.ToString();
                        if (s.StartsWith("127.") || s.StartsWith("169.254.")) continue;
                        if (s.StartsWith("192.168.")) return s;
                        if (s.StartsWith("10.")) { if (best.Length == 0 || best.StartsWith("172.")) best = s; continue; }
                        if (s.StartsWith("172.")) { if (best.Length == 0) best = s; continue; }
                        if (best.Length == 0) best = s;
                    }
                }
                catch { }
            }
            return best;
        }
        catch { return ""; }
    }

    /// <summary>找 menyoo-relay.exe：各层目录、层数据目录、启动器目录下的 relay 子目录。</summary>
    public static string FindRelayExe(AppConfig cfg)
    {
        var cands = new List<string>();
        foreach (var d in new[] { cfg.VodkaDir, cfg.LarpDir, cfg.DarnerDir, cfg.FoxhoundDir, cfg.RevictoryDir,
                                  cfg.VodkaHome, cfg.LarpHome, cfg.DarnerHome, cfg.VictoryHome, cfg.RevictoryHome,
                                  AppPaths.BaseDir })
        {
            if (string.IsNullOrWhiteSpace(d)) continue;
            cands.Add(Path.Combine(d, "relay", "menyoo-relay.exe"));
            cands.Add(Path.Combine(d, "menyoo-relay.exe"));
        }
        try
        {
            var layers = Path.Combine(AppPaths.BaseDir, "layers");
            if (Directory.Exists(layers))
                foreach (var sub in Directory.GetDirectories(layers))
                    cands.Add(Path.Combine(sub, "relay", "menyoo-relay.exe"));
        }
        catch { }
        foreach (var c in cands)
        {
            try { if (File.Exists(c)) return c; } catch { }
        }
        return "";
    }


    /// <summary>relay 自己的日志（stdout/stderr 都落到这里，metrics 行也在里面）。</summary>
    public static string RelayLogPath()
    {
        try { return Path.Combine(AppPaths.BaseDir, "logs", "relay.log"); } catch { return ""; }
    }

    /// <summary>relay 每 3 秒写一行 metrics，这里就是那一行拆出来的数字。</summary>
    public sealed class RelayStat
    {
        public bool On;
        public int Rooms = -1, Peers = -1;
        public long Rx, Fwd, Rej;
        public string Raw = "";
    }

    private static readonly Regex StatRx = new(
        @"rooms=(\d+)\s+peers=(\d+)\s+rx=(\d+)\s+fwd=(\d+)\s+fwd_bytes=(\d+)\s+rej=(\d+)",
        RegexOptions.Compiled);

    private static readonly object RelayLogLock = new();

    /// <summary>读 relay.log 里最后一行 metrics。Rooms = -1 表示还没写出统计。</summary>
    public static RelayStat Stats()
    {
        var s = new RelayStat();
        try { s.On = UdpListening(RelayPort, out _); } catch { }
        try
        {
            var p = RelayLogPath();
            if (p.Length == 0 || !File.Exists(p)) return s;
            var lines = TailFile(p, 65536).Replace("\r", "").Split('\n');
            for (int i = lines.Length - 1; i >= 0; i--)
            {
                var m = StatRx.Match(lines[i]);
                if (!m.Success) continue;
                s.Rooms = int.Parse(m.Groups[1].Value);
                s.Peers = int.Parse(m.Groups[2].Value);
                s.Rx = long.Parse(m.Groups[3].Value);
                s.Fwd = long.Parse(m.Groups[4].Value);
                s.Rej = long.Parse(m.Groups[6].Value);
                s.Raw = lines[i].Trim();
                break;
            }
        }
        catch { }
        return s;
    }

    /// <summary>relay 开着但到底有没有人连进来 —— 玩家说「同位置看不到他」时要看的就是这几个数。</summary>
    public static string RelayHint(RelayStat s, string lan)
    {
        var me = (lan.Length > 0 ? lan : I18n.T("<本机局域网 IP>")) + ":" + RelayPort;
        // 有 metrics 行就说明 relay 一定在跑 —— 别因为 UdpListening 漏判成「还没开」
        if (!s.On && s.Rooms < 0) return I18n.T("还没开 —— 点「开本机 relay」，它只监听本机 UDP，不联网");
        if (s.Rooms < 0) return I18n.F("已开，等第一组统计（约 3 秒）· 他那边要填 {0}", me);
        if (s.Peers <= 0) return I18n.F("已开，但 0 人连进来 —— 他那边「Custom Relay Server」得填 {0}；填 127.0.0.1:27019 只连他自己的电脑", me);
        if (s.Peers == 1) return I18n.F("已开，只有你 1 人在线 —— 房间建好了但他没连上你这台，让他核对「Custom Relay Server」是不是 {0}", me);
        return I18n.F("已开 · 房间 {0} · {1} 人在线 · 转发 {2} 包 —— 他已经连到你这台 relay 了", s.Rooms, s.Peers, s.Fwd);
    }

    private static string TailFile(string path, int max)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        int len = (int)Math.Min(fs.Length, max);
        if (len <= 0) return "";
        fs.Seek(-len, SeekOrigin.End);
        var buf = new byte[len];
        int read = 0;
        while (read < len)
        {
            int n = fs.Read(buf, read, len - read);
            if (n <= 0) break;
            read += n;
        }
        return Encoding.UTF8.GetString(buf, 0, read);
    }

    private static void AppendRelayLog(string line)
    {
        try
        {
            var p = RelayLogPath();
            if (p.Length == 0) return;
            lock (RelayLogLock)
            {
                try
                {
                    var d = Path.GetDirectoryName(p);
                    if (!string.IsNullOrEmpty(d)) Directory.CreateDirectory(d);
                    var fi = new FileInfo(p);
                    if (fi.Exists && fi.Length > 1048576) File.WriteAllText(p, TailFile(p, 262144));
                }
                catch { }
                File.AppendAllText(p, line + Environment.NewLine);
            }
        }
        catch { }
    }

    /// <summary>一键起本机 relay（别人把 Region=Custom 的地址填成你，就能连你）。</summary>
    public static (bool ok, string msg) StartRelay(AppConfig cfg)
    {
        if (UdpListening(RelayPort, out _))
            return (true, I18n.T("本机 relay 已经在跑了"));

        var exe = FindRelayExe(cfg);
        if (exe.Length == 0)
            return (false, I18n.T("没找到 menyoo-relay.exe（这一层没装 relay 组件）"));

        try
        {
            try
            {
                var log = RelayLogPath();
                var d = Path.GetDirectoryName(log);
                if (!string.IsNullOrEmpty(d)) Directory.CreateDirectory(d);
                File.AppendAllText(log, I18n.F("--- {0} 启动 relay ---", DateTime.Now.ToString("MM-dd HH:mm:ss")) + Environment.NewLine);
            }
            catch { }

            var psi = new ProcessStartInfo(exe)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = Path.GetDirectoryName(exe) ?? AppPaths.BaseDir,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            psi.ArgumentList.Add("--bind");
            psi.ArgumentList.Add("0.0.0.0:" + RelayPort);
            psi.ArgumentList.Add("--region");
            psi.ArgumentList.Add("custom");
            // 每 3 秒写一行 rooms / peers / rx / fwd —— 窗口靠它显示「他到底连上了没」
            psi.ArgumentList.Add("--metrics-interval-secs");
            psi.ArgumentList.Add("3");

            var p = new Process { StartInfo = psi };
            p.OutputDataReceived += (_, e) => { if (!string.IsNullOrEmpty(e.Data)) AppendRelayLog(e.Data); };
            p.ErrorDataReceived += (_, e) => { if (!string.IsNullOrEmpty(e.Data)) AppendRelayLog(e.Data); };
            p.Start();
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            for (int i = 0; i < 24; i++)
            {
                Thread.Sleep(150);
                if (UdpListening(RelayPort, out _))
                {
                    Logger.Ok(I18n.F("本机 relay 已开（UDP {0}）· 别人在 Region=Custom 里填 {1}", RelayPort, Run(cfg, probe: false).End));
                    return (true, I18n.F("本机 relay 已开 · UDP {0}", RelayPort));
                }
            }
            return (false, I18n.T("relay 起了，但 27019 一直没监听上（端口可能被占用）"));
        }
        catch (Exception ex)
        {
            Logger.Warn("起 relay 失败：" + ex.Message);
            return (false, I18n.F("起 relay 失败：{0}", ex.Message));
        }
    }
}
