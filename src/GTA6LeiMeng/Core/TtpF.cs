using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace LeiMeng.Core
{
    /// <summary>v1.8.0：GTA6 的 RDS5 纹理库（data\ttdb\**\*.ttpf）读写。</summary>
    public sealed class TtpTexture
    {
        public int Index;
        public ulong Hash;
        public int Width;
        public int Height;
        public int Mips;
        public int Dxgi;
        public int ArraySize;
        public int TileMode;
        public long VStart;
        public string Format => Dxgi switch { 70 or 71 or 72 => "BC1", 73 or 74 or 75 => "BC4", 76 or 77 or 78 => "BC5", 82 or 83 or 84 => "BC6H", 94 or 95 or 96 => "BC3", 97 or 98 or 99 => "BC7", _ => "dxgi" + Dxgi };
        public string Label => $"#{Index}\u00a0\u00a0{Width}x{Height}\u00a0\u00a0{Format}\u00a0\u00a0mip {Mips}\u00a0\u00a0hash {Hash:x16}";
        // v1.8.4：BC7（97/98/99）也放进来，编码交给 texconv
        public bool Patchable => Dxgi is 70 or 71 or 72 or 73 or 74 or 75 or 97 or 98 or 99;
    /// <summary>v1.8.0：mip0 落在 zlib/stored chunk 上才能写回（bcpack 压的写不了）</summary>
    public bool Supported;
    }

    public sealed class TtpChunk
    {
        public int Index;
        public long Off;
        public long End;
        public long VStart;
        public long VLen;
        public int Pad;
        public int Codec;
    }

    public struct TtpPlace
    {
        public int W, H;
        public long Off;
        public int Len;
        public int Pw, Ph;
        public int Ox, Oy;
    }

    /// <summary>RDS5 存储：chunk 表 + ETPF 纹理索引。只做 mip0 的原地替换（与 forge9 replace 同思路）。</summary>
    public sealed class TtpFStore : IDisposable
    {
        public const int CodecStored = 0x00;
        public const int CodecZlib = 0x20;

        static readonly Dictionary<int, int> ElemBytes = new()
        {
            {70,8},{71,8},{72,8},{73,16},{74,16},{75,16},{76,16},{77,16},{78,16},
            {79,8},{80,8},{81,8},{82,16},{83,16},{84,16},{87,4},{91,4},{28,4},{29,4},
            {94,16},{95,16},{96,16},{97,16},{98,16},{99,16},
        };

        readonly FileStream _fs;
        public string Path { get; }
        public long FileLength { get; }
        public long VSize { get; private set; }
        public long EtpfOffset { get; private set; }
        public List<TtpChunk> Chunks { get; } = new();
        public List<TtpTexture> Textures { get; } = new();

        TtpFStore(string path, FileStream fs)
        {
            Path = path;
            _fs = fs;
            FileLength = fs.Length;
        }

        public static TtpFStore Open(string path)
        {
            var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            var st = new TtpFStore(path, fs);
            st.Load();
            return st;
        }

        public void Dispose() => _fs.Dispose();

        byte[] Read(long off, int len)
        {
            if (off < 0 || len <= 0 || off + len > _fs.Length) return new byte[len];
            var buf = new byte[len];
            _fs.Position = off;
            int got = 0;
            while (got < len)
            {
                int n = _fs.Read(buf, got, len - got);
                if (n <= 0) break;
                got += n;
            }
            return buf;
        }

        static uint U32(byte[] b, int o) => BitConverter.ToUInt32(b, o);

        void Load()
        {
            var head = Read(0, 0x18);
            if (head[0] != (byte)'R' || head[1] != (byte)'D' || head[2] != (byte)'S' || head[3] != (byte)'5')
                throw new InvalidDataException(LeiMeng.Core.I18n.T("不是 RDS5 纹理库（magic ") + head[0].ToString("X2") + head[1].ToString("X2") + "）");
            int n = (int)U32(head, 4);
            VSize = (long)(U32(head, 8) | ((U32(head, 12) & 0xFF) << 32));
            EtpfOffset = (long)U32(head, 16) << 8;
            if (n < 2 || n > 4000000) throw new InvalidDataException(LeiMeng.Core.I18n.T("chunk 表长度异常：") + n);
            var tab = Read(0x18, n * 8);
            for (int i = 0; i < n - 1; i++)
            {
                uint a = U32(tab, i * 8), b = U32(tab, i * 8 + 4);
                uint a2 = U32(tab, (i + 1) * 8), b2 = U32(tab, (i + 1) * 8 + 4);
                long off = (long)(a & 0x3FFFFFF) << 8;
                long end = (long)(a2 & 0x3FFFFFF) << 8;
                long v = (long)(((a >> 30) | ((b & 0xFFFFF) << 2))) << 12;
                long v2 = (long)(((a2 >> 30) | ((b2 & 0xFFFFF) << 2))) << 12;
                Chunks.Add(new TtpChunk
                {
                    Index = i, Off = off, End = end, Pad = (int)((b >> 20) & 0xFFF),
                    VStart = v, VLen = Math.Max(0, v2 - v), Codec = (int)((a >> 24) & 0x3C),
                });
            }
            var et = Read(EtpfOffset, 16);
            if (et[0] != (byte)'E' || et[1] != (byte)'T' || et[2] != (byte)'P' || et[3] != (byte)'F')
                throw new InvalidDataException(LeiMeng.Core.I18n.T("ETPF 索引不在 ") + EtpfOffset.ToString("X") + LeiMeng.Core.I18n.T("（文件可能损坏）"));
            int t = (int)U32(et, 8);
            if (t < 0 || t > 2000000) throw new InvalidDataException(LeiMeng.Core.I18n.T("纹理数异常：") + t);
            var desc = Read(EtpfOffset + 16, 16 * t);
            var hashes = Read(EtpfOffset + 16 + 16L * t, (int)(8L * t));
            for (int i = 0; i < t; i++)
            {
                uint d0 = U32(desc, i * 16), d1 = U32(desc, i * 16 + 4), d2 = U32(desc, i * 16 + 8);
                Textures.Add(new TtpTexture
                {
                    Index = i,
                    Hash = BitConverter.ToUInt64(hashes, i * 8),
                    Width = (int)(d0 & 0x3FFF) + 1,
                    Height = (int)((d0 >> 14) & 0x3FFF) + 1,
                    Mips = (int)(d0 >> 28) + 1,
                    Dxgi = (int)((d1 & 0x3FF) >> 3),
                    ArraySize = (int)((d1 >> 10) & 0x3FF) + 1,
                    TileMode = (int)((d1 >> 24) & 0xF),
                    VStart = (long)(d2 & 0x1FFFFF) << 12,
                });
            }
            MarkSupported(this);
        }

        static void MarkSupported(TtpFStore st)
        {
            foreach (var tex in st.Textures)
            {
                if (!tex.Patchable) continue;
                tex.Supported = st.Mip0Writable(tex);
            }
        }

        public static int ElemOf(int dxgi) => ElemBytes.TryGetValue(dxgi, out int e) ? e : 16;

        static string PatternOf(int tileMode, int elem)
        {
            if (elem == 8) return tileMode == 0 ? "xyxxyyxyxyxyx" : "xyyxxyxyx";
            return tileMode == 0 ? "xyxyyxyxyxyx" : "yyxxyxyx";
        }

        static (int[] lx, int[] ly, int bw, int bh) TileLut(string pat)
        {
            int n = pat.Length;
            int cnt = 1 << n;
            var lx = new int[cnt];
            var ly = new int[cnt];
            int xs = 0;
            foreach (char c in pat) if (c == 'x') xs++;
            for (int j = 0; j < cnt; j++)
            {
                int x = 0, y = 0, xi = 0, yi = 0;
                for (int b = 0; b < n; b++)
                {
                    int bit = (j >> b) & 1;
                    if (pat[b] == 'x') { x |= bit << xi; xi++; }
                    else { y |= bit << yi; yi++; }
                }
                lx[j] = x; ly[j] = y;
            }
            return (lx, ly, 1 << xs, 1 << (n - xs));
        }

        static int[] UntileOrder(int n, int w, int h, string pat)
        {
            int bits = 0;
            while ((1 << bits) < n) bits++;
            if (n <= 1) bits = 0;
            int take = Math.Min(pat.Length, bits);
            string t = pat.Substring(0, take);
            var (lx, ly, tw, th) = TileLut(t);
            int tl = t.Length;
            int mask = (1 << tl) - 1;
            int tpr = Math.Max(1, (w + tw - 1) / tw);
            var order = new int[n];
            for (int i = 0; i < n; i++)
            {
                int k = i >> tl;
                int x = (k % tpr) * tw + lx[i & mask];
                int y = (k / tpr) * th + ly[i & mask];
                order[i] = (x < w && y < h) ? y * w + x : -1;
            }
            return order;
        }

        public static TtpPlace[] MipChain(int tileMode, int w, int h, int mips, int elem, out int total)
        {
            total = 0;
            if (w <= 0 || h <= 0 || mips < 1 || mips > 32) return null;
            string pat = PatternOf(tileMode, elem);
            var (_, _, bw, bh) = TileLut(pat);
            int tw = bw * 4, th = bh * 4;
            int tileBytes = bw * bh * elem;
            int maxTail = tileMode == 0 ? 12 : 8;
            (int x, int y) El(int i)
            {
                int a = Math.Max(1, w >> i), b = Math.Max(1, h >> i);
                return ((a + 3) / 4, (b + 3) / 4);
            }
            (int x, int y) Px(int i) => (Math.Max(1, w >> i), Math.Max(1, h >> i));
            int tail = mips;
            if (mips > 1)
            {
                for (int i = 0; i < mips; i++)
                {
                    var e = El(i);
                    if (e.x <= bw / 2 && e.y <= bh && mips - i <= maxTail) { tail = i; break; }
                }
            }
            int mw = 64 / elem, mh = 4;
            var lv = new TtpPlace[mips];
            long pos = 0;
            if (tail < mips)
            {
                pos = tileBytes;
                for (int i = tail; i < mips; i++)
                {
                    int slot = maxTail - 1 - (i - tail);
                    int at = slot > 6 ? (16 << slot) : (slot << 8);
                    int morton = at >> 8;
                    int mx = 0, my = 0;
                    for (int bit = 0; bit < 8; bit++)
                    {
                        my |= ((morton >> (2 * bit)) & 1) << bit;
                        mx |= ((morton >> (2 * bit + 1)) & 1) << bit;
                    }
                    int ox = mx * mw, oy = my * mh;
                    var e = El(i);
                    if (ox + e.x > bw || oy + e.y > bh) return null;
                    var p = Px(i);
                    lv[i] = new TtpPlace { W = p.x, H = p.y, Off = 0, Len = tileBytes, Pw = tw, Ph = th, Ox = ox * 4, Oy = oy * 4 };
                }
            }
            for (int i = tail - 1; i >= 0; i--)
            {
                var e = El(i);
                int nx = (e.x + bw - 1) / bw;
                int ny = (e.y + bh - 1) / bh;
                var p = Px(i);
                lv[i] = new TtpPlace { W = p.x, H = p.y, Off = pos, Len = nx * ny * tileBytes, Pw = nx * tw, Ph = ny * th, Ox = 0, Oy = 0 };
                pos += nx * ny * tileBytes;
            }
            total = (int)pos;
            return lv;
        }

        public TtpPlace? PlaceOf(TtpTexture tex, int level = 0)
        {
            var ch = MipChain(tex.TileMode, tex.Width, tex.Height, tex.Mips, ElemOf(tex.Dxgi), out _);
            if (ch == null || level >= ch.Length) return null;
            return ch[level];
        }

        public int ChunkAt(long va)
        {
            int lo = 0, hi = Chunks.Count;
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                if (Chunks[mid].VStart <= va) lo = mid + 1; else hi = mid;
            }
            return Math.Max(0, lo - 1);
        }

        public byte[] ChunkPlain(int i)
        {
            var c = Chunks[i];
            long len = c.End - c.Pad - c.Off;
            if (len <= 0) return null;
            var raw = Read(c.Off, (int)Math.Min(len, int.MaxValue));
            if (c.Codec == CodecZlib)
            {
                try
                {
                    using var ms = new MemoryStream(raw);
                    using var z = new ZLibStream(ms, CompressionMode.Decompress);
                    using var outMs = new MemoryStream();
                    z.CopyTo(outMs);
                    return outMs.ToArray();
                }
                catch { return null; }
            }
            if (c.Codec == CodecStored) return raw;
            return null;
        }

        public (byte[] blocks, TtpPlace place, int bw, int bh)? Gather(TtpTexture tex, int level = 0)
        {
            var p = PlaceOf(tex, level);
            if (p == null) return null;
            var pl = p.Value;
            var buf = new byte[pl.Len];
            int pos = 0;
            long va = tex.VStart + pl.Off;
            while (pos < pl.Len)
            {
                int ci = ChunkAt(va + pos);
                var c = Chunks[ci];
                long rel = va + pos - c.VStart;
                if (rel < 0 || rel >= c.VLen) throw new InvalidDataException(LeiMeng.Core.I18n.T("chunk 映射越界"));
                int take = (int)Math.Min(pl.Len - pos, c.VLen - rel);
                var plain = ChunkPlain(ci);
                if (plain == null) return null;
                Buffer.BlockCopy(plain, (int)rel, buf, pos, take);
                pos += take;
            }
            int elem = ElemOf(tex.Dxgi);
            var (blocks, bw, bh) = Detile(buf, pl, tex.TileMode, elem);
            return (blocks, pl, bw, bh);
        }

        static (byte[] blocks, int bw, int bh) Detile(byte[] data, TtpPlace place, int tileMode, int elem)
        {
            int pwb = place.Pw / 4, phb = place.Ph / 4;
            int n = data.Length / elem;
            var order = UntileOrder(n, pwb, phb, PatternOf(tileMode, elem));
            var lin = new byte[pwb * phb * elem];
            for (int i = 0; i < n; i++)
            {
                int d = order[i];
                if (d < 0) continue;
                Buffer.BlockCopy(data, i * elem, lin, d * elem, elem);
            }
            int bw = (place.W + 3) / 4, bh = (place.H + 3) / 4;
            int ox = place.Ox / 4, oy = place.Oy / 4;
            var outb = new byte[bw * bh * elem];
            for (int y = 0; y < bh; y++)
                Buffer.BlockCopy(lin, ((oy + y) * pwb + ox) * elem, outb, y * bw * elem, bw * elem);
            return (outb, bw, bh);
        }

        static void Retile(byte[] blocks, TtpPlace place, int tileMode, int elem, byte[] dst)
        {
            int pwb = place.Pw / 4, phb = place.Ph / 4;
            int n = dst.Length / elem;
            var order = UntileOrder(n, pwb, phb, PatternOf(tileMode, elem));
            var lin = new byte[pwb * phb * elem];
            for (int i = 0; i < n; i++)
            {
                int d = order[i];
                if (d < 0) continue;
                Buffer.BlockCopy(dst, i * elem, lin, d * elem, elem);
            }
            int bw = (place.W + 3) / 4, bh = (place.H + 3) / 4;
            int ox = place.Ox / 4, oy = place.Oy / 4;
            for (int y = 0; y < bh; y++)
                Buffer.BlockCopy(blocks, y * bw * elem, lin, ((oy + y) * pwb + ox) * elem, bw * elem);
            for (int i = 0; i < n; i++)
            {
                int d = order[i];
                if (d < 0) continue;
                Buffer.BlockCopy(lin, d * elem, dst, i * elem, elem);
            }
        }

        static byte[] ZBest(byte[] buf)
        {
            byte[] best = null;
            foreach (var lvl in new[] { CompressionLevel.SmallestSize, CompressionLevel.Optimal })
            {
                using var ms = new MemoryStream();
                using (var z = new ZLibStream(ms, lvl, true)) z.Write(buf, 0, buf.Length);
                var got = ms.ToArray();
                if (best == null || got.Length < best.Length) best = got;
            }
            return best;
        }

        static void SetPad(byte[] file, int ci, int pad)
        {
            int at = 0x18 + 8 * ci + 4;
            uint b = BitConverter.ToUInt32(file, at);
            b = (b & 0xFFFFFu) | ((uint)(pad & 0xFFF) << 20);
            BitConverter.GetBytes(b).CopyTo(file, at);
        }

        static void SetCodec(byte[] file, int ci, int codec)
        {
            int at = 0x18 + 8 * ci;
            uint a = BitConverter.ToUInt32(file, at);
            a = (a & ~(0x3Cu << 24)) | ((uint)(codec & 0x3C) << 24);
            BitConverter.GetBytes(a).CopyTo(file, at);
        }

        /// <summary>把已经编码好的 mip0 块写进一个副本。v1.8.2：独占的 bcpack chunk 可把压缩方式改成 zlib。</summary>
        public (bool ok, string message, long bytes) WriteMip0(TtpTexture tex, byte[] blocks, string outPath, bool allowCodecChange = false)
        {
            var p = PlaceOf(tex, 0);
            if (p == null) return (false, LeiMeng.Core.I18n.T("这条纹理没有可用的 mip 布局"), 0);
            var pl = p.Value;
            int elem = ElemOf(tex.Dxgi);
            int need = (pl.W + 3) / 4 * ((pl.H + 3) / 4) * elem;
            if (blocks.Length < need) return (false, LeiMeng.Core.I18n.F("块数据不足（{0} < {1}）", (blocks.Length), (need)), 0);
            var buf = new byte[pl.Len];
            int pos = 0;
            long va = tex.VStart + pl.Off;
            var patched = new Dictionary<int, byte[]>();
            var codecChange = new Dictionary<int, int>();
            while (pos < pl.Len)
            {
                int ci = ChunkAt(va + pos);
                var c = Chunks[ci];
                long rel = va + pos - c.VStart;
                if (rel < 0 || rel >= c.VLen) return (false, LeiMeng.Core.I18n.T("chunk 映射越界"), 0);
                int take = (int)Math.Min(pl.Len - pos, c.VLen - rel);
                byte[] plain = null;
                if (!patched.ContainsKey(ci))
                {
                    plain = ChunkPlain(ci);
                    if (plain == null)
                    {
                        bool whole = rel == 0 && take == pl.Len && c.VLen == pl.Len;
                        if (!(allowCodecChange && whole))
                            return (false, LeiMeng.Core.I18n.F("mip0 落在无法解码的 chunk #{0}（codec {1:X}）", (ci), (c.Codec)), 0);
                        plain = new byte[take];
                        codecChange[ci] = CodecZlib;
                    }
                }
                else plain = patched[ci];
                Buffer.BlockCopy(plain, (int)rel, buf, pos, take);
                patched[ci] = plain;
                pos += take;
            }
            Retile(blocks, pl, tex.TileMode, elem, buf);
            pos = 0;
            while (pos < pl.Len)
            {
                int ci = ChunkAt(va + pos);
                var c = Chunks[ci];
                long rel = va + pos - c.VStart;
                int take = (int)Math.Min(pl.Len - pos, c.VLen - rel);
                Buffer.BlockCopy(buf, pos, patched[ci], (int)rel, take);
                pos += take;
            }
            return Repack(patched, outPath, codecChange);
        }

        /// <summary>
        /// v1.26.0：一次替换多条纹理的 mip0，最后只整库重压一次。
        /// WriteMip0 每条都会把所有 chunk 解出来再全量 Repack（900 MB 库一次几秒），
        /// 批量换几十条时那样写就是几十次全库重压；这里把 patched 字典串起来复用。
        /// </summary>
        public (bool ok, string message, long bytes) WriteMany(List<(TtpTexture tex, byte[] blocks)> items, string outPath)
        {
            var patched = new Dictionary<int, byte[]>();
            var codecChange = new Dictionary<int, int>();
            foreach (var (tex, blocks) in items)
            {
                var p = PlaceOf(tex, 0);
                if (p == null) return (false, LeiMeng.Core.I18n.T("有纹理没有可用的 mip 布局"), 0);
                var pl = p.Value;
                int elem = ElemOf(tex.Dxgi);
                int need = (pl.W + 3) / 4 * ((pl.H + 3) / 4) * elem;
                if (blocks.Length < need) return (false, LeiMeng.Core.I18n.F("块数据不足（{0} < {1}）", (blocks.Length), (need)), 0);
                var buf = new byte[pl.Len];
                int pos = 0;
                long va = tex.VStart + pl.Off;
                while (pos < pl.Len)
                {
                    int ci = ChunkAt(va + pos);
                    var c = Chunks[ci];
                    long rel = va + pos - c.VStart;
                    if (rel < 0 || rel >= c.VLen) return (false, LeiMeng.Core.I18n.T("chunk 映射越界"), 0);
                    int take = (int)Math.Min(pl.Len - pos, c.VLen - rel);
                    if (!patched.TryGetValue(ci, out var plain))
                    {
                        plain = ChunkPlain(ci);
                        if (plain == null)
                        {
                            bool whole = rel == 0 && take == pl.Len && c.VLen == pl.Len;
                            if (!whole) return (false, LeiMeng.Core.I18n.F("mip0 落在无法解码的 chunk #{0}（codec {1:X}）", (ci), (c.Codec)), 0);
                            plain = new byte[take];
                            codecChange[ci] = CodecZlib;
                        }
                        patched[ci] = plain;
                    }
                    Buffer.BlockCopy(plain, (int)rel, buf, pos, take);
                    pos += take;
                }
                Retile(blocks, pl, tex.TileMode, elem, buf);
                pos = 0;
                while (pos < pl.Len)
                {
                    int ci = ChunkAt(va + pos);
                    var c = Chunks[ci];
                    long rel = va + pos - c.VStart;
                    int take = (int)Math.Min(pl.Len - pos, c.VLen - rel);
                    Buffer.BlockCopy(buf, pos, patched[ci], (int)rel, take);
                    pos += take;
                }
            }
            return Repack(patched, outPath, codecChange);
        }

        /// <summary>v1.8.0：原布局放不下时重排整库（数据区从 ETPF 之后开始，文件总长不变）。</summary>
        (bool ok, string message, long bytes) RepackLayout(Dictionary<int, byte[]> patched, string outPath)
        {
            int cnt = Chunks.Count;
            if (cnt == 0) return (false, LeiMeng.Core.I18n.T("没有 chunk 可写"), 0);
            int texCount = Textures.Count;
            long etpfLen = 16 + 16L * texCount + 8L * texCount;
            long etpfAt = EtpfOffset;
            int n = cnt + 1;

            var blobs = new byte[cnt][];
            var codecs = new int[cnt];
            for (int i = 0; i < cnt; i++)
            {
                var c = Chunks[i];
                if (patched.TryGetValue(i, out var plain))
                {
                    blobs[i] = ZBest(plain);
                    codecs[i] = CodecZlib;
                }
                else
                {
                    long len = c.End - c.Off - c.Pad;
                    if (len < 0) len = 0;
                    blobs[i] = Read(c.Off, (int)len);
                    codecs[i] = c.Codec;
                }
            }

            long cur = (0x18 + 8L * n + 0xFF) & ~0xFFL;
            if (cur < etpfAt + etpfLen) cur = (etpfAt + etpfLen + 0xFF) & ~0xFFL;
            var offs = new long[cnt];
            for (int i = 0; i < cnt; i++)
            {
                offs[i] = cur;
                cur = (cur + blobs[i].Length + 0xFF) & ~0xFFL;
            }
            long endData = offs[cnt - 1] + blobs[cnt - 1].Length;
            long total = Math.Max(FileLength, (endData + 0xFF) & ~0xFFL);

            var head = new byte[0x18 + 8 * n];
            head[0] = (byte)'R'; head[1] = (byte)'D'; head[2] = (byte)'S'; head[3] = (byte)'5';
            BitConverter.GetBytes((uint)n).CopyTo(head, 4);
            BitConverter.GetBytes((uint)(VSize & 0xFFFFFFFF)).CopyTo(head, 8);
            BitConverter.GetBytes((uint)((VSize >> 32) & 0xFF)).CopyTo(head, 12);
            BitConverter.GetBytes((uint)(etpfAt >> 8)).CopyTo(head, 16);
            for (int i = 0; i < cnt; i++)
            {
                long v12 = Chunks[i].VStart >> 12;
                uint a = (uint)((offs[i] >> 8) & 0x3FFFFFF) | ((uint)(codecs[i] & 0x3C) << 24) | ((uint)(v12 & 3) << 30);
                uint b = (uint)((v12 >> 2) & 0xFFFFF);
                BitConverter.GetBytes(a).CopyTo(head, 0x18 + 8 * i);
                BitConverter.GetBytes(b).CopyTo(head, 0x18 + 8 * i + 4);
            }
            {
                var lc = Chunks[cnt - 1];
                long v12 = (lc.VStart + lc.VLen) >> 12;
                uint a = (uint)((etpfAt >> 8) & 0x3FFFFFF) | ((uint)(v12 & 3) << 30);
                uint b = (uint)((v12 >> 2) & 0xFFFFF);
                BitConverter.GetBytes(a).CopyTo(head, 0x18 + 8 * cnt);
                BitConverter.GetBytes(b).CopyTo(head, 0x18 + 8 * cnt + 4);
            }

            var etpf = Read(etpfAt, (int)etpfLen);
            using (var w = new FileStream(outPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                w.SetLength(total);
                w.Write(head, 0, head.Length);
                for (int i = 0; i < cnt; i++)
                {
                    if (blobs[i].Length == 0) continue;
                    w.Position = offs[i];
                    w.Write(blobs[i], 0, blobs[i].Length);
                }
                w.Position = etpfAt;
                w.Write(etpf, 0, etpf.Length);
            }
            var fi = new FileInfo(outPath);
            return (true, LeiMeng.Core.I18n.F("已替换 {0} 个 chunk · 整库重排 {1} 段 · 文件长度 {2:N0} 字节", (patched.Count), (cnt), (fi.Length)), fi.Length);
        }

        /// <summary>v1.8.0：mip0 是否落在 zlib/stored chunk 上（bcpack 压的写不了）。</summary>
        bool Mip0Writable(TtpTexture tex)
        {
            var p = PlaceOf(tex, 0);
            if (p == null) return false;
            var pl = p.Value;
            long va = tex.VStart + pl.Off;
            int pos = 0;
            while (pos < pl.Len)
            {
                int ci = ChunkAt(va + pos);
                if (ci < 0 || ci >= Chunks.Count) return false;
                var c = Chunks[ci];
                long rel = va + pos - c.VStart;
                int take = (int)Math.Min(pl.Len - pos, Math.Max(1L, c.VLen - rel));
                if (c.Codec != CodecZlib && c.Codec != CodecStored)
                {
                    bool whole = rel == 0 && take == pl.Len && c.VLen == pl.Len;
                    if (!whole) return false;
                }
                pos += take;
            }
            return true;
        }
        (bool ok, string message, long bytes) Repack(Dictionary<int, byte[]> patched, string outPath, Dictionary<int, int> codecs = null)
        {
            var blobs = new Dictionary<int, byte[]>();
            foreach (var kv in patched)
            {
                var c = Chunks[kv.Key];
                var z = ZBest(kv.Value);
                bool changeCodec = codecs != null && codecs.ContainsKey(kv.Key);
                if (!changeCodec && c.Codec != CodecZlib && c.Codec != CodecStored) return (false, LeiMeng.Core.I18n.T("目标 chunk 不是 zlib/stored，改不了"), 0);
                if (z.Length > c.End - c.Off) return RepackLayout(patched, outPath);
                blobs[kv.Key] = z;
            }
            File.Copy(Path, outPath, true);
            using (var w = new FileStream(outPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                var head = new byte[0x18 + 8 * Chunks.Count];
                w.Position = 0;
                w.Read(head, 0, head.Length);
                foreach (var kv in blobs)
                {
                    var c = Chunks[kv.Key];
                    long span = c.End - c.Off;
                    var pad = new byte[span - kv.Value.Length];
                    w.Position = c.Off;
                    w.Write(kv.Value, 0, kv.Value.Length);
                    w.Write(pad, 0, pad.Length);
                    SetPad(head, kv.Key, pad.Length);
                    if (codecs != null && codecs.TryGetValue(kv.Key, out int ncodec)) SetCodec(head, kv.Key, ncodec);
                }
                w.Position = 0;
                w.Write(head, 0, head.Length);
            }
            var fi = new FileInfo(outPath);
            return (true, LeiMeng.Core.I18n.F("已替换 {0} 个 chunk · 文件长度 {1:N0} 字节（与原档一致）", (blobs.Count), (fi.Length)), fi.Length);
        }

        // ---- BC1 ----
        public static byte[] Bc1DecodeRgba(byte[] blocks, int bw, int bh)
        {
            int W = bw * 4;
            var outb = new byte[W * bh * 4 * 4];
            for (int bi = 0; bi < bw * bh; bi++)
            {
                ushort c0 = BitConverter.ToUInt16(blocks, bi * 8);
                ushort c1 = BitConverter.ToUInt16(blocks, bi * 8 + 2);
                uint idx = BitConverter.ToUInt32(blocks, bi * 8 + 4);
                int r0 = (c0 >> 11) & 0x1F, g0 = (c0 >> 5) & 0x3F, b0 = c0 & 0x1F;
                int r1 = (c1 >> 11) & 0x1F, g1 = (c1 >> 5) & 0x3F, b1 = c1 & 0x1F;
                var pa = (r0 << 3 | r0 >> 2, g0 << 2 | g0 >> 4, b0 << 3 | b0 >> 2);
                var pb = (r1 << 3 | r1 >> 2, g1 << 2 | g1 >> 4, b1 << 3 | b1 >> 2);
                var pal = new (int r, int g, int b)[4];
                pal[0] = pa; pal[1] = pb;
                if (c0 > c1)
                {
                    pal[2] = ((2 * pa.Item1 + pb.Item1) / 3, (2 * pa.Item2 + pb.Item2) / 3, (2 * pa.Item3 + pb.Item3) / 3);
                    pal[3] = ((pa.Item1 + 2 * pb.Item1) / 3, (pa.Item2 + 2 * pb.Item2) / 3, (pa.Item3 + 2 * pb.Item3) / 3);
                }
                else
                {
                    pal[2] = ((pa.Item1 + pb.Item1) / 2, (pa.Item2 + pb.Item2) / 2, (pa.Item3 + pb.Item3) / 2);
                    pal[3] = (0, 0, 0);
                }
                int x0 = (bi % bw) * 4, y0 = (bi / bw) * 4;
                for (int py = 0; py < 4; py++)
                    for (int px = 0; px < 4; px++)
                    {
                        int ci = (int)((idx >> (2 * (py * 4 + px))) & 3);
                        int o = ((y0 + py) * W + x0 + px) * 4;
                        outb[o] = (byte)pal[ci].r; outb[o + 1] = (byte)pal[ci].g; outb[o + 2] = (byte)pal[ci].b; outb[o + 3] = 255;
                    }
            }
            return outb;
        }

        static ushort Q565(int r, int g, int b) => (ushort)(((r >> 3) << 11) | ((g >> 2) << 5) | (b >> 3));

        /// <summary>RGBA 像素 → BC1 块（BC1 无 alpha，alpha 低于 128 的像素会被压成黑色）。</summary>
        public static byte[] Bc1Encode(byte[] rgba, int w, int h)
        {
            int bw = (w + 3) / 4, bh = (h + 3) / 4;
            var outb = new byte[bw * bh * 8];
            var px = new (int r, int g, int b)[16];
            for (int by = 0; by < bh; by++)
                for (int bx = 0; bx < bw; bx++)
                {
                    for (int y = 0; y < 4; y++)
                        for (int x = 0; x < 4; x++)
                        {
                            int sx = Math.Min(bx * 4 + x, w - 1), sy = Math.Min(by * 4 + y, h - 1);
                            int o = (sy * w + sx) * 4;
                            px[y * 4 + x] = (rgba[o], rgba[o + 1], rgba[o + 2]);
                        }
                    int loI = 0, hiI = 0, loS = int.MaxValue, hiS = int.MinValue;
                    for (int i = 0; i < 16; i++)
                    {
                        int s = px[i].r + px[i].g + px[i].b;
                        if (s < loS) { loS = s; loI = i; }
                        if (s > hiS) { hiS = s; hiI = i; }
                    }
                    ushort c0 = Q565(px[hiI].r, px[hiI].g, px[hiI].b);
                    ushort c1 = Q565(px[loI].r, px[loI].g, px[loI].b);
                    if (c0 == c1) c1 = (ushort)Math.Max(0, c0 - 1);
                    if (c0 < c1) { (c0, c1) = (c1, c0); }
                    int r0 = (c0 >> 11) & 0x1F, g0 = (c0 >> 5) & 0x3F, b0 = c0 & 0x1F;
                    int r1 = (c1 >> 11) & 0x1F, g1 = (c1 >> 5) & 0x3F, b1 = c1 & 0x1F;
                    var pal = new (int r, int g, int b)[4];
                    pal[0] = (r0 << 3 | r0 >> 2, g0 << 2 | g0 >> 4, b0 << 3 | b0 >> 2);
                    pal[1] = (r1 << 3 | r1 >> 2, g1 << 2 | g1 >> 4, b1 << 3 | b1 >> 2);
                    if (c0 > c1)
                    {
                        pal[2] = ((2 * pal[0].r + pal[1].r) / 3, (2 * pal[0].g + pal[1].g) / 3, (2 * pal[0].b + pal[1].b) / 3);
                        pal[3] = ((pal[0].r + 2 * pal[1].r) / 3, (pal[0].g + 2 * pal[1].g) / 3, (pal[0].b + 2 * pal[1].b) / 3);
                    }
                    else
                    {
                        pal[2] = ((pal[0].r + pal[1].r) / 2, (pal[0].g + pal[1].g) / 2, (pal[0].b + pal[1].b) / 2);
                        pal[3] = (0, 0, 0);
                    }
                    uint bits = 0;
                    for (int i = 0; i < 16; i++)
                    {
                        int best = 0, bd = int.MaxValue;
                        for (int j = 0; j < 4; j++)
                        {
                            int dr = px[i].r - pal[j].r, dg = px[i].g - pal[j].g, db = px[i].b - pal[j].b;
                            int dd = dr * dr + dg * dg + db * db;
                            if (dd < bd) { bd = dd; best = j; }
                        }
                        bits |= (uint)best << (2 * i);
                    }
                    int o2 = (by * bw + bx) * 8;
                    BitConverter.GetBytes(c0).CopyTo(outb, o2);
                    BitConverter.GetBytes(c1).CopyTo(outb, o2 + 2);
                    BitConverter.GetBytes(bits).CopyTo(outb, o2 + 4);
                }
            return outb;
        }
    }
}