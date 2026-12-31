using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;

namespace Lightwarden;

public sealed unsafe partial class Plugin
{
    private Thread? warm;
    private volatile bool warmStop;

    private void WarmStart()
    {
        warm = new Thread(WarmRun) { IsBackground = true, Name = "Lightwarden, methods made ready", Priority = ThreadPriority.BelowNormal };
        warm.Start();
    }
    private void WarmEnd() { warmStop = true; warm?.Join(5000); warm = null; }

    private void WarmRun()
    {
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        try
        {
            Thread.Sleep(1500);
            Type[] types;
            try { types = typeof(Plugin).Assembly.GetTypes(); }
            catch (ReflectionTypeLoadException ex) { types = ex.Types.Where(t => t != null).ToArray()!; }
            var began = Stopwatch.GetTimestamp();
            var busy = TimeSpan.Zero;
            int made = 0, left = 0;
            foreach (var second in new[] { false, true })
                foreach (var t in types)
                {
                    if (t.ContainsGenericParameters) continue;
                    var page = t == typeof(Ui) || t.Name.Contains("Window", StringComparison.Ordinal);
                    IEnumerable<MethodBase> methods;
                    try { methods = t.GetMethods(all).Cast<MethodBase>().Concat(t.GetConstructors(all)); } catch (Exception) { left++; continue; }
                    foreach (var m in methods)
                    {
                        if (warmStop) return;
                        if ((page || m.Name.StartsWith("Draw", StringComparison.Ordinal)) == second) continue;
                        if (m.IsAbstract || m.ContainsGenericParameters || (m.Attributes & MethodAttributes.PinvokeImpl) != 0 ||
                            (m.MethodImplementationFlags & (MethodImplAttributes.InternalCall | MethodImplAttributes.Runtime)) != 0) continue;
                        var t0 = Stopwatch.GetTimestamp();
                        try { RuntimeHelpers.PrepareMethod(m.MethodHandle); made++; } catch (Exception) { left++; }
                        var took = Stopwatch.GetElapsedTime(t0);
                        busy += took;
                        if (took.TotalMilliseconds > 1.5 || made % 40 == 0) Thread.Sleep(1);
                    }
                }
            Log.Information($"Lightwarden: {made} methods made ready beforehand in {busy.TotalMilliseconds:0} ms of a thread of their own ({Stopwatch.GetElapsedTime(began).TotalSeconds:0.0} s in all; {left} left out).");
        }
        catch (Exception ex) { Log.Warning($"Lightwarden: making the methods ready beforehand stopped: {ex.Message}"); }
    }

}
