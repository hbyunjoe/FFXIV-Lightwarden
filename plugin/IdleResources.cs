using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Dalamud.Bindings.ImGui;
using Dalamud.Plugin.Services;

namespace Lightwarden;

internal sealed unsafe class IdleResources
{
    private readonly record struct Code(int Size, ulong Sum, int[] Addresses);
    internal enum Rule : byte { Stays, Buffer, IndexBuffer, ConstantBuffer, Texture }
    private static readonly (Rule Rule, Code? Begins, Code Ends)[] Kinds =
    [
        (Rule.Buffer, new(128, 0xA941D395869D6B34, [8, 76]), new(75, 0x51BD7C63489C12C6, [8, 41])),
        (Rule.Buffer, new(128, 0x5466BD826AAF7764, [8, 76]), new(75, 0x127231A9C6CEF966, [8, 41])),
        (Rule.IndexBuffer, new(136, 0x0C0E936E2DB11E97, [8, 84]), new(80, 0xEF45C9457103E325, [8, 46])),
        (Rule.ConstantBuffer, null, new(164, 0x167E655C98BA3BEA, [12, 48, 121])),
        (Rule.Texture, new(264, 0xE30662B31554FA7F, [99, 120]), new(543, 0xD8F013632A51F9CE, [134, 140, 250, 330, 396, 459])),
    ];
    private static readonly Code OffCode = new(117, 0x6ABAFCBE6430E4E9, [12, 18, 51, 60, 69, 101, 113]);
    private const string OffStarts = "40 53 48 83 EC 20 48 8B D9 48 8D 0D ?? ?? ?? ?? FF 15 ?? ?? ?? ?? 48 8B 4B 08 33 D2 48 8B 43 10 48 85 C9 74 06 48 89 41 10";
    private const int Most = 4000, Rest = 60;

    private ISigScanner? scan;
    private delegate* unmanaged<nint, void> off;
    private nint gate;
    private nint* first;
    private bool tried;
    private int rest;
    private long taken;
    private int left;
    private readonly Dictionary<nint, Rule> rules = [];

    [DllImport("kernel32.dll", ExactSpelling = true)] private static extern void EnterCriticalSection(nint s);
    [DllImport("kernel32.dll", ExactSpelling = true)] private static extern void LeaveCriticalSection(nint s);

    /// <summary>Why it can't be done with this version of the game ("" it can, or it wasn't tried yet).</summary>
    public string Problem { get; private set; } = "";
    public long Taken => taken;
    public int Left => left;
    public bool Looked { get; private set; }

    /// <summary>Each frame update, on the game's main thread, whose the list's two rounds are.</summary>
    public void Frame(ISigScanner scanner)
    {
        if (!tried)
        {
            tried = true;
            try { Find(scanner, out off, out gate, out first); scan = scanner; }
            catch (Exception ex) { Problem = ex.Message; }
            Plugin.Log.Information("Lightwarden: the game's resources with nothing to do: " + (Problem.Length > 0 ? "left as they are: " + Problem + "." : "taken off its list."));
        }
        if (scan == null || --rest > 0) return;
        rest = Look() ? 1 : Rest;
    }

    private static byte* Called(byte* four) => four + 4 + *(int*)four;

    internal static void Find(ISigScanner scanner, out delegate* unmanaged<nint, void> off, out nint gate, out nint* first)
    {
        var f = (byte*)scanner.ScanText(OffStarts);
        if (!SunTurns.Same(scanner, f, OffCode.Size, OffCode.Addresses, OffCode.Sum)) throw new InvalidOperationException("the way off the list isn't the one that was read");
        gate = (nint)Called(f + 12);
        first = (nint*)Called(f + 51);
        var t = Ahead.FrameEnd(scanner);
        if (t == null || Called(t + 0x69E) != (byte*)gate || Called(t + 0x6AB) != (byte*)first || Called(t + 0xAB8) != (byte*)gate || Called(t + 0xAC5) != (byte*)first)
            throw new InvalidOperationException("the game's rounds through it aren't the ones that were read");
        off = (delegate* unmanaged<nint, void>)f;
    }

    /// <summary>Which rule a kind goes by.</summary>
    internal static Rule RuleOf(ISigScanner scanner, nint table)
    {
        byte* begins = ((byte**)table)[1], ends = ((byte**)table)[2];
        foreach (var k in Kinds)
        {
            if (!SunTurns.Same(scanner, ends, k.Ends.Size, k.Ends.Addresses, k.Ends.Sum)) continue;
            if (k.Begins is { } b ? SunTurns.Same(scanner, begins, b.Size, b.Addresses, b.Sum) : begins[0] == 0xC2 && begins[1] == 0 && begins[2] == 0) return k.Rule;
        }
        return Rule.Stays;
    }

    /// <summary>Nothing to do in either round, ever.</summary>
    internal static bool Idle(Rule rule, byte* r) => rule switch
    {
        Rule.Buffer => (*(uint*)(r + 0x1C) & 0x11u) == 0u,
        Rule.IndexBuffer => (*(uint*)(r + 0x20) & 0x11u) == 0u || (*(uint*)(r + 0x20) & 0x40u) != 0u,
        Rule.ConstantBuffer => (*(uint*)(r - 0x14) & 0x4000u) == 0u,
        Rule.Texture => (*(uint*)(r + 0x3C) & 0x2000u) == 0u && (*(uint*)(r + 0x3C) & 0x100010u) != 0x100010u,
        _ => false,
    };

    private bool Look()
    {
        int gone = 0, stay = 0;
        nint kind = 0;
        var rule = Rule.Stays;
        EnterCriticalSection(gate);
        try
        {
            for (var r = *first; r != 0 && gone < Most;)
            {
                var next = *(nint*)(r + 0x10);
                var table = *(nint*)r;
                if (table != kind)
                {
                    if (!rules.TryGetValue(table, out rule)) rules[table] = rule = RuleOf(scan!, table);
                    kind = table;
                }
                if (Idle(rule, (byte*)r)) { off(r); gone++; }
                else stay++;
                r = next;
            }
        }
        finally { LeaveCriticalSection(gate); }
        taken += gone;
        left = stay;
        Looked = true;
        return gone >= Most;
    }
}

public sealed partial class Plugin
{
    private readonly IdleResources idleResources = new();

    /// <summary>Each frame update.</summary>
    private void IdleResourcesFrame() { if (LwOn && config.IdleResourcesOff) idleResources.Frame(Scanner); }

    /// <summary>What it did, for the window.</summary>
    private string IdleResourcesText()
    {
        if (!config.IdleResourcesOff) return "off";
        if (idleResources.Problem.Length > 0) return "not with this version of the game: " + idleResources.Problem;
        if (!idleResources.Looked) return "in a moment";
        return $"{idleResources.Taken:N0} taken off the game's list since it started, {idleResources.Left:N0} left in it";
    }

    private static bool DrawIdleResources(Plugin p, Configuration c)
    {
        var changed = Ui.Checkbox("Skip resources with nothing to do##idle", ref c.IdleResourcesOff);
        if (ImGui.IsItemHovered()) Ui.Tip("Between two frames the game goes through every buffer and texture it holds, twice, tens of thousands of them in towns, though nearly all have nothing to do then. "
            + "On: those are taken off that list. The picture stays the same.\nSaves 1 to 4 ms a frame of the time between two frames, most where the processor is the limit.");
        if (c.IdleResourcesOff && Ui.ShowExp) ImGui.TextDisabled("Now: " + p.IdleResourcesText() + ".");
        return changed;
    }
}
