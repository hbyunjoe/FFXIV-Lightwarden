using System;
using System.Runtime.InteropServices;
using Dalamud.Bindings.ImGui;

namespace Lightwarden;

public sealed unsafe partial class Plugin
{
    internal const int StarsAddon = 40084;
    private delegate* unmanaged<float, void> starsDoor;
    private float starsTold = 1f;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, EntryPoint = "GetModuleHandleW")] private static extern nint StarsModule(string name);

    /// <summary>Each frame update.</summary>
    private void StarsFrame()
    {
        var want = LwOn && float.IsFinite(config.Stars) ? Math.Clamp(config.Stars, 0f, 2f) : 1f;
        if (want == starsTold) return;
        if (starsDoor == null)
        {
            if (AddonMinorNow < StarsAddon) return;
            var m = StarsModule("Lightwarden.addon64");
            if (m == 0 || !NativeLibrary.TryGetExport(m, "LightwardenStars", out var f)) return;
            starsDoor = (delegate* unmanaged<float, void>)f;
        }
        starsDoor(want);
        starsTold = want;
    }
    private void StarsEnd() { if (starsDoor != null && starsTold != 1f) { starsDoor(1f); starsTold = 1f; } }

    /// <summary>Sky &amp; Weather, Sky.</summary>
    private static bool DrawStars(Plugin p, Configuration c)
    {
        Ui.Heading("Stars##stars");
        ImGui.SetNextItemWidth(220f);
        var changed = Ui.SliderFloat("Stars' brightness##stars", ref c.Stars, 0f, 2f, "%.2f", ImGuiSliderFlags.AlwaysClamp);
        if (ImGui.IsItemHovered()) Ui.Tip("1: as the game draws them. Lower it where a night made brighter turns them into lanterns: only the stars change, on the sky, in the glow round them and in the "
            + "water.\nCost: none to measure.");
        if (p.AddonMinorNow < StarsAddon) { ImGui.SameLine(); ImGui.TextDisabled("(" + p.NeedsAddon + ")"); }
        return changed;
    }
}
