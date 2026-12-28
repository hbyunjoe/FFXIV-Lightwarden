using System.Numerics;

namespace Lightwarden;

internal struct StopShuffle
{
    internal const float CatchContact = .30f, GatherContact = .64f;
    private bool tried, running;
    private float amount, reach, from, supportStart, lastPhase;
    private bool smooth;
    private Vector3 leftCorrection, rightCorrection;
    private float leftRoll, rightRoll, shift;
    private Vector3 facing;
    public int Lead { get; private set; }
    public readonly bool Active => running;

    private static float Score(in FootPlan.Foot f, float plant)
    {
        float slow = float.IsFinite(f.Speed) ? 1 - LegIk.SmoothStep(.4f, 2, f.Speed) : .5f;
        return plant + .40f * slow - 2.5f * Math.Clamp(f.Up, 0, .3f);
    }

    internal static bool OnLevelGround(ReadOnlySpan<FootPlan.Foot> contact, float legWorld)
    {
        float low = float.MaxValue, high = float.MinValue;
        for (int i = 0; i < 2; ++i)
        {
            var f = contact[i];
            if (!f.Valid || !float.IsFinite(f.GHeel + f.GToe + f.Up + f.Side) || MathF.Abs(f.Side) > .24f)
                return false;
            low = MathF.Min(low, MathF.Min(f.GHeel, f.GToe));
            high = MathF.Max(high, MathF.Max(f.GHeel, f.GToe));
        }
        return high - low <= MathF.Min(.055f, legWorld * .055f);
    }

    private static float Pulse(float t, float a, float b) =>
        4 * LegIk.SmoothStep(a, b, t) * (1 - LegIk.SmoothStep(a, b, t));

    public float Plan(in StopPose stop, in MotionTuning settings, Vector2 heading, Quaternion rotation,
        Vector3 forward, float rest, float leg, float scale, ReadOnlySpan<Vector3> ankles,
        ReadOnlySpan<FootPlan.Foot> contact, ReadOnlySpan<float> stance, Span<Vector3> extra, Span<Quaternion> footRot)
    {
        float t = stop.Phase;
        if (!settings.Shuffle || settings.ShuffleSize <= 0 || stop.Strength < .16f || t <= 0 || t >= 1)
        {
            this = default;
            return 0;
        }
        if (t < lastPhase) this = default;
        lastPhase = t;
        var now = Vector3.Transform(forward, rotation);
        if (!tried)
        {
            tried = true;
            if (t > .34f || stop.Fade < 1 || now.X * heading.X + now.Z * heading.Y < .70f ||
                !OnLevelGround(contact, leg * scale)) return 0;
            float left = (Vector3.Dot(ankles[0], forward) - rest) / leg;
            float right = (Vector3.Dot(ankles[1], forward) - rest) / leg;
            float balance = Score(contact[0], stance[0]) - Score(contact[1], stance[1])
                            + .7f * stop.SupportAtStop;
            Lead = MathF.Abs(balance) > .12f ? (balance > 0 ? 1 : 0) : (left >= right ? 0 : 1);
            from = Math.Clamp(Lead == 0 ? left : right, -.26f, .22f);
            supportStart = Math.Clamp(Lead == 0 ? right : left, -.22f, .12f);
            facing = now;
            amount = MathF.Min(1.4f, settings.ShuffleSize * MathF.Sqrt(stop.Strength));
            reach = MathF.Min(.225f, .175f * amount);
            smooth = settings.Smooth;
            running = true;
        }
        if (!running) return 0;
        if (!OnLevelGround(contact, leg * scale))
        {
            running = false;
            return 0;
        }
        if (smooth && stop.Fade < 1)
        {
            for (int i = 0; i < 2; i++)
            {
                float fade = stop.Fade * (1 - LegIk.SmoothStep(.08f, .20f, contact[i].Up));
                var delta = (i == 0 ? leftCorrection : rightCorrection) * fade;
                delta.Y = MathF.Max(delta.Y, -leg * MathF.Max(0, contact[i].Up));
                extra[i] += delta;
                float pitch = i == 0 ? leftRoll : rightRoll;
                footRot[i] = LegIk.Pitch(forward, pitch * fade) * footRot[i];
            }
            return shift * stop.Fade;
        }
        if (Vector3.Dot(now, facing) < .96f)
        {
            running = false;
            return 0;
        }

        float catchUp = LegIk.SmoothStep(0, CatchContact, t);
        float land = Pulse(t, 0, CatchContact);
        float gather = Pulse(t, .33f, GatherContact);
        float settle = Pulse(t, .66f, .985f);
        float enter = LegIk.SmoothStep(0, smooth ? .235f : .145f, t);
        static float Ease(float x) => x * x * x * (10 + x * (6 * x - 15));
        if (smooth) catchUp = Ease(Math.Clamp(t / CatchContact, 0, 1));
        for (int i = 0; i < 2; i++)
        {
            bool lead = i == Lead;
            float travel = lead ? from + (reach - from) * catchUp : supportStart;
            float release = lead ? LegIk.SmoothStep(.66f, .985f, t) : LegIk.SmoothStep(.33f, GatherContact, t);
            if (smooth) release = Ease(Math.Clamp(lead ? (t - .66f) / .325f : (t - .33f) / (GatherContact - .33f), 0, 1));
            float arc = lead ? (.066f * land + .036f * settle) : .046f * gather;
            float sweep = lead ? 0 : .066f * gather;
            float blend = enter * (1 - release);
            var current = ankles[i] + extra[i];
            float distance = (rest + leg * travel - Vector3.Dot(current, forward)) * blend + leg * sweep * amount;
            float lift = arc * amount;
            float height = (lift - contact[i].Up * MathF.Max(blend, Math.Clamp(arc * 15, 0, 1))) * leg;
            if (smooth)
            {
                float up = contact[i].Up;
                float retain = lead ? 1 - LegIk.SmoothStep(.10f, CatchContact, t) : 1 - enter;
                float native = MathF.Max(up, 0) * (retain + release);
                height = (MathF.Max(native, lift) - up) * leg;
                if (up < 0) height = (lift - up * blend) * leg;
            }
            var correction = forward * Math.Clamp(distance, -.34f * leg, .34f * leg)
                           + Vector3.UnitY * Math.Clamp(height, -.20f * leg, .15f * leg);
            extra[i] += correction * stop.Fade;
            float roll = lead ? (.16f * land - .065f * settle) : .085f * gather;
            if (smooth)
            {
                if (i == 0) { leftCorrection = correction; leftRoll = roll * amount; }
                else { rightCorrection = correction; rightRoll = roll * amount; }
            }
            footRot[i] = LegIk.Pitch(forward, roll * amount * stop.Fade) * footRot[i];
        }
        shift = (Lead == 0 ? 1 : -1) * (gather - .6f * settle) * amount;
        return shift * stop.Fade;
    }
}
