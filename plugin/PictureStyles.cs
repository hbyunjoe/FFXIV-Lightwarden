using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Lightwarden;

// (plugin 1.176) Picture styles: a small preset that holds only how the finished picture is graded, to put on top of any look (his
// "like Lightroom presets", Dec 2). A style is a .lwpreset with "pictureOnly": true:
//   - the values and on/off switches of Lightwarden Grade, Finish, Bloom, Diffusion and Halation (the preset's "reshade" part, with
//     "only" naming those five files, so applying it touches no other effect), and the LUT browsed for Grade;
//   - the two .cube slots (LutA, LutB), and the LUT pictures themselves.
// Not in a style: the tonemap, exposure (Lightwarden Light), the lens, depth of field, motion blur and every HDR number. They stay
// with the look and the screen.
//
// Picking a style changes those five effects only. The first time, the picture as it was is kept (PictureStyleOwn, Lightwarden's own
// state), and "The look's own" puts exactly that back. Loading a look makes the picture the look's own again. A style is never
// loaded as a look (PresetBeginLoad hands it here): as a look it would put every other setting back to its default.
public sealed partial class Plugin
{
    internal static readonly HashSet<string> StyleFiles = new(StringComparer.Ordinal) { FxGrade, FxFinish, FxBloom, FxDiffusion, FxHalation };

    /// <summary>The picture as it is now, as a style. Null (with a note) while ReShade isn't answering.</summary>
    private Preset? StyleCaptureNow(string name, string description, List<string> notes)
    {
        var part = PresetFxCapture(true, StyleFiles);
        if (part == null) { notes.Add("ReShade isn't answering right now, so the picture's values can't be read. Try again in a moment."); return null; }
        var p = new Preset { Name = name, Description = description, WrittenBy = PresetWrittenBy, PictureOnly = true, Reshade = part };
        p.Settings["LutA"] = config.LutA;
        p.Settings["LutB"] = config.LutB;
        if (presetFxNotLoaded.Count > 0) notes.Add("Off in ReShade, so saved as off and without values: " + string.Join(", ", presetFxNotLoaded) + ".");
        p.Pictures = PresetPicturesNow(PresetFxCapture(false, StyleFiles), notes);
        return p;
    }

    /// <summary>The styles there are: the picture-only presets in the list (shipped ones first).</summary>
    internal List<PresetEntry> StyleList()
    {
        if (!presetScanned) PresetScan();
        return presetList.Where(e => e.PictureOnly && e.Error.Length == 0).ToList();
    }

    private void StyleLoadLuts()
    {
        try { luts.Load(0, config.LutA); luts.Load(1, config.LutB); }
        catch (Exception ex) { Log.Warning($"Lightwarden: a picture style's LUTs couldn't be loaded: {ex.Message}"); }
    }

    /// <summary>Puts a style on the picture. Nothing else is touched.</summary>
    internal void StyleApply(Preset p)
    {
        if (SweepRunning) { PresetSay("Not while the cost sweep is running.", true); return; }
        if (p.Reshade == null) { PresetSay("\"" + p.Name + "\" has no Picture part: nothing was changed.", true); return; }
        if (!PresetFxReady) { PresetSay("ReShade isn't answering right now, so the picture style wasn't set. Try again in a moment.", true); return; }
        try
        {
            // the look's own picture, kept the first time a style goes on (and not replaced while one is on)
            if (config.PictureStyle.Length == 0 || config.PictureStyleOwn.Length == 0)
            {
                var own = PresetFxCapture(false, StyleFiles);
                if (own == null) { PresetSay("ReShade isn't answering right now, so the picture style wasn't set. Try again in a moment.", true); return; }
                config.PictureStyleOwn = new JObject { ["reshade"] = own, ["LutA"] = config.LutA, ["LutB"] = config.LutB }.ToString(Formatting.None);
            }
            var notes = new List<string>();
            PresetPlanPictures(p);
            var copied = 0;
            foreach (var (pic, state, dest) in presetPlanPics)
            {
                if (state != "copy" || pic.Data == null) continue;
                try { Directory.CreateDirectory(Path.GetDirectoryName(dest)!); File.WriteAllBytes(dest, pic.Data); copied++; }
                catch (Exception ex) { notes.Add("The picture \"" + pic.Name + "\" couldn't be copied in (" + ex.GetType().Name + ")."); }
            }
            presetPlanPics.Clear();
            // whatever the file says, a style reaches its five effects only, and never the screen's values
            var part = (JObject)p.Reshade.DeepClone();
            part["only"] = new JArray(PresetFxFiles.Where(StyleFiles.Contains).Cast<object>().ToArray());
            part.Remove("machine");
            presetFxPending = null; presetFxPendingTicks = null; presetFxAgain = null;
            PictureDrop();   // (1.205.5) a picture being set for the Default look stops: the style stands
            var n = PresetFxApply(part, false, false, notes);
            if (p.Settings["LutA"] is JValue { Type: JTokenType.String } a) config.LutA = a.Value<string>() ?? "";
            if (p.Settings["LutB"] is JValue { Type: JTokenType.String } b) config.LutB = b.Value<string>() ?? "";
            StyleLoadLuts();
            config.PictureStyle = p.Name;
            MarkConfigChanged();
            SaveConfigNow();
            PresetSay("Picture style \"" + p.Name + "\": " + Math.Max(n, 0) + " value(s) set"
                + (copied > 0 ? ", " + copied + " picture(s) copied in (ReShade reads a new picture when its effects are next reloaded)" : "")
                + ". \"The look's own\" puts the picture back as it was." + (notes.Count > 0 ? " " + string.Join(" ", notes.Take(4)) : ""));
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Lightwarden: a picture style couldn't be set.");
            PresetSay("The picture style wasn't set (" + ex.GetType().Name + "): see the Dalamud log.", true);
        }
    }

