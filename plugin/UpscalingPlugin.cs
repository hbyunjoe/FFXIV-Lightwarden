using Dalamud.Bindings.ImGui;

namespace Lightwarden;

public sealed partial class Plugin
{
    internal float fsrJitterK = 4f;
    private uint fsrReachSeq = uint.MaxValue;
    private uint FsrKBits() => (uint)Math.Clamp(MathF.Round(fsrJitterK * 16f), 16f, 128f);
    internal const uint FsrAddon = 30800;
    private bool fsrJmHeld;
    private float fsrJmGame;
    /// <summary>Camera word 624.</summary>
    private uint fsrPicks;
    private long fsrCameSeen;
    private long fsrPickedAt;
    internal void FsrPicked() { fsrPicks = fsrPicks % 63u + 1u; fsrPickedAt = Environment.TickCount64; }
    /// <summary>(Package 330, his "as a safety net for AMD FSR users") FSR 3.1 is what everybody begins with, FSR 4 a choice.</summary>
    private void FsrBack()
    {
        if (config.FsrKind != 0 || !config.FsrOn || !Card.Amd || Environment.TickCount64 - fsrPickedAt < 3000 || !atmos.TryReadCamera(out var rd) || (rd.FsrStatus & 128u) == 0) return;
        config.FsrKind = 1; config.FsrFell = true;
        SaveConfigNow();
        Log.Information("Lightwarden: FSR 4 closed the game or broke down as it started: back to FSR 3.1 (Tools > Upscaling, \"FSR version\").");
    }
    /// <summary>(Package 323) AMD's own file is meant.</summary>
    internal static bool FsrFromAmd(Configuration c) => c.FsrKind == 0 && Card.Amd
        ;
    internal uint FsrCtlWord()
    {
        var c = config;
        if (extras is { } e && e.Came(ExtraSet.Fsr) is var cameNow && cameNow != fsrCameSeen) { fsrCameSeen = cameNow; FsrPicked(); }
        var inFrame = c.Enabled && c.FsrOn && AddonMinorNow >= FsrAddon
            && !(extras is { } x && Environment.TickCount64 - x.Came(ExtraSet.Fsr) < 700);
        var sharp = (uint)Math.Clamp(MathF.Round((float.IsFinite(c.FsrSharpness) ? c.FsrSharpness : 0.2f) * 255f), 0f, 255f) << 16
                    | FsrKBits() << 8 | fsrPicks << 24 | (c.FsrKind == 1 ? 1u << 31 : 0u);
        return inFrame ? 1u | 2u | sharp : 0u;
    }
    private unsafe void FsrJitterTick()
    {
        FsrBack();
        var gc = FFXIVClientStructs.FFXIV.Client.Graphics.Render.GraphicsConfig.Instance();
        var st = atmos.TryReadCamera(out var rd) ? rd.FsrStatus : 0u;
        var on = (FsrCtlWord() & 2u) != 0 && gc != null && (st & (3u << 16)) != 0;
        if (!on)
        {
            if (fsrJmHeld && gc != null) { gc->JitterMultiplier = fsrJmGame; Log.Information($"Lightwarden: FSR: the game's jitter multiplier back at {fsrJmGame:0.###}."); }
            fsrJmHeld = false;
            return;
        }
        if (!fsrJmHeld)
        {
            var jm = gc->JitterMultiplier;
            if (!float.IsFinite(jm) || jm <= 0.01f || jm >= 16f) return;
            fsrJmGame = jm; fsrJmHeld = true;
            Log.Information($"Lightwarden: FSR: the game's jitter multiplier was {jm:0.###}; x {fsrJitterK:0.##} while FSR runs.");
        }
        var w = rd.FsrReach;
        if (w != 0u && (w >> 20) != fsrReachSeq)
        {
            fsrReachSeq = w >> 20;
            var reach = (w & 0xFFFu) / 1000f;
            if (((w >> 12) & 0xFFu) == FsrKBits() && reach > 0.05f)
            {
                var k = Math.Clamp(fsrJitterK * 0.5f / reach, 1f, 8f);
                if (MathF.Abs(k / fsrJitterK - 1f) > 0.06f)
                {
                    Log.Information($"Lightwarden: FSR: the jitter reached +-{reach:0.000} px at x {fsrJitterK:0.##}: x {k:0.##} from now.");
                    fsrJitterK = k;
                }
            }
        }
        gc->JitterMultiplier = Math.Clamp(fsrJmGame * Math.Clamp(fsrJitterK, 1f, 8f), 0.05f, 15f);
    }

