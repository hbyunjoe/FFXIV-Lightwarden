using System;
using Dalamud.Bindings.ImGui;

namespace Lightwarden;

public sealed partial class Plugin
{
    public const uint SunBreaksAddonMinor = 248;
    public const uint CloudShadowsFollowAddonMinor = 250;
    public const uint GodRaysAddonMinor = 252;
    private float raysBreakNow, raysCloudNow;
    internal bool GodRaysAsked => LwOn && config.Clouds && config.CloudsShadows && config.Fog && config.GodRays && AddonMinorNow >= GodRaysAddonMinor;
    /// <summary>"Brighten the game's fog too", in the clouds' plain word (AtmosBridge.PublishCloudsX).</summary>
    internal uint GodRaysFogWord()
    {
        if (!GodRaysAsked || !config.GodRaysFog || AddonMinorNow < LookStackAddonMinor || !float.IsFinite(config.GodRaysFogStrength)) return 0u;
        var k = (uint)Math.Clamp(MathF.Round(config.GodRaysFogStrength * 255f), 0f, 255f);
        return k == 0u ? 0u : (1u << 24) | (k << 16) | (godRaysFogCompare ? 1u << 25 : 0u);
    }

    /// <summary>The fog's sunlight in a break and under a cloud, by the weather's cover (0 clear .. 1 overcast) and its share (0: no cloud layer to break: fog, dust, a blizzard).</summary>
    internal static (float Break, float Cloud) GodRaysLevels(float bright, float dark, float cover, float share)
    {
        var c = float.IsFinite(cover) ? Math.Clamp(cover, 0f, 1f) : 0f;
        var k = float.IsFinite(share) ? Math.Clamp(share, 0f, 1f) : 0f;
        var b = float.IsFinite(bright) ? Math.Clamp(bright, 1f, 6f) : 3f;
        var d = float.IsFinite(dark) ? Math.Clamp(dark, 0f, 1f) : 0.6f;
        return (1f + (b - 1f) * c * k, 1f - d * (1f - c) * k);
    }

    internal uint GodRaysWord()
    {
        raysBreakNow = raysCloudNow = 0f;
        if (!GodRaysAsked) return 0u;
        var share = raysShare.Started ? raysShare.Now : ovReadOk && ovWeather > 0 ? SunMoonShare(ovWeather) : 1f;
        if (share <= 0.01f) return 0u;
        var (b, c) = GodRaysLevels(config.GodRaysBright, config.GodRaysDark, ovCover, share);
        raysBreakNow = b; raysCloudNow = c;
        var bw = (uint)Math.Clamp(MathF.Round(b * 100f), 1f, 4095f);
        var cw = (uint)Math.Clamp(MathF.Round(c * 255f), 0f, 255f);
        return bw | (cw << 12) | (config.SunBreaksCompare ? 1u << 20 : 0u) | (1u << 21);
    }
    internal string GodRaysNowText() => string.Format(System.Globalization.CultureInfo.InvariantCulture, "x{0:0.00} in a break, x{1:0.00} under a cloud", raysBreakNow, raysCloudNow);

    private float sunBreaksShareNow = -1f;
    private long sunBreaksTick;
    /// <summary>The light in a break as sent, as a multiple of the weather's dimmed sun (0: nothing sent).</summary>
    internal float SunBreaksLightNow { get; private set; }
    /// <summary>The shadows' softness as sent, as shares of the weather's.</summary>
    internal float FollowBreakNow { get; private set; }
    internal float FollowCloudNow { get; private set; }

    internal bool SunBreaksAsked => LwOn && config.Clouds && config.CloudsShadows && config.SunBreaks && AddonMinorNow >= SunBreaksAddonMinor;
    internal bool CloudShadowsFollowAsked => LwOn && config.Clouds && config.CloudsShadows && config.CloudShadowsFollow && config.SoftShadows
                                             && AddonMinorNow >= CloudShadowsFollowAddonMinor;

    /// <summary>The clouds' flags bits for them (0: both off).</summary>
    internal uint SunBreaksBits()
    {
        var b = SunBreaksAsked;
        var f = CloudShadowsFollowAsked;
        return (b ? 1u << 19 : 0u) | ((b || f) && config.SunBreaksCompare ? 1u << 20 : 0u) | (f ? 1u << 21 : 0u);
    }

