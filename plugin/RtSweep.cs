using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Lightwarden;

public sealed partial class Plugin
{
    internal const int SweepRt = 2;

    /// <summary>The page's switches the sweep tries, by their own names.</summary>
    private sealed class RtTries
    {
        public bool Master, Sun, Lamps, Reg, Chara, Refl, Full, Water, M2, Gi, Pass, Shine, Paths, HitGame, Tex, Glass, Glow, Rr, RrKept, RrRaw, Aim, One, Maps;
        public bool Late, Shared, Direct, Rest, Own, Rough, Join;
        public bool Still, AoRest;
        public bool Lean, Known, Room;
        public bool Sorted, HalfRays, CellTurns, Packed, LeftList, AimList;
        public bool Places, FarHalf, NoSearch, NoContact; public float Fine;
        public bool PeopleGo;
        public bool SunFirst;
        public bool Moved;
        public bool Leaves;
        public bool RoomBig, FewLooks, PathPick; public float KeptPlain;
        public bool Mirrors, Semi, NoLook, Compute;
        public bool SkyWay, FogSeen;
        public bool Floors;
        public bool AirPeople;
        public bool FarWater;
        public bool HairSkin;
        public bool Worn;
        public bool CalmGi;
        public bool RrWater;
        public bool FineShine;
        public int Clean;
        public bool OnePath, OneGo, Quarter;
        public bool ShineAim;
        public bool Faint, LeafCells, Calm, Learn;
        public bool Worth, PathAll;
        public bool SkyAll;
        public bool First;
        public bool Unread;
        public bool SunLeft;
        public bool Holes;
        public bool Blurry, MadeTried, MadeLow;
        public bool Tells, AoAlone, Blades, BladesGi;
        public bool Ground;
        public bool Behind;
        public bool Regen, RegenRefl;
        public int How, RaysFor, Bounces;
        public int Level = -1;
        public bool Once => Shared || Direct || Rest || Own || Rough || Join || AoRest;
        public void Twice() => Shared = Direct = Rest = Own = Rough = Join = AoRest = false;