    private long gameUpAt;
    private uint gameUpType = 99u, gameUpScale;
    internal (uint Type, uint Scale) GameUpscaling()
    {
        var now = Environment.TickCount64;
        if (now - gameUpAt < 1000 && gameUpAt != 0) return (gameUpType, gameUpScale);
        gameUpAt = now;
        gameUpType = 99u; gameUpScale = 0u;
        try
        {
            var gs = GameSettings;
            if (gs != null)
            {
                if (gs.TryGet(Dalamud.Game.Config.SystemConfigOption.GraphicsRezoUpscaleType, out uint u)) gameUpType = u;
                if (gs.TryGet(Dalamud.Game.Config.SystemConfigOption.GraphicsRezoScale, out uint sc)) gameUpScale = sc;
            }
        }
        catch {   }
        return (gameUpType, gameUpScale);
    }
    internal void SetGameRenderScale(uint percent)
    {
        try
        {
            GameSettings?.Set(Dalamud.Game.Config.SystemConfigOption.GraphicsRezoScale, Math.Clamp(percent, 50u, 100u));
            gameUpAt = 0;
            Log.Information($"Lightwarden: FSR: the game's 3D resolution scale set to {percent} %.");
        }
        catch (Exception e) { Log.Warning(e, "Lightwarden: FSR: the game's 3D resolution scale couldn't be set"); }
    }

    /// <summary>What the add-on last saw the game's scene drawn at, in words (the Upscaling page and the capture's notes).</summary>
    internal static string SceneSizeText(Plugin p)
    {
        if (p.AddonMinorNow < SceneSizeAddonMinor) return "needs the ReShade add-on 1.131 (this one is older: the scene's size isn't measured)";
        var st = p.bridge?.SceneSeen ?? 0u;
        if (st == 0) return "the add-on hasn't seen the game draw a scene yet";
        uint h = st & 0x1FFFu, w = (st >> 13) & 0x1FFFu;
        if (w == 0 || h == 0)
            return "the add-on saw the game's scene draws but could not take a size from them ("
                + ((st & (1u << 29)) == 0 ? "in fact it saw no draw with five targets at all" : (st & (1u << 30)) != 0 ? "their viewport doesn't start at the buffers' corner"
                   : (st & (1u << 31)) != 0 ? "their size was not one it accepts" : "no reason noted")
                + $"; status 0x{st:X}): " + Plugin.ReportThisLine;
        var smaller = (st & (1u << 26)) != 0;
        var on = (st & (1u << 27)) != 0;
        var used = (st & (1u << 28)) != 0;
        if (!smaller) return $"the game draws the scene at {w} x {h}, the whole of its buffers (DLAA, or no upscaling): nothing to follow";
        return $"the game draws the scene at {w} x {h}, smaller than its buffers (an upscaler makes the picture from it); "
            + (!on ? "Lightwarden's passes take the buffers' size (the switch is off)"
               : used ? "followed by the passes listed" : "the switch is on, but no pass that follows ran last frame");
    }

    private uint playScene;
    private void NotePlayScene()
    {
        var st = bridge?.SceneSeen ?? 0u;
        if (state == "Gameplay" && st != 0u) playScene = (st & (1u << 26)) != 0u ? st & 0x3FFFFFFu : 0u;
    }
    /// <summary>What GPose does to the render size, while it does ("" nothing to say).</summary>
    internal string GposeSizeNote()
    {
        if (state != "GPose" || playScene == 0u || AddonMinorNow < SceneSizeAddonMinor) return "";
        var st = bridge?.SceneSeen ?? 0u;
        uint h = st & 0x1FFFu, w = (st >> 13) & 0x1FFFu, ph = playScene & 0x1FFFu, pw = (playScene >> 13) & 0x1FFFu;
        if ((st & (1u << 26)) != 0u || w == 0u || h == 0u || pw == 0u || ph == 0u) return "";
        var more = w * (float)h / (pw * (float)ph);
        return more < 1.05f || picStep != PicStep.None ? "" : $"In GPose the game draws at full size: {w} x {h} now, {pw} x {ph} while you play. That is "
            + more.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " times the pixels, so fewer frames a second. \"GPose keeps your render size\" "
            + "(Tools > Upscaling) changes that.";
    }

    internal static string LongerHistoryText(Plugin p)
    {
        if (p.AddonMinorNow < 238) return "needs the ReShade add-on 1.138";
        var c = p.config;
        if (!c.LongerHistory) return "off: the GI and the AO keep their history as long as at full size";
        var st = p.bridge?.SceneSeen ?? 0u;
        uint h = st & 0x1FFFu, w = (st >> 13) & 0x1FFFu;
        if (w == 0 || h == 0 || (st & (1u << 26)) == 0) return "nothing to do now: the game draws its scene at full size";
        if ((st & (1u << 27)) == 0) return "nothing done now: it needs \"Follow the game's render size\" on";
        var ds = ImGui.GetIO().DisplaySize;
        var area = ds.X > 0f && ds.Y > 0f ? (w * (float)h) / (ds.X * ds.Y) : 1f;
        if (!(area > 0f) || !(area < 1f)) return "nothing to do now: the scene is not smaller than the game's window";
        var k = 1f + (MathF.Min(1f / area, 4f) - 1f) * Math.Clamp(c.LongerHistoryStrength, 0f, 1f);
        return "history kept about " + k.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " times as long now (GI: at most "
            + MathF.Round(24f * k).ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " frames; AO: " + MathF.Round(12f * k).ToString("0", System.Globalization.CultureInfo.InvariantCulture) + ")";
    }

