using System;
using System.IO.MemoryMappedFiles;
using System.Numerics;
using System.Threading;
using Dalamud.Bindings.ImGui;

namespace Lightwarden;

internal sealed unsafe class WeatherFx : IDisposable
{
    public const string MappingName = "Local\\Lightwarden.WeatherFx.v1";
    private const int Size = 4096, OutAt = 2048;
    private const uint Magic = 0x5857574Cu;
    public uint Version = 1u;
    public static readonly int[] Weathers = { 9, 10, 11, 49, 17, 50, 149, 148, 16 };

    public readonly record struct Frame(int Weather, bool Here, uint Zone, uint Cuts, float Dt, Vector3 Camera, Vector3 Look, Vector2 Downwind, float Reach,
        bool Calm, float Sky, float Air, float Parts, bool Scene = false, bool Held = false, float Fov = 0f, float Aspect = 0f, float Race = 1f);

    internal Vector4 Mix, Time, Front, Origin, Flash, Aux;
    internal float Snow;
    private float snowing;
    internal float Moon;
    internal Vector4 Air, Skies, Comet;
    internal Vector4 Veil;
    private bool started, bank;
    private int last;
    private uint zone, cuts, seed = 20261225u;
    private double time, clock, due, struck = -100.0;
    private Vector3 was;
    private bool held;
    private float age, lead, speed, pulse, quick, yaw, step;
    private Vector3 strokes;
    private bool flags;
    private Vector3 look; private float tanY, aspect;
    public float Lapse { get; private set; } = 1f;

    private float Rnd() { unchecked { seed = seed * 1664525u + 1013904223u; } return (seed >> 8) * (1f / 16777216f); }
    private static float Unit(float x) => float.IsFinite(x) ? Math.Clamp(x, 0f, 1f) : 0f;
    private static float Ease(float x) { x = Unit(x); return x * x * (3f - 2f * x); }
    private static Vector4 Of(int w) => w switch { 11 or 16 => Vector4.UnitX, 49 => Vector4.UnitY, 17 => Vector4.UnitZ, 50 => Vector4.UnitW, _ => default };

    /// <summary>The kinds of place with a sky of their own.</summary>
    public static bool OpenPlace(uint use) => use is 0 or 1 or 13 or 26 or 41 or 47 or 48 or 49 or 60 or 61;

    /// <summary>Anything in the air now (the fog's own rooms are asked for then: Plugin.cs).</summary>
    public bool InAir => Mix.X + Mix.Y > 0f || Mix != default && Aux.Y > 0f;
    public bool Any => Mix != default || Time.X > 0f || Time.Z > 0f || Time.W > 0f || Moon > 0f;
    /// <summary>(package 202) How long ago a dust storm's front set out (s; it is here after 7.5, all past after 21); -1.</summary>
    public float FrontAge => bank ? age : -1f;

