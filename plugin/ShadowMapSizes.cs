using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using Dalamud.Hooking;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Graphics.Kernel;
using KernelDevice = FFXIVClientStructs.FFXIV.Client.Graphics.Kernel.Device;
using RenderTargetManager = FFXIVClientStructs.FFXIV.Client.Graphics.Render.RenderTargetManager;

namespace Lightwarden;

internal sealed unsafe class ShadowMapSizes : IDisposable
{
    private const int ResetCheckAt = 0x28;
    private static readonly byte[] InitGlobalStart = Convert.FromHexString("48895C241048896C241848897424205741544155415641574881ECB0000000");
    private static readonly byte[] InitNearFarStart = Convert.FromHexString("48895C24185556574154415541564157488D6C24A04881EC60010000");
    private static readonly byte[] CascadeStart = Convert.FromHexString("4C8BDC49895B104989731855574156498D6BA14881ECD0000000");
    private static readonly byte[] ResetCheck = { 0x80, 0x79, 0x5C, 0x00 };

    internal const int GlobalSlots = 0x120, NearRt = 0x158, NearDs = 0x160, FarRt = 0x180, FarDs = 0x188, DistRt = 0x228, DistDs = 0x230;
    internal const int NearMax = 4, FarMax = 20, DistMax = 4;
    internal const int GlobalSize = 0x430, NearSize = 0x438, FarSize = 0x440, DistSize = 0x448;
    private const int ResetFlag = 0x5C, Softening = 0x0C, CascadeDistances = 0x48, Blending = 0x1E8;
    private const uint NullTarget = 0x5100, Depth16 = 0x5140;
    private const uint FlagRt = 0x100000, FlagDs = 0x200000;
    internal const int Max = 16384;

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate byte InitDelegate(nint rtm, int* size);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void CascadeDelegate(nint sm, float zoom);

    private readonly Hook<InitDelegate>? hookGlobal, hookNearFar;
    private readonly Hook<CascadeDelegate>? hookCascade;
    private bool disposed;

    /// <summary>The sizes asked for.</summary>
    internal readonly record struct Sizes(int Sun, int Lamps, int Scenery, int Atlas = 0);
    private static int AtlasOf(Sizes s) => s.Atlas > 0 ? Math.Min(s.Atlas, s.Sun) : s.Sun;
    /// <summary>The game's maps' counts and shape.</summary>
    internal readonly record struct Counts(int Ring, int Far, int Strips, bool Strongest);

    private sealed class Plan
    {
        public bool Active;
        public Sizes Size;
        public int Cascades;
        public float Reach = 1f;
    }
    private Plan plan = new();
    private volatile bool resetWanted;
    private nint lastSm;
    private float gameBlending = float.NaN, ourBlending;
    private bool replacedAny;
    private bool? lastStrongest;

    private readonly Planner planner = new();
    public Sizes Want => planner.Want;
    public bool Fitted => planner.Fitted;
    public string FitNote => planner.FitNote;
    public bool Waiting => planner.Waiting;
    private int gameStrips = 5;
    private volatile int charWidth;

    public string Status { get; private set; } = "";
    public string Error { get; private set; } = "";
    public bool Installed => hookGlobal != null && hookNearFar != null && hookCascade != null;
    public bool Active => plan.Active;
    /// <summary>Shadow Softening was on Strongest at the last cascade update (the warnings at the window's top, Problems.cs).</summary>
    public bool StrongestSeen => lastStrongest == true;
    public long Remakes, Replaced, Kept;
    public float LastRatio;

    public ShadowMapSizes(IGameInteropProvider interop, GameSelfTest selfTest)
    {
        if (!selfTest.Ok(GameFeature.ShadowMaps)) { Status = "Not installed: " + selfTest.WhyOff(GameFeature.ShadowMaps) + "."; return; }
        try
        {
            var global = selfTest.Live("shadowmap.init");
            var nearFar = selfTest.Live("shadowmap.init_near_far");
            var cascade = selfTest.Live("shadowmap.cascade");
            if (global == 0 || nearFar == 0 || cascade == 0) throw new InvalidOperationException("the game's shadow map setup wasn't found.");
            Check(selfTest.Pristine("shadowmap.init"), InitGlobalStart, "shadow map setup");
            Check(selfTest.Pristine("shadowmap.init_near_far"), InitNearFarStart, "lamp shadow map setup");
            Check(selfTest.Pristine("shadowmap.cascade"), CascadeStart, "cascade update");
            Check(selfTest.Pristine("shadowmap.cascade") + ResetCheckAt, ResetCheck, "cascade update's remake check");
            hookGlobal = interop.HookFromAddress<InitDelegate>(global, InitGlobal);
            hookNearFar = interop.HookFromAddress<InitDelegate>(nearFar, InitNearFar);
            hookCascade = interop.HookFromAddress<CascadeDelegate>(cascade, Cascade);
            hookGlobal.Enable();
            hookNearFar.Enable();
            hookCascade.Enable();
            Status = "Ready";
        }
        catch (Exception ex)
        {
            hookGlobal?.Dispose(); hookNearFar?.Dispose(); hookCascade?.Dispose();
            hookGlobal = hookNearFar = null; hookCascade = null;
            Status = "Not installed: " + ex.Message;
        }
    }

