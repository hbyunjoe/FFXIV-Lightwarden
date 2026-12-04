using System.Linq;
using Dalamud.Bindings.ImGui;

// the public build's mark, which the public package's maker (tools\make-public.cs) looks for before it packs a DLL
[assembly: System.Reflection.AssemblyMetadata("LightwardenBuild", "public")]

namespace Lightwarden;

// (plugin 1.169, Nov 30) One codebase, two builds: this is the public one. The author's own build also has development and
// diagnostic tools that aren't published; they aren't part of this source or of the public plugin.
// (1.196) It also has no boxes for the small switches that only adjust a feature (ShowRefinements below): those follow the look.
// (1.197) The older ones of the same kind too ("History kept inside edges", "Even soft edges", "Steady under piers and decks" and so on).
// Its Diagnostics tab keeps the performance readings (the cost sweep, the GPU and CPU meters), the compare switches and what a game
// patch turned off, with no reports to copy.
public sealed partial class Plugin
{
    internal const bool PublicBuild = true;
    // (1.177, audit of Dec 2) what a status line asks for when something is wrong: the public build doesn't name who to tell
    internal const string ReportThis = "please report this", ReportThisLine = "please report this line";

    /// <summary>(1.196, his ask of Dec 3) The small switches that only adjust how a feature works: the audits' fixes and refinements
    /// ("Remember more", "Softer from a larger lamp", "Keep it crisp inside soft edges" and the like; twelve in 1.196 and the 22 older ones in 1.197, each in
    /// "if (ShowRefinements)" where it is drawn). His own build shows them. The public build has no box for them, to keep its tabs
    /// short: they follow the look that is loaded, and the shipped Default carries his choices. They are not forced off
    /// (what the public build leaves out altogether isn't compiled into it), and presets carry them as before.</summary>
    internal const bool ShowRefinements = !PublicBuild;

    // ((1.205) PublicLeaveOut, which kept the left-out switches off in the public build, is gone: their settings aren't in it any more)

    /// <summary>Self-test features the window hides: none in the public build (its table has only what it uses).</summary>
    internal static bool PublicHides(GameFeature f) => false;

    private sealed partial class BridgeWindow
    {
        /// <summary>(1.169) The public build's Diagnostics tab.</summary>
        private static bool DrawPublicDiagnostics(Plugin p, Configuration c)
        {
            DrawCostSweep(p);   // (1.51)
            var changed = DrawGpuMeter(p, c);
            changed |= DrawCpuMeter(p, c);
            changed |= DrawCompareSwitch(p, c);   // (1.105) draws its own separator
            changed |= DrawPatchStatus(p, c);
            return changed;
        }

        /// <summary>(1.169; its own function in 1.183, for the simple page too) What a game patch turned off, and the add-on's state.</summary>
        private static bool DrawPatchStatus(Plugin p, Configuration c)
        {
            var changed = false;
            ImGui.TextUnformatted("What a game patch turned off");
            // the game's memory (the self-test, at the plugin's load)
            var t = p.selfTest;
            var off = GameProbeTable.Features.Where(f => !PublicHides(f.Feature) && !t.Ok(f.Feature)).ToList();
            if (t.Error.Length > 0)
                WarnText("Game memory: every feature that reads the game is off: Lightwarden couldn't check this game build (" + t.Error + ").");
            else if (off.Count == 0)
                ImGui.TextWrapped("Game memory: every feature on" + (t.VerifiedBuild ? "." : " (this game build is newer than Lightwarden; each check passed)."));
            else
            {
                WarnText($"Game memory: {off.Count} feature(s) off until Lightwarden is updated for this game build:");
                foreach (var f in off)
                {
                    WarnText("  " + f.Label + ": " + t.WhyOff(f.Feature) + ".");
                    if (ImGui.IsItemHovered()) Ui.Tip(f.What + ".");
                }
            }
            changed |= ImGui.Checkbox("Allow these features on game builds Lightwarden wasn't made for##selftest", ref c.SelfTestUnverified);
            if (ImGui.IsItemHovered()) Ui.Tip("On (the default): after a patch, each feature whose checks all pass stays on. Off: every feature that "
                + "reads the game is off on any game build but " + GameProbeTable.VerifiedName + ". Takes effect when Lightwarden reloads.");
            if (c.SelfTestUnverified != t.AllowUnverified) ImGui.TextDisabled("Changed: takes effect when Lightwarden reloads.");

            // the game's shaders (the add-on's watch)
            var s = c.PatchWatch && p.AddonMinorNow >= PatchWatch.AddonMinor ? p.patchWatch.Read() : null;
            if (s != null && !s.Off && s.Feats[PatchWatch.FBroken] > 0)
            {
                WarnText($"Game shaders: {s.Feats[PatchWatch.FBroken]} feature(s) probably broken by a game patch, off until Lightwarden is updated:");
                foreach (var f in s.Features.Where(f => f.State == PatchWatch.FBroken)) WarnText("  " + f.Name + ".");
            }
            else if (s != null && !s.Off && !s.Stale)
                ImGui.TextWrapped("Game shaders: nothing broken so far. A feature whose shaders the game hasn't made yet waits for the place that "
                    + "uses them (water, rain, spells).");
            else ImGui.TextWrapped(p.PatchWatchSummary());
            var on = c.PatchWatch;
            if (ImGui.Checkbox("Watch for what a patch broke (the game's shaders)##patchwatch", ref on))
            {
                c.PatchWatch = on;
                changed = true;
                p.patchWatch.SetOff(!on);
            }
            if (ImGui.IsItemHovered()) Ui.Tip("On by default. The add-on notes each game shader a feature needs as the game makes it. Off: it "
                + "stops looking at new shaders (on again from the next game start). " + PatchWatchCost);

            // the add-on (the window's top line already says when it is too old)
            ImGui.Separator();
            if (p.bridge == null) WarnText($"The ReShade add-on can't be reached: {p.bridgeError}");
            else ImGui.TextWrapped($"ReShade add-on: {AddonStatusText(p.bridge.AddonStatus)}");
            return changed;
        }
    }
}
