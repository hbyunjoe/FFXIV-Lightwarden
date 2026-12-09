using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using Dalamud.Hooking;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Graphics.Kernel;
using KernelDevice = FFXIVClientStructs.FFXIV.Client.Graphics.Kernel.Device;
using RenderTargetManager = FFXIVClientStructs.FFXIV.Client.Graphics.Render.RenderTargetManager;

namespace Lightwarden;

// (plugin 1.17) The game's shadow maps sized by Lightwarden, instead of BetterShadows (Drahsid's plugin: its hooks and its dynamic
// cascade rule are followed here; read from its source, github.com/Drahsid/bettershadows at 1ae5e9d, and from the game's exe, the
// RVAs below are 7.58's, the Oct 16, 2026 build's in brackets).
//
// How the game makes them (RenderTargetManager, rtm):
// - InitializeShadowmap(rtm, (W, H)) (0x2D98F0 [0x2D9CA0]), W = 512/1024/2048 by the game's Shadow Resolution, H = (cascades + 1) W: + 0x120 a
//   null target W x H, + 0x128 the sun's cascades (D16, W x H, one strip per cascade), + 0x130 a null target W x W, + 0x138 the
//   character close-up map (D16, W x W); + 0x430 = (W, H).
// - InitializeShadowmapNearFar(rtm, (W, W)) (0x2D9D30 [0x2DA0E0]), W = max(1024, the same): "near" 2W x 2W (+ 0x158 null, then up to 4 D16 at
//   + 0x160: the scenery maps of the 4 nearest shadowed lamps, a ring of one per frame in flight), "far" W x W (+ 0x180 null, then 20
//   D16 at + 0x188: each shadowed lamp's character map; 1 if lamps share one), "distance" 4W x W (+ 0x228 null, then up to 4 D16 at
//   + 0x230: the scenery maps of lamps 5-20); + 0x438 / + 0x440 / + 0x448 their sizes, which the game lays every map of a group out on.
// - Format 0x5100 is a null target: the game's texture code (0x2185D0 [0x2185C0]) makes no D3D texture for it. Only the D16 maps take memory:
//   BetterShadows at 16384 everywhere made 29 maps of 512 MB (14.5 GB), and its Shadow Map Combat Override kept a second set for
//   combat, swapped in as a fight starts and out as it ends: the 2026-11-06 stutter in fights (The Lochs).
// - ShadowManager + 0x5C set: the game's next UpdateCascadeValues (0x2BC3A0 [0x2BC6E0]) makes both again (0x2BC2B0, 0x2BC310 [0x2BC5F0, 0x2BC650]), then clears it.
//
// What this does: the game's own functions run first (everything they do stays the game's), then, when on, each group's maps are
// replaced by Lightwarden's sizes, all of a group or none (any that can't be made: the group stays the game's), and its size field
// set. The slots own the maps from then on: the game lets them go at its next remake (turning this off, or a setting changing: a
// short pause while the maps are made). The sizes per kind (a frame of the 21:46:59 capture used 9 of BetterShadows' 29):
// - the sun: the cascades' atlas and the character close-up map (whose texel size and viewport the game takes from its own textures);
// - lamps on characters: the 20 lamp character maps, whose faces Sharper lamp shadow maps (LampShadowSize) sizes up to half of it;
// - lamps on scenery: the near ring S x S, the distance ring min(16384, 2S) x S/2 (the game's 4:1 shape, which BetterShadows' squares
//   stretched to 1024 x 4096 faces).
// Kept within Windows' video memory budget for the game (add-on 1.17's reading) when asked: lamps, then scenery, then the sun step
// down until the game's projected use fits, at the moments a remake happens anyway.
// Cascades: the game's own, or BetterShadows' dynamic rule (the zoom / (W / 2048) before the game's call, the distances x
// max(1, 1 + 0.5 clamp(log2(W H / (2048 x 10240)), 0, 3)) and the blending 3 max(1, log2(..) / 2) after), times Reach.
// Never while BetterShadows is loaded: both change the same code, and with this one's hooks outermost it would let go of
// BetterShadows' own maps.
internal sealed unsafe class ShadowMapSizes : IDisposable
{
    // (plugin 1.23) found by the game-memory self-test (GameSelfTest.cs): probes shadowmap.init, shadowmap.init_near_far and
    // shadowmap.cascade (7.58: 0x2D98F0, 0x2D9D30, 0x2BC3A0; Oct 16 build: 0x2D9CA0, 0x2DA0E0, 0x2BC6E0), each starting with the bytes
    // below, the cascade's reaching its remake check at +0x28; they're checked here again before the hooks go in
    private const int ResetCheckAt = 0x28;
    private static readonly byte[] InitGlobalStart = Convert.FromHexString("48895C241048896C241848897424205741544155415641574881ECB0000000");
    private static readonly byte[] InitNearFarStart = Convert.FromHexString("48895C24185556574154415541564157488D6C24A04881EC60010000");
    private static readonly byte[] CascadeStart = Convert.FromHexString("4C8BDC49895B104989731855574156498D6BA14881ECD0000000");
    private static readonly byte[] ResetCheck = { 0x80, 0x79, 0x5C, 0x00 };   // cmp byte ptr [rcx+0x5c], 0

