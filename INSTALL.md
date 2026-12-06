# Installing Lightwarden

[← Back to the README](README.md)

How fortuitous, thou hast decided to venture into the great tome of installation.

This guide assumes a clean install of FFXIV. If you're installing on top of an existing setup (other ReShade presets, other mods, whatever you have), please use your best judgement, and check [conflicts](#conflicts) first.

## Before you start

- Check the [requirements](README.md#requirements).
- Remove anything listed under [conflicts](#conflicts), such as REST, KeepUI, BetterShadows or GShade.

## Conflicts

- REST and KeepUI may conflict with what Lightwarden already does. Disable/delete them before installing.
- BetterShadows conflicts with Lightwarden, so disable/delete it before installing.
- GShade isn't tested or supported. Leave it in the Seventh Umbral Era. Lightwarden was made with ReShade 6.8.0 with full add-on support.
- Mods that replace the game's shader files (some skin, hair and body mods) might prevent Lightwarden's features from working on said mods. "Regular" texture and model mods should be fine.
- Other HDR, tonemap or upscaler mods that take over the same parts of the frame (such as RenoDX) conflict.
- ReShade effects that do their own lighting from depth (GI, AO, bloom, DoF) will double up with Lightwarden's. Turn them off.
- Title screen mods that swap in a different zone as the background (such as Title Edit) make Lightwarden set up a new scene each time it changes, so expect a freeze or hitch on every change or broken shaders. Just turn them off if the shader compilation hitches bother you.

## 1. Install the game and XIVLauncher

1. Install the game as usual.
2. Install [XIVLauncher](https://goatcorp.github.io/), which comes with Dalamud, and log in through it once so Dalamud sets itself up.

<!-- Screenshot: XIVLauncher -->

## 2. Install ReShade with add-on support

1. Download ReShade **with full add-on support** from [reshade.me](https://reshade.me). Lightwarden is tested with ReShade 6.8.
2. Run the installer and pick `ffxiv_dx11.exe` in the game folder.
3. Choose **DirectX 10/11/12**.
4. On the page of effect packages, tick at least **Standard effects**: Lightwarden's effects need its `ReShade.fxh`. The other packages aren't needed but it's up to you.

The first time the game starts with ReShade, ReShade may show a warning about using it in online games. That's ReShade's own standard warning.

<!-- Screenshot: the ReShade installer -->

## 3. Copy Lightwarden's ReShade files

With the game closed, open the release's zip and copy everything inside its `game folder` into your game folder (the one with `ffxiv_dx11.exe`), letting it merge with what's there:

- `Lightwarden.addon64` goes next to `ffxiv_dx11.exe`.
- Lightwarden's effects (`Lightwarden_*.fx`) go into `reshade-shaders\Shaders`.
- Its LUT and lens dirt textures (`Lightwarden_LUT.png`, `Lightwarden_LensDirt.png`) go into `reshade-shaders\Textures`.

<!-- Screenshot: where each file goes -->

## 4. Change the game's graphics settings

Start the game, open System Configuration, and in the graphics settings change these:

- **Shadow Softening: Weak or Strong.** Avoid Strongest, FFXIV for some reason uses a lower resolution shadow map at this setting: Lightwarden doesn't replace the game's shadows at that setting, so stuff like soft sun shadows, light shafts, and haze in its fog won't work.
- **Ambient Occlusion: GTAO.** Lightwarden replaces the game's GTAO with its own visibility-bitmask AO, which is better, but there's a slider to mix some of the game's GTAO back in for certain scenes. (Mixing two AO passes usually over-darkens crevices, so leave it at 0 unless a specific scene really calls for it.)
- **Depth of Field: on.** Don't worry, the depth of field won't be doubled. Lightwarden needs the game's own depth of field switched on so it can read its focus and FoV values.
- **Real-Time Reflections: on.** Lightwarden's water mirror needs it.

<!-- Screenshot: the graphics settings -->

## 5. Install the Dalamud plugin

1. Open Dalamud's settings with `/xlsettings`, go to **Experimental**, add Lightwarden's repository URL under custom plugin repositories, and save. Use the repository link given with the release (it ends in `.json`), not this page's address.
2. Open the plugin installer with `/xlplugins`, search for **Lightwarden** and install+enable it.
3. Back in Dalamud's settings, set its **ReShade handling** to **ReShade Addon (reshade_overlay)**. Dalamud then draws its windows (Lightwarden's included) after ReShade's effects, so the depth of field and the other effects never blur or tint them.

```
https://raw.githubusercontent.com/hbyunjoe/FFXIV-Lightwarden/main/repo.json
```
<!-- Screenshot: the custom repository setting -->

## 6. Restart the game

ReShade only loads add-ons when the game starts, so restart once after installing. The first start after installing takes longer while the shaders compile: go make a cup of tea, check your retainers, or contemplate the vastness of the cosmos. Don't panic. Lightwarden starts compiling them in the background from the title screen on, so waiting at the title screen for half a minute helps. It keeps them in a cache in %LOCALAPPDATA%\Lightwarden, so later starts are quicker, but each start will still take a while versus vanilla. After an update, only the shaders that changed compile again, in the background from the title screen on, so a feature may take a moment to switch on the first time.

## 7. Enable the ReShade effects and put them in order

**Enabling them:** you don't need to tick anything yourself. The first time you open Lightwarden with `/lw`, it loads its
shipped look and switches its effects on in ReShade. It saves them through ReShade's Auto Save (on unless you turned it
off; if you did, save your preset in ReShade afterwards).

These should be ticked:

- Lightwarden Light
- Lightwarden Convolution Bloom (pre-tonemap)
- Lightwarden Diffusion (pre-tonemap)
- Lightwarden Halation (pre-tonemap)
- Lightwarden Tonemap
- Lightwarden DoF, Motion Blur, Lens Flare, Lens, Grade and Finish

Leave the rest of Lightwarden's entries off: Lightwarden Bloom (pre-tonemap), the versions without "(pre-tonemap)" and
Lightwarden Grade Scopes. A plain version ticked as well as its "(pre-tonemap)" twin gives you that effect twice.

**Putting them in order:** the first five above are drawn inside the game's own lighting, so where they sit in ReShade's
list doesn't matter. The other six follow ReShade's list. In ReShade's Home tab, drag them into this order, top to bottom:

1. Lightwarden DoF
2. Lightwarden Motion Blur
3. Lightwarden Lens Flare
4. Lightwarden Lens
5. Lightwarden Grade
6. Lightwarden Finish (keep it last)

Any third-party effects can sit in between, but keep anything that changes colour before Lightwarden Grade.

**Needed for the depth of field:** Dawntrail stores its depth in reverse. Open ReShade's overlay with the Home key (or whatever you've set it as), then:

- a. Make sure **Performance Mode**, at the bottom of the tab, is off. The button in the next step only shows when it is.
- b. Click **Edit global preprocessor definitions**, blue bar between the effect list and the effect settings.
- c. Set `RESHADE_DEPTH_INPUT_IS_REVERSED` to `1`. If it isn't in the list, click **+**, paste the name in and set it to `1`.
- d. Click outside the box to close it. ReShade compiles its effects again, which takes a moment.

`RESHADE_DEPTH_INPUT_IS_UPSIDE_DOWN` and `RESHADE_DEPTH_INPUT_IS_LOGARITHMIC` stay at `0`.

Also check ReShade's **Add-ons** tab: **Generic Depth** must stay **on**. Lightwarden builds on it (its depth of field and the soft hair edges in the depth use it). **Effect Runtime Sync** doesn't matter either way.

## 8. Set your quality (or tinker away)

Open Lightwarden's window with `/lw` (or `/lightwarden`). The first time, it loads the shipped look (**Default**, my own settings, along with my per-zone light edits: the floating lights I dimmed or turned off, and a few zones' own sun, moon and ambient light) by itself and opens on one simple page:

