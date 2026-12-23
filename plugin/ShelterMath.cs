using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Numerics;
using System.Text;

namespace Lightwarden;

internal static class ShelterMath
{
    public const float Cell = 0.5f;
    public const int TileN = 64;
    public const int Keep = 6;
    public const int Layers = 4;
    public const int Window = 512;
    public const int WindowTiles = Window / TileN;
    public const float FlatMin = 0.1f;
    public const int MergeSteps = 24;
    public const int RoomSteps = 48;
    public const float MaxSpan = 1024f;
    public const int WallN = TileN / 2;
    public const int Spans = 4;
    public const float WallSlope = 0.5f;
    public const float WallStep = 0.4f;
    public const float WallMost = 128f;

    /// <summary>A height as it is kept and sent.</summary>
    public static ushort Enc(float y)
    {
        var v = MathF.Round((y + 1024f) * 16f);
        var u = !(v >= 1f) ? 1 : v > 32767f ? 32767 : (int)v;
        return (ushort)(u * 2);
    }
    public static float Dec(ushort v) => (v >> 1) / 16f - 1024f;
    /// <summary>A model that is a tree, by its file's name (f1t0_t1_tree1).</summary>
    public static bool IsTree(string path)
    {
        var i = path.LastIndexOf('/');
        var n = i >= 0 ? path[(i + 1)..] : path;
        return n.Contains("tree", StringComparison.OrdinalIgnoreCase) || n.Contains("_tre", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>A tile while gathering.</summary>
    public sealed class Tile
    {
        public ushort[]? H;
        public ushort[]? Ground;
        public ushort[]? Wall;
        public ulong[]? WallAt;
        public ushort[]? Sent;
        public ushort[] Need() => H ??= new ushort[TileN * TileN * Keep];
        public ushort[] NeedGround() => Ground ??= new ushort[TileN * TileN];
        public ushort[] NeedWall() { WallAt ??= new ulong[TileN]; return Wall ??= new ushort[WallN * WallN * Spans * 2]; }
    }

    public static long Key(int tx, int tz) => ((long)tx << 32) | (uint)tz;
    public static (int X, int Z) At(long k) => ((int)(k >> 32), (int)(uint)k);

    private interface ICells { void Hit(int cx, int cz, float y); }
    private static void Fill<T>(Vector3 a, Vector3 b, Vector3 c, Vector3 n, int cx0, int cz0, int cx1, int cz1, ref T to, float grow = 0f) where T : struct, ICells
    {
        float x0 = MathF.Min(a.X, MathF.Min(b.X, c.X)), x1 = MathF.Max(a.X, MathF.Max(b.X, c.X));
        float z0 = MathF.Min(a.Z, MathF.Min(b.Z, c.Z)), z1 = MathF.Max(a.Z, MathF.Max(b.Z, c.Z));
        if (!(MathF.Abs(x0) < 1e5f && MathF.Abs(x1) < 1e5f && MathF.Abs(z0) < 1e5f && MathF.Abs(z1) < 1e5f)) return;
        float gab = -1e-5f, gbc = -1e-5f, gca = -1e-5f;
        if (grow > 0f)
        {
            x0 -= grow; x1 += grow; z0 -= grow; z1 += grow;
            gab -= grow * MathF.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Z - a.Z) * (b.Z - a.Z));
            gbc -= grow * MathF.Sqrt((c.X - b.X) * (c.X - b.X) + (c.Z - b.Z) * (c.Z - b.Z));
            gca -= grow * MathF.Sqrt((a.X - c.X) * (a.X - c.X) + (a.Z - c.Z) * (a.Z - c.Z));
        }
        cx0 = Math.Max(cx0, (int)MathF.Ceiling(x0 / Cell - 0.5f)); cx1 = Math.Min(cx1, (int)MathF.Floor(x1 / Cell - 0.5f));
        cz0 = Math.Max(cz0, (int)MathF.Ceiling(z0 / Cell - 0.5f)); cz1 = Math.Min(cz1, (int)MathF.Floor(z1 / Cell - 0.5f));
        var s = n.Y > 0f ? -1f : 1f;
        for (var cz = cz0; cz <= cz1; cz++)
        {
            var pz = (cz + 0.5f) * Cell;
            for (var cx = cx0; cx <= cx1; cx++)
            {
                var px = (cx + 0.5f) * Cell;
                if (s * ((b.X - a.X) * (pz - a.Z) - (b.Z - a.Z) * (px - a.X)) < gab ||
                    s * ((c.X - b.X) * (pz - b.Z) - (c.Z - b.Z) * (px - b.X)) < gbc ||
                    s * ((a.X - c.X) * (pz - c.Z) - (a.Z - c.Z) * (px - c.X)) < gca) continue;
                var y = a.Y - (n.X * (px - a.X) + n.Z * (pz - a.Z)) / n.Y;
                if (float.IsFinite(y)) to.Hit(cx, cz, y);
            }
        }
    }

