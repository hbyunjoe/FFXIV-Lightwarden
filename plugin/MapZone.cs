using FFXIVClientStructs.FFXIV.Client.LayoutEngine;

namespace Lightwarden;

internal static class MapZone
{
    /// <summary>The map folder of a loaded terrain's path, lower case; "" when the path isn't under "bg/".</summary>
    public static string FolderOfTerrainPath(string? path)
    {
        var g = (path ?? "").Trim().Replace('\\', '/').TrimEnd('/').ToLowerInvariant();
        if (g.EndsWith(".tera", StringComparison.Ordinal)) { var i = g.LastIndexOf('/'); g = i > 0 ? g[..i] : ""; }
        if (g.EndsWith("/bgplate", StringComparison.Ordinal)) g = g[..^"/bgplate".Length];
        if (!g.StartsWith("bg/", StringComparison.Ordinal)) return "";
        g = g[3..];
        var k = g.IndexOf("/level/", StringComparison.Ordinal);
        if (k > 0) g = g[..k];
        return g.Length > 0 && g[0] != '/' && !g.Contains("//", StringComparison.Ordinal) ? g : "";
    }

    /// <summary>The map folder of the TerritoryType sheet's Bg ("ffxiv/roc_r1/twn/r1t1/level/r1t1" -> "ffxiv/roc_r1/twn/r1t1"), lower case; "" when it has no "/level/".</summary>
    public static string FolderOfBg(string? bg)
    {
        var b = (bg ?? "").Trim().Replace('\\', '/').ToLowerInvariant();
        if (b.StartsWith("bg/", StringComparison.Ordinal)) b = b[3..];
        var k = b.IndexOf("/level/", StringComparison.Ordinal);
        return k > 0 ? b[..k] : "";
    }

    /// <summary>Of the zones with one map folder.</summary>
    public static uint PickForFolder(IReadOnlyList<uint> zones, Func<uint, uint> useOf)
    {
        uint best = 0; var bestRank = int.MaxValue;
        foreach (var z in zones)
        {
            var u = useOf(z);
            var rank = u == 0 || u == 1 ? 0 : u == 13 ? 1 : 2;
            if (rank < bestRank || (rank == bestRank && z < best)) { best = z; bestRank = rank; }
        }
        return best;
    }

    /// <summary>How the zone was decided.</summary>
    public enum How : byte { Game, Layout, Terrain, Level }

    /// <summary>The zone to go by.</summary>
    public static uint Decide(uint gameZone, uint layoutZone, uint levelZone, uint folderZone, bool cutscene, out How how)
    {
        how = How.Game;
        if (!cutscene) return gameZone;
        if (layoutZone != 0 && layoutZone != gameZone) { how = How.Layout; return layoutZone; }
        if (levelZone != 0 && levelZone != gameZone) { how = How.Level; return levelZone; }
        if (folderZone != 0 && folderZone != gameZone) { how = How.Terrain; return folderZone; }
        return gameZone;
    }

    /// <summary>The zone whose sky rule applies in.</summary>
    public static uint SkyZone(uint zone, IReadOnlyList<uint>? family, Func<uint, bool> onList)
    {
        if (family == null || onList(zone)) return zone;
        uint best = 0; var have = false;
        foreach (var z in family) if (z != zone && onList(z) && (!have || z < best)) { best = z; have = true; }
        return have ? best : zone;
    }
}

/// <summary>The loaded layout, read from the game (framework thread).</summary>
internal static unsafe class MapZoneReader
{
    /// <summary>False: no layout.</summary>
    public static bool Read(out nint layout, out uint layoutZone, out nint terrain, out nint level)
    {
        layout = 0; layoutZone = 0; terrain = 0; level = 0;
        var world = LayoutWorld.Instance();
        var l = world == null ? null : world->ActiveLayout;
        if (l == null) return false;
        layout = (nint)l;
        layoutZone = l->TerritoryTypeId;
        level = (nint)l->LvbResourceHandle;
        foreach (var t in l->Terrains)
        {
            var tm = t.Item2.Value;
            if (tm == null) continue;
            terrain = (nint)tm;
            break;
        }
        return true;
    }

    /// <summary>The level file's path ("bg/ex2/02_est_e3/fld/e3f2/level/e3f2.lvb"; "" when there is none).</summary>
    public static string LevelPath()
    {
        var world = LayoutWorld.Instance();
        var l = world == null ? null : world->ActiveLayout;
        if (l == null || l->LvbResourceHandle == null) return "";
        return l->LvbResourceHandle->FileName.ToString() ?? "";
    }

    /// <summary>The first terrain's path ("" when there is none).</summary>
    public static string TerrainPath()
    {
        var world = LayoutWorld.Instance();
        var l = world == null ? null : world->ActiveLayout;
        if (l == null) return "";
        foreach (var t in l->Terrains)
        {
            var tm = t.Item2.Value;
            if (tm == null) continue;
            var p = tm->PathString ?? "";
            if (p.Length > 0) return p;
        }
        return "";
    }
}
