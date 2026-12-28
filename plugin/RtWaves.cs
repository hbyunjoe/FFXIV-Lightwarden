using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO.MemoryMappedFiles;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.LayoutEngine;
using FFXIVClientStructs.FFXIV.Client.LayoutEngine.Layer;
using SceneCameraManager = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.CameraManager;
using SceneObject = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.Object;
using SceneObjectType = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.ObjectType;

namespace Lightwarden;

internal sealed unsafe class RtWaves : IDisposable
{
    private const string MappingName = @"Local\Lightwarden.RTWaves.v1";
    private const uint Magic = 0x3157524Cu, Version = 1u, Clocks = 1u, Hold = 2u;
    private const int HeadSize = 64, EntrySize = 8, Most = 1024, Size = HeadSize + EntrySize * Most;
    private const int Near = 96, Every = 8;

    private static readonly string[] Reads =
    {
        "0F B7 41 20 66 89 41 24 F3 0F 59 05 ?? ?? ?? ?? F3 48 0F 2C D0 66 03 C2 66 89 41 20",
        "44 0F B6 83 D6 00 00 00 8B 83 C0 00 00 00 45 0F B6 C8 48 89 74 24 48 41 80 E1 04 74 35 48 8B B3 98 00 00 00",
        "0F B6 86 CB 00 00 00 88 45 EB",
    };

    private struct Tree
    {
        public uint Row; public ulong Key; public Vector3 Pos; public float D2;
        public ushort Read, Run;
        public byte Sky, Flags; public bool Seen, Fresh;
    }
    private MemoryMappedFile? file;
    private MemoryMappedViewAccessor? view;
    private byte* ptr;
    private bool failed, closed, sent, checkedCode;
    private Task<string>? check;
    private string why = "not looked for yet";
    private bool known;
    private WaveRow[]? rows;
    private Tree[] trees = Array.Empty<Tree>();
    private uint setFile, setList, frame;
    private Vector3 sortedAt; private long sortedMs, stamp;
    private float ms = -1f;
    private int read, gone, still;
    private bool held;

    /// <summary>Once a frame (Plugin.RtFrame, the framework thread).</summary>
    public void Frame(bool on, LampBake? zone, ISigScanner scanner, bool hold)
    {
        held = hold;
        if (!on)
        {
            if (sent && ptr != null) Write(ReadOnlySpan<Tree>.Empty, 0u, 0u, Vector3.Zero, false);
            sent = false; rows = null; trees = Array.Empty<Tree>(); stamp = 0; ms = -1f;
            return;
        }
        if (!Ensure()) return;
        var t0 = Stopwatch.GetTimestamp();
        if (check == null) check = Task.Run(() => LookThrough(scanner));
        else if (!checkedCode && check.IsCompleted)
        {
            checkedCode = true;
            why = check.IsCompletedSuccessfully ? check.Result : check.Exception?.GetBaseException().Message ?? "stopped";
            known = why.Length == 0;
            if (!known) Plugin.Log.Information($"Lightwarden: the trees' clocks aren't read ({why}): each keeps its own.");
        }
        var cams = SceneCameraManager.Instance();
        if (cams == null || cams->CurrentCamera == null) return;
        Vector3 cam = cams->CurrentCamera->Object.Position;
        if (!float.IsFinite(cam.X + cam.Y + cam.Z)) return;
        uint f = 0u, l = 0u;
        var set = known ? zone?.WavesTraced(out f, out l) : null;
        if (set == null) { rows = null; trees = Array.Empty<Tree>(); }
        else if (!ReferenceEquals(set, rows)) Take(set, f, l);
        if (trees.Length > 0) { Sort(cam); Step(); }
        Write(trees.AsSpan(0, Math.Min(trees.Length, Most)), setFile, setList, cam, known);
        sent = true;
        var took = (float)Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
        ms = ms < 0f ? took : ms * 0.95f + took * 0.05f;
    }

    /// <summary>The tab's line.</summary>
    public string Line()
    {
        if (failed) return "  Their clocks: the shared block couldn't be made.";
        if (!known)
            return $"  Their clocks: each tree keeps its own time ({(checkedCode ? why : "the game's are being looked for")}).";
        return string.Format(CultureInfo.InvariantCulture, "  Their clocks: {0} tree(s) in the world traced; read last frame {1}, "
            + "not there {2}, held still by the game {3}; {4:0.000} ms.", trees.Length, read, gone, still, Math.Max(ms, 0f));
    }

