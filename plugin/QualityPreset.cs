using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Lightwarden;

public sealed partial class Plugin
{
    private static readonly string[] QualityParts = { "rtSun", "rtLamps", "rtReg", "rtRefl", "rtReflWater", "rtGi", "rtMade" };
    private static readonly string[] QualityLevelRays = RtLevels.Fields().Append("rtLevel").Distinct(StringComparer.Ordinal).ToArray();
    private static readonly string[] QualityRays = QualityLevelRays.Concat(QualityParts).Concat(new[] { "rtRr", "rtRegen" }).Distinct(StringComparer.Ordinal).ToArray();

    private double RayGet(string n) => RtLevels.Field(n).GetValue(this) switch { bool b => b ? 1.0 : 0.0, int i => i, float x => Math.Round(x, 4), _ => 0.0 };
    private void RaySet(string n, double v)
    {
        var f = RtLevels.Field(n);
        if (!double.IsFinite(v)) return;
        if (f.FieldType == typeof(bool)) f.SetValue(this, v >= 0.5);
        else if (f.FieldType == typeof(int)) f.SetValue(this, (int)Math.Round(v));
        else if (f.FieldType == typeof(float)) f.SetValue(this, (float)v);
    }
    private Dictionary<string, double> RaysNow() => QualityRays.ToDictionary(n => n, RayGet, StringComparer.Ordinal);
    private void RaysBack(IReadOnlyDictionary<string, double> to)
    {
        foreach (var n in QualityRays) if (to.TryGetValue(n, out var v)) RaySet(n, v);
        rtLevelAt = 0;
    }
    /// <summary>The network or frame generation has just come on by itself.</summary>
    private void RaysCame(bool hadMade, bool hadNetwork) { if (rtMade && !hadMade || (rtRr || rtRegen) && !hadNetwork) DlssAgain(); }

    private int? RenderSizeNow() => config.FsrOn ? GameUpscaling().Scale is >= 50u and <= 100u and var s ? (int)s : null
        : config.DlssControls ? config.DlssSize is >= 33 and <= 100 ? config.DlssSize : 0 : null;
    private void RenderSizePut(int size)
    {
        if (size == RenderSizeNow()) return;
        if (config.FsrOn) { if (size is >= 50 and <= 100) SetGameRenderScale((uint)size); return; }
        if (!config.DlssControls || size is not (0 or >= 33 and <= 100)) return;
        config.DlssSize = size;
        config.DlssSizeCustom = size is not (0 or 100 or 77 or 67 or 58 or 50 or 33);
        if (size != 0) config.DlssSizeLive = true;
        if (size is > 0 and < 100) config.FollowSceneSize = true;
    }

    /// <summary>The quality as it is set by hand (an activity's own is off by then: ActivityOff).</summary>
    private JObject QualityPartNow()
    {
        var rows = new JObject(); var own = new JObject();
        lock (settingsLock)
            foreach (var r in Quality.Rows)
            {
                rows[r.Key] = config.QualityPicked.TryGetValue(r.Key, out var l) && r.Has(l) ? l : Quality.Ultra;
                if (Quality.Shown(r, config, config.QualityPicked, config.QualityLook) != Quality.Custom) continue;
                foreach (var f in r.Fields) if (Quality.TryGet(config, f, out var v)) own[f] = Math.Round(v, 4);
            }
        var level = RtLevels.Now(this);
        var set = new JObject();
        foreach (var n in level == RtLevels.Own ? RtLevels.Fields().Concat(QualityParts).Distinct(StringComparer.Ordinal) : QualityParts) set[n] = RayGet(n);
        var o = new JObject
        {
            ["rows"] = rows,
            ["rays"] = new JObject { ["on"] = rtMaster, ["level"] = level == RtLevels.Own ? -1 : level, ["network"] = Card.Rx9000 ? rtRegen : rtRr, ["set"] = set },
        };
        if (own.Count > 0) o["own"] = own;
        if (RenderSizeNow() is { } size) o["size"] = size;
        return o;
    }

    private static int? Whole(JToken? t) => t is JValue { Type: JTokenType.Integer } v ? (int)Math.Clamp(v.Value<long>(), -1L, 4096L) : null;
    private static bool? Yes(JToken? t) => t is JValue { Type: JTokenType.Boolean } v ? v.Value<bool>() : null;
    private static double? Number(JToken? t) => t is JValue { Type: JTokenType.Integer or JTokenType.Float } v && double.IsFinite(v.Value<double>()) ? v.Value<double>() : null;

    /// <summary>The rows of such a part put on (the caller holds the settings' lock).</summary>
    private static void QualityRowsPut(JObject q, Configuration c)
    {
        var rows = new Dictionary<string, int>(StringComparer.Ordinal); var own = new Dictionary<string, double>(StringComparer.Ordinal);
        if (q["rows"] is JObject jr) foreach (var kv in jr) if (Whole(kv.Value) is { } l) rows[kv.Key] = l;
        if (q["own"] is JObject jo) foreach (var kv in jo) if (Number(kv.Value) is { } v) own[kv.Key] = v;
        Quality.PickEach(rows, own, c, c.QualityPicked, c.QualityLook);
    }

