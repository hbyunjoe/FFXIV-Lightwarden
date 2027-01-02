using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Lightwarden;

internal sealed class PresetException : Exception
{
    public PresetException(string message) : base(message) { }
}

internal sealed class PresetPicture
{
    public string Name = "";
    public string Where = "";
    public long Bytes;
    public string Sha256 = "";
    [JsonIgnore] public byte[]? Data;
}

internal sealed class Preset
{
    public const int FormatNow = 1;
    public int Format = FormatNow;
    public string Name = "", Description = "", WrittenBy = "";
    public bool Performance;
    public bool PictureOnly;
    public JObject Settings = new();
    public JObject Machine = new();
    public JObject? Zones;
    public JObject? Reshade;
    public JObject? Quality;
    public List<PresetPicture> Pictures = new();
}

internal sealed class PresetMachineItem
{
    public string Name = "";
    public PresetFields.Kind Kind;
    public string Now = "", Then = "";
    public bool Tick;
}

internal sealed class PresetPlan
{
    public Preset Preset = new();
    public int LookChanges;
    public readonly List<string> LookNames = new();
    public readonly List<PresetMachineItem> Machine = new();
    public int MachineSame;
    public bool LookTick = true;
    public bool HasZones;
    public int ZoneEntries, ZonePlaces, ZoneNew, ZoneOther;
    public bool ZonesTick;
    public bool QualityTick;
    public readonly List<string> Notes = new();
}

/// <summary>What an update of the Default look's light edits came to (LightsFollow.cs).</summary>
internal sealed class LightsMerge
{
    public string From = "";
    public int Added, Changed, Removed;
    public int Kept;
    public JObject Undo = new();
}

internal static class PresetCore
{
    public const string Extension = ".lwpreset";
    public const string JsonEntry = "preset.json";
    public const string TextPrefix = "LWPRESET1:";
    private const long MaxJsonBytes = 32L << 20, MaxPictureBytes = 64L << 20;
    private const int MaxPictures = 16;
    private static readonly string[] PictureTypes = { ".png", ".jpg", ".jpeg", ".bmp", ".dds", ".cube" };

    private static readonly JsonSerializer Ser = JsonSerializer.Create(new JsonSerializerSettings
    {
        Culture = CultureInfo.InvariantCulture,
        FloatFormatHandling = FloatFormatHandling.String,
        ObjectCreationHandling = ObjectCreationHandling.Replace,
    });

