# Installing Lightwarden

[← Back to the README](README.md)

How fortuitous, thou hast decided to venture into the great tome of installation.

Good news: since 2.0.0 there's a lot less of it. You install ReShade and the plugin; the plugin gets everything else itself with one click, and keeps it up to date.

This guide assumes a clean install of FFXIV. If you're installing on top of an existing setup (other ReShade presets, other mods, whatever you have), please use your best judgement.

**Already have Lightwarden 1.208 or older?** You don't need to start over: go to [Updating](#updating).

[Video guide](https://www.youtube.com/watch?v=xdgKnypPvN8) (recorded before 2.0.0: skip the parts where files are copied into the game folder and where the preprocessor definitions are typed in)

## Before you start

- Check the [requirements](README.md#requirements).
- **Already have a ReShade setup you like?** Back up your `ReShade.ini` and your preset(s).
- Look through the conflicts below.

## Conflicts

**Remove or turn off first:**

- **REST** (ReShade Effect Shader Toggler) and **KeepUI:** Lightwarden already does what they do. REST can crash the game together with it.
- **BetterShadows**
- **ReShade effects that do their own lighting from depth** (GI, AO, bloom, DoF): they'd double up with Lightwarden's.
- **Other frame generation** (OptiScaler, Lossless Scaling, your driver's), if you want to use Lightwarden's.

**May get in the way:**

- Other HDR, tonemap or upscaler mods that take over the same parts of the frame (such as RenoDX).
- Mods that replace the game's shader files (some skin, hair and body mods): Lightwarden's features might not work on them. "Regular" texture and model mods should be fine.
- Title screen mods that swap in another zone (such as Title Edit): Lightwarden sets up a new scene each time it changes, so expect a hitch.
- GShade isn't tested or supported. Leave it in the Seventh Umbral Era.

## 1. Install the game and XIVLauncher

You probably already have XIVLauncher. If not:

1. Install the game as usual.
2. Install [XIVLauncher](https://goatcorp.github.io/), which comes with Dalamud, and log in through it once so Dalamud sets itself up. Always start the game through it from now on.

<!-- Screenshot: XIVLauncher -->

## 2. Install ReShade with full add-on support

1. Download ReShade **with full add-on support** from [reshade.me](https://reshade.me), not the regular one. It has to be **6.7.0 or newer**; I build and test with 6.8.0.
2. Run the installer and pick `ffxiv_dx11.exe` in the game folder.
3. Choose **DirectX 10/11/12**.
4. On the page of effect packages you can untick everything: Lightwarden brings what its effects need. Other packages are up to you.
5. On the add-ons page, do **not** tick ReShade Effect Shader Toggler (REST). The rest is up to you.

<!-- Screenshot: the ReShade installer -->

## 3. Start the game

ReShade shows a banner at the top. You can skip its tutorial, and don't tick any effects: Lightwarden does that itself.

Leave **Generic Depth** on in ReShade's **Add-ons** tab (it is by default). Lightwarden builds on it. **Effect Runtime Sync** doesn't matter either way.

## 4. Change the game's graphics settings

In System Configuration > Graphics Settings:

| Setting | Set it to | Why |
|---|---|---|
| Real-Time Reflections | **on** | Lightwarden's water mirror needs it. |
| Shadow Softening | **Weak or Strong** | At Strongest the game uses its lower resolution shadow map, and soft sun shadows, light shafts and haze won't work. |
| Ambient Occlusion | **GTAO** | Lightwarden puts its own AO in its place. |
| Depth of Field | **on** | Lightwarden reads its focus from it. The blur isn't doubled. |
| Screen Mode | **Borderless Windowed** | Only for HDR and frame generation. |

**Want upscaling?** That's also what Ray Reconstruction needs.

- **NVIDIA RTX cards:** set **Graphics Upscaling** to **NVIDIA DLSS**, with **Enable dynamic resolution** on (it might be greyed out, no problem) and the frame rate threshold at **Always**.
- **Any other card:** set **Graphics Upscaling** to **AMD FSR**, with **Anti-aliasing** at **TSCMAA + Camera Jitter**. FSR 3.1 is built in and runs on anything; FSR 4 is for an RX 6000 or newer.

The rest is set in Lightwarden's window.

<!-- Screenshot: the graphics settings -->

## 5. Install the plugin

1. Open Dalamud's settings (`/xlsettings`) and go to **Experimental**.
2. Under custom plugin repositories, paste this and make sure its box is ticked:
```
https://raw.githubusercontent.com/hbyunjoe/FFXIV-Lightwarden/main/repo.json
```
3. Further down on the same page, set **ReShade handling** to **ReShade Addon (reshade_overlay)**. Dalamud then draws its windows after ReShade's effects, so the depth of field never blurs them. Save.
4. Open the plugin installer (`/xlplugins`), search for **Lightwarden** and install it.

<!-- Screenshot: the custom repository setting -->

## 6. Press "Install now"

1. Type `/lw` in the chat box (or `/lightwarden`, if another plugin has taken `/lw`).
2. At the top, press **Install now**. It fetches the ReShade add-on, its ready-made shaders and its effects from the release here on GitHub (about 29 MB), checks every file, and puts them in `%LOCALAPPDATA%\Lightwarden\versions`. Nothing is copied into your game folder.
3. When it says it's ready, **restart the game**.
4. Open `/lw` again. If it says that ReShade reads the depth the wrong way round, press **Set it right**.
5. If the top of the window offers **Get them all**, that's NVIDIA's, AMD's and Intel's own files, for your card only. They're optional: see [below](#get-nvidias-amds-and-intels-files-optional).

<!-- Screenshot: Install now -->

That's it. The first time, it loads the shipped look (**Default**: my own settings, along with my light edits for each zone) and ticks its effects in ReShade by itself. On an RTX card it also picks NVIDIA DLSS at 67% (Quality).

Give the first start a minute. Most shaders come ready-made, but some still have to be compiled for your card.

### If the effects didn't tick themselves

Press **Back to the shipped look** at the foot of the Simple page. If that still doesn't do it, tick these in ReShade's Home tab and drag them into this order:

1. Lightwarden Light
2. Lightwarden Convolution Bloom (pre-tonemap)
3. Lightwarden Diffusion (pre-tonemap)
4. Lightwarden Halation (pre-tonemap)
5. Lightwarden Tonemap
6. Lightwarden DoF
7. Lightwarden Motion Blur
8. Lightwarden Lens Flare
9. Lightwarden Lens
10. Lightwarden Grade
11. Lightwarden Finish

Leave every other Lightwarden entry unticked. If one is in the list twice, the greyed or unticked one is an old copy beside the game.

**Other people's effects** go between Lightwarden DoF and Lightwarden Finish. Anything that changes colour goes above Lightwarden Grade.

## 7. Set your quality (or tinker away)

The window opens on the **Simple** page:

- **Overall quality:** Very Low to Ultra. Ultra is the look as I made it; each level down turns things off and runs faster. There's a row for each part (reflections, water, GI, shadows, fog, clouds and so on) if you'd rather choose what you pay for.
- **Upscaler** and **render size:** NVIDIA DLSS, AMD FSR or the game's own. If the game's own setting doesn't match, a line there says what to change. On a Radeon, Tools > Upscaling has the *FSR version*: FSR 3.1 to begin with, FSR 4 if you pick it.
- **Lightwarden in:** its own quality, or Off, for cities, the open world, duties, PvP, cutscenes and GPose, with a box each for path tracing and ReShade's effects.
- **Choices:** picture style, motion blur, lens flare, foot IK and so on. **If flashing light is a problem for you, tick *Reduced flashes* before you play.**

Want to dive deeper? The other tabs give almost every feature its own switch, and [FEATURES.md](FEATURES.md) goes through them. Each page shows its main options; tick **Show every option** at its foot for the rest, or use the search. Want only the simple page? Untick **Show all settings**.

Want to start from the game's own picture instead? Load the preset **Everything off** (Tools > Presets) and tick what you like on top.

### Path tracing, Ray Reconstruction and frame generation

All off until you switch them on, on the Simple page or the **Path tracing** tab.

- **Path tracing:** Low, Medium, High or Ultra. It needs a card with hardware ray tracing, and a strong one. The first time, its shaders are made for a few minutes while you play.
- **Ray Reconstruction** (RTX cards) needs NVIDIA DLSS as the upscaler.
- **Ray Regeneration** (RX 9000 cards, Windows 11) is AMD's counterpart. It works with any upscaler. I don't have such a card, so tell me how it looks.
- **Frame generation:** NVIDIA's on RTX 40 and 50 cards, AMD's FSR on any card. It needs the game in Borderless Windowed, and NVIDIA's needs *Hardware-accelerated GPU scheduling* on in Windows.

### Get NVIDIA's, AMD's and Intel's files (optional)

These don't come with Lightwarden, but getting them takes one button:

1. Press **Get them all** at the top of Lightwarden's window. It only offers what your card can use. (Pressed *Not now* before? The same button is at the top of **Tools > Upscaling**.)
2. It shows each maker's terms, one after the other. Press **I accept**, or skip that maker.
3. What you accepted is fetched from the makers' own pages on GitHub, checked, and put in `%LOCALAPPDATA%\Lightwarden`. Your game folder isn't touched.
4. **Restart the game once** if NVIDIA's were among them.

That only gets the files. The features stay off until you tick them. If you want just one, tick its feature and press the **Get** button beside it:

| For | Files from | Size | Who can use it | Where to turn it on |
|---|---|---|---|---|
| Ray Reconstruction | NVIDIA | 46 MB | RTX cards, with DLSS as the upscaler | Path tracing tab: turn on path tracing, then tick *Ray Reconstruction* |
| DLSS Frame Generation | NVIDIA | 7 MB | RTX 40 and 50 | Simple page or Path tracing tab: tick *Frame Generation* |
| FSR Frame Generation | AMD | 28 MB | any card | the same box; Tools > Upscaling says who makes the frames |
| FSR 4 | AMD | 55 MB | RX 6000 and newer | Tools > Upscaling: *AMD FSR* as the upscaler, then *FSR version* |
| Ray Regeneration | AMD | 9 MB | RX 9000, Windows 11 | Path tracing tab: turn on path tracing, then tick *Ray Regeneration* |
| Denoise, for path-traced pictures | Intel | 54 MB | any card | Camera tab, under Pictures: with path tracing on, tick *Denoise* |

FSR 3.1 upscaling needs no download. If FSR 4 closes the game, the next start is back on FSR 3.1 by itself.

## Updating

- **From 1.208 or older:** update the plugin in Dalamud, open `/lw`, press **Update now** and restart the game once. Your presets and settings stay. The old copies in your game folder aren't used any more; the window offers to move them into the Recycle Bin, or you can leave them, they do no harm. Then get [NVIDIA's, AMD's and Intel's files](#get-nvidias-amds-and-intels-files-optional) if you want them.
- **From 2.0.0 on:** there's next to nothing to do. Dalamud updates the plugin, the plugin gets the files that go with it, and they're used from the next start of the game. To have it right away, open `/lw`, press **Update now** if it's there, and restart. If a new version breaks two starts in a row, it stays out and the last one that worked comes back.
- **ReShade older than 6.7.0?** Install a newer one over it first, as in step 2. It keeps your settings and presets.

### By hand

If you'd rather copy the files yourself: download `Lightwarden-<version>.zip` from the release (not `latest.zip`, that's the plugin), and with the game closed copy everything inside its `game folder` into yours (the one with `ffxiv_dx11.exe`). ReShade's **Standard effects** package has to be installed for that. You'll have to do it again for each update.

## Uninstalling

Shouldst thou wish to return to the vanilla light of the crystal:

1. In Lightwarden's window, on **Tools > Diagnostics**, press **Back to files beside the game**. Then remove the plugin in Dalamud's plugin installer. (Removing only the plugin isn't enough: ReShade would go on loading Lightwarden's add-on.)
2. With the game closed, delete the `%LOCALAPPDATA%\Lightwarden` folder.
3. If you ever copied files by hand (every version before 2.0.0): delete everything in the game folder that starts with `Lightwarden`, the `Lightwarden_*.fx` files in `reshade-shaders\Shaders`, and `Lightwarden_LUT.png` and `Lightwarden_LensDirt.png` in `reshade-shaders\Textures`.
4. Optionally, delete your settings and presets in `%AppData%\XIVLauncher\pluginConfigs\Lightwarden`.

### If you can't get into the game

1. Close the game and XIVLauncher.
2. Press Win + R, paste `%LOCALAPPDATA%`, press Enter, and delete the `Lightwarden` folder there. ReShade then finds nothing of Lightwarden's and starts without it. (If Windows won't delete it, the game is still running: end `ffxiv_dx11.exe` in the Task Manager.)
3. If there's a `Lightwarden.addon64` in the game folder, beside `ffxiv_dx11.exe`, delete that too.
4. Start the game and remove the plugin in Dalamud's plugin installer. Still can't get in? Right-click XIVLauncher's login button, start without any plugins, and remove it from the title screen.
5. To tidy up, open `ReShade.ini` in the game folder with Notepad and, under `[ADDON]`, delete the part of `LoadFromDllMain=` that names Lightwarden.

If the game still doesn't start after that, it isn't Lightwarden. To leave out ReShade as well, rename `dxgi.dll` in the game folder to `dxgi.dll.off`.

## If something goes wrong (WHERE ARE THE HEALS!?)

**Look at the top of Lightwarden's window first.** It says what's missing, and often has the button that fixes it.

- **The game won't start:** try it a second time: a version that breaks two starts in a row stays out by itself. If that doesn't help, close the game, delete the folders in `%LOCALAPPDATA%\Lightwarden\versions` and start again (and rename `Lightwarden.addon64` in the game folder if there is one). If the game starts then, the add-on was the cause.
- **Black screen or a long hang at the start or in a new zone:** everyone's favorite shaders compiling, or Lightwarden baking the zone's lamps. Normal the first time and after an update. Give it a minute.
- **Nothing seems to change:** ReShade's **Add-ons** tab should list Lightwarden. If it doesn't, check that ReShade is the version with full add-on support.
- **The depth of field blurs the wrong things:** press **Set it right** at the top of the window. By hand: in ReShade's Home tab (Performance Mode off), click **Edit global preprocessor definitions** and set `RESHADE_DEPTH_INPUT_IS_REVERSED` to `1`. Generic Depth has to be on.
- **Lightwarden's effects aren't ticked** (after reinstalling ReShade, or with a new ReShade preset): press **Back to the shipped look** on the Simple page.
- **Some effects are missing:** check the graphics settings in step 4.
- **Path tracing, Ray Reconstruction or frame generation do nothing:** the line under each says why. The most common reasons are files that aren't there yet (**Get them all**) and the one restart they need.
- **An option from a guide or from Discord isn't there:** tick **Show every option** at the foot of that page, or type its name into the search.
- **Render size does nothing:** check the upscaling settings in step 4, and restart the game once.
- **Dalamud's windows are blurred or tinted:** set its ReShade handling as in step 5.
- **The game freezes when you open Lightwarden's window:** remove `ReshadeEffectShaderToggler.addon64` (REST) from the game folder.

**Still stuck?** Tick Tools > ReShade > *Write every detail to ReShade's log*, make it happen again, and send me `ReShade.log` (it's beside `ffxiv_dx11.exe`). Support may be limited, as the README says, but I do read them.

## Optional: HDR output

HDR is built in, so nothing else is needed. It needs the game in Borderless Windowed.

1. Turn on HDR in Windows, and turn off RTX HDR and Auto HDR for the game.
2. On the Simple page, under **Screen**, tick **HDR**, then restart the game.
3. Set **Peak (nits)** to the brightest your screen shows (the Windows HDR Calibration app gives you the number) and **Paper white (nits)** to taste; about 200 is a good start.

The line under the sliders says whether it's on.
