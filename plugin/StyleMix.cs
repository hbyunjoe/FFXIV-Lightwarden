using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace Lightwarden;

internal static class StyleMix
{
    private static readonly string[] Wheels = { "WhShadow", "WhMid", "WhHigh", "WhGlobal" };

    /// <summary>A value as numbers (a tick as 0 or 1); null when it is none.</summary>
    public static double[]? Numbers(JToken? t)
    {
        static bool One(JToken? x, out double d)
        {
            d = 0;
            if (x == null) return false;
            if (x.Type == JTokenType.Boolean) { d = x.Value<bool>() ? 1 : 0; return true; }
            if (x.Type is not (JTokenType.Float or JTokenType.Integer)) return false;
            d = x.Value<double>();
            return double.IsFinite(d);
        }
        if (t is JArray a)
        {
            if (a.Count is 0 or > 4) return null;
            var v = new double[a.Count];
            for (var k = 0; k < v.Length; k++) if (!One(a[k], out v[k])) return null;
            return v;
        }
        return One(t, out var s) ? new[] { s } : null;
    }

    private static JToken Token(double[] v)
    {
        if (v.Length == 1) return new JValue(v[0]);
        var a = new JArray();
        foreach (var x in v) a.Add(new JValue(x));
        return a;
    }

    /// <summary>One effect's values at the strength.</summary>
    public static JObject File(IEnumerable<(string name, bool whole)> names, JObject? own, JObject? style, bool over, Func<string, double[]?> plain, float a)
    {
        a = float.IsNaN(a) ? 1f : Math.Clamp(a, 0f, 1f);
        var ends = new Dictionary<string, (double[] o, double[] s, bool whole)>(StringComparer.Ordinal);
        foreach (var (name, whole) in names)
        {
            var o = Numbers(own?[name]) ?? plain(name);
            var s = Numbers(style?[name]) ?? (over ? o : plain(name));
            if (o == null && s == null) continue;
            o ??= s!; s ??= o;
            if (o.Length != s.Length) o = s;
            ends[name] = (o, s, whole);
        }
        var r = new JObject();
        foreach (var (name, e) in ends)
        {
            if (a <= 0f || a >= 1f || e.whole) { r[name] = Token(a >= 0.5f ? e.s : e.o); continue; }
            var v = new double[e.o.Length];
            for (var k = 0; k < v.Length; k++) v[k] = e.o[k] + (e.s[k] - e.o[k]) * a;
            r[name] = Token(v);
        }
        if (a > 0f && a < 1f)
            foreach (var w in Wheels)
            {
                if (!ends.TryGetValue(w + "Hue", out var h) || !ends.TryGetValue(w + "Sat", out var s)) continue;
                if (h.o.Length != 1 || s.o.Length != 1) continue;
                var (hue, sat) = Wheel(h.o[0], s.o[0], h.s[0], s.s[0], a);
                r[w + "Hue"] = new JValue(hue); r[w + "Sat"] = new JValue(sat);
            }
        return r;
    }

    public static (double hue, double sat) Wheel(double h0, double s0, double h1, double s1, float a)
    {
        const double d = Math.PI / 180;
        double x = s0 * Math.Cos(h0 * d) * (1 - a) + s1 * Math.Cos(h1 * d) * a, y = s0 * Math.Sin(h0 * d) * (1 - a) + s1 * Math.Sin(h1 * d) * a;
        var sat = Math.Sqrt(x * x + y * y);
        if (sat < 1e-6) return (h1, 0);
        var hue = Math.Atan2(y, x) / d;
        return (hue < 0 ? hue + 360 : hue, sat);
    }

    /// <summary>A place that holds a LUT.</summary>
    public static (string file, double strength) Lut(string ownFile, double ownStrength, string styleFile, double styleStrength, float a)
    {
        if (a <= 0f) return (ownFile, ownStrength);
        if (a >= 1f) return (styleFile, styleStrength);
        if (string.Equals(ownFile, styleFile, StringComparison.OrdinalIgnoreCase)) return (ownFile, ownStrength + (styleStrength - ownStrength) * a);
        return styleFile.Length == 0 ? (ownFile, ownStrength * (1 - a)) : (styleFile, styleStrength * a);
    }
}
