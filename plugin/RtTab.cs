using System.Globalization;
using System.Text;
using Dalamud.Bindings.ImGui;

namespace Lightwarden;

public sealed partial class Plugin
{
    internal readonly RtBridge rt = new();
    private readonly RtWaves rtWaves = new();
    private readonly RtMoves rtMoves = new();

    internal bool rtMaster;
    internal bool rtBridgeTest;
    internal bool rtBridgeShow = true;
    internal bool rtWorld;
    internal int rtView = (int)RtBridge.ViewNone;
    internal float rtOpacity = 1f;
    internal float rtAoReach = 4f;
    internal float rtAoStrength = 1f;
    internal int rtAoRays = 1;
    internal float rtBiasCm = 1.5f;
    internal float rtWorldReach = 60f;
    internal bool rtSun = true;
    internal int rtSunMode;
    internal bool rtSunCompare;
    internal int rtSunRays = 2;
    internal float rtSunStrength = 1f;
    internal bool rtSunHistory = true;
    internal float rtSunKeep = 0.88f;
    internal bool rtSunSigma = true;
    internal bool rtStab;
    private bool rtCapsSigma;
    internal bool rtLamps = true;
    internal bool rtLampsCompare;
    internal bool rtLampsShow;
    internal int rtLampRays = 1;
    internal bool rtLampsHistory = true;
    internal float rtLampKeep = 0.88f;
    internal bool rtLampsSigma = true;
    internal bool rtLampWhy;
    private bool rtCapsSigmaLamps;
    internal bool rtReg = true;
    internal bool rtRegCompare;
    internal bool rtRegShow;

    /// <summary>(the world around you) The lamp bake reads everything round you for the rays, lamps or not.</summary>
    internal bool RtWantsWorld => LwOn && rtMaster && rtWorld && !RtRests && RtCanBe;
    private bool RtCanBe => !PublicBuild || AddonMinorNow == 0 || AddonMinorNow >= CountedFrom;
    private const long RtHoldMs = 180_000;
    private long rtWantedAt;
    private uint rtWantedIn;
    internal bool RtHoldsWorld => RtWantsWorld || (LwOn && rtWorld && rtWantedAt != 0 && Environment.TickCount64 - rtWantedAt < RtHoldMs &&
                                                   rtWantedIn == (uint)Client.TerritoryType);
    internal bool RtHoldsZone => RtHoldsWorld && rtZone && rtCapsZone;
    internal bool rtZone, rtZoneLists = true;
    private bool rtCapsZone;
    internal bool RtWantsZone => RtWantsWorld && rtZone && rtCapsZone;
    internal bool rtZoneLamps;
    private bool rtCapsZoneLamps;
    internal bool RtWantsZoneLamps => RtWantsZone && (rtReg || RtWantsHitGame) && rtZoneLamps && rtCapsZoneLamps;
    internal bool RtHoldsZoneLamps => RtHoldsZone && (rtReg || (((rtRefl || rtGi) && rtHitGame || rtOneLight) && rtCapsHitGame))
        && rtZoneLamps && rtCapsZoneLamps;
    /// <summary>(package 141) The game's own lamps light what the reflections' rays hit (RtLamps.cs).</summary>
    internal bool RtWantsHitGame => RtWantsWorld && ((rtRefl || rtGi) && rtHitGame || rtOneLight) && rtCapsHitGame;
    internal bool rtDynamic;
    private bool rtCapsDynamic;
    private int rtCapsIn;
    private const int RtCapsEvery = 30;
    private readonly float[] rtDynRows = new float[RtBridge.DynMax * 12];
    private bool rtDynSent;
    internal bool RtWantsDynamic => RtWantsWorld && rtDynamic && rtCapsDynamic;
    internal bool rtChara;
    private bool rtCapsChara;
    internal int rtCharaNearest;
    internal int rtCharaAuto;
    private long rtCharaAutoAt, rtCharaAutoBackAt;
    private int rtCharaAutoIn, rtCharaAutoWait = RtCharaAutoWaitMin, rtCharaAutoFull;
    internal const uint RtCharaNearNumberAddonMinor = 30815;
    private uint rtCharaAutoPresents;
    private const int RtCharaAutoEvery = 15, RtCharaAutoWaitMin = 20, RtCharaAutoWaitMax = 320;
    private float RtCharaRoomTris => AddonMinorNow >= LampBake.FineAddonMinor ? 1396736f : 262144f;
    private float RtCharaHairRoomTris => AddonMinorNow >= LampBake.FineAddonMinor ? 524288f : 65536f;
    internal const int RtCharaReachAddon = 40053;
    /// <summary>The number for the rays in use.</summary>
    internal int RtCharaNumber => rtCharaNearest > 0 ? rtCharaNearest : rtCharaAuto;

    /// <summary>Every RtCharaAutoEvery frame updates.</summary>
    private void RtCharaAutoTick()
    {
        if (!(rtChara && rtCharaNearest == 0 && RtWantsWorld && CharaBudgetLimits) || AddonMinorNow >= RtCharaReachAddon) { rtCharaAuto = 0; rtCharaAutoWait = RtCharaAutoWaitMin; return; }
        if (CharaBudgetSuspended) return;
        if (!rt.TryRead(out var r) || r.Empty || r.Presents == rtCharaAutoPresents) return;
        rtCharaAutoPresents = r.Presents;
        var now = Environment.TickCount64;
        var full = r.CharaFull + r.CharaHairFull;
        var share = MathF.Max(r.CharaTris / RtCharaRoomTris, r.CharaHairTris / RtCharaHairRoomTris);
        rtCharaAutoFull = full != 0u ? rtCharaAutoFull + 1 : 0;
        var took = r.CharaDraws + r.CharaHairDraws;
        if (rtCharaAuto > 0 && full == 0u && took != 0u && share * ((took + r.CharaBudget) / (float)took) < 0.35f)
        {
            rtCharaAuto = 0; rtCharaAutoBackAt = now;
            return;
        }
        if (rtCharaAuto == 0)
        {
            if (full != 0u && rtCharaAutoFull < 4) return;
            if (full == 0u)
            {
                if (rtCharaAutoBackAt != 0 && now - rtCharaAutoBackAt > 60000) rtCharaAutoWait = RtCharaAutoWaitMin;
                return;
            }
            if (rtCharaAutoBackAt != 0 && now - rtCharaAutoBackAt < 5000) rtCharaAutoWait = Math.Min(rtCharaAutoWait * 2, RtCharaAutoWaitMax);
            rtCharaAuto = CharaBudget.Max; rtCharaAutoAt = now;
        }
        else if (full != 0u)
        {
            var least = rtCharaNear && rtCharaYou && AddonMinorNow < RtCharaNearNumberAddonMinor ? CharaBudget.Max : 2;
            if (rtCharaAuto > least && now - rtCharaAutoAt >= 500) { rtCharaAuto--; rtCharaAutoAt = now; }
        }
        else if (rtCharaAuto < CharaBudget.Max)
        {
            if (share < 0.6f && now - rtCharaAutoAt >= 3000) { rtCharaAuto++; rtCharaAutoAt = now; }
        }
        else
        {
            var taken = r.CharaDraws + r.CharaHairDraws;
            var more = taken == 0u ? 1f : (taken + r.CharaBudget) / (float)taken;
            if (!(share * more < 0.7f)) rtCharaAutoAt = now;
            else if (now - rtCharaAutoAt >= rtCharaAutoWait * 1000L) { rtCharaAuto = 0; rtCharaAutoBackAt = now; }
        }
    }
    internal bool rtLampChara;
    private bool rtCapsLampChara;
    internal bool rtCharaHair;
    private bool rtCapsCharaHair;
    internal bool rtCharaCol;
    private bool rtCapsCharaCol;
    internal bool rtSway = true;
    private bool rtCapsSway;
    private bool rtCapsCuts;
    internal bool rtCloseup;
    private bool rtCapsCloseup;
    internal bool rtCharaYou;
    private bool rtCapsCharaYou;
    internal bool rtCharaNear;
    private bool rtCapsCharaNear;
    internal bool rtLamps4;
    private bool rtCapsLamps4;
    internal bool rtWcRays;
    private bool rtCapsWcRays;
    internal bool rtRefl = true;
    internal float rtReflRough = 0.45f, rtReflStrength = 1f;
    private bool rtCapsRefl;
    internal bool rtReflTex;
    private bool rtCapsReflTex;
    internal bool rtReflGlow;
    private bool rtCapsReflGlow;
    internal bool rtReflShow;
    private bool rtCapsReflShow;
    internal bool rtReflBack;
    private bool rtCapsReflBack;
    internal bool rtReflWater = true;
    internal bool rtWaterFull, rtWaterNoMirror, rtQueueHigh;
    private bool rtCapsWaterFull;
    private bool rtCapsHitLamps;
    internal bool rtReflFull = true, rtWaterFirst = true;
    private bool rtCapsFull;
    private RtTextures? rtTextures;
    internal bool rtHitGame = true;
    internal bool rtGrass = true;
    private bool rtCapsHitGame;
    private RtLamps? rtLampList;
    private System.Numerics.Vector4 rtCamNow;
    /// <summary>(package 120) The water's mirror switched off for the rays on water (Plugin's mirror flags read it).</summary>
    internal bool RtMirrorOff => RtWantsWorld && rtRefl && rtReflWater && rtWaterNoMirror && rtCapsReflWater && rtWaterReady &&
                                 rtWaterLiveAt != 0 && (rtWaterGoneAt == 0 || rtWaterMissedAt - rtWaterGoneAt < 10000);
    private bool rtWaterReady;
    private uint rtWaterFramesSeen, rtWaterMissedSeen;
    private long rtWaterLiveAt, rtWaterGoneAt, rtWaterMissedAt;
    private bool rtCapsReflWater;
    internal bool rtReflLight;
    internal int rtReflLightHow;
    private bool rtCapsReflLight;
    private static readonly string[] RtReflLightHows = { "Light times texture", "Remembered colour first" };
    internal int rtRaysSize;
    private bool rtCapsRaysSize;
    private static readonly string[] RtRaysSizes = { "Half (as before)", "Three quarters", "Full" };
    internal uint RtRaysPercent => rtRaysSize == 2 ? 100u : rtRaysSize == 1 ? 75u : 50u;
    internal bool rtRegChara;
    private bool rtCapsRegChara;

