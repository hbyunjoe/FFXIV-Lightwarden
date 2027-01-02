namespace Lightwarden;

/// <summary>Byte offsets in Local\FFXIVDofBridge.v1 (4096 bytes).</summary>
internal static class MainLayout
{
    public const int MappingSize = 4096;
    /// <summary>Lightwarden_addon.cpp BridgeData.</summary>
    internal static class Header
    {
        public const int RegionBase = 0, RegionSize = 128;
        public const int Magic = 0;
        public const int Version = 4;
        public const int Sequence = 8;
        public const int Mode = 12;
        public const int DofOn = 16;
        public const int Authored = 20;
        public const int Focus = 24;
        public const int Fnumber = 28;
        public const int NearBlur = 32;
        public const int Reserved = 36;
        public const int PluginTick = 40;
        public const int AddonTick = 48;
        public const int AddonStatus = 56;
        public const int AddonUniforms = 60;
        public const int Fov = 64;
        public const int Aspect = 68;
        public const int NearPlane = 72;
        public const int SpeakerValid = 76;
        public const int SpeakerU = 80;
        public const int SpeakerV = 84;
        public const int CutCounter = 88;
        public const int SpeakerDepth = 92;
        public const int SunValid = 96;
        public const int SunX = 100;
        public const int SunY = 104;
        public const int SunZ = 108;
        public const int SunUp = 112;
        public const int SkyX = 116;
        public const int SkyY = 120;
        public const int SkyZ = 124;
    }
    /// <summary>Wf.hpp Region.</summary>
    internal static class SceneryFx
    {
        public const int RegionBase = 128, RegionSize = 128;
        public const int Seq = 128;
        public const int Flags = 132;
        public const int Strength = 136;
        public const int AmbNow = 140;
        public const int EDay = 144;
        public const int SunNow = 148;
        public const int Reach = 152;
        public const int Origin = 156;
        public const int Status = 168;
        public const int Counts = 172;
        public const int Spheres = 176;
    }
    /// <summary>Soft_shadows.hpp Block.</summary>
    internal static class Settings
    {
        public const int RegionBase = 256, RegionSize = 3840;
        public const int Magic = 0;
        public const int Version = 4;
        public const int Sequence = 8;
        public const int Enabled = 12;
        public const int Softness = 16;
        public const int Sharpest = 20;
        public const int MaxCaster = 24;
        public const int PcfTaps = 28;
        public const int SearchTaps = 32;
        public const int Compare = 36;
        public const int Temporal = 40;
        public const int SlopeBias = 44;
        public const int PluginTick = 48;
        public const int ConstBias = 56;
        public const int CasterBias = 60;
        public const int AddonStatus = 64;
        public const int Replaced = 68;
        public const int Draws = 72;
        public const int CompileFailed = 76;
        public const int AddonTick = 80;
        public const int Contact = 88;
        public const int ContactLength = 92;
        public const int ContactStrength = 96;
        public const int ContactThickness = 100;
        public const int ContactMaxDistance = 104;
        public const int ContactSteps = 108;
        public const int AoEnabled = 112;
        public const int AoRadius = 116;
        public const int AoAmount = 120;
        public const int AoThickness = 124;
        public const int AoFade = 128;
        public const int AoQuality = 132;
        public const int AoMode = 136;
        public const int AoFilter = 140;
        public const int AoRuns = 144;
        public const int AoSubst = 148;
        public const int GiEnabled = 152;
        public const int GiIntensity = 156;
        public const int GiRadius = 160;
        public const int GiThickness = 164;
        public const int GiQuality = 168;
        public const int GiDebug = 172;
        public const int AoFlags = 176;
        public const int GiBounce = 180;
        public const int GiRuns = 184;
        public const int GiSubst = 188;
        public const int ReflEnabled = 192;
        public const int ReflIntensity = 196;
        public const int ReflQuality = 200;
        public const int ReflDebug = 204;
        public const int ReflThickness = 208;
        public const int ReflMaxRough = 212;
        public const int ReflRuns = 216;
        public const int ReflSubst = 220;
        public const int GiSky = 224;
        public const int AoGame = 228;
        public const int VolEnabled = 232;
        public const int VolDensity = 236;
        public const int VolThickness = 240;
        public const int VolQuality = 244;
        public const int VolDebug = 248;
        public const int VolIntensity = 252;
        public const int CasterWorld = 256;
        public const int ReflWater = 260;
        public const int WaterRuns = 264;
        public const int WaterSubst = 268;
        public const int WaterRough = 272;
        public const int WaterHazeV12 = 276;
        public const int WaterSharp = 280;
        public const int WaterRipple = 284;
        public const int SkinEnabled = 288;
        public const int SkinQuality = 292;
        public const int SkinSoftness = 296;
        public const int SkinCompare = 300;
        public const int SkinDraws = 304;
        public const int SkinStatus = 308;
        public const int WorldAmbient = 312;
        public const int AmbStatus = 316;
        public const int AmbObjects = 320;
        public const int AmbFull = 324;
        public const int AmbMissing = 328;
        public const int AmbCostUs = 332;
        public const int GiEffects = 336;
        public const int GiGlow = 340;
        public const int GiFalloff = 344;
        public const int CharFill = 348;
        public const int WaterHaze = 352;
        public const int WaterFog = 356;
        public const int SceneDebug = 360;
        public const int SceneDebugStatus = 364;
        public const int GiGlowShadows = 368;
        public const int GiGlowSoft = 372;
        public const int GiGlowThick = 376;
        public const int GiGlowMinh = 380;
        public const int WaterSky = 384;
        public const int FakeSpec = 604;
        public const int FakeDraws = 1228;
        public const int LampStaticDraws = 1232;
        public const int LampDynamicDraws = 1236;
        public const int AddonMinor = 1244;
        public const int LampMode = 1248;
        public const int LampSize = 1252;
        public const int LampQuality = 1256;
        public const int LampFlags = 1260;
        public const int LampRerun = 1264;
        public const int LampSkipped = 1268;
        public const int LampStatus = 1272;
        public const int LampSkipWhy = 1276;
        public const int LampFadeCount = 1280;
        public const int LampWidest = 1284;
        public const int LampSharp = 1288;
        public const int LampSkipCrc = 1292;
        public const int LampFade = 1296;
        public const int LampMaskRerun = 1552;
        public const int LampMirror = 1556;
        public const int LampMirrored = 1560;
        public const int LampMirrorMb = 1564;
        public const int LampContact = 1568;
        public const int LampContactLength = 1572;
        public const int LampContactStrength = 1576;
        public const int LampContactThickness = 1580;
        public const int LampContactMax = 1584;
        public const int SceneAmbient = 1588;
        public const int ShineScale = 1592;
        public const int EyeEmissive = 1596;
        public const int LampProbeCount = 1600;
        public const int LampProbeSeq = 1604;
        public const int LampProbe = 1608;
        public const int CapsuleFlags = 2632;
        public const int CapsuleStrength = 2636;
        public const int CapsuleChars = 2640;
        public const int CapsuleReach = 2644;
        public const int CapsuleDrawn = 2648;
        public const int CapsuleStatus = 2652;
        public const int AoCreaseDeg = 2656;
        public const int FpSunDisc = 2660;
        public const int TransFlags = 2664;
        public const int TransStrength = 2668;
        public const int TransReach = 2672;
        public const int CharaLift = 2676;
        public const int TransDrawn = 2680;
        public const int TransCopied = 2684;
        public const int TransRegion = 2688;
        public const int TransStatus = 2692;
        public const int HairFlags = 2696;
        public const int HairStrength = 2700;
        public const int HairReach = 2704;
        public const int HairSpread = 2708;
        public const int HairDepthCov = 2712;
        public const int SceneFlags = 2716;
        public const int HairSemiDrawn = 2720;
        public const int HairSemiStatus = 2724;
        public const int HairEdgeSubst = 2728;
        public const int HairDepthStatus = 2732;
        public const int FlareFlags = 2736;
        public const int FlareStrength = 2740;
        public const int FlareThreshold = 2744;
        public const int FlareGhosts = 2748;
        public const int FlareHalo = 2752;
        public const int FlareSoftness = 2756;
        public const int FlareColour = 2760;
        public const int GlareStrength = 2764;
        public const int FlareFringe = 2768;
        public const int FlareStatus = 2772;
        public const int TransLampFlags = 2776;
        public const int TransLampStrength = 2780;
        public const int TransLampStatus = 2784;
        public const int FpFlags = 2816;
        public const int FpStrength = 2820;
        public const int FpGameplay = 2824;
        public const int FpCoat = 2828;
        public const int FpFnumber = 2832;
        public const int FpSun = 2836;
        public const int FpSunR = 2840;
        public const int FpSunB = 2844;
        public const int FpStatus = 2848;
        public const int FpFnumberUsed = 2852;
        public const int FpVisible = 2856;
        public const int FpMore = 2860;
        public const int ProfFlags = 2864;
        public const int ProfStatus = 2868;
        public const int ProfMs = 2872;
        public const int ProfTotal = 2936;
        public const int SceneSeen = 2940;
        public const int PlanarFlags = 2944;
        public const int PlanarStatus = 2948;
        public const int PlanarItems = 2952;
        public const int PlanarSkipped = 2956;
        public const int PlanarUs = 2960;
        public const int PlanarHeight = 2964;
        public const int PlanarShare = 2968;
        public const int WaterFlags = 2972;
        public const int CpuStatus = 2976;
        public const int CpuMs = 2980;
        public const int CpuMsRender = 2984;
        public const int FrameMs = 2988;
        public const int FrameMsMax = 2992;
        public const int FrameCount = 2996;
        public const int FrameSlow = 3000;
        public const int GpuLoad = 3004;
        public const int GpuLoadMax = 3008;
        public const int GpuLoadMaxType = 3012;
        public const int RenderLoad = 3028;
        public const int RenderTid = 3032;
        public const int ProcessLoad = 3036;
        public const int TopTid = 3040;
        public const int TopLoad = 3056;
        public const int TopName = 3072;
        public const int HandlerMs = 3168;
        public const int HandlerCalls = 3296;
        public const int StartS = 3424;
        public const int StartCpuS = 3428;
        public const int StartShaderS = 3432;
        public const int StartShaders = 3436;
        public const int FlareOval = 3444;
        public const int FlareStreak = 3448;
        public const int FlareStreakLen = 3452;
        public const int FlareStreakColour = 3456;
        public const int ReflFlags = 3460;
        public const int ShadowFlags = 3464;
        public const int GiFlags = 3468;
        public const int WetFlags = 3472;
        public const int WetAmount = 3476;
        public const int WetPuddles = 3480;
        public const int WetPuddleSize = 3484;
        public const int WetDark = 3488;
        public const int WetStatus = 3492;
        public const int RippleFlags = 3496;
        public const int RippleStrength = 3500;
        public const int RippleRain = 3504;
        public const int RippleStatus = 3508;
        public const int WfSpheres = 3512;
        public const int FpStatus2 = 3688;
        public const int AfFlags = 3692;
        public const int AfFocus = 3696;
        public const int AfFnumber = 3700;
        public const int AfU = 3704;
        public const int AfV = 3708;
        public const int AfShot = 3712;
        public const int FlareSun = 3716;
        public const int FlareOther = 3720;
        public const int FlareFavour = 3724;
        public const int FlareLimit = 3728;
        public const int FlareSunU = 3732;
        public const int FlareSunV = 3736;
        public const int FlareSunFlags = 3740;
        public const int PostFlags = 3744;
        public const int PostStatus = 3748;
        public const int PostCrc = 3752;
        public const int PostTarget = 3756;
        public const int PostFormats = 3760;
        public const int MotionStatus = 3764;
        public const int SceneStatus = 3768;
        public const int SceneTarget = 3772;
        public const int SceneFormat = 3776;
        public const int LutStatus = 3780;
        public const int ToneStatus = 3784;
        public const int ShadowFlags2 = 3788;
        public const int ShadowRays = 3792;
        public const int MicroStrength = 3796;
        public const int ShadowStatus2 = 3800;
        public const int OvFill = 3804;
        public const int OvHaze = 3808;
        public const int OvRough = 3812;
        public const int OvStatus = 3816;
        public const int NoiseFlags = 3820;
        public const int NoiseStatus = 3824;
        public const int ContactShare = 3828;
        public const int LampContactShare = 3832;
        public const int FpDirt = 3836;
    }
}

