// (plugin 1.118, add-on 1.117) The physical lens flare, stage 1 of 4: the Camera tab's "Lens flare: Physical / Manual" (Manual, the
// default, is the flare as it was), Physical's panel and status line, the sun's brightness (SunModel) and the add-on's fields (main
// block 2816-2859, written with PublishShadows: SharedBridge.Fp*). The add-on works the flare out from a real lens's prescription
// and the camera's aperture (flare_phys.hpp, flare_phys_lens.hpp, Lightwarden-FlarePhys.hlsl). Off by default; the compare and the
// outlines are not saved. Stages 2 and 3 (other light sources, the lens's dirt) get their rows under "Sources" and "Dirtiness".
// (plugin 1.119, add-on 1.118) Stage 2: the sun just off the screen (the game's collision ray from the camera toward the sun, a few
// times a second, timed and capped: UpdateFlareSunRay), the sun's direction sent again through the DoF bridge (Plugin.cs Publish), the
// sun and the brightest lamps, the veiling glare; the anamorphic's streak comes from its own lens (no slider). Each off by default.
// (plugin 1.207) Stage 3's "Dirtiness" slider is a switch, "Flare lights the lens dirt": how much dirt is the Lens effect's "Lens dirt"
// alone (Lightwarden_Lens.fx 1.7.0), the one place for it (two sliders for one thing, one of which did nothing, confused). Its value
// still goes to the add-on as before: Lens 1.7.0 reads it only as on or off; an older Lens (1.5-1.6.2) still takes it as the amount,
// so ticking it sets the Default's 0.05 and a value someone had stays.
using System;
using System.Globalization;
using Dalamud.Bindings.ImGui;

namespace Lightwarden;

internal static class FlarePhys
{
    public const uint AddonMinor = 217;   // the add-on that knows it (1.117)
    public const uint AddonMinor2 = 218;  // (plugin 1.119) ... and its stage 2 (1.118)
    public const uint AddonMinor3 = 219;  // (plugin 1.120) ... and its stage 3 (1.119: the dirt joined to the flare)
    public const uint AddonMinor4 = 221;  // (plugin 1.122) ... the moon as a source (1.121)
    public const uint AddonMinor5 = 222;  // (plugin 1.123) ... the physical sun's disc (1.122)
    public const uint AddonMinor6 = 223;  // (plugin 1.124) ... the sun placed by the game's own frame (1.123)
    /// <summary>(plugin 1.119) The ray toward the sun: every RayEvery seconds; a ray that took longer than RaySlowMs spaces the next ones out
    /// (RayBackoff seconds per ms, at most RayEveryMax); its result eased over RayEase seconds; RayReach metres (the game streams its
    /// collision about 120 m round the camera).</summary>
    public const double RayEvery = 0.1, RayEveryMax = 2.0, RayBackoff = 0.2;
    public const float RaySlowMs = 0.5f, RayEase = 0.15f, RayReach = 300f;
    // the add-on's lenses (flare_phys_lens.hpp kLens, in its order), and the patents they come from
    public static readonly string[] Lenses =
    {
        "Vintage double-Gauss (Tronnier, 1954)", "Fast fifty, 1980s (Nikkor 50 mm f/1.4)", "Modern prime (Nikkor 58 mm f/1.4G)",
        "Anamorphic, 2x (Cooke)",
    };
    public static readonly string[] LensNotes =
    {
        "A. W. Tronnier's double-Gauss, US patent 2,673,491 (1954), f/2: six elements, four groups, the era of single coatings.",
        "K. Wakamiya's Nikkor 50 mm f/1.4, US patent 4,448,497 (1984): seven elements, a classic fast fifty.",
        "H. Sato's AF-S Nikkor 58 mm f/1.4G, Japanese patent application 2013-019993: nine elements, a modern multi-coated prime.",
        "I. A. Neil's Cooke anamorphic, US patent application 2016/0170186: about 2x squeeze, f/2.4, cylinders front and middle.\n"
            + "Its oval ghosts, its horizontal streak (the ghosts its cylinders focus to lines, drawn wider by the squeeze) and its\n"
            + "stretched starburst all come from the lens itself.",
    };
    public static readonly string[] Sources = { "none", "the game's (cutscene)", "the camera's", "Lightwarden DoF's", "Camera f-number below",
        "the autofocus director's, as the DoF uses it" };

    /// <summary>The one constant to tune once he has looked in game: the sun's modelled brightness is multiplied by it.</summary>
    public const float SunTune = 1f;

