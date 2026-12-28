using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Dalamud.Plugin.Services;
using Lumina.Data.Files;
using Lumina.Data.Parsing.Layer;

namespace Lightwarden;

internal sealed unsafe partial class LampBake
{
    /// <summary>Between areas (Plugin, each frame), from the fade to black on.</summary>
    public bool Between { get; set; }
    /// <summary>The zone's number is another place's too (a house's: every house of its size has it).</summary>
    public bool ZoneShared { get; set; }

    /// <summary>What the last loading screen's reading ahead came to (the zone's line).</summary>
    public int ZoneAheadNamed, ZoneAheadNear, ZoneAheadAsked, ZoneAheadFiles;
    public float ZoneAheadMs;
    public string ZoneAheadWhy = "";
    /// <summary>Loading screens that ended in the same zone, whose world stayed.</summary>
    public int ZoneRested;
    /// <summary>The visit's reading.</summary>
    public int ZoneReadModels, ZoneReadWorkers;
    public float ZoneReadMs;
    private long zoneReadTick;
    private bool zoneReadNews;
    private void ZoneReadTick()
    {
        var now = Environment.TickCount64;
        if (zoneReadTick != 0) ZoneReadMs += now - zoneReadTick;
        zoneReadTick = Reading ? now : 0;
    }

    internal const int AheadQueue = 64;
    internal const float AheadReach = 620f;
    internal const int AheadDepth = 6;
    private static readonly string[] AheadFiles = { "bg.lgb", "planmap.lgb", "planevent.lgb" };

    internal sealed class AheadList
    {
        public readonly Dictionary<string, List<Vector3>> At = new(StringComparer.OrdinalIgnoreCase);
        public int Files; public string Why = ""; public float Ms;
        public void Add(string path, Vector3 at)
        {
            if (!At.TryGetValue(path, out var l)) At[path] = l = new List<Vector3>(1);
            l.Add(at);
        }
    }
    private Task<AheadList>? aheadTask;
    private List<string>? aheadLeft;
    private AheadList? aheadList;
    private int aheadNext;
    private bool aheadGone, aheadPlaced;
    private bool zoneRests;

    private bool ZoneLoading(uint territory, IDataManager data)
    {
        if (!ZoneOn || ZoneShared || stopping) { ZoneAheadDrop(); return false; }
        ReadsAsWanted();
        if (territory == 0u) return zoneRests;
        if (territory == zone)
        {
            if (!zoneRests && aheadTask == null && aheadLeft == null)
            {
                zoneRests = true; ZoneRested++;
                Forget(true);
            }
        }
        else
        {
            zoneRests = false;
            Forget();
            zone = territory;
            ZoneAheadStart(territory, data);
        }
        TakeRead();
        ZoneAheadFeed();
        StartReader(data);
        return true;
    }

    private void ZoneRest()
    {
        foreach (var z in zoneUnresolved) z.Asked = false;
        zoneSceneNew.Clear(); zoneLayoutGfx.Clear();
        zoneListOwed = true;
    }

    private void ZoneAheadDrop()
    {
        aheadTask = null; aheadLeft = null; aheadList = null; aheadNext = 0; aheadGone = aheadPlaced = false;
    }

    private void ZoneAheadStart(uint territory, IDataManager data)
    {
        ZoneAheadDrop();
        ZoneAheadNamed = ZoneAheadNear = ZoneAheadAsked = ZoneAheadFiles = 0; ZoneAheadMs = 0f; ZoneAheadWhy = "";
        var bg = "";
        try
        {
            var sheet = data.GetExcelSheet<Lumina.Excel.Sheets.TerritoryType>();
            if (sheet != null && sheet.TryGetRow(territory, out var row)) bg = row.Bg.ToString();
        }
        catch { bg = ""; }
        var plates = TerrainFolder(null, bg);
        if (plates.Length == 0) { ZoneAheadWhy = "the zone names no level files"; return; }
        var level = plates[..^"bgplate".Length] + "level/";
        aheadTask = Task.Run(() => ZoneAheadRead(data, level, plates));
    }

