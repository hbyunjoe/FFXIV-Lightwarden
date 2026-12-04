// Lightwarden - the ground from the world's own models: the game's side (plugin 1.201; the geometry is WorldGroundMath.cs).
//
// What it does: about once a second (the frame update's thread; sooner while a followed character moves away from where the last
// walk found it) the zone's placed scenery parts are walked, as the lamp bake walks them (LampBake.cs Scan: LayoutWorld's active
// layout, its BgPart instances, the visible ones, each one's place and its model's path). Those whose model reaches within Reach of
// a followed character (the foot IK's, in gameplay or a cutscene) are wanted, and so are the terrain's plates there (the ground
// itself: without it a rock's foot buried under the ground would pass for the ground). A worker reads each wanted model from the
// game's files (Lumina, as the lamp bake reads them: the best level of detail; water, light shafts, fog, scrolling overlays and
// decals left out; cut-out materials marked), places it, and keeps its walkable triangles (GroundPiece). The set is swapped whole
// (GroundSet); Ground() reads it from any thread (the animation hook asks it) with no lock.
//
// A part's place in the layout doesn't say where its model is (LampBake.cs: in the Studium half the parts' models are centred over
// 5 m from it, one 67 m): so a model's own bounds are read once (the worker), each placed part's sphere made from them, and until a
// part's are known it is looked at from farther off (Wide) to ask for them.
//
// What it is not: the collision. Where a wanted part isn't read yet, nothing is answered (GroundSet's circles). A part that moves (a
// lift, a door: seen at another place between two walks) is left out until it has stood still again. Anything the layout doesn't
// place (housing furniture) isn't here. In all of these the caller keeps the screen's ground or the collision's.
//
// Nothing is written to the game; its memory is read on the frame update's thread only (the worker reads files).
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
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

internal sealed unsafe class WorldGround
{
    public const float Reach = 5f;                 // m round each followed character: the parts reaching this near are read
    public const float Wide = 25f;                 // m: a part whose model's bounds aren't known yet is asked for them from this far
    public const float ScanEvery = 1.0f;           // s between two walks of the layout ...
    public const float ScanMoved = 2.0f;           // ... or sooner once a followed character is this far (m) from all the last walk's, at most
    public const float ScanSoonest = 0.25f;        // ... this often (s)
    public const int MaxParts = 600;               // the nearest this many
    public const long MaxModelBytes = 96L << 20;   // the models kept by the worker (their positions and indices)
    public const long MaxPieceBytes = 128L << 20;  // the placed pieces kept
    public const long MovingFor = 10_000;          // ms a part seen moving is left out, and then until it is seen still

    private sealed class ModelTris
    {
        public readonly List<(float[] Pos, uint[] Idx, bool Soft)> Meshes = new();
        public long Bytes; public long Used;
    }
    private readonly record struct Pose(Vector3 Pos, Quaternion Rot, Vector3 Scale);
    private sealed class Placed
    {
        public string Path = ""; public Pose At; public GroundPiece? Piece;
        public bool Built, Asked, Hold, Over;      // Hold: it moved lately, built once it is seen still; Over: left out for the cap
        public long Seen; public float Near; public Vector3 C; public float R;
    }
    private readonly record struct Sphere(Pose At, string Path, Vector3 C, float R, long Seen);