/// <summary>Byte offsets in Local\Lightwarden.Atmos.v1 (4096 bytes).</summary>
internal static class AtmosLayout
{
    public const int MappingSize = 4096;
    /// <summary>Fog.hpp Block.</summary>
    internal static class Fog
    {
        public const int RegionBase = 0, RegionSize = 256;
        public const int Magic = 0;
        public const int Version = 4;
        public const int Seq = 8;
        public const int EmCounts = 12;
        public const int PluginTick = 16;
        public const int FogFlags = 24;
        public const int FogQuality = 28;
        public const int FogShadow = 32;
        public const int FogHaze = 36;
        public const int FogHazeBright = 40;
        public const int FogHazeG = 44;
        public const int FogHazeAmb = 48;
        public const int FogReach = 52;
        public const int FogHistory = 56;
        public const int FogLampBright = 60;
        public const int FogLampG = 64;
        public const int FogLampNear = 68;
        public const int FogDensMul = 72;
        public const int FogMist = 76;
        public const int FogMistLevel = 80;
        public const int FogMistHeight = 84;
        public const int FogNoise = 88;
        public const int FogNoiseSize = 92;
        public const int FogDrift = 96;
        public const int FogWindX = 100;
        public const int FogWindZ = 104;
        public const int FogGameShafts = 108;
        public const int FogFlags3 = 112;
        public const int FogGlow = 116;
        public const int FogMistGround = 120;
        public const int SnowWord = 124;
        public const int AddonMinor = 128;
        public const int FogStatus = 132;
        public const int FogStatus2 = 136;
        public const int LampStatus = 144;
        public const int FogStatus3 = 152;
        public const int GlowStatus = 160;
        public const int FxStatus = 168;
        public const int FxCounts = 172;
        public const int FxLightLamps = 176;
        public const int FxLightShade = 180;
        public const int PrecipLamps = 184;
        public const int PrecipShade = 188;
        public const int PrecipStatus = 192;
        public const int PrecipCounts = 196;
        public const int FxfogFlags = 200;
        public const int GlowStrength = 204;
        public const int GlowDeny = 208;
        public const int Fog157Flags = 224;
        public const int FxfogStatus = 228;
        public const int GlowCounts = 232;
        public const int DustCounts = 236;
        public const int GlowCrcs = 240;
    }
    /// <summary>Fx_dof.hpp Region.</summary>
    internal static class FxDof
    {
        public const int RegionBase = 256, RegionSize = 16;
        public const int Seq = 256;
        public const int Flags = 260;
        public const int Status = 264;
        public const int Counts = 268;
    }
    /// <summary>Raw-regions.h (refl.hpp write_gear_status (the add-on's words); AtmosBridge.cs GearReflStatus, GearReflCounts).</summary>
    internal static class GearRefl
    {
        public const int RegionBase = 272, RegionSize = 8;
        public const int Status = 272;
        public const int Counts = 276;
    }
    /// <summary>Raw-regions.h (surfaces.hpp read_gear (kGearOffset); AtmosBridge.cs PublishGear).</summary>
    internal static class Gear
    {
        public const int RegionBase = 280, RegionSize = 24;
        public const int Seq = 280;
        public const int Flags = 284;
        public const int Polish = 288;
        public const int Shine = 292;
        public const int HairPolish = 296;
        public const int OlderBare = 300;
    }
    /// <summary>Raw-regions.h (ambient.hpp read_cam, read_eye (1.73 LX), publish_cam (kCamOffset); AtmosBridge.cs PublishCameraLight, TryReadCameraLight).</summary>
    internal static class CamLight
    {
        public const int RegionBase = 304, RegionSize = 48;
        public const int Seq = 304;
        public const int Flags = 308;
        public const int Scale = 312;
        public const int EyeScale = 316;
        public const int Status = 320;
        public const int Counts = 324;
        public const int GameDiffuse = 328;
        public const int GameSpecular = 332;
        public const int ScaleUsed = 336;
        public const int Shaders = 340;
        public const int SkinDiffuse = 344;
        public const int SkinSpecular = 348;
    }
    /// <summary>Gi.hpp FillRegion.</summary>
    internal static class GiFill
    {
        public const int RegionBase = 352, RegionSize = 128;
        public const int Seq = 352;
        public const int Version = 356;
        public const int PluginTick = 360;
        public const int Flags = 368;
        public const int Strength = 372;
        public const int Bend = 376;
        public const int SkyShare = 380;
        public const int Refl = 384;
        public const int NearRadius = 388;
        public const int PoolFlags = 392;
        public const int PoolAmount = 396;
        public const int PoolSoft = 400;
        public const int LfFlags = 404;
        public const int ReservedP = 408;
        public const int ASeq = 416;
        public const int AVersion = 420;
        public const int Status = 424;
        public const int Draws = 428;
        public const int NearUsed = 432;
        public const int Missing = 436;
        public const int PoolStatus = 440;
        public const int PoolCascades = 444;
        public const int PoolNearM = 448;
        public const int LfStatus = 452;
        public const int ReservedA = 456;
    }
    /// <summary>Fog.hpp Fog157.</summary>
    internal static class Fog157
    {
        public const int RegionBase = 480, RegionSize = 32;
        public const int ThinBelow = 480;
        public const int RollStrength = 484;
        public const int RollSize = 488;
        public const int RollSpeed = 492;
        public const int Pool = 496;
        public const int PoolFill = 500;
        public const int Water = 504;
        public const int PoolReach = 508;
    }
    /// <summary>Camera.hpp Region.</summary>
    internal static class Camera
    {
        public const int RegionBase = 512, RegionSize = 256;
        public const int Seq = 512;
        public const int Version = 516;
        public const int PluginTick = 520;
        public const int Mode = 528;
        public const int Flags = 532;
        public const int Epoch = 536;
        public const int Ev = 540;
        public const int Adapt = 544;
        public const int Centre = 548;
        public const int Fnumber = 552;
        public const int Angle = 556;
        public const int Shutter = 560;
        public const int Iso = 564;
        public const int Noise = 568;
        public const int Focus = 572;
        public const int HdrFlags = 588;
        public const int HdrPeak = 592;
        public const int HdrPaper = 596;
        public const int HdrUiFlags = 600;
        public const int HdrUiBright = 604;
        public const int DlssCtl = 612;
        public const int FsrProbe = 616;
        public const int FsrProbeGame = 620;
        public const int FsrCtl = 624;
        public const int FsrReach = 628;
        public const int FxCeil = 632;
        public const int FocusPeak = 636;
        public const int ASeq = 640;
        public const int Status = 644;
        public const int Readings = 648;
        public const int Key = 652;
        public const int Base = 656;
        public const int BaseEpoch = 660;
        public const int LightEv = 664;
        public const int Raw = 668;
        public const int ToneMode = 672;
        public const int BaseCount = 676;
        public const int HdrStatus = 680;
        public const int HdrUiStatus = 684;
        public const int HdrUiK = 688;
        public const int HdrBbStatus = 692;
        public const int Fm2Flags = 720;
        public const int Fm2Density = 724;
        public const int Fm2Height = 728;
        public const int Fm2Wisps = 732;
        public const int Fm2Bright = 736;
        public const int DlssStatus = 740;
        public const int HdrOwnStatus = 756;
        public const int HdrOwnNits = 760;
        public const int FsrStatus = 764;
    }
    /// <summary>Stack.hpp Region.</summary>
    internal static class Stack
    {
        public const int RegionBase = 768, RegionSize = 256;
        public const int Seq = 768;
        public const int Version = 772;
        public const int PluginTick = 776;
        public const int State = 784;
        public const int Epoch = 788;
        public const int Focus = 792;
        public const int Share = 796;
        public const int Frames = 800;
        public const int Flags = 804;
        public const int FmSeq = 808;
        public const int FmFlags = 812;
        public const int FmStrength = 816;
        public const int FmClose = 820;
        public const int FmCurl = 824;
        public const int FmAnchorX = 828;
        public const int FmAnchorY = 832;
        public const int FmAnchorZ = 836;
        public const int FmDiscs = 840;
        public const int FmSize = 844;
        public const int FmTick = 848;
        public const int FmStatus = 856;
        public const int FmSteps = 860;
        public const int FmGpuSolve = 864;
        public const int FmGpuMarch = 868;
        public const int Fm2Status = 884;
        public const int FmGpuFine = 888;
        public const int FmGpuScenery = 892;
        public const int ASeq = 896;
        public const int Status = 900;
        public const int Readings = 904;
        public const int DofFocus = 908;
        public const int DofFnumber = 912;
        public const int DofK = 916;
        public const int DofWidth = 920;
        public const int Blades = 924;
        public const int BladeRotation = 928;
        public const int BladeCurve = 932;
        public const int Bubble = 936;
        public const int Rings = 940;
        public const int Anamorphic = 944;
        public const int FramesSent = 948;
        public const int StateSent = 952;
        public const int RainSeq = 956;
        public const int RainFlags = 960;
        public const int RainTick = 964;
        public const int RainAmount = 968;
        public const int RainStreak = 972;
        public const int RainThick = 976;
        public const int RainSpeed = 980;
        public const int RainCarry = 984;
        public const int RainBright = 988;
        public const int RainSplash = 992;
        public const int RainFar = 996;
        public const int RainCap = 1000;
        public const int RainWindX = 1004;
        public const int RainWindZ = 1008;
        public const int RainStatus = 1012;
        public const int RainAlive = 1016;
        public const int RainSkipped = 1020;
    }
    /// <summary>Foliage.hpp Region.</summary>
    internal static class Leaves
    {
        public const int RegionBase = 1024, RegionSize = 128;
        public const int Seq = 1024;
        public const int Version = 1028;
        public const int PluginTick = 1032;
        public const int Flags = 1040;
        public const int Strength = 1044;
        public const int Reach = 1048;
        public const int Lobe = 1052;
        public const int ReservedP = 1056;
        public const int ASeq = 1088;
        public const int Status = 1092;
        public const int Drawn = 1096;
        public const int Why = 1100;
        public const int LeafType = 1104;
        public const int LeafProfile = 1108;
        public const int LeafSss = 1112;
        public const int LeafBack = 1116;
        public const int GrassType = 1120;
        public const int GrassProfile = 1124;
        public const int GrassSss = 1128;
        public const int GrassBack = 1132;
        public const int BackTypes = 1136;
        public const int ReservedA = 1140;
    }
    /// <summary>Surfaces.hpp Region.</summary>
    internal static class Surfaces
    {
        public const int RegionBase = 1152, RegionSize = 256;
        public const int Seq = 1152;
        public const int Version = 1156;
        public const int PluginTick = 1160;
        public const int Flags = 1168;
        public const int Aa = 1172;
        public const int AaMax = 1176;
        public const int Rain = 1180;
        public const int CamUp = 1184;
        public const int CamSpeed = 1188;
        public const int Snow = 1192;
        public const int SnowWhite = 1196;
        public const int Roof = 1200;
        public const int RoofOk = 1248;
        public const int Cam = 1252;
        public const int Epoch = 1264;
        public const int Look = 1268;
        public const int ASeq = 1280;
        public const int Status = 1284;
        public const int WetnessStatus = 1288;
        public const int Wetness = 1292;
        public const int WetnessRaw = 1296;
        public const int WetnessWrites = 1328;
        public const int FallSeq = 1332;
        public const int FallFlags = 1336;
        public const int FallTick = 1340;
        public const int FallAmount = 1344;
        public const int FallSize = 1348;
        public const int FallSpeed = 1352;
        public const int FallFlutter = 1356;
        public const int FallFar = 1360;
        public const int FallCap = 1364;
        public const int FallCarry = 1368;
        public const int FallWindX = 1372;
        public const int FallWindZ = 1376;
        public const int FallStatus = 1380;
        public const int FallAlive = 1384;
        public const int FallSkipped = 1388;
        public const int FallUs = 1392;
        public const int FallMelt = 1396;
        public const int FallLandCap = 1400;
        public const int FallLanded = 1404;
    }
    /// <summary>Lamp_shadows.hpp CharaRegion.</summary>
    internal static class LampChara
    {
        public const int RegionBase = 1408, RegionSize = 128;
        public const int Seq = 1408;
        public const int Version = 1412;
        public const int PluginTick = 1416;
        public const int Flags = 1424;
        public const int Caster = 1428;
        public const int Lift = 1432;
        public const int SsSeq = 1436;
        public const int SsTick = 1440;
        public const int SsFlags = 1444;
        public const int SsStrength = 1448;
        public const int SsDensity = 1452;
        public const int SsSize = 1456;
        public const int SsClear = 1460;
        public const int StAnchorX = 1464;
        public const int StAnchorZ = 1468;
        public const int ASeq = 1472;
        public const int Status = 1476;
        public const int Maps = 1480;
        public const int Lookups = 1484;
        public const int Held = 1488;
        public const int GameReads = 1492;
        public const int StAnchorY = 1496;
        public const int SsStatus = 1500;
        public const int StStep = 1504;
    }
    /// <summary>Lamp_bake.hpp Region.</summary>
    internal static class LampBake
    {
        public const int RegionBase = 1536, RegionSize = 512;
        public const int Seq = 1536;
        public const int Version = 1540;
        public const int PluginTick = 1544;
        public const int Flags = 1552;
        public const int FileSeq = 1556;
        public const int Slot = 1560;
        public const int Territory = 1564;
        public const int Face = 1568;
        public const int MaxCubes = 1572;
        public const int SoftNearest = 1576;
        public const int Bias = 1580;
        public const int GlowFace = 1584;
        public const int CbSeq = 1588;
        public const int CbFlags = 1592;
        public const int CbCount = 1596;
        public const int CbEpoch = 1600;
        public const int CbRadius = 1604;
        public const int CbPos = 1608;
        public const int CbSlack = 1752;
        public const int ReservedP = 1764;
        public const int ASeq = 1792;
        public const int Status = 1796;
        public const int FileSeqRead = 1800;
        public const int Lamps = 1804;
        public const int Cubes = 1808;
        public const int FacesLast = 1812;
        public const int Drawn = 1816;
        public const int DrawnUnshadowed = 1820;
        public const int Unbaked = 1824;
        public const int CubeMb = 1828;
        public const int Tris = 1832;
        public const int Instances = 1836;
        public const int SoftDraws = 1840;
        public const int CheapDraws = 1844;
        public const int Masks = 1848;
        public const int CbASeq = 1852;
        public const int CbStatus = 1856;
        public const int CbMatched = 1860;
        public const int CbGiven = 1864;
        public const int CbLeft = 1880;
        public const int CbUnknown = 1896;
        public const int CbBuffers = 1900;
        public const int CbReads = 1904;
        public const int CbPlayerDist = 1908;
        public const int CbPlayerDy = 1912;
        public const int CbCheck = 1916;
        public const int FmDisc = 1920;
        public const int ReservedA = 2040;
    }
    /// <summary>Gi_lamps.hpp Region.</summary>
    internal static class GiLamps
    {
        public const int RegionBase = 2048, RegionSize = 416;
        public const int Seq = 2048;
        public const int Version = 2052;
        public const int PluginTick = 2056;
        public const int Flags = 2064;
        public const int Strength = 2068;
        public const int Taps = 2072;
        public const int BFlags = 2076;
        public const int BStrength = 2080;
        public const int BProbes = 2084;
        public const int BRays = 2088;
        public const int BCam = 2092;
        public const int BSpacing = 2104;
        public const int BReach = 2108;
        public const int BHysteresis = 2112;
        public const int BMore = 2116;
        public const int CThickness = 2120;
        public const int CReach = 2124;
        public const int HStrength = 2128;
        public const int T7Flags = 2132;
        public const int T7Least = 2136;
        public const int LmFlags = 2140;
        public const int LmLamps = 2144;
        public const int LmSize = 2148;
        public const int LmTarget = 2152;
        public const int LmOwnCap = 2168;
        public const int LmOwnShare = 2172;
        public const int AeK = 2176;
        public const int AeCount = 2180;
        public const int AePos = 2184;
        public const int AeHeight = 2296;
        public const int ReservedP1 = 2300;
        public const int ASeq = 2304;
        public const int Status = 2308;
        public const int Lamps = 2312;
        public const int InFile = 2316;
        public const int Frames = 2320;
        public const int DarkDraws = 2324;
        public const int MaxLamps = 2328;
        public const int BStatus = 2332;
        public const int BLighting = 2336;
        public const int BInside = 2340;
        public const int BAway = 2344;
        public const int BRaysDone = 2348;
        public const int BTris = 2352;
        public const int BItems = 2356;
        public const int BFrames = 2360;
        public const int BBuildMs = 2364;
        public const int CStatus = 2368;
        public const int CPixels = 2372;
        public const int HStatus = 2376;
        public const int HDraws = 2380;
        public const int SStatus = 2384;
        public const int SDraws = 2388;
        public const int SPixels = 2392;
        public const int SPixelsNow = 2396;
        public const int T7Status = 2400;
        public const int T7BackDraws = 2404;
        public const int LmStatus = 2408;
        public const int LmMapped = 2412;
        public const int LmDraws = 2416;
        public const int LmCube = 2420;
        public const int LmMs = 2436;
        public const int AeStatus = 2440;
        public const int DustStatus = 2444;
        public const int DustFrames = 2448;
        public const int ReservedA1 = 2452;
    }
    /// <summary>Face.hpp Region.</summary>
    internal static class Face
    {
        public const int RegionBase = 2464, RegionSize = 96;
        public const int Seq = 2464;
        public const int Version = 2468;
        public const int PluginTick = 2472;
        public const int Flags = 2480;
        public const int WetStrength = 2484;
        public const int WetGloss = 2488;
        public const int LidStrength = 2492;
        public const int LidReach = 2496;
        public const int WhiteStrength = 2500;
        public const int MinPx = 2504;
        public const int SharpShare = 2508;
        public const int CreaseStrength = 2512;
        public const int PupilStrength = 2516;
        public const int CorneaStrength = 2520;
        public const int DepthStrength = 2524;
        public const int ASeq = 2528;
        public const int Status = 2532;
        public const int Counts = 2536;
        public const int Left = 2540;
        public const int PupilScale = 2544;
        public const int PupilKey = 2548;
        public const int EyeCounts = 2552;
        public const int ReservedA = 2556;
    }
    /// <summary>Raw-regions.h (vram.hpp write_block; AtmosBridge.cs TryReadVram).</summary>
    internal static class Vram
    {
        public const int RegionBase = 2560, RegionSize = 40;
        public const int Seq = 2560;
        public const int Version = 2564;
        public const int Status = 2568;
        public const int Reads = 2572;
        public const int Budget = 2576;
        public const int Usage = 2580;
        public const int Peak = 2584;
        public const int SysBudget = 2588;
        public const int SysUsage = 2592;
        public const int ReadTick = 2596;
    }
    /// <summary>Fog.hpp Fog157Status.</summary>
    internal static class Fog157Status
    {
        public const int RegionBase = 2600, RegionSize = 24;
        public const int Status = 2600;
        public const int SkipFrames = 2604;
        public const int Opacity150 = 2608;
        public const int WaterH = 2616;
        public const int March = 2620;
    }
    /// <summary>Transmission.hpp HairSunRegion.</summary>
    internal static class HairSun
    {
        public const int RegionBase = 2624, RegionSize = 64;
        public const int Seq = 2624;
        public const int Version = 2628;
        public const int PluginTick = 2632;
        public const int Flags = 2640;
        public const int Share = 2644;
        public const int Brightness = 2648;
        public const int Shape = 2652;
        public const int Reach = 2656;
        public const int Depth = 2660;
        public const int OpStrength = 2664;
        public const int WideStart = 2668;
        public const int ASeq = 2672;
        public const int Status = 2676;
        public const int Counts = 2680;
        public const int UnknownCrc = 2684;
    }
    /// <summary>Clouds.hpp RegionS.</summary>
    internal static class CloudsS
    {
        public const int RegionBase = 2688, RegionSize = 64;
        public const int Moon = 2688;
        public const int Night = 2692;
        public const int MoonLight = 2696;
        public const int MoonFloor = 2700;
        public const int Shadow = 2704;
        public const int ShadowSteps = 2708;
        public const int ShadowReach = 2712;
        public const int StStep2 = 2716;
        public const int AStatus = 2740;
        public const int AShadowTexels = 2744;
        public const int Rays = 2748;
    }
    /// <summary>Fog.hpp Fixes.</summary>
    internal static class FogFixes
    {
        public const int RegionBase = 2752, RegionSize = 128;
        public const int Flags2 = 2752;
        public const int ClampWidth = 2756;
        public const int MissSamples = 2760;
        public const int JumpM = 2764;
        public const int JumpDeg = 2768;
        public const int SmokeLamps = 2772;
        public const int SmokeShade = 2776;
        public const int SmokeOwn = 2780;
        public const int SmokeDeny = 2784;
        public const int SmokeAllow = 2816;
        public const int Status = 2848;
        public const int Status2 = 2852;
        public const int SmokeCounts = 2856;
        public const int SmokeCrcs = 2860;
        public const int PlayerDist = 2876;
    }
    /// <summary>Water_own.hpp WaterOwnRegion.</summary>
    internal static class WaterOwn
    {
        public const int RegionBase = 2880, RegionSize = 256;
        public const int Seq = 2880;
        public const int Version = 2884;
        public const int PluginTick = 2888;
        public const int Flags = 2896;
        public const int RippleStrength = 2900;
        public const int GlintStrength = 2904;
        public const int SunDeg = 2908;
        public const int DepthMax = 2912;
        public const int Clarity = 2916;
        public const int CausticsStrength = 2920;
        public const int CausticsDepth = 2924;
        public const int DiveStrength = 2928;
        public const int CineFlags = 2932;
        public const int ShaftStrength = 2936;
        public const int ShaftReach = 2940;
        public const int ShaftSteps = 2944;
        public const int SparkleStrength = 2948;
        public const int SparkleSize = 2952;
        public const int DetailStrength = 2956;
        public const int Richness = 2960;
        public const int CineClarity = 2964;
        public const int CrispPower = 2968;
        public const int Fringe = 2972;
        public const int ShaftWidth = 2976;
        public const int WaveLevel = 2980;
        public const int WaveHeight = 2984;
        public const int WaveChop = 2988;
        public const int GameWaves = 2992;
        public const int FineStrength = 2996;
        public const int WindDeg = 3000;
        public const int TessDensity = 3004;
        public const int ASeq = 3008;
        public const int Status = 3012;
        public const int Counts = 3016;
        public const int CpuUs = 3020;
        public const int Crc = 3024;
        public const int Info = 3056;
        public const int Frames = 3088;
        public const int DiveStatus = 3092;
        public const int DiveCounts = 3096;
        public const int DiveCpuUs = 3100;
        public const int CineStatus = 3104;
        public const int CineCpuUs = 3108;
        public const int WaveStatus = 3112;
        public const int WaveWindDeg = 3116;
        public const int WaveWindLen = 3120;
        public const int WaveLevelUsed = 3124;
        public const int WaveDraws = 3128;
        public const int TessStatus = 3132;
    }
    /// <summary>Planar.hpp MirrorRegion.</summary>
    internal static class Mirror
    {
        public const int RegionBase = 3136, RegionSize = 256;
        public const int Seq = 3136;
        public const int Version = 3140;
        public const int PluginTick = 3144;
        public const int Flags = 3152;
        public const int Zone = 3156;
        public const int WaterFlags = 3160;
        public const int DustSeq = 3164;
        public const int DustFlags = 3168;
        public const int DustStreamers = 3172;
        public const int DustPowder = 3176;
        public const int DustSize = 3180;
        public const int DustLife = 3184;
        public const int DustWindX = 3188;
        public const int DustWindZ = 3192;
        public const int DustOpacity = 3196;
        public const int DustTint = 3200;
        public const int DustTintRgb = 3204;
        public const int DustTick = 3208;
        public const int DustCount = 3216;
        public const int DustTurb = 3220;
        public const int W3Foam = 3224;
        public const int W3FoamAmount = 3228;
        public const int W3Crest = 3232;
        public const int AirFlags = 3236;
        public const int SwayAmount = 3240;
        public const int SwayGusts = 3244;
        public const int MoteAmount = 3248;
        public const int MoteSize = 3252;
        public const int MoteBright = 3256;
        public const int SunNow = 3260;
        public const int ASeq = 3264;
        public const int Status = 3268;
        public const int Culled = 3272;
        public const int CulledUnder = 3276;
        public const int CulledOutside = 3280;
        public const int CulledRect = 3284;
        public const int Tested = 3288;
        public const int Untested = 3292;
        public const int Redrawn = 3296;
        public const int CpuUs = 3300;
        public const int MeshesReady = 3304;
        public const int MeshesPending = 3308;
        public const int MeshesCant = 3312;
        public const int Margin = 3316;
        public const int PlaneMisses = 3320;
        public const int LibKinds = 3324;
        public const int LibKb = 3328;
        public const int Placed = 3332;
        public const int Matched = 3336;
        public const int Missing = 3340;
        public const int WithKind = 3344;
        public const int Drawn = 3348;
        public const int Check48 = 3352;
        public const int LibOnly = 3356;
        public const int Without = 3360;
        public const int InView = 3364;
        public const int InViewKind = 3368;
        public const int Varied = 3372;
        public const int Unplaced = 3376;
        public const int RStatus = 3380;
        public const int RCpuUs = 3384;
        public const int RDraws = 3388;
    }
    /// <summary>Perf_gpu.hpp Region.</summary>
    internal static class PerfGpu
    {
        public const int RegionBase = 3456, RegionSize = 112;
        public const int Seq = 3456;
        public const int Version = 3460;
        public const int PluginTick = 3464;
        public const int Flags = 3472;
        public const int ImpK = 3476;
        public const int ImpFade = 3480;
        public const int PomFlags = 3484;
        public const int ASeq = 3488;
        public const int Status = 3492;
        public const int PomShaders = 3496;
        public const int PomTwins = 3500;
        public const int PomFailed = 3504;
        public const int PomSwaps = 3508;
        public const int PomFirstHr = 3512;
        public const int HexShaders = 3516;
        public const int HexJudged = 3520;
        public const int HexWaiting = 3524;
        public const int HexHereYes = 3528;
        public const int HexHereNo = 3532;
        public const int HexDraws = 3536;
        public const int HexSheetSerial = 3540;
        public const int HexPicks = 3544;
        public const int ReservedH = 3548;
        public const int HexSheetReq = 3552;
        public const int HexCmdSeq = 3556;
        public const int HexCmd = 3560;
        public const int ReservedP2 = 3564;
    }
    /// <summary>Wcache.hpp Region.</summary>
    internal static class WorldGi
    {
        public const int RegionBase = 3568, RegionSize = 192;
        public const int Seq = 3568;
        public const int Version = 3572;
        public const int PluginTick = 3576;
        public const int Flags = 3584;
        public const int Strength = 3588;
        public const int Cells = 3592;
        public const int Reach = 3596;
        public const int CellPx = 3600;
        public const int CloudsX = 3604;
        public const int CloudsY = 3608;
        public const int ReservedP = 3612;
        public const int ASeq = 3648;
        public const int Status = 3652;
        public const int Active = 3656;
        public const int Listed = 3660;
        public const int Updated = 3664;
        public const int Rays = 3668;
        public const int FromScreen = 3672;
        public const int FromSeen = 3676;
        public const int LitHere = 3680;
        public const int Sky = 3684;
        public const int Made = 3688;
        public const int Full = 3692;
        public const int Inside = 3696;
        public const int Frames = 3700;
        public const int Mb = 3704;
        public const int CloudsSays = 3708;
        public const int ReservedA = 3712;
    }
    /// <summary>Clouds.hpp Region.</summary>
    internal static class Clouds
    {
        public const int RegionBase = 3760, RegionSize = 192;
        public const int Seq = 3760;
        public const int Version = 3764;
        public const int PluginTick = 3768;
        public const int Flags = 3776;
        public const int Cover = 3780;
        public const int Base = 3784;
        public const int Thickness = 3788;
        public const int Speed = 3792;
        public const int WindDeg = 3796;
        public const int Density = 3800;
        public const int Sun = 3804;
        public const int Sky = 3808;
        public const int Reach = 3812;
        public const int Fade = 3816;
        public const int Size = 3820;
        public const int Glow = 3824;
        public const int Steps = 3828;
        public const int KType = 3832;
        public const int KRagged = 3836;
        public const int KCirrus = 3840;
        public const int KCirrusH = 3844;
        public const int KBanks = 3848;
        public const int KTowers = 3852;
        public const int ASeq = 3856;
        public const int Status = 3860;
        public const int Counts = 3864;
        public const int CpuUs = 3868;
        public const int Frames = 3872;
        public const int Half = 3876;
        public const int GpuMs = 3880;
        public const int CovSeq = 3884;
        public const int CovKind = 3888;
        public const int CovId = 3892;
        public const int CovSize = 3896;
        public const int CovMip = 3900;
        public const int CovMean = 3904;
        public const int CovKonst = 3912;
        public const int CovUpper = 3920;
        public const int CovMiddle = 3924;
        public const int CovLower = 3928;
        public const int CovAbove = 3932;
        public const int CovLightIdx = 3936;
    }
    /// <summary>Wlayer.hpp Region.</summary>
    internal static class WeatherLayers
    {
        public const int RegionBase = 3952, RegionSize = 144;
        public const int Seq = 3952;
        public const int Version = 3956;
        public const int PluginTick = 3960;
        public const int Flags = 3968;
        public const int Count = 3972;
        public const int HidePs = 3976;
        public const int HideIdx = 4000;
        public const int WindFlags = 4024;
        public const int CloudsMid = 4028;
        public const int ASeq = 4032;
        public const int Status = 4036;
        public const int SeenPs = 4040;
        public const int SeenIdx = 4064;
        public const int WindStatus = 4088;
        public const int WindLeft = 4092;
    }
}
