using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Lightwarden;

/// <summary>Lightwarden.files.json.</summary>
internal sealed class HomeList
{
    public const string FileName = "Lightwarden.files.json";

    public readonly record struct Item(string Path, long Size, string Sha);

    public string Label = "";
    public string Shown = "";
    public uint Addon;
    public bool Full;
    public string Url = "";
    public string Zip = "";
    public long ZipSize;
    public string ZipSha = "";
    public readonly List<Item> Files = new();
    public long Size => Files.Sum(f => f.Size);

    /// <summary>The list in that file.</summary>
    public static HomeList? Read(string path, bool full, out string error)
    {
        error = "";
        try
        {
            if (!File.Exists(path)) { error = "no list"; return null; }
            using var d = JsonDocument.Parse(File.ReadAllText(path));
            var r = d.RootElement;
            string Text(JsonElement e, string n) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
            long Number(JsonElement e, string n) => e.TryGetProperty(n, out var v) && v.TryGetInt64(out var x) ? x : 0;
            if (Number(r, "Format") != 1) { error = "its list is of a kind this plugin doesn't know"; return null; }
            var l = new HomeList
            {
                Label = Text(r, "Label"), Shown = Text(r, "Shown"), Addon = (uint)Number(r, "Addon"), Full = Number(r, "Full") != 0,
                Url = Text(r, "Url"), Zip = Text(r, "Zip"), ZipSize = Number(r, "ZipSize"), ZipSha = Text(r, "ZipSha256"),
            };
            if (l.Shown.Length == 0) l.Shown = l.Label;
            if (r.TryGetProperty("Files", out var files) && files.ValueKind == JsonValueKind.Array)
                foreach (var f in files.EnumerateArray()) l.Files.Add(new Item(Text(f, "Path"), Number(f, "Size"), Text(f, "Sha256")));
            if (l.Full != full) { error = "its list is another build's"; return null; }
            if (!NameOk(l.Label) || l.Files.Count == 0 || l.Files.Any(f => !PathOk(f.Path) || f.Size < 0 || f.Sha.Length != 64) || l.Files.All(f => f.Path != HomeStore.AddonFile)
                || l.ZipSize <= 0 || l.ZipSha.Length != 64 || (l.Url.Length == 0) == (l.Zip.Length == 0) || (l.Zip.Length > 0 && !NameOk(l.Zip))
                || (l.Url.Length > 0 && !l.Url.StartsWith("https://github.com/", StringComparison.Ordinal)))
            { error = "its list isn't whole"; return null; }
            return l;
        }
        catch (Exception e) { error = "its list can't be read (" + e.Message + ")"; return null; }
    }

    internal static bool NameOk(string s) => s.Length is > 0 and < 100 && s.All(c => char.IsAsciiLetterOrDigit(c) || c is ' ' or '.' or '_' or '-')
        && s[0] is not ('.' or ' ') && s[^1] is not ('.' or ' ');
    internal static bool PathOk(string s) => s.Length < 200 && s.Split('/') is { Length: > 0 and < 5 } p && p.All(NameOk);
}

/// <summary>The versions' folders.</summary>
internal sealed class HomeStore
{
    public const string AddonFile = "Lightwarden.addon64";
    public const string HelpFile = "If the game does not start.txt";
    public string Root { get; }
    private readonly bool full;

    public HomeStore(string root, bool full) { Root = root; this.full = full; }
    private bool Mine(string label) => label.Contains('-') == full;

    public string FolderOf(string label) => Path.Combine(Root, label);
    public string AddonOf(string label) => Path.Combine(Root, label, AddonFile);

    /// <summary>Whether that version is there, every file of it with its size and (hashes) its checksum.</summary>
    public bool Whole(HomeList l, bool hashes, out string bad)
    {
        bad = "";
        foreach (var f in l.Files)
        {
            var p = Path.Combine(FolderOf(l.Label), f.Path.Replace('/', Path.DirectorySeparatorChar));
            try
            {
                var i = new FileInfo(p);
                if (i.Exists && i.Length == f.Size && (!hashes || Sha(p) == f.Sha)) continue;
            }
            catch {   }
            bad = f.Path;
            return false;
        }
        return true;
    }

    /// <summary>The versions there (their folders' names), the newest first.</summary>
    public List<string> Labels()
    {
        try
        {
            return Directory.Exists(Root)
                ? new DirectoryInfo(Root).GetDirectories().Where(d => !d.Name.StartsWith(NewMark, StringComparison.Ordinal) && File.Exists(Path.Combine(d.FullName, AddonFile)))
                    .OrderByDescending(d => d.CreationTimeUtc).Select(d => d.Name).ToList()
                : new List<string>();
        }
        catch { return new List<string>(); }
    }

