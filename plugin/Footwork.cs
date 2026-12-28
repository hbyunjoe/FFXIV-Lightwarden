using System.Numerics;

namespace Lightwarden;

internal readonly record struct StrideOffsets(float Hip, float Chest, float Side, float Down,
    float StairLift, float RollAngle, bool OnStairs)
{
    public bool Body => MathF.Abs(Hip) + MathF.Abs(Chest) > .01f || Down + MathF.Abs(Side) > .0001f;
}

internal struct Footwork
{
    private float phase, balance, idleTime, stair, support;
    private bool descending;

    private static float Ease(float from, float to, float dt, float seconds)
    {
        float result = from + (to - from) * (1 - MathF.Exp(-dt / seconds));
        return MathF.Abs(result) < .00001f ? 0 : result;
    }

    private static bool Usable(in FootPlan.Foot f) =>
        f.Valid && float.IsFinite(f.GHeel + f.GToe + f.Up + f.Side + f.Span) && MathF.Abs(f.Side) < .46f;

    public StrideOffsets Apply(in MotionTuning s, float dt, float speed, float grade, float alignment,
        float leg, float scale, float rest, Vector3 forward, ReadOnlySpan<Vector3> hips,
        ReadOnlySpan<Vector3> ankles, ReadOnlySpan<Vector3> toes, ReadOnlySpan<FootPlan.Foot> ground,
        ReadOnlySpan<float> stance, Span<Vector3> extra, Span<Quaternion> rotation)
    {
        float length = leg * scale;
        if (!(dt > 0 && dt <= .10f && length > .01f) || !float.IsFinite(speed + grade + alignment + rest + length)
            || !Usable(ground[0]) || !Usable(ground[1]) ||
            !float.IsFinite(stance[0]+stance[1]) || MathF.Abs(ground[0].GHeel-ground[1].GHeel) > .43f * length)
        {
            this = default;
            return default;
        }

        float separation = Vector3.Dot(ankles[0] - ankles[1], forward) / leg;
        float rise = (ground[0].GHeel - ground[1].GHeel) / length;
        if (speed < .15f)
        {
            phase = stair = support = 0;
            idleTime = MathF.Min(.6f, idleTime + dt);
            if (s.Balance <= 0) { balance = 0; return default; }
            float contact = MathF.Min(stance[0], stance[1]);
            float stable = LegIk.SmoothStep(.16f, .48f, idleTime) * LegIk.SmoothStep(.45f, .92f, contact)
                * (1 - LegIk.SmoothStep(.05f, .11f, MathF.Max(MathF.Abs(ground[0].Up), MathF.Abs(ground[1].Up))));
            float extension = (Vector3.Distance(hips[0], ankles[0]) - Vector3.Distance(hips[1], ankles[1])) / leg;
            float bias = Math.Clamp(4 * extension - 5 * rise, -1, 1);
            float uneven = LegIk.SmoothStep(.018f, .075f, MathF.Max(MathF.Abs(rise), MathF.Abs(extension)));
            balance = Ease(balance, stable * uneven * bias, dt, .14f);
            float amount = balance * s.Balance;
            return new(0, 0, .026f * amount, .008f * MathF.Abs(amount), 0, 0, false);
        }

        idleTime = 0;
        balance = Ease(balance, 0, dt, .06f);
        float travel = LegIk.SmoothStep(.4f, 1.65f, speed) * LegIk.SmoothStep(.5f, .92f, alignment);
        float run = LegIk.SmoothStep(2.7f, 6.5f, speed);
        float cycle = Math.Clamp(separation / (.50f + .22f * run), -1, 1) * travel;
        phase = s.Counter > 0 ? Ease(phase, cycle, dt, .040f) : 0;
        float yaw = phase * s.Counter * (3.6f - .85f * run);

        bool edge = false, flat = true, unsafeRise = false;
        for (int i=0; i<2; ++i)
        {
            float delta = MathF.Abs(ground[i].GToe-ground[i].GHeel);
            float span = ground[i].Span;
            edge |= delta > MathF.Max(.065f * length, span * MathF.Tan(FootPlan.MaxPitch) + .02f);
            flat &= delta < .012f * length + .08f * span;
            unsafeRise |= delta > .41f * length;
        }
        if (unsafeRise) { this=default; return default; }
        bool levels = flat && MathF.Abs(rise) > .065f && MathF.Abs(separation) > .085f;
        bool treads = (levels || edge) && travel > .1f && (MathF.Abs(grade) > .06f || levels);
        if (treads) descending = MathF.Abs(grade) > .06f ? grade < 0 : separation * rise < 0;
        stair = s.Stairs > 0 ? Ease(stair, treads ? travel : 0, dt, treads ? .038f : .085f) : 0;
        float stairWeight = stair * s.Stairs;
        support = s.Stairs > 0 ? Ease(support, stance[0]-stance[1], dt, .068f) : 0;
        float lift = 0, roll = 0;
        for (int i=0; i<2; ++i)
        {
            float up = ground[i].Up;
            if (stair > .01f)
            {
                float swing = LegIk.SmoothStep(.025f, .13f, up) * (1 - LegIk.SmoothStep(.22f, .38f, up))
                            * (1 - Math.Clamp(stance[i], 0, 1));
                float clearance = Math.Clamp((descending ? .185f : .225f) - up, 0, descending ? .048f : .082f);
                float add = clearance * swing * stairWeight;
                extra[i].Y += add * leg;
                lift = MathF.Max(lift, add);
            }
            else if (s.Roll > 0 && !edge && !levels && flat && MathF.Abs(grade) < .13f && travel > 0)
            {
                float along = Vector3.Dot(ankles[i], forward) - rest;
                float low = 1 - LegIk.SmoothStep(.035f,.125f,MathF.Abs(up));
                float weight = s.Roll * travel * low * LegIk.SmoothStep(.02f,.6f,stance[i]);
                float angle = RollFoot(leg, forward, along / leg, weight, toes[i] - ankles[i], ref extra[i], ref rotation[i]);
                roll = MathF.Max(roll, MathF.Abs(angle));
            }
        }

        return new(-yaw, .78f * yaw,
            .026f * balance * s.Balance + .025f * support * stairWeight,
            (descending ? .035f : .020f) * stairWeight, lift, roll, stair > .01f);
    }

    internal static float RollFoot(float leg, Vector3 forward, float along, float weight, Vector3 arm,
        ref Vector3 extra, ref Quaternion rotation)
    {
        if (!(weight > .001f && Vector3.Dot(arm, forward) > .052f * leg &&
            arm.LengthSquared() < .15f * leg * leg && rotation.LengthSquared() is > .98f and < 1.02f))
            return 0;
        float angle = weight * (.102f * LegIk.SmoothStep(.025f,.23f,along)
                              - .190f * LegIk.SmoothStep(.045f,.27f,-along));
        angle *= 1 - LegIk.SmoothStep(.60f,.90f,MathF.Abs(arm.Y) / arm.Length());
        if (MathF.Abs(angle) < .001f) return 0;
        var pitch = LegIk.Pitch(arm, angle);
        Vector3 pivot = arm;
        if (angle > 0)
        {
            pivot = -.40f * new Vector3(arm.X,0,arm.Z);
            pivot.Y = MathF.Min(0,arm.Y);
        }
        Vector3 offset = pivot - Vector3.Transform(pivot, pitch);
        if (!(offset.Y > 0 && offset.LengthSquared() <= .0049f * leg * leg)) return 0;
        extra += offset;
        rotation = pitch * rotation;
        return angle * (180f / MathF.PI);
    }
}
