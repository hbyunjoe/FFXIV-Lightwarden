using System.IO.MemoryMappedFiles;
using System.Numerics;

namespace Lightwarden;

internal sealed unsafe class RtBridge : IDisposable
{
    public const string MappingName = @"Local\Lightwarden.RT.v1";
    public const int Size = 4096;
    public const uint Magic = 0x3154524Cu;
    public const uint Version = 1;
    public const int OutAt = 256;
    public const int InSize = 256;
    public const int OutSize = 512;
    public const int Out2At = 3872;
    public const int Out2Size = 224;

    public const uint InMaster = 1u << 0;
    public const uint InBridge = 1u << 1;
    public const uint InBridgeShow = 1u << 2;
    public const uint InWorld = 1u << 3;
    public const uint InSun = 1u << 4;
    public const uint InSunBoth = 1u << 5;
    public const uint InSunCompare = 1u << 6;
    public const uint InSunHistory = 1u << 7;
    public const uint InLamps = 1u << 8;
    public const uint InLampsCompare = 1u << 9;
    public const uint InLampsShow = 1u << 10;
    public const uint InLampsHistory = 1u << 11;
    public const uint InReg = 1u << 12;
    public const uint InRegCompare = 1u << 13;
    public const uint InRegShow = 1u << 14;
    public const uint InOneTrip = 1u << 15;
    public const uint InTripOwn = 1u << 16;
    public const uint InNoTileCull = 1u << 17;
    public const uint InOnePass = 1u << 18;
    public const uint InDynamic = 1u << 19;
    public const uint InChara = 1u << 20;
    public const uint InLampChara = 1u << 21;
    public const uint InCharaHair = 1u << 22;
    public const uint InCharaCloseup = 1u << 23;
    public const uint InCharaYou = 1u << 24;
    public const uint InRegChara = 1u << 25;
    public const uint InCharaNear = 1u << 26;
    public const uint InLamps4 = 1u << 27;
    public const uint InWcRays = 1u << 28;
    public const uint InRefl = 1u << 29;
    public const uint InReflTex = 1u << 30;
    public const uint InReflGlow = 1u << 31;
    public const uint InM2WaterFull = 1u << 0;
    public const uint InM2QueueHigh = 1u << 1;
    public const uint InM2CharaCol = 1u << 2;
    public const uint InM2Sway = 1u << 3;
    public const uint InM2Full = 1u << 4;
    public const uint InM2WaterFirst = 1u << 5;
    public const uint InM2HitGame = 1u << 6;
    public const uint InM2Grass = 1u << 7;
    public const uint CapsDynamic = 1u << 0;
    public const uint CapsChara = 1u << 1;
    public const uint CapsLampChara = 1u << 2;
    public const uint CapsCharaHair = 1u << 3;
    public const uint CapsCloseup = 1u << 4;
    public const uint CapsCharaYou = 1u << 5;
    public const uint CapsRegChara = 1u << 6;
    public const uint CapsCharaNear = 1u << 7;
    public const uint CapsLamps4 = 1u << 8;
    public const uint CapsWcRays = 1u << 9;
    public const uint CapsRefl = 1u << 10;
    public const uint CapsReflTex = 1u << 11;
    public const uint CapsRaysSize = 1u << 12;
    public const uint CapsReflGlow = 1u << 13;
    public const uint CapsReflShow = 1u << 14;
    public const uint CapsReflLight = 1u << 15;
    public const uint CapsReflBack = 1u << 16;
    public const uint CapsReflWater = 1u << 17;
    public const uint CapsZone = 1u << 18;
    public const uint CapsZoneLamps = 1u << 19;
    public const uint CapsSigma = 1u << 20;
    public const uint CapsSigmaLamps = 1u << 21;
    public const uint CapsLampNoise = 1u << 22;
    public const uint CapsWaterFull = 1u << 23;
    public const uint CapsHitLamps = 1u << 24;
    public const uint CapsCharaCol = 1u << 25;
    public const uint CapsSway = 1u << 26;
    public const uint CapsWave = 1u << 27;
    public const uint CapsCuts = 1u << 28;
    public const uint CapsFull = 1u << 29;
    public const uint CapsHitGame = 1u << 30;
    public const uint ZoneOn = 1u << 0;
    public const uint ZoneSlotB = 1u << 1;
    public const uint ZoneInData = 1u << 2;
    public const uint ZoneListSlotB = 1u << 3;
    public const uint ZoneLamps = 1u << 4;
    public const uint ZoneLampsSlotB = 1u << 5;
    public const int DynAt = 768;
    public const int DynMax = 64;
    private static class Dyn
    {
        public const int Seq = 768;
        public const int FileSeq = 772;
        public const int Count = 776;
        public const int ValidLo = 780;
        public const int ValidHi = 784;
        public const int ListSeq = 788;
        public const int Pad = 792;
        public const int Rows = 800;
    }

    public const uint ViewCompare = 0;
    public const uint ViewColour = 1;
    public const uint ViewNormal = 2;
    public const uint ViewAo = 3;
    public const uint ViewReflect = 4;
    public const uint ViewNone = 5;
    public const uint ViewTiming = 6;
    public const uint ViewCount = 7;

