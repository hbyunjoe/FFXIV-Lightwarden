using System.Numerics;
using System.Reflection;
using Dalamud.Bindings.ImGui;

namespace Lightwarden;

// (1.207.4, his ask: options like the mist that moves round you sit deep under others) The window's tabs from one table, and the
// search above them. The search's index is built a page a frame, in a window drawn off screen, while something is typed: each page's
// function is drawn once with a copy of the settings where every box is ticked (so options under a box are found too), and the
// wrappers in Ui.cs note what they draw. A result picked selects its tabs, opens its headers, scrolls to it and flashes it.
public sealed partial class Plugin
{
    private sealed partial class BridgeWindow
    {
        private sealed record PageDef(string Top, string Sub, string Page, Func<Plugin, Configuration, bool> Draw, bool Paged = true, bool Indexed = true);

        // the top row, in order ("Simple": the public build's first tab, the full build's last)
        private static readonly string[] TopTabs = PublicBuild
            ? new[] { "Simple", "Camera", "Light & Shadow", "Sky & Weather", "Fog", "Water & Surfaces", "Characters", "Picture", "Tools" }
            : new[] { "Camera", "Light & Shadow", "Sky & Weather", "Fog", "Water & Surfaces", "Characters", "Picture", "Tools", "Simple" };
        private static readonly Dictionary<string, string> TopBarIds = new()
        {
            ["Camera"] = "lwcam", ["Light & Shadow"] = "lwlight", ["Sky & Weather"] = "lwsky", ["Fog"] = "lwfog",
            ["Water & Surfaces"] = "lwwater", ["Characters"] = "lwchar", ["Picture"] = "lwpic", ["Tools"] = "lwtools",
        };

        // each page of the second row: its tab, its name, the part of its function to draw, the function
        private static readonly PageDef[] Pages =
        {
            new("Camera", "Camera", "", DrawCamera),
            new("Camera", "Depth of field", "dof", DrawDepthOfField),
            new("Camera", "Autofocus", "af", DrawDepthOfField),
            new("Camera", "Lens flare", "flare", DrawLens),
            new("Camera", "Lens", "lens", DrawLens),
            new("Light & Shadow", "Lighting", "", DrawLighting),
            new("Light & Shadow", "Sun shadows", "sun", DrawShadows),
            new("Light & Shadow", "Lamp shadows", "lamp", DrawShadows),
            new("Light & Shadow", "AO", "ao", DrawShadows),
            new("Light & Shadow", "GI", "gi", DrawGi),
            new("Light & Shadow", "GI lamps", "gilamps", DrawGi),
            // ((1.156) Sky & Fog split in two: the sky and the weather (with rain, snow and the air), and the fog)
            new("Sky & Weather", "Sky", "sky", DrawSkyWeather),
            new("Sky & Weather", "Weather", "weather", DrawSkyWeather),
            new("Sky & Weather", "Rain", "rain", DrawRainPage),
            new("Sky & Weather", "Snow", "snow", DrawSnowPage),
            new("Sky & Weather", "Wind & air", "air", DrawSkyWeather),
            new("Fog", "Fog", "fog", DrawAtmosphere),
            new("Fog", "Effects in fog", "fogfx", DrawAtmosphere),
            new("Fog", "Lights in fog", "foglights", DrawAtmosphere),
            new("Fog", "Mist", "mist", DrawAtmosphere),
            new("Water & Surfaces", "Water reflections", "waterrefl", DrawWaterTab),
            new("Water & Surfaces", "Water", "water", DrawWaterTab),
            new("Water & Surfaces", "Waves", "waves", DrawWaterTab),
            new("Water & Surfaces", "Mirror", "mirror", DrawWaterTab),
            new("Water & Surfaces", "Reflections", "", DrawReflections),
            new("Water & Surfaces", "Materials", "materials", DrawSurfacesRest),
            new("Characters", "Body", "body", DrawCharacters),
            new("Characters", "Skin and eyes", "skin", DrawSkin),
            new("Characters", "Hair", "hair", DrawSkin),
            // (plugin 1.116) ReShade controls: Lightwarden's own effects (FxTabs.cs); Lens and Depth of field have theirs on their pages
            new("Picture", "Grade", "", DrawFxGradeTab, Paged: false),
            new("Picture", "Finish", "", DrawFxFinishTab, Paged: false),
            new("Picture", "Light", "", (p, c) => DrawFxSingleTab(p, FxLight, "light", "Lightwarden Light", "Exposure, white balance, "
                + "highlights and shadows, and dehaze on the game's HDR light, before its tonemap (with \"Draw light effects before the "
                + "game's tonemap\" on the ReShade page). Not the game's lights: those are on the Lighting page."), Paged: false),
            new("Picture", "Tonemap", "", (p, c) => DrawFxSingleTab(p, FxTonemap, "tonemap", "Lightwarden Tonemap", "Lightwarden's own "
                + "tonemap in place of the game's (with \"Draw light effects before the game's tonemap\" on the ReShade page). With "
                + "Lightwarden's camera on (Camera page) its exposure comes from the camera."), Paged: false),
            new("Picture", "Bloom", "", (p, c) => DrawFxSingleTab(p, FxBloom, "bloom", "Lightwarden Bloom", ""), Paged: false),
            new("Picture", "Motion blur", "", (p, c) => DrawFxSingleTab(p, FxMotion, "motion", "Lightwarden Motion Blur", "Needs \"Hand "
                + "the game's motion to ReShade\" on the ReShade page. With Lightwarden's camera on (Camera page) its shutter comes from "
                + "the camera."), Paged: false),
            new("Picture", "Diffusion", "", (p, c) => DrawFxSingleTab(p, FxDiffusion, "diffusion", "Lightwarden Diffusion", ""), Paged: false),
            new("Tools", "ReShade", "", (p, c) => DrawReShade(p, c, p.bridge), Paged: false),
            new("Tools", "Upscaling", "", DrawUpscaling, Paged: false),   // (plugin 1.136)
            new("Tools", "Presets", "", (p, c) => { DrawPresetsPage(p, c); return false; }, Paged: false, Indexed: false),   // (plugin 1.135)
            // ((1.22 prune) the Ray tracing (prototype) tab: parked)
            // (1.169) the public build: the performance readings, the compare switches and what a patch turned off
            new("Tools", "Diagnostics", "", DrawPublicDiagnostics, Paged: false, Indexed: false),
        };


