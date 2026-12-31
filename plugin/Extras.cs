using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Bindings.ImGui;
using Dalamud.Utility;

namespace Lightwarden;

internal sealed class ExtraSet
{
    public readonly record struct Item(string Name, long Size, string Sha);
    public string Key = "", Maker = "", What = "", Folder = "", From = "", Licence = "", LicenceName = "", LicencePage = "", BesideGame = "";
    public Item[] Files = Array.Empty<Item>();
    public Item Zip;
    public string Inside = "";
    public bool NextStart;
    public Version? Current;
    public long Size => Zip.Size > 0 ? Zip.Size : Files.Sum(f => f.Size);

    private const string Dlss = "https://raw.githubusercontent.com/NVIDIA/DLSS/9981c6350dc58c0ce21f024fd65e31e851c31689/";
    private const string Ffx = "https://raw.githubusercontent.com/GPUOpen-LibrariesAndSDKs/FidelityFX-SDK/7539ae8b6568ad29ed78a753404351daf3b5cca7/";
    private static readonly Item AmdLoader = new("amd_fidelityfx_loader_dx12.dll", 39184, "e2191d3c0828be45eb8affd4e3ec0378f2293adc345b772a7170edcf3b021ecb");

    public static readonly ExtraSet Rr = new()
    {
        Key = "rr", Maker = "NVIDIA", What = "Ray Reconstruction", Folder = "nvidia", From = Dlss + "lib/Windows_x86_64/rel/", Licence = Dlss + "LICENSE.txt",
        LicenceName = "LICENSE-NVIDIA-DLSS.txt", LicencePage = "https://github.com/NVIDIA/DLSS/blob/v310.9.16/LICENSE.txt", NextStart = true,
        Files = new[] { new Item("nvngx_dlssd.dll", 48343664, "b49435ae346f227feafe7bbe937d88277ea0ee7323975ec06488f377fdb46cee") },
    };
    public static readonly ExtraSet Fg = new()
    {
        Key = "fg", Maker = "NVIDIA", What = "DLSS Frame Generation", Folder = "nvidia", From = Rr.From, Licence = Rr.Licence, LicenceName = Rr.LicenceName, LicencePage = Rr.LicencePage,
        NextStart = true, Files = new[] { new Item("nvngx_dlssg.dll", 7506544, "8d59d49b36410dd6b62fef2503a5871d347415bd85d943fa0848563a95dd50c7") },
    };
    public static readonly ExtraSet Fsr = new()
    {
        Key = "fsr", Maker = "AMD", What = "FSR 4", Folder = "amd", From = Ffx + "Kits/FidelityFX/signedbin/", Licence = Ffx + "Kits/FidelityFX/docs/license.md",
        LicenceName = "LICENSE-AMD-FSR.md", LicencePage = "https://github.com/GPUOpen-LibrariesAndSDKs/FidelityFX-SDK/blob/v2.4.0/Kits/FidelityFX/docs/license.md", BesideGame = "Lightwarden-FSR",
        Files = new[] { AmdLoader, new Item("amd_fidelityfx_upscaler_dx12.dll", 57664272, "aad4fccccb29084a655f9a4f9f613bd22c8c03fb4a0f8840148cc6543b4ccace") },
        Current = new Version(4, 1, 2),
    };
    public static readonly ExtraSet FsrFg = new()
    {
        Key = "fsrfg", Maker = "AMD", What = "FSR Frame Generation", Folder = "amd", From = Fsr.From, Licence = Fsr.Licence, LicenceName = Fsr.LicenceName, LicencePage = Fsr.LicencePage,
        BesideGame = "Lightwarden-FSR",
        Files = new[] { AmdLoader, new Item("amd_fidelityfx_framegeneration_dx12.dll", 29679376, "e6843252f58b0341a0d80f6a20bc0d840643ee95bc48c22cac08745344577bb6") },
        Current = new Version(4, 0, 2),
    };
    public static readonly ExtraSet Regen = new()
    {
        Key = "regen", Maker = "AMD", What = "FSR Ray Regeneration", Folder = "amd", From = Fsr.From, Licence = Fsr.Licence, LicenceName = Fsr.LicenceName, LicencePage = Fsr.LicencePage,
        BesideGame = "Lightwarden-FSR",
        Files = new[] { AmdLoader, new Item("amd_fidelityfx_denoiser_dx12.dll", 8993552, "4ca5182d5c8a855441e0c82673716e4776f9afcfadfdb4225d2fc6113b0f853c") },
        Current = new Version(1, 2, 1),
    };
    public static readonly ExtraSet Oidn = new()
    {
        Key = "oidn", Maker = "Intel", What = "Open Image Denoise", Folder = "intel", From = "https://github.com/RenderKit/oidn/releases/download/v2.5.1/",
        Licence = "https://raw.githubusercontent.com/RenderKit/oidn/v2.5.1/LICENSE.txt", LicenceName = "LICENSE-INTEL-OIDN.txt",
        LicencePage = "https://github.com/RenderKit/oidn/blob/v2.5.1/LICENSE.txt", Inside = "oidn-2.5.1.x64.windows/",
        Zip = new Item("oidn-2.5.1.x64.windows.zip", 56619412, "f11f91bc072a5e3a564515724cb72ab8fcfbc445c84a84c197ff9b16cc01396f"),
        Files = new[]
        {
            new Item("tbb12.dll", 352144, "454ea95817cd33b837540bbfe21f6bf415f6fbf2ad712c2353896d17492e763d"),
            new Item("OpenImageDenoise_core.dll", 50634160, "18557e4424297ed892f2a0285dd565ec9065234a84bac1b84d16fd995371a422"),
            new Item("OpenImageDenoise_device_cpu.dll", 663984, "e22617f115ae4056c3417983545aebed1d75ac7c1baca086c39d18a84bf47d78"),
            new Item("OpenImageDenoise.dll", 190384, "64ceb78b1e10342a5323ead6f346d7f2b2e1c69fe17c399bebbcef3df26bed16"),
        },
    };
}

