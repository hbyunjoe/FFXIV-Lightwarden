using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Lightwarden;

// (plugin 0.85, add-on 0.90) .cube LUTs for Lightwarden_Grade.fx. The files in the game folder's "Lightwarden LUTs" folder are
// parsed here and written into Local\Lightwarden.LUTs.v1 (must match the add-on's lut.hpp): a 64-byte header (magic 'LWLU',
// version, per slot a sequence (odd while written) and the LUT's size n, 0 for none), then each slot's texels at
// 4096 + slot x SlotBytes, in the strip layout the effect reads (n^2 x n half-float RGBA: red across a tile, green down, blue
// picking the tile). The add-on uploads a slot when its sequence changes.
internal sealed unsafe class LutBridge : IDisposable
{
    public const string MappingName = @"Local\Lightwarden.LUTs.v1";
    private const uint Magic = 0x554C574C; // 'LWLU'
    private const uint Version = 1;
    private const int MaxN = 65;
    private const int SlotBytes = MaxN * MaxN * MaxN * 8;
    private const int HeaderBytes = 4096;
    private const int Size = HeaderBytes + 2 * SlotBytes;

    private MemoryMappedFile? file;
    private MemoryMappedViewAccessor? view;
    private byte* ptr;
    private readonly object writeLock = new();
    private readonly int[] wanted = new int[2];   // the newest request per slot (an older load in flight gives way)
    // (plugin 1.167.1, second audit LW-01) set by Dispose under writeLock: a load still parsing when the plugin unloads must not
    // write into the view Dispose released (the copy would fault) nor open the mapping again (it would never be closed)
    private volatile bool closing;
    private const long MaxFileBytes = 64L << 20;   // (1.167.1, LW-02) a 65^3 .cube is about 9 MB of text; anything past 64 MB isn't one

    public readonly string[] Status = { "", "" };   // per slot: what's loaded, or why not

    public static string Folder
    {
        get
        {
            try
            {
                var exe = Process.GetCurrentProcess().MainModule?.FileName;
                var dir = exe != null ? Path.GetDirectoryName(exe) : null;
                if (!string.IsNullOrEmpty(dir)) return Path.Combine(dir, "Lightwarden LUTs");
            }
            catch { /* fall through */ }
            return Path.Combine(AppContext.BaseDirectory, "Lightwarden LUTs");
        }
    }