    /// <summary>The sun's brightness over the frame's average light, and its colour (red and blue over green), from its elevation
    /// above the horizon (degrees) and the weather's cloud cover (0..1). The air it shines through by air mass (Kasten and Young 1989)
    /// and wavelength (Rayleigh's 0.008735 lambda^-4.08 and an aerosol of Angstrom turbidity 0.05, exponent 1.3); the scene it is
    /// set against, lit by it and the sky (its direct light on level ground, a sky light of 12 % of the sun's at sin^0.7 of its height,
    /// a twilight floor); 2.57e5 = pi / (0.18 x the sun's 6.8e-5 sr): the clear sun overhead against an 18 % grey scene. Clouds in
    /// front of it: (1 - cover)^2. Below the horizon: none.</summary>
    public static (float Ratio, float R, float B) SunModel(float elevationDeg, float cover)
    {
        if (!float.IsFinite(elevationDeg) || elevationDeg <= -0.5f) return (0f, 1f, 1f);
        var h = Math.Max(elevationDeg, 0f);
        var sinh = MathF.Sin(h * MathF.PI / 180f);
        var m = 1f / (sinh + 0.50572f * MathF.Pow(h + 6.07995f, -1.6364f));
        static float Tau(float um) => 0.008735f * MathF.Pow(um, -4.08f) + 0.05f * MathF.Pow(um, -1.3f);
        float T(float um) => MathF.Exp(-m * Tau(um));
        var tg = T(0.55f);
        var scene = tg * sinh + 0.12f * MathF.Pow(sinh, 0.7f) + 0.004f;
        var clear = 2.57e5f * tg / scene;
        var c = float.IsFinite(cover) ? Math.Clamp(cover, 0f, 1f) : 0f;
        var fade = Math.Clamp((elevationDeg + 0.5f) / 1.5f, 0f, 1f);
        var ratio = clear * (1f - c) * (1f - c) * fade * SunTune;
        return (float.IsFinite(ratio) ? ratio : 0f, tg > 0f ? T(0.61f) / tg : 1f, tg > 0f ? T(0.465f) / tg : 1f);
    }

    /// <summary>The add-on's "why not" (status bits 16-19) in words; null when it ran.</summary>
    public static string? WhyNot(uint why) => why switch
    {
        0 => null,
        1 => "off",
        2 => "in play: on only in cutscenes and GPose",
        3 => "its shaders or buffers failed (see ReShade.log and Lightwarden-FlarePhys-errors.txt)",
        4 => "no glare pass this frame (the line above says why)",
        5 => "the sun isn't in front of the camera or near the frame (behind, below the horizon, or past the reach)",
        6 => "the modelled sun is 0 (below the horizon, or full cloud)",
        _ => "not running",
    };
}

public sealed partial class Plugin
{
    internal bool flarePhysCompare, flarePhysOutlines;   // not saved
    private float fpCover = -1f, fpElev = float.NaN;
    private (float Ratio, float R, float B) fpSun = (0f, 1f, 1f);
    private DateTime fpLast = DateTime.MinValue;
    // (plugin 1.119) the sun was read this framework update (Plugin.cs sends its direction through the DoF bridge only then)
    private bool sunReadThisUpdate;
    // (plugin 1.119, his question) our volumetric clouds drawn: they shade the sun (the add-on reads them), the weather's cover left out
    internal bool fpCloudsShade;
    private DateTime fpCloudsSeen = DateTime.MinValue;
    private float fpCloudsMix;
    // (plugin 1.119) the ray toward the sun: its eased visible share, the last answer, when, its cost
    private float fpRayVis = 1f;
    private bool fpRayBlocked, fpRayBroken, fpRayHave;
    private DateTime fpRayLast = DateTime.MinValue, fpRayStepLast = DateTime.MinValue;
    private double fpRayEvery = FlarePhys.RayEvery;
    private float fpRayMs = -1f, fpRayMsMax;
    private long fpRayCount;
    private readonly System.Diagnostics.Stopwatch fpRayClock = new();

    private bool FlarePhysOn => LwOn && config.LensFlare && config.LensFlareMode == 1 && AddonMinorNow >= FlarePhys.AddonMinor;
    private bool FlarePhys2 => FlarePhysOn && AddonMinorNow >= FlarePhys.AddonMinor2;

