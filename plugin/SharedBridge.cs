using System.IO.MemoryMappedFiles;
using System.Numerics;

namespace Lightwarden;

internal sealed unsafe class SharedBridge : IDisposable
{
    public const string MappingName = @"Local\FFXIVDofBridge.v1";
    private const uint Magic = 0x42464F44;
    private const uint Version = 3;

    private const int OffMagic = 0, OffVersion = 4, OffSequence = 8, OffMode = 12, OffDofOn = 16,
        OffAuthored = 20, OffFocus = 24, OffFNumber = 28, OffNearBlur = 32,
        OffPluginTick = 40, OffAddonTick = 48, OffAddonStatus = 56, OffAddonUniforms = 60,
        OffFoV = 64, OffAspect = 68, OffNear = 72,
        OffSpeakerValid = 76, OffSpeakerU = 80, OffSpeakerV = 84, OffCutCounter = 88, OffSpeakerDepth = 92,
        OffSunValid = 96, OffSunX = 100, OffSunY = 104, OffSunZ = 108, OffSunUp = 112, OffSkyX = 116, OffSkyY = 120, OffSkyZ = 124;
    public const int Size = 128;
    private const int WfSize = 128;

    private const int ShadowOffset = 256, ShadowSize = 2976;
    private const int ShadowViewSize = 3828;
    private const uint ShadowMagic = 0x4853574C;
    private const uint ShadowVersion = 65;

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
        view = file.CreateViewAccessor(0, Size + WfSize, MemoryMappedFileAccess.ReadWrite);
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
            var w = (ulong)(ushort)x | ((ulong)(ushort)y << 16) | ((ulong)(ushort)z << 32) | ((ulong)(ushort)r << 48);
            var j = i - 10;
            if (i < 10) *(ulong*)(basePtr + MainLayout.SceneryFx.Spheres + 8 * i) = w;
            else *(ulong*)(shadowPtr + MainLayout.Settings.WfSpheres + 8 * j) = w;
        }
        Volatile.Write(ref *(uint*)(basePtr + MainLayout.SceneryFx.Seq), wfSequence + 1u);
    }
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
        float worldAmbient, float giEffects, float giGlow, float giFalloff, float waterHaze, uint sceneDebug = 0,
        float giGlowShadows = 0f, float giGlowSoft = 1f, float giGlowThick = 0.5f, float giGlowMinHeight = 0.2f,
        float waterSky = 1f,
        float fakeSpec = 1f, int lampMode = 0, float lampSize = 0f, int lampQuality = 1, bool lampTemporal = true,
        float lampWidest = 10f, Vector4[]? lampFades = null, int lampFadeCount = 0, float lampSharp = 1f, int lampMirror = 0,
        bool lampContact = false, float lampContactLength = 0.2f, float lampContactStrength = 0.9f, float lampContactThickness = 0.15f,
        float lampContactMax = 30f, bool lampProbe = false, uint lampFixFlags = 0,
        uint capsuleFlags = 0, float capsuleStrength = 1f, float capsuleChars = 0.6f, float capsuleReach = 1f,
        uint transFlags = 0, float transStrength = 1f, float transReach = 6f, float charaLiftMm = 0f,
        uint transLampFlags = 0, float transLampStrength = 1f,
        uint hairFlags = 0, float hairStrength = 1f, float hairReachCm = 1.5f, float hairSpread = 0.35f, float hairDepthCoverage = 0.5f,
        float gameGlare = 1f, uint flareFlags = 0, float flareStrength = 1f, float flareThreshold = 4f, float flareGhosts = 1f, float flareHalo = 0.5f,
        float flareSoftness = 1f, float flareColour = 1f, float flareFringe = 1f,
        float flareOval = 0f, float flareStreak = 0f, float flareStreakLength = 1f, float flareStreakColour = 1f, uint reflFlags = 0, uint shadowFlags = 0, uint giFlags = 0,
        uint wetFlags = 0, float wetAmount = 0f, float wetPuddles = 0.4f, float wetPuddleSize = 3f, float wetDark = 1f,
        uint rippleFlags = 0, float rippleStrength = 1f, float rippleRain = 0f,
        uint profFlags = 1,
        uint planarFlags = 0, uint waterFlags = 1,
        uint afFlags = 0, float afFocus = 0f, float afFNumber = 0f, float afU = 0.5f, float afV = 0.5f, uint afShot = 0,
        float flareSun = 1f, float flareOther = 1f, float flareFavour = 0f, float flareLimit = 0f, bool flareSunOn = false, bool flareSunOnly = false,
        float flareSunU = 0.5f, float flareSunV = 0.5f, uint postFlags = 4, uint aoFlags = 0,
        uint shadowFlags2 = 0, int shadowRays = 12, int shadowRaySteps = 12, float microStrength = 0.35f)
    {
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
        *(float*)(shadowPtr + MainLayout.Settings.AoAmount) = R(aoAmount, 0f, 4f, 0.8f);
        *(float*)(shadowPtr + MainLayout.Settings.AoThickness) = R(aoThickness, 0.05f, 10f, 1f);
        *(float*)(shadowPtr + MainLayout.Settings.AoCreaseDeg) = R(aoCrease, 0f, 30f, 0f);
        *(float*)(shadowPtr + MainLayout.Settings.AoFade) = R(aoFade, 5f, 2000f, 120f);
        *(uint*)(shadowPtr + MainLayout.Settings.AoQuality) = (uint)Math.Clamp(aoQuality, 0, 5);
        *(uint*)(shadowPtr + MainLayout.Settings.AoMode) = (uint)Math.Clamp(aoMode, 0, 3);
        *(uint*)(shadowPtr + MainLayout.Settings.AoFilter) = aoFilter ? 1u : 0u;
        *(uint*)(shadowPtr + MainLayout.Settings.GiEnabled) = gi ? 1u : 0u;
        *(float*)(shadowPtr + MainLayout.Settings.GiIntensity) = R(giIntensity, 0f, 8f, 1f);
        *(float*)(shadowPtr + MainLayout.Settings.GiRadius) = R(giRadius, 0.25f, 30f, 4f);
        *(float*)(shadowPtr + MainLayout.Settings.GiThickness) = R(giThickness, 0.02f, 10f, 0.5f);
        *(uint*)(shadowPtr + MainLayout.Settings.GiQuality) = (uint)Math.Clamp(giQuality, 0, 3);
        *(uint*)(shadowPtr + MainLayout.Settings.GiDebug) = giDebug <= 2 ? giDebug : 0u;
        *(uint*)(shadowPtr + MainLayout.Settings.AoFlags) = aoFlags & 0xFFFFFF7Fu;
        *(float*)(shadowPtr + MainLayout.Settings.GiBounce) = R(giBounce, 0f, 1f, 0.5f);
        *(uint*)(shadowPtr + MainLayout.Settings.ReflEnabled) = refl ? 1u : 0u;
        *(float*)(shadowPtr + MainLayout.Settings.ReflIntensity) = R(reflIntensity, 0f, 4f, 1f);
        *(uint*)(shadowPtr + MainLayout.Settings.ReflQuality) = (uint)Math.Clamp(reflQuality, 0, 3);
        *(uint*)(shadowPtr + MainLayout.Settings.ReflDebug) = reflDebug ? 1u : 0u;
        *(float*)(shadowPtr + MainLayout.Settings.ReflThickness) = R(reflThickness, 0.02f, 5f, 0.4f);
        *(float*)(shadowPtr + MainLayout.Settings.ReflMaxRough) = R(reflMaxRough, 0f, 1f, 0.75f);
        *(float*)(shadowPtr + MainLayout.Settings.GiSky) = R(giSky, 0f, 4f, 0f);
        *(float*)(shadowPtr + MainLayout.Settings.AoGame) = R(aoGame, 0f, 1f, 0f);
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
        *(float*)(shadowPtr + MainLayout.Settings.CharFill) = float.IsFinite(CharFill) && CharFill >= 0f && CharFill <= 4f ? CharFill : -1f;
        *(float*)(shadowPtr + MainLayout.Settings.WaterHaze) = Math.Clamp(waterHaze, 0f, 4f);
        *(uint*)(shadowPtr + MainLayout.Settings.SceneDebug) = sceneDebug <= 5 ? sceneDebug : 0u;
        *(float*)(shadowPtr + MainLayout.Settings.GiGlowShadows) = Math.Clamp(giGlowShadows, 0f, 1f);
        *(float*)(shadowPtr + MainLayout.Settings.GiGlowSoft) = Math.Clamp(giGlowSoft, 0.1f, 8f);
        *(float*)(shadowPtr + MainLayout.Settings.GiGlowThick) = Math.Clamp(giGlowThick, 0.05f, 5f);
        *(float*)(shadowPtr + MainLayout.Settings.GiGlowMinh) = Math.Clamp(giGlowMinHeight, 0f, 2f);
        *(float*)(shadowPtr + MainLayout.Settings.WaterSky) = float.IsFinite(waterSky) ? Math.Clamp(waterSky, 0f, 4f) : 1f;
        *(float*)(shadowPtr + MainLayout.Settings.FakeSpec) = float.IsFinite(fakeSpec) ? Math.Clamp(fakeSpec, 0f, 4f) : 1f;
        *(uint*)(shadowPtr + MainLayout.Settings.LampMode) = (uint)Math.Clamp(lampMode, 0, 3);
        *(float*)(shadowPtr + MainLayout.Settings.LampSize) = float.IsFinite(lampSize) ? Math.Clamp(lampSize, 0f, 1f) : 0f;
        *(uint*)(shadowPtr + MainLayout.Settings.LampQuality) = (uint)Math.Clamp(lampQuality, 0, 3);
        *(uint*)(shadowPtr + MainLayout.Settings.LampFlags) = (lampTemporal ? 1u : 0u) | (lampProbe ? 2u : 0u)
            | ((lampFixFlags & 7u) << 2);
        *(float*)(shadowPtr + MainLayout.Settings.LampWidest) = float.IsFinite(lampWidest) ? Math.Clamp(lampWidest, 1f, 40f) : 10f;
        *(float*)(shadowPtr + MainLayout.Settings.LampSharp) = float.IsFinite(lampSharp) ? Math.Clamp(lampSharp, 0f, 8f) : 1f;
        *(uint*)(shadowPtr + MainLayout.Settings.LampMirror) = (uint)Math.Clamp(lampMirror, 0, 4);
        *(uint*)(shadowPtr + MainLayout.Settings.LampContact) = lampContact ? 1u : 0u;
        *(float*)(shadowPtr + MainLayout.Settings.LampContactLength) = float.IsFinite(lampContactLength) ? Math.Clamp(lampContactLength, 0f, 1f) : 0.2f;
        *(float*)(shadowPtr + MainLayout.Settings.LampContactStrength) = float.IsFinite(lampContactStrength) ? Math.Clamp(lampContactStrength, 0f, 1f) : 0.9f;
        *(float*)(shadowPtr + MainLayout.Settings.LampContactThickness) = float.IsFinite(lampContactThickness) ? Math.Clamp(lampContactThickness, 0.01f, 2f) : 0.15f;
        *(float*)(shadowPtr + MainLayout.Settings.LampContactMax) = float.IsFinite(lampContactMax) ? Math.Clamp(lampContactMax, 1f, 500f) : 30f;
        *(float*)(shadowPtr + MainLayout.Settings.SceneAmbient) = float.IsFinite(SceneAmbient) && SceneAmbient > 0f && SceneAmbient < 1000f ? SceneAmbient : 0f;
        *(uint*)(shadowPtr + MainLayout.Settings.ShineScale) = Scale16(ShineScale);
        *(uint*)(shadowPtr + MainLayout.Settings.EyeEmissive) = Scale16(EyeEmissive);
        *(uint*)(shadowPtr + MainLayout.Settings.CapsuleFlags) = capsuleFlags & 3u;
        *(float*)(shadowPtr + MainLayout.Settings.CapsuleStrength) = float.IsFinite(capsuleStrength) ? Math.Clamp(capsuleStrength, 0f, 2f) : 1f;
        *(float*)(shadowPtr + MainLayout.Settings.CapsuleChars) = float.IsFinite(capsuleChars) ? Math.Clamp(capsuleChars, 0f, 1f) : 0.6f;
        *(float*)(shadowPtr + MainLayout.Settings.CapsuleReach) = float.IsFinite(capsuleReach) ? Math.Clamp(capsuleReach, 0.1f, 4f) : 1f;
        *(uint*)(shadowPtr + MainLayout.Settings.TransFlags) = transFlags & 3u;
        *(float*)(shadowPtr + MainLayout.Settings.TransStrength) = float.IsFinite(transStrength) ? Math.Clamp(transStrength, 0f, 8f) : 1f;
        *(float*)(shadowPtr + MainLayout.Settings.TransReach) = float.IsFinite(transReach) ? Math.Clamp(transReach, 0.5f, 50f) : 6f;
        *(uint*)(shadowPtr + MainLayout.Settings.TransLampFlags) = transLampFlags & 0xFFu;
        *(float*)(shadowPtr + MainLayout.Settings.TransLampStrength) = float.IsFinite(transLampStrength) ? Math.Clamp(transLampStrength, 0f, 8f) : 1f;
        *(float*)(shadowPtr + MainLayout.Settings.CharaLift) = float.IsFinite(charaLiftMm) ? Math.Clamp(charaLiftMm, 0f, 10f) : 0f;
        *(uint*)(shadowPtr + MainLayout.Settings.HairFlags) = hairFlags;
        *(float*)(shadowPtr + MainLayout.Settings.HairStrength) = float.IsFinite(hairStrength) ? Math.Clamp(hairStrength, 0f, 8f) : 1f;
        *(float*)(shadowPtr + MainLayout.Settings.HairReach) = float.IsFinite(hairReachCm) ? Math.Clamp(hairReachCm, 0.1f, 20f) : 1.5f;
        *(float*)(shadowPtr + MainLayout.Settings.HairSpread) = float.IsFinite(hairSpread) ? Math.Clamp(hairSpread, 0f, 1f) : 0.35f;
        *(float*)(shadowPtr + MainLayout.Settings.HairDepthCov) = float.IsFinite(hairDepthCoverage) ? Math.Clamp(hairDepthCoverage, 0.02f, 1f) : 0.5f;
        *(uint*)(shadowPtr + MainLayout.Settings.SceneFlags) = SceneFlags;
        *(uint*)(shadowPtr + MainLayout.Settings.FlareFlags) = flareFlags & 15u;
        *(float*)(shadowPtr + MainLayout.Settings.FlareStrength) = float.IsFinite(flareStrength) ? Math.Clamp(flareStrength, 0f, 4f) : 1f;
        *(float*)(shadowPtr + MainLayout.Settings.FlareThreshold) = float.IsFinite(flareThreshold) ? Math.Clamp(flareThreshold, 1f, 64f) : 4f;
        *(float*)(shadowPtr + MainLayout.Settings.FlareGhosts) = float.IsFinite(flareGhosts) ? Math.Clamp(flareGhosts, 0f, 4f) : 1f;
        *(float*)(shadowPtr + MainLayout.Settings.FlareHalo) = float.IsFinite(flareHalo) ? Math.Clamp(flareHalo, 0f, 4f) : 0.5f;
        *(float*)(shadowPtr + MainLayout.Settings.FlareSoftness) = float.IsFinite(flareSoftness) ? Math.Clamp(flareSoftness, 0.25f, 4f) : 1f;
        *(float*)(shadowPtr + MainLayout.Settings.FlareColour) = float.IsFinite(flareColour) ? Math.Clamp(flareColour, 0f, 2f) : 1f;
        *(uint*)(shadowPtr + MainLayout.Settings.GlareStrength) = !float.IsFinite(gameGlare) || gameGlare >= 0.9995f ? 0u
            : 1u + (uint)MathF.Round(Math.Clamp(gameGlare, 0f, 1f) * 1000f);
        *(float*)(shadowPtr + MainLayout.Settings.FlareFringe) = float.IsFinite(flareFringe) ? Math.Clamp(flareFringe, 0f, 2f) : 1f;
        *(float*)(shadowPtr + MainLayout.Settings.FlareOval) = R(flareOval, 0f, 2f, 0f);
        *(float*)(shadowPtr + MainLayout.Settings.FlareStreak) = R(flareStreak, 0f, 4f, 0f);
        *(float*)(shadowPtr + MainLayout.Settings.FlareStreakLen) = R(flareStreakLength, 0.25f, 4f, 1f);
        *(float*)(shadowPtr + MainLayout.Settings.FlareStreakColour) = R(flareStreakColour, 0f, 1f, 1f);
        *(uint*)(shadowPtr + MainLayout.Settings.ReflFlags) = reflFlags;
        *(uint*)(shadowPtr + MainLayout.Settings.ShadowFlags) = shadowFlags & 1u;
        *(uint*)(shadowPtr + MainLayout.Settings.GiFlags) = giFlags & 0xFFFFFFFu;
        *(uint*)(shadowPtr + MainLayout.Settings.WetFlags) = wetFlags & 0xFFFFFF7Fu;
        *(float*)(shadowPtr + MainLayout.Settings.WetAmount) = R(wetAmount, 0f, 1f, 0f);
        *(float*)(shadowPtr + MainLayout.Settings.WetPuddles) = R(wetPuddles, 0f, 1f, 0.4f);
        *(float*)(shadowPtr + MainLayout.Settings.WetPuddleSize) = R(wetPuddleSize, 0.5f, 10f, 3f);
        *(float*)(shadowPtr + MainLayout.Settings.WetDark) = R(wetDark, 0f, 1f, 1f);
        *(uint*)(shadowPtr + MainLayout.Settings.RippleFlags) = rippleFlags;
        *(float*)(shadowPtr + MainLayout.Settings.RippleStrength) = R(rippleStrength, 0f, 2f, 1f);
        *(float*)(shadowPtr + MainLayout.Settings.RippleRain) = R(rippleRain, 0f, 1f, 0f);
        *(uint*)(shadowPtr + MainLayout.Settings.AfFlags) = afFlags & 3u;
        *(float*)(shadowPtr + MainLayout.Settings.AfFocus) = R(afFocus, 0f, 10000f, 0f);
        *(float*)(shadowPtr + MainLayout.Settings.AfFnumber) = R(afFNumber, 0f, 64f, 0f);
        *(float*)(shadowPtr + MainLayout.Settings.AfU) = R(afU, -1f, 2f, 0.5f);
        *(float*)(shadowPtr + MainLayout.Settings.AfV) = R(afV, -1f, 2f, 0.5f);
        *(uint*)(shadowPtr + MainLayout.Settings.AfShot) = Math.Min(afShot, 4u);
        *(float*)(shadowPtr + MainLayout.Settings.FlareSun) = R(flareSun, 0f, 8f, 1f);
        *(float*)(shadowPtr + MainLayout.Settings.FlareOther) = R(flareOther, 0f, 4f, 1f);
        *(float*)(shadowPtr + MainLayout.Settings.FlareFavour) = R(flareFavour, 0f, 1f, 0f);
        *(float*)(shadowPtr + MainLayout.Settings.FlareLimit) = R(flareLimit, 0f, 1f, 0f);
        *(float*)(shadowPtr + MainLayout.Settings.FlareSunU) = R(flareSunU, -1f, 2f, 0.5f);
        *(float*)(shadowPtr + MainLayout.Settings.FlareSunV) = R(flareSunV, -1f, 2f, 0.5f);
        *(uint*)(shadowPtr + MainLayout.Settings.FlareSunFlags) = (flareSunOn ? 1u : 0u) | (flareSunOnly ? 2u : 0u);
        *(uint*)(shadowPtr + MainLayout.Settings.FpFlags) = FpFlags;
        *(uint*)(shadowPtr + MainLayout.Settings.FpMore) = FpMore;
        *(float*)(shadowPtr + MainLayout.Settings.FpStrength) = R(FpStrength, 0f, 4f, 1f);
        *(float*)(shadowPtr + MainLayout.Settings.FpGameplay) = R(FpGameplay, 0f, 4f, 1f);
        *(float*)(shadowPtr + MainLayout.Settings.FpDirt) = R(FpDirt, 0f, 2f, 0f);
        *(float*)(shadowPtr + MainLayout.Settings.FpSunDisc) = R(FpSunDisc, 0f, 1f, 0f);
        *(float*)(shadowPtr + MainLayout.Settings.FpCoat) = R(FpCoat, 0f, 1f, 0.5f);
        *(float*)(shadowPtr + MainLayout.Settings.FpFnumber) = R(FpFNumber, 0.7f, 32f, 2.8f);
        *(float*)(shadowPtr + MainLayout.Settings.FpSun) = R(FpSun, 0f, 1.0e7f, 0f);
        *(float*)(shadowPtr + MainLayout.Settings.FpSunR) = R(FpSunR, 0f, 4f, 1f);
        *(float*)(shadowPtr + MainLayout.Settings.FpSunB) = R(FpSunB, 0f, 4f, 1f);
        *(uint*)(shadowPtr + MainLayout.Settings.PostFlags) = postFlags & 63u;
        *(uint*)(shadowPtr + MainLayout.Settings.ShadowFlags2) = shadowFlags2;
        *(uint*)(shadowPtr + MainLayout.Settings.ShadowRays) = (uint)Math.Clamp(shadowRays, 1, 32) | ((uint)Math.Clamp(shadowRaySteps, 2, 32) << 8);
        *(float*)(shadowPtr + MainLayout.Settings.MicroStrength) = R(microStrength, 0f, 1f, 0.35f);
        *(float*)(shadowPtr + MainLayout.Settings.OvFill) = R(OvFill, 0f, 1f, 0f);
        *(float*)(shadowPtr + MainLayout.Settings.OvHaze) = R(OvHaze, 0f, 1f, 0f);
        *(float*)(shadowPtr + MainLayout.Settings.OvRough) = R(OvRough, 0f, 0.3f, 0f);
        *(float*)(shadowPtr + MainLayout.Settings.ContactShare) = ContactShare > 0f ? R(ContactShare, 0.001f, 0.05f, 0f) : 0f;
        *(float*)(shadowPtr + MainLayout.Settings.LampContactShare) = LampContactShare > 0f ? R(LampContactShare, 0.001f, 0.05f, 0f) : 0f;
        *(uint*)(shadowPtr + MainLayout.Settings.NoiseFlags) = NoiseFlags & 0x00FFFF07u;
        *(uint*)(shadowPtr + MainLayout.Settings.ProfFlags) = profFlags & 15u;
        *(uint*)(shadowPtr + MainLayout.Settings.PlanarFlags) = planarFlags;
        *(uint*)(shadowPtr + MainLayout.Settings.WaterFlags) = waterFlags & 0xFFFFFF01u;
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
    /// <summary>Water haze (add-on 0.25+).</summary>
    public uint WaterFog => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.WaterFog));
    /// <summary>Debug views (add-on 0.28+).</summary>
    public uint SceneDebugStatus => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.SceneDebugStatus));
    /// <summary>World ambient.</summary>
    public uint AmbStatus => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.AmbStatus));
    public uint AmbObjects => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.AmbObjects));
    public uint AmbFull => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.AmbFull));
    public uint AmbMissing => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.AmbMissing));
    public uint AmbCostUs => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.AmbCostUs));
    /// <summary>The first skipped draw.</summary>

    /// <summary>Add-on 0.35+: the game's fake-specular draws last frame (the light pass's first draw; 0 = none seen).</summary>
    public uint FakeDraws => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.FakeDraws));
    public uint LampStaticDraws => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.LampStaticDraws));
    public uint LampDynamicDraws => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.LampDynamicDraws));
    public uint AddonMinor => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.AddonMinor));
    public uint LampRerun => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.LampRerun));
    public uint LampSkipped => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.LampSkipped));
    public uint LampStatus => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.LampStatus));
    /// <summary>Add-on 0.42: why lamp draws were left to the game last frame, 8 bits each.</summary>
    public uint LampSkipWhy => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.LampSkipWhy));
    /// <summary>Add-on 0.42: the last pixel shader (CRC-32) left to the game, 0 none.</summary>
    public uint LampSkipCrc => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.LampSkipCrc));
    /// <summary>Add-on 0.42: of LampRerun, the draws into the game's lamp shadow masks.</summary>
    public uint LampMaskRerun => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.LampMaskRerun));
    /// <summary>Add-on 0.43: lamps given a sharper character map last frame (bits 0-7), the largest scale x 10 (bits 8-15).</summary>
    public uint LampMirrored => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.LampMirrored));
    /// <summary>Add-on 0.43: video memory those maps hold (MB).</summary>
    public uint LampMirrorMb => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.LampMirrorMb));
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
    /// <summary>Add-on 0.47: bit 0 the capsules' shared memory is open, 1 the plugin is writing it, 2 the GPU buffer failed, 3 the AO ran with them last frame.</summary>
    public uint CapsuleStatus => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.CapsuleStatus));
    /// <summary>Add-on 0.49: sun passes the light through thin skin was added to last frame.</summary>
    public uint TransDrawn => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.TransDrawn));
    /// <summary>Add-on 0.49: draws copied into its character map last frame.</summary>
    public uint TransCopied => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.TransCopied));
    /// <summary>Bit 0: the add-on's passes follow the scene's size inside the game's buffers (DLSS and FSR upscaling).</summary>
    public uint SceneFlags;
    /// <summary>(Dec 15) Skin follows the character fill.</summary>
    public float CharFill = -1f;
    /// <summary>(Dec 15) ... and the game's live ambient strength at the last scene.</summary>
    public float SceneAmbient;
    /// <summary>Gear's sphere-map shine and the eyes' emissive kept (0-2), -1 the game's.</summary>
    public float ShineScale = -1f, EyeEmissive = -1f;
    private static uint Scale16(float v) =>
        float.IsFinite(v) && v >= 0f ? 0x80000000u | (uint)Math.Clamp((int)MathF.Round(Math.Min(v, 2f) * 16384f), 0, 0xFFFF) : 0u;
    /// <summary>The scene's size as the game's G-buffer pass drew it.</summary>
    public uint SceneSeen => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.SceneSeen));
    /// <summary>Add-on 0.49: the game's character map size (texels) last frame, 0 none.</summary>
    public uint TransRegion => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.TransRegion));
    /// <summary>Add-on 0.49: bits 0-7 why it didn't run (0 ran or off, 1 no character map copy, 2 constant buffers with offsets, 3 the sun pass writes stencil, 4 not the light buffers, 5 shader or textures failed, 6 no sun pass), 8-15 shader status (bit 8 ready, 9 compile failed, 10 resources failed).</summary>
    public uint TransStatus => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.TransStatus));
    /// <summary>The lamps' light through skin, last frame.</summary>
    public uint TransLampStatus => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.TransLampStatus));
    /// <summary>Add-on 0.52: semi-transparent sun passes the light through hair (the soft edges) was added to last frame.</summary>
    public uint HairSemiDrawn => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.HairSemiDrawn));
    /// <summary>Add-on 0.52: bits 0-7 why the edges' pass didn't run (as TransStatus; 6 = no semi-transparent pass), 8-15 the edge module (bit 8 shaders ready, 9 compile failed, 10 the edges got the core's GI, 11 its AO, 12 the semi-transparent pass seen).</summary>
    public uint HairSemiStatus => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.HairSemiStatus));
    /// <summary>Add-on 0.52: semi-transparent material draws that read the core's GI/AO last frame.</summary>
    public uint HairEdgeSubst => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.HairEdgeSubst));
    /// <summary>Add-on 0.52: 0 off, 1 ReShade's depth has the hair edges, 2 no ReShade depth found, 3 sizes differ (or not the main window), 4 bound but no semi-transparent block last frame, 5 failed, 6 ReShade's effects aren't on Direct3D 11.</summary>
    public uint HairDepthStatus => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.HairDepthStatus));
    /// <summary>Add-on 0.54/0.55.</summary>
    public uint FlareStatus => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.FlareStatus));
    /// <summary>(plugin 1.118, add-on 1.117) the physical lens flare's settings, written with the next PublishShadows (FlarePhys.cs).</summary>
    public uint FpFlags;
    public float FpDirt;
    public float FpSunDisc;
    public float FpStrength = 1f, FpGameplay = 1f, FpCoat = 0.5f, FpFNumber = 2.8f, FpSun, FpSunR = 1f, FpSunB = 1f;
    /// <summary>(add-on 1.117) the physical flare, last frame.</summary>
    public uint FlarePhysStatus => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.FpStatus));
    /// <summary>(plugin 1.119, add-on 1.118) the second word.</summary>
    public uint FlarePhysStatus2 => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.FpStatus2));
    /// <summary>(plugin 1.119) main block 2860.</summary>
    public uint FpMore;
    public float FlarePhysFNumber => Volatile.Read(ref *(float*)(shadowPtr + MainLayout.Settings.FpFnumberUsed));
    public float FlarePhysVisible => Volatile.Read(ref *(float*)(shadowPtr + MainLayout.Settings.FpVisible));

    /// <summary>Add-on 0.61: GPU time per feature.</summary>
    public uint ProfStatus => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.ProfStatus));
    public float ProfMs(int i) => i >= 0 && i < 16 ? Volatile.Read(ref *(float*)(shadowPtr + MainLayout.Settings.ProfMs + 4 * i)) : -1f;
    public float ProfTotal => Volatile.Read(ref *(float*)(shadowPtr + MainLayout.Settings.ProfTotal));
    /// <summary>Add-on 0.70: CPU time and the frame (its cpu_time.hpp), written by the add-on after the plugin's 2976 bytes; read them only with AddonMinor 70 or newer.</summary>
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

    private string ReadText(int offset, int max)
    {
        var n = 0;
        while (n < max && *(shadowPtr + offset + n) != 0) n++;
        return n == 0 ? "" : System.Text.Encoding.UTF8.GetString(shadowPtr + offset, n);
    }
    /// <summary>Add-on 0.61 (v45).</summary>
    public uint PlanarStatus => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.PlanarStatus));
    public uint WetStatus => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.WetStatus));
    public uint RippleStatus => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.RippleStatus));
    public uint PostStatus => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.PostStatus));
    public uint PostCrc => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.PostCrc));
    public uint PostTarget => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.PostTarget));
    public uint PostFormats => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.PostFormats));
    public uint MotionStatus => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.MotionStatus));
    public uint SceneStatus => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.SceneStatus));
    public uint SceneTarget => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.SceneTarget));
    public uint SceneFormat => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.SceneFormat));
    public uint LutStatus => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.LutStatus));
    public uint ToneStatus => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.ToneStatus));
    /// <summary>(v63, add-on 0.93) bit 0 a ray variant usable, 1 rays used lately, 2 micro-shadowing applied lately, 3 / 4 the cascades' / the character map's ray variant unavailable (didn't compile, or the driver refused it).</summary>
    public uint ShadowStatus2 => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.ShadowStatus2));
    /// <summary>(v65, plugin 1.19) better noise, written with the next PublishShadows.</summary>
    public uint NoiseFlags;
    /// <summary>(v65, add-on 1.19) better noise.</summary>
    public uint NoiseStatus => Volatile.Read(ref *(uint*)(shadowPtr + MainLayout.Settings.NoiseStatus));
    public float OvFill, OvHaze, OvRough;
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
        sequence += 1;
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
        sequence += 1;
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
        Publish(0, false, false, 0, 0, 1);
        *(ulong*)(basePtr + OffPluginTick) = 0;
        *(ulong*)(shadowPtr + MainLayout.Settings.PluginTick) = 0;
        shadowView.SafeMemoryMappedViewHandle.ReleasePointer();
        shadowView.Dispose();
        view.SafeMemoryMappedViewHandle.ReleasePointer();
        view.Dispose();
        file.Dispose();
    }
}
