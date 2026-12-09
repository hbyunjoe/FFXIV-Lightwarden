using System;
using System.Collections.Generic;
using System.IO.MemoryMappedFiles;
using System.Text;
using System.Threading;

namespace Lightwarden;

// (plugin 1.116, add-on 1.115) ReShade controls in the plugin: the bridge to the add-on's fx_controls.hpp. Its own named shared memory,
// Local\Lightwarden.FxControls.v1 (must match fx_controls.hpp), made here when a ReShade-controls tab is first drawn:
//   0      the header (Hdr's offsets below)
//   4096   the change queue: 256 entries of 256 bytes, written here (QHead counts the entries written; the add-on's QDone those consumed)
//   69632  the LUT list: 256 entries of 176 bytes (LutSeq odd while the add-on writes)
//   114688 the values: 16 bytes per uniform, then one slot per technique (ValSeq odd while written)
//   180224 the structure (1 MB; StructSeq odd while written): see ParseStructure
// The add-on reads the values only while a tab here is drawn (Watch() writes the tick every frame), so nothing is read otherwise.
// Edits are coalesced per control (the latest value only) and written once a frame; until the add-on has applied an edit and read
// the values again, the control shows the value sent (so a slider being dragged doesn't jump back).
internal sealed unsafe class FxControls : IDisposable
{
    public const string MappingName = @"Local\Lightwarden.FxControls.v1";
    public const uint Magic = 0x4346574C;   // 'LWFC'
    public const uint Version = 1;
    public const uint AddonMinor = 215;     // the add-on that knows it (1.115)
    public const uint BackupMinor = 217;    // (1.207.2) the add-on that keeps the preset's safety copy in %LOCALAPPDATA%\Lightwarden
    public const uint UseCopyMinor = 217;   // (1.207.2) the add-on that copies a preset ReShade can't write and switches to the copy (QUseCopy)
    public const uint OrderMinor = 216;     // (1.207.1) the add-on that puts our six effects in order (QOrder) and says whether they are
    public const uint PresentMinor = 218;   // (1.208.0) the add-on that applies our edits at ReShade's present event (safe beside REST)
    private const int QueueOff = 4096, QueueN = 256, EntryBytes = 256;
    private const int LutOff = QueueOff + QueueN * EntryBytes, LutN = 256, LutEntry = 176;
    private const int ValOff = LutOff + LutN * LutEntry, ValBytes = 65536;
    private const int StructOff = ValOff + ValBytes, StructBytes = 1 << 20;
    private const int Size = StructOff + StructBytes;

    // header offsets (fx_controls.hpp's Hdr)
    private const int HStructSeq = 8, HStructBytes = 12, HValSeq = 16, HValCount = 20, HValStruct = 24, HStatus = 28, HSaves = 32, HLastSave = 36,
        HQDone = 40, HQHead = 44, HWatch = 48, HFlags = 52, HScanReq = 56, HScanDone = 60, HLutSeq = 64, HLutCount = 68, HBrowseStatus = 72,
        HBrowseN = 76, HBrowseHash = 80, HSaveReq = 84, HEvents = 88, HAddonMinor = 92, HBackups = 96, HDropped = 100, HRefused = 104,
        HSerialDone = 112, HCopyResult = 116, HCopySerial = 120, HBrowseName = 128, HPreset = 384;

    public const uint StRuntime = 1, StRead = 2, StBusy = 4, StPending = 8, StWatch = 16, StBackup = 32, StCopyFailed = 64, StGaveUp = 128,
        StLutWorker = 256, StTempPreset = 512,   // 512: ReShade is on a .lightwarden-load.ini (a test build's)
        StManual = 1024, StRequested = 2048,      // ReShade's Auto Save off (as handed over); a "Save preset" click waiting
        StOrderWrong = 4096, StOrderKnown = 8192, // (1.207.1) our six out of their drawing order; at least two of them there (a tab open)
        StBeside = 16384;                         // (1.207.2) the session's safety copy is beside the preset: the data folder refused it
    private const uint QUniform = 1, QTechnique = 2, QDefine = 3, QBrowsePick = 4, QBrowseReload = 6, QToggleTech = 7, QToggleUniform = 8, QOrder = 9, QUseCopy = 10;

