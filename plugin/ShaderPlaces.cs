using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;

namespace Lightwarden;

internal static class ShaderPlaces
{
    internal sealed class Found
    {
        public string Table = "", Game = "";
        public uint TableSum;
        public int Named, Same, Moved, Changed, Unsure, Gone;
        public readonly List<(uint New, uint Old)> Names = new();
        public readonly List<string> Notes = new();
        public double Ms;
    }
    private sealed class Want { public uint Crc, Shape; public byte Kind; public bool Alone; public int Number, Count; public (uint Selector, uint Pass)[] Passes = []; }
    private readonly record struct Seen(uint Crc, uint Shape, bool Weak);

    internal static byte[] Table()
    {
        using var z = new DeflateStream(new MemoryStream(Convert.FromBase64String(ShaderPlacesTable.Data)), CompressionMode.Decompress);
        var b = new byte[ShaderPlacesTable.Bytes];
        z.ReadExactly(b);
        return b;
    }

    /// <summary>Each shader of the table looked up in the game's files.</summary>
    internal static Found Look(byte[] table, string game, Func<string, byte[]?> file, CancellationToken stop)
    {
        var started = System.Diagnostics.Stopwatch.StartNew();
        var found = new Found { Game = game, TableSum = Crc(table) };
        var at = 0;
        uint U32() { at += 4; return BinaryPrimitives.ReadUInt32LittleEndian(table.AsSpan(at - 4)); }
        int U16() { at += 2; return BinaryPrimitives.ReadUInt16LittleEndian(table.AsSpan(at - 2)); }
        string Text() { var n = table[at++]; at += n; return Encoding.ASCII.GetString(table, at - n, n); }
        if (table.Length < 12 || U32() != 0x5053574Cu || U32() != 1) throw new InvalidDataException("not the table");
        found.Table = Text();
        var seen = new Dictionary<uint, List<Seen>>();
        var said = new Dictionary<uint, string>();
        var shape = new Dictionary<uint, uint>();
        for (int f = 0, files = U16(); f < files; f++)
        {
            var path = Text();
            var wants = new Want[U16()];
            for (var i = 0; i < wants.Length; i++)
            {
                var w = wants[i] = new Want { Crc = U32(), Shape = U32(), Kind = table[at++] };
                var n = table[at++];
                w.Alone = (n & 0x80) != 0;
                w.Number = U16(); w.Count = U16();
                w.Passes = new (uint, uint)[n & 0x7F];
                for (var k = 0; k < w.Passes.Length; k++) w.Passes[k] = (U32(), U32());
                shape[w.Crc] = w.Shape;
                if (!seen.ContainsKey(w.Crc)) seen[w.Crc] = new();
            }
            stop.ThrowIfCancellationRequested();
            var b = file(path);
            var name = path[(path.LastIndexOf('/') + 1)..];
            if (b == null) { foreach (var w in wants) said.TryAdd(w.Crc, name + " is gone"); continue; }
            var package = b.Length > 4 && b[0] == 'S' && b[1] == 'h' && b[2] == 'P' && b[3] == 'k' ? Package.Read(b) : null;
            List<(int At, int Size, int Kind)>? all = null;
            foreach (var w in wants)
            {
                (int At, int Size)? one = null;
                var weak = false;
                if (w.Alone)
                {
                    all ??= Blobs(b);
                    if (all.Count == 1) one = (all[0].At, all[0].Size); else said.TryAdd(w.Crc, $"{name} holds {all.Count} shaders now");
                }
                else if (package != null && w.Kind < 2)
                {
                    var list = w.Kind == 0 ? package.Vertex : package.Pixel;
                    var number = -1;
                    var two = false;
                    foreach (var (s, p) in w.Passes)
                        if (package.Passes.TryGetValue((ulong)s << 32 | p, out var u)) { var x = w.Kind == 0 ? u.V : u.P; two |= number >= 0 && x != number; number = x; }
                    if (two) { said.TryAdd(w.Crc, $"{name}: its passes don't use one shader any more"); continue; }
                    if (number < 0 && w.Count == list.Length) { number = w.Number; weak = true; }
                    if (number >= 0 && number < list.Length) one = list[number]; else said.TryAdd(w.Crc, $"{name}: none of its passes is there any more");
                }
                else
                {
                    all ??= Blobs(b);
                    var kind = w.Kind == 0 ? 1 : w.Kind == 1 ? 0 : -1;
                    var mine = all.Where(x => kind < 0 || x.Kind == kind).ToList();
                    weak = true;
                    if (w.Number < mine.Count) one = (mine[w.Number].At, mine[w.Number].Size); else said.TryAdd(w.Crc, $"{name}: not there any more");
                }
                if (one is not { } o) continue;
                var blob = b.AsSpan(o.At, o.Size);
                var crc = Crc(blob);
                seen[w.Crc].Add(new Seen(crc, crc == w.Crc ? w.Shape : ShapeKey(blob), weak));
            }
        }
        var names = new List<(uint New, uint Old)>();
        foreach (var (old, list) in seen)
        {
            found.Named++;
            var other = list.Where(x => x.Crc != old).ToList();
            if (list.Count == 0) { found.Gone++; found.Notes.Add($"{old:X8}: gone ({said.GetValueOrDefault(old, "?")})"); }
            else if (other.Count == 0) found.Same++;
            else if (other.Find(x => !x.Weak && (x.Shape != shape[old] || x.Shape == 0)) is { Crc: not 0 } c) { found.Changed++; found.Notes.Add($"{old:X8} -> {c.Crc:X8}: its build has changed"); }
            else if (other.Exists(x => x.Weak)) { found.Unsure++; found.Notes.Add($"{old:X8}: not sure which it is now"); }
            else { found.Moved++; foreach (var n in other.Select(x => x.Crc).Distinct()) names.Add((n, old)); }
        }
        foreach (var g in names.GroupBy(x => x.New))
            if (g.Count() == 1 && !seen.ContainsKey(g.Key)) found.Names.Add(g.First());
            else foreach (var x in g) { found.Moved--; found.Unsure++; found.Notes.Add($"{x.Old:X8} -> {x.New:X8}: that is another's too"); }
        found.Names.Sort((a, b) => a.New.CompareTo(b.New));
        found.Ms = started.Elapsed.TotalMilliseconds;
        return found;
    }

