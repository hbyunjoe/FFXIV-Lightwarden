using System;
using System.Numerics;
using System.Threading;
using Dalamud.Hooking;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Graphics.Environment;

namespace Lightwarden;

internal sealed unsafe class SunAngle
{
    private const int LightOffset = 0x4F0;
    private const int SkySunOffset = 0x690;
    private const int DayTimeOffset = 0x10;

    public const string HandOverSignature = "E8 ?? ?? ?? ?? 0F 28 74 24 20 C6 43 30 00 48 83 C4 30 5B C3";
    private static readonly byte[] HandOverStart = { 0x48, 0x8B, 0xC4, 0x48, 0x89, 0x58, 0x10, 0x48, 0x89, 0x70, 0x18, 0x48, 0x89, 0x78, 0x20 };
    /// <summary>The whole instructions at the function's start that a hook's 7-byte jump covers.</summary>
    internal const int HandOverHookLength = 7;
    private const long SettingsStaleMs = 1000;

    public bool Enabled;
    public bool LiftOn;
    public float Lift { get => Volatile.Read(ref lift); set => Volatile.Write(ref lift, float.IsFinite(value) ? Math.Clamp(value, 0f, 1f) : 0f); }
    private float lift;
    public float NightLift { get => Volatile.Read(ref nightLift); set => Volatile.Write(ref nightLift, float.IsFinite(value) ? Math.Clamp(value, 0f, 1f) : 0f); }
    private float nightLift;
    public float LiftedDegrees { get; private set; }
    private const float LiftLeastFromUp = 2f * MathF.PI / 180f;
    public float MinElevationDegrees = 15f;
    public float Amount = 1f;
    public bool BuildVerified;
    public string OffText = "Off: the game-memory self-test hasn't run.";
    public bool SmoothTransitions;
    public float TransitionMinutes = 30f;
    public bool Smooth;

    public float LightScale { get; private set; } = 1f;
    public float Hours { get; private set; }

    private delegate void HandOverDelegate(nint env, float dayTime, float timeScale);
    private IGameInteropProvider? interop;
    private GameSelfTest? selfTest;
    private Hook<HandOverDelegate>? hook;
    private bool hookTried;
    private volatile bool disposed;
    private volatile string hookError = "";

    private sealed class Settings
    {
        public float MinElevation;
        public float Amount;
        public bool TrueSun;
        public bool Smooth;
    }
    private volatile Settings? settings;
    private long renewedTick;

    private long hookCalls, writes;
    private Vector3 gameLight;
    private volatile bool haveGameLight;
    private long gameTick;
    /// <summary>(package 223) The way toward the light as the game itself last had it, before any of ours changed it; none.</summary>
    public Vector3 GameToward => haveGameLight && Environment.TickCount64 - Volatile.Read(ref gameTick) < 500 ? Vector3.Normalize(-gameLight) : default;
    private volatile bool wroteLast;
    private long seenCalls;
    private int applyWithoutCalls;

    private static readonly double TickSeconds = 1.0 / System.Diagnostics.Stopwatch.Frequency;
    private readonly SunGlide glide = new();
    private readonly SunGlide watch = new();
    private Settings? glideSettings;
    private int glideMode;
    private bool glideWrote;
    private Vector3 lastWrite;
    private bool smoothing;
    private double watchStart, reportAt, stepClock = double.NaN;
    private float clockStep = float.NaN;
    private long smoothWrites;
    private sealed class GlideReport
    {
        public double Made, WatchStart;
        public double Interval, MeanInterval, FrameTime, LastMove;
        public float StepDegrees, ClockStep;
        public long Steps, Snaps;
        public bool WatchPass, Night;
        public bool Glides, PassThrough;
        public long GlideSteps, GlideSnaps;
    }
    private volatile GlideReport? report;

