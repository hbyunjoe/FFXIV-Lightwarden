using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Numerics;
using FFXIVClientStructs.FFXIV.Client.Graphics.Render;
using InteropGenerator.Runtime;
using RenderLight = FFXIVClientStructs.FFXIV.Client.Graphics.Render.Light;
using SceneLight = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.Light;
using SceneObject = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.Object;
using SceneObjectType = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.ObjectType;
using SceneWorld = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.World;
using Transform = FFXIVClientStructs.FFXIV.Client.Graphics.Transform;

namespace Lightwarden;

/// <summary>One of your own lights, saved per zone (Configuration.OwnLights).</summary>
public sealed class OwnLightSetting
{
    public float X, Y, Z;
    public bool Spot;
    public float Turn, Tilt;
    public float Cone = 45f;
    public float R = 1f, G = 0.82f, B = 0.62f;
    public float Brightness = 6f;
    public float Range = 8f;
    public int Fading = 1;
    public float Core = 1f, Edge = 0.5f;
    public bool Shadows;
    public bool Off;

    public OwnLightSetting Copy() => (OwnLightSetting)MemberwiseClone();
    /// <summary>A copy with every number usable.</summary>
    public OwnLightSetting Clean()
    {
        static float F(float v, float or) => float.IsFinite(v) ? (v == 0f ? 0f : v) : or;
        var c = Copy();
        c.X = F(X, 0f); c.Y = F(Y, 0f); c.Z = F(Z, 0f);
        c.Turn = Math.Clamp(F(Turn, 0f), -180f, 180f); c.Tilt = Math.Clamp(F(Tilt, 0f), -90f, 90f);
        c.Cone = Math.Clamp(F(Cone, 45f), 5f, 160f);
        c.R = Math.Clamp(F(R, 1f), 0f, 1f); c.G = Math.Clamp(F(G, 1f), 0f, 1f); c.B = Math.Clamp(F(B, 1f), 0f, 1f);
        c.Brightness = Math.Clamp(F(Brightness, 6f), 0f, BrightMax);
        c.Range = Math.Clamp(F(Range, 8f), RangeMin, RangeMax);
        c.Fading = Math.Clamp(Fading, 0, 2); c.Core = Math.Clamp(F(Core, 1f), CoreMin, CoreMax); c.Edge = Math.Clamp(F(Edge, 0.5f), EdgeMin, EdgeMax);
        return c;
    }
    /// <summary>The game's number for Core.</summary>
    public float FadingFactor => MathF.Pow(Math.Clamp(Core, CoreMin, CoreMax), -(Math.Clamp(Fading, 0, 2) + 1));
    public bool SameAs(OwnLightSetting o) => X == o.X && Y == o.Y && Z == o.Z && Spot == o.Spot && Turn == o.Turn && Tilt == o.Tilt
        && Cone == o.Cone && R == o.R && G == o.G && B == o.B && Brightness == o.Brightness && Range == o.Range
        && Shadows == o.Shadows && Off == o.Off && Fading == o.Fading && Core == o.Core && Edge == o.Edge;
    public const float RangeMin = 0.5f, RangeMax = 60f, BrightMax = 60f, CoreMin = 0.1f, CoreMax = 20f, EdgeMin = 0.5f, EdgeMax = 90f;
}

internal sealed unsafe class OwnLights
{
    private sealed class Live
    {
        public nint Light, VTable, Render;
        public OwnLightSetting Applied = new();
        public float WrittenRange;
        public int ShadowsBack;
        public bool Mate;
    }

    private readonly Dictionary<string, Live> live = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<nint, byte> ptrs = new();
    private readonly Stack<nint> walk = new();
    private readonly HashSet<nint> walked = new();
    private readonly HashSet<nint> want = new(), found = new();
    private readonly Dictionary<string, int> retryAt = new(StringComparer.Ordinal);
    internal const string MateKey = "companion";
    public bool HasMate => live.ContainsKey(MateKey);
    public nint MateLight => live.TryGetValue(MateKey, out var l) ? l.Light : 0;
    private uint liveZone = uint.MaxValue;
    private int steady, frame;
    private const int SteadyFrames = 60;
    private const int MaxNodes = 400000;

