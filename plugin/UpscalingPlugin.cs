using Dalamud.Bindings.ImGui;

namespace Lightwarden;

// (plugin 1.136, add-on 1.131) Tools > Upscaling: DLSS and FSR upscaling. With an upscaler the game draws its scene smaller than
// its buffers, into their top-left corner; Lightwarden's passes took the buffers' size for the scene's. The add-on now measures
// the scene's size every frame (the G-buffer pass's viewport), and behind the switch here its passes follow it, one round of
// passes at a time. Step 1: the AO.
public sealed partial class Plugin
{
    /// <summary>What the add-on last saw the game's scene drawn at, in words (the Upscaling page and the capture's notes).</summary>
    internal static string SceneSizeText(Plugin p)
    {
        if (p.AddonMinorNow < SceneSizeAddonMinor) return "needs the ReShade add-on 1.131 (this one is older: the scene's size isn't measured)";
        var st = p.bridge?.SceneSeen ?? 0u;
        if (st == 0) return "the add-on hasn't seen the game draw a scene yet";
        uint h = st & 0x1FFFu, w = (st >> 13) & 0x1FFFu;
        if (w == 0 || h == 0)   // (add-on 1.131.1) draws seen, no size noted: why
            return "the add-on saw the game's scene draws but could not take a size from them ("
                + ((st & (1u << 29)) == 0 ? "in fact it saw no draw with five targets at all" : (st & (1u << 30)) != 0 ? "their viewport doesn't start at the buffers' corner"
                   : (st & (1u << 31)) != 0 ? "their size was not one it accepts" : "no reason noted")
                + $"; status 0x{st:X}): " + Plugin.ReportThisLine;
        var smaller = (st & (1u << 26)) != 0;
        var on = (st & (1u << 27)) != 0;
        var used = (st & (1u << 28)) != 0;
        if (!smaller) return $"the game draws the scene at {w} x {h}, the whole of its buffers (DLAA, or no upscaling): nothing to follow";
        return $"the game draws the scene at {w} x {h}, smaller than its buffers (an upscaler makes the picture from it); "
            + (!on ? "Lightwarden's passes take the buffers' size (the switch is off)"
               : used ? "followed by the passes listed" : "the switch is on, but no pass that follows ran last frame");
    }

    // (plugin 1.143, add-on 1.138) what "Longer history at a smaller render size" does now, in words. The add-on works from the
    // buffers' own size; this goes by the game window's, which is the same but for a pixel of rounding (hence "about")
    internal static string LongerHistoryText(Plugin p)
    {
        if (p.AddonMinorNow < 238) return "needs the ReShade add-on 1.138";
        var c = p.config;
        if (!c.LongerHistory) return "off: the GI and the AO keep their history as long as at full size";
        var st = p.bridge?.SceneSeen ?? 0u;
        uint h = st & 0x1FFFu, w = (st >> 13) & 0x1FFFu;
        if (w == 0 || h == 0 || (st & (1u << 26)) == 0) return "nothing to do now: the game draws its scene at full size";
        if ((st & (1u << 27)) == 0) return "nothing done now: it needs \"Follow the game's render size\" on";
        var ds = ImGui.GetIO().DisplaySize;
        var area = ds.X > 0f && ds.Y > 0f ? (w * (float)h) / (ds.X * ds.Y) : 1f;
        if (!(area > 0f) || !(area < 1f)) return "nothing to do now: the scene is not smaller than the game's window";
        var k = 1f + (MathF.Min(1f / area, 4f) - 1f) * Math.Clamp(c.LongerHistoryStrength, 0f, 1f);
        return "history kept about " + k.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " times as long now (GI: at most "
            + MathF.Round(24f * k).ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " frames; AO: " + MathF.Round(12f * k).ToString("0", System.Globalization.CultureInfo.InvariantCulture) + ")";
    }

