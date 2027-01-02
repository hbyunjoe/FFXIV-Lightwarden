using System;
using System.Linq;
using Dalamud.Bindings.ImGui;

namespace Lightwarden;

public sealed partial class Plugin
{
    private sealed partial class BridgeWindow
    {
        private const float SimpleWidth = 230f;
        private static readonly string[] SimpleSizeNames =
        {
            "The game's own", "Native (DLAA, 100 %)", "Ultra Quality (77 %)", "Quality (67 %)", "Balanced (58 %)", "Performance (50 %)",
            "Ultra Performance (33 %)",
        };
        private static readonly int[] SimpleSizeValues = { 0, 100, 77, 67, 58, 50, 33 };

        private static bool DrawSimplePage(Plugin p, Configuration c)
        {
            var changed = false;
            ImGui.TextUnformatted("Quality");
            ImGui.SameLine();
            ImGui.TextDisabled($"   {Math.Max(ImGui.GetIO().Framerate, 0f):0} frames a second now");
            int overall;
            lock (p.settingsLock) overall = Quality.Overall(c, c.QualityPicked, c.QualityLook);
            ImGui.SetNextItemWidth(SimpleWidth);
            if (Ui.BeginCombo("Overall quality##simple", Quality.LevelNames[overall]))
            {
                foreach (var l in Quality.OverallLevels)
                {
                    if (ImGui.Selectable(Quality.LevelNames[l] + "##simpleall", l == overall))
                    {
                        lock (p.settingsLock) Quality.PickOverall(l, c, c.QualityPicked, c.QualityLook);
                        p.ActivityPicked(null);
                        changed = true;
                    }
                    if (ImGui.IsItemHovered())
                        Ui.Tip(l == Quality.Ultra ? "The full look, with nothing left out."
                            : l == Quality.VeryLow
                                ? "For the most frames: Lightwarden's reflections, bounced light, fog, clouds and bloom are off, and the game's "
                                    + "own show. Soft sun shadows, the shading in corners, skin and the colours stay."
                            : "Puts every row below at " + Quality.LevelNames[l] + ". A row that has no such level takes the next one up.");
                }
                ImGui.EndCombo();
            }
            if (ImGui.IsItemHovered())
                Ui.Tip("Sets every row below at once. Ultra is the full look; each step down trades some detail for frame rate. "
                    + "Custom means the rows are at different levels.\nCost: Ultra is the heaviest, Very Low the lightest. How much a step saves "
                    + "depends on the scene: most in crowds, in rain and at night.");
            changed |= DrawSimpleRenderSize(p, c);
            var anyCustom = false;
            foreach (var r in Quality.Rows)
            {
                int shown;
                lock (p.settingsLock) shown = Quality.Shown(r, c, c.QualityPicked, c.QualityLook);
                anyCustom |= shown == Quality.Custom;
                ImGui.SetNextItemWidth(SimpleWidth);
                if (Ui.BeginCombo(r.Label + "##simplerow" + r.Key, r.Name(shown)))
                {
                    for (var l = Quality.Off; l <= Quality.Ultra; l++)
                    {
                        if (!r.Has(l)) continue;
                        if (ImGui.Selectable(r.Name(l) + "##simple" + r.Key + l, l == shown))
                        {
                            lock (p.settingsLock) Quality.Pick(r, l, c, c.QualityPicked, c.QualityLook);
                            p.ActivityPicked(r.Key);
                            changed = true;
                        }
                        if (ImGui.IsItemHovered()) Ui.Tip(l == Quality.Ultra ? "The full look for this row, with nothing left out." : r.What[l]);
                    }
                    ImGui.EndCombo();
                }
                if (ImGui.IsItemHovered())
                    Ui.Tip(r.Tip + (shown == Quality.Custom
                        ? "\nCustom: its settings no longer match the level (changed by hand in the other tabs, or the level itself changed "
                          + "in an update). Pick a level to apply it again."
                        : shown == Quality.Ultra ? "" : "\nNow: " + r.What[shown]));
            }

            if (anyCustom)
            {
                ImGui.PushTextWrapPos(0f);
                ImGui.TextDisabled("Custom: a row's settings no longer match its level (changed by hand, or the level itself changed in an "
                    + "update). Your settings are kept; pick a level to use it again.");
                ImGui.PopTextWrapPos();
            }

            Ui.Heading("Path tracing##simplert");
            DrawRtLevel(p, "##simplert", SimpleWidth);
            DrawRtNetwork(p, "##simplert");
            DrawMadeRow(p, "##simplert", SimpleWidth);

            changed |= DrawActivityQuality(p, c);

            Ui.Heading("Choices");
            changed |= DrawCloudShapes(p, c, "simple", SimpleWidth);
            DrawStylePicker(p, c, "simplestyle", SimpleWidth, false);
            SimpleFxSwitch(p, FxMotion, "Motion blur", "Fast movement blurs the way it does on film.\nCost: Low (one pass over the picture).");
            SimpleFxSwitch(p, FxLensFlare, "Lens flare", "Bright lights leave flares and ghost reflections, as in a real camera lens.\nCost: Low.");
            SimpleFxValue(p, FxLens, "LensDirt", "Lens dirt");
            SimpleGrainSwitch(p);
            if (p.fx.Get(FxLens) is { Loaded: true } lens && lens.FindUni("LensDirtLook") != null)
                WarnText("Your Lightwarden_Lens.fx is older than 1.7.0: " + NewFilesHow + ".");
            changed |= Ui.Checkbox("Foot IK##simple", ref c.FootIk);
            if (ImGui.IsItemHovered()) Ui.Tip("Your character's feet settle onto slopes and steps while standing.\nCost: Almost free (a little CPU time).");
            changed |= Ui.Checkbox("Forgiven Curiosity##simple", ref c.Mate);
            if (ImGui.IsItemHovered()) Ui.Tip("A small winged being floats beside you and carries a light. Its settings are under Light & Shadow > Forgiven "
                + "Curiosity.\nCost: its light's, as any lamp's, and about 0.05 ms for its body (a guess).");
            changed |= Ui.Checkbox("Reduced flashes##simple", ref c.WxCalm);
            if (ImGui.IsItemHovered()) Ui.Tip("For who is sensitive to flashing light. Lightning in Lightwarden's clouds is one slow, faint swell; without this, up to three "
                + "strokes in a second. The game's own lightning stays.\nCost: none.");

            Ui.Heading("Screen");
            if (p.fx.Get(FxTonemap) is { Loaded: true } tm && tm.FindUni("TmSdrLift") == null)
                WarnText("Your Lightwarden_Tonemap.fx is older than 1.16 (SDR screens' darks): " + NewFilesHow + ".");
            changed |= DrawSimpleHdr(p, c);

            if (Ui.Seek is { Top: "Simple" } sk && (sk.Label.EndsWith("##selftest", StringComparison.Ordinal) || sk.Label.Contains("patch"))) patchSought = true;
            if (patchSought || Ui.Indexing || PatchTrouble(p, c)) changed |= DrawPatchStatus(p, c);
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
                Ui.Tip("Loads the look Lightwarden ships with (\"Default\") and its light edits. You see what will change before it does, and can untick "
                    + "either of the two. Undo above takes it back. Your quality levels stay as they are.");
            ImGui.SameLine();
            changed |= Ui.Checkbox("Show all settings##simple", ref c.ShowAllSettings);
            if (ImGui.IsItemHovered())
                Ui.Tip("On: every setting, in tabs, with this page as one of them. Off: only this page.\nCost: none.");
            return changed;
        }

