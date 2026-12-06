using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.ImGuiFileDialog;
using Newtonsoft.Json.Linq;

namespace Lightwarden;

// (plugin 1.135) Presets in the window: the bar above the tabs, the Presets page, the load summary and the other popups, and the
// ReShade side (our effects' values through the add-on's controls, the pictures a preset uses). The rules are in PresetCore.cs.
//
// Presets live in "presets" inside Lightwarden's Dalamud config folder, never in the game's folder. The two shipped ones are part
// of the plugin (ShippedPresets.cs) and can't be overwritten. A load, a reset and an undo all go through one summary and leave one
// step of undo in presets\undo.json, which a restart keeps.
public sealed partial class Plugin
{
    internal sealed class PresetEntry
    {
        public string Name = "", File = "", Description = "", WrittenBy = "", Error = "";
        public bool Shipped, Performance, HasZones, PictureOnly;
        public int Pictures;
        public string Label => (Shipped ? Name + "  (shipped)" : Name) + (PictureOnly ? "  (picture style)" : "");
    }

    private readonly List<PresetEntry> presetList = new();
    private bool presetScanned;
    private int presetPick = -1;
    private string presetMsg = "";
    private bool presetMsgBad;
    private readonly FileDialogManager presetDialogs = new();

    // the load summary
    private PresetPlan? presetPlan;
    private string presetPlanKind = "";          // "load", "reset" or "undo"
    private JObject? presetPlanUndo;             // an undo: the copy to put back
    private int presetPlanFx = -1;               // our ReShade values that would change (-1: ReShade isn't answering now)
    private int presetPlanFxDefines;             // ... of them compile-time options (ReShade saves its preset and recompiles)
    private readonly List<(PresetPicture pic, string state, string dest)> presetPlanPics = new();
    private bool presetPlanOpen;
    private bool presetPlanShipped;              // the preset being loaded is one of the shipped two

    // save as
    private bool presetSaveOpen;
    private string presetSaveName = "", presetSaveDesc = "";
    private bool presetSavePerf, presetSaveZones, presetSaveStyle;   // ((1.176) Style: a picture style, PictureStyles.cs)

    // a name that is taken: replace, keep both, or cancel
    private List<string> presetClashNotes = new(), presetClashNotLoaded = new();
    private Preset? presetClash;
    private string presetClashName = "", presetClashFrom = "";
    private bool presetClashOpen;

    // the ReShade side waiting for ReShade
    // an effect that was off and so not compiled: its values set once ReShade has compiled it (for a minute, then given up)
    private JObject? presetFxAgain;
    private bool presetFxAgainExact, presetFxSecondPass;
    private HashSet<string>? presetFxAgainTicks;
    private List<string> presetFxAgainFiles = new();
    private long presetFxAgainUntil;
    private readonly List<string> presetFxNotLoaded = new();   // the last preset capture: our effects that weren't loaded (no values read)
    private JObject? presetFxPending;
    private bool presetFxPendingExact;
    // (1.205.5) the Default look's picture owed to ReShade (the first start, FirstLook 2, or the repair line's and the notice's
    // button): set, then checked once ReShade has taken it (the look's technique switches and the values whose defaults moved), set
    // again up to three times if not, then ReShade's preset saved once, even with its Auto Save off, and the save seen to happen (the
    // player asked for this look; without a save it was gone at the next start). All on the window's draw thread.
    private JObject? pictureOwed;          // the part being set
    private JObject? pictureCheck;         // what "set" is checked against (PictureFixPart)
    private bool pictureOwedExact, pictureFromFirst, pictureWaiting, pictureSaving;
    private int pictureTries, pictureSaveTries;
    private long pictureCheckAt;
    private uint pictureSavesBefore;
    private string pictureSkipped = "";   // the effects ReShade hadn't loaded, for the message
    private string pictureLoadedAs = "";
    private long pictureOldTick;   // the repair line's check: at most every 2 s
    private bool pictureOld, pictureOldKnown;   // ... its answer, and whether it was made with ReShade answering
    private HashSet<string>? presetFxPendingTicks;
    private string presetHash = "";
    private long presetHashTick;

    internal static readonly string[] PresetFxFiles =
        { FxLight, FxDof, FxMotion, FxLensFlare, FxLens, FxBloom, FxDiffusion, FxHalation, FxTonemap, FxGrade, FxFinish };

    private string presetDir = "";
    private string PresetDir
    {
        get
        {
            if (presetDir.Length > 0) return presetDir;
            var d = Path.Combine(PluginInterface.GetPluginConfigDirectory(), "presets");
            try { Directory.CreateDirectory(d); presetDir = d; } catch { /* said when a file is written */ }
            return d;
        }
    }
    private string PresetUndoFile => Path.Combine(PresetDir, "undo.json");
    // whether there is an undo to offer: the disk asked once a second at most, not every frame
    private bool presetHasUndo;
    private long presetHasUndoTick = long.MinValue;
    private bool PresetHasUndo
    {
        get
        {
            var now = Environment.TickCount64;
            if (presetHasUndoTick != long.MinValue && now - presetHasUndoTick < 1000) return presetHasUndo;
            presetHasUndoTick = now;
            try { presetHasUndo = File.Exists(PresetUndoFile); } catch { presetHasUndo = false; }
            return presetHasUndo;
        }
    }
    private int presetPageFrame = -10, presetComboFrame = -10;
    private static string PresetWrittenBy
    {
        get { var v = typeof(Plugin).Assembly.GetName().Version; return v == null ? "Lightwarden" : $"Lightwarden {v.Major}.{v.Minor}.{v.Build}"; }
    }

    private void PresetSay(string text, bool bad = false) { presetMsg = text; presetMsgBad = bad; }

    // ------------------------------------------------------------------------------------------ the list
    private void PresetScan()
    {
        presetScanned = true;
        var keep = presetPick >= 0 && presetPick < presetList.Count ? presetList[presetPick].File + "|" + presetList[presetPick].Name : "";
        presetList.Clear();
        foreach (var (name, json) in ShippedPresets.All)
        {
            var e = new PresetEntry { Name = name, Shipped = true };
            try { var p = PresetCore.FromJson(json); e.Description = p.Description; e.WrittenBy = p.WrittenBy; e.Performance = p.Performance; e.Pictures = p.Pictures.Count; e.PictureOnly = p.PictureOnly; }
            catch (PresetException ex) { e.Error = ex.Message; }
            presetList.Add(e);
        }
        try
        {
            foreach (var f in Directory.EnumerateFiles(PresetDir, "*" + PresetCore.Extension).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            {
                var e = new PresetEntry { File = f, Name = Path.GetFileNameWithoutExtension(f) };
                try
                {
                    var p = PresetCore.ReadFile(f, false);
                    e.Description = p.Description; e.WrittenBy = p.WrittenBy; e.Performance = p.Performance; e.HasZones = p.Zones != null; e.Pictures = p.Pictures.Count;
                    e.PictureOnly = p.PictureOnly;
                }
                catch (PresetException ex) { e.Error = ex.Message; }
                presetList.Add(e);
            }
        }
        catch (Exception ex) { PresetSay("The presets folder can't be read (" + ex.GetType().Name + ").", true); }
        presetPick = presetList.FindIndex(e => e.File + "|" + e.Name == keep);
    }

    private PresetEntry? PresetFind(string name, bool shipped) =>
        presetList.FirstOrDefault(e => e.Shipped == shipped && string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase));

    private Preset PresetRead(PresetEntry e, bool withPictures)
    {
        if (e.Shipped) { var p = PresetCore.FromJson(ShippedPresets.All.First(x => x.name == e.Name).json); p.Name = e.Name; return p; }
        var q = PresetCore.ReadFile(e.File, withPictures);
        q.Name = e.Name;   // the file's name is the preset's name here
        return q;
    }

    // "changed since loading": the look's hash now against the one kept at the load. Worked out again only after a setting changed
    // (twice a second at most while one is being dragged), and every 5 s in case something changed one without saying
    private long presetHashSeen = -1;
    private bool PresetChanged(Configuration c)
    {
        if (c.PresetLoaded.Length == 0) return false;
        var now = Environment.TickCount64;
        if (presetHash.Length == 0 || (configChangedTick != presetHashSeen && now - presetHashTick > 500) || now - presetHashTick > 5000)
        {
            presetHashTick = now;
            presetHashSeen = configChangedTick;
            try { lock (settingsLock) presetHash = PresetCore.LookHash(c, c.QualityLook); } catch { /* the mark stays as it was */ }
        }
        return presetHash != c.PresetLoadedHash;
    }

    // ------------------------------------------------------------------------------------------ the ReShade side
    // ReShade is answering, and each of our effects' files has been looked for (their defaults are what "not named" goes back to)
    private bool PresetFxReady
    {
        get
        {
            var ok = AddonMinorNow >= FxControls.AddonMinor && fx.Open && fx.HasStructure && fx.HaveValues && (fx.Status & FxControls.StBusy) == 0;
            foreach (var f in PresetFxFiles) if (FxDefaults.Get(f) == null && !FxDefaults.Searched(f)) ok = false;
            return ok;
        }
    }
    private int presetFxDefines;   // the last count's compile-time options among the changes

    private static JToken FxToken(FxControls.Uni u, uint[] v)
    {
        JToken One(int k) => u.Base switch
        {
            0 => new JValue(FxControls.F(v[k])),
            3 => new JValue(v[k] != 0),
            2 => new JValue((long)v[k]),
            _ => new JValue((int)v[k]),
        };
        if (u.Comps <= 1) return One(0);
        var a = new JArray();
        for (var k = 0; k < Math.Min(u.Comps, 4); k++) a.Add(One(k));
        return a;
    }

    private static bool FxFromToken(FxControls.Uni u, JToken t, out uint[] v)
    {
        v = new uint[4];
        try
        {
            for (var k = 0; k < Math.Min(Math.Max(u.Comps, 1), 4); k++)
            {
                var x = (t is JArray a ? (k < a.Count ? a[k] : a[^1]) : t)!;
                if (x.Type == JTokenType.Boolean) { var b = x.Value<bool>(); v[k] = u.Base == 0 ? FxControls.U(b ? 1f : 0f) : b ? 1u : 0u; continue; }
                var d = x.Value<double>();
                v[k] = u.Base switch { 0 => FxControls.U((float)d), 3 => d != 0 ? 1u : 0u, 2 => (uint)Math.Max(0, Math.Round(d)), _ => (uint)(int)Math.Round(d) };
            }
            return true;
        }
        catch { return false; }
    }

