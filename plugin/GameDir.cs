namespace Lightwarden;

/// <summary>(1.205) The game's folder (where ffxiv_dx11.exe is).</summary>
internal static class GameDir
{
    public static string Folder => Path.GetDirectoryName(Environment.ProcessPath) ?? ".";
}

/// <summary>(1.207.2) Lightwarden's data folder, %LOCALAPPDATA%\Lightwarden (the add-on keeps its shader cache in it too). The files
/// the plugin and the add-on hand each other (the lamp bake, the hex picker's sheet) and the reports both builds write (the cost
/// sweep's, the cloud cover log) live here, no longer next to the game: a game folder in Program Files can refuse new files without
/// admin, and then the lamp bake never reached the add-on. Read from the variable itself, as the add-on reads it (shader_cache.hpp
/// local_root), so both name the same folder. "" when LOCALAPPDATA isn't set.</summary>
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

    /// <summary>Where reports go (the cost sweep's, the cloud cover log): the data folder's "reports", or the game folder's
    /// Lightwarden-captures when the data folder isn't known.</summary>
    public static string Reports => Folder.Length > 0 ? Path.Combine(Folder, "reports") : Path.Combine(GameDir.Folder, "Lightwarden-captures");

    /// <summary>How a status line names the data folder.</summary>
    public const string Shown = "%LOCALAPPDATA%\\Lightwarden";

    /// <summary>(review) How a status line names where the add-on's own notes are (its *-errors.txt, Lightwarden-perf.txt): the data
    /// folder, or next to the game when that folder can't be written (the add-on's rule: shader_cache.hpp root).</summary>
    public const string ShownOrGame = Shown + " or next to the game";
}
