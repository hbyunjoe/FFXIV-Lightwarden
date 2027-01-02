using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Lightwarden;

internal static class Quality
{
    public const int Off = 0, Low = 1, Medium = 2, High = 3, Ultra = 4, Custom = 5, VeryLow = 6;
    public static readonly string[] LevelNames = { "Off", "Low", "Medium", "High", "Ultra", "Custom", "Very Low" };
    /// <summary>The levels the overall quality can be set to, in the page's order.</summary>
    public static readonly int[] OverallLevels = { VeryLow, Low, Medium, High, Ultra };
    /// <summary>(package 217) The rows that go to Off at Very Low.</summary>
    private static readonly HashSet<string> OffAtVeryLow = new(StringComparer.Ordinal) { "refl", "waterrefl", "gi", "fog", "clouds", "glows" };

    public readonly record struct Ov(string Field, double Value, bool AtMost, bool ZeroIsAll = false);

    public sealed class Row
    {
        public string Key = "", Label = "", OffName = "", Tip = "";
        /// <summary>Index 0 Off, 1 Low, 2 Medium, 3 High; null.</summary>
        public Ov[]?[] Levels = new Ov[]?[4];
        /// <summary>What each level leaves out, in the window's words (the tooltip), by the same index.</summary>
        public string[] What = new string[4];
        public string[] Fields = Array.Empty<string>();
        public bool Has(int level) => level == Ultra || (level >= 0 && level < 4 && Levels[level] != null);
        public string Name(int level) => level == Off && OffName.Length > 0 ? OffName : LevelNames[Math.Clamp(level, 0, 5)];
    }

    private static Ov S(string f, bool v) => new(f, v ? 1.0 : 0.0, false);
    private static Ov Max(string f, double v) => new(f, v, true);
    private static Ov Count(string f, double v) => new(f, v, true, true);

    private static Row Make(string key, string label, string offName, string tip, (Ov[]? ov, string what) off, (Ov[]? ov, string what) low,
        (Ov[]? ov, string what) medium, (Ov[]? ov, string what) high)
    {
        var r = new Row { Key = key, Label = label, OffName = offName, Tip = tip };
        var all = new[] { off, low, medium, high };
        for (var i = 0; i < 4; i++) { r.Levels[i] = all[i].ov; r.What[i] = all[i].what; }
        r.Fields = all.Where(x => x.ov != null).SelectMany(x => x.ov!).Select(x => x.Field).Distinct(StringComparer.Ordinal).ToArray();
        return r;
    }

