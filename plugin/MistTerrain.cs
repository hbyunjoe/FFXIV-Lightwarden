using System.Collections.Concurrent;
using System.Globalization;
using System.IO.MemoryMappedFiles;
using System.Numerics;
using Dalamud.Plugin.Services;
using Lumina.Data.Files;
using Lumina.Models.Models;

namespace Lightwarden;

internal sealed unsafe class MistTerrain : IDisposable
{
    public const uint AddonMinor = 185;
    public const string MappingName = @"Local\Lightwarden.MistTerrain.v1";
    private const uint Magic = 0x5254574C;
    private const int N = MistTerrainMath.Window, Header = 64, Size = Header + N * N * 8;
    public const float ReadWithin = 400f;
    public const float DropBeyond = 900f;
    public const int KeepPlates = 500;
    private const int ResendCells = 16;

    private MemoryMappedFile? file;
    private MemoryMappedViewAccessor? view;
    private byte* ptr;
    private bool failed;

    private uint zone = uint.MaxValue;
    private float half;
    private readonly List<(int Index, string Path, float X, float Z)> plates = new();
    private readonly Dictionary<int, MistTerrainMath.Grid?> grids = new();
    private readonly HashSet<int> queued = new();
    private readonly ConcurrentQueue<(int Gen, int Index, string Path, float X, float Z)> toRead = new();
    private readonly ConcurrentQueue<(int Gen, int Index, MistTerrainMath.Grid? Grid, int Rule)> done = new();
    private Task? reader;
    private volatile bool stopping;
    private volatile int gen;
    private readonly float[] window = new float[N * N * 2];
    private readonly float[] terrain = new float[N * N * 2];
    private int terrCx, terrCz; private bool terrValid;
    private uint kind, sentKind;
    private readonly Func<float, float, float> terrainHi;
    public MistTerrain() { terrainHi = TerrainHi; }
    private float TerrainHi(float x, float z) => terrValid && MistTerrainMath.At(terrain, terrCx, terrCz, x, z, out _, out var h) ? h : float.NaN;
    private bool sentValid, dirty;
    private int sentCx, sentCz, frame;
    private long lastSend, lastTick;

