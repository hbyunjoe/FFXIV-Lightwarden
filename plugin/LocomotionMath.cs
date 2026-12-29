using System.Numerics;

namespace Lightwarden;

[Serializable]
public sealed class LocomotionSettings
{
    public bool Enabled = true;
    public bool IndependentMotion, PredictStairs, WeaponMotion, WindMotion, SnowMotion, WadeMotion;
    public float IndependentSize = 1, PredictionSize = 1, WeaponSize = .65f, CombatSize = .45f;
    public float WindSize = 1, SnowSize = 1, WadeSize = 1;
    public bool AdaptiveFeet;
    public float AdaptiveSize = 1;
    internal MotionOptions Options(bool walk) => new(
        !walk && IndependentMotion ? Limit(IndependentSize, 1) : 0,
        walk && PredictStairs ? Limit(PredictionSize, 1) : 0,
        WeaponMotion ? Limit(WeaponSize, 1) : 0, WeaponMotion ? Limit(CombatSize, 1) : 0,
        WindMotion ? Limit(WindSize, 1.4f) : 0, SnowMotion ? Limit(SnowSize, 1.4f) : 0,
        WadeMotion ? Limit(WadeSize, 1.4f) : 0,
        walk && AdaptiveFeet ? Limit(AdaptiveSize, 1) : 0);
    public bool PushOff = true;
    public float PushSize = 1.35f;
    public bool SmoothShuffle = true, PlantTurns = true, SteadyHead = true;
    public float PivotSize = 1.40f, HeadSize = 1.40f;
    public bool TurnInPlace = true, BlendGaits = true, HeavyLandings = true, TerrainSteps = true;
    public float TurnStepSize = .46f, BlendSeconds = .28f, LandingWeight = 1.38f, TerrainWeight = 1f;
    public bool RefinePlant = true, CounterTurn = true, RollSteps = true, IdleBalance = true, StairSteps = true;
    public float CounterSize = .87f, RollSize = .81f, IdleSize = .86f, StairSize = .63f;
    public bool WeightedStops = true;
    public bool Shuffle = true;
    public float ShuffleSize = 1f;
    public bool ShuffleSound = true, ShuffleBoots;
    public bool MatchShuffleSound = true;
    public int ShuffleSurface;
    public float ShuffleVolume = 1f;
    public float StopTime = .75f, StopDip = .051f;
    public float Turn = 6.7f, Start = 6.7f, Stop = 11.2f, HipLag = 11.9f, Shoulders = 5.7f;
    public float HalfLife = .30f, Grade = 10f, Transfer = .030f, Landing = .120f, Hold = .85f;

    internal MotionTuning Read() => new(
        Limit(Turn, 24), Limit(Start, 16), Limit(Stop, 18), Limit(HipLag, 20), Limit(Shoulders, 16),
        Limit(HalfLife, .30f, .04f), Limit(Grade, 10), Limit(Transfer, .04f), Limit(Landing, .12f), Limit(Hold, 1),
        WeightedStops, Limit(StopTime, .75f, .30f), Limit(StopDip, .095f), Shuffle, Limit(ShuffleSize, 1.4f),
        WeightedStops && Shuffle && ShuffleSound && Limit(ShuffleVolume, 1) > 0 && Limit(ShuffleSize, 1.4f) > 0,
        PushOff ? Limit(PushSize, 2) : 0, WeightedStops && Shuffle && SmoothShuffle && Limit(ShuffleSize, 1.4f) > 0,
        PlantTurns ? Limit(PivotSize, 1.4f) : 0, SteadyHead ? Limit(HeadSize, 1.4f) : 0,
        TurnInPlace ? Limit(TurnStepSize, 1.4f) : 0, BlendGaits ? Limit(BlendSeconds, .28f, .08f) : 0,
        HeavyLandings ? Limit(LandingWeight, 1.4f) : 0, TerrainSteps ? Limit(TerrainWeight, 1.4f) : 0,
        RefinePlant, CounterTurn ? Limit(CounterSize, 1.4f) : 0, RollSteps ? Limit(RollSize, 1.4f) : 0,
        IdleBalance ? Limit(IdleSize, 1.4f) : 0, StairSteps ? Limit(StairSize, 1.4f) : 0);
    private static float Limit(float v, float max, float min = 0) => float.IsFinite(v) ? Math.Clamp(v, min, max) : min;
}

internal readonly record struct MotionTuning(float Turn, float Start, float Stop, float HipLag,
    float Shoulders, float HalfLife, float Grade, float Transfer, float Landing, float Hold,
    bool WeightedStops, float StopTime, float StopDip, bool Shuffle, float ShuffleSize, bool Sound = false,
    float Push = 0, bool Smooth = false, float Pivot = 0, float Head = 0,
    float Still = 0, float Blend = 0, float Impact = 0, float Stride = 0,
    bool Refine = false, float Counter = 0, float Roll = 0, float Balance = 0, float Stairs = 0);

internal readonly record struct StopPose(float Mix, float Lean, float Dip, float Brace, float Support,
    float Phase, float Strength, float Fade, float SupportAtStop)
{
    public float Setback => Dip * .60f;
}

