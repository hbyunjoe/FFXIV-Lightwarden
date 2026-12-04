// (plugin 1.149, add-on 1.144) Rain, stage 1: our own falling rain. In the game's rain weathers the add-on skips the game's rain
// draws (lines, 500 drops a 10 m box) and draws Lightwarden's own drops once in their place (rainfall.hpp), with its own two
// shaders: thin streaks along each drop's way relative to the camera over the shutter's time, lit by the game's light of the moment
// and brighter toward the sun or the moon, sheltered by the game's own roof map, with small splashes where a share of them land
// near the camera. Nothing is stored or stepped: a drop's place comes from its number and the time. This side sends the settings and
// the wind (the fog's own direction, the waves' weather level for its speed, as for the falling snow) to
// Local\Lightwarden.Atmos.v1 956-1011 (the stack's region's spare).
using System;
using Dalamud.Bindings.ImGui;

namespace Lightwarden;

public sealed partial class Plugin
{
    internal const uint RainFallAddonMinor = 244;
    internal const uint RainLandAddonMinor = 245;   // (1.150) rings from the landings; drops end on what the screen shows
    internal const uint RainDripsAddonMinor = 251;  // (1.157) drips from roof edges and awnings (rain, stage 2)
    internal const uint FallVisAddonMinor = 268;    // (1.179) add-on 1.168.0: the rain's and the snow's visibility
    // (the indoor-zones rule: where the weather's own air is left out, an inn room, ours is not asked for either)
    internal bool RainFallAsked => LwOn && config.Fog && config.RainFall && AddonMinorNow >= RainFallAddonMinor && !rainBroken
        && IndoorKeep(0) > 0f;
    private bool rainBroken;
    /// <summary>The streak's time now (s): the camera's shutter while the manual camera sets one, else the slider.</summary>
    internal float RainStreakSeconds => cameraRig.ShutterSeconds > 0f && float.IsFinite(cameraRig.ShutterSeconds)
        ? Math.Clamp(cameraRig.ShutterSeconds, 0.002f, 0.1f)
        : Math.Clamp(float.IsFinite(config.RainFallStreakMs) ? config.RainFallStreakMs : 20f, 4f, 80f) * 0.001f;

    /// <summary>Once a frame, after the waves' level: the rain's settings and the wind to the add-on.</summary>
    private void RainFrame()
    {
        var a = (float.IsFinite(config.FogWindDir) ? config.FogWindDir : 0f) * MathF.PI / 180f;
        var level = float.IsFinite(waterWaves.Level) ? Math.Clamp(waterWaves.Level, 0f, 1f) : 0.3f;
        var sp = 1.5f + 10f * level;
        atmos.PublishRainfall(RainFallAsked, config.RainFallCompare, config.RainFallTest,
            gameLean: state == "Cutscene", gameWind: LwOn && config.WindGame && AddonMinorNow >= AirAddonMinor,
            config.RainFallAmount, RainStreakSeconds, config.RainFallThickMm * 0.001f, config.RainFallSpeed, config.RainFallCarry,
            config.RainFallBright, config.RainFallSplash, config.RainFallFar, (uint)Math.Clamp(config.RainFallCap, 5000, 400000),
            MathF.Sin(a) * sp, -MathF.Cos(a) * sp,
            rings: config.RainFallRings && AddonMinorNow >= RainLandAddonMinor, land: config.RainFallLand && AddonMinorNow >= RainLandAddonMinor,
            drips: config.RainFallDrips && AddonMinorNow >= RainDripsAddonMinor, dripView: config.RainFallDripsView,
            dripAmount: config.RainFallDripsAmount, dripEdge: config.RainFallDripsEdge, visibility: config.RainFallVisibility);
    }

