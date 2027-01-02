using System;
using System.Collections.Generic;
using Dalamud.Bindings.ImGui;
using Newtonsoft.Json;

namespace Lightwarden;

public sealed partial class Plugin
{
    private const int ActivityUnknown = -2;
    private const long ActivityHoldMs = 1000;
    private static readonly string[] ActivityKeys = { "city", "open", "duty", "pvp", "cutscene", "gpose" };
    private ActivityQuality.Home? activityHome;
    private long activitySceneAt;
    private uint activityZone;
    private bool activityZoneDuty;
    private int activityNow = ActivityQuality.None;
    internal int rtActivityOff;
    /// <summary>Ray tracing rests.</summary>
    internal bool RtRests => activityNow >= 0 && (rtActivityOff & (1 << activityNow)) != 0;
    /// <summary>ReShade's effects rest.</summary>
    internal bool FxRests => activityNow >= 0 && (config.ActivityNoFx & (1 << activityNow)) != 0;
    /// <summary>What you're doing now is set to Off.</summary>
    private bool ActivityStops => ActivityLevel(activityNow >= 0 ? activityNow : ActivityQuality.Open) == Quality.Off;

    /// <summary>The overall quality set for an activity (Quality.Off: Lightwarden is off there); -1.</summary>
    private int ActivityLevel(int activity) => activity >= 0 && activity < ActivityKeys.Length && config.ActivityQuality.TryGetValue(ActivityKeys[activity], out var l)
        && (l == Quality.Off || Array.IndexOf(Quality.OverallLevels, l) >= 0) ? l : -1;

    private int ActivityHere()
    {
        if (!Client.IsLoggedIn) return ActivityQuality.None;
        if (fadeHeld) return ActivityUnknown;
        var zone = Client.TerritoryType;
        if (zone == 0) return ActivityUnknown;
        if (zone != activityZone)
        {
            activityZone = zone;
            activityZoneDuty = Data.GetExcelSheet<Lumina.Excel.Sheets.TerritoryType>()?.TryGetRow(zone, out var row) == true && row.ContentFinderCondition.RowId != 0;
        }
        return ActivityQuality.Of(state, OvercastZoneUse(zone), activityZoneDuty || state == "Gameplay" && RunPlaceSeen() == RunPlace.Duty, Client.IsPvPExcludingDen);
    }

    private void ActivityTick()
    {
        if (SweepRunning || rtTries != null) return;
        var here = ActivityHere();
        if (here == ActivityUnknown) return;
        var now = Environment.TickCount64;
        if (here == ActivityQuality.Cutscene) activitySceneAt = now;
        else if (here != ActivityQuality.GPose && state != "Loading" && now - activitySceneAt < ActivityHoldMs) return;
        activityNow = here;
        var own = config.ActivityPreset.Count > 0 && ActivityPresetOf(here) is { Length: > 0 } name && activityPresets.TryGetValue(name, out var e) ? e : default;
        if (own.Quality != null && !rtSaveLoaded) return;
        var mark = own.Mark ?? "";
        var level = own.Quality != null ? ActivityQuality.FromPreset : ActivityLevel(here);
        if (level == Quality.Off) level = -1;
        if (level < 0 ? activityHome == null : activityHome != null && activityHome.Activity == here && activityHome.Level == level && activityHome.Mark == mark) return;
        ActivityOff();
        if (level >= 0)
        {
            lock (settingsLock)
                activityHome = ActivityQuality.Enter(here, level, config, config.QualityPicked, config.QualityLook, own.Quality == null ? null : () => QualityRowsPut(own.Quality, config));
            if (own.Quality != null)
            {
                activityHome.Mark = mark;
                activityHome.Rays = RaysNow();
                QualityRaysPut(own.Quality, false);
                activityHome.RaysSet = RaysNow();
            }
            lock (settingsLock) config.ActivityHome = JsonConvert.SerializeObject(activityHome);
        }
        MarkConfigChanged();
    }

    /// <summary>The settings as set by hand again.</summary>
    private void ActivityOff() => ActivityOff(true);
    private void ActivityOff(bool rays)
    {
        if (activityHome is not { } h) return;
        lock (settingsLock)
        {
            ActivityQuality.Leave(h, config, config.QualityPicked, config.QualityLook);
            activityHome = null; config.ActivityHome = "";
        }
        if (rays) ActivityRaysOff(h);
        MarkConfigChanged();
    }

