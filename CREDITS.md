# Credits

[← Back to the README](README.md)

## Acknowledgements

- **Boris Vorontsov**, creator of ENBSeries, which I've used across GTA, Skyrim, Fallout and more, for showing the world what's possible.
- **l00ping**, for Natural and Atmospheric Tamriel (NAT and NAT.ENB).
- **NovaKDalton and JawZ**, for Relighting Skyrim.
- **[SirenBrink](https://github.com/SirenBrink)** (a.k.a. Nickle), whose DLSS and OptiScaler work for FFXIV inspired me and got me to finish this project, and whose FFXIV-NativeDoF showed how to read the game's depth of field.
- **The creators of Octane Render and Blender**, for starting me on this journey by making fast, GPU-accelerated rendering available to everyone.
- **Marty McFly**, for constantly pushing the boundaries of screen-space ReShade techniques.
- **Alexander Sannikov**, for his enthusiasm and knowledge.
- **Thomas Harle** (tharlevfx), for his YouTube videos.
- **[Daniel Ilett](https://www.youtube.com/@danielilett)**, for his YouTube videos.
- **Elliott McSherry** (EMC3D), for his YouTube videos.
- **[David O'Reilly](https://www.davidoreillygameart.com/)** (Game World Art), for his YouTube videos.
- **John Hable** for his blog, Filmic Worlds

Lightwarden is built on these, and wouldn't exist without them:

- **[ReShade](https://reshade.me)** (crosire), and its add-on API
- **[XIVLauncher and Dalamud](https://goatcorp.github.io/)** (goatcorp)
- **[FFXIVClientStructs](https://github.com/aers/FFXIVClientStructs)** (aers and contributors), for the game's structures
- **[Brio](https://github.com/Etheirys/Brio)**, whose signature for the game's environment update Lightwarden's lighting hook started from
- **[NVIDIA Real-Time Denoisers](https://github.com/NVIDIA-RTX/NRD)** (NRD), which clean up the rays' light
- **[ffxiv-framegen](https://github.com/YukinoShary/ffxiv-framegen)** (YukinoShary, MIT), from whose source I learnt how frames can be shown between the game's own
- The authors on **[Shadertoy](https://www.shadertoy.com)** whose skies the weathers' skies look up to, **al-ro** first of all (more below)
- **[BetterShadows](https://github.com/Drahsid/bettershadows)** (Drahsid), whose shadow-map size hooks and dynamic cascade rule Lightwarden's shadow-map sizing follows (written fresh from reading its source)
- **[CrowdFix](https://github.com/SheepGoMeh/CrowdFix)** (SheepGoMeh, MIT), through whose source I found where the game prepares what it draws (nothing of it is copied)

Thanks to those who reported issues and helped me:

- **Golgoth** who helped me identify an issue where a the plugin would crash due to how it handles ReShade preset loading and a critical scaling setting wasn't enabled when using DLSS upscaling by default (1.205.1)
- **berryblueblu** who helped me identify that the game will not save the shader cache if installed in C:\Program Files (1.205.4)
- **Ramj** who helped me identify that WaterCS will not compile on AMD RX 9000 series (1.205.4)
- **KuroGG** who helped test the RX 9000
- **lin2134** who helped test the RX 9000 and identified a couple of fixes to be made with various shaders, notably water.
- **Jayzon** who helped identify that the Reshade initial settings were not loading on first start (1.205.5) and identifying an issue where if the gamma wasn't at 50, post effects would break.
- **Faye Fantasy Fourteen** who found that in certain cases, coming out of a /sit pose would break the y position and lalafell-ify characters.
- **FiraliaDev** and **VENI** for identifying an issue with GI in hair and certain transparent articles of clothing.
- **crump** for identifying an issue where some piece of gear with an extremely low emissive value would shift colours.
- **Zael Stormborn** for identifying an issue wherein spell effects composited incorrectly.
- **Nerevarine** for identifying an edge-case where if an AMD card was spoofed, LW was unable to apply proper fixes.
- **Hoshi** and **Yinglianchun** for their independent suggestions of having a mode toggle for LW.

## Licenses

Lightwarden includes or is based on the following third-party work. Their licence notices are in the [licenses](licenses) folder and ship with every release:

- **ReShade's add-on headers** (Patrick Mours): BSD 3-Clause. [Notice](licenses/THIRD-PARTY-LICENSE-ReShade.md)
- **NVIDIA Real-Time Denoisers 4.18.1** (NVIDIA Corporation), built into the add-on, under the NVIDIA RTX SDKs licence. [Notice](licenses/THIRD-PARTY-LICENSE-NVIDIA-NRD.txt). It holds NVIDIA's MathLib ([notice](licenses/THIRD-PARTY-LICENSE-NVIDIA-MathLib.txt)) and ShaderMake ([notice](licenses/THIRD-PARTY-LICENSE-NVIDIA-ShaderMake.txt)), both MIT.
- **NVIDIA NVAPI's open headers** (NVIDIA Corporation): MIT. [Notice](licenses/THIRD-PARTY-LICENSE-NVIDIA-NVAPI.txt)
- **Volumetric nebula rendered in tiles** ([Shadertoy DtdSz7](https://www.shadertoy.com/view/DtdSz7), al-ro, 2023), which the nebula of the Astromagnetic Storms is built on: MIT. [Notice](licenses/THIRD-PARTY-LICENSE-VolumetricNebula.txt)
- **NVIDIA's DLSS Ray Reconstruction and Frame Generation** and **AMD's FSR Frame Generation** don't come with Lightwarden. A button in the plugin gets them from NVIDIA's and AMD's own pages on GitHub, under their licences, which it shows first.
- **Intel Open Image Denoise 2.5.1** (Intel Corporation), which denoises path-traced pictures, doesn't come with Lightwarden either. A button gets it from Intel's own page on GitHub, under the Apache License 2.0, which it shows first.
- **AMD FidelityFX Super Resolution** (Advanced Micro Devices): the two DLLs in the Lightwarden-FSR folder of the zip for installing by hand, shipped unchanged, under AMD's own licence. [Notice](licenses/THIRD-PARTY-LICENSE-AMD-FSR.md)
- **The Gran Turismo 7 tonemapper**, after Polyphony Digital's reference code (2025): MIT. [Notice](licenses/THIRD-PARTY-LICENSE-GT7.txt)
- **The minimal AgX implementation** (Benjamin Wrensch, Missing Deadlines, 2024), whose matrices and curve fit Lightwarden's AgX uses: MIT. [Notice](licenses/THIRD-PARTY-LICENSE-AgX.txt)
- **Stephen Hill's ACES fit**, as published in BakingLab (MJP and David Neubelt, 2016): MIT. [Notice](licenses/THIRD-PARTY-LICENSE-ACES.txt)
- **[HanPi Volume Cloud](https://github.com/AshenOneArt/HPVolumeCloud)** (AshenOneArt, 2026), for the clouds' "Light inside the clouds": MIT, with attribution. [Notice](licenses/THIRD-PARTY-LICENSE-HPVolumeCloud.txt)
- **MinGW-w64 runtime** (winpthreads and the C runtime), built into the add-on: MIT, BSD 3-Clause and ZPL 2.1. [Notice](licenses/THIRD-PARTY-LICENSE-MinGW-w64.md)
- **Hash without Sine** (David Hoskins, 2014), used by the hex tiling: MIT. [Notice](licenses/THIRD-PARTY-LICENSE-HashWithoutSine.txt)
- **FAST noise textures** (EA SEED, Electronic Arts): BSD 3-Clause. [Notice](licenses/THIRD-PARTY-LICENSE-FastNoise.txt)
- **[FFXIV-NativeDoF](https://github.com/SirenBrink/FFXIV-NativeDoF)** (SirenBrink), whose memory layout Lightwarden uses to read the game's depth of field: MIT. [Notice](licenses/THIRD-PARTY-LICENSE-NativeDoF.txt)

Lightwarden itself: the Dalamud plugin is free software under the GNU AGPL v3 (its source is in the [plugin](plugin) folder); the ReShade add-on and effects are all rights reserved, with permission to use them and share what you make with them. See [LICENSE.md](LICENSE.md).
