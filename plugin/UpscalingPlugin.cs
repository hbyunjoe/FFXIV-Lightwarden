using Dalamud.Bindings.ImGui;

namespace Lightwarden;

// (plugin 1.136, add-on 1.131) Tools > Upscaling: DLSS and FSR upscaling. With an upscaler the game draws its scene smaller than
// its buffers, into their top-left corner; Lightwarden's passes took the buffers' size for the scene's. The add-on now measures
// the scene's size every frame (the G-buffer pass's viewport), and behind the switch here its passes follow it, one round of
// passes at a time. Step 1: the AO.
public sealed partial class Plugin
{
    // (1.207.4, his test of 67 %, 100 % and 99 %) the factor the game's jitter is raised by while FSR runs, set from the add-on's
    // measure of the jitter's reach so it spans about +-0.5 px at every size (x 4 was right at 67 %, twice too much at 99 %)
    internal float fsrJitterK = 4f;
    private uint fsrReachSeq = uint.MaxValue;
    private uint FsrKBits() => (uint)Math.Clamp(MathF.Round(fsrJitterK * 16f), 16f, 128f);
    // (1.207.4, stage 3) the add-on that has AMD FSR (fsr_bridge.hpp in both builds)
    internal const uint FsrAddon = 30800;   // ((1.208.0) the first release with it)
    private bool fsrJmHeld;
    private float fsrJmGame;
    /// <summary>Camera word 624: bit 0 the bridge, 1 FSR in the frame, 2-5 the tests' flips, 6 the debug view, 7 AMD's checks, 16-23
    /// the sharpness (x 255).</summary>
    internal uint FsrCtlWord()
    {
        var c = config;
        var inFrame = c.Enabled && c.FsrOn && AddonMinorNow >= FsrAddon;
        var sharp = (uint)Math.Clamp(MathF.Round((float.IsFinite(c.FsrSharpness) ? c.FsrSharpness : 0.2f) * 255f), 0f, 255f) << 16
                    | FsrKBits() << 8;
        return inFrame ? 1u | 2u | sharp : 0u;
    }
    // each frame: while FSR runs in the frame (the add-on's status bit 16), the game's jitter multiplier x fsrJitterK (the probe's
    // jitter spanned a quarter of a pixel; FSR wants about a whole one); the game's own put back when it stops
    private unsafe void FsrJitterTick()
    {
        var gc = FFXIVClientStructs.FFXIV.Client.Graphics.Render.GraphicsConfig.Instance();
        var st = atmos.TryReadCamera(out var rd) ? rd.FsrStatus : 0u;
        var on = (FsrCtlWord() & 2u) != 0 && gc != null && (st & (3u << 16)) != 0;
        if (!on)
        {
            if (fsrJmHeld && gc != null) { gc->JitterMultiplier = fsrJmGame; Log.Information($"Lightwarden: FSR: the game's jitter multiplier back at {fsrJmGame:0.###}."); }
            fsrJmHeld = false;
            return;
        }
        if (!fsrJmHeld)
        {
            var jm = gc->JitterMultiplier;
            if (!float.IsFinite(jm) || jm <= 0.01f || jm >= 16f) return;
            fsrJmGame = jm; fsrJmHeld = true;
            Log.Information($"Lightwarden: FSR: the game's jitter multiplier was {jm:0.###}; x {fsrJitterK:0.##} while FSR runs.");
        }
        // the factor from the add-on's last measure, taken at this factor: the reach to about 0.5 px
        var w = rd.FsrReach;
        if (w != 0u && (w >> 20) != fsrReachSeq)
        {
            fsrReachSeq = w >> 20;
            var reach = (w & 0xFFFu) / 1000f;
            if (((w >> 12) & 0xFFu) == FsrKBits() && reach > 0.05f)
            {
                var k = Math.Clamp(fsrJitterK * 0.5f / reach, 1f, 8f);
                if (MathF.Abs(k / fsrJitterK - 1f) > 0.06f)
                {
                    Log.Information($"Lightwarden: FSR: the jitter reached +-{reach:0.000} px at x {fsrJitterK:0.##}: x {k:0.##} from now.");
                    fsrJitterK = k;
                }
            }
        }
        gc->JitterMultiplier = Math.Clamp(fsrJmGame * Math.Clamp(fsrJitterK, 1f, 8f), 0.05f, 15f);
    }