    /// <summary>Once a frame. Pure but for the chances.</summary>
    public void Step(in Frame f)
    {
        step = float.IsFinite(f.Dt) ? Math.Clamp(f.Dt, 0f, 0.25f) : 0f;
        held = f.Held;
        var airs = held ? 0f : step;
        if (!f.Here || !float.IsFinite(f.Camera.LengthSquared()))
        {
            started = bank = false; last = 0; pulse = quick = 0f; struck = -100.0;
            Mix = Time = Front = Origin = Flash = Aux = default; Lapse = 1f; tanY = 0f; Moon = 0f; Snow = snowing = 0f;
            return;
        }
        var asIs = f.Weather == 196 ? 149 : f.Weather;
        var id = Array.IndexOf(Weathers, asIs) >= 0 ? asIs : 0;
        var first = !started || zone != f.Zone;
        var cut = !first && (cuts != f.Cuts && f.Scene || Vector3.DistanceSquared(f.Camera, was) > 20f * 20f);
        was = f.Camera;
        var changed = first || id != last;
        if (first) { started = true; time = clock = 0.0; Mix = Of(id); Time.X = id == 149 ? 1f : 0f; Moon = id == 148 ? 1f : 0f; Snow = snowing = id == 16 ? 1f : 0f; bank = false; pulse = quick = 0f; struck = -100.0; }
        zone = f.Zone; cuts = f.Cuts;
        time += airs; clock += step;
        var way = f.Look - f.Camera;
        if (float.IsFinite(way.LengthSquared()) && way.X * way.X + way.Z * way.Z > 1e-6f) yaw = MathF.Atan2(way.X, way.Z);
        look = float.IsFinite(way.LengthSquared()) && way.LengthSquared() > 1e-8f ? Vector3.Normalize(way) : default;
        tanY = f.Fov is > 0.05f and < 2.9f ? MathF.Tan(0.5f * f.Fov) : 0f;
        aspect = f.Aspect is > 0.2f and < 8f ? f.Aspect : 0f;
        if (!bank && (Mix.X < 0.001f && Mix.Y < 0.001f || time < 5.0) || first || changed && (id == 11 || id == 16 && Mix.X < 0.001f))
            Front = float.IsFinite(f.Downwind.LengthSquared()) && f.Downwind.LengthSquared() > 1e-4f
                ? new Vector4(Vector2.Normalize(f.Downwind), 0f, 1f) : new Vector4(0f, -1f, 0f, 1f);
        if (changed)
        {
            bank = id == 11 && !first && !cut && f.Reach >= 80f && !(Snow > 0.5f && Mix.X >= 0.01f);
            if (id == 11 || first || id == 16 && Mix.X < 0.01f) Begins(f);
            due = clock + 2.5 + 3.5 * Rnd();
        }
        if (cut) { bank = false; struck = -100.0; due = Math.Max(due, clock + 2.0); }
        if (bank) { age += airs; if (age > 21f) bank = false; }
        else Origin.Y = MathF.Abs(f.Camera.Y - Origin.Y) > 60f ? f.Camera.Y : Origin.Y + (f.Camera.Y - Origin.Y) * (1f - MathF.Exp(-step * 1.5f));
        Front.Z = bank ? -lead + speed * age : 0f;
        Front.W = bank ? Ease((age - 14f) / 7f) : 1f;
        var other = id is 11 or 16 && (id == 16) != Snow > 0.5f;
        if (other && Mix.X < 0.01f)
        {
            Snow = id == 16 ? 1f : 0f; snowing = 0f; other = false;
            if (id == 11 && !bank && !changed && !cut && f.Reach >= 80f) { bank = true; Begins(f); Front.Z = -lead; Front.W = 0f; }
        }
        if (Snow > 0.5f)
        {
            snowing = Math.Clamp(snowing + (id == 16 ? step / 30f : -step / (other ? 4f : 18f)), 0f, 1f);
            Mix.X = Ease(snowing);
        }
        else if (other) Mix.X *= MathF.Exp(-step * 1.5f);
        for (var i = Snow > 0.5f || other ? 1 : 0; i < 4; i++)
        {
            var want = Of(id)[i];
            var v = Mix[i] + (want - Mix[i]) * (1f - MathF.Exp(-step * (i == 0 && want > 0f ? 3.2f : want > 0f ? 0.35f : 0.45f)));
            Mix[i] = want == 0f && v < 0.0015f ? 0f : v;
        }
        var neb = Time.X + ((id == 149 ? 1f : 0f) - Time.X) * (1f - MathF.Exp(-step * (id == 149 ? 0.35f : 0.45f)));
        Moon += ((id == 148 ? 1f : 0f) - Moon) * (1f - MathF.Exp(-step * (id == 148 ? 0.35f : 0.45f)));
        if (id != 148 && Moon < 0.0015f) Moon = 0f;
        var before = pulse;
        if (id is 9 or 10 && clock >= due)
        {
            var az = Rnd() < 0.65f ? yaw + (Rnd() * 2f - 1f) * 1.2f : Rnd() * MathF.Tau;
            var far = 1900f + 2200f * Rnd();
            Flash = new Vector4(f.Camera.X + MathF.Sin(az) * far, f.Camera.Z + MathF.Cos(az) * far, 900f + 700f * Rnd(), 0.16f + 0.14f * Rnd());
            struck = clock;
            var second = Rnd() < 0.6f ? 0.36f + 0.16f * Rnd() : 0f;
            strokes = new Vector3(second, second > 0f && Rnd() < 0.4f ? second + 0.36f + 0.2f * Rnd() : 0f, 0.5f + 0.5f * Rnd());
            due = clock + (id == 9 ? 12.0 + 11.0 * Rnd() : 6.5 + 6.5 * Rnd());
        }
        pulse = (id is 9 or 10 || pulse > 0f ? Stroke((float)(clock - struck), f.Calm, strokes) : 0f) * (id == 9 ? 0.7f : 1f);
        quick = Math.Max(quick * MathF.Exp(-step * 6f), Math.Min(1f, 4f * MathF.Abs(pulse - before)));
        if (quick < 0.01f && pulse == 0f) quick = 0f;
        Lapse = 1f + (Math.Clamp(float.IsFinite(f.Race) ? f.Race : 1f, 1f, 60f) - 1f) * Ease(Mix.Y);
        var sum = Mix.X + Mix.Y + Mix.Z + Mix.W;
        Time = new Vector4(id != 149 && neb < 0.0015f ? 0f : neb, (float)time, pulse, quick);
        Origin.W = float.IsFinite(f.Air) ? Math.Clamp(f.Air, 0f, 2f) : 0f;
        Aux = new Vector4(float.IsFinite(f.Sky) ? Math.Clamp(f.Sky, 0f, 2f) : 0f, float.IsFinite(f.Parts) ? Math.Clamp(f.Parts, 0f, 2f) : 0f, f.Calm ? 1f : 0f,
            sum > 0f ? ((Snow > 0.5f ? 12.5f : 10f) * Mix.X + 6f * Mix.Y + 2f * (Mix.Z + Mix.W)) / sum : 0f);
        last = id;
    }