    private static void Check(nint pristine, byte[] bytes, string what)
    {
        if (pristine == 0 || !new ReadOnlySpan<byte>((void*)pristine, bytes.Length).SequenceEqual(bytes))
            throw new InvalidOperationException($"the game's {what} differs from what was checked.");
    }

    /// <summary>Called every frame.</summary>
    public void Set(bool on, Sizes ask, bool fit, long budgetMb, long usageMb, bool loading, bool betterShadows, int cascades, float reach)
    {
        var wantActive = on && Installed && !betterShadows && !disposed;
        var r = planner.Step(wantActive, ask, fit, budgetMb, usageMb, loading, cascades, reach, Environment.TickCount64,
                             () => { var c = CurrentCounts(); return (c, CurrentMb(c)); });
        if (r > 0) Volatile.Write(ref plan, new Plan { Active = planner.Active, Size = planner.Size, Cascades = planner.Cascades, Reach = planner.Reach });
        if (r == 2) resetWanted = true;
    }

    /// <summary>The plan, from the settings and the add-on's reading, on the framework thread.</summary>
    internal sealed class Planner
    {
        public const long WaitForReadingMs = 10000;
        public bool Active;
        public Sizes Size;
        public int Cascades;
        public float Reach = 1f;
        public Sizes Want;
        public bool Fitted;
        public string FitNote = "";
        public bool Waiting => pending && waitStart != 0;
        private Sizes lastAsk;
        private bool lastFit, wasLoading, pending;
        private long waitStart;

        /// <summary>0 nothing changed; 1 the plan changed, no remake; 2 the plan changed and the maps are to be remade.</summary>
        public int Step(bool wantActive, Sizes ask, bool fit, long budgetMb, long usageMb, bool loading, int cascades, float reach, long now,
                        Func<(Counts c, long nowMb)> current)
        {
            if (wantActive != Active || ask != lastAsk || fit != lastFit || (loading && !wasLoading && wantActive)) pending = true;
            wasLoading = loading;
            var reading = budgetMb > 0 && usageMb > 0;
            if (pending)
            {
                var wait = wantActive && fit && !reading;
                if (wait && waitStart == 0) waitStart = now;
                if (!wait || now - waitStart >= WaitForReadingMs)
                {
                    pending = false;
                    waitStart = 0;
                    lastAsk = ask; lastFit = fit;
                    var size = ask;
                    var fitted = false;
                    FitNote = "";
                    if (wantActive && fit && reading)
                    {
                        var (c, nowMb) = current();
                        size = FitSizes(ask, usageMb, budgetMb, nowMb, c, out fitted);
                        if (fitted) FitNote = $"kept within video memory: {Describe(size)} instead of {Describe(ask)}";
                    }
                    else if (wantActive && fit) FitNote = "no video memory reading (add-on 1.17 needed): the sizes as asked";
                    Fitted = fitted;
                    Want = size;
                    if (wantActive != Active || size != Size)
                    {
                        var remake = wantActive || Active;
                        Active = wantActive; Size = size; Cascades = cascades; Reach = reach;
                        return remake ? 2 : 1;
                    }
                }
            }
            if (Cascades != cascades || Reach != reach) { Cascades = cascades; Reach = reach; return 1; }
            return 0;
        }
    }

    internal static string Describe(Sizes s)
        => $"sun {s.Sun}{(s.Atlas > 0 ? $" (its atlas {AtlasOf(s)}: the rays fill it)" : "")}, lamps {s.Lamps}, scenery {s.Scenery}";

    /// <summary>A size from the settings.</summary>
    internal static int MapSize(int v, int min)
    {
        var s = Math.Clamp(min, 1, Max);
        while (s < Max && s < v) s *= 2;
        return s;
    }

    /// <summary>The sun's cascades' atlas (width, height) for a width asked.</summary>
    internal static (int W, int H) SunDims(int w, int strips, bool strongest)
    {
        if (strongest) { var s = Math.Min(3276, w); return (s, 5 * s); }
        return (w, (int)Math.Min(Max, (long)w * Math.Max(1, strips)));
    }