    // the frame update's thread
    private readonly Dictionary<nint, Placed> placed = new();
    private readonly Dictionary<nint, long> movingUntil = new();
    private readonly Dictionary<nint, Sphere> spheres = new();          // placed parts whose model's bounds are known: their world sphere
    private readonly HashSet<string> boundsAsked = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<(string Path, float X, float Z)> plates = new();
    private float plateHalf;
    private nint plateLayout; private uint plateZone = uint.MaxValue; private bool plateTried;
    private Vector3[] lastPoints = Array.Empty<Vector3>();
    private uint zone = uint.MaxValue;
    private long lastScan;
    private bool dirty;
    // the worker's (jobs in, results out); a visit's generation, so an earlier zone's work is dropped
    private readonly ConcurrentQueue<(int Gen, nint Key, string Path, Pose At, bool BoundsOnly)> jobs = new();
    private readonly ConcurrentQueue<(int Gen, nint Key, string Path, Pose At, GroundPiece? Piece)> done = new();
    private readonly ConcurrentDictionary<string, (Vector3 C, float R)> modelBounds = new(StringComparer.OrdinalIgnoreCase);   // the worker writes
    private readonly Dictionary<string, ModelTris?> models = new(StringComparer.OrdinalIgnoreCase);   // (the worker's alone)
    private readonly Dictionary<string, byte> materialKind = new(StringComparer.OrdinalIgnoreCase);   // (the worker's alone) 0 not ground, 1 ground, 2 a cut-out
    private long modelBytes;                                                                           // (the worker's alone)
    private Task? worker;
    private volatile int gen;
    private volatile bool stopping;
    private bool purge;                              // the worker's caches to be let go once it is idle (the frame thread's)
    // read from any thread
    private volatile GroundSet set = GroundSet.Empty;
    private int asked, answered;                     // this frame's (Interlocked)

    public string Status { get; private set; } = "Off.";
    public int Parts { get; private set; }           // wanted at the last walk
    public int Pieces { get; private set; }          // with walkable ground, in use
    public int Waiting { get; private set; }         // wanted, not read yet
    public int LeftOut { get; private set; }         // over the memory cap
    public int Walked { get; private set; }
    public float WalkMs { get; private set; }
    public float PieceMb { get; private set; }
    public int WideMost { get; private set; }        // the most wide triangles in one piece (each is tested at every point in its box)
    public int AskedLast { get; private set; }
    public int AnsweredLast { get; private set; }
    public bool Ready => set.Pieces.Length > 0;

    /// <summary>The ground under a point near the collision's ground there. False: not known here (keep the other sources').</summary>
    public bool Ground(float x, float z, float collision, out float height, out Vector3 normal)
    {
        var s = set;
        if (s.Pieces.Length == 0) { height = collision; normal = Vector3.UnitY; return false; }
        Interlocked.Increment(ref asked);
        if (!s.Ground(x, z, collision, out height, out normal)) return false;
        Interlocked.Increment(ref answered);
        return true;
    }

    private void Forget()
    {
        gen++;
        placed.Clear(); movingUntil.Clear(); spheres.Clear(); boundsAsked.Clear();
        plates.Clear(); plateTried = false; plateHalf = 0f;
        while (jobs.TryDequeue(out _)) { }
        while (done.TryDequeue(out _)) { }
        set = GroundSet.Empty;
        lastPoints = Array.Empty<Vector3>();
        Parts = 0; Pieces = 0; Waiting = 0; LeftOut = 0; PieceMb = 0f; WideMost = 0;
        lastScan = 0;
        purge = true;
    }