    private RtBridge.Reading rtLast;
    private bool rtHave;
    private uint rtPresentsSeen;
    private long rtPresentsAt;
    private bool rtFrameFailed;

    /// <summary>The line shown when the add-on says there is no baked world to trace (world_status bit 5), saying what to switch on to get one.</summary>
    private const string NoWorldHint = "No baked world here yet. It comes from the lamp bake's file: switch on \"Baked shadows "
        + "for every lamp\" (with its leaves option, for leaves' shapes) and wait a few seconds. While the rays are on, the bake reads "
        + "everything within \"World around you\" of you, lamps or not, with the ground.";

    private const string NoZoneHint = "The zone's world isn't there yet: its models are being read (the whole zone's line below says "
        + "how far). The game's own shadows show until then.";

    private const string RtNotAnswering = "The add-on isn't answering.";

    /// <summary>The switches as the add-on gets them (rt_abi.hpp's kIn*).</summary>
    private uint RtFlagsNow()
    {
        if (!LwOn || !rtMaster || RtRests) return 0u;
        return RtBridge.InMaster
            | (rtBridgeTest ? RtBridge.InBridge | (rtBridgeShow ? RtBridge.InBridgeShow : 0u) : 0u)
            | (rtWorld ? RtBridge.InWorld : 0u)
            | (rtWorld && rtSun ? RtBridge.InSun | (rtSunMode == 1 ? RtBridge.InSunBoth : 0u) | (rtSunCompare ? RtBridge.InSunCompare : 0u)
                | (rtSunHistory ? RtBridge.InSunHistory : 0u) : 0u)
            | (rtWorld && rtLamps ? RtBridge.InLamps | (rtLampsCompare ? RtBridge.InLampsCompare : 0u)
                | (rtLampsShow ? RtBridge.InLampsShow : 0u) | (rtLampsHistory ? RtBridge.InLampsHistory : 0u) : 0u)
            | (rtWorld && rtReg ? RtBridge.InReg | (rtRegCompare ? RtBridge.InRegCompare : 0u) | (rtRegShow ? RtBridge.InRegShow : 0u)
                | (rtLampsHistory ? RtBridge.InLampsHistory : 0u) : 0u)
            | (rtWorld ? RtBridge.InOneTrip | RtBridge.InTripOwn | RtBridge.InOnePass : 0u)
            | (rtWorld && rtLamps4 ? RtBridge.InLamps4 : 0u)
            | (rtWorld && rtWcRays ? RtBridge.InWcRays : 0u)
            | (rtWorld && rtGi && rtReflTex ? RtBridge.InReflTex : 0u)
            | (rtWorld && rtRefl ? RtBridge.InRefl | (rtReflTex ? RtBridge.InReflTex : 0u) | (rtReflGlow ? RtBridge.InReflGlow : 0u) : 0u)
            | (rtWorld && rtDynamic ? RtBridge.InDynamic : 0u)
            | (rtWorld && rtChara ? RtBridge.InChara | (rtLampChara ? RtBridge.InLampChara : 0u) | (rtCharaHair ? RtBridge.InCharaHair | (rtCloseup ? RtBridge.InCharaCloseup : 0u) : 0u)
                | (rtCharaYou ? RtBridge.InCharaYou | (rtCharaNear ? RtBridge.InCharaNear : 0u) : 0u) | (rtLampChara && rtRegChara ? RtBridge.InRegChara : 0u) : 0u);
    }

