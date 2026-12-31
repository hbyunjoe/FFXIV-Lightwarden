using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using Dalamud.Bindings.ImGui;
using Dalamud.Hooking;
using Dalamud.Plugin.Services;

namespace Lightwarden;

internal sealed unsafe class Ahead : IDisposable
{
    private delegate void SortedDelegate(nint queue);
    private delegate void UploadsDelegate(nint context, nint list, uint count);
    private delegate void CommandsDelegate(nint context, uint view, nint place, nint list, uint count);

    [StructLayout(LayoutKind.Sequential)]
    internal struct Game
    {
        public uint Size, Version;
        public nint Layout, Depth, Raster, Sampler, Texture, Device, Allocators, Turn, Blend, Blends;
    }
    private const uint Version = 2u, Top = 0x1Eu;

    private Hook<SortedDelegate>? sorted;
    private Hook<UploadsDelegate>? uploads;
    private Hook<CommandsDelegate>? commands;
    private Game game;
    private bool tried, inside;
    private bool told;
    private volatile bool running, listed;
    private nint module;
    private delegate* unmanaged<void> ask, end;
    private delegate* unmanaged<nint, nint, uint, uint> takeUploads;
    private delegate* unmanaged<nint, uint, void> begin;
    private delegate* unmanaged<Game*, uint> set;
    private delegate* unmanaged<uint, void> on;
    private delegate* unmanaged<uint> owed;
    private delegate* unmanaged<uint*, uint, byte*> numbers, passNumbers, litNumbers;
    private delegate* unmanaged<nint, uint, uint, uint> next;
    private delegate* unmanaged<uint, void> pass, lit;
    private int passAsked = -1, litAsked = -1;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern nint GetModuleHandleW(string name);

    /// <summary>Why it can't be done with this version of the game ("" it can, or it wasn't tried yet).</summary>
    public string Problem { get; private set; } = "";
    public bool Running => running;

    /// <summary>Each frame update, on the game's main thread.</summary>
    public void Frame(bool want, bool main, bool people, IGameInteropProvider interop, ISigScanner scanner)
    {
        if (running && passAsked != (main ? 1 : 0)) { pass(main ? 1u : 0u); passAsked = main ? 1 : 0; }
        if (running && lit != null && litAsked != (people ? 1 : 0)) { lit(people ? 1u : 0u); litAsked = people ? 1 : 0; }
        if (want && !tried)
        {
            tried = true;
            try { Make(interop, scanner); }
            catch (Exception ex) { Problem = ex.Message; Drop(); }
            Plugin.Log.Information("Lightwarden: the next frame: " + (commands != null ? "it can be prepared ahead." : "not prepared ahead: " + Problem + "."));
        }
        if (commands == null) return;
        if (want && !running)
        {
            if (!Exports()) return;
            fixed (Game* g = &game) if (set(g) == 0u) { Problem = "the add-on is of another package"; Drop(); return; }
            commands.Enable(); uploads!.Enable(); sorted!.Enable();
            on(1u);
            running = told = true;
        }
        else if (want && !told) { on(1u); told = true; }
        else if (!want && running)
        {
            on(0u); told = false;
            if (owed() != 0u || listed) return;
            sorted!.Disable(); uploads!.Disable(); commands.Disable();
            running = false;
        }
    }

    public static bool Exists() => GetModuleHandleW("Lightwarden.addon64") != 0;
    private bool Exports()
    {
        var m = GetModuleHandleW("Lightwarden.addon64");
        if (m == 0) return false;
        if (m == module) return true;
        nint E(string n) => NativeLibrary.TryGetExport(m, "LightwardenAhead" + n, out var a) ? a : 0;
        nint k = E("Ask"), u = E("Uploads"), b = E("Begin"), e = E("End"), s = E("Set"), o = E("On"), w = E("Owed"), n = E("Numbers"), t = E("Next"), p = E("Pass"), q = E("PassNumbers");
        if (k == 0 || u == 0 || b == 0 || e == 0 || s == 0 || o == 0 || w == 0 || n == 0 || t == 0 || p == 0 || q == 0) return false;
        next = (delegate* unmanaged<nint, uint, uint, uint>)t; pass = (delegate* unmanaged<uint, void>)p; passNumbers = (delegate* unmanaged<uint*, uint, byte*>)q;
        ask = (delegate* unmanaged<void>)k; takeUploads = (delegate* unmanaged<nint, nint, uint, uint>)u; begin = (delegate* unmanaged<nint, uint, void>)b; end = (delegate* unmanaged<void>)e;
        set = (delegate* unmanaged<Game*, uint>)s; on = (delegate* unmanaged<uint, void>)o; owed = (delegate* unmanaged<uint>)w; numbers = (delegate* unmanaged<uint*, uint, byte*>)n;
        lit = (delegate* unmanaged<uint, void>)E("Lit"); litNumbers = (delegate* unmanaged<uint*, uint, byte*>)E("LitNumbers");
        module = m;
        return true;
    }

