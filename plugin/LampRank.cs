using System;

namespace Lightwarden;

// (plugin 1.37) The order the shadowed lamps are served in when "Map size" has a budget or a "nearest" limit (LampShadowSize.cs):
// nearest the camera first (1.13.1), or, with "By size on screen", the lamp that takes the most of the screen first. That size is the
// game's own: each frame it sizes a lamp's character map by the lamp's range as seen from the camera (Render.Light + 0x10C, a share
// of the lamp's atlas, 64/16384 .. 1), so a big lamp across the square can come before a small one at your feet. Lamps the game sizes
// alike (several at the full size, or all at GPose's limit) keep the nearest-first order among themselves. No game types here: tested
// on its own (lamprank137).
internal static class LampRank
{
    /// <summary>Sorts order[0..n) (slot numbers): by dist ascending, or (byShare) by share descending and then dist ascending. A share
    /// that isn't a number in (0, 1] counts as 0; a distance that isn't a number as the farthest. Stable: equal lamps keep their
    /// order in the list.</summary>
    internal static void Order(int[] order, int n, float[] dist, float[] share, bool byShare)
    {
        n = Math.Min(n, order.Length);
        // (an insertion sort: at most 20)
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

    /// <summary>x is served strictly before y.</summary>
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
