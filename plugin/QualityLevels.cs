using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Lightwarden;

// (plugin 1.176) Quality levels: the simple page's rows (SimplePage.cs), the part with no game and no window in it, so it is tested
// on its own (tests/quality176).
//
// A level is a named bundle of settings that exist already. A row names the settings it owns; each of its levels is a short list of
// changes to them. The top level, Ultra, is no change at all: the look as it is set.
//   Set      the setting takes this value (a switch off, or a saving switched on)
//   AtMost   the setting is lowered to this value when the look has it higher, and left alone when it is already as low
// So a level never asks for more than the look does, whatever look is loaded.
//
// What is kept (Configuration, Lightwarden's own state: never in a preset):
//   QualityPicked   row -> the level picked (0 Off, 1 Low, 2 Medium, 3 High). A row that isn't named is at Ultra.
//   QualityLook     setting -> its value in the look, for the rows that are named: what Ultra puts back, and what the lower levels
//                   are worked out from. Taken when a row first leaves Ultra, and again after a look is loaded.
// A row shows Custom when a level is picked but its settings no longer hold that level's values (changed by hand in the full tabs).
internal static class Quality
{
    public const int Off = 0, Low = 1, Medium = 2, High = 3, Ultra = 4, Custom = 5;
    public static readonly string[] LevelNames = { "Off", "Low", "Medium", "High", "Ultra", "Custom" };

    public readonly record struct Ov(string Field, double Value, bool AtMost);

    public sealed class Row
    {
        public string Key = "", Label = "", OffName = "", Tip = "";
        /// <summary>Index 0 Off, 1 Low, 2 Medium, 3 High; null: the row has no such level.</summary>
        public Ov[]?[] Levels = new Ov[]?[4];
        /// <summary>What each level leaves out, in the window's words (the tooltip), by the same index.</summary>
        public string[] What = new string[4];
        public string[] Fields = Array.Empty<string>();
        public bool Has(int level) => level == Ultra || (level >= 0 && level < 4 && Levels[level] != null);
        public string Name(int level) => level == Off && OffName.Length > 0 ? OffName : LevelNames[Math.Clamp(level, 0, 5)];
    }

    private static Ov S(string f, bool v) => new(f, v ? 1.0 : 0.0, false);
    private static Ov Max(string f, double v) => new(f, v, true);

    private static Row Make(string key, string label, string offName, string tip, (Ov[]? ov, string what) off, (Ov[]? ov, string what) low,
        (Ov[]? ov, string what) medium, (Ov[]? ov, string what) high)
    {
        var r = new Row { Key = key, Label = label, OffName = offName, Tip = tip };
        var all = new[] { off, low, medium, high };
        for (var i = 0; i < 4; i++) { r.Levels[i] = all[i].ov; r.What[i] = all[i].what; }
        r.Fields = all.Where(x => x.ov != null).SelectMany(x => x.ov!).Select(x => x.Field).Distinct(StringComparer.Ordinal).ToArray();
        return r;
    }