internal struct StopCycle
{
    private float runTime, approach, lastSupport, strength, phase, fade, leg, releaseTime;
    private bool releasing, smooth;

    public StopPose Step(float speed, float dt, float support, in MotionTuning s)
    {
        if (!s.WeightedStops)
        {
            this = default;
            return default;
        }
        if (speed > .55f)
        {
            runTime = MathF.Min(.5f, runTime + dt);
            approach = MathF.Max(speed, approach - 14f * dt);
            lastSupport = MathF.Abs(support) > .15f ? support : lastSupport * MathF.Exp(-dt / .08f);
            if (strength > 0) releasing = true;
        }
        else
        {
            if (runTime >= .14f && approach > 1.2f)
            {
                strength = LegIk.SmoothStep(.09f, .25f, runTime) * Math.Clamp((approach - 1.2f) / 4.8f, 0, 1);
                leg = Math.Clamp(lastSupport, -1, 1);
                phase = 0;
                fade = 1;
                smooth = s.Smooth;
                releaseTime = 0;
                releasing = false;
            }
            runTime = approach = lastSupport = 0;
        }
        if (strength <= 0) return default;
        if (releasing && smooth)
        {
            releaseTime += dt;
            fade = 1 - LegIk.SmoothStep(0, .12f, releaseTime);
        }
        else
        {
            if (releasing) fade = MathF.Max(0, fade - dt / .085f);
            phase += dt / s.StopTime;
        }
        if (phase >= 1 || fade <= 0)
        {
            strength = 0;
            return default;
        }
        static float Pulse(float a, float b, float c, float d, float t) =>
            LegIk.SmoothStep(a, b, t) * (1 - LegIk.SmoothStep(c, d, t));
        float load = Pulse(0, .20f, .24f, .86f, phase);
        float lean = -Pulse(.025f, .275f, .36f, .76f, phase) + .10f * Pulse(.64f, .79f, .80f, 1, phase);
        float amount = strength * fade;
        float mix = LegIk.SmoothStep(0, .08f, phase) * fade;
        float brace = releasing ? 0 : (1 - LegIk.SmoothStep(.24f, .65f, phase)) * MathF.Sqrt(strength);
        return new(mix, strength * lean, amount * load * s.StopDip, brace, amount * load * leg,
            phase, strength, fade, leg);
    }
}

internal readonly record struct MotionPose(float Bank, float Pitch, float Hip, float Chest,
    float Side, float Compression, float Travel, StopPose Stop = default)
{
    public bool HasBody => MathF.Abs(Bank) + MathF.Abs(Pitch) + MathF.Abs(Hip) + MathF.Abs(Chest) > .025f
        || MathF.Abs(Side) + Compression > .0001f;

    public Quaternion Upper(Vector3 forward, float part)
    {
        const float radians = MathF.PI / 180f;
        var right = Vector3.Cross(Vector3.UnitY, forward);
        return Quaternion.CreateFromAxisAngle(Vector3.UnitY, Chest * part * radians)
             * Quaternion.CreateFromAxisAngle(right, Pitch * part * radians)
             * Quaternion.CreateFromAxisAngle(forward, -Bank * part * radians);
    }
}

internal struct MotionDrive
{
    private Vector3 previous;
    private Vector2 bearing;
    private bool ready, inAir;
    private StopCycle stop;
    private RunStart start;
    private RunningTurn corner;
    public readonly float Speed => speed;
    public readonly float Grade => grade;
    public readonly bool Settling => landing > 0 && landingTime < landingDuration;
    public readonly bool Airborne => inAir;
    public bool Reverse { get; private set; }
    public Touchdown Impact { get; private set; }
    public readonly TurnPose Pivot => corner.Pose;
    public readonly float HeadYaw => corner.Lead;
    public readonly StartPose Push => start.Pose;
    public readonly Vector2 TravelDirection => bearing;
    private float speed, turn, torque, thrust, pitch, grade, side, airTime, peak, landing, landingTime;
    private float descent, landingDuration;
    public int Epoch { get; private set; }

    public void Reset()
    {
        int next = unchecked(Epoch + 1);
        this = default;
        Epoch = next;
    }

