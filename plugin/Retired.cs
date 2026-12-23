using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace Lightwarden;

public sealed partial class Plugin
{
    internal static readonly bool ShowRetired = false;
    private static readonly string[] Added12088 =
    {
        nameof(Configuration.FogMistSteady), nameof(Configuration.FogFluidAlong), nameof(Configuration.FogFloorEased),
        nameof(Configuration.HairClothLend), nameof(Configuration.SheerGearMotion), nameof(Configuration.GiEffectsAfterFog),
        nameof(Configuration.PlanarMemoryResize), nameof(Configuration.LampMaskOnce), nameof(Configuration.LampWallLight),
    };
    private static readonly string[] Added12089 =
    {
        nameof(Configuration.FogFineWispsVary), nameof(Configuration.IndoorHalls), nameof(Configuration.SnowRoofKnown),
        nameof(Configuration.SnowNotUnderWater), nameof(Configuration.WetNotUnderWater),
        nameof(Configuration.HouseShade), nameof(Configuration.HouseShadeStrength),
    };
    private static readonly string[] ShineEyeAdded = new[] { nameof(Configuration.ShineFollow), nameof(Configuration.Shine),
        nameof(Configuration.EyeEmissiveFollow), nameof(Configuration.EyeEmissive) }.Concat(Added12088).Concat(Added12089).ToArray();
    private static readonly string[] ShineEyeAddedOlder = new[] { nameof(Configuration.ReflOlderOneDraw),
        nameof(Configuration.ShineFollow), nameof(Configuration.Shine), nameof(Configuration.EyeEmissiveFollow),
        nameof(Configuration.EyeEmissive) }.Concat(Added12088).Concat(Added12089).ToArray();
    internal static bool ShowCompares;

    private static bool CompareBox(string label, ref bool v)
    {
        if (ShowCompares) return Ui.Checkbox(label, ref v);
        var y = ImGui.GetCursorPosY();
        ImGui.Dummy(Vector2.Zero);
        if (ImGui.GetCursorPosY() - y <= ImGui.GetStyle().ItemSpacing.Y + 0.5f) ImGui.SetCursorPosY(y);
        return false;
    }

    internal static bool CompareOff(Configuration c, Plugin? p)
    {
        var any = c.CloudsCirrusCompare | c.CloudsMidCompare | c.CloudsTowersSkyCompare | c.GiFillCompare | c.GiThisFrameCompare
            | c.WorldGiCompare | c.GiLampsCharaMapCompare | c.GiLampsCompare | c.GiLampsBounceCompare | c.SkinCompare | c.HairSunCompare
            | c.HairOpacityCompare | c.ReflFixesCompare | c.WaterOwnCompare | c.UnderwaterColourCompare | c.FogCompare | c.SceneryFxCompare
            | c.FogFineCompare | c.SoftShadowCompare | c.LampBakeCompare | c.SoftLampCompare | c.BetterNoiseCompare | c.GiLampsHalfCompare
            | c.WaterFlowCompare | c.WaterParallaxCompare
            | c.FogSpellLightCompare;
        c.CloudsCirrusCompare = c.CloudsMidCompare = c.CloudsTowersSkyCompare = c.GiFillCompare = c.GiThisFrameCompare = false;
        c.WorldGiCompare = c.GiLampsCharaMapCompare = c.GiLampsCompare = c.GiLampsBounceCompare = c.SkinCompare = c.HairSunCompare = false;
        c.HairOpacityCompare = c.ReflFixesCompare = c.WaterOwnCompare = c.UnderwaterColourCompare = c.FogCompare = c.SceneryFxCompare = false;
        c.FogFineCompare = c.SoftShadowCompare = c.LampBakeCompare = c.SoftLampCompare = c.BetterNoiseCompare = c.GiLampsHalfCompare = false;
        c.WaterFlowCompare = c.WaterParallaxCompare = false;
        c.FogSpellLightCompare = false;
        if (p != null) { p.giFilter2Compare = false; p.reflSteadyCompare = false; p.fogGlowShapeCompare = false; p.fogSkyColourCompare = false; }
        if (p != null) { p.giFastClampCompare = false; p.reflRecentCompare = false; p.hairEdgesSmoothCompare = false; p.hairLendFilterCompare = false; p.hairEvenGiTest = false; }
        if (p != null) { p.poolCompare = false; p.followCompare = false; p.transLampsCompare = false; p.hairTipsCompare = false; p.depthNoJitterCompare = false; p.lampOwnSizeCompare = false; p.microAfterCompare = false; p.godRaysFogCompare = false; p.hazeSunCompare = false; p.glowHistoryCompare = false; p.planarMemMoreCompare = false; p.planarLightMoreCompare = false; p.reflHistMoreCompare = false; p.lampCloserCompare = false; }
        return any;
    }

