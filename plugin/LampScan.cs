using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using FFXIVClientStructs.FFXIV.Client.Graphics.Render;
using FFXIVClientStructs.FFXIV.Client.LayoutEngine;
using FFXIVClientStructs.FFXIV.Client.LayoutEngine.Layer;
using FFXIVClientStructs.Interop;
using FFXIVClientStructs.STD;
using GameObjectManager = FFXIVClientStructs.FFXIV.Client.Game.Object.GameObjectManager;
using LayoutTable = FFXIVClientStructs.STD.StdMap<ulong, FFXIVClientStructs.Interop.Pointer<FFXIVClientStructs.FFXIV.Client.LayoutEngine.ILayoutInstance>>;
using LayoutNode = FFXIVClientStructs.STD.Helper.RedBlackTree<
    FFXIVClientStructs.STD.StdPair<ulong, FFXIVClientStructs.Interop.Pointer<FFXIVClientStructs.FFXIV.Client.LayoutEngine.ILayoutInstance>>, ulong,
    FFXIVClientStructs.STD.Helper.PairKeyExtractor<ulong, FFXIVClientStructs.Interop.Pointer<FFXIVClientStructs.FFXIV.Client.LayoutEngine.ILayoutInstance>>>.Node;
using SceneDrawObject = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.DrawObject;
using SceneObject = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.Object;

namespace Lightwarden;

internal sealed unsafe partial class LampBake
{
    internal const double ScanBudgetMs = 0.6;
    internal const double ScanBudgetLeastMs = 0.15;
    internal const int ScanSpread = 40;
    private double ScanShareMs => ScanMs > 0f ? Math.Clamp(ScanMs / ScanSpread, ScanBudgetLeastMs, ScanBudgetMs) : ScanBudgetMs;
    internal const double ScanBudgetFirstMs = 2.0;
    internal const double ScanBudgetZoneMs = 4.0;
    private double ScanFirstMs => ZoneOn ? ScanBudgetZoneMs : ScanBudgetFirstMs;
    private IEnumerator<bool>? scan;
    private nint scanLayout;
    private double scanSum, scanMost;
    private int scanFrames, scansDone;
    public bool Scanning => scan != null;
    /// <summary>The last scan's frames, and the most it took of one (ms); ScanMs is all of it.</summary>
    public int ScanFrames;
    public float ScanMost;

    private void ScanOn()
    {
        if (LayoutNow() != scanLayout) { ScanDrop(); lastScan = 0; return; }
        var t0 = Stopwatch.GetTimestamp();
        var until = t0 + (long)((scansDone > 0 ? ScanShareMs : ScanFirstMs) * 0.001 * Stopwatch.Frequency);
        var more = false;
        try { while ((more = scan!.MoveNext()) && Stopwatch.GetTimestamp() < until) { } }
        catch (Exception ex) { more = false; Status = "Scan failed: " + ex.Message; Plugin.Log.Error(ex, "Lightwarden: the lamp bake's scan failed."); }
        var ms = Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
        scanSum += ms; scanMost = Math.Max(scanMost, ms); scanFrames++;
        if (more) return;
        ScanDrop();
        ScanMs = (float)scanSum; ScanMost = (float)scanMost; ScanFrames = scanFrames;
        if (ScanMs > 200f && !slowLogged)
        {
            slowLogged = true;
            Plugin.Log.Information($"Lightwarden: the lamp bake's scan took {ScanMs:0} ms over {ScanFrames} frames ({LightsNear} lights, {Parts} parts, {ModelsWanted} models).");
        }
    }

    private void ScanStart(Vector3 camera, Vector3 lookAt, Func<string, int> overrideOf)
    {
        scan = Scan(camera, lookAt, overrideOf);
        scanLayout = LayoutNow();
        scanSum = scanMost = 0; scanFrames = 0;
        ScanOn();
    }

    private void ScanDrop() { scan?.Dispose(); scan = null; }

    private static nint LayoutNow() { var world = LayoutWorld.Instance(); return world == null ? 0 : (nint)world->ActiveLayout; }

    private static LayoutTable* TableOf(InstanceType type)
    {
        var world = LayoutWorld.Instance();
        var layout = world == null ? null : world->ActiveLayout;
        if (layout == null) return null;
        return layout->InstancesByType.TryGetValuePointer(in type, out var t) && t != null ? t->Value : null;
    }
    internal static LayoutNode* From(LayoutTable* table, ulong key)
    {
        if (table == null || table->WithOps.Tree.Head == null) return null;
        var n = table->WithOps.Tree.FindLowerBound(in key).Bound;
        return n == null || n->_Isnil ? null : n;
    }

