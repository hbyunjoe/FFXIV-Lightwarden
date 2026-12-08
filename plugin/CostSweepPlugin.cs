using System.Globalization;
using Dalamud.Bindings.ImGui;

namespace Lightwarden;

// (plugin 1.51, the optimisation round's step 1) "Measure what each option costs here" (Diagnostics): the plugin's side of the
// cost sweep (CostSweep.cs: the logic; CostSweepOptions.cs: the list). He stands somewhere steady and presses the button; each
// frame update feeds the sweep the frame time (the plugin's own clock between two frame updates), the camera and the zone; the
// sweep changes the settings object directly (the frame update publishes it to the add-on as for any change) and puts every
// field back. While it runs, SaveConfigNow writes nothing (the change is saved after it ends, with his settings back), the
// window's controls are greyed out (a banner above them has Stop), and a command, a change of a setting, the zone, a cutscene,
// GPose, a loading screen or unloading stops it. No add-on change: nothing is gated on the add-on's version.
public sealed partial class Plugin
{
    private CostSweep? sweep;
    private long sweepLastTs;              // Stopwatch ticks at the last frame update
    private bool sweepAsked;               // the button was pressed: started at the next frame update
    internal bool SweepParts;              // the window's "every part too" box (not a saved setting)
    internal string SweepStatus = "";      // the last start's or end's words
    internal string SweepFile = "";        // the file the last sweep wrote
    internal SweepResult? SweepLast;       // the last result, for the window's table
    private string sweepHisJson = "";      // his settings as text when it started (the file's last section; the end's check)
    private DateTime sweepStarted;
    private uint sweepZone;
    private float sweepGpuLoad = float.NaN;

    internal bool SweepRunning => sweep?.Running == true;
    internal string SweepProgress => sweep?.Progress ?? "";

    internal void AskSweep()
    {
        if (SweepRunning) return;
        sweepAsked = true;
        SweepStatus = "Starting...";
    }

    /// <summary>Stops the sweep (if one runs) and puts every setting back.</summary>
    internal void StopSweep(string reason)
    {
        if (!SweepRunning) return;
        sweep!.Cancel(reason);
        SweepEnded();
    }

    // the rows to try: the main switches, or every part too (the window's box)
    private List<SweepRow> SweepRowsNow()
    {
        var rows = SweepOptions.Rows(config);
        return SweepParts ? rows : rows.Where(r => !r.Part).ToList();
    }

    internal int SweepPlanCount() => CostSweep.PlanOf(SweepRowsNow()).Count + (config.Enabled ? 1 : 0);

    // the frame update, right after the camera is read
    private void SweepFrame()
    {
        var now = System.Diagnostics.Stopwatch.GetTimestamp();
        var ms = sweepLastTs == 0 ? 0.0 : (now - sweepLastTs) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        sweepLastTs = now;
        if (sweepAsked)
        {
            sweepAsked = false;
            StartSweep();
            return;
        }
        if (!SweepRunning) return;
        try { sweep!.Tick(ms); }
        catch (Exception ex)
        {
            Log.Error(ex, "Lightwarden: the cost sweep failed; every setting put back.");
            try { sweep!.Cancel("it failed: " + ex.Message); } catch { }
        }
        if (!SweepRunning) SweepEnded();
    }

    private SweepView SweepViewNow() => new(haveSnapshot && current.HasLens, current.CameraOrigin, current.CameraLookAt, current.FoV,
        (uint)Client.TerritoryType, state == "Gameplay", state, SweepStopper());

