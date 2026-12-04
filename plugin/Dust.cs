// (plugin 1.89) Sand and snow on the wind: the settings for the add-on's own particles (dust.hpp, dust_host.hpp; "go sand", Nov 19).
// The add-on draws streamers along the ground and powder at characters' feet at the fog pass; this side decides when (the weather),
// how much, the wind that carries them (the fog's own direction, the waves' weather level for its speed) and the tint, and writes them
// to Local\Lightwarden.Atmos.v1 3164-3223 each frame. The characters reach the add-on through the fluid's discs (FogFluid.cs writes
// them while either the fluid or this is on). The kind of ground: (1.94, add-on 1.93) the add-on notes where the game draws its own
// footprints (snow and sand), and powder and the share of streamers in every weather can go by that.
using System;
using System.Globalization;
using Dalamud.Bindings.ImGui;

namespace Lightwarden;

public sealed partial class Plugin
{
    internal const uint DustAddonMinor = 189;
    internal const uint DustSoftAddonMinor = 193;   // (1.94) the ground's kind by the game's footprints, the smaller size, the stronger powder
    internal bool DustAsked => LwOn && config.Fog && config.Dust && AddonMinorNow >= DustAddonMinor;

    /// <summary>The weather's share of streamers (the game's Weather sheet's ids): Wind 5, Gales 6, Dust Storms 11, Sandstorms 12, Snow 15,
    /// Blizzards 16. A first guess to tune by eye.</summary>
    internal static float DustShareOf(int weather) => weather switch { 5 => 0.5f, 6 => 1f, 11 => 0.8f, 12 => 1f, 15 => 0.15f, 16 => 1f, _ => 0f };
    internal static bool DustIsSnow(int weather) => weather is 15 or 16;
    internal static bool DustPowderWeather(int weather) => weather is 11 or 12 or 15 or 16;

    private float dustShare;
    private bool dustStarted, dustBroken;
    private long dustLastTs;

    // the frame update (after the waves' level was stepped): the settings to the add-on, also while off (it then knows a 1.89 plugin runs)
    private void DustFrame()
    {
        var now = System.Diagnostics.Stopwatch.GetTimestamp();
        var dt = dustLastTs == 0 ? 0f : (float)((now - dustLastTs) / (double)System.Diagnostics.Stopwatch.Frequency);
        dustLastTs = now;
        var known = ovReadOk && ovWeather > 0;
        var target = config.DustWhen == 1 ? 1f : known ? DustShareOf(ovWeather) : 0f;
        if (!dustStarted || !float.IsFinite(dustShare)) { dustShare = target; dustStarted = true; }
        else dustShare += (target - dustShare) * (1f - MathF.Exp(-Math.Clamp(float.IsFinite(dt) ? dt : 0f, 0f, 1f) / 2f));
        float keepD = IndoorKeep(2), keepM = IndoorKeep(3);   // (1.132) in an inn room: how much of the sand and snow, and of the motes, is kept
        var asked = DustAsked && !dustBroken && keepD > 0f;
        var snow = known && DustIsSnow(ovWeather);
        var soft = AddonMinorNow >= DustSoftAddonMinor;
        var powder = config.DustPowderWhen == 1 || (config.DustPowderWhen == 3 && soft) || (config.DustPowderWhen == 0 && known && DustPowderWeather(ovWeather));
        // (a weather with no streamers of its own says neither sand nor snow: there the wisps take the ground's own colour, paled)
        var tintGround = soft && !(known && DustShareOf(ovWeather) > 0f) && !snow;
        // the wind near the ground: the fog's own direction, 1.5 m/s in still air to 11.5 m/s at the waves' level 1 (Gales)
        var a = (float.IsFinite(config.FogWindDir) ? config.FogWindDir : 0f) * MathF.PI / 180f;
        var level = float.IsFinite(waterWaves.Level) ? Math.Clamp(waterWaves.Level, 0f, 1f) : 0.3f;
        var sp = 1.5f + 10f * level;
        var amount = float.IsFinite(config.DustAmount) ? Math.Clamp(config.DustAmount, 0f, 1f) : 0.5f;
        atmos.PublishDust(asked, config.DustMotion, powder && config.DustPowder > 0f, dustShare * keepD, config.DustPowder * keepD, config.DustSize, 3f,
            MathF.Sin(a) * sp, -MathF.Cos(a) * sp, config.DustOpacity, config.DustTint, snow ? 0xFFFFFFu : 0xC8E8FFu,   // (b g r: snow white, sand 255 232 200)
            (uint)(5000f + 45000f * amount), 1f,
            powderSoft: soft && config.DustPowderWhen == 3, baseShare: soft && config.DustWhen == 0 ? config.DustBase * keepD : 0f, baseSoft: config.DustBaseSoft,
            tintGround: tintGround,
            // (1.95) the air's three (Air.cs): each asked for on its own, the dust's box on or off
            sway: TreeSwayAsked, swayAmount: config.TreeSwayAmount, swayGusts: config.TreeSwayGusts,
            gameWind: LwOn && config.WindGame && AddonMinorNow >= AirAddonMinor, motes: MotesAsked && !dustBroken && keepM > 0f,
            moteAmount: config.MotesAmount * keepM, moteSize: config.MotesSizeMm * 0.001f, moteBright: config.MotesBright, sunNow: AirSunNow,
            swayHold: state == "GPose",
            fall: FallLeanAsked, fallAmount: config.FallLeanAmount, grass: GrassSwayAsked, grassAmount: config.GrassSwayAmount,   // (1.99)
            gusts: GrassGustsAsked, gustsAmount: config.GrassGustsStrength);   // (1.104.5)
    }

