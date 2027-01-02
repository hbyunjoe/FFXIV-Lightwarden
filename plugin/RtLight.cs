using System;
using System.Collections.Generic;
using System.IO.MemoryMappedFiles;
using System.Text;
using System.Threading;
using Dalamud.Bindings.ImGui;

namespace Lightwarden;

internal sealed unsafe class RtLightBlock : IDisposable
{
    private const string MappingName = @"Local\Lightwarden.RTLight.v1";
    private const int Size = 8192, OutAt = 1024, TextAt = OutAt + 48, TextMost = 7100;
    private const uint Magic = 0x4C54524Cu, Version = 1u;

    public const uint Blur = 1u << 0, BlurCompare = 1u << 1, ReflAll = 1u << 2, ReflFirst = 1u << 3, ReflGear = 1u << 4, Sight = 1u << 5;
    public const uint Gi = 1u << 8, GiCompare = 1u << 9, GiFilter = 1u << 10, GiPass = 1u << 11, GiStill = 1u << 12, GiGlow = 1u << 13, GiHits = 1u << 14, GiShine = 1u << 15, Paths = 1u << 16;
    public const uint Rr = 1u << 18;
    public const uint RrKept = 1u << 19, RrRaw = 1u << 20;
    public const uint GiAim = 1u << 21, Spells = 1u << 22, OneLight = 1u << 23, NoSunMaps = 1u << 24;
    public const uint AirCells = 1u << 25;
    public const uint Late = 1u << 26;
    public const uint Glass = 1u << 6;
    public const uint Shared = 1u << 0, Direct = 1u << 1, Rest = 1u << 2, OwnBase = 1u << 3, Rough = 1u << 4;
    public const uint Waves = 1u << 5, Join = 1u << 6, MirrorPaths = 1u << 7;
    public const uint LightSemi = 1u << 8;
    public const uint Still = 1u << 9;
    public const uint NoLook = 1u << 10;
    public const uint Lean = 1u << 12, Known = 1u << 13, Room = 1u << 14;
    public const uint Places = 1u << 15, FarHalf = 1u << 16, NoSearch = 1u << 17, NoContact = 1u << 18;
    public const uint Sorted = 1u << 19, SortedMade = 1u << 20;
    public const uint Packed = 1u << 23;
    public const uint LeftList = 1u << 24;
    public const uint Made = 1u << 25, MadeLow = 1u << 26;
    public const uint WaterBare = 1u << 27;
    public const uint AimList = 1u << 28;
    public const uint HalfRays = 1u << 21, CellTurns = 1u << 22;
    public const uint Compute = 1u << 11;
    public const uint Said3 = 1u << 31, Leaves = 1u << 0, UiThrough = 1u << 1;
    public const uint RoomBig = 1u << 2, FewLooks = 1u << 3, PathPick = 1u << 4;
    public const uint OnePass = 1u << 10, OneGo = 1u << 11, Quarter = 1u << 12;
    public const uint Unshone = 1u << 13;
    public const uint EachFaint = 1u << 14, LeafSides = 1u << 15, AsOften = 1u << 16;
    public const uint AllAlike = 1u << 17, PathAll = 1u << 18;
    public const uint CubeSky = 1u << 19;
    public const uint Unread = 1u << 21;
    public const uint Holes = 1u << 22;
    public const uint Blurry = 1u << 23;
    public const uint ReadAll = 1u << 24, AoDrawn = 1u << 25;
    public const uint NoBlades = 1u << 26, NoBladesGi = 1u << 27, BladesUnseen = 1u << 28;
    public const uint CellsWait = 1u << 29, MoversStill = 1u << 30;
    public const uint SunApart = 1u << 20;
    public const uint Unlearnt = 1u << 9;
    public const uint Unsettled = 1u << 8;
    public const uint UiLayer = 1u << 5;
    public const uint SkyWay = 1u << 6, FogSeen = 1u << 7;
    public const uint Floors = 1u << 0, NoGround = 1u << 1;
    public const uint Singly = 1u << 2;
    public const uint SunAll = 1u << 3;
    public const uint Regen = 1u << 4, RegenRefl = 1u << 5, RegenDry = 1u << 6;
    public const uint Drawn = 1u << 7;
    public const uint RoomNeed = 1u << 8;
    public const uint Air = 1u << 9;
    public const uint FarWater = 1u << 10;
    public const uint NoHairSkin = 1u << 11;
    public const uint NoWorn = 1u << 13;
    public const uint CleanShade = 1u << 17, CleanNone = 1u << 18;
    public const uint NoCalm = 1u << 19;
    public const uint NoFineShine = 1u << 21;
    public const uint NoWaterOwn = 1u << 20;
    public const uint Scene = 1u << 14, CutAnew = 1u << 15, CutTurns = 1u << 16;
    public const uint RegenApart = 1u << 12;
    public const uint CanBlur = 1u, CanSight = 2u, CanGi = 4u, CanPaths = 8u;

