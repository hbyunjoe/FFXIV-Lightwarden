using System;
using System.Numerics;

namespace Lightwarden;

// (plugin 0.91, add-on 0.96) one camera for the whole game (Camera page), its mode picked by what you're doing:
//   gameplay (Auto by default): the exposure metered smoothly, a steady shutter angle, little or no depth of field;
//   cutscenes (Cinema): the autofocus director's focus and f-stop shot by shot, a fixed shutter angle, the exposure settled
//     quickly after each camera cut and then held steady (an f-stop change never changes the brightness: the exposure is
//     metered, as with a cinema camera's ND filters);
//   GPose (Manual): aperture, shutter and ISO set like a photo camera's and coupled the way a real one's are, opening up
//     brightens and shallows, a slower shutter brightens and blurs (a long exposure past two frames adds frames up), a higher
//     ISO brightens and adds sensor noise; the meter shows how far over or under its own exposure that is; optionally aperture
//     priority (the shutter follows the meter).
// Each context can use any mode, or none (the effects' own settings). Manual's exposure is relative: when it begins (and on
// "Meter again") the tonemap takes its metered exposure as the base, and the settings move it from there, in stops:
//   EV = log2(t / t0) + log2(ISO / ISO0) - 2 log2(N / N0)
// with t0, ISO0, N0 the settings at the base. The settings are third stops (indices into the tables below; the exposure uses
// the exact steps, N = 2^(k/6), t = 2^((15 - k)/3) s, ISO = 100 x 2^((k - 3)/3), so a step is exactly a third of a stop).
// The meter: the base's key against the key metered now (read back from Lightwarden Tonemap by the add-on), plus the
// settings' EV: 0 when the settings are what the meter would choose, + over, - under.
internal sealed class CameraRig
{
    public const int ModeOff = 0, ModeAuto = 1, ModeCinema = 2, ModeManual = 3;
    public static readonly string[] ModeNames = { "Off (the effects' own settings)", "Auto", "Cinema", "Manual" };

    public static readonly string[] ApertureLabels =
    {
        "f/1.0", "f/1.1", "f/1.2", "f/1.4", "f/1.6", "f/1.8", "f/2.0", "f/2.2", "f/2.5", "f/2.8", "f/3.2", "f/3.5", "f/4.0", "f/4.5",
        "f/5.0", "f/5.6", "f/6.3", "f/7.1", "f/8.0", "f/9.0", "f/10", "f/11", "f/13", "f/14", "f/16", "f/18", "f/20", "f/22",
    };
    public static readonly string[] ShutterLabels =
    {
        "30 s", "25 s", "20 s", "15 s", "13 s", "10 s", "8 s", "6 s", "5 s", "4 s", "3.2 s", "2.5 s", "2 s", "1.6 s", "1.3 s", "1 s",
        "0.8 s", "0.6 s", "0.5 s", "0.4 s", "0.3 s", "1/4", "1/5", "1/6", "1/8", "1/10", "1/13", "1/15", "1/20", "1/25", "1/30",
        "1/40", "1/50", "1/60", "1/80", "1/100", "1/125", "1/160", "1/200", "1/250", "1/320", "1/400", "1/500", "1/640", "1/800",
        "1/1000", "1/1250", "1/1600", "1/2000", "1/2500", "1/3200", "1/4000", "1/5000", "1/6400", "1/8000",
    };
    public static readonly string[] IsoLabels =
    {
        "ISO 50", "ISO 64", "ISO 80", "ISO 100", "ISO 125", "ISO 160", "ISO 200", "ISO 250", "ISO 320", "ISO 400", "ISO 500",
        "ISO 640", "ISO 800", "ISO 1000", "ISO 1250", "ISO 1600", "ISO 2000", "ISO 2500", "ISO 3200", "ISO 4000", "ISO 5000",
        "ISO 6400", "ISO 8000", "ISO 10000", "ISO 12800", "ISO 16000", "ISO 20000", "ISO 25600", "ISO 32000", "ISO 40000",
        "ISO 51200", "ISO 64000", "ISO 80000", "ISO 102400",
    };
    public static float Aperture(int k) => MathF.Pow(2f, Math.Clamp(k, 0, ApertureLabels.Length - 1) / 6f);
    public static float Shutter(float k) => MathF.Pow(2f, (15f - Math.Clamp(k, 0f, ShutterLabels.Length - 1)) / 3f);   // seconds
    public static float Iso(int k) => 100f * MathF.Pow(2f, (Math.Clamp(k, 0, IsoLabels.Length - 1) - 3) / 3f);
    public static int ClampAperture(int k) => Math.Clamp(k, 0, ApertureLabels.Length - 1);
    public static int ClampShutter(int k) => Math.Clamp(k, 0, ShutterLabels.Length - 1);
    public static int ClampIso(int k) => Math.Clamp(k, 0, IsoLabels.Length - 1);