    /// <summary>Once a frame update, while the plugin is loaded (Plugin.Update).</summary>
    private void RtFrame()
    {
        Card.Look();
        PartTimes.At("RtSaveTick");
        RtSaveTick();
        RtTriesFrame();
        PartTimes.At("SunLeftFrame");
        SunLeftFrame();
        PartTimes.At("SunTurnsFrame");
        SunTurnsFrame();
        PartTimes.At("AheadFrame");
        AheadFrame();
        PartTimes.At("IdleResourcesFrame");
        IdleResourcesFrame();
        PartTimes.At("JointsFrame, CardLimitFrame");
        JointsFrame();
        CardLimitFrame();
        GameCopiesFrame();
        PartTimes.At("HelpersFrame");
        HelpersFrame();
        DrawListFrame();
        DrivingFrame();
        StarsFrame();
        PartTimes.At("PeopleDetailFrame");
        PeopleDetailFrame();
        PartTimes.At("rt.Publish");
        try
        {
            rt.Publish(RtFlagsNow(), (uint)Math.Clamp(rtView, 0, (int)RtBridge.ViewCount - 1), rtOpacity, rtBiasCm, rtAoReach,
                rtAoStrength, (uint)Math.Clamp(rtAoRays, 1, 4), (uint)Math.Clamp(rtSunRays, 1, 8),
                lampBake.WorldInFile ? lampBake.WorldReachInFile : MathF.Max(LampBake.ShapesReach, rtWorldReach), rtSunStrength,
                lampBake.WorldInFile ? lampBake.Seq : 0u, lampBake.WorldCentre, rtSunKeep, (uint)Math.Clamp(rtLampRays, 1, 4),
                rtLampKeep, rtReflRough, rtReflStrength, RtRaysPercent, rtWorld && rtRefl && rtReflShow,
                rtWorld && rtRefl && rtReflLight ? (rtReflLightHow == 1 ? 2u : 1u) : 0u, rtWorld && rtRefl && rtReflBack,
                rtWorld && rtRefl && rtReflWater,
                RtWantsZone ? RtBridge.ZoneOn | (lampBake.ZoneSlot == 1 ? RtBridge.ZoneSlotB : 0u)
                              | (lampBake.ZoneInData ? RtBridge.ZoneInData : 0u)
                              | (lampBake.ZoneListSlot == 1 ? RtBridge.ZoneListSlotB : 0u)
                              | (RtWantsZoneLamps
                                  ? RtBridge.ZoneLamps | (lampBake.ZoneLampSlot == 1 ? RtBridge.ZoneLampsSlotB : 0u) : 0u)
                            : 0u,
                RtWantsZone ? lampBake.ZoneSeq : 0u, lampBake.ZoneTerritory, RtWantsZone ? lampBake.ZoneListSeq : 0u,
                RtWantsZoneLamps ? lampBake.ZoneLampSeq : 0u,
                (rtWorld && rtSun && rtCapsSigma ? (rtSunSigma ? 1u : 0u) | (rtStab ? 2u : 0u) : 0u)
                | (rtWorld && (rtLamps || rtReg) && rtCapsSigmaLamps
                    ? (rtLampsSigma ? 4u : 0u) | (rtLampWhy ? 8u : 0u) : 0u),
                (rtWorld && rtRefl && rtReflWater && rtWaterFull ? RtBridge.InM2WaterFull : 0u) | (rtQueueHigh ? RtBridge.InM2QueueHigh : 0u)
                | (rtWorld && rtChara && rtCharaCol ? RtBridge.InM2CharaCol : 0u)
                | (rtWorld && rtSway ? RtBridge.InM2Sway : 0u)
                | (rtWorld && (rtRefl || rtGi) && rtReflTex && rtReflFull ? RtBridge.InM2Full : 0u)
                | (rtWorld && rtRefl && rtReflWater && rtWaterFirst ? RtBridge.InM2WaterFirst : 0u)
                | (rtWorld && (rtRefl || rtGi) && rtHitGame ? RtBridge.InM2HitGame : 0u)
                | (rtWorld && (rtRefl && rtGrass || rtBlades || rtBladesGi) ? RtBridge.InM2Grass : 0u),
                config.SoftShadowSize, config.SoftShadowMaxDistance, config.SoftShadowSharpest * 0.0015f,
                rtCamNow = haveSnapshot && current.HasLens
                    ? new System.Numerics.Vector4(current.CameraOrigin, MathF.Tan(0.5f * current.FoV)) : default);
            RtLightFrame();
            {
                rt.ZoneState(out var zoneTraced, out var zoneList, out var zoneRoom);
                lampBake.ZoneTraced = RtWantsZone ? zoneTraced : 0u;
                lampBake.ZoneListTaken = RtWantsZone ? zoneList : 0u;
                lampBake.ZoneRoom = RtWantsZone ? zoneRoom : 0u;
                rt.ZoneLampsState(out var lampsUsed, out var lampsCount, out var lampsFound);
                lampBake.ZoneLampsUsed = RtWantsZoneLamps ? lampsUsed : 0u;
                lampBake.ZoneLampsUsedCount = RtWantsZoneLamps ? lampsCount : 0u;
                lampBake.ZoneLampsFound = RtWantsZoneLamps ? lampsFound : 0u;
            }
            if (--rtCharaAutoIn <= 0) { rtCharaAutoIn = RtCharaAutoEvery; RtCharaAutoTick(); }
            if (--rtCapsIn <= 0)
            {
                rtCapsIn = RtCapsEvery;
                if (rt.TryRead(out var caps))
                {
                    rtCapsDynamic = (caps.Caps & RtBridge.CapsDynamic) != 0u;
                    rtCapsChara = (caps.Caps & RtBridge.CapsChara) != 0u;
                    rtCapsLampChara = (caps.Caps & RtBridge.CapsLampChara) != 0u;
                    rtCapsCharaHair = (caps.Caps & RtBridge.CapsCharaHair) != 0u;
                    rtCapsCloseup = (caps.Caps & RtBridge.CapsCloseup) != 0u;
                    rtCapsCharaYou = (caps.Caps & RtBridge.CapsCharaYou) != 0u;
                    rtCapsCharaNear = (caps.Caps & RtBridge.CapsCharaNear) != 0u;
                    rtCapsLamps4 = (caps.Caps & RtBridge.CapsLamps4) != 0u;
                    rtCapsWcRays = (caps.Caps & RtBridge.CapsWcRays) != 0u;
                    rtCapsRefl = (caps.Caps & RtBridge.CapsRefl) != 0u;
                    rtCapsReflTex = (caps.Caps & RtBridge.CapsReflTex) != 0u;
                    rtCapsReflGlow = (caps.Caps & RtBridge.CapsReflGlow) != 0u;
                    rtCapsReflShow = (caps.Caps & RtBridge.CapsReflShow) != 0u;
                    rtCapsReflLight = (caps.Caps & RtBridge.CapsReflLight) != 0u;
                    rtCapsReflBack = (caps.Caps & RtBridge.CapsReflBack) != 0u;
                    rtCapsReflWater = (caps.Caps & RtBridge.CapsReflWater) != 0u;
                    rtCapsWaterFull = (caps.Caps & RtBridge.CapsWaterFull) != 0u;
                    rtCapsHitLamps = (caps.Caps & RtBridge.CapsHitLamps) != 0u;
                    rtCapsCharaCol = (caps.Caps & RtBridge.CapsCharaCol) != 0u;
                    rtCapsSway = (caps.Caps & RtBridge.CapsSway) != 0u;
                    rtCapsCuts = (caps.Caps & RtBridge.CapsCuts) != 0u;
                    rtCapsFull = (caps.Caps & RtBridge.CapsFull) != 0u;
                    rtCapsHitGame = (caps.Caps & RtBridge.CapsHitGame) != 0u;
                    rtWaterReady = caps.WaterState == 1u;
                    if (rtWaterReady && caps.WaterFrames != rtWaterFramesSeen)
                    {
                        rtWaterFramesSeen = caps.WaterFrames;
                        rtWaterMissedSeen = caps.WaterMissed;
                        rtWaterLiveAt = Environment.TickCount64;
                        rtWaterGoneAt = 0;
                    }
                    else if (caps.WaterMissed != rtWaterMissedSeen)
                    {
                        rtWaterMissedSeen = caps.WaterMissed;
                        rtWaterMissedAt = Environment.TickCount64;
                        if (rtWaterGoneAt == 0) rtWaterGoneAt = rtWaterMissedAt;
                    }
                    rtCapsZone = (caps.Caps & RtBridge.CapsZone) != 0u;
                    rtCapsZoneLamps = (caps.Caps & RtBridge.CapsZoneLamps) != 0u;
                    rtCapsSigma = (caps.Caps & RtBridge.CapsSigma) != 0u;
                    rtCapsSigmaLamps = (caps.Caps & RtBridge.CapsSigmaLamps) != 0u;
                    rtCapsRaysSize = (caps.Caps & RtBridge.CapsRaysSize) != 0u;
                    rtCapsRegChara = (caps.Caps & RtBridge.CapsRegChara) != 0u;
                }
            }
            var byKey = RtWantsDynamic && RtWantsZone && AddonMinorNow >= LampBake.MovesAddonMinor;
            rtMoves.Frame(byKey ? lampBake : null);
            if (RtWantsDynamic && RtWantsZone && !byKey)
            {
                var n = lampBake.ZoneDynamicPoses(rtDynRows, out var valid, out var fileSeq, out var listSeq);
                rt.PublishDynamic(fileSeq, n, rtDynRows, valid, listSeq);
                rtDynSent = true;
            }
            else if (RtWantsDynamic && !byKey)
            {
                var n = lampBake.DynamicPoses(rt.TracedSeq(), rtDynRows, out var valid, out var fileSeq);
                rt.PublishDynamic(fileSeq, n, rtDynRows, valid);
                rtDynSent = true;
            }
            else if (rtDynSent)
            {
                rt.PublishDynamic(0u, 0, rtDynRows, 0UL);
                rtDynSent = false;
            }
            rtWaves.Frame(RtWantsWorld && rtSway && rtCapsSway, RtWantsZone && !lampBake.Between ? lampBake : null, Scanner, Client.IsGPosing);
            if (RtWantsWorld) { rtWantedAt = Environment.TickCount64; rtWantedIn = (uint)Client.TerritoryType; }
            (rtTextures ??= new RtTextures(Data)).Frame(RtHoldsWorld && (rtRefl || rtGi) && rtReflTex && rtReflFull && rtCapsFull);
            sceneLights.RaysWant = RtWantsHitGame;
            (rtLampList ??= new RtLamps()).Mate(ownLights.MateLight, config.MatePeople, config.MateScenery);
            rtLampList.Frame(RtWantsHitGame, sceneLights, ownLights, rtCamNow, lightZone, RtCamWay());
        }
        catch (Exception ex)
        {
            if (!rtFrameFailed)
                Log.Warning($"Lightwarden: the path tracing tab's settings couldn't be sent ({ex.Message}); said once.");
            rtFrameFailed = true;
        }
    }

    /// <summary>The add-on's newest numbers (Empty while there have never been any), and whether it is answering.</summary>
    private bool RtRead(out RtBridge.Reading r)
    {
        if (rt.TryRead(out var now)) { rtLast = now; rtHave = true; }
        r = rtLast;
        if (!rtHave) r.Empty = true;
        var tick = Environment.TickCount64;
        if (!r.Empty && r.Presents != rtPresentsSeen) { rtPresentsSeen = r.Presents; rtPresentsAt = tick; }
        return !r.Empty && tick - rtPresentsAt <= 1000;
    }