    /// <summary>Once a frame, the frame update's thread. points: where the followed characters stand (world).</summary>
    public void Frame(bool on, bool inWorld, uint territory, IReadOnlyList<Vector3> points, IDataManager data)
    {
        AskedLast = Interlocked.Exchange(ref asked, 0);
        AnsweredLast = Interlocked.Exchange(ref answered, 0);
        // the worker's caches let go once it is idle (a zone left, or switched off): its dictionaries are its own while it runs
        if (purge && (worker == null || worker.IsCompleted))
        {
            purge = false;
            models.Clear(); materialKind.Clear(); modelBounds.Clear(); modelBytes = 0;
            boundsAsked.Clear();   // (with the bounds: what was asked meanwhile is asked again)
        }
        if (!on || !inWorld)
        {
            if (zone != uint.MaxValue || placed.Count > 0 || set.Pieces.Length > 0) { Forget(); zone = uint.MaxValue; }
            Status = on ? "Waiting for the world." : "Off.";
            return;
        }
        if (territory != zone) { Forget(); zone = territory; }
        var now = Environment.TickCount64;
        try
        {
            // what the worker finished
            while (done.TryDequeue(out var r))
            {
                if (r.Gen != gen || !placed.TryGetValue(r.Key, out var pl) || pl.At != r.At
                    || !string.Equals(pl.Path, r.Path, StringComparison.OrdinalIgnoreCase)) continue;   // (another visit's, or it moved on)
                pl.Piece = r.Piece; pl.Built = true; dirty = true;
            }
            var scanned = true;
            if (points.Count > 0)
            {
                var pts = new Vector3[points.Count];
                for (var i = 0; i < pts.Length; i++) pts[i] = points[i];
                var since = (now - lastScan) / 1000f;
                if (lastScan == 0 || since >= ScanEvery || (since >= ScanSoonest && MovedAway(pts, lastPoints)))
                {
                    lastScan = now; lastPoints = pts;
                    scanned = Scan(pts, now, data);
                }
            }
            if (dirty) Publish();
            if (!jobs.IsEmpty && !stopping && !purge && (worker == null || worker.IsCompleted))
                worker = Task.Run(() => Work(data));
            Status = !scanned ? "No layout." : points.Count == 0 ? "Nobody followed." : Waiting > 0 ? "Reading the models near." : "Ready.";
        }
        catch (Exception ex)
        {
            Plugin.Log.Warning($"Lightwarden: the ground from the world's models: {ex.Message}");
            Forget();
            lastScan = now;   // (the next walk a second on, not every frame)
            Status = "Stopped for a moment: " + ex.Message;
        }
    }

    // a followed character is over ScanMoved from every place a character stood at the last walk
    private static bool MovedAway(Vector3[] pts, Vector3[] last)
    {
        foreach (var p in pts)
        {
            var near = float.MaxValue;
            foreach (var q in last) near = MathF.Min(near, Vector3.DistanceSquared(p, q));
            if (near > ScanMoved * ScanMoved) return true;
        }
        return false;
    }

    private static float NearTo(Vector3[] pts, Vector3 c, float r)
    {
        var near = float.MaxValue;
        foreach (var q in pts) near = MathF.Min(near, Vector3.Distance(q, c));
        return near - r;
    }

    // the terrain's plates, once a layout (LampBake.FindTerrain's way: the zone's terrain folder, its terrain.tera)
    private void FindPlates(LayoutManager* layout, IDataManager data)
    {
        if (plateTried && plateLayout == (nint)layout && plateZone == layout->TerritoryTypeId) return;
        plateTried = true; plateLayout = (nint)layout; plateZone = layout->TerritoryTypeId;
        plates.Clear(); plateHalf = 0f;
        var gamePath = "";
        foreach (var t in layout->Terrains)
        {
            var tm = t.Item2.Value;
            if (tm == null) continue;
            gamePath = tm->PathString ?? "";
            if (gamePath.Length > 0) break;
        }
        var bg = "";
        var sheet = data.GetExcelSheet<Lumina.Excel.Sheets.TerritoryType>();
        if (sheet != null && sheet.TryGetRow(layout->TerritoryTypeId, out var row)) bg = row.Bg.ToString();
        var folder = LampBake.TerrainFolder(gamePath, bg);
        if (folder.Length == 0) return;
        var tera = data.GetFile<TeraFile>(folder + "/terrain.tera");
        if (tera == null || tera.PlateCount == 0 || tera.PlateSize == 0 || tera.PlateCount > 4096) return;
        plateHalf = tera.PlateSize * 0.5f;
        for (var i = 0; i < (int)tera.PlateCount; i++)
        {
            var c = tera.GetPlatePosition(i);
            if (!float.IsFinite(c.X + c.Y)) continue;
            plates.Add((LampBake.PlatePath(folder, i), c.X, c.Y));
        }
    }

