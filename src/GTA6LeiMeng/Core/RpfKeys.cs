using System.Buffers.Binary;

namespace LeiMeng.Core;

/// <summary>
/// 从玩家自己的 game_scarlett_master.exe 里读出 RPF9 的密码学素材，缓存到 state\rpf：
/// tables.bin = 16 张输入置换表（0x1000 字节）+ 16 张 T 表（0x4000 字节），共 0x5000 字节；
/// keys.bin   = 若干 0x10F4 字节的密钥块（4 字节族标识 + 60 个轮密钥字 + 16 张输出表）。
/// 素材不随启动器分发、不进源码，只在本机现取现用。
/// </summary>
public static class RpfKeys
{
    public const int TableSetSize = 0x5000;
    public const int KeyBlobSize = 0x10F4;

    /// <summary>密钥表在 1.0.2.1 游戏本体里的固定文件偏移与块间隔。</summary>
    private const long KeyTableOffset = 0x066E4940;
    private const long KeyTableStride = 0x1100;
    private const int KeyTableCount = 22;

    /// <summary>forge9 认得的密钥族（8E9B3B4E 主族 / 5DCE1827 次族）。</summary>
    private static readonly byte[][] KnownFamilies =
    {
        new byte[] { 0x8E, 0x9B, 0x3B, 0x4E },
        new byte[] { 0x5D, 0xCE, 0x18, 0x27 },
    };

    public static string Dir => Path.Combine(AppPaths.StateDir, "rpf");
    public static string TablesPath => Path.Combine(Dir, "tables.bin");
    public static string KeysPath => Path.Combine(Dir, "keys.bin");
    private static string StampPath => Path.Combine(Dir, "stamp.txt");

    public static bool Ready => File.Exists(TablesPath) && File.Exists(KeysPath);

    public static string GameExe()
    {
        try
        {
            var cfg = AppConfig.Load();
            var dir = cfg.ResolvedGameDir();
            if (!GameLocator.LooksLikeGame(dir)) dir = GameLocator.Detect();
            if (string.IsNullOrWhiteSpace(dir)) return "";
            var exe = Path.Combine(dir.TrimEnd('\\'), AppPaths.GameExeName);
            return File.Exists(exe) ? exe : "";
        }
        catch { return ""; }
    }

    /// <summary>素材齐备就复用，游戏本体换了才重新提取。</summary>
    public static (bool ok, string message) Ensure(bool force = false)
    {
        var exe = GameExe();
        if (exe.Length == 0) return (false, LeiMeng.Core.I18n.T("没找到游戏本体 game_scarlett_master.exe，无法读取 RPF 密钥"));

        string stamp;
        try { stamp = exe + "|" + new FileInfo(exe).Length + "|" + File.GetLastWriteTimeUtc(exe).Ticks; }
        catch (Exception ex) { return (false, LeiMeng.Core.I18n.T("读游戏本体信息失败：") + ex.Message); }

        if (!force && Ready && File.Exists(StampPath))
        {
            try
            {
                if (File.ReadAllText(StampPath).Trim() == stamp)
                    return (true, LeiMeng.Core.I18n.T("RPF 素材已缓存 · 表 ") + new FileInfo(TablesPath).Length + LeiMeng.Core.I18n.T(" 字节 · 密钥 ") + new FileInfo(KeysPath).Length / KeyBlobSize + LeiMeng.Core.I18n.T(" 个"));
            }
            catch { }
        }
        return Extract(exe, stamp);
    }

