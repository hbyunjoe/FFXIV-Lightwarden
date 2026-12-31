using System;
using System.IO.MemoryMappedFiles;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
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
    internal const uint Kept = 64u, Try = 128u;
    internal const uint Beside = 256u;
    internal const uint Lite = 512u;
    internal const uint Alone = 1024u;
    internal const uint Pace = 2048u;
    internal const uint CopyBehind = 4096u;
    internal const uint Over = 16384u;
    internal const uint ByRays = 32768u;

    private MemoryMappedFile? file;
    private MemoryMappedViewAccessor? view;
    private byte* ptr;
    private bool failed;
    public string Error { get; private set; } = "";
    public bool There => ptr != null;

    /// <summary>Once a frame while it is on, and after it was on once.</summary>
    public void Publish(uint flags, uint maker, uint count = 1u, uint others = 0u)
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
        *(uint*)(ptr + 28) = count; *(uint*)(ptr + 32) = others;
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

/// <summary>(package 248) Dalamud's windows in the made frames.</summary>
internal static unsafe class MadeOverlay
{
    private static bool wanted;
    private static nint module, after, begins;
    private static uint hook;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern nint GetModuleHandleW(string name);

    /// <summary>The game begins a frame (Framework.Update), on.</summary>
    internal static void FrameBegins(bool on)
    {
        if (on)
        {
            var m = GetModuleHandleW("Lightwarden.addon64");
            if (m != module)
            {
                module = m; after = begins = 0;
                if (m != 0 && NativeLibrary.TryGetExport(m, "LightwardenAfterOverlay", out var a) && NativeLibrary.TryGetExport(m, "LightwardenFrameBegins", out var b)) { after = a; begins = b; }
            }
        }
        wanted = on && after != 0;
        if (wanted) ((delegate* unmanaged<void>)begins)();
    }

    /// <summary>UiBuilder.Draw.</summary>
    internal static void Draw()
    {
        if (!wanted || hook != 0u) return;
        var h = new ImGuiContextHook { Type = ImGuiContextHookType.RenderPre, Callback = (delegate* unmanaged[Cdecl]<void*, void*, void>)&BeforeRender };
        hook = ImGuiP.AddContextHook(ImGui.GetCurrentContext(), ref h);
    }

    /// <summary>On the game's main thread.</summary>
    internal static void Remove()
    {
        wanted = false;
        if (hook == 0u) return;
        ImGuiP.RemoveContextHook(ImGui.GetCurrentContext(), hook);
        hook = 0u;
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    private static void BeforeRender(void* context, void* which)
    {
        try
        {
            if (wanted) ImGui.AddCallback(ImGui.GetForegroundDrawList(ImGui.GetMainViewport()), (delegate*<ImDrawListPtr, ImDrawCmdPtr, void>)after, null);
        }
        catch { }
    }
}

/// <summary>(package 241) The game runs on Linux or a Steam Deck, in Wine or Proton.</summary>
internal static class Host
{
    internal static readonly bool Linux = Ask();
    private static bool Ask()
    {
        try { return Util.GetHostPlatform() == System.Runtime.InteropServices.OSPlatform.Linux; }
        catch { return false; }
    }