    private static bool DrawUpscaling(Plugin p, Configuration c)
    {
        var changed = false;
        Help("With DLSS or FSR upscaling (OptiScaler's Quality, Balanced and so on), the game draws its scene smaller than the screen and "
            + "the upscaler makes the full picture from it. Lightwarden's passes were written for a scene as large as the screen (DLAA), "
            + "and at a smaller one most of them go wrong. This is being put right one group of passes at a time.");
        ImGui.BeginDisabled(p.AddonMinorNow < SceneSizeAddonMinor);
        changed |= ImGui.Checkbox("Follow the game's render size##upscaling", ref c.FollowSceneSize);
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            Ui.Tip("Passes work at the game's render size instead of the full buffer, so they line up with the picture and cost less with "
                + "DLSS or FSR. Keep it on whenever the game draws below 100%: off, the water's reflections lean and the AO, GI and fog sit "
                + "wrong. At full size (DLAA, native) it changes nothing. Needs add-on 1.131.");
        ImGui.TextWrapped("Now: " + SceneSizeText(p) + ".");
        ImGui.Separator();
        // (plugin 1.141, add-on 1.136) steady small lights
        ImGui.TextUnformatted("Small lights in the distance");
        ImGui.BeginDisabled(p.AddonMinorNow < 236);
        changed |= ImGui.Checkbox("Steady small lights in the distance##upscaling", ref c.SteadyLights);
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            Ui.Tip("Stops tiny far lamps blinking under upscaling by averaging their light over frames. A lamp's light may trail while "
                + "turning.\nCost: one full-screen pass and about 120 MB.");
        if (c.SteadyLights)
        {
            ImGui.SetNextItemWidth(220f);
            changed |= ImGui.SliderFloat("Strength##steadylights", ref c.SteadyLightsStrength, 0f, 1f, "%.2f");
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                Ui.Tip("How much of the blinking is taken out. 1 all, 0 none.\nCost: none.");
            ImGui.SetNextItemWidth(220f);
            changed |= ImGui.SliderFloat("From how far (m)##steadylights", ref c.SteadyLightsFrom, 5f, 200f, "%.0f");
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                Ui.Tip("Nothing nearer than this is touched (sparkle on snow and sand, glints on gear and wet ground near you keep their "
                    + "twinkle); it eases in up to one and a half times this distance.\nCost: none of its own.");
        }
        ImGui.EndDisabled();
        ImGui.Separator();
        // (plugin 1.143, add-on 1.138) longer history at a smaller render size
        ImGui.TextUnformatted("GI and AO at a smaller render size");
        ImGui.BeginDisabled(p.AddonMinorNow < 238);
        changed |= ImGui.Checkbox("Longer history at a smaller render size##upscaling", ref c.LongerHistory);
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            Ui.Tip("At a smaller render size, the GI and AO keep their history longer to cancel the extra noise; they react to light "
                + "changes more slowly.\nCost: none. Needs \"Follow the game's render size\".");
        if (c.LongerHistory)
        {
            ImGui.SetNextItemWidth(220f);
            changed |= ImGui.SliderFloat("Strength##longerhistory", ref c.LongerHistoryStrength, 0f, 1f, "%.2f");
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                Ui.Tip("How much longer the history is. 1 all the way, 0 none.\nCost: none.");
        }
        ImGui.TextWrapped("Now: " + LongerHistoryText(p) + ".");
        ImGui.EndDisabled();
        ImGui.Separator();
        changed |= DrawDepthNoJitter(p, c);   // (plugin 1.184, add-on 1.172)
        ImGui.TextUnformatted("Passes that follow it so far:");
        ImGui.BulletText("Ambient occlusion (and the game's footprints in it)");
        if (p.AddonMinorNow >= 232)   // (plugin 1.137, add-on 1.132)
            ImGui.BulletText("Global illumination: the bounce, the light from glows, the fill; the lamps' own light; the sky's shade from above");
        if (p.AddonMinorNow >= 233)   // (plugin 1.138, add-on 1.133)
            ImGui.BulletText("Reflections on surfaces and gear; the water's reflections and the mirror they read");
        if (p.AddonMinorNow >= 234)   // (plugin 1.139, add-on 1.134)
            ImGui.BulletText("Lightwarden's fog: shafts, haze, the ground mist, lamps and glows in the fog (the game's own fog was used until then)");
        if (p.AddonMinorNow >= 235)   // (plugin 1.140, add-on 1.135)
            ImGui.BulletText("Wet surfaces, specular anti-aliasing, sparkle on snow and sand (they were off until then); the GI seeing off screen");
        if (p.AddonMinorNow >= 237)   // (plugin 1.142, add-on 1.137)
            ImGui.BulletText("What ReShade's effects read: the depth (its edges by the filtered value), the game's motion, the effects' own depth, the hair edges' source");
        if (p.AddonMinorNow >= 239)   // (plugin 1.144, add-on 1.139; needs Lightwarden Light 1.2, Diffusion 1.3, Halation 1.3, Tonemap 1.11; (1.144.1) Bloom 2.2)
            ImGui.BulletText("ReShade effects on the game's light: Light, Bloom, Diffusion, Halation and the Tonemap work on the scene's part alone");
        if (p.AddonMinorNow >= 238)   // (plugin 1.143, add-on 1.138)
            ImGui.BulletText("The GI's and the AO's history, kept longer at a smaller size (the option above; off by default)");
        ImGui.TextUnformatted("Still to come, and wrong at a smaller render size until then:");
        if (p.AddonMinorNow < 232) ImGui.BulletText("Global illumination and the lamps' own light (the add-on 1.132 has them)");
        if (p.AddonMinorNow < 233) ImGui.BulletText("Reflections, water and the mirror (the add-on 1.133 has them)");
        if (p.AddonMinorNow < 234) ImGui.BulletText("Fog and mist (the add-on 1.134 has them; until then the game's own fog is used)");
        if (p.AddonMinorNow < 235) ImGui.BulletText("Wet surfaces, specular anti-aliasing, sparkle (the add-on 1.135 has them; until then they are off)");
        if (p.AddonMinorNow < 237) ImGui.BulletText("What ReShade's effects read after the upscaler: depth, motion (the add-on 1.137 has them)");
        // (plugin 1.143.1) said in full: 1.142 called the tonemap right, but its meter reads the whole buffer too. (1.144) The
        // add-on 1.139 tells the effects which part is the scene, and Light 1.2, Diffusion 1.3, Halation 1.3, Tonemap 1.11 use it
        if (p.AddonMinorNow >= 239)
            ImGui.BulletText("Nothing known.");   // (1.144.1: Bloom 2.2's two techniques for the game's light follow it too)
        else
        {
        ImGui.BulletText("ReShade effects drawn into the game's light (Light, Bloom, Diffusion, Halation, Tonemap): they work on the whole");
        ImGui.TextWrapped("      buffer, and the part the scene doesn't use is black. What they do pixel by pixel is right. What they measure over "
            + "the frame is not: the tonemap's meter, the glows' key and Light's averages count that black as part of the picture. An "
            + "automatic exposure then reads the scene as darker than it is and goes up as far as its limits allow, and blurs "
            + "reach into the black at the right and bottom edges. (Seen in game, Nov 26: sky and glows far too bright by day. The "
            + "add-on 1.139 with the effect files of plugin 1.144 has the fix.)");
        }
        ImGui.TextUnformatted("Seen right in game at DLSS Quality (Nov 26):");
        ImGui.BulletText("Skin and hair up close, hair edges, the depth of field's edge, clouds by day, lamp shadows");
        ImGui.TextUnformatted("Expected to be right as they are, not yet checked in game at a smaller size:");
        ImGui.BulletText("The lens flare (read through again for 1.143: it was built for a smaller view from the start, nothing changed)");
        ImGui.BulletText("Light through skin, the sun's shadows, aetherytes, sand and snow on the wind");
        ImGui.Separator();
        ImGui.TextWrapped("In OptiScaler, pick the quality (Quality, Balanced...) and restart the game: the render size only holds still after "
            + "a restart. While it floats from frame to frame, the passes follow it a frame late.");
        ImGui.Separator();
        changed |= DrawDlssControls(p, c);   // (1.173, add-on 1.163)
        return changed;
    }
    // (1.173, add-on 1.163) the DLSS controls (D2 of the DLSS and HDR report): the model preset and the render size of the game's own
    // DLSS, without OptiScaler. The add-on steps into the game's calls to NVIDIA's DLSS (ngx_probe.hpp): its box counts from the next
    // game start (the file in Lightwarden's data folder since 1.207.2, beside the game's exe before), the preset and the size from the
    // game's next set-up of DLSS
    private static readonly string[] DlssPresetNames =
    {
        "The game's own", "K: first transformer model (DLSS's usual pick)", "J: first transformer model, a little sharper",
        "M: second transformer model", "L: second transformer model, the heaviest",
    };
    private static readonly int[] DlssPresetValues = { 0, 11, 10, 13, 12 };
    private static readonly string[] DlssSizeNames =
    {
        "The game's own", "DLAA (100 %)", "Ultra Quality (77 %)", "Quality (67 %)", "Balanced (58 %)", "Performance (50 %)", "Custom",
    };
    private static readonly int[] DlssSizeValues = { 0, 100, 77, 67, 58, 50 };   // ((1.176) Ultra Quality; "Custom" comes after the last)

