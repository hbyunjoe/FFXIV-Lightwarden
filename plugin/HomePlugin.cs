using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;

namespace Lightwarden;

/// <summary>ReShade as it runs in the game.</summary>
internal static unsafe class ReShadeLink
{
    public static string File { get; private set; } = "";
    public static Version? Version { get; private set; }
    /// <summary>It can load an add-on from any folder as it starts (its list for that: 6.7.0 or newer).</summary>
    public static bool CanLoad => get != null && set != null && Version is { } v && v >= new Version(6, 7);
    /// <summary>(package 299) Older than what Lightwarden is made for.</summary>
    public static bool TooOld => Version is { Major: > 0 } v && v < new Version(6, 7);
    public static string VersionText => Version == null ? "?" : $"{Version.Major}.{Version.Minor}.{Math.Max(Version.Build, 0)}";

    private static delegate* unmanaged<nint, nint, byte*, byte*, byte*, nuint*, byte> get;
    private static delegate* unmanaged<nint, nint, byte*, byte*, byte*, nuint, void> set;

    /// <summary>Looks for it among the game's modules (a worker's: some milliseconds).</summary>
    public static void Find(ProcessModuleCollection modules)
    {
        if (File.Length > 0) return;
        foreach (ProcessModule m in modules)
        {
            if (!NativeLibrary.TryGetExport(m.BaseAddress, "ReShadeRegisterAddon", out _)) continue;
            if (NativeLibrary.TryGetExport(m.BaseAddress, "ReShadeGetConfigValue", out var g)) get = (delegate* unmanaged<nint, nint, byte*, byte*, byte*, nuint*, byte>)g;
            if (NativeLibrary.TryGetExport(m.BaseAddress, "ReShadeSetConfigArray", out var s)) set = (delegate* unmanaged<nint, nint, byte*, byte*, byte*, nuint, void>)s;
            var path = m.FileName ?? "";
            try
            {
                var i = FileVersionInfo.GetVersionInfo(path);
                Version = new Version(Math.Max(i.FileMajorPart, 0), Math.Max(i.FileMinorPart, 0), Math.Max(i.FileBuildPart, 0));
            }
            catch {   }
            File = path;
            return;
        }
    }

    /// <summary>A text a library gives out by name (a pointer to it), "" where it has none.</summary>
    public static string TextOf(nint module, string name)
    {
        if (!NativeLibrary.TryGetExport(module, name, out var at) || at == 0) return "";
        var text = Marshal.PtrToStringUTF8(*(nint*)at) ?? "";
        return text.Length < 40 ? text : "";
    }

    private static byte[] Z(string s) => Encoding.UTF8.GetBytes(s + "\0");

    /// <summary>One of its lists (the drawing thread's).</summary>
    public static List<string>? List(string section, string key)
    {
        if (get == null) return null;
        fixed (byte* s = Z(section), k = Z(key))
        {
            nuint n = 0;
            if (get(0, 0, s, k, null, &n) == 0 || n == 0) return new List<string>();
            if (n > 1 << 20) return null;
            var b = new byte[(int)n + 1];
            nuint m = (nuint)b.Length;
            fixed (byte* p = b) get(0, 0, s, k, p, &m);
            return Encoding.UTF8.GetString(b, 0, (int)Math.Min(m, (nuint)b.Length)).Split('\0').Where(x => x.Length > 0).ToList();
        }
    }
    /// <summary>... set (the drawing thread's).</summary>
    public static bool Put(string section, string key, List<string> values)
    {
        if (set == null) return false;
        var all = values.Count == 0 ? new byte[1] : Encoding.UTF8.GetBytes(string.Join('\0', values) + "\0");
        fixed (byte* s = Z(section), k = Z(key), v = all) set(0, 0, s, k, values.Count == 0 ? null : v, (nuint)(values.Count == 0 ? 0 : all.Length));
        return true;
    }
}

public sealed partial class Plugin
{
    /// <summary>What the worker last saw (a new one each time, swapped whole).</summary>
    private sealed class HomeLook
    {
        public HomeList? List;
        public string ListWhy = "";
        public bool Whole;
        public bool KeptOut;
        public string Running = "";
        public string RunningLabel = "";
        public string Good = "";
        public bool IniHas;
        public string IniLabel = "";
        public bool Gone;
        public string WhyNot = "";
        public bool Beside;
        public bool BesideOut;
        public uint BesideNumber;
        public readonly List<string> Old = new();
    }

    /// <summary>How a player gets the new one of a file that is missing or old.</summary>
    internal static string NewFilesHow => ReShadeLink.File.Length == 0 || ReShadeLink.CanLoad ? "Tools > Diagnostics, \"Lightwarden's files\", gets the new one" : "copy the new one from the release's zip (its game folder)";

