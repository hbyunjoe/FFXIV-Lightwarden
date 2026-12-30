using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Threading;
using Dalamud.Bindings.ImGui;
using Dalamud.Hooking;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Graphics.Culling;
using FFXIVClientStructs.Interop;
using KernelContext = FFXIVClientStructs.FFXIV.Client.Graphics.Kernel.Context;
using RenderManager = FFXIVClientStructs.FFXIV.Client.Graphics.Render.Manager;
using RenderTargetManager = FFXIVClientStructs.FFXIV.Client.Graphics.Render.RenderTargetManager;
using JobItem = FFXIVClientStructs.FFXIV.Client.Graphics.Culling.CullingManager.RenderCallbackJobItem;

namespace Lightwarden;

internal sealed unsafe class SunTurns : IDisposable
{
    private delegate void UpdateDelegate(byte* camera);
    private delegate byte FitDelegate(float* view, float* projection, float* toSun, uint size, void* bounds, float from, float to, int viewIndex, int way);
    private delegate void ResetDelegate(byte* targets);

    private const int MainView = SunLeft.MainView, Maps = SunLeft.SunMaps, PictureCamera = SunLeft.PictureCamera, FirstFar = 2;
    private const float Wider = 0.08f, Edge = 0.996f;

    private Hook<UpdateDelegate>? update;
    private Hook<FitDelegate>? fit;
    private Hook<ResetDelegate>? reset;
    private delegate long JobDelegate(CullingManager* manager, JobItem* item);
    private Hook<JobDelegate>? job;
    private delegate* unmanaged<float*, uint, byte*, void*, float, float, uint> points;
    private byte** shadows;
    private bool tried;
    private long lookAgain;

    private uint frame;
    private int last;
    private bool all = true;
    private bool again;
    private uint held, due;
    private readonly bool[] stands = new bool[Maps];
    private readonly uint[] drawnAt = new uint[Maps];
    private nint atlas; private ulong atlasSize; private uint settings;
    private long frameAt;
    private int early, frames, drawn;
    private bool turns, reach;
    private volatile bool sceneryToo;
    private readonly Piece[] pieces = [new(), new()];
    private volatile uint known;
    private int people, scenery;

    /// <summary>Why it can't be done with this version of the game ("" it can, or it wasn't tried yet).</summary>
    public string Problem { get; private set; } = "";
    public bool Running { get; private set; }
    public float DrawnOf5 { get; private set; }
    public int EarlyLast { get; private set; }
    public float PeopleLeft { get; private set; }
    public float SceneryLeft { get; private set; }

    /// <summary>Each frame update, on the game's own thread, before it updates its cameras.</summary>
    public void Frame(bool inTurns, bool byReach, bool noMirror, IGameInteropProvider interop, ISigScanner scanner, long now)
    {
        var want = inTurns || byReach;
        if (want && !tried)
        {
            tried = true;
            try { Make(interop, scanner); }
            catch (Exception ex) { Problem = ex.Message; Drop(); }
            Plugin.Log.Information("Lightwarden: the sun's far shadow maps: " + (update != null ? "they can be drawn in turns." : "drawn in every frame, as the game does: " + Problem + "."));
        }
        var on = want && update != null;
        if (on != Running && update != null)
        {
            again = true; held = 0; known = 0u;
            for (var i = 0; i < Maps; i++) stands[i] = false;
            if (on) { fit!.Enable(); reset!.Enable(); update.Enable(); } else { update.Disable(); fit!.Disable(); reset!.Disable(); }
            Running = on;
        }
        if (turns != inTurns) { turns = inTurns; again = true; }
        reach = byReach && on; sceneryToo = noMirror;
        if (job != null && job.IsEnabled != reach) { known = 0u; if (reach) job.Enable(); else job.Disable(); }
        if (now - lookAgain >= 1000)
        {
            lookAgain = now;
            DrawnOf5 = frames > 0 ? (float)drawn / frames : 0f; EarlyLast = early;
            int p = Interlocked.Exchange(ref people, 0), s = Interlocked.Exchange(ref scenery, 0);
            PeopleLeft = frames > 0 ? (float)p / frames : 0f; SceneryLeft = frames > 0 ? (float)s / frames : 0f;
            frames = drawn = early = 0;
        }
    }