    public const uint WorldWhyNone = 0;
    public const uint WorldWhyBridge = 1;
    public const uint WorldWhyNoRT = 2;
    public const uint WorldWhyShaders = 3;
    public const uint WorldWhyMemory = 4;
    public const uint WorldWhyShare = 5;
    public const uint WorldWhyRemoved = 6;
    public const uint WorldWhySubmit = 7;
    public const uint WorldWhyFrame = 8;
    public const uint WorldWhyScene = 9;

    private static class In
    {
        public const int Magic = 0;
        public const int Version = 4;
        public const int Seq = 8;
        public const int Flags = 12;
        public const int Tick = 16;
        public const int View = 24;
        public const int ViewOpacity = 28;
        public const int BiasCm = 32;
        public const int AoRadius = 36;
        public const int AoStrength = 40;
        public const int AoRays = 44;
        public const int SunRays = 48;
        public const int WorldReach = 52;
        public const int SunStrength = 56;
        public const int WorldSeq = 60;
        public const int WorldCentre = 64;
        public const int SunKeep = 76;
        public const int LampRays = 80;
        public const int LampKeep = 84;
        public const int ReflRough = 88;
        public const int ReflStrength = 92;
        public const int RaysSize = 96;
        public const int ReflShow = 100;
        public const int ReflLight = 104;
        public const int ReflBack = 108;
        public const int ReflWater = 112;
        public const int ZoneFlags = 116;
        public const int ZoneSeq = 120;
        public const int ZoneTerritory = 124;
        public const int ZoneList = 128;
        public const int ZoneLamps = 132;
        public const int SunTest = 136;
        public const int M2 = 140;
        public const int SunClear = 144;
        public const int SunSoftAt = 148;
        public const int SunLeast = 152;
        public const int Cam = 156;
        public const int Reserved = 172;
    }