    private void Take(WaveRow[] set, uint f, uint l)
    {
        var old = new Dictionary<ulong, Tree>(trees.Length);
        foreach (ref readonly var t in trees.AsSpan()) old[t.Key] = t;
        var now = new Tree[set.Length];
        for (var i = 0; i < set.Length; i++)
        {
            if (old.TryGetValue(set[i].Key, out var t)) now[i] = t;
            else now[i] = new Tree { Sky = 255 };
            now[i].Row = set[i].Row; now[i].Key = set[i].Key; now[i].Pos = set[i].Pos;
        }
        trees = now; rows = set; setFile = f; setList = l; sortedMs = 0;
    }

    private void Sort(Vector3 cam)
    {
        var now = Environment.TickCount64;
        if (sortedMs != 0 && now - sortedMs < 500 && Vector3.DistanceSquared(cam, sortedAt) < 16f) return;
        for (var i = 0; i < trees.Length; i++) trees[i].D2 = Vector3.DistanceSquared(trees[i].Pos, cam);
        Array.Sort(trees, static (a, b) => a.D2.CompareTo(b.D2));
        sortedMs = now; sortedAt = cam;
    }

    private void Step()
    {
        frame++;
        var tick = Stopwatch.GetTimestamp();
        var dt = stamp == 0 ? 0f : (float)Stopwatch.GetElapsedTime(stamp, tick).TotalSeconds;
        stamp = tick;
        var step = held ? (ushort)0 : (ushort)(Math.Clamp(dt, 0f, 0.25f) * 512f);
        read = gone = still = 0;
        var world = LayoutWorld.Instance();
        var layout = world == null ? null : world->ActiveLayout;
        if (layout == null) return;
        var type = InstanceType.BgPart;
        if (!layout->InstancesByType.TryGetValuePointer(in type, out var bb) || bb == null || bb->Value == null) return;
        var found = false;
        var n = Math.Min(trees.Length, Most);
        for (var i = 0; i < n; i++)
        {
            ref var t = ref trees[i];
            if (i >= Near && (i + frame) % Every != 0) { t.Run += step; t.Fresh = false; if (t.Flags != 0) still++; continue; }
            var k = t.Key;
            var there = bb->Value->TryGetValuePointer(in k, out var ip) && ip != null && ip->Value != null;
            var g = there ? (SceneObject*)((BgPartsLayoutInstance*)ip->Value)->GraphicsObject : null;
            if (g == null || g->GetObjectType() != SceneObjectType.BgObject) { t.Run += step; t.Fresh = false; gone++; continue; }
            read++;
            if (!State((byte*)g, out var clock, out var sky)) { t.Flags = 1; t.Seen = t.Fresh = false; still++; continue; }
            t.Flags = 0; t.Sky = sky;
            if (!t.Seen || clock != t.Read)
            {
                var d = (ushort)(clock - t.Read);
                if (!found && t.Fresh && t.Seen && d is > 0 and < 256) { step = d; found = true; }
                t.Run = t.Read = clock; t.Seen = t.Fresh = true;
            }
            else if (held) t.Run = clock;
            else t.Run += step;
        }
    }

    private static bool State(byte* part, out ushort clock, out byte sky)
    {
        clock = 0; sky = part[0xCB];
        var kinds = *(uint*)(part + 0xC0); var at = *(byte**)(part + 0x98); byte* s = null;
        if ((part[0xD6] & 4) == 0) { if (kinds == 1u) s = at; }
        else if (at != null)
            for (; kinds != 0u; kinds >>= 4, at += 8)
            {
                var n = kinds & 15u;
                if (n == 1u) s = *(byte**)at;
                if (n >= 1u) break;
            }
        if (s == null || ((nuint)s & 7) != 0) return false;
        clock = *(ushort*)(s + 0x20);
        return true;
    }

