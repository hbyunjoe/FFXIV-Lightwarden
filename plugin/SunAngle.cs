using System;
using System.Numerics;
using System.Threading;
using Dalamud.Hooking;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Graphics.Environment;

namespace Lightwarden;

// "True sun angle": the game keeps its shadow-casting light high even when the visible sun is near the horizon, so FFXIV never
// gets long morning/evening shadows. This replaces that one input (EnvManager + 0x4F0, the direction the main light travels)
// with the visible sun's direction (EnvManager + 0x690), never lower than a minimum angle. The game then renders as usual: its
// shading, its shadow maps (the cascades), the forward materials and the ReShade contact shadows all follow the new angle. At
// night the game's moon light is left alone. Offsets found with the Sun finder on the October 16, 2026 build.
//
// (plugin 0.94) Where the write has to happen. 0.93 and earlier wrote +0x4F0 at the start of each frame and right before the scene
// render, and from Oct 28 on every daytime capture showed the renderer still using the game's own, raised light (the fog recon,
// Nov 1). The 2026-10-16 build, disassembled:
//   - the environment simulator's update (RVA 0x70760, this = EnvManager + 0x4E0) makes the light afresh every frame: an arc by
//     the time of day, tilted by +0x890, then raised so it never sinks below +0x85C and climbs fast after dawn (the elevation's
//     sine = sin(lowest) + (1 - sin(lowest)) cos(tilt) (1 - (1 - y / cos(tilt))^+0x860));
//   - right after it, in the same call (RVA 0x74140 and 0x64B6E: EnvManager's update 0x741C0, then 0x74D90), the environment's
//     hand-over to the renderer turns +0x4F0 into the rotation of the directional light's transform (+0x8C0, in the transform at
//     +0x8B0 that the Render::Light at +0x8A0 points to, made at 0x72FA0): what the light pass, the cascades and the forward
//     materials use. (Its first step, 0x7FA10, writes +0x4F0 itself only during a lightning flash.)
// So anything written between frames was overwritten by the next frame's simulator before the hand-over read it. Now a hook on
// the hand-over puts the true sun into +0x4F0 just before the game reads it (the game's own value of the frame, made a moment
// earlier, is what Amount blends from and what the night keeps). The value stays there until the next frame's simulator, so
// Lightwarden's sun readout (SunReader) sees the light the renderer uses.
//
// (1.21.1 sun) "Smooth the sun's movement" (on by default): long shadows were seen to stutter. The game's clock (+0x10) holds whole
// Eorzea seconds, and the captures show it follows real time finer than a second (the review of 1.21.1): it moves one Eorzea second
// about every 48.6 ms, so the game's light moves 0.003-0.004 degrees every 2-3 frames, far too little to see. The smoothing is kept
// (harmless; its status line is a quick check in game) but promises no fix. In the same hook, the direction that would be written
// now (the true sun by day with True sun angle; otherwise the game's own, its sun or at night its moon) goes through SunGlide
// (below): it glides from where the light is to each new step over the measured time between the game's steps, and snaps on big
// jumps, on steps far bigger than the game's own (the time set by hand) and after pauses. A second SunGlide only watches the game's
// own light, for the status: how often and how far the game moves it.
internal sealed unsafe class SunAngle
{
    private const int LightOffset = 0x4F0;   // main light travel direction (points away from the light)
    private const int SkySunOffset = 0x690;  // visible sun position (points at the sun)
    private const int DayTimeOffset = 0x10;  // EnvManager.DayTimeSeconds

    // the environment's hand-over to the renderer, through its call in RVA 0x74140 (one match in the 2026-10-16 build, at RVA
    // 0x74198; ScanText follows the call to the function at RVA 0x74D90)
    public const string HandOverSignature = "E8 ?? ?? ?? ?? 0F 28 74 24 20 C6 43 30 00 48 83 C4 30 5B C3";
    // its first bytes in that build (mov rax, rsp; mov [rax+10h], rbx; mov [rax+18h], rsi; mov [rax+20h], rdi): checked before the
    // hook goes in, so a changed function can't be hooked by mistake
    private static readonly byte[] HandOverStart = { 0x48, 0x8B, 0xC4, 0x48, 0x89, 0x58, 0x10, 0x48, 0x89, 0x70, 0x18, 0x48, 0x89, 0x78, 0x20 };
    /// <summary>(1.77.1) The whole instructions at the function's start that a hook's 7-byte jump covers: mov rax, rsp (3) and mov [rax+10h], rbx (4).</summary>
    internal const int HandOverHookLength = 7;
    private const long SettingsStaleMs = 1000;   // settings the plugin's update hasn't renewed for this long aren't applied

