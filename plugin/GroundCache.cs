using System.Numerics;

namespace Lightwarden;

internal sealed class GroundCache
{
    public const float CellSize = 0.05f;
    public const int Pending = 8;
    public const int RetryMiss = 15;
    public const int Refresh = 600;
    public const int Forget = 1800;
    public const float ForgetFar = 40f;
    public const int MaxCells = 80000;
    public const float Window = 0.4f;
    public const float Agree = 0.02f;
    public const float FlatSlope = 0.05f;
    public const float FlatSlopeLow = 0.03f, FlatSlopeHigh = 0.08f;

    /// <summary>How near the collision the screen's ground has to be for the collision's to be used, by the collision's rise along the way the character goes.</summary>
    public static float AgreeFor(float slope)
    {
        if (!float.IsFinite(slope)) return 0f;
        var t = Math.Clamp((MathF.Abs(slope) - FlatSlopeLow) / (FlatSlopeHigh - FlatSlopeLow), 0f, 1f);
        return Agree * (1f - t * t * (3f - 2f * t));
    }

    public struct Cell
    {
        public float H;
        public bool Found;
        public sbyte Last;
        public int FoundFrame, AskFrame, MissFrame, UseFrame;
    }

    public struct Query { public long Key; public float X, Z, Top, Bottom; }

    /// <summary>The way a character goes.</summary>
    public struct Region
    {
        public Vector2 C, F;
        public float Back, Ahead, Half;
        public float G0, Slope;
        public float Range;
    }

    private readonly Dictionary<long, Cell> cells = new();
    private readonly HashSet<long> planned = new();
    private int lastEvict;
    public int Count => cells.Count;
    public int FoundCount { get; private set; }

    public static int Index(float v) => (int)MathF.Floor(v / CellSize);
    public static float Center(int i) => (i + 0.5f) * CellSize;
    public static long Key(int ix, int iz) => ((long)ix << 32) | (uint)iz;
    public static (int X, int Z) Unkey(long k) => ((int)(k >> 32), (int)(uint)k);

    public bool TryGet(long key, out Cell c) => cells.TryGetValue(key, out c);

    /// <summary>A new frame's planning starts.</summary>
    public void BeginPlan() => planned.Clear();

    /// <summary>The cells of a character's way that aren't known yet (or not seen lately), nearest its feet first, into the batch.</summary>
    public int Plan(in Region r, int frame, List<Query> into, int budget, int max)
    {
        var added = 0;
        if (!(r.Ahead + r.Back > 0f) || !(r.Half > 0f) || !float.IsFinite(r.G0 + r.C.X + r.C.Y + r.F.X + r.F.Y)) return 0;
        var f = r.F;
        var fl = f.Length();
        if (!(fl > 1e-4f)) return 0;
        f /= fl;
        var side = new Vector2(-f.Y, f.X);
        var slope = Math.Clamp(float.IsFinite(r.Slope) ? r.Slope : 0f, -1.2f, 1.2f);
        var step = CellSize * 0.7f;
        var a0 = MathF.Min(0.1f, r.Ahead);
        var nAhead = (int)MathF.Ceiling((r.Ahead - a0) / step);
        var nBack = (int)MathF.Ceiling((r.Back + a0) / step);
        var nSide = (int)MathF.Ceiling(r.Half / step);
        for (int k = 0, rows = 2 * Math.Max(nAhead, nBack) + 1; k < rows; k++)
        {
            var i = (k + 1) / 2;
            var ahead = (k & 1) == 1;
            float a;
            if (k == 0) a = a0;
            else if (ahead) { if (i > nAhead) continue; a = a0 + i * step; }
            else { if (i > nBack) continue; a = a0 - i * step; }
            if (a > r.Ahead + 1e-4f || a < -r.Back - 1e-4f) continue;
            for (var j = -nSide; j <= nSide; j++)
            {
                var b = j * step;
                if (MathF.Abs(b) > r.Half + 1e-4f) continue;
                var p = r.C + f * a + side * b;
                var ix = Index(p.X);
                var iz = Index(p.Y);
                var key = Key(ix, iz);
                if (!planned.Add(key)) continue;
                cells.TryGetValue(key, out var c);
                if (c.Found && frame - c.FoundFrame < Refresh)
                {
                    if (frame - c.UseFrame > 60) { c.UseFrame = frame; cells[key] = c; }
                    continue;
                }
                if (c.AskFrame != 0 && frame - c.AskFrame < Pending) continue;
                if (c.MissFrame != 0 && frame - c.MissFrame < RetryMiss) continue;
                if (added >= budget || into.Count >= max) return added;
                c.AskFrame = frame;
                c.UseFrame = frame;
                cells[key] = c;
                var cc = new Vector2(Center(ix), Center(iz));
                var ac = Vector2.Dot(cc - r.C, f);
                var center = r.G0 + slope * ac;
                var half = r.Range + 0.2f * MathF.Abs(ac);
                into.Add(new Query { Key = key, X = cc.X, Z = cc.Y, Top = center + half, Bottom = center - half });
                added++;
            }
        }
        return added;
    }