    /// <summary>The numbers beside the switches, as the add-on reads them.</summary>
    public struct Numbers
    {
        public float BlurStrength;
        public uint GiMode, GiView;
        public float GiStrength, GiReach;
        public uint GiLinks, GiRays;
        public float GiKeep, GiCell;
        public uint Bounces, PathsAPixel;
        public float Clamp;
        public uint GiDiv;
        public float GiFine;
        public float GiFlat;
        public float RrPlain;
        public float RrKeptPlain;
        public uint RrRays;
        public float Haze;
        public float GiSky;
        public float Mist;
        public uint Flags2;
        public uint MadeRests;
        public uint Flags3;
        public float RrMost;
        public float LampEdge;
        public float RrCalm;
        public uint Flags4;
    }

    private MemoryMappedFile? file;
    private MemoryMappedViewAccessor? view;
    private byte* ptr;
    private bool failed;
    public string Error { get; private set; } = "";
    public uint Caps { get; private set; }

    private bool Open()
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

    /// <summary>Once a frame: the switches and numbers, with the tick that says the plugin is here (the add-on turns all of it off five seconds after the last).</summary>
    public void Publish(uint flags, in Numbers n)
    {
        if (!Open()) return;
        var seqPtr = (uint*)(ptr + 8);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)(ptr + 0) = Magic; *(uint*)(ptr + 4) = Version;
        *(ulong*)(ptr + 16) = (ulong)Environment.TickCount64;
        *(uint*)(ptr + 24) = flags;
        *(float*)(ptr + 28) = n.BlurStrength;
        *(uint*)(ptr + 32) = n.GiMode; *(uint*)(ptr + 36) = n.GiView;
        *(float*)(ptr + 40) = n.GiStrength; *(float*)(ptr + 44) = n.GiReach;
        *(uint*)(ptr + 48) = n.GiLinks; *(uint*)(ptr + 52) = n.GiRays;
        *(float*)(ptr + 56) = n.GiKeep; *(float*)(ptr + 60) = n.GiCell;
        *(uint*)(ptr + 64) = n.Bounces; *(uint*)(ptr + 68) = n.PathsAPixel; *(float*)(ptr + 72) = n.Clamp;
        *(uint*)(ptr + 76) = n.GiDiv; *(float*)(ptr + 80) = n.GiFine;
        *(float*)(ptr + 84) = n.GiFlat;
        *(float*)(ptr + 88) = n.RrPlain; *(uint*)(ptr + 92) = n.RrRays; *(float*)(ptr + 96) = n.RrKeptPlain;
        *(float*)(ptr + 100) = n.Haze;
        *(float*)(ptr + 104) = n.GiSky; *(float*)(ptr + 108) = n.Mist; *(uint*)(ptr + 112) = n.Flags2;
        *(uint*)(ptr + 116) = n.MadeRests;
        *(uint*)(ptr + 120) = n.Flags3; *(float*)(ptr + 124) = n.RrMost;
        *(float*)(ptr + 128) = n.LampEdge; *(float*)(ptr + 132) = n.RrCalm; *(uint*)(ptr + 136) = n.Flags4;
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    /// <summary>(Package 177) What of it runs (Out.state's bits: 8 the sun's shadow maps are the rays') and the presents counted; 0.</summary>
    public uint State(out uint presents)
    {
        presents = 0;
        if (ptr == null) return 0u;
        var seqPtr = (uint*)(ptr + OutAt);
        for (var k = 0; k < 4; k++)
        {
            var a = Volatile.Read(ref *seqPtr);
            if (a == 0u) return 0u;
            if ((a & 1u) != 0u) continue;
            presents = *(uint*)(ptr + OutAt + 4);
            var s = *(uint*)(ptr + OutAt + 12);
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) == a) return s;
        }
        return 0u;
    }

    /// <summary>The add-on's own words (lines), or none.</summary>
    public string Read(out uint presents)
    {
        presents = 0;
        if (ptr == null) return "";
        var seqPtr = (uint*)(ptr + OutAt);
        for (var k = 0; k < 4; k++)
        {
            var a = Volatile.Read(ref *seqPtr);
            if (a == 0u) return "";
            if ((a & 1u) != 0u) continue;
            presents = *(uint*)(ptr + OutAt + 4);
            var caps = *(uint*)(ptr + OutAt + 8);
            var len = (int)Math.Min(*(uint*)(ptr + OutAt + 24), (uint)TextMost);
            var text = Encoding.UTF8.GetString(ptr + TextAt, len);
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) != a) continue;
            Caps = caps;
            return text;
        }
        return "";
    }

    public void Dispose()
    {
        if (ptr != null)
        {
            try { Publish(0u, default); } catch { }
            try { view?.SafeMemoryMappedViewHandle.ReleasePointer(); } catch { }
        }
        ptr = null;
        try { view?.Dispose(); } catch { }
        try { file?.Dispose(); } catch { }
        view = null; file = null;
        failed = true;
    }
}