    public sealed class Tech { public string Name = "", Label = ""; public int Slot; public bool Hidden; }
    public sealed class Uni
    {
        public string Name = "", UiType = "", Label = "", Category = "", Tooltip = "", Units = "";
        public string[] Items = Array.Empty<string>();
        public int Base, Comps = 1, Slot;   // Base 0 float, 1 int, 2 uint, 3 bool
        public bool Hidden, NoReset, NoSave, CategoryClosed;
        public float Min, Max, Step;
    }
    public sealed class Define { public string Name = "", Value = ""; public int Scope; }   // Scope 0 not set (the file's default), 1 the effect's, 2 the preset's or global
    public sealed class Effect
    {
        public string File = "";
        public bool Loaded;
        public readonly List<Tech> Techs = new();
        public readonly List<Uni> Unis = new();
        public readonly List<Define> Defines = new();
        public Uni? FindUni(string n) { foreach (var u in Unis) if (u.Name == n) return u; return null; }
        public Tech? FindTech(string n) { foreach (var t in Techs) if (t.Name == n) return t; return null; }
    }
    public sealed class LutFile { public string Name = ""; public uint Hash, N, Status, Kind; public byte[] Swatch = new byte[48]; }

    private MemoryMappedFile? file;
    private MemoryMappedViewAccessor? view;
    private byte* ptr;
    private uint structSeq = 0xFFFFFFFF, valSeq = 0xFFFFFFFF, lutSeq = 0xFFFFFFFF;
    private uint[] values = Array.Empty<uint>();
    private uint serial;
    private readonly Dictionary<string, Effect> effects = new(StringComparer.Ordinal);
    private readonly List<LutFile> luts = new();
    // edits waiting to be written (the latest per control), in the order first asked
    private readonly List<(string key, uint kind, string effect, string name, string text, uint[] v, int count)> pending = new();
    // values sent and not yet seen back: key -> (values, serial, when)
    private readonly Dictionary<string, (uint[] v, uint serial, long tick)> local = new(StringComparer.Ordinal);
    public bool Open => ptr != null;
    public bool HasStructure => effects.Count > 0;
    public uint StructureSeq => structSeq;
    public string Error = "";

    public IReadOnlyList<LutFile> Luts => luts;

    // the mapping made (or opened) on first use
    public bool Ensure()
    {
        if (ptr != null) return true;
        try
        {
            file = MemoryMappedFile.CreateOrOpen(MappingName, Size, MemoryMappedFileAccess.ReadWrite);
            view = file.CreateViewAccessor(0, Size, MemoryMappedFileAccess.ReadWrite);
            byte* p = null;
            view.SafeMemoryMappedViewHandle.AcquirePointer(ref p);
            ptr = p;
            if (*(uint*)(ptr + 0) != Magic || *(uint*)(ptr + 4) != Version)
            {
                *(uint*)(ptr + 4) = Version;
                Thread.MemoryBarrier();
                *(uint*)(ptr + 0) = Magic;
            }
            return true;
        }
        catch (Exception e) { Error = e.Message; return false; }
    }

    private uint R(int off) => Volatile.Read(ref *(uint*)(ptr + off));
    private void W(int off, uint v) => Volatile.Write(ref *(uint*)(ptr + off), v);
    private string Str(int off, int cap)
    {
        var n = 0;
        while (n < cap && ptr[off + n] != 0) n++;
        return Encoding.UTF8.GetString(ptr + off, n);
    }