    /// <summary>The line under "Sand and snow on the wind".</summary>
    private static string DustStatusText(Plugin p, Configuration c)
    {
        if (!c.Dust) return "";
        if (!c.Enabled) return "Lightwarden is off.";
        if (!c.Fog) return "Needs Lightwarden's fog on: it is drawn at the fog's pass.";
        if (p.AddonMinorNow < DustAddonMinor) return "Needs the ReShade add-on 1.89.";
        var st = p.atmos.DustStatus;
        if ((st & 1u) == 0) return "The add-on hasn't answered yet.";
        if ((st & 8u) != 0) return "Its shaders failed to build (ReShade.log says why). Off until the game starts again.";
        var inv = CultureInfo.InvariantCulture;
        var share = "the weather's share now " + p.dustShare.ToString("0.00", inv);
        if ((st & 4u) == 0)
            return (st & 128u) != 0 ? "Asked for, but Lightwarden's fog didn't draw last frame (a menu, a loading screen, a place the fog leaves alone); " + share + "."
                : (st & 256u) != 0 ? "The fog pass had no depth or target to give it last frame." : "Waiting for the add-on.";
        var s = "Running (" + share + (p.dustShare < 0.01f && c.DustWhen == 0 ? ": no streamers in this weather" : "") + ")";
        s += (st & 32u) != 0 ? "; carried by the mist's fluid near you" : "; carried by the wind alone (the mist's fluid isn't running here)";
        if ((st & 2048u) != 0) s += (st & 1024u) != 0 ? "; snowy or sandy ground here (the game is drawing footprints)" : "; no snowy or sandy ground seen here";
        if ((st & 64u) == 0) s += "; the scene's colour couldn't be read (the tint alone)";
        if (c.DustMotion) s += (st & 16u) != 0 ? "; their motion written" : (st & 512u) != 0 ? "; their motion NOT written (the game's motion buffer wasn't found or doesn't fit)" : "; their motion not written last frame";
        return s + ". Frames so far: " + p.atmos.DustFrames.ToString(inv) + ".";
    }