public sealed partial class Plugin
{
    internal readonly RtLightBlock rtLight = new();
    internal bool rtM2 = false;
    internal bool rtM2Blur = true, rtM2Each = true, rtM2First = true, rtM2Metal = true, rtM2Sight = true;
    internal float rtM2BlurStrength = 1f;
    internal bool rtM2BlurCompare;
    internal bool rtGi = true, rtGiGlow = false, rtGiHits = true, rtGiShine = true, rtGiPass = true;
    internal float rtGiFine = 0f, rtGiBumps = 1f;
    internal float rtGiSky = 0.67f;
    internal int rtGiHow = 0;
    internal int rtGiRaysFor = 0;
    internal float rtGiStrength = 1f, rtGiKeep = 0.5f, rtGiReach = 1f;
    internal int rtGiLinks = 0;
    internal int rtGiRays = 512;
    internal bool rtGiCompare, rtGiStill, rtGiFilter = true;
    internal int rtGiView;
    internal bool rtPaths = false;
    internal int rtPathBounces = 1, rtPathsAPixel = 1;
    internal float rtPathClamp = 16f;
    internal bool rtRr = true;
    internal int rtCutWay = 1;
    internal const int RtCutsAddon = 40120;
    internal int rtRrClean = 0;
    internal static readonly string[] RtRrCleans = { "Bright finds, people and the shade", "The shade alone", "Nothing" };
    internal bool rtFineShine = true;
    internal bool rtRrWater = true;
    internal bool rtCalmGi = true;
    internal const int RtCleanAddon = 40126;
    internal const int RtRrWaterAddon = 40128;
    internal const int RtFineShineAddon = 40130;
    internal bool rtRegen = false, rtRegenRefl = true;
    internal bool rtRegenOne = true;
    internal bool rtRegenDry = false;
    internal float rtRrPlain = 4f;
    internal int rtRrRays = 0;
    internal bool rtRrKept = false;
    internal float rtRrKeptPlain = 12f;
    internal float rtRrMost = 400f;
    internal bool rtLeaves = true, rtMadeThrough = true;
    internal bool rtMadeLayer;
    internal bool rtMadeBeside;
    internal bool rtMadeLite = true;
    internal bool rtMadeAlone = true;
    internal bool rtMadePace;
    internal int rtMadeCopies;
    internal int rtMadeShown;
    internal static readonly string[] MadeShown = ["Whichever is better", "By the game's own window", "In a layer over it"];
    internal bool rtSettle = true;
    internal const int RtSettleAddon = 30921;
    internal bool rtLearn = true;
    internal const int RtLearnAddon = 30924;
    internal bool rtOnePath = false, rtOneGo = false, rtQuarter = false;
    internal const int RtOnePathAddon = 30926;
    internal bool rtShineAim = true;
    internal const int RtShineAddon = 30928;
    internal bool rtFaintTurns = true, rtLeafCells = true, rtCalmTurns = true;
    internal const int RtFaintAddon = 30929;
    internal bool rtByWorth = true, rtPathAll = false;
    internal const int RtWorthAddon = 30930;
    internal bool rtSkyAll = true;
    internal const int RtSkyAllAddon = 30931;
    internal bool rtLightFirst = true;
    internal const int RtLightFirstAddon = 30932;
    internal bool rtUnreadRests = true;
    internal const int RtUnreadAddon = 30933;
    internal bool rtLeafHoles = true;
    internal const int RtHolesAddon = 30934;
    internal bool rtBlurryTurns = false;
    internal const int RtBlurryAddon = 30935, RtMeterAddon = 30935;
    internal bool rtTells = true, rtAoAlone = true;
    internal bool rtBlades = true, rtBladesGi = true;
    internal const int RtTellsAddon = 30936;
    internal bool rtBehind = true, rtMovers = true;
    internal bool rtMadeHeld = true, rtGround = true;
    internal const int RtGroundAddon = 30944;
    internal const int RtBehindAddon = 30938;
    internal bool rtSkyWay = true, rtFogSeen = true;
    internal const int RtWayAddon = 30919;
    internal bool rtFloors = true;
    internal bool rtAirPeople = true;
    internal const int RtAirPeopleAddon = 40100;
    internal bool rtFarWater;
    internal const int RtFarWaterAddon = 40104;
    internal bool rtHairSkin = true;
    internal const int RtHairSkinAddon = 40114;
    internal bool rtWorn = true;
    internal const int RtWornAddon = 40118;
    internal const int RtFloorsAddon = 30943;
    internal bool RtFloorsAsked => rtFloors && RtWantsWorld && rtZone && config.Fog && config.FogPools && AddonMinorNow >= RtFloorsAddon;
    internal const int RtMadeLayerAddon = 30918;
    internal const int RtLeavesAddon = 30915;
    internal bool rtRoomBig = false, rtFewLooks = false, rtPathPick = true;
    internal const int RtNeedAddon = 30916;
    internal bool rtRrRaw = false;
    internal bool rtGlass = false;
    internal bool rtGiAim = false, rtOneLight = false, rtNoSunMaps = false, rtSpells = false, rtHaze = false;
    internal float rtHazeK = 1f;
    internal bool rtHazeCells = false, rtMist = false;
    internal float rtMistK = 1f;
    internal const int RtAirAddon = 30893;
    internal bool rtLate = true;
    internal const int RtLateAddon = 30894;
    internal bool rtShared = true, rtDirect = true, rtRest = true, rtOwnBase = true, rtRough = true;
    internal const int RtOnceAddon = 30895;
    internal bool rtJoin = true, rtWaterWaves = false, rtMirrorPaths = false;
    internal bool rtLightSemi = false;
    internal float rtRrCalm = 0f;
    internal const int RtCalmAddon = 30927;
    internal float rtLampEdge = 0.3f;
    internal const int RtEdgeAddon = 30923;
    internal const int RtSemiAddon = 30898;
    internal bool rtStill = false;
    internal const int RtStillAddon = 30899;
    internal bool rtNoLook;
    internal bool rtCompute = false;
    internal const int RtComputeAddon = 30901;
    internal bool rtLean = true, rtKnown = true, rtRoom = true;
    internal const int RtLeanAddon = 30902;
    internal bool rtPlaces = true, rtFarHalf = false, rtNoSearch = false, rtNoContact = false;
    internal bool rtPeopleGo = true;
    internal bool rtMoved = true;
    internal bool rtRoomNeed;
    internal bool rtSunFirst = true;
    internal const int RtPlacesAddon = 30903;
    internal bool rtSorted = false;
    internal const int RtSortedAddon = 30904;
    internal bool rtHalfRays = false, rtCellTurns = false;
    internal const int RtHalfAddon = 30905;
    internal bool rtPacked = true;
    internal const int RtPackedAddon = 30906;
    internal bool rtLeftList = true;
    internal const int RtLeftAddon = 30907;
    internal bool rtAimList = true;
    internal const int RtAimListAddon = 30910;
    internal const int RtPathListAddon = 30912;
    internal bool rtAoRest = true;
    internal const int RtJoinAddon = 30896;
    private const int RtSunAtlasWidth = 2048;
    private long rtMapsSince, rtMapsLast, rtMapsBeatAt;
    private uint rtMapsBeat;
    private bool rtMapsSmall;
    private int RtSunAtlas(long now)
    {
        if (!(LwOn && rtMaster && !RtRests && rtWorld && rtSun && rtNoSunMaps) || rtTries != null) { rtMapsSmall = false; rtMapsSince = 0; return 0; }
        if (state == "Loading") rtMapsLast = now;
        else
        {
            var s = rtLight.State(out var presents);
            if (presents != rtMapsBeat) { rtMapsBeat = presents; rtMapsBeatAt = now; }
            if ((s & 8u) != 0u && now - rtMapsBeatAt < 1000)
            {
                if (rtMapsSince == 0) rtMapsSince = now;
                rtMapsLast = now;
                if (now - rtMapsSince >= 5000) rtMapsSmall = true;
            }
            else { rtMapsSince = 0; if (now - rtMapsLast > 20000) rtMapsSmall = false; }
        }
        return rtMapsSmall ? RtSunAtlasWidth : 0;
    }
    internal bool rtMade = false, rtMadeLow = true;
    internal const int RtMadeAddon = 30908;
    internal bool rtWaterSeen = false;
    internal const int RtPassAddon = 30888;

