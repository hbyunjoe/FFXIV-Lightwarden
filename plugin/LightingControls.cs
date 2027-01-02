using System.Diagnostics;
using System.Text;

namespace Lightwarden;

internal sealed unsafe class LightingControls
{
    private const int LightingStart = 0x20;
    private const int LightingFloats = 16;
    private const int AmbientStrength = 0x48, AmbientTint = 0x4C, Sunlight = 0x20, Moonlight = 0x2C;
    private const int AmbientIndex = (AmbientStrength - LightingStart) / 4;
    private const int MoonIndex = (Moonlight - LightingStart) / 4;
    private const int FillColour = 0x38;
    private const int FillIndex = (FillColour - LightingStart) / 4;

    public bool BuildVerified;
    private bool enabled;
    public bool Enabled { get => enabled; set { if (value != enabled) haveSmoothed = false; enabled = value; } }
    public float AmbientStrengthScale = 1f;
    public float ShadowCoolness = 1f;
    public float MoonlightScale = 1f;
    public float SunlightScale = 1f;
    public bool Smooth;
    public float SmoothSeconds = 1.5f;
    public float DawnDuskScale = 1f;
    public float WeatherSunScale = 1f;
    public float WeatherMoonScale = 1f;
    public bool TestSunMoonOff;
    public bool TestFillOff;

    private readonly float[] smoothed = new float[LightingFloats];
    private bool haveSmoothed;
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private double lastTime;

    private readonly float[] gameBlock = new float[LightingFloats];
    private readonly float[] writtenBlock = new float[LightingFloats];
    private bool haveWritten;

    private sealed class Target
    {
        public nint Ptr;
        public readonly float[] Game = new float[LightingFloats];
        public readonly float[] Written = new float[LightingFloats];
        public bool Scaled;
        public long LastUsed;
    }
    private readonly Target[] targets = { new(), new(), new(), new(), new(), new(), new(), new() };
    private Target? copySource;

    private const int MaxCandidates = 8;
    private readonly nint[] candPtr = new nint[MaxCandidates];
    private readonly float[][] candBlock = { new float[16], new float[16], new float[16], new float[16], new float[16], new float[16], new float[16], new float[16] };
    private int candCount;
    private readonly float[] livePrev = new float[LightingFloats];
    private bool haveLivePrev;
    private nint easeSeen;
    public long LearnedByCopy { get; private set; }
    public long LearnedByEase { get; private set; }
    public long Evictions { get; private set; }

    private int liveCallsThisFrame, otherCallsThisFrame, taintedCopiesThisFrame;
    private float liveAtFrameStart = float.NaN, liveAtScene = float.NaN, targetAtFrameStart = float.NaN;
    private float moonAtFrameStart = float.NaN, moonAtScene = float.NaN;
    private float lastSceneAmbient = float.NaN;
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

