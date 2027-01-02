using System;
using System.IO.MemoryMappedFiles;
using System.Threading;
using System.Numerics;

namespace Lightwarden;

internal sealed unsafe class AtmosBridge : IDisposable
{
    public const string MappingName = @"Local\Lightwarden.Atmos.v1";
    private const uint Magic = 0x5441574C;
    private const uint Version = 1;
    private const int Size = 4096;

    private MemoryMappedFile? file;
    private MemoryMappedViewAccessor? view;
    private byte* ptr;
    private bool failed;

    private bool Ensure()
    {
        if (ptr != null) return true;
        if (failed) return false;
        try
        {
            file = MemoryMappedFile.CreateOrOpen(MappingName, Size, MemoryMappedFileAccess.ReadWrite);
            view = file.CreateViewAccessor(0, Size, MemoryMappedFileAccess.ReadWrite);
            byte* p = null;
            view.SafeMemoryMappedViewHandle.AcquirePointer(ref p);
            ptr = p;
            *(uint*)(ptr + AtmosLayout.Fog.Magic) = Magic;
            *(uint*)(ptr + AtmosLayout.Fog.Version) = Version;
            return true;
        }
        catch
        {
            failed = true;
            return false;
        }
    }

    public struct FogExtra
    {
        public bool Stage3;
        public float DensMul;
        public float Mist;
        public float MistLevel;
        public float MistHeight;
        public float HazeSun;
        public bool HazeSunCompare;
        public float SkyHue;
        public bool SkyHueCompare;
        public uint MistFixes;
        public float MistGround;
        public float Noise;
        public float NoiseSize;
        public float Drift;
        public int Wind;
        public float WindX, WindZ;
        public float GameShafts;
        public bool Glows;
        public bool ShaftsStrength2;
        public bool ShadeView;
        public bool SpellLight, SpellLightCompare, SpellLightView;
        public float SpellLightStrength;
        public bool SpellPush, SpellPushHeat, SpellPushView;
        public float SpellPushStrength;
        public bool SpellPushLog;
        public bool SpellTest;
        public bool SpellLightScale2;
        public float GlowBright;
        public bool Transparents;
        public bool Effects;
        public bool EffectsLit;
        public float EffectsLamps;
        public float EffectsShade;
        public bool PrecipLit;
        public float PrecipLamps;
        public float PrecipShade;
        public uint SnowWord;
        public bool HistoryClamp;
        public float ClampWidth;
        public int MissSamples;
        public bool JumpTest;
        public float JumpMetres;
        public float JumpDegrees;
        public bool Smooth;
        public bool LampBake;
        public bool SmokeLit;
        public bool SmokeView;
        public float SmokeLamps;
        public float SmokeShade;
        public float SmokeOwn;
        public uint[]? SmokeDeny;
        public uint[]? SmokeAllow;
        public bool GlowFade;
        public float GlowStrength;
        public uint[]? GlowDeny;
        public bool DustFog;
        public bool GlowShape, GlowShapeCompare;
        public float GlowShapeTight, GlowShapeBright;
        public bool SmokeSelf;
        public float SmokeSelfStrength;
        public bool ThinSkip;
        public float ThinBelow;
        public bool Rolling;
        public float RollStrength, RollSize, RollSpeed;
        public bool Pools;
        public float PoolStrength, PoolFill, PoolWater, PoolReach;
    }

    public void PublishMistPlayer(float d) => Volatile.Write(ref *(float*)(ptr + AtmosLayout.FogFixes.PlayerDist), float.IsFinite(d) ? Math.Clamp(d, 0f, 100f) : 0f);

    private static uint SpellBits(in FogExtra x)
    {
        static uint Q(float v) => (uint)Math.Clamp((int)MathF.Round((float.IsFinite(v) ? v : 0f) * 8f), 0, 31);
        static uint Q2(float v) => (uint)Math.Clamp((int)MathF.Round((float.IsFinite(v) ? v : 0f) * 2f), 0, 31);
        return (x.ShaftsStrength2 ? 1u << 7 : 0u) | (x.ShadeView ? 1u << 12 : 0u)
            | (x.SpellLight ? (1u << 13) | (x.SpellLightCompare ? 1u << 14 : 0u) | (x.SpellLightView ? 1u << 15 : 0u)
                | ((x.SpellLightScale2 ? Q2(x.SpellLightStrength) : Q(Math.Min(x.SpellLightStrength, 3.875f))) << 16)
                | (x.SpellTest ? 1u << 29 : 0u) | (x.SpellLightScale2 ? 1u << 30 : 0u) : 0u)
            | (x.SpellLight && x.SpellPush ? (1u << 21) | ((x.SpellPushLog ? PushLogCode(x.SpellPushStrength) : Q(Math.Min(x.SpellPushStrength, 3.875f))) << 22)
                | (x.SpellPushLog ? 1u << 31 : 0u) | (x.SpellPushHeat ? 1u << 27 : 0u) | (x.SpellPushView ? 1u << 28 : 0u) : 0u);
    }

    public static uint PushLogCode(float s)
    {
        if (!float.IsFinite(s) || s < 0.13f) return 0u;
        return (uint)Math.Clamp((int)MathF.Round(9f + 22f * MathF.Log(Math.Min(s, 40f)) / MathF.Log(40f)), 1, 31);
    }
    public static float PushLogValue(uint k) => k == 0u ? 0f : Math.Clamp(MathF.Pow(40f, ((float)Math.Min(k, 31u) - 9f) / 22f), 0f, 40f);

    public void PublishFog(bool on, bool compare, int debug, int quality, float shadow, float haze, float hazeBright,
        float hazeG, float hazeAmbient, float reach, float history, bool lamps, bool lampShadows, float lampBright, float lampG, float lampNear,
        in FogExtra x)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.Fog.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(ulong*)(ptr + AtmosLayout.Fog.PluginTick) = (ulong)Environment.TickCount64;
        *(uint*)(ptr + AtmosLayout.Fog.FogFlags) = (on ? 1u : 0u) | (compare ? 2u : 0u) | (lamps ? 8u : 0u) | (lampShadows ? 16u : 0u)
            | (x.Glows ? 32u : 0u)
            | (x.Transparents ? 64u : 0u)
            | (x.Effects ? 128u : 0u)
            | (x.EffectsLit ? 2048u : 0u)
            | (x.PrecipLit ? 4096u : 0u)
            | ((uint)Math.Clamp(debug, 0, 4) << 8);
        *(float*)(ptr + AtmosLayout.Fog.FogGlow) = Math.Clamp(x.GlowBright, 0f, 8f);
        *(float*)(ptr + AtmosLayout.Fog.FxLightLamps) = Math.Clamp(x.EffectsLamps, 0f, 4f);
        *(float*)(ptr + AtmosLayout.Fog.FxLightShade) = Math.Clamp(x.EffectsShade, 0f, 1f);
        *(float*)(ptr + AtmosLayout.Fog.PrecipLamps) = Math.Clamp(x.PrecipLamps, 0f, 4f);
        *(float*)(ptr + AtmosLayout.Fog.PrecipShade) = Math.Clamp(x.PrecipShade, 0f, 1f);
        *(uint*)(ptr + AtmosLayout.Fog.SnowWord) = x.SnowWord;
        *(float*)(ptr + AtmosLayout.Fog.FogDensMul) = x.DensMul;
        *(float*)(ptr + AtmosLayout.Fog.FogMist) = x.Mist;
        *(float*)(ptr + AtmosLayout.Fog.FogMistLevel) = x.MistLevel;
        *(float*)(ptr + AtmosLayout.Fog.FogMistHeight) = x.MistHeight;
        *(float*)(ptr + AtmosLayout.Fog.FogNoise) = x.Noise;
        *(float*)(ptr + AtmosLayout.Fog.FogNoiseSize) = x.NoiseSize;
        *(float*)(ptr + AtmosLayout.Fog.FogDrift) = x.Drift;
        *(float*)(ptr + AtmosLayout.Fog.FogWindX) = x.WindX;
        *(float*)(ptr + AtmosLayout.Fog.FogWindZ) = x.WindZ;
        *(float*)(ptr + AtmosLayout.Fog.FogGameShafts) = x.GameShafts;
        *(float*)(ptr + AtmosLayout.Fog.FogMistGround) = float.IsFinite(x.MistGround) ? x.MistGround : 0f;
        var hazeSun = float.IsFinite(x.HazeSun) ? (uint)Math.Clamp(MathF.Round(x.HazeSun * 100f), 0f, 100f) : 0u;
        var skyHue = float.IsFinite(x.SkyHue) ? (uint)Math.Clamp(MathF.Round(x.SkyHue * 100f), 0f, 100f) : 0u;
        *(uint*)(ptr + AtmosLayout.Fog.FogFlags3) = (x.Stage3 ? 1u : 0u) | ((uint)Math.Clamp(x.Wind, 0, 2) << 1) | 8u | (float.IsFinite(x.MistGround) ? 16u : 0u)
            | (hazeSun != 0u ? 32u | (hazeSun << 8) | (x.HazeSunCompare ? 64u : 0u) : 0u)
            | (skyHue != 0u ? 128u | (skyHue << 16) | (x.SkyHueCompare ? 0x800000u : 0u) : 0u)
            | ((x.MistFixes & 7u) << 24);
        *(uint*)(ptr + AtmosLayout.Fog.FogQuality) = (uint)Math.Clamp(quality, 0, 3);
        *(float*)(ptr + AtmosLayout.Fog.FogShadow) = shadow;
        *(float*)(ptr + AtmosLayout.Fog.FogHaze) = haze;
        *(float*)(ptr + AtmosLayout.Fog.FogHazeBright) = hazeBright;
        *(float*)(ptr + AtmosLayout.Fog.FogHazeG) = hazeG;
        *(float*)(ptr + AtmosLayout.Fog.FogHazeAmb) = hazeAmbient;
        *(float*)(ptr + AtmosLayout.Fog.FogReach) = reach;
        *(float*)(ptr + AtmosLayout.Fog.FogHistory) = history;
        *(float*)(ptr + AtmosLayout.Fog.FogLampBright) = lampBright;
        *(float*)(ptr + AtmosLayout.Fog.FogLampG) = lampG;
        *(float*)(ptr + AtmosLayout.Fog.FogLampNear) = lampNear;
        *(uint*)(ptr + AtmosLayout.FogFixes.Flags2) = 1u | (x.HistoryClamp ? 2u : 0u) | (x.Smooth ? 4u : 0u) | (x.LampBake ? 8u : 0u) | (x.SmokeLit ? 16u : 0u)
            | (x.SmokeView ? 32u : 0u) | (x.JumpTest ? 64u : 0u)
            | SpellBits(x);
        *(float*)(ptr + AtmosLayout.FogFixes.ClampWidth) = Math.Clamp(x.ClampWidth, 0.5f, 4f);
        *(uint*)(ptr + AtmosLayout.FogFixes.MissSamples) = (uint)Math.Clamp(x.MissSamples, 1, 8);
        *(float*)(ptr + AtmosLayout.FogFixes.JumpM) = Math.Clamp(x.JumpMetres, 1f, 50f);
        *(float*)(ptr + AtmosLayout.FogFixes.JumpDeg) = Math.Clamp(x.JumpDegrees, 5f, 180f);
        *(float*)(ptr + AtmosLayout.FogFixes.SmokeLamps) = Math.Clamp(x.SmokeLamps, 0f, 4f);
        *(float*)(ptr + AtmosLayout.FogFixes.SmokeShade) = Math.Clamp(x.SmokeShade, 0f, 1f);
        *(float*)(ptr + AtmosLayout.FogFixes.SmokeOwn) = Math.Clamp(x.SmokeOwn, 0f, 1f);
        for (var i = 0; i < 8; ++i)
        {
            *(uint*)(ptr + AtmosLayout.FogFixes.SmokeDeny + 4 * i) = x.SmokeDeny != null && i < x.SmokeDeny.Length ? x.SmokeDeny[i] : 0u;
            *(uint*)(ptr + AtmosLayout.FogFixes.SmokeAllow + 4 * i) = x.SmokeAllow != null && i < x.SmokeAllow.Length ? x.SmokeAllow[i] : 0u;
        }
        *(uint*)(ptr + AtmosLayout.Fog.FxfogFlags) = 1u | (x.GlowFade ? 2u : 0u) | (x.DustFog ? 4u : 0u)
            | (x.GlowShape ? 16u | (x.GlowShapeCompare ? 32u : 0u)
                | ((uint)Math.Clamp((int)MathF.Round((float.IsFinite(x.GlowShapeTight) ? x.GlowShapeTight : 0f) * 100f), 0, 200) << 16)
                | ((uint)Math.Clamp((int)MathF.Round((float.IsFinite(x.GlowShapeBright) ? x.GlowShapeBright : 1f) * 100f), 0, 100) << 24) : 0u)
            | (x.SmokeSelf ? 8u | ((uint)Math.Clamp((int)MathF.Round((float.IsFinite(x.SmokeSelfStrength) ? x.SmokeSelfStrength : 0f) * 255f), 1, 255) << 8) : 0u);
        *(float*)(ptr + AtmosLayout.Fog.GlowStrength) = float.IsFinite(x.GlowStrength) ? Math.Clamp(x.GlowStrength, 0f, 1f) : 1f;
        for (var i = 0; i < 4; ++i)
            *(uint*)(ptr + AtmosLayout.Fog.GlowDeny + 4 * i) = x.GlowDeny != null && i < x.GlowDeny.Length ? x.GlowDeny[i] : 0u;
        *(uint*)(ptr + AtmosLayout.Fog.Fog157Flags) = 1u | (x.ThinSkip ? 2u : 0u) | (x.Rolling ? 4u : 0u) | (x.Pools ? 8u : 0u);
        *(float*)(ptr + AtmosLayout.Fog157.ThinBelow) = float.IsFinite(x.ThinBelow) ? Math.Clamp(x.ThinBelow, 0.005f, 0.2f) : 0.05f;
        *(float*)(ptr + AtmosLayout.Fog157.RollStrength) = float.IsFinite(x.RollStrength) ? Math.Clamp(x.RollStrength, 0f, 1f) : 0.6f;
        *(float*)(ptr + AtmosLayout.Fog157.RollSize) = float.IsFinite(x.RollSize) ? Math.Clamp(x.RollSize, 20f, 400f) : 80f;
        *(float*)(ptr + AtmosLayout.Fog157.RollSpeed) = float.IsFinite(x.RollSpeed) ? Math.Clamp(x.RollSpeed, 0f, 5f) : 1f;
        *(float*)(ptr + AtmosLayout.Fog157.Pool) = float.IsFinite(x.PoolStrength) ? Math.Clamp(x.PoolStrength, 0f, 3f) : 1f;
        *(float*)(ptr + AtmosLayout.Fog157.PoolFill) = float.IsFinite(x.PoolFill) ? Math.Clamp(x.PoolFill, 0f, 1.5f) : 0.8f;
        *(float*)(ptr + AtmosLayout.Fog157.Water) = float.IsFinite(x.PoolWater) ? Math.Clamp(x.PoolWater, 0f, 3f) : 2f;
        *(float*)(ptr + AtmosLayout.Fog157.PoolReach) = float.IsFinite(x.PoolReach) ? Math.Clamp(x.PoolReach, 8f, 64f) : 48f;
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    public bool HdrOn;
    public float HdrPeak = 510f, HdrPaper = 203f;
    public bool HdrUiOn;
    public float HdrUiBright = 100f;
    public bool HdrPq;
    public bool HdrOwn;
    public bool HdrDeep;
    public uint DlssCtl;
    public uint FsrCtl;
    public uint FocusPeak;
    public uint FxCeil;