    /// <summary>(plugin 1.119) The game's collision ray from the camera toward the visible sun (BGCollisionModule.RaycastMaterialFilter, as
    /// the lens's rain uses it overhead), every RayEvery seconds while the off-screen sun is on and the sun is up and in front; timed (a
    /// slow ray spaces the next ones out); the answer eased so the flare doesn't pop. It misses characters, leaves, clouds and anything
    /// past the collision the game has loaded round the camera.</summary>
    private unsafe void UpdateFlareSunRay()
    {
        var now = DateTime.UtcNow;
        var dt = fpRayStepLast == DateTime.MinValue ? 1f : (float)Math.Clamp((now - fpRayStepLast).TotalSeconds, 0.0, 1.0);
        fpRayStepLast = now;
        var s = sun.SkySun;
        var want = FlarePhys2 && config.FlarePhysOffscreen && !fpRayBroken && haveSnapshot && s != System.Numerics.Vector3.Zero && s.Y > -0.01f
                   && sun.SkyView.Z > 0f && state != "Not logged in" && state != "Loading";
        if (want && (now - fpRayLast).TotalSeconds >= fpRayEvery)
        {
            fpRayLast = now;
            try
            {
                if (FFXIVClientStructs.FFXIV.Common.Component.BGCollision.BGCollisionModule.Addresses.RaycastMaterialFilter.Value == 0) { fpRayBroken = true; }
                else
                {
                    var fw = FFXIVClientStructs.FFXIV.Client.System.Framework.Framework.Instance();
                    var o = current.CameraOrigin;
                    if (fw != null && fw->BGCollisionModule != null && float.IsFinite(o.X) && float.IsFinite(o.Y) && float.IsFinite(o.Z))
                    {
                        fpRayClock.Restart();
                        var hit = FFXIVClientStructs.FFXIV.Common.Component.BGCollision.BGCollisionModule.RaycastMaterialFilter(o, s, out var h, FlarePhys.RayReach);
                        fpRayClock.Stop();
                        fpRayBlocked = hit && float.IsFinite(h.Point.X);
                        fpRayMs = (float)fpRayClock.Elapsed.TotalMilliseconds;
                        fpRayMsMax = Math.Max(fpRayMsMax * 0.999f, fpRayMs);
                        fpRayCount++;
                        // (a slow ray: the next ones spaced out, so the ray never costs more than about RaySlowMs every RayEvery)
                        fpRayEvery = fpRayMs > FlarePhys.RaySlowMs ? Math.Min(fpRayMs * FlarePhys.RayBackoff, FlarePhys.RayEveryMax) : FlarePhys.RayEvery;
                        if (!fpRayHave) fpRayVis = fpRayBlocked ? 0f : 1f;   // (the first answer taken as it is)
                        fpRayHave = true;
                    }
                }
            }
            catch (Exception e)
            {
                fpRayBroken = true;
                Log.Warning(e, "Lightwarden: the collision ray toward the sun failed; the physical flare's off-screen sun uses the screen alone.");
            }
        }
        // ((review) an answer lasts as long as a slow ray spaces the next one out: no swinging between the ray and the taps)
        if (!want || (now - fpRayLast).TotalSeconds > Math.Max(1.0, fpRayEvery * 1.5)) { fpRayHave = false; return; }
        fpRayVis += ((fpRayBlocked ? 0f : 1f) - fpRayVis) * (1f - MathF.Exp(-dt / FlarePhys.RayEase));
    }

