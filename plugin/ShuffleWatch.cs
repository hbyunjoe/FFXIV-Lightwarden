using System.Numerics;
using System.Runtime.InteropServices;
using FFXIVClientStructs.FFXIV.Client.Sound;
using FFXIVClientStructs.FFXIV.Client.System.Resource.Handle;

namespace Lightwarden;

internal sealed unsafe class ShuffleWatch
{
    private const int Slots = 256;
    private readonly record struct Entry(nint Handle, Vector3 At, uint Number, bool Player, bool Local, bool Positional, bool AutoRelease);
    private readonly Entry[] known = new Entry[Slots];
    private StepMatch match;
    internal StepBank? Recent => match.Recent;
    private bool baseline;
    private double nextPoll;
    private nint nameOffset;
    private bool sawSource, sawStep;
    private string? unmatched;
    private uint matchedNumber;
    private const string Waiting = "Checking your recent footsteps.";
    public bool Failed { get; private set; }
    public string Status { get; private set; } = "Run on level ground to match a step.";

    public void Reset()
    {
        if (!match.Tracking) return;
        match = default;
        baseline = false;
        nextPoll = 0;
    }

    public void Disable()
    {
        Reset();
        Failed = true;
        Status = "Step matching paused. Using manual settings.";
    }

    public StepBank? Update((int Epoch, bool Moving, bool Braking) window, Vector3 root, byte race, byte sex,
        double now, bool contact, StepSplash puddle, StepSplash shuffle)
    {
        if (Failed) return null;
        bool scan = match.Begin(window.Epoch, window.Moving, window.Braking, now, root);
        if (!match.Tracking)
        {
            baseline = false;
            return null;
        }
        if (match.Fresh)
        {
            baseline = false;
            sawSource = sawStep = false;
            unmatched = null;
            Status = Waiting;
            nextPoll = 0;
        }
        if (scan && (contact || now >= nextPoll))
        {
            nextPoll = now + .032;
            if (!baseline) Array.Clear(known);
            if (Poll(root, race, sex, now, puddle, shuffle, out var bank, out uint number))
            {
                if (baseline && bank is { } b)
                {
                    match.Heard(b, now, root);
                    matchedNumber = number;
                    Status = $"Heard your step   {b}   (cue {number})";
                }
                baseline = true;
            }
        }
        if (!contact) return null;
        var selected = match.Choose();
        Status = selected.HasValue ? $"Last stop matched   {selected}   (cue {matchedNumber})" :
            !baseline ? "Fallback used. Could not read the active sounds." :
            unmatched != null ? $"Fallback used. Skipped {unmatched}" :
            sawStep ? "Fallback used. The last step was too old or too far away." :
            sawSource ? "Fallback used. No recognized step file near you." :
            "Fallback used. No new player sound near your feet.";
        return selected;
    }

    private bool Poll(Vector3 root, byte race, byte sex, double now, StepSplash puddle,
        StepSplash shuffle, out StepBank? best, out uint number)
    {
        best = null;
        number = 0;
        var sm = SoundManager.Instance();
        if (sm == null || sm->Disabled || sm->SoundDataPool == null) return false;
        if (nameOffset == 0) nameOffset = Marshal.OffsetOf<ResourceHandle>(nameof(ResourceHandle.FileName));
        var pool = (nint)sm->SoundDataPool;
        int size = sizeof(SoundData);
        Span<ulong> seen = stackalloc ulong[4];
        seen.Clear();
        int score = 0;
        nint node = (nint)sm->ActiveSoundDataListHead;
        while (node != 0)
        {
            nuint offset = (nuint)(node - pool);
            if (offset >= (nuint)(size * Slots) || offset % (nuint)size != 0) return false;
            int i = (int)(offset / (nuint)size);
            ulong bit = 1UL << (i & 63);
            if ((seen[i >> 6] & bit) != 0) return false;
            seen[i >> 6] |= bit;
            var sd = (SoundData*)node;
            var slot = node;
            node = (nint)((ISoundData*)sd)->Next;
            nint handle = (nint)sd->SoundResourceHandle;
            if (handle == 0 || sd->IsLoadingSoundResource) { known[i] = default; continue; }
            var at = new Vector3(sd->PosX, sd->PosY, sd->PosZ);
            var entry = new Entry(handle, at, sd->SoundNumber, sd->VolumeCategory == SoundVolumeCategory.Player,
                sd->IsLocalPlayer, sd->IsPositional, sd->IsAutoReleaseEnabled);
            if (known[i] == entry) continue;
            known[i] = entry;
            if (!baseline || !entry.Player ||
                puddle.StartedHere(slot, now) || shuffle.StartedHere(slot, now)) continue;
            int rank = StepMatch.Score(at, root, entry.Player, entry.Local, entry.Positional);
            if (rank <= score && !(rank == 0 && entry.Local && score == 0)) continue;
            if (rank > 0) sawSource = true;
            string path = GameNames.Normalize(GameNames.SafeStdString(handle + nameOffset));
            if ((nint)sd->SoundResourceHandle != handle || sd->SoundNumber != entry.Number ||
                !path.StartsWith("sound/foot/", StringComparison.OrdinalIgnoreCase)) continue;
            if (rank == 0 || !entry.AutoRelease || entry.Number >= 4 ||
                !ShuffleSounds.TryMatch(path, race, sex, out var bank))
            {
                string reason = !entry.Positional ? "no position" : rank == 0 ? "too far" :
                    !entry.AutoRelease ? "persistent sound" : entry.Number >= 4 ? "other cue" : "unknown variant";
                var name = path.AsSpan(path.LastIndexOf('/') + 1);
                if (name.Length is > 0 and <= 48 && !name.ContainsAnyExcept("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789._-"))
                    unmatched = $"{name} (cue {entry.Number}, {reason}).";
                continue;
            }
            number = entry.Number;
            score = rank;
            best = bank;
        }
        for (int i = 0; i < Slots; ++i)
            if ((seen[i >> 6] & (1UL << (i & 63))) == 0) known[i] = default;
        if (best.HasValue) { sawStep = true; unmatched = null; }
        return true;
    }
}