    public long Writes => Interlocked.Read(ref writes);
    public long SmoothWrites => Interlocked.Read(ref smoothWrites);
    public long HookCalls => Interlocked.Read(ref hookCalls);
    public string HookStatus { get; private set; } = "not installed (it's installed the first time True sun angle or Smooth the sun's movement is on)";
    public string HookError => hookError;
    public float GameElevation { get; private set; }
    public float SkyElevation { get; private set; } = float.NaN;
    /// <summary>0 = day, 1 = night, from the visible sun's height.</summary>
    public float NightAmount { get; private set; }
    public float UsedElevation { get; private set; }
    public string Status { get; private set; } = "Off";

    /// <summary>The game's hooking services (from the plugin's constructor); the hook itself goes in the first time the option is on.</summary>
    public void Attach(IGameInteropProvider gameInterop, GameSelfTest test)
    {
        interop = gameInterop;
        selfTest = test;
    }

    private void EnsureHook()
    {
        if (hookTried || disposed || interop == null || selfTest == null) return;
        hookTried = true;
        try
        {
            if (!selfTest.Ok(GameFeature.SunHook)) throw new InvalidOperationException(selfTest.WhyOff(GameFeature.SunHook));
            var address = selfTest.Live("env.handover");
            if (address == 0) throw new InvalidOperationException("the game's light hand-over wasn't found");
            var leftover = "";
            if (!new ReadOnlySpan<byte>((void*)address, HandOverStart.Length).SequenceEqual(HandOverStart))
            {
                var v = HookLeftover.Check(FootIk.ReadSelf, (long)address, HandOverStart, HandOverHookLength, out var depth, out var lwhy);
                if (v == HookLeftoverVerdict.NotVerified)
                    throw new InvalidOperationException("the game's light hand-over starts with a jump that couldn't be verified as this plugin's own leftover from a rebuild (" + lwhy + "); a restart of the game mends it");
                if (v != HookLeftoverVerdict.Ours)
                    throw new InvalidOperationException("the game's light hand-over doesn't start as expected");
                leftover = $"; through {depth} hook(s) left by earlier copies after rebuilds";
            }
            hook = interop.HookFromAddress<HandOverDelegate>(address, Detour);
            hook.Enable();
            HookStatus = $"ready (the environment's hand-over to the renderer at RVA 0x{Rva(address):X}{leftover})";
        }
        catch (Exception ex)
        {
            try { hook?.Dispose(); } catch { }
            hook = null;
            HookStatus = "not found: " + ex.Message;
        }
    }

    private static long Rva(nint address)
    {
        try
        {
            using var process = System.Diagnostics.Process.GetCurrentProcess();
            var module = process.MainModule;
            return module != null ? (long)address - (long)module.BaseAddress : (long)address;
        }
        catch { return (long)address; }
    }

    private void Detour(nint env, float dayTime, float timeScale)
    {
        var h = hook;
        if (!disposed && hookError.Length == 0)
        {
            try { BeforeHandOver((byte*)env); }
            catch (Exception ex)
            {
                hookError = ex.Message.Length > 0 ? ex.Message : ex.GetType().Name;
                settings = null;
                try { Plugin.Log.Error(ex, "Lightwarden: true sun angle failed in the game's light hand-over; it's off for this session."); } catch { }
            }
        }
        h!.OriginalDisposeSafe(env, dayTime, timeScale);
    }