    private readonly record struct Code(string What, int Size, ulong Sum, int[] Addresses);
    private static readonly Code UpdateCode = new("the sun camera's update", 475, 0x56B0B530B83F3F30, [22, 52, 59, 123, 144, 199, 262, 344, 377, 415, 462]);
    private static readonly Code FitCode = new("the fit of a sun map", 917, 0x474973BF6B0EEB04, [56, 122, 163, 214, 226, 239, 254, 305, 353, 375, 382, 429, 501, 524, 537, 612, 638, 738, 795, 845, 866]);
    private static readonly Code PointsCode = new("the corners of a map's piece", 1274, 0x92B866E87DBED297,
        [87, 155, 168, 220, 239, 274, 310, 318, 358, 372, 391, 405, 418, 432, 446, 460, 474, 488, 502, 536, 555, 755, 979, 1195]);
    private static readonly Code ResetCode = new("the emptying of the sun's maps", 833, 0x60D14B35ABD872BC, [14, 66, 109, 138, 150, 257, 275, 384, 439, 453, 509, 550, 697, 704, 717, 767, 812]);
    private const string ResetStarts = "48 8B C4 53 56 48 81 EC 88 00 00 00 8B 15 ?? ?? ?? ?? 48 8B F1 48 89 68 10 48 89 78 18 4C 89 60 E8 4C 89 78 D8 0F 29 70 C8";
    private const int ShadowsAt = 120, FitAt = 343, PointsAt = 611;

    internal static ulong Sum(ReadOnlySpan<byte> code, int[] addresses)
    {
        var h = 0xCBF29CE484222325ul;
        for (int i = 0, a = 0; i < code.Length; i++)
        {
            if (a < addresses.Length && i == addresses[a]) { i += 3; a++; continue; }
            h = (h ^ code[i]) * 0x100000001B3ul;
        }
        return h;
    }
    /// <summary>Whether the game's code at a place is the one that was read.</summary>
    internal static bool Same(ISigScanner scanner, byte* at, int size, int[] addresses, ulong sum)
    {
        if (at == null) return false;
        var live = new ReadOnlySpan<byte>(at, size);
        if (Sum(live, addresses) == sum) return true;
        if (!scanner.IsCopy || size <= 24) return false;
        var copy = new ReadOnlySpan<byte>((byte*)(scanner.SearchBase + ((nint)at - scanner.Module.BaseAddress)), size);
        return Sum(copy, addresses) == sum && live[24..].SequenceEqual(copy[24..]);
    }
    private static void Check(ISigScanner scanner, byte* at, Code c)
    {
        if (!Same(scanner, at, c.Size, c.Addresses, c.Sum)) throw new InvalidOperationException(c.What + " isn't the one that was read");
    }
    private static byte* Called(byte* call) => *call == 0xE8 ? call + 5 + *(int*)(call + 1) : null;

    private void Make(IGameInteropProvider interop, ISigScanner scanner)
    {
        if (!Cameras(out var first)) throw new InvalidOperationException("the game's five cameras for the sun aren't in their places");
        var u = (*(byte***)first)[6];
        Check(scanner, u, UpdateCode);
        var read = u + ShadowsAt;
        if (read[0] != 0x48 || read[1] != 0x8B || read[2] != 0x05) throw new InvalidOperationException("the shadow manager's place wasn't found");
        shadows = (byte**)(read + 7 + *(int*)(read + 3));
        var f = Called(u + FitAt);
        Check(scanner, f, FitCode);
        var p = Called(f + PointsAt);
        Check(scanner, p, PointsCode);
        var r = (byte*)scanner.ScanText(ResetStarts);
        Check(scanner, r, ResetCode);
        if (KernelContext.Addresses.AllocateCommand.Value == 0 || KernelContext.Addresses.PushBackCommand.Value == 0) throw new InvalidOperationException("the game's command list wasn't found");
        var j = (byte*)CullingManager.Addresses.ExecuteRenderCallbackJob.Value;
        if (j == null || !SunLeft.Known(new ReadOnlySpan<byte>(j, SunLeft.FunctionSize)) || !SphereKnown(Called(j + SphereAt)))
            throw new InvalidOperationException("the game's way to its casters isn't the one that was read");
        points = (delegate* unmanaged<float*, uint, byte*, void*, float, float, uint>)p;
        job = interop.HookFromAddress<JobDelegate>((nint)j, Job);
        reset = interop.HookFromAddress<ResetDelegate>((nint)r, Reset);
        fit = interop.HookFromAddress<FitDelegate>((nint)f, Fit);
        update = interop.HookFromAddress<UpdateDelegate>((nint)u, Update);
    }