    /// <summary>What a break gets, as a multiple of the dimmed sun.</summary>
    internal static float SunBreaksLight(float slider, float weatherScale, float share)
    {
        var s = float.IsFinite(slider) ? Math.Clamp(slider, 0f, 1.5f) : 1f;
        var w = float.IsFinite(weatherScale) ? Math.Clamp(weatherScale, 1f / 16f, 1f) : 1f;
        var k = float.IsFinite(share) ? Math.Clamp(share, 0f, 1f) : 0f;
        return Math.Clamp(s / w * k, 0f, 15.9f);
    }

    /// <summary>The shadows' softness as shares of what the weather sends (sent).</summary>
    internal static (float Break, float Cloud) FollowShares(float size, float sent, float full, float amount)
    {
        if (!float.IsFinite(size) || !float.IsFinite(sent) || !(sent > 1e-4f) || !(size > 0f)) return (1f, 1f);
        var a = float.IsFinite(amount) ? Math.Clamp(amount, 0f, 1f) : 1f;
        var k = float.IsFinite(full) ? Math.Clamp(full, 1f, 17f) : 1f;
        var b = Math.Clamp(size / sent, 0f, 1f);
        var c = Math.Clamp(Math.Min(size * k, 10f) / sent, 1f, 13.4f);
        return (1f + (b - 1f) * a, 1f + (c - 1f) * a);
    }

    /// <summary>The upper bits of the shadows' steps word (0: both off).</summary>
    internal uint SunBreaksWord()
    {
        var bOn = SunBreaksAsked;
        var fOn = CloudShadowsFollowAsked;
        FollowBreakNow = FollowCloudNow = 0f;
        if (!bOn) { sunBreaksShareNow = -1f; SunBreaksLightNow = 0f; }
        if (!bOn && !fOn && !GodRaysAsked) return 0u;
        var edge = float.IsFinite(config.SunBreaksEdge) ? Math.Clamp(config.SunBreaksEdge, 0f, 1f) : 0.5f;
        var word = AddonMinorNow >= CloudShadowsFollowAddonMinor ? (uint)MathF.Round(edge * 15f) << 16 : (uint)MathF.Round(edge * 255f) << 16;
        if (bOn)
        {
            var want = ovReadOk && ovWeather > 0 ? SunMoonShare(ovWeather) : 1f;
            var now = Environment.TickCount64;
            if (sunBreaksShareNow < 0f) sunBreaksShareNow = want;
            else
            {
                var dt = Math.Clamp((now - sunBreaksTick) / 1000f, 0f, 1f);
                var step = dt / Clouds.EaseSeconds;
                sunBreaksShareNow = sunBreaksShareNow < want ? Math.Min(want, sunBreaksShareNow + step) : Math.Max(want, sunBreaksShareNow - step);
            }
            sunBreaksTick = now;
            float hours;
            if (Gm(GameFeature.SunRead) && sunAngle.Hours >= 0f && sunAngle.Hours < 24f) hours = sunAngle.Hours;
            else if (ovReadOk && float.IsFinite(ovHours)) hours = ovHours;
            else hours = 12f;
            var moon = !(hours >= 6f && hours < 18f);
            SunBreaksLightNow = SunBreaksLight(config.SunBreaksLight, moon ? ovMoon : ovSun, sunBreaksShareNow);
            word |= (uint)Math.Clamp(MathF.Round(SunBreaksLightNow * 16f), 0f, 255f) << 8;
        }
        if (fOn)
        {
            var sent = ovShadow != 1f ? Math.Clamp(config.SoftShadowSize * ovShadow, 0f, 10f) : config.SoftShadowSize;
            var (b, c) = FollowShares(config.SoftShadowSize, sent, Overcast.ShadowSize(1f, config.OvercastShadowSize), config.CloudShadowsFollowAmount);
            var n = (uint)Math.Clamp(MathF.Round(4f * MathF.Log2(Math.Max(c, 1f))), 0f, 15f);
            FollowBreakNow = b;
            FollowCloudNow = MathF.Pow(2f, n / 4f);
            word |= (n << 20) | ((uint)Math.Clamp(MathF.Round(b * 255f), 1f, 255f) << 24);
        }
        return word;
    }