        // ------------------------------------------------------------------------------------------------------------ the search
        private static string searchText = "";
        private static List<Ui.Hit> searchDone = new();   // the last finished index
        private static int indexAt = -1;                  // the page the index pass is at (-1: not building)
        private static long indexBuilt;
        private static Configuration? indexCfg;
        private static bool indexErrSaid;
        private static readonly HashSet<string> indexSkip = new();
        private static string seekLabel = "";
        private static long seekMissedAt;

        private static bool DrawSearch(Plugin p, Configuration c)
        {
            var changed = false;
            ImGui.SetNextItemWidth(260f);
            ImGui.InputTextWithHint("##lwsearch", "Search settings", ref searchText, 64);
            if (ImGui.IsItemHovered()) Ui.Tip("Type part of a setting's name, like \"mist\" or \"shadow\", and pick a result to go to it.");
            // a pick that wasn't reached: it's under a box that's off, or an experimental option that's hidden
            if (Ui.Seek != null) seekLabel = Ui.Seek.Shown;
            else if (seekLabel.Length > 0 && Ui.SeekFrames > 90) { seekMissedAt = Environment.TickCount64; Ui.SeekFrames = 0; }
            if (seekMissedAt != 0 && Environment.TickCount64 - seekMissedAt < 6000)
            {
                ImGui.SameLine();
                ImGui.TextDisabled($"\"{seekLabel}\" isn't shown now: tick the box it's under, or \"Show experimental options\" at the page's foot.");
            }
            var q = searchText.Trim();
            if (q.Length == 0) return false;
            ImGui.SameLine();
            if (ImGui.SmallButton("Clear##lwsearch")) { searchText = ""; return false; }
            var hits = Find(q);
            if (hits.Count == 0)
                ImGui.TextDisabled(indexAt >= 0 || indexBuilt == 0 ? "Looking through the pages..." : "Nothing found.");
            var i = 0;
            foreach (var h in hits)
            {
                if (++i > 12) break;
                var where = h.Top + (h.Sub.Length > 0 ? " > " + h.Sub : "") + (h.Path.Length > 0 ? " > " + Ui.Shown(h.Path[^1]) : "");
                var name = h.Shown + (h.Under.Length > 0 ? "  (" + h.Under + ")" : "");
                if (ImGui.Selectable($"{name}      {where}##lwhit{i}"))
                {
                    Ui.Seek = h; Ui.SeekFrames = 0; seekMissedAt = 0;
                    searchText = "";
                    if (h.Top != "Simple" && !c.ShowAllSettings) { c.ShowAllSettings = true; changed = true; }
                }
            }
            if (hits.Count > 12) ImGui.TextDisabled($"{hits.Count - 12} more: type more of the name.");
            ImGui.Separator();
            return changed;
        }

