using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Plugin.Services;
using LightShape = FFXIVClientStructs.FFXIV.Client.Graphics.Render.LightShape;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.FFXIV.Client.LayoutEngine;
using FFXIVClientStructs.FFXIV.Client.LayoutEngine.Layer;
using Lumina.Data.Files;
using Lumina.Models.Materials;
using Lumina.Models.Models;
using SceneObject = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.Object;
using SceneDrawObject = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.DrawObject;

namespace Lightwarden;

// (plugin 1.8.0) Baked lamp shadows (the plan: Base\docs\lamp-bake-design-2026-11-05.md). Every lamp near you gets scenery
// shadows of its own, drawn once by the add-on from the zone's shapes and kept, so they never switch on and off as you move or as
// a cutscene cuts. The game's 20 shadow slots stay for character shadows (Lamp shadows' picks and the game's own).
//
// Here, the plugin's side:
// - Once a second (framework thread): the zone's placed lights (the layout's Light instances) and placed scenery (BgPart
//   instances: model, world transform) around the camera and the point it looks at.
// - The models' shapes, read with Lumina on a worker (nearest first; review: a big model read on the framework thread was a
//   hitch) and kept for the visit: each mesh's positions and triangles, LOD 0. Water, glass, light shafts, fog cards and decals are
//   left out. (1.11.0) Cut-outs (leaves, fences, lattices: a material with the game's alpha-test key) keep their UVs and their colour
//   map's alpha as a 256 x 256 mask, and cast their shapes as the game's own shadow pass does ("Leaves, fences and lattices: their
//   shapes", off by default: then they cast nothing, as before). Materials without the key cast whole, as in the game (1.8-1.10
//   left every material with an alpha threshold out).
// - Each light sorted by what's around it (the small parts, bounding radius up to SmallPart):
//   at a lamp: a small part around it or within FixtureGap: that part is its fixture, left out of its own bake (a lantern
//   never blacks out its own light, and no flat near plane cuts wedges); (1.8.1) its shadows from the fixture's glowing shade
//   when the light is within GlowReach of one (artists often put the light a metre or two off the shade); beside a lamp: a lamp-like part (by its model's name)
//   within BesideLamp: the shadows come from that lamp; between lamps: two lamp-like parts on opposite sides within LampSearch
//   (the artists' one light for two lamps): shadows from each, averaged; no lamp: nothing lamp-like near (art-directed light,
//   a lamp built into a wall): no baked shadows unless "Lights without a lamp too". Fill lights (longer range than Lamp
//   shadows' limit) are left out. A per-light override (auto / on / off) per zone.
// - The bake set (lights within Reach, kept until KeepExtra farther; at most MaxBakes, nearest first) and the shapes reaching
//   them, written on a worker into bake-A.bin or bake-B.bin (taking turns; (1.207.2) in %LOCALAPPDATA%\Lightwarden\lampbake while
//   the add-on reads them there, else <game>\Lightwarden-lampbake), and its sequence in the atmosphere memory for the add-on
//   (bytes 1536-2047, AtmosBridge.PublishLampBake). The add-on reads it, bakes each lamp (a cube map of distances), and draws
//   every matching lamp with them.
internal sealed unsafe class LampBake
{
    public const float SmallPart = 1.2f, FixtureGap = 0.35f, LampSearch = 2.5f, BesideLamp = 1.5f;
    // (1.8.1) a lamp model's glowing pieces (its shade or bulb: a mesh whose material is named like a lamp, in pieces at most GlowPieceMax
    // across): a light at that lamp within GlowReach of one has its shadows from it (New Gridania's export of 07:36: its hanging lamps'
    // lights 0.1-2.2 m off their shades, the Adders' Nest's three 1.0-1.5 m); a light farther from every glow keeps 1.8.0's rule (its own
    // place). (Its fill lights near the floor are outside the lamps' bounds: no lamp in 1.8.0 already.)
    public const float GlowReach = 2.5f, GlowPieceMax = 1.5f;
    public const int MaxGlows = 64;
    public const float KeepExtra = 20f;
    public const int MaxBakes = 160;   // (1.12.3: 96 before; the lamps' own light's 128 and the placed lights', with an add-on before 1.13)
    public const int MaxPlaced = 96;   // (1.13) with the add-on 1.13: the placed lights at most (the lamps' own light has its own cubes and cap)
    public const int MaxCubes = 2 * MaxBakes;   // (a light between two lamps takes two; the add-on's video memory may allow fewer)
    // a light closed in: this share of directions blocked this near (a light inside a 1 m crate is; a light in a 2 m corridor, a niche,
    // a corner or right under a ceiling isn't)
    public const float ClosedReach = 1.0f, ClosedShare = 0.9f;
    public const long PartialWriteMs = 4000;   // while models are still read: the lamps ready so far written at most this often
    public const long MaxModelBytes = 400L << 20;   // the shapes kept for the visit; past this, those no part near you uses are let go
    private const uint GAlphaThreshold = 0x29AC0223u;   // g_AlphaThreshold's id in material constants
    // (1.11.0) the game's shadow pass for scenery, read from its shader packages (2026-11-05: bg.shpk, bgprop.shpk, crystal.shpk,
    // bgcolorchange.shpk and the rest; Base\docs\round-1.11.0-lamp-bake-cut-outs-2026-11-05.md): PASS_Z_OPAQUE at SUB_VIEW_SHADOW_0 tests
    // alpha only for materials whose key AlphaTestKey is AlphaTestOn: "discard if ColorMap0.a < g_AlphaThreshold", the colour map at
    // TEXCOORD0.xy x g_NormalUVScale.xy x g_ColorUVScale.xy (their defaults 1). Otherwise nothing is tested, whatever the threshold.
    internal const uint AlphaTestKey = 0xA9A3EE25u, AlphaTestOn = 0x72AAA9AEu;
    private const uint GNormalUVScale = 0xBB99CF76u, GColorUVScale = 0xA5D02C52u;
    internal const uint SamplerColorMap0 = 0x1E6FEF9Cu;
    // crystal.shpk's key 0x59C8D2C1: only its default kind (0x9A77AA04) samples the colour map; the others test the threshold alone
    internal const uint CrystalKey = 0x59C8D2C1u, CrystalTextured = 0x9A77AA04u;
    // a cut-out's alpha sent to the add-on: this many texels a side (the colour map's level nearest above, resampled), at most this
    // many different ones in a file (more: the rest cast nothing)
    public const int MaskSize = 256, MaxMasks = 512;
    public const uint NoMask = 0xFFFFFFFFu;
    public const uint CutAddonMinor = 111;   // the add-on that reads cut-outs (file version 2); an older one is sent version 1 without them
    // (1.12.0) the lamps' own light (GI pages, "Lamps light the room from their glow"): every glowing piece of the shapes around you is a
    // lamp. bg.shpk's G-buffer pass (Base\analysis\shpk-1.11\disassembly\bg-ps3.asm) writes RT2 = ColorMap0.rgb x g_DiffuseColor (the
    // albedo is its square) and RT4 = sqrt(glow), glow = g_EmissiveColor x ColorMap0.rgb^2 x SpecularMap0.a (masked to 0 when
    // g_EmissiveColor is 0, its default; blended toward a per-instance colour and scale the files don't hold), the colour map at UV x
    // g_NormalUVScale x g_ColorUVScale, the specular map at UV x g_NormalUVScale x g_SpecularUVScale; the game's ambient pass adds RT4^2
    // to the colour as it is (Lightwarden-Ambient.hlsl: color += emissive): the glow is light in the light buffer's own units.
    // (1.12.0, checked on the G-buffer passes of bg, bgprop, bgcolorchange, bgcrestchange, bguvscroll and crystal.shpk: all the same
    // glow, but bgcolorchange's colour is the dyed one (the dye per instance: the files have the undyed) and crystal.shpk's is its
    // environment cube map's (g_SamplerEnvMap, read by direction: its mean is used here, the first face's)
    internal const uint GEmissiveColor = 0x38A64362u, GDiffuseColor = 0x2C2A34DDu, GSpecularUVScale = 0x8D03A782u;
    internal const uint SamplerSpecularMap0 = 0x1BBC2F12u, SamplerEnvMap = 0xF8D7957Au;
    public const int LookSize = 32;              // a material's colour and glow mask read at this many texels a side
    public const float GlowLampMax = 4f;         // a glowing piece at most this across is a lamp (a shade, a bulb, a window); bigger: left out
    public const int MaxGlowLamps = 256;         // (1.13: 128 in 1.12.3, 48 before) this many lamps get a shadow cube and light the room, those
                                                 // whose light reaches nearest you first (GlowLampsFrom); as many as the add-on says it takes
                                                 // (its 2328: 256 from 1.13, 128 in 1.12.1, 64 in 1.12.0)
    public const uint PoolAddonMinor = 113;      // (1.13) the add-on with the lamps' own light's own cubes (Atmos 1584), stand-ins and fades
    public const float GlowMinIntensity = 0.03f; // a lamp whose brightest intensity (luminance x area) x Strength's scale is under this lights
                                                 // nothing worth a cube (1.12.3: 0.01; the Studium's faintest glows took 10 of the 48 at Strength 64)
    // (1.12.3) the lamps ahead (the user, 20:51: "a map of any light that is close within a radius and then a cone on top"): a lamp whose
    // light reaches into the view (the screen's half diagonal plus ConeMargin, from the camera) counts as ConeShare of how far you are from
    // where its light ends, so lamps are taken from twice "Lamps within" ahead; eased to its whole distance over ConeSoft past the view's edge
    public const float ConeShare = 0.5f;
    public const float ConeMargin = 10f * MathF.PI / 180f, ConeSoft = 15f * MathF.PI / 180f;
    public const float GlowCutLight = 0.002f;    // a lamp's reach: where its light straight ahead falls to this (light-buffer units)
    public const float GlowReachMin = 3f, GlowReachMax = 20f;
    public const float GlowCovered = 0.5f;       // a placed light whose shadows come from this near a lamp (+ its size) is that lamp's own
    public const float GlowAlbedoDefault = 0.25f;   // a mesh whose colour can't be read
    public const uint GlowAddonMinor = 112;      // the add-on that reads the lamps' glow and the meshes' colours (file version 3)
    public const uint BounceAddonMinor = 114;    // (1.14) the add-on with the lamps' bounce and characters' shadows in their light
    private static readonly string[] LampWords =
        { "lamp", "lantern", "lant", "light", "ligh", "lgt", "lmp", "candle", "torch", "brazier", "chandelier", "sconce", "lumin", "fire", "lanp", "lnt" };
    // (review) names a lamp word turns up in that aren't lamps: plants ("plant", "plnt" hold "lant" and "lnt")
    private static readonly string[] NotLampWords = { "plant", "plnt" };
    // (2026-11-05 exports) the game's short names for lamps, as the whole word before a model name's number (the parts nearest the lights
    // in ten places: lmp, lamp, la, lig, ligh, stli, lit, spot, neo): "k5t1_ti_lig03", "n4f6_a2_la04", "k5t1_b1_stli2", "s1t0_a0_lit3"
    private static readonly HashSet<string> LampTokens = new(StringComparer.Ordinal) { "la", "lig", "lit", "stli", "spot", "neo", "lmp", "llmp", "tlmp", "lamp", "ligh" };
    public const float LampFixtureMax = 12f;   // a lamp-like part around the light is its fixture up to this radius (a whole lamp post)
    // (1.11.0) bgdecal.shpk has no shadow pass of its own (its one shadow node draws the G-buffer pass): decals cast nothing in the game
    private static readonly string[] NoCastShaders =
        { "water.shpk", "river.shpk", "lightshaft.shpk", "verticalfog.shpk", "bguvscroll.shpk", "bgdecal.shpk" };
    // (1.11.0) packages whose shadow pass never tests alpha (only the key's default kind has nodes)
    private static readonly string[] NeverCutShaders = { "bgcolorchange.shpk", "bgcrestchange.shpk" };

    // (1.12.0) Glow: one of the lamps' own (a glowing piece; no placed light), its shadow cube for the GI's lamp light only
    public enum Kind : byte { None = 0, AtLamp = 1, BesideLamp = 2, Between = 3, NoLamp = 4, Glow = 5 }

    // ---- settings (the plugin, every frame)
    public bool On;
    // (1.8.0, night dimming) sort the lights near you without baking: Plugin's "Lights without a lamp, at night" reads LampLess
    public bool SortOnly;
    public const float SortReach = 150f;   // sort-only: lights this far (plus their range) from you
    public const float SortNear = 1f;      // ... with the parts this near them (plus the parts' own size and LampSearch)
    public float Reach = 40f, MaxRange = 30f;
    public bool NoLampToo, BetweenToo = true;
    public bool CutOuts;       // (1.11.0) cut-outs cast their shapes (else nothing)
    // (1.37) the ground: the zone's terrain plates as parts of the bake (the lamps' baked shadows, and with the lamps' own light its
    // bounce's shapes). Off: none, as before. The plates of the zone, those taken as parts at the last scan, and what was found
    public bool TerrainOn;
    // (1.48) the GI's world cache (its rays go through the bounce's trees of this file's shapes): every part within ShapesReach of the
    // camera goes into the file too, not only those reaching a lamp, and the file is written again once the camera has moved ShapesMove
    // since (only while there are lamps to write: a file without lamps is never written)
    public bool ShapesRound;
    public const float ShapesReach = 40f, ShapesMove = 15f;
    private bool writtenShapes;
    private Vector3 writtenShapesAt;
    public int TerrainPlates, TerrainNear;
    public string TerrainStatus = "";
    /// <summary>(1.37) The plates read at the last scan, and how far their models sit from their squares' middles on average (0: in the
    /// middle, 1: at the edge). A check, in the game, on the rule the plates are placed by (PlateOffCentre).</summary>
    public int TerrainRead; public float TerrainOff;
    /// <summary>(1.37) The ground's line for the window and the status: what was found, how many plates matter now, and the check.</summary>
    public string TerrainLine => TerrainStatus.Length == 0 ? "" : TerrainStatus + TerrainTail(TerrainPlates, TerrainNear, TerrainRead, TerrainOff);
    internal static string TerrainTail(int plates, int near, int read, float off)
    {
        if (plates <= 0) return "";
        var t = string.Format(CultureInfo.InvariantCulture, " {0} near the lamps now, {1} read.", near, read);
        if (read <= 0) return t;
        return t + string.Format(CultureInfo.InvariantCulture, " Their shapes sit {0:0.00} of the way from their squares' middles", off)
                 + (off > PlateOffOdd ? ": that is far (the plates' places may be read wrong; " + Plugin.ReportThis + ")." : " (near 0 is right).");
    }
    /// <summary>Past this average the plates' models look measured from somewhere other than their squares' middles (a model measured
    /// from its square's corner averages about 1; one from its middle 0 to 0.4, more only where most plates are part empty).</summary>
    public const float PlateOffOdd = 0.7f;
    /// <summary>How far a plate's model sits from its square's middle, on the level, as a share of the half-size (the larger of x, z).</summary>
    internal static float PlateOffCentre(Vector3 modelCentre, float half) =>
        half > 0f && float.IsFinite(modelCentre.X + modelCentre.Z) ? MathF.Max(MathF.Abs(modelCentre.X), MathF.Abs(modelCentre.Z)) / half : 0f;
    public uint AddonMinor;    // (1.11.0) the add-on's version (0.<this>): the file's version follows it
    // (1.12.0) the lamps' own light: the glowing pieces around you become lamps with shadow cubes (with or without the placed lights'
    // bake: On); SkipLit leaves out a lamp whose own placed light is on (the game lights it already)
    public bool GlowOn, GlowSkipLit = true;
    // (1.12.1) the lamps' own light's Strength, for its lamps' reach (their cubes' range): the next power of two at or above it (1-64),
    // so the reach grows with the light (1.12.0 cut it where Strength 1's light fell off: a ceiling lamp's light stopped 3-4 m below it)
    // and the cubes are baked again only when it crosses one; the faintest lamp kept (GlowMinIntensity) is set by it too
    public float GlowStrength = 1f;
    public int GlowCap = 64;   // (1.12.3) the lamps the add-on holds (Plugin: its 2328; 64 for the add-on 1.12.0), at most MaxGlowLamps
    public float ViewFov, ViewAspect;   // (1.12.3) the camera's vertical field of view (radians) and aspect, for the lamps ahead (0: none)
    // (1.13) the lamps' own light's own "Lamps within" (GI pages; Reach is the placed lights'): its lamps are taken from this round you and
    // twice it ahead
    public float GlowWithin = 60f;
    internal static float GlowReachScale(float strength)
    {
        var s = 1f;
        while (s < strength && s < 64f) s *= 2f;
        return s;
    }
    public bool Active => On || GlowOn;

    // ---- status (framework thread; the UI reads it)
    public string Status { get; private set; } = "Off.";
    public int LightsNear, Baked, ModelsLoaded, ModelsWanted, ModelsFailed, Parts;
    public uint Seq { get; private set; }
    public int Slot { get; private set; }   // the published file: 0 = bake-A.bin, 1 = bake-B.bin (review: set once its write is done)
    public bool Published { get; private set; }
    // (1.207.2) Lightwarden's data folder (LwData: %LOCALAPPDATA%\Lightwarden\lampbake), no longer next to the game: a game folder in
    // Program Files can refuse new files without admin, and then no lamp was ever baked. Used while the add-on says it reads the file
    // there (its status bit 9, add-on 1.207.2: AddonReadsData, set by the plugin each frame); next to the game as before otherwise, and
    // when the data folder can't be written. PublishedInData: where the published file is (the add-on is told: flags bit 16).
    public bool AddonReadsData;
    public bool PublishedInData { get; private set; }
    public int Waiting;   // lamps waiting for their models (the last scan)
    public int Moving;    // (review) lights that moved this visit: never baked (a carried torch, a light on a moving ship)
    public int MovingParts;   // (1.12.2) parts near you seen moving (turning, swinging) within MovingSettleMs: no baked shadows from them
    public int Glowed;    // (1.8.1) lights at a lamp whose shadows come from its glowing piece (not the light's own place)
    public float ScanMs;  // (1.8.2) the last scan's time on the framework thread
    public float WalkMs;  // (plugin 1.104.3) of it, walking the zone's placed parts (Walked of them)
    public int Walked;
    // (plugin 1.104.3) the frame-time record of 2026-11-20 05:47 (Little Ala Mhigo, 172 lamps): the plugin's update 4.05 ms once a
    // second against 0.55, 670 KB allocated: this scan. With Lightwarden's window closed (no list to keep fresh, no edits) and the
    // last scan settled (the file as it should be, every model read), it waits up to IdleScanMs while the camera and you stay within
    // IdleMove of where they were and nothing it's given changes; anything moved or changed: every second, as before
    public bool Relaxed;
    public const long IdleScanMs = 5000;
    public const float IdleMove = 0.25f;
    private bool steady;
    private Vector3 scanCam, scanLook;
    private int scanSig;
    public int Masks, CutDropped;   // (1.11.0) the cut-outs' masks in the last file; cut-out meshes left out past MaxMasks
    // (1.12.0) the lamps' own: glowing pieces near you (last scan), those sent, those left out because their placed light is on, past the cap
    public int GlowFound, GlowSent, GlowCoveredCount, GlowDropped;
    public int GlowAhead;   // (1.12.3) of those sent, ahead of the camera from farther than "Lamps within"
    public int GlowDark;    // (1.13.1) glowing pieces near you whose object's own glow is off (a fire that's out): left out
    // (1.13.1) the lamps' own light follows each object's own glow (Tint; GI pages "Follow each object's glow", on), and the brightest of
    // each lamp's last GlowHoldMs (a flickering fire stays lit; one switched off goes after it)
    public bool GlowFollowObject = true;
    public const long GlowHoldMs = 3000;
    // (review) the hold per piece (its part's layout object and its index among the model's pieces; by position two pieces at one place
    // shared one): the brightest of this half window and the last (HoldPeak), so between 1.5 and 3 s back
    internal struct GlowHold { public long Bucket, Seen; public Vector3 Cur, Prev; }
    private readonly Dictionary<(nint Part, int Piece), GlowHold> glowPeak = new();
    private long glowPeakPruned;
    // (review) a followed lamp brighter than GlowRewriteRatio x its power when the file was written writes the file again, at most every
    // GlowRewriteMs (only on/off did before: a flicker caught low at its first write stayed low). Brighter only: a lamp pulsing slower
    // than the hold would otherwise write the file every few seconds; this way it's written once more at its peak (a dimmed one keeps its
    // written power until the file is written for another reason; one switched off goes by the dark test)
    public const float GlowRewriteRatio = 1.3f;
    public const long GlowRewriteMs = 5000;
    private readonly Dictionary<string, float> writtenGlowLum = new(StringComparer.Ordinal);
    // (1.30) The lamps made from glowing parts, one by one (GI pages, "The lamps made from glowing parts"): each can have a strength of
    // its own (saved per zone by its key, as the placed lights' strengths are), and window glass has a strength for its kind. Both
    // are 1 unless set: the lamps' power, reach and the file are then exactly as before.
    public enum GlowState : byte { Sent = 0, Covered = 1, New = 2, Reading = 3, PastCap = 4, Dark = 5, Off = 6 }
    public sealed class GlowRow
    {
        public string Key = "", Path = "", Material = "";
        public int Piece;
        public Vector3 Pos;
        public bool Window;
        public float Peak, Reach, Dist, Scale = 1f;
        public bool Capped;   // (1.39) held down by the limit on a glowing part's light (Scale carries it)
        public bool Ember;    // (1.39) a deep-red glow (embers, an unlit fire): its kind's strength applies
        public Vector3 Colour;   // (1.39) its glow's colour, the largest of the three as 1
        public GlowState State;
        public Vector3 Hue;   // (1.34) the hue it took from the game's lights by it (0: its own colour)
    }
    private List<GlowRow> glowRows = new();   // the last scan's, swapped whole (framework thread; the window reads the reference)
    public IReadOnlyList<GlowRow> GlowRows => Volatile.Read(ref glowRows);
    public int GlowOff;   // glowing pieces near you whose strength (their own, or their kind's) is 0: no lamp
    /// <summary>Your strength for a lamp (its key; whether it's window glass): 1 as it is, 0 off. Null: 1 for all.</summary>
    public Func<string, bool, float>? GlowUserScale;
    /// <summary>(1.39) The strength of every lamp made from a deep-red glow (embers, an unlit fire): 1 as it is, 0 none.</summary>
    public float GlowEmberScale = 1f;
    // (1.39) embers: a glow whose red is far above its green and blue (each at most this share of the red). A fire the game has lit has
    // a light of the game's own by it and is left to that light, so a lamp made from such a glow is an unlit fire's or embers'
    internal const float EmberMaxOther = 0.35f;
    internal static bool EmberGlow(Vector3 power) =>
        power.X > 0f && power.Y <= EmberMaxOther * power.X && power.Z <= EmberMaxOther * power.X;
    // the embers' strength as sent to the scan: held to 0..4; 1 while the test "as if every strength were 1" is on or for a bad number
    internal static float GlowEmberNow(float setting, bool testOff) =>
        testOff || !float.IsFinite(setting) ? 1f : Math.Clamp(setting, 0f, 4f);
    internal static Vector3 GlowColourOf(Vector3 power)
    {
        var m = MathF.Max(power.X, MathF.Max(power.Y, power.Z));
        return m > 0f && float.IsFinite(m) ? power / m : Vector3.Zero;
    }
    internal static string GlowKindText(bool window, bool ember) => window ? "window glass" : ember ? "embers" : "lamp";
    /// <summary>(1.39) No glowing part lights more strongly than this (its brightest, before Strength: the list's "brightest"). 0: no limit.</summary>
    public float GlowPeakCap;
    // (1.39) the limit as a strength: a lamp whose brightest x your strength for it is over the limit is sent at limit / brightest.
    // No limit (0, negative or not a number), or a lamp under it: your strength as it is
    internal static float GlowCapScale(float peak, float mul, float cap) =>
        cap > 0f && float.IsFinite(cap) && peak > 0f && peak * mul > cap ? cap / peak : mul;
    // the setting as sent to the scan: held to 0..GlowPeakCapMax; 0 (no limit) while the test "as if every strength were 1" is on or
    // the setting isn't a number
    internal const float GlowPeakCapMax = 4f;
    internal static float GlowPeakCapNow(float setting, bool testOff) =>
        testOff || !float.IsFinite(setting) ? 0f : Math.Clamp(setting, 0f, GlowPeakCapMax);
    // the strongest glowing part of the last scan (by its brightest), and the line under the limit's slider
    internal static GlowRow? GlowTopOf(IReadOnlyList<GlowRow> rows)
    {
        GlowRow? top = null;
        foreach (var r in rows) if (top == null || r.Peak > top.Peak) top = r;
        return top;
    }
    internal static string GlowCapText(float topPeak, string topName, int capped, float cap) =>
        string.Format(CultureInfo.InvariantCulture, "The strongest near you now: {0:0.###} ({1}). ", topPeak, topName)
        + (cap > 0f ? (capped == 0 ? "None is over the limit." : capped + " held to the limit.") : "No limit set.");
    private readonly Dictionary<string, float> writtenGlowUser = new(StringComparer.Ordinal);
    // (1.34) The game's lights by a glowing piece (the La Noscea fortress wall: lit windows 4.6 to 4.9 m from the two orange lights the
    // game placed for them). "By": within ByGlowDist of the piece's centre, and inside the piece's own reach. Two options, both off:
    // KeepByGlow: such a light isn't "without a lamp" for the night dimming (it is that glowing piece's light, as the game has it);
    // WindowTakesLights: window glass takes the hue of the game's lights by it and keeps its own brightness.
    public bool KeepByGlow, WindowTakesLights;
    public float ByGlowDist = ByGlowDefault;
    public const float ByGlowDefault = 6f, ByGlowMin = 1f, ByGlowMax = 20f;
    public int KeptByGlow;      // lights the last scan kept from "without a lamp" by KeepByGlow
    public int GlowTinted;      // window glass the last scan gave a hue from the game's lights
    private readonly Dictionary<string, Vector3> writtenGlowHue = new(StringComparer.Ordinal);
    // Both answers are kept for the visit (until the zone changes, the option goes off or the distance is changed): glowing pieces are
    // found out to "Lamps within" (twice that ahead) and lights out to the scan's reach, so without this a far light would switch as
    // the camera turned, and a far window would change colour as its lights left the scan
    private readonly HashSet<string> byGlowKeys = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Vector3> glowHueKept = new(StringComparer.Ordinal);
    private float byGlowFor = -1f, glowHueFor = -1f;
    public volatile int GlowInFile, GlowClosedIn;   // (1.12.0) the lamps' own in the last file written; of them closed in, left out
    private bool slowLogged;   // (the slow-scan log line, once a zone)
    public volatile int ClosedIn;   // (review) lights left to the game in the last file: closed in by the shapes around them
    // (1.8.0, night dimming) the keys of the lights sorted as having no lamp (kept from earlier scans while a light waits for its
    // shapes); swapped whole each scan, read on the framework thread
    private volatile HashSet<string> lampLess = new(StringComparer.Ordinal);
    public int LampLessCount => lampLess.Count;
    public bool IsLampLess(string key) => lampLess.Contains(key);