    private bool Scan(Vector3[] pts, long now, IDataManager data)
    {
        var world = LayoutWorld.Instance();
        var layout = world == null ? null : world->ActiveLayout;
        if (layout == null)
        {
            // (nothing to walk: what was known is let go, not left standing)
            if (placed.Count > 0 || set.Pieces.Length > 0) { placed.Clear(); spheres.Clear(); set = GroundSet.Empty; Parts = 0; Pieces = 0; Waiting = 0; }
            return false;
        }
        var t0 = Stopwatch.GetTimestamp();
        try { FindPlates(layout, data); } catch { plates.Clear(); }
        // the followed characters' middle and how far they stand from it: one distance settles most parts
        var mid = Vector3.Zero;
        foreach (var q in pts) mid += q;
        mid /= pts.Length;
        var midR = 0f;
        foreach (var q in pts) midR = MathF.Max(midR, Vector3.Distance(q, mid));
        var walked = 0;
        var want = new List<(float D, nint Key, string Path, Pose At, Vector3 C, float R)>();
        var key = InstanceType.BgPart;
        if (layout->InstancesByType.TryGetValuePointer(in key, out var bb) && bb != null && bb->Value != null)
            foreach (var entry in *bb->Value)
            {
                walked++;
                var inst = (BgPartsLayoutInstance*)entry.Item2.Value;
                if (inst == null || inst->GraphicsObject == null) continue;
                var g = (SceneObject*)inst->GraphicsObject;
                if (!((SceneDrawObject*)inst->GraphicsObject)->IsVisible) continue;
                Vector3 pos = g->Position;
                var sphere = MathF.Max(inst->BoundingSphereSize, 0.5f);
                if (!float.IsFinite(pos.X + pos.Y + pos.Z + sphere)) continue;
                var k = (nint)inst;
                var known = spheres.TryGetValue(k, out var sp);
                // (far from everyone, by its known sphere or, not known, by its place from Wide off)
                var far = known ? Vector3.Distance(sp.C, mid) - sp.R - midR - Reach : Vector3.Distance(pos, mid) - sphere - midR - Wide;
                if (far > 0f && !(known && sp.At.Pos != pos)) continue;
                Quaternion rot = g->Rotation;
                Vector3 scale = g->Scale;
                if (!float.IsFinite(rot.X + rot.Y + rot.Z + rot.W + scale.X + scale.Y + scale.Z)) continue;
                var at = new Pose(pos, rot, scale);
                string path;
                Vector3 c; float r;
                if (known && sp.At == at) { path = sp.Path; c = sp.C; r = sp.R; spheres[k] = sp with { Seen = now }; }
                else
                {
                    if (NearTo(pts, pos, sphere) > Wide) { if (known) spheres.Remove(k); continue; }
                    try { var s = inst->GetPrimaryPath(); path = s.HasValue ? s.ToString() : ""; } catch { path = ""; }
                    if (!path.EndsWith(".mdl", StringComparison.OrdinalIgnoreCase)) continue;
                    if (modelBounds.TryGetValue(path, out var mb))
                    {
                        var m = Matrix4x4.CreateScale(scale) * Matrix4x4.CreateFromQuaternion(rot) * Matrix4x4.CreateTranslation(pos);
                        c = Vector3.Transform(mb.C, m);
                        r = mb.R * MathF.Max(MathF.Abs(scale.X), MathF.Max(MathF.Abs(scale.Y), MathF.Abs(scale.Z)));
                        if (!float.IsFinite(c.X + c.Y + c.Z + r)) continue;
                        spheres[k] = new Sphere(at, path, c, r, now);
                    }
                    else
                    {
                        // its model's bounds asked for, once a model; meanwhile its place and the layout's sphere
                        if (boundsAsked.Add(path)) jobs.Enqueue((gen, 0, path, default, true));
                        c = pos; r = sphere;
                    }
                }
                var near = NearTo(pts, c, r);
                if (near > Reach) continue;
                want.Add((near, k, path, at, c, r));
            }
        Walked = walked;
        // the terrain's plates under the followed characters (a part each at its place, never moving; keys below zero)
        for (var i = 0; i < plates.Count; i++)
        {
            var (platePath, x, z) = plates[i];
            var near = float.MaxValue;
            foreach (var q in pts) near = MathF.Min(near, LampBake.PlateDistXZ(q.X, q.Z, x, z, plateHalf));
            if (near > Reach) continue;
            want.Add((near, -(nint)(i + 1), platePath, new Pose(new Vector3(x, 0f, z), Quaternion.Identity, Vector3.One), new Vector3(x, 0f, z), plateHalf * 1.4143f));
        }
        if (want.Count > MaxParts) { want.Sort((a, b) => a.D.CompareTo(b.D)); want.RemoveRange(MaxParts, want.Count - MaxParts); }
        var waiting = 0;
        foreach (var (near, k, path, at, c, r) in want)
        {
            if (movingUntil.TryGetValue(k, out var until) && now < until)
            {
                // (seen moving lately: left out; if it still moves, the time starts again)
                if (placed.TryGetValue(k, out var mv)) { if (mv.At != at) movingUntil[k] = now + MovingFor; placed.Remove(k); dirty = true; }
                continue;
            }
            var wasMoving = movingUntil.Remove(k);
            if (placed.TryGetValue(k, out var pl))
            {
                if (pl.At != at || !string.Equals(pl.Path, path, StringComparison.OrdinalIgnoreCase))
                {
                    // it moved between two walks (a lift, a door, a ship): left out for a while; the collision has it
                    movingUntil[k] = now + MovingFor;
                    placed.Remove(k); dirty = true;
                    continue;
                }
                if (pl.Hold) { pl.Hold = false; dirty = true; }   // (seen still at the same place a second time: built now)
            }
            else
            {
                // (one that moved lately is only looked at this time: built when the next walk finds it at the same place)
                pl = new Placed { Path = path, At = at, Hold = wasMoving };
                placed[k] = pl;
                dirty = true;
            }
            pl.Seen = now; pl.Near = near; pl.C = c; pl.R = r;
            if (!pl.Built)
            {
                waiting++;
                if (!pl.Asked && !pl.Hold) { pl.Asked = true; jobs.Enqueue((gen, k, path, at, false)); }
            }
        }
        // those no longer wanted; the moving ones' times run out; the known spheres of parts not seen for a while
        List<nint>? gone = null;
        foreach (var (k, pl) in placed) if (pl.Seen != now) (gone ??= new List<nint>()).Add(k);
        if (gone != null) { foreach (var k in gone) placed.Remove(k); dirty = true; }
        if (movingUntil.Count > 0)
        {
            gone = null;
            foreach (var (k, until) in movingUntil) if (now >= until + MovingFor) (gone ??= new List<nint>()).Add(k);
            if (gone != null) foreach (var k in gone) movingUntil.Remove(k);
        }
        if (spheres.Count > 4096)
        {
            gone = null;
            foreach (var (k, s) in spheres) if (now - s.Seen > 30_000) (gone ??= new List<nint>()).Add(k);
            if (gone != null) foreach (var k in gone) spheres.Remove(k);
        }
        Parts = want.Count; Waiting = waiting;
        WalkMs = (float)Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
        return true;
    }

