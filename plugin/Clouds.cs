using System;
using System.Collections.Generic;

namespace Lightwarden;

public sealed class Clouds
{
    private static readonly Dictionary<int, float> CoverOfWeather = new()
    {
        [1] = 0.00f,
        [2] = 0.35f,
        [3] = 0.70f,
        [4] = 0.55f,
        [5] = 0.40f,
        [6] = 0.55f,
        [7] = 0.90f,
        [8] = 0.75f,
        [9] = 0.85f,
        [10] = 0.97f,
        [11] = 0.50f,
        [12] = 0.50f,
        [13] = 0.10f,
        [14] = 0.02f,
        [15] = 0.90f,
        [16] = 0.97f,
        [49] = 0.48f,
    };
    private static readonly Dictionary<int, float> DensityOfWeather = new()
    {
        [7] = 1.6f, [8] = 1.3f, [9] = 1.6f, [10] = 2.0f, [15] = 1.4f, [16] = 1.8f,
        [49] = 1.25f,
    };

    public static readonly (int Id, string Name)[] Weathers =
    {
        (1, "Clear Skies"), (2, "Fair Skies"), (3, "Clouds"), (4, "Fog"), (5, "Wind"), (6, "Gales"), (7, "Rain"), (8, "Showers"),
        (9, "Thunder"), (10, "Thunderstorms"), (11, "Dust Storms"), (12, "Sandstorms"), (13, "Hot Spells"), (14, "Heat Waves"),
        (15, "Snow"), (16, "Blizzards"),
    };
    public static string Key(int weather) => weather.ToString(System.Globalization.CultureInfo.InvariantCulture);

    public const float EaseSeconds = 20f;

    /// <summary>"Middle clouds".</summary>
    private static readonly Dictionary<int, (float Ac, float As, float Cc)> MidOfWeather = new()
    {
        [1] = (0.00f, 0.00f, 0.00f),
        [2] = (0.35f, 0.00f, 0.00f),
        [3] = (0.50f, 0.30f, 0.00f),
        [5] = (0.30f, 0.00f, 0.00f),
        [6] = (0.20f, 0.20f, 0.00f),
        [7] = (0.00f, 0.80f, 0.00f),
        [8] = (0.25f, 0.45f, 0.00f),
        [9] = (0.30f, 0.50f, 0.00f),
        [10] = (0.00f, 0.70f, 0.00f),
        [11] = (0.00f, 0.40f, 0.00f),
        [12] = (0.00f, 0.40f, 0.00f),
        [13] = (0.10f, 0.00f, 0.00f),
        [14] = (0.00f, 0.00f, 0.00f),
        [15] = (0.00f, 0.70f, 0.00f),
        [16] = (0.00f, 0.80f, 0.00f),
    };
    public static (float Ac, float As, float Cc) TableMid(int weather) => MidOfWeather.TryGetValue(weather, out var m) ? m : (0f, 0f, 0f);
    public (float Ac, float As, float Cc) Mid { get; private set; }
    private bool midStarted;
    /// <summary>One frame toward this weather's middle clouds, eased as the profile (40 s); snap at a zone change or the first step.</summary>
    public void StepMid(int weather, float dt, bool snap)
    {
        var t = TableMid(weather);
        if (!midStarted || snap) { Mid = t; midStarted = true; return; }
        var k = 1f - MathF.Exp(-Math.Clamp(dt, 0f, 1f) * 3f / ShapeEaseSeconds);
        Mid = (Mid.Ac + (t.Ac - Mid.Ac) * k, Mid.As + (t.As - Mid.As) * k, Mid.Cc + (t.Cc - Mid.Cc) * k);
    }

    /// <summary>"Massive clouds in the sky zones".</summary>
    public static readonly IReadOnlyDictionary<uint, float> SkyZoneBase = new Dictionary<uint, float>
    {
        [401] = -1700f,
        [400] = -1500f,
        [961] = -1500f,
    };

