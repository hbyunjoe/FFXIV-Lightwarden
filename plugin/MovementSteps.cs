using System.Numerics;

namespace Lightwarden;

internal readonly record struct Touchdown(float Down, float Back, float Pitch, float Duration)
{
    public static Touchdown Sample(float t, float drop, float contact, float baseDip, float weight)
    {
        float force = LegIk.SmoothStep(.30f, 2.5f, drop);
        float end = .34f + (.05f + .14f * force) * weight;
        float hit = .075f + .038f * force;
        float load = LegIk.SmoothStep(0, hit, t) * (1 - LegIk.SmoothStep(hit + .014f, end, t));
        float follow = LegIk.SmoothStep(.012f, hit + .042f, t)
                     * (1 - LegIk.SmoothStep(hit + .045f, end, t));
        float gain = contact * weight * MathF.Min(1, baseDip / .075f);
        float depth = MathF.Min(.165f, baseDip * (1 + weight * (.14f + .30f * force)));
        return new(depth * contact * load, (.016f + .019f * force) * gain * load,
            (6f + 5f * force) * gain * follow, end);
    }
}

internal readonly record struct StepOffset(float Down, float Side, float Yaw);

internal struct StandingTurn
{
    private Vector3 previous, left, right;
    private float idle, angle, time, sign, twist;
    private bool active;
    private int first;
    public readonly bool Active => active;
    public readonly int Lead => first;
    public bool Started { get; private set; }

    public StepOffset Apply(float dt, float strength, Quaternion rotation, Vector3 scale, Vector3 forward,
        float leg, ReadOnlySpan<Vector3> world, ReadOnlySpan<FootPlan.Foot> feet,
        Span<Vector3> extra, Span<Quaternion> footRot)
    {
        Started = false;
        var facing = Vector3.Transform(forward, rotation);
        facing.Y = 0;
        if (!(dt > 0 && dt <= .10f && strength > 0 && facing.LengthSquared() > .98f && leg > .05f)
            || !StopShuffle.OnLevelGround(feet, leg * scale.Y)
            || MathF.Abs(feet[0].Up) > .105f || MathF.Abs(feet[1].Up) > .105f ||
            !float.IsFinite(world[0].X + world[1].X + world[0].Z + world[1].Z))
        {
            this = default;
            return default;
        }
        facing = Vector3.Normalize(facing);
        float yaw = idle > 0 ? MathF.Atan2(previous.Z * facing.X - previous.X * facing.Z, Vector3.Dot(previous, facing)) : 0;
        previous = facing;
        idle = MathF.Min(1, idle + dt);
        if (!active)
        {
            if (idle < .12f) angle = 0;
            else angle = angle * MathF.Exp(-dt / .32f) + yaw;
            if (MathF.Abs(angle) < .37f)
            {
                if (MathF.Abs(angle) < .045f) { left = world[0]; right = world[1]; }
                return default;
            }
            active = Started = true;
            time = 0;
            sign = MathF.CopySign(1, angle);
            first = sign > 0 ? 0 : 1;
            twist = angle;
            angle = 0;
        }
        else twist += yaw;
        time += dt;
        if (time >= .41f)
        {
            active = false;
            left = world[0];
            right = world[1];
            return default;
        }
        float load = LegIk.SmoothStep(0, .06f, time) * (1 - LegIk.SmoothStep(.29f, .41f, time));
        var inverse = Quaternion.Inverse(rotation);
        var leftAxis = Vector3.Cross(Vector3.UnitY, forward);
        float side = 0;
        for (int i=0; i<2; ++i)
        {
            bool lead = i == first;
            float phase = lead ? LegIk.SmoothStep(.016f, .19f, time) : LegIk.SmoothStep(.205f, .395f, time);
            float lift = 4 * phase * (1 - phase) * strength;
            float grip = (1 - phase) * MathF.Min(1, strength);
            var delta = (i==0 ? left : right) - world[i];
            delta.Y = 0;
            var local = Vector3.Transform(delta, inverse) / scale;
            local.Y = 0;
            float outward = i==0 ? 1 : -1;
            float across = Vector3.Dot(local, leftAxis) * outward;
            if (across < -.025f * leg) local += leftAxis * (outward * (-.025f * leg - across));
            if (local.LengthSquared() > .0144f * leg * leg) local = Vector3.Normalize(local) * (.12f * leg);
            extra[i] = local * grip + leg * lift * (Vector3.UnitY * .068f + leftAxis * (.041f * outward));
            float counter = -Math.Clamp(twist, -.46f, .46f) * grip;
            footRot[i] = Quaternion.CreateFromAxisAngle(Vector3.UnitY, counter) * footRot[i];
            side -= outward * lift * .026f;
        }
        return new(.029f * strength * load, side, -Math.Clamp(twist * 22, -12, 12) * load * strength);
    }
}

