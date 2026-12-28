using System.Numerics;

namespace Lightwarden;

internal readonly record struct StartPose(float Time, float Strength, Vector2 Heading);

internal struct RunStart
{
    private float rest, window, elapsed, strength;
    private Vector2 heading;
    public StartPose Pose { get; private set; }

    public void Update(float speed, float dt, Vector2 direction, float size)
    {
        Pose = default;
        if (speed < .2f)
        {
            rest = MathF.Min(.25f, rest + dt);
            strength = window = 0;
            return;
        }
        if (rest >= .15f) window = .14f;
        rest = 0;
        if (window > 0)
        {
            window -= dt;
            if (speed >= 3.45f)
            {
                strength = size;
                window = elapsed = 0;
                heading = direction;
            }
        }
        if (strength <= 0) return;
        elapsed += dt / (1 + .4f * LegIk.SmoothStep(1.4f, 2, strength));
        float alignment = Vector2.Dot(direction, heading);
        if (elapsed >= .265f || speed < 2.7f || alignment < .7f)
        {
            strength = 0;
            return;
        }
        float amount = strength * LegIk.SmoothStep(2.7f, 5.6f, speed)
                     * LegIk.SmoothStep(.7f, .95f, alignment);
        Pose = new(elapsed, amount, heading);
    }
}

internal readonly record struct StartOffset(float Down, float Forward, float Side, float Pitch, float Heel);

internal struct PushOff
{
    private int support;
    private bool decided, playing;
    private float last, wait;
    private bool released;
    public readonly int Support => support;
    public readonly bool Active => playing;

    private static float Weight(in FootPlan.Foot foot, float planted)
    {
        float slow = float.IsFinite(foot.Speed) ? 1 - LegIk.SmoothStep(.5f, 3.5f, foot.Speed) : 0;
        return planted + .55f * slow - Math.Clamp(6 * foot.Up, 0, 1.1f);
    }

    public StartOffset Apply(in StartPose start, Quaternion rotation, Vector3 forward, float leg,
        float scale, ReadOnlySpan<FootPlan.Foot> feet, ReadOnlySpan<float> planted,
        ReadOnlySpan<Vector3> ankle, ReadOnlySpan<Vector3> toe, Span<Vector3> extra, Span<Quaternion> footRot)
    {
        float t = start.Time;
        if (t <= 0 || t < last) this = default;
        if (t <= 0) return default;
        last = t;
        var facing = Vector3.Transform(forward, rotation);
        float alignment = facing.X * start.Heading.X + facing.Z * start.Heading.Y;
        if (!decided)
        {
            if (t <= .075f && alignment < .78f) { wait = t; return default; }
            decided = true;
            if (t > .105f || !(leg > .05f) || !StopShuffle.OnLevelGround(feet, leg * scale)) return default;
            float diff = Weight(feet[0], planted[0]) - Weight(feet[1], planted[1]);
            support = MathF.Abs(diff) > .12f ? (diff > 0 ? 0 : 1) :
                (Vector3.Dot(ankle[0] - ankle[1], forward) <= 0 ? 0 : 1);
            if (feet[support].Up > .105f) return default;
            playing = true;
        }
        if (!playing) return default;
        if (alignment < .70f || !StopShuffle.OnLevelGround(feet, leg * scale))
        {
            playing = false;
            return default;
        }

        float gain = start.Strength * LegIk.SmoothStep(.70f, .96f, alignment);
        if (wait > 0) gain *= LegIk.SmoothStep(0, .055f, t - wait);
        float load = gain * LegIk.SmoothStep(0, .062f, t) * (1 - LegIk.SmoothStep(.071f, .205f, t));
        float drive = gain * LegIk.SmoothStep(.015f, .105f, t) * (1 - LegIk.SmoothStep(.113f, .265f, t));
        float heel = gain * LegIk.SmoothStep(.025f, .106f, t) * (1 - LegIk.SmoothStep(.115f, .213f, t));
        int f = support;
        if (feet[f].Up >= .125f) released = true;
        heel *= released ? 0 : 1 - LegIk.SmoothStep(.025f, .125f, feet[f].Up);
        var arm = toe[f] - ankle[f];
        float span = Vector3.Dot(arm, forward);
        float rise = 0;
        if (heel > .001f && span > .045f * leg && arm.LengthSquared() < .14f * leg * leg)
        {
            float angle = MathF.Min(MathF.Min(.39f, .094f * leg / arm.Length()), .29f * heel);
            var pitch = LegIk.Pitch(arm, -angle);
            var pivot = arm - Vector3.Transform(arm, pitch);
            if (pivot.Y > 0 && pivot.Y <= leg * .095f && pivot.LengthSquared() <= .0144f * leg * leg)
            {
                footRot[f] = pitch * footRot[f];
                extra[f] += pivot;
                rise = pivot.Y;
            }
        }
        return new(.043f * load, .042f * drive, (f == 0 ? 1 : -1) * .021f * load,
            4f * drive, rise);
    }
}
