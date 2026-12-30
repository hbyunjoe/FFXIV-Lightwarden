using System;
using System.IO;
using System.Runtime.InteropServices;
using Dalamud.Bindings.ImGui;
using Dalamud.Hooking;
using Dalamud.Plugin.Services;

namespace Lightwarden;

internal sealed unsafe class JointMemory : IDisposable
{
    private delegate nint LoadDelegate(nint buffer, uint from, uint size, uint how);
    private const string JobStarts = "48 89 5C 24 20 55 56 41 54 41 55 41 57 48 8D AC 24 20 FF FF FF 48 81 EC E0 01 00 00 48 8B 05 ?? ?? ?? ?? 48 33 C4 48 89 45 30 0F B6 81 CC 00 00 00 48 8B D9";
    private const string FourByTurns = "41 8B 85 84 83 03 00 48 8B B4 24 90 00 00 00 FF C0 83 E0 03 41 89 85 84 83 03 00";
    private const string SendStarts = "45 85 C0 0F 84 ?? ?? ?? ?? 48 89 7C 24 ?? 41 56 48 83 EC 40 4C 8B B1 B8 17 00 00 48 8B FA 48 89 5C 24 ?? 48 89 6C 24 ?? 33 ED";
    private const int JobSize = 1565, JobAsks = 154, LoadSize = 186, LoadTurn = 55, SendSize = 217;
    private const ulong JobSum = 0x55DCD8F3E8567973, LoadSum = 0x41A7D2EFCFCAE9DA, SendSum = 0x2CDDD365CD236438;
    private static readonly int[] JobAddresses = [31, 96, 154, 315, 472, 542, 551, 558, 570, 581, 635, 756, 855, 867, 1464, 1537], LoadAddresses = [55, 105, 133], SendAddresses = [72, 127, 172];

    private const string MakeStarts = "48 89 5C 24 20 55 56 57 41 54 41 55 41 56 41 57 48 8B EC 48 81 EC 80 00 00 00 48 8B 05 ?? ?? ?? ?? 48 33 C4 48 89 45 F8";
    private const string LetGoStarts = "48 89 6C 24 18 57 48 83 EC 20 48 8B 91 88 00 00 00 33 ED 48 8B F9 48 85 D2 74 18 48 8B 05";
    private const int MakeSize = 798, LetGoSize = 292;
    private const ulong MakeSum = 0x93F4AF4174A7E7FC, LetGoSum = 0xA3C070E9A7AABEA4;
    private static readonly int[] MakeAddresses = [29, 213, 347, 467, 659, 767], LetGoAddresses = [30, 257];

    private Hook<LoadDelegate>? hook;
    private delegate* unmanaged<nint, nint, nint, nint> lead;
    private delegate* unmanaged<ulong*, void> numbers;
    private delegate* unmanaged<uint, void> together;
    private delegate* unmanaged<uint*, void> togetherNumbers;
    private byte* load, back, turn;
    private bool makers;
    private bool tried, made;
    private long next, frames;
    private ulong keptWas, askedWas;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern nint GetModuleHandleW(string name);

    /// <summary>Why it can't be done with this version of the game ("" it can, or it wasn't tried yet).</summary>
    public string Problem { get; private set; } = "";
    /// <summary>The same for the joints in one place.</summary>
    public string TogetherProblem { get; private set; } = "";
    public bool TogetherRuns { get; private set; }
    public bool Running { get; private set; }
    public bool Counted { get; private set; }
    public float Kept { get; private set; }
    public float Asked { get; private set; }

    /// <summary>Whether the add-on and the game's places are there (the add-on not yet, or another one: looked for again).</summary>
    public bool Found(ISigScanner scanner)
    {
        if (!tried && Doors())
        {
            tried = true;
            try { Find(scanner, out load, out back, out turn); }
            catch (Exception ex) { load = null; Problem = ex.Message; }
            Plugin.Log.Information("Lightwarden: people's joints: " + (load != null ? "they can keep their memory." : "their memory goes the game's way: " + Problem + "."));
            try
            {
                if (together == null) throw new InvalidOperationException("the add-on is an older one");
                Makers(scanner);
                makers = true;
            }
            catch (Exception ex) { TogetherProblem = ex.Message; }
            Plugin.Log.Information("Lightwarden: people's joints: " + (makers ? "they can go to the card in one piece." : "each goes to the card by itself: " + TogetherProblem + "."));
        }
        return load != null || makers;
    }

