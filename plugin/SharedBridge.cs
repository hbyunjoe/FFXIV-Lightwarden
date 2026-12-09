using System.IO.MemoryMappedFiles;
using System.Numerics;

namespace Lightwarden;

// Shared memory read by the Lightwarden ReShade add-on (same game process; the mapping keeps DoF Bridge's name).
// Layout (version 3) must match BridgeData in lightwarden_addon.cpp; the settings block at 256 must match Block in soft_shadows.hpp.
internal sealed unsafe class SharedBridge : IDisposable
{
    public const string MappingName = @"Local\FFXIVDofBridge.v1";
    private const uint Magic = 0x42464F44; // 'DOFB'
    private const uint Version = 3;

    private const int OffMagic = 0, OffVersion = 4, OffSequence = 8, OffMode = 12, OffDofOn = 16,
        OffAuthored = 20, OffFocus = 24, OffFNumber = 28, OffNearBlur = 32,
        OffPluginTick = 40, OffAddonTick = 48, OffAddonStatus = 56, OffAddonUniforms = 60,
        OffFoV = 64, OffAspect = 68, OffNear = 72,
        OffSpeakerValid = 76, OffSpeakerU = 80, OffSpeakerV = 84, OffCutCounter = 88, OffSpeakerDepth = 92,
        OffSunValid = 96, OffSunX = 100, OffSunY = 104, OffSunZ = 108, OffSunUp = 112, OffSkyX = 116, OffSkyY = 120, OffSkyZ = 124;
    public const int Size = 128;
    private const int WfSize = 128;   // (1.76 WF) scenery's see-through effects, 128-255 (the main view reaches it: 0-255)

    // Soft shadow block at offset 256 (must match Block in soft_shadows.hpp)
    private const int ShadowOffset = 256, ShadowSize = 2976;
    // add-on 0.70: the add-on writes its CPU time and the frame after the plugin's 2976 bytes (cpu_time.hpp); the view covers
    // them, and (v47, add-on 0.71) the plugin's anamorphic lens flare after those (3444-3459), (v48, add-on 0.73) its reflection
    // flags (3460), (v49, add-on 0.74) its sun shadow flags (3464), (v50, add-on 0.77) its GI flags (3468), (v51, add-on 0.79) wet
    // surfaces (3472-3491) and the add-on's status for them (3492), (v52, add-on 0.80) ripples (3496-3507) and their status (3508),
    // 3512-3691 free since 1.22 (see below)
    // Free since 1.22 (the prune: the plugin doesn't write them, the add-on neither reads nor writes them; the block's version stays):
    // - 2776-2863 (in the plugin's 2976 bytes): was sky occlusion (v40-v43, add-on 0.57-0.60, parked/sky-occlusion): its settings
    //   (2776 flags, 2780 range, 2784 budget, 2788 strength) and the add-on's numbers (2792-2863);
    // - 3512-3691: was the ray-tracing prototype (v53-v56, add-on 0.81-0.86, parked/ray-tracing): the DX12 bridge test's flags (3512)
    //   and the add-on's numbers for it (3516-3547), the scene capture's flags (3548) and numbers (3552-3623), the rays' flags (3624)
    //   and numbers (3628-3667), the ray traced sun shadows' flags (3668), sun disc (3672), offset (3676) and numbers (3680-3691).
    private const int ShadowViewSize = 3828;   // (v65, add-on 1.19) better noise 3820 and its status 3824; (v57, add-on 0.87) the autofocus at 3692-3715, (v58, add-on 0.88) the flare's sun 3716-3743,
                                               // (v59, add-on 0.89) effects before the UI and the motion for ReShade 3744-3767,
                                               // (v60, add-on 0.90) the effects on the game's light's status 3768-3779, the LUTs' 3780,
                                               // (v61, add-on 0.91) the tonemap's 3784; (v62, add-on 0.92) no new bytes: ao_flags
                                               // bit 1 (the AO steadier over time) and gi_flags bit 1 (the GI's new denoiser);
                                               // (v63, add-on 0.93) the shadows round 3788-3799 and the add-on's status for it 3800,
                                               // (v64, add-on 0.94) bent normals 3804-3815 and their status 3816 (the room ends at 3840)
                                               // (1.22 prune) free since 1.22: 3804-3819, was bent normals' flags, strength, specular
                                               // occlusion and status (parked); neither side writes or reads them. Free bits since 1.22:
                                               // gi_flags (3468) bit 0, was the glow light at eighth resolution (parked); refl_flags (3460)
                                               // bit 0, was rough surfaces' rays at half resolution, not re-used (parked). Free since 1.22:
                                               // 348 (float), was the distance where distant water faded into the game's own reflections
                                               // (parked; still written as 2000 for older add-ons, see PublishShadows); gi_flags (3468) bit 1,
                                               // was the GI's new denoiser (the only one since 1.22; still set for older add-ons)
    private const uint ShadowMagic = 0x4853574C; // 'LWSH'
    private const uint ShadowVersion = 65;   // (v65, add-on 1.19: better noise; an older add-on ignores the whole block)

    private readonly MemoryMappedFile file;
    private readonly MemoryMappedViewAccessor view;
    private readonly MemoryMappedViewAccessor shadowView;
    private readonly byte* basePtr;
    private readonly byte* shadowPtr;
    private uint sequence;
    private uint shadowSequence;