    /// <summary>The camera region's word for the add-on: bit 0 the box, 8-15 the preset, 16-23 the size's percent.</summary>
    internal static uint DlssCtlWord(Configuration c, uint addonMinor)
    {
        if (addonMinor < DlssCtlAddonMinor || !c.DlssControls) return 0u;
        var preset = c.DlssPreset is >= 0 and <= 31 ? (uint)c.DlssPreset : 0u;
        var size = c.DlssSize is >= 33 and <= 100 ? (uint)c.DlssSize : 0u;
        return 1u | (preset << 8) | (size << 16);
    }

    private static bool DrawDlssControls(Plugin p, Configuration c)
    {
        var changed = false;
        ImGui.TextUnformatted("DLSS controls");
        Help("For the game's own DLSS (System Configuration > Graphics Settings > Graphics Upscaling: NVIDIA DLSS), without OptiScaler: "
            + "which DLSS model it runs, and the size the game renders at before DLSS makes the full picture. With OptiScaler in, its "
            + "own settings for these come after Lightwarden's and win.");
        if (p.AddonMinorNow < DlssCtlAddonMinor)
        {
            ImGui.TextDisabled($"Needs the ReShade add-on 1.163 (this one is {AddonVer(p.AddonMinorNow)}).");
            return false;
        }
        changed |= ImGui.Checkbox("DLSS controls (from the next game start)##dlssctl", ref c.DlssControls);
        if (ImGui.IsItemHovered())
            Ui.Tip("Lets Lightwarden pick the DLSS model and the render size. It steps into the game's calls to NVIDIA's DLSS, so the box "
                + "counts from the next game start; a start that doesn't reach its first frames turns it off again.\n"
                + "Cost: none of its own (a heavier model or a larger render size costs what it costs).");
        if (c.DlssControls)
        {
            var pi = Math.Max(0, Array.IndexOf(DlssPresetValues, c.DlssPreset));
            ImGui.SetNextItemWidth(360f);
            if (ImGui.Combo("Model##dlssctl", ref pi, DlssPresetNames, DlssPresetNames.Length)) { c.DlssPreset = DlssPresetValues[pi]; changed = true; }
            if (ImGui.IsItemHovered())
                Ui.Tip("Which of DLSS's models makes the picture. K is what DLSS picks itself for DLAA, Quality and Balanced. M and L are the "
                    + "newer models (sharper, steadier, less ghosting) and cost more, L the most; NVIDIA recommends them on RTX 40 "
                    + "cards and newer. With add-on 1.166 it changes while you play, about two seconds after you pick it (a short hitch as DLSS is "
                    + "made again); before that, when the game sets DLSS up (its start, and each log-in).\n"
                    + "Cost: K and J as now; M and L more GPU time per frame.");
            const int customAt = 6;   // DlssSizeValues.Length: "Custom"
            var si = c.DlssSizeCustom ? customAt : Math.Max(0, Array.IndexOf(DlssSizeValues, c.DlssSize));
            ImGui.SetNextItemWidth(220f);
            if (ImGui.Combo("Render size##dlssctl", ref si, DlssSizeNames, DlssSizeNames.Length))
            {
                c.DlssSizeCustom = si == customAt;
                if (si < customAt) c.DlssSize = DlssSizeValues[si];
                else if (c.DlssSize < 33 || c.DlssSize > 100) c.DlssSize = 75;
                changed = true;
            }
            if (ImGui.IsItemHovered())
                Ui.Tip("The size the game renders at, as a share of the picture's width and height; DLSS makes the full picture from it. "
                    + "The game asks DLSS for its sizes once, when it starts, so a new size counts from the next game start, or about a "
                    + "second after you pick it with the box below ticked. "
                    + "Lightwarden answers with this one size, so the game's dynamic resolution no longer moves it.\n"
                    + "Cost: smaller is faster and softer; 100 % is the dearest.");
            if (c.DlssSizeCustom)
            {
                var v = Math.Clamp(c.DlssSize, 33, 100);
                ImGui.SetNextItemWidth(220f);
                if (ImGui.SliderInt("Percent##dlssctl", ref v, 33, 100, "%d %%")) { c.DlssSize = Math.Clamp(v, 33, 100); changed = true; }
                if (ImGui.IsItemHovered())
                    Ui.Tip("Percent of the picture's width and height. 100 is DLAA, 67 Quality, 50 Performance, 33 Ultra Performance.\n"
                        + "Cost: as the render size above.");
            }
            // (1.182) the render size while playing (DlssLive.cs)
            changed |= ImGui.Checkbox("Change the render size while playing##dlssctl", ref c.DlssSizeLive);
            if (ImGui.IsItemHovered())
                Ui.Tip("A new render size counts about a second after you pick it, with a short hitch as the game makes DLSS again. "
                    + "Lightwarden clears the game's note of the size it last asked DLSS about, so the game asks again and gets the new one.\n"
                    + "Cost: none while nothing changes.");
        }
        // (1.182) a test: the camera's jitter made what DLSS is told (DlssLive.cs). The game's own DLSS, with or without the controls
        changed |= ImGui.Checkbox("Jitter matched to what DLSS is told (test)##dlssctl", ref c.DlssJitterMatch);
        if (ImGui.IsItemHovered())
            Ui.Tip("The game moves the camera a part of a pixel each frame and tells DLSS by how much. Below 100 % render size it moves "
                + "the camera less than it tells DLSS. This makes the two the same; look for a sharper, steadier picture, or for shimmer.\n"
                + "Cost: none.");
        ImGui.TextWrapped("Jitter now: " + p.DlssJitterText() + ".");
        ImGui.TextWrapped("Now: " + DlssControlsText(p) + ".");
        // (1.176) in plain words when what is picked isn't what runs (his first try, Dec 2: he changed both while playing and saw nothing)
        if (c.DlssControls && p.atmos.TryReadCamera(out var rd2) && (rd2.DlssStatus & 1u) != 0)
        {
            var st2 = rd2.DlssStatus;
            var sizeNow = (st2 & 8u) != 0 ? (int)((st2 >> 24) & 0xFFu) : 0;
            var presetNow = (st2 & 4u) != 0 ? (int)((st2 >> 8) & 0xFFu) : 0;
            var want = c.DlssSize is >= 33 and <= 100 ? c.DlssSize : 0;
            if (want != sizeNow)
                WarnText(c.DlssSizeLive
                    ? "The render size you picked isn't in force yet. It changes about a second after you pick it"
                      + (p.DlssSizeLiveNote.Length > 0 ? " (" + p.DlssSizeLiveNote + ")" : "") + "; if this line stays, " + (PublicBuild ? "see dalamud.log." : "send dalamud.log.")
                    : "The render size you picked isn't in force yet: the game reads it once, at its start. Restart the game, or tick "
                      + "\"Change the render size while playing\".");
            else if (c.DlssPreset != presetNow && rd2.DlssOut != 0)
                WarnText(p.AddonMinorNow >= DlssLiveAddonMinor
                    ? "The model you picked isn't in force yet. It changes while you play, about two seconds after you pick it; if this line stays, "
                      + (PublicBuild ? "see ReShade.log." : "send ReShade.log.")
                    : "The model you picked isn't in force yet: it is given when the game sets DLSS up. Log out to the title screen and back in, "
                      + "or restart the game.");
        }
        return changed;
    }