    // RenderTargetManager
    internal const int GlobalSlots = 0x120, NearRt = 0x158, NearDs = 0x160, FarRt = 0x180, FarDs = 0x188, DistRt = 0x228, DistDs = 0x230;
    internal const int NearMax = 4, FarMax = 20, DistMax = 4;
    internal const int GlobalSize = 0x430, NearSize = 0x438, FarSize = 0x440, DistSize = 0x448;
    // ShadowManager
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

    /// <summary>The sizes asked for: the sun's (cascades' width and the character map), lamps on characters, lamps on scenery.</summary>
    internal readonly record struct Sizes(int Sun, int Lamps, int Scenery);
    /// <summary>The game's maps' counts and shape: the ring of scenery maps, the lamps' character maps, the sun's strips.</summary>
    internal readonly record struct Counts(int Ring, int Far, int Strips, bool Strongest);

    // what the detours use (one object, swapped whole: the game's thread reads it while the framework thread writes it)
    private sealed class Plan
    {
        public bool Active;
        public Sizes Size;
        public int Cascades;     // 0 the game's own, 1 dynamic
        public float Reach = 1f;
    }
    private Plan plan = new();
    private volatile bool resetWanted;
    private nint lastSm;
    private bool replacedAny;
    private bool? lastStrongest;   // Shadow Softening on Strongest at the last cascade update (null: not seen yet)

    // the framework thread's planning (the review: kept apart, pure, for the tests)
    private readonly Planner planner = new();
    public Sizes Want => planner.Want;
    public bool Fitted => planner.Fitted;
    public string FitNote => planner.FitNote;
    public bool Waiting => planner.Waiting;   // the plan waits for the add-on's first video memory reading
    private int gameStrips = 5;                // (the review) the game's own strip count, from its size at the last remake

    // what happened (the game's thread writes; the UI reads)
    public string Status { get; private set; } = "";
    public string Error { get; private set; } = "";
    public bool Installed => hookGlobal != null && hookNearFar != null && hookCascade != null;
    public bool Active => plan.Active;
    /// <summary>(1.207.3) Shadow Softening was on Strongest at the last cascade update (the warnings at the window's top, Problems.cs).</summary>
    public bool StrongestSeen => lastStrongest == true;
    public long Remakes, Replaced, Kept;   // the game's remakes seen, groups replaced, groups left the game's (couldn't be made)
    public float LastRatio;                 // the dynamic cascades' last factor (0: not used)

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

    // ------------------------------------------------------------------ the plan (framework thread, every frame)

