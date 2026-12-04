// (plugin 1.32) Overcast light from the game's own weather values (step 6's design, section 1): two numbers a frame, cover and fog
// density, read from the game's environment state and not from a table by weather id, and what they do to Lightwarden's settings.
// No game types here: the plugin hands the readings in (Plugin.cs UpdateOvercast), so this file runs on its own
// (Base\analysis\round-1320\tests\overcast132).
//
// Cover (0..1): the sun's dimming under cloud. The game's "sun visibility" only tells a clear sky from any other (1 or 0.7 clear,
// 0.1 or 0 otherwise); what grades the overcast is the sunlight's colour against the clear sky's at the same hour in the same zone
// (Kozama'uka at noon: Fog 1.00, Clouds 0.85, Rain 0.62, Showers 0.54 of Clear's, in luminance). So
//     cover = 1 - sun / sun_clear   where visibility says "not clear", else 0.
// sun_clear isn't in the game's memory while another weather is drawn, so it is learned: the first time a zone is seen under Clear or
// Fair Skies at an hour, that sun's luminance is kept for that quarter-hour of the day (and the zone's clear visibility with it).
// Until a zone has one for the hour, cover can't be told there and stays 0.
// Density (0..1): the fog fields, opacity x thickness / 2.5 (the Azim Steppe: Fog 1, Rain 0.7, the others 0).
// Both are eased over a few seconds, and 0 where the zone or the weather isn't on the list (duties, special weathers).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;

namespace Lightwarden;

internal sealed class Overcast
{
    /// <summary>The game's values this frame (EnvManager's EnvState; the sunlight as the game has it, before Lightwarden's own scaling).</summary>
    public struct Reading
    {
        public Vector3 Sun;                                    // EnvManager + 0x078
        public float Visibility;                               // + 0x13C
        public float FogDistance, FogThickness, FogOpacity;    // + 0x128, + 0x12C, + 0x138
        public float SkyOpacity;                               // + 0x134
        public Vector3 Cloud;                                  // + 0x1A0
        public float ShadowStop;                               // + 0x1B8

        /// <summary>Every number finite and within what the captures show (with room): else the reading isn't used.</summary>
        public readonly bool Sound()
        {
            static bool In(float v, float lo, float hi) => float.IsFinite(v) && v >= lo && v <= hi;
            return In(Sun.X, 0f, 64f) && In(Sun.Y, 0f, 64f) && In(Sun.Z, 0f, 64f) && In(Visibility, 0f, 4f)
                && In(FogDistance, 0f, 1e6f) && In(FogThickness, 0f, 100f) && In(FogOpacity, 0f, 4f) && In(SkyOpacity, 0f, 4f);
        }
    }

    public const float DefaultVisClear = 0.7f;       // the Azim Steppe's, until a zone's own is learned
    public const float EaseSeconds = 3f;
    public const float CloudEaseSeconds = 8f;        // (1.37) "the sky isn't clear" flips at a threshold, so it is eased more slowly: shadows swing gently
    public const float ClearSettleSeconds = 30f;     // a clear sky is learned once the weather has been clear this long (the game eases between weathers)
    public const int Bands = 96;                     // quarter hours of the day
    public const int BandReach = 4;                  // a learned band up to this far (an hour) stands in for a missing one
    public const float FogFullThickness = 2.5f;

    // the learned values, as saved: "zone|v" the zone's clear-sky visibility, "zone|b" the clear sky's sunlight (luminance) in band b
    private readonly Dictionary<string, float> learned;
    private readonly object gate;
    public Overcast(Dictionary<string, float> learned, object gate) { this.learned = learned; this.gate = gate; }

    // ---- the frame's result
    public float Cover { get; private set; }             // eased
    public float Density { get; private set; }           // eased
    /// <summary>(1.37) Eased (more slowly than the cover: CloudEaseSeconds): 1 where the game's own sun visibility says the sky isn't clear (and the zone and weather are on
    /// the list), 0 under a clear sky. Clouds (the weather) dims the sun only a little, Fog not at all: this still says "under cloud".</summary>
    public float Cloud { get; private set; }
    public float CoverNow { get; private set; }          // this frame's, before the ease
    public float DensityNow { get; private set; }
    public float SunLum { get; private set; }            // the sunlight's luminance read
    public float SunClearLum { get; private set; }       // the clear sky's for this zone and hour (NaN: not learned)
    public float VisClear { get; private set; } = DefaultVisClear;
    public bool VisClearLearned { get; private set; }
    public bool NotClear { get; private set; }
    public bool Used { get; private set; }               // the reading was sound and the zone and weather on the list
    public bool LearnedSomething { get; private set; }   // a value was added or changed this step (the plugin saves its settings)
    public string Why { get; private set; } = "No reading yet.";
    private bool haveEase;

