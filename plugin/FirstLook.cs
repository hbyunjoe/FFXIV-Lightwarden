using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightwarden;

public sealed partial class Plugin
{
    private bool firstLookQueued;

    /// <summary>(Package 234) The add-on takes its place at the game's DLSS call as the game starts, by a file it writes once the plugin has asked.</summary>
    private static void DlssAskNow(Configuration c)
    {
        try
        {
            var at = LwData.Folder.Length > 0 ? System.IO.Path.Combine(LwData.Folder, "Lightwarden-dlss-probe.txt") : "";
            if (at.Length == 0 || System.IO.File.Exists(at)) return;
            System.IO.Directory.CreateDirectory(LwData.Folder);
            System.IO.File.WriteAllText(at, "# Lightwarden's DLSS controls, asked for at its first start. Read once at the game's start.\r\n"
                + $"want=0\r\nstate=armed\r\ncontrols=1\r\npreset={Math.Clamp(c.DlssPreset, 0, 31)}\r\nsize={(c.DlssSize is >= 33 and <= 100 ? c.DlssSize : 0)}\r\n");
        }
        catch (Exception e) { Log.Warning($"Lightwarden: the DLSS controls couldn't be asked for before the restart ({e.Message}); they come with the next one."); }
    }

    /// <summary>Each frame update.</summary>
    private void FirstLookTick()
    {
        var c = config;
        if (c.FirstLook == 0) return;
        try
        {
            if (!ShippedPresets.All.Any(x => x.name == "Default")) { c.FirstLook = 0; return; }
            if (c.FirstLook == 1)
            {
                if (SweepRunning) return;
                var p = PresetCore.FromJson(ShippedPresets.All.First(x => x.name == "Default").json);
                p.Name = "Default";
                var notes = new List<string>();
                int look, machine, zones;
                lock (settingsLock)
                {
                    var plan = PresetCore.Plan(p, c, Defaults);
                    Card.Look();
                    foreach (var m in plan.Machine) m.Tick = m.Kind == PresetFields.Kind.Perf || Card.Rtx && m.Name.StartsWith("Dlss", StringComparison.Ordinal);
                    plan.ZonesTick = plan.HasZones;
                    zones = plan.ZonesTick ? plan.ZoneEntries : 0;
                    if (plan.ZonesTick) c.LightsLookTaken = LightsLook;
                    look = plan.LookChanges; machine = plan.Machine.Count(m => m.Tick);
                    notes.AddRange(PresetCore.Apply(plan, c, Defaults));
                    PresetAfter(c);
                    c.PresetLoaded = "Default"; c.PresetLoadedShipped = true;
                    c.PresetLoadedHash = PresetCore.LookMark(c, Defaults, c.QualityLook);
                    c.FirstLook = p.Reshade != null ? 2 : 0;
                }
                presetHash = "";
                MarkConfigChanged();
                SaveConfigNow();
                if (c.DlssControls) DlssAskNow(c);
                Log.Information($"Lightwarden: a first start: the shipped look \"Default\" loaded ({look} look setting(s), {machine} size(s) and budget(s), {zones} zone edit(s))"
                    + (c.FirstLook == 2 ? "; its Picture effects' values are set when the Lightwarden window is first open with ReShade ready." : ".")
                    + (notes.Count > 0 ? " " + string.Join(" ", notes.Take(4)) : ""));
                PresetSay("Welcome: the shipped look \"Default\" is loaded.");
            }
        }
        catch (Exception e)
        {
            c.FirstLook = 0;
            Log.Error(e, "Lightwarden: the first start's look couldn't be loaded");
        }
    }
}
