using System;
using System.IO;
using System.Runtime.InteropServices;
using Dalamud.Bindings.ImGui;

namespace Lightwarden;

public sealed unsafe partial class Plugin
{
    private readonly (long At, int Count, double Ms)[] dotnetWas = new (long, int, double)[61];
    private int dotnetLooks;
    private long dotnetLooked;
    private int dotnetMb = -1;
    private string dotnetWhy = "";
    private bool? dotnetNoted;

    private static string DotnetFile => Path.Combine(LwData.Folder, "dotnet-as-it-is.txt");

    /// <summary>Each frame update; does something once a second.</summary>
    private void DotnetFrame()
    {
        var now = Environment.TickCount64;
        if (now - dotnetLooked < 1000) return;
        dotnetLooked = now;
        dotnetWas[dotnetLooks++ % dotnetWas.Length] = (now, GC.CollectionCount(0), GC.GetTotalPauseDuration().TotalMilliseconds);
        if (dotnetMb < 0 && DrivingModule("Lightwarden.addon64") is var m && m != 0)
        {
            dotnetMb = 0;
            if (NativeLibrary.TryGetExport(m, "LightwardenDotnet", out var f))
            {
                uint mb;
                dotnetWhy = Marshal.PtrToStringUTF8((nint)((delegate* unmanaged<uint*, byte*>)f)(&mb)) ?? "";
                dotnetMb = (int)mb;
            }
            else dotnetWhy = "it needs the newer add-on";
        }
        if (dotnetNoted == config.DotnetCalm || LwData.Folder.Length == 0) return;
        dotnetNoted = config.DotnetCalm;
        try
        {
            if (config.DotnetCalm) { if (File.Exists(DotnetFile)) File.Delete(DotnetFile); }
            else if (!File.Exists(DotnetFile)) File.WriteAllText(DotnetFile, "Lightwarden: while this file is here, .NET clears up the plugins' memory as often as it does by itself (the switch \"Shorter pauses of .NET\" is off).");
        }
        catch (Exception ex) { Log.Debug(ex, "Lightwarden: the note for .NET's memory couldn't be kept."); }
    }

    /// <summary>For the window.</summary>
    private string DotnetText()
    {
        var text = "";
        if (dotnetLooks > 5)
        {
            var last = dotnetWas[(dotnetLooks - 1) % dotnetWas.Length];
            var first = dotnetWas[dotnetLooks > dotnetWas.Length ? dotnetLooks % dotnetWas.Length : 0];
            var n = last.Count - first.Count;
            var s = (last.At - first.At) * 0.001;
            text = n > 0 ? $"{n} pauses in the last {s:0} s, {(last.Ms - first.Ms) / n:0.0} ms each" : $"no pause in the last {s:0} s";
        }
        var how = dotnetMb > 0 ? $"it clears up after every {dotnetMb} MB" : "it clears up as often as it does by itself" + (dotnetWhy.Length > 0 ? $" ({dotnetWhy})" : "");
        var next = dotnetMb >= 0 && config.DotnetCalm != dotnetMb > 0 && dotnetWhy is "" or "it was off when the game started" ? "; the change acts the next time the game starts" : "";
        return (text.Length > 0 ? text + "; " : "") + how + next;
    }

    private static bool DrawDotnet(Plugin p, Configuration c)
    {
        var changed = Ui.Checkbox("Shorter pauses of .NET##dotnetcalm", ref c.DotnetCalm);
        if (ImGui.IsItemHovered()) Ui.Tip("All your plugins run in .NET, which stops the game for a moment whenever it clears up their memory. With a very large processor cache (AMD's X3D) it lets much more pile up "
            + "first, and each stop takes longer. On: there it clears up sooner, from the game's next start on; other processors stay as they are.\nCost: none.");
        if (Ui.ShowExp) ImGui.TextDisabled("Now: " + p.DotnetText() + ".");
        return changed;
    }
}