        private static bool DrawSimpleHdr(Plugin p, Configuration c)
        {
            var changed = false;
            var have = p.atmos.TryReadCamera(out var rd);
            var own = have ? rd.HdrOwnStatus : 0u;
            var looked = p.AddonMinorNow >= SimpleHdrAddon && (own & (1u << 5)) != 0;
            var why = "";
            if (!c.Enabled) why = "Lightwarden is off.";
            else if (p.AddonMinorNow < HdrOwnAddonMinor) why = $"Needs the ReShade add-on 1.164 or newer (this one is {AddonVer(p.AddonMinorNow)}).";
            else if ((own & 8u) != 0) why = "A RenoDX add-on is loaded: it makes the picture HDR itself.";
            else if (p.GameFullScreen()) why = HdrFullScreenText;
            else if (looked && (own & (1u << 6)) == 0)
                why = Host.Linux ? "The game sees no HDR screen. " + Host.NoHdr() + "." : "Windows HDR is off for this screen: switch it on in Windows' display settings (or Win+Alt+B).";
            var on = c.HdrOutput;
            ImGui.BeginDisabled(why.Length > 0 && !on);
            if (Ui.Checkbox("HDR##simplehdr", ref on))
            {
                c.HdrOutput = on; c.HdrOwn = on;
                changed = true;
            }
            ImGui.EndDisabled();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                Ui.Tip("Lightwarden's own HDR picture, up to your screen's peak. Needs Windows HDR, Borderless Windowed and "
                    + "Lightwarden Tonemap in ReShade; the first time, it starts with the next game start.\nCost: one full-screen "
                    + "pass and about 20 MB.");
            ImGui.PushTextWrapPos(0f);
            ImGui.TextDisabled(why.Length > 0 ? why : !on ? "Off: the SDR picture." : SimpleHdrState(c, rd, own));
            ImGui.PopTextWrapPos();
            if (!on) return changed;

            ImGui.BeginDisabled(why.Length > 0);
            ImGui.SetNextItemWidth(SimpleWidth);
            changed |= Ui.SliderFloat("Peak (nits)##simplehdr", ref c.HdrPeakNits, 400f, 2000f, "%.0f");
            var nits = have ? rd.HdrOwnNits : 0f;
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                Ui.Tip("The brightest your screen shows: the number the Windows HDR Calibration app gives you. Highlights roll "
                    + "off to it; too high and the brightest lights clip to flat white." + (nits > 1f && float.IsFinite(nits)
                        ? $" This screen tells Windows about {nits:0} nits." : ""));
            if (nits >= 400f && nits <= 4000f && float.IsFinite(nits) && MathF.Abs(nits - c.HdrPeakNits) >= 1f)
            {
                ImGui.SameLine();
                if (ImGui.SmallButton($"Use the screen's {nits:0}##simplehdr")) { c.HdrPeakNits = MathF.Round(nits); changed = true; }
                if (ImGui.IsItemHovered())
                    Ui.Tip("Sets the peak to what the screen tells Windows. The calibration app's number is usually closer.");
            }
            ImGui.SetNextItemWidth(SimpleWidth);
            changed |= Ui.SliderFloat("Paper white (nits)##simplehdr", ref c.HdrPaperNits, 80f, 400f, "%.0f");
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                Ui.Tip("How bright white looks: a white wall in daylight, and the game's UI. Lower gives a dimmer picture with "
                    + "more room for highlights; about 200 is a good start.");
            ImGui.EndDisabled();
            c.HdrPeakNits = float.IsFinite(c.HdrPeakNits) ? Math.Clamp(c.HdrPeakNits, 400f, 4000f) : 510f;
            c.HdrPaperNits = float.IsFinite(c.HdrPaperNits) ? Math.Clamp(c.HdrPaperNits, 80f, MathF.Min(400f, c.HdrPeakNits)) : 203f;
            return changed;
        }