    /// <summary>The rows, in the page's order.</summary>
    public static readonly Row[] Rows =
    {
        Make("refl", "Reflections", "Off", "Reflections of the scene on floors, walls, metal and characters' gear.\nCost: Heavy; more with many characters on screen.",
            (new[] { S("Refl", false) }, "No Lightwarden reflections; the game's own stay."),
            (new[] { Max("ReflQuality", 0), S("ReflGear", false), S("OlderMetalLikeNewer", false) },
                "The shortest reflection rays; gear doesn't reflect the scene, and older gear's metal looks as the game draws it."),
            (new[] { Max("ReflQuality", 1), S("OlderMetalLikeNewer", false) }, "Shorter reflection rays; older gear's metal looks as the game draws it."),
            (new[] { Max("ReflQuality", 2) }, "Slightly shorter reflection rays.")),
        Make("waterrefl", "Water reflections", "Game's", "What water reflects: the scene on screen, plus a mirrored view of the whole scene on large calm water.\nCost: Varies; heavy with large water in view.",
            (new[] { S("ReflWater", false), S("Planar", false) }, "The game's own water reflections."),
            (new[] { S("Planar", false) }, "Only what's on screen is reflected: no mirror, so nothing off screen shows in the water."),
            (new[] { S("PlanarFull", false), S("PlanarMemory", false) }, "The mirror at half resolution, without its memory of scenery out of view."),
            (new[] { S("PlanarFull", false) }, "The mirror at half resolution.")),
        Make("water", "Water detail", "Game's", "The water itself: its waves and foam, its colour, the light on its floor and the light shafts under it.\nCost: Low to Medium, only with water in view.",
            (new[] { S("WaterOwn", false), S("WaterOne", false) }, "The game's own water."),
            (new[] { S("WaterOneMoves", false), S("WaterOneRound", false), Max("WaterOneLight", 0), S("WaterOwnRefract", false), S("WaterOwnCaustics", false), S("WaterOwnDiveCaustics", false), S("WaterParallax", false), S("WaterCineShafts", false) },
                "A flat surface that is only shaded as waves and doesn't flow round you, no pattern of light on the floor, and no light shafts under water."),
            (new[] { Max("WaterOneLight", 0), S("WaterOwnCaustics", false), S("WaterOwnDiveCaustics", false), S("WaterParallax", false) }, "No pattern of light on the floor."),
            Plugin.PublicBuild ? (null, "") : (new[] { S("WaterParallax", false) }, "No depth effect on the older water's surface.")),
        Make("gi", "Global illumination", "Off", "Light that bounces off the ground and walls, and the glow of spells, glowing things and lamps lighting their surroundings.\nCost: Heavy.",
            (new[] { S("Gi", false), S("GiLamps", false) }, "No bounced light, and lamps' glow doesn't light the room."),
            (new[] { Max("GiQuality", 0), S("GiThisFrame", false), S("GiLamps", false) },
                "The coarsest bounced light, and lamps' glow doesn't light the room."),
            (new[] { Max("GiQuality", 1), S("GiLampsChara", false), S("GiLampsHalf", true) },
                "Coarser bounced light and lamps' glow, and characters cast no shadows in that glow."),
            (new[] { Max("GiLampsCharaMapLamps", 1), S("GiLampsHalf", true) }, "Lamps' glow a little coarser, and characters' shadows in it from one lamp only.")),
        Make("sun", "Sun shadows", "Game's", "Soft shadows from the sun and moon, and how sharp they are.\nCost: Heavy.",
            (new[] { S("SoftShadows", false), S("SunContactShadows", false) }, "The game's own sun shadows."),
            (new[] { S("SoftShadowRays", false), Max("ShadowMapSun", 2048), S("SoftShadowDenoise", false) },
                "Shadow softness is estimated rather than traced, soft edges aren't smoothed, and the map is the game's own High size."),
            (new[] { S("SoftShadowRays", false), Max("ShadowMapSun", 2048) }, "Shadow softness is estimated rather than traced, and the map is the game's own High size."),
            (new[] { Max("ShadowMapSun", 2048) }, "The shadow map at the game's own High size, so shadows are a little less sharp.")),
        Make("lamps", "Lamp shadows", "Game's", "Shadows from lamps, torches and windows: how many lamps get them and how sharp they are.\nCost: Varies with the number of lamps nearby.",
            (new[] { S("LampShadows", false), S("LampGameMaps", false), S("LampBake", false) }, "Only the lamp shadows the game draws itself."),
            (new[] { Max("LampShadowCount", 5), S("LampGameMaps", false), Max("ShadowMapLamps", 2048) }, "Shadows on 5 lamps at most, at the game's own sharpness."),
            (new[] { Max("LampShadowCount", 10), Max("ShadowMapLamps", 2048), S("LampGameMaps", false) },
                "Shadows on 10 lamps at most, at the game's own sharpness."),
            (new[] { Max("LampShadowCount", 15), Max("ShadowMapLamps", 2048) },
                "Shadows on 15 lamps at most; characters' shadows from lamps a little less sharp.")),
        Make("ao", "Ambient occlusion", "Game's", "The soft darkening in corners, creases and where things meet.\nCost: Low to Medium (an estimate: the cost sweeps ran with it off).",
            (new[] { S("Ao", false) }, "The game's own ambient occlusion."),
            (new[] { Max("AoQuality", 0) }, "The fewest samples: grainier, with less detail."),
            (new[] { Max("AoQuality", 1) }, "Fewer samples: a little grainier."),
            (new[] { Max("AoQuality", 2) }, "No more than the standard 40 samples; only lowers a higher setting.")),
        Make("fog", "Fog and light shafts", "Game's", "Lightwarden's fog: light shafts, lamps and spells lighting the mist, and ground mist that moves around you.\nCost: Medium; varies with the weather.",
            (new[] { S("Fog", false) }, "The game's own fog: no light shafts, and the game's own rain and snow."),
            (new[] { Max("FogQuality", 0), S("FogFluid", false), S("FogLampShadows", false), S("FogSpellLight", false) },
                "The coarsest fog; the mist doesn't move around you, lamps cast no shadows in it, and spells don't light it."),
            (new[] { Max("FogQuality", 1), S("FogFluid", false) }, "Coarser fog; the mist doesn't move around you."),
            (new[] { Max("FogQuality", 2), S("FogFine", false) }, "Slightly coarser fog; no fine ground fog.")),
        Make("clouds", "Clouds", "Game's", "Lightwarden's own clouds in place of the game's.\nCost: Medium.",
            (new[] { S("Clouds", false) }, "The game's own clouds."),
            (new[] { S("CloudsEvery", false), Max("CloudsSteps", 32), S("CloudsLightInside", false) }, "Clouds updated a quarter at a time, with the least detail and no light inside them."),
            (new[] { S("CloudsEvery", false), Max("CloudsSteps", 48), S("CloudsLightInside", false) }, "Clouds updated a quarter at a time, with less detail and no light inside them."),
            (new[] { S("CloudsEvery", false) }, "Clouds updated a quarter at a time.")),
        Make("glows", "Bloom and glow", "Off", "The glow round bright things that Lightwarden's ReShade effects add: bloom, diffusion and halation, "
            + "where your ReShade preset has them on.\nCost: Low to Medium.",
            (new[] { S("FxGlowsRest", true) }, "No bloom, diffusion or halation. They stay ticked in ReShade."),
            (null, ""), (null, ""), (null, "")),
        Make("chara", "Characters", "", "Skin, eyes and hair, and how many nearby characters get gear reflections, older gear's metal and shadows in "
            + "lamps' glow (outside cutscenes and GPose). With \"Leave the others out of the water's mirror too\" on, the "
            + "rest also leave the water's mirror.\nCost: Low on your own; Heavy in crowds.",
            (null, ""),
            (new[] { Max("SkinQuality", 1), S("SkinTransmissionLights", false), S("HairWideSoft", false), S("ContactRealThickness", false), Count("CharaBudget", 3) },
                "Simpler skin; light through thin skin from the sun only; plainer shadows in hair and under characters; "
                + "the extra character work for you and the 2 nearest at most."),
            (new[] { Max("SkinQuality", 2), Max("SkinTransmissionLightsMax", 4), Count("CharaBudget", 6) },
                "Slightly simpler skin; light through thin skin from 4 lights at most; the extra character work for you and the 5 nearest at most."),
            (new[] { Max("SkinTransmissionLightsMax", 6), Count("CharaBudget", 8) },
                "Light through thin skin from 6 lights at most; the extra character work for you and the 7 nearest at most.")),
    };