    public void PublishCamera(uint mode, uint flags, uint epoch, float ev, float adapt, float centre, float fnumber, float angle,
        float shutter, float iso, float noise, System.Numerics.Vector4 focus = default)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.Camera.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)(ptr + AtmosLayout.Camera.Version) = 1;
        *(ulong*)(ptr + AtmosLayout.Camera.PluginTick) = (ulong)Environment.TickCount64;
        *(uint*)(ptr + AtmosLayout.Camera.Mode) = mode;
        *(uint*)(ptr + AtmosLayout.Camera.Flags) = flags;
        *(uint*)(ptr + AtmosLayout.Camera.Epoch) = epoch;
        *(float*)(ptr + AtmosLayout.Camera.Ev) = ev;
        *(float*)(ptr + AtmosLayout.Camera.Adapt) = adapt;
        *(float*)(ptr + AtmosLayout.Camera.Centre) = centre;
        *(float*)(ptr + AtmosLayout.Camera.Fnumber) = fnumber;
        *(float*)(ptr + AtmosLayout.Camera.Angle) = angle;
        *(float*)(ptr + AtmosLayout.Camera.Shutter) = shutter;
        *(float*)(ptr + AtmosLayout.Camera.Iso) = iso;
        *(float*)(ptr + AtmosLayout.Camera.Noise) = noise;
        *(float*)(ptr + AtmosLayout.Camera.Focus) = focus.X;
        *(float*)(ptr + (AtmosLayout.Camera.Focus + 4)) = focus.Y;
        *(float*)(ptr + (AtmosLayout.Camera.Focus + 8)) = focus.Z;
        *(float*)(ptr + (AtmosLayout.Camera.Focus + 12)) = focus.W;
        *(uint*)(ptr + AtmosLayout.Camera.HdrFlags) = (HdrOn ? 1u : 0u) | (HdrOn && HdrPq ? 2u : 0u) | (HdrDeep ? 4u : 0u)
            | (HdrOwn ? 8u : 0u)
            ;
        *(uint*)(ptr + AtmosLayout.Camera.DlssCtl) = DlssCtl;
        *(uint*)(ptr + AtmosLayout.Camera.FsrCtl) = FsrCtl;
        *(uint*)(ptr + AtmosLayout.Camera.FocusPeak) = FocusPeak;
        *(uint*)(ptr + AtmosLayout.Camera.FxCeil) = FxCeil;
        *(float*)(ptr + AtmosLayout.Camera.HdrPeak) = float.IsFinite(HdrPeak) ? Math.Clamp(HdrPeak, 400f, 4000f) : 510f;
        *(float*)(ptr + AtmosLayout.Camera.HdrPaper) = float.IsFinite(HdrPaper) ? Math.Clamp(HdrPaper, 80f, 400f) : 203f;
        *(uint*)(ptr + AtmosLayout.Camera.HdrUiFlags) = HdrUiOn ? 1u : 0u;
        *(float*)(ptr + AtmosLayout.Camera.HdrUiBright) = float.IsFinite(HdrUiBright) ? Math.Clamp(HdrUiBright, 50f, 200f) : 100f;
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    public struct CameraReading
    {
        public uint Status, Readings;
        public float Key, Base, BaseEpoch, LightEv, Raw, ToneMode, BaseCount;
        public uint HdrStatus;
        public uint HdrUiStatus;
        public float HdrUiK;
        public uint HdrBbStatus;
        public uint DlssStatus, DlssRender, DlssOut, DlssDll;
        public uint HdrOwnStatus; public float HdrOwnNits;
        public uint FsrStatus;
        public uint FsrReach;
    }

    public bool TryReadCamera(out CameraReading r)
    {
        r = default;
        if (ptr == null) return false;
        var seqPtr = (uint*)(ptr + AtmosLayout.Camera.ASeq);
        for (var attempt = 0; attempt < 4; ++attempt)
        {
            var s1 = Volatile.Read(ref *seqPtr);
            if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
            Thread.MemoryBarrier();
            r.Status = *(uint*)(ptr + AtmosLayout.Camera.Status);
            r.Readings = *(uint*)(ptr + AtmosLayout.Camera.Readings);
            r.Key = *(float*)(ptr + AtmosLayout.Camera.Key);
            r.Base = *(float*)(ptr + AtmosLayout.Camera.Base);
            r.BaseEpoch = *(float*)(ptr + AtmosLayout.Camera.BaseEpoch);
            r.LightEv = *(float*)(ptr + AtmosLayout.Camera.LightEv);
            r.Raw = *(float*)(ptr + AtmosLayout.Camera.Raw);
            r.ToneMode = *(float*)(ptr + AtmosLayout.Camera.ToneMode);
            r.BaseCount = *(float*)(ptr + AtmosLayout.Camera.BaseCount);
            r.HdrStatus = *(uint*)(ptr + AtmosLayout.Camera.HdrStatus);
            r.HdrUiStatus = *(uint*)(ptr + AtmosLayout.Camera.HdrUiStatus);
            r.HdrUiK = *(float*)(ptr + AtmosLayout.Camera.HdrUiK);
            r.HdrBbStatus = *(uint*)(ptr + AtmosLayout.Camera.HdrBbStatus);
            r.DlssStatus = *(uint*)(ptr + AtmosLayout.Camera.DlssStatus);
            r.DlssRender = *(uint*)(ptr + (AtmosLayout.Camera.DlssStatus + 4));
            r.DlssOut = *(uint*)(ptr + (AtmosLayout.Camera.DlssStatus + 8));
            r.DlssDll = *(uint*)(ptr + (AtmosLayout.Camera.DlssStatus + 12));
            r.HdrOwnStatus = *(uint*)(ptr + AtmosLayout.Camera.HdrOwnStatus);
            r.HdrOwnNits = *(float*)(ptr + AtmosLayout.Camera.HdrOwnNits);
            r.FsrStatus = *(uint*)(ptr + AtmosLayout.Camera.FsrStatus);
            r.FsrReach = *(uint*)(ptr + AtmosLayout.Camera.FsrReach);
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) == s1) return true;
        }
        return false;
    }

    public void PublishStack(uint state, uint epoch, float focus, float share, uint frames, uint flags)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.Stack.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)(ptr + AtmosLayout.Stack.Version) = 1;
        *(ulong*)(ptr + AtmosLayout.Stack.PluginTick) = (ulong)Environment.TickCount64;
        *(uint*)(ptr + AtmosLayout.Stack.State) = state;
        *(uint*)(ptr + AtmosLayout.Stack.Epoch) = epoch;
        *(float*)(ptr + AtmosLayout.Stack.Focus) = focus;
        *(float*)(ptr + AtmosLayout.Stack.Share) = share;
        *(uint*)(ptr + AtmosLayout.Stack.Frames) = frames;
        *(uint*)(ptr + AtmosLayout.Stack.Flags) = flags;
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    public struct StackReading
    {
        public uint Status, Readings, FramesSent, StateSent;
        public float Focus, FNumber, K, Width, Blades, BladeRotation, BladeCurve, Bubble, Rings, Anamorphic;
    }

    public bool TryReadStack(out StackReading r)
    {
        r = default;
        if (ptr == null) return false;
        var seqPtr = (uint*)(ptr + AtmosLayout.Stack.ASeq);
        for (var attempt = 0; attempt < 4; ++attempt)
        {
            var s1 = Volatile.Read(ref *seqPtr);
            if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
            Thread.MemoryBarrier();
            r.Status = *(uint*)(ptr + AtmosLayout.Stack.Status);
            r.Readings = *(uint*)(ptr + AtmosLayout.Stack.Readings);
            r.Focus = *(float*)(ptr + AtmosLayout.Stack.DofFocus);
            r.FNumber = *(float*)(ptr + AtmosLayout.Stack.DofFnumber);
            r.K = *(float*)(ptr + AtmosLayout.Stack.DofK);
            r.Width = *(float*)(ptr + AtmosLayout.Stack.DofWidth);
            r.Blades = *(float*)(ptr + AtmosLayout.Stack.Blades);
            r.BladeRotation = *(float*)(ptr + AtmosLayout.Stack.BladeRotation);
            r.BladeCurve = *(float*)(ptr + AtmosLayout.Stack.BladeCurve);
            r.Bubble = *(float*)(ptr + AtmosLayout.Stack.Bubble);
            r.Rings = *(float*)(ptr + AtmosLayout.Stack.Rings);
            r.Anamorphic = *(float*)(ptr + AtmosLayout.Stack.Anamorphic);
            r.FramesSent = *(uint*)(ptr + AtmosLayout.Stack.FramesSent);
            r.StateSent = *(uint*)(ptr + AtmosLayout.Stack.StateSent);
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) == s1) return true;
        }
        return false;
    }

    public void PublishSurfaces(bool aa, bool aaCharacters, float aaStrength, float aaMax, float rain, float camUp, float camSpeed,
        float snow, float snowWhite, bool snowView, bool roof, float[]? roofRows, System.Numerics.Vector3? cam, uint epoch,
        System.Numerics.Vector3? look, bool skyRoof = false, bool snowOnWhite = false, bool roofSteady = false, bool roofGapsOpen = false)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.Surfaces.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)(ptr + AtmosLayout.Surfaces.Version) = 1;
        *(ulong*)(ptr + AtmosLayout.Surfaces.PluginTick) = (ulong)Environment.TickCount64;
        *(uint*)(ptr + AtmosLayout.Surfaces.Flags) = (aa ? 1u : 0u) | (aaCharacters ? 2u : 0u) | (snowView ? 4u : 0u) | (roof ? 8u : 0u)
            | (skyRoof ? 16u : 0u) | 32u
            | (snowOnWhite ? 64u : 0u)
            | (roofSteady ? 128u : 0u)
            | (roofGapsOpen ? 256u : 0u);
        *(float*)(ptr + AtmosLayout.Surfaces.Aa) = aaStrength;
        *(float*)(ptr + AtmosLayout.Surfaces.AaMax) = aaMax;
        *(float*)(ptr + AtmosLayout.Surfaces.Rain) = rain;
        *(float*)(ptr + AtmosLayout.Surfaces.CamUp) = camUp;
        *(float*)(ptr + AtmosLayout.Surfaces.CamSpeed) = camSpeed;
        *(float*)(ptr + AtmosLayout.Surfaces.Snow) = snow;
        *(float*)(ptr + AtmosLayout.Surfaces.SnowWhite) = snowWhite;
        var haveRoof = roofRows != null && roofRows.Length >= 12;
        for (var i = 0; i < 12; i++) *(float*)(ptr + AtmosLayout.Surfaces.Roof + 4 * i) = haveRoof ? roofRows![i] : 0f;
        var c = cam ?? System.Numerics.Vector3.Zero;
        var l = look ?? System.Numerics.Vector3.Zero;
        *(uint*)(ptr + AtmosLayout.Surfaces.RoofOk) = (haveRoof ? 1u : 0u) | (cam.HasValue ? 2u : 0u) | (look.HasValue ? 4u : 0u);
        *(float*)(ptr + AtmosLayout.Surfaces.Cam) = c.X;
        *(float*)(ptr + (AtmosLayout.Surfaces.Cam + 4)) = c.Y;
        *(float*)(ptr + (AtmosLayout.Surfaces.Cam + 8)) = c.Z;
        *(uint*)(ptr + AtmosLayout.Surfaces.Epoch) = epoch;
        *(float*)(ptr + AtmosLayout.Surfaces.Look) = l.X;
        *(float*)(ptr + (AtmosLayout.Surfaces.Look + 4)) = l.Y;
        *(float*)(ptr + (AtmosLayout.Surfaces.Look + 8)) = l.Z;
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }
    public uint SurfacesStatus => Read(AtmosLayout.Surfaces.Status);

    public struct WetnessReading
    {
        public uint Status, Writes;
        public float Wet;
        public float R0, R1, R2, R3, R4, R5, R6, R7;
        public readonly bool Sound => (Status & 16u) != 0;
    }
    public bool TryReadWetness(out WetnessReading r)
    {
        r = default;
        if (ptr == null) return false;
        var seqPtr = (uint*)(ptr + AtmosLayout.Surfaces.ASeq);
        for (var attempt = 0; attempt < 4; ++attempt)
        {
            var s1 = Volatile.Read(ref *seqPtr);
            if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
            Thread.MemoryBarrier();
            r.Status = *(uint*)(ptr + AtmosLayout.Surfaces.WetnessStatus);
            r.Wet = *(float*)(ptr + AtmosLayout.Surfaces.Wetness);
            r.R0 = *(float*)(ptr + AtmosLayout.Surfaces.WetnessRaw);
            r.R1 = *(float*)(ptr + (AtmosLayout.Surfaces.WetnessRaw + 4));
            r.R2 = *(float*)(ptr + (AtmosLayout.Surfaces.WetnessRaw + 8));
            r.R3 = *(float*)(ptr + (AtmosLayout.Surfaces.WetnessRaw + 12));
            r.R4 = *(float*)(ptr + (AtmosLayout.Surfaces.WetnessRaw + 16));
            r.R5 = *(float*)(ptr + (AtmosLayout.Surfaces.WetnessRaw + 20));
            r.R6 = *(float*)(ptr + (AtmosLayout.Surfaces.WetnessRaw + 24));
            r.R7 = *(float*)(ptr + (AtmosLayout.Surfaces.WetnessRaw + 28));
            r.Writes = *(uint*)(ptr + AtmosLayout.Surfaces.WetnessWrites);
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) == s1) return true;
        }
        r = default;
        return false;
    }

    public void PublishLeaves(bool on, bool leaves, bool grass, bool test, float strength, float reach, float lobe)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.Leaves.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)(ptr + AtmosLayout.Leaves.Version) = 1;
        *(ulong*)(ptr + AtmosLayout.Leaves.PluginTick) = (ulong)Environment.TickCount64;
        *(uint*)(ptr + AtmosLayout.Leaves.Flags) = (on ? 1u : 0u) | (leaves ? 2u : 0u) | (grass ? 4u : 0u) | (test ? 8u : 0u);
        *(float*)(ptr + AtmosLayout.Leaves.Strength) = strength;
        *(float*)(ptr + AtmosLayout.Leaves.Reach) = reach;
        *(float*)(ptr + AtmosLayout.Leaves.Lobe) = lobe;
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    public struct LeavesReading
    {
        public uint Status, Drawn, Why, LeafType, LeafProfile, GrassType, GrassProfile, BackTypes;
        public float LeafWidth, LeafBack, GrassWidth, GrassBack;
    }

    public bool TryReadLeaves(out LeavesReading r)
    {
        r = default;
        if (ptr == null) return false;
        var seqPtr = (uint*)(ptr + AtmosLayout.Leaves.ASeq);
        for (var attempt = 0; attempt < 4; ++attempt)
        {
            var s1 = Volatile.Read(ref *seqPtr);
            if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
            Thread.MemoryBarrier();
            r.Status = *(uint*)(ptr + AtmosLayout.Leaves.Status);
            r.Drawn = *(uint*)(ptr + AtmosLayout.Leaves.Drawn);
            r.Why = *(uint*)(ptr + AtmosLayout.Leaves.Why);
            r.LeafType = *(uint*)(ptr + AtmosLayout.Leaves.LeafType);
            r.LeafProfile = *(uint*)(ptr + AtmosLayout.Leaves.LeafProfile);
            r.LeafWidth = *(float*)(ptr + AtmosLayout.Leaves.LeafSss);
            r.LeafBack = *(float*)(ptr + AtmosLayout.Leaves.LeafBack);
            r.GrassType = *(uint*)(ptr + AtmosLayout.Leaves.GrassType);
            r.GrassProfile = *(uint*)(ptr + AtmosLayout.Leaves.GrassProfile);
            r.GrassWidth = *(float*)(ptr + AtmosLayout.Leaves.GrassSss);
            r.GrassBack = *(float*)(ptr + AtmosLayout.Leaves.GrassBack);
            r.BackTypes = *(uint*)(ptr + AtmosLayout.Leaves.BackTypes);
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) == s1) return s1 != 0;
        }
        return false;
    }

    public void PublishLampChara(bool on, float caster, float liftMetres)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.LampChara.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)(ptr + AtmosLayout.LampChara.Version) = 1;
        *(ulong*)(ptr + AtmosLayout.LampChara.PluginTick) = (ulong)Environment.TickCount64;
        *(uint*)(ptr + AtmosLayout.LampChara.Flags) = on ? 1u : 0u;
        *(float*)(ptr + AtmosLayout.LampChara.Caster) = caster;
        *(float*)(ptr + AtmosLayout.LampChara.Lift) = liftMetres;
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    public struct LampCharaReading
    {
        public uint Status, Maps, Lookups, Held, GameReads;
    }

    public bool TryReadLampChara(out LampCharaReading r)
    {
        r = default;
        if (ptr == null) return false;
        var seqPtr = (uint*)(ptr + AtmosLayout.LampChara.ASeq);
        for (var attempt = 0; attempt < 4; ++attempt)
        {
            var s1 = Volatile.Read(ref *seqPtr);
            if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
            Thread.MemoryBarrier();
            r.Status = *(uint*)(ptr + AtmosLayout.LampChara.Status);
            r.Maps = *(uint*)(ptr + AtmosLayout.LampChara.Maps);
            r.Lookups = *(uint*)(ptr + AtmosLayout.LampChara.Lookups);
            r.Held = *(uint*)(ptr + AtmosLayout.LampChara.Held);
            r.GameReads = *(uint*)(ptr + AtmosLayout.LampChara.GameReads);
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) == s1) return s1 != 0;
        }
        return false;
    }

    public void PublishLampBake(bool on, bool soft, bool view, bool compare, uint fileSeq, int slot, uint territory, int face, int maxCubes,
                                int softNearest, float bias, int glowFace = 0, float closer = 0f, bool closerCompare = false, bool inData = false)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.LampBake.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)(ptr + AtmosLayout.LampBake.Version) = 1;
        *(ulong*)(ptr + AtmosLayout.LampBake.PluginTick) = (ulong)Environment.TickCount64;
        var closerQ = float.IsFinite(closer) ? (uint)Math.Clamp(MathF.Round(closer * 100f), 0f, 100f) : 0u;
        *(uint*)(ptr + AtmosLayout.LampBake.Flags) = (on ? 1u : 0u) | (soft ? 2u : 0u) | (view ? 4u : 0u) | (compare ? 8u : 0u)
            | (closerQ != 0u ? 16u | (closerQ << 8) | (closerCompare ? 32u : 0u) : 0u) | (inData ? 0x10000u : 0u);
        *(uint*)(ptr + AtmosLayout.LampBake.FileSeq) = fileSeq;
        *(uint*)(ptr + AtmosLayout.LampBake.Slot) = (uint)Math.Clamp(slot, 0, 1);
        *(uint*)(ptr + AtmosLayout.LampBake.Territory) = territory;
        *(uint*)(ptr + AtmosLayout.LampBake.Face) = (uint)Math.Clamp(face, 128, 2048);
        *(uint*)(ptr + AtmosLayout.LampBake.MaxCubes) = (uint)Math.Clamp(maxCubes, 1, 256);
        *(uint*)(ptr + AtmosLayout.LampBake.SoftNearest) = (uint)Math.Clamp(softNearest, 0, 64);
        *(float*)(ptr + AtmosLayout.LampBake.Bias) = float.IsFinite(bias) ? Math.Clamp(bias, 0f, 8f) : 1.5f;
        *(uint*)(ptr + AtmosLayout.LampBake.GlowFace) = glowFace == 128 || glowFace == 256 || glowFace == 512 ? (uint)glowFace : 0u;
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    public struct GiExtra
    {
        public bool Bounce, BounceView, BounceCompare, CamOk, Chara, Highlights, Semi;
        public bool CharaSoft, CharaEven;
        public bool SemiNow;
        public bool Half, HalfCompare;
        public bool Crisp;
        public bool BounceSqrt;
        public uint T7Flags;
        public float T7Least;
        public float AeStrength;
        public System.Numerics.Vector4[]? Aetherytes;
        public int AeCount;
        public float AeHeight;
        public bool AeOldWay;
        public uint LmFlags, LmLamps, LmSize;
        public System.Numerics.Vector4 LmTarget;
        public float LmOwnCap, LmOwnShare;
        public float BounceStrength, Spacing, Reach, Hysteresis, More, CharaThickness, CharaReach, HighlightStrength;
        public int Probes, Rays;
        public System.Numerics.Vector3 Cam;
    }
    private static float Within(float v, float lo, float hi, float fallback) => float.IsFinite(v) ? Math.Clamp(v, lo, hi) : fallback;

    public void PublishGiLamps(bool on, bool compare, bool view, bool screenGlowOff, bool trulyOff, float strength, int taps, bool fade = false, GiExtra x = default)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.GiLamps.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)(ptr + AtmosLayout.GiLamps.Version) = 1;
        *(ulong*)(ptr + AtmosLayout.GiLamps.PluginTick) = (ulong)Environment.TickCount64;
        *(uint*)(ptr + AtmosLayout.GiLamps.Flags) = (on ? 1u : 0u) | (compare ? 2u : 0u) | (view ? 4u : 0u) | (screenGlowOff ? 8u : 0u) | (trulyOff ? 16u : 0u)
                               | (fade ? 32u : 0u)
                               | (x.Chara ? 64u : 0u)
                               | (x.Highlights ? 128u : 0u)
                               | (x.Semi ? 256u : 0u)
                               | (x.CharaSoft ? 512u : 0u)
                               | (x.CharaEven ? 1024u : 0u)
                               | (x.SemiNow ? 2048u : 0u)
                               | (x.Half ? 4096u : 0u)
                               | (x.Half && x.HalfCompare ? 8192u : 0u)
                               | (x.Crisp ? 16384u : 0u);
        *(float*)(ptr + AtmosLayout.GiLamps.Strength) = float.IsFinite(strength) ? Math.Clamp(strength, 0f, 64f) : 1f;
        *(uint*)(ptr + AtmosLayout.GiLamps.Taps) = (uint)Math.Clamp(taps, 0, 8);
        var camOk = x.CamOk && float.IsFinite(x.Cam.X) && float.IsFinite(x.Cam.Y) && float.IsFinite(x.Cam.Z);
        *(uint*)(ptr + AtmosLayout.GiLamps.BFlags) = (x.Bounce ? 1u : 0u) | (x.BounceView ? 2u : 0u) | (x.BounceCompare ? 4u : 0u) | (camOk ? 8u : 0u)
            | (x.BounceSqrt ? 16u : 0u);
        *(float*)(ptr + AtmosLayout.GiLamps.BStrength) = Within(x.BounceStrength, 0f, 16f, 1f);
        *(uint*)(ptr + AtmosLayout.GiLamps.BProbes) = (uint)Math.Clamp(x.Probes, 64, 8192);
        *(uint*)(ptr + AtmosLayout.GiLamps.BRays) = (uint)Math.Clamp(x.Rays, 32, 256);
        *(float*)(ptr + AtmosLayout.GiLamps.BCam) = camOk ? x.Cam.X : 0f;
        *(float*)(ptr + (AtmosLayout.GiLamps.BCam + 4)) = camOk ? x.Cam.Y : 0f;
        *(float*)(ptr + (AtmosLayout.GiLamps.BCam + 8)) = camOk ? x.Cam.Z : 0f;
        *(float*)(ptr + AtmosLayout.GiLamps.BSpacing) = Within(x.Spacing, 0.25f, 4f, 1f);
        *(float*)(ptr + AtmosLayout.GiLamps.BReach) = Within(x.Reach, 2f, 64f, 24f);
        *(float*)(ptr + AtmosLayout.GiLamps.BHysteresis) = Within(x.Hysteresis, 0f, 0.99f, 0.9f);
        *(float*)(ptr + AtmosLayout.GiLamps.BMore) = Within(x.More, 0f, 1f, 0.9f);
        *(float*)(ptr + AtmosLayout.GiLamps.CThickness) = Within(x.CharaThickness, 0.05f, 2f, 0.5f);
        *(float*)(ptr + AtmosLayout.GiLamps.CReach) = Within(x.CharaReach, 0.25f, 16f, 3f);
        *(float*)(ptr + AtmosLayout.GiLamps.HStrength) = Within(x.HighlightStrength, 0f, 4f, 1f);
        *(uint*)(ptr + AtmosLayout.GiLamps.T7Flags) = x.T7Flags & 7u;
        *(float*)(ptr + AtmosLayout.GiLamps.T7Least) = Within(x.T7Least, 0.001f, 0.05f, 0.005f);
        {
            var an = x.Aetherytes == null ? 0 : Math.Clamp(Math.Min(x.AeCount, x.Aetherytes.Length), 0, 7);
            var ask = float.IsFinite(x.AeStrength) && x.AeStrength < 0.9995f && an > 0;
            *(uint*)(ptr + AtmosLayout.GiLamps.AeK) = ask ? (1u + (uint)MathF.Round(Math.Clamp(x.AeStrength, 0f, 1f) * 1000f)) | (x.AeOldWay ? 0x10000u : 0u) : 0u;
            *(uint*)(ptr + AtmosLayout.GiLamps.AeCount) = ask ? (uint)an : 0u;
            *(float*)(ptr + AtmosLayout.GiLamps.AeHeight) = ask ? Within(x.AeHeight, 2f, 200f, 40f) : 0f;
            for (var k = 0; k < 7; ++k)
            {
                var v = ask && k < an ? x.Aetherytes![k] : default;
                var ok = float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z) && float.IsFinite(v.W);
                var f = (float*)(ptr + (AtmosLayout.GiLamps.AePos + 16 * k));
                f[0] = ok ? v.X : 0f; f[1] = ok ? v.Y : 0f; f[2] = ok ? v.Z : 0f; f[3] = ok ? Math.Clamp(v.W, 0f, 64f) : 0f;
            }
        }
        var lmOk = float.IsFinite(x.LmTarget.X) && float.IsFinite(x.LmTarget.Y) && float.IsFinite(x.LmTarget.Z) && float.IsFinite(x.LmTarget.W);
        *(uint*)(ptr + AtmosLayout.GiLamps.LmFlags) = x.LmFlags & 31u;
        *(uint*)(ptr + AtmosLayout.GiLamps.LmLamps) = (uint)Math.Clamp(x.LmLamps, 1u, 4u);
        *(uint*)(ptr + AtmosLayout.GiLamps.LmSize) = x.LmSize == 512u ? 512u : 1024u;
        *(float*)(ptr + AtmosLayout.GiLamps.LmTarget) = lmOk ? x.LmTarget.X : 0f;
        *(float*)(ptr + (AtmosLayout.GiLamps.LmTarget + 4)) = lmOk ? x.LmTarget.Y : 0f;
        *(float*)(ptr + (AtmosLayout.GiLamps.LmTarget + 8)) = lmOk ? x.LmTarget.Z : 0f;
        *(float*)(ptr + (AtmosLayout.GiLamps.LmTarget + 12)) = lmOk ? Math.Clamp(x.LmTarget.W, 0f, 8f) : 0f;
        var lmOwn = float.IsFinite(x.LmOwnCap) && float.IsFinite(x.LmOwnShare) && x.LmOwnCap > 0f && x.LmOwnShare != 0f;
        *(float*)(ptr + AtmosLayout.GiLamps.LmOwnCap) = lmOwn ? Math.Clamp(x.LmOwnCap, 0.05f, 2f) : 0f;
        *(float*)(ptr + AtmosLayout.GiLamps.LmOwnShare) = lmOwn ? Math.Clamp(x.LmOwnShare, -1f, 1f) : 0f;
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    public struct GiLampsReading
    {
        public uint Status, Lamps, InFile, Frames, DarkDraws, MaxLamps;
        public uint BStatus, BLighting, BInside, BAway, BRays, BTris, BItems, BFrames, BBuildMs, CStatus, CPixels;
        public uint HStatus, HDraws;
        public uint SStatus, SDraws, SPixels;
        public uint SPixelsNow;
        public uint T7Status, T7BackDraws;
        public uint AeStatus;
        public uint LmStatus, LmMapped, LmDraws;
        public float LmCube0, LmCube1, LmCube2, LmCube3;
        public float LmMs;
    }

    public bool TryReadGiLamps(out GiLampsReading r)
    {
        r = default;
        if (ptr == null) return false;
        var seqPtr = (uint*)(ptr + AtmosLayout.GiLamps.ASeq);
        for (var attempt = 0; attempt < 4; ++attempt)
        {
            var s1 = Volatile.Read(ref *seqPtr);
            if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
            Thread.MemoryBarrier();
            r.Status = *(uint*)(ptr + AtmosLayout.GiLamps.Status);
            r.Lamps = *(uint*)(ptr + AtmosLayout.GiLamps.Lamps);
            r.InFile = *(uint*)(ptr + AtmosLayout.GiLamps.InFile);
            r.Frames = *(uint*)(ptr + AtmosLayout.GiLamps.Frames);
            r.DarkDraws = *(uint*)(ptr + AtmosLayout.GiLamps.DarkDraws);
            r.MaxLamps = *(uint*)(ptr + AtmosLayout.GiLamps.MaxLamps);
            r.BStatus = *(uint*)(ptr + AtmosLayout.GiLamps.BStatus); r.BLighting = *(uint*)(ptr + AtmosLayout.GiLamps.BLighting); r.BInside = *(uint*)(ptr + AtmosLayout.GiLamps.BInside); r.BAway = *(uint*)(ptr + AtmosLayout.GiLamps.BAway);
            r.BRays = *(uint*)(ptr + AtmosLayout.GiLamps.BRaysDone); r.BTris = *(uint*)(ptr + AtmosLayout.GiLamps.BTris); r.BItems = *(uint*)(ptr + AtmosLayout.GiLamps.BItems); r.BFrames = *(uint*)(ptr + AtmosLayout.GiLamps.BFrames);
            r.BBuildMs = *(uint*)(ptr + AtmosLayout.GiLamps.BBuildMs); r.CStatus = *(uint*)(ptr + AtmosLayout.GiLamps.CStatus); r.CPixels = *(uint*)(ptr + AtmosLayout.GiLamps.CPixels);
            r.HStatus = *(uint*)(ptr + AtmosLayout.GiLamps.HStatus); r.HDraws = *(uint*)(ptr + AtmosLayout.GiLamps.HDraws);
            r.SStatus = *(uint*)(ptr + AtmosLayout.GiLamps.SStatus); r.SDraws = *(uint*)(ptr + AtmosLayout.GiLamps.SDraws); r.SPixels = *(uint*)(ptr + AtmosLayout.GiLamps.SPixels);
            r.SPixelsNow = *(uint*)(ptr + AtmosLayout.GiLamps.SPixelsNow);
            r.T7Status = *(uint*)(ptr + AtmosLayout.GiLamps.T7Status); r.T7BackDraws = *(uint*)(ptr + AtmosLayout.GiLamps.T7BackDraws);
            r.AeStatus = *(uint*)(ptr + AtmosLayout.GiLamps.AeStatus);
            r.LmStatus = *(uint*)(ptr + AtmosLayout.GiLamps.LmStatus); r.LmMapped = *(uint*)(ptr + AtmosLayout.GiLamps.LmMapped);
            r.LmDraws = *(uint*)(ptr + AtmosLayout.GiLamps.LmDraws);
            r.LmCube0 = *(float*)(ptr + AtmosLayout.GiLamps.LmCube); r.LmCube1 = *(float*)(ptr + (AtmosLayout.GiLamps.LmCube + 4));
            r.LmCube2 = *(float*)(ptr + (AtmosLayout.GiLamps.LmCube + 8)); r.LmCube3 = *(float*)(ptr + (AtmosLayout.GiLamps.LmCube + 12));
            r.LmMs = *(float*)(ptr + AtmosLayout.GiLamps.LmMs);
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) == s1) return s1 != 0;
        }
        return false;
    }

    public struct LampBakeReading
    {
        public uint Status, FileSeq, Lamps, Cubes, FacesLast, Drawn, DrawnUnshadowed, Unbaked, CubeMb, Triangles, Instances, SoftDraws, CheapDraws;
        public uint Masks;
    }

    public bool TryReadLampBake(out LampBakeReading r)
    {
        r = default;
        if (ptr == null) return false;
        var seqPtr = (uint*)(ptr + AtmosLayout.LampBake.ASeq);
        for (var attempt = 0; attempt < 4; ++attempt)
        {
            var s1 = Volatile.Read(ref *seqPtr);
            if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
            Thread.MemoryBarrier();
            r.Status = *(uint*)(ptr + AtmosLayout.LampBake.Status);
            r.FileSeq = *(uint*)(ptr + AtmosLayout.LampBake.FileSeqRead);
            r.Lamps = *(uint*)(ptr + AtmosLayout.LampBake.Lamps);
            r.Cubes = *(uint*)(ptr + AtmosLayout.LampBake.Cubes);
            r.FacesLast = *(uint*)(ptr + AtmosLayout.LampBake.FacesLast);
            r.Drawn = *(uint*)(ptr + AtmosLayout.LampBake.Drawn);
            r.DrawnUnshadowed = *(uint*)(ptr + AtmosLayout.LampBake.DrawnUnshadowed);
            r.Unbaked = *(uint*)(ptr + AtmosLayout.LampBake.Unbaked);
            r.CubeMb = *(uint*)(ptr + AtmosLayout.LampBake.CubeMb);
            r.Triangles = *(uint*)(ptr + AtmosLayout.LampBake.Tris);
            r.Instances = *(uint*)(ptr + AtmosLayout.LampBake.Instances);
            r.SoftDraws = *(uint*)(ptr + AtmosLayout.LampBake.SoftDraws);
            r.CheapDraws = *(uint*)(ptr + AtmosLayout.LampBake.CheapDraws);
            r.Masks = *(uint*)(ptr + AtmosLayout.LampBake.Masks);
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) == s1) return s1 != 0;
        }
        return false;
    }

    public void PublishGear(float polish, float shine, float hair, bool metalView, bool olderMetal, bool olderSun = false, float olderBare = 0f, bool olderSharp = false,
        bool olderLamps = false, bool olderCamera = false)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.Gear.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)(ptr + AtmosLayout.Gear.Flags) = 1u | 2u | (metalView ? 4u : 0u) | (olderMetal ? 8u : 0u) | (olderSun ? 16u : 0u) | (olderBare > 0f ? 32u : 0u) | (olderSharp ? 64u : 0u) |
            (olderLamps ? 128u : 0u) | (olderCamera ? 256u : 0u);
        *(float*)(ptr + AtmosLayout.Gear.Polish) = polish;
        *(float*)(ptr + AtmosLayout.Gear.Shine) = shine;
        *(float*)(ptr + AtmosLayout.Gear.HairPolish) = hair;
        *(float*)(ptr + AtmosLayout.Gear.OlderBare) = olderBare;
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    public void PublishCameraLight(float scale, float eyeScale = -1f, float rimScale = -1f, float glow = -1f)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.CamLight.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        var eyes = float.IsFinite(eyeScale) && eyeScale >= 0f;
        var rim = float.IsFinite(rimScale) && rimScale >= 0f;
        var rimBits = rim ? 4u | ((uint)MathF.Round(Math.Clamp(rimScale, 0f, 2f) * (65535f / 2f)) << 16) : 0u;
        var glowBits = float.IsFinite(glow) && glow >= 0f ? 8u | ((uint)MathF.Round(Math.Clamp(glow, 0f, 1f) * 4095f) << 4) : 0u;
        *(uint*)(ptr + AtmosLayout.CamLight.Flags) = (eyes ? 3u : 1u) | rimBits | glowBits;
        *(float*)(ptr + AtmosLayout.CamLight.Scale) = float.IsFinite(scale) ? Math.Clamp(scale, 0f, 2f) : 1f;
        *(float*)(ptr + AtmosLayout.CamLight.EyeScale) = eyes ? Math.Clamp(eyeScale, 0f, 2f) : 1f;
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    public struct CameraLightReading
    {
        public uint Status, Scaled, Left, ShadersReading, ShadersDeclaring;
        public float GameDiffuse, GameSpecular, Scale;
        public bool HasSkin;
        public bool HasEyes, EyesScaled;
        public bool HasGearRim;
        public bool HasGlow, GlowRefused;
        public uint GlowDraws;
        public bool HasShineEye, EyeEmissiveRefused, EyeEmissiveDrew, ShineDrew;
        public float GameSkinDiffuse, GameSkinSpecular;
    }

    public bool TryReadCameraLight(out CameraLightReading r)
    {
        r = default;
        if (ptr == null) return false;
        r.Status = Volatile.Read(ref *(uint*)(ptr + AtmosLayout.CamLight.Status));
        var c = Volatile.Read(ref *(uint*)(ptr + AtmosLayout.CamLight.Counts));
        r.Scaled = c & 0xFFFFu;
        r.Left = c >> 16;
        r.GameDiffuse = Volatile.Read(ref *(float*)(ptr + AtmosLayout.CamLight.GameDiffuse));
        r.GameSpecular = Volatile.Read(ref *(float*)(ptr + AtmosLayout.CamLight.GameSpecular));
        r.Scale = Volatile.Read(ref *(float*)(ptr + AtmosLayout.CamLight.ScaleUsed));
        var sh = Volatile.Read(ref *(uint*)(ptr + AtmosLayout.CamLight.Shaders));
        r.ShadersReading = sh & 0xFFFFu;
        r.ShadersDeclaring = sh >> 16;
        r.HasSkin = (r.Status & 16u) != 0;
        r.HasEyes = (r.Status & 32u) != 0;
        r.EyesScaled = (r.Status & 64u) != 0;
        r.HasGearRim = (r.Status & 128u) != 0;
        r.HasGlow = (r.Status & 256u) != 0;
        r.GlowRefused = (r.Status & 512u) != 0;
        r.GlowDraws = r.HasGlow ? r.Status >> 16 : 0u;
        r.HasShineEye = (r.Status & 1024u) != 0;
        r.EyeEmissiveRefused = (r.Status & 2048u) != 0;
        r.EyeEmissiveDrew = (r.Status & 4096u) != 0;
        r.ShineDrew = (r.Status & 8192u) != 0;
        r.GameSkinDiffuse = r.HasSkin ? Volatile.Read(ref *(float*)(ptr + AtmosLayout.CamLight.SkinDiffuse)) : -1f;
        r.GameSkinSpecular = r.HasSkin ? Volatile.Read(ref *(float*)(ptr + AtmosLayout.CamLight.SkinSpecular)) : -1f;
        return (r.Status & 1u) != 0;
    }

    public void PublishGiFill(bool fill, bool keepBake, float strength, float bend, float skyShare, float reflections, float nearRadius,
                              bool compare, bool view, bool thisFrame, bool thisFill, bool thisCompare,
                              bool pool = false, bool poolCompare = false, bool poolTest = false, float poolAmount = 0f, float poolSoft = 0f,
                              bool charSky = false, uint lfFlags = 0u)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.GiFill.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)(ptr + AtmosLayout.GiFill.Version) = 1;
        *(ulong*)(ptr + AtmosLayout.GiFill.PluginTick) = (ulong)Environment.TickCount64;
        var b = Within(bend, 0f, 1f, 1f);
        var r = Within(reflections, 0f, 1f, 1f);
        *(uint*)(ptr + AtmosLayout.GiFill.Flags) = (fill ? 1u : 0u) | (keepBake ? 2u : 0u) | (b > 0f ? 4u : 0u) | (r > 0f ? 8u : 0u) | (compare ? 16u : 0u)
                              | (thisFrame ? 32u : 0u) | (thisFill ? 64u : 0u) | (thisCompare ? 128u : 0u) | (view ? 256u : 0u)
                              | (charSky ? 512u : 0u);
        *(float*)(ptr + AtmosLayout.GiFill.Strength) = Within(strength, 0f, 1f, 1f);
        *(float*)(ptr + AtmosLayout.GiFill.Bend) = b;
        *(float*)(ptr + AtmosLayout.GiFill.SkyShare) = Within(skyShare, 0f, 1f, 0.25f);
        *(float*)(ptr + AtmosLayout.GiFill.Refl) = r;
        *(float*)(ptr + AtmosLayout.GiFill.NearRadius) = Within(nearRadius, 0.05f, 10f, 1f);
        *(uint*)(ptr + AtmosLayout.GiFill.PoolFlags) = (pool ? 1u : 0u) | (pool && poolCompare ? 2u : 0u) | (pool && poolTest ? 4u : 0u);
        *(float*)(ptr + AtmosLayout.GiFill.PoolAmount) = Within(poolAmount, 0f, 1f, 0f);
        *(float*)(ptr + AtmosLayout.GiFill.PoolSoft) = Within(poolSoft, 0f, 4f, 0f);
        *(uint*)(ptr + AtmosLayout.GiFill.LfFlags) = lfFlags & 0xFF0Du;
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    public struct GiFillReading
    {
        public uint Status, Missing;
        public uint Drawn, Seen, Why;
        public float NearUsed;
        public uint PoolStatus, PoolCascades;
        public float PoolNearM;
        public uint LfStatus;
    }

    public bool TryReadGiFill(out GiFillReading r)
    {
        r = default;
        if (ptr == null) return false;
        var seqPtr = (uint*)(ptr + AtmosLayout.GiFill.ASeq);
        for (var attempt = 0; attempt < 4; ++attempt)
        {
            var s1 = Volatile.Read(ref *seqPtr);
            if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
            Thread.MemoryBarrier();
            if (*(uint*)(ptr + AtmosLayout.GiFill.AVersion) != 1u) return false;
            r.Status = *(uint*)(ptr + AtmosLayout.GiFill.Status);
            var d = *(uint*)(ptr + AtmosLayout.GiFill.Draws);
            r.Drawn = d & 0xFFu; r.Seen = (d >> 8) & 0xFFu; r.Why = (d >> 16) & 0xFFu;
            r.NearUsed = *(float*)(ptr + AtmosLayout.GiFill.NearUsed);
            r.Missing = *(uint*)(ptr + AtmosLayout.GiFill.Missing);
            r.PoolStatus = *(uint*)(ptr + AtmosLayout.GiFill.PoolStatus);
            r.PoolCascades = *(uint*)(ptr + AtmosLayout.GiFill.PoolCascades);
            r.PoolNearM = *(float*)(ptr + AtmosLayout.GiFill.PoolNearM);
            r.LfStatus = *(uint*)(ptr + AtmosLayout.GiFill.LfStatus);
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) == s1) return s1 != 0;
        }
        return false;
    }

    public void PublishWorldGi(bool on, float strength, int cells, float reach, float cellPx, bool compare, int view, bool lamps = false)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.WorldGi.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)(ptr + AtmosLayout.WorldGi.Version) = 1;
        *(ulong*)(ptr + AtmosLayout.WorldGi.PluginTick) = (ulong)Environment.TickCount64;
        *(uint*)(ptr + AtmosLayout.WorldGi.Flags) = (on ? 1u : 0u) | (on && compare ? 2u : 0u) | (on && view == 1 ? 4u : 0u) | (on && view == 2 ? 8u : 0u)
            | (on && lamps ? 16u : 0u);
        *(float*)(ptr + AtmosLayout.WorldGi.Strength) = float.IsFinite(strength) ? Math.Clamp(strength, 0f, 4f) : 1f;
        *(uint*)(ptr + AtmosLayout.WorldGi.Cells) = (uint)Math.Clamp(cells, 1024, 16384);
        *(float*)(ptr + AtmosLayout.WorldGi.Reach) = float.IsFinite(reach) ? Math.Clamp(reach, 8f, 60f) : 30f;
        *(float*)(ptr + AtmosLayout.WorldGi.CellPx) = float.IsFinite(cellPx) ? Math.Clamp(cellPx, 8f, 64f) : 24f;
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    public struct WorldGiReading
    {
        public uint Status, Active, Listed, Updated, Rays, FromScreen, FromSeen, LitHere, Sky, Made, Full, Inside, Frames, Mb;
    }

    public bool TryReadWorldGi(out WorldGiReading r)
    {
        r = default;
        if (ptr == null) return false;
        var seqPtr = (uint*)(ptr + AtmosLayout.WorldGi.ASeq);
        for (var attempt = 0; attempt < 4; ++attempt)
        {
            var s1 = Volatile.Read(ref *seqPtr);
            if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
            Thread.MemoryBarrier();
            r.Status = *(uint*)(ptr + AtmosLayout.WorldGi.Status);
            r.Active = *(uint*)(ptr + AtmosLayout.WorldGi.Active);
            r.Listed = *(uint*)(ptr + AtmosLayout.WorldGi.Listed);
            r.Updated = *(uint*)(ptr + AtmosLayout.WorldGi.Updated);
            r.Rays = *(uint*)(ptr + AtmosLayout.WorldGi.Rays);
            r.FromScreen = *(uint*)(ptr + AtmosLayout.WorldGi.FromScreen);
            r.FromSeen = *(uint*)(ptr + AtmosLayout.WorldGi.FromSeen);
            r.LitHere = *(uint*)(ptr + AtmosLayout.WorldGi.LitHere);
            r.Sky = *(uint*)(ptr + AtmosLayout.WorldGi.Sky);
            r.Made = *(uint*)(ptr + AtmosLayout.WorldGi.Made);
            r.Full = *(uint*)(ptr + AtmosLayout.WorldGi.Full);
            r.Inside = *(uint*)(ptr + AtmosLayout.WorldGi.Inside);
            r.Frames = *(uint*)(ptr + AtmosLayout.WorldGi.Frames);
            r.Mb = *(uint*)(ptr + AtmosLayout.WorldGi.Mb);
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) == s1) return s1 != 0 && (r.Status & 1u) != 0;
        }
        return false;
    }

    public void PublishFxDepth(bool on)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.FxDof.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)(ptr + AtmosLayout.FxDof.Flags) = on ? 1u : 0u;
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    public struct FxDepthReading
    {
        public uint Status, Drawn, Left, CpuMicroseconds;
    }

    public bool TryReadFxDepth(out FxDepthReading r)
    {
        r = default;
        if (ptr == null) return false;
        r.Status = Volatile.Read(ref *(uint*)(ptr + AtmosLayout.FxDof.Status));
        var c = Volatile.Read(ref *(uint*)(ptr + AtmosLayout.FxDof.Counts));
        r.Drawn = c & 0xFFFu;
        r.Left = (c >> 12) & 0xFFu;
        r.CpuMicroseconds = c >> 20;
        return (r.Status & 1u) != 0;
    }

    public struct VramReading
    {
        public uint Status, Reads, BudgetMb, UsageMb, PeakMb, SysBudgetMb, SysUsageMb, ReadTick;
        public bool Fresh => (Status & 1u) != 0 && unchecked((uint)Environment.TickCount64 - ReadTick) < 3000u;
    }

    public bool TryReadVram(out VramReading r)
    {
        r = default;
        if (ptr == null) return false;
        var seqPtr = (uint*)(ptr + AtmosLayout.Vram.Seq);
        for (var attempt = 0; attempt < 4; ++attempt)
        {
            var s1 = Volatile.Read(ref *seqPtr);
            if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
            Thread.MemoryBarrier();
            if (*(uint*)(ptr + AtmosLayout.Vram.Version) != 1u) return false;
            r.Status = *(uint*)(ptr + AtmosLayout.Vram.Status);
            r.Reads = *(uint*)(ptr + AtmosLayout.Vram.Reads);
            r.BudgetMb = *(uint*)(ptr + AtmosLayout.Vram.Budget);
            r.UsageMb = *(uint*)(ptr + AtmosLayout.Vram.Usage);
            r.PeakMb = *(uint*)(ptr + AtmosLayout.Vram.Peak);
            r.SysBudgetMb = *(uint*)(ptr + AtmosLayout.Vram.SysBudget);
            r.SysUsageMb = *(uint*)(ptr + AtmosLayout.Vram.SysUsage);
            r.ReadTick = *(uint*)(ptr + AtmosLayout.Vram.ReadTick);
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) == s1) return s1 != 0;
        }
        return false;
    }

    public void PublishHairSun(bool softLight, float share, float brightness, float shape, bool softShadows, float reachCm, bool depthColour,
        float depthCm, bool compare, bool test, bool opacity = false, float opacityStrength = 1f, bool opacityCompare = false, float wideStartCm = 0f, float wideDark = 0f,
        uint lendRadius = 0)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.HairSun.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)(ptr + AtmosLayout.HairSun.Version) = 1;
        *(ulong*)(ptr + AtmosLayout.HairSun.PluginTick) = (ulong)Environment.TickCount64;
        *(uint*)(ptr + AtmosLayout.HairSun.Flags) = HairSunFlags(softLight, softShadows, depthColour, compare, test, opacity, opacityCompare)
            | (Math.Min(lendRadius, 63u) << 8);
        *(float*)(ptr + AtmosLayout.HairSun.OpStrength) = HairOpacityStrengthOf(opacity, opacityStrength);
        *(float*)(ptr + AtmosLayout.HairSun.WideStart) = HairWideValue(wideStartCm, wideDark);
        *(float*)(ptr + AtmosLayout.HairSun.Share) = float.IsFinite(share) ? Math.Clamp(share, 0f, 1f) : 0.75f;
        *(float*)(ptr + AtmosLayout.HairSun.Brightness) = float.IsFinite(brightness) ? Math.Clamp(brightness, 0.05f, 4f) : 1.15f;
        *(float*)(ptr + AtmosLayout.HairSun.Shape) = float.IsFinite(shape) ? Math.Clamp(shape, 0f, 1f) : 0.33f;
        *(float*)(ptr + AtmosLayout.HairSun.Reach) = (float.IsFinite(reachCm) ? Math.Clamp(reachCm, 0.1f, 10f) : 1f) / 100f;
        *(float*)(ptr + AtmosLayout.HairSun.Depth) = (float.IsFinite(depthCm) ? Math.Clamp(depthCm, 0.1f, 20f) : 2f) / 100f;
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    public void PublishWaterOwn(bool on, bool ripples, float rippleStrength, bool glint, float glintStrength, float sunDeg, bool refract,
        float depthMax, bool absorb, float clarity, bool compare, bool caustics = false, float causticsStrength = 1f, float causticsDepth = 1f,
        bool dive = false, float diveStrength = 1f, uint waveBits = 0u)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.WaterOwn.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)(ptr + AtmosLayout.WaterOwn.Version) = 1;
        *(ulong*)(ptr + AtmosLayout.WaterOwn.PluginTick) = (ulong)Environment.TickCount64;
        *(uint*)(ptr + AtmosLayout.WaterOwn.Flags) = (on ? 1u : 0u) | (on && ripples ? 2u : 0u) | (on && glint ? 4u : 0u) | (on && refract ? 8u : 0u)
            | (on && absorb ? 16u : 0u) | (on && compare ? 32u : 0u) | (on && caustics ? 64u : 0u)
            | (on && dive ? 128u : 0u)
            | (on ? waveBits & 0xFFFFFF00u : 0u);
        *(float*)(ptr + AtmosLayout.WaterOwn.DiveStrength) = float.IsFinite(diveStrength) ? Math.Clamp(diveStrength, 0f, 4f) : 1f;
        *(float*)(ptr + AtmosLayout.WaterOwn.CausticsStrength) = float.IsFinite(causticsStrength) ? Math.Clamp(causticsStrength, 0f, 4f) : 1f;
        *(float*)(ptr + AtmosLayout.WaterOwn.CausticsDepth) = float.IsFinite(causticsDepth) ? Math.Clamp(causticsDepth, 0.25f, 4f) : 1f;
        *(float*)(ptr + AtmosLayout.WaterOwn.RippleStrength) = float.IsFinite(rippleStrength) ? Math.Clamp(rippleStrength, 0f, 2f) : 1f;
        *(float*)(ptr + AtmosLayout.WaterOwn.GlintStrength) = float.IsFinite(glintStrength) ? Math.Clamp(glintStrength, 0f, 4f) : 1f;
        *(float*)(ptr + AtmosLayout.WaterOwn.SunDeg) = float.IsFinite(sunDeg) ? Math.Clamp(sunDeg, 0.05f, 3f) : 0.27f;
        *(float*)(ptr + AtmosLayout.WaterOwn.DepthMax) = float.IsFinite(depthMax) ? Math.Clamp(depthMax, 1f, 200f) : 30f;
        *(float*)(ptr + AtmosLayout.WaterOwn.Clarity) = float.IsFinite(clarity) ? Math.Clamp(clarity, 0.25f, 4f) : 1f;
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    public readonly record struct CloudsK(bool Types, bool Cirrus, bool Banks, float Type, float Ragged, float CirrusCover, float CirrusHeightM,
        float BanksAmount, float Towers);
    public readonly record struct CloudsS(bool Moon, bool Shadows, float MoonStrength, float Night, float ShadowStrength, uint BreaksWord = 0u, uint RaysWord = 0u);
    /// <summary>"Middle clouds".</summary>
    public readonly record struct CloudsMid(float Ac, float As, float Cc, float HeightM);
    /// <summary>"Massive clouds in the sky zones".</summary>
    public readonly record struct TowersSky(float Amount, float HeightM, float BaseM);

    public float CloudsGlow = 1f;
    public void PublishClouds(bool on, bool hide, bool every, bool debug, float cover, float baseM, float thicknessM, float speed, float windDeg,
        float density, float sun, float sky, float fadeM, int steps, bool measure = false, CloudsK k = default, CloudsS s = default, bool mirror = false,
        bool cirrusReal = false, bool cirrusCompare = false, TowersSky? towers = null, bool towersCompare = false, CloudsMid? mid = null,
        bool midCompare = false, uint sunMoonBits = 0u)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.Clouds.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        static float F(float v, float lo, float hi, float def) => float.IsFinite(v) ? Math.Clamp(v, lo, hi) : def;
        *(uint*)(ptr + AtmosLayout.Clouds.Version) = 1;
        *(ulong*)(ptr + AtmosLayout.Clouds.PluginTick) = (ulong)Environment.TickCount64;
        *(uint*)(ptr + AtmosLayout.Clouds.Flags) = (on ? 1u : 0u) | (on && hide ? 2u : 0u) | (on && every ? 4u : 0u) | (on && debug ? 8u : 0u)
            | (measure ? CloudCover.FlagRead : 0u)
            | (on && k.Types ? 32u : 0u) | (on && k.Cirrus ? 64u : 0u) | (on && k.Banks ? 128u : 0u)
            | (on && s.Moon ? 256u : 0u) | (on && s.Shadows ? 512u : 0u)
            | (on && mirror ? 1024u : 0u)
            | (on && k.Cirrus && cirrusReal ? 2048u : 0u) | (on && k.Cirrus && cirrusReal && cirrusCompare ? 4096u : 0u)
            | (on && towers != null ? 8192u : 0u) | (on && towers != null && towersCompare ? 16384u : 0u)
            | (on && mid != null ? 32768u : 0u) | (on && mid != null && midCompare ? 65536u : 0u)
            | (sunMoonBits & 0xFFFE0000u);
        if (mid is { } md)
            *(uint*)(ptr + AtmosLayout.WeatherLayers.CloudsMid) = (uint)Math.Clamp(MathF.Round(F(md.Ac, 0f, 1f, 0f) * 255f), 0f, 255f)
                | ((uint)Math.Clamp(MathF.Round(F(md.As, 0f, 1f, 0f) * 255f), 0f, 255f) << 8)
                | ((uint)Math.Clamp(MathF.Round(F(md.Cc, 0f, 1f, 0f) * 255f), 0f, 255f) << 16)
                | ((uint)Math.Clamp(MathF.Round(F(md.HeightM, 1500f, 9000f, 4500f) / 50f), 0f, 255f) << 24);
        *(float*)(ptr + AtmosLayout.Clouds.Cover) = F(cover, 0f, 1f, 0.5f);
        *(float*)(ptr + AtmosLayout.Clouds.Base) = F(baseM, -500f, 10000f, 1500f);
        *(float*)(ptr + AtmosLayout.Clouds.Thickness) = F(thicknessM, 100f, 8000f, 1500f);
        *(float*)(ptr + AtmosLayout.Clouds.Speed) = F(speed, 0f, 100f, 12f);
        *(float*)(ptr + AtmosLayout.Clouds.WindDeg) = F(windDeg, -360f, 360f, 30f);
        *(float*)(ptr + AtmosLayout.Clouds.Density) = F(density, 0.25f, 4f, 1f);
        *(float*)(ptr + AtmosLayout.Clouds.Sun) = F(sun, 0f, 4f, 1f);
        *(float*)(ptr + AtmosLayout.Clouds.Sky) = F(sky, 0f, 4f, 1f);
        *(float*)(ptr + AtmosLayout.Clouds.Reach) = 60000f;
        *(float*)(ptr + AtmosLayout.Clouds.Fade) = F(fadeM, 1000f, 200000f, 30000f);
        *(float*)(ptr + AtmosLayout.Clouds.Size) = 3500f;
        *(float*)(ptr + AtmosLayout.Clouds.Glow) = 0.6f * (float.IsFinite(CloudsGlow) ? Math.Clamp(CloudsGlow, 0f, 1f) : 1f);
        var tw = towers ?? default;
        var twBits = towers == null ? 0u : ((uint)Math.Clamp(MathF.Round(F(tw.Amount, 0f, 1f, 0.5f) * 255f), 0f, 255f) << 8)
            | ((uint)Math.Clamp(MathF.Round(F(tw.HeightM, 2000f, 12750f, 11000f) / 50f), 0f, 255f) << 16)
            | ((uint)Math.Clamp(MathF.Round(-F(tw.BaseM, -6375f, 0f, -1500f) / 25f), 0f, 255f) << 24);
        *(uint*)(ptr + AtmosLayout.Clouds.Steps) = (uint)Math.Clamp(steps, 16, 128) | twBits;
        *(float*)(ptr + AtmosLayout.Clouds.KType) = F(k.Type, 0f, 1f, 0.5f);
        *(float*)(ptr + AtmosLayout.Clouds.KRagged) = F(k.Ragged, 0f, 1f, 0.35f);
        *(float*)(ptr + AtmosLayout.Clouds.KCirrus) = F(k.CirrusCover, 0f, 1f, 0f);
        *(float*)(ptr + AtmosLayout.Clouds.KCirrusH) = F(k.CirrusHeightM, 2000f, 20000f, 9000f);
        *(float*)(ptr + AtmosLayout.Clouds.KBanks) = F(k.BanksAmount, 0f, 1f, 0f);
        *(float*)(ptr + AtmosLayout.Clouds.KTowers) = F(k.Towers, 0f, 1f, 0f);
        if (on && (s.Moon || s.Shadows))
        {
            *(float*)(ptr + AtmosLayout.CloudsS.Moon) = F(s.MoonStrength, 0f, 2f, 1f);
            *(float*)(ptr + AtmosLayout.CloudsS.Night) = F(s.Night, 0f, 1f, 0f);
            *(float*)(ptr + AtmosLayout.CloudsS.MoonLight) = 2f;
            *(float*)(ptr + AtmosLayout.CloudsS.MoonFloor) = 0.35f;
            *(float*)(ptr + AtmosLayout.CloudsS.Shadow) = F(s.ShadowStrength, 0f, 1f, 1f);
            *(uint*)(ptr + AtmosLayout.CloudsS.ShadowSteps) = 24u | (s.Shadows ? s.BreaksWord & 0xFFFFFF00u : 0u);
            *(float*)(ptr + AtmosLayout.CloudsS.ShadowReach) = 12000f;
        }
        *(uint*)(ptr + AtmosLayout.CloudsS.Rays) = (s.Shadows ? s.RaysWord & 0x3FFFFFu : 0u) | (s.RaysWord & 0xFFC00000u);
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    public struct CloudsReading { public uint Status, Counts, CpuUs, Frames, Half; public float GpuMs; public uint SStatus, SShadowTexels; }

    public bool TryReadClouds(out CloudsReading r)
    {
        r = default;
        if (ptr == null) return false;
        var seqPtr = (uint*)(ptr + AtmosLayout.Clouds.ASeq);
        for (var attempt = 0; attempt < 4; ++attempt)
        {
            var s1 = Volatile.Read(ref *seqPtr);
            if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
            Thread.MemoryBarrier();
            var st = *(uint*)(ptr + AtmosLayout.Clouds.Status);
            var counts = *(uint*)(ptr + AtmosLayout.Clouds.Counts);
            var cpu = *(uint*)(ptr + AtmosLayout.Clouds.CpuUs);
            var frames = *(uint*)(ptr + AtmosLayout.Clouds.Frames);
            var half = *(uint*)(ptr + AtmosLayout.Clouds.Half);
            var gms = *(float*)(ptr + AtmosLayout.Clouds.GpuMs);
            var sst = *(uint*)(ptr + AtmosLayout.CloudsS.AStatus);
            var sst2 = *(uint*)(ptr + AtmosLayout.CloudsS.AShadowTexels);
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) != s1) continue;
            r.Status = st; r.Counts = counts; r.CpuUs = cpu; r.Frames = frames; r.Half = half; r.GpuMs = gms;
            r.SStatus = sst; r.SShadowTexels = sst2;
            return s1 != 0 && (st & 1u) != 0;
        }
        return false;
    }

    public bool TryReadCloudCover(byte[] dst, out uint status)
    {
        status = 0;
        if (ptr == null || dst == null || dst.Length < CloudCover.Bytes) return false;
        var seqPtr = (uint*)(ptr + AtmosLayout.Clouds.ASeq);
        for (var attempt = 0; attempt < 4; ++attempt)
        {
            var s1 = Volatile.Read(ref *seqPtr);
            if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
            Thread.MemoryBarrier();
            var st = *(uint*)(ptr + AtmosLayout.Clouds.Status);
            new ReadOnlySpan<byte>(ptr + AtmosLayout.Clouds.CovSeq, CloudCover.Bytes).CopyTo(dst);
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) != s1) continue;
            status = st;
            return s1 != 0 && (st & 1u) != 0;
        }
        return false;
    }

    public const int WeatherLayersMax = 6;
    public void PublishWeatherLayers(bool on, IReadOnlyList<ulong> hidden, uint wind = 0)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.WeatherLayers.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)(ptr + AtmosLayout.WeatherLayers.Version) = 1;
        *(ulong*)(ptr + AtmosLayout.WeatherLayers.PluginTick) = (ulong)Environment.TickCount64;
        *(uint*)(ptr + AtmosLayout.WeatherLayers.Flags) = on ? 1u : 0u;
        var n = on && hidden != null ? Math.Min(hidden.Count, WeatherLayersMax) : 0;
        *(uint*)(ptr + AtmosLayout.WeatherLayers.Count) = (uint)n;
        for (var i = 0; i < WeatherLayersMax; ++i)
        {
            var v = i < n ? hidden![i] : 0ul;
            *(uint*)(ptr + (AtmosLayout.WeatherLayers.HidePs + 4 * i)) = (uint)(v >> 32);
            *(uint*)(ptr + (AtmosLayout.WeatherLayers.HideIdx + 4 * i)) = (uint)(v & 0xFFFFFFFFul);
        }
        *(uint*)(ptr + AtmosLayout.WeatherLayers.WindFlags) = wind;
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    public struct WeatherLayersReading { public uint Status; public ulong[] Seen; public uint WindStatus; public uint WindLeft; }

    public bool TryReadWeatherLayers(out WeatherLayersReading r)
    {
        r = default;
        r.Seen = Array.Empty<ulong>();
        if (ptr == null) return false;
        var seqPtr = (uint*)(ptr + AtmosLayout.WeatherLayers.ASeq);
        var ps = stackalloc uint[WeatherLayersMax];
        var idx = stackalloc uint[WeatherLayersMax];
        for (var attempt = 0; attempt < 4; ++attempt)
        {
            var s1 = Volatile.Read(ref *seqPtr);
            if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
            Thread.MemoryBarrier();
            var st = *(uint*)(ptr + AtmosLayout.WeatherLayers.Status);
            var wst = *(uint*)(ptr + AtmosLayout.WeatherLayers.WindStatus);
            var wleft = *(uint*)(ptr + AtmosLayout.WeatherLayers.WindLeft);
            for (var i = 0; i < WeatherLayersMax; ++i)
            {
                ps[i] = *(uint*)(ptr + (AtmosLayout.WeatherLayers.SeenPs + 4 * i));
                idx[i] = *(uint*)(ptr + (AtmosLayout.WeatherLayers.SeenIdx + 4 * i));
            }
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) != s1) continue;
            r.Status = st;
            r.WindStatus = wst; r.WindLeft = wleft;
            var n = (int)Math.Min((st >> 8) & 0xFFu, (uint)WeatherLayersMax);
            r.Seen = new ulong[n];
            for (var i = 0; i < n; ++i) r.Seen[i] = ((ulong)ps[i] << 32) | idx[i];
            return s1 != 0 && (st & 1u) != 0;
        }
        return false;
    }

    public const int CharaBudgetMax = 12;
    public void PublishCharaBudget(bool asked, bool apply, bool player, int count, uint epoch, float radius, ReadOnlySpan<Vector3> pos,
        ReadOnlySpan<float> slack, bool mirror = false,
        bool limits = false, int limGear = 0, int limThick = 0, ReadOnlySpan<byte> rank = default, ReadOnlySpan<byte> size = default, ReadOnlySpan<byte> tag = default,
        int limRays = 0,
        float sizeFar = 0f)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.LampBake.CbSeq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        var n = Math.Clamp(count, 0, Math.Min(CharaBudgetMax, Math.Min(pos.Length, slack.Length)));
        limits = limits && rank.Length >= n && size.Length >= n && tag.Length >= n;
        *(uint*)(ptr + AtmosLayout.LampBake.CbFlags) = (asked ? 1u : 0u) | (apply ? 2u : 0u) | (player && n > 0 ? 4u : 0u) | (mirror ? 8u : 0u)
            | (limits ? 16u | ((uint)Math.Clamp(limGear, 0, CharaBudgetMax) << 8) | ((uint)Math.Clamp(limThick, 0, CharaBudgetMax) << 12)
                | ((uint)Math.Clamp(limRays, 0, CharaBudgetMax) << 16) : 0u)
            | (sizeFar > 0f && float.IsFinite(sizeFar) ? 32u : 0u);
        *(float*)(ptr + (AtmosLayout.LampBake.ReservedP + 24)) = sizeFar > 0f && float.IsFinite(sizeFar) ? Math.Clamp(sizeFar, 1f, 1000f) : 0f;
        *(uint*)(ptr + AtmosLayout.LampBake.CbCount) = (uint)n;
        *(uint*)(ptr + AtmosLayout.LampBake.CbEpoch) = epoch;
        *(float*)(ptr + AtmosLayout.LampBake.CbRadius) = float.IsFinite(radius) ? Math.Clamp(radius, 0.25f, 10f) : 1.5f;
        var packed = stackalloc uint[3];
        var more = stackalloc uint[6];
        for (var w = 0; w < 3; ++w) packed[w] = 0u;
        for (var w = 0; w < 6; ++w) more[w] = 0u;
        var xyz = stackalloc float[3 * CharaBudgetMax];
        for (var i = 0; i < CharaBudgetMax; ++i)
        {
            var v = i < n ? pos[i] : Vector3.Zero;
            xyz[3 * i] = v.X; xyz[3 * i + 1] = v.Y; xyz[3 * i + 2] = v.Z;
            var dm = i < n && float.IsFinite(slack[i]) ? (uint)Math.Clamp((int)MathF.Round(slack[i] * 10f), 0, 255) : 0u;
            packed[i / 4] |= dm << (8 * (i % 4));
            if (limits && i < n)
            {
                more[i / 4] |= (((uint)rank[i] & 0xFu) | (((uint)Math.Min((int)size[i], 15)) << 4)) << (8 * (i % 4));
                more[3 + i / 4] |= (uint)tag[i] << (8 * (i % 4));
            }
        }
        for (var j = 0; j < 3 * CharaBudgetMax; ++j) *(float*)(ptr + (AtmosLayout.LampBake.CbPos + 4 * j)) = xyz[j];
        for (var w = 0; w < 3; ++w) *(uint*)(ptr + (AtmosLayout.LampBake.CbSlack + 4 * w)) = packed[w];
        for (var w = 0; w < 6; ++w) *(uint*)(ptr + (AtmosLayout.LampBake.ReservedP + 4 * w)) = more[w];
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    public struct CharaBudgetReading
    {
        public uint Status, Matched, Unknown, Buffers, Reads, Check;
        public uint[] Given, Left;
        public float PlayerDist, PlayerDy;
    }

    public uint CharaBudgetStatusNow()
    {
        if (ptr == null) return 0u;
        var seqPtr = (uint*)(ptr + AtmosLayout.LampBake.CbASeq);
        for (var attempt = 0; attempt < 4; ++attempt)
        {
            var s1 = Volatile.Read(ref *seqPtr);
            if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
            Thread.MemoryBarrier();
            var st = *(uint*)(ptr + AtmosLayout.LampBake.CbStatus);
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) != s1) continue;
            return s1 != 0 ? st : 0u;
        }
        return 0u;
    }

    public bool TryReadCharaBudget(out CharaBudgetReading r)
    {
        r = default;
        r.Given = new uint[4]; r.Left = new uint[4];
        if (ptr == null) return false;
        var seqPtr = (uint*)(ptr + AtmosLayout.LampBake.CbASeq);
        for (var attempt = 0; attempt < 4; ++attempt)
        {
            var s1 = Volatile.Read(ref *seqPtr);
            if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
            Thread.MemoryBarrier();
            r.Status = *(uint*)(ptr + AtmosLayout.LampBake.CbStatus);
            r.Matched = *(uint*)(ptr + AtmosLayout.LampBake.CbMatched);
            for (var i = 0; i < 4; ++i)
            {
                r.Given[i] = *(uint*)(ptr + (AtmosLayout.LampBake.CbGiven + 4 * i));
                r.Left[i] = *(uint*)(ptr + (AtmosLayout.LampBake.CbLeft + 4 * i));
            }
            r.Unknown = *(uint*)(ptr + AtmosLayout.LampBake.CbUnknown);
            r.Buffers = *(uint*)(ptr + AtmosLayout.LampBake.CbBuffers);
            r.Reads = *(uint*)(ptr + AtmosLayout.LampBake.CbReads);
            r.PlayerDist = *(float*)(ptr + AtmosLayout.LampBake.CbPlayerDist);
            r.PlayerDy = *(float*)(ptr + AtmosLayout.LampBake.CbPlayerDy);
            r.Check = *(uint*)(ptr + AtmosLayout.LampBake.CbCheck);
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) != s1) continue;
            return s1 != 0 && (r.Status & 1u) != 0;
        }
        return false;
    }

    public void PublishWaterCine(uint flags, float shaftStrength, float shaftReach, float shaftSteps, float shaftWidth, float sparkleStrength,
        float sparkleSize, float detailStrength, float richness, float clarity, float crispPower, float fringe)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.WaterOwn.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        static float C(float v, float lo, float hi, float d) => float.IsFinite(v) ? Math.Clamp(v, lo, hi) : d;
        *(uint*)(ptr + AtmosLayout.WaterOwn.CineFlags) = flags;
        *(float*)(ptr + AtmosLayout.WaterOwn.ShaftStrength) = C(shaftStrength, 0f, 10f, 4f);
        *(float*)(ptr + AtmosLayout.WaterOwn.ShaftReach) = C(shaftReach, 10f, 300f, 80f);
        *(float*)(ptr + AtmosLayout.WaterOwn.ShaftSteps) = C(shaftSteps, 8f, 96f, 32f);
        *(float*)(ptr + AtmosLayout.WaterOwn.ShaftWidth) = C(shaftWidth, 1f, 10f, 4f);
        *(float*)(ptr + AtmosLayout.WaterOwn.SparkleStrength) = C(sparkleStrength, 0f, 10f, 3f);
        *(float*)(ptr + AtmosLayout.WaterOwn.SparkleSize) = C(sparkleSize, 0.25f, 4f, 1f);
        *(float*)(ptr + AtmosLayout.WaterOwn.DetailStrength) = C(detailStrength, 0f, 3f, 1f);
        *(float*)(ptr + AtmosLayout.WaterOwn.Richness) = C(richness, 0f, 2f, 0.6f);
        *(float*)(ptr + AtmosLayout.WaterOwn.CineClarity) = C(clarity, 0f, 1f, 0.5f);
        *(float*)(ptr + AtmosLayout.WaterOwn.CrispPower) = C(crispPower, 1f, 6f, 2f);
        *(float*)(ptr + AtmosLayout.WaterOwn.Fringe) = C(fringe, 0f, 3f, 1f);
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    public void PublishWaterW3(float foam, float amount, float crest)
    {
        if (!Ensure()) return;
        *(float*)(ptr + AtmosLayout.Mirror.W3Foam) = float.IsFinite(foam) ? Math.Clamp(foam, 0f, 1f) : 0f;
        *(float*)(ptr + AtmosLayout.Mirror.W3FoamAmount) = float.IsFinite(amount) ? Math.Clamp(amount, 0f, 1f) : 0.5f;
        *(float*)(ptr + AtmosLayout.Mirror.W3Crest) = float.IsFinite(crest) ? Math.Clamp(crest, 0f, 2f) : 0f;
    }
    public void PublishWaterWaves(float level, float height, float chop, float gameWaves, float fineStrength, float windDeg, float tessDensity = 4f)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.WaterOwn.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        static float C(float v, float lo, float hi, float d) => float.IsFinite(v) ? Math.Clamp(v, lo, hi) : d;
        *(float*)(ptr + AtmosLayout.WaterOwn.WaveLevel) = C(level, 0f, 1f, 0f);
        *(float*)(ptr + AtmosLayout.WaterOwn.WaveHeight) = C(height, 0f, 3f, 1f);
        *(float*)(ptr + AtmosLayout.WaterOwn.WaveChop) = C(chop, 0f, 1f, 0.5f);
        *(float*)(ptr + AtmosLayout.WaterOwn.GameWaves) = C(gameWaves, 0f, 1f, 1f);
        *(float*)(ptr + AtmosLayout.WaterOwn.FineStrength) = C(fineStrength, 0f, 3f, 1f);
        *(float*)(ptr + AtmosLayout.WaterOwn.WindDeg) = C(windDeg, -720f, 720f, 270f);
        *(float*)(ptr + AtmosLayout.WaterOwn.TessDensity) = C(tessDensity, 1f, 8f, 4f);
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    public struct WaterOwnReading
    {
        public uint Status, Drawn, Kept, CpuUs, Frames;
        public uint[] Crc, Info;
        public uint DiveStatus, DiveCounts, DiveCpuUs;
        public uint CineStatus, CineCpuUs;
        public uint WaveStatus, WaveDraws;
        public float WaveWindDeg, WaveWindLen, WaveLevelUsed;
        public uint TessStatus;
        public bool OceanRan => (WaveStatus & 256u) != 0;
        public bool OceanFailed => (WaveStatus & 512u) != 0;
        public bool RiverOceanRan => (WaveStatus & 2048u) != 0;
        public bool FlowOn => (WaveStatus & 16384u) != 0;
        public bool ParallaxOn => (WaveStatus & 32768u) != 0;
        public bool Stage2Fix => (Status & 0x8000u) != 0;
        public float OceanHeightM => (WaveStatus >> 16) / 100f;
    }

    public bool TryReadWaterOwn(out WaterOwnReading r)
    {
        r = default;
        if (ptr == null) return false;
        var seqPtr = (uint*)(ptr + AtmosLayout.WaterOwn.ASeq);
        for (var attempt = 0; attempt < 4; ++attempt)
        {
            var s1 = Volatile.Read(ref *seqPtr);
            if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
            Thread.MemoryBarrier();
            var st = *(uint*)(ptr + AtmosLayout.WaterOwn.Status);
            var counts = *(uint*)(ptr + AtmosLayout.WaterOwn.Counts);
            var cpu = *(uint*)(ptr + AtmosLayout.WaterOwn.CpuUs);
            var dst = *(uint*)(ptr + AtmosLayout.WaterOwn.DiveStatus);
            var dcn = *(uint*)(ptr + AtmosLayout.WaterOwn.DiveCounts);
            var dcu = *(uint*)(ptr + AtmosLayout.WaterOwn.DiveCpuUs);
            var cst = *(uint*)(ptr + AtmosLayout.WaterOwn.CineStatus);
            var ccu = *(uint*)(ptr + AtmosLayout.WaterOwn.CineCpuUs);
            var wst = *(uint*)(ptr + AtmosLayout.WaterOwn.WaveStatus);
            var wdr = *(uint*)(ptr + AtmosLayout.WaterOwn.WaveDraws);
            var wdg = *(float*)(ptr + AtmosLayout.WaterOwn.WaveWindDeg);
            var wln = *(float*)(ptr + AtmosLayout.WaterOwn.WaveWindLen);
            var wlv = *(float*)(ptr + AtmosLayout.WaterOwn.WaveLevelUsed);
            var tst = *(uint*)(ptr + AtmosLayout.WaterOwn.TessStatus);
            var crc = new uint[8]; var info = new uint[8];
            for (var i = 0; i < 8; ++i) { crc[i] = *(uint*)(ptr + AtmosLayout.WaterOwn.Crc + 4 * i); info[i] = *(uint*)(ptr + AtmosLayout.WaterOwn.Info + 4 * i); }
            var frames = *(uint*)(ptr + AtmosLayout.WaterOwn.Frames);
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) != s1) continue;
            r.Status = st; r.Drawn = counts & 0xFFFFu; r.Kept = counts >> 16; r.CpuUs = cpu; r.Crc = crc; r.Info = info; r.Frames = frames;
            r.DiveStatus = dst; r.DiveCounts = dcn; r.DiveCpuUs = dcu;
            r.CineStatus = cst; r.CineCpuUs = ccu;
            r.WaveStatus = wst; r.WaveDraws = wdr; r.WaveWindDeg = wdg; r.WaveWindLen = wln; r.WaveLevelUsed = wlv;
            r.TessStatus = tst;
            return s1 != 0 && (st & 1u) != 0;
        }
        return false;
    }

    public struct HairSunReading
    {
        public uint Status, CutDraws, OpaqueDraws, MaskDraws, SunPasses, UnknownCrc;
    }

    internal static uint HairSunFlags(bool softLight, bool softShadows, bool depthColour, bool compare, bool test, bool opacity, bool opacityCompare)
        => (softLight ? 1u : 0u) | (softShadows ? 2u : 0u) | (depthColour ? 4u : 0u) | (compare ? 8u : 0u) | (test ? 16u : 0u)
           | (opacity ? 32u : 0u) | (opacity && opacityCompare ? 64u : 0u);
    internal static float HairOpacityStrengthOf(bool opacity, float strength)
        => !opacity ? 0f : float.IsFinite(strength) ? Math.Clamp(strength, 0.1f, 8f) : 1f;

    public void PublishFace(bool lid, float lidStrength, float lidReachMm, bool wet, float wetStrength, float wetSharpness, bool white,
        float whiteStrength, float smallestPx, bool compare, bool view, bool sharp = false, float sharpPercent = 15f, bool crease = false,
        float creaseStrength = 1f, bool pupils = false, float pupilStrength = 1f, bool cornea = false, float corneaStrength = 1f,
        bool depth = false, float depthStrength = 1f, bool glow = false, float glowStrength = 1f)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.Face.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)(ptr + AtmosLayout.Face.Version) = 1;
        *(ulong*)(ptr + AtmosLayout.Face.PluginTick) = (ulong)Environment.TickCount64;
        var glowQ = float.IsFinite(glowStrength) ? (uint)Math.Clamp(MathF.Round(glowStrength / 2f * 255f), 0f, 255f) : 128u;
        *(uint*)(ptr + AtmosLayout.Face.Flags) = (lid ? 1u : 0u) | (wet ? 2u : 0u) | (white ? 4u : 0u) | (compare ? 8u : 0u) | (view ? 16u : 0u)
            | (sharp ? 64u : 0u) | (crease ? 128u : 0u)
            | (pupils ? 256u : 0u) | (cornea ? 512u : 0u) | (depth ? 1024u : 0u) | (glow ? 2048u : 0u) | (glowQ << 12);
        *(float*)(ptr + AtmosLayout.Face.PupilStrength) = float.IsFinite(pupilStrength) ? Math.Clamp(pupilStrength, 0f, 2f) : 1f;
        *(float*)(ptr + AtmosLayout.Face.CorneaStrength) = float.IsFinite(corneaStrength) ? Math.Clamp(corneaStrength, 0f, 2f) : 1f;
        *(float*)(ptr + AtmosLayout.Face.DepthStrength) = float.IsFinite(depthStrength) ? Math.Clamp(depthStrength, 0f, 2f) : 1f;
        *(float*)(ptr + AtmosLayout.Face.SharpShare) = float.IsFinite(sharpPercent) ? Math.Clamp(sharpPercent, 0f, 60f) / 100f : 0.15f;
        *(float*)(ptr + AtmosLayout.Face.CreaseStrength) = float.IsFinite(creaseStrength) ? Math.Clamp(creaseStrength, 0f, 1.5f) : 1f;
        *(float*)(ptr + AtmosLayout.Face.WetStrength) = float.IsFinite(wetStrength) ? Math.Clamp(wetStrength, 0f, 1f) : 1f;
        *(float*)(ptr + AtmosLayout.Face.WetGloss) = FaceGlossOf(wetSharpness);
        *(float*)(ptr + AtmosLayout.Face.LidStrength) = float.IsFinite(lidStrength) ? Math.Clamp(lidStrength, 0f, 2f) : 1f;
        *(float*)(ptr + AtmosLayout.Face.LidReach) = float.IsFinite(lidReachMm) ? Math.Clamp(lidReachMm, 0.5f, 8f) : 3.5f;
        *(float*)(ptr + AtmosLayout.Face.WhiteStrength) = float.IsFinite(whiteStrength) ? Math.Clamp(whiteStrength, 0f, 2f) : 1f;
        *(float*)(ptr + AtmosLayout.Face.MinPx) = float.IsFinite(smallestPx) ? Math.Clamp(smallestPx, 1f, 16f) : 3f;
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    /// <summary>The hair region's 2668.</summary>
    internal static float HairWideValue(float startCm, float dark)
    {
        if (!float.IsFinite(startCm) || startCm <= 0f) return 0f;
        var d = float.IsFinite(dark) ? Math.Clamp(dark, 0f, 1f) : 0f;
        return MathF.Round(d * 100f) + Math.Clamp(startCm, 0.5f, 15f) / 100f;
    }

    /// <summary>The wet highlight's Sharpness (0..1) as the gloss value the add-on writes (the G-buffer's RT1 y: 0.35 soft .. 0.04 sharp).</summary>
    internal static float FaceGlossOf(float sharpness)
    {
        var s = float.IsFinite(sharpness) ? Math.Clamp(sharpness, 0f, 1f) : 0.6f;
        return 0.35f * MathF.Pow(0.04f / 0.35f, s);
    }

    public struct FaceReading
    {
        public uint Status, GBufferDraws, MaterialDraws, Previews, Missing;
        public float PupilScale, PupilKey; public uint EyeDraws, GlowDraws;
    }

    /// <summary>The add-on's half of the faces' region, whole or not at all (false: an add-on older than 1.127 never writes it).</summary>
    public bool TryReadFace(out FaceReading r)
    {
        r = default;
        if (ptr == null) return false;
        var seqPtr = (uint*)(ptr + AtmosLayout.Face.ASeq);
        for (var attempt = 0; attempt < 4; ++attempt)
        {
            var s1 = Volatile.Read(ref *seqPtr);
            if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
            Thread.MemoryBarrier();
            r.Status = *(uint*)(ptr + AtmosLayout.Face.Status);
            var c = *(uint*)(ptr + AtmosLayout.Face.Counts);
            var l = *(uint*)(ptr + AtmosLayout.Face.Left);
            r.PupilScale = *(float*)(ptr + AtmosLayout.Face.PupilScale);
            r.PupilKey = *(float*)(ptr + AtmosLayout.Face.PupilKey);
            var e = *(uint*)(ptr + AtmosLayout.Face.EyeCounts);
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) != s1) continue;
            r.GBufferDraws = c & 0xFFFFu; r.MaterialDraws = c >> 16;
            r.Previews = l & 0xFFFFu; r.Missing = l >> 16;
            r.EyeDraws = e & 0xFFFFu; r.GlowDraws = e >> 16;
            return s1 != 0 && (r.Status & 1u) != 0;
        }
        return false;
    }

    public bool TryReadHairSun(out HairSunReading r)
    {
        r = default;
        if (ptr == null) return false;
        var seqPtr = (uint*)(ptr + AtmosLayout.HairSun.ASeq);
        for (var attempt = 0; attempt < 4; ++attempt)
        {
            var s1 = Volatile.Read(ref *seqPtr);
            if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
            Thread.MemoryBarrier();
            r.Status = *(uint*)(ptr + AtmosLayout.HairSun.Status);
            var c = *(uint*)(ptr + AtmosLayout.HairSun.Counts);
            r.UnknownCrc = *(uint*)(ptr + AtmosLayout.HairSun.UnknownCrc);
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) != s1) continue;
            r.CutDraws = c & 0xFFu;
            r.OpaqueDraws = (c >> 8) & 0xFFu;
            r.MaskDraws = (c >> 16) & 0xFFu;
            r.SunPasses = c >> 24;
            return s1 != 0 && (r.Status & 1u) != 0;
        }
        return false;
    }

    /// <summary>The clouds' word in the world cache's region's spare (3604; the clouds' own words are full).</summary>
    public void PublishCloudsX(uint word)
    {
        if (!Ensure()) return;
        *(uint*)(ptr + AtmosLayout.WorldGi.CloudsX) = word;
    }

    /// <summary>(package 345) The clouds' second word (3608), plain too.</summary>
    public void PublishCloudsY(uint word)
    {
        if (!Ensure()) return;
        *(uint*)(ptr + AtmosLayout.WorldGi.CloudsY) = word;
    }

    /// <summary>(package 353) The clouds' library, as the add-on has it.</summary>
    public uint CloudsSays() => ptr == null ? 0u : *(uint*)(ptr + AtmosLayout.WorldGi.CloudsSays);

    public void PublishMirror(uint flags, uint zone, uint waterFlags = 0)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.Mirror.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)(ptr + AtmosLayout.Mirror.Version) = 1;
        *(ulong*)(ptr + AtmosLayout.Mirror.PluginTick) = (ulong)Environment.TickCount64;
        *(uint*)(ptr + AtmosLayout.Mirror.Flags) = flags & 127u;
        *(uint*)(ptr + AtmosLayout.Mirror.Zone) = zone;
        *(uint*)(ptr + AtmosLayout.Mirror.WaterFlags) = waterFlags;
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    public void PublishPerfGpu(uint flags, int impK, float impFade, uint pomFlags = 0, uint hexSheetReq = 0, uint hexCmdSeq = 0, uint hexCmd = 0,
        System.Numerics.Vector3? player = null)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.PerfGpu.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)(ptr + AtmosLayout.PerfGpu.Version) = 1;
        *(ulong*)(ptr + AtmosLayout.PerfGpu.PluginTick) = (ulong)Environment.TickCount64;
        *(uint*)(ptr + AtmosLayout.PerfGpu.Flags) = flags & 0xFF1Du;
        var at = PackPlace(player);
        *(uint*)(ptr + AtmosLayout.PerfGpu.ReservedH) = (uint)at;
        *(uint*)(ptr + AtmosLayout.PerfGpu.ReservedP2) = (uint)(at >> 32);
        *(uint*)(ptr + AtmosLayout.PerfGpu.ImpK) = (uint)Math.Clamp(impK, 1, 4);
        *(float*)(ptr + AtmosLayout.PerfGpu.ImpFade) = Math.Clamp(impFade, 0f, 0.95f);
        *(uint*)(ptr + AtmosLayout.PerfGpu.PomFlags) = pomFlags & 0xFFFF0Fu;
        *(uint*)(ptr + AtmosLayout.PerfGpu.HexCmd) = hexCmd;
        *(uint*)(ptr + AtmosLayout.PerfGpu.HexCmdSeq) = hexCmdSeq;
        *(uint*)(ptr + AtmosLayout.PerfGpu.HexSheetReq) = hexSheetReq;
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    internal static ulong PackPlace(System.Numerics.Vector3? place)
    {
        if (place is not { } v || !(MathF.Abs(v.X) < 1023f && MathF.Abs(v.Y) < 1023f && MathF.Abs(v.Z) < 1023f)) return 0;
        static ulong One(float f) => (ulong)Math.Round((f + 1024.0) * (2097152.0 / 2048.0)) & 0x1FFFFFul;
        return One(v.X) | One(v.Y) << 21 | One(v.Z) << 42 | 1ul << 63;
    }

    public bool TryReadPerfGpu(out uint status)
    {
        status = 0;
        if (ptr == null) return false;
        var seqPtr = (uint*)(ptr + AtmosLayout.PerfGpu.ASeq);
        for (var attempt = 0; attempt < 4; ++attempt)
        {
            var s1 = Volatile.Read(ref *seqPtr);
            if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
            Thread.MemoryBarrier();
            status = *(uint*)(ptr + AtmosLayout.PerfGpu.Status);
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) != s1) continue;
            return s1 != 0 && (status & 1u) != 0;
        }
        return false;
    }

    public struct PomReading { public uint Shaders, Twins, Failed, Swaps, FirstHr, HexShaders, HexJudged, HexWaiting, HexHereYes, HexHereNo, HexDraws, HexSheetSerial, HexPicks; public bool HexBroken; }
    public bool TryReadPom(out PomReading r)
    {
        r = default;
        if (ptr == null) return false;
        var seqPtr = (uint*)(ptr + AtmosLayout.PerfGpu.ASeq);
        for (var attempt = 0; attempt < 4; ++attempt)
        {
            var s1 = Volatile.Read(ref *seqPtr);
            if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
            Thread.MemoryBarrier();
            var status = *(uint*)(ptr + AtmosLayout.PerfGpu.Status);
            r.Shaders = *(uint*)(ptr + AtmosLayout.PerfGpu.PomShaders); r.Twins = *(uint*)(ptr + AtmosLayout.PerfGpu.PomTwins);
            r.Failed = *(uint*)(ptr + AtmosLayout.PerfGpu.PomFailed); r.Swaps = *(uint*)(ptr + AtmosLayout.PerfGpu.PomSwaps);
            r.FirstHr = *(uint*)(ptr + AtmosLayout.PerfGpu.PomFirstHr);
            r.HexShaders = *(uint*)(ptr + AtmosLayout.PerfGpu.HexShaders);
            var hj = *(uint*)(ptr + AtmosLayout.PerfGpu.HexJudged);
            r.HexJudged = hj & 0x7FFFFFFFu; r.HexBroken = (hj & 0x80000000u) != 0;
            r.HexWaiting = *(uint*)(ptr + AtmosLayout.PerfGpu.HexWaiting); r.HexHereYes = *(uint*)(ptr + AtmosLayout.PerfGpu.HexHereYes);
            r.HexHereNo = *(uint*)(ptr + AtmosLayout.PerfGpu.HexHereNo); r.HexDraws = *(uint*)(ptr + AtmosLayout.PerfGpu.HexDraws);
            r.HexSheetSerial = *(uint*)(ptr + AtmosLayout.PerfGpu.HexSheetSerial); r.HexPicks = *(uint*)(ptr + AtmosLayout.PerfGpu.HexPicks);
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) != s1) continue;
            return s1 != 0 && (status & 1u) != 0;
        }
        return false;
    }

    public struct MirrorReading
    {
        public uint Status, Culled, Under, Outside, Rect, Tested, Untested, Redrawn, CpuUs, MeshesReady, MeshesPending, MeshesCant, PlaneMisses;
        public uint LibKinds, LibKb, Placed, Matched, Missing, WithKind, Drawn, Check48;
        public uint LibOnly, Without, InView, InViewKind, Varied, Unplaced, RStatus, RCpuUs, RDraws;
        public float Margin;
    }

    public bool TryReadMirror(out MirrorReading r)
    {
        r = default;
        if (ptr == null) return false;
        var seqPtr = (uint*)(ptr + AtmosLayout.Mirror.ASeq);
        for (var attempt = 0; attempt < 4; ++attempt)
        {
            var s1 = Volatile.Read(ref *seqPtr);
            if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
            Thread.MemoryBarrier();
            r.Status = *(uint*)(ptr + AtmosLayout.Mirror.Status); r.Culled = *(uint*)(ptr + AtmosLayout.Mirror.Culled); r.Under = *(uint*)(ptr + AtmosLayout.Mirror.CulledUnder); r.Outside = *(uint*)(ptr + AtmosLayout.Mirror.CulledOutside);
            r.Rect = *(uint*)(ptr + AtmosLayout.Mirror.CulledRect); r.Tested = *(uint*)(ptr + AtmosLayout.Mirror.Tested); r.Untested = *(uint*)(ptr + AtmosLayout.Mirror.Untested); r.Redrawn = *(uint*)(ptr + AtmosLayout.Mirror.Redrawn);
            r.CpuUs = *(uint*)(ptr + AtmosLayout.Mirror.CpuUs); r.MeshesReady = *(uint*)(ptr + AtmosLayout.Mirror.MeshesReady); r.MeshesPending = *(uint*)(ptr + AtmosLayout.Mirror.MeshesPending); r.MeshesCant = *(uint*)(ptr + AtmosLayout.Mirror.MeshesCant);
            r.Margin = *(float*)(ptr + AtmosLayout.Mirror.Margin); r.PlaneMisses = *(uint*)(ptr + AtmosLayout.Mirror.PlaneMisses);
            r.LibKinds = *(uint*)(ptr + AtmosLayout.Mirror.LibKinds); r.LibKb = *(uint*)(ptr + AtmosLayout.Mirror.LibKb); r.Placed = *(uint*)(ptr + AtmosLayout.Mirror.Placed); r.Matched = *(uint*)(ptr + AtmosLayout.Mirror.Matched);
            r.Missing = *(uint*)(ptr + AtmosLayout.Mirror.Missing); r.WithKind = *(uint*)(ptr + AtmosLayout.Mirror.WithKind); r.Drawn = *(uint*)(ptr + AtmosLayout.Mirror.Drawn); r.Check48 = *(uint*)(ptr + AtmosLayout.Mirror.Check48);
            r.LibOnly = *(uint*)(ptr + AtmosLayout.Mirror.LibOnly); r.Without = *(uint*)(ptr + AtmosLayout.Mirror.Without); r.InView = *(uint*)(ptr + AtmosLayout.Mirror.InView); r.InViewKind = *(uint*)(ptr + AtmosLayout.Mirror.InViewKind);
            r.Varied = *(uint*)(ptr + AtmosLayout.Mirror.Varied); r.Unplaced = *(uint*)(ptr + AtmosLayout.Mirror.Unplaced); r.RStatus = *(uint*)(ptr + AtmosLayout.Mirror.RStatus); r.RCpuUs = *(uint*)(ptr + AtmosLayout.Mirror.RCpuUs);
            r.RDraws = *(uint*)(ptr + AtmosLayout.Mirror.RDraws);
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) != s1) continue;
            return s1 != 0 && (r.Status & 1u) != 0;
        }
        return false;
    }

    private uint Read(int off) => ptr == null ? 0u : Volatile.Read(ref *(uint*)(ptr + off));
    public uint AddonMinor => Read(AtmosLayout.Fog.AddonMinor);
    public uint FogStatus => Read(AtmosLayout.Fog.FogStatus);
    public uint FogSize => Read(AtmosLayout.Fog.FogStatus2);
    public uint LampStatus => Read(AtmosLayout.Fog.LampStatus);
    public uint FogStatus3 => Read(AtmosLayout.Fog.FogStatus3);
    public uint EmCounts => Read(AtmosLayout.Fog.EmCounts);
    public uint GlowStatus => Read(AtmosLayout.Fog.GlowStatus);
    public uint FxFogStatus => Read(AtmosLayout.Fog.FxStatus);
    public uint PrecipStatus => Read(AtmosLayout.Fog.PrecipStatus);
    public uint PrecipCounts => Read(AtmosLayout.Fog.PrecipCounts);
    public uint GearReflStatus => Read(AtmosLayout.GearRefl.Status);
    public uint GearReflCounts => Read(AtmosLayout.GearRefl.Counts);
    public uint FxFogCounts => Read(AtmosLayout.Fog.FxCounts);
    public uint FogFixStatus => Read(AtmosLayout.FogFixes.Status);
    public uint FogFixStatus2 => Read(AtmosLayout.FogFixes.Status2);
    public uint FogSmokeCounts => Read(AtmosLayout.FogFixes.SmokeCounts);
    public uint FogSmokeCrc(int i) => i >= 0 && i < 4 ? Read(2860 + 4 * i) : 0u;
    public uint FogAfterStatus => Read(AtmosLayout.Fog.FxfogStatus);
    public uint FogGlowCounts => Read(AtmosLayout.Fog.GlowCounts);
    public uint FogDustCounts => Read(AtmosLayout.Fog.DustCounts);
    public uint FogGlowCrc(int i) => i >= 0 && i < 4 ? Read(AtmosLayout.Fog.GlowCrcs + 4 * i) : 0u;
    public uint Fog157Status => Read(AtmosLayout.Fog157Status.Status);
    public uint Fog157Skips => Read(AtmosLayout.Fog157Status.SkipFrames);
    public float Fog157Opacity => ptr == null ? -1f : Volatile.Read(ref *(float*)(ptr + AtmosLayout.Fog157Status.Opacity150));
    public float Fog157WaterH => ptr == null ? 0f : Volatile.Read(ref *(float*)(ptr + AtmosLayout.Fog157Status.WaterH));
    public uint Fog157March => Read(AtmosLayout.Fog157Status.March);

    public struct FluidDisc { public float X, Y, Z, Vx, Vz, R; }
    public const int FluidDiscMax = 10;
    public uint FogFluidSizeWord;
    public void PublishFogFluid(bool on, bool view, bool paused, bool havePlayer, bool firstIsPlayer, float strength, float close, float curl,
        Vector3 player, ReadOnlySpan<FluidDisc> discs, uint resets)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.Stack.FmSeq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        var n = havePlayer ? Math.Clamp(discs.Length, 0, FluidDiscMax) : 0;
        *(uint*)(ptr + AtmosLayout.Stack.FmFlags) = 1u | (on ? 2u : 0u) | (on && view ? 4u : 0u) | (paused ? 8u : 0u) | (havePlayer ? 16u : 0u)
            | (havePlayer && firstIsPlayer && n > 0 ? 32u : 0u);
        *(float*)(ptr + AtmosLayout.Stack.FmStrength) = float.IsFinite(strength) ? Math.Clamp(strength, 0f, 2f) : 1f;
        *(float*)(ptr + AtmosLayout.Stack.FmClose) = float.IsFinite(close) ? Math.Clamp(close, 3f, 60f) : 15f;
        *(float*)(ptr + AtmosLayout.Stack.FmCurl) = float.IsFinite(curl) ? Math.Clamp(curl, 0f, 1f) : 0f;
        *(float*)(ptr + AtmosLayout.Stack.FmAnchorX) = havePlayer ? player.X : 0f;
        *(float*)(ptr + AtmosLayout.Stack.FmAnchorY) = havePlayer ? player.Y : 0f;
        *(float*)(ptr + AtmosLayout.Stack.FmAnchorZ) = havePlayer ? player.Z : 0f;
        *(uint*)(ptr + AtmosLayout.Stack.FmDiscs) = (uint)n | ((resets & 0xFFu) << 8);
        *(uint*)(ptr + AtmosLayout.Stack.FmSize) = FogFluidSizeWord;
        *(ulong*)(ptr + AtmosLayout.Stack.FmTick) = (ulong)Environment.TickCount64;
        static uint I16(float v) => (uint)(ushort)(short)Math.Clamp((int)MathF.Round(float.IsFinite(v) ? v * 100f : 0f), -32767, 32767);
        var w = stackalloc uint[3 * FluidDiscMax];
        for (var i = 0; i < n; ++i)
        {
            var d = discs[i];
            w[3 * i] = I16(d.X - player.X) | (I16(d.Z - player.Z) << 16);
            w[3 * i + 1] = I16(d.Vx) | (I16(d.Vz) << 16);
            w[3 * i + 2] = (uint)Math.Clamp((int)MathF.Round(float.IsFinite(d.R) ? d.R * 100f : 35f), 0, 65535) | (I16(d.Y - player.Y) << 16);
        }
        for (var j = 0; j < 3 * FluidDiscMax; ++j) *(uint*)(ptr + (AtmosLayout.LampBake.FmDisc + 4 * j)) = w[j];
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }
    public void PublishDust(bool on, bool motion, bool powderOn, float streamers, float powder, float size, float life, float windX, float windZ,
        float opacity, float tint, uint tintRgb, uint count, float turb, bool powderSoft = false, float baseShare = 0f, bool baseSoft = false,
        bool tintGround = false, bool sway = false, float swayAmount = 1f, float swayGusts = 0f, bool gameWind = false, bool motes = false,
        float moteAmount = 0.3f, float moteSize = 0.004f, float moteBright = 1f, float sunNow = 1f, bool swayHold = false,
        bool fall = false, float fallAmount = 1f, bool grass = false, float grassAmount = 1f,
        bool gusts = false, float gustsAmount = 1f,
        bool powderGround = false, bool streamersOpen = false)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.Mirror.DustSeq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        static float C(float v, float lo, float hi, float def) => float.IsFinite(v) ? Math.Clamp(v, lo, hi) : def;
        *(uint*)(ptr + AtmosLayout.Mirror.DustFlags) = 1u | (on ? 2u : 0u) | (on && motion ? 4u : 0u) | (on && powderOn ? 8u : 0u)
            | (on && powderSoft ? 16u : 0u) | (on && baseSoft ? 32u : 0u) | (on && tintGround ? 64u : 0u)
            | ((uint)Math.Clamp((int)MathF.Round(C(baseShare, 0f, 0.5f, 0f) * (255f / 0.5f)), 0, 255) << 8)
            | (on && powderGround ? 128u : 0u) | (on && streamersOpen ? 65536u : 0u);
        *(float*)(ptr + AtmosLayout.Mirror.DustStreamers) = C(streamers, 0f, 1f, 0f);
        *(float*)(ptr + AtmosLayout.Mirror.DustPowder) = C(powder, 0f, 5f, 0f);
        *(float*)(ptr + AtmosLayout.Mirror.DustSize) = C(size, 0.005f, 0.6f, 0.12f);
        *(float*)(ptr + AtmosLayout.Mirror.DustLife) = C(life, 0.5f, 8f, 3f);
        *(float*)(ptr + AtmosLayout.Mirror.DustWindX) = C(windX, -40f, 40f, 0f);
        *(float*)(ptr + AtmosLayout.Mirror.DustWindZ) = C(windZ, -40f, 40f, 0f);
        *(float*)(ptr + AtmosLayout.Mirror.DustOpacity) = C(opacity, 0f, 1f, 0.35f);
        *(float*)(ptr + AtmosLayout.Mirror.DustTint) = C(tint, 0f, 1f, 0.5f);
        *(uint*)(ptr + AtmosLayout.Mirror.DustTintRgb) = tintRgb & 0xFFFFFFu;
        *(ulong*)(ptr + AtmosLayout.Mirror.DustTick) = (ulong)Environment.TickCount64;
        *(uint*)(ptr + AtmosLayout.Mirror.DustCount) = Math.Clamp(count, 1000u, 50000u);
        *(float*)(ptr + AtmosLayout.Mirror.DustTurb) = C(turb, 0f, 3f, 1f);
        static uint Q(float v, float lo, float hi) => (uint)Math.Clamp((int)MathF.Round((float.IsFinite(v) ? Math.Clamp(v, lo, hi) : 1f) * 32f), 0, 255);
        *(uint*)(ptr + AtmosLayout.Mirror.AirFlags) = (sway ? 1u : 0u) | (gameWind ? 2u : 0u) | (motes ? 4u : 0u) | (swayHold ? 8u : 0u)
            | (fall ? 16u | (Q(fallAmount, 1f, 6f) << 8) : 0u) | (grass ? 32u | (Q(grassAmount, 0.25f, 4f) << 16) : 0u)
            | (gusts ? 64u | ((uint)Math.Clamp((int)MathF.Round((float.IsFinite(gustsAmount) ? Math.Clamp(gustsAmount, 0f, 4f) : 1f) * 50f), 0, 200) << 24) : 0u);
        *(float*)(ptr + AtmosLayout.Mirror.SwayAmount) = C(swayAmount, 0.25f, 4f, 1f);
        *(float*)(ptr + AtmosLayout.Mirror.SwayGusts) = C(swayGusts, 0f, 1f, 0f);
        *(float*)(ptr + AtmosLayout.Mirror.MoteAmount) = C(moteAmount, 0f, 1f, 0.3f);
        *(float*)(ptr + AtmosLayout.Mirror.MoteSize) = C(moteSize, 0.0005f, 0.05f, 0.004f);
        *(float*)(ptr + AtmosLayout.Mirror.MoteBright) = C(moteBright, 0f, 8f, 1f);
        *(float*)(ptr + AtmosLayout.Mirror.SunNow) = C(sunNow, 0f, 1.5f, 1f);
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }
    public uint DustStatus => Read(AtmosLayout.GiLamps.DustStatus);
    public uint DustFrames => Read(AtmosLayout.GiLamps.DustFrames);
    public void PublishSnowfall(bool on, bool compare, bool test, bool gameWind, float amount, float size, float speed, float flutter, float far,
        uint cap, float carry, float windX, float windZ, float melt = 0f, uint landCap = 3000u, bool landMoving = true, float visibility = 1f)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.Surfaces.FallSeq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        static float C(float v, float lo, float hi, float def) => float.IsFinite(v) ? Math.Clamp(v, lo, hi) : def;
        var tick = (uint)Environment.TickCount64;
        *(uint*)(ptr + AtmosLayout.Surfaces.FallFlags) = 1u | (on ? 2u : 0u) | (on && compare ? 4u : 0u) | (on && test ? 8u : 0u) | (gameWind ? 16u : 0u)
            | (VisBits(visibility) << 16);
        *(uint*)(ptr + AtmosLayout.Surfaces.FallTick) = tick != 0 ? tick : 1u;
        *(float*)(ptr + AtmosLayout.Surfaces.FallAmount) = C(amount, 0f, 16f, 2f);
        *(float*)(ptr + AtmosLayout.Surfaces.FallSize) = C(size, 0.002f, 0.08f, 0.015f);
        *(float*)(ptr + AtmosLayout.Surfaces.FallSpeed) = C(speed, 0.1f, 5f, 1f);
        *(float*)(ptr + AtmosLayout.Surfaces.FallFlutter) = C(flutter, 0f, 3f, 1f);
        *(float*)(ptr + AtmosLayout.Surfaces.FallFar) = C(far, 8f, 40f, 24f);
        *(uint*)(ptr + AtmosLayout.Surfaces.FallCap) = Math.Clamp(cap, 1000u, 200000u);
        *(float*)(ptr + AtmosLayout.Surfaces.FallCarry) = C(carry, 0f, 1f, 0.3f);
        *(float*)(ptr + AtmosLayout.Surfaces.FallWindX) = C(windX, -40f, 40f, 0f);
        *(float*)(ptr + AtmosLayout.Surfaces.FallWindZ) = C(windZ, -40f, 40f, 0f);
        *(float*)(ptr + AtmosLayout.Surfaces.FallMelt) = on ? C(melt, 0f, 3f, 0f) : 0f;
        *(uint*)(ptr + AtmosLayout.Surfaces.FallLandCap) = Math.Clamp(landCap, 100u, 50000u) | (landMoving ? 0x80000000u : 0u);
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }
    public uint SnowfallStatus => Read(AtmosLayout.Surfaces.FallStatus);
    public uint SnowfallAlive => Read(AtmosLayout.Surfaces.FallAlive);
    public uint SnowfallSkipped => Read(AtmosLayout.Surfaces.FallSkipped);
    public uint SnowfallUs => Read(AtmosLayout.Surfaces.FallUs);
    public uint SnowfallLanded => Read(AtmosLayout.Surfaces.FallLanded);
    private static uint VisBits(float v)
    {
        if (!float.IsFinite(v)) return 0u;
        var q = (uint)Math.Clamp(MathF.Round(Math.Clamp(v, 0.25f, 4f) * 32f), 8f, 128f);
        return q == 32u ? 0u : q;
    }

    public void PublishRainfall(bool on, bool compare, bool test, bool gameLean, bool gameWind, float amount, float streak, float thick,
        float speed, float carry, float bright, float splash, float far, uint cap, float windX, float windZ, bool rings = false, bool land = false,
        bool drips = false, bool dripView = false, float dripAmount = 1f, float dripEdge = 1.5f, float visibility = 1f)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.Stack.RainSeq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        static float C(float v, float lo, float hi, float def) => float.IsFinite(v) ? Math.Clamp(v, lo, hi) : def;
        var tick = (uint)Environment.TickCount64;
        *(uint*)(ptr + AtmosLayout.Stack.RainFlags) = 1u | (on ? 2u : 0u) | (on && compare ? 4u : 0u) | (on && test ? 8u : 0u)
            | (gameLean ? 16u : 0u) | (gameWind ? 32u : 0u)
            | (on && rings ? 64u : 0u) | (on && land ? 128u : 0u)
            | (on && drips ? 256u : 0u) | (on && drips && dripView ? 512u : 0u)
            | (VisBits(visibility) << 16);
        *(uint*)(ptr + AtmosLayout.Stack.RainTick) = tick != 0 ? tick : 1u;
        *(float*)(ptr + AtmosLayout.Stack.RainAmount) = C(amount, 0f, 32f, 2f);
        *(float*)(ptr + AtmosLayout.Stack.RainStreak) = C(streak, 0.002f, 0.1f, 0.02f);
        *(float*)(ptr + AtmosLayout.Stack.RainThick) = C(thick, 0.0003f, 0.01f, 0.0015f);
        *(float*)(ptr + AtmosLayout.Stack.RainSpeed) = C(speed, 0.3f, 2f, 1f);
        *(float*)(ptr + AtmosLayout.Stack.RainCarry) = C(carry, 0f, 1f, 0.3f);
        *(float*)(ptr + AtmosLayout.Stack.RainBright) = C(bright, 0f, 2f, 1f);
        *(float*)(ptr + AtmosLayout.Stack.RainSplash) = C(splash, 0f, 1f, 0.25f);
        *(float*)(ptr + AtmosLayout.Stack.RainFar) = C(far, 8f, 40f, 20f);
        var dA = (uint)Math.Clamp(MathF.Round(C(dripAmount, 0f, 2f, 1f) * 31.5f), 0f, 63f);
        var dE = (uint)Math.Clamp(MathF.Round((C(dripEdge, 0.5f, 3.65f, 1.5f) - 0.5f) / 0.05f), 0f, 63f);
        *(uint*)(ptr + AtmosLayout.Stack.RainCap) = Math.Clamp(cap, 1000u, 400000u) | (on && drips ? (dA << 20) | (dE << 26) : 0u);
        *(float*)(ptr + AtmosLayout.Stack.RainWindX) = C(windX, -40f, 40f, 0f);
        *(float*)(ptr + AtmosLayout.Stack.RainWindZ) = C(windZ, -40f, 40f, 0f);
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }
    public uint RainfallStatus => Read(AtmosLayout.Stack.RainStatus);
    public uint RainfallAlive => Read(AtmosLayout.Stack.RainAlive);
    public uint RainfallSkipped => Read(AtmosLayout.Stack.RainSkipped);
    public void PublishFogFluid2(bool scenery, bool banks, bool fine, bool compare, float density, float height, float wisps, float bright,
        bool half = false,
        bool wispsOld = false)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.Stack.FmSeq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)(ptr + AtmosLayout.Camera.Fm2Flags) = 1u | (scenery ? 2u : 0u) | (banks ? 4u : 0u) | (fine ? 8u : 0u) | (fine && compare ? 16u : 0u)
            | (fine && half ? 32u : 0u) | (fine && wispsOld ? 64u : 0u);
        *(float*)(ptr + AtmosLayout.Camera.Fm2Density) = float.IsFinite(density) ? Math.Clamp(density, 0f, 8f) : 2f;
        *(float*)(ptr + AtmosLayout.Camera.Fm2Height) = float.IsFinite(height) ? Math.Clamp(height, 0.2f, 4f) : 1.5f;
        *(float*)(ptr + AtmosLayout.Camera.Fm2Wisps) = float.IsFinite(wisps) ? Math.Clamp(wisps, 0f, 1f) : 0.6f;
        *(float*)(ptr + AtmosLayout.Camera.Fm2Bright) = float.IsFinite(bright) ? Math.Clamp(bright, 0f, 4f) : 1f;
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }
    public uint FogFluid2Status => Read(AtmosLayout.Stack.Fm2Status);
    public float FogFluidGpuFine => ptr == null ? -1f : Volatile.Read(ref *(float*)(ptr + AtmosLayout.Stack.FmGpuFine));
    public float FogFluidGpuScenery => ptr == null ? -1f : Volatile.Read(ref *(float*)(ptr + AtmosLayout.Stack.FmGpuScenery));
    public uint FogFluidStatus => Read(AtmosLayout.Stack.FmStatus);
    public uint FogFluidSteps => Read(AtmosLayout.Stack.FmSteps);
    public float FogFluidGpuSolve => ptr == null ? -1f : Volatile.Read(ref *(float*)(ptr + AtmosLayout.Stack.FmGpuSolve));
    public float FogFluidGpuMarch => ptr == null ? -1f : Volatile.Read(ref *(float*)(ptr + AtmosLayout.Stack.FmGpuMarch));

    public struct StepSent { public float X, Y, Z, Weight; public long TickMs; }
    public const int StepsMax = 7;
    public void PublishSparkle(bool on, bool onSnow, bool onPicked, bool test, bool tag, float strength, float density, float size, float clear,
        bool steps, Vector3 player, ReadOnlySpan<StepSent> list)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.LampChara.SsSeq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        var n = steps ? Math.Clamp(list.Length, 0, StepsMax) : 0;
        *(uint*)(ptr + AtmosLayout.LampChara.SsTick) = (uint)Environment.TickCount64;
        *(uint*)(ptr + AtmosLayout.LampChara.SsFlags) = 1u | (on ? 2u : 0u) | (on && onSnow ? 4u : 0u) | (on && onPicked ? 8u : 0u) | (on && test ? 16u : 0u)
            | (on && onPicked && tag ? 32u : 0u)
            | (steps ? 256u : 0u) | ((uint)n << 16);
        *(float*)(ptr + AtmosLayout.LampChara.SsStrength) = float.IsFinite(strength) ? Math.Clamp(strength, 0f, 4f) : 1f;
        *(float*)(ptr + AtmosLayout.LampChara.SsDensity) = float.IsFinite(density) ? Math.Clamp(density, 0f, 1f) : 0.5f;
        *(float*)(ptr + AtmosLayout.LampChara.SsSize) = float.IsFinite(size) ? Math.Clamp(size, 0.5f, 3f) : 1f;
        *(float*)(ptr + AtmosLayout.LampChara.SsClear) = float.IsFinite(clear) ? Math.Clamp(clear, 0f, 1f) : 1f;
        *(float*)(ptr + AtmosLayout.LampChara.StAnchorX) = steps ? player.X : 0f;
        *(float*)(ptr + AtmosLayout.LampChara.StAnchorY) = steps ? player.Y : 0f;
        *(float*)(ptr + AtmosLayout.LampChara.StAnchorZ) = steps ? player.Z : 0f;
        static uint I16(float v) => (uint)(ushort)(short)Math.Clamp((int)MathF.Round(float.IsFinite(v) ? v * 100f : 0f), -32767, 32767);
        var w = stackalloc uint[2 * StepsMax];
        for (var i = 0; i < 2 * StepsMax; ++i) w[i] = 0u;
        for (var i = 0; i < n; ++i)
        {
            var e = list[i];
            var dy = (uint)(byte)(sbyte)Math.Clamp((int)MathF.Round(float.IsFinite(e.Y - player.Y) ? (e.Y - player.Y) / 0.04f : 0f), -127, 127);
            var wt = (uint)Math.Clamp((int)MathF.Round(float.IsFinite(e.Weight) ? e.Weight * 255f : 0f), 1, 255);
            w[2 * i] = I16(e.X - player.X) | (I16(e.Z - player.Z) << 16);
            w[2 * i + 1] = ((uint)e.TickMs & 0xFFFFu) | (dy << 16) | (wt << 24);
        }
        for (var j = 0; j < 8; ++j) *(uint*)(ptr + (AtmosLayout.LampChara.StStep + 4 * j)) = w[j];
        for (var j = 0; j < 6; ++j) *(uint*)(ptr + (AtmosLayout.CloudsS.StStep2 + 4 * j)) = w[8 + j];
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }
    public uint SparkleStatus => Read(AtmosLayout.LampChara.SsStatus);

    private void Gone(int seqAt, int tickAt)
    {
        var s = (uint*)(ptr + seqAt);
        var v = Volatile.Read(ref *s);
        if ((v & 1u) != 0) v++;
        Volatile.Write(ref *s, v + 1);
        Thread.MemoryBarrier();
        *(ulong*)(ptr + tickAt) = 0;
        Thread.MemoryBarrier();
        Volatile.Write(ref *s, v + 2);
    }

    public void Dispose()
    {
        if (ptr != null)
        {
            *(uint*)(ptr + AtmosLayout.WorldGi.CloudsX) = 0u;
            Gone(AtmosLayout.GiLamps.Seq, AtmosLayout.GiLamps.PluginTick);
            Gone(AtmosLayout.Face.Seq, AtmosLayout.Face.PluginTick);
            Gone(AtmosLayout.Clouds.Seq, AtmosLayout.Clouds.PluginTick);
            Gone(AtmosLayout.WeatherLayers.Seq, AtmosLayout.WeatherLayers.PluginTick);
            var seqPtr = (uint*)(ptr + AtmosLayout.Fog.Seq);
            var seq = Volatile.Read(ref *seqPtr);
            if ((seq & 1u) != 0) seq++;
            Volatile.Write(ref *seqPtr, seq + 1);
            Thread.MemoryBarrier();
            *(ulong*)(ptr + AtmosLayout.Fog.PluginTick) = 0;
            *(uint*)(ptr + AtmosLayout.Fog.FogFlags) = 0;
            Thread.MemoryBarrier();
            Volatile.Write(ref *seqPtr, seq + 2);
            var camSeq = (uint*)(ptr + AtmosLayout.Camera.Seq);
            var cs = Volatile.Read(ref *camSeq);
            if ((cs & 1u) != 0) cs++;
            Volatile.Write(ref *camSeq, cs + 1);
            Thread.MemoryBarrier();
            *(ulong*)(ptr + AtmosLayout.Camera.PluginTick) = 0;
            *(uint*)(ptr + AtmosLayout.Camera.Mode) = 0;
            Thread.MemoryBarrier();
            Volatile.Write(ref *camSeq, cs + 2);
            var stSeq = (uint*)(ptr + AtmosLayout.Stack.Seq);
            var ss = Volatile.Read(ref *stSeq);
            if ((ss & 1u) != 0) ss++;
            Volatile.Write(ref *stSeq, ss + 1);
            Thread.MemoryBarrier();
            *(ulong*)(ptr + AtmosLayout.Stack.PluginTick) = 0;
            *(uint*)(ptr + AtmosLayout.Stack.State) = 0;
            Thread.MemoryBarrier();
            Volatile.Write(ref *stSeq, ss + 2);
            var lfSeq = (uint*)(ptr + AtmosLayout.Leaves.Seq);
            var ls = Volatile.Read(ref *lfSeq);
            if ((ls & 1u) != 0) ls++;
            Volatile.Write(ref *lfSeq, ls + 1);
            Thread.MemoryBarrier();
            *(ulong*)(ptr + AtmosLayout.Leaves.PluginTick) = 0;
            *(uint*)(ptr + AtmosLayout.Leaves.Flags) = 0;
            Thread.MemoryBarrier();
            Volatile.Write(ref *lfSeq, ls + 2);
            var suSeq = (uint*)(ptr + AtmosLayout.Surfaces.Seq);
            var su = Volatile.Read(ref *suSeq);
            if ((su & 1u) != 0) su++;
            Volatile.Write(ref *suSeq, su + 1);
            Thread.MemoryBarrier();
            *(ulong*)(ptr + AtmosLayout.Surfaces.PluginTick) = 0;
            *(uint*)(ptr + AtmosLayout.Surfaces.Flags) = 0;
            *(float*)(ptr + AtmosLayout.Surfaces.Rain) = 0f;
            *(float*)(ptr + AtmosLayout.Surfaces.Snow) = 0f;
            *(uint*)(ptr + AtmosLayout.Surfaces.RoofOk) = 0;
            Thread.MemoryBarrier();
            Volatile.Write(ref *suSeq, su + 2);
            var fxSeq = (uint*)(ptr + AtmosLayout.FxDof.Seq);
            var fx = Volatile.Read(ref *fxSeq);
            if ((fx & 1u) != 0) fx++;
            Volatile.Write(ref *fxSeq, fx + 1);
            Thread.MemoryBarrier();
            *(uint*)(ptr + AtmosLayout.FxDof.Flags) = 0;
            Thread.MemoryBarrier();
            Volatile.Write(ref *fxSeq, fx + 2);
            var gpSeq = (uint*)(ptr + AtmosLayout.Gear.Seq);
            var gp = Volatile.Read(ref *gpSeq);
            if ((gp & 1u) != 0) gp++;
            Volatile.Write(ref *gpSeq, gp + 1);
            Thread.MemoryBarrier();
            *(uint*)(ptr + AtmosLayout.Gear.Flags) = 0;
            *(float*)(ptr + AtmosLayout.Gear.Polish) = 0f;
            *(float*)(ptr + AtmosLayout.Gear.Shine) = 1f;
            *(float*)(ptr + AtmosLayout.Gear.HairPolish) = 0f;
            Thread.MemoryBarrier();
            Volatile.Write(ref *gpSeq, gp + 2);
            var clSeq = (uint*)(ptr + AtmosLayout.CamLight.Seq);
            var cl = Volatile.Read(ref *clSeq);
            if ((cl & 1u) != 0) cl++;
            Volatile.Write(ref *clSeq, cl + 1);
            Thread.MemoryBarrier();
            *(uint*)(ptr + AtmosLayout.CamLight.Flags) = 0;
            *(float*)(ptr + AtmosLayout.CamLight.Scale) = 1f;
            *(float*)(ptr + AtmosLayout.CamLight.EyeScale) = 1f;
            Thread.MemoryBarrier();
            Volatile.Write(ref *clSeq, cl + 2);
            var lbSeq = (uint*)(ptr + AtmosLayout.LampBake.Seq);
            var lbs = Volatile.Read(ref *lbSeq);
            if ((lbs & 1u) != 0) lbs++;
            Volatile.Write(ref *lbSeq, lbs + 1);
            Thread.MemoryBarrier();
            *(ulong*)(ptr + AtmosLayout.LampBake.PluginTick) = 0;
            *(uint*)(ptr + AtmosLayout.LampBake.Flags) = 0;
            Thread.MemoryBarrier();
            Volatile.Write(ref *lbSeq, lbs + 2);
            var lcSeq = (uint*)(ptr + AtmosLayout.LampChara.Seq);
            var lc = Volatile.Read(ref *lcSeq);
            if ((lc & 1u) != 0) lc++;
            Volatile.Write(ref *lcSeq, lc + 1);
            Thread.MemoryBarrier();
            *(ulong*)(ptr + AtmosLayout.LampChara.PluginTick) = 0;
            *(uint*)(ptr + AtmosLayout.LampChara.Flags) = 0;
            Thread.MemoryBarrier();
            Volatile.Write(ref *lcSeq, lc + 2);
            var hsSeq = (uint*)(ptr + AtmosLayout.HairSun.Seq);
            var hs = Volatile.Read(ref *hsSeq);
            if ((hs & 1u) != 0) hs++;
            Volatile.Write(ref *hsSeq, hs + 1);
            Thread.MemoryBarrier();
            *(ulong*)(ptr + AtmosLayout.HairSun.PluginTick) = 0;
            *(uint*)(ptr + AtmosLayout.HairSun.Flags) = 0;
            Thread.MemoryBarrier();
            Volatile.Write(ref *hsSeq, hs + 2);
            var pgSeq = (uint*)(ptr + AtmosLayout.PerfGpu.Seq);
            var pg = Volatile.Read(ref *pgSeq);
            if ((pg & 1u) != 0) pg++;
            Volatile.Write(ref *pgSeq, pg + 1);
            Thread.MemoryBarrier();
            *(ulong*)(ptr + AtmosLayout.PerfGpu.PluginTick) = 0;
            *(uint*)(ptr + AtmosLayout.PerfGpu.Flags) = 0;
            Thread.MemoryBarrier();
            Volatile.Write(ref *pgSeq, pg + 2);
            var mrSeq = (uint*)(ptr + AtmosLayout.Mirror.Seq);
            var mr = Volatile.Read(ref *mrSeq);
            if ((mr & 1u) != 0) mr++;
            Volatile.Write(ref *mrSeq, mr + 1);
            Thread.MemoryBarrier();
            *(ulong*)(ptr + AtmosLayout.Mirror.PluginTick) = 0;
            *(uint*)(ptr + AtmosLayout.Mirror.Flags) = 0;
            Thread.MemoryBarrier();
            Volatile.Write(ref *mrSeq, mr + 2);
            var gfSeq = (uint*)(ptr + AtmosLayout.GiFill.Seq);
            var gf = Volatile.Read(ref *gfSeq);
            if ((gf & 1u) != 0) gf++;
            Volatile.Write(ref *gfSeq, gf + 1);
            Thread.MemoryBarrier();
            *(ulong*)(ptr + AtmosLayout.GiFill.PluginTick) = 0;
            *(uint*)(ptr + AtmosLayout.GiFill.Flags) = 0;
            Thread.MemoryBarrier();
            Volatile.Write(ref *gfSeq, gf + 2);
            var woSeq = (uint*)(ptr + AtmosLayout.WaterOwn.Seq);
            var wo = Volatile.Read(ref *woSeq);
            if ((wo & 1u) != 0) wo++;
            Volatile.Write(ref *woSeq, wo + 1);
            Thread.MemoryBarrier();
            *(ulong*)(ptr + AtmosLayout.WaterOwn.PluginTick) = 0;
            *(uint*)(ptr + AtmosLayout.WaterOwn.Flags) = 0;
            Thread.MemoryBarrier();
            Volatile.Write(ref *woSeq, wo + 2);
            view?.SafeMemoryMappedViewHandle.ReleasePointer();
            ptr = null;
        }
        view?.Dispose();
        file?.Dispose();
        view = null;
        file = null;
    }
}
