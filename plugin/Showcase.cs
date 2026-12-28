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
    private bool gameOwnByPlace;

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
            gameOwnByPlace = config.Enabled && ActivityStops;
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
                + (p.gameOwnToggled || p.gameOwnHeldNow ? "" : ": " + (p.activityNow >= 0 ? ActivityQuality.Names[p.activityNow] : ActivityQuality.Names[ActivityQuality.Open])
                    + ": Off under \"Lightwarden in\" (Simple page)")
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
        var showing = p.GameOwnNow;
        if (showing) ImGui.PushStyleColor(ImGuiCol.Text, new System.Numerics.Vector4(1f, 0.75f, 0.2f, 1f));
        ImGui.TextWrapped(GameOwnStatusText(p, c));
        if (showing) ImGui.PopStyleColor();
        return changed;
    }
}