    /// <summary>At a start: a setting a row has gained since its level was picked (an update's) takes that level too; the rest stays as it is.</summary>
    public static int TakeNew(object cfg, IDictionary<string, int> picked, IDictionary<string, double> look)
    {
        var n = 0;
        foreach (var r in Rows)
        {
            if (!picked.TryGetValue(r.Key, out var level) || !r.Has(level) || level == Ultra || !r.Fields.Any(look.ContainsKey)) continue;
            foreach (var f in r.Fields)
            {
                if (look.ContainsKey(f) || !TryGet(cfg, f, out var now)) continue;
                look[f] = now;
                if (Wanted(r, level, cfg, new Dictionary<string, double>(look, StringComparer.Ordinal)).TryGetValue(f, out var v)) { TrySet(cfg, f, v); n++; }
            }
        }
        return n;
    }

    public static Row? Find(string key) => Rows.FirstOrDefault(r => r.Key == key);

    /// <summary>The level a row takes when the overall quality is set to (1 Low .. 4 Ultra).</summary>
    public static int ForOverall(Row r, int level)
    {
        if (level == VeryLow)
        {
            if (OffAtVeryLow.Contains(r.Key) && r.Levels[Off] != null) return Off;
            level = Low;
        }
        for (var l = Math.Clamp(level, Low, Ultra); l < Ultra; l++) if (r.Levels[l] != null) return l;
        return Ultra;
    }

