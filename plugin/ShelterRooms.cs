using System;
using System.Collections.Generic;

namespace Lightwarden;

internal sealed class ShelterRooms
{
    public const int N = ShelterMath.Window / 2;
    public const int W = ShelterMath.Window;
    public const int Most = 4;
    public const int Sent = 2;
    public const float Reach = 1.2f;
    public const float Open0 = 0.04f, Open1 = 0.16f;
    public const float PostShuts = 0.4f;
    private const int M1 = 32, TwoM = 2 * M1, FourM = 4 * M1, SixM = 6 * M1;
    private const int UnderRoof = M1 / 2, UnderGround = M1;

    private readonly ushort[] top = new ushort[N * N * Most], floor = new ushort[N * N * Most], open = new ushort[N * N];
    private readonly ushort[] wall = new ushort[N * N * ShelterMath.Spans * 2];
    private readonly float[] air = new float[N * N * Most];
    private readonly float[] side = new float[N * N * Most];
    private readonly bool[] walled = new bool[N * N];
    private readonly ushort[] post = new ushort[N * N * 2];
    private readonly ushort[] top5 = new ushort[W * W * Most], floor5 = new ushort[W * W * Most], open5 = new ushort[W * W], ground5 = new ushort[W * W];
    private readonly short[] air5 = new short[W * W * Most];
    private readonly bool[] wall5 = new bool[W * W];
    private const short Unknown = -1, Blocked = -2;
    public int Count { get; private set; }

    /// <summary>Window: the map as sent (its surfaces are roofs; what is too narrow for one is out: DropNarrow).</summary>
    public int Make(Dictionary<long, ShelterMath.Tile> tiles, int tx0, int tz0, ushort[] window, float camY, ushort[] o)
    {
        Array.Clear(top); Array.Clear(floor); Array.Clear(open); Array.Clear(wall); Array.Clear(air);
        Array.Clear(top5); Array.Clear(floor5); Array.Clear(open5); Array.Clear(ground5); Array.Clear(wall5);
        Split(tiles, tx0, tz0, window);
        Look();
        Smooth(); Smooth();
        Refine();
        return Pack(camY, o);
    }

    private void Split(Dictionary<long, ShelterMath.Tile> tiles, int tx0, int tz0, ushort[] window)
    {
        const int half = ShelterMath.WallN, L = ShelterMath.Layers;
        Span<ushort> t = stackalloc ushort[4 * Most], f = stackalloc ushort[4 * Most], op = stackalloc ushort[4];
        Span<int> k = stackalloc int[4];
        for (var tj = 0; tj < ShelterMath.WindowTiles; tj++)
            for (var ti = 0; ti < ShelterMath.WindowTiles; ti++)
            {
                if (!tiles.TryGetValue(ShelterMath.Key(tx0 + ti, tz0 + tj), out var tile)) continue;
                for (var j = 0; j < half; j++)
                {
                    if (tile.Wall != null)
                        Array.Copy(tile.Wall, j * half * ShelterMath.Spans * 2, wall, ((tj * half + j) * N + ti * half) * ShelterMath.Spans * 2,
                                   half * ShelterMath.Spans * 2);
                    for (var i = 0; i < half; i++)
                    {
                        var best = 0;
                        for (var q = 0; q < 4; q++)
                        {
                            int sx = i * 2 + (q & 1), sz = j * 2 + (q >> 1);
                            var at = ((tj * ShelterMath.TileN + sz) * W + ti * ShelterMath.TileN + sx) * L;
                            k[q] = Column(tile, sz * ShelterMath.TileN + sx, window.AsSpan(at, L), t.Slice(q * Most, Most), f.Slice(q * Most, Most), out op[q]);
                            if (k[q] > k[best]) best = q;
                            var c5 = at / L;
                            open5[c5] = op[q];
                            ground5[c5] = tile.Ground != null ? tile.Ground[sz * ShelterMath.TileN + sx] : (ushort)0;
                            wall5[c5] = tile.WallAt != null && (tile.WallAt[sz] >> sx & 1UL) != 0;
                            for (var a = 0; a < k[q]; a++)
                            {
                                top5[c5 * Most + a] = t[q * Most + a];
                                floor5[c5 * Most + a] = f[q * Most + a] != 0 ? f[q * Most + a] : (ushort)Math.Max(t[q * Most + a] - SixM, 2);
                            }
                        }
                        var cell = (tj * half + j) * N + ti * half + i;
                        open[cell] = Math.Min(Math.Min(op[0], op[1]), Math.Min(op[2], op[3]));
                        var n = 0;
                        for (var a = 0; a < k[best]; a++)
                        {
                            int y = t[best * Most + a], under = f[best * Most + a] != 0 ? f[best * Most + a] : y - SixM;
                            var two = false; var lo = f[best * Most + a];
                            for (var q = 0; q < 4; q++)
                                for (var b = 0; q != best && b < k[q]; b++)
                                {
                                    int y2 = t[q * Most + b], under2 = f[q * Most + b] != 0 ? f[q * Most + b] : y2 - SixM;
                                    two |= 2 * (Math.Min(y, y2) - Math.Max(under, under2)) >= y - under;
                                    if (Math.Abs(y2 - y) <= TwoM && f[q * Most + b] != 0 && lo != 0) lo = Math.Min(lo, f[q * Most + b]);
                                }
                            if (!two) continue;
                            top[cell * Most + n] = (ushort)y;
                            floor[cell * Most + n] = lo != 0 ? lo : (ushort)Math.Max(y - SixM, 2);
                            n++;
                        }
                    }
                }
            }
    }

