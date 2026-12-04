// (plugin 1.48) Volumetric clouds: the cover per weather and its ease, for the add-on's clouds (clouds.hpp, Lightwarden-Clouds.hlsl).
// Pure: no game reads here. Plugin.cs UpdateClouds steps it each frame with the weather the overcast readings already take (the same
// EnvManager weather byte, Weatherman's included) and its allow-list (Overcast.ZoneOn and Overcast.WeatherOn: towns, the open world
// and housing wards; Clear Skies to Blizzards). Step 6 left no table of cloud cover per weather (its cover is the sun's dimming,
// read, not a table), so this one is new: a starting point to tune by eye, not measured from the game.
using System;
using System.Collections.Generic;

namespace Lightwarden;

public sealed class Clouds
{
    // the share of the sky covered, per weather (the game's Weather sheet's ids); anything else: no clouds of ours
    private static readonly Dictionary<int, float> CoverOfWeather = new()
    {
        [1] = 0.00f,   // Clear Skies: none (his value, Nov 13; 0.12 before plugin 1.56)
        [2] = 0.35f,   // Fair Skies
        [3] = 0.70f,   // Clouds
        [4] = 0.55f,   // Fog (the sky above the fog)
        [5] = 0.40f,   // Wind
        [6] = 0.55f,   // Gales
        [7] = 0.90f,   // Rain
        [8] = 0.75f,   // Showers
        [9] = 0.85f,   // Thunder
        [10] = 0.97f,  // Thunderstorms
        [11] = 0.50f,  // Dust Storms
        [12] = 0.50f,  // Sandstorms
        [13] = 0.10f,  // Hot Spells
        [14] = 0.02f,  // Heat Waves (his value, Nov 13; 0.08 before plugin 1.56)
        [15] = 0.90f,  // Snow
        [16] = 0.97f,  // Blizzards
    };
    // ... and how much denser (darker underneath) they are: rain and storm clouds
    private static readonly Dictionary<int, float> DensityOfWeather = new()
    {
        [7] = 1.6f, [8] = 1.3f, [9] = 1.6f, [10] = 2.0f, [15] = 1.4f, [16] = 1.8f,
    };

    // (plugin 1.55) the table's weathers in its order, with the game's names: one slider each (Plugin.cs DrawClouds)
    public static readonly (int Id, string Name)[] Weathers =
    {
        (1, "Clear Skies"), (2, "Fair Skies"), (3, "Clouds"), (4, "Fog"), (5, "Wind"), (6, "Gales"), (7, "Rain"), (8, "Showers"),
        (9, "Thunder"), (10, "Thunderstorms"), (11, "Dust Storms"), (12, "Sandstorms"), (13, "Hot Spells"), (14, "Heat Waves"),
        (15, "Snow"), (16, "Blizzards"),
    };
    public static string Key(int weather) => weather.ToString(System.Globalization.CultureInfo.InvariantCulture);

    public const float EaseSeconds = 20f;   // the game takes about this long to change weather

    /// <summary>(1.103) "Middle clouds": per weather, the cover of altocumulus (rows of small puffs, 2-7 km), altostratus (a grey sheet the
    /// sun shows dimly through); (1.104.2) cirrocumulus taken out (his word, Nov 20 05:39: "wrinkled closeups of fingerprints or corduroy":
    /// their column kept at 0, the add-on ignores it too). Starting values from the cloud chart
    /// he sent (Nov 20 02:17) and the weathers' own look, never tuned in the game; anything else: none.</summary>
    private static readonly Dictionary<int, (float Ac, float As, float Cc)> MidOfWeather = new()
    {
        [1] = (0.00f, 0.00f, 0.00f),   // Clear Skies: none ((1.104.2) the cirrocumulus taken out)
        [2] = (0.35f, 0.00f, 0.00f),   // Fair Skies: patches of altocumulus
        [3] = (0.50f, 0.30f, 0.00f),   // Clouds: altocumulus over a thin sheet
        [5] = (0.30f, 0.00f, 0.00f),   // Wind
        [6] = (0.20f, 0.20f, 0.00f),   // Gales
        [7] = (0.00f, 0.80f, 0.00f),   // Rain: a thick sheet
        [8] = (0.25f, 0.45f, 0.00f),   // Showers
        [9] = (0.30f, 0.50f, 0.00f),   // Thunder
        [10] = (0.00f, 0.70f, 0.00f),  // Thunderstorms
        [11] = (0.00f, 0.40f, 0.00f),  // Dust Storms: a dusty veil
        [12] = (0.00f, 0.40f, 0.00f),  // Sandstorms
        [13] = (0.10f, 0.00f, 0.00f),  // Hot Spells (a few patches)
        [14] = (0.00f, 0.00f, 0.00f),  // Heat Waves: none
        [15] = (0.00f, 0.70f, 0.00f),  // Snow
        [16] = (0.00f, 0.80f, 0.00f),  // Blizzards
    };
    public static (float Ac, float As, float Cc) TableMid(int weather) => MidOfWeather.TryGetValue(weather, out var m) ? m : (0f, 0f, 0f);
    public (float Ac, float As, float Cc) Mid { get; private set; }
    private bool midStarted;
    /// <summary>(1.103) One frame toward this weather's middle clouds, eased as the profile (40 s); snap at a zone change or the first step.</summary>
    public void StepMid(int weather, float dt, bool snap)
    {
        var t = TableMid(weather);
        if (!midStarted || snap) { Mid = t; midStarted = true; return; }
        var k = 1f - MathF.Exp(-Math.Clamp(dt, 0f, 1f) * 3f / ShapeEaseSeconds);
        Mid = (Mid.Ac + (t.Ac - Mid.Ac) * k, Mid.As + (t.As - Mid.As) * k, Mid.Cc + (t.Cc - Mid.Cc) * k);
    }

