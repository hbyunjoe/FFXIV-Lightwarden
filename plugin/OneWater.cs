using System;
using System.IO.MemoryMappedFiles;
using System.Threading;
using Dalamud.Bindings.ImGui;

namespace Lightwarden;

internal sealed unsafe class OneWater : IDisposable
{
    private const string MappingName = @"Local\Lightwarden.Water.v1";
    private const int Size = 4096, OutAt = 128;
    private const uint Magic = 0x4157574Cu;
    internal const uint On = 1u, Moves = 2u, Ripples = 4u, OwnWind = 8u, Tells = 16u, Round = 32u, Bends = 64u, Straight = 128u;
    internal const uint Knows = 1u, Drawn = 4u, Failed = 8u, Made = 16u, Surface = 32u, Light = 64u, Ice = 128u, NoSea = 256u, Rays = 512u, Flows = 1024u, Bent = 2048u;

    private MemoryMappedFile? file;
    private MemoryMappedViewAccessor? view;
    private byte* ptr;
    private bool failed, said;
    public string Error { get; private set; } = "";

    /// <summary>Once a frame while it is on, and once after it was switched off (one_water.hpp's In: the same order).</summary>
    public void Publish(uint flags, ReadOnlySpan<float> v)
    {
        var on = (flags & On) != 0u;
        if (failed || !on && !said) return;
        if (ptr == null)
        {
            try
            {
                file = MemoryMappedFile.CreateOrOpen(MappingName, Size, MemoryMappedFileAccess.ReadWrite);
                view = file.CreateViewAccessor(0, Size, MemoryMappedFileAccess.ReadWrite);
                byte* p = null;
                view.SafeMemoryMappedViewHandle.AcquirePointer(ref p);
                ptr = p;
            }
            catch (Exception ex) { failed = true; Error = ex.Message; Close(); return; }
        }
        said = on;
        var seqPtr = (uint*)(ptr + 8);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)ptr = Magic; *(uint*)(ptr + 4) = 1u; *(uint*)(ptr + 12) = flags;
        *(ulong*)(ptr + 16) = (ulong)Environment.TickCount64;
        for (var i = 0; i < 24; i++) ((float*)(ptr + 24))[i] = i < v.Length && float.IsFinite(v[i]) ? v[i] : 0f;
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }
    /// <summary>What the add-on says of the last frame.</summary>
    public (uint Status, uint Drawn, uint Left, float Height) Told()
        => ptr == null || *(uint*)(ptr + OutAt) == 0u ? default : (*(uint*)(ptr + OutAt + 4), *(uint*)(ptr + OutAt + 8), *(uint*)(ptr + OutAt + 12), *(float*)(ptr + OutAt + 24));

    private void Close()
    {
        if (ptr != null) { try { view?.SafeMemoryMappedViewHandle.ReleasePointer(); } catch { } }
        ptr = null;
        try { view?.Dispose(); } catch { }
        try { file?.Dispose(); } catch { }
        view = null; file = null;
    }
    public void Dispose()
    {
        if (ptr != null) Publish(0u, default);
        Close();
    }
}

public sealed partial class Plugin
{
    internal const uint OneWaterAddon = 30946;
    internal const uint WaterRoundAddon = 40017;
    internal const uint WaterStraightAddon = 40079;
    internal readonly OneWater oneWater = new();
    private bool oneWaterBroken;
    /// <summary>The new water is asked for, and there is an add-on that has it.</summary>
    internal bool OneWaterOn => LwOn && (PublicBuild ? config.WaterOwn : config.WaterOne) && AddonMinorNow >= OneWaterAddon && !oneWaterBroken && !InHouse;

    /// <summary>(package 247) The simulation of the water round the player is asked for.</summary>
    private bool WaterRoundOn => OneWaterOn && config.WaterOneRound && AddonMinorNow >= WaterRoundAddon && capsules != null && !capsulesBroken && Gm(GameFeature.Characters);

