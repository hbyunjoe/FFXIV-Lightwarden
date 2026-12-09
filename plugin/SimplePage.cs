using System;
using System.Linq;
using Dalamud.Bindings.ImGui;

namespace Lightwarden;

// (plugin 1.183) The simple page (the draft of Dec 2, as he marked it up): one page for the public build, in the place of the tabs.
//   - Quality: an overall level and one row per part (QualityLevels.cs: each level is a bundle of settings that exist already), with
//     the DLSS render size first (the largest lever: nearly all of Lightwarden's cost is paid per pixel).
//   - Choices: taste, not quality: the clouds' shapes, the picture style (PictureStyles.cs), motion blur, the lens flare, Foot IK.
//     ((1.207) and "Lens dirt", Lightwarden Lens's one dirt amount: the same value as the Camera tab's)
//     ((1.183.1) "Depth of field in cutscenes" taken off the page at his word; it stays in the full tabs.)
//   - Screen: HDR output (the full tabs' own section, as it is).
//   - What a game patch turned off, the add-on's state, "Back to the shipped look", and "Show all settings".
// Nothing is kept twice: every control here writes a setting the full tabs have too, so the two always agree. With "Show all
// settings" on (his own build's default) today's tabs are there as before, with this page as their last tab. No new drawing code.
public sealed partial class Plugin
{
    private sealed partial class BridgeWindow
    {
        private const float SimpleWidth = 230f;
        private static readonly string[] SimpleSizeNames =
        {
            "The game's own", "Native (DLAA, 100 %)", "Ultra Quality (77 %)", "Quality (67 %)", "Balanced (58 %)", "Performance (50 %)",
            "Ultra Performance (33 %)",   // (1.207.3)
        };
        private static readonly int[] SimpleSizeValues = { 0, 100, 77, 67, 58, 50, 33 };

        private static bool DrawSimplePage(Plugin p, Configuration c)
        {
            var changed = false;
            // ------------------------------------------------------------------------------------------------ quality
            ImGui.TextUnformatted("Quality");
            ImGui.SameLine();
            ImGui.TextDisabled($"   {Math.Max(ImGui.GetIO().Framerate, 0f):0} frames a second now");
            int overall;
            lock (p.settingsLock) overall = Quality.Overall(c, c.QualityPicked, c.QualityLook);
            ImGui.SetNextItemWidth(SimpleWidth);
            if (Ui.BeginCombo("Overall quality##simple", Quality.LevelNames[overall]))
            {
                for (var l = Quality.Low; l <= Quality.Ultra; l++)
                {
                    if (ImGui.Selectable(Quality.LevelNames[l] + "##simpleall", l == overall))
                    {
                        lock (p.settingsLock) Quality.PickOverall(l, c, c.QualityPicked, c.QualityLook);
                        changed = true;
                    }
                    if (ImGui.IsItemHovered())
                        Ui.Tip(l == Quality.Ultra ? "Everything, as the look was made." : "Sets every row below to " + Quality.LevelNames[l]
                            + " (a row without that level takes the next one up).");
                }
                ImGui.EndCombo();
            }
            if (ImGui.IsItemHovered())
                Ui.Tip("Sets every row below at once. Ultra is the look as it was made; each level down leaves more out and runs faster. "
                    + "Custom: the rows differ.\nCost: Ultra the most, Low the least.");
            changed |= DrawSimpleRenderSize(p, c);
            foreach (var r in Quality.Rows)
            {
                int shown;
                lock (p.settingsLock) shown = Quality.Shown(r, c, c.QualityPicked, c.QualityLook);
                ImGui.SetNextItemWidth(SimpleWidth);
                if (Ui.BeginCombo(r.Label + "##simplerow" + r.Key, r.Name(shown)))
                {
                    for (var l = Quality.Off; l <= Quality.Ultra; l++)
                    {
                        if (!r.Has(l)) continue;
                        if (ImGui.Selectable(r.Name(l) + "##simple" + r.Key + l, l == shown))
                        {
                            lock (p.settingsLock) Quality.Pick(r, l, c, c.QualityPicked, c.QualityLook);
                            changed = true;
                        }
                        if (ImGui.IsItemHovered()) Ui.Tip(l == Quality.Ultra ? "Everything, as the look has it." : r.What[l]);
                    }
                    ImGui.EndCombo();
                }
                if (ImGui.IsItemHovered())
                    Ui.Tip(r.Tip + (shown == Quality.Custom
                        ? "\nCustom: its settings were changed by hand in the full tabs. Pick a level to set them again."
                        : shown == Quality.Ultra ? "" : "\nNow: " + r.What[shown]));
            }

            // ------------------------------------------------------------------------------------------------ choices
            Ui.Heading("Choices");
            var shapes = c.CloudsShapesNubis ? 1 : 0;
            ImGui.SetNextItemWidth(SimpleWidth);
            if (Ui.Combo("Cloud shapes##simple", ref shapes, new[] { "Classic", "Nubis" }, 2)) { c.CloudsShapesNubis = shapes == 1; changed = true; }
            if (ImGui.IsItemHovered())
                Ui.Tip("How Lightwarden's clouds are shaped. Classic: the first shapes. Nubis: rounder, more built-up shapes.\nCost: about the same.");
            DrawSimpleStyle(p, c);
            SimpleFxSwitch(p, FxMotion, "Motion blur", "Fast movement blurs the way a film camera's shutter does.\nCost: one pass over the picture.");
            SimpleFxSwitch(p, FxLensFlare, "Lens flare", "Bright lights make flares and ghosts in the lens.\nCost: small.");
            SimpleFxValue(p, FxLens, "LensDirt", "Lens dirt");   // (1.207) the one dirt amount, here as in the Camera tab
            if (p.fx.Get(FxLens) is { Loaded: true } lens && lens.FindUni("LensDirtLook") != null)
                WarnText("Your Lightwarden_Lens.fx is older than 1.7.0: copy the new one and Lightwarden_LensDirt.png from the zip's game folder.");
            changed |= Ui.Checkbox("Foot IK##simple", ref c.FootIk);   // ((1.183.1) his name for it)
            if (ImGui.IsItemHovered()) Ui.Tip("Your character's feet follow slopes and steps while standing.\nCost: a little CPU time.");

            // ------------------------------------------------------------------------------------------------ screen
            Ui.Heading("Screen");
            changed |= DrawHdr(p, c);

            // ------------------------------------------------------------------------------------------------ state
            changed |= DrawPatchStatus(p, c);   // (PublicBuild.cs)
            ImGui.Separator();
            var shipped = p.presetList.FirstOrDefault(e => e.Shipped && !e.PictureOnly && e.Error.Length == 0 && e.Name == "Default");
            ImGui.BeginDisabled(shipped == null);
            if (ImGui.Button("Back to the shipped look##simple") && shipped != null)
            {
                try { p.PresetBeginLoad(p.PresetRead(shipped, true), shipped: true); }
                catch (PresetException ex) { p.PresetSay("Not loaded: " + ex.Message, true); }
            }
            ImGui.EndDisabled();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                Ui.Tip("Loads the look Lightwarden ships with (\"Default\"). It shows what will change first, and Undo above takes it back. "
                    + "Your quality levels stay as you set them.");
            ImGui.SameLine();
            changed |= Ui.Checkbox("Show all settings##simple", ref c.ShowAllSettings);
            if (ImGui.IsItemHovered())
                Ui.Tip("On (the default): every setting, in tabs, with this page as one of them. Off: only this page.\nCost: none.");
            return changed;
        }

