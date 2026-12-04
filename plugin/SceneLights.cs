using System.Globalization;
using System.Numerics;
using FFXIVClientStructs.FFXIV.Client.Graphics.Render;
using FFXIVClientStructs.FFXIV.Client.LayoutEngine;
using FFXIVClientStructs.FFXIV.Client.LayoutEngine.Layer;
using SceneObject = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.Object;
using SceneLight = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.Light;
using SceneDrawObject = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.DrawObject;
using SceneWorld = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.World;
using SceneObjectType = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.ObjectType;
using RenderLight = FFXIVClientStructs.FFXIV.Client.Graphics.Render.Light;

namespace Lightwarden;

// The game's placed lights (lamps, and the fill lights level designers put in to light a place evenly) with a
// strength per light, saved per zone. Most fill lights have no shadows, so they light through walls, floors and
// ceilings. Found by walking the scene tree (every 2 s, every 0.5 s while the list is open); the strength is
// applied every frame (Framework update and right before the world-scene render) as the game's own intensity
// x strength. The game's own value is tracked: when a light's intensity differs from what Lightwarden last
// wrote, the game set it (time of day, flicker) and it becomes the new base. Before every write the light is
// checked to be the same object (vtable, render light, shape and position unchanged); everything is forgotten,
// without touching the old pointers, on loading screens and zone changes. Moving lights (on characters and
// effects) are listed but never changed.
internal sealed unsafe class SceneLights
{
    public sealed class Entry
    {
        public nint Light, Render, VTable;
        public LightShape Shape;
        public LightFlags Flags;
        public Vector3 Position, Color;
        public float Range, GameIntensity, Distance, Reach, Height, Bright;
        public float Written = float.NaN;   // what Lightwarden last wrote (NaN = nothing, the game's value is in place)
        public float Strength = 1f;         // the saved setting (1 = the game's); the UI may change it any time
        // (plugin 1.8.0) the night dimming of lights without a lamp: its target at the last scan (DimOf), and where the eased value is
        public float DimTarget = 1f, Dim = 1f;
        public string Key = "";
        public bool Visible, Near, Moving;
        public int Missed;                  // scans in a row it wasn't found
        // shadow test (not saved): the game's own shadow flags on this light, as Brio sets them on its GPose lights
        public volatile bool ShadowTest;
        // lamp shadows (Light & Shadow tab): chosen at the last scan as one of the lamps that light the spot around you most
        public bool Auto;
        public float AutoScore;
        // the shadows' strength while Lightwarden switches them on or off (0..1); the add-on scales the lamp's shadow by
        // it when it draws the lamp light (plugin 0.41 / add-on 0.40), so picks and drops fade instead of popping
        public float Fade;
        public LightFlags FadeBits;         // the flags kept on while the shadows fade out
        public int Listed;                  // frames it has been in the fade list sent to the add-on
        public bool ShadowApplied;          // Lightwarden changed its shadow flags (the test or lamp shadows); the values below are the light's own
        public LightFlags OrigFlags;
        public float OrigNear, OrigFar, OrigCharRange;
        // specular test (not saved): the light's specular-highlight flag cleared
        public bool SpecApplied, OrigSpec;
        // its fixture (plugin 0.47, add-on 0.45): measured from its own scenery map before its scenery shadows fade in
        public FixtureKind Fixture;
        public float FixtureNear, FixtureSize, FixtureShare;
        public SharedBridge.LampProbe FixtureProbe;   // the measurement it was decided on (for the report)
        public int MeasureFrames;           // frames it has had its scenery map while waiting for the measurement
        public int EmptyProbes;             // measurements that found (almost) nothing (a map not drawn yet): skipped
        public int Redraw;                  // frames its shadow flags are dropped, so the game draws its scenery map again
        public float AppliedNear;           // the near plane Lightwarden last gave it
        public LightFlags OwnFlags;         // the light's own flags (without what Lightwarden adds)
        // (plugin 1.12) a light at 0 truly off: its shadow flags taken away (DarkFlags: the ones it had), the add-on skips its light draw
        public bool DarkApplied;
        public LightFlags DarkFlags;
        public bool CastsShadows => (Flags & (LightFlags.CharacterShadows | LightFlags.ObjectShadows)) != 0;
    }

    private const LightFlags ShadowBits = LightFlags.CharacterShadows | LightFlags.ObjectShadows;
    // (plugin 1.12) a light at 0 is truly off: no shadow maps (its shadow flags off; the add-on skips its light draw, AtmosBridge's
    // lamps' light region bit 4)
    public volatile bool TrulyOff;

