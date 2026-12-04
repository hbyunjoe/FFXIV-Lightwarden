using System.Diagnostics;
using System.Text;

namespace Lightwarden;

// Manual lighting controls. Everything is a multiplier on the game's own value, so time of day,
// weather and zone keep their character.
// Labels come from testing in game (2026-10-25), not from the community names:
//   EnvState + 0x48 (EnvManager 0x0A0): ambient (fill) strength   (community name: "ambient saturation")
//   EnvState + 0x4C (EnvManager 0x0A4): ambient tint, warm <-> cool (community name: "ambient temperature")
//   EnvState + 0x20 (EnvManager 0x078): sunlight colour
//   EnvState + 0x2C (EnvManager 0x084): moonlight colour
//
// How the game updates the live EnvState (EnvManager + 0x58), from a frame trace (2026-10-26):
//   - about once per Eorzea minute (~2.9 s) it copies a freshly computed TARGET state into the
//     live state with UpdateEnvironment(live, target) (the hooked function), and
//   - on every other frame it eases the live state toward that target by itself (about 2% per
//     frame at 42 fps), through a path we don't hook.
// Scaling only the live state therefore drifted back to the game's value within ~2 s and snapped
// down again at the next copy: the "sudden darkening" (plugin 0.8 and 0.9).
// The target itself is refreshed by UpdateEnvironment(target, source) on every frame, and the game
// alternates between two target buffers. Fix (plugin 0.9.2): learn the target buffers (the sources
// of the copies into the live state) and scale every fresh copy into them, so the game's own
// easing settles on our values. Buffers we scaled are remembered with the values we wrote; a copy
// out of one of them is already scaled and is never scaled again.
//
// Plugin 0.28: moving between areas of a zone at night sometimes showed the game's full moonlight for a
// few seconds, then a sudden drop to the user's value. A new area eases the light toward target buffers
// Lightwarden hadn't learned yet (or had forgotten: there were 4 slots, replaced in turn), and it only
// learned them at the next copy out of them into the live state, every 2-3 s. Now 8 slots, least recently
// used replaced first, and a target is also learned from the ease itself: at the start of each frame, if
// the live block moved by a x (T - L) toward a buffer the game copied fresh values into during the last
// frame (two frames in a row), that buffer is a target, and its next fresh copy is scaled.
internal sealed unsafe class LightingControls
{
    private const int LightingStart = 0x20;   // EnvLighting block inside EnvState
    private const int LightingFloats = 16;    // 0x40 bytes
    private const int AmbientStrength = 0x48, AmbientTint = 0x4C, Sunlight = 0x20, Moonlight = 0x2C;
    private const int AmbientIndex = (AmbientStrength - LightingStart) / 4;
    private const int MoonIndex = (Moonlight - LightingStart) / 4;
    private const int FillColour = 0x38;      // EnvState + 0x38 (EnvManager 0x090): "ambient colour", 0 in most zones
    private const int FillIndex = (FillColour - LightingStart) / 4;

    public bool BuildVerified;
    public bool Enabled;
    public float AmbientStrengthScale = 1f;
    public float ShadowCoolness = 1f;          // multiplier on the tint value: < 1 warmer, > 1 cooler
    public float MoonlightScale = 1f;          // multiplier on the moonlight colour (the light at night)
    public float SunlightScale = 1f;           // multiplier on the sunlight colour (area lighting)
    public bool Smooth;
    public float SmoothSeconds = 1.5f;
    public float DawnDuskScale = 1f;           // from SunAngle (Smooth dawn and dusk)
    public float WeatherSunScale = 1f;         // (1.32) from the overcast light: the sun's light under cloud (1: as it is). On whether or not Enabled
    public float WeatherMoonScale = 1f;        // (1.77 OV) ... the moon's, with "At night, the moon too" (1: as it is). The same
    public bool TestSunMoonOff;                // "what lights this place" tests (not saved)
    public bool TestFillOff;

    private readonly float[] smoothed = new float[LightingFloats];
    private bool haveSmoothed;
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private double lastTime;

    // the game's own block (from its last copy into the live state) and what we wrote over it
    private readonly float[] gameBlock = new float[LightingFloats];
    private readonly float[] writtenBlock = new float[LightingFloats];
    private bool haveWritten;

    // the target buffers the game eases toward (sources of its copies into the live state)
    private sealed class Target
    {
        public nint Ptr;
        public readonly float[] Game = new float[LightingFloats];
        public readonly float[] Written = new float[LightingFloats];
        public bool Scaled;          // buffer holds Written (our values) instead of Game
        public long LastUsed;        // frame it was last copied from, copied into or learned
    }
    private readonly Target[] targets = { new(), new(), new(), new(), new(), new(), new(), new() };
    private Target? copySource;     // set before a copy whose source holds our scaled values

