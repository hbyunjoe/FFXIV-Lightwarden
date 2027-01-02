using System;
using System.Collections.Generic;

namespace Lightwarden;

internal static class ActivityQuality
{
    public const int FromPreset = 100;
    public const int None = -1, City = 0, Open = 1, Duty = 2, Pvp = 3, Cutscene = 4, GPose = 5, Count = 6;
    public static readonly string[] Names = { "Cities, inns and houses", "The open world", "Duties", "PvP", "Cutscenes", "GPose" };
    public static readonly int[] Usual = { Quality.High, Quality.High, Quality.Medium, Quality.Low, Quality.Ultra, Quality.Ultra };

    /// <summary>What the settings were before an activity's quality was put on them.</summary>
    public sealed class Home
    {
        public int Activity = None, Level;
        public Dictionary<string, int> Picked = new();
        public Dictionary<string, int> SetPicked = new();
        public Dictionary<string, double> Look = new();
        public Dictionary<string, double> Values = new();
        public Dictionary<string, double> Set = new();
        public List<string> Kept = new();
        public string Mark = "";
        public Dictionary<string, double> Rays = new(), RaysSet = new();
    }

    private static bool Near(double a, double b) => Math.Abs(a - b) <= 1e-4 * Math.Max(1.0, Math.Max(Math.Abs(a), Math.Abs(b)));

    /// <summary>The overall quality put on for an activity (or what puts on).</summary>
    public static Home Enter(int activity, int level, object cfg, IDictionary<string, int> picked, IDictionary<string, double> look, Action? put = null)
    {
        var h = new Home { Activity = activity, Level = level, Picked = new Dictionary<string, int>(picked), Look = new Dictionary<string, double>(look) };
        foreach (var r in Quality.Rows)
            foreach (var f in r.Fields)
                if (Quality.TryGet(cfg, f, out var v)) h.Values[f] = v;
        if (put != null) put(); else Quality.PickOverall(level, cfg, picked, look);
        foreach (var r in Quality.Rows)
        {
            h.SetPicked[r.Key] = picked.TryGetValue(r.Key, out var l) ? l : Quality.Ultra;
            foreach (var f in r.Fields)
                if (Quality.TryGet(cfg, f, out var v)) h.Set[f] = v;
        }
        return h;
    }

    /// <summary>The settings as they were before, with what was changed by hand since.</summary>
    public static void Leave(Home h, object cfg, IDictionary<string, int> picked, IDictionary<string, double> look)
    {
        var done = new HashSet<string>();
        void Back(string f)
        {
            done.Add(f);
            if (!h.Values.TryGetValue(f, out var was) || !Quality.TryGet(cfg, f, out var v)) return;
            if (h.Set.TryGetValue(f, out var s) && !Near(v, s)) return;
            Quality.TrySet(cfg, f, was);
        }
        foreach (var r in Quality.Rows)
        {
            var now = picked.TryGetValue(r.Key, out var l) ? l : Quality.Ultra;
            if (!h.SetPicked.TryGetValue(r.Key, out var set)) continue;
            if (now != set || h.Kept.Contains(r.Key))
            {
                foreach (var f in r.Fields) done.Add(f);
                continue;
            }
            foreach (var f in r.Fields) Back(f);
            if (h.Picked.TryGetValue(r.Key, out var home))
            {
                picked[r.Key] = home;
                foreach (var f in r.Fields) if (h.Look.TryGetValue(f, out var v)) look[f] = v; else look.Remove(f);
            }
            else
            {
                picked.Remove(r.Key);
                foreach (var f in r.Fields) look.Remove(f);
            }
        }
        foreach (var f in new List<string>(h.Values.Keys)) if (!done.Contains(f)) Back(f);
    }

    /// <summary>What you're doing, from what the game says.</summary>
    public static int Of(string state, uint use, bool instanced, bool pvp) => state switch
    {
        "GPose" => GPose,
        "Cutscene" => Cutscene,
        "Not logged in" => None,
        _ => pvp ? Pvp : instanced ? Duty : use is 0 or 2 or 13 or 14 or 22 or 23 or 30 ? City : Open,
    };
}
