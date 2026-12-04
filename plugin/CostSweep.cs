using System.Globalization;
using System.Numerics;
using System.Reflection;
using System.Text;

namespace Lightwarden;

// (plugin 1.51, the optimisation round's step 1) "Measure what each option costs here" (Diagnostics): the cost sweep's logic.
// Nothing here touches Dalamud, ImGui or the game: the plugin feeds it a frame time a frame, the camera's pose and the zone, and
// the add-on's own readings; the options are rows of callbacks that change the settings object (CostSweepOptions.cs). The
// order is a baseline (everything as he has it), then each row: the row's change, then a baseline again, so every test has a
// baseline on both sides and the baselines between tests are shared. Each window waits for the frame time to settle, then takes
// the median frame time over a fixed time. Every setting goes back through FieldState: the settings object's fields as they
// were at the start, written back after each test, at the end, on a cancel and on unload. tests/sweep151 runs it against a
// made-up frame-time model.

/// <summary>One thing the sweep tries: a name in his words (the option's label), its tab, whether to try it, and the change.</summary>
public sealed class SweepRow
{
    public SweepRow(string name, string tab, Func<bool> applies, Action change, Func<string>? how = null, bool cheaper = false, bool part = false)
    {
        Name = name; Tab = tab; Applies = applies; Change = change; How = how ?? (() => "off"); Cheaper = cheaper; Part = part;
    }
    /// <summary>A part of a feature (tried only while the feature is on); "main switches only" leaves the parts out.</summary>
    public bool Part { get; }
    public string Name { get; }
    public string Tab { get; }
    /// <summary>Whether to try it, read with his settings: on now (and, for a part, its feature on too).</summary>
    public Func<bool> Applies { get; }
    /// <summary>Turns it off (or, in the cheaper table, sets the cheaper value). Putting it back is FieldState's: every field
    /// as it was.</summary>
    public Action Change { get; }
    /// <summary>What the change is, in words ("off", "16384 -> 8192"), read with his settings when the sweep starts.</summary>
    public Func<string> How { get; }
    /// <summary>A row of the second table (cheaper settings of an option with a size or a count).</summary>
    public bool Cheaper { get; }
    internal bool AllOff, Master;   // the two rows of their own (CostSweep.Start adds them)
}

/// <summary>Where the camera is and what state the game is in, each frame.</summary>
// (1.51.1) Stopper: a reason the frame time can't be trusted any more (the game limits the frame rate: away from keyboard, or its
// window lost focus, with the game's own limit for that on); null: none
public readonly record struct SweepView(bool Known, Vector3 Pos, Vector3 LookAt, float FovRad, uint Zone, bool Playing, string State,
    string? Stopper = null);

/// <summary>The add-on's own numbers at the end of a window (a second opinion; NaN where it has none).</summary>
public sealed class SweepReading
{
    public double GpuTotal = double.NaN;   // Lightwarden's GPU time a frame (its timestamps, ~1 s average)
    public double[] Gpu = Array.Empty<double>();   // per feature (GpuMeterNames' order; NaN or < 0: off)
    public double CpuMs = double.NaN;      // time in Lightwarden's handlers a frame
    public double GpuLoad = double.NaN;    // the GPU's 3D load (%)
}

/// <summary>The timings and limits; the defaults are the plugin's.</summary>
public sealed class SweepTiming
{
    public double BlockMs = 200;        // the settling check's blocks: a median each
    public int SettleBlocks = 3;        // settled when this many blocks in a row agree ...
    public double SettleRel = 0.015;    // ... within this share of the frame time
    public double SettleAbsMs = 0.15;   // ... or this many ms, or three times the medians' own spread from the noise: the largest
    public double SettleNoiseK = 3;
    public double SettleFloorMs = 800;  // never measured sooner than this after a change
    public double SettleCeilMs = 15000; // never settled by then: reported as such
    public double MeasureMs = 1000;     // the measured window (its median)
    public double BaselineWaitMs = 6000; // a baseline that disagrees with the ones before it is measured again until then
    public double BaselineJump = 0.35;  // (1.51.1) a baseline this far (a share) from the first one: the sweep stops (a frame-rate
                                        // limit came on, or the weather or the scene changed: what follows wouldn't be costs)
    public int MeasureMinFrames = 10;   // ... and at least this many frames
    public float MoveMetres = 0.3f;     // the camera may move this far ...
    public float TurnDegrees = 2f;      // ... turn this far ...
    public float FovDegrees = 0.5f;     // ... and zoom this far before the sweep stops
    public int BlindFrames = 60;        // frames in a row the camera can't be read before the sweep stops
}