    // A lamp's fixture, from the add-on's measurement of its own scenery shadow map (Lightwarden-Fixture.hlsl): how many
    // of 1024 directions from the lamp hit something within a fixture-sized distance (a quarter of its reach, 0.6-3 m),
    // and how far those hits are. Open: shadows as they are. Small (a lantern's box, a shade, up to 0.8 m): its near
    // plane goes just past the fixture, so the fixture stays out of its own map. Big (a crystal, a closet): characters
    // only for that lamp. Fallback: not measured in time (off screen, or the add-on is older than 0.45): the manual
    // lantern clearance.
    public enum FixtureKind { Unknown, Open, Small, Big, Fallback }
    private readonly record struct FixtureInfo(FixtureKind Kind, float Near, float Size, float Share, SharedBridge.LampProbe Probe);
    private readonly Dictionary<string, FixtureInfo> fixtures = new();   // per zone, by light key
    public volatile bool FixtureAuto;
    // plugin 0.49: a small fixture is cleared from the lamp's own scenery map only when asked; by default such a lamp gets
    // character shadows only. A near plane is flat per tetrahedral face, so clearing a 0.5-1 m box cuts whatever the
    // lantern stands on differently on each side of a face seam: straight-edged wedges of light and shadow on the floor
    // (the House of the Crooked Coin, user 07:36). And the box is solid in the map (its glowing slits aren't holes), so
    // its scenery shadows can't be right anyway.
    public volatile bool FixtureClearSmall;
    // the add-on's latest measurements (at most 16), copied in place (plugin 0.62.x: a new array every frame before)
    private readonly SharedBridge.LampProbe[] probes = new SharedBridge.LampProbe[16];
    private int probeCount;
    // small: at least 70 % of directions blocked within 1 m (a lantern's box, wherever the lamp sits in it: 0.47 also asked
    // the hits to be at similar distances, and called the House of the Crooked Coin's box lanterns open); big: at least
    // 60 % blocked within the fixture limit, at similar distances, half of them beyond 1 m (a crystal)
    private const float FixtureSmallShare = 0.7f, FixtureBigShare = 0.6f, FixtureSmall = 1f, FixtureSpread = 3f, FixtureMaxNear = 1.1f;
    private const int FixtureWaitFrames = 600;   // about 10 s: a lamp off screen isn't drawn, so isn't measured (nor seen)
    // plugin 0.52: a measurement that found (almost) nothing around the lamp read a scenery map that wasn't drawn yet (any
    // lamp above the ground has most of its lower half blocked within its reach). The Limsa aetheryte plaza's globe lamps
    // were all measured "open, anywhere 0 %" and then went dark when their real map (with the globe) came: wait for another.
    private const float FixtureMinHits = 0.1f;
    public const int MaxLamps = 20;              // the game's shadow slots (ShadowManager +0x90, 20 lights), shared with its own

    /// <summary>Framework update: the add-on's latest fixture measurements.</summary>
    public void SetProbes(ReadOnlySpan<SharedBridge.LampProbe> list)
    {
        lock (sync)
        {
            probeCount = Math.Min(list.Length, probes.Length);
            list[..probeCount].CopyTo(probes);
        }
    }

    private const int MaxNodes = 200_000;
    private readonly object sync = new();
    private readonly Dictionary<nint, Entry> byLight = new();
    private readonly List<Entry> all = new();
    // lights Lightwarden had changed that then went missing from the scene tree for a while: if one comes back
    // unchanged, its own value is known again
    private readonly Dictionary<nint, Entry> forgotten = new();

    /// <summary>Lights reaching the camera or the player, brightest there first. Replaced as a whole at each scan.</summary>
    public IReadOnlyList<Entry> NearList { get; private set; } = Array.Empty<Entry>();
    public int Total { get; private set; }
    public int NodesVisited { get; private set; }
    public long GameChanges { get; private set; }
    public volatile bool AllOffTest;                // transient: every light off (not saved)
    public volatile bool SpecOffTest;               // transient: every light's specular highlights off (not saved)

    /// <summary>Placed lights with the shadow test on (not saved), for the window's list of tests.</summary>
    public int ShadowTestCount
    {
        get
        {
            lock (sync)
            {
                var n = 0;
                foreach (var e in all) if (e.ShadowTest) n++;
                return n;
            }
        }
    }

    /// <summary>The shadow test off on every placed light (Clear tests); each light's own flags come back at the next Apply.</summary>
    public void ClearShadowTests()
    {
        lock (sync) foreach (var e in all) e.ShadowTest = false;
    }

    // Lamp shadows: the game's own shadows switched on for the few lamps that light the spot around you most.
    // Set by the plugin every frame. Bits: the shadow flags to add (ObjectShadows = the scenery shadow map, drawn
    // once and kept; CharacterShadows = the character shadow map, drawn every frame). Lights with a longer range
    // than MaxRange are fill lights, left alone.
    public volatile bool AutoOn;
    public volatile int AutoCount = 3;
    public volatile int AutoBitsRaw = (int)ShadowBits;
    public volatile float AutoMaxRange = 30f;
    public volatile float AutoClearance = 1f;      // scenery shadows: near plane at least this (m), so a lantern doesn't block its lamp
    private const float PickMargin = 4f, KeepMargin = 6f;   // metres past the light's range: picked before you walk into it, kept after
    public int AutoChosen { get; private set; }      // lamps chosen at the last scan
    public int AutoCandidates { get; private set; }  // lamps that could have been chosen (missing those shadows, in reach)
    public bool AutoLayoutKnown { get; private set; } // the zone's layout of placed lights was read at the last scan
    // the zone's placed lights (LayoutWorld.ActiveLayout, type Light): only these get lamp shadows, so GPose lights
    // (the game's and Brio's) and effect lights are never touched; read at each scan while lamp shadows are on
    private readonly HashSet<nint> layoutLights = new();
    private LightFlags AutoBits => (LightFlags)AutoBitsRaw & ShadowBits;
    /// <summary>The flags Lamp shadows adds for a kind: 0 scenery and characters, 1 characters only.</summary>
    public static int BitsFor(int kind) => kind == 1 ? (int)LightFlags.CharacterShadows : (int)ShadowBits;

    private uint zone = uint.MaxValue;
    private long lastScan;
    public const float FadeSeconds = 0.75f;
    // (plugin 1.8.0) "Lights without a lamp, at night": each light's dimming by its key (1 = none; null = off), eased over DimSeconds
    public volatile Func<string, float>? DimOf;
    public const float DimSeconds = 2.5f;
    private long lastApply;