    public bool Enabled;
    // (1.36) the overcast light: by day the light written comes from higher up, by this share of the way to straight overhead (0: none).
    // LiftOn keeps the hook installed for it; Lift is read at every hand-over (it follows the cover, so it isn't one of the settings
    // whose change snaps the smoothing) and applied after the smoothing, to what is written
    public bool LiftOn;
    public float Lift { get => Volatile.Read(ref lift); set => Volatile.Write(ref lift, float.IsFinite(value) ? Math.Clamp(value, 0f, 1f) : 0f); }
    private float lift;
    // (1.77 OV) "At night, the moon too": the same lift on the game's own night light (the moon's direction, already at +0x4F0 when the
    // hand-over runs), by this share; 0 (the default, and always with the option off): the night left as it is
    public float NightLift { get => Volatile.Read(ref nightLift); set => Volatile.Write(ref nightLift, float.IsFinite(value) ? Math.Clamp(value, 0f, 1f) : 0f); }
    private float nightLift;
    public float LiftedDegrees { get; private set; }   // how far the light written last was raised (0: not)
    private const float LiftLeastFromUp = 2f * MathF.PI / 180f;   // never nearer to straight overhead than 2 degrees (the game's rotation needs a direction)
    public float MinElevationDegrees = 15f;
    public float Amount = 1f;
    // (plugin 1.23) the game-memory self-test's verdicts: BuildVerified = its "sun and moon position" (the EnvManager reads: the night
    // amount, the hours, the dawn/dusk fade); the hook needs its "true sun angle" too (GameFeature.SunHook)
    public bool BuildVerified;
    public string OffText = "Off: the game-memory self-test hasn't run.";
    // Smooth dawn and dusk: the game swaps moon <-> sun in one frame at 6:00 and 18:00, so
    // shadows snap across. Dim the light to nothing around the swap and bring it back.
    public bool SmoothTransitions;
    public float TransitionMinutes = 30f; // Eorzea minutes on each side of the swap
    // (1.21.1 sun) Smooth the sun's movement: the light glides between the game's steps (by day and night, with or without True sun angle)
    public bool Smooth;

    public float LightScale { get; private set; } = 1f;
    public float Hours { get; private set; }

    // ---- the hook (it runs in the game's environment update)
    private delegate void HandOverDelegate(nint env, float dayTime, float timeScale);
    private IGameInteropProvider? interop;
    private GameSelfTest? selfTest;
    private Hook<HandOverDelegate>? hook;   // (kept after Restore: its OriginalDisposeSafe stays callable)
    private bool hookTried;
    private volatile bool disposed;
    private volatile string hookError = "";

    // what the hook applies, made whole on the main thread and swapped in at once when it changes (null: the game's own light)
    private sealed class Settings
    {
        public float MinElevation;
        public float Amount;
        public bool TrueSun;   // (1.21.1 sun) True sun angle on (else only the smoothing: the game's own direction, smoothed)
        public bool Smooth;    // (1.21.1 sun) Smooth the sun's movement on
    }
    private volatile Settings? settings;
    private long renewedTick;   // when the plugin's update last renewed them (Environment.TickCount64; Volatile)

    private long hookCalls, writes;    // (Interlocked)
    private Vector3 gameLight;         // the game's own direction at the last hand-over (travel direction)
    private volatile bool haveGameLight;
    private volatile bool wroteLast;   // the last hand-over got our direction
    private long seenCalls;            // hookCalls at the last Apply
    private int applyWithoutCalls;     // Apply calls since the hand-over last ran