    /// <summary>The game's two functions that make such a buffer and let go of it.</summary>
    internal static void Makers(ISigScanner scanner)
    {
        if (!SunTurns.Same(scanner, (byte*)scanner.ScanText(MakeStarts), MakeSize, MakeAddresses, MakeSum)) throw new InvalidOperationException("the way their buffers are made isn't the one that was read");
        if (!SunTurns.Same(scanner, (byte*)scanner.ScanText(LetGoStarts), LetGoSize, LetGoAddresses, LetGoSum)) throw new InvalidOperationException("the way their buffers go isn't the one that was read");
    }

    /// <summary>Each frame update.</summary>
    public void Together(bool want)
    {
        want = want && makers;
        if (want == TogetherRuns || together == null) return;
        TogetherRuns = want;
        together(want ? 1u : 0u);
    }

    /// <summary>1 it runs, 2 not possible with this card or its driver; how many have their place; how many went in one go last frame.</summary>
    public (uint State, uint Placed, uint Sent) TogetherNumbers()
    {
        var n = stackalloc uint[3];
        n[0] = n[1] = n[2] = 0;
        if (togetherNumbers != null) togetherNumbers(n);
        return (n[0], n[1], n[2]);
    }

    /// <summary>Each frame update, on the game's main thread (the joints' work isn't under way then).</summary>
    public void Frame(bool want, IGameInteropProvider interop)
    {
        if (want && !made && load != null)
        {
            made = true;
            try { Make(interop); }
            catch (Exception ex) { Problem = ex.Message; Drop(); }
        }
        if (hook == null) return;
        if (want != Running)
        {
            if (want) hook.Enable(); else hook.Disable();
            Running = want; Counted = false; next = 0;
        }
        if (Running) Count();
    }

    private void Count()
    {
        frames++;
        var now = Environment.TickCount64;
        if (now < next) return;
        var n = stackalloc ulong[2];
        numbers(n);
        if (next != 0) { Kept = (n[0] - keptWas) / (float)frames; Asked = (n[1] - askedWas) / (float)frames; Counted = true; }
        keptWas = n[0]; askedWas = n[1]; frames = 0; next = now + 1000;
    }

    private bool Doors()
    {
        if (lead != null) return true;
        var m = GetModuleHandleW("Lightwarden.addon64");
        if (m == 0 || !NativeLibrary.TryGetExport(m, "LightwardenJointsLead", out var l) || !NativeLibrary.TryGetExport(m, "LightwardenJointsNumbers", out var n)) return false;
        if (NativeLibrary.TryGetExport(m, "LightwardenJointsTogether", out var t) && NativeLibrary.TryGetExport(m, "LightwardenJointsTogetherNumbers", out var tn))
        {
            together = (delegate* unmanaged<uint, void>)t; togetherNumbers = (delegate* unmanaged<uint*, void>)tn;
        }
        lead = (delegate* unmanaged<nint, nint, nint, nint>)l; numbers = (delegate* unmanaged<ulong*, void>)n;
        return true;
    }

    private static byte* Called(byte* four) => four + 4 + *(int*)four;

    /// <summary>The game's function, where the joints' work goes on after it, and the number of a buffer's three on the card that is this frame's.</summary>
    internal static void Find(ISigScanner scanner, out byte* load, out byte* back, out byte* turn)
    {
        var job = (byte*)scanner.ScanText(JobStarts);
        if (!SunTurns.Same(scanner, job, JobSize, JobAddresses, JobSum)) throw new InvalidOperationException("the joints' work isn't the one that was read");
        back = job + JobAsks + 4;
        load = Called(job + JobAsks);
        if (!SunTurns.Same(scanner, load, LoadSize, LoadAddresses, LoadSum)) throw new InvalidOperationException("the way to that memory isn't the one that was read");
        turn = Called(load + LoadTurn);
        if (scanner.ScanText(FourByTurns) == 0) throw new InvalidOperationException("the four by turns weren't found");
        if (!SunTurns.Same(scanner, (byte*)scanner.ScanText(SendStarts), SendSize, SendAddresses, SendSum)) throw new InvalidOperationException("the way they are sent isn't the one that was read");
    }

    private void Make(IGameInteropProvider interop)
    {
        hook = interop.HookFromAddress<LoadDelegate>((nint)load, Marshal.GetDelegateForFunctionPointer<LoadDelegate>(lead(0, 0, 0)));
        lead(Marshal.GetFunctionPointerForDelegate(hook.Original), (nint)back, (nint)turn);
    }

    private void Drop() { hook?.Dispose(); hook = null; Running = false; }
    public void Dispose() { Together(false); Drop(); }
}

public sealed partial class Plugin
{
    private readonly JointMemory joints = new();
    private string? jointsMark;
    private bool jointsHeld;
    private double jointsLeft;
    private long jointsTick;
    private int jointsAsked;