- **Overall quality:** Low to Ultra. Ultra is the look as I made it; each level down turns off options and runs faster. There's a row for each part (reflections, water, GI, shadows, fog, clouds and so on) if you'd rather choose what you pay for.
- **Render size:** the size the game draws at before DLSS makes the full picture, which is the largest lever on speed. Needs an NVIDIA RTX card and NVIDIA DLSS picked in the game's Graphics Upscaling setting.
- **Picture style:** a different grade on the finished picture, without touching anything else.

Or deep dive if you want: tick **Show all settings** and almost every feature has its own switch. [FEATURES.md](FEATURES.md) goes through them all (mostly).

Presets are small files in `%AppData%\XIVLauncher\pluginConfigs\Lightwarden\presets`, and the Presets page can export and import them for sharing. Loading one changes the look and leaves your quality levels as you set them.

## Updating

- **The add-on:** close the game first, then replace `Lightwarden.addon64`. It's in use while the game runs and cannot be reloaded by clicking Reload in ReShade.
- **The effects:** the `.fx` files and the LUT texture can be replaced any time; reload ReShade's effects afterwards by clicking the Reload button at the bottom.
- **The plugin:** updates through Dalamud like any other plugin.

## Uninstalling

Shouldst thou wish to return to the vanilla light of the crystal:

