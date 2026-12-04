// (plugin 1.95, add-on 1.94) The air: trees sway more, sand and snow go by the game's own wind, dust motes in the light.
// Three options of their own on the Sky & Fog tab, under "Sand and snow on the wind". Their settings ride with the dust's
// (AtmosBridge.PublishDust: Local\Lightwarden.Atmos.v1 3236-3263, the same sequence), their status in the dust's word (bits 12-19).
//   Trees sway more   the add-on scales the wind the game hands its waving scenery (trees, bushes, banners, hanging things; not the
//                     grass) where the game writes it, this frame's and last frame's, so shadows and the motion for DLAA follow. No
//                     fog needed.
//   The game's wind   the dust and the motes take their direction from that same wind (the fog's copy of it), at this plugin's speed.
//   Motes             fine dust seen only where light falls on it, drawn at the fog's pass with the sand and snow (the dust's box
//                     can be off). Needs Lightwarden's fog.
using System;
using Dalamud.Bindings.ImGui;

namespace Lightwarden;

public sealed partial class Plugin
{
    internal const uint AirAddonMinor = 194;
    internal bool TreeSwayAsked => LwOn && config.TreeSway && AddonMinorNow >= AirAddonMinor;
    internal const uint LeanAddonMinor = 199;   // (1.99) the snow's and rain's lean, the grass's sway
    internal bool FallLeanAsked => LwOn && config.FallLean && AddonMinorNow >= LeanAddonMinor;
    internal bool GrassSwayAsked => LwOn && config.GrassSway && AddonMinorNow >= LeanAddonMinor;
    internal const uint GustAddonMinor = 203;   // (1.104.5) gusts through the grass: the add-on 1.103.7
    internal bool GrassGustsAsked => LwOn && config.GrassGusts && AddonMinorNow >= GustAddonMinor;
    private static string LeanStatusText(Plugin p, Configuration c, bool grass)
    {
        if (!c.Enabled) return "Lightwarden is off.";
        if (p.AddonMinorNow < LeanAddonMinor) return "Needs the ReShade add-on 1.99.";
        var st = p.atmos.DustStatus;
        if ((st & (1u << 24)) == 0) return "The add-on hasn't answered yet.";
        var did = (st & (grass ? 1u << 21 : 1u << 20)) != 0;
        var bad = (st & (grass ? 1u << 23 : 1u << 22)) != 0;
        var s = did ? (grass ? "Running: the grass's sway changed last frame" : "Running: the snow's or rain's fall leaned last frame")
            : (grass ? "No grass drawn last frame (nothing to change)" : "No falling snow or rain drawn last frame (nothing to lean)");
        if (bad) s += "; something bound there didn't look right, left as it was (if this stays, " + ReportThis + ")";
        return s + ".";
    }
    internal bool MotesAsked => LwOn && config.Fog && config.Motes && AddonMinorNow >= AirAddonMinor;
    /// <summary>The sun's strength now for the motes (the game's light: 1.96 on a clear day), 1 while it isn't read.</summary>
    internal float AirSunNow => config.Motes && float.IsFinite(sun.LightIntensity) && sun.LightIntensity > 0f ? Math.Clamp(sun.LightIntensity / 1.96f, 0f, 1.5f) : 1f;

    private static string TreeSwayStatusText(Plugin p, Configuration c)
    {
        if (!c.TreeSway) return "";
        if (!c.Enabled) return "Lightwarden is off.";
        if (p.AddonMinorNow < AirAddonMinor) return "Needs the ReShade add-on 1.94.";
        var st = p.atmos.DustStatus;
        if ((st & 16384u) == 0) return "The add-on hasn't answered yet.";
        if ((st & 32768u) == 0) return "Waiting to see the game's wind (no tree, bush or banner drawn yet).";
        var s = (st & 65536u) != 0 ? "Running: the game's wind for its scenery scaled last frame" : "The game didn't write its wind last frame (nothing to scale)";
        if ((st & 262144u) == 0) s += "; last frame's wind not seen yet (the motion for DLAA follows once it is)";
        if ((st & 131072u) != 0) s += "; the game wrote something that didn't look like the wind, left as it was (if this stays, " + ReportThis + ")";
        return s + ".";
    }

    private static string MotesStatusText(Plugin p, Configuration c)
    {
        if (!c.Motes) return "";
        if (!c.Enabled) return "Lightwarden is off.";
        if (!c.Fog) return "Needs Lightwarden's fog on: its light volume says where the light falls.";
        if (p.AddonMinorNow < AirAddonMinor) return "Needs the ReShade add-on 1.94.";
        var st = p.atmos.DustStatus;
        if ((st & 16384u) == 0) return "The add-on hasn't answered yet.";
        if ((st & 8u) != 0) return "Its shaders failed to build (ReShade.log says why). Off until the game starts again.";
        if ((st & 4u) == 0) return (st & 128u) != 0 ? "Asked for, but Lightwarden's fog didn't draw last frame." : "Waiting for the add-on.";
        return (st & 4096u) != 0 ? "Running." : "Running, but the fog's light volume wasn't made last frame: no mote drawn.";
    }

