// (plugin 1.117, add-on 1.116) What a game patch broke, in one place: the game-memory self-test (GameSelfTest.cs, since 1.23) and the
// game shaders each feature needs (the add-on's patch_watch.hpp, read by PatchWatch.cs). Shown at the top of Diagnostics.
// On by default (a diagnostic, nothing in the frame).
using System;
using System.IO;
using System.Linq;
using System.Text;
using Dalamud.Bindings.ImGui;

namespace Lightwarden;

public sealed partial class Plugin
{
    internal readonly PatchWatch patchWatch = new();

    private const string PatchWatchCost = "Cost: nothing in the frame. The add-on checks each shader as the game makes it (a table lookup; about 5 "
        + "microseconds for one it doesn't know, under a tenth of a second spread over the game's start) and writes this report once every "
        + "2 seconds (the CPU parts: \"what a patch broke\").";

    private static string AddonVersionOf(uint minor) => minor >= 100 ? $"1.{minor - 100}" : minor > 0 ? $"0.{minor}" : "none";



    internal string PatchWatchSummary()
    {
        if (!config.PatchWatch) return "Game shaders: the watch is off (Diagnostics).";
        if (AddonMinorNow < PatchWatch.AddonMinor) return $"Game shaders: needs the ReShade add-on 1.116 (this one: {AddonVersionOf(AddonMinorNow)}).";
        var s = patchWatch.Read();
        if (s == null) return "Game shaders: waiting for the add-on's first report (every 2 seconds)" + (patchWatch.Error.Length > 0 ? $" ({patchWatch.Error})." : ".");
        if (s.Off) return "Game shaders: the add-on stopped watching (switched off this session; on again from the next game start).";
        var seen = s.Ids[PatchWatch.IdSeen];
        var total = (uint)s.Shaders.Count;
        var age = s.Stale ? $" The add-on's report has stopped: the last one came {s.AgeS:0} s ago (are ReShade's effects running?)." : $" (Last report {s.AgeS:0} s ago.)";
        var head = $"Game shaders: {s.Feats[PatchWatch.FReady]} features ready, {s.Feats[PatchWatch.FPart]} ready in part, "
            + $"{s.Feats[PatchWatch.FWaiting]} waiting, {s.Feats[PatchWatch.FBroken]} probably broken by a patch; {seen} of {total} game shaders seen, "
            + $"{s.GroupsLoaded} of {s.Groups.Count} packages loaded, {s.UptimeS / 60} min since the game started."
            + (s.Ids[PatchWatch.IdMissing] > 0 ? $" {s.Ids[PatchWatch.IdMissing]} need a person since the last patch (the re-finder couldn't place them)." : "") + age;
        var thisGame = selfTest.GameVersion.Length > 0 ? selfTest.GameVersion : "unknown";
        if (s.Game != thisGame) head += $" The shader table was made for game {s.Game}; this game is {thisGame}.";
        return head;
    }




}
