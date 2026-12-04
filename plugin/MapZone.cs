using FFXIVClientStructs.FFXIV.Client.LayoutEngine;

namespace Lightwarden;

// (1.72.1) The zone whose map is loaded.
//
// A cutscene replayed from an inn (the Unending Journey) loads another zone's map while the game's zone number stays the inn's:
// in Ishgard and elsewhere it read as "zone 990" (Old Sharlayan's inn), the clouds as "not in this zone". Everything that goes by
// the zone (the saved light edits and their rule for copies of a map, the lamp bake's files, the clouds and the overcast light)
// then went by the inn.
//
// In a cutscene the zone to go by is, in this order:
//   - the loaded layout's own zone number (LayoutWorld.ActiveLayout's TerritoryTypeId, which the lamp bake's ground already reads),
//     when it isn't the game's;
//   - else the zone of the loaded level file's folder (the layout's .lvb resource: bg/ex2/02_est_e3/fld/e3f2/level/e3f2.lvb is the
//     TerritoryType sheet's Bg with "bg/" and ".lvb"). (1.72.2: his capture of 13:50 in a replay of a Yanxia cutscene shows the
//     layout's number is 0 there and the terrain gave nothing, while every scenery model's path is under ex2/02_est_e3/fld/e3f2);
//   - else the zone of the loaded terrain's folder (bg/ffxiv/roc_r1/twn/r1t1/bgplate -> the zones whose map is in ffxiv/roc_r1/twn/r1t1),
//     when that folder isn't the game's zone's own: a town or the open world first, then a housing ward, then the lowest number;
//   - else the game's zone.
// Outside cutscenes it is always the game's zone (a difference there is logged once and not used).
//
// The reading (game memory, framework thread only) is MapZoneReader; the rest is plain and tested (tests/mapzone1721).
internal static class MapZone
{
    /// <summary>The map folder of a loaded terrain's path, lower case; "" when the path isn't under "bg/". (1.72.3) The game names
    /// a terrain by its map folder alone ("bg/ex5/02_ykt_y6/fld/y6f2": his captures of 14:07 and 14:09 in replays, where 1.72.1 and
    /// 1.72.2 wanted a "/bgplate" at its end and so read nothing); "bg/.../bgplate" and ".../bgplate/terrain.tera" are taken too.</summary>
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

    /// <summary>The map folder of the TerritoryType sheet's Bg ("ffxiv/roc_r1/twn/r1t1/level/r1t1" -> "ffxiv/roc_r1/twn/r1t1"),
    /// lower case; "" when it has no "/level/".</summary>
    public static string FolderOfBg(string? bg)
    {
        var b = (bg ?? "").Trim().Replace('\\', '/').ToLowerInvariant();
        if (b.StartsWith("bg/", StringComparison.Ordinal)) b = b[3..];
        var k = b.IndexOf("/level/", StringComparison.Ordinal);
        return k > 0 ? b[..k] : "";
    }

    /// <summary>Of the zones with one map folder: a town or the open world (use 0, 1) with the lowest number, else a housing ward
    /// (13), else the lowest number. 0 when there are none.</summary>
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

    /// <summary>How the zone was decided: 0 the game's own, 1 the layout's number, 2 the terrain's folder, 3 the level file's folder.</summary>
    public enum How : byte { Game, Layout, Terrain, Level }

    /// <summary>The zone to go by. <paramref name="layoutZone"/> 0: no layout, or it has no number. <paramref name="levelZone"/>,
    /// <paramref name="folderZone"/>: the picks for the loaded level file's and terrain's folders (0: none, or the folder is the
    /// game's zone's own, or no zone has it).</summary>
    public static uint Decide(uint gameZone, uint layoutZone, uint levelZone, uint folderZone, bool cutscene, out How how)
    {
        how = How.Game;
        if (!cutscene) return gameZone;
        if (layoutZone != 0 && layoutZone != gameZone) { how = How.Layout; return layoutZone; }
        if (levelZone != 0 && levelZone != gameZone) { how = How.Level; return levelZone; }
        if (folderZone != 0 && folderZone != gameZone) { how = How.Terrain; return folderZone; }
        return gameZone;
    }

    /// <summary>(1.72.1) The zone whose sky rule applies in <paramref name="zone"/>: itself when it is on the list; else, of the
    /// zones with its map (the game plays quest cutscenes and solo duties in a copy under another number), the lowest one that is
    /// (so the clear sky learned there is shared); else itself.</summary>
    public static uint SkyZone(uint zone, IReadOnlyList<uint>? family, Func<uint, bool> onList)
    {
        if (family == null || onList(zone)) return zone;
        uint best = 0; var have = false;
        foreach (var z in family) if (z != zone && onList(z) && (!have || z < best)) { best = z; have = true; }
        return have ? best : zone;
    }
}

/// <summary>(1.72.1) The loaded layout, read from the game (framework thread): its zone number, and the first terrain's address
/// and path. Nothing is written.</summary>
internal static unsafe class MapZoneReader
{
    /// <summary>False: no layout. <paramref name="terrain"/> 0: no terrain (an indoor map). <paramref name="level"/>: the level
    /// file's resource (0: none).</summary>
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
