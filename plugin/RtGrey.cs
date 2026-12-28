namespace Lightwarden;

public sealed partial class Plugin
{
    /// <summary>Whether the rays do this part now, going by the switches (a zone's first seconds without them count as with them).</summary>
    internal bool RaysDo(RaysPart part)
    {
        if (!RtWantsWorld) return false;
        var rr = RtRrRuns;
        var gi = RtWantsGi && !rtGiCompare;
        var lamps = RtWantsGi && rtOneLight && rr;
        var sun = rtSun && rtSunMode == 0 && !rtSunCompare && rtSunStrength >= 0.999f;
        var refl = rtRefl && rtM2 && rtM2Each && (RtWantsGi && rr && rtDirect || rtM2Blur && !rtM2BlurCompare);
        var micro = sun && RtWantsGi && rr && rtNoSunMaps && rtSunSigma && rtChara && rtCharaHair && rtCloseup && rtAoAlone && AddonMinorNow >= RtTellsAddon;
        var rests = config.Ao && config.AoGame <= 0f && !config.AoTemporal && (micro || !config.MicroShadows || config.MicroShadowStrength <= 0f);
        return part switch
        {
            RaysPart.Gi => gi,
            RaysPart.Sun => sun,
            RaysPart.SunSmooth => sun && rtSunSigma,
            RaysPart.SunContact => sun && rtNoContact,
            RaysPart.SunAndLamps => sun && lamps,
            RaysPart.Lamps => lamps,
            RaysPart.LampsSemi => lamps && rtLightSemi,
            RaysPart.Refl => refl,
            RaysPart.ReflSearch => refl && rtNoSearch && gi && rtGiShine && rtRough,
            RaysPart.Micro => micro,
            RaysPart.Ao => gi && lamps && rtRest && rtAoAlone && AddonMinorNow >= RtTellsAddon && rests && !config.SkinCrease,
            RaysPart.AoSkin => gi && lamps && rtRest && rtAoAlone && AddonMinorNow >= RtTellsAddon && rests && config.SkinCrease,
            RaysPart.WaterMirror => RtMirrorOff,
            RaysPart.WaterFirst => rtRefl && rtReflWater && rtWaterFirst && rtCapsReflWater && rtWaterReady,
            _ => false,
        };
    }
    private long rtRrAskedAt;
    private bool rtRrSeen;
    /// <summary>Ray reconstruction really runs, as the add-on says (asked twice a second).</summary>
    internal bool RtRrRuns
    {
        get
        {
            var now = Environment.TickCount64;
            if (now >= rtRrAskedAt) { rtRrAskedAt = now + 500; rtRrSeen = rtRr && RtNetworkSays().StartsWith("running", StringComparison.Ordinal); }
            return rtRr && rtRrSeen;
        }
    }
    /// <summary>The switch that does it, as the Ray tracing page has it.</summary>
    internal static string RaysSwitch(RaysPart part) => part switch
    {
        RaysPart.Gi or RaysPart.Ao or RaysPart.AoSkin => "Bounced light",
        RaysPart.Sun or RaysPart.SunSmooth or RaysPart.SunAndLamps or RaysPart.SunContact or RaysPart.Lamps or RaysPart.LampsSemi or RaysPart.Micro => "Shadows",
        RaysPart.ReflSearch or RaysPart.Refl => "Reflections",
        _ => "Water",
    };
}