    private static bool ScanPlayer(Vector3 lookAt, out Vector3 player)
    {
        player = lookAt;
        var world = LayoutWorld.Instance();
        if (world == null || world->ActiveLayout == null) return false;
        player = PlayerFeet() ?? lookAt;
        return true;
    }

    /// <summary>Your character's place, at the feet; null when there is none.</summary>
    internal static Vector3? PlayerFeet()
    {
        var mgr = GameObjectManager.Instance();
        if (mgr == null) return null;
        var objs = mgr->Objects.IndexSorted;
        if (objs.Length == 0 || objs[0].Value == null) return null;
        Vector3 at = objs[0].Value->Position;
        return float.IsFinite(at.X + at.Y + at.Z) ? at : null;
    }

    private const int ScanUnits = 128;

    private bool ScanLights(ref ulong at, List<LightRec> lights, Func<Vector3, float> near, float scanReach, float lightReach, bool on, float maxRange,
                            bool zoneLampsWalk, Func<string, int> overrideOf)
    {
        var used = 0;
        for (var n = From(TableOf(InstanceType.Light), at); n != null && !n->_Isnil; n = n->Next())
        {
            if (used >= ScanUnits) { at = n->_Myval.Item1; return false; }
            used++;
            var inst = (LightLayoutInstance*)n->_Myval.Item2.Value;
            if (inst == null || inst->GraphicsObject == null) continue;
            var light = inst->GraphicsObject;
            var r = light->RenderLight;
            if (r == null) continue;
            var o = (SceneObject*)light;
            Vector3 pos = o->Position;
            var shape = (int)r->LightShape;
            var range = r->Range;
            if (!(range > 0f) || !float.IsFinite(pos.X + pos.Y + pos.Z)) continue;
            pos = StandsAt((nint)light, pos, out var game);
            if (zoneLampsWalk && (shape == (int)LightShape.PointLight || shape == (int)LightShape.SpotLight) && range >= 0.5f && range <= maxRange)
            {
                used += 7;
                var zshape = shape == (int)LightShape.PointLight && SwitchedSpot is { } zsw && zsw((nint)light) ? (uint)LightShape.SpotLight : (uint)shape;
                ZoneLightSee((nint)light, pos, game, range, zshape, overrideOf);
            }
            var d = near(pos);
            if (d > lightReach + range) continue;
            used += 7;
            var keyShape = shape == (int)LightShape.PointLight && SwitchedSpot is { } sw && sw((nint)light) ? (uint)LightShape.SpotLight : (uint)shape;
            var rec = new LightRec
            {
                Ptr = (nint)light, Pos = pos, Range = range, Shape = shape, Intensity = r->Intensity, Color = r->Color,
                GameIntensity = GameIntensityOf is { } gi && gi((nint)light, r->Intensity, out var g0) ? g0 : r->Intensity,
                Visible = ((SceneDrawObject*)light)->IsVisible,
                Key = LightKeyOf((nint)light, keyShape, pos),
            };
            rec.GamePos = game; rec.Moved = game != pos;
            rec.GameKey = rec.Moved ? KeyAt(keyShape, game) : rec.Key;
            rec.Override = overrideOf(rec.GameKey);
            rec.NearR = NearRFor(on, shape, range, d, scanReach, maxRange);
            if (rec.Moved) rec.NearR = MathF.Max(rec.NearR, Vector3.Distance(game, pos) + LampSearch);
            if (lastPos.TryGetValue(rec.Ptr, out var was) && Vector3.DistanceSquared(was, game) > 0.02f * 0.02f) moving.Add(rec.Ptr);
            lastPos[rec.Ptr] = game;
            lights.Add(rec);
        }
        return true;
    }

    private readonly Dictionary<nint, (uint Shape, Vector3 Pos, string Key)> lightKeys = new();
    private string LightKeyOf(nint light, uint shape, Vector3 pos)
    {
        if (lightKeys.TryGetValue(light, out var k) && k.Shape == shape && k.Pos == pos) return k.Key;
        var key = KeyAt(shape, pos);
        lightKeys[light] = (shape, pos, key);
        return key;
    }
    private static string KeyAt(uint shape, Vector3 pos) => string.Format(CultureInfo.InvariantCulture, "{0}:{1:0.0},{2:0.0},{3:0.0}", shape, pos.X, pos.Y, pos.Z);

