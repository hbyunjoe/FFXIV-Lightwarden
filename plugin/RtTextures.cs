using System;
using System.Buffers;
using System.Collections.Generic;
using System.Globalization;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Threading;
using Dalamud.Plugin.Services;
using Lumina.Data.Files;

namespace Lightwarden;

internal sealed unsafe class RtTextures : IDisposable
{
    private const string MappingName = @"Local\Lightwarden.RTTextures.v1";
    internal const uint Magic = 0x3154524Cu, Version = 1u;
    internal const int HeadSize = 4096, Slots = 3, SlotBytes = 24 << 20, WantsMost = 128;
    internal const int WantsAt = 64, SlotsAt = WantsAt + WantsMost * 16;
    internal const int SlotWords = 16;
    internal const long Size = HeadSize + (long)Slots * SlotBytes;
    internal const int MostSide = 2048;

    private readonly IDataManager data;
    private MemoryMappedFile? file;
    private MemoryMappedViewAccessor? view;
    private byte* ptr;
    private Thread? worker;
    private readonly AutoResetEvent wake = new(false);
    private sealed class Stop { public volatile bool On; }
    private Stop stop = new();
    private bool failed, closed;
    private long offSince;
    private int given, refused;
    private long givenBytes;
    private string lastWhy = "";

    public RtTextures(IDataManager data) => this.data = data;

    /// <summary>Once a frame (Plugin.RtFrame, the framework thread).</summary>
    public void Frame(bool on)
    {
        if (on)
        {
            offSince = 0;
            if (ptr == null && !Open()) return;
            (*(uint*)(ptr + 8))++;
            if (worker == null)
            {
                var mine = stop = new Stop();
                worker = new Thread(() => Work(mine)) { IsBackground = true, Name = "Lightwarden: the rays' textures", Priority = ThreadPriority.BelowNormal };
                worker.Start();
            }
            return;
        }
        if (ptr == null) return;
        var now = Environment.TickCount64;
        if (offSince == 0) offSince = now;
        else if (now - offSince > 10000) Close();
    }

    /// <summary>The tab's lines ("": nothing to say yet).</summary>
    public string Line()
    {
        if (failed) return "  Full-size textures: the shared block couldn't be made.";
        if (ptr == null) return "";
        var w = (uint*)ptr;
        uint have = w[6], all = w[7], bad = w[9], waiting = w[10], at = w[12];
        var mb = BitConverter.UInt32BitsToSingle(w[8]);
        if (all == 0u) return "  Full-size textures: none asked for yet.";
        return string.Format(CultureInfo.InvariantCulture, "  Full-size textures: {0} of {1} in at the size they need ({2} on their way), "
            + "{3:0} MB of video memory{4}. {5} read from the game's files, {6:0} MB{7}.", have, all, waiting, mb,
            bad != 0u ? $"; {bad} couldn't be used" : "", given, givenBytes / 1048576.0,
            refused != 0 ? $"; {refused} refused ({lastWhy})" : "") + (at != 0u ? $" The add-on stopped: reason {at} (ReShade.log)." : "");
    }

    private bool Open()
    {
        if (failed || closed) return false;
        try
        {
            file = MemoryMappedFile.CreateOrOpen(MappingName, Size, MemoryMappedFileAccess.ReadWrite);
            view = file.CreateViewAccessor(0, Size, MemoryMappedFileAccess.ReadWrite);
            byte* p = null;
            view.SafeMemoryMappedViewHandle.AcquirePointer(ref p);
            for (var s = 0; s < Slots; s++) Interlocked.CompareExchange(ref *(int*)(p + SlotsAt + s * SlotWords * 4), 0, 1);
            *(uint*)(p + 4) = Version;
            Thread.MemoryBarrier();
            *(uint*)p = Magic;
            ptr = p;
            return true;
        }
        catch (Exception ex)
        {
            Plugin.Log.Warning($"Lightwarden: the rays' textures: the shared block couldn't be made: {ex.Message}");
            failed = true;
            Close();
            return false;
        }
    }

