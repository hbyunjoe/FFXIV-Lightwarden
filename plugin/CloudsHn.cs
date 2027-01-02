using System;
using Dalamud.Bindings.ImGui;

namespace Lightwarden;

public sealed partial class Plugin
{
    public const uint CloudsHnAddonMinor = 253;
    private bool CloudsHnOk => AddonMinorNow >= CloudsHnAddonMinor;

    /// <summary>The clouds' flags bits 22 (light inside) and 23 (shapes), while the add-on knows them.</summary>
    internal uint CloudsHnFlags() => !CloudsHnOk ? 0u
        : (config.CloudsLightInside ? 1u << 22 : 0u) | (config.CloudsShapesNubis || CloudsReal ? 1u << 23 : 0u);

    /// <summary>The two strengths, in bits 22-31 of the god rays' word (the rays use 0-21).</summary>
    internal static uint CloudsHnStrengthBits(float light, float shapes)
    {
        var l = float.IsFinite(light) ? Math.Clamp(light, 0f, 1.9375f) : 1f;
        var s = float.IsFinite(shapes) ? Math.Clamp(shapes, 0f, 1f) : 1f;
        return ((uint)Math.Clamp(MathF.Round(l * 16f), 0f, 31f) << 22) | ((uint)Math.Clamp(MathF.Round(s * 31f), 0f, 31f) << 27);
    }
    internal uint CloudsHnWord() => !CloudsHnOk || !(config.CloudsLightInside || config.CloudsShapesNubis || CloudsReal) ? 0u
        : CloudsHnStrengthBits(config.CloudsLightInsideStrength, config.CloudsShapesNubisStrength);

    internal const uint CloudsRealAddon = 40024;
    internal bool CloudsReal => config.CloudsShapesReal && AddonMinorNow >= CloudsRealAddon;
    internal static uint CloudsRealBits(bool on, float storms)
        => !on ? 0u : 1u << 9 | (uint)Math.Clamp(MathF.Round((float.IsFinite(storms) ? storms : 0f) * 63f), 0f, 63f) << 10;

    /// <summary>Classic, Nubis or Realistic.</summary>
    private static bool DrawCloudShapes(Plugin p, Configuration c, string id, float width)
    {
        var shapes = c.CloudsShapesReal ? 2 : c.CloudsShapesNubis ? 1 : 0;
        ImGui.SetNextItemWidth(width);
        var changed = Ui.Combo("Cloud shapes##" + id, ref shapes, CloudShapeNames, CloudShapeNames.Length);
        if (changed) { c.CloudsShapesNubis = shapes == 1; c.CloudsShapesReal = shapes == 2; }
        if (ImGui.IsItemHovered())
            Ui.Tip("Classic is the original look; Nubis builds rounder, taller clouds. Realistic grows whole clouds for each weather: heaps that swell and fade, layers, "
                + "thunder towers with their anvils. They grow in over a few seconds.\nCost: about the same for all three, some 0.7 ms on an RTX 4090. Realistic takes about 330 MB more of "
                + "graphics memory.");
        if (c.CloudsShapesReal && p.AddonMinorNow < CloudsRealAddon)
            Ui.TextDisabled("(Realistic needs Lightwarden's newest files: " + NewFilesHow + ")");
        return changed;
    }
    private static readonly string[] CloudShapeNames = { "Classic", "Nubis", "Realistic" };

    internal const uint CloudsKindAddon = 40115;
    internal const uint CloudsSaysAddon = 40123;
    private uint cloudsSkyAgain;
    internal uint CloudsKindWord() => (uint)Math.Clamp(config.CloudsSkyKind, 0, 8) | (config.CloudsOwnShapes ? 0u : 16u) | (config.CloudsWhole ? 0u : 32u) | (cloudsSkyAgain & 255u) << 8;
    private static readonly string[] SkyKindNames = { "Changes by itself", "Small heaps", "Giants", "Towers in a row", "A bank far off", "Torn pieces", "Wide sheets", "Some of each", "Heaps only, as before" };
    private static bool DrawKindOfSky(Plugin p, Configuration c)
    {
        ImGui.SetNextItemWidth(160f);
        var seen = Ui.ExpSeen;
        var changed = Ui.Combo("Kind of sky##cloudskind", ref c.CloudsSkyKind, SkyKindNames, SkyKindNames.Length);
        if (Ui.ExpSeen != seen) return changed;
        if (ImGui.IsItemHovered()) Ui.Tip("What clear and fair weather looks like. By itself it changes every forty minutes or so.\nCost: none.");
        Ui.SameLine();
        if (Ui.SmallButton("Another sky##cloudskind")) p.cloudsSkyAgain++;
        if (ImGui.IsItemHovered()) Ui.Tip("Other clouds in other places, within a few seconds.\nCost: none.");
        if (p.AddonMinorNow >= CloudsSaysAddon && c.CloudsSkyKind < 8 && p.cloudsOn)
        {
            var s = p.atmos.CloudsSays();
            Ui.TextDisabled((s & 2u) != 0 ? "Its many shapes didn't load: only the simple heaps are there (ReShade.log says why)."
                : (s & 1u) == 0 ? "Now: its many shapes are loading."
                : (s >> 8 & 0xFFFFu) == 0 ? "Now: none of its many shapes in this weather."
                : $"Now: {s >> 8 & 0xFFFFu} clouds in many shapes" + ((s & 4u) != 0 ? ", each sharp." : "."));
        }
        changed |= Ui.Checkbox("Each cloud sharp, from its own shape##cloudsown", ref c.CloudsOwnShapes);
        if (ImGui.IsItemHovered()) Ui.Tip("Clouds in clear and fair weather keep their fine shapes and bright sunlit sides at any distance. Without it those far away are coarse and grey, as before. "
            + "Cloudy skies stay the same.\nCost: Low (an estimate).");
        return changed;
    }

