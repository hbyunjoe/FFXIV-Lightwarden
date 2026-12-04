using System;
using System.Collections.Generic;
using System.IO.MemoryMappedFiles;
using System.Text;
using System.Threading;

namespace Lightwarden;

// (plugin 1.117, add-on 1.116) What a game patch broke, the shader side: the reader of the add-on's patch_watch.hpp report. Its own named
// shared memory, Local\Lightwarden.PatchWatch.v1 (must match patch_watch.hpp), made by whichever side opens it first. The add-on watches
// every shader the game makes from the game's start and, once every 2 s, writes for each feature whether the game shaders it needs
// were made, are still to come (their package hasn't loaded yet), or were never made though their package loaded (probably changed by
// a patch). The plugin's only write: its word at 16 (bit 0: the watch is off).
internal sealed unsafe class PatchWatch : IDisposable
{
    public const string MappingName = @"Local\Lightwarden.PatchWatch.v1";
    public const uint Magic = 0x5750574C;   // 'LWPW'
    public const uint Version = 1;
    public const uint AddonMinor = 216;     // the add-on that writes it (1.116)
    private const int Size = 65536;
    private const int HMagic = 0, HVersion = 4, HAddonMinor = 8, HSeq = 12, HPluginFlags = 16, HStatus = 20, HNFeatures = 24, HNGroups = 28,
        HNIds = 32, HUptime = 36, HMade = 40, HKnown = 44, HShaped = 48, HSettle = 52, HFeat = 56, HId = 72, HGroupsLoaded = 92, HUpdates = 96, HIdMissing = 100,
        HGame = 128, HExeSha = 160, HIndexSha = 240, HMadeOn = 320, OFeatures = 512, FeatBytes = 32, OGroups = 2560, GroupBytes = 16,
        OIds = 4608, IdBytes = 16, OStrings = 32768;
    public const uint StWritten = 1, StOff = 2, StStrings = 4;

    // a named shader's state (patch_watch_core.hpp IdState) and a feature's (FeatState)
    public const byte IdSeen = 0, IdWaiting = 1, IdLoading = 2, IdChanged = 3, IdMoved = 4, IdMissing = 5;   // 5: the table says so (after a patch)
    public const byte FReady = 0, FWaiting = 1, FPart = 2, FBroken = 3;

    public sealed class Feature { public string Name = "", Files = ""; public byte State; public int Total, Seen, Waiting, Loading, Changed, Moved, Missing, FirstGroup; public uint FirstProblem; }
    public sealed class Group { public string Name = "", Where = ""; public bool Folder; public int Shaders; public uint LoadedAgo; public uint Recognised; public bool Loaded => LoadedAgo != 0xFFFFFFFF; }
    public sealed class Shader { public uint Id; public int Group; public byte State; public ulong Features; }
    public sealed class Snapshot
    {
        public uint Status, UptimeS, Made, Known, Shaped, SettleS, GroupsLoaded, Updates;
        public uint[] Feats = new uint[4], Ids = new uint[6];
        public string Game = "", ExeSha = "", IndexSha = "", MadeOn = "";
        public readonly List<Feature> Features = new();
        public readonly List<Group> Groups = new();
        public readonly List<Shader> Shaders = new();
        public long ReadAt;
        public double AgeS;    // since the add-on's report last changed (as the plugin saw it: from its first read, at least this)
        public bool Stale => AgeS > StaleS;
        public bool Off => (Status & StOff) != 0;
    }

    private MemoryMappedFile? file;
    private MemoryMappedViewAccessor? view;
    private byte* ptr;
    public string Error = "";
    private Snapshot? last;
    private uint lastUpdates = 0xFFFFFFFF;
    private long updatesSeenAt;
    public const double StaleS = 8.0;   // the add-on writes every 2 s: four missed writes (ReShade's effects not running, the add-on gone)

    public bool Ensure()
    {
        if (ptr != null) return true;
        try
        {
            file = MemoryMappedFile.CreateOrOpen(MappingName, Size, MemoryMappedFileAccess.ReadWrite);
            view = file.CreateViewAccessor(0, Size, MemoryMappedFileAccess.ReadWrite);
            byte* p = null;
            view.SafeMemoryMappedViewHandle.AcquirePointer(ref p);
            ptr = p;
            return true;
        }
        catch (Exception e) { Error = e.Message; return false; }
    }

