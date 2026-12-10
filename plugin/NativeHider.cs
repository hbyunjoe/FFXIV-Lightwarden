using System.Runtime.InteropServices;
using Dalamud.Hooking;
using Dalamud.Plugin.Services;

namespace Lightwarden;

internal sealed unsafe class NativeHider : IDisposable
{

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

    /// <summary>Set every frame by the plugin.</summary>
    public bool HideRequested
    {
        get => hideRequested;
        set => hideRequested = value;
    }

    /// <summary>Runs right before each normal world-scene render (used by True sun angle).</summary>
    public Action? BeforeScene { get; set; }
    /// <summary>An exception escaped the before-scene callback, which was then dropped for this session; logged once (plugin 0.62.x: silently before), shown in the Lighting page and in Diagnostics.</summary>
    public bool BeforeSceneFailed { get; private set; }

    private void SceneDetour(nint renderer)
    {
        var worldScene = !inside && *(byte*)(renderer + 0x38358) == 0 && *(int*)(renderer + 0x3834C) == -1;
        if (worldScene && BeforeScene != null)
        {
            try { BeforeScene(); }
            catch (Exception ex)
            {
                BeforeScene = null;
                if (!BeforeSceneFailed)
                    Plugin.Log.Error(ex, "Lightwarden: the step right before the scene render failed and is off for this session "
                        + "(true sun angle, light strengths and capsule shadows then update only at the start of each frame).");
                BeforeSceneFailed = true;
            }
        }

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