    private sealed class PartMemo
    {
        public ulong Key;
        public byte[] Utf8 = Array.Empty<byte>();
        public string Path = "";
        public PartRec? Rec;
    }
    private readonly Dictionary<nint, PartMemo> partMemos = new();

    private sealed class PartWalk
    {
        public Vector3 Camera, LookAt, Player;
        public bool GlowOn, WorldRound;
        public bool ZoneWalk;
        public float WorldReach, GlowReach, ConeLength;
        public NearCells Lights = null!;
        public NearCells? Glows;
        public ViewCone? Cone;
        public long Now;
        public ulong At;
        public int Walked, NoGfx, Hidden, Moving;
        public long Ticks;
        public float Near(Vector3 q) => MathF.Min(MathF.Min(Vector3.Distance(q, Camera), Vector3.Distance(q, LookAt)), Vector3.Distance(q, Player));
    }

    private bool ScanParts(PartWalk w, List<PartRec> parts)
    {
        var t0 = Stopwatch.GetTimestamp();
        var used = 0;
        var done = true;
        for (var n = From(TableOf(InstanceType.BgPart), w.At); n != null && !n->_Isnil; n = n->Next())
        {
            var key = n->_Myval.Item1;
            if (used >= ScanUnits) { w.At = key; done = false; break; }
            used++; w.Walked++;
            var inst = (BgPartsLayoutInstance*)n->_Myval.Item2.Value;
            if (inst == null || inst->GraphicsObject == null) { w.NoGfx++; continue; }
            var g = (SceneObject*)inst->GraphicsObject;
            if (w.ZoneWalk) zoneLayoutGfx.Add((nint)g);
            if (!((SceneDrawObject*)inst->GraphicsObject)->IsVisible) { w.Hidden++; continue; }
            Vector3 pos = g->Position;
            var sphere = MathF.Max(inst->BoundingSphereSize, 0.5f);
            if (!float.IsFinite(pos.X + pos.Y + pos.Z + sphere)) continue;
            if (w.ZoneWalk) { used++; ZoneSee((nint)inst, key, g, pos); }
            if (!(w.WorldRound && w.Near(pos) <= w.WorldReach + sphere)
                && !w.Lights.Near(pos, sphere) && !(w.GlowOn && (w.Near(pos) <= w.GlowReach + sphere || (w.Glows != null && w.Glows.Near(pos, sphere))
                                                                 || (w.Cone != null && w.Cone.Holds(pos, sphere, w.ConeLength))
                                                                 || (w.Glows != null && partSpheres.TryGetValue((nint)inst, out var ps) && w.Glows.Near(ps.C, ps.R)))))
                continue;
            used += 7;
            if (PartOf(inst, key, g, pos, sphere, w) is { } rec) parts.Add(rec);
        }
        w.Ticks += Stopwatch.GetTimestamp() - t0;
        return done;
    }

    internal const int RtZoneGlowPowerAt = 0xCD;
    private PartRec? PartOf(BgPartsLayoutInstance* inst, ulong key, SceneObject* g, Vector3 pos, float sphere, PartWalk w)
    {
        if (!partMemos.TryGetValue((nint)inst, out var m) || m.Key != key) partMemos[(nint)inst] = m = new PartMemo { Key = key };
        try
        {
            var s = inst->GetPrimaryPath();
            var utf8 = s.HasValue ? MemoryMarshal.CreateReadOnlySpanFromNullTerminated(s.Value) : default;
            if (!utf8.SequenceEqual(m.Utf8))
            {
                var path = Encoding.UTF8.GetString(utf8);
                m.Utf8 = utf8.ToArray(); m.Path = path.EndsWith(".mdl", StringComparison.OrdinalIgnoreCase) ? path : ""; m.Rec = null;
            }
        }
        catch { m.Utf8 = Array.Empty<byte>(); m.Path = ""; m.Rec = null; }
        if (m.Path.Length == 0) return null;
        Quaternion rot = g->Rotation;
        Vector3 scale = g->Scale;
        var bo = inst->GraphicsObject;
        ulong raw0 = *(ulong*)((byte*)bo + 0xC8), raw1 = *(ulong*)((byte*)bo + 0xD0);
        var ci = (float)bo->ColorIntensity / 255f;
        var tint = new Vector4(bo->Color.R * ci, bo->Color.G * ci, bo->Color.B * ci, bo->Color.A / 255f);
        var lit = (byte)(raw0 >> (RtZoneGlowPowerAt - 0xC8) * 8) / 255f;
        if (m.Rec is { Read: true } was && was.LivePos == pos && was.LiveRot == rot && was.LiveScale == scale && was.LayoutSphere == sphere && was.Tint == tint)
        {
            was.TintRaw0 = raw0; was.TintRaw1 = raw1;
            was.Lit = lit;
            return was;
        }
        var livePos = pos; var liveRot = rot; var liveScale = scale;
        var movingNow = PoseFor(partPoses, (nint)inst, m.Path, ref pos, ref rot, ref scale, w.Now);
        if (movingNow) w.Moving++;
        var rec = new PartRec
        {
            Path = m.Path, Pos = pos, Rot = rot, Scale = scale, LayoutSphere = sphere, Moving = movingNow, Ptr = (nint)inst,
            Tint = tint, TintRaw0 = raw0, TintRaw1 = raw1, Lit = lit, LayoutKey = key, LivePos = livePos, LiveRot = liveRot, LiveScale = liveScale,
        };
        m.Rec = movingNow ? null : rec;
        return rec;
    }