    internal const int SizeHeldAt = 67;
    internal bool SizeHeld => config.Enabled && (rtMaster && rtWorld && RtCanBe || rtMade) && !config.FsrOn && !SizePicked && NvidiaNetworks && gameOnDlss && AddonMinorNow >= CountedFrom;
    private bool gameOnDlss = true;
    private bool SizePicked => config.DlssControls && config.DlssSize is >= 33 and <= 100;
    /// <summary>The render size asked of the add-on.</summary>
    private int SizeAsked => SizePicked ? config.DlssSize : SizeHeld ? SizeHeldAt : 0;
    /// <summary>What to say of the render size where path tracing or frame generation is switched on ("" nothing).</summary>
    internal string SizeHeldText()
    {
        if (!SizeHeld) return "";
        return "Render size: held at Quality (67 %)" + (atmos.TryReadCamera(out var rd) && (rd.DlssStatus & 1u) == 0u ? " from the next game start on" : "")
            + ". The game's own keeps changing, and path tracing and frame generation would start over each time. To pick another one: "
            + (config.DlssControls ? "\"Render size\"" : "\"Upscaler\" to NVIDIA DLSS, then \"Render size\"") + " (Simple page).";
    }
    /// <summary>... and with AMD FSR, whose size is the game's own to set.</summary>
    internal string SizeMovesText() => gameSizeMoves && config.Enabled && (rtMaster && rtWorld && RtCanBe || rtMade)
        ? "The game's dynamic resolution is on, and path tracing and frame generation start over each time it changes the render size. Untick \"Enable dynamic resolution\" in the "
          + "game's Graphics Settings." : "";
    private bool gameSizeMoves;

    private static readonly string[] UpscalerNames = { "The game's own", "NVIDIA DLSS", "AMD FSR" };

    private static bool DrawUpscaling(Plugin p, Configuration c)
    {
        var changed = false;
        BridgeWindow.DrawGetAll(p, false);
        Help("The game draws a smaller picture and the upscaler makes the full one from it. Pick the upscaler here, and the same one "
            + "in the game (System Configuration > Graphics Settings > Graphics Upscaling).");
        var up = c.FsrOn ? 2 : c.DlssControls ? 1 : 0;
        ImGui.SetNextItemWidth(220f);
        if (Ui.Combo("Upscaler##ups", ref up, UpscalerNames, UpscalerNames.Length))
        {
            c.DlssControls = up == 1;
            if (up == 1) p.DlssAgain();
            if (up == 2) p.FsrPicked();
            c.FsrOn = up == 2;
            if (up != 0) c.FollowSceneSize = true;
            changed = true;
        }
        if (ImGui.IsItemHovered())
            Ui.Tip("NVIDIA DLSS: its model and render size (RTX cards). AMD FSR: AMD's newer FSR in place of the game's (any card). "
                + "The game's own: left alone.");
        var need = GameUpscalerNote(p, c, up);
        if (need.Length > 0) NoteText(need);
        BridgeWindow.DrawSizeNote(p);
        if (up == 1) changed |= DrawDlssControls(p, c);
        else if (up == 2) { if (FsrFromAmd(c)) BridgeWindow.DrawExtra(p, ExtraSet.Fsr, "ups"); changed |= DrawFsrControls(p, c); }
        changed |= Ui.Checkbox("GPose keeps your render size##gposesize", ref c.GposeKeepSize);
        if (ImGui.IsItemHovered()) Ui.Tip("GPose goes on at the render size you play at, with its upscaler. \"Take picture\" and \"Export EXR\" (Camera page) go to full size by themselves; "
            + "a screenshot by any other program gets what the screen shows.\nCost: none; without it GPose draws every pixel, and is as much slower.");
        BridgeWindow.DrawMadeFrames(p);
        ImGui.Separator();
        ImGui.BeginDisabled(p.AddonMinorNow < SceneSizeAddonMinor);
        changed |= Ui.Checkbox("Follow the game's render size##upscaling", ref c.FollowSceneSize);
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            Ui.Tip("Lightwarden's passes work at the size the game renders at, so they line up with the picture. Keep it on with any "
                + "upscaler below 100 %.\nCost: none (less at a smaller size).");
        ImGui.TextWrapped("Now: " + SceneSizeText(p) + ".");
        ImGui.BeginDisabled(p.AddonMinorNow < 236);
        changed |= Ui.Checkbox("Steady small lights in the distance##upscaling", ref c.SteadyLights);
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            Ui.Tip("Stops tiny far lamps blinking under upscaling. A lamp's light may trail while turning.\nCost: one full-screen pass "
                + "and about 120 MB.");
        if (c.SteadyLights)
        {
            ImGui.SetNextItemWidth(220f);
            changed |= Ui.SliderFloat("Strength##steadylights", ref c.SteadyLightsStrength, 0f, 1f, "%.2f");
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                Ui.Tip("How much of the blinking is taken out.\nCost: none.");
            ImGui.SetNextItemWidth(220f);
            changed |= Ui.SliderFloat("From how far (m)##steadylights", ref c.SteadyLightsFrom, 5f, 200f, "%.0f");
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                Ui.Tip("Nothing nearer is touched, so sparkle and glints near you keep their twinkle.\nCost: none.");
        }
        ImGui.EndDisabled();
        ImGui.BeginDisabled(p.AddonMinorNow < 238);
        changed |= Ui.Checkbox("Longer GI and AO history at a smaller size##upscaling", ref c.LongerHistory);
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            Ui.Tip("Below 100 %, the GI and AO average over more frames to hide the extra noise. They react to light changes more "
                + "slowly.\nCost: none.");
        if (c.LongerHistory)
        {
            ImGui.SetNextItemWidth(220f);
            changed |= Ui.SliderFloat("Strength##longerhistory", ref c.LongerHistoryStrength, 0f, 1f, "%.2f");
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                Ui.Tip("How much longer.\nCost: none.");
            ImGui.TextWrapped("Now: " + LongerHistoryText(p) + ".");
        }
        ImGui.EndDisabled();
        changed |= DrawDepthNoJitter(p, c);
        return changed;
    }

