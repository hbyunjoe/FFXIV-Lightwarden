using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using FFXIVClientStructs.FFXIV.Common.Component.BGCollision;

namespace Lightwarden;

internal sealed unsafe class MistFloors
{
    public const uint AddonMinor = 193;
    private const int N = MistTerrainMath.Window;
    private const float Cell = MistTerrainMath.Cell;
    public const int Radius = 72;
    public const float Gap = 1.5f;
    public const float Depth = 60f;
    public const float Like = 2.5f;
    public const float UpMin = 0.35f;
    public const double BudgetMs = 0.25;
    private const float Step = 0.3f, RayLen = 1200f;

    private readonly float[] lo = new float[N * N], hi = new float[N * N];
    private readonly int[] keyX = new int[N * N], keyZ = new int[N * N];
    private readonly byte[] state = new byte[N * N];
    private readonly byte[] from = new byte[N * N];
    private readonly (short Dx, short Dz)[] order;
    private int at, scanX = int.MinValue, scanZ, refX = int.MinValue, refZ;
    private uint zone = uint.MaxValue;
    private bool broken;
    private float refY = float.NaN, sentRefY = float.NaN;

    public bool Dirty { get; private set; }
    public int Gathered { get; private set; }
    public int TwoFloors { get; private set; }
    public int RaysLast { get; private set; }
    public double MsLast { get; private set; }
    public long RaysTotal { get; private set; }
    public bool Broken => broken;
    public bool Second = true;

    public MistFloors()
    {
        var l = new List<(short, short)>();
        for (var dz = -Radius; dz <= Radius; dz++)
            for (var dx = -Radius; dx <= Radius; dx++)
                if (dx * dx + dz * dz <= Radius * Radius) l.Add(((short)dx, (short)dz));
        l.Sort((a, b) => (a.Item1 * a.Item1 + a.Item2 * a.Item2).CompareTo(b.Item1 * b.Item1 + b.Item2 * b.Item2));
        order = l.ToArray();
    }

    public void Reset()
    {
        Array.Clear(state); Array.Clear(from);
        at = 0; scanX = int.MinValue; refX = int.MinValue; Gathered = TwoFloors = RaysLast = 0; MsLast = 0; Dirty = false;
        refY = sentRefY = float.NaN;
    }

    private static int Slot(int x, int z) => ((z & (N - 1)) * N) + (x & (N - 1));

    private static bool Ray(float x, float y, float z, out float hy, out float ny)
    {
        hy = ny = 0f;
        if (!BGCollisionModule.RaycastMaterialFilter(new Vector3(x, y, z), new Vector3(0f, -1f, 0f), out var hit, RayLen)) return false;
        hy = hit.Point.Y; ny = hit.Normal.Y;
        return float.IsFinite(hy) && float.IsFinite(ny) && hy <= y + 0.01f;
    }

    /// <summary>One ray's floors.</summary>
    private int Column(float x, float y0, float z, out float top, out float low)
    {
        top = low = 0f;
        var y = y0; var n = 0; var rays = 0;
        float first = 0f, any = float.NaN, last = 0f;
        for (var i = 0; i < 8; i++)
        {
            rays++;
            if (!Ray(x, y, z, out var hy, out var ny)) break;
            if (i == 0) { first = hy; any = hy; }
            else if (first - hy > Depth) break;
            if (ny > UpMin)
            {
                if (n == 0) { top = low = last = hy; n = 1; }
                else if (last - hy >= Gap) { low = last = hy; n++; }
            }
            y = hy - Step;
        }
        RaysLast += rays;
        if (n == 0 && float.IsFinite(any)) { top = low = any; n = 1; }
        return n;
    }

    private void Gather(int cx, int cz, float y0, byte dist)
    {
        var s = Slot(cx, cz);
        var was = keyX[s] == cx && keyZ[s] == cz ? state[s] : (byte)0;
        float mx = (cx + 0.5f) * Cell, mz = (cz + 0.5f) * Cell;
        Span<float> tops = stackalloc float[5];
        var nt = 0; var cols = 0; var l = float.MaxValue;
        for (var k = 0; k < 5; k++)
        {
            float x = mx + (k == 0 ? 0f : ((k & 1) != 0 ? 1.2f : -1.2f)), z = mz + (k == 0 ? 0f : (k > 2 ? 1.2f : -1.2f));
            if (Column(x, y0, z, out var top, out var low) == 0) continue;
            cols++;
            if (low < l) l = low;
            if (top - low >= Gap) tops[nt++] = top;
        }
        byte st = 1; var h = 0f;
        if (cols > 0)
        {
            st = 2; h = l;
            if (nt >= 3)
            {
                var t = tops[..nt]; t.Sort();
                if (t[nt - 1] - t[0] <= Like && t[nt / 2] - l >= Gap) { st = 3; h = t[nt / 2]; }
            }
        }
        if (was >= 2) Gathered--;
        if (was == 3) TwoFloors--;
        keyX[s] = cx; keyZ[s] = cz; state[s] = st; from[s] = dist; lo[s] = cols > 0 ? l : 0f; hi[s] = h;
        if (st >= 2) Gathered++;
        if (st == 3) TwoFloors++;
        if (st != was || st >= 2) Dirty = true;
    }