        public static RtTries Of(Plugin p) => new()
        {
            Master = p.rtMaster, Sun = p.rtSun, Lamps = p.rtLamps, Reg = p.rtReg, Chara = p.rtChara, Refl = p.rtRefl, Full = p.rtReflFull,
            Water = p.rtReflWater, M2 = p.rtM2, Gi = p.rtGi, Pass = p.rtGiPass, Shine = p.rtGiShine, Paths = p.rtPaths, HitGame = p.rtHitGame,
            Bounces = p.rtPathBounces, Regen = p.rtRegen, RegenRefl = p.rtRegenRefl,
            How = p.rtGiHow, RaysFor = p.rtGiRaysFor, Tex = p.rtReflTex, Glass = p.rtGlass, Glow = p.rtGiGlow, Rr = p.rtRr,
            RrKept = p.rtRrKept, RrRaw = p.rtRrRaw, Aim = p.rtGiAim, One = p.rtOneLight, Maps = p.rtNoSunMaps,
            Late = p.rtLate, Shared = p.rtShared, Direct = p.rtDirect, Rest = p.rtRest, Own = p.rtOwnBase, Rough = p.rtRough, Join = p.rtJoin,
            Still = p.rtStill, AoRest = p.rtAoRest, Mirrors = p.rtMirrorPaths, Semi = p.rtLightSemi, NoLook = p.rtNoLook,
            Compute = p.rtCompute, Lean = p.rtLean, Known = p.rtKnown, Room = p.rtRoom,
            SkyWay = p.rtSkyWay, FogSeen = p.rtFogSeen,
            Floors = p.rtFloors,
            AirPeople = p.rtAirPeople,
            FarWater = p.rtFarWater,
            HairSkin = p.rtHairSkin,
            Worn = p.rtWorn,
            CalmGi = p.rtCalmGi, Clean = p.rtRrClean,
            RrWater = p.rtRrWater,
            FineShine = p.rtFineShine,
            OnePath = p.rtOnePath, OneGo = p.rtOneGo, Quarter = p.rtQuarter,
            ShineAim = p.rtShineAim,
            Faint = p.rtFaintTurns, LeafCells = p.rtLeafCells, Calm = p.rtCalmTurns, Learn = p.rtLearn,
            Worth = p.rtByWorth, PathAll = p.rtPathAll,
            SkyAll = p.rtSkyAll, First = p.rtLightFirst,
            Unread = p.rtUnreadRests, Holes = p.rtLeafHoles,
            SunLeft = p.rtSunLeft,
            Blurry = p.rtBlurryTurns, MadeLow = p.rtMadeLow,
            Tells = p.rtTells, AoAlone = p.rtAoAlone, Blades = p.rtBlades, BladesGi = p.rtBladesGi,
            Ground = p.rtGround,
            Behind = p.rtBehind,
            Leaves = p.rtLeaves, RoomBig = p.rtRoomBig, FewLooks = p.rtFewLooks, PathPick = p.rtPathPick, KeptPlain = p.rtRrKeptPlain,
            AimList = p.rtAimList, LeftList = p.rtLeftList, Packed = p.rtPacked, Sorted = p.rtSorted, HalfRays = p.rtHalfRays, CellTurns = p.rtCellTurns, Places = p.rtPlaces, PeopleGo = p.rtPeopleGo, Moved = p.rtMoved, SunFirst = p.rtSunFirst, FarHalf = p.rtFarHalf, NoSearch = p.rtNoSearch, NoContact = p.rtNoContact, Fine = p.rtGiFine,
        };
        public void Into(Plugin p)
        {
            p.RtTriesLevel(Level);
            if (Level >= 0) { p.rtMaster = Master; p.rtMadeTried = MadeTried; return; }
            p.rtMaster = Master; p.rtSun = Sun; p.rtLamps = Lamps; p.rtReg = Reg; p.rtChara = Chara; p.rtRefl = Refl; p.rtReflFull = Full;
            p.rtReflWater = Water; p.rtM2 = M2; p.rtGi = Gi; p.rtGiPass = Pass; p.rtGiShine = Shine; p.rtPaths = Paths; p.rtHitGame = HitGame;
            p.rtPathBounces = Bounces; p.rtRegen = Regen; p.rtRegenRefl = RegenRefl;
            p.rtGiHow = How; p.rtGiRaysFor = RaysFor; p.rtReflTex = Tex; p.rtGlass = Glass; p.rtGiGlow = Glow; p.rtRr = Rr;
            p.rtRrKept = RrKept; p.rtRrRaw = RrRaw; p.rtGiAim = Aim; p.rtOneLight = One; p.rtNoSunMaps = Maps;
            p.rtLate = Late; p.rtShared = Shared; p.rtDirect = Direct; p.rtRest = Rest; p.rtOwnBase = Own; p.rtRough = Rough; p.rtJoin = Join;
            p.rtStill = Still; p.rtAoRest = AoRest; p.rtMirrorPaths = Mirrors; p.rtLightSemi = Semi; p.rtNoLook = NoLook;
            p.rtCompute = Compute; p.rtLean = Lean; p.rtKnown = Known; p.rtRoom = Room;
            p.rtSkyWay = SkyWay; p.rtFogSeen = FogSeen;
            p.rtFloors = Floors;
            p.rtAirPeople = AirPeople;
            p.rtFarWater = FarWater;
            p.rtHairSkin = HairSkin;
            p.rtWorn = Worn;
            p.rtCalmGi = CalmGi; p.rtRrClean = Clean;
            p.rtRrWater = RrWater;
            p.rtFineShine = FineShine;
            p.rtOnePath = OnePath; p.rtOneGo = OneGo; p.rtQuarter = Quarter;
            p.rtShineAim = ShineAim;
            p.rtFaintTurns = Faint; p.rtLeafCells = LeafCells; p.rtCalmTurns = Calm; p.rtLearn = Learn;
            p.rtByWorth = Worth; p.rtPathAll = PathAll;
            p.rtSkyAll = SkyAll; p.rtLightFirst = First;
            p.rtUnreadRests = Unread; p.rtLeafHoles = Holes;
            p.rtSunLeft = SunLeft;
            p.rtBlurryTurns = Blurry; p.rtMadeTried = MadeTried; p.rtMadeLow = MadeLow;
            p.rtTells = Tells; p.rtAoAlone = AoAlone; p.rtBlades = Blades; p.rtBladesGi = BladesGi;
            p.rtGround = Ground;
            p.rtBehind = Behind;
            p.rtLeaves = Leaves; p.rtRoomBig = RoomBig; p.rtFewLooks = FewLooks; p.rtPathPick = PathPick; p.rtRrKeptPlain = KeptPlain;
            p.rtAimList = AimList; p.rtLeftList = LeftList; p.rtPacked = Packed; p.rtSorted = Sorted; p.rtHalfRays = HalfRays; p.rtCellTurns = CellTurns; p.rtPlaces = Places; p.rtPeopleGo = PeopleGo; p.rtMoved = Moved; p.rtSunFirst = SunFirst; p.rtFarHalf = FarHalf; p.rtNoSearch = NoSearch; p.rtNoContact = NoContact; p.rtGiFine = Fine;
        }
    }
    private RtTries? rtTries;
    private (bool Rr, bool Paths, bool Still, bool Compare, bool BlurCompare, int View)? rtTriesHad;
    private readonly List<string> rtTriesWords = new();
    internal bool RtSweepShort;
    private List<(System.Reflection.FieldInfo F, object? V)>? rtTriesMine;
    private int rtTriesLevel = -1, rtTriesMyLevel = RtLevels.Own;
    private void RtTriesLevel(int level)
    {
        if (level == rtTriesLevel) return;
        if (rtTriesMine != null) { foreach (var (f, v) in rtTriesMine) f.SetValue(this, v); rtTriesMine = null; }
        if (level >= 0)
        {
            rtTriesMine = RtLevels.Fields().Distinct().Select(n => { var f = RtLevels.Field(n); return (f, f.GetValue(this)); }).ToList();
            RtLevels.Set(this, level);
        }
        rtTriesLevel = level;
    }

    /// <summary>Asked for on the page.</summary>
    internal void AskRtSweep(bool brief = false)
    {
        if (SweepRunning || sweepAsked) return;
        RtSweepShort = brief;
        SweepOnly = SweepRt;
        AskSweep();
    }
    internal bool RtSweepAsked { get; private set; }

    /// <summary>The stand-in made from the page's switches as they are (StartSweep).</summary>
    private object RtTriesBegin()
    {
        rtTriesWords.Clear();
        rtTriesNow = "";
        rtTriesLevel = -1; rtTriesMine = null;
        rtTriesMyLevel = RtLevels.Now(this);
        rtTriesHad = (rtRr, rtPaths, rtGiStill, rtGiCompare, rtM2BlurCompare, rtGiView);
        var paths = rtPaths && rtGi && rtRr && rtRrKept && rtPacked && AddonMinorNow >= RtPathListAddon;
        rtTriesWords.Add("measured with the slow reference and the compare views off; ray reconstruction as you have it: " + (rtRr ? "on" : "off")
            + "; the paths (M4) " + (paths ? $"as you have them: on, {rtPathBounces} bounce(s)"
            : "off but for their own rows; you had them " + (rtPaths ? "on" : "off")));
        rtPaths = paths;
        rtGiStill = rtGiCompare = rtM2BlurCompare = false; rtGiView = 0;
        rtTries = RtTries.Of(this);
        var lines = RtLightLines();
        rtHadLight = lines.Exists(l => l.StartsWith("Bounced light from rays: on", StringComparison.Ordinal));
        rtHadRr = lines.Exists(l => l.StartsWith("Ray reconstruction (Direct3D 12): running", StringComparison.Ordinal));
        rtHolesIn = lines.Exists(l => l.StartsWith("The holes in leaves known to the card: in use", StringComparison.Ordinal));
        return rtTries;
    }
    internal bool rtMadeTried;
    private bool rtHadLight, rtHadRr, rtHolesIn;

