using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Lightwarden;

// (plugin 1.116) What ReShade's API doesn't give: each of our effects' default values (for "Reset to default"), its techniques (to
// switch on an effect ReShade skipped: "Load only enabled effects" leaves it without techniques or uniforms) and its compile-time
// options with their defaults. Read from the .fx file itself: found through ReShade.ini's EffectSearchPaths (relative to the game
// folder) or reshade-shaders\Shaders, parsed once per change of the file. Only our own effects' plain style is understood:
// "uniform <type> <name> < annotations > = <value>;", function-like macros that declare uniforms (Grade's LWG_MIX, LWG_WHEEL) expanded
// once, "#ifndef X / #define X v" options. A value that can't be read leaves that control out of the reset (said in the section).
internal static class FxDefaults
{
    public sealed class Info
    {
        public string Path = "";
        public DateTime Stamp;
        public readonly Dictionary<string, float[]> Defaults = new(StringComparer.Ordinal);   // name -> values (bools as 0/1)
        public readonly List<string> Techniques = new();
        public readonly List<(string name, string value)> Options = new();
    }

    // (review) everything that touches the disk runs on a worker, never on the draw thread: Get() returns what is cached and asks
    // for a refresh at most every 10 s per file (ReShade.ini read, the folders searched, the file's time checked and parsed again
    // only when it changed). Files are opened with every kind of sharing, so ReShade's own saves never fail because of a read here.
    private sealed class Entry { public Info? Info; public bool Searched; public long Checked = long.MinValue; public bool Running; }
    private static readonly object sync = new();
    private static readonly Dictionary<string, Entry> entries = new(StringComparer.OrdinalIgnoreCase);
    private const long RefreshMs = 10000;

    public static string GameDir
    {
        get
        {
            try { var exe = Process.GetCurrentProcess().MainModule?.FileName; if (exe != null) return Path.GetDirectoryName(exe) ?? ""; }
            catch { /* below */ }
            return AppContext.BaseDirectory;
        }
    }

