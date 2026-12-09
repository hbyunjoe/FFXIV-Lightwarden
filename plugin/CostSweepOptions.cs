using System.Globalization;

namespace Lightwarden;

// (plugin 1.51) the cost sweep's list (Diagnostics, "Measure what each option costs here"; CostSweep.cs): one row per thing to
// try, in the UI's words. A row: its label, its tab, whether to try it (on now; a part only while its feature is on), and how
// to turn it off. Putting it back is not per row: the sweep writes every setting back as it was (FieldState), which can't
// miss a field a row's change touched. The second table, Cheaper, is one step down for the options with a size or a count;
// add a row with Cheap(...) to extend it. Only Configuration is read here, so tests/sweep151 runs these rows on the real class.
// What is left out on purpose, and why, is in LeftOut below (and in the round's HANDBACK).
internal static class SweepOptions
{
    private static string I(int v) => v.ToString(CultureInfo.InvariantCulture);

    private static SweepRow Off(string name, string tab, Configuration c, Func<Configuration, bool> on, Action<Configuration> off)
        => new(name, tab, () => c.Enabled && on(c), () => off(c));

    // a part of a feature: its Applies names the feature too. The parts today's round documents found large (the lamps'
    // character maps, older gear's metal, the bounce, the world cache, ...) are written with Off, so "main switches only" keeps them
    private static SweepRow Part(string name, string tab, Configuration c, Func<Configuration, bool> on, Action<Configuration> off)
        => new(name, tab, () => c.Enabled && on(c), () => off(c), part: true);

    private static SweepRow Cheap(string name, string tab, Configuration c, Func<Configuration, bool> on, Func<Configuration, string> how,
        Action<Configuration> change)
        => new(name, tab, () => c.Enabled && on(c), () => change(c), () => how(c), cheaper: true);

    // the sizes the Light & Shadow tab offers (BridgeWindow's SunMapSizes, LampMapSizes, SceneryMapSizes)
    private static readonly int[] SunSizes = { 2048, 4096, 8192, 16384 };
    private static readonly int[] LampSizes = { 2048, 4096, 8192, 16384 };
    private static readonly int[] ScenerySizes = { 4096, 8192, 16384 };
    // Soft sun shadows' quality as listed, lightest first (Plugin.SoftShadowQualityOrder: 4 = Light)
    private static readonly int[] SoftOrder = { 4, 0, 1, 2, 3 };

    /// <summary>The size below <paramref name="v"/> in <paramref name="sizes"/> (0: none; the size used is the power of two
    /// at or above the setting, as Plugin.MapSize).</summary>
    internal static int SizeBelow(int v, int[] sizes)
    {
        var used = ShadowSize(v, sizes[0]);
        var below = 0;
        foreach (var s in sizes) if (s < used) below = s;
        return below;
    }
    private static int ShadowSize(int v, int min)
    {
        var s = min;
        while (s < v && s < 16384) s *= 2;
        return s;
    }

    private static int SoftBelow(int q)
    {
        var i = Array.IndexOf(SoftOrder, q);
        return i > 0 ? SoftOrder[i - 1] : -1;
    }