    private static uint[] FxDefault(FxControls.Uni u, float[] d)
    {
        var v = new uint[4];
        for (var k = 0; k < Math.Min(Math.Max(u.Comps, 1), 4); k++)
        {
            var x = k < d.Length ? d[k] : d[^1];
            v[k] = u.Base switch { 0 => FxControls.U(x), 3 => x != 0f ? 1u : 0u, _ => (uint)(int)MathF.Round(x) };
        }
        return v;
    }

    private static bool FxSame(FxControls.Uni u, uint[] a, uint[] b)
    {
        for (var k = 0; k < Math.Min(Math.Max(u.Comps, 1), 4); k++) if (a[k] != b[k]) return false;
        return true;
    }

    // our effects' values that belong to the screen (listed with this machine's settings, never ticked by default), and their test
    // views and compares (never carried by a preset, never touched by a load or a reset)
    private static bool FxIsMachine(string file, string name) => file == FxTonemap && (name is "TmHdrKnee" or "TmHdrGamma22");
    private static bool FxIsTest(string name) => name.EndsWith("View", StringComparison.Ordinal) || name.EndsWith("Compare", StringComparison.Ordinal)
        || name.EndsWith("Test", StringComparison.Ordinal) || name is "ShowFocus" or "LWLF_Show";
    private static bool FxTechIsTest(string name) => name.EndsWith("Scopes", StringComparison.Ordinal);
    private static string FxMachineKey(string file, string name) => "fx:" + file + ":" + name;

    private string PresetMachineTitle(string name)
    {
        if (!name.StartsWith("fx:", StringComparison.Ordinal)) return PresetFields.Title(name);
        var parts = name.Split(':');
        if (parts.Length != 3) return name;
        var label = fx.Get(parts[1])?.FindUni(parts[2])?.Label ?? "";
        return parts[1].Replace("Lightwarden_", "").Replace(".fx", "") + " (ReShade): " + (label.Length > 0 ? label : parts[2]);
    }

    private static string FxDefineNow(FxControls.Define d, FxDefaults.Info? info) =>
        d.Scope != 0 ? d.Value : info?.Options.FirstOrDefault(o => o.name == d.Name).value ?? "";

    /// <summary>Our effects as ReShade has them now. <paramref name="onlyDiff"/>: only the values that differ from the files'
    /// defaults (a preset); otherwise every value (the undo's copy). Null while ReShade isn't answering.</summary>
    private JObject? PresetFxCapture(bool onlyDiff, HashSet<string>? only = null)
    {
        if (!PresetFxReady) return null;
        var techs = new JObject(); var vals = new JObject(); var defs = new JObject(); var mach = new JObject();
        if (onlyDiff) presetFxNotLoaded.Clear();
        foreach (var file in PresetFxFiles)
        {
            if (only != null && !only.Contains(file)) continue;   // (1.176) a picture style: its effects only
            var e = fx.Get(file);
            if (onlyDiff && (e == null || !e.Loaded)) presetFxNotLoaded.Add(file);
            if (e == null) continue;
            var info = FxDefaults.Get(file);
            var jt = new JObject();
            foreach (var t in e.Techs) if (!(onlyDiff && FxTechIsTest(t.Name)) && fx.TryTech(file, t, out var on)) jt[t.Name] = on;
            if (jt.Count > 0) techs[file] = jt;
            if (!e.Loaded) continue;
            var jv = new JObject();
            foreach (var u in e.Unis)
            {
                if (u.NoSave || !fx.TryValue(file, u, out var v)) continue;
                if (onlyDiff && FxIsTest(u.Name)) continue;
                if (onlyDiff && FxIsMachine(file, u.Name))
                {
                    if (mach[file] is not JObject jm) mach[file] = jm = new JObject();
                    jm[u.Name] = FxToken(u, v);
                    continue;
                }
                // ((1.205.5) a value whose default moved is always named: the part then means the same whatever the files' defaults)
                if (onlyDiff && !FxShift.Has(file, u.Name) && info != null && info.Defaults.TryGetValue(u.Name, out var d) && FxSame(u, v, FxDefault(u, d))) continue;
                jv[u.Name] = FxToken(u, v);
            }
            if (jv.Count > 0 || !onlyDiff) vals[file] = jv;
            var jd = new JObject();
            foreach (var d in e.Defines)
            {
                if (onlyDiff ? d.Scope != 0 : true) jd[d.Name] = FxDefineNow(d, info);
            }
            if (jd.Count > 0) defs[file] = jd;
        }
        var part = new JObject { ["techniques"] = techs, ["values"] = vals, ["defines"] = defs, ["lutPick"] = fx.BrowseName };
        if (onlyDiff) part["fxDefaults"] = FxShift.PartVersion;   // (1.205.5) written with the new defaults (FxShift.cs)
        if (mach.Count > 0) part["machine"] = mach;
        // (1.176) a part for some of the effects only says which: applying it leaves the others alone (the browsed LUT is Grade's)
        if (only != null)
        {
            part["only"] = new JArray(PresetFxFiles.Where(only.Contains).Cast<object>().ToArray());
            if (!only.Contains(FxGrade)) part.Remove("lutPick");
        }
        return part;
    }

    /// <summary>Sets our effects to what <paramref name="part"/> names. A value it doesn't name goes to the file's default
    /// (<paramref name="exact"/>: is left alone, for the undo's whole copy). The screen's values only when ticked
    /// (<paramref name="ticks"/>); test views never. <paramref name="dry"/>: only counts. Returns how many things change, or -1
    /// while ReShade isn't answering.</summary>
    private int PresetFxApply(JObject part, bool exact, bool dry, List<string>? notes = null, HashSet<string>? ticks = null)
    {
        presetFxDefines = 0;
        if (!PresetFxReady) return -1;
        var n = 0;
        var defines = new List<(string file, string name, string value)>();
        // (a part that isn't a table, in a preset someone edited by hand, is read as not there)
        JObject? allT = part["techniques"] as JObject, allV = part["values"] as JObject, allD = part["defines"] as JObject, allM = part["machine"] as JObject;
        // (1.205.5) a part written before the effects' defaults moved (no "fxDefaults": 2) means the old default where it names nothing
        var oldPart = !(part["fxDefaults"] is JValue { Type: JTokenType.Integer } pv && pv.Value<int>() >= FxShift.PartVersion);
        // (1.176) a part that names its effects ("only": a picture style) touches no other effect
        HashSet<string>? onlyFiles = part["only"] is JArray oa
            ? new HashSet<string>(oa.Where(x => x.Type == JTokenType.String).Select(x => x.Value<string>() ?? ""), StringComparer.Ordinal) : null;
        var wait = new List<string>();
        foreach (var file in PresetFxFiles)
        {
            if (onlyFiles != null && !onlyFiles.Contains(file)) continue;
            var e = fx.Get(file);
            var wantT = allT?[file] as JObject;
            var wantV = allV?[file] as JObject;
            var wantD = allD?[file] as JObject;
            if (e == null || (!e.Loaded && e.Techs.Count == 0))
            {
                if (wantV != null && wantV.Count > 0 || wantT != null && wantT.Properties().Any(x => x.Value.Type == JTokenType.Boolean && x.Value.Value<bool>()))
                    notes?.Add(file + " isn't loaded in ReShade, so its values weren't set: tick it once in ReShade's overlay, then load the preset again.");
                continue;
            }
            // not compiled yet (ReShade skips an effect whose techniques are off): its techniques are set now, its values once it is
            if (!e.Loaded && wantV != null && wantV.Count > 0)
            {
                if (wantT != null && wantT.Properties().Any(x => x.Value.Type == JTokenType.Boolean && x.Value.Value<bool>())) wait.Add(file);
                else notes?.Add(file + " is off in ReShade and stays off, so its values weren't set.");
            }
            var info = FxDefaults.Get(file);
            foreach (var t in e.Techs)
            {
                if (!exact && FxTechIsTest(t.Name)) continue;
                if (wantT?[t.Name] is not JValue { Type: JTokenType.Boolean } w || !fx.TryTech(file, t, out var on) || on == w.Value<bool>()) continue;
                n++;
                if (!dry) fx.SetTechnique(file, t, w.Value<bool>());
            }
            if (e.Loaded)
            {
                foreach (var u in e.Unis)
                {
                    if (u.NoSave || !fx.TryValue(file, u, out var cur)) continue;
                    uint[] want;
                    var tok = wantV?[u.Name];
                    if (!exact && FxIsTest(u.Name)) continue;
                    if (!exact && FxIsMachine(file, u.Name))
                    {
                        tok = ticks != null && ticks.Contains(FxMachineKey(file, u.Name)) && allM?[file] is JObject mf ? mf[u.Name] : null;
                        if (tok == null || !FxFromToken(u, tok, out want)) continue;
                    }
                    else if (tok != null) { if (!FxFromToken(u, tok, out want)) continue; }
                    else if (!exact && !u.NoReset && FxShift.TryGet(file, u.Name, oldPart, out var sd)) want = FxDefault(u, sd);   // (1.205.5)
                    else if (!exact && !u.NoReset && info != null && info.Defaults.TryGetValue(u.Name, out var d)) want = FxDefault(u, d);
                    else continue;
                    if (FxSame(u, cur, want)) continue;
                    n++;
                    if (!dry) fx.SetUniform(file, u, want);
                }
            }
            foreach (var d in e.Defines)
            {
                var def = info?.Options.FirstOrDefault(o => o.name == d.Name).value ?? "";
                var cur = FxDefineNow(d, info);
                string want;
                if (wantD?[d.Name] is JValue { Type: JTokenType.String } w) want = (w.Value<string>() ?? "").Trim();
                else if (!exact) want = def;
                else continue;
                if (want == cur) continue;
                n++;
                defines.Add((file, d.Name, want == def ? "" : want));
            }
        }
        // the LUT picked in the browser: a preset that names none means none (the undo's copy: left alone when it has no word on it)
        var pick = part["lutPick"] is JValue { Type: JTokenType.String } lp ? lp.Value<string>() ?? "" : exact ? null : "";
        if (onlyFiles != null && !onlyFiles.Contains(FxGrade)) pick = null;
        if (pick != null && pick != fx.BrowseName)
        {
            n++;
            if (!dry) fx.PickLut(pick);
        }
        // the compile-time options last: ReShade saves the preset and recompiles when one changes
        if (!dry) foreach (var (file, name, value) in defines) fx.SetDefine(file, name, value);
        presetFxDefines = defines.Count;
        if (!dry && wait.Count > 0 && !presetFxSecondPass)
        {
            presetFxAgain = part; presetFxAgainExact = exact; presetFxAgainTicks = ticks; presetFxAgainFiles = wait;
            presetFxAgainUntil = Environment.TickCount64 + 60000;
            notes?.Add(string.Join(", ", wait) + ": switched on in ReShade now; the values are set once it has compiled.");
        }
        return n;
    }

