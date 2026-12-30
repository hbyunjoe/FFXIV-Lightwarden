using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Dalamud.Bindings.ImGui;
using Dalamud.Hooking;
using Dalamud.Plugin.Services;

namespace Lightwarden;

internal sealed unsafe class Helpers : IDisposable
{
    private delegate void WakeDelegate(nint pool);
    private delegate uint WaitDelegate(nint handle, uint milliseconds);
    private const string WakeStarts = "48 89 5C 24 08 57 48 83 EC 20 33 DB 48 8B F9 39 59 10 76 47 0F 1F 40 00 0F 1F 84 00 00 00 00 00 48 8B 4F 08 48 8B 0C D9 0F B6 41 35 84 C0 75 24 33 C0 F0 0F C1 41 38";
    private const int WakeSize = 102;
    private const ulong WakeSum = 0x3B83EE0690FF92B8;
    private static readonly int[] WakeAddresses = [80];

    private Hook<WakeDelegate>? wake;
    private Hook<WaitDelegate>? wait;
    private delegate* unmanaged<nint, nint*, void> lead;
    private delegate* unmanaged<uint, float*, void> frame;
    private byte* at;
    private bool tried, made;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern nint GetModuleHandleW(string name);

    public string Problem { get; private set; } = "";
    public bool Running { get; private set; }
    /// <summary>What the add-on says (helpers.hpp's frame).</summary>
    public readonly float[] Says = new float[14];

    /// <summary>Whether the add-on and the game's place are there.</summary>
    public bool Found(ISigScanner scanner)
    {
        if (!tried && Doors())
        {
            tried = true;
            try
            {
                at = (byte*)scanner.ScanText(WakeStarts);
                if (!SunTurns.Same(scanner, at, WakeSize, WakeAddresses, WakeSum)) throw new InvalidOperationException("the way the helpers are woken isn't the one that was read");
            }
            catch (Exception ex) { at = null; Problem = ex.Message; }
            Plugin.Log.Information("Lightwarden: the game's helpers: " + (at != null ? "they can be woken by a thread of ours." : "the game wakes them itself: " + Problem + "."));
        }
        return at != null;
    }

    /// <summary>Each frame update, on the game's main thread.</summary>
    public void Frame(bool want, IGameInteropProvider interop)
    {
        if (want && !made && at != null)
        {
            made = true;
            try { Make(interop); }
            catch (Exception ex) { Problem = ex.Message; Drop(); }
        }
        if (wake == null || wait == null || frame == null) return;
        if (want != Running)
        {
            if (want) { wake.Enable(); wait.Enable(); } else { wake.Disable(); wait.Disable(); }
            Running = want;
            if (!want) frame(0, null);
        }
        if (Running) fixed (float* s = Says) frame(1, s);
    }

    private bool Doors()
    {
        if (lead != null) return true;
        var m = GetModuleHandleW("Lightwarden.addon64");
        if (m == 0 || !NativeLibrary.TryGetExport(m, "LightwardenHelpersLead", out var l) || !NativeLibrary.TryGetExport(m, "LightwardenHelpersFrame", out var f)) return false;
        frame = (delegate* unmanaged<uint, float*, void>)f; lead = (delegate* unmanaged<nint, nint*, void>)l;
        return true;
    }

    private void Make(IGameInteropProvider interop)
    {
        var ours = stackalloc nint[2];
        lead(0, ours);
        wake = interop.HookFromAddress<WakeDelegate>((nint)at, Marshal.GetDelegateForFunctionPointer<WakeDelegate>(ours[0]));
        wait = interop.HookFromImport<WaitDelegate>(Process.GetCurrentProcess().MainModule, "kernel32.dll", "WaitForSingleObject", 0, Marshal.GetDelegateForFunctionPointer<WaitDelegate>(ours[1]));
        lead(Marshal.GetFunctionPointerForDelegate(wait.Original), ours);
    }

    private void Drop() { wait?.Dispose(); wake?.Dispose(); wait = null; wake = null; Running = false; }
    public void Dispose() { if (Running && frame != null) frame(0, null); Drop(); }
}