    // (1.207.4) the game's Graphics Upscaling (0 AMD FSR, 2 NVIDIA DLSS) and its 3D resolution scale (percent), read at most once a
    // second; 99 and 0 when they can't be read
    private long gameUpAt;
    private uint gameUpType = 99u, gameUpScale;
    internal (uint Type, uint Scale) GameUpscaling()
    {
        var now = Environment.TickCount64;
        if (now - gameUpAt < 1000 && gameUpAt != 0) return (gameUpType, gameUpScale);
        gameUpAt = now;
        gameUpType = 99u; gameUpScale = 0u;
        try
        {
            var gs = GameSettings;
            if (gs != null)
            {
                if (gs.TryGet(Dalamud.Game.Config.SystemConfigOption.GraphicsRezoUpscaleType, out uint u)) gameUpType = u;
                if (gs.TryGet(Dalamud.Game.Config.SystemConfigOption.GraphicsRezoScale, out uint sc)) gameUpScale = sc;
            }
        }
        catch { /* not readable: nothing said */ }
        return (gameUpType, gameUpScale);
    }
    // (1.207.4) the game's 3D resolution scale set from FSR's size list (the same setting as the game's own slider)
    internal void SetGameRenderScale(uint percent)
    {
        try
        {
            GameSettings?.Set(Dalamud.Game.Config.SystemConfigOption.GraphicsRezoScale, Math.Clamp(percent, 50u, 100u));
            gameUpAt = 0;
            Log.Information($"Lightwarden: FSR: the game's 3D resolution scale set to {percent} %.");
        }
        catch (Exception e) { Log.Warning(e, "Lightwarden: FSR: the game's 3D resolution scale couldn't be set"); }
    }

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

    // (1.207.4) the page's first row: which upscaler Lightwarden works with. "NVIDIA DLSS" is the DLSS controls' box (DlssControls),
    // "AMD FSR" Lightwarden's FSR (FsrOn); the game's own setting has to match, which the line below the row says when it doesn't
    private static readonly string[] UpscalerNames = { "The game's own", "NVIDIA DLSS", "AMD FSR" };

    private static bool DrawUpscaling(Plugin p, Configuration c)
    {
        var changed = false;
        Help("The game draws a smaller picture and the upscaler makes the full one from it. Pick the upscaler here, and the same one "
            + "in the game (System Configuration > Graphics Settings > Graphics Upscaling).");
        var up = c.FsrOn ? 2 : c.DlssControls ? 1 : 0;
        ImGui.SetNextItemWidth(220f);
        if (Ui.Combo("Upscaler##ups", ref up, UpscalerNames, UpscalerNames.Length))
        {
            c.DlssControls = up == 1;
            c.FsrOn = up == 2;
            if (up != 0) c.FollowSceneSize = true;   // (as the Simple page's render size: below 100 % the passes must follow it)
            changed = true;
        }
        if (ImGui.IsItemHovered())
            Ui.Tip("NVIDIA DLSS: its model and render size (RTX cards). AMD FSR: AMD's newer FSR in place of the game's (any card). "
                + "The game's own: left alone.");
        var need = GameUpscalerNote(p, c, up);
        if (need.Length > 0) WarnText(need);
        if (up == 1) changed |= DrawDlssControls(p, c);
        else if (up == 2) changed |= DrawFsrControls(p, c);
        ImGui.Separator();
        ImGui.BeginDisabled(p.AddonMinorNow < SceneSizeAddonMinor);
        changed |= Ui.Checkbox("Follow the game's render size##upscaling", ref c.FollowSceneSize);
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            Ui.Tip("Lightwarden's passes work at the size the game renders at, so they line up with the picture. Keep it on with any "
                + "upscaler below 100 %.\nCost: none (less at a smaller size).");
        ImGui.TextWrapped("Now: " + SceneSizeText(p) + ".");
        ImGui.BeginDisabled(p.AddonMinorNow < 236);
        changed |= Ui.Checkbox("Steady small lights in the distance##upscaling", ref c.SteadyLights);
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            Ui.Tip("Stops tiny far lamps blinking under upscaling. A lamp's light may trail while turning.\nCost: one full-screen pass "
                + "and about 120 MB.");
        if (c.SteadyLights)
        {
            ImGui.SetNextItemWidth(220f);
            changed |= Ui.SliderFloat("Strength##steadylights", ref c.SteadyLightsStrength, 0f, 1f, "%.2f");
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                Ui.Tip("How much of the blinking is taken out.\nCost: none.");
            ImGui.SetNextItemWidth(220f);
            changed |= Ui.SliderFloat("From how far (m)##steadylights", ref c.SteadyLightsFrom, 5f, 200f, "%.0f");
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                Ui.Tip("Nothing nearer is touched, so sparkle and glints near you keep their twinkle.\nCost: none.");
        }
        ImGui.EndDisabled();
        ImGui.BeginDisabled(p.AddonMinorNow < 238);
        changed |= Ui.Checkbox("Longer GI and AO history at a smaller size##upscaling", ref c.LongerHistory);
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            Ui.Tip("Below 100 %, the GI and AO average over more frames to hide the extra noise. They react to light changes more "
                + "slowly.\nCost: none.");
        if (c.LongerHistory)
        {
            ImGui.SetNextItemWidth(220f);
            changed |= Ui.SliderFloat("Strength##longerhistory", ref c.LongerHistoryStrength, 0f, 1f, "%.2f");
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                Ui.Tip("How much longer.\nCost: none.");
            ImGui.TextWrapped("Now: " + LongerHistoryText(p) + ".");
        }
        ImGui.EndDisabled();
        changed |= DrawDepthNoJitter(p, c);   // (plugin 1.184, add-on 1.172)
        return changed;
    }