    /// <summary>The rows, in the page's order. A setting belongs to one row only (tests/quality176 checks it).</summary>
    public static readonly Row[] Rows =
    {
        Make("refl", "Reflections", "Off", "Reflections of the screen on floors, walls, metal and gear.",
            (new[] { S("Refl", false) }, "No Lightwarden reflections (the game's own stay)."),
            (new[] { Max("ReflQuality", 0), S("ReflGear", false) }, "The fewest steps a ray; gear doesn't reflect the screen."),
            (new[] { Max("ReflQuality", 1) }, "Fewer steps a ray (Medium)."),
            (new[] { Max("ReflQuality", 2) }, "A few less steps a ray (High).")),
        Make("waterrefl", "Water reflections", "Game's", "What the water mirrors: the screen, and on large calm water a second view of the scene (the mirror).",
            (new[] { S("ReflWater", false), S("Planar", false) }, "The game's own water reflections."),
            (new[] { S("Planar", false) }, "The screen's reflections only: no mirror, so what is off screen isn't reflected."),
            (new[] { S("PlanarFull", false), S("PlanarMemory", false) }, "The mirror at half size, without its memory of scenery out of view."),
            (new[] { S("PlanarFull", false) }, "The mirror at half size.")),
        Make("water", "Water detail", "Game's", "How the water itself is drawn: refraction, caustics, parallax, light shafts under water.",
            (new[] { S("WaterOwn", false) }, "The game's own water."),
            (new[] { S("WaterOwnRefract", false), S("WaterOwnCaustics", false), S("WaterOwnDiveCaustics", false), S("WaterParallax", false), S("WaterCineShafts", false) },
                "No refraction to the real depth, no caustics, no parallax, no light shafts under water."),
            (new[] { S("WaterOwnCaustics", false), S("WaterOwnDiveCaustics", false), S("WaterParallax", false) }, "No caustics from the real waves and no parallax."),
            (null, "")),
        Make("gi", "Global illumination", "Off", "Light that bounces: off the ground and walls, from spells and glowing things, and from lamps into the room.",
            (new[] { S("Gi", false), S("GiLamps", false) }, "No bounced light and no light from the lamps' glow."),
            (new[] { Max("GiQuality", 0), S("GiEffectsHalfRate", true), S("GiThisFrame", false), S("GiLamps", false) },
                "The lowest GI quality, effects' light every other frame, and lamps don't light the room from their glow."),
            (new[] { Max("GiQuality", 1), S("GiEffectsHalfRate", true), S("GiLampsChara", false) },
                "GI one step lower, effects' light every other frame, and characters cast no shadows in the lamps' own light."),
            (new[] { S("GiEffectsHalfRate", true), Max("GiLampsCharaMapLamps", 1) }, "Effects' light every other frame; character shadow maps for one lamp.")),
        Make("sun", "Sun shadows", "Game's", "Soft shadows from the sun and the moon, and how sharp their map is.",
            (new[] { S("SoftShadows", false), S("SunContactShadows", false) }, "The game's own sun shadows."),
            (new[] { S("SoftShadowRays", false), Max("ShadowMapSun", 2048) }, "No rays towards the sun; the smallest shadow map (2048)."),
            (new[] { S("SoftShadowRays", false), Max("ShadowMapSun", 4096) }, "No rays towards the sun; a 4096 shadow map at most."),
            (new[] { Max("ShadowMapSun", 8192) }, "An 8192 shadow map at most.")),
        Make("lamps", "Lamp shadows", "Game's", "Shadows from lamps, torches and windows: how many lamps get them and how sharp they are.",
            (new[] { S("LampShadows", false), S("LampGameMaps", false), S("LampBake", false) }, "Only the lamp shadows the game draws itself."),
            (new[] { Max("LampShadowCount", 5), S("LampGameMaps", false), Max("ShadowMapLamps", 2048) }, "Shadows on 5 lamps at most, at the game's own map sizes."),
            (new[] { Max("LampShadowCount", 10), Max("ShadowMapLamps", 2048) }, "Shadows on 10 lamps at most; a 2048 map for characters."),
            (new[] { Max("LampShadowCount", 15) }, "Shadows on 15 lamps at most.")),
        Make("ao", "Ambient occlusion", "Game's", "The soft darkening in corners and creases and where things meet.",
            (new[] { S("Ao", false) }, "The game's own ambient occlusion."),
            (new[] { Max("AoQuality", 0) }, "The fewest samples (8)."),
            (new[] { Max("AoQuality", 1) }, "16 samples at most."),
            (null, "")),
        Make("fog", "Fog and light shafts", "Game's", "Lightwarden's fog: light shafts, lamps and spells lighting the mist, ground mist that moves round you.",
            (new[] { S("Fog", false) }, "The game's own fog: no light shafts, and the game's own rain and snow."),
            (new[] { Max("FogQuality", 0), S("FogFluid", false), S("FogLampShadows", false), S("FogSpellLight", false) },
                "The smallest fog volume; the mist doesn't move round you; lamps cast no shadows in the fog; spells don't light it."),
            (new[] { Max("FogQuality", 1), S("FogFluid", false) }, "A medium fog volume; the mist doesn't move round you."),
            (new[] { Max("FogQuality", 2), S("FogFine", false) }, "A fog volume one step smaller; no fine ground fog.")),
        Make("clouds", "Clouds", "Game's", "Lightwarden's own clouds in the place of the game's.",
            (new[] { S("Clouds", false) }, "The game's own clouds."),
            (new[] { S("CloudsEvery", false), Max("CloudsSteps", 32), S("CloudsLightInside", false) }, "One pixel in four drawn each frame; the fewest steps (32)."),
            (new[] { S("CloudsEvery", false), Max("CloudsSteps", 48), S("CloudsLightInside", false) }, "One pixel in four drawn each frame; 48 steps at most."),
            (new[] { S("CloudsEvery", false) }, "One pixel in four drawn each frame.")),
        Make("chara", "Characters", "", "Skin, eyes and hair.",
            (null, ""),
            (new[] { Max("SkinQuality", 1), S("SkinTransmissionLights", false), S("HairWideSoft", false), S("ContactRealThickness", false) },
                "Fewer skin samples; light through thin skin from the sun only; plainer shadows inside hair and under characters."),
            (new[] { Max("SkinQuality", 2), Max("SkinTransmissionLightsMax", 4) }, "A few less skin samples; light through thin skin from 4 lights at most."),
            (null, "")),
    };

