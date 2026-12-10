using System;
using Dalamud.Bindings.ImGui;

namespace Lightwarden;

public sealed partial class Plugin
{
    public const uint SunMoonGapsAddonMinor = 210;

    /// <summary>How much of the lift a weather gets.</summary>
    internal static float SunMoonShare(int weather) => weather switch
    {
        1 or 2 or 3 or 5 or 6 or 7 or 8 or 9 or 10 or 15 => 1f,
        _ => 0f,
    };

    private float sunMoonShareNow = -1f;
    private long sunMoonTick;

    /// <summary>The clouds' flags bits for it (0: off).</summary>
    internal uint SunMoonGapsBits()
    {
        if (!LwOn || !config.SunMoonGaps || AddonMinorNow < SunMoonGapsAddonMinor) { sunMoonShareNow = -1f; return 0u; }
        var want = ovReadOk && ovWeather > 0 ? SunMoonShare(ovWeather) : 1f;
        var now = Environment.TickCount64;
        if (sunMoonShareNow < 0f) sunMoonShareNow = want;
        else
        {
            var dt = Math.Clamp((now - sunMoonTick) / 1000f, 0f, 1f);
            var step = dt / Clouds.EaseSeconds;
            sunMoonShareNow = sunMoonShareNow < want ? Math.Min(want, sunMoonShareNow + step) : Math.Max(want, sunMoonShareNow - step);
        }
        sunMoonTick = now;
        var k = Math.Clamp(float.IsFinite(config.SunMoonGapsBright) ? config.SunMoonGapsBright : 1f, 0f, 1.99f) * sunMoonShareNow;
        var b = (uint)Math.Clamp(MathF.Round(k * 128f), 0f, 255f);
        return (1u << 17) | (config.SunMoonGapsCompare ? 1u << 18 : 0u) | (b << 24);
    }

    /// <summary>Sky & Fog tab, Clouds.</summary>
    private static bool DrawSunMoonGaps(Plugin p, Configuration c)
    {
        var changed = false;
        var old = p.AddonMinorNow < SunMoonGapsAddonMinor;
        if (old) ImGui.BeginDisabled();
        changed |= Ui.Checkbox("Sun and moon through gaps in the clouds##sunmoongaps", ref c.SunMoonGaps);
        if (old) ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("The sun and moon keep a clear sky's brightness, covered only by the clouds actually in front of them.\nCost: well "
            + "under 0.1 ms.");
        if (c.SunMoonGaps)
        {
            ImGui.Indent();
            ImGui.SetNextItemWidth(220f);
            changed |= Ui.SliderFloat("Brightness through a gap##sunmoongaps", ref c.SunMoonGapsBright, 0f, 1.9f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("1: about as bright as a clear day's sun (and a clear night's moon glow). 0: the game's "
                + "dimmed sun and moon (only the cloud cover added).");
            changed |= CompareBox("Compare (left half the game's)##sunmoongaps", ref c.SunMoonGapsCompare);
            ImGui.Unindent();
        }
        return changed;
    }
}