    private void OneWaterFrame()
    {
        if (oneWaterBroken) return;
        try
        {
            var c = config;
            if (c.Waves200 && OneWaterOn) WavesOf200(c);
            var flags = !OneWaterOn ? 0u : OneWater.On | (c.WaterOneMoves ? OneWater.Moves : 0u) | (c.WaterOneRipples ? OneWater.Ripples : 0u) | (c.FogOwnWind ? OneWater.OwnWind : 0u)
                | OneWater.Tells | (c.WaterOneRound ? OneWater.Round : 0u) | (c.WaterOneBend ? OneWater.Bends : 0u) | (c.WaterOneRefract ? 0u : OneWater.Straight);
            Span<float> v = stackalloc float[24];
            v[0] = waterWaves.Level; v[1] = Lim(c.WaterWavesHeight, 0f, 3f); v[2] = Lim(c.WaterWavesChop, 0f, 1f); v[3] = Lim(c.FogWindDir, -720f, 720f);
            v[4] = Lim(c.WaterOneFoam, 0f, 3f); v[5] = Lim(c.WaterOneFoamAmount, 0f, 1f); v[6] = Lim(c.WaterOneShore, 0f, 3f); v[7] = Lim(c.WaterOneCrest, 0f, 3f);
            v[8] = Lim(c.WaterOneClear, 0.1f, 10f); v[9] = Lim(c.WaterOneRich, 0f, 2f); v[10] = Lim(c.WaterOneLight, 0f, 3f); v[11] = Lim(c.WaterOneGlitter, 0f, 8f);
            v[12] = Lim(c.WaterOneFlow, 0f, 3f); v[13] = Lim(c.WaterOneRiverFoam, 0f, 3f); v[14] = Lim(c.WaterRiverSize, 0.03f, 3.9f); v[15] = 1f;
            v[16] = Lim(c.WaterOnePeople, 0f, 2f); v[17] = Lim(c.WaterOneWaves, 0f, 2f); v[18] = Lim(c.WaterOneLasts, 0.25f, 3f);
            oneWater.Publish(flags, v);
        }
        catch (Exception ex)
        {
            oneWaterBroken = true;
            Log.Error(ex, "Lightwarden: the new water failed; off for this session.");
            try { oneWater.Publish(0u, default); } catch { }
        }
    }

    /// <summary>Once, when this water is first drawn for a player of an older version.</summary>
    private void WavesOf200(Configuration c)
    {
        c.Waves200 = false;
        lock (settingsLock)
        {
            var same = !string.IsNullOrEmpty(c.PresetLoadedHash) && PresetCore.LookHash(c, c.QualityLook) == c.PresetLoadedHash;
            if (MathF.Abs(c.WaterWavesHeight - 1.04f) < 0.001f) c.WaterWavesHeight = 0.63f;
            if (MathF.Abs(c.WaterWavesChop - 0.05f) < 0.001f) c.WaterWavesChop = 0.06f;
            if (same) c.PresetLoadedHash = PresetCore.LookHash(c, c.QualityLook);
        }
        MarkConfigChanged();
    }