    /// <summary>The distance ring's maps for a scenery size.</summary>
    internal static (int W, int H) DistDims(int s) { var w = Math.Min(Max, 2 * s); return (w, Math.Max(1, w / 4)); }

    /// <summary>The D16 maps' memory (MB) for the given sizes and counts.</summary>
    internal static long Mb(Sizes s, Counts c)
    {
        var (sw, sh) = SunDims(AtlasOf(s), c.Strips, c.Strongest);
        var cw = SunDims(s.Sun, c.Strips, c.Strongest).W;
        var (dw, dh) = DistDims(s.Scenery);
        long bytes = 2L * ((long)sw * sh + (long)cw * cw)
                   + 2L * c.Ring * ((long)s.Scenery * s.Scenery + (long)dw * dh)
                   + 2L * c.Far * ((long)s.Lamps * s.Lamps);
        return bytes >> 20;
    }

    /// <summary>The largest sizes within the budget.</summary>
    internal static Sizes FitSizes(Sizes want, long usageMb, long budgetMb, long nowMb, Counts c, out bool fitted)
    {
        fitted = false;
        if (budgetMb <= 0 || usageMb <= 0) return want;
        var target = budgetMb - Math.Max(1024L, budgetMb / 10);
        var s = want;
        for (var guard = 0; guard < 16 && usageMb - nowMb + Mb(s, c) > target; guard++)
        {
            Sizes? next = null;
            var mb = Mb(s, c);
            foreach (var cand in Steps(s))
                if (Mb(cand, c) < mb) { next = cand; break; }
            if (next == null) break;
            s = next.Value;
            fitted = true;
        }
        return s;
    }

    private static IEnumerable<Sizes> Steps(Sizes s)
    {
        if (s.Lamps > 4096) yield return s with { Lamps = s.Lamps / 2 };
        if (s.Scenery > 4096) yield return s with { Scenery = s.Scenery / 2 };
        if (s.Sun > 8192) yield return s with { Sun = s.Sun / 2 };
        if (s.Lamps > 2048) yield return s with { Lamps = s.Lamps / 2 };
        if (s.Sun > 4096) yield return s with { Sun = s.Sun / 2 };
    }

    internal Counts CurrentCounts()
    {
        var rtm = (byte*)RenderTargetManager.Instance();
        if (rtm == null) return new Counts(4, 20, 5, false);
        int ring = 0, far = 0;
        for (var i = 0; i < NearMax; i++) if (*(nint*)(rtm + NearDs + 8 * i) != 0) ring++;
        for (var i = 0; i < FarMax; i++) if (*(nint*)(rtm + FarDs + 8 * i) != 0) far++;
        var strips = gameStrips;
        var sm = lastSm;
        var strongest = sm != 0 && *(int*)(sm + Softening) == 3;
        return new Counts(ring > 0 ? ring : 4, far > 0 ? far : 20, strips, strongest);
    }

    /// <summary>The D16 maps there now (MB), from the size fields and the slots in use.</summary>
    internal long CurrentMb(Counts c)
    {
        var rtm = (byte*)RenderTargetManager.Instance();
        if (rtm == null) return 0;
        long b = 0;
        int gw = *(int*)(rtm + GlobalSize), gh = *(int*)(rtm + GlobalSize + 4);
        if (*(nint*)(rtm + GlobalSlots + 8) != 0) b += 2L * gw * gh;
        var cw = charWidth > 0 ? charWidth : gw;
        if (*(nint*)(rtm + GlobalSlots + 24) != 0) b += 2L * cw * cw;
        b += 2L * c.Ring * ((long)*(int*)(rtm + NearSize) * *(int*)(rtm + NearSize + 4) + (long)*(int*)(rtm + DistSize) * *(int*)(rtm + DistSize + 4));
        b += 2L * c.Far * ((long)*(int*)(rtm + FarSize) * *(int*)(rtm + FarSize + 4));
        return b >> 20;
    }

    /// <summary>The game's size fields now.</summary>
    internal (int, int, int, int, int, int, int, int) SizeFields()
    {
        var rtm = (byte*)RenderTargetManager.Instance();
        if (rtm == null) return default;
        return (*(int*)(rtm + GlobalSize), *(int*)(rtm + GlobalSize + 4), *(int*)(rtm + NearSize), *(int*)(rtm + NearSize + 4),
                *(int*)(rtm + FarSize), *(int*)(rtm + FarSize + 4), *(int*)(rtm + DistSize), *(int*)(rtm + DistSize + 4));
    }

