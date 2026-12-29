using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Linq;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.LayoutEngine;
using FFXIVClientStructs.FFXIV.Client.LayoutEngine.Layer;
using Lumina.Data.Files;
using Lumina.Models.Materials;
using Lumina.Models.Models;
using SceneObject = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.Object;
using SceneDrawObject = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.DrawObject;

namespace Lightwarden;

internal sealed unsafe class Shelter : IDisposable
{
    public const string MappingName = @"Local\Lightwarden.Shelter.v2";
    private const uint Magic = 0x4853574C;
    private const int N = ShelterMath.Window, Header = 64, RoofBytes = N * N * ShelterMath.Layers * 2, WaterBytes = N * N * 2,
        RoomBytes = N * N * ShelterRooms.Sent * 4, Size = Header + RoofBytes + WaterBytes + RoomBytes;
    public const uint UseRoofs = 1, UseRooms = 2, UseWaterSnow = 4, UseWaterPuddles = 8, UseDust = 16, UseDustRooms = 32;
    private const uint AnyRooms = UseRooms | UseDustRooms;
    public const float Reach = 240f;
    public const float PartMin = 1.5f;
    public const float NearFirst = 100f;
    public const float CheckNear = 80f;
    public const long WaitMost = 6000;
    public const long KeepBytes = 150L << 20;
    public const int FarTiles = 20;
    public const int MostTiles = 2400;
    public const float RoomsAgain = 8f;
    public const double WalkBudgetMs = 0.35, WalkBudgetFirstMs = 1.5;

    private sealed record Job(string Path, Matrix4x4 M, ulong Hash, Vector4 At, bool Ground, float X, float Z);
    private sealed class Store
    {
        public uint Zone; public bool Keep;
        public readonly Dictionary<long, ShelterMath.Tile> Tiles = new();
        public readonly Dictionary<ulong, Vector4> Parts = new();
        public readonly ConcurrentQueue<Job> Jobs = new();
        public volatile int Done, SentDone = -1, Full;
        public volatile bool Loaded, FromFile, Changed;
        public readonly List<ShelterMath.Water> Water = new();
        public volatile int WaterParts, WaterCells, RoomCells;
        public Dictionary<ulong, Vector4>? Kept;
        public int Triangles, Failed; public long ReadMs;
        public volatile Store? Replaces;
    }
    private sealed class Seen
    {
        public ulong Key, Hash; public Vector3 Pos, Scale; public Quaternion Rot; public string? Path; public long Walk;
        public bool Out, Placed;
    }

    private MemoryMappedFile? file;
    private MemoryMappedViewAccessor? view;
    private byte* ptr;
    private bool failed;
    private readonly object sendLock = new();
    private readonly ushort[] gathered = new ushort[N * N * ShelterMath.Layers];
    private readonly ushort[] window = new ushort[N * N * ShelterMath.Layers];
    private readonly ushort[] water = new ushort[N * N];
    private readonly ushort[] rooms = new ushort[N * N * ShelterRooms.Sent * 2];
    private ShelterRooms? roomMaker;

    private Store? store;
    private Task chain = Task.CompletedTask;
    private volatile bool stopping;
    private volatile int camTx, camTz;
    private int sentTx = int.MinValue, sentTz;
    private volatile uint uses;
    private volatile uint sentUses;
    private volatile float camY, sentY;
    private uint zone = uint.MaxValue;
    private readonly Dictionary<nint, Seen> seen = new();
    private readonly Dictionary<ulong, Vector4> asked = new();
    private readonly Dictionary<ulong, Vector4> keptWet = new();
    private readonly HashSet<ulong> present = new();
    private readonly List<(string Path, float X, float Z)> plates = new();
    private float plateHalf; private bool platesFound;
    private readonly Dictionary<string, Kind> kinds = new(StringComparer.OrdinalIgnoreCase);
    private long walkNo, nextWalk, startedAt, lastTick, lastNew, lastSave, rebuiltAt;
    private int askedN, goal = -1, nearest, missing, rebuilds;
    private bool ready, keepNow;
    private volatile bool working;
    private sealed class WalkState
    {
        public Vector3 Cam; public nint Layout; public ulong At; public long Ticks; public int Walked;
        public bool Fresh, FreshNear, AnyNear;
        public readonly List<(float D, Job J)> Jobs = new();
    }
    private WalkState? walk;
    private string gameVersion = "";
    private string error = "";