    /// <summary>(package 215) Whether rays that ran when the sweep began, and are switched on again, are still on their way back.</summary>
    private bool RtStillComing()
    {
        if (rtTries is not { Master: true }) return false;
        var lines = RtLightLines();
        return (rtHadLight && !lines.Exists(l => l.StartsWith("Bounced light from rays: on", StringComparison.Ordinal)))
            || (rtHadRr && !lines.Exists(l => l.StartsWith("Ray reconstruction (Direct3D 12): running", StringComparison.Ordinal)))
            || lines.Exists(l => l.Contains(": being made", StringComparison.Ordinal));
    }

    /// <summary>(package 206) what the mirrored rays need to go with the others (rt_gi.hpp's gi_one_kind).</summary>
    private bool OnePathFits(RtTries t) => t.M2 && t.Paths && t.RrKept && t.Own && t.Packed && t.Shared && t.Lean && t.Full && t.Tex && rtM2Each && rtGiHits
        && rtReflGlow && rtReflBack && AddonMinorNow >= RtOnePathAddon;

    /// <summary>Its rows: each part that is on, off; and the bounced light's other ways in place of the one he has.</summary>
    private List<SweepRow> RtTriesRows()
    {
        var t = rtTries!;
        const string tab = "Path tracing";
        bool on = t.Master && rtWorld, gi = on && t.Gi, refl = on && t.Refl, rr = gi && t.Rr && !RtRegenOn, regen = gi && t.Regen && Card.Rx9000;
        var levels = new List<SweepRow>();
        for (var l = RtLevels.Ultra; l >= RtLevels.Low; l--)
        {
            var level = l;
            levels.Add(new SweepRow("Quality: " + RtLevels.Names[l], tab, () => on && rtTriesMyLevel != level, () => t.Level = level,
                () => RtLevels.Names[rtTriesMyLevel] + " -> " + RtLevels.Names[level], cheaper: true));
        }
        if (RtSweepShort)
        {
            levels.AddRange(new SweepRow[]
            {
                new("Bounced light", tab, () => gi, () => t.Gi = false, () => "the GI's and AO's own"),
                new("Reflections (and the water's)", tab, () => refl, () => t.Refl = false),
                new("Water", tab, () => refl && t.Water, () => t.Water = false),
                new("Shadows", tab, () => on && (t.Sun || t.Lamps || t.Reg), () => t.Sun = t.Lamps = t.Reg = false),
                new("Ray Reconstruction (off: Lightwarden's own filters, and DLSS)", tab, () => rr, () => t.Rr = false),
                new("Ray Regeneration (off: Lightwarden's own filters)", tab, () => regen, () => t.Regen = false),
                new("Ray Regeneration for the reflections", tab, () => regen && refl && t.RegenRefl, () => t.RegenRefl = false, () => "Lightwarden's own filters"),
                new("Frame generation", tab, () => rtMade && AddonMinorNow >= RtMadeAddon, () => t.MadeTried = true, () => "off -> on", cheaper: true),
            });
            return levels;
        }
        var rows = new List<SweepRow>(levels)
        {
            new("The bounced light and its shade (M3)", tab, () => gi, () => t.Gi = false, () => "the GI's and AO's own"),
            new("Rough surfaces mirror it too", tab, () => gi && t.Shine, () => t.Shine = false),
            new("The finished reflections (M2)", tab, () => refl && t.M2, () => t.M2 = false),
            new("Glass panes on the screen", tab, () => refl && t.M2 && t.Glass, () => t.Glass = false),
            new("The reflections' rays (and the water's)", tab, () => refl, () => t.Refl = false),
            new("The water's rays", tab, () => refl && t.Water, () => t.Water = false),
            new("The game's lamps on what the rays hit", tab, () => on && t.HitGame, () => t.HitGame = false),
            new("The game's textures on what the rays hit", tab, () => (refl || gi) && t.Tex, () => t.Tex = false),
            new("The sun's and moon's rays", tab, () => on && t.Sun, () => t.Sun = false),
            new("The lamps' rays (both kinds)", tab, () => on && (t.Lamps || t.Reg), () => t.Lamps = t.Reg = false),
            new("People in the rays", tab, () => on && t.Chara, () => t.Chara = false),
            new("Ray reconstruction (off: REBLUR and DLSS)", tab, () => rr, () => t.Rr = false),
            new("AMD's Ray Regeneration (off: REBLUR)", tab, () => regen, () => t.Regen = false),
            new("... for the reflections", tab, () => regen && refl && t.RegenRefl, () => t.RegenRefl = false, () => "REBLUR"),
            new("... its rays kept and shuffled", tab, () => rr && t.RrKept, () => t.RrKept = false),
            new("... of those, the second look at a quarter of the kept light", tab, () => rr && t.RrKept && t.Own, () => t.NoLook = true),
            new("... the shadows to it as the rays have them", tab, () => rr && t.RrRaw, () => t.RrRaw = false),
            new("All lamps in one pass", tab, () => rr && t.One, () => t.One = false),
            new("The lamps on see-through things in that pass too", tab, () => rr && t.One && t.Semi, () => t.Semi = false),
            new("The sun's shadow maps from rays", tab, () => rr && t.Sun && t.Maps, () => t.Maps = false),
            new("What mirrors show gets rays of its own", tab, () => refl && gi && t.Shine && t.Mirrors, () => t.Mirrors = false),
            new("The bounced light goes with the lamps' pass", tab, () => gi && t.Join && t.One && AddonMinorNow >= RtWorthAddon,
                () => { t.Join = false; t.Late = false; }, () => "on -> off", cheaper: true),
            new("The rays' light picked up late", tab, () => gi && t.Late && !(t.Join && t.One), () => t.Late = false, () => "on -> off", cheaper: true),
            new("The rays in shared hand-offs", tab, () => gi && (t.Shared || t.Join), () => t.Shared = t.Join = false, () => "on -> off", cheaper: true),
            new("Blurred reflections lit by the cells", tab, () => refl && gi && t.Shared && t.Lean, () => t.Lean = false, () => "on -> off", cheaper: true),
            new("Bounced rays' lamps from the cells", tab, () => gi && t.Known, () => t.Known = false, () => "on -> off", cheaper: true),
            new("Twice the cells where they are needed", tab, () => gi && t.Room && !t.RoomBig, () => t.Room = false, () => "on -> off", cheaper: true),
            new("The large table of cells everywhere (test)", tab, () => gi && t.How != 1 && AddonMinorNow >= RtNeedAddon, () => t.RoomBig = !t.RoomBig,
                () => t.RoomBig ? "on -> off" : "off -> on", cheaper: true),
            new("People are moved, not built anew", tab, () => on && t.Chara && t.Places, () => t.Places = false, () => "on -> off", cheaper: true),
            new("People's triangles in one go", tab, () => on && t.Chara && t.PeopleGo && AddonMinorNow >= 40034, () => t.PeopleGo = false, () => "on -> off", cheaper: true),
            new("People moved by their joints alone", tab, () => on && t.Chara && t.Places && t.FarHalf && AddonMinorNow >= 40087, () => t.Moved = !t.Moved,
                () => t.Moved ? "on -> off" : "off -> on", cheaper: true),
            new("The small sun maps asked before rays are sent", tab, () => on && t.Sun && t.Maps && rr && AddonMinorNow >= 40061, () => t.SunFirst = !t.SunFirst,
                () => t.SunFirst ? "on -> off" : "off -> on", cheaper: true),
            new("People who stand still are left as they are", tab, () => on && t.Chara && t.Places, () => t.FarHalf = !t.FarHalf,
                () => t.FarHalf ? "on -> off" : "off -> on", cheaper: true),
            new("No search of the screen where a mirrored ray finds nothing", tab, () => refl && t.M2, () => t.NoSearch = !t.NoSearch,
                () => t.NoSearch ? "on -> off" : "off -> on", cheaper: true),
            new("The sun's contact shadows rest beside its rays", tab, () => on && t.Sun, () => t.NoContact = !t.NoContact,
                () => t.NoContact ? "on -> off" : "off -> on", cheaper: true),
            new("Ray reconstruction's rays packed tightly", tab, () => gi && rr && t.RrKept && t.Own && t.Packed && AddonMinorNow >= RtPackedAddon,
                () => t.Packed = false, () => t.Sorted || t.HalfRays ? "on -> off, with what is under it" : "on -> off", cheaper: true),
            new("A new ray for every other pixel (test)", tab, () => gi && rr && t.RrKept && t.Own && t.Packed && AddonMinorNow >= RtPackedAddon, () => { t.HalfRays = !t.HalfRays; if (t.HalfRays) t.Quarter = false; },
                () => t.HalfRays ? t.Quarter ? "every fourth -> each" : "on -> off" : "off -> on", cheaper: true),
            new("A new ray for every fourth pixel (test)", tab,
                () => gi && rr && t.RrKept && t.Own && t.Packed && AddonMinorNow >= RtOnePathAddon,
                () => { t.Quarter = !(t.HalfRays && t.Quarter); t.HalfRays = true; },
                () => t.HalfRays ? t.Quarter ? "every fourth -> every other" : "every other -> every fourth" : "each -> every fourth", cheaper: true),
            new("All rays in one pass (M4, test)", tab, () => gi && rr && refl && OnePathFits(t),
                () => { t.OnePath = !t.OnePath; if (t.OnePath) t.OneGo = false; },
                () => t.OnePath ? "on -> off" : "off -> on", cheaper: true),
            new("... in one go, sorted together (test)", tab, () => gi && rr && refl && OnePathFits(t) && t.Sorted,
                () => { t.OneGo = !(t.OnePath && t.OneGo); t.OnePath = true; },
                () => t.OnePath ? t.OneGo ? "in one go -> beside" : "beside -> in one go" : "off -> on", cheaper: true),
            new("Mirrors look for what glows", tab,
                () => gi && rr && refl && OnePathFits(t) && t.OnePath && t.Glow && t.Aim && AddonMinorNow >= RtShineAddon, () => t.ShineAim = !t.ShineAim,
                () => t.ShineAim ? "on -> off" : "off -> on", cheaper: true),
            new("Fewer rays where they count for little", tab, () => gi && rr && t.RrKept && t.Own && t.Packed && t.HalfRays && AddonMinorNow >= RtWorthAddon,
                () => t.Worth = !t.Worth, () => t.Worth ? "on -> off" : "off -> on", cheaper: true),
            new("Water and glass by the same path (test)", tab,
                () => gi && rr && refl && OnePathFits(t) && t.OnePath && t.Sorted && (t.Water || t.Glass) && AddonMinorNow >= RtWorthAddon,
                () => t.PathAll = !t.PathAll, () => t.PathAll ? "on -> off" : "off -> on"),
            new("What nobody reads isn't drawn", tab, () => t.One && t.Sun && AddonMinorNow >= RtUnreadAddon, () => t.Unread = !t.Unread,
                () => t.Unread ? "on -> off" : "off -> on", cheaper: true),
            new("The game doesn't prepare the sun's shadow maps", tab, () => t.Sun && t.Maps && t.Unread && AddonMinorNow >= SunLeftAddon, () => t.SunLeft = !t.SunLeft,
                () => t.SunLeft ? "on -> off" : "off -> on", cheaper: true),
            new("... and all of it right behind the sun's shadows", tab, () => gi && t.Join && t.One && t.Sun && AddonMinorNow >= RtLightFirstAddon,
                () => t.First = !t.First, () => t.First ? "on -> off" : "off -> on", cheaper: true),
            new("Mirrors show the real sky", tab, () => refl && AddonMinorNow >= RtSkyAllAddon, () => t.SkyAll = !t.SkyAll,
                () => t.SkyAll ? "on -> off" : "off -> on"),
            new("Faint mirrors take turns", tab, () => gi && rr && refl && t.Direct && AddonMinorNow >= RtFaintAddon, () => t.Faint = !t.Faint,
                () => t.Faint ? "on -> off" : "off -> on", cheaper: true),
            new("Blurry mirrors share their rays (test)", tab, () => gi && rr && refl && t.Direct && t.Faint && AddonMinorNow >= RtBlurryAddon,
                () => t.Blurry = !t.Blurry, () => t.Blurry ? "on -> off" : "off -> on", cheaper: true),
            new("Leaves share larger cells", tab, () => gi && AddonMinorNow >= RtFaintAddon, () => t.LeafCells = !t.LeafCells,
                () => t.LeafCells ? "on -> off" : "off -> on", cheaper: true),
            new("What has settled asks less", tab, () => gi && AddonMinorNow >= RtFaintAddon, () => t.Calm = !t.Calm,
                () => t.Calm ? "on -> off" : "off -> on", cheaper: true),
            new("Kept rays learn where the light comes from", tab, () => gi && rr && t.RrKept && AddonMinorNow >= RtLearnAddon, () => t.Learn = !t.Learn,
                () => t.Learn ? "on -> off" : "off -> on"),
            new("The light's cells take turns (test)", tab, () => gi && AddonMinorNow >= RtHalfAddon, () => t.CellTurns = !t.CellTurns,
                () => t.CellTurns ? "on -> off" : "off -> on", cheaper: true),
            new("The card sorts ray reconstruction's rays (test)", tab, () => gi && rr && t.RrKept && t.Own && t.Packed && AddonMinorNow >= RtPackedAddon,
                () => t.Sorted = !t.Sorted, () => t.Sorted ? "on -> off" : "off -> on", cheaper: true),
            new("Every other pixel and the card's sorting, both (tests)", tab,
                () => gi && rr && t.RrKept && t.Own && t.Packed && AddonMinorNow >= RtPackedAddon && t.Sorted == t.HalfRays,
                () => { t.Sorted = t.HalfRays = !t.Sorted; if (t.HalfRays) t.Quarter = false; }, () => t.Sorted ? "on -> off" : "off -> on", cheaper: true),
            new("Sharp reflections packed tightly", tab,
                () => refl && gi && rr && t.RrKept && t.Own && t.Packed && t.Shared && t.Lean && t.LeftList && AddonMinorNow >= RtLeftAddon,
                () => t.LeftList = false, () => "on -> off", cheaper: true),
            new("Rays aimed at what glows packed tightly", tab,
                () => gi && rr && t.RrKept && t.Own && t.Packed && t.Glow && t.Aim && t.AimList && AddonMinorNow >= RtAimListAddon,
                () => t.AimList = false, () => "on -> off", cheaper: true),
            new("... picked from four things that glow, not eight (test)", tab, () => gi && rr && t.Glow && t.Aim && AddonMinorNow >= RtNeedAddon,
                () => t.FewLooks = !t.FewLooks, () => t.FewLooks ? "on -> off" : "off -> on", cheaper: true),
            new("Kept rays: bright finds through REBLUR", tab, () => gi && rr && t.RrKept && t.KeptPlain <= RtRrNone,
                () => t.KeptPlain = 33f, () => $"from {t.KeptPlain:0.#} -> none", cheaper: true),
            new("Leaves and grass share their rays", tab, () => gi && rr && t.Leaves && AddonMinorNow >= RtLeavesAddon,
                () => t.Leaves = false, () => "on -> off", cheaper: true),
            new("Paths (M4)", tab, () => gi && rr && t.Paths, () => t.Paths = false, () => $"on ({t.Bounces}) -> off", cheaper: true),
            new("Paths (M4), 1 bounce", tab, () => gi && rr && !(t.Paths && t.Bounces == 1), () => { t.Paths = true; t.Bounces = 1; },
                () => t.Paths ? $"{t.Bounces} -> 1" : "off -> on", cheaper: true),
            new("Paths (M4), 1 bounce, not packed (nor what is under it)", tab, () => gi && rr && t.RrKept && t.Own && t.Packed && AddonMinorNow >= RtPathListAddon,
                () => { t.Paths = true; t.Bounces = 1; t.Packed = false; }, () => "off -> on", cheaper: true),
            new("Paths (M4), 1 bounce, every pixel its ray", tab,
                () => gi && rr && t.RrKept && t.Own && t.Packed && t.HalfRays && AddonMinorNow >= RtPathListAddon,
                () => { t.Paths = true; t.Bounces = 1; t.HalfRays = false; }, () => "off -> on", cheaper: true),
            new("Paths (M4), 1 bounce, the card's sorting the other way", tab,
                () => gi && rr && t.RrKept && t.Own && t.Packed && AddonMinorNow >= RtPathListAddon,
                () => { t.Paths = true; t.Bounces = 1; t.Sorted = !t.Sorted; }, () => t.Sorted ? "sorted -> not" : "not -> sorted", cheaper: true),
            new("Paths (M4), 2 bounces", tab, () => gi && rr, () => { t.Paths = true; t.Bounces = 2; }, () => "off -> on", cheaper: true),
            new("Paths (M4), 2 bounces, each of them followed", tab, () => gi && rr && t.PathPick && AddonMinorNow >= RtNeedAddon,
                () => { t.Paths = true; t.Bounces = 2; t.PathPick = false; }, () => "off -> on", cheaper: true),
            new("Paths (M4), 4 bounces", tab, () => gi && rr, () => { t.Paths = true; t.Bounces = 4; }, () => "off -> on", cheaper: true),
            new("Rays aimed at what glows", tab, () => gi && t.Glow && t.Aim, () => t.Aim = false, () => "on -> off", cheaper: true),
            new("Fine creases", tab, () => gi && t.Fine > 0f, () => t.Fine = 0f, () => $"{t.Fine:0.00} -> 0", cheaper: true),
            new("Lightwarden's AO rests beside the rays", tab, () => gi && rr && t.One && config.Ao && AddonMinorNow >= RtTellsAddon, () => t.AoAlone = !t.AoAlone,
                () => t.AoAlone ? "on -> off" : "off -> on", cheaper: true),
            new("Bounced rays know what they land on from the cells", tab, () => gi && t.Known && AddonMinorNow >= RtTellsAddon, () => t.Tells = !t.Tells,
                () => t.Tells ? "on -> off" : "off -> on", cheaper: true),
            new("Grass, bushes and flowers cast shadows", tab, () => on && t.Sun && AddonMinorNow >= RtTellsAddon, () => t.Blades = !t.Blades,
                () => t.Blades ? "on -> off" : "off -> on", cheaper: true),
            new("Grass, bushes and flowers stop the bounced light's rays", tab, () => gi && AddonMinorNow >= RtTellsAddon, () => t.BladesGi = !t.BladesGi,
                () => t.BladesGi ? "on -> off" : "off -> on", cheaper: true),
            new("The ground's own grass in the rays' world", tab, () => on && (t.Blades || t.BladesGi) && AddonMinorNow >= RtGroundAddon,
                () => t.Ground = !t.Ground, () => t.Ground ? "on -> off" : "off -> on", cheaper: true),
            new("The bounced light's own upkeep fills the waits", tab, () => gi && AddonMinorNow >= RtBehindAddon, () => t.Behind = !t.Behind,
                () => t.Behind ? "on -> off" : "off -> on", cheaper: true),
            new("Nothing worked out twice (all of those switches)", tab, () => gi && t.Once, () => t.Twice(), () => "on -> off", cheaper: true),
            new("The water's clouds from one picture of the sky", tab, () => on && config.Clouds && AddonMinorNow >= RtWayAddon,
                () => t.SkyWay = !t.SkyWay, () => t.SkyWay ? "on -> off" : "off -> on", cheaper: true),
            new("Fog only as far as anything is seen", tab, () => on && config.Fog && AddonMinorNow >= RtWayAddon, () => t.FogSeen = !t.FogSeen,
                () => t.FogSeen ? "on -> off" : "off -> on", cheaper: true),
            new("People and lamps in the haze by rays", tab, () => on && RtWantsGi && config.Fog && AddonMinorNow >= RtAirPeopleAddon, () => t.AirPeople = !t.AirPeople,
                () => t.AirPeople ? "on -> off" : "off -> on"),
            new("Far water's mirror: a ray for every second pixel", tab, () => on && rtRefl && rtReflWater && rtWaterFull && AddonMinorNow >= RtFarWaterAddon, () => t.FarWater = !t.FarWater,
                () => t.FarWater ? "on -> off" : "off -> on", cheaper: true),
            new("Hair's shadow right on the skin", tab, () => on && rtChara && rtCharaHair && AddonMinorNow >= RtHairSkinAddon, () => t.HairSkin = !t.HairSkin,
                () => t.HairSkin ? "on -> off" : "off -> on"),
            new("Clothes' shadow right at their edge", tab, () => on && rtChara && AddonMinorNow >= RtWornAddon, () => t.Worn = !t.Worn,
                () => t.Worn ? "on -> off" : "off -> on"),
            new("Steadier highlights on fine metalwork", tab, () => on && rtRr && AddonMinorNow >= RtFineShineAddon, () => t.FineShine = !t.FineShine,
                () => t.FineShine ? "on -> off" : "off -> on"),
            new("Water shown to ray reconstruction as water", tab, () => on && rtRr && AddonMinorNow >= RtRrWaterAddon, () => t.RrWater = !t.RrWater,
                () => t.RrWater ? "on -> off" : "off -> on"),
            new("No drifting patches in bounced light", tab, () => on && RtWantsGi && rtRr && rtRrKept && rtLearn && AddonMinorNow >= RtCleanAddon, () => t.CalmGi = !t.CalmGi,
                () => t.CalmGi ? "on -> off" : "off -> on"),
            new("REBLUR beside ray reconstruction", tab, () => on && RtWantsGi && rtRr && rtRrKept && AddonMinorNow >= RtCleanAddon, () => t.Clean = t.Clean == 0 ? 2 : 0,
                () => t.Clean == 0 ? "as it is -> nothing" : "less of it -> as before", cheaper: true),
            new("Ground mist on the real ground", tab, () => on && config.Fog && config.FogPools && AddonMinorNow >= RtFloorsAddon, () => t.Floors = !t.Floors,
                () => t.Floors ? "on -> off" : "off -> on"),
            new("The still scenery put together", tab, () => on && t.Still, () => t.Still = false, () => "on -> off", cheaper: true),
            new("Leaves' holes known to the card", tab, () => on && t.Holes && rtHolesIn && AddonMinorNow >= RtHolesAddon, () => t.Holes = false, () => "on -> off",
                cheaper: true),
            new("A made frame between every two (DLSS Frame Generation)", tab, () => on && rtMade && AddonMinorNow >= RtMadeAddon, () => t.MadeTried = true,
                () => "off -> on", cheaper: true),
            new("... with the driver's low latency mode the other way", tab, () => on && rtMade && AddonMinorNow >= RtMadeAddon,
                () => { t.MadeTried = true; t.MadeLow = !t.MadeLow; }, () => t.MadeLow ? "off -> on, low latency off" : "off -> on, low latency on", cheaper: true),
            new("The rays on the card's compute queue (test)", tab, () => on && AddonMinorNow >= RtComputeAddon, () => t.Compute = !t.Compute,
                () => t.Compute ? "on -> off" : "off -> on", cheaper: true),
            new("The bounced light: how", tab, () => gi && !rr, () => t.How = t.How == 1 ? 0 : 1, () => t.How == 1 ? "B -> A" : "A -> B", cheaper: true),
            new("The bounced light, A: passed on (ReSTIR)", tab, () => gi && !rr && t.How == 0, () => t.Pass = !t.Pass,
                () => t.Pass ? "on -> off" : "off -> on", cheaper: true),
            new("The bounced light's rays", tab, () => gi && !rr, () => t.RaysFor = t.RaysFor == 1 ? 0 : 1,
                () => t.RaysFor == 1 ? "every other pixel -> a block of 2 x 2" : "-> one for every other pixel", cheaper: true),
            new("Paths (M4)", tab, () => gi && !rr, () => t.Paths = !t.Paths, () => t.Paths ? "on -> off" : "off -> on", cheaper: true),
            new("Glowing surfaces light by themselves", tab, () => gi, () => t.Glow = !t.Glow, () => t.Glow ? "on -> off" : "off -> on", cheaper: true),
        };
        return rows;
    }