    public static Row? Find(string key) => Rows.FirstOrDefault(r => r.Key == key);

    /// <summary>The level a row takes when the overall quality is set to <paramref name="level"/> (1 Low .. 4 Ultra): that level
    /// where the row has it, else the next one up. Never Off.</summary>
    public static int ForOverall(Row r, int level)
    {
        for (var l = Math.Clamp(level, Low, Ultra); l < Ultra; l++) if (r.Levels[l] != null) return l;
        return Ultra;
    }

    // ---------------------------------------------------------------------------------------- the settings class, by name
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

    /// <summary>A setting's value as a number (a switch: 0 or 1). False: no such setting, or not a switch or a number.</summary>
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

    // ---------------------------------------------------------------------------------------- levels
    /// <summary>The row's settings at <paramref name="level"/>, worked out from the look's values (<paramref name="look"/>; a
    /// setting it doesn't name is taken as it is now).</summary>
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
                w[o.Field] = o.AtMost ? Math.Min(cur, o.Value) : o.Value;
            }
        return w;
    }

    /// <summary>The level the row is at: Ultra when none is picked, the picked level while its settings hold that level's values,
    /// Custom when they no longer do.</summary>
    public static int Shown(Row r, object cfg, IReadOnlyDictionary<string, int> picked, IReadOnlyDictionary<string, double> look)
    {
        if (!picked.TryGetValue(r.Key, out var level) || !r.Has(level) || level == Ultra) return Ultra;
        foreach (var (f, want) in Wanted(r, level, cfg, look))
            if (!TryGet(cfg, f, out var now) || !Near(now, want)) return Custom;
        return level;
    }

    /// <summary>Sets the row to <paramref name="level"/>. Leaving Ultra, the row's settings as they are now become the look's
    /// values; going back to Ultra puts them back and forgets them. False: the row has no such level.</summary>
    public static bool Pick(Row r, int level, object cfg, IDictionary<string, int> picked, IDictionary<string, double> look)
    {
        if (!r.Has(level)) return false;
        var managed = picked.TryGetValue(r.Key, out var was) && r.Has(was) && was != Ultra;
        if (!managed)
        {
            if (level == Ultra) { picked.Remove(r.Key); return true; }
            foreach (var f in r.Fields) if (TryGet(cfg, f, out var now)) look[f] = now;
        }
        foreach (var (f, v) in Wanted(r, level, cfg, new Dictionary<string, double>(look, StringComparer.Ordinal))) TrySet(cfg, f, v);
        if (level == Ultra)
        {
            picked.Remove(r.Key);
            foreach (var f in r.Fields) look.Remove(f);
        }
        else picked[r.Key] = level;
        return true;
    }

    /// <summary>After a look was loaded: its values for the rows that have a level picked become the look's values, and each such
    /// row's level is applied again on top. <paramref name="forget"/> (a performance preset, whose own values are the point):
    /// every row goes back to Ultra as loaded instead.</summary>
    public static void AfterLook(object cfg, IDictionary<string, int> picked, IDictionary<string, double> look, bool forget)
    {
        if (forget) { picked.Clear(); look.Clear(); return; }
        foreach (var r in Rows)
        {
            if (!picked.TryGetValue(r.Key, out var level) || !r.Has(level) || level == Ultra)
            {
                picked.Remove(r.Key);
                foreach (var f in r.Fields) look.Remove(f);
                continue;
            }
            foreach (var f in r.Fields) if (TryGet(cfg, f, out var now)) look[f] = now;
            foreach (var (f, v) in Wanted(r, level, cfg, new Dictionary<string, double>(look, StringComparer.Ordinal))) TrySet(cfg, f, v);
        }
    }

    /// <summary>The look's own values put into the settings for a moment (a preset is being written: it holds the look, not the
    /// levels on top of it). Returns what to hand to <see cref="Unlift"/> straight after.</summary>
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

    /// <summary>The overall level: the one every row is at (through <see cref="ForOverall"/>), or Custom when they differ.</summary>
    public static int Overall(object cfg, IReadOnlyDictionary<string, int> picked, IReadOnlyDictionary<string, double> look)
    {
        var shown = Rows.Select(r => Shown(r, cfg, picked, look)).ToArray();
        for (var l = Ultra; l >= Low; l--)
        {
            var all = true;
            for (var i = 0; i < Rows.Length && all; i++) all = shown[i] == ForOverall(Rows[i], l);
            if (all) return l;
        }
        return Custom;
    }

    public static void PickOverall(int level, object cfg, IDictionary<string, int> picked, IDictionary<string, double> look)
    {
        foreach (var r in Rows) Pick(r, ForOverall(r, level), cfg, picked, look);
    }
}