    private void Begins(in Frame f)
    {
        Origin = new Vector4(f.Camera, 0f); age = 0f;
        lead = Math.Min(135f, 0.68f * (float.IsFinite(f.Reach) ? Math.Max(0f, f.Reach) : 0f)); speed = lead / 7.5f;
    }

    /// <summary>How bright a flash is t seconds after it began (0..1).</summary>
    internal static float Stroke(float t, bool calm, Vector3 s)
    {
        if (!(t >= 0f) || t > 4f) return 0f;
        if (calm) return 0.38f * Ease(t / 0.55f) * (1f - Ease((t - 0.7f) / 1.5f));
        static float One(float t) => t <= 0f ? 0f : Math.Min(1f, t / 0.05f) * MathF.Exp(-Math.Max(0f, t - 0.05f) / 0.17f);
        var v = One(t);
        if (s.X > 0f) v = Math.Max(v, s.Z * One(t - s.X));
        if (s.Y > 0f) v = Math.Max(v, 0.75f * s.Z * One(t - s.Y));
        return v < 0.004f ? 0f : v;
    }

    private MemoryMappedFile? file;
    private MemoryMappedViewAccessor? view;
    private byte* ptr;
    private bool failed;
    public string Error { get; private set; } = "";

    /// <summary>Once a frame while any switch is on, and once after the last went off (the add-on turns it all off by itself three seconds after the last word).</summary>
    public void Publish(bool on)
    {
        if (!on && !flags || failed) return;
        if (ptr == null)
        {
            try
            {
                file = MemoryMappedFile.CreateOrOpen(MappingName, Size, MemoryMappedFileAccess.ReadWrite);
                view = file.CreateViewAccessor(0, Size, MemoryMappedFileAccess.ReadWrite);
                byte* p = null;
                view.SafeMemoryMappedViewHandle.AcquirePointer(ref p);
                ptr = p;
            }
            catch (Exception ex) { failed = true; Error = ex.Message; Close(); return; }
        }
        flags = on;
        var seqPtr = (uint*)(ptr + 8);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)ptr = Magic; *(uint*)(ptr + 4) = Version;
        *(uint*)(ptr + 12) = (on ? 1u : 0u) | (held ? 2u : 0u);
        *(ulong*)(ptr + 16) = (ulong)Environment.TickCount64;
        *(uint*)(ptr + 24) = zone; *(uint*)(ptr + 28) = (uint)Math.Max(last, 0);
        var r = (Vector4*)(ptr + 32);
        r[0] = Mix; r[1] = Time; r[2] = Front; r[3] = Origin; r[4] = Flash; r[5] = Aux; r[6] = default;
        *(Vector3*)(ptr + 144) = CameraAt; *(float*)(ptr + 156) = yaw;
        *(float*)(ptr + 160) = step; *(float*)(ptr + 164) = 1f;
        *(Vector3*)(ptr + 168) = look; *(float*)(ptr + 180) = aspect > 0f && look != default ? tanY : 0f;
        *(float*)(ptr + 184) = aspect; *(float*)(ptr + 188) = Lapse;
        var m = (Vector4*)(ptr + 192);
        m[0] = Air; m[1] = new Vector4(Moon, Skies.Y, Skies.Z, Skies.W); m[2] = new Vector4(Comet.X, Comet.Y, Snow, 0f); m[3] = Veil;
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }
    internal Vector3 CameraAt;

    /// <summary>What the add-on says.</summary>
    public uint Status(out uint frames)
    {
        frames = ptr == null ? 0u : Volatile.Read(ref *(uint*)(ptr + OutAt));
        return ptr == null ? 0u : *(uint*)(ptr + OutAt + 4);
    }

    /// <summary>(package 219) What the add-on says of the sky's colours.</summary>
    public uint AirSaid() => ptr == null ? 0u : *(uint*)(ptr + OutAt + 32);

    /// <summary>(package 201) The game's wind as the add-on read it (world x and z, m/s), and how often it did (0: never).</summary>
    public Vector2 GameWind(out uint times)
    {
        times = ptr == null ? 0u : Volatile.Read(ref *(uint*)(ptr + OutAt + 28));
        var w = ptr == null ? default : *(Vector2*)(ptr + OutAt + 20);
        if (!(float.IsFinite(w.X) && float.IsFinite(w.Y))) times = 0u;
        return times == 0u ? default : w;
    }

    private void Close()
    {
        if (ptr != null) { try { view?.SafeMemoryMappedViewHandle.ReleasePointer(); } catch { } }
        ptr = null;
        try { view?.Dispose(); } catch { }
        try { file?.Dispose(); } catch { }
        view = null; file = null;
    }
    public void Dispose()
    {
        if (ptr != null) { Step(default); Publish(false); }
        Close();
    }
}

