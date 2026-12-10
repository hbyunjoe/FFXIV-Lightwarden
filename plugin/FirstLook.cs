using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightwarden;

public sealed partial class Plugin
{
    private bool firstLookQueued;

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
                    foreach (var m in plan.Machine) m.Tick = m.Kind == PresetFields.Kind.Perf;
                    plan.ZonesTick = plan.HasZones;
                    zones = plan.ZonesTick ? plan.ZoneEntries : 0;
                    look = plan.LookChanges; machine = plan.Machine.Count(m => m.Tick);
                    notes.AddRange(PresetCore.Apply(plan, c, Defaults));
                    PresetAfter(c);
                    c.PresetLoaded = "Default"; c.PresetLoadedShipped = true;
                    c.PresetLoadedHash = PresetCore.LookHash(c, c.QualityLook);
                    c.FirstLook = p.Reshade != null ? 2 : 0;
                }
                presetHash = "";
                MarkConfigChanged();
                SaveConfigNow();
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