/// <summary>A settings object's fields, taken and written back by reflection (every instance field, public or not, so an
/// auto-property's backing field too). Values are compared by value for value types and strings, by reference for the rest:
/// the sweep never changes a collection (the per-zone and per-light data), so those are left as they are.</summary>
public sealed class FieldState
{
    private readonly FieldInfo[] fields;
    private readonly object?[] values;

    private FieldState(FieldInfo[] f, object?[] v) { fields = f; values = v; }

    public static FieldInfo[] FieldsOf(Type t)
    {
        var list = new List<FieldInfo>();
        for (var ty = t; ty != null && ty != typeof(object); ty = ty.BaseType)
            foreach (var f in ty.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                if (!f.IsInitOnly && !f.IsLiteral) list.Add(f);
        return list.ToArray();
    }

    public static FieldState Take(object o, FieldInfo[] f)
    {
        var v = new object?[f.Length];
        for (var i = 0; i < f.Length; i++) v[i] = f[i].GetValue(o);
        return new FieldState(f, v);
    }

    public static bool Same(object? a, object? b)
    {
        if (a is null || b is null) return a is null && b is null;
        if (a is string || a.GetType().IsValueType) return a.Equals(b);
        return ReferenceEquals(a, b);
    }

    /// <summary>The first field whose value differs from this state's (null: none).</summary>
    public string? FirstDifference(object o)
    {
        for (var i = 0; i < fields.Length; i++)
            if (!Same(fields[i].GetValue(o), values[i])) return fields[i].Name;
        return null;
    }

    /// <summary>Every field whose value differs from this state's.</summary>
    public List<string> Differences(object o)
    {
        var d = new List<string>();
        for (var i = 0; i < fields.Length; i++)
            if (!Same(fields[i].GetValue(o), values[i])) d.Add(fields[i].Name);
        return d;
    }

    /// <summary>
    /// Puts this state (his settings) back, except where a field no longer has the value the sweep left in it (<paramref
    /// name="expected"/>): someone else changed that one during the sweep (he, a command, the plugin's own code), so it is kept,
    /// and this state takes it over (later restores keep it too). Returns the kept fields' names.
    /// </summary>
    public List<string> RestoreInto(object o, FieldState expected)
    {
        var kept = new List<string>();
        for (var i = 0; i < fields.Length; i++)
        {
            var cur = fields[i].GetValue(o);
            if (!Same(cur, expected.values[i])) { kept.Add(fields[i].Name); values[i] = cur; continue; }
            if (!Same(cur, values[i])) fields[i].SetValue(o, values[i]);
        }
        return kept;
    }
}

/// <summary>One window: a baseline or a test, how long it took to settle, its median frame time.</summary>
public sealed class SweepWindow
{
    public int Row = -1;            // -1: a baseline
    public bool Settled;
    public double SettleMs;         // from the change to the start of measuring (or to the ceiling)
    public double Median = double.NaN;
    public int Frames;
    public bool Done;               // finished (measured, or given up at the ceiling)
    public int Remeasured;          // measured windows thrown away because they weren't flat
    public double Se = double.NaN;  // the median's standard error, from the frames' own spread
    public SweepReading? Reading;
}

/// <summary>A row's result.</summary>
public sealed class SweepRowResult
{
    public SweepRow Row = null!;
    public string How = "";
    public bool Settled;            // the test window settled
    public bool BaselinesSettled;   // both baselines beside it settled
    public double Before = double.NaN, Test = double.NaN, After = double.NaN;   // medians (ms a frame)
    public double Cost = double.NaN;    // the baselines' mean minus the test: what the option costs (ms a frame)
    public double Noise = double.NaN;   // the baselines' disagreement
    public bool TooSmall;           // |cost| within the noise (see Threshold)
    public double Threshold = double.NaN;
    public double CostSe = double.NaN;  // the cost's standard error from the three windows' own spread
    public double SettleMs;
    public SweepReading? ReadBefore, ReadTest, ReadAfter;
}

public sealed class SweepResult
{
    public bool Complete;           // ran to the end (else stopped: Reason)
    public string Reason = "";
    public double BaselineMs = double.NaN;   // the baselines' median
    public int Baselines;
    public double TypicalNoise = double.NaN; // the rows' noises' median
    public double Seconds;
    public List<SweepRowResult> Rows = new();
    public List<string> Kept = new();        // settings someone else changed during the sweep (kept as changed)
    public List<string> Skipped = new();     // rows not tried, and why
}

public sealed class CostSweep
{
    public enum Phase { Idle, Settling, Measuring, Done, Stopped }

