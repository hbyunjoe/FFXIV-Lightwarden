using System;
using System.Collections.Generic;

namespace Lightwarden;

// (plugin 1.205.5) Our ReShade effects' built-in defaults moved to the shipped Default look's (effects of 1.205.5: Tonemap 1.13, Grade
// 1.3.0 and the rest). Before, a player whose first start never got the Default look's picture into ReShade (ReShade skipping effects
// that were off, an effect taking over a minute to compile, ReShade's Auto Save off) was left on the files' old values: AgX, no limit
// on the metering, no local exposure, the grade at zero, the "weird look" of the first days. Now anything not set lands on the look.
//
// A preset's ReShade part lists only the values that differ from the files' defaults, so a part written before this change means the
// OLD default wherever it names nothing. This table keeps both for every value that moved: a part without "fxDefaults": 2 (written
// before 1.205.5: presets, picture styles) takes the old one, a newer part the new one, whatever the effect files on the disk say (a
// player may have the new plugin with the old files, or the other way round). New parts list these values always, so they never
// depend on the files at all. Written by the generator from the effect files of 1.205.4 and 1.205.5; not edited by hand.
// (1.207) Edited by hand: LensDirt's new default 0.1 -> 0.05, Lens 1.7.0's and the Default look's (his pick: subtle). "Reset to
// default" and a part that names none get 0.05; parts since 1.205.5 always name it, so they keep their number (a player's own
// "Lens dirt" still at the old 0.1 is moved once: FxTabs.cs LensDirtNudgeTick).
internal static class FxShift
{
    public const int PartVersion = 2;   // "fxDefaults" in a ReShade part written by 1.205.5 or later