    /// <summary>(package 341) Path tracing's level picked by hand while an activity has a preset's quality.</summary>
    internal void ActivityRaysMine()
    {
        if (activityHome is not { Rays.Count: > 0 } h) return;
        foreach (var n in QualityLevelRays) h.Rays.Remove(n);
        lock (settingsLock) config.ActivityHome = JsonConvert.SerializeObject(h);
        MarkConfigChanged();
    }

    /// <summary>A level picked by hand on the Simple page while an activity has its own (row: null for all of them).</summary>
    internal void ActivityPicked(string? row)
    {
        if (activityHome is not { } h) return;
        lock (settingsLock)
        {
            foreach (var r in Quality.Rows) if ((row == null || r.Key == row) && !h.Kept.Contains(r.Key)) h.Kept.Add(r.Key);
            config.ActivityHome = JsonConvert.SerializeObject(h);
        }
    }

    /// <summary>At the start: the game was closed in an activity with a quality of its own (or ended badly there).</summary>
    private void ActivityStart()
    {
        config.ActivityQuality ??= new Dictionary<string, int>();
        config.ActivityPreset ??= new Dictionary<string, string>();
        ActivityPresetsRead();
        void Off(params int[] a) { foreach (var i in a) config.ActivityQuality[ActivityKeys[i]] = Quality.Off; }
        if (!config.RunInWorld) Off(ActivityQuality.City, ActivityQuality.Open);
        if (!config.RunInDuties) Off(ActivityQuality.Duty, ActivityQuality.Pvp);
        if (!config.RunInCutscenes) Off(ActivityQuality.Cutscene);
        if (!config.RunInGpose) Off(ActivityQuality.GPose);
        config.RunInWorld = config.RunInDuties = config.RunInCutscenes = config.RunInGpose = true;
        if (string.IsNullOrEmpty(config.ActivityHome)) return;
        try { activityHome = JsonConvert.DeserializeObject<ActivityQuality.Home>(config.ActivityHome); }
        catch (Exception ex) { Log.Warning($"Lightwarden: what the quality was before the last activity couldn't be read ({ex.Message}): the settings stay as they are."); }
        config.ActivityHome = "";
        activityRaysOwed = activityHome;
        ActivityOff(false);
    }

    /// <summary>Whether path tracing runs in a place.</summary>
    internal bool ActivityRays(int a) => rtMaster && (rtActivityOff & (1 << a)) == 0;
    internal void ActivityRaysPicked(int a, bool on)
    {
        const int all = (1 << ActivityQuality.Count) - 1;
        if (on && !rtMaster) { rtMaster = true; rtActivityOff = all & ~(1 << a); return; }
        rtActivityOff = on ? rtActivityOff & ~(1 << a) : rtActivityOff | 1 << a;
        for (var i = 0; i < ActivityQuality.Count; i++) if (ActivityLevel(i) != Quality.Off && (rtActivityOff & (1 << i)) == 0) return;
        rtMaster = false; rtActivityOff = 0;
    }

    private sealed partial class BridgeWindow
    {
        private static readonly string[] ActivityTips =
        {
            "Cities, housing wards, houses, inns and the Gold Saucer.", "The open world, the island and cosmic exploration.",
            "Dungeons, trials, raids, quest battles and field operations, from entering until leaving.", "Crystalline Conflict, Frontline and Rival Wings, not the Wolves' Den.",
            "While a cutscene plays.", "While group pose is open. The game draws at full size there, whatever render size is picked, so it is the slowest place.",
        };

        private static readonly int[] ActivityLevels = { -1, Quality.Ultra, Quality.High, Quality.Medium, Quality.Low, Quality.VeryLow, Quality.Off };
        private static string ActivityLevelName(int l) => l < 0 ? "As above" : Quality.LevelNames[l];