    /// <summary>Each framework update, before PublishShadows: the sun's brightness (the visible sun's elevation, the weather's cover eased
    /// over about 20 s) and the add-on's fields.</summary>
    private void FlarePhysToBridge()
    {
        if (bridge == null) return;
        var on = FlarePhysOn;
        if (on)
        {
            var now = DateTime.UtcNow;
            var dt = fpLast == DateTime.MinValue ? 1000.0 : Math.Clamp((now - fpLast).TotalSeconds, 0.0, 1000.0);
            fpLast = now;
            var target = ovReadOk && Overcast.WeatherOn(ovWeather) ? Overcast.WeatherCoverFor(ovWeather, config.OvercastCoverOf) : 0f;
            fpCover = fpCover < 0f || dt > 30.0 ? target : fpCover + (target - fpCover) * (1f - MathF.Exp(-(float)dt / 20f));
            var s = sun.SkySun;
            fpElev = s != System.Numerics.Vector3.Zero ? MathF.Asin(Math.Clamp(s.Y, -1f, 1f)) * 180f / MathF.PI : float.NaN;
            // ((plugin 1.119) with add-on 1.118 the add-on places the sun by its direction, off the screen too: its brightness whenever it
            // is up; an older add-on keeps 1.118's rule, the sun on the screen)
            // ((plugin 1.119, his question) with our volumetric clouds drawn, they shade the sun themselves (the add-on reads their light-through
            // at the sun): the weather's cover is then left out of the model, else it would count twice)
            // ((review) held 3 s past the last frame they were drawn, so a skipped frame doesn't flip it; the cover eased in and out over
            // about 1.5 s; with "Our clouds dim the sun" below full, the weather's cover keeps the rest)
            var clOn = AddonMinorNow >= FlarePhys.AddonMinor2 && config.FlarePhysClouds && config.FlarePhysCloudsStrength > 0f;
            if (clOn && atmos.TryReadClouds(out var fpCl) && (fpCl.Status & 4u) != 0) fpCloudsSeen = now;
            fpCloudsShade = clOn && (now - fpCloudsSeen).TotalSeconds < 3.0;
            fpCloudsMix += ((fpCloudsShade ? 1f : 0f) - fpCloudsMix) * (dt > 30.0 ? 1f : 1f - MathF.Exp(-(float)dt / 1.5f));
            var coverUsed = Math.Max(fpCover, 0f) * (1f - fpCloudsMix * Math.Clamp(config.FlarePhysCloudsStrength, 0f, 1f));
            fpSun = sun.SunInFront || (AddonMinorNow >= FlarePhys.AddonMinor2 && sun.SkyView.Z > 0f) ? FlarePhys.SunModel(fpElev, coverUsed) : (0f, 1f, 1f);
        }
        UpdateFlareSunRay();
        var two = on && AddonMinorNow >= FlarePhys.AddonMinor2;
        bridge.FpFlags = !on ? 0u : 1u | (config.FlarePhysCineOnly ? 2u : 0u) | (flarePhysOutlines ? 4u : 0u) | (flarePhysCompare ? 8u : 0u)
            | (uint)Math.Clamp(config.FlarePhysLens, 0, Math.Min(FlarePhys.Lenses.Length - 1, 15)) << 8 | (uint)Math.Clamp(config.FlarePhysBlades, 0, 16) << 16
            | (two && config.FlarePhysSources == 1 ? 16u : 0u) | (two && config.FlarePhysVeil ? 32u : 0u)
            | (two && config.FlarePhysOffscreen ? 64u : 0u) | (two && config.FlarePhysOffscreen && fpRayHave ? 128u : 0u)
            | (two && fpCloudsShade ? 1u << 12 | (uint)Math.Clamp(MathF.Round(config.FlarePhysCloudsStrength * 7f), 0f, 7f) << 13 : 0u)
            | (on && AddonMinorNow >= FlarePhys.AddonMinor4 && config.FlarePhysMoon ? (uint)Math.Clamp(MathF.Round(config.FlarePhysMoonStrength * 7f), 1f, 14f) << 28 : 0u)
            | (uint)Math.Clamp(config.FlarePhysMaxLamps, 1, 8) << 24;
        static uint Q(float v, float scale) => float.IsFinite(v) ? (uint)Math.Clamp(MathF.Round(v * scale), 0f, 255f) : 0u;
        bridge.FpMore = !two ? 0u : Q(config.FlarePhysLampStrength, 64f) | Q(config.FlarePhysVeilStrength, 64f) << 8
            | Q(fpRayVis, 255f) << 16 | Q(config.FlarePhysReach, 100f) << 24;
        bridge.FpStrength = config.FlarePhysStrength;
        bridge.FpGameplay = config.FlarePhysGameplay;
        bridge.FpDirt = on && AddonMinorNow >= FlarePhys.AddonMinor3 ? config.FlarePhysDirt : 0f;   // (plugin 1.120)
        bridge.FpSunDisc = on && AddonMinorNow >= FlarePhys.AddonMinor5 && config.FlarePhysSunDisc
            ? Math.Clamp(config.FlarePhysSunDiscStrength, 0.01f, 1f) : 0f;   // (plugin 1.123)
        bridge.FpCoat = config.FlarePhysCoating;
        bridge.FpFNumber = config.FlarePhysFNumber;
        bridge.FpSun = on ? fpSun.Ratio : 0f;
        bridge.FpSunR = fpSun.R;
        bridge.FpSunB = fpSun.B;
    }