    // buffers the game copied fresh values into during this frame that aren't known targets (ease detection)
    private const int MaxCandidates = 8;
    private readonly nint[] candPtr = new nint[MaxCandidates];
    private readonly float[][] candBlock = { new float[16], new float[16], new float[16], new float[16], new float[16], new float[16], new float[16], new float[16] };
    private int candCount;
    private readonly float[] livePrev = new float[LightingFloats];
    private bool haveLivePrev;
    private nint easeSeen;          // candidate the live eased toward last frame (learned when seen twice in a row)
    public long LearnedByCopy { get; private set; }
    public long LearnedByEase { get; private set; }
    public long Evictions { get; private set; }

    // per-frame bookkeeping (trace)
    private int liveCallsThisFrame, otherCallsThisFrame, taintedCopiesThisFrame;
    private float liveAtFrameStart = float.NaN, liveAtScene = float.NaN, targetAtFrameStart = float.NaN;
    private float moonAtFrameStart = float.NaN, moonAtScene = float.NaN;
    private int unknownLiveCopiesThisFrame, rewrittenThisFrame;
    private uint lastFromLow;
    private float lastTargetAmbient = float.NaN;

    public float GameAmbient { get; private set; }
    public float GameTint { get; private set; }
    public long Updates { get; private set; }
    public long OtherCopies { get; private set; }
    public long TargetScaled { get; private set; }
    public long TargetReused { get; private set; }
    private Target? Find(byte* p) { foreach (var t in targets) if (t.Ptr == (nint)p && p != null) return t; return null; }

    private long frameIndex;

    // ---- frame hooks (trace only) ----

    /// <summary>Start of each game frame (Framework.Update).</summary>
    public void FrameStart(byte* live)
    {
        // learn a target the live state eased toward during the frame that just ended (before the counters reset)
        if (live != null && Active) DetectEaseTarget(live);
        else easeSeen = 0;
        candCount = 0;
        if (live != null) { ReadBlock(live, livePrev); haveLivePrev = true; } else haveLivePrev = false;
        frameIndex++;
        liveCallsThisFrame = otherCallsThisFrame = taintedCopiesThisFrame = unknownLiveCopiesThisFrame = rewrittenThisFrame = 0;
        liveAtScene = float.NaN; moonAtScene = float.NaN;
        liveAtFrameStart = live != null ? *(float*)(live + AmbientStrength) : float.NaN;
        moonAtFrameStart = live != null ? *(float*)(live + Moonlight) : float.NaN;
        // the target value is recorded when the game touches the buffer (never read through an old
        // pointer here: the buffer may be gone after a zone change)
        targetAtFrameStart = lastTargetAmbient;
        if (live == null) { haveWritten = false; foreach (var t in targets) { t.Ptr = 0; t.Scaled = false; t.LastUsed = 0; } }
    }


    // a free slot, else the least recently used one
    private Target Register(nint p)
    {
        var pick = targets[0];
        foreach (var t in targets)
        {
            if (t.Ptr == 0) { pick = t; break; }
            if (t.LastUsed < pick.LastUsed) pick = t;
        }
        if (pick.Ptr != 0) Evictions++;
        pick.Ptr = p; pick.Scaled = false; pick.LastUsed = frameIndex;
        return pick;
    }

