using System.IO.MemoryMappedFiles;

namespace Lightwarden;

internal sealed unsafe class DepthBridge : IDisposable
{
    public const string MappingName = @"Local\Lightwarden.Depth.v1";
    private const uint Magic = 0x4D44574C;
    private const int Size = 16384;
    private const int MaxTiles = (Size - 256) / 8;
    private const uint MaxFramesOld = 30;

    private MemoryMappedFile? file;
    private MemoryMappedViewAccessor? view;
    private byte* ptr;
    private bool failed;
    private uint lastNumber;
    private readonly DepthMap scratch = new();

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
            if (Volatile.Read(ref *seqPtr) != s1) continue;
            Status = status; FramesOld = old;
            if (!fresh) return false;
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