    // (1.207.4) what to set in the game for the upscaler picked, in a line; empty when it matches. FSR: also when the game's
    // upscaling is right but its FSR passes aren't seen for three seconds in play (its anti-aliasing isn't TSCMAA + Camera Jitter)
    private static long fsrNotSeenSince;
    private static string GameUpscalerNote(Plugin p, Configuration c, int up)
    {
        if (up == 0) return "";
        var (type, _) = p.GameUpscaling();
        if (type == 99u) return "";
        if (up == 1 && type != 2u)
            return "Set the game's Graphics Upscaling to NVIDIA DLSS too (System Configuration > Graphics Settings).";
        if (up != 2) return "";
        if (type != 0u)
            return "Set the game's Graphics Upscaling to AMD FSR too, with Anti-aliasing at TSCMAA + Camera Jitter "
                + "(System Configuration > Graphics Settings).";
        var fs = p.atmos.TryReadCamera(out var rd) ? rd.FsrStatus : 0u;
        var now = Environment.TickCount64;
        if ((fs & 16u) == 0u || (fs & (3u << 16)) != 0u || p.state is not ("Gameplay" or "Cutscene" or "GPose")) { fsrNotSeenSince = 0; return ""; }
        if (fsrNotSeenSince == 0) fsrNotSeenSince = now;
        return now - fsrNotSeenSince < 3000 ? ""
            : "The game's own FSR isn't running. Set Anti-aliasing to TSCMAA + Camera Jitter (System Configuration > Graphics Settings).";
    }

    // (1.207.4, the FSR plan's stage 3) the FSR controls: the render size (the game's own 3D resolution scale, which FSR's modes are
    // named sizes of; the game's slider goes from 50 to 100), the sharpness and what runs, with its cost
    // ((1.207.4, his test of 67 %, 100 % and 99 %) no 100 %: there the game turns its own FSR off, so Lightwarden's has nothing to step
    // in for and the picture is the game's TSCMAA alone (the log showed no FSR frames at 100 %); Native AA is 99 %)
    private static readonly string[] FsrSizeNames = { "Native AA (99 %)", "Quality (67 %)", "Balanced (59 %)", "Performance (50 %)" };
    private static readonly uint[] FsrSizeValues = { 99u, 67u, 59u, 50u };
    private static float fsrMsShown = -1f;

    private static bool DrawFsrControls(Plugin p, Configuration c)
    {
        var changed = false;
        if (p.AddonMinorNow < FsrAddon)
        {
            ImGui.TextDisabled($"Needs the ReShade add-on 1.208.0 (this one is {AddonVer(p.AddonMinorNow)}).");
            return false;
        }
        var (_, scale) = p.GameUpscaling();
        var at = Array.IndexOf(FsrSizeValues, scale);
        var preview = scale == 0u ? "Unknown" : at >= 0 ? FsrSizeNames[at] : $"Custom ({scale} %)";
        ImGui.SetNextItemWidth(220f);
        if (Ui.BeginCombo("Render size##fsr", preview))
        {
            for (var i = 0; i < FsrSizeValues.Length; i++)
                if (ImGui.Selectable(FsrSizeNames[i] + "##fsrsize", i == at)) p.SetGameRenderScale(FsrSizeValues[i]);
            ImGui.EndCombo();
        }
        if (ImGui.IsItemHovered())
            Ui.Tip("The size the game renders at; FSR makes the full picture from it. This is the game's own 3D Resolution Scaling. "
                + "At 100 % the game turns FSR off, so Native AA is 99 %.\nCost: smaller is faster and softer.");
        ImGui.SetNextItemWidth(220f);
        changed |= Ui.SliderFloat("Sharpness##fsr", ref c.FsrSharpness, 0f, 1f, "%.2f");
        if (ImGui.IsItemHovered()) Ui.Tip("FSR's own sharpening. 0 is none.\nCost: none you'd see.");
        ImGui.TextWrapped("Now: " + FsrText(p) + ".");
        return changed;
    }

