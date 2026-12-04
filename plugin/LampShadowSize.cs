using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using Dalamud.Hooking;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Graphics.Render;
using RenderLight = FFXIVClientStructs.FFXIV.Client.Graphics.Render.Light;

namespace Lightwarden;

// Sharper lamp shadows, drawn by the game itself (plugin 0.45).
//
// Every frame ShadowManager::UpdateShadows (7.58: RVA 0x2BC870; Oct 16, 2026 build: 0x2BCBB0) sizes the character
// (dynamic) shadow map of each of the up to 20 shadowed lamps (the list at ShadowManager + 0x90): about
// the lamp's size on screen (its range seen from the camera, times the render height), as a fraction of
// the lamp's atlas, kept in Render.Light + 0x10C (64/16384 .. 1). RenderTargetManager::ResetShadow then
// lays out the faces from it (a point or line lamp: four faces of (atlas / 2) x fraction), the game draws
// the characters into them, and the light pass reads the same fraction for the faces' uv rectangles
// (7.58: 0x2C6A10; Oct 16: 0x2C6D50). Nothing reads it between UpdateShadows' size loop and its return, so raising it right
// after the call gives the game sharper maps everywhere: drawn, sampled, and softened by Lightwarden
// (its lookup reads the game's own tile rectangles). Scenery (static) maps have a fixed layout of
// their own and don't use it.
//
// The game also caps point and line lamps at 1024 / 16384 (512 texels per face) in GPose, in some
// cutscenes, and with a ShadowManager flag (+0x1ED) set. With LiftCap a two-byte jump at
// UpdateShadows + 0x2576 skips that cap; it is written on the thread that runs UpdateShadows right
// before the game's call (so never while the code runs), and put back the same way when turned off.
//
// (plugin 0.96) The same list's near planes (Render.Light ShadowPlaneNear), for characters in lamp shadows: a light whose shadow
// map starts 1 cm from it (Brio's lights) has 16-bit depth steps of about 6 mm at 2 m, too coarse for a strap's shadow.
//
// (plugin 1.13.1) The budget: the game draws every character near each shadowed lamp into that lamp's map every frame, and clears
// it, so the cost grows with the maps' area. At x6 with BetterShadows' 16384 atlases up to 20 lamps got 4 faces of 8,192 (5.4 billion
// pixels a frame before a character was drawn): the user's perf log of 2026-11-05 had the game's lamp maps at 26-117 ms a frame
// (7-10 fps), and the game's device was lost in Rhalgr's Reach's crowd (DXGI_ERROR_DEVICE_REMOVED: a GPU frame past Windows' 2 s).
// Now the extra area Map size adds is shared out nearest lamp first, at most Budget pixels in all a frame: the lamp it runs out at gets
// what's left, every lamp past it the game's own size (never less).
internal sealed unsafe class LampShadowSize : IDisposable
{
    // (plugin 1.23) the addresses come from the game-memory self-test (GameSelfTest.cs): probes shadow.update (UpdateShadows' start;
    // 7.58 0x2BC870, Oct 16 build 0x2BCBB0), shadow.cap (the cap below with its clamp; 0x2BEDE6, 0x2BF126: UpdateShadows + 0x2576 in
    // both) and shadow.rtm_slot / shadow.gc_slot (UpdateShadows' own loads of the two globals, 0x2BEA70 and 0x2BC8D1)
    // cmp edi,2 / je / cmp edi,5 / jne (past the cap) / movss xmm0,[1024] / minss xmm0,xmm6 / movaps xmm6,xmm0
    private static readonly byte[] CapHead = { 0x83, 0xFF, 0x02, 0x74, 0x05, 0x83, 0xFF, 0x05, 0x75, 0x0F, 0xF3, 0x0F, 0x10, 0x05 };
    private static readonly byte[] CapTail = { 0xF3, 0x0F, 0x5D, 0xC6, 0x0F, 0x28, 0xF0 };   // at +0x12
    private static readonly byte[] CapSkip = { 0xEB, 0x17 };                                 // jmp +0x19 (the clamp)
    private static readonly byte[] CapOriginal = { 0x83, 0xFF };