    // one placed light this visit
    public sealed class LightRec
    {
        public string Key = "";
        public nint Ptr;
        public Vector3 Pos;
        public float Range, Intensity;
        public Vector3 Color;  // (1.34) the game's colour for it (as its RenderLight has it; a brightness is in it)
        public int Shape;
        public bool Visible;
        public Kind Kind;
        public int Origins;
        public Vector3 O0, O1;
        public readonly List<int> Fix0 = new(), Fix1 = new();   // part indices left out of each origin's bake
        public float Clear;
        public int Override;   // 0 auto, 1 on, 2 off
        public bool Wanted;
        public float NearR;    // its parts within this (+ their size + LampSearch): its range for a bake, SortNear for sorting
        public GlowLamp? Glow; // (1.12.0) Kind.Glow: the lamp's glow, world space
        public float UserScale = 1f;   // (1.30) Kind.Glow: your strength for it (its own x its kind's), already in Glow.Power
        public Vector3 Hue;            // (1.34) Kind.Glow: the hue taken from the game's lights by it, already in Glow.Power (0: its own)
    }
    // (1.12.0) a lamp's glow: its glowing triangles' power (the sum of glow x area, rgb: what it gives off is pi x power over the
    // hemisphere of each face), the direction they face (the sum of luminance x area x normal over the sum of luminance x area: 0 for a
    // globe, 1 for a flat panel), their area, the luminance-weighted centre and the radius round it
    internal sealed class GlowLamp
    {
        public Vector3 Center, Power, Dir;
        public float Area, Radius;
        // (1.30) the material its glowing triangles have (its file's name), and whether that name says window glass (WindowName)
        public string Material = "";
        public bool Window;
        // (1.13.1) the sum of colour^2 x mask x area (rgb): its power with a glow colour of 1, for an object's own glow colour
        // (BGInstanceData's m_EmissiveColor in place of the material's: InstancePower)
        public Vector3 White;
    }
    // (1.12.0) a material's look (the worker; cached by path): its colour map and specular map's alpha at LookSize, the constants
    internal sealed class MatLook
    {
        public byte[]? Color;                   // B8G8R8A8, LookSize x LookSize, rows from the top (null: not read)
        public byte[]? Glow;                    // the specular map's alpha (null: 1 everywhere)
        public Vector3 Diffuse = Vector3.One;   // g_DiffuseColor
        public Vector3 Emissive;                // g_EmissiveColor (0: it doesn't glow)
        public Vector2 ColorUv = Vector2.One, GlowUv = Vector2.One;   // UV x these for each texture
        public bool Glows => MathF.Max(Emissive.X, MathF.Max(Emissive.Y, Emissive.Z)) > 1e-5f;
    }
    // one placed part this visit
    internal sealed class PartRec   // (internal: Base\analysis\lampbake-check runs the sorting on exports)
    {
        public string Path = "";
        public Vector3 Pos, Scale;
        public Quaternion Rot;
        public float LayoutSphere;
        public Vector3 Center;     // world bounding sphere (once its model is read)
        public float Radius;
        public bool Lampish;
        public List<Vector3>? Glows;   // (1.8.1) its model's glowing pieces' centres, world (null: none known)
        public bool Moving;            // (1.12.2) seen moving this visit: placed where it was first seen still, casting no baked shadows
        public nint Ptr;               // (1.13) its layout object (partSpheres)
        public bool Terrain;           // (1.37) a terrain plate (no layout object: Ptr 0)
        // (1.13.1) the object's own glow as the game sets it per placed object (BgObject +0xCE ColorIntensity, +0xD0 Color; the game's
        // BgPartsLayoutInstance::GetColor, 0x14073F7E0 in the Oct 16 build: rgb = Color.rgb / 255 x ColorIntensity, a = Color.a / 255):
        // the colour that replaces the material's glow colour by a (a fire that's out: black, a = 1). Default (0, 0, 0, 0): the
        // material's own. Raw: the object's bytes 0xC8-0xCF and 0xD0-0xD7, for captures
        public Vector4 Tint;
        public ulong TintRaw0, TintRaw1;
    }
    internal sealed class MeshData
    {
        public float[] Pos = Array.Empty<float>(); public uint[] Idx = Array.Empty<uint>();
        // (1.11.0) a cut-out: its UVs (two a vertex, times its material's UV scales), its colour map's alpha, the material's threshold
        // and the colour map's address modes (the sampler's flags: bits 0-1 across, 2-3 down; 0 wrap, 1 mirror, 2 clamp, 3 border)
        public float[]? Uv; public MaskData? Mask; public float Threshold; public uint Address;
        // (1.12.0) its colour (linear albedo, the mean over its triangles at their UVs) and whether it glows
        public Vector3 Albedo = new(GlowAlbedoDefault); public bool Emits;
    }
    // (1.11.0) a colour map's alpha, MaskSize x MaskSize, rows from the top (as the texture's)
    internal sealed class MaskData { public byte[] A = Array.Empty<byte>(); public byte Min, Max; }
    // (1.11.0) how a mesh casts in the game's own shadow maps
    internal enum CastKind : byte { None = 0, Solid = 1, CutOut = 2 }
    internal readonly record struct MeshCast(CastKind Kind, MaskData? Mask, float Threshold, Vector2 UvScale, uint Address)
    {
        public static readonly MeshCast Whole = new(CastKind.Solid, null, 0f, Vector2.One, 0u);
        public static readonly MeshCast Nothing = new(CastKind.None, null, 0f, Vector2.One, 0u);
    }
    // (1.11.0) the shadow pass's rule for a material (ShadowRule): the kind, and for a cut-out its threshold and UV scale
    internal readonly record struct CutRule(CastKind Kind, float Threshold, Vector2 UvScale);
    internal sealed class ModelData
    {
        public readonly List<MeshData> Meshes = new(); public Vector3 Center; public float Radius; public bool Lampish; public long Bytes;
        public readonly List<Vector3> Glows = new();   // (1.8.1) its glowing pieces' centres, model space
        public readonly List<GlowLamp> Lamps = new();  // (1.12.0) its glowing pieces as lamps, model space (read with looks only)
        public bool Looked;                            // (1.12.0) read with the materials' looks
        public bool Window;                            // (1.30) its file's name says window glass (WindowName)
    }
    private long modelBytes;

    private uint zone = uint.MaxValue;
    private readonly Dictionary<string, ModelData?> models = new(StringComparer.OrdinalIgnoreCase);
    // (review) the reading worker's: what to read (nearest first), what it read (taken in on the framework thread); a visit's generation,
    // so reads for an earlier visit are dropped; the materials' verdicts kept across visits (only the worker uses them)
    private readonly ConcurrentQueue<(int Gen, string Path)> toRead = new();
    private readonly ConcurrentQueue<(int Gen, string Path, ModelData? Md)> readDone = new();
    private readonly ConcurrentDictionary<string, MeshCast> materialCasts = new(StringComparer.OrdinalIgnoreCase);
    // (1.11.0) the cut-outs' masks by texture path (null: couldn't be read); let go with the models that use them (PruneCaches)
    private readonly ConcurrentDictionary<string, MaskData?> masks = new(StringComparer.OrdinalIgnoreCase);
    // (1.12.0) the materials' looks by path, the textures' LookSize copies by path (B8G8R8A8; null: couldn't be read): only while the
    // lamps' own light is on (Forget lets them go)
    private readonly ConcurrentDictionary<string, MatLook?> materialLooks = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, byte[]?> lookTextures = new(StringComparer.OrdinalIgnoreCase);
    private volatile bool readLooks;   // the models being read get their materials' looks (set with GlowOn; a change reads them again)
    // (1.11.0) what the file being written or published holds: cut-outs, and its version (a change writes it again)
    private bool writtenCut;
    private bool writtenTerrain;                                   // (1.37) the published file was built with the ground
    private nint terrainLayout; private uint terrainZone = uint.MaxValue; private bool terrainTried;
    private readonly List<(string Path, float X, float Z)> terrainPlates = new();
    private float terrainHalf;                                     // half a plate's side (m)
    private readonly List<int> unreadPlates = new();               // this scan's plates whose models aren't read yet (indices into parts)
    private uint writtenVersion;
    private float writtenGlowScale = 1f;   // (1.12.1) the reach's scale the file's lamps of the lamps' own light were written with
    private bool writtenFollow = true;    // (1.13.1) whether the file's lamps followed their objects' own glow
    private readonly HashSet<string> queued = new(StringComparer.OrdinalIgnoreCase);
    private Task? reader;
    private volatile int gen;
    private volatile bool stopping;
    private int writeSlot;
    private volatile bool writeInData;   // (1.207.2) the write under way went to the data folder (set by its task)
    private bool writeTriedData;         // (1.207.2) the write under way tries the data folder first (the add-on reads it there)
    private long lastWrite;
    // (review) lights by object, where they were at the last scan; those seen moving this visit
    private readonly Dictionary<nint, Vector3> lastPos = new();
    private readonly HashSet<nint> moving = new();
    // (1.12.2) parts that move (an armillary sphere's rings turning, a lantern swinging; the user's Old Sharlayan, 2026-11-05 19:28: a new
    // file every second, each baking the lamps around them again, the room's light dipping for a few frames each time): each part by its
    // layout object, where it's baked and where it was at the last scan (PoseFor). The lamps' own light: the lamps found at the last scan
    // (their shadows' shapes looked for around them: glowAround), and their keys (a lamp found for the first time waits a scan)
    private readonly Dictionary<nint, PartPose> partPoses = new();
    // (1.13) each part's model sphere in the world as last placed (by its layout object): the parts round the lamps found at the last scan
    // are found by it too, not only by the layout's own position and sphere. A part whose model's centre is far from its layout position
    // (the Studium's: 365 of 733 more than 5 m off, one 67 m) dropped out of the scan as the camera moved while its lamps stayed: every
    // lamp it reached was baked again when it came back (the user's 21:22 log: nearly every lamp at once)
    private readonly Dictionary<nint, (Vector3 C, float R)> partSpheres = new();
    private List<LightRec> glowAround = new();
    private HashSet<string> glowSeenKeys = new(StringComparer.Ordinal);
    internal sealed class PartPose
    {
        public string Path = "";
        public Vector3 Pos, Scale, LastPos, LastScale;   // where it's baked; where it was at the last scan
        public Quaternion Rot, LastRot;
        public long MovedAt;   // the last scan it had moved at (0: not moving: never seen to, or still since for MovingSettleMs)
    }
    public const long MovingSettleMs = 10000;   // a part still this long is baked where it is now
    public const float MovedPos = 0.0005f, MovedRot = 5e-5f, MovedScale = 1e-4f, MovedJump = 5f;
    private readonly ConcurrentDictionary<string, bool> closedKeys = new(StringComparer.Ordinal);
    private readonly List<PartRec> parts = new();
    private readonly List<LightRec> lights = new();
    private readonly HashSet<string> current = new(StringComparer.Ordinal);   // the keys in the published file
    private long lastScan;
    private Task<string>? writing;
    private bool dataRefusedLogged;   // (1.207.2) the data folder refused a write: said once
    private string? gameDir;
    private readonly object overlayLock = new();
    private readonly List<(Vector3 Pos, Kind Kind, bool Baked, int Override, Vector3 O0, Vector3 O1, int Origins, string Key)> overlay = new();

    /// <summary>Framework thread, every frame.</summary>
    public void Frame(bool inWorld, uint territory, Vector3 camera, Vector3 lookAt, IDataManager data, Func<string, int> overrideOf)
    {
        if ((!Active && !SortOnly) || !inWorld)
        {
            if (zone != uint.MaxValue && (!inWorld || territory != zone)) Forget();
            Status = Active ? "Waiting for the world." : "Off.";
            if (!SortOnly && lampLess.Count > 0) lampLess = new HashSet<string>(StringComparer.Ordinal);
            return;
        }
        if (territory != zone) { Forget(); zone = territory; }
        // (1.12.0) the lamps' own light on or off: the models read again with (or without) their materials' looks
        if (GlowOn != readLooks)
        {
            var z = zone;
            Forget(); zone = z;
            readLooks = GlowOn;
            if (!GlowOn) { materialLooks.Clear(); lookTextures.Clear(); }
        }
        // finish a write
        if (writing != null && writing.IsCompleted)
        {
            var w = writing; writing = null;
            if (w.IsFaulted || w.Result.Length > 0)
            {
                Status = "Couldn't write the bake file: " + (w.IsFaulted ? w.Exception?.GetBaseException().Message : w.Result);
                // (1.207.2) an add-on before 1.207.2 reads the file only next to the game (no status bit 9): what would fix it
                if (!writeTriedData && LwData.Folder.Length > 0)
                    Status += " A game folder in Program Files can refuse new files: the ReShade add-on 1.207.2 or later has this file kept in "
                              + LwData.Shown + " instead. Update the add-on.";
                current.Clear();
            }
            else { Seq++; Slot = writeSlot; PublishedInData = writeInData; Published = true; lastWrite = Environment.TickCount64; }
        }
        // the models: what the worker read taken in, the worker started for what's left
        TakeRead();
        StartReader(data);
        var now = Environment.TickCount64;
        if (lastScan != 0 && now - lastScan < 1000) return;
        // (plugin 1.104.3) settled and nothing moved: up to IdleScanMs
        var sig = Signature();
        if (lastScan != 0 && Relaxed && steady && sig == scanSig && now - lastScan < IdleScanMs
            && Vector3.DistanceSquared(camera, scanCam) < IdleMove * IdleMove && Vector3.DistanceSquared(lookAt, scanLook) < IdleMove * IdleMove)
            return;
        lastScan = now;
        scanSig = sig; scanCam = camera; scanLook = lookAt; steady = false;
        var sw = Stopwatch.StartNew();
        if (TerrainOn) { try { FindTerrain(data); } catch (Exception ex) { terrainPlates.Clear(); TerrainStatus = "The ground: couldn't be read (" + ex.Message + ")."; } }
        else if (terrainTried) { terrainTried = false; terrainPlates.Clear(); TerrainPlates = TerrainNear = TerrainRead = 0; TerrainOff = 0f; TerrainStatus = ""; }
        try { Scan(camera, lookAt, overrideOf); }
        catch (Exception ex) { Status = "Scan failed: " + ex.Message; Plugin.Log.Error(ex, "Lightwarden: the lamp bake's scan failed."); }
        // (1.8.2) its time on the framework thread (the UI shows it from 30 ms; the log once a zone from 200 ms)
        ScanMs = (float)sw.Elapsed.TotalMilliseconds;
        if (ScanMs > 200f && !slowLogged)
        {
            slowLogged = true;
            Plugin.Log.Information($"Lightwarden: the lamp bake's scan took {ScanMs:0} ms ({LightsNear} lights, {Parts} parts, {ModelsWanted} models).");
        }
    }

    // (plugin 1.104.3) what the scan is given, as one number: any change scans again at once (the lamps' strengths and the lights'
    // overrides are edited in the window, which keeps the scan every second while it's open)
    private int Signature()
    {
        var h = new HashCode();
        h.Add(On); h.Add(SortOnly); h.Add(Reach); h.Add(MaxRange); h.Add(NoLampToo); h.Add(BetweenToo); h.Add(CutOuts); h.Add(TerrainOn);
        h.Add(ShapesRound); h.Add(GlowOn); h.Add(GlowSkipLit); h.Add(AddonMinor); h.Add(GlowStrength); h.Add(GlowWithin); h.Add(GlowFollowObject);
        h.Add(GlowPeakCap); h.Add(GlowEmberScale); h.Add(ByGlowDist); h.Add(WindowTakesLights); h.Add(KeepByGlow); h.Add(GlowCap);
        h.Add(MathF.Round(ViewFov * 100f)); h.Add(MathF.Round(ViewAspect * 100f));
        return h.ToHashCode();
    }

    private void Forget()
    {
        Interlocked.Increment(ref gen);
        while (toRead.TryDequeue(out _)) { }
        models.Clear(); queued.Clear(); modelBytes = 0;
        PruneCaches();   // (1.11.0) every mask let go (no model left), the materials without one kept
        lastPos.Clear(); moving.Clear(); closedKeys.Clear();
        partPoses.Clear(); glowAround = new List<LightRec>(); glowSeenKeys = new HashSet<string>(StringComparer.Ordinal);
        partSpheres.Clear();
        glowPeak.Clear(); writtenGlowLum.Clear();   // (1.13.1)
        writtenGlowUser.Clear(); GlowOff = 0; Volatile.Write(ref glowRows, new List<GlowRow>());   // (1.30)
        writtenGlowHue.Clear(); byGlowKeys.Clear(); glowHueKept.Clear(); KeptByGlow = 0; GlowTinted = 0;   // (1.34)
        parts.Clear(); lights.Clear(); current.Clear();
        terrainTried = false; terrainPlates.Clear(); terrainHalf = 0f; TerrainPlates = TerrainNear = TerrainRead = 0; TerrainOff = 0f; TerrainStatus = "";   // (1.37)
        lampLess = new HashSet<string>(StringComparer.Ordinal);
        zone = uint.MaxValue; lastScan = 0; steady = false;
        Published = false; PublishedInData = false;
        slowLogged = false;
        lock (overlayLock) overlay.Clear();
    }

