using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Plugin.Services;
using LightShape = FFXIVClientStructs.FFXIV.Client.Graphics.Render.LightShape;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.FFXIV.Client.LayoutEngine;
using FFXIVClientStructs.FFXIV.Client.LayoutEngine.Layer;
using Lumina.Data.Files;
using Lumina.Models.Materials;
using Lumina.Models.Models;
using SceneObject = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.Object;
using SceneDrawObject = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.DrawObject;

namespace Lightwarden;

internal sealed unsafe partial class LampBake
{
    private const bool ZoneActive = false, ZoneBusy = false;
    public const float SmallPart = 1.2f, FixtureGap = 0.35f, LampSearch = 2.5f, BesideLamp = 1.5f;
    public const float GlowReach = 2.5f, GlowPieceMax = 1.5f;
    public const int MaxGlows = 64;
    public const float KeepExtra = 20f;
    public const int MaxBakes = 160;
    public const int MaxPlaced = 96;
    public const int MaxCubes = 2 * MaxBakes;
    public const float ClosedReach = 1.0f, ClosedShare = 0.9f;
    public const long PartialWriteMs = 4000;
    public const long MaxModelBytes = 400L << 20;
    private const uint GAlphaThreshold = 0x29AC0223u;
    internal const uint AlphaTestKey = 0xA9A3EE25u, AlphaTestOn = 0x72AAA9AEu;
    private const uint GNormalUVScale = 0xBB99CF76u, GColorUVScale = 0xA5D02C52u;
    internal const uint SamplerColorMap0 = 0x1E6FEF9Cu;
    internal const uint CrystalKey = 0x59C8D2C1u, CrystalTextured = 0x9A77AA04u;
    public const int MaskSize = 256, MaxMasks = 512;
    public const uint NoMask = 0xFFFFFFFFu;
    public const uint CutAddonMinor = 111;
    internal const uint GEmissiveColor = 0x38A64362u, GDiffuseColor = 0x2C2A34DDu, GSpecularUVScale = 0x8D03A782u;
    internal const uint SamplerSpecularMap0 = 0x1BBC2F12u, SamplerEnvMap = 0xF8D7957Au;
    public const int LookSize = 32;
    public const int ColourSize = 64, MaxSlices = 2048, MaxLooks = 65536;
    public const uint NoLook = 0xFFFFFFFFu;
    public const uint TexAddonMinor = 30808;
    public const float GlowLampMax = 4f;
    public const int MaxGlowLamps = 256;
    public const uint PoolAddonMinor = 113;
    public const float GlowMinIntensity = 0.03f;
    public const float ConeShare = 0.5f;
    public const float ConeMargin = 10f * MathF.PI / 180f, ConeSoft = 15f * MathF.PI / 180f;
    public const float GlowCutLight = 0.002f;
    public const float GlowReachMin = 3f, GlowReachMax = 20f;
    public const float GlowCovered = 0.5f;
    public const float GlowAlbedoDefault = 0.25f;
    public const uint GlowAddonMinor = 112;
    public const uint BounceAddonMinor = 114;
    private static readonly string[] LampWords =
        { "lamp", "lantern", "lant", "light", "ligh", "lgt", "lmp", "candle", "torch", "brazier", "chandelier", "sconce", "lumin", "fire", "lanp", "lnt" };
    private static readonly string[] NotLampWords = { "plant", "plnt" };
    private static readonly HashSet<string> LampTokens = new(StringComparer.Ordinal) { "la", "lig", "lit", "stli", "spot", "neo", "lmp", "llmp", "tlmp", "lamp", "ligh" };
    public const float LampFixtureMax = 12f;
    private static readonly string[] NoCastShaders =
        { "water.shpk", "river.shpk", "lightshaft.shpk", "verticalfog.shpk", "bguvscroll.shpk", "bgdecal.shpk" };
    private static readonly string[] NeverCutShaders = { "bgcolorchange.shpk", "bgcrestchange.shpk" };

    public enum Kind : byte { None = 0, AtLamp = 1, BesideLamp = 2, Between = 3, NoLamp = 4, Glow = 5 }

    public bool On;
    public bool SortOnly;
    public const float SortReach = 150f;
    public const float SortNear = 1f;
    public float Reach = 40f, MaxRange = 30f;
    public bool NoLampToo, BetweenToo = true;
    public bool CutOuts;
    public bool TerrainOn;
    public bool ShapesRound;
    public const float ShapesReach = 40f, ShapesMove = 15f;
    public bool WorldRound { get; set; }
    public float WorldReach = 60f;
    public bool WorldDynamic { get; set; }
    public bool WorldTextures { get; set; }
    public int TexSlices, TexLooks, TexMeshes, TexDropped;
    public const int MaxDynamic = 64;
    public ulong[] DynKeys { get; private set; } = Array.Empty<ulong>();
    private ulong[] writeDyn = Array.Empty<ulong>();
    private ulong writtenDynSig;
    private readonly (uint Seq, ulong[] Keys)[] dynFiles = new (uint, ulong[])[3];
    private int writeGen;
    private uint writeZone = uint.MaxValue, writeSeq;
    private bool writeLooks;
    public int StaleWrites { get; private set; }
    private float WorldReachEff => MathF.Max(ShapesReach, Math.Clamp(WorldReach, WorldReachMin, WorldReachMax));
    public const float WorldReachMin = 20f, WorldReachMax = 150f;
    private bool writtenWorld;
    public bool WorldInFile { get; private set; }
    public Vector3 WorldCentre { get; private set; }
    public float WorldReachInFile { get; private set; }
    private bool writeWorld;
    private Vector3 writeCentre;
    private float writeReach;
    private float writtenWorldReach;
    private int writtenMissing;
    private bool writtenShapes;
    private Vector3 writtenShapesAt;
    public int TerrainPlates, TerrainNear;
    public string TerrainStatus = "";
    /// <summary>The plates read at the last scan, and how far their models sit from their squares' middles on average (0: in the middle, 1: at the edge).</summary>
    public int TerrainRead; public float TerrainOff;
    /// <summary>The ground's line for the window and the status.</summary>
    public string TerrainLine => TerrainStatus.Length == 0 ? "" : TerrainStatus + TerrainTail(TerrainPlates, TerrainNear, TerrainRead, TerrainOff);
    internal static string TerrainTail(int plates, int near, int read, float off)
    {
        if (plates <= 0) return "";
        var t = string.Format(CultureInfo.InvariantCulture, " {0} near the lamps now, {1} read.", near, read);
        if (read <= 0) return t;
        return t + string.Format(CultureInfo.InvariantCulture, " Their shapes sit {0:0.00} of the way from their squares' middles", off)
                 + (off > PlateOffOdd ? ": that is far (the plates' places may be read wrong; " + Plugin.ReportThis + ")." : " (near 0 is right).");
    }
    /// <summary>Past this average the plates' models look measured from somewhere other than their squares' middles (a model measured from its square's corner averages about 1; one from its middle 0 to 0.4, more only where most plates are part empty).</summary>
    public const float PlateOffOdd = 0.7f;
    /// <summary>How far a plate's model sits from its square's middle, on the level, as a share of the half-size (the larger of x, z).</summary>
    internal static float PlateOffCentre(Vector3 modelCentre, float half) =>
        half > 0f && float.IsFinite(modelCentre.X + modelCentre.Z) ? MathF.Max(MathF.Abs(modelCentre.X), MathF.Abs(modelCentre.Z)) / half : 0f;
    public uint AddonMinor;
    public bool GlowOn, GlowSkipLit = true;
    public float GlowStrength = 1f;
    public int GlowCap = 64;
    public float ViewFov, ViewAspect;
    public float GlowWithin = 60f;
    internal static float GlowReachScale(float strength)
    {
        var s = 1f;
        while (s < strength && s < 64f) s *= 2f;
        return s;
    }
    public bool Active => On || GlowOn || WorldRound || ZoneActive;
    /// <summary>(package 100) The last walk through the layout's placed parts.</summary>
    public int WalkNoGraphics, WalkHidden;

    public string Status { get; private set; } = "Off.";
    public int LightsNear, Baked, ModelsLoaded, ModelsWanted, ModelsFailed, Parts;
    public uint Seq { get; private set; }
    public int Slot { get; private set; }
    public bool Published { get; private set; }
    public bool AddonReadsData;
    public bool PublishedInData { get; private set; }
    public int Waiting;
    public int Moving;
    public int MovingParts;
    public int Glowed;
    public float ScanMs;
    public float WalkMs;
    public int Walked;
    public bool Relaxed;
    public const long IdleScanMs = 5000;
    public const float IdleMove = 0.25f;
    private bool steady;
    private Vector3 scanCam, scanLook;
    private int scanSig;
    public int Masks, CutDropped;
    public int GlowFound, GlowSent, GlowCoveredCount, GlowDropped;
    public int GlowAhead;
    public int GlowDark;
    public bool GlowFollowObject = true;
    public const long GlowHoldMs = 3000;
    internal struct GlowHold { public long Bucket, Seen; public Vector3 Cur, Prev; }
    private readonly Dictionary<(nint Part, int Piece), GlowHold> glowPeak = new();
    private long glowPeakPruned;
    public const float GlowRewriteRatio = 1.3f;
    public const long GlowRewriteMs = 5000;
    private readonly Dictionary<string, float> writtenGlowLum = new(StringComparer.Ordinal);
    public enum GlowState : byte { Sent = 0, Covered = 1, New = 2, Reading = 3, PastCap = 4, Dark = 5, Off = 6 }
    public sealed class GlowRow
    {
        public string Key = "", Path = "", Material = "";
        public int Piece;
        public Vector3 Pos;
        public bool Window;
        public float Peak, Reach, Dist, Scale = 1f;
        public bool Capped;
        public bool Ember;
        public Vector3 Colour;
        public GlowState State;
        public Vector3 Hue;
    }
    private List<GlowRow> glowRows = new();
    public IReadOnlyList<GlowRow> GlowRows => Volatile.Read(ref glowRows);
    public int GlowOff;
    /// <summary>Your strength for a lamp (its key; whether it's window glass).</summary>
    public Func<string, bool, float>? GlowUserScale;
    public volatile Func<nint, bool>? SwitchedSpot;
    public delegate bool HeldIntensity(nint light, float now, out float game);
    public volatile HeldIntensity? GameIntensityOf;
    /// <summary>The strength of every lamp made from a deep-red glow (embers, an unlit fire).</summary>
    public float GlowEmberScale = 1f;
    internal const float EmberMaxOther = 0.35f;
    internal static bool EmberGlow(Vector3 power) =>
        power.X > 0f && power.Y <= EmberMaxOther * power.X && power.Z <= EmberMaxOther * power.X;
    internal static float GlowEmberNow(float setting, bool testOff) =>
        testOff || !float.IsFinite(setting) ? 1f : Math.Clamp(setting, 0f, 4f);
    internal static Vector3 GlowColourOf(Vector3 power)
    {
        var m = MathF.Max(power.X, MathF.Max(power.Y, power.Z));
        return m > 0f && float.IsFinite(m) ? power / m : Vector3.Zero;
    }
    internal static string GlowKindText(bool window, bool ember) => window ? "window glass" : ember ? "embers" : "lamp";
    /// <summary>No glowing part lights more strongly than this (its brightest, before Strength: the list's "brightest").</summary>
    public float GlowPeakCap;
    internal static float GlowCapScale(float peak, float mul, float cap) =>
        cap > 0f && float.IsFinite(cap) && peak > 0f && peak * mul > cap ? cap / peak : mul;
    internal const float GlowPeakCapMax = 4f;
    internal static float GlowPeakCapNow(float setting, bool testOff) =>
        testOff || !float.IsFinite(setting) ? 0f : Math.Clamp(setting, 0f, GlowPeakCapMax);
    internal static GlowRow? GlowTopOf(IReadOnlyList<GlowRow> rows)
    {
        GlowRow? top = null;
        foreach (var r in rows) if (top == null || r.Peak > top.Peak) top = r;
        return top;
    }
    internal static string GlowCapText(float topPeak, string topName, int capped, float cap) =>
        string.Format(CultureInfo.InvariantCulture, "The strongest near you now: {0:0.###} ({1}). ", topPeak, topName)
        + (cap > 0f ? (capped == 0 ? "None is over the limit." : capped + " held to the limit.") : "No limit set.");
    private readonly Dictionary<string, float> writtenGlowUser = new(StringComparer.Ordinal);
    public bool KeepByGlow, WindowTakesLights;
    public float ByGlowDist = ByGlowDefault;
    public const float ByGlowDefault = 6f, ByGlowMin = 1f, ByGlowMax = 20f;
    public int KeptByGlow;
    public int GlowTinted;
    private readonly Dictionary<string, Vector3> writtenGlowHue = new(StringComparer.Ordinal);
    private readonly HashSet<string> byGlowKeys = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Vector3> glowHueKept = new(StringComparer.Ordinal);
    private float byGlowFor = -1f, glowHueFor = -1f;
    public volatile int GlowInFile, GlowClosedIn;
    private bool slowLogged;
    public volatile int ClosedIn;
    private volatile HashSet<string> lampLess = new(StringComparer.Ordinal);
    public int LampLessCount => lampLess.Count;
    public bool IsLampLess(string key) => lampLess.Contains(key);

    public sealed class LightRec
    {
        public string Key = "";
        public nint Ptr;
        public Vector3 Pos;
        public float Range, Intensity;
        public float GameIntensity;
        public Vector3 Color;
        public int Shape;
        public bool Visible;
        public Kind Kind;
        public int Origins;
        public Vector3 O0, O1;
        public readonly List<int> Fix0 = new(), Fix1 = new();
        public float Clear;
        public int Override;
        public bool Wanted;
        public float NearR;
        public GlowLamp? Glow;
        public float UserScale = 1f;
        public Vector3 Hue;
    }
    internal sealed class GlowLamp
    {
        public Vector3 Center, Power, Dir;
        public float Area, Radius;
        public string Material = "";
        public bool Window;
        public Vector3 White;
    }
    internal sealed class MatLook
    {
        public byte[]? Color;
        public byte[]? Glow;
        public Vector3 Diffuse = Vector3.One;
        public Vector3 Emissive;
        public Vector2 ColorUv = Vector2.One, GlowUv = Vector2.One;
        public byte[]? Tex;
        public bool TexMask;
        public uint Address;
        public bool Glows => MathF.Max(Emissive.X, MathF.Max(Emissive.Y, Emissive.Z)) > 1e-5f;
    }
    internal sealed class PartRec
    {
        public string Path = "";
        public Vector3 Pos, Scale;
        public Quaternion Rot;
        public float LayoutSphere;
        public Vector3 Center;
        public float Radius;
        public bool Lampish;
        public List<Vector3>? Glows;
        public bool Moving;
        public nint Ptr;
        public bool Terrain;
        public Vector4 Tint;
        public ulong TintRaw0, TintRaw1;
        public ulong LayoutKey;
        public Vector3 LivePos, LiveScale = Vector3.One;
        public Quaternion LiveRot = Quaternion.Identity;
    }
    internal sealed class MeshData
    {
        public float[] Pos = Array.Empty<float>(); public uint[] Idx = Array.Empty<uint>();
        public float[]? Uv; public MaskData? Mask; public float Threshold; public uint Address;
        public Vector3 Albedo = new(GlowAlbedoDefault); public bool Emits;
        public MatLook? Look; public float[]? TexUv;
    }
    internal sealed class MaskData { public byte[] A = Array.Empty<byte>(); public byte Min, Max; }
    internal enum CastKind : byte { None = 0, Solid = 1, CutOut = 2 }
    internal readonly record struct MeshCast(CastKind Kind, MaskData? Mask, float Threshold, Vector2 UvScale, uint Address)
    {
        public static readonly MeshCast Whole = new(CastKind.Solid, null, 0f, Vector2.One, 0u);
        public static readonly MeshCast Nothing = new(CastKind.None, null, 0f, Vector2.One, 0u);
    }
    internal readonly record struct CutRule(CastKind Kind, float Threshold, Vector2 UvScale);
    internal sealed class ModelData
    {
        public readonly List<MeshData> Meshes = new(); public Vector3 Center; public float Radius; public bool Lampish; public long Bytes;
        public readonly List<Vector3> Glows = new();
        public readonly List<GlowLamp> Lamps = new();
        public bool Looked;
        public bool Window;
    }
    private long modelBytes;

    private uint zone = uint.MaxValue;
    private readonly Dictionary<string, ModelData?> models = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentQueue<(int Gen, string Path)> toRead = new();
    private readonly ConcurrentQueue<(int Gen, string Path, ModelData? Md)> readDone = new();
    private readonly ConcurrentDictionary<string, MeshCast> materialCasts = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, MaskData?> masks = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, MatLook?> materialLooks = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, byte[]?> lookTextures = new(StringComparer.OrdinalIgnoreCase);
    private volatile bool readLooks;
    private volatile bool readTex;
    private readonly ConcurrentDictionary<string, byte[]?> colourTextures = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, byte[]> texSlices = new(StringComparer.OrdinalIgnoreCase);
    private bool writtenDyn;
    private bool writtenCut;
    private bool writtenTerrain;
    private nint terrainLayout; private uint terrainZone = uint.MaxValue; private bool terrainTried;
    private readonly List<(string Path, float X, float Z)> terrainPlates = new();
    private float terrainHalf;
    private readonly List<int> unreadPlates = new();
    private uint writtenVersion;
    private float writtenGlowScale = 1f;
    private bool writtenFollow = true;
    private readonly HashSet<string> queued = new(StringComparer.OrdinalIgnoreCase);
    private Task? reader;
    private volatile int gen;
    private volatile bool stopping;
    private int writeSlot;
    private bool writeTriedData;
    private long lastWrite;
    private readonly Dictionary<nint, Vector3> lastPos = new();
    private readonly HashSet<nint> moving = new();
    private readonly Dictionary<nint, PartPose> partPoses = new();
    private readonly Dictionary<nint, (Vector3 C, float R)> partSpheres = new();
    private List<LightRec> glowAround = new();
    private HashSet<string> glowSeenKeys = new(StringComparer.Ordinal);
    internal sealed class PartPose
    {
        public string Path = "";
        public Vector3 Pos, Scale, LastPos, LastScale;
        public Quaternion Rot, LastRot;
        public long MovedAt;
    }
    public const long MovingSettleMs = 10000;
    public const float MovedPos = 0.0005f, MovedRot = 5e-5f, MovedScale = 1e-4f, MovedJump = 5f;
    private readonly ConcurrentDictionary<string, bool> closedKeys = new(StringComparer.Ordinal);
    private readonly List<PartRec> parts = new();
    private readonly List<LightRec> lights = new();
    private readonly HashSet<string> current = new(StringComparer.Ordinal);
    private long lastScan;
    private Task<WriteResult>? writing;
    /// <summary>(11A audit, CPU-01) What a bake file write's task gives back, taken on the framework thread once the write is known to be the current request's.</summary>
    internal sealed class WriteResult
    {
        public string Error = "";
        public bool InData;
        public List<string> Closed = new();
        public int GlowClosedIn, GlowInFile;
    }