    public MotionPose Step(Vector3 position, float dt, bool jumping, float support, in MotionTuning s)
    {
        if (!(dt > 0 && dt <= .10f) || !float.IsFinite(position.X + position.Y + position.Z + support))
        {
            Reset();
            return default;
        }

        var d = position - previous;
        previous = position;
        var horizontal = new Vector2(d.X, d.Z);
        float distance = horizontal.Length();
        if (!ready || distance > 13f * dt || MathF.Abs(d.Y) > 18f * dt)
        {
            Reset();
            ready = true;
            previous = position;
            return default;
        }

        if (jumping)
        {
            if (!inAir)
            {
                Reset();
                ready = inAir = true;
                previous = position;
                peak = position.Y;
            }
            airTime += dt;
            peak = MathF.Max(peak, position.Y);
            return default;
        }

        float now = distance / dt;
        if (inAir)
        {
            inAir = false;
            if (airTime > .09f && airTime < 3f)
            {
                descent = Math.Max(0, peak - position.Y);
                landing = LegIk.SmoothStep(.08f, .85f, descent);
            }
            landingTime = 0;
            speed = now;
        }
        landingTime += dt;
        landingDuration = .34f;
        Impact = default;
        float compression = landing * LegIk.SmoothStep(0, .075f, landingTime)
                          * (1 - LegIk.SmoothStep(.075f, .34f, landingTime)) * s.Landing;
        if (landing > 0 && s.Impact > 0 && s.Landing > 0)
        {
            Impact = Touchdown.Sample(landingTime, descent, landing, s.Landing, s.Impact);
            landingDuration = Impact.Duration;
            compression = Impact.Down;
        }
        if (landingTime > landingDuration) landing = 0;

        float rate = .69314718f / s.HalfLife;
        float decay = MathF.Exp(-rate * dt);
        const float rise = 1f / .037f;
        float attackDecay = MathF.Exp(-dt * rise);
        float response = rise * (decay - attackDecay) / (rise - rate);
        float angle = 0, slope = 0;
        float travel = LegIk.SmoothStep(.15f, 2.6f, now);
        if (now > .15f)
        {
            var b = horizontal / distance;
            if (speed > .15f && bearing.LengthSquared() > .5f)
            {
                float sine = bearing.Y * b.X - bearing.X * b.Y;
                float cosine = Vector2.Dot(bearing, b);
                angle = cosine < -.985f
                    ? MathF.CopySign(MathF.PI, MathF.Abs(turn) > .05f ? turn : support >= 0 ? 1 : -1)
                    : MathF.Atan2(sine, cosine);
                angle *= MathF.Min(travel, LegIk.SmoothStep(.15f, 2.6f, speed));
            }
            bearing = b;
            slope = Math.Clamp(d.Y / distance * 2f, -1f, 1f) * travel;
        }
        float priorSpeed = speed;
        Reverse = MathF.Abs(angle) > 1.65f;
        turn = Math.Clamp(turn + angle * .92f, -1, 1);
        thrust = Math.Clamp(thrust + (now - speed) / 4.5f, -1, 1);
        speed = now;
        torque = torque * attackDecay + turn * response;
        pitch = pitch * attackDecay + thrust * response;
        turn *= decay;
        thrust *= decay;
        grade += (slope - grade) * (1f - MathF.Exp(-dt / .115f));
        side += (Math.Clamp(support, -1, 1) * travel - side) * (1f - MathF.Exp(-dt / .06f));
        float acceleration = pitch * (pitch > 0 ? s.Start : s.Stop);
        StopPose catchStep = default;
        if (landing == 0)
            catchStep = stop.Step(now, dt, support, s);
        if (s.Push > 0 && landing == 0 && catchStep.Phase == 0)
            start.Update(now, dt, bearing, s.Push);
        else start = default;
        if ((s.Pivot > 0 || s.Head > 0) && landing == 0)
            corner.Step(angle, priorSpeed, now, dt, start.Pose.Time > 0 || catchStep.Phase > 0, s);
        else corner = default;
        if (catchStep.Mix >= 1 && pitch < 0)
        {
            pitch = 0;
            thrust = MathF.Max(thrust, 0);
        }
        float bend = acceleration + (catchStep.Lean * s.Stop - acceleration) * catchStep.Mix + grade * s.Grade;
        float shift = Math.Clamp(side + .65f * catchStep.Support, -1, 1);
        return new(torque * s.Turn, Math.Clamp(bend, -20, 20), -torque * s.HipLag, torque * s.Shoulders,
            shift * s.Transfer, compression + catchStep.Dip, travel, catchStep);
    }
}

internal struct MotionPlant
{
    private Vector2 point;
    private bool held, spent;

    public Vector2 Correction(Vector3 ankle, float leg, float speed, float stance, float hold, bool refine = false)
    {
        if (!(leg > .01f && speed >= 0 && speed < FootPlan.StanceFast && stance > .05f && hold > 0)
            || !float.IsFinite(ankle.X + ankle.Z + leg + stance + hold))
        {
            this = default;
            return default;
        }
        var at = new Vector2(ankle.X, ankle.Z);
        float catchSpeed = refine ? .94f : .75f;
        if (!held && !spent && speed <= catchSpeed && stance > (refine ? .18f : .3f))
        {
            point = at;
            held = true;
        }
        if (!held) return default;
        var delta = point - at;
        float extent = delta.Length() / leg;
        float release = refine ? .105f : .08f;
        if (extent >= release)
        {
            held = false;
            spent = true;
            return default;
        }
        float blend = (1 - LegIk.SmoothStep(refine ? .055f : .04f, release, extent))
                    * (1 - LegIk.SmoothStep(catchSpeed, FootPlan.StanceFast, speed));
        float load = refine ? LegIk.SmoothStep(.05f, .85f, stance) : stance;
        return delta * (blend * load * hold);
    }
}