    private static string RainFallStatusText(Plugin p, Configuration c)
    {
        if (!c.RainFall) return "";
        if (!c.Enabled) return "Lightwarden is off.";
        if (!c.Fog) return "Needs Lightwarden's fog on (\"Light shafts in the fog\"): the drops are placed at its pass. The game's own rain shows.";
        if (p.AddonMinorNow < RainFallAddonMinor) return "Needs the ReShade add-on 1.144. The game's own rain shows.";
        if (p.rainBroken) return "It failed in the plugin (the log says why): off for this session. The game's own rain shows.";
        if (p.IndoorKeep(0) <= 0f) return "Left out here by the indoor rule (an inn room or a zone set to leave the weather out).";
        var st = p.atmos.RainfallStatus;
        if ((st & 1u) == 0) return "The add-on hasn't answered yet.";
        if ((st & 4u) != 0) return "Its shaders failed to build (ReShade.log says why). The game's own rain shows; off until the game starts again.";
        if ((st & 2u) == 0) return "Starting...";
        if ((st & 16u) == 0) return "No rain falling here now (the game drew none last frame): nothing to replace.";
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        var w = p.atmos.RainfallSkipped;
        var per = (((w >> 10) & 1023u) * 2u).ToString(inv);   // (vertices / 4 x 2: drops a box)
        if ((st & 32u) == 0)
        {
            var why = (st & 8u) == 0 ? "Lightwarden's fog didn't draw last frame (a menu, a debug view, a place the fog leaves alone)"
                : (st & 256u) != 0 ? "the game bound no roof map for its rain (no shelter to go by)"
                : (st & 512u) != 0 ? "the game drew its rain into another picture than the scene"
                : "the add-on is waiting for a frame";
            return "The game is drawing rain (" + per + " drops a box), but " + why + ": the game's own rain shows.";
        }
        // landings and splashes a second: worked out from the drops and the settings, not counted (nothing is stored for a drop)
        var n = p.atmos.RainfallAlive;
        var speed = Math.Clamp(c.RainFallSpeed, 0.3f, 2f);
        var reach = Math.Clamp(c.RainFallFar, 8f, 40f);
        var landings = n * 7f * speed / 24f;
        var near = Math.Min(1f, MathF.PI * 13f * 13f / (4f * reach * reach));
        var splashes = landings * near * Math.Clamp(c.RainFallSplash, 0f, 1f);
        var s = "Running: " + n.ToString("N0", inv) + " drops" + ((st & 2048u) != 0 ? " (at the cap)" : "")
            + "; about " + landings.ToString("N0", inv) + " landings and " + splashes.ToString("N0", inv) + " splashes a second (worked out, not counted)"
            + "; the game's " + (w & 1023u).ToString(inv) + " rain draws skipped (" + per + " drops a box)"
            + "; streaks " + (p.RainStreakSeconds * 1000f).ToString("0", inv) + " ms long" + (p.cameraRig.ShutterSeconds > 0f ? " (the camera's shutter)" : "")
            + ((st & 1024u) != 0 ? "; lamps and shade from the fog's light" : "; the game's light alone (\"Rain and snow lit by the fog's light\" isn't drawing)")
            + ((st & 64u) != 0 ? "; brighter toward the sun or moon" : "; no sun or moon direction now")
            + ((st & 128u) != 0 ? "; along the game's wind" : c.WindGame ? "; the game's wind not seen this frame (your own direction)" : "; along your own wind")
            + (p.state == "Cutscene" ? "; a cutscene: the game's own lean" : "")
            + "; " + ((w >> 20) / 1000.0).ToString("0.00", inv) + " ms of CPU";
        if (c.RainFallRings)
            s += p.AddonMinorNow < RainLandAddonMinor ? "; rings from the landings need the ReShade add-on 1.145"
                : (st & 16384u) != 0 ? "; rings start from these landings" : "; no landings written this frame (the rings are the random ones)";
        if (c.RainFallLand)
            s += p.AddonMinorNow < RainLandAddonMinor ? "; ending on what the screen shows needs the ReShade add-on 1.145"
                : (st & 32768u) != 0 ? "; drops end on what the screen shows" + ((st & 65536u) != 0 ? " (from a copy of the depth)" : "")
                : "; no depth this frame (drops end on the roof map's surface only)";
        if (c.RainFallDrips)
        {
            var wet = ((st >> 18) & 127u).ToString(inv);
            s += p.AddonMinorNow < RainDripsAddonMinor ? "; drips from roof edges need the ReShade add-on 1.151"
                : (st & (1u << 25)) != 0 ? "; the drips' shaders failed (ReShade.log says why)"
                : (st & 131072u) != 0 ? "; drips from roof edges drawing (the roofs " + wet + " % wet" + (c.RainFallDripsView ? ", EDGES' VIEW" : "") + ")"
                : "; drips from roof edges: the roofs " + wet + " % wet (they drip in steady rain or heavier, after about half a minute)";
        }
        if ((st & 4096u) != 0) s += "; COMPARE: the left half is the game's own";
        if ((st & 8192u) != 0) s += "; TEST VIEW: green in the open, red hidden by the roof map, blue past the map";
        return s + ".";
    }