    private void BeforeHandOver(byte* env)
    {
        Interlocked.Increment(ref hookCalls);
        wroteLast = false;
        var s = settings;
        if (s == null || env == null) { smoothing = false; return; }
        if (Environment.TickCount64 - Volatile.Read(ref renewedTick) > SettingsStaleMs) { smoothing = false; return; }
        if ((nint)env != (nint)EnvManager.Instance()) return;
        var light = (Vector3*)(env + LightOffset);
        var game = *light;
        if (!IsUnit(game)) { glideWrote = false; return; }
        if (s.Smooth && glideWrote && haveGameLight && game == lastWrite && lastWrite != gameLight) game = gameLight;
        gameLight = game;
        haveGameLight = true;
        Volatile.Write(ref gameTick, Environment.TickCount64);
        var gameToward = Vector3.Normalize(-game);
        GameElevation = Elevation(gameToward);
        var dayTime = *(float*)(env + DayTimeOffset);
        var hours = dayTime / 3600f;
        var day = hours >= 6f && hours < 18f;
        if (s.Smooth) { SmoothHandOver(env, light, game, gameToward, dayTime, day, s); return; }
        smoothing = false;
        glideWrote = false;
        var lf = day ? Lift : NightLift;
        LiftedDegrees = 0f;
        if (!day && !(lf > 0f)) { UsedElevation = GameElevation; return; }
        var trueSun = day && s.TrueSun;
        if (!trueSun && !(lf > 0f)) { UsedElevation = GameElevation; return; }
        var toward = gameToward;
        if (trueSun)
        {
            var sky = *(Vector3*)(env + SkySunOffset);
            if (!IsUnit(sky)) { UsedElevation = GameElevation; return; }
            toward = TrueSun(gameToward, sky, s.MinElevation, s.Amount);
        }
        if (lf > 0f)
        {
            var raised = Overcast.Lifted(toward, lf, LiftLeastFromUp);
            if (IsUnit(raised)) { LiftedDegrees = Elevation(raised) - Elevation(toward); toward = raised; }
            else if (!trueSun) { UsedElevation = GameElevation; return; }
        }
        UsedElevation = Elevation(toward);
        *light = -toward;
        wroteLast = true;
        if (trueSun) Interlocked.Increment(ref writes);
    }

    private void SmoothHandOver(byte* env, Vector3* light, Vector3 game, Vector3 gameToward, float dayTime, bool day, Settings s)
    {
        var now = System.Diagnostics.Stopwatch.GetTimestamp() * TickSeconds;
        if (!smoothing) { smoothing = true; watchStart = now; reportAt = double.NegativeInfinity; }
        var steps = watch.Steps;
        var snaps = watch.Snaps;
        watch.Step(now, game, false, out _);
        if (watch.Steps != steps && !double.IsNaN(stepClock))
        {
            var d = dayTime - stepClock;
            clockStep = (float)(d < 0 ? d + 86400.0 : d);
        }
        if (watch.Steps != steps || watch.Snaps != snaps) stepClock = dayTime;

        int mode;
        Vector3 target;
        if (day && s.TrueSun)
        {
            var sky = *(Vector3*)(env + SkySunOffset);
            if (!IsUnit(sky)) { UsedElevation = GameElevation; glideWrote = false; Publish(now, day); return; }
            target = -TrueSun(gameToward, sky, s.MinElevation, s.Amount);
            mode = 2;
        }
        else
        {
            target = game;
            mode = day ? 3 : 1;
        }
        var snap = !glideWrote || !ReferenceEquals(s, glideSettings) || mode != glideMode;
        glideSettings = s;
        glideMode = mode;
        if (!glide.Step(now, target, snap, out var dir) || !IsUnit(dir))
        {
            UsedElevation = GameElevation;
            glideWrote = false;
            Publish(now, day);
            return;
        }
        LiftedDegrees = 0f;
        var lf = day ? Lift : NightLift;
        if (lf > 0f)
        {
            var raised = -Overcast.Lifted(-dir, lf, LiftLeastFromUp);
            if (IsUnit(raised)) { LiftedDegrees = Elevation(-raised) - Elevation(-dir); dir = raised; }
        }
        *light = dir;
        lastWrite = dir;
        glideWrote = true;
        wroteLast = true;
        UsedElevation = Elevation(-dir);
        if (mode == 2) Interlocked.Increment(ref writes);
        Interlocked.Increment(ref smoothWrites);
        Publish(now, day);
    }

