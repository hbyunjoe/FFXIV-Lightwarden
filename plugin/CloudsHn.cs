using System;
using Dalamud.Bindings.ImGui;

namespace Lightwarden;

public sealed partial class Plugin
{
    public const uint CloudsHnAddonMinor = 253;
    private bool CloudsHnOk => AddonMinorNow >= CloudsHnAddonMinor;

    /// <summary>The clouds' flags bits 22 (light inside) and 23 (shapes), while the add-on knows them.</summary>
    internal uint CloudsHnFlags() => !CloudsHnOk ? 0u
        : (config.CloudsLightInside ? 1u << 22 : 0u) | (config.CloudsShapesNubis ? 1u << 23 : 0u);

    /// <summary>The two strengths, in bits 22-31 of the god rays' word (the rays use 0-21).</summary>
    internal static uint CloudsHnStrengthBits(float light, float shapes)
    {
        var l = float.IsFinite(light) ? Math.Clamp(light, 0f, 1.9375f) : 1f;
        var s = float.IsFinite(shapes) ? Math.Clamp(shapes, 0f, 1f) : 1f;
        return ((uint)Math.Clamp(MathF.Round(l * 16f), 0f, 31f) << 22) | ((uint)Math.Clamp(MathF.Round(s * 31f), 0f, 31f) << 27);
    }
    internal uint CloudsHnWord() => !CloudsHnOk || !(config.CloudsLightInside || config.CloudsShapesNubis) ? 0u
        : CloudsHnStrengthBits(config.CloudsLightInsideStrength, config.CloudsShapesNubisStrength);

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
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Light spreads through the clouds' bodies: softer, brighter insides and glowing thin edges. Switching it rebuilds "
                + "the clouds (a short pause).\nCost: about 2 to 4 times the clouds' own (estimated).");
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
                        if (p.AddonMinorNow < CloudsDimAddonMinor) ImGui.TextDisabled($"(needs the ReShade add-on 1.183; this one is {AddonVer(p.AddonMinorNow)})");
                        ImGui.Unindent();
                    }
                }
                ImGui.Unindent();
            }
        }
        if (Ui.Exp(c.CloudsShapesNubis))
        {
            if (old) ImGui.BeginDisabled();
            changed |= Ui.Checkbox("Cloud shapes (experimental)##cloudshn", ref c.CloudsShapesNubis);
            if (old) ImGui.EndDisabled();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Nubis-style shapes: flat bases, taller billowing crowns on "
                + "dense clouds, wisps on thin edges, a little denser. Switching it rebuilds the clouds (a moment's pause). Needs add-on "
                + "1.153.\nCost: next to nothing (estimated).");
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
