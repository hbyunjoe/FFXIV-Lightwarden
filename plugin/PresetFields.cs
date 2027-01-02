using System;
using System.Collections.Generic;

namespace Lightwarden;

internal static class PresetFields
{
    public enum Kind { Look, Perf, Hdr, Screen, Recording, Debug, Input, Path, Zone, State }

    private static readonly Dictionary<string, Kind> Map = Build();

    public static Kind Of(string name) => Map.TryGetValue(name, out var k) ? k : Kind.Look;
    public static bool IsMachine(Kind k) => k is Kind.Perf or Kind.Hdr or Kind.Screen or Kind.Recording or Kind.Debug or Kind.Input or Kind.Path;
    public static string Label(Kind k) => k switch
    {
        Kind.Perf => "Map sizes, budgets and caps",
        Kind.Hdr => "HDR peak, paper white, UI brightness",
        Kind.Screen => "The screen and upscaling",
        Kind.Recording => "Recording and tools",
        Kind.Debug => "Compare, test and debug views",
        Kind.Input => "Hotkeys",
        Kind.Path => "Folders on this PC",
        Kind.Zone => "Light edits",
        Kind.State => "Lightwarden's own state",
        _ => "The look",
    };

    private static Dictionary<string, Kind> Build()
    {
        var m = new Dictionary<string, Kind>(StringComparer.Ordinal);
        void Add(Kind k, params string[] names) { foreach (var n in names) m[n] = k; }
        Add(Kind.Perf,
            "CharaBudget", "CharaBudgetBySize", "CharaBudgetMinSize", "CharaBudgetMirror", "CharaBudgetScenes", "CharaBudgetThick", "FarMemory",
            "FlarePhysMaxLamps",
            "GiLampsCharaMapLamps", "GiLampsCharaMapSize", "GiLampsPeakCap", "GiLampsFront", "LampGameMapBudget", "LampGameMapScale",
            "LampGameMaps", "LampLiftGposeCap", "LampMapByShare", "LampMapNearest", "LampShadowCount", "LampSharperMaps",
            "LampSoftNearest", "PlanarMemory", "RainFallCap", "SnowFallCap", "SnowFallLandCap", "PlanarMemorySeconds", "PlanarMinSize", "ShadowMapFit", "ShadowMapGposeLamps",
            "ShadowMapLamps", "ShadowMapScenery", "ShadowMapSun", "ShadowMaps", "SkinTransmissionLightsMax", "SunMapsInTurns", "SunMapsReach", "WaterSkyMemory");
        Add(Kind.Hdr,
            "HdrPaperNits", "HdrPeakNits", "HdrUiBrightness", "HdrUiPaper");
        Add(Kind.Screen,
            "DepthFollowMargin", "DepthFollowPicture", "DepthNoJitter", "DepthNoJitterAmount", "DlssControls", "DlssJitterMatch", "DlssPreset", "DlssSize", "DlssSizeCustom", "DlssSizeLive", "FollowSceneSize", "FsrFell", "FsrKind", "FsrOn", "FsrSharpness", "HdrDeepBackBuffer", "HdrFinerDark", "HdrOutput", "HdrOwn", "LongerHistory", "LongerHistoryStrength", "PostBeforeUi",
            "PostHandOff", "PostKeepAlpha", "PostMotion", "PostScene", "FxGlowsRest", "SteadyLights", "SteadyLightsFrom", "SteadyLightsStrength");
        Add(Kind.Debug,
            "BetterNoiseByHand", "BetterNoiseCompare", "BetterNoisePasses", "CapsuleOnly", "CapsuleShow",
            "CloudsCirrusCompare", "CloudsMidCompare", "CloudsTowersSkyCompare", "CpuMeter", "FogCompare", "FogDebug",
            "FogFineCompare", "FogFluidView", "FogJumpTest", "FogShadeView",
            "FogSmokeView", "FogSpellLightCompare", "FogSpellLightView", "FogSpellPushView", "FootIkShow",
            "GearMetalView", "GiDebug", "GiDebugGlow", "GiFillCompare", "GiFillView", "GiLampsBounceCompare",
            "GiLampsBounceView", "GiLampsCharaMapCompare", "GiLampsCompare", "GiLampsHalfCompare", "GiLampsView",
            "GiThisFrameCompare", "GpuMeter", "HairOpacityCompare", "HairSunCompare", "HairSunTest", "HideInCutscenes",
            "HideInGpose", "LampBakeCompare", "LampBakeShow", "LampBakeView", "LeavesTest", "LensTest",
            "PatchWatch", "PlanarDebug",
            "PlanarRememberCount", "PlanarRememberTint", "PlanarWhereView", "ReflDebug", "ReflFixesCompare",
            "AoSmoothCharaCompare", "AoSmoothGroundCompare", "SceneryFxCompare", "SceneryFxView", "SelfTestUnverified", "RainFallCompare", "RainFallTest", "RainFallDripsView", "SkinCompare", "SkinTransmissionTest", "SnowFallCompare", "SnowFallTest",
            "SoftLampCompare", "SoftLampDebug", "SoftShadowCompare", "SunBreaksCompare", "SunMoonGapsCompare", "UnderwaterColourCompare",
            "WaterFlowCompare", "WaterFlowView", "WaterOwnCompare", "WaterParallaxCompare", "WaterParallaxView",
            "WaterSourceView", "WorldGiCompare", "WorldGiView");
        Add(Kind.Input,
            "GameOwnHold", "GameOwnKey", "GameOwnKeyMods", "FxKeyGrain", "FxKeyGrainMods", "FxKeyLutBefore", "FxKeyLutBeforeMods", "FxKeyScopes",
            "FxKeyScopesMods", "GposeFocusHotkey", "StackHotkey",
            "GposeWheelFocus", "GposeWheelStep");
        Add(Kind.Zone,
            "AreaLights", "GlowLampStrength", "LampBakeOverride", "LightStrength", "OutdoorAirZones",
            "OwnLights");
        Add(Kind.Zone, "SkyAirNot");
        Add(Kind.State,
            "Enabled", "OvercastLearned", "PresetLoaded", "PresetLoadedHash", "PresetLoadedShipped", "Retired1105", "CharaMapsOff1207",
            "CharaMapsOn12073",
            "Fixes12083", "TmLocalNudgeOwed",
            "Fixes12086", "TmMeterNudgeOwed",
            "OlderOneDraw12085",
            "ShineEye12088",
            "Look12089",
            "Look12089b",
            "Look200", "DefaultIsNew", "Waves200",
            "Look220",
            "LightsFollow", "LightsLookTaken", "LightsNews",
            "WaterOneRound", "WaterOneBend", "WaterOnePeople", "WaterOneWaves", "WaterOneLasts",
            "WaterOneRefract",
            "SmokeLitOff12088",
            "WheelStep4",
            "RunInCutscenes", "RunInDuties", "RunInGpose", "RunInWorld",
            "ShowCompareSwitches", "ShowExperimental", "ShortPagesSeen", "UiKept", "Version",
            "PicSize", "PicFrames", "PicFormat", "PicFormatHdr", "PicQuality", "PicHdr", "PicHotkey", "GposeKeepSize", "PicClean", "PicCleanHow", "GposePeak", "GposePeakColour", "GposePeakSense", "Upright", "UprightSize", "UprightThirds",
            "ExrFolder", "ExrLayers",
            "ShowAllSettings", "QualityPicked", "QualityLook", "PictureStyle", "PictureStyleOwn",
            "ActivityQuality", "ActivityHome", "ActivityNoFx", "ActivityPreset", "PresetLoadedQuality",
            "PictureStyleStrength",
            "LogDetails",
            "FirstLook",
            "PictureNoticeOwed", "FirstLookStarts", "PictureRepairHidden",
            "LensDirtNudgeOwed",
            "EffectOrderOwed",
            "WaterCardNoteHidden",
            "HomeOn", "HomeAuto", "HomeSkip", "HomeOldLeft", "HomeSaid", "HomeSetAt", "DlssHook", "DlssRanWith", "MakersNotNow");
        Add(Kind.Debug, "DlssOnLight", "LightAfter");
        Add(Kind.Input, "MateKeyOn", "MateKeyOnMods", "MateKeyWhen", "MateKeyWhenMods");
        Add(Kind.State, "CloudsSkyKind");
        Add(Kind.State, "WxSound", "WxSoundLoud");
        Add(Kind.Perf, "CloudsWhole", "CloudsOwnShapes", "GiPeopleApart", "FrameAhead", "FrameAheadPass", "FrameAheadLit", "IdleResourcesOff", "JointsKeepMemory", "JointsTogether", "PassesBeside", "CopiesRead", "HelpersFaster", "DrawListFaster", "LastFlushOut", "OneAhead", "LateBegin", "DotnetCalm", "LowModeFaster", "FramesEven", "PeopleSimpler", "PeopleSimplerFrom");
        return m;
    }