    private readonly object settings;
    private readonly Func<SweepView> view;
    private readonly Func<SweepReading?> read;
    private readonly Action<Action> guarded;   // runs a change of the settings (the plugin: under its settings lock)
    public SweepTiming Timing { get; }

    private FieldInfo[] fields = Array.Empty<FieldInfo>();
    private FieldState? his;        // his settings (with anything someone else changed during the sweep taken over)
    private FieldState? expected;   // the settings as the sweep last left them
    private readonly List<SweepRow> plan = new();
    private readonly List<string> hows = new();
    private readonly List<SweepWindow> windows = new();
    private readonly List<string> kept = new();
    private readonly List<string> skipped = new();
    private int step;               // the window now: even a baseline, odd the test of plan[(step - 1) / 2]
    private double clock, windowStart, measureStart, lastBlockEnd;
    private readonly List<double> block = new(), blockMedians = new(), measured = new();
    private readonly List<List<double>> blockFrames = new();
    private SweepView start;
    private int blind;
    private double nextCheck;

    public CostSweep(object settings, Func<SweepView> view, Func<SweepReading?> read, Action<Action>? guarded = null, SweepTiming? timing = null)
    {
        this.settings = settings; this.view = view; this.read = read;
        this.guarded = guarded ?? (a => a());
        Timing = timing ?? new SweepTiming();
    }

    public Phase State { get; private set; } = Phase.Idle;
    public bool Running => State is Phase.Settling or Phase.Measuring;
    /// <summary>The plugin saves its settings only while this is true: never while a sweep has an option changed.</summary>
    public bool SaveAllowed => !Running;
    public SweepResult? Result { get; private set; }
    public int Steps => plan.Count;
    /// <summary>1-based: which row is being tried (0 during the first baseline).</summary>
    public int RowNow => step / 2 + (step % 2);
    public string Progress
    {
        get
        {
            if (!Running) return "";
            var what = step % 2 == 1 ? plan[(step - 1) / 2].Name + " (" + hows[(step - 1) / 2] + ")" : "as you have it (the baseline)";
            var n = step % 2 == 1 ? (step + 1) / 2 : step / 2;
            var phase = State == Phase.Settling ? "waiting for it to settle" : "measuring";
            return n == 0 ? $"Baseline: {phase}" : $"{n} of {plan.Count}: {what}, {phase}";
        }
    }
    /// <summary>A rough length, from the timings: each window's floor and measure.</summary>
    public static double EstimateSeconds(int rows, SweepTiming t) => (2 * rows + 1) * (t.SettleFloorMs + t.MeasureMs) / 1000.0;

    /// <summary>The rows that would be tried with his settings now (the two rows of their own added at the end).</summary>
    public static List<SweepRow> PlanOf(IReadOnlyList<SweepRow> rows, List<string>? skipped = null)
    {
        var p = new List<SweepRow>();
        foreach (var r in rows)
        {
            bool on;
            try { on = r.Applies(); } catch (Exception ex) { on = false; skipped?.Add($"{r.Name}: couldn't read it ({ex.Message})"); }
            if (on) p.Add(r);
        }
        var opts = p.Where(r => !r.Cheaper).ToList();
        if (opts.Count > 0)
            p.Add(new SweepRow("Every listed option off at once", "(all)", () => true, () => { foreach (var r in opts) r.Change(); },
                () => $"the {opts.Count} options above off") { AllOff = true });
        return p;
    }