    // once a frame while the window is open: the ReShade side that was waiting for ReShade
    private void PresetFxTick()
    {
        if (presetFxAgain != null && presetFxPending == null)
        {
            if (Environment.TickCount64 > presetFxAgainUntil)
            {
                PresetSay(presetMsg + " " + string.Join(", ", presetFxAgainFiles) + " didn't compile within a minute: its values weren't set. Load the preset again once it is on.", true);
                presetFxAgain = null;
            }
            else if (PresetFxReady && presetFxAgainFiles.All(f => fx.Get(f)?.Loaded == true))
            {
                var again = presetFxAgain; var ticks = presetFxAgainTicks; var exact = presetFxAgainExact;
                presetFxAgain = null; presetFxAgainTicks = null;
                try
                {
                    presetFxSecondPass = true;
                    var n2 = PresetFxApply(again, exact, false, null, ticks);
                    if (n2 > 0) PresetSay(presetMsg + " " + string.Join(", ", presetFxAgainFiles) + " has compiled: " + n2 + " value(s) set.", presetMsgBad);
                }
                catch (Exception ex) { Log.Error(ex, "Lightwarden: a preset's ReShade side couldn't be set."); }
                finally { presetFxSecondPass = false; }
            }
        }
        if (presetFxPending == null || !PresetFxReady) return;
        // (taken out of the waiting place first: whatever happens below, it is not tried again every frame)
        var part = presetFxPending; var pticks = presetFxPendingTicks; var pexact = presetFxPendingExact;
        presetFxPending = null;
        presetFxPendingTicks = null;
        try
        {
            // a load whose ReShade side waited: the undo's copy had no ReShade values then, so they are added now, before any is changed
            if (!pexact && PresetUndoRead(out var u) && u["reshade"] is not JObject)
            {
                var fxAll = PresetFxCapture(false);
                if (fxAll == null) { presetFxPending = part; presetFxPendingTicks = pticks; return; }
                u["reshade"] = fxAll;
                var tmp = PresetUndoFile + ".tmp";
                File.WriteAllText(tmp, u.ToString());
                File.Move(tmp, PresetUndoFile, true);
            }
            var notes = new List<string>();
            var n = PresetFxApply(part, pexact, false, notes, pticks);
            if (n > 0 || notes.Count > 0) PresetSay(presetMsg + " ReShade's side: " + n + " value(s) set." + (notes.Count > 0 ? " " + string.Join(" ", notes) : ""), presetMsgBad);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Lightwarden: a preset's ReShade side couldn't be set.");
            PresetSay(presetMsg + " ReShade's side wasn't set (" + ex.GetType().Name + "): see the Dalamud log.", true);
        }
    }

    // ------------------------------------------------------------------------------------------ (1.205.5) the Default look's picture
    /// <summary>The shipped Default look's ReShade part (null if this build has none).</summary>
    private static JObject? DefaultPicturePart()
    {
        var d = ShippedPresets.All.FirstOrDefault(x => x.name == "Default");
        return d.json == null ? null : PresetCore.FromJson(d.json).Reshade;
    }

    /// <summary>The gentle part, applied exact: the Default look's technique switches and its values whose built-in defaults moved
    /// (FxShift), nothing else (the browsed LUT, the compile-time options and every other value left as they are).</summary>
    private static JObject? PictureFixPart()
    {
        var d = DefaultPicturePart();
        if (d == null) return null;
        var vals = new JObject();
        if (d["values"] is JObject dv)
            foreach (var f in dv.Properties())
            {
                if (f.Value is not JObject fv) continue;
                var keep = new JObject();
                foreach (var k in fv.Properties()) if (FxShift.Has(f.Name, k.Name)) keep[k.Name] = k.Value.DeepClone();
                if (keep.Count > 0) vals[f.Name] = keep;
            }
        return new JObject { ["techniques"] = d["techniques"]?.DeepClone() ?? new JObject(), ["values"] = vals, ["fxDefaults"] = FxShift.PartVersion };
    }

    /// <summary>Sets <paramref name="part"/> and sees it through: checked, set again if needed, then ReShade's preset saved.</summary>
    private void PictureOwe(JObject part, bool exact, bool fromFirst)
    {
        pictureCheck = PictureFixPart();
        if (pictureCheck == null) return;
        pictureOwedExact = exact;
        pictureFromFirst = fromFirst;
        pictureTries = 1;
        pictureWaiting = true;
        pictureSaving = false;
        pictureLoadedAs = config.PresetLoaded + "|" + config.PresetLoadedShipped;
        presetFxPending = part; presetFxPendingExact = exact; presetFxPendingTicks = null;
        pictureOwed = part;
    }

    /// <summary>Something else took over the picture (a load, an undo, a reset, a picture style): it stands, nothing more is set.</summary>
    private void PictureDrop()
    {
        if (pictureOwed == null) return;
        pictureOwed = null;
        if (pictureFromFirst) { config.FirstLook = 0; MarkConfigChanged(); }
    }

    /// <summary>How many of <paramref name="check"/>'s technique switches and values ReShade doesn't have yet, among our effects it has
    /// loaded (one it skipped has no techniques the plugin could switch); hidden values (the add-on refuses edits to them) left out.
    /// -1 while ReShade isn't answering. <paramref name="skipped"/>: the effects it hasn't loaded.</summary>
    private int PictureLeft(JObject check, List<string>? skipped = null)
    {
        if (!PresetFxReady) return -1;
        var n = 0;
        foreach (var file in PresetFxFiles)
        {
            var e = fx.Get(file);
            if (e == null) continue;
            if (!e.Loaded) { skipped?.Add(file); continue; }
            if (check["techniques"]?[file] is JObject wt)
                foreach (var t in e.Techs)
                {
                    if (FxTechIsTest(t.Name) || wt[t.Name] is not JValue { Type: JTokenType.Boolean } w) continue;
                    if (fx.TryTech(file, t, out var on) && on != w.Value<bool>()) n++;
                }
            if (check["values"]?[file] is JObject wv)
                foreach (var u in e.Unis)
                {
                    if (u.Hidden || u.NoSave || wv[u.Name] is not JToken tok) continue;
                    if (!fx.TryValue(file, u, out var cur) || !FxFromToken(u, tok, out var want)) continue;
                    if (!FxSame(u, cur, want)) n++;
                }
        }
        return n;
    }

    // once a frame while the window is open, after PresetFxTick
    private void PictureOwedTick()
    {
        var part = pictureOwed;
        if (part == null) { PictureFirstTick(); return; }
        var c = config;
        var now = Environment.TickCount64;
        // a look loaded by hand meanwhile (or an undo): that one stands
        if (pictureLoadedAs != c.PresetLoaded + "|" + c.PresetLoadedShipped) { PictureDrop(); return; }
        if (pictureSaving)
        {
            if (fx.Saves != pictureSavesBefore)
            {
                pictureOwed = null;
                if (pictureFromFirst) { c.FirstLook = 0; MarkConfigChanged(); }
                Log.Information("Lightwarden: the Default look's picture is set in ReShade and its preset saved (" + (pictureFromFirst ? "the first start" : "the repair") + ").");
                PresetSay("The Default look's picture is set, and ReShade's preset saved." + pictureSkipped, pictureSkipped.Length > 0);
                return;
            }
            if (now < pictureCheckAt) return;
            if (pictureSaveTries < 3) { pictureSaveTries++; fx.RequestSave(); pictureCheckAt = now + 8000; return; }
            pictureOwed = null;   // (the first start's stays owed: FirstLook 2, tried again at the next start)
            Log.Warning("Lightwarden: the Default look's picture is set, but ReShade's preset wasn't saved after 3 requests.");
            PresetSay("The Default look's picture is set, but ReShade's preset couldn't be saved: click Save in ReShade's window "
                + "(or turn its Auto Save on), or it's gone at the next start.", true);
            return;
        }
        // still being set: waiting for ReShade, for an effect to compile, or for the add-on to take the values
        if (presetFxPending != null || presetFxAgain != null || fx.QueueWaiting > 0 || !PresetFxReady) return;
        if (pictureWaiting) { pictureWaiting = false; pictureCheckAt = now + 4000; return; }   // (the values read back a moment later)
        if (now < pictureCheckAt || pictureCheck == null) return;
        var skipped = new List<string>();
        var left = PictureLeft(pictureCheck, skipped);
        if (left < 0) return;
        if (left == 0)
        {
            pictureSkipped = skipped.Count > 0
                ? " Not loaded in ReShade, so left as they are: " + string.Join(", ", skipped) + " (tick them in ReShade's window; with ReShade's "
                  + "\"Load only enabled effects\" on, they load once ticked)."
                : "";
            if (skipped.Count > 0) Log.Information("Lightwarden: the Default look's picture: not loaded in ReShade, so left alone: " + string.Join(", ", skipped) + ".");
            pictureSaving = true;
            pictureSaveTries = 1;
            pictureSavesBefore = fx.Saves;
            fx.RequestSave();   // once, whatever ReShade's Auto Save says
            pictureCheckAt = now + 8000;
            return;
        }
        if (pictureTries < 4)
        {
            pictureTries++;
            pictureWaiting = true;
            presetFxPending = part; presetFxPendingExact = pictureOwedExact; presetFxPendingTicks = null;
            Log.Information("Lightwarden: the Default look's picture: " + left + " thing(s) in ReShade not set yet; set again (try " + pictureTries + ").");
            return;
        }
        pictureOwed = null;   // (the first start's stays owed: FirstLook 2, tried again at the next start)
        Log.Warning("Lightwarden: the Default look's picture: " + left + " thing(s) in ReShade still not set after 4 tries"
            + (pictureFromFirst ? "; tried again at the next start." : "."));
        PresetSay("ReShade didn't take all of the Default look's picture (" + left + " thing(s)). "
            + (pictureFromFirst ? "It's tried again at the next start." : "Check that Lightwarden's effects are ticked in ReShade's window, then try again."), true);
    }