    /// <summary>Framework update: forget on zone changes, rescan now and then.</summary>
    public void Update(bool inWorld, uint territory, bool listShown, bool zoneHasSettings, Vector3 camera, Vector3 player, Func<string, float> strengthOf)
    {
        lock (sync)
        {
            if (!inWorld || territory != zone)
            {
                byLight.Clear(); all.Clear(); forgotten.Clear();
                fixtures.Clear();
                NearList = Array.Empty<Entry>();
                Total = 0;
                AutoChosen = AutoCandidates = 0;
                AutoLayoutKnown = false;
                layoutLights.Clear();
                zone = inWorld ? territory : uint.MaxValue;
                lastScan = 0;
                if (!inWorld) return;
            }
            if (!listShown && !zoneHasSettings && !AllOffTest && !SpecOffTest && !AutoOn && !AnyWritten()) return;
            var now = Environment.TickCount64;
            if (lastScan != 0 && now - lastScan < (listShown || AllOffTest || SpecOffTest ? 500 : AutoOn ? 1000 : 2000)) return;
            lastScan = now;
            Scan(camera, player, strengthOf);
        }
    }

    private bool AnyWritten()
    {
        foreach (var e in all) if (!float.IsNaN(e.Written) || e.SpecApplied || e.ShadowApplied) return true;
        return false;
    }

    public static string ZoneKey(uint territory, string key) => territory.ToString(CultureInfo.InvariantCulture) + "|" + key;

    /// <summary>(plugin 1.20.1) The zone whose saved light edits (placed lights, the lamp bake's choices, the area lights) apply in
    /// <paramref name="territory"/>. The game plays many quest cutscenes and solo duties in a copy of a zone: the same map under another
    /// zone number. <paramref name="family"/> is every zone with that map (the TerritoryType sheet's Bg), the zone itself among them. It's
    /// the zone itself when that has edits of its own (as before); else the one of the map's zones with edits (a town or the open world
    /// first, then the most edits, then the lowest number); with none anywhere, the map's town or open-world zone (the lowest number), so
    /// edits made in a copy are saved for the zone itself and apply in all its copies; else the zone itself.</summary>
    public static uint PickSettingsZone(uint territory, IReadOnlyList<uint> family, Func<uint, uint> useOf, Func<uint, int> editsOf)
    {
        if (editsOf(territory) > 0) return territory;
        uint best = territory; var bestMain = false; var bestN = 0; var found = false;
        foreach (var t in family)
        {
            if (t == territory) continue;
            var n = editsOf(t);
            if (n <= 0) continue;
            var main = IsMainUse(useOf(t));
            if (!found || (main && !bestMain) || (main == bestMain && (n > bestN || (n == bestN && t < best))))
            { best = t; bestMain = main; bestN = n; found = true; }
        }
        if (found) return best;
        if (IsMainUse(useOf(territory))) return territory;
        uint first = 0; var have = false;
        foreach (var t in family) if (IsMainUse(useOf(t)) && (!have || t < first)) { first = t; have = true; }
        return have ? first : territory;
    }

    /// <summary>A town or the open world (TerritoryIntendedUse 0, 1): a map's own zone, not a copy of it.</summary>
    public static bool IsMainUse(uint use) => use == 0 || use == 1;

    /// <summary>How long the last scan took (ms), shown with the placed lights.</summary>
    public double LastScanMs { get; private set; }
    // the walk's bookkeeping, kept and cleared for each scan (plugin 0.62.x: made anew every scan)
    private readonly HashSet<nint> scanSeen = new();
    private readonly Stack<nint> scanStack = new();
    private readonly HashSet<string> scanKeys = new();
    private readonly List<Entry> chooseCands = new();

    private void Scan(Vector3 camera, Vector3 player, Func<string, float> strengthOf)
    {
        var world = SceneWorld.Instance();
        if (world == null) return;
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        foreach (var e in all) e.Missed++;
        var seen = scanSeen;
        var stack = scanStack;
        var keys = scanKeys;
        seen.Clear();
        stack.Clear();
        keys.Clear();
        var root = (SceneObject*)world;
        NodesVisited = 0;
        if (root->ChildObject != null) stack.Push((nint)root->ChildObject);
        while (stack.Count > 0)
        {
            var first = (SceneObject*)stack.Pop();
            var node = first;
            var stop = false;
            do
            {
                if (++NodesVisited > MaxNodes) { stop = true; break; }
                if (!seen.Add((nint)node)) break;
                if (node->GetObjectType() == SceneObjectType.Light) Found((SceneLight*)node, camera, player, keys, strengthOf);
                if (node->ChildObject != null) stack.Push((nint)node->ChildObject);
                node = node->NextSiblingObject;
            } while (node != null && node != first);
            if (stop) break;
        }
        // lights gone from the tree: never written to while missing, forgotten after a while
        for (var i = all.Count - 1; i >= 0; i--)
        {
            var e = all[i];
            if (e.Missed <= 15) continue;
            byLight.Remove(e.Light);
            all.RemoveAt(i);
            if (!float.IsNaN(e.Written) && forgotten.Count < 512) forgotten[e.Light] = e;
        }
        var near = new List<Entry>();
        var total = 0;
        foreach (var e in all)
        {
            if (e.Missed != 0) continue;
            total++;
            if (e.Near) near.Add(e);
        }
        near.Sort((a, b) => b.Reach.CompareTo(a.Reach));
        NearList = near;
        Total = total;
        ReadLayoutLights();
        ChooseLamps();
        LastScanMs = System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds;
    }