    private HomeLook homeLook = new();
    private HomeStore? homeStore;
    private long homeLookAt, homeRetryAt, homePutAt, homeOldAsk, homeDlssSince = -1;
    private int homeLookBusy, homeGetBusy;
    private volatile float homeGot;
    private string homeError = "", homeChecked = "", homeOldSaid = "";
    private bool homeLeave, homeFailed, homeTidied, homeOldBusy;
    private volatile bool homeUnticked;
    private bool homeBesideAgain;
    private string? homeTold;
    private readonly Dictionary<string, (long Size, DateTime At, string Sha)> homePics = new();
    private readonly CancellationTokenSource homeStop = new();
    private static HttpClient? homeHttp;

    private bool HomeBusy => Volatile.Read(ref homeGetBusy) != 0;
    private string HomeRoot => LwData.Folder.Length > 0 ? Path.Combine(LwData.Folder, "versions") : "";
    private const string LoadKey = "LoadFromDllMain";

    /// <summary>The version ReShade is to load at the next start.</summary>
    private string HomeTarget(HomeLook s)
    {
        if (s.List is { } l && s.Whole && !s.KeptOut && (config.HomeSkip != l.Label || s.Good.Length == 0)) return l.Label;
        if (s.List is { } b && (s.KeptOut || config.HomeSkip == b.Label) && s.Good.Length > 0) return s.Good;
        return "";
    }

    private void HomeDraw()
    {
        if (homeFailed) return;
        try { HomeDrawCore(); }
        catch (Exception ex)
        {
            homeFailed = true;
            Log.Warning(ex, "Lightwarden: its own folder's upkeep failed; it's off for this session.");
        }
    }

    private void HomeDrawCore()
    {
        var now = Environment.TickCount64;
        if (homeStore == null)
        {
            if (HomeRoot.Length == 0) { homeFailed = true; return; }
            homeStore = new HomeStore(HomeRoot, !PublicBuild);
            Framework.Update += WorldUpdate;
            homeStop.Token.Register(() => { Framework.Update -= WorldUpdate; WorldEnds(true); });
        }
        var open = now - windowDrawTick < 1000;
        if (Volatile.Read(ref homeLookBusy) == 0 && (homeLookAt == 0 || now - homeLookAt >= (open ? 4000 : 20000)))
        {
            homeLookAt = now;
            Volatile.Write(ref homeLookBusy, 1);
            var on = config.HomeOn;
            Task.Run(() =>
            {
                try { Volatile.Write(ref homeLook, LookHome(on)); }
                catch (Exception ex) { if (homeError.Length == 0) Log.Warning(ex, "Lightwarden: the look at its own folder failed."); }
                finally { Volatile.Write(ref homeLookBusy, 0); }
            });
        }
        if (now - homePutAt < 1500) return;
        homePutAt = now;
        var s = Volatile.Read(ref homeLook);
        HomeNotice(s, now);
        if (homeLeave)
        {
            if (!HomeSet("")) return;
            homeLeave = false;
            if (fx.Ensure()) fx.LeaveHome();
            config.HomeOn = false;
            SaveConfigNow();
            Log.Information("Lightwarden: from the next start ReShade no longer loads the add-on from its own folder (the player's choice).");
            return;
        }
        if (!config.HomeOn) return;
        if (s.List is { } l && !s.Whole && config.HomeSkip != l.Label && (config.HomeAuto && !s.Gone || homeRetryAt == 1) && !HomeBusy && now >= homeRetryAt) HomeGet(l);
        var to = HomeTarget(s);
        if (to.Length > 0 && ReShadeLink.CanLoad) HomeSet(to);
        if (!homeTidied && !HomeBusy && to.Length > 0 && s.RunningLabel == to && s.IniLabel == to)
        {
            homeTidied = true;
            var keep = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { to, s.Good, s.List?.Label ?? to };
            var store = homeStore;
            Task.Run(() => store.Tidy(keep));
        }
    }

    private const long WorldMs = 60_000;
    private readonly object worldLock = new();
    private string worldFile = "";
    private int worldBefore;
    private long worldSince;
    private volatile bool worldDone;

    private void WorldUpdate(Dalamud.Plugin.Services.IFramework _)
    {
        if (worldDone) return;
        try { WorldGuard(Environment.TickCount64); }
        catch (Exception ex) { worldDone = true; Log.Warning(ex, "Lightwarden: the way into the world isn't counted this time."); }
    }

    private void WorldGuard(long now)
    {
        var there = Client.IsLoggedIn;
        if (!there && worldSince != 0) { WorldEnds(false); return; }
        lock (worldLock)
        {
            if (worldDone) return;
            if (worldFile.Length == 0)
            {
                var running = Volatile.Read(ref homeLook).Running;
                if (running.Length == 0 || homeStore is not { } store) return;
                var file = Path.Combine(store.CountsOf(running), "worlds.txt");
                worldBefore = HomeStore.Count(file);
                worldSince = 0;
                if (HomeStore.Count(file, worldBefore + 1)) worldFile = file; else worldDone = true;
                return;
            }
            if (worldSince == 0) { if (there && state is not ("Loading" or "Not logged in")) worldSince = now; return; }
            if (now - worldSince < WorldMs) return;
            worldDone = true;
            var good = worldFile;
            worldFile = "";
            Task.Run(() => HomeStore.Again(Path.GetDirectoryName(good) ?? ""));
        }
    }
    private void WorldEnds(bool last)
    {
        lock (worldLock)
        {
            if (last) worldDone = true;
            if (worldFile.Length > 0 && HomeStore.Count(worldFile) > worldBefore) HomeStore.Count(worldFile, worldBefore);
            worldFile = "";
            worldSince = 0;
        }
    }