    public float WalkMs { get; private set; }
    public float SendMs { get; private set; }
    /// <summary>The buildings near you are in the map (or it has waited WaitMost for them).</summary>
    public bool ReadyFor(uint z) => failed || (ready && zone == z);
    public bool On => zone != uint.MaxValue;

    private static string Folder => LwData.Folder.Length > 0 ? Path.Combine(LwData.Folder, "roofs") : "";
    private static string FileOf(uint z) => Path.Combine(Folder, "zone-" + z.ToString(CultureInfo.InvariantCulture) + ".bin");

    private void Post(Action a) => chain = chain.ContinueWith(_ =>
    {
        try { a(); }
        catch (Exception ex) { error = ex.Message; Plugin.Log.Error(ex, "Lightwarden: the roofs' map."); }
    }, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);

    private bool Ensure()
    {
        if (ptr != null) return true;
        if (failed) return false;
        try
        {
            file = MemoryMappedFile.CreateOrOpen(MappingName, Size, MemoryMappedFileAccess.ReadWrite);
            view = file.CreateViewAccessor(0, Size, MemoryMappedFileAccess.ReadWrite);
            byte* p = null;
            view.SafeMemoryMappedViewHandle.AcquirePointer(ref p);
            ptr = p;
            *(uint*)(ptr + 0) = Magic;
            *(uint*)(ptr + 4) = 2;
            return true;
        }
        catch (Exception ex) { failed = true; error = ex.Message; return false; }
    }

    private void Send(Store? s, int tx0, int tz0, int tiles, uint madeFor = 0, float madeY = 0f)
    {
        lock (sendLock)
        {
            if (s != null && (stopping || !ReferenceEquals(s, store))) return;
            if (ptr == null && s == null) return;
            if (!Ensure()) return;
            var seqPtr = (uint*)(ptr + 8);
            var seq = Volatile.Read(ref *seqPtr);
            if ((seq & 1u) != 0) seq++;
            Volatile.Write(ref *seqPtr, seq + 1);
            Thread.MemoryBarrier();
            *(uint*)(ptr + 12) = s != null ? 1u : 0u;
            *(int*)(ptr + 16) = s != null ? tx0 * ShelterMath.TileN : 0; *(int*)(ptr + 20) = s != null ? tz0 * ShelterMath.TileN : 0;
            *(float*)(ptr + 24) = ShelterMath.Cell; *(uint*)(ptr + 28) = N;
            *(uint*)(ptr + 32) = s?.Zone ?? 0u; *(uint*)(ptr + 36) = (uint)tiles;
            *(uint*)(ptr + 40) = s != null ? madeFor : 0u;
            *(ulong*)(ptr + 48) = (ulong)Environment.TickCount64;
            if (s != null)
            {
                fixed (ushort* w = window) Buffer.MemoryCopy(w, ptr + Header, RoofBytes, RoofBytes);
                fixed (ushort* w = water) Buffer.MemoryCopy(w, ptr + Header + RoofBytes, WaterBytes, WaterBytes);
                fixed (ushort* w = rooms) Buffer.MemoryCopy(w, ptr + Header + RoofBytes + WaterBytes, RoomBytes, RoomBytes);
            }
            Thread.MemoryBarrier();
            Volatile.Write(ref *seqPtr, seq + 2);
            sentTx = s != null ? tx0 : int.MinValue; sentTz = tz0;
            sentUses = madeFor; sentY = madeY;
        }
    }

    private void Clear()
    {
        seen.Clear(); asked.Clear(); keptWet.Clear(); present.Clear(); plates.Clear(); platesFound = false; plateHalf = 0f; walk = null;
        askedN = 0; goal = -1; nearest = 0; missing = 0; ready = false; nextWalk = 0; error = "";
    }