    /// <summary>An answer from the add-on for the cell `key`.</summary>
    public void Answer(long key, float h, float how, int frame)
    {
        cells.TryGetValue(key, out var c);
        if (how > 0.5f && float.IsFinite(h))
        {
            if (!c.Found) FoundCount++;
            c.H = h; c.Found = true; c.Last = 1; c.FoundFrame = frame;
        }
        else
        {
            c.Last = (sbyte)(how < -1.5f ? -2 : how < -0.5f ? -1 : 0);
            c.MissFrame = frame;
        }
        cells[key] = c;
    }

    public const float Edge = 0.01f;
    public const float Reach = 0.04f;

    /// <summary>The ground from the screen at (x, z).</summary>
    public bool TryGround(float x, float z, float near, int frame, out float h)
    {
        h = float.NaN;
        if (!float.IsFinite(x + z)) return false;
        var ix = Index(x);
        var iz = Index(z);
        var any = false;
        var nearest = float.MaxValue;
        var nearH = float.NaN;
        long nearKey = 0;
        for (var dz = -1; dz <= 1; dz++)
            for (var dx = -1; dx <= 1; dx++)
            {
                var key = Key(ix + dx, iz + dz);
                if (!cells.TryGetValue(key, out var c) || !c.Found) continue;
                if (float.IsFinite(near) && MathF.Abs(c.H - near) > Window) continue;
                float x0 = (ix + dx) * CellSize, z0 = (iz + dz) * CellSize;
                var ex = MathF.Max(0f, MathF.Max(x0 - x, x - (x0 + CellSize)));
                var ez = MathF.Max(0f, MathF.Max(z0 - z, z - (z0 + CellSize)));
                if (ex <= Edge && ez <= Edge)
                {
                    if (!any || c.H > h) h = c.H;
                    any = true;
                    if (frame - c.UseFrame > 60) { c.UseFrame = frame; cells[key] = c; }
                    continue;
                }
                var dc = MathF.Sqrt(MathF.Pow(x - (x0 + CellSize * 0.5f), 2) + MathF.Pow(z - (z0 + CellSize * 0.5f), 2));
                if (dc < nearest) { nearest = dc; nearH = c.H; nearKey = key; }
            }
        if (any) return true;
        if (nearest <= Reach)
        {
            h = nearH;
            if (cells.TryGetValue(nearKey, out var c) && frame - c.UseFrame > 60) { c.UseFrame = frame; cells[nearKey] = c; }
            return true;
        }
        return false;
    }

    /// <summary>A foot's ground.</summary>
    public float GroundOr(float x, float z, float collision, int frame, float agree, out bool fromScreen)
    {
        fromScreen = false;
        if (!TryGround(x, z, collision, frame, out var s)) return collision;
        if (float.IsFinite(collision) && MathF.Abs(s - collision) <= agree) return collision;
        fromScreen = true;
        return s;
    }

    /// <summary>Now and then: cells far from you, or not asked about or used for a while, go.</summary>
    public void Evict(Vector2 player, int frame)
    {
        if (frame - lastEvict < 120 && cells.Count <= MaxCells) return;
        lastEvict = frame;
        if (cells.Count > MaxCells * 2) { cells.Clear(); FoundCount = 0; return; }
        var drop = new List<long>();
        var far2 = ForgetFar * ForgetFar;
        foreach (var (k, c) in cells)
        {
            var (ix, iz) = Unkey(k);
            var d2 = Vector2.DistanceSquared(new Vector2(Center(ix), Center(iz)), player);
            var last = Math.Max(Math.Max(c.FoundFrame, c.AskFrame), Math.Max(c.MissFrame, c.UseFrame));
            if (d2 > far2 || frame - last > Forget || !float.IsFinite(d2)) drop.Add(k);
        }
        foreach (var k in drop)
        {
            if (cells.TryGetValue(k, out var c) && c.Found) FoundCount--;
            cells.Remove(k);
        }
        if (cells.Count > MaxCells)
        {
            var all = new List<(long K, int Last)>(cells.Count);
            foreach (var (k, c) in cells) all.Add((k, Math.Max(c.UseFrame, Math.Max(c.FoundFrame, c.AskFrame))));
            all.Sort((x, y) => x.Last.CompareTo(y.Last));
            for (var i = 0; i < all.Count / 2; i++)
            {
                if (cells.TryGetValue(all[i].K, out var c) && c.Found) FoundCount--;
                cells.Remove(all[i].K);
            }
        }
    }

    public void Clear() { cells.Clear(); planned.Clear(); FoundCount = 0; }

    /// <summary>For the overlay.</summary>
    public void Near(Vector2 at, float r, List<Vector3> into, int max)
    {
        into.Clear();
        var n = (int)MathF.Ceiling(r / CellSize);
        var cx = Index(at.X);
        var cz = Index(at.Y);
        for (var dz = -n; dz <= n && into.Count < max; dz++)
            for (var dx = -n; dx <= n && into.Count < max; dx++)
            {
                if (!cells.TryGetValue(Key(cx + dx, cz + dz), out var c) || !c.Found) continue;
                var p = new Vector2(Center(cx + dx), Center(cz + dz));
                if (Vector2.DistanceSquared(p, at) > r * r) continue;
                into.Add(new Vector3(p.X, c.H, p.Y));
            }
    }
}