internal readonly record struct HillStride(float Down, float Back, float Lift)
{
    public static HillStride Apply(float grade, float amount, Vector3 forward, float leg, float scale,
        ReadOnlySpan<FootPlan.Foot> feet, ReadOnlySpan<float> stance, Span<Vector3> extra)
    {
        float steep = amount * LegIk.SmoothStep(.105f, .56f, MathF.Abs(grade));
        if (!(steep > .001f) || !float.IsFinite(grade) || !(leg * scale > .01f)) return default;
        for (int i=0; i<2; ++i)
        {
            var f=feet[i];
            if (!f.Valid || !float.IsFinite(f.GHeel + f.GToe + f.Up + f.Side)
                || MathF.Abs(f.GHeel-f.GToe) > .38f * leg * scale || MathF.Abs(f.Side) > .45f)
                return default;
        }
        if (MathF.Abs(feet[0].GHeel-feet[1].GHeel) > .46f * leg * scale) return default;
        bool climb = grade > 0;
        float peak = 0;
        for (int i=0; i<2; ++i)
        {
            float up = feet[i].Up;
            float swing = steep * LegIk.SmoothStep(.025f,.135f,up) * (1 - LegIk.SmoothStep(.24f,.42f,up))
                        * (1 - Math.Clamp(stance[i], 0, 1));
            float lift = swing * (climb ? .073f : .026f);
            extra[i] += leg * (Vector3.UnitY * lift - forward * (swing * (climb ? .018f : .052f)));
            peak = MathF.Max(peak, lift);
        }
        return new(steep * (climb ? .013f : .038f), steep * (climb ? 0 : .018f), peak);
    }
}

internal readonly record struct GaitPose(Quaternion Hips, Quaternion Spine, Quaternion Left, Quaternion Right)
{
    public static readonly GaitPose Identity = new(Quaternion.Identity, Quaternion.Identity,
        Quaternion.Identity, Quaternion.Identity);

    private static Quaternion Difference(Quaternion previous, Quaternion current, float limit)
    {
        var q = Quaternion.Normalize(previous * Quaternion.Conjugate(current));
        if (q.W < 0) q = -q;
        float distance = 2 * MathF.Acos(Math.Clamp(q.W, 0, 1));
        return distance > limit ? Quaternion.Slerp(Quaternion.Identity, q, limit / distance) : q;
    }

    public GaitPose Residual(in GaitPose now) => new(Difference(Hips,now.Hips,.19f),
        Difference(Spine,now.Spine,.16f), Difference(Left,now.Left,.48f), Difference(Right,now.Right,.48f));

    public GaitPose Fade(float gain) => new(Quaternion.Slerp(Quaternion.Identity,Hips,gain),
        Quaternion.Slerp(Quaternion.Identity,Spine,gain),Quaternion.Slerp(Quaternion.Identity,Left,gain),
        Quaternion.Slerp(Quaternion.Identity,Right,gain));

    public GaitPose Apply(in GaitPose q) => new(Hips*q.Hips,Spine*q.Spine,Left*q.Left,Right*q.Right);
}

internal struct GaitBlend
{
    private bool ready;
    private int gait;
    private float elapsed, duration;
    private GaitPose last, delta;
    public int Changes { get; private set; }

    public GaitPose Step(in GaitPose raw, float speed, bool reverse, float dt, float seconds)
    {
        if (!(seconds > 0 && dt > 0 && dt <= .10f))
        {
            this = default;
            return GaitPose.Identity;
        }
        int next = speed < (gait == 0 ? .65f : .25f) ? 0 : speed >= (gait == 2 ? 3.0f : 3.65f) ? 2 : 1;
        if (ready && (next != gait || (reverse && gait != 0 && next != 0)))
        {
            delta = last.Residual(raw);
            duration = seconds;
            elapsed = 0;
            Changes++;
        }
        ready = true;
        gait = next;
        if (elapsed >= duration)
        {
            last = raw;
            return GaitPose.Identity;
        }
        elapsed += dt;
        var correction = delta.Fade(1 - LegIk.SmoothStep(0, duration, elapsed));
        last = correction.Apply(raw);
        return correction;
    }
}
