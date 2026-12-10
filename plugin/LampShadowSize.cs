using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using Dalamud.Hooking;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Graphics.Render;
using RenderLight = FFXIVClientStructs.FFXIV.Client.Graphics.Render.Light;

namespace Lightwarden;

internal sealed unsafe class LampShadowSize : IDisposable
{
    private static readonly byte[] CapHead = { 0x83, 0xFF, 0x02, 0x74, 0x05, 0x83, 0xFF, 0x05, 0x75, 0x0F, 0xF3, 0x0F, 0x10, 0x05 };
    private static readonly byte[] CapTail = { 0xF3, 0x0F, 0x5D, 0xC6, 0x0F, 0x28, 0xF0 };
    private static readonly byte[] CapSkip = { 0xEB, 0x17 };
    private static readonly byte[] CapOriginal = { 0x83, 0xFF };

    private const int ListOffset = 0x90, ListCount = 20, OmniOnOffset = 0x5D;
    private const int ShapeOffset = 0x1C, ScaleOffset = 0x10C;
    private const int AtlasSlots = 0x188, NominalWidth = 0x440, NominalHeight = 0x444;
    private const int TexWidth = 0x38, TexHeight = 0x3C;
    private const int OmniPerLight = 0x62;

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void UpdateShadowsDelegate(nint manager);

    private readonly Hook<UpdateShadowsDelegate>? hook;
    private readonly byte* capSite;
    private readonly byte** rtmSlot, gcSlot;
    private readonly object patchLock = new();
    private bool capPatched, capFailed;
    private bool disposed;

    private volatile bool active;
    private volatile bool liftCap;
    private float multiplier = 1f;
    private volatile int nearest;
    private Vector3 camera;
    private float budgetPx;
    public float BudgetMpx, BudgetUsedMpx;
    public int Budgeted;
    private readonly float[] slotV = new float[ListCount], slotWant = new float[ListCount];
    private readonly int[] slotByRank = new int[ListCount];
    private readonly float[] slotDist = new float[ListCount];
    private readonly float[] slotShare = new float[ListCount];
    /// <summary>The budget and the "nearest" limit served by each lamp's size on screen first (LampRank), not by distance alone.</summary>
    public bool ByShare;
    private readonly int[] slotOrder = new int[ListCount];
    private readonly int[] slotRank = new int[ListCount];
    public int Limited;

    public string Status { get; private set; } = "";
    public bool Installed => hook != null;
    public bool CapUsable => capSite != null;
    public string CapStatus { get; private set; } = "";

    public long Calls;
    public int Lamps, Raised, Skipped;
    public float MinCharNear;
    public int ShallowNear;
    public float GameMin, GameMax, NowMin, NowMax;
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
        if (sm == null || sm[OmniOnOffset] == 0) { Lamps = Raised = Skipped = Budgeted = 0; BudgetUsedMpx = 0f; return; }
        var rtm = *rtmSlot;
        var gc = *gcSlot;
        if (rtm == null || gc == null || gc[OmniPerLight] == 0) { Lamps = Raised = Skipped = Budgeted = 0; BudgetUsedMpx = 0f; return; }
        var nomW = *(uint*)(rtm + NominalWidth);
        var nomH = *(uint*)(rtm + NominalHeight);
        if (nomW == 0 || nomH == 0) { Lamps = Raised = Skipped = Budgeted = 0; BudgetUsedMpx = 0f; return; }
        var m = multiplier;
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
                slotShare[i] = *(float*)((byte*)rl + ScaleOffset);
                slotOrder[n++] = i;
            }
            LampRank.Order(slotOrder, n, slotDist, slotShare, ByShare);
            for (var i = 0; i < ListCount; i++) slotRank[i] = int.MaxValue;
            for (var k = 0; k < n; k++) slotRank[slotOrder[k]] = k;
            rankOk = true;
        }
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
            var tex = *(byte**)(rtm + AtlasSlots + 8 * i);
            if (tex == null || *(uint*)(tex + TexWidth) < nomW || *(uint*)(tex + TexHeight) < nomH) { skipped++; continue; }
            var mi = m;
            if (near > 0 && m > 2f && rankOk && slotRank[i] >= near) { mi = MathF.Min(m, 2f); limited++; }
            slotV[i] = v;
            slotWant[i] = MathF.Min(1f, v * mi);
        }
        var area = (float)nomW * nomH;
        var left = budget > 0f ? budget : float.PositiveInfinity;
        var used = 0f;
        var budgeted = 0;
        var ord = 0;
        if (rankOk)
        {
            for (var k = 0; k < ListCount; k++)
                for (var j = 0; j < ListCount; j++)
                    if (slotRank[j] == k) { slotByRank[ord++] = j; break; }
            for (var j = 0; j < ListCount; j++) if (slotRank[j] == int.MaxValue) slotByRank[ord++] = j;
        }
        else for (var j = 0; j < ListCount; j++) slotByRank[ord++] = j;
        for (var k = 0; k < ord; k++)
        {
            var i = slotByRank[k];
            var v = slotV[i]; var want = slotWant[i];
            if (!(want > v)) continue;
            var nv = BudgetedSize(v, want, area, ref left);
            if (nv < want) budgeted++;
            slotWant[i] = nv;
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

    internal static float BudgetedSize(float v, float want, float area, ref float left)
    {
        if (!(want > v) || !(area > 0f)) return v;
        var extra = (want * want - v * v) * area;
        if (extra <= left) { left -= extra; return want; }
        var nv = MathF.Floor(MathF.Sqrt(v * v + MathF.Max(left, 0f) / area) * 64f) / 64f;
        left = 0f;
        return nv > v ? nv : v;
    }

    private void WriteCap(bool skip)
    {
        if (capSite == null || skip == capPatched) return;
        var want = skip ? CapSkip : CapOriginal;
        var expect = skip ? CapOriginal : CapSkip;
        if (capSite[0] != expect[0] || capSite[1] != expect[1])
            throw new InvalidOperationException("the code there changed");
        if (!VirtualProtect((nint)capSite, (nuint)2, PageExecuteReadWrite, out var old))
            throw new InvalidOperationException("VirtualProtect failed");
        *(ushort*)capSite = (ushort)(want[0] | (want[1] << 8));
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
            try { WriteCap(false); } catch {   }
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
