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

internal sealed unsafe class SceneLights
{
    public sealed class Entry
    {
        public nint Light, Render, VTable;
        public LightShape Shape;
        public LightFlags Flags;
        public Vector3 Position, Color;
        public float Range, GameIntensity, Distance, Reach, Height, Bright;
        public float Written = float.NaN;
        public float Strength = 1f;
        public bool AsPoint, ShapeWritten;
        public uint LeftZone;
        public float DimTarget = 1f, Dim = 1f;
        public string Key = "";
        public string BaseKey = ""; public Vector3 KeyPos; public LightShape KeyShape;
        public bool Visible, Near, Moving;
        public int Missed;
        public volatile bool ShadowTest;
        public bool Auto;
        public float AutoScore;
        public float Fade;
        public LightFlags FadeBits;
        public int Listed;
        public bool ShadowApplied;
        public LightFlags OrigFlags;
        public float OrigNear, OrigFar, OrigCharRange;
        public bool SpecApplied, OrigSpec;
        public FixtureKind Fixture;
        public float FixtureNear, FixtureSize, FixtureShare;
        public SharedBridge.LampProbe FixtureProbe;
        public int MeasureFrames;
        public int EmptyProbes;
        public int Redraw;
        public float AppliedNear;
        public LightFlags OwnFlags;
        public bool DarkApplied;
        public LightFlags DarkFlags;
        public bool CastsShadows => (Flags & (LightFlags.CharacterShadows | LightFlags.ObjectShadows)) != 0;
        public bool HasTint, UserShadows;
        /// <summary>Any edit of yours on it.</summary>
        public bool HasUserEdit => MathF.Abs(Strength - 1f) >= 0.005f || AsPoint || HasTint || RangeScale < 0.995f || UserShadows || Move != Vector3.Zero;
        public Vector3 Move, GamePos, WrittenPos;
        public bool MoveWritten, MoveRefused;
        public LightFlags MoveFlags;
        public int MoveBack;
        public Vector3 Tint = Vector3.One;
        public float RangeScale = 1f;
        public Vector3 GameColor, WrittenColor;
        public bool ColorWritten;
        public float GameRange, WrittenRange = float.NaN;
    }

    private const LightFlags ShadowBits = LightFlags.CharacterShadows | LightFlags.ObjectShadows;
    public volatile bool TrulyOff;

    public enum FixtureKind { Unknown, Open, Small, Big, Fallback }
    private readonly record struct FixtureInfo(FixtureKind Kind, float Near, float Size, float Share, SharedBridge.LampProbe Probe);
    private readonly Dictionary<string, FixtureInfo> fixtures = new();
    public volatile bool FixtureAuto;
    public volatile bool FixtureClearSmall;
    private readonly SharedBridge.LampProbe[] probes = new SharedBridge.LampProbe[16];
    private int probeCount;
    private const float FixtureSmallShare = 0.7f, FixtureBigShare = 0.6f, FixtureSmall = 1f, FixtureSpread = 3f, FixtureMaxNear = 1.1f;
    private const int FixtureWaitFrames = 600;
    private const float FixtureMinHits = 0.1f;
    public const int MaxLamps = 20;

    /// <summary>Framework update.</summary>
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
    private readonly Dictionary<nint, Entry> forgotten = new();
    private readonly Dictionary<nint, Entry> shapeLeft = new();
    private readonly System.Collections.Concurrent.ConcurrentDictionary<nint, byte> switched = new();
    public bool IsSwitched(nint light) => switched.ContainsKey(light);
    private readonly System.Collections.Concurrent.ConcurrentDictionary<nint, (float Written, float Game)> heldGame = new();
    private readonly System.Collections.Concurrent.ConcurrentDictionary<nint, (Vector3 At, Vector3 Game)> movedNow = new();
    public bool GamePlace(nint light, Vector3 now, out Vector3 game)
    {
        if (movedNow.TryGetValue(light, out var m) && SameBits(m.At, now)) { game = m.Game; return true; }
        game = now;
        return false;
    }
    public bool GameIntensityHeld(nint light, float now, out float game)
    {
        game = now;
        if (!heldGame.TryGetValue(light, out var h)
            || BitConverter.SingleToInt32Bits(h.Written) != BitConverter.SingleToInt32Bits(now)) return false;
        game = h.Game;
        return true;
    }
    private void NoteWritten(Entry e)
    {
        if (float.IsNaN(e.Written)) heldGame.TryRemove(e.Light, out _);
        else heldGame[e.Light] = (e.Written, e.GameIntensity);
    }
    private void MarkShape(Entry e, bool written)
    {
        e.ShapeWritten = written;
        if (written) switched[e.Light] = 1; else switched.TryRemove(e.Light, out _);
    }
    private static bool HoldsWritten(Entry e)
        => e.ShapeWritten || e.ColorWritten || !float.IsNaN(e.WrittenRange) || !float.IsNaN(e.Written) || HoldsFlags(e);
    private static bool HoldsFlags(Entry e) => e.ShadowApplied || e.DarkApplied || e.SpecApplied || e.MoveWritten || e.MoveFlags != 0;
    private void LeaveShape(Entry e)
    {
        if (!HoldsWritten(e)) return;
        e.LeftZone = zone;
        shapeLeft[e.Light] = e;
    }
    private void ShapeBackIfSame(Entry e)
    {
        if (!e.ShapeWritten && !e.ColorWritten && float.IsNaN(e.WrittenRange) && !HoldsFlags(e)) return;
        if (e.MoveWritten && *(nint*)e.Light == e.VTable && SameBits(((SceneObject*)e.Light)->Position, e.WrittenPos)) LeaveShape(e);
        if (*(nint*)e.Light != e.VTable || (nint)((SceneLight*)e.Light)->RenderLight != e.Render)
        {
            if (e.ShapeWritten) switched.TryRemove(e.Light, out _);
            return;
        }
        var r = (RenderLight*)e.Render;
        GiveFlagsBack(e, r);
        if (e.MoveWritten && !SameBits(((SceneObject*)e.Light)->Position, e.WrittenPos)) PutBackOnce(e);
        if (e.ShapeWritten)
        {
            if (r->LightShape == LightShape.PointLight) r->LightShape = e.Shape;
            MarkShape(e, false);
        }
        ApplyColorRange(e, r, false, false);
        ApplyShadows(e, r, 0, 0f);
        ApplyDark(e, r, false);
        ApplySpecTest(e, r, false);
    }