    internal sealed class NearCells
    {
        private const int TableHalf = 128, WideCells = 1024;
        private List<LightRec> lights = new();
        private readonly List<int> wide = new();
        private int cx0, cz0, w, h;
        private int[] first = Array.Empty<int>(), list = Array.Empty<int>();

        private static int CellOf(float v) => (int)MathF.Floor(v / GridCell);
        private static bool Square(LightRec l, Vector3 mid, out int x0, out int x1, out int z0, out int z1)
        {
            var e = l.NearR + LampSearch;
            x0 = x1 = z0 = z1 = 0;
            if (!(e <= TableHalf * GridCell) || !(MathF.Abs(l.Pos.X - mid.X) + e < TableHalf * GridCell) || !(MathF.Abs(l.Pos.Z - mid.Z) + e < TableHalf * GridCell)) return false;
            x0 = CellOf(l.Pos.X - e); x1 = CellOf(l.Pos.X + e); z0 = CellOf(l.Pos.Z - e); z1 = CellOf(l.Pos.Z + e);
            return (x1 - x0 + 1) * (z1 - z0 + 1) <= WideCells;
        }

        public NearCells Fill(List<LightRec> of, Vector3 middle)
        {
            lights = of; wide.Clear(); w = h = 0;
            int xa = int.MaxValue, xb = int.MinValue, za = int.MaxValue, zb = int.MinValue;
            for (var i = 0; i < lights.Count; i++)
            {
                if (!Square(lights[i], middle, out var x0, out var x1, out var z0, out var z1)) { wide.Add(i); continue; }
                xa = Math.Min(xa, x0); xb = Math.Max(xb, x1); za = Math.Min(za, z0); zb = Math.Max(zb, z1);
            }
            if (xa > xb) return this;
            cx0 = xa; cz0 = za; w = xb - xa + 1; h = zb - za + 1;
            if (first.Length < w * h + 1) first = new int[w * h + 1 + w * h / 4]; else Array.Clear(first, 0, w * h + 1);
            for (var pass = 0; pass < 2; pass++)
            {
                for (var i = 0; i < lights.Count; i++)
                {
                    if (!Square(lights[i], middle, out var x0, out var x1, out var z0, out var z1)) continue;
                    for (var z = z0 - cz0; z <= z1 - cz0; z++)
                        for (var x = x0 - cx0; x <= x1 - cx0; x++)
                            if (pass == 0) first[z * w + x]++; else list[--first[z * w + x]] = i;
                }
                if (pass == 1) break;
                for (var c = 1; c <= w * h; c++) first[c] += first[c - 1];
                if (list.Length < first[w * h]) list = new int[first[w * h] + first[w * h] / 4];
            }
            return this;
        }

        private bool Reaches(int li, Vector3 pos, float sphere)
        {
            var l = lights[li];
            return Vector3.DistanceSquared(l.Pos, pos) < Sq(l.NearR + sphere + LampSearch);
        }