    // ------------------------------------------------------------------ what the add-on reports
    public uint Status => ptr != null ? R(HStatus) : 0;
    public uint AddonSeen => ptr != null ? R(HAddonMinor) : 0;   // 215 once the add-on opened the mapping ((1.207.1) 216: QOrder; (1.207.2) 217: BackupInData; (1.208.0) 218)
    /// <summary>(1.207.2) The session's safety copy is in %LOCALAPPDATA%\Lightwarden\preset-backups (an older add-on, or one the data
    /// folder refused, keeps it in "Lightwarden backups" beside the preset).</summary>
    public bool BackupInData => ptr != null && R(HAddonMinor) >= BackupMinor && (R(HStatus) & StBeside) == 0;
    /// <summary>(1.207.1) Our six effects drawn after the game's light are out of their drawing order in ReShade's list (checked by
    /// the add-on about once a second while a tab is open).</summary>
    public bool OrderWrong => ptr != null && R(HAddonMinor) >= OrderMinor && (R(HStatus) & (StOrderWrong | StOrderKnown)) == (StOrderWrong | StOrderKnown);
    public bool OrderRight => ptr != null && R(HAddonMinor) >= OrderMinor && (R(HStatus) & (StOrderWrong | StOrderKnown)) == StOrderKnown;
    public uint Saves => ptr != null ? R(HSaves) : 0;
    public uint LastSaveTick => ptr != null ? R(HLastSave) : 0;
    public uint Backups => ptr != null ? R(HBackups) : 0;
    public uint Dropped => ptr != null ? R(HDropped) : 0;
    public uint Refused => ptr != null ? R(HRefused) : 0;
    public uint BrowseStatus => ptr != null ? R(HBrowseStatus) : 0;
    public uint BrowseN => ptr != null ? R(HBrowseN) : 0;
    public uint BrowseHash => ptr != null ? R(HBrowseHash) : 0;
    public string BrowseName => ptr != null ? Str(HBrowseName, 256) : "";
    public string Preset => ptr != null ? Str(HPreset, 512) : "";
    /// <summary>(1.207.2) The add-on's last "use a copy": 0 none yet, 1 switched to the copy, 2 no data folder, 3 the copy failed, 4 no
    /// preset, 5 the preset can be written now (nothing done), 6 ReShade didn't take the copy (deleted again).</summary>
    public uint CopyResult => ptr != null ? R(HCopyResult) : 0;
    /// <summary>(1.207.2) + 1 at each answer to a "use a copy" (a click's answer: this changing).</summary>
    public uint CopySerial => ptr != null ? R(HCopySerial) : 0;
    public uint Events => ptr != null ? R(HEvents) : 0;
    public bool ScanDone => ptr != null && R(HScanDone) == R(HScanReq);
    public int QueueWaiting => ptr != null ? (int)(R(HQHead) - R(HQDone)) + pending.Count : pending.Count;

    public Effect? Get(string fx) => effects.TryGetValue(fx, out var e) ? e : null;

    // the plugin draws a controls tab this frame: the add-on reads the values while this is fresh
    public void Watch()
    {
        if (!Ensure()) return;
        W(HWatch, (uint)Environment.TickCount64);
    }

    public bool LutBefore
    {
        get => ptr != null && (R(HFlags) & 1u) != 0;
        set { if (!Ensure()) return; var f = R(HFlags); W(HFlags, value ? f | 1u : f & ~1u); }
    }

    public void RequestScan() { if (Ensure()) W(HScanReq, R(HScanReq) + 1); }

    // ReShade's Auto Save handed to the add-on (flags bit 1 off, bit 2 known); with it off the add-on saves only on RequestSave()
    public void SetSaveMode(bool? autoSave)
    {
        if (ptr == null) return;
        var f = R(HFlags) & ~6u;
        if (autoSave != null) f |= 4u | (autoSave.Value ? 0u : 2u);
        if (f != R(HFlags)) W(HFlags, f);
    }
    public void RequestSave() { if (Ensure()) W(HSaveReq, R(HSaveReq) + 1); }