    // (1.21.1 sun) the smoothing's state: only the hook (the game's thread, the live environment's hand-overs) touches these
    private static readonly double TickSeconds = 1.0 / System.Diagnostics.Stopwatch.Frequency;
    private readonly SunGlide glide = new();    // the light Lightwarden writes
    private readonly SunGlide watch = new();    // the game's own light as the game made it: measured only (the status)
    private Settings? glideSettings;            // the settings of the last smoothed hand-over (others: a snap)
    private int glideMode;                      // 1 the moon (night), 2 the true sun, 3 the game's own sun
    private bool glideWrote;                    // the last hand-over got the smoothing's direction ...
    private Vector3 lastWrite;                  // ... this one
    private bool smoothing;                     // the smoothing ran at the last hand-over (else it starts watching again)
    private double watchStart, reportAt, stepClock = double.NaN;
    private float clockStep = float.NaN;        // the game's clock between its last two steps (Eorzea seconds)
    private long smoothWrites;                  // (Interlocked)
    // what the smoothing measured, made whole in the hook and swapped in at once, a few times a second (read by the status)
    private sealed class GlideReport
    {
        public double Made, WatchStart;                                // when (Stopwatch seconds); when it started watching
        public double Interval, MeanInterval, FrameTime, LastMove;     // the game's own light: its steps ...
        public float StepDegrees, ClockStep;
        public long Steps, Snaps;
        public bool WatchPass, Night;                                  // ... (moved every frame)
        public bool Glides, PassThrough;                               // the light written: ...
        public long GlideSteps, GlideSnaps;
    }
    private volatile GlideReport? report;

    // diagnostics
    public long Writes => Interlocked.Read(ref writes);
    public long SmoothWrites => Interlocked.Read(ref smoothWrites);   // (1.21.1 sun) hand-overs that got the smoothed direction
    public long HookCalls => Interlocked.Read(ref hookCalls);
    public string HookStatus { get; private set; } = "not installed (it's installed the first time True sun angle or Smooth the sun's movement is on)";
    public string HookError => hookError;
    public float GameElevation { get; private set; }
    public float SkyElevation { get; private set; } = float.NaN;
    /// <summary>0 = day, 1 = night, from the visible sun's height: full day from +4 degrees, full night
    /// below -8 (the clock's 6:00/18:00 light swap as a fallback when the sky position isn't known).</summary>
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
            // (plugin 1.23) the call is found by the game-memory self-test (probe env.handover: the signature below)
            if (!selfTest.Ok(GameFeature.SunHook)) throw new InvalidOperationException(selfTest.WhyOff(GameFeature.SunHook));
            var address = selfTest.Live("env.handover");
            if (address == 0) throw new InvalidOperationException("the game's light hand-over wasn't found");
            // (1.77.1) our own hook left by an earlier copy of the plugin (a rebuild while the game runs): Dalamud's Reloaded backend never
            // puts the function's first bytes back (HookLeftover.cs), so from the first rebuild on this refused, and True sun angle, the
            // smoothing and the overcast's raised light stayed off until the game was restarted (his captures of Nov 14, 13:50 on, and
            // Nov 15, 02:29: "doesn't start as expected", hand-overs 0). The chain is recognised link by link against the function's own
            // first two instructions (mov rax, rsp; mov [rax+10h], rbx: 7 bytes, what the hook's jump covers), as the feet's hook does;
            // anything else is refused as before.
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

    // the address's offset in the game's module, for the status (the scanner's search base can be its copy of the module)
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

