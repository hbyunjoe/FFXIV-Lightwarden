using System;
using Dalamud.Bindings.ImGui;

namespace Lightwarden;

public sealed partial class Plugin
{
    internal const int PeakAddon = 40004;
    private static readonly string[] PeakColours = { "Red", "Green", "Blue", "White" };

    /// <summary>What the add-on gets for it.</summary>
    internal static uint FocusPeakWord(Configuration c, bool now)
    {
        if (!now || !c.GposePeak) return 0u;
        var much = float.IsFinite(c.GposePeakSense) ? Math.Clamp(c.GposePeakSense, 0f, 1f) : 0.5f;
        return 1u | (uint)Math.Clamp(c.GposePeakColour, 0, PeakColours.Length - 1) << 1 | (uint)MathF.Round(much * 255f) << 8;
    }
    private bool FocusPeakNow => LwOn && state == "GPose" && AddonMinorNow >= PeakAddon && picStep == PicStep.None && exrWaiting == 0;

    private string FocusPeakWhy()
    {
        if (atmos.TryReadStack(out var st) && (st.Status & 4u) != 0 && (st.Status & 64u) == 0) return "Lightwarden DoF is off in ReShade: turn it on to see it";
        var e = FxFrameStart() ? fx.Get(FxFinish) : null;
        if (e is { Loaded: true } && e.Techs.Count > 0 && fx.TryTech(FxFinish, e.Techs[0], out var on) && !on) return "Lightwarden Finish is off in ReShade: turn it on to see it";
        return "";
    }

    private sealed partial class BridgeWindow
    {
        private static bool DrawFocusPeak(Plugin p, Configuration c)
        {
            var changed = false;
            var old = p.AddonMinorNow < PeakAddon;
            ImGui.BeginDisabled(old);
            changed |= Ui.Checkbox("Focus peaking##gppeak", ref c.GposePeak);
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Draws the edges of what is in focus in a colour, for focusing by hand. Pictures, EXRs and stacks never have it.\n"
                + "Cost: about 0.1 ms while it shows.");
            if (c.GposePeak)
            {
                ImGui.SameLine();
                ImGui.SetNextItemWidth(90);
                var k = Math.Clamp(c.GposePeakColour, 0, PeakColours.Length - 1);
                if (Ui.Combo("##gppeakcolour", ref k, PeakColours, PeakColours.Length)) { c.GposePeakColour = k; changed = true; }
                if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Its colour: pick one the scene has little of.");
                ImGui.SameLine();
                ImGui.SetNextItemWidth(140);
                changed |= Ui.SliderFloat("Sensitivity##gppeak", ref c.GposePeakSense, 0f, 1f, "%.2f");
                if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Higher: fainter edges are drawn too.");
            }
            ImGui.EndDisabled();
            if (old) ImGui.TextDisabled(p.NeedsAddon);
            else if (c.GposePeak && p.state == "GPose" && p.FocusPeakWhy() is { Length: > 0 } why) NoteText(why + ".");
            return changed;
        }
    }
}