    private const int ListOffset = 0x90, ListCount = 20, OmniOnOffset = 0x5D;
    private const int ShapeOffset = 0x1C, ScaleOffset = 0x10C;
    private const int AtlasSlots = 0x188, NominalWidth = 0x440, NominalHeight = 0x444;   // RenderTargetManager
    private const int TexWidth = 0x38, TexHeight = 0x3C;                                  // Kernel.Texture actual size
    private const int OmniPerLight = 0x62;   // GraphicsConfig: 0 = every lamp shares the first atlas (left alone)

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void UpdateShadowsDelegate(nint manager);

    private readonly Hook<UpdateShadowsDelegate>? hook;
    private readonly byte* capSite;
    private readonly byte** rtmSlot, gcSlot;
    private readonly object patchLock = new();
    private bool capPatched, capFailed;
    private bool disposed;

    // settings, written every frame by the plugin
    private volatile bool active;
    private volatile bool liftCap;
    private float multiplier = 1f;
    // (plugin 1.8.0) the cost limit: Map size only for this many shadowed lamps nearest the camera (0: every one), the rest at most x2
    private volatile int nearest;
    private Vector3 camera;
    // (plugin 1.13.1) the most extra map area a frame, pixels (0: no limit), and what the last call did with it
    private float budgetPx;
    public float BudgetMpx, BudgetUsedMpx;   // the budget and what was used of it at the last call (millions of pixels)
    public int Budgeted;                      // lamps given less than Map size by the budget at the last call
    private readonly float[] slotV = new float[ListCount], slotWant = new float[ListCount];
    private readonly int[] slotByRank = new int[ListCount];
    private readonly float[] slotDist = new float[ListCount];
    private readonly float[] slotShare = new float[ListCount];   // (1.37) the game's own size for each lamp (its share of the screen)
    /// <summary>(1.37) The budget and the "nearest" limit served by each lamp's size on screen first (LampRank), not by distance alone.</summary>
    public bool ByShare;
    private readonly int[] slotOrder = new int[ListCount];
    private readonly int[] slotRank = new int[ListCount];
    public int Limited;   // lamps held to x2 by the cost limit at the last call

    public string Status { get; private set; } = "";
    public bool Installed => hook != null;
    public bool CapUsable => capSite != null;
    public string CapStatus { get; private set; } = "";

    // what the last call did (render thread; read by the UI)
    public long Calls;
    public int Lamps, Raised, Skipped;
    // (plugin 0.96) the shadowed lights casting character shadows at the last call: the nearest near plane among them (m; 0: none),
    // and how many start under 5 cm
    public float MinCharNear;
    public int ShallowNear;
    public float GameMin, GameMax, NowMin, NowMax;   // texels per face, point and line lamps
    public bool CapLifted => capPatched;
    public string Error { get; private set; } = "";