    // right before the game turns +0x4F0 into its light's rotation: the game's own direction of this frame is there (its simulator
    // made it a moment ago); the true sun goes in its place by day
    private void BeforeHandOver(byte* env)
    {
        Interlocked.Increment(ref hookCalls);
        wroteLast = false;
        var s = settings;
        if (s == null || env == null) { smoothing = false; return; }
        if (Environment.TickCount64 - Volatile.Read(ref renewedTick) > SettingsStaleMs) { smoothing = false; return; }   // the plugin's update stopped: the game's light
        if ((nint)env != (nint)EnvManager.Instance()) return;              // only the game's own environment
        var light = (Vector3*)(env + LightOffset);
        var game = *light;
        if (!IsUnit(game)) { glideWrote = false; return; }
        // (1.21.1 sun) exactly what the smoothing wrote last frame, and not the game's own: the game didn't make its light this frame
        // (it does every frame, as far as is known); its last one, so the glide doesn't chase its own output
        if (s.Smooth && glideWrote && haveGameLight && game == lastWrite && lastWrite != gameLight) game = gameLight;
        gameLight = game;
        haveGameLight = true;
        var gameToward = Vector3.Normalize(-game);
        GameElevation = Elevation(gameToward);
        var dayTime = *(float*)(env + DayTimeOffset);
        var hours = dayTime / 3600f;
        var day = hours >= 6f && hours < 18f;   // the game lights with the moon 18:00-6:00
        if (s.Smooth) { SmoothHandOver(env, light, game, gameToward, dayTime, day, s); return; }   // (1.21.1 sun)
        smoothing = false;
        glideWrote = false;
        var lf = day ? Lift : NightLift;   // (1.36; (1.77 OV) at night 0 unless the moon is asked for)
        LiftedDegrees = 0f;
        if (!day && !(lf > 0f)) { UsedElevation = GameElevation; return; }
        var trueSun = day && s.TrueSun;   // ((1.77 OV) at night never the true sun: the moon is only lifted, as the game's own sun is)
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

    // (1.21.1 sun) Smooth the sun's movement: the direction that would be written now (by day with True sun angle the true sun, else the
    // game's own: its sun, or at night its moon) goes through the glide; a snap when the settings or the kind of light changed, or the
    // last hand-over didn't get the smoothed light. Never writes anything but a unit direction.
    private void SmoothHandOver(byte* env, Vector3* light, Vector3 game, Vector3 gameToward, float dayTime, bool day, Settings s)
    {
        var now = System.Diagnostics.Stopwatch.GetTimestamp() * TickSeconds;
        if (!smoothing) { smoothing = true; watchStart = now; reportAt = double.NegativeInfinity; }
        // how the game moves its own light (and its clock between two steps)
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
        // (1.36) the overcast light's lift, by day, on what the smoothing gives
        LiftedDegrees = 0f;
        var lf = day ? Lift : NightLift;   // ((1.77 OV) at night 0 unless the moon is asked for)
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

    // (1.21.1 sun) the measurement for the status, four times a second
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

    /// <summary>Called at the start of each game frame and right before each scene render: the settings for the hook, the night
    /// amount, the dawn/dusk fade.</summary>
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
        var isDay = Hours >= 6f && Hours < 18f;   // the game lights with the sun 6:00-18:00, the moon otherwise

        // --- how much night it is (day/night lighting values), from the visible sun
        {
            var skyNow = *(Vector3*)((byte*)env + SkySunOffset);
            SkyElevation = IsUnit(skyNow) ? Elevation(skyNow) : float.NaN;
            if (float.IsFinite(SkyElevation)) NightAmount = 1f - SmoothStep(-8f, 4f, SkyElevation);
            else
            {
                // half an Eorzea hour on each side of the swap
                var d = isDay ? MathF.Min(Hours - 6f, 18f - Hours) : -MathF.Min(MathF.Abs(Hours - 6f), MathF.Abs(Hours - 18f));
                NightAmount = 1f - SmoothStep(-0.5f, 0.5f, d);
            }
        }

        // --- direction: the hook applies it at the game's hand-over to the renderer
        var smooth = Smooth;   // (1.21.1 sun) the smoothing needs the hook too, with or without True sun angle
        if (Enabled || smooth || LiftOn)   // ((1.36) the overcast light's lift needs the hook too)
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
        if (!smooth) report = null;   // (1.21.1 sun) a fresh measurement when it's on again

        // --- dawn/dusk fade: only the fade amount is computed here; LightingControls applies
        // it to the sunlight/moonlight colours at the environment update (writing the derived
        // light colour at 0x500 has no visible effect)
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

    // (1.21.1 sun, review) the status: how long before it says the game's light is still, while nothing is measured yet (s); steps under
    // TinyDegrees or more often than every TinySeconds are far too small to see (the game's own: 0.003-0.004 degrees every 48.6 ms)
    private const double StillWaitUnmeasured = 20.0;
    private const float TinyDegrees = 0.01f;
    private const double TinySeconds = 0.1;

    /// <summary>(1.21.1 sun) Smooth the sun's movement, for the Lighting page: how the game moves its light (measured in the hand-over:
    /// the time between the changes of the game's own direction, and their size) and what that means.</summary>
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
            if (r.WatchPass)   // (1.21.1 sun, review: "about": at 20-32 fps the steps 1 or 2 frames apart are passed on too)
                return $"The game moves {what} about every frame (by {Deg(r.StepDegrees)} degrees): it's passed on as it is, and a stutter you see comes from elsewhere";
            if (r.StepDegrees < TinyDegrees || r.MeanInterval < TinySeconds)
            {
                // (1.21.1 sun, review) the game's own cadence: tiny steps; the smoothing can't be what changes a stutter
                var every = 1.0 / r.MeanInterval >= 1.5 ? $" (every {Secs(r.MeanInterval)})" : "";
                return $"The game moves {what} {PerSecond(r.MeanInterval)}, {Deg(r.StepDegrees)} degrees each time{every}: far too small to see, "
                    + $"so a stutter you see isn't {(r.Night ? "the moon's" : "the sun's")} steps. Lightwarden glides between them anyway.";
            }
            var frames = r.FrameTime > 0 ? $" ({(r.MeanInterval / r.FrameTime).ToString("0", Inv)} frames)" : "";
            var cs = MathF.Round(r.ClockStep, r.ClockStep >= 10f ? 0 : 2);   // (1.21.1 sun, review) rounded first: "1 Eorzea second", never "1 Eorzea seconds"
            var clock = !(cs > 0f) ? "" : $", its clock {cs.ToString("0.##", Inv)} Eorzea {(cs == 1f ? "second" : "seconds")} at a time";
            return $"The game moves {what} every {Secs(r.MeanInterval)}{frames} by {Deg(r.StepDegrees)} degrees{clock}; Lightwarden glides between, so long shadows creep instead of jumping";
        }
    }