    private static long fsrNotSeenSince, fsrStillSince;
    private static string GameUpscalerNote(Plugin p, Configuration c, int up)
    {
        if (up == 0) return "";
        var (type, scale) = p.GameUpscaling();
        if (type == 99u) return "";
        if (up == 1 && type != 1u)
            return "Set the game's Graphics Upscaling to NVIDIA DLSS too (System Configuration > Graphics Settings).";
        if (up == 1) return "";
        if (up != 2) return "";
        if (type != 0u)
            return "Set the game's Graphics Upscaling to AMD FSR too, with Anti-aliasing at TSCMAA + Camera Jitter "
                + "(System Configuration > Graphics Settings).";
        var fs = p.atmos.TryReadCamera(out var rd) ? rd.FsrStatus : 0u;
        var now = Environment.TickCount64;
        if ((fs & (1u << 16)) == 0u || p.state != "Gameplay" || (rd.FsrReach >> 20) == 0u || (rd.FsrReach & 0xFFFu) > 20u) fsrStillSince = 0;
        else if (fsrStillSince == 0) fsrStillSince = now;
        else if (now - fsrStillSince > 6000)
            return "The game doesn't move its camera by parts of a pixel, and without that FSR can neither smooth edges nor add detail. Set Anti-aliasing to TSCMAA + Camera "
                + "Jitter (System Configuration > Graphics Settings).";
        if ((fs & 16u) == 0u || (fs & (3u << 16)) != 0u || p.state is not ("Gameplay" or "Cutscene" or "GPose")) { fsrNotSeenSince = 0; return ""; }
        if (fsrNotSeenSince == 0) fsrNotSeenSince = now;
        return now - fsrNotSeenSince < 3000 ? ""
            : scale >= 100u ? "The game turns its own FSR off at 100 % 3D resolution, so Lightwarden's FSR has nothing to replace. Pick a "
                + "render size below 100 % (Native AA is 99 %)."
            : "The game's own FSR isn't running. Set Anti-aliasing to TSCMAA + Camera Jitter (System Configuration > Graphics Settings).";
    }

    private static readonly string[] FsrSizeNames = { "Native AA (99 %)", "Quality (67 %)", "Balanced (59 %)", "Performance (50 %)" };
    private static readonly uint[] FsrSizeValues = { 99u, 67u, 59u, 50u };
    private static float fsrMsShown = -1f;