    /// <summary>(A worker) The models a zone's level files name, and where.</summary>
    internal static AheadList ZoneAheadRead(IDataManager data, string level, string plates)
    {
        var t0 = Stopwatch.GetTimestamp();
        var o = new AheadList();
        var groups = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (data.GetFile<TeraFile>(plates + "/terrain.tera") is { } tera && tera.PlateCount is > 0 and <= 4096)
            {
                o.Files++;
                for (var i = 0; i < (int)tera.PlateCount; i++)
                {
                    var c = tera.GetPlatePosition(i);
                    if (float.IsFinite(c.X + c.Y)) o.Add(PlatePath(plates, i), new Vector3(c.X, float.NaN, c.Y));
                }
            }
        }
        catch (Exception ex) { o.Why = "the ground: " + ex.Message; }
        foreach (var name in AheadFiles)
        {
            try
            {
                var lgb = data.GetFile<LgbFile>(level + name);
                if (lgb?.Layers == null) continue;
                o.Files++;
                foreach (var layer in lgb.Layers)
                {
                    if (layer.FestivalID != 0 || layer.InstanceObjects == null) continue;
                    foreach (var part in layer.InstanceObjects)
                    {
                        var t = part.Transform.Translation;
                        var at = new Vector3(t.X, t.Y, t.Z);
                        if (!float.IsFinite(at.X + at.Y + at.Z)) continue;
                        if (part.Object is LayerCommon.BGInstanceObject bg) { if (IsModel(bg.AssetPath)) o.Add(bg.AssetPath, at); }
                        else if (part.Object is LayerCommon.SharedGroupInstanceObject sg)
                            foreach (var m in GroupModels(data, sg.AssetPath, groups, 0, o)) o.Add(m, at);
                    }
                }
            }
            catch (Exception ex) { o.Why = name + ": " + ex.Message; }
        }
        o.Ms = (float)Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
        return o;
    }
    private static bool IsModel(string? p) => p != null && p.EndsWith(".mdl", StringComparison.OrdinalIgnoreCase);

    private static List<string> GroupModels(IDataManager data, string? path, Dictionary<string, List<string>> had, int depth, AheadList o)
    {
        if (string.IsNullOrEmpty(path) || depth > AheadDepth) return new List<string>();
        if (had.TryGetValue(path, out var l)) return l;
        had[path] = l = new List<string>();
        try
        {
            var sgb = data.GetFile<SgbFile>(path);
            if (sgb?.LayerGroups == null) return l;
            o.Files++;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var g in sgb.LayerGroups)
            {
                if (g.Layers == null) continue;
                foreach (var layer in g.Layers)
                {
                    if (layer.InstanceObjects == null) continue;
                    foreach (var part in layer.InstanceObjects)
                    {
                        if (part.Object is LayerCommon.BGInstanceObject bg) { if (IsModel(bg.AssetPath) && seen.Add(bg.AssetPath)) l.Add(bg.AssetPath); }
                        else if (part.Object is LayerCommon.SharedGroupInstanceObject sg)
                            foreach (var m in GroupModels(data, sg.AssetPath, had, depth + 1, o)) if (seen.Add(m)) l.Add(m);
                    }
                }
            }
        }
        catch { }
        return l;
    }

    /// <summary>The models in the order to read them (pure).</summary>
    internal static List<string> AheadOrder(AheadList list, Vector3? at, float reach)
    {
        if (at is not { } p) return list.At.Keys.ToList();
        var near = new List<(string Path, float D)>(list.At.Count);
        foreach (var (path, places) in list.At)
        {
            var best = float.MaxValue;
            foreach (var q in places)
            {
                var dy = float.IsNaN(q.Y) ? 0f : q.Y - p.Y;
                best = MathF.Min(best, (q.X - p.X) * (q.X - p.X) + dy * dy + (q.Z - p.Z) * (q.Z - p.Z));
            }
            if (best <= reach * reach) near.Add((path, best));
        }
        near.Sort((a, b) => a.D != b.D ? a.D.CompareTo(b.D) : string.CompareOrdinal(a.Path, b.Path));
        return near.ConvertAll(n => n.Path);
    }

    private void ZoneAheadFeed()
    {
        if (aheadTask == null && aheadLeft == null) return;
        var feet = PlayerFeet();
        aheadGone |= feet == null;
        if (aheadTask != null)
        {
            if (!aheadTask.IsCompleted) return;
            var t = aheadTask; aheadTask = null;
            if (!t.IsCompletedSuccessfully) { ZoneAheadWhy = t.Exception?.GetBaseException().Message ?? "stopped"; return; }
            aheadList = t.Result;
            ZoneAheadNamed = ZoneAheadNear = aheadList.At.Count; ZoneAheadFiles = aheadList.Files; ZoneAheadMs = aheadList.Ms; ZoneAheadWhy = aheadList.Why;
            aheadLeft = AheadOrder(aheadList, null, AheadReach); aheadNext = 0;
        }
        if (!aheadPlaced && aheadGone && feet is { } p && aheadList != null)
        {
            aheadPlaced = true;
            aheadLeft = AheadOrder(aheadList, p, MathF.Max(AheadReach, ZoneStreamRadius)); aheadNext = 0;
            ZoneAheadNear = aheadLeft.Count;
        }
        while (aheadLeft != null && toRead.Count < AheadQueue)
        {
            if (aheadNext >= aheadLeft.Count) { aheadLeft = null; aheadList = null; break; }
            var path = aheadLeft[aheadNext++];
            if (models.ContainsKey(path) || !queued.Add(path)) continue;
            toRead.Enqueue((gen, path));
            ZoneAheadAsked++;
        }
    }

    private string ZoneAheadLine()
    {
        var c = CultureInfo.InvariantCulture;
        var s = string.Format(c, " Read: {0:N0} model(s) in {1:0.0} s by up to {2} worker(s)", ZoneReadModels, ZoneReadMs / 1000f, ZoneReadWorkers);
        s += ZoneAheadNamed > 0
            ? string.Format(c, "; {0:N0} of them asked for behind the loading screen (its level files name {1:N0}, {2:N0} near enough; {3:N0} files in {4:0} ms)",
                            ZoneAheadAsked, ZoneAheadNamed, ZoneAheadNear, ZoneAheadFiles, ZoneAheadMs)
            : "; none ahead";
        if (ZoneAheadWhy.Length > 0) s += " (" + ZoneAheadWhy + ")";
        if (ZoneRested > 0) s += string.Format(c, "; kept over {0:N0} loading screen(s)", ZoneRested);
        return s + ".";
    }
}