    // ---- sent to the add-on this frame
    public uint Mode, Flags, Epoch;
    public float Ev, Adapt, Centre, FNumber, Angle, ShutterSeconds, IsoValue, Noise;

    // ---- for the window
    public int Context;              // 0 gameplay, 1 cutscene, 2 GPose
    public float Meter;              // Manual: the meter's reading (stops; + over, - under)
    public float ManualEv;           // Manual: the settings' EV from the base (worked out in every mode, for the window)
    public bool MeterLive;           // ... from a reading of this base (else the settings alone)
    public float AutoShutter;        // aperture priority: the shutter chosen (a fractional third-stop index)
    public bool AutoShutterLimit;    // ... at the end of the shutter's range (the meter can't be met)
    public bool Moving;              // the camera moved this frame (a long exposure starts again)
    public int BaseRetaken;          // times the tonemap took its base again on its own

    private uint epoch = (uint)(Environment.TickCount64 & 0xFFFF) + 1;   // (not 1: the tonemap may keep a base from a session before)
    private bool haveBase;
    private int baseN, baseT, baseS;   // the settings at the base (third-stop indices)
    private int lastMode = -1;
    private Vector3 lastPos, lastLook;
    private float lastFov;
    private bool havePose;
    private float drift;               // the key metered now minus the base's (stops), from the last reading of this base
    private float baseCount = -1f;     // the tonemap's count of bases taken, at the first reading of this epoch (-1: none yet)

    public uint CurrentEpoch => epoch;

    // "Meter again": the exposure the meter would choose now becomes the settings' exposure
    public void Remeter(Configuration c)
    {
        unchecked { epoch = (epoch + 1) & 0xFFFFFFu; }
        if (epoch == 0) epoch = 1;
        baseN = ClampAperture(c.CamAperture); baseT = ClampShutter(c.CamShutter); baseS = ClampIso(c.CamIso);
        haveBase = true;
        drift = 0f;
        baseCount = -1f;
    }

    // full Manual: the shutter that brings the meter to 0 (the nearest third stop)
    public void MatchMeter(Configuration c)
    {
        c.CamShutter = ClampShutter((int)MathF.Round(ClampShutter(c.CamShutter) + 3f * Meter));
    }

    public static int ModeFor(Configuration c, int context)
    {
        if (!c.Enabled || !c.Camera) return ModeOff;
        return Math.Clamp(context switch { 2 => c.CamGpose, 1 => c.CamCutscene, _ => c.CamGameplay }, ModeOff, ModeManual);
    }