    /// <summary>The add-on's numbers of the last frame.</summary>
    public bool Read(uint* into, out string stopped)
    {
        stopped = "";
        if (!running || numbers == null) return false;
        stopped = Marshal.PtrToStringUTF8((nint)numbers(into, 14u)) ?? "";
        return true;
    }

    /// <summary>The main pass's numbers of the last frame.</summary>
    public bool ReadPass(uint* into, out string what)
    {
        what = "";
        if (!running || passNumbers == null) return false;
        what = Marshal.PtrToStringUTF8((nint)passNumbers(into, 13u)) ?? "";
        return true;
    }

    /// <summary>(package 279).</summary>
    public bool ReadLit(uint* into, out string what)
    {
        what = "";
        if (!running || litNumbers == null) return false;
        what = Marshal.PtrToStringUTF8((nint)litNumbers(into, 8u)) ?? "";
        return true;
    }

    private void Sorted(nint queue) { sorted!.Original(queue); if (running) ask(); }

    private void Uploads(nint context, nint list, uint count)
    {
        if (inside || !running) { uploads!.Original(context, list, count); return; }
        if (takeUploads(context, list, count) != 0u) return;
        inside = true;
        try { uploads!.Original(context, list, count); } finally { inside = false; }
    }

    private void Commands(nint context, uint view, nint place, nint list, uint count)
    {
        if (view != Top || !running) { commands!.Original(context, view, place, list, count); return; }
        listed = true;
        begin(list, count);
        for (var at = 0u; ;)
        {
            var to = next(list, count, at);
            if (to <= at || to > count) to = count;
            commands!.Original(context, view, place, list + (nint)at * 16, to - at);
            if ((at = to) >= count) break;
        }
        end();
        listed = false;
    }

