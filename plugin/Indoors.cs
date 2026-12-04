// (plugin 1.132) No outdoor air effects in inn rooms. Inn rooms are zones of their own, drawn like outdoor ones, so Lightwarden's
// weather fog, ground mists and blown sand or snow show up in them. By the zone's kind in the game's own table (TerritoryType's
// TerritoryIntendedUse: 2 an inn room; 14 a house's inside, private chambers, apartments and their lobbies, company workshops) the
// ticked groups are left out there, each eased over about a second (at once while a loading screen is up), and published as off once
// at nothing, so they cost nothing. The zone is the one the map is loaded for (ZoneNow), so a cutscene replayed from an inn's journal
// keeps its own zone's air. A zone's own choice (automatic / leave out / keep) is saved by the zone its settings go to. Plugin only: the
// add-on is told nothing new.
using System;
using System.Collections.Generic;
using Dalamud.Bindings.ImGui;

namespace Lightwarden;

public sealed partial class Plugin
{
    // how much of each group is kept now (1 all, 0 left out): 0 the weather's fog, mist and drift (and rolling mist, the mist's fluid),
    // 1 the low-ground mist and the fine ground fog, 2 sand and snow on the wind, 3 dust motes, 4 light shafts (the fog's shadow, the
    // haze, the lamps' shafts)
    private readonly float[] indoorKeep = { 1f, 1f, 1f, 1f, 1f };
    private float indoorRule;          // 0..1: how far the rule applies now (the room haze goes by it)
    private long indoorLastTs;
    private bool indoorStarted;
    private uint indoorZone, indoorUse = uint.MaxValue;
    private int indoorWhy;             // 0 not a zone the rule covers, 1 an inn room, 2 a housing interior, 3 this zone set to "leave out",
                                       // 4 covered but this zone set to "keep", 5 a housing interior with its tick off

    internal float IndoorKeep(int group) => group >= 0 && group < indoorKeep.Length ? indoorKeep[group] : 1f;
    /// <summary>Nothing of Lightwarden's fog is wanted here: every group that needs it is left out, and no motes are shown.</summary>
    internal bool IndoorFogOff => indoorRule >= 1f && indoorKeep[0] <= 0f && indoorKeep[1] <= 0f && indoorKeep[2] <= 0f && indoorKeep[4] <= 0f
        && !(config.Motes && indoorKeep[3] > 0f);
    /// <summary>The thin haze kept for the shafts while the weather's fog is left out (per km; 0: none now).</summary>
    internal float IndoorRoomHazeNow => indoorRule > 0f && config.IndoorOutWeather && !config.IndoorOutShafts
        ? Math.Clamp(float.IsFinite(config.IndoorRoomHaze) ? config.IndoorRoomHaze : 0f, 0f, 40f) * indoorRule * (1f - indoorKeep[0]) : 0f;

    internal static string ZoneKindText(uint use) => use switch
    {
        0 => "a town", 1 => "the open world", 2 => "an inn room", 3 => "a dungeon", 13 => "a housing ward",
        14 => "a housing interior (a house, chambers, an apartment, a workshop)", uint.MaxValue => "unknown",
        _ => $"kind {use} (not one this rule knows as indoors)",
    };

    /// <summary>This zone's own choice: 0 automatic, 1 leave out, 2 keep.</summary>
    internal int OutdoorAirChoice(uint settingsZone)
    {
        lock (settingsLock) return config.OutdoorAirZones.TryGetValue(settingsZone, out var v) ? Math.Clamp(v, 0, 2) : 0;
    }