    public static float Lum(Vector3 c) => 0.2126f * c.X + 0.7152f * c.Y + 0.0722f * c.Z;
    public static int BandOf(float hours)
    {
        if (!float.IsFinite(hours)) return 0;
        var b = (int)MathF.Floor(hours * (Bands / 24f));
        return ((b % Bands) + Bands) % Bands;
    }
    public static string VisKey(uint zone) => zone.ToString(CultureInfo.InvariantCulture) + "|v";
    public static string BandKey(uint zone, int band) => zone.ToString(CultureInfo.InvariantCulture) + "|" + band.ToString(CultureInfo.InvariantCulture);

    /// <summary>The clear sky's sunlight for a zone and band: its own, or the nearest learned one within an hour (NaN: none).</summary>
    public float SunClearOf(uint zone, int band)
    {
        lock (gate)
        {
            for (var d = 0; d <= BandReach; d++)
            {
                if (learned.TryGetValue(BandKey(zone, (band + d) % Bands), out var a) && a > 0f) return a;
                if (d > 0 && learned.TryGetValue(BandKey(zone, (band - d + Bands) % Bands), out var b) && b > 0f) return b;
            }
        }
        return float.NaN;
    }
    public int LearnedBands(uint zone)
    {
        var prefix = zone.ToString(CultureInfo.InvariantCulture) + "|";
        var n = 0;
        lock (gate) foreach (var k in learned.Keys) if (k.StartsWith(prefix, StringComparison.Ordinal) && !k.EndsWith("|v", StringComparison.Ordinal)) n++;
        return n;
    }
    public void Forget(uint zone)
    {
        var prefix = zone.ToString(CultureInfo.InvariantCulture) + "|";
        lock (gate)
        {
            var gone = new List<string>();
            foreach (var k in learned.Keys) if (k.StartsWith(prefix, StringComparison.Ordinal)) gone.Add(k);
            foreach (var k in gone) learned.Remove(k);
        }
    }

    // ---- the rules, on their own
    public static bool NotClearBy(float visibility, float visClear) => visibility < 0.5f * visClear;
    public static float CoverOf(float sunLum, float sunClearLum) =>
        float.IsFinite(sunLum) && float.IsFinite(sunClearLum) && sunClearLum > 1e-4f ? Math.Clamp(1f - sunLum / sunClearLum, 0f, 1f) : 0f;
    public static float DensityOf(float opacity, float thickness) =>
        float.IsFinite(opacity) && float.IsFinite(thickness) ? Math.Clamp(opacity, 0f, 1f) * Math.Clamp(thickness / FogFullThickness, 0f, 1f) : 0f;
    /// <summary>Morning fog: in Fog the sun isn't dimmed at all, so its cover comes from the sun's height: none at dawn and dusk, most at noon.</summary>
    public static float MorningFogCover(float most, float sunSine) => Math.Clamp(most, 0f, 1f) * Math.Clamp(float.IsFinite(sunSine) ? sunSine : 0f, 0f, 1f);