    // the scene lights the zone's layout places (the route Proteus takes; in the Tertium and Tuliyollal captures
    // exactly the lights the scene walk finds)
    private void ReadLayoutLights()
    {
        layoutLights.Clear();
        AutoLayoutKnown = false;
        if (!AutoOn) return;
        try
        {
            var world = LayoutWorld.Instance();
            var layout = world == null ? null : world->ActiveLayout;
            var key = InstanceType.Light;
            if (layout == null || !layout->InstancesByType.TryGetValuePointer(in key, out var bucketPtr) || bucketPtr == null || bucketPtr->Value == null) return;
            foreach (var entry in *bucketPtr->Value)
            {
                var instance = (LightLayoutInstance*)entry.Item2.Value;
                if (instance == null || instance->GraphicsObject == null) continue;
                layoutLights.Add((nint)instance->GraphicsObject);
            }
            AutoLayoutKnown = true;
        }
        catch (Exception)
        {
            layoutLights.Clear();
            AutoLayoutKnown = false;
        }
    }

    // Lamp shadows: the N lamps lighting the spot around you most that don't have those shadows yet. Placed lights
    // only (the zone's layout): point and spot lights with a range up to AutoMaxRange, not moving, not hidden, not
    // switched off here, within their range + 4 m of the camera or the player (+ 6 m to stay picked), so a lamp is
    // picked before you walk into its light and dropped after you've left it (0.39.0 used the range itself: lamps
    // switched while you stood in their light). Ranked by intensity x brightest colour x (1 - d / (range + margin))^2;
    // a lamp already picked counts twice as much, so two similar lamps don't swap back and forth.
    private void ChooseLamps()
    {
        var on = AutoOn;
        var n = Math.Clamp(AutoCount, 0, MaxLamps);
        var bits = AutoBits;
        var maxRange = AutoMaxRange;
        var cands = chooseCands;
        cands.Clear();
        foreach (var e in all)
        {
            var own = e.ShadowApplied ? e.OrigFlags : e.Flags;
            // line lights (shape 5, strip lights up to 50 m long) are left alone: their shadow map is drawn from the middle
            var reach = e.Range + (e.Auto ? KeepMargin : PickMargin);
            var ok = on && n > 0 && bits != 0 && e.Missed == 0 && !e.Moving && e.Visible && !e.ShadowTest && layoutLights.Contains(e.Light)
                && (e.Shape == LightShape.PointLight || e.Shape == LightShape.SpotLight)
                && e.Range >= 0.5f && e.Range <= maxRange && e.Distance < reach && e.Strength > 0.001f && e.GameIntensity > 0f
                && (own & bits) != bits;
            var f = ok ? 1f - e.Distance / reach : 0f;
            e.AutoScore = ok ? e.Bright * f * f * (e.Auto ? 2f : 1f) : 0f;
            if (ok && e.AutoScore > 0f) cands.Add(e);
            else e.Auto = false;
        }
        cands.Sort((a, b) => b.AutoScore.CompareTo(a.AutoScore));
        for (var i = 0; i < cands.Count; i++) cands[i].Auto = i < n;
        AutoChosen = Math.Min(n, cands.Count);
        AutoCandidates = cands.Count;
    }

    private void Found(SceneLight* light, Vector3 camera, Vector3 player, HashSet<string> keys, Func<string, float> strengthOf)
    {
        var r = light->RenderLight;
        if (r == null) return;
        Vector3 pos = ((SceneObject*)light)->Position;
        var vt = *(nint*)light;
        if (!byLight.TryGetValue((nint)light, out var e) || e.Render != (nint)r || e.VTable != vt || e.Shape != r->LightShape)
        {
            // new, or another light now lives at this address: the old entry is never touched again
            if (e != null) all.Remove(e);
            e = new Entry { Light = (nint)light, Render = (nint)r, VTable = vt, Shape = r->LightShape, Position = pos, GameIntensity = r->Intensity };
            if (forgotten.Remove((nint)light, out var old) && old.Render == (nint)r && old.VTable == vt && old.Shape == r->LightShape
                && BitConverter.SingleToInt32Bits(r->Intensity) == BitConverter.SingleToInt32Bits(old.Written))
            {
                e.GameIntensity = old.GameIntensity;
                e.Written = old.Written;
            }
            byLight[(nint)light] = e;
            all.Add(e);
        }
        else if (Vector3.DistanceSquared(e.Position, pos) > 1e-4f)
        {
            e.Moving = true;
            e.Position = pos;
        }
        e.Missed = 0;
        e.Flags = r->LightFlags;
        e.OwnFlags = e.ShadowApplied ? e.OrigFlags : r->LightFlags;
        e.Color = r->Color;
        e.Range = r->Range;
        e.Visible = ((SceneDrawObject*)light)->IsVisible;
        if (float.IsNaN(e.Written)) e.GameIntensity = r->Intensity;
        var key = string.Format(CultureInfo.InvariantCulture, "{0}:{1:0.0},{2:0.0},{3:0.0}", (uint)e.Shape, pos.X, pos.Y, pos.Z);
        if (!keys.Add(key))
        {
            var n = 2;
            while (!keys.Add(key + "#" + n.ToString(CultureInfo.InvariantCulture))) n++;
            key += "#" + n.ToString(CultureInfo.InvariantCulture);
        }
        e.Key = key;
        e.Strength = e.Moving ? 1f : strengthOf(key);
        var dimOf = DimOf;
        e.DimTarget = e.Moving || dimOf == null ? 1f : Math.Clamp(dimOf(key), 0f, 1f);
        var d = MathF.Min(Vector3.Distance(pos, camera), Vector3.Distance(pos, player));
        e.Distance = d;
        e.Height = pos.Y - camera.Y;
        var bright = MathF.Max(e.GameIntensity, 0f) * MathF.Max(MathF.Max(e.Color.X, e.Color.Y), e.Color.Z);
        e.Bright = bright;
        if (e.Shape == LightShape.WorldLight) { e.Near = true; e.Reach = bright; }
        else
        {
            e.Near = e.Range > 0f && d < e.Range;
            var f = e.Near ? 1f - d / e.Range : 0f;
            e.Reach = bright * f * f;
        }
    }