/// <summary>Fetches them, one set at a time; no ImGui and no game in it.</summary>
internal sealed class Extras : IDisposable
{
    private readonly string root;
    private readonly Func<string> game;
    private readonly Func<HttpClient> http;
    private readonly CancellationTokenSource stop = new();
    private int busy;
    public Extras(string root, Func<string> game, Func<HttpClient> http) { this.root = root; this.game = game; this.http = http; }

    /// <summary>(package 300) The sets that are fetched in one go, and which of them is on ("Get them all", GetAll.cs).</summary>
    public volatile IReadOnlyList<ExtraSet> All = Array.Empty<ExtraSet>();
    public volatile int AllAt;
    /// <summary>What runs now ("" nothing), how far it is (0 to 1), and how the last one of a set ended ("" well).</summary>
    public volatile string Now = "";
    public volatile float Far;
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, long> came = new();
    /// <summary>When the files of this set last came in this game (0: not).</summary>
    public long Came(ExtraSet s) => came.TryGetValue(s.Key, out var t) ? t : 0L;
    public readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> Ended = new();
    /// <summary>The licences' texts, once fetched (by their address).</summary>
    public readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> Texts = new();

    public string FolderOf(ExtraSet s) => Path.Combine(root, s.Folder);

    private readonly Dictionary<string, (long At, bool Have, string Old)> seen = new();
    private readonly Dictionary<string, (DateTime When, Version V)> versions = new();
    /// <summary>The sets fetched in place of an older one in this game.</summary>
    public readonly System.Collections.Concurrent.ConcurrentDictionary<string, bool> Renewed = new();
    /// <summary>All its files are there, beside the game or in our folder (looked at every two seconds).</summary>
    public bool Have(ExtraSet s) => Look(s).Have;
    /// <summary>(package 281) The version that is there, where it is older than the current one ("" where it isn't).</summary>
    public string Older(ExtraSet s) => Look(s).Old;
    private (bool Have, string Old) Look(ExtraSet s)
    {
        var now = Environment.TickCount64;
        lock (seen) if (seen.TryGetValue(s.Key, out var k) && now - k.At < 2000) return (k.Have, k.Old);
        bool ours = false, beside = false;
        var old = "";
        lock (seen)
            if (!seen.ContainsKey(s.Key))
                foreach (var f in s.Files) try { File.Delete(Path.Combine(FolderOf(s), f.Name + ".was")); } catch {   }
        try
        {
            ours = s.Files.All(f => new FileInfo(Path.Combine(FolderOf(s), f.Name)) is { Exists: true, Length: > 0 });
            beside = s.Zip.Size == 0 && s.Files.All(f => File.Exists(Path.Combine(game(), s.BesideGame, f.Name)));
            if (s.Current is { } current && (ours || beside))
            {
                var a = ours ? VersionOf(Path.Combine(FolderOf(s), s.Files[^1].Name)) : null;
                var b = beside ? VersionOf(Path.Combine(game(), s.BesideGame, s.Files[^1].Name)) : null;
                var best = a is null || b is not null && b > a ? b : a;
                if (best is not null && best.Major > 0 && best < current) old = best.ToString();
            }
        }
        catch {   }
        lock (seen) seen[s.Key] = (now, ours || beside, old);
        return (ours || beside, old);
    }
    private Version VersionOf(string path)
    {
        var when = File.GetLastWriteTimeUtc(path);
        lock (versions) if (versions.TryGetValue(path, out var k) && k.When == when) return k.V;
        var i = System.Diagnostics.FileVersionInfo.GetVersionInfo(path);
        var v = new Version(Math.Max(i.FileMajorPart, 0), Math.Max(i.FileMinorPart, 0), Math.Max(i.FileBuildPart, 0));
        lock (versions) versions[path] = (when, v);
        return v;
    }