    private static class Out
    {
        public const int Seq = 256;
        public const int Presents = 260;
        public const int BridgeStatus = 264;
        public const int BridgeError = 268;
        public const int BridgeFrames = 272;
        public const int BridgeOk = 276;
        public const int BridgeLate = 280;
        public const int BridgeSkipped = 284;
        public const int BridgeDx12Ms = 288;
        public const int BridgeHandoffMs = 292;
        public const int WorldStatus = 296;
        public const int WorldError = 300;
        public const int WorldFrames = 304;
        public const int WorldSkipped = 308;
        public const int SceneSerial = 312;
        public const int Blas = 316;
        public const int Instances = 320;
        public const int Triangles = 324;
        public const int Masks = 328;
        public const int MemMb = 332;
        public const int BuildMs = 336;
        public const int TraceMs = 340;
        public const int WorldHandoffMs = 344;
        public const int Res = 348;
        public const int ShaderModel = 352;
        public const int SunFrames = 356;
        public const int LampFrames = 360;
        public const int RegFrames = 364;
        public const int PackMs = 368;
        public const int WaitMs = 372;
        public const int ResolveSunMs = 376;
        public const int ResolveLampsMs = 380;
        public const int RaysMs = 384;
        public const int HandoffsFrame = 400;
        public const int OwnTrips = 404;
        public const int Caps = 408;
        public const int DynParts = 412;
        public const int DynBuilds = 416;
        public const int TracedSeq = 420;
        public const int CharaDraws = 424;
        public const int CharaTris = 428;
        public const int CharaCut = 432;
        public const int CharaFull = 436;
        public const int CharaOther = 440;
        public const int CharaBuilds = 444;
        public const int CharaRefits = 448;
        public const int CharaStatus = 452;
        public const int CharaCapMs = 456;
        public const int CharaBuildMs = 460;
        public const int CharaCpuUs = 464;
        public const int CharaLate = 468;
        public const int CharaMain = 472;
        public const int CharaBudget = 476;
        public const int CharaHairDraws = 480;
        public const int CharaHairTris = 484;
        public const int CharaHairFull = 488;
        public const int WcFrames = 492;
        public const int WcSoft = 496;
        public const int WcBatches = 500;
        public const int WcTraced = 504;
        public const int WcWaited = 508;
        public const int WcDropped = 512;
        public const int WcLatMean = 516;
        public const int WcLatMax = 520;
        public const int WcUpdated = 524;
        public const int WcDynHits = 528;
        public const int WcHits = 532;
        public const int WcStale = 536;
        public const int WcSunTraced = 540;
        public const int WcSunSkipped = 544;
        public const int WcMs = 548;
        public const int WcD3d11Ms = 552;
        public const int WcKb = 556;
        public const int ReflFrames = 560;
        public const int ReflMissed = 564;
        public const int ReflTraced = 568;
        public const int ReflMs = 572;
        public const int ReflKb = 576;
        public const int ReflLit = 580;
        public const int ReflLitLamps = 584;
        public const int WaterFrames = 588;
        public const int WaterMissed = 592;
        public const int WaterTraced = 596;
        public const int WaterMs = 600;
        public const int WaterState = 604;
        public const int ZoneTraced = 608;
        public const int ZoneList = 612;
        public const int ZoneRoom = 616;
        public const int ZoneLists = 620;
        public const int ZoneRefused = 624;
        public const int ZoneLamps = 628;
        public const int ZoneLampsCount = 632;
        public const int ZoneLampsFound = 636;
        public const int SigState = 640;
        public const int SigWhy = 644;
        public const int SigFrames = 648;
        public const int SigPrepMs = 652;
        public const int SigNrdMs = 656;
        public const int SigWriteMs = 660;
        public const int SigMb = 664;
        public const int SigChecks = 668;
        public const int SigCheckBad = 672;
        public const int StabMs = 676;
        public const int CmpOwnFrames = 680;
        public const int CmpOwnRaysMs = 684;
        public const int CmpOwnSteadyMs = 688;
        public const int CmpOwnDenoiseMs = 692;
        public const int CmpOwnFrameMs = 696;
        public const int CmpOwnMeasured = 700;
        public const int CmpOwnChange = 704;
        public const int CmpOwnFlicker = 708;
        public const int CmpOwnMb = 712;
        public const int CmpSigFrames = 716;
        public const int CmpSigRaysMs = 720;
        public const int CmpSigSteadyMs = 724;
        public const int CmpSigDenoiseMs = 728;
        public const int CmpSigFrameMs = 732;
        public const int CmpSigMeasured = 736;
        public const int CmpSigChange = 740;
        public const int CmpSigFlicker = 744;
        public const int CmpSigMb = 748;
        public const int CharaFar = 752;
        public const int CharaHairFar = 756;
        public const int CharaReach = 760;
        public const int CharaHairReach = 764;
    }
    /// <summary>(package 116) The add-on's second area, after Dyn (rt_abi.hpp's Out2), written with Out under its counter.</summary>
    public static class Out2
    {
        public const int SiglState = 3872;
        public const int SiglWhy = 3880;
        public const int SiglFrames = 3888;
        public const int SiglPrepMs = 3896;
        public const int SiglNrdMs = 3904;
        public const int SiglWriteMs = 3912;
        public const int SiglMb = 3920;
        public const int SiglChecks = 3928;
        public const int SiglCheckBad = 3936;
        public const int WhyNo = 3944;
        public const int WhyCounts = 3952;
        public const int TripsSent = 4016;
        public const int TripsUsed = 4020;
        public const int TripsRedone = 4024;
        public const int TripsUnused = 4028;
        public const int TripNotWhy = 4032;
        public const int TripRedoWhy = 4036;
        public const int QueuePrio = 4040;
        public const int WaterFullFrames = 4044;
        public const int SunLitFrames = 4048;
        public const int LampsLitFrames = 4052;
        public const int SkyFrames = 4056;
        public const int CharaColSeen = 4060;
        public const int CharaColHave = 4064;
        public const int SwayMeshes = 4068;
        public const int SwayWind = 4072;
        public const int WaveState = 4076;
        public const int WaveTrees = 4080;
        public const int WaveTris = 4084;
        public const int WaveMs = 4088;
        public const int Cuts = 4092;
    }

    /// <summary>Every switch the add-on knows (written as given; anything else is left out).</summary>
    private const uint KnownFlags = InMaster | InBridge | InBridgeShow | InWorld | InSun | InSunBoth | InSunCompare | InSunHistory
        | InLamps | InLampsCompare | InLampsShow | InLampsHistory | InReg | InRegCompare | InRegShow | InOneTrip
        | InTripOwn | InNoTileCull | InOnePass | InDynamic | InChara | InLampChara | InCharaHair | InCharaCloseup | InCharaYou | InRegChara | InCharaNear | InLamps4 | InWcRays | InRefl | InReflTex | InReflGlow;

