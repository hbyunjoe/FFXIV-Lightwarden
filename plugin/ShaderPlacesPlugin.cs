using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Lumina.Data;

namespace Lightwarden;

public sealed unsafe partial class Plugin
{
    private Thread? places;
    private readonly CancellationTokenSource placesStop = new();
    private volatile string placesNote = "";
    private static string PlacesFolder => LwData.Folder.Length > 0 ? LwData.Folder : GameDir.Folder;
    private static string PlacesFile => Path.Combine(PlacesFolder, "shader-names.bin");
    private static string PlacesText => Path.Combine(PlacesFolder, "shader-names.txt");

    private void PlacesStart()
    {
        if (!config.PatchWatch || selfTest.GameVersion.Length == 0 || selfTest.GameVersion == ShaderPlacesTable.Game) return;
        places = new Thread(PlacesRun) { IsBackground = true, Name = "Lightwarden: the game's shaders after a patch", Priority = ThreadPriority.BelowNormal };
        places.Start();
    }
    private void PlacesEnd() { placesStop.Cancel(); places?.Join(5000); places = null; }

    /// <summary>The watch for what a patch broke unticked.</summary>
    private static void PlacesForget() { try { File.Delete(PlacesFile); } catch (Exception) {   } }

    private void PlacesRun()
    {
        try
        {
            if (placesStop.Token.WaitHandle.WaitOne(4000)) return;
            var table = ShaderPlaces.Table();
            var had = -1;
            try { had = ShaderPlaces.FileIsFor(File.ReadAllBytes(PlacesFile), selfTest.GameVersion, ShaderPlaces.Crc(table)); } catch (Exception) {   }
            if (had >= 0) { Log.Information($"Lightwarden: this game is newer than the list of its shaders; {had} of them were found again after the patch (shader-names.bin)."); return; }
            var f = ShaderPlaces.Look(table, selfTest.GameVersion, PlacesRead, placesStop.Token);
            var sb = new StringBuilder();
            sb.AppendLine($"Lightwarden: the game's shaders after a patch. This game {f.Game}, the list made from {f.Table}.");
            sb.AppendLine($"{f.Named} looked up: {f.Same} as before, {f.Moved} found again, {f.Changed} changed, {f.Unsure} not sure, {f.Gone} gone.");
            foreach (var n in f.Notes) sb.AppendLine("  " + n);
            Directory.CreateDirectory(PlacesFolder);
            File.WriteAllText(PlacesText, sb.ToString());
            File.WriteAllBytes(PlacesFile + ".new", ShaderPlaces.File(f));
            File.Move(PlacesFile + ".new", PlacesFile, true);
            Log.Information($"Lightwarden: {sb.ToString().TrimEnd().Split('\n')[1].TrimEnd()} ({f.Ms / 1000:0.0} s; shader-names.txt has the rest)");
            if (f.Moved == 0) return;
            var others = f.Changed + f.Unsure + f.Gone;
            var text = $"The game was patched. Lightwarden found {f.Moved} of its shaders again: restart the game once, and what needs them works again."
                + (others > 0 ? $" {others} other{(others == 1 ? "" : "s")} need{(others == 1 ? "s" : "")} a newer Lightwarden." : "");
            placesNote = text;
            _ = Framework.RunOnFrameworkThread(() => Notices.AddNotification(new Dalamud.Interface.ImGuiNotification.Notification
            {
                Title = "Lightwarden", Content = text, InitialDuration = TimeSpan.FromSeconds(30), Type = Dalamud.Interface.ImGuiNotification.NotificationType.Info,
            }));
        }
        catch (OperationCanceledException) {   }
        catch (Exception ex) { Log.Error(ex, "Lightwarden: the game's shaders couldn't be looked up after the patch; what needs a changed one stays off."); }
    }

    /// <summary>A file of the game.</summary>
    private static byte[]? PlacesRead(string path)
    {
        if (path[0] != '#') return Data.FileExists(path) ? Data.GetFile(path)?.Data : null;
        var number = Convert.ToUInt64(path[1..], 16);
        if (!Data.GameData.Repositories.TryGetValue("ffxiv", out var game) || !game.Categories.TryGetValue(5, out var parts)) return null;
        return parts.Select(c => c.GetFile<FileResource>(number)).FirstOrDefault(x => x != null)?.Data;
    }
}