    // The live block moved from livePrev to l during the last frame without a hooked copy into it: the game's
    // own ease, l = livePrev + a (T - livePrev) with a ~ 0.02. If T is one of the buffers it copied fresh
    // values into during that frame (unknown to us), that buffer is a target. Only remembered here; its next
    // fresh copy (in the hook, where the memory is certainly valid) gets scaled. Never written from here: the
    // buffer may be a temporary on the game's stack.
    private void DetectEaseTarget(byte* live)
    {
        var seen = easeSeen;
        easeSeen = 0;
        if (!haveLivePrev || liveCallsThisFrame > 0 || candCount == 0) return;
        var l = (float*)(live + LightingStart);
        double dd = 0;
        for (var i = 0; i < LightingFloats; i++)
        {
            var d = (double)l[i] - livePrev[i];
            if (!double.IsFinite(d)) return;
            dd += d * d;
        }
        if (dd < 1e-12) return;   // not moving
        var best = -1;
        var bestRes = double.MaxValue;
        for (var c = 0; c < candCount; c++)
        {
            var cb = candBlock[c];
            double de = 0, ee = 0;
            var ok = true;
            for (var i = 0; i < LightingFloats; i++)
            {
                var e = (double)cb[i] - livePrev[i];
                if (!double.IsFinite(e)) { ok = false; break; }
                de += ((double)l[i] - livePrev[i]) * e;
                ee += e * e;
            }
            if (!ok || ee < 1e-10) continue;
            var a = de / ee;
            if (a < 0.002 || a > 0.5) continue;
            double res = 0;
            for (var i = 0; i < LightingFloats; i++)
            {
                var r = ((double)l[i] - livePrev[i]) - a * ((double)cb[i] - livePrev[i]);
                res += r * r;
            }
            res /= dd;
            if (res < bestRes) { bestRes = res; best = c; }
        }
        if (best < 0 || bestRes > 0.03) return;
        var p = candPtr[best];
        if (p != seen) { easeSeen = p; return; }   // twice in a row before trusting it
        var t = Find((byte*)p);
        if (t != null) { t.LastUsed = frameIndex; return; }
        t = Register(p);
        for (var i = 0; i < LightingFloats; i++) t.Game[i] = candBlock[best][i];
        LearnedByEase++;
    }

    /// <summary>Right before the world-scene render.</summary>
    public void BeforeScene(byte* live)
    {
        if (live != null) { liveAtScene = *(float*)(live + AmbientStrength); moonAtScene = *(float*)(live + Moonlight); }
    }

    // ---- the game's environment copies ----

    private bool Active => BuildVerified && (Enabled || DawnDuskScale < 1f || TestSunMoonOff || TestFillOff || WeatherSun < 1f || WeatherMoon < 1f);
    private float WeatherSun => float.IsFinite(WeatherSunScale) ? Math.Clamp(WeatherSunScale, 0f, 1f) : 1f;   // (1.32)
    private float WeatherMoon => float.IsFinite(WeatherMoonScale) ? Math.Clamp(WeatherMoonScale, 0f, 1f) : 1f;   // (1.77 OV)

    /// <summary>The game's own lighting block (16 floats from EnvState + 0x20) as of its last copy into the live state.</summary>
    public float GameValue(int index) => index >= 0 && index < LightingFloats ? gameBlock[index] : float.NaN;

    /// <summary>Before any call of UpdateEnvironment(to, from).</summary>
    public void BeforeEnvCall(byte* to, byte* from, byte* live)
    {
        copySource = null;
        if (live == null) return;
        if (to == live) liveCallsThisFrame++;
        else { otherCallsThisFrame++; OtherCopies++; }
        var src = Find(from);
        if (src != null) src.LastUsed = frameIndex;
        if (src != null && src.Scaled)
        {
            if (Matches(from, src.Written)) { copySource = src; taintedCopiesThisFrame++; TargetReused++; }
            else { src.Scaled = false; rewrittenThisFrame++; }   // rewritten by the game in the meantime (not through the hook)
        }
    }

    /// <summary>After any call of UpdateEnvironment(to, from).</summary>
    public void AfterEnvCall(byte* to, byte* from, byte* live)
    {
        var src = copySource;
        copySource = null;
        if (live == null || to == null) return;

        if (to == live)
        {
            lastFromLow = (uint)((ulong)from & 0xFFFFFFFF);
            if (src != null)
            {
                // the live state just received our scaled target: already scaled
                Updates++;
                for (var i = 0; i < LightingFloats; i++) gameBlock[i] = src.Game[i];
                GameAmbient = gameBlock[AmbientIndex];
                GameTint = gameBlock[(AmbientTint - LightingStart) / 4];
                if (Active) { ReadBlock(live, writtenBlock); haveWritten = true; }
                else { Write(live, src.Game); haveWritten = false; }
            }
            else Apply(live);
            // remember the source as a target buffer and scale it (the game eases toward it)
            if (from != null && from != live)
            {
                var t = Find(from);
                if (t == null) { t = Register((nint)from); LearnedByCopy++; unknownLiveCopiesThisFrame++; }
                t.LastUsed = frameIndex;
                if (src == null) ScaleTarget(t, from);
            }
            return;
        }

        // a copy into one of the target buffers: keep it scaled
        var dst = Find(to);
        if (dst == null)
        {
            // not a known target: remember its fresh values, in case the live state turns out to ease toward it
            if (src == null && Active) RememberCandidate(to);
            return;
        }
        dst.LastUsed = frameIndex;
        if (src != null)
        {
            // copied from another scaled target: already scaled, same real values
            for (var i = 0; i < LightingFloats; i++) dst.Game[i] = src.Game[i];
            if (Active) { ReadBlock(to, dst.Written); dst.Scaled = true; }
            else { Write(to, src.Game); dst.Scaled = false; }
        }
        else ScaleTarget(dst, to);
    }