    /// <summary>Each frame update.</summary>
    private void JointsFrame()
    {
        var asked = (config.JointsKeepMemory ? 1 : 0) | (config.JointsTogether ? 2 : 0);
        if (jointsMark != null && (asked == 0 || jointsHeld && (asked & ~jointsAsked) != 0)) { JointsUnmark(); jointsMark = null; jointsHeld = false; }
        jointsAsked = asked;
        if (LwOn && asked != 0 && jointsMark == null && joints.Found(Scanner))
        {
            jointsMark = Path.Combine(LwData.Folder.Length > 0 ? LwData.Folder : GameDir.Folder, "joints-first-seconds.txt");
            try
            {
                jointsHeld = File.Exists(jointsMark);
                if (jointsHeld) { File.Delete(jointsMark); Log.Warning("Lightwarden: people's joints go the game's way this time: the game ended in its first seconds with ours the last time."); }
                else { File.WriteAllText(jointsMark, "Lightwarden: here while the first seconds of \"People's joints keep their memory\" and \"People's joints in one place\" last."); jointsLeft = 15.0; }
            }
            catch (Exception ex) { Log.Debug(ex, "Lightwarden: its mark couldn't be kept."); }
        }
        var go = LwOn && jointsMark != null && !jointsHeld;
        joints.Frame(go && config.JointsKeepMemory, Interop);
        joints.Together(go && config.JointsTogether);
        if (jointsLeft > 0.0 && (!config.JointsKeepMemory || joints.Problem.Length > 0) && (!config.JointsTogether || joints.TogetherProblem.Length > 0)) JointsUnmark();
        var now = Environment.TickCount64;
        if (jointsLeft > 0.0 && (joints.Running || joints.TogetherRuns) && Client.IsLoggedIn && (jointsLeft -= Math.Min(now - jointsTick, 100) * 0.001) <= 0.0) JointsUnmark();
        jointsTick = now;
    }
    private void JointsUnmark()
    {
        if (jointsMark == null || jointsHeld) return;
        jointsLeft = 0.0;
        try { File.Delete(jointsMark); } catch (Exception ex) { Log.Debug(ex, "Lightwarden: its mark couldn't be taken away."); }
    }
    private void JointsEnd() { joints.Dispose(); JointsUnmark(); }

    /// <summary>What it does now, for the window.</summary>
    private string JointsText()
    {
        if (!config.JointsKeepMemory) return "off";
        if (jointsHeld) return "left out this time: the game ended in its first seconds with it the last time. Untick the box and tick it again to try it once more";
        if (joints.Problem.Length > 0) return "not with this version of the game: " + joints.Problem;
        if (!joints.Counted) return "in a moment";
        return $"{joints.Kept:N0} pieces a frame used again, {joints.Asked:N0} asked for anew";
    }

    private string JointsTogetherText()
    {
        if (!config.JointsTogether) return "off";
        if (jointsHeld) return "left out this time: the game ended in its first seconds with it the last time. Untick the box and tick it again to try it once more";
        if (joints.TogetherProblem.Length > 0) return "not with this version of the game: " + joints.TogetherProblem;
        if (!config.FrameAhead) return "waits for \"Prepare the next frame ahead\"";
        var (state, placed, sent) = joints.TogetherNumbers();
        return state == 2 ? "not possible with this card's driver" : state == 0 || placed == 0 ? "in a moment" : $"{sent:N0} went in one go last frame, {placed:N0} have their place";
    }

    private static bool DrawJoints(Plugin p, Configuration c)
    {
        var changed = Ui.Checkbox("People's joints keep their memory##joints", ref c.JointsKeepMemory);
        if (ImGui.IsItemHovered()) Ui.Tip("In a crowd a dozen of the game's threads work out people's joints, and for each part of each person they give a piece of memory back and ask for another one like it, "
            + "one thread at a time: mostly they wait for one another. On: a piece that nobody drew from is used again. The picture stays the same.\nSaves up to 3 ms a frame of the game's main thread in a crowd; costs nothing.");
        if (c.JointsKeepMemory && Ui.ShowExp) ImGui.TextDisabled("Now: " + p.JointsText() + ".");
        changed |= Ui.Checkbox("People's joints in one place##jointsplace", ref c.JointsTogether);
        if (ImGui.IsItemHovered()) Ui.Tip("The game sends the joints of each part of each person to the card by itself, more than a thousand times a frame in a crowd. On: all of them go in one piece, and one small step "
            + "on the card lays them at their places. The picture stays the same.\nSaves up to 3 ms a frame of the drawing thread in a crowd, or 4 ms of the card; costs nothing (some 30 MB of its memory).");
        if (c.JointsTogether && Ui.ShowExp) ImGui.TextDisabled("Now: " + p.JointsTogetherText() + ".");
        return changed;
    }
}