    private struct ToTiles : ICells
    {
        public Dictionary<long, Tile> Tiles; public bool Ground; public int Hits;
        private long lastKey; private Tile? last;
        public Tile At(int tx, int tz)
        {
            var key = Key(tx, tz);
            if (last != null && key == lastKey) return last;
            if (!Tiles.TryGetValue(key, out last)) Tiles[key] = last = new Tile();
            lastKey = key;
            return last;
        }
        public void Hit(int cx, int cz, float y)
        {
            var t = At(cx >> 6, cz >> 6);
            var cell = (cz & 63) * TileN + (cx & 63);
            t.Sent = null;
            Hits++;
            if (Ground)
            {
                var g = t.NeedGround(); var e = Enc(y);
                var under = Math.Min(e, g[cell]);
                if (e > g[cell]) g[cell] = e;
                if (under != 0 && g[cell] - under >= RoomSteps) Add(t.Need(), cell * Keep, under);
            }
            else Add(t.Need(), cell * Keep, Enc(y));
        }
    }

    /// <summary>A model's meshes placed by M, into the tiles.</summary>
    public static int Rasterize(IReadOnlyList<(float[] Pos, uint[] Idx)> meshes, in Matrix4x4 M, bool ground, Dictionary<long, Tile> tiles,
                                (int X, int Z)? from = null, (int X, int Z)? to = null, bool walls = false, bool roofs = true)
    {
        var (tx0, tz0) = from ?? (-(1 << 20), -(1 << 20)); var (tx1, tz1) = to ?? (1 << 20, 1 << 20);
        var into = new ToTiles { Tiles = tiles, Ground = ground };
        foreach (var (pos, idx) in meshes)
        {
            var nv = pos.Length / 3;
            var w = new Vector3[nv];
            for (var v = 0; v < nv; v++) w[v] = Vector3.Transform(new Vector3(pos[v * 3], pos[v * 3 + 1], pos[v * 3 + 2]), M);
            for (var t = 0; t + 2 < idx.Length; t += 3)
            {
                uint i0 = idx[t], i1 = idx[t + 1], i2 = idx[t + 2];
                if (i0 >= nv || i1 >= nv || i2 >= nv) continue;
                var a = w[i0]; var b = w[i1]; var c = w[i2];
                var n = Vector3.Cross(b - a, c - a);
                var len = n.Length();
                if (!(len > 1e-9f) || !float.IsFinite(len)) continue;
                var up = MathF.Abs(n.Y);
                if (walls && up < WallSlope * len) Wall(a, b, c, len, ref into, tx0, tz0, tx1, tz1);
                if (!roofs || !(up >= FlatMin * len)) continue;
                if (!(MathF.Max(a.X, MathF.Max(b.X, c.X)) - MathF.Min(a.X, MathF.Min(b.X, c.X)) <= MaxSpan &&
                      MathF.Max(a.Z, MathF.Max(b.Z, c.Z)) - MathF.Min(a.Z, MathF.Min(b.Z, c.Z)) <= MaxSpan)) continue;
                Fill(a, b, c, n, tx0 * TileN, tz0 * TileN, tx1 * TileN + TileN - 1, tz1 * TileN + TileN - 1, ref into);
            }
        }
        return into.Hits;
    }

