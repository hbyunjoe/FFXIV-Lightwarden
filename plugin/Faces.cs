// (plugin 1.128, add-on 1.127) Faces, stage 1: the eyes. The Characters tab's section, its status line and what the add-on is sent (the
// atmosphere memory's bytes 2464-2559: AtmosBridge.PublishFace; add-on face.hpp). Three options, each off by default with a strength:
// the lid shadow, the wet highlight, the white's shading. The compare is the Characters tab's own (SkinCompare); the view isn't saved.
using Dalamud.Bindings.ImGui;

namespace Lightwarden;

public sealed partial class Plugin
{
    public const uint FaceAddonMinor = 227;   // (1.128) the add-on that knows it (1.127)
    public const uint SkinShineAddonMinor = 229;   // (1.130) faces, stage 2: the add-on that knows skin's highlights (1.129)
    public const uint EyesAddonMinor = 261;        // (1.171) faces, stage 3: the add-on that knows the new eye (1.161)
    internal bool faceView;                   // not saved: what each part touches

    private const string FaceCost = "Cost: each eye in view is drawn once more for the wet highlight and once more for the lid shadow and "
        + "the white's shading together (two small draws an eye, only its own pixels; the lid shadow reads the screen up to 35 times a "
        + "pixel). An estimate: under 0.05 ms with a few faces on screen, more in a crowd seen close. No video memory. Nothing is drawn "
        + "for eyes smaller than \"Smallest eye\".";

    private void PublishFaces()
    {
        var on = LwOn && AddonMinorNow >= FaceAddonMinor;
        var shine = AddonMinorNow >= SkinShineAddonMinor;   // (1.130)
        var eye3 = on && AddonMinorNow >= EyesAddonMinor;    // (1.171)
        atmos.PublishFace(on && config.EyeLidShadow, config.EyeLidStrength, config.EyeLidReach, on && config.EyeWet, config.EyeWetStrength,
            config.EyeWetSharpness, on && config.EyeWhite, config.EyeWhiteStrength, config.EyeSmallest, on && config.SkinCompare, on && faceView,
            on && shine && config.SkinSharp, config.SkinSharpShare, on && shine && config.SkinCrease, config.SkinCreaseStrength,
            eye3 && config.EyePupils, config.EyePupilStrength, eye3 && config.EyeCornea, config.EyeCorneaStrength,
            eye3 && config.EyeDepth, config.EyeDepthStrength, eye3 && config.EyeGlow, config.EyeGlowStrength);
    }

