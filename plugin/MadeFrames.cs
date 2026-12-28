using System;
using System.IO.MemoryMappedFiles;
using System.Text;
using System.Threading;
using Dalamud.Bindings.ImGui;
using Dalamud.Utility;

namespace Lightwarden;

internal sealed unsafe class MadeFramesLink : IDisposable
{
    private const string MappingName = @"Local\Lightwarden.MadeFrames.v1";
    private const long Size = 4096;
    private const int OutAt = 512, TextMost = 1500;
    private const uint Magic = 0x464D574Cu, Version = 1u;
    internal const uint On = 1u, Low = 2u, Through = 4u, Layer = 8u, Movers = 16u, Free = 32u;

    private MemoryMappedFile? file;
    private MemoryMappedViewAccessor? view;
    private byte* ptr;
    private bool failed;
    public string Error { get; private set; } = "";
    public bool There => ptr != null;

    /// <summary>Once a frame while it is on, and after it was on once.</summary>
    public void Publish(uint flags, uint maker)
    {
        if (failed) return;
        if (ptr == null)
        {
            try
            {
                file = MemoryMappedFile.CreateOrOpen(MappingName, Size, MemoryMappedFileAccess.ReadWrite);
                view = file.CreateViewAccessor(0, Size, MemoryMappedFileAccess.ReadWrite);
                byte* p = null;
                view.SafeMemoryMappedViewHandle.AcquirePointer(ref p);
                ptr = p;
            }
            catch (Exception ex) { failed = true; Error = ex.Message; Close(); return; }
        }
        var seqPtr = (uint*)(ptr + 8);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)ptr = Magic; *(uint*)(ptr + 4) = Version; *(uint*)(ptr + 12) = flags;
        *(ulong*)(ptr + 16) = (ulong)Environment.TickCount64; *(uint*)(ptr + 24) = maker;
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }
    /// <summary>What the add-on says of it ("" none).</summary>
    public string Read(out uint presents, out uint state)
    {
        presents = state = 0u;
        if (ptr == null) return "";
        var o = ptr + OutAt;
        for (var k = 0; k < 4; k++)
        {
            var a = Volatile.Read(ref *(uint*)o);
            if (a == 0u || (a & 1u) != 0u) continue;
            presents = *(uint*)(o + 4); state = *(uint*)(o + 8);
            var n = (int)Math.Min(*(uint*)(o + 12), TextMost);
            var s = Encoding.UTF8.GetString(o + 16, n);
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *(uint*)o) == a) return s;
        }
        return "";
    }
    private void Close()
    {
        if (ptr != null) { try { view?.SafeMemoryMappedViewHandle.ReleasePointer(); } catch { } }
        ptr = null;
        try { view?.Dispose(); } catch { }
        try { file?.Dispose(); } catch { }
        view = null; file = null;
    }
    public void Dispose()
    {
        if (ptr != null) Publish(0u, 0u);
        Close();
    }
}

public sealed partial class Plugin
{
    internal const int MadeFramesAddon = 30941;
    internal readonly MadeFramesLink madeLink = new();
    internal int rtMadeKind = -1;
    internal int MadeKindNow => rtMadeKind is 0 or 1 ? rtMadeKind : Card.MakesFrames || Card.Vendor == 0u ? 0 : 1;
    internal ExtraSet MadeFiles => MadeKindNow == 1 ? ExtraSet.FsrFg : ExtraSet.Fg;
    private uint madePresents;
    private long madeLiveAt;
    private RtGuard? madeGuard;
    internal bool madeHeldBack;
    private int madeGuardSet;

    private void MadeGuardStart()
    {
        madeGuard = new RtGuard(System.IO.Path.Combine(PluginInterface.GetPluginConfigDirectory(), "framegeneration-start.txt"), LwData.Reports);
        if (!rtMade || !madeGuard.EndedBadly()) return;
        rtMade = false;
        madeHeldBack = true;
        Log.Warning("Lightwarden: frame generation starts off: the last game with it on ended badly before it had run for a minute, or lost the graphics card.");
    }
    private void MadeGuardTick(long now)
    {
        if (rtMade) madeHeldBack = false;
        var set = (rtMade ? 1 : 0) | (MadeKindNow == 1 ? 2 : 0) | (rtMadeLayer ? 4 : 0);
        MadeText(out var state);
        try { madeGuard?.Tick(rtMade && LwOn, set != madeGuardSet, (state & 1u) != 0u && Environment.TickCount64 - madeLiveAt < 2000, now); }
        catch (Exception ex)
        {
            madeGuard = null;
            Log.Warning(ex, "Lightwarden: framegeneration-start.txt couldn't be written; a start after a crash won't switch frame generation off.");
        }
        madeGuardSet = set;
    }

    private void MadeFrame()
    {
        var on = rtMade && LwOn && AddonMinorNow >= MadeFramesAddon && (!SweepRunning || rtMadeTried) && !(extras is { } x && Environment.TickCount64 - x.Came < 700);
        if (!on && !madeLink.There) return;
        madeLink.Publish((on ? MadeFramesLink.On : 0u) | (rtMadeLow ? MadeFramesLink.Low : 0u) | (rtMadeThrough ? MadeFramesLink.Through : 0u)
            | (rtMadeThrough && rtMadeLayer ? MadeFramesLink.Layer : 0u) | (rtMovers ? MadeFramesLink.Movers : 0u) | (rtMadeHeld ? 0u : MadeFramesLink.Free),
            MadeKindNow == 1 ? 1u : 0u);
    }
    private string MadeText(out uint state)
    {
        var s = madeLink.Read(out var presents, out state);
        var now = Environment.TickCount64;
        if (presents != madePresents) { madePresents = presents; madeLiveAt = now; }
        return now - madeLiveAt > 3000 ? "" : s;
    }