    // ------------------------------------------------------------------ once a frame: what changed read, edits written
    // (the UI's thread: Dalamud draws on the game's render thread, its framework update runs on another; the hotkeys queue edits from
    // there, so the queue and the shown values are under one lock)
    private readonly object sync = new();
    public void Tick()
    {
        if (ptr == null) return;
        lock (sync)
        {
            try
            {
                ReadStructure();
                ReadValues();
                ReadLuts();
                Flush();
            }
            catch (Exception e) { Error = e.Message; }
        }
    }
    // edits written without reading anything (the framework update: the hotkeys work with no tab open)
    public void FlushOnly()
    {
        if (ptr == null) return;
        lock (sync)
        {
            try { Flush(); } catch (Exception e) { Error = e.Message; }
        }
    }

    private void ReadStructure()
    {
        var s0 = R(HStructSeq);
        if (s0 == structSeq || (s0 & 1u) != 0) return;
        Thread.MemoryBarrier();
        var n = (int)Math.Min(R(HStructBytes), (uint)StructBytes);
        var bytes = new byte[n];
        fixed (byte* d = bytes) Buffer.MemoryCopy(ptr + StructOff, d, n, n);
        Thread.MemoryBarrier();
        if (R(HStructSeq) != s0) return;   // rewritten meanwhile: next frame
        var parsed = ParseStructure(bytes);
        effects.Clear();
        foreach (var e in parsed) effects[e.File] = e;
        structSeq = s0;
        valSeq = 0xFFFFFFFF;
    }

    // the add-on's Writer (fx_controls.hpp read_structure)
    public static List<Effect> ParseStructure(byte[] b)
    {
        var list = new List<Effect>();
        var at = 0;
        uint U32() { var v = BitConverter.ToUInt32(b, at); at += 4; return v; }
        int U16() { var v = BitConverter.ToUInt16(b, at); at += 2; return v; }
        byte U8() => b[at++];
        float F32() { var v = BitConverter.ToSingle(b, at); at += 4; return v; }
        string S() { var n = U16(); var s = Encoding.UTF8.GetString(b, at, n); at += n; return s; }
        if (b.Length < 4) return list;
        var ne = (int)U32();
        for (var i = 0; i < ne && at < b.Length; i++)
        {
            var e = new Effect { File = S() };
            e.Loaded = (U32() & 1u) != 0;
            var nt = U16();
            for (var k = 0; k < nt; k++)
            {
                var t = new Tech { Name = S(), Label = S() };
                t.Slot = (int)U32();
                t.Hidden = (U32() & 1u) != 0;
                e.Techs.Add(t);
            }
            var nu = U16();
            for (var k = 0; k < nu; k++)
            {
                var u = new Uni { Name = S() };
                u.Base = U8(); u.Comps = Math.Clamp((int)U8(), 1, 4);
                var f = U8(); U8();
                u.Hidden = (f & 1) != 0; u.NoReset = (f & 2) != 0; u.NoSave = (f & 4) != 0; u.CategoryClosed = (f & 8) != 0;
                u.Min = F32(); u.Max = F32(); u.Step = F32();
                u.Slot = (int)U32();
                u.UiType = S(); u.Label = S(); u.Category = S(); u.Tooltip = S();
                var items = S();
                u.Items = items.Length == 0 ? Array.Empty<string>() : items.TrimEnd('\0').Split('\0');
                u.Units = S();
                e.Unis.Add(u);
            }
            var nd = U16();
            for (var k = 0; k < nd; k++)
            {
                var d = new Define { Name = S(), Value = S() };
                d.Scope = U8();
                e.Defines.Add(d);
            }
            list.Add(e);
        }
        return list;
    }

