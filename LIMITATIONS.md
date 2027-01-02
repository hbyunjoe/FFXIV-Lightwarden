# Known limitations

[← Back to the README](README.md)

Lightwarden works inside a game that wasn't built for any of this, with real-time techniques that each have their limits. The main ones:

## Compatibility & support

- **Hardware:** developed and tested only on an NVIDIA RTX 4090. All other cards, NVIDIA or otherwise, are untested by myself. Have had positive results from folks with 30, 40, and 50 series cards and AMD RX 6000, 7000, and 9000 cards. The RX 9000 series has a driver level bug with the water reflection march, so since 1.208.2 those cards get their own version of it. The ray traced water still stays off there for the same reason; they get the water's mirror instead.
- **Path tracing** needs a card with hardware ray tracing, and has only been tested on my 4090 so far. If you have anything else, I'd love to hear how it runs. AMD's Ray Regeneration (their Ray Reconstruction) is in for RX 9000 cards, but I don't have one, so tell me how it looks. On other AMD cards, NVIDIA's open NRD filters and my own do that work.
- **Frame generation:** use one at a time. If you have it from OptiScaler, another mod, Lossless Scaling or your driver, turn that off first. It needs Borderless Windowed.
- **Upscaling:** Lightwarden's look is tuned at full resolution (DLAA). DLSS upscaling works, and Lightwarden can pick the DLSS model and the render size itself (and change them while you play), but it's less tested, and stuff like depth of field edges aren't great at non-native res but I've implemented a fix that helps. FSR is also implemented as of 1.208.0 however I was only able to test FSR 3.1 on my end. FSR 4.1 is there but please let me know if there are issues.
- **HDR output:** only works in Borderless Windows mode; built into Lightwarden's add-on, so OptiScaler RenoDX isn't needed and may conflict - untested in that regard. DLSS neural rendering isn't part of Lightwarden.
- **GPose at your render size:** the game itself draws GPose at full size, which is 2.25 times the pixels if you play with DLSS Quality. Lightwarden keeps the size you play at, so GPose is as fast as play. *Take picture* and *Export EXR* still go to full size by themselves, but a screenshot by any other program gets what's on the screen. Want the sharper full size all the time? Untick *GPose keeps your render size* (Tools > Upscaling).
- **GPose tools** I've tested Brio (just the basics like lights and environment) and Ktisis hasn't been tested.
- **Game patches** can break parts of Lightwarden until it's updated. At every start, Lightwarden has its own self-repair tool but most likely memory addresses will have to be refound.

## Visual & engine quirks

- **Strangely lit terrain or meshes:** Most evidently in Coerthas Western Highlands, the frozen river can turn into a turquoise and bushes may start to bounce enough light to blind even the creator of cutscene transitions; and you may encounter similar things throughout the world as FFXIV was not built around this.
- **Floating lights and strange lighting:** FFXIV has a lot of hidden lights floating in mid-air throughout the worldspace (hey, maybe you could consider them little accumulations of aether), and with Lightwarden these become very noticeable, especially in fog. Until someone creates a worldspace replacer mod like Relighting Skyrim, the best I can do is a runtime modification that turns these lights off as you approach them. Also, some spaces like inns may be too dim for some people's tastes; the lights I've turned off can be turned back on in the plugin's Light & Shadow tab (Lighting, under *What lights this place*).
- **Certain weather effects:** FFXIV sometimes has weather effects that draw around the player character usually in a sphere. I hated these, so I disabled them. An unintended side effect may be that some places are missing effects.
- **Depth of field:** blurred backgrounds can show a faint halo or soft fringe around sharp subjects, most visibly round hair and at the edges of characters. This is the limit of any real-time depth of field that works from the picture; only ray-traced or path-traced depth of field avoids it. For GPose stills, the accumulation depth of field gives true lens blur without it.
- **Without path tracing, bounce light is mostly screen-space:** light bounces off what's on screen. Bright surfaces just out of view or behind you don't light the scene, so bounce light can change a little as you turn the camera. Lamps use their own baked bounce, which doesn't have this problem.
- **Reflections without path tracing:** screen-space reflections can only show what's on screen. Large water uses a true mirror reflection, but things the game doesn't draw (off-screen, or hidden behind other things) can still be missing and flicker; Lightwarden does its best to fill those gaps but it's not perfect.
- **Spell effects** are flat glowing images to the game, not lights. They light their surroundings and the fog, but they don't cast proper shadows or shafts through the fog, and the rays don't see them: a flame lights the wall, but isn't in the mirror behind it.
- **Materials:** the game doesn't say what a surface is made of, so I do a lot of guesswork based on roughness values.
- **Rooms inside bigger zones:** inn rooms and other indoor zones switch off the outdoor fog and mist, but a room that's part of a larger outdoor zone may still show some.
- **Path tracing:** so I did revisit it, a bit sooner than in a few years. The game is still a closed DX11 game, so Lightwarden keeps a second copy of the world in DX12, and the two have to wait for each other a few times a frame. What it can't do yet:
  - The game still draws the picture; the rays do the light (shadows, reflections, bounced light). Light bounces once by itself, and further through a cache that takes a moment to catch up.
  - Off screen, grass stands still. Glass mirrors, but doesn't bend what's behind it.
  - Fog still takes its shadows from maps, not from rays.
  - Right after a teleport the zone's copy takes a few seconds to build. Until then you see Lightwarden without rays.
- **Water:** waterfalls and frozen rivers are still the game's. Boats and swimmers don't make waves of their own yet.

## Performance notes

**Path tracing is heavy.** On my 4090 at 3440 x 1440 with DLSS Quality, Ultra takes about 8 ms of a 26 ms frame in Kugane, so around 39 fps, and a little over 60 with frame generation. It also wants 2 to 4 GB of video memory. Start at Low or Medium on anything smaller, and use *Measure path tracing here* on the Path tracing tab to see what each part costs you.

DLSS upscaling can win back some frames but keep in mind FFXIV is CPU limited in most heavy scenes. The simple page is like a regular game settings menu: one overall quality from Very Low to Ultra, or a levels for each part (reflections, water, GI, shadows, fog, clouds and so on). Presets are separate from that: a preset is one small file holding a complete look, and Lightwarden ships with mine as the default. Presets can be shared, and your quality levels stay as you set them when you load one.

Also, there's everyone's favorite modern AAA feature, shader compilation. Since 2.0.0 most of them come ready-made, so the first start is much shorter than it was. What's left happens at game startup and is kept in a cache in %LOCALAPPDATA%\Lightwarden. The first time you switch on path tracing can still take a few minutes until everything is there; you can play meanwhile.
