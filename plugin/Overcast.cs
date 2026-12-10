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
        public Vector3 Sun;
        public float Visibility;
        public float FogDistance, FogThickness, FogOpacity;
        public float SkyOpacity;
        public Vector3 Cloud;
        public float ShadowStop;

        /// <summary>Every number finite and within what the captures show (with room).</summary>
        public readonly bool Sound()
        {
            static bool In(float v, float lo, float hi) => float.IsFinite(v) && v >= lo && v <= hi;
            return In(Sun.X, 0f, 64f) && In(Sun.Y, 0f, 64f) && In(Sun.Z, 0f, 64f) && In(Visibility, 0f, 4f)
                && In(FogDistance, 0f, 1e6f) && In(FogThickness, 0f, 100f) && In(FogOpacity, 0f, 4f) && In(SkyOpacity, 0f, 4f);
        }
    }

    public const float DefaultVisClear = 0.7f;
    public const float EaseSeconds = 3f;
    public const float CloudEaseSeconds = 8f;
    public const float ClearSettleSeconds = 30f;
    public const int Bands = 96;
    public const int BandReach = 4;
    public const float FogFullThickness = 2.5f;

    private readonly Dictionary<string, float> learned;
    private readonly object gate;
    public Overcast(Dictionary<string, float> learned, object gate) { this.learned = learned; this.gate = gate; }

    public float Cover { get; private set; }
    public float Density { get; private set; }
    /// <summary>Eased (more slowly than the cover: CloudEaseSeconds).</summary>
    public float Cloud { get; private set; }
    public float CoverNow { get; private set; }
    public float DensityNow { get; private set; }
    public float SunLum { get; private set; }
    public float SunClearLum { get; private set; }
    public float VisClear { get; private set; } = DefaultVisClear;
    public bool VisClearLearned { get; private set; }
    public bool NotClear { get; private set; }
    public bool Used { get; private set; }
    public bool LearnedSomething { get; private set; }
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

    /// <summary>The clear sky's sunlight for a zone and band.</summary>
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

    public static bool NotClearBy(float visibility, float visClear) => visibility < 0.5f * visClear;
    public static float CoverOf(float sunLum, float sunClearLum) =>
        float.IsFinite(sunLum) && float.IsFinite(sunClearLum) && sunClearLum > 1e-4f ? Math.Clamp(1f - sunLum / sunClearLum, 0f, 1f) : 0f;
    public static float DensityOf(float opacity, float thickness) =>
        float.IsFinite(opacity) && float.IsFinite(thickness) ? Math.Clamp(opacity, 0f, 1f) * Math.Clamp(thickness / FogFullThickness, 0f, 1f) : 0f;
    /// <summary>Morning fog: in Fog the sun isn't dimmed at all, so its cover comes from the sun's height.</summary>
    public static float MorningFogCover(float most, float sunSine) => Math.Clamp(most, 0f, 1f) * Math.Clamp(float.IsFinite(sunSine) ? sunSine : 0f, 0f, 1f);

    private static float C(float v) => float.IsFinite(v) ? Math.Clamp(v, 0f, 1f) : 0f;
    private static float K(float k, float most) => float.IsFinite(k) ? Math.Clamp(k, 0f, most) : 0f;
    public static float ShadowSize(float cover, float k) => 1f + K(k, 16f) * C(cover);
    public static float SunLift(float cover, float k, float cloud = 0f, float least = 0f) => Math.Clamp(K(k, 1f) * MathF.Max(C(cover), C(least) * C(cloud)), 0f, 1f);
    /// <summary>The direction toward a light, raised by t of the angle between it and straight up (y up); its compass direction kept.</summary>
    public static System.Numerics.Vector3 Lifted(System.Numerics.Vector3 toward, float t, float leastFromUp = 0f)
    {
        if (!(t > 0f) || !float.IsFinite(t)) return toward;
        var c = Math.Clamp(toward.Y, -1f, 1f);
        var flat = new System.Numerics.Vector3(toward.X, 0f, toward.Z);
        var fl = flat.Length();
        if (!(fl > 1e-6f)) return toward;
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
    public static float RoofFill(float cover, float k) => K(k, 1f) * C(cover);
    public static float RoofHaze(float k) => K(k, 1f);
    public static float ReflRough(float cover, float k) => Math.Min(K(k, 0.3f) * C(cover), 0.3f);

    /// <summary>One frame. weather.</summary>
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
                if (morningFog && (weather == 4 || densityNow >= 0.5f) && NotClear)
                {
                    var mf = MorningFogCover(morningFogMost, sunSine);
                    if (mf > coverNow) { coverNow = mf; Why = "Fog: cover by the sun's height."; }
                }
            }
        }
        CoverNow = coverNow; DensityNow = densityNow;
        var cloudNow = Used && NotClear ? 1f : 0f;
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

    /// <summary>A zone change or a loading screen.</summary>
    public void Snap() { haveEase = false; haveWeatherEase = false; }

    private static readonly Dictionary<int, float> CoverByWeather = new()
    {
        [1] = 0f, [2] = 0f, [13] = 0f, [14] = 0f,
        [5] = 0.2f, [6] = 0.3f,
        [3] = 0.85f, [4] = 0.9f, [8] = 0.8f, [11] = 0.7f, [12] = 0.7f,
        [7] = 1f, [9] = 1f, [10] = 1f, [15] = 1f, [16] = 1f,
    };
    public static float TableWeatherCover(int weather) => CoverByWeather.TryGetValue(weather, out var c) ? c : 0f;
    /// <summary>The weather's cover.</summary>
    public static float WeatherCoverFor(int weather, IReadOnlyDictionary<string, float>? own)
        => !CoverByWeather.ContainsKey(weather) ? 0f
         : own != null && own.TryGetValue(weather.ToString(CultureInfo.InvariantCulture), out var v) && float.IsFinite(v) ? Math.Clamp(v, 0f, 1f)
         : CoverByWeather[weather];
    /// <summary>The weathers the game draws no clouds in (Fog: 14 of his Fog captures, round 1.80.1), so ours aren't drawn either.</summary>
    public static bool NoCloudsDrawn(int weather) => weather == 4;
    /// <summary>"Follow the volumetric clouds' cover instead".</summary>
    public static float FromCloudsCover(float cloudsCover) => float.IsFinite(cloudsCover) ? Math.Clamp((cloudsCover - 0.6f) / (0.95f - 0.6f), 0f, 1f) : 0f;
    /// <summary>This frame's target.</summary>
    public static float WeatherTarget(bool used, int weather, IReadOnlyDictionary<string, float>? own, bool followClouds, float cloudsCover,
                                      bool morningFog, float sunSine, bool fogFromList = false)
    {
        if (!used) return 0f;
        var c = followClouds && !(fogFromList && NoCloudsDrawn(weather)) ? FromCloudsCover(cloudsCover) : WeatherCoverFor(weather, own);
        if (morningFog && weather == 4) c = MorningFogCover(c, sunSine);
        return Math.Clamp(c, 0f, 1f);
    }
    /// <summary>Strength x cover, fainter in fog (x (1 - density / 2)).</summary>
    public static float PoolAmount(float cover, float density, float k) => Math.Clamp(K(k, 1f) * C(cover) * (1f - 0.5f * C(density)), 0f, 1f);
    /// <summary>Mip levels added to its steps.</summary>
    public static float PoolSoftness(float density, float soft) => Math.Clamp(3f * K(soft, 1f) + 1.5f * C(density), 0f, 4f);
    /// <summary>1 with the light 70 degrees up or higher, 0 at 55 or lower, a smoothstep between (pool.hpp's PoolShadeCS, by sin).</summary>
    public static float PoolFade(float elevationDegrees)
    {
        if (!float.IsFinite(elevationDegrees)) return 0f;
        var s = MathF.Sin(Math.Clamp(elevationDegrees, -90f, 90f) * MathF.PI / 180f);
        var t = Math.Clamp((s - 0.81915f) / (0.93969f - 0.81915f), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    public float WeatherCover { get; private set; }
    public float WeatherCoverNow { get; private set; }
    private bool haveWeatherEase;
    public void StepWeather(float target, float dt)
    {
        WeatherCoverNow = float.IsFinite(target) ? Math.Clamp(target, 0f, 1f) : 0f;
        if (!haveWeatherEase || !(dt > 0f) || dt > 5f) { WeatherCover = WeatherCoverNow; haveWeatherEase = true; }
        else WeatherCover += (WeatherCoverNow - WeatherCover) * (1f - MathF.Exp(-dt / CloudEaseSeconds));
        if (!float.IsFinite(WeatherCover)) WeatherCover = 0f;
    }

    /// <summary>During a weather change's ramp (WeatherRamp.cs) the cover by weather is set from the ramp (StepWeather still sets this frame's target first); after the ramp StepWeather's ease goes on from here.</summary>
    public void SetWeatherCover(float cover)
    {
        if (!float.IsFinite(cover)) return;
        WeatherCover = Math.Clamp(cover, 0f, 1f);
        haveWeatherEase = true;
    }

    /// <summary>Towns, the open world and housing wards (TerritoryIntendedUse 0, 1, 13), but for the places without a natural sky.</summary>
    public static bool ZoneOn(uint zone, uint intendedUse) => (intendedUse == 0 || intendedUse == 1 || intendedUse == 13) && !NoSky.Contains(zone);
    /// <summary>The natural weathers.</summary>
    public static bool WeatherOn(int weather) => weather >= 1 && weather <= 16;
    private static readonly HashSet<uint> NoSky = new() { 959, 960 };
}