    private static readonly string[] FsrKindNames =
    {
        "FSR 3.1 (built in)", "FSR 4 (RX 6000 and newer)",
    };
    private static readonly int[] FsrKinds = [1, 0, 2];
    private static bool DrawFsrControls(Plugin p, Configuration c)
    {
        var changed = false;
        if (p.AddonMinorNow < FsrAddon)
        {
            ImGui.TextDisabled($"Needs the ReShade add-on 1.208.0 (this one is {AddonVer(p.AddonMinorNow)}).");
            return false;
        }
        if (Card.Amd)
        {
            var kind = Math.Clamp(Array.IndexOf(FsrKinds, c.FsrKind), 0, FsrKindNames.Length - 1);
            ImGui.SetNextItemWidth(220f);
            if (Ui.Combo("FSR version##fsr", ref kind, FsrKindNames, FsrKindNames.Length)) { c.FsrKind = FsrKinds[kind]; c.FsrFell = false; p.FsrPicked(); p.SaveConfigNow(); changed = true; }
            if (ImGui.IsItemHovered())
                Ui.Tip("FSR 3.1 is built in and runs on every card. FSR 4 uses AMD's own files and starts right away. "
                    + "If the game closes on it, the next start is back on FSR 3.1.\nCost: FSR 4 costs more than 3.1.");
        }
        var (_, scale) = p.GameUpscaling();
        var at = Array.IndexOf(FsrSizeValues, scale);
        var preview = scale == 0u ? "Unknown" : at >= 0 ? FsrSizeNames[at] : $"Custom ({scale} %)";
        ImGui.SetNextItemWidth(220f);
        if (Ui.BeginCombo("Render size##fsr", preview))
        {
            for (var i = 0; i < FsrSizeValues.Length; i++)
                if (ImGui.Selectable(FsrSizeNames[i] + "##fsrsize", i == at)) p.SetGameRenderScale(FsrSizeValues[i]);
            ImGui.EndCombo();
        }
        if (ImGui.IsItemHovered())
            Ui.Tip("The size the game renders at; FSR makes the full picture from it. This is the game's own 3D Resolution Scaling. "
                + "At 100 % the game turns FSR off, so Native AA is 99 %.\nCost: smaller is faster and softer.");
        if (p.GposeSizeNote() is { Length: > 0 } gpose) NoteText(gpose);
        ImGui.SetNextItemWidth(220f);
        changed |= Ui.SliderFloat("Sharpness##fsr", ref c.FsrSharpness, 0f, 1f, "%.2f");
        if (ImGui.IsItemHovered()) Ui.Tip("FSR's own sharpening. 0 is none.\nCost: none you'd see.");
        ImGui.TextWrapped("Now: " + FsrText(p) + ".");
        return changed;
    }

    /// <summary>Lightwarden's FSR in words, from the add-on's status (camera 764), with its GPU time.</summary>
    internal static string FsrText(Plugin p)
    {
        if (!p.atmos.TryReadCamera(out var rd)) return "the add-on isn't answering yet";
        var fs = rd.FsrStatus;
        if ((fs & (1u << 18)) != 0) return "a frame failed, so the game's own FSR runs (ReShade.log says why, under \"FSR:\")";
        var ver = (fs >> 8) & 0xFFu;
        if (ver == 1u) return "the game's own. FSR 3.1 is left alone: the game closed while it was being set up. To try it again, pick \"The game's own\" above, then \"AMD FSR\"";
        var own = ver == 31u && ((fs & (32u | 64u | 128u)) != 0 || (fs & 2u) == 0);
        var why = !FsrFromAmd(p.config) ? p.config.FsrFell ? ". FSR 4 closed the game or broke down as it started, so FSR 3.1 is back. To try it again, pick it under Tools > Upscaling, \"FSR version\"" : ""
            : (fs & 128u) != 0 ? ". AMD's own files are left alone: the game closed, or they broke down, while they were being set up"
            : (fs & 64u) != 0 ? ". AMD's newest needs AMD's files (the button above)"
            : (fs & 32u) != 0 ? ". AMD's own files couldn't start (ReShade.log says why, under \"FSR\")" : "";
        var name = ver != 0 ? $"FSR {ver / 10}.{ver % 10}" + (own ? " (built in)" : "") : "FSR";
        if ((fs & (1u << 16)) == 0) { fsrMsShown = -1f; return ((fs & 16u) != 0 ? name + " ready, waiting for the game's AMD FSR" : "starting") + why; }
        var ms = ((fs >> 21) & 0x7FFu) / 100f;
        fsrMsShown = fsrMsShown < 0f ? ms : fsrMsShown + (ms - fsrMsShown) * 0.05f;
        return name + " running, " + fsrMsShown.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
            + " ms a frame (the game's TSCMAA and FSR 1 are skipped in its place)" + why;
    }
    private static readonly string[] DlssPresetNames =
    {
        "The game's own", "K: first transformer model (DLSS's usual pick)", "J: first transformer model, a little sharper",
        "M: second transformer model", "L: second transformer model, the heaviest",
    };
    private static readonly int[] DlssPresetValues = { 0, 11, 10, 13, 12 };
    private static readonly string[] DlssSizeNames =
    {
        "The game's own", "DLAA (100 %)", "Ultra Quality (77 %)", "Quality (67 %)", "Balanced (58 %)", "Performance (50 %)",
        "Ultra Performance (33 %)", "Custom",
    };
    private static readonly int[] DlssSizeValues = { 0, 100, 77, 67, 58, 50, 33 };

    /// <summary>The camera region's word for the add-on.</summary>
    internal void DlssAgain()
    {
        if (atmos.TryReadCamera(out var rd) && (rd.HdrBbStatus & (1u << 26)) != 0u) dlssAgainUntil = Environment.TickCount64 + 700;
    }
    private long dlssAgainUntil;