    private void Publish(double now, bool day)
    {
        if (now - reportAt < 0.25) return;
        reportAt = now;
        report = new GlideReport
        {
            Made = now, WatchStart = watchStart,
            Interval = watch.Interval, MeanInterval = watch.MeanInterval, FrameTime = watch.FrameTime, LastMove = watch.LastMoveTime,
            StepDegrees = watch.StepDegrees, ClockStep = clockStep, Steps = watch.Steps, Snaps = watch.Snaps,
            WatchPass = watch.PassThrough, Night = !day,
            Glides = glide.Glides, PassThrough = glide.PassThrough, GlideSteps = glide.Steps, GlideSnaps = glide.Snaps,
        };
    }

    /// <summary>The light toward the visible sun (never lower than the lowest angle), blended from the game's by Amount.</summary>
    public static Vector3 TrueSun(Vector3 gameToward, Vector3 sky, float minElevationDegrees, float amount)
    {
        var horizontal = new Vector3(sky.X, 0, sky.Z);
        horizontal = horizontal.LengthSquared() > 1e-8f ? Vector3.Normalize(horizontal) : new Vector3(0, 0, 1);
        var elevation = MathF.Max(Elevation(Vector3.Normalize(sky)), Math.Clamp(minElevationDegrees, 1f, 89f)) * MathF.PI / 180f;
        var sunToward = horizontal * MathF.Cos(elevation) + new Vector3(0, MathF.Sin(elevation), 0);
        var toward = Vector3.Normalize(Vector3.Lerp(gameToward, sunToward, Math.Clamp(amount, 0f, 1f)));
        return IsUnit(toward) ? toward : sunToward;
    }

    /// <summary>Called at the start of each game frame and right before each scene render.</summary>
    public void Apply()
    {
        var env = BuildVerified ? EnvManager.Instance() : null;
        if (env == null)
        {
            Status = BuildVerified ? "Environment not loaded" : OffText;
            settings = null;
            return;
        }

        Hours = env->DayTimeSeconds / 3600f;
        var isDay = Hours >= 6f && Hours < 18f;

        {
            var skyNow = *(Vector3*)((byte*)env + SkySunOffset);
            SkyElevation = IsUnit(skyNow) ? Elevation(skyNow) : float.NaN;
            if (float.IsFinite(SkyElevation)) NightAmount = 1f - SmoothStep(-8f, 4f, SkyElevation);
            else
            {
                var d = isDay ? MathF.Min(Hours - 6f, 18f - Hours) : -MathF.Min(MathF.Abs(Hours - 6f), MathF.Abs(Hours - 18f));
                NightAmount = 1f - SmoothStep(-0.5f, 0.5f, d);
            }
        }

        var smooth = Smooth;
        if (Enabled || smooth || LiftOn)
        {
            EnsureHook();
            var calls = HookCalls;
            applyWithoutCalls = calls != seenCalls ? 0 : Math.Min(applyWithoutCalls + 1, 1000);
            seenCalls = calls;
            if (hookError.Length != 0)
            {
                settings = null;
                Status = !Enabled ? "Off" : "Stopped after an error in the game's light hand-over (see the Dalamud log); the game's own angle until Lightwarden reloads";
            }
            else if (hook == null || disposed)
            {
                settings = null;
                Status = !Enabled ? "Off" : "Not available: the game's light hand-over " + HookStatus;
            }
            else
            {
                var s = settings;
                if (s == null || s.MinElevation != MinElevationDegrees || s.Amount != Amount || s.TrueSun != Enabled || s.Smooth != smooth)
                    settings = new Settings { MinElevation = MinElevationDegrees, Amount = Amount, TrueSun = Enabled, Smooth = smooth };
                Volatile.Write(ref renewedTick, Environment.TickCount64);
                if (!Enabled) Status = "Off";
                else if (applyWithoutCalls > 30) Status = "Waiting for the game's light";
                else Status = isDay ? "Active" : smooth ? "Night: the game's moon light, smoothed" : "Night: using the game's moon light";
            }
        }
        else
        {
            settings = null;
            Status = "Off";
        }
        if (!smooth) report = null;

        if (SmoothTransitions)
        {
            var window = Math.Clamp(TransitionMinutes, 1f, 120f) / 60f;
            var distance = MathF.Min(MathF.Abs(Hours - 6f), MathF.Abs(Hours - 18f));
            LightScale = SmoothStep(0f, window, distance);
        }
        else
        {
            LightScale = 1f;
        }
    }