    /// <summary>(11A audit, CPU-01) Whether a finished write is still the current request's.</summary>
    internal static bool WriteIsCurrent(int startedGen, int gen, uint startedZone, uint zone, bool startedLooks, bool looks, uint startedSeq, uint seq)
        => startedGen == gen && startedZone == zone && startedLooks == looks && startedSeq == seq + 1u;
    private bool dataRefusedLogged;
    private string? gameDir;
    private readonly object overlayLock = new();
    private readonly List<(Vector3 Pos, Kind Kind, bool Baked, int Override, Vector3 O0, Vector3 O1, int Origins, string Key)> overlay = new();

    /// <summary>Framework thread, every frame.</summary>
    public void Frame(bool inWorld, uint territory, Vector3 camera, Vector3 lookAt, IDataManager data, Func<string, int> overrideOf)
    {
        if ((!Active && !SortOnly) || !inWorld)
        {
            if (zone != uint.MaxValue && (!inWorld || territory != zone)) Forget();
            Status = Active ? "Waiting for the world." : "Off.";
            if (!SortOnly && lampLess.Count > 0) lampLess = new HashSet<string>(StringComparer.Ordinal);
            return;
        }
        if (territory != zone) { Forget(); zone = territory; }
        var wantLooks = GlowOn || WorldTextures;
        if (wantLooks != readLooks || WorldTextures != readTex)
        {
            var texChanged = WorldTextures != readTex;
            readLooks = wantLooks;
            readTex = WorldTextures;
            var z = zone;
            Forget(); zone = z;
            if (!wantLooks || texChanged) { materialLooks.Clear(); lookTextures.Clear(); }
            colourTextures.Clear(); texSlices.Clear();
        }
        if (writing != null && writing.IsCompleted)
        {
            var w = writing; writing = null;
            if (!WriteIsCurrent(writeGen, gen, writeZone, zone, writeLooks, readLooks, writeSeq, Seq))
            {
                StaleWrites++;
                if (w.IsFaulted) _ = w.Exception;
                lastScan = 0;
                Plugin.Log.Information($"Lightwarden: the lamp bake's write {writeSeq} ended after the zone or the lamps' own light changed: dropped.");
            }
            else if (w.IsFaulted || w.IsCanceled || w.Result.Error.Length > 0)
            {
                Status = "Couldn't write the bake file: " + (w.IsFaulted ? w.Exception?.GetBaseException().Message : w.IsCanceled ? "cancelled" : w.Result.Error);
                if (!writeTriedData && LwData.Folder.Length > 0)
                    Status += " A game folder in Program Files can refuse new files: the ReShade add-on 1.207.2 or later has this file kept in "
                              + LwData.Shown + " instead. Update the add-on.";
                current.Clear();
                writtenWorld = false;
            }
            else
            {
                var r = w.Result;
                closedKeys.Clear();
                foreach (var k in r.Closed) closedKeys[k] = true;
                ClosedIn = r.Closed.Count; GlowClosedIn = r.GlowClosedIn; GlowInFile = r.GlowInFile;
                Seq++; Slot = writeSlot; PublishedInData = r.InData; Published = true; lastWrite = Environment.TickCount64;
                WorldInFile = writeWorld; WorldCentre = writeCentre; WorldReachInFile = writeReach;
                DynKeys = writeDyn;
                dynFiles[Seq % (uint)dynFiles.Length] = (Seq, DynKeys);
            }
        }
        TakeRead();
        if (readTex && toRead.IsEmpty && (reader == null || reader.IsCompleted) && !colourTextures.IsEmpty) colourTextures.Clear();
        StartReader(data);
        var now = Environment.TickCount64;
        if (lastScan != 0 && now - lastScan < 1000) return;
        var sig = Signature();
        if (lastScan != 0 && Relaxed && steady && !ZoneBusy && sig == scanSig && now - lastScan < IdleScanMs
            && Vector3.DistanceSquared(camera, scanCam) < IdleMove * IdleMove && Vector3.DistanceSquared(lookAt, scanLook) < IdleMove * IdleMove)
            return;
        lastScan = now;
        scanSig = sig; scanCam = camera; scanLook = lookAt; steady = false;
        var sw = Stopwatch.StartNew();
        if (TerrainOn || WorldRound || ZoneActive) { try { FindTerrain(data); } catch (Exception ex) { terrainPlates.Clear(); TerrainStatus = "The ground: couldn't be read (" + ex.Message + ")."; } }
        else if (terrainTried) { terrainTried = false; terrainPlates.Clear(); TerrainPlates = TerrainNear = TerrainRead = 0; TerrainOff = 0f; TerrainStatus = ""; }
        try { Scan(camera, lookAt, overrideOf); }
        catch (Exception ex) { Status = "Scan failed: " + ex.Message; Plugin.Log.Error(ex, "Lightwarden: the lamp bake's scan failed."); }
        ScanMs = (float)sw.Elapsed.TotalMilliseconds;
        if (ScanMs > 200f && !slowLogged)
        {
            slowLogged = true;
            Plugin.Log.Information($"Lightwarden: the lamp bake's scan took {ScanMs:0} ms ({LightsNear} lights, {Parts} parts, {ModelsWanted} models).");
        }
    }

    private int Signature()
    {
        var h = new HashCode();
        h.Add(On); h.Add(SortOnly); h.Add(Reach); h.Add(MaxRange); h.Add(NoLampToo); h.Add(BetweenToo); h.Add(CutOuts); h.Add(TerrainOn);
        h.Add(ShapesRound); h.Add(WorldRound); h.Add(MathF.Round(WorldReach)); h.Add(GlowOn); h.Add(GlowSkipLit); h.Add(AddonMinor); h.Add(GlowStrength); h.Add(GlowWithin); h.Add(GlowFollowObject);
        h.Add(GlowPeakCap); h.Add(GlowEmberScale); h.Add(ByGlowDist); h.Add(WindowTakesLights); h.Add(KeepByGlow); h.Add(GlowCap);
        h.Add(MathF.Round(ViewFov * 100f)); h.Add(MathF.Round(ViewAspect * 100f));
        h.Add(WorldDynamic);
        h.Add(WorldTextures);
        h.Add(ZoneActive);
        return h.ToHashCode();
    }

    private void Forget()
    {
        Interlocked.Increment(ref gen);
        while (toRead.TryDequeue(out _)) { }
        models.Clear(); queued.Clear(); modelBytes = 0;
        if (readTex) { materialLooks.Clear(); colourTextures.Clear(); texSlices.Clear(); }
        PruneCaches();
        lastPos.Clear(); moving.Clear(); closedKeys.Clear();
        partPoses.Clear(); glowAround = new List<LightRec>(); glowSeenKeys = new HashSet<string>(StringComparer.Ordinal);
        partSpheres.Clear();
        glowPeak.Clear(); writtenGlowLum.Clear();
        writtenGlowUser.Clear(); GlowOff = 0; Volatile.Write(ref glowRows, new List<GlowRow>());
        writtenGlowHue.Clear(); byGlowKeys.Clear(); glowHueKept.Clear(); KeptByGlow = 0; GlowTinted = 0;
        parts.Clear(); lights.Clear(); current.Clear();
        DynKeys = Array.Empty<ulong>(); writtenDynSig = 0;
        Array.Clear(dynFiles);
        terrainTried = false; terrainPlates.Clear(); terrainHalf = 0f; TerrainPlates = TerrainNear = TerrainRead = 0; TerrainOff = 0f; TerrainStatus = "";
        lampLess = new HashSet<string>(StringComparer.Ordinal);
        zone = uint.MaxValue; lastScan = 0; steady = false;
        Published = false; PublishedInData = false;
        WorldInFile = false; writtenWorld = false; writtenShapes = false;
        ClosedIn = 0; GlowClosedIn = 0; GlowInFile = 0;
        slowLogged = false;
        lock (overlayLock) overlay.Clear();
    }

    internal static string TerrainFolder(string? gamePath, string? sheetBg)
    {
        static string Clean(string? t) => (t ?? "").Trim().Replace('\\', '/').TrimEnd('/');
        var g = Clean(gamePath);
        if (g.EndsWith(".tera", StringComparison.OrdinalIgnoreCase)) { var i = g.LastIndexOf('/'); g = i > 0 ? g[..i] : ""; }
        if (g.StartsWith("bg/", StringComparison.OrdinalIgnoreCase) && g.EndsWith("/bgplate", StringComparison.OrdinalIgnoreCase)) return g;
        var b = Clean(sheetBg);
        if (b.StartsWith("bg/", StringComparison.OrdinalIgnoreCase)) b = b[3..];
        var k = b.IndexOf("/level/", StringComparison.OrdinalIgnoreCase);
        return k > 0 ? "bg/" + b[..k] + "/bgplate" : "";
    }
    /// <summary>A terrain plate's model, by its path (.../bgplate/0012.mdl).</summary>
    internal static bool IsPlate(string? path) => path != null && path.Replace('\\', '/').Contains("/bgplate/", StringComparison.OrdinalIgnoreCase);
    /// <summary>A plate's shadow stand-ins (its Shadow and TerrainShadow meshes: coarser than the ground they stand for, so they can sit above it and shade it) are left out when the plate has the ground itself; a plate with stand-ins alone keeps them.</summary>
    internal static bool PlateLeavesOut(bool plateHasGround, bool meshIsGround, bool meshIsStandIn) => plateHasGround && meshIsStandIn && !meshIsGround;
    internal static string PlatePath(string folder, int index) => folder + "/" + index.ToString("D4", CultureInfo.InvariantCulture) + ".mdl";
    /// <summary>The level distance from a point to a plate's square (0 inside it).</summary>
    internal static float PlateDistXZ(float px, float pz, float cx, float cz, float half)
    {
        var dx = MathF.Max(MathF.Abs(px - cx) - half, 0f);
        var dz = MathF.Max(MathF.Abs(pz - cz) - half, 0f);
        return MathF.Sqrt(dx * dx + dz * dz);
    }
    /// <summary>A plate matters when one of the points is within its reach of the plate's square, on the level (the plates' heights aren't known until their models are read).</summary>
    internal static bool PlateWanted(float cx, float cz, float half, IReadOnlyList<(Vector3 P, float Reach)> points)
    {
        for (var i = 0; i < points.Count; i++)
            if (PlateDistXZ(points[i].P.X, points[i].P.Z, cx, cz, half) <= points[i].Reach) return true;
        return false;
    }
    private void FindTerrain(IDataManager data)
    {
        var world = LayoutWorld.Instance();
        var layout = world == null ? null : world->ActiveLayout;
        if (layout == null) return;
        if (terrainTried && terrainLayout == (nint)layout && terrainZone == layout->TerritoryTypeId) return;
        terrainTried = true; terrainLayout = (nint)layout; terrainZone = layout->TerritoryTypeId;
        terrainPlates.Clear(); terrainHalf = 0f; TerrainPlates = 0;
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
        var folder = TerrainFolder(gamePath, bg);
        if (folder.Length == 0) { TerrainStatus = "The ground: this zone names no terrain."; return; }
        var tera = data.GetFile<TeraFile>(folder + "/terrain.tera");
        if (tera == null || tera.PlateCount == 0 || tera.PlateSize == 0 || tera.PlateCount > 4096)
        { TerrainStatus = tera == null ? "The ground: this zone has no terrain file (a room, or a zone built from parts alone)." : "The ground: the terrain file reads oddly; left out."; return; }
        terrainHalf = tera.PlateSize * 0.5f;
        for (var i = 0; i < (int)tera.PlateCount; i++)
        {
            var c = tera.GetPlatePosition(i);
            if (!float.IsFinite(c.X + c.Y)) continue;
            terrainPlates.Add((PlatePath(folder, i), c.X, c.Y));
        }
        TerrainPlates = terrainPlates.Count;
        TerrainStatus = string.Format(CultureInfo.InvariantCulture, "The ground: {0} plate(s) of {1} m in {2}.", TerrainPlates, tera.PlateSize, folder);
    }