    private void Close()
    {
        stop.On = true;
        wake.Set();
        var w = worker;
        if (w != null && !w.Join(3000)) { ptr = null; worker = null; return; }
        worker = null;
        if (ptr != null) view!.SafeMemoryMappedViewHandle.ReleasePointer();
        ptr = null;
        view?.Dispose(); view = null;
        file?.Dispose(); file = null;
        offSince = 0;
    }

    public void Dispose()
    {
        closed = true;
        Close();
        wake.Dispose();
    }

    private void Work(Stop stop)
    {
        var p = ptr;
        var wants = new List<(ulong Key, uint Side)>(WantsMost);
        var served = new Dictionary<ulong, (uint Side, long At)>();
        while (!stop.On && p != null)
        {
            var did = false;
            try
            {
                Wants(p, wants);
                var now = Environment.TickCount64;
                foreach (var (key, side) in wants)
                {
                    if (stop.On) return;
                    if (served.TryGetValue(key, out var s) && s.Side == side && now - s.At < 4000) continue;
                    var slot = -1;
                    for (var k = 0; k < Slots && slot < 0; k++)
                        if (Interlocked.CompareExchange(ref *(int*)(p + SlotsAt + k * SlotWords * 4), 1, 0) == 0) slot = k;
                    if (slot < 0) break;
                    var words = (uint*)(p + SlotsAt + slot * SlotWords * 4);
                    uint why;
                    try { why = Fill(words, p + HeadSize + (long)slot * SlotBytes, key, side, stop); }
                    catch (Exception ex) { why = 2u; lastWhy = ex.Message; }
                    if (stop.On) return;
                    words[6] = (uint)key; words[7] = (uint)(key >> 32); words[8] = side; words[11] = why;
                    if (why != 0u) { words[1] = words[2] = words[3] = words[4] = words[5] = 0u; refused++; }
                    else { given++; givenBytes += words[5]; }
                    Volatile.Write(ref words[0], 2u);
                    served[key] = (side, Environment.TickCount64);
                    did = true;
                }
                if (served.Count > 8192) served.Clear();
            }
            catch (Exception ex) { lastWhy = ex.Message; }
            if (!did) wake.WaitOne(80);
        }
    }

