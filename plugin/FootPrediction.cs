using System.Numerics;

namespace Lightwarden;

internal interface IFootGround
{
    bool Read(Vector2 at, float near, out float y);
}

internal readonly record struct FootProbe(Vector2 From, Vector2 Target, Vector2 Toe, Vector2 Heading,
    float StartY, float Leg, float Power, float Adaptive = 0);
internal readonly record struct FootFit(Vector2 Shift, float Floor, float High, float Rise, bool Valid, bool Adaptive = false);
internal readonly record struct FootOffset(Vector2 Shift, float ToeDown, float Pelvis, float Mix, float Lift);

internal static class FootPlacement
{
    public static FootFit Fit<T>(ref T ground, in FootProbe p, float near) where T : struct, IFootGround
    {
        if (!((p.Power > 0 || p.Adaptive > 0) && p.Leg > .1f && float.IsFinite(near + p.StartY))) return default;
        var extent = Vector2.Distance(p.From, p.Target);
        if (!float.IsFinite(extent + p.Toe.X + p.Toe.Y + p.Heading.X + p.Heading.Y)) return default;
        if (extent < .07f || extent > 4.2f || MathF.Abs(near - p.StartY) > .28f + .92f * extent) return default;
        if (!ground.Read(p.Target, near, out var y) || MathF.Abs(y - near) > .28f) return default;
        var axis = p.Heading * Math.Clamp(.12f * p.Leg, .06f, .12f);
        bool edge = Edge(ref ground, p.Target, axis, y);
        float high = y;
        for (int i = 1; i <= 5; i++)
        {
            float t = i / 6f;
            var q = Vector2.Lerp(p.From, p.Target, t);
            var hint = p.StartY + t * (near - p.StartY);
            if (!ground.Read(q, hint, out var h) || MathF.Abs(h - hint) > .31f) return default;
            if (!edge) edge = Edge(ref ground, q, axis, h);
            high = MathF.Max(high, y + Math.Clamp(h - hint, 0, .19f));
        }
        if (p.Adaptive > 0)
        {
            var wider = Support(ref ground, p, near, y);
            if (wider.Valid) return wider;
        }
        if (p.Power <= 0) return default;
        float best = float.PositiveInfinity;
        FootFit result = default;
        float quantum = Math.Clamp(.03f * p.Leg, .016f, .03f);
        for (int i = 0; i < 7; i++)
        {
            var dist = ((i + 1) / 2) * (i % 2 == 0 ? -quantum : quantum);
            var shift = p.Heading * (dist * p.Power);
            var heel = p.Target + shift;
            if (!ground.Read(heel, near, out float h) ||
                !ground.Read(heel + p.Toe * .55f, near, out float mid) ||
                !ground.Read(heel + p.Toe, near, out float ball) ||
                !ground.Read(heel + p.Toe * 1.22f, near, out float toe)) continue;
            var range = MathF.Max(MathF.Max(h, toe), MathF.Max(ball, mid)) -
                        MathF.Min(MathF.Min(h, toe), MathF.Min(ball, mid));
            if (range > .26f || MathF.Abs(ball - near) > .25f || MathF.Abs(ball - y) > .24f) continue;
            if (range > .045f && MathF.Min(MathF.Abs(h - mid), MathF.Abs(ball - mid)) < .015f) edge = true;
            float score = MathF.Abs(dist) * .65f + range * 2 + MathF.Abs(ball - toe)
                        + MathF.Abs(ball - mid) + MathF.Abs(ball - y) * .4f;
            if (score >= best) continue;
            best = score;
            result = new(shift, ball, MathF.Max(ball, high), ball - p.StartY, true);
            if (i == 0 && range < .006f) break;
        }
        return edge ? result : default;
    }

    private static FootFit Support<T>(ref T ground, in FootProbe p, float near, float y) where T : struct, IFootGround
    {
        if (p.Toe.LengthSquared() < .001f) return default;
        var side = Vector2.Normalize(new Vector2(p.Toe.Y, -p.Toe.X));
        var half = side * Math.Clamp(.044f * p.Leg, .022f, .048f);
        var best = float.PositiveInfinity;
        FootFit result = default;
        for (int i = 0; i < 7; i++)
        {
            int sign = i % 2 == 0 ? -1 : 1;
            var delta = i == 0 ? default : (half * (sign * 1.25f) +
                (i < 3 ? default : p.Heading * (i < 5 ? .035f : -.035f))) * p.Adaptive;
            var a = p.Target + delta;
            var b = a + p.Toe;
            if (!ground.Read(a - half, near, out float l) || !ground.Read(a + half, near, out float r) ||
                !ground.Read(b - half, near, out float u) || !ground.Read(b + half, near, out float v) ||
                !ground.Read((a+b)*.5f, near, out float middle))
            {
                if (i == 0) return default;
                continue;
            }
            float low = MathF.Min(middle, MathF.Min(MathF.Min(l,r), MathF.Min(u,v)));
            float top = MathF.Max(middle, MathF.Max(MathF.Max(l,r), MathF.Max(u,v)));
            if (i == 0)
            {
                if (MathF.Max(MathF.Abs(l-r), MathF.Abs(u-v)) < .045f || top-low > .22f) return default;
                continue;
            }
            float score = top-low + .25f * delta.Length();
            if (score >= best || top-low > .026f || MathF.Abs(middle-y) > .05f) continue;
            best = score;
            result = new(delta, middle, middle, middle-p.StartY, true, true);
        }
        return result;
    }

