# Known limitations

[← Back to the README](README.md)

Lightwarden works inside a game that wasn't built for any of this, with real-time techniques that each have their limits. The main ones:

## Compatibility & support

- **Hardware:** developed and tested only on an NVIDIA RTX 4090. All other cards, NVIDIA or otherwise, are untested by myself. Have had positive results from folks with 30, 40, and 50 series cards and AMD RX 6000,n7000, and 9000 cards. However, RX 9000 currently has a driver level bug with the water reflection march that I need a workaround for. So with an RX 9000 series it'll run, but you'll have no water reflections.
- **Upscaling:** Lightwarden's look is tuned at full resolution (DLAA). DLSS upscaling works, and Lightwarden can pick the DLSS model and the render size itself (and change them while you play), but it's less tested, and stuff like depth of field edges aren't great at non-native res but I've implemented a fix that helps. FSR is also implemented as of 1.208.0 however I was only able to test FSR 3.1 on my end. FSR 4.1 is there but please let me know if there are issues.
- **HDR output:** only works in Borderless Windows mode; built into Lightwarden's add-on, so OptiScaler RenoDX isn't needed and may conflict - untested in that regard. Frame generation and DLSS neural rendering aren't part of Lightwarden.
- **GPose tools** I've tested Brio (just the basics like lights and environment) and Ktisis hasn't been tested.
- **Game patches** can break parts of Lightwarden until it's updated. At every start, Lightwarden has its own self-repair tool but most likely memory adressess will have to be refound.

## Visual & engine quirks

- **Strangely lit terrain or meshes:** Most evidently in Coerthas Western Highlands, the frozen river can turn into a turquoise and bushes may start to bounce enough light to blind even the creator of cutscene transitions; and you may encounter similar things throughout the world as FFXIV was not built around this.
- **Floating lights and strange lighting:** FFXIV has a lot of hidden lights floating in mid-air throughout the worldspace (hey, maybe you could consider them little accumulations of aether), and with Lightwarden these become very noticeable, especially in fog. Until someone creates a worldspace replacer mod like Relighting Skyrim, the best I can do is a runtime modification that turns these lights off as you approach them. Also, some spaces like inns may be too dim for some people's tastes; the lights I've turned off can be turned back on in the plugin's Light & Shadow tab (Lighting, under *What lights this place*).
- **Certain weather effects:** FFXIV sometimes has weather effects that draw around the player character usually in a sphere. I hated these, so I disabled them. An unintended side effect may be that some places are missing effects.
- **Depth of field:** blurred backgrounds can show a faint halo or soft fringe around sharp subjects, most visibly round hair and at the edges of characters. This is the limit of any real-time depth of field that works from the picture; only ray-traced or path-traced depth of field avoids it. For GPose stills, the accumulation depth of field gives true lens blur without it.
- **Bounce light is mostly screen-space:** light bounces off what's on screen. Bright surfaces just out of view or behind you don't light the scene, so bounce light can change a little as you turn the camera. Lamps use their own baked bounce, which doesn't have this problem.
- **Reflections:** screen-space reflections can only show what's on screen. Large water uses a true mirror reflection, but things the game doesn't draw (off-screen, or hidden behind other things) can still be missing and flicker; Lightwarden does its best to fill those gaps but it's not perfect.
- **Spell effects** are flat glowing images to the game, not lights. They light their surroundings and the fog, but they don't cast proper shadows or shafts through the fog.
- **Materials:** the game doesn't say what a surface is made of, so I do a lot of guesswork based on roughness values.
- **Rooms inside bigger zones:** inn rooms and other indoor zones switch off the outdoor fog and mist, but a room that's part of a larger outdoor zone may still show some.
- **Ray tracing?:** I've created a prototype ray tracing sun shadow shader and it works great, but because FFXIV is a closed source DX11 game, I am still limted by thing like frustum culling, so ray traced reflections will still technically be frustum culled as well. Also other things like lack of anyhit (basically transparency for objects), BLAS refits, etc. are going to be very expensive on top of the DX12 - DX11 sync. I may revisit in a few years if FFXIV ever moves to DX12 and/or hardware becomes more powerful.

## Performance notes

DLSS upscaling can win back some frames but keep in mind FFXIV is CPU limited in most heavy scenes. The simple page is like a regular game settings menu: one overall quality from Low to Ultra, or a levels for each part (reflections, water, GI, shadows, fog, clouds and so on). Presets are separate from that: a preset is one small file holding a complete look, and Lightwarden ships with mine as the default. Presets can be shared, and your quality levels stay as you set them when you load one.

Also, there's everyone's favorite modern AAA feature, shader compilation. It happens at game startup: heaviest on the first launch (Lightwarden compiles the Default look's shaders in the background from the title screen on), then kept in a cache in %LOCALAPPDATA%\Lightwarden, so later starts are quicker (though still slower than vanilla).