    private static bool DrawAir(Plugin p, Configuration c)
    {
        var changed = false;
        ImGui.TextUnformatted("The air");
        changed |= ImGui.Checkbox("Trees, bushes and hanging things sway more##air", ref c.TreeSway);
        if (ImGui.IsItemHovered()) Ui.Tip("Strengthens the wind the game gives its waving scenery (trees, bushes, banners); grass has its own setting. Lower it "
            + "if leaves tear off branches or banners go through walls.\nCost: none to measure.");
        if (c.TreeSway)
        {
            ImGui.Indent();
            var st = TreeSwayStatusText(p, c);
            if (st.Length > 0) ImGui.TextDisabled(st);
            changed |= ImGui.SliderFloat("Amount##sway", ref c.TreeSwayAmount, 0.25f, 4f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("Times the game's own sway. 1: the game's. For scale: the game's Wind weather sways about twice as "
                + "much as Clear Skies does.");
            changed |= ImGui.SliderFloat("Gusts##sway", ref c.TreeSwayGusts, 0f, 1f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("The sway swells and dies down slowly, over 5 to 20 seconds. 0: steady. 1: from about a third of "
                + "the amount to 1.7 times it. In GPose the gusts stand still where they were, so a stacked picture gets the same trees in "
                + "every frame.");
            if (ImGui.SmallButton("Reset##sway")) { c.TreeSwayAmount = Defaults.TreeSwayAmount; c.TreeSwayGusts = Defaults.TreeSwayGusts; changed = true; }
            ImGui.Unindent();
        }
        // (1.99) the game's falling snow and rain lean more; the grass sways more
        changed |= ImGui.Checkbox("Falling snow and rain lean more with the wind##air", ref c.FallLean);
        if (ImGui.IsItemHovered()) Ui.Tip("Leans the game's own snow and rain further with the wind (at 3: snow about 10 degrees, rain about 35).\nCost: none to "
            + "measure. Needs add-on 1.99.");
        if (c.FallLean)
        {
            ImGui.Indent();
            ImGui.TextDisabled(LeanStatusText(p, c, false));
            changed |= ImGui.SliderFloat("Amount##fall", ref c.FallLeanAmount, 1f, 6f, "%.1f");
            if (ImGui.IsItemHovered()) Ui.Tip("Times the slope of the game's own lean. 1: the game's. At most 75 degrees from vertical.");
            ImGui.Unindent();
        }
        changed |= ImGui.Checkbox("Grass sways more##air", ref c.GrassSway);
        if (ImGui.IsItemHovered()) Ui.Tip("Multiplies how much the game's grass sways, and lets it swell with the trees' gusts.\nCost: none to measure. Needs "
            + "add-on 1.99.");
        if (c.GrassSway)
        {
            ImGui.Indent();
            ImGui.TextDisabled(LeanStatusText(p, c, true));
            changed |= ImGui.SliderFloat("Amount##grass", ref c.GrassSwayAmount, 0.25f, 4f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("Times the game's own grass sway. 1: the game's.");
            ImGui.Unindent();
        }
        // (1.104.5) gusts through the grass
        changed |= ImGui.Checkbox("Gusts through the grass##air", ref c.GrassGusts);
        if (ImGui.IsItemHovered()) Ui.Tip("Fronts of wind sweep across the grass within 40 m, bending it as they pass, as on a windy meadow.\nCost: about 0.02 ms "
            + "(estimated). Needs add-on 1.103.7.");
        if (c.GrassGusts)
        {
            ImGui.Indent();
            ImGui.SetNextItemWidth(220);
            changed |= ImGui.SliderFloat("Strength##gusts", ref c.GrassGustsStrength, 0f, 4f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("How hard each front bends the grass. 1: about as much as someone walking through it, near them.");
            ImGui.Unindent();
        }
        changed |= ImGui.Checkbox("Sand, snow and motes go by the game's own wind##air", ref c.WindGame);
        if (ImGui.IsItemHovered()) Ui.Tip("On: sand, snow and motes blow the way the game's own wind does (once a tree or banner has been drawn). Off: the fog's "
            + "own direction. The clouds keep their own wind.");
        if (c.WindGame && (c.Dust || c.Motes) && c.Enabled && c.Fog && p.AddonMinorNow >= AirAddonMinor)
        {
            var st = p.atmos.DustStatus;
            ImGui.Indent();
            ImGui.TextDisabled((st & 4u) == 0 ? "Not running now." : (st & 8192u) != 0 ? "The game's wind seen last frame."
                : "The game's wind not seen last frame: the last one seen is kept (none yet: the fog's own direction).");
            ImGui.Unindent();
        }
        changed |= ImGui.Checkbox("Dust motes in the light##air", ref c.Motes);
        if (ImGui.IsItemHovered()) Ui.Tip("Fine dust within 12 m, seen only where light falls on it: a sun shaft, a window, a lamp.\nCost: not measured, under "
            + "0.2 ms expected. Needs Lightwarden's fog.");
        if (c.Motes)
        {
            ImGui.Indent();
            var st = MotesStatusText(p, c);
            if (st.Length > 0) ImGui.TextDisabled(st);
            changed |= ImGui.SliderFloat("Amount##motes", ref c.MotesAmount, 0f, 1f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("How many: 500 at 0 to 10,000 at 1, spread through what the camera sees out to 12 m.");
            changed |= ImGui.SliderFloat("Size (mm)##motes", ref c.MotesSizeMm, 1f, 20f, "%.1f", ImGuiSliderFlags.Logarithmic);
            if (ImGui.IsItemHovered()) Ui.Tip("A mote's size. Far off it is never drawn finer than a pixel: it thins out instead.");
            changed |= ImGui.SliderFloat("Brightness##motes", ref c.MotesBright, 0.1f, 4f, "%.2f", ImGuiSliderFlags.Logarithmic);
            if (ImGui.IsItemHovered()) Ui.Tip("Times the light they catch. 1: in full sun a little brighter and paler than sunlit ground.");
            if (ImGui.SmallButton("Reset##motes")) { c.MotesAmount = Defaults.MotesAmount; c.MotesSizeMm = Defaults.MotesSizeMm; c.MotesBright = Defaults.MotesBright; changed = true; }
            ImGui.Unindent();
        }
        return changed;
    }
}