    // once a frame, after the loaded map's zone is known and before anything is published
    private void IndoorFrame()
    {
        var now = System.Diagnostics.Stopwatch.GetTimestamp();
        var dt = indoorLastTs == 0 ? 0f : (float)((now - indoorLastTs) / (double)System.Diagnostics.Stopwatch.Frequency);
        indoorLastTs = now;
        if (!float.IsFinite(dt) || dt < 0f) dt = 0f;
        var zone = ZoneNow;
        var use = zoneMapInfo.TryGetValue(zone, out var info) ? info.Use : uint.MaxValue;
        var choice = state == "Not logged in" ? 0 : OutdoorAirChoice(SettingsZoneNow());
        var auto = use == 2 || (use == 14 && config.IndoorHousing);
        var apply = config.Enabled && state != "Not logged in" && (choice == 1 || (choice == 0 && auto));
        indoorWhy = choice == 1 ? 3 : auto ? (choice == 2 ? 4 : use == 2 ? 1 : 2) : use == 14 ? 5 : 0;
        // at once while nothing shows (a loading screen, the first frame); else over about a second
        var snap = !indoorStarted || state == "Loading" || state == "Not logged in";
        indoorStarted = true;
        indoorZone = zone; indoorUse = use;
        var step = snap ? 2f : Math.Min(dt, 0.25f) / 1.0f;
        var outs = new[] { config.IndoorOutWeather, config.IndoorOutGround, config.IndoorOutDust, config.IndoorOutMotes, config.IndoorOutShafts };
        for (var i = 0; i < indoorKeep.Length; ++i)
        {
            var target = apply && outs[i] ? 0f : 1f;
            indoorKeep[i] = target > indoorKeep[i] ? Math.Min(indoorKeep[i] + step, target) : Math.Max(indoorKeep[i] - step, target);
        }
        var rule = apply ? 1f : 0f;
        indoorRule = rule > indoorRule ? Math.Min(indoorRule + step, rule) : Math.Max(indoorRule - step, rule);
    }

    private static readonly string[] OutdoorAirChoices = { "Automatic", "Leave out", "Keep" };

    /// <summary>The zone's own choice, drawn in the Indoors box and under "This area".</summary>
    private static bool DrawOutdoorAirChoice(Plugin p, Configuration c, string id)
    {
        if (p.state == "Not logged in") { ImGui.TextDisabled("Outdoor air effects in this zone: not in the world right now."); return false; }
        var zone = p.SettingsZoneNow();
        var cur = p.OutdoorAirChoice(zone);
        var v = cur;
        ImGui.SetNextItemWidth(160);
        var changed = ImGui.Combo("Outdoor air effects in this zone##" + id, ref v, OutdoorAirChoices, OutdoorAirChoices.Length);
        if (ImGui.IsItemHovered()) Ui.Tip($"For {p.ZoneName(zone)} only. Automatic goes by the zone's kind; Leave out treats it as indoors; Keep never leaves them out. No cost.");
        if (changed && v != cur)
        {
            lock (p.settingsLock) { if (v == 0) c.OutdoorAirZones.Remove(zone); else c.OutdoorAirZones[zone] = v; }
            return true;
        }
        return false;
    }

