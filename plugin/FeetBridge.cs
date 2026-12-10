using System.IO.MemoryMappedFiles;

namespace Lightwarden;

internal sealed unsafe class FeetBridge : IDisposable
{
    public const string MappingName = @"Local\Lightwarden.Feet.v1";
    private const uint Magic = 0x5446574C;
    private const int Size = 65536;
    public const int MaxQueries = 2048;
    private const int OffQueries = 1024, OffAnswers = 1024 + MaxQueries * 16;
    private const uint MaxFramesOld = 30;

    private MemoryMappedFile? file;
    private MemoryMappedViewAccessor? view;
    private byte* ptr;
    private bool failed;
    private uint lastAnswers;

    /// <summary>The add-on's status word (0: nothing from an add-on 0.99.9.5 yet).</summary>
    public uint Status { get; private set; }
    public bool Open => ptr != null;
    /// <summary>The newest answer's flags (bit 0: the characters' mask used for it).</summary>
    public uint AnswerFlags { get; private set; }
    public uint FramesOld { get; private set; }
    public long AnswersRead { get; private set; }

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

    /// <summary>Once a frame: whether heights are wanted, and (batch not 0) a new batch of queries (x, z, top, bottom each).</summary>
    public void Write(bool wanted, uint batch, ReadOnlySpan<float> queries)
    {
        if (ptr == null && !wanted) return;
        if (!Ensure()) return;
        var count = Math.Min(queries.Length / 4, MaxQueries);
        var seqPtr = (uint*)(ptr + 8);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)(ptr + 12) = wanted ? 1u : 0u;
        *(ulong*)(ptr + 16) = (ulong)Environment.TickCount64;
        if (wanted && batch != 0 && count > 0)
        {
            var dst = (float*)(ptr + OffQueries);
            for (var i = 0; i < count * 4; i++) dst[i] = queries[i];
            *(uint*)(ptr + 24) = batch;
            *(uint*)(ptr + 28) = (uint)count;
        }
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    /// <summary>The add-on's newest answer, if it's one not read yet.</summary>
    public bool TryRead(out uint batch, out int count, Span<float> into)
    {
        batch = 0; count = 0;
        if (ptr == null) return false;
        var seqPtr = (uint*)(ptr + 64);
        for (var attempt = 0; attempt < 4; ++attempt)
        {
            var s1 = Volatile.Read(ref *seqPtr);
            if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
            Thread.MemoryBarrier();
            var status = *(uint*)(ptr + 68);
            var b = *(uint*)(ptr + 72);
            var n = (int)*(uint*)(ptr + 76);
            var made = *(uint*)(ptr + 80);
            var now = *(uint*)(ptr + 88);
            var answers = *(uint*)(ptr + 92);
            var flags = *(uint*)(ptr + 96);
            var old = unchecked(now - made);
            var fresh = answers != 0 && answers != lastAnswers && b != 0 && n > 0 && n <= MaxQueries && n * 2 <= into.Length && old <= MaxFramesOld;
            if (fresh)
            {
                var src = (float*)(ptr + OffAnswers);
                for (var i = 0; i < n * 2; i++) into[i] = src[i];
            }
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) != s1) continue;
            Status = status; FramesOld = old;
            if (!fresh) return false;
            lastAnswers = answers;
            AnswerFlags = flags;
            AnswersRead++;
            batch = b; count = n;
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
        view = null;
        file?.Dispose();
        file = null;
    }
}