    public static string ReadShared(string path)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var r = new StreamReader(fs, Encoding.UTF8, true);
        return r.ReadToEnd();
    }

    // the folders ReShade searches for effects (its ini's EffectSearchPaths, "\**" meaning with subfolders)
    public static List<(string dir, bool deep)> SearchPaths()
    {
        var game = GameDir;
        var list = new List<(string, bool)>();
        try
        {
            var ini = Path.Combine(game, "ReShade.ini");
            if (File.Exists(ini))
                foreach (var raw in ReadShared(ini).Split('\n'))
                {
                    var line = raw.Trim();
                    if (!line.StartsWith("EffectSearchPaths=", StringComparison.OrdinalIgnoreCase)) continue;
                    foreach (var part0 in line[18..].Split(','))
                    {
                        var part = part0.Trim().Trim('"');
                        if (part.Length == 0) continue;
                        var deep = part.EndsWith("**");
                        part = part.TrimEnd('*').TrimEnd('\\', '/');
                        var full = Path.IsPathRooted(part) ? part : Path.GetFullPath(Path.Combine(game, part));
                        list.Add((full, deep));
                    }
                }
        }
        catch { /* the default below */ }
        list.Add((Path.Combine(game, "reshade-shaders", "Shaders"), true));
        return list;
    }

    // the effect's file (null: not found); on the worker only
    private static string? FindNow(string file)
    {
        foreach (var (dir, deep) in SearchPaths())
        {
            try
            {
                if (!Directory.Exists(dir)) continue;
                var direct = Path.Combine(dir, file);
                if (File.Exists(direct)) return direct;
                if (deep)
                {
                    var hit = Directory.EnumerateFiles(dir, file, new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 4, IgnoreInaccessible = true }).FirstOrDefault();
                    if (hit != null) return hit;
                }
            }
            catch { /* next folder */ }
        }
        return null;
    }

    private static void Refresh(string file, Info? old)
    {
        Info? info = null;
        try
        {
            var path = FindNow(file);
            if (path != null)
            {
                var stamp = File.GetLastWriteTimeUtc(path);
                if (old != null && old.Path == path && old.Stamp == stamp) info = old;
                else
                {
                    info = Parse(ReadShared(path));
                    info.Path = path; info.Stamp = stamp;
                }
            }
        }
        catch { info = old; }
        lock (sync)
        {
            var e = entries[file];
            e.Info = info; e.Searched = true; e.Running = false; e.Checked = Environment.TickCount64;
        }
    }

    // what is known of the effect's file (null: not found, or not looked for yet); never waits for the disk
    public static Info? Get(string file)
    {
        lock (sync)
        {
            if (!entries.TryGetValue(file, out var e)) entries[file] = e = new Entry();
            var now = Environment.TickCount64;
            if (!e.Running && (e.Checked == long.MinValue || now - e.Checked >= RefreshMs))
            {
                e.Running = true;
                var old = e.Info;
                System.Threading.Tasks.Task.Run(() => Refresh(file, old));
            }
            return e.Info;
        }
    }
    // ---- ReShade's own Auto Save (ReShade.ini [OVERLAY] AutoSavePreset; ReShade's default is on): read on the worker, again when the
    // file's time changes (checked at most every 2 s, also on the worker). null until read once.
    private static bool? autoSave;
    private static DateTime iniStamp = DateTime.MinValue;
    private static long iniChecked = long.MinValue;
    private static bool iniRunning;

    public static bool? AutoSave
    {
        get
        {
            lock (sync)
            {
                var now = Environment.TickCount64;
                if (!iniRunning && (iniChecked == long.MinValue || now - iniChecked >= 2000))
                {
                    iniRunning = true;
                    System.Threading.Tasks.Task.Run(RefreshIni);
                }
                return autoSave;
            }
        }
    }

    private static void RefreshIni()
    {
        bool? v = null;
        var stamp = DateTime.MinValue;
        var changed = false;
        try
        {
            var ini = Path.Combine(GameDir, "ReShade.ini");
            if (File.Exists(ini))
            {
                stamp = File.GetLastWriteTimeUtc(ini);
                lock (sync) changed = stamp != iniStamp || autoSave == null;
                if (changed) v = ParseAutoSave(ReadShared(ini));
            }
            else { changed = true; v = true; }   // (no ReShade.ini: ReShade's default)
        }
        catch { changed = false; }
        lock (sync)
        {
            if (changed) { autoSave = v; iniStamp = stamp; }
            iniChecked = Environment.TickCount64;
            iniRunning = false;
        }
    }

    // [OVERLAY] AutoSavePreset=0/1 (missing: on, ReShade's default)
    public static bool ParseAutoSave(string text)
    {
        var section = "";
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.StartsWith("[") && line.EndsWith("]")) { section = line; continue; }
            if (section == "[OVERLAY]" && line.StartsWith("AutoSavePreset=", StringComparison.Ordinal))
                return line[15..].Trim() != "0";
        }
        return true;
    }

    // whether the effect's file has been looked for at least once
    public static bool Searched(string file) { lock (sync) return entries.TryGetValue(file, out var e) && e.Searched; }

    // ------------------------------------------------------------------ the parse (public for the tests)
    public static Info Parse(string src)
    {
        var info = new Info();
        var text = StripComments(src).Replace("\\\r\n", " ").Replace("\\\n", " ");
        // macros: function-like (for uniforms they declare) and object-like (for values and the options' defaults)
        var funcs = new Dictionary<string, (string[] args, string body)>(StringComparer.Ordinal);
        var objs = new Dictionary<string, string>(StringComparer.Ordinal);
        var lines = text.Split('\n');
        var outText = new StringBuilder();
        string? ifndef = null;
        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (line.StartsWith("#"))
            {
                var m = Regex.Match(line, @"^#\s*define\s+(\w+)\(([^)]*)\)\s*(.*)$");
                if (m.Success)
                {
                    funcs[m.Groups[1].Value] = (m.Groups[2].Value.Split(',').Select(a => a.Trim()).ToArray(), m.Groups[3].Value);
                }
                else if ((m = Regex.Match(line, @"^#\s*define\s+(\w+)\s*(.*)$")).Success)
                {
                    var name = m.Groups[1].Value;
                    var val = m.Groups[2].Value.Trim();
                    if (!objs.ContainsKey(name)) objs[name] = val;
                    if (ifndef == name && !info.Options.Any(o => o.name == name)) info.Options.Add((name, val));
                }
                var n = Regex.Match(line, @"^#\s*ifndef\s+(\w+)");
                ifndef = n.Success ? n.Groups[1].Value : null;
                continue;
            }
            ifndef = null;
            outText.Append(raw).Append('\n');
        }
        var body = Expand(outText.ToString(), funcs);
        foreach (Match m in Regex.Matches(body, @"\btechnique\s+(\w+)"))
            if (!info.Techniques.Contains(m.Groups[1].Value)) info.Techniques.Add(m.Groups[1].Value);
        // uniform declarations
        var i = 0;
        while ((i = IndexOfWord(body, "uniform", i)) >= 0)
        {
            var p = i + 7;
            var type = Word(body, ref p);
            var name = Word(body, ref p);
            if (type.Length == 0 || name.Length == 0) { i = p; continue; }
            SkipWs(body, ref p);
            if (p < body.Length && body[p] == '<') p = SkipAnnotations(body, p);
            SkipWs(body, ref p);
            if (p < body.Length && body[p] == '=')
            {
                var end = p + 1;
                var depth = 0;
                while (end < body.Length && !(body[end] == ';' && depth == 0)) { if (body[end] == '(') depth++; else if (body[end] == ')') depth--; end++; }
                var init = body.Substring(p + 1, Math.Max(0, end - p - 1)).Trim();
                var v = Values(init, objs);
                if (v != null) info.Defaults[name] = v;
                p = end;
            }
            i = p;
        }
        return info;
    }

    private static string StripComments(string s)
    {
        var sb = new StringBuilder(s.Length);
        for (var i = 0; i < s.Length; i++)
        {
            var c = s[i];
            if (c == '"')
            {
                var j = i + 1;
                while (j < s.Length && s[j] != '"') { if (s[j] == '\\') j++; j++; }
                sb.Append(s, i, Math.Min(j + 1, s.Length) - i);
                i = j;
                continue;
            }
            if (c == '/' && i + 1 < s.Length && s[i + 1] == '/') { while (i < s.Length && s[i] != '\n') i++; if (i < s.Length) sb.Append('\n'); continue; }
            if (c == '/' && i + 1 < s.Length && s[i + 1] == '*')
            {
                var j = s.IndexOf("*/", i + 2, StringComparison.Ordinal);
                var chunk = j < 0 ? s[i..] : s[i..(j + 2)];
                foreach (var ch in chunk) if (ch == '\n') sb.Append('\n');
                i = j < 0 ? s.Length : j + 1;
                continue;
            }
            sb.Append(c);
        }
        return sb.ToString();
    }

    // function-like macros at the top level expanded (twice: one may call another)
    private static string Expand(string s, Dictionary<string, (string[] args, string body)> funcs)
    {
        for (var pass = 0; pass < 2 && funcs.Count > 0; pass++)
        {
            var sb = new StringBuilder(s.Length);
            var i = 0;
            while (i < s.Length)
            {
                if ((char.IsLetter(s[i]) || s[i] == '_') && (i == 0 || !(char.IsLetterOrDigit(s[i - 1]) || s[i - 1] == '_')))
                {
                    var j = i;
                    while (j < s.Length && (char.IsLetterOrDigit(s[j]) || s[j] == '_')) j++;
                    var word = s[i..j];
                    var k = j;
                    while (k < s.Length && (s[k] == ' ' || s[k] == '\t')) k++;
                    if (funcs.TryGetValue(word, out var f) && k < s.Length && s[k] == '(')
                    {
                        var args = new List<string>();
                        var depth = 0; var start = k + 1; var q = k + 1; var inStr = false;
                        for (; q < s.Length; q++)
                        {
                            var c = s[q];
                            if (inStr) { if (c == '\\') q++; else if (c == '"') inStr = false; continue; }
                            if (c == '"') inStr = true;
                            else if (c == '(') depth++;
                            else if (c == ')') { if (depth == 0) break; depth--; }
                            else if (c == ',' && depth == 0) { args.Add(s[start..q].Trim()); start = q + 1; }
                        }
                        if (q < s.Length)
                        {
                            args.Add(s[start..q].Trim());
                            var body = f.body;
                            for (var a = 0; a < f.args.Length && a < args.Count; a++)
                                body = Regex.Replace(body, @"\b" + Regex.Escape(f.args[a]) + @"\b", args[a].Replace("$", "$$"));
                            body = Regex.Replace(body, @"\s*##\s*", "");
                            sb.Append(' ').Append(body).Append(' ');
                            i = q + 1;
                            continue;
                        }
                    }
                    sb.Append(word);
                    i = j;
                    continue;
                }
                sb.Append(s[i]);
                i++;
            }
            s = sb.ToString();
        }
        return s;
    }

    private static int IndexOfWord(string s, string w, int from)
    {
        while (true)
        {
            var i = s.IndexOf(w, from, StringComparison.Ordinal);
            if (i < 0) return -1;
            var before = i == 0 || !(char.IsLetterOrDigit(s[i - 1]) || s[i - 1] == '_');
            var after = i + w.Length >= s.Length || !(char.IsLetterOrDigit(s[i + w.Length]) || s[i + w.Length] == '_');
            if (before && after) return i;
            from = i + w.Length;
        }
    }
    private static void SkipWs(string s, ref int p) { while (p < s.Length && char.IsWhiteSpace(s[p])) p++; }
    private static string Word(string s, ref int p)
    {
        SkipWs(s, ref p);
        var a = p;
        while (p < s.Length && (char.IsLetterOrDigit(s[p]) || s[p] == '_')) p++;
        return s[a..p];
    }
    // past the annotation block's '>' (strings may hold '<' or '>')
    private static int SkipAnnotations(string s, int p)
    {
        var inStr = false;
        for (var i = p + 1; i < s.Length; i++)
        {
            var c = s[i];
            if (inStr) { if (c == '\\') i++; else if (c == '"') inStr = false; continue; }
            if (c == '"') inStr = true;
            else if (c == '>') return i + 1;
        }
        return s.Length;
    }

    // "0.5", "-4.0", "true", "float3(1.0, 0.12, 0.03)", "LWMB_TILE", "1.0 / 3.0"
    public static float[]? Values(string init, Dictionary<string, string> objs)
    {
        var s = init.Trim();
        var m = Regex.Match(s, @"^(?:float|int|uint|bool)[1-4]?\s*\((.*)\)$", RegexOptions.Singleline);
        if (m.Success) s = m.Groups[1].Value;
        var parts = SplitTop(s);
        var outv = new float[parts.Count];
        for (var k = 0; k < parts.Count; k++)
        {
            var v = Eval(parts[k], objs, 0);
            if (v == null) return null;
            outv[k] = v.Value;
        }
        return outv.Length is >= 1 and <= 4 ? outv : null;
    }
    private static List<string> SplitTop(string s)
    {
        var list = new List<string>();
        var depth = 0; var start = 0;
        for (var i = 0; i < s.Length; i++)
        {
            if (s[i] == '(') depth++;
            else if (s[i] == ')') depth--;
            else if (s[i] == ',' && depth == 0) { list.Add(s[start..i].Trim()); start = i + 1; }
        }
        list.Add(s[start..].Trim());
        return list;
    }
    // a small evaluator: numbers, true/false, object macros, + - * / and brackets
    private static float? Eval(string e, Dictionary<string, string> objs, int depth)
    {
        if (depth > 8) return null;
        var p = 0;
        float? Expr()
        {
            var a = Term(); if (a == null) return null;
            while (true)
            {
                Ws();
                if (p < e.Length && (e[p] == '+' || e[p] == '-')) { var op = e[p++]; var b = Term(); if (b == null) return null; a = op == '+' ? a + b : a - b; }
                else return a;
            }
        }
        float? Term()
        {
            var a = Unary(); if (a == null) return null;
            while (true)
            {
                Ws();
                if (p < e.Length && (e[p] == '*' || e[p] == '/')) { var op = e[p++]; var b = Unary(); if (b == null) return null; a = op == '*' ? a * b : a / b; }
                else return a;
            }
        }
        float? Unary()
        {
            Ws();
            if (p < e.Length && e[p] == '-') { p++; var v = Unary(); return v == null ? null : -v; }
            if (p < e.Length && e[p] == '+') { p++; return Unary(); }
            if (p < e.Length && e[p] == '(') { p++; var v = Expr(); Ws(); if (p < e.Length && e[p] == ')') p++; return v; }
            var a = p;
            if (p < e.Length && (char.IsDigit(e[p]) || e[p] == '.'))
            {
                while (p < e.Length && (char.IsDigit(e[p]) || e[p] == '.' || e[p] == 'e' || e[p] == 'E' || ((e[p] == '-' || e[p] == '+') && p > a && (e[p - 1] == 'e' || e[p - 1] == 'E')))) p++;
                var num = e[a..p];
                while (p < e.Length && (e[p] == 'f' || e[p] == 'F' || e[p] == 'u' || e[p] == 'U')) p++;
                return float.TryParse(num, NumberStyles.Float, CultureInfo.InvariantCulture, out var f) ? f : null;
            }
            while (p < e.Length && (char.IsLetterOrDigit(e[p]) || e[p] == '_')) p++;
            var w = e[a..p];
            if (w == "true") return 1f;
            if (w == "false") return 0f;
            if (w.Length > 0 && objs.TryGetValue(w, out var def)) return Eval(def, objs, depth + 1);
            return null;
        }
        void Ws() { while (p < e.Length && char.IsWhiteSpace(e[p])) p++; }
        var r = Expr();
        Ws();
        return p == e.Length ? r : null;
    }
}
