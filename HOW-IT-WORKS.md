# How Lightwarden works

[← Back to the README](README.md)

<img src="images/how-it-works-buffers.jpg" alt="One frame from a Lightwarden capture in the Rak'tika Greatwood, cut into slanted strips: ambient occlusion, depth, albedo, normals and the final image" width="100%">

Lightwarden is split three ways because each tool does different things to the game. ReShade's add-on API reaches into every step of the game's drawing. Dalamud knows the game itself: where the sun is, the weather, the camera, who's speaking, etc. And the Reshade effects finish the picture.

<img src="images/how-it-works.svg" alt="One frame, start to finish: the game draws the world; the ReShade add-on replaces the lighting and adds atmosphere and water; the ReShade effects add the camera effects and the tonemap; the game draws its UI on top; the Dalamud plugin feeds the add-on and the effects." width="100%">

### 1. The ReShade add-on: the engine

The add-on sits inside the game's drawing and watches every step of a frame as the game builds it. It recognises the game's own rendering passes, and then either swaps in Lightwarden's version or adds new passes of its own. The shadows, ambient occlusion, bounce light, fog, clouds, water, skin and falling rain and snow are all drawn here, in the middle of the frame, with the same information the game itself has: depth, surface direction, materials and the scene's real light values. That's a step further than a ReShade preset, which usually only works on the finished image.

### 2. The ReShade effects: the camera and film

These finish the picture the way a camera would: exposure and tonemapping, bloom, lens flare, depth of field, motion blur, colour grading, halation and grain. Lightwarden's tonemapper replaces the game's own. Bloom, halation, diffusion, and the lens flare run on the scene's true brightness rather than on an already-flattened image. Depth of field and motion blur come right after the tonemap much like every other ReShade shader.

### 3. The Dalamud plugin: the control panel and the eyes on the game

The plugin holds every setting for the other two parts. It also reads what the game is doing (the camera, the weather, the time of day, the zone, where lights and characters are) and passes that along, so the lighting and atmosphere follow the game rather than guess from the picture. A few features live entirely in the plugin because they aren't rendering at all: foot inverse kinematics, the autofocus, and baking lamps to scenery. Since 2.0.0 it also looks after the other two parts: it gets the add-on and the effects that go with it, checks them, and has ReShade load them.

### And with path tracing on: a second copy of the world

The game draws with DirectX 11, which can't trace rays. So the plugin reads the zone's own models, and the add-on builds a second copy of the world from them in DirectX 12: every wall, tree, lamp and character, on screen or not, moving as they move in the game.

The game still draws the picture. For each pixel it tells Lightwarden what is there: how far away, which way it faces, its colour, how shiny it is. From there the rays set out through the copy and bring the light back: from the sun and every lamp for the shadows, off mirrors and water for the reflections, and off everything else for the bounced light. NVIDIA's Ray Reconstruction, or NRD and Lightwarden's own filters, take the grain out. The result goes back into the game's own frame, before the fog, the effects and the UI.

The two worlds have to wait for each other a few times a frame. That's a good part of why it's heavy, and where most of the work on making it faster goes.
