using System;
using System.Buffers;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Threading.Tasks;
using FFXIVClientStructs.FFXIV.Client.LayoutEngine;
using FFXIVClientStructs.FFXIV.Client.LayoutEngine.Layer;
using FFXIVClientStructs.FFXIV.Client.System.Resource.Handle;
using SceneObject = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.Object;
using SceneBgObject = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.BgObject;
using SceneDrawObject = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.DrawObject;
using SceneWorld = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.World;
using SceneObjectType = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.ObjectType;

namespace Lightwarden;

internal sealed unsafe partial class LampBake
{
    public bool ZoneOn { get; set; }
    public bool ZoneLists { get; set; } = true;
    /// <summary>What the add-on says (the tab, each frame).</summary>
    public uint ZoneTraced, ZoneListTaken;
    /// <summary>... and the parts its top level has room for (0: not known).</summary>
    public uint ZoneRoom;
    private bool ZoneActive => ZoneOn;

    public const uint ZoneSeqBit = 0x80000000u;
    public uint ZoneSeq { get; private set; }
    public int ZoneSlot { get; private set; }
    public bool ZoneInData { get; private set; }
    public uint ZoneListSeq { get; private set; }
    public int ZoneListSlot { get; private set; }
    public uint ZoneTerritory => zone == uint.MaxValue ? 0u : zone;

    public int ZoneParts, ZonePlaced, ZoneWaiting, ZonePathless, ZonePlates, ZoneMovers, ZoneFixtures, ZoneNoModel;
    public int ZoneLayoutAll, ZoneNoGraphics, ZoneHidden;
    public int ZoneCame, ZoneWent;
    public int ZoneFiles, ZoneListsOut, ZoneForced;
    public int ZoneInFile, ZoneModelsInFile, ZoneDynInFile;
    public int ZoneFixturesInFile;
    public int ZoneFinesInFile;
    public long ZoneFileBytes;
    public int ZoneTexSlices, ZoneTexLooks, ZoneTexMeshes, ZoneTexDropped, ZoneTexNormals;
    public float ZoneFileMs, ZoneListMs, ZoneWalkMs, ZoneSnapMs;
    public float ZoneStreamRadius = -1f;
    public string ZoneError = "";

    public const long ZoneFirstMs = 2500, ZonePartialMs = 6000, ZoneListEveryMs = 400, ZoneRewriteMs = 10000, ZoneListWaitMs = 4000;
    public const long ZoneRetryMs = 5000;
    public const long ZoneLackMs = 3000, ZoneResolveMs = 200;
    /// <summary>(package 251) While all that the file lacks stands farther away than this, it is written again only so much later (from the visit's third on).</summary>
    public const float ZoneFarM = 100f;
    public const long ZoneFarMs = 14000;
    public const float ZoneFar = 1e6f, ZoneScaleMost = 1e4f;
    public const int ZoneMasksMost = 2048;
    public const ulong ZonePlateKey = 0xFFFE000000000000UL;
    public const ulong ZoneSceneKey = 0xFFFD000000000000UL;

    private sealed class ZPart
    {
        public nint Ptr; public ulong Key;
        public string? Path;
        public Vector3 Pos, Scale = Vector3.One; public Quaternion Rot = Quaternion.Identity;
        public long Seen;
        public bool Moving, Fixture, Terrain, Gone, Asked, None, Counted;
        public bool Scene;
        public long MovedWalk = -10;
        public ModelData? Model;
        public long PlacedNo;
        public uint First, Count, RangeSeq;
        public int Range;
        public float Dist;
        public long PickNo;
        public long FixNo;
        public nint Vt, Mh;
        public uint Glow, GlowSinceCode;
        public float GlowListed = 1f, GlowSince;
        public bool GlowOwn;
        public long GlowNear, GlowLit;
    }
    internal struct ZSnap
    {
        public string Path; public ModelData Model; public nint Ptr; public ulong Key;
        public Vector3 Pos, Scale; public Quaternion Rot;
        public uint First, Count; public bool Terrain, Fixture;
        public uint Glow;
    }
    private readonly Dictionary<nint, ZPart> zoneParts = new();
    private readonly List<ZPart> zonePlates = new();
    private readonly List<ZPart> zonePathless = new(), zoneUnresolved = new(), zoneAsk = new();
    private readonly List<nint> zoneGone = new();
    private bool zonePlatesTaken, zoneHas;
    private long zoneWalkedNo, zoneLackAt, zoneResolvedAt;
    private long zoneWalkNo, zoneSeenNow, zoneStartAt, zoneLastFileAt, zoneLastListAt, zoneListOutAt;
    private long zoneChangeNo, zoneListedNo;
    private long zoneFileChangeNo;
    private int zoneNewModels;
    private long zoneFailedAt, zonePickNo;
    private readonly List<ZPart> zonePicked = new();
    private Dictionary<string, (uint First, uint Count)> zoneRanges = new(StringComparer.OrdinalIgnoreCase);
    private Vector3 zoneListCam;
    private bool zoneForceFile, zoneListOwed;
    private bool zoneGlowOwed;
    public int ZoneGlowing, ZoneGlowOff;
    public const int ObjectGlowAddonMinor = 30872;
    public const long ZoneGlowEveryMs = 2000;
    public const long ZoneGlowDimMs = 20000;
    private int zoneEpoch;
    private uint zoneFileNo, zoneListNo, zoneForcedFor;
    private uint zoneTracedSeen; private long zoneTracedAt;
    private int zoneFileSlotUsed = 1, zoneListSlotUsed = 1;
    private readonly (uint File, uint List, ulong[] Keys, WaveRow[] Waves)[] zoneDynSets = new (uint, uint, ulong[], WaveRow[])[32];
    private int zoneDynNext;

    private sealed class ZoneWrite
    {
        public bool IsList; public string Error = ""; public bool InData; public int Slot; public uint Seq, ListSeq, BaseSeq;
        public int Gen, Epoch; public uint Zone; public long ChangeNo;
        public Dictionary<string, (uint First, uint Count)>? Ranges; public ulong[] DynKeys = Array.Empty<ulong>();
        public WaveRow[] Waves = Array.Empty<WaveRow>(); public int Fines;
        public int Parts, Models, Dyn, Fixtures; public long Bytes; public float Ms;
        public int TexSlices, TexLooks, TexMeshes, TexDropped, TexNormals;
        public int Seen, CastOnly;
        public int Water;
    }
    public int ZoneSeen, ZoneCastOnly, ZoneWater;
    private Task<ZoneWrite>? zoneWriting;

    private void ZoneForget()
    {
        zoneParts.Clear(); zonePlates.Clear(); zonePathless.Clear(); zoneUnresolved.Clear(); zoneGone.Clear(); zoneAsk.Clear();
        zonePlatesTaken = false; zoneHas = false;
        zoneStartAt = zoneLastFileAt = zoneLastListAt = zoneListOutAt = 0;
        zoneChangeNo = zoneListedNo = zoneFileChangeNo = 0; zoneNewModels = 0; zoneForceFile = zoneListOwed = zoneGlowOwed = false;
        zoneForcedFor = 0; zoneFailedAt = 0; zonePicked.Clear();
        zoneTracedSeen = 0; zoneTracedAt = 0;
        zoneEpoch++;
        zoneRanges = new Dictionary<string, (uint First, uint Count)>(StringComparer.OrdinalIgnoreCase);
        Array.Clear(zoneDynSets); zoneDynNext = 0;
        ZoneSeq = 0; ZoneListSeq = 0;
        ZoneParts = ZonePlaced = ZoneWaiting = ZonePathless = ZonePlates = ZoneMovers = ZoneFixtures = ZoneNoModel = 0;
        ZoneCame = ZoneWent = ZoneFiles = ZoneListsOut = ZoneForced = ZoneInFile = ZoneModelsInFile = ZoneDynInFile = 0;
        ZoneFixturesInFile = 0;
        ZoneSceneAll = ZoneSceneExtra = ZoneSceneHidden = ZoneSceneAnimated = 0; ZoneSceneMs = 0f;
        zoneSceneAnimated.Clear(); zoneSceneNew.Clear(); zoneLayoutGfx.Clear();
        ZoneFileBytes = 0; ZoneFileMs = ZoneSnapMs = ZoneListMs = ZoneWalkMs = 0f; ZoneError = "";
        zoneListPubChangeNo = 0;
        zoneLackAt = zoneResolvedAt = 0; zoneReadNews = false; ZoneReadModels = ZoneReadWorkers = 0; ZoneReadMs = 0f; zoneReadTick = 0;
        ZoneAheadDrop(); ZoneRested = 0;
        ZoneLampsForget();
    }

    private void ZoneWalkBegin()
    {
        zoneWalkNo++; zoneSeenNow = 0;
        zoneLayoutGfx.Clear();
        if (!zoneHas) { zoneHas = true; zoneStartAt = Environment.TickCount64; }
    }

    internal static bool ZoneMoved(Vector3 p0, Quaternion r0, Vector3 s0, Vector3 p1, Quaternion r1, Vector3 s1)
    {
        var dq = MathF.Max(MathF.Max(MathF.Abs(r0.X - r1.X), MathF.Abs(r0.Y - r1.Y)),
                           MathF.Max(MathF.Abs(r0.Z - r1.Z), MathF.Abs(r0.W - r1.W)));
        return Vector3.DistanceSquared(p0, p1) > MovedPos * MovedPos || dq > MovedRot ||
               Vector3.DistanceSquared(s0, s1) > MovedScale * MovedScale;
    }
    private static float ZoneMaxScale(Vector3 s) => MathF.Max(MathF.Abs(s.X), MathF.Max(MathF.Abs(s.Y), MathF.Abs(s.Z)));
    /// <summary>A rotation as the zone's file, its lists and the moving parts' poses all have it.</summary>
    internal static Quaternion ZoneRot(Quaternion q)
    {
        var q2 = q.LengthSquared();
        if (!float.IsFinite(q2) || q2 < 1e-8f) return Quaternion.Identity;
        return MathF.Abs(q2 - 1f) <= 1e-4f ? q : Quaternion.Normalize(q);
    }