    private static readonly Dictionary<string, string> Titles = new(StringComparer.Ordinal)
    {
            ["BetterNoiseCompare"] = "Compare (left half: today's noise)",
            ["CharaBudget"] = "Characters drawn in full",
            ["CharaBudgetBySize"] = "Leave out characters small on screen",
            ["CharaBudgetMinSize"] = "Smallest on screen",
            ["CharaBudgetMirror"] = "Leave the others out of the water's mirror too",
            ["CharaBudgetScenes"] = "Also in cutscenes and GPose",
            ["CloudsCirrusCompare"] = "Compare: left half the old layer",
            ["CloudsMidCompare"] = "Compare: left half without them",
            ["CloudsTowersSkyCompare"] = "Compare: left half without them",
            ["CpuMeter"] = "CPU time and the frame",
            ["FarMemory"] = "Remember far scenery",
            ["FogCompare"] = "Compare (left half: the game's fog)",
            ["FogFineCompare"] = "Compare: the left half as before",
            ["FogFluidView"] = "Test view: the air from above",
            ["FogShadeView"] = "Show the shade itself",
            ["FogSmokeView"] = "Show them (tinted)",
            ["FogSpellLightCompare"] = "Compare: left half without",
            ["FogSpellLightView"] = "Show only their light",
            ["FogSpellPushView"] = "Show the pushes",
            ["FootIkShow"] = "Show the rays under your feet",
            ["GearMetalView"] = "Show gear's metal (test)",
            ["GiFillCompare"] = "Compare (left half: as before)",
            ["GiFillView"] = "Test view (how much sky the GI sees, in grey)",
            ["GiLampsBounceCompare"] = "Compare (left half without)",
            ["GiLampsBounceView"] = "The bounce alone",
            ["GiLampsCharaMapCompare"] = "Compare (left half the old guess)",
            ["GiLampsCharaMapLamps"] = "Lamps",
            ["GiLampsCompare"] = "Compare (left half without)",
            ["GiLampsHalfCompare"] = "Compare (left half at full size)",
            ["GiLampsPeakCap"] = "No glowing part lights more strongly than (0 = no limit)",
            ["GiLampsFront"] = "Light from just in front of each glowing part",
            ["GiLampsView"] = "Its light alone",
            ["GiThisFrameCompare"] = "Compare (left half: as before)",
            ["GposeFocusHotkey"] = "Ctrl+Shift+F10 puts the point under the mouse",
            ["GposeWheelFocus"] = "Ctrl + mouse wheel focuses",
            ["GposeWheelStep"] = "Ctrl + mouse wheel: the step",
            ["GpuMeter"] = "GPU time per feature",
            ["HairOpacityCompare"] = "Compare (left half: a plain yes or no, as the game makes it)",
            ["HairSunCompare"] = "Compare (left half: as before)",
            ["HairSunTest"] = "Test: hair's sunlight only",
            ["HdrDeepBackBuffer"] = "10-bit picture (HDR)",
            ["HdrFinerDark"] = "Finer dark steps (PQ)",
            ["FollowSceneSize"] = "Follow the game's render size (DLSS and FSR upscaling)",
            ["LongerHistory"] = "Longer history at a smaller render size (GI and AO)",
            ["DepthNoJitter"] = "Depth without the camera's jitter (for ReShade's effects)",
            ["DepthNoJitterAmount"] = "Depth without the camera's jitter: how much",
            ["DepthFollowPicture"] = "Depth edges follow the picture (for ReShade's effects)",
            ["DepthFollowMargin"] = "Depth edges follow the picture: least difference",
            ["LongerHistoryStrength"] = "Longer history at a smaller render size: strength",
            ["AoSmoothCharaCompare"] = "Smoother AO on characters: compare (left half as before)",
            ["AoSmoothGroundCompare"] = "Smoother AO on the ground: compare (left half as before)",
            ["RainFallCap"] = "Falling rain: most drops",
            ["RainFallCompare"] = "Falling rain: compare (left half the game's)",
            ["RainFallTest"] = "Falling rain: the shelter's test view",
            ["RainFallDripsView"] = "Falling rain: the drips' edges' test view",
            ["SnowFallCap"] = "Falling snow: most flakes",
            ["SnowFallLandCap"] = "Falling snow: most landed flakes",
            ["SnowFallCompare"] = "Falling snow: compare (left half the game's)",
            ["SnowFallTest"] = "Falling snow: the shelter's test view",
            ["SteadyLights"] = "Steady small lights in the distance",
            ["SteadyLightsFrom"] = "Steady small lights: from how far",
            ["SteadyLightsStrength"] = "Steady small lights: strength",
            ["HdrOutput"] = "HDR output",
            ["HdrPaperNits"] = "HDR: paper white (nits)",
            ["HdrPeakNits"] = "HDR: the screen's peak (nits)",
            ["HdrUiBrightness"] = "HDR: the UI's brightness",
            ["HdrUiPaper"] = "HDR: the UI at paper white",
            ["HideInCutscenes"] = "Hide the game's own blur while ReShade does the blur",
            ["HideInGpose"] = "Hide the game's own blur while ReShade does the blur",
            ["LampBakeCompare"] = "Compare (left half: without)",
            ["LampBakeShow"] = "Show the lights' kinds",
            ["LampBakeView"] = "Baked only (grey)",
            ["LampGameMapBudget"] = "Budget",
            ["LampGameMapScale"] = "Map size",
            ["LampGameMaps"] = "Sharper lamp shadow maps (drawn by the game)",
            ["LampLiftGposeCap"] = "Also in GPose and cutscenes (lift the game's 512-pixel limit)",
            ["LampMapByShare"] = "Share it out by each lamp's size on screen",
            ["LampMapNearest"] = "Full map size for the nearest",
            ["LampShadowCount"] = "Lamps with shadows",
            ["LampSoftNearest"] = "Soft lookups for the nearest",
            ["LeavesTest"] = "Test view: leaves and grass show only this light",
            ["LensTest"] = "Show the flare alone (test view)",
            ["PatchWatch"] = "What a patch broke",
            ["PlanarMemory"] = "Remember scenery that's out of view",
            ["PlanarMemorySeconds"] = "For how long (s)",
            ["PlanarMinSize"] = "Only for water this wide (m)",
            ["PlanarRememberCount"] = "Only count it (don't draw)",
            ["PlanarRememberTint"] = "Tint it in the planar debug view",
            ["PlanarWhereView"] = "Where the mirror's picture comes from",
            ["PostBeforeUi"] = "Draw ReShade's effects before the game's UI",
            ["PostHandOff"] = "Hand this frame on for frame generation",
            ["PostKeepAlpha"] = "Keep the picture's alpha",
            ["PostMotion"] = "Hand the game's motion to ReShade (Lightwarden Motion Blur)",
            ["PostScene"] = "Draw light effects before the game's tonemap",
            ["FxGlowsRest"] = "Leave out bloom, diffusion and halation",
            ["ReflFixesCompare"] = "Compare (left half: without)",
            ["SceneryFxCompare"] = "Compare (left half the game's)",
            ["SceneryFxView"] = "Show them (tinted)",
            ["ShadowMapFit"] = "Shadow maps: fit to video memory",
            ["ShadowMapGposeLamps"] = "Shadow map: GPose lights",
            ["ShadowMapLamps"] = "Shadow map: lamps' characters",
            ["ShadowMapScenery"] = "Shadow map: lamps' scenery",
            ["ShadowMapSun"] = "Shadow map: the sun's",
            ["ShadowMaps"] = "Shadow map sizes (the switch)",
            ["SkinCompare"] = "Compare (left half: game, right half: Lightwarden)",
            ["SkinTransmissionLightsMax"] = "Lights at most",
            ["SkinTransmissionTest"] = "Test: skin and hair show only the light coming through",
            ["SoftLampCompare"] = "Compare (left half: the game's, right half: Lightwarden's)",
            ["SoftLampDebug"] = "Show lamp shadows only (grey)",
            ["SoftShadowCompare"] = "Compare (left half: game, right half: Lightwarden)",
            ["StackHotkey"] = "Ctrl+Shift+F11 takes one",
            ["SunBreaksCompare"] = "The sun follows the breaks, shadows follow the clouds: compare (the left of the view as before)",
            ["SunMoonGapsCompare"] = "Compare (left half the game's)",
            ["UnderwaterColourCompare"] = "Compare: left half as the game draws it",
            ["WaterFlowCompare"] = "Compare: left half without it",
            ["WaterFlowView"] = "Show the flow as colour (a test view)",
            ["WaterOwnCompare"] = "Compare (left half: the game's way)",
            ["WaterParallaxCompare"] = "Compare: left half without it",
            ["WaterParallaxView"] = "Show the parallax's move as colour (a test view)",
            ["WaterSkyMemory"] = "Remember the sky",
            ["WaterSourceView"] = "Show where reflections come from",
            ["WorldGiCompare"] = "Compare (left half: as before)",
            ["DlssOnLight"] = "DLSS on the scene's light",
            ["LightAfter"] = "The effects on the light after it",
    };

    public static string Title(string name)
    {
        if (Titles.TryGetValue(name, out var t)) return t;
        var sb = new System.Text.StringBuilder();
        for (var i = 0; i < name.Length; i++)
        {
            if (i > 0 && char.IsUpper(name[i]) && !char.IsUpper(name[i - 1])) sb.Append(' ');
            sb.Append(name[i]);
        }
        return sb.ToString();
    }
}