        private static string SimpleHdrState(Configuration c, AtmosBridge.CameraReading rd, uint own)
        {
            var st = rd.HdrStatus;
            if ((st & 32u) != 0) return "Lightwarden Tonemap drew nothing: tick it in ReShade.";
            if ((st & 512u) != 0 || (st & 8u) != 0)
                return string.Format(System.Globalization.CultureInfo.InvariantCulture, "On (paper white {0:0}, peak {1:0} nits).",
                    c.HdrPaperNits, c.HdrPeakNits);
            if ((own & 4u) != 0 && (st & 4u) == 0)
                return PublicBuild ? "Another program's HDR output is loaded, with its HDR off: the picture stays SDR."
                    : "OptiScaler's bridge is loaded with its HDR10 output off: the picture stays SDR (the Camera tab says how).";
            if ((own & 4u) != 0 || (st & 4u) != 0) return "Starting.";
            if ((own & 2u) == 0) return ((rd.HdrBbStatus & (1u << 10)) != 0 || ((rd.HdrBbStatus >> 16) & 0xFFu) == 2u)
                ? "Held off after a start that didn't get far: untick and tick it to try again."
                : "Starts with the next game start (not with a RenoDX add-on loaded).";
            return "Starting.";
        }

        /// <summary>The render size row.</summary>
        private static bool DrawSimpleRenderSize(Plugin p, Configuration c)
        {
            var changed = false;
            var up = c.FsrOn ? 2 : c.DlssControls ? 1 : 0;
            ImGui.SetNextItemWidth(SimpleWidth);
            if (Ui.Combo("Upscaler##simple", ref up, UpscalerNames, UpscalerNames.Length))
            {
                c.DlssControls = up == 1;
                if (up == 1) p.DlssAgain();
                if (up == 2) p.FsrPicked();
                c.FsrOn = up == 2;
                if (up != 0) c.FollowSceneSize = true;
                changed = true;
            }
            if (ImGui.IsItemHovered())
                Ui.Tip("Which upscaler makes the final picture: NVIDIA DLSS (RTX cards) or AMD FSR (any card; Lightwarden uses AMD's newer "
                    + "version). Pick the same one in the game's System Configuration > Graphics Settings > Graphics Upscaling.\n"
                    + "Cost: depends on the render size below.");
            var need = GameUpscalerNote(p, c, up);
            if (need.Length > 0) NoteText(need);
            DrawSizeNote(p);
            if (up == 0) return changed;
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
                    Ui.Tip("How large the game draws the scene before AMD FSR scales it to your screen. The biggest single lever on frame "
                        + "rate.\nCost: smaller is faster but softer.");
                if (p.GposeSizeNote() is { Length: > 0 } gp) NoteText(gp);
                if (FsrFromAmd(c)) DrawExtra(p, ExtraSet.Fsr, "simple");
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
                    if (SimpleSizeValues[i] is > 0 and < 100) c.FollowSceneSize = true;
                    changed = true;
                }
                ImGui.EndCombo();
            }
            ImGui.EndDisabled();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                Ui.Tip("How large the game draws the scene before NVIDIA DLSS scales it to your screen. It needs an RTX card with DLSS picked "
                    + "in the game, and Ultra Performance is meant for 4K and up. Your first pick takes effect at the next game start.\n"
                    + "Cost: smaller is faster but softer.");
            if (p.GposeSizeNote() is { Length: > 0 } gpose) NoteText(gpose);
            if (old) ImGui.TextDisabled($"Render size needs the ReShade add-on 1.163 (this one is {AddonVer(p.AddonMinorNow)}).");
            else if (c.DlssControls) { ImGui.PushTextWrapPos(0f); ImGui.TextDisabled("Render size now: " + DlssControlsText(p) + "."); ImGui.PopTextWrapPos(); }
            return changed;
        }

        /// <summary>One of Lightwarden's ReShade effects' values, drawn as its own tab draws it.</summary>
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

        /// <summary>Film grain on or off.</summary>
        private static void SimpleGrainSwitch(Plugin p)
        {
            var e = p.FxFrameStart() ? p.fx.Get(FxFinish) : null;
            var u = e != null && e.Loaded ? e.FindUni("FinGrain") : null;
            var on = false;
            var now = 0f;
            uint[] v = Array.Empty<uint>();
            var have = u != null && p.fx.TryValue(FxFinish, u, out v) && v.Length > 0;
            if (have) { now = FxControls.F(v[0]); on = now > 0f; }
            ImGui.BeginDisabled(!have);
            if (Ui.Checkbox("Film grain##simplefxgrain", ref on) && u != null)
            {
                if (!on && now > 0f) { p.config.FxGrainOn = now; p.MarkConfigChanged(); }
                var g = p.config.FxGrainOn > 0f ? p.config.FxGrainOn : 0.3f;
                p.fx.SetUniform(FxFinish, u, new[] { BitConverter.SingleToUInt32Bits(on ? g : 0f), 0u, 0u, 0u });
            }
            ImGui.EndDisabled();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                Ui.Tip("A fine film grain over the picture. Turning it back on restores the last amount you set (the slider is under Picture > Finish)."
                    + "\nCost: Almost free." + (have ? "" : "\nNot available now: ReShade isn't answering, or Lightwarden Finish isn't loaded in ReShade."));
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