    /// <summary>The Camera tab's choice, right under "Lightwarden lens flare".</summary>
    private static bool DrawFlarePhysChoice(Plugin p, Configuration c)
    {
        var changed = false;
        var known = p.AddonMinorNow >= FlarePhys.AddonMinor;
        ImGui.TextUnformatted("Lens flare:");
        ImGui.SameLine();
        ImGui.BeginDisabled(!known);
        if (ImGui.RadioButton("Physical##lensmode", c.LensFlareMode == 1)) { c.LensFlareMode = 1; changed = true; }
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            Ui.Tip("A lens flare worked out from a real lens and the camera's aperture: ghosts and a starburst, from the sun.\n" + "Cost: about 0.05-0.15 ms (estimated)." + (known ? "" : $"\nNeeds add-on 1.117 (this one is 1.{p.AddonMinorNow % 100:00})."));
        ImGui.EndDisabled();
        ImGui.SameLine();
        if (ImGui.RadioButton("Manual##lensmode", c.LensFlareMode != 1)) { c.LensFlareMode = 0; changed = true; }
        if (ImGui.IsItemHovered()) Ui.Tip("The flare as it has been: soft tinted copies of every bright light, with its own sliders (the default).");
        return changed;
    }

    /// <summary>True when Physical's panel replaces the manual flare's sliders.</summary>
    private static bool FlarePhysShown(Plugin p, Configuration c) => c.LensFlareMode == 1 && p.AddonMinorNow >= FlarePhys.AddonMinor;

    private static bool DrawFlarePhysPanel(Plugin p, Configuration c)
    {
        var changed = false;
        ImGui.Spacing();
        ImGui.TextUnformatted("Physical flare");
        ImGui.PushTextWrapPos(0f);
        ImGui.TextDisabled(FlarePhysStatusText(p, c));
        ImGui.PopTextWrapPos();
        var lens = Math.Clamp(c.FlarePhysLens, 0, FlarePhys.Lenses.Length - 1);
        if (ImGui.Combo("Lens##fphys", ref lens, FlarePhys.Lenses, FlarePhys.Lenses.Length)) { c.FlarePhysLens = lens; changed = true; }
        if (ImGui.IsItemHovered()) Ui.Tip(FlarePhys.LensNotes[lens] + "\nIts ghosts are worked out once when you pick it (a moment's work).");
        changed |= ImGui.SliderFloat("Coating / age##fphys", ref c.FlarePhysCoating, 0f, 1f, "%.2f");
        if (ImGui.IsItemHovered()) Ui.Tip("0: a modern multi-coated lens, faint ghosts in muted colours. 1: an old single-coated one, bold\n"
            + "ghosts in strong colours (each surface's coating tuned to its own colour, as on old glass). Between: a blend.");
        changed |= ImGui.SliderFloat("Strength##fphys", ref c.FlarePhysStrength, 0f, 4f, "%.2f");
        if (ImGui.IsItemHovered()) Ui.Tip("1: as bright as the lens and the modelled sun make it. Cost: none (the flare's own cost above).");
        changed |= ImGui.SliderFloat("Gameplay strength##fphys", ref c.FlarePhysGameplay, 0f, 4f, "%.2f");   // ((plugin 1.119, his ask) to 4)
        if (ImGui.IsItemHovered()) Ui.Tip("x Strength outside cutscenes and GPose (in play), 0 to 4: below 1 it stays subtle there, above 1 stronger than in cutscenes.");
        changed |= ImGui.Checkbox("Only in cutscenes and GPose##fphys", ref c.FlarePhysCineOnly);
        if (ImGui.IsItemHovered()) Ui.Tip("None in play at all (then it costs nothing in play either).");
        ImGui.TextUnformatted("With the depth of field off:");
        changed |= ImGui.SliderFloat("Camera f-number##fphys", ref c.FlarePhysFNumber, 1f, 22f, "f/%.1f", ImGuiSliderFlags.Logarithmic);
        if (ImGui.IsItemHovered()) Ui.Tip("The aperture when nothing else sets one. Wide open the ghosts are soft discs; stopped down they're sharp polygons with "
            + "a longer starburst.");
        var blades = Math.Clamp(c.FlarePhysBlades, 0, 12);
        if (ImGui.SliderInt("Blades##fphys", ref blades, 0, 12, blades < 3 ? "round" : "%d")) { c.FlarePhysBlades = blades; changed = true; }
        if (ImGui.IsItemHovered()) Ui.Tip("The aperture's blades when the depth of field is off (with it on, Lightwarden_DoF.fx's blades,\n"
            + "rotation and rounding). An even count gives as many starburst spikes, an odd count twice as many. Round: no spikes.");
        changed |= DrawFlarePhysStage2(p, c);
        ImGui.Checkbox("Outline each ghost (debug view)##fphys", ref p.flarePhysOutlines);
        if (ImGui.IsItemHovered()) Ui.Tip("Each ghost's aperture outlined in magenta, the lamps' ghosts too. The sun's place: a green ring where the flare puts\n"
            + "it (the game's own place, this frame), a red ring at the plugin's (a frame late); one green ring: they agree. Not saved.");
        ImGui.SameLine();
        ImGui.Checkbox("Compare##fphys", ref p.flarePhysCompare);
        if (ImGui.IsItemHovered()) Ui.Tip("The left half of the screen without the flare. Not saved.");
        if (ImGui.SmallButton("Reset##fphys"))
        {
            c.FlarePhysLens = Defaults.FlarePhysLens; c.FlarePhysCoating = Defaults.FlarePhysCoating; c.FlarePhysStrength = Defaults.FlarePhysStrength;
            c.FlarePhysGameplay = Defaults.FlarePhysGameplay; c.FlarePhysCineOnly = Defaults.FlarePhysCineOnly;
            c.FlarePhysFNumber = Defaults.FlarePhysFNumber; c.FlarePhysBlades = Defaults.FlarePhysBlades;
            c.FlarePhysSources = Defaults.FlarePhysSources; c.FlarePhysMaxLamps = Defaults.FlarePhysMaxLamps;   // (plugin 1.119)
            c.FlarePhysLampStrength = Defaults.FlarePhysLampStrength; c.FlarePhysVeil = Defaults.FlarePhysVeil;
            c.FlarePhysClouds = Defaults.FlarePhysClouds; c.FlarePhysCloudsStrength = Defaults.FlarePhysCloudsStrength;   // (plugin 1.119)
            c.FlarePhysDirt = Defaults.FlarePhysDirt;   // (plugin 1.120)
            c.FlarePhysMoon = Defaults.FlarePhysMoon; c.FlarePhysMoonStrength = Defaults.FlarePhysMoonStrength;   // (plugin 1.122)
            c.FlarePhysSunDisc = Defaults.FlarePhysSunDisc; c.FlarePhysSunDiscStrength = Defaults.FlarePhysSunDiscStrength;   // (plugin 1.123)
            c.FlarePhysVeilStrength = Defaults.FlarePhysVeilStrength; c.FlarePhysOffscreen = Defaults.FlarePhysOffscreen;
            c.FlarePhysReach = Defaults.FlarePhysReach;
            changed = true;
        }
        return changed;   // ((plugin 1.207) the "Dirtiness: stage 3." note under it gone: it's the switch above)
    }