    // the same light object as when it was found, still in place
    private static bool Valid(Entry e)
    {
        var o = (SceneObject*)e.Light;
        if (*(nint*)e.Light != e.VTable) return false;
        if ((nint)((SceneLight*)e.Light)->RenderLight != e.Render) return false;
        if (((RenderLight*)e.Render)->LightShape != e.Shape) return false;
        Vector3 pos = o->Position;
        return Vector3.DistanceSquared(pos, e.Position) <= 1e-4f;
    }

    /// <summary>Every frame: the strengths, or the game's values back. beforeScene: skipped if a scan is running.</summary>
    public void Apply(bool enabled, bool beforeScene)
    {
        if (beforeScene) { if (!Monitor.TryEnter(sync)) return; }
        else Monitor.Enter(sync);
        try
        {
            var allOff = AllOffTest;
            var specOff = enabled && SpecOffTest;
            var autoBits = enabled && AutoOn ? AutoBits : 0;
            var clearance = Math.Clamp(AutoClearance, 0.1f, 3f);
            // lamps given scenery shadows: measure each one's fixture first (plugin 0.47)
            var measure = (autoBits & LightFlags.ObjectShadows) != 0 && FixtureAuto;
            var now = System.Diagnostics.Stopwatch.GetTimestamp();
            var dt = lastApply == 0 ? 0f : (float)Math.Clamp((now - lastApply) / (double)System.Diagnostics.Stopwatch.Frequency, 0.0, 0.25);
            lastApply = now;
            var step = dt / FadeSeconds;
            var dimStep = dt / DimSeconds;
            for (var i = all.Count - 1; i >= 0; i--)
            {
                var e = all[i];
                // (1.8.0) the night dimming, eased (back to 1 at once when Lightwarden is off or the light moves)
                if (!enabled || e.Moving) e.Dim = 1f;
                else if (e.Dim != e.DimTarget) e.Dim = e.Dim < e.DimTarget ? MathF.Min(e.DimTarget, e.Dim + dimStep) : MathF.Max(e.DimTarget, e.Dim - dimStep);
                var s = !enabled || e.Moving ? 1f : allOff ? 0f : e.Strength * e.Dim;
                // lamp shadows: a picked lamp goes into the fade list first (strength 0), gets its flags once the add-on
                // has had the list for a frame, then fades in; a dropped lamp fades out, then loses its flags
                var want = enabled && !e.Moving && autoBits != 0 && e.Auto;
                // this lamp's flags and smallest near plane; a lamp whose fixture is being measured has its flags (the game
                // draws its scenery map, the add-on measures it) while its fade is held at 0
                var bits = autoBits;
                var minNear = clearance;
                var holding = false;
                if (want && measure && (e.OwnFlags & LightFlags.ObjectShadows) == 0)
                {
                    if (e.Fixture == FixtureKind.Unknown && fixtures.TryGetValue(e.Key, out var known))
                    {
                        e.Fixture = known.Kind; e.FixtureNear = known.Near; e.FixtureSize = known.Size; e.FixtureShare = known.Share;
                        e.FixtureProbe = known.Probe;
                    }
                    if (e.Fixture == FixtureKind.Unknown && e.Listed >= 2 && !beforeScene)
                    {
                        if (e.ShadowApplied) e.MeasureFrames++;
                        TryDecide(e);
                        // not measured in time (off screen all along, only empty maps, or the add-on can't): character shadows
                        // only (plugin 0.52; it was the manual clearance, whose flat near plane cuts wedges into the light)
                        if (e.Fixture == FixtureKind.Unknown && e.MeasureFrames > FixtureWaitFrames) e.Fixture = FixtureKind.Fallback;
                    }
                    switch (e.Fixture)
                    {
                        case FixtureKind.Unknown: minNear = 0f; holding = e.Listed >= 2; break;
                        case FixtureKind.Open: minNear = 0f; break;
                        case FixtureKind.Small:
                            if (FixtureClearSmall) minNear = e.FixtureNear;
                            else bits = autoBits & ~LightFlags.ObjectShadows;
                            break;
                        case FixtureKind.Big: bits = autoBits & ~LightFlags.ObjectShadows; break;
                        case FixtureKind.Fallback: bits = autoBits & ~LightFlags.ObjectShadows; break;
                    }
                }
                else if (!want)
                {
                    e.MeasureFrames = 0;
                    if (e.Fade <= 0f) e.Fixture = FixtureKind.Unknown;   // re-read from the cache when picked again
                }
                if (want) e.FadeBits = bits;
                var ready = want && !holding && e.Redraw == 0 && (e.Listed >= 2 || e.Fade > 0f);
                if (!enabled || e.Moving) e.Fade = 0f;
                else if (ready) e.Fade = MathF.Min(1f, e.Fade + step);
                else if (!want) e.Fade = MathF.Max(0f, e.Fade - step);
                if (!want && e.Fade <= 0f) e.Listed = 0;
                // the shadow flags Lightwarden adds to this light now: the test's both, or lamp shadows' (none while the game
                // is made to draw its scenery map again with the new near plane)
                var shadow = !enabled || e.Moving ? 0 : e.ShadowTest ? ShadowBits : e.Redraw > 0 ? 0
                    : ready || holding ? bits : e.Fade > 0f ? e.FadeBits : 0;
                if (e.Redraw > 0 && !beforeScene) e.Redraw--;
                var spec = specOff && !e.Moving;
                // (plugin 1.12) a light at 0 truly off: no shadows of Lightwarden's, and its own shadow flags off (ApplyDark)
                var dark = enabled && TrulyOff && !e.Moving && s <= 0f;
                if (dark) shadow = 0;
                if (s == 1f && float.IsNaN(e.Written) && shadow == 0 && !e.ShadowApplied && !spec && !e.SpecApplied && !e.DarkApplied) continue;
                if (e.Missed > 0) continue;   // not in the scene tree at the last scan: left alone until it's back
                if (!Valid(e))
                {
                    // gone or replaced: never touched again
                    byLight.Remove(e.Light);
                    all.RemoveAt(i);
                    continue;
                }
                var r = (RenderLight*)e.Render;
                // a new near plane while the lamp already has its scenery map (a fixture decided, the clearance moved), or
                // scenery shadows added to a lamp that already has a shadow slot (it had character shadows only): the game
                // draws a scenery map only when the slot changes (or nearby objects do), so drop the flags for a frame first
                if (!beforeScene && shadow != 0 && e.ShadowApplied && (shadow & LightFlags.ObjectShadows) != 0
                    && ((r->LightFlags & LightFlags.ObjectShadows) == 0 || MathF.Abs(NearFor(e, shadow, minNear) - e.AppliedNear) > 1e-4f))
                {
                    e.Redraw = 1;   // this frame and the next
                    shadow = 0;
                }
                // (plugin 1.12) a light coming back on gets its own shadow flags back before ApplyShadows, which keeps the flags it
                // finds as the light's own; one going off loses them after (ApplyShadows has put the light's own back by then)
                if (!dark) ApplyDark(e, r, false);
                ApplyShadows(e, r, shadow, minNear);
                if (dark) ApplyDark(e, r, true);
                ApplySpecTest(e, r, spec);
                if (s == 1f && float.IsNaN(e.Written)) continue;
                var cur = r->Intensity;
                if (float.IsNaN(e.Written) || BitConverter.SingleToInt32Bits(cur) != BitConverter.SingleToInt32Bits(e.Written))
                {
                    if (!float.IsNaN(e.Written)) GameChanges++;
                    e.GameIntensity = cur;
                }
                if (s == 1f)
                {
                    r->Intensity = e.GameIntensity;
                    e.Written = float.NaN;
                    continue;
                }
                var v = e.GameIntensity * Math.Clamp(s, 0f, 4f);
                if (BitConverter.SingleToInt32Bits(cur) != BitConverter.SingleToInt32Bits(v)) r->Intensity = v;
                e.Written = v;
            }
        }
        finally { Monitor.Exit(sync); }
    }