    /// <summary>What the zoom is divided by before the game's cascade update (BetterShadows: W / 2048, an integer division).</summary>
    internal static float ZoomDivisor(int w) => w > 2048 ? (float)((ulong)w / 2048UL) : 1f;

    /// <summary>The factor the game's five cascade distances are multiplied by after its update, and the blending (NaN: the game's).</summary>
    internal static float CascadeFactor(int w, int h, int mode, float reach, out float blending)
    {
        blending = float.NaN;
        var ratio = 1f;
        if (mode == 1)
        {
            var size = (ulong)Math.Max(0, w) * (ulong)Math.Max(0, h);
            const ulong def = 2048UL * 10240UL;
            if (size > def)
            {
                var r = MathF.Log2(size / def);
                ratio = MathF.Max(1f, 1f + 0.5f * Math.Clamp(r, 0f, 3f));
                blending = 3f * MathF.Max(1f, r / 2f);
            }
        }
        return ratio * (float.IsFinite(reach) ? Math.Clamp(reach, 0.25f, 4f) : 1f);
    }

    internal delegate nint MakeFn(int w, int h, uint format, uint flags);
    internal delegate void ReleaseFn(nint texture);

    /// <summary>The sun's group at + 0x120.</summary>
    internal static int ReplaceSun(byte* r, int w, int h, int c, MakeFn make, ReleaseFn release)
    {
        if (*(int*)(r + GlobalSize) == w && *(int*)(r + GlobalSize + 4) == h && c == w) return 0;
        var made = new nint[4];
        made[0] = make(w, h, NullTarget, FlagRt);
        made[1] = make(w, h, Depth16, FlagDs);
        made[2] = make(c, c, NullTarget, FlagRt);
        made[3] = make(c, c, Depth16, FlagDs);
        if (made[0] == 0 || made[1] == 0 || made[2] == 0 || made[3] == 0)
        {
            foreach (var t in made) if (t != 0) release(t);
            return -1;
        }
        for (var i = 0; i < 4; i++) Swap(r + GlobalSlots + 8 * i, made[i], release);
        *(int*)(r + GlobalSize) = w; *(int*)(r + GlobalSize + 4) = h;
        return 1;
    }

    /// <summary>One of the lamps' groups.</summary>
    internal static int ReplaceGroup(byte* r, int rtSlot, int dsSlot, int dsMax, int w, int h, int field, MakeFn make, ReleaseFn release)
    {
        if (*(int*)(r + field) == w && *(int*)(r + field + 4) == h) return 0;
        var n = 0;
        while (n < dsMax && *(nint*)(r + dsSlot + 8 * n) != 0) n++;
        if (n == 0) return 0;
        var made = new nint[1 + n];
        var all = true;
        made[0] = make(w, h, NullTarget, FlagRt);
        all &= made[0] != 0;
        for (var i = 0; i < n && all; i++) { made[1 + i] = make(w, h, Depth16, FlagDs); all &= made[1 + i] != 0; }
        if (!all)
        {
            foreach (var t in made) if (t != 0) release(t);
            return -1;
        }
        Swap(r + rtSlot, made[0], release);
        for (var i = 0; i < n; i++) Swap(r + dsSlot + 8 * i, made[1 + i], release);
        *(int*)(r + field) = w; *(int*)(r + field + 4) = h;
        return 1;
    }

    private static void Swap(byte* slot, nint now, ReleaseFn release)
    {
        var old = *(nint*)slot;
        *(nint*)slot = now;
        if (old != 0) release(old);
    }

    private static readonly MakeFn GameMake = MakeTexture;
    private static readonly ReleaseFn GameRelease = ReleaseTexture;
    private static nint MakeTexture(int w, int h, uint format, uint flags)
    {
        var dev = KernelDevice.Instance();
        if (dev == null) return 0;
        int* size = stackalloc int[2];
        size[0] = w; size[1] = h;
        return (nint)dev->CreateTexture2D(size, 1, (TextureFormat)format, (TextureFlags)flags, 3);
    }
    private static void ReleaseTexture(nint t) { if (t != 0) ((Texture*)t)->DecRef(); }