    /// <summary>A first start's picture (FirstLook 2), decided here on the draw thread once ReShade answers: the whole Default part at
    /// the first try; at a later start (it wasn't finished) only what is still wrong, gently; after two starts it gives up (the repair
    /// line can still set it).</summary>
    private void PictureFirstTick()
    {
        var c = config;
        if (c.FirstLook != 2 || firstLookQueued) return;
        if (!string.Equals(c.PresetLoaded, "Default", StringComparison.Ordinal) || !c.PresetLoadedShipped)
        {
            // (a look loaded by hand meanwhile has its own ReShade side: that one stands)
            if (presetFxPending == null && presetFxAgain == null) { firstLookQueued = true; c.FirstLook = 0; MarkConfigChanged(); }
            return;
        }
        if (!PresetFxReady || presetFxPending != null || presetFxAgain != null) return;
        firstLookQueued = true;
        var full = DefaultPicturePart();
        var check = PictureFixPart();
        if (full == null || check == null || c.FirstLookStarts >= 2)
        {
            c.FirstLook = 0; MarkConfigChanged();
            if (c.FirstLookStarts >= 2) Log.Warning("Lightwarden: a first start: the shipped look's Picture side wasn't finished in two starts; "
                + "given up (the preset bar's repair line can still set it).");
            return;
        }
        var retry = c.FirstLookStarts >= 1;
        c.FirstLookStarts++;
        MarkConfigChanged();
        if (retry && PictureLeft(check) == 0)
        {
            c.FirstLook = 0;   // (ReShade has it from its own preset file: it was saved)
            Log.Information("Lightwarden: a first start: the shipped look's Picture side is in ReShade's preset.");
            return;
        }
        if (retry) PictureOwe(check, true, true);   // only what is still wrong; nothing else touched
        else PictureOwe(full, false, true);
        Log.Information("Lightwarden: a first start: the shipped look's Picture side is being set in ReShade" + (retry ? " (again, at a later start)." : "."));
    }

    /// <summary>Our effects still on the old built-in values (before 1.205.5) in most of what moved. At most every 2 s, while the
    /// window is open.</summary>
    private bool PictureOnOldDefaults()
    {
        var now = Environment.TickCount64;
        if (now - pictureOldTick < 2000) return pictureOld;
        pictureOldTick = now;
        var total = 0; var same = 0;
        if (PresetFxReady)
            foreach (var ((file, name), (old, _)) in FxShift.Table)
            {
                var e = fx.Get(file);
                if (e == null || !e.Loaded) continue;
                var u = e.FindUni(name);
                if (u == null || !fx.TryValue(file, u, out var v)) continue;
                total++;
                if (FxSame(u, v, FxDefault(u, old))) same++;
            }
        pictureOld = total >= 10 && same * 5 >= total * 4;
        pictureOldKnown = total >= 10;
        return pictureOld;
    }

    /// <summary>The repair: the gentle part (PictureFixPart), with an undo first.</summary>
    private void PictureRepair()
    {
        var part = PictureFixPart();
        if (part == null) return;
        try { PresetWriteUndo("setting the Default look's picture"); } catch { /* the undo is a convenience: the picture is set anyway */ }
        PictureOwe(part, true, false);
        PresetSay("Setting the Default look's picture in ReShade...");
    }

    private static void DrawPictureRepair(Plugin p, Configuration c)
    {
        if (p.pictureOwed != null || c.FirstLook != 0 || c.PictureNoticeOwed || c.PictureRepairHidden) return;
        // (only on the Default look, or none: a preset of the player's own may mean those values)
        if (c.PresetLoaded.Length > 0 && !(c.PresetLoadedShipped && string.Equals(c.PresetLoaded, "Default", StringComparison.Ordinal))) return;
        if (!p.PictureOnOldDefaults()) return;
        ImGui.PushTextWrapPos(0f);
        ImGui.TextColored(WarnColour, "Lightwarden's picture effects are on their old built-in values (from before 1.205.5), not the Default "
            + "look's: the picture can look washed out or too bright.");
        ImGui.PopTextWrapPos();
        if (ImGui.Button("Set the Default look's picture##lwpicfix")) p.PictureRepair();
        if (ImGui.IsItemHovered()) Ui.Tip("Switches Lightwarden's ReShade effects on as the Default look has them and sets the values that "
            + "changed in 1.205.5 to the look's (nothing else), then saves ReShade's preset. Undo puts it back as it was.");
        ImGui.SameLine();
        if (ImGui.SmallButton("Hide##lwpicfix")) { c.PictureRepairHidden = true; p.MarkConfigChanged(); }
        if (ImGui.IsItemHovered()) Ui.Tip("I mean these values: don't show this again.");
    }

    // ------------------------------------------------------------------------------------------ pictures
    private static string TexturesDir
    {
        get
        {
            var game = FxDefaults.GameDir;
            var own = Path.Combine(game, "reshade-shaders", "Textures");
            if (Directory.Exists(own)) return own;
            foreach (var (dir, _) in TextureSearchPaths()) if (Directory.Exists(dir)) return dir;
            return own;
        }
    }

    // ReShade.ini's TextureSearchPaths ("\**": with its subfolders), the game's own Textures folder first
    private static List<(string dir, bool deep)> TextureSearchPaths()
    {
        var game = FxDefaults.GameDir;
        var list = new List<(string, bool)> { (Path.Combine(game, "reshade-shaders", "Textures"), true) };
        try
        {
            foreach (var line in FxDefaults.ReadShared(Path.Combine(game, "ReShade.ini")).Split('\n'))
            {
                var l = line.Trim();
                if (!l.StartsWith("TextureSearchPaths=", StringComparison.OrdinalIgnoreCase)) continue;
                foreach (var raw in l["TextureSearchPaths=".Length..].Split(','))
                {
                    var s = raw.Trim();
                    if (s.Length == 0) continue;
                    var deep = s.EndsWith("**", StringComparison.Ordinal);
                    if (deep) s = s[..^2];
                    s = s.TrimEnd('\\', '/');
                    if (s.Length == 0 || s == ".") s = game;
                    else if (!Path.IsPathRooted(s)) s = Path.GetFullPath(Path.Combine(game, s));
                    list.Add((s, deep));
                }
            }
        }
        catch { /* the game's own folder is enough */ }
        return list;
    }

    private static string? PictureFind(string name, string where)
    {
        try
        {
            if (where == "luts") { var f = Path.Combine(LutBridge.Folder, name); return File.Exists(f) ? f : null; }
            foreach (var (dir, deep) in TextureSearchPaths())
            {
                if (!Directory.Exists(dir)) continue;
                var f = Path.Combine(dir, name);
                if (File.Exists(f)) return f;
                if (!deep) continue;
                foreach (var hit in Directory.EnumerateFiles(dir, name, SearchOption.AllDirectories)) return hit;
            }
        }
        catch { /* not found */ }
        return null;
    }

    private static string Unquote(string s) => s.Trim().Trim('"');

    // the pictures the settings as they are now use: the two .cube slots and the browsed LUT (the "Lightwarden LUTs" folder), the
    // PNG LUT while its strength is above 0 and the lens dirt picture (and wash) while it's in use (ReShade's Textures folder)
    private List<PresetPicture> PresetPicturesNow(JObject? fxAll, List<string> notes)
    {
        var want = new List<(string name, string where)>();
        void Add(string n, string w) { n = Unquote(n); if (n.Length > 0 && !want.Any(x => x.where == w && string.Equals(x.name, n, StringComparison.OrdinalIgnoreCase))) want.Add((n, w)); }
        if (config.LutA.Length > 0) Add(config.LutA, "luts");
        if (config.LutB.Length > 0) Add(config.LutB, "luts");
        if (fxAll != null)
        {
            if (fxAll["lutPick"] is JValue { Type: JTokenType.String } lp) Add(lp.Value<string>() ?? "", "luts");
            var png = fxAll["values"]?[FxGrade]?["LutPng"];
            if (png != null && png.Type is JTokenType.Float or JTokenType.Integer && png.Value<double>() > 0)
                Add(fxAll["defines"]?[FxGrade]?["LWG_LUT_FILE"]?.Value<string>() ?? "", "textures");
            // the lens dirt picture when one is named, not Lightwarden's own (Lens 1.7.0: Lightwarden_LensDirt.png, in every
            // package); Lens 1.7.0 always shows it (no Look list), an older Lens (or 1.7.0 with its patterns) only with
            // LW_LENS_DIRT_IMAGE on, and then the named colour wash too
            var dirt = Unquote(fxAll["defines"]?[FxLens]?["LW_LENS_DIRT_IMAGE"]?.Value<string>() ?? "0");
            var dirtOn = dirt != "0" && dirt.Length > 0;
            var dirtOnly = fxAll["values"]?[FxLens] is JObject lensVals && lensVals["LensDirtLook"] == null;
            var dirtFile = Unquote(fxAll["defines"]?[FxLens]?["LW_LENS_DIRT_FILE"]?.Value<string>() ?? "");
            if ((dirtOn || dirtOnly) && !string.Equals(dirtFile, LensDirtOwn, StringComparison.OrdinalIgnoreCase)) Add(dirtFile, "textures");
            if (dirtOn && !dirtOnly) Add(fxAll["defines"]?[FxLens]?["LW_LENS_DIRT_WASH_FILE"]?.Value<string>() ?? "", "textures");
        }
        var list = new List<PresetPicture>();
        foreach (var (name, where) in want)
        {
            if (!PresetCore.GoodPictureName(name)) { notes.Add("The picture \"" + name + "\" has a name a preset can't carry: left out."); continue; }
            var f = PictureFind(name, where);
            var pic = new PresetPicture { Name = name, Where = where };
            try
            {
                if (f != null && new FileInfo(f).Length <= 64L << 20) pic.Data = File.ReadAllBytes(f);
                else notes.Add(f == null ? "The picture \"" + name + "\" wasn't found here: the preset names it without carrying it." : "The picture \"" + name + "\" is over 64 MB: named, not carried.");
            }
            catch (Exception ex) { notes.Add("The picture \"" + name + "\" couldn't be read (" + ex.GetType().Name + "): named, not carried."); }
            if (pic.Data != null) { pic.Bytes = pic.Data.Length; pic.Sha256 = PresetCore.Sha256Of(pic.Data); }
            list.Add(pic);
        }
        return list;
    }

    private void PresetPlanPictures(Preset p)
    {
        presetPlanPics.Clear();
        foreach (var pic in p.Pictures)
        {
            var here = PictureFind(pic.Name, pic.Where);
            var folder = pic.Where == "luts" ? LutBridge.Folder : TexturesDir;
            string state;
            if (here != null)
            {
                var same = false;
                try { same = pic.Sha256.Length > 0 && new FileInfo(here).Length == pic.Bytes && PresetCore.Sha256Of(File.ReadAllBytes(here)) == pic.Sha256; } catch { /* counted as different */ }
                state = same || pic.Sha256.Length == 0 ? "here" : "different";
            }
            else state = pic.Data != null ? "copy" : "missing";
            presetPlanPics.Add((pic, state, here ?? Path.Combine(folder, pic.Name)));
        }
    }

