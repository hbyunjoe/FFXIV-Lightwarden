using System;

namespace Lightwarden;

internal static class LampRank
{
    /// <summary>Sorts order[0..n) (slot numbers).</summary>
    internal static void Order(int[] order, int n, float[] dist, float[] share, bool byShare)
    {
        n = Math.Min(n, order.Length);
        for (var a = 1; a < n; a++)
        {
            var x = order[a];
            var b = a - 1;
            while (b >= 0 && Before(x, order[b], dist, share, byShare)) { order[b + 1] = order[b]; b--; }
            order[b + 1] = x;
        }
    }

    private static float ShareOf(float[] share, int i) { var v = share[i]; return v > 0f && v <= 1f ? v : 0f; }
    private static float DistOf(float[] dist, int i) { var d = dist[i]; return float.IsFinite(d) ? d : float.MaxValue; }

    /// <summary>X is served strictly before y.</summary>
    internal static bool Before(int x, int y, float[] dist, float[] share, bool byShare)
    {
        if (byShare)
        {
            float sx = ShareOf(share, x), sy = ShareOf(share, y);
            if (sx != sy) return sx > sy;
        }
        return DistOf(dist, x) < DistOf(dist, y);
    }
}
