using Dalamud.Hooking;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Graphics.Environment;

namespace Lightwarden;

// Hooks the game's environment update (the function that fills in EnvState: sun, moon and
// ambient colours, fog, clouds...). Lighting colours have to be changed right here: the
// renderer derives its light values from EnvState before the scene render, so writes made
// later in the frame have no effect. Same function Brio hooks for its Advanced panel
// (signature from Brio, Etheirys/Brio).
internal sealed unsafe class EnvHook : IDisposable
{
    // (plugin 1.23) found by the game-memory self-test (probe env.state_update: the whole function, a member-by-member copy of
    // EnvState, so its pattern also vouches for the EnvState layout the lighting controls write; Brio's signature is its start,
    // "0F 10 42 08 0F 11 41 08 F2 0F 10 4A 18"); 7.58 and the Oct 16 build: 0x69800.

    private delegate nint UpdateEnvironmentDelegate(byte* to, byte* from);
    private readonly Hook<UpdateEnvironmentDelegate>? hook;
    // (plugin 1.171.2) the game's ease of one environment state toward another, in place ((1 - t) x to + t x from for each value; probe
    // env.state_ease): the environment set's state eases toward its fresh values while the weather changes, and the lighting controls
    // keep their scaled values out of it (LightingControls.BeforeEase). Optional: without it the lighting controls work as before.
    private delegate nint EaseEnvironmentDelegate(byte* to, byte* from, float t);
    private readonly Hook<EaseEnvironmentDelegate>? easeHook;

    /// <summary>Where EnvManager's live environment state starts (and its size).</summary>
    public const int EnvStateOffset = 0x58, EnvStateSize = 0x2F8;
    /// <summary>Lighting controls: called around every call (to, from, live EnvState or null).</summary>
    public LightingControls? Lighting { get; set; }
    public bool Installed => hook != null;
    public string Status { get; } = "";
    /// <summary>(plugin 1.171.2) The second hook's state ("Ready", or why not).</summary>
    public string EaseStatus { get; } = "";
    public long EaseCalls { get; private set; }
    public long Calls { get; private set; }
    /// <summary>The lighting controls threw in the hook and were dropped for this session; logged once
    /// (plugin 0.62.x: silently before), shown in the Lighting page and in Diagnostics.</summary>
    public bool LightingFailed { get; private set; }

    private void LightingFailure(Exception ex)
    {
        Lighting = null;
        if (LightingFailed) return;
        LightingFailed = true;
        Plugin.Log.Error(ex, "Lightwarden: the lighting controls failed in the game's environment update; they're off for this session.");
    }

    public EnvHook(IGameInteropProvider interop, GameSelfTest selfTest)
    {
        if (!selfTest.Ok(GameFeature.Lighting)) { Status = selfTest.Off(GameFeature.Lighting); return; }
        try
        {
            var address = selfTest.Live("env.state_update");
            if (address == 0) throw new InvalidOperationException("the environment update wasn't found.");
            hook = interop.HookFromAddress<UpdateEnvironmentDelegate>(address, Detour);
            hook.Enable();
            Status = "Ready";
        }
        catch (Exception ex)
        {
            hook?.Dispose();
            hook = null;
            Status = "Not found: " + ex.Message;
        }
        // (plugin 1.171.2) the ease, only beside the update (the lighting controls' bookkeeping is the update hook's)
        if (hook == null) { EaseStatus = "Off: the environment update isn't hooked."; return; }
        if (!selfTest.Ok(GameFeature.LightingEase)) { EaseStatus = selfTest.Off(GameFeature.LightingEase); return; }
        try
        {
            var address = selfTest.Live("env.state_ease");
            if (address == 0) throw new InvalidOperationException("the environment's ease wasn't found.");
            easeHook = interop.HookFromAddress<EaseEnvironmentDelegate>(address, EaseDetour);
            easeHook.Enable();
            EaseStatus = "Ready";
        }
        catch (Exception ex)
        {
            easeHook?.Dispose();
            easeHook = null;
            EaseStatus = "Not found: " + ex.Message;
        }
    }

    private nint EaseDetour(byte* to, byte* from, float t)
    {
        var handled = false;
        byte* live = null;
        try
        {
            var env = EnvManager.Instance();
            if (env != null) live = (byte*)env + EnvStateOffset;
            handled = Lighting?.BeforeEase(to, from, live) ?? false;
        }
        catch (Exception ex) { LightingFailure(ex); }

        var result = easeHook!.Original(to, from, t);
        EaseCalls++;
        if (handled)
        {
            try { Lighting?.AfterEase(to, from); }
            catch (Exception ex) { LightingFailure(ex); }
        }
        return result;
    }

    private nint Detour(byte* to, byte* from)
    {
        byte* live = null;
        try
        {
            var env = EnvManager.Instance();
            if (env != null) live = (byte*)env + EnvStateOffset;
            Lighting?.BeforeEnvCall(to, from, live);
        }
        catch (Exception ex) { LightingFailure(ex); }

        var result = hook!.Original(to, from);
        Calls++;
        try
        {
            Lighting?.AfterEnvCall(to, from, live);
        }
        catch (Exception ex) { LightingFailure(ex); }
        return result;
    }

    public static byte* LiveState()
    {
        var env = EnvManager.Instance();
        return env != null ? (byte*)env + EnvStateOffset : null;
    }

    public void Dispose()
    {
        Lighting = null;
        easeHook?.Disable();
        easeHook?.Dispose();
        hook?.Disable();
        hook?.Dispose();
    }
}