    /// <summary>(1.102) "Massive clouds in the sky zones": the zones and their towers' base (m, world height: about 1.5 km under the islands his
    /// captures stood on, Nov 20: Sea of Clouds y -227, Churning Mists -27, Elpis -11; the game's cloud sea hides the feet).</summary>
    public static readonly IReadOnlyDictionary<uint, float> SkyZoneBase = new Dictionary<uint, float>
    {
        [401] = -1700f,   // The Sea of Clouds
        [400] = -1500f,   // The Churning Mists
        [961] = -1500f,   // Elpis
    };

    public static bool Known(int weather) => CoverOfWeather.ContainsKey(weather);
    public static float TableCover(int weather) => CoverOfWeather.TryGetValue(weather, out var c) ? c : 0f;
    public static float TableDensity(int weather) => DensityOfWeather.TryGetValue(weather, out var d) ? d : 1f;
    /// <summary>(1.55) The weather's cover: the user's own where he set one (the settings' "weather id" -> 0..1), else the table's.</summary>
    public static float CoverFor(int weather, IReadOnlyDictionary<string, float>? own)
        => Known(weather) && own != null && own.TryGetValue(Key(weather), out var v) && float.IsFinite(v) ? Math.Clamp(v, 0f, 1f) : TableCover(weather);

    // (1.57 K) "Cloud types per weather": the layer's shape per weather (Red Dead Redemption 2's idea: a profile per weather, blended as it
    // changes): its base (m, world height), thickness (m), type (0 flat decks .. 1 towers), how ragged (0 smooth .. 1 torn), the wind (m/s);
    // with "High thin clouds" their cover (0..1), with "Banks and gaps" towers far off (0..1). Starting values from the research chat's list
    // (clouds-second-stage-ideas-2026-11-13.md), never tuned in the game; each his to change. Anything else: Fair Skies'. A flat type uses
    // the lower part of the layer only (about 0.35 + 0.65 x type of it), so the decks are given thick layers: a deck keeps about the
    // depth 1.56's clouds had (seen from below it covers as much of the sky as his cover asks), only flatter and lower.
    public readonly record struct Profile(float BaseM, float ThickM, float Type, float Ragged, float Wind, float Cirrus, float Towers);
    private static readonly Dictionary<int, Profile> ProfileOfWeather = new()
    {
        //                 base   thick  type  ragged wind  cirrus towers
        [1] = new(1800f, 900f, 0.45f, 0.30f, 8f, 0.60f, 0.00f),     // Clear Skies: a few small cumulus, mostly cirrus
        [2] = new(1400f, 2600f, 0.70f, 0.25f, 10f, 0.40f, 0.15f),   // Fair Skies: scattered cumulus heaps, some cirrus
        [3] = new(1200f, 2200f, 0.25f, 0.35f, 12f, 0.15f, 0.00f),   // Clouds: a stratocumulus deck with breaks
        [4] = new(800f, 1200f, 0.05f, 0.20f, 5f, 0.10f, 0.00f),      // Fog: low stratus
        [5] = new(1600f, 1400f, 0.40f, 0.80f, 30f, 0.35f, 0.00f),   // Wind: torn and fast
        [6] = new(1400f, 1500f, 0.40f, 1.00f, 45f, 0.30f, 0.00f),   // Gales: more torn, faster
        [7] = new(900f, 2600f, 0.35f, 0.40f, 14f, 0.00f, 0.00f),    // Rain: a thick low sheet
        [8] = new(1000f, 3000f, 0.55f, 0.50f, 14f, 0.10f, 0.30f),   // Showers: a sheet with heaps in it
        [9] = new(1100f, 5500f, 0.85f, 0.35f, 16f, 0.20f, 0.60f),   // Thunder: towers
        [10] = new(1000f, 7000f, 0.90f, 0.40f, 18f, 0.10f, 0.80f),  // Thunderstorms: tall towers
        [11] = new(3000f, 800f, 0.20f, 0.70f, 25f, 0.20f, 0.00f),   // Dust Storms: little and high
        [12] = new(3000f, 800f, 0.20f, 0.70f, 25f, 0.20f, 0.00f),   // Sandstorms: the same
        [13] = new(3200f, 700f, 0.30f, 0.40f, 6f, 0.30f, 0.00f),    // Hot Spells: little and high
        [14] = new(3500f, 600f, 0.30f, 0.40f, 4f, 0.20f, 0.00f),    // Heat Waves: little and high
        [15] = new(1000f, 2900f, 0.15f, 0.20f, 8f, 0.00f, 0.00f),   // Snow: a flat grey deck
        [16] = new(900f, 2700f, 0.20f, 0.60f, 30f, 0.00f, 0.00f),   // Blizzards: a flat deck, torn and fast
    };
    public static Profile TableProfile(int weather) => ProfileOfWeather.TryGetValue(weather, out var p) ? p : ProfileOfWeather[2];

