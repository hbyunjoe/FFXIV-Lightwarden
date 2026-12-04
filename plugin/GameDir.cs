namespace Lightwarden;

/// <summary>(1.205) The game's folder (where ffxiv_dx11.exe is): reports and logs are written next to it.</summary>
internal static class GameDir
{
    public static string Folder => Path.GetDirectoryName(Environment.ProcessPath) ?? ".";
}
