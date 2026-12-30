using System;
using System.IO.MemoryMappedFiles;
using System.Numerics;
using System.Threading;
using Dalamud.Bindings.ImGui;
using Dalamud.Hooking;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Graphics.Culling;
using JobItem = FFXIVClientStructs.FFXIV.Client.Graphics.Culling.CullingManager.RenderCallbackJobItem;
using RenderManager = FFXIVClientStructs.FFXIV.Client.Graphics.Render.Manager;

namespace Lightwarden;

internal sealed unsafe class SunLeft : IDisposable
{
    public const string MappingName = @"Local\Lightwarden.SunLeft.v1";
    private const int Size = 64, AtReady = 8, AtLeft = 12, AtScenery = 16, AtPeople = 20, AtOther = 24, AtWord = 32, AtBeat = 36, AtWhy = 40;
    private const uint Magic = 0x4C53574Cu, Version = 1;

    public const int MainView = 30, SunMaps = 5, PictureCamera = 12;
    public const uint SunBits = (1u << (2 * SunMaps)) - 1u;
    private const byte Scenery = 1, People = 2;
    private const uint MostObjects = 40960;

    private delegate long JobDelegate(CullingManager* manager, JobItem* item);
    private readonly MemoryMappedFile file;
    private readonly MemoryMappedViewAccessor view;
    private readonly byte* at;
    private Hook<JobDelegate>? hook;
    private volatile bool allow;
    private int scenery, people, other;
    private bool tried;
    private uint beat;
    private long beatAt;

    /// <summary>Why it can't be done with this version of the game ("" it can, or it wasn't tried yet).</summary>
    public string Problem { get; private set; } = "";
    public int LastScenery { get; private set; }
    public int LastPeople { get; private set; }
    public int LastOther { get; private set; }
    /// <summary>The add-on's word.</summary>
    public uint Why => *(uint*)(at + AtWhy);
    public bool Running => allow;
    /// <summary>The game's shadow cameras are where they were read (looked at each frame).</summary>
    public bool Cameras { get; private set; }

    public SunLeft()
    {
        file = MemoryMappedFile.CreateOrOpen(MappingName, Size, MemoryMappedFileAccess.ReadWrite);
        view = file.CreateViewAccessor(0, Size, MemoryMappedFileAccess.ReadWrite);
        byte* p = null;
        view.SafeMemoryMappedViewHandle.AcquirePointer(ref p);
        at = p + view.PointerOffset;
        Put(AtReady, 0); Put(AtLeft, 0);
        Put(4, Version); Put(0, Magic);
    }
    private void Put(int where, uint v) => Volatile.Write(ref *(uint*)(at + where), v);
    private uint Get(int where) => Volatile.Read(ref *(uint*)(at + where));

    /// <summary>Each frame update, on the game's own thread.</summary>
    public void Frame(bool want, IGameInteropProvider interop, long now)
    {
        if (want && !tried)
        {
            tried = true;
            try { Make(interop); }
            catch (Exception ex) { Problem = ex.Message; hook?.Dispose(); hook = null; }
            Plugin.Log.Information("Lightwarden: the sun's shadow maps: " + (hook != null ? "the game can leave its scenery out of them before it prepares it."
                : "the game goes on preparing its scenery for them: " + Problem + "."));
        }
        Cameras = want && hook != null && SunCameras();
        var on = Cameras;
        if (hook != null && hook.IsEnabled != on) { if (on) hook.Enable(); else hook.Disable(); }
        var b = Get(AtBeat);
        if (b != beat) { beat = b; beatAt = now; }
        allow = on && now - beatAt < 500;
        Put(AtReady, on ? 1u : 0u);
        LastScenery = Interlocked.Exchange(ref scenery, 0); LastPeople = Interlocked.Exchange(ref people, 0); LastOther = Interlocked.Exchange(ref other, 0);
        Put(AtScenery, (uint)LastScenery); Put(AtPeople, (uint)LastPeople); Put(AtOther, (uint)LastOther);
    }

    private static readonly byte[] TakesItem =
    {
        0x44, 0x8B, 0x6A, 0x14, 0x4C, 0x8B, 0xF2, 0x0F, 0xB6, 0x1A, 0x48, 0x8B, 0xF1, 0x4C, 0x8B, 0x5A, 0x08, 0x44, 0x8B, 0x62, 0x10,
        0x44, 0x8B, 0x52, 0x34, 0x41, 0x8D, 0x45, 0xEC, 0x44, 0x8B, 0x4A, 0x30,
    };
    private static readonly byte[] ReadsBits = { 0x0F, 0xB7, 0x17, 0x48, 0x8B, 0x46, 0x20, 0x41, 0x8D, 0x0C, 0x94, 0x44, 0x8B, 0x3C, 0x88, 0x45, 0x85, 0xFF };
    private const int TakesItemAt = 0x1F;
    internal const int FunctionSize = 0x2AB;

    private void Make(IGameInteropProvider interop)
    {
        var fn = (nint)CullingManager.Addresses.ExecuteRenderCallbackJob.Value;
        if (fn == 0) throw new InvalidOperationException("the game's function for it wasn't found");
        if (!Known(new ReadOnlySpan<byte>((void*)fn, FunctionSize))) throw new InvalidOperationException("the game's function for it isn't the one that was read");
        hook = interop.HookFromAddress<JobDelegate>(fn, Detour);
    }
    internal static bool Known(ReadOnlySpan<byte> code)
    {
        if (!code.Slice(TakesItemAt).StartsWith(TakesItem)) return false;
        var n = 0;
        for (var i = code.IndexOf(ReadsBits); i >= 0; n++)
        {
            code = code.Slice(i + ReadsBits.Length);
            i = code.IndexOf(ReadsBits);
        }
        return n == 3;
    }