    private static int Column(ShelterMath.Tile tile, int cell, ReadOnlySpan<ushort> kept, Span<ushort> top, Span<ushort> floor, out ushort open)
    {
        Span<ushort> s = stackalloc ushort[ShelterMath.Keep + 1];
        var n = 0;
        var g = tile.Ground != null ? tile.Ground[cell] : (ushort)0;
        var put = g == 0;
        if (tile.H != null)
            for (var i = 0; i < ShelterMath.Keep; i++)
            {
                var e = tile.H[cell * ShelterMath.Keep + i];
                if (e == 0) break;
                if (!put && g > e) { s[n++] = g; put = true; }
                s[n++] = e;
            }
        if (!put) s[n++] = g;
        open = 0;
        var k = 0; var covered = false;
        for (var i = 0; i < n; i++)
        {
            if (!(i + 1 >= n || s[i] - s[i + 1] >= ShelterMath.RoomSteps) || !Roof(s[i], g, kept)) continue;
            if (i + 1 >= n && (s[i] == g || k > 0)) break;
            if (!covered) { open = s[i]; covered = true; }
            if (k >= Most) break;
            var f = i + 1;
            while (f + 1 < n && !(s[f] - s[f + 1] >= ShelterMath.RoomSteps && Roof(s[f], g, kept))) f++;
            top[k] = s[i]; floor[k] = f < n ? s[f] : (ushort)0;
            k++;
        }
        if (!covered && n > 0) open = s[n - 1];
        return k;

        static bool Roof(ushort e, ushort g, ReadOnlySpan<ushort> kept)
        {
            if (g != 0 && e <= g) return true;
            foreach (var v in kept) if (v == e) return true;
            return false;
        }
    }

    private float Cover(int cell, int lo, int hi)
    {
        if (!walled[cell]) return 0f;
        var sum = 0;
        for (int i = 0, at = cell * ShelterMath.Spans * 2; i < ShelterMath.Spans; i++, at += 2)
        {
            if (wall[at] == 0) break;
            sum += Math.Max(0, Math.Min(hi, (int)wall[at + 1]) - Math.Max(lo, (int)wall[at]));
        }
        return Math.Min(1f, sum / (float)Math.Max(hi - lo, 1));
    }

    private float Shut(int cell, int lo, int hi)
    {
        var c = Cover(cell, lo, hi);
        if (c > 0f && post[cell * 2] != 0 && 2 * (Math.Min(hi, (int)post[cell * 2 + 1]) - Math.Max(lo, (int)post[cell * 2])) >= hi - lo) c *= PostShuts;
        return c;
    }

