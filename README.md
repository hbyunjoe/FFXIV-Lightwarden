<p align="center"><img src="images/banner.gif" alt="FFXIV Lightwarden" width="100%"></p>

<p align="center"><a href="https://discord.gg/BFNKgfMNM"><b>↡ Join the Discord ↡</b></a></p>

<p align="center"><a href="https://discord.gg/BFNKgfMNM"><img src="images/discord-white-icon.webp" alt="FFXIV Lightwarden Discord" width="150"></a></p>

<p align="center"><strong>Status: 2.3.0 released with a library of new clouds, footprints in snow and sand, calmer path tracing, and a much shorter window. Largely feature complete. </strong> Tested for FFXIV 7.58hf1. ReShade 6.9.1 works fine but I'll still build with 6.8.0 in mind for now since 6.9.1 is so new. Any bugs and crashes and please provide as much information as possible such as your Reshade log, screenshots, etc.</p>

## Quick start

Video guide here: [Installing Lightwarden from scratch](https://www.youtube.com/watch?v=xdgKnypPvN8) (recorded before 2.0.0: skip the parts where files are copied and preprocessor definitions are typed in). The full written guide is [INSTALL.md](INSTALL.md).

0. Lightwarden is 3 parts: the Dalamud plugin, the ReShade addon, and the ReShade shaders. As of 2.0.0 you only install the plugin: it gets the other two itself with one click, and keeps them up to date from then on. **Coming from 1.208 or older? Update the plugin, open `/lw`, press "Update now", and restart the game once.**
1. I cannot possibly account for everyone's unique setups, but remove/rename REST (Reshade Effect Shader Toggler) and rename/backup your existing Reshade.ini and Reshade preset before starting.
2. Install [XIVLauncher](https://goatcorp.github.io/) (with Dalamud) and ReShade **6.7.0 or newer (I use 6.8.0), with full add-on support**. You don't need any of its effect packages, and don't enable any effects yet.
3. In the game's graphics settings:

   - Real-Time Reflections **on**
   - Shadow Softening on **Weak** or **Strong** (not Strongest)
   - Ambient Occlusion on **GTAO**
   - and Depth of Field **on**
   
4. In Dalamud, go to the Experimental Tab, add the Lightwarden repository (copy URL from the code below), and set Dalamud's ReShade handling to **ReShade Addon (reshade_overlay)** so its windows don't get affected by DoF.
```
https://raw.githubusercontent.com/hbyunjoe/FFXIV-Lightwarden/main/repo.json
```
5. Search for Lightwarden and install. In-game, open Lightwarden with `/lw` (or `/lightwarden`) and press **Install now**. When it says so, restart the game.
6. Open `/lw` again. If it says that ReShade reads the depth the wrong way round, press **Set it right**. In ReShade's Add-ons tab, Generic Depth must stay on.
7. The shipped look (overall settings, Reshade settings) loads by itself the first time. If the Reshade effects didn't enable themselves, enable and drag into this order:
   
   - Lightwarden Light
   - Lightwarden Convolution Bloom (pre-tonemap)
   - Lightwarden Diffusion (pre-tonemap)
   - Lightwarden Halation (pre-tonemap)
   - Lightwarden Tonemap
   - Lightwarden DoF
   - Lightwarden Motion Blur
   - Lightwarden Lens Flare
   - Lightwarden Lens
   - Lightwarden Grade
   - Lightwarden Finish
   
8. Optional: for Ray Reconstruction, Ray Regeneration, frame generation, FSR 4 or Denoise, press **Get them all** at the top of the window. It shows NVIDIA's, AMD's and Intel's terms one after the other, then fetches what your card can use from their own pages ([which and where](INSTALL.md#get-nvidias-amds-and-intels-files-optional)). Restart the game once after getting NVIDIA's, then tick the features you want.
9. You should be set!
   
For the full step-by-step guide, including updating and uninstalling, see **[INSTALL.md](INSTALL.md)**.

# Lightwarden

Lightwarden is a graphics overhaul for Final Fantasy XIV featuring path tracing, traditional raster updates, and a few immersion pieces like movement and foot IK. Unlike traditional ReShade shaders and presets, it doesn't just work on the final image. It replaces and extends parts of the game's own rendering pipeline to give it a more modern look, in the spirit of what ENB did for Skyrim, without replacing any of the game's textures or models. The goal isn't to make FFXIV look like a different game, but to make the world that's already there feel more immersive.

Fair warning: While I've made significant improvements to performance, it still requires capable hardware, so check [Performance](#performance) before diving in.

<p align="center"><a href="https://www.youtube.com/watch?v=k-BZbfJ0gRQ">Showcase video</a> · <a href="#key-features">Key features</a> · <a href="FEATURES.md">Every feature</a> · <a href="#more-comparisons">Comparisons</a> · <a href="HOW-IT-WORKS.md">How it works</a> · <a href="LIMITATIONS.md">Known limitations</a> · <a href="#quick-start">Quick start</a> · <a href="INSTALL.md">Full installation guide</a></p>

<!-- Sliders: GitHub strips iframes, so imgsli can't be embedded here. To make a comparison open its full-resolution
     imgsli slider when clicked, wrap its image in a link: <a href="https://imgsli.com/XXXXX"><img src="..." ...></a> -->
<img src="images/comparison-costa-del-sol.gif" alt="Vanilla and Lightwarden compared: a character by the sea at Costa del Sol" width="100%">

<p align="center"><sub>Vanilla and Lightwarden. Lightwarden only: no external post-processing or DLSS 5 neural rendering.</sub></p>

## Key features

<p align="center">
  <a href="https://www.youtube.com/watch?v=k-BZbfJ0gRQ">
    <img src="https://img.youtube.com/vi/k-BZbfJ0gRQ/maxresdefault.jpg" alt="Lightwarden showcase video" width="100%">
  </a>
</p>
<p align="center"><sub>▶ Watch the showcase on YouTube</sub></p>

- **Path tracing:** RT shadows, reflections, water, and multi bounce, linked-cells, cache-assisted global illumination.
- **Ray Reconstruction and frame generation:** NVIDIA's Ray Reconstruction on RTX cards, AMD's Ray Regeneration on RX 9000. Frame generation by NVIDIA on RTX 40 and 50 cards, or by AMD's FSR on any card. The UI stays still.
- **Improved lighting:** shadows cast from where the sun really is and other various improvements to the accuracy and immersion of shadows from sun shadows, characters, to scenery.
- **Nights and lights:** moonlight, and lamps, lanterns and windows that light the world.
- **Fantastical volumetrics:** fog with light shafts through it, mist that rolls in and moves around you and your spells, and volumetric clouds out of a library of 96, some made by hand, most grown in a simulation.
- **Immersive weather:** skies of their own for Gloom, Umbral Wind, Umbral Static, Moon Dust and the Astromagnetic Storms, dust storms that roll in as a front, new rain and snow, wet streets and puddles that ripple and splash under your feet, snow that settles, footprints in snow and sand, and wind through the grass and trees.
- **New water:** one simulated sea for all of the game's 420 kinds of water, with foam, ripples, caustics, and glitter that follow the same waves out to the horizon.
- **Character rendering improvements:** skin that glows where light shines through it, softer hair, eyes that catch the light (pupils react too!), older gear's metal shining like Dawntrail's, and feet that land on stairs and slopes.
- **A real camera:** a cinematic autofocus for cutscenes that finds the speaker's eye, depth of field and lens flare that behave like a real lens, and tonemappers. In GPose, click to focus or use focus peaking, take a stacked depth-of-field still, or save pictures up to 4x your screen's size.
- **Effects separate from DoF:** a common problem with FFXIV Reshade DoF is effects often are excluded from the depth map, Lightwarden avoids this (for the most part - if the effects are too small, they'll still be occluded).
- **UI stays untouched:** everything is drawn before the game's interface, so the HUD, chat and nameplates are untouched, with no UI-masking add-on (such as REST or KeepUI) needed.

Every page of the plugin and what its options do: **[FEATURES.md](FEATURES.md)**.

## Requirements

Remove anything on the [conflicts](INSTALL.md#conflicts) list before installing.

- Windows 10 or 11, and Final Fantasy XIV launched with XIVLauncher and Dalamud
- ReShade 6.7.0 or newer with full add-on support (tested with ReShade 6.8.0)
- A graphics card with Direct3D feature level 12. Developed and tested on an RTX 4090 (see [known limitations](LIMITATIONS.md))
- For path tracing: a card with hardware ray tracing (DirectX 12). Expect to need a strong one; I run it on the 4090 with DLSS Quality and frame generation
- NVIDIA card if you want DLSS. AMD RX 6000 or newer for FSR 4. FSR 3.1 is built in and hardware agnostic.

## How it works

<img src="images/how-it-works-buffers.jpg" alt="One frame from a Lightwarden capture in the Rak'tika Greatwood, cut into slanted strips: ambient occlusion, depth, albedo, normals and the final image" width="100%">

Lightwarden has three parts that talk to each other while the game runs: a ReShade add-on that draws inside the game's frame (the lighting, shadows, fog, clouds and water), ReShade effects that finish the picture like a camera, and a Dalamud plugin that reads the game and controls every setting. A visual representation here: **[HOW-IT-WORKS.md](HOW-IT-WORKS.md)**.

## Performance

As I've mentioned above, Lightwarden is a heavy graphics mod. And because it works after the draw calls and doesn't have access to the underlying engine, it does a lot of duplicate work so it is relatively expensive for what it does. I've made significant strides since the initial release in performance by combining draws and optimizing things, I'm sure I can squeeze maybe a few more ms out of the frametime but it's increasingly difficult.

"But x, y, z mod runs at 60fps on my card at 4k with DLSS Performance and RR, why doesn't yours?" So in order to get path tracing, this is rendering two instances of the game world on different APIs and compositing them; this on top of everything else Lightwarden does. Again, as the mod develops, I'll do my best to look for more opportunities to optimize because that benefits everybody, myself included.

The plugin has a familiar settings page: an overall quality from Very Low to Ultra (Ultra is my own settings), and the DLSS and FSR support built-in. The other tabs are there if you want to dive much deeper. Limitations: **[LIMITATIONS.md](LIMITATIONS.md#performance-notes)**.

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

## Docs

- **[FEATURES.md](FEATURES.md):** every page of the plugin and what its options do.
- **[INSTALL.md](INSTALL.md):** the full installation guide, conflicts, updating and uninstalling.
- **[TUTORIAL.md](TUTORIAL.md):** a walkthrough of setting it up and using it (coming soon).
- **[HOW-IT-WORKS.md](HOW-IT-WORKS.md):** the three parts and one frame from start to finish.
- **[LIMITATIONS.md](LIMITATIONS.md):** known limitations, quirks and performance notes.
- **[REFERENCES.md](REFERENCES.md):** the papers and talks Lightwarden follows.
- **[CREDITS.md](CREDITS.md):** acknowledgements and third-party licenses.
- **[plugin](plugin):** the Dalamud plugin's source, free software under the GNU AGPL v3 ([LICENSE.md](LICENSE.md) says which part is under which licence).

## AI disclosure

Lightwarden's code was written with the help of AI (Anthropic's Claude). The overall architecture, look, the design decisions, the testing and every judgement about what stays and what goes are mine. No AI image generation is used anywhere.

## Disclaimer

Lightwarden was originally made for personal use, so it's shared as is. I will do my best to get back to you if you open an issue on Github or Discord or wherever, but there may be times of limited support.

Lightwarden is an unofficial, fan-made project and is not affiliated with or endorsed by Square Enix. Third-party tools are against the game's terms of service; use it at your own risk. It changes only how the game looks on your own screen.
