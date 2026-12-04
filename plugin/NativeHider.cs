using System.Runtime.InteropServices;
using Dalamud.Hooking;
using Dalamud.Plugin.Services;

namespace Lightwarden;

// Hides the game's own DoF blur for the duration of one scene render by clearing the
// DoF bit, then restores it. Same hook point and checks as SirenBrink/FFXIV-NativeDoF
// 0.1.8 (MIT), verified for the October 16, 2026 game build. Game state is unchanged
// outside the render call, so cutscenes and GPose keep authoring their focus values.
internal sealed unsafe class NativeHider : IDisposable
{
    // (plugin 1.23) Render::Manager::Render is found by the game-memory self-test (probe scene.render: its first 25 bytes as they were
    // checked here before, then where it is); 7.58: 0x2BA070 (Oct 16 build: 0x2BA3B0). The hook needs only the scene feature now:
    // without the DoF reader the blur isn't hidden (DofReader.Manager is 0), but the steps right before the scene still run.

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void SceneDelegate(nint renderer);

    private readonly DofReader reader;
    private Hook<SceneDelegate>? sceneHook;
    [ThreadStatic] private static bool inside;
    private volatile bool hideRequested;
    private long hiddenScenes;

    public bool Available => sceneHook != null;
    public string Status { get; private set; } = "Starting";
    public long HiddenScenes => Interlocked.Read(ref hiddenScenes);

    public NativeHider(DofReader dofReader, IGameInteropProvider interop, GameSelfTest selfTest)
    {
        reader = dofReader;
        if (!selfTest.Ok(GameFeature.Scene))
        {
            Status = selfTest.Off(GameFeature.Scene);
            return;
        }
        try
        {
            var at = selfTest.Live("scene.render");
            if (at == 0) throw new InvalidOperationException("the scene render wasn't found.");
            sceneHook = interop.HookFromAddress<SceneDelegate>(at, SceneDetour);
            sceneHook.Enable();
            Status = reader.Available ? "Ready."
                : "Ready for the steps before the scene; the game's blur isn't hidden ("
                  + (selfTest.Ok(GameFeature.Dof) ? "the DoF manager wasn't found" : selfTest.WhyOff(GameFeature.Dof)) + ").";
        }
        catch (Exception ex)
        {
            sceneHook?.Dispose();
            sceneHook = null;
            Status = ex.Message;
        }
    }

    /// <summary>Set every frame by the plugin: hide the game's blur on the next scene renders.</summary>
    public bool HideRequested
    {
        get => hideRequested;
        set => hideRequested = value;
    }

    /// <summary>Runs right before each normal world-scene render (used by True sun angle).</summary>
    public Action? BeforeScene { get; set; }
    /// <summary>An exception escaped the before-scene callback, which was then dropped for this session; logged once (plugin
    /// 0.62.x: silently before), shown in the Lighting page and in Diagnostics.</summary>
    public bool BeforeSceneFailed { get; private set; }

    private void SceneDetour(nint renderer)
    {
        var worldScene = !inside && *(byte*)(renderer + 0x38358) == 0 && *(int*)(renderer + 0x3834C) == -1;
        if (worldScene && BeforeScene != null)
        {
            try { BeforeScene(); }
            catch (Exception ex)
            {
                // never let a failure here break rendering
                BeforeScene = null;
                if (!BeforeSceneFailed)
                    Plugin.Log.Error(ex, "Lightwarden: the step right before the scene render failed and is off for this session "
                        + "(true sun angle, light strengths and capsule shadows then update only at the start of each frame).");
                BeforeSceneFailed = true;
            }
        }

        // Only the normal world-scene branch, same guards as the original plugin.
        if (!hideRequested || !worldScene)
        {
            sceneHook!.Original(renderer);
            return;
        }
        var manager = reader.Manager;
        if (!DofReader.Ready(manager))
        {
            sceneHook!.Original(renderer);
            return;
        }
        var flags = (uint*)((byte*)manager + DofReader.FlagsOffset);
        var originalBit = *flags & DofReader.DofBit;
        if (originalBit == 0)
        {
            sceneHook!.Original(renderer);
            return;
        }
        inside = true;
        try
        {
            *flags &= ~DofReader.DofBit;
            sceneHook!.Original(renderer);
            Interlocked.Increment(ref hiddenScenes);
        }
        finally
        {
            *flags = (*flags & ~DofReader.DofBit) | originalBit;
            inside = false;
        }
    }

    public void Dispose()
    {
        hideRequested = false;
        sceneHook?.Disable();
        sceneHook?.Dispose();
        sceneHook = null;
    }
}