    private static bool DrawFaces(Plugin p, Configuration c)
    {
        var changed = false;
        Help("For close-ups. The game lights an eye like any other surface: no shadow from the lids, a highlight broken up by the eye's "
            + "bumpy texture, and a flat white. Each option here is on its own; the Characters tab's Compare (above) shows the left half as the "
            + "game draws it. Your character, everyone else and NPCs; the main view only (not the character window or portraits). "
            + "Closed eyes are left alone, and a glowing eye or a limbal ring isn't darkened.");
        var addonOk = p.AddonMinorNow >= FaceAddonMinor;
        if (!addonOk) ImGui.TextDisabled($"Needs add-on 1.127 (the game has {AddonVer(p.AddonMinorNow)}).");
        if (!addonOk) ImGui.BeginDisabled();

        changed |= ImGui.Checkbox("Lid shadow##face", ref c.EyeLidShadow);
        if (ImGui.IsItemHovered()) Ui.Tip("A soft shadow on the eyeball under the lids and lashes, so the eye sits in its socket.\n\n" + FaceCost + "");
        if (c.EyeLidShadow)
        {
            ImGui.Indent();
            ImGui.SetNextItemWidth(220);
            changed |= ImGui.SliderFloat("Strength##facelid", ref c.EyeLidStrength, 0f, 2f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("1: about what an upper lid casts in daylight. No cost.");
            ImGui.SetNextItemWidth(220);
            changed |= ImGui.SliderFloat("Reach##facelid", ref c.EyeLidReach, 0.5f, 8f, "%.1f mm");
            if (ImGui.IsItemHovered()) Ui.Tip("How far under the upper lid the shadow reaches (on an eye of human size). The line along the "
                + "lower lid and the corners is about a third of it. No cost.");
            ImGui.Unindent();
        }

        changed |= ImGui.Checkbox("Wet highlight##face", ref c.EyeWet);
        if (ImGui.IsItemHovered()) Ui.Tip("Makes the cornea a glossy dome: each light gives the eye one small sharp highlight, on top of the game's catchlight.\n\n" + FaceCost + "");
        if (c.EyeWet)
        {
            ImGui.Indent();
            ImGui.SetNextItemWidth(220);
            changed |= ImGui.SliderFloat("Strength##facewet", ref c.EyeWetStrength, 0f, 1f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("How far the cornea goes from the game's surface to the smooth dome. 1: all the way. No cost.");
            ImGui.SetNextItemWidth(220);
            changed |= ImGui.SliderFloat("Sharpness##facewet", ref c.EyeWetSharpness, 0f, 1f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("Higher: a smaller, brighter highlight. It never gets smaller than about a pixel, so it "
                + "doesn't flicker. No cost.");
            ImGui.Unindent();
        }

        changed |= ImGui.Checkbox("The white of the eye##face", ref c.EyeWhite);
        if (ImGui.IsItemHovered()) Ui.Tip("The white gets a little darker and warmer toward the lids and the far corners, so it isn't "
            + "one flat white.\n\n" + FaceCost + "");
        if (c.EyeWhite)
        {
            ImGui.Indent();
            ImGui.SetNextItemWidth(220);
            changed |= ImGui.SliderFloat("Strength##facewhite", ref c.EyeWhiteStrength, 0f, 2f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("1: subtle. No cost.");
            ImGui.Unindent();
        }

        // (1.171) stage 3: a new eye, its first three steps (add-on 1.161)
        ImGui.Spacing();
        ImGui.TextDisabled("A new eye:");
        var newOk = p.AddonMinorNow >= EyesAddonMinor;
        if (addonOk && !newOk) ImGui.TextDisabled($"Needs add-on 1.161 (the game has {AddonVer(p.AddonMinorNow)}).");
        if (addonOk && !newOk) ImGui.BeginDisabled();
        changed |= ImGui.Checkbox("Living pupils##face", ref c.EyePupils);
        if (ImGui.IsItemHovered()) Ui.Tip("The pupils widen in the dark and narrow in bright light, slowly, as real eyes adapt (narrowing in "
            + "about half a second, widening over a few). They follow Lightwarden's light meter (the Camera tab's metering, with Lightwarden's "
            + "tonemap drawing); without it they keep the game's size.\n\n" + EyeNewCost + "");
        if (c.EyePupils)
        {
            ImGui.Indent();
            ImGui.SetNextItemWidth(220);
            changed |= ImGui.SliderFloat("Strength##facepupil", ref c.EyePupilStrength, 0f, 2f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("How far the pupils go from the game's size: 1 as eyes do (about 0.7 of it in daylight, 1.45 "
                + "at night), 2 twice as far. No cost.");
            ImGui.Unindent();
        }
        changed |= ImGui.Checkbox("Light through the cornea##face", ref c.EyeCornea);
        if (ImGui.IsItemHovered()) Ui.Tip("The sun and the moon light the iris as the clear dome in front of it hands the light on: the iris "
            + "sits in a shallow dish, its far side catches a bright crescent when the light comes from the side, and the rim shades its "
            + "near side. Lamps stay as the game lights them.\n\nCost: one more pass at the sun's light, over the screen but done at once "
            + "off the eyes (an estimate: 0.02-0.05 ms at 1440p), and the iris drawn once more for each eye in view. Video memory: one "
            + "target the screen's size, about 15 MB at 1440p, 33 MB at 4K, only while it's on.");
        if (c.EyeCornea)
        {
            ImGui.Indent();
            ImGui.SetNextItemWidth(220);
            changed |= ImGui.SliderFloat("Strength##facecornea", ref c.EyeCorneaStrength, 0f, 2f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("1: the crescent up to about two and a half times the iris's own light. Higher: a stronger "
                + "crescent. No cost.");
            ImGui.Unindent();
        }
        changed |= ImGui.Checkbox("Depth in the iris##face", ref c.EyeDepth);
        if (ImGui.IsItemHovered()) Ui.Tip("The iris's fibres stand up and its crypts sink as you look round it, and where the game draws no "
            + "limbal ring and no glow, the iris's edge darkens into the white as a real limbus does. Rings and glowing eyes keep the game's "
            + "look.\n\n" + EyeNewCost + " Three more texture reads a pixel for the fibres.");
        if (c.EyeDepth)
        {
            ImGui.Indent();
            ImGui.SetNextItemWidth(220);
            changed |= ImGui.SliderFloat("Strength##facedepth", ref c.EyeDepthStrength, 0f, 2f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("1: crypts about a twentieth of the iris's radius deep, and the limbus about half as dark again "
                + "as the iris. No cost.");
            ImGui.Unindent();
        }
        changed |= ImGui.Checkbox("Glow in the pupils##face", ref c.EyeGlow);
        if (ImGui.IsItemHovered()) Ui.Tip("A faint red glow in the pupils when the game's camera light sits by the lens and the eye looks "
            + "toward the camera, as in a photo taken with a flash. It can look eerie. A very dark iris may glow a little at the pupil's "
            + "edge.\n\nCost: one more small draw for each eye in view (only its own pixels). No video memory.");
        if (c.EyeGlow)
        {
            ImGui.Indent();
            ImGui.SetNextItemWidth(220);
            changed |= ImGui.SliderFloat("Strength##faceglow", ref c.EyeGlowStrength, 0f, 2f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("1: faint. No cost.");
            ImGui.Unindent();
        }
        if (addonOk && !newOk) ImGui.EndDisabled();
        ImGui.Spacing();

        ImGui.SetNextItemWidth(220);
        changed |= ImGui.SliderFloat("Smallest eye##face", ref c.EyeSmallest, 1f, 16f, "%.0f px");
        if (ImGui.IsItemHovered()) Ui.Tip("The iris's radius on screen (pixels) under which the lid shadow, the wet highlight, the white, "
            + "the iris's fibres and the glow in the pupils aren't drawn; they fade in up to twice that. Higher: only close faces, less to "
            + "draw and nothing to shimmer in a crowd. (The pupils, the cornea's light and the limbus are drawn at every size.)");
        CompareBox("Show what each part touches##face", ref p.faceView);
        if (ImGui.IsItemHovered()) Ui.Tip("Tints the eyes by what is on: red where the lid shadow falls, blue where the white is shaded, "
            + "green on the wet highlight's dome; for a new eye: a yellow ring at the pupils' edge now, cyan where the fibres stand up, "
            + "magenta on the limbus, a faint blue over the iris the cornea's light touches (green its crescent, red the rim's shade), red "
            + "where the pupils would glow. Not saved.\n\nCost: as the lid shadow.");
        if (!addonOk) ImGui.EndDisabled();
        ImGui.PushTextWrapPos(0f);
        ImGui.TextDisabled(FaceStatusText(p, c));
        if (c.EyePupils || c.EyeCornea || c.EyeDepth || c.EyeGlow) ImGui.TextDisabled("A new eye: " + EyeNewStatusText(p, c));   // (1.171)
        ImGui.PopTextWrapPos();
        return changed;
    }

    private const string EyeNewCost = "Cost: the iris is drawn once more in the G-buffer for each eye in view (a small draw, only its own "
        + "pixels); with any of the three on, one draw does all of them. No video memory.";

    /// <summary>(1.171) The new eye's options, last frame, in words.</summary>
    private static string EyeNewStatusText(Plugin p, Configuration c)
    {
        if (!c.EyePupils && !c.EyeCornea && !c.EyeDepth && !c.EyeGlow) return "Off.";
        if (!c.Enabled) return "Off (Lightwarden is off).";
        if (p.AddonMinorNow < EyesAddonMinor) return "Waiting for add-on 1.161.";
        if (!p.atmos.TryReadFace(out var r)) return "Waiting for the add-on.";
        if ((r.Status & 16u) != 0 || (r.Status & 131072u) != 0) return "Its shaders couldn't be made: see ReShade.log and Lightwarden-Face-errors.txt.";
        var parts = new System.Collections.Generic.List<string>();
        if (c.EyePupils)
            parts.Add((r.Status & 1024u) != 0 ? $"pupils at {r.PupilScale:0.00} of the game's size (the meter's key {r.PupilKey:0.0})"
                : (r.Status & 2048u) != 0 ? "pupils: no reading from Lightwarden's light meter (the Camera tab's metering, with Lightwarden's "
                    + "tonemap drawing), so the game's size" + (System.MathF.Abs(r.PupilScale - 1f) > 0.01f ? $" (on the way back: {r.PupilScale:0.00})" : "")
                : "pupils: waiting for the add-on");
        if (c.EyePupils || c.EyeDepth || c.EyeCornea)
            parts.Add((r.Status & 4096u) != 0 ? $"{r.EyeDraws} eye draw(s) given the new iris last frame" : "no eyes drawn last frame (none in view)");
        if ((r.Status & 8192u) != 0) parts.Add("an eye shader the add-on doesn't know (a game patch?) was left as the game's: " + ReportThis);
        if (c.EyeCornea)
            parts.Add((r.Status & 65536u) != 0 ? "the cornea: its target couldn't be made, or the G-buffer is of a kind it can't follow "
                    + "(see ReShade.log; " + ReportThis + ")"
                : (r.Status & 262144u) != 0 ? "the cornea: the sun's light buffers aren't the size or kind it expects, so it isn't drawn (" + ReportThis + ")"
                : (r.Status & 16384u) != 0 ? "the cornea: drawn at the sun's pass last frame"
                : "the cornea: no sun or moon pass with eyes in it last frame (indoors, or none in view)");
        if (c.EyeGlow) parts.Add((r.Status & 32768u) != 0 ? $"glow: {r.GlowDraws} eye draw(s) last frame" : "glow: no eyes drawn last frame");
        var s = string.Join("; ", parts);
        return char.ToUpperInvariant(s[0]) + s.Substring(1) + ".";
    }

    /// <summary>(1.128) The eyes, last frame, in words.</summary>
    private static string FaceStatusText(Plugin p, Configuration c)
    {
        if (!c.EyeLidShadow && !c.EyeWet && !c.EyeWhite) return "Off.";
        if (!c.Enabled) return "Off (Lightwarden is off).";
        if (p.AddonMinorNow < FaceAddonMinor) return "Waiting for add-on 1.127.";
        if (!p.atmos.TryReadFace(out var r)) return "Waiting for the add-on.";
        if ((r.Status & 16u) != 0) return "Its shaders couldn't be made: see ReShade.log and Lightwarden-Face-errors.txt.";
        var left = (r.Previews > 0 ? $" {r.Previews} eye draw(s) in a preview left as the game's." : "")
            + (r.Missing > 0 ? $" {r.Missing} eye draw(s) left alone: one of the game's buffers wasn't bound." : "");
        if (r.GBufferDraws == 0 && r.MaterialDraws == 0) return "On: no eyes drawn last frame (none in view, or all too small)." + left;
        return $"Drawn last frame: {r.GBufferDraws} eye draw(s) for the wet highlight, {r.MaterialDraws} for the lid shadow and the white." + left;
    }

    // ---- (1.130) Faces, stage 2: skin's highlights. Two options, each off by default; the same region's flags bits 6 and 7 and two
    // floats (add-on 1.129, face.hpp). The compare is the Characters tab's own; the view is the eyes' ("Show what each part touches").
    private const string SkinShineLights = "Which lights: the sun and the moon, and Lightwarden's lamps' own highlights (GI pages). The "
        + "game's own placed lamps and the indoor fake lights keep the game's 15 % (their passes aren't drawn again). The camera light's "
        + "highlight is made later, in the game's skin shader, and stays as it is.";

    private static bool DrawSkinShine(Plugin p, Configuration c)
    {
        var changed = false;
        Help("For close-ups. The game already gives skin a two-layer highlight, the mix films and Unreal use: 85 % broad and soft, 15 % "
            + "small and sharp, both from the skin texture's own gloss, so lips, the nose and the forehead shine most. What it doesn't do "
            + "is keep that shine out of creases. The Characters tab's Compare (above) shows the left half as the game draws it. The main view "
            + "only (not the character window or portraits).");
        var addonOk = p.AddonMinorNow >= SkinShineAddonMinor;
        if (!addonOk) ImGui.TextDisabled($"Needs add-on 1.129 (the game has {AddonVer(p.AddonMinorNow)}).");
        if (!addonOk) ImGui.BeginDisabled();

        changed |= ImGui.Checkbox("Sharper skin highlights##skinshine", ref c.SkinSharp);
        if (ImGui.IsItemHovered()) Ui.Tip("Moves more of skin's highlight into its small sharp layer: skin looks a little more moist, lips and nose tip stand out.\n\n" + SkinShineLights + "\n\nCost: under 0.03 ms with a face filling the screen (estimated).");
        if (c.SkinSharp)
        {
            ImGui.Indent();
            ImGui.SetNextItemWidth(220);
            changed |= ImGui.SliderFloat("Sharp layer's share##skinshine", ref c.SkinSharpShare, 0f, 60f, "%.0f %%");
            if (ImGui.IsItemHovered()) Ui.Tip("15: the game's own (nothing is drawn). Higher: more of the small sharp highlight. "
                + "Lower: softer, more matte skin. No cost.");
            ImGui.Unindent();
        }

        changed |= ImGui.Checkbox("No shine in creases##skinshine", ref c.SkinCrease);
        if (ImGui.IsItemHovered()) Ui.Tip("Dims skin's highlights where the ambient occlusion says it's closed in (nostrils, eye and mouth corners).\nCost: under "
            + "0.01 ms (estimated). Needs Lightwarden's ambient occlusion.");
        if (c.SkinCrease)
        {
            ImGui.Indent();
            ImGui.SetNextItemWidth(220);
            changed |= ImGui.SliderFloat("Strength##skincrease", ref c.SkinCreaseStrength, 0f, 1.5f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("1: as much as the game dims its sky reflection in creases. No cost.");
            ImGui.Unindent();
        }
        CompareBox("Show what each part touches##skinshine", ref p.faceView);
        if (ImGui.IsItemHovered()) Ui.Tip("The same switch as the eyes'. Skin the sharper highlights' pass draws on gets a blue-green "
            + "sheen (skin the sun or moon could light); creases show red, brighter where the shine is dimmed more. Not saved.\n\n"
            + "Cost: as the two options.");
        if (!addonOk) ImGui.EndDisabled();
        ImGui.PushTextWrapPos(0f);
        ImGui.TextDisabled(SkinShineStatusText(p, c));
        ImGui.PopTextWrapPos();
        return changed;
    }

    /// <summary>(1.130) Skin's highlights, last frame, in words.</summary>
    private static string SkinShineStatusText(Plugin p, Configuration c)
    {
        if (!c.SkinSharp && !c.SkinCrease) return "Off.";
        if (!c.Enabled) return "Off (Lightwarden is off).";
        if (p.AddonMinorNow < SkinShineAddonMinor) return "Waiting for add-on 1.129.";
        if (!p.atmos.TryReadFace(out var r)) return "Waiting for the add-on.";
        if ((r.Status & 256u) != 0) return "Its shaders couldn't be made: see ReShade.log and Lightwarden-Face-errors.txt.";
        var parts = new System.Collections.Generic.List<string>();
        if (c.SkinSharp)
            parts.Add(System.MathF.Abs(c.SkinSharpShare - 15f) < 0.2f && !p.faceView ? "sharper highlights: at 15 % nothing is drawn (the game's own)"
                : (r.Status & 32u) != 0 ? "sharper highlights: drawn at the sun's pass last frame"
                : "sharper highlights: no sun or moon pass last frame (indoors, or none in view)");
        if (c.SkinCrease)
            parts.Add((r.Status & 64u) != 0 ? "creases: drawn last frame"
                : (r.Status & 128u) != 0 ? "creases: waiting for Lightwarden's ambient occlusion (off, or not the screen's size)"
                : "creases: no skin in view last frame");
        if ((r.Status & 512u) != 0) parts.Add("the lamps' own highlights took them too");
        var s = string.Join("; ", parts);
        return char.ToUpperInvariant(s[0]) + s.Substring(1) + ".";
    }
}