        private static bool DrawActivityQuality(Plugin p, Configuration c)
        {
            var changed = false;
            Ui.Heading("Lightwarden in##activity");
            for (var a = 0; a < ActivityQuality.Count; a++)
            {
                var level = p.ActivityLevel(a);
                ImGui.AlignTextToFramePadding();
                ImGui.TextUnformatted(ActivityQuality.Names[a]);
                if (ImGui.IsItemHovered()) Ui.Tip(ActivityTips[a]);
                ImGui.SameLine(ImGui.GetFontSize() * 11f);
                ImGui.SetNextItemWidth(SimpleWidth * 0.5f);
                var preset = p.ActivityPresetOf(a);
                if (Ui.BeginCombo("##activitylevel" + a, preset.Length > 0 ? preset : ActivityLevelName(level)))
                {
                    foreach (var l in ActivityLevels)
                    {
                        if (ImGui.Selectable(ActivityLevelName(l) + "##activitylevel" + a, preset.Length == 0 && l == level))
                        {
                            if (l < 0) c.ActivityQuality.Remove(ActivityKeys[a]); else c.ActivityQuality[ActivityKeys[a]] = l;
                            c.ActivityPreset.Remove(ActivityKeys[a]);
                            changed = true;
                        }
                        if (ImGui.IsItemHovered() && l is -1 or Quality.Off)
                            Ui.Tip(l < 0 ? "The quality set at the top of this page." : "The game's own picture there: nothing of Lightwarden's, and no ReShade effects.");
                    }
                    var first = true;
                    foreach (var e in p.presetList)
                    {
                        if (e.Quality == null || e.Shipped) continue;
                        if (first) { ImGui.Separator(); ImGui.TextDisabled("The quality of a preset"); first = false; }
                        if (ImGui.Selectable(e.Name + "##activitypreset" + a, string.Equals(e.Name, preset, StringComparison.OrdinalIgnoreCase)))
                        {
                            c.ActivityPreset[ActivityKeys[a]] = e.Name;
                            c.ActivityQuality.Remove(ActivityKeys[a]);
                            p.ActivityPresetsRead();
                            if (Yes(e.Quality["rays"]?["on"]) is { } on) p.ActivityRaysPicked(a, on);
                            changed = true;
                        }
                        if (ImGui.IsItemHovered()) Ui.Tip(QualityPartText(e.Quality) + ".\nIts rows, path tracing and frame generation. The look and the render size stay as they are.");
                    }
                    ImGui.EndCombo();
                }
                if (ImGui.IsItemHovered()) Ui.Tip(ActivityTips[a] + "\nA quality of its own, or Off. It goes over at a loading screen, as a cutscene begins or ends, and as GPose opens or closes; afterwards yours is "
                    + "back. Presets saved \"With the quality\" are in the list too.\nCost: none.");
                if (preset.Length > 0 && !p.activityPresets.ContainsKey(preset)) { ImGui.SameLine(); ImGui.TextDisabled("(?)"); if (ImGui.IsItemHovered()) Ui.Tip("The preset \"" + preset
                    + "\" isn't there any more, or has no quality in it. Until you pick another, your own quality is used here."); }
                var here = level != Quality.Off;
                ImGui.BeginDisabled(!here);
                ImGui.SameLine();
                var rays = here && p.ActivityRays(a);
                if (Ui.Checkbox("Path tracing##activity" + a, ref rays) && here) p.ActivityRaysPicked(a, rays);
                if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Unticked, path tracing rests here and is back afterwards. Its world is kept for three minutes, so a short "
                    + "scene costs no wait. While path tracing is off, ticking one turns it on for that place alone, at the quality it last had (High at first).");
                ImGui.SameLine();
                var fx = here && (c.ActivityNoFx & (1 << a)) == 0;
                if (Ui.Checkbox("ReShade effects##activity" + a, ref fx) && here) { c.ActivityNoFx = fx ? c.ActivityNoFx & ~(1 << a) : c.ActivityNoFx | 1 << a; changed = true; }
                if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Unticked, none of ReShade's effects are drawn here, Lightwarden's among them: the tonemap is the game's, and "
                    + "Ray Reconstruction rests. Lightwarden's light and shadows stay.");
                ImGui.EndDisabled();
            }
            if (p.activityNow >= 0)
            {
                var l = p.ActivityLevel(p.activityNow);
                var by = p.ActivityPresetOf(p.activityNow);
                if (by.Length > 0 && p.activityPresets.ContainsKey(by)) ImGui.TextDisabled("Now: " + ActivityQuality.Names[p.activityNow] + ", at the quality of \"" + by + "\".");
                else ImGui.TextDisabled("Now: " + ActivityQuality.Names[p.activityNow] + (l < 0 ? ", at your own quality." : l == Quality.Off ? ": the game's own picture." : ", at " + Quality.LevelNames[l] + "."));
            }
            return changed;
        }
    }
}
