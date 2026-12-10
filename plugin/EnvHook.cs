using Dalamud.Hooking;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Graphics.Environment;

namespace Lightwarden;

internal sealed unsafe class EnvHook : IDisposable
{

    private delegate nint UpdateEnvironmentDelegate(byte* to, byte* from);
    private readonly Hook<UpdateEnvironmentDelegate>? hook;
    private delegate nint EaseEnvironmentDelegate(byte* to, byte* from, float t);
    private readonly Hook<EaseEnvironmentDelegate>? easeHook;

    /// <summary>Where EnvManager's live environment state starts (and its size).</summary>
    public const int EnvStateOffset = 0x58, EnvStateSize = 0x2F8;
    /// <summary>Lighting controls.</summary>
    public LightingControls? Lighting { get; set; }
    public bool Installed => hook != null;
    public string Status { get; } = "";
    /// <summary>(plugin 1.171.2) The second hook's state ("Ready", or why not).</summary>
    public string EaseStatus { get; } = "";
    public long EaseCalls { get; private set; }
    public long Calls { get; private set; }
    /// <summary>The lighting controls threw in the hook and were dropped for this session; logged once (plugin 0.62.x: silently before), shown in the Lighting page and in Diagnostics.</summary>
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
