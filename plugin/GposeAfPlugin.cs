using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace Lightwarden;

// (plugin 1.160) "Focus in GPose": face / eye autofocus, the plugin's side (GposeAf.cs has the logic):
// the middle mouse is read in the plugin's draw (ImGui and Windows' own view, on the picture only), its gestures go to the frame
// update, which runs GposeAf on this frame's characters and the depth map (both asked for in GPose only while this is chosen) and
// publishes through GposeFocusNow. While it is chosen in GPose, Dalamud is asked not to hide the plugin's drawing (GPose, the game's
// UI hidden), so the mouse still reaches it; Lightwarden's window, if open, then stays up too.
public sealed partial class Plugin
{
    internal readonly GposeAf gposeAf = new();
    internal bool gposeAfBroken;
    private bool gposeAfWasOn, gposeAfDrawFailed, gposeAfDrawWasOn;
    private volatile bool gposeAfActive;
    private readonly PickInput gposeAfIn = new();
    private readonly List<PickInput.Gesture> gposeAfDrawn = new();
    private readonly object gposeAfLock = new();
    private readonly List<PickInput.Gesture> gposeAfQueue = new();
    private readonly List<PickInput.Gesture> gposeAfTaken = new();
    private GposeAfMarks gposeAfMarks;
    private bool uiHideOptOut, gposeAfUiOptOut;   // (for UiHideFrame)
    private static readonly PickProject PickProjectFn = FocusScene.ToScreen;

    private struct GposeAfMarks
    {
        public PickKind Kind;
        public bool Lost, Locked;
        public Vector2 Uv;
        public float Size;
        public double Until;
    }

    /// <summary>Chosen, in GPose, with the camera read: the scene and the depth map are wanted.</summary>
    private bool GposeAfWanted => config.Enabled && config.GposeFocus == 3 && state == "GPose" && !gposeAfBroken && haveSnapshot && current.HasLens;

    /// <summary>(1.160) Once a frame on the game's thread: Dalamud's own hiding
    /// of the plugin's drawing lifted in GPose while this is chosen (the draw reads the middle mouse), and while alsoOut asks (the
    /// caller's own reason). Never throws.</summary>
    private void UiHideFrame(bool alsoOut)
    {
        var gpOut = config.Enabled && config.GposeFocus == 3 && state == "GPose" && !gposeAfBroken;
        if (gpOut != gposeAfUiOptOut)
        {
            gposeAfUiOptOut = gpOut;
            try { PluginInterface.UiBuilder.DisableGposeUiHide = gpOut; }
            catch (Exception ex) { Log.Warning($"Lightwarden: the GPose autofocus couldn't keep the drawing up in GPose: {ex.Message}"); }
        }
        var optOut = alsoOut || gpOut;
        if (optOut != uiHideOptOut)
        {
            uiHideOptOut = optOut;
            try { PluginInterface.UiBuilder.DisableCutsceneUiHide = optOut; PluginInterface.UiBuilder.DisableUserUiHide = optOut; }
            catch (Exception ex) { Log.Warning($"Lightwarden: couldn't keep the plugin's drawing up while the game hides it: {ex.Message}"); }
        }
    }