public sealed partial class Plugin
{
    internal const uint WeatherFxAddon = 30917;
    internal readonly WeatherFx weatherFx = new();
    internal int weatherFxTry;
    internal const uint WeatherSkiesAddon = 30921;
    internal const uint BlizzardAddon = 40002;
    internal const uint StaticVeilAddon = 30942;
    /// <summary>(package 223) How much of the sun, or the moon, umbral static hides now (0..1).</summary>
    internal float StaticVeil => (config.WxStatic || weatherFxTry == 50) && !weatherFxBroken && LwOn && config.Fog && weatherFx.Mix.W > 0f
        && (weatherFx.Status(out _) & 4u) != 0u
        ? weatherFx.Mix.W * Share(config.WxStaticSun) * Share(config.WxSky) : 0f;
    private static float Share(float v) => float.IsFinite(v) ? Math.Clamp(v, 0f, 1f) : 1f;
    private uint wxWindZone, wxWindFrom;
    private long weatherFxTs;
    private bool weatherFxBroken;

    internal static bool WeatherFxOf(Configuration c, int weather) => weather switch
    {
        9 or 10 => c.WxThunder, 11 => c.WxDust, 16 => c.WxBlizzard, 49 => c.WxWind, 17 => c.WxGloom, 50 => c.WxStatic, 149 or 196 => c.WxNebula, 148 => c.WxComet,
        _ => false,
    };