    // ---- (1.37) the ground: the zone's terrain plates (bg/.../bgplate/terrain.tera gives their count, size and places; plate i is
    // the model <folder>/000i.mdl, its vertices round its own place). Found once per layout: the folder from the game's own terrain
    // manager when its path looks like one, else from the territory's level path in the game's sheet. Zones without terrain (rooms,
    // most towns' interiors) have no such file: no plates, nothing changes.
    internal static string TerrainFolder(string? gamePath, string? sheetBg)
    {
        static string Clean(string? t) => (t ?? "").Trim().Replace('\\', '/').TrimEnd('/');
        var g = Clean(gamePath);
        if (g.EndsWith(".tera", StringComparison.OrdinalIgnoreCase)) { var i = g.LastIndexOf('/'); g = i > 0 ? g[..i] : ""; }
        if (g.StartsWith("bg/", StringComparison.OrdinalIgnoreCase) && g.EndsWith("/bgplate", StringComparison.OrdinalIgnoreCase)) return g;
        var b = Clean(sheetBg);
        if (b.StartsWith("bg/", StringComparison.OrdinalIgnoreCase)) b = b[3..];
        var k = b.IndexOf("/level/", StringComparison.OrdinalIgnoreCase);
        return k > 0 ? "bg/" + b[..k] + "/bgplate" : "";
    }
    /// <summary>A terrain plate's model, by its path (.../bgplate/0012.mdl).</summary>
    internal static bool IsPlate(string? path) => path != null && path.Replace('\\', '/').Contains("/bgplate/", StringComparison.OrdinalIgnoreCase);
    /// <summary>A plate's shadow stand-ins (its Shadow and TerrainShadow meshes: coarser than the ground they stand for, so they can sit
    /// above it and shade it) are left out when the plate has the ground itself; a plate with stand-ins alone keeps them.</summary>
    internal static bool PlateLeavesOut(bool plateHasGround, bool meshIsGround, bool meshIsStandIn) => plateHasGround && meshIsStandIn && !meshIsGround;
    internal static string PlatePath(string folder, int index) => folder + "/" + index.ToString("D4", CultureInfo.InvariantCulture) + ".mdl";
    /// <summary>The level distance from a point to a plate's square (0 inside it).</summary>
    internal static float PlateDistXZ(float px, float pz, float cx, float cz, float half)
    {
        var dx = MathF.Max(MathF.Abs(px - cx) - half, 0f);
        var dz = MathF.Max(MathF.Abs(pz - cz) - half, 0f);
        return MathF.Sqrt(dx * dx + dz * dz);
    }
    /// <summary>A plate matters when one of the points is within its reach of the plate's square, on the level (the plates' heights
    /// aren't known until their models are read).</summary>
    internal static bool PlateWanted(float cx, float cz, float half, IReadOnlyList<(Vector3 P, float Reach)> points)
    {
        for (var i = 0; i < points.Count; i++)
            if (PlateDistXZ(points[i].P.X, points[i].P.Z, cx, cz, half) <= points[i].Reach) return true;
        return false;
    }
    private void FindTerrain(IDataManager data)
    {
        var world = LayoutWorld.Instance();
        var layout = world == null ? null : world->ActiveLayout;
        if (layout == null) return;
        if (terrainTried && terrainLayout == (nint)layout && terrainZone == layout->TerritoryTypeId) return;
        terrainTried = true; terrainLayout = (nint)layout; terrainZone = layout->TerritoryTypeId;
        terrainPlates.Clear(); terrainHalf = 0f; TerrainPlates = 0;
        var gamePath = "";
        foreach (var t in layout->Terrains)
        {
            var tm = t.Item2.Value;
            if (tm == null) continue;
            gamePath = tm->PathString ?? "";
            if (gamePath.Length > 0) break;
        }
        var bg = "";
        var sheet = data.GetExcelSheet<Lumina.Excel.Sheets.TerritoryType>();
        if (sheet != null && sheet.TryGetRow(layout->TerritoryTypeId, out var row)) bg = row.Bg.ToString();
        var folder = TerrainFolder(gamePath, bg);
        if (folder.Length == 0) { TerrainStatus = "The ground: this zone names no terrain."; return; }
        var tera = data.GetFile<TeraFile>(folder + "/terrain.tera");
        if (tera == null || tera.PlateCount == 0 || tera.PlateSize == 0 || tera.PlateCount > 4096)
        { TerrainStatus = tera == null ? "The ground: this zone has no terrain file (a room, or a zone built from parts alone)." : "The ground: the terrain file reads oddly; left out."; return; }
        terrainHalf = tera.PlateSize * 0.5f;
        for (var i = 0; i < (int)tera.PlateCount; i++)
        {
            var c = tera.GetPlatePosition(i);
            if (!float.IsFinite(c.X + c.Y)) continue;
            terrainPlates.Add((PlatePath(folder, i), c.X, c.Y));
        }
        TerrainPlates = terrainPlates.Count;
        TerrainStatus = string.Format(CultureInfo.InvariantCulture, "The ground: {0} plate(s) of {1} m in {2}.", TerrainPlates, tera.PlateSize, folder);
    }