    private void ReadValues()
    {
        var s0 = R(HValSeq);
        if (s0 == valSeq || (s0 & 1u) != 0) return;
        if (R(HValStruct) != structSeq) return;   // for another structure
        var done = R(HSerialDone);   // (read first: the add-on applies, then publishes)
        Thread.MemoryBarrier();
        var n = (int)Math.Min(R(HValCount), (uint)(ValBytes / 16));
        var v = new uint[n * 4];
        fixed (uint* d = v) Buffer.MemoryCopy(ptr + ValOff, d, (long)n * 16, (long)n * 16);
        Thread.MemoryBarrier();
        if (R(HValSeq) != s0) return;
        values = v;
        valSeq = s0;
        // sent values the add-on has applied (and read again since) need no local copy now
        var now = Environment.TickCount64;
        var gone = new List<string>();
        foreach (var (k, l) in local)
            if ((l.serial != 0xFFFFFFFF && (int)(done - l.serial) >= 0) || now - l.tick > 1500) gone.Add(k);
        foreach (var k in gone) local.Remove(k);
    }

    private void ReadLuts()
    {
        var s0 = R(HLutSeq);
        if (s0 == lutSeq || (s0 & 1u) != 0) return;
        Thread.MemoryBarrier();
        var n = (int)Math.Min(R(HLutCount), (uint)LutN);
        var list = new List<LutFile>(n);
        for (var i = 0; i < n; i++)
        {
            var p = LutOff + i * LutEntry;
            var f = new LutFile { Name = Str(p, 112), Hash = R(p + 112), N = R(p + 116), Status = R(p + 120), Kind = R(p + 124) };
            for (var k = 0; k < 48; k++) f.Swatch[k] = ptr[p + 128 + k];
            list.Add(f);
        }
        Thread.MemoryBarrier();
        if (R(HLutSeq) != s0) return;
        luts.Clear();
        luts.AddRange(list);
        lutSeq = s0;
    }

    // ------------------------------------------------------------------ values (what's shown)
    private static string Key(string fx, string name) => fx + "|" + name;

    public bool TryValue(string fx, Uni u, out uint[] v)
    {
        lock (sync) if (local.TryGetValue(Key(fx, u.Name), out var l)) { v = l.v; return true; }
        v = new uint[4];
        if (u.Slot * 4 + 3 >= values.Length) return false;
        Array.Copy(values, u.Slot * 4, v, 0, 4);
        return true;
    }
    public bool TryTech(string fx, Tech t, out bool on)
    {
        lock (sync) if (local.TryGetValue(Key(fx, "#" + t.Name), out var l)) { on = l.v[0] != 0; return true; }
        on = false;
        if (t.Slot * 4 >= values.Length) return false;
        on = values[t.Slot * 4] != 0;
        return true;
    }
    public bool HaveValues => values.Length > 0 && valSeq != 0xFFFFFFFF;

    // ------------------------------------------------------------------ edits
    private void Queue(string key, uint kind, string fx, string name, string text, uint[] v, int count, bool showLocal)
    {
        if (!Ensure()) return;
        lock (sync)
        {
            var i = pending.FindIndex(x => x.key == key);
            var entry = (key, kind, fx, name, text, (uint[])v.Clone(), count);
            // (a toggle is never merged with an earlier one: two presses are two toggles)
            if (i >= 0 && kind != QToggleTech && kind != QToggleUniform) pending[i] = entry; else pending.Add(entry);
            if (showLocal) local[key] = ((uint[])v.Clone(), 0xFFFFFFFF, Environment.TickCount64);
        }
    }