    private const double StillWaitUnmeasured = 20.0;
    private const float TinyDegrees = 0.01f;
    private const double TinySeconds = 0.1;

    /// <summary>Smooth the sun's movement, for the Lighting page.</summary>
    public string SmoothStatus
    {
        get
        {
            if (!Smooth) return "Off";
            if (!BuildVerified) return OffText;
            if (hookError.Length != 0) return "Stopped after an error in the game's light hand-over (see the Dalamud log); the game's own light until Lightwarden reloads";
            if (hook == null || disposed) return "Not available: the game's light hand-over " + HookStatus;
            var r = report;
            if (r == null || applyWithoutCalls > 30) return "Waiting for the game's light";
            var what = r.Night ? "the moon" : "the sun";
            var since = double.IsNaN(r.LastMove) || r.LastMove < r.WatchStart ? r.WatchStart : r.LastMove;
            var quiet = System.Diagnostics.Stopwatch.GetTimestamp() * TickSeconds - since;
            var known = r.MeanInterval > 0;
            if (quiet > (known ? Math.Max(3.0, 2.0 * r.MeanInterval) : StillWaitUnmeasured))
                return $"The game hasn't moved {what} for {quiet.ToString("0", Inv)} s (the time is held: GPose, a cutscene, or a plugin such as Weatherman): nothing to smooth";
            if (!known) return $"Measuring how the game moves {what}...";
            if (r.WatchPass)
                return $"The game moves {what} about every frame (by {Deg(r.StepDegrees)} degrees): it's passed on as it is, and a stutter you see comes from elsewhere";
            if (r.StepDegrees < TinyDegrees || r.MeanInterval < TinySeconds)
            {
                var every = 1.0 / r.MeanInterval >= 1.5 ? $" (every {Secs(r.MeanInterval)})" : "";
                return $"The game moves {what} {PerSecond(r.MeanInterval)}, {Deg(r.StepDegrees)} degrees each time{every}: far too small to see, "
                    + $"so a stutter you see isn't {(r.Night ? "the moon's" : "the sun's")} steps. Lightwarden glides between them anyway.";
            }
            var frames = r.FrameTime > 0 ? $" ({(r.MeanInterval / r.FrameTime).ToString("0", Inv)} frames)" : "";
            var cs = MathF.Round(r.ClockStep, r.ClockStep >= 10f ? 0 : 2);
            var clock = !(cs > 0f) ? "" : $", its clock {cs.ToString("0.##", Inv)} Eorzea {(cs == 1f ? "second" : "seconds")} at a time";
            return $"The game moves {what} every {Secs(r.MeanInterval)}{frames} by {Deg(r.StepDegrees)} degrees{clock}; Lightwarden glides between, so long shadows creep instead of jumping";
        }
    }

    private static string PerSecond(double interval)
    {
        var rate = 1.0 / interval;
        if (rate >= 10.0) return (Math.Round(rate / 5.0) * 5.0).ToString("0", Inv) + " times a second";
        if (rate >= 1.5) return Math.Round(rate).ToString("0", Inv) + " times a second";
        return "once every " + Secs(interval);
    }

    /// <summary>The smoothing's numbers.</summary>
    public string SmoothDetail
    {
        get
        {
            var r = report;
            if (r == null) return "no measurement";
            var now = System.Diagnostics.Stopwatch.GetTimestamp() * TickSeconds;
            return $"the game's own light: {r.Steps} steps, every {N(r.MeanInterval)} s (median {N(r.Interval)} s) by {N(r.StepDegrees)} deg (clock {N(r.ClockStep)} Eorzea s), "
                + $"frames {N(r.FrameTime * 1000.0)} ms, {(r.WatchPass ? "every frame" : "in steps")}, last moved {N(now - r.LastMove)} s ago, {r.Snaps} jumps or pauses; the light written: "
                + $"{r.GlideSteps} steps, {r.GlideSnaps} snaps, {(r.PassThrough ? "passed on as it is (every frame)" : r.Glides ? "glides" : "as the game's (not measured yet)")}, "
                + $"{SmoothWrites} writes, {(r.Night ? "night" : "day")}";
        }
    }