    private (int W, int H) RuleDims(byte* rtm, Sizes s, bool strongest)
    {
        var now = (W: *(int*)(rtm + GlobalSize), H: *(int*)(rtm + GlobalSize + 4));
        return s.Atlas > 0 && now == SunDims(AtlasOf(s), gameStrips, strongest) ? SunDims(s.Sun, gameStrips, strongest) : now;
    }
    private void Cascade(nint sm, float zoom)
    {
        lastSm = sm;
        var p = Volatile.Read(ref plan);
        var on = p.Active;
        var strongest = sm != 0 && *(int*)(sm + Softening) == 3;
        if (on && lastStrongest.HasValue && lastStrongest.Value != strongest) resetWanted = true;
        lastStrongest = sm != 0 ? strongest : lastStrongest;
        if (resetWanted && sm != 0)
        {
            resetWanted = false;
            *(byte*)(sm + ResetFlag) = 1;
        }
        var rtm = (byte*)RenderTargetManager.Instance();
        if (on && p.Cascades == 1 && rtm != null) zoom /= ZoomDivisor(RuleDims(rtm, p.Size, strongest).W);
        hookCascade!.Original(sm, zoom);
        if (!on || sm == 0 || rtm == null) { LastRatio = 0f; BlendingBack(sm); return; }
        try
        {
            var (gw, gh) = RuleDims(rtm, p.Size, strongest);
            var k = CascadeFactor(gw, gh, p.Cascades, p.Reach, out var blending);
            if (float.IsFinite(blending))
            {
                if (float.IsNaN(gameBlending)) gameBlending = *(float*)(sm + Blending);
                *(float*)(sm + Blending) = ourBlending = blending;
            }
            else BlendingBack(sm);
            if (k != 1f)
                for (var i = 0; i < 5; i++) *(float*)(sm + CascadeDistances + 4 * i) *= k;
            LastRatio = k;
        }
        catch (Exception ex) { Error = "cascades: " + ex.Message; }
    }

    private void BlendingBack(nint sm)
    {
        if (sm == 0 || float.IsNaN(gameBlending)) return;
        if (*(float*)(sm + Blending) == ourBlending) *(float*)(sm + Blending) = gameBlending;
        gameBlending = float.NaN;
    }

    private byte InitGlobal(nint rtm, int* size)
    {
        var ok = hookGlobal!.Original(rtm, size);
        Remakes++;
        if (ok != 0 && size != null && size[0] > 0) gameStrips = Math.Clamp(size[1] / size[0], 1, 8);
        charWidth = 0;
        var p = Volatile.Read(ref plan);
        if (ok == 0 || !p.Active || rtm == 0 || size == null) return ok;
        Error = "";
        try
        {
            var strips = gameStrips;
            var sm = lastSm;
            var strongest = sm != 0 && *(int*)(sm + Softening) == 3;
            var (w, h) = SunDims(AtlasOf(p.Size), strips, strongest);
            var c = SunDims(p.Size.Sun, strips, strongest).W;
            var done = ReplaceSun((byte*)rtm, w, h, c, GameMake, GameRelease);
            if (done > 0) charWidth = c;
            Count(done, $"the sun's maps at {w} x {h}");
        }
        catch (Exception ex) { Error = "sun maps: " + ex.Message; }
        return ok;
    }

    private byte InitNearFar(nint rtm, int* size)
    {
        var ok = hookNearFar!.Original(rtm, size);
        Remakes++;
        var p = Volatile.Read(ref plan);
        if (ok == 0 || !p.Active || rtm == 0) return ok;
        try
        {
            var r = (byte*)rtm;
            var s = p.Size.Scenery;
            var (dw, dh) = DistDims(s);
            Count(ReplaceGroup(r, NearRt, NearDs, NearMax, s, s, NearSize, GameMake, GameRelease), $"the lamps' scenery maps at {s} x {s}");
            Count(ReplaceGroup(r, FarRt, FarDs, FarMax, p.Size.Lamps, p.Size.Lamps, FarSize, GameMake, GameRelease),
                  $"the lamps' character maps at {p.Size.Lamps} x {p.Size.Lamps}");
            Count(ReplaceGroup(r, DistRt, DistDs, DistMax, dw, dh, DistSize, GameMake, GameRelease), $"the far lamps' scenery maps at {dw} x {dh}");
        }
        catch (Exception ex) { Error = "lamp maps: " + ex.Message; }
        return ok;
    }

    private void Count(int result, string what)
    {
        if (result > 0) { Replaced++; replacedAny = true; }
        else if (result < 0) { Kept++; Error = what + " couldn't be made (video memory?): the game's kept"; }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        Volatile.Write(ref plan, new Plan());
        var sm = lastSm;
        if (replacedAny && sm != 0)
        {
            try { *(byte*)(sm + ResetFlag) = 1; } catch {   }
        }
        hookCascade?.Disable();
        try { BlendingBack(sm); } catch {   }
        hookGlobal?.Disable(); hookNearFar?.Disable();
        hookCascade?.Dispose(); hookGlobal?.Dispose(); hookNearFar?.Dispose();
    }
}