    /// <summary>Held: no size is picked and it has to stand still (SizeHeld).</summary>
    internal static uint DlssCtlWord(Configuration c, uint addonMinor, bool needed = false, bool held = false)
    {
        if (addonMinor < DlssCtlAddonMinor) return 0u;
        var still = held ? (uint)SizeHeldAt << 16 : 0u;
        if (!c.DlssControls) return needed || held ? 1u | still | (c.DlssOnLight ? 1u << 24 : 0u) | (c.LightAfter ? 1u << 25 : 0u) : 0u;
        var preset = c.DlssPreset is >= 0 and <= 31 ? (uint)c.DlssPreset : 0u;
        var size = c.DlssSize is >= 33 and <= 100 ? (uint)c.DlssSize << 16 : still;
        return 1u | (preset << 8) | size | (c.DlssOnLight ? 1u << 24 : 0u) | (c.LightAfter ? 1u << 25 : 0u);
    }

    /// <summary>(Dec 15) DLSS on the scene's light in words.</summary>
    internal static string DlssOnLightText(Plugin p)
    {
        if (!p.atmos.TryReadCamera(out var rd)) return "the add-on isn't answering yet";
        return ((rd.DlssStatus >> 6) & 3u) switch
        {
            1u => "on: DLSS works on the light, Lightwarden's tonemap comes after it",
            2u => "waiting. It needs DLAA, the DLSS controls in since the game started, and Lightwarden's tonemap on (ReShade.log says which)",
            3u => "stopped after a failure (ReShade.log says why). Untick and tick it to try again",
            _ => "waiting for Lightwarden's tonemap to draw (or the add-on is older than this test)",
        };
    }

    private static bool DrawDlssControls(Plugin p, Configuration c)
    {
        var changed = false;
        if (p.AddonMinorNow < DlssCtlAddonMinor)
        {
            ImGui.TextDisabled($"Needs the ReShade add-on 1.163 (this one is {AddonVer(p.AddonMinorNow)}).");
            return false;
        }
        if (c.DlssControls)
        {
            var pi = Math.Max(0, Array.IndexOf(DlssPresetValues, c.DlssPreset));
            ImGui.SetNextItemWidth(360f);
            if (Ui.Combo("Model##dlssctl", ref pi, DlssPresetNames, DlssPresetNames.Length)) { c.DlssPreset = DlssPresetValues[pi]; changed = true; }
            if (ImGui.IsItemHovered())
                Ui.Tip("Which DLSS model makes the picture. K is DLSS's usual pick. M and L are newer: sharper and steadier, for RTX 40 "
                    + "cards and up. Changes about two seconds after you pick (a short hitch).\nCost: M and L take more GPU time (L the most).");
            var customAt = DlssSizeValues.Length;
            var si = c.DlssSizeCustom ? customAt : Math.Max(0, Array.IndexOf(DlssSizeValues, c.DlssSize));
            ImGui.SetNextItemWidth(220f);
            if (Ui.Combo("Render size##dlssctl", ref si, DlssSizeNames, DlssSizeNames.Length))
            {
                c.DlssSizeCustom = si == customAt;
                if (si < customAt) c.DlssSize = DlssSizeValues[si];
                else if (c.DlssSize < 33 || c.DlssSize > 100) c.DlssSize = 75;
                changed = true;
            }
            if (ImGui.IsItemHovered())
                Ui.Tip("The size the game renders at; DLSS makes the full picture from it. Counts from the next game start, or about a "
                    + "second after picking with the box below ticked.\nCost: smaller is faster and softer.");
            if (p.GposeSizeNote() is { Length: > 0 } gpose) NoteText(gpose);
            if (c.DlssSizeCustom)
            {
                var v = Math.Clamp(c.DlssSize, 33, 100);
                ImGui.SetNextItemWidth(220f);
                if (Ui.SliderInt("Percent##dlssctl", ref v, 33, 100, "%d %%")) { c.DlssSize = Math.Clamp(v, 33, 100); changed = true; }
                if (ImGui.IsItemHovered())
                    Ui.Tip("Percent of the picture's width and height. 100 is DLAA, 67 Quality, 50 Performance, 33 Ultra Performance.\n"
                        + "Cost: as the render size above.");
            }
            changed |= Ui.Checkbox("Change the render size while playing##dlssctl", ref c.DlssSizeLive);
            if (ImGui.IsItemHovered())
                Ui.Tip("A new render size takes effect about a second after you pick it, with a short hitch.\nCost: none while nothing "
                    + "changes.");
        }
        if (!PublicBuild || c.DlssJitterMatch)
        {
        changed |= Ui.Checkbox("Jitter matched to what DLSS is told (test)##dlssctl", ref c.DlssJitterMatch);
        if (ImGui.IsItemHovered())
            Ui.Tip("Test: makes the camera's jitter match what DLSS is told below 100 %. Look for a sharper, steadier picture, or "
                + "shimmer.\nCost: none.");
        ImGui.TextWrapped("Jitter now: " + p.DlssJitterText() + ".");
        }
        if (c.DlssControls)
        {
            changed |= Ui.Checkbox("DLSS on the scene's light##dlssctl", ref c.DlssOnLight);
            if (ImGui.IsItemHovered())
                Ui.Tip("DLSS works on the scene's light, and Lightwarden's tonemap comes after it instead of before, at any render size: steadier bright edges and lamps. "
                    + "It needs Lightwarden's tonemap on. The game's colour filter is left out while it's on.\nCost: about the GPU time of DLSS "
                    + "now, more GPU memory, and a short hitch when ticked.");
            if (c.DlssOnLight) ImGui.TextWrapped("DLSS on the light: " + DlssOnLightText(p) + ".");
            changed |= Ui.Checkbox("The effects on the light after it##dlssctl", ref c.LightAfter);
            if (ImGui.IsItemHovered())
                Ui.Tip("Depth of field, motion blur and the glows are drawn on the light once DLSS or ray reconstruction has made the picture, "
                    + "before the tonemap. A lamp keeps its whole brightness in its bokeh, its trail and its glow. It works with the box above, or "
                    + "with ray reconstruction (the Path tracing page).\nCost: the glows at the screen's size, not the render's; the rest as before.");
            if (c.LightAfter && !c.DlssOnLight && !(p.rtRr && p.RtWantsWorld))
                ImGui.TextDisabled("(waiting for \"DLSS on the scene's light\" or Ray Reconstruction)");
        }
        ImGui.TextWrapped("Now: " + DlssControlsText(p) + ".");
        if (c.DlssControls && p.atmos.TryReadCamera(out var rd2) && (rd2.DlssStatus & 1u) != 0)
        {
            var st2 = rd2.DlssStatus;
            var sizeNow = (st2 & 8u) != 0 ? (int)((st2 >> 24) & 0xFFu) : 0;
            var presetNow = (st2 & 4u) != 0 ? (int)((st2 >> 8) & 0xFFu) : 0;
            if (p.SizeAsked != sizeNow)
                NoteText(c.DlssSizeLive || p.SizeHeld
                    ? "The render size you picked isn't in force yet. It changes about a second after you pick it"
                      + (p.DlssSizeLiveNote.Length > 0 ? " (" + p.DlssSizeLiveNote + ")" : "") + "; if this line stays, " + (PublicBuild ? "see dalamud.log." : "send dalamud.log.")
                    : "The render size you picked isn't in force yet: the game reads it once, at its start. Restart the game, or tick "
                      + "\"Change the render size while playing\".");
            else if (c.DlssPreset != presetNow && rd2.DlssOut != 0)
                NoteText(p.AddonMinorNow >= DlssLiveAddonMinor
                    ? "The model you picked isn't in force yet. It changes while you play, about two seconds after you pick it; if this line stays, "
                      + (PublicBuild ? "see ReShade.log." : "send ReShade.log.")
                    : "The model you picked isn't in force yet: it is given when the game sets DLSS up. Log out to the title screen and back in, "
                      + "or restart the game.");
        }
        return changed;
    }