    /// <summary>Lights reaching the camera or the player, brightest there first.</summary>
    public IReadOnlyList<Entry> NearList { get; private set; } = Array.Empty<Entry>();
    public int Total { get; private set; }
    public IReadOnlyList<Entry> FoundList { get; private set; } = Array.Empty<Entry>();
    public static bool IsWorldLight(Entry e) => e.Shape == LightShape.WorldLight;
    public const string PointSuffix = "|point";
    public static bool IsSpot(Entry e) => e.Shape == LightShape.SpotLight;
    public const string TintSuffixR = "|cr", TintSuffixG = "|cg", TintSuffixB = "|cb";
    public const string RangeSuffix = "|range", ShadowsSuffix = "|shadows";
    public const string MoveSuffixX = "|mx", MoveSuffixY = "|my", MoveSuffixZ = "|mz";
    public const float MoveMax = 50f;
    public const float RangeScaleMin = 0.25f;
    public struct Edit
    {
        public bool HasStrength, HasTint, AsPoint, Shadows;
        public float Strength, Range;
        public Vector3 Tint, Move;
        public static readonly Edit None = new() { Strength = 1f, Range = 1f };
        /// <summary>A saved entry put in.</summary>
        public void Take(ReadOnlySpan<char> suffix, float v)
        {
            if (suffix.Length == 0) { HasStrength = true; Strength = v; }
            else if (suffix.SequenceEqual(PointSuffix)) AsPoint = true;
            else if (suffix.SequenceEqual(TintSuffixR)) { HasTint = true; Tint.X = v; }
            else if (suffix.SequenceEqual(TintSuffixG)) Tint.Y = v;
            else if (suffix.SequenceEqual(TintSuffixB)) Tint.Z = v;
            else if (suffix.SequenceEqual(RangeSuffix)) Range = v;
            else if (suffix.SequenceEqual(ShadowsSuffix)) Shadows = true;
            else if (!float.IsFinite(v)) { }
            else if (suffix.SequenceEqual(MoveSuffixX)) Move.X = Math.Clamp(v, -MoveMax, MoveMax);
            else if (suffix.SequenceEqual(MoveSuffixY)) Move.Y = Math.Clamp(v, -MoveMax, MoveMax);
            else if (suffix.SequenceEqual(MoveSuffixZ)) Move.Z = Math.Clamp(v, -MoveMax, MoveMax);
        }
    }
    public volatile Action<Dictionary<string, Edit>>? EditsOf;
    private readonly Dictionary<string, Edit> edits = new(StringComparer.Ordinal);
    private static bool SameBits(float a, float b) => BitConverter.SingleToInt32Bits(a) == BitConverter.SingleToInt32Bits(b);
    private static bool SameBits(Vector3 a, Vector3 b) => SameBits(a.X, b.X) && SameBits(a.Y, b.Y) && SameBits(a.Z, b.Z);
    private static LightShape ShapeNow(Entry e) => e.ShapeWritten ? LightShape.PointLight : e.Shape;
    public int NodesVisited { get; private set; }
    public long GameChanges { get; private set; }
    public volatile bool AllOffTest;
    public volatile bool SpecOffTest;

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