    /// <summary>One of ours (SceneLights leaves it alone).</summary>
    public bool IsOwn(nint light) => ptrs.ContainsKey(light);
    public int Made => live.Count;
    public void EachForRays(Action<nint, nint> see)
    {
        foreach (var l in live.Values)
            if (RtLamps.Held(l.Light, sizeof(SceneLight)) && *(nint*)l.Light == l.VTable && (nint)((SceneLight*)l.Light)->RenderLight == l.Render
                && RtLamps.Held(l.Render, sizeof(RenderLight))) see(l.Light, l.Render);
    }
    public string Status { get; private set; } = "";
    public bool Broken { get; private set; }
    /// <summary>The game's function for making a light was found and is the one checked (CreateBytes).</summary>
    public static bool Available => createOk ??= CreateMatches();
    private static bool? createOk;

    private const string CreateBytes =
        "48 89 5C 24 08 57 48 83 EC 20 49 8B D8 8B F9 4D 85 C0 75 2E 48 8B 05 ?? ?? ?? ?? 44 8D 43 10 BA B0 00 00 00 "
        + "48 8B 48 30 48 8B 01 FF 50 10 48 85 C0 74 0D 48 8B C8 E8 ?? ?? ?? ?? 48 8B D8 EB 02 33 DB 48 8B CB E8 ?? ?? "
        + "?? ?? 48 8B 0D ?? ?? ?? ?? 48 8B D3 E8 ?? ?? ?? ?? 48 8B CB E8 ?? ?? ?? ?? 48 8B 83 90 00 00 00 40 0F B6 CF "
        + "89 48 1C 48 8B CB 48 8B 83 90 00 00 00 0F 10 05 ?? ?? ?? ?? 0F 11 40 28 48 8B 83 90 00 00 00 C7 80 84 00 00 "
        + "00 00 00 F0 41 48 8B 03 FF 50 20 48 8B 03 48 8B CB FF 50 30 48 8B C3 48 8B 5C 24 30 48 83 C4 20 5F C3";

    private static bool CreateMatches()
    {
        try
        {
            var a = (byte*)SceneLight.Addresses.Create.Value;
            if (a == null) return false;
            var p = CreateBytes.Split(' ');
            for (var i = 0; i < p.Length; i++)
                if (p[i] != "??" && a[i] != Convert.ToByte(p[i], 16)) return false;
            return true;
        }
        catch (Exception e)
        {
            Plugin.Log.Warning($"Lightwarden: couldn't check the game's function for making a light ({e.Message}).");
            return false;
        }
    }