    // ---- what cover and density do (each a multiplier on a setting; 1 at clear). A number that isn't finite counts as 0
    private static float C(float v) => float.IsFinite(v) ? Math.Clamp(v, 0f, 1f) : 0f;
    private static float K(float k, float most) => float.IsFinite(k) ? Math.Clamp(k, 0f, most) : 0f;
    public static float ShadowSize(float cover, float k) => 1f + K(k, 16f) * C(cover);
    // (1.36) how far the sun's light is raised toward straight overhead (0 none, 1 all the way): cover x the strength.
    // (1.37) Under any cloud at least `least` (x how far the sky is "not clear", 0..1), before the strength: the game's Clouds dims the
    // sun by about 0.15, so by cover alone its light was hardly raised.
    public static float SunLift(float cover, float k, float cloud = 0f, float least = 0f) => Math.Clamp(K(k, 1f) * MathF.Max(C(cover), C(least) * C(cloud)), 0f, 1f);
    /// <summary>(1.36) The direction toward a light, raised by t of the angle between it and straight up (y up); its compass direction kept.
    /// Never nearer to straight up than leastFromUp (radians), unless it already was: a light exactly overhead has no compass direction
    /// left, and the game builds its light's rotation from the direction.</summary>
    public static System.Numerics.Vector3 Lifted(System.Numerics.Vector3 toward, float t, float leastFromUp = 0f)
    {
        if (!(t > 0f) || !float.IsFinite(t)) return toward;
        var c = Math.Clamp(toward.Y, -1f, 1f);
        var flat = new System.Numerics.Vector3(toward.X, 0f, toward.Z);
        var fl = flat.Length();
        if (!(fl > 1e-6f)) return toward;   // already straight up (or down: left alone)
        flat /= fl;
        var was = MathF.Acos(c);
        var fromUp = Math.Max(was * (1f - Math.Min(t, 1f)), Math.Min(float.IsFinite(leastFromUp) ? Math.Max(leastFromUp, 0f) : 0f, was));
        return new System.Numerics.Vector3(flat.X * MathF.Sin(fromUp), MathF.Cos(fromUp), flat.Z * MathF.Sin(fromUp));
    }
    public static float SunLight(float cover, float k) => Math.Clamp(1f - K(k, 1f) * C(cover), 0f, 1f);
    public static float SkyLight(float cover, float k) => 1f + K(k, 4f) * C(cover);
    public static float Bounce(float cover, float k) => 1f + K(k, 4f) * C(cover);
    public static float AoRadius(float cover, float density, float k) => 1f + K(k, 8f) * Math.Max(C(cover), C(density));
    public static float AoAmount(float cover, float density, float k) => 1f + K(k, 4f) * Math.Max(C(cover), C(density));
    public static float Shafts(float cover, float k) => Math.Clamp(1f - K(k, 1f) * C(cover), 0f, 1f);
    // (1.33) the add-on's three: amounts, 0 at clear. How much of the GI's fill goes under a roof; how much of the haze's sky light does
    // (not by cover); the roughness added to the reflections' rays (the add-on takes up to 0.3)
    public static float RoofFill(float cover, float k) => K(k, 1f) * C(cover);
    public static float RoofHaze(float k) => K(k, 1f);
    public static float ReflRough(float cover, float k) => Math.Min(K(k, 0.3f) * C(cover), 0.3f);

