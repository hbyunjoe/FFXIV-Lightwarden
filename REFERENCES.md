# References

[← Back to the README](README.md)

Lightwarden's code is its own, apart from the pieces listed under [licenses](CREDITS.md#licenses), but it's built on a lot of published work. All the amazing papers, talks, and books are listed below.

## Shadows

- Randima Fernando, *Percentage-Closer Soft Shadows*, SIGGRAPH 2005 sketch. Soft sun and lamp shadows that sharpen where things touch.

## Ambient occlusion and bounce light

- Olivier Therrien, Yannick Levesque and Guillaume Gilet, *Screen Space Indirect Lighting with Visibility Bitmask*, 2023. Lightwarden's AO.
- Jorge Jimenez, Xian-Chun Wu, Angelo Pesce and Adrian Jarabo, *Practical Real-Time Strategies for Accurate Indirect Occlusion* (GTAO), SIGGRAPH 2016 course *Physically Based Shading in Theory and Practice*.
- Danny Chan, *Material Advances in Call of Duty: WWII*, SIGGRAPH 2018 *Advances in Real-Time Rendering*. The AO's share of direct light (micro-shadowing).
- Sébastien Lagarde and Charles de Rousiers, *Moving Frostbite to Physically Based Rendering*, SIGGRAPH 2014 course. Specular occlusion.
- Christopher Oat and Pedro V. Sander, *Ambient Aperture Lighting*, I3D 2007. The solid angle two cones share.
- Zander Majercik, Jean-Philippe Guertin, Derek Nowrouzezahrai and Morgan McGuire, *Dynamic Diffuse Global Illumination with Ray-Traced Irradiance Fields*, JCGT 2019; and Zander Majercik, Adam Marrs, Josef Spjut and Morgan McGuire, *Scaling Probe-Based Real-Time Dynamic Global Illumination for Production*, JCGT 2021. The probes of the lamps' bounce.
- Benedikt Bitterli, Chris Wyman, Matt Pharr, Peter Shirley, Aaron Lefohn and Wojciech Jarosz, *Spatiotemporal Reservoir Resampling for Real-Time Ray Tracing with Dynamic Direct Lighting* (ReSTIR), SIGGRAPH 2020.
- Christoph Schied et al., *Spatiotemporal Variance-Guided Filtering* (SVGF), HPG 2017.
- Yaobin Ouyang, Shiqiu Liu, Markus Kettunen, Matt Pharr and Jacopo Pantaleoni, *ReSTIR GI: Path Resampling for Real-Time Path Tracing*, HPG 2021. Rays passed on between pixels and frames.
- Dmitry Zhdan, *ReBLUR: A Hierarchical Recurrent Denoiser*, Ray Tracing Gems II, 2021. Part of [NVIDIA's NRD](https://github.com/NVIDIA-RTX/NRD), which cleans up the rays' light and shadows.

## Reflections and highlights

- Kenta Eto and Yusuke Tokuyoshi, *Bounded VNDF Sampling for Smith-GGX Reflections*, SIGGRAPH Asia 2023.
- Eric Heitz, *Sampling the GGX Distribution of Visible Normals*, JCGT 2018.
- Yusuke Tokuyoshi and Anton Kaplanyan, *Improved Geometric Specular Antialiasing*, I3D 2019.
- Tomasz Stachowiak, *Stochastic Screen-Space Reflections*, SIGGRAPH 2015 *Advances in Real-Time Rendering*. Re-using rays between pixels on rough surfaces.
- Brian Karis, *Real Shading in Unreal Engine 4*, SIGGRAPH 2013 course. The lamps' highlights from a lamp's real size.

## Sky, clouds and fog

- Andrew Schneider, *The Real-Time Volumetric Cloudscapes of Horizon Zero Dawn*, SIGGRAPH 2015 *Advances in Real-Time Rendering*; and *Nubis, Evolved*, SIGGRAPH 2022 *Advances in Real-Time Rendering*.
- Sébastien Hillaire, *Physically Based Sky, Atmosphere and Cloud Rendering in Frostbite*, SIGGRAPH 2016 course; and *A Scalable and Production Ready Sky and Atmosphere Rendering Technique*, EGSR 2020.
- Eric Bruneton and Fabrice Neyret, *Precomputed Atmospheric Scattering*, EGSR 2008. The numbers for the earth's air, in the sky's colours.
- Magnus Wrenninge, Chris Kulla and Viktor Lundqvist, *Oz: The Great and Volumetric*, SIGGRAPH 2013 talk. The clouds' scattering octaves.
- Fabian Bauer, *Creating the Atmospheric World of Red Dead Redemption 2*, SIGGRAPH 2019 *Advances in Real-Time Rendering*.
- AshenOneArt, [HanPi Volume Cloud](https://github.com/AshenOneArt/HPVolumeCloud), 2026. The light inside the clouds (MIT, with attribution).
- Fritz Kasten and Andrew T. Young, *Revised Optical Air Mass Tables and Approximation Formula*, Applied Optics, 1989. How much air the sun shines through, near the horizon.
- Jos Stam, *Stable Fluids*, SIGGRAPH 1999. The mist that moves round you.

## Water

- Jerry Tessendorf, *Simulating Ocean Water*, SIGGRAPH course notes, 2001.
- Joel Wretborn, Sean Flynn and Alexey Stomakhin, *Guided Bubbles and Wet Foam for Realistic Whitewater Simulation*, SIGGRAPH 2022. What wet foam looks like, and how it opens and closes.
- K. Hasselmann et al., *Measurements of Wind-Wave Growth and Swell Decay during the Joint North Sea Wave Project (JONSWAP)*, 1973. The sea's wave spectrum.

## Surfaces

- Morten S. Mikkelsen, *Practical Real-Time Hex-Tiling*, JCGT 2022, after Eric Heitz and Fabrice Neyret, *High-Performance By-Example Noise using a Histogram-Preserving Blending Operator*, HPG 2018.
- David Hoskins, *Hash without Sine*, 2014 (MIT). The hex tiling's random offsets.

## Characters

- Brent Burley, *Extending the Disney BRDF to a BSDF with Integrated Subsurface Scattering*, SIGGRAPH 2015 course. Normalized diffusion for skin.
- Brian Karis, *Physically Based Hair Shading in Unreal*, SIGGRAPH 2016 course. Soft light in hair and the deeper colour of light through it.
- The dual-lobe skin highlight, as used in Unreal Engine.

## Lens and camera

- Matthias Hullin, Elmar Eisemann, Hans-Peter Seidel and Sungkil Lee, *Physically-Based Real-Time Lens Flare Rendering*, SIGGRAPH 2011; and Sungkil Lee and Elmar Eisemann, *Practical Real-Time Lens-Flare Rendering*, EGSR 2013. The physical flare.
- The physical flare's lenses: a vintage double-Gauss, A. W. Tronnier, US patent 2,673,491 (Voigtländer, 1954); a fast fifty of the 1980s, K. Wakamiya, US patent 4,448,497 (Nippon Kogaku, 1984); with Warren J. Smith, *Modern Lens Design* (1992), and Craig Kolb, Don Mitchell and Pat Hanrahan, *A Realistic Camera Model for Computer Graphics*, SIGGRAPH 1995.
- Dennis Gustafsson's single-pass bokeh, and Jorge Jimenez, *Next Generation Post Processing in Call of Duty: Advanced Warfare*, SIGGRAPH 2014 *Advances in Real-Time Rendering*: the depth of field's gather. Jimenez's talk also gave the bloom's downsampling pattern, the motion blur's sampling and interleaved gradient noise.
- Jean-Philippe Guertin, Morgan McGuire and Derek Nowrouzezahrai, *A Fast and Stable Feature-Aware Motion Blur Filter*, HPG 2014; and Morgan McGuire et al., *A Reconstruction Filter for Plausible Motion Blur*, I3D 2012.
- AMD FidelityFX Contrast Adaptive Sharpening, 2019. The idea behind the contrast-adaptive sharpening.

## Tonemapping and colour

- AgX, by Troy Sobotka; Blender 4's version, through Benjamin Wrensch's minimal AgX implementation (Missing Deadlines, 2024; MIT).
- Polyphony Digital, the Gran Turismo 7 tonemapper, *Driving Toward Reality*, SIGGRAPH 2025 (MIT reference code).
- Hajime Uchimura, *HDR Theory and Practice*, CEDEC 2017. The Gran Turismo curve.
- Stephen Hill's fit of ACES, as published in BakingLab (MJP and David Neubelt, 2016; MIT).
- Björn Ottosson, *A Perceptual Color Space for Image Processing* (Oklab), 2020.
- The film LUTs' log inputs: ARRI LogC3, Sony S-Log3 and ACEScct, from their makers' published specifications.
- Chris Wyman, Peter-Pike Sloan and Peter Shirley, *Simple Analytic Approximations to the CIE XYZ Color Matching Functions*, JCGT 2013. Spectra to colour.
- Michael P. Krystek, *An Algorithm to Calculate Correlated Colour Temperature*, Color Research and Application, 1985. White balance in kelvin.

## Sampling and noise

- FAST noise textures, by EA SEED (Electronic Arts; BSD 3-Clause). The blue noise of *Better noise*.
- Martin Roberts, *The Unreasonable Effectiveness of Quasirandom Sequences*, 2018. The R2 sequence.
- Helmut Vogel, *A Better Way to Construct the Sunflower Head*, Mathematical Biosciences, 1979. The spiral of sample points.

## The game, and the tools Lightwarden runs in

- [ReShade](https://reshade.me) (crosire) and its add-on API (BSD 3-Clause headers).
- [XIVLauncher and Dalamud](https://goatcorp.github.io/) (goatcorp).
- [FFXIVClientStructs](https://github.com/aers/FFXIVClientStructs) (aers and contributors), for the game's structures.
- FFXIV-NativeDoF (SirenBrink, MIT), whose memory layout Lightwarden uses to read the game's depth of field.
- [Brio](https://github.com/Etheirys/Brio), whose signature for the game's environment update Lightwarden's lighting hook started from.
- [Penumbra](https://github.com/xivdev/Penumbra), through which Lightwarden can read mods' file names.