    public const int Tries = 2;
    /// <summary>One of the counts.</summary>
    public static int Count(string file)
    {
        try { return int.TryParse(FxText(file).Trim(), out var n) ? n : 0; }
        catch { return 0; }
    }
    public static bool Count(string file, int n)
    {
        try { File.WriteAllText(file, FormattableString.Invariant($"{n}\r\n")); return true; }
        catch { return false; }
    }
    /// <summary>Whether the add-on whose counts lie there broke down so often in a row that it stays out.</summary>
    public static bool Broke(string counts) => Count(Path.Combine(counts, "starts.txt")) >= Tries || Count(Path.Combine(counts, "worlds.txt")) >= Tries;
    /// <summary>Where the counts of an add-on beside the game lie (home.hpp keep_at), and the number of that add-on (0: not known).</summary>
    public string Beside => Path.Combine(Path.GetDirectoryName(Root) ?? Root, "beside");
    public uint BesideNumber()
    {
        try { return uint.TryParse(FxText(Path.Combine(Beside, "which.txt")).Split(' ')[0], out var n) ? n : 0; }
        catch { return 0; }
    }
    /// <summary>... and those of the add-on that runs from this file.</summary>
    public string CountsOf(string running) => Ours(running) ? Path.GetDirectoryName(running) ?? "" : Beside;
    public bool KeptOut(string label) => Broke(FolderOf(label));
    /// <summary>It once got the game to its first pictures.</summary>
    public bool Good(string label) { try { return File.Exists(Path.Combine(FolderOf(label), "good.txt")); } catch { return false; } }
    /// <summary>It may try again.</summary>
    public static bool Again(string counts)
        => Count(Path.Combine(counts, "starts.txt"), 0) && (!File.Exists(Path.Combine(counts, "worlds.txt")) || Count(Path.Combine(counts, "worlds.txt"), 0));
    /// <summary>The player went back from it.</summary>
    public void Left(string label) { try { File.Delete(Path.Combine(FolderOf(label), "good.txt")); } catch {   } }
    /// <summary>The newest version that has worked, but for that one ("" none).</summary>
    public string LastGood(string butNot, string running = "")
    {
        var good = Labels().Where(x => x != butNot && Mine(x) && Good(x) && (x == running || !KeptOut(x))).ToList();
        return good.FirstOrDefault(x => !Rehearsal(x)) ?? good.FirstOrDefault() ?? "";
    }
    public static bool Rehearsal(string label)
    {
        var r = label.LastIndexOf('r');
        return r > 0 && r < label.Length - 1 && label[(r + 1)..].All(char.IsAsciiDigit) && label[..r].All(c => char.IsAsciiDigit(c) || c == '.');
    }

    /// <summary>Every version's folder but those goes, and what a broken fetch left.</summary>
    public void Tidy(ICollection<string> keep)
    {
        try
        {
            if (!Directory.Exists(Root)) return;
            foreach (var d in new DirectoryInfo(Root).GetDirectories())
            {
                if (keep.Contains(d.Name)) continue;
                var old = d.Name.StartsWith(NewMark, StringComparison.Ordinal);
                if (old ? DateTime.UtcNow - d.LastWriteTimeUtc < TimeSpan.FromHours(6) : !Mine(d.Name) || !File.Exists(Path.Combine(d.FullName, AddonFile))) continue;
                try
                {
                    if (!old) File.Delete(Path.Combine(d.FullName, AddonFile));
                    d.Delete(true);
                }
                catch {   }
            }
        }
        catch {   }
    }

    /// <summary>What to do when the game doesn't start.</summary>
    public void WriteHelp()
    {
        try
        {
            Directory.CreateDirectory(Root);
            var p = Path.Combine(Root, HelpFile);
            if (!File.Exists(p) || File.ReadAllText(p) != Help) File.WriteAllText(p, Help);
        }
        catch {   }
    }
    private const string Help =
        "If the game does not start and you think it is Lightwarden:\r\n\r\n" +
        "1. Close the game and the launcher.\r\n" +
        "2. Delete the folders beside this text (each is one version of Lightwarden's ReShade files).\r\n" +
        "3. If there is a Lightwarden.addon64 in the game folder, rename it.\r\n" +
        "4. Start the game. ReShade finds nothing of ours and goes on without Lightwarden.\r\n\r\n" +
        "Your settings and presets are elsewhere and stay. Lightwarden doesn't get the files again by itself then: its window\r\n" +
        "in the game (/lightwarden) has a button for it.\r\n\r\n" +
        "For good: in that window, Tools > Diagnostics, press \"Back to files beside the game\".\r\n";

    private const string NewMark = "new ";