    private void ZoneSee(nint ptr, ulong key, SceneObject* g, Vector3 pos, bool scene = false)
    {
        Quaternion rot = ZoneRot(g->Rotation); Vector3 scale = g->Scale;
        if (!float.IsFinite(scale.X + scale.Y + scale.Z)) scale = Vector3.One;
        if (!(MathF.Abs(pos.X) < ZoneFar && MathF.Abs(pos.Y) < ZoneFar && MathF.Abs(pos.Z) < ZoneFar) ||
            !(ZoneMaxScale(scale) < ZoneScaleMost)) return;
        if (!zoneParts.TryGetValue(ptr, out var z) || z.Key != key)
        {
            if (z != null) { z.Gone = true; if (z.Counted) { ZoneWent++; zoneChangeNo++; } }
            z = new ZPart
            {
                Ptr = ptr, Key = key, Pos = pos, Rot = rot, Scale = scale, Scene = scene,
                Path = scene ? ZoneScenePathOf(ptr) : ZonePathOf(ptr),
            };
            zoneParts[ptr] = z;
            zonePathless.Add(z);
        }
        else if (ZoneMoved(z.Pos, z.Rot, z.Scale, pos, rot, scale))
        {
            z.Pos = pos; z.Rot = rot; z.Scale = scale;
            if (z.Scene && AddonMinor < MovesAddonMinor)
            {
                if (z.MovedWalk + 1 == zoneWalkNo)
                {
                    zoneParts.Remove(ptr);
                    z.Gone = true;
                    if (z.Counted) { ZoneWent++; zoneChangeNo++; }
                    zoneSceneAnimated[ptr] = key;
                    return;
                }
                z.MovedWalk = zoneWalkNo;
                if (z.Counted) zoneChangeNo++;
            }
            else if (!z.Moving) { z.Moving = true; if (z.Counted) zoneChangeNo++; }
        }
        if (scene) { z.Vt = *(nint*)g; z.Mh = (nint)((SceneBgObject*)g)->ModelResourceHandle; }
        if (z.Seen != zoneWalkNo) zoneSeenNow++;
        z.Seen = zoneWalkNo;
        if (AddonMinor >= ObjectGlowAddonMinor) ZoneGlowSee(z, (SceneBgObject*)g);
    }

    internal static uint ZoneGlowCode(byte r, byte g, byte b, byte a, byte intensity, byte power, out float bright)
    {
        bright = power / 255f;
        if (a < 128) return 255u - power;
        int most = Math.Max(r, Math.Max(g, b));
        bright = most * (intensity / 255f) * (power / 255f);
        if (!(bright > 1f / 256f)) { bright = 0f; return 0x800000u; }
        var e = (uint)Math.Clamp((int)MathF.Round(MathF.Log2(bright) * 8f) + 64, 1, 127);
        return 0x800000u | e << 16 | (uint)((b * 31 + most / 2) / most) << 11 | (uint)((g * 63 + most / 2) / most) << 5 | (uint)((r * 31 + most / 2) / most);
    }
    private void ZoneGlowSee(ZPart z, SceneBgObject* bo)
    {
        var own = bo->Color.A >= 128;
        var power = ((byte*)bo)[RtZoneGlowPowerAt];
        if (!own && z.Glow == 0u && z.Model == null) return;
        if (z.Model is { Emits: false } && !own) power = 255;
        var code = ZoneGlowCode(bo->Color.R, bo->Color.G, bo->Color.B, bo->Color.A, bo->ColorIntensity, power, out var v);
        var now = Environment.TickCount64;
        var was = z.GlowListed;
        var news = z.GlowNear == 0 || own != z.GlowOwn;
        z.GlowOwn = own;
        if (v > 0f)
        {
            z.GlowLit = now;
            if (was <= 0f || v > was * 1.4f) news = true;
            else if (v * 1.4f >= was) { z.GlowNear = now; z.GlowSince = 0f; }
            else
            {
                if (v > z.GlowSince) { z.GlowSince = v; z.GlowSinceCode = code; }
                if (now - z.GlowNear >= ZoneGlowDimMs) { news = true; v = z.GlowSince; code = z.GlowSinceCode; }
            }
        }
        else if (v == 0f && was > 0f && now - z.GlowLit >= 2000) news = true;
        if (!news) return;
        z.GlowListed = v; z.GlowNear = now; z.GlowSince = 0f;
        if (code == z.Glow) return;
        z.Glow = code;
        if (z.Counted) zoneGlowOwed = true;
    }

    private static string ZonePathOf(nint ptr)
    {
        try
        {
            var s = ((BgPartsLayoutInstance*)ptr)->GetPrimaryPath();
            var t = s.HasValue ? s.ToString() : "";
            return t.EndsWith(".mdl", StringComparison.OrdinalIgnoreCase) ? t : "";
        }
        catch { return ""; }
    }

    private static string ZoneScenePathOf(nint ptr)
    {
        try
        {
            var h = (ResourceHandle*)((SceneBgObject*)ptr)->ModelResourceHandle;
            var t = h != null ? h->FileName.ToString() : "";
            return t.EndsWith(".mdl", StringComparison.OrdinalIgnoreCase) ? t : "";
        }
        catch { return ""; }
    }

    public int ZoneSceneAll, ZoneSceneExtra, ZoneSceneHidden, ZoneSceneAnimated;
    public float ZoneSceneMs;
    private readonly Dictionary<nint, ulong> zoneSceneAnimated = new();
    private readonly Dictionary<nint, (ulong Key, long Walk)> zoneSceneNew = new();
    public const int ZoneSceneMost = 400_000;
    private readonly HashSet<nint> zoneLayoutGfx = new(), zoneSceneSeen = new();
    private readonly Stack<nint> zoneSceneStack = new();
    private bool zoneSceneWhole = true;
    private void ZoneSceneWalk()
    {
        int all = 0, extra = 0, hidden = 0, animated = 0;
        var t0 = Stopwatch.GetTimestamp();
        zoneSceneWhole = false;
        try
        {
            var world = SceneWorld.Instance();
            if (world == null) { zoneSceneWhole = true; return; }
            zoneSceneSeen.Clear(); zoneSceneStack.Clear();
            var root = (SceneObject*)world;
            if (root->ChildObject != null) zoneSceneStack.Push((nint)root->ChildObject);
            var visited = 0;
            while (zoneSceneStack.Count > 0)
            {
                var first = (SceneObject*)zoneSceneStack.Pop();
                var node = first;
                do
                {
                    if (++visited > ZoneSceneMost) return;
                    if (!zoneSceneSeen.Add((nint)node)) break;
                    var bgo = node->GetObjectType() == SceneObjectType.BgObject;
                    if (bgo) all++;
                    if (bgo && !zoneLayoutGfx.Contains((nint)node))
                    {
                        if (!((SceneDrawObject*)node)->IsVisible) hidden++;
                        else
                        {
                            Vector3 pos = node->Position;
                            if (float.IsFinite(pos.X + pos.Y + pos.Z))
                            {
                                var mh = (ulong)(nint)((SceneBgObject*)node)->ModelResourceHandle;
                                var key = ZoneSceneKey | (((ulong)node ^ (mh * 0x9E3779B97F4A7C15UL)) & 0xFFFFFFFFFFFFUL);
                                if (zoneSceneAnimated.TryGetValue((nint)node, out var ak) && ak == key) animated++;
                                else if ((zoneParts.TryGetValue((nint)node, out var had) && had.Key == key) ||
                                         (zoneSceneNew.Remove((nint)node, out var nw) && nw.Key == key && nw.Walk != zoneWalkNo))
                                { extra++; ZoneSee((nint)node, key, node, pos, true); }
                                else zoneSceneNew[(nint)node] = (key, zoneWalkNo);
                            }
                        }
                    }
                    if (node->ChildObject != null) zoneSceneStack.Push((nint)node->ChildObject);
                    node = node->NextSiblingObject;
                } while (node != null && node != first);
            }
            zoneSceneWhole = true;
        }
        catch { }
        finally
        {
            ZoneSceneAll = all; ZoneSceneExtra = extra; ZoneSceneHidden = hidden; ZoneSceneAnimated = animated;
            ZoneSceneMs = (float)Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
            zoneLayoutGfx.Clear(); zoneSceneSeen.Clear(); zoneSceneStack.Clear();
            if (zoneSceneNew.Count > 0)
                foreach (var (k, v) in zoneSceneNew) if (v.Walk != zoneWalkNo) zoneSceneNew.Remove(k);
        }
    }

    private void ZoneWalkEnd(Vector3 camera, int all, int noGraphics, int hidden)
    {
        var sw = Stopwatch.GetTimestamp();
        ZoneLayoutAll = all; ZoneNoGraphics = noGraphics; ZoneHidden = hidden;
        try
        {
            var lw = LayoutWorld.Instance();
            if (lw != null)
            {
                var r = lw->StreamingRadiusPerType[(int)InstanceType.BgPart];
                ZoneStreamRadius = float.IsFinite(r) ? r : -1f;
            }
        }
        catch { ZoneStreamRadius = -1f; }
        if (zoneParts.Count != zoneSeenNow)
        {
            zoneGone.Clear();
            foreach (var (k, z) in zoneParts) if (z.Seen != zoneWalkNo && (zoneSceneWhole || !z.Scene)) zoneGone.Add(k);
            foreach (var k in zoneGone)
            {
                var z = zoneParts[k];
                zoneParts.Remove(k);
                z.Gone = true;
                if (z.Counted) { ZoneWent++; zoneChangeNo++; }
            }
        }
        if (!zonePlatesTaken && terrainPlates.Count > 0)
        {
            zonePlatesTaken = true;
            for (var i = 0; i < terrainPlates.Count; i++)
            {
                var (path, x, zc) = terrainPlates[i];
                var z = new ZPart { Key = ZonePlateKey | (uint)i, Path = path, Pos = new Vector3(x, 0f, zc), Terrain = true };
                z.Dist = MathF.Max(0f, Vector2.Distance(new Vector2(x, zc), new Vector2(camera.X, camera.Z)) - terrainHalf * 1.42f);
                zonePlates.Add(z);
                zoneUnresolved.Add(z);
            }
        }
        foreach (var z in zonePathless)
        {
            if (z.Gone || z.Path!.Length == 0) continue;
            z.Dist = Vector3.Distance(z.Pos, camera);
            zoneUnresolved.Add(z);
        }
        zonePathless.Clear();
        ZoneResolve();
        ZoneRecount();
        ZoneAheadDrop(); zoneWalkedNo = zoneWalkNo;
        ZoneWalkMs = (float)Stopwatch.GetElapsedTime(sw).TotalMilliseconds;
    }