    private static readonly string[] RtGiHows = { "A: a whole ray a pixel", "B: the cells' light and a short ray" };
    private static readonly string[] RtGiRaysFors = { "One for a block of 2 x 2 pixels", "One for every other pixel", "One for each pixel" };
    private static readonly string[] RtGiLinkNames = { "36", "64" };
    private static readonly string[] RtRrRaysFors = { "One for each pixel", "One for two pixels", "One for four pixels" };
    private const float RtRrNone = 32.5f;
    private const float RtRrMostNone = 2000f;
    internal bool rtRender = false, rtRenderClosed = false;
    internal const int RtRenderAddon = 30887;
    /// <summary>The render is ticked, and what it is made of is on.</summary>
    internal bool RtRenderReady => rtRender && RtWantsWorld && rtGi && AddonMinorNow >= RtRenderAddon;

    /// <summary>Its boxes, on the Camera page, under "Stacked depth of field (GPose)".</summary>
    internal void DrawRtRender()
    {
        Ui.Checkbox("Path-traced render##rtrender", ref rtRender);
        if (ImGui.IsItemHovered()) Ui.Tip("Take then adds up whole paths of light, up to eight bounces, every ray new and nothing smoothed, with a real "
            + "lens's blur: what the live picture tries to be. It needs path tracing with \"Bounced light\" on, and NVIDIA DLSS running in the "
            + "game. 1024 frames leave little grain, most of it in dark rooms.\nCost: slow frames while it runs.");
        if (!rtRender) return;
        ImGui.Indent();
        Ui.Checkbox("Its lens closed: everything sharp##rtrenderclosed", ref rtRenderClosed);
        if (ImGui.IsItemHovered()) Ui.Tip("No blur, and the camera stays where it is. Only so can it be compared with the live picture: how far that "
            + "was off is in path tracing's numbers afterwards.\nCost: none.");
        if (AddonMinorNow < RtRenderAddon) ImGui.TextDisabled(NeedsAddon);
        else if (!RtWantsWorld || !rtGi) ImGui.TextDisabled("(needs path tracing with \"Bounced light\" on)");
        ImGui.Unindent();
    }
    internal static readonly string[] RtGiViews =
    {
        "Nothing (the picture as it is)", "The bounced light alone", "Its shade alone", "The cells, a colour each",
        "The bounced light a cell remembers", "B: the far light", "B: what near things block of it", "B: what near things add",
        "The cells' links (red no cell, blue none yet)", "AMD's Ray Regeneration: what it is given",
    };