    /// <summary>The add-on's half as it was at one moment (rt_abi.hpp's struct Out, field for field).</summary>
    public struct Reading
    {
        public bool Empty;
        public uint Presents;
        public uint BridgeStatus;
        public uint BridgeError;
        public uint BridgeFrames;
        public uint BridgeOk;
        public uint BridgeLate;
        public uint BridgeSkipped;
        public float BridgeDx12Ms;
        public float BridgeHandoffMs;
        public uint WorldStatus;
        public uint WorldError;
        public uint WorldFrames;
        public uint WorldSkipped;
        public uint SceneSerial;
        public uint Blas;
        public uint Instances;
        public uint Triangles;
        public uint Masks;
        public uint MemMb;
        public float BuildMs;
        public float TraceMs;
        public float WorldHandoffMs;
        public uint Res;
        public uint ShaderModel;
        public uint SunFrames;
        public uint LampFrames;
        public uint RegFrames;
        public float PackMs, WaitMs, ResolveSunMs, ResolveLampsMs, RaysViewMs, RaysSunMs, RaysRegMs, RaysOwnMs;
        public uint HandoffsFrame;
        public uint OwnTrips;
        public uint Caps, DynParts, DynBuilds;
        public uint CharaDraws, CharaTris, CharaCut, CharaFull, CharaOther, CharaBuilds, CharaRefits, CharaStatus, CharaCpuUs, CharaLate;
        public uint CharaMain;
        public uint CharaBudget;
        public uint CharaHairDraws, CharaHairTris, CharaHairFull;
        public uint CharaFar, CharaHairFar; public float CharaReach, CharaHairReach;
        public float CharaCapMs, CharaBuildMs;
        public uint WcFrames, WcSoft, WcBatches, WcTraced, WcWaited, WcDropped, WcLatMax, WcUpdated, WcDynHits, WcHits, WcStale;
        public uint WcSunTraced, WcSunSkipped, WcKb;
        public float WcLatMean, WcMs, WcD3d11Ms;
        public uint ReflFrames, ReflMissed, ReflTraced, ReflKb;
        public uint ReflLit, ReflLitLamps;
        public float ReflMs;
        public uint WaterFrames, WaterMissed, WaterTraced, WaterState;
        public float WaterMs;
        public uint ZoneTraced, ZoneList, ZoneRoom, ZoneLists, ZoneRefused;
        public uint SigState, SigWhy, SigFrames, SigChecks, SigCheckBad;
        public float SigPrepMs, SigNrdMs, SigWriteMs, SigMb, StabMs;
        public Way Own, Sig;
        public LampSigma LampOwn, LampReg;
        public uint TripsSent, TripsUsed, TripsRedone, TripsUnused, TripNotWhy, TripRedoWhy;
        public uint QueuePrio, WaterFullFrames, SunLitFrames;
        public uint CharaColSeen, CharaColHave;
        public uint SwayMeshes; public float SwayWind;
        public uint WaveState, WaveTrees, WaveClocks, WaveTris; public float WaveMs;
        public uint CutDraws, CutTiles, CutBare;
        public uint LampsLitFrames, SkyFrames;
    }

    /// <summary>(package 116) A lamp set's SIGMA test (Out2).</summary>
    public struct LampSigma
    {
        public uint State, Why, Frames, Checks, CheckBad, WhyNo, C0, C1, C2, C3, C4, C5, C6, C7;
        public float PrepMs, NrdMs, WriteMs, Mb;
    }

    /// <summary>(package 104) One way of steadying the sun's rays, averaged since it was last switched on.</summary>
    public struct Way
    {
        public uint Frames, Measured;
        public float RaysMs, SteadyMs, DenoiseMs, FrameMs, Change, Flicker, Mb;
    }

    private readonly object gate = new();
    private MemoryMappedFile? file;
    private MemoryMappedViewAccessor? view;
    private byte* ptr;
    private bool failed, closed;

    /// <summary>Why the block couldn't be made ("" while it could).</summary>
    public string Error { get; private set; } = "";

