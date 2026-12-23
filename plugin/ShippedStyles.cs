using System;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json.Linq;

namespace Lightwarden;

internal static class ShippedStyles
{
    public sealed record Def(string Group, string Name, string What, string Values)
    {
        public bool NeedsMixer => Values.Contains("GrMix", StringComparison.Ordinal);
    }

    public static readonly Def[] All =
    {
        new("", "Cinematic", "More depth for every day: stronger contrast, deeper shadows, quieter blues and greens; skin and lamplight stay warm.",
            "GrContrast 82, GrTexture 28, GrClarity 56, GrPt0 2, GrPt2 46, GrPt3 70.5, GrVibrance -26, GrSaturation 4, MixSatR 14, "
            + "MixSatO 20, MixSatY -16, MixHueG -8, MixSatG -26, MixSatA -22, MixHueB -10, MixSatB -22, MixSatP -6"),
        new("Film", "Bleach bypass", "The silver left in the print: hard contrast, half the colour gone, coarse grain.",
            "GrContrast 66, GrClarity 60, GrTexture 10, GrWhites 10, GrBlacks -14, GrSaturation -46, GrVibrance 0, MixSatR 15, "
            + "WhShadowHue 210, WhShadowSat 12, WhHighHue 48, WhHighSat 6, FinGrain 0.5, FinGrainSize 1.9"),
        new("Film", "Wasteland", "Bleach bypass at its extreme: colour nearly gone, bone-white light, black shadows, a grey-green sky.",
            "GrContrast 100, GrClarity 94, GrTexture 48, GrWhites 40, GrBlacks 0, GrSaturation -80, GrVibrance 0, GrPt0 0.5, GrPt1 18.5, "
            + "GrPt2 40, GrPt3 85, MixSatR 5, MixSatO -12, MixSatY -40, MixSatG -55, MixSatA -55, MixSatB -80, MixSatP -90, MixSatM -50, "
            + "MixLumR -15, MixLumG -18, MixLumA -45, MixLumB -75, MixLumP -25, WhShadowHue 165, WhShadowSat 30, WhMidHue 66, "
            + "WhMidSat 22, WhHighHue 52, WhHighSat 38, DiffStrength 0.18, DiffSize 0.35, DiffBlack 1, FinGrain 0.7, FinGrainSize 2.2"),
        new("Film", "Cross process", "Slide film in the wrong bath: blue shadows, yellow-green lights, colours that clash a little.",
            "GrContrast 32, GrSaturation 6, GrPtR 18 52 84, GrPtG 23 55 81, GrPtB 33 50 67, GrPtEnds 0 2 12, GrPtTops 100 98 84, "
            + "MixHueG -10, MixHueB -18, FinGrain 0.4"),
        new("Film", "Split process", "Two baths for one picture: the shadows come out navy, the lights amber, with a hard line between them.",
            "GrContrast 50, GrSaturation -36, WhShadowHue 214, WhShadowSat 62, WhMidHue 20, WhMidSat 6, WhHighHue 40, "
            + "WhHighSat 74, WhBlend 10, WhBalance 4, GrPtEnds 0 1 4, GrPtTops 100 98 91, FinGrain 0.42"),
        new("Film", "Two-strip", "The two-colour film of the 1920s: everything is some mix of brick red and turquoise.",
            "GrContrast 36, GrMixRed 98 -6 8, GrMixGreen 8 64 28, GrMixBlue -7 63 44, GrSaturation 6, GrPtTops 100 98 92, GrPt0 2, "
            + "FinGrain 0.5, FinGrainSize 1.9"),
        new("Film", "Silver", "Fine-grain black and white through a yellow filter: darker skies, clear skin, deep blacks.",
            "GrContrast 38, GrClarity 58, GrTexture 12, GrSaturation -100, MixLumR 14, MixLumO 14, MixLumY 0, MixLumG -16, "
            + "MixLumA -38, MixLumB -58, MixLumP -20, GrPt1 23, GrPt3 76.5, FinGrain 0.42, FinGrainSize 1.5"),
        new("Film", "Teal and orange", "The blockbuster grade: skin and lamplight stay warm, everything else leans to teal.",
            "GrContrast 40, MixHueR 35, MixHueY -45, MixHueG 40, MixHueB -55, MixHueP -60, MixHueM 50, MixSatO 6, MixSatY -28, "
            + "MixSatG -48, MixSatA 6, MixSatB 0, MixSatP -40, WhShadowHue 192, WhShadowSat 46, WhMidHue 30, WhMidSat 6, "
            + "WhHighHue 38, WhHighSat 26, WhBlend 45"),
        new("Ideas", "Infrared", "False-colour film: leaves and grass turn pink and crimson, the sky deep teal, red paint yellow.",
            "GrContrast 36, GrMixRed 100 140 -140, GrMixGreen 62 12 26, GrMixBlue -4 58 46, GrSaturation 4, MixSatY -15, "
            + "MixSatM -10, MixSatG -30, MixLumB -12, FinGrain 0.4, FinGrainSize 1.8"),
        new("Ideas", "Red thread", "Black and white, but what is red stays red.",
            "GrContrast 44, MixSatR 35, MixSatO -72, MixSatY -100, MixSatG -100, MixSatA -100, MixSatB -100, MixSatP -100, "
            + "MixSatM -20, FinGrain 0.38"),
        new("Ideas", "Blueprint", "A cyanotype: Prussian blue and paper white.",
            "GrContrast 36, GrSaturation -100, MixLumB -20, MixLumA -10, GrPt0 6, GrPt2 47, WhShadowHue 210, WhShadowSat 90, "
            + "WhMidHue 206, WhMidSat 95, WhHighHue 200, WhHighSat 26, WhGlobalHue 208, WhGlobalSat 42, WhBlend 80, WhBalance 20, "
            + "FinGrain 0.35"),
        new("Ideas", "Flood of Light", "The First before its night came back: pale, warm, the light spilling over everything.",
            "GrContrast 12, GrClarity -10, GrSaturation -36, GrPt0 3, GrPt1 36, GrPt2 72, GrPt3 93, GrPt4 100, WhShadowHue 35, "
            + "WhShadowSat 12, WhMidHue 42, WhMidSat 11, WhHighHue 48, WhHighSat 18, DiffStrength 0.2, DiffSize 0.55, DiffBlack 0.8, "
            + "DiffWarmth 0.5, FinGrain 0.2"),
        new("Ideas", "The Void", "A world with its colour drained: violet blacks, pale light, and what purple there was.",
            "GrContrast 58, GrClarity 65, GrSaturation -62, GrPt1 16, GrPt2 41, WhShadowHue 266, WhShadowSat 70, WhMidHue 272, "
            + "WhMidSat 38, WhHighHue 255, WhHighSat 10, MixSatP 60, MixSatM 45, GrPtEnds 0 0 2, DiffStrength 0.16"),
        new("Places", "Sodium", "One street lamp and no other light: all amber, coarse grain.",
            "GrContrast 44, GrMixRed 88 30 6, GrMixGreen 24 50 4, GrMixBlue 4 7 16, GrSaturation -10, WhMidHue 30, WhMidSat 10, "
            + "FinGrain 0.55, FinGrainSize 2.4"),
        new("Places", "Liminal", "An empty corridor with the lights left on: milky blacks, a green-yellow cast, a soft picture.",
            "GrContrast -14, GrClarity -15, GrSaturation -34, MixSatG -30, MixSatR -20, GrPt0 13, GrPt4 92, WhShadowHue 165, "
            + "WhShadowSat 18, WhMidHue 80, WhMidSat 22, WhHighHue 65, WhHighSat 30, DiffStrength 0.18, DiffBlack 0.7, FinGrain 0.35"),
        new("Places", "Last train", "The city after midnight: indigo shadows, coral and pink light, no greens.",
            "GrContrast 38, GrPt0 6, GrPt1 18, GrPt2 47, GrPt3 76, GrPt4 94, MixHueO -22, MixHueY -48, MixSatY -25, MixHueG 40, "
            + "MixSatG -55, MixHueA 16, MixHueB 6, MixSatB 8, MixSatM 18, MixSatP 12, WhShadowHue 238, WhShadowSat 68, WhMidHue 300, "
            + "WhMidSat 12, WhHighHue 8, WhHighSat 46, WhBlend 38, WhBalance 2, FinGrain 0.36"),
        new("Places", "Old postcard", "A print left in the sun: creamy lights, brown shadows, a turquoise sky.",
            "GrContrast 18, GrClarity 24, GrPt0 9, GrPt1 30, GrPt4 95, GrSaturation -12, MixHueG -34, MixSatG -38, MixSatY -8, "
            + "MixLumG -10, MixHueB -62, MixSatB -8, MixLumB 14, MixHueA -8, MixSatA -30, MixSatP -40, WhShadowHue 12, "
            + "WhShadowSat 42, WhMidHue 32, WhMidSat 24, WhHighHue 47, WhHighSat 54, WhBlend 55, FinGrain 0.5, FinGrainSize 1.7"),
        new("Places", "Watchtower", "Under a guard tower's floodlight: green light, a cold blue dark, blacks that never close.",
            "GrContrast 46, GrSaturation -30, GrPt0 6, GrPt1 20, GrPt2 44, GrPt3 68, GrPt4 84, MixHueO -25, MixSatO -15, "
            + "WhShadowHue 225, WhShadowSat 22, WhMidHue 150, WhMidSat 24, WhHighHue 132, WhHighSat 72, WhBalance -15, WhBlend 35, "
            + "FinGrain 0.5"),
        new("Places", "Golden grove", "Late autumn everywhere: the greens turn gold and the rest stays as it is.",
            "GrContrast 32, GrMixRed 100 24 -24, GrMixGreen 0 100 0, GrMixBlue 0 0 100, MixHueY -58, MixHueG -100, MixHueA 8, "
            + "MixSatY 2, MixSatG 10, MixLumY 6, MixLumG 8, WhHighHue 45, WhHighSat 12, WhShadowHue 215, WhShadowSat 14"),
        new("Places", "Dead channel", "The colour of a television with no station: blue-grey, flat, full of static.",
            "GrContrast 6, GrClarity 20, GrSaturation -80, GrPt0 10, GrPt4 88, MixLumB 35, MixLumA 20, WhGlobalHue 205, "
            + "WhGlobalSat 26, WhHighHue 195, WhHighSat 10, FinGrain 0.75, FinGrainSize 3, FinGrainColour 0.1"),
    };