    /// <summary>The bounced light wants the rays' world (and with it the game's lamps for its hits).</summary>
    internal bool RtWantsGi => RtWantsWorld && rtGi;

    /// <summary>(Package 173) Which way the camera looks, and the cosine at the picture's corner (0: not known, or an older add-on).</summary>
    private System.Numerics.Vector4 RtCamWay()
    {
        if (AddonMinorNow < RtAirAddon || !haveSnapshot || !current.HasLens) return default;
        var to = current.CameraLookAt - current.CameraOrigin;
        var len = to.Length();
        var t = MathF.Tan(0.5f * current.FoV);
        if (!(len > 1e-4f) || !(t > 0f) || !(current.AspectRatio > 0f)) return default;
        return new System.Numerics.Vector4(to / len, 1f / MathF.Sqrt(1f + t * t * (1f + current.AspectRatio * current.AspectRatio)));
    }

    private long rtLightLiveAt;
    private uint rtLightPresents;
    private string rtLightText = "";

    /// <summary>Once a frame (RtFrame, after the first block).</summary>
    private void RtLightFrame()
    {
        var world = RtWantsWorld;
        var refl = world && rtRefl && rtM2;
        var flags = (refl && rtM2Blur ? RtLightBlock.Blur | (rtM2BlurCompare ? RtLightBlock.BlurCompare : 0u) : 0u)
            | (refl && rtM2Each ? RtLightBlock.ReflAll : 0u) | (refl && rtM2First ? RtLightBlock.ReflFirst : 0u)
            | (refl && rtM2Metal ? RtLightBlock.ReflGear : 0u)
            | (refl && rtM2Each && rtGlass ? RtLightBlock.Glass : 0u)
            | (rtM2Sight && (refl || RtWantsGi) ? RtLightBlock.Sight : 0u)
            | (RtWantsGi
                ? RtLightBlock.Gi | (rtGiCompare ? RtLightBlock.GiCompare : 0u) | (rtGiFilter ? RtLightBlock.GiFilter : 0u)
                  | (rtGiStill ? RtLightBlock.GiStill : 0u) | (rtGiGlow ? RtLightBlock.GiGlow : 0u) | (rtPaths ? RtLightBlock.Paths : 0u)
                  | (rtGiHits ? RtLightBlock.GiHits : 0u) | (rtGiShine ? RtLightBlock.GiShine : 0u) | (rtGiPass ? RtLightBlock.GiPass : 0u)
                  | (rtRr && !RtRegenOn ? RtLightBlock.Rr | (rtRrKept ? RtLightBlock.RrKept : 0u) | (rtRrRaw ? RtLightBlock.RrRaw : 0u) : 0u)
                  | (rtGiGlow && rtGiAim ? RtLightBlock.GiAim : 0u) | (rtOneLight ? RtLightBlock.OneLight : 0u)
                  | (rtNoSunMaps && rtSun ? RtLightBlock.NoSunMaps : 0u) | (rtHaze && rtHazeCells ? RtLightBlock.AirCells : 0u)
                : 0u)
            | (world && rtSpells ? RtLightBlock.Spells : 0u)
            | (world && rtLate ? RtLightBlock.Late : 0u);
        rtLight.Publish(flags, new RtLightBlock.Numbers
        {
            BlurStrength = Math.Clamp(rtM2BlurStrength, 0.25f, 2f),
            GiMode = rtGiHow == 1 ? 1u : 0u, GiView = (uint)Math.Clamp(rtGiView, 0, RtGiViews.Length - 1),
            GiStrength = Math.Clamp(rtGiStrength, 0f, 2f), GiReach = Math.Clamp(rtGiReach, 0.25f, 8f),
            GiLinks = rtGiLinks == 1 ? 64u : 36u, GiRays = (uint)Math.Clamp(rtGiRays, 16, 1024),
            GiKeep = Math.Clamp(rtGiKeep, 0f, 1f), GiCell = 1f,
            Bounces = (uint)Math.Clamp(rtPathBounces, 1, 4), PathsAPixel = (uint)Math.Clamp(rtPathsAPixel, 1, 4),
            Clamp = Math.Clamp(rtPathClamp, 0f, 64f),
            GiDiv = rtGiRaysFor == 2 ? 0u : rtGiRaysFor == 1 ? 1u : 2u,
            GiFine = Math.Clamp(rtGiFine, 0f, 1f), GiFlat = 1f - Math.Clamp(rtGiBumps, 0f, 1f),
            RrPlain = 1f + Math.Clamp(rtRrPlain, 0f, 32f),
            RrKeptPlain = rtRrKeptPlain > RtRrNone ? 65f : 1f + Math.Clamp(rtRrKeptPlain, 0f, 32f),
            RrRays = rtRrRays == 2 ? 4u : rtRrRays == 1 ? 2u : 1u,
            Haze = RtWantsGi && rtHaze ? Math.Clamp(rtHazeK, 0f, 1f) : 0f,
            GiSky = 1f + Math.Clamp(rtGiSky, 0f, 2f),
            Mist = rtMist && config.Fog ? Math.Clamp(rtMistK, 0f, 2f) : 0f,
            MadeRests = 0u,
            Flags3 = RtLightBlock.Said3 | (rtLeaves ? RtLightBlock.Leaves : 0u) | (rtMadeThrough ? RtLightBlock.UiThrough : 0u)
                | (rtMadeThrough && rtMadeLayer ? RtLightBlock.UiLayer : 0u)
                | (rtSkyWay ? RtLightBlock.SkyWay : 0u) | (rtFogSeen ? RtLightBlock.FogSeen : 0u) | (rtSettle ? 0u : RtLightBlock.Unsettled)
                | (rtLearn ? 0u : RtLightBlock.Unlearnt)
                | (rtOnePath ? RtLightBlock.OnePass | (rtOneGo ? RtLightBlock.OneGo : 0u) : 0u) | (rtHalfRays && rtQuarter ? RtLightBlock.Quarter : 0u)
                | (rtShineAim ? 0u : RtLightBlock.Unshone)
                | (rtFaintTurns ? 0u : RtLightBlock.EachFaint) | (rtLeafCells ? 0u : RtLightBlock.LeafSides) | (rtCalmTurns ? 0u : RtLightBlock.AsOften)
                | (rtByWorth ? 0u : RtLightBlock.AllAlike) | (rtOnePath && rtPathAll ? RtLightBlock.PathAll : 0u)
                | (rtSkyAll ? 0u : RtLightBlock.CubeSky) | (rtLightFirst ? 0u : RtLightBlock.SunApart)
                | (rtUnreadRests ? 0u : RtLightBlock.Unread) | (rtLeafHoles ? RtLightBlock.Holes : 0u)
                | (rtFaintTurns && rtBlurryTurns ? RtLightBlock.Blurry : 0u)
                | (rtTells ? 0u : RtLightBlock.ReadAll) | (rtAoAlone ? 0u : RtLightBlock.AoDrawn)
                | (rtBehind ? 0u : RtLightBlock.CellsWait) | (rtMovers ? 0u : RtLightBlock.MoversStill)
                | (rtBlades ? 0u : RtLightBlock.NoBlades) | (rtBladesGi ? 0u : RtLightBlock.NoBladesGi) | (rtGrass ? 0u : RtLightBlock.BladesUnseen)
                | (rtRoomBig ? RtLightBlock.RoomBig : 0u) | (rtFewLooks ? RtLightBlock.FewLooks : 0u) | (rtPathPick ? RtLightBlock.PathPick : 0u),
            RrMost = rtRrMost >= RtRrMostNone ? 1f : 1f + Math.Clamp(rtRrMost, 20f, RtRrMostNone),
            LampEdge = 1f + (float.IsFinite(rtLampEdge) ? Math.Clamp(rtLampEdge, 0f, 3f) : 1f),
            RrCalm = float.IsFinite(rtRrCalm) ? Math.Clamp(rtRrCalm, 0f, 1f) : 0f,
            Flags4 = (rtFloors && config.Fog && config.FogPools ? RtLightBlock.Floors : 0u)
                | (RtWantsGi && rtAirPeople && config.Fog ? RtLightBlock.Air : 0u)
                | (rtGround ? 0u : RtLightBlock.NoGround)
                | (rtPeopleGo ? 0u : RtLightBlock.Singly)
                | (rtMoved ? 0u : RtLightBlock.Drawn)
                | (rtRoomNeed ? RtLightBlock.RoomNeed : 0u)
                | (rtFarWater ? RtLightBlock.FarWater : 0u)
                | (rtSunFirst ? 0u : RtLightBlock.SunAll)
                | (rtHairSkin ? 0u : RtLightBlock.NoHairSkin)
                | (rtWorn ? 0u : RtLightBlock.NoWorn)
                | (state == "Cutscene" ? RtLightBlock.Scene : 0u) | (rtCutWay == 1 ? RtLightBlock.CutAnew : rtCutWay == 2 ? RtLightBlock.CutTurns : 0u)
                | (rtRrClean == 1 ? RtLightBlock.CleanShade : rtRrClean == 2 ? RtLightBlock.CleanNone : 0u) | (rtCalmGi ? 0u : RtLightBlock.NoCalm)
                | (rtRrWater ? 0u : RtLightBlock.NoWaterOwn)
                | (rtFineShine ? 0u : RtLightBlock.NoFineShine)
                | (RtWantsGi && RtRegenOn ? RtLightBlock.Regen | (rtRegenRefl ? RtLightBlock.RegenRefl : 0u) | (rtRegenDry ? RtLightBlock.RegenDry : 0u) | (rtRegenOne ? 0u : RtLightBlock.RegenApart) : 0u),
            Flags2 = !world ? 0u : (rtShared ? RtLightBlock.Shared : 0u) | (rtDirect ? RtLightBlock.Direct : 0u) | (rtRest ? RtLightBlock.Rest : 0u)
                | (rtOwnBase ? RtLightBlock.OwnBase : 0u) | (rtRough ? RtLightBlock.Rough : 0u) | (rtJoin ? RtLightBlock.Join : 0u)
                | (rtWaterWaves ? RtLightBlock.Waves : 0u) | (rtMirrorPaths ? RtLightBlock.MirrorPaths : 0u)
                | (rtLightSemi && rtOneLight ? RtLightBlock.LightSemi : 0u) | (rtStill ? RtLightBlock.Still : 0u)
                | (rtNoLook ? RtLightBlock.NoLook : 0u) | (rtCompute ? RtLightBlock.Compute : 0u)
                | (rtLean ? RtLightBlock.Lean : 0u) | (rtKnown ? RtLightBlock.Known : 0u) | (rtRoom ? RtLightBlock.Room : 0u)
                | (rtPlaces ? RtLightBlock.Places | (rtFarHalf ? RtLightBlock.FarHalf : 0u) : 0u)
                | (rtSorted ? RtLightBlock.Sorted : 0u) | (SweepRunning ? RtLightBlock.SortedMade : 0u)
                | (rtMade && (!SweepRunning || rtMadeTried) ? RtLightBlock.Made | (rtMadeLow ? RtLightBlock.MadeLow : 0u) : 0u)
                | (rtWaterSeen ? 0u : RtLightBlock.WaterBare)
                | (rtPacked ? RtLightBlock.Packed : 0u) | (rtLeftList ? RtLightBlock.LeftList : 0u) | (rtAimList ? RtLightBlock.AimList : 0u)
                | (rtHalfRays ? RtLightBlock.HalfRays : 0u) | (rtCellTurns ? RtLightBlock.CellTurns : 0u)
                | (rtNoSearch ? RtLightBlock.NoSearch : 0u) | (rtNoContact ? RtLightBlock.NoContact : 0u),
        });
    }

    /// <summary>The add-on's words about them (while the tab is drawn), a line each; none from an older add-on.</summary>
    private List<string> RtLightLines()
    {
        var text = rtLight.Read(out var presents);
        var now = Environment.TickCount64;
        if (presents != rtLightPresents) { rtLightPresents = presents; rtLightLiveAt = now; rtLightText = text; }
        else if (now - rtLightLiveAt > 2000) rtLightText = "";
        var lines = new List<string>();
        foreach (var l in rtLightText.Split('\n'))
            if (l.Length > 0) lines.Add(l);
        return lines;
    }
    private bool RtLightAnswers => rtLight.Caps != 0u && Environment.TickCount64 - rtLightLiveAt <= 2000;

    private sealed partial class BridgeWindow
    {
        private const ImGuiHoveredFlags RtGreyedToo = ImGuiHoveredFlags.AllowWhenDisabled;
    }
}
