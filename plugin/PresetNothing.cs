using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Lightwarden;

internal static class PresetNothing
{
    public const string Name = "Everything off";

    public static string Json(string from)
    {
        var o = JObject.Parse(from);
        var set = (JObject)o["settings"]!;
        var c = new Configuration();
        var fields = PresetCore.Fields(c).Where(f => PresetFields.Of(f.Name) == PresetFields.Kind.Look).ToDictionary(f => f.Name, StringComparer.Ordinal);
        foreach (var kv in set) if (kv.Value != null && fields.TryGetValue(kv.Key, out var f)) { try { f.SetValue(c, kv.Value.ToObject(f.FieldType)); } catch {   } }
        var before = fields.Values.ToDictionary(f => f.Name, f => f.GetValue(c));
        foreach (var part in new[] { false, true })
            foreach (var r in SweepOptions.Rows(c))
                if (!r.Cheaper && r.Part == part && r.Applies()) r.Change();
        c.LightEditsOn = false;
        c.GameGlare = 1f; c.AetheryteGlow = 1f; c.LensHideGameFlare = false; c.FogGameShafts = 1f; c.FxCeil = false;
        c.GearPolish = 0f; c.HairPolish = 0f;
        c.TrueSunAngle = false; c.SmoothSun = false; c.SmoothDawnDusk = false; c.SmoothLighting = false;
        c.Camera = false;
        c.Dust = false; c.TreeSway = false; c.GrassSway = false; c.GrassGusts = false; c.HideWind = false; c.FallLean = false; c.WindGame = false;
        c.SkyAir = false;
        c.WxThunder = c.WxDust = c.WxWind = c.WxGloom = c.WxStatic = c.WxNebula = c.WxWindClouds = c.WxComet = c.WxBlizzard = false;
        c.OvercastByWeather = false; c.OvercastShadows = false; c.OvercastSky = false; c.OvercastShafts = false; c.OvercastMorningFog = false; c.OvercastMoon = false; c.OvercastReflections = false;
        c.SheerGearMotion = false; c.HairClothLend = false;
        c.StepSplash = false;
        foreach (var f in fields.Values)
        {
            var now = f.GetValue(c);
            if (!Equals(now, before[f.Name]) || f.Name == nameof(Configuration.LightEditsOn)) set[f.Name] = now == null ? JValue.CreateNull() : JToken.FromObject(now);
        }
        if (o["reshade"]?["techniques"] is JObject files)
            foreach (var t in files.Properties().Select(p => p.Value).OfType<JObject>().SelectMany(p => p.Properties()).ToList()) t.Value = false;
        o["name"] = Name;
        o["description"] = "The game's own picture. Tick what you want on top, for example only the water.";
        o.Remove("zoneEdits"); o.Remove("thisMachine"); o.Remove("quality");
        return o.ToString(Formatting.None);
    }
}