    public SharedBridge()
    {
        file = MemoryMappedFile.CreateOrOpen(MappingName, 4096, MemoryMappedFileAccess.ReadWrite);
        view = file.CreateViewAccessor(0, Size + WfSize, MemoryMappedFileAccess.ReadWrite);   // ((1.76 WF) + WfSize)
        byte* p = null;
        view.SafeMemoryMappedViewHandle.AcquirePointer(ref p);
        basePtr = p + view.PointerOffset;
        sequence = Volatile.Read(ref *(uint*)(basePtr + OffSequence)) & ~1u;

        shadowView = file.CreateViewAccessor(ShadowOffset, ShadowViewSize, MemoryMappedFileAccess.ReadWrite);
        byte* q = null;
        shadowView.SafeMemoryMappedViewHandle.AcquirePointer(ref q);
        shadowPtr = q + shadowView.PointerOffset;
        shadowSequence = Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.Sequence)) & ~1u;
    }

    // (1.76 WF) scenery's see-through effects take the scene's light (the add-on's wf.hpp): the option, its light, and the map's placed
    // effects near the camera as spheres (world centre, radius; at most 32: the first 10 at 176, the rest in the settings block's 3768-3943),
    // all under this region's own sequence. Spheres in eighths of a metre from origin (int16: +-4096 m)
    private uint wfSequence;
    public void PublishSceneryFx(bool on, bool view, bool compare, float strength, float ambNow, float eDay, float sunNow, float reach,
                                 Vector3 origin, IReadOnlyList<Vector4> spheres)
    {
        static float R(float v, float lo, float hi, float def) => float.IsFinite(v) ? Math.Clamp(v, lo, hi) : def;
        static short Q(float v) => (short)Math.Clamp(MathF.Round(float.IsFinite(v) ? v / 0.125f : 0f), -32767f, 32767f);
        var n = Math.Min(spheres.Count, 32);
        wfSequence = (Volatile.Read(ref *(uint*)(basePtr + MainLayout.SceneryFx.Seq)) & ~1u) + 1u;
        Volatile.Write(ref *(uint*)(basePtr + MainLayout.SceneryFx.Seq), wfSequence);
        *(uint*)(basePtr + MainLayout.SceneryFx.Flags) = (on ? 1u : 0u) | (view ? 2u : 0u) | (compare ? 4u : 0u) | ((uint)n << 8);
        *(float*)(basePtr + MainLayout.SceneryFx.Strength) = R(strength, 0f, 1f, 1f);
        *(float*)(basePtr + MainLayout.SceneryFx.AmbNow) = R(ambNow, 0f, 100f, 0f);
        *(float*)(basePtr + MainLayout.SceneryFx.EDay) = R(eDay, 0.001f, 100f, 0.3f);
        *(float*)(basePtr + MainLayout.SceneryFx.SunNow) = R(sunNow, 0f, 100f, 0f);
        *(float*)(basePtr + MainLayout.SceneryFx.Reach) = R(reach, 0f, 50f, 3f);
        *(float*)(basePtr + MainLayout.SceneryFx.Origin) = R(origin.X, -1e6f, 1e6f, 0f);
        *(float*)(basePtr + MainLayout.SceneryFx.Origin + 4) = R(origin.Y, -1e6f, 1e6f, 0f);
        *(float*)(basePtr + MainLayout.SceneryFx.Origin + 8) = R(origin.Z, -1e6f, 1e6f, 0f);
        for (int i = 0; i < 32; ++i)
        {
            var v = i < n ? spheres[i] : Vector4.Zero;
            short x = Q(v.X - origin.X), y = Q(v.Y - origin.Y), z = Q(v.Z - origin.Z), r = i < n ? (short)Math.Clamp((int)MathF.Ceiling(R(v.W, 0f, 4000f, 0f) / 0.125f), 1, 32767) : (short)0;
            // the four int16 (x, y, z, radius) as one little-endian 64-bit word
            var w = (ulong)(ushort)x | ((ulong)(ushort)y << 16) | ((ulong)(ushort)z << 32) | ((ulong)(ushort)r << 48);
            var j = i - 10;
            if (i < 10) *(ulong*)(basePtr + MainLayout.SceneryFx.Spheres + 8 * i) = w;
            else *(ulong*)(shadowPtr + MainLayout.Settings.WfSpheres + 8 * j) = w;
        }
        Volatile.Write(ref *(uint*)(basePtr + MainLayout.SceneryFx.Seq), wfSequence + 1u);
    }
    // (1.76 WF) the add-on's status (bit 0 it has the option, 1 on, 2 the light buffer seen, 3 a pass lit them, 4 the light buffer left out,
    // 5 effect draws taken, 6 spheres read) and counts (bits 0-11 draws taken, 12-19 passes, 20-27 spheres in use), last frame
    public uint SceneryFxStatus => Volatile.Read(ref *(uint*)(basePtr + MainLayout.SceneryFx.Status));
    public uint SceneryFxCounts => Volatile.Read(ref *(uint*)(basePtr + MainLayout.SceneryFx.Counts));

    public void PublishShadows(bool enabled, float softness, float sharpest, float maxCaster, int pcfTaps, int searchTaps,
        bool compare, bool temporal, float slopeBias, float constBiasMetres, float casterBias,
        bool contact, float contactLength, float contactStrength, float contactThickness, float contactMaxDistance,
        bool ao, float aoRadius, float aoAmount, float aoThickness, float aoFade, int aoQuality, int aoMode, bool aoFilter,
        bool gi, float giIntensity, float giRadius, float giThickness, int giQuality, uint giDebug, float giBounce,
        bool refl, float reflIntensity, int reflQuality, bool reflDebug, float reflThickness, float reflMaxRough, float giSky, float aoGame, float aoCrease,
        float casterWorld, bool reflWater, float waterRough, float waterSharp, float waterRipple,
        bool skin, int skinQuality, float skinSoftness, bool skinCompare,
        float worldAmbient, float giEffects, float giGlow, float giFalloff, float waterHaze, uint sceneDebug = 0,   // ((1.22 prune) waterGame: parked)
        float giGlowShadows = 0f, float giGlowSoft = 1f, float giGlowThick = 0.5f, float giGlowMinHeight = 0.2f,
        float waterSky = 1f,
        float fakeSpec = 1f, int lampMode = 0, float lampSize = 0f, int lampQuality = 1, bool lampTemporal = true,
        float lampWidest = 10f, Vector4[]? lampFades = null, int lampFadeCount = 0, float lampSharp = 1f, int lampMirror = 0,
        bool lampContact = false, float lampContactLength = 0.2f, float lampContactStrength = 0.9f, float lampContactThickness = 0.15f,
        float lampContactMax = 30f, bool lampProbe = false,
        uint capsuleFlags = 0, float capsuleStrength = 1f, float capsuleChars = 0.6f, float capsuleReach = 1f,
        uint transFlags = 0, float transStrength = 1f, float transReach = 6f, float charaLiftMm = 0f,
        uint transLampFlags = 0, float transLampStrength = 1f,   // (1.79 TL) the lamps' light through thin skin too
        uint hairFlags = 0, float hairStrength = 1f, float hairReachCm = 1.5f, float hairSpread = 0.35f, float hairDepthCoverage = 0.5f,
        float gameGlare = 1f, uint flareFlags = 0, float flareStrength = 1f, float flareThreshold = 4f, float flareGhosts = 1f, float flareHalo = 0.5f,
        float flareSoftness = 1f, float flareColour = 1f, float flareFringe = 1f,
        float flareOval = 0f, float flareStreak = 0f, float flareStreakLength = 1f, float flareStreakColour = 1f, uint reflFlags = 0, uint shadowFlags = 0, uint giFlags = 0,
        uint wetFlags = 0, float wetAmount = 0f, float wetPuddles = 0.4f, float wetPuddleSize = 3f, float wetDark = 1f,
        uint rippleFlags = 0, float rippleStrength = 1f, float rippleRain = 0f,   // ((1.22 prune) rtFlags .. rttOffsetCm: the ray-tracing prototype, parked)
        uint profFlags = 1,   // ((1.22 prune) skyFlags, skyRange, skyBudget, skyStrength: sky occlusion, parked)
        uint planarFlags = 0, uint waterFlags = 1,
        uint afFlags = 0, float afFocus = 0f, float afFNumber = 0f, float afU = 0.5f, float afV = 0.5f, uint afShot = 0,
        float flareSun = 1f, float flareOther = 1f, float flareFavour = 0f, float flareLimit = 0f, bool flareSunOn = false, bool flareSunOnly = false,
        float flareSunU = 0.5f, float flareSunV = 0.5f, uint postFlags = 4, uint aoFlags = 0,
        uint shadowFlags2 = 0, int shadowRays = 12, int shadowRaySteps = 12, float microStrength = 0.35f)   // ((1.22 prune) bentFlags, bentStrength, bentSpec: parked)
    {
        // The add-on keeps one of these values only inside its accepted range and otherwise falls back to its own default
        // (soft_shadows.hpp, fin()), so a value typed past a slider's end (Ctrl+click) snapped back to the default. Clamped to
        // that same range here instead (plugin 0.62.x; the newer fields below already were); NaN still gets the default.
        static float R(float v, float lo, float hi, float def) => float.IsFinite(v) ? Math.Clamp(v, lo, hi) : def;
        shadowSequence += 1;
        Volatile.Write(ref *(uint*)(shadowPtr + MainLayout.Settings.Sequence), shadowSequence);
        *(uint*)(shadowPtr + MainLayout.Settings.Magic) = ShadowMagic;
        *(uint*)(shadowPtr + MainLayout.Settings.Version) = ShadowVersion;
        *(uint*)(shadowPtr + MainLayout.Settings.Enabled) = enabled ? 1u : 0u;
        *(float*)(shadowPtr + MainLayout.Settings.Softness) = R(softness, 0f, 10f, 1f);
        *(float*)(shadowPtr + MainLayout.Settings.Sharpest) = R(sharpest, 0.25f, 8f, 1f);
        *(float*)(shadowPtr + MainLayout.Settings.MaxCaster) = R(maxCaster, 0.25f, 30f, 8f);
        *(uint*)(shadowPtr + MainLayout.Settings.PcfTaps) = (uint)Math.Clamp(pcfTaps, 8, 64);
        *(uint*)(shadowPtr + MainLayout.Settings.SearchTaps) = (uint)Math.Clamp(searchTaps, 4, 32);
        *(uint*)(shadowPtr + MainLayout.Settings.Compare) = compare ? 1u : 0u;
        *(uint*)(shadowPtr + MainLayout.Settings.Temporal) = temporal ? 1u : 0u;
        *(float*)(shadowPtr + MainLayout.Settings.SlopeBias) = R(slopeBias, 0f, 8f, 0.5f);
        *(float*)(shadowPtr + MainLayout.Settings.ConstBias) = R(constBiasMetres, 0f, 0.2f, 0.001f);
        *(float*)(shadowPtr + MainLayout.Settings.CasterBias) = R(casterBias, 0f, 4f, 1f);
        *(uint*)(shadowPtr + MainLayout.Settings.Contact) = contact ? 1u : 0u;
        *(float*)(shadowPtr + MainLayout.Settings.ContactLength) = R(contactLength, 0f, 2f, 0.15f);
        *(float*)(shadowPtr + MainLayout.Settings.ContactStrength) = R(contactStrength, 0f, 1f, 0.9f);
        *(float*)(shadowPtr + MainLayout.Settings.ContactThickness) = R(contactThickness, 0.01f, 2f, 0.15f);
        *(float*)(shadowPtr + MainLayout.Settings.ContactMaxDistance) = R(contactMaxDistance, 1f, 500f, 40f);
        *(uint*)(shadowPtr + MainLayout.Settings.ContactSteps) = 16;
        *(uint*)(shadowPtr + MainLayout.Settings.AoEnabled) = ao ? 1u : 0u;
        *(float*)(shadowPtr + MainLayout.Settings.AoRadius) = R(aoRadius, 0.05f, 10f, 1f);
        *(float*)(shadowPtr + MainLayout.Settings.AoAmount) = R(aoAmount, 0f, 4f, 0.8f);   // ((1.207.3) to 4; an add-on before 1.207.3 stops at 2)
        *(float*)(shadowPtr + MainLayout.Settings.AoThickness) = R(aoThickness, 0.05f, 10f, 1f);
        *(float*)(shadowPtr + MainLayout.Settings.AoCreaseDeg) = R(aoCrease, 0f, 30f, 0f);   // (1.88; an older add-on ignores it)
        *(float*)(shadowPtr + MainLayout.Settings.AoFade) = R(aoFade, 5f, 2000f, 120f);
        *(uint*)(shadowPtr + MainLayout.Settings.AoQuality) = (uint)Math.Clamp(aoQuality, 0, 5);
        *(uint*)(shadowPtr + MainLayout.Settings.AoMode) = (uint)Math.Clamp(aoMode, 0, 3);
        *(uint*)(shadowPtr + MainLayout.Settings.AoFilter) = aoFilter ? 1u : 0u;
        *(uint*)(shadowPtr + MainLayout.Settings.GiEnabled) = gi ? 1u : 0u;
        *(float*)(shadowPtr + MainLayout.Settings.GiIntensity) = R(giIntensity, 0f, 8f, 1f);
        *(float*)(shadowPtr + MainLayout.Settings.GiRadius) = R(giRadius, 0.25f, 30f, 4f);
        *(float*)(shadowPtr + MainLayout.Settings.GiThickness) = R(giThickness, 0.02f, 10f, 0.5f);
        *(uint*)(shadowPtr + MainLayout.Settings.GiQuality) = (uint)Math.Clamp(giQuality, 0, 3);
        *(uint*)(shadowPtr + MainLayout.Settings.GiDebug) = giDebug <= 2 ? giDebug : 0u;   // 1 GI only, 2 (add-on 0.29+) glow/effect light only
        *(uint*)(shadowPtr + MainLayout.Settings.AoFlags) = aoFlags & 0xFFFFFF7Eu;   // ((1.208.0) bit 6, 16-31: the AO on grass, leaves)   // ((1.151) bits 2, 3: smoother AO on characters, its compare;
        //   (1.207.3) bits 4, 5, 8-15: smoother AO on the ground, its compare, how much)
        //   // ao_flags: bit 0 the retired "skip the game's GTAO" test (plugin 0.17), bit 1 (v62) steadier over time
        *(float*)(shadowPtr + MainLayout.Settings.GiBounce) = R(giBounce, 0f, 1f, 0.5f);
        *(uint*)(shadowPtr + MainLayout.Settings.ReflEnabled) = refl ? 1u : 0u;
        *(float*)(shadowPtr + MainLayout.Settings.ReflIntensity) = R(reflIntensity, 0f, 4f, 1f);
        *(uint*)(shadowPtr + MainLayout.Settings.ReflQuality) = (uint)Math.Clamp(reflQuality, 0, 3);
        *(uint*)(shadowPtr + MainLayout.Settings.ReflDebug) = reflDebug ? 1u : 0u;
        *(float*)(shadowPtr + MainLayout.Settings.ReflThickness) = R(reflThickness, 0.02f, 5f, 0.4f);
        *(float*)(shadowPtr + MainLayout.Settings.ReflMaxRough) = R(reflMaxRough, 0f, 1f, 0.75f);
        *(float*)(shadowPtr + MainLayout.Settings.GiSky) = R(giSky, 0f, 4f, 0f);
        *(float*)(shadowPtr + MainLayout.Settings.AoGame) = R(aoGame, 0f, 1f, 0f);
        // 232..255: volumetric light, removed (plugin 0.17, add-on 0.19)
        for (var o = MainLayout.Settings.VolEnabled; o < MainLayout.Settings.VolIntensity + 4; o += 4) *(uint*)(shadowPtr + o) = 0u;
        *(float*)(shadowPtr + MainLayout.Settings.CasterWorld) = R(casterWorld, 0f, 4f, 1f);
        *(uint*)(shadowPtr + MainLayout.Settings.ReflWater) = reflWater ? 1u : 0u;
        *(float*)(shadowPtr + MainLayout.Settings.WaterRough) = R(waterRough, 0f, 1f, 0.05f);
        *(float*)(shadowPtr + MainLayout.Settings.WaterHazeV12) = 0f;
        *(float*)(shadowPtr + MainLayout.Settings.WaterSharp) = R(waterSharp, 1f, 2000f, 30f);
        *(float*)(shadowPtr + MainLayout.Settings.WaterRipple) = R(waterRipple, 0f, 32f, 4f);
        *(uint*)(shadowPtr + MainLayout.Settings.SkinEnabled) = skin ? 1u : 0u;
        *(uint*)(shadowPtr + MainLayout.Settings.SkinQuality) = (uint)Math.Clamp(skinQuality, 0, 3);
        *(float*)(shadowPtr + MainLayout.Settings.SkinSoftness) = R(skinSoftness, 0.1f, 4f, 1f);
        *(uint*)(shadowPtr + MainLayout.Settings.SkinCompare) = skinCompare ? 1u : 0u;
        *(float*)(shadowPtr + MainLayout.Settings.WorldAmbient) = Math.Clamp(worldAmbient, 0f, 2f);
        *(float*)(shadowPtr + MainLayout.Settings.GiEffects) = Math.Clamp(giEffects, 0f, 8f);
        *(float*)(shadowPtr + MainLayout.Settings.GiGlow) = Math.Clamp(giGlow, 0f, 16f);
        *(float*)(shadowPtr + MainLayout.Settings.GiFalloff) = Math.Clamp(giFalloff, 0.5f, 3f);
        // (1.22 prune) 348 free since 1.22 (was waterGame, distant water into the game's own reflections, parked); still written as 2000
        // ("never") for an add-on before 1.22, which would read 0 as its default of 40 m: drop this once 1.22's add-on is the oldest in use
        *(float*)(shadowPtr + MainLayout.Settings.FreedWaterGame1220) = 2000f;
        *(float*)(shadowPtr + MainLayout.Settings.WaterHaze) = Math.Clamp(waterHaze, 0f, 4f);
        *(uint*)(shadowPtr + MainLayout.Settings.SceneDebug) = sceneDebug <= 5 ? sceneDebug : 0u;   // ((1.151) 5: the AO alone, add-on 1.146)   // add-on 0.28+ (older add-ons ignore it)
        // v22 (add-on 0.29+): shadows for the GI's light from glows and effects
        *(float*)(shadowPtr + MainLayout.Settings.GiGlowShadows) = Math.Clamp(giGlowShadows, 0f, 1f);
        *(float*)(shadowPtr + MainLayout.Settings.GiGlowSoft) = Math.Clamp(giGlowSoft, 0.1f, 8f);
        *(float*)(shadowPtr + MainLayout.Settings.GiGlowThick) = Math.Clamp(giGlowThick, 0.05f, 5f);
        // v23 (add-on 0.31+): what sticks out of a surface less than this doesn't shadow it
        *(float*)(shadowPtr + MainLayout.Settings.GiGlowMinh) = Math.Clamp(giGlowMinHeight, 0f, 2f);
        // v24 (add-on 0.32+): the sky seen on screen in water reflections (brightness, 0 = off); light draws skipped by hand
        *(float*)(shadowPtr + MainLayout.Settings.WaterSky) = float.IsFinite(waterSky) ? Math.Clamp(waterSky, 0f, 4f) : 1f;
        // v27 (add-on 0.35): the game's fake specular highlights x this (1 = the game's)
        *(float*)(shadowPtr + MainLayout.Settings.FakeSpec) = float.IsFinite(fakeSpec) ? Math.Clamp(fakeSpec, 0f, 4f) : 1f;
        // v28 (add-on 0.39): lamp draws: 0 the game's, 1 Lightwarden's re-run, 2 compare, 3 shadows only
        *(uint*)(shadowPtr + MainLayout.Settings.LampMode) = (uint)Math.Clamp(lampMode, 0, 3);
        // v29 (add-on 0.40): soft lamp shadows, and the lamps whose shadows are fading in or out
        *(float*)(shadowPtr + MainLayout.Settings.LampSize) = float.IsFinite(lampSize) ? Math.Clamp(lampSize, 0f, 1f) : 0f;
        *(uint*)(shadowPtr + MainLayout.Settings.LampQuality) = (uint)Math.Clamp(lampQuality, 0, 3);
        *(uint*)(shadowPtr + MainLayout.Settings.LampFlags) = (lampTemporal ? 1u : 0u) | (lampProbe ? 2u : 0u);   // bit 1 (v33, add-on 0.45): measure the lamps' fixtures
        *(float*)(shadowPtr + MainLayout.Settings.LampWidest) = float.IsFinite(lampWidest) ? Math.Clamp(lampWidest, 1f, 40f) : 10f;
        // v30 (add-on 0.41): the smallest lamp shadow filter, shadow-map texels (0 with size 0 = the game's lookup)
        *(float*)(shadowPtr + MainLayout.Settings.LampSharp) = float.IsFinite(lampSharp) ? Math.Clamp(lampSharp, 0f, 8f) : 1f;
        // v31 (add-on 0.43): Lightwarden's own sharper character maps for this many of the nearest lamps
        *(uint*)(shadowPtr + MainLayout.Settings.LampMirror) = (uint)Math.Clamp(lampMirror, 0, 4);
        // v32 (add-on 0.44): contact shadows for the lamps Lightwarden draws
        *(uint*)(shadowPtr + MainLayout.Settings.LampContact) = lampContact ? 1u : 0u;
        *(float*)(shadowPtr + MainLayout.Settings.LampContactLength) = float.IsFinite(lampContactLength) ? Math.Clamp(lampContactLength, 0f, 1f) : 0.2f;
        *(float*)(shadowPtr + MainLayout.Settings.LampContactStrength) = float.IsFinite(lampContactStrength) ? Math.Clamp(lampContactStrength, 0f, 1f) : 0.9f;
        *(float*)(shadowPtr + MainLayout.Settings.LampContactThickness) = float.IsFinite(lampContactThickness) ? Math.Clamp(lampContactThickness, 0.01f, 2f) : 0.15f;
        *(float*)(shadowPtr + MainLayout.Settings.LampContactMax) = float.IsFinite(lampContactMax) ? Math.Clamp(lampContactMax, 1f, 500f) : 30f;
        for (var o = MainLayout.Settings.LampReserved; o < MainLayout.Settings.LampReserved + 12; o += 4) *(uint*)(shadowPtr + o) = 0u;
        // v35 (add-on 0.47): capsule shadows (bit 0 on, bit 1 the AO is only the capsules: a test view)
        *(uint*)(shadowPtr + MainLayout.Settings.CapsuleFlags) = capsuleFlags & 3u;
        *(float*)(shadowPtr + MainLayout.Settings.CapsuleStrength) = float.IsFinite(capsuleStrength) ? Math.Clamp(capsuleStrength, 0f, 2f) : 1f;
        *(float*)(shadowPtr + MainLayout.Settings.CapsuleChars) = float.IsFinite(capsuleChars) ? Math.Clamp(capsuleChars, 0f, 1f) : 0.6f;
        *(float*)(shadowPtr + MainLayout.Settings.CapsuleReach) = float.IsFinite(capsuleReach) ? Math.Clamp(capsuleReach, 0.1f, 4f) : 1f;
        // ((plugin 1.123) CapsuleReserved before, written 0: now the physical sun's disc, written with the flare's settings below)
        // v36 (add-on 0.49): sunlight through thin skin
        *(uint*)(shadowPtr + MainLayout.Settings.TransFlags) = transFlags & 3u;
        *(float*)(shadowPtr + MainLayout.Settings.TransStrength) = float.IsFinite(transStrength) ? Math.Clamp(transStrength, 0f, 8f) : 1f;
        *(float*)(shadowPtr + MainLayout.Settings.TransReach) = float.IsFinite(transReach) ? Math.Clamp(transReach, 0.5f, 50f) : 6f;
        // (1.79 TL, add-on 1.79; the bytes were free and zero before): the lamps' light through thin skin, bit 0 on, 1 compare; its strength
        *(uint*)(shadowPtr + MainLayout.Settings.TransLampFlags) = transLampFlags & 0xFFu;   // ((1.132.1) bits 2-7 too: 1.131.0 cut them off, so "GPose lights and the game's lamps" never reached the add-on)
        *(float*)(shadowPtr + MainLayout.Settings.TransLampStrength) = float.IsFinite(transLampStrength) ? Math.Clamp(transLampStrength, 0f, 8f) : 1f;
        // add-on 0.50 (still block v36; older add-ons ignore it): the characters' low-poly lift, mm
        *(float*)(shadowPtr + MainLayout.Settings.CharaLift) = float.IsFinite(charaLiftMm) ? Math.Clamp(charaLiftMm, 0f, 10f) : 0f;
        // v37 (add-on 0.52): hair (bit 0 light through hair, bit 1 the soft edges get the core's GI/AO, bit 2 the edges in ReShade's depth,
        // bit 3 (add-on 0.53) those edges' offsets to the core for Crashpad: motion and normals)
        // ((1.75.1 HS) bits 4, 5: the tips' shadow and its compare; (1.184) bits 8, 9 and 16-23: the depth without the camera's jitter;
        // (1.185) bit 10 and bits 24-31: its edges follow the picture)
        *(uint*)(shadowPtr + MainLayout.Settings.HairFlags) = hairFlags & 0xFFFF073Fu;
        *(float*)(shadowPtr + MainLayout.Settings.HairStrength) = float.IsFinite(hairStrength) ? Math.Clamp(hairStrength, 0f, 8f) : 1f;
        *(float*)(shadowPtr + MainLayout.Settings.HairReach) = float.IsFinite(hairReachCm) ? Math.Clamp(hairReachCm, 0.1f, 20f) : 1.5f;
        *(float*)(shadowPtr + MainLayout.Settings.HairSpread) = float.IsFinite(hairSpread) ? Math.Clamp(hairSpread, 0f, 1f) : 0.35f;
        *(float*)(shadowPtr + MainLayout.Settings.HairDepthCov) = float.IsFinite(hairDepthCoverage) ? Math.Clamp(hairDepthCoverage, 0.02f, 1f) : 0.5f;
        *(uint*)(shadowPtr + MainLayout.Settings.SceneFlags) = SceneFlags;   // (1.136; these bytes were free and 0 before: off)
        // v38 (add-on 0.54) / v39 (0.55): lens flare (bit 0 Lightwarden's, 1 hide the game's, 2 hand it to ReShade, 3 test view)
        *(uint*)(shadowPtr + MainLayout.Settings.FlareFlags) = flareFlags & 15u;
        *(float*)(shadowPtr + MainLayout.Settings.FlareStrength) = float.IsFinite(flareStrength) ? Math.Clamp(flareStrength, 0f, 4f) : 1f;
        *(float*)(shadowPtr + MainLayout.Settings.FlareThreshold) = float.IsFinite(flareThreshold) ? Math.Clamp(flareThreshold, 1f, 64f) : 4f;
        *(float*)(shadowPtr + MainLayout.Settings.FlareGhosts) = float.IsFinite(flareGhosts) ? Math.Clamp(flareGhosts, 0f, 4f) : 1f;
        *(float*)(shadowPtr + MainLayout.Settings.FlareHalo) = float.IsFinite(flareHalo) ? Math.Clamp(flareHalo, 0f, 4f) : 0.5f;
        *(float*)(shadowPtr + MainLayout.Settings.FlareSoftness) = float.IsFinite(flareSoftness) ? Math.Clamp(flareSoftness, 0.25f, 4f) : 1f;
        *(float*)(shadowPtr + MainLayout.Settings.FlareColour) = float.IsFinite(flareColour) ? Math.Clamp(flareColour, 0f, 2f) : 1f;
        // (1.47) the game's glare at its composite: 0 as the game draws it (and what every older plugin left here), else 1 + strength x 1000
        *(uint*)(shadowPtr + MainLayout.Settings.GlareStrength) = !float.IsFinite(gameGlare) || gameGlare >= 0.9995f ? 0u
            : 1u + (uint)MathF.Round(Math.Clamp(gameGlare, 0f, 1f) * 1000f);
        *(float*)(shadowPtr + MainLayout.Settings.FlareFringe) = float.IsFinite(flareFringe) ? Math.Clamp(flareFringe, 0f, 2f) : 1f;
        // v47 (add-on 0.71): the anamorphic lens flare (the oval: 0 round, 1 the frame's shape; the streak), after the add-on's fields
        *(float*)(shadowPtr + MainLayout.Settings.FlareOval) = R(flareOval, 0f, 2f, 0f);
        *(float*)(shadowPtr + MainLayout.Settings.FlareStreak) = R(flareStreak, 0f, 4f, 0f);
        *(float*)(shadowPtr + MainLayout.Settings.FlareStreakLen) = R(flareStreakLength, 0.25f, 4f, 1f);
        *(float*)(shadowPtr + MainLayout.Settings.FlareStreakColour) = R(flareStreakColour, 0f, 1f, 1f);
        // v48 (add-on 0.73): bit 0 was rough surfaces' reflection rays at half resolution (free since 1.22, parked); (add-on 0.99.6) bit 1 rough
        // surfaces' rays at half resolution, re-used between pixels;
        // (add-on 0.99.8) bit 2 rough reflections keep their brightness
        *(uint*)(shadowPtr + MainLayout.Settings.ReflFlags) = reflFlags;   // ((1.177, audit of Dec 2) no mask: & 255 cut bit 8, the history kept inside edges (1.172), which so never ran) // ((plugin 1.108) bit 7: newer gear's reflections in the game's own draw) // (plugin 0.98: bit 2 rough reflections keep their brightness; 1.0: bit 3 characters' gear reflects the screen;
                                                       // 1.9: bit 4 the research plan's reflection fixes, bit 5 their compare, left half without; 1.10: bit 6 the
                                                       // game's probe where the screen has nothing)
        // v49 (add-on 0.74): bit 0 the sun's shadow mask denoised
        *(uint*)(shadowPtr + MainLayout.Settings.ShadowFlags) = shadowFlags & 1u;
        // v50 (add-on 0.77): bit 0 was the glow light at eighth resolution (free since 1.22, parked); (v62, add-on 0.92) bit 1 the new denoiser
        // (since 1.22 always set by the plugin, for an older add-on; 1.22's add-on ignores it: the new denoiser is its only one)
        *(uint*)(shadowPtr + MainLayout.Settings.GiFlags) = giFlags & 127u;   // (plugin 0.97, add-on 0.99.6) bit 2 the glow shadows by re-used picks;
                                                                            // (1.26) bit 3 the depth pass as its eight dispatches; (1.164)
                                                                            // bit 4 moving characters keep their GI (add-on 1.154)
        // v51 (add-on 0.79): wet surfaces: bits 0 on, 1 only where the game makes it wet, 2 rings, 3 the test view; how wet (0..1), puddles
        // (0..1), puddle size (m), darkening (0..1); (plugin 1.20.1, add-on 1.20.2) bit 4: bits 8-15 hold how hard it rains now (0..255), the
        // rings' share of drops (they stop with the rain; the puddles dry over minutes); older add-ons ignore them; (1.31, add-on 1.31) bit 5
        // with bits 16-23 and 24-31 the first drops' share and a spot's wetness, bit 6 the game's own wetness asked for. (1.32.1) The mask
        // lets them through: 1.31.0 and 1.32.0 still had 1.20.1's 0xFF1F here, which cut bits 5, 6 and 16-31 off, so neither option reached
        // the add-on (tests\wetbits1321.py now holds every published flags word's mask against the bits the add-on reads). Bit 7: unused
        *(uint*)(shadowPtr + MainLayout.Settings.WetFlags) = wetFlags & 0xFFFFFF7Fu;
        *(float*)(shadowPtr + MainLayout.Settings.WetAmount) = R(wetAmount, 0f, 1f, 0f);
        *(float*)(shadowPtr + MainLayout.Settings.WetPuddles) = R(wetPuddles, 0f, 1f, 0.4f);
        *(float*)(shadowPtr + MainLayout.Settings.WetPuddleSize) = R(wetPuddleSize, 0.5f, 10f, 3f);
        *(float*)(shadowPtr + MainLayout.Settings.WetDark) = R(wetDark, 0f, 1f, 1f);
        // v52 (add-on 0.80): ripples on water: bit 0 on; their strength (0..2); how hard it rains on the water now (0..1)
        *(uint*)(shadowPtr + MainLayout.Settings.RippleFlags) = rippleFlags;   // ((1.177) no mask: & 0xFF07 cut bit 3 and bits 16-23, the rain's rings past the near water (1.175)) // ((1.104) bit 1 the wakes; (1.104.4) bit 2 the bow waves, bits 8-15 their strength x 100)
        *(float*)(shadowPtr + MainLayout.Settings.RippleStrength) = R(rippleStrength, 0f, 2f, 1f);
        *(float*)(shadowPtr + MainLayout.Settings.RippleRain) = R(rippleRain, 0f, 1f, 0f);
        // (1.22 prune) v53-v56 (add-on 0.81-0.86): the ray-tracing prototype's flags at 3512, 3548, 3624, 3668-3679: no longer written (free)
        // v57 (add-on 0.87, plugin 0.82): the autofocus director's choice: bit 0 chosen, 1 a cut this frame; focus (m), f-number,
        // the point on screen, the shot's size (1 close-up .. 4 wide)
        *(uint*)(shadowPtr + MainLayout.Settings.AfFlags) = afFlags & 3u;
        *(float*)(shadowPtr + MainLayout.Settings.AfFocus) = R(afFocus, 0f, 10000f, 0f);
        *(float*)(shadowPtr + MainLayout.Settings.AfFnumber) = R(afFNumber, 0f, 64f, 0f);
        *(float*)(shadowPtr + MainLayout.Settings.AfU) = R(afU, -1f, 2f, 0.5f);
        *(float*)(shadowPtr + MainLayout.Settings.AfV) = R(afV, -1f, 2f, 0.5f);
        *(uint*)(shadowPtr + MainLayout.Settings.AfShot) = Math.Min(afShot, 4u);
        // v58 (add-on 0.88, plugin 0.83): the flare's sun and other lights, favour the brightest, the crowded-scene limit, the sun on screen
        *(float*)(shadowPtr + MainLayout.Settings.FlareSun) = R(flareSun, 0f, 8f, 1f);
        *(float*)(shadowPtr + MainLayout.Settings.FlareOther) = R(flareOther, 0f, 4f, 1f);
        *(float*)(shadowPtr + MainLayout.Settings.FlareFavour) = R(flareFavour, 0f, 1f, 0f);
        *(float*)(shadowPtr + MainLayout.Settings.FlareLimit) = R(flareLimit, 0f, 1f, 0f);
        *(float*)(shadowPtr + MainLayout.Settings.FlareSunU) = R(flareSunU, -1f, 2f, 0.5f);
        *(float*)(shadowPtr + MainLayout.Settings.FlareSunV) = R(flareSunV, -1f, 2f, 0.5f);
        *(uint*)(shadowPtr + MainLayout.Settings.FlareSunFlags) = (flareSunOn ? 1u : 0u) | (flareSunOnly ? 2u : 0u);   // bit 1 (0.83.1): ghosts and halo from the sun alone
        // (plugin 1.118, add-on 1.117) the physical lens flare (2816-2847; FlarePhys.cs sets the fields below before this call)
        *(uint*)(shadowPtr + MainLayout.Settings.FpFlags) = FpFlags;   // ((plugin 1.122) all 32 bits: 28-31 the moon's strength)   // bits 0-3, the lens 8-11, the blades 16-23, (plugin 1.119) 4-7, our clouds 12-15, the lamps 24-27
        *(uint*)(shadowPtr + MainLayout.Settings.FpMore) = FpMore;   // (plugin 1.119) the lamps' and the veil's strengths, the ray's share, the reach
        *(float*)(shadowPtr + MainLayout.Settings.FpStrength) = R(FpStrength, 0f, 4f, 1f);
        *(float*)(shadowPtr + MainLayout.Settings.FpGameplay) = R(FpGameplay, 0f, 4f, 1f);
        *(float*)(shadowPtr + MainLayout.Settings.FpDirt) = R(FpDirt, 0f, 2f, 0f);   // (plugin 1.120)
        *(float*)(shadowPtr + MainLayout.Settings.FpSunDisc) = R(FpSunDisc, 0f, 1f, 0f);   // (plugin 1.123)
        *(float*)(shadowPtr + MainLayout.Settings.FpCoat) = R(FpCoat, 0f, 1f, 0.5f);
        *(float*)(shadowPtr + MainLayout.Settings.FpFnumber) = R(FpFNumber, 0.7f, 32f, 2.8f);
        *(float*)(shadowPtr + MainLayout.Settings.FpSun) = R(FpSun, 0f, 1.0e7f, 0f);
        *(float*)(shadowPtr + MainLayout.Settings.FpSunR) = R(FpSunR, 0f, 4f, 1f);
        *(float*)(shadowPtr + MainLayout.Settings.FpSunB) = R(FpSunB, 0f, 4f, 1f);
        // v59 (add-on 0.89, plugin 0.84): bit 0 ReShade's effects before the game's UI, 1 keep the target's alpha, 2 the game's motion
        // for ReShade (the add-on writes its status after it: 3748-3767)
        // v60 (add-on 0.90, plugin 0.85): bit 3 ReShade's effects on the game's light (status 3768-3779)
        *(uint*)(shadowPtr + MainLayout.Settings.PostFlags) = postFlags & 31u;   // (1.28) bit 4 the frame before the UI handed to OptiScaler
        // v63 (add-on 0.93, plugin 0.88): bit 0 exact placement, bit 1 rays towards the sun's disc, bit 2 micro-shadowing; the rays
        // a pixel and the steps a ray; micro-shadowing's strength (the add-on's status at 3800)
        *(uint*)(shadowPtr + MainLayout.Settings.ShadowFlags2) = shadowFlags2;   // ((1.178) no mask: bit 4 and bits 8-15, even soft edges) // ((1.165) bit 3: contact shadows finer near the contact)
        *(uint*)(shadowPtr + MainLayout.Settings.ShadowRays) = (uint)Math.Clamp(shadowRays, 1, 32) | ((uint)Math.Clamp(shadowRaySteps, 2, 32) << 8);
        *(float*)(shadowPtr + MainLayout.Settings.MicroStrength) = R(microStrength, 0f, 1f, 0.35f);
        // ((1.22 prune) v64's bent normals at 3804-3815 (add-on 0.94, plugin 0.89; the add-on's status at 3816): parked, no longer written)
        // (plugin 1.33, add-on 1.33; no version step) those bytes are the overcast light's add-on options: how much of the GI's fill goes
        // under a roof (0..1), how much of the haze's sky light does (0..1), the roughness added to the reflections' rays (0..0.3). 0: off.
        // The add-on reads them only while the surfaces' flags say this plugin writes them (AtmosBridge.PublishSurfaces, bit 5)
        *(float*)(shadowPtr + MainLayout.Settings.OvFill) = R(OvFill, 0f, 1f, 0f);
        *(float*)(shadowPtr + MainLayout.Settings.OvHaze) = R(OvHaze, 0f, 1f, 0f);
        *(float*)(shadowPtr + MainLayout.Settings.OvRough) = R(OvRough, 0f, 0.3f, 0f);
        // (plugin 1.36, add-on 1.36; no version step) the contact shadows' thickness as a share of the pixel's distance from the camera,
        // the sun's and the lamps' (0: off, the metres above; else 0.001-0.05). An older add-on doesn't read these bytes
        *(float*)(shadowPtr + MainLayout.Settings.ContactShare) = ContactShare > 0f ? R(ContactShare, 0.001f, 0.05f, 0f) : 0f;
        *(float*)(shadowPtr + MainLayout.Settings.LampContactShare) = LampContactShare > 0f ? R(LampContactShare, 0.001f, 0.05f, 0f) : 0f;
        // v65 (add-on 1.19, plugin 1.19): better noise: bit 0 on, 1 compare, 2 the passes chosen by hand (bits 8-23) (the add-on's
        // status at 3824)
        *(uint*)(shadowPtr + MainLayout.Settings.NoiseFlags) = NoiseFlags & 0x00FFFF07u;
        // (1.22 prune) v40-v43 (add-on 0.57-0.60): sky occlusion's settings at 2776-2791: no longer written (free)
        // v44 (add-on 0.61): GPU time per feature (bit 0 measure); bit 1 (plugin 0.66, add-on 0.70) CPU time and the frame
        *(uint*)(shadowPtr + MainLayout.Settings.ProfFlags) = profFlags & 3u;
        // v45 (add-on 0.61): planar water reflections, prototype (bit 0 on, bits 1-2 debug view, bit 3 use it in the water)
        *(uint*)(shadowPtr + MainLayout.Settings.PlanarFlags) = planarFlags;   // ((1.177) no mask: & 262143 cut bits 18-25, pixel-projected reflections and steady sloped water (1.170)) // ((1.127) bit 16 far scenery)   // ((plugin 1.125) bits 9-11; (1.126) 12-15 the remembered mirror's seconds)   // (bit 6: the water's source view, plugin 0.64; bit 7: no sky drawn into the mirror, plugin 0.65; bit 8: glows in the mirror, plugin 0.72)
        // v46 (add-on 0.62): water reflections' remembered sky (bit 0 on; bits 8-15 a count bumped when the sky jumps: it starts again)
        *(uint*)(shadowPtr + MainLayout.Settings.WaterFlags) = waterFlags & 0xFFFFFF01u;   // bit 0, the epoch (8-15), the travel (16-31)
        var nf = lampFades == null ? 0 : Math.Clamp(lampFadeCount, 0, Math.Min(16, lampFades.Length));
        for (var i = 0; i < nf; i++)
        {
            var f = lampFades![i];
            var p = (float*)(shadowPtr + MainLayout.Settings.LampFade + i * 16);
            p[0] = f.X; p[1] = f.Y; p[2] = f.Z; p[3] = Math.Clamp(f.W, 0f, 1f);
        }
        *(uint*)(shadowPtr + MainLayout.Settings.LampFadeCount) = (uint)nf;
        *(ulong*)(shadowPtr + MainLayout.Settings.PluginTick) = (ulong)Environment.TickCount64;
        shadowSequence += 1;
        Volatile.Write(ref *(uint*)(shadowPtr + MainLayout.Settings.Sequence), shadowSequence);
    }

    /// <summary>Soft shadows: 0 add-on not seen, 1 waiting, 2 replaced but idle, 3 active, 4 compile error, 5 game shader changed.</summary>
    public uint ShadowStatus
    {
        get
        {
            var tick = Volatile.Read(ref *(ulong*)(shadowPtr + MainLayout.Settings.AddonTick));
            if (tick == 0 || (ulong)Environment.TickCount64 - tick > 1000) return 0;
            return Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.AddonStatus));
        }
    }

    public uint ShadowReplaced => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.Replaced));
    public uint ShadowDraws => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.Draws));
    public uint AoRuns => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.AoRuns));
    public uint AoReaders => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.AoSubst));
    public uint GiRuns => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.GiRuns));
    public uint GiReaders => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.GiSubst));
    public uint ReflRuns => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.ReflRuns));
    public uint ReflDraws => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.ReflSubst));
    public uint WaterRuns => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.WaterRuns));
    public uint SkinDraws => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.SkinDraws));
    /// <summary>0 not replaced yet, 1 replaced, 2 compile error, 3 game shader changed.</summary>
    public uint SkinStatus => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.SkinStatus));
    public uint WaterDraws => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.WaterSubst));
    /// <summary>Water haze (add-on 0.25+): bit 0 matched to the game's fog pass, bit 1 its own depth buffer read (0.25.1+).</summary>
    public uint WaterFog => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.WaterFog));
    /// <summary>Debug views (add-on 0.28+): bit 0 a view replaced the scene last frame, bit 1 the light buffers were cleared.</summary>
    public uint SceneDebugStatus => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.SceneDebugStatus));
    /// <summary>World ambient: bit 0 per-object layout known, 1 background-pass layout known, 2 background pass failed.</summary>
    public uint AmbStatus => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.AmbStatus));
    public uint AmbObjects => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.AmbObjects));
    public uint AmbFull => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.AmbFull));
    public uint AmbMissing => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.AmbMissing));
    public uint AmbCostUs => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.AmbCostUs));
    // v24 (add-on 0.32+): light-draw bisect test. Light-pass draws last frame (pixel shaders binding g_LightParam),
    // and the first skipped draw's pixel shader and g_LightParam (first 128 bytes, re-read every 15 frames)
    // v25 (add-on 0.33+): light-buffer test readouts and the sweep (find the lights at a spot)
    /// <summary>The first skipped draw: bit 0 binds g_LightParam, bit 1 overwrites the buffers (blending off), bit 2 they were cleared for it.</summary>
    /// <summary>0 idle, 1 measuring, 2 done, 3 failed, 4 stopped.</summary>
    /// <summary>Bit 0 the number of light draws changed while measuring, bit 1 the light buffers couldn't be read.</summary>

    /// <summary>Add-on 0.35+: the game's fake-specular draws last frame (the light pass's first draw; 0 = none seen).</summary>
    public uint FakeDraws => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.FakeDraws));
    // add-on 0.38: lamps the game drew with shadows last frame (with a scenery map; with only a character map; of
    // those, the ones darkened by the game's AO too), and the add-on's version (0.<minor>, 0 = older than 0.38)
    public uint LampStaticDraws => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.LampStaticDraws));
    public uint LampDynamicDraws => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.LampDynamicDraws));
    public uint AddonMinor => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.AddonMinor));
    // add-on 0.39: lamp draws Lightwarden re-ran last frame, the ones it left to the game, and the re-run's status
    // (bit 0 shader ready, 1 compile failed, 2 resources failed)
    public uint LampRerun => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.LampRerun));
    public uint LampSkipped => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.LampSkipped));
    public uint LampStatus => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.LampStatus));
    /// <summary>Add-on 0.42: why lamp draws were left to the game last frame, 8 bits each: bindings, constant buffer
    /// offsets, render targets, depth/stencil writes and other.</summary>
    public uint LampSkipWhy => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.LampSkipWhy));
    /// <summary>Add-on 0.42: the last pixel shader (CRC-32) left to the game, 0 none.</summary>
    public uint LampSkipCrc => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.LampSkipCrc));
    /// <summary>Add-on 0.42: of LampRerun, the draws into the game's lamp shadow masks.</summary>
    public uint LampMaskRerun => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.LampMaskRerun));
    /// <summary>Add-on 0.43: lamps given a sharper character map last frame (bits 0-7), the largest scale x 10 (bits 8-15).</summary>
    public uint LampMirrored => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.LampMirrored));
    /// <summary>Add-on 0.43: video memory those maps hold (MB).</summary>
    public uint LampMirrorMb => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.LampMirrorMb));
    // v33 (add-on 0.45): the lamps' fixtures, the most recent measurements first; v34 (add-on 0.46): 16 floats each, with
    // the share of directions blocked within 1 m (a lantern-sized fixture) and those hits' 50 / 95 % distances
    public readonly record struct LampProbe(Vector3 Position, float Near, float Far, float Frac, float FracNear,
        float S25, float S50, float S95, float FracSmall, float M50, float M95, float Age, int Dirs);
    public uint LampProbeSeq => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.LampProbeSeq));
    public int ReadLampProbes(Span<LampProbe> dst)
    {
        var n = (int)Math.Min(Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.LampProbeCount)), 16u);
        n = Math.Min(n, dst.Length);
        for (var i = 0; i < n; i++)
        {
            var f = (float*)(shadowPtr + MainLayout.Settings.LampProbe + i * 64);
            dst[i] = new LampProbe(new Vector3(f[0], f[1], f[2]), f[3], f[4], f[5], f[6], f[7], f[8], f[9], f[10], f[11], f[12], f[13], (int)f[14]);
        }
        return n;
    }

    /// <summary>Add-on 0.47: characters the AO pass darkened around last frame (capsule shadows).</summary>
    public uint CapsuleDrawn => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.CapsuleDrawn));
    /// <summary>Add-on 0.47: bit 0 the capsules' shared memory is open, 1 the plugin is writing it, 2 the GPU buffer failed,
    /// 3 the AO ran with them last frame.</summary>
    public uint CapsuleStatus => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.CapsuleStatus));
    /// <summary>Add-on 0.49: sun passes the light through thin skin was added to last frame.</summary>
    public uint TransDrawn => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.TransDrawn));
    /// <summary>Add-on 0.49: draws copied into its character map last frame.</summary>
    public uint TransCopied => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.TransCopied));
    /// <summary>(1.136, add-on 1.131) Bit 0: the add-on's passes follow the scene's size inside the game's buffers (DLSS and FSR
    /// upscaling). Set by the plugin before PublishShadows, which writes it.</summary>
    public uint SceneFlags;
    /// <summary>(1.136, add-on 1.131) The scene's size as the game's G-buffer pass drew it: bits 0-12 height, 13-25 width, 26 smaller
    /// than its buffers, 27 the switch reached the add-on, 28 a pass worked at the smaller size last frame. 0: not seen yet.</summary>
    public uint SceneSeen => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.SceneSeen));
    /// <summary>Add-on 0.49: the game's character map size (texels) last frame, 0 none.</summary>
    public uint TransRegion => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.TransRegion));
    /// <summary>Add-on 0.49: bits 0-7 why it didn't run (0 ran or off, 1 no character map copy, 2 constant buffers with offsets,
    /// 3 the sun pass writes stencil, 4 not the light buffers, 5 shader or textures failed, 6 no sun pass), 8-15 shader status
    /// (bit 8 ready, 9 compile failed, 10 resources failed).</summary>
    public uint TransStatus => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.TransStatus));
    /// <summary>(1.79 TL) The lamps' light through skin, last frame: bit 0 asked, 1 added, 2 no mapped lamps, 3 no lamps' list or cubes,
    /// 4 not drawn, 7 always (an add-on that knows it: 1.79+); 8-11 the mapped lamps used.</summary>
    public uint TransLampStatus => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.TransLampStatus));
    /// <summary>Add-on 0.52: semi-transparent sun passes the light through hair (the soft edges) was added to last frame.</summary>
    public uint HairSemiDrawn => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.HairSemiDrawn));
    /// <summary>Add-on 0.52: bits 0-7 why the edges' pass didn't run (as TransStatus; 6 = no semi-transparent pass), 8-15 the edge
    /// module (bit 8 shaders ready, 9 compile failed, 10 the edges got the core's GI, 11 its AO, 12 the semi-transparent pass seen).</summary>
    public uint HairSemiStatus => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.HairSemiStatus));
    /// <summary>Add-on 0.52: semi-transparent material draws that read the core's GI/AO last frame.</summary>
    public uint HairEdgeSubst => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.HairEdgeSubst));
    /// <summary>Add-on 0.52: 0 off, 1 ReShade's depth has the hair edges, 2 no ReShade depth found, 3 sizes differ (or not the main
    /// window), 4 bound but no semi-transparent block last frame, 5 failed, 6 ReShade's effects aren't on Direct3D 11.</summary>
    public uint HairDepthStatus => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.HairDepthStatus));
    /// <summary>Add-on 0.54/0.55: lens flare. Bits 0-7 last frame: 0 drawn into the game's picture, 1 handed to ReShade, 2 the game's
    /// flare hidden, 3 the game's glare composite seen, 4-7 why not (0 drawn or off, 1 the composite's target isn't taken for the HDR
    /// scene, 3 shaders or textures failed, 4 constant buffer bound with an offset, 5 no composite, 6 another Lightwarden hook skipped
    /// the composite, 7 ReShade hasn't taken the flare's texture yet); 8-15 shaders (bit 8 ready, 9 compile failed, 10 textures
    /// failed, until made); 16 an effect reads it (Lightwarden_LensFlare.fx loaded), 17 its texture is bound in ReShade.</summary>
    public uint FlareStatus => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.FlareStatus));
    /// <summary>(plugin 1.118, add-on 1.117) the physical lens flare's settings, written with the next PublishShadows (FlarePhys.cs):
    /// flags bit 0 Physical, 1 only in cutscenes and GPose, 2 outlines, 3 compare, bits 8-15 the lens, 16-23 the camera's blades.</summary>
    public uint FpFlags;
    public float FpDirt;   // (plugin 1.120)
    public float FpSunDisc;   // (plugin 1.123) the physical sun's disc (0 off)
    public float FpStrength = 1f, FpGameplay = 1f, FpCoat = 0.5f, FpFNumber = 2.8f, FpSun, FpSunR = 1f, FpSunB = 1f;
    /// <summary>(add-on 1.117) the physical flare, last frame: bits 0-7 the ghosts drawn, 8-10 the f-number's source (1 the game's,
    /// 2 the camera's, 3 Lightwarden_DoF.fx's, 4 the plugin's Camera f-number), 11 the starburst ready, 12 the game's depth read, 13 ran,
    /// 14 shaders ready, 15 they failed, 16-19 why not (FlarePhys.cs), 20-23 the blades used, 24-31 the lens.</summary>
    public uint FlarePhysStatus => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.FpStatus));
    /// <summary>(plugin 1.119, add-on 1.118) the second word: bits 0-3 the lamps kept, 4-11 those ranked, 12 the exposure read, 13 more lamps
    /// than the list holds, 14 the ray used for the sun, 15 the sun's place from its direction, 16-31 the veil x 10000 (x the average).</summary>
    public uint FlarePhysStatus2 => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.FpStatus2));
    /// <summary>(plugin 1.119) main block 2860: bits 0-7 the lamps' strength x 64, 8-15 the veil's x 64, 16-23 the ray's share x 255,
    /// 24-31 the off-screen reach x 100 (FlarePhys.cs packs it).</summary>
    public uint FpMore;
    public float FlarePhysFNumber => Volatile.Read(ref *(float*)(shadowPtr + MainLayout.Settings.FpFnumberUsed));
    public float FlarePhysVisible => Volatile.Read(ref *(float*)(shadowPtr + MainLayout.Settings.FpVisible));

    // (1.22 prune) sky occlusion's numbers (add-on 0.57-0.60, 2792-2863: SkyStatus .. SkyDirect): parked, no longer read

    /// <summary>Add-on 0.61: GPU time per feature. Status bit 0 measuring, 1 queries made, 2 the last frame read ran out of
    /// timestamps, 3 failed, 16-31 features that hit their per-frame cap (their time is a lower bound). Ms per frame per feature
    /// (the add-on's lw_prof::Id order; below 0 not seen lately), and their total.</summary>
    public uint ProfStatus => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.ProfStatus));
    public float ProfMs(int i) => i >= 0 && i < 16 ? Volatile.Read(ref *(float*)(shadowPtr + MainLayout.Settings.ProfMs + 4 * i)) : -1f;
    public float ProfTotal => Volatile.Read(ref *(float*)(shadowPtr + MainLayout.Settings.ProfTotal));
    /// <summary>Add-on 0.70: CPU time and the frame (its cpu_time.hpp), written by the add-on after the plugin's 2976 bytes; read them
    /// only with AddonMinor 70 or newer. Status bit 0 the handlers timed now, 1 a window measured, 2 the GPU's load read, 3 the
    /// threads' loads read, 4 no GPU counters, 5 the game's start measured, 6 the last window's handlers timed throughout.
    /// Times are over the last window (about a second): ms a frame; loads in %.</summary>
    public uint CpuStatus => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.CpuStatus));
    public float CpuMs => Volatile.Read(ref *(float*)(shadowPtr + MainLayout.Settings.CpuMs));
    public float CpuMsRender => Volatile.Read(ref *(float*)(shadowPtr + MainLayout.Settings.CpuMsRender));
    public float FrameMs => Volatile.Read(ref *(float*)(shadowPtr + MainLayout.Settings.FrameMs));
    public float FrameMsMax => Volatile.Read(ref *(float*)(shadowPtr + MainLayout.Settings.FrameMsMax));
    public uint FrameCount => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.FrameCount));
    public uint FrameSlow => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.FrameSlow));
    public float GpuLoad => Volatile.Read(ref *(float*)(shadowPtr + MainLayout.Settings.GpuLoad));
    public float GpuLoadMax => Volatile.Read(ref *(float*)(shadowPtr + MainLayout.Settings.GpuLoadMax));
    public string GpuLoadMaxType => ReadText(3012, 16);
    public float RenderLoad => Volatile.Read(ref *(float*)(shadowPtr + MainLayout.Settings.RenderLoad));
    public uint RenderTid => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.RenderTid));
    public float ProcessLoad => Volatile.Read(ref *(float*)(shadowPtr + MainLayout.Settings.ProcessLoad));
    public uint TopTid(int i) => i >= 0 && i < 4 ? Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.TopTid + 4 * i)) : 0u;
    public float TopLoad(int i) => i >= 0 && i < 4 ? Volatile.Read(ref *(float*)(shadowPtr + MainLayout.Settings.TopLoad + 4 * i)) : 0f;
    public string TopName(int i) => i >= 0 && i < 4 ? ReadText(3072 + 24 * i, 24) : "";
    public float HandlerMs(int i) => i >= 0 && i < 32 ? Volatile.Read(ref *(float*)(shadowPtr + MainLayout.Settings.HandlerMs + 4 * i)) : -1f;
    public float HandlerCalls(int i) => i >= 0 && i < 32 ? Volatile.Read(ref *(float*)(shadowPtr + MainLayout.Settings.HandlerCalls + 4 * i)) : -1f;
    public float StartS => Volatile.Read(ref *(float*)(shadowPtr + MainLayout.Settings.StartS));
    public float StartCpuS => Volatile.Read(ref *(float*)(shadowPtr + MainLayout.Settings.StartCpuS));
    public float StartShaderS => Volatile.Read(ref *(float*)(shadowPtr + MainLayout.Settings.StartShaderS));
    public uint StartShaders => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.StartShaders));

    // a NUL-terminated UTF-8 string the add-on wrote (at most max bytes)
    private string ReadText(int offset, int max)
    {
        var n = 0;
        while (n < max && *(shadowPtr + offset + n) != 0) n++;
        return n == 0 ? "" : System.Text.Encoding.UTF8.GetString(shadowPtr + offset, n);
    }
    /// <summary>Add-on 0.61 (v45): planar water reflections, prototype. Status bit 0 shaders ready, 1 compile failed, 2 resources
    /// failed, 3 Direct3D 11.1 offsets, 4 the water's plane known, 5 the mirror drawn last frame, 6 its debug view drawn, 7 used in
    /// the water, 8-11 why nothing was drawn (1 off, 2 no water in view, 3 no G-buffer pass, 4 failed, 5 no D3D 11.1 offsets,
    /// 6 the water's plane not measured, 7 no camera), 12-15 the last reason a draw was left out. Draws redrawn and left out last
    /// frame, their CPU microseconds, the water's height (m) and its share of the screen's grid.</summary>
    public uint PlanarStatus => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.PlanarStatus));
    // add-on 0.79: wet surfaces: bit 0 shaders ready, 1 compile failed, 2 resources failed, 3 drawn last frame; 8-11 why not
    public uint WetStatus => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.WetStatus));
    public uint RippleStatus => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.RippleStatus));
    // (1.22 prune) the ray-tracing prototype's numbers (add-on 0.81-0.86, 3516-3691: RtStatus .. RttShadowRes): parked, no longer read
    // (v59, add-on 0.89) ReShade's effects before the UI, the game's motion for ReShade
    public uint PostStatus => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.PostStatus));
    public uint PostCrc => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.PostCrc));
    public uint PostTarget => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.PostTarget));
    public uint PostFormats => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.PostFormats));
    public uint MotionStatus => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.MotionStatus));
    // (v60, add-on 0.90) ReShade's effects on the game's light
    public uint SceneStatus => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.SceneStatus));
    public uint SceneTarget => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.SceneTarget));
    public uint SceneFormat => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.SceneFormat));
    public uint LutStatus => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.LutStatus));
    public uint ToneStatus => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.ToneStatus));   // (v61, add-on 0.91) Lightwarden's tonemap
    /// <summary>(v63, add-on 0.93) bit 0 a ray variant usable, 1 rays used lately, 2 micro-shadowing applied lately, 3 / 4 the
    /// cascades' / the character map's ray variant unavailable (didn't compile, or the driver refused it).</summary>
    public uint ShadowStatus2 => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.ShadowStatus2));
    // ((1.22 prune) BentStatus, bent normals' status at 3816 (v64, add-on 0.94): parked)
    /// <summary>(v65, plugin 1.19) better noise, written with the next PublishShadows: bit 0 on, 1 compare (left half today's), 2 the
    /// passes chosen by hand, bits 8-23 which (one per pass, as the add-on's lw_noise::Pass).</summary>
    public uint NoiseFlags;
    /// <summary>(v65, add-on 1.19) better noise: bits 0-15 the passes that read it last frame, 16 its textures made, 17 they couldn't be,
    /// 18 on, 19 compare.</summary>
    public uint NoiseStatus => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.NoiseStatus));
    // (plugin 1.33, add-on 1.33) the overcast light's add-on options, written with the block (PublishShadows) as the noise flags are; and
    // what the add-on did with them: bit 0 it knows them, 1 a roof map was there for the sky's light last frame, 2 a held one, 3 the GI's
    // fill read it, 4 the haze read it, 5 the reflections' rays were broadened
    public float OvFill, OvHaze, OvRough;
    // (1.36) the contact shadows' thickness by distance: the share of the distance (0: off), the sun's and the lamps'
    public float ContactShare, LampContactShare;
    public uint OvStatus => shadowPtr != null ? Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.OvStatus)) : 0u;
    public uint PlanarItems => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.PlanarItems));
    public uint PlanarSkipped => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.PlanarSkipped));
    public uint PlanarUs => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.PlanarUs));
    public float PlanarHeight => Volatile.Read(ref *(float*)(shadowPtr + MainLayout.Settings.PlanarHeight));
    public float PlanarShare => Volatile.Read(ref *(float*)(shadowPtr + MainLayout.Settings.PlanarShare));



    public void Publish(uint mode, bool dofOn, bool authored, float focus, float fNumber, float nearBlur,
        float fov = 0, float aspect = 0, float near = 0,
        bool speakerValid = false, float speakerU = 0, float speakerV = 0, uint cutCounter = 0, float speakerDepth = 0,
        bool sunValid = false, System.Numerics.Vector3 sunView = default, float sunUp = 0,
        System.Numerics.Vector3 skySun = default)
    {
        sequence += 1; // odd: writing
        Volatile.Write(ref *(uint*)(basePtr + OffSequence), sequence);
        *(uint*)(basePtr + OffMagic) = Magic;
        *(uint*)(basePtr + OffVersion) = Version;
        *(uint*)(basePtr + OffMode) = mode;
        *(uint*)(basePtr + OffDofOn) = dofOn ? 1u : 0u;
        *(uint*)(basePtr + OffAuthored) = authored ? 1u : 0u;
        *(float*)(basePtr + OffFocus) = float.IsFinite(focus) ? focus : 0;
        *(float*)(basePtr + OffFNumber) = float.IsFinite(fNumber) ? fNumber : 0;
        *(float*)(basePtr + OffNearBlur) = float.IsFinite(nearBlur) ? nearBlur : 1;
        *(float*)(basePtr + OffFoV) = float.IsFinite(fov) ? fov : 0;
        *(float*)(basePtr + OffAspect) = float.IsFinite(aspect) ? aspect : 0;
        *(float*)(basePtr + OffNear) = float.IsFinite(near) ? near : 0;
        var speakerOk = speakerValid && float.IsFinite(speakerU) && float.IsFinite(speakerV);
        *(uint*)(basePtr + OffSpeakerValid) = speakerOk ? 1u : 0u;
        *(float*)(basePtr + OffSpeakerU) = speakerOk ? speakerU : 0;
        *(float*)(basePtr + OffSpeakerV) = speakerOk ? speakerV : 0;
        *(uint*)(basePtr + OffCutCounter) = cutCounter;
        *(float*)(basePtr + OffSpeakerDepth) = speakerOk && float.IsFinite(speakerDepth) ? speakerDepth : 0;
        var sunOk = sunValid && float.IsFinite(sunView.X) && float.IsFinite(sunView.Y) && float.IsFinite(sunView.Z);
        *(uint*)(basePtr + OffSunValid) = sunOk ? 1u : 0u;
        *(float*)(basePtr + OffSunX) = sunOk ? sunView.X : 0;
        *(float*)(basePtr + OffSunY) = sunOk ? sunView.Y : 0;
        *(float*)(basePtr + OffSunZ) = sunOk ? sunView.Z : 0;
        *(float*)(basePtr + OffSunUp) = sunOk && float.IsFinite(sunUp) ? sunUp : 0;
        var skyOk = float.IsFinite(skySun.X) && float.IsFinite(skySun.Y) && float.IsFinite(skySun.Z);
        *(float*)(basePtr + OffSkyX) = skyOk ? skySun.X : 0;
        *(float*)(basePtr + OffSkyY) = skyOk ? skySun.Y : 0;
        *(float*)(basePtr + OffSkyZ) = skyOk ? skySun.Z : 0;
        *(ulong*)(basePtr + OffPluginTick) = (ulong)Environment.TickCount64;
        sequence += 1; // even: done
        Volatile.Write(ref *(uint*)(basePtr + OffSequence), sequence);
    }

    /// <summary>0 = not seen, 1 = add-on running, 2 = shader found, 3 = shader ready (game-driven mode, enabled).</summary>
    public uint AddonStatus
    {
        get
        {
            var tick = Volatile.Read(ref *(ulong*)(basePtr + OffAddonTick));
            if (tick == 0 || (ulong)Environment.TickCount64 - tick > 1000) return 0;
            return Volatile.Read(ref *(uint*)(basePtr + OffAddonStatus));
        }
    }


    public void Dispose()
    {
        // Mark data stale so the add-on falls back to autofocus immediately.
        Publish(0, false, false, 0, 0, 1);
        *(ulong*)(basePtr + OffPluginTick) = 0;
        *(ulong*)(shadowPtr + MainLayout.Settings.PluginTick) = 0; // add-on falls back to its defaults
        shadowView.SafeMemoryMappedViewHandle.ReleasePointer();
        shadowView.Dispose();
        view.SafeMemoryMappedViewHandle.ReleasePointer();
        view.Dispose();
        file.Dispose();
    }
}
