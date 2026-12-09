using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace Lightwarden;

// (plugin 1.105) The settings window's second tidy (his message of Nov 20 08:36: "let's hide all those"). Nothing is removed from the
// code or the settings file; these are only not drawn any more:
//   - the "Compare (left half ...)" boxes (27: 23 saved, 4 not), unless "Show compare switches" (Diagnostics) is ticked. While it is
//     not, every compare is off, so that none can be left on with no box to untick;
//   - five fixes that stay on: the three autofocus "fixes from your clips" (AfClipFixes, AfHintFixes, AfCalm: its parts are still
//     listed) and the two for copies of a zone's map (MapZoneInReplays, SkyInCopies);
//   - "Snow: on ground that is white already too (as before)" (SnowOnWhite: stays off);
//   - three experiments that stayed off: the GI's world cache (WorldGi), the lamps' light bounce (GiLampsBounce) and the mirror's
//     "reflect what the camera doesn't see" (PlanarRemember).
// (plugin 1.133) The third tidy (Nov 25, "another spring cleanup"), hidden and kept off the same way:
//   - "Water swallows colour with distance" (UnderwaterColour), "Skip the effects' fix-ups in thin fog" (FogThinSkip), the AO's
//     "Steadier over time" (AoTemporal), the lamps' character shadows' "Even steps on screen" (GiLampsCharaEven; back in 1.207.2,
//     his call of Dec 8: it finds the far end of a long shadow that the plain steps miss), the fog's "Your own wind" (FogOwnWind),
//     hex tiling's "Also tile what looks like natural ground (automatic)" (HexTilingAuto);
//   - the two tests that switch back to old behaviour ("Test: thickness as before", "Test: these shadows as before").
// Removed from the plugin altogether in 1.133: the three old ways of the ground mist (FogPoolsOldWay, FogPoolsOneWater,
// FogPoolsFarOld) and PlanarRememberAcross (never built). The add-on's side of all of these is still there.
// To see them again: ShowRetired below to true and build.
public sealed partial class Plugin
{
    internal static readonly bool ShowRetired = false;
    internal static bool ShowCompares;   // the window's copy of Configuration.ShowCompareSwitches (set where its tabs begin)

    // a compare box, or nothing: an item of no size takes its place, so that a tooltip written after it doesn't show on the item before.
    // On a line of its own that item would leave a small gap: the cursor goes back up. After a SameLine it only ends that line.
    private static bool CompareBox(string label, ref bool v)
    {
        if (ShowCompares) return Ui.Checkbox(label, ref v);
        var y = ImGui.GetCursorPosY();
        ImGui.Dummy(Vector2.Zero);
        if (ImGui.GetCursorPosY() - y <= ImGui.GetStyle().ItemSpacing.Y + 0.5f) ImGui.SetCursorPosY(y);
        return false;
    }

    // true when something was changed
    internal static bool CompareOff(Configuration c, Plugin? p)
    {
        var any = c.CloudsCirrusCompare | c.CloudsMidCompare | c.CloudsTowersSkyCompare | c.GiFillCompare | c.GiThisFrameCompare
            | c.WorldGiCompare | c.GiLampsCharaMapCompare | c.GiLampsCompare | c.GiLampsBounceCompare | c.SkinCompare | c.HairSunCompare
            | c.HairOpacityCompare | c.ReflFixesCompare | c.WaterOwnCompare | c.UnderwaterColourCompare | c.FogCompare | c.SceneryFxCompare
            | c.FogFineCompare | c.SoftShadowCompare | c.LampBakeCompare | c.SoftLampCompare | c.BetterNoiseCompare | c.GiLampsHalfCompare
            | c.WaterFlowCompare | c.WaterParallaxCompare   // ((1.112 WS2) the water's second stage)
            | c.FogSpellLightCompare;   // ((1.114.1) spells light the mist)
        c.CloudsCirrusCompare = c.CloudsMidCompare = c.CloudsTowersSkyCompare = c.GiFillCompare = c.GiThisFrameCompare = false;
        c.WorldGiCompare = c.GiLampsCharaMapCompare = c.GiLampsCompare = c.GiLampsBounceCompare = c.SkinCompare = c.HairSunCompare = false;
        c.HairOpacityCompare = c.ReflFixesCompare = c.WaterOwnCompare = c.UnderwaterColourCompare = c.FogCompare = c.SceneryFxCompare = false;
        c.FogFineCompare = c.SoftShadowCompare = c.LampBakeCompare = c.SoftLampCompare = c.BetterNoiseCompare = c.GiLampsHalfCompare = false;
        c.WaterFlowCompare = c.WaterParallaxCompare = false;   // (1.112 WS2)
        c.FogSpellLightCompare = false;   // (1.114.1)
        if (p != null) { p.poolCompare = false; p.followCompare = false; p.transLampsCompare = false; p.hairTipsCompare = false; p.depthNoJitterCompare = false; p.lampOwnSizeCompare = false; p.microAfterCompare = false; p.godRaysFogCompare = false; p.hazeSunCompare = false; p.glowHistoryCompare = false; p.planarMemMoreCompare = false; p.planarLightMoreCompare = false; p.reflHistMoreCompare = false; p.lampCloserCompare = false; }
        return any;
    }

    // at the start: the hidden options set once to what they stay at; the compares off while their boxes are hidden
    internal static void RetireOptions(Configuration c)
    {
        if (!c.Retired1105)
        {
            c.AfClipFixes = true; c.AfHintFixes = true; c.AfCalm = true; c.MapZoneInReplays = true; c.SkyInCopies = true;
            c.SnowOnWhite = false; c.WorldGi = false; c.GiLampsBounce = false; c.PlanarRemember = false;
            c.Retired1105 = true;
        }
        // (1.207.2) "Shadow maps of characters for the nearest lamps" off once for everyone (his call of Dec 8: in a crowd its long shadows
        // still jumped between lamps). Its box stays: anyone can turn it back on, and this doesn't run again
        if (!c.CharaMapsOff1207)
        {
            c.GiLampsCharaMaps = false;
            c.CharaMapsOff1207 = true;
        }
        // (1.207.3) back on once for everyone: the maps' sphere round you now holds still (LampMapTarget.cs), and his test of Dec 8
        // showed the long shadows steady as people walked past. Its box stays, and this doesn't run again. On the shipped Default,
        // loaded and not changed since, the look's hash is taken again: that look has them on now too, so it isn't marked changed
        if (!c.CharaMapsOn12073)
        {
            var same = c.PresetLoadedShipped && string.Equals(c.PresetLoaded, "Default", StringComparison.Ordinal)
                && PresetCore.LookHash(c, c.QualityLook) == c.PresetLoadedHash;
            c.GiLampsCharaMaps = true;
            c.CharaMapsOn12073 = true;
            if (same) c.PresetLoadedHash = PresetCore.LookHash(c, c.QualityLook);
        }
        // (1.133) the third tidy (his list of Nov 25): hidden and kept off for as long as they're hidden
        if (!ShowRetired)
        {
            c.UnderwaterColour = false; c.FogThinSkip = false; c.AoTemporal = false; c.FogOwnWind = false;
            c.HexTilingAuto = false;
        }
        if (!c.ShowCompareSwitches) CompareOff(c, null);
    }

    /// <summary>(1.105) Diagnostics: one box for all the compare switches.</summary>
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
