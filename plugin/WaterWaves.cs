using System;
using System.Collections.Generic;

namespace Lightwarden;

public sealed class WaterWaves
{
    private static readonly Dictionary<int, float> LevelOfWeather = new()
    {
        [1] = 0.15f,
        [2] = 0.25f,
        [3] = 0.35f,
        [4] = 0.10f,
        [5] = 0.70f,
        [6] = 1.00f,
        [7] = 0.50f,
        [8] = 0.45f,
        [9] = 0.60f,
        [10] = 0.85f,
        [11] = 0.60f,
        [12] = 0.70f,
        [13] = 0.15f,
        [14] = 0.10f,
        [15] = 0.35f,
        [16] = 0.90f,
    };
    public const float OtherLevel = 0.30f;
    public const float EaseSeconds = 6f;

    public static float TableLevel(int weather) => LevelOfWeather.TryGetValue(weather, out var v) ? v : OtherLevel;
    /// <summary>The weather's level.</summary>
    public static float LevelFor(int weather, IReadOnlyDictionary<string, float>? own)
        => own != null && own.TryGetValue(Clouds.Key(weather), out var v) && float.IsFinite(v) ? Math.Clamp(v, 0f, 1f) : TableLevel(weather);

    public float Level { get; private set; }
    private bool started;
    private RampedValue ramp;

    /// <summary>One frame. known.</summary>
    public void Step(int weather, bool known, float dt, bool snap, IReadOnlyDictionary<string, float>? own, WeatherRamp? r)
    {
        if (snap) started = false;
        if (!known) { ramp.Reset(); return; }
        var target = LevelFor(weather, own);
        if (!started || !float.IsFinite(Level)) { Level = target; started = true; ramp.Reset(); return; }
        if (r != null && r.Active && r.Applies && r.To == weather) { Level = ramp.Step(Level, target, r); return; }
        ramp.Reset();
        var k = 1f - MathF.Exp(-Math.Clamp(float.IsFinite(dt) ? dt : 0f, 0f, 1f) / (EaseSeconds / 3f));
        Level += (target - Level) * k;
    }
}