    private void Posts()
    {
        Array.Clear(post);
        for (var z = 2; z < N - 2; z++)
            for (var x = 2; x < N - 2; x++)
            {
                var a = z * N + x;
                if (!walled[a]) continue;
                for (var r = a * Most; r <= a * Most + Most; r++)
                {
                    var air = r == a * Most + Most || top[r] == 0;
                    int lo = air ? open[a] : floor[r], hi = Math.Min(air ? int.MaxValue : top[r], lo + FourM);
                    if (lo != 0 && hi - lo >= M1 && Cover(a, lo, hi) >= 0.3f && Alone(x, z, lo, hi)) { post[a * 2] = (ushort)lo; post[a * 2 + 1] = (ushort)Math.Min(hi, 65535); break; }
                    if (air) break;
                }
            }
    }
    private static readonly (int W, int H, int X, int Z)[] Blocks =
        { (1, 1, 0, 0), (2, 1, 0, 0), (2, 1, 1, 0), (1, 2, 0, 0), (1, 2, 0, 1), (2, 2, 0, 0), (2, 2, 1, 0), (2, 2, 0, 1), (2, 2, 1, 1) };
    private bool Alone(int x, int z, int lo, int hi)
    {
        foreach (var (w, h, dx, dz) in Blocks)
        {
            int x0 = x - dx, z0 = z - dz;
            var goes = false;
            for (var j = -1; j <= h && !goes; j++)
                for (var i = -1; i <= w && !goes; i++)
                    if (i == -1 || i == w || j == -1 || j == h) goes = Cover((z0 + j) * N + x0 + i, lo, hi) >= 0.5f;
            if (!goes) return true;
        }
        return false;
    }

    private float Gain(int a, int b, int i, int j, int f0, int lo, int hi)
    {
        if (hi - lo < M1) return 0f;
        var h = Math.Min(hi, lo + FourM);
        var shut = a == b ? 0f : MathF.Max(MathF.Max(Shut(a, lo, h), Shut(b, lo, h)), i >= 0 ? 0.5f * (Shut(i, lo, h) + Shut(j, lo, h)) : 0f);
        return Math.Clamp((0.8f - shut) / 0.6f, 0f, 1f) * Math.Clamp(1f - (lo - f0) / (float)SixM, 0f, 1f);
    }

    private static readonly (int X, int Z, float Share)[] Sides = MakeSides();
    private static (int, int, float)[] MakeSides()
    {
        var o = new List<(int, int, float)>();
        foreach (var (x, z, w) in new[] { (1, 0, 0.0738f), (1, 1, 0.0512f), (2, 1, 0.0625f), (1, 2, 0.0625f) })
            for (int q = 0, a = x, b = z; q < 4; q++, (a, b) = (-b, a)) o.Add((a, b, w));
        return o.ToArray();
    }

    private void Look()
    {
        for (var a = 0; a < N * N; a++) walled[a] = wall[a * ShelterMath.Spans * 2] != 0;
        Posts();
        foreach (var (dx, dz, share) in Sides)
        {
            var step = MathF.Sqrt(dx * dx + dz * dz);
            int ax = Math.Abs(dx), az = Math.Abs(dz), sx = Math.Sign(dx), sz = Math.Sign(dz);
            var (ix, iz) = ax == 2 ? (sx, 0) : az == 2 ? (0, sz) : (sx, 0);
            var (jx, jz) = ax == 2 || az == 2 ? (sx, sz) : (0, sz);
            var between = ax + az > 1;
            for (int k = 0, z = dz > 0 ? N - 1 : 0; k < N; k++, z += dz > 0 ? -1 : 1)
                for (int m = 0, x = dx > 0 ? N - 1 : 0; m < N; m++, x += dx > 0 ? -1 : 1)
                {
                    var a = z * N + x;
                    if (top[a * Most] == 0) continue;
                    int bx = x + dx, bz = z + dz;
                    var inside = bx >= 0 && bz >= 0 && bx < N && bz < N;
                    int b = bz * N + bx, i = between ? (z + iz) * N + x + ix : -1, j = between ? (z + jz) * N + x + jx : -1;
                    for (var r = a * Most; r < a * Most + Most && top[r] != 0; r++)
                    {
                        int t = top[r], f = floor[r];
                        var v = open[a] < t ? Gain(a, a, -1, -1, f, Math.Max(f, (int)open[a]), t) : 0f;
                        if (!inside) v = 1f;
                        else if (v < 1f)
                        {
                            if (open[b] < t) v = MathF.Max(v, Gain(a, b, i, j, f, Math.Max(f, (int)open[b]), t));
                            for (var q = b * Most; q < b * Most + Most && top[q] != 0; q++)
                                if (side[q] > v) v = MathF.Max(v, side[q] * Gain(a, b, i, j, f, Math.Max(f, (int)floor[q]), Math.Min(t, (int)top[q])));
                            v *= MathF.Exp(-step * M1 / (Reach * Math.Max(t - f, TwoM)));
                        }
                        side[r] = v;
                        air[r] += share * v;
                    }
                }
        }
    }

