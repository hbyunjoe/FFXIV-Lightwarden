using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Configuration;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Keys;
using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace Lightwarden;

[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 7;
    public bool Enabled = true;
    public bool RunInWorld = true, RunInDuties = true, RunInCutscenes = true, RunInGpose = true;
    public int ActivityNoFx = 0;
    public bool HoldThroughFade = true;
    public bool HideInCutscenes = true;
    public bool BridgeGpose = true;
    public bool HideInGpose = true;
    public bool FindSpeaker = true;
    public bool EyeFocus = true;
    public bool Autofocus = true;
    public float AfFClose = 1.4f, AfFMedium = 2f, AfFFull = 4.0f, AfFWide = 8.0f, AfFHoldTwo = 5.6f, AfRackSeconds = 0.8f;
    public bool AfAuthoredHint = true, AfListener = true;
    public bool AfFollowAuthoredRacks = true, AfAuthoredWhenNoFace = true, AfSnapAfterNoFace = true;
    public bool CutSwingsNotCuts = true;
    public bool AfCloseUps = true;
    public float AfFreedom = 1f;
    public bool AfActor = true;
    public float AfActorSpeed = 0.35f;
    public bool AfRowRack = true;
    public float AfRowChance = 0.35f;
    public bool AfDepth = true;
    public bool AfDepthHidden = true, AfDepthObjects = true, AfDepthHeld = true, AfDepthShown = true;
    public bool AfTargetHint = true;
    public bool AfClipFixes = true;
    public bool AfHintFixes = true;
    public bool AfCalm = true;
    public bool AfCalmActor = true, AfCalmWinner = true, AfCalmDepthFollow = true, AfCalmNoSnaps = true, AfCalmFNumber = true;
    public bool AfCalmDepthHysteresis = true, AfCalmRackLength = true, AfCalmEmptyAir = true;
    public bool TrueSunAngle = true;
    public float SunMinElevation = 15f;
    public float SunAngleAmount = 1f;
    public bool SmoothSun = true;
    public bool SmoothDawnDusk = true;
    public float DawnDuskMinutes = 30f;
    public bool Leaves = true;
    public bool LeavesTrees = true;
    public bool LeavesGrass = true;
    public float LeavesStrength = 0.48f;
    public float LeavesAmount = 0.33f;
    public float LeavesReach = 0.5f;
    public float LeavesLobe = 0.21f;
    public bool LeavesTest = false;
    public bool LightingTweaks = true;
    public float AmbientStrength = 0.02f;
    public float WorldAmbient = 0.74f;
    public bool DayNight = true;
    public float WorldAmbientNight = 0.26f;
    public float AmbientStrengthNight = 0f;
    public bool HouseShade = true;
    public float HouseShadeStrength = 1f;
    public bool SkinFollowsFill = true;
    public float CameraLight = 0.53f;
    public float CameraLightNight = 0.21f;
    public bool FaintGlows = true;
    public float FaintGlow = 0.35f;
    public float FaintGlowNight = 0.05f;
    public bool ShineFollow = true;
    public float Shine = 1f;
    public bool EyeEmissiveFollow = true;
    public float EyeEmissive = 1f;
    public bool FollowLight = false;
    public bool CameraLightEyes = true;
    public float CameraLightEyesStrength = 1f;
    public bool GearRimFollow = true;
    public float GearRim = 1f;
    public float Moonlight = 0.21f;
    public float NightLampLess = 0f;
    public float ShadowCoolness = 0.47f;
    public bool SmoothLighting = true;
    public float SmoothLightingSeconds = 1.5f;
    public bool SoftShadows = true;
    public float SoftShadowSize = 0.55f;
    public float SoftShadowSharpest = 2.96f;
    public float SoftShadowMaxDistance = 10f;
    public int SoftShadowQuality = 4;
    public bool SoftShadowTemporal = true;
    public bool SoftShadowDenoise = true;
    public bool SoftShadowExact = true;
    public bool SoftShadowRays = true;
    public bool MicroShadows = true;
    public float MicroShadowStrength = 0.25f;
    public bool MicroShadowsAfterDenoise = false;
    public float MicroShadowsAfterStrength = 1f;
    public bool SoftShadowCompare = false;
    public float SoftShadowSlopeBias = 0f;
    public float SoftShadowBiasMm = 2f;
    public float SoftShadowCasterBias = 0.45f;
    public float SoftShadowCharaLift = 1.5f;
    public float SoftShadowCasterBiasWorld = 1.35f;
    public bool SunContactShadows = true;
    public float SunContactLength = 0.02f;
    public float SunContactStrength = 1f;
    public float SunContactThickness = 0.02f;
    public bool SunContactByDistance = false;
    public float SunContactShare = 0.5f;
    public float SunContactMaxDistance = 70f;
    public bool SunContactFine = false;
    public bool SunEvenEdges = false;
    public float SunEvenEdgesStrength = 1f;
    public bool ContactRealHalf = false;
    public bool ContactRealThickness = false;
    public float ContactRealLeast = 0.5f;
    public bool GiLampsCharaRealThickness = false;
    public bool Ao = true;
    public float AoRadius = 0.38f;
    public float AoAmount = 1.68f;
    public float AoThickness = 0.25f;
    public bool AoSmoothChara = false;
    public bool AoSmoothCharaCompare = false;
    public bool AoSmoothGround = false;
    public float AoSmoothGroundAmount = 0.4f;
    public bool AoSmoothGroundCompare = false;
    public float AoGrass = 1f, AoLeaves = 1f;
    public float AoCrease = 6f;
    public float AoFade = 200f;
    public int AoQuality = 0;
    public int AoMode = 2;
    public bool AoFilter = true;
    public float AoGame = 0.25f;
    public bool Gi = true;
    public float GiIntensity = 2.56f;
    public float GiRadius = 5.1f;
    public float GiThickness = 0.64f;
    public int GiQuality = 1;
    public bool GiDebug = false;
    public float GiBounce = 0.78f;
    public float GiSky = 0.1f;
    public float GiEffects = 1f;
    public float GiGlow = 12f;
    public float GiFalloff = 1.82f;
    public float GiGlowShadows = 1f;
    public float GiGlowShadowSoft = 1f;
    public float GiGlowShadowThick = 0.5f;
    public float GiGlowShadowMinHeight = 0.2f;
    public bool GiDebugGlow = false;
    public bool GiFill = true;
    public float GiFillStrength = 1f;
    public bool GiFillKeepBake = true;
    public float GiFillBend = 1f;
    public bool GiFillCharSky = true;
    public float GiFillSkyShare = 0.3f;
    public float GiFillReflections = 1f;
    public float GiFillNearRadius = 1f;
    public bool GiFillCompare = false;
    public bool GiFillView = false;
    public bool GiThisFrame = false;
    public bool GiThisFrameFill = true;
    public bool GiThisFrameCompare = false;
    public bool WorldGi = false;
    public float WorldGiStrength = 1f;
    public int WorldGiCells = 4096;
    public float WorldGiReach = 30f;
    public float WorldGiCellPx = 24f;
    public bool WorldGiCompare = false;
    public int WorldGiView = 0;
    public bool WorldGiLamps = false;
    public bool AoTemporal = false;
    public bool Fog = true;
    public float FogAmount = 1f;
    public float FogShadow = 0.75f;
    public float FogHaze = 0.5f;
    public float FogHazeBright = 1f;
    public bool FogHazeSunColour = false;
    public float FogHazeSunColourStrength = 0.5f;
    public bool FogSkyColour = true;
    public float FogSkyColourStrength = 0.88f;
    public float FogHazeG = 0.3f;
    public float FogHazeAmbient = 0.4f;
    public float FogReach = 160f;
    public float FogHistory = 0.85f;
    public int FogQuality = 3;
    public bool FogCompare = false;
    public int FogDebug = 0;
    public bool FogLamps = true;
    public bool FogLampShadows = true;
    public float FogLampBright = 0.66f;
    public float FogLampG = 0.42f;
    public float FogLampNear = 1f;
    public bool FogGlows = true;
    public float FogGlowBright = 1f;
    public bool FogShadeView = false;
    public bool FogSpellLight = false;
    public float FogSpellLightStrength = 1f;
    public bool FogSpellLightCompare = false;
    public bool FogSpellLightView = false;
    public bool FogSpellPush = false;
    public float FogSpellPushStrength = 1f;
    public bool FogSpellPushHeat = false;
    public bool FogSpellPushView = false;
    public bool FogTransparents = true;
    public bool FogEffects = true;
    public bool FogEffectsLit = true;
    public float FogEffectsLamps = 1f;
    public float FogEffectsShade = 1f;
    public bool FogPrecip = true;
    public float FogPrecipLamps = 1f;
    public float FogPrecipShade = 1f;
    public bool GameSnow = true;
    public float GameSnowSize = 0.6f;
    public float GameSnowAmount = 1f;
    public bool SnowFall = false;
    public float SnowFallAmount = 2f;
    public float SnowFallVisibility = 1f;
    public float SnowFallSizeCm = 1.5f;
    public float SnowFallSpeed = 1f;
    public float SnowFallFlutter = 1f;
    public float SnowFallCarry = 0.3f;
    public float SnowFallFar = 24f;
    public int SnowFallCap = 50000;
    public bool SnowFallLand = false;
    public float SnowFallMelt = 1f;
    public int SnowFallLandCap = 3000;
    public bool SnowFallLandMoving = true;
    public bool SnowFallCompare = false;
    public bool SnowFallTest = false;
    public bool RainFall = false;
    public float RainFallAmount = 2f;
    public float RainFallStreakMs = 20f;
    public float RainFallThickMm = 1.5f;
    public float RainFallSpeed = 1f;
    public float RainFallCarry = 0.3f;
    public float RainFallBright = 1f;
    public float RainFallVisibility = 1f;
    public float RainFallSplash = 0.25f;
    public float RainFallFar = 20f;
    public int RainFallCap = 80000;
    public bool RainFallRings = false;
    public bool RainFallLand = false;
    public bool RainFallDrips = false;
    public float RainFallDripsAmount = 1f;
    public float RainFallDripsEdge = 1.5f;
    public bool RainFallDripsView = false;
    public bool RainFallCompare = false;
    public bool RainFallTest = false;
    public bool FogHistoryClamp = true;
    public float FogClampWidth = 2f;
    public int FogMissSamples = 4;
    public bool FogJumpTest = true;
    public float FogJumpMetres = 4f;
    public float FogJumpDegrees = 30f;
    public bool FogSmooth = true;
    public bool FogLampBake = true;
    public bool FogSmokeLit = false;
    public float FogSmokeLamps = 1f;
    public float FogSmokeShade = 1f;
    public float FogSmokeOwnNight = 1f;
    public bool FogSmokeView = false;
    public string FogSmokeDeny = "";
    public string FogSmokeAllow = "";
    public bool SceneryFxLit = false;
    public float SceneryFxStrength = 1f;
    public bool SceneryFxView = false;
    public bool SceneryFxCompare = false;
    public bool FogGlowFade = true;
    public float FogGlowStrength = 1f;
    public string FogGlowNever = "";
    public bool FogDustFog = true;
    public bool FogGlowShape = true;
    public float FogGlowShapeTight = 1.73f;
    public float FogGlowShapeBright = 0.33f;
    public bool FxCeil = true;
    public float FxCeilStops = 8f;
    public bool FogSmokeSelf = false;
    public float FogSmokeSelfStrength = 0.7f;
    public bool FogThinSkip = false;
    public float FogThinBelow = 5f;
    public bool FogRolling = false;
    public float FogRollStrength = 0.6f;
    public float FogRollSize = 80f;
    public float FogRollSpeed = 1f;
    public bool FogPools = false;
    public float FogPoolStrength = 1f;
    public float FogPoolFill = 0.8f;
    public float FogPoolWater = 2f;
    public float FogPoolReach = 48f;
    public bool FogPoolsTerrain = true;
    public bool FogPoolsFloors = false;
    public bool FogPoolsFloorsSecond = true;
    public bool FogFluid = false;
    public bool FogMistSteady = true;
    public bool FogFluidAlong = true;
    public bool FogFloorEased = true;
    public bool Dust = false;
    public float DustAmount = 0.5f;
    public float DustSize = 0.12f;
    public float DustOpacity = 0.35f;
    public float DustTint = 0.5f;
    public int DustWhen = 0;
    public float DustPowder = 0.6f;
    public int DustPowderWhen = 0;
    public float DustBase = 0.05f;
    public bool DustBaseSoft = true;
    public bool DustMotion = true;
    public bool TreeSway = false;
    public float TreeSwayAmount = 1.8f;
    public float TreeSwayGusts = 0.5f;
    public bool FallLean = false;
    public float FallLeanAmount = 3f;
    public bool GrassSway = false;
    public float GrassSwayAmount = 2f;
    public bool GrassGusts = false;
    public float GrassGustsStrength = 1f;
    public bool WindGame = true;
    public bool Motes = false;
    public float MotesAmount = 0.3f;
    public float MotesSizeMm = 4f;
    public float MotesBright = 1f;
    public float FogFluidStrength = 1f;
    public float FogFluidClose = 15f;
    public float FogFluidSize = 1f;
    public float FogFluidEdgeSoft = 0f;
    public float FogFluidCurl = 0f;
    public bool FogFluidView = false;
    public bool FogFluidScenery = false;
    public bool FogFluidBanks = false;
    public bool FogFine = false;
    public float FogFineDensity = 2f;
    public float FogFineHeight = 1.5f;
    public float FogFineWisps = 0.6f;
    public float FogFineBright = 1f;
    public bool FogFineHalf = false;
    public bool FogFineWispsVary = true;
    public bool FogFineCompare = false;
    public bool FogWeather = true;
    public float[] FogWeatherFog = { 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f, 1f };
    public float[] FogWeatherHaze = { 1f, 1.2f, 2f, 0.7f, 1.5f, 1.5f, 2f, 0.7f, 1.5f, 1f };
    public float[] FogWeatherMist = { 0f, 0f, 60f, 0f, 20f, 10f, 0f, 0f, 10f, 0f };
    public float FogMorningMist = 15f;
    public float FogMistHeight = 10f;
    public float FogMistLevel = 0.1f;
    public bool FogMistFlight = true;
    public float FogDrift = 0.69f;
    public float FogDriftSize = 38f;
    public float FogDriftSpeed = 1.22f;
    public bool FogOwnWind = false;
    public float FogWindDir = 90f;
    public float FogWindSpeed = 2f;
    public float FogGameShafts = 1f;
    public bool Camera = true;
    public int CamGameplay = 0;
    public int CamCutscene = 2;
    public int CamGpose = 3;
    public float CamAutoEv = 0f;
    public float CamAutoAdapt = 1.5f;
    public float CamAutoCentre = 0.5f;
    public float CamAutoAngle = 180f;
    public bool CamAutoDof = true;
    public int CamAutoAperture = 27;
    public float CamCinemaEv = 0f;
    public float CamCinemaAdapt = 4f;
    public float CamCinemaCentre = 0.6f;
    public float CamCinemaAngle = 180f;
    public bool CamCinemaDof = true;
    public int CamCinemaAperture = 9;
    public bool CamCinemaSettle = true;
    public int CamAperture = 3;
    public int CamShutter = 36;
    public int CamIso = 1;
    public bool CamAperturePriority = true;
    public float CamManualEv = 0f;
    public bool CamRemeter = true;
    public bool CamLongExposure = true;
    public bool CamIsoNoise = true;
    public float CamIsoNoiseStrength = 1f;
    public float CamManualCentre = 0.5f;
    public float CamMeterSpeed = 0.3f;
    public string ExrFolder = "";
    public int PicSize = 1, PicFrames = 0, PicFormat = 0, PicFormatHdr = 0, PicQuality = 95;
    public bool PicHdr = false, PicHotkey = false;
    public bool GposeKeepSize = true;
    public bool PicClean = false;
    public float PicCleanHow = 1f;
    public bool ExrLayers = false;
    public bool Stack = true;
    public int StackFrames = 3;
    public float StackSmooth = 1.2f;
    public bool StackEven = true;
    public bool StackHotkey = true;
    public int GposeFocus = 0;
    public float GposeFocusX = 0.5f;
    public float GposeFocusY = 0.45f;
    public float GposeFocusArea = 0.02f;
    public float GposeFocusDistance = 3f;
    public bool GposePeak = false;
    public int GposePeakColour = 0;
    public float GposePeakSense = 0.5f;
    public bool Upright = false;
    public float UprightSize = 0.5f;
    public bool UprightThirds = false;
    public bool GposeFocusHotkey = true;
    public bool GposeWheelFocus = true;
    public float GposeWheelStep = 4f;
    public bool WheelStep4;
    public float GposeAfRack = 0.35f;
    public bool GposeAfMarkUp = false;
    public bool DofEffectsDepth = true;
    public bool GiGlowShadowReuse = true;
    public bool Refl = true;
    public float ReflIntensity = 2f;
    public int ReflQuality = 3;
    public bool ReflDebug = false;
    public float ReflThickness = 1f;
    public float ReflMaxRough = 1f;
    public bool ReflHistEdges = false;
    public bool ReflHistMore = false;
    public bool ReflSteady = true;
    public float ReflSteadyStrength = 1f;
    public bool ReflRecent = false;
    public float ReflRecentStrength = 1f;
    public bool ReflBright = true;
    public bool ReflFixes = true;
    public bool ReflFixesCompare = false;
    public bool ReflProbe = true;
    public bool ReflGearOneDraw = false;
    public bool ReflOlderOneDraw = false;
    public bool ReflGear = true;
    public float GearPolish = 0.8f;
    public float GearShine = 1.28f;
    public float HairPolish = 0.76f;
    public bool GearMetalView = false;
    public bool OlderMetalLikeNewer = true;
    public bool OlderMetalSun = true;
    public bool OlderMetalBare = true;
    public float OlderMetalBareAmount = 0.5f;
    public bool OlderMetalSharp = true;
    public bool OlderMetalLamps = true;
    public bool OlderMetalCamera = true;
    public bool ReflReuse = false;
    public bool ReflWater = true;
    public float WaterRough = 0f;
    public bool Skin = true;
    public int SkinQuality = 3;
    public float SkinSoftness = 1.6f;
    public bool SkinCompare = false;
    public bool SkinTransmission = true;
    public float SkinTransmissionStrength = 0.59f;
    public float SkinTransmissionReach = 3.4f;
    public bool SkinTransmissionTest = false;
    public bool SkinTransmissionLamps = false;
    public float SkinTransmissionLampsStrength = 1f;
    public bool SkinTransmissionLights = false;
    public int SkinTransmissionLightsMax = 4;
    public bool HairTransmission = true;
    public float HairTransmissionStrength = 2.05f;
    public float HairTransmissionReach = 2.9f;
    public float HairTransmissionSpread = 0.33f;
    public bool HairSoftLight = true;
    public float HairSoftLightShare = 0.53f;
    public float HairSoftLightBrightness = 1.02f;
    public float HairSoftLightShape = 0.42f;
    public bool HairSoftShadows = true;
    public float HairSoftShadowReach = 1.0f;
    public bool HairDepthColour = true;
    public float HairDepthColourReach = 2.0f;
    public bool HairSunCompare = false;
    public bool HairOpacity = false;
    public float HairOpacityStrength = 1.0f;
    public bool HairOpacityCompare = false;
    public bool HairWideSoft = false;
    public float HairWideStart = 3.0f;
    public float HairWideDark = 0.3f;
    public bool EyeLidShadow = false;
    public float EyeLidStrength = 1.0f;
    public float EyeLidReach = 3.5f;
    public bool EyeWet = false;
    public float EyeWetStrength = 1.0f;
    public float EyeWetSharpness = 0.6f;
    public bool EyeWhite = false;
    public float EyeWhiteStrength = 1.0f;
    public float EyeSmallest = 3.0f;
    public bool EyePupils = false;
    public float EyePupilStrength = 1.0f;
    public bool EyeCornea = false;
    public float EyeCorneaStrength = 1.0f;
    public bool EyeDepth = false;
    public float EyeDepthStrength = 1.0f;
    public bool EyeGlow = false;
    public float EyeGlowStrength = 1.0f;
    public bool SkinSharp = false;
    public float SkinSharpShare = 30f;
    public bool SkinCrease = false;
    public float SkinCreaseStrength = 1.0f;
    public bool HairSunTest = false;
    public bool HairEdgesMatch = true;
    public bool HairTipsShadow = true;
    public bool HairEdgesSmooth = true;
    public bool HairLendFilter = true;
    public bool HairClothLend = true;
    public bool SheerGearMotion = true;
    public float HairLendRadius = 24f;
    public bool HairEdgesInDepth = true;
    public float HairEdgesDepthCoverage = 0.55f;
    public bool HairEdgesSource = true;
    public bool LensFlare = true;
    public bool LensHideGameFlare = true;
    public float AetheryteGlow = 1f;
    public bool AetheryteShardsOnly = true;
    public bool AetheryteOwnOnly = true;
    public float GameGlare = 1f;
    public bool LensInReshade = true;
    public bool LensTest = false;
    public int LensFlareMode = 0;
    public int FlarePhysLens = 0;
    public float FlarePhysCoating = 0.5f;
    public float FlarePhysStrength = 1f;
    public float FlarePhysGameplay = 1f;
    public bool FlarePhysCineOnly = false;
    public float FlarePhysFNumber = 2.8f;
    public int FlarePhysBlades = 7;
    public int FlarePhysSources = 0;
    public int FlarePhysMaxLamps = 4;
    public float FlarePhysLampStrength = 1f;
    public bool FlarePhysVeil = false;
    public float FlarePhysVeilStrength = 1f;
    public bool FlarePhysOffscreen = false;
    public float FlarePhysReach = 0.5f;
    public bool FlarePhysClouds = true;
    public float FlarePhysCloudsStrength = 1f;
    public float FlarePhysDirt = 0f;
    public bool FlarePhysMoon = false;
    public float FlarePhysMoonStrength = 1f;
    public bool FlarePhysSunDisc = false;
    public float FlarePhysSunDiscStrength = 1f;
    public float LensStrength = 3f;
    public float LensThreshold = 7.7f;
    public float LensGhosts = 0.67f;
    public float LensHalo = 1.39f;
    public float LensSoftness = 0.33f;
    public float LensColour = 1.22f;
    public float LensFringe = 1.09f;
    public float LensOval = 0.81f;
    public float LensStreak = 0.03f;
    public float LensStreakLength = 0.33f;
    public float LensStreakColour = 0.43f;
    public int LensLook = 2;
    public float LensSun = 6f;
    public float LensOther = 0.03f;
    public float LensFavour = 0.66f;
    public float LensCrowd = 0.95f;
    public bool LensSunOnlyGhosts = false;
    public bool PostBeforeUi = true;
    public bool PostKeepAlpha = true;
    public bool PostMotion = true;
    public bool PostScene = true;
    public bool FxGlowsRest = false;
    public bool FollowSceneSize = true;
    public bool SteadyLights = false;
    public float SteadyLightsStrength = 1.0f;
    public float SteadyLightsFrom = 30.0f;
    public bool LongerHistory = false;
    public float LongerHistoryStrength = 1.0f;
    public bool DepthNoJitter = true;
    public float DepthNoJitterAmount = 1.0f;
    public bool DepthFollowPicture = true;
    public float DepthFollowMargin = 0.10f;
    public bool PostHandOff = true;
    public string LutA = "";
    public string LutB = "";
    public bool GpuMeter = !Plugin.PublicBuild;
    public bool GiDepthOnePass = true;
    public bool GiMovingHistory = false;
    public bool GiFilter2 = false;
    public float GiFilter2Strength = 1f;
    public bool GiPeopleApart = true;
    public bool GiFastClamp = false;
    public float GiFastClampStrength = 1f;
    public bool GiEffectsAfterFog = true;
    public bool GiGlowHistoryFollow = false;
    public bool CpuMeter = !Plugin.PublicBuild;
    public bool Planar = true;
    public int PlanarDebug = 0;
    public bool PlanarWater = true;
    public bool PlanarSmooth = false;
    public bool PlanarMemoryMore = false;
    public bool PlanarMemoryResize = true;
    public bool PlanarLightMore = false;
    public bool PlanarFillGaps = true;
    public bool PlanarWhereView = false;
    public bool PlanarMemory = true;
    public int PlanarMemorySeconds = 5;
    public bool FarMemory = true;
    public bool PlanarFirst = false;
    public bool PlanarFull = false;
    public bool PlanarSky = true;
    public bool PlanarGlows = false;
    public bool WaterSteady = true;
    public bool PlanarSliverLetGo = false;
    public float PlanarSliverSeconds = 3f;
    public float PlanarMinSize = 12f;
    public bool PlanarHoldPlane = true;
    public bool WaterSunSky = true;
    public bool WaterPpr = false;
    public int WaterPprFill = 2;
    public bool WaterSteadySlopes = false;
    public int WaterSlopeBlend = 12;
    public bool PlanarCull = true;
    public bool PlanarCullRect = false;
    public bool PlanarCullTiny = false;
    public bool PlanarRemember = false;
    public bool PlanarRememberCount = false;
    public bool PlanarRememberTint = false;
    public bool PlanarRememberFront = false;
    public bool Wet = true;
    public float WetStrength = 1f;
    public float WetPuddles = 0.4f;
    public float WetPuddleSize = 2.7f;
    public bool WetNotUnderWater = true;
    public float WetDarken = 1f;
    public bool WetGameMask = true;
    public bool WetRings = true;
    public bool WetFollowGame = false;
    public bool OvercastShadows = false;
    public float OvercastShadowSize = 4f;
    public bool OvercastSky = false;
    public float OvercastSun = 0.8f;
    public float OvercastSkyLight = 0.6f;
    public float OvercastBounce = 0.5f;
    public bool PomRefine = false;
    public int PomRefineSteps = 4;
    public bool PomFullSteps = false;
    public bool HexTiling = false;
    public bool HexTilingAuto = false;
    public int HexTilingEase = 50;
    public int HexTilingSharpness = 6;
    public bool OvercastSunHigher = false;
    public float OvercastSunHigherAmount = 1f;
    public float OvercastSunHigherLeast = 0.35f;
    public bool OvercastAo = false;
    public float OvercastAoRadius = 2f;
    public float OvercastAoAmount = 0.25f;
    public bool OvercastShafts = false;
    public float OvercastShaftsFade = 1f;
    public bool OvercastMorningFog = false;
    public float OvercastMorningFogCover = 0.45f;
    public Dictionary<string, float> OvercastLearned = new();
    public bool OvercastByWeather = false;
    public Dictionary<string, float> OvercastCoverOf = new();
    public bool OvercastFollowClouds = false;
    public bool OvercastFogFromList = true;
    public bool OvercastMoon = false;
    public bool WxThunder = true, WxDust = true, WxWind = true, WxGloom = true, WxStatic = true, WxNebula = true;
    public bool WxCalm = false;
    public float WxSky = 1f, WxAir = 1f, WxParts = 1f;
    public bool WxWindClouds = true;
    public float WxWindRace = 20f;
    public bool WxSound = true;
    public float WxSoundLoud = 1f;
    public int WxStaticKind = 1, WxNebulaKind = 0;
    public float WxStaticSun = 1f;
    public bool WxComet = true;
    public bool WxBlizzard = true;
    public float WxCometWay = 0f, WxCometUp = 28f, WxMeteors = 2f;
    public bool SkyAir = true;
    public float SkyAirAmount = 1f, SkyAirHaze = 1f;
    public float CloudsGlow = 1f;
    public float Stars = 1f;
    public Dictionary<string, bool> SkyAirNot = new();
    public bool Mate = false, MateScenes = false, MatePeople = true, MateScenery = true, MateBody = true, MateRing = true, MateRobe = true;
    public int MateWhen = 0, MateKeyOn = 0, MateKeyOnMods = 0, MateKeyWhen = 0, MateKeyWhenMods = 0;
    public bool MateMount = true;
    public float MateR = 1f, MateG = 0.87f, MateB = 0.66f, MateBright = 2f, MateRange = 12f;
    public float MateSize = 0.25f, MateGlow = 1f, MateSide = 1.55f, MateOver = 0.3f, MateWander = 1f;
    public bool WaterOne = false, WaterOneMoves = true, WaterOneRipples = true;
    public float WaterOneFoam = 0.81f, WaterOneFoamAmount = 0.35f, WaterOneShore = 1f, WaterOneCrest = 0.62f, WaterOneClear = 0.69f, WaterOneRich = 0.33f;
    public float WaterOneLight = 1f, WaterOneGlitter = 1.25f, WaterOneFlow = 1f, WaterOneRiverFoam = 0.69f;
    public bool WaterOneRound = true, WaterOneBend = true;
    public bool WaterOneRefract = true;
    public float WaterOnePeople = 1f, WaterOneWaves = 1f, WaterOneLasts = 1f;
    public bool WeatherOneRamp = true;
    public int CharaBudget = 0;
    public bool ShowAllSettings = true;
    public int FirstLook = 0;
    public bool PictureNoticeOwed;
    public int FirstLookStarts;
    public bool PictureRepairHidden;
    public bool LensDirtNudgeOwed;
    public bool TmLocalNudgeOwed;
    public bool Fixes12083;
    public bool Fixes12086;
    public bool TmMeterNudgeOwed;
    public bool OlderOneDraw12085;
    public bool ShineEye12088;
    public bool Look200;
    public bool Look220;
    public bool LightsFollow = true;
    public string LightsLookTaken = "";
    public string LightsNews = "";
    public bool DefaultIsNew;
    public bool Waves200;
    public bool Look12089b;
    public bool Look12089;
    public bool SmokeLitOff12088;
    public bool EffectOrderOwed = true;
    public bool HomeOn;
    public bool HomeAuto = true;
    public string HomeSkip = "";
    public bool MakersNotNow;
    public bool HomeOldLeft;
    public string HomeSaid = "";
    public long HomeSetAt;
    public string DlssRanWith = "";
    public bool WaterCardNoteHidden;
    public Dictionary<string, int> QualityPicked = new();
    public Dictionary<string, double> QualityLook = new();
    public Dictionary<string, int> ActivityQuality = new();
    public string ActivityHome = "";
    public Dictionary<string, string> ActivityPreset = new();
    public bool LogDetails;
    public string PictureStyle = "";
    public string PictureStyleOwn = "";
    public float PictureStyleStrength = 1f;
    public HashSet<string> UiKept = new();
    public bool ShortPagesSeen = false;
    public bool ShowExperimental = false;
    public bool ShowCompareSwitches = false;
    public bool Retired1105 = false;
    public bool CharaMapsOff1207 = false;
    public bool CharaMapsOn12073 = false;
    public int CharaBudgetThick = 0;
    public bool CharaBudgetScenes = false;
    public bool CharaBudgetMirror = false;
    public bool CharaBudgetBySize = false;
    public int CharaBudgetMinSize = 8;
    public bool WeatherLayers = false;
    public List<ulong> WeatherLayersHidden = new();
    public bool HideWind = false;
    public int HideWindWhich = 0;
    public bool Clouds = false;
    public bool CloudsHideGame = true;
    public bool CloudsMirror = true;
    public float CloudsCoverOffset = 0f;
    public Dictionary<string, float> CloudsCoverOf = new();
    public float CloudsHeight = 1500f;
    public float CloudsThickness = 1500f;
    public float CloudsSpeed = 12f;
    public float CloudsWindDeg = 30f;
    public float CloudsDensity = 1f;
    public float CloudsSun = 1f;
    public float CloudsSky = 1f;
    public float CloudsFadeKm = 30f;
    public int CloudsSteps = 64;
    public bool CloudsEvery = false;
    public bool CloudsReadGame = false;
    public bool CloudsTypes = false;
    public float CloudsTowersHeight = 1f;
    public float CloudsRaggedness = 1f;
    public bool CloudsCirrus = false;
    public float CloudsCirrusAmount = 1f;
    public float CloudsCirrusHeight = 9000f;
    public bool CloudsCirrusReal = false;
    public bool CloudsCirrusCompare = false;
    public bool CloudsTowersSky = false;
    public float CloudsTowersSkyAmount = 0.5f;
    public float CloudsTowersSkyHeightKm = 11f;
    public bool CloudsTowersSkyCompare = false;
    public bool CloudsMid = false;
    public float CloudsMidAmount = 1f;
    public float CloudsMidHeight = 4500f;
    public bool CloudsMidCompare = false;
    public bool SunMoonGaps = false;
    public bool SunMoonGapsCompare = false;
    public float SunMoonGapsBright = 1f;
    public bool SunBreaks = false;
    public bool SunBreaksCompare = false;
    public float SunBreaksLight = 1f;
    public float SunBreaksEdge = 0.5f;
    public bool CloudShadowsFollow = false;
    public float CloudShadowsFollowAmount = 1f;
    public bool CloudsLightInside = false;
    public float CloudsLightInsideStrength = 1f;
    public bool CloudsLightDim = false;
    public float CloudsLightDimStrength = 0.5f;
    public bool CloudsShapesNubis = false;
    public float CloudsShapesNubisStrength = 1f;
    public bool CloudsShapesReal = false;
    public bool CloudsWhole = true;
    public bool CloudsOwnShapes = true;
    public int CloudsSkyKind = 0;
    public bool GodRays = false;
    public float GodRaysBright = 3f;
    public float GodRaysDark = 0.6f;
    public bool GodRaysFog = false;
    public float GodRaysFogStrength = 0.35f;
    public bool CloudsBanks = false;
    public float CloudsBanksAmount = 0.6f;
    public bool CloudsBanksEase = false;
    public float CloudsBanksEaseReach = 0.25f;
    public float CloudsTowersFar = 0f;
    public bool CloudsMoon = false;
    public float CloudsMoonStrength = 1f;
    public bool CloudsShadows = false;
    public float CloudsShadowStrength = 1f;
    public bool CloudsShadowsSteady = true;
    public bool HdrOutput = false;
    public bool HdrOwn = false;
    public float HdrPeakNits = 510f;
    public float HdrPaperNits = 203f;
    public bool HdrUiPaper = true;
    public float HdrUiBrightness = 100f;
    public bool HdrDeepBackBuffer = false;
    public bool DlssControls = false;
    public bool DlssHook = false;
    public int DlssPreset = 0;
    public int DlssSize = 0;
    public bool DlssSizeCustom = false;
    public bool DlssSizeLive = false;
    public bool DlssJitterMatch = false;
    public bool DlssOnLight = false;
    public bool LightAfter = true;
    public bool FsrOn = false;
    public float FsrSharpness = 0.2f;
    public int FsrKind = 1;
    public bool FsrFell = false;
    public bool HdrFinerDark = true;
    public bool OvercastRoofs = false;
    public float OvercastRoofsStrength = 1f;
    public bool OvercastRoofsSoft = true;
    public bool MapZoneInReplays = true;
    public bool SkyInCopies = true;
    public bool OvercastHazeRoofs = false;
    public float OvercastHazeRoofsStrength = 1f;
    public bool OvercastReflections = false;
    public float OvercastReflRough = 0.1f;
    public bool OvercastPool = false;
    public float OvercastPoolStrength = 1f;
    public float OvercastPoolSoftness = 0f;
    public bool WetFirstDrops = false;
    public bool Ripples = true;
    public float RipplesStrength = 1f;
    public bool RipplesRain = true;
    public bool RipplesWakes = false;
    public bool RipplesBow = false;
    public float RipplesBowStrength = 1.0f;
    public bool RipplesFar = false;
    public float RipplesFarStrength = 1.0f;
    public bool SpecAa = true;
    public float SpecAaStrength = 1f;
    public float SpecAaMax = 0.18f;
    public bool SpecAaCharacters = true;
    public bool Snow = false;
    public float SnowStrength = 0.49f;
    public float SnowWhite = 0.8f;
    public bool SnowRoofs = true;
    public bool SnowRoofKnown = true;
    public bool SnowNotUnderWater = true;
    public bool SnowRoofSteady = true;
    public bool SnowRoofClose = true;
    public bool SnowOnWhite = false;
    public bool Sparkle = false;
    public float SparkleStrength = 1f;
    public float SparkleDensity = 0.5f;
    public float SparkleSize = 1f;
    public bool Footprints = true;
    public float FootprintDepth = 1f;
    public float FootprintMinutes = 5f;
    public bool FootprintsSettled = true;
    public bool SparkleOnSnow = true;
    public bool SparkleOnPicked = true;
    public bool SparkleTag = false;
    public bool StepRipples = false;
    public bool StepSplash = false;
    public float StepSplashVolume = 0.8f;
    public float WaterRipple = 0.5f;
    public float WaterSharp = 200f;
    public float WaterHaze = 1f;
    public bool WaterSky = true;
    public float WaterSkyBrightness = 0.9f;
    public bool WaterSkyMemory = true;
    public bool WaterSourceView = false;
    public bool WaterOwn = true;
    public bool WaterOwnRipples = true;
    public float WaterOwnRippleStrength = 1f;
    public bool WaterOwnGlint = true;
    public float WaterOwnGlintStrength = 0.92f;
    public float WaterOwnSunDeg = 0.43f;
    public bool WaterOwnRefract = true;
    public float WaterOwnDepthMax = 51f;
    public bool WaterOwnAbsorb = true;
    public float WaterOwnClarity = 1f;
    public bool WaterOwnCaustics = false;
    public float WaterOwnCausticsStrength = 1f;
    public float WaterOwnCausticsDepth = 1f;
    public bool WaterOwnDiveCaustics = false;
    public float WaterOwnDiveStrength = 1f;
    public bool WaterCineShafts = false;
    public bool UnderwaterNoWarp = false;
    public bool UnderwaterColour = false;
    public float UnderwaterColourStrength = 1f;
    public bool UnderwaterColourCompare = false;
    public float WaterCineShaftStrength = 4f;
    public float WaterCineShaftWidth = 4f;
    public float WaterCineShaftReach = 80f;
    public float WaterCineShaftSteps = 32f;
    public bool WaterCineSparkle = false;
    public float WaterCineSparkleStrength = 3f;
    public float WaterCineSparkleSize = 1f;
    public bool WaterCineDetail = false;
    public float WaterCineDetailStrength = 1f;
    public bool WaterCineColour = false;
    public float WaterCineRichness = 0.6f;
    public float WaterCineClarity = 0.5f;
    public bool WaterCineCrisp = false;
    public float WaterCineCrispPower = 2f;
    public float WaterCineFringe = 1f;
    public bool WaterWaves = false;
    public float WaterWavesHeight = 1f;
    public float WaterWavesChop = 0.5f;
    public Dictionary<string, float> WaterWavesOf = new();
    public float WaterGameWaves = 1f;
    public bool WaterFineWaves = false;
    public float WaterFineStrength = 1f;
    public bool WaterTess = false;
    public float WaterTessDensity = 4f;
    public bool WaterOcean = false;
    public bool WaterRiverOcean = true;
    public float WaterRiverSize = 0.5f;
    public bool WaterFoam = false;
    public float WaterFoamStrength = 1f;
    public float WaterFoamAmount = 0.5f;
    public bool WaterCrestLight = false;
    public float WaterCrestStrength = 1f;
    public bool WaterCrestSun = false;
    public bool WaterFlow = false;
    public float WaterFlowStrength = 1f;
    public bool WaterFlowCompare = false;
    public bool WaterParallax = false;
    public float WaterParallaxStrength = 1f;
    public bool WaterParallaxCompare = false;
    public bool WaterFlowView = false;
    public bool WaterParallaxView = false;
    public bool WaterFlowFoam = false;
    public float WaterFlowFoamStrength = 1f;
    public bool WaterTessAll = false;
    public bool WaterGameWavesWind = false;
    public bool WaterNoTiles = true;
    public bool WaterGameHeaveShare = false;
    public bool WaterOwnCompare = false;
    public float FakeSpecular = 0f;
    public bool LampShadows = true;
    public int LampShadowCount = 15;
    public int LampShadowKind = 0;
    public float LampShadowMaxRange = 60f;
    public float LampShadowClearance = 1f;
    public int LampShadowRev = 2;
    public bool SoftLampShadows = true;
    public float LampSize = 0.075f;
    public float LampSharpest = 3.75f;
    public int LampSharperMaps = 0;
    public bool LampGameMaps = true;
    public float LampGameMapScale = 6f;
    public bool LampLiftGposeCap = true;
    public float LampGameMapBudget = 512f;
    public bool ShadowMaps = true;
    public int ShadowMapSun = 16384;
    public int ShadowMapLamps = 8192;
    public int ShadowMapScenery = 8192;
    public bool ShadowMapFit = true;
    public bool ShadowMapGposeLamps = true;
    public int ShadowCascades = 1;
    public bool SunMapsInTurns = true;
    public bool SunMapsReach = true;
    public bool FrameAhead = true;
    public bool FrameAheadPass = true;
    public bool FrameAheadLit = true;
    public bool PassesBeside = true;
    public bool CopiesRead = true;
    public bool JointsKeepMemory = true;
    public bool JointsTogether = true;
    public bool HelpersFaster = true;
    public bool DrawListFaster = true;
    public bool LastFlushOut = true, LowModeFaster = true;
    public bool OneAhead = true;
    public bool LateBegin = true;
    public bool DotnetCalm = true;
    public bool PeopleSimpler = false;
    public float PeopleSimplerFrom = 8f;
    public bool IdleResourcesOff = true;
    public bool FramesEven = false;
    public float ShadowCascadeReach = 1f;
    public bool LampBake = true;
    public float LampBakeReach = 80f;
    public bool LampBakeBetween = true;
    public bool LampBakeNoLamp = true;
    public bool LampBakeCutOuts = true;
    public bool LampBakeTerrain = false;
    public bool LampBakeSoft = true;
    public int LampBakeFace = 256;
    public float LampBakeBias = 1.5f;
    public bool LampBakeCloser = false;
    public float LampBakeCloserStrength = 1f;
    public bool LampBakeShow = false;
    public bool LampBakeCompare = false;
    public bool LampBakeView = false;
    public bool GiLamps = true;
    public float GiLampsStrength = 64f;
    public bool GiLampsSkipLit = true;
    public bool GiLampsNight = true;
    public bool GiLampsScreenGlow = true;
    public int GiLampsTaps = 4;
    public float GiLampsReach = 60f;
    public int GiLampsFace = 256;
    public bool GiLampsFade = true;
    public bool GiLampsFollow = true;
    public float GiLampsWindows = 1f;
    public bool GiLampsFront = true;
    public float GiLampsPeakCap = 0f;
    public float GiLampsEmbers = 1f;
    public bool GiLampsWindowHue = false;
    public bool NightKeepByGlow = false;
    public float ByGlowDist = 6f;
    public Dictionary<string, float> GlowLampStrength = new();
    public bool GiLampsCompare = false;
    public bool GiLampsView = false;
    public bool GiLampsHalf = false;
    public bool GiLampsHalfCompare = false;
    public bool GiLampsBounce = false;
    public bool GiLampsBounceSqrt = false;
    public float GiLampsBounceStrength = 1f;
    public int GiLampsBounceProbes = 2048;
    public int GiLampsBounceRays = 128;
    public float GiLampsBounceSpacing = 1f;
    public float GiLampsBounceHysteresis = 0.9f;
    public float GiLampsBounceMore = 0.9f;
    public bool GiLampsBounceCompare = false;
    public bool GiLampsBounceView = false;
    public bool GiLampsBounceNear = false;
    public bool GiLampsChara = true;
    public float GiLampsCharaThickness = 0.6f;
    public float GiLampsCharaReach = 16f;
    public bool GiLampsCharaSoft = false;
    public bool GiLampsCharaEven = false;
    public bool GiLampsCharaMaps = true;
    public int GiLampsCharaMapLamps = 2;
    public int GiLampsCharaMapSize = 1024;
    public bool GiLampsCharaMapOwnSize = false;
    public float GiLampsCharaMapOwnSizeShare = 1f;
    public float GiLampsCharaMapOwnSizeMost = 0.3f;
    public bool GiLampsCharaMapCompare = false;
    public bool GiLampsHighlights = true;
    public float GiLampsHighlightStrength = 0.51f;
    public bool GiLampsCrisp = false;
    public bool GiLampsSemi = true;
    public bool GiLampsSemiNow = false;
    public bool GiLampsImportance = false;
    public int GiLampsImportanceK = 3;
    public float GiLampsImportanceFade = 0.5f;
    public bool GiEffectsHalfRate = false;
    public bool LightEditsOn = true;
    public bool LightsTrulyOff = true;
    public Dictionary<string, int> LampBakeOverride = new();
    public int LampSoftNearest = 0;
    public int LampMapNearest = 0;
    public bool LampMapByShare = false;
    public bool LampContact = true;
    public bool LampMaskOnce = true;
    public bool LampWallLight = false;
    public float LampContactLength = 0.02f;
    public float LampContactStrength = 1f;
    public float LampContactThickness = 0.03f;
    public bool LampContactByDistance = false;
    public float LampContactShare = 0.5f;
    public float LampContactMaxDistance = 100f;
    public bool LampFixtureAuto = true;
    public bool LampFixtureClear = true;
    public bool LampCharaOwn = true;
    public float LampCharaCaster = 0.3f;
    public bool CapsuleShadows = false;
    public float CapsuleStrength = 0.73f;
    public float CapsuleOnCharacters = 0.5f;
    public float CapsuleReach = 2.08f;
    public float CapsuleSize = 1.09f;
    public bool CapsuleShow = false;
    public bool CapsuleOnly = false;
    public bool BetterNoise = true;
    public bool BetterNoiseCompare = false;
    public bool BetterNoiseByHand = false;
    public int BetterNoisePasses = 0x17;
    public int LampQuality = 0;
    public bool SoftLampCompare = false;
    public bool SoftLampDebug = false;
    public bool StepSmoothing = true;
    public bool StepOthers = true;
    public float StepSettle = 0.15f;
    public float StepLargest = 0.7f;
    public bool FootIk = true;
    public bool FootIkOthers = true;
    public bool FootIkShow = false;
    public float FootIkSkirt = 1f;
    public bool FootIkWalk = true;
    public bool FootIkScreen = true;
    public bool FootIkRoll = false;
    public float FootIkRollStrength = 1f;
    public bool FootIkSoftKnee = false;
    public bool FootIkEmotes = false;
    public bool FootIkWorld = false;
    public bool FootIkCut = false;
    public LocomotionSettings Locomotion { get; set; } = new();
    public float FootIkCutMax = 0.06f;
    public int FootIkCutChars = 6;
    public bool FootIkCutResetAtCuts = false;
    public bool SelfTestUnverified = true;
    public bool PatchWatch = true;
    public int FxKeyScopes = 0, FxKeyScopesMods = 0;
    public int FxKeyGrain = 0, FxKeyGrainMods = 0;
    public int FxKeyLutBefore = 0, FxKeyLutBeforeMods = 0;
    public int GameOwnKey = 0, GameOwnKeyMods = 0;
    public bool GameOwnHold = false;
    public float FxGrainOn = 0.3f;
    public Dictionary<string, AreaLightSetting> AreaLights = new();
    public bool IndoorOutWeather = true;
    public bool IndoorOutGround = true;
    public bool IndoorOutDust = true;
    public bool IndoorOutMotes = false;
    public bool IndoorOutShafts = false;
    public float IndoorRoomHaze = 6f;
    public bool IndoorHousing = false;
    public bool IndoorHalls = true;
    public Dictionary<uint, int> OutdoorAirZones = new();
    public Dictionary<string, OwnLightSetting> OwnLights = new();
    public Dictionary<string, float> LightStrength = new();

    public string PresetLoaded = "";
    public string PresetLoadedHash = "";
    public bool PresetLoadedShipped;
    public bool PresetLoadedQuality;

    /// <summary>(plugin 1.27.2) One-time changes to a saved settings file, by Version; true when something changed (the caller saves).</summary>
    internal bool UpdateSaved()
    {
        if (Version >= 7) return false;
        if (Version < 2) CutSwingsNotCuts = true;
        if (Version < 3) FollowSceneSize = true;
        if (Version < 4 && Plugin.PublicBuild) ShowAllSettings = true;
        if (Version < 5 && Plugin.PublicBuild) PictureNoticeOwed = true;
        if (Version < 6) LensDirtNudgeOwed = true;
        EffectOrderOwed = true;
        Version = 7;
        return true;
    }
}

public sealed class AreaLightSetting
{
    public float Sun = 1f;
    public float Moon = 1f;
    public float Ambient = 1f;
    public float FakeSpec = 1f;
}

public sealed partial class Plugin : IDalamudPlugin
{
    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ICommandManager Commands { get; private set; } = null!;
    [PluginService] internal static IFramework Framework { get; private set; } = null!;
    [PluginService] internal static IClientState Client { get; private set; } = null!;
    [PluginService] internal static ICondition Conditions { get; private set; } = null!;
    [PluginService] internal static IGameInteropProvider Interop { get; private set; } = null!;
    [PluginService] internal static ISigScanner Scanner { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;
    [PluginService] internal static IGameGui GameGui { get; private set; } = null!;
    [PluginService] internal static IObjectTable Objects { get; private set; } = null!;
    [PluginService] internal static IKeyState Keys { get; private set; } = null!;
    [PluginService] internal static INotificationManager Notices { get; private set; } = null!;
    [PluginService] internal static ITextureProvider Textures { get; private set; } = null!;
    [PluginService] internal static IDataManager Data { get; private set; } = null!;

    private const string Command = "/lightwarden";
    private const string CommandShort = "/lw";
    private bool commandShortAdded;
    private const uint ModeNone = 0, ModeCutscene = 1, ModeGpose = 2;
    private const float LampMapBudgetMin = 64f, LampMapBudgetMax = 5400f;

    private readonly Configuration config;
    internal readonly LutBridge luts = new();
    internal readonly AtmosBridge atmos = new();
    internal readonly CameraRig cameraRig = new();
    private bool cameraBroken;
    internal readonly LensStack lensStack;
    private bool stackBroken;
    internal bool stackTake, stackRelease;
    internal readonly GameSelfTest selfTest;
    internal bool Gm(GameFeature f) => selfTest.Ok(f);
    private uint PlanarSteadyBit => 0u;
    private readonly DofReader reader;
    private readonly NativeHider hider;
    private readonly SpeakerFinder speaker;
    internal readonly StepSmoother steps = new();
    internal readonly FootIk feet = new();
    internal readonly WorldGround worldGround = new();
    private readonly List<(Vector3 At, float Hit)> feetOverlay = new();
    private readonly List<Vector3> feetScreenOverlay = new();
    private readonly FocusScene focusScene = new();
    private readonly FocusDirector director = new();
    internal readonly Shelter shelter = new();
    private bool shelterBroken;
    private float snowSeen, snowSeenAge;
    private uint snowSeenZone = uint.MaxValue;
    private readonly long[] shelterUntil = new long[6];
    internal readonly MistTerrain mistTerrain = new();
    internal readonly MistFloors mistFloors = new();
    internal Vector3? mistFeet;
    private bool mistTerrainBroken;
    private readonly DepthBridge depthBridge = new();
    private readonly DepthMap depthMap = new();
    private bool depthHave, depthBroken;
    private double depthAt;
    private bool depthWantedNow;
    private readonly System.Diagnostics.Stopwatch afClock = System.Diagnostics.Stopwatch.StartNew();
    private bool afBroken;
    private uint afLastCut;
    private Vector2 afUv = new(0.5f, 0.5f);
    private readonly SunReader sun = new();
    private volatile bool sunReadoutShown;
    private readonly SunAngle sunAngle = new();
    private string areaKey = "", areaSet = "";
    private uint skyEpoch, skyEpochTerritory = uint.MaxValue;
    private float skyEpochTime = -1f;
    private bool skyEpochAway;
    private double travelMetres;
    private Vector3 travelLast;
    private bool travelHave;
    private uint areaKeyTerritory = uint.MaxValue;
    private string? areaKeySet;
    private bool areaBroken;
    private bool speakerBroken, sunAngleBroken;
    private float areaSunNow = 1f, areaMoonNow = 1f, areaAmbientNow = 1f, areaFakeNow = 1f;
    private long areaLastTick;
    private volatile bool testSunMoonOff, testFillOff, testWorldAmbientOff, testGiOff, testReflOff, testFakeSpecOff;
    private volatile bool testGlowStrengthsOff;
    private volatile bool testCharaShadowOld;
    public const uint CharaSoftAddonMinor = 135;
    public const uint LampMapAddonMinor = 148;
    public const uint LampMapOwnAddonMinor = 284;
    public const uint LampsHalfAddonMinor = 208;
    public const uint GearOneDrawAddonMinor = 207;
    public const uint FogFineHalfAddonMinor = 206;
    public const uint RealHalfAddonMinor = 205;
    public const uint Step7cAddonMinor = 146;
    private volatile bool testThicknessOld;
    public const uint Step7bAddonMinor = 136;
    public const uint PomAddonMinor = 138;
    public const uint GlareAddonMinor = 147;
    public const uint SteadyAddonMinor = 148;
    public const uint HexAddonMinor = 143;
    /// <summary>The word for the add-on (the performance region's 3484).</summary>
    internal static int PickAetherytes(List<(Vector3 Pos, float Radius)> found, Vector3 from, Vector4[] dst)
    {
        var kept = new List<(Vector3 Pos, float Radius)>();
        foreach (var f in found)
        {
            if (!float.IsFinite(f.Pos.X) || !float.IsFinite(f.Pos.Y) || !float.IsFinite(f.Pos.Z) || !float.IsFinite(f.Radius)) continue;
            var dup = false;
            for (var k = 0; k < kept.Count && !dup; ++k)
            {
                var dx = kept[k].Pos.X - f.Pos.X; var dz = kept[k].Pos.Z - f.Pos.Z;
                if (dx * dx + dz * dz <= 4f) { dup = true; if (f.Radius > kept[k].Radius) kept[k] = (kept[k].Pos, f.Radius); }
            }
            if (!dup) kept.Add(f);
        }
        kept.Sort((a, b) => Vector3.DistanceSquared(a.Pos, from).CompareTo(Vector3.DistanceSquared(b.Pos, from)));
        var n = Math.Min(kept.Count, Math.Min(dst.Length, 7));
        for (var k = 0; k < n; ++k) dst[k] = new Vector4(kept[k].Pos, Math.Clamp(kept[k].Radius, 1f, 64f));
        return n;
    }

    private readonly Vector4[] aetherytes = new Vector4[7];
    private readonly List<(Vector3 Pos, float Radius)> aetherytesFound = new();
    internal int AetherytesNow;

    internal const float AetheryteHeight = 40f;
    internal const uint AeGeneralAddonMinor = 148;

    /// <summary>Whether an aetheryte's cylinder (radius r, height h above its foot) can be on screen.</summary>
    internal static bool AetheryteInView(Vector3 pos, float r, float h, Vector3 cam, Vector3 look, float fovY, float aspect)
    {
        if (!(fovY > 0.01f && fovY < 3.1f) || !(aspect > 0.1f && aspect < 10f)) return true;
        var dir = look - cam;
        if (dir.LengthSquared() < 1e-8f) return true;
        dir = Vector3.Normalize(dir);
        var centre = pos + new Vector3(0f, (h - 2f) * 0.5f, 0f);
        var rad = MathF.Sqrt(r * r + 0.25f * (h + 2f) * (h + 2f));
        var to = centre - cam;
        var dist = to.Length();
        if (dist <= rad) return true;
        var ty = MathF.Tan(fovY * 0.5f);
        var half = MathF.Atan(ty * MathF.Sqrt(1f + aspect * aspect));
        var ang = MathF.Acos(Math.Clamp(Vector3.Dot(to / dist, dir), -1f, 1f));
        return ang <= half + MathF.Asin(Math.Clamp(rad / dist, 0f, 1f)) + 0.05f;
    }

    private int FindAetherytes(Vector3? camera, Vector3? look = null, float fovY = 0f, float aspect = 0f)
    {
        aetherytesFound.Clear();
        try
        {
            var from = camera ?? Objects[0]?.Position;
            if (from == null) { AetherytesNow = 0; return 0; }
            var shardsOnly = config.AetheryteShardsOnly;
            foreach (var o in Objects)
            {
                if (o == null || o.ObjectKind != Dalamud.Game.ClientState.Objects.Enums.ObjectKind.Aetheryte) continue;
                if (Vector3.DistanceSquared(o.Position, from.Value) > 200f * 200f) continue;
                if (shardsOnly && !IsShard(o.BaseId)) continue;
                aetherytesFound.Add((o.Position, Math.Max(o.HitboxRadius, 1f) + 3f));
            }
            if (!shardsOnly)
                foreach (var r in lampBake.GlowRows)
                    if (r.Path.Contains("/world/aet/", StringComparison.OrdinalIgnoreCase) && Vector3.DistanceSquared(r.Pos, from.Value) <= 200f * 200f)
                        aetherytesFound.Add((r.Pos, 4f));
            if (camera != null && look != null && AddonMinorNow >= AeGeneralAddonMinor)
                aetherytesFound.RemoveAll(f => !AetheryteInView(f.Pos, Math.Clamp(f.Radius, 1f, 64f), AetheryteHeight, camera.Value, look.Value, fovY, aspect));
            AetherytesNow = PickAetherytes(aetherytesFound, from.Value, aetherytes);
        }
        catch { AetherytesNow = 0; }
        return AetherytesNow;
    }

    private readonly Dictionary<uint, bool> shardOf = new();
    private bool IsShard(uint baseId)
    {
        if (shardOf.TryGetValue(baseId, out var s)) return s;
        s = false;
        try
        {
            var sheet = Data.GetExcelSheet<Lumina.Excel.Sheets.Aetheryte>();
            if (sheet != null && sheet.TryGetRow(baseId, out var row)) s = !row.IsAetheryte;
        }
        catch { s = false; }
        shardOf[baseId] = s;
        return s;
    }

    internal bool AeOwnKnown() => atmos.TryReadGiLamps(out var aeo) && (aeo.AeStatus & 0x4000u) != 0;

    internal static string AetheryteGlowStatusText(uint addonMinor, uint status, int near)
    {
        if (addonMinor < GlareAddonMinor) return $"Needs the ReShade add-on 1.47 (this one is 1.{addonMinor % 100:00}): the glow is the game's.";
        if ((status & 1u) == 0) return "Waiting for the add-on to take it up.";
        if ((status & 1024u) != 0 && (status & 256u) != 0)
        {
            if ((status & 8u) != 0) return "The add-on couldn't build its pass, so the glow is the game's (ReShade.log says why; " + ReportThis + ").";
            if (near == 0) return "No aetheryte within 200 m in view.";
            if ((status & 2u) == 0) return $"{near} aetheryte(s) in view; at 1 the glow is the game's own (nothing drawn).";
            var own = status >> 24;
            var left = (status & 8192u) != 0 ? " Some of its draws were left as the game drew them (a blend that can't be scaled)." : "";
            if ((status & 16u) == 0) return $"{near} aetheryte(s) in view; the game's effect pass wasn't found last frame (indoors, a loading screen?).";
            if (own > 0) return $"Active: {near} aetheryte(s) in view; {own} of the effect draws placed at them dimmed last frame, every other effect "
                + "as the game draws it." + left;
            if ((status & 2048u) == 0 && (status & 4096u) != 0)
                return $"{near} aetheryte(s) in view; the effects' places aren't known yet (read from the game's next writes, a frame or two; if "
                    + "this stays, " + ReportThis + ")." + left;
            return $"{near} aetheryte(s) in view; none of last frame's effect draws was placed at one: its glow may be drawn another way here "
                + "(untick"
                + " \"Only the aetheryte's own glow\" to dim it the 1.48 way meanwhile)." + left;
        }
        if (addonMinor >= AeGeneralAddonMinor && (status & 256u) != 0)
        {
            if ((status & 8u) != 0) return "The add-on couldn't build its pass, so the glow is the game's (ReShade.log says why; " + ReportThis + ").";
            if (near == 0) return "No aetheryte within 200 m in view.";
            if ((status & 2u) == 0) return $"{near} aetheryte(s) in view; at 1 the glow is the game's own (nothing copied or drawn).";
            if ((status & 32u) != 0) return $"Active: {near} aetheryte(s) in view; what the effect pass added round them dimmed last frame"
                + $"{((status & 512u) != 0 ? " (the camera taken from the fog pass: the game drew no sky this frame, as in Fog weather)" : "")}.";
            if ((status & 16u) != 0) return $"{near} aetheryte(s) in view; the picture before the effects was kept, but not blended back (an unexpected depth or size: " + ReportThis + ").";
            if ((status & 128u) != 0) return $"{near} aetheryte(s) in view; the scene wasn't the one expected, so nothing was dimmed (" + ReportThis + ").";
            return $"{near} aetheryte(s) in view; the game's effect pass wasn't found last frame (indoors, a loading screen?).";
        }
        if ((status & 8u) != 0) return "The add-on couldn't build its shader, so the glow is the game's (ReShade.log says why; " + ReportThis + ").";
        if (near == 0) return "No aetheryte within 200 m.";
        var draws = (status >> 8) & 0xFFFFu;
        if (draws > 0) return $"Active: {near} aetheryte(s) near, {draws} draw(s) of their glow dimmed last frame.";
        return (status & 16u) == 0 ? $"{near} aetheryte(s) near; the game hasn't made that glow's shader yet (none drawn since the game started)."
            : $"{near} aetheryte(s) near; none of their glow drawn last frame (out of view, or this kind draws it another way: " + ReportThis + ").";
    }
    private static string AetheryteGlowStatusText(Plugin p)
        => AetheryteGlowStatusText(p.AddonMinorNow, (p.atmos.TryReadGiLamps(out var aeg) ? aeg.AeStatus : 0u), p.AetherytesNow);
    /// <summary>(package 149) The house's shade on characters applies now.</summary>
    private bool HouseShadeOn => LwOn && config.LightingTweaks && config.HouseShade && HouseShadeK > 0f && (InHouse || InInnRoom);
    private float HouseShadeK => (float.IsFinite(config.HouseShadeStrength) ? Math.Clamp(config.HouseShadeStrength, 0f, 1f) : 1f) * (InInnRoom ? 0.9f : 1f);
    private bool InInnRoom => state != "Not logged in" && zoneMapInfo.TryGetValue(ZoneNow, out var zi) && zi.Use == 2;
    private bool InHouse => state != "Not logged in" && zoneMapInfo.TryGetValue(ZoneNow, out var zi) && zi.Use == 14;
    internal const uint HouseShadeAddon = PublicBuild ? 30809u : 30869u;

    /// <summary>(package 149) "In houses, characters take the room's shade" (the add-on's room_shade.hpp; both builds).</summary>
    private static bool DrawHouseShade(Plugin p, Configuration c)
    {
        var changed = Ui.Checkbox("In houses and inn rooms, characters take the room's shade##houseshade", ref c.HouseShade);
        if (ImGui.IsItemHovered()) Ui.Tip("In a house or an inn room the game gives people its full fill light but shades the walls and floor, so people look "
            + "lit by a flash. On: they take the shade of the room round them (1.00: all of it), and the night Camera light at any hour.\n"
            + "Cost: very low, and only there.");
        if (!c.HouseShade) return changed;
        ImGui.Indent();
        ImGui.SetNextItemWidth(220);
        changed |= Ui.SliderFloat("Strength##houseshade", ref c.HouseShadeStrength, 0f, 1f, "%.2f");
        Ui.TextDisabled(HouseShadeText(p));
        ImGui.Unindent();
        return changed;
    }

    private static string HouseShadeText(Plugin p)
    {
        if (p.AddonMinorNow < HouseShadeAddon) return p.NeedsAddon;
        if (!p.InHouse && !p.InInnRoom) return "Not in a house or an inn room.";
        if (!p.HouseShadeOn || !p.atmos.TryReadPerfGpu(out var status)) return "Off here.";
        var st = status >> 8;
        if ((st & 0x1000u) != 0) return "The room's shade couldn't be measured (ReShade.log says why); the night Camera light still applies.";
        if ((st & 0x800u) == 0) return "Indoors: the room's shade isn't measured yet.";
        var shade = ((st >> 1) & 0x3FFu) / 1000f;
        return $"Indoors: the room round you gets {shade * 100f:0} % of the fill light"
            + ((st & 1u) != 0 ? $", characters {(1f + (shade - 1f) * p.HouseShadeK) * 100f:0} %." : ". No characters drawn with it last frame.");
    }

    /// <summary>(Dec 15) "Skin follows the fill", under Character fill (the add-on's ambient.hpp; (1.208.4) both builds).</summary>
    private static bool DrawSkinFill(Configuration c)
    {
        var changed = Ui.Checkbox("Skin follows the fill##skinfill", ref c.SkinFollowsFill);
        if (ImGui.IsItemHovered()) Ui.Tip("The game keeps part of skin's fill light however low Character fill goes, so at low fills skin "
            + "stands out bright against gear and hair, most in shade. On: skin follows the fill like everything else. At 1.00 it looks "
            + "the same either way.\nCost: low (the same per-draw copies World ambient uses; with World ambient at 1 they run for this).");
        return changed;
    }
    /// <summary>(Dec 15) The streaks' cap's word (camera 632; the add-on's fx_ceiling.hpp).</summary>
    internal static uint FxCeilWord(Configuration c, bool lwOn)
    {
        if (!lwOn || !c.FxCeil) return 0u;
        var tenths = (uint)Math.Clamp((int)MathF.Round((float.IsFinite(c.FxCeilStops) ? c.FxCeilStops : 8f) * 10f), 40, 140);
        return 1u | (tenths << 8);
    }
    /// <summary>(Dec 15) The streaks' cap in words.</summary>
    internal static string FxCeilText(Plugin p)
    {
        if (!p.atmos.TryReadCamera(out var rd)) return "the add-on isn't answering yet";
        var draws = (rd.Status >> 24) & 0xFFu;
        return ((rd.Status >> 16) & 0xFFu) switch
        {
            1u => $"on, {draws} draw(s) of those effects capped last frame",
            2u => "waiting for Lightwarden's tonemap (Lightwarden_Tonemap.fx on: its exposure meter sets the cap)",
            3u => "its shader couldn't be made (ReShade.log says why)",
            _ => "off in the add-on (it may be older than this option)",
        };
    }

    internal static uint PomFlagsOf(bool enabled, bool refine, int steps, bool full, uint addonMinor)
    {
        if (!enabled || addonMinor < PomAddonMinor || (!refine && !full)) return 0u;
        return 1u | (full ? 2u : 0u) | (refine ? (uint)Math.Clamp(steps, 1, 8) << 8 : 0u);
    }
    /// <summary>Hex tiling's part of the same word.</summary>
    internal static uint HexFlagsOf(bool enabled, bool hex, int sharpness, int ease, bool automatic, uint addonMinor)
        => !enabled || !hex || addonMinor < HexAddonMinor ? 0u
           : 4u | (automatic ? 0u : 8u) | ((uint)Math.Clamp(sharpness, 1, 10) << 12) | ((uint)(Math.Clamp(ease, 0, 100) + 1) << 16);
    public static float ContactShareOf(bool contact, bool byDistance, float percent)
        => contact && byDistance && float.IsFinite(percent) ? Math.Clamp(percent, 0.1f, 5f) * 0.01f : 0f;
    private volatile int sceneView;

    internal static readonly Configuration Defaults = new();

    private static readonly (string Name, Func<Configuration, bool> On, Action<Configuration> Off)[] SavedTests =
    {
        ("sun shadows Compare", c => c.SoftShadows && c.SoftShadowCompare, c => c.SoftShadowCompare = false),
        ("lamp shadows Compare", c => (c.SoftLampShadows || c.LampShadows) && c.SoftLampCompare, c => c.SoftLampCompare = false),
        ("lamp shadows only (grey)", c => (c.SoftLampShadows || c.LampShadows) && c.SoftLampDebug, c => c.SoftLampDebug = false),
        ("baked lamp shadows Compare", c => c.LampBake && c.LampBakeCompare, c => c.LampBakeCompare = false),
        ("baked lamp shadows only (grey)", c => c.LampBake && c.LampBakeView, c => c.LampBakeView = false),
        ("the lights' kinds shown", c => c.LampBake && c.LampBakeShow, c => c.LampBakeShow = false),
        ("the lamps' own light Compare", c => c.GiLamps && c.GiLampsCompare, c => c.GiLampsCompare = false),
        ("the lamps' own light alone", c => c.GiLamps && c.GiLampsView, c => c.GiLampsView = false),
        ("the lamps' bounce Compare", c => c.GiLamps && c.GiLampsBounce && c.GiLampsBounceCompare, c => c.GiLampsBounceCompare = false),
        ("the lamps' bounce alone", c => c.GiLamps && c.GiLampsBounce && c.GiLampsBounceView, c => c.GiLampsBounceView = false),
        ("the capsules shown", c => c.CapsuleShadows && c.CapsuleShow, c => c.CapsuleShow = false),
        ("the rays under your feet shown", c => c.FootIk && c.FootIkShow, c => c.FootIkShow = false),
        ("AO is only the capsules", c => c.CapsuleShadows && c.CapsuleOnly, c => c.CapsuleOnly = false),
        ("GI: bounce light only", c => c.Gi && c.GiDebug, c => c.GiDebug = false),
        ("GI: light from glows and effects only", c => c.Gi && c.GiDebugGlow, c => c.GiDebugGlow = false),
        ("the GI's fill light Compare", c => c.Gi && c.GiFill && c.GiFillCompare, c => c.GiFillCompare = false),
        ("how much sky the GI sees (grey)", c => c.Gi && c.GiFill && c.GiFillView, c => c.GiFillView = false),
        ("this frame's bounce Compare", c => c.Gi && c.GiThisFrame && c.GiThisFrameCompare, c => c.GiThisFrameCompare = false),
        ("the GI's world cache Compare", c => c.Gi && c.WorldGi && c.WorldGiCompare, c => c.WorldGiCompare = false),
        ("the GI's world cache view", c => c.Gi && c.WorldGi && c.WorldGiView != 0, c => c.WorldGiView = 0),
        ("reflections only", c => c.Refl && c.ReflDebug, c => c.ReflDebug = false),
        ("better noise Compare", c => c.BetterNoise && c.BetterNoiseCompare, c => c.BetterNoiseCompare = false),
        ("better noise's passes chosen by hand", c => c.BetterNoise && c.BetterNoiseByHand, c => c.BetterNoiseByHand = false),
        ("skin Compare", c => c.Skin && c.SkinCompare, c => c.SkinCompare = false),
        ("skin and hair show only the light coming through", c => (c.SkinTransmission || c.HairTransmission) && c.SkinTransmissionTest, c => c.SkinTransmissionTest = false),
        ("hair in the sun Compare", c => (c.HairSoftLight || c.HairSoftShadows || c.HairDepthColour) && c.HairSunCompare, c => c.HairSunCompare = false),
        ("hair's sunlight only", c => c.HairSoftLight && c.HairSunTest, c => c.HairSunTest = false),
        ("hair's see-through shadows Compare", c => c.HairOpacity && c.HairOpacityCompare, c => c.HairOpacityCompare = false),
        ("the flare alone", c => c.LensFlare && !c.LensInReshade && c.LensTest, c => c.LensTest = false),
        ("planar reflections debug view", c => c.Planar && c.ReflWater && c.PlanarDebug > 0, c => c.PlanarDebug = 0),
        ("water reflections coloured by their source", c => c.ReflWater && c.WaterSourceView, c => c.WaterSourceView = false),
        ("where the mirror's picture comes from", c => c.ReflWater && c.Planar && c.PlanarWater && c.PlanarWhereView, c => c.PlanarWhereView = false),
        ("the rivers' flow as colour", c => c.WaterOwn && c.WaterWaves && c.WaterFlow && c.WaterFlowView, c => c.WaterFlowView = false),
        ("the water parallax's shift as colour", c => c.WaterOwn && c.WaterWaves && c.WaterParallax && c.WaterParallaxView, c => c.WaterParallaxView = false),
        ("the mist's air from above", c => c.Fog && c.FogWeather && c.FogFluid && c.FogFluidView, c => c.FogFluidView = false),
        ("the fine ground fog's compare", c => c.Fog && c.FogWeather && c.FogFluid && c.FogFine && c.FogFineCompare, c => c.FogFineCompare = false),
        ("the spells' shade itself", c => c.Fog && c.FogLamps && c.FogSpellLight && c.FogShadeView, c => c.FogShadeView = false),
        ("only the spells' light in the mist", c => c.Fog && c.FogLamps && c.FogSpellLight && c.FogSpellLightView, c => c.FogSpellLightView = false),
        ("the spells' pushes on the mist", c => c.Fog && c.FogSpellLight && c.FogSpellPush && c.FogSpellPushView, c => c.FogSpellPushView = false),
    };
    private readonly System.Text.StringBuilder testsOn = new();

    private string TestsOnText()
    {
        var sb = testsOn;
        sb.Clear();
        void Add(string what) => sb.Append(sb.Length == 0 ? "" : ", ").Append(what);
        if (testSunMoonOff) Add("sun and moon off");
        if (testFillOff) Add("fill colour off");
        if (testWorldAmbientOff) Add("world ambient off");
        if (sceneLights.AllOffTest) Add("every placed light off");
        if (sceneLights.SpecOffTest) Add("placed lights' specular off");
        if (testFakeSpecOff) Add("fake highlights off");
        if (testGiOff) Add("Lightwarden GI off");
        if (testReflOff) Add("Lightwarden reflections off");
        if (testGlowStrengthsOff) Add("the lamps' and windows' strengths ignored");
        if (testCharaShadowOld) Add("characters' shadows in the lamps' light as before");
        if (testThicknessOld) Add("contact shadows' thickness as before");
        if (overcastTestClear) Add("overcast light: as if clear");
        if (overcastTestOn) Add("overcast light: cover by hand");
        if (sceneView != 0) Add("View: " + BridgeWindow.SceneViewNames[Math.Clamp(sceneView, 0, BridgeWindow.SceneViewNames.Length - 1)]);
        var shadowTests = sceneLights.ShadowTestCount;
        if (shadowTests > 0) Add($"shadow test on {shadowTests} placed light(s)");
        if (config.Enabled)
            foreach (var t in SavedTests)
                if (t.On(config)) Add(t.Name);
        return sb.Length == 0 ? "" : sb.ToString();
    }

    private void ClearTests()
    {
        ClearLightTests();
        sceneLights.ClearShadowTests();
        if (!config.Enabled) return;
        var any = false;
        foreach (var t in SavedTests)
            if (t.On(config)) { t.Off(config); any = true; }
        if (any) MarkConfigChanged();
    }
    private readonly SceneLights sceneLights = new();
    private bool lampBakeLive;
    private uint lampBakeLiveZone = uint.MaxValue;
    private readonly Vector4[] lampFades = new Vector4[16];
    private readonly SharedBridge.LampProbe[] lampProbes = new SharedBridge.LampProbe[16];
    private bool FixtureProbeUsable => bridge != null && bridge.AddonMinor >= 46 && (bridge.LampStatus & 8u) == 0;
    private int LampDrawMode()
    {
        if (!LwOn || !(config.SoftLampShadows || config.LampShadows)) return 0;
        if (config.SoftLampDebug) return 3;
        return config.SoftLampCompare ? 2 : 1;
    }
    private volatile bool sceneLightsShown;
    private bool sceneLightsBroken;
    internal readonly LampBake lampBake = new();
    private bool lampBakeBroken;
    private Func<string, int>? lampBakeOverrideOf;
    private readonly List<(Vector3 Pos, LampBake.Kind Kind, bool Baked, int Override, Vector3 O0, Vector3 O1, int Origins, string Key, string GameKey)> lampBakeOverlay = new();
    private uint lightZone, lightZoneCached = uint.MaxValue;
    private bool lightZoneHasSettings;
    private volatile bool lightSettingsDirty = true;
    internal uint lightSettingsZone;
    private uint settingsZoneOf = uint.MaxValue, lightSettingsZoneCached = uint.MaxValue;
    private volatile bool zoneEditsDirty = true;
    private Dictionary<string, uint[]>? mapFamilies;
    private readonly Dictionary<uint, (string Bg, uint Use)> zoneMapInfo = new();
    private readonly Dictionary<uint, string> zoneNames = new();
    private bool mapFamiliesBroken;
    private volatile uint mapZone;
    private volatile uint mapZoneGame, mapZoneLayout;
    private volatile int mapZoneHow;
    private volatile string mapZoneFolder = "";
    private nint mapZoneKeyLayout, mapZoneKeyTerrain, mapZoneKeyLevel;
    private uint mapZoneKeyGame = uint.MaxValue, mapZoneKeyLayoutZone;
    private bool mapZoneKeyCut, mapZoneBroken, mapZoneLoggedOutside;
    private Dictionary<string, uint[]>? mapFolders;
    private readonly Dictionary<uint, uint> skyZoneOf = new();
    private bool skyCopiesWas = true;
    /// <summary>The zone to go by.</summary>
    internal uint ZoneNow { get { var z = mapZone; return z != 0 ? z : (uint)Client.TerritoryType; } }
    private readonly object zoneLock = new();
    private Func<string, bool, float>? lampDimOf;
    private readonly Dictionary<uint, bool> nightDimZones = new();
    private bool nightDimHere, nightDimActive;
    private readonly object settingsLock = new();
    private readonly EnvHook envHook;
    private readonly LightingControls lighting = new();
    private float nightNow, worldAmbientNow = 1f;
    private float camLightNow = 1f;
    private float faintGlowNow = 1f;
    internal volatile bool depthNoJitterCompare;
    internal volatile bool lampOwnSizeCompare;
    internal volatile bool microAfterCompare;
    internal volatile bool godRaysFogCompare;
    internal volatile bool hazeSunCompare;
    internal volatile bool glowHistoryCompare;
    internal volatile bool giFilter2Compare;
    internal volatile bool giFastClampCompare;
    internal volatile bool lampCloserCompare;
    internal volatile bool planarMemMoreCompare;
    internal volatile bool lampWallCompare;
    internal volatile bool planarLightMoreCompare;
    internal volatile bool reflHistMoreCompare;
    internal volatile bool reflSteadyCompare;
    internal volatile bool reflRecentCompare;
    internal volatile bool fogGlowShapeCompare;
    internal volatile bool fogSkyColourCompare;
    internal volatile bool hairEdgesSmoothCompare;
    internal volatile bool hairLendFilterCompare;
    internal volatile bool hairEvenGiTest;
    internal volatile bool hairTipsCompare;
    private float threeNight, followNight = float.NaN, followKey = float.NaN, followStops = float.NaN, followRaw = float.NaN;
    private string followWhy = "";
    private bool followIsMoon;
    private readonly FollowPlace followPlace = new();
    private long followLastTick;
    internal volatile bool followCompare;
    internal const float FollowBrightLum = 1.0f;
    internal const float FollowMoonClearLum = 0.32f;
    internal const float FollowEaseSeconds = 2f;
    private float meterKey = float.NaN;
    private static float Lerp(float a, float b, float t) => a + (b - a) * t;
    private readonly LampShadowSize lampSize;
    private readonly ShadowMapSizes shadowMaps;
    private bool betterShadowsLoaded;
    private long betterShadowsCheckedAt;
    private int betterShadowsAbsentChecks;
    private bool shadowMapsBroken;
    internal static readonly string[] GpuMeterNames = { "Sun shadow pass", "Skin", "AO (and capsule shadows)", "GI", "Reflections",
        "Water reflections", "Sunlight through skin and leaves", "Hair edges", "Lamp shadows", "Lens flare",
        "Path tracing",
        "World ambient",
        "Planar reflections", "Wet surfaces in rain", "Ripples on water", "Fog" };
    internal static readonly string[] CpuHandlerNames = { "Frame end (present)", "Draw", "Draw (indexed)", "Draw (indirect)", "Dispatch",
        "Shader and state binds", "Buffer and texture binds", "Render target binds", "Viewport binds", "Buffer maps", "Buffer unmaps",
        "Buffer updates", "Resource copies", "Texture region copies", "Depth clears", "Render target clears", "Command lists run",
        "Command list resets", "Shaders created", "Shaders initialised", "Shaders destroyed", "Resources destroyed", "Views destroyed",
        "Samplers destroyed", "ReShade effects begin", "ReShade techniques", "ReShade effects reloaded", "ReShade runtime destroyed",
        "ReShade effects end", "Devices created (DX12 bridge)", "ReShade runtime created", "Buffer region copies" };
    internal static string AddonVer(uint minor) => minor >= CountedFrom ? addonRelease.Length > 0 ? addonRelease : minor == MadeForAddon ? AddonRelease : "2"
        : minor >= FullVersionFrom ? $"1.{minor / 100 - 100}.{minor % 100}"
        : minor >= 200 ? $"1.{minor - 100}" : minor >= 100 ? $"{minor / 100}.{minor % 100}" : $"0.{minor}";
    internal const uint FullVersionFrom = 10000, CountedFrom = 40000;
    internal static volatile string addonRelease = "";
    private const string AddonRelease = "2.3.0";
    internal const uint MadeForAddon = 40131;
    internal const uint GiFilter2Addon = 30801;
    internal const uint GiPeopleAddon = 40113;
    internal const uint GiFastClampAddon = 30803;
    internal const uint FogClothAddon = PublicBuild ? 30808u : 30830u;
    internal const uint Dec20FixAddon = PublicBuild ? 30808u : 30831u;
    internal const uint IndoorHallsAddon = PublicBuild ? 30809u : 30855u;
    internal const uint MistSteadyAddon = PublicBuild ? 30808u : 30832u;
    internal const uint SimpleHdrAddon = PublicBuild ? 30808u : 30833u;
    internal const uint ReflSteadyAddon = 30801;
    internal const uint ReflRecentAddon = 30803;
    internal const uint OlderOneDrawAddon = 30805;
    internal uint AddonMinorNow => Math.Max(atmos.AddonMinor, bridge?.AddonMinor ?? 0u);
    internal const uint WaterCineAddonMinor = 148;
    internal const uint SceneSizeAddonMinor = 231;
    internal const uint DepthNoJitterAddonMinor = 272;
    internal const uint DepthFollowAddonMinor = 273;
    internal const uint UnderwaterAddonMinor = 196;
    internal const uint WaterOceanAddonMinor = 187;
    internal const uint WaterRiverOceanAddonMinor = 190;
    internal const uint WaterW3AddonMinor = 191;
    internal const uint WaterStage2AddonMinor = 211;
    internal bool AddonSpells => AddonMinorNow >= 213 && (atmos.FogFixStatus & 1u) != 0 && (atmos.FogFixStatus & (1u << 12)) != 0;
    internal bool AddonSpells3 => AddonSpells && (atmos.GlowStatus & (1u << 18)) != 0;
    internal bool AddonPush40 => AddonSpells3 && (atmos.FogFluidStatus & 1u) != 0 && (atmos.FogFluidStatus & (1u << 9)) != 0;
    internal long spellTestUntilMs;
    internal const uint WaterSeaKeptAddonMinor = 192;
    internal const uint WaterTessAddonMinor = 186;
    internal const uint WaterWavesAddonMinor = 183;
    internal const uint GiFillAddonMinor = 120;
    internal const uint WorldGiAddonMinor = 148;
    internal const uint GiReviewAddonMinor = 254;
    internal const uint ShadowReviewAddonMinor = 255;
    internal const uint EvenEdgesAddonMinor = 267;
    internal const uint MicroAfterAddonMinor = 285;
    internal const uint LookStackAddonMinor = 286;
    internal const uint ReflReviewAddonMinor = 256;
    internal const uint WaterReviewAddonMinor = 257;
    internal const uint WaterHeaveAddonMinor = 282;
    internal const uint SmokeSelfAddonMinor = 258;
    internal const uint RequiredAddonMinor = 119;
    private readonly SharedBridge? bridge;
    private readonly SceneryFx sceneryFx = new();
    private bool sceneryFxCapture;
    internal const float SceneryFxSunDay = 0.24f, SceneryFxAmbient = 0.1f, SceneryFxReach = 3f;
    internal const uint SceneryFxAddonMinor = 176;
    private readonly string bridgeError = "";
    private readonly CapsuleShadows? capsules;
    private readonly string capsuleError = "";
    private bool capsulesBroken;
    private readonly List<(Vector3 A, Vector3 B, float R)> capsuleOverlay = new();
    private readonly WindowSystem windows = new("Lightwarden");
    private readonly BridgeWindow window;

    private string state = "Not logged in";
    private string lastState = "";
    private bool authored;
    private bool haveSnapshot;
    private DofSnapshot current;
    private uint publishedMode;
    private bool hiding;

    private uint cutCounter;
    private readonly CutDetector cutDetector = new();

    private void DetectCut()
    {
        cutDetector.SwingsNotCuts = config.CutSwingsNotCuts;
        cutDetector.Fine = state == "Cutscene";
        if (!haveSnapshot || !current.HasLens) { cutDetector.Reset(); return; }
        if (cutDetector.Update(current.CameraOrigin, current.CameraLookAt, current.FoV)) unchecked { cutCounter++; }
    }

    public Plugin()
    {
        var savedConfig = PluginInterface.GetPluginConfig() as Configuration ?? MigrateFromDofBridge();
        config = savedConfig ?? new();
        if (savedConfig == null) config.FirstLook = 1;
        ActivityStart();
        if (Quality.TakeNew(config, config.QualityPicked, config.QualityLook) > 0) MarkConfigChanged();
        RetireOptions(config);
        if (config.LensLook < 2)
        {
            config.LensThreshold = 4f; config.LensHalo = 0.5f; config.LensSoftness = 1f; config.LensColour = 1f;
            config.LensLook = 2;
        }
        if (config.LampShadowRev < 2)
        {
            if (config.LampShadowRev < 1) config.LampShadowKind = 1;
            config.LampSize = 0.05f;
            config.LampShadowRev = 2;
            try { PluginInterface.SavePluginConfig(config); } catch {   }
        }
        if (config.UpdateSaved())
        {
            Log.Information("Lightwarden: settings updated to version 6 (\"Follow the game's render size\" on for DLSS and FSR upscaling if it "
                + "wasn't yet; \"Show all settings\" on in the public build; the notice about the Default look's picture owed in the public build; "
                + "(1.207) \"Lens dirt\" at the old 0.1 to move to 0.05 once the new Lens is in ReShade).");
            try { PluginInterface.SavePluginConfig(config); } catch {   }
        }
        try { if (config.LutA.Length > 0) luts.Load(0, config.LutA); if (config.LutB.Length > 0) luts.Load(1, config.LutB); }
        catch (Exception ex) { Log.Error(ex, "Lightwarden: the LUTs couldn't be loaded."); }
        try { selfTest = GameSelfTest.FromGame(Scanner, config.SelfTestUnverified); }
        catch (Exception ex)
        {
            Log.Error(ex, "Lightwarden: the game-memory self-test failed; every game-memory feature is off.");
            selfTest = GameSelfTest.Failed(config.SelfTestUnverified, ex.GetType().Name + ": " + ex.Message);
        }
        Log.Information("Lightwarden: " + selfTest.Summary());
        if (!selfTest.VerifiedBuild || selfTest.Error.Length > 0 || GameProbeTable.Features.Any(f => !selfTest.Ok(f.Feature)))
            Log.Information("Lightwarden: the game-memory self-test's report:\n" + selfTest.Report());
        try { if (!config.PatchWatch) patchWatch.SetOff(true); } catch {   }
        reader = new DofReader(selfTest);
        hider = new NativeHider(reader, Interop, selfTest);
        speaker = new SpeakerFinder(GameGui, Objects);
        try { bridge = new SharedBridge(); }
        catch (Exception ex) { bridgeError = ex.Message; Log.Error(ex, "Lightwarden: could not open shared memory."); }
        try { capsules = new CapsuleShadows(); }
        catch (Exception ex) { capsuleError = ex.Message; Log.Error(ex, "Lightwarden: could not open the capsule shadows' shared memory."); }

        Action beforeScene = () =>
        {
            PartTimes.At("before the scene: PublishCapsules");
            PublishCapsules(true);
            PartTimes.At("before the scene: LightingBeforeScene");
            Guarded(0, "true sun angle", () => sunAngle.Apply());
            Guarded(1, "lighting (before the scene)", LightingBeforeScene);
            PartTimes.At("before the scene: sceneLights.Apply");
            if (!sceneLightsBroken)
            {
                try { sceneLights.Apply(LwOn, true); }
                catch (Exception ex) { sceneLightsBroken = true; Log.Error(ex, "Lightwarden: light controls failed; turned off."); }
            }
        };
        hider.BeforeScene = beforeScene;
        envHook = new EnvHook(Interop, selfTest);
        sunAngle.Attach(Interop, selfTest);
        sunAngle.OffText = selfTest.Off(GameFeature.SunRead);
        feet.SelfTest = selfTest;
        lampSize = new LampShadowSize(Interop, selfTest);
        stepHook = new StepHook(Interop, selfTest);
        shadowMaps = new ShadowMapSizes(Interop, selfTest);
        lensStack = new LensStack(Interop, selfTest);
        envHook.Lighting = lighting;
        Framework.Update += Update;

        loaded = true;
        window = new BridgeWindow(this);
        windows.AddWindow(window);
        PluginInterface.UiBuilder.Draw += HomeDraw;
        PluginInterface.UiBuilder.Draw += MadeOverlay.Draw;
        PluginInterface.UiBuilder.Draw += windows.Draw;
        PluginInterface.UiBuilder.Draw += DrawCapsuleOverlay;
        PluginInterface.UiBuilder.Draw += DrawFeetOverlay;
        PluginInterface.UiBuilder.Draw += DrawLampBakeOverlay;
        PluginInterface.UiBuilder.Draw += DrawLightPickOverlay;
        PluginInterface.UiBuilder.Draw += DrawGposeFocusOverlay;
        PluginInterface.UiBuilder.Draw += DrawUpright;
        PluginInterface.UiBuilder.OpenMainUi += Open;
        PluginInterface.UiBuilder.OpenConfigUi += Open;
        Commands.AddHandler(Command, new CommandInfo(OnCommand) { HelpMessage = "Lightwarden: open settings. '/lightwarden on' or 'off' turns everything on or off, '/lightwarden toggle' switches between the two, '/lightwarden pt' switches path tracing on and off, '/lightwarden fg' frame generation." });
        try
        {
            commandShortAdded = Commands.AddHandler(CommandShort, new CommandInfo(OnCommand) { HelpMessage = "Lightwarden: open settings (the same as /lightwarden; '/lw on', 'off' or 'toggle' for everything, '/lw pt' for path tracing, '/lw fg' for frame generation)." });
            if (!commandShortAdded) Log.Warning("Lightwarden: /lw is taken by another plugin: use /lightwarden.");
        }
        catch (Exception ex) { commandShortAdded = false; Log.Warning($"Lightwarden: couldn't add /lw ({ex.Message}): use /lightwarden."); }
        Log.Information($"Lightwarden: reader: {reader.Status} hider: {hider.Status}");
        WarmStart();
        PlacesStart();
    }

    private volatile bool loaded;

    private unsafe void ReleaseLighting() => lighting.Release(Gm(GameFeature.Lighting) ? EnvHook.LiveState() : null);

    private bool CapsulesOn => LwOn && config.CapsuleShadows && capsules != null && !capsulesBroken && Gm(GameFeature.Characters);
    private bool RipplesOn => LwOn && config.ReflWater && config.Ripples && capsules != null && !capsulesBroken && Gm(GameFeature.Characters);

    private readonly bool[] beforeSceneBroken = new bool[4];

    private static readonly Vector4 WarnColour = Ui.WarnColour;
    private static void WarnText(string text)
    {
        ImGui.PushTextWrapPos(0f);
        ImGui.TextColored(WarnColour, text);
        ImGui.PopTextWrapPos();
    }
    private static void NoteText(string text)
    {
        ImGui.PushTextWrapPos(0f);
        ImGui.TextColored(Ui.NoteColour, text);
        ImGui.PopTextWrapPos();
    }
    private void Guarded(int slot, string what, Action step)
    {
        if (beforeSceneBroken[slot]) return;
        try { step(); }
        catch (Exception ex) { beforeSceneBroken[slot] = true; Log.Error(ex, $"Lightwarden: {what} failed right before the scene render; that step is off for this session."); }
    }

    private void UpdateShadowMaps()
    {
        var now = Environment.TickCount64;
        if (betterShadowsCheckedAt == 0 || now - betterShadowsCheckedAt >= 2000)
        {
            betterShadowsCheckedAt = now;
            var loaded = false;
            foreach (var pl in PluginInterface.InstalledPlugins)
                if (pl.IsLoaded && string.Equals(pl.InternalName, "BetterShadows", StringComparison.OrdinalIgnoreCase)) { loaded = true; break; }
            betterShadowsLoaded = loaded;
            betterShadowsAbsentChecks = loaded ? 0 : Math.Min(betterShadowsAbsentChecks + 1, 2);
        }
        var betterShadowsGone = betterShadowsAbsentChecks >= 2;
        var ask = new ShadowMapSizes.Sizes(MapSize(config.ShadowMapSun, 2048), MapSize(config.ShadowMapLamps, 2048), MapSize(config.ShadowMapScenery, 4096));
        if (config.ShadowMapGposeLamps && state == "GPose") ask = ask with { Lamps = ShadowMapSizes.Max };
        ask = ask with { Atlas = ask.Sun > RtSunAtlasWidth ? RtSunAtlas(now) : 0 };
        var vram = atmos.TryReadVram(out var vr) && vr.Fresh;
        shadowMaps.Set(config.Enabled && config.ShadowMaps, ask, config.ShadowMapFit, vram ? vr.BudgetMb : 0, vram ? vr.UsageMb : 0,
            state == "Loading", !betterShadowsGone, Math.Clamp(config.ShadowCascades, 0, 1), config.ShadowCascadeReach);
    }

    internal static int MapSize(int v, int min) => ShadowMapSizes.MapSize(v, min);

    private int capsuleSceneFrames, capsuleUpdatesWithout;
    private void PublishCapsules(bool fromScene)
    {
        if (capsules == null || capsulesBroken) return;
        if (fromScene) capsuleSceneFrames++;
        try
        {
            var inWorld = state != "Not logged in" && state != "Loading";
            var st = bridge?.RippleStatus ?? 0u;
            var who = CapsulesOn || config.CapsuleShow || (st & (1u << 14)) == 0 ? CapsuleShadows.For.All
                : (st & (1u << 15)) == 0 ? CapsuleShadows.For.Nobody : (st & (1u << 24)) == 0 ? CapsuleShadows.For.FarWater : CapsuleShadows.For.Water;
            capsules.Publish((CapsulesOn || RipplesOn || WaterRoundOn) && inWorld, fromScene, Math.Clamp(config.CapsuleSize, 0.5f, 2f), config.CapsuleShow, who);
            capsules.PublishOwners(inWorld && LwOn && config.Fog && config.FogEffects && (config.SceneryFxLit || config.FogSmokeLit));
        }
        catch (Exception ex) { capsulesBroken = true; Log.Error(ex, "Lightwarden: capsule shadows failed; turned off."); }
    }

    internal bool gposeFocusPicking;
    internal long gposeFocusMarkUntil;
    private bool gposeFocusHotkeyDown;
    private bool gposeFocusRawLeft;

    /// <summary>The focus for GPose as the add-on gets it.</summary>
    internal Vector4 GposeFocusNow()
    {
        if (!config.Enabled || state != "GPose") return default;
        static float Or(float v, float lo, float hi, float def) => float.IsFinite(v) ? Math.Clamp(v, lo, hi) : def;
        return config.GposeFocus switch
        {
            1 => new Vector4(1f, Or(config.GposeFocusX, 0f, 1f, 0.5f), Or(config.GposeFocusY, 0f, 1f, 0.45f), Or(config.GposeFocusArea, 0.002f, 0.5f, 0.02f)),
            2 => new Vector4(2f, 0f, 0f, Or(config.GposeFocusDistance, 0.05f, 10000f, 3f)),
            3 => GposeAfPublished(),
            _ => default,
        };
    }

    private long gposeWheelShowUntil;
    private Vector2 gposeWheelAt;

    private void DrawGposeWheelFocus()
    {
        try
        {
            var now = Environment.TickCount64;
            if (!LwOn || state != "GPose" || ActivityLevel(ActivityQuality.GPose) == Quality.Off) { gposeWheelShowUntil = 0; return; }
            if (now < gposeWheelShowUntil)
            {
                var dl = ImGui.GetForegroundDrawList();
                var text = string.Format(System.Globalization.CultureInfo.InvariantCulture, "Focus {0:0.00} m",
                    config.GposeFocusDistance);
                var at = gposeWheelAt + new Vector2(18f, 14f);
                dl.AddText(at + new Vector2(1f, 1f), ImGui.GetColorU32(new Vector4(0f, 0f, 0f, 0.9f)), text);
                dl.AddText(at, ImGui.GetColorU32(new Vector4(1f, 0.95f, 0.2f, 1f)), text);
            }
            if (!config.GposeWheelFocus || !Keys[VirtualKey.CONTROL]) return;
            if (config.GposeFocus == 3) return;
            var raw = RawMouse.Read();
            if (!raw.Ok) return;
            var io = ImGui.GetIO();
            var ds = io.DisplaySize;
            if (ds.X <= 0f || ds.Y <= 0f) return;
            var mp = RawMouse.Pointer(raw, ImGui.GetMousePos(), ds, ImGui.IsWindowHovered(ImGuiHoveredFlags.AnyWindow), out var onPic);
            if (!onPic) return;
            ImGui.SetNextFrameWantCaptureMouse(true);
            var wheel = io.MouseWheel;
            if (wheel == 0f || !float.IsFinite(wheel)) return;
            if (config.GposeFocus != 2)
            {
                config.GposeFocusDistance = GposeFocusSeed();
                config.GposeFocus = 2;
                gposeFocusPicking = false;
            }
            var step = Math.Clamp(float.IsFinite(config.GposeWheelStep) ? config.GposeWheelStep : 4f, 1f, 25f) / 100f;
            var d = float.IsFinite(config.GposeFocusDistance) ? Math.Clamp(config.GposeFocusDistance, 0.05f, 10000f) : 3f;
            var turns = Math.Clamp(wheel, -10f, 10f);
            config.GposeFocusDistance = Math.Clamp(d * MathF.Pow(1f + step, turns), 0.05f, 10000f);
            MarkConfigChanged();
            gposeWheelShowUntil = now + 1500;
            gposeWheelAt = mp;
        }
        catch { }
    }

    private float GposeFocusSeed()
    {
        try
        {
            if (config.GposeFocus == 0 && haveSnapshot && current.DofOn && float.IsFinite(current.P.FocusDistance)
                && current.P.FocusDistance > 0.05f)
                return current.P.FocusDistance;
            if (config.Stack && atmos.TryReadStack(out var sr) && (sr.Status & 3u) == 3u && sr.Readings != 0
                && float.IsFinite(sr.Focus) && sr.Focus > 0.05f)
                return sr.Focus;
        }
        catch { }
        return float.IsFinite(config.GposeFocusDistance) ? Math.Clamp(config.GposeFocusDistance, 0.05f, 10000f) : 3f;
    }

    private void DrawGposeFocusOverlay()
    {
        if (loaded) DrawGposeAf();
        if (loaded) DrawGposeWheelFocus();
        if (!loaded || !config.Enabled || config.GposeFocus != 1 || state != "GPose") { gposeFocusPicking = false; gposeFocusHotkeyDown = false; return; }
        try
        {
            var ds = ImGui.GetIO().DisplaySize;
            if (ds.X <= 0f || ds.Y <= 0f) return;
            var now = Environment.TickCount64;
            var hotkey = config.GposeFocusHotkey && Keys[VirtualKey.F10] && Keys[VirtualKey.CONTROL] && Keys[VirtualKey.SHIFT];
            var take = hotkey && !gposeFocusHotkeyDown;
            gposeFocusHotkeyDown = hotkey;
            var raw = RawMouse.Read();
            var rawClick = raw.Ok && raw.Left && !gposeFocusRawLeft;
            gposeFocusRawLeft = raw.Ok && raw.Left;
            var mp = RawMouse.Pointer(raw, ImGui.GetMousePos(), ds, ImGui.IsWindowHovered(ImGuiHoveredFlags.AnyWindow), out var onPic);
            if (gposeFocusPicking && (rawClick || ImGui.IsMouseClicked(ImGuiMouseButton.Left)) && onPic)
            {
                take = true;
                gposeFocusPicking = false;
            }
            if (take)
            {
                var m = mp;
                if (float.IsFinite(m.X) && float.IsFinite(m.Y) && m.X >= 0f && m.Y >= 0f && m.X <= ds.X && m.Y <= ds.Y)
                {
                    config.GposeFocusX = Math.Clamp(m.X / ds.X, 0f, 1f);
                    config.GposeFocusY = Math.Clamp(m.Y / ds.Y, 0f, 1f);
                    MarkConfigChanged();
                    gposeFocusMarkUntil = now + 2000;
                }
            }
            if (!gposeFocusPicking && now >= gposeFocusMarkUntil) return;
            var c = new Vector2(Math.Clamp(config.GposeFocusX, 0f, 1f) * ds.X, Math.Clamp(config.GposeFocusY, 0f, 1f) * ds.Y);
            var r = Math.Max(Math.Clamp(config.GposeFocusArea, 0.002f, 0.5f) * ds.Y, 4f);
            var dl = ImGui.GetForegroundDrawList();
            var dark = ImGui.GetColorU32(new Vector4(0f, 0f, 0f, 0.85f));
            var light = ImGui.GetColorU32(new Vector4(1f, 0.95f, 0.2f, 1f));
            foreach (var (w, col) in new[] { (4f, dark), (2f, light) })
            {
                dl.AddCircle(c, r, col, 32, w);
                dl.AddLine(c + new Vector2(-r - 12f, 0f), c + new Vector2(-r, 0f), col, w);
                dl.AddLine(c + new Vector2(r, 0f), c + new Vector2(r + 12f, 0f), col, w);
                dl.AddLine(c + new Vector2(0f, -r - 12f), c + new Vector2(0f, -r), col, w);
                dl.AddLine(c + new Vector2(0f, r), c + new Vector2(0f, r + 12f), col, w);
            }
        }
        catch {   }
    }

    private void DrawCapsuleOverlay()
    {
        if (!loaded || capsules == null || !config.Enabled || !config.CapsuleShadows || !config.CapsuleShow) return;
        try
        {
            capsules.CopyOverlay(capsuleOverlay);
            if (capsuleOverlay.Count == 0) return;
            var dl = ImGui.GetBackgroundDrawList();
            var fill = ImGui.GetColorU32(new Vector4(0.2f, 0.85f, 1f, 0.16f));
            var edge = ImGui.GetColorU32(new Vector4(0.2f, 0.85f, 1f, 0.75f));
            foreach (var (a, b, r) in capsuleOverlay)
            {
                if (!GameGui.WorldToScreen(a, out var sa) || !GameGui.WorldToScreen(b, out var sb)) continue;
                var ra = ScreenRadius(a, r, sa);
                var rb = ScreenRadius(b, r, sb);
                if (ra <= 0f || rb <= 0f || ra > 2000f || rb > 2000f) continue;
                var dir = sb - sa;
                var len = dir.Length();
                if (len > 0.5f)
                {
                    var n = new Vector2(-dir.Y, dir.X) / len;
                    dl.AddQuadFilled(sa + n * ra, sb + n * rb, sb - n * rb, sa - n * ra, fill);
                    dl.AddLine(sa + n * ra, sb + n * rb, edge, 1.5f);
                    dl.AddLine(sa - n * ra, sb - n * rb, edge, 1.5f);
                }
                dl.AddCircle(sa, ra, edge, 20, 1.5f);
                if (len > 0.5f) dl.AddCircle(sb, rb, edge, 20, 1.5f);
            }
        }
        catch {   }
    }

    private void DrawFeetOverlay()
    {
        if (!loaded || !config.Enabled || !config.FootIk || !config.FootIkShow) return;
        try
        {
            feet.CopyOverlay(feetOverlay, feetScreenOverlay);
            if (feetOverlay.Count == 0) return;
            var dl = ImGui.GetBackgroundDrawList();
            if (feetScreenOverlay.Count > 0)
            {
                var scrC = ImGui.GetColorU32(new Vector4(0.3f, 0.9f, 1f, 0.8f));
                foreach (var g in feetScreenOverlay)
                    if (GameGui.WorldToScreen(g, out var sg)) dl.AddCircleFilled(sg, 1.6f, scrC, 4);
            }
            var hitC = ImGui.GetColorU32(new Vector4(0.3f, 1f, 0.4f, 0.95f));
            var missC = ImGui.GetColorU32(new Vector4(1f, 0.3f, 0.3f, 0.95f));
            var lineC = ImGui.GetColorU32(new Vector4(1f, 1f, 1f, 0.5f));
            for (var i = 0; i < feetOverlay.Count; i++)
            {
                var (at, hit) = feetOverlay[i];
                var top = new Vector3(at.X, at.Y + 0.5f, at.Z);
                if (float.IsFinite(hit))
                {
                    var g = new Vector3(at.X, hit, at.Z);
                    if (GameGui.WorldToScreen(top, out var st) && GameGui.WorldToScreen(g, out var sg)) dl.AddLine(st, sg, lineC, 1f);
                    if (GameGui.WorldToScreen(g, out var s)) dl.AddCircleFilled(s, i == 0 ? 5f : 4f, hitC);
                }
                else if (GameGui.WorldToScreen(at, out var s)) dl.AddCircle(s, 6f, missC, 12, 2f);
            }
        }
        catch {   }
    }

    private void DrawLampBakeOverlay()
    {
        if (!loaded || !config.Enabled || !config.LampBake || !config.LampBakeShow) return;
        try
        {
            lampBake.CopyOverlay(lampBakeOverlay);
            if (lampBakeOverlay.Count == 0) return;
            var dl = ImGui.GetBackgroundDrawList();
            var cam = haveSnapshot ? current.CameraOrigin : Vector3.Zero;
            var white = ImGui.GetColorU32(new Vector4(1f, 1f, 1f, 0.9f));
            foreach (var o in lampBakeOverlay)
            {
                if (Vector3.Distance(o.Pos, cam) > 45f || !GameGui.WorldToScreen(o.Pos, out var sp)) continue;
                var col = o.Kind switch
                {
                    LampBake.Kind.AtLamp => new Vector4(0.3f, 1f, 0.4f, 0.95f),
                    LampBake.Kind.BesideLamp => new Vector4(0.3f, 0.9f, 1f, 0.95f),
                    LampBake.Kind.Between => new Vector4(1f, 0.9f, 0.2f, 0.95f),
                    _ => new Vector4(0.6f, 0.6f, 0.6f, 0.9f),
                };
                var cu = ImGui.GetColorU32(col);
                if (o.Baked) dl.AddCircleFilled(sp, 6f, cu); else dl.AddCircle(sp, 6f, cu, 12, 2f);
                if (o.Override != 0) dl.AddCircle(sp, 10f, white, 16, 1.5f);
                if (o.Kind == LampBake.Kind.Between || o.Kind == LampBake.Kind.BesideLamp
                    || (o.Kind == LampBake.Kind.AtLamp && Vector3.DistanceSquared(o.O0, o.Pos) > 0.0025f))
                {
                    if (GameGui.WorldToScreen(o.O0, out var s0)) { dl.AddLine(sp, s0, cu, 1.5f); dl.AddCircle(s0, 4f, cu, 10, 1.5f); }
                    if (o.Origins > 1 && GameGui.WorldToScreen(o.O1, out var s1)) { dl.AddLine(sp, s1, cu, 1.5f); dl.AddCircle(s1, 4f, cu, 10, 1.5f); }
                }
            }
        }
        catch {   }
    }

    internal static void SetLightStrength(Plugin p, Configuration c, uint zone, SceneLights.Entry e, float str)
    {
        var k = SceneLights.ZoneKey(zone, e.Key);
        var one = MathF.Abs(str - 1f) < 0.005f;
        e.Strength = one ? 1f : str;
        lock (p.settingsLock)
        {
            if (one) c.LightStrength.Remove(k);
            else c.LightStrength[k] = str;
        }
        p.lightSettingsDirty = true;
        p.zoneEditsDirty = true;
    }

    internal static void SetLightAsPoint(Plugin p, Configuration c, uint zone, SceneLights.Entry e, bool on)
    {
        if (!SceneLights.IsSpot(e) || e.Moving) return;
        var k = SceneLights.ZoneKey(zone, e.Key) + SceneLights.PointSuffix;
        e.AsPoint = on;
        lock (p.settingsLock)
        {
            if (on) c.LightStrength[k] = 1f;
            else c.LightStrength.Remove(k);
        }
        p.lightSettingsDirty = true;
        p.zoneEditsDirty = true;
    }
    internal static void SetLightTint(Plugin p, Configuration c, uint zone, SceneLights.Entry e, Vector3? tint)
    {
        if (e.Moving) return;
        var k = SceneLights.ZoneKey(zone, e.Key);
        if (tint.HasValue)
        {
            var t = Vector3.Clamp(tint.Value, Vector3.Zero, Vector3.One);
            var tm = MathF.Max(MathF.Max(t.X, t.Y), t.Z);
            tint = tm > 1e-4f ? t / tm : Vector3.One;
        }
        e.HasTint = tint.HasValue;
        if (tint.HasValue) e.Tint = tint.Value;
        lock (p.settingsLock)
        {
            if (tint.HasValue)
            {
                c.LightStrength[k + SceneLights.TintSuffixR] = Math.Clamp(tint.Value.X, 0f, 1f);
                c.LightStrength[k + SceneLights.TintSuffixG] = Math.Clamp(tint.Value.Y, 0f, 1f);
                c.LightStrength[k + SceneLights.TintSuffixB] = Math.Clamp(tint.Value.Z, 0f, 1f);
            }
            else
            {
                c.LightStrength.Remove(k + SceneLights.TintSuffixR);
                c.LightStrength.Remove(k + SceneLights.TintSuffixG);
                c.LightStrength.Remove(k + SceneLights.TintSuffixB);
            }
        }
        p.lightSettingsDirty = true;
        p.zoneEditsDirty = true;
    }
    internal static void SetLightRange(Plugin p, Configuration c, uint zone, SceneLights.Entry e, float scale)
    {
        if (e.Moving) return;
        var k = SceneLights.ZoneKey(zone, e.Key) + SceneLights.RangeSuffix;
        scale = Math.Clamp(scale, SceneLights.RangeScaleMin, 1f);
        if (scale >= 0.995f) scale = 1f;
        e.RangeScale = scale;
        e.Range = e.GameRange * scale;
        lock (p.settingsLock)
        {
            if (scale >= 0.995f) c.LightStrength.Remove(k);
            else c.LightStrength[k] = scale;
        }
        p.lightSettingsDirty = true;
        p.zoneEditsDirty = true;
    }
    internal static void SetLightShadows(Plugin p, Configuration c, uint zone, SceneLights.Entry e, bool on)
    {
        if (e.Moving) return;
        var k = SceneLights.ZoneKey(zone, e.Key) + SceneLights.ShadowsSuffix;
        e.UserShadows = on;
        lock (p.settingsLock)
        {
            if (on) c.LightStrength[k] = 1f;
            else c.LightStrength.Remove(k);
        }
        p.lightSettingsDirty = true;
        p.zoneEditsDirty = true;
    }

    internal static void SetLightMove(Plugin p, Configuration c, uint zone, SceneLights.Entry e, Vector3 by)
    {
        if (e.Moving) return;
        var k = SceneLights.ZoneKey(zone, e.Key);
        by = float.IsFinite(by.X + by.Y + by.Z) ? Vector3.Clamp(by, new Vector3(-SceneLights.MoveMax), new Vector3(SceneLights.MoveMax)) : Vector3.Zero;
        e.Move = by;
        lock (p.settingsLock)
        {
            foreach (var (s, v) in new[] { (SceneLights.MoveSuffixX, by.X), (SceneLights.MoveSuffixY, by.Y), (SceneLights.MoveSuffixZ, by.Z) })
                if (v == 0f) c.LightStrength.Remove(k + s); else c.LightStrength[k + s] = v;
        }
        p.lightSettingsDirty = true;
        p.zoneEditsDirty = true;
    }

    private const string AsPointTip = "This spotlight shines all round, as a point light, over the same range. Saved for this zone. Untick: a spotlight again."
        + "\nPoint lights have no such switch: a spotlight needs an aim and a cone.";

    private void DrawLightEditExtras(SceneLights.Entry sel, uint zone)
    {
        if (sel.Moving) { Ui.TextDisabled("A moving light (on a character or an effect): not edited."); return; }
        var tinted = sel.HasTint;
        if (ImGui.Checkbox("Colour##lwlightpick", ref tinted))
        {
            var g = sel.GameColor;
            var gm = MathF.Max(MathF.Max(g.X, g.Y), g.Z);
            SetLightTint(this, config, zone, sel, tinted ? (gm > 0f ? g / gm : Vector3.One) : null);
            MarkConfigChanged();
        }
        if (ImGui.IsItemHovered())
            Ui.Tip("Its own colour: hue and saturation from the swatch, brightness the game's (Strength sets that). "
                + "Saved for this zone.\nCost: none.");
        if (sel.HasTint)
        {
            Ui.SameLine();
            var t = sel.Tint;
            if (ImGui.ColorEdit3("##lwlighttint", ref t, ImGuiColorEditFlags.NoInputs | ImGuiColorEditFlags.PickerHueWheel))
            {
                SetLightTint(this, config, zone, sel, t);
                MarkConfigChanged();
            }
        }
        var range = sel.RangeScale;
        ImGui.SetNextItemWidth(180f);
        if (ImGui.SliderFloat("Range##lwlightpick", ref range, SceneLights.RangeScaleMin, 1f, "x%.2f"))
        {
            SetLightRange(this, config, zone, sel, range);
            MarkConfigChanged();
        }
        if (ImGui.IsItemHovered())
            Ui.Tip("How far it reaches, as a share of the game's range (up to the game's own for now). Saved for this zone."
                + "\nCost: none.");
        var sh = sel.UserShadows;
        if (ImGui.Checkbox("Shadows##lwlightpick", ref sh)) { SetLightShadows(this, config, zone, sel, sh); MarkConfigChanged(); }
        if (ImGui.IsItemHovered())
            Ui.Tip("It casts shadows of scenery and characters, as the game's shadowed lamps do. Saved for this zone."
                + "\nCost: the game's own shadow maps for this light (a lamp shadow's cost).");
        if (!SceneLights.IsWorldLight(sel))
        {
            var by = sel.Move;
            ImGui.SetNextItemWidth(260f);
            if (ImGui.DragFloat3("Moved by (m)##lwlightpick", ref by, 0.02f, -SceneLights.MoveMax, SceneLights.MoveMax, "%.2f", ImGuiSliderFlags.AlwaysClamp))
            {
                SetLightMove(this, config, zone, sel, by);
                MarkConfigChanged();
            }
            if (ImGui.IsItemHovered())
                Ui.Tip("Drag to move this light away from where the game has it (x and z across, y up). The lamp it belongs to stays where it is. Saved for this zone."
                    + "\nCost: none.");
            if (sel.Move != Vector3.Zero)
            {
                Ui.SameLine();
                if (Ui.Button("Put it back##lwlightpick")) { SetLightMove(this, config, zone, sel, Vector3.Zero); MarkConfigChanged(); }
            }
            if (sel.MoveRefused) Ui.TextDisabled("The game keeps putting this light back, so it stays there.");
        }
        if (Ui.Button("All the game's##lwlightpick"))
        {
            SetLightMove(this, config, zone, sel, Vector3.Zero);
            SetLightStrength(this, config, zone, sel, 1f);
            SetLightTint(this, config, zone, sel, null);
            SetLightRange(this, config, zone, sel, 1f);
            SetLightShadows(this, config, zone, sel, false);
            if (SceneLights.IsSpot(sel)) SetLightAsPoint(this, config, zone, sel, false);
            MarkConfigChanged();
        }
        if (ImGui.IsItemHovered()) Ui.Tip("Its strength, colour, range, shape, shadows and place back to the game's.");
    }

    internal bool lightPick;
    internal string lightPickKey = "";
    private bool lightPickPlace;
    private void DrawLightPickOverlay()
    {
        if (!loaded || !config.Enabled || !lightPick || sceneLightsBroken) return;
        if (lightPickKey != ownDeleteFor) { ownDeleteAsk = ""; ownDeleteFor = lightPickKey; }
        try
        {
            sceneLightsShown = true;
            var list = sceneLights.FoundList;
            var dl = ImGui.GetBackgroundDrawList();
            var io = ImGui.GetIO();
            var mouse = ImGui.GetMousePos();
            var zone = SettingsZoneNow();
            var cOn = ImGui.GetColorU32(new Vector4(1f, 0.9f, 0.25f, 0.95f));
            var cEdit = ImGui.GetColorU32(new Vector4(1f, 0.55f, 0.15f, 0.95f));
            var cOff = ImGui.GetColorU32(new Vector4(1f, 0.25f, 0.25f, 0.95f));
            var cDark = ImGui.GetColorU32(new Vector4(0f, 0f, 0f, 0.75f));
            var cWhite = ImGui.GetColorU32(new Vector4(1f, 1f, 1f, 0.95f));
            var cSel = ImGui.GetColorU32(new Vector4(0.3f, 0.9f, 1f, 1f));
            SceneLights.Entry? best = null, sel = null;
            var bestD = 30f;
            Vector2 bestS = default, selS = default;
            var selOn = false;
            foreach (var e in list)
            {
                if (e.Moving || e.Missed != 0 || e.Key.Length == 0 || SceneLights.IsWorldLight(e)) continue;
                var isSel = lightPickKey.Length > 0 && e.Key == lightPickKey;
                if (isSel) sel = e;
                if (e.Distance > 80f || !GameGui.WorldToScreen(e.Position, out var s)) continue;
                var off = e.Strength <= 0.001f;
                dl.AddCircle(s, 7f, cDark, 16, 3f);
                if (off) dl.AddCircle(s, 6f, cOff, 16, 2f);
                else dl.AddCircleFilled(s, 5f, e.HasUserEdit ? cEdit : cOn);
                if (isSel) { selS = s; selOn = true; }
                var d = Vector2.Distance(s, mouse);
                if (d < bestD) { bestD = d; best = e; bestS = s; }
            }
            if (selOn) dl.AddCircle(selS, 12f, cSel, 24, 2.5f);
            string? bestOwn = null;
            Vector2 bestOwnS = default;
            OwnLightMarks(dl, mouse, zone, ref bestD, ref bestOwn, ref bestOwnS, cDark, cOn, cOff, cSel);
            if (bestOwn != null) best = null;
            if (best != null || bestOwn != null)
            {
                var at = best != null ? bestS : bestOwnS;
                var mine = false;
                ImGui.SetNextWindowPos(at - new Vector2(30f, 30f));
                ImGui.SetNextWindowSize(new Vector2(60f, 60f));
                ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
                if (ImGui.Begin("##lwlightpickcatch", ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.NoSavedSettings
                        | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoBringToFrontOnFocus | ImGuiWindowFlags.NoNav))
                {
                    mine = ImGui.IsWindowHovered();
                    ImGui.InvisibleButton("##lwlightpickbtn", new Vector2(60f, 60f), ImGuiButtonFlags.MouseButtonLeft | ImGuiButtonFlags.MouseButtonRight);
                    if (best == null)
                    {
                        if (ImGui.IsItemClicked(ImGuiMouseButton.Left))
                        {
                            lightPickKey = OwnPickPrefix + bestOwn;
                            lightPickPlace = true; selS = at; selOn = true;
                        }
                        else if (ImGui.IsItemClicked(ImGuiMouseButton.Right)) OwnLightToggle(bestOwn!);
                    }
                    else if (ImGui.IsItemClicked(ImGuiMouseButton.Left))
                    {
                        lightPickKey = best.Key; lightPickPlace = true; sel = best; selS = bestS; selOn = true;
                    }
                    else if (ImGui.IsItemClicked(ImGuiMouseButton.Right))
                    {
                        SetLightStrength(this, config, zone, best, best.Strength > 0.001f ? 0f : 1f);
                        MarkConfigChanged();
                    }
                }
                ImGui.End();
                ImGui.PopStyleVar();
                if ((mine || !io.WantCaptureMouse) && best == null)
                {
                    dl.AddCircle(at, 10f, cWhite, 20, 2f);
                    var text = OwnLightLabel(bestOwn!);
                    var ts = ImGui.CalcTextSize(text);
                    var tp = at + new Vector2(14f, -ts.Y - 8f);
                    dl.AddRectFilled(tp - new Vector2(4f, 2f), tp + ts + new Vector2(4f, 2f), cDark, 3f);
                    dl.AddText(tp, cWhite, text);
                }
                else if ((mine || !io.WantCaptureMouse) && best != null)
                {
                    dl.AddCircle(bestS, 10f, cWhite, 20, 2f);
                    var text = string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0}, {1:0} m, strength {2:0.00}   click: edit, right-click: {3}",
                        SceneLights.ShapeText(best.Shape) + (best.AsPoint ? " as a point" : ""), best.Distance, best.Strength, best.Strength > 0.001f ? "off" : "on");
                    var ts = ImGui.CalcTextSize(text);
                    var tp = bestS + new Vector2(14f, -ts.Y - 8f);
                    dl.AddRectFilled(tp - new Vector2(4f, 2f), tp + ts + new Vector2(4f, 2f), cDark, 3f);
                    dl.AddText(tp, cWhite, text);
                }
            }
            if (lightPickKey.Length == 0) return;
            if (lightPickKey.StartsWith(OwnPickPrefix, StringComparison.Ordinal))
            {
                DrawOwnLightPanel(lightPickKey[OwnPickPrefix.Length..], selOn ? selS : mouse);
                return;
            }
            if (sel == null) { lightPickKey = ""; return; }
            var open = true;
            if (lightPickPlace) { ImGui.SetNextWindowPos((selOn ? selS : mouse) + new Vector2(18f, 18f)); lightPickPlace = false; }
            if (ImGui.Begin("Placed light###lwlightpick", ref open, ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoCollapse))
            {
                Ui.TextUnformatted(string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0}, {1:0} m away, range {2:0}, intensity {3:0.##}, {4}",
                    SceneLights.ShapeText(sel.Shape) + (sel.AsPoint ? " as a point" : ""), sel.Distance, sel.Range, sel.GameIntensity, SceneLights.ShadowText(sel.Flags)));
                var str = sel.Strength;
                var set = false;
                if (Ui.Button(str > 0.001f ? "Off##lwlightpick" : "On##lwlightpick", new Vector2(60f, 0f))) { str = str > 0.001f ? 0f : 1f; set = true; }
                Ui.SameLine();
                ImGui.SetNextItemWidth(180f);
                if (ImGui.SliderFloat("Strength##lwlightpick", ref str, 0f, 1.5f, "%.2f")) set = true;
                Ui.SameLine();
                if (Ui.Button("The game's##lwlightpick")) { str = 1f; set = true; }
                if (SceneLights.IsSpot(sel))
                {
                    var ap = sel.AsPoint;
                    if (ImGui.Checkbox("As a point light##lwlightpick", ref ap)) { SetLightAsPoint(this, config, zone, sel, ap); MarkConfigChanged(); }
                    if (ImGui.IsItemHovered()) Ui.Tip(AsPointTip);
                }
                DrawLightEditExtras(sel, zone);
                if (sel.DimTarget < 0.999f) Ui.TextDisabled(string.Format(System.Globalization.CultureInfo.InvariantCulture, "No lamp at it: {0:0.00} at night (Keep is in the list).", sel.DimTarget));
                if (!selOn) Ui.TextDisabled("Out of the picture or past 80 m.");
                if (set) { SetLightStrength(this, config, zone, sel, str); MarkConfigChanged(); }
            }
            ImGui.End();
            if (!open) lightPickKey = "";
        }
        catch {   }
    }

    private static string NightDimStatusText(Plugin p, Configuration c)
    {
        if (!p.nightDimHere) return "Not here: this zone isn't a town, the open world or a housing ward.";
        var night = p.sunAngle.NightAmount;
        if (night <= 0.001f) return "Daytime: nothing dimmed.";
        var lb = p.lampBake;
        return $"Now {night * 100f:0}% night: {lb.LampLessCount} light(s) without a lamp near you at {1f + (c.NightLampLess - 1f) * night:0.00}"
               + (lb.Waiting > 0 ? $" ({lb.Waiting} still waiting for the shapes around them)." : ".");
    }

    private static string LampBakeStatusText(Plugin p, Configuration c)
    {
        var b = p.lampBake;
        var text = p.lampBakeBroken ? "Stopped after an error (see the log)." : b.Status;
        if (c.LampBakeTerrain && b.TerrainStatus.Length > 0) text += " " + b.TerrainLine;
        if (b.ScanMs >= 1f)
            text += string.Format(System.Globalization.CultureInfo.InvariantCulture, " (Its scan took {0:0.0} ms over {1} frames, at most {2:0.0} ms of one; "
                + "{3:0.0} of it walking the zone's {4:N0} parts.)", b.ScanMs, b.ScanFrames, b.ScanMost, b.WalkMs, b.Walked);
        var a = p.atmos.TryReadLampBake(out var r);
        if (!a || (r.Status & 64u) == 0) return text + " The ReShade add-on 1.8 isn't running: nothing is drawn.";
        if ((r.Status & 8u) != 0) text += " The add-on couldn't read the bake file.";
        if ((r.Status & 16u) != 0) text += " The add-on couldn't make its video memory for it.";
        if ((r.Status & 32u) != 0) text += " The add-on's bake shaders didn't compile.";
        if ((r.Status & 128u) != 0) text += " The camera's constants weren't found at the lamp draws, so no lamp was matched.";
        if ((r.Status & 256u) != 0) text += " The add-on couldn't make the cut-outs' shaders or textures: they cast nothing.";
        else if (r.Masks > 0) text += $" The add-on has {r.Masks} see-through texture(s).";
        if ((r.Status & 2u) != 0)
            text += $" Add-on: {r.Cubes} of {r.Lamps} lamps baked{((r.Status & 4u) != 0 ? " (baking)" : "")}, {r.CubeMb} MB; last frame {r.Drawn} lamp draws "
                    + $"with them ({r.DrawnUnshadowed} the game had no shadows for), {r.Unbaked} without.";
        if (c.LampSoftNearest > 0) text += $" Cost limit: {r.SoftDraws} soft, {r.CheapDraws} cheap lookups last frame.";
        return text;
    }

    private static float ScreenRadius(Vector3 p, float r, Vector2 s)
    {
        var best = 0f;
        foreach (var o in new[] { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ })
            if (GameGui.WorldToScreen(p + o * r, out var q)) best = MathF.Max(best, Vector2.Distance(q, s));
        return best;
    }
    private float FakeSpecularNow()
    {
        if (!LwOn) return 1f;
        if (testFakeSpecOff) return 0f;
        var inWorld = state != "Not logged in" && state != "Loading";
        return inWorld && config.LightingTweaks ? Math.Clamp(config.FakeSpecular, 0f, 2f) * areaFakeNow : 1f;
    }

    private unsafe void LightingFrameStart() => lighting.FrameStart(Gm(GameFeature.Lighting) ? EnvHook.LiveState() : null);
    private unsafe void LightingBeforeScene() => lighting.BeforeScene(Gm(GameFeature.Lighting) ? EnvHook.LiveState() : null);

    private static Configuration? MigrateFromDofBridge()
    {
        try
        {
            var configsRoot = Directory.GetParent(PluginInterface.GetPluginConfigDirectory())?.FullName ?? "";
            var oldFile = Path.Combine(configsRoot, "DofBridge.json");
            if (!File.Exists(oldFile)) return null;
            var options = new System.Text.Json.JsonSerializerOptions { IncludeFields = true, PropertyNameCaseInsensitive = true };
            var migrated = System.Text.Json.JsonSerializer.Deserialize<Configuration>(File.ReadAllText(oldFile), options);
            if (migrated == null) return null;
            PluginInterface.SavePluginConfig(migrated);
            Log.Information("Lightwarden: settings carried over from DoF Bridge.");
            return migrated;
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Lightwarden: could not carry over DoF Bridge settings; starting fresh.");
            return null;
        }
    }

    private void Open()
    {
        window.IsOpen = true;
        if (state == "GPose") gposeWindowHeld = true;
    }

    private void OnCommand(string command, string arguments)
    {
        var words = arguments.Trim().ToLowerInvariant();
        if ((words is "pt" or "rt" || words.StartsWith("pt ", StringComparison.Ordinal) || words.StartsWith("rt ", StringComparison.Ordinal)) && RtCommand(words.Length > 3 ? words[3..].Trim() : "")) return;
        switch (arguments.Trim().ToLowerInvariant())
        {
            case "on": StopSweep("a command changed a setting"); config.Enabled = true; SaveConfigNow(); break;
            case "off": StopSweep("a command changed a setting"); config.Enabled = false; SaveConfigNow(); break;
            case "toggle": StopSweep("a command changed a setting"); config.Enabled = !config.Enabled; SaveConfigNow(); break;
            case "fg": StopSweep("a command changed a setting"); rtMade = !rtMade; if (rtMade) DlssAgain(); break;
            default: Open(); break;
        }
    }

    private bool configDirty;
    private long configChangedTick;
    private bool windowItemActive;
    private long windowDrawTick;
    private const long SaveDelayMs = 500;

    private void MarkConfigChanged()
    {
        configDirty = true;
        configChangedTick = Environment.TickCount64;
    }

    private void SaveConfigIfSettled()
    {
        if (!configDirty) return;
        var now = Environment.TickCount64;
        if (now - configChangedTick < SaveDelayMs) return;
        if (windowItemActive && now - windowDrawTick < 250) return;
        SaveConfigNow();
    }

    private void SaveConfigNow()
    {
        if (SweepRunning) { configDirty = true; configChangedTick = Environment.TickCount64; return; }
        configDirty = false;
        try { lock (settingsLock) PluginInterface.SavePluginConfig(config); }
        catch (Exception ex) { Log.Error(ex, "Lightwarden: the settings couldn't be saved."); }
    }

    private string CurrentState()
    {
        fadeHeld = false;
        if (!Client.IsLoggedIn) { betweenSince = DateTime.MinValue; return "Not logged in"; }
        if (Client.IsGPosing) return "GPose";
        if (Conditions[ConditionFlag.WatchingCutscene] || Conditions[ConditionFlag.WatchingCutscene78]
            || Conditions[ConditionFlag.OccupiedInCutSceneEvent]) return "Cutscene";
        if (Conditions[ConditionFlag.BetweenAreas] || Conditions[ConditionFlag.BetweenAreas51])
        {
            var now = DateTime.UtcNow;
            betweenClear = 0;
            if (betweenSince == DateTime.MinValue)
            {
                betweenSince = now; betweenTerritory = Client.TerritoryType;
                betweenFrom = lastState == "Gameplay" ? "Gameplay" : "";
            }
            var hold = betweenFrom == "Gameplay" && (now - betweenSince).TotalSeconds < HoldFadeSeconds
                && Client.TerritoryType == betweenTerritory && Objects[0] != null;
            if (hold) { betweenHeldFrames++; fadeHeld = true; return "Gameplay"; }
            betweenFrom = "";
            return "Loading";
        }
        if (++betweenClear >= 10) betweenSince = DateTime.MinValue;
        return "Gameplay";
    }
    private const double HoldFadeSeconds = 1.5;
    private DateTime betweenSince = DateTime.MinValue;
    private uint betweenTerritory;
    private string betweenFrom = "";
    internal uint betweenHeldFrames;
    private int betweenClear = 10;
    private bool fadeHeld;

    private void Update(IFramework framework)
    {
        Bodies.Frame();
        try { UpdateFrame(framework); }
        finally
        {
            PartTimes.At("PicFrame, ExrFrame");
            if (loaded) PicFrame();
            if (loaded) ExrFrame();
            if (loaded) RtFrame();
            PartTimes.At("MadeFrame");
            if (loaded) MadeFrame();
            PartTimes.End();
        }
    }

    private bool PlanarNow => config.Planar && !RtMirrorOff;

    private void UpdateFrame(IFramework framework)
    {
        PartTimes.At("FirstLookTick");
        FirstLookTick();
        PartTimes.At("LightsFollowTick");
        LightsFollowTick();
        PartTimes.At("PictureNoticeTick");
        PictureNoticeTick();
        PartTimes.At("LightingFrameStart");
        try { LightingFrameStart(); }
        catch (Exception ex) { Log.Error(ex, "Lightwarden: lighting frame start failed."); }
        state = CurrentState();
        PartTimes.At("UpdateMapZone");
        try { UpdateMapZone(); }
        catch (Exception ex) { mapZoneBroken = true; mapZone = 0; Log.Warning($"Lightwarden: the loaded map's zone couldn't be read ({ex.Message}): the game's zone number is used."); }
        PartTimes.At("IndoorFrame");
        try { IndoorFrame(); }
        catch (Exception ex) { Log.Warning($"Lightwarden: the indoor rule failed this frame ({ex.Message})."); }
        haveSnapshot = reader.TryRead(out current);
        PartTimes.At("ActivityTick");
        try { ActivityTick(); }
        catch (Exception ex) { Log.Warning($"Lightwarden: the quality by what you're doing failed this frame ({ex.Message})."); }
        PartTimes.At("SweepFrame");
        try { SweepFrame(); }
        catch (Exception ex) { Log.Error(ex, "Lightwarden: the cost sweep's frame failed."); }

        if (state == "Cutscene")
        {
            if (lastState != "Cutscene") authored = false;
            if (haveSnapshot && current.DofOn) authored = true;
        }
        else
        {
            authored = false;
        }
        lastState = state;
        PartTimes.At("OwnLightsFrame");
        OwnLightsFrame();
        PartTimes.At("GameOwnUpdate");
        GameOwnUpdate();
        PartTimes.At("FxUpdate");
        FxUpdate();

        var mode = ModeNone;
        if (LwOn && haveSnapshot)
        {
            if (state == "Cutscene") mode = ModeCutscene;
            else if (state == "GPose" && config.BridgeGpose) mode = ModeGpose;
        }
        publishedMode = mode;

        var dofOn = haveSnapshot && current.DofOn;
        PartTimes.At("DetectCut");
        DetectCut();
        speaker.UseEyes = config.EyeFocus && Gm(GameFeature.Characters);
        PartTimes.At("speaker.Update");
        try { speaker.Update(config.Enabled && (config.FindSpeaker || config.Autofocus) && !speakerBroken && mode == ModeCutscene); }
        catch (Exception ex) { speakerBroken = true; Log.Error(ex, "Lightwarden: speaker lookup failed; it's off for this session."); }
        const bool recOn = false;
        var afOn = config.Enabled && config.Autofocus && !afBroken && mode == ModeCutscene && current.HasLens;
        PartTimes.At("focusScene.Update");
        try
        {
            focusScene.Raw = Gm(GameFeature.Characters);
            if (((recOn || afOn) && haveSnapshot && current.HasLens) || GposeAfWanted)
                focusScene.Update(current.CameraOrigin, (recOn || afOn) ? speaker.Name : "", GameGui);
            else focusScene.Clear();
            var ds = director.Set;
            ds.FClose = config.AfFClose; ds.FMedium = config.AfFMedium; ds.FFull = config.AfFFull; ds.FWide = config.AfFWide;
            ds.FHoldTwo = config.AfFHoldTwo; ds.RackSeconds = config.AfRackSeconds; ds.AuthoredHint = config.AfAuthoredHint; ds.Listener = config.AfListener;
            ds.FollowAuthoredRacks = config.AfFollowAuthoredRacks; ds.AuthoredWhenNoFace = config.AfAuthoredWhenNoFace; ds.SnapAfterNoFace = config.AfSnapAfterNoFace;
            ds.CloseUps = config.AfCloseUps; ds.Freedom = Math.Clamp(config.AfFreedom, 0f, 2f);
            ds.Actor = config.AfActor; ds.ActorSpeed = Math.Clamp(config.AfActorSpeed, 0.1f, 2f);
            ds.RowRack = config.AfRowRack; ds.RowChance = Math.Clamp(config.AfRowChance, 0f, 1f);
            ds.UseDepth = config.AfDepth; ds.DepthHidden = config.AfDepthHidden; ds.DepthObjects = config.AfDepthObjects;
            ds.DepthHeld = config.AfDepthHeld; ds.DepthShown = config.AfDepthShown; ds.TargetHint = config.AfTargetHint;
            ds.Fixes0991 = config.AfClipFixes; ds.HintFixes = config.AfHintFixes;
            ds.Calm = config.AfCalm; ds.CalmActor = config.AfCalmActor; ds.CalmWinner = config.AfCalmWinner; ds.CalmDepthFollow = config.AfCalmDepthFollow;
            ds.CalmNoSnaps = config.AfCalmNoSnaps; ds.CalmFNumber = config.AfCalmFNumber; ds.CalmDepthHysteresis = config.AfCalmDepthHysteresis;
            ds.CalmRackLength = config.AfCalmRackLength; ds.CalmEmptyAir = config.AfCalmEmptyAir;
            var depthWanted = !depthBroken && haveSnapshot && current.HasLens && ((afOn && config.AfDepth) || recOn
                || GposeAfWanted);
            depthWantedNow = depthWanted;
            try
            {
                depthBridge.Publish(depthWanted);
                var nowD = afClock.Elapsed.TotalSeconds;
                if (!depthWanted) depthHave = false;
                else if (depthBridge.TryRead(depthMap)) { depthHave = true; depthAt = nowD; }
                else if (nowD - depthAt > 0.25) depthHave = false;
            }
            catch (Exception ex) { depthBroken = true; depthHave = false; Log.Error(ex, "Lightwarden: the depth map failed; it's off for this session."); }
            if (afOn)
            {
                director.Update(new FocusDirector.Input
                {
                    T = afClock.Elapsed.TotalSeconds, Cut = cutCounter != afLastCut, CamPos = current.CameraOrigin, CamLook = current.CameraLookAt,
                    FoV = current.FoV, Aspect = current.AspectRatio, DofOn = current.DofOn, Authored = authored,
                    AuthFocus = current.P.FocusDistance, AuthF = current.P.FNumber, Speaker = focusScene.Speaker, Text = focusScene.Text,
                    Swing = cutDetector.LastWasSwing,
                    Night = sunAngle.NightAmount,
                    Depth = depthHave ? depthMap : null,
                }, focusScene.Chars.AsSpan(0, focusScene.Count));
                if (director.Valid && FocusScene.ToScreen(director.Point, out var uv)) afUv = uv;
            }
            else director.Reset();
            afLastCut = cutCounter;
        }
        catch (Exception ex) { afBroken = true; director.Reset(); Log.Error(ex, "Lightwarden: the autofocus failed; it's off for this session."); }
        PartTimes.At("UiHideFrame");
        UiHideFrame(false);
        PartTimes.At("GposeAfFrame");
        GposeAfFrame();
        var aloftNow = Conditions[ConditionFlag.InFlight] || Conditions[ConditionFlag.Diving] || Conditions[ConditionFlag.Swimming];
        var inGameplay = config.Enabled && state == "Gameplay";
        var smoothOn = inGameplay && config.StepSmoothing && Gm(GameFeature.Steps);
        var feetOn = inGameplay && config.FootIk && Gm(GameFeature.FootIk);
        PartTimes.At("steps.Frame");
        var sinkOn = inGameplay && TracksOn && Gm(GameFeature.Steps);
        steps.Frame(Interop, smoothOn || feetOn || sinkOn, smoothOn, config.StepOthers, (smoothOn && config.StepOthers) || (feetOn && config.FootIkOthers) || sinkOn,
            config.StepSettle, config.StepLargest, (float)framework.UpdateDelta.TotalSeconds, aloftNow, sinkOn);
        var worldGroundOn = config.Enabled && config.FootIkWorld && Gm(GameFeature.FootIk) && Gm(GameFeature.LampBake) && (config.FootIk || config.FootIkCut);
        feet.World = worldGround; feet.WorldOn = worldGroundOn;
        feet.PredictionWorld = feetOn && config.FootIkWalk && config.Locomotion is { Enabled: true } move &&
            move.Options(true).Probe && Gm(GameFeature.LampBake);
        feet.RollStrength = config.FootIkRoll ? Math.Clamp(float.IsFinite(config.FootIkRollStrength) ? config.FootIkRollStrength : 1f, 0f, 1f) : 0f;
        feet.SoftKnee = config.FootIkSoftKnee;
        feet.Emotes = config.FootIkEmotes;
        PartTimes.At("UpdateLocomotion");
        UpdateLocomotion(feetOn, aloftNow);
        PartTimes.At("feet.Frame");
        feet.Frame(Interop, Scanner, feetOn, config.FootIkOthers, config.FootIkSkirt, (float)framework.UpdateDelta.TotalSeconds, aloftNow, steps,
            config.FootIkWalk, config.FootIkScreen);
        var cutFeetOn = config.Enabled && config.FootIkCut && state == "Cutscene" && !Conditions[ConditionFlag.BetweenAreas]
            && !Conditions[ConditionFlag.BetweenAreas51] && !Client.IsGPosing && Gm(GameFeature.FootIk);
        PartTimes.At("feet.CutFrame");
        feet.CutFrame(Interop, Scanner, cutFeetOn,
            !(config.Enabled && config.FootIkCut) ? "Off: the cutscenes' own feet." : !Gm(GameFeature.FootIk) ? selfTest.Off(GameFeature.FootIk)
                : "Waiting: only in cutscenes (not in gameplay, GPose or loading screens).",
            cutCounter, haveSnapshot && current.HasLens, current.CameraOrigin, current.CameraLookAt, current.FoV, current.AspectRatio,
            config.FootIkCutChars, config.FootIkCutMax, config.FootIkCutResetAtCuts);
        PartTimes.At("worldGround.Frame");
        worldGround.Frame((worldGroundOn && (feetOn || cutFeetOn)) || feet.PredictionWorld, state != "Not logged in" && state != "Loading" && !fadeHeld, ZoneNow, feet.GroundPoints, Data);
        sun.BuildVerified = Gm(GameFeature.SunRead);
        sunAngle.BuildVerified = Gm(GameFeature.SunRead);
        sunAngle.Enabled = LwOn && config.TrueSunAngle && !sunAngleBroken && state != "Not logged in" && state != "Loading";
        sunAngle.MinElevationDegrees = config.SunMinElevation;
        sunAngle.LiftOn = LwOn && config.OvercastSunHigher && !sunAngleBroken && !overcastBroken && state != "Not logged in" && state != "Loading";
        sunAngle.Lift = sunAngle.LiftOn ? ovSunLift : 0f;
        sunAngle.NightLift = sunAngle.LiftOn && config.OvercastByWeather && config.OvercastMoon ? ovSunLift : 0f;
        sunAngle.Amount = config.SunAngleAmount;
        sunAngle.SmoothTransitions = LwOn && config.SmoothDawnDusk && state != "Not logged in" && state != "Loading";
        sunAngle.TransitionMinutes = config.DawnDuskMinutes;
        sunAngle.Smooth = LwOn && config.SmoothSun && !sunAngleBroken && state != "Not logged in" && state != "Loading";
        PartTimes.At("sunAngle.Apply");
        try { sunAngle.Apply(); }
        catch (Exception ex)
        {
            if (!sunAngleBroken) Log.Error(ex, "Lightwarden: true sun angle failed; it's off for this session.");
            sunAngleBroken = true;
        }
        lighting.BuildVerified = Gm(GameFeature.Lighting);
        var lightingOn = LwOn && state != "Not logged in" && state != "Loading";
        PartTimes.At("UpdateOvercast");
        try { UpdateOvercast(lightingOn); }
        catch (Exception ex)
        {
            if (!overcastBroken) Log.Error(ex, "Lightwarden: the overcast light's readings failed; off for this session.");
            overcastBroken = true; ovShadow = ovSun = ovSky = ovBounce = ovAoRadius = ovAoAmount = ovShafts = 1f;
            ovMoon = 1f;
            ovPoolOn = false; ovPoolAmount = ovPoolSoft = 0f;
            ovSunLift = 0f;
            ovRoofFill = ovRoofHaze = ovReflRough = 0f;
        }
        PartTimes.At("UpdateClouds");
        try { UpdateClouds(); }
        catch (Exception ex)
        {
            if (!cloudsBroken) Log.Error(ex, "Lightwarden: volumetric clouds failed; off for this session.");
            cloudsBroken = true;
            try { atmos.PublishClouds(false, false, false, false, 0f, 1500f, 1500f, 0f, 0f, 1f, 1f, 1f, 30000f, 64); } catch { }
        }
        PartTimes.At("StepWeatherFx");
        try { StepWeatherFx(lightingOn); }
        catch (Exception ex)
        {
            if (!weatherFxBroken) Log.Error(ex, "Lightwarden: the weather effects failed; off for this session.");
            weatherFxBroken = true;
        }
        PartTimes.At("CloudCoverFrame");
        try { CloudCoverFrame(); }
        catch (Exception ex) { if (!cloudCoverBroken) Log.Error(ex, "Lightwarden: reading the game's own cloud cover failed; off for this session."); cloudCoverBroken = true; }
        PartTimes.At("CharaBudgetFrame");
        try { CharaBudgetFrame(); }
        catch (Exception ex) { if (!charaBudgetBroken) Log.Error(ex, "Lightwarden: the character budget's frame failed."); charaBudgetBroken = true; }
        PartTimes.At("FogFluidFrame");
        try { FogFluidFrame(); }
        catch (Exception ex)
        {
            if (!fogFluidBroken) Log.Error(ex, "Lightwarden: the mist's fluid failed; the mist as before for this session.");
            fogFluidBroken = true;
            try { atmos.PublishFogFluid(false, false, false, false, false, 1f, 15f, 0f, System.Numerics.Vector3.Zero, ReadOnlySpan<AtmosBridge.FluidDisc>.Empty, 0u); } catch { }
        }
        PartTimes.At("SparkleFrame");
        try { SparkleFrame(); }
        catch (Exception ex)
        {
            if (!sparkleBroken) Log.Error(ex, "Lightwarden: sparkle on snow and sand / steps in the puddles failed; both off for this session.");
            sparkleBroken = true;
            try { atmos.PublishSparkle(false, false, false, false, false, 1f, 0.5f, 1f, 1f, false, System.Numerics.Vector3.Zero, ReadOnlySpan<AtmosBridge.StepSent>.Empty); } catch { }
        }
        PartTimes.At("TracksFrame");
        try { TracksFrame(); }
        catch (Exception ex)
        {
            if (!tracksBroken) Log.Error(ex, "Lightwarden: footprints in snow and sand failed; off for this session.");
            tracksBroken = true;
            try { stepHook?.Set(false, false, false); tracksPage.Publish(false, false, 60f, System.Numerics.Vector3.Zero, 0u, tracksNew); } catch { }
        }
        PartTimes.At("atmos.PublishWeatherLayers");
        try
        {
            config.WeatherLayersHidden ??= new List<ulong>();
            atmos.PublishWeatherLayers(LwOn && config.WeatherLayers && AddonMinorNow >= WeatherLayersAddonMinor, config.WeatherLayersHidden,
                WindFlags());
        }
        catch { }
        lighting.Enabled = lightingOn && config.LightingTweaks;
        nightNow = config.DayNight ? sunAngle.NightAmount : 0f;
        PartTimes.At("UpdateArea");
        UpdateArea(lightingOn);
        threeNight = nightNow;
        PartTimes.At("ThreeNight");
        try { threeNight = ThreeNight(lightingOn); }
        catch (Exception ex) { if (!followBroken) Log.Error(ex, "Lightwarden: Follow the light failed; the sun's height for this session."); followBroken = true; }
        lighting.AmbientStrengthScale = Lerp(config.AmbientStrength, config.AmbientStrengthNight, threeNight);
        lighting.MoonlightScale = config.Moonlight * areaMoonNow;
        lighting.SunlightScale = areaSunNow;
        lighting.WeatherSunScale = ovSun;
        lighting.WeatherMoonScale = ovMoon;
        lighting.TestSunMoonOff = LwOn && testSunMoonOff;
        lighting.TestFillOff = LwOn && testFillOff;
        worldAmbientNow = Lerp(config.WorldAmbient, config.WorldAmbientNight, threeNight);
        camLightNow = Lerp(config.CameraLight, config.CameraLightNight, threeNight);
        if (HouseShadeOn && config.DayNight)
            camLightNow = Lerp(camLightNow, Math.Min(camLightNow, config.CameraLightNight), HouseShadeK);
        faintGlowNow = Lerp(config.FaintGlow, config.FaintGlowNight, threeNight);
        lighting.ShadowCoolness = config.ShadowCoolness;
        lighting.Smooth = config.SmoothLighting;
        lighting.SmoothSeconds = config.SmoothLightingSeconds;
        lighting.DawnDuskScale = sunAngle.LightScale;
        lampSize.ByShare = config.LampMapByShare;
        PartTimes.At("lampSize.Set");
        lampSize.Set(config.Enabled && config.LampGameMaps, config.LampGameMapScale, config.LampLiftGposeCap,
            config.Enabled ? config.LampMapNearest : 0, haveSnapshot ? current.CameraOrigin : Vector3.Zero,
            Math.Clamp(config.LampGameMapBudget, LampMapBudgetMin, LampMapBudgetMax));
        PartTimes.At("UpdateShadowMaps");
        if (!shadowMapsBroken)
        {
            try { UpdateShadowMaps(); }
            catch (Exception ex) { shadowMapsBroken = true; Log.Error(ex, "Lightwarden: shadow map sizes failed; that step is off for this session."); }
        }
        if (capsuleSceneFrames > 0) { capsuleSceneFrames = 0; capsuleUpdatesWithout = 0; }
        else if (++capsuleUpdatesWithout >= 3) PublishCapsules(false);
        if (state == "Not logged in" || state == "Loading") sun.Clear();
        else if (sunReadoutShown
                 || StaticVeil > 0f
                 || (config.Enabled && config.LensFlare)
                 || (config.Enabled && config.Clouds && config.CloudsMoon)
                 || (config.Enabled && config.SceneryFxLit) || MotesAsked) { sun.Update(); sunReadThisUpdate = true; }
        sunReadoutShown = false;
        PartTimes.At("UpdateSceneLights");
        UpdateSceneLights();
        var sunSent = sunReadThisUpdate;
        sunReadThisUpdate = false;
        PartTimes.At("bridge.Publish");
        bridge?.Publish(mode, dofOn, authored, current.P.FocusDistance, current.P.FNumber, current.P.NearBlurRate,
            current.HasLens ? current.FoV : 0, current.HasLens ? current.AspectRatio : 0, current.HasLens ? current.NearPlane : 0,
            speaker.Found, speaker.ScreenUv.X, speaker.ScreenUv.Y, cutCounter, speaker.ViewDepth,
            sunSent && sun.Valid, sunSent ? sun.ViewToLight : default, sunSent && sun.Valid ? sun.WorldToLight.Y : 0f,
            sunSent ? sun.SkyView : default);
        PartTimes.At("wfOn");
        try
        {
            var wfOn = LwOn && config.SceneryFxLit && config.Fog && config.FogEffects && state != "Not logged in" && state != "Loading";
            var shaftsOn = LwOn && config.Fog && config.FogLamps && (
                config.FogSpellLight && AddonSpells)
                && state != "Not logged in" && state != "Loading";
            var camOk = haveSnapshot && current.HasLens;
            var fwd = camOk ? current.CameraLookAt - current.CameraOrigin : Vector3.UnitZ;
            if (camOk) sceneryFx.Update(wfOn || shaftsOn, current.CameraOrigin, fwd, current.FoV, current.AspectRatio, sceneryFxCapture);
            else if (!(wfOn || shaftsOn)) sceneryFx.Update(false, Vector3.Zero, Vector3.UnitZ, 1f, 1f, false);
            sceneryFxCapture = false;
            var sunNow = SceneryFxSunDay * Math.Clamp(sun.LightIntensity / 1.96f, 0f, 1.5f);
            bridge?.PublishSceneryFx(wfOn && camOk && !sceneryFx.Broken, config.SceneryFxView, config.SceneryFxCompare, config.SceneryFxStrength,
                SceneryFxAmbient * worldAmbientNow, SceneryFxSunDay + SceneryFxAmbient * config.WorldAmbient, float.IsFinite(sunNow) ? sunNow : 0f,
                SceneryFxReach, sceneryFx.Origin, (wfOn || shaftsOn) && camOk && !sceneryFx.Broken ? sceneryFx.Spheres : Array.Empty<Vector4>());
        }
        catch (Exception ex) { Log.Error(ex, "Lightwarden: waterfalls and fountains (1.76 WF) failed this frame."); }

        PartTimes.At("UpdateSkyEpoch");
        UpdateSkyEpoch();
        PartTimes.At("UpdateTravel");
        UpdateTravel();
        PartTimes.At("UpdateWet");
        UpdateWet();
        var (pcf, search) = SoftShadowTaps(config.SoftShadowQuality);
        PartTimes.At("NoiseFlags");
        if (bridge != null) bridge.NoiseFlags = NoiseFlags(config);
        PartTimes.At("ContactShareOf");
        if (bridge != null) { bridge.OvFill = ovRoofFill; bridge.OvHaze = ovRoofHaze; bridge.OvRough = ovReflRough; }
        if (bridge != null)
        {
            bridge.ContactShare = ContactShareOf(config.SunContactShadows, config.SunContactByDistance, config.SunContactShare);
            bridge.LampContactShare = ContactShareOf(config.LampContact, config.LampContactByDistance, config.LampContactShare);
        }
        var afPub = (Valid: director.Valid, Focus: director.Focus, F: director.FNumber, Uv: afUv, Shot: (uint)director.Shot);
        PartTimes.At("FlarePhysToBridge");
        FlarePhysToBridge();
        PartTimes.At("Round");
        if (bridge != null)
            bridge.SceneFlags = (LwOn && (config.FollowSceneSize || SizeHeld) ? 1u : 0u)
                              | (GameOwnNow || FxRests ? 8u : 0u)
                              | (LwOn && config.SteadyLights ? 2u : 0u)
                              | ((uint)Math.Clamp((int)MathF.Round(Math.Clamp(config.SteadyLightsStrength, 0f, 1f) * 255f), 0, 255) << 8)
                              | ((uint)Math.Clamp((int)MathF.Round(config.SteadyLightsFrom), 1, 255) << 16)
                              | (LwOn && config.LongerHistory ? 4u : 0u)
                              | ((uint)Math.Clamp((int)MathF.Round(Math.Clamp(config.LongerHistoryStrength, 0f, 1f) * 255f), 0, 255) << 24);
        PartTimes.At("sceneOk");
        if (bridge != null)
        {
            var sceneOk = LwOn && envHook.Installed && !envHook.LightingFailed;
            var fillOk = sceneOk && config.SkinFollowsFill;
            var f = fillOk ? lighting.SceneFill : float.NaN;
            if (float.IsFinite(f) && Math.Abs(f - 1f) < 0.01f) f = 1f;
            bridge.CharFill = float.IsFinite(f) ? Math.Clamp(f, 0f, 4f) : -1f;
            bridge.SceneAmbient = (fillOk || (sceneOk && HouseShadeOn)) && float.IsFinite(lighting.SceneAmbient) ? lighting.SceneAmbient : 0f;
            bridge.ShineScale = ShineNow();
            bridge.EyeEmissive = EyeEmissiveNow();
        }
        PartTimes.At("sceneLights.FadeList");
        var fading = sceneLightsBroken ? 0 : sceneLights.FadeList(lampFades);
        PartTimes.At("bridge.PublishShadows");
        bridge?.PublishShadows(enabled: LwOn && config.SoftShadows, softness: ovShadow != 1f ? Math.Clamp(config.SoftShadowSize * ovShadow, 0f, 10f) : config.SoftShadowSize, sharpest: config.SoftShadowSharpest,
            maxCaster: config.SoftShadowMaxDistance, pcfTaps: pcf, searchTaps: search,
            compare: config.SoftShadowCompare, temporal: config.SoftShadowTemporal, slopeBias: config.SoftShadowSlopeBias, constBiasMetres: config.SoftShadowBiasMm / 1000f,
            casterBias: LwOn ? config.SoftShadowCasterBias : 1f,
            contact: config.SunContactShadows, contactLength: config.SunContactLength, contactStrength: config.SunContactStrength, contactThickness: config.SunContactThickness,
            contactMaxDistance: config.SunContactMaxDistance,
            ao: LwOn && config.Ao, aoRadius: ovAoRadius != 1f ? Math.Clamp(config.AoRadius * ovAoRadius, 0.05f, 10f) : config.AoRadius,
            aoAmount: ovAoAmount != 1f ? Math.Clamp(config.AoAmount * ovAoAmount, 0f, 4f) : config.AoAmount, aoThickness: config.AoThickness, aoFade: config.AoFade,
            aoQuality: config.AoQuality, aoMode: config.AoMode, aoFilter: config.AoFilter,
            gi: LwOn && config.Gi && !testGiOff && sceneView != 4, giIntensity: ovBounce != 1f ? Math.Clamp(config.GiIntensity * ovBounce, 0f, 8f) : config.GiIntensity,
            giRadius: config.GiLamps && config.GiLampsBounce && config.GiLampsBounceNear && LampsBounceDrawn()
                ? Math.Min(config.GiRadius, 1f) : config.GiRadius,
            giThickness: config.GiThickness,
            giQuality: config.GiQuality, giDebug: config.GiDebugGlow ? 2u : config.GiDebug ? 1u : 0u, giBounce: config.GiBounce,
            refl: LwOn && config.Refl && !testReflOff, reflIntensity: config.ReflIntensity, reflQuality: config.ReflQuality, reflDebug: config.ReflDebug,
            reflThickness: config.ReflThickness, reflMaxRough: config.ReflMaxRough, giSky: config.GiSky, aoGame: config.AoGame, aoCrease: config.AoCrease,
            casterWorld: LwOn ? config.SoftShadowCasterBiasWorld : 1f, reflWater: LwOn && config.ReflWater, waterRough: config.WaterRough,
            waterSharp: config.WaterSharp, waterRipple: config.WaterRipple,
            skin: LwOn && config.Skin, skinQuality: config.SkinQuality, skinSoftness: config.SkinSoftness, skinCompare: config.SkinCompare,
            worldAmbient: WorldAmbientSent(), giEffects: config.GiEffects,
            giGlow: config.GiGlow, giFalloff: config.GiFalloff, waterHaze: config.WaterHaze * FogAll,
            sceneDebug: LwOn ? (uint)(sceneView == 5 && AddonMinorNow < AoSmoothAddonMinor ? 0 : Math.Clamp(sceneView, 0, 5)) : 0u,
            giGlowShadows: config.GiGlowShadows, giGlowSoft: config.GiGlowShadowSoft, giGlowThick: config.GiGlowShadowThick, giGlowMinHeight: config.GiGlowShadowMinHeight,
            waterSky: config.WaterSky ? config.WaterSkyBrightness : 0f,
            fakeSpec: FakeSpecularNow(), lampMode: LampDrawMode(),
            lampSize: config.SoftLampShadows ? Math.Clamp(config.LampSize, 0f, 0.5f) : 0f, lampQuality: Math.Clamp(config.LampQuality, 0, 3),
            lampTemporal: config.SoftShadowTemporal,
            lampWidest: 10f, lampFades: lampFades, lampFadeCount: fading,
            lampSharp: config.SoftLampShadows ? Math.Clamp(config.LampSharpest, 0f, 4f) : 0f, lampMirror: Math.Clamp(config.LampSharperMaps, 0, 4),
            lampContact: config.LampContact, lampContactLength: config.LampContactLength, lampContactStrength: config.LampContactStrength,
            lampContactThickness: config.LampContactThickness,
            lampContactMax: config.LampContactMaxDistance, lampProbe: LwOn && config.LampShadows && config.LampShadowKind == 0 && config.LampFixtureAuto,
            lampFixFlags: AddonMinorNow >= Dec20FixAddon
                ? (config.LampMaskOnce ? 1u : 0u) | (config.LampWallLight ? 2u | (lampWallCompare ? 4u : 0u) : 0u) : 0u,
            capsuleFlags: (CapsulesOn ? 1u : 0u) | (CapsulesOn && config.CapsuleOnly ? 2u : 0u), capsuleStrength: config.CapsuleStrength, capsuleChars: config.CapsuleOnCharacters,
            capsuleReach: config.CapsuleReach,
            transFlags: (LwOn && config.SkinTransmission ? 1u : 0u)
                | (LwOn && (config.SkinTransmission || config.HairTransmission) && config.SkinTransmissionTest ? 2u : 0u),
            transStrength: config.SkinTransmissionStrength, transReach: config.SkinTransmissionReach, charaLiftMm: LwOn ? config.SoftShadowCharaLift : 0f,
            transLampFlags: (LwOn && config.SkinTransmissionLamps ? 1u : 0u) | (LwOn && config.SkinTransmissionLamps && transLampsCompare ? 2u : 0u)
                | (LwOn && config.SkinTransmissionLights && AddonMinorNow >= TransLightsAddonMinor
                    ? 4u | (transLightsCompare ? 8u : 0u) | ((uint)Math.Clamp(config.SkinTransmissionLightsMax, 1, 8) << 4) : 0u),
            transLampStrength: config.SkinTransmissionLampsStrength,
            hairFlags: (LwOn && config.HairTransmission ? 1u : 0u) | (LwOn && config.HairEdgesMatch ? 2u : 0u)
                | (LwOn && config.HairEdgesInDepth ? 4u : 0u)
                | (LwOn && config.HairEdgesInDepth && config.HairEdgesSource ? 8u : 0u)
                | (LwOn && config.HairEdgesMatch && config.HairTipsShadow ? 16u : 0u)
                | (LwOn && config.HairEdgesMatch && config.HairTipsShadow && hairTipsCompare ? 32u : 0u)
                | (LwOn && config.HairEdgesMatch && config.HairEdgesSmooth ? 64u | (hairEdgesSmoothCompare ? 128u : 0u) : 0u)
                | (LwOn && config.HairEdgesMatch && config.HairLendFilter ? 2048u | (hairLendFilterCompare ? 4096u : 0u) : 0u)
                | (ShowRefinements && LwOn && config.HairEdgesMatch && hairEvenGiTest ? 8192u : 0u)
                | (LwOn && config.HairEdgesMatch && config.HairClothLend && AddonMinorNow >= FogClothAddon
                    ? 16384u : 0u)
                | (LwOn && config.HairEdgesInDepth && config.HairEdgesSource && config.SheerGearMotion
                    && AddonMinorNow >= Dec20FixAddon ? 32768u : 0u)
                | (LwOn && config.DepthNoJitter ? 256u : 0u) | (LwOn && config.DepthNoJitter && depthNoJitterCompare ? 512u : 0u)
                | ((uint)Math.Clamp((int)MathF.Round((Math.Clamp(float.IsFinite(config.DepthNoJitterAmount) ? config.DepthNoJitterAmount : 1f,
                    -1.5f, 1.5f) + 2f) * 50f), 0, 255) << 16)
                | (LwOn && config.DepthNoJitter && config.DepthFollowPicture ? 1024u : 0u)
                | ((uint)Math.Clamp((int)MathF.Round(Math.Clamp(float.IsFinite(config.DepthFollowMargin) ? config.DepthFollowMargin : 0.15f,
                    0.02f, 0.5f) / 0.5f * 255f), 0, 255) << 24),
            hairStrength: config.HairTransmissionStrength, hairReachCm: config.HairTransmissionReach, hairSpread: config.HairTransmissionSpread,
            hairDepthCoverage: config.HairEdgesDepthCoverage,
            flareFlags: (LwOn && config.LensFlare ? 1u : 0u) | (LwOn && config.LensHideGameFlare ? 2u : 0u)
                | (config.LensInReshade ? 4u : 0u) | (config.LensTest && !config.LensInReshade ? 8u : 0u),
            gameGlare: LwOn ? config.GameGlare : 1f,
            flareStrength: config.LensStrength, flareThreshold: config.LensThreshold, flareGhosts: config.LensGhosts, flareHalo: config.LensHalo,
            flareSoftness: config.LensSoftness, flareColour: config.LensColour, flareFringe: config.LensFringe,
            flareOval: config.LensOval, flareStreak: config.LensStreak, flareStreakLength: config.LensStreakLength, flareStreakColour: config.LensStreakColour,
            flareSun: config.LensSun, flareOther: config.LensOther, flareFavour: config.LensFavour, flareLimit: config.LensCrowd,
            flareSunOn: sun.SunInFront, flareSunOnly: config.LensSunOnlyGhosts, flareSunU: sun.SunUv.X, flareSunV: sun.SunUv.Y,
            postFlags: (config.PostBeforeUi ? 1u : 0u) | (config.PostKeepAlpha ? 2u : 0u) | (config.PostMotion ? 4u : 0u) | (config.PostScene ? 8u : 0u)
                | (config.PostHandOff ? 16u : 0u)
                | (config.FxGlowsRest ? 32u : 0u),
            reflFlags: (config.ReflReuse ? 2u : 0u) | (config.ReflBright ? 4u : 0u) | (config.ReflGear ? 8u : 0u)
                | (config.ReflGear && config.ReflGearOneDraw && config.ReflOlderOneDraw && AddonMinorNow >= OlderOneDrawAddon ? 1u : 0u)
                | (config.ReflFixes ? 16u : 0u) | (config.ReflFixes && config.ReflFixesCompare ? 32u : 0u)
                | (config.ReflFixes && config.ReflProbe ? 64u : 0u)
                | (config.ReflGear && config.ReflGearOneDraw && AddonMinorNow >= GearOneDrawAddonMinor ? 128u : 0u)
                | (config.ReflHistEdges ? 256u : 0u)
                | (config.ReflHistEdges && config.ReflHistMore && AddonMinorNow >= LookStackAddonMinor ? 512u | (reflHistMoreCompare ? 1024u : 0u) : 0u)
                | (config.ReflSteady && AddonMinorNow >= ReflSteadyAddon ? 2048u | (reflSteadyCompare ? 4096u : 0u)
                    | ((uint)Math.Clamp(MathF.Round(config.ReflSteadyStrength * 100f), 0f, 200f) << 13) : 0u)
                | (!PublicBuild && config.ReflRecent && AddonMinorNow >= ReflRecentAddon ? (1u << 21) | (reflRecentCompare ? 1u << 22 : 0u)
                    | ((uint)Math.Clamp(MathF.Round((float.IsFinite(config.ReflRecentStrength) ? config.ReflRecentStrength : 1f) * 100f), 0f, 200f) << 23) : 0u),
            shadowFlags: config.SoftShadowDenoise ? 1u : 0u,
            wetFlags: LwOn && config.Wet ? 1u | (config.WetGameMask && !wetTest && !wetDropsTest ? 2u : 0u) | (config.WetRings ? 4u : 0u) | (wetView ? 8u : 0u)
                | 16u | ((uint)Math.Clamp(MathF.Round(rainLevel * 255f), 0f, 255f) << 8)
                | (config.WetFollowGame ? 64u : 0u)
                | (wetDrops > 0f ? 32u | ((uint)Math.Clamp(MathF.Round(wetDrops * 255f), 1f, 255f) << 16)
                                         | ((uint)Math.Clamp(MathF.Round(Math.Clamp(config.WetStrength, 0f, 1f) * 255f), 0f, 255f) << 24) : 0u) : 0u,
            wetAmount: wetFilm * Math.Clamp(config.WetStrength, 0f, 1f), wetPuddles: config.WetPuddles, wetPuddleSize: config.WetPuddleSize, wetDark: config.WetDarken,
            rippleFlags: RipplesOn ? (1u | (config.RipplesWakes && AddonMinorNow >= RipplesWakesAddonMinor ? 2u : 0u)
                                      | (config.RipplesBow && AddonMinorNow >= RipplesWakesAddonMinor
                                         ? 4u | ((uint)Math.Clamp(MathF.Round((float.IsFinite(config.RipplesBowStrength) ? config.RipplesBowStrength : 1f) * 100f), 0f, 250f) << 8) : 0u)
                                      | (config.RipplesFar && config.RipplesRain && AddonMinorNow >= RipplesFarAddonMinor
                                         ? 8u | ((uint)Math.Clamp(MathF.Round((float.IsFinite(config.RipplesFarStrength) ? config.RipplesFarStrength : 1f) * 100f), 0f, 200f) << 16) : 0u)) : 0u, rippleStrength: config.RipplesStrength, rippleRain: config.RipplesRain ? rainLevel : 0f,
            giFlags: 2u | (config.GiGlowShadowReuse ? 4u : 0u) | (config.GiDepthOnePass ? 0u : 8u)
                | (config.GiMovingHistory && AddonMinorNow >= GiReviewAddonMinor ? 16u : 0u)
                | (config.GiEffectsAfterFog && AddonMinorNow >= FogClothAddon ? 1u << 27 : 0u)
                | (config.GiPeopleApart && AddonMinorNow >= GiPeopleAddon ? 1u << 28 : 0u)
                | (config.GiGlowHistoryFollow && AddonMinorNow >= LookStackAddonMinor ? 32u | (glowHistoryCompare ? 64u : 0u) : 0u)
                | (config.GiFilter2 && AddonMinorNow >= GiFilter2Addon ? 128u | (giFilter2Compare ? 256u : 0u)
                    | ((uint)Math.Clamp(MathF.Round((float.IsFinite(config.GiFilter2Strength) ? config.GiFilter2Strength : 1f) * 100f), 0f, 200f) << 9) : 0u)
                | (!PublicBuild && config.GiFastClamp && AddonMinorNow >= GiFastClampAddon ? (1u << 17) | (giFastClampCompare ? 1u << 18 : 0u)
                    | ((uint)Math.Clamp(MathF.Round((float.IsFinite(config.GiFastClampStrength) ? config.GiFastClampStrength : 1f) * 100f), 0f, 200f) << 19) : 0u),
            aoFlags:
                (rtAoRest ? 1u : 0u) |
                (config.AoTemporal ? 2u : 0u) | (AoSmoothAsked ? 4u | (config.AoSmoothCharaCompare ? 8u : 0u) : 0u)
                | (AoGroundAsked ? 16u | (config.AoSmoothGroundCompare ? 32u : 0u)
                    | ((uint)Math.Clamp((int)MathF.Round(config.AoSmoothGroundAmount * 255f), 1, 255) << 8) : 0u)
                | (AoFoliageShown && AddonMinorNow >= AoFoliageAddon ? 64u
                    | (uint)Math.Clamp((int)MathF.Round((float.IsFinite(config.AoGrass) ? config.AoGrass : 1f) * 100f), 0, 200) << 16
                    | (uint)Math.Clamp((int)MathF.Round((float.IsFinite(config.AoLeaves) ? config.AoLeaves : 1f) * 100f), 0, 200) << 24 : 0u),
            shadowFlags2: (config.SoftShadowExact ? 1u : 0u) | (config.SoftShadowRays ? 2u : 0u) | (config.MicroShadows ? 4u : 0u)
                | (config.SunContactFine && AddonMinorNow >= ShadowReviewAddonMinor ? 8u : 0u)
                | (config.SunEvenEdges && AddonMinorNow >= EvenEdgesAddonMinor
                   ? 16u | ((uint)Math.Clamp(MathF.Round((float.IsFinite(config.SunEvenEdgesStrength) ? config.SunEvenEdgesStrength : 1f) * 100f), 0f, 100f) << 8) : 0u)
                | (config.MicroShadows && config.MicroShadowsAfterDenoise && config.SoftShadowDenoise && AddonMinorNow >= MicroAfterAddonMinor
                   ? 32u | (microAfterCompare ? 64u : 0u)
                     | ((uint)Math.Clamp(MathF.Round((float.IsFinite(config.MicroShadowsAfterStrength) ? config.MicroShadowsAfterStrength : 1f) * 100f), 0f, 100f) << 16)
                   : 0u),
            shadowRays: SoftShadowRayCount(config.SoftShadowQuality).Rays, shadowRaySteps: SoftShadowRayCount(config.SoftShadowQuality).Steps,
            microStrength: config.MicroShadowStrength,
            profFlags: (config.GpuMeter ? 1u : 0u) | (config.CpuMeter ? 2u : 0u) | (config.CpuMeter && SweepRunning ? 4u : 0u) | (window?.IsOpen == true || SweepRunning ? 0u : 8u),
            planarFlags: (LwOn && config.ReflWater && PlanarNow
                ? 1u | ((uint)Math.Clamp(config.PlanarDebug, 0, 3) << 1) | (config.PlanarWater ? 8u : 0u) | (config.PlanarWater && config.PlanarFirst ? 16u : 0u) | (config.PlanarFull ? 32u : 0u)
                     | (config.PlanarSky ? 0u : 128u) | (config.PlanarWater && config.PlanarGlows ? 256u : 0u) : 0u)
                | (LwOn && config.ReflWater && config.WaterSourceView ? 64u : 0u)
                | (LwOn && config.ReflWater && PlanarNow && config.PlanarWater && config.PlanarFillGaps && AddonMinorNow >= PlanarFillAddonMinor ? 512u : 0u)
                | (LwOn && config.ReflWater && PlanarNow && config.PlanarWater && config.PlanarWhereView
                   && AddonMinorNow >= PlanarFillAddonMinor ? 2048u : 0u)
                | (LwOn && config.ReflWater && PlanarNow && config.PlanarWater && config.PlanarFillGaps && config.PlanarMemory
                   && AddonMinorNow >= PlanarMemAddonMinor ? 1024u | (MemSecondsCode(config.PlanarMemorySeconds, AddonMinorNow) << 12) : 0u)
                | (LwOn && config.ReflWater && config.WaterSky && config.WaterSkyMemory && config.FarMemory
                   && AddonMinorNow >= FarMemAddonMinor ? 65536u : 0u)
                | (LwOn && config.ReflWater && PlanarNow && config.PlanarWater && config.PlanarSmooth
                   && AddonMinorNow >= ReflReviewAddonMinor ? 131072u : 0u)
                | (LwOn && config.ReflWater && config.WaterPpr && AddonMinorNow >= PprAddonMinor
                   ? 262144u | ((uint)Math.Clamp(config.WaterPprFill, 0, 7) << 19) : 0u)
                | (LwOn && config.ReflWater && config.WaterSteadySlopes && AddonMinorNow >= PprAddonMinor
                   ? 4194304u | ((uint)Math.Clamp((config.WaterSlopeBlend + 1) / 3, 0, 7) << 23) : 0u)
                | (LwOn && config.ReflWater && PlanarNow && config.PlanarWater && config.PlanarFillGaps && config.PlanarMemory && config.PlanarMemoryMore
                   && AddonMinorNow >= LookStackAddonMinor ? (1u << 26) | (planarMemMoreCompare ? 1u << 27 : 0u) : 0u)
                | (LwOn && config.ReflWater && PlanarNow && config.PlanarWater && config.PlanarLightMore
                   && AddonMinorNow >= LookStackAddonMinor ? (1u << 28) | (planarLightMoreCompare ? 1u << 29 : 0u) : 0u)
                | (config.PlanarMemoryResize && AddonMinorNow >= Dec20FixAddon ? 1u << 30 : 0u),
            waterFlags: (config.WaterSky && config.WaterSkyMemory ? 1u : 0u) | ((skyEpoch & 0xFFu) << 8)
                | (((uint)(travelMetres * 10.0) & 0xFFFFu) << 16),
            afFlags: (afPub.Valid ? 1u : 0u) | (director.CutNow ? 2u : 0u), afFocus: afPub.Focus, afFNumber: afPub.F,
            afU: afPub.Uv.X, afV: afPub.Uv.Y, afShot: afPub.Shot);
        PartTimes.At("FogWeatherNow");
        var fogExtra = FogWeatherNow(out var fogHazeMul);
        PartTimes.At("the fog's settings");
        fogExtra.Glows = config.FogGlows; fogExtra.GlowBright = config.FogGlowBright;
        float keepS = IndoorKeep(4), keepG = IndoorKeep(1), keepWx = IndoorKeep(0);
        var spellsOk = AddonSpells;
        fogExtra.ShaftsStrength2 = spellsOk;
        fogExtra.ShadeView = spellsOk && config.FogShadeView && config.FogLamps && config.FogSpellLight;
        fogExtra.SpellLight = spellsOk && config.FogLamps && config.FogSpellLight;
        fogExtra.SpellLightCompare = config.FogSpellLightCompare; fogExtra.SpellLightView = config.FogSpellLightView;
        fogExtra.SpellLightStrength = config.FogSpellLightStrength;
        fogExtra.SpellLightScale2 = AddonSpells3;
        fogExtra.SpellTest = AddonSpells3 && spellTestUntilMs > Environment.TickCount64;
        fogExtra.SpellPush = config.FogSpellPush && config.FogFluid; fogExtra.SpellPushHeat = config.FogSpellPushHeat;
        fogExtra.SpellPushView = config.FogSpellPushView; fogExtra.SpellPushStrength = config.FogSpellPushStrength;
        fogExtra.SpellPushLog = AddonPush40;
        fogExtra.Transparents = config.FogTransparents;
        fogExtra.Effects = config.FogEffects;
        fogExtra.EffectsLit = config.FogEffectsLit;
        fogExtra.EffectsLamps = config.FogEffectsLamps;
        fogExtra.EffectsShade = config.FogEffectsShade;
        fogExtra.PrecipLit = config.FogPrecip;
        fogExtra.PrecipLamps = config.FogPrecipLamps;
        fogExtra.PrecipShade = config.FogPrecipShade;
        fogExtra.SnowWord = GameSnowWord;
        fogExtra.HistoryClamp = config.FogHistoryClamp; fogExtra.ClampWidth = config.FogClampWidth; fogExtra.MissSamples = config.FogMissSamples;
        fogExtra.JumpTest = config.FogJumpTest; fogExtra.JumpMetres = config.FogJumpMetres; fogExtra.JumpDegrees = config.FogJumpDegrees;
        fogExtra.Smooth = config.FogSmooth; fogExtra.LampBake = config.FogLampBake;
        fogExtra.SmokeLit = config.FogSmokeLit; fogExtra.SmokeView = config.FogSmokeLit && config.FogSmokeView;
        fogExtra.SmokeLamps = config.FogSmokeLamps; fogExtra.SmokeShade = config.FogSmokeShade;
        fogExtra.SmokeOwn = 1f + (Math.Clamp(config.FogSmokeOwnNight, 0f, 1f) - 1f) * Math.Clamp(sunAngle.NightAmount, 0f, 1f);
        if (!ReferenceEquals(fogSmokeDenyText, config.FogSmokeDeny)) { fogSmokeDenyText = config.FogSmokeDeny; fogSmokeDeny = ParseCrcList(config.FogSmokeDeny); }
        if (!ReferenceEquals(fogSmokeAllowText, config.FogSmokeAllow)) { fogSmokeAllowText = config.FogSmokeAllow; fogSmokeAllow = ParseCrcList(config.FogSmokeAllow); }
        fogExtra.SmokeDeny = fogSmokeDeny; fogExtra.SmokeAllow = fogSmokeAllow;
        fogExtra.GlowFade = config.FogGlowFade; fogExtra.GlowStrength = config.FogGlowStrength; fogExtra.DustFog = config.FogDustFog;
        fogExtra.GlowShape = LwOn && config.FogGlowShape && AddonMinorNow >= ReflSteadyAddon; fogExtra.GlowShapeCompare = fogGlowShapeCompare;
        fogExtra.GlowShapeTight = config.FogGlowShapeTight; fogExtra.GlowShapeBright = config.FogGlowShapeBright;
        fogExtra.SmokeSelf = config.FogEffectsLit && config.FogSmokeSelf; fogExtra.SmokeSelfStrength = config.FogSmokeSelfStrength;
        if (!ReferenceEquals(fogGlowNeverText, config.FogGlowNever)) { fogGlowNeverText = config.FogGlowNever; fogGlowNever = ParseCrcList(config.FogGlowNever).Take(4).ToArray(); }
        fogExtra.GlowDeny = fogGlowNever;
        fogExtra.ThinSkip = config.FogThinSkip; fogExtra.ThinBelow = config.FogThinBelow / 100f;
        fogExtra.Rolling = config.FogRolling && keepWx > 0f; fogExtra.RollStrength = config.FogRollStrength * keepWx; fogExtra.RollSize = config.FogRollSize; fogExtra.RollSpeed = config.FogRollSpeed;
        fogExtra.Pools = config.FogPools && keepG > 0f; fogExtra.PoolStrength = config.FogPoolStrength * keepG; fogExtra.PoolFill = config.FogPoolFill;
        fogExtra.PoolWater = config.FogPoolWater; fogExtra.PoolReach = config.FogPoolReach;
        PartTimes.At("atmos.PublishFog");
        atmos.PublishFog(LwOn && config.Fog && !IndoorFogOff, config.FogCompare, config.FogDebug, config.FogQuality,
            (ovShafts != 1f && !GodRaysAsked ? Math.Clamp(config.FogShadow * ovShafts, 0f, 1f) : config.FogShadow) * keepS,
            Math.Max(Math.Clamp(config.FogHaze * fogHazeMul, 0f, 100f) * keepS, IndoorRoomHazeNow), config.FogHazeBright, config.FogHazeG, config.FogHazeAmbient, config.FogReach, config.FogHistory,
            config.FogLamps, config.FogLampShadows, config.FogLampBright, config.FogLampG, config.FogLampNear, fogExtra);
        {
            var pd = 0f;
            try
            {
                if (LwOn && config.Fog && config.FogPools && IndoorKeep(1) > 0f && haveSnapshot && current.HasLens && Objects[0] is { } pl)
                {
                    var f = current.CameraLookAt - current.CameraOrigin;
                    if (f.LengthSquared() > 1e-6f)
                    {
                        f = Vector3.Normalize(f);
                        var to = pl.Position + new Vector3(0f, 1.5f, 0f) - current.CameraOrigin;
                        var along = Vector3.Dot(to, f);
                        if (float.IsFinite(along) && along > 0.5f && along < 100f && (to - f * along).Length() < 3f) pd = along;
                    }
                }
            }
            catch (Exception) { pd = 0f; }
            atmos.PublishMistPlayer(pd);
        }
        PartTimes.At("tick");
        if (!shelterBroken)
        {
            try
            {
                var tick = Environment.TickCount64;
                var world = haveSnapshot && Client.IsLoggedIn && state != "Loading" && state != "Not logged in";
                uint want = 0u, now = 0u;
                if (MovementWantsRooms) { want |= Shelter.UseRooms; now |= Shelter.UseRooms; }
                if (LwOn)
                {
                    if (config.Snow && config.SnowRoofs && config.SnowRoofKnown) want |= Shelter.UseRoofs;
                    if (config.Snow && config.SnowNotUnderWater) want |= Shelter.UseWaterSnow;
                    if (config.Wet && (config.WetPuddles > 0f || config.WetFirstDrops) && config.WetNotUnderWater) want |= Shelter.UseWaterPuddles;
                    if (config.IndoorHalls && OutdoorAirChoice(SettingsZoneNow()) != 2)
                    {
                        if (config.Fog && config.FogWeather && (config.IndoorOutWeather || config.IndoorOutGround)) want |= Shelter.UseRooms;
                        if (DustAsked && config.DustWhen == 0 && config.IndoorOutDust) want |= Shelter.UseDust | Shelter.UseDustRooms;
                        if (weatherFx.InAir) { want |= Shelter.UseRooms | Shelter.UseDustRooms; now |= Shelter.UseRooms | Shelter.UseDustRooms; }
                    }
                    if (snowing || snowTest || snowView || snowLevel > 0f) now |= Shelter.UseRoofs | Shelter.UseWaterSnow;
                    if (wetFilm > 0f || wetDrops > 0f) now |= Shelter.UseWaterPuddles;
                    if (fogW3Mist > 0.1f || fogW3Dens > 1.01f || fogW3Haze > 1.01f) now |= Shelter.UseRooms;
                    if (dustShare > 0.02f) now |= ovReadOk && ovWeather > 0 && DustIsSnow(ovWeather) ? Shelter.UseDust : Shelter.UseDustRooms;
                }
                var uses = 0u;
                for (var i = 0; i < shelterUntil.Length; ++i)
                {
                    if (world && (want & now & (1u << i)) != 0) shelterUntil[i] = tick + 30000;
                    if (tick < shelterUntil[i]) uses |= want & (1u << i);
                }
                shelter.Air(config.IndoorOutWeather ? 1f : 0f, config.IndoorOutGround ? 1f : 0f, Math.Clamp(config.FogHaze, 0f, 100f) * keepS * 0.001f);
                if (world || want == 0 || state == "Loading")
                {
                    var use = zoneMapInfo.TryGetValue(ZoneNow, out var zi) ? zi.Use : uint.MaxValue;
                    var keep = use is not (13 or 14 or uint.MaxValue);
                    shelter.Frame(world ? uses : 0u, ZoneNow, keep, current.CameraOrigin, Data);
                }
            }
            catch (Exception ex)
            {
                shelterBroken = true;
                Log.Error(ex, "Lightwarden: the roofs' map failed; turned off for this session.");
            }
        }
        PartTimes.At("step");
        if (!mistTerrainBroken)
        {
            try
            {
                var mfOn = config.FogPoolsFloors && AddonMinorNow >= MistFloors.AddonMinor && state != "Loading" && state != "Not logged in";
                var mtOn = LwOn && config.Fog && config.FogWeather && config.FogPools && IndoorKeep(0) > 0f && IndoorKeep(1) > 0f && (config.FogPoolsTerrain || mfOn)
                    && AddonMinorNow >= MistTerrain.AddonMinor && haveSnapshot && Client.IsLoggedIn;
                Vector3? mtFeet = null;
                if (mtOn && Objects[0] is { } mtPl) mtFeet = mtPl.Position;
                mistFeet = mtFeet;
                mistFloors.Second = config.FogPoolsFloorsSecond;
                mistTerrain.Frame(mtOn, ZoneNow, mtOn ? current.CameraOrigin : default, mtFeet, Data, mtOn && mfOn ? mistFloors : null);
            }
            catch (Exception ex) { mistTerrainBroken = true; Log.Error(ex, "Lightwarden: the mist's terrain failed; turned off."); }
        }
        {
            var fs = atmos.FogFixStatus;
            if ((fs & 3u) == 3u)
            {
                fogLastDrop = (fs & 4u) != 0 ? "a camera cut" : (fs & 8u) != 0 ? "a new zone, a loading screen or a time jump"
                    : "a pause in the fog (or a change of its quality or reach)";
                fogLastDropTick = Environment.TickCount64;
            }
        }
        PartTimes.At("GposeFocusNow");
        try
        {
            var gposeFocus = GposeFocusNow();
            atmos.HdrOn = config.Enabled && config.HdrOutput && AddonMinorNow >= HdrAddonMinor;
            atmos.HdrPeak = config.HdrPeakNits; atmos.HdrPaper = MathF.Min(config.HdrPaperNits, config.HdrPeakNits);
            atmos.HdrUiOn = atmos.HdrOn && config.HdrUiPaper && AddonMinorNow >= HdrUiAddonMinor;
            atmos.HdrUiBright = config.HdrUiBrightness;
            atmos.HdrPq = atmos.HdrOn && config.HdrFinerDark && AddonMinorNow >= HdrPqAddonMinor;
            atmos.HdrDeep = config.HdrDeepBackBuffer && AddonMinorNow >= HdrBbAddonMinor;
            atmos.HdrOwn = config.HdrOwn && AddonMinorNow >= HdrOwnAddonMinor && !GameFullScreen();
            Card.Look();
            if ((rtMaster && rtRr || rtMade && MadeKindNow == 0) && NvidiaNetworks && !config.DlssHook) { config.DlssHook = true; MarkConfigChanged(); }
            if (Environment.TickCount64 < dlssAgainUntil) atmos.DlssCtl = 0u;
            else atmos.DlssCtl = DlssCtlWord(config, AddonMinorNow, config.DlssHook && !config.FsrOn && NvidiaNetworks && AddonMinorNow >= CountedFrom, SizeHeld);
            atmos.FsrCtl = FsrCtlWord();
            atmos.FxCeil = FxCeilWord(config, LwOn);
            atmos.FocusPeak = FocusPeakWord(config, FocusPeakNow);
            NotePlayScene();
            try { DlssSizeLiveTick(); DlssJitterTick(); FsrJitterTick(); }
            catch (Exception e) { if (!dlssLiveErrSaid) { dlssLiveErrSaid = true; Log.Error(e, "Lightwarden: the DLSS controls' frame step"); } }
            if (cameraBroken) atmos.PublishCamera(0u, 0u, cameraRig.Epoch, 0f, 1.5f, 0.5f, 2.8f, 180f, 0f, 100f, 0f, gposeFocus);
            else
            {
                var haveReading = atmos.TryReadCamera(out var camReading);
                var toneDrawn = bridge != null && (bridge.ToneStatus & 0xFFu) is 1u or 13u;
                meterKey = haveReading && (camReading.Status & 6u) == 6u && toneDrawn && float.IsFinite(camReading.Key) ? camReading.Key : float.NaN;
                cameraRig.Update(config, state, haveSnapshot && current.HasLens, current.CameraOrigin, current.CameraLookAt, current.FoV,
                    haveReading, camReading, toneDrawn);
                atmos.PublishCamera(cameraRig.Mode, cameraRig.Flags, cameraRig.Epoch, cameraRig.Ev, cameraRig.Adapt, cameraRig.Centre,
                    cameraRig.FNumber, cameraRig.Angle, cameraRig.ShutterSeconds, cameraRig.IsoValue, cameraRig.Noise, gposeFocus);
            }
        }
        catch (Exception ex)
        {
            if (!cameraBroken) Log.Error(ex, "Lightwarden: the camera failed; it's off for this session.");
            cameraBroken = true;
        }
        PartTimes.At("take");
        try
        {
            var take = stackTake; var release = stackRelease;
            stackTake = false; stackRelease = false;
            var stackOn = config.Enabled && (config.Stack || PicSums) && state == "GPose" && !stackBroken && Gm(GameFeature.Stack);
            if (picTake) { take = true; picTake = false; }
            if (picRelease) { release = true; picRelease = false; }
            if (stackBroken) atmos.PublishStack(0u, lensStack.Epoch, 0f, 0f, 0u, 0u);
            else
            {
                var haveStack = atmos.TryReadStack(out var stackRead);
                var hotkey = config.StackHotkey && Keys[VirtualKey.F11] && Keys[VirtualKey.CONTROL] && Keys[VirtualKey.SHIFT];
                var st = lensStack.Update(new LensStack.Input
                {
                    Allowed = stackOn, HaveReading = haveStack, Reading = stackRead, AddonMinor = atmos.AddonMinor,
                    CameraNoDof = !cameraBroken && cameraRig.Mode != 0u && (cameraRig.Flags & 16u) != 0u,
                    TakePressed = take, ReleasePressed = release, Hotkey = hotkey, FramesIndex = config.StackFrames, Smoothing = config.StackSmooth, Even = config.StackEven,
                    Render = RtRenderReady, Closed = PicSums ? !picLens : rtRenderClosed,
                    PicFrames = PicSums ? picFrames : 0, PicPlain = picPlain, ScreenW = picScreen.X, ScreenH = picScreen.Y,
                });
                atmos.PublishStack(st, lensStack.Epoch, lensStack.Focus, lensStack.Share, (uint)lensStack.Frames,
                    (stackOn ? 1u : 0u) | (stackOn && lensStack.Render ? 2u | (lensStack.LensClosed ? 4u : 0u) | (lensStack.Photo ? PicFlags(lensStack.Plain) : 0u) : 0u));
            }
        }
        catch (Exception ex)
        {
            if (!stackBroken) Log.Error(ex, "Lightwarden: the stacked depth of field failed; it's off for this session.");
            stackBroken = true;
            try { lensStack.Halt(); } catch { }
        }
        PartTimes.At("UpdateLensCamera");
        try
        {
            if (!surfacesBroken) UpdateLensCamera();
            var snowOn = LwOn && config.Snow;
            var snowRoofOn = snowOn && config.SnowRoofs;
            var skyRoofOn = LwOn && (ovRoofFill > 0f || ovRoofHaze > 0f);
            var ringOn = config.SnowRoofSteady && (snowRoofOn || (LwOn && (config.SnowFall || config.RainFall)));
            var roofOn = snowRoofOn || skyRoofOn || ringOn || (DustAsked && config.DustWhen == 0);
            roofOk = false;
            if (roofOn && !roofBroken)
            {
                try { roofOk = ReadRoofCamera(); }
                catch (Exception ex) { roofBroken = true; Log.Error(ex, "Lightwarden: reading the game's roof camera failed; snow lies under roofs too for this session."); }
            }
            var roofZoneNow = ZoneNow;
            if (roofZoneNow != roofZone || state == "Loading" || state == "Not logged in") { roofZone = roofZoneNow; roofEpoch++; }
            var camRead = roofOn && haveSnapshot && current.HasLens && Gm(GameFeature.Roof);
            System.Numerics.Vector3? roofCam = camRead ? current.CameraOrigin : null;
            System.Numerics.Vector3? roofLook = camRead ? current.CameraLookAt : null;
            atmos.PublishSurfaces(LwOn && config.SpecAa, config.SpecAaCharacters, Math.Clamp(config.SpecAaStrength, 0f, 4f),
                Math.Clamp(config.SpecAaMax, 0.02f, 0.5f), LwOn ? lensRain : 0f, lensCamUp, lensCamSpeed,
                snowOn ? snowLevel * snowSeen * Math.Clamp(config.SnowStrength, 0f, 1f) : 0f, Math.Clamp(config.SnowWhite, 0.3f, 1f), snowOn && snowView,
                snowRoofOn, roofOk ? roofRows : null, roofCam, roofEpoch, roofLook, skyRoof: skyRoofOn, snowOnWhite: snowOn && config.SnowOnWhite,
                roofSteady: ringOn, roofGapsOpen: true);
            var rst = atmos.SurfacesStatus;
            if ((rst & 8u) != 0) roofSeenEpoch = roofEpoch;
        }
        catch (Exception ex)
        {
            if (!surfacesBroken) Log.Error(ex, "Lightwarden: reading the camera for the lens's rain failed; it's left out for this session.");
            surfacesBroken = true;
            lensCamUp = 0f; lensCamSpeed = 0f;
        }
        PartTimes.At("atmos.PublishLeaves");
        atmos.PublishLeaves(LwOn && config.Leaves, config.LeavesTrees, config.LeavesGrass, config.LeavesTest,
            Math.Clamp(config.LeavesAmount, 0f, 3f) * LeavesFull, config.LeavesReach, config.LeavesLobe);
        PartTimes.At("atmos.PublishLampChara");
        atmos.PublishLampChara(LwOn && config.LampCharaOwn, Math.Clamp(config.LampCharaCaster, 0.05f, 1.5f),
            Math.Clamp(config.SoftShadowCharaLift, 0f, 5f) / 1000f);
        PartTimes.At("atmos.PublishHairSun");
        atmos.PublishHairSun(LwOn && config.HairSoftLight, config.HairSoftLightShare, config.HairSoftLightBrightness, config.HairSoftLightShape,
            LwOn && config.HairSoftShadows, config.HairSoftShadowReach, LwOn && config.HairDepthColour, config.HairDepthColourReach,
            LwOn && config.HairSunCompare, LwOn && config.HairSoftLight && config.HairSunTest,
            LwOn && config.HairOpacity, config.HairOpacityStrength, config.HairOpacityCompare,
            LwOn && config.HairWideSoft && AddonMinorNow >= HairWideAddonMinor ? config.HairWideStart : 0f, config.HairWideDark,
            (uint)Math.Clamp((int)MathF.Round(ShowRefinements && float.IsFinite(config.HairLendRadius) ? config.HairLendRadius : 24f), 1, 48));
        PartTimes.At("PublishFaces");
        PublishFaces();
        uint waveBits = 0u;
        {
            var nowW = DateTime.UtcNow;
            var dtW = waterWavesLast == DateTime.MinValue ? 0f : (float)Math.Clamp((nowW - waterWavesLast).TotalSeconds, 0.0, 10.0);
            waterWavesLast = nowW;
            var snapW = ovZone != waterWavesZone || waterWavesSnap;
            waterWavesZone = ovZone; waterWavesSnap = false;
            waterWaves.Step(ovWeather, ovReadOk && ovWeather > 0, dtW, snapW, config.WaterWavesOf, weatherRamp);
            if (LwOn && config.WaterOwn && AddonMinorNow >= WaterWavesAddonMinor)
            {
                waveBits = (config.WaterWaves ? 256u : 0u) | (config.WaterFineWaves && config.WaterGameWaves < 1f ? 512u : 0u) | (config.WaterGameWavesWind ? 1024u : 0u)
                    | (config.WaterGameWaves < 1f ? 2048u : 0u) | (config.FogOwnWind ? 4096u : 0u) | (config.WaterNoTiles ? 0u : 1u << 31)
                    | (config.WaterTess && config.WaterWaves && AddonMinorNow >= WaterTessAddonMinor ? 8192u : 0u)
                    | (config.WaterTess && config.WaterWaves && config.WaterTessAll && AddonMinorNow >= WaterTessAddonMinor ? 16384u : 0u)
                    | (config.WaterOcean && config.WaterWaves && AddonMinorNow >= WaterOceanAddonMinor ? 32768u : 0u)
                    | (config.WaterOcean && config.WaterWaves && config.WaterRiverOcean && AddonMinorNow >= WaterRiverOceanAddonMinor
                        ? 65536u | ((uint)Math.Clamp((int)MathF.Round((float.IsFinite(config.WaterRiverSize) ? config.WaterRiverSize : 0.5f) * 32f), 1, 127) << 17) : 0u)
                    | (config.WaterWaves && AddonMinorNow >= WaterStage2AddonMinor
                        ? (config.WaterFlow ? 1u << 24 : 0u) | (config.WaterFlow && config.WaterFlowCompare ? 1u << 25 : 0u)
                        | (config.WaterParallax ? 1u << 26 : 0u) | (config.WaterParallax && config.WaterParallaxCompare ? 1u << 27 : 0u)
                        | (config.WaterFlow && config.WaterFlowView ? 1u << 28 : 0u) | (config.WaterParallax && config.WaterParallaxView ? 1u << 29 : 0u)
                        | (config.WaterFlow && config.WaterFlowFoam ? 1u << 30 : 0u) : 0u);
                {
                    var w3 = config.WaterOcean && config.WaterWaves && AddonMinorNow >= WaterW3AddonMinor;
                    atmos.PublishWaterW3(w3 && config.WaterFoam ? config.WaterFoamStrength : 0f, config.WaterFoamAmount, w3 && config.WaterCrestLight ? config.WaterCrestStrength : 0f);
                }
                atmos.PublishWaterWaves(waterWaves.Level, config.WaterWavesHeight, config.WaterWavesChop, config.WaterGameWaves,
                    config.WaterFineStrength, config.FogWindDir, config.WaterTessDensity);
            }
        }
        PartTimes.At("OneWaterFrame");
        OneWaterFrame();
        PartTimes.At("RainFrame");
        try { RainFrame(); } catch (Exception ex) { if (!rainBroken) Log.Error(ex, "Lightwarden: falling rain failed; off for this session."); rainBroken = true; }
        PartTimes.At("SnowFrame");
        try { SnowFrame(); } catch (Exception ex) { if (!snowBroken) Log.Error(ex, "Lightwarden: falling snow failed; off for this session."); snowBroken = true; }
        PartTimes.At("DustFrame");
        try { DustFrame(); }
        catch (Exception ex) { if (!dustBroken) Log.Error(ex, "Lightwarden: sand and snow on the wind failed; off for this session."); dustBroken = true; }
        PartTimes.At("atmos.PublishWaterOwn");
        atmos.PublishWaterOwn(LwOn && config.WaterOwn && !InHouse, config.WaterOwnRipples, config.WaterOwnRippleStrength, config.WaterOwnGlint,
            config.WaterOwnGlintStrength, config.WaterOwnSunDeg, config.WaterOwnRefract, config.WaterOwnDepthMax, config.WaterOwnAbsorb,
            config.WaterOwnClarity, config.WaterOwnCompare, config.WaterOwnCaustics, config.WaterOwnCausticsStrength, config.WaterOwnCausticsDepth,
            config.WaterOwnDiveCaustics, config.WaterOwnDiveStrength, waveBits);
        {
            var cineOn = LwOn && config.WaterOwn && !InHouse && AddonMinorNow >= WaterCineAddonMinor;
            var cf = !cineOn ? 0u : (config.WaterCineShafts ? 1u : 0u) | (config.WaterCineSparkle ? 2u : 0u) | (config.WaterCineDetail ? 4u : 0u)
                | (config.WaterCineColour ? 8u : 0u) | (config.WaterCineCrisp ? 16u : 0u);
            if (cineOn && AddonMinorNow >= UnderwaterAddonMinor)
            {
                var us = float.IsFinite(config.UnderwaterColourStrength) ? Math.Clamp(config.UnderwaterColourStrength, 0f, 4f) : 1f;
                cf |= (config.UnderwaterNoWarp ? 32u : 0u) | (config.UnderwaterColour ? 64u : 0u) | (config.UnderwaterColourCompare ? 128u : 0u)
                    | ((uint)Math.Clamp((int)MathF.Round(us * 32f), 0, 255) << 8);
            }
            if (cineOn && AddonMinorNow >= WaterStage2AddonMinor)
            {
                static uint S32(float v, float hi) => (uint)Math.Clamp((int)MathF.Round((float.IsFinite(v) ? Math.Clamp(v, 0f, hi) : 1f) * 32f), 1, 255);
                cf |= (S32(config.WaterFlowStrength, 3f) << 16) | (S32(config.WaterParallaxStrength, 7.96875f) << 24);
            }
            atmos.PublishWaterCine(cf, config.WaterCineShaftStrength, config.WaterCineShaftReach, config.WaterCineShaftSteps, config.WaterCineShaftWidth,
                config.WaterCineSparkleStrength, config.WaterCineSparkleSize, config.WaterCineDetailStrength, config.WaterCineRichness,
                config.WaterCineClarity, config.WaterCineCrispPower, config.WaterCineFringe);
        }
        {
            var mirrorOn = LwOn && config.ReflWater && PlanarNow;
            var remember = mirrorOn && config.PlanarWater && config.PlanarRemember;
            atmos.PublishMirror((mirrorOn && config.PlanarCull ? 1u : 0u) | (mirrorOn && config.PlanarCull && config.PlanarCullRect ? 2u : 0u)
                | (remember ? 4u : 0u) | (remember && !config.PlanarRememberCount ? 8u : 0u) | (remember && config.PlanarRememberTint ? 16u : 0u)
                | (remember && !config.PlanarRememberCount && config.PlanarRememberFront ? 64u : 0u), ZoneNow,
                (config.WaterSteady ? 0u : 1u) | (config.PlanarHoldPlane ? 0u : 2u) | PlanarSteadyBit | (config.WaterSunSky ? 0u : 4u)
                | (mirrorOn && config.PlanarCull && config.PlanarCullTiny ? 8u : 0u)
                | (config.WaterOcean && config.WaterWaves && config.WaterCrestLight && config.WaterCrestSun && AddonMinorNow >= WaterReviewAddonMinor
                   ? 16u : 0u)
                | (config.WaterWaves && config.WaterTess && config.WaterGameHeaveShare && AddonMinorNow >= WaterHeaveAddonMinor ? 32u : 0u)
                | ((uint)Math.Clamp((int)MathF.Round(float.IsFinite(config.PlanarMinSize) ? config.PlanarMinSize : 0f), 0, 255) << 8)
                | (config.PlanarSliverLetGo ? (uint)Math.Clamp((int)MathF.Round((float.IsFinite(config.PlanarSliverSeconds) ? config.PlanarSliverSeconds : 3f) * 10f), 5, 255) << 24 : 0u)
                | ((uint)Math.Clamp((int)MathF.Round((float.IsFinite(config.WaterFlowFoamStrength) ? Math.Clamp(config.WaterFlowFoamStrength, 0f, 3f) : 1f) * 32f), 1, 96) << 16));
        }
        PartTimes.At("hexPicker.NextCommand");
        hexPicker.NextCommand(out var hexSeq, out var hexCmd);
        PartTimes.At("atmos.PublishPerfGpu");
        atmos.PublishPerfGpu((LwOn && config.GiLamps && config.GiLampsImportance ? 1u : 0u)
            | (LwOn && config.GiEffectsHalfRate ? 4u : 0u) | (config.LogDetails ? 8u : 0u)
            | (HouseShadeOn ? 16u | (uint)MathF.Round(HouseShadeK * 255f) << 8 : 0u), config.GiLampsImportanceK, config.GiLampsImportanceFade,
            PomFlagsOf(LwOn, config.PomRefine, config.PomRefineSteps, config.PomFullSteps, AddonMinorNow)
            | HexFlagsOf(LwOn, config.HexTiling, config.HexTilingSharpness, config.HexTilingEase, config.HexTilingAuto, AddonMinorNow),
            hexPicker.SheetReq, hexSeq, hexCmd,
            HouseShadeOn ? LampBake.PlayerFeet() : null);
        PartTimes.At("atmos.PublishLampBake");
        atmos.PublishLampBake(config.Enabled && (config.LampBake || config.GiLamps || lampBake.WorldRound) && !lampBakeBroken && lampBake.Published, config.LampBakeSoft,
            config.LampBakeView, config.LampBakeCompare, lampBake.Seq, lampBake.Slot, ZoneNow,
            config.LampBakeFace, LampBake.MaxCubes, config.Enabled ? config.LampSoftNearest : 0, config.LampBakeBias,
            AddonMinorNow >= LampBake.PoolAddonMinor ? GiLampsFaceOf(config.GiLampsFace) : 0,
            config.LampBakeCloser && AddonMinorNow >= LookStackAddonMinor ? config.LampBakeCloserStrength : 0f, lampCloserCompare,
            inData: lampBake.PublishedInData);
        {
            var giNight = config.GiLampsNight && nightDimHere ? Math.Clamp(sunAngle.NightAmount, 0f, 1f) : 1f;
            var camOk = haveSnapshot && reader.Available;
            var gx = new AtmosBridge.GiExtra
            {
                Bounce = config.GiLampsBounce, BounceView = config.GiLampsBounceView, BounceCompare = config.GiLampsBounceCompare, CamOk = camOk,
                BounceStrength = config.GiLampsBounceStrength, Probes = config.GiLampsBounceProbes, Rays = config.GiLampsBounceRays,
                Spacing = config.GiLampsBounceSpacing, Reach = 24f, Hysteresis = config.GiLampsBounceHysteresis, More = config.GiLampsBounceMore,
                Cam = camOk ? current.CameraOrigin : Vector3.Zero,
                Chara = config.GiLampsChara, CharaThickness = config.GiLampsCharaThickness, CharaReach = config.GiLampsCharaReach,
                CharaSoft = config.GiLampsCharaSoft && AddonMinorNow >= CharaSoftAddonMinor && !testCharaShadowOld,
                CharaEven = config.GiLampsCharaEven && AddonMinorNow >= CharaSoftAddonMinor && !testCharaShadowOld,
                Highlights = config.GiLampsHighlights, HighlightStrength = config.GiLampsHighlightStrength,
                Semi = config.GiLampsSemi,
                SemiNow = config.GiLampsSemi && config.GiLampsSemiNow && AddonMinorNow >= Step7bAddonMinor,
                Half = config.GiLampsHalf && AddonMinorNow >= LampsHalfAddonMinor, HalfCompare = config.GiLampsHalfCompare,
                Crisp = config.GiLampsHighlights && config.GiLampsCrisp && AddonMinorNow >= GiReviewAddonMinor,
                BounceSqrt = config.GiLampsBounceSqrt && AddonMinorNow >= GiReviewAddonMinor,
                T7Flags = AddonMinorNow < Step7cAddonMinor || !LwOn ? 0u
                    : (config.ContactRealThickness && !testThicknessOld
                        ? 1u | (config.GiLampsCharaRealThickness ? 2u : 0u)
                            | (config.ContactRealHalf && AddonMinorNow >= RealHalfAddonMinor ? 4u : 0u) : 0u),
                T7Least = Math.Clamp(config.ContactRealLeast, 0.1f, 5f) * 0.01f,
                AeStrength = LwOn && AddonMinorNow >= GlareAddonMinor ? config.AetheryteGlow : 1f,
                Aetherytes = aetherytes,
                AeCount = LwOn && config.AetheryteGlow < 0.9995f
                    ? FindAetherytes(camOk ? current.CameraOrigin : (Vector3?)null, camOk ? current.CameraLookAt : (Vector3?)null, camOk ? current.FoV : 0f,
                                     camOk ? current.AspectRatio : 0f) : 0,
                AeHeight = AetheryteHeight,
                AeOldWay = !config.AetheryteOwnOnly && AeOwnKnown(),
                LmFlags = AddonMinorNow >= LampMapAddonMinor && LwOn && config.GiLamps && config.GiLampsChara && config.GiLampsCharaMaps
                    ? 1u | (config.GiLampsCharaMapCompare ? 2u : 0u)
                    : 0u,
                LmLamps = (uint)Math.Clamp(config.GiLampsCharaMapLamps, 1, 4),
                LmSize = config.GiLampsCharaMapSize == 512 ? 512u : 1024u,
                LmTarget = config.GiLampsCharaMaps && LampMapTarget.Find(out var lmSphere) ? lmSphere : System.Numerics.Vector4.Zero,
                LmOwnCap = config.GiLampsCharaMapOwnSize && AddonMinorNow >= LampMapOwnAddonMinor ? Math.Clamp(config.GiLampsCharaMapOwnSizeMost, 0.05f, 1f) : 0f,
                LmOwnShare = Math.Clamp(config.GiLampsCharaMapOwnSizeShare, 0f, 1f) * (lampOwnSizeCompare ? -1f : 1f),
            };
            atmos.PublishGiLamps(LwOn && config.GiLamps && !lampBakeBroken, config.GiLampsCompare, config.GiLampsView, config.GiLampsScreenGlow,
                LwOn && config.LightsTrulyOff, Math.Clamp(config.GiLampsStrength, 0f, 64f) * giNight, config.GiLampsTaps, config.GiLampsFade, gx);
        }
        {
            var giOn = LwOn && config.Gi;
            atmos.PublishGiFill(giOn && config.GiFill, config.GiFillKeepBake, config.GiFillStrength, config.GiFillBend, config.GiFillSkyShare,
                config.GiFillReflections, config.GiFillNearRadius, config.GiFillCompare, config.GiFillView,
                giOn && config.GiThisFrame, config.GiThisFrameFill, config.GiThisFrameCompare,
                giOn && config.GiFill && ovPoolOn, poolCompare, poolTest, ovPoolAmount, ovPoolSoft,
                config.GiFillCharSky,
                (config.OvercastRoofsSoft ? 0u : 1u) | (config.CloudsShadowsSteady ? 0u : 4u) | CloudLayerBits());
            if (AddonMinorNow >= WorldGiAddonMinor)
                atmos.PublishWorldGi(giOn && config.WorldGi, config.WorldGiStrength, config.WorldGiCells, config.WorldGiReach, config.WorldGiCellPx,
                    config.WorldGiCompare, config.WorldGiView, config.WorldGiLamps && AddonMinorNow >= GiReviewAddonMinor);
        }
        PartTimes.At("atmos.PublishFxDepth");
        atmos.PublishFxDepth(LwOn && config.DofEffectsDepth);
        var olderMetal = LwOn && config.Refl && config.ReflGear && config.OlderMetalLikeNewer;
        PartTimes.At("atmos.PublishGear");
        atmos.PublishGear(LwOn ? Math.Clamp(config.GearPolish, 0f, 1f) : 0f,
            LwOn && config.Refl && config.ReflGear ? Math.Clamp(config.GearShine, 1f, 4f) : 1f,
            LwOn ? Math.Clamp(config.HairPolish, 0f, 1f) : 0f,
            LwOn && config.Refl && config.ReflGear && config.GearMetalView,
            olderMetal,
            olderMetal && config.OlderMetalSun,
            olderMetal && config.OlderMetalBare ? Math.Clamp(config.OlderMetalBareAmount, 0f, 1f) : 0f,
            olderMetal && config.OlderMetalSharp,
            olderMetal && config.OlderMetalLamps,
            olderMetal && config.OlderMetalCamera);
        PartTimes.At("atmos.PublishCameraLight");
        atmos.PublishCameraLight(LwOn && config.LightingTweaks ? camLightNow : 1f, EyeScaleNow(), RimScaleNow(),
            LwOn && config.LightingTweaks && config.FaintGlows ? faintGlowNow : -1f);

        var shaderReady = bridge?.AddonStatus == 3;
        hiding = shaderReady && dofOn
            && ((mode == ModeCutscene && config.HideInCutscenes) || (mode == ModeGpose && config.HideInGpose));
        hider.HideRequested = hiding;
        PartTimes.At("SaveConfigIfSettled");
        SaveConfigIfSettled();
    }

    private unsafe void UpdateSkyEpoch()
    {
        if (state == "Not logged in" || state == "Loading") { skyEpochTime = -1f; skyEpochAway = true; return; }
        var territory = ZoneNow;
        var jump = territory != skyEpochTerritory || skyEpochAway;
        skyEpochTerritory = territory;
        skyEpochAway = false;
        var env = Gm(GameFeature.EnvTime) ? FFXIVClientStructs.FFXIV.Client.Graphics.Environment.EnvManager.Instance() : null;
        if (env != null)
        {
            var t = *(float*)((byte*)env + 0x10);
            if (float.IsFinite(t))
            {
                if (skyEpochTime >= 0f)
                {
                    var d = t - skyEpochTime;
                    if (d < -43200f) d += 86400f;
                    if (d < -1f || d > 120f) jump = true;
                }
                skyEpochTime = t;
            }
        }
        if (jump) skyEpoch = (skyEpoch + 1u) & 0xFFu;
    }

    private void UpdateTravel()
    {
        if (state == "Not logged in" || state == "Loading") { travelHave = false; return; }
        var player = Objects[0];
        if (player == null) { travelHave = false; return; }
        var pos = player.Position;
        if (!(float.IsFinite(pos.X) && float.IsFinite(pos.Y) && float.IsFinite(pos.Z))) { travelHave = false; return; }
        if (travelHave)
        {
            var d = Vector3.Distance(pos, travelLast);
            if (float.IsFinite(d)) travelMetres = (travelMetres + Math.Min(d, 10000f)) % 6553.6;
        }
        travelLast = pos;
        travelHave = true;
    }

    /// <summary>Sky & Fog tab.</summary>
    private static bool DrawClouds(Plugin p, Configuration c)
    {
        var changed = false;
        Ui.Heading("Volumetric clouds");
        Help("Clouds with depth and light of Lightwarden's own in place of the game's painted layers, lit by the game's sun "
            + "and sky for the hour and weather. The sky, the fog's colour and reflections of the sky get them too. How much "
            + "sky they cover comes from the weather.\nCost: about 0.3 ms for the resolve pass; the march runs inside the "
            + "game's cloud draw.\nOnly in towns, the open world and housing wards, in Clear Skies to Blizzards; elsewhere the "
            + "game's sky is kept.");
        ImGui.PushTextWrapPos(0f);
        Ui.TextDisabled(p.CloudsStatusText());
        ImGui.PopTextWrapPos();
        if (ShowRetired)
        {
        var mz1721 = Ui.Checkbox("In a replayed cutscene, go by the zone whose map is loaded (1.72.1)##mapzone", ref c.MapZoneInReplays);
        if (ImGui.IsItemHovered()) Ui.Tip("On: in a cutscene replayed from an inn, your light edits, the lamp bake, the clouds and the overcast light go by the "
            + "zone whose map is loaded. No cost.");
        ImGui.PushTextWrapPos(0f);
        Ui.TextDisabled(p.MapZoneStatusText());
        ImGui.PopTextWrapPos();
        var sc1721 = Ui.Checkbox("Clouds and overcast light in copies of a zone's map too (1.72.1)##skycopies", ref c.SkyInCopies);
        if (ImGui.IsItemHovered()) Ui.Tip("On: copies of a zone's map (quest cutscenes, solo duties) get its clouds and overcast light too. Dungeons and trials "
            + "keep the game's sky either way.");
        changed |= mz1721 | sc1721;
        }
        changed |= Ui.Checkbox("Volumetric clouds##clouds", ref c.Clouds);
        if (ImGui.IsItemHovered()) Ui.Tip("Lightwarden's own clouds in place of the game's cloud layer. The status line shows what they cost right now."
            + "\nCost: Medium.");
        if (Ui.Exp(c.CloudsReadGame))
        {
            changed |= Ui.Checkbox("Read the game's own cloud cover (to check) (experimental)##clouds", ref c.CloudsReadGame);
            if (ImGui.IsItemHovered()) Ui.Tip("Measures the cover painted into the game's own cloud textures and shows it beside ours; the picture doesn't change. Logged to " + CloudCoverPath + ".\nCost: nothing per frame.");
            if (p.AddonMinorNow < CloudCover.AddonMinor) { Ui.SameLine(); Ui.TextDisabled($"(needs the ReShade add-on 1.56; this one is 1.{p.AddonMinorNow % 100:00})"); }
            else if (c.CloudsReadGame)
            {
                ImGui.PushTextWrapPos(0f);
                foreach (var line in p.CloudCoverStatusLines()) Ui.TextDisabled(line);
                ImGui.PopTextWrapPos();
            }
        }
        if (!c.Clouds) return changed;
        ImGui.Indent();
        changed |= Ui.Checkbox("Hide the game's own clouds##clouds", ref c.CloudsHideGame);
        if (ImGui.IsItemHovered()) Ui.Tip("On: the game's cloud layers are left out where ours draw. Off: ours behind the game's.");
        changed |= Ui.Checkbox("In the water's mirror too##clouds", ref c.CloudsMirror);
        if (ImGui.IsItemHovered()) Ui.Tip("With the planar mirror on, still water reflects our clouds instead of the game's.\nCost: Low, only with water "
            + "filling the screen (an estimate).");
        if (c.CloudsMirror && p.AddonMinorNow < CloudsMirrorAddonMinor) { Ui.SameLine(); Ui.TextDisabled($"(needs the ReShade add-on 1.84; this one is 1.{p.AddonMinorNow % 100:00})"); }
        ImGui.SetNextItemWidth(220);
        if (Ui.SliderFloat("Cover: + the weather's##clouds", ref c.CloudsCoverOffset, -0.5f, 0.5f, "%+.2f")) { changed = true; p.cloudsSnap = true; }
        if (ImGui.IsItemHovered()) Ui.Tip("Added to every weather's share of the sky covered (the list below).");
        if (Ui.TreeNode("Cover per weather##clouds"))
        {
            Help("How much of the sky each weather's clouds cover, from 0 (none) to 1 (all of it). Each starts at Lightwarden's first "
                + "guess (never tuned); move one and it is saved as yours, and \"as before\" beside it puts the guess back. The weather "
                + "you are in now is marked, and its slider shows at once (a weather change still eases: with \"Weather changes: one "
                + "ramp\" over the game's own change, about 20 seconds). "
                + "\"Cover: + the weather's\" above is added on top of all of them.");
            foreach (var (id, name) in Clouds.Weathers)
            {
                var key = Clouds.Key(id);
                var has = c.CloudsCoverOf.TryGetValue(key, out var own) && float.IsFinite(own);
                var v = has ? Math.Clamp(own, 0f, 1f) : Clouds.TableCover(id);
                ImGui.SetNextItemWidth(220);
                if (Ui.SliderFloat($"{name}##cloudscover{id}", ref v, 0f, 1f, "%.2f"))
                {
                    c.CloudsCoverOf[key] = Math.Clamp(v, 0f, 1f); changed = true;
                    if (id == p.ovWeather) p.cloudsSnap = true;
                }
                if (ImGui.IsItemHovered()) Ui.Tip(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "{0}: Lightwarden's first guess is {1:0.00}{2}.", name, Clouds.TableCover(id), has ? "; yours is saved" : " (in use)"));
                if (has)
                {
                    Ui.SameLine();
                    if (Ui.SmallButton($"as before##cloudscoverback{id}")) { c.CloudsCoverOf.Remove(key); changed = true; if (id == p.ovWeather) p.cloudsSnap = true; }
                }
                if (id == p.ovWeather && p.ovReadOk) { Ui.SameLine(); Ui.TextDisabled("<- now"); }
            }
            if (c.CloudsCoverOf.Count > 0 && Ui.SmallButton("All as before (the first guesses)##cloudscoverall")) { c.CloudsCoverOf.Clear(); changed = true; p.cloudsSnap = true; }
            Ui.TreePop();
        }
        changed |= DrawCloudsHn(p, c);
        changed |= DrawCloudsK(p, c);
        changed |= DrawCloudsS(p, c);
        var typesOn = (c.CloudsTypes || p.CloudsReal) && p.AddonMinorNow >= CloudsKAddonMinor;
        ImGui.BeginDisabled(typesOn);
        ImGui.SetNextItemWidth(220);
        changed |= Ui.SliderFloat("Height of the base (m)##clouds", ref c.CloudsHeight, 200f, 6000f, "%.0f");
        if (ImGui.IsItemHovered()) Ui.Tip("The layer's base, in the world's own height (most zones' ground is between 0 and 600 m). Flying into it works.");
        ImGui.SetNextItemWidth(220);
        changed |= Ui.SliderFloat("Thickness (m)##clouds", ref c.CloudsThickness, 300f, 5000f, "%.0f");
        if (ImGui.IsItemHovered()) Ui.Tip("How tall the tallest heaps can grow above the base.");
        ImGui.SetNextItemWidth(220);
        changed |= Ui.SliderFloat("Wind speed (m/s)##clouds", ref c.CloudsSpeed, 0f, 60f, "%.1f");
        if (ImGui.IsItemHovered()) Ui.Tip("How fast they drift; their shapes also change slowly at this pace.");
        ImGui.EndDisabled();
        if (typesOn) { Ui.SameLine(); Ui.TextDisabled("(base, thickness, wind: the weather's own" + (p.CloudsReal ? ")" : ", \"Cloud types per weather\")")); }
        ImGui.SetNextItemWidth(220);
        changed |= Ui.SliderFloat("Wind direction (deg)##clouds", ref c.CloudsWindDeg, 0f, 360f, "%.0f");
        ImGui.SetNextItemWidth(220);
        changed |= Ui.SliderFloat("Density x##clouds", ref c.CloudsDensity, 0.25f, 4f, "%.2f");
        if (ImGui.IsItemHovered()) Ui.Tip("Denser clouds have harder edges and darker undersides (rain and storms are denser by themselves).");
        ImGui.SetNextItemWidth(220);
        changed |= Ui.SliderFloat("Sunlight on them x##clouds", ref c.CloudsSun, 0f, 4f, "%.2f");
        ImGui.SetNextItemWidth(220);
        changed |= Ui.SliderFloat("Skylight on them x##clouds", ref c.CloudsSky, 0f, 4f, "%.2f");
        ImGui.SetNextItemWidth(220);
        changed |= Ui.SliderFloat("Their glow round the sun##clouds", ref c.CloudsGlow, 0f, 1f, "%.2f", ImGuiSliderFlags.AlwaysClamp);
        if (ImGui.IsItemHovered()) Ui.Tip("Thin clouds right in front of the sun light up many times brighter than the sky, as real ones do. Lower it where that is too much, or where the sun seems to "
            + "flare up and fade as clouds pass it.\nCost: none.");
        ImGui.SetNextItemWidth(220);
        changed |= Ui.SliderFloat("Fade into the sky (km)##clouds", ref c.CloudsFadeKm, 5f, 100f, "%.0f");
        if (ImGui.IsItemHovered()) Ui.Tip("Far clouds take on the sky's own colour: the distance to fade to about a third.");
        ImGui.SetNextItemWidth(220);
        changed |= Ui.SliderInt("Steps##clouds", ref c.CloudsSteps, 32, 128);
        if (ImGui.IsItemHovered()) Ui.Tip("Samples along each ray: more is smoother and costs more (64 to start).");
        if (true)
        {
            changed |= Ui.Checkbox("Every pixel each frame##clouds", ref c.CloudsEvery);
            if (ImGui.IsItemHovered()) Ui.Tip("Marches every half-resolution pixel each frame instead of one in four: steadier in fast turns, but four times "
                + "the work. Off is recommended.");
            if (c.CloudsEvery)
            {
                changed |= Ui.Checkbox("... for a picture of the scene's whole size##cloudswhole", ref c.CloudsWhole);
                if (ImGui.IsItemHovered()) Ui.Tip("The same rays make a picture twice as fine each way, a quarter of it each frame. Without it the clouds are drawn at half the scene's size and softer."
                    + "\nCost: Low (an estimate), and about 30 MB of video memory.");
            }
        }
        Ui.Checkbox("Test: cover by hand (not saved)##clouds", ref p.cloudsTestOn);
        if (p.cloudsTestOn) { Ui.SameLine(); ImGui.SetNextItemWidth(160); Ui.SliderFloat("##cloudstestcover", ref p.cloudsTestCover, 0f, 1f, "%.2f"); }
        Ui.Checkbox("Test: the cover alone, grey (not saved)##clouds", ref p.cloudsDebug);
        if (Ui.SmallButton("Reset the clouds' values##clouds"))
        {
            c.CloudsHideGame = Defaults.CloudsHideGame; c.CloudsCoverOffset = Defaults.CloudsCoverOffset; c.CloudsHeight = Defaults.CloudsHeight;
            c.CloudsMirror = Defaults.CloudsMirror;
            c.CloudsThickness = Defaults.CloudsThickness; c.CloudsSpeed = Defaults.CloudsSpeed; c.CloudsWindDeg = Defaults.CloudsWindDeg;
            c.CloudsDensity = Defaults.CloudsDensity; c.CloudsSun = Defaults.CloudsSun; c.CloudsSky = Defaults.CloudsSky; c.CloudsGlow = Defaults.CloudsGlow; c.CloudsFadeKm = Defaults.CloudsFadeKm;
            c.CloudsSteps = Defaults.CloudsSteps; c.CloudsEvery = Defaults.CloudsEvery; c.CloudsWhole = Defaults.CloudsWhole; c.CloudsOwnShapes = Defaults.CloudsOwnShapes;
            c.CloudsReadGame = Defaults.CloudsReadGame;
            c.CloudsTypes = Defaults.CloudsTypes; c.CloudsTowersHeight = Defaults.CloudsTowersHeight; c.CloudsRaggedness = Defaults.CloudsRaggedness;
            c.CloudsCirrus = Defaults.CloudsCirrus; c.CloudsCirrusAmount = Defaults.CloudsCirrusAmount; c.CloudsCirrusHeight = Defaults.CloudsCirrusHeight;
            c.CloudsCirrusReal = Defaults.CloudsCirrusReal; c.CloudsCirrusCompare = Defaults.CloudsCirrusCompare;
            c.CloudsTowersSky = Defaults.CloudsTowersSky; c.CloudsTowersSkyAmount = Defaults.CloudsTowersSkyAmount;
            c.CloudsTowersSkyHeightKm = Defaults.CloudsTowersSkyHeightKm; c.CloudsTowersSkyCompare = Defaults.CloudsTowersSkyCompare;
            c.CloudsMid = Defaults.CloudsMid; c.CloudsMidAmount = Defaults.CloudsMidAmount; c.CloudsMidHeight = Defaults.CloudsMidHeight;
            c.CloudsMidCompare = Defaults.CloudsMidCompare;
            c.CloudsBanks = Defaults.CloudsBanks; c.CloudsBanksAmount = Defaults.CloudsBanksAmount; c.CloudsTowersFar = Defaults.CloudsTowersFar;
            c.CloudsBanksEase = Defaults.CloudsBanksEase; c.CloudsBanksEaseReach = Defaults.CloudsBanksEaseReach;
            c.CloudsMoon = Defaults.CloudsMoon; c.CloudsMoonStrength = Defaults.CloudsMoonStrength;
            c.CloudsShadows = Defaults.CloudsShadows; c.CloudsShadowStrength = Defaults.CloudsShadowStrength;
            c.SunBreaks = Defaults.SunBreaks; c.SunBreaksLight = Defaults.SunBreaksLight; c.SunBreaksEdge = Defaults.SunBreaksEdge;
            c.CloudShadowsFollow = Defaults.CloudShadowsFollow; c.CloudShadowsFollowAmount = Defaults.CloudShadowsFollowAmount;
            c.GodRays = Defaults.GodRays; c.GodRaysBright = Defaults.GodRaysBright; c.GodRaysDark = Defaults.GodRaysDark;
            c.GodRaysFog = Defaults.GodRaysFog; c.GodRaysFogStrength = Defaults.GodRaysFogStrength;
            c.CloudsLightInside = Defaults.CloudsLightInside; c.CloudsLightInsideStrength = Defaults.CloudsLightInsideStrength;
            c.CloudsLightDim = Defaults.CloudsLightDim; c.CloudsLightDimStrength = Defaults.CloudsLightDimStrength;
            c.CloudsShapesNubis = Defaults.CloudsShapesNubis; c.CloudsShapesNubisStrength = Defaults.CloudsShapesNubisStrength;
            c.CloudsShapesReal = Defaults.CloudsShapesReal;
            c.CloudsShadowsSteady = Defaults.CloudsShadowsSteady;
            changed = true;
        }
        ImGui.Unindent();
        return changed;
    }

    /// <summary>Sky & Fog tab, volumetric clouds.</summary>
    private static bool DrawCloudsK(Plugin p, Configuration c)
    {
        var changed = false;
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        if (p.AddonMinorNow < CloudsKAddonMinor)
        {
            Ui.TextDisabled($"Cloud types per weather, high thin clouds, banks and gaps: need the ReShade add-on 1.57 (this one is 1.{p.AddonMinorNow % 100:00}).");
            return false;
        }
        changed |= Ui.Checkbox("Cloud types per weather##cloudsk", ref c.CloudsTypes);
        if (ImGui.IsItemHovered()) Ui.Tip("Each weather gets its own kind of cloud (height, thickness, shape, wind); the cover stays yours. While on, the sliders "
            + "below are the weather's.\nCost: none beyond the clouds' own.");
        if (c.CloudsTypes)
        {
            ImGui.Indent();
            ImGui.SetNextItemWidth(160);
            changed |= Ui.SliderFloat("Towers' height x##cloudsk", ref c.CloudsTowersHeight, 0.5f, 2f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("How tall the towering weathers' clouds grow (Thunder, Thunderstorms, Fair Skies' heaps); the flat decks barely change. "
                + "Taller costs more steps.");
            ImGui.SetNextItemWidth(160);
            changed |= Ui.SliderFloat("Raggedness x##cloudsk", ref c.CloudsRaggedness, 0f, 2f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("How torn every weather's clouds are: 0 smooth edges, 1 the table's, 2 twice as ragged.");
            if (p.ovReadOk)
            {
                var sh = Clouds.Trimmed(p.clouds.Shape, c.CloudsTowersHeight, c.CloudsRaggedness, c.CloudsCirrusAmount, c.CloudsTowersFar);
                Ui.TextDisabled(string.Format(inv, "Now: base {0:0} m, {1:0} m thick, type {2:0.00}, ragged {3:0.00}, wind {4:0.0} m/s", sh.BaseM, sh.ThickM, sh.Type, sh.Ragged, sh.Wind));
            }
            ImGui.Unindent();
        }
        changed |= Ui.Checkbox("High thin clouds##cloudsk", ref c.CloudsCirrus);
        if (ImGui.IsItemHovered()) Ui.Tip("Thin wispy cirrus far above our clouds, by the weather.\nCost: Almost free (an estimate).");
        if (c.CloudsCirrus)
        {
            ImGui.Indent();
            ImGui.SetNextItemWidth(160);
            changed |= Ui.SliderFloat("Their amount x##cloudsk", ref c.CloudsCirrusAmount, 0f, 2f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("x every weather's cover of high thin clouds (1: the table's).");
            ImGui.SetNextItemWidth(160);
            changed |= Ui.SliderFloat("Their height (m)##cloudsk", ref c.CloudsCirrusHeight, 5000f, 15000f, "%.0f");
            if (ImGui.IsItemHovered()) Ui.Tip("In the world's own height. Higher looks smaller and moves slower across the sky.");
            changed |= Ui.Checkbox("Realistic cirrus##cloudsk", ref c.CloudsCirrusReal);
            if (ImGui.IsItemHovered()) Ui.Tip("Draws the high clouds as real cirrus: fine strands, mares' tails, a halo round the sun, and sunset colours that "
                + "linger.\nCost: one more texture read a sky pixel.");
            if (c.CloudsCirrusReal) changed |= CompareBox("Compare: left half the old layer##cloudsk", ref c.CloudsCirrusCompare);
            ImGui.Unindent();
        }
        changed |= Ui.Checkbox("Banks and gaps##cloudsk", ref c.CloudsBanks);
        if (ImGui.IsItemHovered()) Ui.Tip("A slow pattern tens of kilometres across on the cover, so the sky has banks and clear stretches.\nCost: about 5 % more "
            + "reads in the march.");
        if (c.CloudsBanks)
        {
            ImGui.Indent();
            ImGui.SetNextItemWidth(160);
            changed |= Ui.SliderFloat("Their strength##cloudsk", ref c.CloudsBanksAmount, 0f, 1f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("0: the same cover everywhere (as before); 1: deep banks and wide clear stretches.");
            if (ShowRefinements)
            {
                changed |= Ui.Checkbox("Fade them out in clear and overcast skies##cloudsk", ref c.CloudsBanksEase);
                if (ImGui.IsItemHovered()) Ui.Tip("The cloud banks fade out as the sky nears fully clear or fully overcast, so clear skies stay clear and overcast "
                    + "skies keep few holes (Snow and Thunder skies close up).\nCost: none.");
                if (c.CloudsBanksEase)
                {
                    ImGui.Indent();
                    ImGui.SetNextItemWidth(160);
                    changed |= Ui.SliderFloat("How far in##cloudsbe", ref c.CloudsBanksEaseReach, 0.05f, 0.5f, "%.2f");
                    if (ImGui.IsItemHovered()) Ui.Tip("How far in from fully clear and fully overcast the banks are whole again. 0.25: whole between 0.25 and 0.75 "
                        + "cover.");
                    Ui.TextDisabled($"Now: cover {p.cloudsCoverSent:0.00}, the banks at {BanksEase(c, p.cloudsCoverSent) * 100f:0} % of their strength.");
                    ImGui.Unindent();
                }
            }
            ImGui.SetNextItemWidth(160);
            changed |= Ui.SliderFloat("Towers far off x##cloudsk", ref c.CloudsTowersFar, 0f, 2f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("Towers toward the horizon, by the weather (0: none). To try: they may only show as faint streaks.");
            ImGui.Unindent();
        }
        changed |= Ui.Checkbox("Middle clouds##cloudsmd", ref c.CloudsMid);
        if (ImGui.IsItemHovered()) Ui.Tip("Altocumulus and altostratus between our clouds and the cirrus, by the weather.\nCost: Almost free (an estimate).");
        if (c.CloudsMid)
        {
            ImGui.Indent();
            if (p.AddonMinorNow < CloudsMidAddonMinor) { Ui.TextDisabled($"(needs the ReShade add-on 1.102; this one is {AddonVer(p.AddonMinorNow)})"); }
            ImGui.SetNextItemWidth(160);
            changed |= Ui.SliderFloat("Their amount x##cloudsmd", ref c.CloudsMidAmount, 0f, 2f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("x every weather's covers of them (1: the table's).");
            ImGui.SetNextItemWidth(160);
            changed |= Ui.SliderFloat("Their height (m)##cloudsmd", ref c.CloudsMidHeight, 2000f, 8000f, "%.0f");
            if (ImGui.IsItemHovered()) Ui.Tip("The altocumulus' and altostratus' height in the world (the cirrocumulus sit just under the cirrus).");
            changed |= CompareBox("Compare: left half without them##cloudsmd", ref c.CloudsMidCompare);
            Ui.TextDisabled(p.CloudsMidStatusText());
            ImGui.Unindent();
        }
        changed |= Ui.Checkbox("Massive clouds in the sky zones##cloudsk", ref c.CloudsTowersSky);
        if (ImGui.IsItemHovered()) Ui.Tip("A few towering clouds rising from below the islands in the Sea of Clouds, the Churning Mists and Elpis. With Realistic cloud shapes they "
            + "are grown like all the others.\nCost: in those zones up to half as much again as the clouds elsewhere.");
        if (c.CloudsTowersSky)
        {
            ImGui.Indent();
            if (p.AddonMinorNow < CloudsTowersSkyAddonMinor) { Ui.TextDisabled($"(needs the ReShade add-on 1.101; this one is {AddonVer(p.AddonMinorNow)})"); }
            ImGui.SetNextItemWidth(160);
            changed |= Ui.SliderFloat("How many##cloudsmt", ref c.CloudsTowersSkyAmount, 0.05f, 1f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("Each 18 km square of the sky has this chance of one (0.5: about one in two).");
            ImGui.SetNextItemWidth(160);
            changed |= Ui.SliderFloat("How tall (km)##cloudsmt", ref c.CloudsTowersSkyHeightKm, 4f, 12f, "%.1f");
            if (ImGui.IsItemHovered()) Ui.Tip("From their base, about 1.5 km under the islands; each 60-100 % of this.");
            if (!c.CloudsShapesReal) changed |= CompareBox("Compare: left half without them##cloudsmt", ref c.CloudsTowersSkyCompare);
            Ui.TextDisabled(p.CloudsTowersSkyStatusText());
            ImGui.Unindent();
        }
        return changed;
    }

    /// <summary>Sky & Fog tab, volumetric clouds.</summary>
    private static bool DrawCloudsS(Plugin p, Configuration c)
    {
        var changed = false;
        if (p.AddonMinorNow < CloudsSAddonMinor)
        {
            Ui.TextDisabled($"Moonlight on the clouds, our clouds' shadows on the ground: need the ReShade add-on 1.58 (this one is 1.{p.AddonMinorNow % 100:00}).");
            return false;
        }
        changed |= Ui.Checkbox("Moonlight on the clouds##cloudss", ref c.CloudsMoon);
        if (ImGui.IsItemHovered()) Ui.Tip("At night our clouds are lit from the moon's side, with a silver edge round it, and never go darker than the night "
            + "sky.\nCost: none.");
        if (c.CloudsMoon)
        {
            ImGui.Indent();
            ImGui.SetNextItemWidth(160);
            changed |= Ui.SliderFloat("Its strength##cloudss", ref c.CloudsMoonStrength, 0f, 2f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("x the moon's light and the floor together (1: Lightwarden's first guess; 0: as without it).");
            if (p.sun.Valid) Ui.TextDisabled(string.Format(System.Globalization.CultureInfo.InvariantCulture, "Now: night {0:0.00}", Clouds.NightWeight(p.sun.SkySun.Y)));
            ImGui.Unindent();
        }
        changed |= Ui.Checkbox("Our clouds' shadows on the ground##cloudss", ref c.CloudsShadows);
        if (ImGui.IsItemHovered()) Ui.Tip("Our clouds' shade on the ground, written into the game's own cloud-shade map, so it sits under the clouds you "
            + "see.\nCost: one small pass a frame.");
        if (c.CloudsShadows)
        {
            ImGui.Indent();
            ImGui.SetNextItemWidth(160);
            changed |= Ui.SliderFloat("Their strength##cloudsshadow", ref c.CloudsShadowStrength, 0f, 1f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("How much of the sun our clouds take away on the ground (1: all that the march says; 0: none).");
            if (ShowRefinements)
            {
                changed |= Ui.Checkbox("Steady##cloudsshadowsteady", ref c.CloudsShadowsSteady);
                if (ImGui.IsItemHovered()) Ui.Tip("The cloud shade follows the light on the ground, eased, so sunlit ground doesn't flicker at dawn and dusk or "
                    + "jump when the weather changes.\nCost: none. The fades are untested.");
            }
            changed |= DrawSunBreaks(p, c);
            ImGui.Unindent();
        }
        return changed;
    }

    /// <summary>"Weather changes.</summary>
    private static bool DrawWeatherRamp(Plugin p, Configuration c)
    {
        var changed = false;
        changed |= Ui.Checkbox("Weather changes: one ramp##wxramp", ref c.WeatherOneRamp);
        if (ImGui.IsItemHovered()) Ui.Tip("On: everything Lightwarden does by the weather changes together on one ramp, timed to the game's own change (about 20 "
            + "s).\nCost: none.");
        ImGui.PushTextWrapPos(0f);
        Ui.TextDisabled(p.WeatherRampStatusText());
        ImGui.PopTextWrapPos();
        return changed;
    }

    private static bool DrawOvercast(Plugin p, Configuration c)
    {
        var changed = false;
        Ui.Heading("Overcast light (from the game's own weather)");
        Help("Under cloud the sun is a bright patch of sky, not a point: shadows soften, the sky lights more of the scene, "
            + "and corners under roofs and trees darken broadly. Lightwarden reads how overcast it is from the game each "
            + "frame. Each change below is its own option.\nOnly in towns, the open world and housing wards, in Clear Skies to "
            + "Blizzards.\nCover is learned per zone: the first time the zone has Clear or Fair Skies at that hour.");
        ImGui.PushTextWrapPos(0f);
        Ui.TextDisabled(p.OvercastStatusText());
        ImGui.PopTextWrapPos();
        changed |= DrawOvercastByWeather(p, c);

        changed |= Ui.Checkbox("Softer sun shadows under cloud##ovc", ref c.OvercastShadows);
        if (ImGui.IsItemHovered()) Ui.Tip("Soft sun shadows grow softer with cloud cover, as under a bright patch of sky. Needs \"Soft sun "
            + "shadows\".\nCost: none.");
        if (c.OvercastShadows)
        {
            ImGui.Indent(); ImGui.SetNextItemWidth(220);
            changed |= Ui.SliderFloat("Sun size at full cover: + x##ovc", ref c.OvercastShadowSize, 0f, 8f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("The sun's size x (1 + this x cover). 4: five times as wide under a full overcast.");
            ImGui.Unindent();
        }
        changed |= Ui.Checkbox("The sun's light into the sky##ovc", ref c.OvercastSky);
        if (ImGui.IsItemHovered()) Ui.Tip("Under cloud the sun's light is turned down with cover and the sky's fill and bounce turned up, so the scene gets "
            + "flatter, not just darker.\nNo GPU cost.");
        if (c.OvercastSky)
        {
            ImGui.Indent();
            ImGui.SetNextItemWidth(220); changed |= Ui.SliderFloat("Sun at full cover: -##ovc", ref c.OvercastSun, 0f, 1f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("The sun's light x (1 - this x cover).");
            ImGui.SetNextItemWidth(220); changed |= Ui.SliderFloat("Sky at full cover: +##ovc", ref c.OvercastSkyLight, 0f, 2f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("The world ambient x (1 + this x cover), up to its own limit of 2.");
            ImGui.SetNextItemWidth(220); changed |= Ui.SliderFloat("Bounce at full cover: +##ovc", ref c.OvercastBounce, 0f, 2f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("The GI's intensity x (1 + this x cover).");
            ImGui.Unindent();
        }
        if (Ui.Exp(c.OvercastSunHigher))
        {
            changed |= Ui.Checkbox("Under cloud the sun's light comes from higher up (experimental)##ovc", ref c.OvercastSunHigher);
            if (ImGui.IsItemHovered()) Ui.Tip("Under cloud the sun's light comes from higher up, so shadows shorten and at full cover fall straight down. By day "
                + "only. No cost.");
            if (c.OvercastSunHigher)
            {
                ImGui.Indent(); ImGui.SetNextItemWidth(220);
                changed |= Ui.SliderFloat("At full cover: this much of the way to straight down##ovc", ref c.OvercastSunHigherAmount, 0f, 1f, "%.2f");
                if (ImGui.IsItemHovered()) Ui.Tip("The sun's angle from overhead x (1 - this x cover). 1: straight down under a full overcast; "
                    + "at Rain's usual cover (about 0.4) a sun 30 degrees up then lights from about 54.");
                ImGui.SetNextItemWidth(220);
                changed |= Ui.SliderFloat("Under any cloud: cover counts as at least##ovcleast", ref c.OvercastSunHigherLeast, 0f, 1f, "%.2f");
                if (ImGui.IsItemHovered()) Ui.Tip("Whenever the sky isn't clear, cover counts as at least this for raising the light (0.35 is about Rain's). 0: by cover "
                    + "alone.");
                ImGui.PushTextWrapPos(0f);
                Ui.TextDisabled(p.sunAngle.LiftedDegrees > 0.05f
                    ? string.Format(System.Globalization.CultureInfo.InvariantCulture, "Now: raised by {0:0.0} degrees, to {1:0.0}.", p.sunAngle.LiftedDegrees, p.sunAngle.UsedElevation)
                    : "Now: not raised (no cover, night, or the game's light isn't being handed over).");
                ImGui.PopTextWrapPos();
                ImGui.Unindent();
            }
        }
        changed |= Ui.Checkbox("Broad sky occlusion##ovc", ref c.OvercastAo);
        if (ImGui.IsItemHovered()) Ui.Tip("The ambient occlusion grows broader and a little stronger with cover or fog, as an overcast sky gives. Needs "
            + "Lightwarden's AO.\nCost: Low at full overcast (an estimate).");
        if (c.OvercastAo)
        {
            ImGui.Indent();
            ImGui.SetNextItemWidth(220); changed |= Ui.SliderFloat("Radius at full cover: + x##ovc", ref c.OvercastAoRadius, 0f, 4f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("The AO's radius x (1 + this x the larger of cover and fog), up to 10 m.");
            ImGui.SetNextItemWidth(220); changed |= Ui.SliderFloat("Amount at full cover: +##ovc", ref c.OvercastAoAmount, 0f, 1f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("The AO's amount x (1 + this x the same), up to its own limit of 2.");
            ImGui.Unindent();
        }
        changed |= Ui.Checkbox("Fainter shafts in the fog under cloud##ovc", ref c.OvercastShafts);
        if (ImGui.IsItemHovered()) Ui.Tip("\"Shadow in the fog\" (above) is turned down with cover: under an overcast sky the sun doesn't cut "
            + "shafts through the haze. No cost.");
        if (c.OvercastShafts)
        {
            ImGui.Indent(); ImGui.SetNextItemWidth(220);
            changed |= Ui.SliderFloat("At full cover: -##ovcshafts", ref c.OvercastShaftsFade, 0f, 1f, "%.2f");
            ImGui.Unindent();
        }
        changed |= Ui.Checkbox("Morning fog: cover by the sun's height##ovc", ref c.OvercastMorningFog);
        if (ImGui.IsItemHovered()) Ui.Tip("In Fog, cover comes from the sun's height: none at dawn and dusk, up to the value below at midday.");
        if (c.OvercastMorningFog)
        {
            ImGui.Indent(); ImGui.SetNextItemWidth(220);
            changed |= Ui.SliderFloat("Cover at midday##ovc", ref c.OvercastMorningFogCover, 0f, 1f, "%.2f");
            ImGui.Unindent();
        }
        changed |= Ui.Checkbox("Darker under roofs under cloud##ovc", ref c.OvercastRoofs);
        if (ImGui.IsItemHovered()) Ui.Tip("Under cloud, the scenery's fill light is lowered where the game's roof map has something above. Only while it rains or "
            + "snows. Needs \"The GI replaces the fill light\".\nCost: Low (an estimate).");
        if (c.OvercastRoofs)
        {
            ImGui.Indent(); ImGui.SetNextItemWidth(220);
            changed |= Ui.SliderFloat("Under a roof at full cover: -##ovcroof", ref c.OvercastRoofsStrength, 0f, 1f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("The fill under a roof x (1 - this x cover). 1 at Showers' cover of 0.46: about half the fill gone there.");
            if (ShowRefinements)
            {
                changed |= Ui.Checkbox("Soft cover under trees and roofs##ovcsoft", ref c.OvercastRoofsSoft);
                if (ImGui.IsItemHovered()) Ui.Tip("On: the fill under trees and roofs follows how much sky each point sees, fading past the edge. Off: hard-edged blocks "
                    + "from the roof map.\nCost: Low (an estimate).");
            }
            ImGui.Unindent();
        }
        changed |= Ui.Checkbox("No sky light in the haze under roofs##ovc", ref c.OvercastHazeRoofs);
        if (ImGui.IsItemHovered()) Ui.Tip("Takes the sky's light out of the haze under roofs, so haze under an arcade doesn't glow. Only while "
            + "the game draws its roof map.\nCost: Low (an estimate).");
        if (c.OvercastHazeRoofs)
        {
            ImGui.Indent(); ImGui.SetNextItemWidth(220);
            changed |= Ui.SliderFloat("Under a roof: -##ovchaze", ref c.OvercastHazeRoofsStrength, 0f, 1f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("How much of the haze's sky light goes under a roof. Not by cover: a roof blocks the sky in any weather.");
            ImGui.Unindent();
        }
        changed |= Ui.Checkbox("Reflections a little broader under cloud##ovc", ref c.OvercastReflections);
        if (ImGui.IsItemHovered()) Ui.Tip("Lightwarden's reflections spread a little wider with cover. Mirrors, like puddles, stay as they are. No cost.");
        if (c.OvercastReflections)
        {
            ImGui.Indent(); ImGui.SetNextItemWidth(220);
            changed |= Ui.SliderFloat("Roughness at full cover: +##ovcrefl", ref c.OvercastReflRough, 0f, 0.3f, "%.2f");
            ImGui.Unindent();
        }
        if (c.OvercastRoofs || c.OvercastHazeRoofs || c.OvercastReflections)
        {
            ImGui.PushTextWrapPos(0f);
            Ui.TextDisabled(p.OvercastAddonStatusText());
            ImGui.PopTextWrapPos();
        }
        changed |= DrawOvercastPool(p, c);
        Ui.Checkbox("Test: as if the sky were clear (not saved)##ovc", ref p.overcastTestClear);
        if (ImGui.IsItemHovered()) Ui.Tip("To compare: every option above as under a clear sky. (These options change the game's own light "
            + "values, so they can't be shown on half the screen; flip this instead.)");
        Ui.Checkbox("Test: cover and fog by hand (not saved)##ovc", ref p.overcastTestOn);
        if (ImGui.IsItemHovered()) Ui.Tip("Sets the cover and the fog density yourself, in any weather and zone, to see what the options do "
            + "and to tune their strengths.");
        if (p.overcastTestOn)
        {
            ImGui.Indent();
            ImGui.SetNextItemWidth(220); Ui.SliderFloat("Cover##ovctest", ref p.overcastTestCover, 0f, 1f, "%.2f");
            ImGui.SetNextItemWidth(220); Ui.SliderFloat("Fog##ovctest", ref p.overcastTestDensity, 0f, 1f, "%.2f");
            ImGui.Unindent();
        }
        if (Ui.SmallButton("Reset##ovc"))
        {
            c.OvercastShadowSize = Defaults.OvercastShadowSize; c.OvercastSun = Defaults.OvercastSun; c.OvercastSkyLight = Defaults.OvercastSkyLight;
            c.OvercastBounce = Defaults.OvercastBounce; c.OvercastAoRadius = Defaults.OvercastAoRadius; c.OvercastAoAmount = Defaults.OvercastAoAmount;
            c.OvercastShaftsFade = Defaults.OvercastShaftsFade; c.OvercastMorningFogCover = Defaults.OvercastMorningFogCover;
            c.OvercastRoofsStrength = Defaults.OvercastRoofsStrength; c.OvercastHazeRoofsStrength = Defaults.OvercastHazeRoofsStrength;
            c.OvercastReflRough = Defaults.OvercastReflRough; c.OvercastSunHigherAmount = Defaults.OvercastSunHigherAmount;
            c.OvercastSunHigherLeast = Defaults.OvercastSunHigherLeast;
            c.OvercastPoolStrength = Defaults.OvercastPoolStrength; c.OvercastPoolSoftness = Defaults.OvercastPoolSoftness;
            c.OvercastRoofsSoft = Defaults.OvercastRoofsSoft;
            changed = true;
        }
        if (ImGui.IsItemHovered()) Ui.Tip("Puts the strengths back to their starting values (the options stay as they are).");
        if (p.overcast != null && p.overcast.LearnedBands(p.ovZone) > 0)
        {
            Ui.SameLine();
            if (Ui.SmallButton("Forget this zone's clear sky##ovc")) { p.overcast.Forget(p.ovZone); changed = true; }
            if (ImGui.IsItemHovered()) Ui.Tip("Forgets what was learned of this zone's clear sky (its sunlight by the hour and its "
                + "visibility); it's learned again the next time the zone has Clear or Fair Skies.");
        }
        return changed;
    }

    /// <summary>"Shade from the sky under trees and roofs".</summary>
    private static bool DrawOvercastPool(Plugin p, Configuration c)
    {
        var changed = false;
        if (Ui.Exp(c.OvercastPool))
        {
            changed |= Ui.Checkbox("Shade from the sky under trees and roofs (experimental)##ovcpool", ref c.OvercastPool);
            if (ImGui.IsItemHovered()) Ui.Tip("Under overcast, a spot is as dark as the sky it can't see: soft pools under canopies and benches. Only the sky's light "
                + "is darkened.\nCost: Low.");
        }
        if (!c.OvercastPool) return changed;
        ImGui.Indent();
        ImGui.SetNextItemWidth(220); changed |= Ui.SliderFloat("Strength at full cover##ovcpool", ref c.OvercastPoolStrength, 0f, 1f, "%.2f");
        if (ImGui.IsItemHovered()) Ui.Tip("How much of the sky's shade applies at full cover (x cover below it). 1: all of it.");
        ImGui.SetNextItemWidth(220); changed |= Ui.SliderFloat("Softness##ovcpool", ref c.OvercastPoolSoftness, 0f, 1f, "%.2f");
        if (ImGui.IsItemHovered()) Ui.Tip("0: the pools as the geometry gives them. Up to 1: softer and a little wider (what's overhead is read "
            + "over a wider patch). Fog widens them by itself.");
        CompareBox("Compare (left half without)##ovcpool", ref p.poolCompare);
        if (ImGui.IsItemHovered()) Ui.Tip("The left half of the screen without the sky's shade, the right half with it. Not saved.");
        if (ShowCompares) Ui.SameLine();
        Ui.Checkbox("Test view (the shade alone)##ovcpool", ref p.poolTest);
        if (ImGui.IsItemHovered()) Ui.Tip("The scenery in plain grey: white where the sky above is open, grey to black under trees and roofs: the "
            + "sky's shade alone, at full strength whatever the cover. Characters stay as they are. Not saved.");
        ImGui.PushTextWrapPos(0f);
        Ui.TextDisabled(p.PoolStatusText());
        ImGui.PopTextWrapPos();
        ImGui.Unindent();
        return changed;
    }

    /// <summary>What the sky's shade from above did last frame, and what it still needs, in words.</summary>
    internal string PoolStatusText()
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        var needs = new List<string>();
        if (!config.Gi) needs.Add("the GI (GI pages)");
        else if (!config.GiFill) needs.Add("\"The GI replaces the fill light\" (GI pages)");
        if (!config.SoftShadows) needs.Add("\"Soft sun shadows\" (Light & Shadow tab)");
        var elev = sunAngle.UsedElevation;
        var fade = Overcast.PoolFade(elev);
        var light = float.IsFinite(elev)
            ? string.Format(inv, "The sun's light {0:0} degrees up{1}", elev, fade >= 1f ? "" : fade <= 0f ? ": too low for a view from above, no shade (raise it: \"from higher up\")"
                : string.Format(inv, ": the shade at {0:0} %", fade * 100f))
            : "The sun's light: not known";
        var cover = string.Format(inv, "; cover {0:0.00}, its amount now {1:0.00}{2}.", ovCover, ovPoolAmount, ovDensity > 0.05f ? string.Format(inv, " (fog {0:0.00}: wider, fainter)", ovDensity) : "");
        string addon;
        if (!atmos.TryReadGiFill(out var r) || (r.PoolStatus & 128u) == 0) addon = "The add-on doesn't do it yet (it needs add-on 1.78).";
        else if ((r.PoolStatus & 32u) != 0) addon = "Its shaders failed in the add-on (see Lightwarden's log).";
        else if ((r.PoolStatus & 64u) != 0) addon = "Its textures couldn't be made.";
        else if ((r.PoolStatus & 2u) != 0) addon = string.Format(inv, "Made last frame from {0} sun cascade(s): its near map {1:0} m across, the far one {2:0} m.",
            r.PoolCascades, r.PoolNearM, r.PoolNearM * 8f);
        else if ((r.PoolStatus & 4u) != 0) addon = "Not made: no sun cascades this frame (is \"Soft sun shadows\" on? Indoors there are none).";
        else if ((r.PoolStatus & 16u) != 0) addon = "Nothing to do: cover 0.";
        else if ((r.PoolStatus & 8u) != 0) addon = "Not made: the GI's fill didn't run.";
        else addon = "Not asked for yet.";
        return (needs.Count > 0 ? "Needs " + string.Join(" and ", needs) + ". " : "") + light + cover + " " + addon;
    }

    /// <summary>"How overcast.</summary>
    private static bool DrawOvercastByWeather(Plugin p, Configuration c)
    {
        var changed = false;
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        changed |= Ui.Checkbox("How overcast: by weather, not by the game's dimming##ovcw", ref c.OvercastByWeather);
        if (ImGui.IsItemHovered()) Ui.Tip("How overcast it is comes from your list, one value per weather, instead of the game's dimming (which is tiny in Clouds and none in Fog). " + "Off: as before.");
        if (p.overcast != null && p.ovReadOk)
        {
            Ui.SameLine();
            Ui.TextDisabled(string.Format(inv, "(by weather {0:0.00}; the game's {1:0.00})", p.overcast.WeatherCover, p.overcast.Cover));
        }
        if (!c.OvercastByWeather) return changed;
        ImGui.Indent();
        if (Ui.Exp(c.OvercastFollowClouds))
        {
            changed |= Ui.Checkbox("Follow the volumetric clouds' cover instead (experimental)##ovcw", ref c.OvercastFollowClouds);
            if (ImGui.IsItemHovered()) Ui.Tip("How overcast it is follows how much sky our volumetric clouds cover, so the sky and the light agree.");
            if (c.OvercastFollowClouds)
            {
                ImGui.Indent();
                changed |= Ui.Checkbox("In Fog, the list's value##ovcw", ref c.OvercastFogFromList);
                if (ImGui.IsItemHovered()) Ui.Tip("In Fog (where no clouds are drawn), take the list's value instead of counting it as clear. No cost.");
                ImGui.Unindent();
            }
        }
        changed |= Ui.Checkbox("At night, the moon too##ovcw", ref c.OvercastMoon);
        if (ImGui.IsItemHovered()) Ui.Tip("The overcast options change the moon at night too, so no crisp moon shadows under full cloud.");
        if (Ui.TreeNode("Cover per weather##ovcw"))
        {
            Help("How overcast each weather counts, from 0 (a clear sky: nothing changes) to 1 (a full overcast: every option below at its "
                + "full strength). Each starts at the research chat's value; move one and it is saved as yours, \"as before\" beside it "
                + "puts the starting value back. The weather you are in now is marked. With \"Morning fog\" on, Fog's value is the most "
                + "it gets, at noon; less toward dawn and dusk.");
            var listOff = c.OvercastFollowClouds;
            foreach (var (id, name) in Clouds.Weathers)
            {
                ImGui.BeginDisabled(listOff && !(c.OvercastFogFromList && Overcast.NoCloudsDrawn(id)));
                var key = id.ToString(inv);
                var has = c.OvercastCoverOf.TryGetValue(key, out var own) && float.IsFinite(own);
                var v = Overcast.WeatherCoverFor(id, c.OvercastCoverOf);
                ImGui.SetNextItemWidth(220);
                if (Ui.SliderFloat($"{name}##ovcwcover{id}", ref v, 0f, 1f, "%.2f")) { c.OvercastCoverOf[key] = Math.Clamp(v, 0f, 1f); changed = true; }
                if (ImGui.IsItemHovered()) Ui.Tip(string.Format(inv, "{0}: the starting value is {1:0.00}{2}.", name, Overcast.TableWeatherCover(id),
                    has ? "; yours is saved" : " (in use)"));
                if (has)
                {
                    Ui.SameLine();
                    if (Ui.SmallButton($"as before##ovcwback{id}")) { c.OvercastCoverOf.Remove(key); changed = true; }
                }
                if (id == p.ovWeather && p.ovReadOk) { Ui.SameLine(); Ui.TextDisabled("<- now"); }
                ImGui.EndDisabled();
            }
            ImGui.BeginDisabled(listOff);
            if (c.OvercastCoverOf.Count > 0 && Ui.SmallButton("All as before (the starting values)##ovcwall")) { c.OvercastCoverOf.Clear(); changed = true; }
            ImGui.EndDisabled();
            Ui.TreePop();
        }
        ImGui.Unindent();
        return changed;
    }

    private Overcast? overcast;
    private Dictionary<string, float>? overcastFor;
    private bool overcastBroken;
    private uint cloudsSStatusLast;
    private float ovShadow = 1f, ovSun = 1f, ovSky = 1f, ovBounce = 1f, ovAoRadius = 1f, ovAoAmount = 1f, ovShafts = 1f;
    private float ovMoon = 1f;
    private bool ovPoolOn;
    private float ovPoolAmount, ovPoolSoft;
    internal bool poolCompare, poolTest;
    private float ovRoofFill, ovRoofHaze, ovReflRough;
    private float ovSunLift;
    private float ovCover, ovDensity;
    private float ovCloud;
    private Overcast.Reading ovReading;
    private bool ovReadOk, ovZoneOn, ovWeatherOn;
    private int ovWeather = -1, ovWeatherLast = -2;
    private float ovHours, ovClearSeconds;
    private uint ovZone;
    private volatile uint ovPlaceZone;
    private DateTime ovLast = DateTime.MinValue, ovWeatherSince = DateTime.MinValue, ovPendingSince = DateTime.MinValue;
    private bool ovSavePending;
    private readonly Dictionary<uint, uint> ovZoneUse = new();
    internal bool overcastTestClear, overcastTestOn;
    internal float overcastTestCover = 0.5f, overcastTestDensity;
    private readonly WeatherRamp weatherRamp = new();
    private WeatherTransition weatherGame;
    private RampedValue rampOvWeather, rampOvCover, rampOvDensity, rampOvCloud, rampFogDens, rampFogHaze, rampFogMist;
    private readonly WaterWaves waterWaves = new();
    private DateTime waterWavesLast = DateTime.MinValue;
    private uint waterWavesZone;
    internal bool waterWavesSnap;
    private float cloudsGameNone;
    private float cloudsCantDraw;
    public const uint CloudShadeFadeAddonMinor = 274;
    private EasedShare cloudLayerShare, raysShare;
    internal uint CloudLayerBits() => AddonMinorNow >= CloudShadeFadeAddonMinor && cloudLayerShare.Started
        ? 8u | ((uint)Math.Clamp(MathF.Round(cloudLayerShare.Now * 255f), 0f, 255f) << 8) : 0u;
    /// <summary>A share that moves to its target in a straight line over the game's weather change (Clouds.EaseSeconds); at once at the first step and at a zone change.</summary>
    internal struct EasedShare
    {
        public float Now;
        public bool Started;
        public float Step(float want, float dt, bool snap)
        {
            want = float.IsFinite(want) ? Math.Clamp(want, 0f, 1f) : 1f;
            if (!Started || snap || !float.IsFinite(Now)) { Now = want; Started = true; return Now; }
            var step = Math.Clamp(float.IsFinite(dt) ? dt : 0f, 0f, 1f) / Clouds.EaseSeconds;
            Now = Now < want ? Math.Min(want, Now + step) : Math.Max(want, Now - step);
            return Now;
        }
    }
    private const float CloudsNoneSeconds = 5f;
    private bool WeatherRampOn => weatherRamp.Active && weatherRamp.Applies;

    private bool AnyOvercastOption => config.OvercastShadows || config.OvercastSky || config.OvercastSunHigher || config.OvercastAo || config.OvercastShafts
        || config.OvercastRoofs || config.OvercastHazeRoofs || config.OvercastReflections || config.OvercastPool;

    /// <summary>The weather change's ramp in words (its line under the box).</summary>
    internal string WeatherRampStatusText()
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        var r = weatherRamp;
        string How(bool game, float secs) => game ? string.Format(inv, "the game's own change, {0:0.#} s", secs)
            : string.Format(inv, "{0:0} s by the clock (Weatherman's weather, or the game changed at once)", secs);
        string Name(int w) { var n = WeatherName(w); return n.Length > 0 ? n : "weather " + w.ToString(inv); }
        if (!config.WeatherOneRamp) return "Off: each weather-driven value on its own ease (1.80.0's way).";
        if (r.Active && r.Applies)
        {
            if (r.Waiting) return $"A change under way: {Name(r.From)} to {Name(r.To)}, waiting for the game's own to start.";
            return string.Format(inv, "A change under way: {0} to {1}, {2:0}% ({3}).", Name(r.From), Name(r.To), r.Progress * 100f,
                How(r.FollowsGame, r.Seconds));
        }
        if (r.Changes == 0) return "No change seen yet this session (it shows here while one runs).";
        return $"No change under way. The last: {Name(r.From)} to {Name(r.To)}, over {How(r.LastFollowedGame, r.LastSeconds)}.";
    }

    /// <summary>What the add-on did with the overcast light's three add-on options last frame, in words.</summary>
    internal string OvercastAddonStatusText()
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        if (AddonMinorNow < OvercastAddonMinor) return "Under roofs, and broader reflections: these need the ReShade add-on 1.33.";
        var st = bridge?.OvStatus ?? 0u;
        if ((st & 1u) == 0) return "Under roofs, and broader reflections: the add-on hasn't answered yet.";
        var parts = new List<string>();
        if (config.OvercastRoofs || config.OvercastHazeRoofs)
        {
            var roofWanted = ovRoofFill > 0f || ovRoofHaze > 0f;
            string map;
            if (!roofWanted) map = "the roof map isn't asked for now (cover is 0, or a test is on)";
            else if (roofBroken) map = "reading the game's roof camera failed (see the log)";
            else if (!Gm(GameFeature.Roof)) map = "the game's roof camera can't be read: " + selfTest.WhyOff(GameFeature.Roof);
            else if ((st & 2u) == 0) map = "the game isn't drawing its roof map now (it does while it rains or snows), and none is held for here";
            else map = (st & 4u) != 0 ? "the game's roof map from when it was last drawn here" : "the game's roof map, this frame's";
            var users = new List<string>();
            if (config.OvercastRoofs)
                users.Add((st & 8u) != 0 ? string.Format(inv, "the fill read it ({0:0.00} of it gone under a roof)", ovRoofFill)
                    : ovRoofFill > 0f ? "the fill didn't read it (is \"The GI replaces the fill light\" on?)" : "the fill: nothing to take (cover 0)");
            if (config.OvercastHazeRoofs)
                users.Add((st & 16u) != 0 ? "the haze read it"
                    : ovRoofHaze > 0f ? "the haze didn't read it (it needs the fog with \"The weather's fog, mist and drift\")" : "the haze: off (a test is on)");
            parts.Add("Under roofs: " + map + "; " + string.Join("; ", users) + ".");
        }
        if (config.OvercastReflections)
            parts.Add((st & 32u) != 0 ? string.Format(inv, "Reflections: their rays spread by roughness + {0:0.000}.", ovReflRough)
                : ovReflRough > 0f ? "Reflections: not broadened last frame (are Lightwarden's reflections on?)." : "Reflections: nothing to add (cover 0).");
        return string.Join(" ", parts);
    }

    private uint OvercastZoneUse(uint territory)
    {
        if (ovZoneUse.TryGetValue(territory, out var use)) return use;
        use = uint.MaxValue;
        try
        {
            var sheet = Data.GetExcelSheet<Lumina.Excel.Sheets.TerritoryType>();
            if (sheet != null && sheet.TryGetRow(territory, out var row)) use = row.TerritoryIntendedUse.RowId;
        }
        catch (Exception ex) { Log.Warning($"Lightwarden: couldn't read zone {territory}'s kind for the overcast light: {ex.Message}"); }
        ovZoneUse[territory] = use;
        return use;
    }

    private unsafe bool ReadOvercast(out Overcast.Reading r, out int weather, out float hours)
    {
        r = default; weather = -1; hours = 0f;
        if (!Gm(GameFeature.Lighting) || !Gm(GameFeature.EnvTime)) return false;
        var env = FFXIVClientStructs.FFXIV.Client.Graphics.Environment.EnvManager.Instance();
        if (env == null) return false;
        var e = (byte*)env;
        weather = WeatherNow(e);
        hours = *(float*)(e + 0x10) / 3600f;
        var gx = lighting.GameValue(0); var gy = lighting.GameValue(1); var gz = lighting.GameValue(2);
        r.Sun = lighting.Updates > 0 && float.IsFinite(gx) && float.IsFinite(gy) && float.IsFinite(gz)
            ? new Vector3(gx, gy, gz) : new Vector3(*(float*)(e + 0x78), *(float*)(e + 0x7C), *(float*)(e + 0x80));
        r.FogDistance = *(float*)(e + 0x128); r.FogThickness = *(float*)(e + 0x12C); r.SkyOpacity = *(float*)(e + 0x134);
        r.FogOpacity = *(float*)(e + 0x138); r.Visibility = *(float*)(e + 0x13C);
        r.Cloud = new Vector3(*(float*)(e + 0x1A0), *(float*)(e + 0x1A4), *(float*)(e + 0x1A8));
        r.ShadowStop = *(float*)(e + 0x1B8);
        return true;
    }

    /// <summary>The game's weather transition this frame (WeatherRamp.cs has what the fields do).</summary>
    private unsafe WeatherTransition ReadWeatherTransition()
    {
        var t = new WeatherTransition { Target = -1, Asked = -1 };
        if (!Gm(GameFeature.EnvTime) || !Gm(GameFeature.WeatherDrawn)) return t;
        var env = FFXIVClientStructs.FFXIV.Client.Graphics.Environment.EnvManager.Instance();
        if (env == null) return t;
        var e = (byte*)env;
        t.Length = *(float*)(e + 0x14); t.Elapsed = *(float*)(e + 0x18); t.Progress = *(float*)(e + 0x1C);
        t.Target = e[0x26]; t.Asked = e[0x27];
        t.Read = float.IsFinite(t.Length) && float.IsFinite(t.Elapsed) && float.IsFinite(t.Progress)
              && t.Length >= 0f && t.Length <= 600f && t.Elapsed >= 0f && t.Elapsed <= 1200f && t.Progress >= 0f && t.Progress <= 1.5f;
        return t;
    }

    private void UpdateOvercast(bool inWorld)
    {
        ovShadow = ovSun = ovSky = ovBounce = ovAoRadius = ovAoAmount = ovShafts = 1f;
        ovMoon = 1f;
        ovPoolOn = false; ovPoolAmount = ovPoolSoft = 0f;
        ovRoofFill = ovRoofHaze = ovReflRough = 0f;
        ovSunLift = 0f;
        if (overcastBroken) { weatherRamp.Step(-1, false, true, default, 0f); return; }
        if (overcast == null || !ReferenceEquals(overcastFor, config.OvercastLearned))
        { overcastFor = config.OvercastLearned; overcast = new Overcast(config.OvercastLearned, settingsLock); }
        var now = DateTime.UtcNow;
        var dt = ovLast == DateTime.MinValue ? 0f : (float)Math.Clamp((now - ovLast).TotalSeconds, 0.0, 10.0);
        ovLast = now;
        if (!inWorld)
        {
            if (ovSavePending) { ovSavePending = false; MarkConfigChanged(); }
            overcast.Snap(); ovCover = ovDensity = ovCloud = 0f; ovReadOk = false; ovWeatherLast = -2;
            weatherRamp.Step(-1, false, true, default, 0f);
            return;
        }
        ovPlaceZone = ZoneNow;
        var zone = SkyZoneFor(ovPlaceZone);
        var zoneSnap = false;
        if (zone != ovZone)
        {
            ovZone = zone; overcast.Snap(); ovWeatherLast = -2;
            if (ovSavePending) { ovSavePending = false; MarkConfigChanged(); }
            zoneSnap = true;
        }
        ovReadOk = ReadOvercast(out ovReading, out ovWeather, out ovHours);
        weatherGame = ReadWeatherTransition();
        weatherRamp.Step(ovWeather, ovReadOk, zoneSnap, weatherGame, dt, config.WeatherOneRamp);
        if (ovWeather != ovWeatherLast) { ovWeatherLast = ovWeather; ovWeatherSince = now; }
        ovClearSeconds = ovReadOk && (ovWeather == 1 || ovWeather == 2) ? (float)(now - ovWeatherSince).TotalSeconds : 0f;
        ovZoneOn = Overcast.ZoneOn(zone, OvercastZoneUse(zone));
        ovWeatherOn = Overcast.WeatherOn(ovWeather);
        var sine = float.IsFinite(sunAngle.SkyElevation) ? MathF.Sin(sunAngle.SkyElevation * MathF.PI / 180f) : 0.5f;
        overcast.Step(ovReading, ovReadOk, zone, ovWeather, ovHours, ovZoneOn, ovWeatherOn, ovClearSeconds,
                      config.OvercastMorningFog, config.OvercastMorningFogCover, sine, dt);
        if (overcast.LearnedSomething && !ovSavePending) { ovSavePending = true; ovPendingSince = now; }
        if (ovSavePending && (now - ovPendingSince).TotalSeconds >= 300.0) { ovSavePending = false; MarkConfigChanged(); }
        var wcBefore = overcast.WeatherCover;
        overcast.StepWeather(Overcast.WeatherTarget(overcast.Used, ovWeather, config.OvercastCoverOf, config.OvercastFollowClouds, cloudsCoverSent,
                                                    config.OvercastMorningFog, sine, config.OvercastFogFromList), dt);
        var followTrail = config.OvercastFollowClouds && !(config.OvercastFogFromList
            && (Overcast.NoCloudsDrawn(ovWeather) || Overcast.NoCloudsDrawn(weatherRamp.From) || Overcast.NoCloudsDrawn(weatherRamp.To)));
        var ramp = WeatherRampOn;
        if (ramp) overcast.SetWeatherCover(followTrail
            ? wcBefore + (overcast.WeatherCoverNow - wcBefore) * weatherRamp.TrailShare(dt)
            : rampOvWeather.Step(wcBefore, overcast.WeatherCoverNow, weatherRamp));
        else { rampOvWeather.Reset(); rampOvCover.Reset(); rampOvDensity.Reset(); rampOvCloud.Reset(); }
        ovCover = overcastTestClear ? 0f : overcastTestOn ? Math.Clamp(overcastTestCover, 0f, 1f)
                : config.OvercastByWeather ? overcast.WeatherCover : ramp ? rampOvCover.Step(ovCover, overcast.Cover, weatherRamp) : overcast.Cover;
        ovDensity = overcastTestClear ? 0f : overcastTestOn ? Math.Clamp(overcastTestDensity, 0f, 1f)
                  : ramp ? rampOvDensity.Step(ovDensity, overcast.Density, weatherRamp) : overcast.Density;
        ovCloud = overcastTestClear ? 0f : overcastTestOn ? Math.Clamp(overcastTestCover * 10f, 0f, 1f)
                : ramp ? rampOvCloud.Step(ovCloud, overcast.Cloud, weatherRamp) : overcast.Cloud;
        var veil = overcastTestClear || overcastTestOn ? 0f : StaticVeil;
        ovCover = MathF.Max(ovCover, veil);
        if (!LwOn) return;
        if (config.OvercastShadows) ovShadow = Overcast.ShadowSize(ovCover, config.OvercastShadowSize);
        if (config.OvercastSky)
        {
            ovSun = Overcast.SunLight(ovCover, config.OvercastSun);
            if (config.OvercastByWeather && config.OvercastMoon) ovMoon = ovSun;
            ovSky = Overcast.SkyLight(ovCover, config.OvercastSkyLight);
            ovBounce = Overcast.Bounce(ovCover, config.OvercastBounce);
        }
        if (config.OvercastAo)
        {
            ovAoRadius = Overcast.AoRadius(ovCover, ovDensity, config.OvercastAoRadius);
            ovAoAmount = Overcast.AoAmount(ovCover, ovDensity, config.OvercastAoAmount);
        }
        if (config.OvercastShafts) ovShafts = Overcast.Shafts(ovCover, config.OvercastShaftsFade);
        if (config.OvercastSunHigher) ovSunLift = Overcast.SunLift(ovCover, config.OvercastSunHigherAmount, ovCloud, config.OvercastSunHigherLeast);
        if (AddonMinorNow >= OvercastAddonMinor)
        {
            if (config.OvercastRoofs) ovRoofFill = Overcast.RoofFill(ovCover, config.OvercastRoofsStrength);
            if (config.OvercastHazeRoofs && !overcastTestClear) ovRoofHaze = Overcast.RoofHaze(config.OvercastHazeRoofsStrength);
            if (config.OvercastReflections) ovReflRough = Overcast.ReflRough(ovCover, config.OvercastReflRough);
        }
        if (config.OvercastPool)
        {
            ovPoolOn = true;
            ovPoolAmount = Overcast.PoolAmount(ovCover, ovDensity, config.OvercastPoolStrength);
            ovPoolSoft = Overcast.PoolSoftness(ovDensity, config.OvercastPoolSoftness);
        }
        if (veil > 0f) { ovSun = MathF.Min(ovSun, 1f - 0.9f * veil); ovMoon = MathF.Min(ovMoon, 1f - 0.9f * veil); }
    }
    internal const uint OvercastAddonMinor = 133;

    internal const uint WeatherLayersAddonMinor = 150;

    /// <summary>One layer in words.</summary>
    internal static string WeatherLayerName(ulong v) => $"{(v & 0xFFFFFFFFul) / 3:N0} triangles, shader {(uint)(v >> 32):X8}";

    /// <summary>The weather layers' state in words, for their section.</summary>
    internal string WeatherLayersStatusText()
    {
        if (AddonMinorNow < WeatherLayersAddonMinor) return $"Needs the ReShade add-on 1.50 (this one is 1.{AddonMinorNow % 100:00}): nothing is listed or hidden.";
        if (!config.WeatherLayers) return "Off.";
        if (!config.Enabled) return "Lightwarden is off.";
        if (!atmos.TryReadWeatherLayers(out var r)) return "The add-on hasn't answered yet.";
        if ((r.Status & 4u) == 0) return "The place in the frame where the game draws them wasn't seen last frame (a menu, a loading screen?).";
        var hidden = r.Status >> 16;
        return r.Seen.Length == 0 ? "No large layer is drawn round you here now."
            : $"{r.Seen.Length} large layer(s) drawn round you now; {hidden} draw(s) left out last frame.";
    }

    /// <summary>Sky & Fog tab.</summary>
    private static bool DrawWeatherLayers(Plugin p, Configuration c)
    {
        var changed = false;
        c.WeatherLayersHidden ??= new List<ulong>();
        Ui.Heading("The weather's layers round you");
        Help("In some weathers the game draws a large shape round you with a moving picture on it (the green sphere of Umbral "
            + "Wind, the fog sheets of Fog and of snow); its edge shows where it meets the ground. With this on, the large "
            + "shapes drawn at that point of the frame are listed here, and the ones you tick are left out. Other effects are "
            + "drawn there too (fountains, smoke): tick one, look, untick it if it wasn't the one.\nCost: none (the game's "
            + "draw is skipped).");
        ImGui.PushTextWrapPos(0f);
        Ui.TextDisabled(p.WeatherLayersStatusText());
        ImGui.PopTextWrapPos();
        changed |= Ui.Checkbox("List the weather's layers round you, and hide the ticked ones##wl", ref c.WeatherLayers);
        if (ImGui.IsItemHovered()) Ui.Tip("Off: the game draws them all, the same picture as without this. On: the list below; nothing is hidden until you tick it.");
        if (!c.WeatherLayers) return changed;
        ImGui.Indent();
        var seen = p.atmos.TryReadWeatherLayers(out var r) ? r.Seen : Array.Empty<ulong>();
        var rows = new List<ulong>(seen);
        foreach (var h in c.WeatherLayersHidden) if (!rows.Contains(h)) rows.Add(h);
        if (rows.Count == 0) Ui.TextDisabled("Nothing to list here now.");
        foreach (var v in rows)
        {
            var hide = c.WeatherLayersHidden.Contains(v);
            var now = Array.IndexOf(seen, v) >= 0;
            if (Ui.Checkbox($"Hide: {WeatherLayerName(v)}{(now ? " (drawn now)" : " (not drawn now)")}##wl{v:X16}", ref hide))
            {
                if (hide && c.WeatherLayersHidden.Count < AtmosBridge.WeatherLayersMax) c.WeatherLayersHidden.Add(v);
                else if (!hide) c.WeatherLayersHidden.Remove(v);
                changed = true;
            }
        }
        if (c.WeatherLayersHidden.Count >= AtmosBridge.WeatherLayersMax)
            Ui.TextDisabled($"{AtmosBridge.WeatherLayersMax} are hidden: the most at once. Untick one to hide another.");
        if (c.WeatherLayersHidden.Count > 0 && Ui.Button("Show them all again##wl")) { c.WeatherLayersHidden.Clear(); changed = true; }
        ImGui.Unindent();
        return changed;
    }

    internal const uint WindAddonMinor = 162;

    /// <summary>The flags for the add-on (the weather layers' region, 4024).</summary>
    internal uint WindFlags()
    {
        if (!LwOn || !config.HideWind || AddonMinorNow < WindAddonMinor) return 0u;
        return config.HideWindWhich == 1 ? 3u : config.HideWindWhich == 2 ? 5u : 7u;
    }

    /// <summary>The wind's state in words, for its section.</summary>
    internal string WindStatusText()
    {
        if (AddonMinorNow < WindAddonMinor) return $"Needs the ReShade add-on 1.62 (this one is 1.{AddonMinorNow % 100:00}): nothing is hidden.";
        if (!config.HideWind) return "Off.";
        if (!config.Enabled) return "Lightwarden is off.";
        if (!atmos.TryReadWeatherLayers(out var r) || (r.WindStatus & 2u) == 0) return "The add-on hasn't answered yet.";
        var k1 = (r.WindStatus >> 8) & 0xFFu; var k2 = (r.WindStatus >> 16) & 0xFFu;
        var left = (r.WindLeft & 0xFFFFu) + (r.WindLeft >> 16);
        var s = (r.WindStatus & 4u) == 0 ? "The game's effects weren't drawn last frame (a menu, a loading screen?)."
            : k1 + k2 == 0 ? "No wind draw last frame (not flying, or not fast enough?)."
            : $"Skipped last frame: {k1 + k2} draw(s) (kind 1: {k1}, kind 2: {k2}).";
        if (left > 0) s += $" {left} draw(s) with the same shaders but other textures were left as the game drew them.";
        return s;
    }

    /// <summary>Sky & Fog tab.</summary>
    private static bool DrawWind(Plugin p, Configuration c)
    {
        var changed = false;
        Ui.Heading("The wind when flying");
        Help("Hides the wind streaks the game draws round you when flying. Two kinds of effect draw them, and both are hidden "
            + "at first. To find which one you see, pick one kind below and look while flying. A draw is hidden only when its "
            + "shaders and textures are exactly the ones seen when flying, so other effects are left alone.\nCost: none (the "
            + "game's draw is skipped).");
        ImGui.PushTextWrapPos(0f);
        Ui.TextDisabled(p.WindStatusText());
        ImGui.PopTextWrapPos();
        changed |= Ui.Checkbox("Hide the wind streaks when flying##wind", ref c.HideWind);
        if (ImGui.IsItemHovered()) Ui.Tip("Off: the game draws its wind, the same picture as without this. On: the kinds chosen below are left out.");
        if (!c.HideWind) return changed;
        ImGui.Indent();
        var w = Math.Clamp(c.HideWindWhich, 0, 2);
        if (Ui.RadioButton("Both kinds##wind0", w == 0)) { c.HideWindWhich = 0; changed = true; }
        if (ImGui.IsItemHovered()) Ui.Tip("Everything the game draws only when flying.");
        if (Ui.RadioButton("Only kind 1: many small sprites (EC383050)##wind1", w == 1)) { c.HideWindWhich = 1; changed = true; }
        if (ImGui.IsItemHovered()) Ui.Tip("A test: if the streaks go away with this, they are kind 1." + (PublicBuild ? "" : " Tell the build chat which one it was."));
        if (Ui.RadioButton("Only kind 2: a few larger warped pieces (5583DC72)##wind2", w == 2)) { c.HideWindWhich = 2; changed = true; }
        if (ImGui.IsItemHovered()) Ui.Tip("A test: if the streaks go away with this, they are kind 2." + (PublicBuild ? "" : " Tell the build chat which one it was."));
        ImGui.Unindent();
        return changed;
    }

    internal const uint CloudsAddonMinor = 149;
    internal const uint CloudsOwnAddonMinor = 30916;
    internal const uint CloudsKAddonMinor = 157;
    internal const uint HdrAddonMinor = 160;
    internal const uint HdrUiAddonMinor = 162;
    internal const uint HdrBbAddonMinor = 168;
    internal const uint HdrOwnAddonMinor = 264;
    internal const uint DlssCtlAddonMinor = 263;
    private bool dlssLiveErrSaid;
    internal const uint DlssLiveAddonMinor = 266;
    internal const bool StylesUi = true;
    internal const uint PprAddonMinor = 260;
    internal const uint HdrPqAddonMinor = 167;
    internal const uint PlanarMemAddonMinor = 225;
    internal const uint HairWideAddonMinor = 228;
    internal const uint FarMemAddonMinor = 226;
    internal static uint MemSecondsCode(int s, uint addonMinor)
    {
        s = Math.Clamp(s, 1, 60);
        if (addonMinor < FarMemAddonMinor) return (uint)Math.Min(s, 15);
        return s <= 10 ? (uint)s : (uint)Math.Clamp(10 + (int)Math.Round((s - 10) / 10.0), 11, 15);
    }
    internal const uint PlanarFillAddonMinor = 224;
    internal const uint CloudsMidAddonMinor = 202;
    internal const uint RipplesWakesAddonMinor = 203;
    internal const uint RipplesFarAddonMinor = 265;
    internal const uint CloudsTowersSkyAddonMinor = 201;
    internal const uint CloudsSAddonMinor = 158;
    internal const uint CloudsMirrorAddonMinor = 184;
    private readonly Clouds clouds = new();
    private bool cloudsBroken, cloudsOn;
    internal static float BanksEase(Configuration c, float cover)
    {
        if (!c.CloudsBanksEase || !float.IsFinite(cover)) return 1f;
        var r = Math.Clamp(float.IsFinite(c.CloudsBanksEaseReach) ? c.CloudsBanksEaseReach : 0.25f, 0.05f, 0.5f);
        var k = Math.Clamp(cover, 0f, 1f);
        var a = Math.Clamp(k / r, 0f, 1f);
        var b = Math.Clamp((1f - k) / r, 0f, 1f);
        return a * a * (3f - 2f * a) * (b * b * (3f - 2f * b));
    }
    private uint cloudsZone;
    private DateTime cloudsLast = DateTime.MinValue;
    internal bool cloudsTestOn;
    internal float cloudsTestCover = 0.5f;
    internal bool cloudsSnap;
    internal bool cloudsDebug;

    /// <summary>Each frame after the overcast readings.</summary>
    private bool CloudsWeatherOn => (ovWeatherOn || WxCloudsHere) && Clouds.Known(ovWeather);
    private void UpdateClouds()
    {
        var now = DateTime.UtcNow;
        var dt = cloudsLast == DateTime.MinValue ? 0f : (float)Math.Clamp((now - cloudsLast).TotalSeconds, 0.0, 10.0);
        cloudsLast = now;
        var snap = ovZone != cloudsZone;
        cloudsZone = ovZone;
        var weatherOk = ovReadOk && ovZoneOn && CloudsWeatherOn;
        var cloudsSeenOk = atmos.TryReadClouds(out var cloudsSeen);
        cloudsStatusLast = cloudsSeenOk ? cloudsSeen.Status : 0xFFFFFFFFu;
        cloudsLevelNow = cloudsLevelEased = cloudsShadeWritten = float.NaN;
        if (cloudsSeenOk && (cloudsSeen.SStatus & (1u << 9)) != 0)
        {
            cloudsLevelNow = ((cloudsSeen.SStatus >> 10) & 2047u) / 2047f;
            cloudsLevelEased = ((cloudsSeen.SStatus >> 21) & 2047u) / 2047f;
        }
        if (cloudsSeenOk && (cloudsSeen.SStatus & 1u) != 0 && (cloudsSeen.SShadowTexels >> 24) != 0)
            cloudsShadeWritten = ((cloudsSeen.SShadowTexels >> 24) - 1u) / 254f;
        if (cloudsSeenOk && (cloudsSeen.Status & 2u) != 0 && (cloudsSeen.Status & 4u) == 0) cloudsGameNone += dt;
        else cloudsGameNone = 0f;
        if (!cloudsSeenOk || (cloudsSeen.Status & 2u) == 0 || (cloudsSeen.Status & 4u) != 0 || snap) cloudsCantDraw = 0f;
        else if ((cloudsSeen.Status & 8u) != 0) cloudsCantDraw = 0f;
        else if ((cloudsSeen.Status & (0xF0u | (1u << 21))) != 0) cloudsCantDraw += dt;
        var fromNothing = (cloudsGameNone >= CloudsNoneSeconds && Overcast.NoCloudsDrawn(weatherRamp.From)) || cloudsCantDraw >= CloudsNoneSeconds;
        var oursDrawnSettled = cloudsSeenOk && (cloudsSeen.Status & 4u) != 0 && !WeatherRampOn;
        cloudLayerShare.Step(ovReadOk && ovWeather > 0 && Overcast.NoCloudsDrawn(ovWeather) && !oursDrawnSettled ? 0f : 1f, dt, snap);
        raysShare.Step(ovReadOk && ovWeather > 0 ? SunMoonShare(ovWeather) : 1f, dt, snap);
        if (weatherOk && WeatherRampOn && weatherRamp.To == ovWeather && !snap)
        {
            if (cloudsSnap)
            {
                clouds.Step(ovWeather, config.CloudsCoverOffset, dt, true, config.CloudsCoverOf);
                clouds.StepShape(ovWeather, dt, true);
                clouds.RampRebase();
            }
            else clouds.Ramp(ovWeather, config.CloudsCoverOffset, config.CloudsCoverOf, weatherRamp, fromNothing);
            clouds.StepMid(ovWeather, dt, cloudsSnap);
        }
        else
        {
            clouds.RampEnd();
            if (weatherOk) clouds.Step(ovWeather, config.CloudsCoverOffset, dt, snap || cloudsSnap, config.CloudsCoverOf);
            if (weatherOk) clouds.StepShape(ovWeather, dt, snap || cloudsSnap);
            if (weatherOk) clouds.StepMid(ovWeather, dt, snap || cloudsSnap);
        }
        cloudsSnap = false;
        cloudsOn = LwOn && config.Clouds && !overcastBroken && AddonMinorNow >= CloudsAddonMinor && ovReadOk && (weatherOk || cloudsTestOn);
        var cover = cloudsTestOn ? Math.Clamp(cloudsTestCover, 0f, 1f) : clouds.Cover;
        var density = (cloudsTestOn ? 1f : clouds.Density) * config.CloudsDensity;
        cloudsCoverSent = cover;
        var kOk = AddonMinorNow >= CloudsKAddonMinor;
        var types = kOk && (config.CloudsTypes || CloudsReal);
        var shape = Clouds.Trimmed(clouds.Shape, config.CloudsTowersHeight, config.CloudsRaggedness, config.CloudsCirrusAmount, config.CloudsTowersFar);
        var k = new AtmosBridge.CloudsK(types, kOk && config.CloudsCirrus, kOk && config.CloudsBanks, shape.Type, shape.Ragged, shape.Cirrus,
            config.CloudsCirrusHeight, config.CloudsBanksAmount * BanksEase(config, cover), shape.Towers);
        var sOk = AddonMinorNow >= CloudsSAddonMinor;
        var night = sun.Valid ? Clouds.NightWeight(sun.SkySun.Y) : 1f;
        var sv = new AtmosBridge.CloudsS(sOk && config.CloudsMoon, sOk && config.CloudsShadows, config.CloudsMoonStrength, night, config.CloudsShadowStrength,
            SunBreaksWord(), GodRaysWord() | CloudsHnWord());
        atmos.CloudsGlow = config.CloudsGlow;
        atmos.PublishClouds(cloudsOn, config.CloudsHideGame, config.CloudsEvery, cloudsDebug, cover, types ? shape.BaseM : config.CloudsHeight,
            types ? shape.ThickM : config.CloudsThickness, types ? shape.Wind : config.CloudsSpeed, config.CloudsWindDeg, density, config.CloudsSun,
            config.CloudsSky, config.CloudsFadeKm * 1000f, config.CloudsSteps,
            CloudCoverOn, k, sv, config.CloudsMirror, config.CloudsCirrusReal, config.CloudsCirrusCompare,
            TowersSkyNow(), config.CloudsTowersSkyCompare, MidNow(), config.CloudsMidCompare, SunMoonGapsBits() | SunBreaksBits() | CloudsHnFlags());
        atmos.PublishCloudsY(CloudsKindWord());
        atmos.PublishCloudsX(CloudsDimWord() | GodRaysFogWord() | CloudsRealBits(CloudsReal, shape.Towers) | CloudsOwnBits(ovReadOk && ovZoneOn && CloudsWeatherOn, ovWeather, night));
    }

    private uint cloudsStatusLast = 0xFFFFFFFFu;
    private float cloudsLevelNow = float.NaN, cloudsLevelEased = float.NaN, cloudsShadeWritten = float.NaN;

    private readonly byte[] cloudCoverBytes = new byte[CloudCover.Bytes], cloudCoverPrev = new byte[CloudCover.Bytes];
    private CloudCoverDraw[] cloudCoverDraws = Array.Empty<CloudCoverDraw>();
    private uint cloudCoverStatus;
    private bool cloudCoverAnswered, cloudCoverBroken;
    private float cloudsCoverSent;
    private readonly CloudCoverLog cloudCoverLog = new();
    private readonly Dictionary<int, string> weatherNames = new();
    internal bool CloudCoverOn => config.Enabled && config.CloudsReadGame && AddonMinorNow >= CloudCover.AddonMinor && !cloudsBroken && !cloudCoverBroken;
    internal static string CloudCoverPath => Path.Combine(LwData.Reports, CloudCover.FileName);

    /// <summary>Each frame after UpdateClouds.</summary>
    private void CloudCoverFrame()
    {
        if (!CloudCoverOn) { cloudCoverAnswered = false; cloudCoverDraws = Array.Empty<CloudCoverDraw>(); return; }
        cloudCoverAnswered = atmos.TryReadCloudCover(cloudCoverBytes, out cloudCoverStatus) && (cloudCoverStatus & CloudCover.StRead) != 0;
        if (!cloudCoverAnswered) { cloudCoverDraws = Array.Empty<CloudCoverDraw>(); Array.Clear(cloudCoverPrev); return; }
        if (!cloudCoverBytes.AsSpan().SequenceEqual(cloudCoverPrev) || cloudCoverDraws.Length == 0)
        {
            cloudCoverBytes.CopyTo(cloudCoverPrev, 0);
            cloudCoverDraws = CloudCover.Decode(cloudCoverBytes);
        }
        if (!ovReadOk || cloudCoverLog.Broken) return;
        var now = DateTime.UtcNow;
        if (!cloudCoverLog.Due(ovZone, ovWeather, cloudCoverDraws, now)) return;
        var line = CloudCover.Line(DateTime.Now, ovZone, ZonePlaceName(ovZone), ovWeather, WeatherName(ovWeather), ovHours, CloudCoverOurs(),
            (cloudCoverStatus & CloudCover.StMore) != 0, cloudCoverDraws);
        if (cloudCoverLog.Append(CloudCoverPath, line)) cloudCoverLog.Wrote(ovZone, ovWeather, cloudCoverDraws, now);
        else Log.Error("Lightwarden: the cloud cover log couldn't be written (" + cloudCoverLog.LastError + "); it is stopped for this session.");
    }

    /// <summary>Our cover beside the game's.</summary>
    private CloudCover.Ours CloudCoverOurs()
    {
        var known = ovReadOk && Clouds.Known(ovWeather);
        float? cover = known ? Clouds.CoverFor(ovWeather, config.CloudsCoverOf) : null;
        var from = !known ? "none" : config.CloudsCoverOf.ContainsKey(Clouds.Key(ovWeather)) ? "yours" : "the table's";
        return new CloudCover.Ours(cover, from, config.CloudsCoverOffset, cloudsOn ? cloudsCoverSent : null);
    }

    /// <summary>The status lines, and the log's state, for the clouds' section.</summary>
    internal string[] CloudCoverStatusLines()
    {
        if (cloudCoverBroken) return new[] { "Failed (see the log): off for this session." };
        var lines = new List<string>(CloudCover.StatusLines(AddonMinorNow, config.Enabled && config.CloudsReadGame, cloudCoverAnswered, cloudCoverStatus,
            cloudCoverDraws, CloudCoverOurs()));
        if (CloudCoverOn)
            lines.Add(cloudCoverLog.Broken ? "The log couldn't be written (" + cloudCoverLog.LastError + "): stopped for this session."
                : $"The log: {cloudCoverLog.Lines} line(s) this session in {CloudCoverPath}.");
        return lines.ToArray();
    }

    private string ZonePlaceName(uint territory)
    {
        var t = ZoneName(territory);
        var tail = $" ({territory})";
        return t.EndsWith(tail, StringComparison.Ordinal) ? t[..^tail.Length] : "";
    }

    private string WeatherName(int weather)
    {
        if (weather < 0) return "";
        if (weatherNames.TryGetValue(weather, out var known)) return known;
        var text = "";
        try
        {
            var sheet = Data.GetExcelSheet<Lumina.Excel.Sheets.Weather>();
            if (sheet.TryGetRow((uint)weather, out var row)) text = row.Name.ExtractText();
        }
        catch { }
        if (text.Length == 0) foreach (var (id, name) in Clouds.Weathers) if (id == weather) text = name;
        weatherNames[weather] = text;
        return text;
    }

    /// <summary>The clouds' state in words, for their section.</summary>
    internal string CloudsStatusText()
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        if (cloudsBroken) return "Failed (see the log): off for this session.";
        if (AddonMinorNow < CloudsAddonMinor) return $"Needs the ReShade add-on 1.49 (this one is 1.{AddonMinorNow % 100:00}): the game's clouds as before.";
        if (!config.Clouds) return "Off.";
        var why = !ovReadOk ? "no weather reading (not in the world?)" : !ovZoneOn ? "not in this zone (duties and special places keep the game's sky)"
            : !CloudsWeatherOn ? $"not in this weather ({ovWeather}: only Clear Skies to Blizzards)" : null;
        var head = cloudsTestOn ? string.Format(inv, "A test is on: cover {0:0.00} by hand. ", cloudsTestCover)
            : why != null ? "Waiting: " + why + ". " : string.Format(inv, "Weather {0}: cover {1:0.00} ({5} {2:0.00}{3:+0.00;-0.00;+0}), density x {4:0.00}. ",
                ovWeather, clouds.Cover, Clouds.CoverFor(ovWeather, config.CloudsCoverOf), config.CloudsCoverOffset, clouds.Density * config.CloudsDensity,
                config.CloudsCoverOf.ContainsKey(Clouds.Key(ovWeather)) ? "yours" : "the table's");
        if (!atmos.TryReadClouds(out var r)) return head + "The add-on hasn't answered yet.";
        var bits = new List<string>();
        if ((r.Status & 4u) != 0) bits.Add($"drawn last frame (a picture of {r.Half & 0xFFFF} x {r.Half >> 16}, the game's layer {r.Counts >> 16} wide)");
        else if ((r.Status & 2u) != 0) bits.Add("asked for, not drawn last frame");
        if ((r.Status & 8u) == 0 && (r.Status & 2u) != 0) bits.Add("the game drew no clouds last frame (indoors, or its sky has none here)");
        if ((r.Status & (1u << 20)) != 0) bits.Add("ours drawn at the game's sky composite instead (it drew none of its own: Fog, Dust Storms)");
        if ((r.Status & (1u << 21)) != 0) bits.Add(AddonMinorNow < CloudsOwnAddonMinor
            ? "the game drew none and none since the game started: ours start with the first weather that has clouds"
            : "the game drew none, nor any since the loading screen: ours come once it has (in clear or fair weather a sky without any has none at all)");
        if ((r.Status & (1u << 31)) != 0) bits.Add("lit by this sky and its sun or moon, whatever the weather before was");
        if ((r.Status & (7u << 26)) != 0)
            bits.Add("at the game's sky composite: " + ((r.Status & (1u << 26)) != 0 ? "its blend" : (r.Status & (1u << 27)) != 0 ? "its layer" : "our view on its layer")
                + " not as expected" + (AddonMinorNow >= 292 && (r.Status & (1u << 27)) != 0 ? " (ReShade.log names the test and the numbers)" : ""));
        if ((r.Status & (1u << 29)) != 0) bits.Add("the game's sky is one colour here: ours set up on it (the camera from the velocity pass)");
        if ((r.Status & (1u << 30)) != 0) bits.Add("a one-colour sky draw that couldn't be used (ReShade.log says why)");
        if ((r.Status & 16u) != 0) bits.Add("no sky gradient before the clouds: the game's kept (a flat-colour sky, as Snow's at night in Coerthas, has none)");
        if ((r.Status & 32u) != 0) bits.Add("the shaders failed to build (ReShade.log)");
        if ((r.Status & 64u) != 0) bits.Add("our textures failed");
        if ((r.Status & 128u) != 0) bits.Add("the game's cloud layer isn't as expected: the game's kept");
        if ((r.Status & 256u) != 0) bits.Add("the game's clouds kept in front of ours");
        if ((r.Status & 512u) != 0) bits.Add("a draw on another thread or an indirect draw: the game's kept");
        if ((r.Status & (1u << 15)) != 0) bits.Add("the second round's shaders failed (ReShade.log): its options do nothing");
        cloudsSStatusLast = r.SStatus;
        if ((r.SStatus & 1u) != 0)
        {
            if ((r.SStatus & 2u) != 0) bits.Add("the moon's shaders failed (ReShade.log): \"Moonlight on the clouds\" does nothing");
            if ((r.SStatus & 4u) != 0) bits.Add("lit by the moon last frame");
            if ((r.SStatus & 8u) != 0) bits.Add($"our shadows in the game's cloud shadow map last frame ({r.SShadowTexels & 0xFFFFFFu} texels marched)");
            if (float.IsFinite(cloudsShadeWritten)) bits.Add($"{cloudsShadeWritten * 100f:0} % of our shade written");
            if (float.IsFinite(cloudsLevelNow)) bits.Add($"the game's cloud shadow level near the camera {cloudsLevelNow:0.000} (eased {cloudsLevelEased:0.000})");
            if ((r.SStatus & 16u) != 0) bits.Add("the shadows' shader or textures failed (ReShade.log)");
            if ((r.SStatus & 32u) != 0) bits.Add("the game's cloud shadow map isn't as expected: left alone");
        }
        else if ((r.Status & (1u << 16)) != 0) bits.Add("with the second round's options");
        if ((r.Status & (1u << 17)) != 0) bits.Add("in the water's mirror too");
        if ((r.Status & (1u << 18)) != 0) bits.Add("the mirror's clouds failed (ReShade.log): the game's stay in the water");
        bits.Add($"the game's cloud draws skipped {r.Counts & 0xFF}, left {(r.Counts >> 8) & 0xFF}; CPU {r.CpuUs} us; {r.Frames} frames drawn");
        if (r.GpuMs > 0f && float.IsFinite(r.GpuMs)) bits.Add(string.Format(inv, "GPU {0:0.00} ms a frame", r.GpuMs));
        else if ((r.Status & 4u) != 0) bits.Add("GPU time not measured (Diagnostics: Measure)");
        return head + "Add-on: " + string.Join("; ", bits) + ".";
    }

    /// <summary>"Massive clouds in the sky zones" now.</summary>
    internal AtmosBridge.TowersSky? TowersSkyNow()
    {
        if (!config.CloudsTowersSky || AddonMinorNow < CloudsTowersSkyAddonMinor || !Clouds.SkyZoneBase.TryGetValue(ovZone, out var baseM)) return null;
        return new AtmosBridge.TowersSky(config.CloudsTowersSkyAmount, config.CloudsTowersSkyHeightKm * 1000f, baseM);
    }
    /// <summary>"Middle clouds" now.</summary>
    internal AtmosBridge.CloudsMid? MidNow()
    {
        if (!config.CloudsMid || AddonMinorNow < CloudsMidAddonMinor) return null;
        var m = clouds.Mid; var k = Math.Clamp(config.CloudsMidAmount, 0f, 2f);
        return new AtmosBridge.CloudsMid(Math.Clamp(m.Ac * k, 0f, 1f), Math.Clamp(m.As * k, 0f, 1f), Math.Clamp(m.Cc * k, 0f, 1f), config.CloudsMidHeight);
    }
    internal string CloudsMidStatusText()
    {
        if (!config.CloudsMid) return "Off.";
        if (AddonMinorNow < CloudsMidAddonMinor) return "Needs the add-on 1.102.";
        var m = clouds.Mid;
        var head = string.Format(System.Globalization.CultureInfo.InvariantCulture, "Weather {0}: altocumulus {1:0.00}, altostratus {2:0.00}. ",
            ovWeather, m.Ac, m.As);
        if (!atmos.TryReadClouds(out var r)) return head + "The add-on hasn't answered yet.";
        if ((r.Status & (1u << 25)) != 0) return head + "Their shaders failed (ReShade.log): not drawn.";
        return head + ((r.Status & (1u << 24)) != 0 ? "Drawn last frame." : "Not drawn last frame (our clouds weren't, or none in this weather).");
    }
    internal string CloudsTowersSkyStatusText()
    {
        if (!config.CloudsTowersSky) return "Off.";
        if (AddonMinorNow < CloudsTowersSkyAddonMinor) return "Needs the add-on 1.101.";
        if (!Clouds.SkyZoneBase.TryGetValue(ovZone, out var b)) return $"Not in this zone ({ovZone}): only the Sea of Clouds (401), the Churning Mists (400), Elpis (961).";
        if (!atmos.TryReadClouds(out var r)) return "The add-on hasn't answered yet.";
        if ((r.Status & (1u << 23)) != 0) return "Their shaders failed (ReShade.log): not drawn.";
        return (r.Status & (1u << 22)) != 0 ? $"Drawn last frame (base {b:0} m)." : "Not drawn last frame (our clouds weren't).";
    }

    /// <summary>The overcast light's readings in words, for its section.</summary>
    internal string OvercastStatusText()
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        if (overcastBroken) return "The readings failed (see the log): off for this session.";
        if (overcast == null || !ovReadOk)
            return !Gm(GameFeature.Lighting) ? "Can't read the game's weather values: " + selfTest.WhyOff(GameFeature.Lighting) + "."
                : !Gm(GameFeature.EnvTime) ? "Can't read the game's weather values: " + selfTest.WhyOff(GameFeature.EnvTime) + "."
                : "No reading yet (not in the world).";
        var o = overcast;
        var test = overcastTestClear ? " A test is on: as if the sky were clear." : overcastTestOn ? string.Format(inv, " A test is on: cover {0:0.00}, fog {1:0.00} by hand.", ovCover, ovDensity) : "";
        var known = o.LearnedBands(ovZone);
        var byWeather = config.OvercastByWeather && !overcastTestClear && !overcastTestOn
            ? string.Format(inv, "By weather: cover {0:0.00} ({1} {2:0.00}{3}); the game's own reading: ", o.WeatherCover,
                config.OvercastFollowClouds && !(config.OvercastFogFromList && Overcast.NoCloudsDrawn(ovWeather))
                    ? "from the clouds' cover, now" : "the list's value for weather " + ovWeather.ToString(inv) + ":", o.WeatherCoverNow,
                o.Used ? "" : ", not used here") : "";
        return byWeather + string.Format(inv, "Cover {0:0.00}, fog {1:0.00} (the game's values now: cover {2:0.00}, fog {3:0.00}). {4} Weather {5}{6}, {7:00}:{8:00}; "
            + "the sun's light {9:0.00}{10}; visibility {11:0.###} (clear here: {12:0.##}{13}). The clear sky is known for {14} quarter-hour(s) of this zone's day.{15}",
            ovCover, ovDensity, o.CoverNow, o.DensityNow, o.Why, ovWeather, WeathermanNote(ovWeather), (int)ovHours % 24, (int)((ovHours - MathF.Floor(ovHours)) * 60f),
            o.SunLum, float.IsFinite(o.SunClearLum) ? string.Format(inv, " of {0:0.00} clear", o.SunClearLum) : "", ovReading.Visibility, o.VisClear,
            o.VisClearLearned ? "" : ", not learned yet", known, test + (AnyOvercastOption ? "" : " No option below is on: nothing is changed."));
    }

    private bool followBroken;

    /// <summary>The night amount the three use this frame.</summary>
    private float ThreeNight(bool lightingOn)
    {
        var now = Environment.TickCount64;
        var dt = followLastTick == 0 ? 10.0 : Math.Clamp((now - followLastTick) / 1000.0, 0.0, 10.0);
        followLastTick = now;
        if (!(LwOn && config.LightingTweaks && config.DayNight && config.FollowLight) || !lightingOn || followBroken)
        {
            followNight = followKey = followStops = followRaw = float.NaN;
            followWhy = followBroken ? "Stopped after an error (see the Dalamud log): by the sun's height until Lightwarden reloads."
                : !config.FollowLight ? "Off." : !config.DayNight ? "Needs \"Separate night values\": it moves between your day and night values."
                : "Waiting: not in the world.";
            return nightNow;
        }
        float hours;
        if (Gm(GameFeature.SunRead) && sunAngle.Hours >= 0f && sunAngle.Hours < 24f) hours = sunAngle.Hours;
        else if (ovReadOk && float.IsFinite(ovHours)) hours = ovHours;
        else hours = float.NaN;
        var raw = float.NaN;
        if (!Gm(GameFeature.Lighting) || lighting.Updates == 0) followWhy = "Waiting for the game's light values (the lighting controls' copy): by the sun's height meanwhile.";
        else if (!float.IsFinite(hours)) followWhy = "The game's clock isn't readable here: by the sun's height meanwhile.";
        else
        {
            followIsMoon = !(hours >= 6f && hours < 18f);
            var i = followIsMoon ? 3 : 0;
            var lum = Overcast.Lum(new Vector3(lighting.GameValue(i), lighting.GameValue(i + 1), lighting.GameValue(i + 2)));
            var fade = float.IsFinite(sunAngle.LightScale) ? Math.Clamp(sunAngle.LightScale, 0f, 1f) : 1f;
            var mult = followIsMoon ? Math.Clamp(config.Moonlight, 0f, 4f) * Math.Clamp(areaMoonNow, 0f, 4f)
                                    : Math.Clamp(areaSunNow, 0f, 4f) * (float.IsFinite(ovSun) ? Math.Clamp(ovSun, 0f, 1f) : 1f);
            var other = Overcast.Lum(new Vector3(lighting.GameValue(3 - i), lighting.GameValue(4 - i), lighting.GameValue(5 - i)));
            var dark = lum <= FollowNoLightLum && !(other > FollowNoLightLum);
            var handsOver = followPlace.HandsOver(areaKey, hours, !dark, now);
            if (!float.IsFinite(lum) || lum < 0f || lum > 64f) followWhy = "The game's light values aren't usable now: by the sun's height meanwhile.";
            else if (dark && !handsOver)
                followWhy = "This place has no sun or moon light at all (a room lit by its lamps): by the sun's height here, as before.";
            else
            {
                followKey = lum * mult * fade;
                raw = FollowAmount(followKey, config.Moonlight, out followStops);
                followWhy = "";
            }
        }
        followRaw = raw;
        var to = float.IsFinite(raw) ? raw : nightNow;
        if (!float.IsFinite(followNight) || dt > 1.0) followNight = to;
        else followNight += (to - followNight) * (float)(1.0 - Math.Exp(-dt / FollowEaseSeconds));
        return followCompare ? nightNow : followNight;
    }

    internal const float FollowNoLightLum = 0.001f;
    /// <summary>The night amount for a main light of `key` (the game's luminance after Lightwarden's scaling).</summary>
    internal static float FollowAmount(float key, float moonlight, out float stopsUnder)
    {
        var dim = MathF.Max(FollowMoonClearLum * Math.Clamp(float.IsFinite(moonlight) ? moonlight : 1f, 0f, 4f), 1e-4f);
        var span = MathF.Max(MathF.Log2(FollowBrightLum / dim), 1f);
        if (!float.IsFinite(key) || key <= 1e-6f) { stopsUnder = float.PositiveInfinity; return 1f; }
        stopsUnder = MathF.Log2(FollowBrightLum / key);
        return Math.Clamp(stopsUnder / span, 0f, 1f);
    }

    /// <summary>The eyes' value sent to the add-on.</summary>
    private float RimScaleNow()
    {
        if (!(LwOn && config.LightingTweaks)) return -1f;
        var k = Math.Clamp(float.IsFinite(config.GearRim) ? config.GearRim : 1f, 0f, 2f);
        return Math.Clamp((config.GearRimFollow ? Math.Clamp(camLightNow, 0f, 2f) : 1f) * k, 0f, 2f);
    }

    /// <summary>World ambient as sent to the add-on (PublishShadows' worldAmbient).</summary>
    private float WorldAmbientSent() =>
        LwOn && testWorldAmbientOff ? 0f
        : ovSky != 1f ? Math.Clamp((config.LightingTweaks ? worldAmbientNow * areaAmbientNow : 1f) * ovSky, 0f, 2f)
        : LwOn && config.LightingTweaks ? worldAmbientNow * areaAmbientNow : 1f;

    /// <summary>Gear's sphere-map shine sent to the add-on (the settings block's 1592).</summary>
    private float ShineNow() => ScaleNow(config.ShineFollow, WorldAmbientSent(), config.Shine);

    /// <summary>The eyes' emissive (1596).</summary>
    private float EyeEmissiveNow() => ScaleNow(config.EyeEmissiveFollow, camLightNow, config.EyeEmissive);

    private float ScaleNow(bool follow, float light, float strength)
    {
        if (!(LwOn && config.LightingTweaks)) return -1f;
        var k = Math.Clamp(float.IsFinite(strength) ? strength : 1f, 0f, 2f);
        var v = Math.Clamp((follow ? Math.Clamp(float.IsFinite(light) ? light : 1f, 0f, 2f) : 1f) * k, 0f, 2f);
        return Math.Abs(v - 1f) < 0.001f ? -1f : v;
    }

    private float EyeScaleNow()
    {
        if (!(LwOn && config.LightingTweaks && config.CameraLightEyes)) return -1f;
        var cam = Math.Clamp(camLightNow, 0f, 2f);
        var k = Math.Clamp(float.IsFinite(config.CameraLightEyesStrength) ? config.CameraLightEyesStrength : 1f, 0f, 1f);
        return cam <= 0f ? (k > 0f ? 0f : 1f) : MathF.Pow(cam, k);
    }

    private void UpdateArea(bool lightingOn)
    {
        var inWorld = state != "Not logged in" && state != "Loading";
        if (inWorld && Gm(GameFeature.Area) && !areaBroken)
        {
            try { areaSet = Area.CurrentEnvSet(); }
            catch (Exception ex) { areaBroken = true; areaSet = ""; Log.Error(ex, "Lightwarden: area lookup failed; area lighting turned off."); }
            var territory = SettingsZoneNow();
            if (territory != areaKeyTerritory || !ReferenceEquals(areaSet, areaKeySet))
            {
                areaKeyTerritory = territory;
                areaKeySet = areaSet;
                areaKey = territory.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|" + areaSet;
            }
        }
        else if (!inWorld) { areaKey = ""; areaSet = ""; areaKeySet = null; }
        var sun = 1f; var moon = 1f; var ambient = 1f; var fake = 1f;
        if (lightingOn && config.LightingTweaks && config.LightEditsOn && areaKey.Length > 0)
        {
            lock (settingsLock)
            {
                if (config.AreaLights.TryGetValue(areaKey, out var a))
                {
                    sun = Math.Clamp(a.Sun, 0f, 2f);
                    moon = Math.Clamp(a.Moon, 0f, 2f);
                    ambient = Math.Clamp(a.Ambient, 0f, 2f);
                    fake = Math.Clamp(a.FakeSpec, 0f, 2f);
                }
            }
        }
        var now = Environment.TickCount64;
        var dt = areaLastTick == 0 ? 1.0 : Math.Clamp((now - areaLastTick) / 1000.0, 0.0, 1.0);
        areaLastTick = now;
        var k = (float)(1.0 - Math.Exp(-dt / 0.6));
        if (!inWorld) k = 1f;
        areaSunNow += (sun - areaSunNow) * k;
        areaMoonNow += (moon - areaMoonNow) * k;
        areaAmbientNow += (ambient - areaAmbientNow) * k;
        areaFakeNow += (fake - areaFakeNow) * k;
        if (MathF.Abs(areaSunNow - sun) < 0.002f) areaSunNow = sun;
        if (MathF.Abs(areaMoonNow - moon) < 0.002f) areaMoonNow = moon;
        if (MathF.Abs(areaAmbientNow - ambient) < 0.002f) areaAmbientNow = ambient;
        if (MathF.Abs(areaFakeNow - fake) < 0.002f) areaFakeNow = fake;
    }

    private void UpdateSceneLights()
    {
        if (!sceneLightsBroken)
        {
            var inWorld = state != "Not logged in" && state != "Loading" && !fadeHeld;
            lightZone = ZoneNow;
            var settingsZone = SettingsZoneNow();
            if (lightZone != lightZoneCached || settingsZone != lightSettingsZoneCached || lightSettingsDirty)
            {
                if (lightSettingsDirty && !sceneLightsShown) sceneLights.ScanSoon();
                lightSettingsDirty = false;
                lightZoneCached = lightZone;
                lightSettingsZoneCached = settingsZone;
                var prefix = SceneLights.ZoneKey(settingsZone, "");
                var any = false;
                lock (settingsLock) foreach (var k in config.LightStrength.Keys) if (k.StartsWith(prefix, StringComparison.Ordinal)) { any = true; break; }
                lightZoneHasSettings = any;
            }
            var cam = haveSnapshot ? current.CameraOrigin : Vector3.Zero;
            var player = haveSnapshot ? current.CameraLookAt : cam;
            sceneLights.AutoOn = LwOn && config.LampShadows;
            sceneLights.AutoCount = Math.Clamp(config.LampShadowCount, 1, SceneLights.MaxLamps);
            if (!(config.Enabled && config.LampBake) || lightZone != lampBakeLiveZone) lampBakeLive = false;
            if (!lampBakeLive && config.Enabled && config.LampBake && !lampBakeBroken && lampBake.Published &&
                atmos.TryReadLampBake(out var lbr) && (lbr.Status & 66u) == 66u && lbr.FileSeq == lampBake.Seq)
            { lampBakeLive = true; lampBakeLiveZone = lightZone; }
            sceneLights.AutoBitsRaw = SceneLights.BitsFor(lampBakeLive ? 1 : config.LampShadowKind);
            sceneLights.AutoMaxRange = Math.Clamp(config.LampShadowMaxRange, 2f, 100f);
            sceneLights.AutoClearance = Math.Clamp(config.LampShadowClearance, 0.1f, 3f);
            sceneLights.FixtureAuto = config.LampFixtureAuto && FixtureProbeUsable;
            sceneLights.FixtureClearSmall = config.LampFixtureClear;
            if (bridge != null && sceneLights.FixtureAuto && LwOn && config.LampShadows && config.LampShadowKind != 1)
            {
                var n = bridge.ReadLampProbes(lampProbes);
                sceneLights.SetProbes(lampProbes.AsSpan(0, n));
            }
            try
            {
                nightDimHere = NightDimZone(lightZone) || NightDimZone(lightSettingsZone);
                nightDimActive = LwOn && config.LightingTweaks && config.NightLampLess < 0.995f && nightDimHere && inWorld
                                 && sunAngle.NightAmount > 0.001f;
                lampBake.SortOnly = nightDimActive;
                sceneLights.DimOf = nightDimActive ? (lampDimOf ??= new Func<string, bool, float>(LampDimOf)) : null;
                sceneLights.EditsOf = lightEditsHere ??= new Action<Dictionary<string, SceneLights.Edit>>(LightEditsHere);
                lampBake.SwitchedSpot ??= sceneLights.IsSwitched;
                lampBake.GameIntensityOf ??= sceneLights.GameIntensityHeld;
                lampBake.GamePlaceOf ??= sceneLights.GamePlace;
                sceneLights.TrulyOff = config.LightsTrulyOff;
                PartTimes.At("sceneLights.Update");
                sceneLights.Update(inWorld && Gm(GameFeature.SceneLights), lightZone, sceneLightsShown, (lightZoneHasSettings && config.LightEditsOn || nightDimActive) && LwOn, cam, player);
                PartTimes.At("sceneLights.Apply");
                sceneLights.Apply(LwOn, false);
                PartTimes.At("lampBake.Frame");
            }
            catch (Exception ex) { sceneLightsBroken = true; Log.Error(ex, "Lightwarden: light controls failed; turned off."); }
            if (!lampBakeBroken)
            {
                try
                {
                    lampBake.On = config.Enabled && config.LampBake && Gm(GameFeature.LampBake);
                    lampBake.Reach = Math.Clamp(config.LampBakeReach, 10f, 80f);
                    lampBake.MaxRange = Math.Clamp(config.LampShadowMaxRange, 2f, 100f);
                    lampBake.NoLampToo = config.LampBakeNoLamp;
                    lampBake.BetweenToo = config.LampBakeBetween;
                    lampBake.CutOuts = config.LampBakeCutOuts;
                    lampBake.TerrainOn = config.LampBakeTerrain;
                    lampBake.ShapesRound = config.Enabled && config.Gi && config.WorldGi && config.GiLamps && AddonMinorNow >= WorldGiAddonMinor;
                    lampBake.WorldRound = RtHoldsWorld && !RtHoldsZone || MateShapes;
                    lampBake.ZoneOn = RtHoldsZone;
                    lampBake.Between = state == "Loading" || fadeHeld; lampBake.ZoneShared = InHouse;
                    lampBake.ZoneLists = rtZoneLists;
                    lampBake.ZoneLampsOn = RtHoldsZoneLamps;
                    lampBake.WorldDynamic = RtHoldsWorld && rtDynamic && rtCapsDynamic;
                    lampBake.WorldTextures = RtHoldsWorld;
                    lampBake.WorldReach = Math.Clamp(MateShapes ? config.MateRange + LampBake.ShapesMove + 4f : rtWorldReach, LampBake.WorldReachMin,
                        LampBake.WorldReachMax);
                    lampBake.GlowOn = config.Enabled && config.GiLamps && Gm(GameFeature.LampBake);
                    lampBake.GlowSkipLit = config.GiLampsSkipLit;
                    lampBake.AddonMinor = AddonMinorNow;
                    lampBake.GlowStrength = Math.Clamp(config.GiLampsStrength, 0f, 64f);
                    lampBake.GlowWithin = Math.Clamp(config.GiLampsReach, 20f, 150f);
                    lampBake.GlowFollowObject = config.GiLampsFollow;
                    lampBake.GlowUserScale = glowUserScaleOf ??= new Func<string, bool, float>(GlowUserScaleOf);
                    lampBake.GlowPeakCap = LampBake.GlowPeakCapNow(config.GiLampsPeakCap, testGlowStrengthsOff);
                    lampBake.GlowEmberScale = LampBake.GlowEmberNow(config.GiLampsEmbers, testGlowStrengthsOff);
                    lampBake.GlowFront = config.GiLampsFront;
                    lampBake.ByGlowDist = float.IsFinite(config.ByGlowDist) ? Math.Clamp(config.ByGlowDist, LampBake.ByGlowMin, LampBake.ByGlowMax) : LampBake.ByGlowDefault;
                    lampBake.WindowTakesLights = config.GiLampsWindowHue && !testGlowStrengthsOff;
                    lampBake.KeepByGlow = config.NightKeepByGlow;
                    lampBake.GlowCap = atmos.TryReadGiLamps(out var glr) && glr.MaxLamps > 0 ? (int)Math.Min(glr.MaxLamps, (uint)LampBake.MaxGlowLamps) : 64;
                    lampBake.ViewFov = haveSnapshot ? current.FoV : 0f;
                    lampBake.ViewAspect = haveSnapshot ? current.AspectRatio : 0f;
                    lampBake.Relaxed = !window.IsOpen && !config.LampBakeShow;
                    if (atmos.TryReadLampBake(out var lbData)) lampBake.AddonReadsData = (lbData.Status & 576u) == 576u;
                    lampBake.Frame(inWorld && Gm(GameFeature.LampBake), lightZone, cam, player, Data, lampBakeOverrideOf ??= new Func<string, int>(LampBakeOverrideOf));
                }
                catch (Exception ex) { lampBakeBroken = true; Log.Error(ex, "Lightwarden: the lamp bake failed; turned off."); }
            }
        }
        sceneLightsShown = false;
    }

    private float LampDimOf(string key, bool hasOwn)
    {
        var hash = key.IndexOf('#');
        if (hasOwn || !lampBake.IsLampLess(hash >= 0 ? key[..hash] : key)) return 1f;
        return 1f + (Math.Clamp(config.NightLampLess, 0f, 1f) - 1f) * Math.Clamp(sunAngle.NightAmount, 0f, 1f);
    }

    private uint SettingsZoneNow()
    {
        var t = ZoneNow;
        lock (zoneLock)
        {
            if (t != settingsZoneOf || zoneEditsDirty)
            {
                zoneEditsDirty = false;
                settingsZoneOf = t;
                lightSettingsZone = SettingsZoneFor(t);
            }
            return lightSettingsZone;
        }
    }

    private void UpdateMapZone()
    {
        var game = (uint)Client.TerritoryType;
        mapZoneGame = game;
        if (!config.MapZoneInReplays || mapZoneBroken || state == "Not logged in" || state == "Loading"
            || !MapZoneReader.Read(out var layout, out var lz, out var terrain, out var level))
        {
            mapZone = game; mapZoneLayout = 0; mapZoneHow = (int)MapZone.How.Game; mapZoneFolder = ""; mapZoneKeyGame = uint.MaxValue;
            return;
        }
        mapZoneLayout = lz;
        var cut = state == "Cutscene";
        if (layout == mapZoneKeyLayout && terrain == mapZoneKeyTerrain && level == mapZoneKeyLevel && game == mapZoneKeyGame && lz == mapZoneKeyLayoutZone
            && cut == mapZoneKeyCut) return;
        mapZoneKeyLayout = layout; mapZoneKeyTerrain = terrain; mapZoneKeyLevel = level; mapZoneKeyGame = game; mapZoneKeyLayoutZone = lz; mapZoneKeyCut = cut;
        uint folderZone = 0, levelZone = 0; var folder = "";
        if (cut && (lz == 0 || lz == game))
        {
            if (level != 0)
            {
                folder = MapZone.FolderOfBg(MapZoneReader.LevelPath());
                if (folder.Length > 0) levelZone = ZoneOfMapFolder(folder, game);
            }
            if (levelZone == 0 && terrain != 0)
            {
                folder = MapZone.FolderOfTerrainPath(MapZoneReader.TerrainPath());
                if (folder.Length > 0) folderZone = ZoneOfMapFolder(folder, game);
            }
        }
        var zone = MapZone.Decide(game, lz, levelZone, folderZone, cut, out var how);
        if (!cut && lz != 0 && lz != game && !mapZoneLoggedOutside)
        {
            mapZoneLoggedOutside = true;
            Log.Information($"Lightwarden: the loaded map says zone {lz} while the game says {game}, outside a cutscene: the game's is used.");
        }
        if ((how != MapZone.How.Game || mapZoneHow != (int)MapZone.How.Game) && (zone != mapZone || (int)how != mapZoneHow))
            Log.Information(how == MapZone.How.Game ? $"Lightwarden: back to the game's own zone, {game}."
                : $"Lightwarden: the game says zone {game}, the map loaded is zone {zone}'s (from the "
                  + (how == MapZone.How.Layout ? "layout's number" : how == MapZone.How.Level ? $"level file's folder, {folder}" : $"terrain's folder, {folder}")
                  + "): going by it.");
        mapZone = zone; mapZoneHow = (int)how; mapZoneFolder = folder;
    }

    private uint ZoneOfMapFolder(string folder, uint game)
    {
        lock (zoneLock)
        {
            if (mapFamiliesBroken) return 0;
            try
            {
                if (mapFamilies == null) LoadMapFamilies();
                if (mapFolders == null)
                {
                    var lists = new Dictionary<string, List<uint>>(StringComparer.Ordinal);
                    foreach (var kv in zoneMapInfo)
                    {
                        var f = MapZone.FolderOfBg(kv.Value.Bg);
                        if (f.Length == 0) continue;
                        if (!lists.TryGetValue(f, out var l)) lists[f] = l = new List<uint>();
                        l.Add(kv.Key);
                    }
                    var folders = new Dictionary<string, uint[]>(StringComparer.Ordinal);
                    foreach (var kv in lists) folders[kv.Key] = kv.Value.ToArray();
                    mapFolders = folders;
                }
                var own = zoneMapInfo.TryGetValue(game, out var gi) ? MapZone.FolderOfBg(gi.Bg) : "";
                if (folder == own || !mapFolders.TryGetValue(folder, out var zones)) return 0;
                return MapZone.PickForFolder(zones, t => zoneMapInfo.TryGetValue(t, out var i) ? i.Use : uint.MaxValue);
            }
            catch (Exception ex)
            {
                mapFamiliesBroken = true;
                Log.Warning($"Lightwarden: couldn't read which zones share a map ({ex.Message}): each zone keeps its own light edits.");
                return 0;
            }
        }
    }

    private uint SkyZoneFor(uint zone)
    {
        if (skyCopiesWas != config.SkyInCopies) { skyCopiesWas = config.SkyInCopies; skyZoneOf.Clear(); }
        if (!config.SkyInCopies) return zone;
        if (skyZoneOf.TryGetValue(zone, out var s)) return s;
        s = zone;
        if (!Overcast.ZoneOn(zone, OvercastZoneUse(zone)))
            lock (zoneLock)
            {
                if (!mapFamiliesBroken)
                    try
                    {
                        if (mapFamilies == null) LoadMapFamilies();
                        if (zoneMapInfo.TryGetValue(zone, out var info) && info.Bg.Length > 0 && mapFamilies!.TryGetValue(info.Bg, out var family))
                            s = MapZone.SkyZone(zone, family, z => Overcast.ZoneOn(z, zoneMapInfo.TryGetValue(z, out var i) ? i.Use : uint.MaxValue));
                    }
                    catch (Exception ex)
                    {
                        mapFamiliesBroken = true;
                        Log.Warning($"Lightwarden: couldn't read which zones share a map ({ex.Message}): each zone keeps its own light edits.");
                    }
            }
        skyZoneOf[zone] = s;
        return s;
    }

    /// <summary>For the window and the capture.</summary>
    internal string MapZoneStatusText()
    {
        uint game = mapZoneGame, zone = ZoneNow, lz = mapZoneLayout;
        if (!config.MapZoneInReplays) return $"Off: everything goes by the game's zone number ({game}).";
        if (mapZoneBroken) return "The loaded map couldn't be read (see dalamud.log): the game's zone number is used.";
        if (zone == game) return $"Now: zone {game}, the game's own (the loaded map's number: {lz}).";
        return $"Now: the game says zone {game} ({ZoneName(game)}), but the map loaded is zone {zone}'s ({ZoneName(zone)}), found by the "
            + ((MapZone.How)mapZoneHow == MapZone.How.Layout ? "loaded map's own number"
               : (MapZone.How)mapZoneHow == MapZone.How.Level ? $"loaded level file's folder ({mapZoneFolder})" : $"loaded ground's folder ({mapZoneFolder})")
            + ": going by it.";
    }

    private uint SettingsZoneFor(uint territory)
    {
        if (mapFamiliesBroken) return territory;
        try
        {
            if (mapFamilies == null) LoadMapFamilies();
            if (!zoneMapInfo.TryGetValue(territory, out var info) || info.Bg.Length == 0 || !mapFamilies!.TryGetValue(info.Bg, out var family)
                || family.Length <= 1) return territory;
            var counts = ZoneEditCounts(family);
            return SceneLights.PickSettingsZone(territory, family, t => zoneMapInfo.TryGetValue(t, out var i) ? i.Use : uint.MaxValue,
                                                t => counts.TryGetValue(t, out var n) ? n : 0);
        }
        catch (Exception ex)
        {
            mapFamiliesBroken = true;
            Log.Warning($"Lightwarden: couldn't read which zones share a map ({ex.Message}): each zone keeps its own light edits.");
            return territory;
        }
    }

    private void LoadMapFamilies()
    {
        var lists = new Dictionary<string, List<uint>>(StringComparer.Ordinal);
        var sheet = Data.GetExcelSheet<Lumina.Excel.Sheets.TerritoryType>();
        foreach (var row in sheet)
        {
            var bg = row.Bg.ExtractText();
            zoneMapInfo[row.RowId] = (bg, row.TerritoryIntendedUse.RowId);
            if (bg.Length == 0) continue;
            if (!lists.TryGetValue(bg, out var l)) lists[bg] = l = new List<uint>();
            l.Add(row.RowId);
        }
        var families = new Dictionary<string, uint[]>(StringComparer.Ordinal);
        foreach (var kv in lists) families[kv.Key] = kv.Value.ToArray();
        mapFamilies = families;
        Log.Information($"Lightwarden: {zoneMapInfo.Count} zones, {families.Count} maps ({families.Count(f => f.Value.Length > 1)} with copies).");
    }

    private Dictionary<uint, int> ZoneEditCounts(uint[] zones)
    {
        var want = new HashSet<uint>(zones);
        var counts = new Dictionary<uint, int>();
        void Count(IEnumerable<string> keys)
        {
            foreach (var k in keys)
            {
                var bar = k.IndexOf('|');
                if (bar <= 0 || !uint.TryParse(k.AsSpan(0, bar), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var t)
                    || !want.Contains(t)) continue;
                counts[t] = counts.TryGetValue(t, out var n) ? n + 1 : 1;
            }
        }
        lock (settingsLock)
        {
            Count(config.LightStrength.Keys); Count(config.LampBakeOverride.Keys); Count(config.AreaLights.Keys);
            Count(config.GlowLampStrength.Keys);
            Count(config.OwnLights.Keys);
        }
        return counts;
    }

    private string ZoneName(uint territory)
    {
        lock (zoneLock)
        {
            if (zoneNames.TryGetValue(territory, out var known)) return known;
            var text = $"zone {territory}";
            try
            {
                var sheet = Data.GetExcelSheet<Lumina.Excel.Sheets.TerritoryType>();
                if (sheet.TryGetRow(territory, out var row))
                {
                    var name = row.PlaceName.ValueNullable?.Name.ExtractText() ?? "";
                    if (name.Length > 0) text = $"{name} ({territory})";
                }
            }
            catch { }
            zoneNames[territory] = text;
            return text;
        }
    }

    private bool NightDimZone(uint territory)
    {
        if (nightDimZones.TryGetValue(territory, out var ok)) return ok;
        ok = false;
        try
        {
            var sheet = Data.GetExcelSheet<Lumina.Excel.Sheets.TerritoryType>();
            if (sheet != null && sheet.TryGetRow(territory, out var row))
            {
                var use = row.TerritoryIntendedUse.RowId;
                ok = use == 0 || use == 1 || use == 13;
            }
        }
        catch (Exception ex) { Log.Warning($"Lightwarden: couldn't read zone {territory}'s kind for the night dimming: {ex.Message}"); }
        nightDimZones[territory] = ok;
        return ok;
    }

    private int LampBakeOverrideOf(string key)
    {
        if (!config.LightEditsOn) return 0;
        lock (settingsLock) return ZoneEntry(config.LampBakeOverride, lightSettingsZone, key, out var v) ? v : 0;
    }

    private static bool ZoneEntry<T>(Dictionary<string, T> of, uint zone, string key, out T v)
    {
        v = default!;
        if (of.Count == 0) return false;
        Span<char> k = stackalloc char[96];
        if (key.Length > 80 || !zone.TryFormat(k, out var n, default, System.Globalization.CultureInfo.InvariantCulture)
            || !of.TryGetAlternateLookup<ReadOnlySpan<char>>(out var at)) return of.TryGetValue(SceneLights.ZoneKey(zone, key), out v!);
        k[n++] = '|';
        key.CopyTo(k[n..]);
        return at.TryGetValue(k[..(n + key.Length)], out v!);
    }

    private Action<Dictionary<string, SceneLights.Edit>>? lightEditsHere;
    private readonly List<(string Entry, string Light, int Bar)> lightEditsKnown = new();
    private object? lightEditsOf;
    private uint lightEditsZone = uint.MaxValue;
    private int lightEditsCount, lightEditsAge;
    private const int LightEditsAgain = 10;
    private void LightEditsHere(Dictionary<string, SceneLights.Edit> to)
    {
        if (!config.LightEditsOn) { to.Clear(); return; }
        lock (settingsLock)
        {
            var all = config.LightStrength;
            var known = ReferenceEquals(all, lightEditsOf) && all.Count == lightEditsCount && lightEditsZone == lightSettingsZone
                        && ++lightEditsAge < LightEditsAgain;
            if (known && Read()) return;
            lightEditsOf = all; lightEditsCount = all.Count; lightEditsZone = lightSettingsZone; lightEditsAge = 0;
            lightEditsKnown.Clear();
            var prefix = SceneLights.ZoneKey(lightSettingsZone, "");
            foreach (var k in all.Keys)
            {
                if (!k.StartsWith(prefix, StringComparison.Ordinal)) continue;
                var bar = k.IndexOf('|', prefix.Length);
                lightEditsKnown.Add((k, bar < 0 ? k[prefix.Length..] : k[prefix.Length..bar], bar));
            }
            Read();

            bool Read()
            {
                to.Clear();
                foreach (var (entry, light, bar) in lightEditsKnown)
                {
                    if (!all.TryGetValue(entry, out var v)) return false;
                    if (!to.TryGetValue(light, out var e)) e = SceneLights.Edit.None;
                    e.Take(bar < 0 ? default : entry.AsSpan(bar), v);
                    to[light] = e;
                }
                return true;
            }
        }
    }

    private Func<string, bool, float>? glowUserScaleOf;
    private float GlowUserScaleOf(string key, bool window)
    {
        if (testGlowStrengthsOff) return 1f;
        var s = 1f;
        if (window)
        {
            var w = config.GiLampsWindows;
            s = float.IsFinite(w) ? Math.Clamp(w, 0f, 4f) : 1f;
        }
        if (config.GlowLampStrength.Count == 0 || !config.LightEditsOn) return s;
        float own;
        lock (settingsLock)
            if (!ZoneEntry(config.GlowLampStrength, lightSettingsZone, key, out own)) return s;
        return s * (float.IsFinite(own) ? Math.Clamp(own, 0f, 4f) : 1f);
    }

    private void ClearLightTests()
    {
        testSunMoonOff = testFillOff = testWorldAmbientOff = testGiOff = testReflOff = testFakeSpecOff = false;
        testGlowStrengthsOff = false;
        testCharaShadowOld = false;
        testThicknessOld = false;
        overcastTestClear = overcastTestOn = false;
        sceneLights.AllOffTest = false;
        sceneLights.SpecOffTest = false;
        sceneView = 0;
    }

    internal readonly HexPicker hexPicker = new();
    public void Dispose()
    {
        loaded = false;
        WarmEnd();
        PlacesEnd();
        try { hexPicker.Dispose(); } catch { }
        UnloadStep("the window", () =>
        {
            PluginInterface.UiBuilder.Draw -= HomeDraw;
            PluginInterface.UiBuilder.Draw -= MadeOverlay.Draw;
            try { homeStop.Cancel(); } catch {   }
            PluginInterface.UiBuilder.Draw -= windows.Draw;
            PluginInterface.UiBuilder.Draw -= DrawCapsuleOverlay;
            PluginInterface.UiBuilder.Draw -= DrawFeetOverlay;
            PluginInterface.UiBuilder.Draw -= DrawLampBakeOverlay;
            PluginInterface.UiBuilder.Draw -= DrawLightPickOverlay;
            PluginInterface.UiBuilder.Draw -= DrawGposeFocusOverlay;
            PluginInterface.UiBuilder.Draw -= DrawUpright; UprightEnd();
            PluginInterface.UiBuilder.OpenMainUi -= Open;
            PluginInterface.UiBuilder.OpenConfigUi -= Open;
        });
        UnloadStep("the command", () => Commands.RemoveHandler(Command));
        UnloadStep("the short command", () => { if (commandShortAdded) Commands.RemoveHandler(CommandShort); commandShortAdded = false; });
        UnloadStep("the window system", () => windows.RemoveAllWindows());
        UnloadStep("the cost sweep (every setting back)", () => StopSweep("the plugin unloaded"));
        UnloadStep("the activity's own quality", ActivityOff);
        UnloadStep("path tracing's switches", RtSaveLast);
        UnloadStep("saving the settings", () => { if (configDirty || ovSavePending) SaveConfigNow(); });
        UnloadStep("the LUTs", () => luts.Dispose());
        UnloadStep("the ReShade controls", () => fx.Dispose());
        UnloadStep("what a patch broke's report", () => patchWatch.Dispose());
        UnloadStep("the lamp bake's reading and writing", () => lampBake.Stop());
        UnloadStep("the fog's settings", () => atmos.Dispose());
        UnloadStep("the frame update", () => { Framework.Update -= Update; });
        UnloadStep("the game's copies", GameCopiesEnd);
        UnloadStep("what holds the frames back", CardLimitEnd);
        UnloadStep("the call at the end of Dalamud's picture", () =>
        {
            if (Framework.IsFrameworkUnloading || Framework.IsInFrameworkUpdateThread) MadeOverlay.Remove();
            else if (!Framework.RunOnFrameworkThread(MadeOverlay.Remove).Wait(3000)) Log.Warning("Lightwarden: the call at the end of Dalamud's picture wasn't taken away within 3 s at the unload.");
        });
        UnloadStep("your own lights", () =>
        {
            if (Framework.IsFrameworkUnloading) return;
            var apart = !Framework.IsInFrameworkUpdateThread;
            var due = false;
            if (!Framework.RunOnFrameworkThread(() => { due = sceneLights.MovesBack(apart); ownLights.LetAllGo("unload"); }).Wait(3000))
                Log.Warning("Lightwarden: your own lights weren't let go within 3 s at the unload.");
            else if (due && !Framework.RunOnTick(() => sceneLights.MoveFlagsBack(), default, 2).Wait(3000))
                Log.Warning("Lightwarden: the moved lights' shadows weren't given back within 3 s at the unload.");
        });
        UnloadStep("the DLSS jitter test (the game's own multiplier back)", DlssJitterRelease);
        UnloadStep("the depth map's shared memory", () => depthBridge.Dispose());
        UnloadStep("the picture's shared memory", () => { GposeSizeRelease(); pic?.Dispose(); pic = null; });
        UnloadStep("Export EXR's shared memory", () => { exr?.Dispose(); exr = null; });
        UnloadStep("the path tracing tab's start file", () => rtGuard?.End());
        UnloadStep("frame generation's start file", () => madeGuard?.End());
        UnloadStep("the next frame prepared ahead", AheadEnd);
        UnloadStep("people's joints' memory", JointsEnd);
        UnloadStep("the game's helpers", HelpersEnd);
        UnloadStep("the game's draw list", DrawListEnd);
        UnloadStep("how the driver is driven", DrivingEnd);
        UnloadStep("the stars", StarsEnd);
        UnloadStep("people's simpler models", PeopleDetailEnd);
        UnloadStep("the sun's far shadow maps' turns", SunTurnsEnd);
        UnloadStep("the sun's shadow maps' hook", SunLeftEnd);
        UnloadStep("the path tracing tab's shared memory", () => rt.Dispose());
        UnloadStep("the bounced light's shared memory", () => rtLight.Dispose());
        UnloadStep("the weather effects' shared memory", () => weatherFx.Dispose());
        UnloadStep("the footsteps' hook and shared memory", () => { stepHook?.Dispose(); tracksPage.Dispose(); });
        UnloadStep("the companion's shared memory", () => companion.Dispose());
        UnloadStep("the new water's shared memory", () => oneWater.Dispose());
        UnloadStep("frame generation's shared memory", () => madeLink.Dispose());
        UnloadStep("the dust storm's sound", () => { storm?.Dispose(); storm = null; });
        UnloadStep("the trees' clocks' shared memory", () => rtWaves.Dispose());
        UnloadStep("the moving scenery's shared memory", () => rtMoves.Dispose());
        UnloadStep("NVIDIA's and AMD's files", () => extras?.Dispose());
        UnloadStep("the rays' textures", () => { rtTextures?.Dispose(); rtTextures = null; });
        UnloadStep("the rays' lamps", () => { rtLampList?.Dispose(); rtLampList = null; });
        UnloadStep("the roofs' map", () => shelter.Dispose());
        UnloadStep("the mist's terrain", () => mistTerrain.Dispose());
        UnloadStep("the scene callback", () => { hider.BeforeScene = null; });
        UnloadStep("the scene hook", () => hider.Dispose());
        UnloadStep("the environment hook", () => envHook.Dispose());
        UnloadStep("the stacked depth of field's camera hook", () => lensStack.Dispose());
        UnloadStep("the lamp shadow size hook", () => lampSize.Dispose());
        UnloadStep("the shadow map sizes (the game's own back)", () => shadowMaps.Dispose());
        UnloadStep("the foot IK", () => feet.Dispose());
        UnloadStep("the ground from the world's models", () => worldGround.Stop());
        UnloadStep("the step smoothing", () => steps.Dispose());
        UnloadStep("the lighting", ReleaseLighting);
        UnloadStep("the placed lights", () => sceneLights.RestoreAll());
        UnloadStep("the true sun angle", () => sunAngle.Restore());
        UnloadStep("the shared memory", () => bridge?.Dispose());
        UnloadStep("the capsules' shared memory", () => capsules?.Dispose());
    }

    private static void UnloadStep(string what, Action step)
    {
        try { step(); }
        catch (Exception ex) { Log.Error(ex, $"Lightwarden: unloading {what} failed."); }
    }

    private static readonly string[] SoftShadowQualities = { "Fast (16 taps)", "Balanced (24 taps)", "High (32 taps)", "Ultra (48 taps)", "Light (8 taps)" };
    private static readonly int[] SoftShadowQualityOrder = { 4, 0, 1, 2, 3 };

    private static (int Pcf, int Search) SoftShadowTaps(int quality) => quality switch
    {
        0 => (16, 8),
        4 => (8, 4),
        2 => (32, 16),
        3 => (48, 24),
        _ => (24, 12),
    };

    private static (int Rays, int Steps) SoftShadowRayCount(int quality) => quality switch
    {
        4 => (6, 10),
        0 => (8, 10),
        2 => (16, 14),
        3 => (24, 16),
        _ => (12, 12),
    };

    private static readonly string[] AoQualities = { "Low (8 samples)", "Medium (16)", "High (40)", "Very high (72)", "Ultra (112)", "Extreme (192)" };
    private static readonly string[] AoModes = { "GTAO (high contrast, fast)", "Solid angle (smoother, fastest)", "Visibility bitmask (best, slower)", "Bitmask + solid angle (smoother)" };

    internal const uint AoSmoothAddonMinor = 246;
    internal bool AoSmoothAsked => LwOn && config.Ao && config.AoSmoothChara && AddonMinorNow >= AoSmoothAddonMinor;
    internal const uint AoGroundAddon = 30703;
    internal const uint AoFoliageAddon = 30800;
    internal static readonly bool AoFoliageShown = false;
    internal bool AoGroundAsked => LwOn && config.Ao && config.AoSmoothGround && AddonMinorNow >= AoGroundAddon;

    private static string AoStatusText(SharedBridge? b, bool on)
    {
        if (b == null) return "Shared memory not available.";
        if (b.ShadowStatus == 0) return "Add-on not detected.";
        if (!on) return "Off: the game's own AO is used.";
        return b.AoRuns > 0
            ? $"Active: replacing the game's GTAO ({b.AoReaders} lighting draws use it)."
            : "Waiting: set the game's Screen Space Ambient Occlusion to GTAO (Quality or Standard). If it already is, see ReShade.log.";
    }

    private static readonly string[] GiQualities = { "Low (1 direction, 6 steps)", "Medium (2 x 8)", "High (3 x 12)", "Ultra (4 x 16)" };

    private static string GiStatusText(SharedBridge? b, bool on)
    {
        if (b == null) return "Shared memory not available.";
        if (b.ShadowStatus == 0) return "Add-on not detected.";
        if (!on) return "Off.";
        return b.GiRuns > 0
            ? $"Active: adding bounce light ({b.GiReaders} material draws use it)."
            : "Waiting: keep the game's Screen Space Ambient Occlusion on GTAO. If it already is, see ReShade.log (and Lightwarden-GI-errors.txt if it exists).";
    }

    private static bool RaysRest(Plugin p, RaysPart part, bool say = false, string more = "")
    {
        if (!p.RaysDo(part)) return false;
        if (say)
        {
            ImGui.PushTextWrapPos(0f);
            Ui.TextDisabled("Grey: path tracing does this now (\"" + RaysSwitch(part) + "\" on the Path tracing page)." + more);
            ImGui.PopTextWrapPos();
        }
        ImGui.BeginDisabled();
        return true;
    }
    private static void RaysEnd(bool rests) { if (rests) ImGui.EndDisabled(); }

    private static bool DrawGi(Plugin p, Configuration c)
    {
        var changed = false;
        if (Ui.Pg("gi"))
        {
            Help("Screen-space global illumination inside the game's frame: light bouncing off sunlit and lamp-lit surfaces onto "
                + "their surroundings, coloured by what it bounces off. It is added to the game's own diffuse light, so the game multiplies it "
                + "by each surface's colour, and fog, water and particles stay on top. Takes the place of a ReShade GI effect: turn any other GI off while using this.");
            Ui.TextDisabled("Keep the game's Screen Space Ambient Occlusion on GTAO.");
            Ui.TextDisabled(GiStatusText(p.bridge, c.Gi && c.Enabled));
            changed |= Ui.Checkbox("Lightwarden GI", ref c.Gi);
            if (ImGui.IsItemHovered()) Ui.Tip("Light bounces off the ground and walls onto everything nearby, and glowing things light their surroundings."
                + "\nCost: Heavy (one of Lightwarden's largest).");
            var byRays = RaysRest(p, RaysPart.Gi, true, " Leave \"Lightwarden GI\" on: the rays' light goes in through it.");
            changed |= Ui.SliderFloat("Intensity##gi", ref c.GiIntensity, 0f, 4f, "%.2f");
            changed |= Ui.SliderFloat("Radius (m)##gi", ref c.GiRadius, 0.5f, 15f, "%.1f");
            if (ImGui.IsItemHovered()) Ui.Tip("How far light can travel to bounce. Larger = broader colour bleeding, noisier.");
            changed |= Ui.SliderFloat("Thickness (m)##gi", ref c.GiThickness, 0.05f, 3f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("How thick objects are assumed to be. Higher = more light blocked behind objects.");
            changed |= Ui.SliderFloat("Second bounce##gi", ref c.GiBounce, 0f, 1f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("Lets bounced light bounce again (uses last frame's result).");
            RaysEnd(byRays);
            changed |= Ui.SliderFloat("Light from effects##gi", ref c.GiEffects, 0f, 4f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("Spells, glowing mounts, fire and other effects light what's around them while they're on screen. 0 is off.");
            if (ShowRefinements)
            {
                ImGui.Indent();
                if (p.AddonMinorNow < FogClothAddon) ImGui.BeginDisabled();
                changed |= Ui.Checkbox("Effects light ignores fog##gifxfog", ref c.GiEffectsAfterFog);
                if (p.AddonMinorNow < FogClothAddon) ImGui.EndDisabled();
                if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                    Ui.Tip("Only what spells, fire and other effects add counts as their light, not the glow of fog or mist. "
                        + "Off: a misty doorway can light the room next to it.\nCost: Almost free (one small copy of the screen).");
                ImGui.Unindent();
            }
            changed |= Ui.SliderFloat("Light from glowing surfaces##gi", ref c.GiGlow, 0f, 12f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("Lanterns, lit windows, crystals and other glowing things light their surroundings, from the game's own glare mask. 1 "
                + "is the glow's real brightness; 0 off.");
            changed |= Ui.SliderFloat("Glow and effect falloff##gi", ref c.GiFalloff, 1f, 2f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("How fast glow light fades with distance. 2 is real inverse-square; lower reaches farther.");
            changed |= Ui.SliderFloat("Glow and effect shadows##gi", ref c.GiGlowShadows, 0f, 1f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("Things between a glow and a surface block its light, softly, like the game's lamp shadows. On-screen things only. 0 "
                + "off, 1 full.");
            changed |= Ui.SliderFloat("Shadow softness##gi", ref c.GiGlowShadowSoft, 0.25f, 4f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("How wide the penumbrae are: 1 = each glow's own size as seen on screen; higher treats glows as "
                + "bigger lights (softer, more washed-out shadows).");
            changed |= Ui.SliderFloat("Shadow thickness (m)##gi", ref c.GiGlowShadowThick, 0.1f, 2f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("Only the front of things is on screen, so how deep they are is a guess. Higher: light passing just "
                + "behind a thin post or a character is blocked too (shadows too long). Lower: light can sneak behind thick things.");
            changed |= Ui.SliderFloat("Ignore bumps lower than (m)##gi", ref c.GiGlowShadowMinHeight, 0.05f, 1f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("Bumps lower than this (grass, pebbles) don't block glow light. Lower gives small things shadows but brings back "
                + "speckles. 0.20 suits most places.");
            changed |= Ui.Checkbox("Glow shadows from every light, shared between pixels##gi", ref c.GiGlowShadowReuse);
            if (ImGui.IsItemHovered()) Ui.Tip("Glow shadows from every light instead of the four strongest, sharing rays between pixels: less flicker.\nCost: about "
                + "the same. Needs glow shadows above 0.");
            if (ShowRetired)
            {
                changed |= Ui.Checkbox("Glow light every other frame (faster)##gi", ref c.GiEffectsHalfRate);
                if (ImGui.IsItemHovered())
                    Ui.Tip("Works out glow light every other frame, saving about half its time. While the camera turns, it lags "
                        + "a frame.");
            }
            if (ShowRefinements)
            {
                changed |= Ui.Checkbox("Glow shadows hold while the camera moves##giglowhist", ref c.GiGlowHistoryFollow);
                if (ImGui.IsItemHovered()) Ui.Tip("Keeps the glow light steady while you walk, so glow shadows don't flicker and light doesn't smear over "
                    + "edges.\nCost: Almost free.");
                if (c.GiGlowHistoryFollow)
                {
                    ImGui.Indent();
                    var ghCmp = p.glowHistoryCompare;
                    if (CompareBox("Compare (left half as before)##giglowhist", ref ghCmp)) p.glowHistoryCompare = ghCmp;
                    if (p.AddonMinorNow < LookStackAddonMinor) Ui.TextDisabled($"(needs the ReShade add-on 1.186; this one is {AddonVer(p.AddonMinorNow)})");
                    ImGui.Unindent();
                }
            }
            byRays = RaysRest(p, RaysPart.Gi);
            if (ShowRefinements)
            {
                if (p.AddonMinorNow < GiFilter2Addon) ImGui.BeginDisabled();
                changed |= Ui.Checkbox("Cleaner, quicker GI filter##gifilter2", ref c.GiFilter2);
                if (p.AddonMinorNow < GiFilter2Addon) ImGui.EndDisabled();
                if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Clips rare hot samples before they flash as bright blotches, "
                    + "follows real changes in the light sooner, and lets lights of different colour bleed into each other less.\n"
                    + "Light that only a few rays ever find gets a little dimmer.\nCost: next to none.");
                if (c.GiFilter2)
                {
                    ImGui.Indent();
                    changed |= Ui.SliderFloat("Strength##gifilter2", ref c.GiFilter2Strength, 0f, 2f, "x %.2f");
                    if (ImGui.IsItemHovered()) Ui.Tip("How hard it clips and how readily it lets go of old light. 1 is as tuned. Higher: fewer blotches "
                        + "and quicker, but dimmer sparse light and more flicker.");
                    var f2Cmp = p.giFilter2Compare;
                    if (CompareBox("Compare (left half as before)##gifilter2", ref f2Cmp)) p.giFilter2Compare = f2Cmp;
                    ImGui.Unindent();
                }
                if (p.AddonMinorNow < GiFastClampAddon) ImGui.BeginDisabled();
                changed |= Ui.Checkbox("Hold the GI to its recent light##gifastc", ref c.GiFastClamp);
                if (p.AddonMinorNow < GiFastClampAddon) ImGui.EndDisabled();
                if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("The GI catches up sooner when the light changes: its long history "
                    + "is held to the last few frames' light instead of to this frame's noisy neighbours. Flickers a little more.\n"
                    + "Cost: Almost free, and about 20 MB of video memory (an estimate).");
                if (c.GiFastClamp)
                {
                    ImGui.Indent();
                    changed |= Ui.SliderFloat("Strength##gifastc", ref c.GiFastClampStrength, 0.25f, 2f, "x %.2f");
                    if (ImGui.IsItemHovered()) Ui.Tip("How tightly it holds. 1 is as tuned. Higher: quicker, but more flicker.");
                    var fcCmp = p.giFastClampCompare;
                    if (CompareBox("Compare (left half as before)##gifastc", ref fcCmp)) p.giFastClampCompare = fcCmp;
                    ImGui.Unindent();
                }
            }
            if (ShowRefinements)
            {
                if (p.AddonMinorNow < GiReviewAddonMinor) ImGui.BeginDisabled();
                changed |= Ui.Checkbox("Moving characters keep their GI##gimoving", ref c.GiMovingHistory);
                if (p.AddonMinorNow < GiReviewAddonMinor) ImGui.EndDisabled();
                if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("On something the camera follows (you running or riding), the GI from earlier "
                    + "frames is kept, so it's steadier and less noisy there. Off: it starts over on anything that moved.\nCost: none.");
            }
            if (p.AddonMinorNow < GiPeopleAddon) ImGui.BeginDisabled();
            changed |= Ui.Checkbox("No light left behind by people##gipeople", ref c.GiPeopleApart);
            if (p.AddonMinorNow < GiPeopleAddon) ImGui.EndDisabled();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("What people and creatures add to the light round them fades within a few frames, so nothing glows on "
                + "behind somebody who runs. The light of everything that stands still is calmer for it, most of all on Low.\nCost: Low (an estimate), and about 20 MB of video memory at "
                + "3440x1440 with DLSS.");
            changed |= Ui.SliderFloat("Sky light (extra, not scaled by Intensity)##gi", ref c.GiSky, 0f, 2f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("Extra light from the visible sky, in its colour, on open upward-facing surfaces. The game's fill already has the sky, "
                + "so keep it low (0-0.2). 0 off.");
            var q = Math.Clamp(c.GiQuality, 0, GiQualities.Length - 1);
            ImGui.SetNextItemWidth(240);
            if (Ui.BeginCombo("Quality##gi", GiQualities[q]))
            {
                for (var i = 0; i < GiQualities.Length; i++)
                    if (ImGui.Selectable(GiQualities[i], i == q)) { c.GiQuality = i; changed = true; }
                ImGui.EndCombo();
            }
            changed |= DrawGiFill(p, c);
            changed |= DrawWorldGi(p, c);
            RaysEnd(byRays);
            if (Ui.SmallButton("Reset GI")) { c.GiIntensity = Defaults.GiIntensity; c.GiRadius = Defaults.GiRadius; c.GiThickness = Defaults.GiThickness; c.GiQuality = Defaults.GiQuality; c.GiBounce = Defaults.GiBounce; c.GiSky = Defaults.GiSky; c.GiEffects = Defaults.GiEffects; c.GiGlow = Defaults.GiGlow; c.GiFalloff = Defaults.GiFalloff; c.GiDebug = Defaults.GiDebug; c.GiDebugGlow = Defaults.GiDebugGlow;
                c.GiGlowShadows = Defaults.GiGlowShadows; c.GiGlowShadowSoft = Defaults.GiGlowShadowSoft; c.GiGlowShadowThick = Defaults.GiGlowShadowThick; c.GiGlowShadowMinHeight = Defaults.GiGlowShadowMinHeight; c.GiGlowShadowReuse = Defaults.GiGlowShadowReuse; c.GiEffectsHalfRate = Defaults.GiEffectsHalfRate;
                c.GiFill = Defaults.GiFill; c.GiFillStrength = Defaults.GiFillStrength; c.GiFillKeepBake = Defaults.GiFillKeepBake; c.GiFillBend = Defaults.GiFillBend; c.GiFillSkyShare = Defaults.GiFillSkyShare; c.GiFillCharSky = Defaults.GiFillCharSky; c.GiFillReflections = Defaults.GiFillReflections; c.GiFillNearRadius = Defaults.GiFillNearRadius;
                c.GiFillCompare = Defaults.GiFillCompare; c.GiFillView = Defaults.GiFillView; c.GiThisFrame = Defaults.GiThisFrame; c.GiThisFrameFill = Defaults.GiThisFrameFill; c.GiThisFrameCompare = Defaults.GiThisFrameCompare;
                c.WorldGi = Defaults.WorldGi; c.WorldGiStrength = Defaults.WorldGiStrength; c.WorldGiCells = Defaults.WorldGiCells; c.WorldGiReach = Defaults.WorldGiReach; c.WorldGiCellPx = Defaults.WorldGiCellPx; c.WorldGiCompare = Defaults.WorldGiCompare; c.WorldGiView = Defaults.WorldGiView;
                c.GiMovingHistory = Defaults.GiMovingHistory; c.WorldGiLamps = Defaults.WorldGiLamps;
                c.GiGlowHistoryFollow = Defaults.GiGlowHistoryFollow;
                c.GiFilter2 = Defaults.GiFilter2; c.GiFilter2Strength = Defaults.GiFilter2Strength;
                c.GiFastClamp = Defaults.GiFastClamp; c.GiFastClampStrength = Defaults.GiFastClampStrength;
                c.GiPeopleApart = Defaults.GiPeopleApart;
                c.GiEffectsAfterFog = Defaults.GiEffectsAfterFog;
                changed = true; }
        }
        if (Ui.Pg("gilamps")) changed |= DrawGiLamps(p, c);
        return changed;
    }

    private static bool DrawGiFill(Plugin p, Configuration c)
    {
        var changed = false;
        if (p.AddonMinorNow < GiFillAddonMinor)
        {
            Ui.TextDisabled("The GI replacing the fill light and bouncing this frame's light need the ReShade add-on 1.20.");
            return false;
        }
        changed |= Ui.Checkbox("The GI replaces the fill light where it sees surfaces (instead of adding to it)##gifill", ref c.GiFill);
        if (ImGui.IsItemHovered()) Ui.Tip("The GI works out how much sky each point can't see behind walls and roofs on screen, and lowers the game's fill by "
            + "that. Needs the GI.\nCost: Medium, and about 60 MB of video memory.");
        if (c.GiFill)
        {
            ImGui.Indent();
            changed |= Ui.SliderFloat("Strength##gifill", ref c.GiFillStrength, 0f, 1f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("How much the fill light is turned down where the GI sees things blocking the sky. 1 = all of it, 0 = not at all "
                + "(Sky light still moves into the fill). No cost.");
            changed |= Ui.Checkbox("Keep the game's own baked shade (no double darkening)##gifill", ref c.GiFillKeepBake);
            if (ImGui.IsItemHovered()) Ui.Tip("On: the fill is lowered only where the GI sees more blocked than the game's baked shade, so enclosed places don't get "
                + "darkened twice. No cost.");
            changed |= Ui.SliderFloat("Bend the fill toward the open side##gifill", ref c.GiFillBend, 0f, 1f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("Fill light comes from where the GI sees the most open space: the open side under an awning, the sky in an alley. "
                + "0 is straight off the surface.\nCost: none.");
            changed |= Ui.SliderFloat("Sky's share of the fill##gifill", ref c.GiFillSkyShare, 0f, 1f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("This share of the scenery's fill becomes the sky's own light, dimmed in enclosed places (0.25 looks like Sky light "
                + "0.1). No cost.");
            ImGui.Indent();
            changed |= Ui.Checkbox("Characters take the sky's share too##gifill", ref c.GiFillCharSky);
            if (ImGui.IsItemHovered()) Ui.Tip("Characters get the same share of sky as the ground at their feet, so they don't glow in caves or go dark beside lit "
                + "ground.\nCost: Almost free.");
            ImGui.Unindent();
            changed |= Ui.SliderFloat("Reflections##gifill", ref c.GiFillReflections, 0f, 1f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("Dims the zone's reflections on scenery by how much they look into the surroundings, using the GI. 0 the game's. No "
                + "cost.");
            changed |= Ui.SliderFloat("Near radius without Lightwarden's AO (m)##gifill", ref c.GiFillNearRadius, 0.25f, 3f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("Only while Lightwarden's AO is off: the game's own AO already darkens what's nearer than this, so the GI only "
                + "counts what's farther. With Lightwarden's AO on, its radius is used and this does nothing. No cost.");
            changed |= CompareBox("Compare (left half: as before)##gifill", ref c.GiFillCompare);
            if (ImGui.IsItemHovered()) Ui.Tip("The left half of the screen keeps the game's fill light and the GI's Sky light as before; the right half "
                + "gets the GI's fill light. No cost.");
            changed |= Ui.Checkbox("Test view (how much sky the GI sees, in grey)##gifill", ref c.GiFillView);
            if (ImGui.IsItemHovered()) Ui.Tip("The scenery shows the GI's far visibility in grey: white where nothing farther than the AO's reach blocks the sky, "
                + "darker where walls and roofs within the GI's radius do. No cost.");
            Ui.TextDisabled(GiFillStatusText(p, c));
            ImGui.Unindent();
        }
        changed |= Ui.Checkbox("Bounce this frame's light (no lag; no glints, fog or particles in the bounce)##githis", ref c.GiThisFrame);
        if (ImGui.IsItemHovered()) Ui.Tip("The GI bounces this frame's light instead of last frame's picture: no lag, but fog, glints and particles no longer "
            + "bounce.\nCost: Low.");
        if (c.GiThisFrame)
        {
            ImGui.Indent();
            changed |= Ui.Checkbox("With the game's fill light##githis", ref c.GiThisFrameFill);
            if (ImGui.IsItemHovered()) Ui.Tip("The game's fill light bounces too, not only direct light. Off: shade bounces much less.\nCost: most of this "
                + "option's cost.");
            changed |= CompareBox("Compare (left half: as before)##githis", ref c.GiThisFrameCompare);
            if (ImGui.IsItemHovered()) Ui.Tip("The left half bounces last frame's picture, the right half this frame's light. The bounce reaches across the middle, "
                + "so the two blend over a few metres there. No cost.");
            Ui.TextDisabled(GiThisFrameStatusText(p, c));
            ImGui.Unindent();
        }
        return changed;
    }

    private static string GiFillStatusText(Plugin p, Configuration c)
    {
        if (!c.Enabled || !c.Gi) return "Needs Lightwarden GI on (above).";
        if (!p.atmos.TryReadGiFill(out var r) || (r.Status & 128u) == 0) return "The add-on hasn't answered yet.";
        if ((r.Status & 1u) == 0) return "Waiting for the add-on to see it.";
        if ((r.Status & 32u) != 0) return "Its shaders failed to compile (Lightwarden-GI-1.20-errors.txt or Lightwarden-Ambient-errors.txt in " + LwData.ShownOrGame + "): the fill light stays the game's.";
        if ((r.Status & 16u) != 0) return "Its textures couldn't be made (out of video memory?): the fill light stays the game's.";
        if ((r.Status & 64u) != 0) return "Waiting for the GI to run (keep the game's Screen Space Ambient Occlusion on GTAO).";
        var sky = (r.Status & 32768u) != 0 ? ", Sky light in it" : "";
        var warn = (r.Status & 8192u) != 0 ? " Some of the scenery missed its Sky light last frame (an ambient draw Lightwarden couldn't take)." : "";
        if ((r.Status & 65536u) != 0) warn += " The reflections' \"Where the screen has nothing: the game's probe\" is off while this is on: its shader with the fill failed (Lightwarden-Ambient-errors.txt in " + LwData.ShownOrGame + ").";
        if (r.Drawn > 0) return $"In use: the scenery's fill light from the GI ({r.Drawn} ambient-pass draw(s) last frame{sky}; near radius {r.NearUsed:0.00} m).{warn}";
        if (r.Seen == 0) return "Waiting for the game's ambient pass (it draws the scenery's fill light).";
        return r.Why switch
        {
            1u => "Waiting for the GI's far visibility this frame (the GI must run at the scene's size).",
            2u => "The ambient pass's shader for it failed (Lightwarden-Ambient-errors.txt in " + LwData.ShownOrGame + "): the game's is used.",
            3u or 4u or 7u => "The ambient pass drawn somewhere Lightwarden doesn't handle: the game's fill light is used there.",
            _ => "Waiting.",
        } + warn;
    }

    private static readonly string[] WorldGiViews = { "Off", "The cache's light alone", "Its cells (a colour each)" };
    private static bool DrawWorldGi(Plugin p, Configuration c)
    {
        var changed = false;
        if (!ShowRetired) return false;
        if (p.AddonMinorNow < WorldGiAddonMinor)
        {
            Ui.TextDisabled("The GI seeing off screen (the world cache) needs the ReShade add-on 1.48.");
            return false;
        }
        changed |= Ui.Checkbox("The GI sees off screen (world cache, experimental)##worldgi", ref c.WorldGi);
        if (ImGui.IsItemHovered()) Ui.Tip("The GI also sees off screen, through a cache of the light round you in the world, now blended between its cells so "
            + "their edges don't show. Needs the GI and \"Lamps light the room from their glow\". With path tracing's \"The world cache's rays through the "
            + "rays' world\" its light also sees characters and moving scenery.\nCost: Medium, and about 15 MB of video memory (an estimate).");
        if (c.WorldGi)
        {
            ImGui.Indent();
            changed |= Ui.SliderFloat("Strength##worldgi", ref c.WorldGiStrength, 0f, 4f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("How much of the cache's bounce light is added where the screen sees nothing (x the GI's Intensity, as its own "
                + "bounce). The sky's part follows Sky light. 0: the cache only takes the sky away under hidden roofs. No cost.");
            changed |= Ui.SliderInt("Cells a frame##worldgi", ref c.WorldGiCells, 1024, 16384);
            if (ImGui.IsItemHovered()) Ui.Tip("How many cells get 8 new rays each frame (new cells first). More: the cache follows changes faster and is "
                + "less noisy; its cost grows with it (the rays are most of it).");
            changed |= Ui.SliderFloat("Reach (m)##worldgi", ref c.WorldGiReach, 8f, 60f, "%.0f");
            if (ImGui.IsItemHovered()) Ui.Tip("How far the cache's rays look for something to bounce light off. A ray that finds nothing sees the sky if it "
                + "rises. Longer: a little more cost.");
            changed |= Ui.SliderFloat("Cell size on screen (pixels)##worldgi", ref c.WorldGiCellPx, 8f, 64f, "%.0f");
            if (ImGui.IsItemHovered()) Ui.Tip("How large a cell is, in pixels on screen (never smaller than 0.25 m). Smaller: finer detail, more cells to "
                + "fill (slower to settle, noisier). No cost of its own.");
            if (p.AddonMinorNow < GiReviewAddonMinor) ImGui.BeginDisabled();
            changed |= Ui.Checkbox("Lamps light the cache##worldgilamps", ref c.WorldGiLamps);
            if (p.AddonMinorNow < GiReviewAddonMinor) ImGui.EndDisabled();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Baked lamps light what the cache sees off screen, so their light bounces round corners and from behind you. "
                + "Needs the lamps' own light.\nCost: Low to Medium near many lamps (a guess). Untested.");
            changed |= CompareBox("Compare (left half: as before)##worldgi", ref c.WorldGiCompare);
            if (ImGui.IsItemHovered()) Ui.Tip("The left half of the screen keeps the GI as before, the right half uses the cache. No cost.");
            var v = Math.Clamp(c.WorldGiView, 0, WorldGiViews.Length - 1);
            ImGui.SetNextItemWidth(240);
            if (Ui.BeginCombo("Test view##worldgi", WorldGiViews[v]))
            {
                for (var i = 0; i < WorldGiViews.Length; i++)
                    if (ImGui.Selectable(WorldGiViews[i], i == v)) { c.WorldGiView = i; changed = true; }
                ImGui.EndCombo();
            }
            if (ImGui.IsItemHovered()) Ui.Tip("The GI alone (as \"Bounce light only\") with, in place of its own, the cache's light at each point as if "
                + "nothing on screen hid it, or a colour for each cell (dark: not updated yet). No cost.");
            Ui.TextDisabled(WorldGiStatusText(p, c));
            ImGui.Unindent();
        }
        return changed;
    }

    private static string WorldGiStatusText(Plugin p, Configuration c)
    {
        if (!c.Enabled || !c.Gi) return "Needs Lightwarden GI on (above).";
        if (!c.GiLamps) return "Needs \"Lamps light the room from their glow (baked)\" on (its shapes are the cache's world).";
        if (!p.atmos.TryReadWorldGi(out var r)) return "The add-on hasn't answered yet (it needs the ReShade add-on 1.48).";
        if ((r.Status & 2u) == 0) return "Waiting for the add-on to see it.";
        if ((r.Status & 8u) != 0) return "Its shaders failed to compile (Lightwarden-WorldCache-errors.txt in " + LwData.ShownOrGame + "): the GI as before.";
        if ((r.Status & 16u) != 0) return "Its buffer couldn't be made (out of video memory?): the GI as before.";
        if ((r.Status & 32u) != 0) return "Waiting for the shapes round you (the lamps' own light's file and its trees): the GI as before meanwhile.";
        if ((r.Status & 64u) != 0) return "Waiting for the GI to run.";
        if ((r.Status & 4u) == 0) return "Not running this frame.";
        return $"Running: {r.Active} cells in view, {r.Updated} updated a frame, {r.Rays} rays (from the screen {r.FromScreen}, remembered {r.FromSeen}, "
            + $"lit here {r.LitHere}, the sky {r.Sky}); {r.Made} made, {r.Inside} inside something, {r.Full} with no room; the sun's light "
            + ((r.Status & 128u) != 0 ? "seen" : "not seen") + $"; {r.Mb} MB.";
    }

    private static string GiThisFrameStatusText(Plugin p, Configuration c)
    {
        if (!c.Enabled || !c.Gi) return "Needs Lightwarden GI on (above).";
        if (!p.atmos.TryReadGiFill(out var r) || (r.Status & 128u) == 0) return "The add-on hasn't answered yet.";
        if ((r.Status & 256u) == 0) return "Waiting for the add-on to see it.";
        if ((r.Status & 16384u) != 0) return "Its shader failed to compile (Lightwarden-GI-1.20-errors.txt in " + LwData.ShownOrGame + "): last frame's picture still bounces.";
        if ((r.Status & 512u) != 0) return "In use: this frame's light bounces" + ((r.Status & 2048u) != 0 ? ", with the game's fill light." : ".");
        if ((r.Status & 1024u) != 0)
        {
            if ((r.Status & 4096u) != 0) return "Fell back to last frame's picture: the GI's first draw wasn't the game's ambient pass, which the fill light needs (turn \"With the game's fill light\" off to bounce without it).";
            var names = new[] { "the surfaces' material target (RT1)", "their baked shade (RT3)", "their glow (RT4)", "the material table", "the AO",
                                "the light probes", "the background's fill colour", "the view positions" };
            var missing = string.Join(", ", names.Where((n, i) => (r.Missing & (1u << i)) != 0));
            return "Fell back to last frame's picture: the GI's first draw didn't have " + (missing.Length > 0 ? missing : "what it needs") + ".";
        }
        if ((r.Status & 64u) != 0) return "Waiting for the GI to run (keep the game's Screen Space Ambient Occlusion on GTAO).";
        return "Waiting.";
    }

    private static int GiLampsFaceOf(int face) => face == 128 || face == 512 ? face : 256;

    private bool glowListWindowsOnly;
    private static bool DrawByGlowDist(Configuration c, string id)
    {
        var changed = false;
        ImGui.SetNextItemWidth(220);
        if (Ui.SliderFloat("A light is by a glowing part within (m)##byglow" + id, ref c.ByGlowDist, LampBake.ByGlowMin, LampBake.ByGlowMax, "%.1f")) changed = true;
        if (ImGui.IsItemHovered()) Ui.Tip("How near a light must be to a glowing part to count as its light (6 m covers La Noscea's fortress windows). Shared by "
            + "two other options.");
        if (MathF.Abs(c.ByGlowDist - Defaults.ByGlowDist) > 0.005f)
        {
            Ui.SameLine();
            if (Ui.SmallButton("Reset##byglow" + id)) { c.ByGlowDist = Defaults.ByGlowDist; changed = true; }
        }
        return changed;
    }
    private static bool DrawGlowLampList(Plugin p, Configuration c)
    {
        var changed = false;
        ImGui.SetNextItemWidth(220);
        if (Ui.SliderFloat("Window glass##gilampswin", ref c.GiLampsWindows, 0f, 4f, "%.2f")) changed = true;
        if (ImGui.IsItemHovered()) Ui.Tip("The strength of every lit window's light on the room. 1 as it is, 0 none. Over 1 it reaches farther and its shadows "
            + "are baked again.");
        if (MathF.Abs(c.GiLampsWindows - Defaults.GiLampsWindows) > 0.0005f)
        {
            Ui.SameLine();
            if (Ui.SmallButton("Reset##gilampswin")) { c.GiLampsWindows = Defaults.GiLampsWindows; changed = true; }
        }
        ImGui.SetNextItemWidth(220);
        if (Ui.SliderFloat("Embers and unlit fires (deep red glows)##gilampsember", ref c.GiLampsEmbers, 0f, 4f, "%.2f")) changed = true;
        if (ImGui.IsItemHovered()) Ui.Tip("The strength of light from embers and unlit fires (deep red glows the game gives no light). 1 as it is, 0 none.");
        if (MathF.Abs(c.GiLampsEmbers - Defaults.GiLampsEmbers) > 0.0005f)
        {
            Ui.SameLine();
            if (Ui.SmallButton("Reset##gilampsember")) { c.GiLampsEmbers = Defaults.GiLampsEmbers; changed = true; }
        }
        if (c.Enabled && c.GiLamps)
        {
            var ne = p.lampBake.GlowRows.Count(r => r.Ember);
            Ui.TextDisabled(ne == 0 ? "No embers among the glowing parts near you." : $"{ne} of the glowing parts near you count as embers.");
        }
        ImGui.SetNextItemWidth(220);
        if (Ui.SliderFloat("No glowing part lights more strongly than (0 = no limit)##gilampscap", ref c.GiLampsPeakCap, 0f, LampBake.GlowPeakCapMax, c.GiLampsPeakCap > 0f ? "%.2f" : "no limit", ImGuiSliderFlags.Logarithmic)) changed = true;
        if (ImGui.IsItemHovered()) Ui.Tip("A ceiling on any one glowing part's light, for materials that flood their surroundings (like embers). Try 0.3; 0 no "
            + "limit.");
        if (MathF.Abs(c.GiLampsPeakCap - Defaults.GiLampsPeakCap) > 0.0005f)
        {
            Ui.SameLine();
            if (Ui.SmallButton("Reset##gilampscap")) { c.GiLampsPeakCap = Defaults.GiLampsPeakCap; changed = true; }
        }
        {
            var top = LampBake.GlowTopOf(p.lampBake.GlowRows);
            if (top != null && c.Enabled && c.GiLamps)
                Ui.TextDisabled(LampBake.GlowCapText(top.Peak, LampBake.FileName(top.Path), p.lampBake.GlowRows.Count(r => r.Capped), p.lampBake.GlowPeakCap));
        }
        if (Ui.Checkbox("Window glass takes the colour of the game's lights by it##gilampswinhue", ref c.GiLampsWindowHue)) changed = true;
        if (ImGui.IsItemHovered()) Ui.Tip("A lit window with the game's own lights beside it takes their colour (keeping its brightness), so the wall is lit as "
            + "the game meant.");
        if (c.GiLampsWindowHue)
        {
            changed |= DrawByGlowDist(c, "gi");
            Ui.TextDisabled(!c.Enabled || !c.GiLamps ? "The lamps' own light is off: nothing to colour."
                : $"{p.lampBake.GlowTinted} window(s) lit in the colour of the game's lights by them (of the lamps sent now).");
        }
        {
            var off = p.testGlowStrengthsOff;
            if (Ui.Checkbox("Test: as if every strength were 1##gilampsstr", ref off)) p.testGlowStrengthsOff = off;
            if (ImGui.IsItemHovered()) Ui.Tip("Sends every lamp and window as it was before you set any strength, to compare with yours; "
                + "it switches within a second or two. Windows also show their own colour while it's on. Not saved; \"Clear tests\" turns it off.");
        }
        if (!Ui.TreeNode("The lamps made from glowing parts near you##gilampslist")) return changed;
        var b = p.lampBake;
        var rows = b.GlowRows;
        var zone = p.SettingsZoneNow();
        if (zone != p.lightZone)
            Ui.TextDisabled($"Here (zone {p.lightZone}) is a copy of {p.ZoneName(zone)}'s map: its strengths apply here, and those set here are saved for it.");
        ImGui.PushTextWrapPos(0f);
        Ui.TextDisabled(!c.Enabled || !c.GiLamps ? "The lamps' own light is off: nothing is looked for."
            : $"{rows.Count} glowing piece(s) near you at the last scan (once a second), nearest first. Each has a strength of its own, saved for "
              + "this zone by where the piece is: 0 switches that lamp off, 1 is as it is. A window's is times \"Window glass\" above. "
              + "Hover a row to mark its lamp on screen.");
        ImGui.PopTextWrapPos();
        Ui.Checkbox("Window glass only##gilampslistwin", ref p.glowListWindowsOnly);
        var cam = p.haveSnapshot ? p.current.CameraOrigin : Vector3.Zero;
        var shown = 0;
        var hidden = 0;
        foreach (var r in rows)
        {
            if (p.glowListWindowsOnly && !r.Window) continue;
            if (shown >= 60) { hidden++; continue; }
            shown++;
            var zk = SceneLights.ZoneKey(zone, r.Key);
            bool has; float own;
            lock (p.settingsLock) has = c.GlowLampStrength.TryGetValue(zk, out own);
            var str = has ? own : 1f;
            var set = false;
            if (Ui.SmallButton((str > 0.001f ? "Off" : "On ") + "##glb" + r.Key)) { str = str > 0.001f ? 0f : 1f; set = true; }
            Ui.SameLine();
            ImGui.SetNextItemWidth(110);
            if (Ui.SliderFloat("##gls" + r.Key, ref str, 0f, 4f, "%.2f")) set = true;
            Ui.SameLine();
            var name = LampBake.FileName(r.Path);
            var what = $"{LampBake.GlowKindText(r.Window, r.Ember)}, {r.Dist:0} m: {name}"
                + (r.Material.Length > 0 && r.Material != name ? $" ({r.Material})" : "") + ", " + LampBake.GlowStateText(r.State, b.GlowClosedInNow(r.Key));
            if (has || r.State == LampBake.GlowState.Off) Ui.TextUnformatted(what);
            else Ui.TextDisabled(what);
            if (ImGui.IsItemHovered())
            {
                Ui.Tip($"{r.Path}\npiece {r.Piece}, {Vector3.Distance(r.Pos, cam):0} m away; brightest {r.Peak:0.####}, reaches {r.Reach:0.0} m, sent x{r.Scale:0.###}" + (r.Window ? " (window glass)" : r.Ember ? " (embers)" : "") + (r.Capped ? " (held to the limit)" : ""));
                if (GameGui.WorldToScreen(r.Pos, out var sp))
                {
                    var dl = ImGui.GetForegroundDrawList();
                    var col = ImGui.GetColorU32(r.Window ? new Vector4(0.45f, 0.8f, 1f, 0.95f) : new Vector4(1f, 0.85f, 0.3f, 0.95f));
                    dl.AddCircle(sp, 14f, col, 24, 2.5f);
                    dl.AddCircleFilled(sp, 3f, col, 8);
                }
            }
            if (set)
            {
                var one = MathF.Abs(str - 1f) < 0.005f;
                lock (p.settingsLock)
                {
                    if (one) c.GlowLampStrength.Remove(zk);
                    else c.GlowLampStrength[zk] = Math.Clamp(str, 0f, 4f);
                }
                p.zoneEditsDirty = true;
                changed = true;
            }
        }
        if (shown == 0 && rows.Count > 0) Ui.TextDisabled("No window glass among them.");
        if (hidden > 0) Ui.TextDisabled($"... and {hidden} more (farther)");
        int here;
        var prefix = SceneLights.ZoneKey(zone, "");
        lock (p.settingsLock) here = c.GlowLampStrength.Keys.Count(k => k.StartsWith(prefix, StringComparison.Ordinal));
        if (here > 0)
        {
            Ui.TextDisabled($"Lamps with their own strength in this zone: {here}");
            Ui.SameLine();
            if (Ui.SmallButton("Reset this zone##glowlamps"))
            {
                lock (p.settingsLock)
                    foreach (var k in c.GlowLampStrength.Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal)).ToList()) c.GlowLampStrength.Remove(k);
                p.zoneEditsDirty = true;
                changed = true;
            }
        }
        Ui.TreePop();
        return changed;
    }

    private static bool GiLampsRest(Plugin p, Configuration c)
        => c.Enabled && c.GiLamps && c.GiLampsNight && !c.GiLampsView && !c.GiLampsBounce && p.nightDimHere && p.sunAngle.NightAmount <= 0f;
    private const string LampsByDay = "Off by day here, like the lamps' light.";

    private static string GiLampsStatusText(Plugin p, Configuration c)
    {
        if (GiLampsRest(p, c)) return "Off by day here until dusk (\"Outdoors, only at night\"). It costs nothing until then.";
        var t = GiLampsStatusCore(p, c);
        if (c.Enabled && c.GiLamps && c.GiLampsNight && p.nightDimHere && p.sunAngle.NightAmount < 0.02f)
            t = "Off by day here until dusk (\"Outdoors, only at night\"). " + t;
        return t;
    }

    private static string GiLampsStatusCore(Plugin p, Configuration c)
    {
        if (!c.Enabled || !c.GiLamps) return "Off.";
        if (!p.Gm(GameFeature.LampBake)) return p.selfTest.Off(GameFeature.LampBake);
        if (p.AddonMinorNow < LampBake.GlowAddonMinor) return "Needs the ReShade add-on 1.12.";
        var b = p.lampBake;
        var more = new List<string>();
        if (b.GlowCoveredCount > 0) more.Add($"{b.GlowCoveredCount} left to their own placed light");
        if (b.GlowDropped > 0) more.Add($"{b.GlowDropped} past the {Math.Clamp(b.GlowCap, 1, LampBake.MaxGlowLamps)} kept");
        if (b.GlowClosedIn > 0) more.Add($"{b.GlowClosedIn} closed in");
        if (b.GlowOff > 0) more.Add($"{b.GlowOff} at strength 0 (yours: the lamp's own or window glass's, below)");
        var plugin = $"{b.GlowInFile} lamp(s) sent ({b.GlowFound} glowing piece(s) near you" + (more.Count > 0 ? "; " + string.Join("; ", more) : "") + ").";
        if (b.ModelsWanted > b.ModelsLoaded + b.ModelsFailed) plugin += $" Reading the models around you: {b.ModelsLoaded} of {b.ModelsWanted}.";
        if (!p.atmos.TryReadGiLamps(out var a) || (a.Status & 32u) == 0) return plugin + " The add-on hasn't answered yet.";
        string addon;
        if ((a.Status & 4u) != 0) addon = "The add-on couldn't compile its shader (see ReShade.log).";
        else if ((a.Status & 64u) != 0) addon = "The add-on couldn't make its buffers (see ReShade.log).";
        else if ((a.Status & 16u) != 0) addon = "The add-on: the bake file isn't on the GPU yet.";
        else
        {
            addon = $"The add-on: {a.Lamps} of {a.InFile} lamp(s) lighting" + ((a.Status & 8u) != 0 ? " (the rest still baking their shadows)" : "");
            addon += (a.Status & 2u) != 0 ? "." : a.Lamps > 0 ? "; not drawn last frame (it draws at the GI's step: keep the game's Screen Space Ambient Occlusion on GTAO)." : ".";
        }
        return plugin + " " + addon;
    }

    private static string GiSpecStatusText(Plugin p, Configuration c)
    {
        if (!c.Enabled || !c.GiLamps || !c.GiLampsHighlights) return "Off.";
        if (GiLampsRest(p, c)) return LampsByDay;
        if (!p.atmos.TryReadGiLamps(out var a) || (a.Status & 32u) == 0) return "The add-on hasn't answered yet.";
        if ((a.HStatus & 32u) == 0) return "The add-on doesn't know them (it's older than 1.16).";
        if ((a.HStatus & 4u) != 0) return "The add-on couldn't compile their shader (see ReShade.log).";
        if ((a.HStatus & 16u) != 0) return "The add-on couldn't make their texture (video memory; see ReShade.log).";
        if ((a.HStatus & 8u) != 0) return "Not drawn: the game's material pass didn't bind all they need last frame.";
        if ((a.HStatus & 2u) == 0) return "Not drawn last frame (they're drawn with the lamps' own light: is a lamp lighting?).";
        return $"Drawn last frame; {a.HDraws} of the game's material draws read them.";
    }

    private static string PerfGpuStatusText(AtmosBridge atmos)
    {
        if (!atmos.TryReadPerfGpu(out var status)) return "Needs the ReShade add-on 1.21.2 (not seen yet).";
        if ((status & 4u) != 0) return "Importance: a shader of it couldn't be made (see ReShade.log); those lamps stay as before.";
        if ((status & 64u) != 0) return "Importance: preparing its shaders (compiled in the background, a few seconds the first time; the lamps as before meanwhile).";
        if ((status & 2u) == 0) return "Importance: not used last frame (no lamps of the lamps' own light on screen).";
        return "Importance: in use.";
    }

    internal static string PomStatusText(bool read, AtmosBridge.PomReading r, bool on, uint addonMinor)
    {
        if (addonMinor < PomAddonMinor || !read) return "Needs the ReShade add-on 1.38 (not seen yet).";
        var s = $"{r.Shaders} of the game's shaders in use here have the parallax; {r.Twins} patched so far";
        if (r.Failed > 0) s += $"; {r.Failed} couldn't be patched (code 0x{r.FirstHr:X8}: " + ReportThis + "; those stay the game's)";
        return s + (on ? $"; {r.Swaps} binds used a patched one last frame." : ". Off: the game's own are drawn.");
    }
    private static bool DrawPom(Plugin p, Configuration c)
    {
        var changed = false;
        Ui.Spacing();
        Ui.Heading("Scenery: the ground's and walls' relief (parallax)");
        changed |= Ui.Checkbox("Refine the relief's hit (no layers at low angles)##pom", ref c.PomRefine);
        if (ImGui.IsItemHovered()) Ui.Tip("Patches the game's relief search on wood, cobbles and brick so it doesn't leave visible layers at low angles.\nCost: "
            + "Low where such ground fills the screen (an estimate).");
        if (c.PomRefine)
        {
            ImGui.Indent(); ImGui.SetNextItemWidth(220);
            changed |= Ui.SliderInt("Halving steps##pom", ref c.PomRefineSteps, 1, 8);
            if (ImGui.IsItemHovered()) Ui.Tip("Each step halves the slice and costs one read. 4 to start. Changing it makes the patched "
                + "shaders again (a short hitch).");
            ImGui.Unindent();
        }
        changed |= Ui.Checkbox("Full step count at low angles##pom", ref c.PomFullSteps);
        if (ImGui.IsItemHovered()) Ui.Tip("Keeps the relief's full step count at low angles, finding thin ridges the refinement misses. Try the refinement alone "
            + "first.\nCost: up to 2-4 times the relief's reads there.");
        if (c.PomRefine || c.PomFullSteps || p.AddonMinorNow >= PomAddonMinor)
        {
            var read = p.atmos.TryReadPom(out var r);
            ImGui.PushTextWrapPos(0f);
            Ui.TextDisabled(PomStatusText(read, r, PomFlagsOf(c.Enabled, c.PomRefine, c.PomRefineSteps, c.PomFullSteps, p.AddonMinorNow) != 0u, p.AddonMinorNow));
            ImGui.PopTextWrapPos();
        }
        Ui.Spacing();
        Ui.Heading("Scenery: tiled textures without the repeats (hex tiling)");
        changed |= Ui.Checkbox("Hex tiling on the textures I pick##hex", ref c.HexTiling);
        if (ImGui.IsItemHovered()) Ui.Tip("The textures you pick are laid in shifted, blended hexagons, so a tiled texture doesn't visibly repeat. Suits "
            + "irregular ground, and some grounds come picked already.\nCost: one to three reads instead of one, only on picked textures.");
        if (c.HexTiling)
        {
            ImGui.Indent();
            if (Ui.TreeNode("Pick textures##hexpick"))
            {
                p.atmos.TryReadPom(out var pr);
                if (p.AddonMinorNow >= HexAddonMinor) p.hexPicker.Draw(pr.HexSheetSerial, c.HexTilingAuto);
                else Ui.TextDisabled("Needs the ReShade add-on 1.43 (not seen yet).");
                Ui.TreePop();
            }
            ImGui.SetNextItemWidth(220);
            changed |= Ui.SliderInt("Blend sharpness##hex", ref c.HexTilingSharpness, 1, 10);
            if (ImGui.IsItemHovered()) Ui.Tip("How sharply one hexagon gives way to the next. Low blends softly but washes out contrast. 6 to start.");
            if (ShowRetired)
            {
                changed |= Ui.Checkbox("Also tile what looks like natural ground (automatic)##hex", ref c.HexTilingAuto);
                if (ImGui.IsItemHovered()) Ui.Tip("On: also tiles any scenery texture the add-on takes for natural ground. It's sometimes wrong; right-click a texture in "
                    + "the picker to exclude it.");
                if (c.HexTilingAuto)
                {
                    ImGui.SetNextItemWidth(220);
                    changed |= Ui.SliderInt("Counts as natural##hex", ref c.HexTilingEase, 0, 100, "%d %%");
                    if (ImGui.IsItemHovered()) Ui.Tip("How readily a texture passes the judge. Lower: only the plainest ground is tiled. "
                        + "Higher: more textures are, and sooner or later one with a pattern. 50 to start. It acts at once.");
                }
            }
            ImGui.Unindent();
        }
        if (c.HexTiling || p.AddonMinorNow >= HexAddonMinor)
        {
            var read = p.atmos.TryReadPom(out var r);
            ImGui.PushTextWrapPos(0f);
            Ui.TextDisabled(HexStatusText(read, r, HexFlagsOf(c.Enabled, c.HexTiling, c.HexTilingSharpness, c.HexTilingEase, c.HexTilingAuto, p.AddonMinorNow) != 0u, p.AddonMinorNow));
            ImGui.PopTextWrapPos();
        }
        return changed;
    }
    internal static string HexStatusText(bool read, AtmosBridge.PomReading r, bool on, uint addonMinor)
    {
        if (addonMinor < HexAddonMinor || !read) return "Needs the ReShade add-on 1.43 (not seen yet).";
        if (r.HexBroken) return "The add-on couldn't set up its look at the textures, so nothing is hex-tiled (" + ReportThis + ").";
        var s = $"{r.HexPicks} picks, with those that come with Lightwarden. Scenery textures drawn here lately: {r.HexHereYes} hex-tiled, {r.HexHereNo} as the game lays them"
            + (r.HexWaiting > 0 ? $", {r.HexWaiting} still waiting to be judged" : "") + $" ({r.HexJudged} looked at since the game started)";
        if (r.Failed > 0) s += $"; {r.Failed} shaders couldn't be patched (code 0x{r.FirstHr:X8}: " + ReportThis + "; those stay the game's)";
        return s + (on ? $". {r.HexDraws} draws were hex-tiled last frame." : ". Off: the game's own shaders are drawn.");
    }

    private static bool DrawRealThickness(Plugin p, Configuration c)
    {
        var changed = Ui.Checkbox("Real thickness for characters##realthick", ref c.ContactRealThickness);
        if (ImGui.IsItemHovered()) Ui.Tip("Characters are drawn again from behind, so contact shadows know how thick things really are: a chain casts only as "
            + "thick as it is.\nCost: Low with a few characters, more in a crowd.");
        if (c.ContactRealThickness)
        {
            ImGui.Indent();
            ImGui.PushTextWrapPos(0f);
            Ui.TextDisabled(RealThicknessStatusText(p, c));
            ImGui.PopTextWrapPos();
            if (p.AddonMinorNow < RealHalfAddonMinor) ImGui.BeginDisabled();
            changed |= Ui.Checkbox("At half size (faster)##realthick", ref c.ContactRealHalf);
            if (p.AddonMinorNow < RealHalfAddonMinor) ImGui.EndDisabled();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Draws the characters' back faces at half size: a quarter of the pixels, nearly the same picture.");
            ImGui.SetNextItemWidth(220);
            changed |= Ui.SliderFloat("Least thickness (cm)##realthick", ref c.ContactRealLeast, 0.1f, 5f, "%.1f");
            if (ImGui.IsItemHovered()) Ui.Tip("Nothing counts as thinner than this. 0.5 cm to start. Raise it if thin parts (a "
                + "chain, a strap, a lock of hair) lose their contact shadow; lower it if they still cast too wide a band.");
            changed |= Ui.Checkbox("Also for characters' shadows in the lamps' own light##realthickgi", ref c.GiLampsCharaRealThickness);
            if (ImGui.IsItemHovered()) Ui.Tip("Uses real thickness for characters' shadows in the lamps' own light too. It can break those shadows into spots.");
            if (ShowRetired)
            {
                var old = p.testThicknessOld;
                if (Ui.Checkbox("Test: thickness as before##realthickold", ref old)) p.testThicknessOld = old;
                if (ImGui.IsItemHovered()) Ui.Tip("Switches real thickness off while it's ticked, to compare. Not saved; \"Clear tests\" turns it off.");
            }
            ImGui.Unindent();
        }
        return changed;
    }

    private static void DrawCharaMaps(Plugin p, Configuration c, ref bool changed)
    {
        changed |= Ui.Checkbox("Shadow maps of characters for the nearest lamps##gilampscharamaps", ref c.GiLampsCharaMaps);
        if (ImGui.IsItemHovered()) Ui.Tip("The lamps lighting you and nearby characters most get a real shadow map of the characters, instead of a guess "
            + "from the screen.\nCost: Low to Medium with two lamps, more in a crowd.");
        if (!c.GiLampsCharaMaps) return;
        ImGui.Indent();
        ImGui.PushTextWrapPos(0f);
        Ui.TextDisabled(CharaMapsStatusText(p, c));
        ImGui.PopTextWrapPos();
        ImGui.SetNextItemWidth(220);
        changed |= Ui.SliderInt("Lamps##gilampscharamaplamps", ref c.GiLampsCharaMapLamps, 1, 4);
        if (ImGui.IsItemHovered()) Ui.Tip("How many lamps get a character shadow map; each draws the characters again. 2 to start.");
        var big = c.GiLampsCharaMapSize != 512;
        if (Ui.Checkbox("Sharper maps (1024)##gilampscharamapsize", ref big)) { c.GiLampsCharaMapSize = big ? 1024 : 512; changed = true; }
        if (ImGui.IsItemHovered()) Ui.Tip("Each map 1024 x 1024 (on, the start) or 512 x 512 (cheaper, softer, fine detail lost).");
        if (ShowRefinements)
        {
            changed |= Ui.Checkbox("Softer from a larger lamp##gilampscharamapown", ref c.GiLampsCharaMapOwnSize);
            if (ImGui.IsItemHovered()) Ui.Tip("Each lamp softens these shadows by its own size, so a wide glowing window casts softer shadows than a "
                + "lantern.\nCost: Almost free.");
            if (c.GiLampsCharaMapOwnSize)
            {
                ImGui.Indent();
                ImGui.SetNextItemWidth(160);
                changed |= Ui.SliderFloat("How much##gilampscharamapownshare", ref c.GiLampsCharaMapOwnSizeShare, 0f, 1f, "%.2f");
                if (ImGui.IsItemHovered()) Ui.Tip("0: \"Lamp size\" for every lamp, as before. 1: each lamp's own size.\nCost: none.");
                var ownCm = c.GiLampsCharaMapOwnSizeMost * 200f;
                ImGui.SetNextItemWidth(160);
                if (Ui.SliderFloat("At most##gilampscharamapownmost", ref ownCm, 10f, 200f, "%.0f cm")) { c.GiLampsCharaMapOwnSizeMost = ownCm / 200f; changed = true; }
                if (ImGui.IsItemHovered()) Ui.Tip("The widest a lamp counts as (as \"Lamp size\", its width). A big window's shadows would fade to almost "
                    + "nothing without it. 60 cm to start.\nCost: none.");
                var ownCmp = p.lampOwnSizeCompare;
                if (CompareBox("Compare (left half as before)##gilampscharamapowncmp", ref ownCmp)) p.lampOwnSizeCompare = ownCmp;
                if (p.AddonMinorNow < LampMapOwnAddonMinor) Ui.TextDisabled($"(needs the ReShade add-on 1.184; this one is {AddonVer(p.AddonMinorNow)})");
                ImGui.Unindent();
            }
        }
        changed |= CompareBox("Compare (left half the old guess)##gilampscharamapcmp", ref c.GiLampsCharaMapCompare);
        ImGui.Unindent();
    }

    private static string CharaMapsStatusText(Plugin p, Configuration c)
    {
        if (!c.Enabled || !c.GiLamps || !c.GiLampsChara || !c.GiLampsCharaMaps) return "Off.";
        if (GiLampsRest(p, c)) return LampsByDay;
        if (p.AddonMinorNow < LampMapAddonMinor) return $"Needs the ReShade add-on 1.48 (this one is 1.{p.AddonMinorNow % 100:00}): the shadows are as before.";
        if (!p.atmos.TryReadGiLamps(out var a) || (a.Status & 32u) == 0) return "The add-on hasn't answered yet.";
        if ((a.LmStatus & 1u) == 0) return "Waiting for the add-on to take it up.";
        if ((a.LmStatus & 16u) != 0) return "Its shader or maps couldn't be made, so the shadows are as before (" + ReportThis + "; ReShade.log has the reason).";
        if ((a.LmStatus & 32u) != 0) return "No player to aim the maps at (a loading screen?): the shadows are as before.";
        if (a.LmMapped == 0)
            return (a.LmStatus & 128u) != 0 ? "The lamp lighting you most is too close to you for one map: the shadows are as before for it."
                                            : "No lamp of the lamps' own light reaches you and the characters near you.";
        var s = $"{a.LmMapped} lamp{(a.LmMapped == 1 ? "" : "s")} mapped; {a.LmDraws} character draws drawn into the maps last frame; "
                + (a.LmMs >= 0f && float.IsFinite(a.LmMs) ? $"{a.LmMs:0.00} ms on the GPU." : "GPU time not measured (Diagnostics: Measure).");
        if ((a.LmStatus & 8u) != 0) s += " No character draw of the game's shadow passes to take last frame: the old guess was used.";
        else if ((a.LmStatus & 4u) == 0) s += " Not read last frame.";
        if ((a.LmStatus & 128u) != 0) s += " A lamp closer to you than the maps can cover was left to the old guess.";
        var culled = a.LmStatus >> 16;
        if ((a.LmStatus & 256u) != 0)
            s += (a.LmStatus & 512u) != 0 ? $" No one shadow cascade holds everyone round you, so those that reach them are drawn again: {culled:N0} draws of the others left out."
                                          : $" Only the shadow cascade round you is drawn again: {culled:N0} draws of the others left out.";
        else if (p.AddonMinorNow >= RipplesFarAddonMinor && (a.LmStatus & 12u) == 4u) s += " Every shadow cascade's characters were drawn again (none could be left out).";
        return s;
    }

    private static string RealThicknessStatusText(Plugin p, Configuration c)
    {
        if (!c.Enabled || !c.ContactRealThickness) return "Off.";
        if (p.AddonMinorNow < Step7cAddonMinor) return $"Needs the ReShade add-on 1.46 (this one is 1.{p.AddonMinorNow % 100:00}): the thickness is as before.";
        if (p.testThicknessOld) return "Off while \"Test: thickness as before\" is ticked.";
        if (!p.atmos.TryReadGiLamps(out var a) || (a.Status & 32u) == 0) return "The add-on hasn't answered yet.";
        if ((a.T7Status & 1u) == 0) return "Waiting for the add-on to take it up.";
        if ((a.T7Status & 4u) != 0) return "The add-on couldn't make its depth target, so the thickness is as before (" + ReportThis + ").";
        var s = (a.T7Status & 2u) != 0 ? $"Active: {a.T7BackDraws:N0} character draws drawn again last frame."
                                       : "No character was drawn last frame: nothing to thin.";
        if ((a.T7Status & 16u) != 0) s += " Some character draws use a depth test it doesn't handle and were left out (" + ReportThis + ").";
        else if ((a.T7Status & 8u) != 0) s += " Some character draws were left out (another view, such as the character window's).";
        return s;
    }

    private static bool DrawContactByDistance(Plugin p, string id, ref bool on, ref float share)
    {
        var changed = Ui.Checkbox("Thickness by distance##" + id, ref on);
        if (ImGui.IsItemHovered()) Ui.Tip("Things in front of the ray count as thick as a share of their distance, so small things up close stop casting wide "
            + "bands. Raise it if small shadows go missing.\nNo cost.");
        if (on)
        {
            ImGui.SetNextItemWidth(220);
            changed |= Ui.SliderFloat("Share of the distance (%)##" + id, ref share, 0.1f, 5f, "%.1f");
            if (ImGui.IsItemHovered()) Ui.Tip("0.5 is the starting value (what Bend Studio's screen-space shadows use). "
                + "\"Object thickness\" above isn't used while this is on.");
            if (p.AddonMinorNow < Step7bAddonMinor)
                Ui.TextColored(WarnColour, "Needs the ReShade add-on 1.36: the fixed thickness is used until it is installed.");
        }
        return changed;
    }

    private static string GiSemiStatusText(Plugin p, Configuration c)
    {
        if (!c.Enabled || !c.GiLamps || !c.GiLampsSemi) return "Off.";
        if (GiLampsRest(p, c)) return LampsByDay;
        if (!p.atmos.TryReadGiLamps(out var a) || (a.Status & 32u) == 0) return "The add-on hasn't answered yet.";
        if ((a.SStatus & 32u) == 0) return "Needs the ReShade add-on 1.18.";
        var pixels = (a.SStatus & 128u) != 0 ? $" ({a.SPixels:N0} pixels of them on screen)" : "";
        if ((a.SStatus & 128u) != 0 && (a.SStatus & 2048u) != 0)
            pixels = $" ({a.SPixels:N0} pixels the game's see-through buffer marks as covered; {a.SPixelsNow:N0} of them drawn to this frame"
                   + ((a.SStatus & 4096u) != 0 ? ", and only those are lit)" : ")");
        else if ((a.SStatus & 128u) != 0 && (a.SStatus & 8192u) != 0) pixels += " (this frame's can't be told: no stencil the add-on can read)";
        if ((a.SStatus & 2u) != 0)
        {
            var spec = !c.GiLampsHighlights ? ""
                     : (a.SStatus & 4u) != 0 ? ", with their highlights"
                     : (a.SStatus & 256u) != 0 ? ", without their highlights (their shader didn't compile: see ReShade.log)"
                     : (a.SStatus & 512u) != 0 ? ", without their highlights (their texture couldn't be made: video memory)"
                     : (a.SStatus & 16u) != 0 ? ", without their highlights (the game didn't bind all they need)"
                     : ", without their highlights";
            return $"Drawn last frame{spec}; {a.SDraws} of the game's see-through draws read it{pixels}.";
        }
        if ((a.SStatus & 8u) != 0) return "The add-on couldn't compile its shader (see ReShade.log).";
        if ((a.SStatus & 64u) != 0) return "The add-on couldn't make its texture (video memory; see ReShade.log).";
        if ((a.SStatus & 16u) != 0) return "Not drawn last frame: the game didn't bind all it needs.";
        if ((a.SStatus & 1024u) != 0) return "Not drawn last frame: the lamps' own light wasn't ready for it (its depth or lamp shadows).";
        if ((a.Status & 2u) == 0) return "Not drawn last frame (it's drawn with the lamps' own light: is a lamp lighting?).";
        return "Not drawn last frame: nothing see-through on screen.";
    }

    private bool LampsBounceDrawn() => atmos.TryReadGiLamps(out var r) && (r.BStatus & 2u) != 0;

    private static string GiBounceStatusText(Plugin p, Configuration c)
    {
        if (!c.Enabled || !c.GiLamps || !c.GiLampsBounce) return "Off.";
        if (p.AddonMinorNow < LampBake.BounceAddonMinor) return "Needs the ReShade add-on 1.14.";
        if (c.Gi && c.WorldGi && c.WorldGiLamps && p.AddonMinorNow >= GiReviewAddonMinor)
            return "The world cache carries the lamps' bounce (\"Lamps light the cache\" is on): these probes aren't updated, so the settings below do nothing now.";
        if (!p.atmos.TryReadGiLamps(out var a) || (a.BStatus & 32u) == 0) return "The add-on hasn't answered yet.";
        if ((a.BStatus & 4u) != 0) return "The add-on couldn't compile its shaders (see ReShade.log).";
        if ((a.BStatus & 8u) != 0) return "The add-on couldn't make its probes (video memory; see ReShade.log).";
        if ((a.BStatus & 64u) != 0) return "Waiting for the camera.";
        if ((a.BStatus & 128u) != 0) return "The add-on has no shapes for its rays in this bake file (see ReShade.log): it adds nothing here.";
        if ((a.BStatus & 16u) != 0) return "Reading the bake file's shapes again for its rays (a moment; once a file).";
        var s = string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "{0} probes lighting, {1} inside walls, {2} with nothing near; {3:0.#} thousand rays last frame through {4:N0} triangles ({5} parts; their trees built in {6} ms).",
            a.BLighting, a.BInside, a.BAway, a.BRays / 1000f, a.BTris, a.BItems, a.BBuildMs);
        if ((a.BStatus & 2u) == 0) s += " Not drawn last frame (it's drawn with the lamps' own light: is a lamp lighting?).";
        return s;
    }

    private static string GiCharaStatusText(Plugin p, Configuration c)
    {
        if (!c.Enabled || !c.GiLamps || !c.GiLampsChara) return "Off.";
        if (GiLampsRest(p, c)) return LampsByDay;
        if (p.AddonMinorNow < LampBake.BounceAddonMinor) return "Needs the ReShade add-on 1.14.";
        if (!p.atmos.TryReadGiLamps(out var a) || (a.Status & 32u) == 0) return "The add-on hasn't answered yet.";
        if ((a.CStatus & 8u) != 0) return "The add-on couldn't compile its shader (see ReShade.log).";
        if ((a.CStatus & 4u) != 0) return "The game's depth has no stencil to find characters in: nothing to do.";
        if ((a.CStatus & 16u) != 0) return "The characters' mask isn't the size of the lamps' light (a resolution scaler?): not used.";
        if ((a.CStatus & 2u) == 0) return "Not made last frame (it's made at the game's velocity pass while the lamps' own light draws).";
        if ((a.CStatus & 32u) == 0) return "On.";
        if (a.CPixels == 0) return "On, but it finds no characters on screen. If there are some in view, the game's marks for them may not be "
            + "there at this step: please mention it.";
        return string.Format(System.Globalization.CultureInfo.InvariantCulture, "On: {0:N0} pixels of characters on screen (last count).", a.CPixels);
    }

    private static bool DrawGiLamps(Plugin p, Configuration c)
    {
        var changed = false;
        Ui.Heading("Lamps light the room from their glow (baked)");
        Help("Every glowing part of the scenery round you (a lamp's shade, a bulb, a lit window, a crystal) becomes a light "
            + "of its own, whether or not the game placed a light there. Lightwarden reads its strength from the material, "
            + "bakes a shadow cube for it and adds its light to the game's. The lamp needn't be on screen: look away and the "
            + "room stays lit.\nUp to 256 lamps, those whose light reaches nearest you first, taken from \"Lamps within\" "
            + "below (twice that where the camera looks). Lamps fade in and out.\nCost: \"the lamps' own light\", about 0.3 ms "
            + "in your play, 1.5 in a lamp-heavy town.");
        ImGui.PushTextWrapPos(0f);
        Ui.TextDisabled(GiLampsStatusText(p, c));
        ImGui.PopTextWrapPos();
        changed |= Ui.Checkbox("Lamps light the room from their glow##gilamps", ref c.GiLamps);
        changed |= Ui.SliderFloat("Strength##gilamps", ref c.GiLampsStrength, 0f, 64f, "%.2f", ImGuiSliderFlags.Logarithmic);
        if (ImGui.IsItemHovered()) Ui.Tip("1 is the light a glowing surface would really give off. Higher reaches farther.");
        ImGui.SetNextItemWidth(220);
        changed |= Ui.SliderFloat("Lamps within##gilamps", ref c.GiLampsReach, 20f, 150f, "%.0f m");
        if (ImGui.IsItemHovered()) Ui.Tip("Lamps whose light reaches within this of the camera or your character are taken (256 at most).");
        {
            var faces = new[] { 128, 256, 512 };
            var fi = Array.IndexOf(faces, GiLampsFaceOf(c.GiLampsFace));
            ImGui.SetNextItemWidth(120);
            if (Ui.BeginCombo("Detail##gilampsface", faces[fi].ToString(System.Globalization.CultureInfo.InvariantCulture)))
            {
                for (var i = 0; i < faces.Length; i++)
                    if (ImGui.Selectable(faces[i].ToString(System.Globalization.CultureInfo.InvariantCulture), i == fi)) { c.GiLampsFace = faces[i]; changed = true; }
                ImGui.EndCombo();
            }
            if (ImGui.IsItemHovered()) Ui.Tip("The size of each lamp's shadow cube. 256 is plenty for soft lamp light (0.75 MB a lamp). Changing it bakes them all "
                + "again.");
        }
        changed |= Ui.Checkbox("Fade lamps in and out##gilamps", ref c.GiLampsFade);
        if (ImGui.IsItemHovered()) Ui.Tip("A lamp's light eases in over half a second when it's first lit and out when it's left behind, "
            + "instead of switching.");
        changed |= Ui.Checkbox("Follow each object's glow##gilamps", ref c.GiLampsFollow);
        if (ImGui.IsItemHovered()) Ui.Tip("Each lamp lights as its object glows now: a fire flickers, a lamp switched off goes dark within 3 s, and "
            + "street lamps and windows that the game has off by day give no light until dusk.");
        changed |= Ui.Checkbox("Leave a lamp to its own placed light##gilamps", ref c.GiLampsSkipLit);
        if (ImGui.IsItemHovered()) Ui.Tip("A lamp with a placed light at it is left to that light, so it isn't lit twice (turn that light to 0 and the "
            + "lamp's glow takes over). Off: every glow lights.");
        changed |= Ui.Checkbox("Light from just in front of each glowing part##gilampsfront", ref c.GiLampsFront);
        if (ImGui.IsItemHovered()) Ui.Tip("A flat glowing part's lamp sits a little in front of it, not at its middle, so a "
            + "light bar set in its housing doesn't light the housing's insides or cast the opening's hard shadow. Off: as "
            + "before. Changing it bakes the lamps again. Cost: none.");
        changed |= DrawGlowLampList(p, c);
        changed |= Ui.Checkbox("Outdoors, only at night##gilamps", ref c.GiLampsNight);
        if (ImGui.IsItemHovered()) Ui.Tip("In towns, the open world and housing wards the lamps' light follows the night (the game lights "
            + "most outdoor lamps only at night) and costs nothing by day. Inns, houses' insides and dungeons: always.");
        changed |= Ui.Checkbox("The glow light above leaves the scenery to it##gilamps", ref c.GiLampsScreenGlow);
        if (ImGui.IsItemHovered()) Ui.Tip("While this is on, \"Light from glowing surfaces\" above lights only from characters' and mounts' "
            + "glowing parts, so the scenery's lamps aren't counted twice. Off: both.");
        var byRays = RaysRest(p, RaysPart.Lamps, true);
        changed |= Ui.SliderInt("Soft shadow taps##gilamps", ref c.GiLampsTaps, 0, 4);
        if (ImGui.IsItemHovered()) Ui.Tip("Each lamp's shadows soften with its own size. 0: one lookup (sharper, cheapest); 4: soft, with "
            + "sixteen lookups where a shadow's edge is, and four elsewhere.");
        changed |= CompareBox("Compare (left half without)##gilamps", ref c.GiLampsCompare);
        if (ShowCompares) Ui.SameLine();
        changed |= Ui.Checkbox("Its light alone##gilamps", ref c.GiLampsView);
        if (p.AddonMinorNow < LampsHalfAddonMinor) ImGui.BeginDisabled();
        changed |= Ui.Checkbox("At half size (faster)##gilampshalf", ref c.GiLampsHalf);
        if (p.AddonMinorNow < LampsHalfAddonMinor) ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Lamps' light, shadows and highlights worked out at a quarter of the pixels; edges may be a little softer.\nCost: none; saves "
            + "most of their time.");
        if (c.GiLampsHalf)
        {
            Ui.SameLine();
            changed |= CompareBox("Compare (left half at full size)##gilampshalf", ref c.GiLampsHalfCompare);
        }

        Ui.Spacing();
        changed |= Ui.Checkbox("Characters cast shadows in it##gilampschara", ref c.GiLampsChara);
        if (ImGui.IsItemHovered()) Ui.Tip("Characters on screen cast shadows in the two lamps lighting each spot most.");
        if (c.GiLampsChara)
        {
            ImGui.Indent();
            ImGui.PushTextWrapPos(0f);
            Ui.TextDisabled(GiCharaStatusText(p, c));
            ImGui.PopTextWrapPos();
            ImGui.SetNextItemWidth(220);
            changed |= Ui.SliderFloat("Their thickness##gilampschara", ref c.GiLampsCharaThickness, 0.05f, 2f, "%.2f m");
            if (ImGui.IsItemHovered()) Ui.Tip("How far behind what's seen of a character it's taken to be solid. Too thin and the shadow "
                + "breaks up; too thick and it reaches a little past them (rays passing just behind them count too).");
            ImGui.SetNextItemWidth(220);
            changed |= Ui.SliderFloat("Looked for within##gilampschara", ref c.GiLampsCharaReach, 0.25f, 16f, "%.2f m", ImGuiSliderFlags.Logarithmic);
            if (ImGui.IsItemHovered()) Ui.Tip("How far from each spot toward its lamp characters are looked for: a character farther than this "
                + "from the floor or wall casts nothing on it. Farther: longer shadows, the same 16 steps spread thinner.");
            var knows = p.AddonMinorNow >= CharaSoftAddonMinor;
            if (ShowRefinements)
            {
                changed |= Ui.Checkbox("A soft hit##gilampscharasoft", ref c.GiLampsCharaSoft);
                if (ImGui.IsItemHovered()) Ui.Tip("A character's shadow in lamp light fades over the back half of its thickness, softening the rim and keeping closer to "
                    + "the outline. No cost to speak of.");
            }
            if (ShowRefinements)
            {
                changed |= Ui.Checkbox("Even steps on screen##gilampscharaeven", ref c.GiLampsCharaEven);
                if (ImGui.IsItemHovered()) Ui.Tip("Spreads the steps toward the lamp evenly on screen, so a long shadow's far end isn't missed and "
                    + "its edges don't break into thin strokes.\nCost: Low to Medium where lamps light characters.");
            }
            if ((c.GiLampsCharaSoft || c.GiLampsCharaEven) && !knows)
                Ui.TextDisabled($"These two need the ReShade add-on 1.35 (this one is 1.{p.AddonMinorNow % 100:00}): the shadows are as before.");
            DrawCharaMaps(p, c, ref changed);
            if (ShowRetired && (c.GiLampsCharaSoft || c.GiLampsCharaEven))
            {
                var old = p.testCharaShadowOld;
                if (Ui.Checkbox("Test: these shadows as before##gilampscharaold", ref old)) p.testCharaShadowOld = old;
                if (ImGui.IsItemHovered()) Ui.Tip("Switches both options off while it's ticked, to compare. Not saved; \"Clear tests\" turns it off.");
            }
            ImGui.Unindent();
        }

        RaysEnd(byRays);

        Ui.Spacing();
        changed |= Ui.Checkbox("Their highlights##gilampsspec", ref c.GiLampsHighlights);
        if (ImGui.IsItemHovered()) Ui.Tip("Each lamp's highlight on what it lights: glints on wet stone and metal, sheen on skin and hair.");
        if (c.GiLampsHighlights)
        {
            ImGui.Indent();
            ImGui.PushTextWrapPos(0f);
            Ui.TextDisabled(GiSpecStatusText(p, c));
            ImGui.PopTextWrapPos();
            ImGui.SetNextItemWidth(220);
            changed |= Ui.SliderFloat("Strength##gilampsspec", ref c.GiLampsHighlightStrength, 0f, 4f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("1 = as the game's own lamps would shine with this light (the lamps' Strength above already in it).");
            if (p.AddonMinorNow < GiReviewAddonMinor) ImGui.BeginDisabled();
            changed |= Ui.Checkbox("Crisper highlights##gilampscrisp", ref c.GiLampsCrisp);
            if (p.AddonMinorNow < GiReviewAddonMinor) ImGui.EndDisabled();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Highlights aim at the lamp's nearest part, so a large lamp's reflection on a wet floor keeps its shape.\nCost: "
                + "about the same.");
            ImGui.Unindent();
        }

        Ui.Spacing();
        byRays = RaysRest(p, RaysPart.LampsSemi, true);
        changed |= Ui.Checkbox("On hair's soft edges, water and sheer cloth##gilampssemi", ref c.GiLampsSemi);
        if (ImGui.IsItemHovered()) Ui.Tip("The lamps' own light on hair's soft edges, water and sheer cloth too.\nCost: Low by day, Medium at night, and about 80 MB of video memory.");
        if (c.GiLampsSemi)
        {
            ImGui.Indent();
            changed |= Ui.Checkbox("Only the pixels drawn to this frame##gilampsseminow", ref c.GiLampsSemiNow);
            if (ImGui.IsItemHovered()) Ui.Tip("Lights only the pixels this frame's see-through layers covered, not every pixel ever covered.");
            if (c.GiLampsSemiNow && p.AddonMinorNow < Step7bAddonMinor)
                Ui.TextColored(WarnColour, "Needs the ReShade add-on 1.36: all of them are lit until it is installed.");
            ImGui.PushTextWrapPos(0f);
            Ui.TextDisabled(GiSemiStatusText(p, c));
            ImGui.PopTextWrapPos();
            ImGui.Unindent();
        }

        RaysEnd(byRays);

        Ui.Spacing();
        byRays = RaysRest(p, RaysPart.Lamps);
        changed |= Ui.Checkbox("Soft shadows only from the brightest lamps at each spot (faster)##gilampsimp", ref c.GiLampsImportance);
        if (ImGui.IsItemHovered()) Ui.Tip("Where many lamps light one spot, only the brightest few get soft shadows and highlights; the rest get plain "
            + "ones.\nCost: saves time in lamp-heavy places. Its shaders compile for a few seconds the first time.");
        if (c.GiLampsImportance)
        {
            ImGui.Indent();
            ImGui.SetNextItemWidth(220);
            changed |= Ui.SliderInt("Lamps kept soft##gilampsimp", ref c.GiLampsImportanceK, 1, 4);
            if (ImGui.IsItemHovered()) Ui.Tip("How many of the brightest lamps at each spot keep their soft shadows and highlights (1-4).");
            ImGui.SetNextItemWidth(220);
            changed |= Ui.SliderFloat("Fade down to##gilampsimp", ref c.GiLampsImportanceFade, 0f, 0.95f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("Lamps whose light is above this share of the last kept one fade from soft to plain. Lower is smoother but slower.");
            ImGui.PushTextWrapPos(0f);
            Ui.TextDisabled(PerfGpuStatusText(p.atmos));
            ImGui.PopTextWrapPos();
            ImGui.Unindent();
        }

        RaysEnd(byRays);

        if (!ShowRetired) return changed;
        Ui.Spacing();
        changed |= Ui.Checkbox("Their light bounces (experimental)##gilampsbounce", ref c.GiLampsBounce);
        if (ImGui.IsItemHovered()) Ui.Tip("The lamps' light bounces off walls, floors and furniture into the rest of the room, through probes round the camera. "
            + "Off-screen counts too.");
        if (c.GiLampsBounce)
        {
            ImGui.Indent();
            ImGui.PushTextWrapPos(0f);
            Ui.TextDisabled(GiBounceStatusText(p, c));
            ImGui.PopTextWrapPos();
            if (p.AddonMinorNow < GiReviewAddonMinor) ImGui.BeginDisabled();
            changed |= Ui.Checkbox("Probes against light leaks##gilampsbouncesqrt", ref c.GiLampsBounceSqrt);
            if (p.AddonMinorNow < GiReviewAddonMinor) ImGui.EndDisabled();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Probes keep their light so a lit side leaks less into a dark one beside it. Switching it can flash for a few "
                + "frames.\nCost: none. Untested.");
            ImGui.SetNextItemWidth(220);
            changed |= Ui.SliderFloat("Strength##gilampsbounce", ref c.GiLampsBounceStrength, 0f, 16f, "%.2f", ImGuiSliderFlags.Logarithmic);
            if (ImGui.IsItemHovered()) Ui.Tip("1 = the light the surfaces' colours would really pass on (with the lamps' own Strength already in it).");
            ImGui.SetNextItemWidth(220);
            changed |= Ui.SliderFloat("More bounces##gilampsbounce", ref c.GiLampsBounceMore, 0f, 1f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("Where a probe's ray lands, the light the probes there already have is passed on too, so light "
                + "bounces again and again over the frames. 0: one bounce only.");
            ImGui.SetNextItemWidth(220);
            changed |= Ui.SliderFloat("Steadiness##gilampsbounce", ref c.GiLampsBounceHysteresis, 0f, 0.99f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("How much of its light a probe keeps each time it's updated: higher is steadier (less "
                + "flicker) but slower to follow a lamp turning on or off (a big change is followed faster).");
            ImGui.SetNextItemWidth(220);
            changed |= Ui.SliderInt("Probes a frame##gilampsbounce", ref c.GiLampsBounceProbes, 256, 8192, "%d", ImGuiSliderFlags.Logarithmic);
            if (ImGui.IsItemHovered()) Ui.Tip("Of the 16,384, this many are updated each frame, in turn: more follows changes sooner and "
                + "costs more GPU time.");
            ImGui.SetNextItemWidth(220);
            if (Ui.SliderInt("Rays a probe##gilampsbounce", ref c.GiLampsBounceRays, 32, 256)) { c.GiLampsBounceRays = Math.Clamp((c.GiLampsBounceRays + 16) / 32 * 32, 32, 256); changed = true; }
            if (ImGui.IsItemHovered()) Ui.Tip("Each update's rays per probe (in 32s): more is smoother, costs more.");
            ImGui.SetNextItemWidth(220);
            changed |= Ui.SliderFloat("Probes' spacing##gilampsbounce", ref c.GiLampsBounceSpacing, 0.25f, 4f, "%.2f m", ImGuiSliderFlags.Logarithmic);
            if (ImGui.IsItemHovered()) Ui.Tip("The grid's step: closer shows finer bounce in a smaller box round you (32 x 16 x 32 probes "
                + "whatever the step); changing it starts every probe again.");
            changed |= Ui.Checkbox("The GI's bounce keeps to 1 m##gilampsbounce", ref c.GiLampsBounceNear);
            if (ImGui.IsItemHovered()) Ui.Tip("While the lamps' bounce is drawn, the GI's radius is held to 1 m so the two don't count the same light twice.");
            changed |= CompareBox("Compare (left half without)##gilampsbounce", ref c.GiLampsBounceCompare);
            if (ShowCompares) Ui.SameLine();
            changed |= Ui.Checkbox("The bounce alone##gilampsbounce", ref c.GiLampsBounceView);
            ImGui.Unindent();
        }
        return changed;
    }

    private static readonly string[] ReflQualities = { "Low (up to 32 steps)", "Medium (48)", "High (64)", "Ultra (96)" };

    private static void NowBeside(Configuration c, float v)
    {
        if (!(c.DayNight && c.FollowLight)) return;
        Ui.SameLine();
        Ui.TextDisabled($"now {v:0.00}");
    }

    private static bool DrawFollow(Plugin p, Configuration c)
    {
        var changed = Ui.Checkbox("Follow the light: these three keep their balance with the sun or moon##followlight", ref c.FollowLight);
        if (ImGui.IsItemHovered())
            Ui.Tip("On: your day and night values blend by how bright the main light is now (sun or moon, weather, dusk), not by the sun's "
                + "height alone.\nCost: none.");
        if (!c.FollowLight) return changed;
        ImGui.Indent();
        ImGui.PushTextWrapPos(0f);
        Ui.TextDisabled(p.FollowStatusText());
        ImGui.PopTextWrapPos();
        var cmp = p.followCompare;
        if (CompareBox("Compare: by the sun's height, as before (not saved)##followcmp", ref cmp)) p.followCompare = cmp;
        if (ImGui.IsItemHovered())
            Ui.Tip("While ticked, the three blend by the sun's height as they did before; untick to see them follow the light "
                + "again. Not saved: it is off when the game starts.");
        ImGui.Unindent();
        return changed;
    }

    internal string FollowStatusText()
    {
        if (!float.IsFinite(followRaw)) return followWhy.Length > 0 ? followWhy : "No reading yet.";
        var dim = MathF.Max(FollowMoonClearLum * Math.Clamp(config.Moonlight, 0f, 4f), 1e-4f);
        var span = MathF.Max(MathF.Log2(FollowBrightLum / dim), 1f);
        var light = followIsMoon ? "the moon" : "the sun";
        var stops = float.IsFinite(followStops) ? (followStops <= 0f ? "as bright as a clear day or brighter" : $"{followStops:0.0} stops under a clear day")
            : "none (dark)";
        var sunA = Lerp(config.WorldAmbient, config.WorldAmbientNight, nightNow);
        var sunF = Lerp(config.AmbientStrength, config.AmbientStrengthNight, nightNow);
        var sunC = Lerp(config.CameraLight, config.CameraLightNight, nightNow);
        var head = followCompare ? "Comparing: the sun's height is used now. " : "";
        return head + $"Main light now: {light}, {followKey:0.000} ({stops}; your night values are for {span:0.0} stops under). "
            + $"{followNight * 100f:0}% of the way to your night values (by the sun's height {nightNow * 100f:0}%). "
            + $"By the sun's height alone the three would be {sunA:0.00}, {sunF:0.00} and {sunC:0.00}.";
    }

    private static bool DrawEyes(Plugin p, Configuration c)
    {
        var changed = Ui.Checkbox("Eyes dim with the camera light (their catchlight)##cameyes", ref c.CameraLightEyes);
        if (ImGui.IsItemHovered())
            Ui.Tip("The catchlight in characters' eyes follows the Camera light setting, so eyes don't stay at full strength in a dark "
                + "face.");
        changed |= DrawGearRim(p, c);
        if (!c.CameraLightEyes) return changed;
        ImGui.Indent();
        ImGui.SetNextItemWidth(220);
        changed |= Ui.SliderFloat("How closely##cameyesk", ref c.CameraLightEyesStrength, 0f, 1f, "%.2f");
        if (ImGui.IsItemHovered())
            Ui.Tip("1: the catchlight dims exactly as the camera light (Camera light 0.20: the catchlight at 0.20). 0.5: half as "
                + "much in stops (0.20: 0.45). 0: the game's.");
        Ui.SameLine();
        if (Ui.SmallButton("Reset##cameyesk")) { c.CameraLightEyesStrength = Defaults.CameraLightEyesStrength; changed = true; }
        Ui.TextDisabled(p.EyesStatusText());
        ImGui.Unindent();
        return changed;
    }

    private static bool DrawGearRim(Plugin p, Configuration c)
    {
        var changed = Ui.Checkbox("Gear's rim light dims with the camera light##gearrim", ref c.GearRimFollow);
        const string tip = "The game adds a rim light along one side of characters' gear and clothes (a bright edge on the side away "
            + "from where it leans), made from its camera light and drawn through every shadow. "
            + (PublicBuild ? "Those edges can be" : "In your inn captures of 15:52 those edges were") + " up to 28 times as bright as the same gear facing you. Ticked: it follows Camera light, as the camera light's own "
            + "light does. The strength below multiplies it: 1 = the game's rim (with the camera light, if ticked), 0 = none. Skin, hair "
            + "and the eyes have no such rim. Needs the ReShade add-on 1.75 (1.73 dims it with the eyes' box instead).";
        if (ImGui.IsItemHovered()) Ui.Tip(tip);
        ImGui.Indent();
        ImGui.SetNextItemWidth(220);
        changed |= Ui.SliderFloat("Gear's rim light strength##gearrimk", ref c.GearRim, 0f, 1f, "%.2f");
        if (ImGui.IsItemHovered()) Ui.Tip(tip);
        Ui.SameLine();
        if (Ui.SmallButton("Reset##gearrimk")) { c.GearRim = Defaults.GearRim; changed = true; }
        Ui.TextDisabled(p.GearRimStatusText());
        ImGui.Unindent();
        return changed;
    }

    internal string GearRimStatusText()
    {
        var v = RimScaleNow();
        if (!atmos.TryReadCameraLight(out var r)) return "Gear's rim: needs the ReShade add-on 1.75.";
        if (!r.HasGearRim)
            return r.HasEyes ? "Gear's rim: this add-on (1.73) dims it with the eyes' box and value, not with this; needs the ReShade add-on 1.75."
                : "Gear's rim: the add-on hasn't found it (needs the ReShade add-on 1.75; restart the game after installing).";
        if (v < 0f || Math.Abs(v - 1f) < 0.001f) return "Gear's rim: at 1.00 (the game's).";
        return $"Gear's rim: x{v:0.00} now" + (r.EyesScaled ? " (characters drawn with it last frame)." : " (no character drawn with it last frame).");
    }

    internal string EyesStatusText()
    {
        var eye = EyeScaleNow();
        if (!atmos.TryReadCameraLight(out var r)) return "Eyes: needs the ReShade add-on 1.73.";
        if (!r.HasEyes) return "Eyes: the add-on hasn't found the eyes' catchlight (needs the ReShade add-on 1.73; restart the game after installing).";
        if (eye < 0f || Math.Abs(eye - 1f) < 0.001f) return "Eyes: the catchlight at 1.00 (the game's) while Camera light is at 1.00.";
        return $"Eyes: the catchlight at x{eye:0.00} now" + (r.EyesScaled ? " (characters drawn with it last frame)." : " (no character drawn with it last frame).");
    }

    private static bool DayNightRow(string label, string id, ref float day, ref float night, float dayDefault, float nightDefault, string tip,
                                    float max = 2f)
    {
        var changed = false;
        ImGui.SetNextItemWidth(105);
        changed |= Ui.SliderFloat($"##{id}day", ref day, 0f, max, "day %.2f");
        if (ImGui.IsItemHovered()) Ui.Tip(tip);
        Ui.SameLine();
        ImGui.SetNextItemWidth(105);
        changed |= Ui.SliderFloat($"{label}##{id}night", ref night, 0f, max, "night %.2f");
        if (ImGui.IsItemHovered()) Ui.Tip(tip);
        Ui.SameLine();
        if (Ui.SmallButton($"Reset##{id}dn")) { day = dayDefault; night = nightDefault; changed = true; }
        return changed;
    }

    private const string FakeSpecTip = "The game paints shine on every surface from up to three fixed directions, whatever lights it: "
        + "fake specular highlights, the same by day and by night (the first draw of its light pass). In some places they make "
        + "floors look wet or lit by a light that isn't there. 0 = none, 1.00 = the game's. "
        + "Needs the ReShade add-on.";

    private const float LeavesFull = 2.34f;
    private static bool DrawLeaves(Plugin p, Configuration c)
    {
        var changed = Ui.Checkbox("Leaves lit through from behind: trees and grass glow with the sun behind them", ref c.Leaves);
        if (ImGui.IsItemHovered())
            Ui.Tip("Leaves let sunlight through: the outer leaves glow when you look toward the sun. Needs the game's Shadow Softening on "
                + "Weak or Strong.");
        if (!c.Leaves) return changed;
        changed |= Ui.Checkbox("Tree and bush leaves##leaves", ref c.LeavesTrees);
        Ui.SameLine();
        changed |= Ui.Checkbox("Grass and small plants##leaves", ref c.LeavesGrass);
        ImGui.SetNextItemWidth(220);
        changed |= Ui.SliderFloat("How strong##leaves", ref c.LeavesAmount, 0f, 2f, "%.2f");
        if (ImGui.IsItemHovered())
            Ui.Tip("How brightly leaves glow with the light behind them. 1.00 is as strong as it was until now. At 0.43 a leaf lit from behind is about as "
                + "bright as one lit from the front.\nCost: none.");
        ImGui.SetNextItemWidth(220);
        changed |= Ui.SliderFloat("Reach into the canopy (m)##leaves", ref c.LeavesReach, 0.05f, 2f, "%.2f");
        if (ImGui.IsItemHovered())
            Ui.Tip("How deep light gets into a tree. Lower: only the outer leaves glow. Higher: whole bushes light up.");
        ImGui.SetNextItemWidth(220);
        changed |= Ui.SliderFloat("Glow towards the sun##leaves", ref c.LeavesLobe, 0f, 0.9f, "%.2f");
        if (ImGui.IsItemHovered())
            Ui.Tip("0: the light comes out of the leaves evenly. Higher: most of it goes on forwards, so leaves between you and the "
                + "sun glow brightest (at 0.35, twice as bright looking into the sun through them as side on).");
        Ui.SameLine();
        if (Ui.SmallButton("Reset##leaves"))
        {
            c.LeavesAmount = Defaults.LeavesAmount; c.LeavesReach = Defaults.LeavesReach; c.LeavesLobe = Defaults.LeavesLobe; c.LeavesTrees = Defaults.LeavesTrees; c.LeavesGrass = Defaults.LeavesGrass;
            changed = true;
        }
        changed |= Ui.Checkbox("Test view: leaves and grass show only this light##leaves", ref c.LeavesTest);
        Ui.TextDisabled(LeavesStatusText(p));
        return changed;
    }

    private static string LeavesStatusText(Plugin p)
    {
        if (!p.atmos.TryReadLeaves(out var r) || p.atmos.AddonMinor < 99)
            return "Waiting for the ReShade add-on (0.99 or later).";
        if ((r.Status & 2u) != 0) return "The shader failed to compile (see Lightwarden-Foliage-errors.txt in " + LwData.ShownOrGame + ").";
        if ((r.Status & 4u) != 0) return "The add-on couldn't make its resources (see ReShade.log).";
        var text = r.Why switch
        {
            0u => (r.Status & 1u) != 0 ? $"Drawn with the game's sun light ({r.Drawn:N0} frames so far)." : "Waiting for the game's sun light pass.",
            1u => "No sun shadow maps this frame: needs the game's Shadow Softening on Weak or Strong.",
            2u => "Not drawn: the game's sun pass binds its constants in a way the add-on doesn't put back (status 2).",
            3u => "Not drawn: the sun pass's depth/stencil state couldn't be copied (status 3).",
            4u => "Not drawn: the sun pass doesn't draw into the light buffers here (status 4).",
            5u => "Not drawn: its shader or resources aren't ready (status 5).",
            6u => "No sun light pass lately (night, indoors, or the sun's light off).",
            7u => "Not drawn: something else skips the game's sun pass this frame (the light-buffer test).",
            _ => $"Status {r.Why}.",
        };
        if ((r.Status & 8u) != 0)
            text += r.LeafBack > 0f || r.GrassBack > 0f
                ? $" The game's own light through them: leaves {r.LeafBack:0.##}, grass {r.GrassBack:0.##}."
                : " The game gives leaves and grass no light through them of its own.";
        return text;
    }

    private static string FakeSpecStatusText(Plugin p)
    {
        var b = p.bridge;
        var now = p.FakeSpecularNow();
        if (b == null || b.FakeDraws == 0)
            return Math.Abs(now - 1f) < 0.001f ? "Fake highlights: at 1.00 (the game's)." : "Fake highlights: not seen yet (needs the ReShade add-on, in the world).";
        return $"Fake highlights: x{now:0.00} now ({b.FakeDraws} draw{(b.FakeDraws == 1 ? "" : "s")} last frame).";
    }

    private static string WorldAmbientStatusText(SharedBridge? b, Configuration c, float now)
    {
        if (b == null || b.ShadowStatus == 0) return "World ambient: add-on not detected (it needs Lightwarden.addon64).";
        if (!c.Enabled || Math.Abs(now - 1f) < 0.001f) return "World ambient: off at 1.00 (the game's).";
        var st = b.AmbStatus;
        if ((st & 1u) == 0 && (st & 2u) == 0) return "World ambient: waiting for the game's lighting shaders (restart the game after installing the add-on).";
        var text = $"World ambient: {b.AmbObjects:N0} object draws and {b.AmbFull:N0} background passes scaled last frame, {b.AmbCostUs / 1000f:0.00} ms CPU.";
        if ((st & 4u) != 0) text += " Background pass failed (see ReShade.log): only objects are scaled.";
        else if ((st & 2u) == 0) text += " This zone has no full-screen background pass.";
        if (b.AmbMissing > 0) text += $" {b.AmbMissing:N0} left as the game's.";
        return text;
    }

    private static bool DrawFaintGlows(Plugin p, Configuration c)
    {
        var changed = false;
        const string tip = "Some gear has a faint glow in its colour table (#080808, say). Under Lightwarden's darker nights it shows, and the piece "
            + "looks grey. This keeps glows at or below #101010 at the value below (blended up to #303030; brighter glows stay as they are). "
            + "Cost: a few instructions per gear pixel. Needs the ReShade add-on 1.208.3.";
        changed |= Ui.Checkbox("Dim faint gear glows", ref c.FaintGlows);
        if (ImGui.IsItemHovered()) Ui.Tip(tip);
        if (!c.FaintGlows) return changed;
        if (c.DayNight)
        {
            changed |= DayNightRow("Faint gear glows keep", "faintglow", ref c.FaintGlow, ref c.FaintGlowNight, Defaults.FaintGlow, Defaults.FaintGlowNight, tip, 1f);
            NowBeside(c, p.faintGlowNow);
        }
        else
        {
            ImGui.SetNextItemWidth(220);
            changed |= Ui.SliderFloat("Faint gear glows keep", ref c.FaintGlow, 0f, 1f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip(tip);
            Ui.SameLine();
            if (Ui.SmallButton("Reset##faintglow")) { c.FaintGlow = Defaults.FaintGlow; changed = true; }
        }
        Ui.TextDisabled(FaintGlowStatusText(p, c));
        return changed;
    }

    private static string FaintGlowStatusText(Plugin p, Configuration c)
    {
        if (!p.atmos.TryReadCameraLight(out var r) || !r.HasGlow) return "Faint gear glows: needs the ReShade add-on 1.208.3 or newer.";
        if (!(c.Enabled && c.LightingTweaks)) return "Faint gear glows: off with Lightwarden or Lighting controls off.";
        if (p.faintGlowNow >= 0.999f) return "Faint gear glows: at 1.00 (the game's) now.";
        var text = r.GlowDraws > 0 ? $"Faint gear glows: kept at x{p.faintGlowNow:0.00} on {r.GlowDraws:N0} gear draws last frame." : "Faint gear glows: no gear drawn last frame.";
        if (r.GlowRefused) text += " Some gear shaders couldn't take it (see ReShade.log).";
        return text;
    }

    private static bool DrawShineEyeEmissive(Plugin p, Configuration c)
    {
        const string shineTip = "A sphere map adds a fixed shine to metal and gloss (jewellery, piercings, armour) after the "
            + "game's lighting, so it didn't dim with Lightwarden's darker light and could glow white. Ticked: it dims as World "
            + "ambient does. The strength multiplies it (1: the game's).\nCost: a few instructions per gear pixel. Needs the "
            + "ReShade add-on " + ShineEyeAddon + ".";
        const string eyeTip = "An eye material's emissive colour (many eye mods have one) is added after the game's lighting, so "
            + "it didn't dim with Lightwarden's darker light. Ticked: it dims as Camera light dims the face. The strength multiplies "
            + "it (1: the game's).\nCost: a few instructions per eye pixel. Needs the ReShade add-on " + ShineEyeAddon + ".";
        var changed = Ui.Checkbox("Sphere-map shine dims with World ambient##shine", ref c.ShineFollow);
        if (ImGui.IsItemHovered()) Ui.Tip(shineTip);
        ImGui.Indent();
        ImGui.SetNextItemWidth(220);
        changed |= Ui.SliderFloat("Sphere-map shine strength##shinek", ref c.Shine, 0f, 2f, "%.2f");
        if (ImGui.IsItemHovered()) Ui.Tip(shineTip);
        Ui.SameLine();
        if (Ui.SmallButton("Reset##shinek")) { c.Shine = Defaults.Shine; changed = true; }
        Ui.TextDisabled(p.ShineEyeStatusText(c, false));
        ImGui.Unindent();
        changed |= Ui.Checkbox("Eye emissive dims with the camera light##eyeemis", ref c.EyeEmissiveFollow);
        if (ImGui.IsItemHovered()) Ui.Tip(eyeTip);
        ImGui.Indent();
        ImGui.SetNextItemWidth(220);
        changed |= Ui.SliderFloat("Eye emissive strength##eyeemisk", ref c.EyeEmissive, 0f, 2f, "%.2f");
        if (ImGui.IsItemHovered()) Ui.Tip(eyeTip);
        Ui.SameLine();
        if (Ui.SmallButton("Reset##eyeemisk")) { c.EyeEmissive = Defaults.EyeEmissive; changed = true; }
        Ui.TextDisabled(p.ShineEyeStatusText(c, true));
        ImGui.Unindent();
        return changed;
    }

    private const string ShineEyeAddon = PublicBuild ? "1.208.8" : "1.208.26 (package 101)";
    internal string ShineEyeStatusText(Configuration c, bool eyes)
    {
        var name = eyes ? "Eye emissive" : "Sphere-map shine";
        if (!atmos.TryReadCameraLight(out var r) || !r.HasShineEye) return name + ": needs the ReShade add-on " + ShineEyeAddon + ".";
        if (!(c.Enabled && c.LightingTweaks)) return name + ": off with Lightwarden or Lighting controls off.";
        var v = eyes ? EyeEmissiveNow() : ShineNow();
        if (v < 0f) return name + ": at 1.00 (the game's) now.";
        if (!eyes)
            return $"{name}: x{v:0.00} now"
                + (r.ShineDrew ? " (gear drawn with it last frame)." : " (no gear with a sphere map drawn last frame).");
        var text = $"{name}: x{v:0.00} now"
            + (r.EyeEmissiveDrew ? " (eyes drawn with it last frame)." : " (no eyes drawn with it last frame).");
        if (r.EyeEmissiveRefused) text += " An eye shader couldn't take it (see ReShade.log).";
        return text;
    }

    private static string CameraLightStatusText(Plugin p, Configuration c)
    {
        var want = c.Enabled && c.LightingTweaks ? p.camLightNow : 1f;
        if (!p.atmos.TryReadCameraLight(out var r))
            return p.atmos.AddonMinor >= 115 ? "Camera light: waiting for the add-on." : "Camera light: needs the ReShade add-on 1.15 (Lightwarden.addon64).";
        if (Math.Abs(want - 1f) < 0.001f) return "Camera light: off at 1.00 (the game's).";
        if ((r.Status & 4u) == 0) return "Camera light: no character shader that reads it seen yet (restart the game after installing the add-on).";
        if (r.Scaled == 0 && r.Left == 0) return $"Camera light: x{want:0.00}; no character drawn last frame.";
        var text = $"Camera light: {r.Scaled:N0} character draws at x{r.Scale:0.00} last frame";
        if (r.GameDiffuse >= 0f)
            text += r.HasSkin && r.GameSkinDiffuse >= 0f
                ? $" (the game's light {r.GameDiffuse:0.00}, highlight {r.GameSpecular:0.00}; on skin {r.GameSkinDiffuse:0.00}, {r.GameSkinSpecular:0.00})"
                : $" (the game's light {r.GameDiffuse:0.00}, highlight {r.GameSpecular:0.00})";
        if (r.Left > 0) text += $", {r.Left:N0} left as the game's";
        return text + ".";
    }

    private static readonly string[] SkinQualities = { "Low (12 samples)", "Medium (16)", "High (24)", "Ultra (32)" };

    private static bool DrawCharacters(Plugin p, Configuration c)
    {
        var changed = false;
        if (Ui.Pg("body"))
        {
            changed |= DrawCharaBudget(p, c);
            Ui.Heading("Steps");
            Help("When a character steps onto something (running across a chair, up a ledge), the game lifts it at once, and the model "
                + "pops up and back down. With this on, the model's height eases after such a step instead (about 0.15 s), while the "
                + "character itself stays where the game has it: the camera, targeting and the server are unchanged. Jumps, falls, "
                + "slopes, mounts, teleports and drops bigger than the largest step pass through as before. Not in cutscenes or GPose.");
            string st;
            if (!p.Gm(GameFeature.Steps)) st = p.selfTest.Off(GameFeature.Steps);
            else if (p.steps.Failed) st = p.steps.Status;
            else if (!(c.Enabled && c.StepSmoothing)) st = "Off: the game's own steps.";
            else if (p.state != "Gameplay") st = "Waiting: only in gameplay (not in cutscenes, GPose or loading screens).";
            else if (p.steps.Status != "Ready.") st = p.steps.Status;
            else st = $"On: {(p.steps.Smoothing > 0 ? $"easing {p.steps.Smoothing} character(s) now" : "nothing to ease right now")}; "
                + $"{p.steps.StepsTaken} step(s) eased so far (the largest {p.steps.Largest:0.00} m), {p.steps.Tracked} character(s) followed"
                + (p.steps.JumpsLetGo > 0 ? $", {p.steps.JumpsLetGo} jump start(s) let go" : "") + ".";
            ImGui.PushTextWrapPos(0f);
            Ui.TextDisabled(st);
            ImGui.PopTextWrapPos();
            changed |= Ui.Checkbox("Smooth steps (chairs, ledges)", ref c.StepSmoothing);
            Ui.SameLine();
            changed |= Ui.Checkbox("Other characters too##steps", ref c.StepOthers);
            if (ImGui.IsItemHovered()) Ui.Tip("Off: only your own character.");
            changed |= Ui.SliderFloat("Easing time##steps", ref c.StepSettle, 0.05f, 0.4f, "%.2f s");
            if (ImGui.IsItemHovered()) Ui.Tip("How long the model takes to catch up after a step (to within 5 %). Shorter keeps the feet "
                + "closer to what they stand on, longer is softer.");
            changed |= Ui.SliderFloat("Largest step##steps", ref c.StepLargest, 0.2f, 1.2f, "%.2f m");
            if (ImGui.IsItemHovered()) Ui.Tip("Height changes bigger than this in one frame (a drop, a teleport) pass at once.");
            if (Ui.SmallButton("Reset steps")) { c.StepSettle = Defaults.StepSettle; c.StepLargest = Defaults.StepLargest; c.StepOthers = Defaults.StepOthers; changed = true; }

            Ui.Heading("Feet");
            Help("While a character stands or turns on the spot, each foot goes onto the ground under it: lifted onto a seat, a "
                + "ledge or the high side of a slope with the knee bent, and the body lowered a little when a foot is over lower "
                + "ground. Feet tilt with a slope (up to 25 degrees).\nNot in jumps, on mounts, in emotes, while sitting, in "
                + "cutscenes or in GPose. Without \"Walking too\" it fades out as the character walks.\nWith \"Ground from the "
                + "screen\" the feet find real steps where the game's collision has a ramp.");
            string fs;
            if (!p.Gm(GameFeature.FootIk)) fs = p.selfTest.Off(GameFeature.FootIk);
            else if (p.feet.Failed) fs = p.feet.Status;
            else if (!(c.Enabled && c.FootIk)) fs = "Off: the game's own feet.";
            else if (p.state != "Gameplay") fs = "Waiting: only in gameplay (not in cutscenes, GPose or loading screens).";
            else if (p.feet.Status != "Ready.") fs = p.feet.Status;
            else fs = $"On: {p.feet.Characters} character(s) followed, {(p.feet.Adjusting > 0 ? $"{p.feet.Adjusting} with feet on uneven ground" : "all on flat ground right now")}"
                + (p.feet.Adjusting > 0 ? $" (the largest foot move {p.feet.LargestLift:0.00} m" + (p.feet.LargestDrop > 0.005f ? $", body lowered {p.feet.LargestDrop:0.00} m)" : ")") : "")
                + (p.feet.KeptOf > 0 ? (p.feet.KeptOk == p.feet.KeptOf ? "; the legs reach the picture." : $"; only {p.feet.KeptOk} of {p.feet.KeptOf} reached the picture (something re-posed them).") : ".")
                + (p.feet.OffThread ? " (The game's animation update ran off its main thread.)" : "")
                + (p.feet.CallsPerFrame > 1 ? $" ({p.feet.CallsPerFrame} animation updates a frame.)" : "")
                + (c.FootIkWalk && p.feet.WalkingNow > 0 ? $" Walking with the ground: {p.feet.WalkingNow}." : "");
            ImGui.PushTextWrapPos(0f);
            Ui.TextDisabled(fs);
            if (c.Enabled && c.FootIk && c.FootIkScreen && p.state == "Gameplay" && p.feet.Status == "Ready.")
            {
                var sst = p.feet.ScreenStatus;
                string ss;
                if ((sst & 0x80u) == 0) ss = "Ground from the screen: no answer from the add-on (it needs add-on 0.99.9.5, and a game restart after installing it).";
                else if ((sst & 4u) != 0) ss = "Ground from the screen: the add-on's shader failed to compile (see ReShade.log); the collision is used.";
                else if ((sst & 8u) != 0) ss = "Ground from the screen: the add-on couldn't make its buffers (see ReShade.log); the collision is used.";
                else if ((sst & 64u) != 0) ss = "Ground from the screen: the game's camera is bound in a way the add-on can't read right now; the collision is used.";
                else if ((sst & 512u) != 0) ss = "Ground from the screen: the scene isn't drawn in the corner of its targets (an unusual upscaler?); the collision is used.";
                else if (p.feet.ScreenAnswers == 0) ss = "Ground from the screen: waiting for the add-on's answers.";
                else if (!p.feet.ScreenMask) ss = "Ground from the screen: the add-on can't tell characters apart in the picture right now (no G-buffer type ids), "
                    + "so its answers aren't used; the collision is used.";
                else ss = $"Ground from the screen: {p.feet.ScreenKnown} heights known round here, {p.feet.FeetOnScreen} feet on them now, "
                    + $"{p.feet.QueriesLastFrame} points asked last frame.";
                Ui.TextDisabled(ss);
            }
            ImGui.PopTextWrapPos();
            changed |= Ui.Checkbox("Foot IK###Feet on the ground", ref c.FootIk);
            Ui.SameLine();
            changed |= Ui.Checkbox("Other characters too##feet", ref c.FootIkOthers);
            if (ImGui.IsItemHovered()) Ui.Tip("Off: only your own character. On: also the 10 nearest characters within 20 m.");
            changed |= Ui.Checkbox("Walking too (stairs, slopes)##feet", ref c.FootIkWalk);
            if (ImGui.IsItemHovered()) Ui.Tip("While walking or running, every foot follows the ground: steps land on stair treads, and the body dips to the lower "
                + "foot.");
            Ui.SameLine();
            changed |= Ui.Checkbox("Ground from the screen##feet", ref c.FootIkScreen);
            if (ImGui.IsItemHovered()) Ui.Tip("Finds stair steps from the picture, since the game's collision makes them ramps.");
            changed |= Ui.Checkbox("Ground from the world's models##feet", ref c.FootIkWorld);
            if (ImGui.IsItemHovered()) Ui.Tip("Finds stair steps in the scenery's models around characters, so a skirt or a crowd can't hide them; works in "
                + "cutscenes too.\nCost: Low on average, with a short spike about once a second (more often while you move fast), and up to about 200 MB for nearby models.");
            if (c.FootIkWorld)
            {
                var wg = p.worldGround;
                ImGui.PushTextWrapPos(0f);
                Ui.TextDisabled(wg.Status == "Off." || wg.Status.StartsWith("Waiting") || wg.Status.StartsWith("Stopped") || wg.Status == "No layout." || wg.Status == "Nobody followed."
                    ? "World's models: " + wg.Status
                    : $"World's models: {wg.Pieces} part(s) with ground in use, of {wg.Parts} reaching near ({wg.Waiting} still to read"
                      + (wg.LeftOut > 0 ? $", {wg.LeftOut} left out for memory" : "") + $"), {wg.PieceMb:0.0} MB; "
                      + $"the last walk {wg.WalkMs:0.00} ms over {wg.Walked} parts; last frame {wg.AnsweredLast} of {wg.AskedLast} points answered"
                      + (p.state == "Cutscene" ? $", {p.feet.CutOnWorld} cutscene feet asked it." : $", {p.feet.FeetOnWorld} feet asked it.")
                      + (wg.WideMost > 200 ? $" (One part has {wg.WideMost} wide triangles.)" : ""));
                ImGui.PopTextWrapPos();
            }
            if (ShowRefinements)
            {
                changed |= Ui.Checkbox("Feet tilt sideways on slopes##feet", ref c.FootIkRoll);
                if (ImGui.IsItemHovered()) Ui.Tip("On a slope, each foot also tilts sideways to lie flat on the ground (up to 15 degrees).\nCost: none.");
                if (c.FootIkRoll)
                {
                    Ui.SameLine();
                    ImGui.SetNextItemWidth(140);
                    changed |= Ui.SliderFloat("Strength##feetroll", ref c.FootIkRollStrength, 0f, 1f, "%.2f");
                    if (ImGui.IsItemHovered()) Ui.Tip("How much of the ground's side slope the foot takes. 1: all of it (up to 15 degrees).");
                }
                changed |= Ui.Checkbox("Softer knees at full stretch##feet", ref c.FootIkSoftKnee);
                if (ImGui.IsItemHovered()) Ui.Tip("A leg reaching down eases to a stop instead of locking straight, so stepping down stairs doesn't pop.\nCost: "
                    + "none.");
                Ui.SameLine();
                changed |= Ui.Checkbox("In standing emotes##feet", ref c.FootIkEmotes);
                if (ImGui.IsItemHovered()) Ui.Tip("Foot IK stays on through standing emotes (leaning, reading, playing). Sitting, kneeling and lying emotes are "
                    + "left as they are.\nCost: none.");
            }
            changed |= Ui.SliderFloat("Skirts follow a raised leg##feet", ref c.FootIkSkirt, 0f, 1f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("How far a skirt's front follows a raised thigh before the game's cloth takes over. 0: as animated. Raise it if a "
                + "long skirt clips a raised leg.");
            changed |= Ui.Checkbox("Show the rays under your feet##feet", ref c.FootIkShow);
            if (ImGui.IsItemHovered()) Ui.Tip("Shows where the ground is found under your body and feet: green dots found, red circles not found, small cyan "
                + "dots the screen's heights.");
            changed |= DrawLocomotion(p, c);
            changed |= DrawFeetInCutscenes(p, c);
        }

        return changed;
    }

    private static bool DrawSkin(Plugin p, Configuration c)
    {
        var changed = false;
        if (Ui.Pg("skin"))
        {
            Help("Replaces the game's subsurface scattering, the blur of light under skin that makes it look soft and gives "
                + "shadow edges on faces their warm red rim. The game blurs in two straight passes with 17 fixed samples each, which shows "
                + "as faint cross-shaped smears and steps up close. Lightwarden does one round blur with a measured skin falloff "
                + "(sharp near the light, long red tail), matched to the game's own settings for each race and material, with "
                + "samples rotated per pixel. Mostly visible in close-ups and gpose.");
            var b = p.bridge;
            string st;
            if (b == null || b.ShadowStatus == 0) st = "Add-on not detected.";
            else if (b.SkinStatus == 2) st = "The skin shader failed to compile: See ReShade.log and Lightwarden-Skin-errors.txt.";
            else if (b.SkinStatus == 3) st = "The game's skin shader changed (patch?): Lightwarden leaves it alone.";
            else if (b.SkinStatus == 0) st = "Waiting: the game hasn't loaded its skin shader yet (restart the game after installing the add-on).";
            else if (!(c.Skin && c.Enabled)) st = "Off: the game's own blur.";
            else st = b.SkinDraws > 0 ? "Active." : "Ready (no skin on screen).";
            Ui.TextDisabled(st);
            changed |= Ui.Checkbox("Lightwarden skin", ref c.Skin);
            if (ImGui.IsItemHovered()) Ui.Tip("Light spreads softly under the skin, so faces and hands look less like plastic."
                + "\nCost: Low; too small to measure in the cost sweeps.");
            Ui.SameLine();
            changed |= CompareBox("Compare (left half: game, right half: Lightwarden)##skin", ref c.SkinCompare);
            changed |= Ui.SliderFloat("Softness##skin", ref c.SkinSoftness, 0.25f, 2.5f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("How far light spreads under the skin, relative to the game's own setting for that skin. "
                + "1.00 = the game's width. Lower keeps more detail, higher looks waxier.");
            var q = Math.Clamp(c.SkinQuality, 0, SkinQualities.Length - 1);
            ImGui.SetNextItemWidth(220);
            if (Ui.BeginCombo("Quality##skin", SkinQualities[q]))
            {
                for (var i = 0; i < SkinQualities.Length; i++)
                    if (ImGui.Selectable(SkinQualities[i], i == q)) { c.SkinQuality = i; changed = true; }
                ImGui.EndCombo();
            }
            if (ImGui.IsItemHovered()) Ui.Tip("More samples = less grain in the blur (DLAA/TAA smooths most of it anyway).");
            if (Ui.SmallButton("Reset skin")) { c.SkinSoftness = Defaults.SkinSoftness; c.SkinQuality = Defaults.SkinQuality; changed = true; }

            Ui.Heading("Sunlight through thin skin");
            Help("With the sun behind a character, ears, fingers and the edges of the nose glow red where the light comes "
                + "through. For every bit of skin facing away from the sun, Lightwarden measures how much of the character is between it "
                + "and the sun (from its own sharp copy of the game's character shadow map) and lets through what that much skin would: "
                + "through a millimetre mostly red, through a few nothing. The skin blur then spreads it like any other light. "
                + "Walls and roofs in the way, and cloud shadows, stop it.");
            Ui.TextDisabled(TransmissionStatusText(p, c));
            changed |= Ui.Checkbox("Light through thin skin##trans", ref c.SkinTransmission);
            changed |= Ui.SliderFloat("Strength##trans", ref c.SkinTransmissionStrength, 0f, 4f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("1 = the light skin of that thickness lets through. Higher to exaggerate it.");
            changed |= Ui.SliderFloat("Reach (mm)##trans", ref c.SkinTransmissionReach, 1f, 20f, "%.1f");
            if (ImGui.IsItemHovered()) Ui.Tip("How thick skin can be and still glow (where the red is down to a tenth). Real skin: about 2 mm. "
                + "The default 6 lets ears and fingers glow clearly; higher reaches thicker parts (the nose, a hand's edge).");
            changed |= Ui.Checkbox("Test: skin and hair show only the light coming through##trans", ref c.SkinTransmissionTest);
            if (ImGui.IsItemHovered()) Ui.Tip("Skin and hair get only this light (four times brighter), black where none comes through, so you "
                + "can see where it lands. Needs the sun behind the character.");
            if (Ui.SmallButton("Reset##trans")) { c.SkinTransmissionStrength = Defaults.SkinTransmissionStrength; c.SkinTransmissionReach = Defaults.SkinTransmissionReach; changed = true; }
            changed |= Ui.Checkbox("Lamps shine through thin skin too##translamps", ref c.SkinTransmissionLamps);
            if (ImGui.IsItemHovered()) Ui.Tip("Lamps shine through ears and fingers like the sun does, from up to four lamps with character shadow maps.\nCost: Low"
                + ", only on skin.");
            if (c.SkinTransmissionLamps)
            {
                ImGui.Indent();
                changed |= Ui.SliderFloat("Lamps' strength##translamps", ref c.SkinTransmissionLampsStrength, 0f, 4f, "%.2f");
                if (ImGui.IsItemHovered()) Ui.Tip("x the skin's Strength above, for the lamps' light only. 1: as the lamps light the skin's other side.");
                CompareBox("Compare (left half without the lamps')##translamps", ref p.transLampsCompare);
                if (ImGui.IsItemHovered()) Ui.Tip("The left half of the screen without the lamps' light through skin, the right half with it. Not saved.");
                ImGui.PushTextWrapPos(0f);
                Ui.TextDisabled(TransLampsStatusText(p, c));
                ImGui.PopTextWrapPos();
                ImGui.Unindent();
            }

            ImGui.BeginDisabled(p.AddonMinorNow < TransLightsAddonMinor);
            changed |= Ui.Checkbox("GPose lights and the game's lamps shine through thin skin too##translights", ref c.SkinTransmissionLights);
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("GPose lights, Brio's and the game's lamps shine through thin skin like the sun. Needs their character shadows through "
                + "\"Soft lamp shadows\".\nCost: Almost free in play, Low in a close-up with several lights.");
            if (c.SkinTransmissionLights)
            {
                ImGui.Indent();
                ImGui.SetNextItemWidth(220);
                changed |= Ui.SliderInt("Lights at most##translights", ref c.SkinTransmissionLightsMax, 1, 8);
                if (ImGui.IsItemHovered()) Ui.Tip("The lights that give it, brightest and nearest to the camera first. The rest are left "
                    + "out and counted on the line below. Cost: as above, per light.");
                CompareBox("Compare (left half without these lights')##translights", ref p.transLightsCompare);
                if (ImGui.IsItemHovered()) Ui.Tip("The left half of the screen without these lights' light through skin. Not saved.");
                ImGui.PushTextWrapPos(0f);
                Ui.TextDisabled(TransLightsStatusText(p, c));
                ImGui.PopTextWrapPos();
                ImGui.Unindent();
            }
            ImGui.EndDisabled();

            Ui.Separator();
        }
        if (Ui.Pg("hair"))
        {
            Ui.Heading("Sunlight through hair");
            Help("With the sun behind a character and the camera looking towards it, hair lights up along its outline in its own "
                + "colour: bright on light hair, dim on black. Fur and fluffy ears too. Lightwarden measures how much hair lies between each "
                + "strand and the sun (from the same sharp copy of the character shadow map) and lets light through centimetres of it, "
                + "strongest when you look into the light. Nothing gets through the head. The game draws hair twice, a solid core and soft "
                + "blended edges; both get it. Only characters in the character shadow map (around you) do.");
            Ui.TextDisabled(HairStatusText(p, c));
            changed |= Ui.Checkbox("Light through hair##hairt", ref c.HairTransmission);
            changed |= Ui.SliderFloat("Strength##hairt", ref c.HairTransmissionStrength, 0f, 4f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("1 = at full backlight, thin strands get as much light as the sun gives a surface facing it.");
            changed |= Ui.SliderFloat("Reach (cm)##hairt", ref c.HairTransmissionReach, 0.3f, 6f, "%.1f");
            if (ImGui.IsItemHovered()) Ui.Tip("How much hair the light gets through (down to about a third). Low: only the outermost strands glow. "
                + "High: thicker parts glow too.");
            changed |= Ui.SliderFloat("Spread##hairt", ref c.HairTransmissionSpread, 0f, 1f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("0: only when you look straight into the light through the hair. 1: side light makes it glow too.");
            if (Ui.SmallButton("Reset##hairt")) { c.HairTransmissionStrength = Defaults.HairTransmissionStrength; c.HairTransmissionReach = Defaults.HairTransmissionReach; c.HairTransmissionSpread = Defaults.HairTransmissionSpread; changed = true; }

            Ui.Heading("Sunlight in hair as a volume");
            Help("The game lights each hair card like a flat sheet: a card facing away from the sun goes dark along a hard line, "
                + "and hair under hair gets a hard-edged shadow. These options light hair as a volume: no dark card facets, light "
                + "through a centimetre or so of hair, and a deeper colour inside. Fur and fluffy ears count as hair.\nThe soft "
                + "light reaches all hair on screen; the soft shadows your own character's; the deeper colour characters near "
                + "you.\nNeeds \"Soft sun shadows\" and the game's Shadow Softening at Weak or Strong.");
            Ui.TextDisabled(HairSunStatusText(p, c));
            changed |= Ui.Checkbox("Soft light in hair (no card facets)##hairsun", ref c.HairSoftLight);
            if (ImGui.IsItemHovered()) Ui.Tip("Replaces part of the sun's light on hair with light scattered through the strands: smooth over the head, no dark card "
                + "facets.\nCost: Almost free, Low in a close-up.");
            ImGui.Indent();
            changed |= Ui.SliderFloat("Share##hairsun", ref c.HairSoftLightShare, 0f, 1f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("How much of the game's own sunlight on hair is replaced: 0 none (the game's look), 1 all of it. "
                + "0.75 keeps a little of the cards' shape. No cost.");
            changed |= Ui.SliderFloat("Brightness##hairsun", ref c.HairSoftLightBrightness, 0.5f, 1.5f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("How bright the soft light is. 1.15 keeps sunlit hair as bright as the game's on average (measured "
                + "with the sun behind the camera). Lower it if hair looks too bright from the side. No cost.");
            changed |= Ui.SliderFloat("Card shape##hairsun", ref c.HairSoftLightShape, 0f, 1f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("How much of each card's own direction the soft light keeps: 0 only the strands' (smoothest), "
                + "1 the cards' (their facets, softened). 0.33 is Unreal's mix. No cost.");
            ImGui.BeginDisabled(!c.HairSoftLight);
            changed |= Ui.Checkbox("Test: hair's sunlight only##hairsun", ref c.HairSunTest);
            ImGui.EndDisabled();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Hair gets only the soft light, no game sunlight, to check its shading. Needs the soft light on.");
            ImGui.Unindent();
            changed |= Ui.Checkbox("Soft shadows inside hair##hairsun", ref c.HairSoftShadows);
            if (ImGui.IsItemHovered()) Ui.Tip("Light gets through hair, so hair under hair is shaded softly, while heads and hats still cast hard shadows. Your own "
                + "character.\nCost: Almost free, and 32 MB of video memory.");
            ImGui.Indent();
            changed |= Ui.SliderFloat("Light gets through (cm)##hairsun", ref c.HairSoftShadowReach, 0.3f, 4f, "%.1f");
            if (ImGui.IsItemHovered()) Ui.Tip("How far sunlight reaches into hair. Low: hair shades itself hard. High: light goes deep.\nCost: none.");
            ImGui.Unindent();
            ImGui.BeginDisabled(p.AddonMinorNow < HairWideAddonMinor);
            changed |= Ui.Checkbox("Lighter hair-on-hair shadows (the sun's wider maps, cutscenes' close maps)##hairsun", ref c.HairWideSoft);
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("In the sun's wider shadow maps, hair's own cards shade hair only as dark as Darkness below. For everyone, cutscenes "
                + "too. Needs \"Soft sun shadows\".\nCost: Almost free, Low in close-ups.");
            ImGui.Indent();
            if (c.HairWideSoft)
            {
                changed |= Ui.SliderFloat("Darkness##hairwide", ref c.HairWideDark, 0f, 1f, "%.2f");
                if (ImGui.IsItemHovered()) Ui.Tip("How dark hair's own near shadow stays. 0: none of it (and no cost). 1: as before. "
                    + "Between: lighter, at the cost above.");
                changed |= Ui.SliderFloat("Nearer than (cm)##hairwide", ref c.HairWideStart, 0.5f, 10f, "%.1f");
                if (ImGui.IsItemHovered()) Ui.Tip("Hair nearer than this in front of hair casts no hard shadow on it. Higher: fewer blots from "
                    + "ponytails and thick fringes, but an ear's or a hat brim's shadow on the hair starts that far from where they touch. No cost.");
            }
            ImGui.EndDisabled();
            ImGui.Unindent();
            changed |= Ui.Checkbox("Deeper colour inside hair##hairsun", ref c.HairDepthColour);
            if (ImGui.IsItemHovered()) Ui.Tip("Light that came through hair takes on more of its colour (blonde turns golden) without getting brighter.\nCost: Almost fre"
                + "e.");
            ImGui.Indent();
            changed |= Ui.SliderFloat("Colour depth (cm)##hairsun", ref c.HairDepthColourReach, 0.5f, 6f, "%.1f");
            if (ImGui.IsItemHovered()) Ui.Tip("How much hair the light must come through to take on the full deeper colour. Low: the colour "
                + "deepens just under the surface. High: only deep inside. No cost.");
            ImGui.Unindent();
            changed |= CompareBox("Compare (left half: as before)##hairsun", ref c.HairSunCompare);
            if (ImGui.IsItemHovered()) Ui.Tip("The left half of the screen without these three, the right half with them.");
            if (Ui.SmallButton("Reset##hairsun"))
            {
                c.HairSoftLightShare = Defaults.HairSoftLightShare; c.HairSoftLightBrightness = Defaults.HairSoftLightBrightness; c.HairSoftLightShape = Defaults.HairSoftLightShape;
                c.HairSoftShadowReach = Defaults.HairSoftShadowReach; c.HairDepthColourReach = Defaults.HairDepthColourReach; c.HairOpacityStrength = Defaults.HairOpacityStrength;
                changed = true;
            }
            if (ImGui.IsItemHovered()) Ui.Tip("The sliders back to their defaults (the checkboxes stay as they are).");

            Ui.Heading("Hair's shadow on the face and body");
            Help("The game cuts hair's shadow at half coverage: a few stray strands over the forehead cast as dark a shadow as the whole fringe, "
                + "and thinner wisps cast none. With this on, Lightwarden makes hair's shadow from how much hair the sunlight crosses: thin hair "
                + "casts a light shadow, dense hair a dark one, with soft inner edges. Your own character and those around you (the character "
                + "shadow map). Needs Lightwarden's soft sun shadows and the game's Shadow Softening at Weak or Strong.");
            changed |= Ui.Checkbox("Hair's see-through shadows##hairop", ref c.HairOpacity);
            if (ImGui.IsItemHovered()) Ui.Tip("Hair's shadow by how much hair the light crosses, instead of yes or no.\nCost: Almost free by day, Medium at night, and about 38 MB of video memory.");
            ImGui.Indent();
            ImGui.SetNextItemWidth(220);
            changed |= Ui.SliderFloat("Strength##hairop", ref c.HairOpacityStrength, 0.25f, 4f, "%.2f", ImGuiSliderFlags.Logarithmic);
            if (ImGui.IsItemHovered()) Ui.Tip("1: each strand blocks as much light as its texture covers. Lower: all hair lets more "
                + "light through. Higher: thin hair shades more. No cost.");
            changed |= CompareBox("Compare (left half: a plain yes or no, as the game makes it)##hairop", ref c.HairOpacityCompare);
            if (ImGui.IsItemHovered()) Ui.Tip("The left half of the screen with hair's shadow cut at half coverage from the same data "
                + "(close to the game's own, not identical: the game's is drawn another way), the right half by how much hair the light crosses.");
            ImGui.Unindent();
            Ui.TextDisabled(HairOpacityStatusText(p, c));

            Ui.Heading("The soft edges of hair");
            Help("FFXIV draws the soft edges of hair in a later pass, with their own depth that never reaches the depth buffer "
                + "ReShade's effects read. So DoF and AO effects treat the edges as background (a halo around the hair), and Lightwarden's own "
                + "GI and AO lit them from whatever was behind them.");
            changed |= Ui.Checkbox("Edges get the core's GI and AO##hedge", ref c.HairEdgesMatch);
            if (ImGui.IsItemHovered()) Ui.Tip("Each edge pixel of hair takes Lightwarden's GI and AO from the solid hair nearest it. Hair and fur "
                + "only: sheer clothing keeps its own. Needs Lightwarden's GI or AO on.");
            Ui.TextDisabled(HairEdgeStatusText(p, c));
            {
                ImGui.BeginDisabled(!c.HairEdgesMatch);
                changed |= Ui.Checkbox("Smoother edges##hsmooth", ref c.HairEdgesSmooth);
                if (ImGui.IsItemHovered()) Ui.Tip("The edges borrow from several pixels of the solid hair, not just one, so long see-through hair "
                    + "doesn't break into bright and dark patches or flicker. Edges far from any solid hair keep more of their own light.\n"
                    + "Cost: Low (an estimate).");
                if (c.HairEdgesSmooth)
                {
                    Ui.SameLine();
                    var scmp = p.hairEdgesSmoothCompare;
                    if (CompareBox("Compare (left half as before)##hsmoothcmp", ref scmp)) p.hairEdgesSmoothCompare = scmp;
                    if (ImGui.IsItemHovered()) Ui.Tip("The left half of the screen as before, the right half smoother. Not saved.");
                }
                ImGui.EndDisabled();
            }
            {
                ImGui.BeginDisabled(!c.HairEdgesMatch);
                changed |= Ui.Checkbox("Even out the borrowed GI##hlend", ref c.HairLendFilter);
                if (ImGui.IsItemHovered()) Ui.Tip("Evens out the indirect light the soft edges borrow from the solid hair, over nearby edges of the "
                    + "same hair at about the same distance, so single edges don't come out as dark specks. Edges that found nothing borrow from "
                    + "their neighbours; direct light, highlights, AO and coverage are left alone.\nCost: Low.");
                if (c.HairLendFilter)
                {
                    Ui.SameLine();
                    var lcmp = p.hairLendFilterCompare;
                    if (CompareBox("Compare (left half as before)##hlendcmp", ref lcmp)) p.hairLendFilterCompare = lcmp;
                    if (ImGui.IsItemHovered()) Ui.Tip("The left half of the screen unfiltered, the right half evened out. Not saved.");
                    if (ShowRefinements)
                    {
                        changed |= Ui.SliderFloat("Radius (px at 1440p)##hlendr", ref c.HairLendRadius, 2f, 48f, "%.0f");
                        if (ImGui.IsItemHovered()) Ui.Tip("How far the evening-out reaches, in pixels at 1440 lines (scaled to your resolution). "
                            + "A test setting for now.\nCost: grows with the radius.");
                    }
                    var b = p.bridge;
                    var gst = b == null ? 0u : b.HairSemiStatus >> 8;
                    Ui.TextDisabled(b == null || b.ShadowStatus == 0 ? "" : (gst & 32u) != 0 ? "Active: evened out last frame."
                        : (gst & 64u) != 0 ? "Couldn't run last frame (its shaders or buffers): see ReShade.log."
                        : "Waiting: no soft edges of hair drawn last frame, the GI is off, the even-GI test is on, or the add-on is older.");
                }
                if (ShowRefinements)
                {
                    ImGui.BeginDisabled(!c.HairEdgesMatch || p.AddonMinorNow < FogClothAddon);
                    changed |= Ui.Checkbox("Sheer cloth gets GI##hcloth", ref c.HairClothLend);
                    ImGui.EndDisabled();
                    if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                        Ui.Tip("See-through clothing takes the indirect light and AO of the character's solid parts next to it, "
                            + "so sheer and solid parts of an outfit match. Off: it gets no GI and the AO of whatever is behind it.\n"
                            + "Cost: Low; a close-up of large sheer gear may take about half a millisecond (an estimate).");
                }
                if (ShowRefinements)
                {
                    var even = p.hairEvenGiTest;
                    if (Ui.Checkbox("Test: even GI on the soft edges##hevengi", ref even)) p.hairEvenGiTest = even;
                    if (ImGui.IsItemHovered()) Ui.Tip("A test: every soft edge of hair gets the same indirect light, the average of what the edges "
                        + "got the frame before. Their own direct light stays (the tips' shadow by its own switch). Specks that go are uneven GI; "
                        + "specks that stay are gaps in the hair. Needs Lightwarden's GI. Not saved.");
                }
                ImGui.EndDisabled();
            }
            {
                ImGui.BeginDisabled(!c.HairEdgesMatch);
                changed |= Ui.Checkbox("The tips take the hair's shadow##htips", ref c.HairTipsShadow);
                if (ImGui.IsItemHovered()) Ui.Tip("Holds the see-through tips of hair to the light on the hair they grow from, so shadowed hair doesn't get bright tips. " + "Needs \"Edges get the core's GI and AO\".");
                if (c.HairTipsShadow)
                {
                    Ui.SameLine();
                    var cmp = p.hairTipsCompare;
                    if (CompareBox("Compare (left half as before)##htipscmp", ref cmp)) p.hairTipsCompare = cmp;
                    if (ImGui.IsItemHovered()) Ui.Tip("The left half of the screen as before, the right half with the tips shadowed. Not saved.");
                }
                ImGui.EndDisabled();
            }
            changed |= Ui.Checkbox("Edges in ReShade's depth (DoF, AO effects)##hedge", ref c.HairEdgesInDepth);
            if (ImGui.IsItemHovered()) Ui.Tip("ReShade's effects get a depth buffer with the hair edges in it, so DoF keeps them sharp with the hair "
                + "and AO effects treat them as hair. Sheer parts of gear count the same way; water and scenery stay as before.");
            changed |= Ui.SliderFloat("Counts as hair from##hedge", ref c.HairEdgesDepthCoverage, 0.1f, 1f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("How solid a hair edge must be to count as hair in ReShade's depth. Lower: more edge stays sharp with the hair; "
                + "higher: more blurs with the background.");
            Ui.TextDisabled(HairDepthStatusText(p, c));
            if (Ui.SmallButton("Reset##hedge")) { c.HairEdgesDepthCoverage = Defaults.HairEdgesDepthCoverage; changed = true; }
            ImGui.BeginDisabled(!c.HairEdgesInDepth);
            changed |= Ui.Checkbox("...and their motion and normals (Crashpad)##hedge", ref c.HairEdgesSource);
            ImGui.EndDisabled();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                Ui.Tip("Hair's soft edges take the solid hair's motion and normals in ReShade, so motion blur moves them with the "
                    + "hair. Lightwarden Motion Blur and Crashpad read them.\nCost: Almost free.");
            if (ShowRefinements)
            {
                ImGui.Indent();
                ImGui.BeginDisabled(!c.HairEdgesInDepth || !c.HairEdgesSource || p.AddonMinorNow < Dec20FixAddon);
                changed |= Ui.Checkbox("Sheer gear moves with the character##hedgecloth", ref c.SheerGearMotion);
                ImGui.EndDisabled();
                if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                    Ui.Tip("See-through gear took the motion of whatever was behind it, so motion blur smeared it like the "
                        + "background. It now takes the motion of the character's solid parts next to it.\nCost: Almost free.");
                ImGui.Unindent();
            }
            Ui.TextDisabled(HairSourceStatusText(p, c));
        }
        if (Ui.Pg("skin")) { Ui.Heading("Eyes (close-ups)##face"); changed |= DrawFaces(p, c); }
        if (Ui.Pg("skin")) { Ui.Heading("Skin highlights (close-ups)##skinshine"); changed |= DrawSkinShine(p, c); }
        return changed;
    }

    private static string HairStatusText(Plugin p, Configuration c)
    {
        var b = p.bridge;
        if (b == null || b.ShadowStatus == 0) return "Add-on not detected.";
        if (!c.Enabled || !c.HairTransmission) return "Off.";
        var st = b.TransStatus;
        if ((st & 0x200u) != 0) return "The shader failed to compile: see ReShade.log and Lightwarden-Transmission-errors.txt.";
        if ((st & 0x400u) != 0) return "The add-on couldn't make its textures (see ReShade.log).";
        if (b.TransDrawn == 0)
            return (st & 0xFFu) switch
            {
                1 => "Waiting for the game's character shadow map: it needs Lightwarden's soft shadows and the game's Shadow Softening at Weak or Strong.",
                6 => "Waiting: no sun or moon light pass last frame (indoors there is none).",
                var w => $"Not running (reason {w}). See ReShade.log.",
            };
        if (b.HairSemiDrawn > 0) return "Active on the solid core and the soft edges.";
        return (b.HairSemiStatus & 0xFFu) switch
        {
            6 => "Active on the solid core; no pass for the soft edges last frame (none on screen).",
            1 => "Active on the solid core; the soft edges' pass came without its shadow masks.",
            var w => $"Active on the solid core; the soft edges' pass didn't run (reason {w}). See ReShade.log.",
        };
    }

    private static string HairSunStatusText(Plugin p, Configuration c)
    {
        var b = p.bridge;
        if (b == null || b.ShadowStatus == 0) return "Add-on not detected.";
        if (!c.Enabled || !(c.HairSoftLight || c.HairSoftShadows || c.HairDepthColour)) return "Off.";
        if (!p.atmos.TryReadHairSun(out var r)) return p.AddonMinorNow < 118 ? "Needs the ReShade add-on 1.18." : "Waiting for the add-on.";
        var st = r.Status;
        if ((st & 2u) == 0) return "Waiting for the add-on to take the settings.";
        var ts = b.TransStatus;
        if ((ts & 0x200u) != 0) return "The shader failed to compile: see ReShade.log and Lightwarden-Transmission-errors.txt.";
        if ((ts & 0x400u) != 0) return "The add-on couldn't make its textures (see ReShade.log).";
        if ((st & 128u) != 0)
            return "Waiting for the game's character shadow map: it needs Lightwarden's soft shadows and the game's Shadow Softening at Weak or Strong.";
        var parts = new System.Collections.Generic.List<string>();
        if (c.HairSoftLight)
        {
            if ((st & 12u) != 0) parts.Add((st & 8u) != 0 ? "soft light on the solid hair and its soft edges" : "soft light on the solid hair");
            else if ((st & 2048u) != 0) parts.Add("soft light held back while \"skin and hair show only the light coming through\" is on");
            else if ((st & 4096u) != 0) parts.Add("soft light couldn't be set up (its blend state; see ReShade.log)");
            else if ((st & 1024u) != 0) parts.Add($"soft light not running (Lightwarden's pass after the sun's: reason {b.TransStatus & 0xFFu})");
            else parts.Add("soft light ready (no sun light pass last frame)");
        }
        if (c.HairDepthColour && !c.HairSoftShadows && !c.HairSoftLight && !c.HairTransmission)
            parts.Add("the deeper colour needs the soft light or \"Sunlight through hair\" (it colours their light)");
        if (c.HairSoftShadows || (c.HairDepthColour && (c.HairSoftLight || c.HairTransmission)))
        {
            if ((st & 256u) != 0) parts.Add("the second copy of the character map couldn't be made (see ReShade.log)");
            else if ((st & 64u) != 0)
                parts.Add(r.CutDraws > 0 ? $"character map in two ({r.CutDraws} hair and fur draws, {r.OpaqueDraws} solid)"
                    : $"no hair or fur caster in the character map ({r.OpaqueDraws} solid draws): hair counts as solid");
        }
        if (c.HairSoftShadows)
        {
            if ((st & 48u) != 0) parts.Add((st & 32u) != 0 ? "soft shadows inside hair, on the solid hair and its soft edges" : "soft shadows inside hair");
            else if ((st & 512u) != 0) parts.Add("soft shadows inside hair need Lightwarden's soft sun shadows on");
            else parts.Add("soft shadows waiting");
        }
        if (r.UnknownCrc != 0) parts.Add(r.UnknownCrc == 1u ? "a caster of unknown kind (counted as solid)" : $"a caster of unknown kind 0x{r.UnknownCrc:X8} (counted as solid)");
        return parts.Count == 0 ? "Ready." : "Active: " + string.Join("; ", parts) + ".";
    }

    private static string HairOpacityStatusText(Plugin p, Configuration c)
    {
        var b = p.bridge;
        if (b == null || b.ShadowStatus == 0) return "Add-on not detected.";
        if (!c.Enabled || !c.HairOpacity) return "Off.";
        if (p.AddonMinorNow < 140) return "Needs the ReShade add-on 1.40.";
        if (!p.atmos.TryReadHairSun(out var r)) return "Waiting for the add-on.";
        return HairOpacityStatusOf(r.Status);
    }

    internal static string HairOpacityStatusOf(uint st)
    {
        if ((st & 2u) == 0) return "Waiting for the add-on to take the settings.";
        if ((st & (1u << 16)) != 0) return "The add-on couldn't make its shaders or targets (see ReShade.log): hair's shadow stays the game's.";
        if ((st & (1u << 15)) != 0)
            return "Stopped: hair was kept out of the game's shadow map but nothing read Lightwarden's (three frames). Hair's shadow is the game's "
                + "again. Untick and tick to try again; needs Lightwarden's soft sun shadows.";
        var n = (st >> 17) & 0xFFu;
        var win = (st & (1u << 26)) != 0 ? " Some frames in the last 600 still had no hair shadow (a flicker; ReShade.log says why)."
            : (st & (1u << 25)) != 0 ? " Some frames in the last 600 were read with the last good frame's matrix (the flicker's fix)." : "";
        if ((st & (1u << 13)) != 0) return $"Active: hair's shadow made from {n} hair draw{(n == 1 ? "" : "s")} last frame.{win}";
        if ((st & (1u << 14)) != 0)
            return "Waiting for one of Lightwarden's soft sun shadow passes over the character shadow map (soft sun shadows on, Shadow Softening "
                + "at Weak or Strong, a character in the sun).";
        return n > 0 ? "Waiting: hair drawn, no sun shadow pass read it last frame." : "Ready: no hair in the character shadow map last frame.";
    }

    private static string HairEdgeStatusText(Plugin p, Configuration c)
    {
        var b = p.bridge;
        if (b == null || b.ShadowStatus == 0) return "";
        if (!c.Enabled || !c.HairEdgesMatch) return "Off.";
        if (!c.Gi && !c.Ao) return "Needs Lightwarden's GI or AO on.";
        var st = b.HairSemiStatus >> 8;
        if ((st & 2u) != 0) return "The shaders failed to compile: see ReShade.log and Lightwarden-Hair-errors.txt.";
        if ((st & 16u) == 0) return "Waiting: the game drew no semi-transparent block last frame.";
        if (b.HairEdgeSubst == 0) return "Waiting: no soft edges drawn last frame.";
        var what = ((st & 4u) != 0, (st & 8u) != 0) switch { (true, true) => "GI and AO", (true, false) => "GI", (false, true) => "AO", _ => "nothing" };
        return $"Active: the edges get the core's {what} ({b.HairEdgeSubst} draws).";
    }

    private static string HairDepthStatusText(Plugin p, Configuration c)
    {
        var b = p.bridge;
        if (b == null || b.ShadowStatus == 0) return "";
        if (!c.Enabled || !c.HairEdgesInDepth) return "Off.";
        return (b.HairDepthStatus & 0xFFu) switch
        {
            1 => "Active: ReShade's depth includes the soft edges of hair.",
            2 => "Waiting: no ReShade effect reads the depth buffer (or ReShade hasn't found it).",
            3 => "Not merging: the hair edges and ReShade's depth differ in size (an upscaler setting?). See ReShade.log.",
            4 => "Active; no soft edges on screen last frame.",
            5 => "Failed: see ReShade.log and Lightwarden-Hair-errors.txt (in " + LwData.ShownOrGame + ").",
            6 => "Not available: ReShade's effects run on another graphics API here (frame generation?).",
            _ => "Starting.",
        };
    }

    private static string HairSourceStatusText(Plugin p, Configuration c)
    {
        var b = p.bridge;
        if (b == null || b.ShadowStatus == 0) return "";
        if (!c.Enabled || !c.HairEdgesInDepth || !c.HairEdgesSource) return "Off.";
        var st = b.HairDepthStatus;
        if ((st & 0x200u) == 0) return "No effect reads them: put the ffxiv_crashpad.fx from this zip in your shaders folder (and reload).";
        if ((st & 0x100u) != 0) return "Active: Crashpad gives the edges the hair's motion and normals.";
        if ((st & 0x400u) == 0) return "Waiting: no soft edges last frame.";
        if ((st & 0xFFu) != 1u) return "Waiting for ReShade's depth to include the edges (see above).";
        return "Not used last frame: Crashpad is off, or it ran before the soft edges were drawn (a REST group before them).";
    }

    private static bool DrawLens(Plugin p, Configuration c)
    {
        var changed = false;
        if (Ui.Pg("flare"))
        {
            Ui.Heading("Lens flare");
            Help("A soft camera lens flare made from the game's HDR light, before its tonemap: blurred, tinted copies of anything far "
                + "brighter than the rest of the picture (the sun's glow, strong lamps at night), mirrored and scaled through the centre of "
                + "the screen, and a halo. Only light that really is that bright flares, not white walls or a bright sky, and it fades as the "
                + "sun goes behind something. The game's own flare (a row of flat coloured discs) can be hidden; its sun glow and bloom stay.");
            Ui.TextDisabled(FlareStatusText(p, c));
            changed |= Ui.Checkbox("Lightwarden lens flare##lens", ref c.LensFlare);
            if (ImGui.IsItemHovered()) Ui.Tip("Bright lights flare in the camera's lens: ghosts, streaks and a soft veil.\nCost: Low.");
            changed |= DrawFlarePhysChoice(p, c);
            changed |= Ui.Checkbox("Hide the game's lens flare##lens", ref c.LensHideGameFlare);
            if (ImGui.IsItemHovered()) Ui.Tip("The game's flare: flat coloured discs in a row from the sun. Works with Lightwarden's flare off too.");
            changed |= Ui.SliderFloat("The game's glare (bloom)##lens", ref c.GameGlare, 0f, 1f, "%.2f");
            if (ImGui.IsItemHovered())
                Ui.Tip("The game's own bloom round lamps, windows, crystals and spells. 1 as the game draws it, 0 none. No cost.");
            changed |= Ui.SliderFloat("Aetherytes' own glow (the blue column)##lens", ref c.AetheryteGlow, 0f, 1f, "%.2f");
            if (ImGui.IsItemHovered())
                Ui.Tip("The glow column the game draws at aetherytes and shards, which isn't dimmed at night or in fog. 1 as drawn, 0 "
                    + "none.\nCost: a fraction of a ms while one is in view.");
            if (c.AetheryteGlow < 0.9995f && p.AeOwnKnown())
            {
                changed |= Ui.Checkbox("Only the aetheryte's own glow##lens", ref c.AetheryteOwnOnly);
                if (ImGui.IsItemHovered())
                    Ui.Tip("On: only the aetheryte's own glow is dimmed. Off: the old way, everything the effect pass adds round it.");
            }
            if (c.AetheryteGlow < 0.9995f)
            {
                changed |= Ui.Checkbox("Only the small aetherytes (aethernet shards)##lens", ref c.AetheryteShardsOnly);
                if (ImGui.IsItemHovered())
                    Ui.Tip("On: the slider dims only the aethernet shards; large aetherytes keep their glow. No cost.");
            }
            if (c.AetheryteGlow < 0.9995f) Ui.TextDisabled(AetheryteGlowStatusText(p));
            if (c.GameGlare < 0.9995f && p.AddonMinorNow < GlareAddonMinor)
                Ui.TextDisabled($"Needs the ReShade add-on 1.47 (this one is 1.{p.AddonMinorNow % 100:00}): the glare is the game's.");
            {
                if (p.AddonMinorNow < ReflSteadyAddon) ImGui.BeginDisabled();
                changed |= Ui.Checkbox("Softer glows (lamps, flames, pets, mounts, spells)##fogglowshape", ref c.FogGlowShape);
                if (p.AddonMinorNow < ReflSteadyAddon) ImGui.EndDisabled();
                if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("The wide faint glow round lamps, flames, pets, mounts and "
                    + "spells ends softly and sooner; bright cores and sparkles stay.\nIt works on every glowing effect, so faint spell "
                    + "effects get fainter too. Works with Lightwarden's fog on or off.\nCost: each glowing effect is drawn once more: Low "
                    + "(an estimate), and about 100 MB of video memory at 3440x1440.");
                if (c.FogGlowShape)
                {
                    ImGui.Indent();
                    changed |= Ui.SliderFloat("Tighter##fogglowshape", ref c.FogGlowShapeTight, 0f, 2f, "%.2f");
                    if (ImGui.IsItemHovered()) Ui.Tip("How much of the faint outer glow goes. 0: none. Above 1 it reaches into the brighter glow near the core.");
                    changed |= Ui.SliderFloat("Brightness##fogglowshape", ref c.FogGlowShapeBright, 0f, 1f, "%.2f");
                    if (ImGui.IsItemHovered()) Ui.Tip("All glowing effects' light times this, cores too. 1: as they are.");
                    var gsCmp = p.fogGlowShapeCompare;
                    if (CompareBox("Compare (left half as before)##fogglowshape", ref gsCmp)) p.fogGlowShapeCompare = gsCmp;
                    ImGui.Unindent();
                }
            }
            {
                changed |= Ui.Checkbox("Cap the brightest streaks and sparks (like /water)##fxceil", ref c.FxCeil);
                if (ImGui.IsItemHovered()) Ui.Tip("Some effects, like the water from /water, are drawn far brighter than anything round them, "
                    + "and Lightwarden's bloom spreads them into a white blob. This caps those streaks and sparks at a set brightness over the "
                    + "scene's average. It needs Lightwarden's tonemap.\nCost: next to none.");
                if (c.FxCeil)
                {
                    ImGui.Indent();
                    changed |= Ui.SliderFloat("Ceiling (stops over the scene)##fxceil", ref c.FxCeilStops, 4f, 14f, "%.1f");
                    if (ImGui.IsItemHovered()) Ui.Tip("How far over the scene's average brightness they may go. Lower: dimmer streaks with less "
                        + "glow. Well under the ceiling nothing changes.");
                    Ui.TextDisabled("Cap: " + FxCeilText(p) + ".");
                    ImGui.Unindent();
                }
            }
            Ui.TextUnformatted("Add it:");
            Ui.SameLine();
            if (Ui.RadioButton("in the game's picture##lens", !c.LensInReshade)) { c.LensInReshade = false; changed = true; }
            if (ImGui.IsItemHovered()) Ui.Tip("Added to the game's picture before its tonemap, like real light, so bloom, grading and depth of field treat it "
                + "as part of the scene.");
            Ui.SameLine();
            if (Ui.RadioButton("in ReShade (Lightwarden_LensFlare.fx)##lens", c.LensInReshade)) { c.LensInReshade = true; changed = true; }
            if (ImGui.IsItemHovered()) Ui.Tip("The flare is added in ReShade by Lightwarden_LensFlare.fx, after depth of field and motion blur, so it isn't blurred. "
                + "Copy it to reshade-shaders\\Shaders and enable it.");
            ImGui.BeginDisabled(c.LensInReshade);
            changed |= Ui.Checkbox("Show the flare alone (test view)##lens", ref c.LensTest);
            ImGui.EndDisabled();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                Ui.Tip("The game's picture replaced by the flare alone, to see what it does. Not saved for ReShade: the effect has its own.");
            if (FlarePhysShown(p, c))
            {
                changed |= DrawFlarePhysPanel(p, c);
                DrawFxLensSections(p);
                return changed;
            }
            changed |= Ui.SliderFloat("Strength##lens", ref c.LensStrength, 0f, 3f, "%.2f");
            changed |= Ui.SliderFloat("Threshold##lens", ref c.LensThreshold, 1.5f, 16f, "%.1f x");
            if (ImGui.IsItemHovered()) Ui.Tip("How many times brighter than the picture's average light must be to flare. Lower: a bright sky, "
                + "clouds and sunlit walls flare too. Higher: only the sun's glow and strong lamps.");
            changed |= Ui.SliderFloat("Ghosts##lens", ref c.LensGhosts, 0f, 3f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("Soft, tinted copies of the bright light, scaled through the centre of the screen: most mirrored "
                + "across it, some on the same side, from small to large.");
            changed |= Ui.SliderFloat("Halo##lens", ref c.LensHalo, 0f, 3f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("A soft ring round the centre of the screen: an arc for light off to the side, a full ring for light in the middle.");
            changed |= Ui.SliderFloat("Softness##lens", ref c.LensSoftness, 0.25f, 3f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("How blurred the ghosts are. Every ghost is equally soft on screen, small or large.");
            changed |= Ui.SliderFloat("Colour##lens", ref c.LensColour, 0f, 2f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("The ghosts' tints: 0 white (the colour of the light itself), 1 pastel, 2 full colour.");
            changed |= Ui.SliderFloat("Colour fringing##lens", ref c.LensFringe, 0f, 2f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("How far red and blue part at the ghosts' and the halo's edges.");
            Ui.Spacing();
            Ui.Heading("Anamorphic");
            var aspect = ImGui.GetIO().DisplaySize.Y > 0f ? ImGui.GetIO().DisplaySize.X / ImGui.GetIO().DisplaySize.Y : 16f / 9f;
            changed |= Ui.SliderFloat("Oval##lens", ref c.LensOval, 0f, 1.5f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("Stretches the ghosts and the halo sideways, like an anamorphic lens: 0 round, 1 the shape of "
                + $"your screen ({Math.Max(aspect, 1f):0.00} times as wide as tall here), past 1 wider still.");
            changed |= Ui.SliderFloat("Streak##lens", ref c.LensStreak, 0f, 3f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("A long horizontal line through every bright light, the classic anamorphic flare. 0 off.");
            ImGui.BeginDisabled(!(c.LensStreak > 0f));
            changed |= Ui.SliderFloat("Streak length##lens", ref c.LensStreakLength, 0.25f, 4f, "%.2f");
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("How far the streak reaches: at 1 it fades to a third over a tenth of the screen's width.");
            changed |= Ui.SliderFloat("Streak colour##lens", ref c.LensStreakColour, 0f, 1f, "%.2f");
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("0 the colour of the light itself, 1 the anamorphic blue.");
            ImGui.EndDisabled();
            Ui.Spacing();
            Ui.Heading("Sun and other lights");
            changed |= Ui.Checkbox("Ghosts and halo from the sun only##lens", ref c.LensSunOnlyGhosts);
            if (ImGui.IsItemHovered()) Ui.Tip("Lamps, spell effects and mounts make no ghosts or halo: only their streak (and the game's own "
                + "glow). The sun keeps its full flare. At night or with the sun out of view there are no ghosts at all.");
            changed |= Ui.SliderFloat("Sun##lens", ref c.LensSun, 0f, 6f, "%.2f x");
            if (ImGui.IsItemHovered()) Ui.Tip("The sun's flare (its ghosts, halo and streak) times Strength. Raise it to keep a strong sun "
                + "flare with Strength turned down for everything else.");
            changed |= Ui.SliderFloat("Lamps and effects##lens", ref c.LensOther, 0f, 3f, "%.2f x");
            if (ImGui.IsItemHovered()) Ui.Tip("Every other light's flare times Strength: lamps, glowing windows, spell effects, mounts' particles, the moon.");
            changed |= Ui.SliderFloat("Favour the brightest##lens", ref c.LensFavour, 0f, 1f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("Cuts the flare of lights that only just pass the threshold much more than the brightest ones, "
                + "so ghosts come mostly from small intense lights (the sun, a bright spell flash) and not from every lamp. 0 off.");
            changed |= Ui.SliderFloat("Crowded-scene limit##lens", ref c.LensCrowd, 0f, 1f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("When lots of the screen flares at once (a mount covered in particles, a big spell, a street "
                + "of lamps), the flare is turned down smoothly so it doesn't max out. One light or the sun alone isn't affected. 0 off.");
            if (Ui.SmallButton("Suggested##lenssun"))
            {
                c.LensSun = 3f; c.LensOther = 0.6f; c.LensFavour = 0.6f; c.LensCrowd = 0.6f; c.LensSunOnlyGhosts = true;
                changed = true;
            }
            if (ImGui.IsItemHovered()) Ui.Tip("Ghosts and halo from the sun only, sun 3x, lamps and effects 0.6x, favour the brightest 0.6, "
                + "crowded-scene limit 0.6 (with Strength about 0.5).");
            Ui.SameLine();
            if (Ui.SmallButton("Reset##lens"))
            {
                c.LensStrength = Defaults.LensStrength; c.LensThreshold = Defaults.LensThreshold; c.LensGhosts = Defaults.LensGhosts; c.LensHalo = Defaults.LensHalo; c.LensSoftness = Defaults.LensSoftness; c.LensColour = Defaults.LensColour;
                c.LensFringe = Defaults.LensFringe;
                c.LensOval = Defaults.LensOval; c.LensStreak = Defaults.LensStreak; c.LensStreakLength = Defaults.LensStreakLength; c.LensStreakColour = Defaults.LensStreakColour;
                c.LensSun = Defaults.LensSun; c.LensOther = Defaults.LensOther; c.LensFavour = Defaults.LensFavour; c.LensCrowd = Defaults.LensCrowd; c.LensSunOnlyGhosts = Defaults.LensSunOnlyGhosts;
                changed = true;
            }
        }
        DrawFxLensSections(p);
        return changed;
    }

    private static bool DrawFeetInCutscenes(Plugin p, Configuration c)
    {
        var changed = false;
        Ui.Spacing();
        Ui.Heading("Feet in cutscenes");
        Help("Puts the planted feet of a cutscene's own characters on the ground when they are a few centimetres off it: "
            + "sinking into or floating over a slope, steps or rough ground. Feet only: the body, framing, eye lines and hands "
            + "stay as animated. A foot that moves, is far from the ground (sitting, carried, jumping) or is on tiptoe is left "
            + "alone.\nCost: up to four short collision rays a character a frame, on the game's main thread.\nNot in GPose. "
            + "The ground is the game's collision (stairs are ramps to it).");
        string st;
        var f = p.feet;
        if (!(c.Enabled && c.FootIkCut)) st = "Off: the cutscenes' own feet.";
        else if (f.CutStatus != "Ready.") st = f.CutStatus;
        else st = $"On: {f.CutFollowed} character(s) in view followed; "
            + (f.CutFeet > 0 ? $"{f.CutFeet} feet on {f.CutChars} character(s) put on the ground last frame (the largest move {f.CutLargest * 100f:0.0} cm). "
                             : "no foot corrected last frame. ")
            + $"Feet: {f.CutPlanted} planted near the ground, {f.CutMoving} moving, {f.CutFar} too far off the ground or not flat, "
            + $"{f.CutNoGround} with no ground found yet. {f.CutRays} rays" + (c.FootIkCutResetAtCuts ? $"; {f.CutResets} camera cuts reset them." : ".")
            + (f.CutKeptOf > 0 ? (f.CutKeptOk == f.CutKeptOf ? " The legs reach the picture." : $" Only {f.CutKeptOk} of {f.CutKeptOf} reached the picture (something re-posed them).") : "");
        ImGui.PushTextWrapPos(0f);
        Ui.TextDisabled(st);
        ImGui.PopTextWrapPos();
        changed |= Ui.Checkbox("Foot IK in cutscenes##feetcut", ref c.FootIkCut);
        if (ImGui.IsItemHovered()) Ui.Tip("Off by default. Off: in cutscenes the feet are exactly as the game animates them.");
        var mx = c.FootIkCutMax * 100f;
        if (Ui.SliderFloat("Largest correction##feetcut", ref mx, CutFeetRules.MinMax * 100f, CutFeetRules.MaxMax * 100f, "%.0f cm"))
        { c.FootIkCutMax = CutFeetRules.ClampMax(mx / 100f); changed = true; }
        if (ImGui.IsItemHovered()) Ui.Tip("A planted foot at most this far above or below the ground is put on it; one farther off is "
            + "left as animated (6 cm to start). Larger catches deeper sinking, but also feet the animators lifted on purpose.");
        changed |= Ui.SliderInt("Characters##feetcut", ref c.FootIkCutChars, 1, CutFeetRules.MaxChars);
        if (ImGui.IsItemHovered()) Ui.Tip("How many of the characters in view are followed, the nearest to the camera first (6 to start).");
        changed |= Ui.Checkbox("Start afresh at every camera cut##feetcut", ref c.FootIkCutResetAtCuts);
        if (ImGui.IsItemHovered()) Ui.Tip("On: feet's corrections are forgotten at every camera cut and ease back in. Off: they're kept, so feet don't pop.");
        if (Ui.SmallButton("Reset feet in cutscenes"))
        { c.FootIkCutMax = Defaults.FootIkCutMax; c.FootIkCutChars = Defaults.FootIkCutChars; c.FootIkCutResetAtCuts = Defaults.FootIkCutResetAtCuts; changed = true; }
        return changed;
    }

    private static bool PageBegin(string label, string page, ImGuiTabItemFlags flags = ImGuiTabItemFlags.None)
    {
        if (!ImGui.BeginTabItem(label, flags)) return false;
        Ui.Page = page; Ui.ExpHidden = 0; Ui.ExpSeen = 0;
        return true;
    }
    private static bool PageEnd(Configuration c)
    {
        Ui.Page = "";
        var ch = Ui.ExpFoot(ref c.ShowExperimental);
        ImGui.EndTabItem();
        return ch;
    }

    private static void Help(string text)
    {
        Ui.TextDisabled("(?) About this");
        if (!ImGui.IsItemHovered()) return;
        ImGui.BeginTooltip();
        ImGui.PushTextWrapPos(ImGui.GetFontSize() * 32f);
        Ui.TextUnformatted(text);
        ImGui.PopTextWrapPos();
        ImGui.EndTooltip();
    }

    private static string FlareStatusText(Plugin p, Configuration c)
    {
        var b = p.bridge;
        if (b == null || b.ShadowStatus == 0) return "Add-on not detected.";
        var st = b.FlareStatus;
        var hidden = (st & 4u) != 0 ? " The game's flare is hidden." : "";
        if (!c.Enabled || !c.LensFlare) return "Off." + hidden;
        if (!(c.LensStrength > 0f)) return "Off: Strength is 0." + hidden;
        if ((st & 1u) != 0) return (c.LensTest ? "Active: showing the flare alone (test view)." : "Active, in the game's picture.") + hidden;
        if ((st & 2u) != 0)
            return ((st & (1u << 16)) != 0 ? "Active, handed to ReShade (Lightwarden_LensFlare.fx adds it; enable it there if you don't see it)."
                : "Handed to ReShade, but no effect reads it: copy reshade\\Lightwarden_LensFlare.fx from the Lightwarden zip to reshade-shaders\\Shaders and enable it.") + hidden;
        if ((st & 0x200u) != 0) return "The shaders failed to compile: see ReShade.log and Lightwarden-Flare-errors.txt.";
        if ((st & 0x400u) != 0) return "The add-on couldn't make its textures or GPU states (see ReShade.log).";
        return ((st >> 4) & 0xFu) switch
        {
            5 => "Waiting: the game drew no glare pass last frame (its glare off, or a loading screen?).",
            1 => "Not running: the glare pass draws into something the add-on doesn't take for the HDR picture. ReShade.log says what.",
            3 => "Failed: see ReShade.log.",
            4 => "Not running: the glare pass's settings come with an offset (see ReShade.log).",
            6 => "Not drawn: something else in Lightwarden skipped the game's glare pass. See ReShade.log.",
            7 => "Waiting for ReShade to take the flare's texture (it does at its next effects).",
            8 => "Not handed over: ReShade draws its effects in another graphics API's window here (frame generation?), which "
                + "can't take the flare's texture. Use \"in the game's picture\".",
            _ => "Starting.",
        } + hidden;
    }

    internal bool transLampsCompare;
    internal bool transLightsCompare;
    internal const uint TransLightsAddonMinor = 230;

    /// <summary>The lamps' light through skin, last frame, in words.</summary>
    private static string TransLampsStatusText(Plugin p, Configuration c)
    {
        var needs = new List<string>();
        if (!c.GiLamps) needs.Add("the GI's \"Lamps light the room from their glow\"");
        else if (!c.GiLampsChara || !c.GiLampsCharaMaps) needs.Add("its \"Characters cast shadows in it\" with shadow maps for the nearest lamps (GI pages)");
        if (needs.Count > 0) return "Needs " + string.Join(" and ", needs) + ".";
        var b = p.bridge;
        if (b == null) return "The add-on isn't connected.";
        var st = b.TransLampStatus;
        if ((st & 128u) == 0) return "The add-on doesn't do it yet (it needs add-on 1.79).";
        if ((st & 2u) != 0) return $"Added last frame, from {(st >> 8) & 15u} lamp(s) with a character map.";
        if ((st & 4u) != 0) return "Nothing last frame: no lamp near the characters has a shadow map of them now.";
        if ((st & 8u) != 0) return "Nothing last frame: the lamps' own light isn't running (no lamps here, or still baking).";
        if ((st & 16u) != 0) return "Nothing last frame: the pass wasn't drawn (see the line above).";
        return "Not asked for yet.";
    }

    /// <summary>The game's lamps' light through thin skin, last frame, in words (the add-on's trans_lamp_status, bits 12-28).</summary>
    private static string TransLightsStatusText(Plugin p, Configuration c)
    {
        var b = p.bridge;
        if (b == null || b.ShadowStatus == 0) return "Add-on not detected.";
        if (!c.Enabled || !c.SkinTransmissionLights) return "Off.";
        if (p.AddonMinorNow < TransLightsAddonMinor) return "Waiting for add-on 1.130.";
        var st = b.TransLampStatus;
        if ((st & (1u << 28)) != 0) return "Its shader couldn't be made: see ReShade.log.";
        uint used = (st >> 12) & 15u, over = (st >> 16) & 15u, noMap = (st >> 20) & 15u, gi = (st >> 24) & 15u;
        bool unread = (st & (1u << 29)) != 0, asked = (st & 32u) != 0;
        if (!asked) return "The add-on hasn't taken the option yet (add-on 1.130.1 and plugin 1.132.1 are both needed).";
        if (used + over + noMap + gi == 0)
            return unread ? "No light last frame: the lights in view have a shader Lightwarden doesn't read yet (a hard-edged spot is one)."
                          : "No light last frame: none in view, or \"Soft lamp shadows\" (Light & Shadow tab) isn't drawing them.";
        var sb = new System.Text.StringBuilder($"Last frame: {used} light(s) used");
        if (over > 0) sb.Append($", {over} left out (past \"Lights at most\")");
        if (noMap > 0) sb.Append($", {noMap} left out (no shadow map of the characters: its shadow is off, or nobody is in it)");
        if (gi > 0) sb.Append($", {gi} left to \"Lamps shine through thin skin too\"");
        if (unread) sb.Append(", some left out (a shader Lightwarden doesn't read yet)");
        return sb.Append('.').ToString();
    }

    private static string TransmissionStatusText(Plugin p, Configuration c)
    {
        var b = p.bridge;
        if (b == null || b.ShadowStatus == 0) return "Add-on not detected.";
        if (!c.Enabled || !c.SkinTransmission) return "Off.";
        var st = b.TransStatus;
        if ((st & 0x200u) != 0) return "The shader failed to compile: see ReShade.log and Lightwarden-Transmission-errors.txt.";
        if ((st & 0x400u) != 0) return "The add-on couldn't make its textures (see ReShade.log).";
        if (b.TransDrawn > 0)
            return $"Active: the character shadow map ({b.TransRegion} texels in the game's) copied at 4096 ({b.TransCopied} draws).";
        return (st & 0xFFu) switch
        {
            1 => b.TransRegion > 0 || b.TransCopied > 0
                ? "Waiting: the character map was copied but the sun's mask pass wasn't seen."
                : "Waiting for the game's character shadow map: it needs Lightwarden's soft shadows and the game's Shadow Softening at Weak or Strong.",
            2 => "Not running: the game's sun pass binds its constants in a way Lightwarden doesn't handle. See ReShade.log.",
            3 => "Not running: the game's sun pass writes the stencil.",
            4 => "Not running: the sun pass draws somewhere unexpected.",
            5 => "The shader or its textures couldn't be made (see ReShade.log).",
            6 => "Waiting: no sun light pass last frame.",
            _ => "Ready.",
        };
    }

    private static bool DrawReflections(Plugin p, Configuration c)
    {
        var changed = false;
        Help("Replaces the game's cubemap reflections on opaque surfaces (metal, polished stone, wood, armour) with "
            + "screen-space reflections, falling back to the game's own reflection probe where the screen has nothing to reflect. "
            + "Uses each surface's real roughness and metalness from the game. Glass keeps the game's reflections. "
            + "While these are on, the game's own Real-Time Reflections on opaque surfaces are skipped (they would double up).");
        Ui.TextDisabled("Rays follow each surface's roughness and are denoised; reflections move with what they reflect when the camera moves.");
        var b = p.bridge;
        string status;
        if (b == null) status = "Shared memory not available.";
        else if (b.ShadowStatus == 0) status = "Add-on not detected.";
        else if (!(c.Refl && c.Enabled)) status = "Off: the game's reflections.";
        else if (b.ReflRuns > 0) status = $"Active ({b.ReflDraws} material draws use it).";
        else status = "Waiting: keep the game's Screen Space Ambient Occlusion on GTAO. If it already is, see ReShade.log (and Lightwarden-Reflections-errors.txt if it exists).";
        Ui.TextDisabled(status);
        changed |= Ui.Checkbox("Lightwarden reflections", ref c.Refl);
        if (ImGui.IsItemHovered()) Ui.Tip("Floors, walls, metal and characters' gear reflect the scene around them.\nCost: Heavy; more with many characters on screen.");
        changed |= Ui.SliderFloat("Intensity##refl", ref c.ReflIntensity, 0f, 3f, "%.2f");
        changed |= Ui.SliderFloat("Max roughness for screen-space##refl", ref c.ReflMaxRough, 0f, 1f, "%.2f");
        if (ImGui.IsItemHovered()) Ui.Tip("Rougher surfaces only use the blurred probe (cheaper, no grain).");
        var byRays = RaysRest(p, RaysPart.Refl, true, " Leave \"Lightwarden reflections\" on: what the rays find goes in through it.");
        if (ShowRefinements)
        {
            changed |= Ui.Checkbox("Rough reflections keep their brightness##refl", ref c.ReflBright);
            if (ImGui.IsItemHovered()) Ui.Tip("Rough reflections keep more of their brightness instead of coming out too dark; smooth surfaces are unchanged.\nCost: "
                + "none.");
        }
        if (ShowRefinements)
        {
            changed |= Ui.Checkbox("History kept inside edges##refl", ref c.ReflHistEdges);
            if (ImGui.IsItemHovered()) Ui.Tip("On rough surfaces, reflections along outlines stop picking up what's behind or in front.\nCost: about 6 more "
                + "reads a pixel in one pass.");
            if (c.ReflHistEdges && c.Refl && c.Enabled && p.AddonMinorNow < 262) Ui.TextDisabled("This needs the ReShade add-on 1.162 (it's older: nothing changes).");
        }
        if (ShowRefinements)
        {
            if (c.ReflHistEdges)
            {
                ImGui.Indent();
                changed |= Ui.Checkbox("... on mirror-like surfaces too##reflhistmore", ref c.ReflHistMore);
                if (ImGui.IsItemHovered()) Ui.Tip("The same outline check on smooth surfaces, where reflections are sharpest; rough blur also stops mixing in "
                    + "neighbouring surfaces.\nCost: Almost free.");
                if (c.ReflHistMore)
                {
                    var hmCmp = p.reflHistMoreCompare;
                    if (CompareBox("Compare (left half as before)##reflhistmore", ref hmCmp)) p.reflHistMoreCompare = hmCmp;
                    if (p.AddonMinorNow < LookStackAddonMinor) Ui.TextDisabled($"(needs the ReShade add-on 1.186; this one is {AddonVer(p.AddonMinorNow)})");
                }
                ImGui.Unindent();
            }
        }
        {
            if (p.AddonMinorNow < ReflSteadyAddon) ImGui.BeginDisabled();
            changed |= Ui.Checkbox("Steadier rough reflections##reflsteady", ref c.ReflSteady);
            if (p.AddonMinorNow < ReflSteadyAddon) ImGui.EndDisabled();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Fewer bright specks on rough floors and walls near lamps, most of all "
                + "at a small render size.\nA small lamp's reflection on a rough surface gets softer and a little dimmer. Smooth surfaces are untouched.\n"
                + "Cost: next to none.");
            if (c.ReflSteady)
            {
                ImGui.Indent();
                changed |= Ui.SliderFloat("Strength##reflsteady", ref c.ReflSteadyStrength, 0f, 2f, "x %.2f");
                if (ImGui.IsItemHovered()) Ui.Tip("1 is as tuned. Lower keeps more of small lamps' reflections and more specks. Above 1 only softens further.");
                var rsCmp = p.reflSteadyCompare;
                if (CompareBox("Compare (left half as before)##reflsteady", ref rsCmp)) p.reflSteadyCompare = rsCmp;
                ImGui.Unindent();
            }
        }
        if (ShowRefinements)
        {
            if (p.AddonMinorNow < ReflRecentAddon) ImGui.BeginDisabled();
            changed |= Ui.Checkbox("Hold the reflections to their recent light##reflrecent", ref c.ReflRecent);
            if (p.AddonMinorNow < ReflRecentAddon) ImGui.EndDisabled();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Rough reflections catch up sooner when what they reflect changes: "
                + "their long history is held to the last few frames' light instead of to this frame's noisy neighbours. Mirrors hardly change.\n"
                + "Cost: Low, and about 80 MB of video memory (an estimate).");
            if (c.ReflRecent)
            {
                ImGui.Indent();
                changed |= Ui.SliderFloat("Strength##reflrecent", ref c.ReflRecentStrength, 0.25f, 2f, "x %.2f");
                if (ImGui.IsItemHovered()) Ui.Tip("How tightly it holds. 1 is as tuned. Higher: quicker, but more flicker.");
                var rrCmp = p.reflRecentCompare;
                if (CompareBox("Compare (left half as before)##reflrecent", ref rrCmp)) p.reflRecentCompare = rrCmp;
                ImGui.Unindent();
            }
        }
        if (Ui.Exp(c.ReflReuse))
        {
            changed |= Ui.Checkbox("Rough surfaces: half-resolution rays, re-used between pixels (experimental)##refl", ref c.ReflReuse);
            if (ImGui.IsItemHovered()) Ui.Tip("Rough surfaces trace one ray per 2x2 pixels and share them: a quarter of the rays, slightly more grain.");
        }
        RaysEnd(byRays);
        changed |= Ui.Checkbox("Characters' gear reflects the screen##refl", ref c.ReflGear);
        if (ImGui.IsItemHovered()) Ui.Tip("Armour, weapons and jewellery reflect what's on screen, as strongly as their material says. Skin and hair are "
            + "untouched.\nCost: Medium, much of it CPU time; \"In the game's own draw\" cuts most of that.");
        if (c.ReflGear && c.Refl && c.Enabled) Ui.TextDisabled(GearReflStatusText(p.atmos));
        if (c.ReflGear)
        {
            ImGui.Indent();
            if (p.AddonMinorNow < GearOneDrawAddonMinor) ImGui.BeginDisabled();
            changed |= Ui.Checkbox("In the game's own draw (faster)##refl", ref c.ReflGearOneDraw);
            if (p.AddonMinorNow < GearOneDrawAddonMinor) ImGui.EndDisabled();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Gear gets its reflection in the game's own draw instead of being drawn twice more. Same picture, much cheaper.");
            if (c.ReflGearOneDraw)
            {
                ImGui.Indent();
                if (p.AddonMinorNow < OlderOneDrawAddon) ImGui.BeginDisabled();
                changed |= Ui.Checkbox("Older gear too##refl", ref c.ReflOlderOneDraw);
                if (p.AddonMinorNow < OlderOneDrawAddon) ImGui.EndDisabled();
                if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Older gear's bare metal and its lamp and camera "
                    + "highlights come out of the gear's own draw instead of up to three more. Turn it off if those highlights change or "
                    + "flicker.\nCost: none; it saves time in crowds with lots of older gear (about 1-2 fps in a packed city).");
                ImGui.Unindent();
            }
            ImGui.Unindent();
        }
        changed |= Ui.SliderFloat("Gear polish##refl", ref c.GearPolish, 0f, 1f, "%.2f");
        if (ImGui.IsItemHovered()) Ui.Tip("Metal gear gets glossier: smaller, sharper highlights and sharper reflections. Cloth, leather and skin are untouched. "
            + "0 off.");
        ImGui.BeginDisabled(!c.ReflGear);
        changed |= Ui.SliderFloat("Gear shine##refl", ref c.GearShine, 1f, 4f, "%.2f");
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Gear's reflections brighter than the game's shaders make them, never past a full mirror. 1 as the game's. Needs "
            + "\"Characters' gear reflects the screen\".");
        ImGui.BeginDisabled(!c.ReflGear);
        changed |= Ui.Checkbox("Older gear's metal like newer gear's##refl", ref c.OlderMetalLikeNewer);
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Older gear's metal reflects like newer gear's, in the metal's own colour. Needs \"Characters' gear reflects the "
            + "screen\".");
        if (c.OlderMetalLikeNewer && c.ReflGear && c.Refl && c.Enabled) Ui.TextDisabled(OlderMetalStatusText(p.atmos));
        ImGui.Indent();
        ImGui.BeginDisabled(!c.ReflGear || !c.OlderMetalLikeNewer);
        changed |= Ui.Checkbox("Sun highlight like newer gear's##refl", ref c.OlderMetalSun);
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Older gear's metal gets small bright sun highlights like newer gear, instead of a broad dim sheen. Needs \"Older "
            + "gear's metal like newer gear's\".");
        ImGui.BeginDisabled(!c.ReflGear || !c.OlderMetalLikeNewer);
        changed |= Ui.Checkbox("Bare metal (no painted-on colour)##refl", ref c.OlderMetalBare);
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Takes the painted-on colour off older gear's metal, so it shows only its reflection. 1 takes it all off.\nCost: each "
            + "older gear draw is drawn once more.");
        if (c.OlderMetalBare)
        {
            ImGui.BeginDisabled(!c.ReflGear || !c.OlderMetalLikeNewer);
            ImGui.SetNextItemWidth(180);
            changed |= Ui.SliderFloat("How much##olderbare", ref c.OlderMetalBareAmount, 0f, 1f, "%.2f");
            ImGui.EndDisabled();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("How much of older metal's painted-on colour comes off: "
                + "1 all of it (as newer gear's metal), 0.5 half.");
        }
        ImGui.BeginDisabled(!c.ReflGear || !c.OlderMetalLikeNewer);
        changed |= Ui.Checkbox("Sharp reflections like newer gear's##refl", ref c.OlderMetalSharp);
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Older gear's metal reflects as sharply as newer gear's, instead of an even blur. Needs \"Older gear's metal like newer "
            + "gear's\".");
        ImGui.BeginDisabled(!c.ReflGear || !c.OlderMetalLikeNewer);
        changed |= Ui.Checkbox("Lamp highlights like newer gear's##refl", ref c.OlderMetalLamps);
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Older gear's metal gets small bright lamp highlights like newer gear.\nCost: Low, and 140-220 MB of video "
            + "memory.");
        ImGui.BeginDisabled(!c.ReflGear || !c.OlderMetalLikeNewer);
        changed |= Ui.Checkbox("Camera light highlight like newer gear's##refl", ref c.OlderMetalCamera);
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Older gear's metal gets the camera light's small bright spot like newer gear.\nCost: each older gear draw twice more; "
            + "about 60 MB.");
        if ((c.OlderMetalSun || c.OlderMetalBare || c.OlderMetalSharp || c.OlderMetalLamps || c.OlderMetalCamera) && c.OlderMetalLikeNewer && c.ReflGear && c.Refl && c.Enabled)
            Ui.TextDisabled(OlderMetalLitStatusText(p.atmos, c));
        ImGui.Unindent();
        ImGui.BeginDisabled(!c.ReflGear);
        changed |= Ui.Checkbox("Show gear's metal (test)##refl", ref c.GearMetalView);
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Test view: magenta for older gear's metal, cyan for newer gear's. Turn it off for play.");
        if (c.GearMetalView && c.ReflGear && c.Refl && c.Enabled) Ui.TextDisabled(GearMetalViewStatusText(p.atmos));
        changed |= Ui.SliderFloat("Hair polish##refl", ref c.HairPolish, 0f, 1f, "%.2f");
        if (ImGui.IsItemHovered()) Ui.Tip("Hair's highlights get narrower and brighter (ears, tails and fur too). 0 off. \"Less shimmer\" calms any sparkle.");
        if (c.Enabled && (c.GearPolish > 0f || c.HairPolish > 0f || (c.ReflGear && c.Refl && c.GearShine > 1f))) Ui.TextDisabled(GearPolishStatusText(p.atmos, c));
        changed |= Ui.Checkbox("Reflect as the game's materials do##refl", ref c.ReflFixes);
        if (ImGui.IsItemHovered()) Ui.Tip("Scenery reflects only as much as its material says (no shine on leaves or dirt), walls darken only the probe part, and "
            + "back-face hits are ignored.");
        if (c.ReflFixes)
        {
            Ui.SameLine();
            changed |= CompareBox("Compare (left half: without)##reflfix", ref c.ReflFixesCompare);
        }
        if (c.ReflFixes && c.Refl && c.Enabled && p.AddonMinorNow < 109) Ui.TextDisabled("This needs the ReShade add-on 1.9 (it's older: nothing changes).");
        if (c.ReflFixes)
        {
            ImGui.Indent();
            changed |= Ui.Checkbox("Where the screen has nothing: the game's probe##reflprobe", ref c.ReflProbe);
            if (ImGui.IsItemHovered()) Ui.Tip("Where the screen has nothing to reflect, the game's probe reflection is used, so shiny scenery reflects the sky.");
            if (c.ReflProbe && c.Refl && c.Enabled && p.AddonMinorNow < 110) Ui.TextDisabled("This needs the ReShade add-on 1.10 (it's older: nothing changes).");
            ImGui.Unindent();
        }
        byRays = RaysRest(p, RaysPart.ReflSearch, true);
        changed |= Ui.SliderFloat("Thickness (m)##refl", ref c.ReflThickness, 0.05f, 2f, "%.2f");
        if (ImGui.IsItemHovered()) Ui.Tip("How thick objects are assumed to be when a reflection ray passes behind them.");
        var q = Math.Clamp(c.ReflQuality, 0, ReflQualities.Length - 1);
        ImGui.SetNextItemWidth(220);
        if (Ui.BeginCombo("Quality##refl", ReflQualities[q]))
        {
            for (var i = 0; i < ReflQualities.Length; i++)
                if (ImGui.Selectable(ReflQualities[i], i == q)) { c.ReflQuality = i; changed = true; }
            ImGui.EndCombo();
        }
        RaysEnd(byRays);
        if (Ui.SmallButton("Reset reflections")) { c.ReflSteady = Defaults.ReflSteady; c.ReflSteadyStrength = Defaults.ReflSteadyStrength; p.reflSteadyCompare = false;
                c.ReflRecent = Defaults.ReflRecent; c.ReflRecentStrength = Defaults.ReflRecentStrength; p.reflRecentCompare = false;
                c.ReflIntensity = Defaults.ReflIntensity; c.ReflQuality = Defaults.ReflQuality; c.ReflDebug = Defaults.ReflDebug; c.ReflThickness = Defaults.ReflThickness; c.ReflMaxRough = Defaults.ReflMaxRough; c.ReflReuse = Defaults.ReflReuse; c.ReflBright = Defaults.ReflBright; c.ReflGear = Defaults.ReflGear; c.ReflFixes = Defaults.ReflFixes; c.ReflFixesCompare = Defaults.ReflFixesCompare; c.ReflProbe = Defaults.ReflProbe; c.GearPolish = Defaults.GearPolish; c.GearShine = Defaults.GearShine; c.HairPolish = Defaults.HairPolish; c.GearMetalView = Defaults.GearMetalView; c.OlderMetalLikeNewer = Defaults.OlderMetalLikeNewer; c.OlderMetalSun = Defaults.OlderMetalSun; c.OlderMetalBare = Defaults.OlderMetalBare; c.OlderMetalBareAmount = Defaults.OlderMetalBareAmount; c.OlderMetalSharp = Defaults.OlderMetalSharp; c.OlderMetalLamps = Defaults.OlderMetalLamps; c.OlderMetalCamera = Defaults.OlderMetalCamera; changed = true; }

        return changed;
    }

    private static bool DrawRainPage(Plugin p, Configuration c)
    {
        var changed = DrawRainFall(p, c);
        Ui.Separator();
        changed |= DrawSurfacesRest(p, c);
        Ui.Separator();
        ImGui.PushTextWrapPos(0f);
        Ui.TextDisabled("Also for rain: rings on lakes and the sea (Water & Surfaces, Mirror: \"Ripples on water\"); rain lit by "
            + "lamps and shade (Fog, Effects in fog: \"Rain and snow lit by the fog's light\", now " + (c.Fog && c.FogPrecip ? "on" : "off")
            + "); rain leaning with the wind (Wind & air).");
        ImGui.PopTextWrapPos();
        return changed;
    }
    private static bool DrawSnowPage(Plugin p, Configuration c)
    {
        var changed = DrawGameSnow(p, c);
        changed |= DrawSnowFall(p, c);
        Ui.Separator();
        changed |= DrawSurfacesRest(p, c);
        Ui.Separator();
        ImGui.PushTextWrapPos(0f);
        Ui.TextDisabled("Also for snow: sparkle on lying snow (Water & Surfaces, Materials); snow lit by lamps and shade (Fog, Effects in "
            + "fog: \"Rain and snow lit by the fog's light\", now " + (c.Fog && c.FogPrecip ? "on" : "off") + "); blowing snow, sand and "
            + "motes, and snow leaning with the wind (Wind & air).");
        ImGui.PopTextWrapPos();
        return changed;
    }

    private static bool DrawSurfacesRest(Plugin p, Configuration c)
    {
        var changed = false;
        var b = p.bridge;
        if (Ui.Pg("rain")) { changed |= DrawWet(p, c, b); }
        if (Ui.Pg("snow")) { changed |= DrawSnow(p, c); }
        if (Ui.Pg("materials")) { changed |= DrawTracks(p, c); }
        if (Ui.Pg("materials")) { changed |= DrawSparkle(p, c); }
        if (Ui.Pg("materials")) { changed |= DrawSpecAa(p, c); }
        if (Ui.Pg("materials")) { changed |= DrawPom(p, c); }
        return changed;
    }

    private static bool DrawWaterTab(Plugin p, Configuration c)
    {
        var changed = false;
        var b = p.bridge;
        if (Ui.Pg("waterrefl"))
        {
        Ui.Heading("Water reflections##wtab");
        Help("The game reflects the scene in water through a half-resolution, 8-bit, heavily blurred map. "
            + "This makes that map at full resolution, unblurred, from the full-resolution scene; the water's own waves still "
            + "distort it. Works on its own (Lightwarden reflections can be off). Uses Quality and Thickness from the Water & Surfaces tab's reflections. "
            + "If the status stays on Waiting with water on screen, turn on the game's Real-Time Reflections: without them "
            + "the water may not read a reflection map at all.");
        string ws;
        if (b == null || b.ShadowStatus == 0) ws = "Add-on not detected.";
        else if (!(c.ReflWater && c.Enabled)) ws = "Off: the game's water reflections.";
        else if (b.WaterRuns > 0)
        {
            var fog = b.WaterFog;
            ws = $"Active ({b.WaterDraws} water draws use it). " + ((fog & 1) != 0
                ? "Haze matched to the game's fog" + ((fog & 2) != 0 ? "." : " (its depth assumed).")
                : "The game's fog pass wasn't seen: haze from its reflection settings.");
            if (c.WaterSky && c.WaterSkyMemory && b.AddonMinor >= 62)
                ws += (fog & 32) != 0 ? " Remembered sky: its shader failed to compile (Lightwarden-Reflections-errors.txt)."
                    : (fog & 16) != 0 ? " The sky is remembered past the screen's edges."
                    : (fog & 4) != 0 ? " Remembering the sky (not used in the water this frame)."
                    : " Remembered sky: waiting.";
            if (c.WaterPpr && b.AddonMinor >= PprAddonMinor)
                ws += (fog & 256) != 0 ? " Pixel-projected reflections: unavailable (see Lightwarden-Reflections-ppr-errors.txt or ReShade.log)."
                    : (fog & 64) != 0 ? " Pixel-projected reflections: on."
                    : (fog & 128) != 0 ? " Pixel-projected reflections: compiling (a few seconds, the first time only)."
                    : " Pixel-projected reflections: waiting.";
        }
        else if ((b.PlanarStatus & (1u << 22)) != 0)
            ws = "Off on this AMD Radeon RX 9000: its driver crashes building Lightwarden's water pass, so water keeps the game's own reflections for now.";
        else ws = "Waiting: no water on screen, or the game's Real-Time Reflections are off.";
        Ui.TextDisabled(ws);
        changed |= Ui.Checkbox("Lightwarden water reflections", ref c.ReflWater);
        if (ImGui.IsItemHovered()) Ui.Tip("Water reflects the scene: what's on screen, plus a mirrored view of the scene on large calm water."
            + "\nCost: Varies: heavy with water in view, almost nothing without.");
        if (ShowRefinements)
        {
            if (p.AddonMinorNow >= SteadyAddonMinor)
            {
                changed |= Ui.Checkbox("Steady under piers and decks##water", ref c.WaterSteady);
                if (ImGui.IsItemHovered()) Ui.Tip("Under piers and awnings, water shows a steady underside instead of flickering between guesses. Costs next to nothing.");
            }
            else Ui.TextDisabled($"Steady under piers and decks: needs the ReShade add-on 1.48 (this one is 1.{p.AddonMinorNow % 100:00}).");
        }
        if (ShowRefinements)
        {
            changed |= Ui.Checkbox("The sky stays in the water round the sun and moon##water", ref c.WaterSunSky);
            if (ImGui.IsItemHovered()) Ui.Tip("Keeps the sky in the water round the sun and moon instead of leaving a dark patch.\nCost: none.");
        }
        var byRays = RaysRest(p, RaysPart.WaterFirst, true);
        if (p.AddonMinorNow < PprAddonMinor) ImGui.BeginDisabled();
        changed |= Ui.Checkbox("Pixel-projected reflections on level water##water", ref c.WaterPpr);
        if (p.AddonMinorNow < PprAddonMinor) ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            Ui.Tip("Flat water mirrors the screen exactly instead of searching along rays, for up to three water levels; sloped "
                + "water keeps the search.\nCost: Almost free to Low, with water in view.");
        if (c.WaterPpr)
        {
            ImGui.SetNextItemWidth(220);
            if (p.AddonMinorNow < PprAddonMinor) ImGui.BeginDisabled();
            changed |= Ui.SliderInt("Fill gaps up to (px)##waterppr", ref c.WaterPprFill, 0, 7);
            if (p.AddonMinorNow < PprAddonMinor) ImGui.EndDisabled();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                Ui.Tip("Where no pixel of the screen lands on a water pixel, the nearest one this many pixels away is used. 2 to start; "
                    + "higher fills more but can widen the edges of reflected things.\nCost: next to nothing.");
        }
        RaysEnd(byRays);
        if (ShowRefinements)
        {
            if (p.AddonMinorNow < PprAddonMinor) ImGui.BeginDisabled();
            changed |= Ui.Checkbox("Steady sloped water##water", ref c.WaterSteadySlopes);
            if (p.AddonMinorNow < PprAddonMinor) ImGui.EndDisabled();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                Ui.Tip("Blends level and sloped water on rivers with rapids, so the reflection doesn't flicker between them.\nCost: "
                    + "none.");
            if (c.WaterSteadySlopes)
            {
                ImGui.SetNextItemWidth(220);
                if (p.AddonMinorNow < PprAddonMinor) ImGui.BeginDisabled();
                if (Ui.SliderInt("Blend width (degrees)##waterslope", ref c.WaterSlopeBlend, 0, 21))
                {
                    c.WaterSlopeBlend = Math.Clamp((c.WaterSlopeBlend + 1) / 3 * 3, 0, 21);
                    changed = true;
                }
                if (p.AddonMinorNow < PprAddonMinor) ImGui.EndDisabled();
                if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                    Ui.Tip("How wide a range of slopes is blended, centred on the old switch at about 26 degrees. Wider is steadier; 0 is the old "
                        + "switch. Steps of 3.\nCost: none.");
            }
        }
        changed |= Ui.SliderFloat("Roughness##water", ref c.WaterRough, 0f, 0.3f, "%.3f");
        if (ImGui.IsItemHovered()) Ui.Tip("0 = perfect mirror. Higher blurs reflections more the farther the reflected thing is from the water "
            + "(sharp where it touches the surface, soft far away), like rippled water.");
        changed |= Ui.SliderFloat("Reflection haze##water", ref c.WaterHaze, 0f, 2f, "%.2f");
        if (ImGui.IsItemHovered()) Ui.Tip("Adds the fog of a reflection's own path, so distant reflections look as hazy as they should. 1 matches the game's fog.");
        changed |= Ui.SliderFloat("Effects up to (m)##water", ref c.WaterSharp, 5f, 200f, "%.0f m");
        if (ImGui.IsItemHovered()) Ui.Tip("Reflections of things nearer than this include particles, spells and flames from last frame.");
        changed |= Ui.SliderFloat("Ripple smoothing (px)##water", ref c.WaterRipple, 0f, 16f, "%.1f");
        if (ImGui.IsItemHovered()) Ui.Tip("Blurs the water's reflection sideways so wave shifts don't break it into slats. 0 off.");
        changed |= Ui.Checkbox("Reflect the sky seen on screen##water", ref c.WaterSky);
        if (ImGui.IsItemHovered()) Ui.Tip("Where a reflection finds nothing on screen, it shows the real sky from last frame instead of the game's blurry "
            + "cubemap.");
        if (c.WaterSky)
        {
            changed |= Ui.SliderFloat("Sky brightness##water", ref c.WaterSkyBrightness, 0.25f, 2f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("1 = the reflected sky as bright as the sky itself (the water's own reflectance still applies). "
                + "Lower it if reflected sky looks brighter than the water around it.");
            if (ShowRefinements)
            {
                changed |= Ui.Checkbox("Remember the sky##water", ref c.WaterSkyMemory);
                if (ImGui.IsItemHovered()) Ui.Tip("Remembers the sky the screen has shown, so reflections whose sky is off screen still get it. Restarts in a new zone.");
            }
        }
        changed |= Ui.Checkbox("Show where reflections come from##water", ref c.WaterSourceView);
        if (ImGui.IsItemHovered()) Ui.Tip("Test view: each water reflection coloured by its source (green screen, blue mirror, cyan sky, magenta remembered sky, "
            + "checkered green pixel-projected, dark none).");
        if (Ui.SmallButton("Reset water")) { c.WaterPpr = Defaults.WaterPpr; c.WaterPprFill = Defaults.WaterPprFill; c.WaterSteadySlopes = Defaults.WaterSteadySlopes; c.WaterSlopeBlend = Defaults.WaterSlopeBlend; c.WaterSourceView = Defaults.WaterSourceView; c.WaterRough = Defaults.WaterRough; c.WaterSharp = Defaults.WaterSharp; c.WaterRipple = Defaults.WaterRipple; c.WaterHaze = Defaults.WaterHaze; c.WaterSky = Defaults.WaterSky; c.WaterSkyBrightness = Defaults.WaterSkyBrightness; c.WaterSkyMemory = Defaults.WaterSkyMemory; changed = true; }
        }
        if ((Ui.Pg("water") || Ui.Pg("waves"))) { changed |= DrawWaterOwn(p, c, b); }
        if (Ui.Pg("mirror")) { changed |= DrawPlanar(p, c, b); }
        if (Ui.Pg("mirror")) { changed |= DrawRipples(p, c, b); }
        return changed;
    }

    private static bool DrawWaterOwn(Plugin p, Configuration c, SharedBridge? b)
    {
        var changed = false;
        var rest = p.OneWaterOn;
        if (rest) Ui.TextDisabled("The new water is on (New water page): what is grey here belongs to the older one, and rests.");
        if (rest) ImGui.BeginDisabled();
        Ui.Heading("The water's own shaders");
        Help("Lightwarden draws the water's surface with its own copies of the game's water shaders, each checked to give the "
            + "same picture. On its own it changes nothing you can see: it is what the upgrades below need. A water shader "
            + "Lightwarden doesn't know keeps the game's (the status names it).\nThe first time each kind of water is drawn, "
            + "the game pauses briefly while its copy is compiled (kept on disk after that).\nSeen from under the water, the "
            + "upgrades below don't apply.");
        Ui.TextDisabled(WaterOwnStatusText(p, c, b));
        changed |= Ui.Checkbox("Lightwarden's own water shaders##wown", ref c.WaterOwn);
        if (ImGui.IsItemHovered()) Ui.Tip("Lightwarden draws the water with its own shaders; the water options below build on them."
            + "\nCost: Low to Medium, only with water in view.");
        if (c.WaterOwn)
        {
            if (Ui.Pg("water"))
            {
                changed |= Ui.Checkbox("Ripples and rain rings in the full normal##wown", ref c.WaterOwnRipples);
                if (ImGui.IsItemHovered()) Ui.Tip("Ripples and rain rings tilt the whole water surface, so its brightness, the sky's reflection and the sun's glint "
                    + "follow them.");
                if (c.WaterOwnRipples)
                {
                    ImGui.SetNextItemWidth(220);
                    changed |= Ui.SliderFloat("Their strength##wown", ref c.WaterOwnRippleStrength, 0f, 2f, "%.2f");
                }
                changed |= Ui.Checkbox("Sun glint the size of the sun##wown", ref c.WaterOwnGlint);
                if (ImGui.IsItemHovered()) Ui.Tip("The sun's glint becomes its real reflection on the waves: a small disc on calm water, a glitter path on rough.");
                if (c.WaterOwnGlint)
                {
                    ImGui.SetNextItemWidth(220);
                    changed |= Ui.SliderFloat("Glint brightness##wown", ref c.WaterOwnGlintStrength, 0f, 4f, "%.2f");
                    ImGui.SetNextItemWidth(220);
                    changed |= Ui.SliderFloat("Sun size (degrees)##wown", ref c.WaterOwnSunDeg, 0.05f, 3f, "%.2f");
                    if (ImGui.IsItemHovered()) Ui.Tip("The sun's (or moon's) radius in the sky. The real one is about 0.27; larger gives a "
                        + "bigger, softer glint.");
                }
                changed |= Ui.Checkbox("Refraction to the real depth##wown", ref c.WaterOwnRefract);
                if (ImGui.IsItemHovered()) Ui.Tip("What you see through the water bends to the floor it really meets, so the floor seems shallower and wavers with the "
                    + "waves.");
                if (c.WaterOwnRefract)
                {
                    ImGui.SetNextItemWidth(220);
                    changed |= Ui.SliderFloat("Searched up to (m)##wown", ref c.WaterOwnDepthMax, 1f, 200f, "%.0f m");
                }
                changed |= Ui.Checkbox("Absorption along the path##wown", ref c.WaterOwnAbsorb);
                if (ImGui.IsItemHovered()) Ui.Tip("The floor under water fades colour by colour along the light's real path, red first, as real water does.");
                if (c.WaterOwnAbsorb)
                {
                    ImGui.SetNextItemWidth(220);
                    changed |= Ui.SliderFloat("Clarity##wown", ref c.WaterOwnClarity, 0.25f, 4f, "%.2f");
                    if (ImGui.IsItemHovered()) Ui.Tip("1: matched to the zone's own water. Higher: clearer water, the floor shown further.");
                }
                changed |= Ui.Checkbox("Caustics from the real waves##wown", ref c.WaterOwnCaustics);
                if (ImGui.IsItemHovered()) Ui.Tip("The light pattern on the floor under water comes from the real waves, moving and blurring with depth.\nCost: Mediu"
                    + "m where water fills the screen, almost nothing without.");
                if (c.WaterOwnCaustics)
                {
                    ImGui.SetNextItemWidth(220);
                    changed |= Ui.SliderFloat("Caustics strength##wown", ref c.WaterOwnCausticsStrength, 0f, 4f, "%.2f");
                    if (ImGui.IsItemHovered()) Ui.Tip("How bright the lines are against the game's own strength for the zone. 1 to start.");
                    ImGui.SetNextItemWidth(220);
                    changed |= Ui.SliderFloat("Caustics depth scale##wown", ref c.WaterOwnCausticsDepth, 0.25f, 4f, "%.2f");
                    if (ImGui.IsItemHovered()) Ui.Tip("The waves focus the light more the deeper the floor lies. Above 1 the pattern is "
                        + "drawn as if the floor were that many times deeper: tighter, busier lines in the shallows. Below 1: broader and calmer. "
                        + "1 is the real depth.");
                }
                if (rest) ImGui.EndDisabled();
                changed |= Ui.Checkbox("Caustics from the real waves under water##wown", ref c.WaterOwnDiveCaustics);
                if (ImGui.IsItemHovered()) Ui.Tip("Under water, the caustics come from the real waves, following the sun.\nCost: Almost free, only under water.");
                if (c.WaterOwnDiveCaustics)
                {
                    ImGui.SetNextItemWidth(220);
                    changed |= Ui.SliderFloat("Under water strength##wown", ref c.WaterOwnDiveStrength, 0f, 4f, "%.2f");
                    if (ImGui.IsItemHovered()) Ui.Tip("x the pattern's brightness. 1: as bright on average as the game's own pattern.");
                    if (!c.WaterOwnCaustics)
                    {
                        ImGui.SetNextItemWidth(220);
                        changed |= Ui.SliderFloat("Caustics depth scale##wowndive", ref c.WaterOwnCausticsDepth, 0.25f, 4f, "%.2f");
                        if (ImGui.IsItemHovered()) Ui.Tip("Above 1 the pattern focuses as in deeper water: tighter, busier lines. Below 1: broader and calmer.");
                    }
                }
                if (rest) ImGui.BeginDisabled();
            }
            if (Ui.Pg("water")) changed |= DrawWaterCine(p, c, rest);
            if (Ui.Pg("waves")) changed |= DrawWaterWaves(p, c);
            if (c.WaterOwnRipples || c.WaterOwnGlint || c.WaterOwnRefract || c.WaterOwnAbsorb || c.WaterOwnCaustics
                || c.WaterCineSparkle || c.WaterCineDetail || c.WaterCineColour || c.WaterCineCrisp
                || c.WaterWaves || c.WaterFineWaves || c.WaterGameWaves < 1f || c.WaterGameWavesWind)
            {
                changed |= CompareBox("Compare (left half: the game's way)##wown", ref c.WaterOwnCompare);
                if (ImGui.IsItemHovered()) Ui.Tip("The upgrades on the right half of the screen only.");
            }
        }
        if (rest) ImGui.EndDisabled();
        if (Ui.SmallButton("Reset the water's own shaders")) { ResetWaterWaves(c); c.WaterOwnCaustics = Defaults.WaterOwnCaustics; c.WaterOwnCausticsStrength = Defaults.WaterOwnCausticsStrength; c.WaterOwnCausticsDepth = Defaults.WaterOwnCausticsDepth; c.WaterOwnDiveCaustics = Defaults.WaterOwnDiveCaustics; c.WaterOwnDiveStrength = Defaults.WaterOwnDiveStrength; ResetWaterCine(c); c.WaterOwn = Defaults.WaterOwn; c.WaterOwnRipples = Defaults.WaterOwnRipples; c.WaterOwnRippleStrength = Defaults.WaterOwnRippleStrength; c.WaterOwnGlint = Defaults.WaterOwnGlint; c.WaterOwnGlintStrength = Defaults.WaterOwnGlintStrength; c.WaterOwnSunDeg = Defaults.WaterOwnSunDeg; c.WaterOwnRefract = Defaults.WaterOwnRefract; c.WaterOwnDepthMax = Defaults.WaterOwnDepthMax; c.WaterOwnAbsorb = Defaults.WaterOwnAbsorb; c.WaterOwnClarity = Defaults.WaterOwnClarity; c.WaterOwnCompare = Defaults.WaterOwnCompare; changed = true; }
        return changed;
    }

    private static void ResetWaterCine(Configuration c)
    {
        var d = Defaults;
        c.WaterCineShafts = d.WaterCineShafts; c.WaterCineShaftStrength = d.WaterCineShaftStrength; c.WaterCineShaftWidth = d.WaterCineShaftWidth;
        c.UnderwaterNoWarp = d.UnderwaterNoWarp; c.UnderwaterColour = d.UnderwaterColour; c.UnderwaterColourStrength = d.UnderwaterColourStrength;
        c.UnderwaterColourCompare = d.UnderwaterColourCompare;
        c.WaterCineShaftReach = d.WaterCineShaftReach; c.WaterCineShaftSteps = d.WaterCineShaftSteps; c.WaterCineSparkle = d.WaterCineSparkle;
        c.WaterCineSparkleStrength = d.WaterCineSparkleStrength; c.WaterCineSparkleSize = d.WaterCineSparkleSize; c.WaterCineDetail = d.WaterCineDetail;
        c.WaterCineDetailStrength = d.WaterCineDetailStrength; c.WaterCineColour = d.WaterCineColour; c.WaterCineRichness = d.WaterCineRichness;
        c.WaterCineClarity = d.WaterCineClarity; c.WaterCineCrisp = d.WaterCineCrisp; c.WaterCineCrispPower = d.WaterCineCrispPower; c.WaterCineFringe = d.WaterCineFringe;
    }

    private static bool DrawWaterCine(Plugin p, Configuration c, bool rest = false)
    {
        var changed = false;
        Ui.Spacing();
        Ui.Heading("Cinematic water", "Made to look good rather than to be exact: strong light shafts under water, sparkling, "
            + "crystalline water. Each part off by default; every slider goes well past subtle.");
        if (p.AddonMinorNow < Plugin.WaterCineAddonMinor) { Ui.TextDisabled("(needs the ReShade add-on 1.48)"); }
        if (Ui.SmallButton("Cinematic##wcine"))
        {
            c.WaterCineShafts = c.WaterCineSparkle = c.WaterCineDetail = c.WaterCineColour = c.WaterCineCrisp = true;
            c.WaterCineShaftStrength = 4f; c.WaterCineShaftWidth = 4f; c.WaterCineShaftReach = 80f; c.WaterCineShaftSteps = 48f;
            c.WaterCineSparkleStrength = 4f; c.WaterCineSparkleSize = 1f; c.WaterCineDetailStrength = 1.5f;
            c.WaterCineRichness = 1f; c.WaterCineClarity = 0.6f; c.WaterCineCrispPower = 3f; c.WaterCineFringe = 1.5f;
            changed = true;
        }
        if (ImGui.IsItemHovered()) Ui.Tip("Turns every part below on at a strong starting look (the one in the round's pictures).");
        if (rest) ImGui.EndDisabled();
        changed |= Ui.Checkbox("Light shafts under water##wcine", ref c.WaterCineShafts);
        if (ImGui.IsItemHovered()) Ui.Tip("Beams of sunlight through the water while you dive, moving with the waves.\nCost: Medium to Heavy, only under water.");
        if (c.WaterCineShafts)
        {
            ImGui.SetNextItemWidth(220); changed |= Ui.SliderFloat("Shafts strength##wcine", ref c.WaterCineShaftStrength, 0f, 10f, "%.2f");
            ImGui.SetNextItemWidth(220); changed |= Ui.SliderFloat("Shafts width##wcine", ref c.WaterCineShaftWidth, 1f, 10f, "%.1f");
            if (ImGui.IsItemHovered()) Ui.Tip("Wider beams, fewer of them (the caustics' pattern spread this many times).");
            ImGui.SetNextItemWidth(220); changed |= Ui.SliderFloat("Shafts reach (m)##wcine", ref c.WaterCineShaftReach, 10f, 300f, "%.0f m");
            ImGui.SetNextItemWidth(220); changed |= Ui.SliderFloat("Shafts quality (steps)##wcine", ref c.WaterCineShaftSteps, 8f, 96f, "%.0f");
            if (ImGui.IsItemHovered()) Ui.Tip("More steps: smoother beams, more cost (about in proportion).");
        }
        changed |= Ui.Checkbox("No wavy warp under water##wuw", ref c.UnderwaterNoWarp);
        if (ImGui.IsItemHovered()) Ui.Tip("Leaves out the game's wobbling screen warp under water. No measurable cost.");
        if (ShowRetired)
        {
            changed |= Ui.Checkbox("Water swallows colour with distance##wuw", ref c.UnderwaterColour);
            if (ImGui.IsItemHovered()) Ui.Tip("Under water, distant things lose red first, then green, as in real water.\nCost: Low, only under water.");
            if (c.UnderwaterColour)
            {
                ImGui.SetNextItemWidth(220); changed |= Ui.SliderFloat("Colour loss strength##wuw", ref c.UnderwaterColourStrength, 0f, 4f, "%.2f");
                if (ImGui.IsItemHovered()) Ui.Tip("1: red fades to a third in about 3 m of water. Higher: murkier water.");
                changed |= CompareBox("Compare: left half as the game draws it##wuw", ref c.UnderwaterColourCompare);
            }
        }
        if (rest) ImGui.BeginDisabled();
        if (Ui.Exp(c.WaterCineSparkle))
        {
            changed |= Ui.Checkbox("Sparkle on the surface (experimental)##wcine", ref c.WaterCineSparkle);
            if (ImGui.IsItemHovered()) Ui.Tip("Glitter on sunlit water: tiny facets that flash and twinkle with the waves.\nCost: a few steps a water pixel.");
            if (c.WaterCineSparkle)
            {
                ImGui.SetNextItemWidth(220); changed |= Ui.SliderFloat("Sparkle strength##wcine", ref c.WaterCineSparkleStrength, 0f, 10f, "%.2f");
                ImGui.SetNextItemWidth(220); changed |= Ui.SliderFloat("Sparkle size##wcine", ref c.WaterCineSparkleSize, 0.25f, 4f, "%.2f");
            }
        }
        if (Ui.Exp(c.WaterCineDetail))
        {
            changed |= Ui.Checkbox("Fine detail on the waves (experimental)##wcine", ref c.WaterCineDetail);
            if (ImGui.IsItemHovered()) Ui.Tip("Small, fast ripples over the game's waves, for a livelier surface in reflections and glints. Shows nothing with "
                + "the game's wave texture at 0.\nCost: two reads per water pixel.");
            if (c.WaterCineDetail) { ImGui.SetNextItemWidth(220); changed |= Ui.SliderFloat("Detail strength##wcine", ref c.WaterCineDetailStrength, 0f, 3f, "%.2f"); }
            if (c.WaterCineDetail && c.WaterWaves && c.WaterGameWaves <= 0f) Ui.TextDisabled("(nothing to see now: \"The game's own wave texture\" is at 0)");
        }
        changed |= Ui.Checkbox("Clearer, richer colour##wcine", ref c.WaterCineColour);
        if (ImGui.IsItemHovered()) Ui.Tip("Crystalline water: more of the floor shows through (a little cool), and the water's colours "
            + "are deeper and more saturated. Nothing measurable in cost.");
        if (c.WaterCineColour)
        {
            ImGui.SetNextItemWidth(220); changed |= Ui.SliderFloat("Richness##wcine", ref c.WaterCineRichness, 0f, 2f, "%.2f");
            ImGui.SetNextItemWidth(220); changed |= Ui.SliderFloat("Clarity##wcine", ref c.WaterCineClarity, 0f, 1f, "%.2f");
        }
        if (Ui.Exp(c.WaterCineCrisp))
        {
            changed |= Ui.Checkbox("Crisper caustics, colour fringes (experimental)##wcine", ref c.WaterCineCrisp);
            if (ImGui.IsItemHovered()) Ui.Tip("Sharper, brighter caustics with rainbow edges above water.\nCost: up to three times the caustics' cost: Heavy where "
                + "water fills the screen.");
            if (c.WaterCineCrisp)
            {
                ImGui.SetNextItemWidth(220); changed |= Ui.SliderFloat("Crispness##wcine", ref c.WaterCineCrispPower, 1f, 6f, "%.2f");
                ImGui.SetNextItemWidth(220); changed |= Ui.SliderFloat("Colour fringes##wcine", ref c.WaterCineFringe, 0f, 3f, "%.2f");
                if (ImGui.IsItemHovered()) Ui.Tip("0: none (and no extra cost above water).");
            }
        }
        return changed;
    }

    private static void ResetWaterWaves(Configuration c)
    {
        var d = Defaults;
        c.WaterWaves = d.WaterWaves; c.WaterWavesHeight = d.WaterWavesHeight; c.WaterWavesChop = d.WaterWavesChop; c.WaterWavesOf.Clear();
        c.WaterGameWaves = d.WaterGameWaves; c.WaterFineWaves = d.WaterFineWaves; c.WaterFineStrength = d.WaterFineStrength;
        c.WaterGameWavesWind = d.WaterGameWavesWind; c.WaterNoTiles = d.WaterNoTiles;
        c.WaterGameHeaveShare = d.WaterGameHeaveShare;
        c.WaterTess = d.WaterTess; c.WaterTessDensity = d.WaterTessDensity; c.WaterTessAll = d.WaterTessAll;
        c.WaterOcean = d.WaterOcean;
        c.WaterRiverOcean = d.WaterRiverOcean; c.WaterRiverSize = d.WaterRiverSize;
        c.WaterFoam = d.WaterFoam; c.WaterFoamStrength = d.WaterFoamStrength; c.WaterFoamAmount = d.WaterFoamAmount;
        c.WaterCrestLight = d.WaterCrestLight; c.WaterCrestStrength = d.WaterCrestStrength; c.WaterCrestSun = d.WaterCrestSun;
        c.WaterFlow = d.WaterFlow; c.WaterFlowStrength = d.WaterFlowStrength; c.WaterFlowCompare = d.WaterFlowCompare;
        c.WaterParallax = d.WaterParallax; c.WaterParallaxStrength = d.WaterParallaxStrength; c.WaterParallaxCompare = d.WaterParallaxCompare;
        c.WaterFlowView = d.WaterFlowView; c.WaterParallaxView = d.WaterParallaxView; c.WaterFlowFoam = d.WaterFlowFoam; c.WaterFlowFoamStrength = d.WaterFlowFoamStrength;
    }

    internal static bool DrawWavesPerWeather(Plugin p, Configuration c)
    {
        var changed = false;
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        if (Ui.TreeNode("Waves per weather##wwave"))
        {
            Help("How rough each weather makes the water, from 0 (calm) to 1 (a storm). Each starts at Lightwarden's first guess (never "
                + "tuned); move one and it is saved as yours, and \"as before\" beside it puts the guess back. The weather you are in now "
                + "is marked, and its slider shows at once; a weather change eases (with \"Weather changes: one ramp\", with the clouds "
                + "over the game's own change, about 20 seconds). Weathers not on the list (the game's special ones) take "
                + WaterWaves.OtherLevel.ToString("0.00", inv) + ".");
            foreach (var (id, name) in Clouds.Weathers)
            {
                var key = Clouds.Key(id);
                var has = c.WaterWavesOf.TryGetValue(key, out var own) && float.IsFinite(own);
                var v = has ? Math.Clamp(own, 0f, 1f) : WaterWaves.TableLevel(id);
                ImGui.SetNextItemWidth(220);
                if (Ui.SliderFloat($"{name}##wwaveof{id}", ref v, 0f, 1f, "%.2f"))
                {
                    c.WaterWavesOf[key] = Math.Clamp(v, 0f, 1f); changed = true;
                    if (id == p.ovWeather) p.waterWavesSnap = true;
                }
                if (ImGui.IsItemHovered()) Ui.Tip(string.Format(inv, "{0}: Lightwarden's first guess is {1:0.00}{2}.", name,
                    WaterWaves.TableLevel(id), has ? "; yours is saved" : " (in use)"));
                if (has)
                {
                    Ui.SameLine();
                    if (Ui.SmallButton($"as before##wwaveback{id}")) { c.WaterWavesOf.Remove(key); changed = true; if (id == p.ovWeather) p.waterWavesSnap = true; }
                }
                if (id == p.ovWeather && p.ovReadOk) { Ui.SameLine(); Ui.TextDisabled("<- now"); }
            }
            if (c.WaterWavesOf.Count > 0 && Ui.SmallButton("All as before (the first guesses)##wwaveall")) { c.WaterWavesOf.Clear(); changed = true; p.waterWavesSnap = true; }
            Ui.TreePop();
        }
        return changed;
    }

    private static bool DrawWaterWaves(Plugin p, Configuration c)
    {
        var changed = false;
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        Ui.Spacing();
        Ui.Heading("Waves", "Waves of Lightwarden's own by the weather and the wind, and the game's wave texture turned down with a "
            + "finer layer of ours in its place. Each off by default.");
        if (p.AddonMinorNow < Plugin.WaterWavesAddonMinor) { Ui.TextDisabled("(needs the ReShade add-on 1.83)"); }
        changed |= Ui.Checkbox("Waves by weather and wind##wwave", ref c.WaterWaves);
        if (ImGui.IsItemHovered()) Ui.Tip("Lightwarden's own waves on seas, lakes and rivers, by the weather and the wind; reflections and glints follow "
            + "them.\nCost: Low where water fills the screen.");
        if (c.WaterWaves)
        {
            ImGui.SetNextItemWidth(220);
            changed |= Ui.SliderFloat("Height##wwave", ref c.WaterWavesHeight, 0f, 3f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("x the waves' height, and so how steep they are: 1 to start.");
            ImGui.SetNextItemWidth(220);
            changed |= Ui.SliderFloat("Choppiness##wwave", ref c.WaterWavesChop, 0f, 1f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("0: round, rolling swells. 1: sharp crests between wide troughs. Rises a little with the weather.");
            changed |= Ui.Checkbox("Simulated sea (seas and lakes)##wocean", ref c.WaterOcean);
            if (ImGui.IsItemHovered()) Ui.Tip("Seas and lakes worked out from thousands of wind waves, with no visible pattern.\nCost: Medium, on top of the "
                + "wave trains.");
            if (c.WaterOcean)
            {
                ImGui.Indent();
                changed |= Ui.Checkbox("Rivers too (no wave trains)##wriverocean", ref c.WaterRiverOcean);
                if (ImGui.IsItemHovered()) Ui.Tip("Rivers use the simulated sea's finer layers instead of wave trains, carried down the river. Untick to compare.");
                ImGui.SetNextItemWidth(220);
                changed |= Ui.SliderFloat("Wave size on rivers##wriversize", ref c.WaterRiverSize, 0.25f, 2f, "%.2f");
                if (ImGui.IsItemHovered()) Ui.Tip("The waves' size on rivers (each river's texture has its own scale). Lower: smaller, busier. Higher: longer, "
                    + "calmer.");
                changed |= Ui.Checkbox("Foam on breaking crests##wfoam", ref c.WaterFoam);
                if (ImGui.IsItemHovered()) Ui.Tip("Foam forms on sharp crests and trails behind the wave, from about Rain's waves up.\nCost: one small pass and three "
                    + "reads a pixel (not measured).");
                if (c.WaterFoam)
                {
                    ImGui.SetNextItemWidth(220);
                    changed |= Ui.SliderFloat("Foam's strength##wfoam", ref c.WaterFoamStrength, 0f, 1f, "%.2f");
                    ImGui.SetNextItemWidth(220);
                    changed |= Ui.SliderFloat("How much foam##wfoam", ref c.WaterFoamAmount, 0f, 1f, "%.2f");
                    if (ImGui.IsItemHovered()) Ui.Tip("0: only the sharpest crests break. 1: most crests do. 0.5 to start.");
                }
                changed |= Ui.Checkbox("Light through the crests##wcrest", ref c.WaterCrestLight);
                if (ImGui.IsItemHovered()) Ui.Tip("Looking toward a low sun across the sea, wave faces glow with the water's colour. Not seen in game "
                    + "yet.");
                if (c.WaterCrestLight)
                {
                    ImGui.SetNextItemWidth(220);
                    changed |= Ui.SliderFloat("Crest light's strength##wcrest", ref c.WaterCrestStrength, 0f, 2f, "%.2f");
                    if (p.AddonMinorNow < Plugin.WaterReviewAddonMinor) ImGui.BeginDisabled();
                    changed |= Ui.Checkbox("In the sun's colour##wcrestsun", ref c.WaterCrestSun);
                    if (p.AddonMinorNow < Plugin.WaterReviewAddonMinor) ImGui.EndDisabled();
                    if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                        Ui.Tip("The crests' glow takes the sun's colour mixed with the water's, twice as bright, as sunlight through the water. "
                            + "Still none where the water is in shade; the strength above sets how much.\nCost: none.");
                }
                ImGui.Unindent();
            }
            changed |= Ui.Checkbox("The waves move the surface (seas and lakes)##wtess", ref c.WaterTess);
            if (ImGui.IsItemHovered()) Ui.Tip("The water's surface really rises and falls with the longer waves, through the game's own tessellation.\nCost: small at "
                + "4; 8 is about four times that.");
            if (c.WaterTess)
            {
                ImGui.SetNextItemWidth(220);
                changed |= Ui.SliderFloat("Surface detail##wtess", ref c.WaterTessDensity, 1f, 8f, "%.1f");
                if (ImGui.IsItemHovered()) Ui.Tip("How much finer than the game's the surface is split near you. 4 to start.");
                if (true)
                {
                    changed |= Ui.Checkbox("Also where the game marks the water as still##wtess", ref c.WaterTessAll);
                    if (ImGui.IsItemHovered()) Ui.Tip("Waves move all sea and lake water within 100 m, even where the game marks it still; it may rise through quays.");
                }
            }
            Ui.Spacing();
            Ui.Heading("Second stage");
            if (p.AddonMinorNow < Plugin.WaterStage2AddonMinor) { Ui.TextDisabled("(needs the ReShade add-on 1.111)"); }
            var stage2Fix = p.atmos.TryReadWaterOwn(out var s2r) && s2r.Stage2Fix;
            void NeedsFix() { if (!stage2Fix) { Ui.SameLine(); Ui.TextDisabled("(needs the ReShade add-on 1.111.1)"); } }
            changed |= Ui.Checkbox("Rivers flow round rocks and banks##wflow", ref c.WaterFlow);
            if (ImGui.IsItemHovered()) Ui.Tip("Rivers flow round rocks and banks: slower in the shallows, swirling in wakes.\nCost: Low where a river "
                + "fills the screen (an estimate).");
            if (c.WaterFlow)
            {
                ImGui.Indent();
                ImGui.SetNextItemWidth(220);
                changed |= Ui.SliderFloat("Flow's strength##wflow", ref c.WaterFlowStrength, 0.25f, 3f, "%.2f");
                if (ImGui.IsItemHovered()) Ui.Tip("x how far the flow differs from the game's one speed. 1 as worked out. Higher: the "
                    + "turns round rocks and the speed changes stronger (it never runs upstream); very high values can stretch the waves.");
                changed |= CompareBox("Compare: left half without it##wflow", ref c.WaterFlowCompare);
                if (true)
                {
                    changed |= Ui.Checkbox("Foam on the flow##wflowfoam", ref c.WaterFlowFoam);
                    var foamHovered = ImGui.IsItemHovered();
                    NeedsFix();
                    if (foamHovered) Ui.Tip("Streaks of foam carried along a river's flow, thickest behind rocks.\nCost: Low, on top of the flow, where a river fills "
                        + "the screen (an estimate).");
                    if (c.WaterFlowFoam)
                    {
                        ImGui.Indent();
                        ImGui.SetNextItemWidth(220);
                        changed |= Ui.SliderFloat("Foam's strength##wflowfoam", ref c.WaterFlowFoamStrength, 0.25f, 3f, "%.2f");
                        if (ImGui.IsItemHovered()) Ui.Tip("How much foam gathers where the flow is disturbed. 1 to start; higher reaches further "
                            + "from rocks and covers more.");
                        ImGui.Unindent();
                    }
                }
                changed |= Ui.Checkbox("Show the flow as colour (a test view)##wflowview", ref c.WaterFlowView);
                var flowViewHovered = ImGui.IsItemHovered();
                NeedsFix();
                if (flowViewHovered) Ui.Tip("Test view: rivers coloured by flow direction, brightness by speed. Turn it off after.");
                ImGui.Unindent();
            }
            changed |= Ui.Checkbox("Water parallax##wparallax", ref c.WaterParallax);
            if (ImGui.IsItemHovered()) Ui.Tip("Gives the finer waves depth at low angles.\nCost: Low (an estimate).\n"
                + "Seas and lakes whose surface is moved for real (\"The waves move the surface\") don't use it: there the surface itself has the depth.");
            if (c.WaterParallax)
            {
                ImGui.Indent();
                ImGui.SetNextItemWidth(220);
                changed |= Ui.SliderFloat("Parallax's strength##wparallax", ref c.WaterParallaxStrength, 0.25f, 8f, "%.2f");
                if (ImGui.IsItemHovered()) Ui.Tip("How far waves move the detail. 1 is true to the wave height; up to 8 makes it show on low waves.");
                changed |= CompareBox("Compare: left half without it##wparallax", ref c.WaterParallaxCompare);
                changed |= Ui.Checkbox("Show the parallax's move as colour (a test view)##wparallaxview", ref c.WaterParallaxView);
                var parViewHovered = ImGui.IsItemHovered();
                NeedsFix();
                if (parViewHovered) Ui.Tip("Test view: water coloured by how far the parallax moves the detail. Turn it off after.");
                ImGui.Unindent();
            }
            changed |= DrawWavesPerWeather(p, c);
        }
        ImGui.SetNextItemWidth(220);
        changed |= Ui.SliderFloat("The game's own wave texture##wwave", ref c.WaterGameWaves, 0f, 1f, "%.2f");
        if (ImGui.IsItemHovered()) Ui.Tip("The game's own tiling wave maps: 1 as now, 0 none.");
        changed |= Ui.Checkbox("No tiles on the water##wwave", ref c.WaterNoTiles);
        if (ImGui.IsItemHovered()) Ui.Tip("The waves' patterns repeat every few metres, which showed from high up and in the sun's path. Now they lie in "
            + "uneven pieces, and the light on the water follows the waves you see, not the game's own texture under them.\nCost: at a guess 0.02 to 0.05 ms "
            + "with water in view.");
        if (c.WaterNoTiles && p.AddonMinorNow < WaterNoTilesAddonMinor) Ui.TextDisabled(p.NeedsAddon);
        if (ShowRefinements)
        {
            if (c.WaterTess)
            {
                changed |= Ui.Checkbox("... its heave and crest foam on moved seas too##wwave", ref c.WaterGameHeaveShare);
                if (ImGui.IsItemHovered()) Ui.Tip("The game's own wave lift and foam follow the slider above too, so turning the texture down removes both.\nCost: "
                    + "none.");
                if (c.WaterGameHeaveShare && p.AddonMinorNow < WaterHeaveAddonMinor)
                    Ui.TextDisabled($"(needs the ReShade add-on 1.182; this one is {AddonVer(p.AddonMinorNow)})");
            }
        }
        if (true)
        {
            changed |= Ui.Checkbox("Our finer waves in its place##wwave", ref c.WaterFineWaves);
            if (ImGui.IsItemHovered()) Ui.Tip("Our own small waves replace the game's texture as you turn it down. With the simulated sea on, they only roughen "
                + "rivers.\nCost: about as much as the waves above.");
            if (c.WaterFineWaves)
            {
                ImGui.SetNextItemWidth(220);
                changed |= Ui.SliderFloat("Finer waves' strength##wwave", ref c.WaterFineStrength, 0f, 3f, "%.2f");
                if (ImGui.IsItemHovered()) Ui.Tip("x how steep the finer waves are: 1 to start.");
            }
        }
        changed |= Ui.Checkbox("The game's waves slide with the wind##wwave", ref c.WaterGameWavesWind);
        if (ImGui.IsItemHovered()) Ui.Tip("The game's wave maps slide with the wind instead of always west and north.\n"
            + "Nothing to slide while the texture above is at 0.");
        if (c.WaterGameWavesWind && c.WaterGameWaves <= 0f) { Ui.SameLine(); Ui.TextDisabled("(nothing to slide: the texture is at 0)"); }
        return changed;
    }

    private static string WaterOwnStatusText(Plugin p, Configuration c, SharedBridge? b)
    {
        if (b == null || b.ShadowStatus == 0) return "Add-on not detected.";
        if (!(c.Enabled && c.WaterOwn)) return "Off: the game's own water shaders.";
        if (!p.atmos.TryReadWaterOwn(out var r)) return "Needs the ReShade add-on 1.21 (or waiting for it).";
        var st = r.Status;
        if ((st & 2u) == 0) return "Waiting for the add-on to take the settings.";
        var parts = new System.Collections.Generic.List<string>();
        if (r.Drawn == 0 && r.Kept == 0) parts.Add("No water drawn last frame.");
        else
        {
            parts.Add($"{r.Drawn} water draw(s) with Lightwarden's shaders" + (r.Kept > 0 ? $", {r.Kept} with the game's." : "."));
            if ((st & 32u) != 0) parts.Add("Upgrades on.");
            if ((st & 128u) != 0) parts.Add("The ripples aren't running: turn on \"Ripples on water\" (and the water reflections).");
        }
        if ((st & 16u) != 0) parts.Add("A shader failed to compile: see ReShade.log and Lightwarden-Water-errors.txt.");
        if ((st & 256u) != 0) parts.Add("The upgrades' shader failed to compile: drawn without them (see ReShade.log and Lightwarden-Water-errors.txt).");
        if ((st & 512u) != 0) parts.Add("Some kinds of water are drawn exactly the game's way, without the upgrades: their upgraded copies aren't proven exact yet (the add-on 1.39 has none such).");
        for (var i = 0; i < 8; ++i)
        {
            if (r.Crc[i] == 0) continue;
            var info = r.Info[i];
            var ours = info & 0xFFFu; var kept = (info >> 12) & 0xFFFu; var why = info >> 24;
            if (kept == 0) continue;
            var reason = why switch
            {
                1 => "a water shader Lightwarden doesn't know",
                2 => "its copy failed to compile",
                3 => "drawn on another thread",
                4 => "an indirect draw",
                6 => "its shader is being made",
                _ => "no device",
            };
            parts.Add($"0x{r.Crc[i]:X8}: {kept} kept as the game's ({reason}).");
        }
        if (c.WaterOwnDiveCaustics)
        {
            var ds = r.DiveStatus; var dn = r.DiveCounts;
            if ((ds & 1u) == 0) parts.Add("Under water: needs the ReShade add-on 1.46.");
            else
            {
                var line = "Under water: ";
                if ((ds & 16u) == 0) line += "not under water last frame (no light pass with the game's under-water caustics).";
                else if ((ds & 32u) != 0) line += $"the caustics from the waves drawn ({dn & 0xFFu} light pass draw(s)" + (((dn >> 8) & 0xFFu) > 0 ? $", {(dn >> 8) & 0xFFu} kept as the game's)." : ").");
                else line += "the game's own pattern kept" + ((ds & 256u) != 0 ? " (no water surface seen yet to take the waves from)." : ".");
                if ((ds & 4u) != 0) line += " The surface seen from below.";
                if ((ds & 64u) != 0) line += " A light pass shader couldn't be patched (see ReShade.log).";
                if ((ds & 128u) != 0) line += " The volume's pass failed to build (see ReShade.log).";
                line += $" Shaders patched: {(dn >> 24) & 0xFu} of {(dn >> 16) & 0xFFu}" + (((dn >> 28) & 0xFu) > 0 ? $", {(dn >> 28) & 0xFu} failed." : ".");
                parts.Add(line);
            }
        }
        if (c.WaterCineShafts && p.AddonMinorNow >= Plugin.WaterCineAddonMinor)
        {
            var cs = r.CineStatus;
            if ((cs & 4u) != 0) parts.Add($"Light shafts drawn ({r.CineCpuUs} us CPU).");
            else if ((cs & 8u) != 0) parts.Add("Light shafts: under water but nothing to draw them on (no water surface seen yet, or the game's glare is off).");
            else if ((cs & 2u) != 0) parts.Add("Light shafts: waiting to be under water.");
            if ((cs & 16u) != 0) parts.Add("The light shafts' pass failed to build (see ReShade.log).");
        }
        if ((c.UnderwaterNoWarp || c.UnderwaterColour) && c.WaterOwn)
        {
            var cs = r.CineStatus;
            if (p.AddonMinorNow < Plugin.UnderwaterAddonMinor) parts.Add("Under water's options: need the ReShade add-on 1.96.");
            else
            {
                var under = (cs & 256u) != 0;
                if (c.UnderwaterNoWarp) parts.Add(under ? $"Under water: {(cs >> 16) & 0xFFu} warp draw(s) left out." : "No wavy warp: waiting to be under water.");
                if (c.UnderwaterColour) parts.Add((cs & 2048u) != 0 ? "Under water: the colour by distance drawn." : under
                    ? "Colour by distance: under water but not drawn (no glare composite seen)." : "Colour by distance: waiting to be under water.");
                if ((cs & 4096u) != 0) parts.Add("The colour by distance's pass failed to build (see ReShade.log).");
            }
        }
        if ((st & 1024u) != 0) parts.Add("The cinematic water's build failed: drawn without it (see Lightwarden-Water-errors.txt).");
        if ((c.WaterWaves || c.WaterFineWaves || c.WaterGameWaves < 1f || c.WaterGameWavesWind) && p.AddonMinorNow >= Plugin.WaterWavesAddonMinor)
        {
            var ws = r.WaveStatus;
            if ((ws & 1u) == 0) parts.Add("Waves: needs the ReShade add-on 1.83.");
            else
            {
                var inv = System.Globalization.CultureInfo.InvariantCulture;
                var bits = new System.Collections.Generic.List<string>();
                if ((ws & 4u) != 0) bits.Add($"{r.WaveDraws} water draw(s)");
                if (c.WaterWaves && (ws & 4u) != 0) bits.Add(string.Format(inv, "level {0:0.00}", r.WaveLevelUsed));
                if ((ws & 8u) != 0) bits.Add(string.Format(inv, "the game's wind toward {0:0} degrees", r.WaveWindDeg));
                else if ((ws & 16u) != 0) bits.Add(string.Format(inv, "{0} toward {1:0} degrees", (ws & 128u) != 0 ? "your own wind" : "the fog's wind setting (the game's not seen yet)", r.WaveWindDeg));
                if ((ws & 32u) != 0) bits.Add("turning to a new wind");
                parts.Add(((ws & 4u) != 0 ? "Waves drawn" : "Waves: no water drawn with them last frame") + (bits.Count > 0 ? " (" + string.Join(", ", bits) + ")." : "."));
                if ((ws & 64u) != 0) parts.Add("The waves' build failed: drawn without them (see Lightwarden-Water-errors.txt).");
                if (c.WaterOcean && c.WaterWaves)
                {
                    if (p.AddonMinorNow >= Plugin.WaterOceanAddonMinor && p.AddonMinorNow < Plugin.WaterSeaKeptAddonMinor)
                        parts.Add("With the add-on running now the simulated sea takes about 4 ms a frame of the game's own thread, its rivers have no waves "
                            + "and its foam and crest light do not show: all three are put right in the ReShade add-on 1.92.");
                    if (p.AddonMinorNow < Plugin.WaterOceanAddonMinor) parts.Add("The simulated sea: needs the ReShade add-on 1.87.");
                    else if (r.OceanRan) parts.Add(string.Format(inv, "The simulated sea is running: significant height {0:0.00} m.", r.OceanHeightM));
                    else if (r.OceanFailed) parts.Add("The simulated sea could not run (see ReShade.log): the wave trains are drawn.");
                    else if ((ws & 1024u) == 0) parts.Add("The simulated sea: the add-on hasn't been told yet.");
                    else parts.Add("The simulated sea: no sea or lake drawn last frame.");
                    if (c.WaterRiverOcean)
                    {
                        if (p.AddonMinorNow < Plugin.WaterRiverOceanAddonMinor) parts.Add("Rivers on it: needs the ReShade add-on 1.90.");
                        else if (r.OceanRan) parts.Add(r.RiverOceanRan ? "Rivers read it too." : "Rivers: still on their wave trains (Height 0, or the add-on hasn't been told yet).");
                    }
                    if (c.WaterFoam || c.WaterCrestLight)
                    {
                        if (p.AddonMinorNow < Plugin.WaterW3AddonMinor) parts.Add("Foam and the light through the crests: need the ReShade add-on 1.91.");
                        else if (r.OceanRan)
                        {
                            if (c.WaterFoam) parts.Add((ws & 4096u) != 0 ? "Foam on." : "Foam: none in this weather (the sea is too calm), or its strength is 0.");
                            if (c.WaterCrestLight) parts.Add((ws & 8192u) != 0 ? "Light through the crests on." : "Light through the crests: not on yet.");
                        }
                    }
                }
                if (c.WaterWaves && (c.WaterFlow || c.WaterParallax))
                {
                    if (p.AddonMinorNow < Plugin.WaterStage2AddonMinor) parts.Add("The water's second stage: needs the ReShade add-on 1.111.");
                    else
                    {
                        if (c.WaterFlow) parts.Add(r.FlowOn ? "Rivers flow round rocks and banks: on." : "Rivers' flow: not in use yet (no water drawn with the waves last frame).");
                        if (c.WaterParallax) parts.Add(r.ParallaxOn ? "Water parallax: on." : "Water parallax: not in use yet (no water drawn with the waves last frame).");
                    }
                }
                if (c.WaterTess && c.WaterWaves)
                {
                    var ts = r.TessStatus;
                    if (p.AddonMinorNow < Plugin.WaterTessAddonMinor || (ts & 1u) == 0) parts.Add("The waves move the surface: needs the ReShade add-on 1.86.");
                    else if ((ts & 2u) == 0) parts.Add("The waves move the surface: the add-on hasn't been told yet (if this stays, the plugin's switch isn't reaching it).");
                    else if ((ts & 8u) != 0) parts.Add("The waves move the surface: its shaders failed to build, the game's kept (see Lightwarden-Water-errors.txt).");
                    else if ((ts & 4u) != 0)
                    {
                        var measured = (ts & 64u) != 0;
                        var perPatch = 3.0 * Math.Pow(2.0, ((ts >> 16) & 0xFFu) / 8.0);
                        var cm = (ts >> 24) & 0xFFu;
                        if ((ts & 16u) == 0) parts.Add("The surface is split finer, but the waves are still (level 0 or turning): nothing moves it yet.");
                        else if (measured && perPatch < 4.0)
                            parts.Add(c.WaterTessAll ? "The waves move the surface: the game doesn't split the water in view at all (it is far off, or its patches are tiny)."
                                : "The waves move the surface: the game marks the water in view as still (it isn't split, so nothing moves). Tick \"Also where the game marks the water as still\".");
                        else if (measured)
                            parts.Add(string.Format(inv, "The surface moves with the waves: up to about {0} cm from trough to crest near you; each of the game's patches drawn as about {1:0} points.", cm, perPatch));
                        else parts.Add("The surface moves with the waves.");
                    }
                    else if ((ts & 32u) != 0) parts.Add("The waves move the surface: the game drew its water from another thread's context, kept as the game's.");
                    else parts.Add("The waves move the surface: no sea or lake drawn through the game's tessellation last frame.");
                }
            }
        }
        return string.Join(" ", parts);
    }

    private static void DrawWaterLine(Plugin p)
    {
        ImGui.Indent();
        Ui.TextDisabled(p.shelterBroken ? "Water: the map failed (see the log)." : p.AddonMinorNow < IndoorHallsAddon
            ? p.NeedsAddon : p.shelter.WaterLine());
        ImGui.Unindent();
    }

    private static bool DrawSnow(Plugin p, Configuration c)
    {
        var changed = false;
        Ui.Heading("Snow on surfaces");
        changed |= Ui.Checkbox("Snow settles##snow", ref c.Snow);
        if (ImGui.IsItemHovered()) Ui.Tip("In Snow and Blizzards, snow settles on what faces up over about a minute and melts over five. The game lights it.");
        if (c.Snow)
        {
            ImGui.SetNextItemWidth(220);
            changed |= Ui.SliderFloat("How much##snow", ref c.SnowStrength, 0f, 1f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("How much lies at full snow: 1 covers flat ground and most slopes; lower leaves patches.");
            ImGui.SetNextItemWidth(220);
            changed |= Ui.SliderFloat("Whiteness##snow", ref c.SnowWhite, 0.3f, 1f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("The snow's own brightness before the game lights it (0.8: fresh snow). Lower for older, "
                + "greyer snow, or if it glares.");
            changed |= Ui.Checkbox("Not under roofs##snow", ref c.SnowRoofs);
            if (ImGui.IsItemHovered()) Ui.Tip("Keeps snow out from under roofs and awnings, using the game's roof map (about 30 m round the camera).");
            if (c.SnowRoofs)
            {
                ImGui.Indent();
                changed |= Ui.Checkbox("Know roofs before you reach them##snow", ref c.SnowRoofKnown);
                if (ImGui.IsItemHovered()) Ui.Tip("Finds roofs from the buildings themselves, so halls you haven't walked "
                    + "up to yet have no snow in them and roof edges hold still as the camera moves. On a first visit the snow waits a few seconds for it; after that the zone's "
                    + "map is kept on your disk (150 MB at most for all zones). Off: snow lies in a hall until you come near."
                    + "\nCost: next to none for the picture; a few seconds of reading in the background on a first visit.");
                if (c.SnowRoofKnown)
                    Ui.TextDisabled(p.shelterBroken ? "The roofs' map: it failed (see the log)." : p.shelter.Line());
                ImGui.Unindent();
            }
            changed |= Ui.Checkbox("Not under water##snow", ref c.SnowNotUnderWater);
            if (ImGui.IsItemHovered()) Ui.Tip("No snow on stream beds, the sea's floor or anything else that lies under water, and a few centimetres of bare "
                + "ground along the water's edge. Goes by the zone's own water surfaces.\nCost: almost free (an estimate).");
            if (c.SnowNotUnderWater) DrawWaterLine(p);
            if (ShowRefinements)
            {
                if (c.SnowRoofs)
                {
                    ImGui.Indent();
                    changed |= Ui.Checkbox("Hold the roof's edge still as the camera moves##snow", ref c.SnowRoofSteady);
                    if (ImGui.IsItemHovered()) Ui.Tip("Holds the snow's edge at a roof still as the camera moves, instead of creeping and snapping back.\nCost: Almost free "
                        + "(an estimate).");
                    if (ShowRetired) {
                    ImGui.BeginDisabled(!c.SnowRoofSteady);
                    changed |= Ui.Checkbox("Close small gaps in a roof (retired: does nothing)##snow", ref c.SnowRoofClose);
                    if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("The game's roof map has small gaps in some ceilings, and snow lay under them in "
                        + "patches. On: a gap up to about 1.4 m across with roof going on to both sides counts as roof. It works with the edge held still "
                        + "(above).\nCost: almost free (an estimate).");
                    ImGui.EndDisabled();
                    }
                    ImGui.Unindent();
                }
            }
            if (ShowRetired)
            {
            changed |= Ui.Checkbox("On ground that is white already too (as before)##snow", ref c.SnowOnWhite);
            if (ImGui.IsItemHovered()) Ui.Tip("Off: snow leaves ground that is already white (like Coerthas). On: everywhere that faces up. No cost. " + (p.AddonMinorNow < Plugin.WaterSeaKeptAddonMinor ? "Needs add-on 1.92." : ""));
            }
            Ui.Checkbox("Test: as if it were snowing (not saved)##snow", ref p.snowTest);
            if (ImGui.IsItemHovered()) Ui.Tip("Lets the snow lie now, whatever the weather.");
            Ui.Checkbox("Show where it lies (not saved)##snow", ref p.snowView);
            if (ImGui.IsItemHovered()) Ui.Tip("A test view: the snow pink (where full snow would lie, if none is lying now), and blue "
                + "where a roof keeps it off.");
            if (Ui.SmallButton("Reset##snow")) { c.SnowStrength = Defaults.SnowStrength; c.SnowWhite = Defaults.SnowWhite; c.SnowRoofs = Defaults.SnowRoofs; c.SnowRoofKnown = Defaults.SnowRoofKnown; c.SnowNotUnderWater = Defaults.SnowNotUnderWater; c.SnowRoofSteady = Defaults.SnowRoofSteady; c.SnowRoofClose = Defaults.SnowRoofClose; c.SnowOnWhite = Defaults.SnowOnWhite; changed = true; }
            Ui.TextDisabled(p.SnowStatusText());
        }
        return changed;
    }

    internal string SnowStatusText()
    {
        var weather = wetWeather >= 0 ? $"weather {wetWeather}{WeathermanNote(wetWeather)} ({(snowing ? "snow" : "no snow")})" : "weather unknown";
        var level = $"snow {snowLevel * snowSeen * 100f:0} %";
        if (snowSeen <= 0f && snowLevel > 0f) level += " (waiting for the roofs)";
        var minor = atmos.AddonMinor;
        if (minor == 0) return $"{level}, {weather}. Add-on not detected.";
        if (minor < 99) return $"{level}, {weather}. Needs add-on 0.99 (installed: {AddonVer(minor)}).";
        var st = atmos.SurfacesStatus;
        if ((st & 4u) != 0) return $"{level}, {weather}: drawn last frame.{RoofStatusText(st)}";
        return snowLevel > 0f || snowView
            ? $"{level}, {weather}: not drawn this frame (no G-buffer pass seen, or the screen's resolution is dynamic)."
            : $"{level}, {weather}: none lying.";
    }

    private string RoofGapsText(uint st)
        => "";
    private string RoofStatusText(uint st)
    {
        if (!config.SnowRoofs) return " Under roofs too (that option is off).";
        if ((st & 32u) == 0) return " Under roofs too: keeping it out needs add-on 0.99.1.";
        if ((st & 8u) != 0 && (st & 64u) != 0)
            return (st & 16u) != 0 ? " Kept from under roofs near where the game last drew its roof map; not where the camera looks now."
                                   : " Kept from under roofs (the game's roof map from when it was last drawn here).";
        if ((st & 8u) != 0)
            return !config.SnowRoofSteady ? " Kept from under roofs (the game's roof map)."
                : (st & 512u) == 0 ? " Kept from under roofs (the game's roof map; holding its edge still needs add-on 1.142)."
                : (st & 256u) != 0 ? " Kept from under roofs (the game's roof map, its edge held still" + RoofGapsText(st) + ")."
                : " Kept from under roofs (the game's roof map; its edge not held still this frame).";
        if (roofBroken) return " Under roofs too: reading the game's roof camera failed (see the log).";
        if (!roofOk) return Gm(GameFeature.Roof) ? " Under roofs too: the game's roof camera isn't there now." : " Under roofs too: " + selfTest.WhyOff(GameFeature.Roof) + ".";
        if ((st & 128u) != 0) return " Under roofs too: the game's roof map can't be read (see ReShade.log).";
        if ((st & 16u) != 0) return " Under roofs too: the game isn't drawing its roof map now (it does while it rains or snows), and none is held for here"
            + (snowing || snowTest ? "." : "; melting fast.");
        return "";
    }

    private static bool DrawSpecAa(Plugin p, Configuration c)
    {
        var changed = false;
        Ui.Heading("Less shimmer on glossy surfaces");
        changed |= Ui.Checkbox("Specular anti-aliasing##saa", ref c.SpecAa);
        if (ImGui.IsItemHovered()) Ui.Tip("Roughens highlights where detail is finer than a pixel, so cobbles and armour don't sparkle as the camera moves.");
        if (c.SpecAa)
        {
            ImGui.SetNextItemWidth(220);
            changed |= Ui.SliderFloat("Strength##saa", ref c.SpecAaStrength, 0f, 4f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("1 = the filter as published (Tokuyoshi and Kaplanyan). Higher calms more shimmer and "
                + "softens more highlights.");
            ImGui.SetNextItemWidth(220);
            changed |= Ui.SliderFloat("At most##saa", ref c.SpecAaMax, 0.02f, 0.5f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("The most roughness it may add (as GGX alpha squared; 0.18 as published), so a very "
                + "bumpy surface can't go fully matte.");
            changed |= Ui.Checkbox("On characters too##saa", ref c.SpecAaCharacters);
            if (ImGui.IsItemHovered()) Ui.Tip("Armour, jewellery and hair highlights too. Off by default: characters are left as the "
                + "game draws them.");
            if (Ui.SmallButton("Reset##saa")) { c.SpecAaStrength = Defaults.SpecAaStrength; c.SpecAaMax = Defaults.SpecAaMax; c.SpecAaCharacters = Defaults.SpecAaCharacters; changed = true; }
            Ui.TextDisabled(p.SpecAaStatusText());
        }
        return changed;
    }

    internal string SpecAaStatusText()
    {
        var minor = atmos.AddonMinor;
        if (minor == 0) return "Add-on not detected.";
        if (minor < 99) return $"Needs add-on 0.99 (installed: {AddonVer(minor)}).";
        return (atmos.SurfacesStatus & 1u) != 0 ? "Running." : "Not running this frame (no G-buffer pass seen, or the screen's resolution is dynamic).";
    }

    private static bool DrawWet(Plugin p, Configuration c, SharedBridge? b)
    {
        var changed = false;
        Ui.Heading("Wet surfaces in rain");
        changed |= Ui.Checkbox("Wet streets##wet", ref c.Wet);
        if (ImGui.IsItemHovered()) Ui.Tip("In rain, surfaces facing up turn darker and glossier, with puddles on flat ground. It builds up over about 20 seconds "
            + "and dries over about two and a half minutes.\nCost: Low, and only while it's wet.");
        if (c.Wet)
        {
            ImGui.SetNextItemWidth(220);
            changed |= Ui.SliderFloat("How wet##wet", ref c.WetStrength, 0f, 1f, "%.2f");
            ImGui.SetNextItemWidth(220);
            changed |= Ui.SliderFloat("Puddles##wet", ref c.WetPuddles, 0f, 1f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("How much of flat ground gets puddles (fixed in the world, so they stay put as you move). "
                + "0 = none; puddles are near mirrors.");
            ImGui.SetNextItemWidth(220);
            changed |= Ui.SliderFloat("Puddle size (m)##wet", ref c.WetPuddleSize, 0.5f, 10f, "%.1f");
            changed |= Ui.Checkbox("No puddles under water##wet", ref c.WetNotUnderWater);
            if (ImGui.IsItemHovered()) Ui.Tip("No puddles on stream beds, the sea's floor or anything else that lies under water. Goes by the zone's own water "
                + "surfaces.\nCost: almost free (an estimate).");
            if (c.WetNotUnderWater && c.WetPuddles > 0f) DrawWaterLine(p);
            ImGui.SetNextItemWidth(220);
            changed |= Ui.SliderFloat("Darker when wet##wet", ref c.WetDarken, 0f, 1f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("Wet stone, earth and wood soak up water and get darker (1 = about half as bright, as real "
                + "wet stone); metal doesn't. 0 = only glossier.");
            changed |= Ui.Checkbox("Only where the game makes it wet##wet", ref c.WetGameMask);
            if (ImGui.IsItemHovered()) Ui.Tip("Only surfaces the game marks as rained on get wet, so covered spots stay dry. If nothing gets wet in rain, turn "
                + "this off.");
            changed |= Ui.Checkbox("Rings where drops land##wet", ref c.WetRings);
            if (ImGui.IsItemHovered()) Ui.Tip("Rings where drops land in puddles while it rains. They stop soon after the rain; the puddles dry over a few "
                + "minutes.");
            changed |= DrawStepRipples(p, c);
            changed |= Ui.Checkbox("How wet follows the game's own wetness##wet", ref c.WetFollowGame);
            if (ImGui.IsItemHovered()) Ui.Tip("How wet the streets are follows the game's own wetness measure instead of Lightwarden's timing.");
            if (c.WetFollowGame)
            {
                ImGui.Indent();
                ImGui.PushTextWrapPos(0f);
                Ui.TextDisabled(p.WetGameStatusText());
                ImGui.PopTextWrapPos();
                ImGui.Unindent();
            }
            changed |= Ui.Checkbox("First drops: wet spots before the ground is evenly wet##wet", ref c.WetFirstDrops);
            if (ImGui.IsItemHovered()) Ui.Tip("As rain starts, small round dark spots appear before the ground is evenly wet.");
            if (c.WetFirstDrops)
            {
                Ui.SameLine();
                var playing = p.wetDropsTestStart != DateTime.MinValue;
                if (Ui.SmallButton(playing ? "Stop##wetdrops" : "Test: play them now##wetdrops"))
                    p.wetDropsTestStart = playing ? DateTime.MinValue : DateTime.UtcNow;
                if (ImGui.IsItemHovered()) Ui.Tip("Plays half a minute of rain from dry, holds it wet for 15 s, then lets go (not saved). Watch flat ground near you.");
                if (playing) { Ui.SameLine(); Ui.TextDisabled($"spots {p.wetDrops * 100f:0} %, film {p.wetFilm * 100f:0} %"); }
            }
            Ui.Checkbox("Test: as if it were raining (not saved)##wet", ref p.wetTest);
            if (ImGui.IsItemHovered()) Ui.Tip("Makes it wet now, whatever the weather (the game's own wet marks only exist while it "
                + "rains, so this test ignores \"Only where the game makes it wet\").");
            Ui.Checkbox("Show where it's wet (not saved)##wet", ref p.wetView);
            if (ImGui.IsItemHovered()) Ui.Tip("A test view: wet surfaces blue (stronger where wetter), puddles white.");
            if (Ui.SmallButton("Reset##wet")) { c.WetStrength = Defaults.WetStrength; c.WetPuddles = Defaults.WetPuddles; c.WetPuddleSize = Defaults.WetPuddleSize; c.WetNotUnderWater = Defaults.WetNotUnderWater; c.WetDarken = Defaults.WetDarken; c.WetGameMask = Defaults.WetGameMask; c.WetRings = Defaults.WetRings; changed = true; }
            Ui.TextDisabled(p.WetStatusText(b));
        }
        return changed;
    }

    private static bool DrawRipples(Plugin p, Configuration c, SharedBridge? b)
    {
        var changed = false;
        Ui.Heading("Ripples on water");
        changed |= Ui.Checkbox("Ripples from characters and rain##rip", ref c.Ripples);
        if (ImGui.IsItemHovered()) Ui.Tip("Characters wading or swimming push rings and wakes into the water, and rain makes rings all over it. Needs Water "
            + "reflections on.");
        if (c.Ripples)
        {
            ImGui.SetNextItemWidth(220);
            changed |= Ui.SliderFloat("Strength##rip", ref c.RipplesStrength, 0f, 2f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("How hard bodies push the water, and how much the waves bend the reflections.");
            changed |= Ui.Checkbox("Rain makes rings##rip", ref c.RipplesRain);
            if (c.RipplesRain)
            {
                changed |= Ui.Checkbox("Rain rings past the near water##rip", ref c.RipplesFar);
                if (ImGui.IsItemHovered()) Ui.Tip("Rain rings carry on past the 16 m around you, and the near waves fade out in a circle instead of at a square "
                    + "edge.\nCost: Almost free, and about 5 MB of video memory, while it rains.");
                if (c.RipplesFar && p.AddonMinorNow < RipplesFarAddonMinor) Ui.TextDisabled($"(needs the ReShade add-on 1.165; this one is {AddonVer(p.AddonMinorNow)})");
                if (c.RipplesFar)
                {
                    ImGui.SetNextItemWidth(220);
                    changed |= Ui.SliderFloat("Far rings' strength##rip", ref c.RipplesFarStrength, 0f, 2f, "%.2f");
                    if (ImGui.IsItemHovered()) Ui.Tip("How much the rings past the near water bend the reflections. 1: as the near ones.\nCost: none.");
                }
            }
            changed |= Ui.Checkbox("Wakes (deep water's waves)##rip", ref c.RipplesWakes);
            if (ImGui.IsItemHovered()) Ui.Tip("The feathered V of a real wake behind swimmers and waders, reaching about 32 m.\nCost: Almost free (an estimate).");
            if (c.RipplesWakes && p.AddonMinorNow < RipplesWakesAddonMinor) Ui.TextDisabled($"(needs the ReShade add-on 1.103; this one is {AddonVer(p.AddonMinorNow)})");
            changed |= Ui.Checkbox("Bow waves##rip", ref c.RipplesBow);
            if (ImGui.IsItemHovered()) Ui.Tip("Swimmers and waders push the water up in front and leave a dip behind, taller the faster they go.\nCost: Almost free"
                + " (an estimate).");
            if (c.RipplesBow)
            {
                ImGui.SetNextItemWidth(220);
                changed |= Ui.SliderFloat("Bow wave strength##rip", ref c.RipplesBowStrength, 0f, 2.5f, "%.2f");
            }
            if (Ui.SmallButton("Reset##rip")) { c.RipplesStrength = Defaults.RipplesStrength; c.RipplesRain = Defaults.RipplesRain; c.RipplesWakes = Defaults.RipplesWakes; c.RipplesBow = Defaults.RipplesBow; c.RipplesBowStrength = Defaults.RipplesBowStrength; c.RipplesFar = Defaults.RipplesFar; c.RipplesFarStrength = Defaults.RipplesFarStrength; changed = true; }
            Ui.TextDisabled(p.RippleStatusText(b));
        }
        return changed;
    }

    internal string RippleStatusText(SharedBridge? b)
    {
        if (!config.ReflWater) return "Needs Water reflections on.";
        if (b == null || b.ShadowStatus == 0) return "Add-on not detected.";
        if (b.AddonMinor < 80) return "Needs add-on 0.80.";
        if (capsules == null || capsulesBroken || !Gm(GameFeature.Characters))
            return "The characters' shapes aren't available" + (Gm(GameFeature.Characters) ? "." : ": " + selfTest.WhyOff(GameFeature.Characters) + ".");
        var st = b.RippleStatus;
        var rain = rainLevel > 0f ? $", rain {rainLevel * 100f:0} %" : "";
        if ((st & 2u) != 0) return "Its shaders failed to compile: see Lightwarden-Ripples-errors.txt.";
        if ((st & 4u) != 0) return "Couldn't make its textures.";
        var chars = (st >> 16) & 0xFFu;
        var wake = config.RipplesWakes ? ((st & 32u) != 0 ? "; the wakes couldn't be made (see ReShade.log)" : (st & 16u) != 0 ? "; wakes on" : "") : "";
        wake += config.RipplesBow ? ((st & 128u) != 0 ? "; the bow waves couldn't be made (see ReShade.log)" : (st & 64u) != 0 ? "; bow waves on" : "") : "";
        wake += config.RipplesFar && config.RipplesRain ? ((st & (1u << 13)) != 0 ? "; the rain past the near water couldn't be made (see ReShade.log)" : (st & (1u << 12)) != 0 ? "; rain past the near water on" : "") : "";
        if ((st & 8u) != 0) return $"Running: {chars} character{(chars == 1 ? "" : "s")} looked at{rain}{wake}.";
        return ((st >> 8) & 0xFu) switch
        {
            1 => "Off.",
            2 => "Waiting for the player's position (the characters' shapes aren't being sent).",
            3 => "Not stepped (no depth this frame: water reflections didn't run).",
            _ => $"Waiting for water{rain}.",
        };
    }

    private static bool DrawReShade(Plugin p, Configuration c, SharedBridge? b)
    {
        var changed = false;
        var addonOk = b != null && b.AddonMinor >= 89;
        if (!addonOk) Ui.TextColored(WarnColour, "Needs the Lightwarden add-on 0.89 or later.");
        Ui.Heading("Effects before the UI");
        changed |= Ui.Checkbox("Draw ReShade's effects before the game's UI##post", ref c.PostBeforeUi);
        if (ImGui.IsItemHovered()) Ui.Tip("Lightwarden runs all your ReShade effects, in your usual order, right before the game draws its UI, "
            + "so they stay off it. This replaces the effect toggler (REST).");
        ImGui.BeginDisabled(!c.PostBeforeUi);
        changed |= Ui.Checkbox("Keep the picture's alpha##post", ref c.PostKeepAlpha);
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Puts the picture's alpha back after the effects, as your toggler group did. Leave it on.");
        var handOff = b != null && b.AddonMinor >= 128 ? (b.PostStatus >> 16) & 0xFFu : 0u;
        var handOffTaker = handOff is 1u or 3u or 4u or 5u or 6u;
        if (handOffTaker || !c.PostHandOff)
        {
            changed |= Ui.Checkbox("Hand this frame on (frame generation's UI fix)##handoff", ref c.PostHandOff);
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Hands the finished frame without the UI to frame generation "
                + "that takes it, so it doesn't smear the UI.");
        }
        ImGui.EndDisabled();
        Ui.TextDisabled(PostStatusText(c, b));
        if (handOffTaker) Ui.TextDisabled(HandOffStatusText(c, b));
        Help("Setup, once:\n1. Quit the game. In the game folder rename ReshadeEffectShaderToggler.addon64 to "
            + "ReshadeEffectShaderToggler.addon64.off.\n2. Start the game and tick \"Draw ReShade's effects before the game's "
            + "UI\".\n3. In ReShade turn off Crashpad and ReBlur and turn on Lightwarden Motion Blur right after your depth of "
            + "field.\n\nFrames with the UI hidden get ReShade's usual timing at the end of the frame.");
        Ui.Spacing();
        Ui.Heading("The game's motion");
        changed |= Ui.Checkbox("Hand the game's motion to ReShade (Lightwarden Motion Blur)##motion", ref c.PostMotion);
        if (ImGui.IsItemHovered()) Ui.Tip("The game's own motion vectors, copied for Lightwarden_MotionBlur.fx each frame (only while an effect reads them), "
            + "with the soft edges of hair moving with their core. No Crashpad needed.");
        Ui.TextDisabled(MotionStatusText(c, b));
        Ui.Spacing();
        Ui.Heading("Effects on the game's light");
        changed |= Ui.Checkbox("Draw light effects before the game's tonemap##scene", ref c.PostScene);
        if (ImGui.IsItemHovered()) Ui.Tip("ReShade effects made for it (Lightwarden Light, and the light versions of Halation and Diffusion) "
            + "run on the game's HDR light, just before the game turns it into the picture: real highlights instead of clipped ones.");
        changed |= Ui.Checkbox("Leave out bloom, diffusion and halation##glowsrest", ref c.FxGlowsRest);
        if (ImGui.IsItemHovered()) Ui.Tip("Lightwarden's three glows aren't drawn, though they stay ticked in ReShade. The quality level Very Low "
            + "uses it.\nCost: none; it saves what they cost, about 0.5 ms with all three on.");
        Ui.TextDisabled(SceneStatusText(c, b));
        Ui.TextDisabled(ToneStatusText(c, b));
        Help("Lightwarden draws the effects marked for the game's light into its HDR light buffer, in your ReShade order, "
            + "right before the game's tonemap. With Lightwarden Tonemap on, ours replaces the game's tonemap. Everything else "
            + "(depth of field, motion blur, the grade, sharpening, grain) stays on the finished picture.\nThe game's buffers must be "
            + "the screen's size. With an upscaler drawing the scene smaller inside them (DLSS Quality and the like), the add-on "
            + "1.139 tells the effects which part is the scene (Light 1.2, Bloom 2.2, Diffusion 1.3, Halation 1.3, Tonemap 1.11 "
            + "use it).\nThe first time a light effect is turned on, ReShade compiles it once (a few "
            + "seconds without effects).");
        Ui.Spacing();
        Ui.Heading("LUTs for Lightwarden Grade");
        Ui.TextDisabled("(plugin 1.116) In the Grade page's LUT browser now: the folder's PNG strips and .cube files, and the .cube slots A and B.");
        Ui.TextDisabled(LutStatusText(p, c, b));
        Ui.Spacing();
        Ui.Heading("ReShade's log");
        changed |= Ui.Checkbox("Write every detail to ReShade's log##logdetail", ref c.LogDetails);
        if (ImGui.IsItemHovered()) Ui.Tip("For reporting a problem: tick it, then send ReShade.log from the game folder. The newest lines from "
            + "before you ticked it are written too. Off, Lightwarden writes only the first minute, warnings and faults.\n"
            + "Cost: a little disk writing.");
        return changed;
    }

    private static string LutStatusText(Plugin p, Configuration c, SharedBridge? b)
    {
        var a = p.luts.Status[0];
        var bb = p.luts.Status[1];
        var mine = (a.Length > 0 ? "A: " + a : "") + (a.Length > 0 && bb.Length > 0 ? "   " : "") + (bb.Length > 0 ? "B: " + bb : "");
        if (c.LutA.Length == 0 && c.LutB.Length == 0) return "No LUT picked.";
        if (b == null || b.AddonMinor < 90) return mine + " (needs the add-on 0.90)";
        var st = b.LutStatus;
        var inGame = ((st & 2u) != 0 ? "A" : "") + ((st & 6u) == 6u ? " and " : "") + ((st & 4u) != 0 ? "B" : "");
        return mine + (inGame.Length > 0 ? $"; in ReShade: {inGame}." : "; not in ReShade yet (it binds them when its effects run).");
    }

    private static string ToneStatusText(Configuration c, SharedBridge? b)
    {
        if (!c.PostScene || b == null || b.AddonMinor < 91) return "Tonemap: the game's.";
        var st = b.ToneStatus;
        return (st & 0xFFu) switch
        {
            1 => "Tonemap: Lightwarden's (the game's skipped).",
            2 => "Tonemap: the game's for now (ReShade is compiling Lightwarden Tonemap for its target: a few seconds, once).",
            3 => "Tonemap: the game's (its tonemap draw writes more than one target, so it's left alone).",
            4 => "Tonemap: the game's (no target found).",
            5 => "Tonemap: the game's (its target isn't the light buffer's size).",
            6 => "Tonemap: the game's (its target is an sRGB texture Lightwarden can't write plainly; see ReShade.log).",
            13 => "Tonemap: the game's last frame: DLSS on the scene's light was ready, but Lightwarden's tonemap didn't draw after it (the exposure kept as with Lightwarden's).",
            _ => "Tonemap: the game's (turn on Lightwarden Tonemap in ReShade for ours).",
        };
    }

    private static string SceneStatusText(Configuration c, SharedBridge? b)
    {
        if (!c.PostScene) return "Off: effects marked for the game's light do nothing.";
        if (b == null || b.AddonMinor < 90) return "Waiting for the add-on 0.90.";
        var st = b.SceneStatus;
        uint w = b.SceneTarget & 0xFFFFu, h = b.SceneTarget >> 16, n = (st >> 8) & 0xFFu;
        return (st & 0xFFu) switch
        {
            1 => $"Drawn: {n} effect{(n == 1 ? "" : "s")} on the {w}x{h} light buffer (format {b.SceneFormat}).",
            2 => "On. The game's tonemap wasn't drawn last frame (a loading screen?).",
            3 => "Waiting: the effect toggler (REST) is loaded.",
            4 => "Waiting: no ReShade effect runtime for the game window.",
            5 => "Waiting: the game's light buffer wasn't found among the tonemap's inputs.",
            6 => "Waiting: the tonemap is drawn on another context.",
            7 => $"Not used: the light buffer ({w}x{h}) isn't the screen's size. Use DLAA or 100 % resolution.",
            8 => "Off in ReShade: its effects are turned off.",
            9 => "On. No effect for the game's light is turned on in ReShade (Lightwarden Light, or a technique ending in \"(pre-tonemap)\"; \"(light)\" in effect files from before plugin 1.144.1).",
            10 => "Waiting: couldn't make a view of the light buffer.",
            11 => "Not used: frame generation's own swap chain has a ReShade runtime (the game window's doesn't compile or draw then).",
            12 => "On. Nothing drawn last frame: ReShade is compiling the light effects for the light buffer (a few seconds, once) or loading.",
            _ => "Off.",
        };
    }

    private static string PostStatusText(Configuration c, SharedBridge? b)
    {
        if (!c.PostBeforeUi) return "Off: ReShade's effects run at the end of the frame (or wherever the effect toggler puts them).";
        if (b == null || b.AddonMinor < 89) return "Waiting for the add-on 0.89.";
        var st = b.PostStatus;
        uint w = b.PostTarget & 0xFFFFu, h = b.PostTarget >> 16, tf = b.PostFormats & 0xFFFFu, sf = b.PostFormats >> 16;
        return (st & 0xFFu) switch
        {
            1 => $"Drawn before the UI (pixel shader 0x{b.PostCrc:X8}) into the {w}x{h} screen{((st & 0x100u) != 0 ? ", its alpha kept" : "")}"
                 + ((st & 0x400u) != 0 ? ", in the game's picture before its Gamma/colour filter pass." : "."),
            2 => "On. No UI was drawn last frame, so ReShade drew its effects at the end of the frame.",
            3 => "Waiting: the effect toggler (REST) is still loaded, so it stays in charge. Quit the game and rename ReshadeEffectShaderToggler.addon64.",
            4 => "Waiting: no ReShade effect runtime for the game window.",
            5 => $"Waiting: the UI's first target isn't the screen ({w}x{h}, format {tf}; the screen's format {sf}).",
            6 => "Waiting: the UI is drawn on another context.",
            7 => "Not used: frame generation's own swap chain has a ReShade runtime that draws the effects (they'd be drawn twice).",
            8 => "At the end of the frame: the game's Gamma/colour filter pass covers the screen and its picture couldn't be used (see ReShade.log). Set Gamma to 50.",
            _ => "Off.",
        };
    }

    private static string HandOffStatusText(Configuration c, SharedBridge? b)
    {
        if (!c.PostBeforeUi || !c.PostHandOff) return "Hand-off to OptiScaler: off.";
        if (b == null || b.AddonMinor < 128) return "Hand-off to OptiScaler: needs the Lightwarden add-on 1.28.";
        var st = b.PostStatus;
        var declared = (st & (1u << 24)) != 0;
        return ((st >> 16) & 0xFFu) switch
        {
            1 => "Hand-off to OptiScaler: the frame before the UI, every frame" + (declared ? "" : " (this OptiScaler can't be told in advance: DLSS-G's UI recomposition starts with the first frame)")
                + ". What OptiScaler does with it: its menu, under Show Detected UI.",
            2 => "Hand-off to OptiScaler: no OptiScaler with the HUD-less hand-off found (it needs the Lightwarden patch, or SirenBrink's v6).",
            3 => "Hand-off to OptiScaler: it didn't take the frame. Turn on \"External HUD-less\" in its menu (Frame Generation), or ExternalHudless=true under [FrameGen] in OptiScaler.ini.",
            4 => "Hand-off to OptiScaler: nothing to hand over last frame (the effects weren't drawn before the UI, see above).",
            5 => "Hand-off to OptiScaler: Lightwarden's copy of the frame couldn't be made (see ReShade.log).",
            6 => "Hand-off to OptiScaler: not with the game's Gamma away from 50 or a colour filter on (the frame before the UI isn't the screen's yet).",
            _ => "Hand-off to OptiScaler: off.",
        };
    }

    private static string MotionStatusText(Configuration c, SharedBridge? b)
    {
        if (!c.PostMotion) return "Off.";
        if (b == null || b.AddonMinor < 89) return "Waiting for the add-on 0.89.";
        var st = b.MotionStatus;
        var readers = (st >> 8) & 0xFFu;
        if (readers == 0) return "Not needed: no loaded effect reads it (enable Lightwarden Motion Blur).";
        if ((st & 1u) == 0) return "Waiting: the game's motion pass wasn't seen (keep the game's Screen Space Ambient Occlusion on GTAO).";
        if ((st & 6u) == 6u) return $"Handed to ReShade ({readers} effect{(readers == 1 ? "" : "s")} read it).";
        if ((st & 4u) != 0) return "Bound in ReShade; not copied last frame.";
        return "Waiting for ReShade to draw its effects in the game window.";
    }

    private float rainLevel;
    private float lensRain;
    private System.Numerics.Vector3 lensCamPos;
    private float lensCamSpeed, lensCamUp;
    private bool lensCamHave;
    private bool lensCovered, lensRayBroken;
    private DateTime lensRayLast = DateTime.MinValue;
    private nint lensCamPtr;
    private int lensCamIndex = -1;
    private DateTime lensCamLast = DateTime.MinValue;
    private bool surfacesBroken;
    internal bool snowTest, snowView;
    private float snowLevel;
    private bool snowing;
    private uint snowZone = uint.MaxValue;
    private float snowZoneAge;
    private bool snowWasTest;

    internal bool wetTest, wetView;
    private float wetLevel;
    private DateTime wetLast = DateTime.MinValue;
    private int wetWeather = -1;
    private bool wetRaining;
    private float wetFilm, wetDrops;
    private AtmosBridge.WetnessReading wetGame;
    private bool wetGameHave, wetGameUsed, wetGameRaining;
    private readonly WetCourse.Trend wetTrend = new();
    internal DateTime wetDropsTestStart = DateTime.MinValue;
    private bool wetDropsTest;
    internal string WetGameStatusText()
    {
        if (!config.Enabled || !config.Wet) return "Off (wet surfaces are off).";
        if (AddonMinorNow < 131) return "Needs the ReShade add-on 1.31: Lightwarden's own timing meanwhile.";
        if (!wetGameHave) return "The add-on hasn't answered yet: Lightwarden's own timing meanwhile.";
        var g = wetGame;
        if ((g.Status & 2u) == 0) return "The add-on hasn't taken the request yet.";
        if ((g.Status & 4u) == 0) return "Looking for the game's wetness (found at the next scenery the game draws). Lightwarden's own timing meanwhile.";
        if ((g.Status & 8u) == 0)
            return "Found the game's wetness. Waiting for the game to change it (the next change of weather or of zone): Lightwarden's own "
                + "timing until then.";
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        if ((g.Status & 16u) == 0)
            return string.Format(inv, "The game's wetness reads oddly ({0:0.###}, {1:0.###}): not used, Lightwarden's own timing."
                + (PublicBuild ? "" : " A capture would show why."), g.R0, g.R1);
        return string.Format(inv, "The game's wetness now: {0:0.00}{1}. Its changes seen: {2:N0}.", g.Wet,
            wetTest || wetDropsTest ? " (a test is on: not used now)" : wetGameRaining ? ", raining" : g.Wet > 0.02f ? ", drying" : ", dry", g.Writes);
    }

    private void UpdateWet()
    {
        var now = DateTime.UtcNow;
        var dt = wetLast == DateTime.MinValue ? 0f : (float)Math.Clamp((now - wetLast).TotalSeconds, 0.0, 1.0);
        wetLast = now;
        var raining = false;
        try { raining = IsRaining(); } catch { raining = false; }
        wetRaining = raining;
        wetGameHave = config.Enabled && config.Wet && config.WetFollowGame && AddonMinorNow >= 131 && atmos.TryReadWetness(out wetGame);
        var testLevel = 0f;
        var wasTest = wetDropsTest;
        wetDropsTest = false;
        if (wetDropsTestStart != DateTime.MinValue)
        {
            var t = (float)(now - wetDropsTestStart).TotalSeconds;
            if (!(t >= 0f && t < 45f) || !config.Enabled || !config.Wet || wetTest) wetDropsTestStart = DateTime.MinValue;
            else { wetDropsTest = true; testLevel = Math.Min(1f, t / 30f); }
        }
        if (wetDropsTest && !wasTest) { wetFilm = 0f; wetDrops = 0f; }
        if (wasTest && !wetDropsTest) wetLevel = 0f;
        wetGameUsed = wetGameHave && wetGame.Sound && !wetTest && !wetDropsTest;
        if (wetGameUsed) wetGameRaining = wetTrend.Step(wetGame.Wet, dt);
        else wetTrend.Reset();
        var rainNow = wetDropsTest || (wetGameUsed ? wetGameRaining : raining);
        rainLevel = rainNow || wetTest ? Math.Min(1f, rainLevel + dt / 5f) : Math.Max(0f, rainLevel - dt / 5f);
        lensRain = (raining && !lensCovered) || wetTest ? Math.Min(1f, lensRain + dt / 3f) : Math.Max(0f, lensRain - dt / 20f);
        UpdateSnow(dt);
        if (wetTest) { wetLevel = 1f; wetFilm = 1f; wetDrops = 0f; return; }
        if (!config.Enabled || !config.Wet) { wetLevel = 0f; wetFilm = 0f; wetDrops = 0f; return; }
        wetLevel = wetDropsTest ? testLevel : wetGameUsed ? wetGame.Wet : raining ? Math.Min(1f, wetLevel + dt / 20f) : Math.Max(0f, wetLevel - dt / 150f);
        if (config.WetFirstDrops || wetDropsTest) WetCourse.Drops(wetLevel, rainNow, dt, ref wetFilm, ref wetDrops);
        else { wetFilm = wetLevel; wetDrops = 0f; }
    }

    private void UpdateSnow(float dt)
    {
        if (state == "Not logged in" || state == "Loading")
        {
            snowing = false; snowSeen = snowSeenAge = 0f;
            return;
        }
        var now = false;
        try { now = IsSnowing(); } catch { now = false; }
        snowing = now;
        if (snowSeenZone != ZoneNow) { snowSeenZone = ZoneNow; snowSeen = snowSeenAge = 0f; }
        snowSeenAge += dt;
        if (!config.SnowRoofs || !config.SnowRoofKnown || shelterBroken) snowSeen = 1f;
        else if (snowSeen > 0f || shelter.ReadyFor(ZoneNow) || snowSeenAge > 8f) snowSeen = Math.Min(1f, snowSeen + dt / 1.5f);
        if (snowTest) { snowLevel = 1f; snowWasTest = true; return; }
        if (snowWasTest) { snowWasTest = false; snowLevel = now ? 1f : 0f; }
        if (!config.Enabled || !config.Snow) { snowLevel = 0f; snowZone = uint.MaxValue; return; }
        var zone = ZoneNow;
        if (zone != snowZone) { snowZone = zone; snowZoneAge = 0f; }
        snowZoneAge += dt;
        if (snowZoneAge < 3f) { snowLevel = now ? 1f : 0f; return; }
        var st = atmos.SurfacesStatus;
        var none = config.SnowRoofs && (st & 32u) != 0 && (st & 4u) != 0 && (st & 16u) != 0 && (st & 128u) == 0;
        roofNoneFor = none ? roofNoneFor + dt : 0f;
        none = none && !(config.SnowRoofKnown && !shelterBroken && shelter.On && shelter.ReadyFor(zone));
        var noRoof = none && roofNoneFor >= 1f && roofSeenEpoch == roofEpoch && Gm(GameFeature.Roof) && !roofBroken && state != "GPose" && state != "Cutscene";
        snowLevel = now ? Math.Min(1f, snowLevel + dt / 60f) : Math.Max(0f, snowLevel - dt / (noRoof ? 15f : 300f));
    }

    private readonly float[] roofRows = new float[12];
    private bool roofOk, roofBroken;
    private uint roofZone = uint.MaxValue, roofEpoch, roofSeenEpoch = uint.MaxValue;
    private float roofNoneFor;
    private unsafe bool ReadRoofCamera()
    {
        if (!Gm(GameFeature.Roof) || !haveSnapshot || !current.HasLens) return false;
        var env = FFXIVClientStructs.FFXIV.Client.Graphics.Environment.EnvManager.Instance();
        if (env == null) return false;
        return RoofCamera.Rows(new ReadOnlySpan<float>((byte*)env + RoofCamera.EnvOffset, RoofCamera.Floats), current.CameraOrigin, roofRows);
    }

    private unsafe bool IsSnowing()
    {
        if (!Gm(GameFeature.EnvTime)) return false;
        var env = FFXIVClientStructs.FFXIV.Client.Graphics.Environment.EnvManager.Instance();
        if (env == null) return false;
        var id = WeatherNow((byte*)env);
        return id == 15 || id == 16;
    }

    private unsafe void UpdateLensCamera()
    {
        var now = DateTime.UtcNow;
        var dt = lensCamLast == DateTime.MinValue ? 0f : (float)Math.Clamp((now - lensCamLast).TotalSeconds, 0.0, 1.0);
        lensCamLast = now;
        if (!Gm(GameFeature.Camera) || state == "Not logged in" || state == "Loading") { lensCamHave = false; lensCamSpeed = 0f; lensCamUp = 0f; return; }
        var mgr = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.CameraManager.Instance();
        if (mgr == null || mgr->CameraIndex < 0 || mgr->CameraIndex >= 14) { lensCamHave = false; return; }
        var sc = mgr->CurrentCamera;
        if (sc == null) { lensCamHave = false; return; }
        if ((nint)sc != lensCamPtr || mgr->CameraIndex != lensCamIndex) { lensCamHave = false; lensCamPtr = (nint)sc; lensCamIndex = mgr->CameraIndex; }
        var pos = (System.Numerics.Vector3)sc->Position;
        var look = (System.Numerics.Vector3)sc->LookAtVector;
        var fwd = look - pos;
        var len = fwd.Length();
        if (!(len > 1e-4f) || !float.IsFinite(len)) { lensCamHave = false; return; }
        lensCamUp = Math.Clamp(fwd.Y / len, -1f, 1f);
        if (lensCamHave && dt > 0f)
        {
            var v = System.Numerics.Vector3.Distance(pos, lensCamPos) / dt;
            if (!float.IsFinite(v) || v > 40f) v = 0f;
            var a = 1f - MathF.Exp(-dt / 0.3f);
            lensCamSpeed += (v - lensCamSpeed) * a;
        }
        lensCamPos = pos;
        lensCamHave = true;
        if (wetRaining && (now - lensRayLast).TotalSeconds >= 0.25) { lensRayLast = now; lensCovered = CoveredAbove(pos); }
        else if (!wetRaining) lensCovered = false;
    }

    private unsafe bool CoveredAbove(System.Numerics.Vector3 p)
    {
        if (lensRayBroken) return false;
        try
        {
            if (FFXIVClientStructs.FFXIV.Common.Component.BGCollision.BGCollisionModule.Addresses.RaycastMaterialFilter.Value == 0) { lensRayBroken = true; return false; }
            var fw = FFXIVClientStructs.FFXIV.Client.System.Framework.Framework.Instance();
            if (fw == null || fw->BGCollisionModule == null || !float.IsFinite(p.X) || !float.IsFinite(p.Y) || !float.IsFinite(p.Z)) return false;
            return FFXIVClientStructs.FFXIV.Common.Component.BGCollision.BGCollisionModule.RaycastMaterialFilter(p + new System.Numerics.Vector3(0f, 0.1f, 0f),
                       new System.Numerics.Vector3(0f, 1f, 0f), out var hit, 80f)
                   && float.IsFinite(hit.Point.Y) && hit.Point.Y > p.Y;
        }
        catch (Exception e)
        {
            lensRayBroken = true;
            Log.Warning(e, "Lightwarden: the game's collision ray failed; the lens's raindrops don't know about roofs.");
            return false;
        }
    }

    internal static readonly string[] FogWeatherNames =
    {
        "Clear and fair", "Clouds", "Fog", "Wind and gales", "Rain and showers", "Thunder and storms", "Dust and sandstorms", "Heat",
        "Snow and blizzards", "Other (gloom, the zones' own)",
    };
    internal static int FogWeatherGroup(int id) => id switch
    {
        1 or 2 => 0, 3 => 1, 4 => 2, 5 or 6 => 3, 7 or 8 => 4, 9 or 10 => 5, 11 or 12 => 6, 13 or 14 => 7, 15 or 16 => 8, _ => 9,
    };
    private static float FogPick(float[]? a, int i, float def) => a != null && i >= 0 && i < a.Length && float.IsFinite(a[i]) ? a[i] : def;
    private static float FogSmooth(float a, float b, float x) { var t = Math.Clamp((x - a) / (b - a), 0f, 1f); return t * t * (3f - 2f * t); }
    private float fogW3Dens = 1f, fogW3Haze = 1f, fogW3Mist;
    private bool fogW3Have;
    private float fogMistBase = float.NaN;
    private float fogMistFade;
    private uint fogMistZone = uint.MaxValue;
    private bool fogMistWarned;
    private float fogMistSpeed;
    private float fogMistPrevFeet = float.NaN;
    private float fogRayGround = float.NaN;
    private DateTime fogRayLast = DateTime.MinValue;
    private float fogRayMissT, fogRayFarT;
    private bool fogRayBroken;
    private DateTime fogW3Last = DateTime.MinValue;
    private int fogW3Weather = -1;
    private float fogW3Dawn;
    private string? fogSmokeDenyText, fogSmokeAllowText;
    private uint[] fogSmokeDeny = Array.Empty<uint>(), fogSmokeAllow = Array.Empty<uint>();
    private static string fogLastDrop = "";
    private static long fogLastDropTick;
    internal static uint[] ParseCrcList(string? text)
    {
        var list = new List<uint>();
        if (string.IsNullOrWhiteSpace(text)) return list.ToArray();
        foreach (var part in text.Split(new[] { ' ', ',', ';', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var t = part.Trim();
            if (t.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) t = t[2..];
            if (uint.TryParse(t, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out var v) && v != 0 && !list.Contains(v))
                list.Add(v);
            if (list.Count == 8) break;
        }
        return list.ToArray();
    }
    private unsafe float GroundUnder(Vector3 p)
    {
        if (fogRayBroken) return float.NaN;
        try
        {
            if (FFXIVClientStructs.FFXIV.Common.Component.BGCollision.BGCollisionModule.Addresses.RaycastMaterialFilter.Value == 0)
            {
                fogRayBroken = true;
                Log.Warning("Lightwarden: the game's collision ray isn't available; the mist fades while flying.");
                return float.NaN;
            }
            var fw = FFXIVClientStructs.FFXIV.Client.System.Framework.Framework.Instance();
            if (fw == null || fw->BGCollisionModule == null || !float.IsFinite(p.X) || !float.IsFinite(p.Y) || !float.IsFinite(p.Z)) return float.NaN;
            if (FFXIVClientStructs.FFXIV.Common.Component.BGCollision.BGCollisionModule.RaycastMaterialFilter(p + new Vector3(0f, 0.5f, 0f), new Vector3(0f, -1f, 0f), out var hit, 150f)
                && float.IsFinite(hit.Point.Y) && hit.Point.Y <= p.Y + 0.6f)
                return hit.Point.Y;
            return float.NaN;
        }
        catch (Exception e)
        {
            fogRayBroken = true;
            Log.Warning(e, "Lightwarden: the game's collision ray failed; the mist fades while flying.");
            return float.NaN;
        }
    }

    /// <summary>(package 340) "How much fog there is" while Lightwarden draws the fog, else 1.</summary>
    private float FogAll => LwOn && config.Fog && !IndoorFogOff && float.IsFinite(config.FogAmount) ? Math.Clamp(config.FogAmount, 0f, 2f) : 1f;

    private unsafe AtmosBridge.FogExtra FogWeatherNow(out float hazeMul)
    {
        var c = config;
        var now = DateTime.UtcNow;
        var dt = fogW3Last == DateTime.MinValue ? 0f : (float)Math.Clamp((now - fogW3Last).TotalSeconds, 0.0, 1.0);
        fogW3Last = now;
        var x = new AtmosBridge.FogExtra
        {
            DensMul = 1f, MistHeight = 3f, NoiseSize = 30f, Drift = 1f, GameShafts = float.IsFinite(c.FogGameShafts) ? Math.Clamp(c.FogGameShafts, 0f, 1f) : 1f,
            MistGround = float.NaN,
        };
        var all = FogAll;
        hazeMul = all;
        var keepW = IndoorKeep(0);
        if (!(c.Enabled && c.Fog && c.FogWeather) || keepW <= 0f)
        {
            fogW3Have = false; fogW3Dens = 1f; fogW3Haze = 1f; fogW3Mist = 0f; fogMistFade = 0f;
            if (all != 1f) { x.Stage3 = true; x.DensMul = all; x.MistLevel = 0f; }
            return x;
        }
        var id = -1;
        var hour = -1f;
        var env = Gm(GameFeature.EnvTime) && state != "Not logged in" && state != "Loading"
            ? FFXIVClientStructs.FFXIV.Client.Graphics.Environment.EnvManager.Instance() : null;
        if (env != null)
        {
            id = WeatherNow((byte*)env);
            var t = *(float*)((byte*)env + 0x10);
            if (float.IsFinite(t) && t >= 0f) hour = t / 3600f % 24f;
        }
        fogW3Weather = id;
        var g = FogWeatherGroup(id);
        var tDens = Math.Clamp(FogPick(c.FogWeatherFog, g, 1f), 0f, 8f);
        var tHaze = Math.Clamp(FogPick(c.FogWeatherHaze, g, 1f), 0f, 10f);
        var tMist = Math.Clamp(FogPick(c.FogWeatherMist, g, 0f), 0f, 400f);
        fogW3Dawn = hour >= 0f ? FogSmooth(4f, 5.5f, hour) * (1f - FogSmooth(7f, 9f, hour)) : 0f;
        tMist = Math.Clamp(tMist + Math.Max(float.IsFinite(c.FogMorningMist) ? c.FogMorningMist : 0f, 0f) * fogW3Dawn, 0f, 400f);
        var k = fogW3Have ? 1f - MathF.Exp(-dt / 6f) : 1f;
        if (fogW3Have && WeatherRampOn && weatherRamp.To == id)
        {
            fogW3Dens = rampFogDens.Step(fogW3Dens, tDens, weatherRamp);
            fogW3Haze = rampFogHaze.Step(fogW3Haze, tHaze, weatherRamp);
            fogW3Mist = rampFogMist.Step(fogW3Mist, tMist, weatherRamp);
        }
        else
        {
            rampFogDens.Reset(); rampFogHaze.Reset(); rampFogMist.Reset();
            fogW3Dens += (tDens - fogW3Dens) * k;
            fogW3Haze += (tHaze - fogW3Haze) * k;
            fogW3Mist += (tMist - fogW3Mist) * k;
        }
        fogW3Have = true;
        var aloft = false;
        var retake = false;
        var feet = float.NaN;
        var outTau = 0.5f;
        try
        {
            var flying = Conditions[ConditionFlag.InFlight];
            var diving = Conditions[ConditionFlag.Diving];
            aloft = flying || diving;
            var zone = ZoneNow;
            if (zone != fogMistZone || state == "Loading" || state == "Not logged in")
            {
                fogMistZone = zone; fogMistBase = float.NaN; fogMistFade = 0f; fogMistSpeed = 0f; fogMistPrevFeet = float.NaN; fogRayGround = float.NaN;
                fogRayMissT = 0f; fogRayFarT = 0f; fogRayLast = DateTime.MinValue;
            }
            else
            {
                var player = Objects[0];
                if (player != null && float.IsFinite(player.Position.Y)) feet = player.Position.Y;
                var anchor = feet;
                var follow = 3f;
                if (flying && !diving && c.FogMistFlight && player != null && float.IsFinite(feet))
                {
                    if ((now - fogRayLast).TotalSeconds >= 0.1) { fogRayLast = now; fogRayGround = GroundUnder(player.Position); }
                    var gr = fogRayGround;
                    var reachF = Math.Max(3f * (float.IsFinite(c.FogMistHeight) ? Math.Clamp(c.FogMistHeight, 0.2f, 100f) : 3f), 8f);
                    fogRayMissT = float.IsFinite(gr) ? 0f : fogRayMissT + dt;
                    var far = float.IsFinite(gr) && float.IsFinite(fogMistBase) && Math.Abs(gr - fogMistBase) > reachF;
                    if (far && c.Fog && c.FogWeather && c.FogPools) { fogMistBase = gr; far = false; }
                    fogRayFarT = far ? fogRayFarT + dt : 0f;
                    var outNow = fogRayMissT > 2f || fogRayFarT > 15f;
                    if (float.IsFinite(gr) && (!float.IsFinite(fogMistBase) || ((outNow || far) && fogMistFade <= 0.02f))) { fogMistBase = gr; fogRayFarT = 0f; outNow = fogRayMissT > 2f; }
                    outTau = 1f;
                    aloft = outNow || !float.IsFinite(fogMistBase);
                    if (float.IsFinite(gr)) { fogMistSpeed = 0f; fogMistPrevFeet = float.NaN; }
                    anchor = float.NaN;
                }
                else { fogRayGround = float.NaN; fogRayMissT = 0f; fogRayFarT = 0f; }
                if (float.IsFinite(anchor))
                {
                    if (dt > 0f && float.IsFinite(fogMistPrevFeet))
                        fogMistSpeed += (Math.Min(Math.Abs(anchor - fogMistPrevFeet) / dt, 15f) - fogMistSpeed) * (1f - MathF.Exp(-dt / 0.5f));
                    fogMistPrevFeet = anchor;
                }
                if (float.IsFinite(anchor) && !aloft)
                {
                    var reach = Math.Max(3f * (float.IsFinite(c.FogMistHeight) ? Math.Clamp(c.FogMistHeight, 0.2f, 100f) : 3f), 8f) + follow * fogMistSpeed;
                    retake = float.IsFinite(fogMistBase) && Math.Abs(anchor - fogMistBase) > reach;
                    if (!float.IsFinite(fogMistBase) || fogMistFade <= 0.02f) fogMistBase = anchor;
                    else if (!retake) fogMistBase += (anchor - fogMistBase) * (1f - MathF.Exp(-dt / follow));
                }
                feet = anchor;
            }
        }
        catch (Exception e)
        {
            if (!fogMistWarned) { fogMistWarned = true; Log.Warning(e, "Lightwarden: the ground mist's level couldn't be read (shown once)."); }
        }
        var mistOut = aloft || retake || !float.IsFinite(fogMistBase);
        fogMistFade += ((mistOut ? 0f : 1f) - fogMistFade) * (1f - MathF.Exp(-dt / (mistOut ? outTau : 1.5f)));
        x.Stage3 = true;
        x.DensMul = (1f + (fogW3Dens - 1f) * keepW) * all;
        hazeMul = (1f + (fogW3Haze - 1f) * keepW) * all;
        x.Mist = float.IsFinite(fogMistBase) ? fogW3Mist * Math.Clamp(fogMistFade, 0f, 1f) * keepW * all : 0f;
        x.MistLevel = (float.IsFinite(fogMistBase) ? fogMistBase : 0f) + (float.IsFinite(c.FogMistLevel) ? Math.Clamp(c.FogMistLevel, -50f, 50f) : 0f);
        x.MistGround = float.IsFinite(fogMistBase) ? (float.IsFinite(feet) ? Math.Min(fogMistBase, feet) : fogMistBase) : float.NaN;
        x.MistHeight = float.IsFinite(c.FogMistHeight) ? Math.Clamp(c.FogMistHeight, 0.2f, 100f) : 3f;
        x.Noise = (float.IsFinite(c.FogDrift) ? Math.Clamp(c.FogDrift, 0f, 1f) : 0f) * keepW;
        x.NoiseSize = float.IsFinite(c.FogDriftSize) ? Math.Clamp(c.FogDriftSize, 2f, 500f) : 30f;
        x.Drift = float.IsFinite(c.FogDriftSpeed) ? Math.Clamp(c.FogDriftSpeed, 0f, 10f) : 1f;
        x.Wind = c.FogOwnWind ? 1 : 2;
        var a = (float.IsFinite(c.FogWindDir) ? c.FogWindDir : 0f) * MathF.PI / 180f;
        var sp = float.IsFinite(c.FogWindSpeed) ? Math.Clamp(c.FogWindSpeed, 0f, 50f) : 0f;
        x.WindX = MathF.Sin(a) * sp;
        x.WindZ = -MathF.Cos(a) * sp;
        x.HazeSun = c.FogHazeSunColour && AddonMinorNow >= LookStackAddonMinor && float.IsFinite(c.FogHazeSunColourStrength)
            ? Math.Clamp(c.FogHazeSunColourStrength, 0f, 1f) : 0f;
        x.HazeSunCompare = hazeSunCompare;
        x.SkyHue = c.FogSkyColour && AddonMinorNow >= ReflSteadyAddon && float.IsFinite(c.FogSkyColourStrength) ? Math.Clamp(c.FogSkyColourStrength, 0f, 1f) : 0f;
        x.SkyHueCompare = fogSkyColourCompare;
        x.MistFixes = AddonMinorNow >= MistSteadyAddon
            ? (c.FogMistSteady ? 1u : 0u) | (c.FogFluidAlong ? 2u : 0u) | (c.FogFloorEased ? 4u : 0u) : 0u;
        return x;
    }

    private string FogWeatherStatusText(Configuration c, AtmosBridge a)
    {
        if (!c.Enabled || !c.Fog) return "";
        var parts = new System.Collections.Generic.List<string>();
        if (c.FogWeather)
        {
            if (a.AddonMinor < 99) return "The weather's fog: needs add-on 0.99 (restart the game after installing it).";
            var g = FogWeatherGroup(fogW3Weather);
            var st = a.FogStatus3;
            var w = fogW3Weather >= 0 ? $"weather {fogW3Weather}{WeathermanNote(fogW3Weather)} ({FogWeatherNames[g]})" : "the weather unknown";
            var drift = (st & 2u) == 0 ? "no drift (no haze or mist, or Drifting at 0)"
                : (st & 4u) != 0 ? "drifting with the game's wind" : c.FogOwnWind ? "drifting with your own wind" : "drifting (the game's wind not seen this frame: the last one)";
            parts.Add((st & 1u) != 0
                ? $"Now: {w}, the game's fog x{fogW3Dens:0.00}, haze x{fogW3Haze:0.00}, ground mist {fogW3Mist:0} per km{(fogW3Dawn > 0.01f ? $" (with {c.FogMorningMist * fogW3Dawn:0} of morning mist)" : "")}; {drift}."
                : $"Now: {w}; waiting for the fog to draw.");
        }
        if (c.FogGameShafts < 0.999f)
        {
            if (a.AddonMinor < 99) parts.Add("The game's own shafts: need add-on 0.99.");
            else
            {
                var st = a.FogStatus3;
                parts.Add((st & 0x200u) != 0 ? $"The game's own sun shafts: turned down to {c.FogGameShafts * 100f:0} %."
                    : (st & 0x100u) != 0 ? "The game's own sun shafts: drawn, but Lightwarden's shafts aren't (no sun shadows this frame), so they're kept."
                    : "The game's own sun shafts: none this frame (they only show with the sun or moon in view).");
            }
        }
        return string.Join(" ", parts);
    }

    private Dalamud.Plugin.Ipc.ICallGateSubscriber<bool>? wmIsCustom;
    private Dalamud.Plugin.Ipc.ICallGateSubscriber<byte>? wmDisplayed;
    private WeathermanBridge? weatherman;
    private WeathermanBridge Wm => weatherman ??= new WeathermanBridge(
        () => (wmIsCustom ??= PluginInterface.GetIpcSubscriber<bool>(WeathermanBridge.IsCustomIpc)).InvokeFunc(),
        () => (wmDisplayed ??= PluginInterface.GetIpcSubscriber<byte>(WeathermanBridge.DisplayedIpc)).InvokeFunc(),
        readPatch: Gm(GameFeature.WeatherDrawn) ? ReadWeatherPatch : null);
    private unsafe int ReadWeatherPatch()
    {
        var at = selfTest.Live("env.weather_draw");
        return at == 0 ? WeathermanBridge.PatchUnknown : WeathermanBridge.DecodePatch(*(uint*)at);
    }
    private unsafe int WeatherNow(byte* env) => WeathermanBridge.Pick(env[0x27], Wm.Poll());
    private string WeathermanNote(int id) => weatherman != null && weatherman.Weather >= 0 && id == weatherman.Weather ? ", Weatherman's" : "";

    private unsafe bool IsRaining()
    {
        if (state == "Not logged in" || state == "Loading") return false;
        if (!Gm(GameFeature.EnvTime)) return false;
        var env = FFXIVClientStructs.FFXIV.Client.Graphics.Environment.EnvManager.Instance();
        if (env == null) return false;
        var id = WeatherNow((byte*)env);
        wetWeather = id;
        return id == 7 || id == 8 || id == 10;
    }

    internal string WetStatusText(SharedBridge? b)
    {
        var weather = wetWeather >= 0 ? $"weather {wetWeather}{WeathermanNote(wetWeather)} ({(wetRaining ? "rain" : "dry")})" : "weather unknown";
        var level = $"wet {wetLevel * 100f:0} %" + (config.WetRings && (wetLevel > 0f || rainLevel > 0f) ? $", rings {rainLevel * 100f:0} %" : "");
        if (b == null || b.ShadowStatus == 0) return $"{level}, {weather}. Add-on not detected.";
        if (b.AddonMinor < 79) return $"{level}, {weather}. Needs add-on 0.79.";
        var st = b.WetStatus;
        if ((st & 2u) != 0) return "Its shaders failed to compile: see Lightwarden-Wet-errors.txt.";
        if ((st & 4u) != 0) return "Couldn't make its states or its copies of the G-buffer (video memory?).";
        if ((st & 8u) != 0) return $"{level}, {weather}: drawn last frame" + ((st & 16u) != 0 ? " (dry: the roughness alone, one target)." : ".");
        return ((st >> 8) & 0xFu) switch
        {
            2 => $"{level}, {weather}: dry, nothing to do.",
            3 => $"{level}, {weather}: waiting (the game's G-buffer pass wasn't seen this frame).",
            4 => $"{level}, {weather}: not drawn (the game's depth or camera at its velocity pass was missing, or not the G-buffer's size).",
            1 => $"{level}, {weather}: off.",
            5 => $"{level}, {weather}: not drawn (the G-buffer's targets weren't usable).",
            6 => $"{level}, {weather}: waiting (the game's velocity pass, where it's drawn, wasn't seen).",
            7 => $"{level}, {weather}: not drawn (the game drew the scene into part of the screen: dynamic resolution is on).",
            _ => $"{level}, {weather}.",
        };
    }

    private static readonly string[] PlanarDebugViews = { "Off", "The mirror", "Half over the scene", "Its normals" };

    private static bool DrawPlanar(Plugin p, Configuration c, SharedBridge? b)
    {
        var changed = false;
        Ui.Heading("Planar reflections (prototype)");
        Help("The scene drawn a second time from a camera mirrored under the water, so the water can reflect what the screen "
            + "doesn't show: the tops of masts and cliffs above the screen, the undersides of things, what's hidden behind something "
            + "else. Where the reflections above find nothing on screen, the water takes what this mirror shows. Needs Lightwarden water "
            + "reflections.");
        Ui.TextDisabled(PlanarStatusText(c, b));
        var byRays = RaysRest(p, RaysPart.WaterMirror, true);
        changed |= Ui.Checkbox("Planar reflections##planar", ref c.Planar);
        if (ImGui.IsItemHovered()) Ui.Tip("Draws the scenery again from a mirrored camera, so large calm water also reflects what's off screen."
            + "\nCost: Varies: heavy on both the GPU and the CPU with such water in view, nothing without.");
        if (c.Planar)
        {
            changed |= Ui.Checkbox("Use in the water##planar", ref c.PlanarWater);
            if (ImGui.IsItemHovered()) Ui.Tip("Where the screen's water reflections find nothing, use what the mirror shows, lit to match the scene. Off: the mirror "
                + "is only made for the debug view.");
            if (c.PlanarWater)
            {
                ImGui.BeginDisabled(p.AddonMinorNow < PlanarFillAddonMinor);
                if (ShowRefinements)
                {
                    changed |= Ui.Checkbox("Fill the mirror's gaps##planar", ref c.PlanarFillGaps);
                    if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                        Ui.Tip("Blends the mirror's edges against its sky over a few pixels instead of a hard line.\nCost: a few reads at the mirror's edges." + (p.AddonMinorNow < PlanarFillAddonMinor ? "\nNeeds add-on 1.124." : ""));
                    Ui.SameLine();
                }
                changed |= Ui.Checkbox("Where the mirror's picture comes from##planar", ref c.PlanarWhereView);
                if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                    Ui.Tip("Debug view: the water's reflection tinted by its source (none mirror, green remembered, cyan far, blue screen, red "
                        + "sky, yellow the game's).");
                ImGui.EndDisabled();
                if (ShowRefinements)
                {
                    if (p.AddonMinorNow < ReflReviewAddonMinor) ImGui.BeginDisabled();
                    changed |= Ui.Checkbox("Smoother mirror on calm water##planarsmooth", ref c.PlanarSmooth);
                    if (p.AddonMinorNow < ReflReviewAddonMinor) ImGui.EndDisabled();
                    if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                        Ui.Tip("Smooths the half-size mirror's steps on calm water, keeping edges sharp.\nCost: a few more reads per water "
                            + "pixel.");
                }
                if (ShowRefinements)
                {
                    changed |= Ui.Checkbox("Sun and lamp light on more of the mirror##planarlightmore", ref c.PlanarLightMore);
                    if (ImGui.IsItemHovered())
                        Ui.Tip("Reflected scenery behind you and along the shore gets its sun shadows and lamp light.\nCost: Almost free, a "
                            + "little more in rain.");
                    if (c.PlanarLightMore)
                    {
                        ImGui.Indent();
                        var lmCmp = p.planarLightMoreCompare;
                        if (CompareBox("Compare (left half as before)##planarlightmore", ref lmCmp)) p.planarLightMoreCompare = lmCmp;
                        if (p.AddonMinorNow < LookStackAddonMinor) Ui.TextDisabled($"(needs the ReShade add-on 1.186; this one is {AddonVer(p.AddonMinorNow)})");
                        ImGui.Unindent();
                    }
                }
                if (c.PlanarFillGaps)
                {
                    ImGui.Indent();
                    ImGui.BeginDisabled(p.AddonMinorNow < PlanarMemAddonMinor);
                    changed |= Ui.Checkbox("Remember scenery that's out of view##planar", ref c.PlanarMemory);
                    if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                        Ui.Tip("Keeps the mirror's picture from the last few seconds, so a cliff that leaves the screen stays in its reflection.\nCost: Almost free (an estimate)." + (p.AddonMinorNow < PlanarMemAddonMinor ? "\nNeeds add-on 1.125." : ""));
                    if (c.PlanarMemory)
                    {
                        ImGui.SetNextItemWidth(160);
                        var maxS = p.AddonMinorNow >= FarMemAddonMinor ? 60 : 15;
                        if (Ui.SliderInt("For how long (s)##planarmem", ref c.PlanarMemorySeconds, 1, maxS))
                        {
                            if (c.PlanarMemorySeconds > 10 && maxS == 60) c.PlanarMemorySeconds = (int)Math.Round(c.PlanarMemorySeconds / 10.0) * 10;
                            changed = true;
                        }
                        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                            Ui.Tip("How long a point is kept after the game last drew it. Longer covers slower turns but shows changes late. Same cost at "
                                + "any length.");
                        if (ShowRefinements)
                        {
                            ImGui.BeginDisabled(p.AddonMinorNow < Dec20FixAddon);
                            changed |= Ui.Checkbox("Keep it through resolution changes##planarmemsize", ref c.PlanarMemoryResize);
                            ImGui.EndDisabled();
                            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                                Ui.Tip("With dynamic resolution the render size changes often, and each change emptied this memory. "
                                    + "This keeps it.\nCost: None.");
                        }
                        if (ShowRefinements)
                        {
                            changed |= Ui.Checkbox("Remember more##planarmemmore", ref c.PlanarMemoryMore);
                            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                                Ui.Tip("Keeps more of the scenery in the water as you tilt down. Something that moved away may linger in the "
                                    + "reflection.\nCost: Almost free.");
                            if (c.PlanarMemoryMore)
                            {
                                ImGui.Indent();
                                var mmCmp = p.planarMemMoreCompare;
                                if (CompareBox("Compare (left half as before)##planarmemmore", ref mmCmp)) p.planarMemMoreCompare = mmCmp;
                                if (p.AddonMinorNow < LookStackAddonMinor) Ui.TextDisabled($"(needs the ReShade add-on 1.186; this one is {AddonVer(p.AddonMinorNow)})");
                                ImGui.Unindent();
                            }
                        }
                    }
                    ImGui.EndDisabled();
                    ImGui.BeginDisabled(p.AddonMinorNow < FarMemAddonMinor || !(c.WaterSky && c.WaterSkyMemory));
                    changed |= Ui.Checkbox("Remember far scenery##farmem", ref c.FarMemory);
                    if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                        Ui.Tip("Mountains and islands beyond about 80 m are remembered by direction after they leave the screen, so the water keeps reflecting them.\nCost: Almost free (an estimate)." + (p.AddonMinorNow < FarMemAddonMinor ? "\nNeeds add-on 1.126." : ""));
                    ImGui.EndDisabled();
                    ImGui.Unindent();
                }
            }
            if (c.PlanarWater)
            {
                Ui.SameLine();
                if (Ui.Exp(c.PlanarFirst))
                {
                    changed |= Ui.Checkbox("Mirror first (experimental)##planar", ref c.PlanarFirst);
                    if (ImGui.IsItemHovered()) Ui.Tip("The water takes the mirror first and the screen search only where the mirror shows nothing. Compare on calm water.");
                }
            }
            if (c.PlanarWater)
            {
                changed |= Ui.Checkbox("Sky in the mirror##planar", ref c.PlanarSky);
                if (ImGui.IsItemHovered()) Ui.Tip("The game's sky (colour, stars, moon, clouds) drawn into the mirror, so the far water reflects it cleanly.\nCost: Almost "
                    + "free.");
            }
            if (c.PlanarWater)
            {
                if (Ui.Exp(c.PlanarGlows))
                {
                    changed |= Ui.Checkbox("Glows in the mirror (experimental)##planar", ref c.PlanarGlows);
                    if (ImGui.IsItemHovered()) Ui.Tip("Glows seen on screen (lanterns, fires) are remembered and drawn into the mirror, so their reflections stay when they "
                        + "leave the screen.");
                }
            }
            changed |= DrawPlanarMirror(p, c);
            if (p.atmos.TryReadMirror(out var mh) && (mh.Status & 256u) != 0)
            {
                if (ShowRefinements)
                {
                    changed |= Ui.Checkbox("Keep the mirror on one water##planar", ref c.PlanarHoldPlane);
                    if (ImGui.IsItemHovered()) Ui.Tip("With two waters at different heights in view, the mirror stays on one until another covers clearly more, so neither "
                        + "flickers. No cost.");
                }
            }
            changed |= Ui.SliderFloat("Only for water this wide (m)##planar", ref c.PlanarMinSize, 0f, 60f, "%.0f");
            if (ImGui.IsItemHovered()) Ui.Tip("The mirror only for water at least this wide on screen; fountains and puddles keep screen reflections and save the "
                + "mirror's cost. 0 any size.");
            if (p.AddonMinorNow >= 195 && p.atmos.TryReadMirror(out var ms2))
            {
                var size = (ms2.Status >> 10) & 31u;
                Ui.TextDisabled(c.PlanarMinSize <= 0f ? $"The water in view: {size}{(size >= 31u ? "+" : "")} m across."
                    : (ms2.Status & 32768u) != 0 ? $"The water in view: {size} m across: screen-space reflections (the mirror needs {c.PlanarMinSize:0} m)."
                    : $"The water in view: {size}{(size >= 31u ? "+" : "")} m across.");
            }
            if (true)
            {
                changed |= Ui.Checkbox("Full resolution##planar", ref c.PlanarFull);
                if (ImGui.IsItemHovered()) Ui.Tip("The mirror at full resolution: sharper edges, four times the pixels and about 180 MB of video memory.");
            }
            var dv = Math.Clamp(c.PlanarDebug, 0, PlanarDebugViews.Length - 1);
            ImGui.SetNextItemWidth(220);
            if (Ui.BeginCombo("Debug view##planar", PlanarDebugViews[dv]))
            {
                for (var i = 0; i < PlanarDebugViews.Length; i++)
                    if (ImGui.Selectable(PlanarDebugViews[i], i == dv)) { c.PlanarDebug = i; changed = true; }
                ImGui.EndCombo();
            }
            if (ImGui.IsItemHovered()) Ui.Tip("Test views of the mirror itself: lit from above, half over the picture, or its normals.");
        }
        RaysEnd(byRays);
        return changed;
    }

    private static bool DrawPlanarMirror(Plugin p, Configuration c)
    {
        var changed = false;
        changed |= Ui.Checkbox("Cull the mirror's redraws##planar", ref c.PlanarCull);
        if (ImGui.IsItemHovered()) Ui.Tip("Skips redrawing scenery the mirror can't see (outside its view or under the water); the reflection is the same. Saves part of its CPU time.");
        if (c.PlanarCull)
        {
            Ui.TextDisabled(MirrorCullStatusText(c, p.atmos));
            ImGui.Indent();
            changed |= Ui.Checkbox("Also outside the water's part of the screen##planar", ref c.PlanarCullRect);
            if (ImGui.IsItemHovered()) Ui.Tip("Also skips what would show only where the screen has no water, while the camera stands still. Saves more; lighting may "
                + "shift slightly.");
            changed |= Ui.Checkbox("Also what is tiny in the mirror##planar", ref c.PlanarCullTiny);
            if (ImGui.IsItemHovered()) Ui.Tip("Also skips scenery under about 1.5 pixels across in the mirror.");
            ImGui.Unindent();
        }
        if (ShowRetired)
        {
        changed |= Ui.Checkbox("Reflect what the camera doesn't see (prototype)##planar", ref c.PlanarRemember);
        if (ImGui.IsItemHovered()) Ui.Tip("Places scenery from the sun's shadow pass into the mirror, so things behind or above you can reflect too. A prototype.");
        if (c.PlanarRemember)
        {
            Ui.TextDisabled(MirrorRememberStatusText(c, p.atmos));
            ImGui.Indent();
            changed |= Ui.Checkbox("Only count it (don't draw)##planar", ref c.PlanarRememberCount);
            if (ImGui.IsItemHovered()) Ui.Tip("Places and counts what the sun's shadows draw that the camera didn't (the numbers above), "
                + "without drawing anything into the mirror: to see what it would find, and its cost alone.");
            changed |= Ui.Checkbox("Also what the game left out in front of the camera##planar", ref c.PlanarRememberFront);
            if (ImGui.IsItemHovered()) Ui.Tip("Also draws scenery the game left out in front of the camera (far or hidden).");
            changed |= Ui.Checkbox("Tint it in the planar debug view##planar", ref c.PlanarRememberTint);
            if (ImGui.IsItemHovered()) Ui.Tip("In the planar debug view, the scenery drawn this way is tinted magenta, to check where it sits.");
            ImGui.Unindent();
        }
        }
        return changed;
    }

    private static string MirrorRememberStatusText(Configuration c, AtmosBridge a)
    {
        if (!c.PlanarWater) return "Needs \"Use in the water\".";
        if (!a.TryReadMirror(out var r)) return "Needs add-on 1.21 (restart the game after installing it).";
        if ((r.RStatus & 1u) == 0) return "Starting...";
        if ((r.RStatus & 2u) == 0) return "Not this frame (the mirror isn't drawn).";
        var same = r.Check48 & 0xFFFFu; var diff = r.Check48 >> 16;
        var s = $"Last frame: the sun's shadows placed {r.Placed} pieces of scenery; the camera drew {r.Matched} of them, {r.Missing} it didn't";
        var inAll = r.InView & 0xFFFFu; var inOut = r.InView >> 16; var kAll = r.InViewKind & 0xFFFFu; var kOut = r.InViewKind >> 16;
        s += (r.RStatus & 4u) != 0 ? $" ({inAll} in the mirror's view: {inOut} outside the camera's view, {inAll - inOut} in front of it; with a look "
            + $"drawn this frame {kOut} and {kAll - kOut})" : "";
        s += $". Of the missing: {r.WithKind} with a look this frame, {r.LibOnly} only from earlier, {r.Without} never seen. ";
        s += (r.RStatus & 16u) != 0 ? $"Drawn into the mirror: {r.Drawn} ({r.RDraws & 0xFFFFu} draws)." : "Counting only.";
        s += $" Library: {r.LibKinds} looks, {r.LibKb} KB. {r.RCpuUs / 1000f:0.00} ms of CPU.";
        if ((r.RDraws >> 16) > 0) s += $" {r.RDraws >> 16} looks left out (their settings changed after the camera drew them, or couldn't be kept).";
        if (c.PlanarRememberTint && (r.RStatus & 32u) == 0 && (r.RStatus & 16u) != 0) s += " The tint's shader isn't available.";
        if (diff > 0) s += $" Check: {diff} of {same + diff} entries differ from the camera's.";
        if (r.Varied > 0) s += $" Check: {r.Varied} looks drawn with other settings in one frame.";
        if (r.Unplaced > 0) s += $" {r.Unplaced} shadow draws not read.";
        if ((r.RStatus & 8u) != 0) s += " Its memory for the shadows' data was full.";
        return s;
    }

    private static string MirrorCullStatusText(Configuration c, AtmosBridge a)
    {
        if (!a.TryReadMirror(out var r)) return "Needs add-on 1.21 (restart the game after installing it).";
        if (!(c.Enabled && c.ReflWater && c.Planar)) return "Needs Lightwarden's water reflections and the planar mirror on.";
        if ((r.Status & 2u) == 0) return "Starting... (the add-on takes the option at its next frame)";
        var miss = r.PlaneMisses > 0 ? $" The water's height moved past the margin {r.PlaneMisses} times (see ReShade.log)." : "";
        if ((r.Status & 4u) != 0)
            return $"Last frame: {r.Culled} of the game's draws left out ({r.Under} under the water, {r.Outside} outside the mirror"
                + (c.PlanarCullRect ? $", {r.Rect} outside the water{((r.Status & 64u) != 0 ? "" : " (not narrowed: the camera moved)")}" : "")
                + (c.PlanarCullTiny ? $", {Math.Max((long)r.Culled - r.Under - r.Outside - r.Rect, 0)} tiny" : "")
                + $"), {r.Redrawn} redrawn, {r.CpuUs / 1000f:0.00} ms of CPU; {r.Tested} tested, {r.Untested} not yet. Meshes measured: {r.MeshesReady}"
                + (r.MeshesPending > 0 ? $" ({r.MeshesPending} being read)" : "") + "." + miss;
        if ((r.Status & 8u) != 0) return "Waiting for the camera (it is read from the next frame on)." + miss;
        if ((r.Status & 16u) != 0) return "Waiting: the water's height isn't steady yet." + miss;
        if ((r.Status & 32u) != 0) return "Not now: the mirror has no view (the camera at or under the water)." + miss;
        return "Not testing this frame (the mirror isn't drawn)." + miss;
    }

    private static string PlanarStatusText(Configuration c, SharedBridge? b)
    {
        if (b == null || b.ShadowStatus == 0) return "Add-on not detected.";
        if (!c.Planar) return "Off.";
        if (!(c.ReflWater && c.Enabled)) return "Needs Lightwarden water reflections.";
        var st = b.PlanarStatus;
        if ((st & 2u) != 0) return "Its shaders failed to compile: see Lightwarden-Planar-errors.txt.";
        if ((st & 4u) != 0) return "Couldn't make its buffers or textures.";
        static string Skip(uint w) => w switch
        {
            1 => "no Direct3D 11.1",
            2 => "shader bindings unknown",
            3 => "another context",
            4 => "no camera constants",
            5 => "a geometry or tessellation stage",
            6 => "data the game rewrites, likely characters' bones",
            7 => "the copies' memory full",
            8 => "over 6000 draws",
            9 => "masked by the stencil, which the mirror doesn't have",
            _ => "",
        };
        if ((st & 32u) != 0)
        {
            var s = $"Active: {b.PlanarItems} of the game's draws redrawn into the mirror";
            if (b.PlanarSkipped > 0) s += $", {b.PlanarSkipped} left out ({Skip((st >> 12) & 0xFu)})";
            s += $"; {b.PlanarUs / 1000f:0.00} ms of CPU. Water at {b.PlanarHeight:0.0} m, {b.PlanarShare * 100f:0} % of the screen";
            var lamps = (st & 524288u) != 0 ? " and the game's lamps" : "";
            s += (st & 128u) != 0
                ? ((st & 131072u) != 0 ? $"; used in the water, its light with the sun's shadows{lamps}."
                    : (st & 262144u) != 0 ? "; used in the water (its sun shadows and lamps unavailable: see Lightwarden-Planar-errors.txt)."
                    : $"; used in the water, its light with no sun shadows this frame{lamps} (no sun, or Lightwarden's soft-shadow shader didn't replace the game's shadow mask; see the soft shadows' status).")
                : (st & (1u << 22)) != 0 ? "; not used in the water: an AMD Radeon RX 9000 has no water pass for now (its driver crashes building it)."
                : (st & 65536u) != 0 ? "; not used in the water: its part of the reflection shaders failed to compile (the rest works); see Lightwarden-Reflections-errors.txt."
                : (c.PlanarWater ? "; not used in the water this frame." : ".");
            if ((st & 1048576u) != 0) s += " The sky is drawn into it.";
            if (c.PlanarGlows) s += (st & 2097152u) != 0 ? " Glows are drawn into it." : (PublicBuild ? " No glows drawn into it this frame (none seen yet)." : " No glows drawn into it this frame (none seen yet, or see planar.txt in a capture).");
            return s;
        }
        return ((st >> 8) & 0xFu) switch
        {
            2 => "Waiting: no water in view (the mirror starts once water covers 0.2 % of the screen and stays on down to 0.05 %), or the camera at or under the water.",
            3 => "Waiting: the game's G-buffer pass wasn't seen.",
            4 => "Failed: see ReShade.log.",
            5 => "Not available: the GPU driver has no Direct3D 11.1 constant buffer offsets.",
            6 => "Waiting: the water's height isn't measured yet (Lightwarden water reflections must be drawing water).",
            7 => "Waiting: no camera.",
            _ => "Waiting.",
        };
    }

    private static string FogStatusText(Configuration c, AtmosBridge a)
    {
        if (!c.Enabled) return "Lightwarden is off.";
        if (!c.Fog) return "";
        if (a.AddonMinor < 95) return "Needs add-on 0.95 (restart the game after installing it).";
        var st = a.FogStatus;
        if ((st & 1u) == 0) return "Starting...";
        if ((st & 4u) != 0) return "The fog's shaders failed to compile (Lightwarden-Fog-errors.txt in " + LwData.ShownOrGame + "): the game's fog is used.";
        if ((st & 16u) != 0) return "The fog's volume couldn't be created at this quality (out of video memory?): try a lower quality.";
        var size = a.FogSize;
        uint w = size & 0x3FFu, h = (size >> 10) & 0x3FFu, d = (size >> 20) & 0x3FFu;
        var cas = (st >> 16) & 0xFFu;
        if ((st & 8u) != 0)
            return (cas == 0
                ? $"In use: a {w} x {h} x {d} volume, the lamps only (no sun shadows this frame){((st & 32u) != 0 ? "; the game's own volume passes skipped" : "")}."
                : $"In use: a {w} x {h} x {d} volume, {cas} sun cascade(s){((st & 32u) != 0 ? "; the game's own volume passes skipped" : "")}.")
                + FogMemoryText(a);
        if (((st >> 24) & 0xFFu) == 0) return "Waiting for the game's fog pass (indoors there may be none).";
        return ((st >> 8) & 0xFFu) switch
        {
            2u => "The fog's shaders failed (see ReShade.log): the game's fog is used.",
            3u => "The fog pass drawn at another size (dynamic resolution?): the game's fog is used.",
            4u => "The fog pass drawn somewhere Lightwarden doesn't handle: the game's fog is used.",
            5u => "Waiting for the game's ambient pass this frame (the fog's camera comes from it).",
            6u => c.FogLamps
                ? "No sun shadows this frame (indoors there are none; Shadow Softening must be Weak or Strong, not Strongest), and no lamps to draw instead: the game's fog is used."
                : "No sun shadows this frame (indoors there are none; Shadow Softening must be Weak or Strong, not Strongest): the game's fog is used.",
            7u => "The fog pass's settings couldn't be read: the game's fog is used.",
            9u => "The fog's volume couldn't be created: the game's fog is used.",
            _ => "Waiting.",
        };
    }

    private static string FogMemoryText(AtmosBridge a)
    {
        var fs = a.FogFixStatus;
        if ((fs & 1u) == 0) return "";
        var n = a.FogFixStatus2 >> 18;
        var text = "";
        if (n > 0)
        {
            text = $" Its memory was dropped {n}{(n >= 0x3FFFu ? "+" : "")} time(s)";
            if (fogLastDrop.Length > 0) text += $" (last: {fogLastDrop}, {Math.Max(0L, (Environment.TickCount64 - fogLastDropTick) / 1000)} s ago)";
            text += " at cuts in cutscenes and GPose, new zones, loading screens and time jumps (big camera jumps, caught on the GPU, aren't counted).";
        }
        if ((fs & 2048u) != 0) text += " The steadier memory's shader is missing (an older dev override of Lightwarden-Fog.hlsl?): its memory is blended as in 1.17.";
        return text;
    }

    private static string LampFogStatusText(Configuration c, AtmosBridge a)
    {
        if (!c.Enabled || !c.Fog || !c.FogLamps) return "";
        if (a.AddonMinor < 97) return "Lamps: need add-on 0.97 (restart the game after installing it).";
        var st = a.LampStatus;
        var n = st & 0x1FFu;
        var shadowed = (st >> 9) & 0x1FFu;
        var atlases = (st >> 18) & 7u;
        var fx = (st >> 24) & 0x7Fu;
        var more = (st & (1u << 21)) != 0 ? " (more than 256: the rest left out)" : "";
        if ((fx & 1u) != 0 && n == 0)
            return "Lamps: none lit this frame; the lamps' pass runs for the glows.";
        if ((fx & 1u) != 0)
        {
            var fs = a.FogFixStatus;
            var lampsOnly = (fx & 32u) != 0 ? "; no sun shadows this frame, lamps only" : "";
            if ((fs & 1u) != 0 && c.FogLampShadows && c.FogLampBake)
            {
                if ((fs & 128u) == 0)
                    return $"Lamps: {n} lighting the fog{more}, {shadowed} with their scenery shadows ({atlases} shadow atlas(es)){lampsOnly}. The lamp bake "
                        + "isn't in use for them (Lamp shadows' \"Baked shadows for every lamp\" off, no lamp here baked yet, these lamps not matched to "
                        + "their bake (farther than its reach, or the game's lamp constants out of reach), or an older dev override of Lightwarden-Fog.hlsl).";
                var f2 = a.FogFixStatus2;
                var baked = f2 & 0x1FFu;
                var bakedNoMap = Math.Min((f2 >> 9) & 0x1FFu, baked);
                var byMap = shadowed > baked - bakedNoMap ? shadowed - (baked - bakedNoMap) : 0u;
                var none = n > byMap + baked ? n - byMap - baked : 0u;
                return $"Lamps: {n} lighting the fog{more}: {byMap} shadowed by the game's maps, {baked} by the lamp bake, {none} unshadowed{lampsOnly}.";
            }
            return $"Lamps: {n} lighting the fog{more}, {shadowed} with their scenery shadows ({atlases} shadow atlas(es)){lampsOnly}.";
        }
        if ((fx & 4u) != 0) return "Lamps: the fog pass's blending isn't the game's usual here, so the lamps' light is left out.";
        if ((fx & 64u) != 0) return "Lamps: the fog pass isn't drawn the game's usual way here (more than one instance), so the lamps' light is left out.";
        if ((fx & 2u) != 0) return "Lamps: this frame's exposure wasn't found (the game's ambient pass), so the lamps' light is left out.";
        if ((fx & 8u) != 0) return "Lamps: the copy of the scene couldn't be made, so the lamps' light is left out.";
        if ((fx & 16u) != 0) return "Lamps: their volume couldn't be created at this quality (out of video memory?): try a lower quality.";
        if (n == 0) return "Lamps: none lit this frame (the game lights its lamps at night and indoors).";
        return $"Lamps: {n} this frame, waiting for the fog pass.";
    }

    private static string FogSpellStatusText(Plugin p, Configuration c, AtmosBridge a)
    {
        if (!c.Enabled || !c.Fog || !c.FogSpellLight) return "";
        if (!c.FogLamps) return "Spells' light: needs \"Lamps light the fog\".";
        if (!p.AddonSpells) return "Spells' light: needs the ReShade add-on 1.113.1 (restart the game after installing it).";
        var st = a.FogFixStatus;
        if ((st & (1u << 14)) != 0) return "Spells' light: its shaders, buffers or targets couldn't be made (see ReShade.log): off.";
        var text = (st & (1u << 13)) != 0 ? "Spells' light: on, caught from last frame's glowing effects."
            : "Spells' light: on, nothing caught last frame (no glowing effect drawn, or the fog's lamps' light not drawn).";
        if (p.AddonSpells3)
        {
            var gs = a.GlowStatus;
            var n = (gs >> 19) & 31u;
            var q = (gs >> 24) & 255u;
            var top = q == 0 ? 0f : MathF.Pow(2f, (q - 128f) / 16f);
            text += n == 31 ? " Lights from them: not read lately." : $" Lights from them: {n} (of 16 at most), the brightest {top:0.###} at 1 m"
                + (p.spellTestUntilMs > Environment.TickCount64 ? " (the test light among them: about 5)." : " (a large spell: 0.06-0.09).");
            var ec = a.EmCounts;
            if ((ec & (1u << 30)) != 0)
                text += $" Caught: {ec & 1023u} glowing effect draw(s) a frame; of their lit pixels {(ec >> 10) & 127u}% left out as the map's placed "
                    + $"effects, {(ec >> 17) & 127u}% as nearer than 1.5 m; {(ec >> 24) & 15u}{(((ec >> 24) & 15u) == 15 ? "+" : "")} patch(es) left out as "
                    + "spread in depth" + ((ec & (1u << 29)) != 0 ? "; all of them dimmed by the cap together" : (ec & (1u << 28)) != 0 ? "; one or more dimmed by its cap" : "")
                    + ".";
        }
        if (c.FogSpellPush) text += !c.FogFluid ? " Pushes: the mist's fluid is off." : (st & (1u << 15)) != 0 ? " Pushes: on." : " Pushes: waiting for the fluid's steps.";
        var spheres = p.bridge != null ? (p.bridge.SceneryFxCounts >> 20) & 0xFFu : 0u;
        if (p.sceneryFx.Broken || spheres == 0) text += " No placed effects of the map known here: their glows (braziers, fountains) count as spells too.";
        return text;
    }

    private static string GlowFogStatusText(Configuration c, AtmosBridge a)
    {
        if (!c.Enabled || !c.Fog || !c.FogLamps || !c.FogGlows) return "";
        var st = a.GlowStatus;
        if ((st & 32u) == 0) return "Glows: needs add-on 0.99.3 (restart the game after installing it).";
        if ((st & 16u) != 0) return "Glows: their shader is missing or failed (see ReShade.log): lamps only.";
        if ((st & 8u) != 0) return $"Glows: lighting the fog (the 32 brightest of the GI's {(st >> 8) & 0x3FFu} cells).";
        if ((st & 1u) == 0) return "Glows: waiting for the fog pass (see the fog's line).";
        if ((st & 2u) == 0) return "Glows: the GI's light from effects and glowing surfaces didn't run this frame (GI pages: the GI on, with \"Light from "
            + "effects\" or \"Light from glowing surfaces\" above 0).";
        return "Glows: waiting for the fog pass with the lamps' light (see the lamps' line).";
    }

    private static string FogTransparentsStatusText(Configuration c, AtmosBridge a)
    {
        if (!c.Enabled || !c.Fog || !c.FogTransparents) return "";
        var st = a.FogStatus3;
        if ((st & (1u << 23)) == 0) return "Hair edges and sheer cloth: need add-on 0.99.8 (restart the game after installing it).";
        if ((st & (1u << 22)) != 0) return "Hair edges and sheer cloth: Lightwarden's fix-up for them failed (see ReShade.log): they keep the game's fog.";
        if ((st & (1u << 16)) == 0) return "Hair edges and sheer cloth: starting...";
        if ((st & (1u << 17)) == 0) return "Hair edges and sheer cloth: waiting for Lightwarden's fog to draw (see the fog's line; not with a debug view).";
        var n = (st >> 24) & 0xFFu;
        var semi = (st & (1u << 18)) != 0;
        var plane = (st & (1u << 19)) != 0;
        var text = semi && plane ? $"Hair edges and sheer cloth: {n} draw(s) in Lightwarden's fog, and the sea of clouds."
            : semi ? $"Hair edges and sheer cloth: {n} draw(s) in Lightwarden's fog."
            : plane ? "Hair edges and sheer cloth: none this frame; the sea of clouds in Lightwarden's fog."
            : "Hair edges and sheer cloth: none drawn this frame (they show on characters, birds and sheer gear).";
        if ((st & (1u << 20)) != 0) text += " Some kept the game's fog (their distance wasn't found).";
        if ((st & (1u << 21)) != 0) text += " Some are drawn in a way Lightwarden leaves alone (they keep the game's fog).";
        return text;
    }

    private static string GearPolishStatusText(AtmosBridge a, Configuration c)
    {
        var st = a.GearReflStatus;
        if ((st & 128u) == 0) return "Polish and shine: need add-on 1.2 (restart the game after installing it).";
        var text = "";
        if (c.GearPolish > 0f)
        {
            text = (st & 32u) != 0 ? "Polish: on." : (st & 64u) != 0
                ? "Polish: waiting for the game's material table (it's read at the material pass, after the first frame)."
                : "Polish: not drawn this frame (no G-buffer pass, or the wet surfaces' pass couldn't run; see Diagnostics).";
            if ((st & 2048u) == 0) text += " Older gear: needs add-on 1.3.";
            else if ((st & 512u) != 0) text += " Older gear too.";
            else if ((st & 1024u) != 0) text += " Older gear: needs \"Characters' gear reflects the screen\" (that measures its metal).";
        }
        if (c.HairPolish > 0f)
            text += (text.Length > 0 ? " " : "") + ((st & 2048u) == 0 ? "Hair polish: needs add-on 1.3 (restart the game after installing it)."
                : (st & 256u) == 0 ? ((st & 64u) != 0 ? "Hair polish: waiting for the game's material table."
                    : "Hair polish: not drawn this frame (no G-buffer pass, or the wet surfaces' pass couldn't run; see Diagnostics).")
                : (st & 4096u) != 0 ? "Hair polish: on, the soft edges too." : "Hair polish: on (no soft edges of hair drawn this frame).");
        if (c.ReflGear && c.Refl && c.GearShine > 1f) text += (text.Length > 0 ? " " : "") + $"Shine: x{c.GearShine:0.00} on gear's reflections.";
        return text;
    }

    private static string OlderMetalStatusText(AtmosBridge a)
    {
        var st = a.GearReflStatus;
        if ((st & 65536u) == 0) return "Older gear's metal: needs add-on 1.4 (restart the game after installing it).";
        return (st & 32768u) != 0 ? "Older gear's metal: on."
            : "Older gear's metal: not traced last frame (no gear processed: no character on screen, or the reflections didn't run; see Diagnostics).";
    }

    private static string OlderMetalLitStatusText(AtmosBridge a, Configuration c)
    {
        var st = a.GearReflStatus;
        if ((st & 524288u) == 0) return "Sun highlight, bare metal and sharp reflections: need add-on 1.6 (restart the game after installing it).";
        var text = "";
        if (c.OlderMetalSun)
            text += (st & 131072u) != 0 ? "Sun highlight: on."
                : (st & 1048576u) != 0 ? "Sun highlight: the sun pass's shadow couldn't be drawn (ReShade.log says why)."
                : "Sun highlight: not given last frame (no older gear's metal on screen, or no sun pass).";
        if (c.OlderMetalBare)
            text += (text.Length > 0 ? " " : "") + ((st & 262144u) != 0 ? "Bare metal: on."
                : (st & 2097152u) != 0 ? "Bare metal: its target couldn't be made (out of video memory?)."
                : "Bare metal: not drawn last frame (no older gear's metal on screen).");
        if (c.OlderMetalSharp)
            text += (text.Length > 0 ? " " : "") + ((st & 8388608u) == 0 ? "Sharp reflections: need add-on 1.6 (restart the game after installing it)."
                : (st & 4194304u) != 0 ? "Sharp reflections: on."
                : (st & 16777216u) != 0 ? "Sharp reflections: the game's reflection couldn't be sharpened (ReShade.log says more); Lightwarden's are sharp."
                : "Sharp reflections: the game's reflection not sharpened last frame (no older gear on screen, or its blur is already sharp).");
        if (c.OlderMetalLamps)
            text += (text.Length > 0 ? " " : "") + ((st & 134217728u) == 0 ? "Lamp highlights: need add-on 1.18 (restart the game after installing it)."
                : (st & 33554432u) != 0 ? "Lamp highlights: on."
                : (st & 536870912u) != 0 ? "Lamp highlights: a target or shader couldn't be made (ReShade.log says more)."
                : (st & 268435456u) != 0 ? "Lamp highlights: not given last frame (lamp shadows' compare or visibility view, or a lamp couldn't be drawn again: ReShade.log says why)."
                : "Lamp highlights: not given last frame (no older gear's metal on screen, or no lamp highlight on it).");
        if (c.OlderMetalCamera)
            text += (text.Length > 0 ? " " : "") + ((st & 134217728u) == 0 ? "Camera light highlight: needs add-on 1.18 (restart the game after installing it)."
                : (st & 67108864u) != 0 ? "Camera light highlight: on."
                : (st & 1073741824u) != 0 ? "Camera light highlight: a target or shader couldn't be made (ReShade.log says more)."
                : "Camera light highlight: not given last frame (no older gear's metal on screen).");
        return text;
    }

    private static string GearMetalViewStatusText(AtmosBridge a)
    {
        var st = a.GearReflStatus;
        if ((st & 16384u) == 0) return "Test view: needs add-on 1.3.1 (restart the game after installing it).";
        return (st & 8192u) != 0 ? "Test view: on. Magenta: older gear's metal as measured; cyan: newer gear's."
            : "Test view: not drawn last frame (no gear processed: no character on screen, or the reflections didn't run; see Diagnostics).";
    }

    private static string GearReflStatusText(AtmosBridge a)
    {
        var st = a.GearReflStatus;
        var cn = a.GearReflCounts;
        if ((st & 8u) == 0) return "Gear: needs add-on 1.0 (restart the game after installing it).";
        if ((st & 4u) != 0) return "Gear: its texture couldn't be made (see ReShade.log): gear keeps the game's reflections.";
        if ((st & 1u) == 0) return "Gear: starting...";
        var n = cn & 0xFFFFu;
        var us = cn >> 16;
        var text = (st & 2u) != 0
            ? $"Gear: {n} gear draw(s) processed for their reflections last frame, {us / 1000.0:0.00} ms of CPU."
            : "Gear: none drawn this frame (no characters in view, or Lightwarden's reflections waiting).";
        if ((st & 16u) != 0) text += " Some were drawn in a way Lightwarden leaves alone: they keep the game's reflections.";
        return text;
    }

    private static string FogEffectsStatusText(Configuration c, AtmosBridge a)
    {
        if (!c.Enabled || !c.Fog || !c.FogEffects) return "";
        var st = a.FxFogStatus;
        var cn = a.FxFogCounts;
        if ((st & 16u) == 0) return "Smoke, mist and spray: need add-on 0.99.9.6 (restart the game after installing it).";
        if ((st & 8u) != 0) return "Smoke, mist and spray: Lightwarden's fix-up for them failed (see ReShade.log): they keep the game's fog.";
        if ((st & 1u) == 0) return "Smoke, mist and spray: starting...";
        if ((st & 2u) == 0) return "Smoke, mist and spray: waiting for Lightwarden's fog to draw (see the fog's line; not with a debug view).";
        var n = cn & 0xFFFu;
        var runs = (cn >> 12) & 0xFFu;
        var us = cn >> 20;
        var text = (st & 4u) != 0
            ? $"Smoke, mist and spray: {n} effect draw(s) in Lightwarden's fog ({runs} run(s)), {us / 1000.0:0.00} ms of CPU"
            : "Smoke, mist and spray: none that fog themselves this frame";
        if ((st & 128u) != 0) text += " (shared with Lightwarden DoF's effects' depth)";
        text += ".";
        if ((st & 32u) != 0) text += " Some couldn't be read (their fog constants): they keep the game's fog.";
        if ((st & 64u) != 0) text += " Some are drawn in a way Lightwarden leaves alone (they keep the game's fog).";
        if (c.FogEffectsLit)
        {
            if ((st & 1024u) == 0) text += " Lit by the fog's light: needs add-on 0.99.9.7 (restart the game after installing it).";
            else if ((st & 512u) != 0) text += c.FogLamps ? " Lit by the fog's light." : " Lit by the fog's light: shade only (\"Lamps light the fog\" is off).";
        }
        return text;
    }

    internal const uint WaterNoTilesAddonMinor = 30938;
    internal const uint FogAfterAddonMinor = 156;
    internal const uint FogRollAddonMinor = 157;
    private static string FogThinStatusText(Plugin p, Configuration c, AtmosBridge a)
    {
        if (!c.Enabled || !c.Fog || !c.FogEffects || !c.FogThinSkip || !(c.FogGlowFade || c.FogDustFog)) return "";
        if (p.AddonMinorNow < FogRollAddonMinor) return $"Thin fog: needs the ReShade add-on 1.57 (this one is 1.{p.AddonMinorNow % 100:00}): the fix-ups are always made.";
        var st = a.Fog157Status;
        if ((st & 1u) == 0 || (st & 2u) == 0) return "Thin fog: waiting for the add-on to take it up.";
        var op = a.Fog157Opacity;
        if ((st & 8u) != 0 || !(op >= 0f)) return "Thin fog: no reading of the fog yet (Lightwarden's fog not drawn?): the fix-ups are made.";
        var pct = $"{op * 100f:0.0} % at 150 m";
        return (st & 4u) != 0
            ? $"Thin fog: skipping the glows' and dust's extra draws now (our fog {pct}, under {c.FogThinBelow:0.#} %); {a.Fog157Skips} frame(s) skipped so far."
            : $"Thin fog: the fix-ups are made (our fog {pct}, not under {c.FogThinBelow:0.#} %).";
    }
    private static string FogRollStatusText(Plugin p, Configuration c, AtmosBridge a)
    {
        if (!c.Enabled || !c.Fog || !c.FogWeather || !(c.FogRolling || c.FogPools)) return "";
        if (p.AddonMinorNow < FogRollAddonMinor) return $"Rolling mist, low ground: need the ReShade add-on 1.57 (this one is 1.{p.AddonMinorNow % 100:00}).";
        var st = a.Fog157Status;
        if ((st & 1u) == 0) return "Rolling mist, low ground: waiting for the add-on to take them up.";
        if ((st & 512u) != 0) return "Rolling mist, low ground: their shader failed (see ReShade.log, Lightwarden-Fog-errors.txt): the mist as before.";
        var parts = new List<string>();
        if (c.FogRolling) parts.Add((st & 32u) != 0 ? "rolling mist drawn" : "rolling mist: not drawn last frame (no mist now, or Lightwarden's fog not drawn)");
        if (c.FogPools)
        {
            if ((st & 1024u) != 0) parts.Add("low ground: its ground map couldn't be made (video memory?)");
            else parts.Add((st & 128u) != 0
                ? $"low ground drawn ({((st & 256u) != 0 ? $"water at {a.Fog157WaterH:0.0} m" : "no water height known: \"Planar reflections\" finds it")})"
                : "low ground: not drawn last frame (no mist now, or Lightwarden's fog not drawn)");
        }
        var m = a.Fog157March;
        var work = (m >> 16) != 0 ? $" The march: {m >> 16} steps a column, each {m & 0xFFu} more noise lookups and {(m >> 8) & 0xFFu} more texture reads." : "";
        return "Mist: " + string.Join("; ", parts) + "." + work;
    }
    private static string SceneryFxStatusText(Plugin p, Configuration c)
    {
        if (!c.Enabled) return "";
        var list = p.sceneryFx.Line();
        if (!c.Fog || !c.FogEffects) return "Waterfalls and fountains: needs Lightwarden's fog and \"Smoke, mist and spray\" on. " + list;
        if (p.AddonMinorNow < SceneryFxAddonMinor) return $"Waterfalls and fountains: needs the ReShade add-on 1.76 (this one is 1.{p.AddonMinorNow % 100:00}). " + list;
        if (p.bridge == null) return list;
        var st = p.bridge.SceneryFxStatus;
        var cn = p.bridge.SceneryFxCounts;
        if ((st & 1u) == 0) return "Waterfalls and fountains: waiting for the add-on to take it up. " + list;
        if (p.sceneryFx.Spheres.Count == 0) return list + " Nothing to light here.";
        if ((st & 32u) == 0) return list + " None of their kind drawn last frame (no unlit see-through effect, or Lightwarden's fog not drawn).";
        var light = (st & 16u) != 0 ? " (the light buffer wasn't the screen's size: lit by the fog's light only)" : (st & 4u) == 0 ? " (no light buffer seen)" : "";
        return list + $" Last frame: {cn & 0xFFFu} unlit see-through draw(s) taken, {(cn >> 12) & 0xFFu} pass(es) lit them where they're inside one{light}.";
    }
    private string? fogGlowNeverText;
    private uint[] fogGlowNever = Array.Empty<uint>();
    private static string FogGlowStatusText(Plugin p, Configuration c, AtmosBridge a)
    {
        if (!c.Enabled || !c.Fog || !c.FogEffects || !c.FogGlowFade) return "";
        if (p.AddonMinorNow < FogAfterAddonMinor) return $"Glows: needs the ReShade add-on 1.56 (this one is 1.{p.AddonMinorNow % 100:00}): they keep the game's look.";
        var fs = a.FogAfterStatus;
        if ((fs & 1u) == 0) return "Glows: waiting for the add-on to take it up.";
        if ((fs & 128u) != 0) return "Glows: a dev copy of Lightwarden-Fog.hlsl next to the game is from before 1.56 (it has no glows): they keep the game's look.";
        if ((fs & 8u) != 0) return "Glows: their two pictures couldn't be made (out of video memory?): they keep the game's look.";
        if (c.FogGlowStrength <= 0f) return "Glows: strength 0, so they keep the game's look.";
        var never = (fs & 64u) != 0 ? " Some on your \"Never fade\" list were in view and kept." : "";
        if ((fs & 4u) == 0) return "Glows: none faded this frame (none in view, or Lightwarden's fog not drawn: see the lines above)." + never;
        var cn = a.FogGlowCounts;
        var crcs = new List<string>();
        for (var i = 0; i < 4; ++i) { var k = a.FogGlowCrc(i); if (k != 0) crcs.Add(k.ToString("X8", System.Globalization.CultureInfo.InvariantCulture)); }
        return $"Glows: {cn & 0xFFFu} draw(s) faded in {(cn >> 12) & 0xFFu} group(s), {(cn >> 20) / 1000.0:0.00} ms of CPU; their shaders "
            + $"{(crcs.Count > 0 ? string.Join(" ", crcs) : "-")}.{never}";
    }
    private static string FogDustStatusText(Plugin p, Configuration c, AtmosBridge a)
    {
        if (!c.Enabled || !c.Fog || !c.FogEffects || !c.FogDustFog) return "";
        if (p.AddonMinorNow < FogAfterAddonMinor) return $"Dust in the fog: needs the ReShade add-on 1.56 (this one is 1.{p.AddonMinorNow % 100:00}).";
        var fs = a.FogAfterStatus;
        if ((fs & 1u) == 0) return "Dust in the fog: waiting for the add-on to take it up.";
        if ((fs & 128u) != 0) return "Dust in the fog: a dev copy of Lightwarden-Fog.hlsl next to the game is from before 1.56: off.";
        if ((a.FogFixStatus & 512u) != 0) return "Dust in the fog: its two pictures couldn't be made (out of video memory?): it keeps the game's look.";
        if ((fs & 32u) == 0) return "Dust in the fog: none this frame (none in view, or Lightwarden's fog not drawn: see the lines above).";
        var cn = a.FogDustCounts;
        var own = (cn >> 24) & 0xFFu;
        return $"Dust in the fog: {cn & 0xFFFu} draw(s) given the fog, {(cn >> 12) & 0xFFFu} of them also lit." +
               (own > 0 ? $" {own} a character's own (a mount, spell or aura): left unlit." : "");
    }
    private static string FogSelfStatusText(Plugin p, Configuration c, AtmosBridge a)
    {
        if (!c.Enabled || !c.Fog || !c.FogEffects || !c.FogEffectsLit || !c.FogSmokeSelf) return "";
        if (p.AddonMinorNow < SmokeSelfAddonMinor) return $"Smoke shading itself: needs the ReShade add-on 1.158 (this one is {AddonVer(p.AddonMinorNow)}).";
        var fs = a.FogAfterStatus;
        if ((fs & 256u) == 0) return "Smoke shading itself: waiting for the add-on to take it up.";
        if ((fs & 1024u) != 0) return "Smoke shading itself: a dev copy of Lightwarden-Fog.hlsl next to the game is from before 1.158: off.";
        if ((fs & 512u) == 0) return "Smoke shading itself: none this frame (no lit smoke in view, or Lightwarden's fog not drawn: see the lines above).";
        return "Smoke shading itself: drawn this frame.";
    }

    private static string FogSmokeStatusText(Configuration c, AtmosBridge a)
    {
        if (!c.Enabled || !c.Fog || !c.FogEffects || !c.FogEffectsLit || !c.FogSmokeLit) return "";
        var fs = a.FogFixStatus;
        if ((fs & 1u) == 0) return "Unfogged smoke: needs add-on 1.18 (restart the game after installing it).";
        if ((fs & 512u) != 0) return "Unfogged smoke: its two pictures couldn't be made (out of video memory?): it keeps the game's look.";
        if ((fs & 256u) == 0) return "Unfogged smoke: none lit this frame (none in view, or Lightwarden's fog or the smoke above not drawn: see the lines above).";
        var cn = a.FogSmokeCounts;
        var n = cn & 0xFFFu;
        var groups = (cn >> 12) & 0xFFu;
        var us = cn >> 20;
        var crcs = new List<string>();
        for (var i = 0; i < 4; ++i) { var k = a.FogSmokeCrc(i); if (k != 0) crcs.Add(k.ToString("X8", System.Globalization.CultureInfo.InvariantCulture)); }
        return $"Unfogged smoke: {n} draw(s) lit in {groups} group(s), {us / 1000.0:0.00} ms of CPU; their shaders {(crcs.Count > 0 ? string.Join(" ", crcs) : "-")}"
            + $"{((fs & 1024u) != 0 ? " (tinted magenta: the test view)" : "")}.";
    }

    private static string PrecipStatusText(Configuration c, AtmosBridge a)
    {
        if (!c.Enabled || !c.Fog || !c.FogPrecip) return "";
        var st = a.PrecipStatus;
        var cn = a.PrecipCounts;
        if ((st & 8u) == 0) return "Rain and snow: need add-on 1.1 (restart the game after installing it).";
        if ((st & 4u) != 0) return "Rain and snow: Lightwarden's shaders for them failed (see ReShade.log, Lightwarden-Precip-errors.txt): they keep the game's colour.";
        if ((st & 1u) == 0) return "Rain and snow: starting...";
        if (!(c.FogPrecipLamps > 0f) && !(c.FogPrecipShade > 0f)) return "Rain and snow: both amounts are 0 (the game's colour).";
        if ((st & 16u) == 0) return "Rain and snow: waiting for Lightwarden's fog to draw (see the fog's line; not with a debug view; nothing to add without the fog's lamps or the sun's shadows).";
        var n = cn & 0xFFFFu;
        var us = cn >> 16;
        string text;
        if ((st & 2u) != 0)
        {
            var kinds = (st & 64u) != 0 && (st & 128u) != 0 ? "rain and snow" : (st & 128u) != 0 ? "snow" : "rain";
            text = $"Rain and snow: {n} draw(s) of {kinds} lit by the fog's light, {us / 1000.0:0.00} ms of CPU.";
        }
        else text = "Rain and snow: none drawn this frame (no rain or snow here).";
        if ((st & 32u) == 0) text += c.FogLamps ? " Shade only (no lamps' light this frame)." : " Shade only (\"Lamps light the fog\" is off).";
        if ((st & 256u) != 0) text += " Some drawn into another picture keep the game's colour.";
        return text;
    }

    private static string CameraStatusText(Plugin p, Configuration c)
    {
        if (!c.Enabled) return "Lightwarden is off.";
        if (!c.Camera) return "Off: each effect uses its own settings.";
        if (p.cameraBroken) return "Stopped after an error (see the Dalamud log): the effects' own settings until Lightwarden reloads.";
        if (p.atmos.AddonMinor < 96) return "Needs add-on 0.96 (restart the game after installing it).";
        var r = p.cameraRig;
        var ctx = r.Context == 2 ? "GPose" : r.Context == 1 ? "a cutscene" : "gameplay";
        var mode = r.Mode switch { 1u => "Auto", 2u => "Cinema", 3u => "Manual", _ => "off (the effects' own settings)" };
        var text = $"Now: {ctx}, {mode}.";
        if (r.Mode == 0u) return text;
        var have = p.atmos.TryReadCamera(out var rd);
        var toneDrawn = p.bridge != null && (p.bridge.ToneStatus & 0xFFu) is 1u or 13u;
        var lightOn = have && (rd.Status & 8u) != 0 && p.bridge != null && (p.bridge.SceneStatus & 0xFFu) == 1u;
        if (!toneDrawn && lightOn)
            text += " Exposure: through Lightwarden Light, on the game's tonemap (its eye adaptation keeps metering, so Manual can't hold the "
                + "exposure and the meter shows the settings alone; Lightwarden Tonemap gives the camera its own metering).";
        else if (!toneDrawn)
            text += " Its exposure needs Lightwarden Light or Lightwarden Tonemap on in ReShade, with \"Effects on the game's light\" on (ReShade page); "
                + "the aperture, shutter and noise work without them.";
        else if (have && (rd.Status & 16u) != 0) text += " Lightwarden_Tonemap.fx is older than 1.1: update the effects for the camera's exposure and meter.";
        else if (have && (rd.Status & 2u) == 0) text += " Looking for Lightwarden Tonemap's meter...";
        if (have && (rd.Status & 8u) != 0 && MathF.Abs(rd.LightEv) > 0.005f) text += $" Lightwarden Light's exposure trim: {rd.LightEv:+0.00;-0.00} EV.";
        return text;
    }

    private static uint NoiseFlags(Configuration c)
    {
        if (!c.Enabled || !c.BetterNoise) return 0u;
        return 1u | (c.BetterNoiseCompare ? 2u : 0u) | (c.BetterNoiseByHand ? 4u | (((uint)c.BetterNoisePasses & 0xFFFFu) << 8) : 0u);
    }

    private static string NoiseStatusText(Configuration c, SharedBridge? b)
    {
        if (b == null) return "";
        if (!c.Enabled) return "Lightwarden is off.";
        if (!c.BetterNoise) return "Off.";
        var st = b.NoiseStatus;
        if ((st & (1u << 18)) == 0)
            return b.AddonMinor < 119 ? "Needs add-on 1.19 (restart the game after installing it)." : "Waiting for the add-on.";
        if ((st & (1u << 17)) != 0) return "The noise textures couldn't be made (see ReShade.log): every pass keeps today's noise.";
        var used = "";
        for (var i = 0; i < NoiseShortNames.Length; i++) if ((st & (1u << i)) != 0) used += (used.Length > 0 ? ", " : "") + NoiseShortNames[i];
        if (used.Length == 0) return "On, but none of its passes ran last frame (they're off, or not drawn here).";
        var packs = ((st & 1u) != 0 ? 1 : 0) + ((st & 16u) != 0 ? 1 : 0) + ((st & 14u) != 0 ? 1 : 0);
        return "In use last frame: " + used + ((st & (1u << 16)) != 0 && packs > 0 ? $" ({2 * packs} MB of video memory)." : ".");
    }
    private static readonly string[] NoiseShortNames = { "fog", "reflections", "AO", "GI", "glow light", "sun rays" };

    private static string SoftShadowRaysStatusText(Configuration c, SharedBridge? b)
    {
        if (b == null || !c.SoftShadows) return "";
        var st = b.ShadowStatus2;
        var parts = new List<string>();
        if (c.SoftShadowRays)
        {
            var charaNote = (st & 16u) != 0 && (st & 8u) == 0 ? " (Not on the close-up character map: its ray shader failed; see ReShade.log.)" : "";
            parts.Add((st & 8u) != 0 ? ((st & 16u) != 0 ? "Rays: the ray shaders failed (the filter is used; see ReShade.log)."
                                                         : "Rays: the world's ray shader failed (the filter is used there; see ReShade.log).")
                : (st & 2u) != 0 ? "Rays: in use." + charaNote
                : (st & 1u) != 0 ? "Rays: ready, waiting for the sun's shadow passes." + charaNote
                : (st & 16u) != 0 ? "Rays: the character map's ray shader failed (see ReShade.log)."
                : "Rays: needs add-on 0.93 (restart the game after installing it).");
        }
        if (c.MicroShadows)
            parts.Add((st & 4u) != 0 ? "Micro-shadowing: in use." : c.Ao ? "Micro-shadowing: waiting for Lightwarden's AO this frame." : "Micro-shadowing: needs Lightwarden's AO on.");
        return string.Join(" ", parts);
    }

    private static string SoftShadowStatusText(SharedBridge? b)
    {
        if (b == null) return "Shared memory not available.";
        return b.ShadowStatus switch
        {
            0 => "Add-on not detected. Copy Lightwarden.addon64 next to ffxiv_dx11.exe.",
            1 => "Waiting: the game's Weak/Strong shadow shader hasn't loaded yet. Set Shadow Softening to Weak or Strong.",
            2 => $"Ready ({b.ShadowReplaced} game shader(s) replaced), but not drawing now: Shadow Softening is on Strongest, or there's no sun shadow on screen.",
            3 => $"Active: {b.ShadowDraws} shadow pass(es) per frame ({b.ShadowReplaced} game shader(s) replaced).",
            4 => "The soft shadow shader failed to compile. See Lightwarden-SoftShadows-errors.txt.",
            5 => "The game's shadow shader has changed (game update?). Soft shadows are off until Lightwarden is updated.",
            var x => $"Unknown ({x})",
        };
    }

    private static string AddonStatusText(uint status) => status switch
    {
        0 => "Not detected. Is Lightwarden.addon64 next to ffxiv_dx11.exe, and is ReShade the add-on version?",
        1 => "Running, but no game-driven depth of field found. Is Lightwarden_DoF.fx installed and its technique on?",
        2 => "The depth of field effect is found, but not in its game-driven focus mode.",
        3 => "Ready.",
        _ => $"Unknown ({status})",
    };

    private sealed partial class BridgeWindow : Window
    {
        private readonly Plugin owner;

        public BridgeWindow(Plugin plugin) : base("Lightwarden###Lightwarden")
        {
            owner = plugin;
            Size = new Vector2(620, 720);
            SizeCondition = ImGuiCond.FirstUseEver;
        }

        public override void Draw()
        {
            var p = owner;
            if (!p.loaded) { Ui.TextUnformatted("Lightwarden is loading."); return; }
            var c = p.config;
            var sweeping = p.SweepRunning;
            if (sweeping) { DrawSweepBanner(p); ImGui.BeginDisabled(); }
            var changed = Ui.Checkbox("Enable Lightwarden", ref c.Enabled);
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                Ui.Tip("Turns all of Lightwarden's lighting, shadows, reflections, fog and water on or off.\nCost: Heavy: everything Lightwarden adds.");
            Ui.SameLine();
            var addon = p.bridge?.AddonStatus ?? 0;
            Ui.TextDisabled(addon == 3 ? "   ReShade link: ready" : addon == 0 ? "   ReShade link: add-on not detected" : "   ReShade link: see Diagnostics");
            if (c.GpuMeter && addon == 3 && (p.bridge?.AddonMinor ?? 0) >= 61)
            {
                var total = p.bridge!.ProfTotal;
                if (total >= 0f && float.IsFinite(total))
                {
                    Ui.SameLine();
                    Ui.TextDisabled($"   GPU: {total:0.00} ms a frame");
                    if (ImGui.IsItemHovered()) Ui.Tip("The GPU time Lightwarden's features take per frame (with the game draws it puts its own "
                        + "shaders into). Each feature's share is in Diagnostics."
                        + (p.rtMaster && p.AddonMinorNow >= Plugin.RtMeterAddon ? " Path tracing is in it; frame generation isn't." : "")
                        );
                }
            }
            if (c.CpuMeter && addon == 3 && (p.bridge?.AddonMinor ?? 0) >= 70 && (p.bridge!.CpuStatus & 64u) != 0)
            {
                var cpuMs = p.bridge.CpuMs;
                if (cpuMs >= 0f && float.IsFinite(cpuMs))
                {
                    Ui.SameLine();
                    Ui.TextDisabled($"   CPU: {cpuMs:0.00} ms a frame");
                    if (ImGui.IsItemHovered()) Ui.Tip("The time the game's threads spend in Lightwarden's own code per frame (the frame, the "
                        + "GPU's and threads' load and each handler's share are in Diagnostics).");
                }
            }
            changed |= DrawGameOwn(p, c);
            var minor = p.bridge?.AddonMinor ?? 0;
            p.homeSpoke = p.HomeTop(p.AddonMinorNow);
            DrawGetAll(p, true);
            if (p.homeSpoke) { }
            else if (addon != 0 && minor < RequiredAddonMinor)
                WarnText((minor > 0 ? $"The ReShade add-on is {AddonVer(minor)}" : "The ReShade add-on is older than 0.38")
                    + $"; this plugin needs {AddonVer(RequiredAddonMinor)}. "
                    + "Until you copy the new Lightwarden.addon64 next to the game (and restart it), the add-on ignores these settings.");
            else if (addon != 0 && minor < MadeForAddon)
            {
                WarnText($"This plugin was made for the ReShade add-on {AddonVer(MadeForAddon)}"
                    + (minor >= FullVersionFrom ? $" (yours is {AddonVer(minor)})" : " (yours is older)")
                    + $". Please download add-on {AddonVer(MadeForAddon)} from the GitHub releases and copy Lightwarden.addon64 next to "
                    + "the game (with the game closed), or you may be missing fixes and features.");
                if (Ui.SmallButton("Open the GitHub releases##addonold"))
                {
                    try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName = "https://github.com/hbyunjoe/FFXIV-Lightwarden/releases", UseShellExecute = true }); }
                    catch (Exception ex) { Plugin.Log.Warning(ex, "Lightwarden: the releases page couldn't be opened."); }
                }
            }
            p.DrawInstallWarnings();
            DrawPresetWriteWarning(p);
            var tests = p.TestsOnText();
            if (tests.Length > 0)
            {
                if (Ui.SmallButton("Clear tests")) p.ClearTests();
                if (ImGui.IsItemHovered()) Ui.Tip("Turns every test and debug view listed here off. The light tests (Lighting page, What lights "
                    + "this place) are never saved; the others are saved settings of their tabs.");
                Ui.SameLine();
                ImGui.PushTextWrapPos(0f);
                Ui.TextUnformatted("Tests on: " + tests + ".");
                ImGui.PopTextWrapPos();
            }

            DrawPresetBar(p, c);
            ShowCompares = c.ShowCompareSwitches;
            Ui.ShowExp = c.ShowExperimental; Ui.Kept = c.UiKept ??= new();
            Ui.Page = "";
            Ui.SeekTick();
            changed |= DrawSearch(p, c);
            if (!c.ShowAllSettings) { Ui.At("Simple", ""); changed |= PageGuard.Draw("Simple", () => DrawSimplePage(p, c)); }
            else if (ImGui.BeginTabBar("LightwardenTabs"))
            {
                foreach (var top in TopTabs)
                {
                    if (!ImGui.BeginTabItem(top, Ui.TabFlags(top, ""))) continue;
                    if (top == "Simple")
                    {
                        Ui.At("Simple", "");
                        changed |= PageGuard.Draw("Simple", () => DrawSimplePage(p, c));
                        ImGui.EndTabItem();
                        continue;
                    }
                    if (!TopBarIds.ContainsKey(top))
                    {
                        var one = Array.Find(Pages, pg => pg.Top == top)!;
                        Ui.At(top, "");
                        changed |= PageGuard.Draw(top, () => one.Draw(p, c));
                        ImGui.EndTabItem();
                        continue;
                    }
                    if (ImGui.BeginTabBar(TopBarIds[top], ImGuiTabBarFlags.FittingPolicyScroll))
                    {
                        foreach (var pg in Pages)
                        {
                            if (pg.Top != top) continue;
                            if (pg.Paged)
                            {
                                if (!PageBegin(pg.Sub, pg.Page, Ui.TabFlags(top, pg.Sub))) continue;
                                Ui.At(top, pg.Sub);
                                ImGui.PushItemWidth(220f);
                                changed |= PageGuard.Draw(top + " > " + pg.Sub, () => pg.Draw(p, c));
                                ImGui.PopItemWidth();
                                changed |= PageEnd(c);
                            }
                            else if (ImGui.BeginTabItem(pg.Sub, Ui.TabFlags(top, pg.Sub)))
                            {
                                Ui.At(top, pg.Sub);
                                changed |= PageGuard.Draw(top + " > " + pg.Sub, () => pg.Draw(p, c));
                                ImGui.EndTabItem();
                            }
                        }
                        ImGui.EndTabBar();
                    }
                    ImGui.EndTabItem();
                }
                ImGui.EndTabBar();
            }
            Ui.At("", "");
            if (!ReferenceEquals(c.UiKept, Ui.Kept)) { c.UiKept = Ui.Kept; changed = true; }
            DrawSearchIndex(p, c);
            if (sweeping) ImGui.EndDisabled();
            if (changed && p.SweepRunning) p.StopSweep("you changed a setting");
            if (changed) p.MarkConfigChanged();
            p.windowItemActive = ImGui.IsAnyItemActive();
            p.windowDrawTick = Environment.TickCount64;
        }

        public override void OnClose()
        {
            if (owner.configDirty) owner.SaveConfigNow();
        }

        private static bool DrawDepthOfField(Plugin p, Configuration c)
        {
            var changed = false;
            if (c.Enabled && c.Camera)
                Ui.TextDisabled("Lightwarden's camera is on (Camera page): Lightwarden DoF's f-number comes from it (Cinema: the autofocus's f-stops "
                    + "below; Manual: its aperture; Auto: its own, or none).");
            if (Ui.Pg("dof"))
            {
                Ui.Heading("Cutscenes");
                changed |= Ui.Checkbox("Hide the game's own blur while ReShade does the blur##cut", ref c.HideInCutscenes);
                changed |= Ui.Checkbox("Find the speaking character (for 'Focus on Speaker' in ReShade)", ref c.FindSpeaker);
                ImGui.BeginDisabled(!c.FindSpeaker);
                changed |= Ui.Checkbox("Focus on the speaker's eyes (from the skeleton)", ref c.EyeFocus);
                ImGui.EndDisabled();
                if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                    Ui.Tip("The eye nearer the camera, read from the face's bones; without eyes, the head bone. Off: an estimate from the character's height.");
                Ui.Heading("GPose");
                changed |= Ui.Checkbox("Use GPose's depth of field focus in ReShade", ref c.BridgeGpose);
                ImGui.BeginDisabled(!c.BridgeGpose);
                changed |= Ui.Checkbox("Hide the game's own blur while ReShade does the blur##gpose", ref c.HideInGpose);
                ImGui.EndDisabled();
                Ui.TextWrapped("In GPose, turn on the game's depth of field and move its focus as usual. With it off, your own ReShade focus settings count.");
                Ui.TextDisabled(c.GposeFocus != 0
                    ? "Camera page, \"Focus in GPose\": Lightwarden is choosing the focus in GPose (a point or a distance), in place of both."
                    : "Or choose the focus yourself on the Camera page (\"Focus in GPose\": click a point on the picture, or set a distance).");
                Ui.Heading("Effects (Lightwarden_DoF.fx)");
                changed |= Ui.Checkbox("Effects keep their own depth##fxdepth", ref c.DofEffectsDepth);
                if (ImGui.IsItemHovered())
                    Ui.Tip("Lightwarden DoF blurs each effect (spells, glows) by its own distance, not by what's behind it. Needs Lightwarden DoF.");
                var fxNote = FxDepthStatusText(p, c);
                if (fxNote.Length > 0)
                {
                    ImGui.PushTextWrapPos(0f);
                    Ui.TextDisabled(fxNote);
                    ImGui.PopTextWrapPos();
                }
                DrawFxDofSection(p);
                Ui.Separator();
                Ui.TextUnformatted($"State: {p.state}   Sending: {(p.publishedMode == ModeCutscene ? "cutscene" : p.publishedMode == ModeGpose ? "GPose" : "nothing (autofocus)")}");
                if (p.haveSnapshot)
                {
                    var s = p.current;
                    Ui.TextUnformatted($"Game DoF on: {(s.DofOn ? "yes" : "no")}   Cutscene uses DoF: {(p.authored ? "yes" : "no")}");
                    Ui.TextUnformatted($"Focus: {s.P.FocusDistance:0.00}   f-number: {s.P.FNumber:0.00}   Foreground blur: {s.P.NearBlurRate:0.##}");
                    Ui.TextUnformatted(s.HasLens
                        ? $"Camera: FoV {s.FoV * 180f / MathF.PI:0.0} deg   aspect {s.AspectRatio:0.00}   near plane {s.NearPlane:0.000}"
                        : "Camera: not readable");
                }
                if (p.speakerBroken)
                    Ui.TextUnformatted("Speaker: finding the speaker stopped after an error (see the Dalamud log); it comes back when Lightwarden reloads.");
                else Ui.TextUnformatted(p.speaker.Name.Length == 0
                    ? "Speaker: none"
                    : p.speaker.Found
                        ? $"Speaker: {p.speaker.Name} at screen {p.speaker.ScreenUv.X:0.00}, {p.speaker.ScreenUv.Y:0.00} (height {p.speaker.Height:0.00}, distance {p.speaker.ViewDepth:0.00})"
                        : $"Speaker: {p.speaker.Name} (not on screen)");
                if (p.speaker.Name.Length > 0)
                    Ui.TextUnformatted($"  lookup: {p.speaker.Matches} match(es), {p.speaker.Hidden} hidden, {p.speaker.OffScreen} off screen; last point {p.speaker.LastUv.X:0.00}, {p.speaker.LastUv.Y:0.00}, height {p.speaker.LastHeight:0.00}");
                if (p.speaker.Found)
                    Ui.TextUnformatted($"  aimed at: {(p.speaker.PointSource == EyeFinder.Source.Eyes ? "the nearer eye" : p.speaker.PointSource == EyeFinder.Source.HeadBone ? "the head bone (no eye bones)" : "the height estimate")}"
                        + (p.speaker.EyeMisses > 0 ? $"; skeleton unreadable for {p.speaker.EyeMisses}" : ""));
                Ui.TextUnformatted($"Camera cuts detected: {p.cutCounter}" + (c.CutSwingsNotCuts ? $" (frames of fast swings and zooms taken as camera moves: {p.cutDetector.Swings})" : ""));
                changed |= Ui.Checkbox("Fast swings and zooms aren't cuts", ref c.CutSwingsNotCuts);
                if (ImGui.IsItemHovered())
                    Ui.Tip("A frame that jumps like a cut but carries on the camera's motion is a move, not a cut. Cuts drive the autofocus, "
                        + "motion blur and exposure.");
                Ui.Separator();
            }
            if (Ui.Pg("af"))
            {
                Ui.Heading("Autofocus (for Lightwarden_DoF.fx, cutscenes)");
                if (p.afBroken) WarnText("The autofocus stopped after an error (see the Dalamud log); it comes back when Lightwarden reloads.");
                changed |= Ui.Checkbox("Pick the subject and the f-stop like a focus puller", ref c.Autofocus);
                if (ImGui.IsItemHovered())
                    Ui.Tip("Faces in frame by size, facing and placement; the speaker; the listener in an over-the-shoulder shot; the cutscene's own focus as a hint.\n"
                        + "Racks with an S-curve, jumps at cuts. Used by Lightwarden_DoF.fx.");
                ImGui.BeginDisabled(!c.Autofocus);
                ImGui.SetNextItemWidth(220); changed |= Ui.SliderFloat("f-stop: close-ups", ref c.AfFClose, 1.0f, 8f, "f/%.1f");
                ImGui.SetNextItemWidth(220); changed |= Ui.SliderFloat("f-stop: medium shots", ref c.AfFMedium, 1.0f, 11f, "f/%.1f");
                ImGui.SetNextItemWidth(220); changed |= Ui.SliderFloat("f-stop: full shots", ref c.AfFFull, 1.0f, 16f, "f/%.1f");
                ImGui.SetNextItemWidth(220); changed |= Ui.SliderFloat("f-stop: wide shots", ref c.AfFWide, 1.0f, 22f, "f/%.1f");
                ImGui.SetNextItemWidth(220); changed |= Ui.SliderFloat("Stop down to hold two faces, at most", ref c.AfFHoldTwo, 0f, 16f, c.AfFHoldTwo < 0.5f ? "never" : "f/%.1f");
                ImGui.SetNextItemWidth(220); changed |= Ui.SliderFloat("Rack time", ref c.AfRackSeconds, 0.2f, 3f, "%.1f s");
                changed |= Ui.Checkbox("Over the shoulder: focus on the listener", ref c.AfListener);
                changed |= Ui.Checkbox("Use the cutscene's own focus as a hint (Dawntrail)", ref c.AfAuthoredHint);
                changed |= Ui.Checkbox("Follow the cutscene's own rack onto things that aren't faces", ref c.AfFollowAuthoredRacks);
                if (ImGui.IsItemHovered())
                    Ui.Tip("When the game's own cutscene focus moves away from the faces, focus follows it until it returns to a face or the "
                        + "shot cuts.");
                changed |= Ui.Checkbox("No face to focus on: the cutscene's own focus", ref c.AfAuthoredWhenNoFace);
                if (ImGui.IsItemHovered())
                    Ui.Tip("When the faces leave the frame mid-shot, focus goes to the cutscene's own focus instead of holding the last face's "
                        + "distance.");
                changed |= Ui.Checkbox("Snap to a face after a stretch without one", ref c.AfSnapAfterNoFace);
                if (ImGui.IsItemHovered())
                    Ui.Tip("A face that comes into a shot after 0.6 s or more without one (or after the autofocus had nothing to choose) is\n"
                        + "focused at once, with its shot's f-stop, as at a cut, instead of racked in from wherever focus was.");
                changed |= Ui.Checkbox("Close-ups: keep the eye sharp", ref c.AfCloseUps);
                if (ImGui.IsItemHovered())
                    Ui.Tip("In extreme close-ups, focus goes on the nearer eye and the f-stop rises until it is sharp (up to f/22).");
                var thirds = Math.Clamp((int)MathF.Round(c.AfFreedom * 3f), 0, 6);
                ImGui.SetNextItemWidth(220);
                if (Ui.SliderInt("f-stop freedom", ref thirds, 0, 6, thirds == 0 ? "off (exactly the f-stops above)" : StopsText(thirds)))
                {
                    c.AfFreedom = thirds / 3f; changed = true;
                }
                if (ImGui.IsItemHovered())
                    Ui.Tip("How far the autofocus may move from the f-stops above when it has a reason (night, a busy shot, motion). 0: exactly "
                        + "them.");
                changed |= Ui.Checkbox("Focus on whoever acts (hands and head)", ref c.AfActor);
                if (ImGui.IsItemHovered())
                    Ui.Tip("Focus goes to someone moving their hands or head clearly more than everyone else in frame. The speaker and cutscene "
                        + "racks still win.");
                if (c.AfActor)
                {
                    ImGui.SetNextItemWidth(220);
                    changed |= Ui.SliderFloat("Movement that counts as acting", ref c.AfActorSpeed, 0.15f, 1.0f, "%.2f m/s");
                    if (ImGui.IsItemHovered())
                        Ui.Tip("How fast a hand has to move against the body, smoothed over a quarter second (a deliberate gesture is 0.5-1.5 m/s,\n"
                            + "idle sway about 0.05). Lower: smaller gestures take the focus. 0.35 by default.");
                }
                changed |= Ui.Checkbox("Sometimes rack along a row of faces", ref c.AfRowRack);
                if (ImGui.IsItemHovered())
                    Ui.Tip("In a held shot with nobody talking and several faces at different distances, sometimes one slow rack to the next face "
                        + "along.");
                if (c.AfRowRack)
                {
                    ImGui.SetNextItemWidth(220);
                    var pct = c.AfRowChance * 100f;
                    if (Ui.SliderFloat("How often", ref pct, 5f, 100f, "%.0f %% of the shots that allow it")) { c.AfRowChance = pct / 100f; changed = true; }
                }
                if (ShowRetired)
                {
                changed |= Ui.Checkbox("Fixes from your saved clips (0.99.1)", ref c.AfClipFixes);
                if (ImGui.IsItemHovered())
                    Ui.Tip("Four fixes from your saved clips (0.99.1). Off: exactly as 0.99.");
                changed |= Ui.Checkbox("Fixes from your Nov 7-9 clips (1.27.2)", ref c.AfHintFixes);
                if (ImGui.IsItemHovered())
                    Ui.Tip("Two fixes for speaking faces left blurred in older cutscenes (1.27.2). Off: exactly as 1.27.1.");
                changed |= Ui.Checkbox("Calmer focus, from all your clips (1.72)", ref c.AfCalm);
                if (ImGui.IsItemHovered())
                    Ui.Tip("Calmer focus from a study of all your clips: a third fewer switches and a steadier aperture. Untick to compare with "
                        + "1.71.");
                }
                if (c.AfCalm) Ui.TextUnformatted("Calmer focus (from all your clips): its parts");
                if (c.AfCalm)
                {
                    ImGui.Indent();
                    changed |= Ui.Checkbox("Whoever acts: only a clear, lasting gesture", ref c.AfCalmActor);
                    if (ImGui.IsItemHovered())
                        Ui.Tip("\"Focus on whoever acts\" takes over only after half a second of a clear gesture, and keeps it at least 2.5 s.");
                    changed |= Ui.Checkbox("Another face takes over only when clearly ahead", ref c.AfCalmWinner);
                    if (ImGui.IsItemHovered())
                        Ui.Tip("A face with no reason in the story takes the focus only after a second clearly ahead; a new speaker facing the camera "
                            + "takes it at once.");
                    changed |= Ui.Checkbox("What a character holds: follow it with the hand", ref c.AfCalmDepthFollow);
                    if (ImGui.IsItemHovered())
                        Ui.Tip("Something held is followed with the hand as it moves, instead of measured afresh every frame.");
                    changed |= Ui.Checkbox("No jumps in the middle of a shot", ref c.AfCalmNoSnaps);
                    if (ImGui.IsItemHovered())
                        Ui.Tip("Where the focus used to jump in one frame in the middle of a shot (a face coming in after a stretch without one),\n"
                            + "it now pulls there quickly. At a camera cut it still jumps, as a real cut does.");
                    changed |= Ui.Checkbox("The aperture moves smoothly", ref c.AfCalmFNumber);
                    if (ImGui.IsItemHovered())
                        Ui.Tip("The f-number changes at a steady pace (at most a stop and a half a second), so background blur doesn't pump.");
                    changed |= Ui.Checkbox("Objects take and let go of the focus calmly", ref c.AfCalmDepthHysteresis);
                    if (ImGui.IsItemHovered())
                        Ui.Tip("Objects take the focus after 0.5-0.7 s and let go after 0.8 s, instead of flicking on and off.");
                    changed |= Ui.Checkbox("Longer pulls for big focus changes", ref c.AfCalmRackLength);
                    if (ImGui.IsItemHovered())
                        Ui.Tip("A pull that throws the old subject far out of focus takes a little longer (at most 1.6 s), like a focus puller's.\n"
                            + "Small pulls stay as quick as before.");
                    changed |= Ui.Checkbox("Nothing where the cutscene focuses: the object in the middle", ref c.AfCalmEmptyAir);
                    if (ImGui.IsItemHovered())
                        Ui.Tip("With no face and the cutscene's focus on empty air, focus goes on the compact thing nearest the middle. Needs \"See "
                            + "the scene's depth\".");
                    ImGui.Unindent();
                }
                changed |= Ui.Checkbox("See the scene's depth: objects, what characters hold, faces behind things", ref c.AfDepth);
                if (ImGui.IsItemHovered())
                    Ui.Tip("Reads a coarse depth map back for the autofocus in cutscenes, so it knows what's in front of what."
                        + "\nCost: next to nothing.");
                if (c.AfDepth)
                {
                    ImGui.Indent();
                    changed |= Ui.Checkbox("Faces hidden behind something don't count", ref c.AfDepthHidden);
                    if (ImGui.IsItemHovered())
                        Ui.Tip("A face with something clearly nearer covering it (a pillar, a shoulder, a door frame) isn't chosen, so the focus\n"
                            + "doesn't go to someone you can't see.");
                    changed |= Ui.Checkbox("An object at the cutscene's own distance", ref c.AfDepthObjects);
                    if (ImGui.IsItemHovered())
                        Ui.Tip("When the cutscene's focus falls on a small object near the middle (a cup, a letter), the focus goes on it for the "
                            + "shot.");
                    changed |= Ui.Checkbox("Over the shoulder: what a character is holding", ref c.AfDepthHeld);
                    if (ImGui.IsItemHovered())
                        Ui.Tip("Someone turned away and looking at their hands: focus goes to what they hold after 0.3 s, unless another face "
                            + "looks at the camera.");
                    changed |= Ui.Checkbox("A quick rack to an object held up to the camera", ref c.AfDepthShown);
                    if (ImGui.IsItemHovered())
                        Ui.Tip("A short rack to something held up to the camera, and back when it's lowered. Off by default: usual practice is to stay "
                            + "on the face.");
                    ImGui.Unindent();
                    Ui.TextWrapped("  " + DepthStatusText(p));
                }
                changed |= Ui.Checkbox("Older cutscenes: the camera's target distance as the hint", ref c.AfTargetHint);
                if (ImGui.IsItemHovered())
                    Ui.Tip("In older cutscenes, faces near the camera's aim distance count more. Needs \"Use the cutscene's own focus as a hint\".");
                ImGui.EndDisabled();
                if (c.Autofocus)
                {
                    var d = p.director;
                    if (!d.Valid) Ui.TextUnformatted("  Now: nothing chosen (the shader's own autofocus)");
                    else
                    {
                        var nm = d.SubjectName >= 0 && d.SubjectName < p.focusScene.Names.Count ? p.focusScene.Names[d.SubjectName] : "";
                        if (d.SubjectName >= 0 && nm.Length == 0) nm = "(unnamed: an extra, or your character)";
                        Ui.TextUnformatted($"  Now: {FocusDirector.Describe(d.Why)}{(nm.Length > 0 ? $": {nm}" : "")}");
                        Ui.TextUnformatted($"  focus {d.Focus:0.00} m (target {d.TargetFocus:0.00}), f/{d.FNumber:0.0}, shot: {(d.Shot switch { 1 => "close-up", 2 => "medium", 3 => "full", 4 => "wide", _ => "-" })}");
                        if (d.EyeBinds || c.AfFreedom > 0f)
                            Ui.TextUnformatted($"  the shot's f/{d.FShot:0.0}"
                                + (c.AfFreedom > 0f ? $"; freedom {d.Stops:+0.00;-0.00} stops (this scene {d.SceneStopsNow:+0.00;-0.00})" : "")
                                + (d.EyeBinds ? $"; the eye needs f/{d.EyeF:0.0}" : ""));
                    }
                    Ui.TextUnformatted($"  This session: the cutscene's racks followed {d.RuleFollowFrames} frames, its focus with no face {d.RuleNoFaceFrames} frames, snapped to a face {d.RuleSnaps} times");
                    Ui.TextUnformatted($"  the eye set the f-stop {d.RuleEyeFrames} frames, whoever acts took the focus {d.RuleActorTakeovers} times, racks along a row {d.RuleRowRacks}");
                    if (c.AfDepth)
                        Ui.TextUnformatted($"  the depth: faces hidden {d.RuleHiddenFrames} frames, objects {d.RuleObjectFrames}, what's held {d.RuleHeldFrames}, held up {d.RuleShownFrames}");
                }
                Ui.TextUnformatted($"Hiding game blur now: {(p.hiding ? "yes" : "no")}   (scenes hidden: {p.hider.HiddenScenes:N0})");
            }
            return changed;
        }

        private static string DepthStatusText(Plugin p)
        {
            if (p.depthBroken) return "The depth map stopped after an error (see the Dalamud log); it comes back when Lightwarden reloads.";
            if (!p.depthWantedNow) return "The depth is read only in cutscenes, while the autofocus uses it"
                + ", and in GPose while its face / eye autofocus is chosen.";
            var st = p.depthBridge.Status;
            if (!p.depthBridge.Open) return "Its shared memory couldn't be made (see the Dalamud log).";
            if (st == 0) return "No answer from the add-on: this needs the ReShade add-on 0.99.9 (restart the game after installing it).";
            if ((st & 4u) != 0) return "The add-on's depth shader didn't compile (see ReShade.log).";
            if ((st & 8u) != 0) return "The add-on couldn't make its depth textures (see ReShade.log).";
            if ((st & 1u) == 0) return "Waiting for the add-on to see the request.";
            if ((st & 32u) != 0) return "Waiting: no frame with the game's depth this second (a loading screen?).";
            if ((st & 512u) != 0) return "No map: the scene isn't drawn into its depth's corner (dynamic resolution drawing it elsewhere?).";
            if (!p.depthHave || (st & 16u) == 0) return "Waiting for the first map.";
            var m = p.depthMap;
            return $"Seeing the depth: {m.W} x {m.H} tiles of the {m.ScreenW} x {m.ScreenH} depth{((st & 256u) != 0 ? " (dynamic resolution: the part drawn)" : "")}, {m.Age} frames old when read"
                + (p.director.Valid && !p.director.DepthOk ? "; the last one isn't from this camera yet (just after a cut)." : ".");
        }

        private static string StopsText(int thirds) => thirds switch
        {
            1 => "1/3 stop", 2 => "2/3 stop", 3 => "1 stop", 4 => "1 1/3 stops", 5 => "1 2/3 stops", _ => "2 stops",
        };

        private static string FxDepthStatusText(Plugin p, Configuration c)
        {
            if (!c.DofEffectsDepth) return "";
            if (!p.atmos.TryReadFxDepth(out var r)) return "Needs the ReShade add-on 0.99.8 (restart the game after installing it).";
            if (!c.Enabled) return "Off while Lightwarden is off.";
            if ((r.Status & 4u) == 0) return "Waiting: no loaded effect reads it (Lightwarden_DoF.fx 3.2, in the game window's ReShade).";
            if ((r.Status & 0x10000u) == 0) return "Waiting: Lightwarden DoF isn't blurring (its technique off, ReShade's effects off, or the Camera page's mode wants no depth of field).";
            if ((r.Status & 64u) != 0) return "Its layer or LUT couldn't be made (see ReShade.log); effects are blurred as before.";
            if ((r.Status & 128u) != 0) return "No effect pass seen last frame (a loading screen, or no 3D scene).";
            var text = r.Drawn == 0
                ? "No effects drawn last frame."
                : $"Last frame {r.Drawn} effect draw(s) kept their own depth ({r.CpuMicroseconds / 1000f:0.00} ms of the drawing thread)"
                  + ((r.Status & 32u) != 0 ? "." : "; the DoF didn't get them (is Lightwarden DoF on in the game window's ReShade?).");
            if (r.Left > 0)
            {
                var w = (r.Status >> 8) & 0xFFu;
                var why = new List<string>();
                if ((w & 1u) != 0) why.Add("drawn on another thread's context");
                if ((w & 2u) != 0) why.Add("the game drew its own second target (its own depth of field)");
                if ((w & 4u) != 0) why.Add("drawn into another target");
                if ((w & 8u) != 0) why.Add("a multisampled scene");
                if ((w & 16u) != 0) why.Add("constants bound in a way it can't put back");
                if ((w & 32u) != 0) why.Add("they read the scene (distortion)");
                if ((w & 64u) != 0) why.Add("other outputs in the way");
                if ((w & 128u) != 0) why.Add("their blend state can't take a second target");
                text += $" {r.Left} left as before: {string.Join(", ", why)}.";
            }
            return text;
        }

        private static bool CamModeCombo(string label, ref int mode, string tip)
        {
            var changed = false;
            var mi = Math.Clamp(mode, 0, 3);
            ImGui.SetNextItemWidth(260);
            if (Ui.BeginCombo(label, CameraRig.ModeNames[mi]))
            {
                for (var i = 0; i < CameraRig.ModeNames.Length; ++i)
                    if (ImGui.Selectable(CameraRig.ModeNames[i], i == mi)) { mode = i; changed = true; }
                ImGui.EndCombo();
            }
            if (ImGui.IsItemHovered()) Ui.Tip(tip);
            return changed;
        }

        private static bool StopSlider(string label, ref int k, string[] labels, string tip)
        {
            k = Math.Clamp(k, 0, labels.Length - 1);
            ImGui.SetNextItemWidth(260);
            var changed = Ui.SliderInt(label, ref k, 0, labels.Length - 1, labels[k]);
            k = Math.Clamp(k, 0, labels.Length - 1);
            if (ImGui.IsItemHovered()) Ui.Tip(tip);
            return changed;
        }

        private static void DrawCameraMeter(float m, bool live)
        {
            var dl = ImGui.GetWindowDrawList();
            var p0 = ImGui.GetCursorScreenPos();
            const float w = 260f, h = 18f;
            var mid = p0.X + 0.5f * w;
            var scale = w / 6.6f;
            var dim = ImGui.GetColorU32(new Vector4(1f, 1f, 1f, 0.35f));
            var tick = ImGui.GetColorU32(new Vector4(1f, 1f, 1f, 0.8f));
            var y = p0.Y + 0.5f * h;
            dl.AddLine(new Vector2(p0.X, y), new Vector2(p0.X + w, y), dim, 1f);
            for (var i = -9; i <= 9; ++i)
            {
                var x = mid + i / 3f * scale;
                var big = i % 3 == 0;
                dl.AddLine(new Vector2(x, p0.Y + (big ? 1f : 5f)), new Vector2(x, p0.Y + h - (big ? 1f : 5f)), big ? tick : dim, big ? 1.5f : 1f);
            }
            var a = MathF.Abs(m);
            var col = !live ? new Vector4(0.6f, 0.6f, 0.6f, 1f)
                : a <= 0.17f ? new Vector4(0.3f, 0.9f, 0.35f, 1f) : a <= 1f ? new Vector4(1f, 0.75f, 0.2f, 1f) : new Vector4(1f, 0.3f, 0.25f, 1f);
            var c32 = ImGui.GetColorU32(col);
            var xm = mid + Math.Clamp(m, -3.3f, 3.3f) * scale;
            dl.AddRectFilled(new Vector2(MathF.Min(mid, xm), y - 2f), new Vector2(MathF.Max(mid, xm) + 1f, y + 2f), c32);
            dl.AddTriangleFilled(new Vector2(xm, p0.Y + h - 2f), new Vector2(xm - 5f, p0.Y + h + 5f), new Vector2(xm + 5f, p0.Y + h + 5f), c32);
            ImGui.Dummy(new Vector2(w, h + 6f));
            Ui.SameLine();
            Ui.TextUnformatted(m >= 3.3f ? "over by more than 3 stops" : m <= -3.3f ? "under by more than 3 stops"
                : $"{m:+0.0;-0.0;0.0} EV{(a <= 0.17f ? "" : m > 0f ? " over" : " under")}{(live ? "" : " (no reading: the settings alone)")}");
        }

        private static bool DrawHdr(Plugin p, Configuration c)
        {
            var changed = false;
            if (!Ui.CollapsingHeader("HDR output###hdr")) return false;
            if (p.AddonMinorNow < HdrAddonMinor)
            {
                Ui.TextDisabled($"Needs the ReShade add-on 1.60 (this one is 1.{p.AddonMinorNow % 100:00}).");
                return false;
            }
            changed |= Ui.Checkbox("HDR output##hdr", ref c.HdrOutput);
            if (ImGui.IsItemHovered()) Ui.Tip("Lightwarden's own HDR picture, up to your screen's peak. Needs Windows HDR, Lightwarden Tonemap and "
                + "\"Lightwarden shows HDR itself\" below (from the next game start); RTX HDR and Auto HDR off.");
            changed |= DrawHdrOwn(p, c);
            ImGui.SetNextItemWidth(220);
            changed |= Ui.SliderFloat("Peak (nits)##hdr", ref c.HdrPeakNits, 400f, 2000f, "%.0f");
            if (ImGui.IsItemHovered()) Ui.Tip("The brightest your screen shows (the Windows HDR Calibration tool's number: 510 on the "
                + "AW3423DWF in True Black 400). Highlights roll off to this. Too high: the brightest lights clip to flat white.");
            ImGui.SetNextItemWidth(220);
            changed |= Ui.SliderFloat("Paper white (nits)##hdr", ref c.HdrPaperNits, 80f, 400f, "%.0f");
            if (ImGui.IsItemHovered()) Ui.Tip("How bright the SDR picture's white is: a white wall in daylight, and later the UI. "
                + "Lower: a dimmer picture with more room for highlights above it (peak / paper white: 510 / 203 is 1.3 stops).");
            c.HdrPeakNits = float.IsFinite(c.HdrPeakNits) ? Math.Clamp(c.HdrPeakNits, 400f, 4000f) : 510f;
            c.HdrPaperNits = float.IsFinite(c.HdrPaperNits) ? Math.Clamp(c.HdrPaperNits, 80f, MathF.Min(400f, c.HdrPeakNits)) : 203f;
            changed |= DrawHdrUi(p, c);
            if (c.HdrOutput)
            {
                var st = p.atmos.TryReadCamera(out var rd) ? rd.HdrStatus : 0u;
                string line;
                if ((st & 1u) == 0) line = "Waiting for the add-on.";
                else if ((st & 512u) != 0)
                    line = (st & 32u) != 0 ? "On (Lightwarden's own output), but Lightwarden Tonemap drew nothing last frame (is it ticked in ReShade?): the frame went out as an SDR one at paper white."
                        : string.Format(System.Globalization.CultureInfo.InvariantCulture,
                            "On: Lightwarden's HDR picture, written as HDR10 by Lightwarden (paper white {0:0}, peak {1:0} nits; {2:0.0} stops over white).",
                            c.HdrPaperNits, c.HdrPeakNits, MathF.Log2(MathF.Max(c.HdrPeakNits / MathF.Max(c.HdrPaperNits, 1f), 1f)));
                else if ((st & 2u) == 0 && (rd.HdrOwnStatus & 2u) != 0) line = "Lightwarden's own output: " + HdrOwnWhyNot(rd.HdrOwnStatus) + ".";
                else if ((st & 2u) == 0) line = c.HdrOwn ? "Not shown yet: Lightwarden's own HDR starts with the next game start."
                    : "Not shown yet: tick \"Lightwarden shows HDR itself\" above, then restart the game.";
                else if ((st & 4u) == 0) line = "OptiScaler's HDR10 output is off, so the picture stays SDR. Windows HDR on, then OptiScaler's menu, OptiFG, \"FFXIV HDR10 output\", save, restart.";
                else if ((st & 8u) != 0) line = string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "On: Lightwarden's HDR picture, decoded by OptiScaler (paper white {0:0}, peak {1:0} nits; {2:0.0} stops over white).",
                    c.HdrPaperNits, c.HdrPeakNits, MathF.Log2(MathF.Max(c.HdrPeakNits / MathF.Max(c.HdrPaperNits, 1f), 1f)));
                else if ((st & 16u) != 0) line = "OptiScaler refused the frame (its HDR10 output went off?): restart the game.";
                else if ((st & 32u) != 0) line = "On, but Lightwarden Tonemap drew nothing last frame (is it ticked in ReShade?): the frame went out as an SDR one.";
                else line = "On: starting.";
                if ((st & 8u) != 0 && (st & 512u) == 0) line += HdrSignalText(p, c, st);
                Ui.TextDisabled(line + HdrUiStatusText(p, c, rd.HdrUiStatus));
            }
            Ui.Separator();
            return changed;
        }

        private static bool DrawHdrOwn(Plugin p, Configuration c)
        {
            if (p.AddonMinorNow < HdrOwnAddonMinor)
            {
                Ui.TextDisabled($"Lightwarden's own HDR: needs the ReShade add-on 1.164 (this one is {AddonVer(p.AddonMinorNow)}).");
                return false;
            }
            var changed = Ui.Checkbox("Lightwarden shows HDR itself (from the next game start)##hdr", ref c.HdrOwn);
            if (ImGui.IsItemHovered()) Ui.Tip("Lightwarden writes the picture as HDR10 itself, from the next game start. A start that doesn't get going turns "
                + "it off again.\nCost: one full-screen pass and about 20 MB.");
            var own = p.atmos.TryReadCamera(out var rd) ? rd.HdrOwnStatus : 0u;
            if (c.HdrOwn && p.GameFullScreen()) WarnText(HdrFullScreenText);
            else Ui.TextDisabled(HdrOwnStatusText(c, own, rd.HdrBbStatus, rd.HdrOwnNits));
            return changed;
        }

        private static string HdrOwnWhyNot(uint s)
        {
            if ((s & (1u << 12)) != 0) return "its HDR10 pass couldn't be made or a frame failed, so the picture is SDR until the next start " + (PublicBuild ? "(see ReShade.log)" : "(send ReShade.log)");
            if ((s & (1u << 4)) == 0) return "asked for at this start, but the game's picture didn't come out 10-bit and flip-model, so it stays SDR " + (PublicBuild ? "(see ReShade.log)" : "(send ReShade.log)");
            if ((s & (1u << 5)) == 0) return "the display wasn't found in Windows' list, so the picture stays SDR (Windows 10 1803 or newer is needed)";
            if ((s & (1u << 6)) == 0)
                return Host.Linux ? "the game sees no HDR screen, so the picture is SDR. " + Host.NoHdr() : "Windows HDR is off for this display, so the picture is SDR (switch it on: it "
                    + "follows without a restart)";
            if ((s & (1u << 11)) != 0) return "the swap chain refused the HDR10 colour space; trying again every 5 seconds " + (PublicBuild ? "(see ReShade.log)" : "(send ReShade.log)");
            return "ready";
        }

        private static string HdrOwnStatusText(Configuration c, uint s, uint bb, float nits)
        {
            if ((bb & (1u << 13)) != 0) return "Lightwarden-backbuffer.txt can't be written (in " + LwData.Shown + ", or next to the game), so this can't be switched (it needs its start guard).";
            if ((s & 2u) != 0)
            {
                var t = "This start: the game's picture is Lightwarden's own (10-bit, flip-model)";
                if (!c.HdrOwn) t += "; the next start is the game's own again";
                var why = HdrOwnWhyNot(s);
                if (why != "ready") return t + ". " + char.ToUpperInvariant(why[0]) + why[1..] + ".";
                t += (s & (1u << 7)) != 0
                    ? ((s & (1u << 8)) != 0 ? "; frames are written as HDR10 from Lightwarden's signal" : "; frames are written as HDR10 from an SDR picture at paper white (the tonemap drew nothing)")
                    : (c.HdrOutput ? "; ready, switching to HDR10" : "; ready: SDR until \"HDR output\" is ticked");
                if ((s & (1u << 10)) != 0 && (s & (1u << 7)) != 0) t += " (before ReShade's own drawing: its event after the overlay didn't come)";
                if (nits > 1f) t += string.Format(System.Globalization.CultureInfo.InvariantCulture, ". The display reports a peak of {0:0} nits", nits);
                return t + ".";
            }
            if ((s & 4u) != 0) return c.HdrOwn ? "This start: OptiScaler's bridge is loaded, so the screen is OptiScaler's and nothing was changed." : "Off.";
            if ((s & 8u) != 0) return c.HdrOwn ? "This start: a RenoDX add-on is loaded, which makes the picture HDR itself, so nothing was changed." : "Off.";
            if (((bb >> 16) & 0xFFu) == 2u && c.HdrOwn) return "The last start with it never reached its first frames, so this start didn't ask. Untick and tick the box to try again.";
            if ((bb & (1u << 10)) != 0 && c.HdrOwn) return "Held off after a start that didn't get far. Untick and tick the box to try again.";
            if (c.HdrOwn) return (s & 1u) != 0 ? "Asked for: from the next game start." : "Asked for: being written for the next game start.";
            return (s & 1u) != 0 ? "Off from the next game start." : "Off.";
        }

        private static string HdrSignalText(Plugin p, Configuration c, uint st)
        {
            if (p.AddonMinorNow < HdrPqAddonMinor) return "";
            if ((st & 256u) != 0) return " Signal: gamma 2.2 through the 10-bit picture (finer steps without the PQ shape).";
            if ((st & 64u) != 0) return " Signal: PQ-shaped (finer steps in the dark).";
            if (!c.HdrFinerDark) return " Signal: gamma 2.2 (\"Finer steps in the dark\" is off).";
            if ((st & 128u) == 0) return " Signal: gamma 2.2: this OptiScaler is the older build (Nov 13); build it from the source of Nov 14 for finer steps.";
            return " Signal: gamma 2.2 (switching).";
        }

        private static bool DrawHdrUi(Plugin p, Configuration c)
        {
            var changed = false;
            if (p.AddonMinorNow < HdrUiAddonMinor)
            {
                Ui.TextDisabled($"The UI at paper white: needs the ReShade add-on 1.62 (this one is 1.{p.AddonMinorNow % 100:00}): the UI comes out at the peak.");
                return false;
            }
            changed |= Ui.Checkbox("The UI at paper white##hdr", ref c.HdrUiPaper);
            if (ImGui.IsItemHovered()) Ui.Tip("Draws the game's UI at paper white in HDR instead of at the screen's peak. Needs \"Effects before the UI\".\nCost: two "
                + "full-screen passes and about 40 MB.");
            if (c.HdrUiPaper)
            {
                ImGui.SetNextItemWidth(220);
                changed |= Ui.SliderFloat("UI brightness (% of paper white)##hdr", ref c.HdrUiBrightness, 50f, 200f, "%.0f");
                if (ImGui.IsItemHovered()) Ui.Tip("How bright the UI's white is, as a share of paper white: 100 = paper white. Higher if the "
                    + "UI looks dim next to the picture, lower if it glares at night. Never above the screen's peak.");
            }
            c.HdrUiBrightness = float.IsFinite(c.HdrUiBrightness) ? Math.Clamp(c.HdrUiBrightness, 50f, 200f) : 100f;
            return changed;
        }

        private static string HdrUiStatusText(Plugin p, Configuration c, uint st)
        {
            if (p.AddonMinorNow < HdrUiAddonMinor) return "";
            if (!c.HdrUiPaper) return " UI: at the peak (\"The UI at paper white\" is off).";
            var nits = MathF.Min(c.HdrPaperNits * c.HdrUiBrightness / 100f, c.HdrPeakNits);
            return (st & 0xFFu) switch
            {
                1u => string.Format(System.Globalization.CultureInfo.InvariantCulture, " UI: at paper white ({0:0} nits).", nits),
                2u => " UI: waiting for an HDR frame.",
                3u => " UI: none drawn last frame (hidden?).",
                4u => " UI: at the peak: its copy of the screen couldn't be made (video memory?).",
                5u => " UI: at the peak: the screen's format isn't 8-bit.",
                6u => " UI: part at the peak: the game copied the frame during its UI.",
                12u => " UI: part at the peak: the game ran a recorded command list during its UI.",
                9u => " UI: at the peak: the device was lost.",
                10u => " UI: at the peak for a frame: the screen was resized.",
                11u => " UI: at the peak: needs \"Effects before the UI\" on (ReShade page).",
                13u => " UI: its white is the screen's peak already (UI brightness), so there is nothing to scale and the pass is skipped.",
                14u => string.Format(System.Globalization.CultureInfo.InvariantCulture, " UI: at paper white ({0:0} nits), done in place: Dalamud's windows "
                    + "and ReShade's overlay are at that white too.", nits),
                _ => " UI: starting.",
            };
        }

        private static bool DrawCamera(Plugin p, Configuration c)
        {
            var changed = false;
            var r = p.cameraRig;
            changed |= DrawHdr(p, c);
            Ui.TextWrapped("One camera for the whole game, set like a real one: exposure, depth of field, motion blur and sensor noise follow it. "
                + "Off: each effect goes by its own settings.");
            Ui.Separator();
            changed |= Ui.Checkbox("Lightwarden's camera##cam", ref c.Camera);
            if (ImGui.IsItemHovered()) Ui.Tip("Needs Lightwarden Tonemap for the exposure, and Lightwarden DoF, Motion Blur and Finish for the aperture, shutter and "
                + "noise.");
            Ui.TextDisabled(CameraStatusText(p, c));
            if (!c.Camera)
            {
                changed |= DrawGposeFocus(p, c);
                changed |= p.DrawPictures();
                changed |= DrawStack(p, c);
                return changed;
            }

            Ui.Separator();
            changed |= CamModeCombo("Gameplay##cam", ref c.CamGameplay, "Auto: the exposure metered smoothly, a steady shutter angle, little or no depth of field.");
            changed |= CamModeCombo("Cutscenes##cam", ref c.CamCutscene, "Cinema: the autofocus director's focus and f-stop shot by shot (Depth of Field "
                + "tab), a fixed shutter angle, each shot's exposure settled after a cut and then held. An f-stop change never changes the brightness.");
            changed |= CamModeCombo("GPose##cam", ref c.CamGpose, "Manual: aperture, shutter and ISO like a photo camera, with a meter.");

            if (Ui.CollapsingHeader("Auto##camauto"))
            {
                ImGui.Indent();
                ImGui.SetNextItemWidth(260);
                changed |= Ui.SliderFloat("Exposure compensation (EV)##camauto", ref c.CamAutoEv, -3f, 3f, "%+.2f");
                ImGui.SetNextItemWidth(260);
                changed |= Ui.SliderFloat("Adaptation (s)##camauto", ref c.CamAutoAdapt, 0.1f, 10f, "%.1f");
                if (ImGui.IsItemHovered()) Ui.Tip("How long the exposure takes to follow a change in light (about two thirds of the way in this time).");
                ImGui.SetNextItemWidth(260);
                changed |= Ui.SliderFloat("Centre weighting##camauto", ref c.CamAutoCentre, 0f, 1f, "%.2f");
                ImGui.SetNextItemWidth(260);
                changed |= Ui.SliderFloat("Shutter angle##camauto", ref c.CamAutoAngle, 0f, 360f, "%.0f deg");
                if (ImGui.IsItemHovered()) Ui.Tip("The motion blur: 180 is half of each frame's motion (film), 0 none.");
                changed |= Ui.Checkbox("Depth of field##camauto", ref c.CamAutoDof);
                if (ImGui.IsItemHovered()) Ui.Tip("Off: Lightwarden DoF draws nothing in this mode (and costs next to nothing).");
                if (c.CamAutoDof) changed |= StopSlider("Aperture##camauto", ref c.CamAutoAperture, CameraRig.ApertureLabels, "Focus: Lightwarden DoF's own (the middle of the frame).");
                if (Ui.SmallButton("Reset Auto##camauto"))
                {
                    c.CamAutoEv = Defaults.CamAutoEv; c.CamAutoAdapt = Defaults.CamAutoAdapt; c.CamAutoCentre = Defaults.CamAutoCentre; c.CamAutoAngle = Defaults.CamAutoAngle; c.CamAutoDof = Defaults.CamAutoDof; c.CamAutoAperture = Defaults.CamAutoAperture; changed = true;
                }
                ImGui.Unindent();
            }
            if (Ui.CollapsingHeader("Cinema##camcin"))
            {
                ImGui.Indent();
                ImGui.SetNextItemWidth(260);
                changed |= Ui.SliderFloat("Exposure compensation (EV)##camcin", ref c.CamCinemaEv, -3f, 3f, "%+.2f");
                ImGui.SetNextItemWidth(260);
                changed |= Ui.SliderFloat("Adaptation within a shot (s)##camcin", ref c.CamCinemaAdapt, 0.1f, 20f, "%.1f");
                if (ImGui.IsItemHovered()) Ui.Tip("Slow: the exposure holds steady through a shot, as a camera operator would ride it.");
                changed |= Ui.Checkbox("Settle each shot at a cut##camcin", ref c.CamCinemaSettle);
                if (ImGui.IsItemHovered()) Ui.Tip("Right after a camera cut the exposure finds the new shot's in a few frames, instead of drifting into it.");
                ImGui.SetNextItemWidth(260);
                changed |= Ui.SliderFloat("Centre weighting##camcin", ref c.CamCinemaCentre, 0f, 1f, "%.2f");
                ImGui.SetNextItemWidth(260);
                changed |= Ui.SliderFloat("Shutter angle##camcin", ref c.CamCinemaAngle, 0f, 360f, "%.0f deg");
                changed |= Ui.Checkbox("Depth of field##camcin", ref c.CamCinemaDof);
                if (c.CamCinemaDof)
                    changed |= StopSlider("Aperture without the director##camcin", ref c.CamCinemaAperture, CameraRig.ApertureLabels,
                        "When the autofocus director isn't choosing (it's off, or nothing to focus on); its own f-stops are on the Depth of field page.");
                if (Ui.SmallButton("Reset Cinema##camcin"))
                {
                    c.CamCinemaEv = Defaults.CamCinemaEv; c.CamCinemaAdapt = Defaults.CamCinemaAdapt; c.CamCinemaSettle = Defaults.CamCinemaSettle; c.CamCinemaCentre = Defaults.CamCinemaCentre; c.CamCinemaAngle = Defaults.CamCinemaAngle; c.CamCinemaDof = Defaults.CamCinemaDof;
                    c.CamCinemaAperture = Defaults.CamCinemaAperture; changed = true;
                }
                ImGui.Unindent();
            }
            if (Ui.CollapsingHeader("Manual##camman", ImGuiTreeNodeFlags.DefaultOpen))
            {
                ImGui.Indent();
                changed |= StopSlider("Aperture##camman", ref c.CamAperture, CameraRig.ApertureLabels,
                    "Opening up (a smaller number) lets in more light and makes the depth of field shallower; each step is a third of a stop.");
                if (c.CamAperturePriority)
                {
                    ImGui.BeginDisabled();
                    var k = CameraRig.ClampShutter((int)MathF.Round(r.AutoShutter));
                    ImGui.SetNextItemWidth(260);
                    Ui.SliderInt("Shutter (automatic)##camman", ref k, 0, CameraRig.ShutterLabels.Length - 1, CameraRig.ShutterLabels[k]);
                    ImGui.EndDisabled();
                    if (r.AutoShutterLimit) { Ui.SameLine(); Ui.TextDisabled("(at its limit)"); }
                }
                else changed |= StopSlider("Shutter##camman", ref c.CamShutter, CameraRig.ShutterLabels,
                    "A slower shutter (longer) lets in more light and blurs motion longer; past two frames' time, with long exposures on, frames add up.");
                changed |= StopSlider("ISO##camman", ref c.CamIso, CameraRig.IsoLabels, "A higher ISO brightens the picture and, with ISO noise on, adds sensor noise.");
                changed |= Ui.Checkbox("Aperture priority (the shutter follows the meter)##camman", ref c.CamAperturePriority);
                if (c.CamAperturePriority)
                {
                    ImGui.SetNextItemWidth(260);
                    changed |= Ui.SliderFloat("Exposure compensation (EV)##camman", ref c.CamManualEv, -3f, 3f, "%+.2f");
                }
                Ui.TextUnformatted("Meter:");
                Ui.SameLine();
                DrawCameraMeter(r.Meter, r.MeterLive);
                if (!c.CamAperturePriority)
                {
                    if (Ui.SmallButton("Match the meter##camman")) { r.MatchMeter(c); changed = true; }
                    if (ImGui.IsItemHovered()) Ui.Tip("Sets the shutter to the third stop nearest the meter's exposure.");
                    Ui.SameLine();
                }
                if (Ui.SmallButton("Meter again##camman")) r.Remeter(c);
                if (ImGui.IsItemHovered()) Ui.Tip("The exposure the meter chooses now becomes these settings' exposure: the picture jumps to the "
                    + "meter's, and the settings move it from there.");
                changed |= Ui.Checkbox("Meter again when GPose begins##camman", ref c.CamRemeter);
                if (ImGui.IsItemHovered()) Ui.Tip("On: each GPose starts at the meter's exposure for your settings. Off: the same settings give the "
                    + "same exposure as last time, wherever you are (like a real camera left in manual).");
                changed |= Ui.Checkbox("Long exposures##camman", ref c.CamLongExposure);
                if (ImGui.IsItemHovered()) Ui.Tip("For shutters longer than two frames, Lightwarden Motion Blur adds the frames up over the exposure: "
                    + "moving lights draw trails, water and smoke smooth out, spell effects blur. It starts again whenever the camera moves.");
                changed |= Ui.Checkbox("ISO noise##camman", ref c.CamIsoNoise);
                if (ImGui.IsItemHovered()) Ui.Tip("Lightwarden Finish adds a digital sensor's noise for the ISO: clean up to about 400, visible from about "
                    + "3200, heavy from 25600; the deepest shadows the noisiest.");
                if (c.CamIsoNoise)
                {
                    Ui.SameLine();
                    ImGui.SetNextItemWidth(140);
                    changed |= Ui.SliderFloat("Strength##camnoise", ref c.CamIsoNoiseStrength, 0f, 3f, "%.2f");
                }
                ImGui.SetNextItemWidth(260);
                changed |= Ui.SliderFloat("Meter's speed (s)##camman", ref c.CamMeterSpeed, 0.05f, 2f, "%.2f");
                ImGui.SetNextItemWidth(260);
                changed |= Ui.SliderFloat("Meter's centre weighting##camman", ref c.CamManualCentre, 0f, 1f, "%.2f");
                Ui.TextDisabled($"{CameraRig.ApertureLabels[CameraRig.ClampAperture(c.CamAperture)]}, "
                    + $"{CameraRig.ShutterLabels[c.CamAperturePriority ? CameraRig.ClampShutter((int)MathF.Round(r.AutoShutter)) : CameraRig.ClampShutter(c.CamShutter)]}, "
                    + $"{CameraRig.IsoLabels[CameraRig.ClampIso(c.CamIso)]}: {r.ManualEv:+0.00;-0.00;0.00} EV from the base"
                    + (r.Mode == 3u ? "." : " (Manual isn't in use right now)."));
                if (Ui.SmallButton("Reset Manual##camman"))
                {
                    c.CamAperture = Defaults.CamAperture; c.CamShutter = Defaults.CamShutter; c.CamIso = Defaults.CamIso; c.CamAperturePriority = Defaults.CamAperturePriority; c.CamManualEv = Defaults.CamManualEv; c.CamRemeter = Defaults.CamRemeter;
                    c.CamLongExposure = Defaults.CamLongExposure; c.CamIsoNoise = Defaults.CamIsoNoise; c.CamIsoNoiseStrength = Defaults.CamIsoNoiseStrength; c.CamMeterSpeed = Defaults.CamMeterSpeed; c.CamManualCentre = Defaults.CamManualCentre; changed = true;
                }
                ImGui.Unindent();
            }
            changed |= DrawGposeFocus(p, c);
            changed |= p.DrawPictures();
            changed |= DrawStack(p, c);
            return changed;
        }

        private static readonly string[] GposeFocusItems =
        {
            "As before (GPose's own focus, or Lightwarden DoF's settings)", "A point on the picture", "A fixed distance",
            "Face / eye autofocus (middle-click to choose)",
        };

        private static bool DrawGposeFocus(Plugin p, Configuration c)
        {
            var changed = false;
            Ui.Heading("Focus in GPose");
            var mode = Math.Clamp(c.GposeFocus, 0, GposeFocusItems.Length - 1);
            ImGui.SetNextItemWidth(420);
            if (Ui.BeginCombo("Focus##gpfocus", GposeFocusItems[mode]))
            {
                for (var i = 0; i < GposeFocusItems.Length; ++i)
                    if (ImGui.Selectable(GposeFocusItems[i], i == mode))
                    {
                        mode = i; c.GposeFocus = i; changed = true;
                        p.gposeFocusPicking = false;
                        if (i == 1) p.gposeFocusMarkUntil = Environment.TickCount64 + 2000;
                    }
                ImGui.EndCombo();
            }
            if (ImGui.IsItemHovered()) Ui.Tip("Where Lightwarden DoF focuses in GPose, overriding GPose's own focus. "
                + "The face / eye autofocus picks the best face and focuses on its nearer eye; middle-click to choose something else.\n"
                + "Cost: next to nothing.");
            changed |= Ui.Checkbox("Ctrl + mouse wheel focuses##gpfocus", ref c.GposeWheelFocus);
            if (ImGui.IsItemHovered()) Ui.Tip("Hold Ctrl and turn the wheel over the picture: up focuses farther, down nearer.\n"
                + "The camera doesn't zoom (nor take clicks) while Ctrl is held. It switches to a fixed distance, from where it's\n"
                + "focused now. Not with the face / eye autofocus, which keeps choosing by itself.\nCost: none.");
            if (c.GposeWheelFocus)
            {
                Ui.SameLine();
                var step = float.IsFinite(c.GposeWheelStep) ? Math.Clamp(c.GposeWheelStep, 1f, 25f) : 4f;
                ImGui.SetNextItemWidth(180);
                if (Ui.SliderFloat("Step##gpwheel", ref step, 1f, 25f, "%.0f %% a notch"))
                {
                    c.GposeWheelStep = step; changed = true;
                }
                if (ImGui.IsItemHovered())
                    Ui.Tip("How far each notch moves the focus, as a share of the distance.\n"
                        + "Small for fine focus wide open, bigger to travel quickly.");
            }
            changed |= DrawFocusPeak(p, c);
            changed |= DrawUprightBox(p, c);
            if (mode == 0) return changed;
            ImGui.Indent();
            if (mode == 1)
            {
                ImGui.BeginDisabled(p.state != "GPose");
                if (Ui.Button(p.gposeFocusPicking ? "Now click what should be sharp (or here to cancel)##gpfocus" : "Pick: click the picture##gpfocus"))
                    p.gposeFocusPicking = !p.gposeFocusPicking;
                ImGui.EndDisabled();
                if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip(c.GposeFocusHotkey
                    ? "Then click the thing in the picture that should be sharp. Or point at it and press Ctrl+Shift+F10. Only in GPose."
                    : "Then click the thing in the picture that should be sharp. Only in GPose.");
                Ui.SameLine();
                if (Ui.SmallButton("Centre##gpfocus"))
                {
                    c.GposeFocusX = 0.5f; c.GposeFocusY = 0.5f; changed = true;
                    p.gposeFocusPicking = false; p.gposeFocusMarkUntil = Environment.TickCount64 + 2000;
                }
                var x = Math.Clamp(c.GposeFocusX, 0f, 1f) * 100f; var y = Math.Clamp(c.GposeFocusY, 0f, 1f) * 100f;
                ImGui.SetNextItemWidth(260);
                if (Ui.SliderFloat("Across##gpfocus", ref x, 0f, 100f, "%.1f %%")) { c.GposeFocusX = x / 100f; changed = true; p.gposeFocusMarkUntil = Environment.TickCount64 + 1500; }
                ImGui.SetNextItemWidth(260);
                if (Ui.SliderFloat("Down##gpfocus", ref y, 0f, 100f, "%.1f %%")) { c.GposeFocusY = y / 100f; changed = true; p.gposeFocusMarkUntil = Environment.TickCount64 + 1500; }
                var area = Math.Clamp(c.GposeFocusArea, 0.002f, 0.5f) * 100f;
                ImGui.SetNextItemWidth(260);
                if (Ui.SliderFloat("Area##gpfocus", ref area, 0.5f, 25f, "%.1f %% of the height")) { c.GposeFocusArea = area / 100f; changed = true; p.gposeFocusMarkUntil = Environment.TickCount64 + 1500; }
                if (ImGui.IsItemHovered()) Ui.Tip("How much of the picture round the point is read. Small: just what's under the point (an eye).\n"
                    + "Larger: steadier on something that moves. Nearer things inside the area count for more.");
                changed |= Ui.Checkbox("Ctrl+Shift+F10 puts the point under the mouse##gpfocus", ref c.GposeFocusHotkey);
            }
            else if (mode == 3) changed |= DrawGposeAfSettings(p, c);
            else
            {
                var d = float.IsFinite(c.GposeFocusDistance) ? Math.Clamp(c.GposeFocusDistance, 0.05f, 10000f) : 3f;
                ImGui.SetNextItemWidth(260);
                if (Ui.SliderFloat("Distance (m)##gpfocus", ref d, 0.2f, 100f, "%.2f", ImGuiSliderFlags.Logarithmic)) { c.GposeFocusDistance = d; changed = true; }
                if (ImGui.IsItemHovered()) Ui.Tip("Ctrl+click to type a distance (0.05 m to 10 km).");
            }
            if (Ui.SmallButton("Reset the focus##gpfocus"))
            {
                c.GposeFocusX = Defaults.GposeFocusX; c.GposeFocusY = Defaults.GposeFocusY; c.GposeFocusArea = Defaults.GposeFocusArea;
                c.GposeFocusDistance = Defaults.GposeFocusDistance; c.GposeFocusHotkey = Defaults.GposeFocusHotkey; changed = true;
                c.GposeAfRack = Defaults.GposeAfRack; c.GposeAfMarkUp = Defaults.GposeAfMarkUp;
                p.gposeFocusPicking = false;
            }
            ImGui.PushTextWrapPos(0f);
            Ui.TextDisabled(GposeFocusStatusText(p, c));
            ImGui.PopTextWrapPos();
            ImGui.Unindent();
            return changed;
        }

        private static string GposeFocusStatusText(Plugin p, Configuration c)
        {
            if (!c.Enabled) return "Lightwarden is off.";
            var minor = p.AddonMinorNow;
            if (minor == 0) return "Waiting for the ReShade add-on.";
            if (minor < 129) return $"Needs the ReShade add-on 1.29 (installed: {AddonVer(minor)}): until then Lightwarden DoF focuses as before.";
            var have = p.atmos.TryReadCamera(out var cr);
            if (!have || (cr.Status & 64u) == 0)
                return "Lightwarden_DoF.fx 3.4 isn't loaded: copy the new file into reshade-shaders\\Shaders, reload ReShade's effects and turn Lightwarden DoF on. Until then it focuses as before.";
            if (p.state != "GPose") return "Set; it takes over when you enter GPose.";
            if (c.GposeFocus == 3)
            {
                var haveSt = p.atmos.TryReadStack(out var st3);
                if (haveSt && (st3.Status & 4u) != 0 && (st3.Status & 64u) == 0) return "Set, but Lightwarden DoF is off in ReShade: turn it on to see it.";
                return (cr.Status & 128u) != 0 ? $"Focusing: {p.GposeAfWhat()}." : "Sending the focus to Lightwarden DoF...";
            }
            var what = c.GposeFocus == 1
                ? $"on the point ({Math.Clamp(c.GposeFocusX, 0f, 1f) * 100f:0.0} % across, {Math.Clamp(c.GposeFocusY, 0f, 1f) * 100f:0.0} % down)"
                : $"at {c.GposeFocusDistance:0.00} m";
            var haveStack = p.atmos.TryReadStack(out var sr);
            if (haveStack && (sr.Status & 4u) != 0 && (sr.Status & 64u) == 0)
                return $"Set {what}, but Lightwarden DoF is off in ReShade: turn it on to see it.";
            var now = c.Stack && haveStack && (sr.Status & 3u) == 3u && sr.Readings != 0 && float.IsFinite(sr.Focus) && sr.Focus > 0.05f
                ? $" Its focus now: {sr.Focus:0.00} m." : "";
            return (cr.Status & 128u) != 0 ? $"Lightwarden DoF is focusing {what}.{now}" : "Sending the focus to Lightwarden DoF...";
        }

        private static bool DrawStack(Plugin p, Configuration c)
        {
            var changed = false;
            var ls = p.lensStack;
            Ui.Separator();
            changed |= Ui.Checkbox("Stacked depth of field (GPose)##stack", ref c.Stack);
            if (ImGui.IsItemHovered()) Ui.Tip("For stills: Take moves the camera across the lens for a couple of seconds and adds the frames up, for a real lens's "
                + "blur. Pause GPose's motion first.");
            if (!c.Stack) return changed;
            ImGui.Indent();
            var running = ls.Now != LensStack.Phase.Idle && ls.Now != LensStack.Phase.Hold;
            if (running)
            {
                if (Ui.Button("Cancel##stack")) p.stackRelease = true;
                if (ImGui.IsItemHovered()) Ui.Tip("Stops it and goes back to the live picture.");
            }
            else
            {
                if (Ui.Button("Take##stack")) p.stackTake = true;
                if (ImGui.IsItemHovered()) Ui.Tip(c.StackHotkey ? "Or Ctrl+Shift+F11. Waits until the camera is still." : "Waits until the camera is still.");
                if (ls.Now == LensStack.Phase.Hold)
                {
                    Ui.SameLine();
                    if (Ui.Button("Release##stack")) p.stackRelease = true;
                    if (ImGui.IsItemHovered()) Ui.Tip("Back to the live picture (moving the camera does it too).");
                }
            }
            var fi = Math.Clamp(c.StackFrames, 0, LensStack.FrameCounts.Length - 1);
            ImGui.SetNextItemWidth(260);
            if (Ui.SliderInt("Frames##stack", ref fi, 0, LensStack.FrameCounts.Length - 1, LensStack.FrameCounts[fi].ToString()))
            {
                c.StackFrames = fi; changed = true;
            }
            var fps = Math.Max(ImGui.GetIO().Framerate, 1f);
            if (ImGui.IsItemHovered()) Ui.Tip($"More frames: smoother bokeh, longer to take ({LensStack.FrameCounts[fi] / fps:0.0} s at {fps:0} fps). "
                + "128 is good for most shots; 256-512 for big bright bokeh.");
            ImGui.SetNextItemWidth(260);
            changed |= Ui.SliderFloat("Each frame's own blur##stack", ref c.StackSmooth, 0f, 3f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("Adds a small share of Lightwarden DoF's own blur to each frame so the stacked bokeh comes out smooth. 0 none; 1.2 "
                + "default.");
            changed |= Ui.Checkbox("Even lens pattern (1.161)##stack", ref c.StackEven);
            if (ImGui.IsItemHovered()) Ui.Tip("Spreads the frames evenly over the lens and softens each frame's own blur, so big bokeh comes out "
                + "smooth instead of dotted. Needs Lightwarden DoF 4.3 for the soft blur.\nCost: none. Off: as before, to compare.");
            changed |= Ui.Checkbox("Ctrl+Shift+F11 takes one##stack", ref c.StackHotkey);
            p.DrawRtRender();
            Ui.TextDisabled(StackStatusText(p, c));
            ImGui.Unindent();
            return changed;
        }

        private static string StackStatusText(Plugin p, Configuration c)
        {
            var ls = p.lensStack;
            if (p.stackBroken) return "Stopped after an error (see the Dalamud log) until Lightwarden reloads.";
            if (!c.Enabled) return "Lightwarden is off.";
            if (p.state != "GPose") return "Only in GPose.";
            if (!p.Gm(GameFeature.Stack)) return p.selfTest.Off(GameFeature.Stack);
            if (ls.HookError.Length > 0) return "Stopped after an error in the camera's hook (" + ls.HookError + "); off until Lightwarden reloads.";
            if (!ls.HookReady && ls.HookStatus.StartsWith("not found")) return "The camera's hook: " + ls.HookStatus;
            var have = p.atmos.TryReadStack(out var r);
            var msg = ls.Message.Length > 0 ? " " + char.ToUpper(ls.Message[0]) + ls.Message[1..] + "." : "";
            switch (ls.Now)
            {
                case LensStack.Phase.Waiting: return "Waiting for the camera to be still...";
                case LensStack.Phase.WarmUp:
                case LensStack.Phase.Run:
                case LensStack.Phase.Tail:
                    if (ls.Render)
                        return ls.Now == LensStack.Phase.WarmUp ? "The render's rays are getting ready..."
                            : $"Rendering: {ls.Done} of {ls.Frames} frames"
                              + (ls.LensClosed ? ", the lens closed." : $" (focus {ls.Focus:0.00} m, the lens's radius {ls.ApertureMm:0.0} mm).");
                    return $"Taking: {ls.Done} of {ls.Frames} frames (focus {ls.Focus:0.00} m, the lens's radius {ls.ApertureMm:0.0} mm).";
                case LensStack.Phase.Hold:
                    if (ls.Render)
                        return $"Holding the render ({(have ? r.FramesSent : 0)} frames"
                            + (ls.LensClosed ? ", the lens closed" : $", focus {ls.Focus:0.00} m") + "). Move the camera or press Release to go back.";
                    if (have && (r.Status & 64u) == 0) return "Holding, but Lightwarden DoF is off in ReShade: nothing to show. Release, turn it on and take again.";
                    return $"Holding the result ({(have ? r.FramesSent : 0)} frames added, focus {ls.Focus:0.00} m). Move the camera or press Release to go back."
                        + (ls.ChangedAfter > 0 && (ls.ChangedPx > 2f || ls.ChangedView > 0)
                            ? $" Warning: something changed the camera after Lightwarden's shift ({ls.ChangedAfter} frames, {ls.ChangedPx:0.0} px): the focus may not have held still."
                            : "");
            }
            var why = LensStack.Unready(r, have, p.atmos.AddonMinor, !p.cameraBroken && p.cameraRig.Mode != 0u && (p.cameraRig.Flags & 16u) != 0u);
            if (p.RtRenderReady && have && (p.rtRenderClosed || why.Length > 0))
                return "Ready: the path-traced render, the lens closed" + (p.rtRenderClosed ? "." : " (" + why + ").") + msg;
            if (why.Length > 0) return "Not ready: " + why + "." + msg;
            return $"Ready: Lightwarden DoF's focus {r.Focus:0.00} m at f/{r.FNumber:0.0} (its far blur {r.K:0} px)." + msg;
        }

        private static bool DrawAtmosphere(Plugin p, Configuration c)
        {
            var changed = false;
            if (Ui.Pg("fog"))
            {
                Ui.TextWrapped("Fog with light in it: the sun's shafts between trees and houses, and lamps that light the air round them. Its amount and "
                    + "colour stay the game's: the zone's, the hour's, the weather's.");
                Ui.Separator();
                if (Ui.CollapsingHeader("Indoors##indoor")) { changed |= DrawIndoors(p, c); Ui.Separator(); }
                changed |= Ui.Checkbox("Lightwarden's fog: haze, mist and light shafts##fog", ref c.Fog);
                if (ImGui.IsItemHovered()) Ui.Tip("All of it: shafts of light where the sun breaks through, lit haze, ground mist, and Lightwarden's rain and snow. Off: the game's own fog, rain and snow."
                    + "\nCost: Medium; varies with the weather.");
                if (c.Fog)
                {
                    ImGui.SetNextItemWidth(220);
                    changed |= Ui.SliderFloat("How much fog there is##fogamount", ref c.FogAmount, 0f, 2f, "%.2f");
                    if (ImGui.IsItemHovered()) Ui.Tip("The game's own fog, the haze and the ground mist together. 0: a clear view, with none of them. 1: as the settings below and the weather have it.\nCost: none.");
                    Ui.SameLine();
                    if (Ui.SmallButton("Reset##fogamount")) { c.FogAmount = Defaults.FogAmount; changed = true; }
                }
            }
            if (!c.Fog && !Ui.Pg("fog")) Ui.TextDisabled("Needs \"Lightwarden's fog: haze, mist and light shafts\" (the Fog page).");
            if (c.Fog)
            {
                ImGui.Indent();
                if (Ui.Pg("fog"))
                {
                    changed |= Ui.SliderFloat("Shadow in the fog##fog", ref c.FogShadow, 0f, 1f, "%.2f");
                    if (ImGui.IsItemHovered()) Ui.Tip("How much the game's fog darkens where the sun is blocked along your view (under trees, behind "
                        + "buildings). 0 = the game's flat fog.");
                    changed |= Ui.SliderFloat("Haze (per km)##fog", ref c.FogHaze, 0f, 40f, "%.1f");
                    if (ImGui.IsItemHovered()) Ui.Tip("Extra haze in the air near you, lit by the sun where it reaches: what makes shafts show in clear "
                        + "weather. 0 = none, 3 a light morning haze, 10 and up a misty forest. It goes as far as the volume's reach.");
                    changed |= Ui.SliderFloat("Haze brightness##fog", ref c.FogHazeBright, 0f, 4f, "%.2f");
                    if (ImGui.IsItemHovered()) Ui.Tip("The haze takes the fog's own colour (the zone's, for the time of day); this scales it.");
                    if (ShowRefinements)
                    {
                        changed |= Ui.Checkbox("The sun's colour where the sun lights it##foghazesun", ref c.FogHazeSunColour);
                        if (ImGui.IsItemHovered()) Ui.Tip("The sunlit part of haze and mist takes the game's fog colour toward the sun (warm at dawn and dusk). Brightness "
                            + "doesn't change.\nCost: none.");
                        if (c.FogHazeSunColour)
                        {
                            ImGui.Indent();
                            changed |= Ui.SliderFloat("How much##foghazesun", ref c.FogHazeSunColourStrength, 0f, 1f, "%.2f");
                            if (ImGui.IsItemHovered()) Ui.Tip("0: the haze's own colour, as before. 1: the sun-lit part fully in the sun's colour. 0.5 to start.\nCost: none.");
                            var hsCmp = p.hazeSunCompare;
                            if (CompareBox("Compare (left half as before)##foghazesun", ref hsCmp)) p.hazeSunCompare = hsCmp;
                            if (p.AddonMinorNow < LookStackAddonMinor) Ui.TextDisabled($"(needs the ReShade add-on 1.186; this one is {AddonVer(p.AddonMinorNow)})");
                            ImGui.Unindent();
                        }
                    }
                    {
                        if (p.AddonMinorNow < ReflSteadyAddon) ImGui.BeginDisabled();
                        changed |= Ui.Checkbox("The fog takes the sky's colour##fogskyhue", ref c.FogSkyColour);
                        if (p.AddonMinorNow < ReflSteadyAddon) ImGui.EndDisabled();
                        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("The game's fog colour, and the haze and mist made of it, "
                            + "move toward the colour of the sky behind them, so far ground fades into the sky instead of standing out in a "
                            + "tint of its own (teal at night in Coerthas).\nCost: Almost free (an estimate).");
                        if (c.FogSkyColour)
                        {
                            ImGui.Indent();
                            changed |= Ui.SliderFloat("How much##fogskyhue", ref c.FogSkyColourStrength, 0f, 1f, "%.2f");
                            if (ImGui.IsItemHovered()) Ui.Tip("0: the game's fog colour, as before. 1: the sky's colour.\nCost: none.");
                            var shCmp = p.fogSkyColourCompare;
                            if (CompareBox("Compare (left half as before)##fogskyhue", ref shCmp)) p.fogSkyColourCompare = shCmp;
                            ImGui.Unindent();
                        }
                    }
                    changed |= Ui.SliderFloat("Glow toward the light##fog", ref c.FogHazeG, 0f, 0.9f, "%.2f");
                    if (ImGui.IsItemHovered()) Ui.Tip("How much brighter the haze looks toward the light (forward scattering): 0 = the same every way.");
                    changed |= Ui.SliderFloat("Sky light in the haze##fog", ref c.FogHazeAmbient, 0f, 1f, "%.2f");
                    if (ImGui.IsItemHovered()) Ui.Tip("The share of the haze's light that comes from the sky, everywhere, rather than from the sun, only in its shafts.");
                    changed |= Ui.SliderFloat("Reach (m)##fog", ref c.FogReach, 30f, 400f, "%.0f");
                    if (ImGui.IsItemHovered()) Ui.Tip("How far the volume goes. Further spreads its cells thinner; beyond it the fog is the game's.");
                    string[] q = { "Low (160 x 64 x 56)", "Medium (240 x 96 x 84)", "High (240 x 96 x 112)", "Ultra (320 x 128 x 140)" };
                    var qi = Math.Clamp(c.FogQuality, 0, 3);
                    if (Ui.BeginCombo("Quality##fog", q[qi]))
                    {
                        for (var i = 0; i < q.Length; ++i) if (ImGui.Selectable(q[i], i == qi)) { c.FogQuality = i; changed = true; }
                        ImGui.EndCombo();
                    }
                    if (ShowRefinements)
                    {
                        changed |= Ui.Checkbox("Smooth edges (bicubic)##fog", ref c.FogSmooth);
                        if (ImGui.IsItemHovered()) Ui.Tip("Reads the fog with a smooth curve instead of a straight blend, so shaft and lamp-cone edges don't show blocks.\nCost: "
                            + "Low (an estimate).");
                    }
                    changed |= Ui.SliderFloat("Steadiness##fog", ref c.FogHistory, 0f, 0.95f, "%.2f");
                    if (ImGui.IsItemHovered()) Ui.Tip("How much of the last frames each frame keeps: smoother shafts, but a moving shadow trails a little.");
                    if (ShowRefinements)
                    {
                        changed |= Ui.Checkbox("Steady at cuts and moving shadows##fog", ref c.FogHistoryClamp);
                        if (ImGui.IsItemHovered()) Ui.Tip("Keeps the fog's memory close to this frame, so moving shadows and lamps turning off leave shorter trails.\nCost: Low"
                            + " (an estimate).");
                    }
                    ImGui.Indent();
                    if (ShowRefinements)
                    {
                        if (c.FogHistoryClamp)
                        {
                            changed |= Ui.SliderFloat("Ghost limit##fog", ref c.FogClampWidth, 0.5f, 4f, "%.2f");
                            if (ImGui.IsItemHovered()) Ui.Tip("How far the remembered fog may differ from this frame's. Lower: shorter trails, grainier shade. 2 to start. No cost.");
                        }
                    }
                    changed |= Ui.SliderInt("Samples where the fog is new##fog", ref c.FogMissSamples, 1, 8);
                    if (ImGui.IsItemHovered()) Ui.Tip("Where the fog has no history (after a cut, at the screen's edges) it takes this many samples at once, so the new "
                        + "view starts smooth.\nCost: only on those frames; Heavy at 4, for the frame after a cut.");
                    ImGui.Unindent();
                    changed |= CompareBox("Compare (left half: the game's fog)##fog", ref c.FogCompare);
                    string[] dv = { "Off", "Where the sun reaches along the view", "The haze's light", "The lamps' light (with Lamps light the fog)",
                        "How much the haze and mist hide (with the weather's fog)" };
                    var di = Math.Clamp(c.FogDebug, 0, 4);
                    if (Ui.BeginCombo("Debug view##fog", dv[di]))
                    {
                        for (var i = 0; i < dv.Length; ++i) if (ImGui.Selectable(dv[i], i == di)) { c.FogDebug = i; changed = true; }
                        ImGui.EndCombo();
                    }
                }
                if (Ui.Pg("fogfx"))
                {
                    changed |= Ui.Checkbox("Hair edges, feathers and sheer cloth in our fog##fog", ref c.FogTransparents);
                    if (ImGui.IsItemHovered()) Ui.Tip("Hair edges, feathers, sheer cloth and the sea of clouds get Lightwarden's fog instead of the game's, so they don't "
                        + "look clear in mist.\nCost: Low.");
                    changed |= Ui.Checkbox("Smoke, mist and spray in our fog##fog", ref c.FogEffects);
                    if (ImGui.IsItemHovered()) Ui.Tip("The game's smoke, mist and spray get Lightwarden's fog at their own distance, so they don't show through thick "
                        + "fog.\nCost: Low, and some CPU time in busy towns.");
                    if (c.FogEffects)
                    {
                        ImGui.Indent();
                        changed |= Ui.Checkbox("Lit by the fog's light##fogfx", ref c.FogEffectsLit);
                        if (ImGui.IsItemHovered()) Ui.Tip("That smoke and spray also take the fog's light: lamps light them, shade dims them. Needs \"Lamps light the "
                            + "fog\".\nCost: Almost free.");
                        if (c.FogEffectsLit)
                        {
                            changed |= Ui.SliderFloat("Lamps' light on them##fogfx", ref c.FogEffectsLamps, 0f, 4f, "%.2f");
                            if (ImGui.IsItemHovered()) Ui.Tip("1 = the light the lamps and glows give the fog where an effect is (\"Lamp light in the "
                                + "fog\" included), as much as on fog as dense as the effect; 0 = none.");
                            changed |= Ui.SliderFloat("Shade on them##fogfx", ref c.FogEffectsShade, 0f, 1f, "%.2f");
                            if (ImGui.IsItemHovered()) Ui.Tip("1 = they dim in shade as much as the fog's colour does (\"Shadow in the fog\"); 0 = not "
                                + "at all. Only where the sun's (or the moon's) shadows are drawn.");
                            if (p.AddonMinorNow >= SmokeSelfAddonMinor)
                            {
                                changed |= Ui.Checkbox("The smoke shades itself##fogself", ref c.FogSmokeSelf);
                                if (ImGui.IsItemHovered()) Ui.Tip("Smoke, steam and dust get a sunlit side and a shaded side.\nCost: Low with a lot of smoke on"
                                    + " screen.");
                                if (c.FogSmokeSelf)
                                {
                                    ImGui.Indent();
                                    changed |= Ui.SliderFloat("Strength##fogself", ref c.FogSmokeSelfStrength, 0.05f, 1f, "%.2f");
                                    if (ImGui.IsItemHovered()) Ui.Tip("How dark the side away from the sun gets: at 1 it loses up to 70 % of the sun's light, "
                                        + "at 0.5 up to 35 %. Only where the sun (or the moon) reaches the smoke.");
                                    ImGui.Unindent();
                                }
                            }
                            changed |= Ui.Checkbox("Smoke and steam that don't fog themselves too##fogsmoke", ref c.FogSmokeLit);
                            if (ImGui.IsItemHovered()) Ui.Tip("Campfire smoke and pot steam, drawn unlit by the game, get lit by "
                                + "lamps and dimmed by shade. Off for now: it also takes some job effects for smoke and lights "
                                + "their flat cards (a square round a White Mage's spells, say).\nCost: Low, some CPU time by "
                                + "many fires, and about 50 MB of video memory (an estimate).");
                            if (c.FogSmokeLit)
                            {
                                ImGui.Indent();
                                changed |= Ui.SliderFloat("Lamps' light on them##fogsmoke", ref c.FogSmokeLamps, 0f, 4f, "%.2f");
                                if (ImGui.IsItemHovered()) Ui.Tip("1 = the light the lamps and glows give the fog where the smoke is (\"Lamp light in the fog\" "
                                    + "included); 0 = none.");
                                changed |= Ui.SliderFloat("Shade on them##fogsmoke", ref c.FogSmokeShade, 0f, 1f, "%.2f");
                                if (ImGui.IsItemHovered()) Ui.Tip("1 = the smoke dims in shade as much as the fog's colour does (\"Shadow in the fog\"); 0 = not "
                                    + "at all. Only where the sun's (or the moon's) shadows are drawn.");
                                changed |= Ui.SliderFloat("Own glow at night##fogsmoke", ref c.FogSmokeOwnNight, 0f, 1f, "%.2f");
                                if (ImGui.IsItemHovered()) Ui.Tip("How much of its own colour the smoke keeps at night: 1 = all of it (the game's look), 0 = dark "
                                    + "at night except where lamps, fires and glows light it. Eased in as night falls; by day it keeps its own colour.");
                                changed |= Ui.Checkbox("Show them (tinted)##fogsmoke", ref c.FogSmokeView);
                                if (ImGui.IsItemHovered()) Ui.Tip("Tints the smoke and steam lit this way magenta, to check which effects Lightwarden picks. "
                                    + "The status line below names their shaders. For checking only.");
                                ImGui.SetNextItemWidth(260);
                                var deny = c.FogSmokeDeny ?? "";
                                if (!Ui.Gone && ImGui.InputText("Never light##fogsmoke", ref deny, 120)) { c.FogSmokeDeny = deny; changed = true; }
                                if (ImGui.IsItemHovered()) Ui.Tip("Effect shaders never lit this way: up to 8 hex numbers (as the status line shows them), with "
                                    + "spaces between. For anything picked by mistake (a ground marker, say).");
                                ImGui.SetNextItemWidth(260);
                                var allow = c.FogSmokeAllow ?? "";
                                if (!Ui.Gone && ImGui.InputText("Also light##fogsmoke", ref allow, 120)) { c.FogSmokeAllow = allow; changed = true; }
                                if (ImGui.IsItemHovered()) Ui.Tip("Effect shaders lit this way even though they don't fade into the scene as smoke does "
                                    + "(Lightwarden's rule leaves them out): up to 8 hex numbers, with spaces between.");
                                ImGui.Unindent();
                            }
                        }
                        if (p.AddonMinorNow >= SceneryFxAddonMinor)
                        {
                            changed |= Ui.Checkbox("Waterfalls and fountains take the light##scenefx", ref c.SceneryFxLit);
                            if (ImGui.IsItemHovered()) Ui.Tip("Fountains and waterfalls the game draws unlit take the light where they stand, so they don't glow at night.\nCost: "
                                + "Almost free. Needs Lightwarden's fog.");
                            if (c.SceneryFxLit)
                            {
                                ImGui.Indent();
                                changed |= Ui.SliderFloat("Strength##scenefx", ref c.SceneryFxStrength, 0f, 1f, "%.2f");
                                if (ImGui.IsItemHovered()) Ui.Tip("1 = as bright as the light where they stand makes them (a clear day's light keeps the "
                                    + "game's look); 0 = the game's look everywhere.");
                                changed |= Ui.Checkbox("Show them (tinted)##scenefx", ref c.SceneryFxView);
                                if (ImGui.IsItemHovered()) Ui.Tip("Tints the pixels lit this way cyan, to check what is picked. For checking only.");
                                Ui.SameLine();
                                changed |= CompareBox("Compare (left half the game's)##scenefx", ref c.SceneryFxCompare);
                                if (ImGui.IsItemHovered()) Ui.Tip("The left half of the screen as the game draws them, the right half lit.");
                                ImGui.Unindent();
                            }
                        }
                        if (p.AddonMinorNow >= FogAfterAddonMinor)
                        {
                            changed |= Ui.Checkbox("Glowing effects fade in the fog##fogglow", ref c.FogGlowFade);
                            if (ImGui.IsItemHovered()) Ui.Tip("Spells, glows and sparks fade with Lightwarden's fog at their own distance instead of shining through thick "
                                + "fog.\nCost: Low, and about 100 MB of video memory at 3440x1440 (an estimate).");
                            if (c.FogGlowFade)
                            {
                                ImGui.Indent();
                                changed |= Ui.SliderFloat("Strength##fogglow", ref c.FogGlowStrength, 0f, 1f, "%.2f");
                                if (ImGui.IsItemHovered()) Ui.Tip("1 = they lose as much light as the fog takes from anything at their distance; 0 = the "
                                    + "game's look. Lower it to keep spell effects easier to read in thick fog.");
                                ImGui.SetNextItemWidth(260);
                                var never = c.FogGlowNever ?? "";
                                if (!Ui.Gone && ImGui.InputText("Never fade##fogglow", ref never, 60)) { c.FogGlowNever = never; changed = true; }
                                if (ImGui.IsItemHovered()) Ui.Tip("Effect shaders never faded (up to 4 hex numbers, as the status line shows), for things that must stay readable, like "
                                    + "attack markers.");
                                ImGui.Unindent();
                            }
                            changed |= Ui.Checkbox("Dust and other effects that don't fog themselves take the fog##fogdust", ref c.FogDustFog);
                            if (ImGui.IsItemHovered()) Ui.Tip("Walk dust, dark smoke and feathers get Lightwarden's fog over them, so they don't stand out dark in thick fog.\nCost: "
                                + "each draw once more and about 79 MB.");
                            if (ShowRetired && p.AddonMinorNow >= FogRollAddonMinor && (c.FogGlowFade || c.FogDustFog))
                            {
                                changed |= Ui.Checkbox("Skip the effects' fix-ups in thin fog##fogthin", ref c.FogThinSkip);
                                if (ImGui.IsItemHovered()) Ui.Tip("Skips those effect fix-ups while the fog is too thin to change them, saving draws in busy towns.");
                                if (c.FogThinSkip)
                                {
                                    ImGui.Indent();
                                    changed |= Ui.SliderFloat("Thin below (% hidden at 150 m)##fogthin", ref c.FogThinBelow, 0.5f, 20f, "%.1f");
                                    if (ImGui.IsItemHovered()) Ui.Tip("How much the fog may hide at 150 m and still count as thin: 5 % means a glow 150 m away "
                                        + "would have lost at most 5 % of its light. Lower = the fix-ups are made more often.");
                                    ImGui.Unindent();
                                }
                            }
                        }
                        ImGui.Unindent();
                    }
                    changed |= Ui.Checkbox("Rain and snow lit by the fog's light##fog", ref c.FogPrecip);
                    if (ImGui.IsItemHovered()) Ui.Tip("Each raindrop and snowflake takes the fog's light where it is: rain lights up past a street lamp, snow glows by a "
                        + "fire.\nCost: Almost free. Needs \"Lamps light the fog\".");
                    if (c.FogPrecip)
                    {
                        ImGui.Indent();
                        changed |= Ui.SliderFloat("Lamps' light on them##fogprecip", ref c.FogPrecipLamps, 0f, 4f, "%.2f");
                        if (ImGui.IsItemHovered()) Ui.Tip("1 = the light the lamps and glows give the fog where a drop or flake is (\"Lamp light in "
                            + "the fog\" included), on a drop of the game's own colour; 0 = none.");
                        changed |= Ui.SliderFloat("Shade on them##fogprecip", ref c.FogPrecipShade, 0f, 1f, "%.2f");
                        if (ImGui.IsItemHovered()) Ui.Tip("1 = in full shade the sun's (or the moon's) direct light on them is gone, leaving the game's "
                            + "ambient part; 0 = not at all. Only where the sun's (or the moon's) shadows are drawn.");
                        ImGui.Unindent();
                    }
                    Ui.TextDisabled(FogStatusText(c, p.atmos));
                    if (c.FogTransparents) Ui.TextDisabled(FogTransparentsStatusText(c, p.atmos));
                    if (c.FogEffects) Ui.TextDisabled(FogEffectsStatusText(c, p.atmos));
                    if (c.FogEffects && c.FogEffectsLit && c.FogSmokeLit) Ui.TextDisabled(FogSmokeStatusText(c, p.atmos));
                    if (c.SceneryFxLit) Ui.TextDisabled(SceneryFxStatusText(p, c));
                    if (c.FogEffects && c.FogGlowFade) Ui.TextDisabled(FogGlowStatusText(p, c, p.atmos));
                    if (c.FogEffects && c.FogDustFog) Ui.TextDisabled(FogDustStatusText(p, c, p.atmos));
                    if (c.FogEffects && c.FogEffectsLit && c.FogSmokeSelf) Ui.TextDisabled(FogSelfStatusText(p, c, p.atmos));
                    if (c.FogEffects && c.FogThinSkip && (c.FogGlowFade || c.FogDustFog)) Ui.TextDisabled(FogThinStatusText(p, c, p.atmos));
                    if (c.FogPrecip) Ui.TextDisabled(PrecipStatusText(c, p.atmos));
                    Ui.Separator();
                }
                if (Ui.Pg("foglights"))
                {
                    changed |= Ui.Checkbox("Lamps light the fog##fog", ref c.FogLamps);
                    if (ImGui.IsItemHovered()) Ui.Tip("The game's lamps light the fog round them: glows, pools under street lamps, spot cones, shadowed where they have "
                        + "shadow maps.\nCost: Low to Medium, most at night in town, and about 40 MB of video memory.");
                    if (c.FogLamps)
                    {
                        ImGui.Indent();
                        changed |= Ui.SliderFloat("Lamp light in the fog##fog", ref c.FogLampBright, 0f, 16f, "%.2f");
                        if (ImGui.IsItemHovered()) Ui.Tip("How bright the lamps' light in the fog is. 1 as the fog's own amount gives it; raise it to see it in clear weather.");
                        changed |= Ui.SliderFloat("Glow toward the lamps##fog", ref c.FogLampG, 0f, 0.95f, "%.2f");
                        if (ImGui.IsItemHovered()) Ui.Tip("How much brighter the fog looks around a lamp you look toward (forward scattering, as fog "
                            + "droplets do): 0 = the same every way, 0.6 a fog's halo, 0.9 a tight glow.");
                        changed |= Ui.SliderFloat("Fog near you##fog", ref c.FogLampNear, 0f, 1f, "%.2f");
                        if (ImGui.IsItemHovered()) Ui.Tip("The game's fog starts some way from the camera. 1: lamps light the fog near you too (lanterns beside you glow). "
                            + "0: only past where the game's fog starts.");
                        changed |= Ui.Checkbox("Lamps' shadows in the fog##fog", ref c.FogLampShadows);
                        if (ImGui.IsItemHovered()) Ui.Tip("Shadow the lamps' light in the air with the game's own shadow maps of the scenery (the lamps "
                            + "that have one). Characters' shadows from lamps aren't included (each lamp has its own map for them).");
                        if (c.FogLampShadows)
                        {
                            ImGui.Indent();
                            changed |= Ui.Checkbox("With the lamp bake (every lamp near you)##fog", ref c.FogLampBake);
                            if (ImGui.IsItemHovered()) Ui.Tip("Uses the lamp bake for the lamps' light in the fog, so it doesn't pass through walls and railings cut shafts.\nCost: "
                                + "Low at night in town (an estimate).");
                            ImGui.Unindent();
                        }
                        Ui.TextDisabled(LampFogStatusText(c, p.atmos));
                        changed |= Ui.Checkbox("Glows light the fog too##fog", ref c.FogGlows);
                        if (ImGui.IsItemHovered()) Ui.Tip("Fires, spells and glowing surfaces light the fog as lamps do (the 32 brightest, unshadowed). Needs the GI's glow "
                            + "light.\nCost: Medium at night with many glows, little by day.");
                        if (c.FogGlows)
                        {
                            changed |= Ui.SliderFloat("Glow light in the fog##fog", ref c.FogGlowBright, 0f, 8f, "%.2f");
                            if (ImGui.IsItemHovered()) Ui.Tip("1 = as much as the GI's glow light gives a surface facing it (already scaled by the GI pages's "
                                + "strengths, falling off with its \"Glow and effect falloff\"), times \"Lamp light in the fog\".");
                            Ui.TextDisabled(GlowFogStatusText(c, p.atmos));
                        }
                        if (c.FogSpellLight)
                        {
                            changed |= Ui.Checkbox("Show the shade itself##fogshade", ref c.FogShadeView);
                            if (ImGui.IsItemHovered()) Ui.Tip("Debug view of the shade: white open, black blocked, dark blue unreached.");
                            if (!p.AddonSpells) { Ui.SameLine(); Ui.TextDisabled("(needs the ReShade add-on 1.113.1)"); }
                        }
                        changed |= Ui.Checkbox("Spells light the mist##fogspell", ref c.FogSpellLight);
                        if (ImGui.IsItemHovered()) Ui.Tip("Your spells light the mist from where they are, shaded by what stands between. Needs \"Lamps light the fog\".\nCost: "
                            + "Low to Medium in a big fight, and about 60 MB of video memory (an estimate).");
                        if (!p.AddonSpells) { Ui.SameLine(); Ui.TextDisabled("(needs the ReShade add-on 1.113.1)"); }
                        if (c.FogSpellLight)
                        {
                            ImGui.Indent();
                            ImGui.SetNextItemWidth(220);
                            changed |= Ui.SliderFloat("Their light in the mist##fogspell", ref c.FogSpellLightStrength, 0f, p.AddonSpells3 ? 15.5f : 3.875f, "x%.2f");
                            if (ImGui.IsItemHovered()) Ui.Tip("How bright the spells' light in the mist is (1 as the GI takes it); try 4-8 in thin mist.");
                            if (!p.AddonSpells3 && c.FogSpellLightStrength > 3.875f) { Ui.SameLine(); Ui.TextDisabled("(3.9 with this add-on)"); }
                            var testing = p.spellTestUntilMs > Environment.TickCount64;
                            if (Ui.Button(testing ? "Test light on (10 s)##fogspelltest" : "Test: a bright light 3 m ahead (10 s)##fogspelltest") && p.AddonSpells3)
                                p.spellTestUntilMs = testing ? 0 : Environment.TickCount64 + 10000;
                            if (ImGui.IsItemHovered()) Ui.Tip("For ten seconds adds one bright test light 3 m in front of the camera, to check the spells' light path works.");
                            if (!p.AddonSpells3) { Ui.SameLine(); Ui.TextDisabled("(needs the ReShade add-on 1.113.3)"); }
                            changed |= CompareBox("Compare: left half without##fogspell", ref c.FogSpellLightCompare);
                            changed |= Ui.Checkbox("Show only their light##fogspell", ref c.FogSpellLightView);
                            if (ImGui.IsItemHovered()) Ui.Tip("The picture shows only the light the spells add to the mist (the lamps' light view, every "
                                + "lamp and glow left out), 16 x as bright as it is, so even a faint spell shows where it lights.");
                            changed |= Ui.Checkbox("The mist reacts to spells##fogpush", ref c.FogSpellPush);
                            if (ImGui.IsItemHovered()) Ui.Tip("Spells near your height push the mist's air outward, clearing it for a moment. Needs the mist's fluid.\nCost: Low"
                                + " (an estimate).");
                            if (c.FogSpellPush)
                            {
                                ImGui.Indent();
                                if (!c.FogFluid) Ui.TextDisabled("(needs the mist's fluid: Fog tab, Mist)");
                                ImGui.SetNextItemWidth(220);
                                if (p.AddonPush40)
                                {
                                    if (Ui.SliderFloat("Push strength##fogpush", ref c.FogSpellPushStrength, 0f, 40f, "x%.2f", ImGuiSliderFlags.Logarithmic))
                                    { c.FogSpellPushStrength = AtmosBridge.PushLogValue(AtmosBridge.PushLogCode(c.FogSpellPushStrength)); changed = true; }
                                }
                                else
                                {
                                    changed |= Ui.SliderFloat("Push strength##fogpush", ref c.FogSpellPushStrength, 0f, 3.875f, "x%.2f");
                                }
                                if (ImGui.IsItemHovered()) Ui.Tip("How hard spells push the air (1 is gentle, up to x40). Same cost at any setting." + (p.AddonPush40 ? "" : " Over x3.88 needs add-on 1.113.5."));
                                if (!p.AddonPush40) { Ui.SameLine(); Ui.TextDisabled("(to x40 with the ReShade add-on 1.113.5)"); }
                                changed |= Ui.Checkbox("Their heat thins the mist##fogpush", ref c.FogSpellPushHeat);
                                if (ImGui.IsItemHovered()) Ui.Tip("The mist also thins where a spell is, as long as it lasts (it closes again as the fluid's "
                                    + "mist does). Off: only the push and the swirl move it.");
                                changed |= Ui.Checkbox("Show the pushes##fogpush", ref c.FogSpellPushView);
                                if (ImGui.IsItemHovered()) Ui.Tip("The fluid's view from above (the square at the top left) with the spells' pushes in magenta, "
                                    + "as strong as they push, white while one bursts, a ring at each one's size.");
                                ImGui.Unindent();
                            }
                            Ui.TextDisabled(FogSpellStatusText(p, c, p.atmos));
                            ImGui.Unindent();
                        }
                        if (Ui.SmallButton("Reset lamps##fog"))
                        {
                            c.FogShadeView = false;
                            c.FogSpellLight = Defaults.FogSpellLight; c.FogSpellLightStrength = Defaults.FogSpellLightStrength; c.FogSpellLightCompare = false;
                            c.FogSpellLightView = false; c.FogSpellPush = Defaults.FogSpellPush; c.FogSpellPushStrength = Defaults.FogSpellPushStrength;
                            c.FogSpellPushHeat = Defaults.FogSpellPushHeat; c.FogSpellPushView = false;
                            c.FogLampBright = Defaults.FogLampBright; c.FogLampG = Defaults.FogLampG; c.FogLampNear = Defaults.FogLampNear; c.FogLampShadows = Defaults.FogLampShadows; c.FogGlowBright = Defaults.FogGlowBright; changed = true;
                            c.FogLampBake = Defaults.FogLampBake;
                        }
                        ImGui.Unindent();
                    }
                }
                if (Ui.Pg("mist")) changed |= DrawFogWeather(p, c);
                if (Ui.Pg("fog"))
                {
                    if (Ui.SmallButton("Reset fog"))
                    {
                        c.FogShadow = Defaults.FogShadow; c.FogHaze = Defaults.FogHaze; c.FogHazeBright = Defaults.FogHazeBright; c.FogHazeG = Defaults.FogHazeG; c.FogHazeAmbient = Defaults.FogHazeAmbient; c.FogReach = Defaults.FogReach;
                        c.FogHistory = Defaults.FogHistory; c.FogQuality = Defaults.FogQuality; c.FogCompare = Defaults.FogCompare; c.FogDebug = Defaults.FogDebug; changed = true;
                        c.FogHazeSunColour = Defaults.FogHazeSunColour; c.FogHazeSunColourStrength = Defaults.FogHazeSunColourStrength;
                        c.FogSkyColour = Defaults.FogSkyColour; c.FogSkyColourStrength = Defaults.FogSkyColourStrength;
                        c.FogLampBright = Defaults.FogLampBright; c.FogLampG = Defaults.FogLampG; c.FogLampNear = Defaults.FogLampNear; c.FogLampShadows = Defaults.FogLampShadows; c.FogGlowBright = Defaults.FogGlowBright;
                        c.FogShadeView = false;
                        c.FogSpellLight = Defaults.FogSpellLight; c.FogSpellLightStrength = Defaults.FogSpellLightStrength; c.FogSpellLightCompare = false;
                        c.FogSpellLightView = false; c.FogSpellPush = Defaults.FogSpellPush; c.FogSpellPushStrength = Defaults.FogSpellPushStrength;
                        c.FogSpellPushHeat = Defaults.FogSpellPushHeat; c.FogSpellPushView = false;
                        c.FogHistoryClamp = Defaults.FogHistoryClamp; c.FogClampWidth = Defaults.FogClampWidth; c.FogMissSamples = Defaults.FogMissSamples; c.FogJumpTest = Defaults.FogJumpTest; c.FogJumpMetres = Defaults.FogJumpMetres; c.FogJumpDegrees = Defaults.FogJumpDegrees;
                        c.FogSmooth = Defaults.FogSmooth; c.FogLampBake = Defaults.FogLampBake;
                        c.FogSmokeLit = Defaults.FogSmokeLit; c.FogSmokeLamps = Defaults.FogSmokeLamps; c.FogSmokeShade = Defaults.FogSmokeShade; c.FogSmokeOwnNight = Defaults.FogSmokeOwnNight; c.FogSmokeView = Defaults.FogSmokeView;
                        c.SceneryFxLit = Defaults.SceneryFxLit; c.SceneryFxStrength = Defaults.SceneryFxStrength; c.SceneryFxView = Defaults.SceneryFxView; c.SceneryFxCompare = Defaults.SceneryFxCompare;
                        c.FogSmokeDeny = ""; c.FogSmokeAllow = "";
                        c.FogGlowFade = Defaults.FogGlowFade; c.FogGlowStrength = Defaults.FogGlowStrength; c.FogGlowNever = ""; c.FogDustFog = Defaults.FogDustFog;
                        c.FogSmokeSelf = Defaults.FogSmokeSelf; c.FogSmokeSelfStrength = Defaults.FogSmokeSelfStrength;
                        c.FogThinSkip = Defaults.FogThinSkip; c.FogThinBelow = Defaults.FogThinBelow;
                        ResetFogWeather(c);
                    }
                    if (ImGui.IsItemHovered()) Ui.Tip("Puts the fog's settings back to their defaults, including smoke lit by the fog (off) and its \"Never light\" and "
                        + "\"Also light\" lists (emptied: copy them first).");
                }
                ImGui.Unindent();
            }
            return changed;
        }

        private static bool DrawSkyWeather(Plugin p, Configuration c)
        {
            var changed = false;
            if (Ui.Pg("weather")) { Ui.Heading("Weather changes##sky"); changed |= DrawWeatherRamp(p, c); }
            if (Ui.Pg("weather")) { changed |= DrawOvercast(p, c); }
            if (Ui.Pg("sky")) { changed |= DrawSkyAir(p, c) | DrawStars(p, c); }
            if (Ui.Pg("sky")) { Ui.Heading("Clouds##sky"); changed |= DrawSunMoonGaps(p, c) | DrawClouds(p, c); }
            if (Ui.Pg("weather")) { changed |= DrawWeatherFx(p, c); }
            if (Ui.Pg("weather")) { changed |= DrawWeatherLayers(p, c); }
            if (Ui.Pg("air")) { changed |= DrawWind(p, c); }
            if (Ui.Pg("air")) { changed |= DrawAir(p, c); }
            return changed;
        }

        private static void ResetFogWeather(Configuration c)
        {
            c.FogWeatherFog = (float[])Defaults.FogWeatherFog.Clone();
            c.FogWeatherHaze = (float[])Defaults.FogWeatherHaze.Clone();
            c.FogWeatherMist = (float[])Defaults.FogWeatherMist.Clone();
            c.FogMorningMist = Defaults.FogMorningMist; c.FogMistHeight = Defaults.FogMistHeight; c.FogMistLevel = Defaults.FogMistLevel; c.FogMistFlight = Defaults.FogMistFlight;
            c.FogRolling = Defaults.FogRolling; c.FogRollStrength = Defaults.FogRollStrength; c.FogRollSize = Defaults.FogRollSize; c.FogRollSpeed = Defaults.FogRollSpeed;
            c.FogPools = Defaults.FogPools; c.FogPoolStrength = Defaults.FogPoolStrength; c.FogPoolFill = Defaults.FogPoolFill; c.FogPoolWater = Defaults.FogPoolWater; c.FogPoolReach = Defaults.FogPoolReach;
            c.FogPoolsTerrain = Defaults.FogPoolsTerrain;
            c.FogPoolsFloors = Defaults.FogPoolsFloors; c.FogPoolsFloorsSecond = Defaults.FogPoolsFloorsSecond;
            c.FogFluid = Defaults.FogFluid; c.FogFluidStrength = Defaults.FogFluidStrength; c.FogFluidClose = Defaults.FogFluidClose; c.FogFluidCurl = Defaults.FogFluidCurl;
            c.FogFluidSize = Defaults.FogFluidSize; c.FogFluidEdgeSoft = Defaults.FogFluidEdgeSoft;
            c.FogFluidView = Defaults.FogFluidView;
            c.FogFluidScenery = Defaults.FogFluidScenery; c.FogFluidBanks = Defaults.FogFluidBanks; c.FogFine = Defaults.FogFine;
            c.FogFineDensity = Defaults.FogFineDensity; c.FogFineHeight = Defaults.FogFineHeight; c.FogFineWisps = Defaults.FogFineWisps;
            c.FogFineWispsVary = Defaults.FogFineWispsVary;
            c.FogFineBright = Defaults.FogFineBright; c.FogFineCompare = Defaults.FogFineCompare;
            c.FogDrift = Defaults.FogDrift; c.FogDriftSize = Defaults.FogDriftSize; c.FogDriftSpeed = Defaults.FogDriftSpeed; c.FogOwnWind = Defaults.FogOwnWind; c.FogWindDir = Defaults.FogWindDir; c.FogWindSpeed = Defaults.FogWindSpeed;
            c.FogGameShafts = Defaults.FogGameShafts;
            c.FogMistSteady = Defaults.FogMistSteady; c.FogFluidAlong = Defaults.FogFluidAlong;
            c.FogFloorEased = Defaults.FogFloorEased;
        }

        private static float[] FogArray(float[]? a, float def)
        {
            var n = Plugin.FogWeatherNames.Length;
            if (a != null && a.Length == n) return a;
            var r = new float[n];
            for (var i = 0; i < n; ++i) r[i] = a != null && i < a.Length ? a[i] : def;
            return r;
        }

        private static bool DrawFogWeather(Plugin p, Configuration c)
        {
            var changed = false;
            c.FogWeatherFog = FogArray(c.FogWeatherFog, 1f);
            c.FogWeatherHaze = FogArray(c.FogWeatherHaze, 1f);
            c.FogWeatherMist = FogArray(c.FogWeatherMist, 0f);

            Ui.Heading("Weather fog and mist##mistpage");
            changed |= Ui.Checkbox("The weather's fog, ground mist and drifting fog##fog", ref c.FogWeather);
            if (ImGui.IsItemHovered()) Ui.Tip("The weather sets how thick the haze and ground mist are, and they drift with the wind.\n"
                + "Cost: Almost free.");
            ImGui.BeginDisabled(!c.FogWeather);
            if (Ui.TreeNode("Per weather##fogw"))
            {
                Ui.TextWrapped("The game's fog, the haze and the ground mist (per km) in each weather. The weather now is marked.");
                var now = Plugin.FogWeatherGroup(p.fogW3Weather);
                if (ImGui.BeginTable("##fogweather", 4, ImGuiTableFlags.SizingStretchProp | ImGuiTableFlags.RowBg))
                {
                    ImGui.TableSetupColumn("Weather", ImGuiTableColumnFlags.WidthStretch, 1.6f);
                    ImGui.TableSetupColumn("Fog x", ImGuiTableColumnFlags.WidthStretch, 1f);
                    ImGui.TableSetupColumn("Haze x", ImGuiTableColumnFlags.WidthStretch, 1f);
                    ImGui.TableSetupColumn("Mist", ImGuiTableColumnFlags.WidthStretch, 1f);
                    ImGui.TableHeadersRow();
                    for (var i = 0; i < Plugin.FogWeatherNames.Length; ++i)
                    {
                        ImGui.TableNextRow();
                        ImGui.TableNextColumn();
                        Ui.TextUnformatted(Plugin.FogWeatherNames[i] + (i == now && p.fogW3Weather >= 0 ? "  (now)" : ""));
                        ImGui.TableNextColumn();
                        ImGui.SetNextItemWidth(-1f);
                        changed |= Ui.SliderFloat($"##fogwf{i}", ref c.FogWeatherFog[i], 0f, 4f, "%.2f");
                        ImGui.TableNextColumn();
                        ImGui.SetNextItemWidth(-1f);
                        changed |= Ui.SliderFloat($"##fogwh{i}", ref c.FogWeatherHaze[i], 0f, 6f, "%.2f");
                        ImGui.TableNextColumn();
                        ImGui.SetNextItemWidth(-1f);
                        changed |= Ui.SliderFloat($"##fogwm{i}", ref c.FogWeatherMist[i], 0f, 200f, "%.0f");
                    }
                    ImGui.EndTable();
                }
                Ui.TreePop();
            }

            Ui.Heading("Ground mist##mistpage");
            changed |= Ui.SliderFloat("Morning mist (per km)##fog", ref c.FogMorningMist, 0f, 200f, "%.0f");
            if (ImGui.IsItemHovered()) Ui.Tip("Extra ground mist at dawn, in every weather (Eorzea time 4:00 to 9:00, thickest around 6:00).");
            changed |= Ui.SliderFloat("Mist height (m)##fog", ref c.FogMistHeight, 0.5f, 30f, "%.1f");
            if (ImGui.IsItemHovered()) Ui.Tip("How high the mist reaches above its level.");
            changed |= Ui.SliderFloat("Mist level (m from your feet)##fog", ref c.FogMistLevel, -20f, 20f, "%.1f");
            if (ImGui.IsItemHovered()) Ui.Tip("Where the mist is thickest. Below 0 it sits in hollows.");
            changed |= Ui.Checkbox("Keep the mist under you while flying##fog", ref c.FogMistFlight);
            if (ImGui.IsItemHovered()) Ui.Tip("While flying, the mist stays on the ground instead of fading out.");

            Ui.Heading("Drifting##mistpage");
            changed |= Ui.SliderFloat("Drifting##fog", ref c.FogDrift, 0f, 1f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("How much the haze and mist break into drifting patches. 0 is even; 1 leaves clear gaps between "
                + "thick wisps. The total amount stays the same.");
            changed |= Ui.SliderFloat("Patch size (m)##fog", ref c.FogDriftSize, 5f, 150f, "%.0f");
            changed |= Ui.SliderFloat("Drift speed (x the wind)##fog", ref c.FogDriftSpeed, 0f, 5f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("1 moves with the game's wind.");
            if (ShowRetired)
            {
                changed |= Ui.Checkbox("Your own wind##fog", ref c.FogOwnWind);
                if (c.FogOwnWind)
                {
                    ImGui.Indent();
                    changed |= Ui.SliderFloat("Toward (degrees: 0 north, 90 east)##fog", ref c.FogWindDir, 0f, 360f, "%.0f");
                    changed |= Ui.SliderFloat("Wind speed (m/s)##fog", ref c.FogWindSpeed, 0f, 15f, "%.1f");
                    ImGui.Unindent();
                }
            }

            if (p.AddonMinorNow >= FogRollAddonMinor)
            {
                Ui.Heading("Rolling mist##mistpage");
                changed |= Ui.Checkbox("Rolling mist##fogroll", ref c.FogRolling);
                if (ImGui.IsItemHovered()) Ui.Tip("The mist lies in large, slow banks that heave and drift.\nCost: small.");
                if (c.FogRolling)
                {
                    ImGui.Indent();
                    changed |= Ui.SliderFloat("Strength##fogroll", ref c.FogRollStrength, 0f, 1f, "%.2f");
                    if (ImGui.IsItemHovered()) Ui.Tip("0 is a flat sheet; 1 is deep banks with clear gaps.");
                    changed |= Ui.SliderFloat("Bank size (m)##fogroll", ref c.FogRollSize, 20f, 400f, "%.0f");
                    changed |= Ui.SliderFloat("Speed (x the wind)##fogroll", ref c.FogRollSpeed, 0f, 5f, "%.2f");
                    if (ImGui.IsItemHovered()) Ui.Tip("1 moves with the game's wind; 0 stands still.");
                    ImGui.Unindent();
                }

                Ui.Heading("Mist in low ground and over water##mistpage");
                changed |= Ui.Checkbox("Mist gathers in low ground and over water##fogpool", ref c.FogPools);
                if (ImGui.IsItemHovered()) Ui.Tip("Mist also fills hollows, valley floors and the water's surface.\nCost: three small passes, 1.3 MB.");
                if (c.FogPools)
                {
                    ImGui.Indent();
                    changed |= Ui.SliderFloat("In low ground (x the mist)##fogpool", ref c.FogPoolStrength, 0f, 3f, "%.2f");
                    changed |= Ui.SliderFloat("How far up it fills##fogpool", ref c.FogPoolFill, 0f, 1.5f, "%.2f");
                    if (ImGui.IsItemHovered()) Ui.Tip("1 fills a hollow to the height of the ground round it; 0.5 half way.");
                    changed |= Ui.SliderFloat("Over water (x the mist)##fogpool", ref c.FogPoolWater, 0f, 3f, "%.2f");
                    if (ImGui.IsItemHovered()) Ui.Tip("Needs \"Planar reflections\" on, to know the water's height.");
                    changed |= Ui.SliderFloat("Surroundings (m)##fogpool", ref c.FogPoolReach, 8f, 64f, "%.0f");
                    if (ImGui.IsItemHovered()) Ui.Tip("Larger finds wide valleys; smaller finds small dips.");
                    if ((p.atmos.Fog157Status & 1u) != 0)
                        Ui.TextDisabled((p.atmos.Fog157Status & 4096u) != 0 ? "Water: square by square (the add-on is marking it)." : "Water: one height for now (no water marked on this map yet, or the add-on is before 1.85.2).");
                    if (p.AddonMinorNow >= MistTerrain.AddonMinor)
                    {
                        changed |= Ui.Checkbox("Its ground from the zone's terrain##fogpool", ref c.FogPoolsTerrain);
                        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Far mist stays put as slopes come into view.\nCost: 0.5 MB.");
                        if (c.FogPoolsTerrain && p.mistTerrain.Line() is { Length: > 0 } mtl)
                        {
                            ImGui.PushTextWrapPos(0f);
                            Ui.TextDisabled(mtl + ((p.atmos.Fog157Status & 2048u) != 0 ? " The add-on is using it." : p.mistTerrain.Sent ? " The add-on isn't using it (yet)." : ""));
                            ImGui.PopTextWrapPos();
                        }
                    }
                    else Ui.TextDisabled($"Its ground from the zone's terrain: needs the ReShade add-on 1.85 (this one is 1.{p.AddonMinorNow % 100:00}).");
                    if (p.RtFloorsAsked)
                        Ui.TextDisabled("Path tracing is on: the mist goes by the ground its rays find.");
                    changed |= Ui.Checkbox("Its ground from the game's collision##fogpool", ref c.FogPoolsFloors);
                    if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("The mist sits on the same floors from every view.\nCost: L"
                        + "ow while it gathers, then nothing.");
                    if (c.FogPoolsFloors)
                    {
                        ImGui.Indent();
                        changed |= Ui.Checkbox("On the other floor too##fogpool", ref c.FogPoolsFloorsSecond);
                        if (ImGui.IsItemHovered()) Ui.Tip("Where one floor lies over another, mist lies on both. Untick if mist shows in mid-air.");
                        ImGui.PushTextWrapPos(0f);
                        Ui.TextDisabled(p.AddonMinorNow < MistFloors.AddonMinor ? $"Needs the ReShade add-on 1.93 (this one is 1.{p.AddonMinorNow % 100:00})." : p.mistFloors.Line(p.mistFeet));
                        ImGui.PopTextWrapPos();
                        ImGui.Unindent();
                    }
                    ImGui.Unindent();
                }
                var rl = FogRollStatusText(p, c, p.atmos);
                if (rl.Length > 0) Ui.TextDisabled(rl);
            }

            if (p.AddonMinorNow >= FogFluidAddonMinor)
            {
                Ui.Heading("Mist that moves round you##mistpage");
                changed |= Ui.Checkbox("The mist moves round you (fluid)##fogfm", ref c.FogFluid);
                if (ImGui.IsItemHovered()) Ui.Tip("Walking through the mist opens a trail that curls closed behind you. Paused in GPose.\n"
                    + "Cost: Medium where there's mist, almost nothing without, and about 10 MB of video memory.");
                if (c.FogFluid)
                {
                    ImGui.Indent();
                    changed |= Ui.SliderFloat("Strength##fogfm", ref c.FogFluidStrength, 0f, 2f, "%.2f");
                    if (ImGui.IsItemHovered()) Ui.Tip("How much you part the mist. 1 leaves a clear trail behind a runner.\nCost: none.");
                    changed |= Ui.SliderFloat("Closes again after (s)##fogfm", ref c.FogFluidClose, 3f, 60f, "%.0f");
                    changed |= Ui.SliderFloat("Curl##fogfm", ref c.FogFluidCurl, 0f, 1f, "%.2f");
                    if (ImGui.IsItemHovered()) Ui.Tip("How much the trail's edges roll into swirls. 0 is smooth.\nCost: tiny.");
                    changed |= Ui.SliderFloat("Size##fogfm", ref c.FogFluidSize, 1f, 2f, "%.2f x", ImGuiSliderFlags.None);
                    if (ImGui.IsItemHovered()) Ui.Tip("How far round you the mist moves (1 is 48 m across).\nCost: none; larger is a little softer.");
                    changed |= Ui.SliderFloat("Edge softness##fogfm", ref c.FogFluidEdgeSoft, 0f, 1f, "%.2f");
                    if (ImGui.IsItemHovered()) Ui.Tip("How gently the moving mist blends into the still mist at its edge.");
                    if (p.AddonMinorNow >= FogFluid2AddonMinor)
                    {
                        changed |= Ui.Checkbox("The scenery blocks the air##fogfm2", ref c.FogFluidScenery);
                        if (ImGui.IsItemHovered()) Ui.Tip("Mist streams round walls, trunks and rocks.\nCost: Almost free, and 2 MB of video memory.");
                        changed |= Ui.Checkbox("The rolling banks move with the air##fogfm2", ref c.FogFluidBanks);
                        if (ImGui.IsItemHovered()) Ui.Tip("The rolling banks swirl behind you and round scenery.\nCost: Almost free, and 4 MB of video memory.");
                    }
                    changed |= Ui.Checkbox("Test view: the air from above##fogfm", ref c.FogFluidView);
                    if (ImGui.IsItemHovered()) Ui.Tip("A square at the top left showing the air round you from above.");
                    ImGui.Unindent();
                }
                var fl = FogFluidStatusText(p, c, p.atmos);
                if (fl.Length > 0) Ui.TextDisabled(fl);
                var fl2 = FogFluid2StatusText(p, c, p.atmos);
                if (fl2.Length > 0) Ui.TextDisabled(fl2);

                if (p.AddonMinorNow >= FogFluid2AddonMinor)
                {
                    Ui.Heading("Fine ground fog##mistpage");
                    ImGui.BeginDisabled(!c.FogFluid);
                    changed |= Ui.Checkbox("Fine ground fog##fogfm2", ref c.FogFine);
                    ImGui.EndDisabled();
                    var fineR = 40f * Math.Clamp(float.IsFinite(c.FogFluidSize) ? c.FogFluidSize : 1f, 1f, 2f);
                    if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                        Ui.Tip($"A crisp low layer with drifting wisps, within {fineR:0} m of you. "
                        + "Needs \"The mist moves round you\".\nCost: Low to Medium (an estimate), and 2 MB of video memory.");
                    if (c.FogFine && c.FogFluid)
                    {
                        ImGui.Indent();
                        changed |= Ui.SliderFloat("Density##fogfine", ref c.FogFineDensity, 0f, 6f, "x%.2f");
                        if (ImGui.IsItemHovered()) Ui.Tip("1 keeps the same amount of mist, only sharper; 2 makes a clear layer.");
                        changed |= Ui.SliderFloat("Height##fogfine", ref c.FogFineHeight, 0.3f, 3f, "%.2f m");
                        changed |= Ui.SliderFloat("Wisps##fogfine", ref c.FogFineWisps, 0f, 1f, "%.2f");
                        if (ImGui.IsItemHovered()) Ui.Tip("0 is smooth; 1 is strong wisps with clear gaps.\nCost: tiny.");
                        changed |= Ui.Checkbox("Break up their 12 m repeat##fogfine", ref c.FogFineWispsVary);
                        if (ImGui.IsItemHovered())
                            Ui.Tip("The wisps' pattern no longer repeats every 12 m, and still air doesn't pulse between two "
                                + "patterns. Untick it to compare with the older wisps.\nCost: one or two more texture reads a "
                                + "step.");
                        changed |= Ui.SliderFloat("Brightness##fogfine", ref c.FogFineBright, 0.25f, 3f, "x%.2f");
                        ImGui.BeginDisabled(p.AddonMinorNow < FogFineHalfAddonMinor);
                        changed |= Ui.Checkbox("At half size (faster)##fogfine", ref c.FogFineHalf);
                        ImGui.EndDisabled();
                        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Faster; the wisps may be a little softer.");
                        changed |= CompareBox("Compare: the left half as before##fogfine", ref c.FogFineCompare);
                        if (ImGui.IsItemHovered()) Ui.Tip("The left half of the picture without the fine ground fog.");
                        ImGui.Unindent();
                    }
                }
            }
            if (ShowRefinements && p.AddonMinorNow >= FogRollAddonMinor)
            {
                Ui.Heading("Steady mist##mistpage");
                ImGui.BeginDisabled(p.AddonMinorNow < MistSteadyAddon);
                changed |= Ui.Checkbox("Steady mist##fogsteady", ref c.FogMistSteady);
                if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                    Ui.Tip("Mist finer than the fog's grid shimmered in upright streaks as the camera moved. Each bit of fog now "
                        + "takes the mist at a point that moves a little every frame, blended with the last frames, "
                        + "except where the mist itself moved.\nCost: Low, and 12 MB of video memory (26 MB at Ultra).");
                changed |= Ui.Checkbox("Moving mist read along the view##fogalong", ref c.FogFluidAlong);
                if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                    Ui.Tip("The mist that moves round you is read at four points along the view in each bit of fog, so its swirls "
                        + "don't shimmer and stay sharp across the view.\nCost: Low, where that mist is.");
                changed |= Ui.Checkbox("Soft mist edges on decks and ledges##fogsec", ref c.FogFloorEased);
                if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                    Ui.Tip("The mist on a deck, bridge or ledge ended in hard 4 m steps. It now eases off between floors at the same "
                        + "level only: a bridge and the road under it never mix.\nCost: Almost free.");
                ImGui.EndDisabled();
            }
            ImGui.EndDisabled();
            if (Ui.SmallButton("Reset the weather's fog##fog")) { var keep = c.FogGameShafts; ResetFogWeather(c); c.FogGameShafts = keep; changed = true; }

            changed |= DrawDust(p, c);
            Ui.Heading("The game's own fog##mistpage");
            changed |= Ui.SliderFloat("The game's own sun shafts##fog", ref c.FogGameShafts, 0f, 1f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("Turns down the game's flat sun shafts, which double up with Lightwarden's. 1 as they are, 0 off.");
            var line = p.FogWeatherStatusText(c, p.atmos);
            if (line.Length > 0) Ui.TextDisabled(line);
            return changed;
        }

        private static bool DrawLighting(Plugin p, Configuration c)
        {
            var changed = false;
            Ui.TextWrapped("These change the game's own lighting. Untick one to get the game's value back.");
            if (p.envHook.LightingFailed)
                WarnText("The lighting controls stopped after an error in the game's environment update (see the Dalamud log); they come back when Lightwarden reloads.");
            if (p.hider.BeforeSceneFailed)
                WarnText("The step right before the scene render stopped after an error (see the Dalamud log): true sun angle, light strengths "
                    + "and capsule shadows now update only at the start of each frame, until Lightwarden reloads.");
            Ui.Separator();
            changed |= Ui.Checkbox("True sun angle: cast the game's shadows from where the sun really is", ref c.TrueSunAngle);
            if (ImGui.IsItemHovered())
                Ui.Tip("Long morning and evening shadows: the game's light follows the sun in the sky instead of its own higher light. Very "
                    + "low angles may shimmer.");
            if (c.TrueSunAngle)
            {
                ImGui.SetNextItemWidth(220);
                changed |= Ui.SliderFloat("Lowest sun angle (degrees)", ref c.SunMinElevation, 3f, 45f, "%.0f");
                ImGui.SetNextItemWidth(220);
                changed |= Ui.SliderFloat("Amount (0 = game, 1 = true sun)", ref c.SunAngleAmount, 0f, 1f, "%.2f");
                Ui.SameLine();
                if (Ui.SmallButton("Reset##sunangle")) { c.SunMinElevation = Defaults.SunMinElevation; c.SunAngleAmount = Defaults.SunAngleAmount; changed = true; }
                var a = p.sunAngle;
                if (p.sunAngleBroken)
                    Ui.TextDisabled("Stopped after an error (see the Dalamud log): the game's own light angle until Lightwarden reloads.");
                else Ui.TextDisabled($"{a.Status}: game light {a.GameElevation:0} deg, visible sun {a.SkyElevation:0} deg, using {a.UsedElevation:0} deg"
                    + (p.beforeSceneBroken[0] ? " (its step right before the scene render stopped after an error; see the Dalamud log)" : ""));
            }
            changed |= Ui.Checkbox("Smooth the sun's movement", ref c.SmoothSun);
            if (ImGui.IsItemHovered())
                Ui.Tip("Glides the sun's light between the game's steps instead of jumping, and jumps on big changes.");
            if (c.SmoothSun)
            {
                ImGui.PushTextWrapPos(0f);
                Ui.TextDisabled(p.sunAngleBroken ? "Stopped after an error (see the Dalamud log): the game's own light until Lightwarden reloads." : p.sunAngle.SmoothStatus);
                ImGui.PopTextWrapPos();
            }
            Ui.Separator();
            changed |= Ui.Checkbox("Smooth dawn and dusk: fade sun/moon light out and back in around 6:00 / 18:00", ref c.SmoothDawnDusk);
            if (c.SmoothDawnDusk)
            {
                ImGui.SetNextItemWidth(220);
                changed |= Ui.SliderFloat("Fade length (Eorzea minutes each side)", ref c.DawnDuskMinutes, 5f, 90f, "%.0f");
                Ui.SameLine();
                if (Ui.SmallButton("Reset##dawndusk")) { c.DawnDuskMinutes = Defaults.DawnDuskMinutes; changed = true; }
                Ui.TextDisabled($"Eorzea time {(int)p.sunAngle.Hours:00}:{(int)(p.sunAngle.Hours % 1f * 60f):00}, light at {p.sunAngle.LightScale * 100f:0}%");
            }
            Ui.Separator();
            changed |= DrawLeaves(p, c);
            Ui.Separator();
            changed |= Ui.Checkbox("Lighting controls", ref c.LightingTweaks);
            if (c.LightingTweaks)
            {
                const string wambTip = "The zone's light-probe light: what lights walls, floors, props and characters where no lamp "
                    + "or sun or moon reaches. Lower makes dim places darker while lamps stay as bright as they are. Also dims "
                    + "reflections of the surroundings. 1.00 = the game's.";
                const string fillTip = "The game's extra fill light that keeps characters readable in the dark. It doesn't reach the "
                    + "background. Lower it together with World ambient so characters don't glow against a darker room.";
                const string camTip = "The game also lights characters with a small light just above the camera, wherever you look from. "
                    + "It lights characters only and ignores shadows (even the moon's), so faces stay readable. At night or in dark places, "
                    + "once Moonlight and World ambient are lower, it's what makes characters glow. Lower it to let characters darken with "
                    + "the scene; its highlight goes with it, and (add-on 1.17.1) skin's own camera light too. 1.00 = the game's. Needs the ReShade add-on 1.15.";
                changed |= Ui.Checkbox("Separate night values (blend with the real sun's height)", ref c.DayNight);
                if (ImGui.IsItemHovered()) Ui.Tip("Day values while the sun is above 4 degrees, night values once it's 8 degrees below "
                    + "the horizon, blended in between (about an Eorzea hour each side of sunrise and sunset).");
                if (c.DayNight)
                {
                    changed |= DayNightRow("World ambient (fill light on everything)", "wamb", ref c.WorldAmbient, ref c.WorldAmbientNight, Defaults.WorldAmbient, Defaults.WorldAmbientNight, wambTip);
                    NowBeside(c, p.worldAmbientNow);
                    Ui.TextDisabled(WorldAmbientStatusText(p.bridge, c, p.worldAmbientNow));
                    changed |= DayNightRow("Character fill (extra light on characters only)", "amb", ref c.AmbientStrength, ref c.AmbientStrengthNight, Defaults.AmbientStrength, Defaults.AmbientStrengthNight, fillTip);
                    NowBeside(c, p.lighting.AmbientStrengthScale);
                    changed |= DrawSkinFill(c);
                    changed |= DayNightRow("Camera light (from your view, on characters only)", "camlight", ref c.CameraLight, ref c.CameraLightNight, Defaults.CameraLight, Defaults.CameraLightNight, camTip);
                    NowBeside(c, p.camLightNow);
                    Ui.TextDisabled(CameraLightStatusText(p, c));
                    changed |= DrawEyes(p, c);
                    changed |= DrawFaintGlows(p, c);
                    changed |= DrawShineEyeEmissive(p, c);
                    changed |= DrawFollow(p, c);
                }
                else
                {
                    ImGui.SetNextItemWidth(220);
                    changed |= Ui.SliderFloat("World ambient (fill light on everything)", ref c.WorldAmbient, 0f, 2f, "%.2f");
                    if (ImGui.IsItemHovered()) Ui.Tip(wambTip);
                    Ui.SameLine();
                    if (Ui.SmallButton("Reset##wamb")) { c.WorldAmbient = Defaults.WorldAmbient; changed = true; }
                    Ui.TextDisabled(WorldAmbientStatusText(p.bridge, c, p.worldAmbientNow));
                    ImGui.SetNextItemWidth(220);
                    changed |= Ui.SliderFloat("Character fill (extra light on characters only)", ref c.AmbientStrength, 0f, 2f, "%.2f");
                    if (ImGui.IsItemHovered()) Ui.Tip(fillTip);
                    Ui.SameLine();
                    if (Ui.SmallButton("Reset##amb")) { c.AmbientStrength = Defaults.AmbientStrength; changed = true; }
                    changed |= DrawSkinFill(c);
                    ImGui.SetNextItemWidth(220);
                    changed |= Ui.SliderFloat("Camera light (from your view, on characters only)", ref c.CameraLight, 0f, 2f, "%.2f");
                    if (ImGui.IsItemHovered()) Ui.Tip(camTip);
                    Ui.SameLine();
                    if (Ui.SmallButton("Reset##camlight")) { c.CameraLight = Defaults.CameraLight; changed = true; }
                    Ui.TextDisabled(CameraLightStatusText(p, c));
                    changed |= DrawEyes(p, c);
                    changed |= DrawFaintGlows(p, c);
                    changed |= DrawShineEyeEmissive(p, c);
                }
                changed |= DrawHouseShade(p, c);
                ImGui.SetNextItemWidth(220);
                changed |= Ui.SliderFloat("Moonlight (the light at night)", ref c.Moonlight, 0f, 2f, "%.2f");
                if (ImGui.IsItemHovered()) Ui.Tip("Brightness of the moon's light. The game lights the world with the moon from 18:00 to 6:00 "
                    + "(and in dark weather). Lower = darker nights; lamps keep their brightness. 1.00 = the game's.");
                Ui.SameLine();
                if (Ui.SmallButton("Reset##moon")) { c.Moonlight = Defaults.Moonlight; changed = true; }
                ImGui.SetNextItemWidth(220);
                changed |= Ui.SliderFloat("Lights without a lamp, at night##nightlampless", ref c.NightLampLess, 0f, 1f, "%.2f");
                if (ImGui.IsItemHovered()) Ui.Tip("Placed lights with no lamp at them (street fills, floating glows) at this strength at night. 1 the game's.");
                Ui.SameLine();
                if (Ui.SmallButton("Reset##nightlampless")) { c.NightLampLess = Defaults.NightLampLess; changed = true; }
                if (c.NightLampLess < 0.995f) Ui.TextDisabled(NightDimStatusText(p, c));
                changed |= Ui.Checkbox("A light by a glowing part keeps its light at night##nightbyglow", ref c.NightKeepByGlow);
                if (ImGui.IsItemHovered()) Ui.Tip("A light by a lit window keeps its light at night, since it stands in for the window's glow. Needs \"Lamps light the "
                    + "room from their glow\".");
                if (c.NightKeepByGlow)
                {
                    changed |= DrawByGlowDist(c, "night");
                    Ui.TextDisabled(!c.Enabled || !c.GiLamps ? "\"Lamps light the room from their glow\" is off: no glowing parts are known, so nothing is kept."
                        : c.NightLampLess >= 0.995f ? "The night dimming above is at 1.00: nothing is dimmed, so nothing to keep."
                        : $"{p.lampBake.KeptByGlow} light(s) near you kept by a glowing part.");
                }
                changed |= Ui.Checkbox("Lights at 0 are truly off##trulyoff", ref c.LightsTrulyOff);
                if (ImGui.IsItemHovered()) Ui.Tip("A light turned down to 0 also loses its shadow maps and isn't drawn, so it costs nothing.");
                if (c.LightsTrulyOff && p.atmos.TryReadGiLamps(out var tro) && (tro.Status & 32u) != 0)
                    Ui.TextDisabled($"The add-on skipped {tro.DarkDraws} light draw(s) of lights at 0 last frame.");
                ImGui.SetNextItemWidth(220);
                changed |= Ui.SliderFloat("Fake highlights (the game's painted-on shine)", ref c.FakeSpecular, 0f, 2f, "%.2f");
                if (ImGui.IsItemHovered()) Ui.Tip(FakeSpecTip);
                Ui.SameLine();
                if (Ui.SmallButton("Reset##fakespec")) { c.FakeSpecular = Defaults.FakeSpecular; changed = true; }
                Ui.TextDisabled(FakeSpecStatusText(p));
                changed |= DrawArea(p, c);
                if (c.DayNight)
                {
                    var a = p.sunAngle;
                    var sun = float.IsFinite(a.SkyElevation) ? $"sun {a.SkyElevation:0} deg" : "sun position unknown, using the clock";
                    Ui.TextDisabled(c.FollowLight && float.IsFinite(p.followRaw) && !p.followCompare
                        ? $"Now {p.nightNow * 100f:0}% night ({sun}); following the light, {p.threeNight * 100f:0}% of the way to your night values: world ambient {p.worldAmbientNow * p.areaAmbientNow:0.00}, character fill {p.lighting.AmbientStrengthScale:0.00}, camera light {p.camLightNow:0.00}"
                        : $"Now {p.nightNow * 100f:0}% night ({sun}): world ambient {p.worldAmbientNow * p.areaAmbientNow:0.00}, character fill {p.lighting.AmbientStrengthScale:0.00}, camera light {p.camLightNow:0.00}");
                }
                ImGui.SetNextItemWidth(220);
                changed |= Ui.SliderFloat("Shadow tint (lower = warmer, higher = cooler)", ref c.ShadowCoolness, 0f, 3f, "%.2f");
                Ui.SameLine();
                if (Ui.SmallButton("Reset##tint")) { c.ShadowCoolness = Defaults.ShadowCoolness; changed = true; }
                changed |= Ui.Checkbox("Ease sudden lighting changes", ref c.SmoothLighting);
                if (c.SmoothLighting)
                {
                    ImGui.SetNextItemWidth(220);
                    changed |= Ui.SliderFloat("Ease time (seconds)", ref c.SmoothLightingSeconds, 0.2f, 5f, "%.1f");
                    Ui.SameLine();
                    if (Ui.SmallButton("Reset##ease")) { c.SmoothLightingSeconds = Defaults.SmoothLightingSeconds; changed = true; }
                }
                var l = p.lighting;
                Ui.TextDisabled($"Game: ambient {l.GameAmbient:0.00}, tint {l.GameTint:0.00}");
            }
            changed |= DrawBetterNoise(p, c);
            changed |= DrawSceneLights(p, c);
            return changed;
        }

        internal static readonly string[] SceneViewNames =
        {
            "Normal picture",
            "Opaque pass only (no reflections, fog, transparents)",
            "Glowing parts only",
            "Only what's added after the opaque pass",
            "No light buffers (sun, moon and lamps removed)",
            "Ambient occlusion only (Lightwarden's AO, grey)",
        };

        private static bool DrawSceneLights(Plugin p, Configuration c)
        {
            var changed = false;
            Ui.Separator();
            if (!Ui.CollapsingHeader("What lights this place: tests")) return false;
            if (!Ui.Indexing) p.sceneLightsShown = true;
            var sl = p.sceneLights;
            Ui.TextWrapped("Tests switch one kind of light off until you untick them (never saved). Tick them one at a time: "
                + "the one that takes a light away is where that light comes from.");
            var t1 = p.testSunMoonOff;
            if (Ui.Checkbox("Test: sun and moon off", ref t1)) p.testSunMoonOff = t1;
            if (ImGui.IsItemHovered()) Ui.Tip("The environment's sun and moon light (the main light with real shadows) goes to 0. Settles in about a second.");
            var t2 = p.testFillOff;
            if (Ui.Checkbox("Test: environment fill colour off", ref t2)) p.testFillOff = t2;
            if (ImGui.IsItemHovered()) Ui.Tip("A flat fill colour some environments add (EnvState + 0x38, 0 in most zones; its value is shown below).");
            var t3 = p.testWorldAmbientOff;
            if (Ui.Checkbox("Test: world ambient off (light probes and the game's environment reflections)", ref t3)) p.testWorldAmbientOff = t3;
            if (ImGui.IsItemHovered()) Ui.Tip("Test: turns the zone's fill light and the game's cubemap reflections to 0. Tick the reflections test too to take "
                + "them out of Lightwarden's reflections.");
            var t4 = sl.AllOffTest;
            if (Ui.Checkbox("Test: every placed light off (lamps and fill lights)", ref t4)) sl.AllOffTest = t4;
            if (ImGui.IsItemHovered()) Ui.Tip("Every light the game's designers placed in the zone goes dark, lamps included.");
            var t4s = sl.SpecOffTest;
            if (Ui.Checkbox("Test: every placed light's specular highlights off (\"spec\" flag)", ref t4s)) sl.SpecOffTest = t4s;
            if (ImGui.IsItemHovered()) Ui.Tip("Placed lights keep lighting surfaces but stop making shiny highlights on them. "
                + "If a bright, view-dependent sheen goes away, it is a placed light's specular.");
            var t4f = p.testFakeSpecOff;
            if (Ui.Checkbox("Test: the game's fake highlights off", ref t4f)) p.testFakeSpecOff = t4f;
            if (ImGui.IsItemHovered()) Ui.Tip("Test: removes the shine the game paints on every surface from fixed directions. To keep it lower, use Fake "
                + "highlights in the Lighting controls.");
            var t5 = p.testGiOff;
            if (Ui.Checkbox("Test: Lightwarden GI off (bounce, effect and glow light)", ref t5)) p.testGiOff = t5;
            if (ImGui.IsItemHovered()) Ui.Tip("Everything Lightwarden's GI adds goes: the bounce light, and the light from effects and glowing "
                + "surfaces. Shows how much of a place they light.");
            var t6 = p.testReflOff;
            if (Ui.Checkbox("Test: Lightwarden reflections off (the game's own instead)", ref t6)) p.testReflOff = t6;
            var view = p.sceneView;
            ImGui.SetNextItemWidth(330);
            if (Ui.BeginCombo("View##sceneview", SceneViewNames[Math.Clamp(view, 0, SceneViewNames.Length - 1)]))
            {
                for (var i = 0; i < SceneViewNames.Length; i++)
                    if (ImGui.Selectable(SceneViewNames[i], i == view)) p.sceneView = i;
                ImGui.EndCombo();
            }
            if (ImGui.IsItemHovered()) Ui.Tip("Replaces the picture to show where light comes from (opaque pass, glowing parts, after-pass, no lights, AO only). "
                + "Compare shapes, not brightness.");
            if (p.sceneView != 0 && p.bridge != null)
            {
                var st = p.bridge.SceneDebugStatus;
                var on = p.sceneView == 4 ? (st & 2) != 0 : (st & 1) != 0;
                Ui.SameLine();
                Ui.TextDisabled(on ? "(showing)" : p.sceneView == 5 ? "(not applied: needs Lightwarden's AO running and the add-on 1.146)"
                    : "(not applied: needs the GI or reflections capture)");
            }
            var lc = p.lighting;
            Func<int, string> V = i => lc.GameValue(i).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            Ui.TextDisabled($"Environment here: sun {V(0)} {V(1)} {V(2)}, moon {V(3)} {V(4)} {V(5)}, fill colour {V(6)} {V(7)} {V(8)}, "
                + $"0x44 {V(9)}, ambient {V(10)}, tint {V(11)}, 0x50 {V(12)} {V(13)} {V(14)} {V(15)}");
            Ui.TextDisabled("The game's placed lights, to edit: the Light editor page.");
            return changed;
        }

        private static bool DrawLightEditor(Plugin p, Configuration c)
        {
            var changed = false;
            if (!Ui.Indexing) p.sceneLightsShown = true;
            var sl = p.sceneLights;
            if (p.sceneLightsBroken) { Ui.TextDisabled("Placed lights: turned off after an error (see the Dalamud log)."); return changed; }
            Help("The game's placed lights: lamps, and fill lights that light a whole room, station or street evenly. "
                + "Most fill lights cast no shadows, so they shine through walls, floors and ceilings. Listed: the lights whose range "
                + "reaches you or the camera, brightest here first. Strength per light, saved for this zone; 1.00 = the game's. "
                + "A copy of a zone's map (the game plays many quest cutscenes and solo duties in one) uses the zone's.");
            var list = sl.NearList;
            var zone = p.SettingsZoneNow();
            if (zone != p.lightZone)
                Ui.TextDisabled($"Here (zone {p.lightZone}) is a copy of {p.ZoneName(zone)}'s map: its light edits apply here, and edits made here are saved for it.");
            Ui.TextDisabled($"{list.Count} light(s) reach you, {sl.Total} in the scene (scene objects walked: {sl.NodesVisited:N0}, in {sl.LastScanMs:0.00} ms at the last scan).");
            if (Ui.Checkbox("Use the light edits##lightedits", ref c.LightEditsOn)) { p.lightSettingsDirty = true; changed = true; }
            if (ImGui.IsItemHovered()) Ui.Tip("Off: every lamp is as the game has it, in all zones, and your own lights are gone. The edits stay saved for when you tick it again.\nCost: none.");
            var pick = p.lightPick;
            if (Ui.Checkbox("Pick lights in the picture##lightpick", ref pick)) { p.lightPick = pick; if (!pick) p.lightPickKey = ""; }
            if (ImGui.IsItemHovered()) Ui.Tip("Marks every placed light within 80 m in the game's picture. Click the one nearest the pointer to edit it; "
                + "right-click turns it off or on.\nYellow: the game's strength. Orange: changed. Red ring: off. Not saved; works with this window closed.\nCost: none.");
            Ui.SameLine();
            ImGui.BeginDisabled(!c.LampBake);
            changed |= Ui.Checkbox("Show the lights' kinds##lampbake", ref c.LampBakeShow);
            ImGui.EndDisabled();
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Marks each light near you by kind: green at a lamp, cyan beside one, yellow between two, grey none."
                + "\nNeeds \"Baked shadows for every lamp\" (Shadows > Lamp shadows).");
            changed |= p.DrawOwnLightsControls();
            var shown = 0;
            foreach (var e in list)
            {
                if (shown >= 30) { Ui.TextDisabled($"... and {list.Count - shown} more (farther or dimmer)"); break; }
                shown++;
                var what = $"{SceneLights.ShapeText(e.Shape)}{(e.AsPoint ? " as a point" : "")}, {e.Distance:0} m away, {(e.Height >= 0 ? "+" : "")}{e.Height:0} m up, range {e.Range:0}, "
                    + $"intensity {e.GameIntensity:0.##}, colour {e.Color.X:0.##} {e.Color.Y:0.##} {e.Color.Z:0.##}, {SceneLights.ShadowText(e.Flags)}"
                    + (e.Visible ? "" : ", hidden");
                if (e.Moving)
                {
                    Ui.TextDisabled("(moving, can't be saved) " + what);
                    continue;
                }
                var str = e.Strength;
                var set = false;
                if (p.lightPickKey.Length > 0 && e.Key == p.lightPickKey) { Ui.TextColored(new Vector4(0.3f, 0.9f, 1f, 1f), ">"); Ui.SameLine(); }
                if (Ui.SmallButton((str > 0.001f ? "Off" : "On ") + "##lb" + e.Key)) { str = str > 0.001f ? 0f : 1f; set = true; }
                Ui.SameLine();
                ImGui.SetNextItemWidth(110);
                if (Ui.SliderFloat("##ls" + e.Key, ref str, 0f, 1.5f, "%.2f")) set = true;
                Ui.SameLine();
                if (e.UserShadows && !e.ShadowTest) Ui.TextDisabled("(your shadows) ");
                else if (e.Auto && e.ShadowApplied && !e.ShadowTest) Ui.TextDisabled("(lamp shadows) ");
                else if (e.CastsShadows && !e.ShadowApplied) Ui.TextDisabled("(shadows) ");
                else
                {
                    var sh = e.ShadowTest;
                    if (Ui.Checkbox("shadow##lsh" + e.Key, ref sh)) e.ShadowTest = sh;
                    if (ImGui.IsItemHovered()) Ui.Tip("Test: gives this light the game's character and object shadow flags. Try one lamp first; each renders a shadow map.");
                }
                if (SceneLights.IsSpot(e))
                {
                    Ui.SameLine();
                    var ap = e.AsPoint;
                    if (Ui.Checkbox("point##lap" + e.Key, ref ap)) { SetLightAsPoint(p, c, zone, e, ap); changed = true; }
                    if (ImGui.IsItemHovered()) Ui.Tip(AsPointTip);
                }
                var zk0 = SceneLights.ZoneKey(zone, e.Key);
                bool own; float ownV;
                lock (p.settingsLock) own = c.LightStrength.TryGetValue(zk0, out ownV);
                if (e.DimTarget < 0.999f)
                {
                    Ui.SameLine();
                    if (Ui.SmallButton("Keep##lk" + e.Key)) { lock (p.settingsLock) c.LightStrength[zk0] = 1f; p.lightSettingsDirty = true; p.zoneEditsDirty = true; changed = true; }
                    if (ImGui.IsItemHovered()) Ui.Tip("No lamp at this light: dimmed at night (Lights without a lamp, at night). Keep it at the game's strength.");
                }
                else if (own && MathF.Abs(ownV - 1f) < 0.005f && c.NightLampLess < 0.995f)
                {
                    Ui.SameLine();
                    if (Ui.SmallButton("Dim##ld" + e.Key)) { lock (p.settingsLock) c.LightStrength.Remove(zk0); p.lightSettingsDirty = true; p.zoneEditsDirty = true; changed = true; }
                    if (ImGui.IsItemHovered()) Ui.Tip("Kept at the game's strength: let the night dimming have it again (if it has no lamp).");
                }
                Ui.SameLine();
                var whatNow = what + (e.DimTarget < 0.999f ? $", no lamp: {e.DimTarget:0.00} at night" : "");
                if (e.HasUserEdit || e.ShadowTest || e.DimTarget < 0.999f) Ui.TextUnformatted(whatNow);
                else Ui.TextDisabled(whatNow);
                if (set) { SetLightStrength(p, c, zone, e, str); changed = true; }
            }
            int here;
            var prefix = SceneLights.ZoneKey(zone, "");
            lock (p.settingsLock) here = c.LightStrength.Keys.Count(k => k.StartsWith(prefix, StringComparison.Ordinal));
            if (here > 0)
            {
                Ui.TextDisabled($"Light edits in this zone: {here} (changes the game made to their strength since: {sl.GameChanges:N0})");
                Ui.SameLine();
                if (Ui.SmallButton("Reset this zone##lights"))
                {
                    lock (p.settingsLock)
                        foreach (var k in c.LightStrength.Keys.Where(k => k.StartsWith(prefix, StringComparison.Ordinal)).ToList()) c.LightStrength.Remove(k);
                    foreach (var e in sl.FoundList)
                    {
                        e.Strength = 1f; e.AsPoint = false;
                        e.HasTint = false; e.RangeScale = 1f; e.UserShadows = false; e.Move = Vector3.Zero;
                    }
                    p.lightSettingsDirty = true;
                    p.zoneEditsDirty = true;
                    changed = true;
                }
            }
            return changed;
        }

        private static bool DrawArea(Plugin p, Configuration c)
        {
            var changed = false;
            const string tip = "The game lights every part of an outdoor zone with its sun and moon, covered and underground parts too "
                + "(the Tertium under Garlemald), and some of them don't block it. These multiply the sun's and the moon's light "
                + "only while you're in this area; 1.00 = as everywhere else. Saved for this area.";
            if (p.areaBroken) { Ui.TextDisabled("Area lighting: turned off after an error (see the Dalamud log)."); return false; }
            if (p.areaKey.Length == 0) { Ui.TextDisabled("Area lighting: not in the world right now."); return false; }
            Ui.TextDisabled($"This area: {Area.Label(p.areaSet)}");
            if (ImGui.IsItemHovered()) Ui.Tip(p.areaSet.Length > 0 ? p.areaSet : "No environment set of its own: the zone's outdoor lighting.");
            changed |= DrawOutdoorAirChoice(p, c, "area");
            AreaLightSetting? a;
            lock (p.settingsLock) c.AreaLights.TryGetValue(p.areaKey, out a);
            var sun = a?.Sun ?? 1f;
            var moon = a?.Moon ?? 1f;
            var amb = a?.Ambient ?? 1f;
            var fake = a?.FakeSpec ?? 1f;
            var edited = false;
            ImGui.SetNextItemWidth(220);
            edited |= Ui.SliderFloat("Sunlight in this area", ref sun, 0f, 1.5f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip(tip);
            ImGui.SetNextItemWidth(220);
            edited |= Ui.SliderFloat("Moonlight in this area", ref moon, 0f, 1.5f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip(tip + " Multiplies the Moonlight setting above.");
            ImGui.SetNextItemWidth(220);
            edited |= Ui.SliderFloat("World ambient in this area", ref amb, 0f, 1.5f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("Multiplies World ambient (the light-probe fill light and the game's environment reflections) "
                + "only while you're in this area, on top of the day/night values above. Needs the ReShade add-on. Saved for this area.");
            ImGui.SetNextItemWidth(220);
            edited |= Ui.SliderFloat("Fake highlights in this area", ref fake, 0f, 1.5f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("Multiplies Fake highlights (above) only while you're in this area. "
                + "Needs the ReShade add-on. Saved for this area.");
            Ui.SameLine();
            if (Ui.SmallButton("Reset##area")) { sun = 1f; moon = 1f; amb = 1f; fake = 1f; edited = true; }
            int others;
            lock (p.settingsLock)
            {
                if (edited)
                {
                    if (MathF.Abs(sun - 1f) < 0.005f && MathF.Abs(moon - 1f) < 0.005f && MathF.Abs(amb - 1f) < 0.005f && MathF.Abs(fake - 1f) < 0.005f) c.AreaLights.Remove(p.areaKey);
                    else c.AreaLights[p.areaKey] = new AreaLightSetting { Sun = sun, Moon = moon, Ambient = amb, FakeSpec = fake };
                    p.zoneEditsDirty = true;
                    changed = true;
                }
                others = c.AreaLights.Count - (c.AreaLights.ContainsKey(p.areaKey) ? 1 : 0);
            }
            if (others > 0) Ui.TextDisabled($"Areas with their own settings elsewhere: {others}");
            return changed;
        }

        private static readonly int[] SunMapSizes = { 2048, 4096, 8192, 16384 };
        private static readonly int[] LampMapSizes = { 2048, 4096, 8192, 16384 };
        private static readonly int[] SceneryMapSizes = { 4096, 8192, 16384 };
        private static readonly string[] CascadeModes = { "The game's own", "Dynamic (scaled to the map's size)" };

        private static bool SizeCombo(string label, ref int value, int[] sizes, string gameNote)
        {
            var changed = false;
            ImGui.SetNextItemWidth(200);
            var shown = Plugin.MapSize(value, sizes[0]);
            if (Ui.BeginCombo(label, shown == sizes[0] ? $"{shown} ({gameNote})" : shown.ToString()))
            {
                foreach (var v in sizes)
                    if (ImGui.Selectable(v == sizes[0] ? $"{v} ({gameNote})" : v.ToString(), v == shown)) { value = v; changed = true; }
                ImGui.EndCombo();
            }
            return changed;
        }

        private static bool DrawShadowMaps(Plugin p, Configuration c)
        {
            var changed = false;
            Ui.Heading("Shadow map sizes");
            Help("How big the game's shadow maps are: a size for each kind, within your card's memory. The sun keeps 16384 and the "
                + "lamps' maps get what they use.\nAnother plugin that sizes the game's shadow maps must be off first (Dalamud's "
                + "plugin installer): both change the same part of the game, and Lightwarden leaves the maps alone while one is "
                + "loaded.\nChanging a size remakes the maps (a short pause).");
            Ui.TextDisabled(ShadowMapsStatusText(p, c));
            changed |= Ui.Checkbox("Lightwarden sizes the shadow maps##shadowmaps", ref c.ShadowMaps);
            if (c.ShadowMaps)
            {
                ImGui.Indent();
                changed |= SizeCombo("Sun##shadowmapsun", ref c.ShadowMapSun, SunMapSizes, "the game's High");
                if (ImGui.IsItemHovered()) Ui.Tip("The sun's shadow map size (five zones and your character's close-up). 16384 is 1 GB, 8192 is 384 MB.");
                changed |= SizeCombo("Lamps on characters##shadowmaplamps", ref c.ShadowMapLamps, LampMapSizes, "the game's High");
                if (ImGui.IsItemHovered()) Ui.Tip("Each of the 20 shadowed lamps' maps of characters (and anything that moves). Sharper "
                    + "lamp shadow maps (Lamp shadows, below) gives the nearest lamps up to half of this a face. 8192: 2.5 GB for all 20; "
                    + "16384: 10 GB.");
                changed |= SizeCombo("Lamps on scenery##shadowmapscenery", ref c.ShadowMapScenery, SceneryMapSizes, "the game's High");
                if (ImGui.IsItemHovered()) Ui.Tip("The shadows the shadowed lamps cast on the scenery: a quarter of this a face for the 4 "
                    + "nearest lamps, an eighth for the other 16 (at most 1024), kept four times over (one per frame in flight). 8192: 1 GB, 16384: 2.5 GB.");
                changed |= Ui.Checkbox("Keep within video memory##shadowmapfit", ref c.ShadowMapFit);
                if (ImGui.IsItemHovered()) Ui.Tip("If these sizes would exceed your video memory, shrinks lamp maps first, then scenery, then the sun.");
                changed |= Ui.Checkbox("Lamps on characters at 16384 in GPose##shadowmapgpose", ref c.ShadowMapGposeLamps);
                if (ImGui.IsItemHovered()) Ui.Tip("The sharpest lamp shadows for GPose; the maps are remade going in and out (a short pause each time).");
                ImGui.SetNextItemWidth(240);
                var cm = Math.Clamp(c.ShadowCascades, 0, CascadeModes.Length - 1);
                if (Ui.BeginCombo("Sun's zones##shadowcascades", CascadeModes[cm]))
                {
                    for (var i = 0; i < CascadeModes.Length; i++)
                        if (ImGui.Selectable(CascadeModes[i], i == cm)) { c.ShadowCascades = i; changed = true; }
                    ImGui.EndCombo();
                }
                if (ImGui.IsItemHovered()) Ui.Tip("How far each of the sun's five shadow zones reaches. Dynamic suits big maps: the zones are scaled to the map's "
                    + "size, with wider blending between them.");
                ImGui.SetNextItemWidth(240);
                changed |= Ui.SliderFloat("Reach##shadowcascadereach", ref c.ShadowCascadeReach, 0.5f, 2f, "x%.2f");
                if (ImGui.IsItemHovered()) Ui.Tip("x the zones' distances. Lower: sharper near you, the seams between zones closer. Higher: the reverse.");
                Ui.SameLine();
                if (Ui.SmallButton("Reset##shadowcascadereach")) { c.ShadowCascadeReach = Defaults.ShadowCascadeReach; changed = true; }
                Ui.TextDisabled(ShadowMapsMemoryText(p));
                ImGui.Unindent();
            }
            changed |= DrawSunTurns(p, c);
            changed |= DrawAhead(p, c);
            changed |= DrawIdleResources(p, c);
            changed |= DrawJoints(p, c);
            changed |= DrawHelpers(p, c);
            changed |= DrawDrawList(p, c);
            changed |= DrawDriving(p, c);
            changed |= DrawCardLimit(p, c);
            changed |= DrawGameCopies(p, c);
            return changed;
        }

        private static string ShadowMapsStatusText(Plugin p, Configuration c)
        {
            var sm = p.shadowMaps;
            if (!sm.Installed) return sm.Status;
            if (p.betterShadowsLoaded)
                return c.ShadowMaps ? "Another plugin is sizing the shadow maps: Lightwarden leaves them to it. Turn that plugin off (plugin installer) to use these."
                                    : "Off. Another plugin is sizing the shadow maps.";
            if (!c.Enabled || !c.ShadowMaps) return "Off: the game's own sizes.";
            if (sm.Waiting) return "Starting: waiting for the add-on's video memory reading (up to 10 s)...";
            if (!sm.Active) return "Starting...";
            var f = sm.SizeFields();
            var text = $"On: sun {f.Item1} x {f.Item2}, lamps on characters {f.Item5}, on scenery {f.Item3} and {f.Item7} x {f.Item8}.";
            if (sm.Fitted) text += " Smaller than asked, " + sm.FitNote + ".";
            if (sm.Error.Length > 0) text += " Last problem: " + sm.Error + ".";
            return text;
        }

        private static string ShadowMapsMemoryText(Plugin p)
        {
            var sm = p.shadowMaps;
            var counts = sm.CurrentCounts();
            var text = $"Shadow maps now: {sm.CurrentMb(counts) / 1024.0:0.0} GB.";
            if (p.atmos.TryReadVram(out var v) && v.Fresh)
                text += $" The game's video memory: {v.UsageMb / 1024.0:0.0} of {v.BudgetMb / 1024.0:0.0} GB on the card (Windows' budget), "
                    + $"{v.SysUsageMb / 1024.0:0.0} GB in system memory.";
            else text += " Video memory: needs add-on 1.17.";
            return text;
        }

        private static bool DrawShadows(Plugin p, Configuration c)
        {
            var changed = false;
            if (Ui.Pg("sun"))
            {
                changed |= DrawShadowMaps(p, c);
                Ui.Heading("Soft sun shadows");
                Help("Replaces the game's sun shadows on the Weak and Strong Shadow Softening settings: sharp where an object "
                    + "touches the surface, softer the farther it is from what it shadows. Use Weak or Strong in the game's settings; "
                    + "Strongest keeps the game's own (blurrier) soft shadows.");
                Ui.TextDisabled(SoftShadowStatusText(p.bridge));
                changed |= Ui.Checkbox("Soft sun shadows", ref c.SoftShadows);
                if (ImGui.IsItemHovered()) Ui.Tip("Sun and moon shadows soften with distance from whatever casts them, as real shadows do.\nCost: Heavy.");
                Ui.SameLine();
                changed |= CompareBox("Compare (left half: game, right half: Lightwarden)", ref c.SoftShadowCompare);
                changed |= Ui.SliderFloat("Sun size", ref c.SoftShadowSize, 0.1f, 3f, "%.2f");
                if (ImGui.IsItemHovered()) Ui.Tip("How fast shadows soften with distance. 1.00 = the game's own Strongest setting. The real sun is about 0.36.");
                Ui.SameLine();
                if (Ui.SmallButton("Game##sunsize")) { c.SoftShadowSize = 1f; changed = true; }
                Ui.SameLine();
                if (Ui.SmallButton("Real sun##sunsize")) { c.SoftShadowSize = 0.36f; changed = true; }
                changed |= Ui.SliderFloat("Sharpest edge (shadow-map texels)", ref c.SoftShadowSharpest, 0.5f, 4f, "%.2f");
                if (ImGui.IsItemHovered()) Ui.Tip("Smallest blur, used where an object touches the surface. Lower keeps tiny shadows (frills, cuffs); higher hides jagged edges.");
                changed |= Ui.SliderFloat("Softest at (metres from the object)", ref c.SoftShadowMaxDistance, 1f, 20f, "%.1f m");
                if (ImGui.IsItemHovered()) Ui.Tip("Shadows stop getting softer beyond this distance from the object casting them. Larger looks more natural on long shadows, costs a little more.");
                var byRays = RaysRest(p, RaysPart.Sun, true);
                ImGui.SetNextItemWidth(220);
                var q = Math.Clamp(c.SoftShadowQuality, 0, SoftShadowQualities.Length - 1);
                if (Ui.BeginCombo("Quality##softshadow", SoftShadowQualities[q]))
                {
                    foreach (var i in SoftShadowQualityOrder)
                        if (ImGui.Selectable(SoftShadowQualities[i], i == q)) { c.SoftShadowQuality = i; changed = true; }
                    ImGui.EndCombo();
                }
                RaysEnd(byRays);
                byRays = RaysRest(p, RaysPart.SunSmooth);
                changed |= Ui.Checkbox("Denoise soft edges##softshadow", ref c.SoftShadowDenoise);
                if (ImGui.IsItemHovered()) Ui.Tip("Smooths each soft shadow edge over part of its own width, halving the grain.");
                RaysEnd(byRays);
                byRays = RaysRest(p, RaysPart.Sun);
                changed |= Ui.Checkbox("Change the noise every frame (best with DLAA/DLSS/TAA)", ref c.SoftShadowTemporal);
                if (ShowRefinements)
                {
                    changed |= Ui.Checkbox("Exact placement##softshadow", ref c.SoftShadowExact);
                    if (ImGui.IsItemHovered()) Ui.Tip("Puts shadows where they really fall on surfaces the sun hits at a shallow angle, without the game's nudge.");
                }
                changed |= Ui.Checkbox("Rays towards the sun##softshadow", ref c.SoftShadowRays);
                if (ImGui.IsItemHovered()) Ui.Tip("Every pixel sends rays across the sun's disc, so each part of a shadow gets the softness of its own caster's height. "
                    + "Grainier and slower than the filter (about 1.2-1.7x its time).");
                Ui.TextDisabled(SoftShadowRaysStatusText(c, p.bridge));
                RaysEnd(byRays);
                if (Ui.CollapsingHeader("Bias (if you see shadow acne or detached shadows)"))
                {
                    byRays = RaysRest(p, RaysPart.Sun);
                    changed |= Ui.SliderFloat("Slope bias", ref c.SoftShadowSlopeBias, 0f, 2f, "%.2f");
                    if (ImGui.IsItemHovered()) Ui.Tip("Raise if sloped surfaces show stripes or speckles; lower if contact shadows go missing.");
                    changed |= Ui.SliderFloat("Constant bias (mm)", ref c.SoftShadowBiasMm, 0f, 20f, "%.1f");
                    changed |= Ui.SliderFloat("Caster offset: characters (game = 1.00)", ref c.SoftShadowCasterBias, 0f, 1.5f, "%.2f");
                    if (ImGui.IsItemHovered()) Ui.Tip("How far the game pushes characters from the sun in their close-up shadow map. Lower restores tiny shadows; too low "
                        + "brings speckles. About 0.2 with Low-poly edges on.");
                    changed |= Ui.SliderFloat("Low-poly edges on characters (mm)", ref c.SoftShadowCharaLift, 0f, 5f, "%.1f");
                    if (ImGui.IsItemHovered()) Ui.Tip("Lifts the shadow test off characters' flat polygons where the sun grazes them, so facets don't shadow each other. 0 "
                        + "off.");
                    RaysEnd(byRays);
                    byRays = RaysRest(p, RaysPart.SunAndLamps);
                    changed |= Ui.SliderFloat("Caster offset: world and lamps (game = 1.00)", ref c.SoftShadowCasterBiasWorld, 0f, 1.5f, "%.2f");
                    RaysEnd(byRays);
                    if (ImGui.IsItemHovered()) Ui.Tip("Caster offset for the world's sun cascades and lamp shadows. Keep at 1.00; below about 0.75 terrain gets blocky "
                        + "self-shadowing.");
                    if (Ui.SmallButton("Reset bias")) { c.SoftShadowSlopeBias = Defaults.SoftShadowSlopeBias; c.SoftShadowBiasMm = Defaults.SoftShadowBiasMm; c.SoftShadowCasterBias = Defaults.SoftShadowCasterBias; c.SoftShadowCasterBiasWorld = Defaults.SoftShadowCasterBiasWorld; c.SoftShadowCharaLift = Defaults.SoftShadowCharaLift; changed = true; }
                }
                if (ShowRefinements)
                {
                    changed |= Ui.Checkbox("Even soft edges##softshadow", ref c.SunEvenEdges);
                    if (ImGui.IsItemHovered()) Ui.Tip("Makes a soft shadow edge one even ramp from shadow to sun, instead of a dark core with a band round it. Soft "
                        + "edges look a little lighter.\nCost: none.");
                    if (c.SunEvenEdges)
                    {
                        Ui.SameLine();
                        ImGui.SetNextItemWidth(160);
                        changed |= Ui.SliderFloat("Strength##evenedges", ref c.SunEvenEdgesStrength, 0f, 1f, "%.2f");
                        if (ImGui.IsItemHovered()) Ui.Tip("0 = as the game does it (the share squared), 1 = fully even.");
                        if (p.AddonMinorNow < EvenEdgesAddonMinor) Ui.TextDisabled($"(needs the ReShade add-on 1.167; this one is {AddonVer(p.AddonMinorNow)})");
                    }
                }
                var microRests = RaysRest(p, RaysPart.Micro, true);
                changed |= Ui.Checkbox("Micro-shadowing##softshadow", ref c.MicroShadows);
                if (ImGui.IsItemHovered()) Ui.Tip("Lightwarden's AO also darkens direct sunlight a little in creases and folds. Needs Lightwarden's AO on.");
                Ui.SameLine();
                ImGui.SetNextItemWidth(160);
                changed |= Ui.SliderFloat("Strength##microshadow", ref c.MicroShadowStrength, 0f, 1f, "%.2f");
                RaysEnd(microRests);
                if (ShowRefinements)
                {
                    if (c.MicroShadows)
                    {
                        ImGui.Indent();
                        ImGui.BeginDisabled(!c.SoftShadowDenoise);
                        changed |= Ui.Checkbox("Keep it crisp inside soft edges##microafter", ref c.MicroShadowsAfterDenoise);
                        ImGui.EndDisabled();
                        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Keeps crease darkening crisp inside soft shadows after \"Denoise soft edges\" smooths them. Needs \"Denoise soft "
                            + "edges\".\nCost: none.");
                        if (c.MicroShadowsAfterDenoise && c.SoftShadowDenoise)
                        {
                            ImGui.Indent();
                            ImGui.SetNextItemWidth(160);
                            changed |= Ui.SliderFloat("How much##microafter", ref c.MicroShadowsAfterStrength, 0f, 1f, "%.2f");
                            if (ImGui.IsItemHovered()) Ui.Tip("0: smoothed with the shadow, as before. 1: fully after the smoothing.\nCost: none.");
                            var microCmp = p.microAfterCompare;
                            if (CompareBox("Compare (left half as before)##microafter", ref microCmp)) p.microAfterCompare = microCmp;
                            if (p.AddonMinorNow < MicroAfterAddonMinor) Ui.TextDisabled($"(needs the ReShade add-on 1.185; this one is {AddonVer(p.AddonMinorNow)})");
                            ImGui.Unindent();
                        }
                        ImGui.Unindent();
                    }
                }

                Ui.Heading("Contact shadows (part of the sun shadow)");
                Help("Small shadows where things touch (fingers, straps, hair against skin), computed from the game's depth "
                    + "inside the sun shadow, so they only block sunlight and not the fill light. Replaces the FFXIV Contact Shadows "
                    + "ReShade effect: turn that one off. Needs Soft sun shadows on.");
                byRays = RaysRest(p, RaysPart.SunContact, true);
                changed |= Ui.Checkbox("Contact shadows", ref c.SunContactShadows);
                changed |= Ui.SliderFloat("Length (m)##contact", ref c.SunContactLength, 0.02f, 0.5f, "%.2f");
                if (ImGui.IsItemHovered()) Ui.Tip("How far from the surface it looks for something blocking the sun. Short = only tight contact. "
                    + "Its edge softens with the gap by Sun size, like the rest of the sun's shadow.");
                changed |= Ui.SliderFloat("Strength##contact", ref c.SunContactStrength, 0f, 1f, "%.2f");
                changed |= Ui.SliderFloat("Object thickness (m)##contact", ref c.SunContactThickness, 0.02f, 0.5f, "%.2f");
                if (ImGui.IsItemHovered()) Ui.Tip("How thick things in front of the ray are assumed to be. Lower if thin objects cast shadows that are too long.");
                changed |= DrawContactByDistance(p, "contact", ref c.SunContactByDistance, ref c.SunContactShare);
                RaysEnd(byRays);
                changed |= DrawRealThickness(p, c);
                byRays = RaysRest(p, RaysPart.SunContact);
                changed |= Ui.SliderFloat("Max distance (m)##contact", ref c.SunContactMaxDistance, 5f, 150f, "%.0f");
                if (ShowRefinements)
                {
                    if (p.AddonMinorNow < ShadowReviewAddonMinor) ImGui.BeginDisabled();
                    changed |= Ui.Checkbox("Finer near the contact##contactfine", ref c.SunContactFine);
                    if (p.AddonMinorNow < ShadowReviewAddonMinor) ImGui.EndDisabled();
                    if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("The search's steps sit closer together near the surface and further "
                        + "apart away from it, so straps, fingers and folds that touch get crisper contact shadows. The same number of steps.\n"
                        + "Cost: none.");
                }
                RaysEnd(byRays);
                if (Ui.SmallButton("Reset contact")) { c.SunContactLength = Defaults.SunContactLength; c.SunContactStrength = Defaults.SunContactStrength; c.SunContactThickness = Defaults.SunContactThickness; c.SunContactMaxDistance = Defaults.SunContactMaxDistance; changed = true;  c.SunContactFine = Defaults.SunContactFine; }
                Ui.Separator();
            }

            if (Ui.Pg("lamp"))
            {
                changed |= DrawLampShadows(p, c);
                Ui.Separator();
            }

            if (Ui.Pg("ao"))
            {
                Ui.Heading("Ambient occlusion (replaces the game's GTAO)");
                Ui.TextWrapped("Darkens the fill light where things meet. Keep the game's Screen Space Ambient Occlusion on GTAO.");
                Ui.TextDisabled(AoStatusText(p.bridge, c.Ao && c.Enabled));
                changed |= Ui.Checkbox("Lightwarden ambient occlusion", ref c.Ao);
                if (p.RaysDo(RaysPart.AoSkin))
                    Ui.TextWrapped("Path tracing brings the shade now, and it goes in through this AO, so leave it on. The AO itself is drawn on people "
                        + "alone, for \"No shine in creases\". Untick that, and it rests.");
                else if (p.RaysDo(RaysPart.Gi) && !p.RaysDo(RaysPart.Ao))
                    Ui.TextWrapped("Path tracing brings the shade now, and it goes in through this AO, so leave it on. Its own work is left for "
                        + "people, leaves and grass, micro-shadowing and fine creases. \"Lightwarden's AO rests beside the rays\", on the Path tracing "
                        + "page, ends that too.");
                var byRays = RaysRest(p, RaysPart.Ao, true, " Leave \"Lightwarden ambient occlusion\" on: the rays' shade goes in through it.");
                changed |= Ui.SliderFloat("Radius (m)##ao", ref c.AoRadius, 0.1f, 5f, "%.2f");
                changed |= Ui.SliderFloat("Amount##ao", ref c.AoAmount, 0f, 4f, "%.2f");
                if (ImGui.IsItemHovered()) Ui.Tip("Above 1 it gets darker along a curve (2: the AO squared, 4: to the fourth power). "
                    + "0 = only the game's AO, scaled by the slider below.\nCost: none at any setting.");
                changed |= Ui.SliderFloat("Keep game AO##ao", ref c.AoGame, 0f, 1f, "%.2f");
                if (ImGui.IsItemHovered()) Ui.Tip("How much of the game's own AO (fine crevices, mortar lines) to keep on top of Lightwarden's. 0: Lightwarden's "
                    + "only; 1: both fully.\nCost: none.");
                changed |= Ui.SliderFloat("Thickness##ao", ref c.AoThickness, 0.1f, 4f, "%.2f");
                if (ImGui.IsItemHovered()) Ui.Tip("Bitmask modes: how thick objects are assumed to be. Lower = less darkening behind thin things.");
                changed |= Ui.SliderFloat("Ignore shallow creases (degrees)##ao", ref c.AoCrease, 0f, 15f, "%.1f");
                if (ImGui.IsItemHovered()) Ui.Tip("Anything rising less than this angle over a surface hides nothing of it, so the AO doesn't draw seams along shallow "
                    + "creases. 6 to start; 0 off.\nCost: none.");
                if (ShowRefinements)
                {
                    changed |= Ui.Checkbox("Smoother AO on characters##ao", ref c.AoSmoothChara);
                    if (ImGui.IsItemHovered()) Ui.Tip("On characters, the AO follows the smooth surface the game shades with, so the model's triangles don't show on faces "
                        + "and arms. Contact shade is kept.\nCost: next to nothing.");
                    if (c.AoSmoothChara)
                    {
                        ImGui.Indent();
                        changed |= Ui.Checkbox("Compare (left half: as before)##aosmooth", ref c.AoSmoothCharaCompare);
                        if (ImGui.IsItemHovered()) Ui.Tip("The left half of the picture has the characters' AO worked out the old way, the right half "
                            + "the smoother way. Costs nothing.");
                        ImGui.Unindent();
                    }
                    changed |= Ui.Checkbox("Smoother AO on the ground##ao", ref c.AoSmoothGround);
                    if (ImGui.IsItemHovered()) Ui.Tip("AO on the ground leans to the smooth surface the game shades it with, so big terrain triangles don't show as "
                        + "patches.\nCost: small.");
                    if (c.AoSmoothGround)
                    {
                        ImGui.Indent();
                        changed |= Ui.SliderFloat("How much##aoground", ref c.AoSmoothGroundAmount, 0.1f, 1f, "%.2f");
                        if (ImGui.IsItemHovered()) Ui.Tip("1 = as smooth as on characters. 0.4 to start. Costs the same at any setting.");
                        changed |= Ui.Checkbox("Compare (left half: as before)##aoground", ref c.AoSmoothGroundCompare);
                        if (ImGui.IsItemHovered()) Ui.Tip("The left half of the picture has the ground's AO worked out the old way, the right half "
                            + "the smoother way. Costs nothing.");
                        ImGui.Unindent();
                    }
                    if (AoFoliageShown)
                    {
                    ImGui.BeginDisabled(p.AddonMinorNow < AoFoliageAddon);
                    changed |= Ui.SliderFloat("On grass and small plants##ao", ref c.AoGrass, 0f, 2f, "x %.2f");
                    if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("The AO's strength on grass, as a share of the "
                        + "Amount above. Lower it if grass looks blotchy or too dark; the ground under it keeps its AO.\nCost: none.");
                    changed |= Ui.SliderFloat("On tree and bush leaves##ao", ref c.AoLeaves, 0f, 2f, "x %.2f");
                    if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("The AO's strength on the leaves of trees and "
                        + "bushes, as a share of the Amount above.\nCost: none.");
                    ImGui.EndDisabled();
                    }
                }
                changed |= Ui.SliderFloat("Fade distance (m)##ao", ref c.AoFade, 10f, 500f, "%.0f");
                var aq = Math.Clamp(c.AoQuality, 0, AoQualities.Length - 1);
                ImGui.SetNextItemWidth(220);
                if (Ui.BeginCombo("Quality##ao", AoQualities[aq]))
                {
                    for (var i = 0; i < AoQualities.Length; i++)
                        if (ImGui.Selectable(AoQualities[i], i == aq)) { c.AoQuality = i; changed = true; }
                    ImGui.EndCombo();
                }
                var am = Math.Clamp(c.AoMode, 0, AoModes.Length - 1);
                ImGui.SetNextItemWidth(280);
                if (Ui.BeginCombo("Method##ao", AoModes[am]))
                {
                    for (var i = 0; i < AoModes.Length; i++)
                        if (ImGui.Selectable(AoModes[i], i == am)) { c.AoMode = i; changed = true; }
                    ImGui.EndCombo();
                }
                changed |= Ui.Checkbox("Smooth (edge-aware filter)##ao", ref c.AoFilter);
                if (ShowRetired)
                {
                    changed |= Ui.Checkbox("Steadier over time##ao", ref c.AoTemporal);
                    if (ImGui.IsItemHovered()) Ui.Tip("Blends each frame's AO with the last ones: steadier, with more detail. Contact shadows under fast movers can lag a "
                        + "frame.");
                }
                RaysEnd(byRays);
                if (Ui.SmallButton("Reset AO")) { c.AoRadius = Defaults.AoRadius; c.AoAmount = Defaults.AoAmount; c.AoThickness = Defaults.AoThickness; c.AoCrease = Defaults.AoCrease; c.AoFade = Defaults.AoFade; c.AoQuality = Defaults.AoQuality; c.AoMode = Defaults.AoMode; c.AoFilter = Defaults.AoFilter; c.AoGame = Defaults.AoGame; c.AoTemporal = Defaults.AoTemporal; changed = true; }
            }
            return changed;
        }

        private static readonly string[] LampShadowKinds = { "Scenery and characters", "Characters only" };

        private static bool DrawLampShadows(Plugin p, Configuration c)
        {
            var changed = false;
            Ui.Heading("Lamp shadows");
            Help("Most of the game's lamps cast no shadows, so their light goes through walls, crates and people. This "
                + "switches the game's own lamp shadows on for the few lamps that light the spot around you and the camera most. "
                + "Each shadowed lamp makes the game draw a shadow map for it: the scenery once when the lamp is picked, "
                + "characters every frame. Lamps are picked a few metres before you walk into their light and kept a little "
                + "after you leave it, so the switch happens out of sight.");
            changed |= Ui.Checkbox("Shadows on the nearest lamps", ref c.LampShadows);
            if (ImGui.IsItemHovered()) Ui.Tip("Lamps, torches and windows near you cast proper shadows.\nCost: Varies with how many lamps are near; more in crowds.");
            ImGui.SetNextItemWidth(220);
            changed |= Ui.SliderInt("Lamps##lampsh", ref c.LampShadowCount, 1, SceneLights.MaxLamps);
            if (ImGui.IsItemHovered()) Ui.Tip("How many lamps get shadows at a time (the game has 20 slots in all). More costs frame rate in a crowd.");
            var kind = Math.Clamp(c.LampShadowKind, 0, LampShadowKinds.Length - 1);
            ImGui.SetNextItemWidth(220);
            if (Ui.BeginCombo("Shadows from##lampsh", LampShadowKinds[kind]))
            {
                for (var i = 0; i < LampShadowKinds.Length; i++)
                    if (ImGui.Selectable(LampShadowKinds[i], i == kind)) { c.LampShadowKind = i; changed = true; }
                ImGui.EndCombo();
            }
            if (ImGui.IsItemHovered()) Ui.Tip("Characters only: cheapest, keeps the game's AO. Scenery and characters: walls and crates block the light too, and lit "
                + "corners get brighter.");
            if (c.LampShadowKind == 0)
            {
                changed |= Ui.Checkbox("Find each lamp's fixture##lampfix", ref c.LampFixtureAuto);
                if (ImGui.IsItemHovered()) Ui.Tip("Lamps inside a fixture (a lantern's box, a crystal) cast character shadows only, so the fixture doesn't black out "
                    + "their light. Needs the add-on.");
                if (!c.LampFixtureAuto)
                {
                    ImGui.SetNextItemWidth(220);
                    changed |= Ui.SliderFloat("Lantern clearance##lampsh", ref c.LampShadowClearance, 0.1f, 2f, "%.2f m");
                    if (ImGui.IsItemHovered()) Ui.Tip("Things nearer the lamp than this stay out of its shadow map, so a lantern's walls don't block its light.");
                }
                else
                {
                    ImGui.Indent();
                    changed |= Ui.Checkbox("Clear small fixtures instead##lampfixclear", ref c.LampFixtureClear);
                    if (ImGui.IsItemHovered()) Ui.Tip("Lamps in small fixtures keep their scenery shadows, at the price of straight-edged wedges on the floor round them.");
                    ImGui.Unindent();
                    var fixtureNote = FixtureStatusText(p, c);
                    if (fixtureNote.Length > 0)
                    {
                        Ui.TextDisabled(fixtureNote);
                        if (ImGui.IsItemHovered())
                        {
                            var details = p.sceneLights.FixtureDetails();
                            if (details.Length > 0) Ui.Tip(details);
                        }
                    }
                }
            }
            ImGui.SetNextItemWidth(220);
            changed |= Ui.SliderFloat("Skip lights reaching farther than##lampsh", ref c.LampShadowMaxRange, 5f, 60f, "%.0f m");
            if (ImGui.IsItemHovered()) Ui.Tip("Lights with a longer range are usually fill lights that light a whole room or street "
                + "evenly. Shadows on those leave big dark patches.");
            Ui.SameLine();
            if (Ui.SmallButton("Reset##lampsh")) { c.LampShadowCount = Defaults.LampShadowCount; c.LampShadowKind = Defaults.LampShadowKind; c.LampShadowMaxRange = Defaults.LampShadowMaxRange; c.LampShadowClearance = Defaults.LampShadowClearance; c.LampFixtureAuto = Defaults.LampFixtureAuto; c.LampFixtureClear = Defaults.LampFixtureClear; changed = true; }
            Ui.TextDisabled(LampShadowStatusText(p, c));
            Ui.Spacing();
            changed |= Ui.Checkbox("Baked shadows for every lamp##lampbake", ref c.LampBake);
            if (ImGui.IsItemHovered()) Ui.Tip("Every lamp near you gets scenery shadows baked once from the zone's shapes, so they never switch on and off.\nCost: a "
                + "one-time bake per lamp; reading is part of lamp shadows.");
            if (c.LampBake)
            {
                ImGui.Indent();
                ImGui.SetNextItemWidth(220);
                changed |= Ui.SliderFloat("Lamps within##lampbake", ref c.LampBakeReach, 10f, 80f, "%.0f m");
                if (ImGui.IsItemHovered()) Ui.Tip("Lamps this far from the camera or your character are baked (96 at most, 3 MB each at 512).");
                changed |= Ui.Checkbox("Lights between two lamps: shadows from each##lampbake", ref c.LampBakeBetween);
                if (ImGui.IsItemHovered()) Ui.Tip("Some places light two lamps with one light between them. Its shadows are baked from each lamp's "
                    + "position and averaged, so shadows fall away from the lamps you see. Off: those lights get no baked shadows.");
                changed |= Ui.Checkbox("Lights without a lamp too##lampbake", ref c.LampBakeNoLamp);
                if (ImGui.IsItemHovered()) Ui.Tip("Lights with no lamp near them (art-directed light, or a lamp built into a wall) get baked "
                    + "shadows from where the light is. Off: they light as the game does.");
                changed |= Ui.Checkbox("Leaves, fences and lattices: their shapes##lampbakecut", ref c.LampBakeCutOuts);
                if (ImGui.IsItemHovered()) Ui.Tip("Leaves, fences and lattices cast the shadow of what you see, with light through the gaps. Lamps are baked again when "
                    + "this changes.");
                if (c.LampBakeCutOuts && p.atmos.AddonMinor < LampBake.CutAddonMinor)
                    Ui.TextDisabled("This needs the ReShade add-on 1.11 (it's older: they cast nothing).");
                changed |= Ui.Checkbox("The ground casts too (terrain)##lampbaketerrain", ref c.LampBakeTerrain);
                if (ImGui.IsItemHovered()) Ui.Tip("Outdoors, the terrain casts in the baked lamp shadows too, so light doesn't pass through hills. More to bake on "
                    + "entering a zone; nothing per frame.");
                if (c.LampBakeTerrain && p.lampBake is { } tb && tb.TerrainStatus.Length > 0)
                {
                    ImGui.PushTextWrapPos(0f);
                    Ui.TextDisabled(tb.TerrainLine);
                    ImGui.PopTextWrapPos();
                }
                changed |= Ui.Checkbox("Soft##lampbake", ref c.LampBakeSoft);
                if (ImGui.IsItemHovered()) Ui.Tip("Softened by Lamp size (below), sharp where things touch. Off: one comparison per pixel (hard edges, cheapest).");
                Ui.SameLine();
                var faces = new[] { 256, 512, 1024 };
                var fi = Array.IndexOf(faces, c.LampBakeFace);
                if (fi < 0) fi = 1;
                ImGui.SetNextItemWidth(120);
                if (Ui.BeginCombo("Detail##lampbakeface", faces[fi].ToString(System.Globalization.CultureInfo.InvariantCulture)))
                {
                    for (var i = 0; i < faces.Length; i++)
                        if (ImGui.Selectable(faces[i].ToString(System.Globalization.CultureInfo.InvariantCulture), i == fi)) { c.LampBakeFace = faces[i]; changed = true; }
                    ImGui.EndCombo();
                }
                if (ImGui.IsItemHovered()) Ui.Tip("Each baked lamp's shadow map, texels per side of its cube: 512 is about 2 cm at 5 m. 1024 takes four "
                    + "times the memory (12 MB a lamp), so only the nearest 26 or so fit. Lamps are baked again when this changes.");
                if (ShowRefinements)
                {
                    changed |= Ui.Checkbox("Shadows closer to what casts them##lampbakecloser", ref c.LampBakeCloser);
                    if (ImGui.IsItemHovered()) Ui.Tip("Baked lamp shadows start closer to the foot of what casts them. Watch for speckles on floors far from a "
                        + "lamp.\nCost: none to speak of.");
                    if (c.LampBakeCloser)
                    {
                        ImGui.Indent();
                        ImGui.SetNextItemWidth(160);
                        changed |= Ui.SliderFloat("How much##lampbakecloser", ref c.LampBakeCloserStrength, 0f, 1f, "%.2f");
                        if (ImGui.IsItemHovered()) Ui.Tip("0: the margin as before. 1: halved where the light falls straight on. Lower it if speckles show.\nCost: none.");
                        var lcCmp = p.lampCloserCompare;
                        if (CompareBox("Compare (left half as before)##lampbakecloser", ref lcCmp)) p.lampCloserCompare = lcCmp;
                        if (p.AddonMinorNow < LookStackAddonMinor) Ui.TextDisabled($"(needs the ReShade add-on 1.186; this one is {AddonVer(p.AddonMinorNow)})");
                        ImGui.Unindent();
                    }
                }
                changed |= CompareBox("Compare (left half: without)##lampbake", ref c.LampBakeCompare);
                Ui.SameLine();
                changed |= Ui.Checkbox("Baked only (grey)##lampbake", ref c.LampBakeView);
                Ui.TextDisabled(LampBakeStatusText(p, c));
                p.lampBake.CopyOverlay(p.lampBakeOverlay);
                var look = p.haveSnapshot ? p.current.CameraLookAt : Vector3.Zero;
                var best = -1;
                var bestD = 6f;
                for (var i = 0; i < p.lampBakeOverlay.Count; i++)
                {
                    var d = Vector3.Distance(p.lampBakeOverlay[i].Pos, look);
                    if (d < bestD) { bestD = d; best = i; }
                }
                if (best >= 0)
                {
                    var o = p.lampBakeOverlay[best];
                    Ui.TextUnformatted($"Light nearest where you look ({bestD:0.0} m): {LampBake.KindName(o.Kind)}, " +
                        (p.lampBake.IsClosedIn(o.Key) ? "closed in by the shapes around it: left to the game (Always bakes it anyway)." : o.Baked ? "baked." : "not baked."));
                    var zk = SceneLights.ZoneKey(p.SettingsZoneNow(), o.GameKey);
                    int ov;
                    lock (p.settingsLock) ov = c.LampBakeOverride.TryGetValue(zk, out var v) ? v : 0;
                    if (Ui.RadioButton("Auto##lampbakeov", ov == 0)) { lock (p.settingsLock) c.LampBakeOverride.Remove(zk); p.zoneEditsDirty = true; changed = true; }
                    Ui.SameLine();
                    if (Ui.RadioButton("Always##lampbakeov", ov == 1)) { lock (p.settingsLock) c.LampBakeOverride[zk] = 1; p.zoneEditsDirty = true; changed = true; }
                    Ui.SameLine();
                    if (Ui.RadioButton("Never##lampbakeov", ov == 2)) { lock (p.settingsLock) c.LampBakeOverride[zk] = 2; p.zoneEditsDirty = true; changed = true; }
                    if (ImGui.IsItemHovered()) Ui.Tip("This light's baked shadows in this zone: Auto by its kind, Always, or Never. Saved per zone.");
                }
                ImGui.Unindent();
            }
            ImGui.SetNextItemWidth(220);
            var softRests = RaysRest(p, RaysPart.Lamps, true);
            changed |= Ui.SliderInt("Soft lookups for the nearest##lampcost", ref c.LampSoftNearest, 0, 32, c.LampSoftNearest == 0 ? "every lamp" : "%d lamps");
            if (ImGui.IsItemHovered()) Ui.Tip("Only the nearest lamps get soft lookups; the rest get the game's cheaper one. 0 every lamp.");
            RaysEnd(softRests);
            ImGui.SetNextItemWidth(220);
            changed |= Ui.SliderInt("Full map size for the nearest##lampcost", ref c.LampMapNearest, 0, 20, c.LampMapNearest == 0 ? "every lamp" : "%d lamps");
            if (ImGui.IsItemHovered()) Ui.Tip("Only this many lamps nearest the camera get full Map size for character shadows; the rest at most x2. 0: every "
                + "lamp (very heavy in a crowd).");
            Ui.Spacing();
            changed |= Ui.Checkbox("Soft lamp shadows", ref c.SoftLampShadows);
            if (ImGui.IsItemHovered()) Ui.Tip("Lightwarden draws every shadowed lamp's light with soft shadows: sharp where things touch, softer farther away. Needs "
                + "the add-on.");
            Ui.SameLine();
            changed |= CompareBox("Compare (left half: the game's, right half: Lightwarden's)##lampcmp", ref c.SoftLampCompare);
            ImGui.SetNextItemWidth(220);
            var cm = c.LampSize * 200f;
            if (Ui.SliderFloat("Lamp size##lampsize", ref cm, 0f, 30f, "%.1f cm")) { c.LampSize = cm / 200f; changed = true; }
            if (ImGui.IsItemHovered()) Ui.Tip("How wide a lamp's glowing part is (candle 2 cm, lantern 10 cm). Wider gives softer shadows. 0 no softening.");
            ImGui.SetNextItemWidth(220);
            changed |= Ui.SliderFloat("Sharpest edge (shadow-map texels)##lampsharp", ref c.LampSharpest, 0f, 4f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("The smallest blur, where an object touches the surface. Hides stair-steps of coarse shadow maps. Lower keeps "
                + "tiny shadows crisp.");
            var byRays = RaysRest(p, RaysPart.Lamps);
            var lq = Math.Clamp(c.LampQuality, 0, LampQualities.Length - 1);
            ImGui.SetNextItemWidth(220);
            if (Ui.BeginCombo("Quality##lampq", LampQualities[lq]))
            {
                for (var i = 0; i < LampQualities.Length; i++)
                    if (ImGui.Selectable(LampQualities[i], i == lq)) { c.LampQuality = i; changed = true; }
                ImGui.EndCombo();
            }
            if (ImGui.IsItemHovered()) Ui.Tip("Samples per pixel. The noise changes every frame when Change the noise every frame "
                + "(Soft sun shadows) is on, which DLAA, DLSS and TAA smooth out.");
            Ui.SameLine();
            if (Ui.SmallButton("Reset##lampsoft")) { c.LampSize = Defaults.LampSize; c.LampSharpest = Defaults.LampSharpest; c.LampQuality = Defaults.LampQuality; changed = true; }
            RaysEnd(byRays);
            byRays = RaysRest(p, RaysPart.Lamps);
            changed |= Ui.Checkbox("Lamp contact shadows##lampcontact", ref c.LampContact);
            if (ImGui.IsItemHovered()) Ui.Tip("Small contact shadows where things touch, from the screen's depth, for what lamp shadow maps are too coarse to catch. "
                + "Needs the add-on.");
            if (c.LampContact)
            {
                ImGui.SetNextItemWidth(220);
                changed |= Ui.SliderFloat("Length (m)##lampcontact", ref c.LampContactLength, 0.02f, 0.5f, "%.2f");
                if (ImGui.IsItemHovered()) Ui.Tip("How far from the surface it looks for something between it and the lamp. Short = only tight contact. "
                + "Its edge softens with the gap by Lamp size, like the rest of the lamp's shadow.");
                ImGui.SetNextItemWidth(220);
                changed |= Ui.SliderFloat("Strength##lampcontact", ref c.LampContactStrength, 0f, 1f, "%.2f");
                ImGui.SetNextItemWidth(220);
                changed |= Ui.SliderFloat("Object thickness (m)##lampcontact", ref c.LampContactThickness, 0.02f, 0.5f, "%.2f");
                if (ImGui.IsItemHovered()) Ui.Tip("How thick things in front of the ray are taken to be. Lower if thin objects cast shadows that are too long.");
                changed |= DrawContactByDistance(p, "lampcontact", ref c.LampContactByDistance, ref c.LampContactShare);
                Ui.TextDisabled("Real thickness for characters: " + (c.ContactRealThickness ? "on" : "off") + " (set under the sun's contact shadows); in these shadows: "
                    + (c.ContactRealThickness && c.GiLampsCharaRealThickness ? "on" : "off") + ".");
                ImGui.SetNextItemWidth(220);
                changed |= Ui.SliderFloat("Max distance (m)##lampcontact", ref c.LampContactMaxDistance, 5f, 100f, "%.0f");
                Ui.SameLine();
                if (Ui.SmallButton("Reset##lampcontact"))
                {
                    c.LampContactLength = Defaults.LampContactLength; c.LampContactStrength = Defaults.LampContactStrength; c.LampContactThickness = Defaults.LampContactThickness; c.LampContactMaxDistance = Defaults.LampContactMaxDistance;
                    changed = true;
                }
            }
            RaysEnd(byRays);
            var contactNote = LampContactStatusText(p, c);
            if (contactNote.Length > 0) Ui.TextDisabled(contactNote);
            if (ShowRefinements)
            {
                ImGui.BeginDisabled(p.AddonMinorNow < Dec20FixAddon);
                changed |= Ui.Checkbox("Lamps don't dim up close##lampmaskonce", ref c.LampMaskOnce);
                if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                    Ui.Tip("Some lamps dimmed when a character came close: the fade at their light's edge and their contact shadows "
                        + "counted twice. This counts them once.\nCost: None.");
                changed |= Ui.Checkbox("Wall lamps light their wall##lampwall", ref c.LampWallLight);
                if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
                    Ui.Tip("A lamp's light fades out toward the edges of its box, which took most of a wall lamp's light off its own "
                        + "wall. On: no fade toward the side just behind the lamp, so the wall gets its bright patch as in the game."
                        + "\nCost: None.");
                if (c.LampWallLight)
                {
                    ImGui.Indent();
                    var wc = p.lampWallCompare;
                    if (CompareBox("Compare (left half as before)##lampwall", ref wc)) p.lampWallCompare = wc;
                    ImGui.Unindent();
                }
                ImGui.EndDisabled();
            }
            changed |= Ui.Checkbox("Sharper lamp shadow maps (drawn by the game)##lampgame", ref c.LampGameMaps);
            if (ImGui.IsItemHovered()) Ui.Tip("Multiplies the size the game picks for lamps' character shadow maps, so they're sharper and steadier.\nCost: GPU time "
                + "in crowds (capped by Budget).");
            if (c.LampGameMaps)
            {
                ImGui.SetNextItemWidth(220);
                changed |= Ui.SliderFloat("Map size##lampgamesize", ref c.LampGameMapScale, 1f, 16f, "x%.1f");
                if (ImGui.IsItemHovered()) Ui.Tip("Multiplies the game's own map size. x16 puts nearly every lamp at the maximum.");
                Ui.SameLine();
                if (Ui.SmallButton("Reset##lampgamesize")) { c.LampGameMapScale = Defaults.LampGameMapScale; changed = true; }
                ImGui.SetNextItemWidth(220);
                changed |= Ui.SliderFloat("Budget##lampgamebudget", ref c.LampGameMapBudget, LampMapBudgetMin, LampMapBudgetMax, "%.0f million pixels", ImGuiSliderFlags.Logarithmic);
                if (ImGui.IsItemHovered()) Ui.Tip("The most extra map area added each frame, nearest lamp first. Too much in a crowd can crash the GPU; 512 is about two "
                    + "lamps.");
                Ui.SameLine();
                if (Ui.SmallButton("Reset##lampgamebudget")) { c.LampGameMapBudget = Defaults.LampGameMapBudget; changed = true; }
                changed |= Ui.Checkbox("Share it out by each lamp's size on screen##lampbyshare", ref c.LampMapByShare);
                if (ImGui.IsItemHovered()) Ui.Tip("The budget serves the lamp taking the most screen first, not simply the nearest. No cost.");
                changed |= Ui.Checkbox("Also in GPose and cutscenes (lift the game's 512-pixel limit)##lampcap", ref c.LampLiftGposeCap);
                if (ImGui.IsItemHovered()) Ui.Tip("Lifts the game's 512-pixel limit on lamp character shadow maps in GPose and some cutscenes (a two-byte patch, undone "
                    + "when off).");
            }
            Ui.TextDisabled(LampGameMapsStatusText(p, c));
            var sm = Math.Clamp(c.LampSharperMaps, 0, LampSharperChoices.Length - 1);
            ImGui.SetNextItemWidth(220);
            if (Ui.BeginCombo("Sharper character shadows##lampmirror", LampSharperChoices[sm]))
            {
                for (var i = 0; i < LampSharperChoices.Length; i++)
                    if (ImGui.Selectable(LampSharperChoices[i], i == sm)) { c.LampSharperMaps = i; changed = true; }
                ImGui.EndCombo();
            }
            if (ImGui.IsItemHovered()) Ui.Tip("The nearest lamps with small character maps get Lightwarden's own sharper map, the same size every frame.\nCost: 128 "
                + "MB a lamp and every character drawn again.");
            Ui.SameLine();
            if (Ui.SmallButton("Reset##lampmirror")) { c.LampSharperMaps = Defaults.LampSharperMaps; changed = true; }
            Ui.TextDisabled(LampSharperStatusText(p, c));
            if (ShowRefinements)
            {
                changed |= Ui.Checkbox("Characters' own caster offset in lamp shadows##lampchara", ref c.LampCharaOwn);
                if (ImGui.IsItemHovered()) Ui.Tip("Characters get a smaller push-away in lamp shadow maps, so straps and necklaces keep their shadow.\nCost: none "
                    + "measurable.");
                if (c.LampCharaOwn)
                {
                    ImGui.Indent();
                    ImGui.SetNextItemWidth(220);
                    changed |= Ui.SliderFloat("Caster offset (game = 1.00)##lampchara", ref c.LampCharaCaster, 0.1f, 1f, "%.2f");
                    if (ImGui.IsItemHovered()) Ui.Tip("How far characters are pushed from the lamp in its shadow map. About 0.3 keeps small shadows.");
                    Ui.SameLine();
                    if (Ui.SmallButton("Reset##lampchara")) { c.LampCharaCaster = Defaults.LampCharaCaster; changed = true; }
                    ImGui.Unindent();
                }
            }
            var charaNote = LampCharaStatusText(p, c);
            if (charaNote.Length > 0)
            {
                ImGui.PushTextWrapPos(0f);
                Ui.TextDisabled(charaNote);
                ImGui.PopTextWrapPos();
            }
            changed |= Ui.Checkbox("Show lamp shadows only (grey)##lampdbg", ref c.SoftLampDebug);
            if (ImGui.IsItemHovered()) Ui.Tip("Each shadowed lamp's shadow as grey where it lights, without the lamps' own light.");
            Ui.TextDisabled(LampDrawingStatusText(p, c));
            return changed;
        }

        private static readonly string[] LampQualities = { "Low (6 + 8 samples)", "Medium (8 + 12)", "High (12 + 16)", "Ultra (16 + 24)" };
        private static readonly string[] LampSharperChoices = { "Off", "The nearest lamp", "The 2 nearest lamps", "The 3 nearest lamps", "The 4 nearest lamps" };

        private static string LampSharperStatusText(Plugin p, Configuration c)
        {
            var b = p.bridge;
            if (b == null || c.LampSharperMaps <= 0) return "";
            if (b.AddonMinor < 43) return "Needs the ReShade add-on.";
            if (!c.Enabled || !(c.SoftLampShadows || c.LampShadows)) return "Off while Lightwarden doesn't draw the lamps.";
            uint v = b.LampMirrored, n = v & 0xFF, k10 = (v >> 8) & 0xFF, mb = b.LampMirrorMb & 0xFFFF, d10 = b.LampMirrorMb >> 16;
            return n == 0
                ? $"No lamp near you needs one right now (its map is already sharp, or no character is in its light).{(mb > 0 ? $" Holding {mb} MB." : "")}"
                : $"Last frame: {n} lamp(s) got a sharper map, up to {k10 / 10f:0.0}x the game's resolution"
                  + (d10 > 0 ? $", the nearest {d10 / 10f:0.0} m away" : ", lamp distances unknown (picked in the game's order)") + $" ({mb} MB).";
        }

        private static string LampCharaStatusText(Plugin p, Configuration c)
        {
            if (!c.LampCharaOwn) return "";
            if (!p.atmos.TryReadLampChara(out var r)) return "Needs the ReShade add-on 0.99.4 (restart the game after installing it).";
            if (!c.Enabled) return "Off while Lightwarden is off.";
            if ((r.Status & 16u) != 0) return "Off while Lightwarden doesn't draw the lamps (Shadows on the nearest lamps and Soft lamp shadows both off).";
            if ((r.Status & 8u) != 0) return "Off in the compare view: its left half is the game's own lookup.";
            if ((r.Status & 4u) != 0) return "Waiting: needs Lamp size or Sharpest edge above 0 (the game's own lookup can't take it).";
            if ((r.Status & 32u) != 0)
                return (r.GameReads > 0 ? $"Held back: last frame the game itself made {r.GameReads} draw(s) reading a lamp's character shadow map"
                        : "Held back for a moment: the game itself just made a draw reading a lamp's character shadow map")
                    + " (a lamp left to the game: the drawing line below says why), and with the smaller offset those would speckle. "
                    + "It comes back about a second after that stops.";
            var text = (r.Status & 2u) == 0 || r.Maps == 0
                ? "No lamp drew characters into its shadow map with it last frame (no shadowed lamp with a character in its light, or it's just started)."
                : $"Last frame: {r.Maps} lamp shadow map(s) had their characters drawn with it, {r.Lookups} lamp draw(s) read them.";
            if (r.Held > 0) text += $" {r.Held} kept the world's offset: a lamp using them was drawn by the game (see the drawing line below).";
            var near = p.lampSize.MinCharNear;
            if (near > 0f && near < 0.05f)
            {
                var stepMm = 4f / (near * 65535f) * 1000f;
                text += $" A shadowed light's map starts {near * 100f:0.#} cm from it ({p.lampSize.ShallowNear} such light(s); Brio starts its lights at 1 cm): "
                    + $"its depth steps are about {stepMm:0} mm at 2 m, too coarse for these shadows. In Brio, raise it in the light's "
                    + "Advanced Shadows Settings: Shadow Plane Near 0.2 to 0.5 (nothing nearer the light than that casts its shadow).";
            }
            return text;
        }

        private static string FixtureStatusText(Plugin p, Configuration c)
        {
            var b = p.bridge;
            if (b == null) return "";
            if (b.AddonMinor < 46) return "Needs the ReShade add-on: the lantern clearance is used meanwhile.";
            if ((b.LampStatus & 8u) != 0) return "The add-on couldn't make its fixture probe (see ReShade.log): the lantern clearance is used.";
            if (!c.Enabled || !c.LampShadows) return "";
            var summary = p.sceneLights.FixtureSummary();
            return summary.Length > 0 ? summary + " (Hover for each lamp's numbers.)" : "";
        }

        private static string LampContactStatusText(Plugin p, Configuration c)
        {
            var b = p.bridge;
            if (b == null || !c.LampContact) return "";
            if (b.AddonMinor < 44) return "Needs the ReShade add-on.";
            if (!c.Enabled || !(c.SoftLampShadows || c.LampShadows)) return "Off while Lightwarden doesn't draw the lamps.";
            return "";
        }

        private static string LampGameMapsStatusText(Plugin p, Configuration c)
        {
            var ls = p.lampSize;
            if (!ls.Installed) return ls.Status;
            if (!c.Enabled || !c.LampGameMaps) return "Off: the game's own sizes.";
            if (ls.Error.Length > 0) return "Stopped after an error: " + ls.Error;
            var cap = !c.LampLiftGposeCap ? "" : ls.CapUsable ? (ls.CapLifted ? " The GPose limit is lifted." : "") : " " + ls.CapStatus;
            if (ls.Lamps == 0) return "No shadowed lamps in view last frame." + cap;
            static string T(float v) => v.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
            var text = $"Last frame: {ls.Lamps} shadowed lamp(s), {ls.Raised} made sharper";
            if (ls.GameMax > 0f)
                text += ls.Raised > 0
                    ? $"; point and line lamps' maps {T(ls.GameMin)}-{T(ls.GameMax)} pixels per face, now {T(ls.NowMin)}-{T(ls.NowMax)}"
                    : $"; point and line lamps' maps {T(ls.GameMin)}-{T(ls.GameMax)} pixels per face";
            if (ls.Skipped > 0) text += $"; {ls.Skipped} left as they were (their atlas is smaller)";
            if (ls.BudgetMpx > 0f)
                text += $"; budget {ls.BudgetUsedMpx:0} of {ls.BudgetMpx:0} million pixels used"
                        + (ls.Budgeted > 0 ? $", {ls.Budgeted} lamp(s) given less than Map size" : "");
            return text + "." + cap;
        }

        private static string LampDrawingStatusText(Plugin p, Configuration c)
        {
            var b = p.bridge;
            if (b == null) return "";
            if (b.AddonMinor < 43) return "Needs the ReShade add-on.";
            if (!c.Enabled || !(c.SoftLampShadows || c.LampShadows)) return "Off: the game draws its lamps.";
            var st = b.LampStatus;
            if ((st & 2) != 0) return "Lightwarden's lamp shader failed to compile: see Lightwarden-Lamp-errors.txt in " + LwData.ShownOrGame + ".";
            if ((st & 4) != 0) return "Couldn't create the textures for it (see ReShade.log).";
            uint n = b.LampRerun, k = b.LampSkipped, m = b.LampMaskRerun;
            var text = $"Last frame: {n} lamp draw(s) drawn by Lightwarden" + (m > 0 ? $" ({m} of them into the game's shadow masks)" : "");
            return k == 0 ? text + "." : text + $", {k} left to the game ({LampSkipReasons(b.LampSkipWhy)}; last shader 0x{b.LampSkipCrc:X8}).";
        }

        private static string LampSkipReasons(uint why)
        {
            var parts = new List<string>();
            if ((why & 0xFF) != 0) parts.Add($"{why & 0xFF} with bindings it doesn't know");
            if (((why >> 8) & 0xFF) != 0) parts.Add($"{(why >> 8) & 0xFF} with constant buffer offsets");
            if (((why >> 16) & 0xFF) != 0) parts.Add($"{(why >> 16) & 0xFF} into targets it doesn't know");
            if (((why >> 24) & 0xFF) != 0) parts.Add($"{(why >> 24) & 0xFF} writing depth or stencil, or other");
            return parts.Count == 0 ? "no reason recorded" : string.Join(", ", parts);
        }

        private static string LampShadowStatusText(Plugin p, Configuration c)
        {
            var sl = p.sceneLights;
            if (p.sceneLightsBroken) return "Turned off after an error (see the Dalamud log).";
            var b = p.bridge;
            var drawn = "";
            if (b != null && b.AddonMinor >= 38)
            {
                uint st = b.LampStaticDraws, dy = b.LampDynamicDraws;
                drawn = st + dy == 0 ? " Last frame the game drew no lamps with shadows."
                    : $" Last frame the game drew {st + dy} lamp(s) with shadows: {st} with scenery shadows, {dy} with characters' only.";
            }
            else if (b != null) drawn = " (The count of lamps drawn with shadows needs the ReShade add-on.)";
            if (!c.Enabled || !c.LampShadows) return "Off." + drawn;
            if (!sl.AutoLayoutKnown) return "Waiting: the zone's placed lights couldn't be read yet (only placed lamps get shadows, never GPose lights)." + drawn;
            var s = sl.AutoChosen == 0 ? "No lamp near you needs them right now."
                : $"{sl.AutoChosen} lamp(s) picked" + (sl.AutoCandidates > sl.AutoChosen ? $" of {sl.AutoCandidates} near you without those shadows." : ".");
            return s + drawn;
        }

        private static bool DrawGpuMeter(Plugin p, Configuration c)
        {
            var changed = false;
            Ui.Heading("GPU time per feature");
            changed |= Ui.Checkbox("Measure##gpumeter", ref c.GpuMeter);
            if (ImGui.IsItemHovered()) Ui.Tip("GPU timestamps round each feature's work, read a few frames later. Only while this window is open"
                + (PublicBuild ? "." : ", or while a recording runs.") + "\nCosts the processor some tenths of a millisecond a frame meanwhile, more in crowds.");
            changed |= Ui.Checkbox("The depth pass in one dispatch##gpumeter", ref c.GiDepthOnePass);
            if (ImGui.IsItemHovered()) Ui.Tip("Makes the shared depth and its pyramid in one dispatch instead of eight; same picture, less GPU time. Needs add-on "
                + "1.26.");
            var b = p.bridge;
            if (!c.GpuMeter) { Ui.Separator(); return changed; }
            if (b == null || b.AddonStatus == 0 || b.AddonMinor < 61)
            {
                Ui.TextDisabled("Needs the ReShade add-on.");
                Ui.Separator();
                return changed;
            }
            var st = b.ProfStatus;
            if ((st & 8u) != 0) Ui.TextDisabled("The add-on couldn't create its timing queries.");
            else if ((st & 2u) == 0) Ui.TextDisabled("Waiting for the first measured frames.");
            else
            {
                var total = b.ProfTotal;
                Ui.TextUnformatted(total >= 0f && float.IsFinite(total) ? $"All of it: {total:0.00} ms a frame" : "All of it: nothing measured yet");
                if (ImGui.BeginTable("##gpumeter", 2, ImGuiTableFlags.SizingFixedFit))
                {
                    for (var i = 0; i < GpuMeterNames.Length; i++)
                    {
                        if (GpuMeterNames[i].Length == 0) continue;
                        var ms = b.ProfMs(i);
                        ImGui.TableNextRow();
                        ImGui.TableNextColumn();
                        Ui.TextUnformatted(GpuMeterNames[i]);
                        if (i == 10 && ImGui.IsItemHovered()) Ui.Tip("All that the rays add to a frame: packing the picture for them, waiting for their light "
                            + "and shadows, and ray reconstruction, which stands in DLSS's place. What each part of them takes is on the Path tracing page, in the "
                            + "add-on's lines."
                            + (b.AddonMinor < Plugin.RtMeterAddon ? " (With this older add-on most of it is missing here.)" : ""));
                        ImGui.TableNextColumn();
                        if (ms < 0f || !float.IsFinite(ms)) Ui.TextDisabled("off");
                        else Ui.TextUnformatted(((st >> (16 + i)) & 1u) != 0 ? $"at least {ms:0.00} ms" : $"{ms:0.00} ms");
                    }
                    ImGui.EndTable();
                }
                if ((st & 4u) != 0) Ui.TextDisabled("The last frame had more work than the timing can follow: some of it isn't counted.");
                Ui.TextDisabled("Sun shadow pass and Skin are the game's own draws with Lightwarden's shaders in them, so they include what the "
                    + "game would spend anyway; Lamp shadows include the game's lamp light it redraws. The rest is Lightwarden's own work. "
                    + "Averages over about the last second.");
            }
            Ui.Separator();
            return changed;
        }

        private static bool DrawCpuMeter(Plugin p, Configuration c)
        {
            var changed = false;
            Ui.Heading("CPU time and the frame");
            changed |= Ui.Checkbox("Measure##cpumeter", ref c.CpuMeter);
            if (ImGui.IsItemHovered()) Ui.Tip("Times Lightwarden's handlers and writes Lightwarden-perf.txt entries for slow seconds (in " + LwData.ShownOrGame + "). Untick it once the frame drops "
                + "are found.\nThe timing has a cost of its own on the game's drawing thread: two clock reads at each of some 34,000 handler calls a frame, "
                + "about half a millisecond to a millisecond (estimated). With add-on 1.181 and this off, the handlers keep no notes at all.");
            var b = p.bridge;
            if (!c.CpuMeter) { Ui.Separator(); return changed; }
            if (b == null || b.AddonStatus == 0 || b.AddonMinor < 70)
            {
                Ui.TextDisabled("Needs the ReShade add-on 0.70 or newer.");
                Ui.Separator();
                return changed;
            }
            var st = b.CpuStatus;
            if ((st & 2u) == 0) Ui.TextDisabled("Waiting for the first second measured.");
            else
            {
                var fms = b.FrameMs;
                Ui.TextUnformatted(fms > 0f
                    ? $"Frame rate: {1000f / fms:0.0} fps ({fms:0.0} ms a frame on average, the slowest {b.FrameMsMax:0.0} ms; {b.FrameSlow} of {b.FrameCount} frames under 30 fps)"
                    : "Frame rate: no frames in the last second");
                if ((st & 4u) != 0)
                {
                    var t = b.GpuLoadMaxType;
                    Ui.TextUnformatted($"GPU load: {b.GpuLoad:0} % (3D engine)" + (t != "3D" && t.Length > 0 && b.GpuLoadMax > b.GpuLoad + 1f ? $"; busiest engine {t} {b.GpuLoadMax:0} %" : ""));
                }
                else if ((st & 16u) != 0) Ui.TextDisabled("GPU load: Windows' GPU performance counters aren't available.");
                else Ui.TextDisabled("GPU load: not read yet.");
                if ((st & 8u) != 0)
                {
                    var rl = b.RenderLoad;
                    Ui.TextUnformatted($"CPU load: the drawing thread {(rl >= 0f ? $"{rl:0} %" : "unknown")} of one core; the whole game {b.ProcessLoad:0.0} cores");
                    if (ImGui.BeginTable("##cputhreads", 3, ImGuiTableFlags.SizingFixedFit))
                    {
                        for (var i = 0; i < 4; i++)
                        {
                            var tid = b.TopTid(i);
                            if (tid == 0) continue;
                            var name = b.TopName(i);
                            ImGui.TableNextRow();
                            ImGui.TableNextColumn();
                            Ui.TextUnformatted($"thread {tid}" + (tid == b.RenderTid ? " (drawing)" : ""));
                            ImGui.TableNextColumn();
                            Ui.TextDisabled(name.Length > 0 ? name : "(no name)");
                            ImGui.TableNextColumn();
                            Ui.TextUnformatted($"{b.TopLoad(i):0} %");
                        }
                        ImGui.EndTable();
                    }
                }
                else Ui.TextDisabled("CPU load: not read yet.");
                if ((st & 64u) != 0)
                {
                    var rm = b.CpuMsRender;
                    Ui.TextUnformatted($"Time in Lightwarden's code: {b.CpuMs:0.00} ms a frame" + (rm >= 0f ? $" ({rm:0.00} of it on the drawing thread)" : ""));
                    var order = new int[CpuHandlerNames.Length];
                    for (var i = 0; i < order.Length; i++) order[i] = i;
                    Array.Sort(order, (x, y) => b.HandlerMs(y).CompareTo(b.HandlerMs(x)));
                    if (ImGui.BeginTable("##cpuhandlers", 4, ImGuiTableFlags.SizingFixedFit))
                    {
                        var shown = 0;
                        foreach (var i in order)
                        {
                            var ms = b.HandlerMs(i);
                            var calls = b.HandlerCalls(i);
                            if (shown >= 8 || !(ms > 0f)) break;
                            shown++;
                            ImGui.TableNextRow();
                            ImGui.TableNextColumn();
                            Ui.TextUnformatted(CpuHandlerNames[i]);
                            ImGui.TableNextColumn();
                            Ui.TextUnformatted($"{ms:0.000} ms");
                            ImGui.TableNextColumn();
                            Ui.TextDisabled($"{calls:0} a frame");
                            ImGui.TableNextColumn();
                            Ui.TextDisabled(calls > 0f ? $"{1000f * ms / calls:0.00} us each" : "");
                        }
                        ImGui.EndTable();
                    }
                }
                else Ui.TextDisabled("Time in Lightwarden's code: measured from the next second.");
                Ui.TextDisabled("Reading it: with the GPU near 100 %, the GPU sets the frame rate, so GPU time (above, and ReShade's effects) "
                    + "matters. With the GPU well under 100 % and a thread near 100 % of a core, that thread sets it, so CPU time matters. "
                    + "Lightwarden's time is wall time inside its handlers (waiting inside one counts); ReShade's own work for each event "
                    + "isn't in it. Averages over the last second.");
            }
            if ((st & 32u) != 0)
                Ui.TextDisabled($"The game's start: {b.StartS:0.0} s from the add-on's load to the first frame; the game spent "
                    + $"{b.StartCpuS:0.00} s of it in Lightwarden's handlers, {b.StartShaderS:0.00} s of that as it created its {b.StartShaders} shaders "
                    + "(and their input layouts and states).");
            Ui.Separator();
            return changed;
        }

        private static bool DrawBetterNoise(Plugin p, Configuration c)
        {
            var changed = false;
            Ui.Separator();
            changed |= Ui.Checkbox("Better noise (FAST)##noise", ref c.BetterNoise);
            if (ImGui.IsItemHovered()) Ui.Tip("Blue noise for Lightwarden's samples: 10-40 % less grain in reflections, glow shadows, fog and AO.\nCost: up to 6 MB; "
                + "no frame time.");
            if (c.BetterNoise)
            {
                Ui.SameLine();
                changed |= CompareBox("Compare (left half: today's noise)##noise", ref c.BetterNoiseCompare);
                if (ImGui.IsItemHovered()) Ui.Tip("Left half: today's noise; right half: the better noise. Compare the grain in rough reflections, glow shadows, "
                    + "fog shafts and AO, still and moving.");
                Ui.TextDisabled(NoiseStatusText(c, p.bridge));
            }
            return changed;
        }

        internal static readonly string[] NoisePassNames =
        {
            "Fog: where in each froxel the sun and the lamps are looked at",
            "Reflections: the rough rays' directions",
            "AO: the slices' turn and the steps along them",
            "GI: the bounce's slices and steps (measured no better)",
            "GI glow light's shadows (shared between pixels): the glows picked and the rays' aim",
            "Sun shadows' rays: their steps no longer tied to their turn (measured no better)",
        };

    }
}