        public bool Near(Vector3 pos, float sphere)
        {
            foreach (var li in wide) if (Reaches(li, pos, sphere)) return true;
            if (w == 0) return false;
            float fx0 = MathF.Floor((pos.X - sphere) / GridCell) - cx0, fx1 = MathF.Floor((pos.X + sphere) / GridCell) - cx0;
            float fz0 = MathF.Floor((pos.Z - sphere) / GridCell) - cz0, fz1 = MathF.Floor((pos.Z + sphere) / GridCell) - cz0;
            if (!(fx1 >= 0f && fz1 >= 0f && fx0 < w && fz0 < h)) return false;
            int x0 = (int)MathF.Max(fx0, 0f), x1 = (int)MathF.Min(fx1, w - 1), z0 = (int)MathF.Max(fz0, 0f), z1 = (int)MathF.Min(fz1, h - 1);
            if ((x1 - x0 + 1) * (z1 - z0 + 1) > 16)
            {
                for (var li = 0; li < lights.Count; li++) if (Reaches(li, pos, sphere)) return true;
                return false;
            }
            for (var z = z0; z <= z1; z++)
                for (var x = x0; x <= x1; x++)
                    for (int k = first[z * w + x], end = first[z * w + x + 1]; k < end; k++)
                        if (Reaches(list[k], pos, sphere)) return true;
            return false;
        }
    }

    internal sealed class PointCells
    {
        private int[] head = Array.Empty<int>(), next = Array.Empty<int>(), cx = Array.Empty<int>(), cz = Array.Empty<int>();
        private int mask;
        private float size = 1f;
        public int Count { get; private set; }

        public PointCells Fill(int count, Func<int, Vector3> at, float cell)
        {
            Count = count; size = cell;
            var n = 16;
            while (n < count * 2) n *= 2;
            if (head.Length < n) head = new int[n]; else Array.Clear(head);
            mask = head.Length - 1;
            if (next.Length < count) { next = new int[count + count / 4]; cx = new int[next.Length]; cz = new int[next.Length]; }
            for (var i = count - 1; i >= 0; i--)
            {
                var p = at(i);
                cx[i] = Of(p.X); cz[i] = Of(p.Z);
                ref var b = ref head[Slot(cx[i], cz[i])];
                next[i] = b; b = i + 1;
            }
            return this;
        }
        public int Of(float v) => (int)MathF.Floor(Math.Clamp(v / size, -1e8f, 1e8f));
        /// <summary>Whether a square of r round a place is worth asking for by cells (else: ask every point).</summary>
        public bool Few(float r) { var n = 2f * r / size + 2f; return n * n <= MathF.Max(Count, 16f); }
        private int Slot(int x, int z) => (int)(((uint)x * 73856093u ^ (uint)z * 19349663u) & (uint)mask);
        /// <summary>The first point of a cell, then the ones after it (-1: no more).</summary>
        public int First(int x, int z) => Count == 0 ? -1 : On(head[Slot(x, z)] - 1, x, z);
        public int Next(int i) => On(next[i] - 1, cx[i], cz[i]);
        private int On(int i, int x, int z) { while (i >= 0 && (cx[i] != x || cz[i] != z)) i = next[i] - 1; return i; }
    }
    private readonly NearCells scanLightCells = new(), scanGlowCells = new();
    private readonly PointCells scanGlowAt = new(), scanLightAt = new(), scanLitAt = new();
    internal const float CloseCell = 4f;

    private sealed class Unread
    {
        private readonly List<PartRec> small = new(), big = new();
        private readonly PointCells cells = new();
        public void Add(PartRec p) => (p.LayoutSphere > GridCell ? big : small).Add(p);
        public void Close() => cells.Fill(small.Count, i => small[i].Pos, GridCell);
        /// <summary>One whose sphere (the layout's own) comes within r of c.</summary>
        public bool Near(Vector3 c, float r)
        {
            foreach (var p in big) if (Vector3.DistanceSquared(c, p.Pos) < Sq(r + p.LayoutSphere)) return true;
            var e = r + GridCell;
            if (!cells.Few(e))
            {
                foreach (var p in small) if (Vector3.DistanceSquared(c, p.Pos) < Sq(r + p.LayoutSphere)) return true;
                return false;
            }
            int x0 = cells.Of(c.X - e), x1 = cells.Of(c.X + e), z0 = cells.Of(c.Z - e), z1 = cells.Of(c.Z + e);
            for (var x = x0; x <= x1; x++)
                for (var z = z0; z <= z1; z++)
                    for (var i = cells.First(x, z); i >= 0; i = cells.Next(i))
                        if (Vector3.DistanceSquared(c, small[i].Pos) < Sq(r + small[i].LayoutSphere)) return true;
            return false;
        }
    }
}