    public volatile bool AutoOn;
    public volatile int AutoCount = 3;
    public volatile int AutoBitsRaw = (int)ShadowBits;
    public volatile float AutoMaxRange = 30f;
    public volatile float AutoClearance = 1f;
    private const float PickMargin = 4f, KeepMargin = 6f;
    public int AutoChosen { get; private set; }
    public int AutoCandidates { get; private set; }
    public bool AutoLayoutKnown { get; private set; }
    private readonly HashSet<nint> layoutLights = new();
    private LightFlags AutoBits => (LightFlags)AutoBitsRaw & ShadowBits;
    /// <summary>The flags Lamp shadows adds for a kind.</summary>
    public static int BitsFor(int kind) => kind == 1 ? (int)LightFlags.CharacterShadows : (int)ShadowBits;

    private uint zone = uint.MaxValue;
    private long lastScan;
    public const float FadeSeconds = 0.75f;
    public volatile Func<string, bool, float>? DimOf;
    public const float DimSeconds = 2.5f;
    private long lastApply;

    /// <summary>Framework update.</summary>
    public void Update(bool inWorld, uint territory, bool listShown, bool zoneHasSettings, Vector3 camera, Vector3 player)
    {
        lock (sync)
        {
            if (!inWorld || territory != zone)
            {
                foreach (var e in all) LeaveShape(e);
                foreach (var e in forgotten.Values) LeaveShape(e);
                if (inWorld && shapeLeft.Count > 0)
                {
                    List<nint>? gone = null;
                    foreach (var kv in shapeLeft) if (kv.Value.LeftZone != territory) (gone ??= new List<nint>()).Add(kv.Key);
                    if (gone != null) foreach (var k in gone) { shapeLeft.Remove(k); switched.TryRemove(k, out _); }
                }
                byLight.Clear(); all.Clear(); forgotten.Clear();
                busy.Clear(); untilAll = 0;
                foreach (var k in heldGame.Keys) if (!shapeLeft.ContainsKey(k)) heldGame.TryRemove(k, out _);
                foreach (var k in movedNow.Keys) if (!shapeLeft.ContainsKey(k)) movedNow.TryRemove(k, out _);
                fixtures.Clear();
                putBack.Clear();
                NearList = Array.Empty<Entry>();
                FoundList = Array.Empty<Entry>();
                Total = 0;
                AutoChosen = AutoCandidates = 0;
                AutoLayoutKnown = false;
                layoutLights.Clear();
                zone = inWorld ? territory : uint.MaxValue;
                lastScan = 0; zoneSince = 0;
                if (!inWorld) return;
            }
            if (!RaysWant)
            if (!listShown && !zoneHasSettings && !AllOffTest && !SpecOffTest && !AutoOn && !AnyWritten()) return;
            var now = Environment.TickCount64;
            var stands = zoneSince != 0 && now - zoneSince > 30000 && Vector3.DistanceSquared(camera, walkedCam) < 1f && Vector3.DistanceSquared(player, walkedAt) < 1f;
            if (lastScan != 0 && now - lastScan < (listShown || AllOffTest || SpecOffTest ? 500 : stands ? 3000 : AutoOn ? 1000 : 2000)) return;
            lastScan = now; walkedCam = camera; walkedAt = player;
            if (zoneSince == 0) zoneSince = now;
            Scan(camera, player);
            busy.Clear(); untilAll = 0;
        }
    }

    private Vector3 walkedCam, walkedAt;
    private long zoneSince;
    /// <summary>What is saved for the lights has changed.</summary>
    public void ScanSoon() { lock (sync) lastScan = 0; }

    private bool AnyWritten()
    {
        foreach (var e in all)
            if (!float.IsNaN(e.Written) || e.SpecApplied || e.ShadowApplied || e.ShapeWritten || e.DarkApplied || e.ColorWritten || e.MoveWritten || e.MoveFlags != 0
                || !float.IsNaN(e.WrittenRange)) return true;
        return shapeLeft.Count > 0;
    }

    public static string ZoneKey(uint territory, string key) => territory.ToString(CultureInfo.InvariantCulture) + "|" + key;

    /// <summary>(plugin 1.20.1) The zone whose saved light edits (placed lights, the lamp bake's choices, the area lights) apply in.</summary>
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

    /// <summary>A town or the open world (TerritoryIntendedUse 0, 1).</summary>
    public static bool IsMainUse(uint use) => use == 0 || use == 1;

    /// <summary>How long the last scan took (ms), shown with the placed lights.</summary>
    public double LastScanMs { get; private set; }
    private readonly HashSet<nint> scanSeen = new();
    private readonly Stack<nint> scanStack = new();
    private readonly HashSet<string> scanKeys = new();
    private readonly List<Entry> chooseCands = new();