        /// <summary>The render size row: the DLSS controls' size (UpscalingPlugin.cs), by name.</summary>
        private static bool DrawSimpleRenderSize(Plugin p, Configuration c)
        {
            var changed = false;
            // (1.207.4) the upscaler first, as on Tools > Upscaling, with its line when the game's setting doesn't match
            var up = c.FsrOn ? 2 : c.DlssControls ? 1 : 0;
            ImGui.SetNextItemWidth(SimpleWidth);
            if (Ui.Combo("Upscaler##simple", ref up, UpscalerNames, UpscalerNames.Length))
            {
                c.DlssControls = up == 1;
                c.FsrOn = up == 2;
                if (up != 0) c.FollowSceneSize = true;
                changed = true;
            }
            if (ImGui.IsItemHovered())
                Ui.Tip("NVIDIA DLSS for NVIDIA RTX cards; AMD FSR for any card (Lightwarden runs AMD's newer FSR). Pick the same one in "
                    + "the game (System Configuration > Graphics Settings > Graphics Upscaling).\nCost: see the render size.");
            var need = GameUpscalerNote(p, c, up);
            if (need.Length > 0) WarnText(need);
            if (up == 0) return changed;
            // (1.207.4) with AMD FSR picked: its sizes, which are the game's own 3D resolution scale
            if (c.FsrOn)
            {
                var (_, scale) = p.GameUpscaling();
                var fat = Array.IndexOf(FsrSizeValues, scale);
                ImGui.SetNextItemWidth(SimpleWidth);
                if (Ui.BeginCombo("Render size##simplefsr", scale == 0u ? "Unknown" : fat >= 0 ? FsrSizeNames[fat] : $"Custom ({scale} %)"))
                {
                    for (var i = 0; i < FsrSizeValues.Length; i++)
                        if (ImGui.Selectable(FsrSizeNames[i] + "##simplefsrsize", i == fat)) p.SetGameRenderScale(FsrSizeValues[i]);
                    ImGui.EndCombo();
                }
                if (ImGui.IsItemHovered())
                    Ui.Tip("The size the game draws at before AMD FSR makes the full picture. The largest lever on speed.\n"
                        + "Cost: smaller is faster and softer.");
                ImGui.PushTextWrapPos(0f); ImGui.TextDisabled("FSR now: " + FsrText(p) + "."); ImGui.PopTextWrapPos();
                return changed;
            }
            var old = p.AddonMinorNow < DlssCtlAddonMinor;
            var size = c.DlssControls && c.DlssSize is >= 33 and <= 100 ? c.DlssSize : 0;
            var at = Array.IndexOf(SimpleSizeValues, size);
            var preview = at >= 0 ? SimpleSizeNames[at] : $"Custom ({size} %)";
            ImGui.BeginDisabled(old);
            ImGui.SetNextItemWidth(SimpleWidth);
            if (Ui.BeginCombo("Render size##simple", preview))
            {
                for (var i = 0; i < SimpleSizeValues.Length; i++)
                {
                    if (!ImGui.Selectable(SimpleSizeNames[i] + "##simplesize", i == at)) continue;
                    c.DlssSize = SimpleSizeValues[i];
                    c.DlssSizeCustom = false;
                    if (SimpleSizeValues[i] != 0) { c.DlssControls = true; c.DlssSizeLive = true; }
                    // (1.205.3) a size below 100%: the passes must follow it, or the reflections lean and the AO, GI and fog sit wrong
                    if (SimpleSizeValues[i] is > 0 and < 100) c.FollowSceneSize = true;
                    changed = true;
                }
                ImGui.EndCombo();
            }
            ImGui.EndDisabled();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                Ui.Tip("The size the game draws at before NVIDIA DLSS makes the full picture: the biggest lever on speed. Needs an RTX "
                    + "card and DLSS picked in the game. Ultra Performance is for 4K and up. The first pick counts from the next game start.\nCost: smaller is faster and softer.");
            if (old) ImGui.TextDisabled($"Render size needs the ReShade add-on 1.163 (this one is {AddonVer(p.AddonMinorNow)}).");
            else if (c.DlssControls) { ImGui.PushTextWrapPos(0f); ImGui.TextDisabled("Render size now: " + DlssControlsText(p) + "."); ImGui.PopTextWrapPos(); }
            return changed;
        }