    /// <summary>For the window.</summary>
    public string Status { get; private set; } = "";
    public int Plates => plates.Count;
    public int Read { get; private set; }
    public int Unreadable { get; private set; }
    public int Known { get; private set; }
    public int PlacedLocal { get; private set; }
    public int PlacedWorld { get; private set; }
    /// <summary>The terrain's lowest and highest in the cell under the player (NaN: none there), and his feet's height.</summary>
    public float UnderLo { get; private set; } = float.NaN;
    public float UnderHi { get; private set; } = float.NaN;
    public float FeetY { get; private set; } = float.NaN;
    public bool Sent => sentValid;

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
            *(uint*)(ptr + 4) = 1;
            return true;
        }
        catch
        {
            failed = true;
            return false;
        }
    }

    private void Publish(bool valid, int cx, int cz)
    {
        if (ptr == null && !valid) return;
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + 8);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)(ptr + 12) = valid ? 1u : 0u;
        *(int*)(ptr + 16) = cx; *(int*)(ptr + 20) = cz;
        *(float*)(ptr + 24) = MistTerrainMath.Cell; *(uint*)(ptr + 28) = N;
        *(uint*)(ptr + 32) = zone; *(uint*)(ptr + 36) = (uint)Known;
        *(uint*)(ptr + 40) = valid ? kind : 0u;
        sentKind = valid ? kind : 0u;
        *(ulong*)(ptr + 48) = (ulong)Environment.TickCount64;
        if (valid) fixed (float* w = window) Buffer.MemoryCopy(w, ptr + Header, (long)N * N * 8, (long)N * N * 8);
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
        sentValid = valid; sentCx = cx; sentCz = cz;
        lastSend = lastTick = Environment.TickCount64;
    }

    private void Clear()
    {
        gen++;
        plates.Clear(); grids.Clear(); queued.Clear();
        while (toRead.TryDequeue(out _)) { }
        while (done.TryDequeue(out _)) { }
        half = 0f; Read = Unreadable = Known = PlacedLocal = PlacedWorld = 0; dirty = false; terrValid = false;
        UnderLo = UnderHi = FeetY = float.NaN;
    }

    private void FindPlates(IDataManager data)
    {
        var bg = "";
        var sheet = data.GetExcelSheet<Lumina.Excel.Sheets.TerritoryType>();
        if (sheet != null && sheet.TryGetRow(zone, out var row)) bg = row.Bg.ToString();
        var folder = LampBake.TerrainFolder(null, bg);
        if (folder.Length == 0) { Status = "The terrain: this zone names none."; return; }
        var tera = data.GetFile<TeraFile>(folder + "/terrain.tera");
        if (tera == null || tera.PlateCount == 0 || tera.PlateSize == 0 || tera.PlateCount > 4096)
        {
            Status = tera == null ? "The terrain: this zone has no terrain file (a room, or a zone built from parts alone): the ground from the screen, as before."
                                  : "The terrain: the terrain file reads oddly; left out.";
            return;
        }
        half = tera.PlateSize * 0.5f;
        for (var i = 0; i < (int)tera.PlateCount; i++)
        {
            var c = tera.GetPlatePosition(i);
            if (!float.IsFinite(c.X + c.Y)) continue;
            plates.Add((i, LampBake.PlatePath(folder, i), c.X, c.Y));
        }
        Status = string.Format(CultureInfo.InvariantCulture, "The terrain: {0} plate(s) of {1} m.", plates.Count, tera.PlateSize);
    }

    /// <summary>Once a frame. on.</summary>
    public void Frame(bool on, uint zoneNow, Vector3 cam, Vector3? feet, IDataManager data, MistFloors? floors = null)
    {
        frame++;
        if (!on)
        {
            floors?.Reset();
            if (zone != uint.MaxValue || sentValid) { Clear(); zone = uint.MaxValue; Publish(false, 0, 0); }
            Status = "";
            return;
        }
        if (!float.IsFinite(cam.X + cam.Y + cam.Z)) return;
        if (zoneNow != zone)
        {
            Clear(); zone = zoneNow;
            Publish(false, 0, 0);
            try { FindPlates(data); }
            catch (Exception ex) { plates.Clear(); Status = "The terrain: couldn't be read (" + ex.Message + ")."; }
        }
        var now = Environment.TickCount64;
        var fl = floors != null && !floors.Broken;
        if (fl) floors!.Frame(zoneNow, cam, feet, terrainHi);
        if (plates.Count == 0 && !fl) { Beat(now); return; }
        while (done.TryDequeue(out var d))
        {
            if (d.Gen != gen) continue;
            queued.Remove(d.Index);
            grids[d.Index] = d.Grid;
            if (d.Grid != null) { Read++; dirty = true; if (d.Rule == 2) PlacedWorld++; else PlacedLocal++; }
            else Unreadable++;
        }
        if (plates.Count > 0 && frame % 20 == 1)
        {
            var want = new List<(float D, int K)>();
            for (var k = 0; k < plates.Count; k++)
            {
                var p = plates[k];
                if (grids.ContainsKey(p.Index) || queued.Contains(p.Index)) continue;
                var dist = LampBake.PlateDistXZ(cam.X, cam.Z, p.X, p.Z, half);
                if (dist <= ReadWithin) want.Add((dist, k));
            }
            if (want.Count > 0)
            {
                want.Sort((a, b) => a.D.CompareTo(b.D));
                var g = gen;
                foreach (var (_, k) in want) { var p = plates[k]; queued.Add(p.Index); toRead.Enqueue((g, p.Index, p.Path, p.X, p.Z)); }
            }
            if (!toRead.IsEmpty && (reader == null || reader.IsCompleted) && !stopping)
            {
                reader = Task.Run(() =>
                {
                    while (!stopping && toRead.TryDequeue(out var j))
                    {
                        if (j.Gen != gen) continue;
                        MistTerrainMath.Grid? grid = null; var rule = 0;
                        try { grid = ReadPlate(data, j.Path, j.X, j.Z, out rule); } catch { grid = null; }
                        done.Enqueue((j.Gen, j.Index, grid, rule));
                    }
                });
            }
            if (grids.Count > KeepPlates)
            {
                var drop = new List<int>();
                foreach (var p in plates)
                    if (grids.ContainsKey(p.Index) && LampBake.PlateDistXZ(cam.X, cam.Z, p.X, p.Z, half) > DropBeyond) drop.Add(p.Index);
                foreach (var i in drop) { if (grids[i] != null) Read--; else Unreadable--; grids.Remove(i); }
            }
        }
        int cx = (int)MathF.Floor(cam.X / MistTerrainMath.Cell), cz = (int)MathF.Floor(cam.Z / MistTerrainMath.Cell);
        kind = fl ? 1u : 0u;
        var moved = !sentValid || Math.Abs(cx - sentCx) >= ResendCells || Math.Abs(cz - sentCz) >= ResendCells || kind != sentKind;
        if ((Read > 0 || (fl && floors!.Gathered > 0)) && (moved || ((dirty || (fl && floors!.Dirty)) && now - lastSend >= 400)))
        {
            Known = MistTerrainMath.Assemble(grids.Values, cx, cz, window);
            if (fl)
            {
                Array.Copy(window, terrain, window.Length); terrCx = cx; terrCz = cz; terrValid = true;
                Known = floors!.Overlay(window, cx, cz);
            }
            dirty = false;
            Publish(true, cx, cz);
        }
        else Beat(now);
        if (feet is { } f && sentValid && float.IsFinite(f.X + f.Y + f.Z))
        {
            FeetY = f.Y;
            if (MistTerrainMath.At(sentKind == 1u ? terrain : window, sentCx, sentCz, f.X, f.Z, out var lo, out var hi)) { UnderLo = lo; UnderHi = hi; }
            else UnderLo = UnderHi = float.NaN;
        }
    }

    private void Beat(long now)
    {
        if (ptr == null || now - lastTick < 1000) return;
        *(ulong*)(ptr + 48) = (ulong)now;
        lastTick = now;
    }

    /// <summary>The line under the box.</summary>
    public string Line()
    {
        if (Status.Length == 0) return "";
        if (plates.Count == 0) return Status + (sentKind == 1u ? string.Format(CultureInfo.InvariantCulture, " {0} of 65536 cells round you have a floor.", Known) : "");
        var s = Status + string.Format(CultureInfo.InvariantCulture, " Read {0}{1}{2}; {3} of 65536 cells round you known{4}.", Read,
            Unreadable > 0 ? ", " + Unreadable.ToString(CultureInfo.InvariantCulture) + " couldn't be" : "",
            queued.Count > 0 ? ", " + queued.Count.ToString(CultureInfo.InvariantCulture) + " to go" : "", Known, sentValid ? "" : " (nothing sent yet)");
        if (PlacedWorld > 0) s += string.Format(CultureInfo.InvariantCulture, " ({0} plate(s) were in the world's own coordinates.)", PlacedWorld);
        if (float.IsFinite(FeetY))
            s += float.IsFinite(UnderLo)
                ? string.Format(CultureInfo.InvariantCulture, " Under you: the terrain {0:0.0} to {1:0.0} m, your feet {2:0.0} m.", UnderLo, UnderHi, FeetY)
                : string.Format(CultureInfo.InvariantCulture, " Under you: no terrain (a floor or deck of the zone's own models); your feet {0:0.0} m.", FeetY);
        return s;
    }

    private static MistTerrainMath.Grid? ReadPlate(IDataManager data, string path, float x, float z, out int rule)
    {
        rule = 0;
        var mdl = data.GetFile<MdlFile>(path);
        if (mdl == null) return null;
        var model = new Model(mdl, Model.ModelLod.High, 1);
        var hasGround = false;
        foreach (var mesh in model.Meshes)
            if (mesh?.Types != null && mesh.Vertices != null && mesh.Indices != null && mesh.Indices.Length >= 3)
                foreach (var t in mesh.Types) if (t is Mesh.MeshType.Main) hasGround = true;
        var meshes = new List<(float[] Pos, uint[] Idx)>();
        foreach (var mesh in model.Meshes)
        {
            if (mesh == null || mesh.Vertices == null || mesh.Indices == null || mesh.Indices.Length < 3) continue;
            bool ground = false, standIn = false, skip = false;
            if (mesh.Types != null)
                foreach (var t in mesh.Types)
                {
                    if (t is Mesh.MeshType.Main) ground = true;
                    if (t is Mesh.MeshType.Shadow or Mesh.MeshType.TerrainShadow) standIn = true;
                    if (t is Mesh.MeshType.Water or Mesh.MeshType.VerticalFog or Mesh.MeshType.LightShaft or Mesh.MeshType.Glass) skip = true;
                }
            if (skip || LampBake.PlateLeavesOut(hasGround, ground, standIn)) continue;
            var nv = mesh.Vertices.Length;
            var pos = new float[nv * 3];
            for (var v = 0; v < nv; v++)
            {
                var p = mesh.Vertices[v].Position ?? Vector4.Zero;
                pos[v * 3] = p.X; pos[v * 3 + 1] = p.Y; pos[v * 3 + 2] = p.Z;
            }
            var idx = new uint[mesh.Indices.Length - mesh.Indices.Length % 3];
            for (var k = 0; k < idx.Length; k++) idx[k] = mesh.Indices[k];
            meshes.Add((pos, idx));
        }
        if (meshes.Count == 0) return null;
        rule = MistTerrainMath.PlaceRule(meshes, x, z);
        return rule == 2 ? MistTerrainMath.Rasterize(meshes, 0f, 0f) : MistTerrainMath.Rasterize(meshes, x, z);
    }

    /// <summary>Unloading: the worker finished (a plate's read at most).</summary>
    public void Stop()
    {
        stopping = true;
        try { reader?.Wait(3000); } catch { }
    }

    public void Dispose()
    {
        Stop();
        try { if (ptr != null) { Clear(); Publish(false, 0, 0); } } catch { }
        if (ptr != null) { try { view?.SafeMemoryMappedViewHandle.ReleasePointer(); } catch { } ptr = null; }
        view?.Dispose(); view = null;
        file?.Dispose(); file = null;
    }
}