    public static bool Known(int weather) => CoverOfWeather.ContainsKey(weather);
    public static float TableCover(int weather) => CoverOfWeather.TryGetValue(weather, out var c) ? c : 0f;
    public static float TableDensity(int weather) => DensityOfWeather.TryGetValue(weather, out var d) ? d : 1f;
    /// <summary>The weather's cover.</summary>
    public static float CoverFor(int weather, IReadOnlyDictionary<string, float>? own)
        => Known(weather) && own != null && own.TryGetValue(Key(weather), out var v) && float.IsFinite(v) ? Math.Clamp(v, 0f, 1f) : TableCover(weather);

    public readonly record struct Profile(float BaseM, float ThickM, float Type, float Ragged, float Wind, float Cirrus, float Towers);
    private static readonly Dictionary<int, Profile> ProfileOfWeather = new()
    {
        [1] = new(1800f, 900f, 0.45f, 0.30f, 8f, 0.60f, 0.00f),
        [2] = new(1400f, 2600f, 0.70f, 0.25f, 10f, 0.40f, 0.15f),
        [3] = new(1200f, 2200f, 0.25f, 0.35f, 12f, 0.15f, 0.00f),
        [4] = new(800f, 1200f, 0.05f, 0.20f, 5f, 0.10f, 0.00f),
        [5] = new(1600f, 1400f, 0.40f, 0.80f, 30f, 0.35f, 0.00f),
        [6] = new(1400f, 1500f, 0.40f, 1.00f, 45f, 0.30f, 0.00f),
        [7] = new(900f, 2600f, 0.35f, 0.40f, 14f, 0.00f, 0.00f),
        [8] = new(1000f, 3000f, 0.55f, 0.50f, 14f, 0.10f, 0.30f),
        [9] = new(1100f, 5500f, 0.85f, 0.35f, 16f, 0.20f, 0.60f),
        [10] = new(1000f, 7000f, 0.90f, 0.40f, 18f, 0.10f, 0.80f),
        [11] = new(3000f, 800f, 0.20f, 0.70f, 25f, 0.20f, 0.00f),
        [12] = new(3000f, 800f, 0.20f, 0.70f, 25f, 0.20f, 0.00f),
        [13] = new(3200f, 700f, 0.30f, 0.40f, 6f, 0.30f, 0.00f),
        [14] = new(3500f, 600f, 0.30f, 0.40f, 4f, 0.20f, 0.00f),
        [15] = new(1000f, 2900f, 0.15f, 0.20f, 8f, 0.00f, 0.00f),
        [16] = new(900f, 2700f, 0.20f, 0.60f, 30f, 0.00f, 0.00f),
        [49] = new(1300f, 3400f, 0.75f, 0.55f, 14f, 0.45f, 0.20f),
    };
    public static Profile TableProfile(int weather) => ProfileOfWeather.TryGetValue(weather, out var p) ? p : ProfileOfWeather[2];

    /// <summary>What goes to the add-on from a profile and his trims.</summary>
    public static Profile Trimmed(Profile p, float towersHeight, float ragged, float cirrus, float towersFar)
    {
        static float F(float v, float lo, float hi, float def) => float.IsFinite(v) ? Math.Clamp(v, lo, hi) : def;
        var th = F(towersHeight, 0.5f, 2f, 1f);
        return new Profile(F(p.BaseM, -500f, 10000f, 1500f), F(p.ThickM * (1f + (th - 1f) * Math.Clamp(p.Type, 0f, 1f)), 300f, 8000f, 1500f),
            F(p.Type, 0f, 1f, 0.5f), F(p.Ragged * F(ragged, 0f, 2f, 1f), 0f, 1f, 0.35f), F(p.Wind, 0f, 100f, 12f),
            F(p.Cirrus * F(cirrus, 0f, 2f, 1f), 0f, 1f, 0f), F(p.Towers * F(towersFar, 0f, 2f, 1f), 0f, 1f, 0f));
    }