    private uint R(int off) => Volatile.Read(ref *(uint*)(ptr + off));
    private ushort R16(int off) => *(ushort*)(ptr + off);
    private string Str(int off, int cap)
    {
        var n = 0;
        while (n < cap && ptr[off + n] != 0) n++;
        return Encoding.UTF8.GetString(ptr + off, n);
    }
    private string Name(ushort at) => at == 0xFFFF ? "?" : Str(OStrings + at, Size - OStrings - at);

    /// <summary>The plugin's switch, for the add-on (it stops looking at new shaders when off).</summary>
    public void SetOff(bool off)
    {
        if (!Ensure()) return;
        Volatile.Write(ref *(uint*)(ptr + HPluginFlags), off ? 1u : 0u);
    }

    /// <summary>The add-on's report as it is now (null: no add-on 1.116 has written it yet). Read at most twice a second.</summary>
    public Snapshot? Read()
    {
        if (last != null && Environment.TickCount64 - last.ReadAt < 500) return last;
        if (!Ensure()) return null;
        for (var attempt = 0; attempt < 4; attempt++)
        {
            var s0 = R(HSeq);
            if ((s0 & 1) != 0) { Thread.Yield(); continue; }
            if (R(HMagic) != Magic || R(HVersion) != Version || R(HAddonMinor) < AddonMinor) return null;
            var s = new Snapshot { ReadAt = Environment.TickCount64 };
            s.Status = R(HStatus); s.UptimeS = R(HUptime); s.Made = R(HMade); s.Known = R(HKnown); s.Shaped = R(HShaped); s.SettleS = R(HSettle);
            for (var k = 0; k < 4; k++) s.Feats[k] = R(HFeat + 4 * k);
            for (var k = 0; k < 5; k++) s.Ids[k] = R(HId + 4 * k);
            s.Ids[IdMissing] = R(HIdMissing);
            s.GroupsLoaded = R(HGroupsLoaded); s.Updates = R(HUpdates);
            s.Game = Str(HGame, 32); s.ExeSha = Str(HExeSha, 80); s.IndexSha = Str(HIndexSha, 80); s.MadeOn = Str(HMadeOn, 16);
            var nf = (int)Math.Min(R(HNFeatures), 64u); var ng = (int)Math.Min(R(HNGroups), 128u); var ni = (int)Math.Min(R(HNIds), 1536u);
            for (var f = 0; f < nf; f++)
            {
                var o = OFeatures + FeatBytes * f;
                s.Features.Add(new Feature
                {
                    State = ptr[o], Total = R16(o + 2), Seen = R16(o + 4), Waiting = R16(o + 6), Loading = R16(o + 8), Changed = R16(o + 10),
                    Moved = R16(o + 12), Missing = R16(o + 24), FirstGroup = R16(o + 14), FirstProblem = R(o + 16), Name = Name(R16(o + 20)), Files = Name(R16(o + 22)),
                });
            }
            for (var g = 0; g < ng; g++)
            {
                var o = OGroups + GroupBytes * g;
                s.Groups.Add(new Group { LoadedAgo = R(o), Recognised = R(o + 4), Name = Name(R16(o + 8)), Where = Name(R16(o + 10)), Folder = ptr[o + 12] != 0, Shaders = R16(o + 14) });
            }
            for (var i = 0; i < ni; i++)
            {
                var o = OIds + IdBytes * i;
                s.Shaders.Add(new Shader { Id = R(o), Group = R16(o + 4), State = ptr[o + 6], Features = *(ulong*)(ptr + o + 8) });
            }
            Thread.MemoryBarrier();
            if (R(HSeq) != s0) continue;
            // (review 4) the report's age: when its write count last changed
            if (s.Updates != lastUpdates) { lastUpdates = s.Updates; updatesSeenAt = s.ReadAt; }
            s.AgeS = (s.ReadAt - updatesSeenAt) / 1000.0;
            last = s;
            return s;
        }
        return last;
    }

    public void Dispose()
    {
        if (ptr != null) { view?.SafeMemoryMappedViewHandle.ReleasePointer(); ptr = null; }
        view?.Dispose(); file?.Dispose();
    }
}