    /// <summary>The main view's first five cameras are the game's shadow cameras, as its shadow manager made them.</summary>
    private static bool SunCameras()
    {
        var rm = RenderManager.Instance();
        if (rm == null) return false;
        ref var main = ref rm->Views[MainView];
        nint kind = 0;
        for (var i = 0; i < SunMaps; i++)
        {
            var c = (byte*)main.SubViews[i].Camera;
            if (c == null) return false;
            if (i == 0) kind = *(nint*)c;
            if (kind == 0 || *(nint*)c != kind || c[0x2A0] != MainView || *(ushort*)(c + 0x2A6) != i) return false;
        }
        var picture = (byte*)main.SubViews[PictureCamera].Camera;
        return picture != null && *(nint*)picture != kind;
    }

    private long Detour(CullingManager* manager, JobItem* item)
    {
        if (allow && item->ViewIndex == MainView)
        {
            var word = Get(AtWord);
            if (word != 0u && manager->Visibility != null)
            {
                var n = Leave(manager->Visibility, item);
                if (n != 0)
                {
                    if (item->Type == Scenery) Interlocked.Add(ref scenery, n);
                    else if (item->Type == People) Interlocked.Add(ref people, n);
                    else Interlocked.Add(ref other, n);
                    if (item->Type is Scenery or People) Put(AtLeft, word);
                }
            }
        }
        return hook!.Original(manager, item);
    }

    /// <summary>What the sun's maps don't need of an item taken out of its objects' bits; how many bits' worth.</summary>
    internal static int Leave(uint* visibility, JobItem* item)
    {
        var slots = item->ObjectSlots;
        if (slots == null || (uint)item->ViewSlot > 3u || item->Start >= MostObjects || item->Count > MostObjects - item->Start) return 0;
        var n = 0;
        for (uint i = item->Start, end = item->Start + item->Count; i < end; i++)
        {
            if (slots[i] >= MostObjects) continue;
            var bits = visibility + slots[i] * 4u + (uint)item->ViewSlot;
            var sun = *bits & SunBits;
            if (sun == 0u) continue;
            if (item->Type == Scenery) { *bits &= ~SunBits; n++; }
            else if (item->Type == People)
            {
                var keep = sun & (3u << (BitOperations.TrailingZeroCount(sun) & ~1));
                if (keep == sun) continue;
                *bits = *bits & ~SunBits | keep;
                for (var rest = sun & ~keep; rest != 0u; rest &= ~(3u << (BitOperations.TrailingZeroCount(rest) & ~1))) n++;
            }
            else n++;
        }
        return n;
    }

    public void Dispose()
    {
        allow = false;
        try { hook?.Dispose(); } catch { }
        hook = null;
        try { Put(AtReady, 0); view.SafeMemoryMappedViewHandle.ReleasePointer(); } catch { }
        try { view.Dispose(); } catch { }
        try { file.Dispose(); } catch { }
    }
}

public sealed partial class Plugin
{
    internal const int SunLeftAddon = 40004;
    internal bool rtSunLeft = true;
    private SunLeft? sunLeft;

    /// <summary>Each frame, before the switches go to the add-on (RtFrame).</summary>
    private void SunLeftFrame()
    {
        var want = rtSunLeft && RtWantsWorld && rtSun && rtNoSunMaps && rtUnreadRests && AddonMinorNow >= SunLeftAddon;
        if (sunLeft == null) { if (!want) return; sunLeft = new SunLeft(); }
        sunLeft.Frame(want, Interop, Environment.TickCount64);
    }
    private void SunLeftEnd() { sunLeft?.Dispose(); sunLeft = null; }

    internal string SunLeftText()
    {
        if (sunLeft is not { } s) return "waiting for path tracing";
        if (s.Problem.Length > 0) return "not with this version of the game: " + s.Problem;
        if (!s.Running) return s.Cameras ? "waiting for the ReShade add-on" : "not now: the game's five cameras for the sun aren't in their places";
        return s.Why switch
        {
            0u => $"{s.LastScenery} pieces of scenery and {s.LastPeople} repeats of people left out in the last frame",
            2u => "in a moment",
            3u => "not now: a capture wants all of the game's draws",
            4u => "not now: the water's mirror runs",
            _ => "not now: rays don't make the sun's shadow maps",
        };
    }
    private static void DrawSunLeft(Plugin p)
    {
        Ui.Checkbox("The game doesn't prepare the sun's shadow maps##rtsunleft", ref p.rtSunLeft);
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Rays make them, so the game leaves its thousands of pieces of scenery for them out before it prepares them, and "
            + "sends each person once, not once a map. The picture stays the same.\nCost: none; it saves processor time, most of all in towns.");
        if (!p.rtSunLeft) return;
        if (p.AddonMinorNow < SunLeftAddon) ImGui.TextDisabled(p.NeedsAddon);
        else { ImGui.PushTextWrapPos(0f); ImGui.TextDisabled("Now: " + p.SunLeftText() + "."); ImGui.PopTextWrapPos(); }
    }
}