        /// <summary>The picture style: "The look's own", then each style there is (PictureStyles.cs).</summary>
        private static void DrawSimpleStyle(Plugin p, Configuration c)
        {
            var styles = p.StyleList();
            ImGui.SetNextItemWidth(SimpleWidth);
            if (Ui.BeginCombo("Picture style##simple", c.PictureStyle.Length == 0 ? "The look's own" : c.PictureStyle))
            {
                if (ImGui.Selectable("The look's own##simplestyle", c.PictureStyle.Length == 0)) p.StyleBackToOwn();
                for (var i = 0; i < styles.Count; i++)
                {
                    var e = styles[i];
                    if (ImGui.Selectable(e.Name + (e.Shipped ? "  (shipped)" : "") + "##simplestyle" + i,
                                         string.Equals(e.Name, c.PictureStyle, StringComparison.OrdinalIgnoreCase)))
                    {
                        try { p.StyleApply(p.PresetRead(e, true)); }
                        catch (PresetException ex) { p.PresetSay("Not set: " + ex.Message, true); }
                    }
                    if (e.Description.Length > 0 && ImGui.IsItemHovered()) Ui.Tip(e.Description);
                }
                if (styles.Count == 0) ImGui.TextDisabled("No styles yet.");
                ImGui.EndCombo();
            }
            if (ImGui.IsItemHovered())
                Ui.Tip("How the finished picture is graded: colour, contrast, grain, bloom. \"The look's own\" puts it back. Make your "
                    + "own in Tools > Presets (Save as, \"A picture style\").\nCost: none.");
        }

        /// <summary>(1.207) One of Lightwarden's ReShade effects' values, drawn as its own tab draws it: the same value, so the two
        /// always agree. Greyed while ReShade isn't answering or the effect isn't loaded.</summary>
        private static void SimpleFxValue(Plugin p, string file, string name, string label)
        {
            var e = p.FxFrameStart() ? p.fx.Get(file) : null;
            var u = e != null && e.Loaded ? e.FindUni(name) : null;
            ImGui.PushID("simplefxv" + file + name);
            ImGui.SetNextItemWidth(SimpleWidth);
            if (u != null) DrawFxControl(p, file, u);
            else
            {
                var zero = 0f;
                ImGui.BeginDisabled();
                Ui.SliderFloat(label + "##off", ref zero, 0f, 1f, "-");
                ImGui.EndDisabled();
                if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                    Ui.Tip("Not available now: ReShade isn't answering, or this effect isn't loaded in ReShade.");
            }
            ImGui.PopID();
        }

        /// <summary>One of Lightwarden's ReShade effects, on or off (its first switch, as its own tab has it).</summary>
        private static void SimpleFxSwitch(Plugin p, string file, string label, string tip)
        {
            var e = p.fx.Get(file);
            var t = e != null && e.Loaded ? e.Techs.FirstOrDefault(x => !x.Hidden) : null;
            var on = false;
            var have = t != null && p.fx.TryTech(file, t, out on);
            ImGui.BeginDisabled(!have);
            if (Ui.Checkbox(label + "##simplefx" + file, ref on) && t != null) p.fx.SetTechnique(file, t, on);
            ImGui.EndDisabled();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                Ui.Tip(tip + (have ? "" : "\nNot available now: ReShade isn't answering, or this effect isn't loaded in ReShade."));
        }
    }
}