    private void ZoneResolve()
    {
        zoneReadNews = false; zoneResolvedAt = Environment.TickCount64;
        if (zoneUnresolved.Count > 0)
        {
            var g = gen;
            var left = 0;
            zoneAsk.Clear();
            for (var i = 0; i < zoneUnresolved.Count; i++)
            {
                var z = zoneUnresolved[i];
                if (z.Gone) continue;
                var path = z.Path!;
                if (models.TryGetValue(path, out var md))
                {
                    if (md == null || !((md.Meshes.Count > 0 && md.Radius > 0f) || (md.Seen.Count > 0 && md.AllRadius > 0f && AddonMinor >= (md.SeenDry ? SightAddonMinor : WaterAddonMinor))))
                    { z.None = true; ZoneNoModel++; continue; }
                    z.Model = md;
                    if (!z.Terrain && md.Lampish && md.Radius * ZoneMaxScale(z.Scale) <= LampFixtureMax) z.Fixture = true;
                    z.Counted = true;
                    z.PlacedNo = ++zoneChangeNo;
                    if (z.Fixture) z.FixNo = z.PlacedNo;
                    if (ZoneSeq != 0) ZoneCame++;
                    continue;
                }
                if (!z.Asked) { z.Asked = true; zoneAsk.Add(z); }
                zoneUnresolved[left++] = z;
            }
            zoneUnresolved.RemoveRange(left, zoneUnresolved.Count - left);
            if (zoneAsk.Count > 0)
            {
                zoneAsk.Sort((a, b) => a.Dist.CompareTo(b.Dist));
                foreach (var z in zoneAsk)
                    if (!queued.Contains(z.Path!)) { queued.Add(z.Path!); toRead.Enqueue((g, z.Path!)); }
                zoneAsk.Clear();
            }
        }
    }

    private void ZoneRecount()
    {
        int placed = 0, movers = 0, fixtures = 0, lacking = 0;
        zoneLackNearest = float.MaxValue;
        foreach (var z in zoneParts.Values) ZoneCount(z, ref placed, ref movers, ref fixtures, ref lacking);
        foreach (var z in zonePlates) ZoneCount(z, ref placed, ref movers, ref fixtures, ref lacking);
        ZoneParts = zoneParts.Count; ZonePlates = zonePlates.Count; ZonePlaced = placed; ZoneMovers = movers; ZoneFixtures = fixtures;
        ZoneWaiting = zoneUnresolved.Count; ZonePathless = zonePathless.Count;
        zoneNewModels = lacking;
        if (lacking == 0) zoneLackAt = 0; else if (zoneLackAt == 0) zoneLackAt = Environment.TickCount64;
    }

    private void ZoneCount(ZPart z, ref int placed, ref int movers, ref int fixtures, ref int lacking)
    {
        if (z.Model == null) return;
        placed++;
        if (z.Moving) movers++;
        if (z.Fixture) fixtures++;
        if (ZoneSeq != 0 && ZoneRangeOf(z) < 0)
        {
            lacking++;
            zoneLackNearest = MathF.Min(zoneLackNearest, Vector3.Distance(z.Pos, zoneCamera) - MathF.Max(z.Model.Radius, z.Model.AllRadius) * ZoneMaxScale(z.Scale));
        }
    }
    private Vector3 zoneCamera; private float zoneLackNearest = float.MaxValue;

    private int ZoneRangeOf(ZPart z)
    {
        if (ZoneSeq == 0 || z.Path == null) return -1;
        if (z.RangeSeq == ZoneSeq) return z.Range;
        z.RangeSeq = ZoneSeq;
        z.First = 0; z.Count = 0;
        if (zoneRanges.TryGetValue(z.Path, out var r) && r.Count != 0) { z.First = r.First; z.Count = r.Count; z.Range = 1; }
        else z.Range = z.PlacedNo <= zoneFileChangeNo || zoneRanges.ContainsKey(z.Path) ? 0 : -1;
        return z.Range;
    }
    private bool ZoneRange(ZPart z) => ZoneRangeOf(z) > 0;

    /// <summary>The scan sorted the lights near you.</summary>
    private void ZoneFixturesFrom(List<PartRec> scanParts, List<LightRec> scanLights)
    {
        foreach (var l in scanLights)
        {
            if (l.Kind == Kind.Glow) continue;
            ZoneFixtureMark(scanParts, l.Fix0);
            ZoneFixtureMark(scanParts, l.Fix1);
        }
    }
    private static bool MaybeBeside(PartRec p) => !p.Lampish && (p.Glows == null || p.Glows.Count == 0);
    internal const float HolderReach = 0.25f, HolderShare = 0.08f;
    private void ZoneFixtureMark(List<PartRec> scanParts, List<int> fix)
    {
        foreach (var pi in fix)
        {
            if (pi < 0 || pi >= scanParts.Count) continue;
            var ptr = scanParts[pi].Ptr;
            if (ptr == 0 || !zoneParts.TryGetValue(ptr, out var z) || z.Fixture) continue;
            if (MaybeBeside(scanParts[pi])) continue;
            z.Fixture = true;
            if (z.Counted) z.FixNo = ++zoneChangeNo;
        }
    }

    /// <summary>Switched off: what was gathered and published is let go (the add-on is sent no zone file).</summary>
    private void ZoneOffCheck() { if (!ZoneOn && (zoneHas || ZoneSeq != 0u)) ZoneForget(); }
    private bool ZoneBusy => ZoneOn && (ZoneSeq == 0u || ZoneWaiting + ZonePathless > 0 || zoneWriting != null);

    private void ZoneFirstFile(Vector3 camera)
    {
        if (!ZoneOn || ZoneSeq != 0u || !zoneHas || zoneWalkedNo != zoneWalkNo || zone == uint.MaxValue) return;
        var now = Environment.TickCount64;
        ZoneTakeWrite(now);
        if (ZoneSeq == 0u && zoneWriting == null && zoneFailedAt == 0 && ZonePlaced > 0 && !ZoneReads) ZoneWriteFile(camera, now);
    }
    private bool ZoneReads => ZoneWaiting + ZonePathless > (ZoneSeq == 0u ? ZonePlaced / 50 : 0);

    private void ZoneFrame(Vector3 camera)
    {
        var now = Environment.TickCount64;
        zoneCamera = camera;
        if (ZoneTraced != zoneTracedSeen) { zoneTracedSeen = ZoneTraced; zoneTracedAt = now; }
        ZoneTakeWrite(now);
        ZoneLampsFrame(now);
        if (!ZoneOn) { ZoneOffCheck(); return; }
        if (!zoneHas || zone == uint.MaxValue) return;
        if (zoneReadNews && zoneUnresolved.Count > 0 && now - zoneResolvedAt >= ZoneResolveMs) { ZoneResolve(); ZoneRecount(); }
        ZoneNextWrite(camera, now);
    }

    private void ZoneTakeWrite(long now)
    {
        if (zoneWriting != null && zoneWriting.IsCompleted)
        {
            var t = zoneWriting; zoneWriting = null;
            if (t.IsFaulted || t.IsCanceled)
            {
                ZoneError = "The zone's write failed: "
                            + (t.IsFaulted ? t.Exception?.GetBaseException().Message ?? "?" : "cancelled");
                zoneFailedAt = now; zoneListOwed = true;
            }
            else
            {
                var r = t.Result;
                if (r.Gen != gen || r.Zone != zone || r.Epoch != zoneEpoch || !ZoneOn) {   }
                else if (r.Error.Length > 0)
                {
                    ZoneError = (r.IsList ? "The zone's list" : "The zone's file") + " couldn't be written: " + r.Error;
                    zoneFailedAt = now;
                    if (r.IsList) zoneListOwed = true;
                }
                else if (r.IsList)
                {
                    if (r.BaseSeq == ZoneSeq)
                    {
                        ZoneListSeq = r.ListSeq; ZoneListSlot = r.Slot; ZoneListsOut++; ZoneListMs = r.Ms; ZoneError = "";
                        zoneListOutAt = now;
                        ZoneDynKeep(r.BaseSeq, r.ListSeq, r.DynKeys, r.Waves);
                        zoneListPubChangeNo = r.ChangeNo;
                    }
                }
                else
                {
                    ZoneSeq = r.Seq; ZoneSlot = r.Slot; ZoneInData = r.InData; ZoneListSeq = 0;
                    zoneRanges = r.Ranges ?? new Dictionary<string, (uint First, uint Count)>(StringComparer.OrdinalIgnoreCase);
                    zoneFileChangeNo = r.ChangeNo;
                    zoneForceFile = false;
                    ZoneFiles++; ZoneInFile = r.Parts; ZoneModelsInFile = r.Models; ZoneDynInFile = r.Dyn;
                    ZoneFixturesInFile = r.Fixtures;
                    ZoneFileBytes = r.Bytes; ZoneFileMs = r.Ms;
                    ZoneTexSlices = r.TexSlices; ZoneTexLooks = r.TexLooks;
                    ZoneTexMeshes = r.TexMeshes; ZoneTexDropped = r.TexDropped; ZoneTexNormals = r.TexNormals;
                    ZoneSeen = r.Seen; ZoneCastOnly = r.CastOnly; ZoneWater = r.Water;
                    ZoneError = "";
                    ZoneDynKeep(r.Seq, 0u, r.DynKeys, r.Waves);
                    ZoneFinesInFile = r.Fines;
                    zoneListedNo = r.ChangeNo; zoneListOwed = false;
                    foreach (var z in zoneParts.Values) if (z.Glow != 0u) { zoneListOwed = true; break; }
                    ZoneRecount();
                }
            }
        }
    }