    private void Scan(Vector3 camera, Vector3 lookAt, Func<string, int> overrideOf)
    {
        var world = LayoutWorld.Instance();
        var layout = world == null ? null : world->ActiveLayout;
        if (layout == null) { Status = "No layout."; return; }
        var player = lookAt;
        var mgr = GameObjectManager.Instance();
        if (mgr != null)
        {
            var objs = mgr->Objects.IndexSorted;
            if (objs.Length > 0 && objs[0].Value != null) player = objs[0].Value->Position;
        }
        if (!float.IsFinite(player.X + player.Y + player.Z)) player = lookAt;
        float Near(Vector3 q) => MathF.Min(MathF.Min(Vector3.Distance(q, camera), Vector3.Distance(q, lookAt)), Vector3.Distance(q, player));
        lights.Clear();
        var key = InstanceType.Light;
        var scanReach = Reach + KeepExtra;
        var lightReach = SortOnly ? MathF.Max(scanReach, SortReach) : scanReach;
        if (layout->InstancesByType.TryGetValuePointer(in key, out var lb) && lb != null && lb->Value != null)
            foreach (var entry in *lb->Value)
            {
                var inst = (LightLayoutInstance*)entry.Item2.Value;
                if (inst == null || inst->GraphicsObject == null) continue;
                var light = inst->GraphicsObject;
                var r = light->RenderLight;
                if (r == null) continue;
                var o = (SceneObject*)light;
                Vector3 pos = o->Position;
                var shape = (int)r->LightShape;
                var range = r->Range;
                if (!(range > 0f) || !float.IsFinite(pos.X + pos.Y + pos.Z)) continue;
                var d = Near(pos);
                if (d > lightReach + range) continue;
                var rec = new LightRec
                {
                    Ptr = (nint)light, Pos = pos, Range = range, Shape = shape, Intensity = r->Intensity, Color = r->Color,
                    GameIntensity = GameIntensityOf is { } gi && gi((nint)light, r->Intensity, out var g0) ? g0 : r->Intensity,
                    Visible = ((SceneDrawObject*)light)->IsVisible,
                    Key = string.Format(CultureInfo.InvariantCulture, "{0}:{1:0.0},{2:0.0},{3:0.0}",
                        shape == (int)LightShape.PointLight && SwitchedSpot is { } sw && sw((nint)light) ? (uint)LightShape.SpotLight : (uint)shape, pos.X, pos.Y, pos.Z),
                };
                rec.Override = overrideOf(rec.Key);
                rec.NearR = NearRFor(On, shape, range, d, scanReach, MaxRange);
                if (lastPos.TryGetValue(rec.Ptr, out var was) && Vector3.DistanceSquared(was, pos) > 0.02f * 0.02f) moving.Add(rec.Ptr);
                lastPos[rec.Ptr] = pos;
                lights.Add(rec);
            }
        LightsNear = lights.Count;
        Moving = moving.Count;
        parts.Clear();
        var nearLights = new NearLights(lights);
        var nearGlows = GlowOn && glowAround.Count > 0 ? new NearLights(glowAround) : null;
        var cone = GlowOn ? ViewCone.From(camera, lookAt, ViewFov, ViewAspect) : null;
        var glowReach = MathF.Max(GlowWithin, 1f);
        var coneLength = glowReach / ConeShare;
        var scanNow = Environment.TickCount64;
        var movingParts = 0;
        var walkStart = Stopwatch.GetTimestamp(); var walked = 0;
        int walkNoGfx = 0, walkHidden = 0;
        key = InstanceType.BgPart;
        if (layout->InstancesByType.TryGetValuePointer(in key, out var bb) && bb != null && bb->Value != null)
            foreach (var entry in *bb->Value)
            {
                walked++;
                var inst = (BgPartsLayoutInstance*)entry.Item2.Value;
                if (inst == null || inst->GraphicsObject == null) { walkNoGfx++; continue; }
                var g = (SceneObject*)inst->GraphicsObject;
                if (!((SceneDrawObject*)inst->GraphicsObject)->IsVisible) { walkHidden++; continue; }
                Vector3 pos = g->Position;
                var sphere = MathF.Max(inst->BoundingSphereSize, 0.5f);
                if (!float.IsFinite(pos.X + pos.Y + pos.Z + sphere)) continue;
                if (!(WorldRound && Near(pos) <= WorldReachEff + sphere)
                    && !nearLights.Near(pos, sphere) && !(GlowOn && (Near(pos) <= glowReach + sphere || (nearGlows != null && nearGlows.Near(pos, sphere))
                                                                  || (cone != null && cone.Holds(pos, sphere, coneLength))
                                                                  || (nearGlows != null && partSpheres.TryGetValue((nint)inst, out var ps) && nearGlows.Near(ps.C, ps.R)))))
                    continue;
                string mdlPath;
                try { var s = inst->GetPrimaryPath(); mdlPath = s.HasValue ? s.ToString() : ""; } catch { mdlPath = ""; }
                if (!mdlPath.EndsWith(".mdl", StringComparison.OrdinalIgnoreCase)) continue;
                Quaternion rot = g->Rotation;
                Vector3 scale = g->Scale;
                var livePos = pos; var liveRot = rot; var liveScale = scale;
                var movingNow = PoseFor(partPoses, (nint)inst, mdlPath, ref pos, ref rot, ref scale, scanNow);
                if (movingNow) movingParts++;
                var bo = inst->GraphicsObject;
                var ci = (float)bo->ColorIntensity / 255f;
                var tint = new Vector4(bo->Color.R * ci, bo->Color.G * ci, bo->Color.B * ci, bo->Color.A / 255f);
                parts.Add(new PartRec { Path = mdlPath, Pos = pos, Rot = rot, Scale = scale, LayoutSphere = sphere, Moving = movingNow, Ptr = (nint)inst,
                                        Tint = tint, TintRaw0 = *(ulong*)((byte*)bo + 0xC8), TintRaw1 = *(ulong*)((byte*)bo + 0xD0),
                                        LayoutKey = entry.Item1, LivePos = livePos, LiveRot = liveRot, LiveScale = liveScale });
            }
        WalkMs = (float)Stopwatch.GetElapsedTime(walkStart).TotalMilliseconds; Walked = walked;
        WalkNoGraphics = walkNoGfx; WalkHidden = walkHidden;
        var terrainNear = 0;
        if ((TerrainOn || WorldRound) && terrainPlates.Count > 0)
        {
            var pts = new List<(Vector3 P, float Reach)>(lights.Count + 5 + (GlowOn ? glowAround.Count : 0));
            if (WorldRound) { pts.Add((camera, WorldReachEff)); pts.Add((player, WorldReachEff)); }
            foreach (var l in lights) pts.Add((l.Pos, l.NearR + LampSearch));
            if (GlowOn)
            {
                pts.Add((camera, glowReach)); pts.Add((lookAt, glowReach)); pts.Add((player, glowReach));
                foreach (var l in glowAround) pts.Add((l.Pos, l.NearR + LampSearch));
            }
            foreach (var (platePath, x, z) in terrainPlates)
            {
                if (!PlateWanted(x, z, terrainHalf, pts)) continue;
                terrainNear++;
                parts.Add(new PartRec { Path = platePath, Pos = new Vector3(x, 0f, z), Rot = Quaternion.Identity, Scale = Vector3.One, LayoutSphere = 0f, Terrain = true });
            }
        }
        TerrainNear = terrainNear;
        Parts = parts.Count;
        MovingParts = movingParts;
        {
            var want = new List<(string Path, float D)>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in parts)
                if (!models.ContainsKey(p.Path) && !queued.Contains(p.Path) && seen.Add(p.Path))
                    want.Add((p.Path, Near(p.Pos)));
            want.Sort((a, b) => a.D.CompareTo(b.D));
            var g = gen;
            foreach (var (wantPath, _) in want) { queued.Add(wantPath); toRead.Enqueue((g, wantPath)); }
        }
        if (modelBytes > MaxModelBytes && !ZoneActive)
        {
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in parts) used.Add(p.Path);
            var drop = new List<string>();
            foreach (var (k, m) in models) if (!used.Contains(k)) drop.Add(k);
            foreach (var k in drop) { if (models[k] is { } m) modelBytes -= m.Bytes; models.Remove(k); }
            if (drop.Count > 0) PruneCaches();
        }
        var missing = 0;
        var plateRead = 0; var plateOff = 0f;
        foreach (var p in parts)
        {
            if (!models.TryGetValue(p.Path, out var m)) { missing++; p.Radius = -1f; continue; }
            if (m == null) { p.Radius = 0f; continue; }
            if (p.Terrain && m.Radius > 0f) { plateRead++; plateOff += PlateOffCentre(m.Center, terrainHalf); }
            var M = World(p);
            p.Center = Vector3.Transform(m.Center, M);
            p.Radius = m.Radius * MathF.Max(MathF.Abs(p.Scale.X), MathF.Max(MathF.Abs(p.Scale.Y), MathF.Abs(p.Scale.Z)));
            p.Lampish = m.Lampish;
            p.Glows = PlaceGlows(m, M);
            if (p.Ptr != 0 && p.Radius > 0f) partSpheres[p.Ptr] = (p.Center, p.Radius);
        }
        TerrainRead = plateRead; TerrainOff = plateRead > 0 ? plateOff / plateRead : 0f;
        ModelsWanted = models.Count + queued.Count;
        var pgrid = new Dictionary<(int, int), List<int>>();
        var bigParts = new List<(int I, float Reach)>();
        unreadPlates.Clear();
        for (var pi = 0; pi < parts.Count; pi++)
        {
            var p = parts[pi];
            if (p.Terrain && p.Radius < 0f) { unreadPlates.Add(pi); continue; }
            var reach = MathF.Max(p.LayoutSphere, p.Radius > 0f ? Vector3.Distance(p.Pos, p.Center) + p.Radius : 0f);
            if (reach > GridCell) { bigParts.Add((pi, reach)); continue; }
            var c = Cell(p.Pos);
            if (!pgrid.TryGetValue(c, out var list)) pgrid[c] = list = new List<int>();
            list.Add(pi);
        }
        var mine = new List<int>();
        var lampLessNow = new HashSet<string>(StringComparer.Ordinal);
        var keptByGlow = 0;
        var keepByGlow = KeepByGlow && GlowOn;
        if (!keepByGlow || byGlowFor != ByGlowDist) { byGlowKeys.Clear(); byGlowFor = ByGlowDist; }
        var cands = new List<(LightRec L, float D)>();
        var waiting = 0;
        var glowed = 0;
        foreach (var l in lights)
        {
            mine.Clear();
            var cr = (int)MathF.Ceiling((l.NearR + LampSearch + GridCell) / GridCell);
            var lc = Cell(l.Pos);
            for (var cx = lc.Item1 - cr; cx <= lc.Item1 + cr; cx++)
                for (var cz = lc.Item2 - cr; cz <= lc.Item2 + cr; cz++)
                    if (pgrid.TryGetValue((cx, cz), out var list)) mine.AddRange(list);
            foreach (var (bi, br) in bigParts)
                if (Vector3.DistanceSquared(parts[bi].Pos, l.Pos) < Sq(br + l.NearR + LampSearch + 2f)) mine.Add(bi);
            var ready = true;
            if (missing > 0)
                foreach (var pi in mine)
                {
                    var p = parts[pi];
                    if (p.Radius < 0f && Vector3.DistanceSquared(l.Pos, p.Pos) < Sq(l.NearR + p.LayoutSphere + LampSearch)) { ready = false; break; }
                }
            if (ready && PlateUnreadNear(l.Pos, l.NearR + LampSearch)) ready = false;
            if (!ready) { l.Kind = Kind.None; l.Wanted = false; waiting++; if (lampLess.Contains(l.Key)) lampLessNow.Add(l.Key); continue; }
            Classify(parts, l, mine);
            if (l.Kind == Kind.AtLamp && Vector3.DistanceSquared(l.O0, l.Pos) > 0.0025f) glowed++;
            if (l.Kind == Kind.NoLamp && !moving.Contains(l.Ptr) && l.Shape >= 2 && l.Shape <= 5)
            {
                if (keepByGlow && (byGlowKeys.Contains(l.Key) || (ByGlow(l.Pos, glowAround, ByGlowDist) && byGlowKeys.Add(l.Key)))) keptByGlow++;
                else lampLessNow.Add(l.Key);
            }
            var eligible = l.Visible && l.Intensity > 0f && (l.Shape == (int)LightShape.PointLight || l.Shape == (int)LightShape.SpotLight)
                           && l.Range >= 0.5f && l.Range <= MaxRange && !moving.Contains(l.Ptr);
            var byKind = l.Kind switch
            {
                Kind.AtLamp or Kind.BesideLamp => true,
                Kind.Between => BetweenToo,
                Kind.NoLamp => NoLampToo,
                _ => false,
            };
            var want = eligible && l.Override != 2 && (l.Override == 1 || byKind);
            if (want && l.Override == 1 && !byKind) { l.Kind = Kind.NoLamp; l.Origins = 1; l.O0 = l.Pos; l.Fix0.Clear(); l.Clear = 0.15f; }
            var d = Near(l.Pos);
            var keep = current.Contains(l.Key) && d <= Reach + KeepExtra + l.Range;
            if (On && want && (d <= Reach + l.Range || keep)) cands.Add((l, current.Contains(l.Key) ? d - KeepExtra : d));
        }
        lampLess = lampLessNow;
        KeptByGlow = keptByGlow;
        var version = AddonMinor >= GlowAddonMinor ? 3u : AddonMinor >= CutAddonMinor ? 2u : 1u;
        var dyn = version == 3u && WorldRound && WorldDynamic;
        if (dyn) version = 4u;
        var tex = version >= 3u && WorldRound && WorldTextures && AddonMinor >= TexAddonMinor;
        if (tex) version = 5u;
        GlowFound = GlowSent = GlowCoveredCount = GlowDropped = GlowAhead = GlowDark = 0;
        var pools = AddonMinor >= PoolAddonMinor;
        if (pools)
        {
            cands.Sort((a, b) => a.D.CompareTo(b.D));
            if (cands.Count > MaxPlaced) cands.RemoveRange(MaxPlaced, cands.Count - MaxPlaced);
        }
        if (GlowOn && version >= 3u) cands.AddRange(GlowLamps(Near, pgrid, bigParts, missing, cone));
        else if (glowRows.Count > 0) { GlowOff = 0; Volatile.Write(ref glowRows, new List<GlowRow>()); }
        cands.Sort((a, b) => a.D.CompareTo(b.D));
        if (!pools && cands.Count > MaxBakes) cands.RemoveRange(MaxBakes, cands.Count - MaxBakes);
        Waiting = waiting;
        Glowed = glowed;
        foreach (var l in lights) l.Wanted = false;
        foreach (var (l, _) in cands) l.Wanted = true;
        Baked = 0;
        foreach (var (l, _) in cands) if (l.Kind != Kind.Glow) Baked++;
        lock (overlayLock)
        {
            overlay.Clear();
            foreach (var l in lights) overlay.Add((l.Pos, l.Kind, l.Wanted && !closedKeys.ContainsKey(l.Key), l.Override, l.O0, l.O1, l.Origins, l.Key));
        }
        var reading0 = missing > 0 ? $" Reading the models around you: {ModelsLoaded} of {ModelsWanted}; {waiting} light(s) waiting for theirs." : "";
        if (!Active)
        {
            foreach (var l in lights) l.Wanted = false;
            Baked = 0;
            Status = $"Sorting the lights only: {lampLess.Count} of {LightsNear} without a lamp." + reading0;
            return;
        }
        var cutNow = CutOuts && version >= 2u;
        var glowScale = GlowReachScale(GlowStrength);
        var terrainNow = (TerrainOn || WorldRound) && terrainPlates.Count > 0;
        var same = cands.Count == current.Count && (current.Count == 0 || (cutNow == writtenCut && version == writtenVersion && terrainNow == writtenTerrain
                   && (!GlowOn || (glowScale == writtenGlowScale && GlowFollowObject == writtenFollow))));
        if (same) foreach (var (l, _) in cands) if (!current.Contains(l.Key)) { same = false; break; }
        var worldReach = WorldReachEff;
        if (same && (current.Count > 0 || WorldRound || writtenWorld)
            && (ShapesRound != writtenShapes || WorldRound != writtenWorld || (WorldRound && worldReach != writtenWorldReach)
                || ((ShapesRound || WorldRound) && Vector3.Distance(camera, writtenShapesAt) >= ShapesMove)
                || ((ShapesRound || WorldRound) && missing < writtenMissing))) same = false;
        var dynSig = dyn ? DynamicSig(SelectDynamic(parts, models, writtenShapesAt, worldReach, MaxDynamic), parts) : 0UL;
        if (same && (dynSig != writtenDynSig || dyn != writtenDyn || (version >= 5u) != (writtenVersion >= 5u))) same = false;
        if (same && GlowOn && GlowFollowObject && Published && Environment.TickCount64 - lastWrite >= GlowRewriteMs)
            foreach (var (l, _) in cands)
                if (l.Kind == Kind.Glow && l.Glow != null && writtenGlowLum.TryGetValue(l.Key, out var wl) && GlowMoved(wl, Vector3.Dot(l.Glow.Power, LumW)))
                { same = false; break; }
        if (same && GlowOn)
            foreach (var (l, _) in cands)
                if (l.Kind == Kind.Glow && (writtenGlowUser.TryGetValue(l.Key, out var wu) ? wu : 1f) != l.UserScale) { same = false; break; }
        if (same && GlowOn)
            foreach (var (l, _) in cands)
                if (l.Kind == Kind.Glow && (writtenGlowHue.TryGetValue(l.Key, out var wh) ? wh : Vector3.Zero) != l.Hue) { same = false; break; }
        var reading = missing > 0 ? $" Reading the models around you: {ModelsLoaded} of {ModelsWanted}; {waiting} light(s) waiting for theirs." : "";
        if (same)
        {
            steady = missing == 0 && writing == null && Published;
            var placed = On ? (Published ? $"{Math.Max(0, Baked - ClosedIn + GlowClosedIn)} lamp(s) baked around you ({LightsNear} lights near, {Parts} parts, {models.Count} models)."
                                         : missing > 0 ? "" : "No lamps to bake here.") : "";
            Status = placed + reading
                     + (On && ClosedIn - GlowClosedIn > 0 ? $" {ClosedIn - GlowClosedIn} closed in by their surroundings left to the game." : "")
                     + (On && Moving > 0 ? $" {Moving} moving light(s) left out." : "")
                     + (On && MovingParts > 0 ? $" {MovingParts} moving part(s) cast no baked shadows." : "")
                     + (DynKeys.Length > 0 ? $" {DynKeys.Length} of them in the rays' world, where they are each frame." : "")
                     + (On && Glowed > 0 ? $" {Glowed} with their shadows from their lamp's glowing shade." : "")
                     + (Published && writtenCut ? $" {Masks} see-through texture(s) cut out{(CutDropped > 0 ? $" ({CutDropped} more mesh(es) past the limit cast nothing)" : "")}." : "")
                     + (CutOuts && version < 2u ? " Cut-outs need the ReShade add-on 1.11: they cast nothing." : "")
                     + (Published && writtenVersion >= 5u ? $" For the rays' hits: {TexSlices} colour map(s), {TexLooks} material(s), {TexMeshes} mesh(es) with one{(TexDropped > 0 ? $" ({TexDropped} past the limit keep their flat colour)" : "")}." : "")
                     + GlowStatus(version);
            return;
        }
        if (writing != null) return;
        if (missing > 0 && Published && Environment.TickCount64 - lastWrite < PartialWriteMs)
        {
            Status = $"{current.Count} lamp(s) baked around you." + reading + GlowStatus(version);
            return;
        }
        var bake = Build(parts, models, cands, cutNow, ShapesRound || WorldRound ? camera : null, WorldRound ? worldReach : ShapesReach,
                         dyn ? MaxDynamic : 0, tex, GlowOn);
        writtenDynSig = dyn ? DynamicSig(SelectDynamic(parts, models, camera, worldReach, MaxDynamic), parts) : 0UL;
        writtenDyn = dyn;
        writeDyn = new ulong[bake.Dynamics.Count];
        for (var di = 0; di < writeDyn.Length; di++) writeDyn[di] = bake.Dynamics[di].Key;
        writtenShapes = ShapesRound; writtenShapesAt = camera;
        writtenWorld = WorldRound; writtenWorldReach = worldReach;
        writtenMissing = missing;
        writeWorld = WorldRound; writeCentre = camera; writeReach = worldReach;
        current.Clear();
        foreach (var (l, _) in cands) current.Add(l.Key);
        writtenCut = cutNow; writtenVersion = version; writtenGlowScale = glowScale; writtenFollow = GlowFollowObject;
        writtenTerrain = terrainNow;
        writtenGlowLum.Clear();
        foreach (var (l, _) in cands) if (l.Kind == Kind.Glow && l.Glow != null) writtenGlowLum[l.Key] = Vector3.Dot(l.Glow.Power, LumW);
        writtenGlowUser.Clear();
        foreach (var (l, _) in cands) if (l.Kind == Kind.Glow && l.UserScale != 1f) writtenGlowUser[l.Key] = l.UserScale;
        writtenGlowHue.Clear();
        foreach (var (l, _) in cands) if (l.Kind == Kind.Glow && l.Hue != Vector3.Zero) writtenGlowHue[l.Key] = l.Hue;
        Masks = bake.Masks.Count; CutDropped = bake.CutDropped;
        TexSlices = bake.Slices.Count; TexLooks = bake.Looks.Count; TexDropped = bake.TexDropped;
        TexMeshes = 0;
        foreach (var lk in bake.MeshTex) if (lk != NoLook) TexMeshes++;
        gameDir ??= GameDir();
        var slot = Seq > 0 ? 1 - Slot : 0;
        writeSlot = slot;
        var file = slot == 0 ? "bake-A.bin" : "bake-B.bin";
        var path = Path.Combine(gameDir, "Lightwarden-lampbake", file);
        var data = AddonReadsData ? LwData.Folder : "";
        var dataPath = data.Length > 0 ? Path.Combine(data, "lampbake", file) : "";
        writeTriedData = dataPath.Length > 0;
        writeGen = gen; writeZone = zone; writeLooks = readLooks;
        var seq = Seq + 1;
        writeSeq = seq;
        var territory = zone;
        writing = Task.Run(() =>
        {
            var res = new WriteResult();
            DropClosedIn(bake, res.Closed);
            foreach (var k in res.Closed) if (k.StartsWith("g:", StringComparison.Ordinal)) res.GlowClosedIn++;
            foreach (var l in bake.Lamps) if (l.Kind == Kind.Glow) res.GlowInFile++;
            if (dataPath.Length > 0)
            {
                var e = Write(dataPath, bake, territory, seq, version);
                if (e.Length == 0) { res.InData = true; return res; }
                if (!dataRefusedLogged) { dataRefusedLogged = true; Plugin.Log.Warning($"Lightwarden: the lamp bake's file couldn't be written in {dataPath} ({e}): next to the game instead."); }
                var g = Write(path, bake, territory, seq, version);
                res.Error = g.Length == 0 ? "" : e + " (and next to the game: " + g + ")";
                return res;
            }
            res.Error = Write(path, bake, territory, seq, version);
            return res;
        });
        Status = $"Writing {cands.Count} lamp(s) for the add-on..." + reading;
    }

    private List<(LightRec L, float D)> GlowLamps(Func<Vector3, float> near, Dictionary<(int, int), List<int>> pgrid, List<(int I, float Reach)> bigParts, int missing,
                                                  ViewCone? cone)
    {
        var foundNow = new List<LightRec>();
        var seenKeys = glowSeenKeys;
        var now = Environment.TickCount64;
        if (glowPeak.Count > 0 && (glowPeak.Count > 8192 || now - glowPeakPruned > 60000))
        {
            glowPeakPruned = now;
            var old = new List<(nint, int)>();
            foreach (var (k, e) in glowPeak) if (now - e.Seen > 60000) old.Add(k);
            foreach (var k in old) glowPeak.Remove(k);
        }
        Func<PartRec, int, GlowLamp, Vector3>? glowOf = !GlowFollowObject ? null : (p, piece, g) => HeldPower(glowPeak, p, piece, g, now);
        var rows = new List<GlowRow>();
        if (!WindowTakesLights || glowHueFor != ByGlowDist) { glowHueKept.Clear(); glowHueFor = ByGlowDist; }
        var found = GlowLampsFrom(parts, models, lights, near, MathF.Max(GlowWithin, 1f), GlowSkipLit,
            missing > 0 ? (c, reach) => PartsRead(c, reach, pgrid, bigParts) : null, out var counts, GlowReachScale(GlowStrength),
            current.Contains, seenKeys.Contains, foundNow, Math.Clamp(GlowCap, 1, MaxGlowLamps), cone, glowOf, GlowUserScale, rows,
            WindowTakesLights ? windowHueOf ??= WindowHueOf : null, GlowPeakCap, GlowEmberScale);
        var tinted = 0;
        foreach (var (l, _) in found) if (l.Hue != Vector3.Zero) tinted++;
        GlowTinted = tinted;
        rows.Sort((a, b) => a.Dist.CompareTo(b.Dist));
        var off = 0;
        foreach (var r in rows) if (r.State == GlowState.Off) off++;
        GlowOff = off;
        Volatile.Write(ref glowRows, rows);
        glowAround = foundNow;
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var l in foundNow) keys.Add(l.Key);
        glowSeenKeys = keys;
        GlowFound = counts.Found; GlowCoveredCount = counts.Covered; GlowDropped = counts.Dropped; GlowSent = found.Count; GlowAhead = counts.Ahead;
        GlowDark = counts.Dark;
        return found;
    }

    private Func<string, Vector3, float, Vector3?>? windowHueOf;
    private Vector3? WindowHueOf(string key, Vector3 centre, float reach)
    {
        var h = HueByLights(centre, MathF.Min(ByGlowDist, reach), lights, moving);
        var had = glowHueKept.TryGetValue(key, out var was);
        if (h is { } v) { v = had ? HoldHue(was, v) : v; glowHueKept[key] = v; return v; }
        return had ? was : null;
    }

    internal static List<(LightRec L, float D)> GlowLampsFrom(List<PartRec> parts, Dictionary<string, ModelData?> models, List<LightRec> lights,
        Func<Vector3, float> near, float reachAround, bool skipLit, Func<Vector3, float, bool>? ready, out (int Found, int Covered, int Dropped, int Ahead, int Dark) counts,
        float reachScale = 1f, Func<string, bool>? kept = null, Func<string, bool>? seenBefore = null, List<LightRec>? foundOut = null,
        int cap = MaxGlowLamps, ViewCone? cone = null, Func<PartRec, int, GlowLamp, Vector3>? glowOf = null,
        Func<string, bool, float>? userScale = null, List<GlowRow>? rowsOut = null, Func<string, Vector3, float, Vector3?>? windowHue = null,
        float peakCap = 0f, float emberScale = 1f)
    {
        counts = (0, 0, 0, 0, 0);
        var rowOf = rowsOut != null ? new Dictionary<string, GlowRow>(StringComparer.Ordinal) : null;
        var darkRows = rowsOut != null ? new Dictionary<string, GlowRow>(StringComparer.Ordinal) : null;
        var share = cone != null ? ConeShare : 1f;
        var outer = reachAround / share;
        var keepRank = KeepExtra * share;
        var lit = new List<Vector3>();
        if (skipLit)
            foreach (var l in lights)
                if (l.Visible && l.GameIntensity > 0f && l.Kind is Kind.AtLamp or Kind.BesideLamp or Kind.Between)
                {
                    lit.Add(l.O0);
                    if (l.Origins > 1) lit.Add(l.O1);
                }
        var found = new List<(LightRec L, float D)>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var darkSeen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var p in parts)
        {
            if (p.Radius <= 0f || !models.TryGetValue(p.Path, out var m) || m == null || m.Lamps.Count == 0) continue;
            if (near(p.Center) > outer + p.Radius + GlowReachMax + (kept != null ? KeepExtra : 0f)) continue;
            var M = World(p);
            for (var pi = 0; pi < m.Lamps.Count; pi++)
            {
                var g = PlaceLamp(m.Lamps[pi], M, p.Scale);
                if (!float.IsFinite(g.Center.X + g.Center.Y + g.Center.Z + g.Radius)) continue;
                var gi = g;
                if (glowOf != null)
                {
                    var gp = glowOf(p, pi, g);
                    if (gp != g.Power)
                        gi = new GlowLamp { Center = g.Center, Power = gp, Dir = g.Dir, Area = g.Area, Radius = g.Radius, White = g.White,
                                            Material = g.Material, Window = g.Window };
                }
                var glowsNow = GlowPeak(gi) * MathF.Max(reachScale, 1f) >= GlowMinIntensity;
                if (!glowsNow && !(GlowPeak(g) * MathF.Max(reachScale, 1f) >= GlowMinIntensity)) continue;
                var key = string.Format(CultureInfo.InvariantCulture, "g:{0:0.0},{1:0.0},{2:0.0}", g.Center.X, g.Center.Y, g.Center.Z);
                var window = m.Window || g.Window;
                var mul = userScale != null ? userScale(key, window) : 1f;
                if (!(mul >= 0f) || !float.IsFinite(mul)) mul = 1f;
                var ember = !window && EmberGlow(gi.Power.LengthSquared() > 0f ? gi.Power : g.Power);
                if (ember && emberScale != 1f && emberScale >= 0f && float.IsFinite(emberScale)) mul *= emberScale;
                var uncapped = mul;
                mul = GlowCapScale(GlowPeak(gi), mul, peakCap);
                var reach = GlowLampReach(GlowPeak(gi) > GlowPeak(g) ? gi : g, mul > 1f ? reachScale * GlowReachScale(mul) : reachScale);
                var d = near(g.Center);
                var isKept = kept != null && kept(key);
                var past = d - reach;
                var rank = past > 0f && cone != null ? past * cone.Share(g.Center, reach) : past;
                if (isKept ? past > outer + KeepExtra : rank > reachAround) continue;
                GlowRow? row = rowsOut == null ? null : new GlowRow
                {
                    Key = key, Path = p.Path, Material = g.Material, Piece = pi, Pos = g.Center, Window = window, Peak = GlowPeak(gi), Reach = reach,
                    Dist = d, Scale = mul, Capped = mul < uncapped, Ember = ember, Colour = GlowColourOf(gi.Power.LengthSquared() > 0f ? gi.Power : g.Power),
                };
                if (!glowsNow)
                {
                    darkSeen.Add(key);
                    if (row != null) { row.State = GlowState.Dark; darkRows![key] = row; }
                    continue;
                }
                if (!seen.Add(key)) continue;
                counts.Found++;
                foundOut?.Add(new LightRec { Key = key, Pos = g.Center, Range = reach, NearR = reach, Kind = Kind.Glow });
                if (row != null) { rowsOut!.Add(row); rowOf![key] = row; }
                if (mul == 0f) { if (row != null) row.State = GlowState.Off; continue; }
                var covered = false;
                foreach (var o in lit)
                    if (Vector3.Distance(o, g.Center) <= g.Radius + GlowCovered) { covered = true; break; }
                if (covered) { counts.Covered++; if (row != null) row.State = GlowState.Covered; continue; }
                if (seenBefore != null && !seenBefore(key)) { if (row != null) row.State = GlowState.New; continue; }
                if (ready != null && !ready(g.Center, reach)) { if (row != null) row.State = GlowState.Reading; continue; }
                var hue = window && windowHue != null ? windowHue(key, g.Center, reach) ?? Vector3.Zero : Vector3.Zero;
                if (row != null) row.Hue = hue;
                var sent = mul == 1f && hue == Vector3.Zero ? gi : new GlowLamp
                {
                    Center = gi.Center, Power = WithHue(gi.Power, hue) * mul, Dir = gi.Dir, Area = gi.Area, Radius = gi.Radius, White = gi.White * mul,
                    Material = gi.Material, Window = gi.Window,
                };
                found.Add((new LightRec
                {
                    Key = key, Pos = g.Center, Range = reach, Intensity = 1f, Shape = 0, Visible = true, Kind = Kind.Glow,
                    Origins = 1, O0 = g.Center, O1 = g.Center, Clear = g.Radius * 1.05f + 0.03f, NearR = reach, Glow = sent, Wanted = true,
                    UserScale = mul, Hue = hue,
                }, isKept ? (past > 0f ? past * share : past) - keepRank : rank));
            }
        }
        foreach (var k in darkSeen) if (!seen.Contains(k)) counts.Dark++;
        found.Sort((a, b) => a.D.CompareTo(b.D));
        if (found.Count > cap)
        {
            counts.Dropped = found.Count - cap;
            if (rowOf != null)
                for (var k = cap; k < found.Count; k++) if (rowOf.TryGetValue(found[k].L.Key, out var pr)) pr.State = GlowState.PastCap;
            found.RemoveRange(cap, found.Count - cap);
        }
        if (rowsOut != null)
            foreach (var (k, dr) in darkRows!) if (!seen.Contains(k)) rowsOut.Add(dr);
        if (cone != null)
            foreach (var (l, _) in found)
                if (near(l.Pos) - l.Range > reachAround && cone.Share(l.Pos, l.Range) < 1f) counts.Ahead++;
        return found;
    }

    /// <summary>What became of a lamp made from a glowing part at the last scan, in words.</summary>
    public static string GlowStateText(GlowState s, bool closedIn) => s switch
    {
        GlowState.Sent => closedIn ? "closed in by the shapes round it: lights nothing" : "lighting",
        GlowState.Covered => "left to its own placed light",
        GlowState.New => "new: taken at the next scan",
        GlowState.Reading => "waiting for the shapes round it to be read",
        GlowState.PastCap => "past the number of lamps kept",
        GlowState.Dark => "dark: the game has its glow off",
        GlowState.Off => "off: at strength 0",
        _ => "?",
    };

    /// <summary>A lamp of the lamps' own light left out of the last file because it's closed in.</summary>
    public bool GlowClosedInNow(string key) => closedKeys.ContainsKey(key);

    private string GlowStatus(uint version)
    {
        if (!GlowOn) return "";
        if (version < 3u) return " The lamps' own light needs the ReShade add-on 1.12.";
        var more = new List<string>();
        if (GlowCoveredCount > 0) more.Add($"{GlowCoveredCount} lit by their own placed light, left to it");
        if (GlowDark > 0) more.Add($"{GlowDark} dark (the game has their glow off: a fire that's out, a lamp switched off)");
        if (GlowOff > 0) more.Add($"{GlowOff} at strength 0 (yours: the lamp's own, or window glass's)");
        if (GlowAhead > 0) more.Add($"{GlowAhead} ahead of you, from past \"Lamps within\"");
        if (GlowDropped > 0) more.Add($"{GlowDropped} past the {Math.Clamp(GlowCap, 1, MaxGlowLamps)} kept");
        if (GlowClosedIn > 0) more.Add($"{GlowClosedIn} closed in");
        if (MovingParts > 0) more.Add($"{MovingParts} moving part(s) casting no shadows");
        return $" The lamps' own light: {GlowInFile} lamp(s) lighting the room from their glow ({GlowFound} glowing piece(s) near you"
               + (more.Count > 0 ? "; " + string.Join("; ", more) : "") + ").";
    }

    private bool PlateUnreadNear(Vector3 c, float reach)
    {
        foreach (var pi in unreadPlates)
            if (PlateDistXZ(c.X, c.Z, parts[pi].Pos.X, parts[pi].Pos.Z, terrainHalf) <= reach) return true;
        return false;
    }

    private bool PartsRead(Vector3 c, float reach, Dictionary<(int, int), List<int>> pgrid, List<(int I, float Reach)> bigParts)
    {
        var cr = (int)MathF.Ceiling((reach + GridCell) / GridCell);
        var lc = Cell(c);
        for (var cx = lc.Item1 - cr; cx <= lc.Item1 + cr; cx++)
            for (var cz = lc.Item2 - cr; cz <= lc.Item2 + cr; cz++)
                if (pgrid.TryGetValue((cx, cz), out var list))
                    foreach (var pi in list)
                    {
                        var p = parts[pi];
                        if (p.Radius < 0f && Vector3.DistanceSquared(c, p.Pos) < Sq(reach + p.LayoutSphere)) return false;
                    }
        foreach (var (bi, br) in bigParts)
        {
            var p = parts[bi];
            if (p.Radius < 0f && Vector3.DistanceSquared(c, p.Pos) < Sq(reach + br)) return false;
        }
        if (PlateUnreadNear(c, reach)) return false;
        return true;
    }

    private static float Sq(float v) => v * v;
    private const float GridCell = 16f;
    private static (int, int) Cell(Vector3 p) => ((int)MathF.Floor(p.X / GridCell), (int)MathF.Floor(p.Z / GridCell));

    internal static float NearRFor(bool on, int shape, float range, float d, float scanReach, float maxRange) =>
        on && (shape == (int)LightShape.PointLight || shape == (int)LightShape.SpotLight) && range <= maxRange && d <= scanReach + range
            ? range : SortNear;

    internal sealed class ViewCone
    {
        public readonly Vector3 Eye, Fwd;
        public readonly float Half;
        public ViewCone(Vector3 eye, Vector3 fwd, float half) { Eye = eye; Fwd = fwd; Half = half; }

        public static ViewCone? From(Vector3 camera, Vector3 lookAt, float fov, float aspect)
        {
            var f = lookAt - camera;
            var l = f.Length();
            if (!(l > 1e-3f) || !float.IsFinite(l) || !(fov > 0.01f) || !(fov < 3f) || !(aspect > 0.1f) || !(aspect < 10f)) return null;
            var half = MathF.Atan(MathF.Tan(fov * 0.5f) * MathF.Sqrt(1f + aspect * aspect)) + ConeMargin;
            return new ViewCone(camera, f / l, Math.Clamp(half, 20f * MathF.PI / 180f, 86f * MathF.PI / 180f));
        }

        public float Past(Vector3 c, float r)
        {
            var v = c - Eye;
            var d = v.Length();
            if (!(d > r) || d < 1e-4f) return -1f;
            var a = MathF.Acos(Math.Clamp(Vector3.Dot(v, Fwd) / d, -1f, 1f));
            return a - MathF.Asin(MathF.Min(1f, r / d)) - Half;
        }

        public float Share(Vector3 c, float reach)
        {
            var p = Past(c, reach);
            return p <= 0f ? ConeShare : p >= ConeSoft ? 1f : ConeShare + (1f - ConeShare) * (p / ConeSoft);
        }

        public bool Holds(Vector3 pos, float sphere, float length) =>
            Vector3.DistanceSquared(pos, Eye) <= Sq(length + sphere) && Past(pos, sphere + GlowReachMax) < ConeSoft;
    }

    internal sealed class NearLights
    {
        private const float Coarse = 64f;
        private const float WideReach = 2048f;
        private const float BigSphere = 4096f;
        private readonly List<LightRec> lights;
        private readonly List<int> wide = new();
        private readonly HashSet<(int, int)> hot = new();
        private readonly Dictionary<(int, int), List<int>> grid = new();
        private readonly float maxR;

        public NearLights(List<LightRec> lights)
        {
            this.lights = lights;
            for (var li = 0; li < lights.Count; li++)
            {
                var l = lights[li];
                var e = l.NearR + LampSearch;
                if (!(e <= WideReach)) { wide.Add(li); continue; }
                maxR = MathF.Max(maxR, e);
                int x0 = CoarseOf(l.Pos.X - e), x1 = CoarseOf(l.Pos.X + e), z0 = CoarseOf(l.Pos.Z - e), z1 = CoarseOf(l.Pos.Z + e);
                for (var cx = x0; cx <= x1; cx++)
                    for (var cz = z0; cz <= z1; cz++) hot.Add((cx, cz));
                var c = Cell(l.Pos);
                if (!grid.TryGetValue(c, out var list)) grid[c] = list = new List<int>();
                list.Add(li);
            }
        }

        private static int CoarseOf(float v) => (int)MathF.Floor(v / Coarse);

        private bool Reaches(int li, Vector3 pos, float sphere)
        {
            var l = lights[li];
            return Vector3.DistanceSquared(l.Pos, pos) < Sq(l.NearR + sphere + LampSearch);
        }

        public bool Near(Vector3 pos, float sphere)
        {
            foreach (var li in wide) if (Reaches(li, pos, sphere)) return true;
            if (lights.Count == wide.Count) return false;
            if (sphere < BigSphere)
            {
                int x0 = CoarseOf(pos.X - sphere), x1 = CoarseOf(pos.X + sphere), z0 = CoarseOf(pos.Z - sphere), z1 = CoarseOf(pos.Z + sphere);
                if ((x1 - x0 + 1) * (z1 - z0 + 1) <= hot.Count)
                {
                    var any = false;
                    for (var cx = x0; cx <= x1 && !any; cx++)
                        for (var cz = z0; cz <= z1 && !any; cz++)
                            if (hot.Contains((cx, cz))) any = true;
                    if (!any) return false;
                }
                var cr = (int)MathF.Ceiling((sphere + maxR) / GridCell);
                if ((2 * cr + 1) * (2 * cr + 1) <= lights.Count)
                {
                    var pc = Cell(pos);
                    for (var cx = pc.Item1 - cr; cx <= pc.Item1 + cr; cx++)
                        for (var cz = pc.Item2 - cr; cz <= pc.Item2 + cr; cz++)
                            if (grid.TryGetValue((cx, cz), out var list))
                                foreach (var li in list)
                                    if (Reaches(li, pos, sphere)) return true;
                    return false;
                }
            }
            for (var li = 0; li < lights.Count; li++)
                if (Reaches(li, pos, sphere)) return true;
            return false;
        }
    }

    internal static bool PoseFor(Dictionary<nint, PartPose> poses, nint id, string path, ref Vector3 pos, ref Quaternion rot, ref Vector3 scale, long now)
    {
        if (!poses.TryGetValue(id, out var r) || !string.Equals(r.Path, path, StringComparison.OrdinalIgnoreCase) || !(Vector3.DistanceSquared(r.LastPos, pos) <= MovedJump * MovedJump))
        {
            poses[id] = new PartPose { Path = path, Pos = pos, Rot = rot, Scale = scale, LastPos = pos, LastRot = rot, LastScale = scale };
            return false;
        }
        var dq = MathF.Max(MathF.Max(MathF.Abs(r.LastRot.X - rot.X), MathF.Abs(r.LastRot.Y - rot.Y)), MathF.Max(MathF.Abs(r.LastRot.Z - rot.Z), MathF.Abs(r.LastRot.W - rot.W)));
        var moved = Vector3.DistanceSquared(r.LastPos, pos) > MovedPos * MovedPos || dq > MovedRot || Vector3.DistanceSquared(r.LastScale, scale) > MovedScale * MovedScale;
        r.LastPos = pos; r.LastRot = rot; r.LastScale = scale;
        if (moved) r.MovedAt = now;
        else if (r.MovedAt != 0 && now - r.MovedAt >= MovingSettleMs) r.MovedAt = 0;
        if (r.MovedAt == 0) { r.Pos = pos; r.Rot = rot; r.Scale = scale; return false; }
        pos = r.Pos; rot = r.Rot; scale = r.Scale;
        return true;
    }

    internal static Matrix4x4 World(PartRec p) =>
        Matrix4x4.CreateScale(p.Scale) * Matrix4x4.CreateFromQuaternion(p.Rot) * Matrix4x4.CreateTranslation(p.Pos);
    internal static Matrix4x4 WorldLive(PartRec p) =>
        Matrix4x4.CreateScale(p.LiveScale) * Matrix4x4.CreateFromQuaternion(p.LiveRot) * Matrix4x4.CreateTranslation(p.LivePos);

    internal static List<int> SelectDynamic(List<PartRec> parts, Dictionary<string, ModelData?> models, Vector3 at, float reach, int max)
    {
        var found = new List<(int I, float D)>();
        for (var i = 0; i < parts.Count; i++)
        {
            var p = parts[i];
            if (!p.Moving || p.Terrain || p.LayoutKey == 0 || p.Radius <= 0f || !models.TryGetValue(p.Path, out var md) || md == null || md.Meshes.Count == 0) continue;
            var d = Vector3.Distance(p.Center, at);
            if (d < reach + p.Radius) found.Add((i, d));
        }
        found.Sort((x, y) => x.D != y.D ? x.D.CompareTo(y.D) : parts[x.I].LayoutKey.CompareTo(parts[y.I].LayoutKey));
        var list = new List<int>(Math.Min(found.Count, max));
        for (var k = 0; k < found.Count && k < max; k++) list.Add(found[k].I);
        return list;
    }
    internal static ulong DynamicSig(List<int> picked, List<PartRec> parts)
    {
        var keys = new ulong[picked.Count];
        for (var k = 0; k < keys.Length; k++) keys[k] = parts[picked[k]].LayoutKey;
        Array.Sort(keys);
        var h = 1469598103934665603UL;
        foreach (var key in keys) { h ^= key; h *= 1099511628211UL; }
        return keys.Length == 0 ? 0UL : h | 1UL;
    }

    /// <summary>(ray tracing, moving scenery) Framework thread, every frame.</summary>
    public int DynamicPoses(uint traced, Span<float> rows, out ulong valid, out uint fileSeq)
    {
        valid = 0UL;
        var keys = DynKeys;
        fileSeq = Seq;
        if (traced != 0u && traced != Seq)
            foreach (var f in dynFiles)
                if (f.Keys != null && f.Seq == traced) { keys = f.Keys; fileSeq = traced; break; }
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
            Quaternion rot = g->Rotation;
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

    internal static void Classify(List<PartRec> parts, LightRec l, List<int>? only = null)
    {
        l.Fix0.Clear(); l.Fix1.Clear();
        l.Origins = 1; l.O0 = l.Pos; l.O1 = l.Pos; l.Clear = 0.15f; l.Kind = Kind.NoLamp;
        var n = only?.Count ?? parts.Count;
        for (var k = 0; k < n; k++)
        {
            var i = only?[k] ?? k;
            var p = parts[i];
            if (p.Radius <= 0f || p.Radius > (p.Lampish ? LampFixtureMax : SmallPart)) continue;
            if (Vector3.Distance(p.Center, l.Pos) <= p.Radius + FixtureGap) l.Fix0.Add(i);
        }
        if (l.Fix0.Count > 0)
        {
            l.Kind = Kind.AtLamp; l.Clear = 0.05f;
            var glowD = float.MaxValue; var glowAt = l.Pos;
            foreach (var i in l.Fix0)
            {
                var gl = parts[i].Glows;
                if (gl == null) continue;
                foreach (var c in gl) { var d = Vector3.Distance(c, l.Pos); if (d < glowD) { glowD = d; glowAt = c; } }
            }
            if (glowD <= GlowReach) { l.O0 = glowAt; l.O1 = glowAt; }
            return;
        }
        var lamps = new List<(int I, float D)>();
        for (var k = 0; k < n; k++)
        {
            var i = only?[k] ?? k;
            var p = parts[i];
            if (!p.Lampish || p.Radius <= 0f || p.Radius > SmallPart * 2f) continue;
            var d = Vector3.Distance(Horizontal(p.Center), Horizontal(l.Pos));
            if (d <= LampSearch && MathF.Abs(p.Center.Y - l.Pos.Y) <= p.Radius + 1.5f) lamps.Add((i, d));
        }
        if (lamps.Count == 0) return;
        lamps.Sort((a, b) => a.D.CompareTo(b.D));
        for (var a = 0; a < lamps.Count; a++)
            for (var b = a + 1; b < lamps.Count; b++)
            {
                var va = Horizontal(parts[lamps[a].I].Center - l.Pos);
                var vb = Horizontal(parts[lamps[b].I].Center - l.Pos);
                var la = va.Length(); var lbn = vb.Length();
                if (la < 0.2f || lbn < 0.2f) continue;
                if (Vector3.Dot(va, vb) / (la * lbn) > -0.5f) continue;
                l.Kind = Kind.Between; l.Origins = 2;
                l.O0 = OriginIn(parts[lamps[a].I], l.Pos); l.O1 = OriginIn(parts[lamps[b].I], l.Pos);
                l.Fix0.Add(lamps[a].I); l.Fix1.Add(lamps[b].I); l.Clear = 0.05f;
                return;
            }
        if (lamps[0].D <= BesideLamp)
        {
            l.Kind = Kind.BesideLamp; l.O0 = OriginIn(parts[lamps[0].I], l.Pos); l.Fix0.Add(lamps[0].I); l.Clear = 0.05f;
        }
    }

    private static Vector3 Horizontal(Vector3 v) => new(v.X, 0f, v.Z);

    internal static Vector3 OriginIn(PartRec p, Vector3 light)
    {
        if (p.Glows is { Count: > 0 } g)
        {
            var best = g[0]; var bd = Vector3.DistanceSquared(best, light);
            for (var k = 1; k < g.Count; k++) { var d = Vector3.DistanceSquared(g[k], light); if (d < bd) { bd = d; best = g[k]; } }
            return best;
        }
        var y = Math.Clamp(light.Y, p.Center.Y - p.Radius * 0.9f, p.Center.Y + p.Radius * 0.9f);
        return new Vector3(p.Center.X, y, p.Center.Z);
    }

    internal static List<Vector3>? PlaceGlows(ModelData m, Matrix4x4 M)
    {
        if (m.Glows.Count == 0) return null;
        var g = new List<Vector3>(m.Glows.Count);
        foreach (var c in m.Glows) g.Add(Vector3.Transform(c, M));
        return g;
    }

    private void TakeRead()
    {
        while (readDone.TryDequeue(out var r))
        {
            if (r.Gen != gen) continue;
            queued.Remove(r.Path);
            models[r.Path] = r.Md;
            if (r.Md == null) ModelsFailed++; else { ModelsLoaded++; modelBytes += r.Md.Bytes; }
        }
    }

    private void StartReader(IDataManager data)
    {
        if (stopping || toRead.IsEmpty || (reader != null && !reader.IsCompleted)) return;
        reader = Task.Run(() =>
        {
            while (!stopping && toRead.TryDequeue(out var item))
            {
                if (item.Gen != gen) continue;
                ModelData? md = null;
                try { md = Read(data, item.Path); }
                catch (Exception ex) { Plugin.Log.Debug($"Lightwarden: the lamp bake couldn't read {item.Path}: {ex.Message}"); md = null; }
                readDone.Enqueue((item.Gen, item.Path, md));
            }
        });
    }

    /// <summary>Unloading: the worker and a write under way finished (a few seconds at most).</summary>
    public void Stop()
    {
        stopping = true;
        try { reader?.Wait(3000); } catch { }
        try { writing?.Wait(3000); } catch { }
    }

    private ModelData? Read(IDataManager data, string path)
    {
        var mdl = data.GetFile<MdlFile>(path);
        if (mdl == null) return null;
        return ReadModel(mdl, path, m => MaterialCast(data, m), readLooks ? m => MaterialLook(data, m) : null);
    }

    internal static ModelData ReadModel(MdlFile mdl, string path, Func<Material?, MeshCast> cast, Func<Material?, MatLook?>? look = null)
    {
        var model = new Model(mdl, Model.ModelLod.High, 1);
        var md = new ModelData { Lampish = IsLampish(path), Looked = look != null, Window = WindowName(path) };
        var min = new Vector3(float.MaxValue); var max = new Vector3(float.MinValue);
        var maskSeen = new HashSet<MaskData>(ReferenceEqualityComparer.Instance);
        var plateHasGround = false;
        if (IsPlate(path))
            foreach (var mesh in model.Meshes)
                if (mesh?.Types != null && mesh.Vertices != null && mesh.Indices != null && mesh.Indices.Length >= 3)
                    foreach (var t in mesh.Types) if (t is Mesh.MeshType.Main) plateHasGround = true;
        foreach (var mesh in model.Meshes)
        {
            if (mesh == null || mesh.Vertices == null || mesh.Indices == null || mesh.Indices.Length < 3) continue;
            var skip = false;
            var glowOk = true;
            bool isGround = false, isStandIn = false;
            if (mesh.Types != null)
                foreach (var t in mesh.Types)
                {
                    if (t is Mesh.MeshType.Main) isGround = true;
                    if (t is Mesh.MeshType.Shadow or Mesh.MeshType.TerrainShadow) isStandIn = true;
                    if (t is Mesh.MeshType.Water or Mesh.MeshType.VerticalFog or Mesh.MeshType.LightShaft or Mesh.MeshType.Glass) skip = true;
                    if (t is Mesh.MeshType.Water or Mesh.MeshType.VerticalFog or Mesh.MeshType.LightShaft or Mesh.MeshType.Shadow) glowOk = false;
                }
            if (glowOk && GlowingMaterial(mesh.Material)) AddGlows(md, mesh);
            var lk = look?.Invoke(mesh.Material);
            if (glowOk && lk != null && lk.Glows)
            {
                var before = md.Lamps.Count;
                GlowLampsOf(mesh, lk, md.Lamps);
                var mat = FileName(mesh.Material?.ResolvedPath ?? mesh.Material?.MaterialPath);
                var win = WindowName(mat);
                for (var li = before; li < md.Lamps.Count; li++) { md.Lamps[li].Material = mat; md.Lamps[li].Window = win; }
            }
            if (skip || PlateLeavesOut(plateHasGround, isGround, isStandIn)) continue;
            var how = cast(mesh.Material);
            if (how.Kind == CastKind.None) continue;
            var nv = mesh.Vertices.Length;
            float[]? uv = null;
            if (how.Kind == CastKind.CutOut)
            {
                uv = how.Mask == null ? null : ScaledUvs(mesh.Vertices, how.UvScale);
                if (uv == null) continue;
            }
            float[]? tuv = null;
            if (lk?.Tex != null) tuv = uv ?? ScaledUvs(mesh.Vertices, lk.ColorUv);
            var pos = new float[nv * 3];
            for (var v = 0; v < nv; v++)
            {
                var p = mesh.Vertices[v].Position ?? Vector4.Zero;
                pos[v * 3] = p.X; pos[v * 3 + 1] = p.Y; pos[v * 3 + 2] = p.Z;
                var q = new Vector3(p.X, p.Y, p.Z);
                min = Vector3.Min(min, q); max = Vector3.Max(max, q);
            }
            var idx = new uint[mesh.Indices.Length - mesh.Indices.Length % 3];
            for (var k = 0; k < idx.Length; k++)
            {
                var i = mesh.Indices[k];
                idx[k] = i < nv ? i : 0u;
            }
            md.Meshes.Add(new MeshData
            {
                Pos = pos, Idx = idx, Uv = uv, Mask = uv != null ? how.Mask : null, Threshold = how.Threshold, Address = how.Address,
                Albedo = lk != null ? MeshAlbedo(mesh, lk) : new Vector3(GlowAlbedoDefault), Emits = lk != null && lk.Glows,
                Look = tuv != null ? lk : null, TexUv = tuv,
            });
            md.Bytes += pos.Length * 4L + idx.Length * 4L + (uv?.Length ?? 0) * 4L + (tuv != null && !ReferenceEquals(tuv, uv) ? tuv.Length * 4L : 0L);
            if (uv != null && maskSeen.Add(how.Mask!)) md.Bytes += how.Mask!.A.Length;
        }
        if (md.Lamps.Count > 1) MergeGlowLamps(md.Lamps);
        if (md.Meshes.Count == 0)
        {
            if (md.Lamps.Count == 0) { md.Center = Vector3.Zero; md.Radius = 0f; return md; }
            var lmn = new Vector3(float.MaxValue); var lmx = new Vector3(float.MinValue);
            foreach (var l in md.Lamps) { lmn = Vector3.Min(lmn, l.Center - new Vector3(l.Radius)); lmx = Vector3.Max(lmx, l.Center + new Vector3(l.Radius)); }
            md.Center = (lmn + lmx) * 0.5f;
            md.Radius = Vector3.Distance(lmx, md.Center);
            return md;
        }
        md.Center = (min + max) * 0.5f;
        md.Radius = Vector3.Distance(max, md.Center);
        return md;
    }

    internal static void MergeGlowLamps(List<GlowLamp> lamps)
    {
        for (var merged = true; merged && lamps.Count > 1;)
        {
            merged = false;
            for (var i = 0; i < lamps.Count && !merged; i++)
                for (var j = i + 1; j < lamps.Count && !merged; j++)
                {
                    var a = lamps[i]; var b = lamps[j];
                    if (!(Vector3.Distance(a.Center, b.Center) <= MathF.Max(a.Radius, b.Radius))) continue;
                    var wa = Vector3.Dot(a.Power, LumW); var wb = Vector3.Dot(b.Power, LumW);
                    var w = wa + wb;
                    if (!(w > 0f)) continue;
                    var c = (a.Center * wa + b.Center * wb) / w;
                    var dir = (a.Dir * wa + b.Dir * wb) / w;
                    if (dir.Length() > 1f) dir = Vector3.Normalize(dir);
                    var r = MathF.Max(Vector3.Distance(a.Center, c) + a.Radius, Vector3.Distance(b.Center, c) + b.Radius);
                    var top = wa >= wb ? a : b;
                    lamps[i] = new GlowLamp { Center = c, Power = a.Power + b.Power, Dir = dir, Area = a.Area + b.Area, Radius = r, White = a.White + b.White,
                                              Material = top.Material, Window = top.Window };
                    lamps.RemoveAt(j);
                    merged = true;
                }
        }
    }

    private static readonly HashSet<string> NotWindowWords = new(StringComparer.Ordinal) { "wing", "wine", "wide", "wink" };
    internal static bool WindowName(string? p)
    {
        var name = FileName(p);
        if (name.Length == 0) return false;
        foreach (var word in name.Split('_'))
        {
            var n = 0;
            while (n < word.Length && word[n] >= 'a' && word[n] <= 'z') n++;
            if (n == 0) continue;
            var w = word[..n];
            if (w == "window" || w == "mado") return true;
            if (w == "wind") { if (n < word.Length && word[n] >= '0' && word[n] <= '9') return true; continue; }
            if ((w.StartsWith("win", StringComparison.Ordinal) || w.StartsWith("wid", StringComparison.Ordinal)) && n <= 4 && !NotWindowWords.Contains(w)) return true;
            if (w.StartsWith("lwid", StringComparison.Ordinal) && n <= 5) return true;
        }
        return false;
    }

    internal static string FileName(string? p)
    {
        if (string.IsNullOrEmpty(p)) return "";
        var name = p.ToLowerInvariant();
        var slash = name.LastIndexOfAny(new[] { '/', '\\' });
        if (slash >= 0) name = name[(slash + 1)..];
        if (name.EndsWith(".mtrl", StringComparison.Ordinal) || name.EndsWith(".mdl", StringComparison.Ordinal)) name = name[..name.LastIndexOf('.')];
        return name;
    }

    internal static bool GlowingMaterial(Material? m) => GlowingName(m?.ResolvedPath ?? m?.MaterialPath);

    internal static bool GlowingName(string? p)
    {
        if (string.IsNullOrEmpty(p)) return false;
        var name = p.ToLowerInvariant();
        var slash = name.LastIndexOf('/');
        if (slash >= 0) name = name[(slash + 1)..];
        if (name.EndsWith(".mtrl", StringComparison.Ordinal)) name = name[..^5];
        foreach (var w in NotLampWords) name = name.Replace(w, "_", StringComparison.Ordinal);
        foreach (var w in LampWords) if (name.Contains(w, StringComparison.Ordinal)) return true;
        foreach (var word in name.Split('_'))
        {
            var n = 0;
            while (n < word.Length && word[n] >= 'a' && word[n] <= 'z') n++;
            if (n > 0 && n < word.Length && word[n] >= '0' && word[n] <= '9' && LampTokens.Contains(word[..n])) return true;
        }
        return false;
    }

    private static void AddGlows(ModelData md, Mesh mesh)
    {
        var vs = mesh.Vertices;
        var n = vs.Length;
        if (n == 0 || md.Glows.Count >= MaxGlows) return;
        var pos = new Vector3[n];
        for (var v = 0; v < n; v++) { var q = vs[v].Position ?? Vector4.Zero; pos[v] = new Vector3(q.X, q.Y, q.Z); }
        AddGlowPieces(md.Glows, pos, mesh.Indices);
    }

    internal static void AddGlowPieces(List<Vector3> glows, Vector3[] pos, ushort[] ix)
    {
        var n = pos.Length;
        if (n == 0 || glows.Count >= MaxGlows) return;
        var cellOf = new int[n];
        var cells = new Dictionary<(int, int, int), int>();
        var parent = new List<int>();
        int Find(int a) { while (parent[a] != a) { parent[a] = parent[parent[a]]; a = parent[a]; } return a; }
        for (var v = 0; v < n; v++)
        {
            var k = ((int)MathF.Floor(pos[v].X * 4f), (int)MathF.Floor(pos[v].Y * 4f), (int)MathF.Floor(pos[v].Z * 4f));
            if (!cells.TryGetValue(k, out var id)) { id = parent.Count; parent.Add(id); cells[k] = id; }
            cellOf[v] = id;
        }
        var used = new bool[n];
        for (var t = 0; t + 2 < ix.Length; t += 3)
        {
            int a = ix[t], b = ix[t + 1], c = ix[t + 2];
            if (a >= n || b >= n || c >= n) continue;
            used[a] = used[b] = used[c] = true;
            var ra = Find(cellOf[a]);
            var rb = Find(cellOf[b]);
            if (rb != ra) parent[rb] = ra;
            var rc = Find(cellOf[c]);
            if (rc != ra) parent[rc] = ra;
        }
        var box = new Dictionary<int, (Vector3 Mn, Vector3 Mx)>();
        for (var v = 0; v < n; v++)
        {
            if (!used[v]) continue;
            var r = Find(cellOf[v]);
            box[r] = box.TryGetValue(r, out var bb) ? (Vector3.Min(bb.Mn, pos[v]), Vector3.Max(bb.Mx, pos[v])) : (pos[v], pos[v]);
        }
        foreach (var (_, bb) in box)
        {
            var size = bb.Mx - bb.Mn;
            if (MathF.Max(size.X, MathF.Max(size.Y, size.Z)) > GlowPieceMax) continue;
            glows.Add((bb.Mn + bb.Mx) * 0.5f);
            if (glows.Count >= MaxGlows) break;
        }
    }

    internal static bool IsLampish(string path)
    {
        var name = path.ToLowerInvariant();
        var slash = name.LastIndexOf('/');
        if (slash >= 0) name = name[(slash + 1)..];
        if (name.EndsWith(".mdl", StringComparison.Ordinal)) name = name[..^4];
        foreach (var w in NotLampWords) name = name.Replace(w, "_", StringComparison.Ordinal);
        foreach (var w in LampWords) if (name.Contains(w, StringComparison.Ordinal)) return true;
        var us = name.LastIndexOf('_');
        var last = us >= 0 ? name[(us + 1)..] : name;
        var n = 0;
        while (n < last.Length && last[n] >= 'a' && last[n] <= 'z') n++;
        return n > 0 && LampTokens.Contains(last[..n]);
    }

    private MeshCast MaterialCast(IDataManager data, Material? mat)
    {
        if (mat == null) return MeshCast.Whole;
        var path = mat.ResolvedPath ?? mat.MaterialPath;
        if (string.IsNullOrEmpty(path)) return MeshCast.Whole;
        if (materialCasts.TryGetValue(path, out var c)) return c;
        var how = MeshCast.Whole;
        try
        {
            var mf = data.GetFile<MtrlFile>(path);
            if (mf != null)
            {
                var shpk = new Material(mf).ShaderPack ?? "";
                var keys = new List<(uint, uint)>();
                if (mf.ShaderKeys != null) foreach (var k in mf.ShaderKeys) keys.Add((k.Category, k.Value));
                var rule = ShadowRule(shpk, keys, id => ConstantOf(mf, id));
                if (rule.Kind == CastKind.None) how = MeshCast.Nothing;
                else if (rule.Kind == CastKind.CutOut)
                {
                    how = MeshCast.Nothing;
                    if (mf.Samplers != null && mf.TextureOffsets != null)
                        foreach (var s in mf.Samplers)
                        {
                            if (s.SamplerId != SamplerColorMap0 || s.TextureIndex >= mf.TextureOffsets.Length) continue;
                            var mask = MaskFor(data, TexturePath(mf, s.TextureIndex), (mf.TextureOffsets[s.TextureIndex].Flags & 0x8000) != 0);
                            how = CutCast(rule, mask, s.Flags & 15u);
                            break;
                        }
                }
            }
        }
        catch { how = MeshCast.Whole; }
        materialCasts[path] = how;
        return how;
    }

    private MatLook? MaterialLook(IDataManager data, Material? mat)
    {
        if (mat == null) return null;
        var path = mat.ResolvedPath ?? mat.MaterialPath;
        if (string.IsNullOrEmpty(path)) return null;
        if (materialLooks.TryGetValue(path, out var c)) return c;
        var gen0 = gen; var tex0 = readTex;
        MatLook? look = null;
        try
        {
            var mf = data.GetFile<MtrlFile>(path);
            if (mf != null)
            {
                look = new MatLook();
                Vector3 V3(uint id, Vector3 def) => ConstantOf(mf, id) is { Length: >= 3 } v ? new Vector3(v[0], v[1], v[2]) : def;
                Vector2 V2(uint id) => ConstantOf(mf, id) is { Length: >= 2 } v ? new Vector2(v[0], v[1]) : Vector2.One;
                look.Diffuse = V3(GDiffuseColor, Vector3.One);
                look.Emissive = V3(GEmissiveColor, Vector3.Zero);
                if (!float.IsFinite(look.Diffuse.X + look.Diffuse.Y + look.Diffuse.Z)) look.Diffuse = Vector3.One;
                if (!float.IsFinite(look.Emissive.X + look.Emissive.Y + look.Emissive.Z) || look.Emissive.X < 0f || look.Emissive.Y < 0f || look.Emissive.Z < 0f)
                    look.Emissive = Vector3.Zero;
                var nuv = V2(GNormalUVScale);
                look.ColorUv = nuv * V2(GColorUVScale);
                look.GlowUv = nuv * V2(GSpecularUVScale);
                if (!float.IsFinite(look.ColorUv.X + look.ColorUv.Y)) look.ColorUv = Vector2.One;
                if (!float.IsFinite(look.GlowUv.X + look.GlowUv.Y)) look.GlowUv = Vector2.One;
                var crystal = string.Equals(new Material(mf).ShaderPack ?? "", "crystal.shpk", StringComparison.OrdinalIgnoreCase);
                string? texPath = null, glowPath = null; bool texDx11 = false, glowDx11 = false;
                if (mf.Samplers != null && mf.TextureOffsets != null)
                    foreach (var s in mf.Samplers)
                    {
                        if (s.TextureIndex >= mf.TextureOffsets.Length) continue;
                        var dx11 = (mf.TextureOffsets[s.TextureIndex].Flags & 0x8000) != 0;
                        if (readTex && s.SamplerId == SamplerColorMap0 && !crystal && texPath == null)
                        { texPath = TexturePath(mf, s.TextureIndex); texDx11 = dx11; look.Address = s.Flags & 15u; }
                        if (readTex && s.SamplerId == SamplerSpecularMap0 && look.Glows && glowPath == null)
                        { glowPath = TexturePath(mf, s.TextureIndex); glowDx11 = dx11; }
                        if (s.SamplerId == SamplerColorMap0 && !crystal)
                            look.Color = readTex && ColourTexture(data, TexturePath(mf, s.TextureIndex), dx11) is { } c64
                                ? Resample4(c64, ColourSize, ColourSize, LookSize) : LookTexture(data, TexturePath(mf, s.TextureIndex), dx11);
                        else if (s.SamplerId == SamplerEnvMap && crystal && LookTexture(data, TexturePath(mf, s.TextureIndex), dx11) is { } env)
                            look.Color = LookFlat(env);
                        else if (s.SamplerId == SamplerSpecularMap0 && look.Glows)
                        {
                            var t = LookTexture(data, TexturePath(mf, s.TextureIndex), dx11);
                            if (t != null)
                            {
                                var a = new byte[LookSize * LookSize];
                                for (var k = 0; k < a.Length; k++) a[k] = t[k * 4 + 3];
                                look.Glow = a;
                            }
                        }
                    }
                if (readTex && !string.IsNullOrEmpty(texPath) && ColourTexture(data, texPath, texDx11) is { } ct)
                {
                    byte[]? ga = null;
                    if (look.Glows && !string.IsNullOrEmpty(glowPath) && look.GlowUv == look.ColorUv) ga = ColourTexture(data, glowPath, glowDx11);
                    look.TexMask = ga != null;
                    look.Tex = texSlices.GetOrAdd(texPath + "|" + (ga != null ? glowPath : ""), _ => SliceOf(ct, ga));
                }
            }
        }
        catch (Exception ex) { Plugin.Log.Debug($"Lightwarden: the lamps' glow couldn't read {path}: {ex.Message}"); look = null; }
        if (gen0 == gen && tex0 == readTex) materialLooks[path] = look;
        return look;
    }

    private byte[]? ColourTexture(IDataManager data, string path, bool dx11)
    {
        if (string.IsNullOrEmpty(path)) return null;
        if (colourTextures.TryGetValue(path, out var got)) return got;
        byte[]? o = null;
        try
        {
            TexFile? tex = null;
            if (dx11)
            {
                var slash = path.LastIndexOf('/');
                tex = data.GetFile<TexFile>(path[..(slash + 1)] + "--" + path[(slash + 1)..]);
            }
            tex ??= data.GetFile<TexFile>(path);
            if (tex != null) o = SizedOf(tex, ColourSize);
        }
        catch (Exception ex) { Plugin.Log.Debug($"Lightwarden: the rays' colours couldn't read {path}: {ex.Message}"); o = null; }
        colourTextures[path] = o;
        return o;
    }

    internal static byte[] SliceOf(byte[] bgra, byte[]? glow)
    {
        var n = bgra.Length / 4;
        var o = new byte[n * 4];
        for (var k = 0; k < n; k++)
        {
            o[k * 4] = bgra[k * 4 + 2]; o[k * 4 + 1] = bgra[k * 4 + 1]; o[k * 4 + 2] = bgra[k * 4];
            o[k * 4 + 3] = glow != null && glow.Length >= (k + 1) * 4 ? glow[k * 4 + 3] : (byte)255;
        }
        return o;
    }

    private byte[]? LookTexture(IDataManager data, string path, bool dx11)
    {
        if (string.IsNullOrEmpty(path)) return null;
        if (lookTextures.TryGetValue(path, out var got)) return got;
        byte[]? o = null;
        try
        {
            TexFile? tex = null;
            if (dx11)
            {
                var slash = path.LastIndexOf('/');
                tex = data.GetFile<TexFile>(path[..(slash + 1)] + "--" + path[(slash + 1)..]);
            }
            tex ??= data.GetFile<TexFile>(path);
            if (tex != null) o = LookOf(tex);
        }
        catch (Exception ex) { Plugin.Log.Debug($"Lightwarden: the lamps' glow couldn't read {path}: {ex.Message}"); o = null; }
        lookTextures[path] = o;
        return o;
    }

    internal static byte[] LookFlat(byte[] bgra)
    {
        var n = bgra.Length / 4;
        var o = new byte[bgra.Length];
        if (n == 0) return o;
        for (var ch = 0; ch < 4; ch++)
        {
            double sum = 0;
            for (var k = 0; k < n; k++) { var v = bgra[k * 4 + ch] / 255.0; sum += ch == 3 ? v : v * v; }
            var m = ch == 3 ? sum / n : Math.Sqrt(sum / n);
            var b = (byte)Math.Clamp((int)Math.Round(m * 255.0), 0, 255);
            for (var k = 0; k < n; k++) o[k * 4 + ch] = b;
        }
        return o;
    }

    internal static byte[]? LookOf(TexFile tex) => SizedOf(tex, LookSize);
    internal static byte[]? SizedOf(TexFile tex, int size)
    {
        int w = tex.Header.Width, h = tex.Header.Height;
        if (w <= 0 || h <= 0) return null;
        var level = PickMip(w, h, Math.Max(1, tex.Header.MipCount), size);
        var buf = tex.TextureBuffer.Filter(level, 0, TexFile.TextureFormat.B8G8R8A8);
        int sw = buf.Width, sh = buf.Height;
        var bgra = buf.RawData;
        if (sw <= 0 || sh <= 0 || bgra == null || bgra.Length < sw * sh * 4) return null;
        if (tex.Header.Format == TexFile.TextureFormat.DXT1)
        {
            var raw = tex.TextureBuffer.Filter(level, 0, null);
            if (Bc1Bgra(raw.RawData, raw.Width, raw.Height) is { } a && raw.Width == sw && raw.Height == sh)
                for (var k = 0; k < sw * sh; k++) bgra[k * 4 + 3] = a[k * 4 + 3];
        }
        return Resample4(bgra, sw, sh, size);
    }

    internal static byte[] Resample4(byte[] bgra, int sw, int sh, int size)
    {
        var o = new byte[size * size * 4];
        for (var y = 0; y < size; y++)
        {
            int y0 = (int)((long)y * sh / size), y1 = Math.Max(y0 + 1, (int)((long)(y + 1) * sh / size));
            for (var x = 0; x < size; x++)
            {
                int x0 = (int)((long)x * sw / size), x1 = Math.Max(x0 + 1, (int)((long)(x + 1) * sw / size));
                for (var ch = 0; ch < 4; ch++)
                {
                    int sum = 0, n = 0;
                    for (var yy = y0; yy < y1; yy++)
                        for (var xx = x0; xx < x1; xx++) { sum += bgra[(yy * sw + xx) * 4 + ch]; n++; }
                    o[(y * size + x) * 4 + ch] = (byte)((sum + n / 2) / n);
                }
            }
        }
        return o;
    }

    internal static Vector3 LookRgb(byte[] bgra, Vector2 uv)
    {
        var s = Bilinear(uv, out var i00, out var i10, out var i01, out var i11);
        Vector3 T(int i) => new(bgra[i * 4 + 2] / 255f, bgra[i * 4 + 1] / 255f, bgra[i * 4] / 255f);
        return (T(i00) * (1 - s.X) + T(i10) * s.X) * (1 - s.Y) + (T(i01) * (1 - s.X) + T(i11) * s.X) * s.Y;
    }
    internal static float LookOne(byte[] a, Vector2 uv)
    {
        var s = Bilinear(uv, out var i00, out var i10, out var i01, out var i11);
        return ((a[i00] * (1 - s.X) + a[i10] * s.X) * (1 - s.Y) + (a[i01] * (1 - s.X) + a[i11] * s.X) * s.Y) / 255f;
    }
    private static Vector2 Bilinear(Vector2 uv, out int i00, out int i10, out int i01, out int i11)
    {
        if (!float.IsFinite(uv.X + uv.Y)) uv = Vector2.Zero;
        var fx = uv.X * LookSize - 0.5f; var fy = uv.Y * LookSize - 0.5f;
        var x0 = (int)MathF.Floor(fx); var y0 = (int)MathF.Floor(fy);
        var s = new Vector2(fx - x0, fy - y0);
        int W(int v) => ((v % LookSize) + LookSize) % LookSize;
        int xa = W(x0), xb = W(x0 + 1), ya = W(y0), yb = W(y0 + 1);
        i00 = ya * LookSize + xa; i10 = ya * LookSize + xb; i01 = yb * LookSize + xa; i11 = yb * LookSize + xb;
        return s;
    }

    private static readonly Vector3 LumW = new(0.2126f, 0.7152f, 0.0722f);
    private static Vector2 Uv0(Vertex v) => v.UV is { } t ? new Vector2(t.X, t.Y) : Vector2.Zero;

    internal static Vector3 MeshAlbedo(Mesh mesh, MatLook lk)
    {
        var vs = mesh.Vertices; var ix = mesh.Indices;
        if (vs == null || ix == null) return MeshAlbedo(Array.Empty<Vector3>(), Array.Empty<Vector2>(), Array.Empty<ushort>(), lk);
        var pos = new Vector3[vs.Length]; var uvs = new Vector2[vs.Length];
        for (var v = 0; v < vs.Length; v++) { pos[v] = P3(vs[v]); uvs[v] = Uv0(vs[v]); }
        return MeshAlbedo(pos, uvs, ix, lk);
    }

    internal static Vector3 MeshAlbedo(Vector3[] pos, Vector2[] uvs, ushort[] ix, MatLook lk)
    {
        var sum = Vector3.Zero; var area = 0.0;
        if (lk.Color != null)
            for (var t = 0; t + 2 < ix.Length; t += 3)
            {
                int a = ix[t], b = ix[t + 1], c = ix[t + 2];
                if (a >= pos.Length || b >= pos.Length || c >= pos.Length) continue;
                var ar = 0.5f * Vector3.Cross(pos[b] - pos[a], pos[c] - pos[a]).Length();
                if (!(ar > 0f)) continue;
                var uv = (uvs[a] + uvs[b] + uvs[c]) / 3f;
                var col = LookRgb(lk.Color, uv * lk.ColorUv) * lk.Diffuse;
                sum += col * col * ar; area += ar;
            }
        var albedo = area > 0 ? sum / (float)area : lk.Color == null ? lk.Diffuse * lk.Diffuse * GlowAlbedoDefault : new Vector3(GlowAlbedoDefault);
        if (!float.IsFinite(albedo.X + albedo.Y + albedo.Z)) albedo = new Vector3(GlowAlbedoDefault);
        return Vector3.Clamp(albedo, Vector3.Zero, Vector3.One);
    }
    private static Vector3 P3(Vertex v) { var q = v.Position ?? Vector4.Zero; return new Vector3(q.X, q.Y, q.Z); }

    internal static void GlowLampsOf(Mesh mesh, MatLook lk, List<GlowLamp> lamps)
    {
        var vs = mesh.Vertices; var ix = mesh.Indices;
        if (vs == null || ix == null || vs.Length == 0 || lamps.Count >= MaxGlows) return;
        var pos = new Vector3[vs.Length]; var uvs = new Vector2[vs.Length]; var nrm = new Vector3[vs.Length];
        for (var v = 0; v < vs.Length; v++)
        {
            pos[v] = P3(vs[v]); uvs[v] = Uv0(vs[v]);
            nrm[v] = vs[v].Normal is { } nn ? new Vector3(nn.X, nn.Y, nn.Z) : Vector3.Zero;
        }
        GlowLampsOf(pos, uvs, nrm, ix, lk, lamps);
    }

    internal static void GlowLampsOf(Vector3[] pos, Vector2[] uvs, Vector3[] nrm, ushort[] ix, MatLook lk, List<GlowLamp> lamps)
    {
        var n = pos.Length;
        var tris = new List<(int A, int B, int C, float Area, Vector3 L, float Lum, Vector3 N, Vector3 Mid, Vector3 W)>();
        for (var t = 0; t + 2 < ix.Length; t += 3)
        {
            int a = ix[t], b = ix[t + 1], c = ix[t + 2];
            if (a >= n || b >= n || c >= n) continue;
            var cr = Vector3.Cross(pos[b] - pos[a], pos[c] - pos[a]);
            var ar = 0.5f * cr.Length();
            if (!(ar > 1e-8f)) continue;
            var uv = (uvs[a] + uvs[b] + uvs[c]) / 3f;
            var col = lk.Color != null ? LookRgb(lk.Color, uv * lk.ColorUv) : Vector3.One;
            var mask = lk.Glow != null ? LookOne(lk.Glow, uv * lk.GlowUv) : 1f;
            var W = col * col * mask;
            var L = lk.Emissive * W;
            var lum = Vector3.Dot(L, LumW);
            if (!(lum > 1e-6f)) continue;
            var vn = nrm[a] + nrm[b] + nrm[c];
            var nf = vn.LengthSquared() > 1e-12f ? Vector3.Normalize(vn) : cr / (2f * ar);
            tris.Add((a, b, c, ar, L, lum, nf, (pos[a] + pos[b] + pos[c]) / 3f, W));
        }
        if (tris.Count == 0) return;
        var cells = new Dictionary<(int, int, int), int>();
        var parent = new List<int>();
        int Find(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; }
        int CellOf(Vector3 p)
        {
            var k = ((int)MathF.Floor(p.X * 4f), (int)MathF.Floor(p.Y * 4f), (int)MathF.Floor(p.Z * 4f));
            if (!cells.TryGetValue(k, out var id)) { id = parent.Count; parent.Add(id); cells[k] = id; }
            return id;
        }
        var triCell = new int[tris.Count];
        for (var i = 0; i < tris.Count; i++)
        {
            var (a, b, c, _, _, _, _, _, _) = tris[i];
            var ra = Find(CellOf(pos[a])); var rb = Find(CellOf(pos[b]));
            if (rb != ra) parent[rb] = ra;
            var rc = Find(CellOf(pos[c]));
            if (rc != ra) parent[rc] = ra;
            triCell[i] = ra;
        }
        var groups = new Dictionary<int, List<int>>();
        for (var i = 0; i < tris.Count; i++)
        {
            var r = Find(triCell[i]);
            if (!groups.TryGetValue(r, out var g)) groups[r] = g = new List<int>();
            g.Add(i);
        }
        foreach (var (_, g) in groups)
        {
            var mn = new Vector3(float.MaxValue); var mx = new Vector3(float.MinValue);
            double area = 0, wsum = 0;
            var power = Vector3.Zero; var dir = Vector3.Zero; var mid = Vector3.Zero; var white = Vector3.Zero;
            foreach (var i in g)
            {
                var tr = tris[i];
                foreach (var v in new[] { tr.A, tr.B, tr.C }) { mn = Vector3.Min(mn, pos[v]); mx = Vector3.Max(mx, pos[v]); }
                area += tr.Area; power += tr.L * tr.Area; white += tr.W * tr.Area;
                var w = tr.Lum * tr.Area; wsum += w;
                dir += tr.N * w; mid += tr.Mid * w;
            }
            var size = mx - mn;
            if (MathF.Max(size.X, MathF.Max(size.Y, size.Z)) > GlowLampMax || !(wsum > 0)) continue;
            var centre = mid / (float)wsum;
            var radius = 0.02f;
            foreach (var i in g)
            {
                var tr = tris[i];
                radius = MathF.Max(radius, MathF.Max(Vector3.Distance(pos[tr.A], centre), MathF.Max(Vector3.Distance(pos[tr.B], centre), Vector3.Distance(pos[tr.C], centre))));
            }
            var d = dir / (float)wsum;
            if (d.Length() > 1f) d = Vector3.Normalize(d);
            lamps.Add(new GlowLamp { Center = centre, Power = power, Dir = d, Area = (float)area, Radius = radius, White = white });
            if (lamps.Count >= MaxGlows) break;
        }
    }

    internal static GlowLamp PlaceLamp(GlowLamp m, Matrix4x4 M, Vector3 scale)
    {
        var s = MathF.Cbrt(MathF.Abs(scale.X * scale.Y * scale.Z));
        var smax = MathF.Max(MathF.Abs(scale.X), MathF.Max(MathF.Abs(scale.Y), MathF.Abs(scale.Z)));
        var d = Vector3.TransformNormal(m.Dir, M);
        var dl = d.Length();
        d = dl > 1e-9f ? d / dl * m.Dir.Length() : Vector3.Zero;
        return new GlowLamp { Center = Vector3.Transform(m.Center, M), Power = m.Power * (s * s), Dir = d, Area = m.Area * (s * s), Radius = m.Radius * smax,
                              White = m.White * (s * s), Material = m.Material, Window = m.Window };
    }

    internal static Vector3 HeldPower(Dictionary<(nint Part, int Piece), GlowHold> peaks, PartRec p, int piece, GlowLamp g, long now)
    {
        var pw = InstancePower(g, p.Tint);
        var k = (p.Ptr, piece);
        peaks.TryGetValue(k, out var h);
        var held = HoldPeak(ref h, pw, now);
        peaks[k] = h;
        return held;
    }

    internal static Vector3 HoldPeak(ref GlowHold h, Vector3 pw, long now)
    {
        var half = GlowHoldMs / 2;
        var b = now / half;
        if (h.Seen == 0 || b > h.Bucket + 1) { h.Prev = Vector3.Zero; h.Cur = pw; }
        else if (b == h.Bucket + 1) { h.Prev = h.Cur; h.Cur = pw; }
        else if (b == h.Bucket && Vector3.Dot(pw, LumW) > Vector3.Dot(h.Cur, LumW)) h.Cur = pw;
        else if (b < h.Bucket) { h.Prev = Vector3.Zero; h.Cur = pw; b = h.Bucket; }
        h.Bucket = b; h.Seen = now == 0 ? 1 : now;
        return Vector3.Dot(h.Prev, LumW) > Vector3.Dot(h.Cur, LumW) ? h.Prev : h.Cur;
    }

    internal static bool GlowMoved(float written, float now) => now > 1e-6f && now > written * GlowRewriteRatio;

    internal static Vector3 InstancePower(GlowLamp g, Vector4 tint)
    {
        var w = Math.Clamp(tint.W, 0f, 1f);
        if (!(w > 0f)) return g.Power;
        var c = new Vector3(MathF.Max(tint.X, 0f), MathF.Max(tint.Y, 0f), MathF.Max(tint.Z, 0f));
        return g.Power * (1f - w) + c * g.White * w;
    }

    internal static bool ByGlow(Vector3 pos, List<LightRec> glows, float dist)
    {
        if (!(dist > 0f)) return false;
        foreach (var g in glows)
        {
            var r = MathF.Min(dist, g.Range);
            if (Vector3.DistanceSquared(pos, g.Pos) <= r * r) return true;
        }
        return false;
    }

    public const float HueStep = 1f / 32f;
    internal static Vector3? HueByLights(Vector3 pos, float dist, List<LightRec> lights, HashSet<nint>? moving)
    {
        if (!(dist > 0f)) return null;
        var sum = Vector3.Zero;
        foreach (var l in lights)
        {
            if (l.Kind == Kind.Glow || l.Shape < 2 || l.Shape > 5 || (moving != null && moving.Contains(l.Ptr))) continue;
            var c = l.Color;
            if (!float.IsFinite(c.X + c.Y + c.Z) || c.X < 0f || c.Y < 0f || c.Z < 0f) continue;
            var d = Vector3.Distance(l.Pos, pos);
            if (!(d < dist)) continue;
            sum += c * (1f - d / dist);
        }
        var lum = Vector3.Dot(sum, LumW);
        if (!(lum > 1e-6f) || !float.IsFinite(lum)) return null;
        var h = sum / lum;
        h = new Vector3(MathF.Round(h.X / HueStep) * HueStep, MathF.Round(h.Y / HueStep) * HueStep, MathF.Round(h.Z / HueStep) * HueStep);
        return Vector3.Dot(h, LumW) > 0f ? h : null;
    }

    internal static Vector3 HoldHue(Vector3 was, Vector3 now)
    {
        const float tol = HueStep * 1.001f;
        return MathF.Abs(now.X - was.X) <= tol && MathF.Abs(now.Y - was.Y) <= tol && MathF.Abs(now.Z - was.Z) <= tol ? was : now;
    }

    internal static Vector3 WithHue(Vector3 power, Vector3 hue)
    {
        if (hue == Vector3.Zero) return power;
        var hl = Vector3.Dot(hue, LumW);
        return hl > 0f ? hue * (Vector3.Dot(power, LumW) / hl) : power;
    }

    internal static float GlowPeak(GlowLamp g) => Vector3.Dot(g.Power, LumW) * (0.25f + 0.5f * MathF.Min(1f, g.Dir.Length()));
    internal static float GlowLampReach(GlowLamp g, float scale = 1f) =>
        Math.Clamp(MathF.Sqrt(MathF.Max(GlowPeak(g) * MathF.Max(scale, 1f), 0f) / (MathF.PI * GlowCutLight)), GlowReachMin, GlowReachMax);

    internal static float[]? ScaledUvs(Vertex[] vs, Vector2 scale)
    {
        if (vs.Length == 0 || vs[0].UV == null) return null;
        var uv = new float[vs.Length * 2];
        for (var v = 0; v < vs.Length; v++)
        {
            if (vs[v].UV is not { } t) return null;
            uv[v * 2] = t.X * scale.X; uv[v * 2 + 1] = t.Y * scale.Y;
            if (!float.IsFinite(uv[v * 2]) || !float.IsFinite(uv[v * 2 + 1])) return null;
        }
        return uv;
    }

    internal static MeshCast CutCast(CutRule rule, MaskData? mask, uint address)
    {
        if (mask == null) return MeshCast.Nothing;
        if (mask.Min / 255f >= rule.Threshold) return MeshCast.Whole;
        if (mask.Max / 255f < rule.Threshold) return MeshCast.Nothing;
        return new MeshCast(CastKind.CutOut, mask, rule.Threshold, rule.UvScale, address & 15u);
    }

    internal static CutRule ShadowRule(string shpk, IReadOnlyList<(uint Category, uint Value)> keys, Func<uint, float[]?> constant)
    {
        var name = shpk.ToLowerInvariant();
        var slash = name.LastIndexOf('/');
        if (slash >= 0) name = name[(slash + 1)..];
        foreach (var s in NoCastShaders) if (name == s) return new CutRule(CastKind.None, 0f, Vector2.One);
        uint? KeyOf(uint id) { foreach (var (k, v) in keys) if (k == id) return v; return null; }
        if (KeyOf(AlphaTestKey) != AlphaTestOn) return new CutRule(CastKind.Solid, 0f, Vector2.One);
        foreach (var s in NeverCutShaders) if (name == s) return new CutRule(CastKind.Solid, 0f, Vector2.One);
        var t = constant(GAlphaThreshold) is { Length: > 0 } a ? a[0] : 0f;
        if (!(t > 0f)) return new CutRule(CastKind.Solid, 0f, Vector2.One);
        if (t > 1f) return new CutRule(CastKind.None, t, Vector2.One);
        if (name == "crystal.shpk" && (KeyOf(CrystalKey) ?? CrystalTextured) != CrystalTextured) return new CutRule(CastKind.Solid, t, Vector2.One);
        Vector2 Scale(uint id) => constant(id) is { } v ? new Vector2(v.Length > 0 ? v[0] : 1f, v.Length > 1 ? v[1] : 1f) : Vector2.One;
        var uv = Scale(GNormalUVScale) * Scale(GColorUVScale);
        if (!float.IsFinite(uv.X) || !float.IsFinite(uv.Y)) uv = Vector2.One;
        return new CutRule(CastKind.CutOut, t, uv);
    }

    internal static float[]? ConstantOf(MtrlFile mf, uint id)
    {
        if (mf.Constants == null || mf.ShaderValues == null) return null;
        foreach (var k in mf.Constants)
        {
            if (k.ConstantId != id) continue;
            var at = k.ValueOffset / 4; var n = k.ValueSize / 4;
            if (at < 0 || n <= 0 || at + n > mf.ShaderValues.Length) return null;
            return mf.ShaderValues.AsSpan(at, n).ToArray();
        }
        return null;
    }

    internal static string TexturePath(MtrlFile mf, int index)
    {
        var off = mf.TextureOffsets[index].Offset;
        var s = mf.Strings;
        if (s == null || off >= s.Length) return "";
        var end = off;
        while (end < s.Length && s[end] != 0) end++;
        return Encoding.UTF8.GetString(s, off, end - off);
    }

    private MaskData? MaskFor(IDataManager data, string path, bool dx11)
    {
        if (string.IsNullOrEmpty(path)) return null;
        if (masks.TryGetValue(path, out var m)) return m;
        MaskData? got = null;
        try
        {
            TexFile? tex = null;
            if (dx11)
            {
                var slash = path.LastIndexOf('/');
                tex = data.GetFile<TexFile>(path[..(slash + 1)] + "--" + path[(slash + 1)..]);
            }
            tex ??= data.GetFile<TexFile>(path);
            if (tex != null) got = MaskOf(tex);
        }
        catch (Exception ex) { Plugin.Log.Debug($"Lightwarden: the lamp bake couldn't read {path}: {ex.Message}"); got = null; }
        masks[path] = got;
        return got;
    }

    internal static MaskData? MaskOf(TexFile tex)
    {
        int w = tex.Header.Width, h = tex.Header.Height;
        if (w <= 0 || h <= 0) return null;
        var level = PickMip(w, h, Math.Max(1, tex.Header.MipCount), MaskSize);
        byte[]? bgra;
        int sw, sh;
        if (tex.Header.Format == TexFile.TextureFormat.DXT1)
        {
            var raw = tex.TextureBuffer.Filter(level, 0, null);
            sw = raw.Width; sh = raw.Height;
            bgra = Bc1Bgra(raw.RawData, sw, sh);
        }
        else
        {
            var buf = tex.TextureBuffer.Filter(level, 0, TexFile.TextureFormat.B8G8R8A8);
            sw = buf.Width; sh = buf.Height; bgra = buf.RawData;
        }
        if (sw <= 0 || sh <= 0 || bgra == null || bgra.Length < sw * sh * 4) return null;
        return MaskFromBgra(bgra, sw, sh, MaskSize);
    }

    internal static byte[]? Bc1Bgra(byte[]? blocks, int w, int h)
    {
        int bw = (w + 3) / 4, bh = (h + 3) / 4;
        if (blocks == null || w <= 0 || h <= 0 || blocks.Length < bw * bh * 8) return null;
        var o = new byte[w * h * 4];
        for (var by = 0; by < bh; by++)
            for (var bx = 0; bx < bw; bx++)
            {
                var at = (by * bw + bx) * 8;
                int c0 = blocks[at] | (blocks[at + 1] << 8), c1 = blocks[at + 2] | (blocks[at + 3] << 8);
                var bits = (uint)(blocks[at + 4] | (blocks[at + 5] << 8) | (blocks[at + 6] << 16) | (blocks[at + 7] << 24));
                for (var py = 0; py < 4; py++)
                    for (var px = 0; px < 4; px++)
                    {
                        int x = bx * 4 + px, y = by * 4 + py;
                        if (x >= w || y >= h) continue;
                        var i = (bits >> (2 * (py * 4 + px))) & 3u;
                        o[(y * w + x) * 4 + 3] = c0 <= c1 && i == 3u ? (byte)0 : (byte)255;
                    }
            }
        return o;
    }

    internal static int PickMip(int w, int h, int levels, int size)
    {
        var m = 0;
        while (m + 1 < levels && Math.Max(w >> (m + 1), h >> (m + 1)) >= size) m++;
        return m;
    }

    internal static MaskData MaskFromBgra(byte[] bgra, int sw, int sh, int size)
    {
        var a = new byte[size * size];
        byte mn = 255, mx = 0;
        for (var y = 0; y < size; y++)
        {
            int y0 = (int)((long)y * sh / size), y1 = Math.Max(y0 + 1, (int)((long)(y + 1) * sh / size));
            for (var x = 0; x < size; x++)
            {
                int x0 = (int)((long)x * sw / size), x1 = Math.Max(x0 + 1, (int)((long)(x + 1) * sw / size));
                int sum = 0, n = 0;
                for (var yy = y0; yy < y1; yy++)
                    for (var xx = x0; xx < x1; xx++) { sum += bgra[(yy * sw + xx) * 4 + 3]; n++; }
                var v = (byte)((sum + n / 2) / n);
                a[y * size + x] = v;
                if (v < mn) mn = v;
                if (v > mx) mx = v;
            }
        }
        return new MaskData { A = a, Min = mn, Max = mx };
    }

    private void PruneCaches()
    {
        var keep = new HashSet<MaskData>(ReferenceEqualityComparer.Instance);
        foreach (var (_, m) in models)
            if (m != null) foreach (var mesh in m.Meshes) if (mesh.Mask != null) keep.Add(mesh.Mask);
        foreach (var (k, v) in masks) if (v != null && !keep.Contains(v)) masks.TryRemove(k, out _);
        foreach (var (k, v) in materialCasts) if (v.Mask != null && !keep.Contains(v.Mask)) materialCasts.TryRemove(k, out _);
    }

    internal sealed class BakeData
    {
        public readonly List<(uint FirstVertex, uint VertexCount, uint FirstIndex, uint IndexCount)> Meshes = new();
        public readonly List<(uint FirstMesh, uint MeshCount, Matrix4x4 M, Vector4 Sphere)> Instances = new();
        public readonly List<LightRec> Lamps = new();
        public readonly List<(uint F0, uint C0, uint F1, uint C1)> LampExcl = new();
        public readonly List<uint> Excl = new();
        public readonly List<float[]> VertexChunks = new();
        public readonly List<uint[]> IndexChunks = new();
        public uint VertexCount, IndexCount;
        public readonly List<(uint Mask, float Threshold, uint Address)> MeshCut = new();
        public readonly List<float[]?> UvChunks = new();
        public readonly List<MaskData> Masks = new();
        public uint CutVertexCount;
        public int CutDropped;
        public bool IsCut(int mesh) => mesh < MeshCut.Count && MeshCut[mesh].Mask != NoMask;
        public readonly List<(Vector3 Albedo, bool Emits)> MeshLook = new();
        public readonly List<(uint FirstMesh, uint MeshCount, Matrix4x4 M, Vector4 Sphere, ulong Key)> Dynamics = new();
        public readonly List<byte[]> Slices = new();
        public readonly List<(MatLook Look, uint Slice)> Looks = new();
        public readonly List<uint> MeshTex = new();
        public readonly List<float[]?> TexUvChunks = new();
        public int TexDropped;
        public Dictionary<string, (uint First, uint Count)>? ModelFirst;
    }

    internal static BakeData Build(List<PartRec> parts, Dictionary<string, ModelData?> models, List<(LightRec L, float D)> cands, bool cutOuts = false,
                                   Vector3? shapesAt = null, float shapesReach = 0f, int dynMax = 0, bool textures = false, bool flat = true,
                                   int maxMasks = MaxMasks)
    {
        var b = new BakeData();
        var lookIndex = new Dictionary<MatLook, uint>(ReferenceEqualityComparer.Instance);
        var sliceIndex = new Dictionary<byte[], uint>(ReferenceEqualityComparer.Instance);
        var modelFirst = new Dictionary<string, (uint First, uint Count)>(StringComparer.OrdinalIgnoreCase);
        var partInstance = new Dictionary<int, uint>();
        var maskIndex = new Dictionary<MaskData, uint>(ReferenceEqualityComparer.Instance);
        (uint First, uint Count) Range(string path, ModelData md)
        {
            if (!modelFirst.TryGetValue(path, out var mr))
            {
                var first = (uint)b.Meshes.Count;
                foreach (var m in md.Meshes)
                {
                    var nv = (uint)(m.Pos.Length / 3);
                    var mask = NoMask;
                    if (m.Mask != null)
                    {
                        if (!cutOuts || m.Uv == null || m.Uv.Length != nv * 2) continue;
                        if (!maskIndex.TryGetValue(m.Mask, out mask))
                        {
                            if (b.Masks.Count >= maxMasks) { b.CutDropped++; continue; }
                            mask = (uint)b.Masks.Count;
                            b.Masks.Add(m.Mask);
                            maskIndex[m.Mask] = mask;
                        }
                    }
                    if (mask == NoMask) { b.Meshes.Add((b.VertexCount, nv, b.IndexCount, (uint)m.Idx.Length)); b.VertexCount += nv; }
                    else { b.Meshes.Add((b.CutVertexCount, nv, b.IndexCount, (uint)m.Idx.Length)); b.CutVertexCount += nv; }
                    b.MeshCut.Add((mask, m.Threshold, m.Address));
                    b.MeshLook.Add(flat ? (m.Albedo, m.Emits) : (new Vector3(GlowAlbedoDefault), false));
                    var look = NoLook;
                    if (textures && m.Look is { Tex: { } slice } lk && slice.Length == ColourSize * ColourSize * 4 && m.TexUv != null && m.TexUv.Length == nv * 2)
                    {
                        if (!lookIndex.TryGetValue(lk, out look))
                        {
                            look = NoLook;
                            if (!sliceIndex.TryGetValue(slice, out var sl))
                            {
                                sl = NoLook;
                                if (b.Slices.Count < MaxSlices) { sl = (uint)b.Slices.Count; b.Slices.Add(slice); sliceIndex[slice] = sl; }
                            }
                            if (sl != NoLook && b.Looks.Count < MaxLooks) { look = (uint)b.Looks.Count; b.Looks.Add((lk, sl)); lookIndex[lk] = look; }
                        }
                        if (look == NoLook) b.TexDropped++;
                    }
                    b.MeshTex.Add(look);
                    b.TexUvChunks.Add(look != NoLook && mask == NoMask ? m.TexUv : null);
                    b.VertexChunks.Add(m.Pos); b.IndexChunks.Add(m.Idx); b.UvChunks.Add(mask == NoMask ? null : m.Uv);
                    b.IndexCount += (uint)m.Idx.Length;
                }
                mr = (first, (uint)b.Meshes.Count - first);
                modelFirst[path] = mr;
            }
            return mr;
        }
        for (var i = 0; i < parts.Count; i++)
        {
            var p = parts[i];
            if (p.Moving || p.Radius <= 0f || !models.TryGetValue(p.Path, out var md) || md == null || md.Meshes.Count == 0) continue;
            var reaches = false;
            foreach (var (l, _) in cands)
            {
                if (Vector3.DistanceSquared(p.Center, l.O0) < Sq(l.Range + p.Radius) ||
                    (l.Origins > 1 && Vector3.DistanceSquared(p.Center, l.O1) < Sq(l.Range + p.Radius))) { reaches = true; break; }
            }
            if (!reaches && shapesAt is Vector3 sa && Vector3.DistanceSquared(p.Center, sa) < Sq(shapesReach + p.Radius)) reaches = true;
            if (!reaches) continue;
            var mr = Range(p.Path, md);
            if (mr.Count == 0) continue;
            partInstance[i] = (uint)b.Instances.Count;
            b.Instances.Add((mr.First, mr.Count, World(p), new Vector4(p.Center, p.Radius)));
        }
        if (dynMax > 0 && shapesAt is Vector3 dynAt)
            foreach (var di in SelectDynamic(parts, models, dynAt, shapesReach, dynMax))
            {
                var p = parts[di];
                var mr = Range(p.Path, models[p.Path]!);
                if (mr.Count == 0) continue;
                b.Dynamics.Add((mr.First, mr.Count, WorldLive(p), new Vector4(p.Center, p.Radius), p.LayoutKey));
            }
        foreach (var (l, _) in cands)
        {
            var f0 = (uint)b.Excl.Count;
            foreach (var pi in l.Fix0) if (partInstance.TryGetValue(pi, out var ii)) b.Excl.Add(ii);
            var c0 = (uint)b.Excl.Count - f0;
            var f1 = (uint)b.Excl.Count;
            foreach (var pi in l.Fix1) if (partInstance.TryGetValue(pi, out var ii)) b.Excl.Add(ii);
            var c1 = (uint)b.Excl.Count - f1;
            b.Lamps.Add(l);
            b.LampExcl.Add((f0, c0, f1, c1));
        }
        b.ModelFirst = modelFirst;
        return b;
    }

    private static readonly Vector3[] ClosedDirs = FibonacciDirs(48);

    private static Vector3[] FibonacciDirs(int n)
    {
        var d = new Vector3[n];
        var golden = MathF.PI * (3f - MathF.Sqrt(5f));
        for (var i = 0; i < n; i++)
        {
            var y = 1f - 2f * (i + 0.5f) / n;
            var r = MathF.Sqrt(MathF.Max(0f, 1f - y * y));
            d[i] = new Vector3(MathF.Cos(golden * i) * r, y, MathF.Sin(golden * i) * r);
        }
        return d;
    }

    internal static void DropClosedIn(BakeData b, List<string> closedKeysOut)
    {
        var keepLamps = new List<LightRec>(); var keepExcl = new List<(uint F0, uint C0, uint F1, uint C1)>();
        for (var k = 0; k < b.Lamps.Count; k++)
        {
            var l = b.Lamps[k]; var e = b.LampExcl[k];
            var closed = false;
            if (l.Override != 1)
                for (var o = 0; o < l.Origins && !closed; o++)
                {
                    var org = o == 0 ? l.O0 : l.O1;
                    var (f, c) = o == 0 ? (e.F0, e.C0) : (e.F1, e.C1);
                    closed = Blocked(b, org, MathF.Max(l.Clear, 0.01f), f, c) >= ClosedShare;
                }
            if (closed) { closedKeysOut.Add(l.Key); continue; }
            keepLamps.Add(l); keepExcl.Add(e);
        }
        if (keepLamps.Count == b.Lamps.Count) return;
        b.Lamps.Clear(); b.Lamps.AddRange(keepLamps);
        b.LampExcl.Clear(); b.LampExcl.AddRange(keepExcl);
    }

    internal static float Blocked(BakeData b, Vector3 org, float clear, uint exclFirst, uint exclCount)
    {
        var hit = new bool[ClosedDirs.Length];
        var dirs = new Vector3[ClosedDirs.Length];
        for (var ii = 0; ii < b.Instances.Count; ii++)
        {
            var inst = b.Instances[ii];
            var c = new Vector3(inst.Sphere.X, inst.Sphere.Y, inst.Sphere.Z);
            if (Vector3.DistanceSquared(c, org) > Sq(inst.Sphere.W + ClosedReach)) continue;
            var skip = false;
            for (var x = 0u; x < exclCount; x++) if (b.Excl[(int)(exclFirst + x)] == (uint)ii) { skip = true; break; }
            if (skip || !Matrix4x4.Invert(inst.M, out var inv)) continue;
            var o = Vector3.Transform(org, inv);
            for (var di = 0; di < dirs.Length; di++) dirs[di] = Vector3.TransformNormal(ClosedDirs[di], inv);
            var ext = ClosedReach * new Vector3(
                MathF.Sqrt(inv.M11 * inv.M11 + inv.M21 * inv.M21 + inv.M31 * inv.M31),
                MathF.Sqrt(inv.M12 * inv.M12 + inv.M22 * inv.M22 + inv.M32 * inv.M32),
                MathF.Sqrt(inv.M13 * inv.M13 + inv.M23 * inv.M23 + inv.M33 * inv.M33));
            var lo = o - ext; var hi = o + ext;
            for (var mi = 0u; mi < inst.MeshCount; mi++)
            {
                var mk = (int)(inst.FirstMesh + mi);
                if (b.IsCut(mk)) continue;
                var p = b.VertexChunks[mk]; var idx = b.IndexChunks[mk];
                for (var t = 0; t + 2 < idx.Length; t += 3)
                {
                    uint ia = idx[t], ib = idx[t + 1], ic = idx[t + 2];
                    var a = new Vector3(p[ia * 3], p[ia * 3 + 1], p[ia * 3 + 2]);
                    var bb = new Vector3(p[ib * 3], p[ib * 3 + 1], p[ib * 3 + 2]);
                    var cc = new Vector3(p[ic * 3], p[ic * 3 + 1], p[ic * 3 + 2]);
                    var tmin3 = Vector3.Min(a, Vector3.Min(bb, cc)); var tmax3 = Vector3.Max(a, Vector3.Max(bb, cc));
                    if (tmax3.X < lo.X || tmax3.Y < lo.Y || tmax3.Z < lo.Z || tmin3.X > hi.X || tmin3.Y > hi.Y || tmin3.Z > hi.Z) continue;
                    var e1 = bb - a; var e2 = cc - a; var s0 = o - a;
                    for (var di = 0; di < dirs.Length; di++)
                        if (!hit[di] && RayTri(s0, dirs[di], e1, e2, clear, ClosedReach)) hit[di] = true;
                }
            }
        }
        var n = 0; foreach (var h in hit) if (h) n++;
        return n / (float)hit.Length;
    }

    private static bool RayTri(Vector3 s, Vector3 d, Vector3 e1, Vector3 e2, float tmin, float tmax)
    {
        var q = Vector3.Cross(d, e2);
        var det = Vector3.Dot(e1, q);
        if (MathF.Abs(det) < 1e-12f) return false;
        var inv = 1f / det;
        var u = Vector3.Dot(s, q) * inv;
        if (u < 0f || u > 1f) return false;
        var r = Vector3.Cross(s, e1);
        var v = Vector3.Dot(d, r) * inv;
        if (v < 0f || u + v > 1f) return false;
        var t = Vector3.Dot(e2, r) * inv;
        return t > tmin && t < tmax;
    }

    public const uint FileMagicLo = 0x4142574C, FileMagicHi = 0x3130454B;

    internal static string Write(string path, BakeData b, uint territory, uint seq, uint version = 2u)
    {
        try
        {
            if (version < 1u || version > 5u) return "unknown file version " + version;
            if (version >= 5u)
            {
                if (b.MeshTex.Count != b.Meshes.Count || b.TexUvChunks.Count != b.Meshes.Count) return "the meshes' looks don't cover the meshes";
                if (b.Slices.Count > MaxSlices || b.Looks.Count > MaxLooks || (b.Slices.Count == 0) != (b.Looks.Count == 0)) return "too many looks, or looks without slices";
                foreach (var sl in b.Slices) if (sl.Length != ColourSize * ColourSize * 4) return "a slice of the wrong size";
                foreach (var (_, sl) in b.Looks) if (sl >= (uint)b.Slices.Count) return "a look without its slice";
                for (var k = 0; k < b.Meshes.Count; k++)
                {
                    if (b.MeshTex[k] == NoLook) continue;
                    if (b.MeshTex[k] >= (uint)b.Looks.Count) return "a mesh's look isn't in the file";
                    if (!b.IsCut(k) && (b.TexUvChunks[k] is not { } tu || tu.Length != b.Meshes[k].VertexCount * 2)) return "a mesh with a look without its UVs";
                }
            }
            if (version < 4u && b.Dynamics.Count > 0) return "moving parts in a version " + version + " file";
            if (version == 1u && (b.Masks.Count > 0 || b.CutVertexCount > 0)) return "cut-outs in a version 1 file";
            var glows = 0u;
            foreach (var l in b.Lamps)
                if (l.Kind == Kind.Glow) { if (version < 3u || l.Glow == null) return "a lamp of the lamps' own light without its glow, or in a version " + version + " file"; glows++; }
            for (var k = 0; k < b.Meshes.Count; k++)
                if (b.IsCut(k) && (b.MeshCut[k].Mask >= (uint)b.Masks.Count || k >= b.UvChunks.Count || b.UvChunks[k] is not { } uvk || uvk.Length != b.Meshes[k].VertexCount * 2))
                    return "a cut-out mesh without its mask or UVs";
            foreach (var m in b.Masks) if (m.A.Length != MaskSize * MaskSize) return "a mask of the wrong size";
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var tmp = path + ".tmp";
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
            using (var w = new BinaryWriter(fs, Encoding.UTF8, false))
            {
                w.Write(FileMagicLo); w.Write(FileMagicHi);
                w.Write(version); w.Write(territory); w.Write(seq); w.Write(0u);
                w.Write((uint)b.Meshes.Count); w.Write((uint)b.Instances.Count); w.Write((uint)b.Lamps.Count); w.Write((uint)b.Excl.Count);
                w.Write(b.VertexCount); w.Write(b.IndexCount);
                if (version >= 2u) { w.Write((uint)b.Masks.Count); w.Write(b.Masks.Count > 0 ? (uint)MaskSize : 0u); w.Write(b.CutVertexCount); }
                if (version >= 3u) { w.Write(glows); w.Write(0u); }
                if (version >= 4u) { w.Write((uint)b.Dynamics.Count); w.Write(0u); }
                if (version >= 5u) { w.Write((uint)b.Slices.Count); w.Write(b.Slices.Count > 0 ? (uint)ColourSize : 0u); w.Write((uint)b.Looks.Count); w.Write(0u); }
                for (var k = 0; k < b.Meshes.Count; k++)
                {
                    var m = b.Meshes[k];
                    w.Write(m.FirstVertex); w.Write(m.VertexCount); w.Write(m.FirstIndex); w.Write(m.IndexCount);
                    if (version < 2u) continue;
                    var c = k < b.MeshCut.Count ? b.MeshCut[k] : (NoMask, 0f, 0u);
                    w.Write(c.Item1); w.Write(c.Item1 == NoMask ? 0f : c.Item2); w.Write(c.Item1 == NoMask ? 0u : c.Item3 & 15u);
                    if (version < 3u) continue;
                    var look = k < b.MeshLook.Count ? b.MeshLook[k] : (new Vector3(GlowAlbedoDefault), false);
                    var al = Vector3.Clamp(look.Item1, Vector3.Zero, Vector3.One);
                    if (!float.IsFinite(al.X + al.Y + al.Z)) al = new Vector3(GlowAlbedoDefault);
                    w.Write(al.X); w.Write(al.Y); w.Write(al.Z); w.Write(look.Item2 ? 1u : 0u);
                    if (version >= 5u) w.Write(b.MeshTex[k]);
                }
                foreach (var i in b.Instances)
                {
                    w.Write(i.FirstMesh); w.Write(i.MeshCount);
                    var M = i.M;
                    w.Write(M.M11); w.Write(M.M21); w.Write(M.M31); w.Write(M.M41);
                    w.Write(M.M12); w.Write(M.M22); w.Write(M.M32); w.Write(M.M42);
                    w.Write(M.M13); w.Write(M.M23); w.Write(M.M33); w.Write(M.M43);
                    w.Write(i.Sphere.X); w.Write(i.Sphere.Y); w.Write(i.Sphere.Z); w.Write(i.Sphere.W);
                }
                for (var k = 0; k < b.Lamps.Count; k++)
                {
                    var l = b.Lamps[k]; var e = b.LampExcl[k];
                    w.Write(l.Pos.X); w.Write(l.Pos.Y); w.Write(l.Pos.Z); w.Write(l.Range);
                    w.Write((uint)l.Kind); w.Write((uint)l.Origins);
                    w.Write(l.O0.X); w.Write(l.O0.Y); w.Write(l.O0.Z);
                    w.Write(l.O1.X); w.Write(l.O1.Y); w.Write(l.O1.Z);
                    w.Write(l.Clear);
                    w.Write(e.F0); w.Write(e.C0); w.Write(e.F1); w.Write(e.C1);
                    w.Write(KeyHash(l.Key)); w.Write((uint)l.Shape);
                }
                foreach (var x in b.Excl) w.Write(x);
                for (var k = 0; k < b.VertexChunks.Count; k++)
                    if (!b.IsCut(k)) foreach (var f in b.VertexChunks[k]) w.Write(f);
                if (version >= 2u)
                    for (var k = 0; k < b.VertexChunks.Count; k++)
                    {
                        if (!b.IsCut(k)) continue;
                        var p = b.VertexChunks[k]; var uv = b.UvChunks[k]!;
                        for (var v = 0; v < uv.Length / 2; v++)
                        {
                            w.Write(p[v * 3]); w.Write(p[v * 3 + 1]); w.Write(p[v * 3 + 2]);
                            w.Write(uv[v * 2]); w.Write(uv[v * 2 + 1]);
                        }
                    }
                foreach (var chunk in b.IndexChunks) foreach (var i in chunk) w.Write(i);
                if (version >= 2u) foreach (var m in b.Masks) w.Write(m.A);
                if (version >= 3u)
                    for (var k = 0; k < b.Lamps.Count; k++)
                    {
                        var g = b.Lamps[k].Glow;
                        if (b.Lamps[k].Kind != Kind.Glow || g == null) continue;
                        w.Write((uint)k);
                        w.Write(g.Power.X); w.Write(g.Power.Y); w.Write(g.Power.Z);
                        w.Write(g.Dir.X); w.Write(g.Dir.Y); w.Write(g.Dir.Z);
                        w.Write(g.Area); w.Write(g.Radius);
                        w.Write(0u); w.Write(0u); w.Write(0u);
                    }
                if (version >= 4u)
                    foreach (var d in b.Dynamics)
                    {
                        var M = d.M;
                        w.Write(d.FirstMesh); w.Write(d.MeshCount);
                        w.Write(M.M11); w.Write(M.M21); w.Write(M.M31); w.Write(M.M41);
                        w.Write(M.M12); w.Write(M.M22); w.Write(M.M32); w.Write(M.M42);
                        w.Write(M.M13); w.Write(M.M23); w.Write(M.M33); w.Write(M.M43);
                        w.Write(d.Sphere.X); w.Write(d.Sphere.Y); w.Write(d.Sphere.Z); w.Write(d.Sphere.W);
                        w.Write((uint)d.Key); w.Write((uint)(d.Key >> 32));
                    }
                if (version >= 5u)
                {
                    if (b.Looks.Count > 0)
                        for (var k = 0; k < b.VertexChunks.Count; k++)
                        {
                            if (b.IsCut(k)) continue;
                            if (b.TexUvChunks[k] is { } tu) foreach (var f in tu) w.Write(f);
                            else for (var v = 0u; v < b.Meshes[k].VertexCount * 2u; v++) w.Write(0f);
                        }
                    foreach (var (lk, sl) in b.Looks)
                    {
                        var df = Vector3.Max(lk.Diffuse, Vector3.Zero); var em = Vector3.Max(lk.Emissive, Vector3.Zero);
                        if (!float.IsFinite(df.X + df.Y + df.Z)) df = Vector3.One;
                        if (!float.IsFinite(em.X + em.Y + em.Z)) em = Vector3.Zero;
                        w.Write(df.X); w.Write(df.Y); w.Write(df.Z); w.Write(sl);
                        w.Write(em.X); w.Write(em.Y); w.Write(em.Z); w.Write((lk.Address & 15u) | (lk.TexMask ? 16u : 0u));
                    }
                    foreach (var sl in b.Slices) w.Write(sl);
                }
            }
            File.Move(tmp, path, true);
            return "";
        }
        catch (Exception ex) { return ex.Message; }
    }

    public static uint KeyHash(string key)
    {
        var h = 2166136261u;
        foreach (var ch in key) { h ^= ch; h *= 16777619u; }
        return h;
    }

    private static string GameDir()
    {
        using var p = Process.GetCurrentProcess();
        var exe = p.MainModule?.FileName ?? "";
        return Path.GetDirectoryName(exe) ?? ".";
    }

    /// <summary>A light left to the game in the last file because it's closed in (any thread).</summary>
    public bool IsClosedIn(string key) => closedKeys.ContainsKey(key);

    /// <summary>For the overlay and the override (the window's thread).</summary>
    public void CopyOverlay(List<(Vector3 Pos, Kind Kind, bool Baked, int Override, Vector3 O0, Vector3 O1, int Origins, string Key)> dst)
    {
        dst.Clear();
        lock (overlayLock) dst.AddRange(overlay);
    }

    public static string KindName(Kind k) => k switch
    {
        Kind.AtLamp => "at a lamp",
        Kind.BesideLamp => "beside a lamp",
        Kind.Between => "between two lamps",
        Kind.NoLamp => "no lamp",
        Kind.Glow => "a lamp's own glow",
        _ => "waiting for its shapes",
    };
}