    // (1.21.1 sun, review) how often, steady to read: to the nearest 5 from 10 a second up (the cadence, not the frames' jitter)
    private static string PerSecond(double interval)
    {
        var rate = 1.0 / interval;
        if (rate >= 10.0) return (Math.Round(rate / 5.0) * 5.0).ToString("0", Inv) + " times a second";
        if (rate >= 1.5) return Math.Round(rate).ToString("0", Inv) + " times a second";
        return "once every " + Secs(interval);
    }

    /// <summary>(1.21.1 sun) the smoothing's numbers.</summary>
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

    /// <summary>Plugin unloading: the hook out, and the game's own value back (the game makes it afresh next frame anyway).</summary>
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

// ==== SunGlide (plugin 1.21.1 sun): tests/sun121's make.py copies this class as it is, from the next line to the end line ====
/// <summary>(1.21.1 sun) Smooth the sun's movement, the pure part (no game memory: tests/sun121 runs it as it is). Fed once a frame
/// with the light's direction as it would be written now (the target, a unit vector) and the time (s, a real clock), it gives the
/// direction to write. When the target moves by a small step (the game moved its light), the light glides from where it is to the
/// new target over the measured time between the game's steps, so it trails the game by about one step and arrives before the
/// next one. It goes straight to the target on a big jump (over SnapDegrees, or that far behind: the time set, a zone change, a
/// cutscene, the moon/sun swap), on a step far bigger than the game's own (NudgeSteps of them: the time set by hand in small
/// steps), after a long gap between frames, when asked (the settings changed), and before the steps are measured; it gives the
/// target as it is when the game moves the light every frame (nothing to smooth) and once a glide is over (a still clock: exactly
/// the game's). A target that isn't a finite unit vector gives nothing to write and changes nothing. One instance per light, used
/// by one thread.</summary>
internal sealed class SunGlide
{
    public const float SnapDegrees = 2.5f;     // a step this big snaps: the time set, a zone change, a cutscene, the moon/sun swap
    public const float NudgeSteps = 8f;        // (1.21.1 sun, review) a step this many times the game's own (median) step snaps too: the time set by hand
    public const float NoiseDegrees = 1e-4f;   // a change smaller than this (from the last step) isn't a step of the game's (float noise)
    public const double MaxFrameGap = 0.5;     // no frame for this long (s): snap, and the step timing starts again
    public const double MaxInterval = 1.5;     // (1.21.1 sun, review) a step this long (s) after the last isn't measured: while its clock runs the game steps far more often (the time was held, or set by hand)
    public const double PassIn = 1.3, PassOut = 1.7;   // (1.21.1 sun, review) "every frame" from under 1.3 frames between steps (the mean) until over 1.7
    private const int History = 5;             // the glide's length and the steps' size: the medians of the last 5
    private const int MeanHistory = 16;        // (1.21.1 sun, review) the mean interval: the last 16 (steadier: for "every frame" and the status)
    private static readonly float NoiseChord = 2f * MathF.Sin(NoiseDegrees * MathF.PI / 360f);