    private void ZoneNextWrite(Vector3 camera, long now)
    {
        if (zoneWriting != null) return;
        if (zoneFailedAt != 0 && now - zoneFailedAt < ZoneRetryMs) return;
        if (ZoneListSeq != 0 && zoneForcedFor != ZoneListSeq && ZoneTraced == ZoneSeq && ZoneListTaken != ZoneListSeq &&
            now - Math.Max(zoneListOutAt, zoneTracedAt) >= ZoneListWaitMs)
        {
            zoneForcedFor = ZoneListSeq;
            if (!zoneForceFile) { zoneForceFile = true; ZoneForced++; }
        }
        var farMoved = ZoneMovers > ZoneDynMost && Vector3.DistanceSquared(camera, zoneListCam) > 20f * 20f;
        var farOnly = ZoneFiles >= 2 && zoneNewModels > 0 && zoneLackNearest > ZoneFarM && now - zoneLastFileAt < ZonePartialMs + ZoneFarMs;
        var what = ZoneDecide(now, ZoneSeq != 0, ZonePlaced, ZoneReads, zoneStartAt, zoneLastFileAt,
                              farOnly ? 0 : zoneNewModels, zoneLackAt, zoneForceFile, ZoneLists, zoneChangeNo != zoneListedNo, farMoved,
                              zoneListOwed || (zoneGlowOwed && now - zoneLastListAt >= ZoneGlowEveryMs),
                              zoneLastListAt);
        if (what == 1) ZoneWriteFile(camera, now);
        else if (what == 2) ZoneWriteList(camera, now);
    }

    /// <summary>What to write now (pure: the tests run it).</summary>
    internal static int ZoneDecide(long now, bool hasFile, int placed, bool reading, long startAt, long lastFileAt, int newModels, long lackAt,
                                   bool forceFile, bool lists, bool changed, bool farMoved, bool listOwed, long lastListAt)
    {
        if (placed <= 0) return 0;
        if (!hasFile) return !reading || now - startAt >= ZoneFirstMs ? 1 : 0;
        if (now - lastFileAt >= ZonePartialMs)
        {
            if (forceFile || (newModels > 0 && (!reading || now - lackAt >= ZoneLackMs))) return 1;
            if (!lists && changed && now - lastFileAt >= ZoneRewriteMs) return 1;
        }
        return lists && !forceFile && (changed || farMoved || listOwed) && now - lastListAt >= ZoneListEveryMs ? 2 : 0;
    }

    private void ZoneDynKeep(uint file, uint list, ulong[] keys, WaveRow[] waves)
    {
        var n = zoneDynSets.Length;
        for (var tries = 0; tries < n; tries++)
        {
            var i = zoneDynNext;
            zoneDynNext = (zoneDynNext + 1) % n;
            var e = zoneDynSets[i];
            var held = e.Keys != null && ((e.File == ZoneTraced && e.List == ZoneListTaken) || (e.File == ZoneSeq && e.List == 0u));
            if (held) continue;
            zoneDynSets[i] = (file, list, keys, waves);
            return;
        }
        zoneDynSets[zoneDynNext] = (file, list, keys, waves);
        zoneDynNext = (zoneDynNext + 1) % n;
    }

    private static ZSnap ZoneSnapOf(ZPart z) => new()
    {
        Path = z.Path!, Model = z.Model!, Ptr = z.Ptr, Key = z.Key, Pos = z.Pos, Scale = z.Scale, Rot = z.Rot,
        First = z.First, Count = z.Count, Terrain = z.Terrain, Fixture = z.Fixture, Glow = z.Glow,
    };
    private static void ZoneSnapReturn(ZSnap[] buf) => ArrayPool<ZSnap>.Shared.Return(buf, true);

    private int ZoneDynMost => AddonMinor >= MovesAddonMinor ? ZoneMovesMost : MaxDynamic;

    private ZSnap[] ZoneSnapshot(Vector3 camera, bool needRange, out int nStill, out int nMoving)
    {
        zonePicked.Clear();
        var pick = ++zonePickNo;
        if (WorldDynamic)
        {
            foreach (var z in zoneParts.Values)
            {
                if (!z.Moving || z.Model == null || z.Key == 0 || (needRange && !ZoneRange(z))) continue;
                z.Dist = Vector3.DistanceSquared(z.Pos, camera);
                zonePicked.Add(z);
            }
            zonePicked.Sort((a, b) => a.Dist != b.Dist ? a.Dist.CompareTo(b.Dist) : a.Key.CompareTo(b.Key));
            if (zonePicked.Count > MaxDynamic)
            {
                var kept = MaxDynamic;
                for (var i = MaxDynamic; i < zonePicked.Count && kept < ZoneDynMost; i++) if (!zonePicked[i].Fixture) zonePicked[kept++] = zonePicked[i];
                zonePicked.RemoveRange(kept, zonePicked.Count - kept);
            }
            foreach (var z in zonePicked) z.PickNo = pick;
        }
        var buf = ArrayPool<ZSnap>.Shared.Rent(Math.Max(zoneParts.Count + zonePlates.Count, 1));
        var n = 0;
        foreach (var z in zoneParts.Values)
            if (z.Model != null && z.PickNo != pick && (!needRange || ZoneRange(z))) buf[n++] = ZoneSnapOf(z);
        foreach (var z in zonePlates)
            if (z.Model != null && (!needRange || ZoneRange(z))) buf[n++] = ZoneSnapOf(z);
        nStill = n;
        foreach (var z in zonePicked) buf[n++] = ZoneSnapOf(z);
        nMoving = n - nStill;
        zonePicked.Clear();
        return buf;
    }

    private string ZoneDir(out bool inData)
    {
        var data = AddonReadsData ? LwData.Folder : "";
        inData = data.Length > 0;
        gameDir ??= GameDir();
        return inData ? Path.Combine(data, "lampbake") : Path.Combine(gameDir, "Lightwarden-lampbake");
    }

    /// <summary>The zone's file names its lamps' own fixtures as the bake's format does.</summary>
    internal static List<(LightRec L, float D)> ZoneFixtureLamp(List<int> fixtures)
    {
        var cands = new List<(LightRec L, float D)>();
        if (fixtures.Count == 0) return cands;
        var stand = new LightRec { Key = "zone:fixtures", Kind = Kind.NoLamp, Origins = 1, Range = 0.01f };
        stand.Fix0.AddRange(fixtures);
        cands.Add((stand, 0f));
        return cands;
    }

    private void ZoneWriteFile(Vector3 camera, long now)
    {
        var sw = Stopwatch.GetTimestamp();
        var buf = ZoneSnapshot(camera, false, out var nStill, out var nMoving);
        var n = nStill + nMoving;
        zoneLastFileAt = now;
        if (n == 0) { ZoneSnapReturn(buf); return; }
        var dyn = WorldDynamic && nMoving > 0;
        var tex = WorldTextures && AddonMinor >= TexAddonMinor;
        var version = !tex ? 4u : AddonMinor >= WaterAddonMinor ? 10u : AddonMinor >= SightAddonMinor ? 9u : AddonMinor >= FullAddonMinor ? 8u : AddonMinor >= FineAddonMinor ? 7u
                                : AddonMinor >= SwayAddonMinor ? 6u : 5u;
        var flat = GlowOn;
        var slot = ZoneSeq != 0 ? 1 - ZoneSlot : 1 - zoneFileSlotUsed;
        zoneFileSlotUsed = slot;
        var dir = ZoneDir(out var inData);
        gameDir ??= GameDir();
        var gameDirNow = Path.Combine(gameDir, "Lightwarden-lampbake");
        var file = slot == 0 ? "zone-A.bin" : "zone-B.bin";
        var seq = ZoneSeqBit | (++zoneFileNo & 0x7FFFFFFFu);
        if ((seq & 0x7FFFFFFFu) == 0u) seq = ZoneSeqBit | (++zoneFileNo & 0x7FFFFFFFu);
        var res = new ZoneWrite
        {
            Seq = seq, Slot = slot, InData = inData, Gen = gen, Epoch = zoneEpoch, Zone = zone, ChangeNo = zoneChangeNo,
        };
        var territory = zone;
        zoneListCam = camera;
        ZoneSnapMs = (float)Stopwatch.GetElapsedTime(sw).TotalMilliseconds;
        zoneWriting = Task.Run(() =>
        {
            var t0 = Stopwatch.GetTimestamp();
            try
            {
                var parts = new List<PartRec>(n);
                var partModels = new Dictionary<string, ModelData?>(StringComparer.OrdinalIgnoreCase);
                var fixtures = new List<int>();
                for (var i = 0; i < n; i++)
                {
                    var z = buf[i];
                    var p = new PartRec
                    {
                        Path = z.Path, Pos = z.Pos, Rot = z.Rot, Scale = z.Scale, Ptr = z.Ptr, Terrain = z.Terrain, LayoutKey = z.Key,
                        Moving = i >= nStill, LivePos = z.Pos, LiveRot = z.Rot, LiveScale = z.Scale,
                    };
                    var all = version >= 9u && z.Model.Seen.Count > 0;
                    p.Center = Vector3.Transform(all ? z.Model.AllCenter : z.Model.Center, World(p));
                    p.Radius = MathF.Max((all ? z.Model.AllRadius : z.Model.Radius) * ZoneMaxScale(z.Scale), 0.01f);
                    if (!float.IsFinite(p.Center.X + p.Center.Y + p.Center.Z + p.Radius)) continue;
                    if (i < nStill && z.Fixture) fixtures.Add(parts.Count);
                    parts.Add(p);
                    partModels[z.Path] = z.Model;
                }
                var bake = Build(parts, partModels, ZoneFixtureLamp(fixtures), true, camera, 1e9f, dyn ? ZoneMovesMost : 0, tex, flat,
                                 ZoneMasksMost, version >= 9u, version >= 10u);
                res.Seen = bake.MeshKind.Count(k => (k & 12u) == 8u); res.CastOnly = bake.MeshKind.Count(k => (k & 12u) == 4u);
                res.Water = bake.MeshKind.Count(k => (k & 12u) == 12u);
                res.Ranges = bake.ModelFirst;
                res.Parts = bake.Instances.Count + bake.Dynamics.Count; res.Models = bake.ModelFirst?.Count ?? 0;
                res.Dyn = bake.Dynamics.Count; res.Fixtures = bake.Excl.Count;
                res.TexSlices = bake.Slices.Count; res.TexLooks = bake.Looks.Count;
                res.TexDropped = bake.TexDropped; res.TexNormals = bake.TexNormals;
                foreach (var lk in bake.MeshTex) if (lk != NoLook) res.TexMeshes++;
                res.DynKeys = new ulong[bake.Dynamics.Count];
                for (var i = 0; i < res.DynKeys.Length; i++) res.DynKeys[i] = bake.Dynamics[i].Key;
                res.Waves = WavesOfFile(bake, parts, partModels); res.Fines = bake.Fines.Count;
                if (res.Parts == 0) res.Error = "none of the zone's parts has a shape";
                else
                {
                    var path = Path.Combine(dir, file);
                    var e = Write(path, bake, territory, seq, version);
                    if (e.Length > 0 && inData)
                    {
                        path = Path.Combine(gameDirNow, file);
                        var e2 = Write(path, bake, territory, seq, version);
                        if (e2.Length == 0) { res.InData = false; e = ""; } else e = e + " (and next to the game: " + e2 + ")";
                    }
                    res.Error = e;
                    if (e.Length == 0) { try { res.Bytes = new FileInfo(path).Length; } catch { res.Bytes = 0; } }
                }
            }
            catch (Exception ex) { res.Error = ex.Message.Length > 0 ? ex.Message : ex.GetType().Name; }
            finally { ZoneSnapReturn(buf); }
            res.Ms = (float)Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
            return res;
        });
    }