    /// <summary>Once a frame, on the game's thread.</summary>
    public void Frame(uint zoneNow, Vector3 cam, Vector3? feet, Func<float, float, float> terrainHi)
    {
        RaysLast = 0; MsLast = 0;
        if (broken) return;
        if (zoneNow != zone) { Reset(); zone = zoneNow; }
        if (BGCollisionModule.Addresses.RaycastMaterialFilter.Value == 0) { broken = true; return; }
        var fw = FFXIVClientStructs.FFXIV.Client.System.Framework.Framework.Instance();
        if (fw == null || fw->BGCollisionModule == null || !float.IsFinite(cam.X + cam.Y + cam.Z)) return;
        var t0 = Stopwatch.GetTimestamp();
        var baseY = cam.Y;
        if (feet is { } f && float.IsFinite(f.X + f.Y + f.Z))
        {
            baseY = f.Y;
            var ry = Ray(f.X, f.Y + 0.5f, f.Z, out var gy, out _) ? gy : f.Y;
            RaysLast++;
            if (!float.IsFinite(refY) || MathF.Abs(ry - refY) > 0.25f) refY = ry;
            if (TwoFloors > 0 && (!float.IsFinite(sentRefY) || MathF.Abs(refY - sentRefY) > 0.5f)) Dirty = true;
        }
        int cx = (int)MathF.Floor(cam.X / Cell), cz = (int)MathF.Floor(cam.Z / Cell);
        if (scanX == int.MinValue || Math.Abs(cx - scanX) >= 2 || Math.Abs(cz - scanZ) >= 2) { scanX = cx; scanZ = cz; at = 0; }
        refX = cx; refZ = cz;
        var budget = (long)(BudgetMs * 0.001 * Stopwatch.Frequency);
        var looked = 0;
        while (at < order.Length && looked < 30000)
        {
            var (dx, dz) = order[at];
            int x = scanX + dx, z = scanZ + dz;
            var s = Slot(x, z);
            var d = (int)MathF.Min(MathF.Sqrt(dx * dx + dz * dz), 250f);
            if (keyX[s] == x && keyZ[s] == z && state[s] != 0 && from[s] <= Math.Max(2 * d, 2)) { at++; looked++; continue; }
            if ((looked & 3) == 0 && Stopwatch.GetTimestamp() - t0 > budget) break;
            float wx = (x + 0.5f) * Cell, wz = (z + 0.5f) * Cell;
            var th = terrainHi(wx, wz);
            Gather(x, z, MathF.Max(baseY + 150f, float.IsFinite(th) ? th + 30f : baseY + 150f), (byte)d);
            at++; looked++;
        }
        RaysTotal += RaysLast;
        MsLast = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
    }

    /// <summary>The floors into the window round (cx, cz) (MistTerrain's, the terrain's pairs in it).</summary>
    public int Overlay(float[] window, int cx, int cz)
    {
        var known = 0;
        int x0 = cx - N / 2, z0 = cz - N / 2;
        var ry = refY;
        for (var z = z0; z < z0 + N; z++)
            for (var x = x0; x < x0 + N; x++)
            {
                var s = Slot(x, z); var j = 2 * s;
                if (keyX[s] == x && keyZ[s] == z && state[s] >= 2)
                {
                    if (state[s] == 3 && Second)
                    {
                        var onTop = float.IsFinite(ry) && ry > hi[s] - 1f;
                        window[j] = onTop ? hi[s] : lo[s]; window[j + 1] = onTop ? lo[s] : hi[s];
                    }
                    else if (state[s] == 3) { var onTop = float.IsFinite(ry) && ry > hi[s] - 1f; window[j] = window[j + 1] = onTop ? hi[s] : lo[s]; }
                    else window[j] = window[j + 1] = lo[s];
                    known++;
                }
                else if (window[j + 1] >= window[j]) { window[j + 1] = window[j]; known++; }
            }
        sentRefY = ry; Dirty = false;
        return known;
    }

    /// <summary>The line under the box.</summary>
    public string Line(Vector3? feet)
    {
        if (broken) return "The game's collision rays aren't available in this game version: the ground as before.";
        var inv = CultureInfo.InvariantCulture;
        var s = string.Format(inv, "Floors from the game's collision: {0} of {1} cells round you gathered, {2} with two floors", Gathered, order.Length, TwoFloors);
        s += at >= order.Length ? "; all done here." : string.Format(inv, "; gathering ({0} rays last frame, {1:0.00} ms).", RaysLast, MsLast);
        if (feet is { } f && float.IsFinite(f.X + f.Y + f.Z))
        {
            int x = (int)MathF.Floor(f.X / Cell), z = (int)MathF.Floor(f.Z / Cell);
            var k = Slot(x, z);
            if (keyX[k] == x && keyZ[k] == z && state[k] >= 2)
                s += state[k] == 3
                    ? string.Format(inv, " Under you: floors at {0:0.0} m and {1:0.0} m; your feet {2:0.0} m.", lo[k], hi[k], f.Y)
                    : string.Format(inv, " Under you: one floor at {0:0.0} m; your feet {1:0.0} m.", lo[k], f.Y);
            else s += keyX[k] == x && keyZ[k] == z && state[k] == 1 ? " Under you: the rays met nothing." : " Under you: not gathered yet.";
        }
        return s;
    }
}
