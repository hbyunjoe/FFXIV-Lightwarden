using System;
using System.IO.MemoryMappedFiles;
using System.Threading;
using System.Numerics;

namespace Lightwarden;

// (plugin 0.90, add-on 0.95) the froxel fog's settings and status in their own shared memory, Local\Lightwarden.Atmos.v1 (must
// match the add-on's fog.hpp): the main block (SharedBridge) is full. 0-255 the fog's (below), 512-767 the camera's, 768-1023 the
// stacked DoF's, 1024-1151 the leaves', 1152-1407 the surfaces', 1408-1535 the lamps' characters', 1536-2047 the baked lamp shadows', (plugin 1.12) 2048-2559 the lamps' own light (each described further down),
// (0.99.8, effects DoF) 256-271 the effects' own depth for Lightwarden DoF's (below); (add-on 1.0) 272-279 characters' gear in the
// reflections' status (GearReflStatus, GearReflCounts: written by the add-on); (plugin 1.2, add-on 1.2) 280-295 gear polish and shine
// (PublishGear, below), (plugin 1.3, add-on 1.3) 296-299 hair polish, (plugin 1.5, add-on 1.5) 300-303 bare metal's amount (flags bit 5;
// bit 4 older metal's sun highlight; (plugin 1.6, add-on 1.6) bit 6 its sharp reflections; (plugin 1.18, add-on 1.18) bits 7 and 8 its lamp and camera
// light highlights); (plugin 1.15, add-on 1.15) 304-351 the game's camera light on
// characters (PublishCameraLight, below); (plugin 1.17, add-on 1.17) 2560-2623 video memory (TryReadVram, below); (plugin 1.18, add-on 1.18)
// 2624-2687 hair in the sun as a volume (PublishHairSun, below), 2752-2879 the fog's fixes and smoke lit by the fog (PublishFog, below);
// (plugin 1.20, add-on 1.20) 352-479 the GI replacing the fill light and bouncing this frame's light (PublishGiFill, below);
// (1.21 water) 2880-3135 the water's own shaders (PublishWaterOwn, TryReadWaterOwn, below);
// (plugin 1.21 mirror, add-on 1.21) 3136-3391 the planar mirror's cull and remembered world (PublishMirror, below);
// (plugin 1.48, add-on 1.48) 3568-3759 the GI's world cache (PublishWorldGi, TryReadWorldGi, below; the add-on's wcache.hpp);
// (1.21.2 gpu) 3456-3519 the performance round's options on the graphics card's side (PublishPerfGpu, TryReadPerfGpu, below; the add-on's
// perf_gpu.hpp);
// 480-511, 2688-2751 and 3520-4095 free (1536-2047: the baked lamp shadows, plugin 1.8; 2048-2559: the lamps' own light, plugin 1.12):
//   0 magic 'LWAT', 4 version, 8 sequence (odd while written), 16 the plugin's tick (Environment.TickCount64; 0 when it goes),
//   24 flags (bit 0 on, 1 compare, 2 free since 1.22 ((1.22 prune) was keep the game's volume passes, parked), 3 (0.92) lamps in the fog,
//   4 their scenery shadows, (0.95) 5 glows,
//   (0.98, add-on 0.99.8, fog transparents) 6 hair edges, feathers, sheer cloth and the cloud sea in our fog, (0.99.5, add-on 0.99.9.6)
//   7 the effects that fog themselves (smoke, mist, spray) in our fog, bits 8-10 debug view, (0.99.6, add-on 0.99.9.7) 11 those
//   effects lit by the fog's light (176 its lamps' and glows' light x, 180 how far shade dims them x the shadow at 32)),
//   28 quality, 32 shadow, 36 haze (per km), 40 haze brightness, 44 haze g, 48 haze ambient share, 52 reach (m),
//   56 history weight, (plugin 0.92, add-on 0.97) 60 the lamps' brightness, 64 their g, 68 their share of the fog near the camera;
//   (plugin 0.94, add-on 0.99: stages 3 and 4) 72 the game's fog's density x, 76 the ground mist (per km), 80 its level (world
//   height, m), 84 its height (m), 88 the noise's amount (0-1), 92 its size (m), 96 the drift's speed x, 100 104 your own wind (world
//   x z, m/s), 108 the game's own sun shafts x (0-1), 112 flags3 (bit 0 stage 3 on, bits 1-2 the wind: 0 none, 1 your own, 2 the
//   game's; bit 3: these are written; (0.97.1) bit 4: 120 is written), (0.95) 116 the glows' brightness, (0.97.1, add-on 0.99.7)
//   120 where your feet are (world height, m: the mist's depth is measured from the lower of this and its level); the debug view 4
//   (0.94): the haze's and mist's opacity;
//   written by the add-on: 128 its minor version, 132 fog status, 136 the volume's size, 140 frames drawn with the fog, 144 the
//   lamps' status (0.97), 148 frames drawn with the lamps' light, (0.99) 152 stages 3 and 4's status (add-on 0.99.8: bits 16-31 the
//   transparents', see FogStatus3), 156 frames the game's sun shafts were turned down, (add-on 0.99.9.6) 168 the effects in our fog's
//   status (see FxFogStatus), 172 their counts (bits 0-11 the effects drawn in ours last frame, 12-19 their runs, 20-31 the add-on's CPU
//   time for them, microseconds); (plugin 0.99.6, add-on 0.99.9.7) 176 the effects' lamps' and glows' light x (0-4), 180 how far shade
//   dims them (0-1, x the shadow at 32); (1.1) flags bit 12 rain and snow lit by the fog's light, 184 the lamps' and glows' light on
//   them x (0-4), 188 how far shade dims their direct light (0-1, x the sun's share); written by the add-on: 192 their status (see
//   PrecipStatus), 196 their counts (bits 0-15 the draws drawn with Lightwarden's shaders last frame, 16-31 their CPU time, microseconds).
// (plugin 1.18, add-on 1.18) the fog's fixes and smoke lit by the fog, bytes 2752-2879 (must match the add-on's fog.hpp Fixes): the plugin
//   writes 2752-2847 in PublishFog under the fog's own sequence (byte 8; the add-on copies them in the same read as 0-255): 2752 flags2 (bit 0
//   these are written: an add-on that finds it 0, from an older plugin, keeps the fixes on at their defaults; 1 the history clamp, 2 smooth
//   lookups, 3 the lamp bake shadows the fog's lamps, 4 smoke and steam that don't fog themselves lit by the fog's light, 5 its test view, 6 the
//   GPU's camera-jump test), 2756 the clamp's width (spreads, 0.5-4), 2760 samples where a froxel has no history (1-8), 2764 the camera jump
//   that drops the history (m in one frame, 1-50), 2768 ... (degrees in one frame, 5-180), 2772 the unfogged smoke's lamps' light x (0-4),
//   2776 its shade (0-1), 2780 its own light now (0-1; the "own glow at night" eased by the night), 2784 8 shader CRCs never lit, 2816 8 lit
//   without the soft-particle rule (0: none); written by the add-on (plain words): 2848 status (see FogFixStatus), 2852 FogFixStatus2, 2856
//   the unfogged smoke's counts (bits 0-11 its draws lit last frame, 12-19 its groups, 20-31 the add-on's CPU time, microseconds), 2860-2875
//   the shaders lit last frame (the four drawn most), 2876-2879 reserved.
// (plugin 1.56 X, add-on 1.56) what the game draws after the fog pass, in ours: the plugin writes 200-223 in PublishFog under the fog's sequence
//   (200 bit 0 written, 1 glows fade in the fog, 2 dust takes the fog; 204 the glows' strength 0-1; 208-223 shaders never faded), 224-227
//   reserved; written by the add-on (plain words): 228 status (FogAfterStatus), 232 the glows' counts, 236 the dust's, 240-255 the glows'
//   shaders faded last frame.
// (plugin 1.57 R, add-on 1.57) the fog's 1.57 options: the plugin writes 224 (bit 0 written, 1 skip the effects' fix-ups in thin fog, 2 rolling
//   mist, 3 mist gathers in low ground and over water) and 480-511 (Fog157: the threshold, rolling's strength, size and speed, the low
//   ground's and the water's amounts, how far a hollow fills, the surroundings' reach) in PublishFog under the fog's sequence; the add-on
//   writes 2600-2623 (plain words: status, frames skipped, our fog's opacity at 150 m, the ground map's cells, the water's height, the
//   march's work per step).
// The add-on opens it once the plugin has made it, and turns the fog off when the tick is 0 or more than 10 s old.
// (plugin 0.91, add-on 0.96) the camera's region, bytes 512-767 (must match the add-on's camera.hpp), with a sequence of its own:
//   512 sequence, 516 version 1, 520 the plugin's tick (0 when it goes), 528 mode (0 off, 1 Auto, 2 Cinema, 3 Manual), 532 flags
//   (bit 0 exposure held at the base, 1 settle at cuts, 2 long exposure, 3 the camera moved, 4 no depth of field, 5 the camera's
//   f-number over the director's, 6 ISO noise), 536 the base's epoch, 540 EV, 544 the metering's speed (s), 548 centre weighting,
//   552 f-number, 556 shutter angle, 560 exposure time (s), 564 ISO, 568 the noise's strength;
//   written by the add-on (its own sequence at 640): 644 status, 648 readings, 652 the metered key, 656 the base key, 660 the
//   base's epoch, 664 Lightwarden Light's exposure, 668 the last measured key, 672 the mode the tonemap ran in, 676 the bases the
//   tonemap has taken since its state began.
// (plugin 0.93, add-on 0.98) the stacked depth of field's region, bytes 768-1023 (must match the add-on's stack.hpp), its own
// sequences: 768 sequence, 772 version 1, 776 the plugin's tick (0 when it goes), 784 state (0 off, 1 the frames adding up, 2 the
// result held), 788 the stack's number, 792 its focus (m), 796 the share of Lightwarden DoF's own blur each frame keeps, 800 the
// frames it takes, 804 flags (bit 0: Lightwarden DoF's focus and lens wanted);
//   written by the add-on (its own sequence at 896): 900 status (bit 0 the DoF's focus texture found, 1 read this last second,
//   2 Lightwarden_DoF.fx reads lightwarden_stack, 3 its lens settings read, 4 its focus texture not 2 x 1 RGBA32F, 5 the copy
//   failed, 6 its technique on, 7 the stack's uniform reached the game window's runtime), 904 readings, 908 the DoF's focus (m),
//   912 its f-number, 916 its blur radius at infinity (px), 920 the width that's in (px), 924 blades, 928 their rotation, 932 their
//   rounding, 936 soap bubble, 940 onion rings, 944 anamorphic squeeze, 948 frames the DoF was told to add (this stack), 952 the
//   state it was last given.
// (plugin 0.94, add-on 0.99) leaves lit through from behind: bytes 1024-1151 (must match the add-on's foliage.hpp), its own
// sequences: 1024 sequence, 1028 version 1, 1032 the plugin's tick (0 when it goes), 1040 flags (bit 0 on, 1 tree and bush
//   leaves, 2 grass, 3 test view), 1044 strength, 1048 reach (m), 1052 the forward lobe's g;
//   written by the add-on (its own sequence at 1088): 1092 status (bit 0 shader ready, 1 compile failed, 2 resources failed, 3 the
//   game's material table read, 4 it couldn't be), 1096 frames drawn (a running count), 1100 why not (0 drawn or off, 1 no sun
//   cascades, 2 constant buffers with offsets, 3 depth/stencil state, 4 not the light buffers, 5 shader or resources, 6 no sun pass
//   lately, 7 the game's sun pass skipped by something else), 1104-1116 the game's table for the leaves' id (lighting type,
//   subsurface profile, subsurface width, backscatter power), 1120-1132 the same for the grass's, 1136 scenery types with a
//   backscatter of their own.
// (plugin 0.94, add-on 0.99) surfaces and the lens's weather, bytes 1152-1407 (must match the add-on's surfaces.hpp), its own
// sequences: 1152 sequence, 1156 version 1, 1160 the plugin's tick (0 when it goes), 1168 flags (bit 0 specular anti-aliasing, 1 on
//   characters too), 1172 its strength, 1176 the most GGX alpha^2 it adds, 1180 rain reaching the lens (0..1), 1184 the camera's view
//   up component, 1188 its speed (m/s), 1192 snow settling on surfaces (0..1, 0 off; flags bit 2 its test view), 1196 its albedo;
//   written by the add-on (its own sequence at 1280): 1284 status (bit 0 the specular anti-aliasing ran last frame, 1
//   lightwarden_rain went to an effect runtime, 2 the snow ran last frame).
// (plugin 0.96, add-on 0.99.4) characters in lamp shadows (their own caster offset in the lamps' character maps), bytes 1408-1535
// (must match the add-on's lamp_shadows.hpp), its own sequences: 1408 sequence, 1412 version 1, 1416 the plugin's tick (0 when it
//   goes), 1424 flags (bit 0 on), 1428 the characters' caster offset (x the game's), 1432 the low-poly lift (m);
//   written by the add-on (its own sequence at 1472): 1476 status (bit 0 asked for, 1 in use last frame, 2 not: the lamps' lookups
//   aren't soft, 3 not: the compare view, 4 not: Lightwarden doesn't draw the lamps, 5 held back: a draw the game made itself read a
//   lamp's character map lately), 1480 the lamps' character maps drawn with it last frame, 1484 lamp draws that read them, 1488
//   maps kept with the world's offset (a lamp using them was left to the game), 1492 draws the game made itself last frame that read
//   a lamp's character map.
// (0.99.8, effects DoF) (plugin 0.98) effects keep their own depth in Lightwarden DoF, bytes 256-271 (must match the add-on's fx_dof.hpp), with
// a sequence of its own (the plugin being there: the fog block's tick at 16, written every frame):
//   256 sequence (odd while the plugin writes), 260 flags (bit 0 effects keep their own depth);
//   written by the add-on (one word each, no sequence): 264 status (bit 0 an add-on that knows this region (0.99.8+) wrote it, 1 asked
//   for, 2 an effect reads the layer (Lightwarden_DoF.fx 3.2's lightwarden_fx_depth), 3 the effect pass watched last frame, 4 the
//   layer held last frame's effects, 5 it was handed to ReShade's game window, 6 its resources couldn't be made, 7 no effect pass
//   seen last frame; bits 8-15 why effects were left as they are last frame: 8 another thread's context, 9 the game's own second
//   target, 10 another target or depth, 11 a multisampled scene, 12 a constant buffer bound with an offset, 13 reading the scene
//   (distortion), 14 output-merger UAVs, 15 a blend state couldn't be made; 16 Lightwarden DoF blurring (its technique on, and
//   Lightwarden's camera not asking for no depth of field: the effect pass is watched only then)), 268 counts (bits 0-11 effect draws
//   given their own depth last frame, 12-19 left as they are (both saturating), 20-31 the add-on's CPU time for them last frame,
//   microseconds).
internal sealed unsafe class AtmosBridge : IDisposable
{
    public const string MappingName = @"Local\Lightwarden.Atmos.v1";
    private const uint Magic = 0x5441574C; // 'LWAT'
    private const uint Version = 1;
    private const int Size = 4096;

    private MemoryMappedFile? file;
    private MemoryMappedViewAccessor? view;
    private byte* ptr;
    private bool failed;

    private bool Ensure()
    {
        if (ptr != null) return true;
        if (failed) return false;
        try
        {
            file = MemoryMappedFile.CreateOrOpen(MappingName, Size, MemoryMappedFileAccess.ReadWrite);
            view = file.CreateViewAccessor(0, Size, MemoryMappedFileAccess.ReadWrite);
            byte* p = null;
            view.SafeMemoryMappedViewHandle.AcquirePointer(ref p);
            ptr = p;
            *(uint*)(ptr + AtmosLayout.Fog.Magic) = Magic;
            *(uint*)(ptr + AtmosLayout.Fog.Version) = Version;
            return true;
        }
        catch
        {
            failed = true;
            return false;
        }
    }

    // (plugin 0.94, add-on 0.99) stages 3 and 4 of the fog, worked out for this frame (Plugin.FogWeatherNow): bytes 72-127
    public struct FogExtra
    {
        public bool Stage3;          // the weather's fog, the ground mist, the drift
        public float DensMul;        // the game's fog's density x this
        public float Mist;           // the ground mist (per km)
        public float MistLevel;      // its level (world height, m)
        public float MistHeight;     // how fast it thins above it (m)
        public float HazeSun;        // (1.195, add-on 1.186) the sun's colour in sun-lit haze and mist: how much (0-1; 0 off)
        public bool HazeSunCompare;  // ... its compare (the left half as before)
        public float MistGround;     // (plugin 0.97.1, add-on 0.99.7) where your feet are (world height, m): the mist reaches two of
                                     // its heights below the lower of this and its level; NaN: not known (the level alone)
        public float Noise;          // how much the haze and mist break up (0-1)
        public float NoiseSize;      // m
        public float Drift;          // the drift's speed x this
        public int Wind;             // 0 none, 1 your own, 2 the game's
        public float WindX, WindZ;   // your own wind (world, m/s)
        public float GameShafts;     // (stage 4) the game's own sun shafts x this while ours draw (1: as they are)
        public bool Glows;           // (plugin 0.95, add-on 0.99.3) fires, spells and glowing surfaces light the fog (with the lamps)
        // (1.114.1, add-on 1.113.1: sent only to it, 2752 bits 7 and 12-28) the shafts' strength 0-2, the shade view, the spells' own light
        // in the mist (emitters) and their pushes on the mist's fluid
        public bool ShaftsStrength2; // the strength's bits read 0-2 (x 15.5) (2752 bit 7)
        public bool ShadeView;       // the debug view shows the shade itself (bit 12)
        public bool SpellLight, SpellLightCompare, SpellLightView;   // spells light the mist (13), compare (14), only their light (15)
        public float SpellLightStrength;                            // ... x this (0-3.875; bits 16-20 x 8)
        public bool SpellPush, SpellPushHeat, SpellPushView;        // the mist reacts to spells (21), their heat thins it (27), shown (28)
        public float SpellPushStrength;                             // ... x this (0-3.875; bits 22-26 x 8; (1.114.5) 0-40 with SpellPushLog)
        public bool SpellPushLog;    // (1.114.5, add-on 1.113.5: its fluid status bit 9) bits 22-26 on a log scale to x40 (bit 31)
        public bool SpellTest;       // (1.114.3, add-on 1.113.3) the test light 3 m ahead (bit 29)
        public bool SpellLightScale2;   // ... SpellLightStrength's bits x 2 (0-15.5; bit 30)
        public float GlowBright;     // ... their light in the fog x this (0-8)
        public bool Transparents;    // (plugin 0.98, add-on 0.99.8, fog transparents) hair edges, feathers, sheer cloth and the cloud sea,
                                     // drawn after the fog with the game's own, get ours (flags bit 6)
        public bool Effects;         // (plugin 0.99.5, add-on 0.99.9.6) the effects that fog themselves (smoke, mist, a waterfall's spray)
                                     // get ours (flags bit 7)
        public bool EffectsLit;      // (plugin 0.99.6, add-on 0.99.9.7) ... lit by the fog's light (flags bit 11, with bit 7)
        public float EffectsLamps;   // ... the lamps' and glows' light on them x this (0-4; 1: as the fog takes it)
        public float EffectsShade;   // ... how far shade dims them, x the fog's own shadow (0-1; 1: as the fog's colour)
        public bool PrecipLit;       // (1.1) rain and snow lit by the fog's light (flags bit 12)
        public float PrecipLamps;    // ... the lamps' and glows' light on them x this (0-4; 1: as the fog takes it)
        public float PrecipShade;    // ... how far shade dims their direct light (0-1)
        public uint SnowWord;        // (1.145, add-on 1.140) the game's snowflakes: bit 0 on, bits 8-15 size x 100, 16-23 amount x 50
        // (1.18, add-on 1.18) the fog's fixes and smoke lit by the fog: bytes 2752-2847
        public bool HistoryClamp;    // the fog's history kept to this frame's neighbourhood (2752 bit 1)
        public float ClampWidth;     // ... how far it may stray (spreads, 0.5-4)
        public int MissSamples;      // samples a froxel takes where it has no history (1-8)
        public bool JumpTest;        // the GPU's camera-jump test drops the history too (bit 6)
        public float JumpMetres;     // ... metres in one frame
        public float JumpDegrees;    // ... degrees in one frame
        public bool Smooth;          // smooth lookups (bit 2)
        public bool LampBake;        // the lamp bake shadows the fog's lamps (bit 3)
        public bool SmokeLit;        // smoke and steam that don't fog themselves lit by the fog's light (bit 4)
        public bool SmokeView;       // ... its test view (bit 5)
        public float SmokeLamps;     // ... the lamps' and glows' light on them x this (0-4)
        public float SmokeShade;     // ... how far shade dims them (0-1)
        public float SmokeOwn;       // ... their own light now (0-1; 1: the game's)
        public uint[]? SmokeDeny;    // ... shaders never lit (up to 8)
        public uint[]? SmokeAllow;   // ... shaders lit without the soft-particle rule (up to 8)
        // (1.56 X) what the game draws after the fog pass, in ours: bytes 200-223 (an older add-on ignores them)
        public bool GlowFade;        // glowing (additive) effects fade in the fog (200 bit 1)
        public float GlowStrength;   // ... how much (0-1; 1 our fog's own transmittance)
        public uint[]? GlowDeny;     // ... shaders never faded (up to 4)
        public bool DustFog;         // dust and other effects that don't fog themselves take the fog (200 bit 2)
        public bool SmokeSelf;       // (1.168, add-on 1.158) the smoke shades itself (200 bit 3; with the effects lit by the fog's light)
        public float SmokeSelfStrength;   // ... its strength (0-1, 200 bits 8-15)
        // (1.57 R) 224 and 480-511 (an older add-on ignores them)
        public bool ThinSkip;        // skip the glows' and dust's extra draws in thin fog (224 bit 1)
        public float ThinBelow;      // ... while our fog's opacity at 150 m is under this (0.005-0.2)
        public bool Rolling;         // rolling mist (224 bit 2)
        public float RollStrength, RollSize, RollSpeed;   // ... 0-1, m, x the wind
        public bool Pools;           // mist gathers in low ground and over water (224 bit 3)
        public float PoolStrength, PoolFill, PoolWater, PoolReach;   // ... x the mist (0-3), x the hollow's depth (0-1.5), x the mist (0-3), m
    }

    // (MD) how far along the camera's view the player is (m; 0: not known): a plain word after the add-on's fixes status (2876)
    public void PublishMistPlayer(float d) => Volatile.Write(ref *(float*)(ptr + AtmosLayout.FogFixes.PlayerDist), float.IsFinite(d) ? Math.Clamp(d, 0f, 100f) : 0f);


    // (1.114.1) 2752 bits 7 and 12-28 (the plugin sets them only for an add-on of 1.113.1: its fix status bit 12): 7 the shafts' strength 0-2,
    // 12 the shade view, 13 spells light the mist, 14 its compare, 15 only their light, 16-20 its strength x 8, 21 the mist reacts to
    // spells, 22-26 its strength x 8, 27 their heat thins the mist, 28 shown in the fluid's view
    private static uint SpellBits(in FogExtra x)
    {
        static uint Q(float v) => (uint)Math.Clamp((int)MathF.Round((float.IsFinite(v) ? v : 0f) * 8f), 0, 31);
        static uint Q2(float v) => (uint)Math.Clamp((int)MathF.Round((float.IsFinite(v) ? v : 0f) * 2f), 0, 31);   // (1.114.3)
        return (x.ShaftsStrength2 ? 1u << 7 : 0u) | (x.ShadeView ? 1u << 12 : 0u)
            | (x.SpellLight ? (1u << 13) | (x.SpellLightCompare ? 1u << 14 : 0u) | (x.SpellLightView ? 1u << 15 : 0u)
                | ((x.SpellLightScale2 ? Q2(x.SpellLightStrength) : Q(Math.Min(x.SpellLightStrength, 3.875f))) << 16)
                | (x.SpellTest ? 1u << 29 : 0u) | (x.SpellLightScale2 ? 1u << 30 : 0u) : 0u)
            | (x.SpellLight && x.SpellPush ? (1u << 21) | ((x.SpellPushLog ? PushLogCode(x.SpellPushStrength) : Q(Math.Min(x.SpellPushStrength, 3.875f))) << 22)
                | (x.SpellPushLog ? 1u << 31 : 0u) | (x.SpellPushHeat ? 1u << 27 : 0u) | (x.SpellPushView ? 1u << 28 : 0u) : 0u);
    }

    // (1.114.5) the spells' push strength in 5 bits on a log scale (2752 bit 31; the add-on 1.113.5's fog.hpp spl_strength_log): 0 none,
    // k 40^((k - 9) / 22): x1 at 9, x40 at 31, about 18 % a step (under 0.13: 0)
    public static uint PushLogCode(float s)
    {
        if (!float.IsFinite(s) || s < 0.13f) return 0u;
        return (uint)Math.Clamp((int)MathF.Round(9f + 22f * MathF.Log(Math.Min(s, 40f)) / MathF.Log(40f)), 1, 31);
    }
    public static float PushLogValue(uint k) => k == 0u ? 0f : Math.Clamp(MathF.Pow(40f, ((float)Math.Min(k, 31u) - 9f) / 22f), 0f, 40f);