    private static readonly Dictionary<(Type, string), FieldInfo?> FieldCache = new();
    private static FieldInfo? Field(object cfg, string name)
    {
        var k = (cfg.GetType(), name);
        lock (FieldCache)
        {
            if (!FieldCache.TryGetValue(k, out var f)) FieldCache[k] = f = cfg.GetType().GetField(name, BindingFlags.Public | BindingFlags.Instance);
            return f;
        }
    }

    /// <summary>A setting's value as a number (a switch: 0 or 1).</summary>
    public static bool TryGet(object cfg, string name, out double v)
    {
        v = 0;
        var f = Field(cfg, name);
        switch (f?.GetValue(cfg))
        {
            case bool b: v = b ? 1.0 : 0.0; return true;
            case int i: v = i; return true;
            case float x: v = x; return true;
            default: return false;
        }
    }

    public static bool TrySet(object cfg, string name, double v)
    {
        var f = Field(cfg, name);
        if (f == null || !double.IsFinite(v)) return false;
        if (f.FieldType == typeof(bool)) f.SetValue(cfg, v >= 0.5);
        else if (f.FieldType == typeof(int)) f.SetValue(cfg, (int)Math.Round(v));
        else if (f.FieldType == typeof(float)) f.SetValue(cfg, (float)v);
        else return false;
        return true;
    }

    private static bool Near(double a, double b) => Math.Abs(a - b) <= 1e-4 * Math.Max(1.0, Math.Max(Math.Abs(a), Math.Abs(b)));