    /// <summary>(1.57 K) What goes to the add-on from a profile and his trims: the thickness grows with "towers' height" by the type (a deck
    /// stays as it is, a tower grows), the raggedness x his "raggedness", the cirrus x his "amount", the far towers x his "towers far off".</summary>
    public static Profile Trimmed(Profile p, float towersHeight, float ragged, float cirrus, float towersFar)
    {
        static float F(float v, float lo, float hi, float def) => float.IsFinite(v) ? Math.Clamp(v, lo, hi) : def;
        var th = F(towersHeight, 0.5f, 2f, 1f);
        return new Profile(F(p.BaseM, -500f, 10000f, 1500f), F(p.ThickM * (1f + (th - 1f) * Math.Clamp(p.Type, 0f, 1f)), 300f, 8000f, 1500f),
            F(p.Type, 0f, 1f, 0.5f), F(p.Ragged * F(ragged, 0f, 2f, 1f), 0f, 1f, 0.35f), F(p.Wind, 0f, 100f, 12f),
            F(p.Cirrus * F(cirrus, 0f, 2f, 1f), 0f, 1f, 0f), F(p.Towers * F(towersFar, 0f, 2f, 1f), 0f, 1f, 0f));
    }

    /// <summary>(1.57 K) The profile now: this weather's, eased over 40 s (the cover: 20 s) along a smoothstep from where it was (a steady
    /// start and end, at most 1.5 x the mean pace). The cover's exponential ease over 20 s grew a tower layer six times as fast in its first
    /// seconds, faster than the clouds' one-in-four history follows (clouds157 H3: trailing edges). Snap at a zone change or the first step.</summary>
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

    /// <summary>(1.58 S) "Moonlight on the clouds": the night's weight from the sky's sun (EnvState +0x690, toward the sun; its height y):
    /// 0 with the sun 3 degrees up or higher (day: the add-on runs 1.57's shaders), 1 with it 7 degrees down or lower, a smoothstep between
    /// (Lightwarden-Clouds.hlsl MoonNight is the same curve, on the GPU from the same sun). Not a number: 0.</summary>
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
        var target = Math.Clamp(CoverFor(weather, own) + offset, 0f, 1f);   // ((1.55) own: the user's cover per weather, where set)
        var dens = TableDensity(weather);
        if (!started || snap || !float.IsFinite(Cover)) { Cover = target; Density = dens; started = true; return; }
        var k = 1f - MathF.Exp(-Math.Clamp(dt, 0f, 1f) * 3f / EaseSeconds);
        Cover += (target - Cover) * k;
        Density += (dens - Density) * k;
    }

    // ---- (1.80.1 WX) a weather change's ramp (WeatherRamp.cs): the cover, density and profile go from where they were when the change began
    // to this weather's by the ramp's eased progress, in place of Step and StepShape's eases (which carry on from where the ramp leaves them)
    private float rampCover, rampDensity;
    private Profile rampShape;
    private bool rampHave;

    /// <summary>(1.80.1 WX) One frame of a ramp toward this weather. fromNothing: our clouds weren't being drawn as the change began (the game
    /// drew none in that weather, Fog's: ours are drawn at the game's cloud draw), so their cover starts from 0, not from the cover they were
    /// sent: they grow in instead of appearing at once when the game draws clouds again.</summary>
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
        // the profile's own ease left where the ramp is: if it takes over before the ramp's end it goes on from here, never back
        shapeFrom = Shape; shapeTo = shape; shapeProgress = 0f;
    }

    /// <summary>(1.80.1 WX) A ramp's values taken as they are now (a slider moved: its value at once, as before, and the ramp holds it).</summary>
    public void RampRebase() { rampCover = Cover; rampDensity = Density; rampShape = Shape; rampHave = true; }

    /// <summary>(1.80.1 WX) No ramp runs: the next one takes its start afresh.</summary>
    public void RampEnd() => rampHave = false;
}