    // a measurement of this lamp's own scenery map (taken after it got it, with the near plane it has now): decide
    private void TryDecide(Entry e)
    {
        for (var i = 0; i < probeCount; i++)
        {
            var p = probes[i];
            if (Vector3.DistanceSquared(p.Position, e.Position) > 0.0025f) continue;           // 5 cm
            if (MathF.Abs(p.Near - MathF.Max(e.AppliedNear, 0.1f)) > 0.02f) continue;          // another near plane
            if (p.Age + 2f > e.MeasureFrames) continue;                                         // from before its map
            if (p.Dirs > 0 && p.Frac < FixtureMinHits)
            {
                // (almost) nothing around it, not even the ground: its scenery map wasn't drawn yet. Wait for another.
                if (p.Age < 1f) e.EmptyProbes++;
                continue;
            }
            var kind = FixtureKind.Open;
            var near = 0f;
            var size = 0f;
            var share = 0f;
            if (p.Dirs > 0 && p.FracSmall >= FixtureSmallShare && p.M95 > 0f)
            {
                // boxed in within a metre: keep the whole box out of the lamp's own map
                kind = FixtureKind.Small; size = p.M95; share = p.FracSmall;
                near = Math.Clamp(p.M95 * 1.1f + 0.02f, 0.1f, FixtureMaxNear);
            }
            else if (p.Dirs > 0 && p.FracNear >= FixtureBigShare && p.S50 > FixtureSmall && p.S25 > 0f && p.S95 <= FixtureSpread * p.S25)
            {
                // a shell around the lamp, too big to clip away with the near plane (a crystal, a closet)
                kind = FixtureKind.Big; size = p.S95; share = p.FracNear;
            }
            e.Fixture = kind; e.FixtureNear = near; e.FixtureSize = size; e.FixtureShare = share; e.FixtureProbe = p;
            fixtures[e.Key] = new FixtureInfo(kind, near, size, share, p);
            // a new near plane only takes effect when the game draws the scenery map again: drop the flags for two frames
            if (kind == FixtureKind.Small) e.Redraw = 2;
            return;
        }
    }