    public void PublishFog(bool on, bool compare, int debug, int quality, float shadow, float haze, float hazeBright,   // ((1.22 prune) keepGame: parked)
        float hazeG, float hazeAmbient, float reach, float history, bool lamps, bool lampShadows, float lampBright, float lampG, float lampNear,
        in FogExtra x)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.Fog.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);   // odd: being written
        Thread.MemoryBarrier();
        *(ulong*)(ptr + AtmosLayout.Fog.PluginTick) = (ulong)Environment.TickCount64;
        *(uint*)(ptr + AtmosLayout.Fog.FogFlags) = (on ? 1u : 0u) | (compare ? 2u : 0u) | (lamps ? 8u : 0u) | (lampShadows ? 16u : 0u)   // ((1.22 prune) bit 2 free)
            | (x.Glows ? 32u : 0u)                    // (plugin 0.95, add-on 0.99.3: glows in the fog; older add-ons ignore it)
            | (x.Transparents ? 64u : 0u)             // (plugin 0.98, add-on 0.99.8, fog transparents; older add-ons ignore it)
            | (x.Effects ? 128u : 0u)                 // (plugin 0.99.5, add-on 0.99.9.6, effects in our fog; older add-ons ignore it)
            | (x.EffectsLit ? 2048u : 0u)             // (plugin 0.99.6, add-on 0.99.9.7, the effects lit by the fog; older add-ons ignore it)
            | (x.PrecipLit ? 4096u : 0u)              // (1.1: rain and snow lit by the fog; older add-ons ignore it)
            | ((uint)Math.Clamp(debug, 0, 4) << 8);   // (0.94: 3 bits, 4 the haze's and mist's opacity)
        *(float*)(ptr + AtmosLayout.Fog.FogGlow) = Math.Clamp(x.GlowBright, 0f, 8f);
        *(float*)(ptr + AtmosLayout.Fog.FxLightLamps) = Math.Clamp(x.EffectsLamps, 0f, 4f);   // (plugin 0.99.6, add-on 0.99.9.7)
        *(float*)(ptr + AtmosLayout.Fog.FxLightShade) = Math.Clamp(x.EffectsShade, 0f, 1f);
        *(float*)(ptr + AtmosLayout.Fog.PrecipLamps) = Math.Clamp(x.PrecipLamps, 0f, 4f);   // (1.1)
        *(float*)(ptr + AtmosLayout.Fog.PrecipShade) = Math.Clamp(x.PrecipShade, 0f, 1f);
        *(uint*)(ptr + AtmosLayout.Fog.SnowWord) = x.SnowWord;   // (1.145; an older add-on ignores it)
        // (plugin 0.94, add-on 0.99) stages 3 and 4 (bit 3 of 112: these are written; an older add-on ignores them)
        *(float*)(ptr + AtmosLayout.Fog.FogDensMul) = x.DensMul;
        *(float*)(ptr + AtmosLayout.Fog.FogMist) = x.Mist;
        *(float*)(ptr + AtmosLayout.Fog.FogMistLevel) = x.MistLevel;
        *(float*)(ptr + AtmosLayout.Fog.FogMistHeight) = x.MistHeight;
        *(float*)(ptr + AtmosLayout.Fog.FogNoise) = x.Noise;
        *(float*)(ptr + AtmosLayout.Fog.FogNoiseSize) = x.NoiseSize;
        *(float*)(ptr + AtmosLayout.Fog.FogDrift) = x.Drift;
        *(float*)(ptr + AtmosLayout.Fog.FogWindX) = x.WindX;
        *(float*)(ptr + AtmosLayout.Fog.FogWindZ) = x.WindZ;
        *(float*)(ptr + AtmosLayout.Fog.FogGameShafts) = x.GameShafts;
        *(float*)(ptr + AtmosLayout.Fog.FogMistGround) = float.IsFinite(x.MistGround) ? x.MistGround : 0f;   // (0.97.1)
        // ((1.195) bit 5 the sun's colour in sun-lit haze and mist, how much x 100 in bits 8-15, bit 6 its compare)
        var hazeSun = float.IsFinite(x.HazeSun) ? (uint)Math.Clamp(MathF.Round(x.HazeSun * 100f), 0f, 100f) : 0u;
        *(uint*)(ptr + AtmosLayout.Fog.FogFlags3) = (x.Stage3 ? 1u : 0u) | ((uint)Math.Clamp(x.Wind, 0, 2) << 1) | 8u | (float.IsFinite(x.MistGround) ? 16u : 0u)
            | (hazeSun != 0u ? 32u | (hazeSun << 8) | (x.HazeSunCompare ? 64u : 0u) : 0u);
        *(uint*)(ptr + AtmosLayout.Fog.FogQuality) = (uint)Math.Clamp(quality, 0, 3);
        *(float*)(ptr + AtmosLayout.Fog.FogShadow) = shadow;
        *(float*)(ptr + AtmosLayout.Fog.FogHaze) = haze;
        *(float*)(ptr + AtmosLayout.Fog.FogHazeBright) = hazeBright;
        *(float*)(ptr + AtmosLayout.Fog.FogHazeG) = hazeG;
        *(float*)(ptr + AtmosLayout.Fog.FogHazeAmb) = hazeAmbient;
        *(float*)(ptr + AtmosLayout.Fog.FogReach) = reach;
        *(float*)(ptr + AtmosLayout.Fog.FogHistory) = history;
        *(float*)(ptr + AtmosLayout.Fog.FogLampBright) = lampBright;
        *(float*)(ptr + AtmosLayout.Fog.FogLampG) = lampG;
        *(float*)(ptr + AtmosLayout.Fog.FogLampNear) = lampNear;
        // (1.18, add-on 1.18) the fixes and the unfogged smoke, 2752-2847, under this sequence (bit 0: written; an older add-on ignores them)
        *(uint*)(ptr + AtmosLayout.FogFixes.Flags2) = 1u | (x.HistoryClamp ? 2u : 0u) | (x.Smooth ? 4u : 0u) | (x.LampBake ? 8u : 0u) | (x.SmokeLit ? 16u : 0u)
            | (x.SmokeView ? 32u : 0u) | (x.JumpTest ? 64u : 0u)
            | SpellBits(x);                    // (1.114.1, add-on 1.113.1) bits 7, 12-28
        *(float*)(ptr + AtmosLayout.FogFixes.ClampWidth) = Math.Clamp(x.ClampWidth, 0.5f, 4f);
        *(uint*)(ptr + AtmosLayout.FogFixes.MissSamples) = (uint)Math.Clamp(x.MissSamples, 1, 8);
        *(float*)(ptr + AtmosLayout.FogFixes.JumpM) = Math.Clamp(x.JumpMetres, 1f, 50f);
        *(float*)(ptr + AtmosLayout.FogFixes.JumpDeg) = Math.Clamp(x.JumpDegrees, 5f, 180f);
        *(float*)(ptr + AtmosLayout.FogFixes.SmokeLamps) = Math.Clamp(x.SmokeLamps, 0f, 4f);
        *(float*)(ptr + AtmosLayout.FogFixes.SmokeShade) = Math.Clamp(x.SmokeShade, 0f, 1f);
        *(float*)(ptr + AtmosLayout.FogFixes.SmokeOwn) = Math.Clamp(x.SmokeOwn, 0f, 1f);
        for (var i = 0; i < 8; ++i)
        {
            *(uint*)(ptr + AtmosLayout.FogFixes.SmokeDeny + 4 * i) = x.SmokeDeny != null && i < x.SmokeDeny.Length ? x.SmokeDeny[i] : 0u;
            *(uint*)(ptr + AtmosLayout.FogFixes.SmokeAllow + 4 * i) = x.SmokeAllow != null && i < x.SmokeAllow.Length ? x.SmokeAllow[i] : 0u;
        }
        // (1.56 X) glows fade in the fog, dust takes the fog: 200-223 under this sequence (bit 0: written)
        *(uint*)(ptr + AtmosLayout.Fog.FxfogFlags) = 1u | (x.GlowFade ? 2u : 0u) | (x.DustFog ? 4u : 0u)
            | (x.SmokeSelf ? 8u | ((uint)Math.Clamp((int)MathF.Round((float.IsFinite(x.SmokeSelfStrength) ? x.SmokeSelfStrength : 0f) * 255f), 1, 255) << 8) : 0u);   // (1.168)
        *(float*)(ptr + AtmosLayout.Fog.GlowStrength) = float.IsFinite(x.GlowStrength) ? Math.Clamp(x.GlowStrength, 0f, 1f) : 1f;
        for (var i = 0; i < 4; ++i)
            *(uint*)(ptr + AtmosLayout.Fog.GlowDeny + 4 * i) = x.GlowDeny != null && i < x.GlowDeny.Length ? x.GlowDeny[i] : 0u;
        // (1.57 R) the thin-fog cut-off, rolling mist, mist in low ground and over water: 224 and 480-511 under this sequence (bit 0: written)
        *(uint*)(ptr + AtmosLayout.Fog.Fog157Flags) = 1u | (x.ThinSkip ? 2u : 0u) | (x.Rolling ? 4u : 0u) | (x.Pools ? 8u : 0u);   // ((1.133) bits 4-6, the three old ways of the ground mist: never set any more)   // ((1.80.1 MP) bit 4; (1.85.2) bit 5)
        *(float*)(ptr + AtmosLayout.Fog157.ThinBelow) = float.IsFinite(x.ThinBelow) ? Math.Clamp(x.ThinBelow, 0.005f, 0.2f) : 0.05f;
        *(float*)(ptr + AtmosLayout.Fog157.RollStrength) = float.IsFinite(x.RollStrength) ? Math.Clamp(x.RollStrength, 0f, 1f) : 0.6f;
        *(float*)(ptr + AtmosLayout.Fog157.RollSize) = float.IsFinite(x.RollSize) ? Math.Clamp(x.RollSize, 20f, 400f) : 80f;
        *(float*)(ptr + AtmosLayout.Fog157.RollSpeed) = float.IsFinite(x.RollSpeed) ? Math.Clamp(x.RollSpeed, 0f, 5f) : 1f;
        *(float*)(ptr + AtmosLayout.Fog157.Pool) = float.IsFinite(x.PoolStrength) ? Math.Clamp(x.PoolStrength, 0f, 3f) : 1f;
        *(float*)(ptr + AtmosLayout.Fog157.PoolFill) = float.IsFinite(x.PoolFill) ? Math.Clamp(x.PoolFill, 0f, 1.5f) : 0.8f;
        *(float*)(ptr + AtmosLayout.Fog157.Water) = float.IsFinite(x.PoolWater) ? Math.Clamp(x.PoolWater, 0f, 3f) : 2f;
        *(float*)(ptr + AtmosLayout.Fog157.PoolReach) = float.IsFinite(x.PoolReach) ? Math.Clamp(x.PoolReach, 8f, 64f) : 48f;
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);   // even: done
    }

    // (1.60 HDR) HDR output through OptiScaler: asked for, the screen's peak and paper white (nits). Set by the plugin before
    // PublishCamera, which writes them into the camera's region (588-599); the add-on's word comes back in CameraReading.HdrStatus
    public bool HdrOn;
    public float HdrPeak = 510f, HdrPaper = 203f;
    // (1.62 P) the game's UI at paper white with HDR output (camera region 600), its brightness in percent of paper white (604)
    public bool HdrUiOn;
    public float HdrUiBright = 100f;
    // (1.67 H) the PQ-shaped signal wanted ("Finer steps in the dark"): bit 1 of the camera region's hdr_flags (588)
    public bool HdrPq;
    // (1.68 T) a 10-bit back buffer from the next start (the add-on keeps it in Lightwarden-backbuffer.txt): bit 2 of hdr_flags (588)
    public bool HdrOwn;      // (1.174, add-on 1.164) Lightwarden shows HDR itself when OptiScaler's bridge isn't loaded (camera 588 bit 3)
    public bool HdrDeep;
    public uint DlssCtl;     // (1.173, add-on 1.163) the DLSS controls (camera 612): bit 0 on, 8-15 the model preset, 16-23 the size's percent
    public uint FsrCtl;                   // (1.207.4) AMD FSR (camera 624; fsr_bridge.hpp; (stage 3) both builds)

    // (plugin 0.91) the camera's settings for this frame
    public void PublishCamera(uint mode, uint flags, uint epoch, float ev, float adapt, float centre, float fnumber, float angle,
        float shutter, float iso, float noise, System.Numerics.Vector4 focus = default)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.Camera.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)(ptr + AtmosLayout.Camera.Version) = 1;
        *(ulong*)(ptr + AtmosLayout.Camera.PluginTick) = (ulong)Environment.TickCount64;
        *(uint*)(ptr + AtmosLayout.Camera.Mode) = mode;
        *(uint*)(ptr + AtmosLayout.Camera.Flags) = flags;
        *(uint*)(ptr + AtmosLayout.Camera.Epoch) = epoch;
        *(float*)(ptr + AtmosLayout.Camera.Ev) = ev;
        *(float*)(ptr + AtmosLayout.Camera.Adapt) = adapt;
        *(float*)(ptr + AtmosLayout.Camera.Centre) = centre;
        *(float*)(ptr + AtmosLayout.Camera.Fnumber) = fnumber;
        *(float*)(ptr + AtmosLayout.Camera.Angle) = angle;
        *(float*)(ptr + AtmosLayout.Camera.Shutter) = shutter;
        *(float*)(ptr + AtmosLayout.Camera.Iso) = iso;
        *(float*)(ptr + AtmosLayout.Camera.Noise) = noise;
        // (plugin 1.29, add-on 1.29) the focus for GPose: 0 not set, 1 a point (y z; w its area), 2 a distance (w, metres)
        *(float*)(ptr + AtmosLayout.Camera.Focus) = focus.X;
        *(float*)(ptr + (AtmosLayout.Camera.Focus + 4)) = focus.Y;
        *(float*)(ptr + (AtmosLayout.Camera.Focus + 8)) = focus.Z;
        *(float*)(ptr + (AtmosLayout.Camera.Focus + 12)) = focus.W;
        *(uint*)(ptr + AtmosLayout.Camera.HdrFlags) = (HdrOn ? 1u : 0u) | (HdrOn && HdrPq ? 2u : 0u) | (HdrDeep ? 4u : 0u)
            | (HdrOwn ? 8u : 0u)   // (1.174) bit 3
            ;
        *(uint*)(ptr + AtmosLayout.Camera.DlssCtl) = DlssCtl;   // (1.173) the DLSS controls
        *(uint*)(ptr + AtmosLayout.Camera.FsrCtl) = FsrCtl;               // (1.207.4; (stage 3) both builds)
        *(float*)(ptr + AtmosLayout.Camera.HdrPeak) = float.IsFinite(HdrPeak) ? Math.Clamp(HdrPeak, 400f, 4000f) : 510f;
        *(float*)(ptr + AtmosLayout.Camera.HdrPaper) = float.IsFinite(HdrPaper) ? Math.Clamp(HdrPaper, 80f, 400f) : 203f;
        *(uint*)(ptr + AtmosLayout.Camera.HdrUiFlags) = HdrUiOn ? 1u : 0u;   // (1.62 P)
        *(float*)(ptr + AtmosLayout.Camera.HdrUiBright) = float.IsFinite(HdrUiBright) ? Math.Clamp(HdrUiBright, 50f, 200f) : 100f;   // (1.62 P)
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    public struct CameraReading
    {
        public uint Status, Readings;
        public float Key, Base, BaseEpoch, LightEv, Raw, ToneMode, BaseCount;
        public uint HdrStatus;   // (1.60 HDR) hdr.hpp's status bits
        public uint HdrUiStatus; // (1.62 P) ui_hdr.hpp's status word (the UI at paper white)
        public float HdrUiK;     // (1.62 P) the k it used last frame
        public uint HdrBbStatus; // (1.68 T) the add-on's bb10.hpp status (camera region 692)
        public uint DlssStatus, DlssRender, DlssOut, DlssDll;   // (1.173) ngx_probe.hpp's ctl_status (740-752): the DLSS controls
        public uint HdrOwnStatus; public float HdrOwnNits;      // (1.174) hdr_out.hpp's status and the display's reported peak (756, 760)
        public uint FsrStatus;   // (1.207.4) fsr_bridge.hpp's status (764; 0 from an add-on older than 1.207.4)
        public uint FsrReach;    // (1.207.4) the FSR jitter's reach (628, written by the add-on): 0-11 x 1000 px, 12-19 the factor x 16, 20-31 a count
    }

    // the add-on's half of the camera region (its meter), whole or not at all
    public bool TryReadCamera(out CameraReading r)
    {
        r = default;
        if (ptr == null) return false;
        var seqPtr = (uint*)(ptr + AtmosLayout.Camera.ASeq);
        for (var attempt = 0; attempt < 4; ++attempt)
        {
            var s1 = Volatile.Read(ref *seqPtr);
            if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
            Thread.MemoryBarrier();
            r.Status = *(uint*)(ptr + AtmosLayout.Camera.Status);
            r.Readings = *(uint*)(ptr + AtmosLayout.Camera.Readings);
            r.Key = *(float*)(ptr + AtmosLayout.Camera.Key);
            r.Base = *(float*)(ptr + AtmosLayout.Camera.Base);
            r.BaseEpoch = *(float*)(ptr + AtmosLayout.Camera.BaseEpoch);
            r.LightEv = *(float*)(ptr + AtmosLayout.Camera.LightEv);
            r.Raw = *(float*)(ptr + AtmosLayout.Camera.Raw);
            r.ToneMode = *(float*)(ptr + AtmosLayout.Camera.ToneMode);
            r.BaseCount = *(float*)(ptr + AtmosLayout.Camera.BaseCount);
            r.HdrStatus = *(uint*)(ptr + AtmosLayout.Camera.HdrStatus);   // (1.60 HDR)
            r.HdrUiStatus = *(uint*)(ptr + AtmosLayout.Camera.HdrUiStatus);   // (1.62 P)
            r.HdrUiK = *(float*)(ptr + AtmosLayout.Camera.HdrUiK);            // (1.62 P)
            r.HdrBbStatus = *(uint*)(ptr + AtmosLayout.Camera.HdrBbStatus);   // (1.68 T)
            r.DlssStatus = *(uint*)(ptr + AtmosLayout.Camera.DlssStatus);   // (1.173)
            r.DlssRender = *(uint*)(ptr + (AtmosLayout.Camera.DlssStatus + 4));
            r.DlssOut = *(uint*)(ptr + (AtmosLayout.Camera.DlssStatus + 8));
            r.DlssDll = *(uint*)(ptr + (AtmosLayout.Camera.DlssStatus + 12));
            r.HdrOwnStatus = *(uint*)(ptr + AtmosLayout.Camera.HdrOwnStatus);   // (1.174)
            r.HdrOwnNits = *(float*)(ptr + AtmosLayout.Camera.HdrOwnNits);
            r.FsrStatus = *(uint*)(ptr + AtmosLayout.Camera.FsrStatus);   // (1.207.4)
            r.FsrReach = *(uint*)(ptr + AtmosLayout.Camera.FsrReach);     // (1.207.4)
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) == s1) return true;
        }
        return false;
    }

    // (plugin 0.93) the stacked depth of field's request for this frame
    public void PublishStack(uint state, uint epoch, float focus, float share, uint frames, uint flags)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.Stack.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)(ptr + AtmosLayout.Stack.Version) = 1;
        *(ulong*)(ptr + AtmosLayout.Stack.PluginTick) = (ulong)Environment.TickCount64;
        *(uint*)(ptr + AtmosLayout.Stack.State) = state;
        *(uint*)(ptr + AtmosLayout.Stack.Epoch) = epoch;
        *(float*)(ptr + AtmosLayout.Stack.Focus) = focus;
        *(float*)(ptr + AtmosLayout.Stack.Share) = share;
        *(uint*)(ptr + AtmosLayout.Stack.Frames) = frames;
        *(uint*)(ptr + AtmosLayout.Stack.Flags) = flags;
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    public struct StackReading
    {
        public uint Status, Readings, FramesSent, StateSent;
        public float Focus, FNumber, K, Width, Blades, BladeRotation, BladeCurve, Bubble, Rings, Anamorphic;
    }

    // the add-on's half of the stack's region (Lightwarden DoF's focus and lens), whole or not at all
    public bool TryReadStack(out StackReading r)
    {
        r = default;
        if (ptr == null) return false;
        var seqPtr = (uint*)(ptr + AtmosLayout.Stack.ASeq);
        for (var attempt = 0; attempt < 4; ++attempt)
        {
            var s1 = Volatile.Read(ref *seqPtr);
            if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
            Thread.MemoryBarrier();
            r.Status = *(uint*)(ptr + AtmosLayout.Stack.Status);
            r.Readings = *(uint*)(ptr + AtmosLayout.Stack.Readings);
            r.Focus = *(float*)(ptr + AtmosLayout.Stack.DofFocus);
            r.FNumber = *(float*)(ptr + AtmosLayout.Stack.DofFnumber);
            r.K = *(float*)(ptr + AtmosLayout.Stack.DofK);
            r.Width = *(float*)(ptr + AtmosLayout.Stack.DofWidth);
            r.Blades = *(float*)(ptr + AtmosLayout.Stack.Blades);
            r.BladeRotation = *(float*)(ptr + AtmosLayout.Stack.BladeRotation);
            r.BladeCurve = *(float*)(ptr + AtmosLayout.Stack.BladeCurve);
            r.Bubble = *(float*)(ptr + AtmosLayout.Stack.Bubble);
            r.Rings = *(float*)(ptr + AtmosLayout.Stack.Rings);
            r.Anamorphic = *(float*)(ptr + AtmosLayout.Stack.Anamorphic);
            r.FramesSent = *(uint*)(ptr + AtmosLayout.Stack.FramesSent);
            r.StateSent = *(uint*)(ptr + AtmosLayout.Stack.StateSent);
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) == s1) return true;
        }
        return false;
    }

    // (plugin 0.94, add-on 0.99) surfaces and the lens's weather, bytes 1152-1279 (the add-on's half 1280-1407; surfaces.hpp): the
    // specular anti-aliasing's settings, the rain reaching the lens, the camera's view up component and speed (Lightwarden_Lens.fx's
    // raindrops, through the lightwarden_rain uniform)
    // (plugin 0.94.1, add-on 0.99.1) roof: the snow kept from under roofs; roofRows: the game's roof camera as the plugin read it this
    // frame (12 floats: u, v and depth, each xyz per metre from the scene camera and w at the camera), or null when it couldn't;
    // cam: the scene camera's position they're from (null when not read); epoch: the plugin's count of zones and loading screens
    // (the add-on forgets a roof map it holds from before when it changes); look: the point the camera looks at (null when not read:
    // is a held map for here)
    // (plugin 1.33, add-on 1.33) skyRoof: the roof map wanted for the sky's light too (the overcast light's roofs and haze: bit 4; the roof
    // camera is then read whether or not the snow wants it). Bit 5 is always set from 1.33: this plugin writes the overcast light's
    // numbers in the main block (SharedBridge's OvFill, OvHaze, OvRough), where plugins 1.19 to 1.21 had bent normals'
    public void PublishSurfaces(bool aa, bool aaCharacters, float aaStrength, float aaMax, float rain, float camUp, float camSpeed,
        float snow, float snowWhite, bool snowView, bool roof, float[]? roofRows, System.Numerics.Vector3? cam, uint epoch,
        System.Numerics.Vector3? look, bool skyRoof = false, bool snowOnWhite = false, bool roofSteady = false)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.Surfaces.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)(ptr + AtmosLayout.Surfaces.Version) = 1;
        *(ulong*)(ptr + AtmosLayout.Surfaces.PluginTick) = (ulong)Environment.TickCount64;
        *(uint*)(ptr + AtmosLayout.Surfaces.Flags) = (aa ? 1u : 0u) | (aaCharacters ? 2u : 0u) | (snowView ? 4u : 0u) | (roof ? 8u : 0u)
            | (skyRoof ? 16u : 0u) | 32u
            | (snowOnWhite ? 64u : 0u)    // (1.93, add-on 1.92) bit 6: the snow on ground that is white already too, as before
            | (roofSteady ? 128u : 0u);   // (1.147, add-on 1.142) bit 7: the roof's edge from the roof map steadied (an older add-on ignores it)
        *(float*)(ptr + AtmosLayout.Surfaces.Aa) = aaStrength;
        *(float*)(ptr + AtmosLayout.Surfaces.AaMax) = aaMax;
        *(float*)(ptr + AtmosLayout.Surfaces.Rain) = rain;
        *(float*)(ptr + AtmosLayout.Surfaces.CamUp) = camUp;
        *(float*)(ptr + AtmosLayout.Surfaces.CamSpeed) = camSpeed;
        *(float*)(ptr + AtmosLayout.Surfaces.Snow) = snow;
        *(float*)(ptr + AtmosLayout.Surfaces.SnowWhite) = snowWhite;
        var haveRoof = roofRows != null && roofRows.Length >= 12;
        for (var i = 0; i < 12; i++) *(float*)(ptr + AtmosLayout.Surfaces.Roof + 4 * i) = haveRoof ? roofRows![i] : 0f;
        var c = cam ?? System.Numerics.Vector3.Zero;
        var l = look ?? System.Numerics.Vector3.Zero;
        *(uint*)(ptr + AtmosLayout.Surfaces.RoofOk) = (haveRoof ? 1u : 0u) | (cam.HasValue ? 2u : 0u) | (look.HasValue ? 4u : 0u);
        *(float*)(ptr + AtmosLayout.Surfaces.Cam) = c.X;
        *(float*)(ptr + (AtmosLayout.Surfaces.Cam + 4)) = c.Y;
        *(float*)(ptr + (AtmosLayout.Surfaces.Cam + 8)) = c.Z;
        *(uint*)(ptr + AtmosLayout.Surfaces.Epoch) = epoch;
        *(float*)(ptr + AtmosLayout.Surfaces.Look) = l.X;
        *(float*)(ptr + (AtmosLayout.Surfaces.Look + 4)) = l.Y;
        *(float*)(ptr + (AtmosLayout.Surfaces.Look + 8)) = l.Z;
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }
    // the add-on's half: bit 0 the specular anti-aliasing ran last frame, 1 lightwarden_rain went to an effect runtime, 2 the snow ran;
    // (add-on 0.99.1) 3 the snow used the game's roof map, 4 it wanted one but had none for here (none, or a held one not reaching where
    // the camera looks), 5 the add-on knows the roof map, 6 the map used was held from an earlier frame, 7 the game's map can't be read
    public uint SurfacesStatus => Read(AtmosLayout.Surfaces.Status);

    // (plugin 1.31, add-on 1.31) the game's own wetness as the add-on reads it (wetness.hpp). Status: bit 0 the add-on reads it, 1 it was
    // asked for, 2 the game's buffer found, 3 the game has written it since (a reading), 4 the reading is sound, 5 looking for the buffer.
    // Wet: 0 dry .. 1 soaked (with bit 4). Raw: the buffer's two rows as the game wrote them (with bit 3). Writes: its changes seen.
    public struct WetnessReading
    {
        public uint Status, Writes;
        public float Wet;
        public float R0, R1, R2, R3, R4, R5, R6, R7;
        public readonly bool Sound => (Status & 16u) != 0;
    }
    public bool TryReadWetness(out WetnessReading r)
    {
        r = default;
        if (ptr == null) return false;
        var seqPtr = (uint*)(ptr + AtmosLayout.Surfaces.ASeq);
        for (var attempt = 0; attempt < 4; ++attempt)
        {
            var s1 = Volatile.Read(ref *seqPtr);
            if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
            Thread.MemoryBarrier();
            r.Status = *(uint*)(ptr + AtmosLayout.Surfaces.WetnessStatus);
            r.Wet = *(float*)(ptr + AtmosLayout.Surfaces.Wetness);
            r.R0 = *(float*)(ptr + AtmosLayout.Surfaces.WetnessRaw);
            r.R1 = *(float*)(ptr + (AtmosLayout.Surfaces.WetnessRaw + 4));
            r.R2 = *(float*)(ptr + (AtmosLayout.Surfaces.WetnessRaw + 8));
            r.R3 = *(float*)(ptr + (AtmosLayout.Surfaces.WetnessRaw + 12));
            r.R4 = *(float*)(ptr + (AtmosLayout.Surfaces.WetnessRaw + 16));
            r.R5 = *(float*)(ptr + (AtmosLayout.Surfaces.WetnessRaw + 20));
            r.R6 = *(float*)(ptr + (AtmosLayout.Surfaces.WetnessRaw + 24));
            r.R7 = *(float*)(ptr + (AtmosLayout.Surfaces.WetnessRaw + 28));
            r.Writes = *(uint*)(ptr + AtmosLayout.Surfaces.WetnessWrites);
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) == s1) return true;
        }
        r = default;
        return false;
    }

    // (plugin 0.94) leaves lit through from behind: the settings for this frame
    public void PublishLeaves(bool on, bool leaves, bool grass, bool test, float strength, float reach, float lobe)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.Leaves.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)(ptr + AtmosLayout.Leaves.Version) = 1;
        *(ulong*)(ptr + AtmosLayout.Leaves.PluginTick) = (ulong)Environment.TickCount64;
        *(uint*)(ptr + AtmosLayout.Leaves.Flags) = (on ? 1u : 0u) | (leaves ? 2u : 0u) | (grass ? 4u : 0u) | (test ? 8u : 0u);
        *(float*)(ptr + AtmosLayout.Leaves.Strength) = strength;
        *(float*)(ptr + AtmosLayout.Leaves.Reach) = reach;
        *(float*)(ptr + AtmosLayout.Leaves.Lobe) = lobe;
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    public struct LeavesReading
    {
        public uint Status, Drawn, Why, LeafType, LeafProfile, GrassType, GrassProfile, BackTypes;
        public float LeafWidth, LeafBack, GrassWidth, GrassBack;
    }

    // the add-on's half of the leaves' region, whole or not at all
    public bool TryReadLeaves(out LeavesReading r)
    {
        r = default;
        if (ptr == null) return false;
        var seqPtr = (uint*)(ptr + AtmosLayout.Leaves.ASeq);
        for (var attempt = 0; attempt < 4; ++attempt)
        {
            var s1 = Volatile.Read(ref *seqPtr);
            if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
            Thread.MemoryBarrier();
            r.Status = *(uint*)(ptr + AtmosLayout.Leaves.Status);
            r.Drawn = *(uint*)(ptr + AtmosLayout.Leaves.Drawn);
            r.Why = *(uint*)(ptr + AtmosLayout.Leaves.Why);
            r.LeafType = *(uint*)(ptr + AtmosLayout.Leaves.LeafType);
            r.LeafProfile = *(uint*)(ptr + AtmosLayout.Leaves.LeafProfile);
            r.LeafWidth = *(float*)(ptr + AtmosLayout.Leaves.LeafSss);
            r.LeafBack = *(float*)(ptr + AtmosLayout.Leaves.LeafBack);
            r.GrassType = *(uint*)(ptr + AtmosLayout.Leaves.GrassType);
            r.GrassProfile = *(uint*)(ptr + AtmosLayout.Leaves.GrassProfile);
            r.GrassWidth = *(float*)(ptr + AtmosLayout.Leaves.GrassSss);
            r.GrassBack = *(float*)(ptr + AtmosLayout.Leaves.GrassBack);
            r.BackTypes = *(uint*)(ptr + AtmosLayout.Leaves.BackTypes);
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) == s1) return s1 != 0;   // (0: the add-on hasn't written it yet)
        }
        return false;
    }

    // (plugin 0.96, add-on 0.99.4) characters in lamp shadows: their own caster offset (x the game's) in the lamps' character maps, and
    // the low-poly lift for Lightwarden's lookups there (the sun's Low-poly edges on characters)
    public void PublishLampChara(bool on, float caster, float liftMetres)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.LampChara.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)(ptr + AtmosLayout.LampChara.Version) = 1;
        *(ulong*)(ptr + AtmosLayout.LampChara.PluginTick) = (ulong)Environment.TickCount64;
        *(uint*)(ptr + AtmosLayout.LampChara.Flags) = on ? 1u : 0u;
        *(float*)(ptr + AtmosLayout.LampChara.Caster) = caster;
        *(float*)(ptr + AtmosLayout.LampChara.Lift) = liftMetres;
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    public struct LampCharaReading
    {
        public uint Status, Maps, Lookups, Held, GameReads;
    }

    // the add-on's half of the lamps' characters' region, whole or not at all (false: an add-on older than 0.99.4 never writes it)
    public bool TryReadLampChara(out LampCharaReading r)
    {
        r = default;
        if (ptr == null) return false;
        var seqPtr = (uint*)(ptr + AtmosLayout.LampChara.ASeq);
        for (var attempt = 0; attempt < 4; ++attempt)
        {
            var s1 = Volatile.Read(ref *seqPtr);
            if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
            Thread.MemoryBarrier();
            r.Status = *(uint*)(ptr + AtmosLayout.LampChara.Status);
            r.Maps = *(uint*)(ptr + AtmosLayout.LampChara.Maps);
            r.Lookups = *(uint*)(ptr + AtmosLayout.LampChara.Lookups);
            r.Held = *(uint*)(ptr + AtmosLayout.LampChara.Held);
            r.GameReads = *(uint*)(ptr + AtmosLayout.LampChara.GameReads);
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) == s1) return s1 != 0;   // (0: the add-on hasn't written it yet)
        }
        return false;
    }

    // (plugin 1.8, add-on 1.8) baked lamp shadows (LampBake.cs; the add-on's lamp_bake.hpp), bytes 1536-2047 (must match the add-on), with
    // their own sequences. The plugin's half: 1536 sequence (odd while written), 1540 version 1, 1544 the plugin's tick (0 when it closed),
    // 1552 flags (bit 0 on, 1 soft (Lamp size), 2 the test view: each baked lamp's visibility alone, grey, 3 compare (left half without the
    // bake)), 1556 the file's sequence (0: none yet), 1560 which file (0 bake-A.bin, 1 bake-B.bin, in <game>\Lightwarden-lampbake; flags
    // bit 16: in %LOCALAPPDATA%\Lightwarden\lampbake),
    // 1564 the territory, 1568 a cube face's size (texels), 1572 the most cube maps kept, 1576 soft lookups for this many lamp draws
    // nearest the camera (0 every one; the cost limit, the game's shadowed lamps too), 1580 the bias (texels). The add-on's half (1792-2047):
    // 1792 sequence, 1796 status (bit 0 asked for, 1 the file read, 2 baking, 3 the file couldn't be read, 4 the GPU's resources couldn't
    // be made, 5 the shaders didn't compile, 6 the add-on knows it, 7 the camera's copy missing at lamp draws (no matching)),
    // 1800 the file's sequence read, 1804 lamps in it, 1808 cube maps baked, 1812 faces baked last frame, 1816 lamp draws drawn with a bake
    // last frame, 1820 of them the game drew without shadows, 1824 lamp draws with no bake for them, 1828 cube maps' MB,
    // 1832 triangles read, 1836 instances read, 1840 soft lookups' draws last frame, 1844 cheap lookups' draws last frame (the cost limit).
    public void PublishLampBake(bool on, bool soft, bool view, bool compare, uint fileSeq, int slot, uint territory, int face, int maxCubes,
                                int softNearest, float bias, int glowFace = 0, float closer = 0f, bool closerCompare = false, bool inData = false)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.LampBake.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)(ptr + AtmosLayout.LampBake.Version) = 1;
        *(ulong*)(ptr + AtmosLayout.LampBake.PluginTick) = (ulong)Environment.TickCount64;
        // ((1.195, add-on 1.186) bit 4 the baked shadows closer to their casters, how much x 100 in bits 8-15, bit 5 its compare)
        var closerQ = float.IsFinite(closer) ? (uint)Math.Clamp(MathF.Round(closer * 100f), 0f, 100f) : 0u;
        // ((1.207.2, add-on 1.207.2) bit 16: the file is in Lightwarden's data folder, %LOCALAPPDATA%\Lightwarden\lampbake (LampBake.cs
        // PublishedInData; set only while the add-on's status bit 9 says it reads it there))
        *(uint*)(ptr + AtmosLayout.LampBake.Flags) = (on ? 1u : 0u) | (soft ? 2u : 0u) | (view ? 4u : 0u) | (compare ? 8u : 0u)
            | (closerQ != 0u ? 16u | (closerQ << 8) | (closerCompare ? 32u : 0u) : 0u) | (inData ? 0x10000u : 0u);
        *(uint*)(ptr + AtmosLayout.LampBake.FileSeq) = fileSeq;
        *(uint*)(ptr + AtmosLayout.LampBake.Slot) = (uint)Math.Clamp(slot, 0, 1);
        *(uint*)(ptr + AtmosLayout.LampBake.Territory) = territory;
        *(uint*)(ptr + AtmosLayout.LampBake.Face) = (uint)Math.Clamp(face, 128, 2048);
        *(uint*)(ptr + AtmosLayout.LampBake.MaxCubes) = (uint)Math.Clamp(maxCubes, 1, 256);
        *(uint*)(ptr + AtmosLayout.LampBake.SoftNearest) = (uint)Math.Clamp(softNearest, 0, 64);
        *(float*)(ptr + AtmosLayout.LampBake.Bias) = float.IsFinite(bias) ? Math.Clamp(bias, 0f, 8f) : 1.5f;
        // (1.13) the lamps' own light's cubes: their own array's face (128, 256, 512; 0: in the placed lights', as the add-on 1.12)
        *(uint*)(ptr + AtmosLayout.LampBake.GlowFace) = glowFace == 128 || glowFace == 256 || glowFace == 512 ? (uint)glowFace : 0u;
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    // (plugin 1.12, add-on 1.12) the lamps' own light (LampBake.cs; the add-on's gi_lamps.hpp), bytes 2048-2559 (must match the add-on), with
    // its own sequence. The plugin's (2048-2303): 2048 seq (odd while written), 2052 version 1, 2056 the tick (ms), 2064 flags (bit 0 on,
    // 1 compare: the left half without, 2 the lamps' light alone, 3 the screen's glow light leaves the scenery's glowing surfaces to it,
    // 4 lights at 0 truly off: the add-on skips their light draws, whether the lamps' light is on or not), 2068 strength (x the night
    // outdoors), 2072 soft shadows' taps. The add-on's (2304-2559): 2304 a_seq, 2308 status (bit 0 asked for, 1 drawn last frame, 2 its
    // shader didn't compile, 3 lamps in the bake file not baked yet, 4 no lamp-bake scene on the GPU, 5 the add-on knows it, 6 couldn't make
    // its buffers), 2312 lamps lighting, 2316 lamps of this kind in the bake file, 2320 frames drawn, 2324 the game's light draws skipped
    // last frame (lights at 0).
    // (plugin 1.14, add-on 1.14) flags bit 6 characters cast shadows; the bounce: 2076 its flags (bit 0 on, 1 the bounce alone, 2 compare:
    // the left half without it, 3 the camera below is good), 2080 its strength, 2084 probes a frame, 2088 rays a probe, 2092 the camera
    // (world, 3 floats), 2104 the probes' spacing (m), 2108 the rays' reach (m), 2112 the hysteresis (0-0.99), 2116 more bounces (0-1);
    // characters' shadows: 2120 their thickness (m), 2124 how far toward the lamp they're looked for (m). The add-on's: 2332 the bounce's
    // status (bit 0 asked for, 1 drawn last frame, 2 shaders didn't compile, 3 couldn't make its probes, 4 no trees yet (the file read
    // again for them), 5 the add-on knows it, 6 no camera), 2336 probes lighting, 2340 inside something, 2344 nothing near, 2348 rays
    // last frame, 2352 triangles, 2356 parts' meshes, 2360 frames drawn, 2364 the trees' build (ms); (bounce status bit 7: no trees to come
    // for this scene); 2368 characters' shadows' status (bit 0 asked for, 1 the mask made last frame, 2 the game's depth has no stencil, 3
    // its shader didn't compile, 4 the mask isn't the light's size, 5 counted), 2372 the mask's characters' pixels (counted every 15 frames)
    // (plugin 1.16, add-on 1.16) the highlights: flags bit 7 on, 2128 their strength (0-4); the add-on's: 2376 their status (bit 0 asked for,
    // 1 drawn last frame, 2 their shader didn't compile, 3 the material pass's inputs weren't all there at the hook, 4 their texture couldn't
    // be made, 5 known), 2380 the material draws that read them last frame
    // (plugin 1.18, add-on 1.18) the semi-transparent block (hair's soft edges, water, sheer cloth): flags bit 8; the add-on's: 2384 its status
    // (bit 0 asked for, 1 its light drawn last frame, 2 its highlights drawn last frame, 3 its light's shader didn't compile, 4 the game didn't
    // bind all it needs at its hook, 5 known, 6 its light's texture couldn't be made, 7 its pixels counted, 8 its highlights' shader didn't
    // compile, 9 their texture couldn't be made, 10 not drawn for Lightwarden's own reasons), 2388 its draws that read ours last frame, 2392
    // its pixels (counted every 15 frames)
    public struct GiExtra
    {
        public bool Bounce, BounceView, BounceCompare, CamOk, Chara, Highlights, Semi;
        public bool CharaSoft, CharaEven;   // (1.35) characters' shadows: a soft hit; even steps on screen
        public bool SemiNow;                // (1.36) the semi-transparent block lit only where this frame's layers were drawn
        public bool Half, HalfCompare;      // (1.109) the opaque block lit at half size and spread back; ... the left half at full size
        public bool Crisp;                  // (1.164) crisper lamp highlights (flags bit 14, add-on 1.154)
        public bool BounceSqrt;             // (1.164) the bounce's probes against light leaks (BFlags bit 4, add-on 1.154)
        // (1.46) bit 0 real thickness for characters (all three marches); the least thickness (m)
        public uint T7Flags;
        public float T7Least;
        // (1.47) the aetherytes' own glow: the strength (1 the game's) and the aetherytes near the camera (x y z, radius; at most 7)
        public float AeStrength;
        public System.Numerics.Vector4[]? Aetherytes;
        public int AeCount;
        public float AeHeight;   // (1.48) the cylinder's height above an aetheryte's foot (m; the add-on's general way)
        public bool AeOldWay;    // (1.79.1 AP) 1.48's way (everything the effect pass adds in the cylinder): ae_k bit 16; else the aetherytes' own draws
        // (1.48) characters' shadow maps for the nearest lamps: bit 0 on, 1 compare; how many lamps; the maps' size; the target sphere
        public uint LmFlags, LmLamps, LmSize;
        public System.Numerics.Vector4 LmTarget;
        public float LmOwnCap, LmOwnShare;   // (1.193, add-on 1.184) the maps' soft edge by each lamp's own size: the most (m; 0: off), how much
                                             // (0-1; below 0: that much, the left half as before, to compare)
        public float BounceStrength, Spacing, Reach, Hysteresis, More, CharaThickness, CharaReach, HighlightStrength;
        public int Probes, Rays;
        public System.Numerics.Vector3 Cam;
    }
    private static float Within(float v, float lo, float hi, float fallback) => float.IsFinite(v) ? Math.Clamp(v, lo, hi) : fallback;

    public void PublishGiLamps(bool on, bool compare, bool view, bool screenGlowOff, bool trulyOff, float strength, int taps, bool fade = false, GiExtra x = default)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.GiLamps.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)(ptr + AtmosLayout.GiLamps.Version) = 1;
        *(ulong*)(ptr + AtmosLayout.GiLamps.PluginTick) = (ulong)Environment.TickCount64;
        *(uint*)(ptr + AtmosLayout.GiLamps.Flags) = (on ? 1u : 0u) | (compare ? 2u : 0u) | (view ? 4u : 0u) | (screenGlowOff ? 8u : 0u) | (trulyOff ? 16u : 0u)
                               | (fade ? 32u : 0u)    // (1.13) bit 5: lamps fade in and out
                               | (x.Chara ? 64u : 0u)    // (1.14) bit 6: characters cast shadows
                               | (x.Highlights ? 128u : 0u)    // (1.16) bit 7: their highlights
                               | (x.Semi ? 256u : 0u)          // (1.18) bit 8: the semi-transparent block too
                               | (x.CharaSoft ? 512u : 0u)     // (1.35) bit 9: characters' shadows with a soft hit
                               | (x.CharaEven ? 1024u : 0u)    // (1.35) bit 10: ... with even steps on screen
                               | (x.SemiNow ? 2048u : 0u)      // (1.36) bit 11: the semi-transparent block only where this frame's layers are
                               | (x.Half ? 4096u : 0u)         // (1.109) bit 12: at half size, spread back (add-on 1.108)
                               | (x.Half && x.HalfCompare ? 8192u : 0u)   // (1.109) bit 13: ... the left half at full size
                               | (x.Crisp ? 16384u : 0u);                 // (1.164) bit 14: crisper highlights (add-on 1.154)
        *(float*)(ptr + AtmosLayout.GiLamps.Strength) = float.IsFinite(strength) ? Math.Clamp(strength, 0f, 64f) : 1f;
        *(uint*)(ptr + AtmosLayout.GiLamps.Taps) = (uint)Math.Clamp(taps, 0, 8);
        // (1.14) the bounce and characters' shadows
        var camOk = x.CamOk && float.IsFinite(x.Cam.X) && float.IsFinite(x.Cam.Y) && float.IsFinite(x.Cam.Z);
        *(uint*)(ptr + AtmosLayout.GiLamps.BFlags) = (x.Bounce ? 1u : 0u) | (x.BounceView ? 2u : 0u) | (x.BounceCompare ? 4u : 0u) | (camOk ? 8u : 0u)
            | (x.BounceSqrt ? 16u : 0u);   // (1.164) bit 4: the probes against light leaks
        *(float*)(ptr + AtmosLayout.GiLamps.BStrength) = Within(x.BounceStrength, 0f, 16f, 1f);
        *(uint*)(ptr + AtmosLayout.GiLamps.BProbes) = (uint)Math.Clamp(x.Probes, 64, 8192);
        *(uint*)(ptr + AtmosLayout.GiLamps.BRays) = (uint)Math.Clamp(x.Rays, 32, 256);
        *(float*)(ptr + AtmosLayout.GiLamps.BCam) = camOk ? x.Cam.X : 0f;
        *(float*)(ptr + (AtmosLayout.GiLamps.BCam + 4)) = camOk ? x.Cam.Y : 0f;
        *(float*)(ptr + (AtmosLayout.GiLamps.BCam + 8)) = camOk ? x.Cam.Z : 0f;
        *(float*)(ptr + AtmosLayout.GiLamps.BSpacing) = Within(x.Spacing, 0.25f, 4f, 1f);
        *(float*)(ptr + AtmosLayout.GiLamps.BReach) = Within(x.Reach, 2f, 64f, 24f);
        *(float*)(ptr + AtmosLayout.GiLamps.BHysteresis) = Within(x.Hysteresis, 0f, 0.99f, 0.9f);
        *(float*)(ptr + AtmosLayout.GiLamps.BMore) = Within(x.More, 0f, 1f, 0.9f);
        *(float*)(ptr + AtmosLayout.GiLamps.CThickness) = Within(x.CharaThickness, 0.05f, 2f, 0.5f);
        *(float*)(ptr + AtmosLayout.GiLamps.CReach) = Within(x.CharaReach, 0.25f, 16f, 3f);
        *(float*)(ptr + AtmosLayout.GiLamps.HStrength) = Within(x.HighlightStrength, 0f, 4f, 1f);   // (1.16)
        *(uint*)(ptr + AtmosLayout.GiLamps.T7Flags) = x.T7Flags & 7u;   // ((1.106) bit 2: at half size)                                 // (1.46) real thickness
        *(float*)(ptr + AtmosLayout.GiLamps.T7Least) = Within(x.T7Least, 0.001f, 0.05f, 0.005f);
        // (1.47) the aetherytes' own glow: 0 as the game draws it (what older plugins left here), else 1 + strength x 1000
        {
            var an = x.Aetherytes == null ? 0 : Math.Clamp(Math.Min(x.AeCount, x.Aetherytes.Length), 0, 7);
            var ask = float.IsFinite(x.AeStrength) && x.AeStrength < 0.9995f && an > 0;
            *(uint*)(ptr + AtmosLayout.GiLamps.AeK) = ask ? (1u + (uint)MathF.Round(Math.Clamp(x.AeStrength, 0f, 1f) * 1000f)) | (x.AeOldWay ? 0x10000u : 0u) : 0u;   // ((1.79.1 AP) bit 16)
            *(uint*)(ptr + AtmosLayout.GiLamps.AeCount) = ask ? (uint)an : 0u;
            *(float*)(ptr + AtmosLayout.GiLamps.AeHeight) = ask ? Within(x.AeHeight, 2f, 200f, 40f) : 0f;   // (1.48)
            for (var k = 0; k < 7; ++k)
            {
                var v = ask && k < an ? x.Aetherytes![k] : default;
                var ok = float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z) && float.IsFinite(v.W);
                var f = (float*)(ptr + (AtmosLayout.GiLamps.AePos + 16 * k));
                f[0] = ok ? v.X : 0f; f[1] = ok ? v.Y : 0f; f[2] = ok ? v.Z : 0f; f[3] = ok ? Math.Clamp(v.W, 0f, 64f) : 0f;
            }
        }
        // (1.48) the lamps' character maps (2140-2171)
        var lmOk = float.IsFinite(x.LmTarget.X) && float.IsFinite(x.LmTarget.Y) && float.IsFinite(x.LmTarget.Z) && float.IsFinite(x.LmTarget.W);
        *(uint*)(ptr + AtmosLayout.GiLamps.LmFlags) = x.LmFlags & 3u;
        *(uint*)(ptr + AtmosLayout.GiLamps.LmLamps) = (uint)Math.Clamp(x.LmLamps, 1u, 4u);
        *(uint*)(ptr + AtmosLayout.GiLamps.LmSize) = x.LmSize == 512u ? 512u : 1024u;
        *(float*)(ptr + AtmosLayout.GiLamps.LmTarget) = lmOk ? x.LmTarget.X : 0f;
        *(float*)(ptr + (AtmosLayout.GiLamps.LmTarget + 4)) = lmOk ? x.LmTarget.Y : 0f;
        *(float*)(ptr + (AtmosLayout.GiLamps.LmTarget + 8)) = lmOk ? x.LmTarget.Z : 0f;
        *(float*)(ptr + (AtmosLayout.GiLamps.LmTarget + 12)) = lmOk ? Math.Clamp(x.LmTarget.W, 0f, 8f) : 0f;
        // (1.193, add-on 1.184) the maps' soft edge by each lamp's own size (2168 the most, m; 2172 how much; both 0: off)
        var lmOwn = float.IsFinite(x.LmOwnCap) && float.IsFinite(x.LmOwnShare) && x.LmOwnCap > 0f && x.LmOwnShare != 0f;
        *(float*)(ptr + AtmosLayout.GiLamps.LmOwnCap) = lmOwn ? Math.Clamp(x.LmOwnCap, 0.05f, 2f) : 0f;
        *(float*)(ptr + AtmosLayout.GiLamps.LmOwnShare) = lmOwn ? Math.Clamp(x.LmOwnShare, -1f, 1f) : 0f;
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    public struct GiLampsReading
    {
        public uint Status, Lamps, InFile, Frames, DarkDraws, MaxLamps;   // (MaxLamps: add-on 1.12.1; 0 before)
        public uint BStatus, BLighting, BInside, BAway, BRays, BTris, BItems, BFrames, BBuildMs, CStatus, CPixels;   // (add-on 1.14; 0 before)
        public uint HStatus, HDraws;   // (add-on 1.16; 0 before)
        public uint SStatus, SDraws, SPixels;   // (add-on 1.18; 0 before)
        // (add-on 1.36; 0 before) of SPixels, those where one of this frame's layers was drawn (the game's stencil): SStatus bit 11 says
        // it was counted, 12 only those were lit last frame, 13 the block's depth has no stencil the add-on can read
        public uint SPixelsNow;
        // (add-on 1.46; 0 before) real thickness: T7Status bits 0-4 (asked for, drawn last frame, its target couldn't be made, a character
        // draw left out, a depth test not the reversed one); the character draws drawn again last frame
        public uint T7Status, T7BackDraws;
        public uint AeStatus;   // (add-on 1.47; 0 before) the aetherytes' own glow: bit 0 known, 1 asked, 2 ready, 3 failed, 4 the game's shader seen, 8-23 draws
        // (add-on 1.48; 0 before) the lamps' character maps: LmStatus bits 0 asked for, 1 drawn last frame, 2 read by the lamps' own light
        // last frame, 3 no character draw to take (the march for every lamp), 4 its shaders or target couldn't be made, 5 no target, 6 no
        // lamp lights the target, 7 a lamp inside the target left to the march; the lamps mapped; the draws drawn into the maps; their cubes
        public uint LmStatus, LmMapped, LmDraws;
        public float LmCube0, LmCube1, LmCube2, LmCube3;
        public float LmMs;   // the GPU time of their draws (ms a frame; -1 not measured: Measure off)
    }

    // the add-on's half, whole or not at all (false: an add-on older than 1.12 never writes it)
    public bool TryReadGiLamps(out GiLampsReading r)
    {
        r = default;
        if (ptr == null) return false;
        var seqPtr = (uint*)(ptr + AtmosLayout.GiLamps.ASeq);
        for (var attempt = 0; attempt < 4; ++attempt)
        {
            var s1 = Volatile.Read(ref *seqPtr);
            if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
            Thread.MemoryBarrier();
            r.Status = *(uint*)(ptr + AtmosLayout.GiLamps.Status);
            r.Lamps = *(uint*)(ptr + AtmosLayout.GiLamps.Lamps);
            r.InFile = *(uint*)(ptr + AtmosLayout.GiLamps.InFile);
            r.Frames = *(uint*)(ptr + AtmosLayout.GiLamps.Frames);
            r.DarkDraws = *(uint*)(ptr + AtmosLayout.GiLamps.DarkDraws);
            r.MaxLamps = *(uint*)(ptr + AtmosLayout.GiLamps.MaxLamps);
            r.BStatus = *(uint*)(ptr + AtmosLayout.GiLamps.BStatus); r.BLighting = *(uint*)(ptr + AtmosLayout.GiLamps.BLighting); r.BInside = *(uint*)(ptr + AtmosLayout.GiLamps.BInside); r.BAway = *(uint*)(ptr + AtmosLayout.GiLamps.BAway);
            r.BRays = *(uint*)(ptr + AtmosLayout.GiLamps.BRaysDone); r.BTris = *(uint*)(ptr + AtmosLayout.GiLamps.BTris); r.BItems = *(uint*)(ptr + AtmosLayout.GiLamps.BItems); r.BFrames = *(uint*)(ptr + AtmosLayout.GiLamps.BFrames);
            r.BBuildMs = *(uint*)(ptr + AtmosLayout.GiLamps.BBuildMs); r.CStatus = *(uint*)(ptr + AtmosLayout.GiLamps.CStatus); r.CPixels = *(uint*)(ptr + AtmosLayout.GiLamps.CPixels);
            r.HStatus = *(uint*)(ptr + AtmosLayout.GiLamps.HStatus); r.HDraws = *(uint*)(ptr + AtmosLayout.GiLamps.HDraws);   // (1.16)
            r.SStatus = *(uint*)(ptr + AtmosLayout.GiLamps.SStatus); r.SDraws = *(uint*)(ptr + AtmosLayout.GiLamps.SDraws); r.SPixels = *(uint*)(ptr + AtmosLayout.GiLamps.SPixels);   // (1.18)
            r.SPixelsNow = *(uint*)(ptr + AtmosLayout.GiLamps.SPixelsNow);   // (1.36)
            r.T7Status = *(uint*)(ptr + AtmosLayout.GiLamps.T7Status); r.T7BackDraws = *(uint*)(ptr + AtmosLayout.GiLamps.T7BackDraws);   // (1.46)
            r.AeStatus = *(uint*)(ptr + AtmosLayout.GiLamps.AeStatus);   // (1.47)
            r.LmStatus = *(uint*)(ptr + AtmosLayout.GiLamps.LmStatus); r.LmMapped = *(uint*)(ptr + AtmosLayout.GiLamps.LmMapped);   // (1.48)
            r.LmDraws = *(uint*)(ptr + AtmosLayout.GiLamps.LmDraws);
            r.LmCube0 = *(float*)(ptr + AtmosLayout.GiLamps.LmCube); r.LmCube1 = *(float*)(ptr + (AtmosLayout.GiLamps.LmCube + 4));
            r.LmCube2 = *(float*)(ptr + (AtmosLayout.GiLamps.LmCube + 8)); r.LmCube3 = *(float*)(ptr + (AtmosLayout.GiLamps.LmCube + 12));
            r.LmMs = *(float*)(ptr + AtmosLayout.GiLamps.LmMs);
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) == s1) return s1 != 0;
        }
        return false;
    }

    public struct LampBakeReading
    {
        public uint Status, FileSeq, Lamps, Cubes, FacesLast, Drawn, DrawnUnshadowed, Unbaked, CubeMb, Triangles, Instances, SoftDraws, CheapDraws;
        public uint Masks;   // (add-on 1.11) the cut-outs' masks on the GPU (status bit 8: they couldn't be made)
    }

    // the add-on's half of the bake's region, whole or not at all (false: an add-on older than 1.8 never writes it)
    public bool TryReadLampBake(out LampBakeReading r)
    {
        r = default;
        if (ptr == null) return false;
        var seqPtr = (uint*)(ptr + AtmosLayout.LampBake.ASeq);
        for (var attempt = 0; attempt < 4; ++attempt)
        {
            var s1 = Volatile.Read(ref *seqPtr);
            if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
            Thread.MemoryBarrier();
            r.Status = *(uint*)(ptr + AtmosLayout.LampBake.Status);
            r.FileSeq = *(uint*)(ptr + AtmosLayout.LampBake.FileSeqRead);
            r.Lamps = *(uint*)(ptr + AtmosLayout.LampBake.Lamps);
            r.Cubes = *(uint*)(ptr + AtmosLayout.LampBake.Cubes);
            r.FacesLast = *(uint*)(ptr + AtmosLayout.LampBake.FacesLast);
            r.Drawn = *(uint*)(ptr + AtmosLayout.LampBake.Drawn);
            r.DrawnUnshadowed = *(uint*)(ptr + AtmosLayout.LampBake.DrawnUnshadowed);
            r.Unbaked = *(uint*)(ptr + AtmosLayout.LampBake.Unbaked);
            r.CubeMb = *(uint*)(ptr + AtmosLayout.LampBake.CubeMb);
            r.Triangles = *(uint*)(ptr + AtmosLayout.LampBake.Tris);
            r.Instances = *(uint*)(ptr + AtmosLayout.LampBake.Instances);
            r.SoftDraws = *(uint*)(ptr + AtmosLayout.LampBake.SoftDraws);
            r.CheapDraws = *(uint*)(ptr + AtmosLayout.LampBake.CheapDraws);
            r.Masks = *(uint*)(ptr + AtmosLayout.LampBake.Masks);   // (add-on 1.11; 0 from an older one)
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) == s1) return s1 != 0;
        }
        return false;
    }

    // (plugin 1.2, add-on 1.2) gear polish and shine, bytes 280-295 (must match the add-on's surfaces.hpp read_gear), with a sequence of
    // their own (the plugin being there: the fog block's tick at 16): 280 sequence (odd while written), 284 flags (bit 0 written: a plugin
    // that knows this region), 288 polish (0..1: plain-lit metal on characters glossier; 0 off), 292 shine (1..4: gear's reflections
    // brighter; 1 as the game's). The add-on writes its status in the gear status at 272 (bits 5 polish ran last frame, 6 polish asked for
    // but no material table yet, 7 the add-on knows polish and shine). (plugin 1.3, add-on 1.3) 296 hair polish (0..1: hair, ears, tails and
    // fur with narrower, brighter highlights; 0 off), read only with flags bit 1; status bits 8 hair polished last frame, 9 older gear
    // polished, 10 gear polish on but older gear not measured, 11 the add-on knows hair and older gear, 12 the soft edges of hair polished;
    // (plugin 1.3.1, add-on 1.3.1) flags bit 2 the gear's metal test view; status bits 13 it was drawn last frame, 14 the add-on knows it;
    // (plugin 1.4, add-on 1.4) flags bit 3 older gear's metal like newer gear's; status bits 15 it was traced last frame, 16 the add-on knows it;
    // (plugin 1.5, add-on 1.5) flags bits 4 (its sun highlight) and 5 (bare metal, 300 how much); (plugin 1.6, add-on 1.6) flags bit 6 its
    // reflections at newer gear's sharpness; status bits 22 older gear drawn with its sharp cube last frame, 23 the add-on knows it, 24 the
    // sharp view couldn't be made
    public void PublishGear(float polish, float shine, float hair, bool metalView, bool olderMetal, bool olderSun = false, float olderBare = 0f, bool olderSharp = false,
        bool olderLamps = false, bool olderCamera = false)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.Gear.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)(ptr + AtmosLayout.Gear.Flags) = 1u | 2u | (metalView ? 4u : 0u) | (olderMetal ? 8u : 0u) | (olderSun ? 16u : 0u) | (olderBare > 0f ? 32u : 0u) | (olderSharp ? 64u : 0u) |
            (olderLamps ? 128u : 0u) | (olderCamera ? 256u : 0u);   // (plugin 1.18, add-on 1.18: bits 7 and 8)
        *(float*)(ptr + AtmosLayout.Gear.Polish) = polish;
        *(float*)(ptr + AtmosLayout.Gear.Shine) = shine;
        *(float*)(ptr + AtmosLayout.Gear.HairPolish) = hair;
        *(float*)(ptr + AtmosLayout.Gear.OlderBare) = olderBare;   // (plugin 1.5, add-on 1.5)
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    // (plugin 1.15, add-on 1.15) the game's camera light on characters (a point light just above the camera that lights characters only,
    // through no shadow; the add-on's ambient.hpp scales g_InstanceParameter's m_CameraLight.m_DiffuseSpecular x and y where a shader reads
    // them), bytes 304-351 (must match the add-on's read_cam and publish_cam), with a sequence of its own (the plugin being there: the fog
    // block's tick at 16): 304 sequence (odd while written), 308 flags (bit 0 written: a plugin that knows this region), 312 the camera
    // light x (0..2; 1 the game's). Written by the add-on (one word each, no sequence): 320 status (bit 0 an add-on that knows this region
    // (1.15+) wrote it, 1 asked for (not 1), 2 a pixel shader that reads the camera light was seen, 3 draws scaled last frame),
    // 324 the draws last frame (bits 0-15 scaled, 16-31 left as the game's: no copy of their buffer yet), 328 the game's camera light (its
    // diffuse) at the last frame's last such draw (-1 none), 332 its highlight, 336 the scale in use last frame, 340 pixel shaders seen (bits
    // 0-15 that read it, 16-31 that declare it only); (plugin 1.18, add-on 1.18) status bit 4: 344 skin's camera light (z, its diffuse; add-on
    // 1.17.1 scales z and w too) and 348 its highlight (w) at the same draw (-1 none).
    // (1.73 LX) 316: the eyes' value (the camera light's rim, m_Rim x, z, w: the eyes' catchlight, gear's rim light), with flags bit 1;
    // eyeScale < 0: not sent (bit 1 clear: the add-on leaves the rim as the game's). The add-on's status bit 5: the rim found in the
    // camera light's layout (add-on 1.73+), bit 6: draws with the rim scaled last frame.
    // (1.75 RM) rimScale >= 0: gear's rim (m_Rim x, z) on its own: flags bit 2, the value 0..2 in bits 16-31 (x 65535 / 2); < 0 not sent
    // (the add-on gives it the eyes' value, as 1.73). Add-on status bit 7: it knows this (1.75+).
    public void PublishCameraLight(float scale, float eyeScale = -1f, float rimScale = -1f)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.CamLight.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        var eyes = float.IsFinite(eyeScale) && eyeScale >= 0f;   // (1.73 LX)
        var rim = float.IsFinite(rimScale) && rimScale >= 0f;   // (1.75 RM)
        var rimBits = rim ? 4u | ((uint)MathF.Round(Math.Clamp(rimScale, 0f, 2f) * (65535f / 2f)) << 16) : 0u;
        *(uint*)(ptr + AtmosLayout.CamLight.Flags) = (eyes ? 3u : 1u) | rimBits;
        *(float*)(ptr + AtmosLayout.CamLight.Scale) = float.IsFinite(scale) ? Math.Clamp(scale, 0f, 2f) : 1f;
        *(float*)(ptr + AtmosLayout.CamLight.EyeScale) = eyes ? Math.Clamp(eyeScale, 0f, 2f) : 1f;   // (1.73 LX)
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    public struct CameraLightReading   // (plugin 1.15)
    {
        public uint Status, Scaled, Left, ShadersReading, ShadersDeclaring;
        public float GameDiffuse, GameSpecular, Scale;
        public bool HasSkin;                      // (plugin 1.18) the add-on wrote skin's values (1.18+)
        public bool HasEyes, EyesScaled;          // (1.73 LX) status bit 5: the rim (the eyes' catchlight) known; bit 6: scaled last frame
        public bool HasGearRim;                   // (1.75 RM) status bit 7: gear's rim on its own value
        public float GameSkinDiffuse, GameSkinSpecular;
    }

    // (plugin 1.15) the add-on's half (false: an add-on older than 1.15 never writes it)
    public bool TryReadCameraLight(out CameraLightReading r)
    {
        r = default;
        if (ptr == null) return false;
        r.Status = Volatile.Read(ref *(uint*)(ptr + AtmosLayout.CamLight.Status));
        var c = Volatile.Read(ref *(uint*)(ptr + AtmosLayout.CamLight.Counts));
        r.Scaled = c & 0xFFFFu;
        r.Left = c >> 16;
        r.GameDiffuse = Volatile.Read(ref *(float*)(ptr + AtmosLayout.CamLight.GameDiffuse));
        r.GameSpecular = Volatile.Read(ref *(float*)(ptr + AtmosLayout.CamLight.GameSpecular));
        r.Scale = Volatile.Read(ref *(float*)(ptr + AtmosLayout.CamLight.ScaleUsed));
        var sh = Volatile.Read(ref *(uint*)(ptr + AtmosLayout.CamLight.Shaders));
        r.ShadersReading = sh & 0xFFFFu;
        r.ShadersDeclaring = sh >> 16;
        r.HasSkin = (r.Status & 16u) != 0;
        r.HasEyes = (r.Status & 32u) != 0;        // (1.73 LX)
        r.EyesScaled = (r.Status & 64u) != 0;
        r.HasGearRim = (r.Status & 128u) != 0;   // (1.75 RM)
        r.GameSkinDiffuse = r.HasSkin ? Volatile.Read(ref *(float*)(ptr + AtmosLayout.CamLight.SkinDiffuse)) : -1f;
        r.GameSkinSpecular = r.HasSkin ? Volatile.Read(ref *(float*)(ptr + AtmosLayout.CamLight.SkinSpecular)) : -1f;
        return (r.Status & 1u) != 0;
    }

    // (plugin 1.20, add-on 1.20) the GI replaces the game's fill light (where it sees surfaces) and bounces this frame's light, bytes 352-479
    // (must match the add-on's gi.hpp FillRegion), each half with a sequence of its own. The plugin's (352-415): 352 seq (odd while
    // written), 356 version 1, 360 the tick (ms, 0 when it goes), 368 flags (bit 0 the GI replaces the fill light, 1 keep the game's baked
    // shade (min; else multiply), 2 bend the fill toward the open side (by 376), 3 the reflections by the same open cone (by 384), 4 compare
    // (the fill: the left half as before), 5 bounce this frame's light, 6 with the game's fill light in it, 7 compare (the bounce: the left
    // half as before), 8 test view (the far visibility in grey), 9 reserved), 372 the far visibility's strength (0-1), 376 the bend (0-1),
    // 380 the sky's share of the fill (0-1), 384 the reflections' cone (0-1), 388 the near radius without Lightwarden's AO (m).
    // The add-on's (416-479): 416 a_seq, 420 version 1, 424 status (bit 0 asked for, 1 the far visibility made last frame, 2 ambient draws
    // drawn with it, 3 one refused (why at 428), 4 its textures couldn't be made, 5 its shaders failed, 6 the GI didn't run, 7 always (an
    // add-on that knows this region); 8 this frame's light asked for, 9 it bounced last frame, 10 it fell back to last frame's picture, 11
    // the fill light in it, 12 the hook draw wasn't the ambient pass, 13 Sky light left out where the GI's fill didn't draw, 14 its shader
    // failed, 15 Sky light left out on the scenery, 16 (review) the game's probe for the reflections' misses off: its variant with the GI's
    // fill failed), 428 draws (bits 0-7 drawn with the GI's fill, 8-15 seen (the scene's own view's), 16-23 the last refusal's reason: 1 no
    // far visibility this frame, 2 the shader failed, 3 no target or not the scene's view, 4 not the immediate context, 7 still bound), 432
    // the near radius in use (m), 436 this frame's light's missing inputs at the hook (bits: RT1, RT3, RT4, the material table, the AO, the
    // probe array, the background's, the view positions).
    public void PublishGiFill(bool fill, bool keepBake, float strength, float bend, float skyShare, float reflections, float nearRadius,
                              bool compare, bool view, bool thisFrame, bool thisFill, bool thisCompare,
                              bool pool = false, bool poolCompare = false, bool poolTest = false, float poolAmount = 0f, float poolSoft = 0f,
                              bool charSky = false, uint lfFlags = 0u)   // ((1.79.1 LF) lfFlags: 404)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.GiFill.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)(ptr + AtmosLayout.GiFill.Version) = 1;
        *(ulong*)(ptr + AtmosLayout.GiFill.PluginTick) = (ulong)Environment.TickCount64;
        var b = Within(bend, 0f, 1f, 1f);
        var r = Within(reflections, 0f, 1f, 1f);
        *(uint*)(ptr + AtmosLayout.GiFill.Flags) = (fill ? 1u : 0u) | (keepBake ? 2u : 0u) | (b > 0f ? 4u : 0u) | (r > 0f ? 8u : 0u) | (compare ? 16u : 0u)
                              | (thisFrame ? 32u : 0u) | (thisFill ? 64u : 0u) | (thisCompare ? 128u : 0u) | (view ? 256u : 0u)
                              | (charSky ? 512u : 0u);   // (1.78.2) bit 9: characters take the sky's share (add-on 1.78.2)
        *(float*)(ptr + AtmosLayout.GiFill.Strength) = Within(strength, 0f, 1f, 1f);
        *(float*)(ptr + AtmosLayout.GiFill.Bend) = b;
        *(float*)(ptr + AtmosLayout.GiFill.SkyShare) = Within(skyShare, 0f, 1f, 0.25f);
        *(float*)(ptr + AtmosLayout.GiFill.Refl) = r;
        *(float*)(ptr + AtmosLayout.GiFill.NearRadius) = Within(nearRadius, 0.05f, 10f, 1f);
        // (plugin 1.78 OV, add-on 1.78) the sky's shade from above: 392 flags (bit 0 on, 1 compare, 2 test view), 396 its amount (strength x
        // cover, 0-1), 400 its softness (mip levels, 0-4); an older add-on leaves these bytes alone
        *(uint*)(ptr + AtmosLayout.GiFill.PoolFlags) = (pool ? 1u : 0u) | (pool && poolCompare ? 2u : 0u) | (pool && poolTest ? 4u : 0u);
        *(float*)(ptr + AtmosLayout.GiFill.PoolAmount) = Within(poolAmount, 0f, 1f, 0f);
        *(float*)(ptr + AtmosLayout.GiFill.PoolSoft) = Within(poolSoft, 0f, 4f, 0f);
        // (plugin 1.79.1 LF, add-on 1.79.1) 404: the round's fixes, each on unless its bit asks for the old way: bit 0 the fill under roofs as 1.33
        // made it (else the soft cover under trees and roofs), bit 2 our clouds' shadows as 1.79.0 made them (else steady); 0 (an older plugin's)
        // leaves both on; an older add-on leaves these bytes alone
        // (plugin 1.188, add-on 1.174) bit 3 with bits 8-15: the cloud layer's share in this weather x 255 (our clouds' shade follows it)
        *(uint*)(ptr + AtmosLayout.GiFill.LfFlags) = lfFlags & 0xFF0Du;
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    public struct GiFillReading   // (plugin 1.20)
    {
        public uint Status, Missing;
        public uint Drawn, Seen, Why;   // the ambient pass's draws last frame (from 428)
        public float NearUsed;
        public uint PoolStatus, PoolCascades;   // (1.78 OV) 440, 444
        public float PoolNearM;                 // ... 448
        public uint LfStatus;                   // (1.79.1 LF) 452: bit 7 an add-on that knows it; the soft cover 0-3, the steady cloud shadows 8-12
    }

    // (plugin 1.20) the add-on's half, whole or not at all (false: an add-on older than 1.20 never writes it)
    public bool TryReadGiFill(out GiFillReading r)
    {
        r = default;
        if (ptr == null) return false;
        var seqPtr = (uint*)(ptr + AtmosLayout.GiFill.ASeq);
        for (var attempt = 0; attempt < 4; ++attempt)
        {
            var s1 = Volatile.Read(ref *seqPtr);
            if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
            Thread.MemoryBarrier();
            if (*(uint*)(ptr + AtmosLayout.GiFill.AVersion) != 1u) return false;
            r.Status = *(uint*)(ptr + AtmosLayout.GiFill.Status);
            var d = *(uint*)(ptr + AtmosLayout.GiFill.Draws);
            r.Drawn = d & 0xFFu; r.Seen = (d >> 8) & 0xFFu; r.Why = (d >> 16) & 0xFFu;
            r.NearUsed = *(float*)(ptr + AtmosLayout.GiFill.NearUsed);
            r.Missing = *(uint*)(ptr + AtmosLayout.GiFill.Missing);
            r.PoolStatus = *(uint*)(ptr + AtmosLayout.GiFill.PoolStatus);       // (1.78 OV)
            r.PoolCascades = *(uint*)(ptr + AtmosLayout.GiFill.PoolCascades);
            r.PoolNearM = *(float*)(ptr + AtmosLayout.GiFill.PoolNearM);
            r.LfStatus = *(uint*)(ptr + AtmosLayout.GiFill.LfStatus);           // (1.79.1 LF)
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) == s1) return s1 != 0;
        }
        return false;
    }

    // (plugin 1.48, add-on 1.48) the GI sees off screen: the world cache (bytes 3568-3647; the add-on's wcache.hpp Region). view: 0 off,
    // 1 the cache's light alone, 2 its cells
    public void PublishWorldGi(bool on, float strength, int cells, float reach, float cellPx, bool compare, int view, bool lamps = false)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.WorldGi.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)(ptr + AtmosLayout.WorldGi.Version) = 1;
        *(ulong*)(ptr + AtmosLayout.WorldGi.PluginTick) = (ulong)Environment.TickCount64;
        *(uint*)(ptr + AtmosLayout.WorldGi.Flags) = (on ? 1u : 0u) | (on && compare ? 2u : 0u) | (on && view == 1 ? 4u : 0u) | (on && view == 2 ? 8u : 0u)
            | (on && lamps ? 16u : 0u);   // (1.164) bit 4: the baked lamps light the cache (add-on 1.154)
        *(float*)(ptr + AtmosLayout.WorldGi.Strength) = float.IsFinite(strength) ? Math.Clamp(strength, 0f, 4f) : 1f;
        *(uint*)(ptr + AtmosLayout.WorldGi.Cells) = (uint)Math.Clamp(cells, 1024, 16384);
        *(float*)(ptr + AtmosLayout.WorldGi.Reach) = float.IsFinite(reach) ? Math.Clamp(reach, 8f, 60f) : 30f;
        *(float*)(ptr + AtmosLayout.WorldGi.CellPx) = float.IsFinite(cellPx) ? Math.Clamp(cellPx, 8f, 64f) : 24f;
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    public struct WorldGiReading   // (1.48)
    {
        public uint Status, Active, Listed, Updated, Rays, FromScreen, FromSeen, LitHere, Sky, Made, Full, Inside, Frames, Mb;
    }

    // (1.48) the add-on's half of the world cache's region (false: an add-on without it never writes it)
    public bool TryReadWorldGi(out WorldGiReading r)
    {
        r = default;
        if (ptr == null) return false;
        var seqPtr = (uint*)(ptr + AtmosLayout.WorldGi.ASeq);
        for (var attempt = 0; attempt < 4; ++attempt)
        {
            var s1 = Volatile.Read(ref *seqPtr);
            if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
            Thread.MemoryBarrier();
            r.Status = *(uint*)(ptr + AtmosLayout.WorldGi.Status);
            r.Active = *(uint*)(ptr + AtmosLayout.WorldGi.Active);
            r.Listed = *(uint*)(ptr + AtmosLayout.WorldGi.Listed);
            r.Updated = *(uint*)(ptr + AtmosLayout.WorldGi.Updated);
            r.Rays = *(uint*)(ptr + AtmosLayout.WorldGi.Rays);
            r.FromScreen = *(uint*)(ptr + AtmosLayout.WorldGi.FromScreen);
            r.FromSeen = *(uint*)(ptr + AtmosLayout.WorldGi.FromSeen);
            r.LitHere = *(uint*)(ptr + AtmosLayout.WorldGi.LitHere);
            r.Sky = *(uint*)(ptr + AtmosLayout.WorldGi.Sky);
            r.Made = *(uint*)(ptr + AtmosLayout.WorldGi.Made);
            r.Full = *(uint*)(ptr + AtmosLayout.WorldGi.Full);
            r.Inside = *(uint*)(ptr + AtmosLayout.WorldGi.Inside);
            r.Frames = *(uint*)(ptr + AtmosLayout.WorldGi.Frames);
            r.Mb = *(uint*)(ptr + AtmosLayout.WorldGi.Mb);
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) == s1) return s1 != 0 && (r.Status & 1u) != 0;
        }
        return false;
    }

    // (0.99.8, effects DoF) (plugin 0.98) effects keep their own depth in Lightwarden DoF: the switch for this frame
    public void PublishFxDepth(bool on)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.FxDof.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)(ptr + AtmosLayout.FxDof.Flags) = on ? 1u : 0u;
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    public struct FxDepthReading   // (0.99.8, effects DoF)
    {
        public uint Status, Drawn, Left, CpuMicroseconds;
    }

    // (0.99.8, effects DoF) the add-on's half (false: an add-on older than 0.99.8 never writes it)
    public bool TryReadFxDepth(out FxDepthReading r)
    {
        r = default;
        if (ptr == null) return false;
        r.Status = Volatile.Read(ref *(uint*)(ptr + AtmosLayout.FxDof.Status));
        var c = Volatile.Read(ref *(uint*)(ptr + AtmosLayout.FxDof.Counts));
        r.Drawn = c & 0xFFFu;
        r.Left = (c >> 12) & 0xFFu;
        r.CpuMicroseconds = c >> 20;
        return (r.Status & 1u) != 0;
    }

    // (plugin 1.17, add-on 1.17) video memory, bytes 2560-2623, written by the add-on (vram.hpp, must match) with its own sequence, once a
    // second: 2560 sequence (odd while written), 2564 version 1, 2568 status (bit 0 read in the last 3 s, 1 no DXGI 1.4 adapter, 2 the
    // query failed, 3 over Windows' budget now, 4 over it at some point in the last minute), 2572 reads, 2576 Windows' budget for the
    // game on the card (MB), 2580 the game's use of the card (MB), 2584 the most of it in the last 10 s (MB), 2588 the budget in system
    // memory (MB), 2592 the game's use of system memory for the GPU (MB: what didn't fit on the card, and Windows moved there), 2596 the
    // add-on's GetTickCount64 at the read (low 32 bits); 2600-2623 free.
    public struct VramReading
    {
        public uint Status, Reads, BudgetMb, UsageMb, PeakMb, SysBudgetMb, SysUsageMb, ReadTick;
        // read in the last 3 s (the add-on's GetTickCount64 and Environment.TickCount64 are the same clock)
        public bool Fresh => (Status & 1u) != 0 && unchecked((uint)Environment.TickCount64 - ReadTick) < 3000u;
    }

    public bool TryReadVram(out VramReading r)
    {
        r = default;
        if (ptr == null) return false;
        var seqPtr = (uint*)(ptr + AtmosLayout.Vram.Seq);
        for (var attempt = 0; attempt < 4; ++attempt)
        {
            var s1 = Volatile.Read(ref *seqPtr);
            if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
            Thread.MemoryBarrier();
            if (*(uint*)(ptr + AtmosLayout.Vram.Version) != 1u) return false;
            r.Status = *(uint*)(ptr + AtmosLayout.Vram.Status);
            r.Reads = *(uint*)(ptr + AtmosLayout.Vram.Reads);
            r.BudgetMb = *(uint*)(ptr + AtmosLayout.Vram.Budget);
            r.UsageMb = *(uint*)(ptr + AtmosLayout.Vram.Usage);
            r.PeakMb = *(uint*)(ptr + AtmosLayout.Vram.Peak);
            r.SysBudgetMb = *(uint*)(ptr + AtmosLayout.Vram.SysBudget);
            r.SysUsageMb = *(uint*)(ptr + AtmosLayout.Vram.SysUsage);
            r.ReadTick = *(uint*)(ptr + AtmosLayout.Vram.ReadTick);
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) == s1) return s1 != 0;
        }
        return false;
    }

    // (plugin 1.18, add-on 1.18) hair in the sun as a volume (research plan item 19: Karis 2016's hair shading, the parts the game leaves
    // out), bytes 2624-2687 (must match the add-on's transmission.hpp, HairSunRegion), with sequences of their own. The plugin's half:
    // 2624 sequence (odd while written), 2628 version 1, 2632 the plugin's tick (0 when it closed), 2640 flags (bit 0 soft light in hair,
    // 1 soft shadows inside hair, 2 deeper colour inside hair, 3 compare: the left half as before, 4 test view: hair's sunlight only),
    // 2644 the share of the game's hair light the soft light replaces (0-1), 2648 its brightness, 2652 card shape (0-1), 2656 light gets
    // through (m of hair, to 37 %), 2660 colour depth (m), 2664-2671 reserved. The add-on's half (2672-2687): 2672 sequence, 2676 status
    // (bit 0 an add-on that knows this region wrote it, 1 asked for, 2 the soft light drawn at the opaque sun pass last frame, 3 at the
    // semi-transparent block's (hair's soft edges), 4 the soft compare at the opaque block's character-map mask draw, 5 at the semi-transparent
    // block's, 6 the copy of the character map split in two last frame, 7 waiting: the sun pass came without a character map copy, 8 the second
    // copy couldn't be made, 9 no character-map mask draw by Lightwarden's soft shadows, 10 the soft light asked for but Lightwarden's pass
    // after the sun pass didn't run: its reason in the skin transmission's status), 2680 counts (bits 0-7 cut-out caster draws copied last
    // frame, 8-15 opaque ones, 16-23 mask draws with the soft compare, 24-31 sun passes with the soft light; each at most 255), 2684 the
    // first caster pixel shader of unknown kind last frame (copied as opaque; 0 none, 1 an unregistered one).
    // (plugin 1.40) hair's see-through shadows: flags bit 5 on, bit 6 its compare (left half a plain yes or no), 2664 its strength (0 when
    // off; an older plugin leaves 0 there). The add-on's status bits 13-24: 13 hair's shadow made from its targets last frame, 14 waiting,
    // 15 stopped by its guard, 16 its shaders or targets couldn't be made, 17-24 the hair caster draws kept out of the game's map.
    public void PublishHairSun(bool softLight, float share, float brightness, float shape, bool softShadows, float reachCm, bool depthColour,
        float depthCm, bool compare, bool test, bool opacity = false, float opacityStrength = 1f, bool opacityCompare = false, float wideStartCm = 0f, float wideDark = 0f)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.HairSun.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)(ptr + AtmosLayout.HairSun.Version) = 1;
        *(ulong*)(ptr + AtmosLayout.HairSun.PluginTick) = (ulong)Environment.TickCount64;
        *(uint*)(ptr + AtmosLayout.HairSun.Flags) = HairSunFlags(softLight, softShadows, depthColour, compare, test, opacity, opacityCompare);
        *(float*)(ptr + AtmosLayout.HairSun.OpStrength) = HairOpacityStrengthOf(opacity, opacityStrength);
        // (1.129, add-on 1.128) hair in the sun's wider maps: where its lookup starts (m, the fraction; 0 off) and how dark what is
        // nearer still shades it (the whole part / 100)
        *(float*)(ptr + AtmosLayout.HairSun.WideStart) = HairWideValue(wideStartCm, wideDark);
        *(float*)(ptr + AtmosLayout.HairSun.Share) = float.IsFinite(share) ? Math.Clamp(share, 0f, 1f) : 0.75f;
        *(float*)(ptr + AtmosLayout.HairSun.Brightness) = float.IsFinite(brightness) ? Math.Clamp(brightness, 0.05f, 4f) : 1.15f;
        *(float*)(ptr + AtmosLayout.HairSun.Shape) = float.IsFinite(shape) ? Math.Clamp(shape, 0f, 1f) : 0.33f;
        *(float*)(ptr + AtmosLayout.HairSun.Reach) = (float.IsFinite(reachCm) ? Math.Clamp(reachCm, 0.1f, 10f) : 1f) / 100f;
        *(float*)(ptr + AtmosLayout.HairSun.Depth) = (float.IsFinite(depthCm) ? Math.Clamp(depthCm, 0.1f, 20f) : 2f) / 100f;
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    // (1.21 water) Lightwarden's own water shaders and their upgrades (research plan item 16), bytes 2880-3135 (must match the add-on's
    // water_own.hpp, WaterOwnRegion), with sequences of their own. The plugin's half: 2880 sequence (odd while written), 2884 version 1,
    // 2888 the plugin's tick (0 when it closed), 2896 flags (bit 0 Lightwarden's own water shaders, 1 ripples and rain rings in the full
    // normal, 2 the sun's glint as GGX the sun's size, 3 refraction to the real depth, 4 absorption along the refracted path, 5 compare:
    // the left half the game's way), 2900 the ripples' strength in the normal (0-2), 2904 the glint's strength (0-4), 2908 the sun's radius
    // (degrees, 0.05-3), 2912 the refraction's search (m, 1-200), 2916 the clarity (the absorption's length x, 0.25-4), 2920-3007 reserved.
    // The add-on's half (3008-3135): 3008 sequence, 3012 status (bit 0 an add-on that knows this region wrote it, 1 asked for, 2 water drawn
    // with Lightwarden's last frame, 3 a water draw kept the game's shader, 4 a variant failed to compile (see ReShade.log), 5 the upgrades'
    // variant drawn, 6 with the ripples, 7 the ripples asked for but not running), 3016 counts (bits 0-15 water draws drawn with
    // Lightwarden's last frame, 16-31 kept as the game's), 3020 the add-on's CPU time in them (microseconds), 3024 eight water shaders
    // seen last frame (CRC, 0 none), 3056 each one's counts (bits 0-11 drawn with Lightwarden's, 12-23 kept, 24-31 why kept: 1 a shader
    // Lightwarden doesn't know, 2 its variant failed, 3 another thread's context, 4 an indirect draw, 5 no device), 3088 frames with water
    // drawn with Lightwarden's (a running count).
    // (1.83 W1) waveBits: the water's stage 1 in the same flags word (bit 8 the waves by weather and wind, 9 our finer layer, 10 the game's
    // wave layers slide with the wind, 11 the game's wave texture turned down, 12 the plugin's wind direction always); their values go
    // first with PublishWaterWaves (2980-3003), so a read between the two never sees a switch without its values
    public void PublishWaterOwn(bool on, bool ripples, float rippleStrength, bool glint, float glintStrength, float sunDeg, bool refract,
        float depthMax, bool absorb, float clarity, bool compare, bool caustics = false, float causticsStrength = 1f, float causticsDepth = 1f,
        bool dive = false, float diveStrength = 1f, uint waveBits = 0u)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.WaterOwn.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)(ptr + AtmosLayout.WaterOwn.Version) = 1;
        *(ulong*)(ptr + AtmosLayout.WaterOwn.PluginTick) = (ulong)Environment.TickCount64;
        *(uint*)(ptr + AtmosLayout.WaterOwn.Flags) = (on ? 1u : 0u) | (on && ripples ? 2u : 0u) | (on && glint ? 4u : 0u) | (on && refract ? 8u : 0u)
            | (on && absorb ? 16u : 0u) | (on && compare ? 32u : 0u) | (on && caustics ? 64u : 0u)   // (1.44: bit 6 the caustics from the waves)
            | (on && dive ? 128u : 0u)   // (1.46: bit 7 the caustics from the waves under water)
            | (on ? waveBits & 0xFFFFFF00u : 0u);   // ((1.112 WS2) bits 24-27 too: the water's second stage)   // ((1.87) bit 15 too: the simulated sea; (1.90) bit 16 the rivers on it, 17-23 their size x 32)
            //   // ((1.86.2) bit 14 too: also where the game marks the water as still)
            //   // (1.83 W1: bits 8-12, the water's stage 1; (1.86.1) bit 13, the waves move the surface: 1.86.0's
                                                // mask of 0x1F00 dropped it, so the add-on never saw the box ticked)
        *(float*)(ptr + AtmosLayout.WaterOwn.DiveStrength) = float.IsFinite(diveStrength) ? Math.Clamp(diveStrength, 0f, 4f) : 1f;   // (1.46)
        *(float*)(ptr + AtmosLayout.WaterOwn.CausticsStrength) = float.IsFinite(causticsStrength) ? Math.Clamp(causticsStrength, 0f, 4f) : 1f;
        *(float*)(ptr + AtmosLayout.WaterOwn.CausticsDepth) = float.IsFinite(causticsDepth) ? Math.Clamp(causticsDepth, 0.25f, 4f) : 1f;
        *(float*)(ptr + AtmosLayout.WaterOwn.RippleStrength) = float.IsFinite(rippleStrength) ? Math.Clamp(rippleStrength, 0f, 2f) : 1f;
        *(float*)(ptr + AtmosLayout.WaterOwn.GlintStrength) = float.IsFinite(glintStrength) ? Math.Clamp(glintStrength, 0f, 4f) : 1f;
        *(float*)(ptr + AtmosLayout.WaterOwn.SunDeg) = float.IsFinite(sunDeg) ? Math.Clamp(sunDeg, 0.05f, 3f) : 0.27f;
        *(float*)(ptr + AtmosLayout.WaterOwn.DepthMax) = float.IsFinite(depthMax) ? Math.Clamp(depthMax, 1f, 200f) : 30f;
        *(float*)(ptr + AtmosLayout.WaterOwn.Clarity) = float.IsFinite(clarity) ? Math.Clamp(clarity, 0.25f, 4f) : 1f;
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    // (1.48) volumetric clouds, bytes 3760-3951 (must match the add-on's clouds.hpp, Region), with sequences of their own. The plugin's
    // half: 3760 sequence (odd while written), 3764 version 1, 3768 the plugin's tick (0 when it closed), 3776 flags (bit 0 on: the
    // option, Lightwarden, the zone and the weather on the list; 1 hide the game's clouds, 2 every pixel marched each frame, 3 the debug
    // view), 3780 the cover (0-1), 3784 the base (m), 3788 the thickness (m), 3792 the wind (m/s), 3796 its direction (degrees), 3800
    // the density x, 3804 the sun x, 3808 the sky x, 3812 the farthest distance marched (m), 3816 the fade into the sky (m), 3820 the
    // shapes' size (m), 3824 the forward glow, 3828 the steps. The add-on's half (3856-3951): 3856 sequence, 3860 status, 3864 counts,
    // 3868 CPU time (us), 3872 frames drawn, 3876 the march's size.
    // (1.56 C) measure: bit 4 of the flags, "read the game's own cloud cover" (CloudCover.cs), whatever "on" says.
    // (1.57 K) k: the second round (flags bits 5 "Cloud types per weather", 6 "High thin clouds", 7 "Banks and gaps"; only with "on"), and
    // 3832 the type, 3836 how ragged, 3840 the high clouds' cover, 3844 their height (m), 3848 the banks' strength, 3852 towers far off.
    // (The profile's base, thickness and wind go in the fields above.) A 1.56 add-on ignores the bits and the bytes.
    public readonly record struct CloudsK(bool Types, bool Cirrus, bool Banks, float Type, float Ragged, float CirrusCover, float CirrusHeightM,
        float BanksAmount, float Towers);
    // (1.58 S) s: the third round (flags bits 8 "Moonlight on the clouds", 9 "Our clouds' shadows on the ground"; only with "on"), and 2688
    // the moon's strength, 2692 the night's weight now, 2696 the moon's light x, 2700 the floor x, 2704 the shadows' strength, 2708 their
    // steps, 2712 their longest path (m). Written only while one of them is on (a 1.57 add-on ignores the bits; the bytes are free there).
    public readonly record struct CloudsS(bool Moon, bool Shadows, float MoonStrength, float Night, float ShadowStrength, uint BreaksWord = 0u, uint RaysWord = 0u);   // ((1.153) bits 8-23)
    /// <summary>(1.103) "Middle clouds": altocumulus', altostratus', cirrocumulus' covers (0..1) and the middle layer's height (m).</summary>
    public readonly record struct CloudsMid(float Ac, float As, float Cc, float HeightM);
    /// <summary>(1.102) "Massive clouds in the sky zones": a cell's chance of a tower (0..1), their height and base (m).</summary>
    public readonly record struct TowersSky(float Amount, float HeightM, float BaseM);

    public void PublishClouds(bool on, bool hide, bool every, bool debug, float cover, float baseM, float thicknessM, float speed, float windDeg,
        float density, float sun, float sky, float fadeM, int steps, bool measure = false, CloudsK k = default, CloudsS s = default, bool mirror = false,
        bool cirrusReal = false, bool cirrusCompare = false, TowersSky? towers = null, bool towersCompare = false, CloudsMid? mid = null,
        bool midCompare = false, uint sunMoonBits = 0u)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.Clouds.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        static float F(float v, float lo, float hi, float def) => float.IsFinite(v) ? Math.Clamp(v, lo, hi) : def;
        *(uint*)(ptr + AtmosLayout.Clouds.Version) = 1;
        *(ulong*)(ptr + AtmosLayout.Clouds.PluginTick) = (ulong)Environment.TickCount64;
        *(uint*)(ptr + AtmosLayout.Clouds.Flags) = (on ? 1u : 0u) | (on && hide ? 2u : 0u) | (on && every ? 4u : 0u) | (on && debug ? 8u : 0u)
            | (measure ? CloudCover.FlagRead : 0u)   // (1.56 C)
            | (on && k.Types ? 32u : 0u) | (on && k.Cirrus ? 64u : 0u) | (on && k.Banks ? 128u : 0u)   // (1.57 K)
            | (on && s.Moon ? 256u : 0u) | (on && s.Shadows ? 512u : 0u)   // (1.58 S)
            | (on && mirror ? 1024u : 0u)   // (1.84 MC) bit 10: ours in the water's mirror too (an older add-on ignores it)
            | (on && k.Cirrus && cirrusReal ? 2048u : 0u) | (on && k.Cirrus && cirrusReal && cirrusCompare ? 4096u : 0u)   // (1.98) bits 11, 12: the
                                                                                                                     // realistic cirrus, its compare
            | (on && towers != null ? 8192u : 0u) | (on && towers != null && towersCompare ? 16384u : 0u)   // (1.102) bits 13, 14: the massive clouds
            | (on && mid != null ? 32768u : 0u) | (on && mid != null && midCompare ? 65536u : 0u)   // (1.103) bits 15, 16: the middle clouds
            | (sunMoonBits & 0xFFFE0000u);   // ((1.163) bits 22, 23: light inside the clouds, cloud shapes)   // (1.111) bits 17, 18, 24-31: the sun and moon through gaps (whatever "on" says; SunMoonGaps.cs); (1.153) 19, 20: the breaks
        // ((1.103) their word, 4028 (the weather layers' spare, written here in the clouds' sequence): covers / 255 in bits 0-23, height x 50 m)
        if (mid is { } md)
            *(uint*)(ptr + AtmosLayout.WeatherLayers.CloudsMid) = (uint)Math.Clamp(MathF.Round(F(md.Ac, 0f, 1f, 0f) * 255f), 0f, 255f)
                | ((uint)Math.Clamp(MathF.Round(F(md.As, 0f, 1f, 0f) * 255f), 0f, 255f) << 8)
                | ((uint)Math.Clamp(MathF.Round(F(md.Cc, 0f, 1f, 0f) * 255f), 0f, 255f) << 16)
                | ((uint)Math.Clamp(MathF.Round(F(md.HeightM, 1500f, 9000f, 4500f) / 50f), 0f, 255f) << 24);
        *(float*)(ptr + AtmosLayout.Clouds.Cover) = F(cover, 0f, 1f, 0.5f);
        *(float*)(ptr + AtmosLayout.Clouds.Base) = F(baseM, -500f, 10000f, 1500f);
        *(float*)(ptr + AtmosLayout.Clouds.Thickness) = F(thicknessM, 100f, 8000f, 1500f);
        *(float*)(ptr + AtmosLayout.Clouds.Speed) = F(speed, 0f, 100f, 12f);
        *(float*)(ptr + AtmosLayout.Clouds.WindDeg) = F(windDeg, -360f, 360f, 30f);
        *(float*)(ptr + AtmosLayout.Clouds.Density) = F(density, 0.25f, 4f, 1f);
        *(float*)(ptr + AtmosLayout.Clouds.Sun) = F(sun, 0f, 4f, 1f);
        *(float*)(ptr + AtmosLayout.Clouds.Sky) = F(sky, 0f, 4f, 1f);
        *(float*)(ptr + AtmosLayout.Clouds.Reach) = 60000f;
        *(float*)(ptr + AtmosLayout.Clouds.Fade) = F(fadeM, 1000f, 200000f, 30000f);
        *(float*)(ptr + AtmosLayout.Clouds.Size) = 3500f;
        *(float*)(ptr + AtmosLayout.Clouds.Glow) = 0.6f;
        // ((1.102) bits 8-31 the massive clouds': a cell's chance (/ 255), their height (x 50 m), their base (x 25 m below the world's 0))
        var tw = towers ?? default;
        var twBits = towers == null ? 0u : ((uint)Math.Clamp(MathF.Round(F(tw.Amount, 0f, 1f, 0.5f) * 255f), 0f, 255f) << 8)
            | ((uint)Math.Clamp(MathF.Round(F(tw.HeightM, 2000f, 12750f, 11000f) / 50f), 0f, 255f) << 16)
            | ((uint)Math.Clamp(MathF.Round(-F(tw.BaseM, -6375f, 0f, -1500f) / 25f), 0f, 255f) << 24);
        *(uint*)(ptr + AtmosLayout.Clouds.Steps) = (uint)Math.Clamp(steps, 16, 128) | twBits;
        *(float*)(ptr + AtmosLayout.Clouds.KType) = F(k.Type, 0f, 1f, 0.5f);   // (1.57 K)
        *(float*)(ptr + AtmosLayout.Clouds.KRagged) = F(k.Ragged, 0f, 1f, 0.35f);
        *(float*)(ptr + AtmosLayout.Clouds.KCirrus) = F(k.CirrusCover, 0f, 1f, 0f);
        *(float*)(ptr + AtmosLayout.Clouds.KCirrusH) = F(k.CirrusHeightM, 2000f, 20000f, 9000f);
        *(float*)(ptr + AtmosLayout.Clouds.KBanks) = F(k.BanksAmount, 0f, 1f, 0f);
        *(float*)(ptr + AtmosLayout.Clouds.KTowers) = F(k.Towers, 0f, 1f, 0f);
        if (on && (s.Moon || s.Shadows))   // (1.58 S)
        {
            *(float*)(ptr + AtmosLayout.CloudsS.Moon) = F(s.MoonStrength, 0f, 2f, 1f);
            *(float*)(ptr + AtmosLayout.CloudsS.Night) = F(s.Night, 0f, 1f, 0f);
            *(float*)(ptr + AtmosLayout.CloudsS.MoonLight) = 2f;
            *(float*)(ptr + AtmosLayout.CloudsS.MoonFloor) = 0.35f;
            *(float*)(ptr + AtmosLayout.CloudsS.Shadow) = F(s.ShadowStrength, 0f, 1f, 1f);
            *(uint*)(ptr + AtmosLayout.CloudsS.ShadowSteps) = 24u | (s.Shadows ? s.BreaksWord & 0xFFFFFF00u : 0u);   // ((1.153) the breaks' light and edge; (1.155) their shadows' softness: SunBreaks.cs)
            *(float*)(ptr + AtmosLayout.CloudsS.ShadowReach) = 12000f;
        }
        // (1.158, add-on 1.152) the god rays: a plain word (the add-on reads it whole; SunBreaks.cs GodRaysWord)
        *(uint*)(ptr + AtmosLayout.CloudsS.Rays) = (s.Shadows ? s.RaysWord & 0x3FFFFFu : 0u) | (s.RaysWord & 0xFFC00000u);   // ((1.163) 22-31: the clouds' two strengths)
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    public struct CloudsReading { public uint Status, Counts, CpuUs, Frames, Half; public float GpuMs; public uint SStatus, SShadowTexels; }   // (1.49: GpuMs)   // (1.48)   // ((1.58 S) SStatus, SShadowTexels: 2740, 2744)

    // (1.48) the add-on's half of the clouds' region, whole or not at all (false: an add-on without them never writes it)
    public bool TryReadClouds(out CloudsReading r)
    {
        r = default;
        if (ptr == null) return false;
        var seqPtr = (uint*)(ptr + AtmosLayout.Clouds.ASeq);
        for (var attempt = 0; attempt < 4; ++attempt)
        {
            var s1 = Volatile.Read(ref *seqPtr);
            if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
            Thread.MemoryBarrier();
            var st = *(uint*)(ptr + AtmosLayout.Clouds.Status);
            var counts = *(uint*)(ptr + AtmosLayout.Clouds.Counts);
            var cpu = *(uint*)(ptr + AtmosLayout.Clouds.CpuUs);
            var frames = *(uint*)(ptr + AtmosLayout.Clouds.Frames);
            var half = *(uint*)(ptr + AtmosLayout.Clouds.Half);
            var gms = *(float*)(ptr + AtmosLayout.Clouds.GpuMs);   // (1.49; 0 from 1.48.0's add-on)
            var sst = *(uint*)(ptr + AtmosLayout.CloudsS.AStatus);   // (1.58 S; 0 from older add-ons: the bytes were free)
            var sst2 = *(uint*)(ptr + AtmosLayout.CloudsS.AShadowTexels);
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) != s1) continue;
            r.Status = st; r.Counts = counts; r.CpuUs = cpu; r.Frames = frames; r.Half = half; r.GpuMs = gms;
            r.SStatus = sst; r.SShadowTexels = sst2;   // (1.58 S)
            return s1 != 0 && (st & 1u) != 0;
        }
        return false;
    }

    // (1.56 C) the game's own cloud cover, bytes 3884-3951 of the add-on's half (clouds.hpp Region cov_*; CloudCover.Decode reads them),
    // copied whole under the add-on's sequence with its status word. False: not read (no memory, or written during every attempt).
    public bool TryReadCloudCover(byte[] dst, out uint status)
    {
        status = 0;
        if (ptr == null || dst == null || dst.Length < CloudCover.Bytes) return false;
        var seqPtr = (uint*)(ptr + AtmosLayout.Clouds.ASeq);
        for (var attempt = 0; attempt < 4; ++attempt)
        {
            var s1 = Volatile.Read(ref *seqPtr);
            if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
            Thread.MemoryBarrier();
            var st = *(uint*)(ptr + AtmosLayout.Clouds.Status);
            new ReadOnlySpan<byte>(ptr + AtmosLayout.Clouds.CovSeq, CloudCover.Bytes).CopyTo(dst);
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) != s1) continue;
            status = st;
            return s1 != 0 && (st & 1u) != 0;
        }
        return false;
    }

    // (1.50) the weather's layers round the player, bytes 3952-4095 (must match the add-on's wlayer.hpp, Region), with sequences of
    // their own. The plugin's half: 3952 sequence (odd while written), 3956 version 1, 3960 the plugin's tick, 3968 flags (bit 0 on),
    // 3972 how many pairs follow, 3976 six pixel shaders (CRC-32), 4000 their six index counts. The add-on's half: 4032 sequence,
    // 4036 status (bit 0 knows, 1 asked, 2 the layers' place seen last frame; bits 8-15 the pairs set, 16-31 draws left out), 4040
    // last frame's six pixel shaders, 4064 their index counts.
    public const int WeatherLayersMax = 6;
    // (1.62 W) wind: the wind when flying (the add-on's wind.hpp), 4024: bit 0 leave it out, bit 1 kind 1 (0xEC383050), bit 2 kind 2
    // (0x5583DC72); 0 off (the bytes an older plugin leaves). Written under this region's sequence with the rest of the plugin's half.
    public void PublishWeatherLayers(bool on, IReadOnlyList<ulong> hidden, uint wind = 0)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.WeatherLayers.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)(ptr + AtmosLayout.WeatherLayers.Version) = 1;
        *(ulong*)(ptr + AtmosLayout.WeatherLayers.PluginTick) = (ulong)Environment.TickCount64;
        *(uint*)(ptr + AtmosLayout.WeatherLayers.Flags) = on ? 1u : 0u;
        var n = on && hidden != null ? Math.Min(hidden.Count, WeatherLayersMax) : 0;
        *(uint*)(ptr + AtmosLayout.WeatherLayers.Count) = (uint)n;
        for (var i = 0; i < WeatherLayersMax; ++i)
        {
            var v = i < n ? hidden![i] : 0ul;
            *(uint*)(ptr + (AtmosLayout.WeatherLayers.HidePs + 4 * i)) = (uint)(v >> 32);
            *(uint*)(ptr + (AtmosLayout.WeatherLayers.HideIdx + 4 * i)) = (uint)(v & 0xFFFFFFFFul);
        }
        *(uint*)(ptr + AtmosLayout.WeatherLayers.WindFlags) = wind;   // (1.62 W)
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    public struct WeatherLayersReading { public uint Status; public ulong[] Seen; public uint WindStatus; public uint WindLeft; }   // ((1.62 W) wind)

    // (1.50) the add-on's half of the weather layers' region, whole or not at all (false: an add-on without it never writes it)
    public bool TryReadWeatherLayers(out WeatherLayersReading r)
    {
        r = default;
        r.Seen = Array.Empty<ulong>();
        if (ptr == null) return false;
        var seqPtr = (uint*)(ptr + AtmosLayout.WeatherLayers.ASeq);
        var ps = stackalloc uint[WeatherLayersMax];
        var idx = stackalloc uint[WeatherLayersMax];
        for (var attempt = 0; attempt < 4; ++attempt)
        {
            var s1 = Volatile.Read(ref *seqPtr);
            if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
            Thread.MemoryBarrier();
            var st = *(uint*)(ptr + AtmosLayout.WeatherLayers.Status);
            var wst = *(uint*)(ptr + AtmosLayout.WeatherLayers.WindStatus);   // (1.62 W)
            var wleft = *(uint*)(ptr + AtmosLayout.WeatherLayers.WindLeft);   // (1.62 W)
            for (var i = 0; i < WeatherLayersMax; ++i)
            {
                ps[i] = *(uint*)(ptr + (AtmosLayout.WeatherLayers.SeenPs + 4 * i));
                idx[i] = *(uint*)(ptr + (AtmosLayout.WeatherLayers.SeenIdx + 4 * i));
            }
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) != s1) continue;
            r.Status = st;
            r.WindStatus = wst; r.WindLeft = wleft;   // (1.62 W)
            var n = (int)Math.Min((st >> 8) & 0xFFu, (uint)WeatherLayersMax);
            r.Seen = new ulong[n];
            for (var i = 0; i < n; ++i) r.Seen[i] = ((ulong)ps[i] << 32) | idx[i];
            return s1 != 0 && (st & 1u) != 0;
        }
        return false;
    }

    // (1.52) the character budget (CharaBudget.cs; the add-on's chara_budget.hpp), in the lamps' bake region's spare bytes under its own
    // sequence. The plugin's (1588-1791): 1588 sequence (odd while written; written every frame update: unchanged for 3 s, the add-on
    // takes the plugin as gone), 1592 flags (bit 0 a budget asked for, 1 applied now, 2 entry 0 is the player), 1596 how many listed,
    // 1600 the zone's count, 1604 the radius across (m), 1608 twelve positions (x y z), 1752 each one's extra radius (decimetres, four to
    // a word). The add-on's (1852-1919): 1852 sequence, 1856 status, 1860 matched (bits), 1864 given (4), 1880 left out (4), 1896 unknown,
    // 1900 buffers watched, 1904 their writes read, 1908 the nearest draw from the player (across, m; -1 none), 1912 ... up, 1916 the
    // self-check's runs (passed: bits 0-15, failed: 16-31).
    public const int CharaBudgetMax = 12;
    public void PublishCharaBudget(bool asked, bool apply, bool player, int count, uint epoch, float radius, ReadOnlySpan<Vector3> pos,
        ReadOnlySpan<float> slack, bool mirror = false,   // ((1.54 M) mirror: bit 3, characters outside the budget left out of the planar mirror)
        // (plugin 1.105, add-on 1.104) limits: bit 4, a limit per feature (0 everyone; bits 8-11 gear reflections', 12-15 real thickness's) and,
        // in the six spare words after the extra radii, each entry's rank and size (a byte: the rank low, the size in metres high) and its tag
        bool limits = false, int limGear = 0, int limThick = 0, ReadOnlySpan<byte> rank = default, ReadOnlySpan<byte> size = default, ReadOnlySpan<byte> tag = default)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.LampBake.CbSeq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        var n = Math.Clamp(count, 0, Math.Min(CharaBudgetMax, Math.Min(pos.Length, slack.Length)));
        limits = limits && rank.Length >= n && size.Length >= n && tag.Length >= n;
        *(uint*)(ptr + AtmosLayout.LampBake.CbFlags) = (asked ? 1u : 0u) | (apply ? 2u : 0u) | (player && n > 0 ? 4u : 0u) | (mirror ? 8u : 0u)   // ((1.54 M) bit 3)
            | (limits ? 16u | ((uint)Math.Clamp(limGear, 0, CharaBudgetMax) << 8) | ((uint)Math.Clamp(limThick, 0, CharaBudgetMax) << 12) : 0u);
        *(uint*)(ptr + AtmosLayout.LampBake.CbCount) = (uint)n;
        *(uint*)(ptr + AtmosLayout.LampBake.CbEpoch) = epoch;
        *(float*)(ptr + AtmosLayout.LampBake.CbRadius) = float.IsFinite(radius) ? Math.Clamp(radius, 0.25f, 10f) : 1.5f;
        var packed = stackalloc uint[3];
        var more = stackalloc uint[6];
        for (var w = 0; w < 3; ++w) packed[w] = 0u;
        for (var w = 0; w < 6; ++w) more[w] = 0u;
        var xyz = stackalloc float[3 * CharaBudgetMax];
        for (var i = 0; i < CharaBudgetMax; ++i)
        {
            var v = i < n ? pos[i] : Vector3.Zero;
            xyz[3 * i] = v.X; xyz[3 * i + 1] = v.Y; xyz[3 * i + 2] = v.Z;
            var dm = i < n && float.IsFinite(slack[i]) ? (uint)Math.Clamp((int)MathF.Round(slack[i] * 10f), 0, 255) : 0u;
            packed[i / 4] |= dm << (8 * (i % 4));
            if (limits && i < n)
            {
                more[i / 4] |= (((uint)rank[i] & 0xFu) | (((uint)Math.Min((int)size[i], 15)) << 4)) << (8 * (i % 4));
                more[3 + i / 4] |= (uint)tag[i] << (8 * (i % 4));
            }
        }
        for (var j = 0; j < 3 * CharaBudgetMax; ++j) *(float*)(ptr + (AtmosLayout.LampBake.CbPos + 4 * j)) = xyz[j];
        for (var w = 0; w < 3; ++w) *(uint*)(ptr + (AtmosLayout.LampBake.CbSlack + 4 * w)) = packed[w];
        for (var w = 0; w < 6; ++w) *(uint*)(ptr + (AtmosLayout.LampBake.ReservedP + 4 * w)) = more[w];
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    public struct CharaBudgetReading
    {
        public uint Status, Matched, Unknown, Buffers, Reads, Check;
        public uint[] Given, Left;
        public float PlayerDist, PlayerDy;
    }

    // (1.52) the add-on's half of the character budget, whole or not at all (false: an add-on without it never writes it)
    public bool TryReadCharaBudget(out CharaBudgetReading r)
    {
        r = default;
        r.Given = new uint[4]; r.Left = new uint[4];
        if (ptr == null) return false;
        var seqPtr = (uint*)(ptr + AtmosLayout.LampBake.CbASeq);
        for (var attempt = 0; attempt < 4; ++attempt)
        {
            var s1 = Volatile.Read(ref *seqPtr);
            if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
            Thread.MemoryBarrier();
            r.Status = *(uint*)(ptr + AtmosLayout.LampBake.CbStatus);
            r.Matched = *(uint*)(ptr + AtmosLayout.LampBake.CbMatched);
            for (var i = 0; i < 4; ++i)
            {
                r.Given[i] = *(uint*)(ptr + (AtmosLayout.LampBake.CbGiven + 4 * i));
                r.Left[i] = *(uint*)(ptr + (AtmosLayout.LampBake.CbLeft + 4 * i));
            }
            r.Unknown = *(uint*)(ptr + AtmosLayout.LampBake.CbUnknown);
            r.Buffers = *(uint*)(ptr + AtmosLayout.LampBake.CbBuffers);
            r.Reads = *(uint*)(ptr + AtmosLayout.LampBake.CbReads);
            r.PlayerDist = *(float*)(ptr + AtmosLayout.LampBake.CbPlayerDist);
            r.PlayerDy = *(float*)(ptr + AtmosLayout.LampBake.CbPlayerDy);
            r.Check = *(uint*)(ptr + AtmosLayout.LampBake.CbCheck);
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) != s1) continue;
            return s1 != 0 && (r.Status & 1u) != 0;
        }
        return false;
    }

    // (1.48) cinematic water: its switches and values in the water region's plugin half (2932-2979), under the same sequence
    public void PublishWaterCine(uint flags, float shaftStrength, float shaftReach, float shaftSteps, float shaftWidth, float sparkleStrength,
        float sparkleSize, float detailStrength, float richness, float clarity, float crispPower, float fringe)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.WaterOwn.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        static float C(float v, float lo, float hi, float d) => float.IsFinite(v) ? Math.Clamp(v, lo, hi) : d;
        *(uint*)(ptr + AtmosLayout.WaterOwn.CineFlags) = flags;   // ((1.97) bits 5-15: under water's two options; (1.112 WS2) 16-31 the water's second stage's strengths)
        *(float*)(ptr + AtmosLayout.WaterOwn.ShaftStrength) = C(shaftStrength, 0f, 10f, 4f);
        *(float*)(ptr + AtmosLayout.WaterOwn.ShaftReach) = C(shaftReach, 10f, 300f, 80f);
        *(float*)(ptr + AtmosLayout.WaterOwn.ShaftSteps) = C(shaftSteps, 8f, 96f, 32f);
        *(float*)(ptr + AtmosLayout.WaterOwn.ShaftWidth) = C(shaftWidth, 1f, 10f, 4f);
        *(float*)(ptr + AtmosLayout.WaterOwn.SparkleStrength) = C(sparkleStrength, 0f, 10f, 3f);
        *(float*)(ptr + AtmosLayout.WaterOwn.SparkleSize) = C(sparkleSize, 0.25f, 4f, 1f);
        *(float*)(ptr + AtmosLayout.WaterOwn.DetailStrength) = C(detailStrength, 0f, 3f, 1f);
        *(float*)(ptr + AtmosLayout.WaterOwn.Richness) = C(richness, 0f, 2f, 0.6f);
        *(float*)(ptr + AtmosLayout.WaterOwn.CineClarity) = C(clarity, 0f, 1f, 0.5f);
        *(float*)(ptr + AtmosLayout.WaterOwn.CrispPower) = C(crispPower, 1f, 6f, 2f);
        *(float*)(ptr + AtmosLayout.WaterOwn.Fringe) = C(fringe, 0f, 3f, 1f);
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    // (1.83 W1) the water, stage 1: the waves' values (bytes 2980-3003, under the water region's sequence): the level now (the weather's,
    // eased), x their height, the choppiness, the game's own wave texture's share, our finer layer's strength, the plugin's wind direction
    // (degrees: 0 north, 90 east; the fog's own wind's), which the add-on uses where it hasn't seen the game's or with flags bit 12
    // (1.91 W3) the simulated sea's foam and the light through its crests: 3224-3235 (the mirror region's spare; plain words the add-on
    // reads with the water's own settings; 0: off)
    public void PublishWaterW3(float foam, float amount, float crest)
    {
        if (!Ensure()) return;
        *(float*)(ptr + AtmosLayout.Mirror.W3Foam) = float.IsFinite(foam) ? Math.Clamp(foam, 0f, 1f) : 0f;
        *(float*)(ptr + AtmosLayout.Mirror.W3FoamAmount) = float.IsFinite(amount) ? Math.Clamp(amount, 0f, 1f) : 0.5f;
        *(float*)(ptr + AtmosLayout.Mirror.W3Crest) = float.IsFinite(crest) ? Math.Clamp(crest, 0f, 2f) : 0f;
    }
    public void PublishWaterWaves(float level, float height, float chop, float gameWaves, float fineStrength, float windDeg, float tessDensity = 4f)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.WaterOwn.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        static float C(float v, float lo, float hi, float d) => float.IsFinite(v) ? Math.Clamp(v, lo, hi) : d;
        *(float*)(ptr + AtmosLayout.WaterOwn.WaveLevel) = C(level, 0f, 1f, 0f);
        *(float*)(ptr + AtmosLayout.WaterOwn.WaveHeight) = C(height, 0f, 3f, 1f);
        *(float*)(ptr + AtmosLayout.WaterOwn.WaveChop) = C(chop, 0f, 1f, 0.5f);
        *(float*)(ptr + AtmosLayout.WaterOwn.GameWaves) = C(gameWaves, 0f, 1f, 1f);
        *(float*)(ptr + AtmosLayout.WaterOwn.FineStrength) = C(fineStrength, 0f, 3f, 1f);
        *(float*)(ptr + AtmosLayout.WaterOwn.WindDeg) = C(windDeg, -720f, 720f, 270f);
        *(float*)(ptr + AtmosLayout.WaterOwn.TessDensity) = C(tessDensity, 1f, 8f, 4f);   // (1.86 W2)
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    public struct WaterOwnReading   // (1.21 water)
    {
        public uint Status, Drawn, Kept, CpuUs, Frames;
        public uint[] Crc, Info;
        public uint DiveStatus, DiveCounts, DiveCpuUs;   // (1.46) the caustics under water (0 from an older add-on)
        public uint CineStatus, CineCpuUs;   // (1.48) cinematic water's shafts (0 from an older add-on)
        public uint WaveStatus, WaveDraws;   // (1.83 W1) the waves (0 from an older add-on): status bits, water draws with the waves' build
        public float WaveWindDeg, WaveWindLen, WaveLevelUsed;   // (1.83 W1) the wind's direction in use, the game's sway length read, the level drawn
        public uint TessStatus;   // (1.86 W2) the waves move the surface (0 from an older add-on)
        public bool OceanRan => (WaveStatus & 256u) != 0;      // (1.87 OC) the simulated sea ran last frame
        public bool OceanFailed => (WaveStatus & 512u) != 0;   //   asked for and not run
        public bool RiverOceanRan => (WaveStatus & 2048u) != 0;   // (1.90) the rivers read the simulated field last frame
        public bool FlowOn => (WaveStatus & 16384u) != 0;        // (1.112 WS2) the rivers' flow in last frame's constants
        public bool ParallaxOn => (WaveStatus & 32768u) != 0;    //   water parallax
        public bool Stage2Fix => (Status & 0x8000u) != 0;       // (1.112.1) the add-on is 1.111.1 or later (the views, the foam on the flow, parallax to 8)
        public float OceanHeightM => (WaveStatus >> 16) / 100f;   //   its significant height (m)
    }

    // (1.21 water) the add-on's half of the water's own shaders' region, whole or not at all (false: an add-on without it never writes it)
    public bool TryReadWaterOwn(out WaterOwnReading r)
    {
        r = default;
        if (ptr == null) return false;
        var seqPtr = (uint*)(ptr + AtmosLayout.WaterOwn.ASeq);
        for (var attempt = 0; attempt < 4; ++attempt)
        {
            var s1 = Volatile.Read(ref *seqPtr);
            if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
            Thread.MemoryBarrier();
            var st = *(uint*)(ptr + AtmosLayout.WaterOwn.Status);
            var counts = *(uint*)(ptr + AtmosLayout.WaterOwn.Counts);
            var cpu = *(uint*)(ptr + AtmosLayout.WaterOwn.CpuUs);
            var dst = *(uint*)(ptr + AtmosLayout.WaterOwn.DiveStatus);   // (1.46)
            var dcn = *(uint*)(ptr + AtmosLayout.WaterOwn.DiveCounts);
            var dcu = *(uint*)(ptr + AtmosLayout.WaterOwn.DiveCpuUs);
            var cst = *(uint*)(ptr + AtmosLayout.WaterOwn.CineStatus);   // (1.48)
            var ccu = *(uint*)(ptr + AtmosLayout.WaterOwn.CineCpuUs);
            var wst = *(uint*)(ptr + AtmosLayout.WaterOwn.WaveStatus);   // (1.83 W1)
            var wdr = *(uint*)(ptr + AtmosLayout.WaterOwn.WaveDraws);
            var wdg = *(float*)(ptr + AtmosLayout.WaterOwn.WaveWindDeg);
            var wln = *(float*)(ptr + AtmosLayout.WaterOwn.WaveWindLen);
            var wlv = *(float*)(ptr + AtmosLayout.WaterOwn.WaveLevelUsed);
            var tst = *(uint*)(ptr + AtmosLayout.WaterOwn.TessStatus);   // (1.86 W2)
            var crc = new uint[8]; var info = new uint[8];
            for (var i = 0; i < 8; ++i) { crc[i] = *(uint*)(ptr + AtmosLayout.WaterOwn.Crc + 4 * i); info[i] = *(uint*)(ptr + AtmosLayout.WaterOwn.Info + 4 * i); }
            var frames = *(uint*)(ptr + AtmosLayout.WaterOwn.Frames);
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) != s1) continue;
            r.Status = st; r.Drawn = counts & 0xFFFFu; r.Kept = counts >> 16; r.CpuUs = cpu; r.Crc = crc; r.Info = info; r.Frames = frames;
            r.DiveStatus = dst; r.DiveCounts = dcn; r.DiveCpuUs = dcu;
            r.CineStatus = cst; r.CineCpuUs = ccu;
            r.WaveStatus = wst; r.WaveDraws = wdr; r.WaveWindDeg = wdg; r.WaveWindLen = wln; r.WaveLevelUsed = wlv;   // (1.83 W1)
            r.TessStatus = tst;
            return s1 != 0 && (st & 1u) != 0;   // (0: the add-on hasn't written it yet)
        }
        return false;
    }

    public struct HairSunReading   // (plugin 1.18)
    {
        public uint Status, CutDraws, OpaqueDraws, MaskDraws, SunPasses, UnknownCrc;
    }

    // (plugin 1.40) the hair region's flags word, and the strength hair's see-through shadows send (0 when off, so an add-on never
    // reads a strength without the switch)
    internal static uint HairSunFlags(bool softLight, bool softShadows, bool depthColour, bool compare, bool test, bool opacity, bool opacityCompare)
        => (softLight ? 1u : 0u) | (softShadows ? 2u : 0u) | (depthColour ? 4u : 0u) | (compare ? 8u : 0u) | (test ? 16u : 0u)
           | (opacity ? 32u : 0u) | (opacity && opacityCompare ? 64u : 0u);
    internal static float HairOpacityStrengthOf(bool opacity, float strength)
        => !opacity ? 0f : float.IsFinite(strength) ? Math.Clamp(strength, 0.1f, 8f) : 1f;

    // (plugin 1.128, add-on 1.127) faces, stage 1: the eyes, bytes 2464-2559 (must match the add-on's face.hpp, Region), with sequences
    // of their own. The plugin's half: 2464 sequence (odd while written), 2468 version 1, 2472 the plugin's tick (0 when it closed), 2480
    // flags (bit 0 lid shadow, 1 wet highlight, 2 the white's shading, 3 compare: the left half as the game draws it, bits 4-5 the view),
    // 2484 the wet highlight's strength (0-1), 2488 its gloss value (lower is sharper), 2492 the lid shadow's strength (0-2), 2496 its
    // reach (mm), 2500 the white's strength (0-2), 2504 the smallest eye (the iris radius in pixels). The add-on's half (2528-2559): 2528
    // sequence, 2532 status (bit 0 an add-on that knows this region wrote it, 1 asked for, 2 G-buffer draws drawn again last frame, 3
    // material draws, 4 its shaders or states couldn't be made), 2536 counts (bits 0-15 G-buffer draws, 16-31 material draws), 2540 the
    // eye draws left to the game (bits 0-15 in a preview, 16-31 a buffer of the game's not bound).
    // (plugin 1.171, add-on 1.161) stage 3, a new eye: flags bit 8 living pupils, 9 light through the cornea, 10 depth in the iris, 11 glow
    // in the pupils, bits 12-19 the glow's strength (x 2 / 255); 2516 the pupils' strength, 2520 the cornea's, 2524 the depth's (each
    // 0-2). The add-on's: status bits 10-18 (face.hpp), 2544 the pupils' size (1: the game's), 2548 the meter's key they follow, 2552
    // counts (bits 0-15 eye draws with the new colour or info, 16-31 glow draws).
    public void PublishFace(bool lid, float lidStrength, float lidReachMm, bool wet, float wetStrength, float wetSharpness, bool white,
        float whiteStrength, float smallestPx, bool compare, bool view, bool sharp = false, float sharpPercent = 15f, bool crease = false,
        float creaseStrength = 1f, bool pupils = false, float pupilStrength = 1f, bool cornea = false, float corneaStrength = 1f,
        bool depth = false, float depthStrength = 1f, bool glow = false, float glowStrength = 1f)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.Face.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)(ptr + AtmosLayout.Face.Version) = 1;
        *(ulong*)(ptr + AtmosLayout.Face.PluginTick) = (ulong)Environment.TickCount64;
        var glowQ = float.IsFinite(glowStrength) ? (uint)Math.Clamp(MathF.Round(glowStrength / 2f * 255f), 0f, 255f) : 128u;
        *(uint*)(ptr + AtmosLayout.Face.Flags) = (lid ? 1u : 0u) | (wet ? 2u : 0u) | (white ? 4u : 0u) | (compare ? 8u : 0u) | (view ? 16u : 0u)
            | (sharp ? 64u : 0u) | (crease ? 128u : 0u)   // ((1.130) bits 6 and 7: skin's highlights, add-on 1.129)
            | (pupils ? 256u : 0u) | (cornea ? 512u : 0u) | (depth ? 1024u : 0u) | (glow ? 2048u : 0u) | (glowQ << 12);   // (1.171)
        *(float*)(ptr + AtmosLayout.Face.PupilStrength) = float.IsFinite(pupilStrength) ? Math.Clamp(pupilStrength, 0f, 2f) : 1f;     // (1.171)
        *(float*)(ptr + AtmosLayout.Face.CorneaStrength) = float.IsFinite(corneaStrength) ? Math.Clamp(corneaStrength, 0f, 2f) : 1f;
        *(float*)(ptr + AtmosLayout.Face.DepthStrength) = float.IsFinite(depthStrength) ? Math.Clamp(depthStrength, 0f, 2f) : 1f;
        *(float*)(ptr + AtmosLayout.Face.SharpShare) = float.IsFinite(sharpPercent) ? Math.Clamp(sharpPercent, 0f, 60f) / 100f : 0.15f;
        *(float*)(ptr + AtmosLayout.Face.CreaseStrength) = float.IsFinite(creaseStrength) ? Math.Clamp(creaseStrength, 0f, 1.5f) : 1f;
        *(float*)(ptr + AtmosLayout.Face.WetStrength) = float.IsFinite(wetStrength) ? Math.Clamp(wetStrength, 0f, 1f) : 1f;
        *(float*)(ptr + AtmosLayout.Face.WetGloss) = FaceGlossOf(wetSharpness);
        *(float*)(ptr + AtmosLayout.Face.LidStrength) = float.IsFinite(lidStrength) ? Math.Clamp(lidStrength, 0f, 2f) : 1f;
        *(float*)(ptr + AtmosLayout.Face.LidReach) = float.IsFinite(lidReachMm) ? Math.Clamp(lidReachMm, 0.5f, 8f) : 3.5f;
        *(float*)(ptr + AtmosLayout.Face.WhiteStrength) = float.IsFinite(whiteStrength) ? Math.Clamp(whiteStrength, 0f, 2f) : 1f;
        *(float*)(ptr + AtmosLayout.Face.MinPx) = float.IsFinite(smallestPx) ? Math.Clamp(smallestPx, 1f, 16f) : 3f;
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    /// <summary>(1.129) The hair region's 2668: 0 off; else the start in metres (0.005..0.15) + the darkness in whole percent.</summary>
    internal static float HairWideValue(float startCm, float dark)
    {
        if (!float.IsFinite(startCm) || startCm <= 0f) return 0f;
        var d = float.IsFinite(dark) ? Math.Clamp(dark, 0f, 1f) : 0f;
        return MathF.Round(d * 100f) + Math.Clamp(startCm, 0.5f, 15f) / 100f;
    }

    /// <summary>The wet highlight's Sharpness (0..1) as the gloss value the add-on writes (the G-buffer's RT1 y: 0.35 soft .. 0.04 sharp).</summary>
    internal static float FaceGlossOf(float sharpness)
    {
        var s = float.IsFinite(sharpness) ? Math.Clamp(sharpness, 0f, 1f) : 0.6f;
        return 0.35f * MathF.Pow(0.04f / 0.35f, s);
    }

    public struct FaceReading
    {
        public uint Status, GBufferDraws, MaterialDraws, Previews, Missing;
        public float PupilScale, PupilKey; public uint EyeDraws, GlowDraws;   // (1.171) stage 3 (add-on 1.161; 0 from an older one)
    }

    /// <summary>The add-on's half of the faces' region, whole or not at all (false: an add-on older than 1.127 never writes it).</summary>
    public bool TryReadFace(out FaceReading r)
    {
        r = default;
        if (ptr == null) return false;
        var seqPtr = (uint*)(ptr + AtmosLayout.Face.ASeq);
        for (var attempt = 0; attempt < 4; ++attempt)
        {
            var s1 = Volatile.Read(ref *seqPtr);
            if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
            Thread.MemoryBarrier();
            r.Status = *(uint*)(ptr + AtmosLayout.Face.Status);
            var c = *(uint*)(ptr + AtmosLayout.Face.Counts);
            var l = *(uint*)(ptr + AtmosLayout.Face.Left);
            r.PupilScale = *(float*)(ptr + AtmosLayout.Face.PupilScale);   // (1.171)
            r.PupilKey = *(float*)(ptr + AtmosLayout.Face.PupilKey);
            var e = *(uint*)(ptr + AtmosLayout.Face.EyeCounts);
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) != s1) continue;
            r.GBufferDraws = c & 0xFFFFu; r.MaterialDraws = c >> 16;
            r.Previews = l & 0xFFFFu; r.Missing = l >> 16;
            r.EyeDraws = e & 0xFFFFu; r.GlowDraws = e >> 16;
            return s1 != 0 && (r.Status & 1u) != 0;   // (0: the add-on hasn't written it yet)
        }
        return false;
    }

    // (plugin 1.18) the add-on's half of hair in the sun's region, whole or not at all (false: an add-on older than 1.18 never writes it)
    public bool TryReadHairSun(out HairSunReading r)
    {
        r = default;
        if (ptr == null) return false;
        var seqPtr = (uint*)(ptr + AtmosLayout.HairSun.ASeq);
        for (var attempt = 0; attempt < 4; ++attempt)
        {
            var s1 = Volatile.Read(ref *seqPtr);
            if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
            Thread.MemoryBarrier();
            r.Status = *(uint*)(ptr + AtmosLayout.HairSun.Status);
            var c = *(uint*)(ptr + AtmosLayout.HairSun.Counts);
            r.UnknownCrc = *(uint*)(ptr + AtmosLayout.HairSun.UnknownCrc);
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) != s1) continue;
            r.CutDraws = c & 0xFFu;
            r.OpaqueDraws = (c >> 8) & 0xFFu;
            r.MaskDraws = (c >> 16) & 0xFFu;
            r.SunPasses = c >> 24;
            return s1 != 0 && (r.Status & 1u) != 0;   // (0: the add-on hasn't written it yet)
        }
        return false;
    }

    // (plugin 1.21 mirror, add-on 1.21) the planar mirror's cull and the remembered world, bytes 3136-3391 (must match the add-on's planar.hpp,
    // MirrorRegion), with sequences of their own. The plugin's half (3136-3263): 3136 sequence (odd while written), 3140 version 1, 3144 the
    // plugin's tick (0 when it closed), 3152 flags (bit 0 cull the mirror's redraws, 1 also outside the water's part of the screen, 2 the
    // remembered world: record and match, 3 ... drawn into the mirror, 4 the planar debug view tints them, 5 the library across frames (not
    // built yet), (1.21 review) 6 step 2 also draws what lies in front of the camera), 3156
    // the territory (a change drops the meshes' bounds and the library). The add-on's half (3264-3391): 3264 sequence, 3268 status (bit 0
    // written, 1 the cull asked for, 2 it tested draws last frame, 3 waiting for the camera's next write, 4 waiting for a steady water
    // height, 5 no mirror view, 6 the rectangle used, 7 a read-back found the height past a cull's margin, ever), 3272 draws culled, 3276
    // ... under the water, 3280 ... outside the mirror, 3284 ... outside the water's part of the screen, 3288 static draws tested, 3292
    // ... not testable yet, 3296 draws redrawn, 3300 the mirror's CPU time (us), 3304 meshes with bounds, 3308 being read, 3312 unreadable,
    // 3316 the height margin (m), 3320 heights past it (count), 3324 the library's kinds, 3328 its KB, 3332 instances the cascades placed,
    // 3336 ... the G-buffer pass drew too, 3340 ... missing, 3344 ... with a kind this frame, 3348 ... drawn, 3352 the 48-byte check (bits
    // 0-15 matched entries equal, 16-31 differing), 3356 missing with a kind from an earlier frame only, 3360 ... with none, 3364 missing ones
    // in the mirror's view ((1.21 review) bits 0-15 all, 16-31 of them wholly outside the main camera's view), 3368 ... of them with a kind
    // this frame (the same split), 3372 the per-draw-constants check (kinds drawn with other constants in a
    // frame), 3376 the cascades' draws not captured, 3380 the remembered world's status (bit 0 on, 1 matched, 2 the view known, 3 the
    // capture full, 4 drawing asked for, 5 the debug view's tint ready), 3384 its CPU time (us), 3388 bits 0-15 the remembered draws, 16-31
    // kinds not kept or not drawn (a game's buffer they read written again since).
    // (plugin 1.48, add-on 1.48) 3160 the water's flags: bit 0 the steady reflections under things OFF (0, as older plugins leave it: on);
    // (1.79.1 AP) bit 1 the mirror's plane held on its water OFF (0: on); (plugin 1.84.1, add-on 1.84.2) bit 2 the sky kept in the water
    // round the sun and moon OFF (0: on)
    /// <summary>(1.191; add-on 1.183) The clouds' word in the world cache's region's spare (3604; the clouds' own words are full):
    /// "Light inside the clouds" dimmed by the cloud toward the sun, bit 8 on, bits 0-7 its strength x 255. A plain word, read whole.
    /// (1.195; add-on 1.186) the god rays brighten the game's fog too: bit 24 on, bits 16-23 how much x 255, bit 25 its compare.</summary>
    public void PublishCloudsX(uint word)
    {
        if (!Ensure()) return;
        *(uint*)(ptr + AtmosLayout.WorldGi.CloudsX) = word;
    }

    public void PublishMirror(uint flags, uint zone, uint waterFlags = 0)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.Mirror.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)(ptr + AtmosLayout.Mirror.Version) = 1;
        *(ulong*)(ptr + AtmosLayout.Mirror.PluginTick) = (ulong)Environment.TickCount64;
        *(uint*)(ptr + AtmosLayout.Mirror.Flags) = flags & 127u;   // ((1.21 review) bit 6)
        *(uint*)(ptr + AtmosLayout.Mirror.Zone) = zone;
        *(uint*)(ptr + AtmosLayout.Mirror.WaterFlags) = waterFlags & 0xFFFF3Fu;   // ((1.190) bit 5 too: the game's own heave by its wave share)   // ((1.167) bit 4 too: the crest light in the sun's colour)   // ((1.112.1) bits 16-23 too: the foam on the flow's strength)   // ((1.98) bit 3 too: the tiny cull)   // (1.48; (1.79.1 AP) bit 1; (1.84.2) bit 2; (1.96, add-on 1.95) bits 8-15
                                                                              // the mirror only for water this many metres across, 0 any)
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    // (1.21.2 gpu) the performance round's options, bytes 3456-3519 (must match the add-on's perf_gpu.hpp), a sequence of their own: 3456
    // sequence, 3460 version 1, 3464 the plugin's tick (0 when it goes: Dispose), 3472 flags (bit 0 the lamps' own light by importance, 1
    // reserved: (1.21.2 review) the crowd cap is out of this release, 2 the GI's light from effects and glows every other frame), 3476
    // importance's lamps kept (1-4), 3480 its fade (0-0.95), 3484 reserved; written by the add-on (its own sequence at 3488): 3492 status
    // (bit 0 written, 1 importance used last frame, 2 its shaders failed, 5 the effects' light skipped a frame lately, 6 importance preparing:
    // a twin still compiling), 3496-3519 reserved
    // (1.38) 3484 the scenery's parallax (bit 0 on, 1 full steps, 8-11 the refinement's steps); the add-on's counts for it at 3496-3515
    public void PublishPerfGpu(uint flags, int impK, float impFade, uint pomFlags = 0, uint hexSheetReq = 0, uint hexCmdSeq = 0, uint hexCmd = 0)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.PerfGpu.Seq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)(ptr + AtmosLayout.PerfGpu.Version) = 1;
        *(ulong*)(ptr + AtmosLayout.PerfGpu.PluginTick) = (ulong)Environment.TickCount64;
        *(uint*)(ptr + AtmosLayout.PerfGpu.Flags) = flags & 5u;
        *(uint*)(ptr + AtmosLayout.PerfGpu.ImpK) = (uint)Math.Clamp(impK, 1, 4);
        *(float*)(ptr + AtmosLayout.PerfGpu.ImpFade) = Math.Clamp(impFade, 0f, 0.95f);
        *(uint*)(ptr + AtmosLayout.PerfGpu.PomFlags) = pomFlags & 0xFFFF0Fu;   // (1.41: bit 2 and bits 12-15 are hex tiling's; 1.42: bits 16-23 its judge's ease; 1.43: bit 3 picks only)
        // (1.43) the hex picker: write the sheet (a counter), a pick (a counter and its word: the texture's place, the pick, its id's low bits)
        *(uint*)(ptr + AtmosLayout.PerfGpu.HexCmd) = hexCmd;
        *(uint*)(ptr + AtmosLayout.PerfGpu.HexCmdSeq) = hexCmdSeq;
        *(uint*)(ptr + AtmosLayout.PerfGpu.HexSheetReq) = hexSheetReq;
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }

    // (1.21.2 gpu) the add-on's half of that region (false: an add-on older than 1.21.2 never writes it)
    public bool TryReadPerfGpu(out uint status)
    {
        status = 0;
        if (ptr == null) return false;
        var seqPtr = (uint*)(ptr + AtmosLayout.PerfGpu.ASeq);
        for (var attempt = 0; attempt < 4; ++attempt)
        {
            var s1 = Volatile.Read(ref *seqPtr);
            if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
            Thread.MemoryBarrier();
            status = *(uint*)(ptr + AtmosLayout.PerfGpu.Status);
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) != s1) continue;
            return s1 != 0 && (status & 1u) != 0;
        }
        return false;
    }

    // (1.38) the scenery's parallax, as the add-on counts it (false: no add-on that writes this region)
    public struct PomReading { public uint Shaders, Twins, Failed, Swaps, FirstHr, HexShaders, HexJudged, HexWaiting, HexHereYes, HexHereNo, HexDraws, HexSheetSerial, HexPicks; public bool HexBroken; }   // (1.41) HexShaders: with reads to hex-tile
    public bool TryReadPom(out PomReading r)
    {
        r = default;
        if (ptr == null) return false;
        var seqPtr = (uint*)(ptr + AtmosLayout.PerfGpu.ASeq);
        for (var attempt = 0; attempt < 4; ++attempt)
        {
            var s1 = Volatile.Read(ref *seqPtr);
            if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
            Thread.MemoryBarrier();
            var status = *(uint*)(ptr + AtmosLayout.PerfGpu.Status);
            r.Shaders = *(uint*)(ptr + AtmosLayout.PerfGpu.PomShaders); r.Twins = *(uint*)(ptr + AtmosLayout.PerfGpu.PomTwins);
            r.Failed = *(uint*)(ptr + AtmosLayout.PerfGpu.PomFailed); r.Swaps = *(uint*)(ptr + AtmosLayout.PerfGpu.PomSwaps);
            r.FirstHr = *(uint*)(ptr + AtmosLayout.PerfGpu.PomFirstHr);
            r.HexShaders = *(uint*)(ptr + AtmosLayout.PerfGpu.HexShaders);
            var hj = *(uint*)(ptr + AtmosLayout.PerfGpu.HexJudged);   // (1.42; zero from an older add-on)
            r.HexJudged = hj & 0x7FFFFFFFu; r.HexBroken = (hj & 0x80000000u) != 0;
            r.HexWaiting = *(uint*)(ptr + AtmosLayout.PerfGpu.HexWaiting); r.HexHereYes = *(uint*)(ptr + AtmosLayout.PerfGpu.HexHereYes);
            r.HexHereNo = *(uint*)(ptr + AtmosLayout.PerfGpu.HexHereNo); r.HexDraws = *(uint*)(ptr + AtmosLayout.PerfGpu.HexDraws);
            r.HexSheetSerial = *(uint*)(ptr + AtmosLayout.PerfGpu.HexSheetSerial); r.HexPicks = *(uint*)(ptr + AtmosLayout.PerfGpu.HexPicks);   // (1.43)
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) != s1) continue;
            return s1 != 0 && (status & 1u) != 0;
        }
        return false;
    }

    public struct MirrorReading   // (plugin 1.21 mirror)
    {
        public uint Status, Culled, Under, Outside, Rect, Tested, Untested, Redrawn, CpuUs, MeshesReady, MeshesPending, MeshesCant, PlaneMisses;
        public uint LibKinds, LibKb, Placed, Matched, Missing, WithKind, Drawn, Check48;
        public uint LibOnly, Without, InView, InViewKind, Varied, Unplaced, RStatus, RCpuUs, RDraws;
        public float Margin;
    }

    // (plugin 1.21 mirror) the add-on's half of the mirror's region, whole or not at all (false: an add-on older than 1.21 never writes it)
    public bool TryReadMirror(out MirrorReading r)
    {
        r = default;
        if (ptr == null) return false;
        var seqPtr = (uint*)(ptr + AtmosLayout.Mirror.ASeq);
        for (var attempt = 0; attempt < 4; ++attempt)
        {
            var s1 = Volatile.Read(ref *seqPtr);
            if ((s1 & 1u) != 0) { Thread.SpinWait(20); continue; }
            Thread.MemoryBarrier();
            r.Status = *(uint*)(ptr + AtmosLayout.Mirror.Status); r.Culled = *(uint*)(ptr + AtmosLayout.Mirror.Culled); r.Under = *(uint*)(ptr + AtmosLayout.Mirror.CulledUnder); r.Outside = *(uint*)(ptr + AtmosLayout.Mirror.CulledOutside);
            r.Rect = *(uint*)(ptr + AtmosLayout.Mirror.CulledRect); r.Tested = *(uint*)(ptr + AtmosLayout.Mirror.Tested); r.Untested = *(uint*)(ptr + AtmosLayout.Mirror.Untested); r.Redrawn = *(uint*)(ptr + AtmosLayout.Mirror.Redrawn);
            r.CpuUs = *(uint*)(ptr + AtmosLayout.Mirror.CpuUs); r.MeshesReady = *(uint*)(ptr + AtmosLayout.Mirror.MeshesReady); r.MeshesPending = *(uint*)(ptr + AtmosLayout.Mirror.MeshesPending); r.MeshesCant = *(uint*)(ptr + AtmosLayout.Mirror.MeshesCant);
            r.Margin = *(float*)(ptr + AtmosLayout.Mirror.Margin); r.PlaneMisses = *(uint*)(ptr + AtmosLayout.Mirror.PlaneMisses);
            r.LibKinds = *(uint*)(ptr + AtmosLayout.Mirror.LibKinds); r.LibKb = *(uint*)(ptr + AtmosLayout.Mirror.LibKb); r.Placed = *(uint*)(ptr + AtmosLayout.Mirror.Placed); r.Matched = *(uint*)(ptr + AtmosLayout.Mirror.Matched);
            r.Missing = *(uint*)(ptr + AtmosLayout.Mirror.Missing); r.WithKind = *(uint*)(ptr + AtmosLayout.Mirror.WithKind); r.Drawn = *(uint*)(ptr + AtmosLayout.Mirror.Drawn); r.Check48 = *(uint*)(ptr + AtmosLayout.Mirror.Check48);
            r.LibOnly = *(uint*)(ptr + AtmosLayout.Mirror.LibOnly); r.Without = *(uint*)(ptr + AtmosLayout.Mirror.Without); r.InView = *(uint*)(ptr + AtmosLayout.Mirror.InView); r.InViewKind = *(uint*)(ptr + AtmosLayout.Mirror.InViewKind);
            r.Varied = *(uint*)(ptr + AtmosLayout.Mirror.Varied); r.Unplaced = *(uint*)(ptr + AtmosLayout.Mirror.Unplaced); r.RStatus = *(uint*)(ptr + AtmosLayout.Mirror.RStatus); r.RCpuUs = *(uint*)(ptr + AtmosLayout.Mirror.RCpuUs);
            r.RDraws = *(uint*)(ptr + AtmosLayout.Mirror.RDraws);
            Thread.MemoryBarrier();
            if (Volatile.Read(ref *seqPtr) != s1) continue;
            return s1 != 0 && (r.Status & 1u) != 0;   // (0: the add-on hasn't written it yet)
        }
        return false;
    }

    private uint Read(int off) => ptr == null ? 0u : Volatile.Read(ref *(uint*)(ptr + off));
    public uint AddonMinor => Read(AtmosLayout.Fog.AddonMinor);
    public uint FogStatus => Read(AtmosLayout.Fog.FogStatus);
    public uint FogSize => Read(AtmosLayout.Fog.FogStatus2);
    public uint LampStatus => Read(AtmosLayout.Fog.LampStatus);
    public uint FogStatus3 => Read(AtmosLayout.Fog.FogStatus3);    // (0.99) bit 0 drawn with stage 3, 1 the drift moved, 2 with the game's wind, 3 the game's
    public uint EmCounts => Read(AtmosLayout.Fog.EmCounts);       // (add-on 1.113.4) the spells' catch: bits 0-9 effect draws caught, 10-16 % of their lit
                                                                   // reads left out as scenery, 17-23 as nearer than 1.5 m, 24-27 tiles too spread in depth,
                                                                   // 28 an emitter capped, 29 all capped together, 30 read lately (0 from older add-ons)
    public uint GlowStatus => Read(AtmosLayout.Fog.GlowStatus);    // (add-on 0.99.3) bit 0 glows asked for, 1 the GI's light grid there, 2 the list made, 3 drawn
    public uint FxFogStatus => Read(AtmosLayout.Fog.FxStatus);   // (add-on 0.99.9.6) the effects in our fog: bit 0 asked for, 1 ready last frame (our fog drew), 2
                                            // effects drawn in ours, 3 failed (the shaders, the copies or the layer), 4 always (0: an older
                                            // add-on), 5 an effect's fog constants couldn't be copied, 6 some left as the game drew them (a
                                            // distortion effect, another target...), 7 sharing Lightwarden DoF's effects layer, 8 more than
                                            // one run in a pass, (add-on 0.99.9.7) 9 lit by the fog's light last frame, 10 the lighting
                                            // asked for
    public uint PrecipStatus => Read(AtmosLayout.Fog.PrecipStatus);   // (add-on 1.1) rain and snow lit by the fog's light: bit 0 asked for, 1 drawn last frame, 2 failed (its
                                             // shaders), 3 always (1.1's add-on), 4 armed (the fog's volume there), 5 with the lamps' light, 6 rain
                                             // drawn, 7 snow drawn, 8 some drawn into another target left as the game drew them
    public uint PrecipCounts => Read(AtmosLayout.Fog.PrecipCounts);   // (add-on 1.1) bits 0-15 their draws last frame, 16-31 their CPU time (microseconds)
    public uint GearReflStatus => Read(AtmosLayout.GearRefl.Status);   // (add-on 1.0) characters' gear in the reflections: bit 0 asked for, 1 drawn last frame, 2 failed,
                                               // 3 always (0: an older add-on), 4 some gear draws kept the game's cube while it was on
    public uint GearReflCounts => Read(AtmosLayout.GearRefl.Counts);   // (add-on 1.0) bits 0-15 the gear draws drawn again last frame, 16-31 their CPU time (microseconds)
    public uint FxFogCounts => Read(AtmosLayout.Fog.FxCounts);   // (add-on 0.99.9.6) bits 0-11 the effects drawn in ours last frame, 12-19 their runs, 20-31 the
                                            // add-on's CPU time for them (microseconds)
    public uint FogFixStatus => Read(AtmosLayout.FogFixes.Status);    // (add-on 1.18) bit 0 an add-on that knows 2752-2879 wrote it (0: older), 1 the fog's history dropped
                                               // last frame, 2 by a camera cut, 3 by a new zone, loading screen or time jump, 4 by a gap in the
                                               // fog's frames, 5 drawn with the history clamp, 6 with smooth lookups, 7 the bake's cubes bound for
                                               // the fog's lamps, 8 unfogged smoke lit last frame, 9 its targets couldn't be made, 10 its test
                                               // view on, 11 the clamp's shader missing (an older dev override?)
    public uint FogFixStatus2 => Read(AtmosLayout.FogFixes.Status2);   // (add-on 1.18) bits 0-8 the fog's lamps shadowed by the bake last frame, 9-17 of those, ones with
                                               // no shadow map of the game's, 18-31 the history's drops so far
    public uint FogSmokeCounts => Read(AtmosLayout.FogFixes.SmokeCounts);  // (add-on 1.18) bits 0-11 the unfogged smoke's draws lit last frame, 12-19 its groups, 20-31 CPU (us)
    public uint FogSmokeCrc(int i) => i >= 0 && i < 4 ? Read(2860 + 4 * i) : 0u;   // (add-on 1.18) the shaders lit last frame (0: none)
    // (1.56 X) glows fading in the fog, dust taking the fog (the add-on's 228-255): 228 bit 0 an add-on that has them, 1 the glows asked for,
    // 2 faded last frame, 3 their targets couldn't be made, 4 dust asked for, 5 given our fog last frame, 6 a glow on the never list seen,
    // 7 a dev copy of the fog's source from before 1.56
    public uint FogAfterStatus => Read(AtmosLayout.Fog.FxfogStatus);
    public uint FogGlowCounts => Read(AtmosLayout.Fog.GlowCounts);   // bits 0-11 the glow draws faded last frame, 12-19 their groups, 20-31 CPU (us)
    public uint FogDustCounts => Read(AtmosLayout.Fog.DustCounts);   // bits 0-11 the draws given our fog last frame, 12-23 of them lit
    public uint FogGlowCrc(int i) => i >= 0 && i < 4 ? Read(AtmosLayout.Fog.GlowCrcs + 4 * i) : 0u;   // the glows' shaders faded last frame
    // (1.57 R) the fog's 1.57 options (the add-on's 2600-2623): 2600 bit 0 an add-on that has them, 1 the cut-off asked for, 2 skipping now,
    // 3 no reading of the fog yet, 4 rolling asked for, 5 drawn rolling last frame, 6 low ground asked for, 7 drawn with it last frame, 8 the
    // water's height known, 9 their shader failed, 10 the ground map's textures couldn't be made
    public uint Fog157Status => Read(AtmosLayout.Fog157Status.Status);
    public uint Fog157Skips => Read(AtmosLayout.Fog157Status.SkipFrames);   // frames the fix-ups were skipped so far
    public float Fog157Opacity => ptr == null ? -1f : Volatile.Read(ref *(float*)(ptr + AtmosLayout.Fog157Status.Opacity150));   // at 150 m (-1: none)
    public float Fog157WaterH => ptr == null ? 0f : Volatile.Read(ref *(float*)(ptr + AtmosLayout.Fog157Status.WaterH));   // the water's height used
    public uint Fog157March => Read(AtmosLayout.Fog157Status.March);   // per step: bits 0-7 noise evaluations, 8-15 reads, 16-31 steps

    // (1.80 FM) the mist's fluid (the add-on's fog_fluid.hpp; FogFluid.cs): the plugin's settings at 808-855 (the stack region's spare,
    // under their own sequence at 808) and the characters' discs at 1920-2039 (the lamp bake region's spare, under the same sequence):
    // 812 flags (bit 0 written, 1 on, 2 the test view, 3 paused, 4 the player known, 5 disc 0 is the player), 816 strength, 820 closes
    // again after (s), 824 curl, 828-836 the player (world x y z), 840 discs (bits 0-7) and the starts from rest counted (8-15), 848 the
    // plugin's tick; each disc 3 words: x | z << 16 (int16 cm from the player), vx | vz << 16 (int16 cm/s), radius (uint16 cm) | its
    // feet's height from the player's << 16 (int16 cm). The add-on's status at 856-883 (plain words).
    public struct FluidDisc { public float X, Y, Z, Vx, Vz, R; }
    public const int FluidDiscMax = 10;
    public uint FogFluidSizeWord;   // (plugin 1.121) 844: bit 31 written, 0-7 the size over 1 (%), 8-15 the edge's softness (0-255)
    public void PublishFogFluid(bool on, bool view, bool paused, bool havePlayer, bool firstIsPlayer, float strength, float close, float curl,
        Vector3 player, ReadOnlySpan<FluidDisc> discs, uint resets)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.Stack.FmSeq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        var n = havePlayer ? Math.Clamp(discs.Length, 0, FluidDiscMax) : 0;
        *(uint*)(ptr + AtmosLayout.Stack.FmFlags) = 1u | (on ? 2u : 0u) | (on && view ? 4u : 0u) | (paused ? 8u : 0u) | (havePlayer ? 16u : 0u)
            | (havePlayer && firstIsPlayer && n > 0 ? 32u : 0u);
        *(float*)(ptr + AtmosLayout.Stack.FmStrength) = float.IsFinite(strength) ? Math.Clamp(strength, 0f, 2f) : 1f;
        *(float*)(ptr + AtmosLayout.Stack.FmClose) = float.IsFinite(close) ? Math.Clamp(close, 3f, 60f) : 15f;
        *(float*)(ptr + AtmosLayout.Stack.FmCurl) = float.IsFinite(curl) ? Math.Clamp(curl, 0f, 1f) : 0f;
        *(float*)(ptr + AtmosLayout.Stack.FmAnchorX) = havePlayer ? player.X : 0f;
        *(float*)(ptr + AtmosLayout.Stack.FmAnchorY) = havePlayer ? player.Y : 0f;
        *(float*)(ptr + AtmosLayout.Stack.FmAnchorZ) = havePlayer ? player.Z : 0f;
        *(uint*)(ptr + AtmosLayout.Stack.FmDiscs) = (uint)n | ((resets & 0xFFu) << 8);
        *(uint*)(ptr + AtmosLayout.Stack.FmSize) = FogFluidSizeWord;   // (plugin 1.121)
        *(ulong*)(ptr + AtmosLayout.Stack.FmTick) = (ulong)Environment.TickCount64;
        static uint I16(float v) => (uint)(ushort)(short)Math.Clamp((int)MathF.Round(float.IsFinite(v) ? v * 100f : 0f), -32767, 32767);
        var w = stackalloc uint[3 * FluidDiscMax];
        for (var i = 0; i < n; ++i)
        {
            var d = discs[i];
            w[3 * i] = I16(d.X - player.X) | (I16(d.Z - player.Z) << 16);
            w[3 * i + 1] = I16(d.Vx) | (I16(d.Vz) << 16);
            w[3 * i + 2] = (uint)Math.Clamp((int)MathF.Round(float.IsFinite(d.R) ? d.R * 100f : 35f), 0, 65535) | (I16(d.Y - player.Y) << 16);
        }
        for (var j = 0; j < 3 * FluidDiscMax; ++j) *(uint*)(ptr + (AtmosLayout.LampBake.FmDisc + 4 * j)) = w[j];
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }
    // (1.89) sand and snow on the wind (the add-on's dust_host.hpp; Dust.cs): the settings at 3164-3223 (the mirror region's spare) under
    // their own sequence at 3164; the add-on's status at 2444 and 2448 (the lamps' region's spare, plain words)
    public void PublishDust(bool on, bool motion, bool powderOn, float streamers, float powder, float size, float life, float windX, float windZ,
        float opacity, float tint, uint tintRgb, uint count, float turb, bool powderSoft = false, float baseShare = 0f, bool baseSoft = false,
        bool tintGround = false, bool sway = false, float swayAmount = 1f, float swayGusts = 0f, bool gameWind = false, bool motes = false,
        float moteAmount = 0.3f, float moteSize = 0.004f, float moteBright = 1f, float sunNow = 1f, bool swayHold = false,
        bool fall = false, float fallAmount = 1f, bool grass = false, float grassAmount = 1f,   // ((1.99) the snow's and rain's lean, the grass's sway)
        bool gusts = false, float gustsAmount = 1f)   // ((1.104.5) gusts through the grass)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.Mirror.DustSeq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        static float C(float v, float lo, float hi, float def) => float.IsFinite(v) ? Math.Clamp(v, lo, hi) : def;
        // ((1.94, add-on 1.93) bit 4 powder on snowy and sandy ground only, 5 the same for the share in every weather, 6 the tint from
        // the ground's own colour, 8-15 the streamers' share in every weather x 255 / 0.5)
        *(uint*)(ptr + AtmosLayout.Mirror.DustFlags) = 1u | (on ? 2u : 0u) | (on && motion ? 4u : 0u) | (on && powderOn ? 8u : 0u)
            | (on && powderSoft ? 16u : 0u) | (on && baseSoft ? 32u : 0u) | (on && tintGround ? 64u : 0u)
            | ((uint)Math.Clamp((int)MathF.Round(C(baseShare, 0f, 0.5f, 0f) * (255f / 0.5f)), 0, 255) << 8);
        *(float*)(ptr + AtmosLayout.Mirror.DustStreamers) = C(streamers, 0f, 1f, 0f);
        *(float*)(ptr + AtmosLayout.Mirror.DustPowder) = C(powder, 0f, 5f, 0f);
        *(float*)(ptr + AtmosLayout.Mirror.DustSize) = C(size, 0.005f, 0.6f, 0.12f);
        *(float*)(ptr + AtmosLayout.Mirror.DustLife) = C(life, 0.5f, 8f, 3f);
        *(float*)(ptr + AtmosLayout.Mirror.DustWindX) = C(windX, -40f, 40f, 0f);
        *(float*)(ptr + AtmosLayout.Mirror.DustWindZ) = C(windZ, -40f, 40f, 0f);
        *(float*)(ptr + AtmosLayout.Mirror.DustOpacity) = C(opacity, 0f, 1f, 0.35f);
        *(float*)(ptr + AtmosLayout.Mirror.DustTint) = C(tint, 0f, 1f, 0.5f);
        *(uint*)(ptr + AtmosLayout.Mirror.DustTintRgb) = tintRgb & 0xFFFFFFu;
        *(ulong*)(ptr + AtmosLayout.Mirror.DustTick) = (ulong)Environment.TickCount64;
        *(uint*)(ptr + AtmosLayout.Mirror.DustCount) = Math.Clamp(count, 1000u, 50000u);
        *(float*)(ptr + AtmosLayout.Mirror.DustTurb) = C(turb, 0f, 3f, 1f);
        // ((1.95, add-on 1.94) the air: bit 0 trees sway more, 1 the dust's and motes' wind along the game's own, 2 motes, 3 the sway's
        // gusts stand still (GPose))
        static uint Q(float v, float lo, float hi) => (uint)Math.Clamp((int)MathF.Round((float.IsFinite(v) ? Math.Clamp(v, lo, hi) : 1f) * 32f), 0, 255);
        *(uint*)(ptr + AtmosLayout.Mirror.AirFlags) = (sway ? 1u : 0u) | (gameWind ? 2u : 0u) | (motes ? 4u : 0u) | (swayHold ? 8u : 0u)
            | (fall ? 16u | (Q(fallAmount, 1f, 6f) << 8) : 0u) | (grass ? 32u | (Q(grassAmount, 0.25f, 4f) << 16) : 0u)   // ((1.99) bits 4, 5, 8-23)
            | (gusts ? 64u | ((uint)Math.Clamp((int)MathF.Round((float.IsFinite(gustsAmount) ? Math.Clamp(gustsAmount, 0f, 4f) : 1f) * 50f), 0, 200) << 24) : 0u);   // ((1.104.5) bit 6, 24-31)
        *(float*)(ptr + AtmosLayout.Mirror.SwayAmount) = C(swayAmount, 0.25f, 4f, 1f);
        *(float*)(ptr + AtmosLayout.Mirror.SwayGusts) = C(swayGusts, 0f, 1f, 0f);
        *(float*)(ptr + AtmosLayout.Mirror.MoteAmount) = C(moteAmount, 0f, 1f, 0.3f);
        *(float*)(ptr + AtmosLayout.Mirror.MoteSize) = C(moteSize, 0.0005f, 0.05f, 0.004f);
        *(float*)(ptr + AtmosLayout.Mirror.MoteBright) = C(moteBright, 0f, 8f, 1f);
        *(float*)(ptr + AtmosLayout.Mirror.SunNow) = C(sunNow, 0f, 1.5f, 1f);
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }
    public uint DustStatus => Read(AtmosLayout.GiLamps.DustStatus);   // bit 0 an add-on with it, 1 asked, 2 ran last frame, 3 failed, 4 motion written,
                                                                      // 5 the fluid's air, 6 the scene's colour, 7 asked but no fog pass, 8 no depth or
                                                                      // target, 9 no motion buffer that fits; (1.95) 12 motes drew with the
                                                                      // fog's light, 13 the game's wind bound, 14 an add-on that tells of
                                                                      // these, 15-19 the sway (Air.cs)
    public uint DustFrames => Read(AtmosLayout.GiLamps.DustFrames);
    // (1.146, add-on 1.141) our own falling snow (the add-on's snowfall.hpp; Snow.cs): the settings at 1332-1379 (the surfaces' region's
    // spare) under their own sequence at 1332; the add-on's status, counts and CPU time at 1380-1395 (plain words)
    public void PublishSnowfall(bool on, bool compare, bool test, bool gameWind, float amount, float size, float speed, float flutter, float far,
        uint cap, float carry, float windX, float windZ, float melt = 0f, uint landCap = 3000u, bool landMoving = true, float visibility = 1f)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.Surfaces.FallSeq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        static float C(float v, float lo, float hi, float def) => float.IsFinite(v) ? Math.Clamp(v, lo, hi) : def;
        var tick = (uint)Environment.TickCount64;
        *(uint*)(ptr + AtmosLayout.Surfaces.FallFlags) = 1u | (on ? 2u : 0u) | (on && compare ? 4u : 0u) | (on && test ? 8u : 0u) | (gameWind ? 16u : 0u)
            | (VisBits(visibility) << 16);   // (1.179, add-on 1.168) bits 16-23: the flakes' opacity x 32 (0: 1)
        *(uint*)(ptr + AtmosLayout.Surfaces.FallTick) = tick != 0 ? tick : 1u;
        *(float*)(ptr + AtmosLayout.Surfaces.FallAmount) = C(amount, 0f, 16f, 2f);
        *(float*)(ptr + AtmosLayout.Surfaces.FallSize) = C(size, 0.002f, 0.08f, 0.015f);
        *(float*)(ptr + AtmosLayout.Surfaces.FallSpeed) = C(speed, 0.1f, 5f, 1f);
        *(float*)(ptr + AtmosLayout.Surfaces.FallFlutter) = C(flutter, 0f, 3f, 1f);
        *(float*)(ptr + AtmosLayout.Surfaces.FallFar) = C(far, 8f, 40f, 24f);
        *(uint*)(ptr + AtmosLayout.Surfaces.FallCap) = Math.Clamp(cap, 1000u, 200000u);
        *(float*)(ptr + AtmosLayout.Surfaces.FallCarry) = C(carry, 0f, 1f, 0.3f);
        *(float*)(ptr + AtmosLayout.Surfaces.FallWindX) = C(windX, -40f, 40f, 0f);
        *(float*)(ptr + AtmosLayout.Surfaces.FallWindZ) = C(windZ, -40f, 40f, 0f);
        // (1.148, add-on 1.143) flakes land and melt: the melting time (0: none land), the most at once, bit 31 they follow moving things
        *(float*)(ptr + AtmosLayout.Surfaces.FallMelt) = on ? C(melt, 0f, 3f, 0f) : 0f;
        *(uint*)(ptr + AtmosLayout.Surfaces.FallLandCap) = Math.Clamp(landCap, 100u, 50000u) | (landMoving ? 0x80000000u : 0u);
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }
    public uint SnowfallStatus => Read(AtmosLayout.Surfaces.FallStatus);     // (the bits: surfaces.hpp fall_status)
    public uint SnowfallAlive => Read(AtmosLayout.Surfaces.FallAlive);       // flakes drawn last frame
    public uint SnowfallSkipped => Read(AtmosLayout.Surfaces.FallSkipped);   // bits 0-15 the game's snow draws skipped, 16-31 its flakes a draw
    public uint SnowfallUs => Read(AtmosLayout.Surfaces.FallUs);             // its CPU time last frame (microseconds)
    public uint SnowfallLanded => Read(AtmosLayout.Surfaces.FallLanded);     // (1.148) landed flakes last frame
    // (1.149, add-on 1.144) our own falling rain (the add-on's rainfall.hpp; Rain.cs): the settings at 956-1011 (the stack's region's
    // spare) under their own sequence at 956; the add-on's status and counts at 1012-1023 (plain words)
    // (1.179) "Visibility" of the falling rain and snow as their flags' bits 16-23: x 32, 8 (0.25) to 128 (4); 1 is sent as 0
    private static uint VisBits(float v)
    {
        if (!float.IsFinite(v)) return 0u;
        var q = (uint)Math.Clamp(MathF.Round(Math.Clamp(v, 0.25f, 4f) * 32f), 8f, 128f);
        return q == 32u ? 0u : q;
    }

    public void PublishRainfall(bool on, bool compare, bool test, bool gameLean, bool gameWind, float amount, float streak, float thick,
        float speed, float carry, float bright, float splash, float far, uint cap, float windX, float windZ, bool rings = false, bool land = false,
        bool drips = false, bool dripView = false, float dripAmount = 1f, float dripEdge = 1.5f, float visibility = 1f)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.Stack.RainSeq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        static float C(float v, float lo, float hi, float def) => float.IsFinite(v) ? Math.Clamp(v, lo, hi) : def;
        var tick = (uint)Environment.TickCount64;
        *(uint*)(ptr + AtmosLayout.Stack.RainFlags) = 1u | (on ? 2u : 0u) | (on && compare ? 4u : 0u) | (on && test ? 8u : 0u)
            | (gameLean ? 16u : 0u) | (gameWind ? 32u : 0u)
            | (on && rings ? 64u : 0u) | (on && land ? 128u : 0u)   // (1.150, add-on 1.145) the landings' map for the rings; drops end on what the screen shows
            | (on && drips ? 256u : 0u) | (on && drips && dripView ? 512u : 0u)   // (1.157, add-on 1.151) drips from roof edges, their edges' view
            | (VisBits(visibility) << 16);   // (1.179, add-on 1.168) bits 16-23: the drops' opacity x 32 (0: 1; an older add-on ignores them)
        *(uint*)(ptr + AtmosLayout.Stack.RainTick) = tick != 0 ? tick : 1u;
        *(float*)(ptr + AtmosLayout.Stack.RainAmount) = C(amount, 0f, 32f, 2f);
        *(float*)(ptr + AtmosLayout.Stack.RainStreak) = C(streak, 0.002f, 0.1f, 0.02f);
        *(float*)(ptr + AtmosLayout.Stack.RainThick) = C(thick, 0.0003f, 0.01f, 0.0015f);
        *(float*)(ptr + AtmosLayout.Stack.RainSpeed) = C(speed, 0.3f, 2f, 1f);
        *(float*)(ptr + AtmosLayout.Stack.RainCarry) = C(carry, 0f, 1f, 0.3f);
        *(float*)(ptr + AtmosLayout.Stack.RainBright) = C(bright, 0f, 2f, 1f);
        *(float*)(ptr + AtmosLayout.Stack.RainSplash) = C(splash, 0f, 1f, 0.25f);
        *(float*)(ptr + AtmosLayout.Stack.RainFar) = C(far, 8f, 40f, 20f);
        // ((1.157, add-on 1.151) bits 20-25 the drips' amount x 31.5, 26-31 the least drop of an edge: 0.5 m + 0.05 m a step)
        var dA = (uint)Math.Clamp(MathF.Round(C(dripAmount, 0f, 2f, 1f) * 31.5f), 0f, 63f);
        var dE = (uint)Math.Clamp(MathF.Round((C(dripEdge, 0.5f, 3.65f, 1.5f) - 0.5f) / 0.05f), 0f, 63f);
        // (only with the drips asked for: an add-on before 1.151 reads the whole word as the cap)
        *(uint*)(ptr + AtmosLayout.Stack.RainCap) = Math.Clamp(cap, 1000u, 400000u) | (on && drips ? (dA << 20) | (dE << 26) : 0u);
        *(float*)(ptr + AtmosLayout.Stack.RainWindX) = C(windX, -40f, 40f, 0f);
        *(float*)(ptr + AtmosLayout.Stack.RainWindZ) = C(windZ, -40f, 40f, 0f);
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }
    public uint RainfallStatus => Read(AtmosLayout.Stack.RainStatus);     // (the bits: rainfall.hpp on_present)
    public uint RainfallAlive => Read(AtmosLayout.Stack.RainAlive);       // drops drawn last frame
    public uint RainfallSkipped => Read(AtmosLayout.Stack.RainSkipped);   // bits 0-9 the game's rain draws skipped, 10-19 its vertices a draw / 4, 20-31 CPU us
    // (1.81 FM) the fluid's stage 2: its settings at 720-739 (the camera region's spare) under the fluid's own sequence at 808
    public void PublishFogFluid2(bool scenery, bool banks, bool fine, bool compare, float density, float height, float wisps, float bright,
        bool half = false)   // ((1.107) half: bit 5, the fine ground fog marched at half size; add-on 1.106)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.Stack.FmSeq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)(ptr + AtmosLayout.Camera.Fm2Flags) = 1u | (scenery ? 2u : 0u) | (banks ? 4u : 0u) | (fine ? 8u : 0u) | (fine && compare ? 16u : 0u)
            | (fine && half ? 32u : 0u);
        *(float*)(ptr + AtmosLayout.Camera.Fm2Density) = float.IsFinite(density) ? Math.Clamp(density, 0f, 8f) : 2f;
        *(float*)(ptr + AtmosLayout.Camera.Fm2Height) = float.IsFinite(height) ? Math.Clamp(height, 0.2f, 4f) : 1.5f;
        *(float*)(ptr + AtmosLayout.Camera.Fm2Wisps) = float.IsFinite(wisps) ? Math.Clamp(wisps, 0f, 1f) : 0.6f;
        *(float*)(ptr + AtmosLayout.Camera.Fm2Bright) = float.IsFinite(bright) ? Math.Clamp(bright, 0f, 4f) : 1f;
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }
    public uint FogFluid2Status => Read(AtmosLayout.Stack.Fm2Status);   // bit 0 asked, 1 the scenery gathered, 2 the fine fog drawn, 3 the G-buffer
                                                                        // not usable, 4 the flow mapping ran, 5 its shaders failed, 6 its textures
    public float FogFluidGpuFine => ptr == null ? -1f : Volatile.Read(ref *(float*)(ptr + AtmosLayout.Stack.FmGpuFine));
    public float FogFluidGpuScenery => ptr == null ? -1f : Volatile.Read(ref *(float*)(ptr + AtmosLayout.Stack.FmGpuScenery));
    public uint FogFluidStatus => Read(AtmosLayout.Stack.FmStatus);   // bit 0 an add-on with it, 1 asked, 2 stepped, 3 the march read it, 4 paused,
                                                                      // 5 shaders failed, 6 textures failed, 7 from rest lately, 8 no position
    public uint FogFluidSteps => Read(AtmosLayout.Stack.FmSteps);     // bits 0-7 steps last frame, 8-15 discs pushing, 16-31 frames it ran
    public float FogFluidGpuSolve => ptr == null ? -1f : Volatile.Read(ref *(float*)(ptr + AtmosLayout.Stack.FmGpuSolve));   // ms (-1: not measured)
    public float FogFluidGpuMarch => ptr == null ? -1f : Volatile.Read(ref *(float*)(ptr + AtmosLayout.Stack.FmGpuMarch));

    // (1.82 SS) sparkle on snow and sand, and steps that ripple the puddles (the add-on's sparkle.hpp; Sparkle.cs): the plugin's settings at
    // 1436-1471 and 1496 (the lamps' characters' spare) and its steps at 1504-1535 and 2716-2739 (the clouds' spare), under their own
    // sequence at 1436: 1440 the plugin's tick (Environment.TickCount64's low 32 bits; older than 3 s: gone), 1444 flags (bit 0 written, 1 the
    // sparkle on, 2 on Lightwarden's snow, 3 on the marked textures, 4 its test view, 8 steps ripple the puddles, bits 16-23 the steps sent),
    // 1448 strength, 1452 density, 1456 size, 1460 how clear the sky is (1 - cover), 1464 1496 1468 the player (world x y z), the steps two words
    // each: x | z << 16 (int16 cm from the player), the time it came down (TickCount64's low 16 bits, ms) | its height from the player << 16
    // (int8, 4 cm) | its weight << 24 (1-255). The add-on's status at 1500 (a plain word).
    public struct StepSent { public float X, Y, Z, Weight; public long TickMs; }
    public const int StepsMax = 7;
    public void PublishSparkle(bool on, bool onSnow, bool onPicked, bool test, bool tag, float strength, float density, float size, float clear,
        bool steps, Vector3 player, ReadOnlySpan<StepSent> list)
    {
        if (!Ensure()) return;
        var seqPtr = (uint*)(ptr + AtmosLayout.LampChara.SsSeq);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        var n = steps ? Math.Clamp(list.Length, 0, StepsMax) : 0;
        *(uint*)(ptr + AtmosLayout.LampChara.SsTick) = (uint)Environment.TickCount64;
        *(uint*)(ptr + AtmosLayout.LampChara.SsFlags) = 1u | (on ? 2u : 0u) | (on && onSnow ? 4u : 0u) | (on && onPicked ? 8u : 0u) | (on && test ? 16u : 0u)
            | (on && onPicked && tag ? 32u : 0u)   // (1.199) "Marks without a second draw" (add-on 1.191; an older add-on doesn't read the bit)
            | (steps ? 256u : 0u) | ((uint)n << 16);
        *(float*)(ptr + AtmosLayout.LampChara.SsStrength) = float.IsFinite(strength) ? Math.Clamp(strength, 0f, 4f) : 1f;
        *(float*)(ptr + AtmosLayout.LampChara.SsDensity) = float.IsFinite(density) ? Math.Clamp(density, 0f, 1f) : 0.5f;
        *(float*)(ptr + AtmosLayout.LampChara.SsSize) = float.IsFinite(size) ? Math.Clamp(size, 0.5f, 3f) : 1f;
        *(float*)(ptr + AtmosLayout.LampChara.SsClear) = float.IsFinite(clear) ? Math.Clamp(clear, 0f, 1f) : 1f;
        *(float*)(ptr + AtmosLayout.LampChara.StAnchorX) = steps ? player.X : 0f;
        *(float*)(ptr + AtmosLayout.LampChara.StAnchorY) = steps ? player.Y : 0f;
        *(float*)(ptr + AtmosLayout.LampChara.StAnchorZ) = steps ? player.Z : 0f;
        static uint I16(float v) => (uint)(ushort)(short)Math.Clamp((int)MathF.Round(float.IsFinite(v) ? v * 100f : 0f), -32767, 32767);
        var w = stackalloc uint[2 * StepsMax];
        for (var i = 0; i < 2 * StepsMax; ++i) w[i] = 0u;
        for (var i = 0; i < n; ++i)
        {
            var e = list[i];
            var dy = (uint)(byte)(sbyte)Math.Clamp((int)MathF.Round(float.IsFinite(e.Y - player.Y) ? (e.Y - player.Y) / 0.04f : 0f), -127, 127);
            var wt = (uint)Math.Clamp((int)MathF.Round(float.IsFinite(e.Weight) ? e.Weight * 255f : 0f), 1, 255);
            w[2 * i] = I16(e.X - player.X) | (I16(e.Z - player.Z) << 16);
            w[2 * i + 1] = ((uint)e.TickMs & 0xFFFFu) | (dy << 16) | (wt << 24);
        }
        for (var j = 0; j < 8; ++j) *(uint*)(ptr + (AtmosLayout.LampChara.StStep + 4 * j)) = w[j];
        for (var j = 0; j < 6; ++j) *(uint*)(ptr + (AtmosLayout.CloudsS.StStep2 + 4 * j)) = w[8 + j];
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }
    // bit 0 an add-on with it, 1 the glints drawn last frame, 2 their shader or targets failed, 3 marked draws drawn again, 4 the snow's cover
    // read, 5 the steps' rings in the puddles; 8-11 why the glints weren't drawn; 12-15 the steps' rings now; 16-31 marked draws last frame
    public uint SparkleStatus => Read(AtmosLayout.LampChara.SsStatus);



    public void Dispose()
    {
        if (ptr != null)
        {
            // ((1.191) the clouds' plain word: 0, so an older plugin loaded later in this game session (which never writes it) doesn't
            // inherit "Dimmed by the cloud above" with no way to turn it off; the block outlives the plugin)
            *(uint*)(ptr + AtmosLayout.WorldGi.CloudsX) = 0u;
            // gone: the add-on turns the fog off at its next frame
            var seqPtr = (uint*)(ptr + AtmosLayout.Fog.Seq);
            var seq = Volatile.Read(ref *seqPtr);
            if ((seq & 1u) != 0) seq++;
            Volatile.Write(ref *seqPtr, seq + 1);
            Thread.MemoryBarrier();
            *(ulong*)(ptr + AtmosLayout.Fog.PluginTick) = 0;
            *(uint*)(ptr + AtmosLayout.Fog.FogFlags) = 0;
            Thread.MemoryBarrier();
            Volatile.Write(ref *seqPtr, seq + 2);
            // (plugin 0.91) the camera gone too: the effects go back to their own settings
            var camSeq = (uint*)(ptr + AtmosLayout.Camera.Seq);
            var cs = Volatile.Read(ref *camSeq);
            if ((cs & 1u) != 0) cs++;
            Volatile.Write(ref *camSeq, cs + 1);
            Thread.MemoryBarrier();
            *(ulong*)(ptr + AtmosLayout.Camera.PluginTick) = 0;
            *(uint*)(ptr + AtmosLayout.Camera.Mode) = 0;
            Thread.MemoryBarrier();
            Volatile.Write(ref *camSeq, cs + 2);
            // (plugin 0.93) and the stack: the DoF shows its own blur again
            var stSeq = (uint*)(ptr + AtmosLayout.Stack.Seq);
            var ss = Volatile.Read(ref *stSeq);
            if ((ss & 1u) != 0) ss++;
            Volatile.Write(ref *stSeq, ss + 1);
            Thread.MemoryBarrier();
            *(ulong*)(ptr + AtmosLayout.Stack.PluginTick) = 0;
            *(uint*)(ptr + AtmosLayout.Stack.State) = 0;
            Thread.MemoryBarrier();
            Volatile.Write(ref *stSeq, ss + 2);
            // (plugin 0.94) and the leaves: off
            var lfSeq = (uint*)(ptr + AtmosLayout.Leaves.Seq);
            var ls = Volatile.Read(ref *lfSeq);
            if ((ls & 1u) != 0) ls++;
            Volatile.Write(ref *lfSeq, ls + 1);
            Thread.MemoryBarrier();
            *(ulong*)(ptr + AtmosLayout.Leaves.PluginTick) = 0;
            *(uint*)(ptr + AtmosLayout.Leaves.Flags) = 0;
            Thread.MemoryBarrier();
            Volatile.Write(ref *lfSeq, ls + 2);
            // (plugin 0.94) and the surfaces' region: the specular anti-aliasing and the snow off, no rain on the lens
            var suSeq = (uint*)(ptr + AtmosLayout.Surfaces.Seq);
            var su = Volatile.Read(ref *suSeq);
            if ((su & 1u) != 0) su++;
            Volatile.Write(ref *suSeq, su + 1);
            Thread.MemoryBarrier();
            *(ulong*)(ptr + AtmosLayout.Surfaces.PluginTick) = 0;
            *(uint*)(ptr + AtmosLayout.Surfaces.Flags) = 0;
            *(float*)(ptr + AtmosLayout.Surfaces.Rain) = 0f;
            *(float*)(ptr + AtmosLayout.Surfaces.Snow) = 0f;
            *(uint*)(ptr + AtmosLayout.Surfaces.RoofOk) = 0;
            Thread.MemoryBarrier();
            Volatile.Write(ref *suSeq, su + 2);
            // (0.99.8, effects DoF) and the effects' own depth: off
            var fxSeq = (uint*)(ptr + AtmosLayout.FxDof.Seq);
            var fx = Volatile.Read(ref *fxSeq);
            if ((fx & 1u) != 0) fx++;
            Volatile.Write(ref *fxSeq, fx + 1);
            Thread.MemoryBarrier();
            *(uint*)(ptr + AtmosLayout.FxDof.Flags) = 0;
            Thread.MemoryBarrier();
            Volatile.Write(ref *fxSeq, fx + 2);
            // (plugin 1.2) and gear polish and shine: off
            var gpSeq = (uint*)(ptr + AtmosLayout.Gear.Seq);
            var gp = Volatile.Read(ref *gpSeq);
            if ((gp & 1u) != 0) gp++;
            Volatile.Write(ref *gpSeq, gp + 1);
            Thread.MemoryBarrier();
            *(uint*)(ptr + AtmosLayout.Gear.Flags) = 0;
            *(float*)(ptr + AtmosLayout.Gear.Polish) = 0f;
            *(float*)(ptr + AtmosLayout.Gear.Shine) = 1f;
            *(float*)(ptr + AtmosLayout.Gear.HairPolish) = 0f;   // (plugin 1.3) and hair polish
            Thread.MemoryBarrier();
            Volatile.Write(ref *gpSeq, gp + 2);
            // (plugin 1.15) and the camera light: the game's
            var clSeq = (uint*)(ptr + AtmosLayout.CamLight.Seq);
            var cl = Volatile.Read(ref *clSeq);
            if ((cl & 1u) != 0) cl++;
            Volatile.Write(ref *clSeq, cl + 1);
            Thread.MemoryBarrier();
            *(uint*)(ptr + AtmosLayout.CamLight.Flags) = 0;
            *(float*)(ptr + AtmosLayout.CamLight.Scale) = 1f;
            *(float*)(ptr + AtmosLayout.CamLight.EyeScale) = 1f;   // (1.73 LX)
            Thread.MemoryBarrier();
            Volatile.Write(ref *clSeq, cl + 2);
            // (plugin 1.8) and the baked lamp shadows: off
            var lbSeq = (uint*)(ptr + AtmosLayout.LampBake.Seq);
            var lbs = Volatile.Read(ref *lbSeq);
            if ((lbs & 1u) != 0) lbs++;
            Volatile.Write(ref *lbSeq, lbs + 1);
            Thread.MemoryBarrier();
            *(ulong*)(ptr + AtmosLayout.LampBake.PluginTick) = 0;
            *(uint*)(ptr + AtmosLayout.LampBake.Flags) = 0;
            Thread.MemoryBarrier();
            Volatile.Write(ref *lbSeq, lbs + 2);
            // (plugin 0.96) and characters in lamp shadows: off (the lamps' maps back to the world's offset)
            var lcSeq = (uint*)(ptr + AtmosLayout.LampChara.Seq);
            var lc = Volatile.Read(ref *lcSeq);
            if ((lc & 1u) != 0) lc++;
            Volatile.Write(ref *lcSeq, lc + 1);
            Thread.MemoryBarrier();
            *(ulong*)(ptr + AtmosLayout.LampChara.PluginTick) = 0;
            *(uint*)(ptr + AtmosLayout.LampChara.Flags) = 0;
            Thread.MemoryBarrier();
            Volatile.Write(ref *lcSeq, lc + 2);
            // (plugin 1.18, review) and hair in the sun: off now, not after the add-on's 10 s wait
            var hsSeq = (uint*)(ptr + AtmosLayout.HairSun.Seq);
            var hs = Volatile.Read(ref *hsSeq);
            if ((hs & 1u) != 0) hs++;
            Volatile.Write(ref *hsSeq, hs + 1);
            Thread.MemoryBarrier();
            *(ulong*)(ptr + AtmosLayout.HairSun.PluginTick) = 0;
            *(uint*)(ptr + AtmosLayout.HairSun.Flags) = 0;
            Thread.MemoryBarrier();
            Volatile.Write(ref *hsSeq, hs + 2);
            // (1.21.2 review: L2) and the performance round's options: off now, not after the add-on's 10 s wait (the tick 0, the flags 0)
            var pgSeq = (uint*)(ptr + AtmosLayout.PerfGpu.Seq);
            var pg = Volatile.Read(ref *pgSeq);
            if ((pg & 1u) != 0) pg++;
            Volatile.Write(ref *pgSeq, pg + 1);
            Thread.MemoryBarrier();
            *(ulong*)(ptr + AtmosLayout.PerfGpu.PluginTick) = 0;
            *(uint*)(ptr + AtmosLayout.PerfGpu.Flags) = 0;
            Thread.MemoryBarrier();
            Volatile.Write(ref *pgSeq, pg + 2);
            // (plugin 1.21 mirror) and the mirror's cull and remembered world: off now, not after the add-on's 10 s wait
            var mrSeq = (uint*)(ptr + AtmosLayout.Mirror.Seq);
            var mr = Volatile.Read(ref *mrSeq);
            if ((mr & 1u) != 0) mr++;
            Volatile.Write(ref *mrSeq, mr + 1);
            Thread.MemoryBarrier();
            *(ulong*)(ptr + AtmosLayout.Mirror.PluginTick) = 0;
            *(uint*)(ptr + AtmosLayout.Mirror.Flags) = 0;
            Thread.MemoryBarrier();
            Volatile.Write(ref *mrSeq, mr + 2);
            // (plugin 1.20, review) and the GI's fill light and this frame's bounce: off now, not after the add-on's 10 s wait
            var gfSeq = (uint*)(ptr + AtmosLayout.GiFill.Seq);
            var gf = Volatile.Read(ref *gfSeq);
            if ((gf & 1u) != 0) gf++;
            Volatile.Write(ref *gfSeq, gf + 1);
            Thread.MemoryBarrier();
            *(ulong*)(ptr + AtmosLayout.GiFill.PluginTick) = 0;
            *(uint*)(ptr + AtmosLayout.GiFill.Flags) = 0;
            Thread.MemoryBarrier();
            Volatile.Write(ref *gfSeq, gf + 2);
            // (1.21 water, review) and the water's own shaders: off now, not after the add-on's 10 s wait (the tick 0, the flags 0)
            var woSeq = (uint*)(ptr + AtmosLayout.WaterOwn.Seq);
            var wo = Volatile.Read(ref *woSeq);
            if ((wo & 1u) != 0) wo++;
            Volatile.Write(ref *woSeq, wo + 1);
            Thread.MemoryBarrier();
            *(ulong*)(ptr + AtmosLayout.WaterOwn.PluginTick) = 0;
            *(uint*)(ptr + AtmosLayout.WaterOwn.Flags) = 0;
            Thread.MemoryBarrier();
            Volatile.Write(ref *woSeq, wo + 2);
            view?.SafeMemoryMappedViewHandle.ReleasePointer();
            ptr = null;
        }
        view?.Dispose();
        file?.Dispose();
        view = null;
        file = null;
    }
}