    private void ZoneWriteList(Vector3 camera, long now)
    {
        var sw = Stopwatch.GetTimestamp();
        var buf = ZoneSnapshot(camera, true, out var nStill, out var nMoving);
        var n = nStill + nMoving;
        zoneLastListAt = now;
        if (ZoneRoom != 0u && (uint)n > ZoneRoom && ZoneTraced == ZoneSeq)
        {
            ZoneSnapReturn(buf);
            if (!zoneForceFile) { zoneForceFile = true; ZoneForced++; }
            return;
        }
        zoneListedNo = zoneChangeNo; zoneListCam = camera; zoneListOwed = false;
        zoneGlowOwed = false; ZoneGlowing = ZoneGlowOff = 0;
        for (var i = 0; i < n; i++) if (buf[i].Glow is 0x800000u or 255u) ZoneGlowOff++; else if (buf[i].Glow != 0u) ZoneGlowing++;
        if (n == 0) { ZoneSnapReturn(buf); return; }
        var listSeq = ++zoneListNo;
        if (listSeq == 0u) listSeq = ++zoneListNo;
        var keys = new ulong[nMoving];
        for (var i = 0; i < nMoving; i++) keys[i] = buf[nStill + i].Key;
        var slot = ZoneListSeq != 0 ? 1 - ZoneListSlot : 1 - zoneListSlotUsed;
        zoneListSlotUsed = slot;
        gameDir ??= GameDir();
        var dir = ZoneInData && LwData.Folder.Length > 0 ? Path.Combine(LwData.Folder, "lampbake")
                                                         : Path.Combine(gameDir, "Lightwarden-lampbake");
        var path = Path.Combine(dir, slot == 0 ? "zlist-A.bin" : "zlist-B.bin");
        var res = new ZoneWrite
        {
            IsList = true, ListSeq = listSeq, BaseSeq = ZoneSeq, Slot = slot, Gen = gen, Epoch = zoneEpoch, Zone = zone,
            ChangeNo = zoneChangeNo,
            DynKeys = keys, Parts = n, Dyn = nMoving,
        };
        uint territory = zone, baseSeq = ZoneSeq;
        ZoneSnapMs = (float)Stopwatch.GetElapsedTime(sw).TotalMilliseconds;
        zoneWriting = Task.Run(() =>
        {
            var t0 = Stopwatch.GetTimestamp();
            var len = ZoneListHead + ZoneListRec * n;
            byte[]? bytes = null;
            try
            {
                res.Waves = WavesOfList(buf, nStill);
                bytes = ArrayPool<byte>.Shared.Rent(len);
                ZoneListBytes(bytes.AsSpan(0, len), territory, baseSeq, listSeq, buf, nStill, nMoving);
                Directory.CreateDirectory(dir);
                var tmp = path + ".tmp";
                using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16))
                    fs.Write(bytes, 0, len);
                File.Move(tmp, path, true);
            }
            catch (Exception ex) { res.Error = ex.Message.Length > 0 ? ex.Message : ex.GetType().Name; }
            finally
            {
                if (bytes != null) ArrayPool<byte>.Shared.Return(bytes);
                ZoneSnapReturn(buf);
            }
            res.Ms = (float)Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
            return res;
        });
    }

    internal const int ZoneListHead = 32, ZoneListRec = 72;
    /// <summary>A list's bytes into span (ZoneListHead + ZoneListRec a part).</summary>
    private static void ZoneListBytes(Span<byte> span, uint territory, uint baseSeq, uint listSeq, ZSnap[] parts, int nStill,
                                      int nMoving)
    {
        span.Clear();
        var n = nStill + nMoving;
        for (var i = 0; i < n; i++)
        {
            ref readonly var z = ref parts[i];
            ZoneListPut(span.Slice(ZoneListHead + i * ZoneListRec, ZoneListRec), z.First, z.Count, i < nStill && z.Fixture, z.Key,
                        z.Pos, z.Rot, z.Scale, z.Glow);
        }
        ZoneListHeadPut(span, territory, baseSeq, listSeq, (uint)n, (uint)nMoving);
    }
    internal static void ZoneListPut(Span<byte> s, uint first, uint count, bool fixture, ulong key, Vector3 pos, Quaternion rot,
                                     Vector3 scale, uint glow = 0u)
    {
        BitConverter.TryWriteBytes(s, first); BitConverter.TryWriteBytes(s[4..], count);
        BitConverter.TryWriteBytes(s[8..], fixture ? 1u : 0u); BitConverter.TryWriteBytes(s[12..], glow);
        BitConverter.TryWriteBytes(s[16..], key);
        var m = Matrix4x4.CreateScale(scale) * Matrix4x4.CreateFromQuaternion(rot) * Matrix4x4.CreateTranslation(pos);
        var f = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, float>(s.Slice(24, 48));
        f[0] = m.M11; f[1] = m.M21; f[2] = m.M31; f[3] = m.M41;
        f[4] = m.M12; f[5] = m.M22; f[6] = m.M32; f[7] = m.M42;
        f[8] = m.M13; f[9] = m.M23; f[10] = m.M33; f[11] = m.M43;
    }
    /// <summary>The list's header, once its records are in (its check is over them).</summary>
    internal static void ZoneListHeadPut(Span<byte> span, uint territory, uint baseSeq, uint listSeq, uint count, uint moving)
    {
        "LWZLIST1"u8.CopyTo(span);
        BitConverter.TryWriteBytes(span[8..], territory); BitConverter.TryWriteBytes(span[12..], baseSeq);
        BitConverter.TryWriteBytes(span[16..], listSeq); BitConverter.TryWriteBytes(span[20..], count);
        BitConverter.TryWriteBytes(span[24..], moving);
        BitConverter.TryWriteBytes(span[28..], ZoneListCheck(span[ZoneListHead..(ZoneListHead + ZoneListRec * (int)count)]));
    }

    /// <summary>FNV-1a over a list's records (rt_zone.hpp's check_of).</summary>
    internal static uint ZoneListCheck(ReadOnlySpan<byte> records)
    {
        var h = 2166136261u;
        foreach (var b in records) { h ^= b; h *= 16777619u; }
        return h;
    }

    /// <summary>Framework thread, every frame.</summary>
    public int ZoneDynamicPoses(Span<float> rows, out ulong valid, out uint fileSeq, out uint listSeq)
    {
        valid = 0UL; fileSeq = ZoneTraced; listSeq = ZoneListTaken;
        if (fileSeq == 0u || Between) return 0;
        ulong[]? keys = null;
        foreach (var s in zoneDynSets)
            if (s.Keys != null && s.File == fileSeq && s.List == listSeq) { keys = s.Keys; break; }
        if (keys == null) return 0;
        var n = Math.Min(keys.Length, Math.Min(MaxDynamic, rows.Length / 12));
        if (n == 0) return 0;
        var world = LayoutWorld.Instance();
        var layout = world == null ? null : world->ActiveLayout;
        if (layout == null) return n;
        var type = InstanceType.BgPart;
        if (!layout->InstancesByType.TryGetValuePointer(in type, out var bb) || bb == null || bb->Value == null) return n;
        for (var i = 0; i < n; i++)
        {
            var k = keys[i];
            if (!bb->Value->TryGetValuePointer(in k, out var ip) || ip == null || ip->Value == null) continue;
            var inst = (BgPartsLayoutInstance*)ip->Value;
            if (inst->GraphicsObject == null) continue;
            var g = (SceneObject*)inst->GraphicsObject;
            Vector3 pos = g->Position;
            Quaternion rot = ZoneRot(g->Rotation);
            Vector3 scale = g->Scale;
            if (!float.IsFinite(pos.X + pos.Y + pos.Z + rot.X + rot.Y + rot.Z + rot.W + scale.X + scale.Y + scale.Z)) continue;
            var m = Matrix4x4.CreateScale(scale) * Matrix4x4.CreateFromQuaternion(rot) * Matrix4x4.CreateTranslation(pos);
            var r = rows.Slice(i * 12, 12);
            r[0] = m.M11; r[1] = m.M21; r[2] = m.M31; r[3] = m.M41;
            r[4] = m.M12; r[5] = m.M22; r[6] = m.M32; r[7] = m.M42;
            r[8] = m.M13; r[9] = m.M23; r[10] = m.M33; r[11] = m.M43;
            valid |= 1UL << i;
        }
        return n;
    }

    private readonly List<ZPart> zoneMoving = new();
    private long zoneMovingWalk = -1, zoneMovingChange = -1;
    [System.Runtime.InteropServices.DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern int ReadProcessMemory(nint process, nint from, void* to, nuint bytes, nuint* read);
    /// <summary>Framework thread, every frame.</summary>
    public int ZoneMovingPoses(Span<byte> to)
    {
        if (!ZoneOn || !zoneHas || Between || !WorldDynamic) return 0;
        if (zoneMovingWalk != zoneWalkedNo || zoneMovingChange != zoneChangeNo)
        {
            zoneMovingWalk = zoneWalkedNo; zoneMovingChange = zoneChangeNo;
            zoneMoving.Clear();
            foreach (var z in zoneParts.Values) if (z.Moving && z.Model != null && z.Key != 0) zoneMoving.Add(z);
            if (zoneMoving.Count > ZoneMovesMost)
            {
                foreach (var z in zoneMoving) z.Dist = Vector3.DistanceSquared(z.Pos, zoneListCam);
                zoneMoving.Sort((a, b) => a.Dist.CompareTo(b.Dist));
            }
        }
        var world = LayoutWorld.Instance();
        var layout = world == null ? null : world->ActiveLayout;
        if (layout == null) return 0;
        var type = InstanceType.BgPart;
        var placed = layout->InstancesByType.TryGetValuePointer(in type, out var bb) && bb != null && bb->Value != null;
        var n = 0;
        var room = Math.Min(ZoneMovesMost, to.Length / 56);
        var copy = stackalloc byte[sizeof(SceneBgObject)];
        foreach (var z in zoneMoving)
        {
            if (n >= room) break;
            if (z.Gone) continue;
            SceneObject* g;
            if (z.Scene)
            {
                nuint got = 0;
                if (ReadProcessMemory(-1, z.Ptr, copy, (nuint)sizeof(SceneBgObject), &got) == 0 || got != (nuint)sizeof(SceneBgObject)) continue;
                g = (SceneObject*)copy;
                if (*(nint*)g != z.Vt || (nint)((SceneBgObject*)g)->ModelResourceHandle != z.Mh) continue;
            }
            else
            {
                var k = z.Key;
                if (!placed || !bb->Value->TryGetValuePointer(in k, out var ip) || ip == null || ip->Value == null) continue;
                g = (SceneObject*)((BgPartsLayoutInstance*)ip->Value)->GraphicsObject;
                if (g == null) continue;
            }
            Vector3 pos = g->Position;
            Quaternion rot = ZoneRot(g->Rotation);
            Vector3 scale = g->Scale;
            if (!float.IsFinite(pos.X + pos.Y + pos.Z + rot.X + rot.Y + rot.Z + rot.W + scale.X + scale.Y + scale.Z)) continue;
            var m = Matrix4x4.CreateScale(scale) * Matrix4x4.CreateFromQuaternion(rot) * Matrix4x4.CreateTranslation(pos);
            var e = to.Slice(n * 56, 56);
            BitConverter.TryWriteBytes(e, z.Key);
            var r = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, float>(e.Slice(8, 48));
            r[0] = m.M11; r[1] = m.M21; r[2] = m.M31; r[3] = m.M41;
            r[4] = m.M12; r[5] = m.M22; r[6] = m.M32; r[7] = m.M42;
            r[8] = m.M13; r[9] = m.M23; r[10] = m.M33; r[11] = m.M43;
            n++;
        }
        return n;
    }

    /// <summary>The whole zone's lines for the tab and the capture.</summary>
    public string ZoneLine()
    {
        var c = CultureInfo.InvariantCulture;
        if (!ZoneOn) return "The whole zone: off (the world is the 150 m round you).";
        var s = string.Format(c, "The whole zone: {0:N0} part(s) the game has loaded and shows, {1:N0} plate(s) of ground; "
            + "{2:N0} placed with their model read ({3:N0} still waiting for theirs, {4:N0} for their model's name; {5:N0} "
            + "without a shape). "
            + "{6:N0} move, {7:N0} are a lamp's own fixture.",
            ZoneParts, ZonePlates, ZonePlaced, ZoneWaiting, ZonePathless, ZoneNoModel, ZoneMovers, ZoneFixtures);
        s += string.Format(c, " The scene draws {0:N0} placed model(s); {1:N0} of them not in the layout's list, taken too "
            + "({2:N0} more hidden, {3:N0} left out as animated; {4:0.0} ms a walk).", ZoneSceneAll, ZoneSceneExtra, ZoneSceneHidden,
            ZoneSceneAnimated, ZoneSceneMs);
        if (ZoneSeq == 0) s += " No file yet.";
        else
        {
            s += string.Format(c, " File {0}: {1:N0} part(s), {2:N0} model(s), {3:N0} moving, {4:N0} fixture(s), {5:0.0} MB, "
                + "built and written in {6:0} ms ({7} file(s) this visit, {8} because a list couldn't be taken).",
                ZoneSeq & 0x7FFFFFFFu, ZoneInFile, ZoneModelsInFile, ZoneDynInFile, ZoneFixturesInFile, ZoneFileBytes / 1048576.0,
                ZoneFileMs, ZoneFiles, ZoneForced);
            if (ZoneSeen + ZoneCastOnly > 0) s += string.Format(c, " {0:N0} mesh(es) only seen (glass, signs), {1:N0} that only cast.", ZoneSeen, ZoneCastOnly);
            if (ZoneWater > 0) s += string.Format(c, " {0:N0} of water (its colours by {1}).", ZoneWater, WaterBy == 1 ? "its shaders' own table" : "their names");
            if (ZoneGlowing + ZoneGlowOff > 0) s += string.Format(c, " Glow set by the game: {0:N0} part(s) lit, {1:N0} out.", ZoneGlowing, ZoneGlowOff);
            if (zoneNewModels > 0) s += string.Format(c, " {0:N0} part(s) wait for the next file (their model isn't in this one).",
                                                      zoneNewModels);
            s += ZoneLists
                ? string.Format(c, " Lists: {0} written, the newest {1} ({2:0.0} ms).", ZoneListsOut, ZoneListSeq, ZoneListMs)
                : " Lists off: every change writes the file again.";
        }
        s += string.Format(c, " The add-on traces file {0}, list {1}.", ZoneTraced & 0x7FFFFFFFu, ZoneListTaken);
        s += string.Format(c, " Since the first file {0:N0} part(s) came and {1:N0} went.", ZoneCame, ZoneWent);
        s += string.Format(c, " The game's layout: {0:N0} placed part(s), {1:N0} with nothing to draw (not loaded), {2:N0} hidden; "
            + "it loads them within {3} of you.", ZoneLayoutAll, ZoneNoGraphics, ZoneHidden,
            ZoneStreamRadius < 0f ? "an unknown distance" : string.Format(c, "{0:0} m", ZoneStreamRadius));
        s += string.Format(c, " On the game's own thread: the walk's part {0:0.00} ms (once a second), the last copy for a file "
            + "or list {1:0.00} ms.", ZoneWalkMs, ZoneSnapMs);
        s += ZoneAheadLine();
        if (ZoneError.Length > 0) s += " " + ZoneError;
        return s;
    }

    public bool ZoneLampsOn { get; set; }
    /// <summary>What the add-on says each frame.</summary>
    public uint ZoneLampsUsed, ZoneLampsUsedCount, ZoneLampsFound;
    public uint ZoneLampSeq { get; private set; }
    public int ZoneLampSlot { get; private set; }
    public int ZoneLampCount, ZoneLampClosed, ZoneLampLights, ZoneLampNewFix, ZoneLampTables, ZoneLampSeen, ZoneLampWaiting;
    public int ZoneLampMoving;
    public float ZoneLampMs;
    public string ZoneLampError = "";
    public const long ZoneLampsEveryMs = 3000, ZoneLampsPartsMs = 6000, ZoneLampsHoldMs = 20000;
    public const float ZoneLampReady = 16f;

    internal struct ZLight { public Vector3 Pos; public float Range; public string Key; public int Override; }
    internal struct ZUnread { public Vector3 P; public float R; }
    private readonly List<ZLight> zoneLights = new();
    private readonly Dictionary<nint, (Vector3 Pos, uint Shape, string Key, Vector3 At)> zoneLightLast = new();
    private readonly HashSet<nint> zoneLightMoving = new();
    private bool zoneLightsSeen;
    private long zoneLightsSig, zoneLightsSigNow;
    private long zoneLampsSig, zoneLampsChangeNo = -1;
    private long zoneLampsAt;
    private long zoneListPubChangeNo;
    private uint zoneLampNo;
    private int zoneLampSlotUsed = 1;
    private Task<ZoneLampWrite>? zoneLampWriting;
    private (uint Seq, int Slot, long Need, long At)? zoneLampHeld;

    private sealed class ZoneLampWrite
    {
        public string Error = ""; public uint Seq; public int Slot, Gen, Epoch; public uint Zone; public long ChangeNo;
        public int Count, Closed, Lights, Waiting; public float Ms;
        public readonly List<(nint Ptr, ulong Key)> Fixtures = new();
    }

    private void ZoneLampsForget()
    {
        ZoneLampSeq = 0; ZoneLampSlot = 0; zoneLampHeld = null;
        zoneLights.Clear(); zoneLightsSeen = false; zoneLightsSig = zoneLightsSigNow = 0;
        zoneLightLast.Clear(); zoneLightMoving.Clear();
        zoneLampsSig = 0; zoneLampsChangeNo = -1; zoneLampsAt = 0;
        ZoneLampCount = ZoneLampClosed = ZoneLampLights = ZoneLampNewFix = ZoneLampTables = ZoneLampSeen = ZoneLampWaiting = 0;
        ZoneLampMoving = 0;
        ZoneLampMs = 0f; ZoneLampError = "";
    }

    /// <summary>Scan's loop over the layout's lights, before its own lights are picked.</summary>
    private void ZoneLightsBegin() { zoneLights.Clear(); zoneLightsSigNow = 0; }
    /// <summary>... a point or spot light the bake could take (its reach within the bake's limit), wherever it is.</summary>
    private void ZoneLightSee(nint ptr, Vector3 pos, Vector3 game, float range, uint shape, Func<string, int> overrideOf)
    {
        if (zoneLightMoving.Contains(ptr)) return;
        string key;
        if (zoneLightLast.TryGetValue(ptr, out var was))
        {
            if (Vector3.DistanceSquared(was.Pos, game) > 0.02f * 0.02f)
            {
                zoneLightMoving.Add(ptr); zoneLightLast.Remove(ptr); ZoneLampMoving = zoneLightMoving.Count;
                return;
            }
            var same = was.Shape == shape && Vector3.DistanceSquared(was.At, pos) <= 0.02f * 0.02f;
            key = same ? was.Key : ZoneLightKey(shape, pos);
            if (!same) zoneLightLast[ptr] = (was.Pos, shape, key, pos);
        }
        else { key = ZoneLightKey(shape, pos); zoneLightLast[ptr] = (game, shape, key, pos); }
        var over = overrideOf(game == pos ? key : ZoneLightKey(shape, game));
        zoneLights.Add(new ZLight { Pos = pos, Range = range, Key = key, Override = over });
        zoneLightsSigNow += (long)HashCode.Combine(key, (int)MathF.Round(range * 10f), over) * 2654435761L;
    }
    private static string ZoneLightKey(uint shape, Vector3 pos) =>
        string.Format(CultureInfo.InvariantCulture, "{0}:{1:0.0},{2:0.0},{3:0.0}", shape, pos.X, pos.Y, pos.Z);
    /// <summary>... the walk ends.</summary>
    private void ZoneLightsEnd()
    {
        zoneLightsSig = zoneLightsSigNow ^ zoneLights.Count; zoneLightsSeen = true; ZoneLampSeen = zoneLights.Count;
    }

    private void ZoneLampsFrame(long now)
    {
        if (zoneLampWriting != null && zoneLampWriting.IsCompleted)
        {
            var t = zoneLampWriting; zoneLampWriting = null;
            var current = !t.IsFaulted && !t.IsCanceled && t.Result is var r0 && r0.Gen == gen && r0.Zone == zone &&
                          r0.Epoch == zoneEpoch && ZoneOn && ZoneLampsOn;
            if (t.IsFaulted || t.IsCanceled || (current && t.Result.Error.Length > 0))
            {
                ZoneLampError = t.IsFaulted || t.IsCanceled
                    ? "The zone's lamp table failed: " + (t.IsFaulted ? t.Exception?.GetBaseException().Message ?? "?" : "cancelled")
                    : "The zone's lamp table couldn't be written: " + t.Result.Error;
                zoneLampsSig = 0; zoneLampsChangeNo = -1;
            }
            else if (current)
            {
                var r = t.Result;
                ZoneLampError = ""; ZoneLampCount = r.Count; ZoneLampClosed = r.Closed; ZoneLampLights = r.Lights;
                ZoneLampWaiting = r.Waiting; ZoneLampMs = r.Ms; ZoneLampTables++;
                var marked = 0;
                var need = 0L;
                foreach (var (ptr, key) in r.Fixtures)
                {
                    if (ptr == 0 || !zoneParts.TryGetValue(ptr, out var z) || z.Key != key) continue;
                    if (!z.Fixture)
                    {
                        z.Fixture = true;
                        if (z.Counted) { z.FixNo = ++zoneChangeNo; marked++; }
                    }
                    if (z.Counted) need = Math.Max(need, z.FixNo);
                }
                ZoneLampNewFix = marked;
                if (marked > 0 && zoneLampsChangeNo == r.ChangeNo && zoneChangeNo - marked == r.ChangeNo)
                    zoneLampsChangeNo = zoneChangeNo;
                if (ZoneLampsTaken(need)) { ZoneLampSeq = r.Seq; ZoneLampSlot = r.Slot; zoneLampHeld = null; }
                else zoneLampHeld = (r.Seq, r.Slot, need, now);
            }
        }
        if (!ZoneOn || !ZoneLampsOn) { if (ZoneLampSeq != 0 || zoneLampHeld != null || zoneLightsSeen) ZoneLampsForget(); return; }
        if (zoneLampHeld is { } h)
        {
            if (!ZoneLampsTaken(h.Need) && now - h.At < ZoneLampsHoldMs) return;
            ZoneLampSeq = h.Seq; ZoneLampSlot = h.Slot; zoneLampHeld = null;
        }
        if (zoneLampWriting != null || ZoneSeq == 0 || zone == uint.MaxValue || !zoneLightsSeen) return;
        var sig = zoneLightsSig ^ ((long)HashCode.Combine(MaxRange, NoLampToo, BetweenToo) << 17);
        if (sig == zoneLampsSig && zoneChangeNo == zoneLampsChangeNo) return;
        if (zoneLampsAt != 0 && now - zoneLampsAt < (sig != zoneLampsSig ? ZoneLampsEveryMs : ZoneLampsPartsMs)) return;
        zoneLampsSig = sig; zoneLampsChangeNo = zoneChangeNo; zoneLampsAt = now;
        ZoneLampsStart();
    }

    /// <summary>Whether the world the add-on traces has every change up to need (0: none needed).</summary>
    private bool ZoneLampsTaken(long need)
    {
        if (need <= 0) return true;
        if (ZoneSeq == 0 || ZoneTraced != ZoneSeq) return false;
        var has = ZoneListSeq != 0 && ZoneListTaken == ZoneListSeq ? zoneListPubChangeNo : zoneFileChangeNo;
        return has >= need;
    }

    private void ZoneLampsStart()
    {
        var buf = ArrayPool<ZSnap>.Shared.Rent(Math.Max(zoneParts.Count + zonePlates.Count, 1));
        var n = 0;
        foreach (var z in zoneParts.Values) if (z.Model != null && !z.Moving) buf[n++] = ZoneSnapOf(z);
        foreach (var z in zonePlates) if (z.Model != null) buf[n++] = ZoneSnapOf(z);
        var lights = zoneLights.ToArray();
        var unread = new List<ZUnread>(zoneUnresolved.Count + zonePathless.Count);
        foreach (var z in zoneUnresolved)
            if (!z.Gone) unread.Add(new ZUnread { P = z.Pos, R = z.Terrain ? terrainHalf * 1.42f : 0f });
        foreach (var z in zonePathless) if (!z.Gone) unread.Add(new ZUnread { P = z.Pos });
        var unreadArr = unread.ToArray();
        var slot = ZoneLampSeq != 0 ? 1 - ZoneLampSlot : 1 - zoneLampSlotUsed;
        zoneLampSlotUsed = slot;
        gameDir ??= GameDir();
        var dir = ZoneInData && LwData.Folder.Length > 0 ? Path.Combine(LwData.Folder, "lampbake")
                                                         : Path.Combine(gameDir, "Lightwarden-lampbake");
        var path = Path.Combine(dir, slot == 0 ? "zlamps-A.bin" : "zlamps-B.bin");
        var seq = ++zoneLampNo;
        if (seq == 0u) seq = ++zoneLampNo;
        var res = new ZoneLampWrite
        {
            Seq = seq, Slot = slot, Gen = gen, Epoch = zoneEpoch, Zone = zone, Lights = lights.Length, ChangeNo = zoneChangeNo,
        };
        uint territory = zone;
        bool noLamp = NoLampToo, between = BetweenToo;
        zoneLampWriting = Task.Run(() =>
        {
            var t0 = Stopwatch.GetTimestamp();
            try
            {
                var recs = ZoneLampsMake(buf, n, lights, unreadArr, noLamp, between, res.Fixtures, out var closed, out var waiting);
                res.Count = recs.Count; res.Closed = closed; res.Waiting = waiting;
                var bytes = ZoneLampsBytes(territory, seq, (uint)closed, recs);
                Directory.CreateDirectory(dir);
                var tmp = path + ".tmp";
                File.WriteAllBytes(tmp, bytes);
                File.Move(tmp, path, true);
            }
            catch (Exception ex) { res.Error = ex.Message.Length > 0 ? ex.Message : ex.GetType().Name; }
            finally { ZoneSnapReturn(buf); }
            res.Ms = (float)Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
            return res;
        });
    }

    internal struct ZLampRec
    {
        public Vector3 Pos, O0, O1; public float Range, Clear, Fix0, Fix1; public int Origins; public Kind Kind;
    }

    /// <summary>(pure but for its inputs: the tests run it) Every light sorted as the bake sorts the lights near you, among the parts (still ones and plates, n of buf).</summary>
    internal static List<ZLampRec> ZoneLampsMake(ZSnap[] buf, int n, ZLight[] lights, ZUnread[] unread, bool noLampToo,
                                                  bool betweenToo, List<(nint Ptr, ulong Key)> fixtures, out int closed,
                                                  out int waiting)
    {
        closed = 0; waiting = 0;
        var ugrid = new Dictionary<(int, int), List<Vector3>>();
        var uplates = new List<ZUnread>();
        foreach (var u in unread)
        {
            if (u.R > 0f) { uplates.Add(u); continue; }
            var c = Cell(u.P);
            if (!ugrid.TryGetValue(c, out var ul)) ugrid[c] = ul = new List<Vector3>();
            ul.Add(u.P);
        }
        bool Unread(Vector3 p)
        {
            var c = Cell(p);
            for (var cx = c.Item1 - 1; cx <= c.Item1 + 1; cx++)
                for (var cz = c.Item2 - 1; cz <= c.Item2 + 1; cz++)
                    if (ugrid.TryGetValue((cx, cz), out var ul))
                        foreach (var q in ul) if (Vector3.DistanceSquared(q, p) < ZoneLampReady * ZoneLampReady) return true;
            foreach (var u in uplates)
                if (Vector2.Distance(new Vector2(u.P.X, u.P.Z), new Vector2(p.X, p.Z)) < u.R + LampSearch) return true;
            return false;
        }
        var bounds = new Dictionary<MeshData, (Vector3 Lo, Vector3 Hi)>(ReferenceEqualityComparer.Instance);
        var parts = new List<PartRec>(n);
        var mats = new List<Matrix4x4>(n);
        var models = new List<ModelData>(n);
        for (var i = 0; i < n; i++)
        {
            var z = buf[i];
            var p = new PartRec { Path = z.Path, Pos = z.Pos, Rot = z.Rot, Scale = z.Scale, Ptr = z.Ptr, Terrain = z.Terrain,
                                  LayoutKey = z.Key, Lampish = z.Model.Lampish };
            var M = World(p);
            p.Center = Vector3.Transform(z.Model.Center, M);
            p.Radius = MathF.Max(z.Model.Radius * ZoneMaxScale(z.Scale), 0.01f);
            if (!float.IsFinite(p.Center.X + p.Center.Y + p.Center.Z + p.Radius)) continue;
            p.Glows = PlaceGlows(z.Model, M);
            parts.Add(p); mats.Add(M); models.Add(z.Model);
        }
        var grid = new Dictionary<(int, int), List<int>>();
        var big = new List<int>();
        for (var i = 0; i < parts.Count; i++)
        {
            if (parts[i].Radius > GridCell) { big.Add(i); continue; }
            var c = Cell(parts[i].Center);
            if (!grid.TryGetValue(c, out var list)) grid[c] = list = new List<int>();
            list.Add(i);
        }
        var recs = new List<ZLampRec>(lights.Length);
        var mine = new List<int>();
        var near = new List<int>();
        var excl = new HashSet<int>();
        foreach (var zl in lights)
        {
            if (Unread(zl.Pos)) { waiting++; continue; }
            mine.Clear();
            var lc = Cell(zl.Pos);
            for (var cx = lc.Item1 - 1; cx <= lc.Item1 + 1; cx++)
                for (var cz = lc.Item2 - 1; cz <= lc.Item2 + 1; cz++)
                    if (grid.TryGetValue((cx, cz), out var list)) mine.AddRange(list);
            var l = new LightRec { Key = zl.Key, Pos = zl.Pos, Range = zl.Range, Override = zl.Override };
            Classify(parts, l, mine);
            var byKind = l.Kind switch
            {
                Kind.AtLamp or Kind.BesideLamp => true,
                Kind.Between => betweenToo,
                Kind.NoLamp => noLampToo,
                _ => false,
            };
            if (l.Override == 2 || !(l.Override == 1 || byKind)) continue;
            if (l.Override == 1 && !byKind) { l.Kind = Kind.NoLamp; l.Origins = 1; l.O0 = l.Pos; l.Fix0.Clear(); l.Clear = 0.15f; }
            if (l.Kind == Kind.AtLamp)
                l.Fix0.RemoveAll(pi =>
                {
                    if (!MaybeBeside(parts[pi]) || models[pi].Emits) return false;
                    near.Clear(); near.Add(pi); excl.Clear();
                    return ZoneBlocked(parts, mats, models, near, excl, l.O0, 0.01f, bounds, HolderReach, true) < HolderShare;
                });
            var fix = new float[2];
            var shut = false;
            for (var o = 0; o < l.Origins && o < 2; o++)
            {
                var org = o == 0 ? l.O0 : l.O1;
                var own = o == 0 ? l.Fix0 : l.Fix1;
                foreach (var pi in own)
                    fix[o] = MathF.Max(fix[o], Vector3.Distance(parts[pi].Center, org) + parts[pi].Radius);
                if (l.Override == 1 || shut) continue;
                near.Clear(); excl.Clear();
                foreach (var pi in own) excl.Add(pi);
                var oc = Cell(org);
                for (var cx = oc.Item1 - 2; cx <= oc.Item1 + 2; cx++)
                    for (var cz = oc.Item2 - 2; cz <= oc.Item2 + 2; cz++)
                        if (grid.TryGetValue((cx, cz), out var list)) near.AddRange(list);
                near.AddRange(big);
                shut = ZoneBlocked(parts, mats, models, near, excl, org, MathF.Max(l.Clear, 0.01f), bounds) >= ClosedShare;
            }
            if (shut) { closed++; continue; }
            foreach (var pi in l.Fix0.Concat(l.Fix1))
                if (!parts[pi].Terrain && parts[pi].Ptr != 0) fixtures.Add((parts[pi].Ptr, parts[pi].LayoutKey));
            recs.Add(new ZLampRec
            {
                Pos = l.Pos, Range = l.Range, O0 = l.O0, O1 = l.Origins > 1 ? l.O1 : l.O0, Clear = l.Clear,
                Fix0 = fix[0], Fix1 = l.Origins > 1 ? fix[1] : 0f, Origins = l.Origins > 1 ? 2 : 1, Kind = l.Kind,
            });
        }
        return recs;
    }

    /// <summary>The share of ClosedDirs blocked within (clear, ClosedReach) from org, as Blocked has it for a bake's file.</summary>
    internal static float ZoneBlocked(List<PartRec> parts, List<Matrix4x4> mats, List<ModelData> models, List<int> near,
                                      HashSet<int> excl, Vector3 org, float clear,
                                      Dictionary<MeshData, (Vector3 Lo, Vector3 Hi)> bounds, float reach = ClosedReach, bool cutToo = false)
    {
        var hit = new bool[ClosedDirs.Length];
        var dirs = new Vector3[ClosedDirs.Length];
        foreach (var pi in near)
        {
            var p = parts[pi];
            if (excl.Contains(pi) || Vector3.DistanceSquared(p.Center, org) > Sq(p.Radius + reach)) continue;
            if (!Matrix4x4.Invert(mats[pi], out var inv)) continue;
            var o = Vector3.Transform(org, inv);
            for (var di = 0; di < dirs.Length; di++) dirs[di] = Vector3.TransformNormal(ClosedDirs[di], inv);
            var ext = reach * new Vector3(
                MathF.Sqrt(inv.M11 * inv.M11 + inv.M21 * inv.M21 + inv.M31 * inv.M31),
                MathF.Sqrt(inv.M12 * inv.M12 + inv.M22 * inv.M22 + inv.M32 * inv.M32),
                MathF.Sqrt(inv.M13 * inv.M13 + inv.M23 * inv.M23 + inv.M33 * inv.M33));
            var lo = o - ext; var hi = o + ext;
            foreach (var mesh in models[pi].Meshes)
            {
                if (mesh.Mask != null && !cutToo) continue;
                var pp = mesh.Pos; var idx = mesh.Idx;
                if (!bounds.TryGetValue(mesh, out var mb))
                {
                    var blo = new Vector3(float.MaxValue); var bhi = new Vector3(float.MinValue);
                    for (var v = 0; v + 2 < pp.Length; v += 3)
                    {
                        var q = new Vector3(pp[v], pp[v + 1], pp[v + 2]);
                        blo = Vector3.Min(blo, q); bhi = Vector3.Max(bhi, q);
                    }
                    bounds[mesh] = mb = (blo, bhi);
                }
                if (mb.Hi.X < lo.X || mb.Hi.Y < lo.Y || mb.Hi.Z < lo.Z || mb.Lo.X > hi.X || mb.Lo.Y > hi.Y || mb.Lo.Z > hi.Z)
                    continue;
                for (var t = 0; t + 2 < idx.Length; t += 3)
                {
                    uint ia = idx[t], ib = idx[t + 1], ic = idx[t + 2];
                    if ((long)Math.Max(ia, Math.Max(ib, ic)) * 3 + 2 >= pp.Length) continue;
                    var a = new Vector3(pp[ia * 3], pp[ia * 3 + 1], pp[ia * 3 + 2]);
                    var bb = new Vector3(pp[ib * 3], pp[ib * 3 + 1], pp[ib * 3 + 2]);
                    var cc = new Vector3(pp[ic * 3], pp[ic * 3 + 1], pp[ic * 3 + 2]);
                    var tmin3 = Vector3.Min(a, Vector3.Min(bb, cc)); var tmax3 = Vector3.Max(a, Vector3.Max(bb, cc));
                    if (tmax3.X < lo.X || tmax3.Y < lo.Y || tmax3.Z < lo.Z || tmin3.X > hi.X || tmin3.Y > hi.Y || tmin3.Z > hi.Z)
                        continue;
                    var e1 = bb - a; var e2 = cc - a; var s0 = o - a;
                    for (var di = 0; di < dirs.Length; di++)
                        if (!hit[di] && RayTri(s0, dirs[di], e1, e2, clear, reach)) hit[di] = true;
                }
            }
        }
        var k = 0; foreach (var h in hit) if (h) k++;
        return k / (float)hit.Length;
    }

    internal const int ZoneLampHead = 32, ZoneLampRec = 64;
    /// <summary>A table's bytes.</summary>
    internal static byte[] ZoneLampsBytes(uint territory, uint seq, uint closed, List<ZLampRec> recs)
    {
        var b = new byte[ZoneLampHead + ZoneLampRec * recs.Count];
        var span = b.AsSpan();
        for (var i = 0; i < recs.Count; i++)
        {
            var r = recs[i];
            var s = span.Slice(ZoneLampHead + i * ZoneLampRec, ZoneLampRec);
            float[] f = { r.Pos.X, r.Pos.Y, r.Pos.Z, r.Range, r.O0.X, r.O0.Y, r.O0.Z, r.O1.X, r.O1.Y, r.O1.Z, r.Clear, r.Fix0,
                          r.Fix1 };
            for (var k = 0; k < f.Length; k++) BitConverter.TryWriteBytes(s[(k * 4)..], f[k]);
            BitConverter.TryWriteBytes(s[52..], (uint)r.Origins);
            BitConverter.TryWriteBytes(s[56..], (uint)r.Kind);
        }
        "LWZLAMP1"u8.CopyTo(span);
        BitConverter.TryWriteBytes(span[8..], territory);
        BitConverter.TryWriteBytes(span[12..], seq);
        BitConverter.TryWriteBytes(span[16..], (uint)recs.Count);
        BitConverter.TryWriteBytes(span[20..], closed);
        BitConverter.TryWriteBytes(span[24..], ZoneListCheck(span[ZoneLampHead..]));
        return b;
    }

    /// <summary>The lamp table's line for the tab.</summary>
    public string ZoneLampsLine()
    {
        var c = CultureInfo.InvariantCulture;
        if (!ZoneLampsOn) return "Every lamp in the zone: off.";
        var s = string.Format(c, "Every lamp in the zone: {0:N0} light(s) the bake could take seen; ", ZoneLampSeen);
        s += ZoneLampTables == 0 ? "no table yet (it waits for the zone's file)."
            : string.Format(c, "the last table {0:N0} lamp(s), {1:N0} closed in left to the game, made in {2:0} ms ({3} this visit); "
                + "{4:N0} new fixture(s) in it.", ZoneLampCount, ZoneLampClosed, ZoneLampMs, ZoneLampTables, ZoneLampNewFix);
        if (ZoneLampWaiting > 0) s += string.Format(c, " {0:N0} wait for the parts near them to be read.", ZoneLampWaiting);
        if (ZoneLampMoving > 0) s += string.Format(c, " {0:N0} seen moving, left out.", ZoneLampMoving);
        if (zoneLampHeld != null) s += " It waits for the add-on to take those fixtures.";
        s += string.Format(c, " The add-on uses table {0} ({1:N0} lamp(s)); the game's lamp draws found in it last frame: {2:N0}.",
                           ZoneLampsUsed, ZoneLampsUsedCount, ZoneLampsFound);
        if (ZoneLampError.Length > 0) s += " " + ZoneLampError;
        return s;
    }
}
