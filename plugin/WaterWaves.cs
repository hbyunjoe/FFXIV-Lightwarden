// (plugin 1.83 W1) The water, stage 1: the waves by weather and wind. Their level per weather (0 calm .. 1 storm) and its ease, for the
// add-on's waves (water_waves.hpp, Lightwarden-Water.hlsl's fifth build). Pure: no game reads here. Plugin.cs steps it each frame with
// the weather the overcast readings already take (Weatherman's included) and the weather change's ramp (WeatherRamp.cs): with
// "Weather changes: one ramp" the level goes from where it was to the new weather's with the clouds and the fog, else by its own ease.
// The table is a first guess to tune by eye (calm in Clear Skies, a chop in Wind, rough in Gales and storms), never measured: the game
// has no wave height by weather of its own (its wave maps slide the same in every weather; round 1.82 W0).
using System;
using System.Collections.Generic;

namespace Lightwarden;

public sealed class WaterWaves
{
    // the level per weather (the game's Weather sheet's ids, as Clouds.Weathers lists them); anything else: OtherLevel
    private static readonly Dictionary<int, float> LevelOfWeather = new()
    {
        [1] = 0.15f,   // Clear Skies: calm, a few ripples
        [2] = 0.25f,   // Fair Skies
        [3] = 0.35f,   // Clouds
        [4] = 0.10f,   // Fog: still air
        [5] = 0.70f,   // Wind: a chop
        [6] = 1.00f,   // Gales: rough
        [7] = 0.50f,   // Rain
        [8] = 0.45f,   // Showers
        [9] = 0.60f,   // Thunder
        [10] = 0.85f,  // Thunderstorms
        [11] = 0.60f,  // Dust Storms
        [12] = 0.70f,  // Sandstorms
        [13] = 0.15f,  // Hot Spells
        [14] = 0.10f,  // Heat Waves
        [15] = 0.35f,  // Snow
        [16] = 0.90f,  // Blizzards
    };
    public const float OtherLevel = 0.30f;   // a weather not on the list (the game's special weathers)
    public const float EaseSeconds = 6f;     // without the ramp: most of the way in about this long (the fog's per-weather values' pace)

    public static float TableLevel(int weather) => LevelOfWeather.TryGetValue(weather, out var v) ? v : OtherLevel;
    /// <summary>The weather's level: the user's own where he set one (the settings' "weather id" -> 0..1), else the table's.</summary>
    public static float LevelFor(int weather, IReadOnlyDictionary<string, float>? own)
        => own != null && own.TryGetValue(Clouds.Key(weather), out var v) && float.IsFinite(v) ? Math.Clamp(v, 0f, 1f) : TableLevel(weather);

    public float Level { get; private set; }
    private bool started;
    private RampedValue ramp;

    /// <summary>One frame. known: the weather was read (else the level holds); snap: a zone change or the first step (the weather's at
    /// once); ramp: the weather change's ramp, when it applies and runs toward this weather (else the level's own ease, frame-rate
    /// independent: 1 - exp(-dt / tau)).</summary>
    public void Step(int weather, bool known, float dt, bool snap, IReadOnlyDictionary<string, float>? own, WeatherRamp? r)
    {
        if (snap) started = false;   // (a new zone: its weather's level at once, from the first reading there)
        if (!known) { ramp.Reset(); return; }
        var target = LevelFor(weather, own);
        if (!started || !float.IsFinite(Level)) { Level = target; started = true; ramp.Reset(); return; }
        if (r != null && r.Active && r.Applies && r.To == weather) { Level = ramp.Step(Level, target, r); return; }
        ramp.Reset();
        var k = 1f - MathF.Exp(-Math.Clamp(float.IsFinite(dt) ? dt : 0f, 0f, 1f) / (EaseSeconds / 3f));
        Level += (target - Level) * k;
    }
}