    /// <summary>Every row, in the order tried: the options by tab, then the cheaper settings. CostSweep adds "every listed
    /// option off at once" after them; Master is the last.</summary>
    internal static List<SweepRow> Rows(Configuration c)
    {
        var r = new List<SweepRow>
        {
            // Lighting
            Off("Lighting controls (world ambient, moonlight, camera light, night lamps)", "Lighting", c, x => x.LightingTweaks, x => x.LightingTweaks = false),
            Off("World ambient (at 1, the game's: the add-on's ambient rewrite off)", "Lighting", c,
                x => x.LightingTweaks && (Math.Abs(x.WorldAmbient - 1f) > 0.001f || (x.DayNight && Math.Abs(x.WorldAmbientNight - 1f) > 0.001f)),
                x => { x.WorldAmbient = 1f; x.WorldAmbientNight = 1f; }),
            Off("Leaves lit through from behind", "Lighting", c, x => x.Leaves, x => x.Leaves = false),
            Off("Better noise (FAST)", "Lighting", c, x => x.BetterNoise, x => x.BetterNoise = false),
            Off("Refine the relief's hit (parallax)", "Lighting", c, x => x.PomRefine, x => x.PomRefine = false),
            Off("Full step count at low angles (parallax)", "Lighting", c, x => x.PomFullSteps, x => x.PomFullSteps = false),
            Off("Hex tiling on the textures I pick", "Lighting", c, x => x.HexTiling, x => x.HexTiling = false),

            // Atmosphere
            Off("Light shafts in the fog (the fog)", "Atmosphere", c, x => x.Fog, x => x.Fog = false),
            Part("Fog: lamps light the fog", "Atmosphere", c, x => x.Fog && x.FogLamps, x => x.FogLamps = false),
            Part("Fog: lamps' shadows in the fog", "Atmosphere", c, x => x.Fog && x.FogLamps && x.FogLampShadows, x => x.FogLampShadows = false),
            Part("Fog: glows light the fog too", "Atmosphere", c, x => x.Fog && x.FogGlows, x => x.FogGlows = false),
            Part("Fog: spells light the mist (their draws caught, summed, lit)", "Atmosphere", c, x => x.Fog && x.FogLamps && x.FogSpellLight, x => x.FogSpellLight = false),   // (1.114.1)
            Part("Fog: the mist reacts to spells", "Atmosphere", c, x => x.Fog && x.FogLamps && x.FogSpellLight && x.FogSpellPush && x.FogFluid, x => x.FogSpellPush = false),
            Part("Fog: hair edges, feathers and sheer cloth in our fog", "Atmosphere", c, x => x.Fog && x.FogTransparents, x => x.FogTransparents = false),
            Part("Fog: smoke, mist and spray in our fog", "Atmosphere", c, x => x.Fog && x.FogEffects, x => x.FogEffects = false),
            // (1.57) 1.56's two switches (each effect drawn once more while on) and 1.57's fog and cloud options
            Part("Fog: glowing effects fade in the fog", "Atmosphere", c, x => x.Fog && x.FogEffects && x.FogGlowFade, x => x.FogGlowFade = false),
            Part("Fog: dust and other effects that don't fog themselves take the fog", "Atmosphere", c, x => x.Fog && x.FogEffects && x.FogDustFog, x => x.FogDustFog = false),
            Part("Fog: the smoke shades itself", "Atmosphere", c, x => x.Fog && x.FogEffects && x.FogEffectsLit && x.FogSmokeSelf, x => x.FogSmokeSelf = false),   // (1.168)
            Part("Fog: rain and snow lit by the fog's light", "Atmosphere", c, x => x.Fog && x.FogPrecip, x => x.FogPrecip = false),
            Part("The game's snowflakes: my size and amount", "Atmosphere", c, x => x.GameSnow, x => x.GameSnow = false),   // (1.145)
            Part("Falling snow (our own, in the place of the game's)", "Atmosphere", c, x => x.Fog && x.SnowFall, x => x.SnowFall = false),   // (1.146)
            Part("Falling rain (our own, in the place of the game's)", "Atmosphere", c, x => x.Fog && x.RainFall, x => x.RainFall = false),   // (1.149)
            Part("Falling rain: drips from roof edges", "Atmosphere", c, x => x.Fog && x.RainFall && x.RainFallDrips, x => x.RainFallDrips = false),   // (1.157)
            Part("Fog: the weather's fog, ground mist and drifting fog", "Atmosphere", c, x => x.Fog && x.FogWeather, x => x.FogWeather = false),
            Off("Indoors: outdoor air effects left out in inn rooms (ticks cleared = kept)", "Atmosphere", c,
                x => x.IndoorOutWeather || x.IndoorOutGround || x.IndoorOutDust || x.IndoorOutMotes || x.IndoorOutShafts,
                x => { x.IndoorOutWeather = x.IndoorOutGround = x.IndoorOutDust = x.IndoorOutMotes = x.IndoorOutShafts = false; }),   // (1.132)
            Part("Fog: rolling mist", "Atmosphere", c, x => x.Fog && x.FogWeather && x.FogRolling, x => x.FogRolling = false),
            Part("Fog: mist gathers in low ground and over water", "Atmosphere", c, x => x.Fog && x.FogWeather && x.FogPools, x => x.FogPools = false),
            Part("Fog: the mist moves round you (fluid)", "Atmosphere", c, x => x.Fog && x.FogWeather && x.FogFluid, x => x.FogFluid = false),   // (1.80 FM)
            Part("Fog: the fine ground fog", "Atmosphere", c, x => x.Fog && x.FogWeather && x.FogFluid && x.FogFine, x => x.FogFine = false),   // (1.81 FM)
            Off("Volumetric clouds", "Atmosphere", c, x => x.Clouds, x => x.Clouds = false),
            Part("Clouds: cloud types per weather", "Atmosphere", c, x => x.Clouds && x.CloudsTypes, x => x.CloudsTypes = false),
            Part("Clouds: high thin clouds", "Atmosphere", c, x => x.Clouds && x.CloudsCirrus, x => x.CloudsCirrus = false),
            Part("Clouds: banks and gaps", "Atmosphere", c, x => x.Clouds && x.CloudsBanks, x => x.CloudsBanks = false),
            Part("Clouds: moonlight on the clouds", "Atmosphere", c, x => x.Clouds && x.CloudsMoon, x => x.CloudsMoon = false),   // (1.58)
            Part("Clouds: our clouds' shadows on the ground", "Atmosphere", c, x => x.Clouds && x.CloudsShadows, x => x.CloudsShadows = false),
            Part("Clouds: the sun on the ground follows the breaks", "Atmosphere", c, x => x.Clouds && x.CloudsShadows && x.SunBreaks, x => x.SunBreaks = false),   // (1.153)
            Part("Clouds: god rays out of the breaks", "Atmosphere", c, x => x.Clouds && x.CloudsShadows && x.GodRays && x.Fog, x => x.GodRays = false),   // (1.158)
            Part("Clouds: light inside the clouds", "Atmosphere", c, x => x.Clouds && x.CloudsLightInside, x => x.CloudsLightInside = false),   // (1.163)
            Part("Clouds: cloud shapes", "Atmosphere", c, x => x.Clouds && x.CloudsShapesNubis, x => x.CloudsShapesNubis = false),   // (1.163)
            Part("Clouds: shadows follow the clouds", "Shadows", c, x => x.Clouds && x.CloudsShadows && x.CloudShadowsFollow && x.SoftShadows, x => x.CloudShadowsFollow = false),   // (1.155)
            Off("The weather's layers round you (listed and hidden)", "Atmosphere", c, x => x.WeatherLayers, x => x.WeatherLayers = false),
            Off("Overcast: broad sky occlusion", "Atmosphere", c, x => x.OvercastAo, x => x.OvercastAo = false),
            Off("Overcast: darker under roofs under cloud", "Atmosphere", c, x => x.OvercastRoofs, x => x.OvercastRoofs = false),
            Off("Overcast: no sky light in the haze under roofs", "Atmosphere", c, x => x.OvercastHazeRoofs, x => x.OvercastHazeRoofs = false),

            // Shadows
            Off("Soft sun shadows", "Shadows", c, x => x.SoftShadows, x => x.SoftShadows = false),
            Part("Soft sun shadows: denoise soft edges", "Shadows", c, x => x.SoftShadows && x.SoftShadowDenoise, x => x.SoftShadowDenoise = false),
            Part("Soft sun shadows: rays towards the sun", "Shadows", c, x => x.SoftShadows && x.SoftShadowRays, x => x.SoftShadowRays = false),
            Part("Soft sun shadows: micro-shadowing", "Shadows", c, x => x.SoftShadows && x.MicroShadows, x => x.MicroShadows = false),
            Off("Contact shadows (the sun's)", "Shadows", c, x => x.SunContactShadows, x => x.SunContactShadows = false),
            Off("Real thickness for characters", "Shadows", c, x => x.ContactRealThickness, x => x.ContactRealThickness = false),
            Off("Lightwarden ambient occlusion", "Shadows", c, x => x.Ao, x => x.Ao = false),
            Part("AO: smooth (edge-aware filter)", "Shadows", c, x => x.Ao && x.AoFilter, x => x.AoFilter = false),
            Part("AO: smoother on characters", "Shadows", c, x => x.Ao && x.AoSmoothChara, x => x.AoSmoothChara = false),   // (1.151)
            Part("AO: smoother on the ground", "Shadows", c, x => x.Ao && x.AoSmoothGround, x => x.AoSmoothGround = false),   // (1.207.3)
            Off("Capsule shadows", "Shadows", c, x => x.CapsuleShadows, x => x.CapsuleShadows = false),
            Off("Shadows on the nearest lamps", "Shadows", c, x => x.LampShadows, x => x.LampShadows = false),
            Part("Soft lamp shadows", "Shadows", c, x => x.LampShadows && x.SoftLampShadows, x => x.SoftLampShadows = false),
            Part("Lamp contact shadows", "Shadows", c, x => x.LampShadows && x.LampContact, x => x.LampContact = false),
            Off("Sharper lamp shadow maps (drawn by the game)", "Shadows", c, x => x.LampGameMaps, x => x.LampGameMaps = false),
            Off("Baked shadows for every lamp (the lamps' bake)", "Shadows", c, x => x.LampBake, x => x.LampBake = false),
            Part("Lamps' bake: leaves, fences and lattices", "Shadows", c, x => x.LampBake && x.LampBakeCutOuts, x => x.LampBakeCutOuts = false),
            Part("Lamps' bake: the ground casts too", "Shadows", c, x => x.LampBake && x.LampBakeTerrain, x => x.LampBakeTerrain = false),
            Off("Lightwarden sizes the shadow maps (off: the game's sizes)", "Shadows", c, x => x.ShadowMaps, x => x.ShadowMaps = false),

            // GI
            Off("Lightwarden GI", "GI", c, x => x.Gi, x => x.Gi = false),
            Part("GI: light from effects and glowing surfaces (both at 0)", "GI", c, x => x.Gi && (x.GiEffects > 0f || x.GiGlow > 0f),
                x => { x.GiEffects = 0f; x.GiGlow = 0f; }),
            Part("GI: replaces the fill light where it sees surfaces", "GI", c, x => x.Gi && x.GiFill, x => x.GiFill = false),
            Part("GI: bounce this frame's light", "GI", c, x => x.Gi && x.GiThisFrame, x => x.GiThisFrame = false),
            Off("GI: sees off screen (the world cache)", "GI", c, x => x.Gi && x.WorldGi, x => x.WorldGi = false),
            Part("GI: the world cache: lamps light it", "GI", c, x => x.Gi && x.WorldGi && x.WorldGiLamps, x => x.WorldGiLamps = false),   // (1.164)
            Part("GI: moving characters keep their GI", "GI", c, x => x.Gi && x.GiMovingHistory, x => x.GiMovingHistory = false),        // (1.164)
            Off("Lamps light the room from their glow (the lamps' own light)", "GI", c, x => x.GiLamps, x => x.GiLamps = false),
            Off("Lamps' own light: characters cast shadows in it", "GI", c, x => x.GiLamps && x.GiLampsChara, x => x.GiLampsChara = false),
            Off("Lamps' own light: shadow maps of characters (character maps)", "GI", c, x => x.GiLamps && x.GiLampsChara && x.GiLampsCharaMaps,
                x => x.GiLampsCharaMaps = false),
            Off("Lamps' own light: real thickness for characters' shadows", "GI", c, x => x.GiLamps && x.GiLampsChara && x.GiLampsCharaRealThickness,
                x => x.GiLampsCharaRealThickness = false),
            Part("Lamps' own light: their highlights", "GI", c, x => x.GiLamps && x.GiLampsHighlights, x => x.GiLampsHighlights = false),
            Part("Contact shadows: finer near the contact", "Shadows", c, x => x.SunContactShadows && x.SunContactFine, x => x.SunContactFine = false),   // (1.165)
            Part("Lamps' own light: crisper highlights", "GI", c, x => x.GiLamps && x.GiLampsHighlights && x.GiLampsCrisp,
                x => x.GiLampsCrisp = false),   // (1.164)
            Part("Lamps' own light: on hair's soft edges, water and sheer cloth", "GI", c, x => x.GiLamps && x.GiLampsSemi, x => x.GiLampsSemi = false),
            Off("Lamps' own light: their light bounces (the bounce)", "GI", c, x => x.GiLamps && x.GiLampsBounce, x => x.GiLampsBounce = false),
            Part("Lamps' own light: the bounce's probes against light leaks", "GI", c, x => x.GiLamps && x.GiLampsBounce && x.GiLampsBounceSqrt,
                x => x.GiLampsBounceSqrt = false),   // (1.164)

            // Reflections
            Off("Lightwarden reflections", "Reflections", c, x => x.Refl, x => x.Refl = false),
            Off("Reflections: characters' gear reflects the screen", "Reflections", c, x => x.Refl && x.ReflGear, x => x.ReflGear = false),
            Off("Older gear's metal like newer gear's", "Reflections", c, x => x.Refl && x.ReflGear && x.OlderMetalLikeNewer,
                x => x.OlderMetalLikeNewer = false),
            Part("Reflections: reflect as the game's materials do (the fixes)", "Reflections", c, x => x.Refl && x.ReflFixes, x => x.ReflFixes = false),
            Part("Reflections: where the screen has nothing, the game's probe", "Reflections", c, x => x.Refl && x.ReflFixes && x.ReflProbe,
                x => x.ReflProbe = false),
            Off("Lightwarden water reflections", "Reflections", c, x => x.ReflWater, x => x.ReflWater = false),
            Part("Water reflections: steady under piers and decks", "Reflections", c, x => x.ReflWater && x.WaterSteady, x => x.WaterSteady = false),
            Part("Water: pixel-projected reflections on level water", "Reflections", c, x => x.ReflWater && x.WaterPpr, x => x.WaterPpr = false),   // (1.170)
            Part("Water: steady sloped water", "Reflections", c, x => x.ReflWater && x.WaterSteadySlopes, x => x.WaterSteadySlopes = false),   // (1.170)
            Off("Planar reflections (the mirror)", "Reflections", c, x => x.Planar, x => x.Planar = false),
            Part("Mirror: sky in the mirror", "Reflections", c, x => x.Planar && x.PlanarSky, x => x.PlanarSky = false),
            Part("Mirror: glows in the mirror", "Reflections", c, x => x.Planar && x.PlanarGlows, x => x.PlanarGlows = false),
            Part("Mirror: remember scenery that's out of view", "Reflections", c, x => x.Planar && x.PlanarWater && x.PlanarFillGaps && x.PlanarMemory, x => x.PlanarMemory = false),   // (1.126)
            Part("Mirror: smoother on calm water", "Reflections", c, x => x.Planar && x.PlanarWater && x.PlanarSmooth, x => x.PlanarSmooth = false),   // (1.166)
            Part("Water: remember far scenery", "Reflections", c, x => x.ReflWater && x.WaterSky && x.WaterSkyMemory && x.FarMemory, x => x.FarMemory = false),   // (1.127)
            Part("Steady small lights in the distance", "Upscaling", c, x => x.SteadyLights, x => x.SteadyLights = false),   // (1.141)
            Part("Longer history at a smaller render size", "Upscaling", c, x => x.LongerHistory, x => x.LongerHistory = false),   // (1.143)
            Part("Depth without the camera's jitter", "Upscaling", c, x => x.DepthNoJitter, x => x.DepthNoJitter = false),   // (1.184)
            Part("Depth edges follow the picture", "Upscaling", c, x => x.DepthNoJitter && x.DepthFollowPicture, x => x.DepthFollowPicture = false),   // (1.185)
            Part("Mirror: reflect what the camera doesn't see", "Reflections", c, x => x.Planar && x.PlanarRemember, x => x.PlanarRemember = false),
            Off("Lightwarden's own water shaders", "Reflections", c, x => x.WaterOwn, x => x.WaterOwn = false),
            Part("Water: ripples and rain rings in the full normal", "Reflections", c, x => x.WaterOwn && x.WaterOwnRipples, x => x.WaterOwnRipples = false),
            Part("Water: sun glint the size of the sun", "Reflections", c, x => x.WaterOwn && x.WaterOwnGlint, x => x.WaterOwnGlint = false),
            Part("Water: refraction to the real depth", "Reflections", c, x => x.WaterOwn && x.WaterOwnRefract, x => x.WaterOwnRefract = false),
            Part("Water: absorption along the path", "Reflections", c, x => x.WaterOwn && x.WaterOwnAbsorb, x => x.WaterOwnAbsorb = false),
            Part("Water: caustics from the real waves", "Reflections", c, x => x.WaterOwn && x.WaterOwnCaustics, x => x.WaterOwnCaustics = false),
            Part("Water: caustics from the real waves under water", "Reflections", c, x => x.WaterOwn && x.WaterOwnDiveCaustics,
                x => x.WaterOwnDiveCaustics = false),
            Part("Cinematic water: light shafts under water", "Reflections", c, x => x.WaterOwn && x.WaterCineShafts, x => x.WaterCineShafts = false),
            Part("Cinematic water: sparkle on the surface", "Reflections", c, x => x.WaterOwn && x.WaterCineSparkle, x => x.WaterCineSparkle = false),
            Part("Cinematic water: fine detail on the waves", "Reflections", c, x => x.WaterOwn && x.WaterCineDetail, x => x.WaterCineDetail = false),
            Part("Cinematic water: clearer, richer colour", "Reflections", c, x => x.WaterOwn && x.WaterCineColour, x => x.WaterCineColour = false),
            Part("Cinematic water: crisper caustics, colour fringes", "Reflections", c, x => x.WaterOwn && x.WaterCineCrisp, x => x.WaterCineCrisp = false),
            Part("Water: rivers flow round rocks and banks", "Reflections", c, x => x.WaterOwn && x.WaterWaves && x.WaterFlow, x => x.WaterFlow = false),   // (1.112 WS2)
            Part("Water: foam on the rivers' flow", "Reflections", c, x => x.WaterOwn && x.WaterWaves && x.WaterFlow && x.WaterFlowFoam, x => x.WaterFlowFoam = false),   // (1.112.1)
            Part("Water: water parallax", "Reflections", c, x => x.WaterOwn && x.WaterWaves && x.WaterParallax, x => x.WaterParallax = false),
            Part("Water: crest light in the sun's colour", "Reflections", c, x => x.WaterOwn && x.WaterWaves && x.WaterOcean && x.WaterCrestLight
                && x.WaterCrestSun, x => x.WaterCrestSun = false),   // (1.167)
            Off("Wet streets (wet surfaces)", "Reflections", c, x => x.Wet, x => x.Wet = false),
            Part("Wet streets: rings where drops land", "Reflections", c, x => x.Wet && x.WetRings, x => x.WetRings = false),
            Off("Ripples from characters and rain", "Reflections", c, x => x.Ripples, x => x.Ripples = false),
            Off("Snow settles", "Reflections", c, x => x.Snow, x => x.Snow = false),
            Off("Sparkle on snow and sand", "Reflections", c, x => x.Sparkle, x => x.Sparkle = false),   // (1.82 SS)
            Part("Steps ripple the puddles", "Reflections", c, x => x.Wet && x.StepRipples, x => x.StepRipples = false),   // (1.82 SS)
            Off("Specular anti-aliasing", "Reflections", c, x => x.SpecAa, x => x.SpecAa = false),

            // Skin
            Off("Lightwarden skin", "Skin", c, x => x.Skin, x => x.Skin = false),
            Off("Light through thin skin", "Skin", c, x => x.SkinTransmission, x => x.SkinTransmission = false),
            Off("Light through thin skin: GPose lights and the game's lamps", "Skin", c, x => x.SkinTransmissionLights, x => x.SkinTransmissionLights = false),   // (1.131)
            Off("Light through hair", "Skin", c, x => x.HairTransmission, x => x.HairTransmission = false),
            Part("Light through hair: soft light in hair", "Skin", c, x => x.HairTransmission && x.HairSoftLight, x => x.HairSoftLight = false),
            Part("Light through hair: soft shadows inside hair", "Skin", c, x => x.HairTransmission && x.HairSoftShadows, x => x.HairSoftShadows = false),
            Off("Hair's see-through shadows", "Skin", c, x => x.HairOpacity, x => x.HairOpacity = false),
            Off("Hair: lighter hair-on-hair shadows (wider maps)", "Skin", c, x => x.HairWideSoft, x => x.HairWideSoft = false),   // (1.129)
            Off("Eyes: lid shadow", "Skin", c, x => x.EyeLidShadow, x => x.EyeLidShadow = false),   // (1.128)
            Off("Eyes: wet highlight", "Skin", c, x => x.EyeWet, x => x.EyeWet = false),
            Off("Eyes: the white of the eye", "Skin", c, x => x.EyeWhite, x => x.EyeWhite = false),
            Off("Eyes: living pupils", "Skin", c, x => x.EyePupils, x => x.EyePupils = false),   // (1.171)
            Off("Eyes: light through the cornea", "Skin", c, x => x.EyeCornea, x => x.EyeCornea = false),
            Off("Eyes: depth in the iris", "Skin", c, x => x.EyeDepth, x => x.EyeDepth = false),
            Off("Eyes: glow in the pupils", "Skin", c, x => x.EyeGlow, x => x.EyeGlow = false),
            Off("Skin: sharper highlights", "Skin", c, x => x.SkinSharp, x => x.SkinSharp = false),   // (1.130)
            Off("Skin: no shine in creases", "Skin", c, x => x.SkinCrease, x => x.SkinCrease = false),
            Off("Hair edges get the core's GI and AO", "Skin", c, x => x.HairEdgesMatch, x => x.HairEdgesMatch = false),
            Off("Hair edges in ReShade's depth", "Skin", c, x => x.HairEdgesInDepth, x => x.HairEdgesInDepth = false),
            Off("Hair edges' motion and normals (Crashpad)", "Skin", c, x => x.HairEdgesSource, x => x.HairEdgesSource = false),

            // Characters
            Off("Foot IK", "Characters", c, x => x.FootIk, x => x.FootIk = false),
            Off("Foot IK in cutscenes", "Characters", c, x => x.FootIkCut, x => x.FootIkCut = false),   // (1.63 F)
            Off("Smooth steps", "Characters", c, x => x.StepSmoothing, x => x.StepSmoothing = false),

            // Lens
            Off("Lightwarden lens flare", "Lens", c, x => x.LensFlare, x => x.LensFlare = false),
            Part("Lens flare: Physical (Manual instead)", "Lens", c, x => x.LensFlare && x.LensFlareMode == 1, x => x.LensFlareMode = 0),   // (plugin 1.118)
            Part("Physical flare: the brightest lamps", "Lens", c, x => x.LensFlare && x.LensFlareMode == 1 && x.FlarePhysSources == 1, x => x.FlarePhysSources = 0),   // (plugin 1.119)
            Part("Physical flare: the sun just off screen (ray)", "Lens", c, x => x.LensFlare && x.LensFlareMode == 1 && x.FlarePhysOffscreen, x => x.FlarePhysOffscreen = false),
            Part("Physical flare: veiling glare", "Lens", c, x => x.LensFlare && x.LensFlareMode == 1 && x.FlarePhysVeil, x => x.FlarePhysVeil = false),
            Part("Physical flare: our clouds dim the sun", "Lens", c, x => x.LensFlare && x.LensFlareMode == 1 && x.FlarePhysClouds, x => x.FlarePhysClouds = false),
            Part("Physical flare: lens dirt (Dirtiness)", "Lens", c, x => x.LensFlare && x.LensFlareMode == 1 && x.FlarePhysDirt > 0f, x => x.FlarePhysDirt = 0f),   // (plugin 1.120)
            Part("Physical flare: the moon", "Lens", c, x => x.LensFlare && x.LensFlareMode == 1 && x.FlarePhysMoon, x => x.FlarePhysMoon = false),   // (plugin 1.122)
            Part("Physical flare: the physical sun", "Lens", c, x => x.LensFlare && x.LensFlareMode == 1 && x.FlarePhysSunDisc, x => x.FlarePhysSunDisc = false),   // (plugin 1.123)

            // ReShade
            // ((1.51, the build chat) "Hand the game's motion to ReShade" and "Hand this frame to OptiScaler" are left out: see LeftOut)
            Off("Draw light effects before the game's tonemap", "ReShade", c, x => x.PostScene, x => x.PostScene = false),

            // the cheaper settings: one step down (today's round documents: the shadow map sizes, the character maps, the clouds)
            Cheap("Sun shadow map one size down", "Shadows", c, x => x.ShadowMaps && SizeBelow(x.ShadowMapSun, SunSizes) > 0,
                x => $"{I(ShadowSize(x.ShadowMapSun, 2048))} -> {I(SizeBelow(x.ShadowMapSun, SunSizes))}",
                x => x.ShadowMapSun = SizeBelow(x.ShadowMapSun, SunSizes)),
            Cheap("Lamps on characters map one size down", "Shadows", c, x => x.ShadowMaps && SizeBelow(x.ShadowMapLamps, LampSizes) > 0,
                x => $"{I(ShadowSize(x.ShadowMapLamps, 2048))} -> {I(SizeBelow(x.ShadowMapLamps, LampSizes))}",
                x => x.ShadowMapLamps = SizeBelow(x.ShadowMapLamps, LampSizes)),
            Cheap("Lamps on scenery map one size down", "Shadows", c, x => x.ShadowMaps && SizeBelow(x.ShadowMapScenery, ScenerySizes) > 0,
                x => $"{I(ShadowSize(x.ShadowMapScenery, 4096))} -> {I(SizeBelow(x.ShadowMapScenery, ScenerySizes))}",
                x => x.ShadowMapScenery = SizeBelow(x.ShadowMapScenery, ScenerySizes)),
            Cheap("Shadows on half as many lamps", "Shadows", c, x => x.LampShadows && x.LampShadowCount > 1,
                x => $"{I(x.LampShadowCount)} -> {I(Math.Max(1, x.LampShadowCount / 2))} lamps", x => x.LampShadowCount = Math.Max(1, x.LampShadowCount / 2)),
            Cheap("Soft sun shadows one quality down", "Shadows", c, x => x.SoftShadows && SoftBelow(x.SoftShadowQuality) >= 0,
                x => $"quality {I(x.SoftShadowQuality)} -> {I(SoftBelow(x.SoftShadowQuality))}", x => x.SoftShadowQuality = SoftBelow(x.SoftShadowQuality)),
            Cheap("Character maps for 1 lamp", "GI", c, x => x.GiLamps && x.GiLampsChara && x.GiLampsCharaMaps && x.GiLampsCharaMapLamps > 1,
                x => $"{I(x.GiLampsCharaMapLamps)} -> 1 lamp", x => x.GiLampsCharaMapLamps = 1),
            Cheap("Character maps at 512", "GI", c, x => x.GiLamps && x.GiLampsChara && x.GiLampsCharaMaps && x.GiLampsCharaMapSize > 512,
                x => $"{I(x.GiLampsCharaMapSize)} -> 512", x => x.GiLampsCharaMapSize = 512),
            Cheap("Lamps' own light: soft shadows only from the brightest lamps", "GI", c, x => x.GiLamps && !x.GiLampsImportance,
                x => $"off -> on ({I(Math.Clamp(x.GiLampsImportanceK, 1, 4))} lamps)", x => x.GiLampsImportance = true),
            Cheap("The bounce: half the rays a probe", "GI", c, x => x.GiLamps && x.GiLampsBounce && x.GiLampsBounceRays > 32,
                x => $"{I(x.GiLampsBounceRays)} -> {I(Math.Max(32, x.GiLampsBounceRays / 64 * 32))}", x => x.GiLampsBounceRays = Math.Max(32, x.GiLampsBounceRays / 64 * 32)),
            Cheap("The world cache: half the cells a frame", "GI", c, x => x.Gi && x.WorldGi && x.WorldGiCells > 1024,
                x => $"{I(x.WorldGiCells)} -> {I(Math.Max(1024, x.WorldGiCells / 2))}", x => x.WorldGiCells = Math.Max(1024, x.WorldGiCells / 2)),
            Cheap("GI one quality down", "GI", c, x => x.Gi && x.GiQuality > 0, x => $"quality {I(x.GiQuality)} -> {I(x.GiQuality - 1)}", x => x.GiQuality -= 1),
            Cheap("Glow light every other frame", "GI", c, x => x.Gi && !x.GiEffectsHalfRate, x => "off -> on", x => x.GiEffectsHalfRate = true),
            Cheap("Reflections one quality down", "Reflections", c, x => x.Refl && x.ReflQuality > 0,
                x => $"quality {I(x.ReflQuality)} -> {I(x.ReflQuality - 1)}", x => x.ReflQuality -= 1),
            Cheap("The mirror at half size", "Reflections", c, x => x.Planar && x.PlanarFull, x => "full -> half", x => x.PlanarFull = false),
            Cheap("AO one quality down", "Shadows", c, x => x.Ao && x.AoQuality > 0, x => $"quality {I(x.AoQuality)} -> {I(x.AoQuality - 1)}", x => x.AoQuality -= 1),
            Cheap("Fog one quality down", "Atmosphere", c, x => x.Fog && x.FogQuality > 0, x => $"quality {I(x.FogQuality)} -> {I(x.FogQuality - 1)}",
                x => x.FogQuality -= 1),
            Cheap("Clouds' steps halved", "Atmosphere", c, x => x.Clouds && x.CloudsSteps > 32, x => $"{I(x.CloudsSteps)} -> {I(Math.Max(32, x.CloudsSteps / 2))} steps",
                x => x.CloudsSteps = Math.Max(32, x.CloudsSteps / 2)),
            Cheap("Clouds: one pixel in four each frame", "Atmosphere", c, x => x.Clouds && x.CloudsEvery, x => "every pixel -> one in four",
                x => x.CloudsEvery = false),
            Cheap("Skin one quality down", "Skin", c, x => x.Skin && x.SkinQuality > 0, x => $"quality {I(x.SkinQuality)} -> {I(x.SkinQuality - 1)}",
                x => x.SkinQuality -= 1),
        };
        return r;
    }

