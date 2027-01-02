using System.Linq;
using Dalamud.Bindings.ImGui;

[assembly: System.Reflection.AssemblyMetadata("LightwardenBuild", "public")]

namespace Lightwarden;

/// <summary>(Package 215) What ray tracing does in the place of older options, which are grey then (RtGrey.cs).</summary>
internal enum RaysPart { Gi, Sun, SunSmooth, SunContact, SunAndLamps, Lamps, LampsSemi, Refl, ReflSearch, WaterMirror, WaterFirst, Ao, AoSkin, Micro }

public sealed partial class Plugin
{
    internal const bool PublicBuild = true;
    internal const string ReportThis = "please report this", ReportThisLine = "please report this line";

    /// <summary>The small switches that only adjust how a feature works.</summary>
    internal const bool ShowRefinements = !PublicBuild;

    /// <summary>Self-test features the window hides.</summary>
    internal static bool PublicHides(GameFeature f) => false;

    private sealed partial class BridgeWindow
    {
        /// <summary>The public build's Diagnostics tab.</summary>
        private static bool DrawPublicDiagnostics(Plugin p, Configuration c)
        {
            var changed = DrawHomeSection(p, c);
            DrawCostSweep(p);
            if (p.rtMaster || p.rtMade)
            {
                if (ImGui.Button("Copy path tracing's numbers##rtcopy")) { var there = p.RtRead(out var r); ImGui.SetClipboardText(p.RtReport(r, there) + "\nFrame generation: " + p.MadeText(out _)); }
                if (ImGui.IsItemHovered()) Ui.Tip("Its state, its settings and what each part takes, as text: for a report when something is wrong with it.");
            }
            changed |= DrawGpuMeter(p, c);
            changed |= DrawCpuMeter(p, c);
            changed |= DrawCompareSwitch(p, c);
            changed |= DrawPatchStatus(p, c);
            return changed;
        }

        /// <summary>(package 346) Whether there is anything in the part below that a player has to know.</summary>
        private static bool patchSought;
        private static bool PatchTrouble(Plugin p, Configuration c)
        {
            var t = p.selfTest;
            if (p.bridge == null || p.bridge.AddonStatus == 0 || t.Error.Length > 0 || !c.SelfTestUnverified || !c.PatchWatch) return true;
            if (GameProbeTable.Features.Any(f => !PublicHides(f.Feature) && !t.Ok(f.Feature))) return true;
            return p.AddonMinorNow >= PatchWatch.AddonMinor && p.patchWatch.Read() is { } s && !s.Off && s.Feats[PatchWatch.FBroken] > 0;
        }

        /// <summary>What a game patch turned off, and the add-on's state.</summary>
        private static bool DrawPatchStatus(Plugin p, Configuration c)
        {
            var changed = false;
            Ui.Heading("What a game patch turned off");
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
            changed |= Ui.Checkbox("Allow these features on game builds Lightwarden wasn't made for##selftest", ref c.SelfTestUnverified);
            if (ImGui.IsItemHovered()) Ui.Tip("On (the default): after a patch, each feature whose checks all pass stays on. Off: every feature that "
                + "reads the game is off on any game build but " + GameProbeTable.VerifiedName + ". Takes effect when Lightwarden reloads.");
            if (c.SelfTestUnverified != t.AllowUnverified) ImGui.TextDisabled("Changed: takes effect when Lightwarden reloads.");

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
            if (Ui.Checkbox("Watch for what a patch broke (the game's shaders)##patchwatch", ref on))
            {
                c.PatchWatch = on;
                changed = true;
                p.patchWatch.SetOff(!on);
                if (on) p.PlacesStart(); else PlacesForget();
            }
            if (ImGui.IsItemHovered()) Ui.Tip("On by default. After a patch, Lightwarden looks up each of the game's shaders that it needs by where the game uses it, and goes by the new one from the "
                    + "next start on; what it can't find again is listed here and stays off. Off: from the next start on, only the shaders it knows. " + PatchWatchCost);

            ImGui.Separator();
            if (p.bridge == null) WarnText($"The ReShade add-on can't be reached: {p.bridgeError}");
            else ImGui.TextWrapped($"ReShade add-on: {AddonStatusText(p.bridge.AddonStatus)}");
            return changed;
        }
    }
}