    /// <summary>The main view's first five cameras are the sun's (SunLeft.cs looks the same way).</summary>
    private static bool Cameras(out byte* first)
    {
        first = null;
        var rm = RenderManager.Instance();
        if (rm == null) return false;
        ref var main = ref rm->Views[MainView];
        for (var i = 0; i < Maps; i++)
        {
            var c = (byte*)main.SubViews[i].Camera;
            if (c == null) return false;
            if (i == 0) first = c;
            if (*(nint*)c != *(nint*)first || c[0x2A0] != MainView || *(short*)(c + 0x2A6) != i) return false;
        }
        return main.SubViews[PictureCamera].Camera != null;
    }

    private void Update(byte* camera)
    {
        try
        {
            int i = *(short*)(camera + 0x2A6);
            var rm = RenderManager.Instance();
            var m = *shadows;
            if (camera[0x2A0] == MainView && (uint)i < Maps && rm != null && m != null)
            {
                ref var main = ref rm->Views[MainView];
                if ((byte*)main.SubViews[i].Camera == camera)
                {
                    if (i >= last) Begin(m);
                    last = i;
                    if (i >= FirstFar && turns && !all && stands[i] && i <= *(int*)(m + 0x1C))
                    {
                        var turn = i == FirstFar ? (frame & 1u) == 0u : (frame & 3u) == (i == FirstFar + 1 ? 1u : 3u);
                        var rest = frame - drawnAt[i];
                        if (turn && rest * 2u < (i == FirstFar ? 2u : 4u)) turn = false;
                        if (!turn && rest < 4u)
                        {
                            if (Covers(camera, (byte*)main.SubViews[PictureCamera].Camera, m, i))
                            {
                                main.SubViews[i].Flags &= ~1u;
                                held |= 1u << i;
                                return;
                            }
                            early++;
                        }
                    }
                    update!.Original(camera);
                    due |= 1u << i;
                    stands[i] = false;
                    drawnAt[i] = frame;
                    drawn++;
                    if (i < FirstFar && reach && Corners((byte*)main.SubViews[PictureCamera].Camera, m, i, out var corners, stackalloc Vector4[24])
                        && pieces[i].Make(corners, *(Matrix4x4*)(camera + 0x10), *(Matrix4x4*)(camera + 0x50), 1f)) known |= 1u << i;
                    return;
                }
            }
        }
        catch (Exception ex) { Plugin.Log.Error(ex, "Lightwarden: the sun's far shadow maps in turns"); again = true; }
        update!.Original(camera);
    }

    private void Begin(byte* m)
    {
        frame++; frames++;
        var now = Environment.TickCount64;
        var t = (byte*)RenderTargetManager.Instance();
        nint a = t != null ? *(nint*)(t + 0x128) : 0;
        var size = t != null ? *(ulong*)(t + 0x430) : 0ul;
        var s = *(uint*)(m + 0x1C) | *(uint*)(m + 0x20) << 8 | *(uint*)(m + 0x14) << 16 | *(uint*)(m + 0x18) << 24;
        all = again || a == 0 || a != atlas || size != atlasSize || s != settings || now - frameAt > 250;
        again = false;
        atlas = a; atlasSize = size; settings = s; frameAt = now;
        held = due = 0;
        known = 0u;
    }

    /// <summary>The map as it stands still covers its piece of the picture as the camera sees it now.</summary>
    private bool Covers(byte* camera, byte* picture, byte* m, int i) =>
        Corners(picture, m, i, out var corners, stackalloc Vector4[24]) && Inside(corners, *(Matrix4x4*)(camera + 0x10), *(Matrix4x4*)(camera + 0x50));
    /// <summary>The game's own corners of a map's piece of the picture, as the camera sees it now.</summary>
    private bool Corners(byte* picture, byte* m, int i, out ReadOnlySpan<Vector4> corners, Span<Vector4> room)
    {
        corners = default;
        var cull = CullingManager.Instance();
        if (picture == null || cull == null) return false;
        var grid = *(byte**)((byte*)cull + 0x2478);
        if (grid == null) return false;
        var count = *(int*)(m + 0x1C);
        var k = Math.Min(i, count);
        var from = *(float*)(m + 0x44 + 4 * k);
        if (k > 0) from -= *(float*)(m + 0x1E8);
        uint n;
        fixed (Vector4* p = room) n = points((float*)p, 24, picture, grid + 0x3200D0, MathF.Max(from, 0.01f), *(float*)(m + 0x48 + 4 * i));
        if (n is 0 or > 24) return false;
        corners = room[..(int)n];
        return true;
    }
    internal static bool Inside(ReadOnlySpan<Vector4> points, Matrix4x4 view, in Matrix4x4 projection)
    {
        view.M14 = view.M24 = view.M34 = 0f; view.M44 = 1f;
        var toMap = view * projection;
        foreach (var q in points)
        {
            var c = Vector4.Transform(new Vector4(q.X, q.Y, q.Z, 1f), toMap);
            if (!(c.W > 0f && MathF.Abs(c.X) <= Edge * c.W && MathF.Abs(c.Y) <= Edge * c.W && c.Z >= 0f && c.Z <= c.W)) return false;
        }
        return true;
    }