    private static bool Edge<T>(ref T ground, Vector2 at, Vector2 axis, float y) where T : struct, IFootGround
    {
        if (!ground.Read(at - axis, y, out float a) || !ground.Read(at + axis, y, out float b)) return false;
        var l = MathF.Abs(y - a);
        var r = MathF.Abs(y - b);
        return MathF.Min(l, r) < .016f && MathF.Max(l, r) is > .045f and < .26f;
    }
}

internal struct LandingTrack
{
    private struct Cycle
    {
        public float Swing, Stance, Speed;
        public Vector2 Offset, Toe;
        public void Learn(float seconds, float hold, float speed, Vector2 local, Vector2 toe)
        {
            float t = Swing == 0 ? 1 : .35f;
            Swing += t * (seconds - Swing);
            Stance += t * (hold - Stance);
            Speed += t * (speed - Speed);
            Offset = Vector2.Lerp(Offset, local, t);
            Toe = Vector2.Lerp(Toe, toe, t);
        }
    }
    private Cycle walk, run, sprint;
    private Vector2 start, heading, target, adjustment;
    private float elapsed, held, startY, launchSpeed, mix, floor, lift, toeAngle, anticipation, sinceRead;
    private bool planted, swinging, committed, abandon;
    private FootFit fit;
    public FootProbe Request { get; private set; }
    public readonly bool Pending => Request.Power > 0 || Request.Adaptive > 0;
    public readonly bool Active => planted || swinging || mix > 0 || lift > 0;
    public readonly bool Locked => committed;
    public readonly Vector2 Target => target;
    public int Landings { get; private set; }

    public void Answer(FootFit sample)
    {
        if (!Pending) return;
        Request = default;
        sinceRead = 0;
        fit = sample;
        target = queried;
    }
    private Vector2 queried;

