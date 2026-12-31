using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace Lightwarden;

internal static class RtLevels
{
    public const int Low = 0, Medium = 1, High = 2, Ultra = 3, Own = 4;
    public static readonly string[] Names = { "Low", "Medium", "High", "Ultra", "Your own" };
    public static readonly string[] What =
    {
        "Rays at half size, sharp reflections alone, and only the eight people nearest to you in them: the others cast no shadow of the sun. Plants cast no shadows, and lit signs and windows give no light of their own.",
        "Rays at three quarters, reflections on smooth surfaces, and the 12 people nearest to you in them: the others cast no shadow of the sun. What a mirror shows is lit more simply, and a mirrored sky is the game's own picture of it.",
        "Everything, but for the search for far lamps in every mirror and the dullest reflections.",
        "Everything, with nothing left out.",
    };

    private static readonly string[] On =
    {
        "rtWorld", "rtZone", "rtZoneLists", "rtZoneLamps", "rtDynamic",
        "rtChara", "rtCharaHair", "rtCharaCol", "rtCharaYou", "rtCharaNear", "rtCloseup", "rtLampChara", "rtRegChara",
        "rtSunSigma", "rtLampsSigma", "rtSunHistory", "rtLampsHistory", "rtOneLight", "rtLightSemi", "rtNoSunMaps", "rtSpells",
        "rtHaze", "rtHazeCells", "rtMist", "rtFloors",
        "rtReflTex", "rtReflGlow", "rtReflBack", "rtHitGame", "rtM2", "rtM2Blur", "rtM2Each", "rtM2First", "rtM2Metal", "rtM2Sight",
        "rtWaterFirst", "rtWaterNoMirror", "rtWaterWaves", "rtWcRays",
        "rtGiHits", "rtGiShine", "rtGiPass", "rtGiFilter", "rtAoAlone", "rtAoRest",
        "rtRrKept", "rtRrRaw", "rtLeaves", "rtSettle",
        "rtShared", "rtJoin", "rtLightFirst", "rtBehind", "rtDirect", "rtRest", "rtOwnBase", "rtRough", "rtLean", "rtKnown", "rtTells",
        "rtLeafCells", "rtPlaces", "rtPeopleGo", "rtMoved", "rtSunFirst", "rtFarHalf", "rtUnreadRests", "rtSunLeft", "rtPacked", "rtLeftList", "rtAimList", "rtByWorth", "rtCalmTurns", "rtCellTurns", "rtNoSearch",
        "rtNoContact", "rtSkyWay", "rtFogSeen", "rtLeafHoles", "rtFaintTurns", "rtBlurryTurns", "rtOnePath", "rtOneGo", "rtPathAll", "rtPathPick", "rtSorted",
        "rtHalfRays", "rtQuarter", "rtQueueHigh",
    };
    private static readonly string[] Off =
    {
        "rtLate", "rtLamps4", "rtCompute", "rtStill", "rtRoomBig", "rtFewLooks", "rtWaterSeen", "rtReflLight", "rtStab",
        "rtSunCompare", "rtLampsCompare", "rtLampsShow", "rtLampWhy", "rtRegCompare", "rtRegShow", "rtReflShow", "rtM2BlurCompare", "rtGiCompare", "rtGiStill",
    };
    private static readonly (string, float)[] Numbers =
    {
        ("rtSunMode", 0), ("rtSunStrength", 1), ("rtSunRays", 1), ("rtSunKeep", 0.88f), ("rtLampRays", 1), ("rtLampKeep", 0.88f), ("rtBiasCm", 0.1f), ("rtWorldReach", 150),
        ("rtReflStrength", 1), ("rtReflLightHow", 1), ("rtM2BlurStrength", 1), ("rtGiHow", 0), ("rtGiRaysFor", 0), ("rtGiReach", 1), ("rtGiLinks", 0), ("rtGiView", 0),
        ("rtPathBounces", 1), ("rtPathsAPixel", 1), ("rtPathClamp", 0), ("rtRrRays", 0), ("rtRrMost", 400), ("rtRrPlain", 12), ("rtRrKeptPlain", 2),
    };
    private static readonly (string Field, float L, float M, float H, float U)[] Differ =
    {
        ("rtRaysSize", 0, 1, 2, 2),
        ("rtReflRough", 0.25f, 0.35f, 0.5f, 0.6f),
        ("rtShineAim", 0, 0, 0, 1),
        ("rtGiGlow", 0, 1, 1, 1),
        ("rtGiAim", 0, 0, 1, 1),
        ("rtPaths", 0, 0, 1, 1),
        ("rtMirrorPaths", 0, 0, 1, 1),
        ("rtSkyAll", 0, 0, 1, 1),
        ("rtReflFull", 0, 1, 1, 1),
        ("rtGlass", 0, 1, 1, 1),
        ("rtWaterFull", 0, 0, 1, 1),
        ("rtSway", 0, 1, 1, 1),
        ("rtBlades", 0, 1, 1, 1),
        ("rtGround", 0, 0, 1, 1),
        ("rtBladesGi", 0, 0, 1, 1),
        ("rtGrass", 0, 0, 1, 1),
        ("rtCharaNearest", 8, 24, 0, 0),
        ("rtRoom", 0, 1, 1, 1),
        ("rtLearn", 0, 1, 1, 1),
        ("rtGiRays", 256, 384, 512, 512),
        ("rtAirPeople", 0, 0, 1, 1),
        ("rtRoomNeed", 1, 1, 1, 0),
        ("rtFarWater", 1, 1, 1, 0),
    };

    private static readonly Dictionary<string, FieldInfo> found = new(StringComparer.Ordinal);
    internal static FieldInfo Field(string n)
    {
        if (!found.TryGetValue(n, out var f))
            found[n] = f = typeof(Plugin).GetField(n, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public) ?? throw new MissingFieldException(nameof(Plugin), n);
        return f;
    }

    private static IEnumerable<(string, float)> Of(int level)
    {
        foreach (var n in On) yield return (n, 1);
        foreach (var n in Off) yield return (n, 0);
        foreach (var n in Numbers) yield return n;
        foreach (var (f, l, m, h, u) in Differ) yield return (f, level switch { Low => l, Medium => m, High => h, _ => u });
    }

    /// <summary>Every field of that level set.</summary>
    public static void Set(Plugin p, int level)
    {
        foreach (var (n, v) in Of(level))
        {
            var f = Field(n);
            object x = v;
            if (f.FieldType == typeof(bool)) x = v != 0f;
            else if (f.FieldType == typeof(int)) x = (int)v;
            f.SetValue(p, x);
        }
    }

    private static bool Is(Plugin p, string n, float v) => Field(n).GetValue(p) switch
    {
        bool b => b == (v != 0f), int i => i == (int)v, float x => MathF.Abs(x - v) < 1e-4f, _ => false,
    };

    /// <summary>Which level the switches are at (Own: none's).</summary>
    public static int Now(Plugin p)
    {
        for (var l = Ultra; l >= Low; l--)
        {
            var is1 = true;
            foreach (var (n, v) in Of(l)) if (!Is(p, n, v)) { is1 = false; break; }
            if (is1) return l;
        }
        return Own;
    }

    /// <summary>Where the switches differ from a level's (for the page and the tests).</summary>
    public static List<string> Differs(Plugin p, int level) => Of(level).Where(x => !Is(p, x.Item1, x.Item2)).Select(x => x.Item1).ToList();

    /// <summary>All the fields a level sets, for the check that each is there and kept.</summary>
    public static IEnumerable<string> Fields() => Of(Ultra).Select(x => x.Item1);
}