    // a target buffer holds fresh game values: remember them and write the scaled version
    private void ScaleTarget(Target t, byte* p)
    {
        ReadBlock(p, t.Game);
        t.Scaled = false;
        lastTargetAmbient = t.Game[AmbientIndex];
        if (!Active) return;
        for (var i = 0; i < LightingFloats; i++) t.Written[i] = t.Game[i];
        ScaleBlock(t.Written);
        Write(p, t.Written);
        t.Scaled = true;
        TargetScaled++;
    }

    // ---- (plugin 1.171.2) the game's ease of one environment state toward another (EnvHook's second hook) ----
    // Besides its copies (UpdateEnvironment, hooked) the game eases a state toward another in place: (1 - t) x to + t x from, value by
    // value. The live state eases toward its target that way: that is how our values settle, and it is left alone. While the weather
    // changes, the environment set's own state (the target the live state copies from) eases toward its fresh values the same way; it held
    // our scaled values, so the ease mixed them into its fresh ones, and the next copy into the live state took the mix for the game's
    // own and scaled it again. Each round took the sun and moon down by their factor once more: to a thousandth of their light within a
    // quarter of a second (his recording of Dec 1 20:00, a weather change at midnight under cloud: the light near nothing for the change's
    // 20 s, 00:00 to 00:06.9 Eorzea time, back at its end). Now, before an ease into anything but the live state, the game's own values go
    // back into the buffers we scaled (to, and from), so it eases its own values; after it, to's result is its fresh values, scaled once,
    // and from gets ours back. A buffer the game rewrote since we wrote it holds its own values: left as it is.
    private Target? easeTo, easeFrom;
    public long EaseKept { get; private set; }

    /// <summary>Before the game's ease of 'to' toward 'from'. True: AfterEase must run after it.</summary>
    public bool BeforeEase(byte* to, byte* from, byte* live)
    {
        easeTo = easeFrom = null;
        if (live == null || to == null || to == live) return false;
        var t = Find(to);
        if (t != null && t.Scaled && Matches(to, t.Written)) { Write(to, t.Game); easeTo = t; }
        if (from != null && from != live && from != to)
        {
            var f = Find(from);
            if (f != null && f.Scaled && Matches(from, f.Written)) { Write(from, f.Game); easeFrom = f; }
        }
        return easeTo != null || easeFrom != null;
    }

    /// <summary>After the game's ease of 'to' toward 'from' (when BeforeEase returned true).</summary>
    public void AfterEase(byte* to, byte* from)
    {
        var t = easeTo;
        var f = easeFrom;
        easeTo = easeFrom = null;
        EaseKept++;
        if (f != null)
        {
            f.LastUsed = frameIndex;
            if (Active) Write(from, f.Written);   // its own values were only read: ours back
            else f.Scaled = false;                // (the controls went off meanwhile: the game's values stay)
        }
        if (t != null) { t.LastUsed = frameIndex; ScaleTarget(t, to); }   // the game's eased values: the buffer's fresh ones, scaled once
    }

    private void RememberCandidate(byte* to)
    {
        var slot = -1;
        for (var c = 0; c < candCount; c++) if (candPtr[c] == (nint)to) { slot = c; break; }
        if (slot < 0)
        {
            if (candCount >= MaxCandidates) return;
            slot = candCount++;
            candPtr[slot] = (nint)to;
        }
        ReadBlock(to, candBlock[slot]);
    }

    private void ScaleBlock(float[] b)
    {
        if (Enabled)
        {
            Mul(b, AmbientIndex, 1, AmbientFactor);
            Mul(b, (AmbientTint - LightingStart) / 4, 1, TintFactor);
        }
        var sun = SunFactor;
        if (sun != 1f) Mul(b, (Sunlight - LightingStart) / 4, 3, sun);
        var moon = MoonFactor;
        if (moon != 1f) Mul(b, (Moonlight - LightingStart) / 4, 3, moon);
        if (TestFillOff) Mul(b, FillIndex, 3, 0f);
    }