    private void Smooth()
    {
        Array.Copy(air, side, air.Length);
        for (var z = 1; z < N - 1; z++)
            for (var x = 1; x < N - 1; x++)
            {
                var a = z * N + x;
                for (var r = a * Most; r < a * Most + Most && top[r] != 0; r++)
                {
                    int t = top[r], f = floor[r];
                    float sum = 2f * side[r], w = 2f;
                    for (var d = 0; d < 4; d++)
                    {
                        var b = (z + StepZ[d]) * N + x + StepX[d];
                        for (var q = b * Most; q < b * Most + Most && top[q] != 0; q++)
                            if (Gain(a, b, -1, -1, f, Math.Max(f, (int)floor[q]), Math.Min(t, (int)top[q])) > 0.3f) { sum += side[q]; w += 1f; }
                    }
                    air[r] = sum / w;
                }
            }
    }

    private void Refine()
    {
        const float scale = 255f / (Open1 - Open0);
        for (var z = 0; z < W; z++)
            for (var x = 0; x < W; x++)
            {
                int c = z * W + x, a = (z >> 1) * N + (x >> 1);
                for (var r = c * Most; r < c * Most + Most && top5[r] != 0; r++)
                {
                    int t = top5[r], f = floor5[r], best = -1, most = 0;
                    for (var q = a * Most; q < a * Most + Most && top[q] != 0; q++)
                    {
                        var o = Math.Min(t, (int)top[q]) - Math.Max(f, (int)floor[q]);
                        if (o > most) { most = o; best = q; }
                    }
                    air5[r] = best >= 0 && !Walled(a, floor[best], top[best]) ? (short)MathF.Round(Math.Clamp((air[best] - Open0) * scale, 0f, 255f))
                        : wall5[c] ? Blocked : Unknown;
                }
            }
        for (var pass = 0; pass < 4; pass++)
            for (int i = 0, n = W * W; i < n; i++)
            {
                var c = (pass & 1) == 0 ? i : n - 1 - i;
                for (var r = c * Most; r < c * Most + Most && top5[r] != 0; r++)
                {
                    if (air5[r] != Unknown) continue;
                    int sum = 0, k = 0;
                    for (var d = 0; d < 4; d++)
                    {
                        var v = Beside(r, c % W + StepX[d], c / W + StepZ[d]);
                        if (v >= 0) { sum += v; k++; }
                    }
                    if (k > 0) air5[r] = (short)(sum / k);
                }
            }
        left.Clear();
        for (var c = 0; c < W * W; c++)
            for (var r = c * Most; r < c * Most + Most && top5[r] != 0; r++) if (air5[r] < 0) left.Add(r);
        for (var round = 0; round < Rounds && left.Count > 0; round++)
        {
            var rest = 0; got.Clear();
            for (var i = 0; i < left.Count; i++)
            {
                int r = left[i], c = r / Most, v = -1;
                if (round > 0 || air5[r] == Blocked)
                    for (var n = 0; n < 9; n++) if (n != 4) v = Math.Max(v, Beside(r, c % W + n % 3 - 1, c / W + n / 3 - 1));
                if (v >= 0) got.Add((r, (short)v)); else left[rest++] = r;
            }
            left.RemoveRange(rest, left.Count - rest);
            foreach (var (r, v) in got) air5[r] = v;
            if (got.Count == 0 && round > 0) break;
        }
        foreach (var r in left) air5[r] = 255;
    }
    private const int Rounds = 12;
    private readonly List<int> left = new();
    private readonly List<(int R, short V)> got = new();
    private static readonly int[] StepX = { 1, -1, 0, 0 }, StepZ = { 0, 0, 1, -1 };