    private void Publish()
    {
        dirty = false;
        // the nearest first under the cap; a wanted part that isn't read, is held, or is left out for the cap: a circle in which
        // nothing is answered (its top may be the ground there)
        var all = new List<Placed>(placed.Values);
        all.Sort((a, b) => a.Near.CompareTo(b.Near));
        var list = new List<GroundPiece>();
        var circles = new List<float>();
        long bytes = 0;
        int over = 0, wide = 0;
        foreach (var pl in all)
        {
            pl.Over = false;
            if (pl.Built && pl.Piece == null) continue;                       // (read: nothing walkable in it, or unreadable)
            if (pl.Built && bytes + pl.Piece!.Bytes <= MaxPieceBytes)
            {
                bytes += pl.Piece.Bytes; list.Add(pl.Piece); wide = Math.Max(wide, pl.Piece.Wide);
                continue;
            }
            if (pl.Built) { pl.Over = true; over++; }
            circles.Add(pl.C.X); circles.Add(pl.C.Z); circles.Add(MathF.Max(pl.R, 0.5f));
        }
        set = new GroundSet(list.ToArray(), circles.ToArray());
        Pieces = list.Count; PieceMb = bytes / 1048576f; LeftOut = over; WideMost = wide;
    }

    // the worker: a job a placed part, or a model's bounds alone; each model read once and kept
    private void Work(IDataManager data)
    {
        while (!stopping && jobs.TryDequeue(out var job))
        {
            if (job.Gen != gen) continue;
            GroundPiece? piece = null;
            try
            {
                var m = ModelFor(data, job.Path);
                if (job.BoundsOnly) continue;
                if (m != null && m.Meshes.Count > 0)
                {
                    var world = Matrix4x4.CreateScale(job.At.Scale) * Matrix4x4.CreateFromQuaternion(job.At.Rot) * Matrix4x4.CreateTranslation(job.At.Pos);
                    piece = GroundPiece.Build(m.Meshes, world);
                }
            }
            catch (Exception ex)
            {
                Plugin.Log.Debug($"Lightwarden: the ground from the world's models couldn't place {job.Path}: {ex.Message}");
                if (job.BoundsOnly) continue;
                piece = null;
            }
            done.Enqueue((job.Gen, job.Key, job.Path, job.At, piece));
        }
    }