    /// <summary>The licence's text, to be shown before anything is fetched.</summary>
    public void AskLicence(ExtraSet s)
    {
        if (Texts.ContainsKey(s.Licence) || Interlocked.Exchange(ref busy, 1) != 0) return;
        Now = "the licence";
        Far = 0f;
        Task.Run(async () =>
        {
            try
            {
                using var give = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
                give.CancelAfter(TimeSpan.FromSeconds(30));
                var b = await http().GetByteArrayAsync(s.Licence, give.Token).ConfigureAwait(false);
                if (b.Length is < 200 or > 1 << 20) throw new InvalidDataException("it isn't a licence");
                Texts[s.Licence] = System.Text.Encoding.UTF8.GetString(b).TrimStart('\uFEFF');
                Ended.TryRemove(s.Key, out _);
            }
            catch (Exception e) { Ended[s.Key] = stop.IsCancellationRequested ? "stopped" : s.Maker + "'s licence couldn't be read from GitHub (" + e.Message + ")"; }
            finally { Now = ""; Volatile.Write(ref busy, 0); }
        });
    }

    /// <summary>Its files, those that aren't there yet.</summary>
    public void Get(ExtraSet s) => Get(new[] { s });
    /// <summary>(package 300).</summary>
    public void Get(IReadOnlyList<ExtraSet> sets)
    {
        if (sets.Count == 0 || sets.Any(s => !Texts.ContainsKey(s.Licence)) || Interlocked.Exchange(ref busy, 1) != 0) return;
        Now = sets[0].Key;
        Far = 0f;
        AllAt = 0;
        All = sets;
        foreach (var s in sets) Ended.TryRemove(s.Key, out _);
        Task.Run(async () =>
        {
            for (var i = 0; i < sets.Count && !stop.IsCancellationRequested; i++)
            {
                var s = sets[i];
                Far = 0f;
                AllAt = i;
                Now = s.Key;
                var why = "";
                try
                {
                    var older = Older(s).Length > 0;
                    why = await Fetch(s, Texts[s.Licence]).ConfigureAwait(false);
                    if (why.Length == 0 && older) Renewed[s.Key] = true;
                }
                catch (OperationCanceledException) { why = stop.IsCancellationRequested ? "stopped" : "GitHub doesn't answer"; }
                catch (UnauthorizedAccessException e) { why = "Windows won't let it be written (" + e.Message + ")"; }
                catch (HttpRequestException e) { why = "GitHub couldn't be reached (" + e.Message + ")"; }
                catch (Exception e) { why = e.Message; }
                Ended[s.Key] = why;
                if (why.Length == 0) came[s.Key] = Environment.TickCount64;
                lock (seen) seen.Clear();
            }
            Now = "";
            Volatile.Write(ref busy, 0);
        });
    }