    public static IEnumerable<FieldInfo> Fields(object cfg) =>
        cfg.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance).Where(f => !f.IsInitOnly && !f.IsLiteral);

    private static JToken ToToken(object? v) => v == null ? JValue.CreateNull() : JToken.FromObject(v, Ser);

    /// <summary>Every setting as it is now, by name (state included: the caller picks by kind).</summary>
    public static JObject Snapshot(object cfg)
    {
        var o = new JObject();
        foreach (var f in Fields(cfg)) o[f.Name] = ToToken(f.GetValue(cfg));
        return o;
    }

    private static bool Same(JToken? a, JToken? b) => JToken.DeepEquals(a ?? JValue.CreateNull(), b ?? JValue.CreateNull());

    private static JToken Norm(FieldInfo f, JToken? t)
    {
        if (t == null || t.Type == JTokenType.Null) return JValue.CreateNull();
        try { return ToToken(t.ToObject(f.FieldType, Ser)); } catch { return t; }
    }

    private static bool TrySet(object cfg, FieldInfo f, JToken value, out string why)
    {
        why = "";
        try
        {
            var v = value.Type == JTokenType.Null ? null : value.ToObject(f.FieldType, Ser);
            if (v == null && f.FieldType.IsValueType) { why = "no value"; return false; }
            var cur = f.GetValue(cfg);
            if (v is Array na && cur is Array ca && na.Length == ca.Length && !ReferenceEquals(na, ca)) { Array.Copy(na, ca, na.Length); return true; }
            if (v is System.Collections.IDictionary nd && cur is System.Collections.IDictionary cd && !cd.IsReadOnly && !ReferenceEquals(nd, cd))
            {
                cd.Clear();
                foreach (System.Collections.DictionaryEntry e in nd) cd[e.Key] = e.Value;
                return true;
            }
            if (v is System.Collections.IList nl && cur is System.Collections.IList cl && !cl.IsFixedSize && !cl.IsReadOnly && !ReferenceEquals(nl, cl))
            {
                cl.Clear();
                foreach (var x in nl) cl.Add(x);
                return true;
            }
            f.SetValue(cfg, v);
            return true;
        }
        catch (Exception e) { why = e.GetType().Name; return false; }
    }

    /// <summary>A preset of what holds.</summary>
    public static Preset Capture(object cfg, object defaults, string name, string description, bool performance, bool zones, string writtenBy)
    {
        var p = new Preset { Name = name, Description = description, Performance = performance, WrittenBy = writtenBy };
        if (zones) p.Zones = new JObject();
        var def = Snapshot(defaults);
        foreach (var f in Fields(cfg).OrderBy(x => x.Name, StringComparer.Ordinal))
        {
            var kind = PresetFields.Of(f.Name);
            if (kind == PresetFields.Kind.State) continue;
            var now = ToToken(f.GetValue(cfg));
            if (Same(now, def[f.Name]) && kind != PresetFields.Kind.Perf) continue;
            if (kind == PresetFields.Kind.Zone) { if (zones) p.Zones![f.Name] = now; }
            else if (PresetFields.IsMachine(kind)) p.Machine[f.Name] = now;
            else p.Settings[f.Name] = now;
        }
        return p;
    }

    public static string ToJson(Preset p, bool indented = true)
    {
        var o = new JObject
        {
            ["lightwardenPreset"] = p.Format,
            ["name"] = p.Name,
            ["description"] = p.Description,
            ["performance"] = p.Performance,
            ["pictureOnly"] = p.PictureOnly,
            ["writtenBy"] = p.WrittenBy,
            ["settings"] = p.Settings,
            ["thisMachine"] = p.Machine,
        };
        if (p.Zones != null) o["zoneEdits"] = p.Zones;
        if (p.Reshade != null) o["reshade"] = p.Reshade;
        if (p.Quality != null) o["quality"] = p.Quality;
        var pics = new JArray();
        foreach (var x in p.Pictures)
            pics.Add(new JObject { ["name"] = x.Name, ["where"] = x.Where, ["bytes"] = x.Bytes, ["sha256"] = x.Sha256 });
        o["pictures"] = pics;
        return o.ToString(indented ? Formatting.Indented : Formatting.None);
    }

    /// <summary>Reads a preset's JSON.</summary>
    public static Preset FromJson(string json)
    {
        JObject o;
        try
        {
            using var r = new JsonTextReader(new StringReader(json)) { DateParseHandling = DateParseHandling.None, MaxDepth = 32 };
            o = JObject.Load(r);
            while (r.Read()) if (r.TokenType != JsonToken.Comment) throw new PresetException("The file has text after the preset's end.");
        }
        catch (PresetException) { throw; }
        catch (Exception) { throw new PresetException("The preset's text is damaged (it isn't complete JSON)."); }

        var fmt = o["lightwardenPreset"];
        if (fmt == null || fmt.Type != JTokenType.Integer) throw new PresetException("This isn't a Lightwarden preset (no \"lightwardenPreset\" line).");
        var p = new Preset { Format = fmt.Value<int>() };
        if (p.Format < 1) throw new PresetException("This isn't a Lightwarden preset (its format number is " + p.Format + ").");
        p.Name = Str(o, "name");
        p.Description = Str(o, "description");
        p.WrittenBy = Str(o, "writtenBy");
        p.Performance = o["performance"] is JValue { Type: JTokenType.Boolean } b && b.Value<bool>();
        p.PictureOnly = o["pictureOnly"] is JValue { Type: JTokenType.Boolean } po && po.Value<bool>();
        p.Settings = Obj(o, "settings", true)!;
        if (p.Settings["LeavesAmount"] == null && p.Settings["LeavesStrength"] is JValue { Type: JTokenType.Float or JTokenType.Integer } ls)
        {
            var was = ls.Value<double>();
            if (double.IsFinite(was) && Math.Abs(was - 2.34) > 0.005 && Math.Abs(was - 0.48) > 0.005) p.Settings["LeavesAmount"] = Math.Round(Math.Clamp(was / 2.34, 0.0, 3.0), 3);
        }
        p.Machine = Obj(o, "thisMachine", false) ?? new JObject();
        p.Zones = Obj(o, "zoneEdits", false);
        p.Reshade = Obj(o, "reshade", false);
        p.Quality = Obj(o, "quality", false);
        if (o["pictures"] is JArray a)
        {
            if (a.Count > MaxPictures) throw new PresetException("The preset names too many pictures (" + a.Count + ").");
            foreach (var t in a)
            {
                if (t is not JObject j) throw new PresetException("The preset's list of pictures is damaged.");
                var pic = new PresetPicture { Name = Str(j, "name"), Where = Str(j, "where"), Sha256 = Str(j, "sha256").ToLowerInvariant() };
                pic.Bytes = j["bytes"] is JValue { Type: JTokenType.Integer } n ? n.Value<long>() : 0;
                if (!GoodPictureName(pic.Name) || (pic.Where != "textures" && pic.Where != "luts") || pic.Bytes < 0 || pic.Bytes > MaxPictureBytes)
                    throw new PresetException("The preset names a picture this version won't take (\"" + Short(pic.Name) + "\").");
                p.Pictures.Add(pic);
            }
        }
        else if (o["pictures"] != null) throw new PresetException("The preset's list of pictures is damaged.");
        return p;

        static string Str(JObject j, string k) => j[k] is JValue { Type: JTokenType.String } v ? v.Value<string>() ?? "" : "";
        static JObject? Obj(JObject j, string k, bool needed)
        {
            var t = j[k];
            if (t is JObject x) return x;
            if (t != null && t.Type != JTokenType.Null) throw new PresetException("The preset's \"" + k + "\" part is damaged.");
            if (needed) throw new PresetException("The preset has no \"" + k + "\" part.");
            return null;
        }
    }

    private static string Short(string s) => s.Length <= 60 ? s : s[..60] + "...";

    /// <summary>A picture's name as a preset may carry it.</summary>
    public static bool GoodPictureName(string n)
    {
        if (string.IsNullOrWhiteSpace(n) || n.Length > 120 || n != n.Trim() || n.EndsWith('.')) return false;
        if (n.IndexOfAny(new[] { '/', '\\', ':', '*', '?', '"', '<', '>', '|' }) >= 0 || n.Contains("..") || n.Any(ch => ch < 32)) return false;
        var ext = Path.GetExtension(n).ToLowerInvariant();
        return PictureTypes.Contains(ext);
    }

    public static string Sha256Of(byte[] data) => Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();

    public static string ToText(Preset p)
    {
        var raw = Encoding.UTF8.GetBytes(ToJson(p, false));
        using var ms = new MemoryStream();
        using (var z = new DeflateStream(ms, CompressionLevel.Optimal, true)) z.Write(raw, 0, raw.Length);
        return TextPrefix + Convert.ToBase64String(ms.ToArray());
    }

    public static Preset FromText(string text)
    {
        var t = (text ?? "").Trim();
        if (t.Length == 0) throw new PresetException("The clipboard is empty.");
        if (t.StartsWith('{')) return Named(FromJson(t));
        if (!t.StartsWith(TextPrefix, StringComparison.Ordinal)) throw new PresetException("The clipboard doesn't hold a Lightwarden preset.");
        byte[] raw;
        try
        {
            var packed = Convert.FromBase64String(new string(t[TextPrefix.Length..].Where(ch => !char.IsWhiteSpace(ch)).ToArray()));
            using var z = new DeflateStream(new MemoryStream(packed), CompressionMode.Decompress);
            using var outp = new MemoryStream();
            var buf = new byte[65536];
            int n;
            while ((n = z.Read(buf, 0, buf.Length)) > 0)
            {
                outp.Write(buf, 0, n);
                if (outp.Length > MaxJsonBytes) throw new PresetException("The pasted preset is too large.");
            }
            raw = outp.ToArray();
        }
        catch (PresetException) { throw; }
        catch (Exception) { throw new PresetException("The pasted preset is damaged (part of it is missing?)."); }
        return Named(FromJson(Encoding.UTF8.GetString(raw)));

        static Preset Named(Preset p) { foreach (var x in p.Pictures) x.Data = null; return p; }
    }

    /// <summary>Writes the preset to (through a temporary file beside it, so a failed write leaves the old file as it was).</summary>
    public static void WriteFile(string path, Preset p)
    {
        foreach (var x in p.Pictures)
        {
            if (!GoodPictureName(x.Name)) throw new PresetException("A picture's name can't go into a preset (\"" + Short(x.Name) + "\").");
            if (x.Data != null) { x.Bytes = x.Data.Length; x.Sha256 = Sha256Of(x.Data); }
        }
        var tmp = path + ".tmp";
        try
        {
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                var e = zip.CreateEntry(JsonEntry, CompressionLevel.Optimal);
                using (var w = new StreamWriter(e.Open(), new UTF8Encoding(false))) w.Write(ToJson(p));
                foreach (var x in p.Pictures)
                {
                    if (x.Data == null) continue;
                    var pe = zip.CreateEntry("pictures/" + x.Where + "/" + x.Name, CompressionLevel.Optimal);
                    using var s = pe.Open();
                    s.Write(x.Data, 0, x.Data.Length);
                }
            }
            File.Move(tmp, path, true);
        }
        catch
        {
            try { if (File.Exists(tmp)) File.Delete(tmp); } catch {   }
            throw;
        }
    }

    /// <summary>Reads a .lwpreset file whole, pictures included, checking every picture against the size and hash the preset names.</summary>
    public static Preset ReadFile(string path, bool withPictures = true)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            return ReadStream(fs, withPictures);
        }
        catch (PresetException) { throw; }
        catch (InvalidDataException) { throw new PresetException("The file is damaged (it isn't a complete preset file)."); }
        catch (IOException e) { throw new PresetException("The file can't be read (" + e.GetType().Name + ")."); }
        catch (UnauthorizedAccessException) { throw new PresetException("The file can't be read (no permission)."); }
    }

    public static Preset ReadStream(Stream fs, bool withPictures = true)
    {
        try
        {
            using var zip = new ZipArchive(fs, ZipArchiveMode.Read, true);
            var je = zip.GetEntry(JsonEntry) ?? throw new PresetException("This isn't a Lightwarden preset (no preset.json inside).");
            if (je.Length > MaxJsonBytes) throw new PresetException("The preset's settings part is too large.");
            var p = FromJson(Encoding.UTF8.GetString(ReadAll(je, MaxJsonBytes)));
            foreach (var x in p.Pictures)
            {
                var pe = zip.GetEntry("pictures/" + x.Where + "/" + x.Name);
                if (pe == null) { x.Data = null; continue; }
                if (pe.Length != x.Bytes) throw new PresetException("The file is damaged (the picture \"" + Short(x.Name) + "\" has the wrong size).");
                if (!withPictures) continue;
                var data = ReadAll(pe, MaxPictureBytes);
                if (data.Length != x.Bytes || Sha256Of(data) != x.Sha256)
                    throw new PresetException("The file is damaged (the picture \"" + Short(x.Name) + "\" doesn't match what the preset names).");
                x.Data = data;
            }
            return p;
        }
        catch (PresetException) { throw; }
        catch (InvalidDataException) { throw new PresetException("The file is damaged (it isn't a complete preset file)."); }
    }

    private static byte[] ReadAll(ZipArchiveEntry e, long max)
    {
        using var s = e.Open();
        using var ms = new MemoryStream();
        var buf = new byte[65536];
        int n;
        while ((n = s.Read(buf, 0, buf.Length)) > 0)
        {
            ms.Write(buf, 0, n);
            if (ms.Length > max) throw new PresetException("The file is damaged (a part of it is larger than it says).");
        }
        return ms.ToArray();
    }

    /// <summary>A name safe as a file's.</summary>
    public static string FileNameFor(string name)
    {
        var sb = new StringBuilder();
        foreach (var ch in (name ?? "").Trim())
            sb.Append(ch < 32 || "/\\:*?\"<>|".IndexOf(ch) >= 0 ? '_' : ch);
        var s = sb.ToString().Trim().TrimEnd('.');
        if (s.Length > 80) s = s[..80].Trim();
        if (s.Length == 0) s = "Preset";
        string[] reserved = { "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "LPT1", "LPT2", "LPT3" };
        if (reserved.Contains(s.ToUpperInvariant())) s = "_" + s;
        return s;
    }

    private static string Show(JToken? t)
    {
        if (t == null || t.Type == JTokenType.Null) return "none";
        if (t is JValue v)
        {
            if (v.Type == JTokenType.Boolean) return v.Value<bool>() ? "on" : "off";
            if (v.Type == JTokenType.Float) return Convert.ToDouble(v.Value, CultureInfo.InvariantCulture).ToString("0.###", CultureInfo.InvariantCulture);
            var s = v.ToString(CultureInfo.InvariantCulture);
            return s.Length > 40 ? s[..40] + "..." : s;
        }
        return t is JContainer c ? c.Count + " entries" : t.ToString();
    }

    /// <summary>What loading would do to.</summary>
    public static PresetPlan Plan(Preset p, object cfg, object defaults)
    {
        var plan = new PresetPlan { Preset = p };
        if (p.Format > Preset.FormatNow)
            plan.Notes.Add("Written by a newer Lightwarden (" + (p.WrittenBy.Length > 0 ? p.WrittenBy : "format " + p.Format) + "): what this version doesn't know is skipped.");
        var fields = Fields(cfg).ToDictionary(f => f.Name, StringComparer.Ordinal);
        var def = Snapshot(defaults);
        var unknown = new List<string>();

        foreach (var f in fields.Values.OrderBy(x => x.Name, StringComparer.Ordinal))
        {
            if (PresetFields.Of(f.Name) != PresetFields.Kind.Look) continue;
            var target = p.Settings[f.Name] != null ? Norm(f, p.Settings[f.Name]) : def[f.Name];
            if (!Same(ToToken(f.GetValue(cfg)), target)) { plan.LookChanges++; plan.LookNames.Add(f.Name); }
        }
        foreach (var kv in p.Settings)
        {
            if (!fields.ContainsKey(kv.Key)) unknown.Add(kv.Key);
            else if (PresetFields.Of(kv.Key) is not (PresetFields.Kind.Look or PresetFields.Kind.State))
                plan.Notes.Add("\"" + kv.Key + "\" is a setting of this machine here: left as it is.");
        }

        foreach (var kv in p.Machine)
        {
            if (!fields.TryGetValue(kv.Key, out var f)) { unknown.Add(kv.Key); continue; }
            var kind = PresetFields.Of(kv.Key);
            if (kind == PresetFields.Kind.State || kind == PresetFields.Kind.Zone) continue;
            if (kind == PresetFields.Kind.Look) kind = PresetFields.Kind.Debug;
            var now = ToToken(f.GetValue(cfg));
            if (Same(now, Norm(f, kv.Value))) { plan.MachineSame++; continue; }
            plan.Machine.Add(new PresetMachineItem
            {
                Name = kv.Key, Kind = kind, Now = Show(now), Then = Show(kv.Value),
                Tick = p.Performance && kind == PresetFields.Kind.Perf,
            });
        }
        plan.Machine.Sort((a, b) => a.Kind != b.Kind ? a.Kind.CompareTo(b.Kind) : string.CompareOrdinal(a.Name, b.Name));

        if (p.Zones != null)
        {
            var places = new HashSet<string>(StringComparer.Ordinal);
            foreach (var kv in p.Zones)
            {
                if (!fields.TryGetValue(kv.Key, out var f)) { unknown.Add(kv.Key); continue; }
                if (PresetFields.Of(kv.Key) != PresetFields.Kind.Zone) continue;
                plan.HasZones = true;
                var theirs = Norm(f, kv.Value);
                var mine = ToToken(f.GetValue(cfg));
                if (theirs is not JObject to) { plan.ZoneEntries++; if (!Same(mine, theirs)) plan.ZoneOther++; continue; }
                plan.ZoneEntries += to.Count;
                foreach (var e in to)
                {
                    places.Add(e.Key.Split('|')[0]);
                    if ((mine as JObject)?[e.Key] is not { } had) plan.ZoneNew++;
                    else if (!Same(had, e.Value)) plan.ZoneOther++;
                }
            }
            plan.ZonePlaces = places.Count;
        }
        if (unknown.Count > 0)
            plan.Notes.Add(unknown.Count + " setting(s) from another version of Lightwarden skipped.");
        return plan;
    }

    /// <summary>Applies the plan to.</summary>
    public static List<string> Apply(PresetPlan plan, object cfg, object defaults)
    {
        var notes = new List<string>();
        var p = plan.Preset;
        var fields = Fields(cfg).ToDictionary(f => f.Name, StringComparer.Ordinal);
        var def = Snapshot(defaults);
        foreach (var f in fields.Values)
        {
            if (!plan.LookTick || PresetFields.Of(f.Name) != PresetFields.Kind.Look) continue;
            var target = p.Settings[f.Name];
            if (target != null && TrySet(cfg, f, target, out _)) continue;
            if (target != null) notes.Add("\"" + f.Name + "\" couldn't be read from the preset: set to its default.");
            TrySet(cfg, f, def[f.Name]!, out _);
        }
        foreach (var m in plan.Machine)
        {
            if (!m.Tick || !fields.TryGetValue(m.Name, out var f)) continue;
            var kind = PresetFields.Of(m.Name);
            if (kind == PresetFields.Kind.State || kind == PresetFields.Kind.Zone) continue;
            if (!TrySet(cfg, f, p.Machine[m.Name]!, out _)) notes.Add("\"" + m.Name + "\" couldn't be read from the preset: left as it is.");
        }
        if (plan.ZonesTick && p.Zones != null)
        {
            foreach (var kv in p.Zones)
            {
                if (!fields.TryGetValue(kv.Key, out var f) || PresetFields.Of(kv.Key) != PresetFields.Kind.Zone) continue;
                var merged = ToToken(f.GetValue(cfg));
                if (merged is JObject mo && kv.Value is JObject po) { foreach (var e in po) mo[e.Key] = e.Value?.DeepClone(); }
                else merged = kv.Value!.DeepClone();
                if (!TrySet(cfg, f, merged, out _)) notes.Add("\"" + kv.Key + "\" couldn't be read from the preset: left as it is.");
            }
        }
        return notes;
    }

    /// <summary>The look back to its defaults (as loading an empty preset).</summary>
    public static PresetPlan PlanDefaults(object cfg, object defaults) =>
        Plan(new Preset { Name = "Lightwarden's defaults", WrittenBy = "" }, cfg, defaults);

    /// <summary>A short hash of the look as it is now.</summary>
    public static string LookHash(object cfg, IReadOnlyDictionary<string, double>? instead = null, string? without = null)
    {
        var o = new JObject();
        foreach (var f in Fields(cfg).OrderBy(x => x.Name, StringComparer.Ordinal))
        {
            if (PresetFields.Of(f.Name) != PresetFields.Kind.Look) continue;
            if (without != null && string.Equals(f.Name, without, StringComparison.Ordinal)) continue;
            var v = f.GetValue(cfg);
            if (instead != null && instead.TryGetValue(f.Name, out var d) && double.IsFinite(d))
                v = f.FieldType == typeof(bool) ? (object)(d >= 0.5) : f.FieldType == typeof(int) ? (object)(int)Math.Round(d)
                    : f.FieldType == typeof(float) ? (object)(float)d : v;
            o[f.Name] = ToToken(v);
        }
        return Sha256Of(Encoding.UTF8.GetBytes(o.ToString(Formatting.None)))[..16];
    }

    /// <summary>The same with several settings left out (a hash kept before they were added: Retired.cs).</summary>
    public static string LookHash(object cfg, IReadOnlyDictionary<string, double>? instead, IReadOnlyCollection<string> without)
    {
        var o = new JObject();
        foreach (var f in Fields(cfg).OrderBy(x => x.Name, StringComparer.Ordinal))
        {
            if (PresetFields.Of(f.Name) != PresetFields.Kind.Look || without.Contains(f.Name)) continue;
            var v = f.GetValue(cfg);
            if (instead != null && instead.TryGetValue(f.Name, out var d) && double.IsFinite(d))
                v = f.FieldType == typeof(bool) ? (object)(d >= 0.5) : f.FieldType == typeof(int) ? (object)(int)Math.Round(d)
                    : f.FieldType == typeof(float) ? (object)(float)d : v;
            o[f.Name] = ToToken(v);
        }
        return Sha256Of(Encoding.UTF8.GetBytes(o.ToString(Formatting.None)))[..16];
    }

    /// <summary>(package 341) A short mark of a text.</summary>
    public static string TextMark(string s) => Sha256Of(Encoding.UTF8.GetBytes(s))[..16];

    /// <summary>(package 341) As LookHash, of what differs from the defaults alone.</summary>
    public static string LookMark(object cfg, object defaults, IReadOnlyDictionary<string, double>? instead)
    {
        var o = new JObject();
        foreach (var f in Fields(cfg).OrderBy(x => x.Name, StringComparer.Ordinal))
        {
            if (PresetFields.Of(f.Name) != PresetFields.Kind.Look) continue;
            var v = f.GetValue(cfg);
            if (instead != null && instead.TryGetValue(f.Name, out var d) && double.IsFinite(d))
                v = f.FieldType == typeof(bool) ? (object)(d >= 0.5) : f.FieldType == typeof(int) ? (object)(int)Math.Round(d)
                    : f.FieldType == typeof(float) ? (object)(float)d : v;
            var t = ToToken(v);
            if (!Same(t, ToToken(f.GetValue(defaults)))) o[f.Name] = t;
        }
        return "2:" + TextMark(o.ToString(Formatting.None));
    }

    /// <summary>Everything a load, a reset or an undo can change, as it is now (state left out), for the undo file.</summary>
    public static JObject UndoCopy(object cfg)
    {
        var o = new JObject();
        foreach (var f in Fields(cfg).OrderBy(x => x.Name, StringComparer.Ordinal))
            if (PresetFields.Of(f.Name) != PresetFields.Kind.State) o[f.Name] = ToToken(f.GetValue(cfg));
        return o;
    }

    /// <summary>Puts back an undo copy.</summary>
    private static Dictionary<string, FieldInfo> ZoneFields(object cfg) =>
        Fields(cfg).Where(f => PresetFields.Of(f.Name) == PresetFields.Kind.Zone).ToDictionary(f => f.Name, StringComparer.Ordinal);
    private static JObject Table(FieldInfo f, JToken? t) => t != null && Norm(f, t) is JObject o ? o : new JObject();

    /// <summary>The Default look's light edits as they are now ( , the release 's) brought in where the player still has them as an earlier look had them; what the player changed, added or took away stays.</summary>
    public static LightsMerge FollowLights(object cfg, JObject now, string nowName, Func<JObject> old, string taken)
    {
        var m = new LightsMerge();
        var fields = ZoneFields(cfg);
        var mine = fields.Values.ToDictionary(f => f.Name, f => Table(f, ToToken(f.GetValue(cfg))), StringComparer.Ordinal);
        var looks = old().Properties().Where(p => p.Value is JObject).Select(p => (name: p.Name, zones: (JObject)p.Value)).ToList();
        looks.Add((nowName, now));
        JObject? from = null;
        var best = 0.5;
        foreach (var (name, zones) in looks)
        {
            if (taken.Length > 0) { if (name == taken) { from = zones; m.From = name; } continue; }
            int all = 0, same = 0;
            foreach (var kv in zones)
            {
                if (!fields.TryGetValue(kv.Key, out var f)) continue;
                foreach (var e in Table(f, kv.Value)) { all++; if (mine[kv.Key][e.Key] is { } had && Same(had, e.Value)) same++; }
            }
            if (all > 0 && same >= best * all) { best = (double)same / all; from = zones; m.From = name; }
        }
        if (from == null) return m;
        foreach (var (name, f) in fields)
        {
            JObject was = Table(f, from[name]), next = Table(f, now[name]), have = mine[name];
            var undo = new JObject();
            foreach (var key in was.Properties().Concat(next.Properties()).Select(p => p.Name).Distinct(StringComparer.Ordinal).ToList())
            {
                JToken? a = was[key], b = next[key], c = have[key];
                if (Same(a, b) || Same(c, b)) continue;
                if (!Same(c, a)) { m.Kept++; continue; }
                undo[key] = new JArray(c?.DeepClone() ?? JValue.CreateNull(), b?.DeepClone() ?? JValue.CreateNull());
                if (b == null) { have.Remove(key); m.Removed++; }
                else { have[key] = b.DeepClone(); if (c == null) m.Added++; else m.Changed++; }
            }
            if (undo.Count == 0) continue;
            if (!TrySet(cfg, f, have, out var why)) throw new InvalidOperationException(name + " couldn't be set (" + why + ")");
            m.Undo[name] = undo;
        }
        return m;
    }

    /// <summary>What FollowLights changed put back, but for what was changed again since.</summary>
    public static int UnfollowLights(object cfg, JObject undo)
    {
        var n = 0;
        var fields = ZoneFields(cfg);
        foreach (var kv in undo)
        {
            if (!fields.TryGetValue(kv.Key, out var f) || kv.Value is not JObject lights) continue;
            var have = Table(f, ToToken(f.GetValue(cfg)));
            JObject Side(int i) => Table(f, new JObject(lights.Properties().Where(p => p.Value is JArray { Count: 2 } two && two[i].Type != JTokenType.Null).Select(p => new JProperty(p.Name, p.Value[i]))));
            JObject was = Side(0), then = Side(1);
            var set = 0;
            foreach (var e in lights)
            {
                if (!Same(have[e.Key], then[e.Key])) continue;
                if (was[e.Key] is { } w) have[e.Key] = w.DeepClone(); else have.Remove(e.Key);
                set++;
            }
            if (set > 0 && TrySet(cfg, f, have, out _)) n += set;
        }
        return n;
    }

    public static List<string> Restore(JObject copy, object cfg)
    {
        var notes = new List<string>();
        var fields = Fields(cfg).ToDictionary(f => f.Name, StringComparer.Ordinal);
        foreach (var kv in copy)
        {
            if (!fields.TryGetValue(kv.Key, out var f) || PresetFields.Of(kv.Key) == PresetFields.Kind.State) continue;
            if (!TrySet(cfg, f, kv.Value ?? JValue.CreateNull(), out _)) notes.Add("\"" + kv.Key + "\" couldn't be put back.");
        }
        return notes;
    }
}
