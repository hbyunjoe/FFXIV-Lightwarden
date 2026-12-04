// (plugin 1.145, add-on 1.140) Snow, stage 0: the game's own falling snow, its flakes at my size and more of them.
// The game sizes a snowflake in whole pixels (close up and far off: two numbers its vertex shader 0x57990E4C reads from
// g_GeometryParam) and builds each flake's quad round its own centre. The add-on multiplies those two numbers at the snow's draws,
// in the same write as "Falling snow and rain lean more"; no shader is swapped. "Amount" draws each of the game's snow draws again
// with the flakes elsewhere along their fall. The settings ride in the fog's block (Local\Lightwarden.Atmos.v1, 124), written
// whether the fog is on or off; the status in the dust's word (bits 25-28).
//
// (plugin 1.146, add-on 1.141) Snow, stage 1: our own falling snow. In the game's snow weathers the add-on skips the game's snow
// draws and draws Lightwarden's own flakes once in their place (snowfall.hpp): a box of flakes round the camera that wraps on all
// sides, stepped on the GPU (fall, flutter, the wind, the mist's fluid near you), drawn with the game's own snow pixel shader, so the
// shelter under roofs (the game's roof map), the colour, the fade of a weather coming or going and the light from the fog (with
// "Rain and snow lit by the fog's light") are the game's and ours as before. This side sends the settings and the wind (the fog's own
// direction, the waves' weather level for its speed, as for the sand and snow on the wind) to Local\Lightwarden.Atmos.v1 1332-1379.
using System;
using Dalamud.Bindings.ImGui;

namespace Lightwarden;

public sealed partial class Plugin
{
    internal const uint GameSnowAddonMinor = 240;
    internal bool GameSnowAsked => LwOn && config.GameSnow && AddonMinorNow >= GameSnowAddonMinor;
    /// <summary>The fog block's word at 124: bit 0 on, bits 8-15 the size x 100, bits 16-23 the amount x 50.</summary>
    internal uint GameSnowWord
    {
        get
        {
            if (!GameSnowAsked) return 0u;
            var size = float.IsFinite(config.GameSnowSize) ? Math.Clamp(config.GameSnowSize, 0.2f, 1.5f) : 1f;
            var amount = float.IsFinite(config.GameSnowAmount) ? Math.Clamp(config.GameSnowAmount, 1f, 3f) : 1f;
            return 1u | ((uint)MathF.Round(size * 100f) << 8) | ((uint)MathF.Round(amount * 50f) << 16);
        }
    }

    private static string GameSnowStatusText(Plugin p, Configuration c)
    {
        if (!c.GameSnow) return "";
        if (!c.Enabled) return "Lightwarden is off.";
        if (p.AddonMinorNow < GameSnowAddonMinor) return "Needs the ReShade add-on 1.140.";
        var st = p.atmos.DustStatus;
        if ((st & (1u << 27)) == 0) return "The add-on hasn't answered yet.";
        var sized = (st & (1u << 25)) != 0;
        var more = (st & (1u << 26)) != 0;
        var bad = (st & (1u << 22)) != 0;
        string s;
        if (sized && more) s = "Running: the game's snowflakes sized and drawn again last frame";
        else if (sized) s = "Running: the game's snowflakes sized last frame";
        else if (more) s = "Running: the game's snow drawn again last frame";
        else if (MathF.Abs(c.GameSnowSize - 1f) < 0.005f && c.GameSnowAmount < 1.005f) s = "Size and amount are both 1: the game's own";
        else s = "No falling snow drawn last frame (nothing to change)";
        if (bad) s += "; something bound there didn't look right, left as it was (if this stays, " + ReportThis + ")";
        return s + ".";
    }

