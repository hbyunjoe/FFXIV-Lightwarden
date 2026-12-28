using System.Runtime.InteropServices;

namespace Lightwarden;

public sealed partial class Plugin
{
    /// <summary>The game's list of playing sounds may be read on this game build (the self-test's word).</summary>
    internal bool SoundReadAllowed => selfTest.Error.Length == 0 && (selfTest.VerifiedBuild || selfTest.AllowUnverified);
}

/// <summary>File names out of the game's memory, read so that memory let go meanwhile gives "" and never a crash.</summary>
internal static unsafe class GameNames
{
    [StructLayout(LayoutKind.Explicit, Size = 32)]
    private struct Raw
    {
        [FieldOffset(0)] public byte* Ptr;
        [FieldOffset(16)] public ulong Length;
        [FieldOffset(24)] public ulong Capacity;
    }

    [DllImport("kernel32.dll", ExactSpelling = true)] private static extern nint GetCurrentProcess();
    [DllImport("kernel32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ReadProcessMemory(nint process, nint from, void* to, nuint size, out nuint got);

    /// <summary>A resource handle's file name as a game path.</summary>
    public static string Normalize(string raw)
    {
        var s = raw;
        if (s.Length > 0 && s[0] == '|')
        {
            var close = s.IndexOf('|', 1);
            s = close > 0 ? s[(close + 1)..] : "";
        }
        return s.Replace('\\', '/');
    }

    /// <summary>The game's own string (std::string) at that place; "" where it can't be read or isn't one.</summary>
    public static string SafeStdString(nint at)
    {
        if (at < 0x10000) return "";
        Raw s;
        if (!ReadProcessMemory(GetCurrentProcess(), at, &s, (nuint)sizeof(Raw), out var got) || got != (nuint)sizeof(Raw)) return "";
        if (s.Length == 0 || s.Length > 512) return "";
        return s.Capacity >= 16 ? Bytes((nint)s.Ptr, (int)s.Length) : Bytes(at, (int)Math.Min(s.Length, 15));
    }

    private static string Bytes(nint at, int n)
    {
        if (at < 0x10000 || n <= 0) return "";
        var b = new byte[n];
        fixed (byte* p = b)
            if (!ReadProcessMemory(GetCurrentProcess(), at, p, (nuint)n, out var got) || got != (nuint)n) return "";
        return System.Text.Encoding.UTF8.GetString(b);
    }
}