    /// <summary>The framework update.</summary>
    public void Frame(bool want, bool leaving, uint zone, IReadOnlyDictionary<string, OwnLightSetting> mine)
    {
        if (Broken) return;
        try
        {
            frame++;
            if (leaving || !want || zone != liveZone)
            {
                if (live.Count > 0) LetAllGo(leaving ? "a loading screen" : !want ? "off" : "another zone");
                liveZone = zone;
                steady = 0;
                retryAt.Clear();
                if (leaving || !want) return;
            }
            if (steady < SteadyFrames) { steady++; return; }
            if (mine.Count == 0 && live.Count == 0) { Status = ""; return; }
            if (!Available) { Status = "The game's function for making a light didn't match (a game patch?): none made."; return; }
            List<string>? drop = null;
            foreach (var (k, l) in live)
                if (!mine.TryGetValue(k, out var s) || s.Off || s.Spot != l.Applied.Spot) (drop ??= new List<string>()).Add(k);
            if (drop != null) foreach (var k in drop) { LetGo(live[k], InScene(live[k].Light)); live.Remove(k); }
            List<string>? gone = null;
            foreach (var (k, raw) in mine)
            {
                if (raw.Off) continue;
                var s = raw.Clean();
                if (!live.TryGetValue(k, out var l))
                {
                    if (retryAt.TryGetValue(k, out var at) && frame < at) continue;
                    l = Make(s, k == MateKey);
                    if (l == null) { retryAt[k] = frame + 600; continue; }
                    retryAt.Remove(k);
                    live[k] = l;
                    continue;
                }
                if (!StillOurs(l))
                {
                    (gone ??= new List<string>()).Add(k);
                    continue;
                }
                if (l.ShadowsBack > 0 && --l.ShadowsBack == 0) WriteFlags(l, s, true);
                if (!s.SameAs(l.Applied)) Write(l, s, false);
            }
            if (gone != null)
                foreach (var k in gone)
                {
                    ptrs.TryRemove(live[k].Light, out _);
                    live.Remove(k);
                    retryAt[k] = frame + SteadyFrames;
                    Plugin.Log.Debug("Lightwarden: a light of yours was taken away by the game: made again in a second.");
                }
            var yours = live.Count - (HasMate ? 1 : 0);
            Status = yours == 0 ? "" : $"{yours} of yours made here.";
        }
        catch (Exception e)
        {
            Broken = true;
            Plugin.Log.Error(e, "Lightwarden: your own lights stopped");
            try { if (live.Count > 0) LetAllGo("an error"); }
            catch (Exception e2)
            {
                Plugin.Log.Error(e2, "Lightwarden: your own lights couldn't all be let go");
                live.Clear();
                ptrs.Clear();
            }
            Status = "Stopped after an error (see the Dalamud log) until Lightwarden reloads.";
        }
    }

    /// <summary>Every one let go (the unload; Lightwarden off).</summary>
    public void LetAllGo(string why)
    {
        want.Clear();
        foreach (var l in live.Values) want.Add(l.Light);
        FindInScene();
        foreach (var l in live.Values) LetGo(l, found.Contains(l.Light));
        live.Clear();
        retryAt.Clear();
        ptrs.Clear();
        Status = "";
        Plugin.Log.Debug($"Lightwarden: your own lights let go ({why}).");
    }

    private Live? Make(OwnLightSetting s, bool mate = false)
    {
        var light = SceneLight.Create(s.Spot ? LightShape.SpotLight : LightShape.PointLight, default(CStringPointer), null);
        if (light == null) { Status = "The game made no light."; return null; }
        if (light->RenderLight == null)
        {
            light->CleanupRender();
            light->Dtor(1);
            Status = "The game made a light without its render part: given back.";
            return null;
        }
        var l = new Live { Light = (nint)light, VTable = *(nint*)light, Render = (nint)light->RenderLight, Mate = mate };
        ptrs[l.Light] = 1;
        Write(l, s, true);
        return l;
    }

    private static Quaternion AimOf(OwnLightSetting s)
        => s.Spot ? Quaternion.CreateFromYawPitchRoll(s.Turn * (MathF.PI / 180f), s.Tilt * (MathF.PI / 180f), 0f)
                  : Quaternion.Identity;

    private static Vector3 ColourOf(OwnLightSetting s)
    {
        var c = Vector3.Clamp(new Vector3(s.R, s.G, s.B), Vector3.Zero, Vector3.One);
        var m = MathF.Max(MathF.Max(c.X, c.Y), c.Z);
        c = m > 1e-4f ? c / m : Vector3.One;
        return c * Math.Clamp(s.Brightness, 0f, OwnLightSetting.BrightMax);
    }

