# Lightwarden's features

[← Back to the README](README.md)

<!-- Add video overview link here -->

<p align="center"><a href="#the-simple-page">The simple page</a> · <a href="#path-tracing">Path tracing</a> · <a href="#camera">Camera</a> · <a href="#light--shadow">Light &amp; Shadow</a> · <a href="#sky--weather">Sky &amp; Weather</a> · <a href="#fog">Fog</a> · <a href="#water--surfaces">Water &amp; Surfaces</a> · <a href="#characters">Characters</a> · <a href="#picture">Picture</a> · <a href="#tools">Tools</a></p>

This page goes through the plugin's window the way you'll meet it: tab by tab, page by page, with what the main options do. Almost every feature has its own switch, and hovering over any option in the plugin shows its tooltip, with its performance cost. The shipped look switches most of them on for you, and the simple page covers the choices most people need, so this is for when you want to know what you're looking at, or to turn things off to win back frame rate.

A few things hold across the whole window:

- **Each page shows its main options.** The finer and the experimental ones are hidden until you tick *Show every option* at the foot of a page (it says how many there are). The experimental ones are marked *(experimental)* below. The search finds all of them.
- **Compare switches** split the screen, with the option on one half and off on the other. They're hidden until you tick *Show compare switches* on the Diagnostics page.
- **The preset bar** sits above the tabs on every page.
- **Small refinements** (the switches that only fine-tune how a feature works, such as *even soft edges* under soft sun shadows) have no box of their own: they follow the loaded look, and the shipped *Default* sets them the way I use them.
- Lightwarden needs the game's own depth of field, real-time reflections and GTAO switched on, and Shadow Softening on Weak or Strong (see [INSTALL.md](INSTALL.md#4-change-the-games-graphics-settings)).

## The simple page

The default page, which is akin to regular game settings menus.