    private static string RtStateText(uint state) => state switch
    {
        0 => "off",
        1 => "waiting",
        2 => "running",
        3 => "failed",
        4 => "resizing",
        _ => $"unknown ({state})",
    };

    private static string RtWhyText(uint why) => why switch
    {
        1 => "the game's Direct3D 11 device has no shared fences",
        2 => "Direct3D 12 isn't available",
        3 => "the Direct3D 12 device couldn't be made",
        4 => "Direct3D 12's queue or lists couldn't be made",
        5 => "the shared fences couldn't be made",
        6 => "the shared textures couldn't be made",
        7 => "its shaders failed to compile (Lightwarden-RT-errors.txt next to the game)",
        8 => "the Direct3D 12 pipeline couldn't be made",
        9 => "the Direct3D 12 device was removed",
        10 => "a hand-off call failed",
        11 => "the frame's format isn't one it reads",
        _ => $"reason {why}",
    };

    private static string RtWorldWhyText(uint why, uint error) => why switch
    {
        RtBridge.WorldWhyBridge when error == 0x887E0003u => "Direct3D 12 couldn't be started, for another program has switched the game to Direct3D 12 files that aren't there. "
            + "OptiScaler does that on Windows 10: take it out of the game's folder, or set FsrAgilitySDKUpgrade=false in OptiScaler.ini",
        RtBridge.WorldWhyBridge => $"Direct3D 12 couldn't be started on this card (0x{error:X8}; ReShade.log says more)" + (PublicBuild ? "" : ", its own reason is under the hand-off test"),
        RtBridge.WorldWhyNoRT => "this card or its driver can't trace rays this way (it needs DXR tier 1.1)",
        RtBridge.WorldWhyShaders => "a shader or a pipeline failed",
        RtBridge.WorldWhyMemory => "a buffer or a ray tracing structure couldn't be made",
        RtBridge.WorldWhyShare => "the shared textures failed",
        RtBridge.WorldWhyRemoved => "the Direct3D 12 device was removed",
        RtBridge.WorldWhySubmit => "a Direct3D 12 or fence call failed during a frame",
        RtBridge.WorldWhyFrame => "the frame's format can't be drawn into",
        RtBridge.WorldWhyScene => "the baked world can't be used (too big, or its numbers don't add up)",
        _ => $"reason {why}",
    };

    private static readonly string[] RtSigWhys =
    {
        "", "the card can't read RGBA8 through a UAV", "NRD's instance couldn't be made",
        "NRD asks for more views than its tables hold", "a root signature couldn't be made", "a pipeline couldn't be made",
        "its descriptor heap, constants or stamps couldn't be made", "its textures couldn't be made",
        "the game's camera isn't on the CPU yet",
        "the CPU's copy of the game's camera kept differing from the GPU's", "NRD asked for a texture or more than a slot holds",
    };
    private List<string> RtSigmaLines(RtBridge.Reading r)
    {
        var lines = new List<string>();
        var why = r.SigWhy < RtSigWhys.Length ? RtSigWhys[r.SigWhy] : $"reason {r.SigWhy}";
        lines.Add(r.SigState switch
        {
            0u => "NVIDIA SIGMA: off (Lightwarden's own steadying).",
            1u => $"NVIDIA SIGMA: running ({RtN(r.SigFrames)} frames): its inputs {RtMs(r.SigPrepMs)}, SIGMA {RtMs(r.SigNrdMs)}, the "
                + $"write-back {RtMs(r.SigWriteMs)}; {RtMb(r.SigMb)}; the camera's check differed {RtN(r.SigCheckBad)} times of "
                + $"{RtN(r.SigChecks)}.",
            2u => r.SigWhy != 0u ? $"NVIDIA SIGMA: waiting: {why} (Lightwarden's own steadying meanwhile)."
                : "NVIDIA SIGMA: waiting for the game's camera (Lightwarden's own steadying meanwhile).",
            _ => $"NVIDIA SIGMA: stopped: {why} (Lightwarden's own steadying instead; ReShade.log says more).",
        });
        lines.Add("Each way, averaged since it was last switched on (from a second and a half after):");
        lines.Add("  Lightwarden's own: " + RtWayText(r.Own));
        lines.Add("  NVIDIA SIGMA: " + RtWayText(r.Sig));
        if (rtStab) lines.Add($"  The meter's own time: {RtMs(r.StabMs)} (left out of both).");
        return lines;
    }
    private List<string> RtLampSigmaLines(in RtBridge.Reading r)
    {
        var lines = new List<string>
        {
            $"The lamps: Lightwarden's own steadying {RtMs(r.ResolveLampsMs)} a frame (both sets; while SIGMA runs, only reading its "
                + "shares).",
            "  NVIDIA SIGMA for the game's lamps: " + RtLampSigmaText(r.LampReg, rtLampsSigma && rtLamps4),
            "  NVIDIA SIGMA for the lamps' own light: " + RtLampSigmaText(r.LampOwn, rtLampsSigma && rtLamps4),
        };
        if (rtLampWhy)
        {
            lines.Add("  Where Lightwarden's own steadying started over, a frame, of the lamps it steadies (a lamp on a soft edge):");
            lines.Add("    the game's lamps: " + RtLampWhyText(r.LampReg));
            lines.Add("    the lamps' own light: " + RtLampWhyText(r.LampOwn));
        }
        return lines;
    }
    private static string RtLampSigmaText(in RtBridge.LampSigma s, bool fourLamps)
    {
        var why = s.Why < RtSigWhys.Length ? RtSigWhys[s.Why] : $"reason {s.Why}";
        return s.State switch
        {
            0u => fourLamps ? "off while \"Lamp rays: up to four lamps a pixel\" is on." : "off.",
            1u => $"running ({RtN(s.Frames)} frames): its inputs {RtMs(s.PrepMs)}, SIGMA {RtMs(s.NrdMs)}, the write-back "
                + $"{RtMs(s.WriteMs)}; {RtMb(s.Mb)}; the camera's check differed {RtN(s.CheckBad)} times of {RtN(s.Checks)}.",
            2u => s.Why != 0u ? $"waiting: {why} (Lightwarden's own meanwhile)."
                : "waiting: none of these lamps traced lately (Lightwarden's own meanwhile).",
            _ => $"stopped: {why} (Lightwarden's own instead; ReShade.log says more).",
        };
    }
    private static string RtLampWhyText(in RtBridge.LampSigma s)
    {
        if (s.WhyNo == 0u || s.C0 == 0u) return "nothing counted yet (only while Lightwarden's own steadying runs).";
        var all = s.C0;
        float P(uint v) => 100f * v / all;
        var over = s.C2 + s.C3 + s.C4 + s.C5 + s.C6 + s.C7;
        return $"{RtPct(P(over))} of {RtN(s.C0)} (no history {RtPct(P(s.C7))}, new on screen {RtPct(P(s.C6))}, another surface "
            + $"{RtPct(P(s.C5))}, the brightest lamp not there last frame {RtPct(P(s.C4))}, the second {RtPct(P(s.C3))}, too "
            + $"little history {RtPct(P(s.C2))}).";
    }
    private static string RtWayText(RtBridge.Way w)
    {
        if (w.Frames == 0u) return "no frames yet.";
        var all = w.RaysMs >= 0f && w.SteadyMs >= 0f ? w.RaysMs + w.SteadyMs + MathF.Max(w.DenoiseMs, 0f) : -1f;
        var t = $"{RtN(w.Frames)} frames; the rays {RtMs(w.RaysMs)}, steadying {RtMs(w.SteadyMs)}, the mask's denoiser "
            + $"{RtMs(w.DenoiseMs)}: {RtMs(all)} together; the frame {RtMs(w.FrameMs)}; {RtMb(w.Mb)}.";
        if (w.Measured != 0u)
            t += $" Stability ({RtN(w.Measured)} frames measured): the shadows changed {RtPct(w.Change)} on average, "
                + $"{RtPct(w.Flicker)} of pixels by more than a tenth.";
        return t;
    }
    private static string RtMb(float v) =>
        v >= 0f && float.IsFinite(v) ? v.ToString("0.0", CultureInfo.InvariantCulture) + " MB" : "memory not known";
    private static string RtPct(float v) =>
        v >= 0f && float.IsFinite(v) ? v.ToString("0.00", CultureInfo.InvariantCulture) + " %" : "not measured";