    // the user's multipliers, never negative (plugin 0.62.x: a value typed past a slider's end with Ctrl+click could write
    // negative light into the game's EnvState); 0..4 like the sun and moon factors below
    private float AmbientFactor => float.IsFinite(AmbientStrengthScale) ? Math.Clamp(AmbientStrengthScale, 0f, 4f) : 1f;
    private float TintFactor => float.IsFinite(ShadowCoolness) ? Math.Clamp(ShadowCoolness, 0f, 4f) : 1f;
    private float MoonFactor => TestSunMoonOff ? 0f : (Enabled ? Math.Clamp(MoonlightScale, 0f, 4f) : 1f) * DawnDuskScale * WeatherMoon;   // ((1.77 OV) x 1 unless asked)
    private float SunFactor => TestSunMoonOff ? 0f : (Enabled ? Math.Clamp(SunlightScale, 0f, 4f) : 1f) * DawnDuskScale * WeatherSun;

    private static void Mul(float[] b, int index, int count, float factor)
    {
        for (var i = index; i < index + count; i++)
            if (float.IsFinite(b[i])) b[i] *= factor;
    }

    /// <summary>The game has just written a fresh EnvState into the live state.</summary>
    private void Apply(byte* state)
    {
        Updates++;
        haveWritten = false;
        var lighting = (float*)(state + LightingStart);
        for (var i = 0; i < LightingFloats; i++) gameBlock[i] = lighting[i];
        GameAmbient = *(float*)(state + AmbientStrength);
        GameTint = *(float*)(state + AmbientTint);

        var now = clock.Elapsed.TotalSeconds;
        var dt = now - lastTime;
        lastTime = now;

        if (!Active) { haveSmoothed = false; return; }

        // 1. ease the whole lighting block toward the game's target (hides sudden swaps);
        //    snap after long pauses (loading, zone change) so we never ease from stale values.
        //    The game copies about once per Eorzea minute (~2.9 s), so allow gaps up to 5 s.
        if (Enabled && Smooth && SmoothSeconds > 0.01f && haveSmoothed && dt is > 0 and < 5.0)
        {
            var a = (float)(1.0 - Math.Exp(-dt / SmoothSeconds));
            for (var i = 0; i < LightingFloats; i++)
            {
                var goal = lighting[i];
                if (!float.IsFinite(goal) || !float.IsFinite(smoothed[i])) { smoothed[i] = goal; continue; }
                smoothed[i] += (goal - smoothed[i]) * a;
                lighting[i] = smoothed[i];
            }
        }
        else
        {
            for (var i = 0; i < LightingFloats; i++) smoothed[i] = lighting[i];
            haveSmoothed = true;
        }

        // 2. the user's multipliers (on the eased values)
        if (Enabled)
        {
            Scale(state + AmbientStrength, 1, AmbientFactor);
            Scale(state + AmbientTint, 1, TintFactor);
        }

        // 3. dawn/dusk: fade sun and moon light out around the 6:00 / 18:00 swap; the sun/moon multipliers
        var sun = SunFactor;
        if (sun != 1f) Scale(state + Sunlight, 3, sun);
        var moon = MoonFactor;
        if (moon != 1f) Scale(state + Moonlight, 3, moon);
        if (TestFillOff) Scale(state + FillColour, 3, 0f);

        for (var i = 0; i < LightingFloats; i++) writtenBlock[i] = lighting[i];
        haveWritten = true;
    }

    /// <summary>Plugin unloading: give the game its target values back.</summary>
    public void Release(byte* live)
    {
        // only the live state is put back (it always exists while the environment is loaded); the
        // target buffers are rewritten by the game every frame, so they're left alone
        if (live != null && haveWritten && Matches(live, writtenBlock)) Write(live, gameBlock);
        foreach (var t in targets) { t.Ptr = 0; t.Scaled = false; }
        haveWritten = false;
    }

    private static bool Matches(byte* state, float[] block)
    {
        var l = (float*)(state + LightingStart);
        for (var i = 0; i < LightingFloats; i++)
            if (BitConverter.SingleToInt32Bits(l[i]) != BitConverter.SingleToInt32Bits(block[i])) return false;
        return true;
    }

    private static void ReadBlock(byte* state, float[] block)
    {
        var l = (float*)(state + LightingStart);
        for (var i = 0; i < LightingFloats; i++) block[i] = l[i];
    }

    private static void Write(byte* state, float[] block)
    {
        var l = (float*)(state + LightingStart);
        for (var i = 0; i < LightingFloats; i++) l[i] = block[i];
    }

    private static void Scale(byte* p, int count, float factor)
    {
        var f = (float*)p;
        for (var i = 0; i < count; i++)
            if (float.IsFinite(f[i])) f[i] *= factor;
    }
}