    /// <summary>After the weather and the clouds.</summary>
    private void StepWeatherFx(bool inWorld)
    {
        var now = System.Diagnostics.Stopwatch.GetTimestamp();
        var dt = weatherFxTs == 0 ? 0f : (float)((now - weatherFxTs) / (double)System.Diagnostics.Stopwatch.Frequency);
        weatherFxTs = now;
        var c = config;
        var asked = (c.WxThunder || c.WxDust || c.WxBlizzard || c.WxWind || c.WxGloom || c.WxStatic || c.WxNebula || c.WxComet || weatherFxTry != 0) && LwOn && !weatherFxBroken
            && AddonMinorNow >= WeatherFxAddon;
        var weather = !asked ? 0 : weatherFxTry != 0 ? weatherFxTry
            : ovReadOk && WeatherFx.OpenPlace(OvercastZoneUse(ovPlaceZone)) && WeatherFxOf(c, ovWeather) ? ovWeather : 0;
        if (weather == 16 && AddonMinorNow < BlizzardAddon) weather = 0;
        var a = (float.IsFinite(c.FogWindDir) ? c.FogWindDir : 0f) * MathF.PI / 180f;
        var down = new Vector2(MathF.Sin(a), -MathF.Cos(a));
        var game = weatherFx.GameWind(out var times);
        if (wxWindZone != ovPlaceZone || times < wxWindFrom) { wxWindZone = ovPlaceZone; wxWindFrom = times; }
        if (!c.FogOwnWind && times > wxWindFrom + 4u && game.LengthSquared() > 0.0025f) down = game;
        var keep = weatherFxTry != 0 ? 1f : IndoorKeep(2);
        var here = inWorld && haveSnapshot && current.HasLens;
        weatherFx.CameraAt = here ? current.CameraOrigin : default;
        weatherFx.Version = AddonMinorNow >= BlizzardAddon ? 5u : AddonMinorNow >= StaticVeilAddon ? 4u : AddonMinorNow >= SkyAirAddon ? 3u : AddonMinorNow >= WeatherSkiesAddon ? 2u : 1u;
        static float In(float x, float lo, float hi) => float.IsFinite(x) ? Math.Clamp(x, lo, hi) : lo;
        weatherFx.Air = weatherFxBroken ? default : StepSkyAir(here, dt);
        weatherFx.Skies = new Vector4(0f, c.WxNebulaKind == 1 ? 1f : 0f, c.WxStaticKind == 1 ? 1f : 0f, In(c.WxCometWay, 0f, 360f) * MathF.PI / 180f);
        var up = !sun.Valid ? default : sun.SkySun.Y > -0.05f ? sun.SkySun : sunAngle.GameToward is var own && own != default ? own : sun.WorldToLight;
        weatherFx.Veil = new Vector4(up, up != default && float.IsFinite(up.LengthSquared()) ? StaticVeil : 0f);
        weatherFx.Comet = new Vector4(In(c.WxCometUp, 5f, 80f) * MathF.PI / 180f, In(c.WxMeteors, 0f, 2f), 0f, 0f);
        weatherFx.Step(new WeatherFx.Frame(weather, here, ovPlaceZone, cutCounter, dt, current.CameraOrigin, current.CameraLookAt,
            down, c.Fog && c.FogWeather ? c.FogReach : 0f, c.WxCalm, c.WxSky, c.WxAir * keep, c.WxParts * keep,
            Scene: state == "Cutscene", Held: state == "GPose", Fov: current.FoV, Aspect: current.AspectRatio, Race: c.WxWindClouds ? c.WxWindRace : 1f));
        weatherFx.Publish(asked || weatherFx.Air.X > 0f);
        StepStormSound(asked, here);
    }

    /// <summary>(package 201) Umbral wind with "Racing clouds".</summary>
    private bool WxCloudsHere => ovWeather == 49 && config.WxWind && config.WxWindClouds && !weatherFxBroken && AddonMinorNow >= WeatherSkiesAddon
        && WeatherFx.OpenPlace(OvercastZoneUse(ovPlaceZone));