    private static (bool ok, string message) Extract(string exe, string stamp)
    {
        byte[] data;
        try { data = File.ReadAllBytes(exe); }
        catch (Exception ex) { return (false, LeiMeng.Core.I18n.T("读游戏本体失败：") + ex.Message); }

        var secs = ReadSections(data);
        if (secs.Count == 0) return (false, LeiMeng.Core.I18n.T("PE 节表解析失败"));

        (string Name, long Va, long VSize, long Raw, long RawSize) rdata = default;
        bool hasRdata = false;
        foreach (var s in secs)
            if (s.Name == ".rdata") { rdata = s; hasRdata = true; break; }
        if (!hasRdata) return (false, LeiMeng.Core.I18n.T("游戏本体里没有 .rdata 节"));

        long rawEnd = Math.Min(rdata.Raw + rdata.RawSize, data.LongLength);
        long rawLen = rawEnd - rdata.Raw;

        // 1) 输入表：连续 16 个 256 字节的置换表，紧跟 16 张 T 表
        long setAt = -1;
        for (long o = 0; o + TableSetSize <= rawLen; o += 16)
        {
            if (!IsPermutationSet(data, rdata.Raw + o)) continue;
            setAt = o;
            break;
        }
        if (setAt < 0) return (false, LeiMeng.Core.I18n.T("没在游戏本体里找到 RPF 密码表（版本不匹配？）"));

        byte[] tables = new byte[TableSetSize];
        Buffer.BlockCopy(data, (int)(rdata.Raw + setAt), tables, 0, TableSetSize);

        // 2) 密钥块：全文件找已知族标识，再用块尾部 16 张输出置换表校验
        var blobs = new List<(long Off, byte[] Bytes)>();
        CollectByMagic(data, blobs);
        Logger.Info(LeiMeng.Core.I18n.T("[RPF诊断] 表在 .rdata+0x") + setAt.ToString("X") + LeiMeng.Core.I18n.T(" · 固定偏移命中 ") + blobs.Count + LeiMeng.Core.I18n.T(" · 文件 ") + data.LongLength + LeiMeng.Core.I18n.T(" 字节"));
        for (int i = 0; i < KeyTableCount; i++)
        {
            long off = KeyTableOffset + i * KeyTableStride;
            if (off + 8 > data.LongLength) break;
            Logger.Info(LeiMeng.Core.I18n.T("[RPF诊断] 块 ") + i + " @0x" + off.ToString("X") + " = " + BitConverter.ToString(data, (int)off, 8));
        }
        if (blobs.Count < 8) CollectByRecords(data, secs, blobs);

        if (blobs.Count == 0) return (false, LeiMeng.Core.I18n.T("没在游戏本体里找到 RPF 密钥块（版本不匹配？）"));

        try
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllBytes(TablesPath, tables);
            using (var fs = File.Create(KeysPath))
                foreach (var b in blobs) fs.Write(b.Bytes, 0, b.Bytes.Length);
            File.WriteAllText(StampPath, stamp);
        }
        catch (Exception ex) { return (false, LeiMeng.Core.I18n.T("写缓存失败：") + ex.Message); }