    private readonly record struct Code(string What, int Size, ulong Sum, int From, int At, int[] Addresses);
    private static readonly Code[] Codes =
    [
            new("PostTick", 2954, 0x1D8C85679032BC76, -1, 0,
                [30, 40, 57, 94, 122, 153, 175, 197, 214, 243, 479, 738, 945, 1014, 1020, 1026, 1054, 1078, 1110, 1163, 1199, 1212, 1255, 1271, 1279,
                1288, 1334, 1380, 1460, 1506, 1529, 1543, 1555, 1588, 1634, 1671, 1694, 1700, 1707, 1737, 1743, 1754, 1770, 1813, 1826, 1832, 1839,
                1877, 1883, 1895, 1903, 1914, 1930, 1960, 2006, 2052, 2132, 2178, 2201, 2215, 2269, 2281, 2359, 2428, 2458, 2509, 2591, 2597, 2603,
                2631, 2655, 2672, 2718, 2744, 2750, 2757, 2789, 2795, 2818, 2839, 2855, 2929, 2945]),
            new("ExecuteCommands", 2792, 0xBB1EFE6222BEB961, -1, 0,
                [25, 39, 107, 216, 232, 259, 292, 308, 558, 573, 593, 654, 681, 723, 751, 758, 859, 887, 894, 1000, 1028, 1035, 1189, 1205, 1221,
                1450, 1466, 1482, 1495, 1807, 1845, 1871, 1893, 1934, 1949, 1957, 1994, 2098, 2142, 2268, 2284, 2330, 2362, 2783]),
            new("ProcessCommands", 613, 0x169AD4A39EA873B5, 0, 1163, [44, 208, 224, 239, 269, 296, 313, 325, 426, 500, 550]),
            new("the end of the sorting", 369, 0x8A51A5F15B06323C, 0, 945, [28, 224, 231, 365]),
            new("the look for uploads", 214, 0x0F65DFFA3FE1A1DD, 2, 44, [39, 72, 89, 103, 125, 134]),
            new("a draw's uploads", 463, 0x4202FCF25B134414, 4, 89, [62, 111, 200, 255, 322, 342, 393, 424, 451]),
            new("textures' uploads", 217, 0x2CDDD365CD236438, 4, 125, [72, 127, 172]),
            new("a texture's pictures", 594, 0x592349AB7FBE089E, 6, 172, [200, 331, 356, 381, 396, 470, 556]),
            new("a draw's state", 791, 0x000CF3D765FD7070, 1, 723, [158, 170, 183, 241, 273, 285, 319, 384, 427, 443, 459, 475, 507, 529, 603, 625, 648, 671, 787]),
            new("vertex buffers", 565, 0xC0781A0923519D1D, 8, 319, [23, 176, 389, 541]),
            new("layouts", 452, 0x9EBD0A36B162F8F1, 9, 176, [134, 158, 183, 311, 383, 447]),
            new("the vertex shader", 563, 0x7A9448C658A0170A, 8, 427, [26, 122, 373, 468, 504, 516, 532]),
            new("its constants", 433, 0x1308C5E14FA2A9D5, 11, 373, [342, 429]),
            new("the pixel shader", 563, 0x6C0BE2C2F3CD0E27, 8, 459, [26, 122, 373, 468, 504, 516, 532]),
            new("its constants, too", 433, 0x2A96270E4A2F5A0A, 13, 373, [342, 429]),
            new("constants", 364, 0x737BF261985EBF67, 11, 468, [228, 313]),
            new("small constants", 354, 0x7DF6CACC791E43EB, 15, 313, [263]),
            new("binding the vertex shader's", 235, 0xFADE7CFE54D4D267, 11, 516, []),
            new("binding the pixel shader's", 238, 0x25FEA3458031F300, 13, 516, []),
            new("the vertex shader's textures", 437, 0x3077FC05FAE68195, 8, 443, [180, 282, 308, 433]),
            new("the pixel shader's textures", 529, 0xF779913A7E619AF1, 8, 475, [214, 309, 336, 525]),
            new("binding those", 377, 0x9A665BF8031407BE, 19, 433, []),
            new("binding these", 369, 0xA7E2B0769510BAB1, 20, 525, []),
            new("the depth state", 242, 0xBFE4438D5895A2C0, 8, 273, [191, 203]),
            new("the raster state", 145, 0x55DC9F0DB99C2B3A, 8, 285, [91, 103]),
            new("depth states", 628, 0x4810C19968524D44, 23, 203, [19, 353, 513, 580, 607, 623]),
            new("raster states", 684, 0xAD04A7BE055CD88C, 24, 103, [23, 220, 251, 270, 324, 332, 337, 371, 409, 420, 562, 628, 655, 679]),
            new("samplers", 610, 0x23374C75836B9A8B, 19, 308, [19, 202, 280, 322, 345, 495, 562, 589, 605]),
            new("the targets", 1534, 0xE7AC6BA8212D4819, 1, 232, [21, 1368, 1414, 1434, 1483, 1517]),
            new("the viewport", 166, 0x59DEDE9384B118D4, 1, 259, [7, 71, 92, 157]),
            new("the scissor", 217, 0x237248EBE15B5817, 1, 308, []),
            new("the blend state", 154, 0xF91087E4C1D925C5, 8, 241, [77, 89, 102]),
            new("blend states", 368, 0xB5DD9B2C92A37669, 31, 89, [16, 270, 326, 347]),
            new("five blend states", 891, 0x9F20468B546508D4, 8, 170, [26, 577, 793, 849, 866]),
    ];
    private const string EndStarts = "48 89 5C 24 10 48 89 6C 24 18 48 89 74 24 20 57 41 54 41 55 41 56 41 57 B8 30 43 00 00 E8 ?? ?? ?? ?? 48 2B E0 48 8B 05 ?? ?? ?? ?? 48 33 C4 48";
    private const string CommandsStart = "4C 8B DC 55 53 41 54 41 55 41 56 49 8D 6B A9 48 81 EC 00 01 00 00 48 8B 05 ?? ?? ?? ?? 48 33 C4 48 89 45 17 4C 8B 15 ?? ?? ?? ?? 45 33 F6 49 8B";
    private static readonly int[] CommandWays = [225, 241, 268, 301, 317, 690, 826, 966, 1123, 1384, 537, 1634, 1816, 1880, 1924, 1978, 537, 2003, 2220, 2389, 2442, 2578];
    private static readonly int[] UploadWays = [81, 95, 95, 109, 109, 179, 179, 179, 179, 179, 179, 179, 179, 179, 131];

