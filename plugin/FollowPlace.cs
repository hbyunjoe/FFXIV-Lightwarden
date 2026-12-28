namespace Lightwarden;

internal sealed class FollowPlace
{
    /// <summary>How far from 6:00 and 18:00 a dark place can be one that hands over (Eorzea hours).</summary>
    internal const float AroundHours = 0.5f;
    /// <summary>... and how far one he came into while it was dark, of which nothing is known.</summary>
    internal const float InsideHours = 0.1f;
    /// <summary>A place counts as lit, or as dark, once it still is this long after it was entered (ms).</summary>
    internal const long SettleMs = 5000;

    private string area = "";
    private long since;
    private bool lit, room;

    /// <summary>Each frame: where he is (the zone and its set), the game's clock, whether it has a sun or a moon now, and the time (ms).</summary>
    internal bool HandsOver(string areaNow, float hours, bool anyLight, long now)
    {
        if (since == 0 || !string.Equals(area, areaNow, StringComparison.Ordinal)) { area = areaNow; since = now; lit = room = false; }
        var settled = now - since >= SettleMs;
        if (anyLight) { lit = lit || settled; return false; }
        var off = MathF.Min(MathF.Abs(hours - 6f), MathF.Abs(hours - 18f));
        room = room || (!lit && settled && off > InsideHours);
        return off <= (lit ? AroundHours : room ? -1f : InsideHours);
    }
}