        string msg = LeiMeng.Core.I18n.T("已从游戏本体提取 RPF 素材 · 表 ") + tables.Length + LeiMeng.Core.I18n.T(" 字节 · 密钥 ") + blobs.Count + LeiMeng.Core.I18n.T(" 个");
        Logger.Ok(msg + " → " + Dir);
        return (true, msg);
    }

    /// <summary>扫描整个文件找已知族密钥块：magic(4) + 0xF0 轮密钥 + 16 张输出置换表(0x1000)。</summary>
    private static void CollectByMagic(byte[] data, List<(long Off, byte[] Bytes)> into)
    {
        var seen = new HashSet<long>();
        foreach (var b in into) seen.Add(b.Off);
        foreach (var fam in KnownFamilies)
        {
            for (int off = 0; (long)off + KeyBlobSize <= data.LongLength; off++)
            {
                if (data[off] != fam[0]) continue;
                if (data[off + 1] != fam[1] || data[off + 2] != fam[2] || data[off + 3] != fam[3]) continue;
                if (!IsPermutationSet(data, off + 0xF4)) continue;
                if (!seen.Add(off)) continue;
                var bytes = new byte[KeyBlobSize];
                Buffer.BlockCopy(data, off, bytes, 0, KeyBlobSize);
                into.Add((off, bytes));
            }
        }
    }

    /// <summary>按固定偏移取密钥块（Xbox v1.0.2.1 实测位置）。</summary>
    private static void CollectAt(byte[] data, List<(long Off, byte[] Bytes)> into)
    {
        for (int i = 0; i < KeyTableCount; i++)
        {
            long off = KeyTableOffset + i * KeyTableStride;
            if (off + KeyBlobSize > data.LongLength) break;
            if (!IsKnownFamily(data, off)) continue;
            var bytes = new byte[KeyBlobSize];
            Buffer.BlockCopy(data, (int)off, bytes, 0, KeyBlobSize);
            into.Add((off, bytes));
        }
    }

    /// <summary>兜底：扫 .rdata/.data 里的 { tag, blob, len } 记录。</summary>
    private static void CollectByRecords(byte[] data, List<(string Name, long Va, long VSize, long Raw, long RawSize)> secs, List<(long Off, byte[] Bytes)> into)
    {
        var seen = new HashSet<long>();
        foreach (var b in into) seen.Add(b.Off);
        foreach (var s in secs)
        {
            long sEnd = Math.Min(s.Raw + s.RawSize, data.LongLength);
            for (long o = s.Raw; o + 24 <= sEnd; o += 8)
            {
                ulong tag = BinaryPrimitives.ReadUInt64LittleEndian(data.AsSpan((int)o, 8));
                if ((tag & 0xFF_FFFFUL) != 0) continue;
                if (((tag >> 24) & 0xFF) != 2) continue;
                ulong len = BinaryPrimitives.ReadUInt64LittleEndian(data.AsSpan((int)o + 16, 8));
                if (len != KeyBlobSize) continue;
                ulong blobVa = BinaryPrimitives.ReadUInt64LittleEndian(data.AsSpan((int)o + 8, 8));
                long off = VaToOffset(secs, blobVa, data.LongLength);
                if (off < 0 || off + KeyBlobSize > data.LongLength) continue;
                if (!IsKnownFamily(data, off)) continue;
                if (!seen.Add(off)) continue;
                var bytes = new byte[KeyBlobSize];
                Buffer.BlockCopy(data, (int)off, bytes, 0, KeyBlobSize);
                into.Add((off, bytes));
            }
        }
    }

    private static bool IsKnownFamily(byte[] data, long off)
    {
        foreach (var fam in KnownFamilies)
        {
            bool same = true;
            for (int i = 0; i < 4; i++)
                if (data[off + i] != fam[i]) { same = false; break; }
            if (same) return true;
        }
        return false;
    }

    private static bool IsPermutationSet(byte[] data, long off)
    {
        if (off + 0x1000 > data.LongLength) return false;
        var seen = new bool[256];
        for (int t = 0; t < 16; t++)
        {
            Array.Clear(seen);
            long baseOff = off + t * 256;
            for (int j = 0; j < 256; j++)
            {
                byte v = data[baseOff + j];
                if (seen[v]) return false;
                seen[v] = true;
            }
        }
        return true;
    }

    private static long VaToOffset(List<(string Name, long Va, long VSize, long Raw, long RawSize)> secs, ulong va, long fileLen)
    {
        foreach (var s in secs)
        {
            if ((long)va < s.Va || (long)va >= s.Va + Math.Max(s.VSize, s.RawSize)) continue;
            long off = s.Raw + ((long)va - s.Va);
            return off >= 0 && off < fileLen ? off : -1;
        }
        return -1;
    }

    private static List<(string Name, long Va, long VSize, long Raw, long RawSize)> ReadSections(byte[] d)
    {
        var list = new List<(string, long, long, long, long)>();
        if (d.Length < 0x40 || d[0] != (byte)'M' || d[1] != (byte)'Z') return list;
        int lfanew = BitConverter.ToInt32(d, 0x3C);
        if (lfanew <= 0 || lfanew + 24 > d.Length) return list;
        int nsec = BitConverter.ToUInt16(d, lfanew + 6);
        int optSize = BitConverter.ToUInt16(d, lfanew + 20);
        int off = lfanew + 24 + optSize;
        for (int i = 0; i < nsec; i++)
        {
            int p = off + i * 40;
            if (p + 40 > d.Length) break;
            var name = System.Text.Encoding.ASCII.GetString(d, p, 8).TrimEnd('\0');
            long vsize = BitConverter.ToUInt32(d, p + 8);
            long va = BitConverter.ToUInt32(d, p + 12);
            long rawSize = BitConverter.ToUInt32(d, p + 16);
            long rawPtr = BitConverter.ToUInt32(d, p + 20);
            if (rawSize <= 0) continue;
            list.Add((name, va, vsize, rawPtr, rawSize));
        }
        return list;
    }
}