    private async Task<string> Fetch(ExtraSet s, string licence)
    {
        var dir = FolderOf(s);
        Directory.CreateDirectory(dir);
        bool Right(ExtraSet.Item f) { var to = Path.Combine(dir, f.Name); return File.Exists(to) && new FileInfo(to).Length == f.Size && HomeStore.Sha(to) == f.Sha; }
        string Put(string tmp, string to)
        {
            try { File.Move(tmp, to, true); return ""; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException && File.Exists(to)) {   }
            var was = to + ".was";
            try { File.Delete(was); File.Move(to, was); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return $"{Path.GetFileName(to)} is in use: close the game's other window, or try it after a restart"; }
            try { File.Move(tmp, to); return ""; }
            catch { File.Move(was, to); throw; }
        }
        if (s.Zip.Size > 0)
        {
            if (!s.Files.All(Right))
            {
                var zip = Path.Combine(dir, s.Zip.Name + ".new");
                try
                {
                    if (await Down(s, s.Zip, zip, 0L).ConfigureAwait(false) is { Length: > 0 } why) return why;
                    using var a = System.IO.Compression.ZipFile.OpenRead(zip);
                    foreach (var f in s.Files)
                    {
                        if (Right(f)) continue;
                        var to = Path.Combine(dir, f.Name);
                        var tmp = to + ".new";
                        try
                        {
                            if (a.GetEntry(s.Inside + "bin/" + f.Name) is not { } e) return f.Name + " isn't in it";
                            await using (var from = e.Open())
                            await using (var o = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                                await from.CopyToAsync(o, stop.Token).ConfigureAwait(false);
                            if (HomeStore.Sha(tmp) != f.Sha) return $"{f.Name} isn't the file it should be (its checksum differs)";
                            if (Put(tmp, to) is { Length: > 0 } no) return no;
                        }
                        finally { try { if (File.Exists(tmp)) File.Delete(tmp); } catch {   } }
                    }
                    foreach (var e in a.Entries)
                        if (e.FullName.StartsWith(s.Inside + "doc/", StringComparison.Ordinal) && e.Name.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) && e.Length < 1 << 20)
                        {
                            await using var from = e.Open();
                            await using var o = new FileStream(Path.Combine(dir, Path.GetFileName(e.Name)), FileMode.Create, FileAccess.Write, FileShare.None);
                            await from.CopyToAsync(o, stop.Token).ConfigureAwait(false);
                        }
                }
                finally { try { if (File.Exists(zip)) File.Delete(zip); } catch {   } }
            }
            File.WriteAllText(Path.Combine(dir, s.LicenceName), licence);
            return "";
        }
        var done = 0L;
        foreach (var f in s.Files)
        {
            if (Right(f)) { done += f.Size; continue; }
            var to = Path.Combine(dir, f.Name);
            var tmp = to + ".new";
            try
            {
                if (await Down(s, f, tmp, done).ConfigureAwait(false) is { Length: > 0 } why) return why;
                if (Put(tmp, to) is { Length: > 0 } no) return no;
                done += f.Size;
            }
            finally { try { if (File.Exists(tmp)) File.Delete(tmp); } catch {   } }
        }
        File.WriteAllText(Path.Combine(dir, s.LicenceName), licence);
        return "";
    }

    private async Task<string> Down(ExtraSet s, ExtraSet.Item f, string tmp, long done)
    {
        using var give = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
        give.CancelAfter(TimeSpan.FromSeconds(30));
        using (var r = await http().GetAsync(s.From + f.Name, HttpCompletionOption.ResponseHeadersRead, give.Token).ConfigureAwait(false))
        {
            if (!r.IsSuccessStatusCode) return $"GitHub answered {(int)r.StatusCode} ({r.ReasonPhrase})";
            await using var from = await r.Content.ReadAsStreamAsync(give.Token).ConfigureAwait(false);
            await using var o = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None);
            var b = new byte[1 << 16];
            for (var have = 0L; ;)
            {
                give.CancelAfter(TimeSpan.FromSeconds(30));
                var n = await from.ReadAsync(b, give.Token).ConfigureAwait(false);
                if (n == 0) { if (have != f.Size) return "it stopped half way"; break; }
                have += n;
                if (have > f.Size) return "what came is larger than it should be";
                await o.WriteAsync(b.AsMemory(0, n), give.Token).ConfigureAwait(false);
                Far = (float)(done + have) / Math.Max(s.Size, 1);
            }
        }
        return HomeStore.Sha(tmp) != f.Sha ? $"{f.Name} isn't the file it should be (its checksum differs)" : "";
    }

    public void Dispose() { stop.Cancel(); }
}

