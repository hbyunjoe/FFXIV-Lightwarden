using System.Runtime.InteropServices;
using System;
using Dalamud.Bindings.ImGui;

namespace Lightwarden;

internal sealed unsafe class GameCopies
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern nint GetModuleHandleW(string name);
    private delegate* unmanaged<uint, uint*, void> ask;
    private long looked;
    /// <summary>Last frame: copies of a depth left out, of the scene made smaller, for nobody, for what Lightwarden's own stands in for.</summary>
    public readonly uint[] Did = new uint[4];
    public bool Known => ask != null;

    /// <summary>Each frame update, on the game's main thread.</summary>
    public void Frame(bool on)
    {
        if (ask == null)
        {
            var t = Environment.TickCount64;
            if (t - looked < 1000) return;
            looked = t;
            var m = GetModuleHandleW("Lightwarden.addon64");
            if (m == 0 || !NativeLibrary.TryGetExport(m, "LightwardenCopies", out var a)) return;
            ask = (delegate* unmanaged<uint, uint*, void>)a;
        }
        fixed (uint* p = Did) ask(on ? 1u : 0u, p);
    }
}

public sealed partial class Plugin
{
    private readonly GameCopies gameCopies = new();

    /// <summary>Each frame update.</summary>
    private void GameCopiesFrame() => gameCopies.Frame(LwOn && config.CopiesRead);
    /// <summary>The plugin goes.</summary>
    private void GameCopiesEnd() => gameCopies.Frame(false);

    private static bool DrawGameCopies(Plugin p, Configuration c)
    {
        var changed = Ui.Checkbox("Make only the copies that something reads##copies", ref c.CopiesRead);
        if (ImGui.IsItemHovered()) Ui.Tip("The game copies whole pictures some ten times a frame: some of them twice, some for nobody, and the scene at the screen's size although DLSS or FSR draws it smaller.\n"
            + "On: only what something reads is copied, and of the scene only the part it fills. The picture stays the same.\nSaves the card some 0.2 ms a frame at 3440 x 1440.");
        var d = p.gameCopies.Did;
        if (c.CopiesRead && Ui.ShowExp && p.gameCopies.Known) ImGui.TextDisabled($"Now: last frame {d[0] + d[2] + d[3]} left out, {d[1]} made smaller.");
        return changed;
    }
}