    /// <summary>One frame. weather: the weather drawn (the Weather sheet's row). hours: the time of day (0..24). clearSeconds: how long the
    /// drawn weather has been Clear or Fair Skies (0 if it isn't). sunSine: the sine of the visible sun's height (for the morning fog).</summary>
    public void Step(in Reading r, bool readingOk, uint zone, int weather, float hours, bool zoneOn, bool weatherOn, float clearSeconds,
                     bool morningFog, float morningFogMost, float sunSine, float dt)
    {
        LearnedSomething = false;
        var band = BandOf(hours);
        float coverNow = 0f, densityNow = 0f;
        Used = false; NotClear = false; SunLum = float.NaN; SunClearLum = float.NaN;
        lock (gate) { VisClearLearned = learned.TryGetValue(VisKey(zone), out var v) && v > 0f; VisClear = VisClearLearned ? v : DefaultVisClear; }
        if (!readingOk) Why = "The game's weather values can't be read (the game-memory self-test has that part off).";
        else if (!r.Sound()) Why = "The game's weather values read oddly: not used.";
        else
        {
            SunLum = Lum(r.Sun);
            SunClearLum = SunClearOf(zone, band);
            // learning: under Clear or Fair Skies, settled, where the zone is on the list
            if (zoneOn && (weather == 1 || weather == 2) && clearSeconds >= ClearSettleSeconds && SunLum > 0.02f && r.Visibility >= 0.3f)
            {
                lock (gate)
                {
                    var key = BandKey(zone, band);
                    if (!learned.TryGetValue(key, out var old) || MathF.Abs(old - SunLum) > 0.01f * MathF.Max(old, SunLum)) { learned[key] = SunLum; LearnedSomething = true; }
                    if (r.Visibility > 0.2f && (!learned.TryGetValue(VisKey(zone), out var ov) || MathF.Abs(ov - r.Visibility) > 0.01f))
                    { learned[VisKey(zone)] = r.Visibility; LearnedSomething = true; }
                }
                SunClearLum = SunLum;
            }
            if (!zoneOn) Why = "This zone keeps the game's own look (a duty, an instance, or a place without a natural sky).";
            else if (!weatherOn) Why = "This weather keeps the game's own look (a special weather).";
            else
            {
                Used = true;
                NotClear = NotClearBy(r.Visibility, VisClear);
                densityNow = DensityOf(r.FogOpacity, r.FogThickness);
                if (!NotClear) Why = "A clear sky.";
                else if (!float.IsFinite(SunClearLum))
                    Why = "The clear sky's sun at this hour isn't known for this zone yet, so cover can't be told: it's learned the first time the "
                        + "zone has Clear or Fair Skies at this hour (Weatherman's will do, for half a minute).";
                else
                {
                    coverNow = CoverOf(SunLum, SunClearLum);
                    Why = "Under cloud.";
                }
                // morning fog: in Fog (the weather, or fog this dense) the cover from the sun's height, if that's more
                if (morningFog && (weather == 4 || densityNow >= 0.5f) && NotClear)
                {
                    var mf = MorningFogCover(morningFogMost, sunSine);
                    if (mf > coverNow) { coverNow = mf; Why = "Fog: cover by the sun's height."; }
                }
            }
        }
        CoverNow = coverNow; DensityNow = densityNow;
        var cloudNow = Used && NotClear ? 1f : 0f;   // (1.37)
        if (!haveEase || !(dt > 0f) || dt > 5f) { Cover = coverNow; Density = densityNow; Cloud = cloudNow; haveEase = true; }
        else
        {
            var a = 1f - MathF.Exp(-dt / EaseSeconds);
            Cover += (coverNow - Cover) * a;
            Density += (densityNow - Density) * a;
            Cloud += (cloudNow - Cloud) * (1f - MathF.Exp(-dt / CloudEaseSeconds));
        }
        if (!float.IsFinite(Cover)) Cover = 0f;
        if (!float.IsFinite(Density)) Density = 0f;
        if (!float.IsFinite(Cloud)) Cloud = 0f;
    }

    /// <summary>A zone change or a loading screen: the next step starts from its own values.</summary>
    public void Snap() { haveEase = false; haveWeatherEase = false; }