    /// <summary>The picture back as it was before a style was picked.</summary>
    internal void StyleBackToOwn()
    {
        if (config.PictureStyle.Length == 0 && config.PictureStyleOwn.Length == 0) return;
        if (SweepRunning) { PresetSay("Not while the cost sweep is running.", true); return; }
        if (config.PictureStyleOwn.Length == 0) { config.PictureStyle = ""; MarkConfigChanged(); return; }
        if (!PresetFxReady) { PresetSay("ReShade isn't answering right now, so the picture wasn't put back. Try again in a moment.", true); return; }
        try
        {
            var o = JObject.Parse(config.PictureStyleOwn);
            var notes = new List<string>();
            var n = 0;
            if (o["reshade"] is JObject part)
            {
                part["only"] = new JArray(PresetFxFiles.Where(StyleFiles.Contains).Cast<object>().ToArray());
                presetFxPending = null; presetFxPendingTicks = null; presetFxAgain = null;
                PictureDrop();   // (1.205.5)
                n = PresetFxApply(part, true, false, notes);
            }
            if (o["LutA"] is JValue { Type: JTokenType.String } a) config.LutA = a.Value<string>() ?? "";
            if (o["LutB"] is JValue { Type: JTokenType.String } b) config.LutB = b.Value<string>() ?? "";
            StyleLoadLuts();
            config.PictureStyle = ""; config.PictureStyleOwn = "";
            MarkConfigChanged();
            SaveConfigNow();
            PresetSay("The look's own picture is back (" + Math.Max(n, 0) + " value(s) set)." + (notes.Count > 0 ? " " + string.Join(" ", notes.Take(4)) : ""));
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Lightwarden: the look's own picture couldn't be put back.");
            PresetSay("The picture wasn't put back (" + ex.GetType().Name + "): see the Dalamud log.", true);
        }
    }

    /// <summary>(An undo) the quality levels' and the picture style's state as the undo file has it.</summary>
    private void QualityRestore(JObject? q)
    {
        if (q == null) return;
        try
        {
            config.QualityPicked.Clear();
            if (q["picked"] is JObject pk) foreach (var kv in pk) if (kv.Value is JValue { Type: JTokenType.Integer } v) config.QualityPicked[kv.Key] = v.Value<int>();
            config.QualityLook.Clear();
            if (q["look"] is JObject lk)
                foreach (var kv in lk) if (kv.Value is JValue { Type: JTokenType.Float or JTokenType.Integer } v) config.QualityLook[kv.Key] = v.Value<double>();
            config.PictureStyle = q["style"]?.Value<string>() ?? "";
            config.PictureStyleOwn = q["styleOwn"]?.Value<string>() ?? "";
        }
        catch (Exception ex) { Log.Warning($"Lightwarden: the undo's quality levels couldn't be read: {ex.Message}"); }
    }
}