    /// <summary>The DLSS controls' state in words, from the add-on's status words (camera region 740-752 and the probe's bits).</summary>
    internal static string DlssControlsText(Plugin p)
    {
        if (p.AddonMinorNow < DlssCtlAddonMinor) return "needs the ReShade add-on 1.163";
        var c = p.config;
        if (!p.atmos.TryReadCamera(out var rd)) return c.DlssControls ? "the add-on isn't answering yet" : "off";
        var bb = rd.HdrBbStatus;
        var st = rd.DlssStatus;
        bool tripped = (bb & (1u << 26)) != 0, cantWrite = (bb & (1u << 30)) != 0, noImport = (bb & (1u << 31)) != 0, wrappedAny = (bb & (1u << 28)) != 0;
        bool installed = (st & 1u) != 0, sizeHook = (st & 2u) != 0, presetSet = (st & 4u) != 0, sizeGiven = (st & 8u) != 0, asked = (st & 16u) != 0;
        bool inFile = (st & 32u) != 0;
        if (cantWrite) return "Lightwarden-dlss-probe.txt (in " + LwData.Shown + ", or next to the game) couldn't be written: the controls can't be switched";
        if (!installed)
        {
            if (!c.DlssControls) return "off";
            if (noImport) return "not installed: the game's exe has no import of GetProcAddress (" + Plugin.ReportThis + ")";
            if (tripped) return "held off: two starts in a row with it never reached their first frames. Set Upscaler to the game's own and back to NVIDIA DLSS to try again";
            return inFile ? "asked for: on from the next game start" : "asked for: being written for the next game start";
        }
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        var s = "on for this start";
        if (!c.DlssControls) return s + ", but the Upscaler isn't NVIDIA DLSS now: nothing is changed from now on, and the next start is without it";
        if (!wrappedAny) return s + "; the game hasn't called DLSS yet (is NVIDIA DLSS picked in the game's graphics settings?)";
        if (rd.DlssDll != 0) s += $"; DLSS {rd.DlssDll >> 20}.{(rd.DlssDll >> 12) & 0xFFu}.{rd.DlssDll & 0xFFFu}";
        uint ow = rd.DlssOut & 0xFFFFu, oh = rd.DlssOut >> 16, rw = rd.DlssRender & 0xFFFFu, rh = rd.DlssRender >> 16;
        if (ow != 0 && oh != 0 && rw != 0 && rh != 0)
            s += $"; rendering {rw} x {rh} for a {ow} x {oh} picture (" + (100f * rw / ow).ToString("0", inv) + " %)";
        else if (ow == 0) s += "; the game hasn't set DLSS up yet";
        var preset = (st >> 8) & 0xFFu;
        if (presetSet && preset is >= 1 and <= 26) s += $"; model preset {(char)('A' + preset - 1)} asked for";
        else if (c.DlssPreset != 0) s += "; the model picked counts from the next time the game sets DLSS up (its next start for certain)";
        else s += "; the game's own model hints";
        if (p.SizeAsked != 0)
        {
            if (sizeGiven) s += $"; render size given: {(st >> 24) & 0xFFu} %"
                + (((st >> 24) & 0xFFu) != (uint)p.SizeAsked ? " (the new size counts from the game's next question)" : "");
            else if (asked) s += "; the game asked for a size and got DLSS's own (yours counts from its next question)";
            else if (!sizeHook) s += "; the size question couldn't be reached (" + Plugin.ReportThisLine + ")";
            else s += "; the game hasn't asked DLSS for a size: it asks only with its own \"Enable dynamic resolution\" on, and renders "
                + "at full size (DLAA) without";
            if (p.SizeAsked < 100 && p.state == "Not logged in") s += "; the title and character screens are always at full size";
        }
        return s;
    }