    private static byte* Called(byte* four) => four + 4 + *(int*)four;
    private static bool Ways(byte* function, int table, int[] ways, byte* program)
    {
        for (var i = 0; i < ways.Length; i++) if (program + ((uint*)(function + table))[i] != function + ways[i]) return false;
        return true;
    }

    /// <summary>The end of the game's frame, where two of them meet, if it is the one that was read (null: not).</summary>
    internal static byte* FrameEnd(ISigScanner scanner)
    {
        var f = (byte*)scanner.ScanText(EndStarts);
        return SunTurns.Same(scanner, f, Codes[0].Size, Codes[0].Addresses, Codes[0].Sum) ? f : null;
    }

    /// <summary>The game's functions found and compared.</summary>
    internal static Game Find(ISigScanner scanner, out nint sortedAt, out nint uploadsAt, out nint commandsAt)
    {
        var at = stackalloc byte*[Codes.Length];
        for (var i = 0; i < Codes.Length; i++)
        {
            var c = Codes[i];
            at[i] = c.From >= 0 ? Called(at[c.From] + c.At) : (byte*)scanner.ScanText(i == 0 ? EndStarts : CommandsStart);
            if (!SunTurns.Same(scanner, at[i], c.Size, c.Addresses, c.Sum)) throw new InvalidOperationException("the game's code for " + c.What + " isn't the one that was read");
        }
        int F(string what) => Array.FindIndex(Codes, c => c.What == what);
        var program = (byte*)scanner.Module.BaseAddress;
        int sorting = F("the end of the sorting"), looking = F("the look for uploads");
        if (!Ways(at[1], 2792, CommandWays, program) || !Ways(at[looking], 216, UploadWays, program)) throw new InvalidOperationException("the game's kinds of commands aren't the ones that were read");
        sortedAt = (nint)at[sorting]; uploadsAt = (nint)at[looking]; commandsAt = (nint)at[1];
        return new Game
        {
            Size = (uint)sizeof(Game), Version = Version, Layout = (nint)at[F("layouts")], Depth = (nint)at[F("depth states")], Raster = (nint)at[F("raster states")],
            Sampler = (nint)at[F("samplers")], Texture = (nint)at[F("a texture's pictures")],
            Device = (nint)Called(at[1] + 39), Allocators = (nint)Called(at[sorting] + 231), Turn = (nint)Called(at[0] + 1014),
            Blend = (nint)at[F("blend states")], Blends = (nint)at[F("five blend states")],
        };
    }

    private void Make(IGameInteropProvider interop, ISigScanner scanner)
    {
        game = Find(scanner, out var s, out var u, out var c);
        sorted = interop.HookFromAddress<SortedDelegate>(s, Sorted);
        uploads = interop.HookFromAddress<UploadsDelegate>(u, Uploads);
        commands = interop.HookFromAddress<CommandsDelegate>(c, Commands);
    }

    private void Drop()
    {
        sorted?.Dispose(); uploads?.Dispose(); commands?.Dispose();
        sorted = null; uploads = null; commands = null;
    }

    public void Dispose()
    {
        if (running)
        {
            on(0u);
            for (var i = 0; i < 1000 && (owed() != 0u || listed); i++) Thread.Sleep(1);
            sorted!.Disable(); uploads!.Disable(); commands!.Disable();
            running = false;
            for (var i = 0; i < 1000 && listed; i++) Thread.Sleep(1);
        }
        Drop();
    }
}