- **Overall quality:** Very Low, Low, Medium, High or Ultra. Ultra is the look as it was made; each level down leaves more out and runs faster. *Very Low* keeps the soft sun shadows, a few lamps' shadows, the shading in corners, water, skin, eyes and hair, and leaves the rest to the game.
- **A quality level for each part:** reflections, water reflections, water detail, global illumination, sun shadows, lamp shadows, ambient occlusion, fog and light shafts, clouds, and characters. Each can go back to the game's own, or off.
- **Lightwarden in:** a quality of its own, or Off, for cities, the open world, duties, PvP, cutscenes and GPose. Each has a box for path tracing and one for ReShade's effects.
- **Render size:** the size the game draws at before DLSS makes the full picture (see [Upscaling](#upscaling)).
- **Path tracing** and **Frame generation** (see [Path tracing](#path-tracing)).
- **Choices:** cloud shapes, picture style, motion blur, lens flare, lens dirt, foot IK, Forgiven Curiosity and reduced flashes.
- **Screen:** HDR output.
- **Back to the shipped look** loads *Default* again, and shows what will change first. The look and its light edits have a tick each, so you can take only the one.

Your quality settings belong to your PC, not to a preset. Loading a different preset changes the look but leaves your quality settings as you set them, unless it was saved *With the quality*.

## Path tracing

Off as it comes. It needs a card with hardware ray tracing. Lightwarden builds a copy of the zone in DirectX 12, with everything in it, on screen or not: scenery, trees leaf by leaf, grass, and people in their own hair and clothes, moving as they move. The game still draws the picture itself. The rays then replace its light.

- **Path tracing:** Off, Low, Medium, High or Ultra. Ultra is what I use.
- **Shadows:** from the sun, the moon, every lamp and every spell, as soft as each light is large.
- **Reflections** and **Water:** floors, metal, glass, gear, puddles and the sea mirror what is really there, behind you too.
- **Bounced light:** light from walls, ground, leaves, lamps and the open sky, and the shade where it can't get to. It replaces the screen-space GI and the ambient occlusion.
- **Mist on the real ground:** the ground mist lies on the zone's true floors, stairs and ledges, and takes the light of its place.
- **Ray Reconstruction** (RTX cards): NVIDIA's network cleans up the rays' light and makes the full picture in one go, in DLSS's place. Without it, NVIDIA's NRD filters and Lightwarden's own do the cleaning.
- **To your taste:** a handful of sliders, such as the bounced light's strength, the sky's light, and how much of the game's own soft light stays in rooms.
- **Less work for the processor:** the rays make the sun's shadow maps, so the game no longer prepares its thousands of pieces of scenery for them. It helps most in towns.
- **Measure path tracing here:** tries every quality and every part where you stand, and saves a table of what each costs.
- In the chat, or a macro: `/lw pt` switches path tracing on and off, and `/lw pt shadows`, `reflections`, `water` or `light` one part of it.

### Frame generation

One made frame between every two of the game's. It works with and without path tracing.

- **NVIDIA's** DLSS Frame Generation on RTX 40 and 50 cards, **AMD's** FSR on any card. The files come with one click from NVIDIA's and AMD's own pages.
- **The UI stays still:** what's under a window moves, the window doesn't. Falling snow and blown sand bring their own motion.
- **Less delay: the driver's low latency mode,** on as it comes.
- **Limit frame rate to just under the refresh rate,** on as it comes, so a G-SYNC or FreeSync screen stays in step.

## Camera

### Camera

A "physical" camera with an autofocus that switches mode by what you're doing.

- **Lightwarden's camera:** gameplay, cutscenes and GPose each get a mode. Needs Lightwarden Tonemap for the exposure, and Lightwarden DoF, Motion Blur and Finish for the aperture, shutter and ISO.
  - **Auto** (gameplay by default): the exposure metered smoothly, a steady shutter angle, and little or no depth of field.
  - **Cinema** (cutscenes): the autofocus picks the focus and the f-stop shot by shot, the exposure rides through a shot the way a camera operator would, and settles at each cut.
  - **Manual** (GPose): aperture, shutter and ISO like a photo camera, with a meter. Long exposures blur with the shutter, and ISO adds a digital sensor's noise.
- **GPose focus:** Lightwarden DoF's focus in GPose. The face autofocus picks the best face and focuses on its nearer eye, or use your middle-mouse button (press down on your scroll wheel) click the picture to focus on a point (or use your pointer and press Ctrl+Shift+F10).
- **Focus peaking (GPose):** the edges of what is in focus are drawn in red, green, blue or white, as on a mirrorless camera, for focusing by hand. Off as it comes, and never in a picture, an EXR or a stack.
- **Take picture:** saves the finished picture without the UI as PNG, JPG or BMP. With HDR output on, also as an HDR picture (HDR10 PNG, or JXR as Windows' own HDR screenshots).
- **Export EXR:** saves the light before the tonemap as a 16-bit float .exr for grading in Photoshop, etc. Bloom, diffusion and halation are in it; the tonemap, lens and grade aren't.
- **Larger than your screen:** in GPose both go up to 4x your screen's size each way, by adding up many frames that are each a fraction of a pixel apart. The window keeps its size, so ReShade has nothing to compile. Needs NVIDIA DLSS as the upscaler. With path tracing on, the added frames are its full render, with no filters.
- **Denoise:** at 4x every pixel gets only a sixteenth of the frames, so a path-traced picture keeps some grain. Tick this and Intel's Open Image Denoise, a denoiser made for finished renders, takes it out at the end. It goes by what the frames themselves say is grain, so fine textures stay. Runs on the processor, so on any card. A button gets it from Intel's page (54 MB).
- **Stacked depth of field (GPose):** for stills only, and please freeze all motion if possible. Similar concept to IRL focus stacking, the camera moves across the lens and adds the frames up: reduces haloing and a more realistic falloff. Hotkey is Ctrl+Shift+F11.

### Depth of field

- **Lightwarden DoF:** a depth of field written from scratch to behave like a camera rather than layers pasted together. Every point spreads into its own blur disc, from the game's real field of view at a real f-number, and one thing hides another only if it's nearer. Bright points grow into bokeh, with optional oval (anamorphic) bokeh, a swirl like a vintage Helios lens, and colour fringing.
- **Hide the game's own blur** while Lightwarden's draws, so there's never a double blur.
- **Focus on the speaker's eyes:** the eye nearer the camera, read from the character's skeleton.
- **GPose's own focus** can drive Lightwarden DoF.
- **Effects keep their own depth:** spells and glows are blurred by their own distance, not the distance of what's behind them.
- **Fast swings and zooms aren't cuts:** the autofocus and the exposure don't start over when the camera only moves quickly.

### Autofocus

A cutscene autofocus that works like a focus puller.

- **Pick the subject and the f-stop like a focus puller:** faces in the frame by size, facing and placement; the speaker; the listener in an over-the-shoulder shot; the cutscene's own focus as a hint.
- **The cutscene's own focus:** used as a hint in cutscenes that have one (Dawntrail's), followed onto things that aren't faces, and used when there's no face in the shot. In older cutscenes, the camera's aim distance is the hint.
- **Focus on whoever acts:** someone clearly moving their hands or head more than everyone else takes the focus.
- **Racks along a row of faces** in a held shot where nobody's talking.
- **See the scene's depth:** a coarse depth map, so the autofocus knows about objects, what characters hold, and faces hidden behind things.

### Lens flare

- **Lightwarden lens flare:** in place of the game's flat discs. *Physical* works out the ghosts, halo and streaks from the aperture and the light's real brightness, before the tonemap, so only light far brighter than the picture flares. *Manual* is stylized  and gives you more flexibility to adjust settings.
- **The lamps** flare too but to a lesser extent and limited to a few (can adjust in settings).
- **The sun just off screen** still flares, through the game's collision.
- **Veiling glare:** a faint wash over the frame from the lens's inner reflections.
- **Lens dirt:** a hand-made dirt picture on the front glass, lit where bright light falls on the lens (and by the Physical flare's sun and ghosts). Very subtle by default; you can use your own picture.
- **Softer glows:** shrinks and softens the wide glow sprites round fires, lamps, certain mounts and pets, spells, and the large aetherytes, keeping their bright cores and sparkles. Works with or without Lightwarden's fog.

### Lens

- **Lightwarden Lens:** chromatic aberration, distortion, a fix for the stretched edges of wide angles, vignetting, and, *(experimental)*, raindrops on the lens in rain.
- **Halation:** the red-orange glow film shows round bright lights.

## Light & Shadow

### Lighting

- **True sun angle:** the game's shadows are cast from where the sun really is, so mornings and evenings get long shadows.
- **Smooth the sun's movement:** the sun's light glides between the game's steps instead of jumping, with a smooth fade of sun and moon light round dawn and dusk.
- **Leaves lit through from behind:** trees, bushes and grass glow when the sun is behind them.
- **Lighting controls:** world ambient, moonlight, the camera light (the soft light the game puts on characters, and the catchlight in their eyes) and night lamps, with separate day and night values.
- **Lights at 0 are truly off:** a light turned down to 0 loses its shadows too.
- **What lights this place:** lists the game's placed lights round you, with a strength per light kept per zone, and tests that switch one kind of light off at a time, so you can find where a light comes from.
- **Better noise (FAST):** blue noise for Lightwarden's samples, for less grain in reflections, shadows and AO.

### Light editor

- **The game's placed lights:** pick one in the picture or from the list, then dim, tint, switch off or move it. Kept for each zone.
- **Your own lights:** place point and spotlights, with their falloff and soft edge.

### Forgiven Curiosity

- **A companion that lights your way:** a small winged being floats beside you and carries a light. Only you see it. It's there always, or after dark and indoors, or by a hotkey, with sliders for its light, its size, and where it keeps to. Off as it comes.

### Sun shadows

- **Lightwarden sizes the shadow maps:** sharper sun shadows, with a budget that keeps within your video memory.
- **Soft sun shadows:** contact-hardening (PCSS) shadows, sharp where things touch and softer with distance, with a denoise for the soft edges, *rays towards the sun* for the most accurate softening, and *even soft edges* for one even ramp from shadow to sun instead of a dark shadow with a band round it.
- **Contact shadows:** small sun shadows the shadow map is too coarse for, traced on screen. **Real thickness for characters** draws characters again from behind, so their contact shadows know how thick they are.
- **Micro-shadowing:** the AO darkens direct sunlight a little in the creases it closes.

### Lamp shadows

- **Shadows on the nearest lamps:** how many lamps get shadows at a time, and which.
- **Baked shadows for every lamp:** every lamp near you gets scenery shadows baked once from the zone's own files, so a room's lamps all cast. Leaves, fences and lattices cast their real shapes, and outdoors the ground casts too.
- **Soft lamp shadows** and **lamp contact shadows:** sharp where things touch, softer further away.
- **Sharper lamp shadow maps:** the game's own lamp shadow maps of characters drawn bigger, shared out by each lamp's size on screen, and in GPose and cutscenes without the game's 512-pixel limit.

### AO

- **Lightwarden ambient occlusion:** advanced AO such as visibility-bitmask AO and hybrid techniques.

### GI

- **Lightwarden GI:** screen-space bounce light: colour bleeding from what's on screen, and light from glowing surfaces and effects.
- **The GI replaces the fill light where it sees surfaces:** soft shade under trees, roofs and arches, instead of the game's flat fill. Characters can take the same share of sky as the ground.

### GI lamps

- **Lamps light the room from their glow:** the game's lamps, lanterns and lit windows light the space round them as real light sources, with their flicker, and fade in and out as they're lit. Outdoors, optionally only at night.
- **Characters cast shadows in it,** with real shadow maps for the lamps lighting you most.
- **Their highlights:** each lamp's glint on wet stone and metal, aimed at the nearest part of the lamp, also on hair's soft edges, water and sheer cloth.

## Sky & Weather

### Sky

- **Volumetric clouds:** Lightwarden's own clouds in the game's cloud layer, with a cloud type for each weather, high thin cirrus, middle clouds, banks and gaps, massive clouds rising from below the islands in the sky zones, and moonlight on their edges at night. They also fill the skies where the game draws only a flat colour or no clouds of its own.
- **Kinds of sky:** in clear and fair weather the clouds come out of a library of 96 shapes, some made by hand, most grown in a simulation of rising air. The kind of sky changes by itself every forty minutes or so; *Kind of sky* picks one, from small heaps to giants and wide sheets. Each cloud is drawn from its own shape and lit by it, so towers far away stay sharp and bright. On Ultra they are drawn at the scene's full size.
- **Light inside the clouds:** adjusts how much light bounces inside the volumes.
- **Nubis-style cloud shapes:** alternate cloud rendering style similar to Horizon Zero Dawn.
- **Cloud shadows on the ground,** following the clouds as they drift.
- **Shadows that soften under cloud and sharpen in a break**
- **Sun on the ground following the breaks**
- **God rays out of the above**
- **The sun and moon through gaps in the clouds**
- **Sky colours from the sun's height and the weather:** the game's sky is painted by hand for each hour. This works its colours out from how air, haze and ozone scatter the sun's light: deep blue at noon, gold and pink at a low sun, and the blue hour after it.

### Weather

- **Weather changes on one ramp:** everything Lightwarden does by the weather changes together.
- **Overcast light:** under cloud, hard sun shadows give way to soft shade: softer sun shadows, the sun's light into the sky, broad sky occlusion, darker shade under roofs and trees, fainter shafts in the fog, and slightly broader reflections. How overcast it is comes from a value per weather (or *(experimental)* from Lightwarden's cloud cover), with the moon too at night.
- **Weather effects,** each with its own switch, and *Try one now* to see any of them right away:
  - **Thunder and Thunderstorms:** lightning inside the clouds.
  - **Dust Storms:** they come as a front, a wall of dust that rolls over everything, with its own sound.
  - **Blizzards:** the air fills with driven snow over half a minute, until you see about as far as in a dust storm.
  - **Umbral Wind:** smoke that falls from the sky, ribbons and motes, and racing clouds.
  - **Gloom:** an aurora.
  - **Umbral Static** and **Astromagnetic Storms:** two skies each to choose from.
  - **Moon Dust:** a comet and meteors.
  - **Reduced flashes:** lightning is one slow, faint swell. Off as it comes, and never more than three strokes in a second then. Please tick it if flashing light is a problem for you (it's on the simple page too).
- **The weather's layers round you:** lists the effects the game draws round the player in some weathers, and hides the ones you tick.

### Rain

- **Falling rain:** thin streaks lit by the light round them, in the place of the game's. Drops end on characters and things on screen, start rings where they land in puddles, and heavier drips fall from roof edges and awnings. A *Visibility* slider sets how much the streaks show.
- **Wet streets:** in rain, surfaces facing up get darker and glossier, with puddles on the flat, following the game's own wetness. The first drops make wet spots before the ground is evenly wet, rings spread where drops land, and your steps ripple and splash in puddles.

### Snow

- **Falling snow:** Lightwarden's flakes in place of the game's: they fall, land on what you can see, stick and melt. A *Visibility* slider sets how much the flakes show.
- **Snow settles** on what faces up over about a minute in Snow and Blizzards, and stays out from under roofs and awnings.

### Wind & air

- **Trees, grass and hanging things sway more,** with gusts sweeping through the grass, and rain and snow leaning with the wind.
- **Dust motes in the light:** fine dust seen only where light falls on it, like a sun shaft through a window.
- **Hide the wind streaks** when flying on mounts.

## Fog

### Fog

- **Light shafts in the fog:** froxel-based volumetric fog that's dark where the sun is blocked along your view and bright where it gets through, with smooth edges and steadiness at cuts.
- **Indoors:** inn rooms, housing interiors and private chambers leave out the outdoor fog, mist and air effects.
- **The fog takes the sky's colour:** the game's distance fog and Lightwarden's haze and mist take the colour of the sky behind them, so far ground fades into the sky in place of a tint of its own.

### Effects in fog

- **The game's effects sit in the fog:** hair edges, feathers and sheer cloth, smoke, mist and spray get Lightwarden's fog at their own distance, and glowing effects fade with it.
- **Lit by the fog's light:** smoke and spray take the fog's light, lamps light them, and the smoke shades itself (a sunlit side and a side in its own shade). Campfire smoke, pot steam, waterfalls and fountains take the light too.
- **Rain and snow lit by the fog's light.**

### Lights in fog

- **Lamps light the fog,** self-explanatory.
- **Glows light the fog too:** fires, spells and glowing surfaces.
- **Spells light the mist** from where they are, **push the mist away** as you cast, and their heat thins it.

### Mist

- **The weather's fog, ground mist and drifting fog:** the weather sets the haze and a low ground mist, set per weather.
- **Rolling mist:** slow, large banks that heave and drift with the wind, gathering in low ground and over water.
- **The mist moves round you:** fluid-like physics to ground fog as you walk through it, streaming round objects, and reacting to spells.
- **Fine ground fog:** the bottom of the mist drawn in fine detail close to you.
- **Sand and snow on the wind:** Lightwarden's own blowing ground sand and snow particles and at your feet.

## Water & Surfaces

### Water reflections

- **Lightwarden water reflections:** hybrid planar, pixel-projected reflections, screen-space reflections on water, with the real sky where the screen has nothing to reflect, and remembered sky for what's off screen.

### Water

New in 2.0.0: one water for all 420 kinds of it in the game, with none of the game's own water pictures left in it. The game says where water is, what colour it has and which way it flows; everything else comes from one simulated sea.

- **Waves** worked out from thousands of wind waves (after Tessendorf, with a JONSWAP spectrum), by the weather and the wind, out to the horizon. They really raise and lower the surface.
- **Foam** where waves break, where water runs up a beach and stays behind on the sand, and behind the rocks of a river. It opens into holes and is drawn into streaks, as wet foam is.
- **Light on the floor** and **the sun's glitter** from the same waves: a narrow path of sun on calm water, a wide one in wind.
- **Rivers** flow round rocks and banks.
- **Rain and steps ripple it.**
- Sliders for the height, the choppiness, the foam, how clear it is, its colour and its glitter.

### Under water

- **Caustics from the real waves,** **light shafts,** and a round window overhead with the sky in it. Past its edge the surface mirrors the floor.

### Reflections

- **Lightwarden reflections:** screen-space reflections on the scenery, reflecting only as much as each material should, with the game's probe where the screen has nothing.
- **Characters' gear reflects the screen:** armour, weapons and jewellery.
- **Older gear's metal like newer gear's:** older gear's metal reflects and catches sun, lamp and camera-light highlights the way Dawntrail's does.
- **Steadier rough reflections:** fewer flickering specks in reflections on rough surfaces, most visible at low render sizes.

### Materials

- **Footprints in snow and sand:** everybody's feet press into the ground. Snow keeps a crumbled print with a small rim, sand only a vague hollow, and mounts leave trampled patches, no two alike. They last a few minutes.
- **Sparkle on snow and sand:** pin-point glints on Lightwarden's snow and on the ground textures you mark (I've marked stuff like sand).
- **Specular anti-aliasing:** combats shimmering on highlights that are smaller than a pixel.
- **Relief:** the game's parallax on wood, cobbles and brick searched more finely, with less layers at low angles.
- **Hex tiling:** the textures you pick are laid in shifted, blended hexagons, so repeating ground tiling looks less obvious (I've picked a few in most zones already).

## Characters

### Body

- **Foot IK:** your feet and optionally those of characters nearest you will land on stairs, slopes, and ledges. Works for both standing and movement, and in standing emotes too (leaning, reading, a bard playing). Stairs in FFXIV are often just slopes if you look at the collision, so Lightwarden finds the steps in the zone's own models round the characters (so a skirt, a crowd or the camera's angle doesn't hide them), and from the picture where the models have nothing (that part is screen-space, so the camera has to see the ground there). Feet also tilt sideways to lie on a slope, and a leg reaching down eases out at full stretch instead of snapping straight. Optional in cutscenes.
- **Smooth steps:** when stepping onto a chair or a ledge, the body eases up or down instead of snapping.
- **Movement:** weight and momentum for your own character on foot: firmer steps, leaning into turns, hips and shoulders that turn with each stride, weighted stops, knees that lift on stairs, heavier landings. It only changes how it looks, never your speed or controls.
- **Characters drawn in full:** a budget that keeps Lightwarden's full treatment to the characters nearest you, for crowds (this will save a lot of performance in heavy areas).

### Skin and eyes

- **Lightwarden skin:** subsurface scattering (Burley's normalized diffusion), so light spreads under the skin.
- **Light through thin skin:** ears and fingers glow red when the sun, lamps or GPose lights are behind them.
- **Eyes (close-ups):** a soft shadow under the lids and lashes, a glossy cornea with one small sharp highlight per light, and a white that darkens toward the lids.
- **Skin highlights (close-ups):** sharper highlights, and no shine in creases.

### Hair

- **Light through hair:** backlit strands glow with soft light scattered through the hair in place of the hard facets of its cards.
- **Soft shadows inside hair,** lighter hair-on-hair shadows and see-through shadows from thin hair.
- **Hair edges:** Basically tries to solve the ends of the strands of fine hair getting weird AO and DoF effects. It's still a bit iffy on the Twins' hair but it's the best that can be done short of replacing their hair.

## Picture

The ReShade effects' own settings, without opening ReShade's overlay.

- **Grade:** a tone curve and a point curve, colour mixer, colour grading, LUTs (your own `.cube` files, or an image LUT), and scopes.
- **Finish:** sharpening and film grain.
- **Light:** exposure, white balance, highlights and shadows, and dehaze, worked out on the game's own light before the tonemap.
- **Tonemap:** AgX, AgX Punchy, GT7, Gran Turismo (Uchimura) and a - roughly made - ACES fit, or a film LUT with a log input (ARRI LogC3, Sony S-Log3, ACEScct). Auto exposure with a metering range, and local exposure for scenes with deep shade and bright sky.
- **Bloom:** convolution bloom.
- **Motion blur:** camera motion blur from the game's own motion vectors. Keep in mind this is required for Long Exposure and also is affected by your shutter speed.
- **Diffusion:** a diffusion filter like a Pro-Mist.

## Tools

### ReShade

- **Draw ReShade's effects before the game's UI:** all your ReShade effects won't affect the UI.
- **Draw light effects before the game's tonemap:** Lightwarden's ReShade effects work on the game's light rather than the finished picture/tonemapper.
- **Hand the game's motion to ReShade,** required for things like Lightwarden Motion Blur.

### Upscaling

- **DLSS upscaling support:** overrides the game's own DLSS. Keep in mind Lightwarden's look is still tuned at full resolution (DLAA) so there may be some edge-case visual bugs while upscaling.
- **DLSS controls:** Lightwarden can pick which DLSS model runs and the size the game renders at.
- **Steady small lights in the distance** and **longer history at a smaller render size,** try and combat the small distant lights flickering (has some severe ghosting and trailing so best for still/slow shots).
- **Frame generation:** see [above](#frame-generation).
- **GPose keeps your render size** (on as it comes): the game draws GPose at full size whatever you play at, so *Quality* turns into DLAA there: sharper, but 2.25 times the pixels. With this GPose stays as fast as play. *Take picture* and *Export EXR* still go to full size by themselves.
- DLSS neural rendering isn't part of Lightwarden.
- **AMD FSR 3 and 4:** runs AMD's newer FSR in place of the game's FSR 1, on any card. FSR 3 is tested; FSR 4 needs testers.

### HDR

- **HDR output:** Lightwarden's creates a true HDR picture written as HDR10. Needs Windows HDR enabled and Lightwarden's Tonemap to be enabled as well (see [INSTALL.md](INSTALL.md#optional-hdr-output)).
- **Peak and paper white:** the brightness for the game's UI. Dalamud's windows also follow it.

### Presets

- **Presets:** a preset is one small file with a complete look. Lightwarden ships with *Default*, and with *Everything off*: the game's own picture, to build your own on. For a higher frame rate, lower the quality on [the simple page](#the-simple-page) or tweak the individual settings deeper rather than changing preset.
- **Picture styles:** a style holds only how the finished picture is graded (colour, contrast, grain, bloom, diffusion and halation), so you can change the grade and keep everything else. Save one from *Save as* by ticking *A picture style*.
- **Saving and sharing:** save your own, export them as files or as text to paste, and import other people's. A preset can hold the look and your light edits, and whoever loads it can take both or only one. Stuff like map sizes and budgets, HDR, hotkeys, folders come along only if you tick them.
- **Undo** puts back what a load or a reset changed.

### Diagnostics

- **Lightwarden's files:** which version of the ReShade add-on and effects is in use, *Go back to* the one before, or back to files beside the game.
- **Per-feature benchmark** (*Measure what each option costs here*): switches every option off and on in turn and measures what each costs on your machine, in the place you're standing, so you know exactly which cloud or puddle is eating your frame rate.
- **GPU and CPU meters:** the GPU time of each of Lightwarden's features every frame, and the CPU time of its own code.
- **Show compare switches.**
- **What a game patch turned off:** at every start Lightwarden checks the parts of the game each feature relies on, and switches off only the features whose parts moved. This lists them, until Lightwarden is updated.
