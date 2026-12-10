using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using Dalamud.Plugin.Services;

namespace Lightwarden;

internal sealed unsafe class GameSelfTest
{
    public readonly ProbeTable Table = GameProbeTable.Create();
    public readonly List<CsCheck> Checks = new();
    public readonly List<AddressCheck> AddressChecks = new();
    public readonly bool VerifiedBuild;
    public readonly bool AllowUnverified;
    public readonly string Hash = "";
    public readonly string GameVersion = "";
    public readonly long Milliseconds;
    public readonly string Error = "";
    private readonly nint moduleBase, searchBase;
    private readonly ulong okMask;

    /// <summary>The self-test of the running game.</summary>
    public static GameSelfTest FromGame(ISigScanner scanner, bool allowUnverified)
    {
        var sw = Stopwatch.StartNew();
        string hash = "", version = "";
        try
        {
            using var process = Process.GetCurrentProcess();
            var module = process.MainModule ?? throw new InvalidOperationException("no game module");
            using (var file = File.OpenRead(module.FileName)) hash = Convert.ToHexString(SHA256.HashData(file));
            try { version = File.ReadAllText(Path.Combine(Path.GetDirectoryName(module.FileName)!, "ffxivgame.ver")).Trim(); }
            catch {   }
            if (!scanner.IsCopy || scanner.Module.BaseAddress != module.BaseAddress)
                throw new InvalidOperationException("the game module's unhooked copy isn't available");
            var text = new ReadOnlySpan<byte>((void*)(scanner.SearchBase + (nint)scanner.TextSectionOffset), checked((int)scanner.TextSectionSize));
            return new GameSelfTest(allowUnverified, hash, version, module.BaseAddress, scanner.SearchBase, text,
                checked((int)scanner.TextSectionOffset), "", sw, GameProbeTable.AddressChecks());
        }
        catch (Exception ex)
        {
            return Failed(allowUnverified, ex.Message, hash, version);
        }
    }

    /// <summary>A self-test that couldn't run.</summary>
    public static GameSelfTest Failed(bool allowUnverified, string error, string hash = "", string version = "") =>
        new(allowUnverified, hash, version, 0, 0, ReadOnlySpan<byte>.Empty, 0, error.Length > 0 ? error : "unknown error");

    /// <summary>Text: the game's .text (unhooked), textRva its RVA; moduleBase the running module's base, searchBase the copy's (Live and Pristine add them to an RVA).</summary>
    internal GameSelfTest(bool allowUnverified, string hash, string gameVersion, nint moduleBase, nint searchBase, ReadOnlySpan<byte> text,
        int textRva, string error, Stopwatch? sw = null, List<AddressCheck>? addressChecks = null)
    {
        sw ??= Stopwatch.StartNew();
        AllowUnverified = allowUnverified;
        Hash = hash;
        GameVersion = gameVersion;
        this.moduleBase = moduleBase;
        this.searchBase = searchBase;
        Error = error;
        VerifiedBuild = Hash == GameProbeTable.VerifiedHash;
        if (Error.Length == 0)
        {
            try
            {
                Table.Resolve(text, textRva, VerifiedBuild);
                Checks.AddRange(GameProbeTable.CsChecks());
                foreach (var c in Checks) c.Evaluate();
                foreach (var a in addressChecks ?? new List<AddressCheck>()) CheckAddress(a);
            }
            catch (Exception ex) { Error = ex.GetType().Name + ": " + ex.Message; }
        }
        if (Error.Length > 0)
            foreach (var p in Table.Probes) { p.Found = false; p.Status = "not checked: " + Error; }
        Milliseconds = sw.ElapsedMilliseconds;
        if (Error.Length == 0 && (VerifiedBuild || AllowUnverified))
            foreach (var f in GameProbeTable.Features)
                if (Table.Ok((ulong)f.Feature) && !Checks.Any(c => (c.Features & (ulong)f.Feature) != 0 && !c.Ok))
                    okMask |= (ulong)f.Feature;
    }

    private void CheckAddress(AddressCheck a)
    {
        AddressChecks.Add(a);
        var p = Table.Get(a.Probe);
        if (p == null) { a.Status = "no such probe"; return; }
        nint cs;
        try { cs = a.Get(); }
        catch (Exception ex) { a.Status = "can't check: " + ex.Message; return; }
        if (cs == 0) { a.Status = "can't check: ClientStructs didn't resolve it"; return; }
        if (!p.Found) { a.Status = $"ClientStructs has it at 0x{(long)(cs - moduleBase):X}; the probe is missing"; return; }
        var mine = moduleBase + p.Rva;
        if (cs == mine) { a.Status = $"agrees (0x{p.Rva:X})"; return; }
        a.Status = $"DISAGREES: ClientStructs 0x{(long)(cs - moduleBase):X}, the probe 0x{p.Rva:X}";
        p.Found = false;
        p.Status = $"missing: found at 0x{p.Rva:X}, but ClientStructs' {a.Name} is at 0x{(long)(cs - moduleBase):X}";
    }