    private static bool DrawGameSnow(Plugin p, Configuration c)
    {
        var changed = false;
        changed |= ImGui.Checkbox("The game's snowflakes: my size and amount##gamesnow", ref c.GameSnow);
        if (ImGui.IsItemHovered()) Ui.Tip("The game's own snowflakes at your size and amount; everything else about them stays the game's.\nCost: none for size. "
            + "Needs add-on 1.140.");
        if (c.GameSnow)
        {
            ImGui.Indent();
            ImGui.TextDisabled(GameSnowStatusText(p, c));
            changed |= ImGui.SliderFloat("The game's snowflakes: size##gamesnow", ref c.GameSnowSize, 0.2f, 1.5f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("Flake size, 1 the game's. It moves in whole-pixel steps.\nCost: none.");
            changed |= ImGui.SliderFloat("The game's snowflakes: amount##gamesnow", ref c.GameSnowAmount, 1f, 3f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("Above 1, the game's snow is drawn again for more flakes.\nCost: well under 0.1 ms a step (estimated). Not tried in "
                + "game yet.");
            if (ImGui.SmallButton("Reset##gamesnow")) { c.GameSnowSize = Defaults.GameSnowSize; c.GameSnowAmount = Defaults.GameSnowAmount; changed = true; }
            ImGui.Unindent();
        }
        return changed;
    }

    // ---- (1.146) stage 1: our own falling snow
    internal const uint SnowFallAddonMinor = 241;
    internal const uint SnowLandAddonMinor = 243;   // (1.148) flakes land, stick and melt
    // ((1.190, the weather's audit X-E) the indoor-zones rule, as the rain's: where the weather's own air is left out, ours is not asked for)
    internal bool SnowFallAsked => LwOn && config.Fog && config.SnowFall && AddonMinorNow >= SnowFallAddonMinor && !snowBroken
        && IndoorKeep(0) > 0f;
    private bool snowBroken;

    // the frame update: the settings to the add-on, also while off (it then lets everything go)
    private void SnowFrame()
    {
        // the wind: the fog's own direction, 1.5 m/s in still air to 11.5 m/s at the waves' level 1 (as Dust.cs)
        var a = (float.IsFinite(config.FogWindDir) ? config.FogWindDir : 0f) * MathF.PI / 180f;
        var level = float.IsFinite(waterWaves.Level) ? Math.Clamp(waterWaves.Level, 0f, 1f) : 0.3f;
        var sp = 1.5f + 10f * level;
        atmos.PublishSnowfall(SnowFallAsked, config.SnowFallCompare, config.SnowFallTest,
            LwOn && config.WindGame && AddonMinorNow >= AirAddonMinor,
            config.SnowFallAmount, config.SnowFallSizeCm * 0.01f, config.SnowFallSpeed, config.SnowFallFlutter, config.SnowFallFar,
            (uint)Math.Clamp(config.SnowFallCap, 1000, 200000), config.SnowFallCarry, MathF.Sin(a) * sp, -MathF.Cos(a) * sp,
            // (1.148) flakes land, stick and melt (the add-on 1.143; an older one ignores these)
            melt: config.SnowFallLand && AddonMinorNow >= SnowLandAddonMinor ? Math.Clamp(config.SnowFallMelt, 0.2f, 3f) : 0f,
            landCap: (uint)Math.Clamp(config.SnowFallLandCap, 500, 20000), landMoving: config.SnowFallLandMoving,
            visibility: config.SnowFallVisibility);
    }

    private static string SnowFallStatusText(Plugin p, Configuration c)
    {
        if (!c.SnowFall) return "";
        if (!c.Enabled) return "Lightwarden is off.";
        if (!c.Fog) return "Needs Lightwarden's fog on (\"Light shafts in the fog\"): the flakes are moved at its pass. The game's own snow shows.";
        if (p.AddonMinorNow < SnowFallAddonMinor) return "Needs the ReShade add-on 1.141. The game's own snow shows.";
        if (p.snowBroken) return "It failed in the plugin (the log says why): off for this session. The game's own snow shows.";
        if (p.IndoorKeep(0) <= 0f) return "Left out here by the indoor rule (an inn room or a zone set to leave the weather out).";   // (1.190)
        var st = p.atmos.SnowfallStatus;
        if ((st & 1u) == 0) return "The add-on hasn't answered yet.";
        if ((st & 4u) != 0) return "Its shaders failed to build (ReShade.log says why). The game's own snow shows; off until the game starts again.";
        if ((st & 2u) == 0) return "Starting...";
        if ((st & 16u) == 0) return "No snow falling here now (the game drew none last frame): nothing to replace.";
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        var sk = p.atmos.SnowfallSkipped;
        var per = (sk >> 16).ToString(inv);
        if ((st & 32u) == 0)
        {
            var why = (st & 8u) == 0 ? "Lightwarden's fog didn't draw last frame (a menu, a debug view, a place the fog leaves alone)"
                : (st & 256u) != 0 ? "the game bound no roof map for its snow (no shelter to go by)"
                : (st & 512u) != 0 ? "the game drew its snow into another picture than the scene"
                : "the add-on is waiting for a frame";
            return "The game is drawing snow (" + per + " flakes a box), but " + why + ": the game's own snow shows.";
        }
        var s = "Running: " + p.atmos.SnowfallAlive.ToString("N0", inv) + " flakes" + ((st & 2048u) != 0 ? " (at the cap)" : "")
            + "; the game's " + (sk & 0xFFFFu).ToString(inv) + " snow draws skipped (" + per + " flakes a box)"
            + "; shelter: the game's roof map"
            + ((st & 1024u) != 0 ? "; lit by the fog's light" : "; the game's own colour (\"Rain and snow lit by the fog's light\" isn't drawing)")
            + ((st & 64u) != 0 ? "; the mist's fluid moves them near you" : "; the wind alone (the mist's fluid isn't running here)")
            + ((st & 128u) != 0 ? "; along the game's wind" : c.WindGame ? "; the game's wind not seen this frame (the last one kept)" : "; along your own wind")
            + "; " + (p.atmos.SnowfallUs / 1000.0).ToString("0.00", inv) + " ms of CPU";
        if (c.SnowFallLand)
            s += p.AddonMinorNow < SnowLandAddonMinor ? "; landing needs the ReShade add-on 1.143"
                : (st & 16384u) == 0 ? "; none land this frame (waiting for a frame's depth and the roof map)"
                : "; landed now: " + p.atmos.SnowfallLanded.ToString("N0", inv) + ((st & 32768u) != 0 ? "" : " (the game's motion wasn't found: on still things only)");
        if ((st & 4096u) != 0) s += "; COMPARE: the left half is the game's own";
        if ((st & 8192u) != 0) s += "; TEST VIEW: green in the open, red hidden by the roof map, blue past the map";
        return s + ".";
    }

    private static bool DrawSnowFall(Plugin p, Configuration c)
    {
        var changed = false;
        ImGui.TextUnformatted("Falling snow");
        changed |= ImGui.Checkbox("Our own falling snow (in the place of the game's)##snowfall", ref c.SnowFall);
        if (ImGui.IsItemHovered()) Ui.Tip("Lightwarden's own snowflakes in the game's snow weathers: they fall, sway and drift with the wind, none under "
            + "roofs.\nCost: about 0.15-0.3 ms at 50,000 (estimated). Needs Lightwarden's fog and add-on 1.141.");
        if (!c.SnowFall) return changed;
        ImGui.Indent();
        var st = SnowFallStatusText(p, c);
        if (st.Length > 0) ImGui.TextWrapped(st);
        changed |= ImGui.SliderFloat("Amount##snowfall", ref c.SnowFallAmount, 0.25f, 16f, "%.2f", ImGuiSliderFlags.Logarithmic);
        if (ImGui.IsItemHovered()) Ui.Tip("Times the game's own flakes per cubic metre; 2 to start. Never more than \"Most flakes\".");
        // (1.179, add-on 1.168) the flakes' opacity
        changed |= ImGui.SliderFloat("Visibility##snowfall", ref c.SnowFallVisibility, 0.25f, 4f, "%.2f", ImGuiSliderFlags.Logarithmic);
        if (ImGui.IsItemHovered()) Ui.Tip("How opaque each flake is. 1 = as the game's own snow, which is faint; 2 to 3 makes it plain to see. Works "
            + "while \"Rain and snow lit by the fog's light\" is on (Fog tab): the flakes are drawn with Lightwarden's copy of the game's snow "
            + "shader then.\nCost: none.");
        if (p.AddonMinorNow < FallVisAddonMinor) { ImGui.SameLine(); ImGui.TextDisabled($"(needs the ReShade add-on 1.168; this one is {AddonVer(p.AddonMinorNow)})"); }
        changed |= ImGui.SliderFloat("Size (cm)##snowfall", ref c.SnowFallSizeCm, 0.4f, 8f, "%.1f", ImGuiSliderFlags.Logarithmic);
        if (ImGui.IsItemHovered()) Ui.Tip("A flake's size in the world (cm). Near flakes stop growing at about 11 pixels.\nCost: none.");
        changed |= ImGui.SliderFloat("Speed##snowfall", ref c.SnowFallSpeed, 0.3f, 3f, "%.2f");
        if (ImGui.IsItemHovered()) Ui.Tip("How fast they fall: 1 = about 1.1 m/s (each flake between 0.7 and 1.3 of it). Cost: none.");
        changed |= ImGui.SliderFloat("Flutter##snowfall", ref c.SnowFallFlutter, 0f, 3f, "%.2f");
        if (ImGui.IsItemHovered()) Ui.Tip("The sway from side to side as a flake falls, and the small gusts a few metres across that push "
            + "them about. 0: straight lines. Cost: none.");
        changed |= ImGui.SliderFloat("Carried by the wind##snowfall", ref c.SnowFallCarry, 0f, 1f, "%.2f");
        if (ImGui.IsItemHovered()) Ui.Tip("How much of the wind's speed the flakes take: at 1 they go fully with it, at 0.3 a quiet snowfall leans about 25 "
            + "degrees.\nCost: none.");
        changed |= ImGui.SliderFloat("How far (m)##snowfall", ref c.SnowFallFar, 10f, 40f, "%.0f");
        if (ImGui.IsItemHovered()) Ui.Tip("How far from the camera the flakes reach; they fade out over the last third. The game's roof map "
            + "reaches 30 m: farther flakes can't be sheltered (they are a pixel or less there). A larger reach spreads the same number of "
            + "flakes thinner once the cap is reached.");
        changed |= ImGui.SliderInt("Most flakes##snowfall", ref c.SnowFallCap, 5000, 200000);
        if (ImGui.IsItemHovered()) Ui.Tip("The cap on the flakes drawn. 50,000 to start. Cost: the GPU time goes with the flakes drawn "
            + "(estimated 0.15 to 0.3 ms at 50,000; not measured yet).");
        // (1.148) flakes land, stick for a moment and melt
        changed |= ImGui.Checkbox("Flakes land, stick and melt##snowfall", ref c.SnowFallLand);
        if (ImGui.IsItemHovered()) Ui.Tip("Flakes within 10 m land on surfaces you can see, lie flat and melt away.\nCost: about 0.03-0.08 ms (estimated). Needs "
            + "add-on 1.143.");
        if (c.SnowFallLand)
        {
            ImGui.Indent();
            changed |= ImGui.SliderFloat("Melts in (s)##snowfall", ref c.SnowFallMelt, 0.2f, 3f, "%.1f");
            if (ImGui.IsItemHovered()) Ui.Tip("How long a landed flake lies before it is gone; it fades over its last third. Cost: none.");
            changed |= ImGui.SliderInt("Most landed at once##snowfall", ref c.SnowFallLandCap, 500, 20000);
            if (ImGui.IsItemHovered()) Ui.Tip("Once this many lie, no more land until some have melted, so heavy snow doesn't speckle "
                + "everything. 3,000 to start. Cost: none to speak of.");
            changed |= ImGui.Checkbox("Also on characters and other moving things##snowfall", ref c.SnowFallLandMoving);
            if (ImGui.IsItemHovered()) Ui.Tip("Flakes landed on moving things (you, a mount) are carried along with them. Untick if they crawl or flicker.\nCost: "
                + "none more.");
            ImGui.Unindent();
        }
        changed |= ImGui.Checkbox("Compare (left half: the game's own snow)##snowfall", ref c.SnowFallCompare);
        if (ImGui.IsItemHovered()) Ui.Tip("The game's own snow in the left half of the picture (at your size above; its amount setting "
            + "isn't applied there), Lightwarden's in the right half. Costs the game's snow draws again while on.");
        changed |= ImGui.Checkbox("Test view: the shelter##snowfall", ref c.SnowFallTest);
        if (ImGui.IsItemHovered()) Ui.Tip("Test view: flakes in green in the open, red under the roof map, blue past it.");
        if (ImGui.SmallButton("Reset##snowfall"))
        {
            c.SnowFallAmount = Defaults.SnowFallAmount; c.SnowFallSizeCm = Defaults.SnowFallSizeCm; c.SnowFallSpeed = Defaults.SnowFallSpeed;
            c.SnowFallVisibility = Defaults.SnowFallVisibility;
            c.SnowFallFlutter = Defaults.SnowFallFlutter; c.SnowFallCarry = Defaults.SnowFallCarry; c.SnowFallFar = Defaults.SnowFallFar;
            c.SnowFallCap = Defaults.SnowFallCap; c.SnowFallCompare = false; c.SnowFallTest = false;
            c.SnowFallMelt = Defaults.SnowFallMelt; c.SnowFallLandCap = Defaults.SnowFallLandCap; c.SnowFallLandMoving = Defaults.SnowFallLandMoving;
            changed = true;
        }
        ImGui.Unindent();
        return changed;
    }
}
