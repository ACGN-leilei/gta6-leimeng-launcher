using System.Runtime.InteropServices;
using System.Text;

namespace LeiMeng.Core;

/// <summary>界面音效：参考 GTA 前端 UI 的短促数字合成音（选择 / 点击）。
/// 游戏本体音效打包在 audio.rpf 内，无公开解包器，这里按同样听感合成。
/// 播放用 winmm PlaySound(SND_MEMORY|SND_ASYNC)：WAV 字节常驻非托管内存，
/// 避免 SoundPlayer 在连续点击时重新定位流导致「有时没声」。</summary>
public static class UiSound
{
    private const int Rate = 44100;

    [DllImport("winmm.dll", EntryPoint = "PlaySoundW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool PlaySound(nint pszSound, nint hmod, uint fdwSound);

    private const uint SND_ASYNC = 0x0001;
    private const uint SND_NODEFAULT = 0x0002;
    private const uint SND_MEMORY = 0x0004;

    /// <summary>两次发声的最小间隔（毫秒）。比 Click 音长 58ms 略短，
    /// 既不会打断上一声，也不会让快速连点整段静音。</summary>
    private const int MinGapMs = 40;

    private static nint _click, _nav;
    private static bool _ready;
    private static long _lastTick;

    /// <summary>音效总开关。</summary>
    public static bool Enabled { get; set; } = true;

    /// <summary>主音量 0..1。</summary>
    public static double Volume { get; set; } = 0.7;

    public static void Init()
    {
        if (_ready) return;
        try
        {
            _click = Alloc(Build(920, 1380, 0.058, 0.95, 0.30));
            _nav = Alloc(Build(620, 930, 0.085, 0.90, 0.55));
            _ready = true;
        }
        catch (Exception ex)
        {
            Logger.Warn(LeiMeng.Core.I18n.T("音效初始化失败：") + ex.Message);
        }
    }

    public static void Click() => Play(_click);
    public static void Nav() => Play(_nav);

    private static nint Alloc(byte[] data)
    {
        var p = Marshal.AllocHGlobal(data.Length);
        Marshal.Copy(data, 0, p, data.Length);
        return p;
    }

    private static void Play(nint ptr)
    {
        if (!Enabled || ptr == 0) return;
        long now = Environment.TickCount64;
        if (now - _lastTick < MinGapMs) return;
        _lastTick = now;
        try { PlaySound(ptr, nint.Zero, SND_MEMORY | SND_ASYNC | SND_NODEFAULT); } catch { }
    }

    /// <summary>生成 16bit/44.1k 单声道 WAV：两个正弦叠 + 轻微噪声瞬态 + 指数衰减。</summary>
    private static byte[] Build(double f1, double f2, double seconds, double amp, double noise)
    {
        int n = (int)(Rate * seconds);
        int bytes = 44 + n * 2;
        var buf = new byte[bytes];
        using (var ms = new MemoryStream(buf))
        using (var bw = new BinaryWriter(ms, Encoding.ASCII, true))
        {
            bw.Write(Encoding.ASCII.GetBytes("RIFF"));
            bw.Write(36 + n * 2);
            bw.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            bw.Write(16);
            bw.Write((short)1);       // PCM
            bw.Write((short)1);       // mono
            bw.Write(Rate);
            bw.Write(Rate * 2);
            bw.Write((short)2);
            bw.Write((short)16);
            bw.Write(Encoding.ASCII.GetBytes("data"));
            bw.Write(n * 2);
        }

        var rnd = new Random(20261202);
        for (int i = 0; i < n; i++)
        {
            double t = (double)i / Rate;
            double env = Math.Exp(-t * (38.0 / seconds * 0.06)) * (1 - Math.Exp(-t / 0.0022));
            double s = Math.Sin(2 * Math.PI * f1 * t) * 0.72
                     + Math.Sin(2 * Math.PI * f2 * t) * 0.28
                     + Math.Sin(2 * Math.PI * f1 * 2.02 * t) * 0.12;
            double nz = (rnd.NextDouble() * 2 - 1) * noise * Math.Exp(-t / 0.006);
            double v = (s * env + nz) * amp * Volume;
            short sv = (short)Math.Clamp(v * short.MaxValue, short.MinValue, short.MaxValue);
            buf[44 + i * 2] = (byte)(sv & 0xFF);
            buf[45 + i * 2] = (byte)((sv >> 8) & 0xFF);
        }
        return buf;
    }
}