    public LampShadowSize(IGameInteropProvider interop, GameSelfTest selfTest)
    {
        if (!selfTest.Ok(GameFeature.LampShadow)) { Status = selfTest.Off(GameFeature.LampShadow); return; }
        try
        {
            var update = selfTest.Live("shadow.update");
            rtmSlot = (byte**)selfTest.Live("shadow.rtm_slot");
            gcSlot = (byte**)selfTest.Live("shadow.gc_slot");
            if (update == 0 || rtmSlot == null || gcSlot == null) throw new InvalidOperationException("the shadow update wasn't found.");
            if (selfTest.Ok(GameFeature.LampShadowCap))
            {
                var pristineCap = (byte*)selfTest.Pristine("shadow.cap");
                var liveCap = (byte*)selfTest.Live("shadow.cap");
                if (pristineCap != null && liveCap != null
                    && new ReadOnlySpan<byte>(pristineCap, CapHead.Length).SequenceEqual(CapHead)
                    && new ReadOnlySpan<byte>(pristineCap + 0x12, CapTail.Length).SequenceEqual(CapTail)
                    && new ReadOnlySpan<byte>(liveCap, CapHead.Length).SequenceEqual(CapHead))
                {
                    capSite = liveCap;
                    CapStatus = "Ready";
                }
                else CapStatus = "The GPose cap's code differs from what was checked; left alone.";
            }
            else CapStatus = "Left alone: " + selfTest.WhyOff(GameFeature.LampShadowCap) + ".";
            hook = interop.HookFromAddress<UpdateShadowsDelegate>(update, Detour);
            hook.Enable();
            Status = "Ready";
        }
        catch (Exception ex)
        {
            hook?.Dispose();
            hook = null;
            capSite = null;
            Status = "Not installed: " + ex.Message;
        }
    }

    /// <summary>Called every frame by the plugin.</summary>
    public void Set(bool on, float sizeMultiplier, bool lift, int nearestOnly = 0, Vector3 cameraAt = default, float budgetMpx = 0f)
    {
        multiplier = Math.Clamp(sizeMultiplier, 1f, 16f);
        budgetPx = float.IsFinite(budgetMpx) && budgetMpx > 0f ? budgetMpx * 1e6f : 0f;
        nearest = Math.Clamp(nearestOnly, 0, ListCount);
        camera = cameraAt;
        liftCap = lift;
        active = on && hook != null;
        if (!active) { Lamps = Raised = Skipped = Budgeted = 0; BudgetUsedMpx = 0f; }
    }

    private void Detour(nint manager)
    {
        var wantCap = active && liftCap && capSite != null && !capFailed;
        if (wantCap != capPatched && !capFailed)
        {
            lock (patchLock)
            {
                if (!disposed)
                {
                    try { WriteCap(wantCap); }
                    catch (Exception ex) { capFailed = true; CapStatus = "Couldn't change the GPose limit: " + ex.Message; }
                }
            }
        }

        hook!.Original(manager);
        Calls++;
        try { ScanNear((byte*)manager); } catch { MinCharNear = 0f; ShallowNear = 0; }
        if (!active) return;
        try { Raise((byte*)manager); }
        catch (Exception ex) { Error = ex.Message; active = false; }
    }

    // (plugin 0.96) the near planes of the lights shadowed this time that cast character shadows (whatever Set says)
    private void ScanNear(byte* sm)
    {
        float min = 0f;
        var shallow = 0;
        if (sm != null && sm[OmniOnOffset] != 0)
            for (var i = 0; i < ListCount; i++)
            {
                var light = *(RenderLight**)(sm + ListOffset + 8 * i);
                if (light == null || (light->LightFlags & LightFlags.CharacterShadows) == 0) continue;
                var near = light->ShadowPlaneNear;
                if (!(near > 0f && near < 1000f)) continue;
                if (min == 0f || near < min) min = near;
                if (near < 0.05f) shallow++;
            }
        MinCharNear = min;
        ShallowNear = shallow;
    }

