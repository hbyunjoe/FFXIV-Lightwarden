using System;
using System.Runtime.InteropServices;
using Dalamud.Bindings.ImGui;

namespace Lightwarden;

internal sealed unsafe class CardLimit
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern nint GetModuleHandleW(string name);
    private nint module;
    private delegate* unmanaged<float> goesOn;
    private delegate* unmanaged<uint, void> beside;
    private delegate* unmanaged<float*, uint> read;
    private delegate* unmanaged<uint, float*, void> even;
    /// <summary>What the even beginnings come to.</summary>
    public readonly float[] Even = [-1f, 0f, 0f, 0f];
    private int asked = -1;
    private long looked;

    private bool Exports()
    {
        if (module != 0) return true;
        var t = Environment.TickCount64;
        if (t - looked < 1000) return false;
        looked = t;
        var m = GetModuleHandleW("Lightwarden.addon64");
        if (m == 0 || !NativeLibrary.TryGetExport(m, "LightwardenGoesOn", out var a) || !NativeLibrary.TryGetExport(m, "LightwardenBeside", out var b) ||
            !NativeLibrary.TryGetExport(m, "LightwardenLimit", out var c)) return false;
        if (NativeLibrary.TryGetExport(m, "LightwardenEven", out var e)) even = (delegate* unmanaged<uint, float*, void>)e;
        goesOn = (delegate* unmanaged<float>)a; beside = (delegate* unmanaged<uint, void>)b; read = (delegate* unmanaged<float*, uint>)c;
        module = m;
        return true;
    }

    /// <summary>Each frame update, on the game's main thread.</summary>
    public void Frame(bool passes, bool evenly)
    {
        if (!Exports()) return;
        goesOn();
        if (even != null) fixed (float* f = Even) even(evenly ? 1u : 0u, f);
        var want = passes ? 1 : 0;
        if (want != asked) { beside((uint)want); asked = want; }
    }

    /// <summary>The plugin goes.</summary>
    public void End() { if (even != null) even(0u, null); }

    /// <summary>Known or not; the card or the processor; the wait for the card in the last second (ms a frame); the small passes run beside each other last frame, and whether the driver can't.</summary>
    public bool Read(out bool card, out float wait, out int passes, out bool cannot)
    {
        card = cannot = false; wait = 0f; passes = 0;
        if (module == 0) return false;
        float w;
        var v = read(&w);
        card = (v & 2u) != 0u; cannot = (v & 4u) != 0u; passes = (int)(v >> 16); wait = w;
        return (v & 1u) != 0u;
    }
}

public sealed partial class Plugin
{
    private readonly CardLimit cardLimit = new();
    private void CardLimitEnd() => cardLimit.End();

    /// <summary>Each frame update.</summary>
    private void CardLimitFrame() => cardLimit.Frame(LwOn && config.PassesBeside, LwOn && config.FramesEven);

    /// <summary>What holds the frames back, for the window.</summary>
    private string CardLimitText()
        => !cardLimit.Read(out var card, out _, out _, out _) ? "not known yet" : card ? "the card, or a limit of the frame rate" : "the processor";

    private static bool DrawCardLimit(Plugin p, Configuration c)
    {
        var changed = Ui.Checkbox("Run the game's small compute passes side by side##beside", ref c.PassesBeside);
        if (ImGui.IsItemHovered()) Ui.Tip("The game works out where each person's gear joins in a compute pass of its own, a hundred of them one after the other in a crowd, and the card empties between any two. "
            + "On: NVIDIA's driver lets them overlap. The picture stays the same.\nSaves the card up to 0.6 ms a frame in crowds; NVIDIA cards only.");
        p.cardLimit.Read(out _, out _, out var passes, out var cannot);
        if (c.PassesBeside && Ui.ShowExp) ImGui.TextDisabled(cannot ? "Now: not with this card's driver." : $"Now: {passes:N0} of them last frame.");
        changed |= Ui.Checkbox("Frames begin evenly (test)##even", ref c.FramesEven);
        if (ImGui.IsItemHovered()) Ui.Tip("Where the card holds the frames back, the game begins them early and late by turns, up to 3 ms, though the card shows them evenly, and what moves jerks a little. "
            + "On: a frame that would begin early waits until it is due, a few milliseconds at most. It rests while frames are generated, and where the processor is the limit.\nCosts nothing: the card has a "
            + "whole frame left to draw meanwhile.");
        if (c.FramesEven && Ui.ShowExp)
        {
            var e = p.cardLimit.Even;
            ImGui.TextDisabled(e[0] < 0f || !(e[3] > 0f) ? "Now: nothing yet." : $"Now: frames of {e[3]:0.0} ms that change by {e[2]:0.0} ms from one to the next, {e[1]:0.0} without it; held {e[0]:0.0} ms a frame.");
        }
        if (Ui.ShowExp) ImGui.TextDisabled("What holds the frames back right now: " + p.CardLimitText() + ".");
        return changed;
    }
}