    /// <summary>Every probe the feature needs is found and every ClientStructs check agrees, on the verified build or (with the setting on) on another one.</summary>
    public bool Ok(GameFeature f) => (okMask & (ulong)f) == (ulong)f && f != 0;

    /// <summary>A probe's address in the running game (0 if it isn't found).</summary>
    public nint Live(string id) { var r = Table.Rva(id); return r < 0 ? 0 : moduleBase + r; }
    /// <summary>The same address in the unhooked copy (for checking the game's own bytes).</summary>
    public nint Pristine(string id) { var r = Table.Rva(id); return r < 0 ? 0 : searchBase + r; }
    public int Rva(string id) => Table.Rva(id);

    /// <summary>Why a feature is off, in a few words ("" when it's on).</summary>
    public string WhyOff(GameFeature f)
    {
        if (Ok(f)) return "";
        if (Error.Length > 0) return "the self-test couldn't run (" + Error + ")";
        if (!VerifiedBuild && !AllowUnverified) return "this game build isn't the verified one, and features on other builds are turned off (Diagnostics, Game memory)";
        var missing = new List<string>();
        foreach (var p in Table.Probes) if ((p.Features & (ulong)f) != 0 && !p.Found) missing.Add(p.Id);
        foreach (var c in Checks) if ((c.Features & (ulong)f) != 0 && !c.Ok) missing.Add(c.Name + " moved");
        return missing.Count == 0 ? "off" : "the game changed what it needs (" + string.Join(", ", missing) + ")";
    }

    /// <summary>The off text for a status line.</summary>
    public string Off(GameFeature f) => "Off: " + WhyOff(f) + ".";

    public string Build => VerifiedBuild
        ? $"the verified build ({GameProbeTable.VerifiedName})"
        : $"not the verified build ({GameProbeTable.VerifiedName}); this game is {(GameVersion.Length > 0 ? GameVersion : "an unknown version")}";

    public string Summary()
    {
        var found = Table.Probes.Count(p => p.Found);
        var off = GameProbeTable.Features.Where(f => !Ok(f.Feature)).Select(f => f.Label).ToList();
        var csBad = Checks.Count(c => !c.Ok);
        var head = $"Game memory self-test: {Build}; {found} of {Table.Probes.Count} probes found"
            + (csBad > 0 ? $", {csBad} ClientStructs check(s) disagree" : "") + $", in {Milliseconds} ms; ";
        if (Error.Length > 0) return head + "every feature off: the self-test couldn't run (" + Error + ").";
        if (!VerifiedBuild && !AllowUnverified) return head + "every feature off: features on other game builds are turned off (below).";
        return head + (off.Count == 0 ? "every feature on." : $"off ({off.Count} of {GameProbeTable.Features.Length}): " + string.Join(", ", off) + ".");
    }

    public string Report()
    {
        var sb = new StringBuilder();
        sb.AppendLine(Summary());
        sb.AppendLine($"exe SHA-256 {Hash}; the table was made for {GameProbeTable.VerifiedHash} ({GameProbeTable.VerifiedName}); "
            + $"features on other builds {(AllowUnverified ? "allowed" : "turned off")}");
        if (Error.Length > 0) sb.AppendLine("error: " + Error);
        sb.AppendLine("Features:");
        foreach (var f in GameProbeTable.Features)
        {
            var bit = (ulong)f.Feature;
            var nc = Checks.Count(c => (c.Features & bit) != 0);
            var detail = f.CsOnly ? "ClientStructs only"
                : $"{Table.Count(bit, true)} of {Table.Count(bit, false)} probes" + (nc > 0 ? $", {nc} ClientStructs checks" : "");
            sb.AppendLine($"  {f.Label}: {(Ok(f.Feature) ? "on" : "off: " + WhyOff(f.Feature))} ({detail})");
        }
        sb.AppendLine("Probes:");
        foreach (var p in Table.Probes)
            sb.AppendLine($"  {(p.Found ? "ok  " : "MISS")} {p.Id}: {p.Status}  ({p.What})");
        sb.AppendLine("ClientStructs addresses:");
        foreach (var a in AddressChecks) sb.AppendLine($"  {a.Probe} = {a.Name}: {a.Status}");
        sb.AppendLine("ClientStructs checks:");
        foreach (var c in Checks)
            sb.AppendLine($"  {(c.Ok ? (c.Checked ? "ok  " : "n/a ") : "MOVED")} {c.Name}: {c.Status}");
        return sb.ToString();
    }
}