    /// <summary>
    /// Called every frame. on: the feature (and Lightwarden) on; ask: the sizes from the settings (the GPose boost already in);
    /// fit: keep within the budget; budgetMb/usageMb: the add-on's fresh reading (0: none); loading: a loading screen now;
    /// betterShadows: BetterShadows loaded (or gone only just: the caller waits for it to stay gone).
    /// </summary>
    public void Set(bool on, Sizes ask, bool fit, long budgetMb, long usageMb, bool loading, bool betterShadows, int cascades, float reach)
    {
        var wantActive = on && Installed && !betterShadows && !disposed;
        var r = planner.Step(wantActive, ask, fit, budgetMb, usageMb, loading, cascades, reach, Environment.TickCount64,
                             () => { var c = CurrentCounts(); return (c, CurrentMb(c)); });
        if (r > 0) Volatile.Write(ref plan, new Plan { Active = planner.Active, Size = planner.Size, Cascades = planner.Cascades, Reach = planner.Reach });
        if (r == 2) resetWanted = true;
    }

    /// <summary>
    /// The plan, from the settings and the add-on's reading, on the framework thread. A new plan when the switch, the sizes asked or
    /// keeping within memory change, and at each loading screen's start; with keeping within memory on it waits (up to 10 s) for a
    /// reading, so the first sizes are fitted too (the review: at the plugin's start the shared memory isn't mapped yet).
    /// </summary>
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
                        // a remake when it turns on, when its sizes change, and when it turns off (the game's own sizes back); none
                        // while it stays off (the game's sizes either way)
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

    internal static string Describe(Sizes s) => $"sun {s.Sun}, lamps {s.Lamps}, scenery {s.Scenery}";

    /// <summary>A size from the settings: the power of two at or above it (min a power of two), from min to 16384.</summary>
    internal static int MapSize(int v, int min)
    {
        var s = Math.Clamp(min, 1, Max);
        while (s < Max && s < v) s *= 2;
        return s;
    }

    // ------------------------------------------------------------------ sizes and memory (pure: tests)

    /// <summary>The sun's cascades' atlas (width, height) for a width asked: the game's strips, at most 16384 high; Strongest the 1:5
    /// shape of at most 3276 (BetterShadows' rule: the game misbehaves otherwise).</summary>
    internal static (int W, int H) SunDims(int w, int strips, bool strongest)
    {
        if (strongest) { var s = Math.Min(3276, w); return (s, 5 * s); }
        return (w, (int)Math.Min(Max, (long)w * Math.Max(1, strips)));
    }

    /// <summary>The distance ring's maps for a scenery size: the game's 4:1 (2S x S/2), at most 16384 wide and then still 4:1 (the
    /// review: 16384 x 8192 stretched the far lamps' faces 1:2 for 512 MB more).</summary>
    internal static (int W, int H) DistDims(int s) { var w = Math.Min(Max, 2 * s); return (w, Math.Max(1, w / 4)); }

    /// <summary>The D16 maps' memory (MB) for the given sizes and counts. The null targets take none.</summary>
    internal static long Mb(Sizes s, Counts c)
    {
        var (sw, sh) = SunDims(s.Sun, c.Strips, c.Strongest);
        var (dw, dh) = DistDims(s.Scenery);
        long bytes = 2L * ((long)sw * sh + (long)sw * sw)
                   + 2L * c.Ring * ((long)s.Scenery * s.Scenery + (long)dw * dh)
                   + 2L * c.Far * ((long)s.Lamps * s.Lamps);
        return bytes >> 20;
    }

