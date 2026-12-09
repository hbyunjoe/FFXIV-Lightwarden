// (plugin 1.116, add-on 1.115) ReShade controls in the plugin: the tabs for Lightwarden's own .fx effects, laid out by hand (his request,
// Nov 21: "I only open ReShade's overlay for deep dives. The plugin controls Lightwarden's own .fx effects."). Third-party effects stay
// in ReShade. Each section: the effect's on/off switch (its technique) at the top, "Reset to default", then its controls grouped by
// their ui_category. The values live in ReShade's runtime (the overlay and these tabs show the same one); the add-on saves the preset
// through ReShade a second after the last edit here (FxControls.cs, add-on fx_controls.hpp). These are controls, not a look: the tabs
// are simply there; the hotkeys are unset by default.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Keys;

namespace Lightwarden;

public sealed partial class Plugin
{
    internal readonly FxControls fx = new();
    private int fxFrame = -1;
    private bool fxScanAsked;
    private readonly Dictionary<string, string> fxDefineEdits = new(StringComparer.Ordinal);   // "file|NAME" -> the text being edited
    private readonly bool[] fxKeyWas = new bool[3];

    internal const string FxLens = "Lightwarden_Lens.fx", FxLensFlare = "Lightwarden_LensFlare.fx", FxHalation = "Lightwarden_Halation.fx",
        FxGrade = "Lightwarden_Grade.fx", FxFinish = "Lightwarden_Finish.fx", FxLight = "Lightwarden_Light.fx", FxTonemap = "Lightwarden_Tonemap.fx",
        FxBloom = "Lightwarden_Bloom.fx", FxMotion = "Lightwarden_MotionBlur.fx", FxDiffusion = "Lightwarden_Diffusion.fx", FxDof = "Lightwarden_DoF.fx";

    private const string FxCost = "Cost: nothing in the frame. While one of these tabs is open the add-on reads the values about ten times a second "
        + "(a few microseconds); an edit is applied at the next frame and the preset saved once, a second after the last one (in the "
        + "diagnostics' CPU parts: \"the plugin's ReShade controls\").";

    // once a frame, from the first controls section drawn: the add-on told the tab is open, what changed read
    private bool FxFrameStart()
    {
        if (AddonMinorNow < FxControls.AddonMinor) return false;
        var f = ImGui.GetFrameCount();
        if (f != fxFrame)
        {
            fxFrame = f;
            fx.Watch();
            fx.SetSaveMode(FxDefaults.AutoSave);
            fx.Tick();
        }
        return true;
    }

    // the framework update: the hotkeys, and their edits written (they work with no tab open)
    private void FxUpdate()
    {
        try
        {
            if (AddonMinorNow < FxControls.AddonMinor) return;
            FxHotkey(0, config.FxKeyScopes, config.FxKeyScopesMods, () => fx.ToggleTechnique(FxGrade, "Lightwarden_GradeScopes"));
            FxHotkey(1, config.FxKeyGrain, config.FxKeyGrainMods, () => fx.ToggleUniform(FxFinish, "FinGrain", config.FxGrainOn > 0f ? config.FxGrainOn : 0.3f));
            FxHotkey(2, config.FxKeyLutBefore, config.FxKeyLutBeforeMods, () => fx.LutBefore = !fx.LutBefore);
            if (fx.Open) fx.SetSaveMode(FxDefaults.AutoSave);   // (before any edit is written: the add-on saves only as his ReShade does)
            fx.FlushOnly();
        }
        catch (Exception ex) { Log.Warning($"Lightwarden: the ReShade controls' hotkeys: {ex.Message}"); }
    }

    private void FxHotkey(int i, int key, int mods, Action act)
    {
        if (key <= 0) { fxKeyWas[i] = false; return; }
        var down = Keys[(VirtualKey)key] && Keys[VirtualKey.CONTROL] == ((mods & 1) != 0) && Keys[VirtualKey.SHIFT] == ((mods & 2) != 0)
                   && Keys[VirtualKey.MENU] == ((mods & 4) != 0);
        if (down && !fxKeyWas[i]) act();
        fxKeyWas[i] = down;
    }

    // ------------------------------------------------------------------ the tabs
    private static void DrawFxTabNote(Plugin p)
    {
        if (p.AddonMinorNow < FxControls.AddonMinor)
        {
            WarnText($"These controls need the ReShade add-on 1.115 (this one is {AddonVer(p.AddonMinorNow)}).");
            return;
        }
        var f = p.fx;
        if (!f.Open || f.AddonSeen < FxControls.AddonMinor) ImGui.TextDisabled("Waiting for the add-on to answer (a second or two after the first tab opens).");
        else if (!f.HasStructure) ImGui.TextDisabled("Waiting for ReShade's effects (they're loading).");
        else if ((f.Status & FxControls.StBusy) != 0) ImGui.TextDisabled("ReShade is loading or changing presets: edits wait until it's done.");
        if (f.Open && (f.Status & FxControls.StTempPreset) != 0)
        {
            var tmp = f.Preset;
            var own = tmp.EndsWith(".lightwarden-load.ini", StringComparison.OrdinalIgnoreCase) ? tmp[..^".lightwarden-load.ini".Length] + ".ini" : "";
            WarnText($"ReShade is on a temporary preset a test build made ({System.IO.Path.GetFileName(tmp)}). Pick your own preset in ReShade's "
                + $"overlay: {System.IO.Path.GetFileName(own)}. Then the temporary file can be deleted.");
        }
    }

    // the save's lines (one per tab, under its sections): ReShade's Auto Save followed (his ReShade.ini [OVERLAY] AutoSavePreset)
    // ---- (1.207.2) a ReShade preset, or ReShade.ini, Windows won't let the game write (copied into Program Files by hand): ReShade
    // can't save it, so every change to its effects, his and Lightwarden's, is lost when the game closes. Looked at when the preset
    // changes and when the window opens: the file opened for writing and closed at once, nothing written, never on a timer (Dalamud
    // draws on the render thread, where ReShade writes its files: this can't get in the way of its save). The warning offers a copy
    // ReShade can save (made by the add-on in %LOCALAPPDATA%\Lightwarden\presets, never over a file, the original left as it is) and the
    // other fix: untick Read-only, or Modify rights on the folder. With ReShade.ini refused too, no copy: ReShade couldn't remember the
    // switch. (Review) after the switch, a line says ReShade's one red "can't save" line is its last try at the old file, and whether its
    // Start-up preset would load the old one again.
    private string presetWriteChecked = "";
    private bool? presetWritable, reshadeIniWritable;
    private bool presetReadOnlyMark, presetInGameFolder = true;
    private string presetStartup = "";   // ReShade's "Start-up preset" (ReShade.ini [GENERAL] StartupPresetPath); "" none
    private int presetWarnFrame = -10;
    private uint? presetCopyWait;        // the add-on's answer count at his click (null: none waited for)
    private long presetCopyAt;
    private uint presetCopyAnswer;       // the answer to his last click (FxControls.CopyResult), 0 none to show
    private bool presetSwitched, presetSwitchedHidden;