    /// <summary>Starts a sweep: his settings taken, the plan made from his settings. <paramref name="master"/> turns
    /// Lightwarden off entirely (the last row).</summary>
    public bool Start(IReadOnlyList<SweepRow> rows, SweepRow? master, out string why)
    {
        why = "";
        if (Running) { why = "A sweep is already running."; return false; }
        var v = view();
        if (!v.Playing) { why = $"Only in normal play (now: {v.State})."; return false; }
        if (!v.Known) { why = "The camera can't be read right now."; return false; }
        skipped.Clear();
        kept.Clear();
        plan.Clear();
        plan.AddRange(PlanOf(rows, skipped));
        if (master != null) { master.Master = true; plan.Add(master); }
        if (plan.Count == 0) { why = "Nothing to try: every option is off."; return false; }
        hows.Clear();
        foreach (var r in plan)
        {
            try { hows.Add(r.How()); } catch { hows.Add("?"); }
        }
        fields = FieldState.FieldsOf(settings.GetType());
        his = FieldState.Take(settings, fields);
        expected = his;
        windows.Clear();
        start = v;
        blind = 0;
        clock = 0;
        Result = null;
        step = 0;
        BeginWindow();
        return true;
    }

    private void BeginWindow()
    {
        windows.Add(new SweepWindow { Row = step % 2 == 1 ? (step - 1) / 2 : -1 });
        windowStart = clock;
        lastBlockEnd = clock;
        nextCheck = clock + Timing.BlockMs;
        block.Clear(); blockMedians.Clear(); blockFrames.Clear(); measured.Clear();
        State = Phase.Settling;
    }

    /// <summary>One frame: its time in ms (the plugin's own clock between two frame updates).</summary>
    public void Tick(double frameMs)
    {
        if (!Running) return;
        if (!(frameMs > 0) || double.IsInfinity(frameMs)) return;
        clock += frameMs;
        if (!CheckView()) return;
        // someone else changed a setting (he, a command, the plugin's own code): stop, and keep his change
        if (clock >= nextCheck)
        {
            nextCheck = clock + Timing.BlockMs;
            var d = expected!.FirstDifference(settings);
            if (d != null) { Stop($"a setting changed during the sweep ({d})"); return; }
        }
        var w = windows[^1];
        if (State == Phase.Settling)
        {
            block.Add(frameMs);
            if (clock - lastBlockEnd >= Timing.BlockMs && block.Count >= 2)
            {
                blockMedians.Add(Median(block));
                blockFrames.Add(new List<double>(block));
                block.Clear();
                lastBlockEnd = clock;
            }
            var waited = clock - windowStart;
            if (waited >= Timing.SettleFloorMs && blockMedians.Count >= Timing.SettleBlocks)
            {
                var last = blockMedians.Skip(blockMedians.Count - Timing.SettleBlocks).ToList();
                var frames = blockFrames.Skip(blockFrames.Count - Timing.SettleBlocks).SelectMany(b => b).ToList();
                var spread = last.Max() - last.Min();
                if (spread <= Tolerance(frames, Timing.SettleBlocks))
                {
                    w.Settled = true; w.SettleMs = waited;
                    State = Phase.Measuring; measureStart = clock; measured.Clear();
                    return;
                }
            }
            if (waited >= Timing.SettleCeilMs)
            {
                // never settled: not measured, not guessed; the sweep goes on
                w.Settled = false; w.SettleMs = waited;
                w.Reading = SafeRead();
                w.Done = true;
                NextWindow();
            }
            return;
        }
        measured.Add(frameMs);
        if (clock - measureStart >= Timing.MeasureMs && measured.Count >= Timing.MeasureMinFrames)
        {
            // the window itself must be flat too: its thirds' medians within the settling tolerance. A rebuild that held the
            // frame time steady for a while and then dropped (a bake, a shader build) is caught here: back to waiting.
            var third = measured.Count / 3;
            var m1 = Median(measured.GetRange(0, third)); var m2 = Median(measured.GetRange(third, third));
            var m3 = Median(measured.GetRange(2 * third, measured.Count - 2 * third));
            var all = Median(measured);
            if (Math.Max(m1, Math.Max(m2, m3)) - Math.Min(m1, Math.Min(m2, m3)) > Tolerance(measured, 3))
            {
                if (clock - windowStart >= Timing.SettleCeilMs)
                {
                    w.Settled = false; w.SettleMs = clock - windowStart;
                    w.Reading = SafeRead();
                    w.Done = true;
                    NextWindow();
                    return;
                }
                w.Remeasured++;
                State = Phase.Settling;
                block.Clear(); blockMedians.Clear(); blockFrames.Clear(); measured.Clear();
                lastBlockEnd = clock;
                return;
            }
            // a baseline must also agree with the baselines before it: everything is as he has it again, so a frame time
            // still above them is most likely a rebuild that holds steady for a while (turning the option back on). Waited
            // for up to BaselineWaitMs; then taken as it is (the noise column shows the disagreement).
            if (w.Row < 0 && clock - windowStart < Timing.BaselineWaitMs)
            {
                var earlier = windows.Where(x => x != w && x.Row < 0 && x.Done && x.Settled).Select(x => x.Median).ToList();
                if (earlier.Count > 0 && Math.Abs(all - Median(earlier)) > Tolerance(measured, 1))
                {
                    w.Remeasured++;
                    State = Phase.Settling;
                    block.Clear(); blockMedians.Clear(); blockFrames.Clear(); measured.Clear();
                    lastBlockEnd = clock;
                    return;
                }
            }
            // (1.51.1) a baseline far from the sweep's first one, after that wait: something other than the options changed (the game's
            // frame-rate limit while away from keyboard or in the background, the weather, the scene). Stopped; the rows before it
            // stand (the test just before it is dropped with it: a row needs both its baselines)
            if (w.Row < 0 && windows.Count > 0 && windows[0] != w && windows[0].Done && windows[0].Settled && windows[0].Median > 0 &&
                Math.Abs(all - windows[0].Median) > Timing.BaselineJump * windows[0].Median)
            {
                Stop(string.Format(CultureInfo.InvariantCulture, "the frame time with your own settings went from {0:0.0} to {1:0.0} ms: a frame-rate limit "
                    + "came on (away from keyboard, or the game in the background), or the weather or the scene changed", windows[0].Median, all));
                return;
            }
            w.Median = all;
            w.Se = MedianSe(measured, 1);
            w.Frames = measured.Count;
            w.Reading = SafeRead();
            w.Done = true;
            NextWindow();
        }
    }

