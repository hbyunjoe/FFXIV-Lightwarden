using System;
using System.Collections.Generic;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace Lightwarden;

internal static class SkyAirTable
{
    /// <summary>A weather's haze (x a clear day's), how much of its sky is one grey layer, and how much of ours it takes (0: the game's own sky).</summary>
    public static (float Haze, float Overcast, float Much) Of(int weather) => weather switch
    {
        1 or 91 => (1f, 0f, 1f),
        2 or 30 or 31 or 32 or 33 or 34 or 52 or 63 or 65 or 90 or 105 or 106 or 107 or 108 or 132 => (1.3f, 0f, 1f),
        3 or 21 or 139 or 140 => (2.5f, 0.65f, 0.8f),
        4 => (8f, 0.6f, 0.5f),
        5 => (1.3f, 0.1f, 1f),
        6 or 28 or 119 => (2f, 0.4f, 0.8f),
        7 or 62 or 64 => (4f, 0.8f, 0.6f),
        8 or 210 => (5f, 0.9f, 0.5f),
        9 or 57 or 58 or 88 or 203 or 204 => (4f, 0.85f, 0.4f),
        10 => (5f, 0.9f, 0.35f),
        11 or 12 => (10f, 0.2f, 0.3f),
        13 => (3f, 0f, 0.9f),
        14 or 26 => (4f, 0f, 0.9f),
        15 => (2f, 0.8f, 0.6f),
        16 => (3f, 0.9f, 0.4f),
        _ => (1f, 0f, 0f),
    };

    private static readonly HashSet<uint> Other = new() { 402, 818, 956, 959, 960, 1186, 1191, 1192 };
    /// <summary>A place with the earth's own sky (use: the game's kind of place; 60 is the stars').</summary>
    public static bool Natural(uint zone, uint use) => WeatherFx.OpenPlace(use) && use != 60 && !Other.Contains(zone);
}

public sealed partial class Plugin
{
    internal const uint SkyAirAddon = 30939;
    private Vector3 airNow;
    private uint airZone;

    /// <summary>Whether it is drawn in this place.</summary>
    private bool SkyAirHere(uint zone) => config.SkyAirNot.TryGetValue(zone.ToString(System.Globalization.CultureInfo.InvariantCulture), out var not)
        ? !not : SkyAirTable.Natural(zone, OvercastZoneUse(zone));

    /// <summary>Once a frame: amount, haze, overcast for the add-on (amount 0: none).</summary>
    private Vector4 StepSkyAir(bool inWorld, float dt)
    {
        var c = config;
        if (!c.SkyAir || !LwOn || AddonMinorNow < SkyAirAddon || !inWorld || !ovReadOk || !SkyAirHere(ovPlaceZone)) { airZone = 0; return default; }
        var (haze, over, much) = SkyAirTable.Of(ovWeather);
        var want = new Vector3(haze, over, much);
        if (airZone != ovPlaceZone) { airZone = ovPlaceZone; airNow = want; }
        else
        {
            if (much <= 0f) { want.X = airNow.X; want.Y = airNow.Y; }
            airNow += (want - airNow) * (1f - MathF.Exp(-Math.Clamp(dt, 0f, 0.25f) / 5f));
            if (much <= 0f && airNow.Z < 0.004f) airNow.Z = 0f;
        }
        static float In(float x, float lo, float hi) => float.IsFinite(x) ? Math.Clamp(x, lo, hi) : lo;
        return new Vector4(airNow.Z * In(c.SkyAirAmount, 0f, 1f), airNow.X * In(c.SkyAirHaze, 0f, 4f), airNow.Y, 0f);
    }

    /// <summary>Sky &amp; Fog tab, the sky's page (before the clouds).</summary>
    private static bool DrawSkyAir(Plugin p, Configuration c)
    {
        var changed = false;
        Ui.Heading("Sky colours##skyair");
        changed |= Ui.Checkbox("Sky colours from the sun's height and the weather##skyair", ref c.SkyAir);
        if (ImGui.IsItemHovered()) Ui.Tip("The game's sky is painted by hand for each hour. This works its colours out from how air, haze and ozone scatter the "
            + "sun's light: deep blue at noon, gold and pink at a low sun, the blue hour after it has set. The game's brightness and its nights stay, and fog, "
            + "clouds and water take the new colours too.\nCost: about 0.01 ms (a guess).");
        if (!c.SkyAir) return changed;
        ImGui.Indent();
        if (p.AddonMinorNow < SkyAirAddon) ImGui.TextDisabled(p.NeedsAddon);
        changed |= Ui.SliderFloat("How much##skyair", ref c.SkyAirAmount, 0f, 1f, "%.2f");
        if (ImGui.IsItemHovered()) Ui.Tip("0: the game's own sky. The weather has a say too: a storm keeps more of the game's.\nCost: none.");
        changed |= Ui.SliderFloat("Haze##skyair", ref c.SkyAirHaze, 0f, 4f, "%.2f");
        if (ImGui.IsItemHovered()) Ui.Tip("Against what the weather has. More: a paler sky and a wider glow round the sun.\nCost: none.");
        if (p.ovPlaceZone != 0)
        {
            var here = p.SkyAirHere(p.ovPlaceZone);
            var was = here;
            Ui.Checkbox("In this place##skyair", ref here);
            if (ImGui.IsItemHovered()) Ui.Tip("Kept for each place by itself. Off as it comes on the moon, in Ultima Thule, The Tempest, Labyrinthos, Azys Lla, "
                + "Solution Nine, Heritage Found and Living Memory, whose skies aren't the earth's.\nCost: none.");
            if (here != was) { c.SkyAirNot[p.ovPlaceZone.ToString(System.Globalization.CultureInfo.InvariantCulture)] = !here; changed = true; }
        }
        ImGui.TextDisabled(p.SkyAirText());
        ImGui.Unindent();
        return changed;
    }

    internal string SkyAirText()
    {
        if (!config.SkyAir) return "Off.";
        if (weatherFxBroken) return "Stopped for this session: see the log (/xllog), and " + ReportThis + ".";
        if (!LwOn) return "Lightwarden is off.";
        if (!ovReadOk) return "The weather can't be read now.";
        if (!SkyAirHere(ovPlaceZone)) return "Not in this place.";
        if (weatherFx.Air.X <= 0f) return "This weather keeps the game's own sky.";
        var said = weatherFx.AirSaid();
        return (said & 2u) != 0u ? "The add-on couldn't make it (ReShade.log)." : (said & 1u) != 0u
            ? $"Drawn now: {weatherFx.Air.X * 100f:0} %, haze {weatherFx.Air.Y:0.0}, overcast {weatherFx.Air.Z * 100f:0} %."
            : "The game draws a sky of one colour now, or none: nothing to do.";
    }
}