    private static string RtN(uint v) => v.ToString("N0", CultureInfo.InvariantCulture);
    private static string RtMs(float v) =>
        v >= 0f && float.IsFinite(v) ? v.ToString("0.000", CultureInfo.InvariantCulture) + " ms" : "not measured";

    private string RtHandoffMs(float ms, uint state) =>
        RtMs(ms) + (ms < 0f && state == 2u && !config.GpuMeter ? " (tick Measure under GPU time per feature, Diagnostics)" : "");

    private const string RtNoNumbers = "No numbers from the add-on yet.";

    /// <summary>The hand-off test's status, a line each (the tab draws them; "Copy these numbers" copies them).</summary>
    private List<string> RtBridgeLines(in RtBridge.Reading r)
    {
        if (r.Empty) return new List<string> { RtNoNumbers };
        var st = r.BridgeStatus;
        var state = st & 15u;
        var why = (st >> 8) & 255u;
        var tier = (st >> 16) & 255u;
        var lines = new List<string> { $"State: {RtStateText(state)}." };
        if (state == 3u || why != 0u)
            lines.Add($"Stopped: {RtWhyText(why)} (error 0x{r.BridgeError:X8}). It stays stopped until the game restarts; "
                + "ReShade.log (next to the game) has the details.");
        lines.Add("The card's ray tracing level (DXR tier): "
            + (tier != 0u ? $"{tier / 10}.{tier % 10}." : state is 2u or 3u ? "none reported." : "not asked yet."));
        lines.Add("ReShade's wrapper round Direct3D 12: "
            + ((st & 16u) != 0u ? "bypassed." : "not bypassed (none seen, or not started yet)."));
        lines.Add($"Hand-offs: {RtN(r.BridgeFrames)} started, {RtN(r.BridgeOk)} back in the same frame, {RtN(r.BridgeLate)} late, "
            + $"{RtN(r.BridgeSkipped)} skipped.");
        lines.Add($"Time: Direct3D 12's own work {RtMs(r.BridgeDx12Ms)}; the whole hand-off "
            + $"{RtHandoffMs(r.BridgeHandoffMs, state)}.");
        return lines;
    }

