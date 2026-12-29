using System.Numerics;

namespace Lightwarden;

internal readonly record struct MotionOptions(float Independent, float Prediction, float Weapon,
    float Combat, float Wind, float Snow, float Water, float Adaptive)
{
    public bool ReadSurface => Snow > 0 || Water > 0;
    public bool Probe => Prediction > 0 || Adaptive > 0;
}

internal readonly record struct MotionInputs(MotionOptions Options, bool Drawn = false, bool Fighting = false,
    bool Ability = false, Vector2 Wind = default, int Surface = -1, bool AnimationLock = false)
{
    public bool Restricted => Drawn || Fighting || Ability;
}

internal struct MotionResponse
{
    private bool initialized;
    private float gustClock, quiet, snow, water;
    public float Gain { get; private set; }
    public Vector2 Breeze { get; private set; }
    public readonly float StepHeight => MathF.Max(.065f * snow, .085f * water);

    public MotionTuning Step(MotionInputs state, MotionTuning tune, bool walking, float dt, float speed)
    {
        var opt = state.Options;
        if (!float.IsFinite(dt) || dt <= 0 || dt > .15f) { this = default; return tune; }
        quiet = state.Ability ? .10f : MathF.Max(0, quiet - dt);
        bool guarded = state.Restricted || quiet > 0;
        var target = (walking ? 1 : opt.Independent) *
            (quiet > 0 ? 0 : state.Fighting ? opt.Combat : state.Drawn ? opt.Weapon : 1);
        Gain = initialized ? LegIk.Approach(Gain, target, dt / .15f) : target;
        initialized = true;
        if (!walking) tune = tune with { Stairs = 0, Stride = 0 };
        var fade = 1 - LegIk.SmoothStep(5, 9, speed) * .68f;
        snow = LegIk.Approach(snow, !guarded && state.Surface == 7 ? opt.Snow * fade : 0, dt * 4);
        water = LegIk.Approach(water, !guarded && state.Surface == 11 ? opt.Water * fade : 0, dt * 4);
        if (opt.Wind > 0 || Breeze != default)
        {
            gustClock += dt;
            var gust = .82f + .11f * MathF.Sin(1.73f * gustClock) + .07f * MathF.Sin(3.17f * gustClock);
            var wind = !guarded && float.IsFinite(state.Wind.LengthSquared()) ? state.Wind : default;
            var lean = -wind * (.30f * opt.Wind * gust);
            Breeze += (lean - Breeze) * (1 - MathF.Exp(-dt / (lean == default ? .40f : 1.25f)));
            if (Breeze.LengthSquared() < .0001f && lean == default) Breeze = default;
        }
        if (guarded) return tune with { Shuffle = false, Smooth = false, Sound = false, Still = 0,
            Balance = 0, Blend = 0, Push = 0, Head = 0, Pivot = 0, Counter = 0, Roll = 0, Stairs = 0, Stride = 0 };
        return tune with { Push = tune.Push * (1 - .25f * MathF.Max(snow, water)) };
    }

    public readonly Vector2 Lean(Vector3 facing)
    {
        var f = new Vector2(facing.X, facing.Z);
        return new(Vector2.Dot(Breeze, new(f.Y, -f.X)), Vector2.Dot(Breeze, f));
    }
}
