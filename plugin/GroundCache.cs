using System.Numerics;

namespace Lightwarden;

// (plugin 0.99.4, add-on 0.99.9.5) The ground from the screen: heights the add-on finds in the scene's depth (feet.hpp: straight down
// through the picture at a point, the first surface one could stand on that isn't a character or foliage), kept in a grid of 5 cm
// cells across the world as characters walk. The game's collision makes stairs ramps (2026-11-03); the picture has
// their treads. A cell is asked once it's in a character's way (Plan) and remembered (the world's ground doesn't move); the ground
// right under a foot is usually hidden by the foot itself, so it's asked before the foot gets there. No game memory here, so it can
// be tested on its own (footik-test.cs).
internal sealed class GroundCache
{
    public const float CellSize = 0.05f;
    public const int Pending = 8;          // frames an asked cell waits for its answer before it may be asked again
    public const int RetryMiss = 15;       // frames before a cell not seen (hidden, off screen, nothing in its range) is asked again
    public const int Refresh = 600;        // frames before a cell found is asked again when it's in someone's way (keeping its height)
    public const int Forget = 1800;        // frames a cell nobody asks about or looks at is kept (30 s at 60 fps)
    public const float ForgetFar = 40f;    // m: cells farther than this from you go
    public const int MaxCells = 80000;
    public const float Window = 0.4f;      // a height farther than this from the collision under a foot isn't that foot's ground
    public const float Agree = 0.02f;      // on flat ground, within this of the collision the collision's is used (no flicker between them)
    public const float FlatSlope = 0.05f;  // ... flat: the collision's rise along the way a character goes under this
    public const float FlatSlopeLow = 0.03f, FlatSlopeHigh = 0.08f;   // (1.200) ... eased: all of Agree up to the first, none from the second

    /// <summary>(1.200) How near the collision the screen's ground has to be for the collision's to be used, by the collision's rise
    /// along the way the character goes: Agree on flat ground, easing to 0 on a ramp (the treads exactly). It was one or the other
    /// at 0.05, so a foot's ground could step by up to 2 cm where a shallow ramp begins.</summary>
    public static float AgreeFor(float slope)
    {
        if (!float.IsFinite(slope)) return 0f;
        var t = Math.Clamp((MathF.Abs(slope) - FlatSlopeLow) / (FlatSlopeHigh - FlatSlopeLow), 0f, 1f);
        return Agree * (1f - t * t * (3f - 2f * t));
    }

    public struct Cell
    {
        public float H;           // the height found (world y), when Found
        public bool Found;
        public sbyte Last;        // the last answer: 1 found, 0 nothing in the range, -1 off screen, -2 hidden
        public int FoundFrame, AskFrame, MissFrame, UseFrame;
    }

    public struct Query { public long Key; public float X, Z, Top, Bottom; }

    /// <summary>The way a character goes: from its root (x, z) along a heading, Back behind to Ahead in front, Half to each side;
    /// the ground under its root and how the ground rises along the heading (the collision's slope), for each line's height range.</summary>
    public struct Region
    {
        public Vector2 C, F;            // the root, the heading (unit)
        public float Back, Ahead, Half; // m
        public float G0, Slope;         // the ground under the root (world y), its rise per metre along F
        public float Range;             // half the height range at the root (m); it grows by a fifth of the distance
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

    /// <summary>A new frame's planning starts: no cell is planned twice in one batch.</summary>
    public void BeginPlan() => planned.Clear();

    /// <summary>The cells of a character's way that aren't known yet (or not seen lately), nearest its feet first, into the batch: at
    /// most `budget` of them, the batch at most `max`.</summary>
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
        // rows from a little ahead of the root outward, both ways (the feet's next places first)
        var step = CellSize * 0.7f;   // (finer than the cells: every cell the region covers is met)
        var a0 = MathF.Min(0.1f, r.Ahead);
        var nAhead = (int)MathF.Ceiling((r.Ahead - a0) / step);
        var nBack = (int)MathF.Ceiling((r.Back + a0) / step);
        var nSide = (int)MathF.Ceiling(r.Half / step);
        for (int k = 0, rows = 2 * Math.Max(nAhead, nBack) + 1; k < rows; k++)
        {
            // k: 0 the first row, then one ahead, one behind, ...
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
                if (c.Found && frame - c.FoundFrame < Refresh)   // (known)
                {
                    if (frame - c.UseFrame > 60) { c.UseFrame = frame; cells[key] = c; }
                    continue;
                }
                if (c.AskFrame != 0 && frame - c.AskFrame < Pending) continue;   // (its answer is on the way)
                if (c.MissFrame != 0 && frame - c.MissFrame < RetryMiss) continue;
                if (added >= budget || into.Count >= max) return added;
                c.AskFrame = frame;
                c.UseFrame = frame;
                cells[key] = c;
                // its line's height range: round the ground's rise along the way at the cell's centre, wider farther out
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

    /// <summary>An answer from the add-on for the cell `key`: found (how 1) at h, or not seen (0 nothing in its range, -1 off screen,
    /// -2 hidden). A height found stays until a new one is (the world's ground doesn't move; a cell seen later may be hidden).</summary>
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

    public const float Edge = 0.01f;       // a cell within this of a point counts (on a stair's edge: the tread the foot rests on)
    public const float Reach = 0.04f;      // else the nearest found cell's centre within this

    /// <summary>The ground from the screen at (x, z): the highest found of the cells the point is in or within 1 cm of (on a stair's
    /// edge: the tread it rests on), else the nearest found within 4 cm; each within Window of `near` (the collision there); false
    /// if none.</summary>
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
                // the point's distance from the cell's square (0 inside), and from its centre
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

    /// <summary>A foot's ground: the screen's where it has one, unless it's within `agree` of the collision's (on flat ground the
    /// caller passes Agree: no flicker between the two; on stairs and slopes 0: the treads exactly).</summary>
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
            // still too many: the least lately used half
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

    /// <summary>For the overlay: found cells within r of (x, z), at most `max`.</summary>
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
