using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;

namespace Lightwarden;

// (plugin 1.205.5) The notice after updating from 1.205.0-1.205.4, in the public build, once (Configuration.PictureNoticeOwed, set by
// UpdateSaved 4 -> 5). Those versions' first start often never got the Default look's picture into ReShade (FirstLook.cs says why),
// and players were left on the effect files' old built-in values: the "weird look" many wrote about. A few seconds after logging in
// (out of combat, duties and cutscenes) the window opens with this notice in it (the window, so ReShade's values are read and the
// picture can be checked): what happened, whether this player's picture is still on those old values (PictureOnOldDefaults), and
// three answers:
//   - "Load the Default look": every setting back to how Lightwarden ships, through the usual load and its summary (Undo in the
//     preset bar brings the player's own back);
//   - "Fix only the picture": the Default look's technique switches and moved values alone, seen through and saved (PictureRepair),
//     with an undo;
//   - "Keep my settings": nothing changes (and the preset bar's line about the old values stays hidden).
// Any answer, or the notice's close box, ends it for good. Closing the window without an answer asks again at the next start.
// A first start (FirstLook) sees to its own picture: it never gets the notice.
public sealed partial class Plugin
{
    private bool noticeAsked;        // (this start) the window opened for it
    private bool noticeOpenPopup;    // open the popup at the window's next draw
    private bool noticeShowing;      // the popup is open (ImGui says "closed" for one that was never opened)
    private long noticeLoginAt;

    /// <summary>Each frame update: once logged in for a few seconds, the window opens with the notice.</summary>
    private void PictureNoticeTick()
    {
        var c = config;
        if (!c.PictureNoticeOwed || noticeAsked) return;
        if (c.FirstLook != 0) { c.PictureNoticeOwed = false; MarkConfigChanged(); return; }
        if (!Client.IsLoggedIn) { noticeLoginAt = 0; return; }
        // (not in combat, a duty or a cutscene: the notice takes the mouse)
        if (state != "Gameplay" || Conditions[ConditionFlag.InCombat] || Conditions[ConditionFlag.BoundByDuty]) { noticeLoginAt = 0; return; }
        var now = Environment.TickCount64;
        if (noticeLoginAt == 0) { noticeLoginAt = now; return; }
        if (now - noticeLoginAt < 8000) return;
        noticeAsked = true;
        noticeOpenPopup = true;
        window.IsOpen = true;
    }

    private void PictureNoticeDone(string answer)
    {
        config.PictureNoticeOwed = false;
        MarkConfigChanged();
        SaveConfigNow();
        Log.Information("Lightwarden: the 1.205.5 notice about the Default look's picture: " + answer + ".");
    }

    private static void DrawPictureNotice(Plugin p, Configuration c)
    {
        if (!c.PictureNoticeOwed) return;
        if (p.noticeOpenPopup) { ImGui.OpenPopup("Lightwarden 1.205.5: a fix for the look###lwpicnotice"); p.noticeOpenPopup = false; p.noticeShowing = true; }
        if (!p.noticeShowing) return;   // (opened by its own tick only: the window opened by hand before it shows nothing of it)
        var open = true;
        ImGui.SetNextWindowSize(new Vector2(600f, 0f), ImGuiCond.Appearing);
        var shown = ImGui.BeginPopupModal("Lightwarden 1.205.5: a fix for the look###lwpicnotice", ref open, ImGuiWindowFlags.AlwaysAutoResize);
        if (!shown)
        {
            p.noticeShowing = false;
            if (!open) p.PictureNoticeDone("closed without an answer (nothing changed)");   // (its close box)
            return;
        }
        ImGui.PushTextWrapPos(580f);
        ImGui.TextUnformatted("Sorry about this one. In Lightwarden 1.205.0 to 1.205.4 the Default look's picture often never reached ReShade. "
            + "Lightwarden's ReShade effects then ran on their old built-in values instead: a different tonemap (AgX instead of GT7), no limit "
            + "on the exposure, and the colour grade off.");
        ImGui.Spacing();
        ImGui.TextUnformatted("If your picture has looked washed out, too bright or blown out, this is why. 1.205.5 fixes it for good, "
            + "but a picture that's already wrong stays wrong until it's set again.");
        ImGui.Spacing();
        var old = p.PictureOnOldDefaults();
        if (!p.PresetFxReady || !p.pictureOldKnown)
            ImGui.TextDisabled("Checking your picture... (ReShade has to answer first.)");
        else if (old)
            ImGui.TextColored(WarnColour, "Your picture effects are still on those old values.");
        else
            ImGui.TextDisabled("Your picture effects don't look affected, but you can still set them again.");
        ImGui.Spacing();
        ImGui.PopTextWrapPos();

        if (ImGui.Button("Load the Default look##lwpicnotice"))
        {
            p.PictureNoticeDone("load the Default look");
            ImGui.CloseCurrentPopup();
            var e = p.PresetFind("Default", true);
            if (e != null)
            {
                try { p.PresetBeginLoad(p.PresetRead(e, true), shipped: true); }
                catch (PresetException ex) { p.PresetSay("Not loaded: " + ex.Message, true); }
            }
        }
        if (ImGui.IsItemHovered()) Ui.Tip("Every setting back to how Lightwarden ships, the picture included. A summary shows first; "
            + "Undo at the top of this window brings your own settings back.");
        ImGui.SameLine();
        ImGui.BeginDisabled(!p.PresetFxReady);   // (its undo needs ReShade's values)
        var fixOnly = ImGui.Button("Fix only the picture##lwpicnotice");
        ImGui.EndDisabled();
        if (fixOnly)
        {
            p.PictureNoticeDone("fix only the picture");
            ImGui.CloseCurrentPopup();
            p.PictureRepair();
        }
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip((p.PresetFxReady ? "" : "Waiting for ReShade to answer.\n") + "Only Lightwarden's ReShade effects: switched on as the Default look has them, and the values that "
            + "changed in 1.205.5 set to the look's (ReShade's preset saved). Everything else stays as it is.");
        ImGui.SameLine();
        if (ImGui.Button("Keep my settings##lwpicnotice"))
        {
            c.PictureRepairHidden = true;   // (and the preset bar's line about the old values stays away too)
            p.PictureNoticeDone("keep my settings");
            ImGui.CloseCurrentPopup();
        }
        if (ImGui.IsItemHovered()) Ui.Tip("Nothing changes. You can load \"Default\" later from the preset list at the top of this window.");
        ImGui.EndPopup();
    }
}