    /// <summary>The profile now.</summary>
    public const float ShapeEaseSeconds = 40f;
    public Profile Shape { get; private set; } = ProfileOfWeather[2];
    private Profile shapeFrom, shapeTo;
    private float shapeProgress = 1f;
    private bool shapeStarted;
    public void StepShape(int weather, float dt, bool snap)
    {
        var t = TableProfile(weather);
        if (!shapeStarted || snap || !float.IsFinite(Shape.BaseM)) { Shape = shapeFrom = shapeTo = t; shapeProgress = 1f; shapeStarted = true; return; }
        if (t != shapeTo) { shapeFrom = Shape; shapeTo = t; shapeProgress = 0f; }
        shapeProgress = Math.Min(1f, shapeProgress + Math.Clamp(dt, 0f, 1f) / ShapeEaseSeconds);
        var k = shapeProgress * shapeProgress * (3f - 2f * shapeProgress);
        var a = shapeFrom; var b = shapeTo;
        Shape = new Profile(a.BaseM + (b.BaseM - a.BaseM) * k, a.ThickM + (b.ThickM - a.ThickM) * k, a.Type + (b.Type - a.Type) * k,
            a.Ragged + (b.Ragged - a.Ragged) * k, a.Wind + (b.Wind - a.Wind) * k, a.Cirrus + (b.Cirrus - a.Cirrus) * k, a.Towers + (b.Towers - a.Towers) * k);
    }

    /// <summary>"Moonlight on the clouds".</summary>
    public static float NightWeight(float skySunY)
    {
        if (!float.IsFinite(skySunY)) return 0f;
        var t = Math.Clamp((0.05f - skySunY) / 0.17f, 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    public float Cover { get; private set; }
    public float Density { get; private set; } = 1f;
    private bool started;

    /// <summary>One frame: toward this weather's cover and density (with the offset), eased; snap at a zone change or the first step.</summary>
    public void Step(int weather, float offset, float dt, bool snap, IReadOnlyDictionary<string, float>? own = null)
    {
        var target = Math.Clamp(CoverFor(weather, own) + offset, 0f, 1f);
        var dens = TableDensity(weather);
        if (!started || snap || !float.IsFinite(Cover)) { Cover = target; Density = dens; started = true; return; }
        var k = 1f - MathF.Exp(-Math.Clamp(dt, 0f, 1f) * 3f / EaseSeconds);
        Cover += (target - Cover) * k;
        Density += (dens - Density) * k;
    }

    private float rampCover, rampDensity;
    private Profile rampShape;
    private bool rampHave;

    /// <summary>One frame of a ramp toward this weather.</summary>
    public void Ramp(int weather, float offset, IReadOnlyDictionary<string, float>? own, WeatherRamp r, bool fromNothing)
    {
        var target = Math.Clamp(CoverFor(weather, own) + offset, 0f, 1f);
        var dens = TableDensity(weather);
        var shape = TableProfile(weather);
        if (!started || !float.IsFinite(Cover)) { Cover = target; Density = dens; started = true; }
        if (!shapeStarted || !float.IsFinite(Shape.BaseM)) { Shape = shapeFrom = shapeTo = shape; shapeProgress = 1f; shapeStarted = true; }
        if (r.Started || !rampHave)
        {
            rampCover = fromNothing ? 0f : Cover; rampDensity = Density; rampShape = Shape; rampHave = true;
        }
        var e = r.Eased;
        Cover = rampCover + (target - rampCover) * e;
        Density = rampDensity + (dens - rampDensity) * e;
        var a = rampShape; var b = shape;
        Shape = new Profile(a.BaseM + (b.BaseM - a.BaseM) * e, a.ThickM + (b.ThickM - a.ThickM) * e, a.Type + (b.Type - a.Type) * e,
            a.Ragged + (b.Ragged - a.Ragged) * e, a.Wind + (b.Wind - a.Wind) * e, a.Cirrus + (b.Cirrus - a.Cirrus) * e, a.Towers + (b.Towers - a.Towers) * e);
        shapeFrom = Shape; shapeTo = shape; shapeProgress = 0f;
    }

    /// <summary>A ramp's values taken as they are now (a slider moved: its value at once, as before, and the ramp holds it).</summary>
    public void RampRebase() { rampCover = Cover; rampDensity = Density; rampShape = Shape; rampHave = true; }

    /// <summary>No ramp runs: the next one takes its start afresh.</summary>
    public void RampEnd() => rampHave = false;
}