    private static bool DrawRainFall(Plugin p, Configuration c)
    {
        var changed = false;
        ImGui.TextUnformatted("Falling rain");
        changed |= ImGui.Checkbox("Our own falling rain (in the place of the game's)##rainfall", ref c.RainFall);
        if (ImGui.IsItemHovered()) Ui.Tip("Lightwarden's own rain in the game's rain weathers: thin streaks lit by the light behind them, none under roofs, with "
            + "splashes near you.\nCost: about 0.15-0.4 ms at 80,000 drops (estimated). Needs Lightwarden's fog and add-on 1.144.");
        if (!c.RainFall) return changed;
        ImGui.Indent();
        var st = RainFallStatusText(p, c);
        if (st.Length > 0) ImGui.TextWrapped(st);
        changed |= ImGui.SliderFloat("Amount##rainfall", ref c.RainFallAmount, 0.25f, 16f, "%.2f", ImGuiSliderFlags.Logarithmic);
        if (ImGui.IsItemHovered()) Ui.Tip("Times the game's own drops per cubic metre; 2 to start. Never more than \"Most drops\".");
        // (1.179, add-on 1.168) the drops' opacity
        changed |= ImGui.SliderFloat("Visibility##rainfall", ref c.RainFallVisibility, 0.25f, 4f, "%.2f", ImGuiSliderFlags.Logarithmic);
        if (ImGui.IsItemHovered()) Ui.Tip("How opaque each drop is. 1 = as the game's own rain, which is faint: a streak is about a pixel wide and a few "
            + "percent brighter than what is behind it. 2 to 3 makes rain plain to see; 4 is the most.\nCost: none.");
        if (p.AddonMinorNow < FallVisAddonMinor) { ImGui.SameLine(); ImGui.TextDisabled($"(needs the ReShade add-on 1.168; this one is {AddonVer(p.AddonMinorNow)})"); }
        var shutter = p.cameraRig.ShutterSeconds > 0f;
        if (shutter) ImGui.BeginDisabled();
        changed |= ImGui.SliderFloat("Streak length (ms)##rainfall", ref c.RainFallStreakMs, 4f, 80f, "%.0f", ImGuiSliderFlags.Logarithmic);
        if (shutter) ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("How long each streak is (the shutter). While the manual camera sets a shutter, that is used.\nCost: none.");
        changed |= ImGui.SliderFloat("Thickness (mm)##rainfall", ref c.RainFallThickMm, 0.5f, 6f, "%.1f", ImGuiSliderFlags.Logarithmic);
        if (ImGui.IsItemHovered()) Ui.Tip("A streak's width in the world. On screen it is never wider than about 2.5 pixels (at 1440 rows): "
            + "a near drop gets fainter, not fatter; and never finer than a pixel: a far one thins out instead. So this mostly sets how "
            + "strong the rain reads. Cost: none.");
        changed |= ImGui.SliderFloat("Speed##rainfall", ref c.RainFallSpeed, 0.5f, 1.6f, "%.2f");
        if (ImGui.IsItemHovered()) Ui.Tip("How fast they fall: at 1, each drop between 5 and 9 m/s by its size. Cost: none.");
        changed |= ImGui.SliderFloat("Carried by the wind##rainfall", ref c.RainFallCarry, 0f, 1f, "%.2f");
        if (ImGui.IsItemHovered()) Ui.Tip("How much of the wind's speed the drops take, leaning them (about 4 degrees in still rain at 0.3, 25 in a gale).\nCost: "
            + "none.");
        changed |= ImGui.SliderFloat("Brightness against the light##rainfall", ref c.RainFallBright, 0f, 2f, "%.2f");
        if (ImGui.IsItemHovered()) Ui.Tip("How much brighter a drop is toward the sun, moon or lamps behind it. It never glows by itself.\nCost: none.");
        changed |= ImGui.SliderFloat("Splashes (how many)##rainfall", ref c.RainFallSplash, 0f, 1f, "%.2f");
        if (ImGui.IsItemHovered()) Ui.Tip("The share of drops landing within 15 m that make a small splash. 0 none.\nCost: none to speak of.");
        changed |= ImGui.SliderFloat("How far (m)##rainfall", ref c.RainFallFar, 10f, 40f, "%.0f");
        if (ImGui.IsItemHovered()) Ui.Tip("How far from the camera the drops reach; they fade out over the last third. The game's roof map "
            + "reaches 30 m: farther drops can't be sheltered. A larger reach spreads the same number of drops thinner once the cap is "
            + "reached.");
        changed |= ImGui.SliderInt("Most drops##rainfall", ref c.RainFallCap, 5000, 400000);
        if (ImGui.IsItemHovered()) Ui.Tip("The cap on the drops drawn. 80,000 to start. Cost: the GPU time goes with the drops drawn "
            + "(estimated 0.15 to 0.4 ms at 80,000; not measured yet).");
        // (1.150) rings from the landings; drops end on what the screen shows
        changed |= ImGui.Checkbox("Rings start where these drops land##rainfall", ref c.RainFallRings);
        if (ImGui.IsItemHovered()) Ui.Tip("Puddle and water rings start where these drops land instead of at random: none under roofs, more in heavier "
            + "rain.\nCost: under 0.05 ms (estimated). Needs add-on 1.145.");
        changed |= ImGui.Checkbox("Drops end on characters and other things on screen##rainfall", ref c.RainFallLand);
        if (ImGui.IsItemHovered()) Ui.Tip("Drops within 10 m end on characters and other things on screen with a small splash.\nCost: under 0.1 ms (estimated). "
            + "Needs add-on 1.145.");
        // (1.157) rain, stage 2: drips from roof edges and awnings
        var oldDrips = p.AddonMinorNow < RainDripsAddonMinor;
        if (oldDrips) ImGui.BeginDisabled();
        changed |= ImGui.Checkbox("Drips from roof edges and awnings##rainfall", ref c.RainFallDrips);
        if (oldDrips) ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Rows of heavier drips from roof, awning and bridge edges within 12 m, in steady rain or heavier. Check the edges with "
            + "the test view below.\nCost: under 0.1 ms (estimated). Needs add-on 1.151.");
        if (c.RainFallDrips)
        {
            ImGui.Indent();
            changed |= ImGui.SliderFloat("How much##raindrips", ref c.RainFallDripsAmount, 0f, 2f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("How fast each edge drips (1: about one drip a second from each dripping spot in steady rain, "
                + "faster in a downpour). 0: none. Cost: none.");
            changed |= ImGui.SliderFloat("Edge height (m)##raindrips", ref c.RainFallDripsEdge, 0.5f, 3.6f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("The least drop from an edge to the surface below it for the edge to drip. Lower: awnings over "
                + "steps and low ledges drip too (and more terrain ledges); higher: only real roofs and bridges. Cost: none.");
            changed |= ImGui.Checkbox("Show the edges found (test view)##raindrips", ref c.RainFallDripsView);
            if (ImGui.IsItemHovered()) Ui.Tip("A marker on each edge the drips found, in place of the drips: yellow where the roof slopes "
                + "toward the edge (drips most), orange where it is flat or slopes away. Look for edges that shouldn't drip and edges "
                + "missed. Within 12 m.");
            ImGui.Unindent();
        }
        changed |= ImGui.Checkbox("Compare (left half: the game's own rain)##rainfall", ref c.RainFallCompare);
        if (ImGui.IsItemHovered()) Ui.Tip("The game's own rain in the left half of the picture, Lightwarden's in the right half. Costs the "
            + "game's rain draws again while on.");
        changed |= ImGui.Checkbox("Test view: the shelter##rainfall", ref c.RainFallTest);
        if (ImGui.IsItemHovered()) Ui.Tip("Test view: drops in green in the open, red under the roof map, blue past it.");
        if (ImGui.SmallButton("Reset##rainfall"))
        {
            c.RainFallAmount = Defaults.RainFallAmount; c.RainFallStreakMs = Defaults.RainFallStreakMs; c.RainFallThickMm = Defaults.RainFallThickMm;
            c.RainFallSpeed = Defaults.RainFallSpeed; c.RainFallCarry = Defaults.RainFallCarry; c.RainFallBright = Defaults.RainFallBright;
            c.RainFallVisibility = Defaults.RainFallVisibility;
            c.RainFallSplash = Defaults.RainFallSplash; c.RainFallFar = Defaults.RainFallFar; c.RainFallCap = Defaults.RainFallCap;
            c.RainFallCompare = false; c.RainFallTest = false;
            c.RainFallDripsAmount = Defaults.RainFallDripsAmount; c.RainFallDripsEdge = Defaults.RainFallDripsEdge; c.RainFallDripsView = false;   // (1.157)
            changed = true;
        }
        ImGui.Unindent();
        return changed;
    }
}