    private void Leave()
    {
        var old = store;
        lock (sendLock) store = null;
        Send(null, 0, 0, 0);
        if (old != null) Post(() => SaveIfChanged(old));
        Clear();
        zone = uint.MaxValue;
    }

    /// <summary>(package 134) Once a frame before Frame.</summary>
    public void Air(float weather, float ground, float haze)
    {
        if (ptr == null) return;
        *(float*)(ptr + 44) = weather; *(float*)(ptr + 56) = ground; *(float*)(ptr + 60) = haze;
    }

    internal float MovementExposure(uint territory, Vector3 p)
    {
        if (failed || !ready || zone != territory || !Monitor.TryEnter(sendLock)) return 0;
        try
        {
            if (ptr == null || sentTx == int.MinValue || (sentUses & AnyRooms) == 0 ||
                *(uint*)(ptr + 32) != territory || !float.IsFinite(p.X+p.Y+p.Z)) return 0;
            var tile = ShelterMath.Cell * ShelterMath.TileN;
            float x = p.X - sentTx * tile, z = p.Z - sentTz * tile;
            const float edge = ShelterRooms.W * .5f - .5f;
            if (x < .5f || z < .5f || x > edge || z > edge) return 0;
            var room = ShelterRooms.Read(new ReadOnlySpan<ushort>(ptr + Header + RoofBytes + WaterBytes, RoomBytes / 2),
                x, z, p.Y);
            return 1 - LegIk.SmoothStep(.05f, .55f, room);
        }
        finally { Monitor.Exit(sendLock); }
    }

    /// <summary>(package 134) How far indoors a place is by the window sent last (0 outdoors .. 1; for the box's status).</summary>
    public float IndoorsAt(Vector3 p)
    {
        lock (sendLock)
        {
            if (ptr == null || sentTx == int.MinValue || (sentUses & AnyRooms) == 0) return 0f;
            var tile = ShelterMath.Cell * ShelterMath.TileN;
            return ShelterRooms.Read(new ReadOnlySpan<ushort>(ptr + Header + RoofBytes + WaterBytes, RoomBytes / 2),
                p.X - sentTx * tile, p.Z - sentTz * tile, p.Y);
        }
    }

    /// <summary>Once a frame (the framework thread).</summary>
    public void Frame(uint wanted, uint zoneNow, bool keep, Vector3 cam, IDataManager data)
    {
        uses = wanted;
        if (wanted == 0 || failed)
        {
            if (zone != uint.MaxValue) Leave();
            return;
        }
        if (!float.IsFinite(cam.X + cam.Y + cam.Z) || stopping) return;
        var now = Environment.TickCount64;
        if (zoneNow != zone)
        {
            if (zone != uint.MaxValue) Leave();
            zone = zoneNow; keepNow = keep && Folder.Length > 0;
            startedAt = lastNew = lastSave = now; rebuilds = 0; rebuiltAt = 0;
            if (gameVersion.Length == 0)
                try { gameVersion = File.ReadAllText(Path.Combine(GameDir.Folder, "ffxivgame.ver")).Trim(); } catch { gameVersion = "?"; }
            Start(null);
        }
        var s = store!;
        var tile = ShelterMath.Cell * ShelterMath.TileN;
        const int half = ShelterMath.WindowTiles / 2;
        if (sentTx == int.MinValue || MathF.Abs(cam.X / tile - (camTx + half)) > 1.5f || MathF.Abs(cam.Z / tile - (camTz + half)) > 1.5f)
        {
            camTx = (int)MathF.Round(cam.X / tile) - half; camTz = (int)MathF.Round(cam.Z / tile) - half;
        }
        camY = cam.Y;
        if (s.Loaded && s.Kept != null)
        {
            foreach (var (k, v) in s.Kept) (v.W != ShelterMath.WaterPart ? asked : keptWet)[k] = v;
            s.Kept = null;
        }
        if (s.Loaded && (walk != null || now >= nextWalk)) Walk(s, cam, now, data);
        if (!ready && ((goal >= 0 && s.Done >= goal && s.SentDone >= goal) || now - startedAt > WaitMost)) ready = true;
        var moved = s.Loaded && (sentTx != camTx || sentTz != camTz || (sentUses != uses && sentTx != int.MinValue)
                                 || ((uses & AnyRooms) != 0 && MathF.Abs(camY - sentY) > RoomsAgain));
        if (!working && s.Loaded && (!s.Jobs.IsEmpty || (moved && s.Replaces == null)))
        {
            working = true;
            Post(() => { try { Work(s, data); } finally { working = false; } });
        }
        if (s.Keep && s.Changed && !working && now - lastNew > 20000 && now - lastSave > 120000)
        {
            lastSave = now;
            Post(() => SaveIfChanged(s));
        }
        if (ptr != null && now - lastTick >= 1000) { *(ulong*)(ptr + 48) = (ulong)now; lastTick = now; }
    }