public sealed partial class Plugin
{
    internal const int HelpersAddon = 40052;
    private readonly Helpers helpers = new();
    private string? helpersMark;
    private bool helpersHeld;
    private double helpersLeft;
    private long helpersTick;

    /// <summary>Each frame update.</summary>
    private void HelpersFrame()
    {
        if (helpersMark != null && !config.HelpersFaster) { HelpersUnmark(); helpersMark = null; helpersHeld = false; }
        if (LwOn && config.HelpersFaster && helpersMark == null && helpers.Found(Scanner))
        {
            helpersMark = Path.Combine(LwData.Folder.Length > 0 ? LwData.Folder : GameDir.Folder, "helpers-first-seconds.txt");
            try
            {
                helpersHeld = File.Exists(helpersMark);
                if (helpersHeld) { File.Delete(helpersMark); Log.Warning("Lightwarden: the game wakes its helpers itself this time: it ended in its first seconds with ours the last time."); }
                else { File.WriteAllText(helpersMark, "Lightwarden: here while the first seconds of \"The game's helpers start sooner\" last."); helpersLeft = 15.0; }
            }
            catch (Exception ex) { Log.Debug(ex, "Lightwarden: its mark couldn't be kept."); }
        }
        helpers.Frame(LwOn && config.HelpersFaster && helpersMark != null && !helpersHeld, Interop);
        if (helpersLeft > 0.0 && helpers.Problem.Length > 0) HelpersUnmark();
        var now = Environment.TickCount64;
        if (helpersLeft > 0.0 && helpers.Running && Client.IsLoggedIn && (helpersLeft -= Math.Min(now - helpersTick, 100) * 0.001) <= 0.0) HelpersUnmark();
        helpersTick = now;
    }
    private void HelpersUnmark()
    {
        if (helpersMark == null || helpersHeld) return;
        helpersLeft = 0.0;
        try { File.Delete(helpersMark); } catch (Exception ex) { Log.Debug(ex, "Lightwarden: its mark couldn't be taken away."); }
    }
    private void HelpersEnd() { helpers.Dispose(); HelpersUnmark(); }

    /// <summary>What it does now, for the window.</summary>
    private string HelpersText()
    {
        if (!config.HelpersFaster) return "off";
        if (helpersHeld) return "left out this time: the game ended in its first seconds with it the last time. Untick the box and tick it again to try it once more";
        if (helpers.Problem.Length > 0) return "not with this version of the game: " + helpers.Problem;
        if (!helpers.Running) return AddonMinorNow < HelpersAddon ? "waits for the newer add-on" : "in a moment";
        var s = helpers.Says;
        string Way(int w) => $"{s[2 + w * 5]:0.00} ms waking and {s[3 + w * 5]:0.00} ms in short waits ({s[4 + w * 5]:0} lists, {s[5 + w * 5]:0} waits, {s[6 + w * 5]:0} of them slept through)";
        if (s[12] < 0f) return "the two ways are being compared, in turn from frame to frame" + (s[4] > 0f && s[9] > 0f ? ": " + Way(0) + " a frame the game's way, " + Way(1) + " with ours" : "");
        return (s[1] > 0f ? "with ours" : "the game's own way, which is quicker here") + $": {s[12] / 1000f:0.00} ms of the main thread a frame the game's way, {s[13] / 1000f:0.00} with ours. Of late "
            + Way(s[1] > 0f ? 1 : 0) + (s[0] > 1f ? "; being compared again" : "");
    }

    private static bool DrawHelpers(Plugin p, Configuration c)
    {
        var changed = Ui.Checkbox("The game's helpers start sooner##helpers", ref c.HelpersFaster);
        if (ImGui.IsItemHovered()) Ui.Tip("The game's main thread wakes a dozen helper threads one by one, some fifteen times a frame, and lies down at once wherever it has to wait for them. On: a thread of "
            + "Lightwarden's wakes them, and the main thread looks for a moment before it lies down. Both ways are compared in your game, and the quicker one stays.\nSaves about 1 ms a frame of the "
            + "game's main thread in a crowd; costs a little of another processor core.");
        if (c.HelpersFaster && Ui.ShowExp) ImGui.TextDisabled("Now: " + p.HelpersText() + ".");
        return changed;
    }
}