    private bool Walled(int cell, int f, int t) => Cover(cell, f, Math.Min(t, f + FourM)) >= 0.3f;

    private int Beside(int r, int x, int z)
    {
        if (x < 0 || z < 0 || x >= W || z >= W) return -1;
        int c = z * W + x, t = top5[r], f = floor5[r], a = (z >> 1) * N + (x >> 1);
        var best = -1;
        if (open5[c] <= t - M1 && !(wall5[c] && Walled(a, Math.Max(f, (int)open5[c]), t))) best = 255;
        for (var q = c * Most; q < c * Most + Most && top5[q] != 0; q++)
            if (air5[q] >= 0 && Math.Min(t, (int)top5[q]) - Math.Max(f, (int)floor5[q]) >= M1) best = Math.Max(best, air5[q]);
        return best;
    }

    private int Pack(float camY, ushort[] o)
    {
        Array.Clear(o);
        Count = 0;
        var cells = 0; int cam = ShelterMath.Enc(camY);
        for (var c = 0; c < W * W; c++)
        {
            int r0 = -1, r1 = -1, d0 = int.MaxValue, d1 = int.MaxValue;
            for (var r = c * Most; r < c * Most + Most && top5[r] != 0; r++)
            {
                if (In(r) < 1 || Reaches(c, r) - floor5[r] < M1) continue;
                var d = cam > top5[r] ? cam - top5[r] : cam < floor5[r] ? floor5[r] - cam : 0;
                if (d < d0) { r1 = r0; d1 = d0; r0 = r; d0 = d; } else if (d < d1) { r1 = r; d1 = d; }
            }
            if (r0 < 0) continue;
            cells++;
            Put(c, 0, r0);
            if (r1 >= 0) Put(c, 1, r1);
        }
        return cells;

        int In(int r) => (int)MathF.Round((255 - air5[r]) * (63f / 255f));
        int Reaches(int c, int r)
        {
            int t = top5[r], low = t, x0 = c % W, z0 = c / W;
            for (var n = 0; n < 9; n++)
            {
                int x = x0 + n % 3 - 1, z = z0 + n / 3 - 1;
                if (n == 4 || x < 0 || z < 0 || x >= W || z >= W) continue;
                for (var q = (z * W + x) * Most; q < (z * W + x) * Most + Most && top5[q] != 0; q++)
                    if (t - top5[q] is > 0 and <= M1) low = Math.Min(low, top5[q]);
            }
            return Math.Max(low - 2, t - (ground5[c] != 0 && t <= ground5[c] ? UnderGround : UnderRoof));
        }
        void Put(int c, int i, int r)
        {
            var t = Reaches(c, r);
            var h = Math.Clamp((t - floor5[r] + 3) / 4, 1, 1023);
            o[(c * Sent + i) * 2] = (ushort)t;
            o[(c * Sent + i) * 2 + 1] = (ushort)((h << 6) | In(r));
            Count++;
        }
    }

    public static float Read(ReadOnlySpan<ushort> o, float x, float z, float y)
    {
        float tx = x * 2f - 0.5f, tz = z * 2f - 0.5f, bx = MathF.Floor(tx), bz = MathF.Floor(tz), fx = tx - bx, fz = tz - bz, sum = 0f;
        for (var i = 0; i < 4; i++)
        {
            int cx = (int)bx + (i & 1), cz = (int)bz + (i >> 1);
            if (cx < 0 || cz < 0 || cx >= W || cz >= W) continue;
            var best = 0f;
            for (var s = 0; s < Sent; s++)
            {
                var e = o[((cz * W + cx) * Sent + s) * 2]; var v = o[((cz * W + cx) * Sent + s) * 2 + 1];
                if (e == 0) continue;
                var t = ShelterMath.Dec(e);
                if (y <= t && y >= t - (v >> 6) / 8f - 0.6f) best = MathF.Max(best, (v & 63) / 63f);
            }
            sum += ((i & 1) != 0 ? fx : 1f - fx) * ((i >> 1) != 0 ? fz : 1f - fz) * best;
        }
        return sum;
    }
}
