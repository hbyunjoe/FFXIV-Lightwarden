using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;

namespace Lightwarden;

public sealed partial class Plugin
{
    private static readonly string[] RtSavedFields =
    {
        "rtMaster", "rtWorld", "rtOpacity", "rtAoReach", "rtAoStrength", "rtAoRays", "rtBiasCm", "rtWorldReach",
        "rtSun", "rtSunMode", "rtSunRays", "rtSunStrength", "rtSunHistory", "rtSunKeep",
        "rtLamps", "rtLampRays", "rtLampsHistory", "rtLampKeep", "rtReg",
        "rtDynamic",
        "rtChara", "rtCharaNearest", "rtLampChara", "rtCharaHair", "rtCloseup", "rtCharaYou", "rtCharaNear", "rtRegChara", "rtLamps4", "rtWcRays", "rtRefl", "rtReflRough", "rtReflStrength", "rtReflTex", "rtRaysSize", "rtReflGlow",
        "rtReflLight", "rtReflLightHow",
        "rtReflBack",
        "rtReflWater",
        "rtWaterFull", "rtWaterNoMirror", "rtQueueHigh", "rtCompute", "rtLean", "rtKnown", "rtRoom",
        "rtPlaces", "rtFarHalf", "rtNoSearch", "rtNoContact", "rtSorted",
        "rtHalfRays", "rtCellTurns", "rtPacked", "rtLeftList", "rtMade", "rtMadeLow", "rtWaterSeen", "rtAimList",
        "rtCharaCol",
        "rtSway",
        "rtReflFull", "rtWaterFirst",
        "rtHitGame", "rtGrass",
        "rtZone", "rtZoneLists",
        "rtZoneLamps",
        "rtM2", "rtM2Blur", "rtM2Each", "rtM2First", "rtM2Metal", "rtM2Sight", "rtM2BlurStrength",
        "rtGi", "rtGiGlow", "rtGiHow", "rtGiRaysFor", "rtGiStrength", "rtGiKeep", "rtGiReach", "rtGiLinks", "rtGiRays",
        "rtPaths", "rtPathBounces", "rtPathsAPixel", "rtPathClamp",
        "rtGiHits", "rtGiFine", "rtAllOn",
        "rtGiBumps", "rtGiShine", "rtGiPass", "rtRr", "rtGlass",
        "rtRrPlain", "rtRrRays",
        "rtRegen", "rtRegenRefl", "rtRegenOne",
        "rtRrKept", "rtRrKeptPlain", "rtRrRaw",
        "rtRrMost", "rtLeaves", "rtMadeThrough",
        "rtSettle",
        "rtLearn",
        "rtOnePath", "rtOneGo", "rtQuarter",
        "rtShineAim",
        "rtFaintTurns", "rtLeafCells", "rtCalmTurns",
        "rtByWorth", "rtPathAll",
        "rtSkyAll",
        "rtLightFirst",
        "rtUnreadRests",
        "rtSunLeft",
        "rtLeafHoles",
        "rtBlurryTurns",
        "rtTells", "rtAoAlone", "rtBlades", "rtBladesGi",
        "rtBehind", "rtMovers",
        "rtMadeKind",
        "rtMadeKept",
        "rtActivityOff",
        "rtLevel",
        "rtRrCalm",
        "rtMadeLayer",
        "rtMadeBeside", "rtPeopleGo",
        "rtMoved",
        "rtRoomNeed",
        "rtFarWater",
        "rtSunFirst",
        "rtHairSkin",
        "rtWorn",
        "rtRrClean", "rtCalmGi",
        "rtRrWater",
        "rtFineShine",
        "rtMadeLite", "rtMadeAlone",
        "rtMadePace",
        "rtMadeCopies",
        "rtMadeShown",
        "rtSkyWay", "rtFogSeen",
        "rtFloors",
        "rtAirPeople",
        "rtMadeHeld", "rtGround",
        "rtRoomBig", "rtFewLooks", "rtPathPick",
        "rtRender", "rtRenderClosed",
        "rtGiAim", "rtOneLight", "rtNoSunMaps", "rtSpells", "rtHaze", "rtHazeK",
        "rtGiSky",
        "rtHazeCells", "rtMist", "rtMistK",
        "rtLate",
        "rtShared", "rtDirect", "rtRest", "rtOwnBase", "rtRough",
        "rtJoin", "rtWaterWaves", "rtMirrorPaths",
        "rtLightSemi",
        "rtLampEdge",
        "rtStill", "rtAoRest",
        "rtSunSigma", "rtStab",
        "rtLampsSigma",
    };
    private bool rtSaveLoaded;
    private string rtSaveLast = "";
    private long rtSaveCheckTs;

    private string RtSavePath() => Path.Combine(PluginInterface.GetPluginConfigDirectory(), "raytracing.json");