    // ---- (1.77 OV) "How overcast: by weather, not by the game's dimming": the cover from his list per weather (the research chat's
    // starting values, Nov 15), eased over CloudEaseSeconds as the floor is. Stepped every frame beside Step; used only with the option on
    // (Plugin.cs UpdateOvercast), so with it off nothing here reaches the light.
    private static readonly Dictionary<int, float> CoverByWeather = new()
    {
        [1] = 0f, [2] = 0f, [13] = 0f, [14] = 0f,                   // none: Clear Skies, Fair Skies, Hot Spells, Heat Waves
        [5] = 0.2f, [6] = 0.3f,                                     // light: Wind, Gales
        [3] = 0.85f, [4] = 0.9f, [8] = 0.8f, [11] = 0.7f, [12] = 0.7f,   // heavy: Clouds, Fog, Showers, Dust Storms, Sandstorms
        [7] = 1f, [9] = 1f, [10] = 1f, [15] = 1f, [16] = 1f,        // full: Rain, Thunder, Thunderstorms, Snow, Blizzards
    };
    public static float TableWeatherCover(int weather) => CoverByWeather.TryGetValue(weather, out var c) ? c : 0f;
    /// <summary>(1.77 OV) The weather's cover: his own where he set one ("weather id" -> 0..1), else the starting value; 0 off the list.</summary>
    public static float WeatherCoverFor(int weather, IReadOnlyDictionary<string, float>? own)
        => !CoverByWeather.ContainsKey(weather) ? 0f
         : own != null && own.TryGetValue(weather.ToString(CultureInfo.InvariantCulture), out var v) && float.IsFinite(v) ? Math.Clamp(v, 0f, 1f)
         : CoverByWeather[weather];
    /// <summary>(1.81.1) The weathers the game draws no clouds in (Fog: 14 of his Fog captures, round 1.80.1), so ours aren't drawn either:
    /// following the clouds there would read a cover of nothing; the list's value is taken instead ("In Fog, the list's value").</summary>
    public static bool NoCloudsDrawn(int weather) => weather == 4;
    /// <summary>(1.77 OV) "Follow the volumetric clouds' cover instead": their cover 0.6 gives 0, 0.95 gives 1, straight between.</summary>
    public static float FromCloudsCover(float cloudsCover) => float.IsFinite(cloudsCover) ? Math.Clamp((cloudsCover - 0.6f) / (0.95f - 0.6f), 0f, 1f) : 0f;
    /// <summary>(1.77 OV) This frame's target: 0 unless the reading was used (a sound reading, the zone and the weather on the lists); the
    /// list's value (or the clouds' ramp); in Fog with "Morning fog" that times its sun-height shape (none at dawn and dusk, all at noon).</summary>
    public static float WeatherTarget(bool used, int weather, IReadOnlyDictionary<string, float>? own, bool followClouds, float cloudsCover,
                                      bool morningFog, float sunSine, bool fogFromList = false)
    {
        if (!used) return 0f;
        var c = followClouds && !(fogFromList && NoCloudsDrawn(weather)) ? FromCloudsCover(cloudsCover) : WeatherCoverFor(weather, own);
        if (morningFog && weather == 4) c = MorningFogCover(c, sunSine);
        return Math.Clamp(c, 0f, 1f);
    }
    // ---- (1.78 OV) the sky's shade from above (the add-on's pool.hpp): its amount, softness, and its fade by the light's elevation (the
    // add-on's own, on the GPU from the cascades: the plugin's copy is for the status)
    /// <summary>Strength x cover, fainter in fog (x (1 - density / 2)): 0..1.</summary>
    public static float PoolAmount(float cover, float density, float k) => Math.Clamp(K(k, 1f) * C(cover) * (1f - 0.5f * C(density)), 0f, 1f);
    /// <summary>Mip levels added to its steps: up to 3 by the softness (0..1), 1.5 more in thick fog; 0..4.</summary>
    public static float PoolSoftness(float density, float soft) => Math.Clamp(3f * K(soft, 1f) + 1.5f * C(density), 0f, 4f);
    /// <summary>1 with the light 70 degrees up or higher, 0 at 55 or lower, a smoothstep between (pool.hpp's PoolShadeCS, by sin).</summary>
    public static float PoolFade(float elevationDegrees)
    {
        if (!float.IsFinite(elevationDegrees)) return 0f;
        var s = MathF.Sin(Math.Clamp(elevationDegrees, -90f, 90f) * MathF.PI / 180f);
        var t = Math.Clamp((s - 0.81915f) / (0.93969f - 0.81915f), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    public float WeatherCover { get; private set; }      // eased
    public float WeatherCoverNow { get; private set; }   // this frame's target
    private bool haveWeatherEase;
    public void StepWeather(float target, float dt)
    {
        WeatherCoverNow = float.IsFinite(target) ? Math.Clamp(target, 0f, 1f) : 0f;
        if (!haveWeatherEase || !(dt > 0f) || dt > 5f) { WeatherCover = WeatherCoverNow; haveWeatherEase = true; }
        else WeatherCover += (WeatherCoverNow - WeatherCover) * (1f - MathF.Exp(-dt / CloudEaseSeconds));
        if (!float.IsFinite(WeatherCover)) WeatherCover = 0f;
    }

    /// <summary>(1.80.1 WX) During a weather change's ramp (WeatherRamp.cs) the cover by weather is set from the ramp (StepWeather still sets
    /// this frame's target first); after the ramp StepWeather's ease goes on from here.</summary>
    public void SetWeatherCover(float cover)
    {
        if (!float.IsFinite(cover)) return;
        WeatherCover = Math.Clamp(cover, 0f, 1f);
        haveWeatherEase = true;
    }

    // ---- the lists (the game's own data: TerritoryType's intended use, the Weather sheet's rows)
    /// <summary>Towns, the open world and housing wards (TerritoryIntendedUse 0, 1, 13), but for the places without a natural sky.</summary>
    public static bool ZoneOn(uint zone, uint intendedUse) => (intendedUse == 0 || intendedUse == 1 || intendedUse == 13) && !NoSky.Contains(zone);
    /// <summary>The natural weathers: Clear Skies (1) through Blizzards (16).</summary>
    public static bool WeatherOn(int weather) => weather >= 1 && weather <= 16;
    // Mare Lamentorum (the moon), Ultima Thule
    private static readonly HashSet<uint> NoSky = new() { 959, 960 };
}