    private SweepReading? SafeRead()
    {
        try { return read(); } catch { return null; }
    }

    private bool CheckView()
    {
        SweepView v;
        try { v = view(); } catch (Exception ex) { Stop("the camera couldn't be read (" + ex.Message + ")"); return false; }
        if (!v.Playing) { Stop($"the game left normal play ({v.State})"); return false; }
        if (v.Stopper != null) { Stop(v.Stopper); return false; }   // (1.51.1)
        if (v.Zone != start.Zone) { Stop("the zone changed"); return false; }
        if (!v.Known)
        {
            if (++blind > Timing.BlindFrames) { Stop("the camera couldn't be read"); return false; }
            return true;
        }
        blind = 0;
        var moved = Vector3.Distance(v.Pos, start.Pos);
        var d0 = start.LookAt - start.Pos; var d1 = v.LookAt - v.Pos;
        var turn = 0f;
        if (d0.LengthSquared() > 1e-8f && d1.LengthSquared() > 1e-8f)
            turn = MathF.Acos(Math.Clamp(Vector3.Dot(Vector3.Normalize(d0), Vector3.Normalize(d1)), -1f, 1f)) * 180f / MathF.PI;
        var zoom = MathF.Abs(v.FovRad - start.FovRad) * 180f / MathF.PI;
        if (!float.IsFinite(moved) || moved > Timing.MoveMetres || turn > Timing.TurnDegrees || zoom > Timing.FovDegrees)
        {
            Stop(string.Format(CultureInfo.InvariantCulture, "the camera moved ({0:0.00} m, turned {1:0.0} deg, zoom {2:0.0} deg)", moved, turn, zoom));
            return false;
        }
        return true;
    }

    private void NextWindow()
    {
        step++;
        if (step > 2 * plan.Count) { Finish(); return; }
        if (step % 2 == 1)
        {
            // the test: this row's change (his settings are in place: the last window was a baseline)
            var r = plan[(step - 1) / 2];
            try { guarded(r.Change); }
            catch (Exception ex) { Stop($"changing \"{r.Name}\" failed ({ex.Message})"); return; }
        }
        else
        {
            // a baseline: everything back as he has it
            guarded(() => kept.AddRange(his!.RestoreInto(settings, expected!)));
        }
        expected = FieldState.Take(settings, fields);
        BeginWindow();
    }