    private const int NameBytes = 24, HeadBytes = 8 + 2 * NameBytes + 8;
    internal static byte[] File(Found f)
    {
        var b = new byte[HeadBytes + 8 * f.Names.Count];
        BinaryPrimitives.WriteUInt32LittleEndian(b, 0x4E53574C);
        BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(4), 1);
        Encoding.ASCII.GetBytes(f.Game.AsSpan(0, Math.Min(f.Game.Length, NameBytes - 1)), b.AsSpan(8));
        Encoding.ASCII.GetBytes(f.Table.AsSpan(0, Math.Min(f.Table.Length, NameBytes - 1)), b.AsSpan(8 + NameBytes));
        BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(HeadBytes - 8), f.TableSum);
        BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(HeadBytes - 4), f.Names.Count);
        for (var i = 0; i < f.Names.Count; i++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(HeadBytes + 8 * i), f.Names[i].New);
            BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(HeadBytes + 4 + 8 * i), f.Names[i].Old);
        }
        return b;
    }
    /// <summary>Whether such a file is for this game and this table, and how many names it has (-1: it isn't).</summary>
    internal static int FileIsFor(byte[] b, string game, uint tableSum)
    {
        if (b.Length < HeadBytes || BinaryPrimitives.ReadUInt32LittleEndian(b) != 0x4E53574C || BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(4)) != 1) return -1;
        var n = BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(HeadBytes - 4));
        return Encoding.ASCII.GetString(b, 8, NameBytes).TrimEnd('\0') == game && BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(HeadBytes - 8)) == tableSum && n >= 0 && b.Length == HeadBytes + 8L * n ? n : -1;
    }

    internal sealed class Package
    {
        public (int At, int Size)[] Vertex = [], Pixel = [];
        public readonly Dictionary<ulong, (int V, int P)> Passes = new();

        public static Package? Read(byte[] b)
        {
            foreach (var head in (ReadOnlySpan<int>)[4, 3, 0, 1, 2, 5])
                foreach (var shader in (ReadOnlySpan<int>)[1, 0, 2])
                    foreach (var node in (ReadOnlySpan<int>)[2, 0, 1, 3, 4])
                        foreach (var pass in (ReadOnlySpan<int>)[3, 0, 1, 2, 4])
                            if (Try(b, head, shader, node, pass) is { } p) return p;
            return null;
        }
        private static Package? Try(byte[] b, int head, int shader, int node, int pass)
        {
            var p = new Package();
            var o = 12;
            var ok = true;
            uint U32() { if (o < 0 || o > b.Length - 4) { ok = false; return 0; } o += 4; return BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(o - 4)); }
            int U16() { if (o < 0 || o > b.Length - 2) { ok = false; return 0; } o += 2; return BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(o - 2)); }
            if (U32() != (uint)b.Length) return null;
            long blobs = U32(); U32();
            uint nv = U32(), np = U32(), mp = U32();
            int mpCount = U16(), mpDefaults = U16(), c0 = U16(); U16(); int c1 = U16(), c2 = U16(), c3 = U16(); U16();
            uint sys = U32(), scene = U32(), mat = U32(), nodes = U32(); U32();
            o += 4 * head;
            if (!ok || blobs > b.Length || nv > 100000 || np > 100000 || nodes > 1000000 || sys > 1000 || scene > 1000 || mat > 1000) return null;
            p.Vertex = new (int, int)[nv]; p.Pixel = new (int, int)[np];
            for (var k = 0; k < 2; k++)
            {
                var list = k == 0 ? p.Vertex : p.Pixel;
                for (var i = 0; i < list.Length; i++)
                {
                    if (o + 16 > blobs) return null;
                    long bo = U32(), bs = U32();
                    var res = U16() + U16() + U16() + U16();
                    o += 4 * shader;
                    if (o + 16L * res > blobs) return null;
                    o += 16 * res;
                    var before = k == 0 ? 8 : 0;
                    var at = blobs + bo + before;
                    if (at + 32 > b.Length || b[at] != 'D' || b[at + 1] != 'X' || b[at + 2] != 'B' || b[at + 3] != 'C') return null;
                    long size = BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan((int)at + 24));
                    if (size != bs - before || at + size > b.Length) return null;
                    list[i] = ((int)at, (int)size);
                }
            }
            if (o + 8L * mpCount > blobs) return null;
            o += 8 * mpCount;
            if (mpDefaults != 0) o += (int)Math.Min(mp, 1u << 20);
            o += 16 * (c0 + c1 + c2 + c3) + 8 * (int)(sys + scene + mat) + 8;
            var keys = 4 * (int)(sys + scene + mat + 2);
            for (var i = 0u; i < nodes; i++)
            {
                if (o + 24 > blobs) return null;
                uint selector = U32(), n = U32();
                if (n > 64) return null;
                ulong places = 0;
                var used = 0;
                for (var k = 0; k < 16; k++) { var x = b[o + k]; if (x == 0xFF) continue; if (x >= n || (places >> x & 1) != 0) return null; places |= 1ul << x; used++; }
                if (used != n) return null;
                o += 16 + 4 * node + keys;
                for (var k = 0u; k < n; k++)
                {
                    uint id = U32(), v = U32(), x = U32();
                    o += 4 * pass;
                    if (!ok || v >= Math.Max(nv, 1u) || x >= Math.Max(np, 1u)) return null;
                    p.Passes[(ulong)selector << 32 | id] = ((int)v, (int)x);
                }
            }
            return ok && blobs - o >= 0 && (blobs - o) % 8 == 0 ? p : null;
        }
    }
    private static List<(int At, int Size, int Kind)> Blobs(byte[] b)
    {
        var list = new List<(int, int, int)>();
        for (var i = 0; i + 32 <= b.Length;)
        {
            var n = b.AsSpan(i).IndexOf("DXBC"u8);
            if (n < 0) break;
            i += n;
            if (i + 32 > b.Length) break;
            var size = BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(i + 24));
            if (size > 32 && size <= b.Length - i && BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(i + 20)) == 1) { list.Add((i, (int)size, KindOf(b.AsSpan(i, (int)size)))); i += (int)size; } else i += 4;
        }
        return list;
    }
    private static int KindOf(ReadOnlySpan<byte> s) { var c = Chunk(s, "SHEX"u8); if (c.Length < 4) c = Chunk(s, "SHDR"u8); return c.Length < 4 ? -1 : (int)(BinaryPrimitives.ReadUInt32LittleEndian(c) >> 16); }
    private static ReadOnlySpan<byte> Chunk(ReadOnlySpan<byte> s, ReadOnlySpan<byte> name)
    {
        var n = BinaryPrimitives.ReadUInt32LittleEndian(s[28..]);
        for (var i = 0; i < n && 36 + 4 * i <= s.Length; i++)
        {
            var o = BinaryPrimitives.ReadUInt32LittleEndian(s[(32 + 4 * i)..]);
            if (o > s.Length - 8) return default;
            var c = BinaryPrimitives.ReadUInt32LittleEndian(s[((int)o + 4)..]);
            if (c > s.Length - o - 8) return default;
            if (s.Slice((int)o, 4).SequenceEqual(name)) return s.Slice((int)o + 8, (int)c);
        }
        return default;
    }

    private static readonly uint[] CrcTable = MakeCrc();
    private static uint[] MakeCrc()
    {
        var t = new uint[256];
        for (var i = 0u; i < 256; i++) { var c = i; for (var k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ c >> 1 : c >> 1; t[i] = c; }
        return t;
    }
    internal static uint Crc(ReadOnlySpan<byte> b) { var c = 0xFFFFFFFFu; foreach (var x in b) c = CrcTable[(c ^ x) & 0xFF] ^ c >> 8; return ~c; }
    internal static uint ShapeKey(ReadOnlySpan<byte> s)
    {
        try
        {
            var t = new List<byte>(4096);
            void C(char x) => t.Add((byte)x);
            void N(uint v) { foreach (var x in v.ToString(System.Globalization.CultureInfo.InvariantCulture)) t.Add((byte)x); }
            static uint R(ReadOnlySpan<byte> c, long o) => BinaryPrimitives.ReadUInt32LittleEndian(c[(int)o..]);
            void Name(ReadOnlySpan<byte> c, uint o) { if (o >= c.Length) return; var e = c[(int)o..].IndexOf((byte)0); var n = e < 0 ? c[(int)o..] : c.Slice((int)o, e); foreach (var x in n[..Math.Min(n.Length, 255)]) t.Add(x); }
            var kind = KindOf(s);
            C('K'); N(kind < 0 ? 255u : (uint)kind); C(';');
            for (var g = 0; g < 3; g++)
            {
                var c = Chunk(s, g == 0 ? "ISGN"u8 : g == 1 ? "OSGN"u8 : "PCSG"u8);
                int step = 24, skip = 0;
                if (c.IsEmpty) { c = Chunk(s, g == 0 ? "ISG1"u8 : g == 1 ? "OSG1"u8 : "PSG1"u8); step = 32; skip = 4; }
                if (c.IsEmpty && g == 1) { c = Chunk(s, "OSG5"u8); step = 28; skip = 4; }
                if (c.IsEmpty) continue;
                for (var i = 0u; i < R(c, 0); i++)
                {
                    var o = 8 + step * (long)i + skip;
                    C(g == 0 ? 'I' : g == 1 ? 'O' : 'Q'); Name(c, R(c, o)); C(','); N(R(c, o + 4)); C(','); N(R(c, o + 16)); C(','); N(c[(int)o + 20]); C(','); N(R(c, o + 12)); C(';');
                }
            }
            var d = Chunk(s, "RDEF"u8);
            if (!d.IsEmpty)
            {
                uint buffers = R(d, 0), atBuffers = R(d, 4), bound = R(d, 8), atBound = R(d, 12);
                var each = d[17] >= 5 ? 40 : 24;
                for (var i = 0u; i < buffers; i++)
                {
                    var o = atBuffers + 24L * i;
                    uint fields = R(d, o + 4), atFields = R(d, o + 8);
                    C('B'); Name(d, R(d, o)); C(','); N(R(d, o + 12)); C(';');
                    for (var j = 0u; j < fields; j++) { var v = atFields + each * (long)j; C('F'); Name(d, R(d, v)); C(','); N(R(d, v + 4)); C(','); N(R(d, v + 8)); C(';'); }
                }
                for (var i = 0u; i < bound; i++)
                {
                    var o = atBound + 32L * i;
                    C('R'); Name(d, R(d, o)); C(','); N(R(d, o + 4)); C(','); N(R(d, o + 20)); C(','); N(R(d, o + 24)); C(','); N(R(d, o + 12)); C(';');
                }
            }
            return Crc(System.Runtime.InteropServices.CollectionsMarshal.AsSpan(t));
        }
        catch (Exception e) when (e is ArgumentException or OverflowException or IndexOutOfRangeException) { return 0; }
    }
}