    /// <summary>Lightwarden's FSR in words, from the add-on's status (camera 764), with its GPU time.</summary>
    internal static string FsrText(Plugin p)
    {
        if (!p.atmos.TryReadCamera(out var rd)) return "the add-on isn't answering yet";
        var fs = rd.FsrStatus;
        if ((fs & 64u) != 0) return "AMD's files aren't there. Copy the Lightwarden-FSR folder from the release's zip into the game folder";
        if ((fs & 32u) != 0) return "it couldn't start (ReShade.log says why, under \"FSR\")";
        if ((fs & (1u << 18)) != 0) return "a frame failed, so the game's own FSR runs (ReShade.log says why, under \"FSR:\")";
        var ver = (fs >> 8) & 0xFFu;
        var name = ver != 0 ? $"FSR {ver / 10}.{ver % 10}" : "FSR";
        if ((fs & (1u << 16)) == 0) { fsrMsShown = -1f; return (fs & 16u) != 0 ? name + " ready, waiting for the game's AMD FSR" : "starting"; }
        var ms = ((fs >> 21) & 0x7FFu) / 100f;
        fsrMsShown = fsrMsShown < 0f ? ms : fsrMsShown + (ms - fsrMsShown) * 0.05f;
        return name + " running, " + fsrMsShown.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
            + " ms a frame (the game's TSCMAA and FSR 1 are skipped in its place)";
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
        "The game's own", "DLAA (100 %)", "Ultra Quality (77 %)", "Quality (67 %)", "Balanced (58 %)", "Performance (50 %)",
        "Ultra Performance (33 %)", "Custom",
    };
    // ((1.176) Ultra Quality; (1.207.3) Ultra Performance, which the add-on has named to DLSS as its own mode since 1.163; "Custom"
    // comes after the last)
    private static readonly int[] DlssSizeValues = { 0, 100, 77, 67, 58, 50, 33 };

    /// <summary>The camera region's word for the add-on: bit 0 the box, 8-15 the preset, 16-23 the size's percent.</summary>
    internal static uint DlssCtlWord(Configuration c, uint addonMinor)
    {
        if (addonMinor < DlssCtlAddonMinor || !c.DlssControls) return 0u;
        var preset = c.DlssPreset is >= 0 and <= 31 ? (uint)c.DlssPreset : 0u;
        var size = c.DlssSize is >= 33 and <= 100 ? (uint)c.DlssSize : 0u;
        return 1u | (preset << 8) | (size << 16);
    }