    private void Start(Store? replaces)
    {
        var s = new Store { Zone = zone, Keep = keepNow, Replaces = replaces };
        lock (sendLock) store = s;
        if (replaces != null) { s.Loaded = true; return; }
        Post(() =>
        {
            if (s.Keep)
                try
                {
                    var f = FileOf(s.Zone);
                    if (File.Exists(f))
                    {
                        using var fs = File.OpenRead(f);
                        using var bs = new BufferedStream(fs, 1 << 20);
                        s.FromFile = ShelterMath.Load(bs, gameVersion, s.Zone, s.Tiles, s.Parts);
                    }
                    if (s.FromFile) File.SetLastWriteTimeUtc(f, DateTime.UtcNow);
                }
                catch { s.Tiles.Clear(); s.Parts.Clear(); s.FromFile = false; }
            s.Full = s.Tiles.Count;
            s.Kept = new Dictionary<ulong, Vector4>(s.Parts);
            s.Loaded = true;
        });
    }

    private void Walk(Store s, Vector3 cam, long now, IDataManager data)
    {
        var t0 = Stopwatch.GetTimestamp();
        var world = LayoutWorld.Instance();
        var layout = world == null ? null : world->ActiveLayout;
        if (walk != null && walk.Layout != (nint)layout)
        {
            foreach (var (_, j) in walk.Jobs) { s.Jobs.Enqueue(j); askedN++; }
            walk = null;
        }
        if (layout == null) { nextWalk = now + 500; return; }
        var w = walk;
        if (w == null)
        {
            if (!platesFound) { platesFound = true; try { FindPlates(data); } catch { plates.Clear(); } }
            walkNo++;
            present.Clear();
            walk = w = new WalkState { Cam = cam, Layout = (nint)layout, AnyNear = s.FromFile };
        }
        cam = w.Cam;
        var until = t0 + (long)((ready ? WalkBudgetMs : WalkBudgetFirstMs) * 0.001 * Stopwatch.Frequency);
        var jobs = w.Jobs;
        var key = InstanceType.BgPart;
        if (layout->InstancesByType.TryGetValuePointer(in key, out var bb) && bb != null)
            for (var n = LampBake.From(bb->Value, w.At); n != null && !n->_Isnil; n = n->Next())
            {
                var nodeKey = n->_Myval.Item1;
                if ((++w.Walked & 63) == 0 && Stopwatch.GetTimestamp() >= until)
                {
                    w.Walked--; w.At = nodeKey; w.Ticks += Stopwatch.GetTimestamp() - t0;
                    return;
                }
                var inst = (BgPartsLayoutInstance*)n->_Myval.Item2.Value;
                if (inst == null || inst->GraphicsObject == null) continue;
                var sphere = inst->BoundingSphereSize;
                if (sphere > 0f && sphere < PartMin) continue;
                var g = (SceneObject*)inst->GraphicsObject;
                Vector3 pos = g->Position;
                if (!float.IsFinite(pos.X + pos.Y + pos.Z)) continue;
                var d = MathF.Sqrt((pos.X - cam.X) * (pos.X - cam.X) + (pos.Z - cam.Z) * (pos.Z - cam.Z)) - MathF.Max(sphere, 0f);
                if (d > Reach) continue;
                Quaternion rot = LampTurn(g->Rotation); Vector3 scale = g->Scale;
                if (!float.IsFinite(scale.X + scale.Y + scale.Z) || MathF.Abs(scale.X) + MathF.Abs(scale.Y) + MathF.Abs(scale.Z) > 3000f) continue;
                if (!seen.TryGetValue((nint)inst, out var p) || p.Key != nodeKey)
                {
                    seen[(nint)inst] = p = new Seen { Key = nodeKey, Pos = pos, Rot = rot, Scale = scale, Walk = walkNo };
                    w.Fresh = true; w.FreshNear |= d < NearFirst;
                    continue;
                }
                p.Walk = walkNo;
                w.AnyNear |= d < NearFirst;
                if (p.Out) continue;
                if (Moved(p, pos, rot, scale)) { p.Pos = pos; p.Rot = rot; p.Scale = scale; p.Out = p.Placed; continue; }
                if (!p.Placed)
                {
                    p.Placed = true;
                    p.Path ??= PathOf(inst);
                    p.Out = p.Path.Length == 0;
                    p.Hash = p.Out ? 0 : ShelterMath.PartHash(p.Path, pos, rot, scale);
                }
                if (p.Out) continue;
                present.Add(p.Hash);
                if (asked.ContainsKey(p.Hash) || !((SceneDrawObject*)inst->GraphicsObject)->IsVisible) continue;
                var at = new Vector4(pos, MathF.Max(sphere, PartMin));
                asked[p.Hash] = at;
                var M = Matrix4x4.CreateScale(scale) * Matrix4x4.CreateFromQuaternion(rot) * Matrix4x4.CreateTranslation(pos);
                jobs.Add((d, new Job(p.Path!, M, p.Hash, at, false, 0f, 0f)));
            }
        walk = null;
        bool fresh = w.Fresh, freshNear = w.FreshNear, anyNear = w.AnyNear; var walked = w.Walked;
        foreach (var (path, x, z) in plates)
        {
            var d = LampBake.PlateDistXZ(cam.X, cam.Z, x, z, plateHalf);
            if (d > Reach) continue;
            var h = ShelterMath.PartHash(path, new Vector3(x, 0f, z), Quaternion.Identity, Vector3.One);
            present.Add(h);
            var at = new Vector4(x, 0f, z, -1f);
            if (asked.TryAdd(h, at)) jobs.Add((d, new Job(path, Matrix4x4.Identity, h, at, true, x, z)));
        }
        if (walked > 0)
        {
            foreach (var k in seen.Where(kv => kv.Value.Walk != walkNo).Select(kv => kv.Key).ToList()) seen.Remove(k);
            jobs.Sort((a, b) => a.D.CompareTo(b.D));
            var near = 0;
            foreach (var (d, j) in jobs) { s.Jobs.Enqueue(j); askedN++; if (d < NearFirst) near = askedN; }
            if (!ready) { nearest = Math.Max(nearest, near); goal = freshNear || !anyNear ? -1 : nearest; }
            if (jobs.Count > 0) lastNew = now;
            var gone = 0;
            if (!fresh && jobs.Count == 0 && s.Done >= askedN)
                foreach (var (k, v) in asked.Concat(keptWet))
                    if ((v.W >= 0f || v.W == ShelterMath.WaterPart) && !present.Contains(k) &&
                        (v.X - cam.X) * (v.X - cam.X) + (v.Z - cam.Z) * (v.Z - cam.Z) < CheckNear * CheckNear) gone++;
            missing = gone > 0 ? missing + 1 : 0;
            var full = s.Full > MostTiles && s.Replaces == null;
            if ((missing >= 2 && rebuilds < 3 || full) && now - rebuiltAt > 60000)
            {
                if (!full) rebuilds++;
                rebuiltAt = now; missing = 0;
                asked.Clear(); keptWet.Clear(); askedN = 0;
                Start(s);
                nextWalk = now;
                Took();
                return;
            }
        }
        nextWalk = now + (walked == 0 ? 500 : fresh && !ready ? 250 : fresh || now - lastNew < 10000 ? 1000 : 4000);
        Took();
        void Took() => WalkMs = (float)((w.Ticks + Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency);
    }

    private static bool Moved(Seen p, Vector3 pos, Quaternion rot, Vector3 scale) =>
        Vector3.DistanceSquared(p.Pos, pos) > 0.01f * 0.01f || Vector3.DistanceSquared(p.Scale, scale) > 1e-6f ||
        MathF.Abs(Quaternion.Dot(p.Rot, rot)) < 0.99999f;
    private static Quaternion LampTurn(Quaternion q)
    {
        var l = q.LengthSquared();
        return !float.IsFinite(l) || l < 1e-8f ? Quaternion.Identity : MathF.Abs(l - 1f) <= 1e-4f ? q : Quaternion.Normalize(q);
    }
    private static string PathOf(BgPartsLayoutInstance* inst)
    {
        try
        {
            var t = inst->GetPrimaryPath() is { HasValue: true } c ? c.ToString() : "";
            return t.EndsWith(".mdl", StringComparison.OrdinalIgnoreCase) ? t : "";
        }
        catch { return ""; }
    }

    private void FindPlates(IDataManager data)
    {
        plates.Clear();
        var sheet = data.GetExcelSheet<Lumina.Excel.Sheets.TerritoryType>();
        var bg = sheet != null && sheet.TryGetRow(zone, out var row) ? row.Bg.ToString() : "";
        var folder = LampBake.TerrainFolder(null, bg);
        if (folder.Length == 0) return;
        var tera = data.GetFile<TeraFile>(folder + "/terrain.tera");
        if (tera == null || tera.PlateCount == 0 || tera.PlateSize == 0 || tera.PlateCount > 4096) return;
        plateHalf = tera.PlateSize * 0.5f;
        for (var i = 0; i < (int)tera.PlateCount; i++)
        {
            var c = tera.GetPlatePosition(i);
            if (float.IsFinite(c.X + c.Y)) plates.Add((LampBake.PlatePath(folder, i), c.X, c.Y));
        }
    }

    private void Work(Store s, IDataManager data)
    {
        var models = new Dictionary<string, Shape?>(StringComparer.OrdinalIgnoreCase);
        long held = 0; var last = Environment.TickCount64; var t0 = last;
        while (!stopping && ReferenceEquals(store, s) && s.Jobs.TryDequeue(out var j))
        {
            if (!models.TryGetValue(j.Path, out var m))
            {
                try { m = ShelterMath.IsTree(j.Path) ? new Shape() : Read(data, j.Path); } catch { m = null; }
                if (held > 64L << 20) { models.Clear(); held = 0; }
                models[j.Path] = m;
                if (m == null) s.Failed++; else held += m.Bytes;
            }
            var at = j.At;
            var had = s.Parts.ContainsKey(j.Hash);
            if (had) at.W = ShelterMath.WaterPart;
            if (m != null) try
            {
                var M = j.M;
                if (j.Ground && MistTerrainMath.PlaceRule(m.Solid.Count > 0 ? m.Solid : m.Water, j.X, j.Z) != 2) M = Matrix4x4.CreateTranslation(j.X, 0f, j.Z);
                const int half = ShelterMath.WindowTiles / 2;
                int cx = camTx + half, cz = camTz + half;
                (int, int) from = (cx - FarTiles, cz - FarTiles), to = (cx + FarTiles, cz + FarTiles);
                if (!had)
                {
                    if (m.Solid.Count > 0) ShelterMath.Rasterize(m.Solid, M, j.Ground, s.Tiles, from, to, walls: !j.Ground);
                    if (m.Glass.Count > 0) ShelterMath.Rasterize(m.Glass, M, false, s.Tiles, from, to, walls: true, roofs: false);
                    foreach (var (_, i) in m.Solid) s.Triangles += i.Length / 3;
                }
                if (m.Water.Count > 0 && ShelterMath.Water.Of(m.Water, M) is { } w) { s.Water.Add(w); s.WaterParts = s.Water.Count; at.W = ShelterMath.WaterPart; }
            }
            catch (Exception ex) { s.Failed++; error = ex.Message; }
            s.Parts[j.Hash] = at;
            s.Full = s.Tiles.Count;
            s.Changed |= !had;
            s.Done++;
            var now = Environment.TickCount64;
            if (s.Replaces == null && now - last >= 500) { SendWindow(s); last = Environment.TickCount64; }
        }
        s.ReadMs += Environment.TickCount64 - t0;
        if (stopping || !ReferenceEquals(store, s)) return;
        s.Replaces = null;
        SendWindow(s);
    }

    private void SendWindow(Store s)
    {
        var done = s.Done; var tx = camTx; var tz = camTz; var use = uses; var y = camY;
        var t0 = Stopwatch.GetTimestamp();
        var n = ShelterMath.Assemble(s.Tiles, tx, tz, gathered);
        ShelterMath.DropNarrow(gathered, window);
        s.WaterCells = ShelterMath.DrawWater(s.Water, tx * ShelterMath.TileN, tz * ShelterMath.TileN, water);
        if ((use & AnyRooms) != 0) s.RoomCells = (roomMaker ??= new ShelterRooms()).Make(s.Tiles, tx, tz, window, y, rooms);
        else { Array.Clear(rooms); s.RoomCells = 0; }
        SendMs = (float)Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
        Send(s, tx, tz, n, use, y);
        s.SentDone = done;
    }

    private sealed class Shape
    {
        public readonly List<(float[] Pos, uint[] Idx)> Solid = new(), Glass = new(), Water = new();
        public long Bytes;
    }
    private enum Kind : byte { Solid, Out, Water }

    private Shape? Read(IDataManager data, string path)
    {
        var mdl = data.GetFile<MdlFile>(path);
        if (mdl == null) return null;
        var model = new Model(mdl, Model.ModelLod.High, 1);
        var o = new Shape();
        var plate = LampBake.IsPlate(path) && model.Meshes.Any(m => m?.Types != null && m.Indices is { Length: >= 3 } && m.Types.Contains(Mesh.MeshType.Main));
        foreach (var mesh in model.Meshes)
        {
            if (mesh?.Vertices == null || mesh.Indices == null || mesh.Indices.Length < 3) continue;
            bool main = false, standIn = false, wet = false, glass = false, air = false;
            foreach (var t in mesh.Types ?? Array.Empty<Mesh.MeshType>())
            {
                main |= t is Mesh.MeshType.Main; standIn |= t is Mesh.MeshType.Shadow or Mesh.MeshType.TerrainShadow;
                wet |= t is Mesh.MeshType.Water; glass |= t is Mesh.MeshType.Glass; air |= t is Mesh.MeshType.VerticalFog or Mesh.MeshType.LightShaft;
            }
            if (air || LampBake.PlateLeavesOut(plate, main, standIn)) continue;
            var kind = wet ? Kind.Water : KindOf(data, mesh.Material);
            if (kind == Kind.Out && !glass) continue;
            var nv = mesh.Vertices.Length;
            var pos = new float[nv * 3];
            for (var v = 0; v < nv; v++)
            {
                var p = mesh.Vertices[v].Position ?? Vector4.Zero;
                pos[v * 3] = p.X; pos[v * 3 + 1] = p.Y; pos[v * 3 + 2] = p.Z;
            }
            var idx = new uint[mesh.Indices.Length - mesh.Indices.Length % 3];
            for (var k = 0; k < idx.Length; k++) idx[k] = mesh.Indices[k];
            (kind == Kind.Water ? o.Water : glass ? o.Glass : o.Solid).Add((pos, idx));
            o.Bytes += pos.Length * 4L + idx.Length * 4L;
        }
        return o;
    }

    private Kind KindOf(IDataManager data, Material? mat)
    {
        var path = mat?.ResolvedPath ?? mat?.MaterialPath;
        if (string.IsNullOrEmpty(path)) return Kind.Solid;
        if (kinds.TryGetValue(path, out var c)) return c;
        var kind = Kind.Solid;
        try
        {
            if (data.GetFile<MtrlFile>(path) is { } mf)
            {
                var shpk = new Material(mf).ShaderPack ?? "";
                var keys = new List<(uint, uint)>();
                if (mf.ShaderKeys != null) foreach (var k in mf.ShaderKeys) keys.Add((k.Category, k.Value));
                var cast = LampBake.ShadowRule(shpk, keys, id => LampBake.ConstantOf(mf, id)).Kind;
                kind = LampBake.FileName(shpk) is "water.shpk" or "river.shpk" ? Kind.Water : cast == LampBake.CastKind.Solid ||
                       (cast == LampBake.CastKind.CutOut && path[(path.LastIndexOf('/') + 1)..].Contains("roof", StringComparison.OrdinalIgnoreCase))
                       ? Kind.Solid : Kind.Out;
            }
        }
        catch { kind = Kind.Solid; }
        return kinds[path] = kind;
    }

    private void SaveIfChanged(Store s)
    {
        if (!s.Keep || !s.Changed || s.Replaces != null || Folder.Length == 0 || s.Parts.Count == 0) return;
        try
        {
            Directory.CreateDirectory(Folder);
            var f = FileOf(s.Zone); var tmp = f + ".tmp";
            using (var fs = File.Create(tmp))
            using (var bs = new BufferedStream(fs, 1 << 20)) ShelterMath.Save(bs, gameVersion, s.Zone, s.Tiles, s.Parts);
            File.Move(tmp, f, true);
            s.Changed = false;
            long sum = 0;
            foreach (var x in new DirectoryInfo(Folder).GetFiles("zone-*.bin").OrderByDescending(x => x.LastWriteTimeUtc))
                if ((sum += x.Length) > KeepBytes) try { x.Delete(); } catch { }
        }
        catch (Exception ex) { error = "couldn't be kept on disk: " + ex.Message; }
    }

    /// <summary>The line under the box.</summary>
    public string Line()
    {
        if (failed) return "The roofs' map: its shared memory couldn't be made (" + error + ").";
        if (zone == uint.MaxValue || store is not { } s) return "The roofs' map: made while snow lies or falls, or it is wet, foggy or blowing.";
        var c = CultureInfo.InvariantCulture;
        if (!s.Loaded) return "The roofs' map: reading what was kept of this zone.";
        var left = Math.Max(0, askedN - s.Done);
        return string.Format(c, "The roofs' map: {0:N0} part(s) of the buildings round you{1}{2}{3}. {4:0.0} ms a walk on the game's thread, a little each frame.",
            s.Parts.Count, s.FromFile ? ", most kept from an earlier visit" : string.Format(c, ", read in {0:0.0} s", s.ReadMs / 1000.0),
            left > 0 ? string.Format(c, ", {0:N0} to go", left) : "", rebuilds > 0 ? string.Format(c, ", made again {0} time(s)", rebuilds) : "", WalkMs)
            + (error.Length > 0 ? " (" + error + ")" : "");
    }

    /// <summary>(package 134) What it found of water, and of rooms.</summary>
    public string WaterLine() => zone == uint.MaxValue || store is not { } s ? "Water: nothing asks for it now."
        : string.Format(CultureInfo.InvariantCulture, "Water: {0:N0} part(s) of it here, over {1:N0} square metres of the 256 m round you.", s.WaterParts, s.WaterCells / 4);
    public string RoomLine(Vector3? you)
    {
        if (failed) return "Halls and covered rooms: the map's shared memory couldn't be made.";
        if (zone == uint.MaxValue || store is not { } s || (sentUses & AnyRooms) == 0) return "Halls and covered rooms: looked for while there is weather fog, mist or sand.";
        return string.Format(CultureInfo.InvariantCulture, "Halls and covered rooms: {0:N0} square metres of the 256 m round you", s.RoomCells / 4)
            + (you is { } p ? string.Format(CultureInfo.InvariantCulture, "; where you stand: {0:0} % indoors.", 100f * IndoorsAt(p + new Vector3(0f, 1f, 0f))) : ".");
    }

    public void Dispose()
    {
        try { if (zone != uint.MaxValue) Leave(); } catch { }
        try { chain.Wait(3000); } catch { }
        stopping = true;
        lock (sendLock)
        {
            if (ptr != null) { try { view?.SafeMemoryMappedViewHandle.ReleasePointer(); } catch { } ptr = null; }
            failed = true;
            view?.Dispose(); view = null;
            file?.Dispose(); file = null;
        }
    }
}
