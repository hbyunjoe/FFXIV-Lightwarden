using System.IO.MemoryMappedFiles;

namespace Lightwarden;

// (plugin 0.99.1, add-on 0.99.9) The director's depth map: the plugin asks for it and the add-on reads the frame's depth back into
// this shared memory (dmap.hpp, must match): Local\Lightwarden.Depth.v1, 16384 bytes, made here (the add-on opens it).
//   written by the plugin: 0 magic 'LWDM', 4 version 1, 8 its sequence (odd while it writes), 12 flags (bit 0 a map wanted),
//     16 its tick (Environment.TickCount64 at its last write; 0 when it goes);
//   written by the add-on, its own sequence at 64: 68 status (bit 0 the request seen, 1 the shader ready, 2 it failed to compile,
//     3 its textures couldn't be made, 4 a map read back this second, 5 no velocity pass with the depth and the camera this second,
//     6 the game's camera bound at an offset, 7 always, 8 (review) dynamic resolution this second (the map from the part drawn),
//     9 the scene's viewport not at its depth's corner (no map)), 72 maps written, 76 the add-on's frame of the map, 80 tiles across,
//     84 tiles down, 88 / 92 the depth's size (px; the part drawn), 96-143 the camera's rows 3-5 (view -> world), 144-151 the half
//     field of view's tangents, 152 frames from the map's making to its reading, 156 (review) the add-on's frame now; 256 the map
//     (tiles across x down, two floats each: the nearest and the farthest surface in metres along the view, 0 0 nothing drawn).
// (review) A map more than 30 of the add-on's frames older than its frame now isn't new: one left in the memory from before a pause
// or a reload (the last ones in flight when the plugin stopped asking were still written).
// Made only once a map is first wanted, so the add-on doesn't open it for nothing.
internal sealed unsafe class DepthBridge : IDisposable
{
    public const string MappingName = @"Local\Lightwarden.Depth.v1";
    private const uint Magic = 0x4D44574C;   // 'LWDM'
    private const int Size = 16384;
    private const int MaxTiles = (Size - 256) / 8;
    private const uint MaxFramesOld = 30;

    private MemoryMappedFile? file;
    private MemoryMappedViewAccessor? view;
    private byte* ptr;
    private bool failed;
    private uint lastNumber;
    private readonly DepthMap scratch = new();   // read into first, so a torn read never reaches the director

    /// <summary>The add-on's status word (0: nothing from an add-on 0.99.9 yet).</summary>
    public uint Status { get; private set; }
    /// <summary>(review) How many of the add-on's frames behind its frame now the newest map in the memory is.</summary>
    public uint FramesOld { get; private set; }
    public bool Open => ptr != null;

    private bool Ensure()
    {
        if (ptr != null) return true;
        if (failed) return false;
        try
        {
            file = MemoryMappedFile.CreateOrOpen(MappingName, Size, MemoryMappedFileAccess.ReadWrite);
            view = file.CreateViewAccessor(0, Size, MemoryMappedFileAccess.ReadWrite);
            byte* p = null;
            view.SafeMemoryMappedViewHandle.AcquirePointer(ref p);
            ptr = p;
            *(uint*)(ptr + 0) = Magic;
            *(uint*)(ptr + 4) = 1;
            return true;
        }
        catch
        {
            failed = true;
            return false;
        }
    }

    /// <summary>Once a frame: whether a map is wanted (the mapping is made the first time one is).</summary>
    public void Publish(bool wanted)
    {
        if (ptr == null && !wanted) return;
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + 8);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)(ptr + 12) = wanted ? 1u : 0u;
        *(ulong*)(ptr + 16) = (ulong)Environment.TickCount64;
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    /// <summary>The add-on's newest map into `into` (whole or not at all); true when it's a new one.</summary>
    public bool TryRead(DepthMap into)
    {
        if (ptr == null) return false;
        var seqPtr = (uint*)(ptr + 64);
        Span<float> cam = stackalloc float[14];
        for (var attempt = 0; attempt < 4; ++attempt)
        {
            var s1 = Volatile.Read(ref *seqPtr);
            if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
            Thread.MemoryBarrier();
            var status = *(uint*)(ptr + 68);
            var number = *(uint*)(ptr + 72);
            var w = (int)*(uint*)(ptr + 80);
            var h = (int)*(uint*)(ptr + 84);
            var sw = (int)*(uint*)(ptr + 88);
            var sh = (int)*(uint*)(ptr + 92);
            var age = (int)*(uint*)(ptr + 152);
            var mapFrame = *(uint*)(ptr + 76);
            var frameNow = *(uint*)(ptr + 156);
            for (var k = 0; k < 14; k++) cam[k] = *(float*)(ptr + 96 + k * 4);
            var old = unchecked(frameNow - mapFrame);
            var fresh = number != 0 && number != lastNumber && w > 0 && h > 0 && w * h <= MaxTiles && old <= MaxFramesOld;
            if (fresh)
            {
                scratch.Resize(w, h);
                var src = (float*)(ptr + 256);
                for (var t = 0; t < w * h; t++) { scratch.Min[t] = src[2 * t]; scratch.Max[t] = src[2 * t + 1]; }
            }
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) != s1) continue;   // torn: again
            Status = status; FramesOld = old;
            if (!fresh) return false;
            // a map with a bad number in it (it shouldn't happen) is no map
            for (var t = 0; t < w * h; t++)
                if (!float.IsFinite(scratch.Min[t]) || !float.IsFinite(scratch.Max[t])) return false;
            scratch.Number = number; scratch.ScreenW = sw; scratch.ScreenH = sh; scratch.Age = age;
            scratch.SetCamera(cam[..12], cam[12], cam[13]);
            into.CopyFrom(scratch);
            lastNumber = number;
            return true;
        }
        return false;
    }

    public void Dispose()
    {
        if (ptr != null)
        {
            // gone: the add-on stops at its next frame
            var seqPtr = (uint*)(ptr + 8);
            var seq = Volatile.Read(ref *seqPtr);
            if ((seq & 1u) != 0) seq++;
            Volatile.Write(ref *seqPtr, seq + 1);
            Thread.MemoryBarrier();
            *(uint*)(ptr + 12) = 0;
            *(ulong*)(ptr + 16) = 0;
            Thread.MemoryBarrier();
            Volatile.Write(ref *seqPtr, seq + 2);
            view?.SafeMemoryMappedViewHandle.ReleasePointer();
            ptr = null;
        }
        view?.Dispose();
        file?.Dispose();
    }
}
