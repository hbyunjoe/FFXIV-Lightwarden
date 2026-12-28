using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.Numerics;
using Dalamud.Plugin.Services;
using Lumina.Data.Files;
using Lumina.Models.Models;

namespace Lightwarden;

internal sealed unsafe partial class LampBake
{
    internal const float FineFrom = 0.012f, FineAim = 0.008f;
    internal const int FineMost = 2048;

    private readonly ConcurrentDictionary<string, (int W, int H, int Levels)> fineSizes = new(StringComparer.OrdinalIgnoreCase);
    private FineMask? FineFor(IDataManager data, string path, bool dx11, float threshold, float metres)
    {
        if (string.IsNullOrEmpty(path) || !(metres / MaskSize > FineFrom)) return null;
        try
        {
            TexFile? tex = null;
            if (!fineSizes.TryGetValue(path, out var z))
            {
                tex = TextureFile(data, path, dx11);
                z = tex == null ? default : (tex.Header.Width, tex.Header.Height, Math.Max(1, (int)tex.Header.MipCount));
                fineSizes[path] = z;
            }
            var level = FineLevel(z.W, z.H, z.Levels, metres);
            if (level < 0) return null;
            var key = path + "|" + level + "|" + threshold.ToString("R", CultureInfo.InvariantCulture);
            if (fineMasks.TryGetValue(key, out var had)) return had;
            tex ??= TextureFile(data, path, dx11);
            if (tex == null) return null;
            return fineMasks.GetOrAdd(key, FineOf(tex, level, threshold));
        }
        catch (Exception ex)
        {
            Plugin.Log.Debug($"Lightwarden: the rays' leaves couldn't read {path}: {ex.Message}");
            return null;
        }
    }

    /// <summary>The level of a w x h texture (levels of them) to read for a mesh over which its UVs' unit spans so many metres (pure).</summary>
    internal static int FineLevel(int w, int h, int levels, float metres)
    {
        if (w <= 0 || h <= 0 || !(metres / MaskSize > FineFrom) || !float.IsFinite(metres)) return -1;
        int W(int l) => Math.Max(1, w >> l);
        int H(int l) => Math.Max(1, h >> l);
        var at = 0;
        while (at + 1 < levels && Math.Max(W(at), H(at)) > FineMost) at++;
        while (at + 1 < levels && metres / MathF.Sqrt((float)W(at + 1) * H(at + 1)) <= FineAim) at++;
        return (long)W(at) * H(at) > (long)MaskSize * MaskSize ? at : -1;
    }

    /// <summary>How many metres a mesh's UVs' unit spans on it.</summary>
    internal static float UvMetres(Mesh mesh, Vector2 scale)
    {
        var v = mesh.Vertices; var idx = mesh.Indices;
        if (v == null || idx == null) return 0f;
        double a = 0, t = 0;
        for (var k = 0; k + 2 < idx.Length; k += 3)
        {
            int i = idx[k], j = idx[k + 1], l = idx[k + 2];
            if (i >= v.Length || j >= v.Length || l >= v.Length) continue;
            if (v[i].UV is not { } ui || v[j].UV is not { } uj || v[l].UV is not { } ul) continue;
            var p = v[i].Position ?? Vector4.Zero;
            var e = (v[j].Position ?? Vector4.Zero) - p; var f = (v[l].Position ?? Vector4.Zero) - p;
            a += Vector3.Cross(new Vector3(e.X, e.Y, e.Z), new Vector3(f.X, f.Y, f.Z)).Length();
            t += Math.Abs((uj.X - ui.X) * (ul.Y - ui.Y) - (ul.X - ui.X) * (uj.Y - ui.Y));
        }
        t *= Math.Abs((double)scale.X * scale.Y);
        return t > 1e-9 && double.IsFinite(a) && double.IsFinite(t) ? (float)Math.Sqrt(a / t) : 0f;
    }

    /// <summary>One level of a texture as a fine mask against a threshold (0..1); null.</summary>
    internal static FineMask? FineOf(TexFile tex, int level, float threshold)
    {
        var a = AlphaOf(tex, level, out var w, out var h);
        if (a == null) return null;
        int fw = PowerBelow(w), fh = PowerBelow(h);
        if (fw < 4 || fh < 4) return null;
        var m = new FineMask { W = fw, H = fh, Bits = new uint[(fw + 31) / 32 * fh] };
        var row = (fw + 31) / 32;
        var least = Math.Clamp((int)MathF.Ceiling(threshold * 255f - 1e-4f), 0, 256);
        for (var y = 0; y < fh; y++)
        {
            var sy = fh == h ? y : (int)((y + 0.5f) * h / fh);
            for (var x = 0; x < fw; x++)
                if (a[sy * w + (fw == w ? x : (int)((x + 0.5f) * w / fw))] >= least)
                {
                    m.Bits[y * row + (x >> 5)] |= 1u << (x & 31);
                    m.Set++;
                }
        }
        return m;
    }
    private static int PowerBelow(int n) { var p = 1; while (p * 2 <= n) p *= 2; return p; }