    private bool HomeSet(string label)
    {
        if (label == homeTold || homeStore == null) return true;
        var was = ReShadeLink.List("ADDON", LoadKey);
        if (was == null) return true;
        if (ReShadeLink.List("GENERAL", "EffectSearchPaths") is not { Count: > 0 }) return false;
        homeTold = label;
        var now = HomeStore.LoadList(was, label.Length > 0 ? homeStore.AddonOf(label) : "");
        if (now.SequenceEqual(was)) return true;
        ReShadeLink.Put("ADDON", LoadKey, now);
        config.HomeSetAt = DateTime.UtcNow.Ticks;
        SaveConfigNow();
        homeLookAt = 0;
        Log.Information(label.Length > 0 ? $"Lightwarden: ReShade loads the add-on from {homeStore.AddonOf(label)} from the next start on." : "Lightwarden: its entry is out of ReShade's list of add-ons to load.");
        return true;
    }

    private void HomeGet(HomeList l)
    {
        if (homeStore is not { } store || Interlocked.Exchange(ref homeGetBusy, 1) != 0) return;
        homeGot = 0f;
        var from = PluginInterface.AssemblyLocation.DirectoryName ?? "";
        Task.Run(async () =>
        {
            try
            {
                store.WriteHelp();
                var why = await store.Get(l, from, HomeHttp, x => homeGot = x, homeStop.Token).ConfigureAwait(false);
                homeError = why;
                if (why.Length == 0) config.HomeSetAt = DateTime.UtcNow.Ticks;
                if (why.Length == 0) Log.Information($"Lightwarden: {l.Shown} is in {store.FolderOf(l.Label)}, every file as it should be.");
                else Log.Warning($"Lightwarden: {l.Shown} couldn't be put in its folder: {why}.");
            }
            catch (Exception ex) { homeError = ex.Message; Log.Warning(ex, "Lightwarden: its files couldn't be fetched."); }
            finally
            {
                homeRetryAt = homeError.Length == 0 ? 0 : Environment.TickCount64 + (l.Url.Length > 0 ? 900_000 : 15_000);
                homeLookAt = 0;
                Volatile.Write(ref homeGetBusy, 0);
            }
        });
    }