    private static void Wall(Vector3 a, Vector3 b, Vector3 c, float twice, ref ToTiles into, int tx0, int tz0, int tx1, int tz1)
    {
        float ab = Vector3.DistanceSquared(a, b), bc = Vector3.DistanceSquared(b, c), ca = Vector3.DistanceSquared(c, a);
        if (bc >= ab && bc >= ca) { (a, b, c) = (b, c, a); ab = bc; }
        else if (ca >= ab && ca >= bc) { (a, b, c) = (c, a, b); ab = ca; }
        var len = MathF.Sqrt(ab);
        if (!(len <= WallMost) || !(MathF.Abs(a.X) < 1e5f && MathF.Abs(a.Z) < 1e5f)) return;
        if (len < 0.35f) { Point((a + b + c) / 3f, ref into, tx0, tz0, tx1, tz1); return; }
        var rows = (int)MathF.Ceiling(twice / len / WallStep);
        if (rows < 1) rows = 1;
        for (var r = 0; r <= rows; r++)
        {
            var t = r / (float)rows;
            var p = Vector3.Lerp(a, c, t); var q = Vector3.Lerp(b, c, t);
            var k = (int)MathF.Ceiling(len * (1f - t) / WallStep);
            for (var i = 0; i <= k; i++) Point(k == 0 ? p : Vector3.Lerp(p, q, i / (float)k), ref into, tx0, tz0, tx1, tz1);
        }
        static void Point(Vector3 p, ref ToTiles into, int tx0, int tz0, int tx1, int tz1)
        {
            int cx = (int)MathF.Floor(p.X), cz = (int)MathF.Floor(p.Z);
            int tx = cx >> 5, tz = cz >> 5;
            if (tx < tx0 || tz < tz0 || tx > tx1 || tz > tz1) return;
            var t = into.At(tx, tz);
            AddWall(t.NeedWall(), ((cz & 31) * WallN + (cx & 31)) * Spans * 2, Enc(p.Y));
            t.WallAt![(int)MathF.Floor(p.Z / Cell) & 63] |= 1UL << ((int)MathF.Floor(p.X / Cell) & 63);
        }
    }

    /// <summary>(package 134) One more point of a wall in a cell's stretches (Spans pairs from at: lowest, highest; the used ones first).</summary>
    public static void AddWall(ushort[] w, int at, ushort e)
    {
        var hit = -1; var n = 0;
        for (; n < Spans; n++)
        {
            int lo = w[at + 2 * n], hi = w[at + 2 * n + 1];
            if (lo == 0) break;
            if (e < lo - MergeSteps || e > hi + MergeSteps) continue;
            if (hit < 0)
            {
                if (e >= lo && e <= hi) return;
                if (e < lo) w[at + 2 * n] = e; else w[at + 2 * n + 1] = e;
                hit = n;
                continue;
            }
            w[at + 2 * hit] = (ushort)Math.Min((int)w[at + 2 * hit], lo); w[at + 2 * hit + 1] = (ushort)Math.Max((int)w[at + 2 * hit + 1], hi);
            var end = n; while (end + 1 < Spans && w[at + 2 * (end + 1)] != 0) end++;
            w[at + 2 * n] = w[at + 2 * end]; w[at + 2 * n + 1] = w[at + 2 * end + 1];
            w[at + 2 * end] = w[at + 2 * end + 1] = 0;
            return;
        }
        if (hit >= 0) return;
        if (n < Spans) { w[at + 2 * n] = w[at + 2 * n + 1] = e; return; }
        var best = 0; var off = int.MaxValue;
        for (var i = 0; i < Spans; i++)
        {
            var d = e < w[at + 2 * i] ? w[at + 2 * i] - e : e - w[at + 2 * i + 1];
            if (d < off) { off = d; best = i; }
        }
        if (e < w[at + 2 * best]) w[at + 2 * best] = e; else w[at + 2 * best + 1] = e;
    }

    /// <summary>One more surface in a cell (its Keep places from at, highest first).</summary>
    public static void Add(ushort[] h, int at, ushort e)
    {
        var n = 0;
        while (n < Keep && h[at + n] != 0)
        {
            var d = h[at + n] - e;
            if (d is >= -MergeSteps and <= MergeSteps)
            {
                if (e < h[at + n]) h[at + n] = e;
                return;
            }
            n++;
        }
        if (n == Keep)
        {
            Span<ushort> all = stackalloc ushort[Keep + 1];
            var k = 0; var put = false;
            for (var i = 0; i < Keep; i++) { if (!put && e > h[at + i]) { all[k++] = e; put = true; } all[k++] = h[at + i]; }
            if (!put) all[k] = e;
            var worst = 1; var room = int.MaxValue;
            for (var i = 1; i < Keep; i++) { var r = all[i] - all[i + 1]; if (r < room) { room = r; worst = i; } }
            for (int i = 0, o = 0; i <= Keep; i++) if (i != worst) h[at + o++] = all[i];
            return;
        }
        var j = n;
        while (j > 0 && h[at + j - 1] < e) { h[at + j] = h[at + j - 1]; j--; }
        h[at + j] = e;
    }