    internal static void Wants(byte* p, List<(ulong Key, uint Side)> into)
    {
        for (var tries = 0; tries < 4; tries++)
        {
            into.Clear();
            var a = Volatile.Read(ref *(uint*)(p + 16));
            if ((a & 1u) != 0u) { Thread.SpinWait(50); continue; }
            var n = Math.Min(*(uint*)(p + 20), (uint)WantsMost);
            for (var k = 0u; k < n; k++) into.Add((*(ulong*)(p + WantsAt + k * 16), *(uint*)(p + WantsAt + k * 16 + 8)));
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *(uint*)(p + 16)) == a) return;
        }
        into.Clear();
    }

    private uint Fill(uint* words, byte* to, ulong key, uint side, Stop stop)
    {
        if (!LampBake.FullTexByKey.TryGetValue(key, out var r)) return 1u;
        TexFile? tex = null;
        if (r.Dx11)
        {
            var slash = r.Path.LastIndexOf('/');
            tex = data.GetFile<TexFile>(r.Path[..(slash + 1)] + "--" + r.Path[(slash + 1)..]);
        }
        tex ??= data.GetFile<TexFile>(r.Path);
        if (tex == null) return 2u;
        if (stop.On) return 9u;
        return Levels(tex, Math.Clamp(side, 4u, MostSide), new Span<byte>(to, SlotBytes), words);
    }

    /// <summary>The DXGI format the graphics card reads a texture's bytes as (0: they are turned into B8G8R8A8 here).</summary>
    internal static (uint Dxgi, int Block) Kind(TexFile.TextureFormat f) => f switch
    {
        TexFile.TextureFormat.BC1 => (71u, 8), TexFile.TextureFormat.BC2 => (74u, 16), TexFile.TextureFormat.BC3 => (77u, 16),
        TexFile.TextureFormat.BC4 => (80u, 8), TexFile.TextureFormat.BC5 => (83u, 16), TexFile.TextureFormat.BC7 => (98u, 16),
        TexFile.TextureFormat.B8G8R8A8 => (87u, 0),
        _ => (0u, 0),
    };

    internal static uint Levels(TexFile tex, uint side, Span<byte> to, uint* words)
    {
        int w = tex.Header.Width, h = tex.Header.Height, levels = Math.Max(tex.Header.MipCount, 1);
        if (w < 1 || h < 1 || (tex.Header.Type & TexFile.Attribute.TextureType2D) == 0) return 3u;
        words[9] = (uint)w; words[10] = (uint)h;
        var (dxgi, block) = Kind(tex.Header.Format);
        var first = 0;
        while (first < levels - 1 && Math.Max(w >> first, h >> first) > side && (block == 0 || Math.Min(w >> (first + 1), h >> (first + 1)) >= 4)) first++;
        int tw = Math.Max(w >> first, 1), th = Math.Max(h >> first, 1);
        if (dxgi == 0u || (block != 0 && ((tw & 3) != 0 || (th & 3) != 0)) || Math.Max(tw, th) > MostSide ||
            (levels - first == 1 && Math.Max(tw, th) > 16)) return Converted(tex, side, to, words);
        long at = 0;
        var n = 0;
        for (var l = first; l < levels; l++)
        {
            var s = tex.SliceSpan(l, 0, out var size, out _, out _);
            if (at + size > to.Length) { if (n == 0) return 4u; break; }
            s[..size].CopyTo(to[(int)at..]);
            at += size;
            n++;
        }
        words[1] = dxgi; words[2] = (uint)tw; words[3] = (uint)th; words[4] = (uint)n; words[5] = (uint)at;
        return 0u;
    }

    private static uint Converted(TexFile tex, uint side, Span<byte> to, uint* words)
    {
        var levels = Math.Max(tex.Header.MipCount, 1);
        var l = 0;
        while (l < levels - 1 && Math.Max(tex.Header.Width >> (l + 1), tex.Header.Height >> (l + 1)) >= side) l++;
        var buf = tex.TextureBuffer.Filter(l, 0, TexFile.TextureFormat.B8G8R8A8);
        int w = buf.Width, h = buf.Height;
        var px = buf.RawData;
        if (w < 1 || h < 1 || px.Length < w * h * 4) return 3u;
        var cur = new byte[w * h * 4];
        Array.Copy(px, cur, cur.Length);
        while (Math.Max(w, h) > side) cur = Half(cur, ref w, ref h);
        words[1] = 87u; words[2] = (uint)w; words[3] = (uint)h;
        long at = 0;
        var n = 0u;
        while (true)
        {
            if (at + cur.Length > to.Length) { if (n == 0u) return 4u; break; }
            cur.CopyTo(to[(int)at..]);
            at += cur.Length;
            n++;
            if (w == 1 && h == 1) break;
            cur = Half(cur, ref w, ref h);
        }
        words[4] = n; words[5] = (uint)at;
        return 0u;
    }

    internal static byte[] Half(byte[] a, ref int w, ref int h)
    {
        int nw = Math.Max(w / 2, 1), nh = Math.Max(h / 2, 1);
        var o = new byte[nw * nh * 4];
        for (var y = 0; y < nh; y++)
            for (var x = 0; x < nw; x++)
            {
                int x0 = Math.Min(x * 2, w - 1), x1 = Math.Min(x * 2 + 1, w - 1), y0 = Math.Min(y * 2, h - 1), y1 = Math.Min(y * 2 + 1, h - 1);
                for (var c = 0; c < 4; c++)
                    o[(y * nw + x) * 4 + c] = (byte)((a[(y0 * w + x0) * 4 + c] + a[(y0 * w + x1) * 4 + c] + a[(y1 * w + x0) * 4 + c] + a[(y1 * w + x1) * 4 + c] + 2) / 4);
            }
        w = nw; h = nh;
        return o;
    }
}