public sealed partial class Plugin
{
    private Ahead? ahead;

    /// <summary>Each frame update.</summary>
    private void AheadFrame()
    {
        var want = LwOn && config.FrameAhead;
        if (ahead == null) { if (!want) return; ahead = new Ahead(); }
        if (!config.FrameAhead && aheadMark != null) { AheadUnmark(); aheadMark = null; aheadHeld = false; }
        if (want && aheadMark == null && Ahead.Exists())
        {
            aheadMark = Path.Combine(LwData.Folder.Length > 0 ? LwData.Folder : GameDir.Folder, "ahead-first-seconds.txt");
            try
            {
                aheadHeld = File.Exists(aheadMark);
                if (aheadHeld) { File.Delete(aheadMark); Log.Warning("Lightwarden: the next frame isn't prepared ahead this time: the game ended in its first seconds with it the last time."); }
                else { File.WriteAllText(aheadMark, "Lightwarden: here while the first seconds of \"Prepare the next frame ahead\" last."); aheadLeft = 15.0; }
            }
            catch (Exception ex) { Log.Debug(ex, "Lightwarden: its mark couldn't be kept."); }
        }
        var pass = config.FrameAheadPass && !PicFiner;
        ahead.Frame(want && aheadMark != null && !aheadHeld, pass, config.FrameAheadLit, Interop, Scanner);
        if (aheadLeft > 0.0 && ahead.Problem.Length > 0) AheadUnmark();
        var now = Environment.TickCount64;
        if (aheadLeft > 0.0 && ahead.Running && Client.IsLoggedIn && (aheadLeft -= Math.Min(now - aheadTick, 100) * 0.001) <= 0.0) AheadUnmark();
        aheadTick = now;
    }
    private string? aheadMark;
    private bool aheadHeld;
    private double aheadLeft;
    private long aheadTick;
    private void AheadUnmark()
    {
        if (aheadMark == null || aheadHeld) return;
        aheadLeft = 0.0;
        try { File.Delete(aheadMark); } catch (Exception ex) { Log.Debug(ex, "Lightwarden: its mark couldn't be taken away."); }
    }
    private void AheadEnd() { ahead?.Dispose(); ahead = null; AheadUnmark(); }