    private static bool DrawDepthNoJitter(Plugin p, Configuration c)
    {
        var changed = false;
        Ui.Heading("Depth for ReShade's effects at a smaller render size");
        var old = p.AddonMinorNow < DepthNoJitterAddonMinor;
        ImGui.BeginDisabled(old);
        changed |= Ui.Checkbox("Depth without the camera's jitter##upscaling", ref c.DepthNoJitter);
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            Ui.Tip("Takes the camera's sub-pixel shake out of the depth ReShade's effects read, so the depth of field's edge holds "
                + "still. Below 100 % only; needs \"Follow the game's render size\".\nCost: next to none.");
        if (c.DepthNoJitter)
        {
            ImGui.SetNextItemWidth(220f);
            changed |= Ui.SliderFloat("How much##depthnojitter", ref c.DepthNoJitterAmount, -1.5f, 1.5f, "%.2f");
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                Ui.Tip("1: all of the shift is taken out (the right amount). 0: none. Below 0 it is put in the other way round, which "
                    + "should look worse: only there to check the direction is right.\nCost: none.");
            c.DepthNoJitterAmount = float.IsFinite(c.DepthNoJitterAmount) ? Math.Clamp(c.DepthNoJitterAmount, -1.5f, 1.5f) : 1f;
            var oldFollow = p.AddonMinorNow < DepthFollowAddonMinor;
            ImGui.BeginDisabled(oldFollow);
            changed |= Ui.Checkbox("Depth edges follow the picture##upscaling", ref c.DepthFollowPicture);
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                Ui.Tip("Steadies depth edges below 100 %: where near and far meet, each pixel takes the depth whose colour it matches, "
                    + "so the depth of field's edge stops flickering.\nCost: small.");
            if (c.DepthFollowPicture)
            {
                ImGui.SetNextItemWidth(220f);
                changed |= Ui.SliderFloat("Least difference##depthfollow", ref c.DepthFollowMargin, 0.02f, 0.5f, "%.2f");
                if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                    Ui.Tip("How much nearer in colour a pixel must be to one side before the picture decides. Lower: it decides more "
                        + "often, and may pick wrongly where the two sides look alike. Higher: more edges stay as before.\nCost: none.");
                c.DepthFollowMargin = float.IsFinite(c.DepthFollowMargin) ? Math.Clamp(c.DepthFollowMargin, 0.02f, 0.5f) : 0.15f;
            }
            ImGui.EndDisabled();
            if (oldFollow && !old) ImGui.TextDisabled($"Needs the ReShade add-on 1.173 (this one is {AddonVer(p.AddonMinorNow)}).");
            var cmp = p.depthNoJitterCompare;
            if (CompareBox("Compare (left half as before)##depthnojitter", ref cmp)) p.depthNoJitterCompare = cmp;
        }
        ImGui.EndDisabled();
        if (old) ImGui.TextDisabled($"Needs the ReShade add-on 1.172 (this one is {AddonVer(p.AddonMinorNow)}).");
        ImGui.Separator();
        return changed;
    }
}
