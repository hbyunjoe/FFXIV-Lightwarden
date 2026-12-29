using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Bindings.ImGui;

namespace Lightwarden;

public sealed partial class Plugin
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern nint GetModuleHandleW(string lpModuleName);

    /// <summary>What the worker found (a new one each look, swapped whole).</summary>
    private sealed class InstallLook
    {
        public bool Rest;
        public bool IniThere;
        public string KeepUi = "";
        public bool DofTicked;
        public string DepthWrong = "";
        public int DepthFrom;
        public bool GenericDepthOff;
        public bool EffectsMissing;
        public bool FxhMissing;
        public string AddonWhy = "";
    }

    private const uint DepthRightAddon = 220;
    private InstallLook installLook = new();
    private long installLookAt;
    private int installLookBusy;
    private bool installLookLogged, installWarnFailed, addonRanSeen;
    private readonly long installSince = Environment.TickCount64;
    private long aoQuietSince = -1, gammaSince = -1;
    private long gameSettingsAt;
    private bool gameDofOff, gameReflOff, gameNotDlss, gameNotFsr;

    internal const string HdrFullScreenText = "Lightwarden HDR only works in Borderless Windowed (System Configuration > Display Settings).";
    private volatile bool gameFullScreen;
    private long gameFullScreenAt;
    internal bool GameFullScreen()
    {
        var now = Environment.TickCount64;
        if (now - Interlocked.Read(ref gameFullScreenAt) >= 1000)
        {
            Interlocked.Exchange(ref gameFullScreenAt, now);
            try { gameFullScreen = GameSettings != null && GameSettings.TryGet(Dalamud.Game.Config.SystemConfigOption.ScreenMode, out uint m) && m == 1; }
            catch { gameFullScreen = false; }
        }
        return gameFullScreen;
    }
    private readonly List<string> installLines = new();
    private readonly List<string> installNotes = new();
    private string fxTonemapAt = "", fxhAt = "", fxOwnWas = "";
    private bool homeSpoke;
    private long fxLookedAt;
    private string strayAddon = "";
    private long strayLookedAt;

    private const string NoAddon = "Lightwarden's ReShade add-on isn't running: ";

    private void DrawInstallWarnings()
    {
        if (installWarnFailed) return;
        try { InstallWarningsCore(); }
        catch (Exception ex)
        {
            installWarnFailed = true;
            Log.Warning(ex, "Lightwarden: the warnings at the window's top failed; they're off for this session.");
        }
    }

    private unsafe void InstallWarningsCore()
    {
        var now = Environment.TickCount64;
        var c = config;
        var b = bridge;
        var alive = b != null && b.ShadowStatus != 0;
        var dofLinked = b != null && b.AddonStatus == 3;
        if (alive || (b != null && b.AddonMinor != 0)) addonRanSeen = true;
        var askWhy = !alive && !addonRanSeen && now - installSince >= 15000;

        if (Volatile.Read(ref installLookBusy) == 0 && (installLookAt == 0 || now - installLookAt >= 5000))
        {
            installLookAt = now;
            Volatile.Write(ref installLookBusy, 1);
            var preset = fx.Open && fx.AddonSeen >= FxControls.AddonMinor ? fx.Preset : "";
            var why = askWhy;
            var err = b == null ? bridgeError : "";
            Task.Run(() =>
            {
                try { Volatile.Write(ref installLook, LookAtInstall(preset, why, err)); }
                catch (Exception ex)
                {
                    if (!installLookLogged) { installLookLogged = true; Log.Warning(ex, "Lightwarden: the look at ReShade's files failed."); }
                }
                finally { Volatile.Write(ref installLookBusy, 0); }
            });
        }
        var s = Volatile.Read(ref installLook);

        var inGame = state != "Not logged in" && state != "Loading";
        if (now - gameSettingsAt >= 1000)
        {
            gameSettingsAt = now;
            gameDofOff = gameReflOff = gameNotDlss = gameNotFsr = gameSizeMoves = false;
            if (inGame)
            {
                try
                {
                    var gs = GameSettings;
                    if (gs != null)
                    {
                        gameDofOff = gs.TryGet(Dalamud.Game.Config.SystemConfigOption.DepthOfField_DX11, out uint dof) && dof == 0;
                        gameReflOff = gs.TryGet(Dalamud.Game.Config.SystemConfigOption.ReflectionType_DX11, out uint refl) && refl == 0;
                    }
                }
                catch {   }
                try
                {
                    var gc = FFXIVClientStructs.FFXIV.Client.Graphics.Render.GraphicsConfig.Instance();
                    if (gc != null) gameOnDlss = gc->GraphicsRezoUpscaleType == 2;
                    gameNotDlss = gc != null && gc->GraphicsRezoUpscaleType != 2;
                    gameNotFsr = gc != null && gc->GraphicsRezoUpscaleType == 2;
                    gameSizeMoves = gc != null && gc->GraphicsRezoUpscaleType != 2 && gc->DynamicRezoEnable != 0;
                }
                catch {   }
            }
        }

        var live = b != null && alive && c.Enabled && !GameOwnNow && !SweepRunning && state == "Gameplay";
        if (b == null || !live || !(c.Ao || c.Gi) || (c.Ao && b.AoRuns > 0) || (c.Gi && b.GiRuns > 0)) aoQuietSince = -1;
        else if (aoQuietSince < 0) aoQuietSince = now;
        var gammaNow = b != null && live && c.PostBeforeUi && b.AddonMinor >= 89 && (b.PostStatus & 0xFFu) == 8u;
        if (!gammaNow) gammaSince = -1;
        else if (gammaSince < 0) gammaSince = now;
        var waterCard = b != null && alive && c.Enabled && c.ReflWater && (b.PlanarStatus & (1u << 22)) != 0;

        var lines = installLines;
        lines.Clear();
        var notes = installNotes;
        notes.Clear();
        if (!alive && !addonRanSeen && s.AddonWhy.Length > 0 && !homeSpoke) lines.Add(s.AddonWhy);
        if (c.Enabled && c.HdrOwn && GameFullScreen()) lines.Add(HdrFullScreenText);
        if (s.Rest)
            lines.Add("REST (ReshadeEffectShaderToggler.addon64) is loaded. While it is, Lightwarden steps aside: it doesn't draw ReShade's "
                + "effects before the UI, or its light effects and tonemap. Quit the game and rename or delete that file in the game "
                + "folder. Switching REST off inside another tool, such as XIVRender, can leave it loaded.");
        var home = homeSpoke || c.HomeOn;
        if (s.IniThere && s.EffectsMissing && !dofLinked && !home)
            lines.Add("Lightwarden's ReShade effects aren't installed: Lightwarden_Tonemap.fx isn't in ReShade's effect folders. Copy "
                + "everything inside the release zip's game folder into the game folder (the effects go in reshade-shaders\\Shaders), "
                + "then restart the game.");
        if (s.IniThere && s.FxhMissing && !dofLinked && !home)
            lines.Add("ReShade's Standard effects aren't installed, and Lightwarden's effects need their ReShade.fxh. Run the ReShade "
                + "installer again for ffxiv_dx11.exe and tick Standard effects.");
        if (s.GenericDepthOff)
            lines.Add("ReShade's Generic Depth add-on is unticked. Lightwarden's depth of field and the soft hair edges in the depth need "
                + "it. Tick it in ReShade's Add-ons tab, then restart the game.");
        var depthWrong = s.DepthWrong.Length > 0 && (s.DofTicked || dofLinked);
        var depthHere = depthWrong && fx.Open && fx.AddonSeen >= DepthRightAddon && alive;
        if (depthWrong && !depthHere)
            lines.Add($"ReShade reads the depth the wrong way round (RESHADE_DEPTH_INPUT_IS_REVERSED is {s.DepthWrong}), so the depth of "
                + "field blurs the wrong things. " + s.DepthFrom switch
                {
                    1 => "It's set in your preset: in ReShade's Home tab (Performance Mode off), click Edit global preprocessor definitions, "
                        + "open its Current Preset tab and set it to 1.",
                    2 => "It's set for Lightwarden DoF alone: in ReShade's Home tab, open Preprocessor definitions in Lightwarden DoF's "
                        + "settings and set it to 1.",
                    _ => "In ReShade's Home tab (Performance Mode off), click Edit global preprocessor definitions and set it to 1 (add "
                        + "it if it isn't listed).",
                });
        if (s.KeepUi.Length > 0 && c.Enabled && c.PostBeforeUi && alive)
            lines.Add($"KeepUI is ticked in ReShade ({s.KeepUi}). Lightwarden already keeps ReShade's effects off the UI, and KeepUI "
                + "gets in its way. Untick it in ReShade's Home tab.");
        if (betterShadowsLoaded && c.Enabled)
            lines.Add("BetterShadows is on. It changes the same shadow maps as Lightwarden; while it's loaded, Lightwarden leaves the "
                + "maps' sizes to it, and the two can clash. Turn BetterShadows off in the plugin installer (/xlplugins).");
        if (b != null && alive && c.Enabled && inGame && b.AddonMinor >= RequiredAddonMinor)
        {
            if (aoQuietSince >= 0 && now - aoQuietSince >= 10000)
                lines.Add((c.Ao && c.Gi ? "Lightwarden's AO and GI aren't" : c.Ao ? "Lightwarden's AO isn't" : "Lightwarden's GI isn't")
                    + " running. Set the game's Screen Space Ambient Occlusion to GTAO: Standard or GTAO: Quality (System "
                    + "Configuration > Graphics Settings). If it already is, ReShade.log may say why.");
            if (shadowMaps.StrongestSeen && (c.SoftShadows || c.Fog))
                lines.Add("Shadow Softening is on Strongest, where the game uses a smaller shadow map that Lightwarden doesn't replace: "
                    + "its soft sun shadows, light shafts and haze are off. Set it to Weak or Strong (System Configuration > Graphics "
                    + "Settings).");
            if (gameReflOff && c.ReflWater && !waterCard)
                lines.Add("The game's Real-Time Reflections are off, and Lightwarden's water reflections need them. Turn them on "
                    + "(System Configuration > Graphics Settings).");
            if (gameDofOff && dofLinked)
                lines.Add("The game's depth of field is off, and Lightwarden's depth of field reads its focus from it. Tick Enable "
                    + "depth of field (System Configuration > Graphics Settings > Cinematic Cutscenes).");
            if (gammaSince >= 0 && now - gammaSince >= 3000)
                lines.Add("ReShade's effects are going over the UI: the game's last pass covers the screen and Lightwarden can't draw "
                    + "under it. Set the game's Gamma to 50 and turn off any colour filter (System Configuration).");
            if (gameNotFsr && c.FsrOn)
                notes.Add("AMD FSR is picked in Upscaling, but the game's Graphics Upscaling isn't AMD FSR, so it does nothing. Set it "
                    + "to AMD FSR, with Anti-aliasing at TSCMAA + Camera Jitter (System Configuration > Graphics Settings).");
            else if (gameNotDlss && c.DlssControls && c.DlssSize is >= 33 and <= 100)
                notes.Add("A DLSS render size is picked, but the game's Graphics Upscaling isn't NVIDIA DLSS, so it does nothing. Pick "
                    + "NVIDIA DLSS there (System Configuration > Graphics Settings; it needs an NVIDIA RTX card), or set the render "
                    + "size back to the game's own.");
        }
        if (depthHere)
        {
            WarnText($"ReShade reads the depth the wrong way round (RESHADE_DEPTH_INPUT_IS_REVERSED is {s.DepthWrong}), so the depth of field blurs the wrong things.");
            if (ImGui.SmallButton("Set it right##depthright")) fx.SetDefine(s.DepthFrom switch { 1 => "PRESET", 2 => "Lightwarden_DoF.fx", _ => "GLOBAL" }, "RESHADE_DEPTH_INPUT_IS_REVERSED", "1");
            if (ImGui.IsItemHovered()) Ui.Tip("Sets it to 1 in ReShade" + (s.DepthFrom switch { 1 => ", in your preset", 2 => ", for Lightwarden DoF", _ => ", for every effect: they all read this game's depth that way" }) + ". ReShade makes its effects anew then, which takes a moment.");
        }
        foreach (var line in lines) WarnText(line);
        foreach (var line in notes) NoteText(line);
        if (waterCard && !c.WaterCardNoteHidden)
        {
            WarnText("Your card is an AMD Radeon RX 9000: Lightwarden's water reflections are off on it for now (its driver crashes "
                + "building them), so water keeps the game's own reflections. Everything else works as on any card.");
            if (ImGui.SmallButton("Hide this note##rx9000"))
            {
                c.WaterCardNoteHidden = true;
                SaveConfigNow();
            }
        }
    }

    private InstallLook LookAtInstall(string presetFromAddon, bool askWhy, string bridgeErr)
    {
        var s = new InstallLook();
        var game = GameDir.Folder;
        s.Rest = GetModuleHandleW("ReshadeEffectShaderToggler.addon64") != 0 || GetModuleHandleW("ReshadeEffectShaderToggler.addon") != 0;
        var bas = ReShadeBase(game, game);
        var ini = ReadReShadeIni(Path.Combine(bas, "ReShade.ini"));
        s.IniThere = ini != null;
        if (ini != null)
        {
            s.GenericDepthOff = IniList(ini, "ADDON", "DisabledAddons").Any(e => e == "Generic Depth");
            var presetPath = presetFromAddon;
            if (presetPath.Length == 0) presetPath = IniList(ini, "GENERAL", "PresetPath").FirstOrDefault() ?? "";
            if (presetPath.Length == 0) presetPath = "ReShadePreset.ini";
            Dictionary<string, Dictionary<string, List<string>>>? preset = null;
            try { preset = ReadReShadeIni(FullFrom(bas, presetPath)); }
            catch {   }
            var keep = new List<string>();
            foreach (var t in IniList(preset, "", "Techniques"))
            {
                var at = t.IndexOf('@');
                var name = (at >= 0 ? t[..at] : t).Trim();
                if (name.Contains("KeepUI", StringComparison.OrdinalIgnoreCase) || name.Contains("RestoreUI", StringComparison.OrdinalIgnoreCase))
                    keep.Add(name);
                if (name == "Lightwarden_DoF") s.DofTicked = true;
            }
            s.KeepUi = string.Join(", ", keep);
            var now = Environment.TickCount64;
            if (fxOwnWas != FxDefaults.Own) { fxOwnWas = FxDefaults.Own; fxTonemapAt = fxhAt = ""; fxLookedAt = 0; }
            if ((fxTonemapAt.Length == 0 || fxhAt.Length == 0) && (fxLookedAt == 0 || now - fxLookedAt >= 15000))
            {
                fxLookedAt = now;
                var paths = EffectFolders(bas, ini);
                if (fxTonemapAt.Length == 0) fxTonemapAt = FindInEffectFolders(paths, "Lightwarden_Tonemap.fx");
                if (fxhAt.Length == 0 && fxTonemapAt.Length > 0)
                {
                    foreach (var n in new[] { "Lightwarden_ReShade.fxh", "ReShade.fxh" })
                    {
                        var beside = Path.Combine(Path.GetDirectoryName(fxTonemapAt) ?? "", n);
                        if (fxhAt.Length == 0 && File.Exists(beside)) fxhAt = beside;
                    }
                }
                if (fxhAt.Length == 0) fxhAt = FindInEffectFolders(paths, "ReShade.fxh");
            }
            s.EffectsMissing = fxTonemapAt.Length == 0;
            s.FxhMissing = fxhAt.Length == 0;
            const string Rev = "RESHADE_DEPTH_INPUT_IS_REVERSED";
            var rev = DefineIn(IniList(preset, "Lightwarden_DoF.fx", "PreprocessorDefinitions"), Rev);
            var from = 2;
            if (rev == null) { rev = DefineIn(IniList(preset, "", "PreprocessorDefinitions"), Rev); from = 1; }
            if (rev == null) { rev = DefineIn(IniList(ini, "GENERAL", "PreprocessorDefinitions"), Rev); from = 0; }
            if (rev == null) { rev = FxhDefault(fxhAt, Rev); from = 3; }
            if (rev != null && rev.Length > 0 && int.TryParse(rev, out var rv) && rv == 0) { s.DepthWrong = rev; s.DepthFrom = from; }
        }
        if (askWhy)
        {
            try { s.AddonWhy = WhyNoAddon(bridgeErr); }
            catch (Exception ex)
            {
                if (!installLookLogged) { installLookLogged = true; Log.Warning(ex, "Lightwarden: the look at why the add-on isn't running failed."); }
                s.AddonWhy = NoAddon + "check that ReShade with full add-on support is installed for ffxiv_dx11.exe and that "
                    + "Lightwarden.addon64 is next to it, then restart the game.";
            }
        }
        return s;
    }

    private string WhyNoAddon(string bridgeErr)
    {
        string? lwModule = null, reshadeAt = null, proxyAt = null;
        var gshade = false;
        var winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        DateTime started;
        using (var proc = Process.GetCurrentProcess())
        {
            started = proc.StartTime.ToUniversalTime();
            foreach (ProcessModule m in proc.Modules)
            {
                string path;
                try { path = m.FileName ?? ""; }
                catch { continue; }
                if (path.Length == 0) continue;
                var name = Path.GetFileName(path);
                if (name.StartsWith("Lightwarden", StringComparison.OrdinalIgnoreCase)
                    && (name.EndsWith(".addon64", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".addon", StringComparison.OrdinalIgnoreCase)))
                    lwModule = path;
                if (winDir.Length > 0 && path.StartsWith(winDir, StringComparison.OrdinalIgnoreCase)) continue;
                if (!name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase) && !name.EndsWith(".asi", StringComparison.OrdinalIgnoreCase)) continue;
                var tag = "";
                try
                {
                    var vi = FileVersionInfo.GetVersionInfo(path);
                    tag = (vi.ProductName ?? "") + "|" + (vi.FileDescription ?? "") + "|" + (vi.InternalName ?? "");
                }
                catch {   }
                if (tag.Contains("GShade", StringComparison.OrdinalIgnoreCase)) gshade = true;
                else if (tag.Contains("ReShade", StringComparison.OrdinalIgnoreCase)) reshadeAt ??= path;
                else if (name.Equals("dxgi.dll", StringComparison.OrdinalIgnoreCase) || name.Equals("d3d11.dll", StringComparison.OrdinalIgnoreCase))
                    proxyAt ??= path;
            }
        }
        if (lwModule != null)
            return "Lightwarden's ReShade add-on is loaded but hasn't started"
                + (bridgeErr.Length > 0 ? " (the plugin's shared memory: " + bridgeErr + ")" : "")
                + ". Restart the game; if it stays like this, ReShade.log may say why.";
        if (gshade)
            return NoAddon + "GShade is running, and Lightwarden needs ReShade with full add-on support instead. Uninstall GShade, then "
                + "install ReShade with full add-on support (reshade.me) for ffxiv_dx11.exe.";
        reshadeAt ??= proxyAt;
        if (reshadeAt == null)
            return NoAddon + "ReShade isn't running in the game. Install ReShade with full add-on support (reshade.me) for "
                + "ffxiv_dx11.exe, DirectX 10/11/12, then restart the game.";
        var game = GameDir.Folder;
        var bas = ReShadeBase(game, Path.GetDirectoryName(reshadeAt) ?? game);
        var ini = ReadReShadeIni(Path.Combine(bas, "ReShade.ini"));
        var log = ReadReShadeLog(Path.Combine(bas, "ReShade.log"));
        if (log.Limited)
            return NoAddon + "this is the standard ReShade, which can't load add-ons. Install ReShade with full add-on support from "
                + "reshade.me (for ffxiv_dx11.exe, as before), then restart the game.";
        if (config.HomeOn && Volatile.Read(ref homeLook) is { IniHas: true }) return "";
        var addonDir = bas;
        var ap = IniList(ini, "ADDON", "AddonPath").FirstOrDefault() ?? "";
        if (ap.Length > 0) { try { addonDir = FullFrom(bas, ap); } catch {   } }
        var where = SamePath(addonDir, game) ? "next to ffxiv_dx11.exe" : "in ReShade's add-on folder";
        var file = Path.Combine(addonDir, "Lightwarden.addon64");
        if (!File.Exists(file))
        {
            var now = Environment.TickCount64;
            if (strayLookedAt == 0 || now - strayLookedAt >= 60000) { strayLookedAt = now; strayAddon = FindStrayAddon(game, addonDir); }
            var stray = strayAddon;
            var strayDir = stray.Length > 0 ? Path.GetDirectoryName(stray) ?? "" : "";
            if (stray.Length > 0 && SamePath(strayDir, addonDir))
                return NoAddon + $"it's named {Path.GetFileName(stray)}. Rename it to Lightwarden.addon64, then restart the game.";
            if (stray.Length > 0)
            {
                var shown = strayDir;
                if (SamePath(strayDir, game)) shown = "the game folder";
                else
                {
                    var up = Path.GetDirectoryName(game);
                    try { if (up != null) shown = Path.GetRelativePath(up, strayDir); } catch {   }
                }
                return NoAddon + $"Lightwarden.addon64 isn't {where}: it's in {shown}. Move it into {addonDir} (with the rest of what the "
                    + "zip's game folder holds, if that's where it came from), then restart the game.";
            }
            return NoAddon + $"Lightwarden.addon64 isn't {where} ({addonDir}). Copy it there from the release's zip (its game folder), "
                + "then restart the game.";
        }
        if (AddonUnticked(ini)) return NoAddon + "it's unticked in ReShade's Add-ons tab. Tick Lightwarden there, then restart the game.";
        if (log.ApiOld)
            return NoAddon + "this ReShade is too old for it. Install the current ReShade with full add-on support (reshade.me), then "
                + "restart the game.";
        if (log.Error != 0)
            return NoAddon + $"ReShade couldn't load Lightwarden.addon64 (Windows error {log.Error}){LoadErrorHint(log.Error)}.";
        if (log.InitFailed)
            return NoAddon + "it was loaded but stopped at its start (its lines are in ReShade.log). Restart the game; if it stays "
                + $"like this, {ReportThis}, with ReShade.log.";
        try
        {
            if (!log.Seen && File.GetCreationTimeUtc(file) > started)
                return NoAddon + "Lightwarden.addon64 arrived after the game started, and ReShade only loads add-ons at the start. "
                    + "Restart the game.";
        }
        catch {   }
        return NoAddon + "ReShade is running but didn't load it. Check ReShade's Add-ons tab (Home key) and ReShade.log next to "
            + "ffxiv_dx11.exe.";
    }

    private static string LoadErrorHint(uint code) => code switch
    {
        5 => ": Windows wouldn't let it be opened; an antivirus may have blocked it",
        126 => ": a file it needs wasn't found",
        193 => ": the file is damaged or isn't the 64-bit add-on; download it again",
        225 => ": an antivirus blocked it as unsafe; allow it, or restore it from quarantine",
        1114 => ": it stopped at its start; ReShade.log has its lines",
        _ => "",
    };

    /// <summary>What ReShade's log says about loading add-ons (this start's: ReShade writes it anew at each).</summary>
    private readonly record struct LogLook(bool Limited, bool ApiOld, uint Error, bool InitFailed, bool Seen);

    private static LogLook ReadReShadeLog(string path)
    {
        string text;
        try
        {
            if (!File.Exists(path)) return default;
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var r = new StreamReader(fs, Encoding.UTF8, true);
            var buf = new char[4 << 20];
            text = new string(buf, 0, r.ReadBlock(buf, 0, buf.Length));
        }
        catch { return default; }
        bool limited = false, apiOld = false, initFailed = false, ours = false, seen = false;
        uint error = 0;
        foreach (var line in text.Split('\n'))
        {
            var mentionsUs = line.Contains("Lightwarden", StringComparison.OrdinalIgnoreCase);
            if (mentionsUs && line.Contains("add-on from", StringComparison.Ordinal)) seen = true;
            if (line.Contains("Loading add-on from", StringComparison.Ordinal)) ours = mentionsUs;
            if (line.Contains("limited add-on functionality", StringComparison.Ordinal)) limited = true;
            else if (line.Contains("requested API version", StringComparison.Ordinal) && ours) apiOld = true;
            else if (line.Contains("Failed to load add-on from", StringComparison.Ordinal) && mentionsUs)
            {
                var m = Regex.Match(line, @"error code (\d+)");
                if (m.Success && uint.TryParse(m.Groups[1].Value, out var code)) error = code;
                else initFailed = true;
            }
            else if (line.Contains("failed to initialize or is disabled", StringComparison.Ordinal) && ours) initFailed = true;
        }
        return new LogLook(limited, apiOld, error, initFailed, seen);
    }

    private static string ReShadeBase(string game, string reshadeDir)
    {
        try
        {
            var over = IniList(ReadReShadeIni(Path.Combine(game, "ReShade.ini")), "INSTALL", "BasePath").FirstOrDefault() ?? "";
            if (over.Length > 0)
            {
                var full = FullFrom(reshadeDir, over);
                if (Directory.Exists(full)) return full;
            }
            over = Environment.GetEnvironmentVariable("RESHADE_BASE_PATH_OVERRIDE") ?? "";
            if (over.Length > 0)
            {
                var full = FullFrom(reshadeDir, over);
                if (Directory.Exists(full)) return full;
            }
        }
        catch {   }
        return reshadeDir;
    }

    private static string FullFrom(string folder, string path)
    {
        path = Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'));
        return Path.GetFullPath(Path.IsPathRooted(path) ? path : Path.Combine(folder, path));
    }

    private static List<(string Dir, bool Deep)> EffectFolders(string bas, Dictionary<string, Dictionary<string, List<string>>>? ini)
    {
        var list = new List<(string, bool)>();
        if (FxDefaults.Own.Length > 0) list.Add((FxDefaults.Own, false));
        foreach (var raw in IniList(ini, "GENERAL", "EffectSearchPaths"))
        {
            var part = raw.Trim().Trim('"');
            if (part.Length == 0 || HomeStore.Ours(part + "\\")) continue;
            var deep = part.EndsWith("**", StringComparison.Ordinal);
            part = part.TrimEnd('*').TrimEnd('\\', '/');
            try { list.Add((FullFrom(bas, part.Length > 0 ? part : "."), deep)); }
            catch {   }
        }
        list.Add((Path.Combine(bas, "reshade-shaders", "Shaders"), true));
        return list;
    }

    private static string FindInEffectFolders(List<(string Dir, bool Deep)> folders, string file)
    {
        foreach (var (dir, deep) in folders)
        {
            try
            {
                if (!Directory.Exists(dir)) continue;
                var direct = Path.Combine(dir, file);
                if (File.Exists(direct)) return direct;
                if (!deep) continue;
                var hit = Directory.EnumerateFiles(dir, file, new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }).FirstOrDefault();
                if (hit != null) return hit;
            }
            catch {   }
        }
        return "";
    }

    private static string FindStrayAddon(string gameDir, string addonDir)
    {
        try
        {
            foreach (var f in Directory.EnumerateFiles(addonDir, "Lightwarden*"))
            {
                var n = Path.GetFileName(f);
                if (n.Contains(".addon", StringComparison.OrdinalIgnoreCase) && !n.EndsWith(".addon64", StringComparison.OrdinalIgnoreCase)
                    && !n.EndsWith(".addon", StringComparison.OrdinalIgnoreCase))
                    return f;
            }
        }
        catch {   }
        var opts = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint };
        var seen = 0;
        string Walk(string dir, int depth, int most, string skip)
        {
            if (depth > most || seen > 20000) return "";
            try
            {
                if (!SamePath(dir, addonDir) && File.Exists(Path.Combine(dir, "Lightwarden.addon64"))) return Path.Combine(dir, "Lightwarden.addon64");
                foreach (var sub in Directory.EnumerateDirectories(dir, "*", opts))
                {
                    if (++seen > 20000) return "";
                    var n = Path.GetFileName(sub);
                    if (n.Equals("sqpack", StringComparison.OrdinalIgnoreCase) || n.Equals("movie", StringComparison.OrdinalIgnoreCase) || SamePath(sub, skip)) continue;
                    var hit = Walk(sub, depth + 1, most, skip);
                    if (hit.Length > 0) return hit;
                }
            }
            catch {   }
            return "";
        }
        var found = Walk(gameDir, 0, 4, "");
        if (found.Length > 0) return found;
        var up = Path.GetDirectoryName(gameDir);
        return up != null && up.Length > 3 ? Walk(up, 0, 3, gameDir) : "";
    }

    private static bool AddonUnticked(Dictionary<string, Dictionary<string, List<string>>>? ini)
    {
        foreach (var e in IniList(ini, "ADDON", "DisabledAddons"))
        {
            var at = e.IndexOf('@');
            var name = at >= 0 ? e[..at] : e;
            var dllName = at >= 0 ? e[(at + 1)..] : "";
            if (name == "Lightwarden" || (name.Length == 0 && dllName.StartsWith("Lightwarden", StringComparison.OrdinalIgnoreCase))) return true;
        }
        return false;
    }

    private static bool SamePath(string a, string b)
    {
        if (a.Length == 0 || b.Length == 0) return false;
        try { return string.Equals(Path.GetFullPath(a).TrimEnd('\\', '/'), Path.GetFullPath(b).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase); }
        catch { return false; }
    }

    private static string? FxhDefault(string fxh, string name)
    {
        if (fxh.Length == 0) return null;
        try
        {
            var m = Regex.Match(FxDefaults.ReadShared(fxh), @"#\s*define\s+" + name + @"\s+(\d+)");
            return m.Success ? m.Groups[1].Value : null;
        }
        catch { return null; }
    }

    /// <summary>A ReShade ini file as ReShade reads it (ini_file.cpp).</summary>
    private static Dictionary<string, Dictionary<string, List<string>>>? ReadReShadeIni(string path)
    {
        string text;
        try
        {
            if (!File.Exists(path)) return null;
            text = FxDefaults.ReadShared(path);
        }
        catch { return null; }
        var all = new Dictionary<string, Dictionary<string, List<string>>>(StringComparer.Ordinal);
        var section = "";
        var cur = new StringBuilder();
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim(' ', '\t', '\r', '\n');
            if (line.Length == 0 || line[0] is ';' or '/' or '#') continue;
            if (line[0] == '[')
            {
                var end = line.IndexOf(']');
                section = (end >= 0 ? line[..end] : line).Trim(' ', '\t', '[', ']');
                continue;
            }
            var eq = line.IndexOf('=');
            if (eq < 0) continue;
            var key = line[..eq].Trim(' ', '\t');
            var value = line[(eq + 1)..].Trim(' ', '\t');
            if (!all.TryGetValue(section, out var keys)) all[section] = keys = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            if (!keys.TryGetValue(key, out var list)) keys[key] = list = new List<string>();
            if (value.Length == 0) continue;
            cur.Clear();
            for (var i = 0; i < value.Length; i++)
            {
                if (value[i] != ',') { cur.Append(value[i]); continue; }
                if (i + 1 < value.Length && value[i + 1] == ',') { cur.Append(','); i++; continue; }
                list.Add(cur.ToString());
                cur.Clear();
            }
            list.Add(cur.ToString());
        }
        return all;
    }

    private static readonly List<string> NoValues = new();

    private static List<string> IniList(Dictionary<string, Dictionary<string, List<string>>>? ini, string section, string key)
        => ini != null && ini.TryGetValue(section, out var keys) && keys.TryGetValue(key, out var list) ? list : NoValues;

    private static string? DefineIn(List<string> defs, string name)
    {
        foreach (var d in defs)
        {
            var eq = d.IndexOf('=');
            if ((eq >= 0 ? d[..eq] : d).Trim() == name) return eq >= 0 ? d[(eq + 1)..].Trim() : "";
        }
        return null;
    }
}