    // ---- (1.51.1) the game's own frame-rate limits (his report of Nov 12, 15:14: "limit frame rate when afk" was on, and a sweep
    // runs longer than the away timer). Read only: the two game settings through Dalamud's IGameConfig, the away mark from the
    // player's online status, the focus from Windows. Any of them unreadable: no stop from it (the baseline check in CostSweep
    // still catches a frame time that jumped).
    [Dalamud.IoC.PluginService] internal static Dalamud.Plugin.Services.IGameConfig GameSettings { get; private set; } = null!;
    private const uint OnlineStatusAway = 17;   // the OnlineStatus sheet's "Away from Keyboard"

    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint hWnd, out uint processId);

    /// <summary>The game limits the frame rate while the player is marked away from keyboard (its System Configuration).</summary>
    internal static bool SweepGameLimitsAway()
    {
        try { return GameSettings != null && GameSettings.TryGet(Dalamud.Game.Config.SystemConfigOption.FPSDownAFK, out uint v) && v != 0; }
        catch { return false; }
    }

    /// <summary>The game limits the frame rate while its window isn't the active one (its System Configuration).</summary>
    internal static bool SweepGameLimitsInactive()
    {
        try { return GameSettings != null && GameSettings.TryGet(Dalamud.Game.Config.SystemConfigOption.FPSInActive, out uint v) && v != 0; }
        catch { return false; }
    }

    private static bool SweepPlayerAway()
    {
        try { return Objects[0] is Dalamud.Game.ClientState.Objects.SubKinds.IPlayerCharacter pc && pc.OnlineStatus.RowId == OnlineStatusAway; }
        catch { return false; }
    }

    private static bool SweepGameInFront()
    {
        try
        {
            var w = GetForegroundWindow();
            if (w == 0) return true;   // (no foreground window just now: not counted as lost)
            GetWindowThreadProcessId(w, out var pid);
            return pid == (uint)Environment.ProcessId;
        }
        catch { return true; }
    }

    private static string? SweepStopper()
    {
        if (SweepGameLimitsAway() && SweepPlayerAway())
            return "you were marked away from keyboard, and the game limits the frame rate then (System Configuration, Display Settings): "
                + "turn that limit off for a sweep";
        if (SweepGameLimitsInactive() && !SweepGameInFront())
            return "the game's window lost the focus, and the game limits the frame rate then (System Configuration, Display Settings): "
                + "keep the game in front, or turn that limit off for a sweep";
        return null;
    }

    // the add-on's own numbers (Diagnostics' GPU time per feature, CPU time and the frame), when they are on and fresh
    private SweepReading? SweepRead()
    {
        var b = bridge;
        if (b == null || b.AddonStatus == 0) return null;
        var r = new SweepReading();
        if (config.GpuMeter && b.AddonMinor >= 61 && (b.ProfStatus & 2u) != 0)
        {
            r.GpuTotal = b.ProfTotal;
            r.Gpu = new double[GpuMeterNames.Length];
            for (var i = 0; i < r.Gpu.Length; i++) r.Gpu[i] = b.ProfMs(i);
        }
        if (config.CpuMeter && b.AddonMinor >= 70)
        {
            var st = b.CpuStatus;
            if ((st & 64u) != 0) r.CpuMs = b.CpuMs;
            if ((st & 4u) != 0) r.GpuLoad = b.GpuLoad;
        }
        return r;
    }

    private string SweepSettingsJson()
    {
        var options = new System.Text.Json.JsonSerializerOptions
        {
            IncludeFields = true,
            WriteIndented = true,
            NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals,
        };
        lock (settingsLock) return System.Text.Json.JsonSerializer.Serialize(config, options);
    }

    private void StartSweep()
    {
        try
        {
            sweep = new CostSweep(config, SweepViewNow, SweepRead, a => { lock (settingsLock) a(); });
            sweepHisJson = SweepSettingsJson();
            sweepStarted = DateTime.Now;
            sweepZone = (uint)Client.TerritoryType;
            var b = bridge;
            sweepGpuLoad = b != null && config.CpuMeter && b.AddonMinor >= 70 && (b.CpuStatus & 4u) != 0 ? b.GpuLoad : float.NaN;
            if (!sweep.Start(SweepRowsNow(), SweepOptions.Master(config), out var why)) { SweepStatus = "Not started: " + why; sweep = null; return; }
            SweepStatus = "";
            SweepFile = "";
            Log.Information($"Lightwarden: cost sweep started ({sweep.Steps} tests, zone {sweepZone}).");
        }
        catch (Exception ex)
        {
            SweepStatus = "Not started: " + ex.Message;
            Log.Error(ex, "Lightwarden: the cost sweep couldn't start.");
            sweep = null;
        }
    }

    // after it finished or stopped: the check that his settings are back, the file, the window's words
    private void SweepEnded()
    {
        var res = sweep?.Result;
        if (res == null) return;
        SweepLast = res;
        var after = SweepSettingsJson();
        var same = after == sweepHisJson;
        if (res.Kept.Count > 0) MarkConfigChanged();   // someone else's change, kept: saved as usual (it was held back)
        SweepStatus = (res.Complete ? "Finished." : "Stopped: " + res.Reason + ".")
            + (same ? " Every setting is as before." : res.Kept.Count > 0 ? " Every setting is as before but " + string.Join(", ", res.Kept) + " (changed during it)."
                : " Your settings differ from before: see the file.");
        if (!same && res.Kept.Count == 0) Log.Error("Lightwarden: after the cost sweep the settings differ from before: " + string.Join(", ", sweep!.DifferencesFromHis()));
        // (1.207.2) in Lightwarden's data folder's reports (LwData.Reports: %LOCALAPPDATA%\Lightwarden\reports), no longer the game
        // folder's Lightwarden-captures (a game folder in Program Files can refuse new files without admin); there when that fails
        var name = string.Format(CultureInfo.InvariantCulture, "Lightwarden-sweep-{0:yyyyMMdd-HHmmss}-zone{1}.txt", sweepStarted, sweepZone);
        var text = SweepFileText(res, same, after);
        // ((review) both refused: the data folder's reason first, the game folder's after it)
        Exception? failed = null, failedToo = null;
        string? written = null;
        foreach (var root in new[] { LwData.Reports, Path.Combine(GameDir.Folder, "Lightwarden-captures") }.Distinct())
        {
            try
            {
                Directory.CreateDirectory(root);
                var path = Path.Combine(root, name);
                File.WriteAllText(path, text);
                written = path;
                break;
            }
            catch (Exception ex) { if (failed == null) failed = ex; else failedToo = ex; }
        }
        if (written != null) SweepFile = written;
        else if (failed != null)
        {
            SweepStatus += " The file couldn't be written: " + failed.Message + (failedToo != null ? " (and next to the game: " + failedToo.Message + ")" : "");
            Log.Error(failed, "Lightwarden: the cost sweep's file couldn't be written.");
        }
        Log.Information("Lightwarden: cost sweep " + SweepStatus);
    }

    private string SweepFileText(SweepResult res, bool same, string after)
    {
        var inv = CultureInfo.InvariantCulture;
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("Lightwarden: Measure what each option costs here (a cost sweep).");
        sb.AppendLine("Started: " + sweepStarted.ToString("yyyy-MM-dd HH:mm:ss zzz", inv) + $"; zone (territory) {sweepZone}");
        sb.AppendLine($"Plugin {typeof(Plugin).Assembly.GetName().Version}; the ReShade add-on {(AddonMinorNow > 0 ? AddonVer(AddonMinorNow) : "not detected")}");
        sb.AppendLine("Camera at the start: " + (haveSnapshot ? string.Format(inv, "({0:0.###}, {1:0.###}, {2:0.###}) looking at ({3:0.###}, {4:0.###}, {5:0.###}), "
            + "vertical FoV {6:0.#} deg", current.CameraOrigin.X, current.CameraOrigin.Y, current.CameraOrigin.Z, current.CameraLookAt.X, current.CameraLookAt.Y,
            current.CameraLookAt.Z, current.FoV * 180f / MathF.PI) : "not read"));
        sb.AppendLine("GPU load at the start: " + (float.IsNaN(sweepGpuLoad) ? "not read (CPU time and the frame: Measure off, or no add-on)" : sweepGpuLoad.ToString("0", inv) + " % (3D engine)"));
        // (1.51.1) what can make the frame time something other than the options' cost
        if (!float.IsNaN(sweepGpuLoad) && sweepGpuLoad < 85f)
            sb.AppendLine("NOTE: the card wasn't the limit here at the start (under 85 %): a frame-rate limit or the processor sets the frame time, "
                + "so an option's GPU cost shows up smaller than it is, or not at all.");
        sb.AppendLine("The game's own limits (System Configuration): while away from keyboard " + (SweepGameLimitsAway() ? "ON" : "off")
            + ", while its window is inactive " + (SweepGameLimitsInactive() ? "ON" : "off") + " (a sweep stops if one of them comes into force).");
        sb.AppendLine($"Rows: {(SweepParts ? "every part too" : "the main switches only")}. Timing: each window waits for the frame time to settle (at least "
            + $"{sweep!.Timing.SettleFloorMs / 1000.0:0.0} s, at most {sweep.Timing.SettleCeilMs / 1000.0:0} s), then takes the median of {sweep.Timing.MeasureMs / 1000.0:0.0} s.");
        sb.AppendLine("Frame time: the plugin's own clock between two frame updates (the whole frame: the game's passes, Lightwarden's and ReShade's).");
        sb.AppendLine("Settings after the sweep: " + (same ? "the same as before it, field for field (checked)." : "NOT the same as before; the last section is them now."));
        sb.AppendLine();
        sb.Append(CostSweep.Text(res, GpuMeterNames));
        sb.AppendLine();
        sb.AppendLine("== Left out of the sweep on purpose ==");
        foreach (var (name, why) in SweepOptions.LeftOut) sb.AppendLine($"{name}: {why}");
        sb.AppendLine();
        sb.AppendLine("== Settings when it started (pluginConfigs\\Lightwarden.json) ==");
        sb.AppendLine(sweepHisJson);
        if (!same)
        {
            sb.AppendLine();
            sb.AppendLine("== Settings after it ==");
            sb.AppendLine(after);
        }
        return sb.ToString();
    }

    private sealed partial class BridgeWindow
    {
        // above the tabs while a sweep runs: what it is doing, and Stop (the tabs below are greyed out)
        private static void DrawSweepBanner(Plugin p)
        {
            ImGui.PushTextWrapPos(0f);
            ImGui.TextColored(new System.Numerics.Vector4(1f, 0.8f, 0.3f, 1f), "Measuring what each option costs here: stand still and leave the camera alone.");
            ImGui.TextUnformatted(p.SweepProgress);
            ImGui.PopTextWrapPos();
            if (ImGui.Button("Stop and put everything back##sweepstop")) p.StopSweep("you pressed Stop");
            ImGui.SameLine();
            ImGui.TextDisabled("(your settings are not saved while it runs; they all come back when it ends)");
            ImGui.Separator();
        }

        // Diagnostics: the button, what it does, the result
        private static void DrawCostSweep(Plugin p)
        {
            ImGui.TextUnformatted("Measure what each option costs here");
            var running = p.SweepRunning;
            ImGui.BeginDisabled(running);
            if (ImGui.Button((running ? "Measuring..." : "Measure what each option costs here") + "###sweepgo")) p.AskSweep();
            ImGui.SameLine();
            ImGui.Checkbox("Every part too (longer)##sweepparts", ref p.SweepParts);
            ImGui.EndDisabled();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                Ui.Tip("Off: each feature's main switch, the parts found large (the lamps' character maps, older gear's metal, the bounce, the "
                    + "world cache, ...), the cheaper settings and the two rows at the end. On: every part of every feature as well.");
            if (!running && (SweepGameLimitsAway() || SweepGameLimitsInactive()))
            {
                // (1.51.1) the game's own frame-rate limits would be measured as costs: said before he starts
                ImGui.PushTextWrapPos(0f);
                if (SweepGameLimitsAway())
                    ImGui.TextColored(new System.Numerics.Vector4(1f, 0.75f, 0.3f, 1f), "The game limits the frame rate while you're marked away from "
                        + "keyboard (System Configuration, Display Settings), and a sweep runs longer than the away timer: turn that off first. "
                        + "A sweep stops when it comes into force.");
                if (SweepGameLimitsInactive())
                    ImGui.TextColored(new System.Numerics.Vector4(1f, 0.75f, 0.3f, 1f), "The game limits the frame rate while its window isn't the "
                        + "active one: keep the game in front during a sweep, or turn that off. A sweep stops when it comes into force.");
                ImGui.PopTextWrapPos();
            }
            if (!running)
            {
                var n = p.SweepPlanCount();
                var t = CostSweep.EstimateSeconds(n, new SweepTiming());
                ImGui.PushTextWrapPos(0f);
                ImGui.TextDisabled($"Turns each option you have on off in turn ({n} tests here, at least {t / 60.0:0.0} minutes; longer where things "
                    + "rebuild), with your settings measured before and after each, then puts every setting back and saves a table to "
                    + LwData.Shown + "\\reports. Stand somewhere the scene is steady (a crowd walking about is noise: the noise column shows it), leave "
                    + "the camera alone, keep the game in focus (its frame limit in the background would count as a cost) and keep this window as it is. Moving the camera, a cutscene, the zone or any setting changing stops "
                    + "it; your settings are never saved while it runs.");
                ImGui.PopTextWrapPos();
            }
            if (p.SweepStatus.Length > 0) { ImGui.PushTextWrapPos(0f); ImGui.TextUnformatted(p.SweepStatus); ImGui.PopTextWrapPos(); }
            if (p.SweepFile.Length > 0)
            {
                if (ImGui.SmallButton("Copy the file's path##sweepfile")) ImGui.SetClipboardText(p.SweepFile);
                ImGui.SameLine();
                ImGui.TextDisabled(Path.GetFileName(p.SweepFile));
            }
            var r = p.SweepLast;
            if (r != null && !running) DrawSweepTables(r);
            ImGui.Separator();
        }

        private static void DrawSweepTables(SweepResult r)
        {
            var inv = CultureInfo.InvariantCulture;
            if (!double.IsNaN(r.BaselineMs))
                ImGui.TextUnformatted(string.Format(inv, "As you have it: {0:0.00} ms a frame ({1:0.0} fps); noise {2:0.00} ms", r.BaselineMs, 1000.0 / r.BaselineMs,
                    double.IsNaN(r.TypicalNoise) ? 0 : r.TypicalNoise));
            void Table(string id, string title, List<SweepRowResult> rows)
            {
                if (rows.Count == 0) return;
                if (!ImGui.CollapsingHeader(title + "##" + id, ImGuiTreeNodeFlags.DefaultOpen)) return;
                if (!ImGui.BeginTable("##" + id, 4, ImGuiTableFlags.SizingFixedFit | ImGuiTableFlags.RowBg)) return;
                ImGui.TableSetupColumn("Option");
                ImGui.TableSetupColumn("ms a frame");
                ImGui.TableSetupColumn("share");
                ImGui.TableSetupColumn("noise");
                ImGui.TableHeadersRow();
                foreach (var x in rows)
                {
                    ImGui.TableNextRow();
                    ImGui.TableNextColumn();
                    ImGui.TextUnformatted(x.Row.Name + (x.How == "off" ? "" : " [" + x.How + "]"));
                    if (ImGui.IsItemHovered()) Ui.Tip($"{x.Row.Tab} tab. Before {Ms(x.Before)}, with it {x.How} {Ms(x.Test)}, after {Ms(x.After)} ms a "
                        + $"frame; settled after {x.SettleMs / 1000.0:0.0} s.");
                    ImGui.TableNextColumn();
                    var cost = CostSweep.CostText(x);
                    if (!x.Settled || x.TooSmall) ImGui.TextDisabled(cost); else ImGui.TextUnformatted(cost);
                    ImGui.TableNextColumn();
                    ImGui.TextUnformatted(CostSweep.ShareText(x, r.BaselineMs));
                    ImGui.TableNextColumn();
                    ImGui.TextDisabled(Ms(x.Noise));
                }
                ImGui.EndTable();
            }
            Table("sweepopts", "What each option costs here (largest first)", CostSweep.Sorted(r, false));
            Table("sweepcheap", "Cheaper settings: what each saves here", CostSweep.Sorted(r, true));
            Table("sweepends", "Everything listed off, and Lightwarden off (the ceiling)", r.Rows.Where(x => x.Row.AllOff
                || x.Row.Master).ToList());
        }

        private static string Ms(double v) => double.IsNaN(v) ? "-" : v.ToString("0.00", CultureInfo.InvariantCulture);
    }
}
