# Known limitations

[← Back to the README](README.md)

Lightwarden works inside a game that wasn't built for any of this, with real-time techniques that each have their limits. The main ones:

## Compatibility & support

- **Hardware:** developed and tested only on an NVIDIA RTX 4090. All other cards, NVIDIA or otherwise, are untested.
- **Upscaling:** Lightwarden's look is tuned at full resolution (DLAA). DLSS upscaling works, and Lightwarden can pick the DLSS model and the render size itself (and change them while you play), but it's less tested, and stuff like depth of field edges aren't great at non-native res.
- **HDR output:** built into Lightwarden's add-on, so OptiScaler isn't needed. Frame generation and DLSS neural rendering aren't part of Lightwarden.
- **GPose tools** I've tested Brio (just the basics like lights) and Ktisis haven't been tested.
- **Game patches** can break parts of Lightwarden until it's updated. At every start, Lightwarden checks the parts of the game each feature relies on and switches off only the features whose parts moved.

## Visual & engine quirks

- **Floating lights and strange lighting:** FFXIV has a lot of hidden lights floating in mid-air throughout the worldspace (hey, maybe you could consider them little accumulations of aether), and with Lightwarden these become very noticeable, especially in fog. Until someone creates a worldspace replacer mod like Relighting Skyrim, the best I can do is a runtime modification that turns these lights off as you approach them. Also, some spaces like inns may be too dim for some people's tastes; the lights I've turned off can be turned back on in the plugin's Light & Shadow tab (Lighting, under *What lights this place*).
- **Certain weather effects:** FFXIV sometimes has weather effects that draw around the player character usually in a sphere. I hated these, so I disabled them. An unintended side effect may be that some places are missing effects.
- **Depth of field:** blurred backgrounds can show a faint halo or soft fringe around sharp subjects, most visibly round hair and at the edges of characters. This is the limit of any real-time depth of field that works from the picture; only ray-traced or path-traced depth of field avoids it. For GPose stills, the accumulation depth of field gives true lens blur without it.
- **Bounce light is mostly screen-space:** light bounces off what's on screen. Bright surfaces just out of view or behind you don't light the scene, so bounce light can change a little as you turn the camera. Lamps use their own baked bounce, which doesn't have this problem.
- **Reflections:** screen-space reflections can only show what's on screen. Large water uses a true mirror reflection, but things the game doesn't draw (off-screen, or hidden behind other things) can still be missing and flicker; Lightwarden does its best to fill those gaps from remembered scenery, screen-space reflections and the sky.
- **Spell effects** are flat glowing images to the game, not lights. They light their surroundings and the fog, but they don't cast proper shadows or shafts through the fog.
- **Materials:** the game doesn't say what a surface is made of, so looks tied to a material (velvet, lacquer, brushed metal and so on) are limited.
- **Rooms inside bigger zones:** inn rooms and other indoor zones switch off the outdoor fog and mist, but a room that's part of a larger outdoor zone may still show some.

## Performance notes

Almost every feature is its own option, so you can choose what you pay for, DLSS upscaling can win back more, and the plugin's performance readings show where the time goes. The simple page makes that easier: one overall quality from Low to Ultra, or a level for each part (reflections, water, GI, shadows, fog, clouds and so on). Presets are separate from that: a preset is one small file holding a complete look, and Lightwarden ships with mine as the default. Presets can be shared, and your quality levels stay as you set them when you load one. For crowds, a character budget can keep the full treatment to the characters nearest you.

Also, there's everyone's favorite modern AAA feature, **shader compilation**. It happens at game startup: heaviest on the first launch, then kept in a cache next to the game, so later starts are quicker (though still slower than vanilla). Separately, Lightwarden bakes each zone's lamps and scenery for a moment right after you load into it, so expect a stutter or a longer black screen then too (usually once per zone load).