    private bool started;
    private Vector3 current;                   // this frame's target
    private Vector3 stepTarget;                // the target at the game's last step
    private Vector3 from, to;                  // the glide: from where the light was at the step to the step's target
    private double glideStart, glideLength;    // glideLength 0: no glide (the light is the target)
    private double lastFrame, lastStep = double.NaN;
    private readonly double[] intervals = new double[History];
    private readonly float[] sizes = new float[History];
    private int recorded, next;
    private readonly double[] means = new double[MeanHistory];   // (1.21.1 sun, review)
    private int meanCount, meanNext;
    private bool pass;

    /// <summary>The time between the game's steps (s, the median of the last few): the glide's length; NaN until two steps in a row
    /// have been seen.</summary>
    public double Interval { get; private set; } = double.NaN;
    /// <summary>(1.21.1 sun, review) The mean time between the game's steps (s, the last 16, each at most 3 medians: a hitch isn't the
    /// cadence): steadier than the median, for "every frame" and the status; NaN until measured.</summary>
    public double MeanInterval { get; private set; } = double.NaN;
    /// <summary>The size of the game's steps (degrees, the median of the last few); NaN until measured.</summary>
    public float StepDegrees { get; private set; } = float.NaN;
    /// <summary>The time between frames (s, averaged); NaN until measured.</summary>
    public double FrameTime { get; private set; } = double.NaN;
    /// <summary>When the game last moved the light, by a step or a jump (the caller's clock, s); NaN before it first did.</summary>
    public double LastMoveTime { get; private set; } = double.NaN;
    public long Steps { get; private set; }    // the game's steps (glided, or passed on as they are)
    public long Snaps { get; private set; }    // the snaps after the first frame: jumps, gaps, asked
    /// <summary>The game moves the light (nearly) every frame: nothing to smooth, the target is written as it is. (1.21.1 sun, review)
    /// Decided on the mean interval with hysteresis (from under PassIn frames until over PassOut), so it doesn't flip when the game's
    /// steps land 1 or 2 frames apart (30-32 fps).</summary>
    public bool PassThrough => pass;
    /// <summary>The steps are measured and longer than a frame: the light glides between them.</summary>
    public bool Glides => Interval > 0 && !PassThrough;

    /// <summary>One frame: the target and the time; snap: straight to the target (the settings changed). False (nothing to write,
    /// nothing changed) for a target that isn't a finite unit vector; else the direction to write, a unit vector.</summary>
    public bool Step(double now, Vector3 target, bool snap, out Vector3 light)
    {
        light = default;
        if (!IsUnit(target)) return false;
        var dt = now - lastFrame;
        var gap = !started || !(dt >= 0) || dt > MaxFrameGap;   // the first frame, a clock going back (or NaN), a long pause
        if (!gap && dt > 0.001) FrameTime = double.IsNaN(FrameTime) ? dt : FrameTime + 0.1 * (dt - FrameTime);   // (two calls a frame: one frame)
        var at = started ? Position(now) : target;   // where the light is now
        lastFrame = now;
        current = target;
        if (gap || snap)
        {
            if (started) Snaps++;
            if (started && (target - stepTarget).Length() > NoiseChord) LastMoveTime = now;
            if (gap) lastStep = double.NaN;   // steps may have been missed: the next one starts the timing again
            started = true;
            stepTarget = target;
            glideLength = 0;
            light = target;
            return true;
        }
        if ((target - stepTarget).Length() > NoiseChord)
        {
            // the game moved the light
            var stepDegrees = AngleDegrees(stepTarget, target);
            var lagDegrees = AngleDegrees(at, target);
            stepTarget = target;
            LastMoveTime = now;
            if (StepDegrees > 0f && stepDegrees > NudgeSteps * StepDegrees + NoiseDegrees) lagDegrees = float.PositiveInfinity;   // (1.21.1 sun, review) far bigger than the game's own steps: the time set by hand
            if (stepDegrees > SnapDegrees || lagDegrees > SnapDegrees)
            {
                // a jump: straight there, and the step timing starts again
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
            else glideLength = 0;   // not measured yet, or the game moves it every frame: as the game
        }
        light = Position(now);
        if (!IsUnit(light)) { glideLength = 0; light = target; }   // (never anything but a unit direction)
        return true;
    }

    // the light at this time: on the glide, or (no glide, or it's over) this frame's target exactly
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
        Interval = i[(recorded - 1) / 2];   // (of an even count the lower middle: a glide rather shorter than the steps than longer)
        StepDegrees = s[(recorded - 1) / 2];
        // (1.21.1 sun, review) the mean of the last 16, and "every frame" from it with hysteresis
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
// ==== SunGlide end ====