    /// <summary>The last row: Lightwarden off entirely (its master switch), the ceiling.</summary>
    internal static SweepRow Master(Configuration c) => new("Lightwarden off entirely (the ceiling)", "(top)", () => c.Enabled, () => c.Enabled = false);

    /// <summary>Options that draw or compute each frame but are left out of the sweep on purpose, with the reason.</summary>
    internal static readonly (string Name, string Why)[] LeftOut =
    {
        ("GPU time per feature: Measure; CPU time and the frame: Measure", "the sweep's second opinion reads them; their own cost is a few timestamps"),
        ("Hand the game's motion to ReShade, Hand this frame on for frame generation", "hand-offs to other software (frame generation), not passes of Lightwarden's: not switched in the middle of play"),
        ("Lightwarden's camera (Camera page)", "it chooses the ReShade effects' settings and has no pass of its own; its cost is in the effects"),
        ("Stacked depth of field, GPose focus, the autofocus, Find the speaker", "GPose and cutscenes only; the sweep runs in normal play"),
        ("The sun's angle, smoothing, dawn and dusk, the strengths and colours", "they move or scale light the game draws anyway: no pass"),
        ("Overcast: softer shadows, sun into the sky, sun higher, fainter shafts, morning fog, broader reflections",
            "parameters of passes listed above (their tooltips: no cost)"),
        ("Cull the mirror's redraws; Glow light every other frame; Keep within video memory",
            "savings: off would only add work (the second is in the cheaper table as on)"),
        ("Hide the game's own clouds; Hide the game's lens flare", "off adds the game's own draws back"),
        ("Compare boxes, test views and debug views", "tests, not options; Clear tests turns them off"),
        ("Draw ReShade's effects before the game's UI; Keep the picture's alpha", "where ReShade draws, not how much: no work of their own beyond a copy"),
        ("The depth pass in one dispatch", "a faster way to the same picture (round 1.26.0): off only adds work"),
        ("Per-zone and per-light edits (strengths, the lamp bake's overrides, the weather layers' ticks)", "data, not options"),
    };
}