    /// <summary>What is sent of a tile.</summary>
    public static ushort[] Compact(Tile t)
    {
        if (t.Sent != null) return t.Sent;
        if (t.H == null) return t.Sent = Array.Empty<ushort>();
        var o = new ushort[TileN * TileN * Layers];
        var any = false;
        Span<ushort> keep = stackalloc ushort[Keep];
        for (var cell = 0; cell < TileN * TileN; cell++)
        {
            var g = t.Ground != null ? t.Ground[cell] : (ushort)0;
            var k = 0;
            for (var i = 0; i < Keep; i++)
            {
                var e = t.H[cell * Keep + i];
                if (e == 0) break;
                var below = i + 1 < Keep ? t.H[cell * Keep + i + 1] : (ushort)0;
                if (g != 0 && g < e && g > below) below = g;
                if (below != 0 && e - below < RoomSteps) continue;
                if (g != 0 && e <= g + MergeSteps) continue;
                keep[k++] = e;
            }
            if (k == 0) continue;
            any = true;
            if (k <= Layers) for (var i = 0; i < k; i++) o[cell * Layers + i] = keep[i];
            else
            {
                o[cell * Layers] = keep[0];
                for (var i = 1; i < Layers; i++) o[cell * Layers + i] = keep[k - Layers + i];
            }
        }
        return t.Sent = any ? o : Array.Empty<ushort>();
    }

    /// <summary>The window of WindowTiles x WindowTiles tiles from (tx0, tz0), rows by z.</summary>
    public static int Assemble(Dictionary<long, Tile> tiles, int tx0, int tz0, ushort[] window)
    {
        Array.Clear(window);
        var n = 0;
        for (var j = 0; j < WindowTiles; j++)
            for (var i = 0; i < WindowTiles; i++)
            {
                if (!tiles.TryGetValue(Key(tx0 + i, tz0 + j), out var t)) continue;
                var s = Compact(t);
                if (s.Length == 0) continue;
                n++;
                for (var r = 0; r < TileN; r++)
                    Array.Copy(s, r * TileN * Layers, window, ((j * TileN + r) * Window + i * TileN) * Layers, TileN * Layers);
            }
        return n;
    }

    /// <summary>(package 133) The window without what is too narrow for a roof (a beam, a rope, a post, under about 1.5 m across), into o.</summary>
    public static void DropNarrow(ushort[] w, ushort[] o)
    {
        const int three = 3 * 16;
        Array.Copy(w, o, w.Length);
        for (var z = 2; z < Window - 2; z++)
            for (var x = 2; x < Window - 2; x++)
            {
                var c = (z * Window + x) * Layers;
                for (var k = 0; k < Layers; k++)
                {
                    int v = w[c + k] >> 1;
                    if (v == 0) continue;
                    var least = v - three;
                    for (var m = k + 1; m < Layers; m++) if (w[c + m] != 0) { least = Math.Min(least, (w[c + m] >> 1) + three); break; }
                    int far = 0, near = 0;
                    for (var dz = -1; dz <= 1; dz++)
                        for (var dx = -1; dx <= 1; dx++)
                        {
                            if (dx == 0 && dz == 0) continue;
                            if (Reaches(w, c + (dz * 2 * Window + dx * 2) * Layers, least)) far++;
                            if (Reaches(w, c + (dz * Window + dx) * Layers, least)) near++;
                        }
                    if (far < 3 && near < 8) o[c + k] = 0;
                }
            }
    }
    private static bool Reaches(ushort[] w, int c, int least)
    {
        for (var i = 0; i < Layers; i++) if ((w[c + i] >> 1) >= least && w[c + i] != 0) return true;
        return false;
    }