    private static readonly (string start, string file)[] Files =
    {
        ("Gr", "Lightwarden_Grade.fx"), ("Mix", "Lightwarden_Grade.fx"), ("Wh", "Lightwarden_Grade.fx"), ("Fin", "Lightwarden_Finish.fx"),
        ("Diff", "Lightwarden_Diffusion.fx"), ("Hal", "Lightwarden_Halation.fx"), ("Conv", "Lightwarden_Bloom.fx"), ("Bloom", "Lightwarden_Bloom.fx"),
    };

    /// <summary>A style's list as effect, control and numbers ("GrPtR 18 52 84, FinGrain 0.4").</summary>
    public static List<(string file, string name, double[] v)> Parse(string values)
    {
        var r = new List<(string, string, double[])>();
        foreach (var part in values.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var w = part.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var v = new double[w.Length - 1];
            for (var k = 0; k < v.Length; k++) v[k] = double.Parse(w[k + 1], NumberStyles.Float, CultureInfo.InvariantCulture);
            var file = "";
            foreach (var (start, f) in Files) if (w[0].StartsWith(start, StringComparison.Ordinal)) { file = f; break; }
            r.Add((file, w[0], v));
        }
        return r;
    }

    /// <summary>The same as a preset's Picture part.</summary>
    public static Preset Make(Def d)
    {
        var vals = new JObject();
        foreach (var (file, name, v) in Parse(d.Values))
        {
            if (vals[file] is not JObject o) vals[file] = o = new JObject();
            o[name] = v.Length == 1 ? new JValue(v[0]) : new JArray(v);
        }
        return new Preset
        {
            Name = d.Name, Description = d.What, WrittenBy = "Lightwarden", PictureOnly = true,
            Reshade = new JObject
            {
                ["techniques"] = new JObject { ["Lightwarden_Grade.fx"] = new JObject { ["Lightwarden_Grade"] = true } },
                ["values"] = vals, ["fxDefaults"] = 2,
            },
        };
    }
}