    private FieldInfo[]? rtSavedInfos;
    private object?[]? rtSavedWere;
    private bool RtSavedMoved()
    {
        rtSavedInfos ??= RtSavedFields.Select(n => typeof(Plugin).GetField(n, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)).OfType<FieldInfo>().ToArray();
        var moved = rtSavedWere == null;
        rtSavedWere ??= new object?[rtSavedInfos.Length];
        for (var i = 0; i < rtSavedInfos.Length; i++)
        {
            var v = rtSavedInfos[i].GetValue(this);
            if (Equals(v, rtSavedWere[i])) continue;
            rtSavedWere[i] = v; moved = true;
        }
        return moved;
    }

    /// <summary>The switches as a JSON object (field name to value).</summary>
    private string RtSaveText()
    {
        var d = new SortedDictionary<string, object>(StringComparer.Ordinal);
        foreach (var n in RtSavedFields)
        {
            var f = typeof(Plugin).GetField(n, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            var v = f?.GetValue(this);
            if (v is bool or int or float) d[n] = v;
        }
        return JsonSerializer.Serialize(d, new JsonSerializerOptions { WriteIndented = true });
    }

    /// <summary>Once a frame (RtFrame).</summary>
    private void RtSaveTick()
    {
        try
        {
            if (!rtSaveLoaded)
            {
                rtSaveLoaded = true;
                var path = RtSavePath();
                if (File.Exists(path)) RtSaveTake(File.ReadAllText(path));
                var owed = activityRaysOwed is { Rays.Count: > 0 };
                ActivityRaysStart();
                RtLevelStart();
                rtSaveLast = owed ? "" : RtSaveText();
                MadeGuardStart();
                rtGuard = new RtGuard(Path.Combine(PluginInterface.GetPluginConfigDirectory(), "raytracing-start.txt"), LwData.Reports);
                if (rtMaster && rtGuard.EndedBadly())
                {
                    rtMaster = false;
                    rtHeldBack = true;
                    Log.Warning("Lightwarden: path tracing starts off: the last game with it on ended badly before the rays had run for a "
                        + "minute, or lost the graphics card.");
                }
                return;
            }
            if (rtTries != null) return;
            var now = Environment.TickCount64;
            if (now - rtSaveCheckTs < 1000) return;
            rtSaveCheckTs = now;
            var text = RtSavedMoved() ? RtSaveText() : rtSaveLast;
            if (rtMaster) rtHeldBack = false;
            MadeGuardTick(now);
            try { rtGuard?.Tick(rtMaster && LwOn && !RtRests, text != rtSaveLast, RtRunning(), now); }
            catch (Exception ex)
            {
                rtGuard = null;
                Log.Warning(ex, "Lightwarden: raytracing-start.txt couldn't be written; a start after a crash won't switch path tracing off.");
            }
            if (text == rtSaveLast) return;
            File.WriteAllText(RtSavePath(), text);
            rtSaveLast = text;
        }
        catch (Exception ex)
        {
            if (!rtSaveSaid) { rtSaveSaid = true; Log.Warning(ex, "Lightwarden: the Path tracing tab's switches couldn't be read or saved (raytracing.json)."); }
            rtSaveLast = rtSaveLoaded ? RtSaveText() : rtSaveLast;
        }
    }
    private bool rtSaveSaid;
    private RtGuard? rtGuard;
    internal bool rtHeldBack;
    private uint rtRanSeen;

    /// <summary>Whether rays ran since the last call (once a second), with no part of them still being made.</summary>
    private bool RtRunning()
    {
        var moved = RtRead(out var r) && r.WorldFrames != rtRanSeen;
        rtRanSeen = r.WorldFrames;
        return moved && !RtLightLines().Exists(l => l.Contains(": being made", StringComparison.Ordinal));
    }

    /// <summary>The switches from such a JSON object; one it doesn't name stays as it is.</summary>
    private void RtSaveTake(string json)
    {
        using var doc = JsonDocument.Parse(json);
        foreach (var n in RtSavedFields)
        {
            if (!doc.RootElement.TryGetProperty(n, out var e)) continue;
            var f = typeof(Plugin).GetField(n, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (f == null) continue;
            if (f.FieldType == typeof(bool) && (e.ValueKind == JsonValueKind.True || e.ValueKind == JsonValueKind.False)) f.SetValue(this, e.GetBoolean());
            else if (f.FieldType == typeof(int) && e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out var i)) f.SetValue(this, i);
            else if (f.FieldType == typeof(float) && e.ValueKind == JsonValueKind.Number && e.TryGetSingle(out var x) && float.IsFinite(x)) f.SetValue(this, x);
        }
    }

    internal bool rtAllOn;
    private string RtMinePath() => Path.Combine(PluginInterface.GetPluginConfigDirectory(), "raytracing-mine.json");

    internal void RtAllOn()
    {
        try { File.WriteAllText(RtMinePath(), RtSaveText()); }
        catch (Exception ex)
        {
            Log.Warning(ex, "Lightwarden: the Path tracing tab's switches couldn't be kept (raytracing-mine.json); nothing was changed.");
            return;
        }
        rtMaster = rtWorld = rtZone = rtZoneLists = rtZoneLamps = true;
        rtView = (int)RtBridge.ViewNone;
        rtSun = rtSunSigma = rtLamps = rtLampsSigma = rtReg = true; rtLamps4 = false;
        rtSunMode = 0; rtSunStrength = 1f;
        rtSunCompare = rtLampsCompare = rtLampsShow = rtLampWhy = rtRegCompare = rtRegShow = rtStab = false;
        rtDynamic = rtSway = rtGrass = true;
        rtChara = rtCharaHair = rtCharaCol = rtCharaYou = rtCharaNear = rtCloseup = rtLampChara = rtRegChara = true;
        rtRefl = rtReflTex = rtReflFull = rtReflGlow = rtReflBack = rtHitGame = true;
        rtReflStrength = 1f; rtReflShow = rtReflLight = rtWcRays = false;
        rtReflRough = 0.6f;
        rtReflWater = rtWaterFirst = rtWaterFull = rtWaterNoMirror = true; rtWaterSeen = false;
        rtM2 = rtM2Blur = rtM2Each = rtM2First = rtM2Metal = rtM2Sight = true; rtM2BlurCompare = false;
        rtGi = rtGiHits = rtGiShine = rtGiPass = rtGiFilter = true; rtGiHow = 0; rtGiRaysFor = 0; rtGiView = 0; rtGiCompare = rtGiStill = false;
        rtLate = rtShared = rtDirect = rtRest = rtOwnBase = rtRough = rtJoin = true;
        rtAllOn = true;
    }

    /// <summary>The sun's and both kinds of lamps' shadows from the rays, together.</summary>
    internal bool RtShadows { get => rtSun || rtLamps || rtReg; set => rtSun = rtLamps = rtReg = value; }

    /// <summary>"/lw rt" and "/lw rt [part]".</summary>
    private bool RtCommand(string part)
    {
        StopSweep("a command changed a setting");
        switch (part)
        {
            case "": rtMaster = !rtMaster; return true;
            case "shadows": RtShadows = !RtShadows; return true;
            case "reflections": rtRefl = !rtRefl; return true;
            case "water": rtReflWater = !rtReflWater; return true;
            case "light": rtGi = !rtGi; return true;
            default: return false;
        }
    }

    internal void RtAllBack()
    {
        rtAllOn = false;
        var own = (rtActivityOff, rtMovers, rtMade, rtMadeLow, rtMadeThrough, rtMadeLayer, rtMadeKind, rtMadeHeld, rtMadeKept, rtMadeBeside, rtMadeLite, rtMadeAlone, rtMadePace, rtMadeCopies, rtMadeShown);
        try { if (File.Exists(RtMinePath())) RtSaveTake(File.ReadAllText(RtMinePath())); }
        catch (Exception ex) { Log.Warning(ex, "Lightwarden: the Path tracing tab's own switches couldn't be read (raytracing-mine.json)."); }
        (rtActivityOff, rtMovers, rtMade, rtMadeLow, rtMadeThrough, rtMadeLayer, rtMadeKind, rtMadeHeld, rtMadeKept, rtMadeBeside, rtMadeLite, rtMadeAlone, rtMadePace, rtMadeCopies, rtMadeShown) = own;
        rtAllOn = false;
    }
}

/// <summary>(package 162) The switches are kept, so a game the rays stopped would stop again at its next start.</summary>
internal sealed class RtGuard
{
    private readonly string path, reports;
    private bool was, trying;
    private long until;

    internal RtGuard(string path, string reports) { this.path = path; this.reports = reports; }

    /// <summary>How the last session with the rays on ended; asked once, before the first Tick.</summary>
    internal bool EndedBadly()
    {
        if (!File.Exists(path)) return false;
        if (File.ReadAllText(path).StartsWith('1')) return true;
        if (!Directory.Exists(reports)) return false;
        var at = File.GetLastWriteTimeUtc(path);
        foreach (var f in Directory.EnumerateFiles(reports, "Lightwarden-d3d12-lost-*.txt"))
            if (File.GetLastWriteTimeUtc(f) > at) return true;
        return false;
    }

    /// <summary>Once a second.</summary>
    internal void Tick(bool on, bool changed, bool running, long now)
    {
        if (on && (changed || !was || trying && !running))
        {
            until = now + 60000;
            if (!trying) Say(true);
        }
        else if (trying && (!on || now > until)) Say(false);
        was = on;
    }

    /// <summary>The plugin unloads, or the game closes, in the usual way.</summary>
    internal void End() { if (trying) Say(false); }

    private void Say(bool t)
    {
        File.WriteAllText(path, t ? "1" : "0");
        trying = t;
    }
}