    /// <summary>Stops the sweep and puts every setting back (he pressed Stop, changed a setting, the zone changed, a cutscene
    /// started, the plugin unloads). Safe to call at any time.</summary>
    public void Cancel(string reason) => Stop(reason);

    private void Stop(string reason)
    {
        if (!Running) return;
        guarded(() => kept.AddRange(his!.RestoreInto(settings, expected!)));
        expected = his;
        State = Phase.Stopped;
        Result = Build(false, reason);
    }

    private void Finish()
    {
        // the last window was a baseline: his settings are already in place; this keeps the rule in one place
        guarded(() => kept.AddRange(his!.RestoreInto(settings, expected!)));
        expected = his;
        State = Phase.Done;
        Result = Build(true, "");
    }

    /// <summary>The settings fields that differ from his (after a sweep: none, unless someone else changed one during it).</summary>
    public List<string> DifferencesFromHis() => his == null ? new List<string>() : his.Differences(settings);

    private SweepResult Build(bool complete, string reason)
    {
        var res = new SweepResult { Complete = complete, Reason = reason, Seconds = clock / 1000.0 };
        res.Kept.AddRange(kept.Distinct());
        res.Skipped.AddRange(skipped);
        var bases = new List<double>();
        for (var i = 0; i < windows.Count; i += 2)
            if (windows[i].Done && windows[i].Settled && !double.IsNaN(windows[i].Median)) bases.Add(windows[i].Median);
        res.BaselineMs = bases.Count > 0 ? Median(bases) : double.NaN;
        res.Baselines = bases.Count;
        // a test window k = 2r + 1 has baselines k - 1 and k + 1; a row needs all three finished (a stopped sweep's last isn't)
        for (var r = 0; r < plan.Count; r++)
        {
            var k = 2 * r + 1;
            if (k + 1 >= windows.Count || !windows[k - 1].Done || !windows[k].Done || !windows[k + 1].Done) break;
            var b0 = windows[k - 1]; var t = windows[k]; var b1 = windows[k + 1];
            var rr = new SweepRowResult
            {
                Row = plan[r], How = hows[r], Settled = t.Settled, BaselinesSettled = b0.Settled && b1.Settled,
                Before = b0.Median, Test = t.Median, After = b1.Median, SettleMs = t.SettleMs,
                ReadBefore = b0.Reading, ReadTest = t.Reading, ReadAfter = b1.Reading,
            };
            if (t.Settled && !double.IsNaN(b0.Median) && !double.IsNaN(b1.Median))
            {
                rr.Cost = (b0.Median + b1.Median) / 2.0 - t.Median;
                rr.Noise = Math.Abs(b0.Median - b1.Median);
                rr.CostSe = Math.Sqrt(t.Se * t.Se + (b0.Se * b0.Se + b1.Se * b1.Se) / 4.0);
            }
            else if (t.Settled)
            {
                // a baseline beside it never settled: the other one alone (no noise figure from this row)
                var b = !double.IsNaN(b0.Median) ? b0.Median : b1.Median;
                if (!double.IsNaN(b)) rr.Cost = b - t.Median;
            }
            res.Rows.Add(rr);
        }
        var noises = res.Rows.Where(x => !double.IsNaN(x.Noise)).Select(x => x.Noise).ToList();
        res.TypicalNoise = noises.Count > 0 ? Median(noises) : double.NaN;
        foreach (var x in res.Rows)
        {
            if (double.IsNaN(x.Cost)) continue;
            x.Threshold = Math.Max(Math.Max(double.IsNaN(x.Noise) ? 0 : x.Noise, double.IsNaN(res.TypicalNoise) ? 0 : 2 * res.TypicalNoise),
                double.IsNaN(x.CostSe) ? 0 : 2 * x.CostSe);
            x.TooSmall = Math.Abs(x.Cost) <= x.Threshold;
        }
        return res;
    }

    /// <summary>How far apart <paramref name="parts"/> medians of these frames may be and still count as steady: the larger of
    /// the share and the floor of the timings, and SettleNoiseK times a median's standard error from the frames' own spread
    /// (their median absolute deviation), so a scene that is noisy by nature (a crowd) still settles.</summary>
    private double Tolerance(List<double> frames, int parts)
    {
        var med = Median(frames);
        var se = MedianSe(frames, parts);
        return Math.Max(Math.Max(Timing.SettleRel * med, Timing.SettleAbsMs), Timing.SettleNoiseK * se);
    }

