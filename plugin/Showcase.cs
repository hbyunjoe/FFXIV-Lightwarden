using System;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Keys;

namespace Lightwarden;

public sealed partial class Plugin
{
    internal const uint GameOwnAddonMinor = 247;
    private bool gameOwnToggled, gameOwnHeldNow, gameOwnKeyWas;
    private DateTime gameOwnSince = DateTime.MinValue, gameOwnBackSince = DateTime.MinValue;
    /// <summary>"The game's own picture" is showing now.</summary>
    internal bool GameOwnNow => config.Enabled && (gameOwnToggled || gameOwnHeldNow || gameOwnByPlace);
    /// <summary>Lightwarden's part of the picture is wanted.</summary>
    internal bool LwOn => config.Enabled && !(gameOwnToggled || gameOwnHeldNow || gameOwnByPlace);

    internal enum RunPlace { World, Duty, Cutscene, Gpose }
    private RunPlace runPlace = RunPlace.World, runPlaceNext = RunPlace.World;
    private DateTime runPlaceNextSince = DateTime.MinValue;
    private bool runPlaceFade, gameOwnByPlace;
    private const double RunPlaceSettle = 0.25;

    private RunPlace RunPlaceSeen()
    {
        if (!Client.IsLoggedIn) return RunPlace.World;
        if (Client.IsGPosing) return RunPlace.Gpose;
        if (Conditions[ConditionFlag.WatchingCutscene] || Conditions[ConditionFlag.WatchingCutscene78]
            || Conditions[ConditionFlag.OccupiedInCutSceneEvent]) return RunPlace.Cutscene;
        if (Conditions[ConditionFlag.BoundByDuty] || Conditions[ConditionFlag.BoundByDuty56]
            || Conditions[ConditionFlag.BoundByDuty95] || Client.IsPvPExcludingDen) return RunPlace.Duty;
        return RunPlace.World;
    }

    private bool RunsIn(RunPlace place) => place switch
    {
        RunPlace.Gpose => config.RunInGpose,
        RunPlace.Cutscene => config.RunInCutscenes,
        RunPlace.Duty => config.RunInDuties,
        _ => config.RunInWorld,
    };

    /// <summary>The place now and whether its box asks for the game's own picture (each framework update, with the hotkey).</summary>
    private void RunPlaceUpdate()
    {
        var fade = Client.IsLoggedIn && (Conditions[ConditionFlag.BetweenAreas] || Conditions[ConditionFlag.BetweenAreas51]);
        if (!fade)
        {
            var seen = RunPlaceSeen();
            var t = DateTime.UtcNow;
            var none = DateTime.MinValue;
            if (seen == runPlace) runPlaceNextSince = none;
            else if (runPlaceFade) { runPlace = seen; runPlaceNextSince = none; }
            else if (seen != runPlaceNext || runPlaceNextSince == none) { runPlaceNext = seen; runPlaceNextSince = t; }
            else if ((t - runPlaceNextSince).TotalSeconds >= RunPlaceSettle) { runPlace = seen; runPlaceNextSince = none; }
        }
        runPlaceFade = fade;
        gameOwnByPlace = config.Enabled && !RunsIn(runPlace);
    }

    private static string RunPlaceWhy(RunPlace place) => place switch
    {
        RunPlace.Gpose => ": GPose is unticked",
        RunPlace.Cutscene => ": Cutscenes is unticked",
        RunPlace.Duty => ": Duties is unticked",
        _ => ": Open world is unticked",
    };

    /// <summary>The framework update.</summary>
    private void GameOwnUpdate()
    {
        try
        {
            var was = GameOwnNow;
            var key = config.GameOwnKey;
            if (key <= 0) { gameOwnKeyWas = false; gameOwnHeldNow = false; }
            else
            {
                var mods = config.GameOwnKeyMods;
                var down = Keys[(VirtualKey)key] && Keys[VirtualKey.CONTROL] == ((mods & 1) != 0) && Keys[VirtualKey.SHIFT] == ((mods & 2) != 0)
                           && Keys[VirtualKey.MENU] == ((mods & 4) != 0);
                if (config.GameOwnHold) gameOwnHeldNow = down;
                else { gameOwnHeldNow = false; if (down && !gameOwnKeyWas) gameOwnToggled = !gameOwnToggled; }
                gameOwnKeyWas = down;
            }
            if (!config.Enabled) { gameOwnToggled = false; gameOwnHeldNow = false; }
            RunPlaceUpdate();
            var now = GameOwnNow;
            if (now && !was) gameOwnSince = DateTime.UtcNow;
            if (!now && was) gameOwnBackSince = DateTime.UtcNow;
        }
        catch (Exception ex)
        {
            gameOwnToggled = false; gameOwnHeldNow = false; gameOwnByPlace = false;
            Log.Warning($"Lightwarden: the game's own picture's hotkey or place: {ex.Message}");
        }
    }

