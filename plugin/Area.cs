using FFXIVClientStructs.FFXIV.Client.Graphics.Environment;
using FFXIVClientStructs.FFXIV.Client.System.Resource.Handle;

namespace Lightwarden;

internal static unsafe class Area
{
    private const int EnvSpaceOffset = 0x38, EnvSetOffset = 0x90;

    /// <summary>The active environment set's file name, or "" for the zone's own environment.</summary>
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
