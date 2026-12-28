using System;
using System.Diagnostics;
using System.Globalization;
using System.IO.MemoryMappedFiles;
using System.Numerics;
using System.Threading;
using SceneCameraManager = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.CameraManager;

namespace Lightwarden;

internal sealed unsafe class RtMoves : IDisposable
{
    private const string MappingName = @"Local\Lightwarden.RTMoves.v1";
    private const uint Magic = 0x314D524Cu, Version = 1u;
    private const int HeadSize = 64, EntrySize = 56, Most = LampBake.ZoneMovesMost, SlotSize = HeadSize + EntrySize * Most;
    private const int Slots = 4;

    private MemoryMappedFile? file;
    private MemoryMappedViewAccessor? view;
    private byte* ptr;
    private bool failed, closed, sent;
    private uint no;
    private int count;
    private float ms = -1f;

    /// <summary>Once a frame (Plugin.RtFrame, the framework thread, before the game's own frame).</summary>
    public void Frame(LampBake? zone)
    {
        if (zone == null)
        {
            if (sent && ptr != null) Write(null, new Vector3(float.NaN));
            sent = false; ms = -1f; count = 0;
            return;
        }
        if (!Ensure()) return;
        var t0 = Stopwatch.GetTimestamp();
        var cams = SceneCameraManager.Instance();
        var cam = new Vector3(float.NaN);
        if (cams != null && cams->CurrentCamera != null) cam = cams->CurrentCamera->Object.Position;
        Write(zone, cam);
        sent = true;
        var took = (float)Stopwatch.GetElapsedTime(t0).TotalMilliseconds;
        ms = ms < 0f ? took : ms * 0.95f + took * 0.05f;
    }

    /// <summary>The tab's line.</summary>
    public string Line() => failed ? "  Where they are: the shared block couldn't be made."
        : string.Format(CultureInfo.InvariantCulture, "  Where they are: {0} read each frame, whatever list the add-on has; {1:0.000} ms.", count, Math.Max(ms, 0f));

    private void Write(LampBake? zone, Vector3 cam)
    {
        var p = ptr + SlotSize * (int)(++no % Slots);
        var seqPtr = (uint*)(p + 8);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        try { count = zone == null ? 0 : zone.ZoneMovingPoses(new Span<byte>(p + HeadSize, EntrySize * Most)); }
        catch { count = 0; }
        *(uint*)(p + 12) = (uint)count; *(uint*)(p + 16) = no;
        *(Vector3*)(p + 20) = cam;
        *(double*)(p + 32) = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
        *(uint*)p = Magic; *(uint*)(p + 4) = Version;
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    private bool Ensure()
    {
        if (ptr != null) return true;
        if (failed || closed) return false;
        try
        {
            file = MemoryMappedFile.CreateOrOpen(MappingName, SlotSize * Slots, MemoryMappedFileAccess.ReadWrite);
            view = file.CreateViewAccessor(0, SlotSize * Slots, MemoryMappedFileAccess.ReadWrite);
            byte* p = null;
            view.SafeMemoryMappedViewHandle.AcquirePointer(ref p);
            ptr = p;
            for (var i = 0; i < Slots; i++) no = Math.Max(no, *(uint*)(ptr + SlotSize * i + 16));
            return true;
        }
        catch (Exception ex)
        {
            failed = true;
            Plugin.Log.Warning("Lightwarden: where the moving scenery is can't be sent to the add-on: " + ex.Message);
            Drop();
            return false;
        }
    }
    private void Drop()
    {
        if (ptr != null) { try { view?.SafeMemoryMappedViewHandle.ReleasePointer(); } catch { } }
        ptr = null;
        try { view?.Dispose(); } catch { }
        try { file?.Dispose(); } catch { }
        view = null; file = null;
    }
    public void Dispose()
    {
        if (ptr != null) Write(null, new Vector3(float.NaN));
        closed = true;
        Drop();
    }
}