    internal static void RetireOptions(Configuration c)
    {
        if (!c.Retired1105)
        {
            c.AfClipFixes = true; c.AfHintFixes = true; c.AfCalm = true; c.MapZoneInReplays = true; c.SkyInCopies = true;
            c.SnowOnWhite = false; c.WorldGi = false; c.GiLampsBounce = false; c.PlanarRemember = false;
            c.Retired1105 = true;
        }
        if (!c.CharaMapsOff1207)
        {
            c.GiLampsCharaMaps = false;
            c.CharaMapsOff1207 = true;
        }
        if (!c.CharaMapsOn12073)
        {
            var same = c.PresetLoadedShipped && string.Equals(c.PresetLoaded, "Default", StringComparison.Ordinal)
                && PresetCore.LookHash(c, c.QualityLook) == c.PresetLoadedHash;
            c.GiLampsCharaMaps = true;
            c.CharaMapsOn12073 = true;
            if (same) c.PresetLoadedHash = PresetCore.LookHash(c, c.QualityLook);
        }
        if (!c.Fixes12083)
        {
            var same = c.PresetLoadedShipped && string.Equals(c.PresetLoaded, "Default", StringComparison.Ordinal)
                && PresetCore.LookHash(c, c.QualityLook) == c.PresetLoadedHash;
            c.HairLendFilter = true; c.HairLendRadius = 24f; c.FaintGlows = true;
            c.TmLocalNudgeOwed = true;
            c.Fixes12083 = true;
            if (same) c.PresetLoadedHash = PresetCore.LookHash(c, c.QualityLook);
        }
        if (!c.Fixes12086) { c.TmMeterNudgeOwed = true; c.Fixes12086 = true; }
        if (!c.OlderOneDraw12085)
        {
            var same = c.PresetLoadedShipped && string.Equals(c.PresetLoaded, "Default", StringComparison.Ordinal)
                && (PresetCore.LookHash(c, c.QualityLook) == c.PresetLoadedHash
                    || PresetCore.LookHash(c, c.QualityLook, nameof(Configuration.ReflOlderOneDraw)) == c.PresetLoadedHash
                    || PresetCore.LookHash(c, c.QualityLook, ShineEyeAddedOlder) == c.PresetLoadedHash);
            c.ReflOlderOneDraw = true;
            c.OlderOneDraw12085 = true;
            if (same) c.PresetLoadedHash = PresetCore.LookHash(c, c.QualityLook);
        }
        if (!c.ShineEye12088)
        {
            var same = false;
            try
            {
                same = !string.IsNullOrEmpty(c.PresetLoadedHash)
                       && PresetCore.LookHash(c, c.QualityLook, ShineEyeAdded) == c.PresetLoadedHash;
            }
            catch {   }
            c.ShineEye12088 = true;
            if (same) { try { c.PresetLoadedHash = PresetCore.LookHash(c, c.QualityLook); } catch {   } }
        }
        if (!c.Look12089)
        {
            var same = false;
            try
            {
                same = !string.IsNullOrEmpty(c.PresetLoadedHash) && PresetCore.LookHash(c, c.QualityLook, Added12089) == c.PresetLoadedHash;
            }
            catch {   }
            c.Look12089 = true;
            if (same) { try { c.PresetLoadedHash = PresetCore.LookHash(c, c.QualityLook); } catch {   } }
        }
        if (!c.Look12089b)
        {
            var same = false;
            try
            {
                same = !string.IsNullOrEmpty(c.PresetLoadedHash) && PresetCore.LookHash(c, c.QualityLook, new[]
                    { nameof(Configuration.HouseShade), nameof(Configuration.HouseShadeStrength) }) == c.PresetLoadedHash;
            }
            catch {   }
            c.Look12089b = true;
            if (same) { try { c.PresetLoadedHash = PresetCore.LookHash(c, c.QualityLook); } catch {   } }
        }
        if (!c.SmokeLitOff12088)
        {
            var same = false;
            try
            {
                same = !string.IsNullOrEmpty(c.PresetLoadedHash) && PresetCore.LookHash(c, c.QualityLook) == c.PresetLoadedHash;
            }
            catch {   }
            c.FogSmokeLit = false;
            c.SmokeLitOff12088 = true;
            if (same) { try { c.PresetLoadedHash = PresetCore.LookHash(c, c.QualityLook); } catch {   } }
        }
        if (!c.WheelStep4)
        {
            if (c.GposeWheelStep == 6f) c.GposeWheelStep = 4f;
            c.WheelStep4 = true;
        }
        if (!ShowRetired)
        {
            c.UnderwaterColour = false; c.FogThinSkip = false; c.AoTemporal = false; c.FogOwnWind = false;
            c.HexTilingAuto = false;
            if (c.GiEffectsHalfRate || (c.QualityLook?.ContainsKey(nameof(Configuration.GiEffectsHalfRate)) ?? false))
            {
                var same = false;
                try
                {
                    same = !string.IsNullOrEmpty(c.PresetLoadedHash) && PresetCore.LookHash(c, c.QualityLook) == c.PresetLoadedHash;
                }
                catch {   }
                c.GiEffectsHalfRate = false;
                c.QualityLook?.Remove(nameof(Configuration.GiEffectsHalfRate));
                if (same) { try { c.PresetLoadedHash = PresetCore.LookHash(c, c.QualityLook); } catch {   } }
            }
        }
        if (!c.ShowCompareSwitches) CompareOff(c, null);
    }

    /// <summary>Diagnostics: one box for all the compare switches.</summary>
    private static bool DrawCompareSwitch(Plugin p, Configuration c)
    {
        var changed = false;
        if (Ui.Checkbox("Show compare switches##diag", ref c.ShowCompareSwitches))
        {
            changed = true;
            if (!c.ShowCompareSwitches) CompareOff(c, p);
            ShowCompares = c.ShowCompareSwitches;
        }
        if (ImGui.IsItemHovered()) Ui.Tip("Shows the \"Compare\" boxes that split the screen into with and without an option. Off: they're hidden and every "
            + "compare is off.\nCost: none.");
        ImGui.Separator();
        return changed;
    }
}