    /// <summary>Start of each game frame (Framework.Update).</summary>
    public void FrameStart(byte* live)
    {
        if (live != null && Active) DetectEaseTarget(live);
        else easeSeen = 0;
        candCount = 0;
        if (live != null) { ReadBlock(live, livePrev); haveLivePrev = true; } else haveLivePrev = false;
        frameIndex++;
        liveCallsThisFrame = otherCallsThisFrame = taintedCopiesThisFrame = unknownLiveCopiesThisFrame = rewrittenThisFrame = 0;
        liveAtScene = float.NaN; moonAtScene = float.NaN;
        liveAtFrameStart = live != null ? *(float*)(live + AmbientStrength) : float.NaN;
        moonAtFrameStart = live != null ? *(float*)(live + Moonlight) : float.NaN;
        targetAtFrameStart = lastTargetAmbient;
        if (live == null) { haveWritten = false; foreach (var t in targets) { t.Ptr = 0; t.Scaled = false; t.LastUsed = 0; } }
    }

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
        if (dd < 1e-12) return;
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
        if (p != seen) { easeSeen = p; return; }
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
        lastSceneAmbient = liveAtScene;
    }

    private bool Active => BuildVerified && (Enabled || DawnDuskScale < 1f || TestSunMoonOff || TestFillOff || WeatherSun < 1f || WeatherMoon < 1f);
    private float WeatherSun => float.IsFinite(WeatherSunScale) ? Math.Clamp(WeatherSunScale, 0f, 1f) : 1f;
    private float WeatherMoon => float.IsFinite(WeatherMoonScale) ? Math.Clamp(WeatherMoonScale, 0f, 1f) : 1f;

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
            else { src.Scaled = false; rewrittenThisFrame++; }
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
                Updates++;
                for (var i = 0; i < LightingFloats; i++) gameBlock[i] = src.Game[i];
                GameAmbient = gameBlock[AmbientIndex];
                GameTint = gameBlock[(AmbientTint - LightingStart) / 4];
                if (Active) { ReadBlock(live, writtenBlock); haveWritten = true; }
                else { Write(live, src.Game); haveWritten = false; }
            }
            else Apply(live);
            if (from != null && from != live)
            {
                var t = Find(from);
                if (t == null) { t = Register((nint)from); LearnedByCopy++; unknownLiveCopiesThisFrame++; }
                t.LastUsed = frameIndex;
                if (src == null) ScaleTarget(t, from);
            }
            return;
        }

        var dst = Find(to);
        if (dst == null)
        {
            if (src == null && Active) RememberCandidate(to);
            return;
        }
        dst.LastUsed = frameIndex;
        if (src != null)
        {
            for (var i = 0; i < LightingFloats; i++) dst.Game[i] = src.Game[i];
            if (Active) { ReadBlock(to, dst.Written); dst.Scaled = true; }
            else { Write(to, src.Game); dst.Scaled = false; }
        }
        else ScaleTarget(dst, to);
    }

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

    private Target? easeTo, easeFrom;
    public long EaseKept { get; private set; }

    /// <summary>Before the game's ease of 'to' toward 'from'.</summary>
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
            if (Active) Write(from, f.Written);
            else f.Scaled = false;
        }
        if (t != null) { t.LastUsed = frameIndex; ScaleTarget(t, to); }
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

    private float AmbientFactor => float.IsFinite(AmbientStrengthScale) ? Math.Clamp(AmbientStrengthScale, 0f, 4f) : 1f;
    /// <summary>(Dec 15, skin follows the fill) The live ambient strength the game lit the last scene with (kept across frames; NaN: none read).</summary>
    internal float SceneAmbient => lastSceneAmbient;
    /// <summary>(Dec 15) The fill in effect at the last scene.</summary>
    internal float SceneFill => float.IsFinite(lastSceneAmbient) && float.IsFinite(GameAmbient) && GameAmbient > 1e-4f ? lastSceneAmbient / GameAmbient : float.NaN;
    private float TintFactor => float.IsFinite(ShadowCoolness) ? Math.Clamp(ShadowCoolness, 0f, 4f) : 1f;
    private float MoonFactor => TestSunMoonOff ? 0f : (Enabled ? Math.Clamp(MoonlightScale, 0f, 4f) : 1f) * DawnDuskScale * WeatherMoon;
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

        if (Enabled)
        {
            Scale(state + AmbientStrength, 1, AmbientFactor);
            Scale(state + AmbientTint, 1, TintFactor);
        }

        var sun = SunFactor;
        if (sun != 1f) Scale(state + Sunlight, 3, sun);
        var moon = MoonFactor;
        if (moon != 1f) Scale(state + Moonlight, 3, moon);
        if (TestFillOff) Scale(state + FillColour, 3, 0f);

        for (var i = 0; i < LightingFloats; i++) writtenBlock[i] = lighting[i];
        haveWritten = true;
    }

    /// <summary>Plugin unloading.</summary>
    public void Release(byte* live)
    {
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