    /// <summary>(plugin 1.119) Stage 2's rows: the sources, the sun just off screen, the veiling glare (each off by default).</summary>
    private static bool DrawFlarePhysStage2(Plugin p, Configuration c)
    {
        var changed = false;
        var known = p.AddonMinorNow >= FlarePhys.AddonMinor2;
        var needs = known ? "" : $"\nNeeds the ReShade add-on 1.118 (this one is 1.{p.AddonMinorNow % 100:00}).";
        ImGui.BeginDisabled(!known);
        ImGui.TextUnformatted("Sources:");
        ImGui.SameLine();
        if (ImGui.RadioButton("Sun only##fphyssrc", c.FlarePhysSources != 1)) { c.FlarePhysSources = 0; changed = true; }
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Only the sun flares (the default)." + needs);
        ImGui.SameLine();
        if (ImGui.RadioButton("Sun and the brightest lamps##fphyssrc", c.FlarePhysSources == 1)) { c.FlarePhysSources = 1; changed = true; }
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            Ui.Tip("The few lamps that send the most light into the camera flare too, hidden by what stands in front of them.\n" + "Cost: about 0.02-0.08 ms for 4 lamps (estimated)." + needs);
        if (c.FlarePhysSources == 1)
        {
            var n = Math.Clamp(c.FlarePhysMaxLamps, 1, 8);
            if (ImGui.SliderInt("Most lamps##fphys", ref n, 1, 8)) { c.FlarePhysMaxLamps = n; changed = true; }
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                Ui.Tip("At most this many lamps flare at once (the brightest). Each adds its ghosts: about 0.01-0.02 ms each.");
            changed |= ImGui.SliderFloat("Lamps' strength##fphys", ref c.FlarePhysLampStrength, 0f, 4f, "%.2f");
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                Ui.Tip("1: as bright as the game's lamp data and the lens make them. Cost: none.");
        }
        changed |= ImGui.Checkbox("The sun just off screen (collision ray)##fphys", ref c.FlarePhysOffscreen);
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            Ui.Tip("The sun flares from just outside the frame too; the game's collision says whether it's hidden there.\n" + "Cost: a few microseconds of CPU ten times a second." + needs);
        if (c.FlarePhysOffscreen)
        {
            changed |= ImGui.SliderFloat("Off-screen reach##fphys", ref c.FlarePhysReach, 0.1f, 1.5f, "%.2f screen heights");
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                Ui.Tip("How far past the frame's edge the sun still flares, fading out on the way (without this option: 0.15).\n"
                    + "The lens's own barrel already cuts the ghosts of a sun far outside. Cost: none.");
        }
        changed |= ImGui.Checkbox("Veiling glare##fphys", ref c.FlarePhysVeil);
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            Ui.Tip("A faint even wash over the frame from the lens's inner reflections; more on old or poorly coated lenses.\n" + "Cost: next to nothing." + needs);
        if (c.FlarePhysVeil)
        {
            changed |= ImGui.SliderFloat("Veil strength##fphys", ref c.FlarePhysVeilStrength, 0f, 4f, "%.2f");
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("1: the share the lens model gives. Cost: none.");
        }
        // (plugin 1.119, his question at 07:49) our volumetric clouds over the sun
        changed |= ImGui.Checkbox("Our clouds dim the sun##fphys", ref c.FlarePhysClouds);
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            Ui.Tip("A cloud of ours in front of the sun dims its flare by as much light as gets through it.\n" + "Cost: next to nothing." + needs);
        if (c.FlarePhysClouds)
        {
            changed |= ImGui.SliderFloat("Clouds' strength##fphys", ref c.FlarePhysCloudsStrength, 0f, 1f, "%.2f");
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                Ui.Tip("1: the clouds dim the sun by all they hold back; lower: less (the weather's cover keeps the rest). Cost: none.");
        }
        // (plugin 1.122) the moon as a source at night
        ImGui.BeginDisabled(p.AddonMinorNow < FlarePhys.AddonMinor4);
        changed |= ImGui.Checkbox("The moon flares at night##fphys", ref c.FlarePhysMoon);
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            Ui.Tip("At night the moon flares in the sun's place, faintly, through the same lens.\n" + "Cost: as the sun's flare." + (p.AddonMinorNow < FlarePhys.AddonMinor4 ? "\nNeeds add-on 1.121." : ""));
        if (c.FlarePhysMoon)
        {
            changed |= ImGui.SliderFloat("Moon's strength##fphys", ref c.FlarePhysMoonStrength, 1f / 7f, 2f, "%.2f");
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("1: a first guess at a real moon's against the game's bright nights. Cost: none.");
        }
        ImGui.EndDisabled();
        // (plugin 1.123) stage 4: the physical sun's disc
        ImGui.BeginDisabled(p.AddonMinorNow < FlarePhys.AddonMinor5);
        changed |= ImGui.Checkbox("Physical sun##fphys", ref c.FlarePhysSunDisc);
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            Ui.Tip("Draws the sun's disc at its real brightness before the tonemap, so it clips to white (or your HDR peak).\n" + "Cost: well under 0.05 ms." + (p.AddonMinorNow < FlarePhys.AddonMinor5 ? "\nNeeds add-on 1.122." : ""));
        if (c.FlarePhysSunDisc)
        {
            changed |= ImGui.SliderFloat("Sun's brightness##fphys", ref c.FlarePhysSunDiscStrength, 0.01f, 1f, "%.2f", ImGuiSliderFlags.Logarithmic);
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                Ui.Tip("1: the real sun's brightness from the model. Lower for a sun that doesn't clip as hard in HDR. Cost: none.");
        }
        ImGui.EndDisabled();
        // (plugin 1.120) stage 3: the lens's dirt joined to the flare (Lightwarden_Lens.fx 1.5); (plugin 1.207) a switch: how much dirt
        // is the Lens effect's "Lens dirt"
        ImGui.BeginDisabled(p.AddonMinorNow < FlarePhys.AddonMinor3);
        var dirtLit = c.FlarePhysDirt > 0f;
        if (ImGui.Checkbox("Flare lights the lens dirt##fphys", ref dirtLit))
        {
            c.FlarePhysDirt = dirtLit ? 0.05f : 0f;
            changed = true;
        }
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            Ui.Tip("The lens dirt lit as a real front element: spots near the sun and under the ghosts glow. How much dirt: \"Lens dirt\" "
                + "in Lightwarden Lens (below, under Lens dirt). Needs Lightwarden_Lens.fx 1.5.\n" + "Cost: about 0.02 ms."
                + (p.AddonMinorNow < FlarePhys.AddonMinor3 ? "\nNeeds add-on 1.119." : ""));
        ImGui.EndDisabled();
        ImGui.EndDisabled();
        return changed;
    }