    /// <summary>A texture's alpha at one of its levels, a byte a texel; null.</summary>
    internal static byte[]? AlphaOf(TexFile tex, int level, out int w, out int h)
    {
        w = h = 0;
        var f = tex.Header.Format;
        if (f is TexFile.TextureFormat.BC1 or TexFile.TextureFormat.BC2 or TexFile.TextureFormat.BC3 or TexFile.TextureFormat.BC7)
        {
            var raw = tex.TextureBuffer.Filter(level, 0, null);
            w = raw.Width; h = raw.Height;
            return AlphaBlocks(raw.RawData, w, h, f switch { TexFile.TextureFormat.BC1 => 1, TexFile.TextureFormat.BC2 => 2,
                                                             TexFile.TextureFormat.BC3 => 3, _ => 7 });
        }
        var b = tex.TextureBuffer.Filter(level, 0, TexFile.TextureFormat.B8G8R8A8);
        w = b.Width; h = b.Height;
        if (w <= 0 || h <= 0 || b.RawData == null || b.RawData.Length < (long)w * h * 4) return null;
        var a = new byte[w * h];
        for (var i = 0; i < a.Length; i++) a[i] = b.RawData[i * 4 + 3];
        return a;
    }

    /// <summary>The alpha of 4 x 4 blocks as Direct3D decodes it (pure).</summary>
    internal static byte[]? AlphaBlocks(byte[]? d, int w, int h, int bc)
    {
        int bw = (w + 3) / 4, bh = (h + 3) / 4, size = bc == 1 ? 8 : 16;
        if (d == null || w <= 0 || h <= 0 || d.Length < (long)bw * bh * size) return null;
        var o = new byte[w * h];
        Span<byte> t = stackalloc byte[16];
        for (var by = 0; by < bh; by++)
            for (var bx = 0; bx < bw; bx++)
            {
                var b = d.AsSpan((by * bw + bx) * size, size);
                switch (bc)
                {
                    case 1: Alpha1(b, t); break;
                    case 2: for (var i = 0; i < 16; i++) t[i] = (byte)(((b[i >> 1] >> ((i & 1) * 4)) & 15) * 17); break;
                    case 3: Alpha3(b, t); break;
                    default: Alpha7(b, t); break;
                }
                for (var y = 0; y < 4 && by * 4 + y < h; y++)
                    for (var x = 0; x < 4 && bx * 4 + x < w; x++) o[(by * 4 + y) * w + bx * 4 + x] = t[y * 4 + x];
            }
        return o;
    }
    private static void Alpha1(ReadOnlySpan<byte> b, Span<byte> t)
    {
        var three = (b[0] | b[1] << 8) <= (b[2] | b[3] << 8);
        var bits = (uint)(b[4] | b[5] << 8 | b[6] << 16 | b[7] << 24);
        for (var i = 0; i < 16; i++) t[i] = three && ((bits >> (2 * i)) & 3u) == 3u ? (byte)0 : (byte)255;
    }
    private static void Alpha3(ReadOnlySpan<byte> b, Span<byte> t)
    {
        int a0 = b[0], a1 = b[1];
        Span<byte> p = stackalloc byte[8];
        p[0] = (byte)a0; p[1] = (byte)a1;
        if (a0 > a1) for (var i = 1; i < 7; i++) p[i + 1] = (byte)(((7 - i) * a0 + i * a1 + 3) / 7);
        else { for (var i = 1; i < 5; i++) p[i + 1] = (byte)(((5 - i) * a0 + i * a1 + 2) / 5); p[6] = 0; p[7] = 255; }
        var bits = 0UL;
        for (var i = 0; i < 6; i++) bits |= (ulong)b[2 + i] << (8 * i);
        for (var i = 0; i < 16; i++) t[i] = p[(int)((bits >> (3 * i)) & 7UL)];
    }
    private static ReadOnlySpan<byte> W2 => new byte[] { 0, 21, 43, 64 };
    private static ReadOnlySpan<byte> W3 => new byte[] { 0, 9, 18, 27, 37, 46, 55, 64 };
    private static ReadOnlySpan<byte> W4 => new byte[] { 0, 4, 9, 13, 17, 21, 26, 30, 34, 38, 43, 47, 51, 55, 60, 64 };
    private static ReadOnlySpan<ushort> Parts2 => new ushort[] {
        0xCCCC, 0x8888, 0xEEEE, 0xECC8, 0xC880, 0xFEEC, 0xFEC8, 0xEC80, 0xC800, 0xFFEC, 0xFE80, 0xE800, 0xFFE8, 0xFF00, 0xFFF0,
        0xF000, 0xF710, 0x008E, 0x7100, 0x08CE, 0x008C, 0x7310, 0x3100, 0x8CCE, 0x088C, 0x3110, 0x6666, 0x366C, 0x17E8, 0x0FF0,
        0x718E, 0x399C, 0xAAAA, 0xF0F0, 0x5A5A, 0x33CC, 0x3C3C, 0x55AA, 0x9696, 0xA55A, 0x73CE, 0x13C8, 0x324C, 0x3BDC, 0x6996,
        0xC33C, 0x9966, 0x0660, 0x0272, 0x04E4, 0x4E40, 0x2720, 0xC936, 0x936C, 0x39C6, 0x639C, 0x9336, 0x9CC6, 0x817E, 0xE718,
        0xCCF0, 0x0FCC, 0x7744, 0xEE22 };
    private static ReadOnlySpan<byte> Short2 => new byte[] {
        15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 2, 8, 2, 2, 8, 8, 15, 2, 8, 2, 2, 8, 8, 2, 2,
        15, 15, 6, 8, 2, 8, 15, 15, 2, 8, 2, 2, 2, 15, 15, 6, 6, 2, 6, 8, 15, 15, 2, 2, 15, 15, 15, 15, 15, 2, 2, 15 };
    private static void Alpha7(ReadOnlySpan<byte> b, Span<byte> t)
    {
        var lo = BitConverter.ToUInt64(b); var hi = BitConverter.ToUInt64(b[8..]);
        uint Bits(int at, int n)
        {
            var v = at >= 64 ? hi >> (at - 64) : at == 0 ? lo : lo >> at | hi << (64 - at);
            return (uint)(v & ((1UL << n) - 1UL));
        }
        var mode = 0;
        while (mode < 8 && (b[0] >> mode & 1) == 0) mode++;
        if (mode == 8) { t.Clear(); return; }
        if (mode < 4) { t.Fill(255); return; }
        if (mode is 4 or 5)
        {
            var turn = (int)Bits(mode + 1, 2); var swap = mode == 4 && Bits(7, 1) != 0u;
            int cb = mode == 4 ? 5 : 7, ab = mode == 4 ? 6 : 8, at = 8, first = mode == 4 ? 50 : 66;
            int e0, e1;
            if (turn == 0) { e0 = Widen(Bits(at + 6 * cb, ab), ab); e1 = Widen(Bits(at + 6 * cb + ab, ab), ab); }
            else { var c = at + (turn - 1) * 2 * cb; e0 = Widen(Bits(c, cb), cb); e1 = Widen(Bits(c + cb, cb), cb); }
            var second = turn == 0 != swap;
            int n = mode == 4 && second ? 3 : 2, i0 = first + (second ? 31 : 0);
            var ww = n == 3 ? W3 : W2;
            for (var i = 0; i < 16; i++)
            {
                var len = i == 0 ? n - 1 : n;
                t[i] = Mix(e0, e1, ww[(int)Bits(i0, len)]);
                i0 += len;
            }
            return;
        }
        if (mode == 6)
        {
            int p0 = (int)Bits(63, 1), p1 = (int)Bits(64, 1);
            int e0 = (int)Bits(49, 7) << 1 | p0, e1 = (int)Bits(56, 7) << 1 | p1, i0 = 65;
            for (var i = 0; i < 16; i++) { var len = i == 0 ? 3 : 4; t[i] = Mix(e0, e1, W4[(int)Bits(i0, len)]); i0 += len; }
            return;
        }
        {
            var shape = (int)Bits(8, 6); var part = Parts2[shape]; int shortAt = Short2[shape], i0 = 98;
            Span<int> e = stackalloc int[4];
            for (var k = 0; k < 4; k++) e[k] = Widen(Bits(14 + 60 + k * 5, 5) << 1 | Bits(94 + k, 1), 6);
            for (var i = 0; i < 16; i++)
            {
                var s = part >> i & 1; var len = i == 0 || i == shortAt ? 1 : 2;
                t[i] = Mix(e[s * 2], e[s * 2 + 1], W2[(int)Bits(i0, len)]);
                i0 += len;
            }
        }
    }
    private static int Widen(uint v, int bits) { v <<= 8 - bits; return (int)(v | v >> bits); }
    private static byte Mix(int a, int b, int w) => (byte)(((64 - w) * a + w * b + 32) >> 6);
}
