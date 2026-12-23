using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Dalamud.Bindings.ImGui;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Lightwarden;

public sealed partial class Plugin
{
    internal static readonly HashSet<string> StyleFiles = new(StringComparer.Ordinal) { FxGrade, FxFinish, FxBloom, FxDiffusion, FxHalation };

    /// <summary>One style in the picker.</summary>
    internal sealed class StyleEntry
    {
        public string Group = "", Name = "", What = "";
        public ShippedStyles.Def? Own;
        public PresetEntry? File;
    }

    /// <summary>The picture as it is now, as a style.</summary>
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

    /// <summary>The styles there are.</summary>
    internal List<StyleEntry> StyleList()
    {
        if (!presetScanned) PresetScan();
        var mine = new List<StyleEntry>();
        foreach (var e in presetList)
            if (e.PictureOnly && e.Error.Length == 0) mine.Add(new StyleEntry { Group = "Yours", Name = e.Name, What = e.Description, File = e });
        var r = new List<StyleEntry>();
        void Shipped(bool grouped)
        {
            foreach (var d in ShippedStyles.All)
                if (d.Group.Length > 0 == grouped && !mine.Any(x => string.Equals(x.Name, d.Name, StringComparison.OrdinalIgnoreCase)))
                    r.Add(new StyleEntry { Group = d.Group, Name = d.Name, What = d.What, Own = d });
        }
        Shipped(false);
        r.AddRange(mine);
        Shipped(true);
        return r;
    }

    private void StyleLoadLuts()
    {
        try { luts.Load(0, config.LutA); luts.Load(1, config.LutB); }
        catch (Exception ex) { Log.Warning($"Lightwarden: a picture style's LUTs couldn't be loaded: {ex.Message}"); }
    }

    private (string name, Preset preset, bool over)? styleNow;
    private (string text, JObject own)? styleOwnParsed;

    private JObject? StyleOwn()
    {
        if (config.PictureStyleOwn.Length == 0) return null;
        if (styleOwnParsed is { } q && ReferenceEquals(q.text, config.PictureStyleOwn)) return q.own;
        var o = JObject.Parse(config.PictureStyleOwn);
        styleOwnParsed = (config.PictureStyleOwn, o);
        return o;
    }

    /// <summary>Puts a style on the picture, whole.</summary>
    internal void StylePick(StyleEntry e)
    {
        try { StyleSet(e.Own != null ? ShippedStyles.Make(e.Own) : PresetRead(e.File!, true), e.Own != null, 1f, true); }
        catch (PresetException ex) { PresetSay("Not set: " + ex.Message, true); }
    }

    /// <summary>The next style in the list (-1: the one before), the look's own between the last and the first.</summary>
    internal void StyleStep(int by)
    {
        var l = StyleList();
        var at = config.PictureStyle.Length == 0 ? -1 : l.FindIndex(x => string.Equals(x.Name, config.PictureStyle, StringComparison.OrdinalIgnoreCase));
        var n = l.Count + 1;
        at = ((at + 1 + by) % n + n) % n - 1;
        if (at < 0) StyleBackToOwn(); else StylePick(l[at]);
    }

    /// <summary>The strength of the style that is on.</summary>
    internal void StyleStrength(float a)
    {
        if (config.PictureStyle.Length == 0) return;
        if (styleNow is not { } s || !string.Equals(s.name, config.PictureStyle, StringComparison.Ordinal))
        {
            var e = StyleList().Find(x => string.Equals(x.Name, config.PictureStyle, StringComparison.OrdinalIgnoreCase));
            if (e == null) { PresetSay("The style \"" + config.PictureStyle + "\" isn't in the presets folder any more, so its strength can't be changed.", true); return; }
            try { s = (config.PictureStyle, e.Own != null ? ShippedStyles.Make(e.Own) : PresetRead(e.File!, false), e.Own != null); }
            catch (PresetException ex) { PresetSay("Its strength wasn't changed: " + ex.Message, true); return; }
            styleNow = s;
        }
        StyleSet(s.preset, s.over, Math.Clamp(a, 0f, 1f), false);
    }