    /// <summary>Once a frame on the game's thread, after the depth map is read. Never throws.</summary>
    private void GposeAfFrame()
    {
        var on = GposeAfWanted;
        gposeAfActive = on;
        if (!on)
        {
            if (gposeAfWasOn) { gposeAf.Reset(); gposeAfWasOn = false; }
            if (gposeAfQueue.Count > 0) lock (gposeAfLock) gposeAfQueue.Clear();
            return;
        }
        gposeAfWasOn = true;
        try
        {
            var t = afClock.Elapsed.TotalSeconds;
            var cam = new PickCam(current.CameraOrigin, current.CameraLookAt, current.FoV, current.AspectRatio, PickProjectFn);
            var mapOk = depthHave && depthMap.Matches(cam.Pos, cam.Fwd, cam.TanH);
            lock (gposeAfLock)
            {
                gposeAfTaken.Clear();
                gposeAfTaken.AddRange(gposeAfQueue);
                gposeAfQueue.Clear();
            }
            gposeAf.Update(t, cam, focusScene.Chars.AsSpan(0, focusScene.Count), depthHave ? depthMap : null, mapOk,
                System.Runtime.InteropServices.CollectionsMarshal.AsSpan(gposeAfTaken), Math.Clamp(config.GposeAfRack, 0.05f, 2f), true);
            lock (gposeAfLock)
                gposeAfMarks = new GposeAfMarks
                {
                    Kind = gposeAf.Kind, Lost = gposeAf.Lost, Locked = gposeAf.State != GposeAf.Lock.Auto,
                    Uv = gposeAf.MarkUv, Size = gposeAf.MarkSize, Until = gposeAf.MarkUntil,
                };
        }
        catch (Exception ex)
        {
            gposeAfBroken = true; gposeAfActive = false; gposeAf.Reset();
            Log.Error(ex, "Lightwarden: the GPose face / eye autofocus failed; it's off for this session (GPose focuses as before).");
        }
    }

    /// <summary>What GposeFocusNow publishes for it: a distance, else a point on the screen, else nothing.</summary>
    private Vector4 GposeAfPublished()
    {
        if (!gposeAfActive) return default;
        if (gposeAf.Valid) return new Vector4(2f, 0f, 0f, gposeAf.Focus);
        if (gposeAf.UsePoint) return new Vector4(1f, Math.Clamp(gposeAf.PointUv.X, 0f, 1f), Math.Clamp(gposeAf.PointUv.Y, 0f, 1f), GposeAf.CentreArea);
        return default;
    }

    /// <summary>The draw: the middle button on the picture, and the mark. Nothing but a bool while it isn't acting.</summary>
    private void DrawGposeAf()
    {
        try
        {
            var raw = RawMouse.Read();
            var down = ImGui.IsMouseDown(ImGuiMouseButton.Middle) || (raw.Ok && raw.Middle);
            if (!gposeAfActive)
            {
                gposeAfIn.Idle(down);
                if (gposeAfDrawWasOn) { gposeAfDrawWasOn = false; lock (gposeAfLock) gposeAfQueue.Clear(); }
                return;
            }
            gposeAfDrawWasOn = true;
            var now = afClock.Elapsed.TotalSeconds;
            var ds = ImGui.GetIO().DisplaySize;
            var m = RawMouse.Pointer(raw, ImGui.GetMousePos(), ds, ImGui.IsWindowHovered(ImGuiHoveredFlags.AnyWindow), out var onPic);
            var ok = ds.X > 0f && ds.Y > 0f && float.IsFinite(m.X) && float.IsFinite(m.Y) && m.X >= 0f && m.Y >= 0f && m.X < ds.X && m.Y < ds.Y;
            gposeAfDrawn.Clear();
            gposeAfIn.Step(now, down, m, ds, ok && onPic, gposeAfDrawn);
            GposeAfMarks marks;
            lock (gposeAfLock)
            {
                gposeAfQueue.AddRange(gposeAfDrawn);
                if (gposeAfQueue.Count > 64) gposeAfQueue.RemoveRange(0, gposeAfQueue.Count - 64);
                marks = gposeAfMarks;
            }
            var show = config.GposeAfMarkUp || now < marks.Until;
            if (!show || marks.Kind == PickKind.None || !(marks.Uv.X >= 0f && marks.Uv.X <= 1f && marks.Uv.Y >= 0f && marks.Uv.Y <= 1f)) return;
            var a = config.GposeAfMarkUp ? 1f : (float)Math.Clamp((marks.Until - now) / 0.4, 0.0, 1.0);
            var dl = ImGui.GetForegroundDrawList();
            var dark = ImGui.GetColorU32(new Vector4(0f, 0f, 0f, 0.5f * a));
            // locked: yellow, as the GPose point's mark; auto: white; not seen now: grey
            var light = ImGui.GetColorU32(marks.Lost ? new Vector4(0.6f, 0.6f, 0.6f, 0.6f * a)
                : marks.Locked ? new Vector4(1f, 0.95f, 0.2f, 0.85f * a) : new Vector4(1f, 1f, 1f, 0.75f * a));
            var c = marks.Uv * ds;
            if (marks.Kind == PickKind.Point)
            {
                const float r = 7f;
                foreach (var (w, col) in new[] { (3f, dark), (1.25f, light) })
                {
                    dl.AddLine(c + new Vector2(-r, 0f), c + new Vector2(r, 0f), col, w);
                    dl.AddLine(c + new Vector2(0f, -r), c + new Vector2(0f, r), col, w);
                }
                return;
            }
            var h = Math.Clamp(marks.Size * ds.Y, 7f, 90f);
            var d = new Vector2(h, h);
            dl.AddRect(c - d, c + d, dark, 0f, ImDrawFlags.None, 3f);
            dl.AddRect(c - d, c + d, light, 0f, ImDrawFlags.None, 1.25f);
        }
        catch (Exception ex)
        {
            if (!gposeAfDrawFailed) Log.Warning($"Lightwarden: the GPose face / eye autofocus: reading the mouse or drawing its mark failed: {ex.Message}");
            gposeAfDrawFailed = true;
        }
    }