    /// <summary>Their state in words, for the options.</summary>
    internal string SunBreaksStatusText()
    {
        if (!config.SunBreaks && !config.CloudShadowsFollow && !config.GodRays) return "Off.";
        if (!LwOn) return "Lightwarden is off.";
        if (!config.Clouds || !config.CloudsShadows) return "Needs the volumetric clouds and \"Our clouds' shadows on the ground\": nothing changes.";
        if ((cloudsSStatusLast & 256u) != 0) return "Their maps could not be made (see the ReShade log): nothing changes.";
        if ((cloudsSStatusLast & 8u) == 0) return "Waiting: our clouds' shadows weren't drawn last frame (no clouds of ours here, or indoors).";
        var parts = new System.Text.StringBuilder();
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        if (config.CloudShadowsFollow)
        {
            if (AddonMinorNow < CloudShadowsFollowAddonMinor) parts.Append("Shadows: need the ReShade add-on 1.150. ");
            else if (!config.SoftShadows) parts.Append("Shadows: need \"Soft shadows\". ");
            else parts.Append(string.Format(inv, "Shadows: x{0:0.00} the weather's softness in a break, x{1:0.00} under a cloud. ", FollowBreakNow, FollowCloudNow));
        }
        if (config.GodRays)
        {
            if (AddonMinorNow < GodRaysAddonMinor) parts.Append("God rays: need the ReShade add-on 1.152. ");
            else if (!config.Fog) parts.Append("God rays: need Lightwarden's fog (\"Light shafts in the fog\"). ");
            else if (raysBreakNow <= 0f) parts.Append("God rays: this weather has no cloud layer to break. ");
            else parts.Append("God rays: the fog's sunlight " + GodRaysNowText() + ". ");
        }
        if (config.SunBreaks)
        {
            if (AddonMinorNow < SunBreaksAddonMinor) parts.Append("Sun in a break: needs the ReShade add-on 1.148. ");
            else if ((cloudsSStatusLast & 128u) == 0) parts.Append("Sun in a break: waiting for a sun light pass. ");
            else if (SunBreaksLightNow < 0.07f) parts.Append("Sun in a break: this weather has no cloud layer to break (fog, dust, a blizzard). ");
            else if (SunBreaksLightNow < 1.05f) parts.Append("Sun in a break: the weather isn't dimming the sun now, so nothing to lift. ");
            else parts.Append(string.Format(inv, "Sun in a break: {0:0.00} x the weather's dimmed sun. ", SunBreaksLightNow));
        }
        if (config.SunBreaksCompare) parts.Append("COMPARE: the left of the view as before.");
        return parts.ToString().TrimEnd();
    }

