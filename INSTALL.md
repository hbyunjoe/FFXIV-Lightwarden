# Installing Lightwarden

[← Back to the README](README.md)

How fortuitous, thou hast decided to venture into the great tome of installation.

This guide assumes a clean install of FFXIV. If you're installing on top of an existing setup (other ReShade presets, other mods, whatever you have), please use your best judgement, and check [conflicts](README.md#conflicts) first.

## Before you start

- Check the [requirements](README.md#requirements).
- Remove anything listed under [conflicts](README.md#conflicts), such as REST, KeepUI, BetterShadows or GShade.

## 1. Install the game and XIVLauncher

1. Install the game as usual.
2. Install [XIVLauncher](https://goatcorp.github.io/), which comes with Dalamud, and log in through it once so Dalamud sets itself up.

<!-- Screenshot: XIVLauncher -->

## 2. Install ReShade with add-on support

1. Download ReShade **with full add-on support** from [reshade.me](https://reshade.me). Lightwarden is tested with ReShade 6.8.
2. Run the installer and pick `ffxiv_dx11.exe` in the game folder.
3. Choose **DirectX 10/11/12**.
4. On the page of effect packages, tick only **Standard effects**: Lightwarden's effects need its `ReShade.fxh`. The other packages aren't needed.

The first time the game starts with ReShade, ReShade may show a warning about using it in online games. That's ReShade's own standard warning.

<!-- Screenshot: the ReShade installer -->

## 3. Copy Lightwarden's ReShade files

With the game closed, open the release's zip and copy everything inside its `game folder` into your game folder (the one with `ffxiv_dx11.exe`), letting it merge with what's there:

- `Lightwarden.addon64` goes next to `ffxiv_dx11.exe`.
- Lightwarden's effects (`Lightwarden_*.fx`) go into `reshade-shaders\Shaders`.
- Its LUT texture (`Lightwarden_LUT.png`) goes into `reshade-shaders\Textures`.

<!-- Screenshot: where each file goes -->

## 4. Change the game's graphics settings

Start the game, open System Configuration, and in the graphics settings change these:

- **Shadow Softening: Weak or Strong.** Avoid Strongest, FFXIV for some reason uses a lower resolution shadow map at this setting: Lightwarden doesn't replace the game's shadows at that setting, so stuff like soft sun shadows, light shafts, and haze in its fog won't work.
- **Ambient Occlusion: GTAO.** Lightwarden replaces the game's GTAO with its own visibility-bitmask AO, which is better, but there's a slider to mix some of the game's GTAO back in for certain scenes. (Mixing two AO passes usually over-darkens crevices, so leave it at 0 unless a specific scene really calls for it.)
- **Depth of Field: on.** Don't worry, the depth of field won't be doubled. Lightwarden needs the game's own depth of field switched on so it can read its focus and FoV values.
- **Real-Time Reflections: on.** Lightwarden's water mirror needs it.

Lightwarden's look is tuned for native resolution (DLAA).

<!-- Screenshot: the graphics settings -->

## 5. Install the Dalamud plugin

1. Open Dalamud's settings with `/xlsettings`, go to **Experimental**, add Lightwarden's repository URL under custom plugin repositories, and save. Use the repository link given with the release (it ends in `.json`), not this page's address.
2. Open the plugin installer with `/xlplugins`, search for **Lightwarden** and install+enable it.

<!-- The repository URL goes here once there's a release -->
<!-- Screenshot: the custom repository setting -->

## 6. Restart the game

ReShade only loads add-ons when the game starts, so restart once after installing. The first start after installing takes longer while the shaders compile: go make a cup of tea, check your retainers, or contemplate the vastness of the cosmos. Don't panic. Lightwarden keeps them in a cache next to the game, so later starts are quicker, but each start will still take a while versus vanilla.

## 7. Pick a preset (or tinker away)

Open Lightwarden's window with `/lightwarden` (or `/lw`) and choose a preset from the dropdown at the top: **Default**, or **Lighter** if your frame rate needs it. Or deep dive if you want: almost every feature has its own switch.

Presets are small files in `%AppData%\XIVLauncher\pluginConfigs\Lightwarden\presets`, and the Presets page can export and import them for sharing.

## Updating

- **The add-on:** close the game first, then replace `Lightwarden.addon64`. It's in use while the game runs.
- **The effects:** the `.fx` files and the LUT texture can be replaced any time; reload ReShade's effects afterwards by clicking the Reload button at the bottom.
- **The plugin:** updates through Dalamud like any other plugin.

## Uninstalling

Shouldst thou wish to return to the vanilla light of Hydaelyn:

1. Remove the plugin in Dalamud's plugin installer.
2. With the game closed, delete these from the game folder: `Lightwarden.addon64`, the `Lightwarden-shader-cache` folder, and any other files starting with `Lightwarden-` (`Lightwarden-shader-cache.bin`, `Lightwarden-backbuffer.txt`, `Lightwarden-hex-textures.txt`, and any `Lightwarden-*-errors.txt`).
3. Delete the `Lightwarden_*.fx` files from `reshade-shaders\Shaders`, and `Lightwarden_LUT.png` from `reshade-shaders\Textures`.
4. Optionally, delete your settings and presets in `%AppData%\XIVLauncher\pluginConfigs\Lightwarden`.

## If something goes wrong

- **Black screen or hang on launch or zone load:** normal on the first launch, or after an update, while the shaders compile, and for a moment after loading into a zone while Lightwarden bakes its lamps and scenery. Give it a minute before force-closing.
- **The game won't start:** close it, then rename or remove `Lightwarden.addon64` and start again. If the game starts, the add-on was the cause.
- **Nothing seems to change:** open ReShade's overlay; its **Add-ons** tab should list Lightwarden. If it doesn't, check that `Lightwarden.addon64` is next to `ffxiv_dx11.exe` and that ReShade is the full add-on version.
- **Some effects are missing:** check the graphics settings in step 4.
- ReShade writes `ReShade.log` next to `ffxiv_dx11.exe`, and Lightwarden's add-on writes its own lines there.

As the README says, support is limited, so this is mostly a guide to helping yourself.

## Optional: HDR output

HDR output is being built into Lightwarden's add-on itself. Until then, it only works through my own OptiScaler build, which isn't published.