    /// <summary>(1.207.2) Can the game's process write this file? Opened for writing and closed at once (nothing written). null: not
    /// known (not there, or busy).</summary>
    internal static bool? CanWrite(string path)
    {
        try
        {
            if (path.Length == 0 || !File.Exists(path)) return null;
            using (new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete)) { }
            return true;
        }
        catch (UnauthorizedAccessException) { return false; }
        catch (Exception) { return null; }   // (busy: another program's)
    }

    private void CheckPresetWrite(string preset)
    {
        presetWriteChecked = preset;
        var path = Path.IsPathRooted(preset) ? preset : Path.Combine(GameDir.Folder, preset);
        presetWritable = CanWrite(path);
        try { presetReadOnlyMark = File.Exists(path) && File.GetAttributes(path).HasFlag(FileAttributes.ReadOnly); }
        catch { presetReadOnlyMark = false; }
        try
        {
            var dir = Path.GetDirectoryName(Path.GetFullPath(path)) ?? "";
            presetInGameFolder = string.Equals(dir.TrimEnd('\\', '/'), Path.GetFullPath(GameDir.Folder).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);
        }
        catch { presetInGameFolder = true; }
        var ini = Path.Combine(GameDir.Folder, "ReShade.ini");
        reshadeIniWritable = CanWrite(ini);
        presetStartup = StartupPreset(ini);
    }

    // ReShade's "Start-up preset" (ReShade.ini [GENERAL] StartupPresetPath): loaded at every start instead of the one it was on
    private static string StartupPreset(string ini)
    {
        try
        {
            if (!File.Exists(ini)) return "";
            var general = false;
            foreach (var raw in FxDefaults.ReadShared(ini).Split('\n'))
            {
                var line = raw.Trim();
                if (line.StartsWith('[')) { general = string.Equals(line, "[GENERAL]", StringComparison.OrdinalIgnoreCase); continue; }
                if (general && line.StartsWith("StartupPresetPath=", StringComparison.OrdinalIgnoreCase)) return line["StartupPresetPath=".Length..].Trim();
            }
        }
        catch { /* not known: nothing said */ }
        return "";
    }

    // at the top of the window (BridgeWindow.Draw)
    private static void DrawPresetWriteWarning(Plugin p)
    {
        var f = p.fx;
        if (!f.Open || f.AddonSeen < FxControls.AddonMinor) return;
        var preset = f.Preset;
        if (preset.Length == 0) return;
        var frame = ImGui.GetFrameCount();
        var otherPreset = !string.Equals(preset, p.presetWriteChecked, StringComparison.OrdinalIgnoreCase);
        if (otherPreset || frame != p.presetWarnFrame + 1)
        {
            if (otherPreset && p.presetCopyAnswer != 1) p.presetCopyAnswer = 0;   // (an old answer isn't this preset's)
            p.CheckPresetWrite(preset);
        }
        p.presetWarnFrame = frame;
        // the add-on's answer to his click (its count moved), or none in 15 s: the button back
        if (p.presetCopyWait is { } w && f.CopySerial != w)
        {
            p.presetCopyWait = null;
            p.presetCopyAnswer = f.CopyResult;
            if (p.presetCopyAnswer == 1) { p.presetSwitched = true; p.presetSwitchedHidden = false; }
            p.CheckPresetWrite(preset);
        }
        else if (p.presetCopyWait != null && Environment.TickCount64 - p.presetCopyAt > 15000) p.presetCopyWait = null;
        var note = p.presetSwitched && !p.presetSwitchedHidden;
        if (!note && p.presetWritable != false && p.reshadeIniWritable != false) return;
        ImGui.PushTextWrapPos(0f);
        if (note)
        {
            ImGui.TextDisabled($"ReShade is on a copy of your preset now, in {LwData.Shown}\\presets, and can save it. If ReShade shows a red line that it "
                + "can't save, that was its last try at the old file: it's gone at the next start."
                + (p.presetStartup.Length > 0 ? $" Its Start-up preset (ReShade's settings) still loads {Path.GetFileName(p.presetStartup)} at every "
                    + "start: point it at the copy, or clear it." : ""));
            ImGui.SameLine();
            if (ImGui.SmallButton("Hide##presetcopynote")) p.presetSwitchedHidden = true;
        }
        if (p.presetWritable == false)
        {
            var name = Path.GetFileName(preset);
            ImGui.TextColored(WarnColour, $"ReShade can't save its preset: Windows won't let the game write {name} ({Path.GetDirectoryName(preset)}). "
                + "Changes to ReShade's effects, yours and Lightwarden's, are lost when the game closes.");
            if (p.reshadeIniWritable != false && f.AddonSeen >= FxControls.UseCopyMinor)
            {
                if (p.presetCopyWait != null) ImGui.TextDisabled("Making the copy...");
                else
                {
                    if (ImGui.SmallButton("Use a copy ReShade can save##presetcopy"))
                    {
                        p.presetCopyWait = f.CopySerial;
                        p.presetCopyAt = Environment.TickCount64;
                        p.presetCopyAnswer = 0;
                        f.UseWritableCopy();
                    }
                    if (ImGui.IsItemHovered())
                        Ui.Tip($"Copies {name} into {LwData.Shown}\\presets (your original stays; a copy already there is never replaced) and switches ReShade to the copy, which it can "
                            + $"save. Changes made since the game started aren't in it.");
                }
                ImGui.SameLine();
            }
            ImGui.TextDisabled(p.presetReadOnlyMark ? "Or untick Read-only in the file's Properties."
                : $"Or give your Windows user Modify rights on {(p.presetInGameFolder ? "the game folder" : "its folder")} (its Properties, Security tab).");
            if (p.presetCopyAnswer >= 2)
                ImGui.TextColored(WarnColour, p.presetCopyAnswer switch
                {
                    2 => "The copy couldn't be made: Lightwarden's data folder couldn't be made (see ReShade.log).",
                    4 => "ReShade has no preset file to copy.",
                    5 => "The preset can be written now: nothing was copied.",
                    6 => "ReShade didn't take the copy (see ReShade.log).",
                    _ => "The copy couldn't be made (see ReShade.log).",
                });
        }
        if (p.reshadeIniWritable == false)
            ImGui.TextColored(WarnColour, (p.presetWritable == false ? "ReShade can't save its own settings either" : "ReShade can't save its own settings")
                + " (ReShade.ini next to the game), so it forgets the preset you pick when the game closes. Give your Windows user Modify "
                + "rights on the game folder, or move the game out of Program Files.");
        ImGui.PopTextWrapPos();
    }

    private static void DrawFxSaveLine(Plugin p)
    {
        var f = p.fx;
        if (!f.Open || f.AddonSeen < FxControls.AddonMinor) return;
        var st = f.Status;
        var preset = f.Preset;
        var name = preset.Length > 0 ? System.IO.Path.GetFileName(preset) : "(none)";
        var auto = FxDefaults.AutoSave;
        ImGui.PushTextWrapPos(0f);
        ImGui.TextDisabled(auto == null ? "Reading ReShade's Auto Save setting... (nothing is saved until it's known)"
            : auto.Value ? $"ReShade's Auto Save is on: edits here are saved to {name} a second after the last one."
            : $"ReShade's Auto Save is off: edits here stay unsaved, like the overlay's, until you press Save preset ({name}).");
        if (ImGui.IsItemHovered()) Ui.Tip(FxCost + "\nThis follows ReShade's own Auto Save (its settings; ReShade.ini [OVERLAY] AutoSavePreset).");
        if ((st & FxControls.StCopyFailed) != 0)
            WarnText("Not saved: the preset's safety copy couldn't be made (see ReShade.log). The values stay in ReShade until it closes.");
        else if (auto == false)
        {
            if ((st & FxControls.StRequested) != 0) ImGui.TextDisabled("Saving...");
            else if ((st & FxControls.StPending) != 0) ImGui.TextColored(WarnColour, "Unsaved changes.");
            ImGui.SameLine();
            if (ImGui.SmallButton("Save preset##fxsave")) f.RequestSave();
            if (ImGui.IsItemHovered())
                Ui.Tip("Saves the preset as ReShade's Save does, with a backup of the first save of the session.");
        }
        else if (auto == true && (st & FxControls.StPending) != 0) ImGui.TextDisabled("Saving in a moment...");
        if (f.Saves > 0 && p.presetWritable == false)   // ((1.207.2 review) asked of ReShade, which couldn't write it)
            ImGui.TextColored(WarnColour, "ReShade was asked to save, but Windows won't let it write the preset (the warning at the top of the window).");
        else if (f.Saves > 0)   // ((1.207.2) the copy in the data folder, or beside the preset as before)
            ImGui.TextDisabled($"Saved {f.Saves} time{(f.Saves == 1 ? "" : "s")} this session; the preset's copy from before the first: "
                + (f.BackupInData ? $"in {LwData.Shown}\\preset-backups." : $"Lightwarden backups\\{name}.bak beside it."));
        ImGui.PopTextWrapPos();
    }

    private static bool DrawFxGradeTab(Plugin p, Configuration c)
    {
        var changed = false;
        DrawFxTabNote(p);
        Ui.Heading("Lightwarden Grade##fxgrade");
            DrawFxSection(p, FxGrade, "grade", techs: new[] { "Lightwarden_Grade" }, skipCats: new[] { "LUTs", "Scopes" });
        Ui.Heading("Scopes##fxgrade");
            DrawFxSection(p, FxGrade, "scopes", techs: new[] { "Lightwarden_GradeScopes" }, cats: new[] { "Scopes" }, defines: false);
        { Ui.Heading("LUT browser##fxgrade"); changed |= DrawLutBrowser(p, c); }
        if (Ui.CollapsingHeader("Hotkeys##fxgrade")) changed |= DrawFxHotkeys(p, c);
        DrawFxSaveLine(p);
        return changed;
    }

    private static bool DrawFxFinishTab(Plugin p, Configuration c)
    {
        var changed = false;
        DrawFxTabNote(p);
        Ui.Heading("Lightwarden Finish: sharpening and grain##fxfin");
            DrawFxSection(p, FxFinish, "finish");
        Ui.Heading("ISO noise##fxfin");
        {
            Help("A digital sensor's noise for the ISO of Lightwarden's camera (Camera page, Manual: its ISO). Lightwarden Finish draws it, so it "
                + "needs Finish on. Clean up to about ISO 400. These are the Camera page's own settings, shown here too.");
            changed |= Ui.Checkbox("ISO noise##fxfiniso", ref c.CamIsoNoise);
            if (ImGui.IsItemHovered()) Ui.Tip("The same setting as the Camera page's \"ISO noise\". Costs a fraction of a millisecond (Finish's own pass).");
            ImGui.BeginDisabled(!c.CamIsoNoise);
            changed |= Ui.SliderFloat("Strength##fxfiniso", ref c.CamIsoNoiseStrength, 0f, 3f, "%.2f");
            ImGui.EndDisabled();
            if (!(c.Enabled && c.Camera)) ImGui.TextDisabled("Lightwarden's camera is off (Camera page): no ISO, so no ISO noise.");
        }
        DrawFxSaveLine(p);
        return changed;
    }

    // Light, Tonemap, Bloom, Motion blur, Diffusion: one section each
    private static bool DrawFxSingleTab(Plugin p, string file, string id, string title, string help)
    {
        DrawFxTabNote(p);
        if (help.Length > 0) Help(help);
        { Ui.Heading(title + "##fx" + id); DrawFxSection(p, file, id); }
        DrawFxSaveLine(p);
        return false;
    }

    // the Camera tab's part (below the lens flare Lightwarden makes)
    private static void DrawFxLensSections(Plugin p)
    {
        ImGui.Spacing();
        Ui.Heading("ReShade effects (Lightwarden's own)");
        DrawFxTabNote(p);
        if (Ui.Pg("lens"))
        {
            Ui.Heading("Lightwarden Lens: chromatic aberration, distortion, edge stretch, vignetting, lens dirt, raindrops##fxlens");
            DrawFxSection(p, FxLens, "lens", atCat: cat => { if (cat == "Lens dirt") DrawLensDirtPicker(p); });
        }   // (1.207) the picker in its group
        if (Ui.Pg("flare"))
        {
            Ui.Heading("Lens Flare (Lightwarden_LensFlare.fx)##fxlens");
            ImGui.TextDisabled("Adds the flare made above where it sits in ReShade's order (with \"Add it: in ReShade\" above).");
            DrawFxSection(p, FxLensFlare, "lensflare");
        }
        if (Ui.Pg("lens")) { Ui.Heading("Halation##fxlens"); DrawFxSection(p, FxHalation, "halation"); }
        DrawFxSaveLine(p);
    }

    // the Depth of field page's part
    private static void DrawFxDofSection(Plugin p)
    {
        ImGui.Separator();
        DrawFxTabNote(p);
        Ui.Heading("Lightwarden DoF: the effect's own controls##fxdof");
            DrawFxSection(p, FxDof, "dof");
        DrawFxSaveLine(p);
    }

    // ------------------------------------------------------------------ one section
    // ((1.207) atCat: drawn at the top of each category's group, before its controls: the lens dirt picker in "Lens dirt")
    private static void DrawFxSection(Plugin p, string file, string id, string[]? techs = null, string[]? cats = null, string[]? skipCats = null,
                                      bool defines = true, Action<string>? atCat = null)
    {
        if (!p.FxFrameStart()) return;
        var f = p.fx;
        ImGui.PushID("fxs" + id);
        try
        {
            var e = f.Get(file);
            if (e == null || !e.Loaded)
            {
                DrawFxNotLoaded(p, file, techs, e != null);
                return;
            }
            // the switch(es) at the top
            var first = true;
            foreach (var t in e.Techs)
            {
                if (t.Hidden || (techs != null && !techs.Contains(t.Name))) continue;
                if (!first) ImGui.SameLine();
                first = false;
                var have = f.TryTech(file, t, out var on);
                var label = (t.Label.Length > 0 ? t.Label : t.Name) + "##fxt" + t.Name;
                if (!have) ImGui.BeginDisabled();
                if (Ui.Checkbox(label, ref on)) f.SetTechnique(file, t, on);
                if (!have) ImGui.EndDisabled();
            }
            if (!first) ImGui.SameLine();
            var shown = e.Unis.Where(u => !u.Hidden && InSection(u, cats, skipCats)).ToList();
            if (ImGui.SmallButton("Reset to default")) ImGui.OpenPopup("fxreset");
            if (ImGui.BeginPopup("fxreset"))
            {
                ImGui.TextUnformatted("Set every control in this section back to the effect's default?");
                ImGui.TextDisabled("(The switch above stays as it is.)");
                if (ImGui.Button("Reset")) { FxReset(p, file, shown); ImGui.CloseCurrentPopup(); }
                ImGui.SameLine();
                if (ImGui.Button("Cancel")) ImGui.CloseCurrentPopup();
                ImGui.EndPopup();
            }
            if (!f.HaveValues) ImGui.TextDisabled("Reading the values...");
            // the controls by category, in the file's order (cats: this order)
            var order = new List<string>();
            foreach (var u in shown) if (!order.Contains(u.Category)) order.Add(u.Category);
            if (cats != null) order = cats.Where(order.Contains).ToList();
            foreach (var cat in order)
            {
                var inCat = shown.Where(u => u.Category == cat).ToList();
                if (inCat.Count == 0) continue;
                if (cat.Length == 0 || (cats != null && cats.Length == 1))
                {
                    atCat?.Invoke(cat);
                    foreach (var u in inCat) DrawFxControl(p, file, u);
                    continue;
                }
                var flags = inCat.Any(u => u.CategoryClosed) ? ImGuiTreeNodeFlags.None : ImGuiTreeNodeFlags.DefaultOpen;
                if (Ui.TreeNodeEx(cat + "##fxcat" + cat, flags))
                {
                    atCat?.Invoke(cat);
                    foreach (var u in inCat) DrawFxControl(p, file, u);
                    Ui.TreePop();
                }
            }
            if (defines && e.Defines.Count > 0) DrawFxDefines(p, file, e);
        }
        finally { ImGui.PopID(); }
    }

    private static bool InSection(FxControls.Uni u, string[]? cats, string[]? skipCats)
    {
        if (cats != null && !cats.Contains(u.Category)) return false;
        if (skipCats != null && skipCats.Contains(u.Category)) return false;
        return true;
    }

    // an effect ReShade hasn't loaded: said so, nothing shown (review: no loading from here; ticking it once in the overlay loads it)
    private static void DrawFxNotLoaded(Plugin p, string file, string[]? techs, bool listed)
    {
        var f = p.fx;
        if (!f.HasStructure) { ImGui.TextDisabled("Waiting for the add-on's list of effects."); return; }
        ImGui.PushTextWrapPos(0f);
        if (FxDefaults.Get(file) == null && FxDefaults.Searched(file))
            ImGui.TextDisabled($"{file} isn't installed: copy it from the Lightwarden zip's reshade folder into reshade-shaders\\Shaders, then reload ReShade's effects.");
        else
            ImGui.TextDisabled($"{file} isn't loaded. ReShade doesn't load an effect that is off when its \"Load only enabled effects\" is on: tick it once "
                + "in ReShade's overlay and its controls show here. (Or it didn't compile: ReShade.log says.)");
        ImGui.PopTextWrapPos();
    }

    // a control by its ui_type, the value from ReShade (or the one just sent)
    private static void DrawFxControl(Plugin p, string file, FxControls.Uni u)
    {
        var f = p.fx;
        var label = (u.Label.Length > 0 ? u.Label : u.Name) + "##fxu" + u.Name;
        if (!f.TryValue(file, u, out var v)) { ImGui.TextDisabled((u.Label.Length > 0 ? u.Label : u.Name) + ": ..."); return; }
        var changed = false;
        var type = u.UiType;
        var fmt = FxFormat(u);
        var lo = u.Min; var hi = u.Max;
        var ranged = hi > lo;
        switch (u.Base)
        {
            case 3:   // bool
            {
                var b = v[0] != 0;
                if (Ui.Checkbox(label, ref b)) { v[0] = b ? 1u : 0u; changed = true; }
                break;
            }
            case 1:
            case 2:   // int, uint
            {
                var x = (int)v[0];
                if ((type == "combo" || type == "list" || type == "radio") && u.Items.Length > 0)
                {
                    var sel = Math.Clamp(x, 0, u.Items.Length - 1);
                    if (Ui.Combo(label, ref sel, u.Items, u.Items.Length)) { x = sel; changed = true; }
                }
                else if (type == "drag" || !ranged)
                {
                    if (ImGui.DragInt(label, ref x, Math.Max(u.Step, 0.2f), ranged ? (int)lo : 0, ranged ? (int)hi : 0)) changed = true;
                }
                else if (Ui.SliderInt(label, ref x, (int)lo, (int)hi, "%d")) changed = true;
                if (changed) { if (u.Base == 2 && x < 0) x = 0; v[0] = (uint)x; }
                break;
            }
            default:  // float
            {
                if (type == "color" && u.Comps >= 3)
                {
                    if (u.Comps == 3)
                    {
                        var col = new Vector3(FxControls.F(v[0]), FxControls.F(v[1]), FxControls.F(v[2]));
                        if (ImGui.ColorEdit3(label, ref col, ImGuiColorEditFlags.Float)) { v[0] = FxControls.U(col.X); v[1] = FxControls.U(col.Y); v[2] = FxControls.U(col.Z); changed = true; }
                    }
                    else
                    {
                        var col = new Vector4(FxControls.F(v[0]), FxControls.F(v[1]), FxControls.F(v[2]), FxControls.F(v[3]));
                        if (ImGui.ColorEdit4(label, ref col, ImGuiColorEditFlags.Float)) { v[0] = FxControls.U(col.X); v[1] = FxControls.U(col.Y); v[2] = FxControls.U(col.Z); v[3] = FxControls.U(col.W); changed = true; }
                    }
                    break;
                }
                var drag = type == "drag" || !ranged;
                var speed = u.Step > 0f ? u.Step : (ranged ? (hi - lo) / 200f : 0.01f);
                switch (u.Comps)
                {
                    case 1:
                    {
                        var x = FxControls.F(v[0]);
                        changed = drag ? ImGui.DragFloat(label, ref x, speed, ranged ? lo : 0f, ranged ? hi : 0f, fmt) : Ui.SliderFloat(label, ref x, lo, hi, fmt);
                        if (changed) v[0] = FxControls.U(FxSnap(x, u));
                        break;
                    }
                    case 2:
                    {
                        var x = new Vector2(FxControls.F(v[0]), FxControls.F(v[1]));
                        changed = drag ? ImGui.DragFloat2(label, ref x, speed, ranged ? lo : 0f, ranged ? hi : 0f, fmt) : ImGui.SliderFloat2(label, ref x, lo, hi, fmt);
                        if (changed) { v[0] = FxControls.U(FxSnap(x.X, u)); v[1] = FxControls.U(FxSnap(x.Y, u)); }
                        break;
                    }
                    case 3:
                    {
                        var x = new Vector3(FxControls.F(v[0]), FxControls.F(v[1]), FxControls.F(v[2]));
                        changed = drag ? ImGui.DragFloat3(label, ref x, speed, ranged ? lo : 0f, ranged ? hi : 0f, fmt) : ImGui.SliderFloat3(label, ref x, lo, hi, fmt);
                        if (changed) { v[0] = FxControls.U(FxSnap(x.X, u)); v[1] = FxControls.U(FxSnap(x.Y, u)); v[2] = FxControls.U(FxSnap(x.Z, u)); }
                        break;
                    }
                    default:
                    {
                        var x = new Vector4(FxControls.F(v[0]), FxControls.F(v[1]), FxControls.F(v[2]), FxControls.F(v[3]));
                        changed = drag ? ImGui.DragFloat4(label, ref x, speed, ranged ? lo : 0f, ranged ? hi : 0f, fmt) : ImGui.SliderFloat4(label, ref x, lo, hi, fmt);
                        if (changed) { v[0] = FxControls.U(FxSnap(x.X, u)); v[1] = FxControls.U(FxSnap(x.Y, u)); v[2] = FxControls.U(FxSnap(x.Z, u)); v[3] = FxControls.U(FxSnap(x.W, u)); }
                        break;
                    }
                }
                break;
            }
        }
        var tip = u.Tooltip;
        var note = FxNote(p, file, u.Name);
        if (note.always.Length > 0) tip = tip.Length > 0 ? tip + "\n\n" + note.always : note.always;
        if (tip.Length > 0 && ImGui.IsItemHovered())
        {
            ImGui.BeginTooltip();
            ImGui.PushTextWrapPos(ImGui.GetFontSize() * 34f);
            ImGui.TextUnformatted(tip);
            ImGui.PopTextWrapPos();
            ImGui.EndTooltip();
        }
        if (note.now.Length > 0) { ImGui.PushTextWrapPos(0f); ImGui.TextDisabled(note.now); ImGui.PopTextWrapPos(); }
        if (changed)
        {
            f.SetUniform(file, u, v);
            // (the grain hotkey's "on" value: the last grain above 0 set here)
            if (file == FxFinish && u.Name == "FinGrain" && FxControls.F(v[0]) > 0f) { p.config.FxGrainOn = FxControls.F(v[0]); p.MarkConfigChanged(); }
        }
    }

    // ReShade's own rounding of a slider to its step
    private static float FxSnap(float x, FxControls.Uni u)
    {
        if (u.Step > 0f && u.Max > u.Min) x = u.Min + MathF.Round((x - u.Min) / u.Step) * u.Step;
        if (u.Max > u.Min) x = Math.Clamp(x, u.Min, u.Max);
        return x;
    }

    private static string FxFormat(FxControls.Uni u)
    {
        var st = u.Step;
        var d = st <= 0f ? 2 : st >= 1f ? 0 : Math.Clamp((int)MathF.Ceiling(-MathF.Log10(st) - 1e-4f), 1, 4);
        var units = u.Units.Replace("%", "%%");
        return "%." + d + "f" + (units.Length > 0 ? units : "");
    }

    // where a control overlaps with something the add-on or the plugin drives: (always: added to its tooltip, now: shown under it)
    private static (string always, string now) FxNote(Plugin p, string file, string name)
    {
        var c = p.config;
        var cam = c.Enabled && c.Camera;
        switch (file)
        {
            case FxDof:
                if (name == "FNumber")
                    return ("Lightwarden's camera (Camera page) hands its own f-number to the effect while it runs; this one is used otherwise.",
                            cam ? "Lightwarden's camera is on: its f-number is used where it runs (Camera page)." : "");
                if (name is "FocusMode" or "ManualDistance" or "AfCentre" or "AfRadius")
                    return ("In GPose the Camera page's \"Focus in GPose\" (a point or a distance) and the stacked depth of field's focus are used in place of this.",
                            c.GposeFocus != 0 ? "In GPose: the Camera page's \"Focus in GPose\" chooses the focus." : "");
                if (name is "Blades" or "BladeRotation" or "BladeCurve" or "Bubble" or "OnionRings" or "Anamorphic")
                    return ("The stacked depth of field (Camera page, GPose) reads this for its aperture's shape; the add-on only reads it.", "");
                break;
            case FxMotion:
                if (name is "ShutterMode" or "ShutterAngle" or "ShutterSpeed" or "FrameGen")
                    return ("Lightwarden's camera (Camera page) hands its own shutter to the effect while it runs; this one is used otherwise.",
                            cam ? "Lightwarden's camera is on: its shutter is used where it runs." : "");
                break;
            case FxTonemap:
                if (name is "TmExposure" or "TmCentre")
                    return ("Lightwarden's camera (Camera page) hands its own exposure and metering to the tonemap while it runs; this is used otherwise.",
                            cam ? "Lightwarden's camera is on: its exposure is used where it runs." : "");
                break;
            case FxLight:
                if (name == "LightExposure")
                    return ("Lightwarden Tonemap's metering takes this exposure back out, so the meter isn't fooled by it; the add-on only reads it.", "");
                break;
            case FxLensFlare:
                if (name == "LWLF_Strength")
                    return ("On top of the Camera tab's own Strength above (the flare Lightwarden makes); this one scales it where ReShade adds it.", "");
                break;
        }
        return ("", "");
    }

    private static void FxReset(Plugin p, string file, List<FxControls.Uni> shown)
    {
        var info = FxDefaults.Get(file);
        var missed = 0;
        foreach (var u in shown)
        {
            if (u.NoReset) continue;
            if (info == null || !info.Defaults.TryGetValue(u.Name, out var d)) { missed++; continue; }
            var v = new uint[4];
            for (var k = 0; k < u.Comps; k++)
            {
                var x = k < d.Length ? d[k] : d[^1];
                v[k] = u.Base switch { 0 => FxControls.U(x), 3 => x != 0f ? 1u : 0u, _ => (uint)(int)MathF.Round(x) };
            }
            p.fx.SetUniform(file, u, v);
        }
        p.fxResetMissed = missed;
        p.fxResetFile = file;
    }
    internal int fxResetMissed;
    internal string fxResetFile = "";

    // (1.207) an option the effect no longer reads, not listed: Lens 1.7.0 (no Look list) always shows the dirt picture, without a
    // colour wash, so LW_LENS_DIRT_IMAGE and LW_LENS_DIRT_WASH_FILE do nothing there (the picker above the Lens section sets the file)
    private static bool FxDefineDead(string file, FxControls.Effect e, string name) =>
        file == FxLens && (name is "LW_LENS_DIRT_IMAGE" or "LW_LENS_DIRT_WASH_FILE") && e.FindUni("LensDirtLook") == null;

    // the compile-time options: edited here, applied together with a button (ReShade saves the preset and recompiles)
    private static void DrawFxDefines(Plugin p, string file, FxControls.Effect e)
    {
        if (p.fxResetFile == file && p.fxResetMissed > 0)
            ImGui.TextDisabled($"(The last reset left {p.fxResetMissed} control(s) as they were: their defaults couldn't be read from the file.)");
        if (!Ui.TreeNodeEx("Compile-time options (recompiles)##fxdefs")) return;
        var info = FxDefaults.Get(file);
        var any = false;
        foreach (var d in e.Defines)
        {
            if (FxDefineDead(file, e, d.Name)) continue;
            var key = file + "|" + d.Name;
            var def = info?.Options.FirstOrDefault(o => o.name == d.Name).value ?? "";
            var cur = d.Scope != 0 ? d.Value : def;
            if (!p.fxDefineEdits.TryGetValue(key, out var text)) text = cur;
            if (ImGui.InputText(d.Name + "##fxdef" + d.Name, ref text, 96)) p.fxDefineEdits[key] = text;
            if (ImGui.IsItemHovered()) Ui.Tip($"The file's default: {(def.Length > 0 ? def : "(none)")}. Now: {(d.Scope == 0 ? "the default" : d.Value)}"
                + (d.Scope == 1 ? " (set for this effect)" : d.Scope == 2 ? " (set in the preset or ReShade's global list)" : "") + ".");
            any |= p.fxDefineEdits.TryGetValue(key, out var t2) && t2 != cur;
        }
        ImGui.BeginDisabled(!any);
        if (ImGui.Button("Apply (recompiles)##fxdefapply"))
        {
            foreach (var d in e.Defines)
            {
                var key = file + "|" + d.Name;
                var def = info?.Options.FirstOrDefault(o => o.name == d.Name).value ?? "";
                var cur = d.Scope != 0 ? d.Value : def;
                if (p.fxDefineEdits.TryGetValue(key, out var t) && t != cur) p.fx.SetDefine(file, d.Name, t.Trim() == def ? "" : t.Trim());
                p.fxDefineEdits.Remove(key);
            }
        }
        ImGui.EndDisabled();
        ImGui.SameLine();
        if (ImGui.Button("Undo edits##fxdefundo")) foreach (var d in e.Defines) p.fxDefineEdits.Remove(file + "|" + d.Name);
        ImGui.TextDisabled("Apply: ReShade saves the preset and recompiles its effects (a few seconds without them).");
        Ui.TreePop();
    }

    // ------------------------------------------------------------ (1.207) the lens dirt picture (Camera tab: Lens, its "Lens dirt" group)
    // The Lens effect's dirt (1.7.0) is a picture of a dirty lens from ReShade's Textures folders: Lightwarden's own,
    // Lightwarden_LensDirt.png (in the package), unless another is picked here. A pick sets the effect's compile-time option
    // LW_LENS_DIRT_FILE (the default's name clears it); ReShade saves the preset and recompiles its effects. An older Lens
    // (1.3-1.6.2), or 1.7.0 built with its old patterns (LW_LENS_DIRT_PATTERNS 1), has a Look list: a pick then also sets it to
    // "Your pictures" and LW_LENS_DIRT_IMAGE to 1, as before. The list: the pictures in the folders ReShade looks for textures in
    // (ReShade.ini's TextureSearchPaths, as presets find their pictures), those with "dirt" in the name unless "Every picture" is
    // ticked; read off the draw thread when first shown, on Refresh, and when the picture or the tick changes.
    internal const string LensDirtOwn = "Lightwarden_LensDirt.png";
    private List<string> lensDirtList = new();
    private bool lensDirtAll;
    private (bool all, string file)? lensDirtKey;   // what the last read was for (null: read again)
    private System.Threading.Tasks.Task<(List<string> list, bool here)>? lensDirtRead;
    private bool lensDirtHere = true;               // the picture in use was found (taken as found until read)

    private static void DrawLensDirtPicker(Plugin p)
    {
        if (!p.FxFrameStart()) return;
        var e = p.fx.Get(FxLens);
        if (e == null || !e.Loaded || !e.Defines.Any(d => d.Name == "LW_LENS_DIRT_FILE")) return;
        var look = e.FindUni("LensDirtLook");   // null: Lens 1.7.0, the dirt is always the picture
        var info = FxDefaults.Get(FxLens);
        string Def(string n) => Unquote(info?.Options.FirstOrDefault(o => o.name == n).value ?? "");
        string Now(string n) { var d = e.Defines.FirstOrDefault(x => x.Name == n); return d != null && d.Scope != 0 ? Unquote(d.Value) : Def(n); }
        var fileDef = Def("LW_LENS_DIRT_FILE");
        var file = Now("LW_LENS_DIRT_FILE");
        var image = Now("LW_LENS_DIRT_IMAGE");
        var imageOn = image.Length > 0 && image != "0";
        var lookNow = look != null && p.fx.TryValue(FxLens, look, out var lv) ? (int)lv[0] : -1;
        // the folders read off the draw thread (a deep folder can take a moment): the list, and whether the picture in use is there
        if (p.lensDirtRead is { IsCompleted: true } done)
        {
            if (done.IsCompletedSuccessfully) (p.lensDirtList, p.lensDirtHere) = done.Result;
            p.lensDirtRead = null;
        }
        if (p.lensDirtRead == null && p.lensDirtKey != (p.lensDirtAll, file))
        {
            p.lensDirtKey = (p.lensDirtAll, file);
            var (all, f) = (p.lensDirtAll, file);
            p.lensDirtRead = System.Threading.Tasks.Task.Run(() => (LensDirtPictures(all), f.Length > 0 && PictureFind(f, "textures") != null));
        }
        var reading = p.lensDirtRead != null;
        ImGui.PushID("lensdirtpick");
        ImGui.TextUnformatted("Dirt picture");
        ImGui.SameLine();
        if (look != null && !(imageOn && lookNow == 2))
            ImGui.TextDisabled(lookNow == 2 ? "(not loaded yet: pick one below)" : "(the Look below isn't \"Your pictures\": pick one below)");
        else if (reading) ImGui.TextDisabled("(reading the Textures folders...)");
        else if (!p.lensDirtHere) WarnText("(not found in ReShade's Textures folders: no dirt shows)");
        else ImGui.TextDisabled("(in use; \"Lens dirt\" below sets how much)");
        if (look != null)   // (an older Lens, or 1.7.0 built with its old patterns)
            WarnText("This Lightwarden_Lens.fx has the old dirt looks: copy the new one (1.7.0) and Lightwarden_LensDirt.png from the zip's "
                + "game folder for the new dirt.");
        var label = file.Length > 0 ? file + (string.Equals(file, LensDirtOwn, StringComparison.OrdinalIgnoreCase) ? " (Lightwarden's)" : "") : "(none)";
        ImGui.SetNextItemWidth(ImGui.GetFontSize() * 18f);
        if (Ui.BeginCombo("Picture", label))
        {
            if (p.lensDirtList.Count == 0)
                ImGui.TextDisabled(reading ? "Reading the Textures folders..." : "No pictures with \"dirt\" in the name: tick \"Every picture\", or Refresh.");
            foreach (var n in p.lensDirtList)
            {
                var mine = string.Equals(n, LensDirtOwn, StringComparison.OrdinalIgnoreCase);
                if (!ImGui.Selectable((mine ? n + " (Lightwarden's)" : n) + "##ld" + n, string.Equals(n, file, StringComparison.OrdinalIgnoreCase))) continue;
                // an older Lens: the look first (saved with the preset ReShade writes before it recompiles); then the file, so the
                // recompile that turns the picture on already has it (the default's name clears the option); then the switch if off
                if (look != null && lookNow != 2) p.fx.SetUniform(FxLens, look, new uint[] { 2u, 0u, 0u, 0u });
                if (!string.Equals(n, file, StringComparison.OrdinalIgnoreCase))
                    p.fx.SetDefine(FxLens, "LW_LENS_DIRT_FILE", string.Equals(n, fileDef, StringComparison.OrdinalIgnoreCase) ? "" : "\"" + n + "\"");
                if (look != null && !imageOn) p.fx.SetDefine(FxLens, "LW_LENS_DIRT_IMAGE", "1");
            }
            ImGui.EndCombo();
        }
        if (ImGui.IsItemHovered())
            Ui.Tip("A picture of a dirty lens, lit where bright light falls on the lens: white is the densest dirt, black clean glass. "
                + "Picking one makes ReShade recompile its effects (a few seconds without them). Lightwarden's own is "
                + LensDirtOwn + ".");
        ImGui.SameLine();
        Ui.Checkbox("Every picture", ref p.lensDirtAll);   // (read again above, next frame)
        if (ImGui.IsItemHovered()) Ui.Tip("List every picture in ReShade's Textures folders, not only those with \"dirt\" in the name.");
        ImGui.SameLine();
        if (ImGui.SmallButton("Refresh")) p.lensDirtKey = null;
        ImGui.SameLine();
        if (ImGui.SmallButton("Open the Textures folder"))
        {
            try { var d = TexturesDir; Directory.CreateDirectory(d); Process.Start(new ProcessStartInfo("explorer.exe", $"\"{d}\"") { UseShellExecute = true }); }
            catch { /* nothing to do */ }
        }
        ImGui.TextDisabled("Your own: a 16:9 picture (1920 x 1080 or larger, PNG or JPG; white the dirt, black clean glass) in "
            + "reshade-shaders\\Textures, then Refresh and pick it. A preset you export carries it.");
        ImGui.PopID();
        ImGui.Spacing();
    }

    // ------------------------------------------------------------ (1.207) "Lens dirt" moved once from the old Default's 0.1 to 0.05
    // A settings file from before 1.207 owes it (Configuration.Version 5 -> 6). Once the new Lens (1.7.0: no Look list) is in ReShade
    // with its values read, a "Lens dirt" still at exactly the old Default's 0.1 goes to the new one, 0.05 (his pick: subtle); any
    // other number was chosen and stays. An older Lens, or one not loaded, keeps it owed. Each frame while the window is open (the
    // preset bar), after a first start's look or a look being set has finished.
    private void LensDirtNudgeTick()
    {
        var c = config;
        if (!c.LensDirtNudgeOwed || c.FirstLook != 0 || pictureOwed != null || presetFxPending != null || presetFxAgain != null
            || !PresetFxReady) return;
        var e = fx.Get(FxLens);
        if (e == null || !e.Loaded || e.FindUni("LensDirtLook") != null) return;
        var u = e.FindUni("LensDirt");
        uint[] v = Array.Empty<uint>();
        if (u != null && !fx.TryValue(FxLens, u, out v)) return;   // (not read yet: next frame)
        c.LensDirtNudgeOwed = false;
        MarkConfigChanged();
        if (u == null || MathF.Abs(FxControls.F(v[0]) - 0.1f) > 0.0005f) return;
        fx.SetUniform(FxLens, u, FxDefault(u, new[] { 0.05f }));
        Log.Information("Lightwarden: \"Lens dirt\" moved from the old Default's 0.1 to the new 0.05 (Lens 1.7.0).");
    }

    // ------------------------------------------------------------ (1.207.1) our six effects in their drawing order
    // DoF, Motion Blur, Lens Flare, Lens, Grade and Finish are drawn in ReShade's list order, which a clean install leaves
    // alphabetical (Finish before Grade, Motion Blur last). Owed (Configuration.EffectOrderOwed) at a first start, by a settings
    // file from before 1.207.1, and when a shipped look is loaded ("Back to the shipped look"): the add-on (1.207.1) puts the six
    // in that order in the places they already hold, every other effect where it is. An older add-on keeps it owed. Each frame
    // while the window is open (the preset bar). After that, a line there says when they are out of order, with a button.
    // Seen through like the first start's picture (the review of Dec 6): it waits until a look's ReShade side is finished (an
    // option set after it would make ReShade recompile and sort the list from its preset file again), until at least two of the
    // six are loaded and the add-on has checked their order; then the order, then ReShade's preset saved once (even with its Auto
    // Save off), the save seen to happen. Owed stays set until then, so a start that ends first tries again.
    private static readonly (string file, string tech)[] OrderedSix =
    {
        ("Lightwarden_DoF.fx", "Lightwarden_DoF"), ("Lightwarden_MotionBlur.fx", "Lightwarden_MotionBlur"), (FxLensFlare, "LW_LensFlare"),
        (FxLens, "Lightwarden_Lens"), ("Lightwarden_Grade.fx", "Lightwarden_Grade"), ("Lightwarden_Finish.fx", "Lightwarden_Finish"),
    };
    private long effectOrderAskedAt = long.MinValue / 2;
    private int effectOrderStep;          // 0 not started, 1 the order queued, 2 the save asked for
    private long effectOrderCheckAt;
    private int effectOrderSaveTries;
    private uint effectOrderSavesBefore;

    // (1.208.0) May the plugin change ReShade by itself (a first start's picture, the effects' order)? Only with an add-on that applies
    // edits at ReShade's present event (PresentMinor: an older one did it inside ReShade's effects, where REST hangs the game and
    // 1.205.0 crashed it), and not while REST is loaded (Lightwarden steps aside then: its preset is left as it is until REST is
    // gone). Both stay owed. What he clicks himself is still sent. REST looked for every 2 s (two module lookups).
    private long restLookAt = -100000;
    private bool restLoaded;
    private bool FxAutoOk
    {
        get
        {
            if (fx.AddonSeen < FxControls.PresentMinor) return false;
            var now = Environment.TickCount64;
            if (now - restLookAt >= 2000)
            {
                restLookAt = now;
                restLoaded = GetModuleHandleW("ReshadeEffectShaderToggler.addon64") != 0 || GetModuleHandleW("ReshadeEffectShaderToggler.addon") != 0;
            }
            return !restLoaded;
        }
    }

    private void EffectOrderTick()
    {
        var c = config;
        if (!c.EffectOrderOwed) { effectOrderStep = 0; return; }
        if (c.FirstLook != 0 || pictureOwed != null || presetFxPending != null || presetFxAgain != null || fx.QueueWaiting > 0
            || !PresetFxReady || fx.AddonSeen < FxControls.OrderMinor) return;
        if (effectOrderStep == 0 && !FxAutoOk) return;   // (1.208.0)
        var now = Environment.TickCount64;
        switch (effectOrderStep)
        {
            case 0:
                if (OrderedSix.Count(x => fx.Get(x.file)?.FindTech(x.tech) != null) < 2) return;   // (not loaded: still owed)
                if (fx.OrderRight) { EffectOrderDone("already in order"); return; }
                if (!fx.OrderWrong) return;   // (the add-on hasn't checked yet: next frame)
                EffectOrderNow("automatically");
                effectOrderStep = 1;
                return;
            case 1:   // the queue is empty: the order applied
                effectOrderStep = 2;
                effectOrderSaveTries = 1;
                effectOrderSavesBefore = fx.Saves;
                fx.RequestSave();   // once, whatever ReShade's Auto Save says
                effectOrderCheckAt = now + 8000;
                return;
            default:
                if (fx.Saves != effectOrderSavesBefore) { EffectOrderDone("and ReShade's preset saved"); return; }
                if (now < effectOrderCheckAt) return;
                if (effectOrderSaveTries < 3) { effectOrderSaveTries++; fx.RequestSave(); effectOrderCheckAt = now + 8000; return; }
                effectOrderStep = 0;   // (given up: the line under the preset bar shows if the order is lost)
                c.EffectOrderOwed = false;
                MarkConfigChanged();
                Log.Warning("Lightwarden: the effects are in order, but ReShade's preset wasn't saved after 3 requests.");
                PresetSay("Lightwarden's effects are in order, but ReShade's preset couldn't be saved: click Save in ReShade's window "
                    + "(or turn its Auto Save on), or the order is gone at the next start.", true);
                return;
        }
    }

    private void EffectOrderDone(string how)
    {
        effectOrderStep = 0;
        config.EffectOrderOwed = false;
        MarkConfigChanged();
        Log.Information("Lightwarden: the effects' order is done (" + how + ").");
    }

    private void EffectOrderNow(string how)
    {
        fx.OrderEffects();
        effectOrderAskedAt = Environment.TickCount64;
        Log.Information("Lightwarden: Lightwarden's effects put in their drawing order in ReShade's list (" + how + "): DoF, Motion Blur, "
            + "Lens Flare, Lens, Grade, Finish.");
    }

    private static void DrawEffectOrder(Plugin p, Configuration c)
    {
        if (c.EffectOrderOwed || !p.fx.OrderWrong || p.fx.QueueWaiting > 0 || Environment.TickCount64 - p.effectOrderAskedAt < 3000) return;
        ImGui.PushTextWrapPos(0f);
        ImGui.TextColored(WarnColour, "Lightwarden's DoF, Motion Blur, Lens Flare, Lens, Grade and Finish are out of order in ReShade's "
            + "list, so they don't draw as they should.");
        ImGui.PopTextWrapPos();
        if (ImGui.Button("Put them in order##lworder")) p.EffectOrderNow("the button");
        if (ImGui.IsItemHovered()) Ui.Tip("Puts the six in this order in ReShade's list, in the places they already hold; other effects don't move. With "
            + "ReShade's Auto Save off, save in ReShade.");
    }

    // the pictures in ReShade's texture folders (deep where the path ends in **), by name, each once; names ReShade's list of
    // compile-time options can't hold (a comma or an equals sign) left out
    private static List<string> LensDirtPictures(bool all)
    {
        var names = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (dir, deep) in TextureSearchPaths())
        {
            try
            {
                if (!Directory.Exists(dir)) continue;
                var opt = new EnumerationOptions { RecurseSubdirectories = deep, MaxRecursionDepth = 6, IgnoreInaccessible = true };
                foreach (var f in Directory.EnumerateFiles(dir, "*", opt))
                {
                    var n = Path.GetFileName(f);
                    if (n.EndsWith(".cube", StringComparison.OrdinalIgnoreCase) || !PresetCore.GoodPictureName(n) || n.IndexOfAny(new[] { ',', '=' }) >= 0) continue;
                    if (!all && n.IndexOf("dirt", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    if (seen.Add(n)) names.Add(n);
                    if (names.Count >= 1000) break;
                }
            }
            catch { /* that folder left out */ }
        }
        names.Sort(StringComparer.OrdinalIgnoreCase);
        return names;
    }

    // ------------------------------------------------------------------ the LUT browser (Grade page)
    private static bool DrawLutBrowser(Plugin p, Configuration c)
    {
        var changed = false;
        if (!p.FxFrameStart()) { WarnText("The LUT browser needs the ReShade add-on 1.115."); return false; }
        var f = p.fx;
        Help("LUTs from the game folder's \"Lightwarden LUTs\" folder: PNG strips (width = height x height, e.g. 1024 x 32) "
            + "and .cube files (up to 65). Click one to use it in Lightwarden Grade; nothing is recompiled. The pick is saved "
            + "in your preset.\n.cube files can also go into the A and B slots (the buttons on their row): those layer on top "
            + "and feed Lightwarden Tonemap's film LUT.\nRenaming a file loses the pick.");
        if (!p.fxScanAsked) { f.RequestScan(); p.fxScanAsked = true; }
        var grade = f.Get(FxGrade);
        var gradeOk = grade != null && grade.Loaded && grade.FindUni("LutBrowseFile") != null;
        if (grade != null && grade.Loaded && !gradeOk)
            WarnText("This Lightwarden_Grade.fx is older than 1.1.0: copy the new one from the zip's reshade folder (the browser needs it).");
        else if (!gradeOk) ImGui.TextDisabled("Lightwarden Grade isn't loaded: turn it on above first (the pick is kept with its values).");
        // what's in use
        var st = f.BrowseStatus & 0xFFu;
        var name = f.BrowseName;
        var now = f.BrowseHash == 0 ? "None." : st switch
        {
            1 => $"Loading {name}...",
            2 => $"In use: {name} ({f.BrowseN}x{f.BrowseN}x{f.BrowseN}).",
            3 => "The preset's LUT isn't in the folder any more (renamed or removed).",
            4 => $"{name} couldn't be used: {LutWhy(f.BrowseStatus >> 8)}.",
            _ => "Loading...",
        };
        ImGui.TextUnformatted(now);
        // strength, before/after
        if (grade != null && grade.Loaded)
        {
            var s = grade.FindUni("LutBrowse");
            if (s != null) DrawFxControl(p, FxGrade, s);
        }
        var before = f.LutBefore;
        if (Ui.Checkbox("Show before (the LUT off, not saved)##lutb", ref before)) f.LutBefore = before;
        if (ImGui.IsItemHovered()) Ui.Tip("Before and after: the picture without the browser's LUT while this is ticked. Not saved; a hotkey can do it (Hotkeys below).");
        if (ImGui.Button("None##lutb")) f.PickLut("");
        ImGui.SameLine();
        if (ImGui.Button("Open the folder##lutb")) LutBridge.OpenFolder();
        ImGui.SameLine();
        if (ImGui.Button("Refresh the list##lutb")) f.RequestScan();
        ImGui.SameLine();
        if (ImGui.Button("Load it again##lutb")) f.ReloadLut();
        if (ImGui.IsItemHovered()) Ui.Tip("Reads the file in use again (after you changed it).");
        // the list
        var luts = f.Luts;
        if (luts.Count == 0) ImGui.TextDisabled(f.ScanDone ? "No LUTs in the folder (PNG strips or .cube files)." : "Reading the folder...");
        else if (ImGui.BeginChild("##lutlist", new Vector2(0f, Math.Min(luts.Count, 10) * (ImGui.GetTextLineHeightWithSpacing() + 6f) + 8f), true))
        {
            var dl = ImGui.GetWindowDrawList();
            foreach (var l in luts)
            {
                ImGui.PushID("lut" + l.Name);
                var pos = ImGui.GetCursorScreenPos();
                var h = ImGui.GetTextLineHeight();
                var cell = MathF.Max(4f, h / 2f);
                // the swatch: two rows of eight
                for (var k = 0; k < 16; k++)
                {
                    var x = pos.X + (k % 8) * cell;
                    var y = pos.Y + (k / 8) * cell;
                    var col = l.Status == 0 ? ImGui.GetColorU32(new Vector4(l.Swatch[k * 3] / 255f, l.Swatch[k * 3 + 1] / 255f, l.Swatch[k * 3 + 2] / 255f, 1f))
                                            : ImGui.GetColorU32(new Vector4(0.3f, 0.3f, 0.3f, 1f));
                    dl.AddRectFilled(new Vector2(x, y), new Vector2(x + cell, y + cell), col);
                }
                ImGui.Dummy(new Vector2(cell * 8f + 6f, cell * 2f));
                ImGui.SameLine();
                var picked = f.BrowseHash != 0 && f.BrowseHash == l.Hash;
                var label = l.Status == 0 ? $"{l.Name}   ({l.N}{(l.Kind == 1 ? ", .cube" : "")})" : $"{l.Name}   ({LutWhy(l.Status)})";
                ImGui.BeginDisabled(l.Status != 0 || !gradeOk);
                if (ImGui.Selectable(label, picked, ImGuiSelectableFlags.None, new Vector2(ImGui.GetContentRegionAvail().X - (l.Kind == 1 ? 70f : 0f), 0f)))
                    f.PickLut(l.Name);
                ImGui.EndDisabled();
                if (l.Kind == 1)
                {
                    ImGui.SameLine();
                    if (ImGui.SmallButton(c.LutA == l.Name ? "[A]" : "A")) { c.LutA = c.LutA == l.Name ? "" : l.Name; p.luts.Load(0, c.LutA); changed = true; }
                    if (ImGui.IsItemHovered()) Ui.Tip("Slot A (layered on top; also Lightwarden Tonemap's film LUT A). Again: empties it.");
                    ImGui.SameLine();
                    if (ImGui.SmallButton(c.LutB == l.Name ? "[B]" : "B")) { c.LutB = c.LutB == l.Name ? "" : l.Name; p.luts.Load(1, c.LutB); changed = true; }
                    if (ImGui.IsItemHovered()) Ui.Tip("Slot B (layered on top; also Lightwarden Tonemap's film LUT B). Again: empties it.");
                }
                ImGui.PopID();
            }
            ImGui.EndChild();
        }
        // the .cube slots and Grade's LUT settings
        ImGui.TextDisabled(LutStatusText(p, c, p.bridge));
        if (grade != null && grade.Loaded)
            foreach (var u in grade.Unis)
                if (!u.Hidden && u.Category == "LUTs" && u.Name != "LutBrowse") DrawFxControl(p, FxGrade, u);
        return changed;
    }

    private static string LutWhy(uint s) => s switch
    {
        1 => "couldn't be read",
        2 => "not a strip: width must be height x height",
        3 => "not a 3D .cube it can read",
        4 => "larger than 65",
        5 => "Windows' image decoder isn't available",
        _ => "couldn't be read",
    };

    // ------------------------------------------------------------------ the hotkeys (unset by default)
    private static readonly (string name, int key)[] FxKeyList = BuildFxKeys();
    private static (string, int)[] BuildFxKeys()
    {
        var l = new List<(string, int)> { ("(none)", 0) };
        for (var i = 1; i <= 12; i++) l.Add(($"F{i}", (int)VirtualKey.F1 + i - 1));
        for (var i = 0; i <= 9; i++) l.Add(($"Numpad {i}", (int)VirtualKey.NUMPAD0 + i));
        l.Add(("Insert", (int)VirtualKey.INSERT)); l.Add(("Delete", (int)VirtualKey.DELETE)); l.Add(("Home", (int)VirtualKey.HOME));
        l.Add(("End", (int)VirtualKey.END)); l.Add(("Page Up", (int)VirtualKey.PRIOR)); l.Add(("Page Down", (int)VirtualKey.NEXT));
        for (var ch = 'A'; ch <= 'Z'; ch++) l.Add((ch.ToString(), ch));
        for (var ch = '0'; ch <= '9'; ch++) l.Add((ch.ToString(), ch));
        return l.ToArray();
    }

    private static bool DrawFxHotkeys(Plugin p, Configuration c)
    {
        var changed = false;
        Help("Keys for quick looks, unset at first. Each works with no tab open. Pick a key and the modifiers that must be held with it "
            + "(only those: Ctrl+F5 doesn't fire with Ctrl+Shift held). Keys pressed while typing in the chat count too, so a modifier is wise.");
        changed |= FxKeyRow("Grade scopes on/off", ref c.FxKeyScopes, ref c.FxKeyScopesMods, "Lightwarden Grade Scopes (its histogram, waveform and vectorscope) on and off.");
        changed |= FxKeyRow("Grain on/off", ref c.FxKeyGrain, ref c.FxKeyGrainMods,
            $"Lightwarden Finish's grain to 0 and back (to {c.FxGrainOn:0.00}, the last grain set here). Saved with the preset like an edit.");
        changed |= FxKeyRow("LUT before/after", ref c.FxKeyLutBefore, ref c.FxKeyLutBeforeMods, "The browser's LUT off and on (not saved).");
        return changed;
    }

    private static bool FxKeyRow(string what, ref int key, ref int mods, string tip)
    {
        var changed = false;
        ImGui.PushID("fxkey" + what);
        var cur = key;
        var idx = Array.FindIndex(FxKeyList, k => k.key == cur);
        if (idx < 0) idx = 0;
        ImGui.SetNextItemWidth(ImGui.GetFontSize() * 8f);
        if (Ui.BeginCombo(what, FxKeyList[idx].name))
        {
            for (var i = 0; i < FxKeyList.Length; i++)
                if (ImGui.Selectable(FxKeyList[i].name, i == idx)) { key = FxKeyList[i].key; changed = true; }
            ImGui.EndCombo();
        }
        if (ImGui.IsItemHovered()) Ui.Tip(tip);
        if (key != 0)
        {
            bool ctrl = (mods & 1) != 0, shift = (mods & 2) != 0, alt = (mods & 4) != 0;
            ImGui.SameLine(); if (Ui.Checkbox("Ctrl", ref ctrl)) changed = true;
            ImGui.SameLine(); if (Ui.Checkbox("Shift", ref shift)) changed = true;
            ImGui.SameLine(); if (Ui.Checkbox("Alt", ref alt)) changed = true;
            mods = (ctrl ? 1 : 0) | (shift ? 2 : 0) | (alt ? 4 : 0);
        }
        ImGui.PopID();
        return changed;
    }

}
