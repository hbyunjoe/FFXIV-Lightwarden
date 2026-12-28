using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO.MemoryMappedFiles;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Threading;
using FFXIVClientStructs.FFXIV.Client.Graphics.Render;
using RenderLight = FFXIVClientStructs.FFXIV.Client.Graphics.Render.Light;
using SceneLight = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.Light;
using SceneDrawObject = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.DrawObject;
using SceneObject = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.Object;

namespace Lightwarden;

internal sealed unsafe class RtLamps : IDisposable
{
    private const string MappingName = @"Local\Lightwarden.RTLamps.v1";
    internal const uint Magic = 0x314C524Cu, Version = 1u;
    internal const int Most = 2048, HeadSize = 64, RecSize = 112;
    internal const long Size = HeadSize + 2L * Most * RecSize;
    internal const uint KindShine = 1u << 8, KindBox = 1u << 9, KindScenery = 1u << 10, KindPeople = 1u << 11,
        KindExact = 1u << 12;

    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    internal struct Rec
    {
        public Vector3 Pos; public float Range;
        public Vector3 Col; public float InvFactor;
        public Quaternion Rot;
        public Vector3 Lo; public float SizeX;
        public Vector3 Hi; public float SizeY;
        public Vector3 Dir; public float Soft;
        public uint Kind; public float ConeIn, ConeOut; public uint Key;
    }

    /// <summary>What the rule needs of a light, as the game has it.</summary>
    internal struct Src
    {
        public uint Shape, Flags, Falloff;
        public Vector3 Pos, Scale, Color, Lo, Hi;
        public Quaternion Rot;
        public Vector2 Skew;
        public float Intensity, Factor, Spot, Edge, Range, Near, Fade, FadeLength;
    }

    private const float Rad = MathF.PI / 180f;

    /// <summary>How much of a lamp the game shows from here (0..1).</summary>
    internal static float Shown(float size, float d, float tan, float fade, float fadeLength)
    {
        if (!(d > 0f) || !(tan > 0f)) return 1f;
        if (fade > 0f)
        {
            var t = Math.Clamp((d - fade * 0.41421356f / tan) / MathF.Max(fadeLength, 1e-3f), 0f, 1f);
            return 1f - t * t;
        }
        var q = size / (d * tan);
        if (q >= 0.15f) return 1f;
        var u = 1f - Math.Clamp((q - 0.05f) / 0.1f, 0f, 1f);
        return 1f - u * u;
    }

