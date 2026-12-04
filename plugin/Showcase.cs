// (plugin 1.152, add-on 1.147) Showcase, stage 1: "The game's own picture". A switch that is not saved, with a hotkey (toggle, or
// only while held): while on, everything of Lightwarden's that is in the picture is asked off, the way "Enable Lightwarden" asks it
// off, and comes back as it was when the switch goes off. It differs from unticking "Enable Lightwarden" in what it leaves alone,
// so that coming back is at once:
//   - left as they are (not in the picture, or slow to come back): the shadow maps' size and fit and the game's lamp maps' size (the
//     game rebuilds its maps when they change), the baked lamps (kept published; nothing reads them meanwhile), wet and snow's
//     levels (they keep running; only their drawing is off), the indoor rule's easing, HDR output and the UI's paper white, the
//     10-bit output, the stacked GPose shots, and everything that is not in the picture (feet, the speaker and focus tools).
//   - asked off: every pass and shader of Lightwarden's (the same flags the master switch clears), the changes to the game's own
//     lighting values (ambient, night, sun and moon, fill, camera light, fake highlights, lamp edits, the true sun angle), the game's
//     own blur and glare as the game has them, and (the add-on, scene_flags bit 3) ReShade's effects: none are drawn.
// The add-on is told with one bit (the shadow block's scene_flags bit 3); an older add-on ignores it (ReShade's effects stay on then).
using System;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Keys;

namespace Lightwarden;

public sealed partial class Plugin
{
    internal const uint GameOwnAddonMinor = 247;
    private bool gameOwnToggled, gameOwnHeldNow, gameOwnKeyWas;
    private DateTime gameOwnSince = DateTime.MinValue, gameOwnBackSince = DateTime.MinValue;
    /// <summary>"The game's own picture" is showing now (not saved; off at every start).</summary>
    internal bool GameOwnNow => config.Enabled && (gameOwnToggled || gameOwnHeldNow);
    /// <summary>Lightwarden's part of the picture is wanted: the master switch on and "The game's own picture" off.</summary>
    internal bool LwOn => config.Enabled && !(gameOwnToggled || gameOwnHeldNow);

    /// <summary>The framework update: the hotkey (works with no window open).</summary>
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
            var now = GameOwnNow;
            if (now && !was) gameOwnSince = DateTime.UtcNow;
            if (!now && was) gameOwnBackSince = DateTime.UtcNow;
        }
        catch (Exception ex) { gameOwnToggled = false; gameOwnHeldNow = false; Log.Warning($"Lightwarden: the game's own picture's hotkey: {ex.Message}"); }
    }

    private static string GameOwnStatusText(Plugin p, Configuration c)
    {
        if (!c.Enabled) return "Lightwarden is off: this is the game's own picture already.";
        var fxNote = p.AddonMinorNow < GameOwnAddonMinor ? " ReShade's effects stay on: that part needs the ReShade add-on 1.147." : "";
        if (p.GameOwnNow)
            return "SHOWING THE GAME'S OWN PICTURE (whole picture). Lightwarden's passes, its lighting changes and ReShade's effects are off."
                + fxNote + " The game's exposure takes a second or two to settle after the switch.";
        var back = (DateTime.UtcNow - p.gameOwnBackSince).TotalSeconds;
        return "Showing Lightwarden's picture (whole picture)." + (back < 3.0 ? " Just switched back: the GI, the AO and the exposure settle over about a second." : "") + fxNote;
    }

    /// <summary>Its row at the top of the window (under "Enable Lightwarden").</summary>
    private static bool DrawGameOwn(Plugin p, Configuration c)
    {
        var changed = false;
        var on = p.gameOwnToggled;
        if (ImGui.Checkbox("The game's own picture##gameown", ref on))
        {
            var was = p.GameOwnNow;
            p.gameOwnToggled = on && c.Enabled;
            if (p.GameOwnNow && !was) p.gameOwnSince = DateTime.UtcNow;
            if (!p.GameOwnNow && was) p.gameOwnBackSince = DateTime.UtcNow;
        }
        if (ImGui.IsItemHovered()) Ui.Tip("For before-and-after shots: the whole picture is the game's own, with every Lightwarden pass and ReShade effect off. "
            + "Untick and it's back at once.\nCost: none. Needs add-on 1.147.");
        ImGui.SameLine();
        changed |= FxKeyRow("Key##gameown", ref c.GameOwnKey, ref c.GameOwnKeyMods,
            "The key for \"The game's own picture\", unset at first. It works with no window open. Pick the modifiers that must be held "
            + "with it (only those). Keys pressed while typing in the chat count too, so a modifier is wise.");
        if (c.GameOwnKey != 0)
        {
            ImGui.SameLine();
            changed |= ImGui.Checkbox("Only while held##gameown", ref c.GameOwnHold);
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