    /// <summary>A part's water, placed in the world.</summary>
    public sealed class Water
    {
        public Vector3[] P = Array.Empty<Vector3>();
        public uint[] Idx = Array.Empty<uint>();
        public float X0 = float.MaxValue, Z0 = float.MaxValue, X1 = float.MinValue, Z1 = float.MinValue;
        public static Water? Of(IReadOnlyList<(float[] Pos, uint[] Idx)> meshes, in Matrix4x4 M)
        {
            var p = new List<Vector3>(); var ix = new List<uint>(); var o = new Water();
            foreach (var (pos, idx) in meshes)
            {
                var first = (uint)p.Count; var nv = (uint)(pos.Length / 3);
                for (var v = 0; v < nv; v++) p.Add(Vector3.Transform(new Vector3(pos[v * 3], pos[v * 3 + 1], pos[v * 3 + 2]), M));
                for (var t = 0; t + 2 < idx.Length; t += 3)
                {
                    if (idx[t] >= nv || idx[t + 1] >= nv || idx[t + 2] >= nv) continue;
                    ix.Add(first + idx[t]); ix.Add(first + idx[t + 1]); ix.Add(first + idx[t + 2]);
                }
            }
            if (ix.Count == 0) return null;
            foreach (var v in p)
            {
                if (!float.IsFinite(v.X + v.Y + v.Z)) return null;
                o.X0 = MathF.Min(o.X0, v.X); o.X1 = MathF.Max(o.X1, v.X); o.Z0 = MathF.Min(o.Z0, v.Z); o.Z1 = MathF.Max(o.Z1, v.Z);
            }
            o.P = p.ToArray(); o.Idx = ix.ToArray();
            return o;
        }
    }

    private struct ToWater : ICells
    {
        public ushort[] O; public int X0, Z0;
        public void Hit(int cx, int cz, float y)
        {
            ref var o = ref O[(cz - Z0) * Window + (cx - X0)];
            var e = Enc(y);
            if (e > o) o = e;
        }
    }

    /// <summary>((package 135) the water counts this much wider than it is: by the cells' middles alone, narrow streams had gaps and every stream's edges kept their snow: a third to a half of a 30 cm channel's bed, a tenth of a 1 m stream's).</summary>
    public const float WaterGrow = 0.25f;

    /// <summary>The water over each cell of the window from the cell (cx0, cz0).</summary>
    public static int DrawWater(IReadOnlyList<Water> all, int cx0, int cz0, ushort[] o)
    {
        Array.Clear(o);
        var into = new ToWater { O = o, X0 = cx0, Z0 = cz0 };
        float wx0 = cx0 * Cell - WaterGrow, wz0 = cz0 * Cell - WaterGrow, wx1 = (cx0 + Window) * Cell + WaterGrow, wz1 = (cz0 + Window) * Cell + WaterGrow;
        foreach (var w in all)
        {
            if (w.X1 < wx0 || w.X0 > wx1 || w.Z1 < wz0 || w.Z0 > wz1) continue;
            for (var t = 0; t + 2 < w.Idx.Length; t += 3)
            {
                var a = w.P[w.Idx[t]]; var b = w.P[w.Idx[t + 1]]; var c = w.P[w.Idx[t + 2]];
                if ((a.X < wx0 && b.X < wx0 && c.X < wx0) || (a.X > wx1 && b.X > wx1 && c.X > wx1) ||
                    (a.Z < wz0 && b.Z < wz0 && c.Z < wz0) || (a.Z > wz1 && b.Z > wz1 && c.Z > wz1)) continue;
                var n = Vector3.Cross(b - a, c - a);
                var len = n.Length();
                if (!(len > 1e-9f) || !float.IsFinite(len) || !(MathF.Abs(n.Y) >= FlatMin * len)) continue;
                Fill(a, b, c, n, cx0, cz0, cx0 + Window - 1, cz0 + Window - 1, ref into, WaterGrow);
            }
        }
        var k = 0;
        foreach (var v in o) if (v != 0) k++;
        return k;
    }

    /// <summary>A placed part's name for the map.</summary>
    public static ulong PartHash(string path, Vector3 p, Quaternion r, Vector3 s)
    {
        var h = 14695981039346656037UL;
        void Mix(ulong v) { h ^= v; h *= 1099511628211UL; }
        foreach (var c in path) Mix(char.ToLowerInvariant(c));
        void F(float v, float q) => Mix(unchecked((ulong)(long)MathF.Round(v * q)));
        F(p.X, 100f); F(p.Y, 100f); F(p.Z, 100f);
        var sg = r.W < 0f || (r.W == 0f && r.Y < 0f) ? -1f : 1f;
        F(sg * r.X, 500f); F(sg * r.Y, 500f); F(sg * r.Z, 500f); F(sg * r.W, 500f);
        F(s.X, 500f); F(s.Y, 500f); F(s.Z, 500f);
        return h;
    }