    private void Write(ReadOnlySpan<Tree> t, uint f, uint l, Vector3 cam, bool clocks)
    {
        var seqPtr = (uint*)(ptr + 8);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)(ptr + 12) = (uint)t.Length; *(uint*)(ptr + 16) = f; *(uint*)(ptr + 20) = l;
        *(uint*)(ptr + 24) = (clocks ? Clocks : 0u) | (held ? Hold : 0u);
        *(Vector3*)(ptr + 28) = cam;
        for (var i = 0; i < t.Length; i++)
        {
            var e = ptr + HeadSize + EntrySize * i;
            *(uint*)e = t[i].Row; *(ushort*)(e + 4) = t[i].Run; e[6] = t[i].Sky; e[7] = t[i].Flags;
        }
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    private bool Ensure()
    {
        if (ptr != null) return true;
        if (failed || closed) return false;
        try
        {
            file = MemoryMappedFile.CreateOrOpen(MappingName, Size, MemoryMappedFileAccess.ReadWrite);
            view = file.CreateViewAccessor(0, Size, MemoryMappedFileAccess.ReadWrite);
            byte* p = null;
            view.SafeMemoryMappedViewHandle.AcquirePointer(ref p);
            ptr = p;
            Write(ReadOnlySpan<Tree>.Empty, 0u, 0u, Vector3.Zero, false);
            *(uint*)ptr = Magic; *(uint*)(ptr + 4) = Version;
            return true;
        }
        catch (Exception ex)
        {
            failed = true;
            Plugin.Log.Warning("Lightwarden: the trees' clocks can't be sent to the add-on: " + ex.Message);
            Drop();
            return false;
        }
    }
    private void Drop()
    {
        if (ptr != null) { try { view?.SafeMemoryMappedViewHandle.ReleasePointer(); } catch { } }
        ptr = null;
        try { view?.Dispose(); } catch { }
        try { file?.Dispose(); } catch { }
        view = null; file = null;
    }
    public void Dispose()
    {
        try { check?.Wait(3000); } catch { }
        if (ptr != null) Write(ReadOnlySpan<Tree>.Empty, 0u, 0u, Vector3.Zero, false);
        closed = true;
        Drop();
    }

    private static string LookThrough(ISigScanner scanner)
    {
        if (!scanner.IsCopy) return "the game's code isn't there to look through";
        var start = scanner.SearchBase + (nint)scanner.TextSectionOffset;
        var text = new ReadOnlySpan<byte>((void*)start, checked((int)scanner.TextSectionSize));
        for (var i = 0; i < Reads.Length; i++)
        {
            var n = Count(text, Reads[i]);
            if (n != 1) return $"the game's code isn't as it was: piece {i + 1} is there {n} times";
        }
        return "";
    }
    /// <summary>How often a pattern ("AB ?? CD") is in some bytes (pure; two is as good as more).</summary>
    internal static int Count(ReadOnlySpan<byte> text, string pattern)
    {
        var parts = pattern.Split(' ');
        var b = new byte[parts.Length]; var any = new bool[parts.Length];
        for (var i = 0; i < b.Length; i++) { any[i] = parts[i] == "??"; if (!any[i]) b[i] = Convert.ToByte(parts[i], 16); }
        var head = 0;
        while (head < b.Length && !any[head]) head++;
        var first = b.AsSpan(0, head);
        int n = 0, at = 0;
        while (n < 2)
        {
            var k = text[at..].IndexOf(first);
            if (k < 0) break;
            k += at;
            var ok = k + b.Length <= text.Length;
            for (var i = head; ok && i < b.Length; i++) ok = any[i] || text[k + i] == b[i];
            if (ok) n++;
            at = k + 1;
        }
        return n;
    }
}

internal readonly record struct WaveRow(uint Row, ulong Key, Vector3 Pos);

internal sealed unsafe partial class LampBake
{
    /// <summary>The parts with trees of the zone file and list the add-on traces now (null: none, or not known).</summary>
    internal WaveRow[]? WavesTraced(out uint fileSeq, out uint listSeq)
    {
        fileSeq = ZoneTraced; listSeq = ZoneListTaken;
        if (fileSeq == 0u) return null;
        foreach (var s in zoneDynSets) if (s.Keys != null && s.File == fileSeq && s.List == listSeq) return s.Waves;
        return null;
    }
    private static bool WaveKey(ulong key) => key != 0UL && key < ZoneSceneKey;
    private static WaveRow[] WavesOfFile(BakeData b, List<PartRec> parts, Dictionary<string, ModelData?> models)
    {
        var r = new List<WaveRow>();
        for (var i = 0; i < b.Instances.Count && i < b.InstPart.Count; i++)
        {
            var p = parts[b.InstPart[i]];
            if (WaveKey(p.LayoutKey) && models.TryGetValue(p.Path, out var m) && m is { Sways: true })
                r.Add(new WaveRow((uint)i, p.LayoutKey, p.Pos));
        }
        return r.ToArray();
    }
    private static WaveRow[] WavesOfList(ZSnap[] parts, int nStill)
    {
        var r = new List<WaveRow>();
        for (var i = 0; i < nStill; i++)
            if (WaveKey(parts[i].Key) && parts[i].Model.Sways) r.Add(new WaveRow((uint)i, parts[i].Key, parts[i].Pos));
        return r.ToArray();
    }
}