    /// <summary>A light as a record.</summary>
    internal static bool Make(in Src s, Vector3 cam, float tan, out Rec r, Vector4 way = default)
    {
        r = default;
        if (s.Shape is < 2 or > 5 || !(s.Range > 0.01f) || !(s.Range < 1e6f)) return false;
        if (s.Shape == 4 && (s.Flags & 0x10u) != 0) return false;
        var sum = s.Pos.X + s.Pos.Y + s.Pos.Z + s.Color.X + s.Color.Y + s.Color.Z + s.Intensity + s.Rot.X + s.Rot.Y + s.Rot.Z + s.Rot.W
                  + s.Factor + s.Spot + s.Edge + s.Scale.X + s.Scale.Y + s.Lo.X + s.Lo.Y + s.Lo.Z + s.Hi.X + s.Hi.Y + s.Hi.Z;
        if (!float.IsFinite(sum)) return false;
        var rl = s.Rot.Length();
        if (!(rl > 0.5f && rl < 2f)) return false;
        var half = 0.5f * (s.Hi - s.Lo).Length();
        var size = MathF.Min(s.Range, half);
        var dist = Vector3.Distance(cam, s.Pos);
        var byDistance = Shown(size, dist, tan, s.Fade, s.FadeLength);
        var seen = byDistance;
        if (way.W > 0f && way.W < 1f)
        {
            if (!(s.Intensity * Shown(size, dist * way.W, tan, s.Fade, s.FadeLength) > 0.01f)) return false;
            var depth = Vector3.Dot(s.Pos - cam, new Vector3(way.X, way.Y, way.Z));
            seen = MathF.Max(Shown(size, MathF.Max(depth, dist * way.W), tan, s.Fade, s.FadeLength), byDistance);
        }
        var shown = s.Intensity * seen;
        if (!(shown > 0.01f))
        {
            if (!(way.W > 0f)) return false;
            shown = 0.01f;
        }
        var col = Vector3.Max(s.Color, Vector3.Zero) * shown;
        if (!(MathF.Max(MathF.Max(col.X, col.Y), col.Z) > 1e-5f)) return false;
        r.Pos = s.Pos; r.Range = s.Range;
        r.Col = col; r.InvFactor = 1f / MathF.Max(s.Factor, 1e-4f);
        r.Rot = Quaternion.Normalize(s.Rot);
        r.Lo = s.Lo; r.Hi = s.Hi;
        r.Kind = s.Shape | (Math.Min(s.Falloff, 2u) << 4) | ((s.Flags & 1u) != 0 ? KindShine : 0u) | ((s.Flags & 8u) != 0 ? KindScenery : 0u)
                 | ((s.Flags & 4u) != 0 ? KindPeople : 0u);
        r.Soft = float.IsFinite(s.Near) ? Math.Clamp(s.Near, 0f, 10f) : 0f;
        var far = s.Range;
        switch (s.Shape)
        {
            case 3:
                r.ConeIn = MathF.Cos(s.Spot * 0.5f * Rad);
                r.ConeOut = MathF.Cos(MathF.Min((s.Spot + s.Edge) * 0.5f, 87.5f) * Rad);
                break;
            case 4:
            {
                var a = MathF.Max(s.Edge / 50f, 1e-4f);
                r.SizeX = MathF.Abs(s.Scale.X) + 2f * a; r.SizeY = MathF.Abs(s.Scale.Y) + 2f * a;
                r.Soft = a;
                r.ConeIn = new Vector2(s.Scale.X, s.Scale.Y).Length() / a;
                var facing = Vector3.Transform(Vector3.UnitZ, Quaternion.CreateFromAxisAngle(Vector3.UnitX, s.Skew.X));
                facing = Vector3.Transform(facing, Quaternion.CreateFromAxisAngle(Vector3.UnitY, s.Skew.Y));
                r.Dir = Vector3.Normalize(Vector3.Transform(facing, r.Rot));
                break;
            }
            case 5:
                r.SizeX = MathF.Max(MathF.Abs(s.Scale.X), 1e-3f);
                far += 0.5f * r.SizeX;
                break;
        }
        if (s.Shape != 4 && (MathF.Min(MathF.Min(-s.Lo.X, -s.Lo.Y), -s.Lo.Z) < far || MathF.Min(MathF.Min(s.Hi.X, s.Hi.Y), s.Hi.Z) < far))
            r.Kind |= KindBox;
        if (way.W > 0f) r.Kind |= (1u + (uint)MathF.Round(65534f * Math.Clamp(byDistance / MathF.Max(seen, 1e-6f), 0f, 1f))) << 16;
        return true;
    }

    private MemoryMappedFile? file;
    private MemoryMappedViewAccessor? view;
    private byte* ptr;
    private bool failed;
    private long offSince;
    private int sent, seen;
    private double ms = -1;

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStretch
    {
        public nint BaseAddress, AllocationBase;
        public uint AllocationProtect;
        public ushort PartitionId;
        public nint RegionSize;
        public uint State, Protect, Type;
    }
    [DllImport("kernel32.dll")]
    private static extern nint VirtualQuery(nint address, out MemoryStretch info, nint length);
    private static readonly (nint From, nint To)[] held = new (nint, nint)[64];
    private static int heldN;
    internal static bool Held(nint p, int bytes)
    {
        if (p < 0x10000) return false;
        for (var i = 0; i < heldN; i++) if (p >= held[i].From && p + bytes <= held[i].To) return true;
        if (VirtualQuery(p, out var m, sizeof(MemoryStretch)) == 0) return false;
        const uint committed = 0x1000, guard = 0x100, none = 0x01;
        if (m.State != committed || m.Protect == 0 || (m.Protect & (guard | none)) != 0) return false;
        var end = m.BaseAddress + m.RegionSize;
        if (p + bytes > end) return false;
        if (heldN < held.Length) held[heldN++] = (m.BaseAddress, end);
        return true;
    }

    private Rec* dst;
    private int n, all;
    private Vector3 at;
    private float tan;
    private Vector4 way;
    private Action<nint, nint>? see;
    private nint mate;
    private uint mateKind;
    public void Mate(nint light, bool people, bool scenery) { mate = light; mateKind = (people ? KindPeople : 0u) | (scenery ? KindScenery : 0u); }
    private void See(nint light, nint render)
    {
        ++all;
        if (n >= Most) return;
        var s = Read((SceneLight*)light, (RenderLight*)render, out var shown);
        if (!shown || !Make(s, at, tan, out var r, way)) return;
        r.Key = (uint)((ulong)render >> 4);
        if (light == mate) r.Kind = (r.Kind & ~(KindScenery | KindPeople)) | KindExact | mateKind;
        dst[n++] = r;
    }