    private static bool DrawIndoors(Plugin p, Configuration c)
    {
        var changed = false;
        Help("Inn rooms are zones of their own, drawn like the outdoors, so the weather's fog, the ground mists and the blown sand or snow "
            + "show up inside them. The ticked effects are left out there. The room is told by the kind the game's own zone table gives "
            + "it, not by a list; and by the zone whose map is loaded, so a cutscene replayed from the inn's journal keeps its own zone's "
            + "air. Effects ease out and in over about a second (at once behind a loading screen). An effect that is left out is "
            + "switched off entirely: it costs nothing.");
        ImGui.TextUnformatted("In inn rooms, leave out:");
        ImGui.Indent();
        changed |= ImGui.Checkbox("The weather's fog, mist and drift##indoor", ref c.IndoorOutWeather);
        if (ImGui.IsItemHovered()) Ui.Tip("With it go the rolling mist and the mist that moves round you. The game's own fog for the "
            + "room stays. Saves their whole cost there.");
        changed |= ImGui.Checkbox("The low-ground mist and the fine ground fog##indoor", ref c.IndoorOutGround);
        if (ImGui.IsItemHovered()) Ui.Tip("\"Mist gathers in low ground and over water\" and \"The fine ground fog\". Saves their whole "
            + "cost there.");
        changed |= ImGui.Checkbox("Sand and snow on the wind##indoor", ref c.IndoorOutDust);
        if (ImGui.IsItemHovered()) Ui.Tip("The streamers and the powder kicked up from the ground. Saves their whole cost there.");
        changed |= ImGui.Checkbox("Dust motes in the light##indoor", ref c.IndoorOutMotes);
        if (ImGui.IsItemHovered()) Ui.Tip("Off: motes stay, for window light. They need Lightwarden's fog pass, so with motes kept "
            + "that pass still runs in the room (its usual cost).");
        changed |= ImGui.Checkbox("Light shafts in the air##indoor", ref c.IndoorOutShafts);
        if (ImGui.IsItemHovered()) Ui.Tip("On: the fog's shadow, haze and lamp shafts are left out indoors too. With everything off, the fog pass stops in the "
            + "room.");
        if (c.IndoorOutWeather && !c.IndoorOutShafts)
        {
            ImGui.SetNextItemWidth(220);
            changed |= ImGui.SliderFloat("Room haze (per km)##indoor", ref c.IndoorRoomHaze, 0f, 40f, "%.1f");
            if (ImGui.IsItemHovered()) Ui.Tip("The least haze kept indoors so shafts still show (0: none). No extra cost.");
        }
        ImGui.Unindent();
        changed |= ImGui.Checkbox("Also in housing interiors and private chambers##indoor", ref c.IndoorHousing);
        if (ImGui.IsItemHovered()) Ui.Tip("The same for the game's \"housing interior\" kind: houses' insides, private chambers, "
            + "apartments and their lobbies, company workshops. Not the wards outside. No cost.");
        changed |= DrawOutdoorAirChoice(p, c, "indoorbox");
        ImGui.PushTextWrapPos(0f);
        ImGui.TextDisabled(IndoorStatusText(p, c));
        ImGui.PopTextWrapPos();
        return changed;
    }

    private static readonly string[] IndoorGroupNames = { "the weather's fog, mist and drift", "the low-ground mist and the fine ground fog",
        "sand and snow on the wind", "dust motes", "light shafts" };

    /// <summary>The zone's kind, and what is being left out, in words.</summary>
    internal static string IndoorStatusText(Plugin p, Configuration c)
    {
        if (!c.Enabled) return "Lightwarden is off.";
        if (p.state == "Not logged in") return "Not in the world right now.";
        var head = $"{p.ZoneName(p.indoorZone)} (zone {p.indoorZone}): {ZoneKindText(p.indoorUse)}. ";
        switch (p.indoorWhy)
        {
            case 0: return head + "Nothing is left out here.";
            case 4: return head + "This zone is set to \"Keep\": nothing is left out.";
            case 5: return head + "Nothing is left out (\"Also in housing interiors and private chambers\" is off).";
        }
        var why = p.indoorWhy == 3 ? "This zone is set to \"Leave out\". " : "";
        var gone = new List<string>();
        var going = new List<string>();
        for (var i = 0; i < IndoorGroupNames.Length; ++i)
        {
            if (p.indoorKeep[i] <= 0f) gone.Add(IndoorGroupNames[i]);
            else if (p.indoorKeep[i] < 1f) going.Add(IndoorGroupNames[i]);
        }
        var s = head + why + (gone.Count > 0 ? "Left out: " + string.Join("; ", gone) + "." : "No box is ticked: nothing is left out.");
        if (going.Count > 0) s += " Fading: " + string.Join("; ", going) + ".";
        if (p.IndoorFogOff) s += " Lightwarden's fog pass is off here (the game's own fog).";
        else if (p.IndoorRoomHazeNow > 0f) s += $" Room haze {p.IndoorRoomHazeNow:0.#} per km kept for the shafts.";
        return s;
    }
}