    /// <summary>Path tracing's side of it.</summary>
    private void QualityRaysPut(JObject q, bool onOff)
    {
        if (q["rays"] is not JObject r) return;
        var made = rtMade; var network = rtRr || rtRegen;
        var level = Whole(r["level"]) is { } l and >= RtLevels.Low and <= RtLevels.Ultra ? l : -1;
        if (level >= 0) { RtLevels.Set(this, level); rtLevel = level; }
        if (r["set"] is JObject set)
            foreach (var n in level >= 0 ? QualityParts : RtLevels.Fields().Concat(QualityParts).Distinct(StringComparer.Ordinal))
                if (Number(set[n]) is { } v and >= 0 and <= 4096) RaySet(n, v);
        if (Yes(r["network"]) is { } net) { if (Card.Rx9000) rtRegen = net; else rtRr = net; }
        rtLevelAt = 0;
        if (onOff && Yes(r["on"]) is { } on)
        {
            if (on && !rtMaster) rtView = (int)RtBridge.ViewNone;
            rtMaster = on;
        }
        RaysCame(made, network);
    }

    /// <summary>Such a part in words.</summary>
    internal static string QualityPartText(JObject q)
    {
        var rows = q["rows"] as JObject;
        var name = q["own"] is JObject { Count: > 0 } ? "rows of its own" : "";
        if (name.Length == 0)
            foreach (var l in Quality.OverallLevels)
                if (Quality.Rows.All(r => Whole(rows?[r.Key]) == Quality.ForOverall(r, l))) name = Quality.LevelNames[l];
        var words = new List<string> { name.Length > 0 ? name : "its own mix of levels" };
        var rays = q["rays"] as JObject;
        if (Yes(rays?["on"]) == true)
            words.Add("path tracing " + (Whole(rays!["level"]) is { } l and >= RtLevels.Low and <= RtLevels.Ultra ? RtLevels.Names[l] : "with switches of its own")
                + (Yes(rays["network"]) == true ? Card.Rx9000 ? " with Ray Regeneration" : " with Ray Reconstruction" : ""));
        else words.Add("no path tracing");
        if (Number(rays?["set"]?["rtMade"]) >= 0.5) words.Add("Frame Generation");
        if (Whole(q["size"]) is { } size) words.Add(size == 0 ? "the game's render size" : size + " % render size");
        return string.Join(", ", words);
    }

    private string presetQualityNow = "";
    /// <summary>The loaded preset's mark as things are now.</summary>
    private string PresetMarkNow(Configuration c, bool withQuality)
    {
        string look;
        lock (settingsLock) look = PresetCore.LookMark(c, Defaults, c.QualityLook);
        if (!withQuality) return look;
        if (activityHome == null) presetQualityNow = PresetCore.TextMark(QualityPartNow().ToString(Formatting.None));
        else if (presetQualityNow.Length == 0) { var i = c.PresetLoadedHash.IndexOf('+'); presetQualityNow = i >= 0 ? c.PresetLoadedHash[(i + 1)..] : ""; }
        return look + "+" + presetQualityNow;
    }

    private readonly Dictionary<string, (JObject Quality, string Mark)> activityPresets = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The named presets' qualities read from their files (only those that a row names).</summary>
    private void ActivityPresetsRead()
    {
        activityPresets.Clear();
        foreach (var name in config.ActivityPreset.Values.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                var file = Path.Combine(PresetDir, PresetCore.FileNameFor(name) + PresetCore.Extension);
                if (File.Exists(file) && PresetCore.ReadFile(file, false).Quality is { } q) activityPresets[name] = (q, PresetCore.TextMark(q.ToString(Formatting.None)));
            }
            catch (Exception ex) { Log.Warning($"Lightwarden: the preset \"{name}\" that \"Lightwarden in\" names couldn't be read ({ex.Message}): that row goes by the quality set by hand."); }
        }
    }

    /// <summary>The preset whose quality a row has; "" none.</summary>
    private string ActivityPresetOf(int activity) => activity >= 0 && activity < ActivityKeys.Length && config.ActivityPreset.TryGetValue(ActivityKeys[activity], out var n) ? n : "";

    /// <summary>Path tracing's side of an activity's own quality taken off again.</summary>
    private void ActivityRaysOff(ActivityQuality.Home h)
    {
        if (h.Rays.Count == 0) return;
        bool AsSet(string n) => h.Rays.ContainsKey(n) && h.RaysSet.TryGetValue(n, out var v) && Math.Abs(RayGet(n) - v) < 1e-3;
        var made = rtMade; var network = rtRr || rtRegen;
        var level = QualityLevelRays.All(AsSet);
        foreach (var n in QualityRays) if (level && QualityLevelRays.Contains(n) || !QualityLevelRays.Contains(n) && AsSet(n)) RaySet(n, h.Rays[n]);
        rtLevelAt = 0;
        RaysCame(made, network);
    }

    private ActivityQuality.Home? activityRaysOwed;
    private void ActivityRaysStart()
    {
        if (activityRaysOwed is { } h) ActivityRaysOff(h);
        activityRaysOwed = null;
    }

    /// <summary>As the plugin goes.</summary>
    private void RtSaveLast()
    {
        if (!rtSaveLoaded) return;
        var text = RtSaveText();
        if (text == rtSaveLast) return;
        File.WriteAllText(RtSavePath(), text);
        rtSaveLast = text;
    }
}