    private byte Fit(float* view, float* projection, float* toSun, uint size, void* bounds, float from, float to, int viewIndex, int way)
    {
        var got = fit!.Original(view, projection, toSun, size, bounds, from, to, viewIndex, way);
        if (got != 0 && turns && viewIndex == MainView)
        {
            var camera = (byte*)view - 0x10;
            if (*(short*)(camera + 0x2A6) is >= FirstFar and < Maps && (byte*)projection == camera + 0x50) Widen(ref *(Matrix4x4*)projection, Wider * to);
        }
        return got;
    }
    /// <summary>So many metres more on each side, and before its near end and beyond its far one (what lies before the near end would be read as lit).</summary>
    internal static void Widen(ref Matrix4x4 p, float metres)
    {
        if (p.M44 != 1f || p.M14 != 0f || p.M24 != 0f || p.M34 != 0f || p.M11 == 0f || p.M22 == 0f || p.M33 == 0f) return;
        float w = 2f / MathF.Abs(p.M11), h = 2f / MathF.Abs(p.M22), d = 1f / MathF.Abs(p.M33);
        float x = w / (w + 2f * metres), y = h / (h + 2f * metres), z = d / (d + 2f * metres);
        p.M11 *= x; p.M21 *= x; p.M31 *= x; p.M41 *= x;
        p.M12 *= y; p.M22 *= y; p.M32 *= y; p.M42 *= y;
        p.M13 *= z; p.M23 *= z; p.M33 *= z; p.M43 = p.M43 * z + metres / (d + 2f * metres);
    }

    private void Reset(byte* t)
    {
        var keep = held;
        if (keep == 0u || t[0x45C] != 0 || t != (byte*)RenderTargetManager.Instance())
        {
            reset!.Original(t);
            Stand();
            return;
        }
        t[0x45C] = 1;
        reset!.Original(t);
        try
        {
            var m = *shadows;
            var here = ThreadLocals.ThreadLocalInstance();
            var ctx = here != null ? here->GraphicsKernelContext : null;
            if (ctx == null) { again = true; return; }
            var was = ctx->SortKey;
            int count = *(int*)(m + 0x1C) + 1, strips = *(int*)(m + 0x20) + 1, w = *(int*)(t + 0x430), h = *(int*)(t + 0x434) / Math.Max(strips, 1);
            for (var i = 0; i < Math.Min(count, Maps); i++)
            {
                if ((keep >> i & 1u) != 0u) continue;
                var top = ((byte*)ctx)[0x2F70] == 0 ? (uint)i << 28 : was & 0xF0000000u;
                ctx->SortKey = top | 0x01000000u;
                var c = (byte*)ctx->AllocateCommand(0x38);
                if (c == null) { due &= ~(1u << i); again = true; continue; }
                *(int*)c = 4; *(int*)(c + 4) = 2;
                *(Vector4*)(c + 8) = Vector4.Zero; *(float*)(c + 0x18) = 1f; *(ushort*)(c + 0x1C) = 0xFF00;
                *(byte**)(c + 0x20) = c + 0x28;
                ((int*)(c + 0x28))[0] = 0; ((int*)(c + 0x28))[1] = i * h; ((int*)(c + 0x28))[2] = w; ((int*)(c + 0x28))[3] = (i + 1) * h;
                ctx->PushBackCommand(c);
            }
            ctx->SortKey = was;
        }
        catch (Exception ex) { Plugin.Log.Error(ex, "Lightwarden: the sun's far shadow maps in turns"); again = true; }
        Stand();
    }
    private void Stand()
    {
        var rm = RenderManager.Instance();
        if (rm == null) return;
        ref var main = ref rm->Views[MainView];
        for (var i = 0; i < Maps; i++) if ((due >> i & 1u) != 0u) stands[i] = (main.SubViews[i].Flags & 1u) != 0u;
    }