    private ModelTris? ModelFor(IDataManager data, string path)
    {
        var now = Environment.TickCount64;
        if (models.TryGetValue(path, out var have)) { if (have != null) have.Used = now; return have; }
        ModelTris? m = null;
        var min = new Vector3(float.MaxValue); var max = new Vector3(float.MinValue);
        try
        {
            var mdl = data.GetFile<MdlFile>(path);
            if (mdl != null)
            {
                m = new ModelTris { Used = now };
                var model = new Model(mdl, Model.ModelLod.High, 1);
                // a terrain plate with the ground itself among its meshes: its shadow stand-ins are left out (LampBake.PlateLeavesOut)
                var plate = LampBake.IsPlate(path);
                var plateHasGround = false;
                if (plate)
                    foreach (var mesh in model.Meshes)
                        if (mesh?.Types != null && mesh.Vertices != null && mesh.Indices != null && mesh.Indices.Length >= 3)
                            foreach (var t in mesh.Types) if (t is Mesh.MeshType.Main) plateHasGround = true;
                foreach (var mesh in model.Meshes)
                {
                    if (mesh == null || mesh.Vertices == null || mesh.Indices == null || mesh.Indices.Length < 3) continue;
                    bool skip = false, isGround = false, isStandIn = false;
                    if (mesh.Types != null)
                        foreach (var t in mesh.Types)
                        {
                            if (t is Mesh.MeshType.Main) isGround = true;
                            if (t is Mesh.MeshType.Shadow or Mesh.MeshType.TerrainShadow) isStandIn = true;
                            if (t is Mesh.MeshType.Water or Mesh.MeshType.VerticalFog or Mesh.MeshType.LightShaft or Mesh.MeshType.Glass) skip = true;
                        }
                    // (a part's shadow stand-in is not what is seen; a plate's is kept only when the plate has no ground of its own)
                    if (isStandIn && !isGround && (!plate || plateHasGround)) skip = true;
                    if (skip) continue;
                    var kind = MaterialKind(data, mesh.Material);
                    if (kind == 0) continue;
                    var nv = mesh.Vertices.Length;
                    var pos = new float[nv * 3];
                    for (var v = 0; v < nv; v++)
                    {
                        var p = mesh.Vertices[v].Position ?? Vector4.Zero;
                        pos[v * 3] = p.X; pos[v * 3 + 1] = p.Y; pos[v * 3 + 2] = p.Z;
                        var q = new Vector3(p.X, p.Y, p.Z);
                        if (float.IsFinite(q.X + q.Y + q.Z)) { min = Vector3.Min(min, q); max = Vector3.Max(max, q); }
                    }
                    var idx = new uint[mesh.Indices.Length - mesh.Indices.Length % 3];
                    for (var k = 0; k < idx.Length; k++) { var i = mesh.Indices[k]; idx[k] = i < nv ? i : 0u; }
                    m.Meshes.Add((pos, idx, kind == 2));
                    m.Bytes += pos.Length * 4L + idx.Length * 4L;
                }
            }
        }
        catch (Exception ex)
        {
            // (remembered as unreadable: not read again for every part that uses it)
            Plugin.Log.Debug($"Lightwarden: the ground from the world's models couldn't read {path}: {ex.Message}");
            m = null;
        }
        models[path] = m;
        var has = m != null && m.Meshes.Count > 0 && min.X <= max.X;
        var centre = has ? (min + max) * 0.5f : Vector3.Zero;
        modelBounds[path] = (centre, has ? Vector3.Distance(max, centre) : 0f);
        if (m != null) modelBytes += m.Bytes;
        // over the cap: the ones not used for longest go (a placed piece keeps its own triangles; the model is only for placing more)
        if (modelBytes > MaxModelBytes)
        {
            var byAge = new List<(long Used, string Path)>();
            foreach (var (k, v) in models) if (v != null && !ReferenceEquals(v, m)) byAge.Add((v.Used, k));
            byAge.Sort((a, b) => a.Used.CompareTo(b.Used));
            foreach (var (_, k) in byAge)
            {
                if (modelBytes <= MaxModelBytes * 3 / 4) break;
                if (models[k] is { } old) modelBytes -= old.Bytes;
                models.Remove(k);
            }
        }
        return m;
    }

