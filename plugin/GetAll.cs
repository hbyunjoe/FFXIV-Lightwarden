using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Utility;

namespace Lightwarden;

public sealed partial class Plugin
{
    private sealed partial class BridgeWindow
    {
        private static readonly (string Name, ExtraSet[] Sets)[] Makers =
        {
            ("NVIDIA", new[] { ExtraSet.Rr, ExtraSet.Fg }), ("AMD", new[] { ExtraSet.Fsr, ExtraSet.FsrFg, ExtraSet.Regen }), ("Intel", new[] { ExtraSet.Oidn }),
        };
        private static List<(string Name, ExtraSet[] Sets)>? getPages;
        private static int getAt;
        private static readonly List<ExtraSet> getYes = new();
        private static int missingAt;
        private static List<(string Name, ExtraSet[] Sets)> missing = new();

        /// <summary>What this card can use of each maker's and hasn't got, or has an older version of (looked at once a second).</summary>
        private static List<(string Name, ExtraSet[] Sets)> Missing(Plugin p)
        {
            if (Environment.TickCount - missingAt < 1000 && missingAt != 0) return missing;
            missingAt = Environment.TickCount | 1;
            bool Fits(ExtraSet s) => s == ExtraSet.Regen ? Card.Rx9000 : Card.Vendor == 0u || (s == ExtraSet.Rr ? Card.Rtx : s == ExtraSet.Fsr ? Card.Amd : s != ExtraSet.Fg || Card.MakesFrames);
            return missing = Makers.Select(m => (m.Name, m.Sets.Where(s => Fits(s) && (!p.ExtraFiles.Have(s) || p.ExtraFiles.Older(s).Length > 0)).ToArray())).Where(m => m.Item2.Length > 0).ToList();
        }
        private static string Named(IEnumerable<ExtraSet> sets) { var w = sets.Select(s => s.What).ToArray(); return w.Length < 2 ? string.Concat(w) : string.Join(", ", w[..^1]) + " and " + w[^1]; }
        private static string Mb(IEnumerable<ExtraSet> sets) => $"{sets.Sum(s => s.Size) / 1048576f:0} MB";

        /// <summary>Top: at the window's top, where the terms are shown too; else the Upscaling page's line, which only starts it.</summary>
        internal static void DrawGetAll(Plugin p, bool top)
        {
            var x = p.ExtraFiles;
            ImGui.PushID(top ? "getalltop" : "getall");
            try
            {
                if (x.Now.Length > 0 && x.All.Count > 1)
                {
                    var all = x.All;
                    var at = Math.Clamp(x.AllAt, 0, all.Count - 1);
                    var done = all.Take(at).Sum(s => (float)s.Size) + x.Far * all[at].Size;
                    ImGui.TextDisabled($"Getting {all[at].Maker}'s {all[at].What} ({at + 1} of {all.Count}): {100f * done / Math.Max(all.Sum(s => (float)s.Size), 1f):0} % of {Mb(all)}.");
                    return;
                }
                if (top && getPages != null) { DrawTerms(p); return; }
                var need = Missing(p);
                if (need.Count == 0)
                {
                    if (!top) ImGui.TextDisabled("NVIDIA's, AMD's and Intel's own files are there" + (x.All.Any(s => s.NextStart && x.Ended.TryGetValue(s.Key, out var e) && e.Length == 0) ? "; what is new counts from the game's next start." : "."));
                    return;
                }
                if (top && (p.config.MakersNotNow || p.AddonMinorNow < MadeForAddon)) return;
                var sets = need.SelectMany(m => m.Sets).ToArray();
                var whose = string.Join(", ", need.Select(m => m.Name + "'s"));
                foreach (var s in sets) if (x.Ended.TryGetValue(s.Key, out var why) && why.Length > 0) WarnText($"{s.Maker}'s {s.What} couldn't be fetched: {why}.");
                NoteText($"Some of Lightwarden runs in {whose} own files, which aren't all there yet: {Named(sets)}.");
                ImGui.BeginDisabled(x.Now.Length > 0 || getPages != null);
                if (ImGui.Button($"Get them all ({Mb(sets)})"))
                {
                    getPages = need;
                    getAt = 0;
                    getYes.Clear();
                    x.AskLicence(need[0].Sets[0]);
                }
                ImGui.EndDisabled();
                if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                    Ui.Tip($"Shows each maker's terms, one after the other. What you accept is then fetched from the makers' own pages at GitHub into {LwData.Shown}; the game folder isn't touched.\nCost: none until you use them.");
                if (!top) { if (getPages != null) ImGui.TextDisabled("Their terms are at the top of this window."); return; }
                ImGui.SameLine();
                if (ImGui.Button("Not now")) { p.config.MakersNotNow = true; p.SaveConfigNow(); }
                if (ImGui.IsItemHovered()) Ui.Tip("This line goes away. The same button stays at the top of Tools > Upscaling.\nCost: none.");
            }
            finally { ImGui.PopID(); }
        }

        private static void DrawTerms(Plugin p)
        {
            var x = p.ExtraFiles;
            var (name, sets) = getPages![getAt];
            if (!x.Texts.TryGetValue(sets[0].Licence, out var text))
            {
                if (x.Now.Length > 0) { ImGui.TextDisabled($"Reading {name}'s terms..."); return; }
                if (!x.Ended.TryGetValue(sets[0].Key, out var why) || why.Length == 0) { x.AskLicence(sets[0]); return; }
                WarnText($"{why}.");
                if (ImGui.Button("Try again")) { x.Ended.TryRemove(sets[0].Key, out _); return; }
                ImGui.SameLine();
                if (ImGui.Button($"Without {name}'s")) { x.Ended.TryRemove(sets[0].Key, out _); Next(p); }
                return;
            }
            ImGui.TextUnformatted($"{getAt + 1} of {getPages.Count}: {name}'s terms for {Named(sets)} ({Mb(sets)})");
            if (ImGui.BeginChild("##terms", new Vector2(0f, ImGui.GetTextLineHeightWithSpacing() * 14f), true))
            {
                ImGui.PushTextWrapPos(0f);
                ImGui.TextUnformatted(text);
                ImGui.PopTextWrapPos();
            }
            ImGui.EndChild();
            if (ImGui.Button("I accept")) { getYes.AddRange(sets); Next(p); return; }
            ImGui.SameLine();
            if (ImGui.Button($"Skip {name}'s")) { Next(p); return; }
            ImGui.SameLine();
            if (ImGui.Button("Stop")) { getPages = null; getYes.Clear(); return; }
            ImGui.SameLine();
            if (ImGui.SmallButton("Open it in the browser")) { try { Util.OpenLink(sets[0].LicencePage); } catch {   } }
        }
        private static void Next(Plugin p)
        {
            if (++getAt < getPages!.Count) { p.ExtraFiles.AskLicence(getPages[getAt].Sets[0]); return; }
            getPages = null;
            missingAt = 0;
            if (getYes.Count > 0) p.ExtraFiles.Get(getYes.ToArray());
            getYes.Clear();
        }
    }
}