    /// <summary>The version of that list, fetched, checked and put in its place.</summary>
    public async Task<string> Get(HomeList l, string pluginFolder, Func<HttpClient> client, Action<float> said, CancellationToken stop)
    {
        var tmp = Path.Combine(Root, NewMark + Guid.NewGuid().ToString("N")[..12]);
        try
        {
            if (Whole(l, true, out _)) return "";
            Directory.CreateDirectory(tmp);
            string zip;
            if (l.Url.Length > 0)
            {
                zip = Path.Combine(tmp, "files.zip");
                var why = await Fetch(client(), l, zip, said, stop).ConfigureAwait(false);
                if (why.Length > 0) return why;
            }
            else zip = Path.Combine(pluginFolder, l.Zip);
            if (!File.Exists(zip)) return $"{l.Zip} isn't beside the plugin";
            using (var s = new FileStream(zip, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                if (s.Length != l.ZipSize || Sha(s) != l.ZipSha) return "what came isn't the file it should be (its checksum differs)";
                s.Position = 0;
                using var z = new ZipArchive(s, ZipArchiveMode.Read);
                var done = 0L;
                foreach (var f in l.Files)
                {
                    stop.ThrowIfCancellationRequested();
                    var e = z.GetEntry(f.Path);
                    if (e == null || e.Length != f.Size) return $"{f.Path} isn't in it";
                    var to = Path.Combine(tmp, "v", f.Path.Replace('/', Path.DirectorySeparatorChar));
                    Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                    using (var from = e.Open())
                    using (var o = new FileStream(to, FileMode.CreateNew, FileAccess.Write, FileShare.None)) await from.CopyToAsync(o, stop).ConfigureAwait(false);
                    if (new FileInfo(to).Length != f.Size || Sha(to) != f.Sha) return $"{f.Path} isn't the file it should be (its checksum differs)";
                    if (to.EndsWith(".fxh", StringComparison.OrdinalIgnoreCase))
                        File.SetLastWriteTimeUtc(to, new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(Convert.ToInt32(f.Sha[..6], 16)));
                    done += f.Size;
                    said(0.9f + 0.1f * done / Math.Max(l.Size, 1));
                }
            }
            stop.ThrowIfCancellationRequested();
            var place = FolderOf(l.Label);
            if (!Directory.Exists(place)) { Directory.Move(Path.Combine(tmp, "v"), place); return ""; }
            foreach (var f in l.Files)
            {
                var rel = f.Path.Replace('/', Path.DirectorySeparatorChar);
                var at = Path.Combine(place, rel);
                if (File.Exists(at) && new FileInfo(at).Length == f.Size && Sha(at) == f.Sha) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(at)!);
                File.Move(Path.Combine(tmp, "v", rel), at, true);
            }
            return "";
        }
        catch (OperationCanceledException) { return "stopped"; }
        catch (UnauthorizedAccessException e) { return "Windows won't let it be written (" + e.Message + ")"; }
        catch (InvalidDataException) { return "what came isn't a zip"; }
        catch (HttpRequestException e) { return "GitHub couldn't be reached (" + e.Message + ")"; }
        catch (Exception e) { return e.Message; }
        finally { try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch {   } }
    }

    private static async Task<string> Fetch(HttpClient c, HomeList l, string to, Action<float> said, CancellationToken stop)
    {
        using var give = CancellationTokenSource.CreateLinkedTokenSource(stop);
        give.CancelAfter(TimeSpan.FromSeconds(30));
        try
        {
            using var r = await c.GetAsync(l.Url, HttpCompletionOption.ResponseHeadersRead, give.Token).ConfigureAwait(false);
            if (!r.IsSuccessStatusCode) return $"GitHub answered {(int)r.StatusCode} ({r.ReasonPhrase})";
            await using var from = await r.Content.ReadAsStreamAsync(give.Token).ConfigureAwait(false);
            await using var o = new FileStream(to, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            var b = new byte[1 << 16];
            for (var have = 0L; ;)
            {
                give.CancelAfter(TimeSpan.FromSeconds(30));
                var n = await from.ReadAsync(b, give.Token).ConfigureAwait(false);
                if (n == 0) return have == l.ZipSize ? "" : "it stopped half way";
                have += n;
                if (have > l.ZipSize) return "what came is larger than it should be";
                await o.WriteAsync(b.AsMemory(0, n), give.Token).ConfigureAwait(false);
                said(0.9f * have / l.ZipSize);
            }
        }
        catch (OperationCanceledException) when (!stop.IsCancellationRequested) { return "GitHub doesn't answer"; }
        catch (IOException e) when (e is not (FileNotFoundException or DirectoryNotFoundException or PathTooLongException)) { return "it stopped half way (" + e.Message + ")"; }
    }

    internal static string Sha(string path)
    {
        using var s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return Sha(s);
    }
    private static string Sha(Stream s) => Convert.ToHexString(SHA256.HashData(s)).ToLowerInvariant();
    private static string FxText(string path)
    {
        using var s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var r = new StreamReader(s, Encoding.ASCII);
        return r.ReadToEnd();
    }

    /// <summary>Whether that path is one of our versions' add-ons.</summary>
    public static bool Ours(string path) => path.Replace('/', '\\').Contains("\\Lightwarden\\versions\\", StringComparison.OrdinalIgnoreCase);

    /// <summary>[ADDON] LoadFromDllMain with that add-on in it ("" none of ours).</summary>
    public static List<string> LoadList(IReadOnlyList<string> was, string addon)
    {
        var now = new List<string>();
        var put = addon.Length == 0;
        foreach (var x in was)
        {
            if (x.Length == 0) continue;
            if (!Ours(x)) { now.Add(x); continue; }
            if (!put) { now.Add(addon); put = true; }
        }
        if (!put) now.Add(addon);
        return now;
    }
}