    // ------------------------------------------------------------------------------------------ load, reset, undo
    private void PresetBeginLoad(Preset p, string kind = "load", JObject? undoCopy = null, bool shipped = false)
    {
        presetPlanShipped = shipped;
        if (SweepRunning) { PresetSay("Not while the cost sweep is running.", true); return; }
        // (1.176) a picture style holds the Picture part only: loaded as a look it would put every other setting back to its default
        if (kind == "load" && p.PictureOnly) { StyleApply(p); return; }
        try
        {
            lock (settingsLock) presetPlan = kind == "undo" ? null : PresetCore.Plan(p, config, Defaults);
            if (kind == "undo") presetPlan = new PresetPlan { Preset = p };
        }
        catch (Exception ex) { PresetSay("The preset couldn't be worked out (" + ex.GetType().Name + ").", true); return; }
        // the screen's values among our ReShade effects: listed with this machine's settings (HDR), unticked
        if (kind == "load" && p.Reshade?["machine"] is JObject fm && PresetFxReady)
        {
            foreach (var pf in fm.Properties())
            {
                var e = fx.Get(pf.Name);
                if (e == null || !e.Loaded || pf.Value is not JObject names || !PresetFxFiles.Contains(pf.Name)) continue;
                foreach (var pn in names.Properties())
                {
                    var u = e.FindUni(pn.Name);
                    if (u == null || !FxIsMachine(pf.Name, pn.Name) || !fx.TryValue(pf.Name, u, out var cur) || !FxFromToken(u, pn.Value, out var want) || FxSame(u, cur, want)) continue;
                    presetPlan!.Machine.Add(new PresetMachineItem
                    {
                        Name = FxMachineKey(pf.Name, pn.Name), Kind = PresetFields.Kind.Hdr,
                        Now = FxToken(u, cur).ToString(Newtonsoft.Json.Formatting.None), Then = FxToken(u, want).ToString(Newtonsoft.Json.Formatting.None),
                    });
                }
            }
            presetPlan!.Machine.Sort((a, b) => a.Kind != b.Kind ? a.Kind.CompareTo(b.Kind) : string.CompareOrdinal(a.Name, b.Name));
        }
        presetPlanKind = kind;
        presetPlanUndo = undoCopy;
        try
        {
            // (-1: ReShade isn't answering, or the preset has no ReShade part; the summary says which)
            presetPlanFx = p.Reshade != null ? PresetFxApply(p.Reshade, kind == "undo", true) : kind == "reset" ? PresetFxApply(new JObject { ["fxDefaults"] = FxShift.PartVersion }, false, true) : -1;
            presetPlanFxDefines = presetFxDefines;
            PresetPlanPictures(p);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Lightwarden: a preset's summary couldn't be worked out.");
            PresetSay("The preset couldn't be worked out (" + ex.GetType().Name + "): nothing was changed.", true);
            presetPlan = null;
            return;
        }
        presetPlanOpen = true;
    }