    /// <summary>The row's settings at , worked out from the look's values ( ; a setting it doesn't name is taken as it is now).</summary>
    public static Dictionary<string, double> Wanted(Row r, int level, object cfg, IReadOnlyDictionary<string, double> look)
    {
        var w = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var f in r.Fields)
        {
            if (look.TryGetValue(f, out var lv)) w[f] = lv;
            else if (TryGet(cfg, f, out var now)) w[f] = now;
        }
        if (level >= 0 && level < 4 && r.Levels[level] is { } ovs)
            foreach (var o in ovs)
            {
                if (!w.TryGetValue(o.Field, out var cur)) continue;
                w[o.Field] = !o.AtMost ? o.Value : o.ZeroIsAll && cur <= 0 ? o.Value : Math.Min(cur, o.Value);
            }
        return w;
    }

    /// <summary>The level the row is at.</summary>
    public static int Shown(Row r, object cfg, IReadOnlyDictionary<string, int> picked, IReadOnlyDictionary<string, double> look)
    {
        if (!picked.TryGetValue(r.Key, out var level) || !r.Has(level) || level == Ultra) return Ultra;
        foreach (var (f, want) in Wanted(r, level, cfg, look))
            if (!TryGet(cfg, f, out var now) || !Near(now, want)) return Custom;
        return level;
    }

    /// <summary>Sets the row to.</summary>
    public static bool Pick(Row r, int level, object cfg, IDictionary<string, int> picked, IDictionary<string, double> look)
    {
        if (!r.Has(level)) return false;
        var managed = picked.TryGetValue(r.Key, out var was) && r.Has(was) && was != Ultra;
        if (!managed)
        {
            if (level == Ultra) { picked.Remove(r.Key); return true; }
            foreach (var f in r.Fields) if (TryGet(cfg, f, out var now)) look[f] = now;
        }
        else
            foreach (var f in r.Fields) if (!look.ContainsKey(f) && TryGet(cfg, f, out var now)) look[f] = now;
        foreach (var (f, v) in Wanted(r, level, cfg, new Dictionary<string, double>(look, StringComparer.Ordinal))) TrySet(cfg, f, v);
        if (level == Ultra)
        {
            picked.Remove(r.Key);
            foreach (var f in r.Fields) look.Remove(f);
        }
        else picked[r.Key] = level;
        return true;
    }

    /// <summary>After a look was loaded.</summary>
    public static void AfterLook(object cfg, IDictionary<string, int> picked, IDictionary<string, double> look, bool forget,
        Func<string, bool>? wrote = null)
    {
        if (forget)
        {
            if (wrote != null)
                foreach (var r in Rows)
                {
                    if (!picked.TryGetValue(r.Key, out var lv) || !r.Has(lv) || lv == Ultra) continue;
                    foreach (var f in r.Fields) if (!wrote(f) && look.TryGetValue(f, out var v)) TrySet(cfg, f, v);
                }
            picked.Clear(); look.Clear(); return;
        }
        foreach (var r in Rows)
        {
            if (!picked.TryGetValue(r.Key, out var level) || !r.Has(level) || level == Ultra)
            {
                picked.Remove(r.Key);
                foreach (var f in r.Fields) look.Remove(f);
                continue;
            }
            foreach (var f in r.Fields)
                if ((wrote == null || wrote(f) || !look.ContainsKey(f)) && TryGet(cfg, f, out var now)) look[f] = now;
            foreach (var (f, v) in Wanted(r, level, cfg, new Dictionary<string, double>(look, StringComparer.Ordinal))) TrySet(cfg, f, v);
        }
    }

    /// <summary>The look's own values put into the settings for a moment (a preset is being written: it holds the look, not the levels on top of it).</summary>
    public static Dictionary<string, double> Lift(object cfg, IReadOnlyDictionary<string, int> picked, IReadOnlyDictionary<string, double> look)
    {
        var back = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var r in Rows)
        {
            if (!picked.TryGetValue(r.Key, out var level) || !r.Has(level) || level == Ultra) continue;
            foreach (var f in r.Fields)
            {
                if (!look.TryGetValue(f, out var lv) || !TryGet(cfg, f, out var now) || Near(now, lv)) continue;
                back[f] = now;
                TrySet(cfg, f, lv);
            }
        }
        return back;
    }

    public static void Unlift(object cfg, Dictionary<string, double> back)
    {
        foreach (var (f, v) in back) TrySet(cfg, f, v);
    }

    /// <summary>The overall level.</summary>
    public static int Overall(object cfg, IReadOnlyDictionary<string, int> picked, IReadOnlyDictionary<string, double> look)
    {
        var shown = Rows.Select(r => Shown(r, cfg, picked, look)).ToArray();
        foreach (var l in OverallLevels.Reverse())
        {
            var all = true;
            for (var i = 0; i < Rows.Length && all; i++) all = shown[i] == ForOverall(Rows[i], l);
            if (all) return l;
        }
        return Custom;
    }

    /// <summary>(package 341) Each row at a level of its own (one it doesn't have: the next one up), and then the settings of rows that stood at none ( ).</summary>
    public static void PickEach(IReadOnlyDictionary<string, int> levels, IReadOnlyDictionary<string, double> own, object cfg, IDictionary<string, int> picked, IDictionary<string, double> look)
    {
        foreach (var r in Rows)
        {
            if (levels.TryGetValue(r.Key, out var l) && l is >= Off and <= Ultra) Pick(r, r.Has(l) ? l : ForOverall(r, l), cfg, picked, look);
            foreach (var f in r.Fields) if (own.TryGetValue(f, out var v)) TrySet(cfg, f, v);
        }
    }

    public static void PickOverall(int level, object cfg, IDictionary<string, int> picked, IDictionary<string, double> look)
    {
        foreach (var r in Rows) Pick(r, ForOverall(r, level), cfg, picked, look);
    }
}
