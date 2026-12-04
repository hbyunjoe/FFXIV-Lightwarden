using System.Numerics;
using System.Runtime.InteropServices;

namespace Lightwarden;

// (1.78.2) The mouse as Windows reports it, for the plugin's "click on the picture" things (the GPose autofocus's middle button, the
// Camera page's Pick, the lamp's Pick on screen). Through ImGui alone they failed for him: the game keeps the clicks that land outside
// Dalamud's windows, and ImGui's pointer stays where it last was over a window (so a pick took the spot where the button was, and the
// middle button was never seen). Here the buttons come from GetAsyncKeyState and the pointer from GetCursorPos, in the game window's own
// pixels, only while the game's window is the one in front. Nothing is hooked, nothing is written: it reads.
internal static class RawMouse
{
    [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] private static extern bool ScreenToClient(nint hWnd, ref POINT p);
    [DllImport("user32.dll")] private static extern bool GetClientRect(nint hWnd, out RECT r);
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint hWnd, out uint processId);

    /// <summary>One look at the mouse. Ok is false when the game isn't the window in front or the pointer can't be read; then use ImGui's.</summary>
    internal readonly struct Sample
    {
        public readonly bool Ok, Left, Middle;
        public readonly Vector2 Uv;      // the pointer over the game window's client area, 0..1 (outside it is below 0 or above 1)
        public Sample(bool ok, bool left, bool middle, Vector2 uv) { Ok = ok; Left = left; Middle = middle; Uv = uv; }
    }

    public static Sample Read()
    {
        try
        {
            var w = GetForegroundWindow();
            if (w == 0) return default;
            GetWindowThreadProcessId(w, out var pid);
            if (pid != (uint)Environment.ProcessId) return default;
            if (!GetCursorPos(out var p) || !ScreenToClient(w, ref p) || !GetClientRect(w, out var r)) return default;
            var cw = r.Right - r.Left; var ch = r.Bottom - r.Top;
            if (cw <= 0 || ch <= 0) return default;
            return new Sample(true, (GetAsyncKeyState(0x01) & 0x8000) != 0, (GetAsyncKeyState(0x04) & 0x8000) != 0,
                new Vector2((p.X + 0.5f) / cw, (p.Y + 0.5f) / ch));
        }
        catch { return default; }
    }

    /// <summary>
    /// The pointer in ImGui's pixels and whether it is over one of Dalamud's windows. ImGui's own pointer is trusted only when it agrees
    /// with Windows' (it tracks the pointer while it is over a window); when they differ the pointer is out on the picture.
    /// </summary>
    public static Vector2 Pointer(in Sample s, Vector2 imguiPos, Vector2 ds, bool imguiHover, out bool onPicture)
    {
        if (!s.Ok) { onPicture = !imguiHover; return imguiPos; }
        var m = s.Uv * ds;
        var agree = Vector2.Distance(m, imguiPos) <= 3f;
        onPicture = !(agree && imguiHover);
        return m;
    }
}