    private static string GameOwnStatusText(Plugin p, Configuration c)
    {
        if (!c.Enabled) return "Lightwarden is off: this is the game's own picture already.";
        var fxNote = p.AddonMinorNow < GameOwnAddonMinor ? " ReShade's effects stay on: that part needs the ReShade add-on 1.147." : "";
        if (p.GameOwnNow)
            return "SHOWING THE GAME'S OWN PICTURE (whole picture"
                + (p.gameOwnToggled || p.gameOwnHeldNow ? "" : RunPlaceWhy(p.runPlace))
                + "). Lightwarden's passes, its lighting changes and ReShade's effects are off." + fxNote
                + " The game's exposure takes a second or two to settle after the switch.";
        var back = (DateTime.UtcNow - p.gameOwnBackSince).TotalSeconds;
        return "Showing Lightwarden's picture (whole picture)." + (back < 3.0 ? " Just switched back: the GI, the AO and the exposure settle over about a second." : "") + fxNote;
    }

    /// <summary>Its row at the top of the window (under "Enable Lightwarden").</summary>
    private static bool DrawGameOwn(Plugin p, Configuration c)
    {
        var changed = false;
        var on = p.gameOwnToggled;
        if (Ui.Checkbox("The game's own picture##gameown", ref on))
        {
            var was = p.GameOwnNow;
            p.gameOwnToggled = on && c.Enabled;
            if (p.GameOwnNow && !was) p.gameOwnSince = DateTime.UtcNow;
            if (!p.GameOwnNow && was) p.gameOwnBackSince = DateTime.UtcNow;
        }
        if (ImGui.IsItemHovered()) Ui.Tip("For before-and-after shots: the whole picture is the game's own, with every Lightwarden pass and ReShade effect off. "
            + "Untick and it's back at once.\nCost: none.");
        ImGui.SameLine();
        changed |= FxKeyRow("Key##gameown", ref c.GameOwnKey, ref c.GameOwnKeyMods,
            "The key for \"The game's own picture\", unset at first. It works with no window open. Pick the modifiers that must be held "
            + "with it (only those). Keys pressed while typing in the chat count too, so a modifier is wise.");
        if (c.GameOwnKey != 0)
        {
            ImGui.SameLine();
            changed |= Ui.Checkbox("Only while held##gameown", ref c.GameOwnHold);
            if (ImGui.IsItemHovered()) Ui.Tip("Ticked: the game's own picture shows only while the key is held down. Unticked: each press "
                + "switches it on or off.");
        }
        ImGui.TextUnformatted("Lightwarden in:");
        if (ImGui.IsItemHovered()) Ui.Tip("Where Lightwarden draws. Untick a place and you get the game's own picture there "
            + "(as with the box above), and Lightwarden comes back by itself when you leave it. Most of its graphics memory "
            + "is given back after a couple of seconds there, and the GI and the exposure settle over about a second on the "
            + "way back.\nCost: none; an unticked place saves Lightwarden's GPU time there.");
        ImGui.SameLine();
        changed |= RunInBox("Open world##runin", ref c.RunInWorld,
            "Everywhere that isn't a duty, a cutscene or GPose, the title screen too.");
        ImGui.SameLine();
        changed |= RunInBox("Duties##runin", ref c.RunInDuties,
            "Dungeons, trials, raids, PvP, field operations and other duties, from entering until you leave, in combat or "
            + "not (queueing doesn't count). A cutscene or GPose there follows its own box.");
        ImGui.SameLine();
        changed |= RunInBox("Cutscenes##runin", ref c.RunInCutscenes, "Cutscenes everywhere, those in duties too.");
        ImGui.SameLine();
        changed |= RunInBox("GPose##runin", ref c.RunInGpose,
            "GPose wherever you open it. Tick only this one for Lightwarden in GPose alone.");
        var showing = p.GameOwnNow;
        if (showing) ImGui.PushStyleColor(ImGuiCol.Text, new System.Numerics.Vector4(1f, 0.75f, 0.2f, 1f));
        ImGui.TextWrapped(GameOwnStatusText(p, c));
        if (showing) ImGui.PopStyleColor();
        return changed;
    }

    private static bool RunInBox(string label, ref bool v, string tip)
    {
        var changed = Ui.Checkbox(label, ref v);
        if (ImGui.IsItemHovered()) Ui.Tip(tip + "\nUnticked: the game's own picture there.\nCost: none.");
        return changed;
    }
}