    /// <summary>The last row: the raster picture.</summary>
    private SweepRow RtTriesMaster()
    {
        var t = rtTries!;
        return new SweepRow("Path tracing off: the raster picture", "Path tracing", () => true, () => t.Master = false);
    }

    /// <summary>Once a frame while it runs, before the page's switches go to the add-on (RtFrame).</summary>
    private void RtTriesFrame()
    {
        RtShotFrame();
        if (rtTries == null) return;
        rtTries.Into(this);
        rtTriesNow = SweepProgress;
        rtTriesTick++;
    }
    private string rtTriesNow = "";
    private uint rtTriesTick, rtTriesReadAt;

    /// <summary>The sweep reads at a window's end, then once more as the next begins (the same frame).</summary>
    private void RtTriesRead()
    {
        if (rtTries == null || rtTriesNow.Length == 0 || rtTriesReadAt == rtTriesTick) return;
        var frames = rtTriesTick - rtTriesReadAt;
        rtTriesReadAt = rtTriesTick;
        var before = rtTriesWords.Count - 1;
        rtTriesWords.Add("-- " + rtTriesNow);
        foreach (var l in RtLightLines())
        {
            var counted = l.StartsWith("One wait for the lamps", StringComparison.Ordinal) || l.StartsWith("The rays' light picked up late", StringComparison.Ordinal)
                || l.StartsWith("One hand-off for the lamps' pass", StringComparison.Ordinal) || l.Contains("own work goes behind the hand-offs", StringComparison.Ordinal);
            if (counted || l.Contains("why, on scenery", StringComparison.Ordinal)
                || l.Contains(" ms", StringComparison.Ordinal) || l.StartsWith("Bounced light", StringComparison.Ordinal)
                || l.StartsWith("Ray reconstruction", StringComparison.Ordinal) || l.Contains("passed on to", StringComparison.Ordinal)
                || l.StartsWith("The game's own AO", StringComparison.Ordinal)
                || l.Contains("sent one", StringComparison.Ordinal)
                || l.Contains("the mirrored rays go", StringComparison.Ordinal)
                || l.Contains("in the mirrors", StringComparison.Ordinal) || l.Contains("mirror sees what glows", StringComparison.Ordinal)
                || l.Contains("looks for what glows", StringComparison.Ordinal)
                || l.Contains("  cells ", StringComparison.Ordinal)) rtTriesWords.Add("   " + l);
            if (!counted || before < 0) continue;
            var key = "   " + l.Split(':')[0] + ":";
            var last = rtTriesWords.FindLastIndex(before, w => w.StartsWith(key, StringComparison.Ordinal));
            if (last < 0) continue;
            var was = Counts(rtTriesWords[last]);
            var now = Counts(l);
            var added = "";
            for (var i = 0; i < now.Count && i < was.Count; i++)
                added += (i > 0 ? ", " : "") + (now[i].N < was[i].N ? "begun anew, " + now[i].N : "+" + (now[i].N - was[i].N)) + " " + now[i].What;
            if (added.Length > 0) rtTriesWords.Add("      since the last reading (" + frames + " frames): " + added);
        }

        static List<(long N, string What)> Counts(string line)
        {
            var words = line.Split(new[] { ' ', '(', ')', ';', ',' }, StringSplitOptions.RemoveEmptyEntries);
            var found = new List<(long N, string What)>();
            for (var i = 0; i + 1 < words.Length; i++)
                if (words[i + 1] is "times" or "frames" && long.TryParse(words[i], out var n)) found.Add((n, words[i + 1]));
            return found;
        }
    }