    /// <summary>A map's piece of the picture as the sun sees it.</summary>
    internal sealed class Piece
    {
        private const int Most = 24;
        private int lines;
        private float xx, xy, xz, x0, yx, yy, yz, y0;
        private readonly float[] nx = new float[Most], ny = new float[Most], at = new float[Most];

        /// <summary>From the piece's corners; false.</summary>
        public bool Make(ReadOnlySpan<Vector4> corners, in Matrix4x4 view, in Matrix4x4 projection, float wider)
        {
            lines = 0;
            if (projection.M14 != 0f || projection.M24 != 0f || projection.M34 != 0f || projection.M44 != 1f || projection.M31 != 0f || projection.M32 != 0f
                || corners.Length is < 3 or > Most) return false;
            xx = view.M11; xy = view.M21; xz = view.M31; x0 = view.M41;
            yx = view.M12; yy = view.M22; yz = view.M32; y0 = view.M42;
            Span<Vector2> p = stackalloc Vector2[Most], round = stackalloc Vector2[2 * Most];
            var n = corners.Length;
            for (var i = 0; i < n; i++)
            {
                var c = corners[i];
                var q = new Vector2(c.X * xx + c.Y * xy + c.Z * xz + x0, c.X * yx + c.Y * yy + c.Z * yz + y0);
                if (!float.IsFinite(q.X + q.Y)) return false;
                var j = i;
                for (; j > 0 && (p[j - 1].X > q.X || (p[j - 1].X == q.X && p[j - 1].Y > q.Y)); j--) p[j] = p[j - 1];
                p[j] = q;
            }
            var k = 0;
            for (var i = 0; i < n; k++, i++) { while (k >= 2 && Turn(round[k - 2], round[k - 1], p[i]) <= 0f) k--; round[k] = p[i]; }
            for (int i = n - 2, low = k + 1; i >= 0; k++, i--) { while (k >= low && Turn(round[k - 2], round[k - 1], p[i]) <= 0f) k--; round[k] = p[i]; }
            if (k < 4) return false;
            var got = 0;
            for (var i = 0; i + 1 < k && got < Most; i++)
            {
                var d = round[i + 1] - round[i];
                var l = d.Length();
                if (!(l > 1e-3f)) continue;
                float ox = d.Y / l, oy = -d.X / l;
                nx[got] = ox; ny[got] = oy; at[got] = ox * round[i].X + oy * round[i].Y + wider;
                got++;
            }
            lines = got;
            return got >= 3;
        }
        private static float Turn(Vector2 a, Vector2 b, Vector2 c) => (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);

        /// <summary>Nothing this sphere holds can cast a shadow into the piece.</summary>
        public bool Misses(float* sphere)
        {
            float r = sphere[3], x = sphere[0] * xx + sphere[1] * xy + sphere[2] * xz + x0, y = sphere[0] * yx + sphere[1] * yy + sphere[2] * yz + y0;
            if (!(r > 0f && r < 1e6f)) return false;
            for (var i = 0; i < lines; i++) if (x * nx[i] + y * ny[i] - at[i] > r) return true;
            return false;
        }
    }

    private const int SphereAt = 0x101, Blocks = 1600, InBlock = 60;
    internal static bool SphereKnown(byte* f)
    {
        ReadOnlySpan<byte> first = [0x0F, 0xB7, 0x11, 0x0F, 0xB6, 0x41, 0x03, 0x48, 0x8B, 0x0D],
            then = [0x48, 0x83, 0xC0, 0x0C, 0x48, 0xC1, 0xE2, 0x07, 0x48, 0x03, 0xC2, 0x48, 0xC1, 0xE0, 0x04, 0x48, 0x03, 0x81, 0x78, 0x24, 0x00, 0x00, 0xC3];
        return f != null && new ReadOnlySpan<byte>(f, first.Length).SequenceEqual(first) && new ReadOnlySpan<byte>(f + first.Length + 4, then.Length).SequenceEqual(then);
    }