    /// <summary>The switches as last written (0 before the first Publish and after Dispose), for "Copy these numbers".</summary>
    public uint SentFlags { get; private set; }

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
            var seq = BeginWrite();
            for (var at = In.Flags; at < InSize; at += 4) *(uint*)(ptr + at) = 0u;
            *(uint*)(ptr + Dyn.Count) = 0u;
            *(uint*)(ptr + In.Magic) = Magic;
            *(uint*)(ptr + In.Version) = Version;
            EndWrite(seq);
            return true;
        }
        catch (Exception ex)
        {
            failed = true;
            Error = ex.Message;
            try { view?.Dispose(); } catch { }
            try { file?.Dispose(); } catch { }
            view = null; file = null; ptr = null;
            return false;
        }
    }

    private uint BeginWrite()
    {
        var seqPtr = (uint*)(ptr + In.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        return seq;
    }

    private void EndWrite(uint seq)
    {
        Thread.MemoryBarrier();
        Volatile.Write(ref *(uint*)(ptr + In.Seq), seq + 2);
    }

    /// <summary>(moving scenery) Once a frame while the rays' world wants them.</summary>
    public uint TracedSeq()
    {
        lock (gate) return ptr == null ? 0u : Volatile.Read(ref *(uint*)(ptr + Out.TracedSeq));
    }

    /// <summary>(package 100, M1) The zone file whose world the add-on's rays trace now, the list its parts are from (0: none) and the parts its top level has room for.</summary>
    public void ZoneState(out uint traced, out uint list, out uint room)
    {
        lock (gate)
        {
            traced = ptr == null ? 0u : Volatile.Read(ref *(uint*)(ptr + Out.ZoneTraced));
            list = ptr == null ? 0u : Volatile.Read(ref *(uint*)(ptr + Out.ZoneList));
            room = ptr == null ? 0u : Volatile.Read(ref *(uint*)(ptr + Out.ZoneRoom));
        }
    }

    /// <summary>(package 103) The zone's lamp table the add-on uses (0: none), its lamps, and the game's lamp draws found in it last frame (an older add-on: 0).</summary>
    public void ZoneLampsState(out uint used, out uint count, out uint found)
    {
        lock (gate)
        {
            used = ptr == null ? 0u : Volatile.Read(ref *(uint*)(ptr + Out.ZoneLamps));
            count = ptr == null ? 0u : Volatile.Read(ref *(uint*)(ptr + Out.ZoneLampsCount));
            found = ptr == null ? 0u : Volatile.Read(ref *(uint*)(ptr + Out.ZoneLampsFound));
        }
    }

    public void PublishDynamic(uint fileSeq, int count, ReadOnlySpan<float> rows, ulong valid, uint listSeq = 0u)
    {
        lock (gate)
        {
            if (!Ensure()) return;
            var seqPtr = (uint*)(ptr + Dyn.Seq);
            var seq = Volatile.Read(ref *seqPtr);
            if ((seq & 1u) != 0) seq++;
            Volatile.Write(ref *seqPtr, seq + 1);
            Thread.MemoryBarrier();
            var n = Math.Clamp(count, 0, Math.Min(DynMax, rows.Length / 12));
            *(uint*)(ptr + Dyn.FileSeq) = fileSeq;
            *(uint*)(ptr + Dyn.Count) = (uint)n;
            *(uint*)(ptr + Dyn.ValidLo) = (uint)valid;
            *(uint*)(ptr + Dyn.ValidHi) = (uint)(valid >> 32);
            *(uint*)(ptr + Dyn.ListSeq) = listSeq;
            for (var i = 0; i < n * 12; i++) *(float*)(ptr + Dyn.Rows + 4 * i) = float.IsFinite(rows[i]) ? rows[i] : 0f;
            Thread.MemoryBarrier();
            Volatile.Write(ref *seqPtr, seq + 2);
        }
    }

    /// <summary>Once a frame while the plugin runs.</summary>
    public void Publish(uint flags, uint viewMode, float viewOpacity, float biasCm, float aoRadius, float aoStrength, uint aoRays,
                        uint sunRays, float worldReach, float sunStrength, uint worldSeq, Vector3 worldCentre, float sunKeep, uint lampRays,
                        float lampKeep, float reflRough = 0.45f, float reflStrength = 1f, uint raysSize = 50u, bool reflShow = false,
                        uint reflLight = 0u, bool reflBack = false, bool reflWater = false,
                        uint zoneFlags = 0u, uint zoneSeq = 0u, uint zoneTerritory = 0u, uint zoneList = 0u, uint zoneLamps = 0u,
                        uint sunTest = 0u, uint m2 = 0u, float sunClear = 0.55f, float sunSoftAt = 10f, float sunLeast = 0.0044f,
                        Vector4 cam = default)
    {
        lock (gate)
        {
            if (!Ensure()) return;
            var seq = BeginWrite();
            *(uint*)(ptr + In.Flags) = flags & KnownFlags;
            *(ulong*)(ptr + In.Tick) = (ulong)Environment.TickCount64;
            *(uint*)(ptr + In.View) = viewMode < ViewCount ? viewMode : ViewNone;
            *(float*)(ptr + In.ViewOpacity) = Kept(viewOpacity, 0f, 1f, 1f);
            *(float*)(ptr + In.BiasCm) = Kept(biasCm, 0f, 10f, 1.5f);
            *(float*)(ptr + In.AoRadius) = Kept(aoRadius, 0.5f, 10f, 4f);
            *(float*)(ptr + In.AoStrength) = Kept(aoStrength, 0f, 2f, 1f);
            *(uint*)(ptr + In.AoRays) = Math.Clamp(aoRays, 1u, 4u);
            *(uint*)(ptr + In.SunRays) = Math.Clamp(sunRays, 1u, 8u);
            *(float*)(ptr + In.WorldReach) = Kept(worldReach, 20f, 150f, 60f);
            *(float*)(ptr + In.SunStrength) = Kept(sunStrength, 0f, 1f, 1f);
            *(float*)(ptr + In.SunKeep) = Kept(sunKeep, 0.5f, 0.97f, 0.88f);
            *(uint*)(ptr + In.LampRays) = Math.Clamp(lampRays, 1u, 4u);
            *(float*)(ptr + In.LampKeep) = Kept(lampKeep, 0.5f, 0.97f, 0.88f);
            *(float*)(ptr + In.ReflRough) = Kept(reflRough, 0.05f, 0.6f, 0.45f);
            *(float*)(ptr + In.ReflStrength) = Kept(reflStrength, 0f, 1f, 1f);
            *(uint*)(ptr + In.RaysSize) = raysSize == 75u || raysSize == 100u ? raysSize : 50u;
            *(uint*)(ptr + In.ReflShow) = reflShow ? 1u : 0u;
            *(uint*)(ptr + In.ReflLight) = reflLight == 1u || reflLight == 2u ? reflLight : 0u;
            *(uint*)(ptr + In.ReflBack) = reflBack ? 1u : 0u;
            *(uint*)(ptr + In.ReflWater) = reflWater ? 1u : 0u;
            var zoneOn = (zoneFlags & ZoneOn) != 0u;
            *(uint*)(ptr + In.ZoneFlags) =
                zoneOn ? zoneFlags & (ZoneOn | ZoneSlotB | ZoneInData | ZoneListSlotB | ZoneLamps | ZoneLampsSlotB) : 0u;
            *(uint*)(ptr + In.ZoneSeq) = zoneOn ? zoneSeq : 0u;
            *(uint*)(ptr + In.ZoneTerritory) = zoneOn ? zoneTerritory : 0u;
            *(uint*)(ptr + In.ZoneList) = zoneOn && zoneSeq != 0u ? zoneList : 0u;
            *(uint*)(ptr + In.ZoneLamps) = zoneOn && (zoneFlags & ZoneLamps) != 0u ? zoneLamps : 0u;
            *(uint*)(ptr + In.M2) = m2 & (InM2WaterFull | InM2QueueHigh | InM2CharaCol | InM2Sway | InM2Full | InM2WaterFirst
                | InM2HitGame | InM2Grass);
            {
                var ok = float.IsFinite(cam.X) && float.IsFinite(cam.Y) && float.IsFinite(cam.Z) && cam.W is > 0.01f and < 10f;
                if (!ok) cam = default;
                *(float*)(ptr + In.Cam) = cam.X; *(float*)(ptr + In.Cam + 4) = cam.Y;
                *(float*)(ptr + In.Cam + 8) = cam.Z; *(float*)(ptr + In.Cam + 12) = cam.W;
            }
            *(uint*)(ptr + In.SunTest) = sunTest & 31u;
            *(float*)(ptr + In.SunClear) = Kept(sunClear, 0.05f, 15f, 0.55f);
            *(float*)(ptr + In.SunSoftAt) = Kept(sunSoftAt, 0.25f, 100f, 10f);
            *(float*)(ptr + In.SunLeast) = Kept(sunLeast, 0.0005f, 0.0125f, 0.0044f);
            var centreOk = float.IsFinite(worldCentre.X) && float.IsFinite(worldCentre.Y) && float.IsFinite(worldCentre.Z);
            *(uint*)(ptr + In.WorldSeq) = centreOk ? worldSeq : 0u;
            *(float*)(ptr + In.WorldCentre) = centreOk ? worldCentre.X : 0f;
            *(float*)(ptr + In.WorldCentre + 4) = centreOk ? worldCentre.Y : 0f;
            *(float*)(ptr + In.WorldCentre + 8) = centreOk ? worldCentre.Z : 0f;
            EndWrite(seq);
            SentFlags = flags & KnownFlags;
        }
    }

    private static float Kept(float v, float min, float max, float byDefault) =>
        float.IsFinite(v) ? Math.Clamp(v, min, max) : byDefault;

    /// <summary>The add-on's half, whole.</summary>
    public bool TryRead(out Reading r)
    {
        r = default;
        lock (gate)
        {
            if (ptr == null) return false;
            var seqPtr = (uint*)(ptr + Out.Seq);
            var copy = stackalloc byte[OutSize];
            var copy2 = stackalloc byte[Out2Size];
            for (var attempt = 0; attempt < 4; ++attempt)
            {
                var s1 = Volatile.Read(ref *seqPtr);
                if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
                Thread.MemoryBarrier();
                Buffer.MemoryCopy(ptr + OutAt, copy, OutSize, OutSize);
                Buffer.MemoryCopy(ptr + Out2At, copy2, Out2Size, Out2Size);
                Thread.MemoryBarrier();
                if (Volatile.Read(ref *seqPtr) != s1) continue;
                var empty = true;
                for (var k = 0; k < OutSize / 8 && empty; k++) empty = ((ulong*)copy)[k] == 0ul;
                r.Empty = empty;
                r.Presents = U(copy, Out.Presents);
                r.BridgeStatus = U(copy, Out.BridgeStatus);
                r.BridgeError = U(copy, Out.BridgeError);
                r.BridgeFrames = U(copy, Out.BridgeFrames);
                r.BridgeOk = U(copy, Out.BridgeOk);
                r.BridgeLate = U(copy, Out.BridgeLate);
                r.BridgeSkipped = U(copy, Out.BridgeSkipped);
                r.BridgeDx12Ms = F(copy, Out.BridgeDx12Ms);
                r.BridgeHandoffMs = F(copy, Out.BridgeHandoffMs);
                r.WorldStatus = U(copy, Out.WorldStatus);
                r.WorldError = U(copy, Out.WorldError);
                r.WorldFrames = U(copy, Out.WorldFrames);
                r.WorldSkipped = U(copy, Out.WorldSkipped);
                r.SceneSerial = U(copy, Out.SceneSerial);
                r.Blas = U(copy, Out.Blas);
                r.Instances = U(copy, Out.Instances);
                r.Triangles = U(copy, Out.Triangles);
                r.Masks = U(copy, Out.Masks);
                r.MemMb = U(copy, Out.MemMb);
                r.BuildMs = F(copy, Out.BuildMs);
                r.TraceMs = F(copy, Out.TraceMs);
                r.WorldHandoffMs = F(copy, Out.WorldHandoffMs);
                r.Res = U(copy, Out.Res);
                r.ShaderModel = U(copy, Out.ShaderModel);
                r.SunFrames = U(copy, Out.SunFrames);
                r.LampFrames = U(copy, Out.LampFrames);
                r.RegFrames = U(copy, Out.RegFrames);
                r.PackMs = F(copy, Out.PackMs); r.WaitMs = F(copy, Out.WaitMs);
                r.ResolveSunMs = F(copy, Out.ResolveSunMs); r.ResolveLampsMs = F(copy, Out.ResolveLampsMs);
                r.RaysViewMs = F(copy, Out.RaysMs); r.RaysSunMs = F(copy, Out.RaysMs + 4);
                r.RaysRegMs = F(copy, Out.RaysMs + 8); r.RaysOwnMs = F(copy, Out.RaysMs + 12);
                r.HandoffsFrame = U(copy, Out.HandoffsFrame);
                r.Caps = U(copy, Out.Caps); r.DynParts = U(copy, Out.DynParts); r.DynBuilds = U(copy, Out.DynBuilds);
                r.CharaDraws = U(copy, Out.CharaDraws); r.CharaTris = U(copy, Out.CharaTris); r.CharaCut = U(copy, Out.CharaCut);
                r.CharaFull = U(copy, Out.CharaFull); r.CharaOther = U(copy, Out.CharaOther); r.CharaBuilds = U(copy, Out.CharaBuilds);
                r.CharaRefits = U(copy, Out.CharaRefits); r.CharaStatus = U(copy, Out.CharaStatus); r.CharaCpuUs = U(copy, Out.CharaCpuUs);
                r.CharaCapMs = F(copy, Out.CharaCapMs); r.CharaBuildMs = F(copy, Out.CharaBuildMs); r.CharaLate = U(copy, Out.CharaLate); r.CharaMain = U(copy, Out.CharaMain);
                r.CharaBudget = U(copy, Out.CharaBudget);
                r.CharaHairDraws = U(copy, Out.CharaHairDraws); r.CharaHairTris = U(copy, Out.CharaHairTris);
                r.CharaHairFull = U(copy, Out.CharaHairFull);
                r.CharaFar = U(copy, Out.CharaFar); r.CharaHairFar = U(copy, Out.CharaHairFar);
                r.CharaReach = F(copy, Out.CharaReach); r.CharaHairReach = F(copy, Out.CharaHairReach);
                r.OwnTrips = U(copy, Out.OwnTrips);
                r.WcFrames = U(copy, Out.WcFrames); r.WcSoft = U(copy, Out.WcSoft); r.WcBatches = U(copy, Out.WcBatches);
                r.WcTraced = U(copy, Out.WcTraced); r.WcWaited = U(copy, Out.WcWaited); r.WcDropped = U(copy, Out.WcDropped);
                r.WcLatMean = F(copy, Out.WcLatMean); r.WcLatMax = U(copy, Out.WcLatMax); r.WcUpdated = U(copy, Out.WcUpdated);
                r.WcDynHits = U(copy, Out.WcDynHits); r.WcHits = U(copy, Out.WcHits); r.WcStale = U(copy, Out.WcStale);
                r.WcSunTraced = U(copy, Out.WcSunTraced); r.WcSunSkipped = U(copy, Out.WcSunSkipped);
                r.WcMs = F(copy, Out.WcMs); r.WcD3d11Ms = F(copy, Out.WcD3d11Ms); r.WcKb = U(copy, Out.WcKb);
                r.ReflFrames = U(copy, Out.ReflFrames); r.ReflMissed = U(copy, Out.ReflMissed); r.ReflTraced = U(copy, Out.ReflTraced);
                r.ReflMs = F(copy, Out.ReflMs); r.ReflKb = U(copy, Out.ReflKb);
                r.ReflLit = U(copy, Out.ReflLit); r.ReflLitLamps = U(copy, Out.ReflLitLamps);
                r.WaterFrames = U(copy, Out.WaterFrames); r.WaterMissed = U(copy, Out.WaterMissed);
                r.WaterTraced = U(copy, Out.WaterTraced); r.WaterMs = F(copy, Out.WaterMs); r.WaterState = U(copy, Out.WaterState);
                r.ZoneTraced = U(copy, Out.ZoneTraced); r.ZoneList = U(copy, Out.ZoneList); r.ZoneRoom = U(copy, Out.ZoneRoom);
                r.ZoneLists = U(copy, Out.ZoneLists); r.ZoneRefused = U(copy, Out.ZoneRefused);
                r.SigState = U(copy, Out.SigState); r.SigWhy = U(copy, Out.SigWhy); r.SigFrames = U(copy, Out.SigFrames);
                r.SigPrepMs = F(copy, Out.SigPrepMs); r.SigNrdMs = F(copy, Out.SigNrdMs); r.SigWriteMs = F(copy, Out.SigWriteMs);
                r.SigMb = F(copy, Out.SigMb); r.SigChecks = U(copy, Out.SigChecks); r.SigCheckBad = U(copy, Out.SigCheckBad);
                r.StabMs = F(copy, Out.StabMs);
                r.Own = new Way
                {
                    Frames = U(copy, Out.CmpOwnFrames), RaysMs = F(copy, Out.CmpOwnRaysMs), SteadyMs = F(copy, Out.CmpOwnSteadyMs),
                    DenoiseMs = F(copy, Out.CmpOwnDenoiseMs), FrameMs = F(copy, Out.CmpOwnFrameMs),
                    Measured = U(copy, Out.CmpOwnMeasured),
                    Change = F(copy, Out.CmpOwnChange), Flicker = F(copy, Out.CmpOwnFlicker), Mb = F(copy, Out.CmpOwnMb),
                };
                r.Sig = new Way
                {
                    Frames = U(copy, Out.CmpSigFrames), RaysMs = F(copy, Out.CmpSigRaysMs), SteadyMs = F(copy, Out.CmpSigSteadyMs),
                    DenoiseMs = F(copy, Out.CmpSigDenoiseMs), FrameMs = F(copy, Out.CmpSigFrameMs),
                    Measured = U(copy, Out.CmpSigMeasured),
                    Change = F(copy, Out.CmpSigChange), Flicker = F(copy, Out.CmpSigFlicker), Mb = F(copy, Out.CmpSigMb),
                };
                r.LampOwn = Lamp(copy2, 0);
                r.LampReg = Lamp(copy2, 1);
                r.TripsSent = UOut2(copy2, Out2.TripsSent); r.TripsUsed = UOut2(copy2, Out2.TripsUsed);
                r.TripsRedone = UOut2(copy2, Out2.TripsRedone); r.TripsUnused = UOut2(copy2, Out2.TripsUnused);
                r.TripNotWhy = UOut2(copy2, Out2.TripNotWhy); r.TripRedoWhy = UOut2(copy2, Out2.TripRedoWhy);
                r.QueuePrio = UOut2(copy2, Out2.QueuePrio); r.WaterFullFrames = UOut2(copy2, Out2.WaterFullFrames);
                r.SunLitFrames = UOut2(copy2, Out2.SunLitFrames);
                r.LampsLitFrames = UOut2(copy2, Out2.LampsLitFrames); r.SkyFrames = UOut2(copy2, Out2.SkyFrames);
                r.CharaColSeen = UOut2(copy2, Out2.CharaColSeen); r.CharaColHave = UOut2(copy2, Out2.CharaColHave);
                r.SwayMeshes = UOut2(copy2, Out2.SwayMeshes);
                r.SwayWind = BitConverter.UInt32BitsToSingle(UOut2(copy2, Out2.SwayWind));
                r.WaveState = UOut2(copy2, Out2.WaveState);
                r.WaveTrees = UOut2(copy2, Out2.WaveTrees) & 0xFFFFu; r.WaveClocks = UOut2(copy2, Out2.WaveTrees) >> 16;
                r.WaveTris = UOut2(copy2, Out2.WaveTris);
                r.WaveMs = BitConverter.UInt32BitsToSingle(UOut2(copy2, Out2.WaveMs));
                var cuts = UOut2(copy2, Out2.Cuts);
                r.CutDraws = cuts & 1023u; r.CutTiles = (cuts >> 10) & 2047u; r.CutBare = cuts >> 21;
                return true;
            }
            return false;
        }
    }

    private static uint U(byte* copy, int at) => *(uint*)(copy + (at - OutAt));
    private static float F(byte* copy, int at) => *(float*)(copy + (at - OutAt));
    private static uint UOut2(byte* c, int at) => *(uint*)(c + (at - Out2At));
    private static LampSigma Lamp(byte* c, int set)
    {
        uint U2(int at) => *(uint*)(c + (at - Out2At) + 4 * set);
        float F2(int at) => *(float*)(c + (at - Out2At) + 4 * set);
        uint C(int k) => *(uint*)(c + (Out2.WhyCounts - Out2At) + 32 * set + 4 * k);
        return new LampSigma
        {
            State = U2(Out2.SiglState), Why = U2(Out2.SiglWhy), Frames = U2(Out2.SiglFrames), Checks = U2(Out2.SiglChecks),
            CheckBad = U2(Out2.SiglCheckBad), WhyNo = U2(Out2.WhyNo), PrepMs = F2(Out2.SiglPrepMs), NrdMs = F2(Out2.SiglNrdMs),
            WriteMs = F2(Out2.SiglWriteMs), Mb = F2(Out2.SiglMb),
            C0 = C(0), C1 = C(1), C2 = C(2), C3 = C(3), C4 = C(4), C5 = C(5), C6 = C(6), C7 = C(7),
        };
    }

    public void Dispose()
    {
        lock (gate)
        {
            closed = true;
            if (ptr != null)
            {
                var seq = BeginWrite();
                *(uint*)(ptr + In.Flags) = 0u;
                *(ulong*)(ptr + In.Tick) = 0ul;
                EndWrite(seq);
                view?.SafeMemoryMappedViewHandle.ReleasePointer();
                ptr = null;
            }
            SentFlags = 0u;
            view?.Dispose();
            file?.Dispose();
            view = null;
            file = null;
        }
    }
}