    public void Update(Configuration c, string state, bool havePoseNow, Vector3 pos, Vector3 look, float fov,
        bool haveReading, in AtmosBridge.CameraReading reading, bool toneDrawn)
    {
        Context = state == "GPose" ? 2 : state == "Cutscene" ? 1 : 0;
        var mode = ModeFor(c, Context);
        // Manual's base: taken the first time it begins, and each time after with "Meter again when GPose begins"
        if (mode == ModeManual && lastMode != ModeManual && (!haveBase || c.CamRemeter)) Remeter(c);
        lastMode = mode;

        // the camera moved: its position, its aim or its zoom (a long exposure starts again)
        Moving = false;
        if (havePoseNow)
        {
            if (havePose)
                Moving = Vector3.DistanceSquared(pos, lastPos) > 0.002f * 0.002f || Vector3.DistanceSquared(look, lastLook) > 0.002f * 0.002f
                    || MathF.Abs(fov - lastFov) > 0.0005f;
            lastPos = pos; lastLook = look; lastFov = fov;
        }
        havePose = havePoseNow;

        // the meter: a reading taken against this base, with Lightwarden Tonemap drawing
        MeterLive = haveReading && toneDrawn && (reading.Status & 4u) != 0 && reading.BaseEpoch == (float)(epoch & 0xFFFFFFu)
                    && float.IsFinite(reading.Key) && float.IsFinite(reading.Base);
        if (MeterLive)
        {
            // (review) the tonemap took its base again on its own (its state rebuilt: an effect reload, a reset): it now holds the
            // meter's exposure, so these settings become the base too (else they'd move the picture from a base it no longer has)
            if (baseCount < 0f) baseCount = reading.BaseCount;
            else if (reading.BaseCount != baseCount)
            {
                baseN = ClampAperture(c.CamAperture); baseT = ClampShutter(c.CamShutter); baseS = ClampIso(c.CamIso);
                baseCount = reading.BaseCount;
                BaseRetaken++;
            }
            drift = Math.Clamp(reading.Key - reading.Base, -20f, 20f);
        }

        // Manual's exposure, worked out whatever the mode (the window shows it): EV against the base, in thirds (a slower shutter is
        // a smaller index, a wider aperture a smaller one)
        if (!haveBase) { baseN = ClampAperture(c.CamAperture); baseT = ClampShutter(c.CamShutter); baseS = ClampIso(c.CamIso); }
        var kN = ClampAperture(c.CamAperture);
        var kS = ClampIso(c.CamIso);
        float kT = ClampShutter(c.CamShutter);
        var dS = kS - baseS;
        var dN = kN - baseN;
        AutoShutterLimit = false;
        if (c.CamAperturePriority)
        {
            // the shutter that meets the meter, with the compensation: EV = comp - drift
            var comp = Math.Clamp(c.CamManualEv, -5f, 5f);
            var want = baseT + dS - dN - 3f * (comp - drift);
            kT = Math.Clamp(want, 0f, ShutterLabels.Length - 1);
            AutoShutterLimit = MathF.Abs(kT - want) > 0.01f;
        }
        AutoShutter = kT;
        ManualEv = ((baseT - kT) + dS - dN) / 3f;
        Meter = ManualEv + drift;

        Mode = (uint)mode;
        Flags = 0;
        Epoch = epoch;
        Ev = 0f; Adapt = 1.5f; Centre = 0.5f; FNumber = 2.8f; Angle = 180f; ShutterSeconds = 0f; IsoValue = 100f; Noise = 0f;
        switch (mode)
        {
            case ModeAuto:
                Ev = Math.Clamp(c.CamAutoEv, -5f, 5f);
                Adapt = Math.Clamp(c.CamAutoAdapt, 0.1f, 10f);
                Centre = Math.Clamp(c.CamAutoCentre, 0f, 1f);
                Angle = Math.Clamp(c.CamAutoAngle, 0f, 360f);
                FNumber = Aperture(c.CamAutoAperture);
                if (!c.CamAutoDof) Flags |= 16u;
                break;
            case ModeCinema:
                Ev = Math.Clamp(c.CamCinemaEv, -5f, 5f);
                Adapt = Math.Clamp(c.CamCinemaAdapt, 0.1f, 20f);
                Centre = Math.Clamp(c.CamCinemaCentre, 0f, 1f);
                Angle = Math.Clamp(c.CamCinemaAngle, 0f, 360f);
                FNumber = Aperture(c.CamCinemaAperture);
                if (!c.CamCinemaDof) Flags |= 16u;
                if (c.CamCinemaSettle) Flags |= 2u;
                break;
            case ModeManual:
            {
                Flags |= 1u | 32u;   // held at the base; the aperture over the director's (none in GPose, but never its f-stop)
                if (c.CamLongExposure) Flags |= 4u;
                if (Moving) Flags |= 8u;
                if (c.CamIsoNoise) Flags |= 64u;
                Adapt = Math.Clamp(c.CamMeterSpeed, 0.05f, 5f);
                Centre = Math.Clamp(c.CamManualCentre, 0f, 1f);
                FNumber = Aperture(kN);
                Ev = ManualEv;
                ShutterSeconds = Shutter(kT);
                Angle = 0f;
                IsoValue = Iso(kS);
                Noise = Math.Clamp(c.CamIsoNoiseStrength, 0f, 4f);
                break;
            }
        }
    }

}
