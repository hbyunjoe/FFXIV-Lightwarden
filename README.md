<p align="center"><img src="images/banner.gif" alt="FFXIV Lightwarden" width="100%"></p>

# Lightwarden

Lightwarden is a graphics overhaul for Final Fantasy XIV. Unlike traditional ReShade shaders and presets, it doesn't just work on the final image. It replaces and extends parts of the game's own rendering pipeline to give it a more modern look, in the spirit of what ENB did for Skyrim, without replacing any of the game's textures or models. The goal isn't to make FFXIV look like a different game, but to make the world that's already there feel more immersive.

It really only started off because I disliked how bright nights are in FFXIV and didn't like how the shadows don't line up with the sun (when have you ever seen a long shadow in this game?). But eventually the project evolved into a full study of tech art and how far I could push the game's engine. Also has minor immersion bits and bobs like foot IK.

Fair warning: it requires capable hardware, so check [Performance](#performance) before diving in.

**Status: 90% (pre-release, not yet publicly downloadable); feature complete, fixing visual bugs, trying to see if there's any performance to be had, and deciding how to handle public release.**

<p align="center"><a href="#key-features">Key features</a> · <a href="FEATURES.md">Every feature</a> · <a href="#more-comparisons">Comparisons</a> · <a href="#how-it-works">How it works</a> · <a href="#known-limitations">Known limitations</a> · <a href="#quick-start">Quick start</a> · <a href="INSTALL.md">Full installation guide</a></p>

<!-- Sliders: GitHub strips iframes, so imgsli can't be embedded here. To make a comparison open its full-resolution
     imgsli slider when clicked, wrap its image in a link: <a href="https://imgsli.com/XXXXX"><img src="..." ...></a> -->
<img src="images/comparison-costa-del-sol.gif" alt="Vanilla and Lightwarden compared: a character by the sea at Costa del Sol" width="100%">

<p align="center"><sub>Vanilla and Lightwarden. Lightwarden only: no external post-processing or DLSS 5 neural rendering.</sub></p>

## Key features

- **Light that follows the world:** shadows cast from where the sun really is, long at dawn and dusk, sharp where things touch and soft further away. Light bounces off what's around it, and overcast skies trade hard shadows for soft shade under trees and roofs.
- **Nights that are actually dark:** moonlight, and lamps, lanterns and windows that light the rooms and streets around them, with shadows of their own.
- **Air you can see:** fog with light shafts through it, mist that rolls in and moves around you and your spells, volumetric clouds, and dust in the light.
- **Weather you can feel:** its own rain and snow, wet streets and puddles that ripple and splash under your feet, snow that settles, and wind through the grass and trees.
- **Water that moves:** a sea whose waves follow the weather and the wind, true reflections, wakes, ripples, foam, and caustics above and below the surface.
- **Characters in the light:** skin that glows where light shines through it, softer hair, eyes that catch the light, older gear's metal shining like Dawntrail's, and feet that land on stairs and slopes.
- **A real camera:** a cinematic autofocus for cutscenes that finds the speaker's eye, depth of field and lens flare that behave like a real lens, and film-like tonemappers. In GPose, click to focus, or take a stacked depth-of-field still.
- **Your UI stays sharp:** everything is drawn before the game's interface, so the HUD, chat and nameplates are untouched, with no UI-masking add-on (such as REST or KeepUI) needed. The picture without the UI can also go straight to OBS.

Every page of the plugin and what its options do: **[FEATURES.md](FEATURES.md)**.

## More comparisons

<details>
<summary><b>Show more comparisons</b> (about 50 MB of GIFs)</summary>

<img src="images/comparison-gridania-house.gif" alt="Vanilla and Lightwarden compared: a house in the Black Shroud" width="100%" loading="lazy">

<img src="images/comparison-kugane-sunset.gif" alt="Vanilla and Lightwarden compared: a group of characters on a dock at sunset" width="100%" loading="lazy">

<img src="images/comparison-night-street.gif" alt="Vanilla and Lightwarden compared: a city street at night lit by lanterns" width="100%" loading="lazy">

<img src="images/comparison-plaza-snow.gif" alt="Vanilla and Lightwarden compared: a character in a stone plaza in light snow" width="100%" loading="lazy">

<img src="images/comparison-close-up.gif" alt="Vanilla and Lightwarden compared: a character close-up" width="100%" loading="lazy">

<img src="images/comparison-interior-close-up.gif" alt="Vanilla and Lightwarden compared: a character close-up indoors by a window" width="100%" loading="lazy">

</details>

## How it works

<img src="images/how-it-works-buffers.jpg" alt="One frame from a Lightwarden capture in the Rak'tika Greatwood, cut into slanted strips: ambient occlusion, depth, albedo, normals and the final image" width="100%">

Lightwarden has three parts. Each does a different job, and they talk to each other while the game runs.

It's split this way because each tool sees a different side of the game. ReShade's add-on API reaches into every step of the game's drawing, but has no idea what's happening in the game. Dalamud knows the game itself: where the sun is, the weather, the cutscene's camera, who's speaking. So the add-on does the drawing, inside the frame where the light is; the effects finish the picture like a camera; and the plugin reads the game every frame and passes it on, with your settings.

<img src="images/how-it-works.svg" alt="One frame, start to finish: the game draws the world; the ReShade add-on replaces the lighting and adds atmosphere and water; the ReShade effects add the camera effects and the tonemap; the game draws its UI on top; the Dalamud plugin feeds the add-on and the effects." width="100%">

### 1. The ReShade add-on: the engine

The add-on sits inside the game's drawing and watches every step of a frame as the game builds it. It recognises the game's own rendering passes, and then either swaps in Lightwarden's version or adds new passes of its own. The shadows, ambient occlusion, bounce light, fog, clouds, water, skin and falling rain and snow are all drawn here, in the middle of the frame, with the same information the game itself has: depth, surface direction, materials and the scene's real light values. That's a step further than a ReShade preset, which usually only works on the finished image.

### 2. The ReShade effects: the camera and film

These finish the picture the way a camera would: exposure and tonemapping, bloom, lens flare, depth of field, motion blur, colour grading, halation and grain. Lightwarden's tonemapper replaces the game's own. Bloom, halation and diffusion run before it, on the scene's true brightness rather than on an already-flattened image, and the lens flare is worked out from that light too, so bright things bloom and flare the way they would through a real lens. Depth of field and motion blur come right after the tonemap, and take the brightest highlights back toward their real brightness before they blur them.

### 3. The Dalamud plugin: the control panel and the eyes on the game

The plugin holds every setting for the other two parts, and the presets. It also reads what the game is doing (the camera, the weather, the time of day, the zone, where lights and characters are) and passes that along, so the lighting and atmosphere follow the game rather than guess from the picture. A few features live entirely in the plugin because they aren't rendering at all: foot inverse kinematics, the autofocus, and scanning a zone's lamps and scenery so their light and shadows can be worked out ahead of time.

## Performance

As I've mentioned above, Lightwarden is a heavy graphics mod. It adds a lot of rendering work on top of the game, and it was built and tuned on an RTX 4090 at 3440×1440 with a goal of 30 fps (FFXIV is my GTA VI). Expect a real cost to your frame rate, more so in busy cities (yes, Limsa AFKers render at a beautiful 25 fps) and other heavy scenes.

Almost every feature is its own option, so you can choose what you pay for, DLSS upscaling can win back more, and the plugin's performance readings show where the time goes. Presets make that easier: a preset is one small file holding a complete setup, and Lightwarden ships with a default preset and a lighter one. Presets can be shared, so people with similar hardware can trade settings that suit it, and switching between them takes one click. For crowds, a character budget can keep the full treatment to the characters nearest you.

Also, there's everyone's favorite modern AAA feature, **shader compilation**. It happens at game startup: heaviest on the first launch, then kept in a cache next to the game, so later starts are quicker (though still slower than vanilla). Separately, Lightwarden bakes each zone's lamps and scenery for a moment right after you load into it, so expect a stutter or a longer black screen then too (usually once per zone load).

## Requirements

- Windows 10 or 11, and Final Fantasy XIV launched with XIVLauncher and Dalamud
- ReShade with full add-on support and its Standard effects package (tested with ReShade 6.8)
- A graphics card with Direct3D feature level 11.1. Developed and tested on an RTX 4090 (see [known limitations](#known-limitations))
- Optional, NVIDIA only: DLSS. Lightwarden's look is tuned at full resolution (DLAA)

## Conflicts

- REST and KeepUI may conflict with what Lightwarden already does. Disable/delete them before installing.
- BetterShadows conflicts with Lightwarden, so disable/delete it before installing.
- GShade isn't supported: it was discontinued in 2023. Leave it in the Seventh Umbral Era: remove it completely and use ReShade with full add-on support.
- Mods that replace the game's shader files (some skin, hair and body mods) can stop Lightwarden's features from working on what those shaders draw. Texture and model mods, such as most of what you'd install through Penumbra, are fine.
- Other HDR, tonemap or upscaler mods that take over the same parts of the frame (such as RenoDX or XIVRender) conflict. Use one or the other.
- ReShade effects that do their own lighting from depth (GI, AO, bloom, DoF) will double up with Lightwarden's. Turn them off.

## Known limitations

Lightwarden works inside a game that wasn't built for any of this, with real-time techniques that each have their limits. The main ones:

### Compatibility & support

- **Hardware:** developed and tested only on an NVIDIA RTX 4090. All other cards, NVIDIA or otherwise, are untested. If your GPU starts sounding like a jet engine in Gridania, the Lighter preset is your friend.
- **Upscaling:** Lightwarden's look is tuned at full resolution (DLAA). DLSS upscaling works, but it's less tested, and depth of field edges show the lower resolution most.
- **HDR output:** for now only through my own OptiScaler build, which isn't published. HDR output and the DLSS controls (DLAA, the model) are being built into Lightwarden's add-on itself, so the public release won't need OptiScaler; frame generation isn't part of the public release. In HDR, Dalamud's windows sit at the screen's peak brightness, brighter than the game's UI.
- **GPose tools** such as Brio and Ktisis haven't been tested with Lightwarden's GPose features.
- **Game patches** can break parts of Lightwarden until it's updated. At every start, Lightwarden checks the parts of the game each feature relies on and switches off only the features whose parts moved.

### Visual & engine quirks

- **Floating lights and strange lighting:** FFXIV has a lot of hidden lights floating in mid-air throughout the worldspace (Eorzea's true unseen primal), and with Lightwarden these become very noticeable, especially in fog. Until someone creates a mod like Relighting Skyrim, the best I can do is a runtime modification that turns these lights off. Also, some spaces like inns may be too dim for some people's tastes; the lights I've turned off can be turned back on in the plugin's Light & Shadow tab (Lighting, under *What lights this place*).
- **Certain weather effects:** FFXIV sometimes has weather effects that draw around the player character, usually in a sphere. I hated these, so I disabled them. An unintended side effect may be that some places are missing effects.
- **Depth of field:** blurred backgrounds can show a faint halo or soft fringe around sharp subjects, most visibly round hair and at the edges of characters. This is the limit of any real-time depth of field that works from the picture; only ray-traced or path-traced depth of field avoids it. For GPose stills, the stacked depth of field gives true lens blur without it.
- **Bounce light is mostly screen-space:** light bounces off what's on screen. Bright surfaces just out of view or behind you don't light the scene, so bounce light can change a little as you turn the camera. Lamps use their own baked bounce, which doesn't have this problem.
- **Reflections:** screen-space reflections can only show what's on screen. Large water uses a true mirror reflection, but things the game doesn't draw (off-screen, or hidden behind other things) can still be missing and flicker; Lightwarden does its best to fill those gaps from remembered scenery, screen-space reflections and the sky.
- **Spell effects** are flat glowing images to the game, not lights. They light their surroundings and the fog, but they don't cast proper shadows or shafts through the fog.
- **Materials:** the game doesn't say what a surface is made of, so looks tied to a material (velvet, lacquer, brushed metal and so on) are limited.
- **Rooms inside bigger zones:** inn rooms and other indoor zones switch off the outdoor fog and mist, but a room that's part of a larger outdoor zone may still show some.

## Quick start

1. Check the [requirements](#requirements) and [conflicts](#conflicts) above first.
2. Install [XIVLauncher](https://goatcorp.github.io/) (with Dalamud) and ReShade with full add-on support and its Standard effects, for `ffxiv_dx11.exe`.
3. With the game closed, copy what's inside the release's `game folder` into your game folder: `Lightwarden.addon64` next to `ffxiv_dx11.exe`, the effects into `reshade-shaders\Shaders` and the LUT texture into `reshade-shaders\Textures`.
4. In the game's graphics settings: Shadow Softening on **Weak** or **Strong** (not Strongest), Ambient Occlusion on **GTAO**, Depth of Field **on** and Real-Time Reflections **on**.
5. In Dalamud, add the Lightwarden repository and install the plugin.
6. Restart the game, open Lightwarden with `/lightwarden` (or `/lw`) and pick a preset.

For the full step-by-step guide, including updating and uninstalling, see **[INSTALL.md](INSTALL.md)**.

## References

Lightwarden's code is its own, apart from the pieces listed under [licenses](#licenses), and it stands on published work. The main ones are below; the full list is in **[REFERENCES.md](REFERENCES.md)**.

- **Tonemapping and colour:** AgX (Troy Sobotka; Blender 4's version, through Benjamin Wrensch's minimal implementation, 2024); the Gran Turismo 7 tonemapper (Polyphony Digital, 2025); HDR Theory and Practice, the Gran Turismo curve (Uchimura, 2017); Stephen Hill's fit of ACES (2016); Oklab (Ottosson, 2020)
- **Soft shadows:** Percentage-Closer Soft Shadows (Fernando, 2005)
- **Ambient occlusion:** Screen Space Indirect Lighting with Visibility Bitmask (Therrien et al., 2023); Practical Real-Time Strategies for Accurate Indirect Occlusion, or GTAO (Jimenez et al., 2016); Material Advances in Call of Duty: WWII, for occlusion of direct light (Chan, 2018); Moving Frostbite to Physically Based Rendering, for specular occlusion (Lagarde and de Rousiers, 2014)
- **Bounce light:** Dynamic Diffuse Global Illumination (Majercik et al., 2019); Scaling Probe-Based Real-Time Dynamic Global Illumination for Production (Majercik et al., 2021); ReSTIR (Bitterli et al., 2020); SVGF (Schied et al., 2017)
- **Reflections:** Bounded VNDF Sampling for Smith-GGX Reflections (Eto and Tokuyoshi, 2023); Improved Geometric Specular Antialiasing (Tokuyoshi and Kaplanyan, 2019)
- **Lamps:** Real Shading in Unreal Engine 4, for area-light highlights (Karis, 2013)
- **Clouds:** The Real-Time Volumetric Cloudscapes of Horizon Zero Dawn (Schneider, 2015); Nubis, Evolved (Schneider, 2022); Physically Based Sky, Atmosphere and Cloud Rendering in Frostbite (Hillaire, 2016); Oz: The Great and Volumetric, for the scattering octaves (Wrenninge et al., 2013); Creating the Atmospheric World of Red Dead Redemption 2 (Bauer, 2019); [HanPi Volume Cloud](https://github.com/AshenOneArt/HPVolumeCloud) (AshenOneArt, 2026), for the light inside the clouds
- **Moving mist:** Stable Fluids (Stam, 1999)
- **Water:** Simulating Ocean Water (Tessendorf, 2001), with the JONSWAP wave spectrum (Hasselmann et al., 1973)
- **Surfaces:** Practical Real-Time Hex-Tiling (Mikkelsen, 2022), after High-Performance By-Example Noise using a Histogram-Preserving Blending Operator (Heitz and Neyret, 2018)
- **Skin:** Burley's normalized diffusion for subsurface scattering (Burley, 2015); the dual-lobe skin highlight as used in Unreal Engine
- **Lens flare:** Physically-Based Real-Time Lens Flare Rendering (Hullin et al., 2011); Practical Real-Time Lens-Flare Rendering (Lee and Eisemann, 2013)
- **Motion blur:** A Fast and Stable Feature-Aware Motion Blur Filter (Guertin et al., 2014); Next Generation Post Processing in Call of Duty: Advanced Warfare (Jimenez, 2014)
- **Sharpening:** AMD FidelityFX Contrast Adaptive Sharpening (2019), for the idea behind the contrast-adaptive style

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

Lightwarden is built on these, and wouldn't exist without them:

- **[ReShade](https://reshade.me)** (crosire), and its add-on API
- **[XIVLauncher and Dalamud](https://goatcorp.github.io/)** (goatcorp)
- **[FFXIVClientStructs](https://github.com/aers/FFXIVClientStructs)** (aers and contributors), for the game's structures
- **[Penumbra](https://github.com/xivdev/Penumbra)**, through which Lightwarden can read mods' file names
- **[Brio](https://github.com/Etheirys/Brio)**, whose signature for the game's environment update Lightwarden's lighting hook started from
- **[Spout](https://spout.zeal.co/)** (Lynn Jarvis), whose protocol Lightwarden's OBS sender follows

## Licenses

Lightwarden includes or is based on the following third-party work. Their licence notices are in the [licenses](licenses) folder and ship with every release:

- **ReShade's add-on headers** (Patrick Mours): BSD 3-Clause. [Notice](licenses/THIRD-PARTY-LICENSE-ReShade.md)
- **The Gran Turismo 7 tonemapper**, after Polyphony Digital's reference code (2025): MIT. [Notice](licenses/THIRD-PARTY-LICENSE-GT7.txt)
- **The minimal AgX implementation** (Benjamin Wrensch, Missing Deadlines, 2024), whose matrices and curve fit Lightwarden's AgX uses: MIT. [Notice](licenses/THIRD-PARTY-LICENSE-AgX.txt)
- **Stephen Hill's ACES fit**, as published in BakingLab (MJP and David Neubelt, 2016): MIT. [Notice](licenses/THIRD-PARTY-LICENSE-ACES.txt)
- **[HanPi Volume Cloud](https://github.com/AshenOneArt/HPVolumeCloud)** (AshenOneArt, 2026), for the clouds' "Light inside the clouds": MIT, with attribution. [Notice](licenses/THIRD-PARTY-LICENSE-HPVolumeCloud.txt)
- **Hash without Sine** (David Hoskins, 2014), used by the hex tiling: MIT. [Notice](licenses/THIRD-PARTY-LICENSE-HashWithoutSine.txt)
- **FAST noise textures** (EA SEED, Electronic Arts): BSD 3-Clause. [Notice](licenses/THIRD-PARTY-LICENSE-FastNoise.txt)
- **FFXIV-NativeDoF** (SirenBrink), whose memory layout Lightwarden uses to read the game's depth of field: MIT. [Notice](licenses/THIRD-PARTY-LICENSE-NativeDoF.txt)

Lightwarden itself: no licence has been chosen yet, so all rights are reserved for now.

## AI disclosure

Lightwarden's code was written with the help of AI (Anthropic's Claude). The look, the design decisions, the testing and every judgement about what stays and what goes are mine. No AI image generation is used anywhere: the screenshots and GIFs are captures from the game, and the frame diagram was laid out with Claude from them.

## Disclaimer

Lightwarden is a hobby project, originally made for personal use, so it's shared as is. There'll be limited if any support, and bug reports and requests may not get an answer.

Lightwarden is an unofficial, fan-made project. It is not affiliated with or endorsed by Square Enix. Third-party tools are against the game's terms of service; use it at your own risk. It changes only how the game looks on your own screen.
