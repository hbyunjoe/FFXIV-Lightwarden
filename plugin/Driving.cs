using System;
using System.IO;
using System.Runtime.InteropServices;
using Dalamud.Bindings.ImGui;
using KernelDevice = FFXIVClientStructs.FFXIV.Client.Graphics.Kernel.Device;

namespace Lightwarden;

public sealed unsafe partial class Plugin
{
    internal const int DrivingAddon = 40098;
    private delegate* unmanaged<nint, uint, float*, byte*> driving;
    private readonly float[] drivingSays = new float[9];
    private string drivingWhy = "";
    private string? drivingMark;
    private bool drivingHeld;
    private double drivingLeft;
    private delegate* unmanaged<uint, float*, byte*> lessDelay;
    private readonly float[] lessDelaySays = [0f, -1f, -1f, 0f];
    private string lessDelayWhy = "";
    private long lessDelaySeen;
    private long drivingTick;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, EntryPoint = "GetModuleHandleW")] private static extern nint DrivingModule(string name);

    /// <summary>Each frame update.</summary>
    private void DrivingFrame()
    {
        if (driving == null)
        {
            if (AddonMinorNow < DrivingAddon) return;
            var m = DrivingModule("Lightwarden.addon64");
            if (m == 0 || !NativeLibrary.TryGetExport(m, "LightwardenDriving", out var f)) return;
            driving = (delegate* unmanaged<nint, uint, float*, byte*>)f;
        }
        if (drivingMark != null && !config.LastFlushOut) { DrivingUnmark(); drivingMark = null; drivingHeld = false; }
        if (LwOn && config.LastFlushOut && drivingMark == null)
        {
            drivingMark = Path.Combine(LwData.Folder.Length > 0 ? LwData.Folder : GameDir.Folder, "driving-first-seconds.txt");
            try
            {
                drivingHeld = File.Exists(drivingMark);
                if (drivingHeld) { File.Delete(drivingMark); Log.Warning("Lightwarden: the game waits for the driver this time: it ended in its first seconds without that the last time."); }
                else { File.WriteAllText(drivingMark, "Lightwarden: here while the first seconds of \"No waiting for the driver after the last draw\" last."); drivingLeft = 15.0; }
            }
            catch (Exception ex) { Log.Debug(ex, "Lightwarden: its mark couldn't be kept."); }
        }
        DotnetFrame();
        var d = KernelDevice.Instance();
        var on = (LwOn && config.LastFlushOut && drivingMark != null && !drivingHeld ? 1u : 0u) | (LwOn && config.LowModeFaster ? 2u : 0u);
        fixed (float* s = drivingSays)
        {
            var why = driving(d != null ? (nint)d->D3D11DeviceContext : 0, on, s);
            if (drivingSays[0] < 0f || drivingWhy.Length > 0) drivingWhy = Marshal.PtrToStringUTF8((nint)why) ?? "";
        }
        var now = Environment.TickCount64;
        if (lessDelay == null && NativeLibrary.TryGetExport(DrivingModule("Lightwarden.addon64"), "LightwardenLessDelay", out var less)) lessDelay = (delegate* unmanaged<uint, float*, byte*>)less;
        if (lessDelay != null)
            fixed (float* s = lessDelaySays)
            {
                var why = lessDelay((LwOn && config.OneAhead ? config.LateBegin ? 5u : 1u : 0u) | (now - lessDelaySeen < 2000 ? 2u : 0u), s);
                if (lessDelaySays[0] < 0f && lessDelayWhy.Length == 0) lessDelayWhy = Marshal.PtrToStringUTF8((nint)why) ?? "";
            }
        if (drivingLeft > 0.0 && drivingSays[0] > 0f && Client.IsLoggedIn && (drivingLeft -= Math.Min(now - drivingTick, 100) * 0.001) <= 0.0) DrivingUnmark();
        drivingTick = now;
    }
    private void DrivingUnmark()
    {
        if (drivingMark == null || drivingHeld) return;
        drivingLeft = 0.0;
        try { File.Delete(drivingMark); } catch (Exception ex) { Log.Debug(ex, "Lightwarden: its mark couldn't be taken away."); }
    }
    private void DrivingEnd()
    {
        if (driving != null) driving(0, 0u, null);
        driving = null;
        if (lessDelay != null) lessDelay(0u, null);
        lessDelay = null;
        DrivingUnmark();
    }

    /// <summary>What the two do now, for the window.</summary>
    private string DrivingText(int at, string one, string other)
    {
        if (at == 0 && drivingHeld) return "left alone this time: the game ended in its first seconds with it the last time. Untick the box and tick it again to try it once more";
        if (driving == null) return AddonMinorNow < DrivingAddon ? "waits for the newer add-on" : "in a moment";
        var s = drivingSays;
        if (s[at] < 0f) return at == 4 ? "not with this graphics card or driver" : drivingWhy.Length > 0 ? "not here: " + drivingWhy : "the game hasn't come to that place yet";
        var text = s[at + 1] > 0f ? other : one;
        if (s[at + 2] >= 0f) text += $"; a frame took {s[at + 2]:0.00} ms with \"{one}\", {s[at + 3]:0.00} with \"{other}\"";
        return text + (s[at] > 1f ? "; the two are being compared, in turn" : s[at + 2] < 0f ? "; they are compared once the frames have been steady for a while" : "");
    }

    /// <summary>(package 332) How old the picture is, for the window.</summary>
    private string LessDelayText()
    {
        lessDelaySeen = Environment.TickCount64;
        var s = lessDelaySays;
        if (lessDelay == null) return AddonMinorNow < 40102 ? "waits for the newer add-on" : "in a moment";
        if (s[0] < 0f) return "not here: " + lessDelayWhy;
        var text = s[2] > 0f ? $"{s[2]:0} ms from your mouse to the finished picture" : "measured in a moment";
        return text + (s[3] > 1.5f ? "; while frames are generated the game never runs further ahead anyway" : s[0] > 0f && s[3] > 0f ? $"; the game waits {s[1]:0.0} ms a frame for it" : s[0] > 0f ? "; nothing to wait for just now" : "");
    }

    private static bool DrawDriving(Plugin p, Configuration c)
    {
        var changed = Ui.Checkbox("No waiting for the driver after the last draw##lastflush", ref c.LastFlushOut);
        if (ImGui.IsItemHovered()) Ui.Tip("After its last draw the game waits until the graphics driver has caught up with all of the frame, though nothing needs it to. On: that wait is left out. Both ways are "
            + "compared in your game, and the quicker one stays.\nCost: none; at a guess it saves up to 1 ms a frame in a crowd.");
        if (c.LastFlushOut && Ui.ShowExp) ImGui.TextDisabled("Now: " + p.DrivingText(0, "waits", "left out") + ".");
        changed |= Ui.Checkbox("NVIDIA's low latency mode where it's quicker##lowmode", ref c.LowModeFaster);
        if (ImGui.IsItemHovered()) Ui.Tip("When the graphics card is the limit, NVIDIA's driver does more work of its own for every draw, and with path tracing in a crowd the frames wait for that. In its low latency "
            + "mode it doesn't. Both are compared in your game, with and without path tracing each for itself, and the quicker one stays.\nCost: none; NVIDIA cards only.");
        if (c.LowModeFaster && Ui.ShowExp) ImGui.TextDisabled("Now: " + p.DrivingText(4, "as the driver is set", "low latency mode") + ".");
        changed |= Ui.Checkbox("Less delay: the game never more than a frame ahead##oneahead", ref c.OneAhead);
        if (ImGui.IsItemHovered()) Ui.Tip("Where the graphics card is the limit, the game runs up to three frames ahead of it, and what you do shows that much later. On: the game waits until the card is through "
            + "with the frame before. With path tracing that takes up to 40 ms off, and you feel it when you turn the camera.\nCost: none that could be measured.");
        if (c.OneAhead)
        {
            ImGui.Indent();
            changed |= Ui.Checkbox("... and each frame begun only as early as the card needs it##latebegin", ref c.LateBegin);
            if (ImGui.IsItemHovered()) Ui.Tip("One frame in line is still one more than the graphics card needs. On: the game begins each frame just in time for it, so next to nothing waits in line. With path tracing "
                + "that is some 13 ms less delay on top.\nCost: none that could be measured. If frames come less evenly with it, leave it off.");
            ImGui.Unindent();
        }
        if (Ui.ShowExp) ImGui.TextDisabled("Now: " + p.LessDelayText() + ".");
        changed |= DrawDotnet(p, c);
        return changed;
    }
}
