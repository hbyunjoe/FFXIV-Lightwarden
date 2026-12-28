using System.Numerics;

namespace Lightwarden;

internal readonly record struct TurnPose(float Time, float Strength, float Sign);

internal struct RunningTurn
{
    internal const float Wait = .18f, Duration = .285f;
    private float run, accumulated, cooldown, impulse;
    public TurnPose Pose { get; private set; }
    public float Lead { get; private set; }

    public void Step(float angle, float prior, float speed, float dt, bool busy, in MotionTuning s)
    {
        if (s.Head > 0)
        {
            const float decay = 1f / .135f, attack = 1f / .021f;
            float a = MathF.Exp(-dt * decay), b = MathF.Exp(-dt * attack);
            impulse = Math.Clamp(impulse + angle, -1, 1);
            Lead = Lead * b + impulse * (16f * s.Head * attack * (a - b) / (attack - decay));
            impulse *= a;
            if (MathF.Abs(Lead) < .001f && MathF.Abs(impulse) < .0001f) Lead = impulse = 0;
        }
        else Lead = impulse = 0;

        cooldown = MathF.Max(0, cooldown - dt);
        if (s.Pivot <= 0 || speed < 2.8f)
        {
            run = accumulated = 0;
            Pose = default;
            return;
        }
        if (Pose.Time > 0)
        {
            float t = Pose.Time + dt;
            Pose = t >= Wait + Duration || busy ? default : Pose with { Time = t };
        }
        if (!busy && cooldown == 0 && run >= .10f && prior >= 2.8f)
        {
            const float window = .185f;
            float decay = MathF.Exp(-dt / window);
            float contribution = MathF.Abs(angle) >= .70f ? angle : angle * (1 - decay) * window / dt;
            accumulated = accumulated * decay + contribution;
            float bend = MathF.Abs(accumulated);
            if (bend >= .70f)
            {
                float size = (.80f + .20f * LegIk.SmoothStep(.70f, 1.42f, bend))
                           * LegIk.SmoothStep(2.8f, 5.4f, MathF.Min(prior, speed)) * s.Pivot;
                if (size > .08f)
                {
                    Pose = new(dt, size, MathF.CopySign(1, accumulated));
                    cooldown = Wait + Duration;
                    accumulated = 0;
                }
            }
        }
        else accumulated = 0;
        run = MathF.Min(.2f, run + dt);
    }

    public static Quaternion Neck(in MotionPose body, Vector3 forward, Quaternion added,
        float strength, float yaw)
    {
        var steady = body with { Bank = body.Bank * (1 - .70f * strength),
            Pitch = body.Pitch * (1 - .42f * strength) };
        var desired = Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw * (MathF.PI / 180f))
                    * steady.Upper(forward, .45f) * steady.Upper(forward, .55f);
        return Quaternion.Normalize(desired * Quaternion.Conjugate(added));
    }
}

internal readonly record struct PivotOffset(float Down, float Side, float Yaw);

internal enum PivotStatus { Waiting, Uneven, FeetHigh, Loaded, Lifted, Reached, Finished }

internal struct TurnPlant
{
    private bool chosen, released, cancelled;
    private Vector3 anchor;
    private float start;
    public int Foot { get; private set; }
    public readonly bool Chosen => chosen;
    public PivotStatus Status { get; private set; }
    public float Correction { get; private set; }

    public PivotOffset Apply(in TurnPose turn, Quaternion rotation, Vector3 scale, float leg,
        ReadOnlySpan<Vector3> world, ReadOnlySpan<FootPlan.Foot> feet, ReadOnlySpan<float> stance,
        Span<Vector3> extra, Span<Quaternion> footRot)
    {
        float length = leg * scale.Y;
        Correction = 0;
        if (turn.Time <= 0 || !(length > .01f))
        {
            this = default;
            return default;
        }
        if (cancelled || Status == PivotStatus.Finished || (!chosen && turn.Time > RunningTurn.Wait)) return default;
        if (!StopShuffle.OnLevelGround(feet, length))
        {
            if (chosen)
            {
                chosen = false;
                cancelled = true;
            }
            Status = PivotStatus.Uneven;
            return default;
        }
        if (!chosen)
        {
            static float Score(in FootPlan.Foot f, float planted) =>
                f.Up >= .115f ? -10 : planted - 4 * MathF.Max(f.Up, 0)
                    + (float.IsFinite(f.Speed) ? .30f * (1 - LegIk.SmoothStep(.6f, 3, f.Speed)) : 0);
            float diff = Score(feet[0], stance[0]) - Score(feet[1], stance[1]);
            Foot = MathF.Abs(diff) < .12f ? (turn.Sign > 0 ? 1 : 0) : (diff > 0 ? 0 : 1);
            if (feet[Foot].Up >= .115f) { Status = PivotStatus.FeetHigh; return default; }
            anchor = world[Foot] + Vector3.Transform(extra[Foot] * scale, rotation);
            start = turn.Time;
            chosen = true;
            Status = PivotStatus.Loaded;
        }

        float time = turn.Time - start;
        if (time >= RunningTurn.Duration)
        {
            chosen = false;
            Status = PivotStatus.Finished;
            return default;
        }
        float load = turn.Strength * LegIk.SmoothStep(0, .065f, time)
                   * (1 - LegIk.SmoothStep(.120f, RunningTurn.Duration, time));
        float push = turn.Strength * LegIk.SmoothStep(.10f, .17f, time)
                   * (1 - LegIk.SmoothStep(.17f, RunningTurn.Duration, time));
        float side = (Foot == 0 ? 1 : -1) * (.042f * load - .028f * push);
        var delta = anchor - world[Foot];
        delta.Y = 0;
        float reach = delta.Length() / length;
        if (time >= .16f) released = true;
        if (!released && (feet[Foot].Up >= .15f || !float.IsFinite(reach) || reach >= .24f))
        {
            released = true;
            Status = feet[Foot].Up >= .15f ? PivotStatus.Lifted : PivotStatus.Reached;
        }
        if (!released)
        {
            float grip = MathF.Min(1, turn.Strength) * (1 - LegIk.SmoothStep(.085f, .16f, time))
                       * (1 - LegIk.SmoothStep(.045f, .15f, feet[Foot].Up))
                       * (1 - LegIk.SmoothStep(.075f, .24f, reach));
            var local = Vector3.Transform(delta, Quaternion.Inverse(rotation)) / scale;
            local.Y = extra[Foot].Y;
            if (local.LengthSquared() > .01f * leg * leg)
                local = Vector3.Normalize(local) * (.10f * leg);
            var before = extra[Foot];
            extra[Foot] = Vector3.Lerp(before, local, grip);
            Correction = ((extra[Foot] - before) * scale).Length();
            float twist = -.29f * turn.Sign * grip * LegIk.SmoothStep(0, .04f, time);
            footRot[Foot] = Quaternion.CreateFromAxisAngle(Vector3.UnitY, twist) * footRot[Foot];
        }
        return new(.072f * load, side, -turn.Sign * (10f * load - 5f * push));
    }
}