    private static readonly System.Globalization.CultureInfo Inv = System.Globalization.CultureInfo.InvariantCulture;
    private static string N(double v) => double.IsFinite(v) ? v.ToString(Math.Abs(v) >= 100 ? "0" : "0.#####", Inv) : "-";
    private static string Deg(float d) => !(d > 0f) ? "0" : d.ToString(d >= 0.1f ? "0.00" : d >= 0.01f ? "0.000" : d >= 0.001f ? "0.0000" : "0.00000", Inv);
    private static string Secs(double s) => s < 0.1 ? (s * 1000.0).ToString("0", Inv) + " ms" : s.ToString(s < 10.0 ? "0.0" : "0", Inv) + " s";

    /// <summary>Plugin unloading.</summary>
    public void Restore()
    {
        disposed = true;
        settings = null;
        try { hook?.Disable(); } catch { }
        try { hook?.Dispose(); } catch { }
        var env = BuildVerified ? EnvManager.Instance() : null;
        if (env != null && wroteLast && haveGameLight)
            *(Vector3*)((byte*)env + LightOffset) = gameLight;
        wroteLast = false;
    }

    private static bool IsUnit(Vector3 v)
    {
        var l = v.Length();
        return float.IsFinite(l) && MathF.Abs(l - 1f) < 0.02f;
    }

    private static float Elevation(Vector3 toward) => MathF.Asin(Math.Clamp(toward.Y, -1f, 1f)) * 180f / MathF.PI;

    private static float SmoothStep(float a, float b, float x)
    {
        var t = Math.Clamp((x - a) / (b - a), 0f, 1f);
        return t * t * (3f - 2f * t);
    }
}

/// <summary>Smooth the sun's movement, the pure part (no game memory: tests/sun121 runs it as it is).</summary>
internal sealed class SunGlide
{
    public const float SnapDegrees = 2.5f;
    public const float NudgeSteps = 8f;
    public const float NoiseDegrees = 1e-4f;
    public const double MaxFrameGap = 0.5;
    public const double MaxInterval = 1.5;
    public const double PassIn = 1.3, PassOut = 1.7;
    private const int History = 5;
    private const int MeanHistory = 16;
    private static readonly float NoiseChord = 2f * MathF.Sin(NoiseDegrees * MathF.PI / 360f);

    private bool started;
    private Vector3 current;
    private Vector3 stepTarget;
    private Vector3 from, to;
    private double glideStart, glideLength;
    private double lastFrame, lastStep = double.NaN;
    private readonly double[] intervals = new double[History];
    private readonly float[] sizes = new float[History];
    private int recorded, next;
    private readonly double[] means = new double[MeanHistory];
    private int meanCount, meanNext;
    private bool pass;

    /// <summary>The time between the game's steps (s, the median of the last few).</summary>
    public double Interval { get; private set; } = double.NaN;
    /// <summary>The mean time between the game's steps (s, the last 16, each at most 3 medians: a hitch isn't the cadence).</summary>
    public double MeanInterval { get; private set; } = double.NaN;
    /// <summary>The size of the game's steps (degrees, the median of the last few); NaN until measured.</summary>
    public float StepDegrees { get; private set; } = float.NaN;
    /// <summary>The time between frames (s, averaged); NaN until measured.</summary>
    public double FrameTime { get; private set; } = double.NaN;
    /// <summary>When the game last moved the light, by a step or a jump (the caller's clock, s); NaN before it first did.</summary>
    public double LastMoveTime { get; private set; } = double.NaN;
    public long Steps { get; private set; }
    public long Snaps { get; private set; }
    /// <summary>The game moves the light (nearly) every frame.</summary>
    public bool PassThrough => pass;
    /// <summary>The steps are measured and longer than a frame.</summary>
    public bool Glides => Interval > 0 && !PassThrough;