    /// <summary>The DLSS controls' state in words, from the add-on's status words (camera region 740-752 and the probe's bits).</summary>
    internal static string DlssControlsText(Plugin p)
    {
        if (p.AddonMinorNow < DlssCtlAddonMinor) return "needs the ReShade add-on 1.163";
        var c = p.config;
        if (!p.atmos.TryReadCamera(out var rd)) return c.DlssControls ? "the add-on isn't answering yet" : "off";
        var bb = rd.HdrBbStatus;
        var st = rd.DlssStatus;
        bool tripped = (bb & (1u << 26)) != 0, cantWrite = (bb & (1u << 30)) != 0, noImport = (bb & (1u << 31)) != 0, wrappedAny = (bb & (1u << 28)) != 0;
        bool installed = (st & 1u) != 0, sizeHook = (st & 2u) != 0, presetSet = (st & 4u) != 0, sizeGiven = (st & 8u) != 0, asked = (st & 16u) != 0;
        bool inFile = (st & 32u) != 0;
        if (cantWrite) return "Lightwarden-dlss-probe.txt (in " + LwData.Shown + ", or next to the game) couldn't be written: the controls can't be switched";
        if (!installed)
        {
            if (!c.DlssControls) return "off";
            if (noImport) return "not installed: the game's exe has no import of GetProcAddress (" + Plugin.ReportThis + ")";
            if (tripped) return "held off: a start with it never reached its first frames. Untick and tick the box to try again";
            return inFile ? "asked for: on from the next game start" : "asked for: being written for the next game start";
        }
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        var s = "on for this start";
        if (!c.DlssControls) return s + ", but unticked: nothing is changed from now on, and the next start is without it";
        if (!wrappedAny) return s + "; the game hasn't called DLSS yet (is NVIDIA DLSS picked in the game's graphics settings?)";
        if (rd.DlssDll != 0) s += $"; DLSS {rd.DlssDll >> 20}.{(rd.DlssDll >> 12) & 0xFFu}.{rd.DlssDll & 0xFFFu}";
        uint ow = rd.DlssOut & 0xFFFFu, oh = rd.DlssOut >> 16, rw = rd.DlssRender & 0xFFFFu, rh = rd.DlssRender >> 16;
        if (ow != 0 && oh != 0 && rw != 0 && rh != 0)
            s += $"; rendering {rw} x {rh} for a {ow} x {oh} picture (" + (100f * rw / ow).ToString("0", inv) + " %)";
        else if (ow == 0) s += "; the game hasn't set DLSS up yet";
        var preset = (st >> 8) & 0xFFu;
        if (presetSet && preset is >= 1 and <= 26) s += $"; model preset {(char)('A' + preset - 1)} asked for";
        else if (c.DlssPreset != 0) s += "; the model picked counts from the next time the game sets DLSS up (its next start for certain)";
        else s += "; the game's own model hints";
        if (c.DlssSize != 0)
        {
            if (sizeGiven) s += $"; render size given: {(st >> 24) & 0xFFu} %"
                + (((st >> 24) & 0xFFu) != (uint)c.DlssSize ? " (the new size counts from the game's next question)" : "");
            else if (asked) s += "; the game asked for a size and got DLSS's own (yours counts from its next question)";
            else if (!sizeHook) s += "; the size question couldn't be reached (" + Plugin.ReportThisLine + ")";
            else s += "; the game hasn't asked DLSS for a size: it asks only with its own \"Enable dynamic resolution\" on, and renders "
                + "at full size (DLAA) without";
        }
        return s;
    }


