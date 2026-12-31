using System;
using System.IO;
using System.Runtime.InteropServices;
using Dalamud.Bindings.ImGui;
using Dalamud.Hooking;
using Dalamud.Plugin.Services;

namespace Lightwarden;

internal sealed unsafe class DrawList : IDisposable
{
    private delegate void GatherDelegate(nint device, uint view, nint at, nint room, nint lists, nint counts, nint total);
    private const int GatheredAt = 479, OneAt = 154, SortAt = 328;
    private static readonly (string What, int Size, ulong Sum, int[] Addresses)[] Codes =
    [
        ("the gathering of a view", 306, 0x3E5FD2C9FC88E266, [154]),
        ("the gathering of one thread's", 539, 0xCF3BD58D4A909806, [125, 159, 328, 349, 497]),
        ("the sorting", 442, 0x464DFC85A9E0289A, [230, 251, 407]),
    ];

    private Hook<GatherDelegate>? hook;
    private delegate* unmanaged<nint, nint> lead;
    private delegate* unmanaged<uint, float*, void> frame;
    private byte* at;
    private bool tried, made;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern nint GetModuleHandleW(string name);

    public string Problem { get; private set; } = "";
    public bool Running { get; private set; }
    /// <summary>What the add-on says (gather.hpp's frame).</summary>
    public readonly float[] Says = new float[9];

    /// <summary>Whether the add-on and the game's places are there.</summary>
    public bool Found(ISigScanner scanner)
    {
        if (!tried && Doors())
        {
            tried = true;
            try
            {
                var end = Ahead.FrameEnd(scanner);
                if (end == null) throw new InvalidOperationException("the game's code for the end of a frame isn't the one that was read");
                var a = Called(end + GatheredAt);
                for (var i = 0; i < Codes.Length; i++)
                {
                    var c = Codes[i];
                    if (!SunTurns.Same(scanner, a, c.Size, c.Addresses, c.Sum)) throw new InvalidOperationException("the game's code for " + c.What + " isn't the one that was read");
                    if (i == 0) at = a;
                    a = Called(a + (i == 0 ? OneAt : SortAt));
                }
            }
            catch (Exception ex) { at = null; Problem = ex.Message; }
            Plugin.Log.Information("Lightwarden: the game's draw list: " + (at != null ? "it can be put in order here." : "the game puts it in order itself: " + Problem + "."));
        }
        return at != null;
    }
    private static byte* Called(byte* four) => four + 4 + *(int*)four;

    /// <summary>Each frame update, on the game's main thread.</summary>
    public void Frame(bool want, IGameInteropProvider interop)
    {
        if (want && !made && at != null)
        {
            made = true;
            try
            {
                hook = interop.HookFromAddress<GatherDelegate>((nint)at, Marshal.GetDelegateForFunctionPointer<GatherDelegate>(lead(0)));
                lead(Marshal.GetFunctionPointerForDelegate(hook.Original));
            }
            catch (Exception ex) { Problem = ex.Message; Drop(); }
        }
        if (hook == null || frame == null) return;
        if (want != Running)
        {
            if (want) hook.Enable(); else hook.Disable();
            Running = want;
            if (!want) frame(0, null);
        }
        if (Running) fixed (float* s = Says) frame(1, s);
    }

    private bool Doors()
    {
        if (lead != null) return true;
        var m = GetModuleHandleW("Lightwarden.addon64");
        if (m == 0 || !NativeLibrary.TryGetExport(m, "LightwardenGatherLead", out var l) || !NativeLibrary.TryGetExport(m, "LightwardenGatherFrame", out var f)) return false;
        frame = (delegate* unmanaged<uint, float*, void>)f; lead = (delegate* unmanaged<nint, nint>)l;
        return true;
    }

    private void Drop() { hook?.Dispose(); hook = null; Running = false; }
    public void Dispose() { if (Running && frame != null) frame(0, null); Drop(); }
}

public sealed partial class Plugin
{
    internal const int DrawListAddon = 40080;
    private readonly DrawList drawList = new();
    private string? drawListMark;
    private bool drawListHeld;
    private double drawListLeft;
    private long drawListTick;

    /// <summary>Each frame update.</summary>
    private void DrawListFrame()
    {
        if (drawListMark != null && !config.DrawListFaster) { DrawListUnmark(); drawListMark = null; drawListHeld = false; }
        if (LwOn && config.DrawListFaster && drawListMark == null && drawList.Found(Scanner))
        {
            drawListMark = Path.Combine(LwData.Folder.Length > 0 ? LwData.Folder : GameDir.Folder, "drawlist-first-seconds.txt");
            try
            {
                drawListHeld = File.Exists(drawListMark);
                if (drawListHeld) { File.Delete(drawListMark); Log.Warning("Lightwarden: the game sorts its draw list itself this time: it ended in its first seconds with ours the last time."); }
                else { File.WriteAllText(drawListMark, "Lightwarden: here while the first seconds of \"The game's draw list sorted faster\" last."); drawListLeft = 15.0; }
            }
            catch (Exception ex) { Log.Debug(ex, "Lightwarden: its mark couldn't be kept."); }
        }
        drawList.Frame(LwOn && config.DrawListFaster && drawListMark != null && !drawListHeld, Interop);
        if (drawListLeft > 0.0 && drawList.Problem.Length > 0) DrawListUnmark();
        var now = Environment.TickCount64;
        if (drawListLeft > 0.0 && drawList.Running && Client.IsLoggedIn && (drawListLeft -= Math.Min(now - drawListTick, 100) * 0.001) <= 0.0) DrawListUnmark();
        drawListTick = now;
    }
    private void DrawListUnmark()
    {
        if (drawListMark == null || drawListHeld) return;
        drawListLeft = 0.0;
        try { File.Delete(drawListMark); } catch (Exception ex) { Log.Debug(ex, "Lightwarden: its mark couldn't be taken away."); }
    }
    private void DrawListEnd() { drawList.Dispose(); DrawListUnmark(); }

    /// <summary>What it does now, for the window.</summary>
    private string DrawListText()
    {
        if (!config.DrawListFaster) return "off";
        if (drawListHeld) return "left out this time: the game ended in its first seconds with it the last time. Untick the box and tick it again to try it once more";
        if (drawList.Problem.Length > 0) return "not with this version of the game: " + drawList.Problem;
        if (!drawList.Running) return AddonMinorNow < DrawListAddon ? "waits for the newer add-on" : "in a moment";
        var s = drawList.Says;
        var list = $"{s[5]:0} draws and other steps in {s[6]:0} lists";
        if (s[3] < 0f) return "the two ways are being compared, in turn from frame to frame: " + list;
        return (s[1] > 0f ? "with ours" : "the game's own way, which is quicker here") + $": {s[2] / 1000f:0.00} ms of the main thread a frame the game's way, {s[3] / 1000f:0.00} with ours; " + list
            + (s[0] > 1f ? "; being compared again" : "");
    }

    private static bool DrawDrawList(Plugin p, Configuration c)
    {
        var changed = Ui.Checkbox("The game's draw list sorted faster##drawlist", ref c.DrawListFaster);
        if (ImGui.IsItemHovered()) Ui.Tip("At the end of each frame the game's main thread puts everything it draws in order. On: Lightwarden does that in a faster way, and the list comes out exactly the "
            + "same. Both ways are compared in your game, and the quicker one stays.\nSaves up to 0.3 ms a frame of the game's main thread in a crowd.");
        if (c.DrawListFaster && Ui.ShowExp) ImGui.TextDisabled("Now: " + p.DrawListText() + ".");
        return changed;
    }
}