    // a material's surface as ground, by the rule the lamp bake has for what casts a shadow (LampBake.ShadowRule): nothing (water, a
    // light shaft, fog, a scrolling overlay, a decal, a cut-out cut away whole): 0; a cut-out (leaves, a grating): 2; else 1. Not
    // read: 1.
    private byte MaterialKind(IDataManager data, Material? mat)
    {
        if (mat == null) return 1;
        var path = mat.ResolvedPath ?? mat.MaterialPath;
        if (string.IsNullOrEmpty(path)) return 1;
        if (materialKind.TryGetValue(path, out var kind)) return kind;
        kind = 1;
        try
        {
            var mf = data.GetFile<MtrlFile>(path);
            if (mf != null)
            {
                var shpk = new Material(mf).ShaderPack ?? "";
                var keys = new List<(uint, uint)>();
                if (mf.ShaderKeys != null) foreach (var k in mf.ShaderKeys) keys.Add((k.Category, k.Value));
                var rule = LampBake.ShadowRule(shpk, keys, id => LampBake.ConstantOf(mf, id));
                kind = rule.Kind == LampBake.CastKind.None ? (byte)0 : rule.Kind == LampBake.CastKind.CutOut ? (byte)2 : (byte)1;
            }
        }
        catch { kind = 1; }
        materialKind[path] = kind;
        return kind;
    }

    /// <summary>Unloading: the worker finished (a moment at most: it stops after the model in hand).</summary>
    public void Stop()
    {
        stopping = true;
        try { worker?.Wait(3000); } catch { }
        set = GroundSet.Empty;
    }
}