    // ---- the layout
    private void Scan(Vector3 camera, Vector3 lookAt, Func<string, int> overrideOf)
    {
        var world = LayoutWorld.Instance();
        var layout = world == null ? null : world->ActiveLayout;
        if (layout == null) { Status = "No layout."; return; }
        // (review) your character as a third place to bake around: a cutscene's camera cuts away and back, and the lamps around you stay
        // baked meanwhile (the camera's and where it looks as before)
        var player = lookAt;
        var mgr = GameObjectManager.Instance();
        if (mgr != null)
        {
            var objs = mgr->Objects.IndexSorted;
            if (objs.Length > 0 && objs[0].Value != null) player = objs[0].Value->Position;
        }
        if (!float.IsFinite(player.X + player.Y + player.Z)) player = lookAt;
        float Near(Vector3 q) => MathF.Min(MathF.Min(Vector3.Distance(q, camera), Vector3.Distance(q, lookAt)), Vector3.Distance(q, player));
        // lights near you (their reach), the bake's candidates
        lights.Clear();
        var key = InstanceType.Light;
        var scanReach = Reach + KeepExtra;
        var lightReach = SortOnly ? MathF.Max(scanReach, SortReach) : scanReach;
        if (layout->InstancesByType.TryGetValuePointer(in key, out var lb) && lb != null && lb->Value != null)
            foreach (var entry in *lb->Value)
            {
                var inst = (LightLayoutInstance*)entry.Item2.Value;
                if (inst == null || inst->GraphicsObject == null) continue;
                var light = inst->GraphicsObject;
                var r = light->RenderLight;
                if (r == null) continue;
                var o = (SceneObject*)light;
                Vector3 pos = o->Position;
                var shape = (int)r->LightShape;
                var range = r->Range;
                if (!(range > 0f) || !float.IsFinite(pos.X + pos.Y + pos.Z)) continue;
                var d = Near(pos);
                if (d > lightReach + range) continue;
                var rec = new LightRec
                {
                    Ptr = (nint)light, Pos = pos, Range = range, Shape = shape, Intensity = r->Intensity, Color = r->Color,
                    Visible = ((SceneDrawObject*)light)->IsVisible,
                    Key = string.Format(CultureInfo.InvariantCulture, "{0}:{1:0.0},{2:0.0},{3:0.0}", (uint)shape, pos.X, pos.Y, pos.Z),
                };
                rec.Override = overrideOf(rec.Key);
                // its parts: within its range for a bake, only around it for sorting (1.8.0: the farther lights); (1.8.2) within its range
                // only when the bake could take it (NearRFor)
                rec.NearR = NearRFor(On, shape, range, d, scanReach, MaxRange);
                // (review) a light that moves (its key changes with it: a new file every scan otherwise)
                if (lastPos.TryGetValue(rec.Ptr, out var was) && Vector3.DistanceSquared(was, pos) > 0.02f * 0.02f) moving.Add(rec.Ptr);
                lastPos[rec.Ptr] = pos;
                lights.Add(rec);
            }
        LightsNear = lights.Count;
        Moving = moving.Count;
        // parts that could matter: near a light's reach (by the layout's own sphere until the model is read)
        parts.Clear();
        var nearLights = new NearLights(lights);
        // (1.12.2) with the lamps' own light: the parts around the lamps found at the last scan too (each lamp's shadows' shapes, wherever
        // the camera is: they were looked for round the camera only, so a lamp's far side came and went as it moved)
        var nearGlows = GlowOn && glowAround.Count > 0 ? new NearLights(glowAround) : null;
        // (1.12.3) the view ahead: the parts that could hold a lamp lighting into it, out to (1.13) GlowWithin / ConeShare from the camera
        var cone = GlowOn ? ViewCone.From(camera, lookAt, ViewFov, ViewAspect) : null;
        var glowReach = MathF.Max(GlowWithin, 1f);
        var coneLength = glowReach / ConeShare;
        var scanNow = Environment.TickCount64;
        var movingParts = 0;
        var walkStart = Stopwatch.GetTimestamp(); var walked = 0;   // (plugin 1.104.3)
        key = InstanceType.BgPart;
        if (layout->InstancesByType.TryGetValuePointer(in key, out var bb) && bb != null && bb->Value != null)
            foreach (var entry in *bb->Value)
            {
                walked++;
                var inst = (BgPartsLayoutInstance*)entry.Item2.Value;
                if (inst == null || inst->GraphicsObject == null) continue;
                var g = (SceneObject*)inst->GraphicsObject;
                if (!((SceneDrawObject*)inst->GraphicsObject)->IsVisible) continue;
                Vector3 pos = g->Position;
                var sphere = MathF.Max(inst->BoundingSphereSize, 0.5f);
                if (!float.IsFinite(pos.X + pos.Y + pos.Z + sphere)) continue;
                // (review) a big zone has tens of thousands of parts: first the lights near (NearLights), then the model's path (a string each).
                // (1.12.0) With the lamps' own light: every part within Reach too (its glowing pieces are lamps; none may have a light)
                if (!nearLights.Near(pos, sphere) && !(GlowOn && (Near(pos) <= glowReach + sphere || (nearGlows != null && nearGlows.Near(pos, sphere))
                                                                  || (cone != null && cone.Holds(pos, sphere, coneLength))
                                                                  || (nearGlows != null && partSpheres.TryGetValue((nint)inst, out var ps) && nearGlows.Near(ps.C, ps.R)))))
                    continue;
                string mdlPath;
                try { var s = inst->GetPrimaryPath(); mdlPath = s.HasValue ? s.ToString() : ""; } catch { mdlPath = ""; }
                if (!mdlPath.EndsWith(".mdl", StringComparison.OrdinalIgnoreCase)) continue;
                // (1.12.2) one that moves: where it was first seen still, casting no baked shadows (PoseFor)
                Quaternion rot = g->Rotation;
                Vector3 scale = g->Scale;
                var movingNow = PoseFor(partPoses, (nint)inst, mdlPath, ref pos, ref rot, ref scale, scanNow);
                if (movingNow) movingParts++;
                // (1.13.1) its own glow colour (see PartRec.Tint)
                var bo = inst->GraphicsObject;
                var ci = (float)bo->ColorIntensity / 255f;
                var tint = new Vector4(bo->Color.R * ci, bo->Color.G * ci, bo->Color.B * ci, bo->Color.A / 255f);
                parts.Add(new PartRec { Path = mdlPath, Pos = pos, Rot = rot, Scale = scale, LayoutSphere = sphere, Moving = movingNow, Ptr = (nint)inst,
                                        Tint = tint, TintRaw0 = *(ulong*)((byte*)bo + 0xC8), TintRaw1 = *(ulong*)((byte*)bo + 0xD0) });
            }
        WalkMs = (float)Stopwatch.GetElapsedTime(walkStart).TotalMilliseconds; Walked = walked;
        // (1.37) the ground: the terrain plates within the lights' reach (and, with the lamps' own light, round you and round the lamps
        // found at the last scan), each a part of its own at its place, never moving, with no layout object
        var terrainNear = 0;
        if (TerrainOn && terrainPlates.Count > 0)
        {
            var pts = new List<(Vector3 P, float Reach)>(lights.Count + 3 + (GlowOn ? glowAround.Count : 0));
            foreach (var l in lights) pts.Add((l.Pos, l.NearR + LampSearch));
            if (GlowOn)
            {
                pts.Add((camera, glowReach)); pts.Add((lookAt, glowReach)); pts.Add((player, glowReach));
                foreach (var l in glowAround) pts.Add((l.Pos, l.NearR + LampSearch));
            }
            foreach (var (platePath, x, z) in terrainPlates)
            {
                if (!PlateWanted(x, z, terrainHalf, pts)) continue;
                terrainNear++;
                // (no layout sphere: its heights aren't known until its model is read. Until then the lights and lamps over it wait for
                // it by its square, on the level (PlateUnreadNear); after, its model's own bounds place it)
                parts.Add(new PartRec { Path = platePath, Pos = new Vector3(x, 0f, z), Rot = Quaternion.Identity, Scale = Vector3.One, LayoutSphere = 0f, Terrain = true });
            }
        }
        TerrainNear = terrainNear;
        Parts = parts.Count;
        MovingParts = movingParts;
        // (review) the models not read yet, nearest the camera first
        {
            var want = new List<(string Path, float D)>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in parts)
                if (!models.ContainsKey(p.Path) && !queued.Contains(p.Path) && seen.Add(p.Path))
                    want.Add((p.Path, Near(p.Pos)));
            want.Sort((a, b) => a.D.CompareTo(b.D));
            var g = gen;
            foreach (var (wantPath, _) in want) { queued.Add(wantPath); toRead.Enqueue((g, wantPath)); }
        }
        // too many shapes kept: those no part near you uses now go (read again if you come back)
        if (modelBytes > MaxModelBytes)
        {
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in parts) used.Add(p.Path);
            var drop = new List<string>();
            foreach (var (k, m) in models) if (!used.Contains(k)) drop.Add(k);
            foreach (var k in drop) { if (models[k] is { } m) modelBytes -= m.Bytes; models.Remove(k); }
            if (drop.Count > 0) PruneCaches();
        }
        // the models' bounds placed
        var missing = 0;
        var plateRead = 0; var plateOff = 0f;   // (1.37)
        foreach (var p in parts)
        {
            if (!models.TryGetValue(p.Path, out var m)) { missing++; p.Radius = -1f; continue; }
            if (m == null) { p.Radius = 0f; continue; }
            if (p.Terrain && m.Radius > 0f) { plateRead++; plateOff += PlateOffCentre(m.Center, terrainHalf); }
            var M = World(p);
            p.Center = Vector3.Transform(m.Center, M);
            p.Radius = m.Radius * MathF.Max(MathF.Abs(p.Scale.X), MathF.Max(MathF.Abs(p.Scale.Y), MathF.Abs(p.Scale.Z)));
            p.Lampish = m.Lampish;
            p.Glows = PlaceGlows(m, M);
            if (p.Ptr != 0 && p.Radius > 0f) partSpheres[p.Ptr] = (p.Center, p.Radius);   // (1.13)
        }
        TerrainRead = plateRead; TerrainOff = plateRead > 0 ? plateOff / plateRead : 0f;
        ModelsWanted = models.Count + queued.Count;
        // (1.8.0) each light's own parts (a grid of the parts; the big ones, over a cell, in every light's list)
        var pgrid = new Dictionary<(int, int), List<int>>();
        var bigParts = new List<(int I, float Reach)>();
        unreadPlates.Clear();
        for (var pi = 0; pi < parts.Count; pi++)
        {
            var p = parts[pi];
            if (p.Terrain && p.Radius < 0f) { unreadPlates.Add(pi); continue; }   // (1.37) a plate not read yet: by its square (below)
            var reach = MathF.Max(p.LayoutSphere, p.Radius > 0f ? Vector3.Distance(p.Pos, p.Center) + p.Radius : 0f);
            if (reach > GridCell) { bigParts.Add((pi, reach)); continue; }
            var c = Cell(p.Pos);
            if (!pgrid.TryGetValue(c, out var list)) pgrid[c] = list = new List<int>();
            list.Add(pi);
        }
        var mine = new List<int>();
        var lampLessNow = new HashSet<string>(StringComparer.Ordinal);
        var keptByGlow = 0;
        var keepByGlow = KeepByGlow && GlowOn;
        if (!keepByGlow || byGlowFor != ByGlowDist) { byGlowKeys.Clear(); byGlowFor = ByGlowDist; }
        // sort the lights, pick the bake set: (review) a light only once every part that could reach it is read (its fixture and its
        // shadows' casters known), the rest on a later scan
        var cands = new List<(LightRec L, float D)>();
        var waiting = 0;
        var glowed = 0;
        foreach (var l in lights)
        {
            mine.Clear();
            var cr = (int)MathF.Ceiling((l.NearR + LampSearch + GridCell) / GridCell);
            var lc = Cell(l.Pos);
            for (var cx = lc.Item1 - cr; cx <= lc.Item1 + cr; cx++)
                for (var cz = lc.Item2 - cr; cz <= lc.Item2 + cr; cz++)
                    if (pgrid.TryGetValue((cx, cz), out var list)) mine.AddRange(list);
            // (1.8.2) the big ones whose reach could touch it (2 m spare: a lamp-like part's own test reaches 1.5 m past its sphere)
            foreach (var (bi, br) in bigParts)
                if (Vector3.DistanceSquared(parts[bi].Pos, l.Pos) < Sq(br + l.NearR + LampSearch + 2f)) mine.Add(bi);
            var ready = true;
            if (missing > 0)
                foreach (var pi in mine)
                {
                    var p = parts[pi];
                    if (p.Radius < 0f && Vector3.DistanceSquared(l.Pos, p.Pos) < Sq(l.NearR + p.LayoutSphere + LampSearch)) { ready = false; break; }
                }
            if (ready && PlateUnreadNear(l.Pos, l.NearR + LampSearch)) ready = false;   // (1.37) the ground under it not read yet
            // (a light already baked whose new neighbour isn't read yet, rare: let go until it is; one sorted as lamp-less before
            // stays so meanwhile)
            if (!ready) { l.Kind = Kind.None; l.Wanted = false; waiting++; if (lampLess.Contains(l.Key)) lampLessNow.Add(l.Key); continue; }
            Classify(parts, l, mine);
            if (l.Kind == Kind.AtLamp && Vector3.DistanceSquared(l.O0, l.Pos) > 0.0025f) glowed++;
            if (l.Kind == Kind.NoLamp && !moving.Contains(l.Ptr) && l.Shape >= 2 && l.Shape <= 5)
            {
                // (1.34) one by a lit glowing piece (found at the last scan) keeps its light at night
                if (keepByGlow && (byGlowKeys.Contains(l.Key) || (ByGlow(l.Pos, glowAround, ByGlowDist) && byGlowKeys.Add(l.Key)))) keptByGlow++;
                else lampLessNow.Add(l.Key);
            }
            var eligible = l.Visible && l.Intensity > 0f && (l.Shape == (int)LightShape.PointLight || l.Shape == (int)LightShape.SpotLight)
                           && l.Range >= 0.5f && l.Range <= MaxRange && !moving.Contains(l.Ptr);
            var byKind = l.Kind switch
            {
                Kind.AtLamp or Kind.BesideLamp => true,
                Kind.Between => BetweenToo,
                Kind.NoLamp => NoLampToo,
                _ => false,
            };
            var want = eligible && l.Override != 2 && (l.Override == 1 || byKind);
            if (want && l.Override == 1 && !byKind) { l.Kind = Kind.NoLamp; l.Origins = 1; l.O0 = l.Pos; l.Fix0.Clear(); l.Clear = 0.15f; }
            var d = Near(l.Pos);
            var keep = current.Contains(l.Key) && d <= Reach + KeepExtra + l.Range;
            // (1.12.0) the placed lights' bake only with its option (the lamps' own light alone bakes only the lamps')
            // (1.12.2) one in the file ranked KeepExtra nearer for the MaxBakes cap (as its reach: the set doesn't change as the camera turns)
            if (On && want && (d <= Reach + l.Range || keep)) cands.Add((l, current.Contains(l.Key) ? d - KeepExtra : d));
        }
        lampLess = lampLessNow;
        KeptByGlow = keptByGlow;
        // the add-on's version picks the file's: (1.11.0) 2 with cut-outs from 1.11; 1, as 1.8-1.10 wrote, for an older add-on (it refuses
        // any other version); (1.12.0) 3 with the meshes' colours and the lamps' own light from 1.12
        var version = AddonMinor >= GlowAddonMinor ? 3u : AddonMinor >= CutAddonMinor ? 2u : 1u;
        // (1.12.0) the lamps' own: every part's glowing pieces within reach, nearest first (only an add-on 1.12 or later reads them)
        GlowFound = GlowSent = GlowCoveredCount = GlowDropped = GlowAhead = GlowDark = 0;
        // (1.13) with the add-on 1.13 the placed lights and the lamps' own light have their own cubes: each its own cap (MaxPlaced, GlowCap);
        // before, one cap for both (MaxBakes)
        var pools = AddonMinor >= PoolAddonMinor;
        if (pools)
        {
            cands.Sort((a, b) => a.D.CompareTo(b.D));
            if (cands.Count > MaxPlaced) cands.RemoveRange(MaxPlaced, cands.Count - MaxPlaced);
        }
        if (GlowOn && version >= 3u) cands.AddRange(GlowLamps(Near, pgrid, bigParts, missing, cone));
        else if (glowRows.Count > 0) { GlowOff = 0; Volatile.Write(ref glowRows, new List<GlowRow>()); }   // (1.30) off: no list
        cands.Sort((a, b) => a.D.CompareTo(b.D));
        if (!pools && cands.Count > MaxBakes) cands.RemoveRange(MaxBakes, cands.Count - MaxBakes);
        Waiting = waiting;
        Glowed = glowed;
        foreach (var l in lights) l.Wanted = false;
        foreach (var (l, _) in cands) l.Wanted = true;
        Baked = 0;
        foreach (var (l, _) in cands) if (l.Kind != Kind.Glow) Baked++;
        lock (overlayLock)
        {
            overlay.Clear();
            foreach (var l in lights) overlay.Add((l.Pos, l.Kind, l.Wanted && !closedKeys.ContainsKey(l.Key), l.Override, l.O0, l.O1, l.Origins, l.Key));
        }
        var reading0 = missing > 0 ? $" Reading the models around you: {ModelsLoaded} of {ModelsWanted}; {waiting} light(s) waiting for theirs." : "";
        if (!Active)
        {
            // (1.8.0) sorting only (the night dimming): nothing baked, no file
            foreach (var l in lights) l.Wanted = false;
            Baked = 0;
            Status = $"Sorting the lights only: {lampLess.Count} of {LightsNear} without a lamp." + reading0;
            return;
        }
        // the same set as the file's: nothing to write. A change in the file's version or in the cut-outs option writes again
        var cutNow = CutOuts && version >= 2u;
        var glowScale = GlowReachScale(GlowStrength);
        // ((1.37) and a change of the ground's option, or of whether the zone has ground at all)
        var terrainNow = TerrainOn && terrainPlates.Count > 0;
        var same = cands.Count == current.Count && (current.Count == 0 || (cutNow == writtenCut && version == writtenVersion && terrainNow == writtenTerrain
                   && (!GlowOn || (glowScale == writtenGlowScale && GlowFollowObject == writtenFollow))));
        if (same) foreach (var (l, _) in cands) if (!current.Contains(l.Key)) { same = false; break; }
        // (1.48) the shapes round the camera: written again when asked for or let go, and when the camera has moved far enough
        if (same && current.Count > 0 && (ShapesRound != writtenShapes || (ShapesRound && Vector3.Distance(camera, writtenShapesAt) >= ShapesMove))) same = false;
        // (review) a followed lamp now brighter than GlowRewriteRatio x its written power (at most every GlowRewriteMs)
        if (same && GlowOn && GlowFollowObject && Published && Environment.TickCount64 - lastWrite >= GlowRewriteMs)
            foreach (var (l, _) in cands)
                if (l.Kind == Kind.Glow && l.Glow != null && writtenGlowLum.TryGetValue(l.Key, out var wl) && GlowMoved(wl, Vector3.Dot(l.Glow.Power, LumW)))
                { same = false; break; }
        // (1.30) a lamp's strength (its own, or its kind's) other than the file has it: written again (the add-on keeps its cube: its
        // key has no power in it)
        if (same && GlowOn)
            foreach (var (l, _) in cands)
                if (l.Kind == Kind.Glow && (writtenGlowUser.TryGetValue(l.Key, out var wu) ? wu : 1f) != l.UserScale) { same = false; break; }
        // (1.34) and a window's hue from the game's lights other than the file has it (HueByLights gives it in coarse steps, so a
        // light whose colour wavers doesn't write the file every scan)
        if (same && GlowOn)
            foreach (var (l, _) in cands)
                if (l.Kind == Kind.Glow && (writtenGlowHue.TryGetValue(l.Key, out var wh) ? wh : Vector3.Zero) != l.Hue) { same = false; break; }
        var reading = missing > 0 ? $" Reading the models around you: {ModelsLoaded} of {ModelsWanted}; {waiting} light(s) waiting for theirs." : "";
        if (same)
        {
            steady = missing == 0 && writing == null && Published;   // (plugin 1.104.3) settled: may wait while nothing moves
            var placed = On ? (Published ? $"{Math.Max(0, Baked - ClosedIn + GlowClosedIn)} lamp(s) baked around you ({LightsNear} lights near, {Parts} parts, {models.Count} models)."
                                         : missing > 0 ? "" : "No lamps to bake here.") : "";
            Status = placed + reading
                     + (On && ClosedIn - GlowClosedIn > 0 ? $" {ClosedIn - GlowClosedIn} closed in by their surroundings left to the game." : "")
                     + (On && Moving > 0 ? $" {Moving} moving light(s) left out." : "")
                     + (On && MovingParts > 0 ? $" {MovingParts} moving part(s) cast no baked shadows." : "")
                     + (On && Glowed > 0 ? $" {Glowed} with their shadows from their lamp's glowing shade." : "")
                     + (Published && writtenCut ? $" {Masks} see-through texture(s) cut out{(CutDropped > 0 ? $" ({CutDropped} more mesh(es) past the limit cast nothing)" : "")}." : "")
                     + (CutOuts && version < 2u ? " Cut-outs need the ReShade add-on 1.11: they cast nothing." : "")
                     + GlowStatus(version);
            return;
        }
        if (writing != null) return;   // (the next scan, once it's written)
        // (review) while models are still read, the lamps ready so far at most every few seconds (each file is read and put on the GPU
        // again by the add-on; its cubes are kept by lamp, so only new lamps are baked)
        if (missing > 0 && Published && Environment.TickCount64 - lastWrite < PartialWriteMs)
        {
            Status = $"{current.Count} lamp(s) baked around you." + reading + GlowStatus(version);
            return;
        }
        // the file's contents, built here (the models are read-only from now on), written on a worker
        var bake = Build(parts, models, cands, cutNow, ShapesRound ? camera : null, ShapesReach);   // ((1.48) the shapes round the camera too)
        writtenShapes = ShapesRound; writtenShapesAt = camera;
        current.Clear();
        foreach (var (l, _) in cands) current.Add(l.Key);
        writtenCut = cutNow; writtenVersion = version; writtenGlowScale = glowScale; writtenFollow = GlowFollowObject;
        writtenTerrain = terrainNow;   // (1.37)
        writtenGlowLum.Clear();
        foreach (var (l, _) in cands) if (l.Kind == Kind.Glow && l.Glow != null) writtenGlowLum[l.Key] = Vector3.Dot(l.Glow.Power, LumW);
        writtenGlowUser.Clear();   // (1.30)
        foreach (var (l, _) in cands) if (l.Kind == Kind.Glow && l.UserScale != 1f) writtenGlowUser[l.Key] = l.UserScale;
        writtenGlowHue.Clear();    // (1.34)
        foreach (var (l, _) in cands) if (l.Kind == Kind.Glow && l.Hue != Vector3.Zero) writtenGlowHue[l.Key] = l.Hue;
        Masks = bake.Masks.Count; CutDropped = bake.CutDropped;
        gameDir ??= GameDir();
        // (review) never the published file's slot (the add-on may be reading it); Slot itself changes once this write is done
        var slot = Published ? 1 - Slot : 0;
        writeSlot = slot;
        var file = slot == 0 ? "bake-A.bin" : "bake-B.bin";
        var path = Path.Combine(gameDir, "Lightwarden-lampbake", file);
        // (1.207.2) the data folder first while the add-on reads it there; next to the game if it can't be written there
        var data = AddonReadsData ? LwData.Folder : "";
        var dataPath = data.Length > 0 ? Path.Combine(data, "lampbake", file) : "";
        writeInData = false;
        writeTriedData = dataPath.Length > 0;
        var seq = Seq + 1;
        var territory = zone;
        writing = Task.Run(() =>
        {
            // (review) a light whose origin is closed in by shapes it wasn't told to leave out (a light inside a wall, a lantern that's
            // part of a bigger model) would bake as black: left to the game instead, unless its override is on
            var closed = new List<string>();
            DropClosedIn(bake, closed);
            closedKeys.Clear();
            foreach (var k in closed) closedKeys[k] = true;
            ClosedIn = closed.Count;
            // (1.12.0) the lamps' own in the file, and those closed in (a glow inside a closed lantern lights nothing outside it)
            var gc = 0; foreach (var k in closed) if (k.StartsWith("g:", StringComparison.Ordinal)) gc++;
            GlowClosedIn = gc;
            var gi = 0; foreach (var l in bake.Lamps) if (l.Kind == Kind.Glow) gi++;
            GlowInFile = gi;
            if (dataPath.Length > 0)
            {
                var e = Write(dataPath, bake, territory, seq, version);
                if (e.Length == 0) { writeInData = true; return ""; }
                if (!dataRefusedLogged) { dataRefusedLogged = true; Plugin.Log.Warning($"Lightwarden: the lamp bake's file couldn't be written in {dataPath} ({e}): next to the game instead."); }
                // ((1.207.2 review) both refused: the data folder's reason first, the game folder's after it)
                var g = Write(path, bake, territory, seq, version);
                return g.Length == 0 ? "" : e + " (and next to the game: " + g + ")";
            }
            return Write(path, bake, territory, seq, version);
        });
        Status = $"Writing {cands.Count} lamp(s) for the add-on..." + reading;
    }

    // (1.12.0) the lamps' own: the glowing pieces of the parts within Reach placed in the world, nearest first, at most MaxGlowLamps.
    // Left out: too faint (GlowMinIntensity, at Strength's scale); one a placed light that's on is sorted at (SkipLit: the game lights it, its shadows from
    // that lamp already); one waiting for a part within its reach still being read (its shadows' casters, as the lights wait)
    private List<(LightRec L, float D)> GlowLamps(Func<Vector3, float> near, Dictionary<(int, int), List<int>> pgrid, List<(int I, float Reach)> bigParts, int missing,
                                                  ViewCone? cone)
    {
        var foundNow = new List<LightRec>();
        var seenKeys = glowSeenKeys;
        // (1.13.1) each lamp's glow as its object has it, the brightest of the last GlowHoldMs (HoldPeak; pieces not seen for a minute forgotten)
        var now = Environment.TickCount64;
        if (glowPeak.Count > 0 && (glowPeak.Count > 8192 || now - glowPeakPruned > 60000))
        {
            glowPeakPruned = now;
            var old = new List<(nint, int)>();
            foreach (var (k, e) in glowPeak) if (now - e.Seen > 60000) old.Add(k);
            foreach (var k in old) glowPeak.Remove(k);
        }
        Func<PartRec, int, GlowLamp, Vector3>? glowOf = !GlowFollowObject ? null : (p, piece, g) => HeldPower(glowPeak, p, piece, g, now);
        var rows = new List<GlowRow>();
        if (!WindowTakesLights || glowHueFor != ByGlowDist) { glowHueKept.Clear(); glowHueFor = ByGlowDist; }   // (1.34)
        var found = GlowLampsFrom(parts, models, lights, near, MathF.Max(GlowWithin, 1f), GlowSkipLit,
            missing > 0 ? (c, reach) => PartsRead(c, reach, pgrid, bigParts) : null, out var counts, GlowReachScale(GlowStrength),
            current.Contains, seenKeys.Contains, foundNow, Math.Clamp(GlowCap, 1, MaxGlowLamps), cone, glowOf, GlowUserScale, rows,
            WindowTakesLights ? windowHueOf ??= WindowHueOf : null, GlowPeakCap, GlowEmberScale);
        var tinted = 0;
        foreach (var (l, _) in found) if (l.Hue != Vector3.Zero) tinted++;
        GlowTinted = tinted;
        // (1.30) the list for the window and the capture, nearest first
        rows.Sort((a, b) => a.Dist.CompareTo(b.Dist));
        var off = 0;
        foreach (var r in rows) if (r.State == GlowState.Off) off++;
        GlowOff = off;
        Volatile.Write(ref glowRows, rows);
        // (1.12.2) for the next scan: the parts around these looked for, and these no longer new
        glowAround = foundNow;
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var l in foundNow) keys.Add(l.Key);
        glowSeenKeys = keys;
        GlowFound = counts.Found; GlowCoveredCount = counts.Covered; GlowDropped = counts.Dropped; GlowSent = found.Count; GlowAhead = counts.Ahead;
        GlowDark = counts.Dark;
        return found;
    }

    // (1.34) a window's hue from the game's lights by it, the last one found kept for the visit
    private Func<string, Vector3, float, Vector3?>? windowHueOf;
    private Vector3? WindowHueOf(string key, Vector3 centre, float reach)
    {
        var h = HueByLights(centre, MathF.Min(ByGlowDist, reach), lights, moving);
        var had = glowHueKept.TryGetValue(key, out var was);
        if (h is { } v) { v = had ? HoldHue(was, v) : v; glowHueKept[key] = v; return v; }
        return had ? was : null;
    }

    // (the scan's part, static: tests bake180cs) ready: whether a lamp's shadows' casters are all read (null: every model is).
    // (1.12.2) kept: whether a lamp (by key) is in the file now: it stays until KeepExtra farther and is ranked KeepExtra nearer for the
    // cap, so the set doesn't change as the camera turns (1.12.0-1.12.1: the nearest 48 by the camera's, where it looks or your
    // character's distance, swapping at the cap). seenBefore: whether it was found at the last scan (a new one waits a scan: its shadows'
    // shapes are looked for around it from the next); foundOut: every one found (their keys, centres and reaches), for the next scan.
    // (1.12.3) cap: the lamps the add-on holds. cone: the view ahead (null: none). A lamp whose light reaches into it counts as ConeShare of
    // how far you are from where its light ends (eased over ConeSoft past its edge), so lamps are taken from reachAround / ConeShare ahead.
    // A lamp in the file counts so whichever way you look: it stays until KeepExtra past that, and is ranked KeepExtra x ConeShare nearer
    // at the cap (KeepExtra without the cone), so turning the camera never drops one. Ahead: those sent that are past reachAround, in view
    internal static List<(LightRec L, float D)> GlowLampsFrom(List<PartRec> parts, Dictionary<string, ModelData?> models, List<LightRec> lights,
        Func<Vector3, float> near, float reachAround, bool skipLit, Func<Vector3, float, bool>? ready, out (int Found, int Covered, int Dropped, int Ahead, int Dark) counts,
        float reachScale = 1f, Func<string, bool>? kept = null, Func<string, bool>? seenBefore = null, List<LightRec>? foundOut = null,
        int cap = MaxGlowLamps, ViewCone? cone = null, Func<PartRec, int, GlowLamp, Vector3>? glowOf = null,
        Func<string, bool, float>? userScale = null, List<GlowRow>? rowsOut = null, Func<string, Vector3, float, Vector3?>? windowHue = null,
        float peakCap = 0f, float emberScale = 1f)
    {
        // (1.39) emberScale: the strength of every lamp made from a deep-red glow (EmberGlow) that isn't window glass, times your own
        // for it; 1: exactly as before
        // (1.39) peakCap: no lamp's brightest x its strength over this (GlowCapScale); 0: no limit, exactly as before
        // (1.34) windowHue: for window glass, the hue (luminance 1) of the game's lights by it (its key, its centre, its reach), or null for
        // none there: its power then has that hue and its own luminance. Null: every lamp its own colour, exactly as before
        // (1.30) userScale: your strength for a lamp (its key, whether it's window glass): the lamp's power x it; 0 no lamp; over 1 its
        // reach as if Strength were that much higher, by octaves (so its cube is baked again only at 2, 4, 8, ...). Null, or 1 for
        // every lamp: exactly as before. rowsOut: a row per lamp near you, with what became of it
        counts = (0, 0, 0, 0, 0);
        var rowOf = rowsOut != null ? new Dictionary<string, GlowRow>(StringComparer.Ordinal) : null;
        var darkRows = rowsOut != null ? new Dictionary<string, GlowRow>(StringComparer.Ordinal) : null;
        var share = cone != null ? ConeShare : 1f;
        var outer = reachAround / share;
        var keepRank = KeepExtra * share;
        var lit = new List<Vector3>();
        if (skipLit)
            foreach (var l in lights)
                if (l.Visible && l.Intensity > 0f && l.Kind is Kind.AtLamp or Kind.BesideLamp or Kind.Between)
                {
                    lit.Add(l.O0);
                    if (l.Origins > 1) lit.Add(l.O1);
                }
        var found = new List<(LightRec L, float D)>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var darkSeen = new HashSet<string>(StringComparer.Ordinal);   // (2nd review: a dark piece counted once a place)
        foreach (var p in parts)
        {
            if (p.Radius <= 0f || !models.TryGetValue(p.Path, out var m) || m == null || m.Lamps.Count == 0) continue;
            if (near(p.Center) > outer + p.Radius + GlowReachMax + (kept != null ? KeepExtra : 0f)) continue;
            var M = World(p);
            for (var pi = 0; pi < m.Lamps.Count; pi++)
            {
                var g = PlaceLamp(m.Lamps[pi], M, p.Scale);
                if (!float.IsFinite(g.Center.X + g.Center.Y + g.Center.Z + g.Radius)) continue;
                // (1.13.1) its glow as its object has it now (glowOf: the object's own colour, held a few seconds; null: the material's).
                // Too faint as both, not a lamp; the reach stays the material's (the cube's key), unless the object's is brighter
                var gi = g;
                if (glowOf != null)
                {
                    var gp = glowOf(p, pi, g);
                    if (gp != g.Power)
                        gi = new GlowLamp { Center = g.Center, Power = gp, Dir = g.Dir, Area = g.Area, Radius = g.Radius, White = g.White,
                                            Material = g.Material, Window = g.Window };
                }
                var glowsNow = GlowPeak(gi) * MathF.Max(reachScale, 1f) >= GlowMinIntensity;
                if (!glowsNow && !(GlowPeak(g) * MathF.Max(reachScale, 1f) >= GlowMinIntensity)) continue;
                var key = string.Format(CultureInfo.InvariantCulture, "g:{0:0.0},{1:0.0},{2:0.0}", g.Center.X, g.Center.Y, g.Center.Z);
                // (1.30) your strength for it: its own times its kind's
                var window = m.Window || g.Window;
                var mul = userScale != null ? userScale(key, window) : 1f;
                if (!(mul >= 0f) || !float.IsFinite(mul)) mul = 1f;
                var ember = !window && EmberGlow(gi.Power.LengthSquared() > 0f ? gi.Power : g.Power);   // (1.39) embers, an unlit fire
                if (ember && emberScale != 1f && emberScale >= 0f && float.IsFinite(emberScale)) mul *= emberScale;
                var uncapped = mul;
                mul = GlowCapScale(GlowPeak(gi), mul, peakCap);   // (1.39) the limit on a glowing part's light
                var reach = GlowLampReach(GlowPeak(gi) > GlowPeak(g) ? gi : g, mul > 1f ? reachScale * GlowReachScale(mul) : reachScale);
                var d = near(g.Center);
                var isKept = kept != null && kept(key);
                // (1.12.3) how far from you its light ends (<= 0: you're in it); ahead, a share of that
                var past = d - reach;
                var rank = past > 0f && cone != null ? past * cone.Share(g.Center, reach) : past;
                if (isKept ? past > outer + KeepExtra : rank > reachAround) continue;
                GlowRow? row = rowsOut == null ? null : new GlowRow
                {
                    Key = key, Path = p.Path, Material = g.Material, Piece = pi, Pos = g.Center, Window = window, Peak = GlowPeak(gi), Reach = reach,
                    Dist = d, Scale = mul, Capped = mul < uncapped, Ember = ember, Colour = GlowColourOf(gi.Power.LengthSquared() > 0f ? gi.Power : g.Power),
                };
                // (1.13.1) its object's glow off (a fire that's out, a lamp switched off): no light. (review) Before the duplicate test, so
                // a dark piece doesn't take the place of a lit one at the same spot
                if (!glowsNow)
                {
                    darkSeen.Add(key);
                    if (row != null) { row.State = GlowState.Dark; darkRows![key] = row; }
                    continue;
                }
                if (!seen.Add(key)) continue;   // (the same lamp twice: a model placed twice in one place)
                counts.Found++;
                foundOut?.Add(new LightRec { Key = key, Pos = g.Center, Range = reach, NearR = reach, Kind = Kind.Glow });
                if (row != null) { rowsOut!.Add(row); rowOf![key] = row; }
                // (1.30) off by your strength: no lamp (still found, so it's ready at once when it's turned back up)
                if (mul == 0f) { if (row != null) row.State = GlowState.Off; continue; }
                var covered = false;
                foreach (var o in lit)
                    if (Vector3.Distance(o, g.Center) <= g.Radius + GlowCovered) { covered = true; break; }
                if (covered) { counts.Covered++; if (row != null) row.State = GlowState.Covered; continue; }
                if (seenBefore != null && !seenBefore(key)) { if (row != null) row.State = GlowState.New; continue; }
                if (ready != null && !ready(g.Center, reach)) { if (row != null) row.State = GlowState.Reading; continue; }
                // (1.34) window glass with the game's lights by it: their hue, its own luminance
                var hue = window && windowHue != null ? windowHue(key, g.Center, reach) ?? Vector3.Zero : Vector3.Zero;
                if (row != null) row.Hue = hue;
                // (1.30) its power as sent: x your strength (1: the same object as before)
                var sent = mul == 1f && hue == Vector3.Zero ? gi : new GlowLamp
                {
                    Center = gi.Center, Power = WithHue(gi.Power, hue) * mul, Dir = gi.Dir, Area = gi.Area, Radius = gi.Radius, White = gi.White * mul,
                    Material = gi.Material, Window = gi.Window,
                };
                // (1.12.3) ranked by how far you are from where its light ends (d - reach), not by d: a chandelier lighting 20 m round it
                // comes before a lantern lighting 3 m, at the same distance (the Studium: 18 railing lanterns near you took the slots of
                // the chandeliers farther off). One in the file as if ahead, whichever way you look
                found.Add((new LightRec
                {
                    Key = key, Pos = g.Center, Range = reach, Intensity = 1f, Shape = 0, Visible = true, Kind = Kind.Glow,
                    Origins = 1, O0 = g.Center, O1 = g.Center, Clear = g.Radius * 1.05f + 0.03f, NearR = reach, Glow = sent, Wanted = true,
                    UserScale = mul, Hue = hue,
                }, isKept ? (past > 0f ? past * share : past) - keepRank : rank));
            }
        }
        foreach (var k in darkSeen) if (!seen.Contains(k)) counts.Dark++;   // (2nd review: the places with no lit piece)
        found.Sort((a, b) => a.D.CompareTo(b.D));
        if (found.Count > cap)
        {
            counts.Dropped = found.Count - cap;
            if (rowOf != null)
                for (var k = cap; k < found.Count; k++) if (rowOf.TryGetValue(found[k].L.Key, out var pr)) pr.State = GlowState.PastCap;
            found.RemoveRange(cap, found.Count - cap);
        }
        if (rowsOut != null)
            foreach (var (k, dr) in darkRows!) if (!seen.Contains(k)) rowsOut.Add(dr);   // (the places with no lit piece, as counts.Dark)
        if (cone != null)
            foreach (var (l, _) in found)
                if (near(l.Pos) - l.Range > reachAround && cone.Share(l.Pos, l.Range) < 1f) counts.Ahead++;
        return found;
    }


    /// <summary>(1.30) What became of a lamp made from a glowing part at the last scan, in words.</summary>
    public static string GlowStateText(GlowState s, bool closedIn) => s switch
    {
        GlowState.Sent => closedIn ? "closed in by the shapes round it: lights nothing" : "lighting",
        GlowState.Covered => "left to its own placed light",
        GlowState.New => "new: taken at the next scan",
        GlowState.Reading => "waiting for the shapes round it to be read",
        GlowState.PastCap => "past the number of lamps kept",
        GlowState.Dark => "dark: the game has its glow off",
        GlowState.Off => "off: at strength 0",
        _ => "?",
    };

    /// <summary>(1.30) A lamp of the lamps' own light left out of the last file because it's closed in.</summary>
    public bool GlowClosedInNow(string key) => closedKeys.ContainsKey(key);

    // (1.12.0) the lamps' own light's part of the status line
    private string GlowStatus(uint version)
    {
        if (!GlowOn) return "";
        if (version < 3u) return " The lamps' own light needs the ReShade add-on 1.12.";
        var more = new List<string>();
        if (GlowCoveredCount > 0) more.Add($"{GlowCoveredCount} lit by their own placed light, left to it");
        if (GlowDark > 0) more.Add($"{GlowDark} dark (the game has their glow off: a fire that's out, a lamp switched off)");
        if (GlowOff > 0) more.Add($"{GlowOff} at strength 0 (yours: the lamp's own, or window glass's)");
        if (GlowAhead > 0) more.Add($"{GlowAhead} ahead of you, from past \"Lamps within\"");
        if (GlowDropped > 0) more.Add($"{GlowDropped} past the {Math.Clamp(GlowCap, 1, MaxGlowLamps)} kept");
        if (GlowClosedIn > 0) more.Add($"{GlowClosedIn} closed in");
        if (MovingParts > 0) more.Add($"{MovingParts} moving part(s) casting no shadows");
        return $" The lamps' own light: {GlowInFile} lamp(s) lighting the room from their glow ({GlowFound} glowing piece(s) near you"
               + (more.Count > 0 ? "; " + string.Join("; ", more) : "") + ").";
    }

    // (1.37) a terrain plate not read yet whose square is within reach of c, on the level
    private bool PlateUnreadNear(Vector3 c, float reach)
    {
        foreach (var pi in unreadPlates)
            if (PlateDistXZ(c.X, c.Z, parts[pi].Pos.X, parts[pi].Pos.Z, terrainHalf) <= reach) return true;
        return false;
    }

    // (1.12.0) every part within reach of c (by the layout's sphere) read
    private bool PartsRead(Vector3 c, float reach, Dictionary<(int, int), List<int>> pgrid, List<(int I, float Reach)> bigParts)
    {
        var cr = (int)MathF.Ceiling((reach + GridCell) / GridCell);
        var lc = Cell(c);
        for (var cx = lc.Item1 - cr; cx <= lc.Item1 + cr; cx++)
            for (var cz = lc.Item2 - cr; cz <= lc.Item2 + cr; cz++)
                if (pgrid.TryGetValue((cx, cz), out var list))
                    foreach (var pi in list)
                    {
                        var p = parts[pi];
                        if (p.Radius < 0f && Vector3.DistanceSquared(c, p.Pos) < Sq(reach + p.LayoutSphere)) return false;
                    }
        foreach (var (bi, br) in bigParts)
        {
            var p = parts[bi];
            if (p.Radius < 0f && Vector3.DistanceSquared(c, p.Pos) < Sq(reach + br)) return false;
        }
        if (PlateUnreadNear(c, reach)) return false;   // (1.37)
        return true;
    }

    private static float Sq(float v) => v * v;
    private const float GridCell = 16f;
    private static (int, int) Cell(Vector3 p) => ((int)MathF.Floor(p.X / GridCell), (int)MathF.Floor(p.Z / GridCell));

    // (1.8.2) how far round a light its parts are searched: its range only when the bake could take it (the bake on, a point or spot light
    // reaching at most MaxRange, near enough), else only round itself for its sorting. 1.8.0 used the range of every light near enough by
    // its range: the game has spot lights reaching 1-180 km (the user's exports: Thavnair 1,275 m, territory 818 22 km, 1186 182 km), so
    // every part in the zone was checked against thousands of grid cells and every model in it read, on the framework thread once a second
    // (2026-11-05 08:10, teleporting to the Azim Steppe with the bake on: 20-46 s a frame, memory climbing, then the game froze)
    internal static float NearRFor(bool on, int shape, float range, float d, float scanReach, float maxRange) =>
        on && (shape == (int)LightShape.PointLight || shape == (int)LightShape.SpotLight) && range <= maxRange && d <= scanReach + range
            ? range : SortNear;

    // (1.8.2) which parts are near a light's reach (a part's sphere within the light's NearR + LampSearch): the 64 m cells any light's reach
    // touches first (a quick no for most of a zone's parts, however far apart the lights are), then the lights in the 16 m cells round the
    // part, or every light when they're fewer than those cells (a part hundreds of metres across). (1.8.0 drew one box round all the lights,
    // the whole zone when one light was far away, and searched (sphere + the longest reach) round each part.)
    // (1.12.3) the view ahead, from the camera: the lamps whose light reaches into it count as ConeShare of their distance (GlowLampsFrom),
    // the parts that could hold one are scanned (Scan). Its half angle: the screen's corner (the vertical field of view and the aspect)
    // plus ConeMargin, within 20-86 degrees
    internal sealed class ViewCone
    {
        public readonly Vector3 Eye, Fwd;
        public readonly float Half;
        public ViewCone(Vector3 eye, Vector3 fwd, float half) { Eye = eye; Fwd = fwd; Half = half; }

        // none when the camera's direction or lens can't be read (the camera on the point it looks at, no field of view)
        public static ViewCone? From(Vector3 camera, Vector3 lookAt, float fov, float aspect)
        {
            var f = lookAt - camera;
            var l = f.Length();
            if (!(l > 1e-3f) || !float.IsFinite(l) || !(fov > 0.01f) || !(fov < 3f) || !(aspect > 0.1f) || !(aspect < 10f)) return null;
            var half = MathF.Atan(MathF.Tan(fov * 0.5f) * MathF.Sqrt(1f + aspect * aspect)) + ConeMargin;
            return new ViewCone(camera, f / l, Math.Clamp(half, 20f * MathF.PI / 180f, 86f * MathF.PI / 180f));
        }

        // how far past the view's edge a sphere (centre c, radius r) is, in radians: <= 0 when it reaches into the view (or holds the camera)
        public float Past(Vector3 c, float r)
        {
            var v = c - Eye;
            var d = v.Length();
            if (!(d > r) || d < 1e-4f) return -1f;
            var a = MathF.Acos(Math.Clamp(Vector3.Dot(v, Fwd) / d, -1f, 1f));
            return a - MathF.Asin(MathF.Min(1f, r / d)) - Half;
        }

        // the share of its distance a lamp (centre c, its light's reach) counts as: ConeShare reaching into the view, 1 from ConeSoft past it
        public float Share(Vector3 c, float reach)
        {
            var p = Past(c, reach);
            return p <= 0f ? ConeShare : p >= ConeSoft ? 1f : ConeShare + (1f - ConeShare) * (p / ConeSoft);
        }

        // a part (at pos, its layout sphere) that could hold a lamp ahead: within length (+ its sphere) of the camera, and a lamp anywhere
        // in it lighting GlowReachMax round it could reach to within ConeSoft of the view
        public bool Holds(Vector3 pos, float sphere, float length) =>
            Vector3.DistanceSquared(pos, Eye) <= Sq(length + sphere) && Past(pos, sphere + GlowReachMax) < ConeSoft;
    }

    internal sealed class NearLights
    {
        private const float Coarse = 64f;
        private const float WideReach = 2048f;   // a light reaching farther (none since NearRFor) is checked by every part on its own
        private const float BigSphere = 4096f;   // a part this big checks every light
        private readonly List<LightRec> lights;
        private readonly List<int> wide = new();
        private readonly HashSet<(int, int)> hot = new();
        private readonly Dictionary<(int, int), List<int>> grid = new();
        private readonly float maxR;

        public NearLights(List<LightRec> lights)
        {
            this.lights = lights;
            for (var li = 0; li < lights.Count; li++)
            {
                var l = lights[li];
                var e = l.NearR + LampSearch;
                if (!(e <= WideReach)) { wide.Add(li); continue; }
                maxR = MathF.Max(maxR, e);
                int x0 = CoarseOf(l.Pos.X - e), x1 = CoarseOf(l.Pos.X + e), z0 = CoarseOf(l.Pos.Z - e), z1 = CoarseOf(l.Pos.Z + e);
                for (var cx = x0; cx <= x1; cx++)
                    for (var cz = z0; cz <= z1; cz++) hot.Add((cx, cz));
                var c = Cell(l.Pos);
                if (!grid.TryGetValue(c, out var list)) grid[c] = list = new List<int>();
                list.Add(li);
            }
        }

        private static int CoarseOf(float v) => (int)MathF.Floor(v / Coarse);

        private bool Reaches(int li, Vector3 pos, float sphere)
        {
            var l = lights[li];
            return Vector3.DistanceSquared(l.Pos, pos) < Sq(l.NearR + sphere + LampSearch);
        }

        public bool Near(Vector3 pos, float sphere)
        {
            foreach (var li in wide) if (Reaches(li, pos, sphere)) return true;
            if (lights.Count == wide.Count) return false;
            if (sphere < BigSphere)
            {
                // the quick no: no light's reach in the 64 m cells the part's sphere touches (when they're fewer than the cells reached)
                int x0 = CoarseOf(pos.X - sphere), x1 = CoarseOf(pos.X + sphere), z0 = CoarseOf(pos.Z - sphere), z1 = CoarseOf(pos.Z + sphere);
                if ((x1 - x0 + 1) * (z1 - z0 + 1) <= hot.Count)
                {
                    var any = false;
                    for (var cx = x0; cx <= x1 && !any; cx++)
                        for (var cz = z0; cz <= z1 && !any; cz++)
                            if (hot.Contains((cx, cz))) any = true;
                    if (!any) return false;
                }
                // the lights in the 16 m cells round it (maxR is at most WideReach: cr at most 385)
                var cr = (int)MathF.Ceiling((sphere + maxR) / GridCell);
                if ((2 * cr + 1) * (2 * cr + 1) <= lights.Count)
                {
                    var pc = Cell(pos);
                    for (var cx = pc.Item1 - cr; cx <= pc.Item1 + cr; cx++)
                        for (var cz = pc.Item2 - cr; cz <= pc.Item2 + cr; cz++)
                            if (grid.TryGetValue((cx, cz), out var list))
                                foreach (var li in list)
                                    if (Reaches(li, pos, sphere)) return true;
                    return false;
                }
            }
            // every light (fewer than the cells round a part this big)
            for (var li = 0; li < lights.Count; li++)
                if (Reaches(li, pos, sphere)) return true;
            return false;
        }
    }

    // (1.12.2) where a part is baked this scan (now: the scan's tick), its record updated with where it is: true while it's moving (it
    // moved within MovingSettleMs; pos, rot and scale are then where it was last seen still, or first seen), false when it's still (the
    // record's pose follows it). A new object at a layout object (another model, or more than MovedJump away: the layout reloaded) starts
    // a new record; the noise of a still part's floats is far under MovedPos and MovedRot (a quaternion's components)
    internal static bool PoseFor(Dictionary<nint, PartPose> poses, nint id, string path, ref Vector3 pos, ref Quaternion rot, ref Vector3 scale, long now)
    {
        if (!poses.TryGetValue(id, out var r) || !string.Equals(r.Path, path, StringComparison.OrdinalIgnoreCase) || !(Vector3.DistanceSquared(r.LastPos, pos) <= MovedJump * MovedJump))
        {
            poses[id] = new PartPose { Path = path, Pos = pos, Rot = rot, Scale = scale, LastPos = pos, LastRot = rot, LastScale = scale };
            return false;
        }
        var dq = MathF.Max(MathF.Max(MathF.Abs(r.LastRot.X - rot.X), MathF.Abs(r.LastRot.Y - rot.Y)), MathF.Max(MathF.Abs(r.LastRot.Z - rot.Z), MathF.Abs(r.LastRot.W - rot.W)));
        var moved = Vector3.DistanceSquared(r.LastPos, pos) > MovedPos * MovedPos || dq > MovedRot || Vector3.DistanceSquared(r.LastScale, scale) > MovedScale * MovedScale;
        r.LastPos = pos; r.LastRot = rot; r.LastScale = scale;
        if (moved) r.MovedAt = now;
        else if (r.MovedAt != 0 && now - r.MovedAt >= MovingSettleMs) r.MovedAt = 0;   // still long enough: baked where it is now
        if (r.MovedAt == 0) { r.Pos = pos; r.Rot = rot; r.Scale = scale; return false; }
        pos = r.Pos; rot = r.Rot; scale = r.Scale;
        return true;
    }

    internal static Matrix4x4 World(PartRec p) =>
        Matrix4x4.CreateScale(p.Scale) * Matrix4x4.CreateFromQuaternion(p.Rot) * Matrix4x4.CreateTranslation(p.Pos);

    // ---- sorting (static over the parts: the export check runs it too)
    internal static void Classify(List<PartRec> parts, LightRec l, List<int>? only = null)
    {
        l.Fix0.Clear(); l.Fix1.Clear();
        l.Origins = 1; l.O0 = l.Pos; l.O1 = l.Pos; l.Clear = 0.15f; l.Kind = Kind.NoLamp;
        var n = only?.Count ?? parts.Count;
        // its fixture: small parts around it
        for (var k = 0; k < n; k++)
        {
            var i = only?[k] ?? k;
            var p = parts[i];
            // (review) a lamp-like part of any size up to LampFixtureMax too (2026-11-05 exports: Limsa's lamp posts "lit3", 4.7 m; New
            // Gridania's "lamp0", 5.5 m; Thavnair's "lig01", 2.8 m: the light inside each, which the small-part rule missed)
            if (p.Radius <= 0f || p.Radius > (p.Lampish ? LampFixtureMax : SmallPart)) continue;
            if (Vector3.Distance(p.Center, l.Pos) <= p.Radius + FixtureGap) l.Fix0.Add(i);
        }
        if (l.Fix0.Count > 0)
        {
            // (1.8.1) the shadows come from its fixtures' nearest glowing piece (the shade) when the light is within GlowReach of it; else, and
            // for fixtures with no glows known, from the light's own place (1.8.0's rule). (A first try dropped a light farther than 2 m from
            // every glow as not at that lamp: New Gridania's export showed two of its hanging lamps' bright lights 2.1-2.2 m off their shades.)
            l.Kind = Kind.AtLamp; l.Clear = 0.05f;
            var glowD = float.MaxValue; var glowAt = l.Pos;
            foreach (var i in l.Fix0)
            {
                var gl = parts[i].Glows;
                if (gl == null) continue;
                foreach (var c in gl) { var d = Vector3.Distance(c, l.Pos); if (d < glowD) { glowD = d; glowAt = c; } }
            }
            if (glowD <= GlowReach) { l.O0 = glowAt; l.O1 = glowAt; }
            return;
        }
        // lamp-like parts near it
        var lamps = new List<(int I, float D)>();
        for (var k = 0; k < n; k++)
        {
            var i = only?[k] ?? k;
            var p = parts[i];
            if (!p.Lampish || p.Radius <= 0f || p.Radius > SmallPart * 2f) continue;
            var d = Vector3.Distance(Horizontal(p.Center), Horizontal(l.Pos));
            if (d <= LampSearch && MathF.Abs(p.Center.Y - l.Pos.Y) <= p.Radius + 1.5f) lamps.Add((i, d));
        }
        if (lamps.Count == 0) return;
        lamps.Sort((a, b) => a.D.CompareTo(b.D));
        // two on opposite sides: between lamps
        for (var a = 0; a < lamps.Count; a++)
            for (var b = a + 1; b < lamps.Count; b++)
            {
                var va = Horizontal(parts[lamps[a].I].Center - l.Pos);
                var vb = Horizontal(parts[lamps[b].I].Center - l.Pos);
                var la = va.Length(); var lbn = vb.Length();
                if (la < 0.2f || lbn < 0.2f) continue;
                if (Vector3.Dot(va, vb) / (la * lbn) > -0.5f) continue;   // within 120 degrees: not opposite
                l.Kind = Kind.Between; l.Origins = 2;
                l.O0 = OriginIn(parts[lamps[a].I], l.Pos); l.O1 = OriginIn(parts[lamps[b].I], l.Pos);
                l.Fix0.Add(lamps[a].I); l.Fix1.Add(lamps[b].I); l.Clear = 0.05f;
                return;
            }
        if (lamps[0].D <= BesideLamp)
        {
            l.Kind = Kind.BesideLamp; l.O0 = OriginIn(parts[lamps[0].I], l.Pos); l.Fix0.Add(lamps[0].I); l.Clear = 0.05f;
        }
    }

    private static Vector3 Horizontal(Vector3 v) => new(v.X, 0f, v.Z);

    // a lamp part's light: under its sphere's middle, at the light's height (kept inside the part's sphere)
    internal static Vector3 OriginIn(PartRec p, Vector3 light)
    {
        // (1.8.1) the lamp's glowing piece nearest the light (its shade), when known
        if (p.Glows is { Count: > 0 } g)
        {
            var best = g[0]; var bd = Vector3.DistanceSquared(best, light);
            for (var k = 1; k < g.Count; k++) { var d = Vector3.DistanceSquared(g[k], light); if (d < bd) { bd = d; best = g[k]; } }
            return best;
        }
        var y = Math.Clamp(light.Y, p.Center.Y - p.Radius * 0.9f, p.Center.Y + p.Radius * 0.9f);
        return new Vector3(p.Center.X, y, p.Center.Z);
    }

    // (1.8.1) a model's glowing pieces placed in the world (null: none)
    internal static List<Vector3>? PlaceGlows(ModelData m, Matrix4x4 M)
    {
        if (m.Glows.Count == 0) return null;
        var g = new List<Vector3>(m.Glows.Count);
        foreach (var c in m.Glows) g.Add(Vector3.Transform(c, M));
        return g;
    }

    // ---- the models (review: read on a worker, one at a time, nearest first; taken in on the framework thread)
    private void TakeRead()
    {
        while (readDone.TryDequeue(out var r))
        {
            if (r.Gen != gen) continue;   // (an earlier visit's)
            queued.Remove(r.Path);
            models[r.Path] = r.Md;
            if (r.Md == null) ModelsFailed++; else { ModelsLoaded++; modelBytes += r.Md.Bytes; }
        }
    }

    private void StartReader(IDataManager data)
    {
        if (stopping || toRead.IsEmpty || (reader != null && !reader.IsCompleted)) return;
        reader = Task.Run(() =>
        {
            while (!stopping && toRead.TryDequeue(out var item))
            {
                if (item.Gen != gen) continue;
                ModelData? md = null;
                try { md = Read(data, item.Path); }
                catch (Exception ex) { Plugin.Log.Debug($"Lightwarden: the lamp bake couldn't read {item.Path}: {ex.Message}"); md = null; }
                readDone.Enqueue((item.Gen, item.Path, md));
            }
        });
    }

    /// <summary>Unloading: the worker and a write under way finished (a few seconds at most).</summary>
    public void Stop()
    {
        stopping = true;
        try { reader?.Wait(3000); } catch { }
        try { writing?.Wait(3000); } catch { }
    }

    private ModelData? Read(IDataManager data, string path)
    {
        var mdl = data.GetFile<MdlFile>(path);
        if (mdl == null) return null;
        return ReadModel(mdl, path, m => MaterialCast(data, m), readLooks ? m => MaterialLook(data, m) : null);
    }

    // a model's shapes for the bake (the export check reads its files with this too). (1.11.0) cast: how each mesh's material casts.
    // (1.12.0) look (null: none): each mesh's material's colour and glow, for its albedo and the model's lamps
    internal static ModelData ReadModel(MdlFile mdl, string path, Func<Material?, MeshCast> cast, Func<Material?, MatLook?>? look = null)
    {
        var model = new Model(mdl, Model.ModelLod.High, 1);
        var md = new ModelData { Lampish = IsLampish(path), Looked = look != null, Window = WindowName(path) };
        var min = new Vector3(float.MaxValue); var max = new Vector3(float.MinValue);
        var maskSeen = new HashSet<MaskData>(ReferenceEqualityComparer.Instance);
        // (1.37) a terrain plate with the ground itself among its meshes (see PlateLeavesOut)
        var plateHasGround = false;
        if (IsPlate(path))
            foreach (var mesh in model.Meshes)
                if (mesh?.Types != null && mesh.Vertices != null && mesh.Indices != null && mesh.Indices.Length >= 3)
                    foreach (var t in mesh.Types) if (t is Mesh.MeshType.Main) plateHasGround = true;
        foreach (var mesh in model.Meshes)
        {
            if (mesh == null || mesh.Vertices == null || mesh.Indices == null || mesh.Indices.Length < 3) continue;
            var skip = false;
            var glowOk = true;
            bool isGround = false, isStandIn = false;
            if (mesh.Types != null)
                foreach (var t in mesh.Types)
                {
                    if (t is Mesh.MeshType.Main) isGround = true;
                    if (t is Mesh.MeshType.Shadow or Mesh.MeshType.TerrainShadow) isStandIn = true;
                    if (t is Mesh.MeshType.Water or Mesh.MeshType.VerticalFog or Mesh.MeshType.LightShaft or Mesh.MeshType.Glass) skip = true;
                    if (t is Mesh.MeshType.Water or Mesh.MeshType.VerticalFog or Mesh.MeshType.LightShaft or Mesh.MeshType.Shadow) glowOk = false;
                }
            // (1.8.1) its glowing pieces, whether it casts or not (a lantern's glass glows and casts nothing; a shadow-only stand-in never glows)
            if (glowOk && GlowingMaterial(mesh.Material)) AddGlows(md, mesh);
            // (1.12.0) its material's look: its glowing triangles as lamps (cast or not, as above), its colour
            var lk = look?.Invoke(mesh.Material);
            if (glowOk && lk != null && lk.Glows)
            {
                // (1.30) each lamp made from this mesh keeps its material's name, and whether it says window glass
                var before = md.Lamps.Count;
                GlowLampsOf(mesh, lk, md.Lamps);
                var mat = FileName(mesh.Material?.ResolvedPath ?? mesh.Material?.MaterialPath);
                var win = WindowName(mat);
                for (var li = before; li < md.Lamps.Count; li++) { md.Lamps[li].Material = mat; md.Lamps[li].Window = win; }
            }
            if (skip || PlateLeavesOut(plateHasGround, isGround, isStandIn)) continue;
            var how = cast(mesh.Material);
            if (how.Kind == CastKind.None) continue;
            var nv = mesh.Vertices.Length;
            float[]? uv = null;
            if (how.Kind == CastKind.CutOut)
            {
                // (1.11.0) its UVs; none: it can't be cut, so it casts nothing (as 1.8-1.10 did every cut-out)
                uv = how.Mask == null ? null : ScaledUvs(mesh.Vertices, how.UvScale);
                if (uv == null) continue;
            }
            var pos = new float[nv * 3];
            for (var v = 0; v < nv; v++)
            {
                var p = mesh.Vertices[v].Position ?? Vector4.Zero;
                pos[v * 3] = p.X; pos[v * 3 + 1] = p.Y; pos[v * 3 + 2] = p.Z;
                var q = new Vector3(p.X, p.Y, p.Z);
                min = Vector3.Min(min, q); max = Vector3.Max(max, q);
            }
            var idx = new uint[mesh.Indices.Length - mesh.Indices.Length % 3];
            for (var k = 0; k < idx.Length; k++)
            {
                var i = mesh.Indices[k];
                idx[k] = i < nv ? i : 0u;
            }
            md.Meshes.Add(new MeshData
            {
                Pos = pos, Idx = idx, Uv = uv, Mask = uv != null ? how.Mask : null, Threshold = how.Threshold, Address = how.Address,
                Albedo = lk != null ? MeshAlbedo(mesh, lk) : new Vector3(GlowAlbedoDefault), Emits = lk != null && lk.Glows,
            });
            md.Bytes += pos.Length * 4L + idx.Length * 4L + (uv?.Length ?? 0) * 4L;
            if (uv != null && maskSeen.Add(how.Mask!)) md.Bytes += how.Mask!.A.Length;
        }
        // (1.12.3) a chandelier's shades: its overlapping pieces one lamp
        if (md.Lamps.Count > 1) MergeGlowLamps(md.Lamps);
        if (md.Meshes.Count == 0)
        {
            // (1.12.3) nothing that casts: its bounds from its lamps (a model of glowing glass alone keeps its lamps; 1.12.0-1.12.2 left them
            // out with the radius 0)
            if (md.Lamps.Count == 0) { md.Center = Vector3.Zero; md.Radius = 0f; return md; }
            var lmn = new Vector3(float.MaxValue); var lmx = new Vector3(float.MinValue);
            foreach (var l in md.Lamps) { lmn = Vector3.Min(lmn, l.Center - new Vector3(l.Radius)); lmx = Vector3.Max(lmx, l.Center + new Vector3(l.Radius)); }
            md.Center = (lmn + lmx) * 0.5f;
            md.Radius = Vector3.Distance(lmx, md.Center);
            return md;
        }
        md.Center = (min + max) * 0.5f;
        md.Radius = Vector3.Distance(max, md.Center);
        return md;
    }

    // (1.12.3) a model's glowing pieces that overlap (one's centre inside the other's sphere: a chandelier's inner and outer shades, a
    // lantern's two faces) as one lamp: their power and area added, the centre and the facing weighted by their light (opposite facings
    // cancel to a globe's), the radius round both. (The Studium, 2026-11-05: each chandelier was two of the 48 lamps, its shades facing up
    // and down 1 m apart.) Repeated until none overlap
    internal static void MergeGlowLamps(List<GlowLamp> lamps)
    {
        for (var merged = true; merged && lamps.Count > 1;)
        {
            merged = false;
            for (var i = 0; i < lamps.Count && !merged; i++)
                for (var j = i + 1; j < lamps.Count && !merged; j++)
                {
                    var a = lamps[i]; var b = lamps[j];
                    if (!(Vector3.Distance(a.Center, b.Center) <= MathF.Max(a.Radius, b.Radius))) continue;
                    var wa = Vector3.Dot(a.Power, LumW); var wb = Vector3.Dot(b.Power, LumW);
                    var w = wa + wb;
                    if (!(w > 0f)) continue;
                    var c = (a.Center * wa + b.Center * wb) / w;
                    var dir = (a.Dir * wa + b.Dir * wb) / w;
                    if (dir.Length() > 1f) dir = Vector3.Normalize(dir);
                    var r = MathF.Max(Vector3.Distance(a.Center, c) + a.Radius, Vector3.Distance(b.Center, c) + b.Radius);
                    var top = wa >= wb ? a : b;   // (1.30) the brighter one's material and kind
                    lamps[i] = new GlowLamp { Center = c, Power = a.Power + b.Power, Dir = dir, Area = a.Area + b.Area, Radius = r, White = a.White + b.White,   // (1.13.1 white)
                                              Material = top.Material, Window = top.Window };
                    lamps.RemoveAt(j);
                    merged = true;
                }
        }
    }

    // (1.30) window glass, by name: a model or material whose name has a word (between '_') whose letters, before its number, are "win"
    // or "wid" and at most one more ("winx", "wids"), "lwid" and at most one more ("lwidl"), "window" or "mado"; or "wind" with a
    // number right after it ("wind1a": the game's short for window; "wind" alone or "windmill" isn't). From the exports of 2026-11-05
    // and 11-11: the inns' panes are the models n4ti_a1_win05-07 and k5ti_a1_winx1-2, with the materials n4ti_a1_win01a and
    // n4t1_ju_wind1a; Old Sharlayan's houses have k5t1_ju_win01-15, k5t1_ju_lwid2/3/l/r and k5t1_uv_wind1/2; Western La Noscea's
    // fortress buttresses (s1f4_b1_bfsw3) glow from the materials s1f4_b1_wids1a-3a. Not "wing", "wine", "wide", "wink".
    private static readonly HashSet<string> NotWindowWords = new(StringComparer.Ordinal) { "wing", "wine", "wide", "wink" };
    internal static bool WindowName(string? p)
    {
        var name = FileName(p);
        if (name.Length == 0) return false;
        foreach (var word in name.Split('_'))
        {
            var n = 0;
            while (n < word.Length && word[n] >= 'a' && word[n] <= 'z') n++;
            if (n == 0) continue;
            var w = word[..n];
            if (w == "window" || w == "mado") return true;
            if (w == "wind") { if (n < word.Length && word[n] >= '0' && word[n] <= '9') return true; continue; }
            if ((w.StartsWith("win", StringComparison.Ordinal) || w.StartsWith("wid", StringComparison.Ordinal)) && n <= 4 && !NotWindowWords.Contains(w)) return true;
            if (w.StartsWith("lwid", StringComparison.Ordinal) && n <= 5) return true;
        }
        return false;
    }

    // (1.30) a path's file name, lower case, without its folder or its .mdl / .mtrl
    internal static string FileName(string? p)
    {
        if (string.IsNullOrEmpty(p)) return "";
        var name = p.ToLowerInvariant();
        var slash = name.LastIndexOfAny(new[] { '/', '\\' });
        if (slash >= 0) name = name[(slash + 1)..];
        if (name.EndsWith(".mtrl", StringComparison.Ordinal) || name.EndsWith(".mdl", StringComparison.Ordinal)) name = name[..name.LastIndexOf('.')];
        return name;
    }

    // (1.8.1) a material named like a lamp: the lamp words, or a lamp token followed by its number in any of the name's words
    // ("f1t0_b0_lamp1_h": the Adders' Nest's shades; their frames are "f1t0_a0_komo1_h"). Materials named otherwise aren't taken as glowing
    // (the emissive constant is still to be checked against exported materials).
    internal static bool GlowingMaterial(Material? m) => GlowingName(m?.ResolvedPath ?? m?.MaterialPath);

    // (the material's path or name; tests: bake180cs)
    internal static bool GlowingName(string? p)
    {
        if (string.IsNullOrEmpty(p)) return false;
        var name = p.ToLowerInvariant();
        var slash = name.LastIndexOf('/');
        if (slash >= 0) name = name[(slash + 1)..];
        if (name.EndsWith(".mtrl", StringComparison.Ordinal)) name = name[..^5];
        foreach (var w in NotLampWords) name = name.Replace(w, "_", StringComparison.Ordinal);
        foreach (var w in LampWords) if (name.Contains(w, StringComparison.Ordinal)) return true;
        foreach (var word in name.Split('_'))
        {
            var n = 0;
            while (n < word.Length && word[n] >= 'a' && word[n] <= 'z') n++;
            if (n > 0 && n < word.Length && word[n] >= '0' && word[n] <= '9' && LampTokens.Contains(word[..n])) return true;
        }
        return false;
    }

    // (1.8.1) a glowing mesh's pieces: its vertices in 0.25 m cells, cells joined by its triangles; each piece at most GlowPieceMax across
    // (a shade, a bulb; not a rod or a wall) kept by its box's centre (several shades in one mesh stay apart)
    private static void AddGlows(ModelData md, Mesh mesh)
    {
        var vs = mesh.Vertices;
        var n = vs.Length;
        if (n == 0 || md.Glows.Count >= MaxGlows) return;
        var pos = new Vector3[n];
        for (var v = 0; v < n; v++) { var q = vs[v].Position ?? Vector4.Zero; pos[v] = new Vector3(q.X, q.Y, q.Z); }
        AddGlowPieces(md.Glows, pos, mesh.Indices);
    }

    // (the pieces of one glowing mesh's positions and triangles, model space; tests: bake180cs)
    internal static void AddGlowPieces(List<Vector3> glows, Vector3[] pos, ushort[] ix)
    {
        var n = pos.Length;
        if (n == 0 || glows.Count >= MaxGlows) return;
        var cellOf = new int[n];
        var cells = new Dictionary<(int, int, int), int>();
        var parent = new List<int>();
        int Find(int a) { while (parent[a] != a) { parent[a] = parent[parent[a]]; a = parent[a]; } return a; }
        for (var v = 0; v < n; v++)
        {
            var k = ((int)MathF.Floor(pos[v].X * 4f), (int)MathF.Floor(pos[v].Y * 4f), (int)MathF.Floor(pos[v].Z * 4f));
            if (!cells.TryGetValue(k, out var id)) { id = parent.Count; parent.Add(id); cells[k] = id; }
            cellOf[v] = id;
        }
        var used = new bool[n];   // (a vertex no triangle uses is no piece)
        for (var t = 0; t + 2 < ix.Length; t += 3)
        {
            int a = ix[t], b = ix[t + 1], c = ix[t + 2];
            if (a >= n || b >= n || c >= n) continue;
            used[a] = used[b] = used[c] = true;
            var ra = Find(cellOf[a]);
            var rb = Find(cellOf[b]);
            if (rb != ra) parent[rb] = ra;
            var rc = Find(cellOf[c]);
            if (rc != ra) parent[rc] = ra;
        }
        var box = new Dictionary<int, (Vector3 Mn, Vector3 Mx)>();
        for (var v = 0; v < n; v++)
        {
            if (!used[v]) continue;
            var r = Find(cellOf[v]);
            box[r] = box.TryGetValue(r, out var bb) ? (Vector3.Min(bb.Mn, pos[v]), Vector3.Max(bb.Mx, pos[v])) : (pos[v], pos[v]);
        }
        foreach (var (_, bb) in box)
        {
            var size = bb.Mx - bb.Mn;
            if (MathF.Max(size.X, MathF.Max(size.Y, size.Z)) > GlowPieceMax) continue;
            glows.Add((bb.Mn + bb.Mx) * 0.5f);
            if (glows.Count >= MaxGlows) break;
        }
    }

    internal static bool IsLampish(string path)
    {
        var name = path.ToLowerInvariant();
        var slash = name.LastIndexOf('/');
        if (slash >= 0) name = name[(slash + 1)..];
        if (name.EndsWith(".mdl", StringComparison.Ordinal)) name = name[..^4];
        foreach (var w in NotLampWords) name = name.Replace(w, "_", StringComparison.Ordinal);
        foreach (var w in LampWords) if (name.Contains(w, StringComparison.Ordinal)) return true;
        // the last word's letters (before its number): "lig03" -> "lig"
        var us = name.LastIndexOf('_');
        var last = us >= 0 ? name[(us + 1)..] : name;
        var n = 0;
        while (n < last.Length && last[n] >= 'a' && last[n] <= 'z') n++;
        return n > 0 && LampTokens.Contains(last[..n]);
    }

    // how a material casts (the worker; cached by its path): not water, light shafts, fog cards, scrolling water or decals; (1.11.0) a
    // cut-out with its colour map's alpha when it has the alpha-test key (ShadowRule), else whole. (1.8-1.10: any alpha threshold cast
    // nothing.) A material that can't be read casts whole, as before.
    private MeshCast MaterialCast(IDataManager data, Material? mat)
    {
        if (mat == null) return MeshCast.Whole;
        var path = mat.ResolvedPath ?? mat.MaterialPath;
        if (string.IsNullOrEmpty(path)) return MeshCast.Whole;
        if (materialCasts.TryGetValue(path, out var c)) return c;
        var how = MeshCast.Whole;
        try
        {
            var mf = data.GetFile<MtrlFile>(path);
            if (mf != null)
            {
                var shpk = new Material(mf).ShaderPack ?? "";
                var keys = new List<(uint, uint)>();
                if (mf.ShaderKeys != null) foreach (var k in mf.ShaderKeys) keys.Add((k.Category, k.Value));
                var rule = ShadowRule(shpk, keys, id => ConstantOf(mf, id));
                if (rule.Kind == CastKind.None) how = MeshCast.Nothing;
                else if (rule.Kind == CastKind.CutOut)
                {
                    // the colour map (its sampler's texture) and its address modes; no colour map: nothing (it can't be cut)
                    how = MeshCast.Nothing;
                    if (mf.Samplers != null && mf.TextureOffsets != null)
                        foreach (var s in mf.Samplers)
                        {
                            if (s.SamplerId != SamplerColorMap0 || s.TextureIndex >= mf.TextureOffsets.Length) continue;
                            var mask = MaskFor(data, TexturePath(mf, s.TextureIndex), (mf.TextureOffsets[s.TextureIndex].Flags & 0x8000) != 0);
                            how = CutCast(rule, mask, s.Flags & 15u);
                            break;
                        }
                }
            }
        }
        catch { how = MeshCast.Whole; }
        materialCasts[path] = how;
        return how;
    }

    // (1.12.0) a material's look (the worker; cached by its path): g_DiffuseColor, g_EmissiveColor (bg.shpk's defaults 1 and 0: a
    // material that doesn't set it doesn't glow), the colour map and, for a glowing one, the specular map's alpha at LookSize, each
    // with its UV scales as the G-buffer pass reads them. A material that can't be read has none (its meshes get the default colour)
    private MatLook? MaterialLook(IDataManager data, Material? mat)
    {
        if (mat == null) return null;
        var path = mat.ResolvedPath ?? mat.MaterialPath;
        if (string.IsNullOrEmpty(path)) return null;
        if (materialLooks.TryGetValue(path, out var c)) return c;
        MatLook? look = null;
        try
        {
            var mf = data.GetFile<MtrlFile>(path);
            if (mf != null)
            {
                look = new MatLook();
                Vector3 V3(uint id, Vector3 def) => ConstantOf(mf, id) is { Length: >= 3 } v ? new Vector3(v[0], v[1], v[2]) : def;
                Vector2 V2(uint id) => ConstantOf(mf, id) is { Length: >= 2 } v ? new Vector2(v[0], v[1]) : Vector2.One;
                look.Diffuse = V3(GDiffuseColor, Vector3.One);
                look.Emissive = V3(GEmissiveColor, Vector3.Zero);
                if (!float.IsFinite(look.Diffuse.X + look.Diffuse.Y + look.Diffuse.Z)) look.Diffuse = Vector3.One;
                if (!float.IsFinite(look.Emissive.X + look.Emissive.Y + look.Emissive.Z) || look.Emissive.X < 0f || look.Emissive.Y < 0f || look.Emissive.Z < 0f)
                    look.Emissive = Vector3.Zero;
                var nuv = V2(GNormalUVScale);
                look.ColorUv = nuv * V2(GColorUVScale);
                look.GlowUv = nuv * V2(GSpecularUVScale);
                if (!float.IsFinite(look.ColorUv.X + look.ColorUv.Y)) look.ColorUv = Vector2.One;
                if (!float.IsFinite(look.GlowUv.X + look.GlowUv.Y)) look.GlowUv = Vector2.One;
                var crystal = string.Equals(new Material(mf).ShaderPack ?? "", "crystal.shpk", StringComparison.OrdinalIgnoreCase);
                if (mf.Samplers != null && mf.TextureOffsets != null)
                    foreach (var s in mf.Samplers)
                    {
                        if (s.TextureIndex >= mf.TextureOffsets.Length) continue;
                        var dx11 = (mf.TextureOffsets[s.TextureIndex].Flags & 0x8000) != 0;
                        if (s.SamplerId == SamplerColorMap0 && !crystal) look.Color = LookTexture(data, TexturePath(mf, s.TextureIndex), dx11);
                        else if (s.SamplerId == SamplerEnvMap && crystal && LookTexture(data, TexturePath(mf, s.TextureIndex), dx11) is { } env)
                            look.Color = LookFlat(env);
                        else if (s.SamplerId == SamplerSpecularMap0 && look.Glows)
                        {
                            var t = LookTexture(data, TexturePath(mf, s.TextureIndex), dx11);
                            if (t != null)
                            {
                                var a = new byte[LookSize * LookSize];
                                for (var k = 0; k < a.Length; k++) a[k] = t[k * 4 + 3];
                                look.Glow = a;
                            }
                        }
                    }
            }
        }
        catch (Exception ex) { Plugin.Log.Debug($"Lightwarden: the lamps' glow couldn't read {path}: {ex.Message}"); look = null; }
        materialLooks[path] = look;
        return look;
    }

    // (1.12.0) a texture at LookSize x LookSize (B8G8R8A8, rows from the top; cached by path): its level nearest above LookSize, decoded
    // by Lumina (BC1's 1-bit alpha by Bc1Bgra, as for the masks), each texel the average of those it covers
    private byte[]? LookTexture(IDataManager data, string path, bool dx11)
    {
        if (string.IsNullOrEmpty(path)) return null;
        if (lookTextures.TryGetValue(path, out var got)) return got;
        byte[]? o = null;
        try
        {
            TexFile? tex = null;
            if (dx11)
            {
                var slash = path.LastIndexOf('/');
                tex = data.GetFile<TexFile>(path[..(slash + 1)] + "--" + path[(slash + 1)..]);
            }
            tex ??= data.GetFile<TexFile>(path);
            if (tex != null) o = LookOf(tex);
        }
        catch (Exception ex) { Plugin.Log.Debug($"Lightwarden: the lamps' glow couldn't read {path}: {ex.Message}"); o = null; }
        lookTextures[path] = o;
        return o;
    }

    // (1.12.0) a LookSize texture of one colour: each channel the root of the mean of its squares (what the G-buffer squares averages
    // as the original's); its alpha the mean
    internal static byte[] LookFlat(byte[] bgra)
    {
        var n = bgra.Length / 4;
        var o = new byte[bgra.Length];
        if (n == 0) return o;
        for (var ch = 0; ch < 4; ch++)
        {
            double sum = 0;
            for (var k = 0; k < n; k++) { var v = bgra[k * 4 + ch] / 255.0; sum += ch == 3 ? v : v * v; }
            var m = ch == 3 ? sum / n : Math.Sqrt(sum / n);
            var b = (byte)Math.Clamp((int)Math.Round(m * 255.0), 0, 255);
            for (var k = 0; k < n; k++) o[k * 4 + ch] = b;
        }
        return o;
    }

    internal static byte[]? LookOf(TexFile tex)
    {
        int w = tex.Header.Width, h = tex.Header.Height;
        if (w <= 0 || h <= 0) return null;
        var level = PickMip(w, h, Math.Max(1, tex.Header.MipCount), LookSize);
        var buf = tex.TextureBuffer.Filter(level, 0, TexFile.TextureFormat.B8G8R8A8);
        int sw = buf.Width, sh = buf.Height;
        var bgra = buf.RawData;
        if (sw <= 0 || sh <= 0 || bgra == null || bgra.Length < sw * sh * 4) return null;
        if (tex.Header.Format == TexFile.TextureFormat.DXT1)
        {
            // Lumina's decoder drops BC1's alpha: put D3D's back
            var raw = tex.TextureBuffer.Filter(level, 0, null);
            if (Bc1Bgra(raw.RawData, raw.Width, raw.Height) is { } a && raw.Width == sw && raw.Height == sh)
                for (var k = 0; k < sw * sh; k++) bgra[k * 4 + 3] = a[k * 4 + 3];
        }
        return Resample4(bgra, sw, sh, LookSize);
    }

    // B8G8R8A8 resampled to size x size, all four channels: each texel the average of the source texels it covers (MaskFromBgra's)
    internal static byte[] Resample4(byte[] bgra, int sw, int sh, int size)
    {
        var o = new byte[size * size * 4];
        for (var y = 0; y < size; y++)
        {
            int y0 = (int)((long)y * sh / size), y1 = Math.Max(y0 + 1, (int)((long)(y + 1) * sh / size));
            for (var x = 0; x < size; x++)
            {
                int x0 = (int)((long)x * sw / size), x1 = Math.Max(x0 + 1, (int)((long)(x + 1) * sw / size));
                for (var ch = 0; ch < 4; ch++)
                {
                    int sum = 0, n = 0;
                    for (var yy = y0; yy < y1; yy++)
                        for (var xx = x0; xx < x1; xx++) { sum += bgra[(yy * sw + xx) * 4 + ch]; n++; }
                    o[(y * size + x) * 4 + ch] = (byte)((sum + n / 2) / n);
                }
            }
        }
        return o;
    }

    // (1.12.0) a LookSize texture read at uv (wrapping, bilinear, texel centres at (i + 0.5) / size): rgb 0..1 (B8G8R8A8), or one channel
    internal static Vector3 LookRgb(byte[] bgra, Vector2 uv)
    {
        var s = Bilinear(uv, out var i00, out var i10, out var i01, out var i11);
        Vector3 T(int i) => new(bgra[i * 4 + 2] / 255f, bgra[i * 4 + 1] / 255f, bgra[i * 4] / 255f);
        return (T(i00) * (1 - s.X) + T(i10) * s.X) * (1 - s.Y) + (T(i01) * (1 - s.X) + T(i11) * s.X) * s.Y;
    }
    internal static float LookOne(byte[] a, Vector2 uv)
    {
        var s = Bilinear(uv, out var i00, out var i10, out var i01, out var i11);
        return ((a[i00] * (1 - s.X) + a[i10] * s.X) * (1 - s.Y) + (a[i01] * (1 - s.X) + a[i11] * s.X) * s.Y) / 255f;
    }
    private static Vector2 Bilinear(Vector2 uv, out int i00, out int i10, out int i01, out int i11)
    {
        if (!float.IsFinite(uv.X + uv.Y)) uv = Vector2.Zero;
        var fx = uv.X * LookSize - 0.5f; var fy = uv.Y * LookSize - 0.5f;
        var x0 = (int)MathF.Floor(fx); var y0 = (int)MathF.Floor(fy);
        var s = new Vector2(fx - x0, fy - y0);
        int W(int v) => ((v % LookSize) + LookSize) % LookSize;
        int xa = W(x0), xb = W(x0 + 1), ya = W(y0), yb = W(y0 + 1);
        i00 = ya * LookSize + xa; i10 = ya * LookSize + xb; i01 = yb * LookSize + xa; i11 = yb * LookSize + xb;
        return s;
    }

    private static readonly Vector3 LumW = new(0.2126f, 0.7152f, 0.0722f);
    private static Vector2 Uv0(Vertex v) => v.UV is { } t ? new Vector2(t.X, t.Y) : Vector2.Zero;

    // (1.12.0) a mesh's albedo: the G-buffer's (colour x g_DiffuseColor)^2 at each triangle's middle UV, weighted by its area (the
    // default without a colour map: as the G-buffer, the diffuse colour alone squared)
    internal static Vector3 MeshAlbedo(Mesh mesh, MatLook lk)
    {
        var vs = mesh.Vertices; var ix = mesh.Indices;
        if (vs == null || ix == null) return MeshAlbedo(Array.Empty<Vector3>(), Array.Empty<Vector2>(), Array.Empty<ushort>(), lk);
        var pos = new Vector3[vs.Length]; var uvs = new Vector2[vs.Length];
        for (var v = 0; v < vs.Length; v++) { pos[v] = P3(vs[v]); uvs[v] = Uv0(vs[v]); }
        return MeshAlbedo(pos, uvs, ix, lk);
    }

    // (the triangles' part: tests bake180cs)
    internal static Vector3 MeshAlbedo(Vector3[] pos, Vector2[] uvs, ushort[] ix, MatLook lk)
    {
        var sum = Vector3.Zero; var area = 0.0;
        if (lk.Color != null)
            for (var t = 0; t + 2 < ix.Length; t += 3)
            {
                int a = ix[t], b = ix[t + 1], c = ix[t + 2];
                if (a >= pos.Length || b >= pos.Length || c >= pos.Length) continue;
                var ar = 0.5f * Vector3.Cross(pos[b] - pos[a], pos[c] - pos[a]).Length();
                if (!(ar > 0f)) continue;
                var uv = (uvs[a] + uvs[b] + uvs[c]) / 3f;
                var col = LookRgb(lk.Color, uv * lk.ColorUv) * lk.Diffuse;
                sum += col * col * ar; area += ar;
            }
        // (no colour map read: the default tinted by g_DiffuseColor; a colour map on no triangle with an area: the default)
        var albedo = area > 0 ? sum / (float)area : lk.Color == null ? lk.Diffuse * lk.Diffuse * GlowAlbedoDefault : new Vector3(GlowAlbedoDefault);
        if (!float.IsFinite(albedo.X + albedo.Y + albedo.Z)) albedo = new Vector3(GlowAlbedoDefault);
        return Vector3.Clamp(albedo, Vector3.Zero, Vector3.One);
    }
    private static Vector3 P3(Vertex v) { var q = v.Position ?? Vector4.Zero; return new Vector3(q.X, q.Y, q.Z); }

    // (1.12.0) a glowing mesh's lamps: each triangle's glow at its middle UV (g_EmissiveColor x colour^2 x the specular map's alpha),
    // the glowing ones joined into pieces by 0.25 m cells as AddGlowPieces does; each piece at most GlowLampMax across. Its normal
    // from the vertices' (the faces' winding isn't trusted)
    internal static void GlowLampsOf(Mesh mesh, MatLook lk, List<GlowLamp> lamps)
    {
        var vs = mesh.Vertices; var ix = mesh.Indices;
        if (vs == null || ix == null || vs.Length == 0 || lamps.Count >= MaxGlows) return;
        var pos = new Vector3[vs.Length]; var uvs = new Vector2[vs.Length]; var nrm = new Vector3[vs.Length];
        for (var v = 0; v < vs.Length; v++)
        {
            pos[v] = P3(vs[v]); uvs[v] = Uv0(vs[v]);
            nrm[v] = vs[v].Normal is { } nn ? new Vector3(nn.X, nn.Y, nn.Z) : Vector3.Zero;
        }
        GlowLampsOf(pos, uvs, nrm, ix, lk, lamps);
    }

    // (the triangles' part: tests bake180cs)
    internal static void GlowLampsOf(Vector3[] pos, Vector2[] uvs, Vector3[] nrm, ushort[] ix, MatLook lk, List<GlowLamp> lamps)
    {
        var n = pos.Length;
        var tris = new List<(int A, int B, int C, float Area, Vector3 L, float Lum, Vector3 N, Vector3 Mid, Vector3 W)>();
        for (var t = 0; t + 2 < ix.Length; t += 3)
        {
            int a = ix[t], b = ix[t + 1], c = ix[t + 2];
            if (a >= n || b >= n || c >= n) continue;
            var cr = Vector3.Cross(pos[b] - pos[a], pos[c] - pos[a]);
            var ar = 0.5f * cr.Length();
            if (!(ar > 1e-8f)) continue;
            var uv = (uvs[a] + uvs[b] + uvs[c]) / 3f;
            var col = lk.Color != null ? LookRgb(lk.Color, uv * lk.ColorUv) : Vector3.One;
            var mask = lk.Glow != null ? LookOne(lk.Glow, uv * lk.GlowUv) : 1f;
            var W = col * col * mask;   // (1.13.1) without the material's glow colour
            var L = lk.Emissive * W;
            var lum = Vector3.Dot(L, LumW);
            if (!(lum > 1e-6f)) continue;
            var vn = nrm[a] + nrm[b] + nrm[c];
            var nf = vn.LengthSquared() > 1e-12f ? Vector3.Normalize(vn) : cr / (2f * ar);
            tris.Add((a, b, c, ar, L, lum, nf, (pos[a] + pos[b] + pos[c]) / 3f, W));
        }
        if (tris.Count == 0) return;
        // pieces: the glowing triangles' vertices in 0.25 m cells, cells joined by those triangles
        var cells = new Dictionary<(int, int, int), int>();
        var parent = new List<int>();
        int Find(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; }
        int CellOf(Vector3 p)
        {
            var k = ((int)MathF.Floor(p.X * 4f), (int)MathF.Floor(p.Y * 4f), (int)MathF.Floor(p.Z * 4f));
            if (!cells.TryGetValue(k, out var id)) { id = parent.Count; parent.Add(id); cells[k] = id; }
            return id;
        }
        var triCell = new int[tris.Count];
        for (var i = 0; i < tris.Count; i++)
        {
            var (a, b, c, _, _, _, _, _, _) = tris[i];
            var ra = Find(CellOf(pos[a])); var rb = Find(CellOf(pos[b]));
            if (rb != ra) parent[rb] = ra;
            var rc = Find(CellOf(pos[c]));
            if (rc != ra) parent[rc] = ra;
            triCell[i] = ra;
        }
        var groups = new Dictionary<int, List<int>>();
        for (var i = 0; i < tris.Count; i++)
        {
            var r = Find(triCell[i]);
            if (!groups.TryGetValue(r, out var g)) groups[r] = g = new List<int>();
            g.Add(i);
        }
        foreach (var (_, g) in groups)
        {
            var mn = new Vector3(float.MaxValue); var mx = new Vector3(float.MinValue);
            double area = 0, wsum = 0;
            var power = Vector3.Zero; var dir = Vector3.Zero; var mid = Vector3.Zero; var white = Vector3.Zero;
            foreach (var i in g)
            {
                var tr = tris[i];
                foreach (var v in new[] { tr.A, tr.B, tr.C }) { mn = Vector3.Min(mn, pos[v]); mx = Vector3.Max(mx, pos[v]); }
                area += tr.Area; power += tr.L * tr.Area; white += tr.W * tr.Area;
                var w = tr.Lum * tr.Area; wsum += w;
                dir += tr.N * w; mid += tr.Mid * w;
            }
            var size = mx - mn;
            if (MathF.Max(size.X, MathF.Max(size.Y, size.Z)) > GlowLampMax || !(wsum > 0)) continue;
            var centre = mid / (float)wsum;
            var radius = 0.02f;
            foreach (var i in g)
            {
                var tr = tris[i];
                radius = MathF.Max(radius, MathF.Max(Vector3.Distance(pos[tr.A], centre), MathF.Max(Vector3.Distance(pos[tr.B], centre), Vector3.Distance(pos[tr.C], centre))));
            }
            var d = dir / (float)wsum;
            if (d.Length() > 1f) d = Vector3.Normalize(d);
            lamps.Add(new GlowLamp { Center = centre, Power = power, Dir = d, Area = (float)area, Radius = radius, White = white });
            if (lamps.Count >= MaxGlows) break;
        }
    }

    // (1.12.0) a model's lamp placed by its part's world matrix: the centre moved, the area and power by the scale's square (the
    // scales' geometric mean), the radius by the largest scale, the facing turned
    internal static GlowLamp PlaceLamp(GlowLamp m, Matrix4x4 M, Vector3 scale)
    {
        var s = MathF.Cbrt(MathF.Abs(scale.X * scale.Y * scale.Z));
        var smax = MathF.Max(MathF.Abs(scale.X), MathF.Max(MathF.Abs(scale.Y), MathF.Abs(scale.Z)));
        var d = Vector3.TransformNormal(m.Dir, M);
        var dl = d.Length();
        d = dl > 1e-9f ? d / dl * m.Dir.Length() : Vector3.Zero;
        return new GlowLamp { Center = Vector3.Transform(m.Center, M), Power = m.Power * (s * s), Dir = d, Area = m.Area * (s * s), Radius = m.Radius * smax,
                              White = m.White * (s * s), Material = m.Material, Window = m.Window };
    }

    // (review, tests bake180cs) a piece's power as its object has it now, held (HoldPeak) per piece: every piece, its object's own glow or
    // its material's (2nd review: one lit by its material, weight 0, wasn't held, so an object switching between that and black dropped
    // out at each black sample, and one switched off went at the next scan instead of 1.5-3 s later)
    internal static Vector3 HeldPower(Dictionary<(nint Part, int Piece), GlowHold> peaks, PartRec p, int piece, GlowLamp g, long now)
    {
        var pw = InstancePower(g, p.Tint);
        var k = (p.Ptr, piece);
        peaks.TryGetValue(k, out var h);
        var held = HoldPeak(ref h, pw, now);
        peaks[k] = h;
        return held;
    }

    // (review, tests bake180cs) the hold: the brightest (by luminance) of the samples in this half of GlowHoldMs and the one before (so of
    // the last 1.5-3 s), whatever the scans' pace
    internal static Vector3 HoldPeak(ref GlowHold h, Vector3 pw, long now)
    {
        var half = GlowHoldMs / 2;
        var b = now / half;
        if (h.Seen == 0 || b > h.Bucket + 1) { h.Prev = Vector3.Zero; h.Cur = pw; }
        else if (b == h.Bucket + 1) { h.Prev = h.Cur; h.Cur = pw; }
        else if (b == h.Bucket && Vector3.Dot(pw, LumW) > Vector3.Dot(h.Cur, LumW)) h.Cur = pw;
        else if (b < h.Bucket) { h.Prev = Vector3.Zero; h.Cur = pw; b = h.Bucket; }   // (the clock went back: start over)
        h.Bucket = b; h.Seen = now == 0 ? 1 : now;
        return Vector3.Dot(h.Prev, LumW) > Vector3.Dot(h.Cur, LumW) ? h.Prev : h.Cur;
    }

    // (review, tests bake180cs) a followed lamp's power rose enough since it was written to write the file again (brighter only)
    internal static bool GlowMoved(float written, float now) => now > 1e-6f && now > written * GlowRewriteRatio;

    // (1.13.1, tests bake180cs) a placed lamp's power with its object's own glow (tint: rgb the colour, w its weight; the game's
    // glow = lerp(the material's glow colour, the object's, weight) x colour^2 x mask): its material's power where the weight is 0
    internal static Vector3 InstancePower(GlowLamp g, Vector4 tint)
    {
        var w = Math.Clamp(tint.W, 0f, 1f);
        if (!(w > 0f)) return g.Power;
        var c = new Vector3(MathF.Max(tint.X, 0f), MathF.Max(tint.Y, 0f), MathF.Max(tint.Z, 0f));
        return g.Power * (1f - w) + c * g.White * w;
    }

    // (1.34, tests bylights134) whether a point is by a glowing piece: within dist of its centre and inside the piece's own reach
    internal static bool ByGlow(Vector3 pos, List<LightRec> glows, float dist)
    {
        if (!(dist > 0f)) return false;
        foreach (var g in glows)
        {
            var r = MathF.Min(dist, g.Range);
            if (Vector3.DistanceSquared(pos, g.Pos) <= r * r) return true;
        }
        return false;
    }

    // (1.34, tests bylights134) the hue of the game's lights by a point: their colours (each as bright as the game has it) added, a
    // nearer one counting more (1 at the point, 0 at dist), then brought to luminance 1 and rounded to steps of 1/32 a channel (a light
    // whose colour wavers keeps the same answer). Point and spot lights that don't move; one switched off or dimmed still counts (its
    // colour says what the game meant there). Null: none within dist
    public const float HueStep = 1f / 32f;
    internal static Vector3? HueByLights(Vector3 pos, float dist, List<LightRec> lights, HashSet<nint>? moving)
    {
        if (!(dist > 0f)) return null;
        var sum = Vector3.Zero;
        foreach (var l in lights)
        {
            if (l.Kind == Kind.Glow || l.Shape < 2 || l.Shape > 5 || (moving != null && moving.Contains(l.Ptr))) continue;
            var c = l.Color;
            if (!float.IsFinite(c.X + c.Y + c.Z) || c.X < 0f || c.Y < 0f || c.Z < 0f) continue;
            var d = Vector3.Distance(l.Pos, pos);
            if (!(d < dist)) continue;
            sum += c * (1f - d / dist);
        }
        var lum = Vector3.Dot(sum, LumW);
        if (!(lum > 1e-6f) || !float.IsFinite(lum)) return null;
        var h = sum / lum;
        h = new Vector3(MathF.Round(h.X / HueStep) * HueStep, MathF.Round(h.Y / HueStep) * HueStep, MathF.Round(h.Z / HueStep) * HueStep);
        return Vector3.Dot(h, LumW) > 0f ? h : null;
    }

    // (1.34, tests bylights134) a hue kept while the new one is within a step of it in every channel: a light whose colour wavers
    // across a step's edge doesn't change the answer back and forth (each change writes the lamps' file again)
    internal static Vector3 HoldHue(Vector3 was, Vector3 now)
    {
        const float tol = HueStep * 1.001f;
        return MathF.Abs(now.X - was.X) <= tol && MathF.Abs(now.Y - was.Y) <= tol && MathF.Abs(now.Z - was.Z) <= tol ? was : now;
    }

    // (1.34) a power with a hue in place of its own colour, its luminance kept (hue 0: as it is)
    internal static Vector3 WithHue(Vector3 power, Vector3 hue)
    {
        if (hue == Vector3.Zero) return power;
        var hl = Vector3.Dot(hue, LumW);
        return hl > 0f ? hue * (Vector3.Dot(power, LumW) / hl) : power;
    }

    // (1.12.0) a lamp's brightest intensity (luminance x area, along its facing: the lobe's peak) and its reach (where that light falls
    // to GlowCutLight: B = I cos / (pi d^2))
    internal static float GlowPeak(GlowLamp g) => Vector3.Dot(g.Power, LumW) * (0.25f + 0.5f * MathF.Min(1f, g.Dir.Length()));
    internal static float GlowLampReach(GlowLamp g, float scale = 1f) =>
        Math.Clamp(MathF.Sqrt(MathF.Max(GlowPeak(g) * MathF.Max(scale, 1f), 0f) / (MathF.PI * GlowCutLight)), GlowReachMin, GlowReachMax);

    // (1.11.0) a cut-out's UVs: the first set (the game's shadow pass reads TEXCOORD0.xy) times the material's scales, two a vertex;
    // null when the mesh has none or one isn't finite
    internal static float[]? ScaledUvs(Vertex[] vs, Vector2 scale)
    {
        if (vs.Length == 0 || vs[0].UV == null) return null;
        var uv = new float[vs.Length * 2];
        for (var v = 0; v < vs.Length; v++)
        {
            if (vs[v].UV is not { } t) return null;
            uv[v * 2] = t.X * scale.X; uv[v * 2 + 1] = t.Y * scale.Y;
            if (!float.IsFinite(uv[v * 2]) || !float.IsFinite(uv[v * 2 + 1])) return null;
        }
        return uv;
    }

    // (1.11.0) a cut-out's cast from its rule and its colour map's mask: whole where every texel passes the threshold, nothing where none
    // does (exact at every level: an average of texels all on one side stays there), else cut. A mask that couldn't be read: nothing.
    internal static MeshCast CutCast(CutRule rule, MaskData? mask, uint address)
    {
        if (mask == null) return MeshCast.Nothing;
        if (mask.Min / 255f >= rule.Threshold) return MeshCast.Whole;
        if (mask.Max / 255f < rule.Threshold) return MeshCast.Nothing;
        return new MeshCast(CastKind.CutOut, mask, rule.Threshold, rule.UvScale, address & 15u);
    }

    // (1.11.0) the shadow pass's rule for a material (see AlphaTestKey): its shader package, its keys, its constants by id
    internal static CutRule ShadowRule(string shpk, IReadOnlyList<(uint Category, uint Value)> keys, Func<uint, float[]?> constant)
    {
        var name = shpk.ToLowerInvariant();
        var slash = name.LastIndexOf('/');
        if (slash >= 0) name = name[(slash + 1)..];
        foreach (var s in NoCastShaders) if (name == s) return new CutRule(CastKind.None, 0f, Vector2.One);
        uint? KeyOf(uint id) { foreach (var (k, v) in keys) if (k == id) return v; return null; }
        if (KeyOf(AlphaTestKey) != AlphaTestOn) return new CutRule(CastKind.Solid, 0f, Vector2.One);
        foreach (var s in NeverCutShaders) if (name == s) return new CutRule(CastKind.Solid, 0f, Vector2.One);
        var t = constant(GAlphaThreshold) is { Length: > 0 } a ? a[0] : 0f;
        // alpha is 0..1: a threshold at or below 0 keeps every texel, above 1 none
        if (!(t > 0f)) return new CutRule(CastKind.Solid, 0f, Vector2.One);
        if (t > 1f) return new CutRule(CastKind.None, t, Vector2.One);
        if (name == "crystal.shpk" && (KeyOf(CrystalKey) ?? CrystalTextured) != CrystalTextured) return new CutRule(CastKind.Solid, t, Vector2.One);
        Vector2 Scale(uint id) => constant(id) is { } v ? new Vector2(v.Length > 0 ? v[0] : 1f, v.Length > 1 ? v[1] : 1f) : Vector2.One;
        var uv = Scale(GNormalUVScale) * Scale(GColorUVScale);
        if (!float.IsFinite(uv.X) || !float.IsFinite(uv.Y)) uv = Vector2.One;
        return new CutRule(CastKind.CutOut, t, uv);
    }

    // a material constant's values (null: the material doesn't set it, so the package's default)
    internal static float[]? ConstantOf(MtrlFile mf, uint id)
    {
        if (mf.Constants == null || mf.ShaderValues == null) return null;
        foreach (var k in mf.Constants)
        {
            if (k.ConstantId != id) continue;
            var at = k.ValueOffset / 4; var n = k.ValueSize / 4;
            if (at < 0 || n <= 0 || at + n > mf.ShaderValues.Length) return null;
            return mf.ShaderValues.AsSpan(at, n).ToArray();
        }
        return null;
    }

    // a material's texture path (its string table)
    internal static string TexturePath(MtrlFile mf, int index)
    {
        var off = mf.TextureOffsets[index].Offset;
        var s = mf.Strings;
        if (s == null || off >= s.Length) return "";
        var end = off;
        while (end < s.Length && s[end] != 0) end++;
        return Encoding.UTF8.GetString(s, off, end - off);
    }

    // (1.11.0) a colour map's mask (cached by path). The texture's DX11 flag: its file is named with "--" in front (tried first, then
    // the plain name)
    private MaskData? MaskFor(IDataManager data, string path, bool dx11)
    {
        if (string.IsNullOrEmpty(path)) return null;
        if (masks.TryGetValue(path, out var m)) return m;
        MaskData? got = null;
        try
        {
            TexFile? tex = null;
            if (dx11)
            {
                var slash = path.LastIndexOf('/');
                tex = data.GetFile<TexFile>(path[..(slash + 1)] + "--" + path[(slash + 1)..]);
            }
            tex ??= data.GetFile<TexFile>(path);
            if (tex != null) got = MaskOf(tex);
        }
        catch (Exception ex) { Plugin.Log.Debug($"Lightwarden: the lamp bake couldn't read {path}: {ex.Message}"); got = null; }
        masks[path] = got;
        return got;
    }

    // (1.11.0) a texture's alpha as a mask: its level nearest above MaskSize (or its largest), decoded by Lumina (BC1's alpha here:
    // Lumina's decoder drops it), resampled
    internal static MaskData? MaskOf(TexFile tex)
    {
        int w = tex.Header.Width, h = tex.Header.Height;
        if (w <= 0 || h <= 0) return null;
        var level = PickMip(w, h, Math.Max(1, tex.Header.MipCount), MaskSize);
        byte[]? bgra;
        int sw, sh;
        if (tex.Header.Format == TexFile.TextureFormat.DXT1)
        {
            var raw = tex.TextureBuffer.Filter(level, 0, null);
            sw = raw.Width; sh = raw.Height;
            bgra = Bc1Bgra(raw.RawData, sw, sh);
        }
        else
        {
            var buf = tex.TextureBuffer.Filter(level, 0, TexFile.TextureFormat.B8G8R8A8);
            sw = buf.Width; sh = buf.Height; bgra = buf.RawData;
        }
        if (sw <= 0 || sh <= 0 || bgra == null || bgra.Length < sw * sh * 4) return null;
        return MaskFromBgra(bgra, sw, sh, MaskSize);
    }

    // (1.11.0) BC1 (DXT1)'s alpha as B8G8R8A8 (the colour left 0), as D3D decodes it: a block whose first colour isn't above its second
    // is in its three-colour mode, where index 3 is transparent
    internal static byte[]? Bc1Bgra(byte[]? blocks, int w, int h)
    {
        int bw = (w + 3) / 4, bh = (h + 3) / 4;
        if (blocks == null || w <= 0 || h <= 0 || blocks.Length < bw * bh * 8) return null;
        var o = new byte[w * h * 4];
        for (var by = 0; by < bh; by++)
            for (var bx = 0; bx < bw; bx++)
            {
                var at = (by * bw + bx) * 8;
                int c0 = blocks[at] | (blocks[at + 1] << 8), c1 = blocks[at + 2] | (blocks[at + 3] << 8);
                var bits = (uint)(blocks[at + 4] | (blocks[at + 5] << 8) | (blocks[at + 6] << 16) | (blocks[at + 7] << 24));
                for (var py = 0; py < 4; py++)
                    for (var px = 0; px < 4; px++)
                    {
                        int x = bx * 4 + px, y = by * 4 + py;
                        if (x >= w || y >= h) continue;
                        var i = (bits >> (2 * (py * 4 + px))) & 3u;
                        o[(y * w + x) * 4 + 3] = c0 <= c1 && i == 3u ? (byte)0 : (byte)255;
                    }
            }
        return o;
    }

    // the smallest level still at least size across (its largest side), or the largest level when the texture is smaller
    internal static int PickMip(int w, int h, int levels, int size)
    {
        var m = 0;
        while (m + 1 < levels && Math.Max(w >> (m + 1), h >> (m + 1)) >= size) m++;
        return m;
    }

    // B8G8R8A8 texels' alpha resampled to size x size: each mask texel the average of the source texels it covers (the nearest one when
    // the source is smaller)
    internal static MaskData MaskFromBgra(byte[] bgra, int sw, int sh, int size)
    {
        var a = new byte[size * size];
        byte mn = 255, mx = 0;
        for (var y = 0; y < size; y++)
        {
            int y0 = (int)((long)y * sh / size), y1 = Math.Max(y0 + 1, (int)((long)(y + 1) * sh / size));
            for (var x = 0; x < size; x++)
            {
                int x0 = (int)((long)x * sw / size), x1 = Math.Max(x0 + 1, (int)((long)(x + 1) * sw / size));
                int sum = 0, n = 0;
                for (var yy = y0; yy < y1; yy++)
                    for (var xx = x0; xx < x1; xx++) { sum += bgra[(yy * sw + xx) * 4 + 3]; n++; }
                var v = (byte)((sum + n / 2) / n);
                a[y * size + x] = v;
                if (v < mn) mn = v;
                if (v > mx) mx = v;
            }
        }
        return new MaskData { A = a, Min = mn, Max = mx };
    }

    // (1.11.0) the caches let go of the masks no model kept uses (the framework thread; the worker may add meanwhile: ConcurrentDictionary)
    private void PruneCaches()
    {
        var keep = new HashSet<MaskData>(ReferenceEqualityComparer.Instance);
        foreach (var (_, m) in models)
            if (m != null) foreach (var mesh in m.Meshes) if (mesh.Mask != null) keep.Add(mesh.Mask);
        foreach (var (k, v) in masks) if (v != null && !keep.Contains(v)) masks.TryRemove(k, out _);
        foreach (var (k, v) in materialCasts) if (v.Mask != null && !keep.Contains(v.Mask)) materialCasts.TryRemove(k, out _);
    }

    // ---- the file
    internal sealed class BakeData   // (internal for the tests: kit150\tests\bake180)
    {
        public readonly List<(uint FirstVertex, uint VertexCount, uint FirstIndex, uint IndexCount)> Meshes = new();
        public readonly List<(uint FirstMesh, uint MeshCount, Matrix4x4 M, Vector4 Sphere)> Instances = new();
        public readonly List<LightRec> Lamps = new();
        public readonly List<(uint F0, uint C0, uint F1, uint C1)> LampExcl = new();
        public readonly List<uint> Excl = new();
        public readonly List<float[]> VertexChunks = new();   // per mesh: its positions (a cut-out's too: the closed-in test skips those)
        public readonly List<uint[]> IndexChunks = new();
        public uint VertexCount, IndexCount;
        // (1.11.0) per mesh (missing: whole): its mask's index in Masks (NoMask: whole), threshold and address modes; a cut-out's first
        // vertex counts in the cut-out vertices (xyz uv), whole meshes' in the plain ones; a cut-out's UVs (null for whole meshes)
        public readonly List<(uint Mask, float Threshold, uint Address)> MeshCut = new();
        public readonly List<float[]?> UvChunks = new();
        public readonly List<MaskData> Masks = new();
        public uint CutVertexCount;
        public int CutDropped;   // cut-out meshes left out past MaxMasks
        public bool IsCut(int mesh) => mesh < MeshCut.Count && MeshCut[mesh].Mask != NoMask;
        // (1.12.0) per mesh: its albedo (linear) and whether it glows (file version 3)
        public readonly List<(Vector3 Albedo, bool Emits)> MeshLook = new();
    }

    // (1.11.0) cutOuts: the cut-out meshes go in with their masks (file version 2); else they're left out (cast nothing)
    // (1.48) shapesAt: every part within shapesReach of it goes in too (the GI's world cache), whether it reaches a lamp or not
    internal static BakeData Build(List<PartRec> parts, Dictionary<string, ModelData?> models, List<(LightRec L, float D)> cands, bool cutOuts = false,
                                   Vector3? shapesAt = null, float shapesReach = 0f)
    {
        var b = new BakeData();
        var modelFirst = new Dictionary<string, (uint First, uint Count)>(StringComparer.OrdinalIgnoreCase);
        var partInstance = new Dictionary<int, uint>();
        var maskIndex = new Dictionary<MaskData, uint>(ReferenceEqualityComparer.Instance);
        for (var i = 0; i < parts.Count; i++)
        {
            var p = parts[i];
            if (p.Moving || p.Radius <= 0f || !models.TryGetValue(p.Path, out var md) || md == null || md.Meshes.Count == 0) continue;   // (1.12.2) moving: no baked shadows
            var reaches = false;
            foreach (var (l, _) in cands)
            {
                if (Vector3.DistanceSquared(p.Center, l.O0) < Sq(l.Range + p.Radius) ||
                    (l.Origins > 1 && Vector3.DistanceSquared(p.Center, l.O1) < Sq(l.Range + p.Radius))) { reaches = true; break; }
            }
            if (!reaches && shapesAt is Vector3 sa && Vector3.DistanceSquared(p.Center, sa) < Sq(shapesReach + p.Radius)) reaches = true;   // (1.48)
            if (!reaches) continue;
            if (!modelFirst.TryGetValue(p.Path, out var mr))
            {
                var first = (uint)b.Meshes.Count;
                foreach (var m in md.Meshes)
                {
                    var nv = (uint)(m.Pos.Length / 3);
                    var mask = NoMask;
                    if (m.Mask != null)
                    {
                        if (!cutOuts || m.Uv == null || m.Uv.Length != nv * 2) continue;
                        if (!maskIndex.TryGetValue(m.Mask, out mask))
                        {
                            if (b.Masks.Count >= MaxMasks) { b.CutDropped++; continue; }
                            mask = (uint)b.Masks.Count;
                            b.Masks.Add(m.Mask);
                            maskIndex[m.Mask] = mask;
                        }
                    }
                    if (mask == NoMask) { b.Meshes.Add((b.VertexCount, nv, b.IndexCount, (uint)m.Idx.Length)); b.VertexCount += nv; }
                    else { b.Meshes.Add((b.CutVertexCount, nv, b.IndexCount, (uint)m.Idx.Length)); b.CutVertexCount += nv; }
                    b.MeshCut.Add((mask, m.Threshold, m.Address));
                    b.MeshLook.Add((m.Albedo, m.Emits));
                    b.VertexChunks.Add(m.Pos); b.IndexChunks.Add(m.Idx); b.UvChunks.Add(mask == NoMask ? null : m.Uv);
                    b.IndexCount += (uint)m.Idx.Length;
                }
                mr = (first, (uint)b.Meshes.Count - first);
                modelFirst[p.Path] = mr;
            }
            if (mr.Count == 0) continue;   // (1.11.0) only cut-outs, left out
            partInstance[i] = (uint)b.Instances.Count;
            b.Instances.Add((mr.First, mr.Count, World(p), new Vector4(p.Center, p.Radius)));
        }
        foreach (var (l, _) in cands)
        {
            var f0 = (uint)b.Excl.Count;
            foreach (var pi in l.Fix0) if (partInstance.TryGetValue(pi, out var ii)) b.Excl.Add(ii);
            var c0 = (uint)b.Excl.Count - f0;
            var f1 = (uint)b.Excl.Count;
            foreach (var pi in l.Fix1) if (partInstance.TryGetValue(pi, out var ii)) b.Excl.Add(ii);
            var c1 = (uint)b.Excl.Count - f1;
            b.Lamps.Add(l);
            b.LampExcl.Add((f0, c0, f1, c1));
        }
        return b;
    }

    // ---- (review) lights closed in: rays from each origin in ClosedDirs directions, against the parts drawn into its bake (in each
    // part's model space: the ray's start and direction through the inverse of its world matrix, so t stays in metres); a lamp whose
    // origin has ClosedShare of them blocked between its clearance and ClosedReach is dropped from the file (the game's draw for it)
    private static readonly Vector3[] ClosedDirs = FibonacciDirs(48);

    private static Vector3[] FibonacciDirs(int n)
    {
        var d = new Vector3[n];
        var golden = MathF.PI * (3f - MathF.Sqrt(5f));
        for (var i = 0; i < n; i++)
        {
            var y = 1f - 2f * (i + 0.5f) / n;
            var r = MathF.Sqrt(MathF.Max(0f, 1f - y * y));
            d[i] = new Vector3(MathF.Cos(golden * i) * r, y, MathF.Sin(golden * i) * r);
        }
        return d;
    }

    internal static void DropClosedIn(BakeData b, List<string> closedKeysOut)
    {
        var keepLamps = new List<LightRec>(); var keepExcl = new List<(uint F0, uint C0, uint F1, uint C1)>();
        for (var k = 0; k < b.Lamps.Count; k++)
        {
            var l = b.Lamps[k]; var e = b.LampExcl[k];
            var closed = false;
            if (l.Override != 1)
                for (var o = 0; o < l.Origins && !closed; o++)
                {
                    var org = o == 0 ? l.O0 : l.O1;
                    var (f, c) = o == 0 ? (e.F0, e.C0) : (e.F1, e.C1);
                    closed = Blocked(b, org, MathF.Max(l.Clear, 0.01f), f, c) >= ClosedShare;
                }
            if (closed) { closedKeysOut.Add(l.Key); continue; }
            keepLamps.Add(l); keepExcl.Add(e);
        }
        if (keepLamps.Count == b.Lamps.Count) return;
        b.Lamps.Clear(); b.Lamps.AddRange(keepLamps);
        b.LampExcl.Clear(); b.LampExcl.AddRange(keepExcl);
    }

    // the share of ClosedDirs blocked within (clear, ClosedReach) from org. Per part near: the ray's start and the directions in its
    // model space, and the reach as a box there (a world sphere of ClosedReach through the inverse: per model axis, the reach x the
    // length of that column of the inverse); only triangles whose box meets it are tried
    internal static float Blocked(BakeData b, Vector3 org, float clear, uint exclFirst, uint exclCount)
    {
        var hit = new bool[ClosedDirs.Length];
        var dirs = new Vector3[ClosedDirs.Length];
        for (var ii = 0; ii < b.Instances.Count; ii++)
        {
            var inst = b.Instances[ii];
            var c = new Vector3(inst.Sphere.X, inst.Sphere.Y, inst.Sphere.Z);
            if (Vector3.DistanceSquared(c, org) > Sq(inst.Sphere.W + ClosedReach)) continue;
            var skip = false;
            for (var x = 0u; x < exclCount; x++) if (b.Excl[(int)(exclFirst + x)] == (uint)ii) { skip = true; break; }
            if (skip || !Matrix4x4.Invert(inst.M, out var inv)) continue;
            var o = Vector3.Transform(org, inv);
            for (var di = 0; di < dirs.Length; di++) dirs[di] = Vector3.TransformNormal(ClosedDirs[di], inv);
            var ext = ClosedReach * new Vector3(
                MathF.Sqrt(inv.M11 * inv.M11 + inv.M21 * inv.M21 + inv.M31 * inv.M31),
                MathF.Sqrt(inv.M12 * inv.M12 + inv.M22 * inv.M22 + inv.M32 * inv.M32),
                MathF.Sqrt(inv.M13 * inv.M13 + inv.M23 * inv.M23 + inv.M33 * inv.M33));
            var lo = o - ext; var hi = o + ext;
            for (var mi = 0u; mi < inst.MeshCount; mi++)
            {
                var mk = (int)(inst.FirstMesh + mi);
                if (b.IsCut(mk)) continue;   // (1.11.0) a cut-out lets light through: a light in a bush or behind a lattice isn't closed in
                var p = b.VertexChunks[mk]; var idx = b.IndexChunks[mk];
                for (var t = 0; t + 2 < idx.Length; t += 3)
                {
                    uint ia = idx[t], ib = idx[t + 1], ic = idx[t + 2];
                    var a = new Vector3(p[ia * 3], p[ia * 3 + 1], p[ia * 3 + 2]);
                    var bb = new Vector3(p[ib * 3], p[ib * 3 + 1], p[ib * 3 + 2]);
                    var cc = new Vector3(p[ic * 3], p[ic * 3 + 1], p[ic * 3 + 2]);
                    var tmin3 = Vector3.Min(a, Vector3.Min(bb, cc)); var tmax3 = Vector3.Max(a, Vector3.Max(bb, cc));
                    if (tmax3.X < lo.X || tmax3.Y < lo.Y || tmax3.Z < lo.Z || tmin3.X > hi.X || tmin3.Y > hi.Y || tmin3.Z > hi.Z) continue;
                    var e1 = bb - a; var e2 = cc - a; var s0 = o - a;
                    for (var di = 0; di < dirs.Length; di++)
                        if (!hit[di] && RayTri(s0, dirs[di], e1, e2, clear, ClosedReach)) hit[di] = true;
                }
            }
        }
        var n = 0; foreach (var h in hit) if (h) n++;
        return n / (float)hit.Length;
    }

    // Moller-Trumbore: s = the ray's start minus the triangle's first corner, e1 e2 its edges; a hit with tmin < t < tmax
    private static bool RayTri(Vector3 s, Vector3 d, Vector3 e1, Vector3 e2, float tmin, float tmax)
    {
        var q = Vector3.Cross(d, e2);
        var det = Vector3.Dot(e1, q);
        if (MathF.Abs(det) < 1e-12f) return false;
        var inv = 1f / det;
        var u = Vector3.Dot(s, q) * inv;
        if (u < 0f || u > 1f) return false;
        var r = Vector3.Cross(s, e1);
        var v = Vector3.Dot(d, r) * inv;
        if (v < 0f || u + v > 1f) return false;
        var t = Vector3.Dot(e2, r) * inv;
        return t > tmin && t < tmax;
    }

    // file layout (little-endian): "LWBAKE01", u32 version, territory, seq, flags; u32 meshes, instances, lamps, exclusions,
    // vertices, indices; (version 2: u32 masks, mask size, cut-out vertices); (version 3: u32 glow lamps, 0); meshes (u32 first
    // vertex, vertex count, first index, index count; version 2: u32 mask (NoMask: whole), float threshold, u32 address modes;
    // version 3: float albedo rgb, u32 flags (bit 0 it glows)); instances (u32 first mesh, mesh count, float 12 world rows
    // (row-major 3x4: world = M x [x y z 1]), float sphere xyz r); lamps (float position xyz, range, u32 kind (version 3: 5 a lamp
    // of the lamps' own light, no placed light), origins, float origin 0 xyz, origin 1 xyz, clearance, u32 exclusions first/count
    // for origin 0 and 1, key hash, shape); exclusions (u32 instance); vertices (float xyz, model space: the whole meshes'); (version
    // 2: cut-out vertices, float xyz uv); indices (u32, within the mesh); (version 2: masks, mask size squared bytes each, rows from
    // the top); (version 3: glow lamps, u32 lamp index, float power rgb, facing xyz, area, radius, u32 0 0 0: 48 bytes each)
    public const uint FileMagicLo = 0x4142574C, FileMagicHi = 0x3130454B;   // "LWBAKE01"

    internal static string Write(string path, BakeData b, uint territory, uint seq, uint version = 2u)
    {
        try
        {
            if (version < 1u || version > 3u) return "unknown file version " + version;
            if (version == 1u && (b.Masks.Count > 0 || b.CutVertexCount > 0)) return "cut-outs in a version 1 file";
            var glows = 0u;
            foreach (var l in b.Lamps)
                if (l.Kind == Kind.Glow) { if (version < 3u || l.Glow == null) return "a lamp of the lamps' own light without its glow, or in a version " + version + " file"; glows++; }
            for (var k = 0; k < b.Meshes.Count; k++)
                if (b.IsCut(k) && (b.MeshCut[k].Mask >= (uint)b.Masks.Count || k >= b.UvChunks.Count || b.UvChunks[k] is not { } uvk || uvk.Length != b.Meshes[k].VertexCount * 2))
                    return "a cut-out mesh without its mask or UVs";
            foreach (var m in b.Masks) if (m.A.Length != MaskSize * MaskSize) return "a mask of the wrong size";
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var tmp = path + ".tmp";
            using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
            using (var w = new BinaryWriter(fs, Encoding.UTF8, false))
            {
                w.Write(FileMagicLo); w.Write(FileMagicHi);
                w.Write(version); w.Write(territory); w.Write(seq); w.Write(0u);
                w.Write((uint)b.Meshes.Count); w.Write((uint)b.Instances.Count); w.Write((uint)b.Lamps.Count); w.Write((uint)b.Excl.Count);
                w.Write(b.VertexCount); w.Write(b.IndexCount);
                if (version >= 2u) { w.Write((uint)b.Masks.Count); w.Write(b.Masks.Count > 0 ? (uint)MaskSize : 0u); w.Write(b.CutVertexCount); }
                if (version >= 3u) { w.Write(glows); w.Write(0u); }
                for (var k = 0; k < b.Meshes.Count; k++)
                {
                    var m = b.Meshes[k];
                    w.Write(m.FirstVertex); w.Write(m.VertexCount); w.Write(m.FirstIndex); w.Write(m.IndexCount);
                    if (version < 2u) continue;
                    var c = k < b.MeshCut.Count ? b.MeshCut[k] : (NoMask, 0f, 0u);
                    w.Write(c.Item1); w.Write(c.Item1 == NoMask ? 0f : c.Item2); w.Write(c.Item1 == NoMask ? 0u : c.Item3 & 15u);
                    if (version < 3u) continue;
                    var look = k < b.MeshLook.Count ? b.MeshLook[k] : (new Vector3(GlowAlbedoDefault), false);
                    var al = Vector3.Clamp(look.Item1, Vector3.Zero, Vector3.One);
                    if (!float.IsFinite(al.X + al.Y + al.Z)) al = new Vector3(GlowAlbedoDefault);
                    w.Write(al.X); w.Write(al.Y); w.Write(al.Z); w.Write(look.Item2 ? 1u : 0u);
                }
                foreach (var i in b.Instances)
                {
                    w.Write(i.FirstMesh); w.Write(i.MeshCount);
                    var M = i.M;   // row vectors (v x M): the rows for column vectors are its columns
                    w.Write(M.M11); w.Write(M.M21); w.Write(M.M31); w.Write(M.M41);
                    w.Write(M.M12); w.Write(M.M22); w.Write(M.M32); w.Write(M.M42);
                    w.Write(M.M13); w.Write(M.M23); w.Write(M.M33); w.Write(M.M43);
                    w.Write(i.Sphere.X); w.Write(i.Sphere.Y); w.Write(i.Sphere.Z); w.Write(i.Sphere.W);
                }
                for (var k = 0; k < b.Lamps.Count; k++)
                {
                    var l = b.Lamps[k]; var e = b.LampExcl[k];
                    w.Write(l.Pos.X); w.Write(l.Pos.Y); w.Write(l.Pos.Z); w.Write(l.Range);
                    w.Write((uint)l.Kind); w.Write((uint)l.Origins);
                    w.Write(l.O0.X); w.Write(l.O0.Y); w.Write(l.O0.Z);
                    w.Write(l.O1.X); w.Write(l.O1.Y); w.Write(l.O1.Z);
                    w.Write(l.Clear);
                    w.Write(e.F0); w.Write(e.C0); w.Write(e.F1); w.Write(e.C1);
                    w.Write(KeyHash(l.Key)); w.Write((uint)l.Shape);
                }
                foreach (var x in b.Excl) w.Write(x);
                for (var k = 0; k < b.VertexChunks.Count; k++)
                    if (!b.IsCut(k)) foreach (var f in b.VertexChunks[k]) w.Write(f);
                if (version >= 2u)
                    for (var k = 0; k < b.VertexChunks.Count; k++)
                    {
                        if (!b.IsCut(k)) continue;
                        var p = b.VertexChunks[k]; var uv = b.UvChunks[k]!;
                        for (var v = 0; v < uv.Length / 2; v++)
                        {
                            w.Write(p[v * 3]); w.Write(p[v * 3 + 1]); w.Write(p[v * 3 + 2]);
                            w.Write(uv[v * 2]); w.Write(uv[v * 2 + 1]);
                        }
                    }
                foreach (var chunk in b.IndexChunks) foreach (var i in chunk) w.Write(i);
                if (version >= 2u) foreach (var m in b.Masks) w.Write(m.A);
                if (version >= 3u)
                    for (var k = 0; k < b.Lamps.Count; k++)
                    {
                        var g = b.Lamps[k].Glow;
                        if (b.Lamps[k].Kind != Kind.Glow || g == null) continue;
                        w.Write((uint)k);
                        w.Write(g.Power.X); w.Write(g.Power.Y); w.Write(g.Power.Z);
                        w.Write(g.Dir.X); w.Write(g.Dir.Y); w.Write(g.Dir.Z);
                        w.Write(g.Area); w.Write(g.Radius);
                        w.Write(0u); w.Write(0u); w.Write(0u);
                    }
            }
            File.Move(tmp, path, true);
            return "";
        }
        catch (Exception ex) { return ex.Message; }
    }

    public static uint KeyHash(string key)
    {
        var h = 2166136261u;
        foreach (var ch in key) { h ^= ch; h *= 16777619u; }
        return h;
    }

    private static string GameDir()
    {
        using var p = Process.GetCurrentProcess();
        var exe = p.MainModule?.FileName ?? "";
        return Path.GetDirectoryName(exe) ?? ".";
    }

    /// <summary>A light left to the game in the last file because it's closed in (any thread).</summary>
    public bool IsClosedIn(string key) => closedKeys.ContainsKey(key);

    /// <summary>For the overlay and the override (the window's thread).</summary>
    public void CopyOverlay(List<(Vector3 Pos, Kind Kind, bool Baked, int Override, Vector3 O0, Vector3 O1, int Origins, string Key)> dst)
    {
        dst.Clear();
        lock (overlayLock) dst.AddRange(overlay);
    }

    public static string KindName(Kind k) => k switch
    {
        Kind.AtLamp => "at a lamp",
        Kind.BesideLamp => "beside a lamp",
        Kind.Between => "between two lamps",
        Kind.NoLamp => "no lamp",
        Kind.Glow => "a lamp's own glow",
        _ => "waiting for its shapes",
    };
}