    /// <summary>Sky & Weather tab, Sky, Clouds, under "Our clouds' shadows on the ground".</summary>
    private static bool DrawSunBreaks(Plugin p, Configuration c)
    {
        var changed = false;
        if (true)
        {
            var oldF = p.AddonMinorNow < CloudShadowsFollowAddonMinor;
            if (oldF) ImGui.BeginDisabled();
            changed |= Ui.Checkbox("Shadows follow the clouds##sunbreaks", ref c.CloudShadowsFollow);
            if (oldF) ImGui.EndDisabled();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Shadows go soft under our clouds and crisp in a break or open sky, in any weather. Needs \"Soft shadows\" and add-on "
                + "1.150.\nCost: a few hundredths of a ms (estimated).");
            if (c.CloudShadowsFollow)
            {
                ImGui.Indent();
                ImGui.SetNextItemWidth(160f);
                changed |= Ui.SliderFloat("How much##cloudfollow", ref c.CloudShadowsFollowAmount, 0f, 1f, "%.2f");
                if (ImGui.IsItemHovered()) Ui.Tip("0: the weather's softness everywhere, as before. 1: soft under a cloud, crisp in a break.\nCost: none.");
                ImGui.Unindent();
            }
        }
        if (true)
        {
            var old = p.AddonMinorNow < SunBreaksAddonMinor;
            if (old) ImGui.BeginDisabled();
            changed |= Ui.Checkbox("The sun on the ground follows the breaks##sunbreaks", ref c.SunBreaks);
            if (old) ImGui.EndDisabled();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("In cloudy weather, ground under a break gets a clear day's sun while ground under cloud stays as it is.\nCost: next to "
                + "nothing.");
            if (c.SunBreaks)
            {
                ImGui.Indent();
                ImGui.SetNextItemWidth(160f);
                changed |= Ui.SliderFloat("Sun in a break##sunbreaks", ref c.SunBreaksLight, 0f, 1.5f, "%.2f");
                if (ImGui.IsItemHovered()) Ui.Tip("1: a clear day's sun. Lower: a softer patch. Above 1: brighter than a clear day (a stylised look).\nCost: "
                    + "none.");
                ImGui.Unindent();
            }
        }
        if (true)
        {
            var oldR = p.AddonMinorNow < GodRaysAddonMinor;
            if (oldR) ImGui.BeginDisabled();
            changed |= Ui.Checkbox("God rays out of the breaks##godrays", ref c.GodRays);
            if (oldR) ImGui.EndDisabled();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Beams of sunlight in the fog through the breaks in our clouds; on fair days, darker air under stray clouds. Needs "
                + "Lightwarden's fog and add-on 1.152.\nCost: under 0.05 ms (estimated).");
            if (c.GodRays)
            {
                ImGui.Indent();
                ImGui.SetNextItemWidth(160f);
                changed |= Ui.SliderFloat("Beams' brightness##godrays", ref c.GodRaysBright, 1f, 6f, "%.1f");
                if (ImGui.IsItemHovered()) Ui.Tip("In cloudy weather, how much brighter the fog is in a break than the game's dull fog: 1 no "
                    + "brighter (only the shafts' shadows), 3 to start, 6 a stylised blaze. Less as the weather clears.\nCost: none.");
                ImGui.SetNextItemWidth(160f);
                changed |= Ui.SliderFloat("Shade under a stray cloud##godrays", ref c.GodRaysDark, 0f, 1f, "%.2f");
                if (ImGui.IsItemHovered()) Ui.Tip("On a fair day, how much darker the air is under one of our clouds: 0 not at all, 0.6 to "
                    + "start, 1 the sun's light gone. Less as the weather clouds over (then the whole sky is the cloud).\nCost: none.");
                if (ShowRefinements)
                {
                    changed |= Ui.Checkbox("Brighten the game's fog too##godrays", ref c.GodRaysFog);
                    if (ImGui.IsItemHovered()) Ui.Tip("In a cloud break the game's own fog brightens too, so the beams show without Lightwarden's haze.\nCost: none.");
                    if (c.GodRaysFog)
                    {
                        ImGui.Indent();
                        ImGui.SetNextItemWidth(160f);
                        changed |= Ui.SliderFloat("How much##godraysfog", ref c.GodRaysFogStrength, 0f, 1f, "%.2f");
                        if (ImGui.IsItemHovered()) Ui.Tip("0: as before. 1: the game's fog as much brighter in a break as the haze is. 0.35 to "
                            + "start: more can wash the distance out.\nCost: none.");
                        var grCmp = p.godRaysFogCompare;
                        if (CompareBox("Compare (left half as before)##godraysfog", ref grCmp)) p.godRaysFogCompare = grCmp;
                        if (p.AddonMinorNow < LookStackAddonMinor) ImGui.TextDisabled($"(needs the ReShade add-on 1.186; this one is {AddonVer(p.AddonMinorNow)})");
                        ImGui.Unindent();
                    }
                }
                ImGui.Unindent();
            }
        }
        if (c.SunBreaks || c.CloudShadowsFollow || c.GodRays)
        {
            ImGui.Indent();
            ImGui.SetNextItemWidth(160f);
            changed |= Ui.SliderFloat("Edge of a patch##sunbreaks", ref c.SunBreaksEdge, 0f, 1f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("For both options above. 0: a patch fades in gently from thin cloud. 1: only a real break counts, with a "
                + "sharper edge (the map is coarse: an edge is never sharper than a few metres).\nCost: none.");
            changed |= CompareBox("Compare: the left of the view as before##sunbreaks", ref c.SunBreaksCompare);
            ImGui.PushTextWrapPos(0f);
            ImGui.TextDisabled(p.SunBreaksStatusText());
            ImGui.PopTextWrapPos();
            ImGui.Unindent();
        }
        return changed;
    }
}