    private static void Write(Live l, OwnLightSetting s, bool first)
    {
        var o = (SceneObject*)l.Light;
        var r = (RenderLight*)l.Render;
        var range = Math.Clamp(s.Range, OwnLightSetting.RangeMin, OwnLightSetting.RangeMax);
        var moved = first || s.X != l.Applied.X || s.Y != l.Applied.Y || s.Z != l.Applied.Z || s.Range != l.Applied.Range
            || s.Turn != l.Applied.Turn || s.Tilt != l.Applied.Tilt || s.Cone != l.Applied.Cone || s.Edge != l.Applied.Edge;
        o->Position = new Vector3(s.X, s.Y, s.Z);
        o->Rotation = AimOf(s);
        o->Scale = Vector3.One;
        r->Transform = (Transform*)&o->Position;
        r->LightShape = s.Spot ? LightShape.SpotLight : LightShape.PointLight;
        r->Color = ColourOf(s);
        r->Intensity = 1f;
        r->FalloffType = s.Fading <= 0 ? LightFalloffType.Linear : s.Fading >= 2 ? LightFalloffType.Cubic : LightFalloffType.Quadratic;
        r->FalloffFactor = s.FadingFactor;
        r->SpotLightAngleDegrees = Math.Clamp(s.Cone, 5f, 160f);
        r->AngularFalloffDegrees = Math.Clamp(s.Edge, OwnLightSetting.EdgeMin, OwnLightSetting.EdgeMax);
        r->FlatLightSkewAngleDegrees = Vector2.Zero;
        r->Range = range;
        l.WrittenRange = range;
        r->CharacterShadowRange = range;
        r->ShadowPlaneNear = 0.1f;
        r->ShadowPlaneFar = range;
        var redraw = s.Shadows && moved && !first && l.Applied.Shadows && !l.Mate;
        WriteFlags(l, s, !redraw);
        l.ShadowsBack = redraw ? 2 : 0;
        ((SceneLight*)l.Light)->UpdateRender();
        ((SceneLight*)l.Light)->UpdateCulling();
        ((SceneLight*)l.Light)->UpdateMaterials();
        l.Applied = s.Copy();
    }

    private static void WriteFlags(Live l, OwnLightSetting s, bool shadows)
    {
        var r = (RenderLight*)l.Render;
        var f = LightFlags.SpecularHighlights;
        if (s.Shadows && shadows) f |= l.Mate ? LightFlags.CharacterShadows : LightFlags.CharacterShadows | LightFlags.ObjectShadows;
        r->LightFlags = f;
    }

    private static bool StillOurs(Live l)
    {
        if (*(nint*)l.Light != l.VTable || (nint)((SceneLight*)l.Light)->RenderLight != l.Render) return false;
        var p = ((SceneObject*)l.Light)->Position;
        return Same(p.X, l.Applied.X) && Same(p.Y, l.Applied.Y) && Same(p.Z, l.Applied.Z)
            && Same(((RenderLight*)l.Render)->Range, l.WrittenRange);
    }

    private static bool Same(float a, float b) => BitConverter.SingleToInt32Bits(a) == BitConverter.SingleToInt32Bits(b);

    private void LetGo(Live l, bool inScene)
    {
        ptrs.TryRemove(l.Light, out _);
        if (!inScene || !StillOurs(l))
        {
            Plugin.Log.Debug("Lightwarden: a light of yours was no longer in the scene: left alone.");
            return;
        }
        var light = (SceneLight*)l.Light;
        light->CleanupRender();
        light->Dtor(1);
    }

    private bool InScene(nint target)
    {
        want.Clear();
        want.Add(target);
        FindInScene();
        return found.Contains(target);
    }

    private void FindInScene()
    {
        found.Clear();
        var world = SceneWorld.Instance();
        if (world == null || want.Count == 0) return;
        var root = (SceneObject*)world;
        walk.Clear();
        walked.Clear();
        var n = 0;
        if (root->ChildObject != null) walk.Push((nint)root->ChildObject);
        while (walk.Count > 0)
        {
            var first = (SceneObject*)walk.Pop();
            var node = first;
            do
            {
                if (++n > MaxNodes) return;
                if (!walked.Add((nint)node)) break;
                if (want.Contains((nint)node) && node->GetObjectType() == SceneObjectType.Light && found.Add((nint)node)
                    && found.Count == want.Count) return;
                if (node->ChildObject != null) walk.Push((nint)node->ChildObject);
                node = node->NextSiblingObject;
            } while (node != null && node != first);
        }
    }
}