    private static bool DrawDust(Plugin p, Configuration c)
    {
        var changed = false;
        ImGui.TextUnformatted("Sand and snow on the wind");
        changed |= ImGui.Checkbox("Sand and snow on the wind##dust", ref c.Dust);
        if (ImGui.IsItemHovered()) Ui.Tip("Lightwarden's own blowing sand and snow (up to 50,000 particles) in windy weathers, and powder kicked up at "
            + "feet.\nCost: about 0.1 ms. Needs Lightwarden's fog.");
        if (c.Dust)
        {
            ImGui.Indent();
            var st = DustStatusText(p, c);
            if (st.Length > 0) ImGui.TextDisabled(st);
            changed |= ImGui.SliderFloat("Amount##dust", ref c.DustAmount, 0f, 1f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("How many particles are in use: 5,000 at 0 to 50,000 at 1. The weather decides what share of them are out.");
            changed |= ImGui.SliderFloat("Size (m)##dust", ref c.DustSize, 0.005f, 0.4f, "%.3f", ImGuiSliderFlags.Logarithmic);
            if (ImGui.IsItemHovered()) Ui.Tip("A wisp's size, from 5 mm (grains) to 40 cm (puffs). Each is a soft round sprite, drawn out along its "
                + "way when it moves fast. Far off a small one is never drawn finer than a pixel: it thins out instead. Sizes under 3 cm need the "
                + "ReShade add-on 1.93.");
            changed |= ImGui.SliderFloat("Opacity##dust", ref c.DustOpacity, 0.02f, 1f, "%.2f");
            changed |= ImGui.SliderFloat("Paler than the ground##dust", ref c.DustTint, 0f, 1f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("0: the ground's own colour. 1: sand-white (white in Snow and Blizzards) at the ground's brightness.");
            var when = Math.Clamp(c.DustWhen, 0, 1);
            if (ImGui.Combo("Streamers##dustwhen", ref when, "By the weather\0Always (to look at them)\0")) { c.DustWhen = when; changed = true; }
            if (ImGui.IsItemHovered()) Ui.Tip("By the weather: Wind half, Gales all, Dust Storms most, Sandstorms all, Snow a few, Blizzards all; none in other "
                + "weathers. A first guess. The wind's direction is the fog's own (Atmosphere, \"Toward\"); its speed follows the waves' level for the weather.");
            if (c.DustWhen == 0)
            {
                changed |= ImGui.SliderFloat("In every weather##dust", ref c.DustBase, 0f, 0.5f, "%.2f");
                if (ImGui.IsItemHovered()) Ui.Tip("A share of streamers that is out in any weather (0.05 is a few wisps; Wind is 0.5).\nNeeds add-on 1.93.");
                changed |= ImGui.Checkbox("... only on snowy and sandy ground##dust", ref c.DustBaseSoft);
                if (ImGui.IsItemHovered()) Ui.Tip("On: that share appears only on ground where the game draws footprints (snow and sand). It starts with your first steps "
                    + "there.");
            }
            changed |= ImGui.SliderFloat("Powder at feet##dust", ref c.DustPowder, 0f, 5f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("Powder kicked up where you, your mount and nearby characters run (0 none, up to 5).\nNeeds \"The mist moves round "
                + "you\" or this box; over 1 needs add-on 1.93.");
            var pw = Math.Clamp(c.DustPowderWhen, 0, 3);
            if (ImGui.Combo("Powder##dustpowderwhen", ref pw, "By the weather (snow, dust and sand storms)\0Always\0Never\0Always, on snowy and sandy ground only\0")) { c.DustPowderWhen = pw; changed = true; }
            if (ImGui.IsItemHovered()) Ui.Tip("By the weather, or always on snowy and sandy ground (where the game draws footprints). " + "Needs add-on 1.93" + (p.AddonMinorNow < DustSoftAddonMinor && c.DustPowderWhen == 3 ? ": the one running now has no powder at this setting." : "."));
            changed |= ImGui.Checkbox("Write their motion for DLAA and frame generation##dust", ref c.DustMotion);
            if (ImGui.IsItemHovered()) Ui.Tip("Writes the dust's own motion into the game's motion buffer, so DLAA and frame generation don't smear it. Untick it if "
                + "you see ghosting round the dust.");
            if (ImGui.SmallButton("Reset##dust"))
            {
                c.DustAmount = Defaults.DustAmount; c.DustSize = Defaults.DustSize; c.DustOpacity = Defaults.DustOpacity; c.DustTint = Defaults.DustTint;
                c.DustWhen = Defaults.DustWhen; c.DustPowder = Defaults.DustPowder; c.DustPowderWhen = Defaults.DustPowderWhen; c.DustMotion = Defaults.DustMotion;
                c.DustBase = Defaults.DustBase; c.DustBaseSoft = Defaults.DustBaseSoft;
                changed = true;
            }
            ImGui.Unindent();
        }
        return changed;
    }
}