    public void SetUniform(string fx, Uni u, uint[] v) => Queue(Key(fx, u.Name), QUniform, fx, u.Name, "", v, u.Comps, true);
    public void SetTechnique(string fx, Tech t, bool on) => Queue(Key(fx, "#" + t.Name), QTechnique, fx, t.Name, "", new[] { on ? 1u : 0u, 0u, 0u, 0u }, 1, true);
    public void SetDefine(string fx, string name, string value) => Queue(Key(fx, "!" + name), QDefine, fx, name, value, new uint[4], 0, false);
    public void PickLut(string name) => Queue("lut|pick", QBrowsePick, "", "", name, new[] { name.Length == 0 ? 0u : NameHash(name), 0u, 0u, 0u }, 1, false);
    public void ReloadLut() => Queue("lut|reload", QBrowseReload, "", "", "", new uint[4], 0, false);
    // (1.207.1) DoF, Motion Blur, Lens Flare, Lens, Grade and Finish put in that order, in the places they hold in ReShade's list
    // (fx_controls.hpp kQOrder); every other effect stays where it is. A preset save follows as for any edit.
    public void OrderEffects() => Queue("order", QOrder, "", "", "", new uint[4], 0, false);
    // (1.207.2) ReShade's preset, which Windows won't let the game write, copied into %LOCALAPPDATA%\Lightwarden\presets (never over a
    // file; the original left as it is) and ReShade switched to the copy (fx_controls.hpp kQUseCopy). His click only.
    public void UseWritableCopy() => Queue("usecopy", QUseCopy, "", "", "", new uint[4], 0, false);
    public void ToggleTechnique(string fx, string tech) => Queue(Key(fx, "^" + tech), QToggleTech, fx, tech, "", new uint[4], 0, false);
    public void ToggleUniform(string fx, string name, float onValue)
        => Queue(Key(fx, "^" + name), QToggleUniform, fx, name, "", new[] { BitConverter.SingleToUInt32Bits(onValue), 0u, 0u, 0u }, 1, false);

    // the add-on's name hash (lut_browse.hpp name_hash: FNV-1a of the lower-case UTF-8 name; 0 taken as 1)
    public static uint NameHash(string name)
    {
        var h = 2166136261u;
        foreach (var c0 in Encoding.UTF8.GetBytes(name))
        {
            var c = c0 >= (byte)'A' && c0 <= (byte)'Z' ? (byte)(c0 + 32) : c0;
            h = (h ^ c) * 16777619u;
        }
        return h == 0 ? 1u : h;
    }

    private void Flush()
    {
        if (pending.Count == 0) return;
        var head = R(HQHead);
        var done = R(HQDone);
        var written = 0;
        while (pending.Count > 0 && head - done < QueueN)
        {
            var (key, kind, fx, name, text, v, count) = pending[0];
            pending.RemoveAt(0);
            var p = ptr + QueueOff + (head % QueueN) * EntryBytes;
            new Span<byte>(p, EntryBytes).Clear();
            serial++;
            *(uint*)(p + 0) = kind;
            *(uint*)(p + 8) = (uint)count;
            *(uint*)(p + 12) = serial;
            for (var k = 0; k < 4; k++) *(uint*)(p + 16 + 4 * k) = v[k];
            PutStr(p + 32, 64, fx);
            PutStr(p + 96, 64, name);
            PutStr(p + 160, 96, text);
            if (local.TryGetValue(key, out var l)) local[key] = (l.v, serial, Environment.TickCount64);
            Thread.MemoryBarrier();
            head++;
            W(HQHead, head);
            written++;
        }
    }

    private static void PutStr(byte* p, int cap, string s)
    {
        var b = Encoding.UTF8.GetBytes(s);
        var n = Math.Min(b.Length, cap - 1);
        for (var i = 0; i < n; i++) p[i] = b[i];
        p[n] = 0;
    }

    // ------------------------------------------------------------------ value helpers
    public static float F(uint x) => BitConverter.UInt32BitsToSingle(x);
    public static uint U(float f) => BitConverter.SingleToUInt32Bits(f);

    public void Dispose()
    {
        try
        {
            if (ptr != null) { view?.SafeMemoryMappedViewHandle.ReleasePointer(); ptr = null; }
            view?.Dispose();
            file?.Dispose();
        }
        catch { /* unloading */ }
    }
}