    private void Scan(Vector3 camera, Vector3 player)
    {
        var world = SceneWorld.Instance();
        if (world == null) return;
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        edits.Clear();
        EditsOf?.Invoke(edits);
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
                if (node->GetObjectType() == SceneObjectType.Light) Found((SceneLight*)node, camera, player, keys);
                if (node->ChildObject != null) stack.Push((nint)node->ChildObject);
                node = node->NextSiblingObject;
            } while (node != null && node != first);
            if (stop) break;
        }
        for (var i = all.Count - 1; i >= 0; i--)
        {
            var e = all[i];
            if (e.Missed <= 15) continue;
            byLight.Remove(e.Light);
            all.RemoveAt(i);
            if (e.ShapeWritten || e.ColorWritten || !float.IsNaN(e.WrittenRange) || HoldsFlags(e)) LeaveShape(e);
            else if (!float.IsNaN(e.Written) && forgotten.Count < 512) forgotten[e.Light] = e;
        }
        var near = new List<Entry>(NearList.Count + 8);
        var found = new List<Entry>(all.Count);
        var total = 0;
        foreach (var e in all)
        {
            if (e.Missed != 0) continue;
            total++;
            found.Add(e);
            if (e.Near) near.Add(e);
        }
        near.Sort((a, b) => b.Reach.CompareTo(a.Reach));
        NearList = near;
        FoundList = found;
        Total = total;
        ReadLayoutLights();
        ChooseLamps();
        LastScanMs = System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds;
    }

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
            var reach = e.Range + (e.Auto ? KeepMargin : PickMargin);
            var ok = on && n > 0 && bits != 0 && e.Missed == 0 && !e.Moving && e.Visible && !e.ShadowTest
                && !e.UserShadows && layoutLights.Contains(e.Light)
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

    public volatile Func<nint, bool>? IsOwn;

    private void Found(SceneLight* light, Vector3 camera, Vector3 player, HashSet<string> keys)
    {
        var r = light->RenderLight;
        if (r == null) return;
        if (IsOwn is { } own && own((nint)light)) return;
        Vector3 pos = ((SceneObject*)light)->Position;
        var vt = *(nint*)light;
        if (!byLight.TryGetValue((nint)light, out var e) || e.Render != (nint)r || e.VTable != vt || ShapeNow(e) != r->LightShape
            || (e.ShapeWritten && e.Missed > 1 && Vector3.DistanceSquared(e.Position, pos) > 1e-4f
                && !(e.MoveWritten && Vector3.DistanceSquared(e.GamePos, pos) <= 1e-4f)))
        {
            var before = e;
            if (e != null) { all.Remove(e); if (e.ShapeWritten) switched.TryRemove(e.Light, out _); }
            e = new Entry
            {
                Light = (nint)light, Render = (nint)r, VTable = vt, Shape = r->LightShape, Position = pos, GamePos = pos,
                GameIntensity = r->Intensity, GameColor = r->Color, GameRange = r->Range,
            };
            Entry? old = null;
            if (forgotten.Remove((nint)light, out var of)) old = of;
            if (shapeLeft.Remove((nint)light, out var ol)) old = ol;
            if (old != null && old.Render == (nint)r && old.VTable == vt && ShapeNow(old) == r->LightShape)
            {
                if (!float.IsNaN(old.Written) && BitConverter.SingleToInt32Bits(r->Intensity) == BitConverter.SingleToInt32Bits(old.Written))
                {
                    e.GameIntensity = old.GameIntensity;
                    e.Written = old.Written;
                }
                if (old.ColorWritten && SameBits(r->Color, old.WrittenColor))
                {
                    e.GameColor = old.GameColor; e.WrittenColor = old.WrittenColor; e.ColorWritten = true;
                }
                if (!float.IsNaN(old.WrittenRange) && SameBits(r->Range, old.WrittenRange))
                {
                    e.GameRange = old.GameRange; e.WrittenRange = old.WrittenRange;
                }
                if (old.ShadowApplied
                    && BitConverter.SingleToInt32Bits(r->ShadowPlaneNear) == BitConverter.SingleToInt32Bits(old.AppliedNear))
                {
                    e.ShadowApplied = true; e.OrigFlags = old.OrigFlags; e.OrigNear = old.OrigNear; e.OrigFar = old.OrigFar;
                    e.OrigCharRange = old.OrigCharRange; e.AppliedNear = old.AppliedNear; e.OwnFlags = old.OwnFlags;
                }
                if (old.DarkApplied && (r->LightFlags & ShadowBits) == 0) { e.DarkApplied = true; e.DarkFlags = old.DarkFlags; }
                if (old.MoveWritten && SameBits(pos, old.WrittenPos)) { e.GamePos = old.GamePos; e.WrittenPos = pos; e.MoveWritten = true; }
                if (old.MoveFlags != 0 && (r->LightFlags & ShadowBits) == 0) { e.MoveBack = 1; e.MoveFlags = old.MoveFlags; }
                if (old.SpecApplied && (r->LightFlags & LightFlags.SpecularHighlights) == 0)
                {
                    e.SpecApplied = true; e.OrigSpec = old.OrigSpec;
                }
                if (old.ShapeWritten && old.LeftZone == zone && (Vector3.DistanceSquared(old.Position, pos) <= 1e-4f
                    || (old.MoveWritten && Vector3.DistanceSquared(old.GamePos, pos) <= 1e-4f))) { e.Shape = old.Shape; MarkShape(e, true); }
                else if (old.ShapeWritten) switched.TryRemove(e.Light, out _);
            }
            else if (old != null && old.ShapeWritten) switched.TryRemove(e.Light, out _);
            if (!e.MoveWritten && (old ?? before) is { MoveWritten: true } o1 && o1.VTable == vt && SameBits(pos, o1.WrittenPos))
            {
                e.GamePos = o1.GamePos; e.WrittenPos = pos; e.MoveWritten = true;
            }
            if (e.MoveWritten) movedNow[e.Light] = (pos, e.GamePos); else movedNow.TryRemove(e.Light, out _);
            NoteWritten(e);
            byLight[(nint)light] = e;
            all.Add(e);
        }
        else
        {
            SeePutBack(e, pos);
            if (Vector3.DistanceSquared(e.Position, pos) > 1e-4f)
            {
                e.Moving = true;
                e.Position = pos;
                e.MoveWritten = false;
                movedNow.TryRemove(e.Light, out _);
            }
            if (!e.MoveWritten) e.GamePos = pos;
        }
        e.Missed = 0;
        e.Flags = r->LightFlags | e.MoveFlags;
        e.OwnFlags = e.ShadowApplied ? e.OrigFlags : e.Flags;
        if (e.ColorWritten && !SameBits(r->Color, e.WrittenColor)) e.ColorWritten = false;
        if (!e.ColorWritten) e.GameColor = r->Color;
        if (!float.IsNaN(e.WrittenRange) && !SameBits(r->Range, e.WrittenRange)) e.WrittenRange = float.NaN;
        if (float.IsNaN(e.WrittenRange)) e.GameRange = r->Range;
        e.Color = e.GameColor;
        e.Range = e.GameRange;
        e.Visible = ((SceneDrawObject*)light)->IsVisible;
        if (float.IsNaN(e.Written)) e.GameIntensity = r->Intensity;
        var at = e.GamePos;
        if (e.BaseKey.Length == 0 || e.KeyPos != at || e.KeyShape != e.Shape)
        {
            e.BaseKey = string.Format(CultureInfo.InvariantCulture, "{0}:{1:0.0},{2:0.0},{3:0.0}", (uint)e.Shape, at.X, at.Y, at.Z);
            e.KeyPos = at; e.KeyShape = e.Shape;
        }
        var key = e.BaseKey;
        if (!keys.Add(key))
        {
            var n = 2;
            while (!keys.Add(key + "#" + n.ToString(CultureInfo.InvariantCulture))) n++;
            key += "#" + n.ToString(CultureInfo.InvariantCulture);
        }
        e.Key = key;
        if (e.Moving || !edits.TryGetValue(key, out var ed)) ed = Edit.None;
        e.Strength = ed.Strength;
        e.AsPoint = e.Shape == LightShape.SpotLight && ed.AsPoint;
        e.HasTint = ed.HasTint;
        if (ed.HasTint) e.Tint = ed.Tint;
        e.RangeScale = Math.Clamp(ed.Range, RangeScaleMin, 1f);
        e.UserShadows = ed.Shadows;
        e.Move = ed.Move;
        e.MoveRefused = putBack.TryGetValue(key, out var pb) && pb.Times >= MostPutBack;
        e.Range = e.GameRange * e.RangeScale;
        var dimOf = DimOf;
        e.DimTarget = e.Moving || dimOf == null ? 1f : Math.Clamp(dimOf(key, ed.HasStrength), 0f, 1f);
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

    public volatile bool RaysWant;
    public void EachForRays(Action<nint, nint> see)
    {
        lock (sync)
        {
            foreach (var e in all)
            {
                if (e.Missed > 0 || e.Shape == LightShape.WorldLight) continue;
                if (!RtLamps.Held(e.Light, sizeof(SceneLight)) || *(nint*)e.Light != e.VTable) continue;
                if ((nint)((SceneLight*)e.Light)->RenderLight != e.Render || !RtLamps.Held(e.Render, sizeof(RenderLight))) continue;
                if (((RenderLight*)e.Render)->LightShape != ShapeNow(e)) continue;
                see(e.Light, e.Render);
            }
        }
    }

    private static bool Valid(Entry e)
    {
        var o = (SceneObject*)e.Light;
        if (*(nint*)e.Light != e.VTable) return false;
        if ((nint)((SceneLight*)e.Light)->RenderLight != e.Render) return false;
        if (((RenderLight*)e.Render)->LightShape != ShapeNow(e)) return false;
        Vector3 pos = o->Position;
        return Vector3.DistanceSquared(pos, e.Position) <= 1e-4f;
    }

    private readonly List<Entry> busy = new();
    private int untilAll;
    private (bool, bool, bool, LightFlags, float, bool, bool, bool) askedLast;
    private const int AllEach = 8;

    /// <summary>Every frame: the strengths, or the game's values back.</summary>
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
            var measure = (autoBits & LightFlags.ObjectShadows) != 0 && FixtureAuto;
            var now = System.Diagnostics.Stopwatch.GetTimestamp();
            var dt = lastApply == 0 ? 0f : (float)Math.Clamp((now - lastApply) / (double)System.Diagnostics.Stopwatch.Frequency, 0.0, 0.25);
            lastApply = now;
            var step = dt / FadeSeconds;
            var dimStep = dt / DimSeconds;
            var asked = (enabled, allOff, specOff, autoBits, clearance, measure, TrulyOff, FixtureClearSmall);
            var whole = !beforeScene && (--untilAll <= 0 || asked != askedLast);
            if (whole) { untilAll = AllEach; askedLast = asked; busy.Clear(); }
            var list = whole ? all : busy;
            for (var i = list.Count - 1; i >= 0; i--)
            {
                var e = list[i];
                if (!enabled || e.Moving) e.Dim = 1f;
                else if (e.Dim != e.DimTarget) e.Dim = e.Dim < e.DimTarget ? MathF.Min(e.DimTarget, e.Dim + dimStep) : MathF.Max(e.DimTarget, e.Dim - dimStep);
                var s = !enabled || e.Moving ? 1f : allOff ? 0f : e.Strength * e.Dim;
                var want = enabled && !e.Moving && autoBits != 0 && e.Auto;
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
                    if (e.Fade <= 0f) e.Fixture = FixtureKind.Unknown;
                }
                if (want) e.FadeBits = bits;
                var ready = want && !holding && e.Redraw == 0 && (e.Listed >= 2 || e.Fade > 0f);
                if (!enabled || e.Moving) e.Fade = 0f;
                else if (ready) e.Fade = MathF.Min(1f, e.Fade + step);
                else if (!want) e.Fade = MathF.Max(0f, e.Fade - step);
                if (!want && e.Fade <= 0f) e.Listed = 0;
                var shadow = !enabled || e.Moving ? 0 : e.ShadowTest ? ShadowBits : e.Redraw > 0 ? 0 : e.UserShadows ? ShadowBits
                    : ready || holding ? bits : e.Fade > 0f ? e.FadeBits : 0;
                if (e.Redraw > 0 && !beforeScene) e.Redraw--;
                var spec = specOff && !e.Moving;
                var dark = enabled && TrulyOff && !e.Moving && s <= 0f;
                if (dark) shadow = 0;
                var asPoint = enabled && !e.Moving && e.AsPoint && e.Shape == LightShape.SpotLight;
                var tintOn = enabled && !e.Moving && e.HasTint;
                var rangeOn = enabled && !e.Moving && e.RangeScale < 1f;
                var moveOn = enabled && !e.Moving && !e.MoveRefused && e.Move != Vector3.Zero;
                var rests = s == 1f && float.IsNaN(e.Written) && shadow == 0 && !e.ShadowApplied && !spec && !e.SpecApplied && !e.DarkApplied
                    && !asPoint && !e.ShapeWritten && !tintOn && !e.ColorWritten && !rangeOn && float.IsNaN(e.WrittenRange)
                    && !moveOn && !e.MoveWritten && e.MoveBack == 0;
                if (whole && (!rests || e.Auto || e.Fade > 0f || e.Dim != e.DimTarget)) busy.Add(e);
                if (rests) continue;
                if (e.Missed > 0) continue;
                if (e.MoveWritten && *(nint*)e.Light == e.VTable) SeePutBack(e, ((SceneObject*)e.Light)->Position);
                if (!Valid(e))
                {
                    ShapeBackIfSame(e);
                    heldGame.TryRemove(e.Light, out _);
                    byLight.Remove(e.Light);
                    if (whole) { all.RemoveAt(i); busy.RemoveAt(busy.Count - 1); }
                    else { all.Remove(e); busy.RemoveAt(i); }
                    continue;
                }
                var r = (RenderLight*)e.Render;
                GiveFlagsBack(e, r);
                if (!beforeScene)
                {
                    if (e.MoveBack > 0) e.MoveBack--;
                    if (ApplyMove(e, moveOn)) e.MoveBack = 2;
                }
                if (asPoint != e.ShapeWritten)
                {
                    r->LightShape = asPoint ? LightShape.PointLight : e.Shape;
                    MarkShape(e, asPoint);
                    if (!beforeScene && e.ShadowApplied && shadow != 0) { e.Redraw = 1; shadow = 0; }
                }
                if (!beforeScene && shadow != 0 && e.ShadowApplied && (shadow & LightFlags.ObjectShadows) != 0
                    && ((r->LightFlags & LightFlags.ObjectShadows) == 0
                        || MathF.Abs(NearFor(e, shadow, minNear) - e.AppliedNear) > 1e-4f
                        || MathF.Abs(FarFor(e) - r->ShadowPlaneFar) > 1e-4f))
                {
                    e.Redraw = 1;
                    shadow = 0;
                }
                if (!dark) ApplyDark(e, r, false);
                ApplyShadows(e, r, shadow, minNear);
                if (dark) ApplyDark(e, r, true);
                ApplySpecTest(e, r, spec);
                ApplyColorRange(e, r, tintOn, rangeOn);
                if (e.MoveBack > 0) { e.MoveFlags = r->LightFlags & ShadowBits; r->LightFlags &= ~ShadowBits; }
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
                    NoteWritten(e);
                    continue;
                }
                var v = e.GameIntensity * Math.Clamp(s, 0f, 4f);
                if (BitConverter.SingleToInt32Bits(cur) != BitConverter.SingleToInt32Bits(v)) r->Intensity = v;
                e.Written = v;
                NoteWritten(e);
            }
        }
        finally { Monitor.Exit(sync); }
    }

    private void TryDecide(Entry e)
    {
        for (var i = 0; i < probeCount; i++)
        {
            var p = probes[i];
            if (Vector3.DistanceSquared(p.Position, e.Position) > 0.0025f) continue;
            if (MathF.Abs(p.Near - MathF.Max(e.AppliedNear, 0.1f)) > 0.02f) continue;
            if (p.Age + 2f > e.MeasureFrames) continue;
            if (p.Dirs > 0 && p.Frac < FixtureMinHits)
            {
                if (p.Age < 1f) e.EmptyProbes++;
                continue;
            }
            var kind = FixtureKind.Open;
            var near = 0f;
            var size = 0f;
            var share = 0f;
            if (p.Dirs > 0 && p.FracSmall >= FixtureSmallShare && p.M95 > 0f)
            {
                kind = FixtureKind.Small; size = p.M95; share = p.FracSmall;
                near = Math.Clamp(p.M95 * 1.1f + 0.02f, 0.1f, FixtureMaxNear);
            }
            else if (p.Dirs > 0 && p.FracNear >= FixtureBigShare && p.S50 > FixtureSmall && p.S25 > 0f && p.S95 <= FixtureSpread * p.S25)
            {
                kind = FixtureKind.Big; size = p.S95; share = p.FracNear;
            }
            e.Fixture = kind; e.FixtureNear = near; e.FixtureSize = size; e.FixtureShare = share; e.FixtureProbe = p;
            fixtures[e.Key] = new FixtureInfo(kind, near, size, share, p);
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

    /// <summary>Lamps whose shadows are being switched on or off, for the add-on.</summary>
    public int FadeList(Span<Vector4> dst)
    {
        lock (sync)
        {
            var n = 0;
            foreach (var e in busy)
            {
                if (n >= dst.Length) break;
                if (e.Missed > 0 || e.ShadowTest || e.UserShadows || e.Moving) continue;
                var listed = (e.Auto && AutoOn) || e.Fade > 0f;
                if (!listed || e.Fade >= 0.999f) continue;
                dst[n++] = new Vector4(e.Position, e.Fade);
                if (e.Listed < 1000) e.Listed++;
            }
            return n;
        }
    }

    private readonly Dictionary<string, (int Times, long At)> putBack = new(StringComparer.Ordinal);
    private const int MostPutBack = 5;
    private void SeePutBack(Entry e, Vector3 pos)
    {
        if (!e.MoveWritten || SameBits(pos, e.WrittenPos) || Vector3.DistanceSquared(pos, e.GamePos) > 1e-4f) return;
        e.Position = pos;
        PutBackOnce(e);
    }
    private void PutBackOnce(Entry e)
    {
        e.MoveWritten = false;
        movedNow.TryRemove(e.Light, out _);
        var now = Environment.TickCount64;
        var had = putBack.GetValueOrDefault(e.Key);
        var n = now - had.At < 10000 ? had.Times + 1 : 1;
        putBack[e.Key] = (n, now);
        if (n >= MostPutBack) e.MoveRefused = true;
    }
    private bool ApplyMove(Entry e, bool on)
    {
        if (!on && !e.MoveWritten) return false;
        var to = on ? e.GamePos + Vector3.Clamp(e.Move, new Vector3(-MoveMax), new Vector3(MoveMax)) : e.GamePos;
        if (on && e.MoveWritten && SameBits(to, e.WrittenPos)) return false;
        ((SceneObject*)e.Light)->Position = to;
        ((SceneLight*)e.Light)->UpdateRender();
        ((SceneLight*)e.Light)->UpdateCulling();
        e.Position = e.WrittenPos = to;
        e.MoveWritten = on;
        if (on) movedNow[e.Light] = (to, e.GamePos); else movedNow.TryRemove(e.Light, out _);
        return true;
    }
    private static void GiveFlagsBack(Entry e, RenderLight* r)
    {
        if (e.MoveFlags != 0) r->LightFlags |= e.MoveFlags;
        e.MoveFlags = 0;
    }
    /// <summary>Before the plugin unloads, on the game's thread.</summary>
    public bool MovesBack(bool dark)
    {
        var some = false;
        lock (sync)
            foreach (var e in all)
            {
                if (!e.MoveWritten || e.Missed > 0) continue;
                if (*(nint*)e.Light == e.VTable) SeePutBack(e, ((SceneObject*)e.Light)->Position);
                if (!e.MoveWritten || !Valid(e)) continue;
                var r = (RenderLight*)e.Render;
                GiveFlagsBack(e, r);
                ApplyMove(e, false);
                if (!dark || (r->LightFlags & ShadowBits) == 0) continue;
                e.MoveFlags = r->LightFlags & ShadowBits; r->LightFlags &= ~ShadowBits;
                some = true;
            }
        return some;
    }
    public void MoveFlagsBack()
    {
        lock (sync)
            foreach (var e in all)
                if (e.MoveFlags != 0 && e.Missed == 0 && Valid(e)) GiveFlagsBack(e, (RenderLight*)e.Render);
    }

    /// <summary>Plugin unloading.</summary>
    public void RestoreAll()
    {
        lock (sync)
        {
            foreach (var e in all)
            {
                if ((float.IsNaN(e.Written) && !e.ShadowApplied && !e.SpecApplied && !e.DarkApplied && !e.ShapeWritten
                     && !e.ColorWritten && float.IsNaN(e.WrittenRange) && e.MoveFlags == 0) || e.Missed > 0) continue;
                if (e.MoveWritten && *(nint*)e.Light == e.VTable) SeePutBack(e, ((SceneObject*)e.Light)->Position);
                if (!Valid(e)) { ShapeBackIfSame(e); continue; }
                GiveFlagsBack(e, (RenderLight*)e.Render);
                var r = (RenderLight*)e.Render;
                if (e.ShapeWritten) { r->LightShape = e.Shape; MarkShape(e, false); }
                ApplyShadows(e, r, 0, 0f);
                ApplyDark(e, r, false);
                ApplySpecTest(e, r, false);
                ApplyColorRange(e, r, false, false);
                if (float.IsNaN(e.Written)) continue;
                if (BitConverter.SingleToInt32Bits(r->Intensity) == BitConverter.SingleToInt32Bits(e.Written)) r->Intensity = e.GameIntensity;
                e.Written = float.NaN;
            }
            heldGame.Clear(); movedNow.Clear();
            byLight.Clear(); all.Clear(); busy.Clear(); untilAll = 0; forgotten.Clear(); shapeLeft.Clear(); switched.Clear();
            NearList = Array.Empty<Entry>();
            FoundList = Array.Empty<Entry>();
        }
    }

    private static void ApplyColorRange(Entry e, RenderLight* r, bool tintOn, bool rangeOn)
    {
        var cur = r->Color;
        if (e.ColorWritten && !SameBits(cur, e.WrittenColor)) { e.ColorWritten = false; e.GameColor = cur; }
        if (!e.ColorWritten) e.GameColor = cur;
        if (tintOn)
        {
            var m = MathF.Max(MathF.Max(e.GameColor.X, e.GameColor.Y), e.GameColor.Z);
            var t = Vector3.Clamp(e.Tint, Vector3.Zero, Vector3.One);
            var tm = MathF.Max(MathF.Max(t.X, t.Y), t.Z);
            var v = tm > 1e-4f && m > 0f ? t / tm * m : e.GameColor;
            if (!SameBits(cur, v)) r->Color = v;
            e.WrittenColor = v;
            e.ColorWritten = true;
        }
        else if (e.ColorWritten)
        {
            r->Color = e.GameColor;
            e.ColorWritten = false;
        }
        var cr = r->Range;
        if (!float.IsNaN(e.WrittenRange) && !SameBits(cr, e.WrittenRange)) e.WrittenRange = float.NaN;
        if (float.IsNaN(e.WrittenRange)) e.GameRange = cr;
        if (rangeOn)
        {
            var v = e.GameRange * Math.Clamp(e.RangeScale, RangeScaleMin, 1f);
            if (!SameBits(cr, v)) r->Range = v;
            e.WrittenRange = v;
        }
        else if (!float.IsNaN(e.WrittenRange))
        {
            r->Range = e.GameRange;
            e.WrittenRange = float.NaN;
        }
    }

    private static bool Placeholder(Entry e) => (e.OrigFlags & ShadowBits) == 0 || !(e.OrigNear > 0f && e.OrigFar > e.OrigNear + 0.5f);
    private static float FarFor(Entry e) => Placeholder(e) ? MathF.Max(e.Range, 1f) : e.OrigFar;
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