    // (file, value) -> (the old built-in default, the new one); bools as 0/1, ints as whole numbers
    public static readonly Dictionary<(string file, string name), (float[] old, float[] now)> Table = new()
    {
        [("Lightwarden_Bloom.fx", "BloomRadius")] = (new[] { 0.5f }, new[] { 0.58f }),
        [("Lightwarden_Bloom.fx", "BloomStrength")] = (new[] { 0.04f }, new[] { 0.095f }),
        [("Lightwarden_Bloom.fx", "ConvFringes")] = (new[] { 0.3f }, new[] { 0.44f }),
        [("Lightwarden_Bloom.fx", "ConvReach")] = (new[] { 0.03f }, new[] { 0.081f }),
        [("Lightwarden_Bloom.fx", "ConvSpikes")] = (new[] { 0.3f }, new[] { 0.25f }),
        [("Lightwarden_Bloom.fx", "ConvStreaks")] = (new[] { 0.85f }, new[] { 0.76f }),
        [("Lightwarden_Bloom.fx", "ConvStrength")] = (new[] { 0.017f }, new[] { 0.11f }),
        [("Lightwarden_Diffusion.fx", "DiffBlack")] = (new[] { 0.6f }, new[] { 0.95f }),
        [("Lightwarden_Diffusion.fx", "DiffHighlights")] = (new[] { 0.75f }, new[] { 0.7f }),
        [("Lightwarden_Diffusion.fx", "DiffSize")] = (new[] { 0.5f }, new[] { 0.28f }),
        [("Lightwarden_Diffusion.fx", "DiffStrength")] = (new[] { 0.1f }, new[] { 0.105f }),
        [("Lightwarden_DoF.fx", "Anamorphic")] = (new[] { 1.0f }, new[] { 1.75f }),
        [("Lightwarden_DoF.fx", "BladeCurve")] = (new[] { 0.3f }, new[] { 0.75f }),
        [("Lightwarden_DoF.fx", "Bubble")] = (new[] { 0.0f }, new[] { 0.2f }),
        [("Lightwarden_DoF.fx", "CatEye")] = (new[] { 0.0f }, new[] { 1.0f }),
        [("Lightwarden_DoF.fx", "EdgeFeather")] = (new[] { 0.5f }, new[] { 1.0f }),
        [("Lightwarden_DoF.fx", "EdgeMatte")] = (new[] { 0.0f }, new[] { 1.0f }),
        [("Lightwarden_DoF.fx", "FNumber")] = (new[] { 2.8f }, new[] { 1.4f }),
        [("Lightwarden_DoF.fx", "FallbackFoV")] = (new[] { 45.0f }, new[] { 50.000034f }),
        [("Lightwarden_DoF.fx", "FarMax")] = (new[] { 2.0f }, new[] { 1.25f }),
        [("Lightwarden_DoF.fx", "Fringing")] = (new[] { 0.0f }, new[] { 0.03f }),
        [("Lightwarden_DoF.fx", "Highlights")] = (new[] { 0.75f }, new[] { 0.9f }),
        [("Lightwarden_DoF.fx", "ManualDistance")] = (new[] { 3.0f }, new[] { 0.28f }),
        [("Lightwarden_DoF.fx", "NearMax")] = (new[] { 2.0f }, new[] { 1.0f }),
        [("Lightwarden_DoF.fx", "OnionRings")] = (new[] { 0.0f }, new[] { 0.87f }),
        [("Lightwarden_DoF.fx", "Smoothness")] = (new[] { 1.0f }, new[] { 0.856f }),
        [("Lightwarden_DoF.fx", "Swirl")] = (new[] { 0.0f }, new[] { 1.0f }),
        [("Lightwarden_Finish.fx", "FinGrain")] = (new[] { 0.0f }, new[] { 0.3f }),
        [("Lightwarden_Finish.fx", "FinGrainColour")] = (new[] { 0.2f }, new[] { 0.0f }),
        [("Lightwarden_Finish.fx", "FinGrainSize")] = (new[] { 1.6f }, new[] { 1.67f }),
        [("Lightwarden_Finish.fx", "FinSharp")] = (new[] { 0.0f }, new[] { 0.4f }),
        [("Lightwarden_Grade.fx", "GrClarity")] = (new[] { 0.0f }, new[] { 50.0f }),
        [("Lightwarden_Grade.fx", "GrContrast")] = (new[] { 0.0f }, new[] { 30.0f }),
        [("Lightwarden_Grade.fx", "GrDither")] = (new[] { 1f }, new[] { 0f }),
        [("Lightwarden_Grade.fx", "GrVibrance")] = (new[] { 0.0f }, new[] { 11.0f }),
        [("Lightwarden_Grade.fx", "MixSatG")] = (new[] { 0.0f }, new[] { -9.0f }),
        [("Lightwarden_Grade.fx", "MixSatY")] = (new[] { 0.0f }, new[] { -10.0f }),
        [("Lightwarden_Halation.fx", "HalAmount")] = (new[] { 0.33f }, new[] { 1.6f }),
        [("Lightwarden_Halation.fx", "HalResponse")] = (new[] { 0.5f }, new[] { 0.28f }),
        [("Lightwarden_Halation.fx", "HalSize")] = (new[] { 0.75f }, new[] { 0.55f }),
        [("Lightwarden_Lens.fx", "LensCA")] = (new[] { 0.0f }, new[] { 0.75f }),
        [("Lightwarden_Lens.fx", "LensDirt")] = (new[] { 0.0f }, new[] { 0.05f }),   // (1.207: was 0.1)
        [("Lightwarden_Lens.fx", "LensDirtLook")] = (new[] { 0.0f }, new[] { 1.0f }),
        [("Lightwarden_Lens.fx", "LensDirtOwnColour")] = (new[] { 1.0f }, new[] { 0.25f }),
        [("Lightwarden_Lens.fx", "LensDirtPicture")] = (new[] { 1.0f }, new[] { 0.15f }),
        [("Lightwarden_Lens.fx", "LensDirtReach")] = (new[] { 0.5f }, new[] { 0.45f }),
        [("Lightwarden_Lens.fx", "LensDirtSeed")] = (new[] { 0.0f }, new[] { 43.0f }),
        [("Lightwarden_Lens.fx", "LensFallbackFoV")] = (new[] { 45.0f }, new[] { 50.0f }),
        [("Lightwarden_Lens.fx", "LensRainSize")] = (new[] { 1.0f }, new[] { 0.5f }),
        [("Lightwarden_Light.fx", "LightDehaze")] = (new[] { 0.0f }, new[] { 7.0f }),
        [("Lightwarden_Light.fx", "LightExposure")] = (new[] { 0.0f }, new[] { 0.02f }),
        [("Lightwarden_Light.fx", "LightLocal")] = (new[] { 0.5f }, new[] { 0.42f }),
        [("Lightwarden_MotionBlur.fx", "ShutterSpeed")] = (new[] { 100.0f }, new[] { 48.0f }),
        [("Lightwarden_Tonemap.fx", "TmAdapt")] = (new[] { 1.5f }, new[] { 1.0f }),
        [("Lightwarden_Tonemap.fx", "TmCurve")] = (new[] { 0.0f }, new[] { 6.0f }),
        [("Lightwarden_Tonemap.fx", "TmFollow")] = (new[] { 50.0f }, new[] { 45.0f }),
        [("Lightwarden_Tonemap.fx", "TmLimit")] = (new[] { 0f }, new[] { 1f }),
        [("Lightwarden_Tonemap.fx", "TmLocal")] = (new[] { 0f }, new[] { 1f }),
        [("Lightwarden_Tonemap.fx", "TmLocalHigh")] = (new[] { 50.0f }, new[] { 33.0f }),
        [("Lightwarden_Tonemap.fx", "TmLocalLow")] = (new[] { 35.0f }, new[] { 50.0f }),
        [("Lightwarden_Tonemap.fx", "TmLocalMid")] = (new[] { 1.0f }, new[] { 0.5f }),
        [("Lightwarden_Tonemap.fx", "TmLocalSize")] = (new[] { 12.0f }, new[] { 13.0f }),
        [("Lightwarden_Tonemap.fx", "TmLutMix")] = (new[] { 1.0f }, new[] { 0.0f }),
        [("Lightwarden_Tonemap.fx", "TmMaxDown")] = (new[] { 1.5f }, new[] { 1.8f }),
        [("Lightwarden_Tonemap.fx", "TmMaxUp")] = (new[] { 2.5f }, new[] { 2.0f }),
    };

    public static bool Has(string file, string name) => Table.ContainsKey((file, name));

    /// <summary>The default a ReShade part means for a value it doesn't name: the old one for a part written before 1.205.5.</summary>
    public static bool TryGet(string file, string name, bool oldPart, out float[] value)
    {
        if (Table.TryGetValue((file, name), out var e)) { value = oldPart ? e.old : e.now; return true; }
        value = Array.Empty<float>();
        return false;
    }
}