    private static string FlarePhysStatusText(Plugin p, Configuration c)
    {
        var inv = CultureInfo.InvariantCulture;
        var b = p.bridge;
        if (b == null || b.ShadowStatus == 0) return "Add-on not detected.";
        if (!p.FlarePhysOn) return "Off.";
        var st = b.FlarePhysStatus;
        var lensNo = (int)((st >> 24) & 0x0Fu);   // ((plugin 1.119) 4 bits; 28 our clouds counted)
        var lensName = lensNo < FlarePhys.Lenses.Length ? FlarePhys.Lenses[lensNo] : "?";
        var src = (int)((st >> 8) & 7u);
        var why = FlarePhys.WhyNot((st >> 16) & 15u);
        var vis = b.FlarePhysVisible;
        var parts = new System.Collections.Generic.List<string>
        {
            lensName,
            string.Format(inv, "f/{0:0.0} ({1})", b.FlarePhysFNumber, src < FlarePhys.Sources.Length ? FlarePhys.Sources[src] : "?"),
            string.Format(inv, "{0} ghosts", st & 0xFFu),
            vis >= 0f ? string.Format(inv, "the sun {0:0}% visible{1}", vis * 100f, (st & (1u << 12)) != 0 ? "" : " (no depth: taken as visible)") : "the sun's share not read yet",
            float.IsFinite(p.fpElev) ? string.Format(inv, "{0:0.#e0} x the average light ({1:0} deg up, {2})", p.fpSun.Ratio, p.fpElev,
                                         p.fpCloudsShade ? ((st & (1u << 28)) != 0 ? "through our clouds" : "our clouds, not read yet")
                                                         : string.Format(inv, "cover {0:0.00}", Math.Max(p.fpCover, 0f)))
                                     : "the sun's height unknown",
        };
        if (p.AddonMinorNow >= FlarePhys.AddonMinor2)   // (plugin 1.119) stage 2
        {
            var s2 = b.FlarePhysStatus2;
            if (c.FlarePhysOffscreen)
                parts.Add(!p.fpRayHave ? (p.fpRayBroken ? "the ray toward the sun failed (screen only)" : "the ray toward the sun: not cast (the sun down or behind)")
                    : string.Format(inv, "the ray toward the sun: {0}, checked {1:0.0} s ago ({2:0.000} ms){3}", p.fpRayBlocked ? "blocked" : "clear",
                        (DateTime.UtcNow - p.fpRayLast).TotalSeconds, Math.Max(p.fpRayMs, 0f), (s2 & (1u << 14)) != 0 ? ", in use" : ""));
            if (c.FlarePhysSources == 1)
                parts.Add(string.Format(inv, "lamps drawn {0} of {1} in view{2}{3}", s2 & 15u, (s2 >> 4) & 255u,
                    (s2 & (1u << 12)) != 0 ? "" : " (exposure not read: taken as 1)", (s2 & (1u << 13)) != 0 ? ", more than the list holds" : ""));
            if (c.FlarePhysVeil) parts.Add(string.Format(inv, "veil {0:0.0000} x the average light", (s2 >> 16) / 10000f));
            if ((s2 & (1u << 15)) == 0) parts.Add("the sun placed by the screen (no direction from the plugin)");
        }
        var ms = b.ProfMs(9);   // the lens flare's GPU time (lw_prof::kFlare)
        if (ms >= 0f) parts.Add(string.Format(inv, "{0:0.00} ms", ms));
        if ((st & (1u << 29)) != 0) parts.Add("the moon in the sun's place");   // (plugin 1.122)
        if (p.AddonMinorNow >= FlarePhys.AddonMinor6)   // (plugin 1.124) where the passes took the sun's place from
        {
            var which = (st & (1u << 29)) != 0 ? "the moon" : "the sun";
            if ((st & (1u << 30)) != 0) parts.Add(which + " placed by the game's frame");
            else if ((st & (1u << 31)) != 0) parts.Add("the game's " + (which == "the moon" ? "moon" : "sun") + " place too far from the plugin's (the plugin's used: " + Plugin.ReportThis + ")");
            else if ((st & (1u << 13)) != 0) parts.Add(which + " placed by the plugin (a frame late)");
        }
        if ((st & (1u << 11)) == 0) parts.Add("starburst being made");
        return (why == null ? "Active: " : "Not drawn (" + why + "): ") + string.Join("; ", parts) + ".";
    }

}