    /// <summary>The standard error of the median of one of <paramref name="parts"/> equal parts of these frames, from their
    /// median absolute deviation (a normal spread's sigma is 1.4826 x it; a median's error 1.2533 x sigma / sqrt(n)).</summary>
    public static double MedianSe(List<double> frames, int parts)
    {
        if (frames.Count == 0) return double.NaN;
        var med = Median(frames);
        var mad = Median(frames.Select(f => Math.Abs(f - med)).ToList());
        return 1.2533 * 1.4826 * mad / Math.Sqrt(Math.Max(1.0, frames.Count / (double)parts));
    }

    public static double Median(IReadOnlyList<double> v)
    {
        if (v.Count == 0) return double.NaN;
        var s = v.ToArray();
        Array.Sort(s);
        var m = s.Length / 2;
        return s.Length % 2 == 1 ? s[m] : (s[m - 1] + s[m]) / 2.0;
    }

    // ---- the result as text (the window's table and the file) ----

    private static string Ms(double v) => double.IsNaN(v) ? "-" : v.ToString("0.00", CultureInfo.InvariantCulture);

    /// <summary>The rows of one table, largest cost first; rows that didn't settle last.</summary>
    public static List<SweepRowResult> Sorted(SweepResult r, bool cheaper) =>
        r.Rows.Where(x => x.Row.Cheaper == cheaper && !x.Row.AllOff && !x.Row.Master)
            .OrderBy(x => double.IsNaN(x.Cost) ? 1 : 0).ThenByDescending(x => double.IsNaN(x.Cost) ? 0 : x.Cost).ToList();

    public static string CostText(SweepRowResult x)
    {
        if (!x.Settled) return "didn't settle";
        if (double.IsNaN(x.Cost)) return "-";
        return x.TooSmall ? $"{Ms(x.Cost)} (too small to tell)" : Ms(x.Cost);
    }

    public static string ShareText(SweepRowResult x, double baseline)
    {
        if (double.IsNaN(x.Cost) || !(baseline > 0)) return "-";
        return (100.0 * x.Cost / baseline).ToString("0.0", CultureInfo.InvariantCulture) + " %";
    }