    public static void OpenFolder()
    {
        try
        {
            var f = Folder;
            Directory.CreateDirectory(f);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{f}\"") { UseShellExecute = true });
        }
        catch { /* nothing to do */ }
    }

    private bool Ensure()
    {
        if (closing) return false;   // (1.167.1) never reopened once the plugin is unloading
        if (ptr != null) return true;
        file = MemoryMappedFile.CreateOrOpen(MappingName, Size, MemoryMappedFileAccess.ReadWrite);
        view = file.CreateViewAccessor(0, Size, MemoryMappedFileAccess.ReadWrite);
        byte* p = null;
        view.SafeMemoryMappedViewHandle.AcquirePointer(ref p);
        ptr = p;
        *(uint*)(ptr + 0) = Magic;
        *(uint*)(ptr + 4) = Version;
        return true;
    }

    // load a slot from a file in the folder (empty: none), parsed off the game's thread
    public void Load(int slot, string name)
    {
        if (slot < 0 || slot > 1 || closing) return;
        var ticket = Interlocked.Increment(ref wanted[slot]);
        if (string.IsNullOrEmpty(name)) { Write(slot, 0, null, ticket); Status[slot] = ""; return; }
        Status[slot] = $"Loading {name}...";
        var path = Path.Combine(Folder, name);
        Task.Run(() =>
        {
            try
            {
                var (n, texels, title, error) = Parse(path);
                if (error != null) { if (Volatile.Read(ref wanted[slot]) == ticket) { Status[slot] = $"{name}: {error}"; Write(slot, 0, null, ticket); } return; }
                if (Write(slot, n, texels, ticket))
                    Status[slot] = $"{(string.IsNullOrWhiteSpace(title) ? name : title)} ({n}x{n}x{n})";
            }
            catch (Exception e) { Status[slot] = $"{name}: {e.Message}"; }
        });
    }

    private bool Write(int slot, int n, byte[]? texels, int ticket)
    {
        lock (writeLock)
        {
            if (closing) return false;   // (1.167.1) the plugin is unloading: Dispose has the view (or is about to release it)
            if (Volatile.Read(ref wanted[slot]) != ticket) return false;   // a newer request came in
            if (!Ensure()) return false;
            var seqPtr = (uint*)(ptr + 8 + 4 * slot);
            var seq = Volatile.Read(ref *seqPtr);
            if ((seq & 1u) != 0) seq++;
            Volatile.Write(ref *seqPtr, seq + 1);   // odd: being written
            Thread.MemoryBarrier();
            if (n > 0 && texels != null)
                fixed (byte* src = texels) Buffer.MemoryCopy(src, ptr + HeaderBytes + (long)slot * SlotBytes, SlotBytes, texels.Length);
            *(uint*)(ptr + 16 + 4 * slot) = (uint)n;
            Thread.MemoryBarrier();
            Volatile.Write(ref *seqPtr, seq + 2);   // even: done
            return true;
        }
    }

    // a .cube file (Adobe / Resolve 3D LUT) into strip texels: n, the texels, its title, or an error
    public static (int n, byte[]? texels, string title, string? error) Parse(string path)
    {
        int n = 0;
        var title = "";
        // (1.167.1, LW-02) a file far past any .cube's size is refused before it's read
        if (new FileInfo(path).Length > MaxFileBytes) return (0, null, title, $"a file over {MaxFileBytes >> 20} MB (not a .cube LUT)");
        var vals = new List<float>(65 * 65 * 65 * 3);
        foreach (var raw in File.ReadLines(path))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] == '#') continue;
            var c = line[0];
            if (char.IsDigit(c) || c == '-' || c == '.' || c == '+')
            {
                var parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 3) return (0, null, title, "a data line without three numbers");
                // (1.167.1, LW-02) the entries are counted as they're read: never more than the size says (or the largest size, before
                // LUT_3D_SIZE is seen), so a broken file can't grow the list without end
                var cap = (n >= 2 && n <= MaxN ? n * n * n : MaxN * MaxN * MaxN) * 3;
                if (vals.Count + 3 > cap)
                    return (0, null, title, n >= 2 && n <= MaxN ? $"more entries than LUT_3D_SIZE {n} holds" : $"more entries than a {MaxN}^3 LUT holds");
                for (var k = 0; k < 3; k++)
                {
                    if (!float.TryParse(parts[k], NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) return (0, null, title, "a number it can't read");
                    // (1.167.1, LW-02) NaN, infinities and values past half-float's range would become NaN or infinite texels
                    if (!float.IsFinite(v) || MathF.Abs(v) > 65504f) return (0, null, title, "a value that isn't a usable number (NaN, infinite, or past 65504)");
                    vals.Add(v);
                }
                continue;
            }
            var sp = line.IndexOfAny(new[] { ' ', '\t' });
            var key = (sp < 0 ? line : line[..sp]).ToUpperInvariant();
            var rest = sp < 0 ? "" : line[(sp + 1)..].Trim();
            switch (key)
            {
                case "TITLE": title = rest.Trim('"'); break;
                case "LUT_3D_SIZE":
                    if (!int.TryParse(rest, NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) return (0, null, title, "a size it can't read");
                    break;
                case "LUT_1D_SIZE": return (0, null, title, "a 1D LUT (only 3D LUTs are supported)");
                case "DOMAIN_MIN":
                case "DOMAIN_MAX":
                case "LUT_3D_INPUT_RANGE":
                {
                    var p = rest.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                        .Select(s => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var f) ? f : float.NaN).ToArray();
                    var want = key == "DOMAIN_MIN" ? 0f : 1f;
                    // (1.167.1, LW-02) DOMAIN_MIN and DOMAIN_MAX need their three numbers (an empty line passed All() before)
                    var ok = key == "LUT_3D_INPUT_RANGE" ? p.Length == 2 && p[0] == 0f && p[1] == 1f : p.Length == 3 && p.All(f => f == want);
                    if (!ok) return (0, null, title, "an input range other than 0-1 (not supported)");
                    break;
                }
                default: break;   // other keywords: ignored
            }
        }
        if (n < 2 || n > MaxN) return (0, null, title, n == 0 ? "no LUT_3D_SIZE" : $"size {n} (2-{MaxN} supported)");
        if (vals.Count != n * n * n * 3) return (0, null, title, $"{vals.Count / 3} entries, {n * n * n} expected");
        var texels = new byte[n * n * n * 8];
        var row = n * n;
        fixed (byte* dst = texels)
        {
            var h = (ushort*)dst;
            for (var b = 0; b < n; b++)
                for (var g = 0; g < n; g++)
                    for (var r = 0; r < n; r++)
                    {
                        var i = (r + g * n + b * n * n) * 3;   // the file: red fastest, then green, then blue
                        var o = (g * row + b * n + r) * 4;      // the strip: x = blue's tile + red, y = green
                        h[o + 0] = BitConverter.HalfToUInt16Bits((Half)vals[i + 0]);
                        h[o + 1] = BitConverter.HalfToUInt16Bits((Half)vals[i + 1]);
                        h[o + 2] = BitConverter.HalfToUInt16Bits((Half)vals[i + 2]);
                        h[o + 3] = BitConverter.HalfToUInt16Bits((Half)1f);
                    }
        }
        return (n, texels, title, null);
    }

    // (1.167.1, LW-01) under the write lock, so a load's copy in progress finishes first and every later one sees closing
    public void Dispose()
    {
        lock (writeLock)
        {
            closing = true;
            try
            {
                if (ptr != null) { view?.SafeMemoryMappedViewHandle.ReleasePointer(); ptr = null; }
                view?.Dispose(); view = null;
                file?.Dispose(); file = null;
            }
            catch { /* unloading */ }
        }
    }
}
