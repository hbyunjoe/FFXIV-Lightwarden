// (1.111) "Sun and moon through gaps in the clouds" (add-on 1.110, sun_moon.hpp): the game dims its sun and moon by the weather
// (5 to 10 times in Clouds, Fog, Wind; the moon's glow to nothing), not by the clouds in front of them. With this on, the add-on draws
// them with a clear weather's brightness at least (x this slider and the weather's share below), covered by the cloud layer actually
// there. Sent in the clouds' flags word (bits 17 on, 18 compare, 24-31 the lift x 128).
using System;
using Dalamud.Bindings.ImGui;

namespace Lightwarden;

public sealed partial class Plugin
{
    public const uint SunMoonGapsAddonMinor = 210;

    /// <summary>How much of the lift a weather gets: 1 where clouds are what hides the sun (they then cover it where they are),
    /// 0 in a haze or a storm with no cloud layer to cover it (Fog, Dust Storms, Sandstorms, Hot Spells, Heat Waves, Blizzards) and in
    /// weathers not on the list: the game's own there.</summary>
    internal static float SunMoonShare(int weather) => weather switch
    {
        1 or 2 or 3 or 5 or 6 or 7 or 8 or 9 or 10 or 15 => 1f,
        _ => 0f,
    };

    private float sunMoonShareNow = -1f;
    private long sunMoonTick;

    /// <summary>The clouds' flags bits for it (0: off). The weather's share eases over the game's weather change (about 20 s).</summary>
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

    /// <summary>Sky & Fog tab, Clouds: the option.</summary>
    private static bool DrawSunMoonGaps(Plugin p, Configuration c)
    {
        var changed = false;
        var old = p.AddonMinorNow < SunMoonGapsAddonMinor;
        if (old) ImGui.BeginDisabled();
        changed |= ImGui.Checkbox("Sun and moon through gaps in the clouds##sunmoongaps", ref c.SunMoonGaps);
        if (old) ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("The sun and moon keep a clear sky's brightness, covered only by the clouds actually in front of them.\nCost: well "
            + "under 0.1 ms.");
        if (c.SunMoonGaps)
        {
            ImGui.Indent();
            ImGui.SetNextItemWidth(220f);
            changed |= ImGui.SliderFloat("Brightness through a gap##sunmoongaps", ref c.SunMoonGapsBright, 0f, 1.9f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("1: about as bright as a clear day's sun (and a clear night's moon glow). 0: the game's "
                + "dimmed sun and moon (only the cloud cover added).");
            changed |= CompareBox("Compare (left half the game's)##sunmoongaps", ref c.SunMoonGapsCompare);
            ImGui.Unindent();
        }
        return changed;
    }
}