    /// <summary>Its own page: Water &amp; Surfaces > New water.</summary>
    private bool DrawOneWater(Configuration c)
    {
        var changed = false;
        const string same = "";
        Ui.Heading("Water##one", "The game's 420 kinds of water become one: waves, foam, colour and light all follow the same simulated sea, with path tracing on or off.");
        changed |= Ui.Checkbox("Lightwarden's water##one", ref c.WaterOwn);
        if (ImGui.IsItemHovered()) Ui.Tip("All water is drawn by one shader of Lightwarden's, and none of the game's own water pictures is left in it. Waterfalls and frozen rivers stay the "
            + "game's.\nCost: Low to Medium, only with water in view.");
        if (!c.WaterOwn) return changed;
        if (AddonMinorNow < OneWaterAddon) ImGui.TextDisabled(NeedsAddon + " Until then the water is as it was.");
        ImGui.TextDisabled(OneWaterText());
        void Slider(string label, ref float v, float lo, float hi, string tip, string form = "%.2f")
        {
            ImGui.SetNextItemWidth(220);
            changed |= Ui.SliderFloat(label, ref v, lo, hi, form);
            if (ImGui.IsItemHovered()) Ui.Tip(tip);
        }
        Ui.Heading("Waves##one");
        Slider("Height##one", ref c.WaterWavesHeight, 0f, 3f, "How high the waves are. The weather sets the rest: calm on a clear day, rough in Gales." + same);
        Slider("Choppiness##one", ref c.WaterWavesChop, 0f, 1f, "0: round swells. 1: sharp crests between wide troughs." + same);
        changed |= Ui.Checkbox("They move the surface##one", ref c.WaterOneMoves);
        if (ImGui.IsItemHovered()) Ui.Tip("Seas and lakes really rise and fall within 100 m of you. Off: a flat surface that is only shaded as waves.\nCost: a few more triangles.");
        changed |= Ui.Checkbox("Rain and steps ripple it##one", ref c.WaterOneRipples);
        if (ImGui.IsItemHovered()) Ui.Tip("Needs \"Ripples from characters and rain\" (Mirror page).");
        Ui.Heading("Foam##one");
        Slider("Foam##one", ref c.WaterOneFoam, 0f, 2f, "How white all foam is: on crests, at the shore, in rivers. 0: none.");
        Slider("How soon waves break##one", ref c.WaterOneFoamAmount, 0f, 1f, "0: only the sharpest crests turn white. 1: most do.");
        Slider("At the shore##one", ref c.WaterOneShore, 0f, 2f, "The foam where the water runs up a beach and round what stands in it.");
        if (AddonMinorNow >= WaterRoundAddon)
        {
            Ui.Heading("Round you##one");
            changed |= Ui.Checkbox("The water flows round you##one", ref c.WaterOneRound);
            if (ImGui.IsItemHovered()) Ui.Tip("Within 20 m of you the water really flows: foam is carried along, curls up behind rocks and runs back down the beach, and people wading through push it "
                + "aside. Off: foam stays where it is made.\nCost: Low near a shore, a river or people in the water; almost free elsewhere.");
            if (c.WaterOneRound)
            {
                Slider("Waves people make##one", ref c.WaterOneWaves, 0f, 2f, "How high the waves are round whoever runs, swims or jumps in. 1: up to about 10 cm. They come back from rocks and walls. Needs \"Rain and steps ripple it\" above.");
                Slider("Foam people make##one", ref c.WaterOnePeople, 0f, 2f, "How much foam is left behind somebody who runs or splashes. 0: none.");
                Slider("Foam lasts##one", ref c.WaterOneLasts, 0.25f, 3f, "How long foam stays on the water before its last threads are gone.");
            }
        }
        Ui.Heading("Colour and light##one");
        Slider("Clearness##one", ref c.WaterOneClear, 0.25f, 4f, "How far you see into the water. 1: as clear as the zone's own water.");
        Slider("Richer colour##one", ref c.WaterOneRich, 0f, 2f, "Deeper, more saturated colours at the same brightness. 0: the zone's own.");
        Slider("Light on the floor##one", ref c.WaterOneLight, 0f, 3f, "The moving pattern of sunlight on the floor under water. It comes from the waves you see. 0: none.");
        Slider("The sun's glitter##one", ref c.WaterOneGlitter, 0f, 4f, "How bright the sun's and the moon's path on the water is.");
        Slider("Light through crests##one", ref c.WaterOneCrest, 0f, 3f, "Toward a low sun, high waves glow with the water's colour. 0: off.");
        if (AddonMinorNow >= WaterStraightAddon)
        {
            changed |= Ui.Checkbox("Refraction##one", ref c.WaterOneRefract);
            if (ImGui.IsItemHovered()) Ui.Tip("Water bends what you see through it: the floor looks shallower than it is, and wavers with the waves. Off: you look straight down, as through clear "
                + "glass.\nCost: Almost free.");
        }
        if (AddonMinorNow >= WaterRoundAddon)
        {
            ImGui.BeginDisabled(!c.WaterOneRefract && AddonMinorNow >= WaterStraightAddon);
            changed |= Ui.Checkbox("Rays for what lies under it##one", ref c.WaterOneBend);
            ImGui.EndDisabled();
            if (ImGui.IsItemHovered()) Ui.Tip("With path tracing on: at the picture's edge and behind rocks, where the screen doesn't show what lies under the water, a ray finds it. Off: what the screen has "
                + "is stretched over those places.\nCost: Almost free, a ray only where one is needed.");
        }
        Ui.Heading("Rivers##one");
        Slider("Flow##one", ref c.WaterOneFlow, 0f, 2f, "How much a river slows in the shallows and turns round rocks and banks. 0: the game's one speed everywhere.");
        Slider("Foam behind rocks##one", ref c.WaterOneRiverFoam, 0f, 2f, "The foam a river stirs up where something stands in it, and carries along.");
        Slider("Size of their waves##one", ref c.WaterRiverSize, 0.25f, 2f, "Lower: smaller, busier waves." + same);
        changed |= DrawWavesPerWeather(this, c);
        if (ImGui.SmallButton(PublicBuild ? "Reset the water##one" : "Reset the new water##one"))
        {
            var d = Defaults;
            c.WaterOneMoves = d.WaterOneMoves; c.WaterOneRipples = d.WaterOneRipples; c.WaterOneFoam = d.WaterOneFoam; c.WaterOneFoamAmount = d.WaterOneFoamAmount;
            c.WaterOneShore = d.WaterOneShore; c.WaterOneCrest = d.WaterOneCrest; c.WaterOneClear = d.WaterOneClear; c.WaterOneRich = d.WaterOneRich;
            c.WaterOneLight = d.WaterOneLight; c.WaterOneGlitter = d.WaterOneGlitter; c.WaterOneFlow = d.WaterOneFlow; c.WaterOneRiverFoam = d.WaterOneRiverFoam;
            c.WaterOneRefract = d.WaterOneRefract;
            c.WaterOneRound = d.WaterOneRound; c.WaterOneBend = d.WaterOneBend; c.WaterOnePeople = d.WaterOnePeople; c.WaterOneWaves = d.WaterOneWaves; c.WaterOneLasts = d.WaterOneLasts;
            changed = true;
        }
        if (ImGui.IsItemHovered()) Ui.Tip(PublicBuild ? "Everything on this page but the waves' height, how sharp they are and the rivers' size." : "Everything on this page but the sliders it shares with the older water.");
        return changed;
    }
    /// <summary>What is for under water (the public build's page; the full build has it on the older water's).</summary>
    private static bool DrawUnderWater(Plugin p, Configuration c)
    {
        var changed = false;
        Ui.Heading("Under water##uwpage");
        if (!c.WaterOwn) ImGui.TextDisabled("(needs \"Lightwarden's water\" on, on the Water page)");
        ImGui.BeginDisabled(!c.WaterOwn);
        changed |= Ui.Checkbox("Caustics from the real waves##wown", ref c.WaterOwnDiveCaustics);
        if (ImGui.IsItemHovered()) Ui.Tip("The pattern of light on everything down there comes from the real waves, and follows the sun.\nCost: Almost free, only under water.");
        if (c.WaterOwnDiveCaustics)
        {
            ImGui.SetNextItemWidth(220); changed |= Ui.SliderFloat("Their strength##wown", ref c.WaterOwnDiveStrength, 0f, 4f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("1: as bright on average as the game's own pattern.");
            ImGui.SetNextItemWidth(220); changed |= Ui.SliderFloat("How deep they focus##wowndive", ref c.WaterOwnCausticsDepth, 0.25f, 4f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("Above 1 the lines are tighter and busier, as in deeper water. Below 1: broader and calmer.");
        }
        changed |= Ui.Checkbox("Light shafts##wcine", ref c.WaterCineShafts);
        if (ImGui.IsItemHovered()) Ui.Tip("Beams of sunlight through the water while you dive, moving with the waves.\nCost: Medium to Heavy, only under water.");
        if (c.WaterCineShafts)
        {
            ImGui.SetNextItemWidth(220); changed |= Ui.SliderFloat("Shafts strength##wcine", ref c.WaterCineShaftStrength, 0f, 10f, "%.2f");
            ImGui.SetNextItemWidth(220); changed |= Ui.SliderFloat("Shafts width##wcine", ref c.WaterCineShaftWidth, 1f, 10f, "%.1f");
            if (ImGui.IsItemHovered()) Ui.Tip("Wider beams, fewer of them.");
            ImGui.SetNextItemWidth(220); changed |= Ui.SliderFloat("Shafts reach (m)##wcine", ref c.WaterCineShaftReach, 10f, 300f, "%.0f m");
            ImGui.SetNextItemWidth(220); changed |= Ui.SliderFloat("Shafts quality (steps)##wcine", ref c.WaterCineShaftSteps, 8f, 96f, "%.0f");
            if (ImGui.IsItemHovered()) Ui.Tip("More steps: smoother beams, more cost (about in proportion).");
        }
        changed |= Ui.Checkbox("No wavy warp##wuw", ref c.UnderwaterNoWarp);
        if (ImGui.IsItemHovered()) Ui.Tip("Leaves out the game's wobbling screen warp under water. No measurable cost.");
        ImGui.EndDisabled();
        return changed;
    }
    private string OneWaterText()
    {
        if (oneWaterBroken) return "It failed; off until the plugin loads again (the log has why).";
        if (InHouse) return "Inside a house the game's own water stays, so aquariums are clear.";
        if (oneWater.Error.Length > 0) return "Its settings can't reach the add-on: " + oneWater.Error;
        var (s, drawn, left, height) = oneWater.Told();
        if ((s & OneWater.Knows) == 0u) return "Waiting for the add-on.";
        var t = drawn == 0u && left == 0u ? "No water in view." : string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0} water surface(s) drawn, {1} left to the game.", drawn, left);
        if ((s & OneWater.Failed) != 0u) t += " One of its shaders couldn't be made (ReShade.log has why): the game's own water stays there.";
        else if ((s & OneWater.Made) != 0u) t += " Its shaders are being made; the game's own water until then.";
        if ((s & OneWater.NoSea) != 0u) t += " The simulated sea couldn't be made (ReShade.log has why).";
        if ((s & OneWater.Ice) != 0u) t += " Frozen rivers stay the game's.";
        if (drawn != 0u && (s & OneWater.Rays) != 0u) t += " Its reflections go by its waves.";
        if (drawn != 0u && (s & OneWater.Flows) != 0u) t += " It flows round you.";
        if (drawn != 0u && (s & OneWater.Bent) != 0u) t += " Rays go down into it.";
        return drawn != 0u ? t + string.Format(System.Globalization.CultureInfo.InvariantCulture, " The sea's waves are {0:0.00} m high.", height) : t;
    }
}