    private void PresetWriteUndo(string what)
    {
        JObject copy;
        lock (settingsLock) copy = PresetCore.UndoCopy(config);
        var o = new JObject
        {
            ["what"] = what,
            ["when"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
            ["loaded"] = config.PresetLoaded,
            ["loadedHash"] = config.PresetLoadedHash,
            ["loadedShipped"] = config.PresetLoadedShipped,
            ["settings"] = copy,
            // (1.176) the quality levels' and the picture style's state as it was (Lightwarden's own state, so not in "settings")
            ["quality"] = new JObject
            {
                ["picked"] = JObject.FromObject(config.QualityPicked), ["look"] = JObject.FromObject(config.QualityLook),
                ["style"] = config.PictureStyle, ["styleOwn"] = config.PictureStyleOwn,
            },
        };
        var fxAll = PresetFxCapture(false);
        if (fxAll != null) o["reshade"] = fxAll;
        var tmp = PresetUndoFile + ".tmp";
        File.WriteAllText(tmp, o.ToString());
        File.Move(tmp, PresetUndoFile, true);
        // the very first time, a second copy that nothing ever writes over (the undo is one step; this is the way back from before presets)
        var first = Path.Combine(PresetDir, "before-first-preset.json");
        try { if (!File.Exists(first)) File.Copy(PresetUndoFile, first, false); } catch { /* the undo itself is written */ }
    }

    private void PresetCommit()
    {
        var plan = presetPlan;
        if (plan == null) return;
        var p = plan.Preset;
        var notes = new List<string>();
        try
        {
            if (presetPlanKind == "undo")
            {
                lock (settingsLock) { notes.AddRange(PresetCore.Restore((JObject)presetPlanUndo!["settings"]!, config)); PresetAfter(config); }
                QualityRestore(presetPlanUndo["quality"] as JObject);   // (1.176)
                config.PresetLoaded = presetPlanUndo["loaded"]?.Value<string>() ?? "";
                config.PresetLoadedHash = presetPlanUndo["loadedHash"]?.Value<string>() ?? "";
                config.PresetLoadedShipped = presetPlanUndo["loadedShipped"]?.Value<bool>() ?? false;
                presetFxPending = null;   // (a load's ReShade side still waiting is dropped with the load)
                presetFxPendingTicks = null;
                presetFxAgain = null;
                PictureDrop();   // (1.205.5)
                if (presetPlanUndo["reshade"] is JObject fxBack) PresetFxQueue(fxBack, true, notes);
                try { File.Delete(PresetUndoFile); } catch { /* it would only offer the same undo again */ }
                PresetSay("Back to before " + (presetPlanUndo["what"]?.Value<string>() ?? "the last load") + "." + Tail(notes));
            }
            else
            {
                // the undo's copy first: without it nothing is changed
                presetFxPending = null; presetFxPendingTicks = null; presetFxAgain = null;   // (an earlier load's ReShade side still waiting goes with it)
                PictureDrop();   // (1.205.5)
                PresetWriteUndo(presetPlanKind == "reset" ? "the reset to defaults" : "loading \"" + p.Name + "\"");
                var copied = 0;
                foreach (var (pic, state, dest) in presetPlanPics)
                {
                    if (state != "copy" || pic.Data == null) continue;
                    try { Directory.CreateDirectory(Path.GetDirectoryName(dest)!); File.WriteAllBytes(dest, pic.Data); copied++; }
                    catch (Exception ex) { notes.Add("The picture \"" + pic.Name + "\" couldn't be copied in (" + ex.GetType().Name + ")."); }
                }
                lock (settingsLock)
                {
                    notes.AddRange(PresetCore.Apply(plan, config, Defaults)); PresetAfter(config);
                    // (1.176) the quality levels stay as picked: worked out again from the look just loaded (a performance preset's
                    // own values stand instead). The picture is the loaded look's own again
                    Quality.AfterLook(config, config.QualityPicked, config.QualityLook, presetPlanKind == "load" && p.Performance);
                }
                config.PictureStyle = ""; config.PictureStyleOwn = "";
                var fxTicks = new HashSet<string>(plan.Machine.Where(m => m.Tick && m.Name.StartsWith("fx:", StringComparison.Ordinal)).Select(m => m.Name));
                if (p.Reshade != null) PresetFxQueue(p.Reshade, false, notes, fxTicks);
                else if (presetPlanKind == "reset") PresetFxQueue(new JObject { ["fxDefaults"] = FxShift.PartVersion }, false, notes);   // ((1.205.5) the files' new defaults)
                if (p.Reshade != null && presetPlanShipped && presetPlanKind == "load") config.EffectOrderOwed = true;   // ((1.207.1) and in order)
                if (presetPlanKind == "reset") { config.PresetLoaded = ""; config.PresetLoadedHash = ""; config.PresetLoadedShipped = false; }
                else
                {
                    config.PresetLoaded = p.Name;
                    config.PresetLoadedShipped = presetPlanShipped;
                    lock (settingsLock) config.PresetLoadedHash = PresetCore.LookHash(config, config.QualityLook);
                }
                var ticked = plan.Machine.Count(m => m.Tick);
                PresetSay((presetPlanKind == "reset" ? "The look is back at its defaults: " : "Loaded \"" + p.Name + "\": ")
                    + plan.LookChanges + " setting(s) changed"
                    + (ticked > 0 ? ", " + ticked + " of this machine's" : "")
                    + (plan.ZonesTick && plan.HasZones ? ", zone edits added" : "")
                    + (copied > 0 ? ", " + copied + " picture(s) copied in (ReShade reads a new picture when its effects are next reloaded)" : "")
                    + ". Undo puts it all back." + Tail(notes));
            }
            presetHash = "";
            presetHasUndoTick = long.MinValue;
            MarkConfigChanged();
            SaveConfigNow();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Lightwarden: a preset couldn't be applied.");
            PresetSay("That didn't work (" + ex.GetType().Name + "): see the Dalamud log. If settings changed, Undo puts them back.", true);
        }
        presetPlan = null;
        presetPlanUndo = null;

        static string Tail(List<string> n) => n.Count == 0 ? "" : " " + string.Join(" ", n.Take(4)) + (n.Count > 4 ? " (and " + (n.Count - 4) + " more notes)" : "");
    }

    // after a preset's values are in: the options the window no longer shows stay where they are kept (a preset can't switch on
    // something there is no control to switch off), and the compares stay off while their boxes are hidden
    private static void PresetAfter(Configuration c)
    {
        // ((1.205) a loaded look can't turn on what the public build leaves out: those settings aren't in it)
        if (!ShowRetired)
        {
            c.AfClipFixes = true; c.AfHintFixes = true; c.AfCalm = true; c.MapZoneInReplays = true; c.SkyInCopies = true;
            c.SnowOnWhite = false; c.WorldGi = false; c.GiLampsBounce = false; c.PlanarRemember = false;
        }
        RetireOptions(c);
    }

    private void PresetFxQueue(JObject part, bool exact, List<string> notes, HashSet<string>? ticks = null)
    {
        if (PresetFxApply(part, exact, false, notes, ticks) >= 0) return;
        presetFxPending = part;
        presetFxPendingExact = exact;
        presetFxPendingTicks = ticks;
        notes.Add("ReShade isn't answering right now: its side is set as soon as it does, while this window is open.");
    }

    private bool PresetUndoRead(out JObject o)
    {
        o = new JObject();
        try
        {
            if (!File.Exists(PresetUndoFile)) return false;
            o = JObject.Parse(File.ReadAllText(PresetUndoFile));
            return o["settings"] is JObject;
        }
        catch { return false; }
    }

    // ------------------------------------------------------------------------------------------ save, import, export, copy, paste
    private Preset PresetCaptureNow(string name, string description, bool performance, bool zones, List<string> notes)
    {
        Preset p;
        lock (settingsLock)
        {
            // (1.176) a preset holds the look: the quality levels picked on top of it are lifted for the moment it is read
            var lifted = Quality.Lift(config, config.QualityPicked, config.QualityLook);
            try { p = PresetCore.Capture(config, Defaults, name, description, performance, zones, PresetWrittenBy); }
            finally { Quality.Unlift(config, lifted); }
        }
        p.Reshade = PresetFxCapture(true);
        if (p.Reshade == null) notes.Add("ReShade wasn't answering: the preset has Lightwarden's own settings but not its ReShade effects' values.");
        else if (presetFxNotLoaded.Count > 0) notes.Add("Off in ReShade, so saved as off and without values: " + string.Join(", ", presetFxNotLoaded) + ".");
        p.Pictures = PresetPicturesNow(PresetFxCapture(false), notes);
        return p;
    }

    private bool PresetWrite(Preset p, string name, List<string> notes, string verb)
    {
        var file = Path.Combine(PresetDir, PresetCore.FileNameFor(name) + PresetCore.Extension);
        try
        {
            p.Name = Path.GetFileNameWithoutExtension(file);
            PresetCore.WriteFile(file, p);
            PresetScan();
            presetPick = presetList.FindIndex(e => !e.Shipped && string.Equals(e.File, file, StringComparison.OrdinalIgnoreCase));
            PresetSay(verb + " \"" + p.Name + "\" (" + p.Settings.Count + " settings that differ from the defaults"
                + (p.Pictures.Count(x => x.Data != null) > 0 ? ", " + p.Pictures.Count(x => x.Data != null) + " picture(s) inside" : "") + ")."
                + (notes.Count > 0 ? " " + string.Join(" ", notes) : ""), false);
            return true;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Lightwarden: a preset couldn't be written.");
            PresetSay("The preset couldn't be written (" + (ex is PresetException ? ex.Message : ex.GetType().Name) + "): nothing was saved.", true);
            return false;
        }
    }

    // writing over one of mine: what couldn't be read from ReShade just now is kept as the file had it, not lost
    private static void PresetKeepOld(Preset p, string file, List<string> notLoaded, List<string> notes)
    {
        Preset old;
        try { old = PresetCore.ReadFile(file); } catch (Exception) { return; }
        if (old.Reshade == null) return;
        if (p.Reshade == null)
        {
            p.Reshade = old.Reshade; p.Pictures = old.Pictures;
            notes.Clear();
            notes.Add("ReShade wasn't answering: the preset keeps the ReShade values and pictures it had.");
            return;
        }
        var kept = new List<string>();
        foreach (var f in notLoaded)
        {
            // ((1.205.5) a part from before 1.205.5: its unnamed moved values meant the old defaults, an effect with none named too)
            var oldMeaning = !(old.Reshade["fxDefaults"] is JValue { Type: JTokenType.Integer } ov && ov.Value<int>() >= FxShift.PartVersion);
            foreach (var key in new[] { "values", "defines" })
            {
                var had = (old.Reshade[key] as JObject)?[f] as JObject;
                if (key == "values" && oldMeaning && (had == null || had.Count == 0) && FxShift.Table.Keys.Any(k => k.file == f)) had = new JObject();
                else if (had == null || had.Count == 0) continue;
                if (p.Reshade[key] is not JObject now) p.Reshade[key] = now = new JObject();
                if (now[f] is JObject) continue;
                var copy = (JObject)had.DeepClone();
                // ((1.205.5) the new part is read with the new defaults: an old part's unnamed moved values meant the old ones)
                if (key == "values" && oldMeaning)
                    foreach (var ((sf, sn), (sold, _)) in FxShift.Table)
                        if (sf == f && copy[sn] == null) copy[sn] = sold.Length == 1 ? new JValue(sold[0]) : new JArray(sold.Select(x => (object)x).ToArray());
                now[f] = copy;
                if (!kept.Contains(f)) kept.Add(f);
            }
        }
        if (kept.Count == 0) return;
        foreach (var pic in old.Pictures) if (!p.Pictures.Any(x => x.Where == pic.Where && string.Equals(x.Name, pic.Name, StringComparison.OrdinalIgnoreCase))) p.Pictures.Add(pic);
        notes.Add(string.Join(", ", kept) + " isn't loaded in ReShade now: the preset keeps the values it had for it.");
    }

    // a name for "keep both": "Name (2)", "Name (3)", ...
    private string PresetFreeName(string name)
    {
        for (var i = 2; i < 1000; i++)
        {
            var n = name + " (" + i + ")";
            if (!File.Exists(Path.Combine(PresetDir, PresetCore.FileNameFor(n) + PresetCore.Extension)) && !ShippedPresets.All.Any(x => string.Equals(x.name, n, StringComparison.OrdinalIgnoreCase))) return n;
        }
        return name + " " + DateTime.Now.Ticks;
    }

    private bool PresetNameTaken(string name, out bool shipped)
    {
        var fn = PresetCore.FileNameFor(name);
        shipped = ShippedPresets.All.Any(x => string.Equals(x.name, fn, StringComparison.OrdinalIgnoreCase));
        return shipped || File.Exists(Path.Combine(PresetDir, fn + PresetCore.Extension));
    }

    // a preset to be stored under a name: straight in when the name is free, the question when it is taken
    private void PresetStore(Preset p, string name, string from)
    {
        name = PresetCore.FileNameFor(name);
        if (PresetNameTaken(name, out _))
        {
            presetClash = p; presetClashName = name; presetClashFrom = from; presetClashOpen = true;
            presetClashNotes = new List<string>(); presetClashNotLoaded = new List<string>();
            return;
        }
        if (PresetWrite(p, name, new List<string>(), from == "import" ? "Imported" : "Saved") && from == "save") PresetMarkLoaded(name);
    }

    private void PresetMarkLoaded(string name)
    {
        config.PresetLoaded = name;
        config.PresetLoadedShipped = false;
        lock (settingsLock) config.PresetLoadedHash = PresetCore.LookHash(config, config.QualityLook);
        presetHash = "";
        MarkConfigChanged();
    }

    // Save: over the loaded preset when it is one of mine, else "save as" (a shipped one is never overwritten)
    private void PresetSave()
    {
        var mine = config.PresetLoaded.Length > 0 && !config.PresetLoadedShipped ? PresetFind(config.PresetLoaded, false) : null;
        if (mine == null || mine.Error.Length > 0)
        {
            presetSaveName = config.PresetLoaded.Length > 0 ? PresetFreeName(config.PresetLoaded) : "My preset";
            presetSaveDesc = ""; presetSavePerf = false; presetSaveZones = false; presetSaveStyle = false; presetSaveOpen = true;
            return;
        }
        var notes = new List<string>();
        var p = PresetCaptureNow(mine.Name, mine.Description, mine.Performance, mine.HasZones, notes);
        PresetKeepOld(p, mine.File, new List<string>(presetFxNotLoaded), notes);
        if (PresetWrite(p, mine.Name, notes, "Saved")) PresetMarkLoaded(mine.Name);
    }

    private void PresetImport(string path)
    {
        try
        {
            var p = PresetCore.ReadFile(path);   // refused here when damaged: nothing is copied
            PresetStore(p, Path.GetFileNameWithoutExtension(path), "import");
        }
        catch (PresetException ex) { PresetSay("Not imported: " + ex.Message, true); }
        catch (Exception ex) { PresetSay("Not imported (" + ex.GetType().Name + ").", true); }
    }

    // ------------------------------------------------------------------------------------------ the window
    // above the tabs, on every page: the loaded preset and its mark, the list to switch, Save and Undo
    private static void DrawPresetBar(Plugin p, Configuration c)
    {
        if (!p.presetScanned) p.PresetScan();
        p.FxFrameStart();          // the add-on keeps our effects' values fresh while this window is open (a few microseconds)
        p.PresetFxTick();
        try { p.PictureOwedTick(); }   // (1.205.5) the Default look's picture seen through (and a first start's decided)
        catch (Exception ex) { p.pictureOwed = null; Log.Error(ex, "Lightwarden: the Default look's picture couldn't be seen through."); }
        try { p.LensDirtNudgeTick(); }   // (1.207) "Lens dirt" from the old Default's 0.1 to 0.05, once
        catch (Exception ex) { p.config.LensDirtNudgeOwed = false; Log.Error(ex, "Lightwarden: \"Lens dirt\" couldn't be moved to 0.05."); }
        try { p.EffectOrderTick(); }   // (1.207.1) our six effects in their drawing order, when owed
        catch (Exception ex) { p.config.EffectOrderOwed = false; Log.Error(ex, "Lightwarden: the effects couldn't be put in order."); }
        var changed = p.PresetChanged(c);
        var shown = c.PresetLoaded.Length == 0 ? "(none loaded)" : c.PresetLoaded + (changed ? " *" : "");
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted("Preset");
        ImGui.SameLine();
        ImGui.SetNextItemWidth(260f);
        if (ImGui.BeginCombo("##lwpresetbar", shown))
        {
            // (files dropped into the folder show up: read again when the list opens)
            var cf = ImGui.GetFrameCount();
            if (cf - p.presetComboFrame > 1) p.PresetScan();
            p.presetComboFrame = cf;
            for (var i = 0; i < p.presetList.Count; i++)
            {
                var e = p.presetList[i];
                if (e.Error.Length > 0) { ImGui.TextDisabled(e.Label + "  (damaged)"); continue; }
                var isLoaded = string.Equals(e.Name, c.PresetLoaded, StringComparison.OrdinalIgnoreCase) && e.Shipped == c.PresetLoadedShipped;
                if (ImGui.Selectable(e.Label + "##lwpb" + i, isLoaded))
                {
                    try { p.PresetBeginLoad(p.PresetRead(e, true), shipped: e.Shipped); }
                    catch (PresetException ex) { p.PresetSay("Not loaded: " + ex.Message, true); }
                }
                if (e.Description.Length > 0 && ImGui.IsItemHovered()) Ui.Tip(e.Description);
            }
            ImGui.EndCombo();
        }
        if (ImGui.IsItemHovered()) Ui.Tip(c.PresetLoaded.Length == 0 ? "No preset loaded. Pick one to load it, or Save to make one." : "The preset loaded last" + (changed ? "; the star means settings have changed since." : ".") + " Undo puts everything back.");
        ImGui.SameLine();
        if (ImGui.Button("Save##lwpresetbar")) p.PresetSave();
        if (ImGui.IsItemHovered()) Ui.Tip(c.PresetLoaded.Length > 0 && !c.PresetLoadedShipped
            ? "Writes your settings as they are now over \"" + c.PresetLoaded + "\"."
            : "Saves your settings as a new preset: it asks for a name (a shipped preset is never written over).");
        ImGui.SameLine();
        var hasUndo = p.PresetHasUndo;
        ImGui.BeginDisabled(!hasUndo);
        if (ImGui.Button("Undo##lwpresetbar") && p.PresetUndoRead(out var u))
            p.PresetBeginLoad(new Preset { Name = u["what"]?.Value<string>() ?? "", Reshade = u["reshade"] as JObject }, "undo", u);
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip(hasUndo
            ? "One step back: everything as it was before the last load or reset. Kept through a restart."
            : "Nothing to undo: no preset has been loaded since the last undo.");
        var desc = p.PresetFind(c.PresetLoaded, c.PresetLoadedShipped)?.Description ?? "";
        if (desc.Length > 0) { ImGui.PushTextWrapPos(0f); ImGui.TextDisabled(desc); ImGui.PopTextWrapPos(); }
        if (p.presetMsg.Length > 0)
        {
            ImGui.PushTextWrapPos(0f);
            if (p.presetMsgBad) ImGui.TextColored(WarnColour, p.presetMsg); else ImGui.TextDisabled(p.presetMsg);
            ImGui.PopTextWrapPos();
        }
        DrawPictureRepair(p, c);   // (1.205.5)
        DrawEffectOrder(p, c);     // (1.207.1) FxTabs.cs
        DrawPictureNotice(p, c);   // (1.205.5) PictureNotice.cs
        DrawPresetPopups(p, c);
        p.presetDialogs.Draw();
        ImGui.Separator();
    }

    private static void DrawPresetsPage(Plugin p, Configuration c)
    {
        Help("A preset is one file with every Lightwarden setting that shapes the look, the plugin's and its ReShade effects', and the LUT "
            + "and lens dirt pictures it uses. Only what differs from the defaults is written, so a preset keeps working across updates.\n"
            + "Settings that belong to this PC (shadow map sizes, budgets, HDR, recording, hotkeys, test views) are kept in their own part of "
            + "the file and only load when you tick them. Loading always shows a summary first and can be undone once.\n"
            + "Cost: nothing in the frame. While this window is open the add-on reads the ReShade effects' values about ten times a second (a "
            + "few microseconds), as it did on the Picture pages.");
        var pf = ImGui.GetFrameCount();
        if (pf - p.presetPageFrame > 1) p.PresetScan();   // the page was just opened: the folder read again
        p.presetPageFrame = pf;
        var changed = p.PresetChanged(c);
        ImGui.TextUnformatted(c.PresetLoaded.Length == 0 ? "Loaded: none." : "Loaded: " + c.PresetLoaded + (c.PresetLoadedShipped ? " (shipped)" : "")
            + (changed ? ", changed since." : ", unchanged since."));
        ImGui.Separator();
        if (ImGui.SmallButton("Refresh##lwpresets")) p.PresetScan();
        if (ImGui.IsItemHovered()) Ui.Tip("Reads the presets folder again: files you drop there show up in the list.");
        ImGui.SameLine();
        if (ImGui.SmallButton("Open presets folder##lwpresets"))
        {
            try { Process.Start(new ProcessStartInfo { FileName = p.PresetDir, UseShellExecute = true }); } catch { p.PresetSay("The folder couldn't be opened.", true); }
        }
        if (ImGui.IsItemHovered()) Ui.Tip(p.PresetDir);

        if (ImGui.BeginChild("##lwpresetlist", new Vector2(0f, Math.Clamp(p.presetList.Count, 3, 12) * (ImGui.GetTextLineHeightWithSpacing() + 4f) + 8f), true))
        {
            for (var i = 0; i < p.presetList.Count; i++)
            {
                var e = p.presetList[i];
                var label = e.Label + (e.Performance ? "  [performance]" : "") + (e.HasZones ? "  [zone edits]" : "") + (e.Error.Length > 0 ? "  (damaged)" : "");
                if (ImGui.Selectable(label + "##lwpl" + i, p.presetPick == i)) p.presetPick = i;
                if (ImGui.IsItemHovered()) Ui.Tip(e.Error.Length > 0 ? e.Error : (e.Description.Length > 0 ? e.Description + "\n" : "")
                    + (e.WrittenBy.Length > 0 ? "Written by " + e.WrittenBy + ". " : "") + (e.Pictures > 0 ? e.Pictures + " picture(s). " : "")
                    + (e.Shipped ? "Comes with the plugin; an update may replace it." : Path.GetFileName(e.File)));
            }
        }
        ImGui.EndChild();
        var sel = p.presetPick >= 0 && p.presetPick < p.presetList.Count ? p.presetList[p.presetPick] : null;
        var usable = sel != null && sel.Error.Length == 0;

        ImGui.BeginDisabled(!usable);
        if (ImGui.Button("Load##lwpresets"))
        {
            try { p.PresetBeginLoad(p.PresetRead(sel!, true), shipped: sel!.Shipped); } catch (PresetException ex) { p.PresetSay("Not loaded: " + ex.Message, true); }
        }
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Shows what the picked preset would change, with ticks for this machine's settings, then loads it.");
        ImGui.SameLine();
        if (ImGui.Button("Save as...##lwpresets"))
        {
            p.presetSaveName = c.PresetLoaded.Length > 0 && !c.PresetLoadedShipped ? c.PresetLoaded : "My preset";
            p.presetSaveDesc = ""; p.presetSavePerf = false; p.presetSaveZones = false; p.presetSaveStyle = false; p.presetSaveOpen = true;
        }
        if (ImGui.IsItemHovered()) Ui.Tip("Your settings as they are now, as a new preset in the presets folder.");
        ImGui.SameLine();
        ImGui.BeginDisabled(!usable);
        if (ImGui.Button("Export...##lwpresets"))
        {
            var e = sel!;
            p.presetDialogs.SaveFileDialog("Export the preset", "Lightwarden preset{.lwpreset}", PresetCore.FileNameFor(e.Name), PresetCore.Extension, (ok, path) =>
            {
                if (!ok || string.IsNullOrEmpty(path)) return;
                try
                {
                    if (!path.EndsWith(PresetCore.Extension, StringComparison.OrdinalIgnoreCase)) path += PresetCore.Extension;
                    if (e.Shipped) PresetCore.WriteFile(path, p.PresetRead(e, true)); else File.Copy(e.File, path, true);
                    p.PresetSay("Exported to " + path + ".");
                }
                catch (Exception ex) { p.PresetSay("Not exported (" + ex.GetType().Name + ").", true); }
            });
        }
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Writes the picked preset as one file wherever you choose, to hand to someone.");
        ImGui.SameLine();
        if (ImGui.Button("Import...##lwpresets"))
            p.presetDialogs.OpenFileDialog("Import a preset", "Lightwarden preset{.lwpreset}", (ok, path) => { if (ok && !string.IsNullOrEmpty(path)) p.PresetImport(path); });
        if (ImGui.IsItemHovered()) Ui.Tip("Copies a .lwpreset file into the presets folder (it is checked first; a damaged one is refused). Load it from the list after.");

        ImGui.BeginDisabled(!usable);
        if (ImGui.Button("Copy##lwpresets"))
        {
            try
            {
                var q = p.PresetRead(sel!, false);
                ImGui.SetClipboardText(PresetCore.ToText(q));
                p.PresetSay("\"" + sel!.Name + "\" is on the clipboard as text" + (q.Pictures.Count > 0
                    ? ". Its pictures aren't in the text; it expects: " + string.Join(", ", q.Pictures.Select(x => x.Name)) + "." : "."));
            }
            catch (PresetException ex) { p.PresetSay("Not copied: " + ex.Message, true); }
        }
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("The picked preset as one line of text, for a chat message. Settings only: pictures are named, not carried.");
        ImGui.SameLine();
        if (ImGui.Button("Paste##lwpresets"))
        {
            try
            {
                var q = PresetCore.FromText(ImGui.GetClipboardText() ?? "");
                if (q.Name.Length == 0) q.Name = "Pasted preset";
                p.PresetBeginLoad(q);
            }
            catch (PresetException ex) { p.PresetSay("Not pasted: " + ex.Message, true); }
            catch (Exception ex) { p.PresetSay("Not pasted (" + ex.GetType().Name + ").", true); }
        }
        if (ImGui.IsItemHovered()) Ui.Tip("Loads a preset copied as text (the same summary first). To keep it, Save as after loading.");
        ImGui.SameLine();
        var hasUndo = p.PresetHasUndo;
        ImGui.BeginDisabled(!hasUndo);
        if (ImGui.Button("Undo##lwpresets") && p.PresetUndoRead(out var u))
            p.PresetBeginLoad(new Preset { Name = u["what"]?.Value<string>() ?? "", Reshade = u["reshade"] as JObject }, "undo", u);
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("One step back: everything as it was before the last load or reset.");
        ImGui.SameLine();
        if (ImGui.Button("Reset everything to defaults...##lwpresets"))
        {
            Preset d;
            lock (p.settingsLock) d = PresetCore.PlanDefaults(c, Defaults).Preset;
            p.PresetBeginLoad(d, "reset");
        }
        if (ImGui.IsItemHovered()) Ui.Tip("The look back to Lightwarden's defaults, the plugin's settings and its ReShade effects' values. This machine's "
            + "settings and your zone edits stay. A summary first, and Undo puts it back.");
        ImGui.BeginDisabled(sel == null || sel.Shipped);
        ImGui.SameLine();
        if (ImGui.Button("Show file##lwpresets") && sel != null)
        {
            try { Process.Start(new ProcessStartInfo { FileName = "explorer.exe", Arguments = "/select,\"" + sel.File + "\"", UseShellExecute = true }); } catch { /* the folder button does */ }
        }
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Shows the picked preset's file in Explorer (to rename or delete it there; Lightwarden deletes nothing).");
    }

    private static void DrawPresetPopups(Plugin p, Configuration c)
    {
        // ---- the summary before a load, a reset or an undo
        if (p.presetPlanOpen) { ImGui.OpenPopup("Preset###lwpresetplan"); p.presetPlanOpen = false; }
        var open = true;
        ImGui.SetNextWindowSize(new Vector2(620f, 0f), ImGuiCond.Appearing);
        if (ImGui.BeginPopupModal("Preset###lwpresetplan", ref open, ImGuiWindowFlags.AlwaysAutoResize))
        {
            var plan = p.presetPlan;
            if (plan == null) ImGui.CloseCurrentPopup();
            else
            {
                var q = plan.Preset;
                ImGui.PushTextWrapPos(600f);
                if (p.presetPlanKind == "undo")
                {
                    ImGui.TextUnformatted("Undo: back to before " + q.Name + ".");
                    ImGui.TextDisabled("Every setting goes back to what it was then, this machine's and your zone edits included"
                        + (p.presetPlanUndo?["reshade"] is JObject ? ", and Lightwarden's ReShade effects with them." : ". (ReShade's side wasn't kept: it wasn't answering then.)"));
                }
                else
                {
                    ImGui.TextUnformatted(p.presetPlanKind == "reset" ? "Reset the look to Lightwarden's defaults" : "Load \"" + q.Name + "\"");
                    if (q.Description.Length > 0) ImGui.TextDisabled(q.Description);
                    if (q.WrittenBy.Length > 0) ImGui.TextDisabled("Written by " + q.WrittenBy + (q.Performance ? ". A performance preset." : "."));
                    ImGui.Separator();
                    ImGui.TextUnformatted(plan.LookChanges + " of Lightwarden's settings change"
                        + (p.presetPlanFx > 0 ? ", and " + p.presetPlanFx + " of its ReShade effects' values." : p.presetPlanFx == 0 ? "; its ReShade effects' values are already the same."
                           : q.Reshade != null || p.presetPlanKind == "reset" ? ". ReShade isn't answering now: its side is set when it does." : ". The preset has no ReShade part."));
                    if (plan.LookChanges > 0 && ImGui.IsItemHovered()) Ui.Tip(string.Join(", ", plan.LookNames.Take(60)) + (plan.LookNames.Count > 60 ? ", ..." : ""));

                    if (plan.Machine.Count > 0)
                    {
                        ImGui.Separator();
                        ImGui.TextUnformatted("This machine's settings in the preset (only the ticked ones are loaded):");
                        var rows = plan.Machine.Count + plan.Machine.Select(m => m.Kind).Distinct().Count();
                        var boxed = rows > 12;
                        if (boxed) ImGui.BeginChild("##lwpmlist", new Vector2(600f, 12.5f * ImGui.GetFrameHeightWithSpacing()), true);
                        PresetFields.Kind? head = null;
                        for (var i = 0; i < plan.Machine.Count; i++)
                        {
                            var m = plan.Machine[i];
                            if (head != m.Kind)
                            {
                                head = m.Kind;
                                var kind = m.Kind;
                                ImGui.TextDisabled(PresetFields.Label(kind));
                                ImGui.SameLine();
                                if (ImGui.SmallButton("all##lwpm" + (int)kind)) foreach (var x in plan.Machine) if (x.Kind == kind) x.Tick = true;
                                ImGui.SameLine();
                                if (ImGui.SmallButton("none##lwpm" + (int)kind)) foreach (var x in plan.Machine) if (x.Kind == kind) x.Tick = false;
                            }
                            ImGui.Checkbox(p.PresetMachineTitle(m.Name) + ": " + m.Now + " -> " + m.Then + "##lwpmi" + i, ref m.Tick);
                        }
                        if (boxed) ImGui.EndChild();
                    }
                    else if (q.Machine.Count > 0) ImGui.TextDisabled("This machine's settings in the preset are already as yours.");

                    if (plan.HasZones)
                    {
                        ImGui.Separator();
                        ImGui.Checkbox("Its zone edits too (" + plan.ZoneEntries + " entries: added to yours; one for the same zone or light replaces yours)##lwpz", ref plan.ZonesTick);
                    }
                }
                if (p.presetPlanPics.Count > 0)
                {
                    ImGui.Separator();
                    ImGui.TextUnformatted("Pictures:");
                    foreach (var (pic, state, dest) in p.presetPlanPics)
                        ImGui.TextDisabled("  " + pic.Name + ": " + state switch
                        {
                            "here" => "already here.",
                            "copy" => "copied to " + Path.GetDirectoryName(dest) + ".",
                            "different" => "you have a different picture by that name: yours is kept.",
                            _ => "not in the preset and not here: expected in " + Path.GetDirectoryName(dest) + ".",
                        });
                }
                if (p.presetPlanFx > 0 && p.presetPlanFxDefines > 0)
                    ImGui.TextDisabled(p.presetPlanFxDefines + " of ReShade's are compile-time options: ReShade saves its preset and recompiles (a few seconds without its effects).");
                foreach (var n in plan.Notes) ImGui.TextDisabled(n);
                ImGui.PopTextWrapPos();
                ImGui.Separator();
                if (ImGui.Button(p.presetPlanKind == "undo" ? "Undo##lwpgo" : p.presetPlanKind == "reset" ? "Reset##lwpgo" : "Load##lwpgo", new Vector2(120f, 0f)))
                {
                    p.PresetCommit();
                    ImGui.CloseCurrentPopup();
                }
                ImGui.SameLine();
                if (ImGui.Button("Cancel##lwpgo", new Vector2(120f, 0f))) { p.presetPlan = null; ImGui.CloseCurrentPopup(); }
                if (p.presetPlanKind != "undo") { ImGui.SameLine(); ImGui.TextDisabled("Undo puts everything back afterwards."); }
            }
            ImGui.EndPopup();
        }
        if (!open) p.presetPlan = null;

        // ---- save as
        if (p.presetSaveOpen) { ImGui.OpenPopup("Save preset as###lwpresetsave"); p.presetSaveOpen = false; }
        var open2 = true;
        if (ImGui.BeginPopupModal("Save preset as###lwpresetsave", ref open2, ImGuiWindowFlags.AlwaysAutoResize))
        {
            ImGui.SetNextItemWidth(360f);
            ImGui.InputText("Name##lwps", ref p.presetSaveName, 80);
            ImGui.SetNextItemWidth(360f);
            ImGui.InputText("Description##lwps", ref p.presetSaveDesc, 200);
            if (ImGui.IsItemHovered()) Ui.Tip("One line: who made it, for what card and resolution. Shown under the preset bar and in the load summary.");
            // (1.176) a picture style: the Picture part alone
            if (StylesUi) ImGui.Checkbox("A picture style (only Grade, Finish, Bloom, Diffusion and Halation)##lwps", ref p.presetSaveStyle);
            if (StylesUi && ImGui.IsItemHovered()) Ui.Tip("Saves only how the finished picture is graded: the values of Lightwarden Grade, Finish, Bloom, Diffusion and "
                + "Halation, whether each is on, and the LUTs they use. It shows up under \"Picture style\" on the simple page and can be put on "
                + "top of any look. The tonemap, exposure and HDR numbers aren't part of it.");
            ImGui.BeginDisabled(p.presetSaveStyle);
            ImGui.Checkbox("A performance preset##lwps", ref p.presetSavePerf);
            if (ImGui.IsItemHovered()) Ui.Tip("When someone loads it, its shadow map sizes, budgets and caps are ticked by default in the summary (they can untick "
                + "them). HDR, the screen, recording, hotkeys and test views are never ticked by default.");
            ImGui.Checkbox("Include my zone edits##lwps", ref p.presetSaveZones);
            if (ImGui.IsItemHovered()) Ui.Tip("Your per-zone settings and per-light edits go into the file as their own part. Loading it offers them with a tick, off by default.");
            ImGui.EndDisabled();
            var name = PresetCore.FileNameFor(p.presetSaveName);
            var taken = p.PresetNameTaken(name, out var shipped);
            if (shipped) WarnText("\"" + name + "\" is a shipped preset's name: pick another.");
            else if (taken) ImGui.TextDisabled("\"" + name + "\" exists: saving asks whether to replace it.");
            ImGui.BeginDisabled(shipped || p.presetSaveName.Trim().Length == 0);
            if (ImGui.Button("Save##lwps", new Vector2(120f, 0f)))
            {
                var notes = new List<string>();
                var style = p.presetSaveStyle;
                var q = style ? p.StyleCaptureNow(name, p.presetSaveDesc.Trim(), notes)
                    : p.PresetCaptureNow(name, p.presetSaveDesc.Trim(), p.presetSavePerf, p.presetSaveZones, notes);
                if (q == null) p.PresetSay("Not saved: " + string.Join(" ", notes), true);   // (a style while ReShade isn't answering)
                else if (taken)
                {
                    p.presetClash = q; p.presetClashName = name; p.presetClashFrom = style ? "style" : "save"; p.presetClashOpen = true;
                    p.presetClashNotes = notes; p.presetClashNotLoaded = new List<string>(p.presetFxNotLoaded);
                }
                else if (p.PresetWrite(q, name, notes, "Saved") && !style) p.PresetMarkLoaded(name);
                ImGui.CloseCurrentPopup();
            }
            ImGui.EndDisabled();
            ImGui.SameLine();
            if (ImGui.Button("Cancel##lwps", new Vector2(120f, 0f))) ImGui.CloseCurrentPopup();
            ImGui.EndPopup();
        }

        // ---- the name is taken
        if (p.presetClashOpen) { ImGui.OpenPopup("That name is taken###lwpresetclash"); p.presetClashOpen = false; }
        var open3 = true;
        if (ImGui.BeginPopupModal("That name is taken###lwpresetclash", ref open3, ImGuiWindowFlags.AlwaysAutoResize))
        {
            var q = p.presetClash;
            if (q == null) ImGui.CloseCurrentPopup();
            else
            {
                p.PresetNameTaken(p.presetClashName, out var shipped);
                ImGui.TextUnformatted(shipped ? "\"" + p.presetClashName + "\" is a shipped preset: it can't be replaced."
                                              : "There is already a preset named \"" + p.presetClashName + "\".");
                var verb = p.presetClashFrom == "import" ? "Imported" : "Saved";
                ImGui.BeginDisabled(shipped);
                if (ImGui.Button("Replace##lwpc", new Vector2(110f, 0f)))
                {
                    var notes = new List<string>(p.presetClashNotes);
                    if (p.presetClashFrom == "save")
                        PresetKeepOld(q, Path.Combine(p.PresetDir, PresetCore.FileNameFor(p.presetClashName) + PresetCore.Extension), p.presetClashNotLoaded, notes);
                    if (p.PresetWrite(q, p.presetClashName, notes, verb) && p.presetClashFrom == "save") p.PresetMarkLoaded(p.presetClashName);
                    p.presetClash = null; ImGui.CloseCurrentPopup();
                }
                ImGui.EndDisabled();
                ImGui.SameLine();
                if (ImGui.Button("Keep both##lwpc", new Vector2(110f, 0f)))
                {
                    var n = p.PresetFreeName(p.presetClashName);
                    if (p.PresetWrite(q, n, new List<string>(p.presetClashNotes), verb) && p.presetClashFrom == "save") p.PresetMarkLoaded(PresetCore.FileNameFor(n));
                    p.presetClash = null; ImGui.CloseCurrentPopup();
                }
                if (ImGui.IsItemHovered()) Ui.Tip("Stores the new one as \"" + p.PresetFreeName(p.presetClashName) + "\".");
                ImGui.SameLine();
                if (ImGui.Button("Cancel##lwpc", new Vector2(110f, 0f))) { p.presetClash = null; ImGui.CloseCurrentPopup(); }
            }
            ImGui.EndPopup();
        }
        if (!open3) p.presetClash = null;
    }
}