    // (plugin 1.184, add-on 1.172) "Depth without the camera's jitter": the depth ReShade's effects read at a smaller render size
    // (Lightwarden DoF's line between sharp and blurred), with this frame's camera shift taken out of its stretch
    private static bool DrawDepthNoJitter(Plugin p, Configuration c)
    {
        var changed = false;
        ImGui.TextUnformatted("Depth for ReShade's effects at a smaller render size");
        var old = p.AddonMinorNow < DepthNoJitterAddonMinor;
        ImGui.BeginDisabled(old);
        changed |= ImGui.Checkbox("Depth without the camera's jitter##upscaling", ref c.DepthNoJitter);
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            Ui.Tip("Under DLSS the game shifts its camera a part of a pixel each frame. The upscaler takes that out of the picture, but "
                + "the depth ReShade's effects read still had it, so a depth of field's line between sharp and blurred sat up to half "
                + "a pixel off the picture's, differently each frame. This takes the shift out of the depth too. Only below 100 % "
                + "render size; needs \"Follow the game's render size\".\nCost: none to speak of (one small copy a frame).");
        if (c.DepthNoJitter)
        {
            ImGui.SetNextItemWidth(220f);
            changed |= ImGui.SliderFloat("How much##depthnojitter", ref c.DepthNoJitterAmount, -1.5f, 1.5f, "%.2f");
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                Ui.Tip("1: all of the shift is taken out (the right amount). 0: none. Below 0 it is put in the other way round, which "
                    + "should look worse: only there to check the direction is right.\nCost: none.");
            c.DepthNoJitterAmount = float.IsFinite(c.DepthNoJitterAmount) ? Math.Clamp(c.DepthNoJitterAmount, -1.5f, 1.5f) : 1f;
            // (plugin 1.185, add-on 1.173) its edges follow the picture
            var oldFollow = p.AddonMinorNow < DepthFollowAddonMinor;
            ImGui.BeginDisabled(oldFollow);
            changed |= ImGui.Checkbox("Depth edges follow the picture##upscaling", ref c.DepthFollowPicture);
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                Ui.Tip("One frame of the smaller depth can't place an edge finer than its own pixels, and it lands a little differently "
                    + "each frame, so a depth of field's line between sharp and blurred flickers. The upscaled picture already has every "
                    + "edge steady and fine. With this, where near and far meet, each pixel takes the depth of the side its own colour "
                    + "matches. Where the two sides look alike the edge stays as before.\nCost: small (a few reads of the picture "
                    + "along edges only, and a copy of the picture).");
            if (c.DepthFollowPicture)
            {
                ImGui.SetNextItemWidth(220f);
                changed |= ImGui.SliderFloat("Least difference##depthfollow", ref c.DepthFollowMargin, 0.02f, 0.5f, "%.2f");
                if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                    Ui.Tip("How much nearer in colour a pixel must be to one side before the picture decides. Lower: it decides more "
                        + "often, and may pick wrongly where the two sides look alike. Higher: more edges stay as before.\nCost: none.");
                c.DepthFollowMargin = float.IsFinite(c.DepthFollowMargin) ? Math.Clamp(c.DepthFollowMargin, 0.02f, 0.5f) : 0.15f;
            }
            ImGui.EndDisabled();
            if (oldFollow && !old) ImGui.TextDisabled($"Needs the ReShade add-on 1.173 (this one is {AddonVer(p.AddonMinorNow)}).");
            var cmp = p.depthNoJitterCompare;
            if (CompareBox("Compare (left half as before)##depthnojitter", ref cmp)) p.depthNoJitterCompare = cmp;
        }
        ImGui.EndDisabled();
        if (old) ImGui.TextDisabled($"Needs the ReShade add-on 1.172 (this one is {AddonVer(p.AddonMinorNow)}).");
        ImGui.Separator();
        return changed;
    }
}
