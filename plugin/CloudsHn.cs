// (1.163, add-on 1.153) Two options for Lightwarden's volumetric clouds, each off by default (his upgrade of Nov 28, built as two
// separate builds of the clouds' shaders so that with both off the clouds stay exactly as before; the 1.152 shaders are kept in the
// cloud as a backup):
//   "Light inside the clouds": AshenOneArt's "HanPi Volume Cloud" (https://github.com/AshenOneArt/HPVolumeCloud, MIT License) diffuse
//   multiple-scattering term (phi_fwd), with three scattering octaves, sky light shaded from above and a march whose steps grow with
//   distance. Brighter, softer cloud bodies.
//   "Cloud shapes": Nubis-style shapes (Schneider, "Nubis, Evolved", 2022): flat bases, crowns that billow taller on dense cores,
//   wisps on thin edges.
// Sent in the clouds' flags (bits 22 and 23) and in the upper bits of the god rays' word (2748): bits 22-26 the light's strength x 16,
// 27-31 the shapes' x 31. Switching either rebuilds the clouds' shaders and noise (a moment's pause).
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

    /// <summary>The two strengths, in bits 22-31 of the god rays' word (the rays use 0-21). Pure, for the tests.</summary>
    internal static uint CloudsHnStrengthBits(float light, float shapes)
    {
        var l = float.IsFinite(light) ? Math.Clamp(light, 0f, 1.9375f) : 1f;
        var s = float.IsFinite(shapes) ? Math.Clamp(shapes, 0f, 1f) : 1f;
        return ((uint)Math.Clamp(MathF.Round(l * 16f), 0f, 31f) << 22) | ((uint)Math.Clamp(MathF.Round(s * 31f), 0f, 31f) << 27);
    }
    internal uint CloudsHnWord() => !CloudsHnOk || !(config.CloudsLightInside || config.CloudsShapesNubis) ? 0u
        : CloudsHnStrengthBits(config.CloudsLightInsideStrength, config.CloudsShapesNubisStrength);

    // (1.191, the clouds' audit C-F; add-on 1.183) "Dimmed by the cloud above": the light inside weighed by the cloud between each of
    // its sources and the sun. Its own word (the world cache's region's spare at 3604): bit 8 on, bits 0-7 the strength x 255.
    public const uint CloudsDimAddonMinor = 283;
    internal static uint CloudsDimBits(bool on, float strength)
        => !on ? 0u : 256u | (uint)Math.Clamp(MathF.Round((float.IsFinite(strength) ? Math.Clamp(strength, 0f, 1f) : 1f) * 255f), 0f, 255f);
    internal uint CloudsDimWord() => CloudsDimBits(CloudsHnOk && AddonMinorNow >= CloudsDimAddonMinor && config.CloudsLightInside
        && config.CloudsLightDim, config.CloudsLightDimStrength);

    /// <summary>Sky & Weather tab, Sky, Clouds: the two options (experimental: hidden while off unless shown).</summary>
    private static bool DrawCloudsHn(Plugin p, Configuration c)
    {
        var changed = false;
        var old = p.AddonMinorNow < CloudsHnAddonMinor;
        if (true)   // (1.186) no longer marked experimental: part of the shipped look
        {
            if (old) ImGui.BeginDisabled();
            changed |= ImGui.Checkbox("Light inside the clouds##cloudshn", ref c.CloudsLightInside);
            if (old) ImGui.EndDisabled();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Light spreads through the clouds' bodies (HanPi's multiple "
                + "scattering): softer, brighter insides and glowing thin edges. Switching it rebuilds the clouds (a moment's pause). Needs "
                + "add-on 1.153.\nCost: about 2 to 4 times the clouds' own, most for clouds overhead (estimated).");
            if (c.CloudsLightInside)
            {
                ImGui.Indent();
                ImGui.SetNextItemWidth(160f);
                if (ImGui.SliderFloat("How much light inside##cloudshn", ref c.CloudsLightInsideStrength, 0f, 1.9f, "%.2f"))
                {
                    c.CloudsLightInsideStrength = MathF.Round(c.CloudsLightInsideStrength * 16f) / 16f;   // (sent in sixteenths)
                    changed = true;
                }
                if (ImGui.IsItemHovered()) Ui.Tip("1: HanPi's own amount. 0: none of the light inside (the rest of the new lighting "
                    + "stays). Higher: brighter, flatter clouds.\nCost: none.");
                if (ShowRefinements)   // (1.196) the public build has no box for this: it follows the look (PublicBuild.cs)
                {
                    // (1.191, C-F) the light inside dimmed by the cloud between its sources and the sun
                    changed |= ImGui.Checkbox("Dimmed by the cloud above##cloudshn", ref c.CloudsLightDim);
                    if (ImGui.IsItemHovered()) Ui.Tip("The light inside comes from sunlight scattered deeper in, toward the sun. It was counted as if "
                        + "that sunlight arrived in the open, so the underside of a thick storm glowed as if lit.\nOn: each of those places counts by "
                        + "how much cloud lies between it and the sun. Thin clouds and edges barely change; thick ones get darker bellies.\nOff: as "
                        + "before.\nCost: three small sums a light step, next to nothing (estimated). Needs add-on 1.183.");
                    if (c.CloudsLightDim)
                    {
                        ImGui.Indent();
                        ImGui.SetNextItemWidth(160f);
                        changed |= ImGui.SliderFloat("How much##cloudshndim", ref c.CloudsLightDimStrength, 0f, 1f, "%.2f");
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
            changed |= ImGui.Checkbox("Cloud shapes (experimental)##cloudshn", ref c.CloudsShapesNubis);
            if (old) ImGui.EndDisabled();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Nubis-style shapes: flat bases, taller billowing crowns on "
                + "dense clouds, wisps on thin edges, a little denser. Switching it rebuilds the clouds (a moment's pause). Needs add-on "
                + "1.153.\nCost: next to nothing (estimated).");
            if (c.CloudsShapesNubis)
            {
                ImGui.Indent();
                ImGui.SetNextItemWidth(160f);
                changed |= ImGui.SliderFloat("How strongly##cloudshnshape", ref c.CloudsShapesNubisStrength, 0f, 1f, "%.2f");
                if (ImGui.IsItemHovered()) Ui.Tip("1: the full shapes. Lower: less stretched crowns, rounder bases, nearer the old "
                    + "erosion, an even density with height (the new noise stays).\nCost: none.");
                ImGui.Unindent();
            }
        }
        return changed;
    }
}