    private const uint FileMagic = 0x4653574C;
    public const int FileVersion = 3;
    public const float WaterPart = -2f;

    public static void Save(Stream to, string game, uint zone, Dictionary<long, Tile> tiles, Dictionary<ulong, Vector4> parts)
    {
        using var z = new DeflateStream(to, CompressionLevel.Optimal, true);
        using var w = new BinaryWriter(z, Encoding.UTF8, true);
        w.Write(FileMagic); w.Write(FileVersion); w.Write(game); w.Write(zone);
        w.Write(parts.Count);
        foreach (var (k, p) in parts) { w.Write(k); w.Write(p.X); w.Write(p.Y); w.Write(p.Z); w.Write(p.W); }
        w.Write(tiles.Count);
        foreach (var (k, t) in tiles)
        {
            w.Write(k);
            w.Write((byte)((t.H != null ? 1 : 0) | (t.Ground != null ? 2 : 0) | (t.Wall != null ? 4 : 0)));
            if (t.H != null) w.Write(System.Runtime.InteropServices.MemoryMarshal.AsBytes<ushort>(t.H));
            if (t.Ground != null) w.Write(System.Runtime.InteropServices.MemoryMarshal.AsBytes<ushort>(t.Ground));
            if (t.Wall != null)
            {
                w.Write(System.Runtime.InteropServices.MemoryMarshal.AsBytes<ushort>(t.Wall));
                foreach (var b in t.WallAt!) w.Write(b);
            }
        }
        w.Write(FileMagic);
    }

    /// <summary>False: not this game's version, not this zone's, or not whole (nothing is taken from it).</summary>
    public static bool Load(Stream from, string game, uint zone, Dictionary<long, Tile> tiles, Dictionary<ulong, Vector4> parts)
    {
        tiles.Clear(); parts.Clear();
        var ok = false;
        try
        {
            using var z = new DeflateStream(from, CompressionMode.Decompress, true);
            using var r = new BinaryReader(z, Encoding.UTF8, true);
            if (r.ReadUInt32() != FileMagic || r.ReadInt32() != FileVersion || r.ReadString() != game || r.ReadUInt32() != zone) return false;
            var np = r.ReadInt32();
            if (np is < 0 or > 1_000_000) return false;
            for (var i = 0; i < np; i++) { var k = r.ReadUInt64(); parts[k] = new Vector4(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); }
            var nt = r.ReadInt32();
            if (nt is < 0 or > 20_000) return false;
            for (var i = 0; i < nt; i++)
            {
                var k = r.ReadInt64(); var f = r.ReadByte();
                var t = new Tile();
                if ((f & 1) != 0) Get(r, t.Need());
                if ((f & 2) != 0) Get(r, t.NeedGround());
                if ((f & 4) != 0) { Get(r, t.NeedWall()); for (var b = 0; b < TileN; b++) t.WallAt![b] = r.ReadUInt64(); }
                tiles[k] = t;
            }
            ok = r.ReadUInt32() == FileMagic;
        }
        catch { ok = false; }
        finally { if (!ok) { tiles.Clear(); parts.Clear(); } }
        return ok;

        static void Get(BinaryReader r, ushort[] a)
        {
            var b = System.Runtime.InteropServices.MemoryMarshal.AsBytes(a.AsSpan());
            while (b.Length > 0) { var n = r.Read(b); if (n <= 0) throw new EndOfStreamException(); b = b[n..]; }
        }
    }

    public static bool Over(ushort[] window, int cx, int cz, float y, float lo, float hi)
    {
        if (cx < 0 || cz < 0 || cx >= Window || cz >= Window) return false;
        for (var i = 0; i < Layers; i++)
        {
            var e = window[(cz * Window + cx) * Layers + i];
            if (e == 0) continue;
            var h = Dec(e);
            if (h > y + lo && h < y + hi) return true;
        }
        return false;
    }
}