    /// <summary>A preset file that is a style, loaded from the preset list (PresetBeginLoad).</summary>
    internal void StyleApply(Preset p) => StyleSet(p, false, 1f, true);

    private void StyleSet(Preset p, bool over, float a, bool picked)
    {
        if (SweepRunning) { PresetSay("Not while the cost sweep is running.", true); return; }
        if (p.Reshade == null) { PresetSay("\"" + p.Name + "\" has no Picture part: nothing was changed.", true); return; }
        if (!PresetFxReady) { PresetSay("ReShade isn't answering right now, so the picture style wasn't set. Try again in a moment.", true); return; }
        try
        {
            if (config.PictureStyle.Length == 0 || config.PictureStyleOwn.Length == 0)
            {
                var o = PresetFxCapture(false, StyleFiles);
                if (o == null) { PresetSay("ReShade isn't answering right now, so the picture style wasn't set. Try again in a moment.", true); return; }
                config.PictureStyleOwn = new JObject { ["reshade"] = o, ["LutA"] = config.LutA, ["LutB"] = config.LutB }.ToString(Formatting.None);
            }
            var own = StyleOwn() ?? new JObject();
            var notes = new List<string>();
            var copied = 0;
            if (picked)
            {
                PresetPlanPictures(p);
                foreach (var (pic, state, dest) in presetPlanPics)
                {
                    if (state != "copy" || pic.Data == null) continue;
                    try { Directory.CreateDirectory(Path.GetDirectoryName(dest)!); File.WriteAllBytes(dest, pic.Data); copied++; }
                    catch (Exception ex) { notes.Add("The picture \"" + pic.Name + "\" couldn't be copied in (" + ex.GetType().Name + ")."); }
                }
                presetPlanPics.Clear();
            }
            var part = StylePart(own, p, over, a, out var lutA, out var lutB);
            presetFxPending = null; presetFxPendingTicks = null; presetFxAgain = null;
            PictureDrop();
            var n = PresetFxApply(part, true, false, notes);
            if (!string.Equals(config.LutA, lutA, StringComparison.Ordinal) || !string.Equals(config.LutB, lutB, StringComparison.Ordinal))
            {
                config.LutA = lutA; config.LutB = lutB;
                StyleLoadLuts();
            }
            config.PictureStyle = p.Name;
            config.PictureStyleStrength = a;
            styleNow = (p.Name, p, over);
            MarkConfigChanged();
            if (!picked) return;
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

    private JObject StylePart(JObject own, Preset p, bool over, float a, out string lutA, out string lutB)
    {
        var ownR = own["reshade"] as JObject; var st = p.Reshade!;
        var oldPart = !(st["fxDefaults"] is JValue { Type: JTokenType.Integer } pv && pv.Value<int>() >= FxShift.PartVersion);
        string Text(JToken? t) => t is JValue { Type: JTokenType.String } s ? s.Value<string>() ?? "" : "";
        JObject techs = new(), vals = new(), defs = new();
        foreach (var file in PresetFxFiles)
        {
            if (!StyleFiles.Contains(file)) continue;
            var e = fx.Get(file);
            if (e == null) continue;
            var jt = new JObject();
            if (ownR?["techniques"]?[file] is JObject ot) foreach (var t in ot.Properties()) if (!FxTechIsTest(t.Name)) jt[t.Name] = t.Value.DeepClone();
            if (a > 0f && st["techniques"]?[file] is JObject wt) foreach (var t in wt.Properties()) if (!FxTechIsTest(t.Name)) jt[t.Name] = t.Value.DeepClone();
            techs[file] = jt;
            var jd = new JObject();
            if (ownR?["defines"]?[file] is JObject od) foreach (var d in od.Properties()) jd[d.Name] = d.Value.DeepClone();
            if (a > 0f && !over)
            {
                foreach (var d in jd.Properties().ToList()) d.Value = FxDefaults.Get(file)?.Options.FirstOrDefault(o => o.name == d.Name).value ?? "";
                if (st["defines"]?[file] is JObject wd) foreach (var d in wd.Properties()) jd[d.Name] = d.Value.DeepClone();
            }
            if (jd.Count > 0) defs[file] = jd;
            var turnsOn = jt.Properties().Any(x => x.Value.Type == JTokenType.Boolean && x.Value.Value<bool>());
            if (!e.Loaded && !turnsOn) continue;
            var info = FxDefaults.Get(file);
            double[]? Plain(string name)
            {
                float[]? f = null;
                if (FxShift.TryGet(file, name, !over && oldPart, out var sd)) f = sd;
                else if (info != null && info.Defaults.TryGetValue(name, out var d)) f = d;
                return f == null ? null : Array.ConvertAll(f, x => (double)x);
            }
            var ownV = ownR?["values"]?[file] as JObject; var stV = st["values"]?[file] as JObject;
            var names = new Dictionary<string, bool>(StringComparer.Ordinal);
            if (e.Loaded) { foreach (var u in e.Unis) if (!u.NoSave && !u.NoReset && !FxIsTest(u.Name) && !FxIsMachine(file, u.Name)) names[u.Name] = u.Base != 0; }
            else foreach (var j in new[] { ownV, stV })
                if (j != null) foreach (var x in j.Properties())
                    if (!FxIsTest(x.Name) && x.Name != "LutBrowseFile") names[x.Name] = x.Value.Type is JTokenType.Integer or JTokenType.Boolean;
            vals[file] = StyleMix.File(names.Select(x => (x.Key, x.Value)), ownV, stV, over, Plain, a);
        }
        var g = vals[FxGrade] as JObject;
        static double Of(JToken? t, double none) => StyleMix.Numbers(t) is { Length: 1 } v ? v[0] : none;
        var ownG = ownR?["values"]?[FxGrade] as JObject; var stG = st["values"]?[FxGrade] as JObject;
        string Place(string name, string ownFile, string styleFile)
        {
            var o = Of(ownG?[name], 1);
            var (file, strength) = over ? (ownFile, ownFile.Length > 0 ? o * (1 - a) : o) : StyleMix.Lut(ownFile, o, styleFile, Of(stG?[name], 1), a);
            if (g != null && g[name] != null) g[name] = strength;
            return file;
        }
        lutA = Place("LutA", Text(own["LutA"]), Text(p.Settings["LutA"]));
        lutB = Place("LutB", Text(own["LutB"]), Text(p.Settings["LutB"]));
        var pick = Place("LutBrowse", Text(ownR?["lutPick"]), Text(st["lutPick"]));
        if (over) Place("LutPng", Text(ownR?["defines"]?[FxGrade]?["LWG_LUT_PNG"]) == "1" ? "its picture" : "", "");
        return new JObject
        {
            ["techniques"] = techs, ["values"] = vals, ["defines"] = defs, ["lutPick"] = pick, ["fxDefaults"] = FxShift.PartVersion,
            ["only"] = new JArray(PresetFxFiles.Where(StyleFiles.Contains).Cast<object>().ToArray()),
        };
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
            var notes = new List<string>();
            var part = StylePart(JObject.Parse(config.PictureStyleOwn), new Preset { Reshade = new JObject() }, true, 0f, out var lutA, out var lutB);
            presetFxPending = null; presetFxPendingTicks = null; presetFxAgain = null;
            PictureDrop();
            var n = PresetFxApply(part, true, false, notes);
            config.LutA = lutA; config.LutB = lutB;
            StyleLoadLuts();
            config.PictureStyle = ""; config.PictureStyleOwn = ""; config.PictureStyleStrength = 1f;
            styleNow = null; styleOwnParsed = null;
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
            config.PictureStyleStrength = q["styleStrength"]?.Value<float>() ?? 1f;
            styleNow = null;
        }
        catch (Exception ex) { Log.Warning($"Lightwarden: the undo's quality levels couldn't be read: {ex.Message}"); }
    }

    /// <summary>The picture style.</summary>
    private static void DrawStylePicker(Plugin p, Configuration c, string id, float width, bool grade)
    {
        var on = c.PictureStyle.Length > 0;
        var styles = p.StyleList();
        ImGui.SetNextItemWidth(width);
        if (Ui.BeginCombo("Picture style##" + id, on ? c.PictureStyle : "The look's own", ImGuiComboFlags.HeightLargest))
        {
            if (ImGui.Selectable("The look's own##" + id, !on)) p.StyleBackToOwn();
            var group = "";
            for (var i = 0; i < styles.Count; i++)
            {
                var e = styles[i];
                if (e.Group != group) { group = e.Group; ImGui.Separator(); ImGui.TextDisabled(group); }
                if (ImGui.Selectable(e.Name + "##" + id + i, string.Equals(e.Name, c.PictureStyle, StringComparison.OrdinalIgnoreCase))) p.StylePick(e);
                if (e.What.Length > 0 && ImGui.IsItemHovered()) Ui.Tip(e.What);
            }
            if (styles.Count == 0) ImGui.TextDisabled("No styles yet.");
            ImGui.EndCombo();
        }
        if (ImGui.IsItemHovered())
            Ui.Tip("How the finished picture is graded, over any look: colour, contrast, grain, glow. \"The look's own\" puts yours back"
                + (grade ? ". A style moves the sliders on these pages, and you can go on from there.\n" : ". Save your own in Picture > Grade.\n") + "Cost: none.");
        if (styles.Count > 0)
        {
            ImGui.SameLine();
            if (ImGui.ArrowButton("##" + id + "back", ImGuiDir.Left)) p.StyleStep(-1);
            if (ImGui.IsItemHovered()) Ui.Tip("The style before this one.");
            ImGui.SameLine(0f, 2f);
            if (ImGui.ArrowButton("##" + id + "on", ImGuiDir.Right)) p.StyleStep(1);
            if (ImGui.IsItemHovered()) Ui.Tip("The next style.");
        }
        if (on)
        {
            var pct = c.PictureStyleStrength * 100f;
            ImGui.SetNextItemWidth(width);
            if (Ui.SliderFloat("Style strength##" + id, ref pct, 0f, 100f, "%.0f %%")) p.StyleStrength(pct / 100f);
            if (ImGui.IsItemHovered())
                Ui.Tip("How much of the style is on the picture: 0 is the look's own. Moving it sets the style's sliders again, so set it before you change them.");
            var now = styles.Find(e => string.Equals(e.Name, c.PictureStyle, StringComparison.OrdinalIgnoreCase));
            if (now != null && now.What.Length > 0) { ImGui.PushTextWrapPos(0f); ImGui.TextDisabled(now.What); ImGui.PopTextWrapPos(); }
            if (now?.Own is { NeedsMixer: true } && p.fx.Get(FxGrade) is { Loaded: true } g && g.FindUni("GrMixRed") == null)
                WarnText("This style needs Lightwarden_Grade.fx 1.4.0: copy it from the zip's reshade folder and reload ReShade's effects.");
        }
        if (grade)
        {
            if (ImGui.SmallButton("Save this picture as a style...##" + id))
            {
                var name = on ? c.PictureStyle : "My style";
                p.presetSaveName = p.PresetNameTaken(name, out _) ? p.PresetFreeName(name) : name;
                p.presetSaveDesc = ""; p.presetSavePerf = false; p.presetSaveZones = false; p.presetSaveStyle = true; p.presetSaveOpen = true;
            }
            if (ImGui.IsItemHovered()) Ui.Tip("The grade, grain, glow and LUTs as they are now, under a name of yours. It joins this list.");
        }
    }
}