    internal bool RtShots = true;
    private string rtShotDir = "";
    private uint rtShotReq;
    private DateTime rtShotAt;
    private string rtShotName = "", rtShotTo = "";
    private int rtShotStep = -1, rtShotOf;
    private int rtShotTook = -1;
    private readonly List<string> rtShotWords = new();

    private void RtShotsBegin()
    {
        rtShotWords.Clear();
        rtShotDir = "";
        rtShotStep = -1; rtShotOf = 0;
        if (!RtShots) return;
        try
        {
            var free = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(LwData.Reports))!).AvailableFreeSpace;
            if (free < 3L << 30) { rtShotWords.Add("none: less than 3 GB is free on that drive"); return; }
            var dir = Path.Combine(LwData.Reports, $"raytracing-{sweepStarted:yyyyMMdd-HHmmss}-zone{sweepZone}");
            Directory.CreateDirectory(dir);
            exr ??= new ExrBridge();
            rtShotDir = dir;
            rtShotWords.Add("in " + Path.GetFileName(dir));
        }
        catch (Exception ex) { rtShotWords.Add("none: " + ex.Message); }
    }

    private static int RtShotsOf(int step, string tried) => step == 0 ? 2
        : tried.StartsWith("The bounced light: how", StringComparison.Ordinal) ? 2
        : tried.StartsWith("The bounced light", StringComparison.Ordinal) || tried.StartsWith("The finished reflections", StringComparison.Ordinal)
            || tried.StartsWith("The reflections' rays", StringComparison.Ordinal) || tried.StartsWith("The sun's", StringComparison.Ordinal)
            || tried.StartsWith("The lamps' rays", StringComparison.Ordinal) || tried.StartsWith("Paths", StringComparison.Ordinal)
            || tried.StartsWith("Path tracing off", StringComparison.Ordinal) ? 1 : 0;

    private void RtShotFrame()
    {
        try
        {
            if (rtShotReq != 0)
            {
                var ours = rtShotDir.Length > 0 && rtShotTo.StartsWith(rtShotDir, StringComparison.Ordinal);
                var done = false;
                uint result = 0, w = 0, h = 0;
                if (exr != null) done = exr.Done(rtShotReq, out result, out w, out h, out _, out _);
                if (rtShotTook < 0 && exr != null && (done || exr.Busy(rtShotReq))) rtShotTook = sweep is { Running: true } ? sweep.StepNow : rtShotStep;
                if (done)
                {
                    if (result == ExrBridge.ResultOk && rtShotTook != rtShotStep && ours)
                    {
                        File.Delete(ExrLocalFile(rtShotReq));
                        rtShotWords.Add($"{rtShotName}: taken too late, left out");
                    }
                    else if (result == ExrBridge.ResultOk)
                    {
                        File.Move(ExrLocalFile(rtShotReq), rtShotTo, true);
                        if (ours) rtShotWords.Add($"{rtShotName}  {w} x {h}");
                    }
                    else if (ours) rtShotWords.Add($"{rtShotName}: not made ({result})");
                    rtShotReq = 0;
                }
                else if ((DateTime.UtcNow - rtShotAt).TotalSeconds > 8)
                {
                    if (ours) { rtShotWords.Add("no more: nothing came back (they are made only while Lightwarden Tonemap runs)"); rtShotDir = ""; }
                    rtShotReq = 0;
                }
                return;
            }
            if (rtTries == null || rtShotDir.Length == 0 || exr == null || exrWaiting != 0 || exrMoving) return;
            if (sweep == null || sweep.State != CostSweep.Phase.Measuring) { rtShotSince = DateTime.UtcNow; return; }
            if (sweep.StepNow != rtShotStep) { rtShotStep = sweep.StepNow; rtShotOf = 0; }
            if ((DateTime.UtcNow - rtShotSince).TotalSeconds > 1.0 || rtShotOf >= RtShotsOf(rtShotStep, sweep.TriedNow)) return;
            rtShotOf++;
            var what = sweep.TriedNow.Length == 0 ? "as you have it" : sweep.TriedNow + " " + sweep.TriedHow.Replace("->", "to");
            what = new string(what.Select(c => char.IsLetterOrDigit(c) ? c : ' ').ToArray());
            what = string.Join(" ", what.Split(' ', StringSplitOptions.RemoveEmptyEntries));
            rtShotName = $"{rtShotStep:00} {(what.Length > 70 ? what[..70].TrimEnd() : what)} {rtShotOf}.exr";
            rtShotTo = Path.Combine(rtShotDir, rtShotName);
            rtShotTook = -1;
            rtShotReq = exr.Ask(0u);
            rtShotAt = DateTime.UtcNow;
        }
        catch (Exception ex)
        {
            rtShotWords.Add("no more: " + ex.Message);
            rtShotReq = 0; rtShotDir = "";
        }
    }
    private DateTime rtShotSince;

    /// <summary>It ended (finished, stopped, the plugin unloading).</summary>
    private void RtTriesEnd()
    {
        if (rtTries != null) { rtTries.Level = -1; rtTries.Into(this); }
        rtTries = null;
        rtMadeTried = false;
        if (rtTriesHad is { } h) (rtRr, rtPaths, rtGiStill, rtGiCompare, rtM2BlurCompare, rtGiView) = h;
        rtTriesHad = null;
    }

    /// <summary>For its file: the add-on's words, window by window, and the page's whole report as it is now.</summary>
    private string RtTriesText()
    {
        var sb = new StringBuilder();
        sb.AppendLine("== What the add-on timed, at each window's end (its own words; Direct3D 12's part of each) ==");
        foreach (var l in rtTriesWords) sb.AppendLine(l);
        if (rtTriesWords.Count == 0) sb.AppendLine("(nothing: the finished reflections and the bounced light were off, or the add-on is older)");
        sb.AppendLine();
        if (rtShotWords.Count > 0)
        {
            sb.AppendLine("== Pictures (the light before the tonemap and the upscaler, linear) ==");
            foreach (var l in rtShotWords) sb.AppendLine(l);
            sb.AppendLine();
        }
        sb.AppendLine("== The page's own numbers when it ended ==");
        try { var answering = RtRead(out var r); sb.AppendLine(RtReport(r, answering)); } catch (Exception ex) { sb.AppendLine("(not read: " + ex.Message + ")"); }
        return sb.ToString();
    }
}