    /// <summary>
    /// The largest sizes within the budget: the game's use after the remake (usage - the maps now + the new ones) kept under the budget
    /// less some room (a tenth, at least 1 GB). Lamps step down first (to 4096), then scenery (to 4096), the sun (to 8192), lamps to
    /// 2048, the sun to 4096; whatever is left over stays.
    /// </summary>
    internal static Sizes FitSizes(Sizes want, long usageMb, long budgetMb, long nowMb, Counts c, out bool fitted)
    {
        fitted = false;
        if (budgetMb <= 0 || usageMb <= 0) return want;
        var target = budgetMb - Math.Max(1024L, budgetMb / 10);
        var s = want;
        for (var guard = 0; guard < 16 && usageMb - nowMb + Mb(s, c) > target; guard++)
        {
            // the first step in the order that frees memory (the review: on Strongest the sun's steps free none)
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

    // ------------------------------------------------------------------ the game's maps now (pointers and sizes only, no textures read)

    internal Counts CurrentCounts()
    {
        var rtm = (byte*)RenderTargetManager.Instance();
        if (rtm == null) return new Counts(4, 20, 5, false);
        int ring = 0, far = 0;
        for (var i = 0; i < NearMax; i++) if (*(nint*)(rtm + NearDs + 8 * i) != 0) ring++;
        for (var i = 0; i < FarMax; i++) if (*(nint*)(rtm + FarDs + 8 * i) != 0) far++;
        var strips = gameStrips;   // (the review: + 0x430 holds Lightwarden's own shape after a remake, 16384 x 16384: 1 strip)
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
        if (*(nint*)(rtm + GlobalSlots + 24) != 0) b += 2L * gw * gw;
        b += 2L * c.Ring * ((long)*(int*)(rtm + NearSize) * *(int*)(rtm + NearSize + 4) + (long)*(int*)(rtm + DistSize) * *(int*)(rtm + DistSize + 4));
        b += 2L * c.Far * ((long)*(int*)(rtm + FarSize) * *(int*)(rtm + FarSize + 4));
        return b >> 20;
    }

    /// <summary>The game's size fields now: sun (w, h), near, far, distance.</summary>
    internal (int, int, int, int, int, int, int, int) SizeFields()
    {
        var rtm = (byte*)RenderTargetManager.Instance();
        if (rtm == null) return default;
        return (*(int*)(rtm + GlobalSize), *(int*)(rtm + GlobalSize + 4), *(int*)(rtm + NearSize), *(int*)(rtm + NearSize + 4),
                *(int*)(rtm + FarSize), *(int*)(rtm + FarSize + 4), *(int*)(rtm + DistSize), *(int*)(rtm + DistSize + 4));
    }

    // ------------------------------------------------------------------ the cascades' rule (pure: tests)

    /// <summary>What the zoom is divided by before the game's cascade update (BetterShadows: W / 2048, an integer division).</summary>
    internal static float ZoomDivisor(int w) => w > 2048 ? (float)((ulong)w / 2048UL) : 1f;

    /// <summary>
    /// The factor the game's five cascade distances are multiplied by after its update, and the blending (NaN: the game's): dynamic,
    /// BetterShadows' rule (max(1, 1 + 0.5 clamp(log2(W H / (2048 x 10240)), 0, 3)), the blending 3 max(1, log2(..) / 2), with its
    /// integer division), times Reach (0.25-4).
    /// </summary>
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

    // ------------------------------------------------------------------ replacing a group's maps (pure on a block: tests)

    internal delegate nint MakeFn(int w, int h, uint format, uint flags);
    internal delegate void ReleaseFn(nint texture);

    /// <summary>
    /// The sun's group at + 0x120: the cascades' (w x h) and the character map (w x w), each a null target and a D16 map, made all or
    /// none; the slots take them, the maps there are released, + 0x430 = (w, h). 1 replaced, 0 already that size, -1 couldn't be made
    /// (the game's kept).
    /// </summary>
    internal static int ReplaceSun(byte* r, int w, int h, MakeFn make, ReleaseFn release)
    {
        if (*(int*)(r + GlobalSize) == w && *(int*)(r + GlobalSize + 4) == h) return 0;
        var made = new nint[4];
        made[0] = make(w, h, NullTarget, FlagRt);
        made[1] = make(w, h, Depth16, FlagDs);
        made[2] = make(w, w, NullTarget, FlagRt);
        made[3] = make(w, w, Depth16, FlagDs);
        if (made[0] == 0 || made[1] == 0 || made[2] == 0 || made[3] == 0)
        {
            foreach (var t in made) if (t != 0) release(t);
            return -1;
        }
        for (var i = 0; i < 4; i++) Swap(r + GlobalSlots + 8 * i, made[i], release);
        *(int*)(r + GlobalSize) = w; *(int*)(r + GlobalSize + 4) = h;
        return 1;
    }

    /// <summary>
    /// One of the lamps' groups: its null target and the D16 maps the game made (the slots in use from the first), all at (w, h) or
    /// none; then its size field. 1 replaced, 0 already that size or no maps, -1 couldn't be made (the game's kept).
    /// </summary>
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

    // the slot takes the new map; the one the game just made there is let go (as the game's own code does)
    private static void Swap(byte* slot, nint now, ReleaseFn release)
    {
        var old = *(nint*)slot;
        *(nint*)slot = now;
        if (old != 0) release(old);
    }

    // the game's own: its texture maker (Device::CreateTexture2D, as the game's calls: one mip, the last argument 3) and release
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

    // ------------------------------------------------------------------ the detours (the game's thread)

    private void Cascade(nint sm, float zoom)
    {
        lastSm = sm;
        var p = Volatile.Read(ref plan);
        var on = p.Active;
        // Shadow Softening to or from Strongest: the sun's maps take another shape (1:5), so they're remade (the game doesn't by itself;
        // BetterShadows does the same)
        var strongest = sm != 0 && *(int*)(sm + Softening) == 3;
        if (on && lastStrongest.HasValue && lastStrongest.Value != strongest) resetWanted = true;
        lastStrongest = sm != 0 ? strongest : lastStrongest;
        if (resetWanted && sm != 0)
        {
            resetWanted = false;
            *(byte*)(sm + ResetFlag) = 1;   // the game's call below remakes the maps (and our detours size them)
        }
        var rtm = (byte*)RenderTargetManager.Instance();
        if (on && p.Cascades == 1 && rtm != null) zoom /= ZoomDivisor(*(int*)(rtm + GlobalSize));
        hookCascade!.Original(sm, zoom);
        if (!on || sm == 0 || rtm == null) { LastRatio = 0f; return; }
        try
        {
            var k = CascadeFactor(*(int*)(rtm + GlobalSize), *(int*)(rtm + GlobalSize + 4), p.Cascades, p.Reach, out var blending);
            if (float.IsFinite(blending)) *(float*)(sm + Blending) = blending;
            if (k != 1f)
                for (var i = 0; i < 5; i++) *(float*)(sm + CascadeDistances + 4 * i) *= k;
            LastRatio = k;
        }
        catch (Exception ex) { Error = "cascades: " + ex.Message; }
    }

    private byte InitGlobal(nint rtm, int* size)
    {
        var ok = hookGlobal!.Original(rtm, size);
        Remakes++;
        if (ok != 0 && size != null && size[0] > 0) gameStrips = Math.Clamp(size[1] / size[0], 1, 8);   // (the game's own shape, on or off)
        var p = Volatile.Read(ref plan);
        if (ok == 0 || !p.Active || rtm == 0 || size == null) return ok;
        Error = "";   // (a remake begins: the sun's group, then the lamps')
        try
        {
            var strips = gameStrips;
            var sm = lastSm;
            var strongest = sm != 0 && *(int*)(sm + Softening) == 3;
            var (w, h) = SunDims(p.Size.Sun, strips, strongest);
            Count(ReplaceSun((byte*)rtm, w, h, GameMake, GameRelease), $"the sun's maps at {w} x {h}");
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

    // ------------------------------------------------------------------

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        Volatile.Write(ref plan, new Plan());
        // the game's own sizes back: its next cascade update remakes the maps without these hooks
        var sm = lastSm;
        if (replacedAny && sm != 0)
        {
            try { *(byte*)(sm + ResetFlag) = 1; } catch { /* unloading */ }
        }
        hookCascade?.Disable(); hookGlobal?.Disable(); hookNearFar?.Disable();
        hookCascade?.Dispose(); hookGlobal?.Dispose(); hookNearFar?.Dispose();
    }
}