    public FootOffset Update(float dt, float speed, Vector2 dir, Vector2 root, Vector2 ankle,
        Vector2 toe, float leg, float rootY, float power, float surface, ref FootPlan.Foot foot, float adaptive = 0)
    {
        if (!foot.Valid || dt <= 0 || dt > .10f || !float.IsFinite(dt + speed + dir.X + dir.Y + leg + root.X + root.Y +
            ankle.X + ankle.Y + toe.X + toe.Y + foot.Speed + foot.Up + foot.GHeel + rootY) ||
            leg < .1f || speed < .65f || dir.LengthSquared() < .8f || (power <= 0 && adaptive <= 0 && surface <= 0))
        {
            return Release(dt);
        }
        ref var cycle = ref (speed < 3.6f ? ref walk : ref (speed < 7.25f ? ref run : ref sprint));
        Vector2 right = new(dir.Y, -dir.X);
        bool low = MathF.Abs(foot.Up) < .17f && foot.Speed < Math.Clamp(speed * .45f, .85f, 2f);
        bool high = MathF.Abs(foot.Up) > .19f || foot.Speed > Math.Clamp(speed * .72f, 1.5f, 3.2f);
        if (Pending) Answer(default);
        sinceRead += dt;
        if (!swinging && high && planted)
        {
            swinging = true;
            planted = false;
            heading = dir;
            launchSpeed = speed;
            sinceRead = 1;
            elapsed = 0;
            committed = abandon = false;
            fit = default;
        }
        if (swinging)
        {
            elapsed += dt;
            if (Vector2.Dot(dir, heading) < .91f || MathF.Abs(speed - launchSpeed) > .25f * launchSpeed ||
                elapsed > .86f || (cycle.Swing > 0 && elapsed > cycle.Swing * 1.45f)) abandon = true;
            if (low)
            {
                if (!abandon && elapsed is >= .10f and <= .84f && held >= .022f)
                {
                    var rel = ankle - root;
                    cycle.Learn(elapsed, held, speed, new(Vector2.Dot(rel, dir), Vector2.Dot(rel, right)),
                        new(Vector2.Dot(toe, dir), Vector2.Dot(toe, right)));
                    if (fit.Valid && Vector2.Distance(ankle, target) < Math.Clamp(.115f * leg, .06f, .11f))
                        Landings++;
                    else fit = default;
                }
                else fit = default;
                swinging = false;
                committed = false;
                held = 0;
            }
        }
        if (!swinging && low)
        {
            if (!planted) held = 0;
            planted = true;
            held += dt;
            start = ankle;
            startY = foot.GHeel;
            if (fit.Valid && (Vector2.Distance(ankle, target) > .14f || held > cycle.Stance + .1f ||
                MathF.Abs(rootY - fit.Floor) > .46f * leg)) fit = default;
        }
        var phase = !swinging ? 1 : Math.Clamp(elapsed / (cycle.Swing > 0 ? cycle.Swing : .34f), 0, 1);
        bool learnt = cycle.Swing > 0 && MathF.Abs(cycle.Speed - speed) < .20f * speed;
        if (swinging && !abandon && learnt && (power > 0 || adaptive > 0) && !committed)
        {
            if (phase < .67f)
            {
                queried = root + dir * (speed * (cycle.Swing - elapsed) + cycle.Offset.X) + right * cycle.Offset.Y;
                var shoe = dir * cycle.Toe.X + right * cycle.Toe.Y;
                if (((!fit.Valid && sinceRead > .06f) || Vector2.DistanceSquared(queried, target) > .000225f) &&
                    shoe.LengthSquared() > .001f && shoe.LengthSquared() < .16f)
                    Request = new(start, queried, shoe, dir, startY, leg, power, adaptive);
            }
            else committed = true;
        }
        var selected = fit.Adaptive ? adaptive : power;
        if (abandon || selected <= 0 || (swinging && !learnt)) fit = default;
        var strength = fit.Valid ? selected : 0;
        mix = LegIk.Approach(mix, strength, dt / .085f);
        var reach = LegIk.SmoothStep(.15f, .88f, phase);
        var goal = fit.Valid ? fit.Shift * reach : Vector2.Zero;
        adjustment = Vector2.Lerp(adjustment, goal, 1 - MathF.Exp(-dt / .035f));
        if (adjustment.LengthSquared() < 1e-8f && goal == default) adjustment = default;

        var arc = LegIk.SmoothStep(0, .43f, phase) * (1 - LegIk.SmoothStep(.63f, 1, phase));
        if (fit.Valid)
        {
            float y = fit.Floor - fit.Rise * (1 - LegIk.SmoothStep(.1f, .95f, phase));
            var obstacle = MathF.Max(y, fit.High);
            float margin = MathF.Max(0, .045f - foot.Up * leg);
            floor = y + Math.Clamp(obstacle + margin - y, 0, .24f * leg) * arc;
        }
        if (mix > 0)
        {
            floor = Math.Clamp(floor, rootY - .38f * leg, rootY + .46f * leg);
            foot.GHeel += (floor - foot.GHeel) * mix;
            foot.GToe = float.IsFinite(foot.GToe) ? foot.GToe + (floor - foot.GToe) * mix : foot.GHeel;
            foot.Side *= 1 - mix;
        }
        toeAngle = LegIk.Approach(toeAngle, fit.Valid && fit.Rise < -.045f ? .085f * arc * mix : 0, dt * 1.25f);
        var hip = fit.Valid && swinging ? Math.Clamp(fit.Rise * .09f, -.018f, .018f) * reach * mix : 0;
        anticipation += (hip - anticipation) * (1 - MathF.Exp(-dt / .105f));
        var soft = LegIk.SmoothStep(.04f, .46f, phase) * (1 - LegIk.SmoothStep(.67f, 1, phase));
        lift = LegIk.Approach(lift, !abandon && swinging ? soft * surface * leg * (1 - mix) : 0, dt * 1.4f);
        return new(adjustment, toeAngle, anticipation, mix, lift);
    }

    public FootOffset Release(float dt)
    {
        if (!(dt > 0 && dt < .12f)) { this = default; return default; }
        var a = adjustment;
        var l = lift;
        var bend = toeAngle;
        var hip = anticipation;
        var count = Landings;
        this = default;
        Landings = count;
        var fade = MathF.Exp(-dt / .035f);
        adjustment = a.LengthSquared() > 1e-8f ? a * fade : default;
        anticipation = MathF.Abs(hip) > .0001f ? hip * fade : 0;
        lift = LegIk.Approach(l, 0, dt * 1.4f);
        toeAngle = LegIk.Approach(bend, 0, dt * 1.25f);
        return new(adjustment, toeAngle, anticipation, 0, lift);
    }
}