    private void Raise(byte* sm)
    {
        int lamps = 0, raised = 0, skipped = 0;
        float gameMin = float.MaxValue, gameMax = 0f, nowMin = float.MaxValue, nowMax = 0f;
        // the game left its lamps alone this time (no omni shadows): nothing was recomputed, so nothing to raise
        if (sm == null || sm[OmniOnOffset] == 0) { Lamps = Raised = Skipped = Budgeted = 0; BudgetUsedMpx = 0f; return; }
        var rtm = *rtmSlot;
        var gc = *gcSlot;
        if (rtm == null || gc == null || gc[OmniPerLight] == 0) { Lamps = Raised = Skipped = Budgeted = 0; BudgetUsedMpx = 0f; return; }
        var nomW = *(uint*)(rtm + NominalWidth);
        var nomH = *(uint*)(rtm + NominalHeight);
        if (nomW == 0 || nomH == 0) { Lamps = Raised = Skipped = Budgeted = 0; BudgetUsedMpx = 0f; return; }
        var m = multiplier;
        // (1.8.0) the cost limit: the lamps' distances from the camera, the nearest `near` keep Map size
        var near = nearest;
        var limited = 0;
        var rankOk = false;
        var budget = budgetPx;
        if ((near > 0 && m > 2f) || budget > 0f)
        {
            var cam = camera;
            var n = 0;
            for (var i = 0; i < ListCount; i++)
            {
                var rl = *(RenderLight**)(sm + ListOffset + 8 * i);
                slotDist[i] = float.MaxValue; slotShare[i] = 0f;
                if (rl == null || rl->Transform == null) continue;
                var d = Vector3.Distance(rl->Transform->Position, cam);
                if (float.IsFinite(d)) slotDist[i] = d;
                slotShare[i] = *(float*)((byte*)rl + ScaleOffset);   // (1.37) the game's own size for it, before anything here raises it
                slotOrder[n++] = i;
            }
            // nearest first, or (1.37) the largest on screen first (LampRank: an insertion sort, at most 20)
            LampRank.Order(slotOrder, n, slotDist, slotShare, ByShare);
            for (var i = 0; i < ListCount; i++) slotRank[i] = int.MaxValue;
            for (var k = 0; k < n; k++) slotRank[slotOrder[k]] = k;
            rankOk = true;
        }
        // each lamp's own size (v) and the size Map size wants for it (0: left alone)
        for (var i = 0; i < ListCount; i++)
        {
            slotV[i] = 0f; slotWant[i] = 0f;
            var light = *(byte**)(sm + ListOffset + 8 * i);
            if (light == null) continue;
            var shape = *(int*)(light + ShapeOffset);
            if (shape < 2 || shape > 5) continue;
            var v = *(float*)(light + ScaleOffset);
            if (!(v > 0f && v <= 1f)) continue;
            lamps++;
            // the faces are laid out on the nominal atlas size (RenderTargetManager +0x440/+0x444), so a lamp
            // whose own atlas is smaller (BetterShadows' 20th) is left exactly as the game has it
            var tex = *(byte**)(rtm + AtlasSlots + 8 * i);
            if (tex == null || *(uint*)(tex + TexWidth) < nomW || *(uint*)(tex + TexHeight) < nomH) { skipped++; continue; }
            var mi = m;
            if (near > 0 && m > 2f && rankOk && slotRank[i] >= near) { mi = MathF.Min(m, 2f); limited++; }   // (1.13.1: ranks for the budget too)
            slotV[i] = v;
            slotWant[i] = MathF.Min(1f, v * mi);
        }
        // (1.13.1) the budget: nearest lamp first (by the ranks above; the list's order without them), each the extra area it wants
        // while it lasts, the one it runs out at what's left (a 1/64 of the atlas step, never under its own size), the rest their own
        var area = (float)nomW * nomH;   // a lamp's maps at fraction f cover f^2 of the atlas (four faces of half its side, or one)
        var left = budget > 0f ? budget : float.PositiveInfinity;
        var used = 0f;
        var budgeted = 0;
        var ord = 0;
        if (rankOk)
        {
            for (var k = 0; k < ListCount; k++)
                for (var j = 0; j < ListCount; j++)
                    if (slotRank[j] == k) { slotByRank[ord++] = j; break; }
            for (var j = 0; j < ListCount; j++) if (slotRank[j] == int.MaxValue) slotByRank[ord++] = j;   // (no position: last)
        }
        else for (var j = 0; j < ListCount; j++) slotByRank[ord++] = j;
        for (var k = 0; k < ord; k++)
        {
            var i = slotByRank[k];
            var v = slotV[i]; var want = slotWant[i];
            if (!(want > v)) continue;
            var nv = BudgetedSize(v, want, area, ref left);
            if (nv < want) budgeted++;
            slotWant[i] = nv;   // (what it got, for the sizes below)
            if (!(nv > v)) continue;
            used += (nv * nv - v * v) * area;
            var light = *(byte**)(sm + ListOffset + 8 * i);
            *(float*)(light + ScaleOffset) = nv;
            raised++;
        }
        for (var i = 0; i < ListCount; i++)
        {
            var v = slotV[i];
            if (!(v > 0f)) continue;
            var light = *(byte**)(sm + ListOffset + 8 * i);
            var shape = *(int*)(light + ShapeOffset);
            if (shape != 2 && shape != 5) continue;
            var nv = MathF.Max(v, slotWant[i]);
            var half = nomW * 0.5f;
            gameMin = MathF.Min(gameMin, v * half); gameMax = MathF.Max(gameMax, v * half);
            nowMin = MathF.Min(nowMin, nv * half); nowMax = MathF.Max(nowMax, nv * half);
        }
        Budgeted = budgeted;
        BudgetMpx = budget / 1e6f;
        BudgetUsedMpx = used / 1e6f;
        Lamps = lamps; Raised = raised; Skipped = skipped; Limited = limited;
        GameMin = gameMax > 0f ? gameMin : 0f; GameMax = gameMax;
        NowMin = nowMax > 0f ? nowMin : 0f; NowMax = nowMax;
    }