    /// <summary>The status line's "what": who or where it focuses now.</summary>
    internal string GposeAfWhat()
    {
        if (gposeAfBroken) return "stopped after an error (see the Dalamud log)";
        if (!gposeAfActive) return "waiting for the camera";
        var a = gposeAf;
        var who = a.Name >= 0 && a.Name < focusScene.Names.Count && focusScene.Names[a.Name].Length > 0 ? focusScene.Names[a.Name] + "'s" : "a";
        var on = a.Kind switch
        {
            PickKind.Face => $"{who} eye",
            PickKind.Hand => $"{who} hand",
            PickKind.Point => a.State == GposeAf.Lock.Screen ? "a point on the screen" : "a spot in the scene",
            _ => "the centre (no face found)",
        };
        var how = a.State == GposeAf.Lock.Auto ? "auto, on " : "locked on ";
        return how + on + (a.Lost ? " (not seen now, holding)" : "") + (a.Valid ? $" at {a.Focus:0.00} m" : "");
    }

    private sealed partial class BridgeWindow
    {
        // the Camera page, under "Focus in GPose" when the face / eye autofocus is chosen
        private static bool DrawGposeAfSettings(Plugin p, Configuration c)
        {
            var changed = false;
            ImGui.PushTextWrapPos(0f);
            ImGui.TextDisabled("Auto picks the best face. Middle-click a face, a hand or anything else to lock it; double middle-click for auto again.");
            ImGui.PopTextWrapPos();
            var r = float.IsFinite(c.GposeAfRack) ? Math.Clamp(c.GposeAfRack, 0.05f, 2f) : 0.35f;
            ImGui.SetNextItemWidth(260);
            if (ImGui.SliderFloat("Rack time (s)##gpaf", ref r, 0.05f, 2f, "%.2f")) { c.GposeAfRack = r; changed = true; }
            if (ImGui.IsItemHovered()) Ui.Tip("How long the focus takes to move to a new subject. Short is snappy, long is cinematic.\n"
                + "Cost: next to nothing.");
            changed |= ImGui.Checkbox("Keep the mark up##gpaf", ref c.GposeAfMarkUp);
            if (ImGui.IsItemHovered()) Ui.Tip("Off: the box shows for a moment when the subject changes. On: it stays (untick it for screenshots).\n"
                + "Cost: none.");
            if (p.gposeAfBroken) WarnText("It stopped after an error (see the Dalamud log); it comes back when Lightwarden reloads.");
            return changed;
        }
    }
}