    // ((1.207.4) shown when the page's Upscaler is NVIDIA DLSS, which is the old "DLSS controls" box: no box, title or help of its own)
    private static bool DrawDlssControls(Plugin p, Configuration c)
    {
        var changed = false;
        if (p.AddonMinorNow < DlssCtlAddonMinor)
        {
            ImGui.TextDisabled($"Needs the ReShade add-on 1.163 (this one is {AddonVer(p.AddonMinorNow)}).");
            return false;
        }
        if (c.DlssControls)
        {
            var pi = Math.Max(0, Array.IndexOf(DlssPresetValues, c.DlssPreset));
            ImGui.SetNextItemWidth(360f);
            if (Ui.Combo("Model##dlssctl", ref pi, DlssPresetNames, DlssPresetNames.Length)) { c.DlssPreset = DlssPresetValues[pi]; changed = true; }
            if (ImGui.IsItemHovered())
                Ui.Tip("Which DLSS model makes the picture. K is DLSS's usual pick. M and L are newer: sharper and steadier, for RTX 40 "
                    + "cards and up. Changes about two seconds after you pick (a short hitch).\nCost: M and L take more GPU time (L the most).");
            var customAt = DlssSizeValues.Length;   // "Custom" ((1.207.3) from the list's length, not a fixed 6)
            var si = c.DlssSizeCustom ? customAt : Math.Max(0, Array.IndexOf(DlssSizeValues, c.DlssSize));
            ImGui.SetNextItemWidth(220f);
            if (Ui.Combo("Render size##dlssctl", ref si, DlssSizeNames, DlssSizeNames.Length))
            {
                c.DlssSizeCustom = si == customAt;
                if (si < customAt) c.DlssSize = DlssSizeValues[si];
                else if (c.DlssSize < 33 || c.DlssSize > 100) c.DlssSize = 75;
                changed = true;
            }
            if (ImGui.IsItemHovered())
                Ui.Tip("The size the game renders at; DLSS makes the full picture from it. Counts from the next game start, or about a "
                    + "second after picking with the box below ticked. The game's dynamic resolution no longer moves it.\nCost: smaller is faster and softer.");
            if (c.DlssSizeCustom)
            {
                var v = Math.Clamp(c.DlssSize, 33, 100);
                ImGui.SetNextItemWidth(220f);
                if (Ui.SliderInt("Percent##dlssctl", ref v, 33, 100, "%d %%")) { c.DlssSize = Math.Clamp(v, 33, 100); changed = true; }
                if (ImGui.IsItemHovered())
                    Ui.Tip("Percent of the picture's width and height. 100 is DLAA, 67 Quality, 50 Performance, 33 Ultra Performance.\n"
                        + "Cost: as the render size above.");
            }
            // (1.182) the render size while playing (DlssLive.cs)
            changed |= Ui.Checkbox("Change the render size while playing##dlssctl", ref c.DlssSizeLive);
            if (ImGui.IsItemHovered())
                Ui.Tip("A new render size takes effect about a second after you pick it, with a short hitch.\nCost: none while nothing "
                    + "changes.");
        }
        // (1.182) a test: the camera's jitter made what DLSS is told (DlssLive.cs). ((1.207.4) in the public build only while it's on,
        // so it can be turned off)
        if (!PublicBuild || c.DlssJitterMatch)
        {
        changed |= Ui.Checkbox("Jitter matched to what DLSS is told (test)##dlssctl", ref c.DlssJitterMatch);
        if (ImGui.IsItemHovered())
            Ui.Tip("Test: makes the camera's jitter match what DLSS is told below 100 %. Look for a sharper, steadier picture, or "
                + "shimmer.\nCost: none.");
        ImGui.TextWrapped("Jitter now: " + p.DlssJitterText() + ".");
        }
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
            if (tripped) return "held off: a start with it never reached its first frames. Set Upscaler to the game's own and back to NVIDIA DLSS to try again";
            return inFile ? "asked for: on from the next game start" : "asked for: being written for the next game start";
        }
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        var s = "on for this start";
        if (!c.DlssControls) return s + ", but the Upscaler isn't NVIDIA DLSS now: nothing is changed from now on, and the next start is without it";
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
        Ui.Heading("Depth for ReShade's effects at a smaller render size");
        var old = p.AddonMinorNow < DepthNoJitterAddonMinor;
        ImGui.BeginDisabled(old);
        changed |= Ui.Checkbox("Depth without the camera's jitter##upscaling", ref c.DepthNoJitter);
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            Ui.Tip("Takes the camera's sub-pixel shake out of the depth ReShade's effects read, so the depth of field's edge holds "
                + "still. Below 100 % only; needs \"Follow the game's render size\".\nCost: next to none.");
        if (c.DepthNoJitter)
        {
            ImGui.SetNextItemWidth(220f);
            changed |= Ui.SliderFloat("How much##depthnojitter", ref c.DepthNoJitterAmount, -1.5f, 1.5f, "%.2f");
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                Ui.Tip("1: all of the shift is taken out (the right amount). 0: none. Below 0 it is put in the other way round, which "
                    + "should look worse: only there to check the direction is right.\nCost: none.");
            c.DepthNoJitterAmount = float.IsFinite(c.DepthNoJitterAmount) ? Math.Clamp(c.DepthNoJitterAmount, -1.5f, 1.5f) : 1f;
            // (plugin 1.185, add-on 1.173) its edges follow the picture
            var oldFollow = p.AddonMinorNow < DepthFollowAddonMinor;
            ImGui.BeginDisabled(oldFollow);
            changed |= Ui.Checkbox("Depth edges follow the picture##upscaling", ref c.DepthFollowPicture);
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                Ui.Tip("Steadies depth edges below 100 %: where near and far meet, each pixel takes the depth whose colour it matches, "
                    + "so the depth of field's edge stops flickering.\nCost: small.");
            if (c.DepthFollowPicture)
            {
                ImGui.SetNextItemWidth(220f);
                changed |= Ui.SliderFloat("Least difference##depthfollow", ref c.DepthFollowMargin, 0.02f, 0.5f, "%.2f");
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