    /// <summary>The rays' status, a line each.</summary>
    private static readonly string[] RtTripWhys =
    {
        "", "no sun seen at the shadow mask in the last two frames", "the game's camera isn't on the CPU yet",
        "the game's depth isn't the size the mask had",
        "its hand-off was left out (its slot still in use, or it failed: ReShade.log)",
        "the shadow mask came before the velocity pass",
        "held off for a second: two in a row weren't used (another hand-off came before the mask, or the mask traced again)",
        "the rays' picture isn't ready",
    };
    private static readonly string[] RtRedoWhys =
        { "another frame", "the camera", "the size", "the sun", "the softness", "the world",
          "the game's normals" };
    private string RtTripLine(in RtBridge.Reading r)
    {
        var s = $"The lighting trip (the sun's and lamps' rays sent at the game's velocity pass, waited for at the shadow mask): "
            + $"{RtN(r.TripsSent)} sent, {RtN(r.TripsUsed)} used, {RtN(r.TripsRedone)} traced again at the mask, "
            + $"{RtN(r.TripsUnused)} unused.";
        if (r.TripsRedone != 0u)
        {
            var what = new List<string>();
            for (var b = 0; b < RtRedoWhys.Length; b++) if ((r.TripRedoWhy & (1u << b)) != 0u) what.Add(RtRedoWhys[b]);
            if (what.Count > 0) s += " The last time again: " + string.Join(", ", what) + " differed.";
        }
        if (r.TripNotWhy != 0u)
            s += " Not sent last frame: " + (r.TripNotWhy < RtTripWhys.Length ? RtTripWhys[r.TripNotWhy] : $"reason {r.TripNotWhy}") + ".";
        return s;
    }
    private List<string> RtWorldLines(in RtBridge.Reading r)
    {
        if (r.Empty) return new List<string> { RtNoNumbers };
        var st = r.WorldStatus;
        var state = st & 15u;
        var why = (st >> 8) & 255u;
        var lines = new List<string> { $"State: {RtStateText(state)}" + ((st & 64u) != 0u ? ", building." : ".") };
        if (state == 3u || why != 0u)
            lines.Add($"Stopped: {RtWorldWhyText(why, r.WorldError)} (error 0x{r.WorldError:X8}). ReShade.log (next to the game) may say more.");
        if ((st & 32u) != 0u) lines.Add(RtWantsZone ? NoZoneHint : NoWorldHint);
        lines.Add($"The baked world: {RtN(r.Blas)} models, {RtN(r.Instances)} instances, {RtN(r.Triangles)} triangles, "
            + $"{RtN(r.Masks)} masks, {RtN(r.MemMb)} MB (built {RtN(r.SceneSerial)} times so far).");
        lines.Add($"Time: the last build {RtMs(r.BuildMs)}; the rays {RtMs(r.TraceMs)}; the whole hand-off, rays included, "
            + $"{RtHandoffMs(r.WorldHandoffMs, state)}.");
        lines.Add($"Where it goes, a frame: {RtN(r.HandoffsFrame)} hand-off(s); packing {RtMs(r.PackMs)}; waiting for the rays' "
            + $"picture {RtMs(r.WaitMs)}; steadying the sun's {RtMs(r.ResolveSunMs)}, the lamps' {RtMs(r.ResolveLampsMs)}.");
        lines.Add($"The rays by kind: the sun's {RtMs(r.RaysSunMs)}; the game's lamps' {RtMs(r.RaysRegMs)}; the lamps' own light's "
            + $"{RtMs(r.RaysOwnMs)}; the view's {RtMs(r.RaysViewMs)}."
            + " (One pass: the sun's is all of them in its hand-off; the lamps' only when they take their own.)");
        if (rtSun && (r.TripsSent != 0u || r.TripNotWhy != 0u)) lines.Add(RtTripLine(r));
        if (rtCompute || r.QueuePrio >> 4 != 0u)
            lines.Add("The rays run on " + (r.QueuePrio >> 4 == 1u ? "the card's compute queue (a test)." : r.QueuePrio >> 4 == 2u
                ? "the queue for everything: the card gave no compute queue." : "the queue for everything."));
        if (rtQueueHigh || (r.QueuePrio & 15u) != 0u)
            lines.Add("The rays' queue: " + ((r.QueuePrio & 15u) == 1u ? "high priority (a test)." : (r.QueuePrio & 15u) == 2u
                ? "high priority asked for, but the card refused it (normal)." : rtQueueHigh
                ? "normal priority (the high priority you asked for comes with the next start)." : "normal priority."));
        if (rtSun && (rtSunSigma || rtStab || r.Sig.Frames != 0u))
            lines.AddRange(RtSigmaLines(r));
        if ((rtLamps || rtReg) && (rtLampsSigma || rtLampWhy || r.LampOwn.Frames != 0u || r.LampReg.Frames != 0u))
            lines.AddRange(RtLampSigmaLines(r));
        var model = r.ShaderModel != 0u ? $"{r.ShaderModel >> 4}.{r.ShaderModel & 15u}" : "not asked yet";
        lines.Add($"The rays' picture: {r.Res & 0xFFFFu} x {r.Res >> 16}"
            + ((st & 16u) != 0u ? " (drawn last frame)" : " (not drawn last frame)") + $". The card's shader model: {model}.");
        lines.Add($"Frames: {RtN(r.WorldFrames)} run, {RtN(r.WorldSkipped)} skipped; {RtN(r.SunFrames)} with the rays' sun shadows, {RtN(r.LampFrames)} with the rays' lamp shadows, "
            + $"{RtN(r.RegFrames)} with the rays' shadows for the game's lamps; {RtN(r.OwnTrips)} whose lamps' own light took its "
            + "rays from the sun's hand-off.");
        if (rtWcRays)
        {
            if (r.WcBatches == 0u)
                lines.Add("World cache's rays: not in use yet (they need the GI and its world cache on, and the rays' world built).");
            else
            {
                var lat = r.WcLatMean < 0f ? "-" : r.WcLatMean.ToString("0.00", CultureInfo.InvariantCulture);
                lines.Add($"World cache's rays: {RtN(r.WcBatches)} batch(es) written, {RtN(r.WcTraced)} traced, {RtN(r.WcFrames)} filed, "
                    + $"{RtN(r.WcDropped)} dropped (no hand-off within 3 frames: those frames used the cache's own rays, {RtN(r.WcSoft)}); "
                    + $"{RtN(r.WcWaited)} frame(s) waited for a hand-off (their own lists used the cache's own rays). Filed {lat} frame(s) after writing on average, {RtN(r.WcLatMax)} at most.");
                lines.Add($"  Last read: {RtN(r.WcUpdated)} cells updated, {RtN(r.WcHits)} hits ({RtN(r.WcDynHits)} on characters or moving "
                    + $"scenery), {RtN(r.WcStale)} cells left (slot taken or cleared); sun rays at hits {RtN(r.WcSunTraced)} traced, "
                    + $"{RtN(r.WcSunSkipped)} left out (facing away, or no sun).");
                lines.Add($"  Time: Direct3D 12's rays {RtMs(r.WcMs)} (inside the whole hand-off); the cache's pass, writing and filing, "
                    + $"{RtMs(r.WcD3d11Ms)}; {RtN(r.WcKb)} KB shared.");
            }
        }
        if (rtRefl)
        {
            if (r.ReflTraced == 0u)
                lines.Add("Ray-traced reflections: not in use yet (they need Lightwarden reflections on and the rays' world built).");
            else
                lines.Add($"Ray-traced reflections: used on {RtN(r.ReflFrames)} frame(s), the probe on {RtN(r.ReflMissed)} (their hand-off couldn't "
                    + $"run); Direct3D 12's rays {RtMs(r.ReflMs)}{(rtOnePath && rtPaths ? " (if they go in one pass with the bounced light's, its time has theirs too: don't add the two)" : "")}; "
                    + $"{RtN(r.ReflKb / 1024u)} MB shared.");
            if (rtCapsWaterFull && r.ReflTraced != 0u)
                lines.Add($"  Their hits lit by the sun's own light (the game's sun pass): {RtN(r.SunLitFrames)} frame(s).");
            if (rtCapsHitLamps && r.ReflTraced != 0u)
                lines.Add(r.LampsLitFrames == 0u
                    ? "  Their hits lit by the lamps' own light: not yet (it needs the lamps' own light on, with lamps near)."
                    : $"  Their hits lit by the lamps' own light: {RtN(r.LampsLitFrames)} frame(s).");
            if (rtRefl && rtReflLight && rtCapsReflLight && r.ReflLit == 0u)
                lines.Add("  Light at their hits: ticked, but NOT running. It needs the world cache on (GI tab) and the GI "
                    + "itself on.");
            else if (rtRefl && rtReflLight && rtCapsReflLight)
                lines.Add($"  Light at their hits: running ({RtN(r.ReflLit)} frame(s)): the world cache's bounce. It lit "
                    + $"them whole, lamps included, on {RtN(r.ReflLitLamps)} (only when they have no sun's light of their own).");
            else if (rtRefl)
                lines.Add("  Light at their hits: off (\"Light the rays' hits (test)\" isn't ticked).");
            if (rtReflWater && rtCapsReflWater)
            {
                if (r.WaterState == 2u)
                    lines.Add("  Rays on water: their shaders are compiling in the background (up to a minute, the first "
                        + "time only).");
                else if (r.WaterState == 4u)
                    lines.Add("  Rays on water: NOT running. Their shaders failed to compile (see "
                        + "Lightwarden-Reflections-water-rays-errors.txt), or this card's water pass can't take them.");
                else if (r.WaterTraced == 0u)
                    lines.Add("  Rays on water: ticked, not used yet. They need water in view, Lightwarden's water reflections on "
                        + "and the ray-traced reflections above in use.");
                else
                    lines.Add($"  Rays on water: running ({RtN(r.WaterFrames)} frame(s); their trip couldn't run on "
                        + $"{RtN(r.WaterMissed)}); Direct3D 12's rays {RtMs(r.WaterMs)}."
                        + (rtWaterFull && rtCapsWaterFull ? $" A ray for each water pixel on {RtN(r.WaterFullFrames)} frame(s)." : "")
                        + (RtMirrorOff ? " The water's mirror is off for them."
                            : rtWaterNoMirror ? " The water's mirror stays on until they run." : "")
                        + (rtCapsHitLamps ? $" The sky every way where they find nothing: {RtN(r.SkyFrames)} frame(s)." : ""));
            }
            var zoneTex = rtZone && lampBake.ZoneTraced != 0u;
            var texSl = zoneTex ? lampBake.ZoneTexSlices : lampBake.TexSlices;
            var texLk = zoneTex ? lampBake.ZoneTexLooks : lampBake.TexLooks;
            var texMe = zoneTex ? lampBake.ZoneTexMeshes : lampBake.TexMeshes;
            var texDr = zoneTex ? lampBake.ZoneTexDropped : lampBake.TexDropped;
            var texNm = zoneTex ? lampBake.ZoneTexNormals : lampBake.TexNormals;
            if (rtReflTex)
                lines.Add(!rtCapsReflTex ? "Textures at the rays' hits: the ReShade add-on can't do this yet."
                    : texSl == 0 ? "Textures at the rays' hits: the world's file has no colour maps yet (it is written again within a few seconds)."
                    : $"Textures at the rays' hits: {RtN((uint)texSl)} colour map(s) of {LampBake.HitSize} x {LampBake.HitSize}, "
                        + $"{RtN((uint)texNm)} with a bump map, "
                        + $"{RtN((uint)texLk)} material(s), {RtN((uint)texMe)} mesh(es) with one; the rest keep their flat colour"
                        + (texDr > 0 ? $" ({RtN((uint)texDr)} past the limit)." : ".")
                        + (rtCapsHitLamps ? "" : " The ReShade add-on is older than the plugin: install this build's add-on."));
            if (rtReflTex && rtReflFull)
                lines.Add(!rtCapsFull ? "  Full-size textures: the ReShade add-on can't do this yet (install this build's add-on)."
                    : rtTextures?.Line() is { Length: > 0 } full ? full
                    : "  Full-size textures: on; nothing asked for yet (they need the rays' world and reflections in use).");
            if (rtHitGame)
                lines.Add("The game's lamps at the rays' hits: " + (!rtCapsHitGame
                    ? "the ReShade add-on can't do this yet (install this build's add-on)."
                    : rtLampList?.Line() is { Length: > 0 } lampLine ? lampLine + "." : "on."));
            if (rtGrass && !rtCapsHitGame)
                lines.Add("Grass in the reflections' rays: the ReShade add-on can't do this yet (install this build's add-on).");
            if (rtReflGlow)
                lines.Add(!rtCapsReflGlow ? "Glow at the rays' hits: the ReShade add-on can't do this yet."
                    : texSl == 0 ? "Glow at the rays' hits: the world's file has no colour maps yet (it is written again within a few seconds)."
                    : "Glow at the rays' hits: on. A lamp the game has switched off still glows there for now.");
        }
        if (rtZone)
        {
            lines.Add(!rtCapsZone
                ? "The whole zone: the ReShade add-on can't do this yet (install this build's add-on); the world is the 150 m round "
                    + "you meanwhile."
                : lampBake.ZoneLine());
            if (rtCapsZone)
                lines.Add($"  The add-on's top level has room for {RtN(r.ZoneRoom)} part(s); lists taken {RtN(r.ZoneLists)}, refused "
                    + $"{RtN(r.ZoneRefused)} (since the game started).");
            if (rtZoneLamps)
                lines.Add(!rtCapsZoneLamps
                    ? "Every lamp in the zone: the ReShade add-on can't do this yet (install this build's add-on)."
                    : !rtReg && !RtWantsHitGame ? "Every lamp in the zone: needs the game's lamps' rays (stage 6) on, or the game's lamps at the rays' hits."
                    : lampBake.ZoneLampsLine());
        }
        if (rtDynamic)
            lines.Add($"Moving scenery: {RtN(r.DynParts)} part(s) in the world traced ({RtN((uint)lampBake.DynKeys.Length)} in the bake's file); "
                + $"its top level built again on {RtN(r.DynBuilds)} frame(s).");
        if (rtDynamic && RtWantsZone && AddonMinorNow >= LampBake.MovesAddonMinor) lines.Add(rtMoves.Line());
        if (rtSway && rtCapsSway)
        {
            var c = CultureInfo.InvariantCulture;
            lines.Add(r.SwayMeshes == 0u ? "Trees: nothing that sways in the rays' world here."
                : r.WaveState switch
                {
                    1u => $"Trees: {RtN(r.WaveTrees)} of the nearest move in the rays' world ({RtN(r.WaveTris)} triangles), "
                        + $"{RtN(r.WaveClocks)} on the game's own clock; the wind {r.SwayWind.ToString("0.0", c)}; "
                        + (r.WaveMs >= 0f ? $"{r.WaveMs.ToString("0.00", c)} ms." : "not timed yet."),
                    2u => "Trees: they stand still: there is no wind, or none read yet (it is read once a tree is in view).",
                    3u => "Trees: they stand still: the plugin's clocks didn't reach the add-on.",
                    4u => "Trees: they stand still: their buffers couldn't be made (ReShade.log says why).",
                    _ => "Trees: they stand still.",
                });
            lines.Add(rtWaves.Line());
        }
        if (rtChara)
        {
            var cs = r.CharaStatus;
            var trouble = ((cs & 2u) != 0u ? " Its shaders failed (ReShade.log says why)." : "")
                + ((cs & 4u) != 0u ? " Its buffers couldn't be made." : "")
                + ((cs & 32u) != 0u ? " Direct3D 12's buffers for them couldn't be made (ReShade.log)." : "")
                + ((cs & 16u) != 0u ? " The GPU counted other triangles than the add-on did (a fault: please report it)." : "")
                + (r.CharaLate != 0u ? $" {RtN(r.CharaLate)} triangles were drawn after the build (left out)." : "")
                + (r.CharaMain != 0u ? $" You: {RtN(r.CharaMain)} draw(s) taken from the main pass."
                   : r.CharaLate != 0u ? " You: none taken from the main pass yet." : "");
            lines.Add($"Characters: {RtN(r.CharaDraws)} draw(s), {RtN(r.CharaTris)} triangles taken last frame; left out: "
                + (rtCharaHair ? "" : $"{RtN(r.CharaCut)} hair draw(s) (its switch is off), ") + $"{RtN(r.CharaFull)} for room, "
                + (r.CharaReach > 0f ? $"{RtN(r.CharaFar)} of people more than {r.CharaReach:0} m away (no room for more), " : "")
                + (RtCharaNumber > 0 ? $"{RtN(r.CharaBudget)} beyond the nearest, " : "")
                + $"{RtN(r.CharaOther)} other. Their structures (a few people in each) built {RtN(r.CharaBuilds)} time(s) in full, updated {RtN(r.CharaRefits)} time(s).");
            if (rtCharaHair)
                lines.Add($"  Hair: {RtN(r.CharaHairDraws)} draw(s), {RtN(r.CharaHairTris)} triangles taken last frame; {RtN(r.CharaHairFull)} left out for room"
                    + (r.CharaHairReach > 0f ? $", {RtN(r.CharaHairFar)} of people more than {r.CharaHairReach:0} m away (their bodies go in without)." : "."));
            if (rtCapsCuts)
                lines.Add($"  Cut by their textures: hair above, and {RtN(r.CutDraws)} draw(s) of lace, fur and torn cloth; {RtN(r.CutTiles)} "
                    + "textures kept" + (r.CutBare != 0u ? $"; {RtN(r.CutBare)} part(s) waiting for theirs (solid until then)." : "."));
            if (rtCharaCol && rtCapsCharaCol)
                lines.Add(r.CharaColSeen == 0u
                    ? "  Their own colours: not used yet (they need the ray-traced reflections or the world cache's rays, below)."
                    : $"  Their own colours: {RtN(r.CharaColHave)} of {RtN(r.CharaColSeen)} draw(s) have them; the rest are grey "
                        + "(not seen by the camera yet, or two people in the same gear it can't tell apart).");
            if (rtCharaAuto > 0 && rtCharaNearest == 0 && !CharaBudgetSuspended)
                lines.Add($"  Everyone didn't fit in the rays' room: only you and the {rtCharaAuto - 1} nearest go in. Everyone again when they would fit."
                    + (r.CharaFull + r.CharaHairFull != 0u ? " (Some draws are still left out for room.)" : ""));
            if (rtCharaNearest > 0 && !CharaBudgetLimits)
                lines.Add("  The nearest-first number needs the ReShade add-on 1.104 or later: everyone goes in.");
            lines.Add($"  Time: the capture {RtMs(r.CharaCapMs)} on the game's GPU, {(r.CharaCpuUs / 1000f).ToString("0.000", CultureInfo.InvariantCulture)} ms "
                + $"on the drawing thread; Direct3D 12's copy and builds {RtMs(r.CharaBuildMs)} (inside the whole hand-off).{trouble}");
            if (rtCharaHair && rtCloseup)
            {
                var cu = (cs >> 8) & 3u;
                lines.Add(!rtSun ? "  The close-up map stands down once the sun's rays (stage 4) are on."
                    : cu == 1u ? "  The close-up map stood down last frame: your shadows near the camera came from the rays."
                    : cu == 2u ? "  The close-up map stayed: part of you or your hair wasn't in the rays (not taken from the G-buffer pass yet, or no room)."
                    : cu == 3u ? "  The close-up map stayed: there was no sun picture from the rays at its pass."
                    : "  The close-up map stands down once the game draws it with the rays on.");
            }
            if (rtLampChara)
            {
                var ls = (cs >> 6) & 3u;
                lines.Add(!rtSun ? "  The lamps' rays see them once the sun's rays (stage 4) are on."
                    : !(rtLamps || rtReg) ? "  The lamps' rays see them once stage 5 or 6 is on."
                    : ls == 1u && (cs & 1024u) != 0u ? "  The lamps' rays saw those in the rays last frame (you always); the maps stayed for the rest (the darker of the two)."
                    : ls == 1u ? "  The lamps' rays saw them last frame."
                    : ls == 2u ? "  The lamps' rays don't see them now: some characters were left out (room or the nearest number), so the maps stay (an older add-on: this build's sees those in the rays)."
                    : ls == 3u ? "  The lamps' rays didn't see them: their hand-off came before the sun's this frame."
                    : "  The lamps' rays see them once both run.");
            }
        }
        return lines;
    }