    public const uint CloudsDimAddonMinor = 283;
    internal static uint CloudsDimBits(bool on, float strength)
        => !on ? 0u : 256u | (uint)Math.Clamp(MathF.Round((float.IsFinite(strength) ? Math.Clamp(strength, 0f, 1f) : 1f) * 255f), 0f, 255f);
    internal uint CloudsDimWord() => CloudsDimBits(CloudsHnOk && AddonMinorNow >= CloudsDimAddonMinor && config.CloudsLightInside
        && config.CloudsLightDim, config.CloudsLightDimStrength);

    internal static uint CloudsOwnBits(bool natural, int weather, float night)
    {
        var n = (uint)MathF.Round((float.IsFinite(night) ? Math.Clamp(night, 0f, 1f) : 0f) * 31f);
        return (natural && weather is > 3 and <= 16 or 49 ? 1u << 26 : 0u) | (n << 27);
    }

    /// <summary>Sky & Weather tab, Sky, Clouds.</summary>
    private static bool DrawCloudsHn(Plugin p, Configuration c)
    {
        var changed = false;
        var old = p.AddonMinorNow < CloudsHnAddonMinor;
        if (true)
        {
            if (old) ImGui.BeginDisabled();
            changed |= Ui.Checkbox("Light inside the clouds##cloudshn", ref c.CloudsLightInside);
            if (old) ImGui.EndDisabled();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Light spreads through the clouds' bodies: softer, brighter insides and glowing thin edges. For Classic and Nubis: "
                + "Realistic clouds always have their own. Switching it rebuilds the clouds (a short pause).\nCost: about 2 to 4 times the clouds' own (estimated).");
            if (c.CloudsLightInside)
            {
                ImGui.Indent();
                ImGui.SetNextItemWidth(160f);
                if (Ui.SliderFloat("How much light inside##cloudshn", ref c.CloudsLightInsideStrength, 0f, 1.9f, "%.2f"))
                {
                    c.CloudsLightInsideStrength = MathF.Round(c.CloudsLightInsideStrength * 16f) / 16f;
                    changed = true;
                }
                if (ImGui.IsItemHovered()) Ui.Tip("1: HanPi's own amount. 0: none of the light inside (the rest of the new lighting "
                    + "stays). Higher: brighter, flatter clouds.\nCost: none.");
                if (ShowRefinements)
                {
                    changed |= Ui.Checkbox("Dimmed by the cloud above##cloudshn", ref c.CloudsLightDim);
                    if (ImGui.IsItemHovered()) Ui.Tip("Thick clouds get darker bellies, by how much cloud lies between each point and the sun. Thin clouds and edges "
                        + "barely change.\nCost: next to nothing.");
                    if (c.CloudsLightDim)
                    {
                        ImGui.Indent();
                        ImGui.SetNextItemWidth(160f);
                        changed |= Ui.SliderFloat("How much##cloudshndim", ref c.CloudsLightDimStrength, 0f, 1f, "%.2f");
                        if (ImGui.IsItemHovered()) Ui.Tip("0: as before. 1: by the whole of the cloud above. 0.5 to start: the bases of thick clouds are "
                            + "already darkened a little by another rule.\nCost: none.");
                        if (p.AddonMinorNow < CloudsDimAddonMinor) Ui.TextDisabled($"(needs the ReShade add-on 1.183; this one is {AddonVer(p.AddonMinorNow)})");
                        ImGui.Unindent();
                    }
                }
                ImGui.Unindent();
            }
        }
        if (!old)
        {
            changed |= DrawCloudShapes(p, c, "cloudshn", 160f);
            if (c.CloudsShapesReal && p.AddonMinorNow >= CloudsKindAddon)
            {
                ImGui.Indent();
                changed |= DrawKindOfSky(p, c);
                ImGui.Unindent();
            }
            if (c.CloudsShapesNubis)
            {
                ImGui.Indent();
                ImGui.SetNextItemWidth(160f);
                changed |= Ui.SliderFloat("How strongly##cloudshnshape", ref c.CloudsShapesNubisStrength, 0f, 1f, "%.2f");
                if (ImGui.IsItemHovered()) Ui.Tip("1: the full shapes. Lower: less stretched crowns, rounder bases, nearer the old "
                    + "erosion, an even density with height (the new noise stays).\nCost: none.");
                ImGui.Unindent();
            }
        }
        return changed;
    }
}
