# Installing Lightwarden

[← Back to the README](README.md)

How fortuitous, thou hast decided to venture into the great tome of installation.

This guide assumes a clean install of FFXIV. If you're installing on top of an existing setup (other ReShade presets, other mods, whatever you have), please use your best judgement, and check [conflicts](#conflicts) first.

Video guide here for a clean install: [video guide](https://www.youtube.com/watch?v=xdgKnypPvN8)

## Before you start

- **If you're already using a configuration you like with Reshade, backup your Reshade.ini and your preset(s) at least.**
- Check the [requirements](README.md#requirements).
- Remove anything listed under [conflicts](#conflicts), such as REST, KeepUI, and BetterShadows.

## Conflicts

- REST and KeepUI conflict with what Lightwarden already does. Disable/delete them before installing.
- BetterShadows conflicts with Lightwarden, so disable/delete it before installing.
- GShade isn't tested or supported. Leave it in the Seventh Umbral Era. Lightwarden was made with ReShade 6.8.0 with full add-on support.
- Mods that replace the game's shader files (some skin, hair and body mods) might prevent Lightwarden's features from working on said mods. "Regular" texture and model mods should be fine.
- Other HDR, tonemap or upscaler mods that take over the same parts of the frame (such as RenoDX) may conflict.
- ReShade effects that do their own lighting from depth (GI, AO, bloom, DoF) will double up with Lightwarden's. Turn them off.
- Title screen mods that swap in a different zone as the background (such as Title Edit) make Lightwarden set up a new scene each time it changes, so expect a freeze or hitch on every change or broken shaders. Just turn them off if the shader compilation hitches bother you.

## 1. Install the game and XIVLauncher

You probably already have XIVLauncher. If not:

1. Install the game as usual.
2. Install [XIVLauncher](https://goatcorp.github.io/) (from its GitHub releases), which comes with Dalamud, and log in through it once so Dalamud sets itself up.

<!-- Screenshot: XIVLauncher -->

## 2. Install ReShade with add-on support

1. Download ReShade **with full add-on support** from [reshade.me](https://reshade.me), not the regular one. Lightwarden is tested with ReShade 6.8.0.
2. Run the ReShade installer and pick `ffxiv_dx11.exe` in the game folder.
3. Choose **DirectX 10/11/12**.
4. On the page of effect packages, tick at least **Standard effects**: Lightwarden's effects need its `ReShade.fxh`. The other packages aren't needed but it's up to you.
5. On the add-ons page, the rest is up to you, but do not tick ReShade Effect Shader Toggler (REST): having both it and Lightwarden will crash your game/conflict.

<!-- Screenshot: the ReShade installer -->

## 3. Download Lightwarden and copy its ReShade files

On the GitHub page, look under **Releases** on the right-hand side and open the latest one. Download `Lightwarden-<version>.zip`. Not `latest.zip`: that's the plugin, which Dalamud installs for you in step 6.

Open the zip and copy everything inside its `game folder` into your game folder (the one with `ffxiv_dx11.exe`), letting it merge with what's there:

- `Lightwarden.addon64` goes next to `ffxiv_dx11.exe`.
- Lightwarden's effects (`Lightwarden_*.fx`) go into `reshade-shaders\Shaders`.
- Its LUT and lens dirt textures (`Lightwarden_LUT.png`, `Lightwarden_LensDirt.png`) go into `reshade-shaders\Textures`.
- The `Lightwarden-FSR` folder (AMD's FSR files) goes next to `ffxiv_dx11.exe` too. It's only used if you pick AMD FSR.

<!-- Screenshot: where each file goes -->

## 4. The first start, and ReShade's depth setting

Start the game with XIVLauncher, and always through it from now on. ReShade shows a banner at the top.

The first start takes longer while the shaders compile: Lightwarden compiles its shaders and ReShade compiles its effects. If the screen goes black or seems to hang, that's normal. (If it takes something like an hour, that's not normal.) Lightwarden starts compiling them in the background from the title screen on, so waiting at the title screen for a minute or two helps. It keeps them in a cache in %LOCALAPPDATA%\Lightwarden, so later starts are quicker, but each start will still take a while versus vanilla. After an update, only shaders that changed compile again.

Once you're in, open ReShade's overlay with the Home key (or whatever you've set it as). You can skip its tutorial, and you don't need to tick any effects: Lightwarden does that itself in step 7.

**Needed for the depth of field:** Dawntrail stores its depth in reverse.

- a. Make sure **Performance Mode**, at the bottom of the ReShade Home tab, is off. The button in the next step only shows when it is.
- b. Click **Edit global preprocessor definitions**, the blue bar between the effect list and the effect settings.
- c. Set `RESHADE_DEPTH_INPUT_IS_REVERSED` to `1`. If it isn't in the list, click **+**, paste the name in and set it to `1`.
- d. Click outside the box to close it. ReShade compiles its effects again, which takes a moment.

`RESHADE_DEPTH_INPUT_IS_UPSIDE_DOWN` and `RESHADE_DEPTH_INPUT_IS_LOGARITHMIC` stay at `0`.

Also leave **Generic Depth** on in ReShade's **Add-ons** tab (it is by default). Lightwarden builds on it (its depth of field and the soft hair edges in the depth use it). **Effect Runtime Sync** doesn't matter either way.

That's it for ReShade.

## 5. Change the game's graphics settings

Open System Configuration, and in the graphics settings change these:

- **Real-Time Reflections: on.** Lightwarden's water mirror needs it.
- **Shadow Softening: Weak or Strong.** Avoid Strongest, FFXIV for some reason uses a lower resolution shadow map at this setting: Lightwarden doesn't replace the game's shadows at that setting, so stuff like soft sun shadows, light shafts, and haze in fog won't work.
- **Ambient Occlusion: GTAO.** Lightwarden replaces the game's GTAO with its own visibility-bitmask AO, but there's a slider to mix some of the game's GTAO back in for certain scenes. (Mixing two AO passes usually over-darkens crevices, so leave it at 0 unless a specific scene really calls for it.)
- **Depth of Field: on.** Don't worry, the depth of field won't be doubled. Lightwarden needs the game's own depth of field switched on so it can read its focus and FoV values.
- **Graphics Upscaling: NVIDIA DLSS, with Enable dynamic resolution on** (NVIDIA RTX cards, optional): only if you want Lightwarden's **Render size** (step 8). The game only draws at a smaller size with its dynamic resolution on. After setting it to DLSS, control from within the Lightwarden plugin window.
- **Graphics Upscaling: AMD FSR, with Anti-aliasing at TSCMAA + Camera Jitter** (any card, optional; FSR 4 requires RX 6000 and above): only if you want Lightwarden's AMD FSR. After setting it to FSR, control from within the Lightwarden plugin window.

<!-- Screenshot: the graphics settings -->

## 6. Install the Dalamud plugin

1. Open Dalamud's settings (hover over the Dalamud icon at the top left of the screen and click **Dalamud Settings**, or type `/xlsettings`) and go to **Experimental**.
2. Paste Lightwarden's repository URL below, under custom plugin repositories, and make sure its box is ticked. Paste the link below, and make sure to hit the **+** icon to have it added.:
```
https://raw.githubusercontent.com/hbyunjoe/FFXIV-Lightwarden/main/repo.json
```
3. Scroll down in the same settings, set **ReShade handling** to **ReShade Addon (reshade_overlay)**. Dalamud then draws its windows (Lightwarden's included) after ReShade's effects, so the depth of field and the other effects never blur or tint them. Then save.
4. Open the plugin installer (the Dalamud icon again, then **Plugin Installer**, or `/xlplugins`), search for **Lightwarden** and install it.


<!-- Screenshot: the custom repository setting -->

## 7. Open Lightwarden, and put its effects in order

Once in-game, type `/lightwarden` (or `/lw`, if no other plugin has taken it) in the chat box. The first time, it loads the shipped look (**Default**, my own settings, along with my per-zone light edits: the floating lights I dimmed or turned off, and a few zones' own sun, moon and ambient light) and switches its effects on in ReShade by itself. It saves them through ReShade's Auto Save (on unless you turned it off; if you did, save your preset with the button that is at the bottom of each page [only appears after an edit]).

While the Reshade effects should turn on automatically on first start, sometimes you may have to reload the Default (Shipped) preset for it to take effect. If they don't load at all for any reason, you may have to manually tick them on, here's the order:

**Putting them in order:** the first five above are drawn inside the game's own lighting, so where they sit in ReShade's list doesn't matter. The other six follow ReShade's list, which starts out alphabetical. In ReShade's Home tab, drag them into this order, top to bottom:

1. Lightwarden DoF
2. Lightwarden Motion Blur
3. Lightwarden Lens Flare
4. Lightwarden Lens
5. Lightwarden Grade
6. Lightwarden Finish (keep it last)

Leave the rest of Lightwarden's entries off: Lightwarden Bloom (pre-tonemap), the versions without "(pre-tonemap)" and Lightwarden Grade Scopes. A plain version ticked as well as its "(pre-tonemap)" twin gives you that effect twice.

Any third-party effects can sit in between, but keep anything that changes colour before Lightwarden Grade. And because anything in Lightwarden's Picture tab works before the tonemapper, I'd recommend using those controls anyway. Think of it as working with the RAW or ProRes files versus .jpg.

**If you use Upscaling:** Restart the game once since LW needs to probe for swaps. You only need to do this the first time.

## 8. Set your quality (or tinker away)

Lightwarden's window opens on the **Simple** tab:

- **Overall quality:** Low to Ultra. Ultra is the look as I made it; each level down turns off options and runs faster. There's a row for each part (reflections, water, GI, shadows, fog, clouds and so on) if you'd rather choose what you pay for.
- **Render size:** the size the game draws at before DLSS makes the full picture, which is the largest lever on speed. Needs an NVIDIA RTX card, NVIDIA DLSS with dynamic resolution in the game's settings (step 5), and one restart after the first start (step 7).
- **Picture style:** a different grade on the finished picture, without touching anything else.

Or deep dive if you want: the other tabs give almost every feature its own switch (untick **Show all settings** to keep only the simple page). [FEATURES.md](FEATURES.md) goes through them all (mostly).

Presets are small files in `%AppData%\XIVLauncher\pluginConfigs\Lightwarden\presets`, and the Presets page can export and import them for sharing. Loading one changes the look and leaves your quality levels as you set them.

## Updating

- **The add-on:** close the game first, then replace `Lightwarden.addon64`. It's in use while the game runs and cannot be reloaded by clicking Reload in ReShade.
- **The effects:** the `.fx` files and the LUT and lens dirt textures can be replaced any time; reload ReShade's effects afterwards by clicking the Reload button at the bottom.
- **The plugin:** updates through Dalamud like any other plugin.

## Uninstalling

Shouldst thou wish to return to the vanilla light of the crystal:

1. Remove the plugin in Dalamud's plugin installer.
2. With the game closed, delete Lightwarden.addon64 from the game folder and the %LOCALAPPDATA%\Lightwarden folder (the shader cache). Also delete any other files in the game folder starting with Lightwarden- (Lightwarden-backbuffer.txt, Lightwarden-dlss-probe.txt, Lightwarden-hex-textures.txt, any Lightwarden-*-errors.txt, and from versions before 1.205.4, the Lightwarden-shader-cache folder and Lightwarden-shader-cache.bin).
3. Delete the `Lightwarden_*.fx` files from `reshade-shaders\Shaders`, and `Lightwarden_LUT.png` and `Lightwarden_LensDirt.png` from `reshade-shaders\Textures`.
4. Optionally, delete your settings and presets in `%AppData%\XIVLauncher\pluginConfigs\Lightwarden`.

## If something goes wrong (WHERE ARE THE HEALS!?)

- **The depth of field blurs the wrong things (or everything):** check that `RESHADE_DEPTH_INPUT_IS_REVERSED` is `1` and that Generic Depth is on in ReShade's Add-ons tab, as in step 4.
- **Black screen or hang on launch or zone load:** everyone's favorite shaders compiling! This is normal on the first launch, or after an update, and hitches will also happen after newly loading into a zone while Lightwarden bakes its lamps and scenery. Give it a minute.
- **The game won't start:** close it, then rename or remove `Lightwarden.addon64` and start again. If the game starts, the add-on was the cause.
- **The game freezes when you open Lightwarden's window** (usually on top of an older ReShade setup): update to 1.208.0 or later, and remove `ReshadeEffectShaderToggler.addon64` (REST) from the game folder.
- **Nothing seems to change:** open ReShade's overlay; its **Add-ons** tab should list Lightwarden. If it doesn't, check that `Lightwarden.addon64` is next to `ffxiv_dx11.exe` and that ReShade is the full add-on version.
- **Lightwarden's effects aren't ticked in ReShade** (after reinstalling ReShade or starting a new ReShade preset): click **Back to the shipped look** on the simple page. It sets them in ReShade again.
- **Some effects are missing:** check the graphics settings in step 5.
- **Render size does nothing:** check NVIDIA DLSS and its dynamic resolution in step 5, and restart the game once after the first start.
- **Dalamud's windows are blurred by the depth of field, or tinted by the effects:** set Dalamud's ReShade handling to ReShade Addon (reshade_overlay), as in step 6.
- ReShade writes `ReShade.log` next to `ffxiv_dx11.exe`, and Lightwarden's add-on writes its own lines there.

As the README says, support may be limited, so this is mostly a guide to helping yourself.

## Optional: HDR output

HDR will not work if you are in exclusive fullscreen, change to borderless windowed.
HDR output is built into Lightwarden's add-on, so nothing else is needed:

1. Turn on HDR in Windows, and turn off RTX HDR and Windows Auto HDR for the game.
2. Make sure Lightwarden Tonemap is ticked in ReShade (it is on by default).
3. On the simple page, under **Screen**, open **HDR output**, tick **HDR output** and the box that lets Lightwarden show HDR itself, then restart the game.
4. Set **Peak** to the brightest your screen shows (if you're unsure, Windows HDR Calibration tool roughly shows this) and **Paper white** to taste.

The line under the sliders says whether it's on. The game's UI and Dalamud's windows keep to the UI brightness you set there.