    /// <summary>"Copy these numbers".</summary>
    private string RtReport(in RtBridge.Reading r, bool answering)
    {
        static string F(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        var show = BridgeWindow.RtViews[Math.Clamp(rtView, 0, BridgeWindow.RtViews.Length - 1)];
        var sb = new StringBuilder();
        sb.AppendLine("Lightwarden: path tracing");
        sb.AppendLine($"Sent: switches 0x{rt.SentFlags:X} (ticked: master {rtMaster}, the hand-off test {rtBridgeTest}, its picture "
            + $"{rtBridgeShow}, the rays {rtWorld}; Lightwarden on {LwOn}); show \"{show}\", opacity {F(rtOpacity)}; AO reach "
            + $"{F(rtAoReach)} m, strength {F(rtAoStrength)}, {rtAoRays} rays a pixel, start {F(rtBiasCm)} cm; world around you "
            + $"{F(rtWorldReach)} m; sun {rtSun} ({(rtSunMode == 1 ? "darker of the two" : "rays for the scenery")}, compare "
            + $"{rtSunCompare}, {rtSunRays} rays a pixel, strength {F(rtSunStrength)}, steadied {rtSunHistory} keeping {F(rtSunKeep)}; "
            + $"soft sun shadows {config.SoftShadows}); lamps {rtLamps} (compare {rtLampsCompare}, {rtLampRays} rays a lamp, steadied "
            + $"{rtLampsHistory} keeping {F(rtLampKeep)}, SIGMA {rtLampsSigma}, restart view {rtLampWhy}; lamps light the room "
            + $"{config.GiLamps}); the game's lamps {rtReg} (compare "
            + $"{rtRegCompare}; baked lamp shadows {config.LampBake}); "
            + $"full-size textures {rtReflFull}, water: the rays first {rtWaterFirst}, lit by them alone {!rtWaterSeen}, the game's lamps {rtHitGame}, grass {rtGrass}, "
            + $"water full {rtWaterFull} (far by halves {rtFarWater}), hair's shadow right on the skin {rtHairSkin}, clothes' {rtWorn}, in the mirror's place {rtWaterNoMirror}, queue high {rtQueueHigh}, compute {rtCompute}, lean reflections {rtLean}, lamps from cells {rtKnown}, more cells {rtRoom}, people keep their places {rtPlaces} (far ones half {rtFarHalf}), no search {rtNoSearch}, no contact {rtNoContact}, packed {rtPacked}, sharp ones listed {rtLeftList}, aimed ones too {rtAimList}, made frames {rtMade} (low latency {rtMadeLow}), sorted {rtSorted}, half the new rays {rtHalfRays}, cells by turns {rtCellTurns}; moving scenery {rtDynamic}; leaves sway {rtSway}; characters {rtChara} (the lamps see them {rtLampChara}; nearest {rtCharaNearest}, 0 everyone (in its place now: {rtCharaAuto}, 0 none); hair {rtCharaHair}; own colours {rtCharaCol}; close-up map from the rays {rtCloseup})");
        if (rt.Error.Length > 0) sb.AppendLine($"The shared memory couldn't be made: {rt.Error}");
        sb.AppendLine(answering ? $"The add-on: answering ({RtN(r.Presents)} presents)" : RtNotAnswering);
        sb.AppendLine($"Stage 0, the hand-off test (status 0x{r.BridgeStatus:X8})");
        foreach (var line in RtBridgeLines(r)) sb.AppendLine("  " + line);
        sb.AppendLine($"Stages 1 and 2, rays through the baked world (status 0x{r.WorldStatus:X8})");
        foreach (var line in RtWorldLines(r)) sb.AppendLine("  " + line);
        sb.AppendLine($"Finished reflections {rtM2} (REBLUR {rtM2Blur} x {F(rtM2BlurStrength)}, compare {rtM2BlurCompare}, each pixel {rtM2Each}, rays first "
            + $"{rtM2First}, people's metal {rtM2Metal}, parts for sight {rtM2Sight}, glass panes {rtGlass}); bounced light {rtGi} ({RtGiHows[Math.Clamp(rtGiHow, 0, 1)]}; "
            + $"{RtGiRaysFors[Math.Clamp(rtGiRaysFor, 0, 2)]}; strength {F(rtGiStrength)}, the sky {F(rtGiSky)}, the game's own {F(rtGiKeep)}, compare {rtGiCompare}, rough shine {rtGiShine}, passed on {rtGiPass}, links "
            + $"{(rtGiLinks == 1 ? 64 : 36)}, short ray {F(rtGiReach)} m, at most {rtGiRays} thousand links, glow {rtGiGlow}, filter {rtGiFilter}, reference "
            + $"{rtGiStill}, view {rtGiView}); paths {rtPaths} ({rtPathBounces} bounces, {rtPathsAPixel} a pixel, at most {F(rtPathClamp)}); AMD's Ray Regeneration {RtRegenOn} (the reflections {rtRegenRefl}, in one go {rtRegenOne}, dry {rtRegenDry}); ray reconstruction {rtRr} (rays {rtRrRays}, {F(rtRrPlain)}; "
            + $"kept {rtRrKept}, {F(rtRrKeptPlain)}, a find at most {F(rtRrMost)}; leaves share {rtLeaves}; people and small things steady {rtSettle}; held to its surroundings {rtCalmGi}, REBLUR beside it {rtRrClean}; water as water {rtRrWater}; fine highlights {rtFineShine}; learning {rtLearn}; shadows raw {rtRrRaw}; calmer where it is dim {F(rtRrCalm)}); "
            + $"made frames {rtMade} (low latency {rtMadeLow}, through the UI {rtMadeThrough}, its own layer {rtMadeLayer}, beside the game's drawing {rtMadeBeside}, the lighter mix {rtMadeLite}, the next frame waits {rtMadeAlone}, held by Lightwarden {rtMadePace}, the copies to the screen {rtMadeCopies}, shown {MadeShown[Math.Clamp(rtMadeShown, 0, 2)]}, flakes and grains by themselves {rtMovers}, "
            + $"held to the screen's rate {rtMadeHeld}); the ground's own grass {rtGround}; "
            + $"cells: twice as many always {rtRoomBig}, four looks {rtFewLooks}, further bounces by chance {rtPathPick}; "
            + $"all rays in one pass {rtOnePath} (in one go {rtOneGo}, mirrors look for what glows {rtShineAim}), a new ray for every fourth pixel {rtQuarter}; "
            + $"faint mirrors take turns {rtFaintTurns}, leaves share larger cells {rtLeafCells}, what has settled asks less {rtCalmTurns}; "
            + $"fewer rays where they count for little {rtByWorth}, water and glass by the same path {rtPathAll}; "
            + $"mirrors show the real sky {rtSkyAll}, "
            + $"all of the light right behind the sun's shadows {rtLightFirst}, what nobody reads isn't drawn {rtUnreadRests}, "
            + $"the game doesn't prepare the sun's maps {rtSunLeft} ({SunLeftText()}), "
            + $"leaves' holes known to the card {rtLeafHoles}, blurry mirrors share their rays {rtBlurryTurns}; "
            + $"bounced rays know what they land on from the cells {rtTells}, the AO rests beside them {rtAoAlone}, plants cast shadows {rtBlades}, "
            + $"and stop the bounced light's rays {rtBladesGi}; the bounced light's own upkeep fills the waits {rtBehind}; "
            + $"the water's clouds by the sky's picture {rtSkyWay}, the fog as far as is seen {rtFogSeen}, "
            + $"the ground mist on the real ground {rtFloors}; "
            + $"aimed at what glows {rtGiAim}, lamps in one pass {rtOneLight} (soft edge on people {F(rtLampEdge)}), the sun's maps from rays {rtNoSunMaps}, "
            + $"spells as lamps {rtSpells}, the haze's light {rtHaze} x {F(rtHazeK)}, by cells {rtHazeCells}; mist lights itself {rtMist} x {F(rtMistK)}; late {rtLate}; "
            + $"nothing twice: shared {rtShared}, direct {rtDirect}, rest {rtRest}, own shade {rtOwnBase}, rough {rtRough}, one list {rtJoin}; the water's waves {rtWaterWaves}, mirrors' own rays {rtMirrorPaths}, see-through things' lamps {rtLightSemi}, still scenery put together {rtStill}, the game's AO rests {rtAoRest}; "
            + $"GI {config.Gi}, AO {config.Ao}");
        if (rtLight.Error.Length > 0) sb.AppendLine($"Its shared memory couldn't be made: {rtLight.Error}");
        foreach (var line in RtLightLines()) sb.AppendLine("  " + line);
        return sb.ToString();
    }

    private sealed partial class BridgeWindow
    {
        private static readonly string[] RtSunModes = { "Rays for the scenery", "The darker of the two" };
        internal static readonly string[] RtViews = { "Compare with the game's depth", "Colours at the hits", "Normals", "Short-range AO",
            "Reflections (what the mirror ray finds)", "Nothing", "Timing only (the rays run, nothing drawn)" };
        private static readonly int[] RtViewOrder = { (int)RtBridge.ViewNone, 0, 1, 2, 3, 4, (int)RtBridge.ViewTiming };
        private static readonly string[] RtViewTips =
        {
            "Green where the rays hit the same surface the game drew, red where something is in front of it, blue where they "
                + "found nothing.",
            "What each ray hits in its own colour, unlit: its texture where its mesh has one (add-on package 81), else its flat colour.",
            "Which way each surface the rays hit is facing, as a colour.",
            "Short rays from the game's own surfaces, as a grey picture: darker where something close by blocks them.",
            "(Stage 9, a first look) Each surface's mirror ray: what the rays' world holds along it, in its flat colour, lit by the sun "
                + "where the sun's rays are on; pale blue where it finds nothing in reach. No textures.\nCost: one ray a pixel of the "
                + "rays' picture, two where it hits in the sun.",
            "Draws nothing, and runs no rays of its own: only the upkeep the reflections' and the world cache's rays need.",
            "Draws nothing: the view's rays still run each frame and are timed (what \"Nothing\" did before Dec 17).",
        };

        private static void RtDrawLines(List<string> lines)
        {
            ImGui.PushTextWrapPos(0f);
            foreach (var line in lines)
                if (line.StartsWith("Stopped:", StringComparison.Ordinal) || line == NoWorldHint || line == NoZoneHint)
                    WarnText(line);
                else ImGui.TextDisabled(line);
            ImGui.PopTextWrapPos();
        }

        private static void RtPartTip(ImGuiHoveredFlags flags)
        {
            if (ImGui.IsItemHovered(flags)) Ui.Tip("One whole part from the rays, or the raster way: to compare them (the same switches are further "
                + "down). In the chat: /lw rt flips all of it; /lw rt shadows, /lw rt reflections, /lw rt water and /lw rt light one part, also from "
                + "a macro, so the window can stay closed.\nCost: the part's own.");
        }

    }
}