    private sealed partial class BridgeWindow
    {
        private static readonly string[] MadeKinds = { "What fits your card", "NVIDIA (DLSS)", "AMD (FSR)" };

        /// <summary>The Upscaling page's part, under the upscaler's own settings.</summary>
        internal static void DrawMadeFrames(Plugin p)
        {
            ImGui.Separator();
            var old = p.AddonMinorNow < MadeFramesAddon;
            ImGui.BeginDisabled(p.AddonMinorNow < RtMadeAddon);
            Ui.Checkbox("Frame Generation##made", ref p.rtMade);
            if (ImGui.IsItemHovered(RtGreyedToo)) Ui.Tip("One more frame is made between each two of the game's, and Lightwarden shows both evenly on a layer over the game's "
                + "window. It looks smoother, but the game answers no faster, and what you see is about half a frame older. It needs Borderless Windowed.\nCost: "
                + "NVIDIA's on an RTX 4090 at 3440 x 1440 about 5 ms of each of the game's own frames, 3 of them the frame itself, and 0.7 GB of video memory. "
                + "AMD's isn't measured yet.");
            if (p.madeHeldBack && !p.rtMade) WarnText("It starts off this time: the last game with it on ended badly, before it had run for a minute, or lost the "
                + "graphics card. Tick it to go on; the other switches are as they were.");
            if (p.rtMade)
            {
                ImGui.Indent();
                ImGui.BeginDisabled(old);
                var kind = p.rtMadeKind is 0 or 1 ? p.rtMadeKind + 1 : 0;
                ImGui.SetNextItemWidth(220f);
                if (Ui.Combo("Made by##made", ref kind, MadeKinds, MadeKinds.Length)) p.rtMadeKind = kind - 1;
                if (ImGui.IsItemHovered(RtGreyedToo)) Ui.Tip("NVIDIA's needs an RTX 40 card or newer, DLSS on in the game's settings, and Windows' hardware-accelerated GPU "
                    + "scheduling. AMD's runs on any card with any upscaler. Try both: NVIDIA's is a network, AMD's costs less.\nCost: see above.");
                ImGui.EndDisabled();
                if (!old) DrawExtra(p, p.MadeFiles, "made");
                Ui.Checkbox("Less delay: the driver's low latency mode##rtmadelow", ref p.rtMadeLow);
                if (ImGui.IsItemHovered(RtGreyedToo)) Ui.Tip("Asks NVIDIA's driver to let the game start each frame as late as it can, so your mouse and keys reach the "
                    + "screen sooner. It needs an NVIDIA card, whoever makes the frames.\nCost: maybe a few frames a second.");
                Ui.Checkbox("Limit frame rate to just under the refresh rate##rtmadeheld", ref p.rtMadeHeld);
                if (ImGui.IsItemHovered(RtGreyedToo)) Ui.Tip("Holds the game to a little under half of your screen's refresh rate while frames are made: 79 a "
                    + "second for a 165 Hz screen, so 157 shown. What goes over that tears or gets lost, and the rest comes unevenly.\nCost: none; where "
                    + "the game could run faster than that, it doesn't.");
                if (p.rtMadeHeld && p.AddonMinorNow < RtGroundAddon) ImGui.TextDisabled("(needs add-on 225)");
                Ui.Checkbox("What shows through the UI's windows moves too##rtmadethrough", ref p.rtMadeThrough);
                if (ImGui.IsItemHovered(RtGreyedToo)) Ui.Tip("The game shows through the chat box and other see-through windows. In the made frames that part "
                    + "moves with the game, while the text and the frame stay still. Off: every pixel of the UI stays as it was one frame before.\nCost: 59 MB of "
                    + "video memory at 3440 x 1440, and at a guess 0.05 ms.");
                Ui.Checkbox("Falling snow, blown sand and the weathers' grains move by themselves##rtmovers", ref p.rtMovers);
                if (ImGui.IsItemHovered(RtGreyedToo)) Ui.Tip("Whoever makes the frame is told how the scenery and people move, but knew nothing of Lightwarden's own "
                    + "flakes and grains, so it moved them along with whatever is behind them. Now it gets the way each one takes. Rain stays as it was: its "
                    + "streaks are too see-through.\nCost: at a guess 0.05 to 0.2 ms while there are any, and 18 MB of video memory.");
                if (p.rtMovers && p.AddonMinorNow < RtBehindAddon) ImGui.TextDisabled("(needs add-on 218)");
                ImGui.Unindent();
            }
            ImGui.EndDisabled();
            if (p.AddonMinorNow < RtMadeAddon) { ImGui.TextDisabled(p.NeedsAddon); return; }
            if (old)
            {
                if (p.rtMade && (!p.rtWorld || !p.rtMaster)) ImGui.TextDisabled("(with this add-on it needs path tracing on; from package 221 on it doesn't)");
                foreach (var l in p.RtLightLines())
                    if (l.StartsWith("Frame generation:", StringComparison.Ordinal)) ImGui.TextWrapped(l);
                return;
            }
            if (p.madeLink.Error.Length > 0) WarnText("The memory shared with the add-on couldn't be made: " + p.madeLink.Error);
            var text = p.MadeText(out _);
            if (p.rtMade && text.Length > 0) ImGui.TextWrapped("Now: " + text);
        }
    }
}