    private static HttpClient HomeHttp()
    {
        if (homeHttp != null) return homeHttp;
        var c = new HttpClient(new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(15), AllowAutoRedirect = true }) { Timeout = Timeout.InfiniteTimeSpan };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("Lightwarden/" + (typeof(Plugin).Assembly.GetName().Version?.ToString(3) ?? "1"));
        return homeHttp = c;
    }

    private HomeLook LookHome(bool on)
    {
        var s = new HomeLook();
        var store = homeStore!;
        var before = Volatile.Read(ref homeLook);
        var beside = PluginInterface.AssemblyLocation.DirectoryName ?? "";
        var name = HomeList.FileName;
        s.List = HomeList.Read(Path.Combine(beside, name), !PublicBuild, out s.ListWhy);
        s.Running = before.Running;
        s.RunningLabel = before.RunningLabel;
        if (s.Running.Length == 0 || ReShadeLink.File.Length == 0)
        {
            using var proc = Process.GetCurrentProcess();
            var all = proc.Modules;
            ReShadeLink.Find(all);
            foreach (ProcessModule m in all)
                if (HomeStore.AddonFile.Equals(m.ModuleName, StringComparison.OrdinalIgnoreCase))
                {
                    s.Running = m.FileName ?? "";
                    addonRelease = ReShadeLink.TextOf(m.BaseAddress, "LIGHTWARDEN_VERSION");
                    s.RunningLabel = HomeStore.Ours(s.Running) ? Path.GetFileName(Path.GetDirectoryName(s.Running)) ?? "" : "";
                    Log.Information($"Lightwarden: the add-on runs from {s.Running} (ReShade {ReShadeLink.VersionText}).");
                }
        }
        if (s.List is { } l)
        {
            var full = homeChecked != l.Label;
            s.Whole = store.Whole(l, full, out var bad);
            if (s.Whole) homeChecked = l.Label;
            else if (full && bad.Length > 0 && Directory.Exists(store.FolderOf(l.Label))) Log.Warning($"Lightwarden: {l.Shown}: {bad} isn't there, or isn't the file it should be.");
            s.KeptOut = s.Whole && s.RunningLabel != l.Label && store.KeptOut(l.Label);
            s.Good = store.LastGood(l.Label, s.RunningLabel);
        }
        else s.Good = store.LastGood("", s.RunningLabel);
        var game = GameDir.Folder;
        var bas = ReShadeBase(game, ReShadeLink.File.Length > 0 ? Path.GetDirectoryName(ReShadeLink.File) ?? game : game);
        var ini = ReadReShadeIni(Path.Combine(bas, "ReShade.ini"));
        var mine = IniList(ini, "ADDON", LoadKey).FirstOrDefault(HomeStore.Ours) ?? "";
        s.IniHas = mine.Length > 0;
        s.IniLabel = mine.Length > 0 ? Path.GetFileName(Path.GetDirectoryName(mine)) ?? "" : "";
        s.Gone = s.List is { } g && s.IniLabel == g.Label && !Directory.Exists(store.FolderOf(g.Label));
        FxDefaults.Own = s.RunningLabel.Length > 0 ? Path.Combine(store.FolderOf(s.RunningLabel), "effects") : "";
        if (on && s.IniHas && s.RunningLabel != s.IniLabel && Environment.TickCount64 - installSince >= 15000 && GameStarted.Ticks > config.HomeSetAt)
        {
            if (AddonUnticked(ini)) { homeUnticked = true; s.WhyNot = "Lightwarden is unticked in ReShade's Add-ons tab. Tick it there, then restart the game."; }
            else if (!homeUnticked) s.WhyNot = HomeWhyNot(Path.Combine(bas, "ReShade.log"), store.KeptOut(s.IniLabel));
        }
        var addons = bas;
        var ap = IniList(ini, "ADDON", "AddonPath").FirstOrDefault() ?? "";
        if (ap.Length > 0) { try { addons = FullFrom(bas, ap); } catch {   } }
        s.Beside = File.Exists(Path.Combine(addons, HomeStore.AddonFile));
        s.BesideOut = s.Beside && s.Running.Length == 0 && HomeStore.Broke(store.Beside);
        s.BesideNumber = s.BesideOut ? store.BesideNumber() : 0;
        if (on && s.RunningLabel.Length > 0)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            void See(string p) { if (File.Exists(p) && !HomeStore.Ours(p) && seen.Add(Path.GetFullPath(p))) s.Old.Add(p); }
            foreach (var d in new[] { addons, bas, game })
            {
                See(Path.Combine(d, HomeStore.AddonFile));
                See(Path.Combine(d, "Lightwarden-ready.bin"));
            }
            var fxs = EffectFolders(bas, ini).Where(d => !HomeStore.Ours(d.Dir + "\\")).ToList();
            foreach (var f in HomeEffects) { var p = FindInEffectFolders(fxs, f); if (p.Length > 0) See(p); }
            var pics = IniList(ini, "GENERAL", "TextureSearchPaths").Where(x => !HomeStore.Ours(x + "\\")).Select(x => x.Trim().TrimEnd('*').TrimEnd('\\', '/')).Append(".\\reshade-shaders\\Textures");
            foreach (var d in pics)
                foreach (var f in new[] { "Lightwarden_LUT.png", "Lightwarden_LensDirt.png" })
                {
                    try
                    {
                        var at = Path.Combine(FullFrom(bas, d.Length > 0 ? d : "."), f);
                        if (SamePath(Path.GetDirectoryName(at) ?? "", Path.Combine(LwData.Folder, "textures"))) continue;
                        var sha = s.List?.Files.FirstOrDefault(x => x.Path == "textures/" + f).Sha ?? "";
                        if (sha.Length > 0 && HomePicSha(at) == sha) See(at);
                    }
                    catch {   }
                }
        }
        return s;
    }

    private string HomePicSha(string path)
    {
        var i = new FileInfo(path);
        if (!i.Exists) return "";
        if (homePics.TryGetValue(path, out var k) && k.Size == i.Length && k.At == i.LastWriteTimeUtc) return k.Sha;
        var sha = HomeStore.Sha(path);
        homePics[path] = (i.Length, i.LastWriteTimeUtc, sha);
        return sha;
    }

    private static readonly string[] HomeEffects =
    {
        "Lightwarden_Bloom.fx", "Lightwarden_Diffusion.fx", "Lightwarden_DoF.fx", "Lightwarden_Finish.fx", "Lightwarden_Grade.fx", "Lightwarden_Halation.fx",
        "Lightwarden_Lens.fx", "Lightwarden_LensFlare.fx", "Lightwarden_Light.fx", "Lightwarden_MotionBlur.fx", "Lightwarden_Tonemap.fx",
    };

    private static readonly DateTime GameStarted = Started();
    private static DateTime Started()
    {
        try { using var p = Process.GetCurrentProcess(); return p.StartTime.ToUniversalTime(); }
        catch { return DateTime.MinValue; }
    }

    private static string HomeWhyNot(string log, bool keptOut)
    {
        string text;
        try { text = FxDefaults.ReadShared(log); } catch { return ""; }
        if (!text.Contains("Loading add-on module", StringComparison.Ordinal))
            return ReShadeLink.CanLoad
                ? "ReShade didn't look for Lightwarden's add-on in its own folder: this is the standard ReShade. Install the one with full add-on support from reshade.me (for "
                    + "ffxiv_dx11.exe, as before)."
                : "";
        var m = Regex.Match(text, @"Failed to load add-on from '[^']*\\versions\\[^']*' with error code (\d+)", RegexOptions.IgnoreCase);
        if (!m.Success || !uint.TryParse(m.Groups[1].Value, out var code) || keptOut) return "";
        return $"ReShade couldn't load Lightwarden's add-on from its own folder (Windows error {code}){LoadErrorHint(code)}.";
    }

    private long homeCalmSince;
    private void HomeNotice(HomeLook s, long now)
    {
        var calm = Client.IsLoggedIn && state == "Gameplay" && !Conditions[ConditionFlag.InCombat] && !Conditions[ConditionFlag.BoundByDuty]
            && !Conditions[ConditionFlag.OccupiedInQuestEvent] && Environment.TickCount64 - installSince >= 15000;
        if (!calm) { homeCalmSince = 0; return; }
        if (homeCalmSince == 0) homeCalmSince = now;
        if (now - homeCalmSince < 8000 || s.List is not { } l || homeLookAt == 0 || ReShadeLink.File.Length == 0) return;
        string kind, text;
        var addon = AddonMinorNow;
        if (addon == 0 && s.BesideOut && !config.HomeOn) { kind = "out"; text = "The game crashed twice in a row with Lightwarden's add-on, so that stays out for now. Lightwarden's window says more."; }
        else if (!config.HomeOn)
        {
            if (addon >= l.Addon || addon == 0 && s.Beside) return;
            kind = ReShadeLink.CanLoad ? "offer" : "reshade";
            text = (addon == 0 ? "Its ReShade files aren't installed yet. " : $"The plugin is {l.Shown} now, but its ReShade files are still the old ones, so nothing new shows. ")
                + (ReShadeLink.CanLoad ? "Press \"" + (addon == 0 ? "Install now" : "Update now") + "\" in its window."
                    : $"It can get them itself with ReShade 6.7.0 or newer with full add-on support (reshade.me); yours is {ReShadeLink.VersionText}.");
        }
        else if (s.KeptOut) { kind = "out"; text = $"The game crashed twice in a row with {l.Shown}, so it stays out for now. Lightwarden's window says more."; }
        else if (s.Whole && s.IniLabel == l.Label && s.RunningLabel != l.Label && s.WhyNot.Length == 0) { kind = "ready"; text = $"{l.Shown} is ready. It is used from the game's next start on."; }
        else return;
        var said = kind + " " + l.Label;
        if (config.HomeSaid == said) return;
        config.HomeSaid = said;
        SaveConfigNow();
        var n = Notices.AddNotification(new Dalamud.Interface.ImGuiNotification.Notification
        {
            Title = "Lightwarden", Content = text, InitialDuration = TimeSpan.FromSeconds(kind == "ready" ? 12 : 30),
            Type = kind == "out" ? Dalamud.Interface.ImGuiNotification.NotificationType.Warning : Dalamud.Interface.ImGuiNotification.NotificationType.Info,
        });
        if (kind == "ready") return;
        n.DrawActions += _ => { if (ImGui.Button("Open Lightwarden")) { Open(); n.DismissNow(); } };
        n.Click += _ => { Open(); n.DismissNow(); };
    }

    /// <summary>At the window's top, where it matters.</summary>
    private bool HomeTop(uint addonNow)
    {
        var old = ReShadeLink.TooOld;
        if (placesNote.Length > 0) NoteText(placesNote);
        if (old) WarnText($"Your ReShade ({ReShadeLink.VersionText}) is too old for Lightwarden: it needs 6.7.0 or newer with full add-on support (reshade.me). Until then things can look wrong or freeze.");
        if (homeFailed || homeStore == null) return false;
        var c = config;
        var s = Volatile.Read(ref homeLook);
        if (!c.HomeOn)
        {
            if (s.List is not { } o || (addonNow != 0 && addonNow >= o.Addon) || (addonNow == 0 && Environment.TickCount64 - installSince < 15000)) return false;
            if (ReShadeLink.File.Length == 0) return false;
            if (addonNow == 0 && homeBesideAgain) { NoteText("Restart the game: Lightwarden's add-on is tried again then."); return true; }
            if (addonNow == 0 && s.BesideOut)
            {
                var newer = o.Addon > s.BesideNumber;
                WarnText("The game crashed twice in a row with the Lightwarden.addon64 beside it (while starting, or within a minute of logging in), so that stays out and Lightwarden's graphics are off."
                    + (!newer ? "" : ReShadeLink.CanLoad ? " This plugin has a newer one:" : $" This plugin goes with a newer one: {NewFilesHow}. With ReShade 6.7.0 or newer the plugin could get it itself."));
                if (newer && ReShadeLink.CanLoad) HomeOffer(o, false);
                if (HomeAgain(homeStore.Beside)) homeBesideAgain = true;
                return true;
            }
            if (addonNow == 0 && s.Beside) return false;
            if (!ReShadeLink.CanLoad)
            {
                if (!old) NoteText($"Lightwarden could get its ReShade files by itself, but that takes ReShade 6.7.0 or newer with full add-on support (reshade.me); yours is {ReShadeLink.VersionText}.");
                return false;
            }
            WarnText(addonNow == 0 ? "Lightwarden's ReShade files aren't installed yet." : "Lightwarden's ReShade files are older than this plugin, so nothing new shows.");
            HomeOffer(o, addonNow == 0);
            return true;
        }
        if (homeLeave) { ImGui.TextDisabled("Taking Lightwarden's folder out of ReShade's settings..."); return true; }
        if (homeLookAt != 0 && s.Running.Length == 0 && ReShadeLink.File.Length == 0) return false;
        if (ReShadeLink.File.Length > 0 && !ReShadeLink.CanLoad)
        {
            if (!old) WarnText($"ReShade {ReShadeLink.VersionText} can't load Lightwarden's files from their own folder: that takes 6.7.0 or newer with full add-on support (reshade.me).");
            return true;
        }
        if (s.List is not { } l) { if (addonNow == 0 && s.ListWhy.Length > 0) WarnText($"Lightwarden's own files: {s.ListWhy}. Install the plugin again."); return false; }
        var older = s.RunningLabel.Length > 0 && s.RunningLabel != l.Label ? s.RunningLabel : "";
        if (HomeBusy) { ImGui.TextDisabled($"Getting Lightwarden's files {l.Shown}: {homeGot * 100f:0} %. What you have goes on until the next start."); return addonNow < l.Addon; }
        if (s.KeptOut)
        {
            WarnText($"The game crashed twice in a row with {l.Shown} (while starting, or within a minute of logging in), so " + (s.Good.Length > 0 ? $"{s.Good} is used again" + (s.RunningLabel == s.Good ? "." : " from the next start.")
                : s.Running.Length > 0 ? "it stays out, and the add-on beside the game runs instead." : "it stays out, and Lightwarden's graphics are off."));
            HomeAgain(homeStore.FolderOf(l.Label));
            return true;
        }
        if (c.HomeSkip == l.Label && s.Good.Length > 0)
        {
            NoteText($"You went back to {s.Good}" + (s.RunningLabel == s.Good ? "." : " (from the next start)."));
            ImGui.SameLine();
            if (ImGui.SmallButton($"Use {l.Shown} again##homefwd")) { c.HomeSkip = ""; SaveConfigNow(); homeLookAt = 0; }
            return true;
        }
        if (!s.Whole)
        {
            if (homeError.Length > 0) WarnText($"Lightwarden's files {l.Shown} couldn't be fetched: {homeError}. What you have goes on.");
            else NoteText(s.Gone ? $"Lightwarden's files {l.Shown} aren't in their folder any more." : $"Lightwarden's files {l.Shown} can be fetched.");
            ImGui.SameLine();
            if (ImGui.SmallButton(homeError.Length > 0 ? "Try again##homeget" : s.Gone ? "Get them again##homeget" : "Update now##homeget")) { homeRetryAt = 1; if (c.HomeSkip.Length > 0) { c.HomeSkip = ""; SaveConfigNow(); } }
            return addonNow < l.Addon;
        }
        if (s.WhyNot.Length > 0) { WarnText(s.WhyNot); return true; }
        if (s.RunningLabel != l.Label)
        {
            if (s.IniLabel == l.Label) NoteText($"{l.Shown} is ready. Restart the game to use it" + (older.Length > 0 ? $" (until then {older} goes on)." : "."));
            else if (s.IniHas && homeTold == l.Label) ImGui.TextDisabled($"{l.Shown} is there. ReShade's settings name {s.IniLabel} for now (another game client?).");
            else if (c.HomeSetAt > GameStarted.Ticks && DateTime.UtcNow.Ticks - c.HomeSetAt > 15 * TimeSpan.TicksPerSecond)
                WarnText("ReShade can't keep its settings (ReShade.ini in the game folder), so it forgets where Lightwarden's files are. Give your Windows user Modify rights on the game "
                    + "folder (its Properties, Security tab), then restart the game.");
            else ImGui.TextDisabled($"{l.Shown}: telling ReShade...");
            return true;
        }
        HomeDlss(s, l);
        if (s.Old.Count > 0 && !c.HomeOldLeft) HomeOldFiles(s);
        return false;
    }

    /// <summary>What a page says of a feature the running add-on doesn't have yet.</summary>
    internal string NeedsAddon
    {
        get
        {
            var s = Volatile.Read(ref homeLook);
            return s.List is { } l && s.Whole && s.WhyNot.Length == 0 && s.IniLabel == l.Label && s.RunningLabel != l.Label && l.Addon >= MadeForAddon
                ? "Restart the game once: the new ReShade add-on is ready." : "Needs the ReShade add-on that came with this plugin.";
        }
    }

    private bool HomeAgain(string counts)
    {
        var pressed = ImGui.SmallButton("Try it again##homeagain") && HomeStore.Again(counts);
        if (pressed) { config.HomeSkip = ""; config.HomeSetAt = DateTime.UtcNow.Ticks; SaveConfigNow(); homeLookAt = 0; }
        if (ImGui.IsItemHovered()) Ui.Tip("From the next start. If it wasn't Lightwarden that broke those two (another plugin, a closed launcher), this is all it takes.");
        ImGui.SameLine();
        ImGui.TextDisabled($"If it is Lightwarden: {ReportThis}, with ReShade.log.");
        return pressed;
    }

    private void HomeOffer(HomeList o, bool none)
    {
        if (ImGui.Button((none ? "Install now" : "Update now") + "##homeon"))
        {
            config.HomeOn = true; config.HomeSkip = ""; homeRetryAt = 0; homeLookAt = 0;
            SaveConfigNow();
        }
        if (ImGui.IsItemHovered()) Ui.Tip($"The add-on, its shaders and its effects go into a folder of your own ({LwData.Shown}\\versions), and ReShade loads them from there. Your game folder, settings, presets "
            + "and other effects stay as they are. From then on they come with the plugin by themselves.");
        ImGui.SameLine();
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted((o.Shown.StartsWith("package", StringComparison.Ordinal) ? "P" + o.Shown[1..] : o.Shown) + (o.Url.Length > 0 ? $", a download of {o.ZipSize / 1048576f:0} MB" : "") + ". Restart the game once afterwards.");
    }

    private void HomeOldFiles(HomeLook s)
    {
        if (homeOldBusy) { ImGui.TextDisabled("Moving the older copies into the Recycle Bin..."); return; }
        NoteText($"Older copies of Lightwarden's files lie beside the game ({s.Old.Count} file{(s.Old.Count == 1 ? "" : "s")}). They aren't used any more; their effects are switched off."
            + (homeOldSaid.Length > 0 ? " " + homeOldSaid : ""));
        var names = string.Join("\n", s.Old);
        if (homeOldAsk == 0 || Environment.TickCount64 - homeOldAsk > 15000)
        {
            homeOldAsk = 0;
            if (ImGui.SmallButton("Move them into the Recycle Bin##homeold")) homeOldAsk = Environment.TickCount64;
            if (ImGui.IsItemHovered()) Ui.Tip("These files:\n" + names);
            ImGui.SameLine();
            if (ImGui.SmallButton("Leave them##homeold")) { config.HomeOldLeft = true; SaveConfigNow(); }
            if (ImGui.IsItemHovered()) Ui.Tip("They do no harm. They cost a moment each time ReShade loads its effects.");
            return;
        }
        if (ImGui.SmallButton($"Yes, {(s.Old.Count == 1 ? "that file" : $"those {s.Old.Count} files")}##homeoldyes"))
        {
            homeOldAsk = 0;
            homeOldBusy = true;
            var files = s.Old.ToArray();
            var t = new Thread(() =>
            {
                try { homeOldSaid = Recycle(files) ? "" : "Some are still there: Windows didn't move them."; }
                catch (Exception ex) { homeOldSaid = "They couldn't be moved (" + ex.Message + ")."; }
                homeLookAt = 0;
                homeOldBusy = false;
            }) { IsBackground = true, Name = "Lightwarden: older copies" };
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
        }
        if (ImGui.IsItemHovered()) Ui.Tip("These files:\n" + names + "\nWindows may ask for an administrator's yes.");
        ImGui.SameLine();
        if (ImGui.SmallButton("No##homeoldno")) homeOldAsk = 0;
    }

    private void HomeDlss(HomeLook s, HomeList l)
    {
        var now = Environment.TickCount64;
        if (!config.DlssControls || gameNotDlss || state != "Gameplay" || !atmos.TryReadCamera(out var rd) || (rd.HdrBbStatus & (1u << 25)) == 0) { homeDlssSince = -1; return; }
        if ((rd.HdrBbStatus & (1u << 29)) != 0)
        {
            homeDlssSince = -1;
            if (config.DlssRanWith != s.RunningLabel) { config.DlssRanWith = s.RunningLabel; MarkConfigChanged(); }
            return;
        }
        if (config.DlssRanWith.Length == 0 || config.DlssRanWith == s.RunningLabel) return;
        if (homeDlssSince < 0) homeDlssSince = now;
        if (now - homeDlssSince < 30000) return;
        WarnText($"The game's DLSS ran with {config.DlssRanWith} and hasn't since {l.Shown} came. If you haven't changed the game's graphics settings, {ReportThis}, with ReShade.log.");
        if (s.Good.Length == 0) return;
        if (ImGui.SmallButton($"Go back to {s.Good}##homedlss")) HomeBack(l);
        ImGui.SameLine();
        if (ImGui.SmallButton("It's all right##homedlss")) { config.DlssRanWith = s.RunningLabel; SaveConfigNow(); }
    }

    private void HomeBack(HomeList l) { config.HomeSkip = l.Label; homeStore?.Left(l.Label); homeLookAt = 0; SaveConfigNow(); }

    /// <summary>Tools, Diagnostics.</summary>
    private static bool DrawHomeSection(Plugin p, Configuration c)
    {
        if (p.homeStore is not { } store) return false;
        var changed = false;
        var s = Volatile.Read(ref p.homeLook);
        Ui.Heading("Lightwarden's files");
        ImGui.TextWrapped(s.Running.Length == 0 ? "The ReShade add-on isn't running." : s.RunningLabel.Length > 0
            ? $"The add-on and its effects run from their own folder ({LwData.Shown}\\versions\\{s.RunningLabel})." : $"The add-on runs from {Path.GetDirectoryName(s.Running)}.");
        if (!c.HomeOn)
        {
            if (s.List == null) ImGui.TextDisabled("This plugin came without a list of files of its own; they're copied by hand, as ever.");
            else if (ReShadeLink.CanLoad) p.HomeOffer(s.List, s.Running.Length == 0);
            else ImGui.TextDisabled("Lightwarden can keep them in a folder of its own with ReShade 6.7.0 or newer" + (ReShadeLink.File.Length > 0 ? $"; yours is {ReShadeLink.VersionText}." : "."));
            return false;
        }
        if (s.List is { } l)
        {
            ImGui.TextDisabled($"This plugin goes with {l.Shown}" + (s.Whole ? ", which is there." : ".") + (s.Good.Length > 0 ? $" Kept for going back: {s.Good}." : ""));
            changed |= Ui.Checkbox("Get new versions by themselves##homeauto", ref c.HomeAuto);
            if (ImGui.IsItemHovered()) Ui.Tip("When the plugin is updated, the files that go with it are fetched and are in use from the next start. Off: the window tells you, and you press the button.");
            if (s.Good.Length > 0 && c.HomeSkip != l.Label && !s.KeptOut)
            {
                if (ImGui.SmallButton($"Go back to {s.Good}##homeback")) p.HomeBack(l);
                if (ImGui.IsItemHovered()) Ui.Tip("From the next start, until a newer version comes or you say otherwise.");
                ImGui.SameLine();
            }
        }
        if (ImGui.SmallButton("Check the files##homecheck")) { p.homeChecked = ""; p.homeRetryAt = 0; p.homeLookAt = 0; }
        if (ImGui.IsItemHovered()) Ui.Tip("Compares every file with the list again and puts back what is missing.");
        ImGui.SameLine();
        if (ImGui.SmallButton("Open the folder##homeopen"))
        {
            try { Process.Start(new ProcessStartInfo { FileName = store.Root, UseShellExecute = true }); }
            catch (Exception ex) { Log.Warning(ex, "Lightwarden: the folder couldn't be opened."); }
        }
        if (s.Old.Count > 0 && c.HomeOldLeft && ImGui.SmallButton("Show the older copies beside the game##homeoldshow")) { c.HomeOldLeft = false; changed = true; }
        if (ImGui.SmallButton("Back to files beside the game##homeoff")) p.homeLeave = true;
        if (ImGui.IsItemHovered())
            Ui.Tip("Takes Lightwarden's own entry out of ReShade's settings, nothing else. From the next start ReShade loads the add-on beside the game again, if there is one. "
                + $"Press this before you remove the plugin for good. Your settings and presets stay; the folder {LwData.Shown} can be deleted then.");
        ImGui.TextDisabled("NVIDIA's and AMD's own files aren't among these: buttons on the Path tracing and Upscaling pages get them.");
        return changed;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ShFileOp
    {
        public nint Window; public uint Func; public nint From, To; public ushort Flags; public int Aborted; public nint Names, Title;
    }
    [DllImport("shell32.dll", ExactSpelling = true)]
    private static extern int SHFileOperationW(ref ShFileOp op);

    private static bool Recycle(string[] files)
    {
        var list = string.Join('\0', files) + "\0\0";
        var from = Marshal.StringToHGlobalUni(list);
        try
        {
            var op = new ShFileOp { Func = 3, From = from, Flags = 0x0040 | 0x0010 | 0x4000 };
            var r = SHFileOperationW(ref op);
            if (r != 0) Log.Warning($"Lightwarden: Windows moved not all of the older copies (code {r}).");
        }
        finally { Marshal.FreeHGlobal(from); }
        return !files.Any(File.Exists);
    }
}
