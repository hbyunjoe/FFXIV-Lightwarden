using System.Diagnostics;
using System.Numerics;

namespace Lightwarden;

internal readonly record struct ShuffleCue(Vector3 Position, bool Catch, float Gain);

internal struct ShuffleContacts
{
    private float phase;
    private long queuedFrame, queuedAt;
    private ShuffleCue pending;

    public void Observe(in StopPose stop, int lead, float size, long frame, long now,
        Vector3 left, Vector3 right)
    {
        pending = default;
        float t = stop.Phase;
        if (!(t > 0 && t < 1 && stop.Fade >= 1 && stop.Strength >= .16f && size > 0))
        {
            this = default;
            return;
        }
        float before = t < phase ? 0 : phase;
        phase = t;
        if (before == 0 && t > StopShuffle.CatchContact || t - before > .34f) return;
        bool first = before < StopShuffle.CatchContact && t >= StopShuffle.CatchContact;
        if (!first && !(before < StopShuffle.GatherContact && t >= StopShuffle.GatherContact)) return;
        var at = (lead == 0) == first ? left : right;
        if (!float.IsFinite(at.X + at.Y + at.Z)) return;
        float gain = Math.Min(1f, size * MathF.Sqrt(stop.Strength)) * (first ? 1f : .58f);
        pending = new(at, first, gain);
        queuedFrame = frame;
        queuedAt = now;
    }

    public bool Take(long frame, long now, out ShuffleCue cue)
    {
        cue = pending;
        pending = default;
        return cue.Gain > 0 && frame == queuedFrame && now >= queuedAt &&
            now - queuedAt <= Stopwatch.Frequency / 10;
    }
}

internal static class ShuffleSounds
{
    private static readonly string[] Banks =
        ["stone", "dart", "grass", "wood", "metal", "gravel", "sand", "snow", "leaf", "carpet", "powder", "water"];
    public const string Choices = "Stone\0Dirt\0Grass\0Wood\0Metal\0Gravel\0Sand\0Snow\0Leaves\0Carpet\0Powder\0Water\0";
    private static readonly string[] Labels = Choices.Split('\0', StringSplitOptions.RemoveEmptyEntries);
    public static string Label(int index) => Labels[ValidIndex(index)];
    public static int ValidIndex(int index) => (uint)index < Banks.Length ? index : 0;

    internal static bool TryMatch(string path, byte race, byte sex, out StepBank result)
    {
        result = default;
        const string prefix = "sound/foot/foot/fs_";
        const StringComparison ci = StringComparison.OrdinalIgnoreCase;
        if (!path.StartsWith(prefix, ci)) return false;
        var rest = path.AsSpan(prefix.Length);
        int split = rest.IndexOf('_');
        if (split <= 0) return false;
        var suffix = rest[split..];
        if (suffix.Length != 14 || suffix[2] != '_' ||
            char.ToLowerInvariant(suffix[1]) != (race == 3 || sex != 0 ? 'f' : 'm')) return false;
        char weather = char.ToLowerInvariant(suffix[3]);
        if (weather != 'r' && weather != 'f') return false;
        bool boots = suffix[4..].Equals("_boots.scd", ci);
        if (!boots && !suffix[4..].Equals("_shoes.scd", ci)) return false;
        for (int i = 0; i < Banks.Length; i++)
        {
            if (!rest[..split].Equals(Banks[i], ci)) continue;
            result = new(i, boots, weather == 'r');
            return true;
        }
        return false;
    }

    public static string Path(int index, bool boots, byte race, byte sex, bool wet)
    {
        string ground = Banks[ValidIndex(index)];
        char type = race == 3 || sex != 0 ? 'f' : 'm';
        return $"sound/foot/foot/fs_{ground}_{type}_{(wet ? 'r' : 'f')}_{(boots ? "boots" : "shoes")}.scd";
    }
}

internal readonly record struct StepBank(int Surface, bool Boots, bool Wet)
{
    public override string ToString() =>
        $"{ShuffleSounds.Label(Surface)}, {(Boots ? "boots" : "shoes")}, {(Wet ? "wet" : "dry")}";
}

internal struct StepMatch
{
    private int epoch;
    private double lastFrame, heardAt;
    private Vector3 heardNear;
    private StepBank? candidate;
    private bool tracking, locked;
    public StepBank? Selected { get; private set; }
    public readonly bool Tracking => tracking;
    public readonly StepBank? Recent => tracking && !locked ? candidate : null;
    public bool Fresh { get; private set; }

    public bool Begin(int currentEpoch, bool moving, bool braking, double now, Vector3 root)
    {
        if (!tracking || epoch != currentEpoch || now < lastFrame || now - lastFrame > .15 ||
            (!moving && !braking) || (locked && moving))
            this = default;
        if (!moving && !tracking) return false;
        Fresh = !tracking;
        epoch = currentEpoch;
        lastFrame = now;
        tracking = true;
        if (candidate.HasValue && (now - heardAt > .80 || Vector3.DistanceSquared(root, heardNear) > 16))
            candidate = null;
        return !locked;
    }

    public void Heard(StepBank bank, double now, Vector3 root)
    {
        if (!tracking || locked) return;
        candidate = bank;
        heardAt = now;
        heardNear = root;
    }

    public StepBank? Choose()
    {
        if (!locked) Selected = candidate;
        locked = true;
        return Selected;
    }

    public static int Score(Vector3 at, Vector3 root, bool player, bool local, bool positional)
    {
        if (!player || !positional || !float.IsFinite(at.X + at.Y + at.Z)) return 0;
        var d = at - root;
        if (MathF.Abs(d.Y) > 1.10f) return 0;
        float r = local ? 1.65f : 1.10f;
        return d.X * d.X + d.Z * d.Z <= r * r ? (local ? 2 : 1) : 0;
    }
}