    // (1.13.1, tests bake180cs) a lamp's size within the budget: the size it wants when the extra area that adds (want^2 - v^2 of the
    // atlas' area) is left, and left goes down by it; else what's left in 1/64 of the atlas steps (never under its own size v), and the
    // budget ends there: left 0, so every lamp after it (farther) keeps its own size (review: the rounding's leftover went on raising
    // farther lamps while a nearer one got nothing)
    internal static float BudgetedSize(float v, float want, float area, ref float left)
    {
        if (!(want > v) || !(area > 0f)) return v;
        var extra = (want * want - v * v) * area;
        if (extra <= left) { left -= extra; return want; }
        var nv = MathF.Floor(MathF.Sqrt(v * v + MathF.Max(left, 0f) / area) * 64f) / 64f;
        left = 0f;
        return nv > v ? nv : v;
    }

    // ---- the GPose / cutscene cap (two bytes; the rest of the original instruction is never reached while patched)
    private void WriteCap(bool skip)
    {
        if (capSite == null || skip == capPatched) return;
        var want = skip ? CapSkip : CapOriginal;
        var expect = skip ? CapOriginal : CapSkip;
        if (capSite[0] != expect[0] || capSite[1] != expect[1])
            throw new InvalidOperationException("the code there changed");
        if (!VirtualProtect((nint)capSite, (nuint)2, PageExecuteReadWrite, out var old))
            throw new InvalidOperationException("VirtualProtect failed");
        *(ushort*)capSite = (ushort)(want[0] | (want[1] << 8));   // one aligned two-byte store
        VirtualProtect((nint)capSite, (nuint)2, old, out _);
        FlushInstructionCache(GetCurrentProcess(), (nint)capSite, (nuint)2);
        capPatched = skip;
        CapStatus = skip ? "Lifted" : "Ready";
    }

    public void Dispose()
    {
        active = false;
        hook?.Disable();
        lock (patchLock)
        {
            disposed = true;
            try { WriteCap(false); } catch { /* unloading */ }
        }
        hook?.Dispose();
    }

    private const uint PageExecuteReadWrite = 0x40;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool VirtualProtect(nint address, nuint size, uint newProtect, out uint oldProtect);

    [DllImport("kernel32.dll")]
    private static extern bool FlushInstructionCache(nint process, nint address, nuint size);

    [DllImport("kernel32.dll")]
    private static extern nint GetCurrentProcess();
}
