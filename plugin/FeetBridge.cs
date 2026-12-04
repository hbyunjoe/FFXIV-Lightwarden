using System.IO.MemoryMappedFiles;

namespace Lightwarden;

// (plugin 0.99.4, add-on 0.99.9.5) The ground from the screen: the plugin's batches of query points and the add-on's answers, in this
// shared memory (feet.hpp, must match): Local\Lightwarden.Feet.v1, 65536 bytes, made here (the add-on opens it).
//   written by the plugin: 0 magic 'LWFT', 4 version 1, 8 its sequence (odd while it writes), 12 flags (bit 0 heights wanted),
//     16 its tick (Environment.TickCount64 at its last write; 0 when it goes), 24 the batch's id (not 0), 28 the batch's queries (at
//     most 2048); 1024 the queries: four floats each (x, z, the top and the bottom of the range; world, m)
//   written by the add-on, its own sequence at 64: 68 status (bit 0 the request seen, 1 the shader ready, 2 it failed to compile,
//     3 its buffers couldn't be made, 4 an answer read back this second, 5 no velocity pass with the depth and the camera this second,
//     6 the camera bound at an offset, 7 always (0: no add-on 0.99.9.5), 8 dynamic resolution this second, 9 the scene's viewport not
//     at its depth's corner (nothing answered), 10 the characters' mask used in the newest answer), 72 the batch id answered, 76 its
//     queries, 80 the add-on's frame it was made in, 84 frames from making to reading, 88 the add-on's frame now, 92 answers written,
//     96 the answer's flags (bit 0 the characters' mask used); 33792 the answers: two floats each (the height, world m; how: 1 found,
//     0 nothing in the range, -1 off screen, -2 hidden)
// An answer more than 30 of the add-on's frames older than its frame now isn't new (one left from before a pause or a reload).
// Made only once heights are first wanted.
internal sealed unsafe class FeetBridge : IDisposable
{
    public const string MappingName = @"Local\Lightwarden.Feet.v1";
    private const uint Magic = 0x5446574C;   // 'LWFT'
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

    /// <summary>The add-on's newest answer, if it's one not read yet: its batch id and its count, the answers (height, how) into
    /// `into` (two floats each; whole or not at all).</summary>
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
            if (Volatile.Read(ref *seqPtr) != s1) continue;   // torn: again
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
        view = null;
        file?.Dispose();
        file = null;
    }
}
