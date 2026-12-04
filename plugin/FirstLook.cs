using System;
using System.Collections.Generic;
using System.Linq;

namespace Lightwarden;

// (plugin 1.183.3) The first start loads the shipped look.
//
// A settings file that isn't there yet starts from the values written in the code, and those are not the look Lightwarden ships:
// every option added since mid-November is off there (381 look settings differed on Dec 2). So someone new didn't see the look
// until they loaded "Default" by hand, and "Ultra" on the simple page meant the code's values. Now, when Lightwarden starts with no
// settings file of its own (and none carried over from DoF Bridge):
//   - at the first frame update, Default's look settings are written, with its map sizes, counts and budgets (the "this machine"
//     settings of the performance kind: what Ultra means). HDR and the screen's settings are left alone: they are his screen's.
//   - (1.204) its zone edits too (the lights' strengths he set, the zones' own sun and moon light and the like): a first start has none
//     of its own to keep. Loading "Default" by hand later still asks, with its "Its zone edits too" box, as for any preset.
//   - Default's ReShade side (the Picture effects' values and switches) waits the way a load's does while ReShade isn't answering:
//     it is set the first time the Lightwarden window is open with ReShade ready (PresetFxTick). Until then FirstLook stays 2 in
//     the settings file, so a later start asks again.
// A settings file that exists is never touched by this: FirstLook is 0 there and stays 0.
public sealed partial class Plugin
{
    private bool firstLookQueued;

    /// <summary>Each frame update. Nothing unless a first start is still owed its look (Configuration.FirstLook 1 or 2).</summary>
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
                    // what Ultra means goes in with the look; the screen's and HDR's settings stay as they are
                    foreach (var m in plan.Machine) m.Tick = m.Kind == PresetFields.Kind.Perf;
                    // (1.204, his call of Dec 3) and the Default's zone edits (his lights' strengths and the zones' own light settings):
                    // a first start has none of its own to keep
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
            if (c.FirstLook == 2)
            {
                if (!firstLookQueued)
                {
                    // (a look loaded by hand meanwhile has its own ReShade side: that one stands)
                    if (presetFxPending == null && presetFxAgain == null && string.Equals(c.PresetLoaded, "Default", StringComparison.Ordinal) && c.PresetLoadedShipped)
                    {
                        var p = PresetCore.FromJson(ShippedPresets.All.First(x => x.name == "Default").json);
                        if (p.Reshade != null) { presetFxPending = p.Reshade; presetFxPendingExact = false; presetFxPendingTicks = null; firstLookQueued = true; }
                    }
                    if (!firstLookQueued) { c.FirstLook = 0; MarkConfigChanged(); }
                }
                else if (presetFxPending == null)
                {
                    // taken: set by PresetFxTick, or dropped by a load made by hand
                    c.FirstLook = 0;
                    MarkConfigChanged();
                    Log.Information("Lightwarden: a first start: the shipped look's Picture side is done.");
                }
            }
        }
        catch (Exception e)
        {
            c.FirstLook = 0;
            Log.Error(e, "Lightwarden: the first start's look couldn't be loaded");
        }
    }
}