    /// <summary>The tables in plain text, with the second opinion and the rows that didn't settle.</summary>
    public static string Text(SweepResult r, IReadOnlyList<string> gpuNames)
    {
        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.AppendLine(r.Complete ? $"Finished in {r.Seconds:0} s." : $"Stopped after {r.Seconds:0} s: {r.Reason}. The rows measured before it stopped are below.");
        sb.AppendLine(!double.IsNaN(r.BaselineMs)
            ? string.Format(inv, "Baseline (everything as you have it): {0:0.00} ms a frame, {1:0.0} fps (the median of {2} baselines' medians).",
                r.BaselineMs, 1000.0 / r.BaselineMs, r.Baselines)
            : "Baseline: not measured.");
        sb.AppendLine($"Noise: the two baselines beside a test disagree by {Ms(r.TypicalNoise)} ms in the middle row (the median); a cost "
            + "within the largest of its own row's noise, twice that, and twice its own standard error (from the frames' spread in its three "
            + "windows) is marked too small to tell.");
        sb.AppendLine("Cost = the mean of the baselines before and after minus the frame time with the option off. A negative cost: the "
            + "frame was faster with the option on (noise, or the option saves work elsewhere).");
        void Table(string title, List<SweepRowResult> rows)
        {
            sb.AppendLine();
            sb.AppendLine("== " + title + " ==");
            if (rows.Count == 0) { sb.AppendLine("(none tried)"); return; }
            sb.AppendLine(string.Format(inv, "{0,-62} {1,-14} {2,24} {3,8} {4,7} {5,8} {6,8} {7,8} {8,7}",
                "Option", "Tab", "ms a frame", "share", "noise", "before", "off", "after", "settle"));
            foreach (var x in rows)
                sb.AppendLine(string.Format(inv, "{0,-62} {1,-14} {2,24} {3,8} {4,7} {5,8} {6,8} {7,8} {8,6:0.0}s",
                    Cut(x.Row.Name + (x.How == "off" ? "" : " [" + x.How + "]"), 62), Cut(x.Row.Tab, 14), CostText(x), ShareText(x, r.BaselineMs),
                    Ms(x.Noise), Ms(x.Before), Ms(x.Test), Ms(x.After), x.SettleMs / 1000.0));
        }
        Table("What each option costs here (largest first)", Sorted(r, false));
        Table("Cheaper settings (what each saves here, largest first)", Sorted(r, true));
        var ends = r.Rows.Where(x => x.Row.AllOff || x.Row.Master).ToList();
        Table("Every listed option off at once, and Lightwarden off entirely (the ceiling)", ends);
        var unsettled = r.Rows.Where(x => !x.Settled || !x.BaselinesSettled).ToList();
        sb.AppendLine();
        sb.AppendLine("== Rows that didn't settle ==");
        if (unsettled.Count == 0) sb.AppendLine("(none)");
        foreach (var x in unsettled)
            sb.AppendLine(!x.Settled
                ? $"{x.Row.Name}: the frame time with it {x.How} hadn't settled after {x.SettleMs / 1000.0:0.0} s; no cost given."
                : $"{x.Row.Name}: a baseline beside it didn't settle; its cost is less sure.");
        if (r.Skipped.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("== Not tried ==");
            foreach (var s in r.Skipped) sb.AppendLine(s);
        }
        if (r.Kept.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("== Settings changed by something else during the sweep (kept as changed) ==");
            sb.AppendLine(string.Join(", ", r.Kept));
        }
        // the second opinion: the add-on's own numbers in each window
        sb.AppendLine();
        sb.AppendLine("== The add-on's own numbers (a second opinion) ==");
        sb.AppendLine("Lightwarden's GPU time (its timestamps, about a second's average) and its CPU time in the hooks a frame, read at the end of "
            + "each window: before / off / after. Then the features whose GPU time changed most with the option off (before -> off). These "
            + "leave out what an option changes in the game's own passes, and passes overlap on the GPU: the frame time above is the measure.");
        foreach (var x in r.Rows)
        {
            if (x.ReadTest == null && x.ReadBefore == null) continue;
            var line = new StringBuilder();
            line.Append(Cut(x.Row.Name, 62)).Append(": GPU ").Append(Ms(x.ReadBefore?.GpuTotal ?? double.NaN)).Append(" / ")
                .Append(Ms(x.ReadTest?.GpuTotal ?? double.NaN)).Append(" / ").Append(Ms(x.ReadAfter?.GpuTotal ?? double.NaN))
                .Append(" ms; CPU ").Append(Ms(x.ReadBefore?.CpuMs ?? double.NaN)).Append(" / ").Append(Ms(x.ReadTest?.CpuMs ?? double.NaN))
                .Append(" / ").Append(Ms(x.ReadAfter?.CpuMs ?? double.NaN)).Append(" ms");
            if (x.ReadBefore != null && x.ReadTest != null)
            {
                var diffs = new List<(string, double, double)>();
                var n = Math.Min(Math.Min(x.ReadBefore.Gpu.Length, x.ReadTest.Gpu.Length), gpuNames.Count);
                for (var i = 0; i < n; i++)
                {
                    if (gpuNames[i].Length == 0) continue;
                    var a = Clean(x.ReadBefore.Gpu[i]); var b = Clean(x.ReadTest.Gpu[i]);
                    if (Math.Abs(a - b) >= 0.05) diffs.Add((gpuNames[i], a, b));
                }
                foreach (var (name, a, b) in diffs.OrderByDescending(d => Math.Abs(d.Item2 - d.Item3)).Take(3))
                    line.Append("; ").Append(name).Append(' ').Append(Ms(a)).Append(" -> ").Append(Ms(b));
            }
            if (!double.IsNaN(x.ReadTest?.GpuLoad ?? double.NaN))
                line.Append("; GPU load ").Append((x.ReadTest!.GpuLoad).ToString("0", inv)).Append(" % off");
            sb.AppendLine(line.ToString());
        }
        return sb.ToString();
    }

    private static double Clean(double v) => double.IsNaN(v) || v < 0 ? 0 : v;
    private static string Cut(string s, int n) => s.Length <= n ? s : s.Substring(0, n - 1) + "~";
}
