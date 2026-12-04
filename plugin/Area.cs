using FFXIVClientStructs.FFXIV.Client.Graphics.Environment;
using FFXIVClientStructs.FFXIV.Client.System.Resource.Handle;

namespace Lightwarden;

// Which part of the zone the camera is in. Outdoor zones are split into environment spaces: caves, stations and
// other covered places get their own environment set (lighting, fog and sound), which the game switches to when
// you walk in. The active space is EnvManager + 0x38 (EnvSpace*), its set is EnvSpace + 0x90
// (EnvSetResourceHandle*), and the set's file name identifies the area across sessions. No space or no set =
// the zone's own outdoor environment.
internal static unsafe class Area
{
    private const int EnvSpaceOffset = 0x38, EnvSetOffset = 0x90;

    /// <summary>The active environment set's file name, or "" for the zone's own environment. The same string comes back
    /// until the name's bytes change (plugin 0.62.x: read every frame, it was a new string every frame).</summary>
    public static string CurrentEnvSet()
    {
        var env = EnvManager.Instance();
        if (env == null) return "";
        var space = *(byte**)((byte*)env + EnvSpaceOffset);
        if (space == null) return "";
        var set = *(ResourceHandle**)(space + EnvSetOffset);
        if (set == null) return "";
        var bytes = set->FileName.AsSpan();
        if (!bytes.SequenceEqual(lastSetBytes))
        {
            var name = set->FileName.ToString();
            lastSetName = string.IsNullOrEmpty(name) ? "" : name;
            lastSetBytes = bytes.ToArray();
        }
        return lastSetName;
    }

    // the last set's file name as bytes, and the string made from them (frame update only)
    private static byte[] lastSetBytes = Array.Empty<byte>();
    private static string lastSetName = "";

    /// <summary>A short label for an environment set file name ("" = the zone's own).</summary>
    public static string Label(string envSet)
    {
        if (string.IsNullOrEmpty(envSet)) return "the zone's own (outdoors)";
        var slash = envSet.LastIndexOf('/');
        var file = slash >= 0 ? envSet.Substring(slash + 1) : envSet;
        var dot = file.LastIndexOf('.');
        return dot > 0 ? file.Substring(0, dot) : file;
    }
}
