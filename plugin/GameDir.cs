namespace Lightwarden;

/// <summary>The game's folder (where ffxiv_dx11.exe is).</summary>
internal static class GameDir
{
    public static string Folder => Path.GetDirectoryName(Environment.ProcessPath) ?? ".";
}

/// <summary>Lightwarden's data folder, %LOCALAPPDATA%\Lightwarden (the add-on keeps its shader cache in it too).</summary>
internal static class LwData
{
    public static string Folder
    {
        get
        {
            var la = Environment.GetEnvironmentVariable("LOCALAPPDATA");
            return string.IsNullOrEmpty(la) ? "" : Path.Combine(la, "Lightwarden");
        }
    }

    /// <summary>Where reports go (the cost sweep's, the cloud cover log).</summary>
    public static string Reports => Folder.Length > 0 ? Path.Combine(Folder, "reports") : Path.Combine(GameDir.Folder, "Lightwarden-captures");

    /// <summary>How a status line names the data folder.</summary>
    public const string Shown = "%LOCALAPPDATA%\\Lightwarden";

    /// <summary>(review) How a status line names where the add-on's own notes are (its *-errors.txt, Lightwarden-perf.txt).</summary>
    public const string ShownOrGame = Shown + " or next to the game";
}