    private static readonly string[] WeatherFxNames =
        { "The weather's own", "Thunder", "Thunderstorms", "Dust Storms", "Umbral Wind", "Gloom", "Umbral Static", "Astromagnetic Storms",
          "Moon Dust", "Blizzards" };

    private static readonly string[] WxStaticSkies = { "Films", "Web" }, WxAstroSkies = { "Nebula", "Prism" };
    private static bool Pick(string label, ref int at, string[] names)
    {
        var v = Math.Clamp(at, 0, names.Length - 1);
        ImGui.SetNextItemWidth(220);
        if (!Ui.Combo(label, ref v, names)) return false;
        at = v;
        return true;
    }

    /// <summary>Sky &amp; Fog tab, the weather's page.</summary>
    private static bool DrawWeatherFx(Plugin p, Configuration c)
    {
        var changed = false;
        Ui.Heading("Weather effects##wx");
        Help("Lightwarden's own effects over the game's in nine weathers, wherever there is an open sky. Each has its own switch. They are drawn with "
            + "Lightwarden's fog, the first box on the Fog tab (the front and the ribbons also need \"The weather's fog, ground mist and drifting fog\"), the lightning in "
            + "\"Volumetric clouds\".");
        if (p.AddonMinorNow < WeatherSkiesAddon) { ImGui.TextDisabled(p.NeedsAddon); }
        changed |= Ui.Checkbox("Lightning inside the clouds (Thunder, Thunderstorms)##wx", ref c.WxThunder);
        if (ImGui.IsItemHovered()) Ui.Tip("Now and then a part of Lightwarden's clouds lights up from inside, two to four kilometres off. The game's own lightning "
            + "stays.\n"
            + "Cost: none to measure (an estimate).");
        changed |= Ui.Checkbox("Dust storms come as a front (Dust Storms)##wx", ref c.WxDust);
        if (ImGui.IsItemHovered()) Ui.Tip("When the weather turns to Dust Storms while you are there, a billowing wall of dust crosses from upwind within some 20 "
            + "seconds. After it the air stays thick with sand and hides the sky, with grit in the wind.\nCost: about 0.1 ms, more while the front is round you "
            + "(a guess).");
        if (c.WxDust || p.weatherFxTry == 11)
        {
            ImGui.Indent();
            changed |= Ui.Checkbox("With its sound##wx", ref c.WxSound);
            if (ImGui.IsItemHovered()) Ui.Tip("A recording as the front rolls in, then a loop made from it until the storm is over. It goes by the game's master "
                + "volume and ambient sounds, and is muffled under a roof.\nCost: none to measure.");
            if (c.WxSound)
            {
                changed |= Ui.SliderFloat("How loud##wxsound", ref c.WxSoundLoud, 0f, 2f, "%.2f");
                if (ImGui.IsItemHovered()) Ui.Tip("Against the game's own ambient sounds. 1: as the files are.");
                if (p.stormWhy.Length > 0) WarnText("No sound: " + p.stormWhy);
                else if (p.storm != null && p.storm.Error.Length > 0) WarnText("No sound: " + p.storm.Error);
            }
            ImGui.Unindent();
        }
        changed |= Ui.Checkbox("Blizzards you can hardly see through (Blizzards)##wx", ref c.WxBlizzard);
        if (ImGui.IsItemHovered()) Ui.Tip("The air fills with snow over half a minute, until you see about as far as in a dust storm. It comes in gusts, with thousands of "
            + "flakes driven past you by the wind.\nCost: about as much as a dust storm (a guess).");
        if (p.AddonMinorNow < BlizzardAddon && c.WxBlizzard) { ImGui.Indent(); ImGui.TextDisabled(p.NeedsAddon); ImGui.Unindent(); }
        changed |= Ui.Checkbox("Smoke that falls from the sky, ribbons and motes (Umbral Wind)##wx", ref c.WxWind);
        if (ImGui.IsItemHovered()) Ui.Tip("Smoke pours down from high up all over the sky, with wide green ribbons and small motes near you. The game's own green "
            + "sphere can be left out under \"The weather's layers round you\".\nCost: about 0.3 ms (a guess), and 70 MB of memory.");
        if (c.WxWind)
        {
            ImGui.Indent();
            changed |= Ui.Checkbox("Racing clouds##wx", ref c.WxWindClouds);
            if (ImGui.IsItemHovered()) Ui.Tip("Lightwarden's clouds are drawn in Umbral Wind too, and move and change as in a time-lapse. Needs \"Volumetric "
                + "clouds\".\nCost: the clouds' own.");
            if (c.WxWindClouds)
            {
                changed |= Ui.SliderFloat("How many times as fast##wx", ref c.WxWindRace, 2f, 60f, "%.0f");
                if (ImGui.IsItemHovered()) Ui.Tip("20: they cross the sky in about half a minute.\nCost: none.");
            }
            ImGui.Unindent();
        }
        changed |= Ui.Checkbox("An aurora (Gloom)##wx", ref c.WxGloom);
        if (ImGui.IsItemHovered()) Ui.Tip("Curtains of violet and red light that reach almost overhead, with motes that drift up.\nCost: about 0.2 ms (a guess), and "
            + "70 MB of memory.");
        var newer = p.AddonMinorNow >= SkyAirAddon;
        changed |= Ui.Checkbox("A sky for Umbral Static##wx", ref c.WxStatic);
        if (ImGui.IsItemHovered()) Ui.Tip("One of the two skies below, over the game's. Now and then a small spark sits on the ground or in the air near you."
            + "\nCost: about 0.1 to 0.2 ms (a guess), and 70 MB of memory.");
        if (c.WxStatic && newer)
        {
            ImGui.Indent();
            changed |= Pick("Which##wxstatic", ref c.WxStaticKind, WxStaticSkies);
            if (ImGui.IsItemHovered()) Ui.Tip("Films: thin films in blue haze, their folds shining in all colours. Web: branching lines of charge that flicker in "
                + "blue cloud, with one light wandering behind it.\nCost: the web a little more than the films (a guess).");
            if (p.AddonMinorNow >= StaticVeilAddon)
            {
                changed |= Ui.SliderFloat("How much of the sun it hides##wxstatic", ref c.WxStaticSun, 0f, 1f, "%.2f");
                if (ImGui.IsItemHovered()) Ui.Tip("As in Clouds and Fog: the sun, or the moon, isn't seen through it, and its light and shadows fade. What you have set "
                    + "under \"Overcast light\" goes with it. 0: the sun stays.\nCost: none.");
            }
            ImGui.Unindent();
        }
        changed |= Ui.Checkbox("A sky for Astromagnetic Storms##wx", ref c.WxNebula);
        if (ImGui.IsItemHovered()) Ui.Tip("One of the two skies below, over the game's. The nebula is built on one by al-ro (MIT licence).\nCost: about 0.3 ms "
            + "(a guess; the nebula only for its first seconds), and 75 MB of memory.");
        if (c.WxNebula && newer)
        {
            ImGui.Indent();
            changed |= Pick("Which##wxastro", ref c.WxNebulaKind, WxAstroSkies);
            if (ImGui.IsItemHovered()) Ui.Tip("Nebula: gas lit by one star, standing still. Prism: magenta gas with sheets of light that run along a magnet's lines "
                + "and come apart into all colours at their edges.\nCost: the prism about 0.3 ms for as long as it is there (a guess).");
            ImGui.Unindent();
        }
        changed |= Ui.Checkbox("A comet and meteors (Moon Dust)##wx", ref c.WxComet);
        if (ImGui.IsItemHovered()) Ui.Tip("A comet stands far off with a tail of dust and a tail of blue gas, and now and then a short meteor goes over.\nCost: "
            + "about 0.1 ms (a guess), and 70 MB of memory.");
        if (c.WxComet || p.weatherFxTry == 148)
        {
            ImGui.Indent();
            if (!newer) ImGui.TextDisabled(p.NeedsAddon);
            changed |= Ui.SliderFloat("Meteors##wx", ref c.WxMeteors, 0f, 2f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("How bright they are. About one every fifteen seconds is in view. 0: none.");
            changed |= Ui.SliderFloat("The comet's side##wx", ref c.WxCometWay, 0f, 360f, "%.0f degrees");
            if (ImGui.IsItemHovered()) Ui.Tip("Which way round the sky it stands. It goes on by a degree and a half a minute.");
            changed |= Ui.SliderFloat("The comet's height##wx", ref c.WxCometUp, 5f, 80f, "%.0f degrees");
            if (ImGui.IsItemHovered()) Ui.Tip("How high over the horizon it stands.");
            ImGui.Unindent();
        }
        ImGui.Indent();
        changed |= Ui.Checkbox("Reduced flashes##wx", ref c.WxCalm);
        if (ImGui.IsItemHovered()) Ui.Tip("On: lightning inside the clouds is one slow, faint swell, and the small sparks change more slowly. Off: real "
            + "strokes, never more than three in a second.");
        changed |= Ui.SliderFloat("Skies##wx", ref c.WxSky, 0f, 2f, "%.2f");
        if (ImGui.IsItemHovered()) Ui.Tip("How strong the skies above are. 0: none of them, and nothing is made for them.");
        changed |= Ui.SliderFloat("In the air##wx", ref c.WxAir, 0f, 2f, "%.2f");
        if (ImGui.IsItemHovered()) Ui.Tip("How thick the dust storm's dust, the blizzard's snow and the ribbons are.");
        changed |= Ui.SliderFloat("Particles##wx", ref c.WxParts, 0f, 2f, "%.2f");
        if (ImGui.IsItemHovered()) Ui.Tip("Grit, driven flakes, motes and small sparks: how many and how strong. 0: none of them run.");
        ImGui.Unindent();
        var at = p.weatherFxTry == 0 ? 0 : Array.IndexOf(WeatherFx.Weathers, p.weatherFxTry) + 1;
        ImGui.SetNextItemWidth(220);
        if (Ui.Combo("Try one now##wx", ref at, WeatherFxNames)) p.weatherFxTry = at <= 0 ? 0 : WeatherFx.Weathers[at - 1];
        if (ImGui.IsItemHovered()) Ui.Tip("Shows one weather's effects here and now, whatever the weather is and whichever switch is on. Not kept: the next start "
            + "is back to the weather's own.");
        ImGui.TextDisabled(p.WeatherFxText());
        return changed;
    }

    internal string WeatherFxText()
    {
        if (weatherFxBroken) return "Stopped for this session: see the log (/xllog), and " + ReportThis + ".";
        if (weatherFx.Error.Length > 0) return "The memory shared with the add-on couldn't be made: " + weatherFx.Error;
        var st = weatherFx.Status(out var frames);
        if (!weatherFx.Any || !LwOn) return "None of them now.";
        var w = weatherFx;
        var n = w.Mix.X > 0f ? w.Snow > 0.5f ? "a blizzard" : "dust" : w.Mix.Y > 0f ? "umbral wind" : w.Mix.Z > 0f ? "gloom" : w.Mix.W > 0f ? "umbral static"
            : w.Time.X > 0f ? "an astromagnetic storm" : w.Moon > 0f ? "moon dust" : "lightning";
        if (!config.Fog && (w.Mix != default || w.Time.X > 0f || w.Moon > 0f)) return "Now: " + n + ". Lightwarden's fog (the first box on the Fog tab) is off: it isn't drawn.";
        if (!config.FogWeather && w.Mix.X + w.Mix.Y > 0f)
            return "Now: " + n + ". \"The weather's fog, ground mist and drifting fog\" is off: only the particles show.";
        return "Now: " + n + (frames == 0u ? "; the add-on doesn't answer yet." : (st & 2u) != 0u ? "; the add-on couldn't make a part of it (ReShade.log)."
            : (st & 1u) == 0u ? "; not drawn by the add-on yet." : ".");
    }
}