    /// <summary>Each picked lamp's measurement and decision (the Light & Shadow tab's tooltip and the report).</summary>
    public string FixtureDetails()
    {
        static string F(float v) => v < 0f ? "-" : v.ToString("0.00", CultureInfo.InvariantCulture);
        static string P(float v) => (v * 100f).ToString("0", CultureInfo.InvariantCulture) + " %";
        lock (sync)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var e in all)
            {
                if (!e.Auto || e.Missed > 0) continue;
                var p = e.FixtureProbe;
                var what = e.Fixture switch
                {
                    FixtureKind.Open => "open",
                    FixtureKind.Small => FixtureClearSmall ? $"small fixture, near plane {F(e.FixtureNear)} m" : "small fixture: characters only",
                    FixtureKind.Big => "big fixture: characters only",
                    FixtureKind.Fallback => "not measured: character shadows only",
                    _ => "being measured",
                };
                sb.Append($"{e.Key} (range {e.Range.ToString("0.0", CultureInfo.InvariantCulture)} m, {e.Distance.ToString("0", CultureInfo.InvariantCulture)} m away): {what}");
                if (e.EmptyProbes > 0) sb.Append($" ({e.EmptyProbes} empty measurement{(e.EmptyProbes == 1 ? "" : "s")} skipped: its map wasn't drawn yet)");
                if (e.Fixture is FixtureKind.Open or FixtureKind.Small or FixtureKind.Big)
                    sb.Append($"; blocked within 1 m {P(p.FracSmall)} (50/95 %: {F(p.M50)}/{F(p.M95)} m), within {F(MathF.Min(MathF.Max(0.25f * p.Far, 0.6f), 3f))} m {P(p.FracNear)} "
                        + $"(25/50/95 %: {F(p.S25)}/{F(p.S50)}/{F(p.S95)} m), anywhere {P(p.Frac)}; measured with near {F(p.Near)}, far {F(p.Far)}");
                sb.Append('\n');
            }
            return sb.ToString().TrimEnd();
        }
    }

    /// <summary>The picked lamps' fixtures, for the Light & Shadow tab.</summary>
    public string FixtureSummary()
    {
        lock (sync)
        {
            int open = 0, small = 0, big = 0, wait = 0, fallback = 0;
            float smallMax = 0f, bigMax = 0f;
            foreach (var e in all)
            {
                if (!e.Auto || e.Missed > 0) continue;
                switch (e.Fixture)
                {
                    case FixtureKind.Open: open++; break;
                    case FixtureKind.Small: small++; smallMax = MathF.Max(smallMax, e.FixtureSize); break;
                    case FixtureKind.Big: big++; bigMax = MathF.Max(bigMax, e.FixtureSize); break;
                    case FixtureKind.Fallback: fallback++; break;
                    default: wait++; break;
                }
            }
            var parts = new List<string>();
            if (open > 0) parts.Add($"{open} open");
            if (small > 0) parts.Add(FixtureClearSmall
                ? $"{small} inside a small fixture (up to {smallMax.ToString("0.00", CultureInfo.InvariantCulture)} m), kept out of its own shadow map"
                : $"{small} inside a small fixture (up to {smallMax.ToString("0.00", CultureInfo.InvariantCulture)} m): characters only");
            if (big > 0) parts.Add($"{big} inside a big one (up to {bigMax.ToString("0.0", CultureInfo.InvariantCulture)} m): characters only");
            if (wait > 0) parts.Add($"{wait} being measured");
            if (fallback > 0) parts.Add($"{fallback} not measured: characters only");
            return parts.Count == 0 ? "" : "Fixtures of the picked lamps: " + string.Join("; ", parts) + ".";
        }
    }

    /// <summary>
    /// Lamps whose shadows are being switched on or off, for the add-on: world position and shadow strength (0..1).
    /// Picked lamps are listed (strength 0) before they get their flags. Framework thread, after Apply.
    /// </summary>
    public int FadeList(Span<Vector4> dst)
    {
        lock (sync)
        {
            var n = 0;
            foreach (var e in all)
            {
                if (n >= dst.Length) break;
                if (e.Missed > 0 || e.ShadowTest || e.Moving) continue;
                var listed = (e.Auto && AutoOn) || e.Fade > 0f;
                if (!listed || e.Fade >= 0.999f) continue;
                dst[n++] = new Vector4(e.Position, e.Fade);
                if (e.Listed < 1000) e.Listed++;
            }
            return n;
        }
    }

    /// <summary>Plugin unloading: the game's values back on every light still in place.</summary>
    public void RestoreAll()
    {
        lock (sync)
        {
            foreach (var e in all)
            {
                if ((float.IsNaN(e.Written) && !e.ShadowApplied && !e.SpecApplied && !e.DarkApplied) || e.Missed > 0 || !Valid(e)) continue;
                var r = (RenderLight*)e.Render;
                ApplyShadows(e, r, 0, 0f);
                ApplyDark(e, r, false);   // (plugin 1.12)
                ApplySpecTest(e, r, false);
                if (float.IsNaN(e.Written)) continue;
                if (BitConverter.SingleToInt32Bits(r->Intensity) == BitConverter.SingleToInt32Bits(e.Written)) r->Intensity = e.GameIntensity;
                e.Written = float.NaN;
            }
            byLight.Clear(); all.Clear(); forgotten.Clear();
            NearList = Array.Empty<Entry>();
        }
    }

    // The game's own shadow flags added to a light (the shadow test: both; lamp shadows: the chosen kind).
    // ObjectShadows makes the game draw a scenery shadow map for the light (kept once drawn), CharacterShadows a
    // character shadow map (every frame). The light's own flags stay; bits it already has aren't touched.
    // Shadowless lights carry placeholder shadow planes (near 0.1 or 1, far 0.5) and character range 0: they get
    // what the game's own shadowed lamps use (near 0.1 m, far = the light's range, character range = its range).
    // Scenery shadows added by Lightwarden get a near plane of at least the lantern clearance: a lamp inside a closed
    // lantern is otherwise blacked out by the lantern's own walls (0.39.0, the House of the Crooked Coin's box
    // lanterns: their floor light vanished whenever they were picked).
    // The light's own values are kept and put back when Lightwarden stops (add = 0).
    // Seen in captures (2026-10-28): with a scenery shadow map the game stops darkening the lamp's light with its
    // ambient occlusion (the shadow map does that job), so corners it lights get brighter; with only a character
    // map, or none, it keeps the occlusion.
    // the light's own planes are placeholders when it had no shadows (Tuliyollal: near 0.1, far 0.5; elsewhere near 1,
    // far 0.5) or they span less than half a metre (OrigFlags/OrigNear/OrigFar: valid once its shadows are applied)
    private static bool Placeholder(Entry e) => (e.OrigFlags & ShadowBits) == 0 || !(e.OrigNear > 0f && e.OrigFar > e.OrigNear + 0.5f);
    private static float FarFor(Entry e) => Placeholder(e) ? MathF.Max(e.Range, 1f) : e.OrigFar;
    // scenery shadows we add: at least the clearance (the manual lantern clearance, or a measured fixture's; 0 = the light's
    // own), so a lamp's fixture stays out of its map (the game's own shadowed lanterns use 0.4-1.7 m in the House of the
    // Crooked Coin)
    private static float NearFor(Entry e, LightFlags add, float clearance)
    {
        var near = Placeholder(e) ? 0.1f : e.OrigNear;
        if ((add & LightFlags.ObjectShadows) != 0 && (e.OrigFlags & LightFlags.ObjectShadows) == 0) near = MathF.Max(near, clearance);
        return MathF.Min(near, FarFor(e) * 0.5f);
    }

    private static void ApplyShadows(Entry e, RenderLight* r, LightFlags add, float clearance)
    {
        if (add != 0)
        {
            if (!e.ShadowApplied)
            {
                e.OrigFlags = r->LightFlags;
                e.OrigNear = r->ShadowPlaneNear;
                e.OrigFar = r->ShadowPlaneFar;
                e.OrigCharRange = r->CharacterShadowRange;
                e.ShadowApplied = true;
            }
            e.OwnFlags = e.OrigFlags;
            var flags = (r->LightFlags & ~ShadowBits) | (e.OrigFlags & ShadowBits) | add;
            if (r->LightFlags != flags) r->LightFlags = flags;
            var far = FarFor(e);
            var near = NearFor(e, add, clearance);
            e.AppliedNear = near;
            if (r->ShadowPlaneNear != near) r->ShadowPlaneNear = near;
            if (r->ShadowPlaneFar != far) r->ShadowPlaneFar = far;
            if ((add & LightFlags.CharacterShadows) != 0 && !(e.OrigCharRange > 0f))
            {
                var range = MathF.Max(e.Range, 1f);
                if (r->CharacterShadowRange != range) r->CharacterShadowRange = range;
            }
            else if (r->CharacterShadowRange != e.OrigCharRange) r->CharacterShadowRange = e.OrigCharRange;
            return;
        }
        if (!e.ShadowApplied) return;
        r->LightFlags = (r->LightFlags & ~ShadowBits) | (e.OrigFlags & ShadowBits);
        e.OwnFlags = e.OrigFlags;
        r->ShadowPlaneNear = e.OrigNear;
        r->ShadowPlaneFar = e.OrigFar;
        r->CharacterShadowRange = e.OrigCharRange;
        e.ShadowApplied = false;
    }

    // (plugin 1.12) a light at 0 truly off: its shadow flags off, the ones it had kept and put back when it's on again (Apply calls it after
    // ApplyShadows going off, before it coming back; ApplyShadows adds none while it's off)
    private static void ApplyDark(Entry e, RenderLight* r, bool dark)
    {
        if (dark)
        {
            if (!e.DarkApplied) { e.DarkFlags = r->LightFlags & ShadowBits; e.DarkApplied = true; }
            if ((r->LightFlags & ShadowBits) != 0) r->LightFlags &= ~ShadowBits;
            return;
        }
        if (!e.DarkApplied) return;
        r->LightFlags |= e.DarkFlags;
        e.DarkApplied = false;
    }

    // Specular test: the light's specular-highlight flag ("spec") cleared, to see whether a highlight on screen
    // comes from a placed light's specular. Only that bit is touched; it's put back when the test ends.
    private static void ApplySpecTest(Entry e, RenderLight* r, bool on)
    {
        if (on)
        {
            if (!e.SpecApplied)
            {
                e.OrigSpec = (r->LightFlags & LightFlags.SpecularHighlights) != 0;
                e.SpecApplied = true;
            }
            if ((r->LightFlags & LightFlags.SpecularHighlights) != 0) r->LightFlags &= ~LightFlags.SpecularHighlights;
            return;
        }
        if (!e.SpecApplied) return;
        if (e.OrigSpec) r->LightFlags |= LightFlags.SpecularHighlights;
        e.SpecApplied = false;
    }




    public static string ShapeText(LightShape s) => s switch
    {
        LightShape.WorldLight => "world",
        LightShape.PointLight => "point",
        LightShape.SpotLight => "spot",
        LightShape.FlatLight => "flat",
        _ => "type " + ((uint)s).ToString(CultureInfo.InvariantCulture),
    };

    public static string ShadowText(LightFlags f) =>
        (f & (LightFlags.CharacterShadows | LightFlags.ObjectShadows)) != 0 ? "casts shadows" : "no shadows";
}