    /// <summary>(GitHub #75) Why the game is told of no HDR screen there, by what it was started with.</summary>
    internal static string NoHdr()
    {
        static bool Is(string name) => Environment.GetEnvironmentVariable(name) == "1";
        var asked = Is("PROTON_ENABLE_HDR") || Is("PROTON_USE_HDR") || Is("PROTON_FORCE_HDR");
        if (asked && !Is("DXVK_HDR")) return "PROTON_ENABLE_HDR=1 is set, but this Wine or Proton doesn't know it. GE-Proton does, and XIVLauncher-RB can run it";
        if (!asked || !(Is("PROTON_ENABLE_WAYLAND") || Is("PROTON_USE_WAYLAND")))
            return "It needs GE-Proton, with PROTON_ENABLE_WAYLAND=1 and PROTON_ENABLE_HDR=1 set for the game";
        return "Proton says that this screen is in SDR. Switch HDR on in your desktop's display settings, with the SDR brightness below the screen's highest, or set "
            + "PROTON_FORCE_HDR=1";
    }
}

public sealed partial class Plugin
{
    internal const int MadeFramesAddon = 30941;
    internal readonly MadeFramesLink madeLink = new();
    internal int rtMadeKind = -1;
    internal bool rtMadeKept;
    private long madeTryAt = -100000;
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
        var set = (rtMade ? 1 : 0) | (MadeKindNow == 1 ? 2 : 0) | (rtMadeLayer ? 4 : 0) | (rtMadeBeside ? 8 : 0) | (rtMadeLite ? 16 : 0) | (rtMadeAlone ? 32 : 0) | (rtMadePace ? 64 : 0) | (rtMadeCopies << 7) | (rtMadeShown << 10);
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
        if (rtMadeShown is < 0 or > 2) rtMadeShown = 0;
        var on = rtMade && LwOn && AddonMinorNow >= MadeFramesAddon && (!SweepRunning || rtMadeTried) && !(extras is { } x && Environment.TickCount64 - x.Came(MadeFiles) < 700);
        MadeOverlay.FrameBegins(on);
        if (!on && !madeLink.There) return;
        madeLink.Publish((on ? MadeFramesLink.On : 0u) | (rtMadeLow ? MadeFramesLink.Low : 0u) | (rtMadeThrough ? MadeFramesLink.Through : 0u)
            | (rtMadeThrough && rtMadeLayer ? MadeFramesLink.Layer : 0u) | (rtMovers ? MadeFramesLink.Movers : 0u) | (rtMadeHeld && !rtMadeTried ? 0u : MadeFramesLink.Free)
            | (rtMadeKept ? MadeFramesLink.Kept : 0u) | (Environment.TickCount64 - madeTryAt < 3000 ? MadeFramesLink.Try : 0u)
            | (rtMadeLite ? MadeFramesLink.Lite : 0u) | (rtMadeAlone && MadeKindNow != 1 ? MadeFramesLink.Alone : 0u)
            | (rtMadeShown == 2 ? MadeFramesLink.Over : rtMadeShown == 0 ? MadeFramesLink.ByRays : 0u)
            ,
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
            if (Ui.Checkbox("Frame Generation##made", ref p.rtMade) && p.rtMade) p.DlssAgain();
            if (ImGui.IsItemHovered(RtGreyedToo)) Ui.Tip("One more frame is made between each two of the game's, and both are shown evenly. "
                + "It looks smoother, but the game answers no faster, and what you see is about half a frame older. It needs Borderless Windowed; \"/lw fg\" in the chat "
                + "switches it on and off as well.\nCost: "
                + "NVIDIA's on an RTX 4090 at 3440 x 1440 about 2 to 4 ms of each of the game's own frames, and about 0.5 GB of video memory. "
                + "AMD's isn't measured yet.");
            if (p.madeHeldBack && !p.rtMade) WarnText("It starts off this time: the last game with it on ended badly, before it had run for a minute, or lost the "
                + "graphics card. Tick it to go on; the other switches are as they were.");
            if (!old) MadeRoomNote(p);
            if (p.rtMade)
            {
                if (!old) DrawMadeTrial(p, "##made");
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
                    + "screen sooner. It needs an NVIDIA card, whoever makes the frames. If the frames come unevenly, try without it: Steam's overlay can get in its way."
                    + "\nCost: about 1.2 ms of each of the game's frames on an RTX 4090.");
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
                ImGui.BeginDisabled(p.AddonMinorNow < 40088);
                ImGui.SetNextItemWidth(320f);
                Ui.Combo("How the frames are shown##rtmadeshown", ref p.rtMadeShown, MadeShown, MadeShown.Length);
                if (ImGui.IsItemHovered(RtGreyedToo)) Ui.Tip("With path tracing the game's own window shows them, which saves about 1 ms of each of the game's frames on an RTX 4090. Without it a layer over the "
                    + "window does, because the frames come evenly that way and shorter too. If the picture flickers or stutters, try the other way.\nCost: none.");
                ImGui.EndDisabled();
                ImGui.BeginDisabled(p.MadeKindNow == 1 || p.AddonMinorNow < 40041 || p.rtMadeShown == 1 && p.AddonMinorNow >= 40088);
                Ui.Checkbox("The game's next frame waits for them##rtmadealone", ref p.rtMadeAlone);
                if (ImGui.IsItemHovered(RtGreyedToo)) Ui.Tip("Off, the card turns back and forth between making a frame and drawing the game's next one, and both take longer. On: it makes the frame first "
                    + "and draws on after that. The picture is the same.\nCost: none; on an RTX 4090 it saves about 0.7 ms a frame.");
                ImGui.EndDisabled();
                ImGui.BeginDisabled(p.MadeKindNow == 1 || p.AddonMinorNow < 40041);
                Ui.Checkbox("A lighter mix##rtmadelite", ref p.rtMadeLite);
                if (ImGui.IsItemHovered(RtGreyedToo)) Ui.Tip("NVIDIA's part has a lighter way of putting the made frame together. Fast things may look a little rougher in "
                    + "the made frames; the game's own stay as they are.\nCost: none; on an RTX 4090 it saves about half a millisecond a frame.");
                ImGui.EndDisabled();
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

        /// <summary>(Package 324) Too little free on the card for frame generation, said before it starts.</summary>
        internal static void MadeRoomNote(Plugin p)
        {
            p.MadeText(out var state);
            if ((state & 1u) != 0u || !p.atmos.TryReadVram(out var v) || !v.Fresh || v.BudgetMb == 0u) return;
            var px = ImGui.GetMainViewport().Size;
            float need = px.X * px.Y * 105f / 1048576f, free = Math.Max(0f, (float)v.BudgetMb - v.UsageMb);
            if (free >= need) return;
            NoteText(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"Your card's memory is nearly full: this needs about {need / 1024f:0.0} GB, and {free / 1024f:0.0} GB is free. It can stutter badly then. ")
                + "A smaller render size, path tracing off, or smaller maps at Light & Shadow > Sun shadows make room.");
        }

        private static void DrawMadeTrial(Plugin p, string id)
        {
            p.MadeText(out var state);
            if ((state & 16u) != 0u && !p.rtMadeKept)
            {
                WarnText($"Does the game move as it should? Then keep it. If not, it goes off by itself in {state >> 8 & 255u} seconds.");
                if (ImGui.Button("Keep it" + id)) p.rtMadeKept = true;
            }
            else if ((state & 8u) != 0u && !p.rtMadeKept)
            {
                WarnText("On Linux and the Steam Deck the frames are shown in another way than on Windows, and hardly anybody has tried it yet. If the picture goes "
                    + "black or stands still, wait: it goes off by itself after 15 seconds unless you keep it.");
                if (ImGui.Button("Try it for 15 seconds" + id)) p.madeTryAt = Environment.TickCount64;
            }
        }
    }
}