    /// <summary>One frame: the target and the time; snap.</summary>
    public bool Step(double now, Vector3 target, bool snap, out Vector3 light)
    {
        light = default;
        if (!IsUnit(target)) return false;
        var dt = now - lastFrame;
        var gap = !started || !(dt >= 0) || dt > MaxFrameGap;
        if (!gap && dt > 0.001) FrameTime = double.IsNaN(FrameTime) ? dt : FrameTime + 0.1 * (dt - FrameTime);
        var at = started ? Position(now) : target;
        lastFrame = now;
        current = target;
        if (gap || snap)
        {
            if (started) Snaps++;
            if (started && (target - stepTarget).Length() > NoiseChord) LastMoveTime = now;
            if (gap) lastStep = double.NaN;
            started = true;
            stepTarget = target;
            glideLength = 0;
            light = target;
            return true;
        }
        if ((target - stepTarget).Length() > NoiseChord)
        {
            var stepDegrees = AngleDegrees(stepTarget, target);
            var lagDegrees = AngleDegrees(at, target);
            stepTarget = target;
            LastMoveTime = now;
            if (StepDegrees > 0f && stepDegrees > NudgeSteps * StepDegrees + NoiseDegrees) lagDegrees = float.PositiveInfinity;
            if (stepDegrees > SnapDegrees || lagDegrees > SnapDegrees)
            {
                Snaps++;
                lastStep = double.NaN;
                glideLength = 0;
                light = target;
                return true;
            }
            Steps++;
            var interval = now - lastStep;
            if (interval > 0 && interval <= MaxInterval) Record(interval, stepDegrees);
            lastStep = now;
            if (Glides) { from = at; to = target; glideStart = now; glideLength = Interval; }
            else glideLength = 0;
        }
        light = Position(now);
        if (!IsUnit(light)) { glideLength = 0; light = target; }
        return true;
    }

    private Vector3 Position(double now)
    {
        if (!(glideLength > 0)) return current;
        var t = (now - glideStart) / glideLength;
        if (!(t < 1.0)) return current;
        if (!(t > 0.0)) return from;
        var p = Vector3.Lerp(from, to, (float)t);
        var length = p.Length();
        return length > 0.5f && float.IsFinite(length) ? p / length : current;
    }

    private void Record(double interval, float size)
    {
        intervals[next] = interval;
        sizes[next] = size;
        next = (next + 1) % History;
        if (recorded < History) recorded++;
        Span<double> i = stackalloc double[History];
        Span<float> s = stackalloc float[History];
        for (var k = 0; k < recorded; k++) { i[k] = intervals[k]; s[k] = sizes[k]; }
        i = i[..recorded];
        s = s[..recorded];
        i.Sort();
        s.Sort();
        Interval = i[(recorded - 1) / 2];
        StepDegrees = s[(recorded - 1) / 2];
        means[meanNext] = Math.Min(interval, 3.0 * Interval);
        meanNext = (meanNext + 1) % MeanHistory;
        if (meanCount < MeanHistory) meanCount++;
        var sum = 0.0;
        for (var k = 0; k < meanCount; k++) sum += means[k];
        MeanInterval = sum / meanCount;
        pass = pass ? !(MeanInterval > PassOut * FrameTime) : MeanInterval < PassIn * FrameTime;
    }

    private static float AngleDegrees(Vector3 a, Vector3 b) => 2f * MathF.Asin(MathF.Min(1f, (a - b).Length() * 0.5f)) * (180f / MathF.PI);

    private static bool IsUnit(Vector3 v)
    {
        var l = v.Length();
        return float.IsFinite(l) && MathF.Abs(l - 1f) < 0.02f;
    }
}