1. Remove the plugin in Dalamud's plugin installer.
2. With the game closed, delete Lightwarden.addon64 from the game folder and the %LOCALAPPDATA%\Lightwarden folder (the shader cache). Also delete any other files in the game folder starting with Lightwarden- (Lightwarden-backbuffer.txt, Lightwarden-dlss-probe.txt, Lightwarden-hex-textures.txt, any Lightwarden-*-errors.txt, and from versions before 1.205.4, the Lightwarden-shader-cache folder and Lightwarden-shader-cache.bin).
3. Delete the `Lightwarden_*.fx` files from `reshade-shaders\Shaders`, and `Lightwarden_LUT.png` and `Lightwarden_LensDirt.png` from `reshade-shaders\Textures`.
4. Optionally, delete your settings and presets in `%AppData%\XIVLauncher\pluginConfigs\Lightwarden`.

## If something goes wrong (WHERE ARE THE HEALS!?)

- **The depth of field blurs the wrong things (or everything):** check that `RESHADE_DEPTH_INPUT_IS_REVERSED` is `1` and that Generic Depth is on in ReShade's Add-ons tab, as in step 7.
- **Black screen or hang on launch or zone load:** everyone's favorite shaders compiling! This is normal on the first launch, or after an update, and hitches will also happen after newly loading into a zone while Lightwarden bakes its lamps and scenery. Give it a minute.
- **The game won't start:** close it, then rename or remove `Lightwarden.addon64` and start again. If the game starts, the add-on was the cause.
- **Nothing seems to change:** open ReShade's overlay; its **Add-ons** tab should list Lightwarden. If it doesn't, check that `Lightwarden.addon64` is next to `ffxiv_dx11.exe` and that ReShade is the full add-on version.
- **Some effects are missing:** check the graphics settings in step 4.
- **Dalamud's windows are blurred by the depth of field, or tinted by the effects:** set Dalamud's ReShade handling to ReShade Addon (reshade_overlay), as in step 5.
- ReShade writes `ReShade.log` next to `ffxiv_dx11.exe`, and Lightwarden's add-on writes its own lines there.

As the README says, support is limited, so this is mostly a guide to helping yourself.

## Optional: HDR output

HDR output is built into Lightwarden's add-on, so nothing else is needed:

1. Turn on HDR in Windows, and turn off RTX HDR and Auto HDR for the game.
2. Make sure Lightwarden Tonemap is ticked in ReShade (it is on by default).
3. On the simple page, under **Screen**, open **HDR output**, tick **HDR output** and the box that lets Lightwarden show HDR itself, then restart the game.
4. Set **Peak** to the brightest your screen shows (if you're unsure, Windows HDR Calibration tool may show this) and **Paper white** to taste.

The line under the sliders says whether it's on. The game's UI and Dalamud's windows keep to the UI brightness you set there.