    /// <summary>What it does now, for the window.</summary>
    private unsafe string AheadText()
    {
        if (!config.FrameAhead) return "off";
        if (ahead == null) return "in a moment";
        if (aheadHeld) return "left out this time: the game ended in its first seconds with it the last time. Untick the box and tick it again to try it once more";
        if (ahead.Problem.Length > 0) return "not with this version of the game: " + ahead.Problem;
        var v = stackalloc uint[14];
        if (!ahead.Read(v, out var stopped)) return "in a moment";
        if ((v[11] & 3u) != 0u) return "stopped: " + stopped;
        if (v[9] == 0u) return "in a moment";
        return $"{v[2]:N0} uploads" + (v[0] + v[1] > 0u ? $" and {v[0]:N0} of the sun maps' {v[0] + v[1]:N0} draws" : "") + (stopped.Length > 0 ? $" ({stopped})" : "") + $" prepared ahead; its thread takes {(v[3] + v[4]) * 0.001:0.0} ms, the drawing thread waited "
            + $"{v[5] * 0.001:0.00} ms for it. The uploads go " + (v[12] < 6u ? AheadWays[v[12]] : "as before")
            + ((v[13] & 1u) != 0u ? " (ways of sending them are being compared)" : (v[13] & 2u) != 0u ? ", the best of six ways compared here" : " (six ways are compared in the next crowd)")
            + ((v[11] & 4u) != 0u ? ". This graphics driver doesn't take prepared lists itself (Direct3D hands their calls over one by one), so it saves less here" : "");
    }
    /// <summary>... and the main drawing pass.</summary>
    private unsafe string AheadPassText()
    {
        if (!config.FrameAhead || !config.FrameAheadPass) return "off";
        var v = stackalloc uint[13];
        v[11] = v[12] = 0u;
        if (ahead == null || !ahead.ReadPass(v, out var what)) return "in a moment";
        if ((v[9] & 2u) != 0u) return "stopped: " + what;
        var by = (int)v[11] * 0.001f;
        var worth = (v[9] & 8u) != 0u ? " (being compared with and without)"
            : (v[9] & 4u) == 0u ? ""
            : by <= -0.05f ? $" (frames {-by:0.0} ms shorter with it here, give or take {v[12] * 0.001f:0.0})"
            : by < 0.05f ? " (no difference here)" : $" (frames {by:0.0} ms longer with it here)";
        if ((v[9] & 16u) != 0u) return "rests here" + worth + "; it is tried again now and then";
        if (v[0] + v[1] == 0u) return "nothing yet";
        return $"{v[0]:N0} of the main pass's {v[0] + v[1]:N0} draws prepared ahead, in {v[2]:N0} lists; its threads take {v[6] * 0.001:0.0} ms, the game waited {v[5] * 0.001:0.00} ms for them"
            + (v[4] > 0u ? $"; {v[4]:N0} of {v[3]:N0} pieces not ready in time" : "") + worth + (v[1] > 0u && what.Length > 0 ? $". Most of the others: {what}" : "");
    }
    /// <summary>(package 279).</summary>
    private unsafe string AheadLitText()
    {
        if (!config.FrameAhead || !config.FrameAheadPass || !config.FrameAheadLit) return "off";
        var v = stackalloc uint[8];
        if (ahead == null || !ahead.ReadLit(v, out var what)) return "in a moment";
        if (v[3] == 0u) return what.Length > 0 ? "not used here: " + what : "nothing yet";
        return $"{v[0]:N0} of that pass's {v[0] + v[1]:N0} draws prepared ahead, in {v[2]:N0} lists; its threads take {v[6] * 0.001:0.0} ms"
            + (v[4] > 0u ? $"; {v[4]:N0} of {v[3]:N0} pieces not ready in time" : "") + ((v[7] & 2u) != 0u ? "; not used this frame, for this had just changed: " + what : "")
            + ((v[7] & 2u) == 0u && v[1] > 0u && what.Length > 0 ? $". Most of the others: {what}" : "");
    }
    private static readonly string[] AheadWays = ["recorded, one by one", "recorded, one by one, told they are free", "as recorded copies", "as recorded copies, told they are free", "as copies at once", "one by one at once"];

    private static bool DrawAhead(Plugin p, Configuration c)
    {
        var changed = Ui.Checkbox("Prepare the next frame ahead##ahead", ref c.FrameAhead);
        if (ImGui.IsItemHovered()) Ui.Tip("The game sends everything to Direct3D from one thread, and in towns the frame rate hangs on it. On: a second thread sends people's bones and "
            + "other new data, and draws the sun's shadow maps, while the game still waits for the frame before. The picture stays the same.\nSaves several milliseconds of that thread in towns; "
            + "costs a second core's time.");
        if (!c.FrameAhead) return changed;
        if (Ui.ShowExp) ImGui.TextDisabled("Now: " + p.AheadText() + ".");
        changed |= Ui.Checkbox("The main drawing pass too##aheadpass", ref c.FrameAheadPass);
        if (ImGui.IsItemHovered()) Ui.Tip("In a crowd the game draws people and the scenery with three thousand calls from that one thread. On: more threads record them before their turn comes. The picture stays the "
            + "same.\nSaves several milliseconds of that thread in crowds; costs two more cores' time. Now and then the frames with and without it are compared, and where they get longer it rests.");
        if (!c.FrameAheadPass) return changed;
        if (Ui.ShowExp) ImGui.TextDisabled("Now: " + p.AheadPassText() + ".");
        changed |= Ui.Checkbox("And the pass that lights people##aheadlit", ref c.FrameAheadLit);
        if (ImGui.IsItemHovered()) Ui.Tip("After the lights the game draws every person a second time, one call after the other. On: the same threads record those before their turn comes as well. The picture stays "
            + "the same.\nSaves a few milliseconds of the game's drawing thread in crowds, and some of the graphics card's, which waits less for it.");
        if (c.FrameAheadLit && Ui.ShowExp) ImGui.TextDisabled("Now: " + p.AheadLitText() + ".");
        return changed;
    }
}