    private long Job(CullingManager* manager, JobItem* item)
    {
        var of = known;
        if (of != 0u && item->ViewIndex == MainView && item->Type is 1 or 2)
        {
            var n = Leave((uint*)manager->Visibility, *(byte**)((byte*)manager + 0x10), *(byte**)((byte*)manager + 0x2478), item, of, sceneryToo, pieces);
            if (n != 0) { if (item->Type == 2) Interlocked.Add(ref people, n); else Interlocked.Add(ref scenery, n); }
        }
        return job!.Original(manager, item);
    }
    /// <summary>The bits of those that can't matter to a near map taken away; how many.</summary>
    internal static int Leave(uint* visibility, byte* objects, byte* grid, JobItem* item, uint of, bool sceneryToo, Piece[] pieces)
    {
        const uint MostObjects = 40960;
        var slots = item->ObjectSlots;
        var isPeople = item->Type == 2;
        if (visibility == null || objects == null || grid == null || slots == null || (uint)item->ViewSlot > 3u || item->Start >= MostObjects
            || item->Count > MostObjects - item->Start || (!isPeople && !sceneryToo)) return 0;
        var n = 0;
        for (uint i = item->Start, end = item->Start + item->Count; i < end; i++)
        {
            if (slots[i] >= MostObjects) continue;
            var bits = visibility + slots[i] * 4u + (uint)item->ViewSlot;
            var sun = *bits & SunLeft.SunBits;
            if ((sun & 0xFu) == 0u) continue;
            var o = objects + slots[i] * 16u;
            uint block = *(ushort*)o, at = o[3];
            if (block >= Blocks || at >= InBlock) continue;
            var sphere = (float*)(grid + ((((ulong)block << 7) + 0xC + at) << 4));
            var go = 0u;
            for (var k = 0; k < FirstFar; k++) if ((of >> k & 1u) != 0u && (sun >> (2 * k) & 3u) != 0u && pieces[k].Misses(sphere)) go |= 3u << (2 * k);
            if (isPeople && (sun & ~go) == 0u) go &= ~(3u << (BitOperations.TrailingZeroCount(sun) & ~1));
            if (go == 0u) continue;
            *bits &= ~go;
            n += ((go & 0x3u) != 0u ? 1 : 0) + ((go & 0xCu) != 0u ? 1 : 0);
        }
        return n;
    }

    private void Drop()
    {
        known = 0u;
        try { job?.Dispose(); } catch { }
        job = null;
        try { update?.Dispose(); } catch { }
        try { fit?.Dispose(); } catch { }
        try { reset?.Dispose(); } catch { }
        update = null; fit = null; reset = null; Running = false;
    }
    public void Dispose() => Drop();
}

public sealed partial class Plugin
{
    private SunTurns? sunTurns;

    /// <summary>Each frame update.</summary>
    private void SunTurnsFrame()
    {
        var want = LwOn && !RtWantsWorld;
        if (sunTurns == null) { if (!want || !(config.SunMapsInTurns || config.SunMapsReach)) return; sunTurns = new SunTurns(); }
        var remember = config.Planar && config.PlanarRemember;
        sunTurns.Frame(want && config.SunMapsInTurns && !remember, want && config.SunMapsReach, (bridge == null || (bridge.PlanarStatus & 32u) == 0u) && !remember && !config.OvercastPool,
            Interop, Scanner, Environment.TickCount64);
    }
    private void SunTurnsEnd() { sunTurns?.Dispose(); sunTurns = null; }

    private static bool DrawSunTurns(Plugin p, Configuration c)
    {
        var changed = Ui.Checkbox("Far sun shadow maps in turns##sunturns", ref c.SunMapsInTurns);
        if (ImGui.IsItemHovered()) Ui.Tip("The game draws all five of the sun's shadow maps in every frame. On: of the three far ones, from some 70 metres on, one a frame, or more when the "
            + "camera turns fast. Shadows of moving things out there follow a few frames late.\nSaves processor and graphics card time, most of all in towns.");
        changed |= Ui.Checkbox("Leave out whose shadow can't be seen##sunreach", ref c.SunMapsReach);
        if (ImGui.IsItemHovered()) Ui.Tip("The game draws whoever stands in a sun shadow map's box into it, also where that shadow can't fall into the picture. On: people are left out of the "
            + "two nearest maps where they don't matter to them, and scenery as well while the water's mirror isn't drawn.\nSaves processor and graphics card time, most of all in crowds.");
        if (!c.SunMapsInTurns && !c.SunMapsReach || !Ui.ShowExp) return changed;
        var s = p.sunTurns;
        ImGui.TextDisabled("Now: " + (p.RtWantsWorld ? "not with ray tracing" : s == null ? "in a moment" : s.Problem.Length > 0 ? "not with this version of the game: " + s.Problem
            : !s.Running ? "in a moment" : $"{s.DrawnOf5:0.0} of 5 maps drawn a frame, {s.EarlyLast} early in the last second; left out a frame: {s.PeopleLeft:0} people, "
            + $"{s.SceneryLeft:0} pieces of scenery") + ".");
        return changed;
    }
}