public sealed partial class Plugin
{
    private Extras? extras;
    internal Extras ExtraFiles => extras ??= new Extras(LwData.Folder, () => GameDir.Folder, HomeHttp);

    private sealed partial class BridgeWindow
    {
        private static ExtraSet? extraAsked;

        /// <summary>Where such a file is missing.</summary>
        internal static bool DrawExtra(Plugin p, ExtraSet s, string id)
        {
            var x = p.ExtraFiles;
            var older = "";
            if (x.Have(s))
            {
                if (s.NextStart && x.Ended.TryGetValue(s.Key, out var well) && well.Length == 0) NoteText($"{s.Maker}'s file for {s.What} is there. It counts from the game's next start.");
                older = x.Older(s);
                if (older.Length == 0 && x.Renewed.ContainsKey(s.Key)) NoteText($"{s.Maker}'s current files for {s.What} are there. They count from the game's next start.");
                if (older.Length == 0) return true;
            }
            var usable = older.Length > 0;
            ImGui.PushID("extra" + s.Key + id);
            try
            {
                if (x.Now == s.Key) { ImGui.TextDisabled($"Getting {s.Maker}'s files: {x.Far * 100f:0} %."); return usable; }
                if (x.Ended.TryGetValue(s.Key, out var why) && why.Length > 0) WarnText($"{s.Maker}'s files couldn't be fetched: {why}.");
                if (extraAsked != s)
                {
                    NoteText(usable ? $"{s.Maker}'s files for {s.What} are an older version here ({older}). The current one is {s.Current}."
                        : $"{s.What} runs in {s.Maker}'s own file{(s.Files.Length > 1 ? "s" : "")}, which {(s.Files.Length > 1 ? "aren't" : "isn't")} there yet.");
                    ImGui.BeginDisabled(x.Now.Length > 0);
                    if (ImGui.Button($"Get {(usable ? "the current ones" : s.Files.Length > 1 ? "them" : "it")} from {s.Maker} ({s.Size / 1048576f:0} MB)")) { extraAsked = s; x.AskLicence(s); }
                    ImGui.EndDisabled();
                    if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip($"From {s.Maker}'s own page at GitHub, into {LwData.Shown}\\{s.Folder}. You see {s.Maker}'s licence first. The game folder isn't touched.");
                    return usable;
                }
                if (!x.Texts.TryGetValue(s.Licence, out var text))
                {
                    if (x.Now.Length > 0) { ImGui.TextDisabled($"Reading {s.Maker}'s licence..."); return usable; }
                    extraAsked = null;
                    return usable;
                }
                ImGui.TextUnformatted($"{s.Maker}'s licence for these files:");
                if (ImGui.BeginChild("##licence", new Vector2(0f, ImGui.GetTextLineHeightWithSpacing() * 14f), true))
                {
                    ImGui.PushTextWrapPos(0f);
                    ImGui.TextUnformatted(text);
                    ImGui.PopTextWrapPos();
                }
                ImGui.EndChild();
                if (ImGui.Button($"I accept it: get the files ({s.Size / 1048576f:0} MB)")) { extraAsked = null; x.Get(s); }
                ImGui.SameLine();
                if (ImGui.Button("No")) extraAsked = null;
                ImGui.SameLine();
                if (ImGui.SmallButton("Open it in the browser")) { try { Util.OpenLink(s.LicencePage); } catch {   } }
                return usable;
            }
            finally { ImGui.PopID(); }
        }
    }
}