    /// <summary>Once a frame (Plugin.RtFrame, the framework thread, after the placed lights' strengths).</summary>
    public void Frame(bool on, SceneLights lights, OwnLights own, Vector4 cam, uint territory, Vector4 look = default)
    {
        if (!on)
        {
            if (ptr == null) return;
            *(uint*)(ptr + 32) = 0;
            if (offSince == 0) offSince = Environment.TickCount64;
            else if (Environment.TickCount64 - offSince > 10000) { Close(); offSince = 0; }
            return;
        }
        offSince = 0;
        if (ptr == null && !Open()) return;
        (*(uint*)(ptr + 8))++;
        if (!(cam.W > 0f)) return;
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        var seq = *(uint*)(ptr + 12);
        var to = (int)((seq + 1) & 1);
        dst = (Rec*)(ptr + HeadSize + (long)to * Most * RecSize);
        n = all = 0;
        at = new Vector3(cam.X, cam.Y, cam.Z); tan = cam.W; way = look;
        heldN = 0;
        lights.EachForRays(see ??= See);
        own.EachForRays(see);
        dst = null;
        *(uint*)(ptr + 16 + 4 * to) = (uint)n;
        *(uint*)(ptr + 24) = territory;
        *(uint*)(ptr + 28) = (uint)all;
        *(uint*)(ptr + 32) = 1;
        Thread.MemoryBarrier();
        Volatile.Write(ref *(uint*)(ptr + 12), seq + 1);
        sent = n; seen = all;
        var t = System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        ms = ms < 0 ? t : ms * 0.95 + t * 0.05;
    }

    private static Src Read(SceneLight* l, RenderLight* r, out bool shown)
    {
        var o = (SceneObject*)l;
        var raw = (byte*)r;
        shown = ((SceneDrawObject*)l)->IsVisible;
        return new Src
        {
            Shape = (uint)r->LightShape, Flags = (uint)r->LightFlags, Falloff = (uint)r->FalloffType,
            Pos = o->Position, Rot = o->Rotation, Scale = o->Scale, Color = r->Color, Intensity = r->Intensity,
            Lo = *(Vector3*)(raw + 0x40), Hi = *(Vector3*)(raw + 0x50), Skew = *(Vector2*)(raw + 0x70),
            Factor = r->FalloffFactor, Spot = r->SpotLightAngleDegrees, Edge = r->AngularFalloffDegrees, Range = r->Range,
            Near = r->ShadowPlaneNear, Fade = r->LightFade, FadeLength = r->LightFadeLength,
        };
    }

    /// <summary>The page's line.</summary>
    public string Line() => ptr == null ? failed ? "the shared block couldn't be made" : ""
        : string.Format(CultureInfo.InvariantCulture, "{0} of the zone's {1} lights near enough to show, sent each frame ({2:0.00} ms); the rays use {3}{4}",
            sent, seen, Math.Max(ms, 0), *(uint*)(ptr + 36), *(uint*)(ptr + 44) is > 0 and var left ? $", {left} left out for room" : "");

    private bool Open()
    {
        if (failed) return false;
        try
        {
            file = MemoryMappedFile.CreateOrOpen(MappingName, Size, MemoryMappedFileAccess.ReadWrite);
            view = file.CreateViewAccessor(0, Size, MemoryMappedFileAccess.ReadWrite);
            byte* p = null;
            view.SafeMemoryMappedViewHandle.AcquirePointer(ref p);
            ptr = p + view.PointerOffset;
            *(uint*)(ptr + 32) = 0;
            *(uint*)(ptr + 4) = Version;
            Volatile.Write(ref *(uint*)ptr, Magic);
            return true;
        }
        catch (Exception)
        {
            failed = true;
            Close();
            return false;
        }
    }

    private void Close()
    {
        if (ptr != null)
        {
            *(uint*)(ptr + 32) = 0;
            ptr = null;
            view?.SafeMemoryMappedViewHandle.ReleasePointer();
        }
        view?.Dispose(); view = null;
        file?.Dispose(); file = null;
    }

    public void Dispose() => Close();
}