        // every word typed must be in the name, the box it's under, or where it is; the name's own matches first
        private static string findQ = "";
        private static List<Ui.Hit>? findOf, findLast;
        private static List<Ui.Hit> Find(string q)
        {
            // (the same answer while neither the words nor the index change)
            if (findLast != null && q == findQ && ReferenceEquals(findOf, searchDone)) return findLast;
            findQ = q; findOf = searchDone;
            findLast = FindNow(q);
            return findLast;
        }
        private static List<Ui.Hit> FindNow(string q)
        {
            var words = q.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var ql = q.ToLowerInvariant();
            var found = new List<(Ui.Hit H, int Score)>();
            foreach (var h in searchDone)
            {
                var name = h.Shown.ToLowerInvariant();
                var hay = name + " " + h.Under.ToLowerInvariant() + " " + h.Top.ToLowerInvariant() + " " + h.Sub.ToLowerInvariant() + " "
                    + string.Join(" ", h.Path.Select(Ui.Shown)).ToLowerInvariant();
                if (!words.All(hay.Contains)) continue;
                var score = name.StartsWith(ql, StringComparison.Ordinal) ? 0 : name.Contains(ql) ? 1 : words.All(name.Contains) ? 2 : 3;
                if (h.Kind == "section") score -= 1;   // (a whole section before the options in it)
                found.Add((h, score));
            }
            return found.OrderBy(f => f.Score).ThenBy(f => f.H.Shown.Length).Select(f => f.H).ToList();
        }

        // a page a frame, off screen, while something is typed (again after two minutes, or when experimental options are shown)
        private static bool indexExp;
        private static void DrawSearchIndex(Plugin p, Configuration c)
        {
            var now = Environment.TickCount64;
            if (indexAt < 0)
            {
                if (searchText.Trim().Length == 0) return;
                if (searchDone.Count > 0 && now - indexBuilt < 120000 && indexExp == Ui.ShowExp) return;
                indexAt = 0;
                indexExp = Ui.ShowExp;
                indexCfg = AllTicked(c);
                Ui.IndexBegin();
            }
            var list = IndexList();
            if (indexAt >= list.Count)
            {
                searchDone = Ui.Index;
                indexBuilt = now;
                indexAt = -1;
                indexCfg = null;
                return;
            }
            var pg = list[indexAt++];
            ImGui.SetNextWindowPos(new Vector2(-30000f, -30000f), ImGuiCond.Always);
            ImGui.SetNextWindowViewport(ImGui.GetMainViewport().ID);   // (else, with Dalamud's windows outside the game, an OS window of its own)
            ImGui.SetNextWindowSize(new Vector2(900f, 600f), ImGuiCond.Always);
            const ImGuiWindowFlags flags = ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoInputs | ImGuiWindowFlags.NoNav
                | ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoBringToFrontOnFocus
                | ImGuiWindowFlags.NoBackground;
            if (ImGui.Begin("###lwsearchindex", flags))
            {
                var page = Ui.Page;
                int expHidden = Ui.ExpHidden, expSeen = Ui.ExpSeen;
                var showExp = Ui.ShowExp;
                Ui.Indexing = true;
                Ui.ShowExp = true;
                Ui.At(pg.Top, pg.Sub);
                Ui.Page = pg.Paged ? pg.Page : "";
                try { pg.Draw(p, indexCfg ?? c); }
                catch (Exception e)
                {
                    // (left out of the index from now on this session, so a page that throws does it once)
                    indexSkip.Add(pg.Top + "|" + pg.Sub);
                    if (!indexErrSaid) { indexErrSaid = true; Plugin.Log.Warning(e, $"Lightwarden: the search couldn't look through {pg.Top} > {pg.Sub}; it's left out (said once)."); }
                }
                finally
                {
                    Ui.Indexing = false;
                    Ui.ShowExp = showExp;
                    Ui.Page = page; Ui.ExpHidden = expHidden; Ui.ExpSeen = expSeen;
                    Ui.At("", "");
                }
            }
            ImGui.End();
        }

        private static List<PageDef> IndexList()
        {
            var list = new List<PageDef> { new("Simple", "", "", DrawSimplePage, Paged: false) };
            list.AddRange(Pages.Where(pg => pg.Indexed));
            list.RemoveAll(pg => indexSkip.Contains(pg.Top + "|" + pg.Sub));
            return list;
        }

        // a copy of the settings with every box ticked, for the index pass alone (nothing in it is saved or sent)
        private static readonly MethodInfo CloneOf = typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic)!;
        private static Configuration AllTicked(Configuration c)
        {
            var ci = (Configuration)CloneOf.Invoke(c, null)!;
            foreach (var f in typeof(Configuration).GetFields(BindingFlags.Public | BindingFlags.Instance))
                if (f.FieldType == typeof(bool) && !f.IsInitOnly) f.SetValue(ci, true);
            return ci;
        }
    }
}
