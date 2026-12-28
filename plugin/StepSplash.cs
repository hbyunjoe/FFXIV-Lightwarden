using System;
using System.Collections.Generic;
using System.Text;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Sound;
using InteropGenerator.Runtime;

namespace Lightwarden;

/// <summary>The wet pass's puddle pattern, on the plugin's side (flat ground near the camera: the shader's share for the ground's tilt and for distance are 1 there).</summary>
internal static class PuddlePattern
{
    private static float Frac(float x) => x - MathF.Floor(x);
    private static float Sat(float x) => x < 0f ? 0f : x > 1f ? 1f : x;
    private static float Smooth(float a, float b, float x) { var t = Sat((x - a) / (b - a)); return t * t * (3f - 2f * t); }

    public static float Hash21(float x, float y)
    {
        x = Frac(x * 123.34f); y = Frac(y * 456.21f);
        var d = x * (x + 45.32f) + y * (y + 45.32f);
        x += d; y += d;
        return Frac(x * y);
    }

    public static float Noise(float x, float y)
    {
        float ix = MathF.Floor(x), iy = MathF.Floor(y), fx = x - ix, fy = y - iy;
        float ux = fx * fx * (3f - 2f * fx), uy = fy * fy * (3f - 2f * fy);
        float a = Hash21(ix, iy), b = Hash21(ix + 1f, iy), c = Hash21(ix, iy + 1f), d = Hash21(ix + 1f, iy + 1f);
        float ab = a + (b - a) * ux, cd = c + (d - c) * ux;
        return ab + (cd - ab) * uy;
    }

    public static float Fbm(float x, float y)
        => 0.55f * Noise(x, y) + 0.3f * Noise(x * 2.07f + 17.3f, y * 2.07f + 17.3f) + 0.15f * Noise(x * 4.13f + 41.7f, y * 4.13f + 41.7f);

    /// <summary>How much puddle (0..1) at world x, z.</summary>
    public static float At(float x, float z, float wet, float puddles, float size)
    {
        if (!float.IsFinite(x) || !float.IsFinite(z) || MathF.Abs(x) >= 1e5f || MathF.Abs(z) >= 1e5f) return 0f;
        wet = float.IsFinite(wet) ? Sat(wet) : 0f;
        puddles = float.IsFinite(puddles) ? Sat(puddles) : 0.4f;
        size = float.IsFinite(size) ? Math.Clamp(size, 0.5f, 10f) : 3f;
        if (!(puddles > 0f) || !(wet > 0.001f)) return 0f;
        var s = MathF.Max(size, 0.25f);
        var n = Fbm(x / s, z / s);
        var g = Sat(wet * 1.25f);
        var edge = 1f - puddles * MathF.Sqrt(g);
        return Smooth(edge, edge + 0.08f, n) * Sat(g * 4f);
    }
}

/// <summary>The splash's sound.</summary>
internal sealed unsafe class StepSplash
{
    public const float InPuddle = 0.5f;
    private const double MinGap = 0.12;
    private const int StepsOnOffset = 0x248;
    private const int WindowBytesOffset = 0x24A;
    private const int OffByteOffset = 0x31;

    private static readonly (byte Race, float Male, float Female)[] Speeds =
        { (2, 0.87f, 0.87f), (3, 1.38f, 1.45f), (5, 0.73f, 0.73f), (6, 0.81f, 1.13f), (7, 0.76f, 0.76f), (8, 0.94f, 0.82f) };

    public string Status { get; private set; } = "No step in a puddle yet.";
    public bool Broken { get; private set; }
    public long Played { get; private set; }
    public long Refused { get; private set; }
    private bool checkedFn, fnOk;
    private double lastPlay = -1e9;
    private readonly Dictionary<string, byte[]?> paths = new();

    public static float SpeedOf(byte race, byte sex)
    {
        foreach (var s in Speeds) if (s.Race == race) return sex != 0 ? s.Female : s.Male;
        return 1f;
    }

    public static string PathOf(byte race, byte sex, bool rain)
        => "sound/foot/foot/fs_water_" + (race == 3 || sex != 0 ? 'f' : 'm') + "_" + (rain ? 'r' : 'f') + "_shoes.scd";

    /// <summary>The function's first bytes, as the 7.58 build has them.</summary>
    public static bool LooksRight(ReadOnlySpan<byte> code)
    {
        ReadOnlySpan<byte> start = stackalloc byte[] { 0xF3, 0x0F, 0x11, 0x54, 0x24, 0x18 };
        ReadOnlySpan<byte> off = stackalloc byte[] { 0x80, 0x79, OffByteOffset, 0x00 };
        if (code.Length < 32 || !code[..start.Length].SequenceEqual(start)) return false;
        return code[..32].IndexOf(off) >= 0;
    }

    private bool FunctionOk()
    {
        if (checkedFn) return fnOk;
        checkedFn = true;
        try
        {
            var fn = (byte*)SoundManager.Addresses.PlaySound.Value;
            if (fn == null) { Status = "Off: Dalamud's game library didn't find the game's sound call in this build."; return fnOk = false; }
            if (*fn == 0xE9 || *fn == 0xFF)
            {
                Status = "Off: another plugin has a hook on the game's sound call, so it can't be checked.";
                return fnOk = false;
            }
            if (!LooksRight(new ReadOnlySpan<byte>(fn, 32)))
            {
                Status = "Off: the game's sound call doesn't look as it did when this was written (a game patch); it needs a new look.";
                return fnOk = false;
            }
            return fnOk = true;
        }
        catch (Exception ex)
        {
            Status = "Off: the check of the game's sound call failed (" + ex.GetType().Name + ").";
            return fnOk = false;
        }
    }

    internal string? ShuffleDry, ShuffleWet;
    private (nint Slot, double At) recent, previous;
    internal bool StartedHere(nint slot, double now) =>
        (recent.Slot == slot && now - recent.At is >= 0 and < .55) ||
        (previous.Slot == slot && now - previous.At is >= 0 and < .55);
    private byte[]? PathBytes(byte race, byte sex, bool rain, IDataManager data)
    {
        var path = (rain ? ShuffleWet : ShuffleDry) ?? PathOf(race, sex, rain);
        if (paths.TryGetValue(path, out var known)) return known;
        byte[]? bytes = null;
        if (data.FileExists(path))
        {
            var raw = Encoding.ASCII.GetBytes(path);
            bytes = new byte[raw.Length + 1];
            raw.CopyTo(bytes, 0);
        }
        paths[path] = bytes;
        return bytes;
    }

    /// <summary>Something threw on the way.</summary>
    public void Fail(Exception ex) { Broken = true; Status = "Off: stopped after an error (" + ex.GetType().Name + "; see dalamud.log)."; }

    /// <summary>A step of yours in a puddle (on the game's own thread, from the frame update).</summary>
    public bool Play(float x, float y, float z, bool running, byte race, byte sex, bool rain, float volume, double now, IDataManager data)
    {
        if (Broken) return false;
        if (ShuffleDry != null)
        {
            if (now - lastPlay < .06 && now >= lastPlay) return false;
        }
        else
        if (now - lastPlay < MinGap && now >= lastPlay) return false;
        if (!float.IsFinite(x) || !float.IsFinite(y) || !float.IsFinite(z) || !(volume > 0f)) return false;
        if (!FunctionOk()) { Broken = true; return false; }
        var sm = SoundManager.Instance();
        if (sm == null) { Status = "The game's sound manager isn't there (yet)."; return false; }
        if (sm->Disabled) { Status = "The game's sound is off."; return false; }
        if ((byte*)&sm->PlaySoundsWhenWindowInactive - (byte*)sm == WindowBytesOffset && *((byte*)sm + StepsOnOffset) == 0)
        {
            Status = "The game isn't playing step sounds now (its own switch).";
            return false;
        }
        var path = PathBytes(race, sex, rain, data) ?? PathBytes(race, sex, !rain, data);
        if (path == null)
        {
            if (ShuffleDry != null) { Status = "This footstep is unavailable. Choose another surface."; return false; }
            Status = "Off: the game's data has no such sound (" + PathOf(race, sex, rain) + ").";
            Broken = true;
            return false;
        }
        lastPlay = now;
        SoundData* sound;
        fixed (byte* p = path)
        {
            sound = sm->PlaySound((CStringPointer)p, Math.Clamp(volume, 0f, 1f), 0u, x, y, z, SpeedOf(race, sex), 0, running ? 0u : 1u, true,
                SoundVolumeCategory.Player, false, -1, false, false, true, false);
        }
        if (sound != null)
        {
            previous = recent;
            recent = ((nint)sound, now);
        }
        if (sound != null && ShuffleDry != null) { Status = $"Shuffle steps played   {++Played}"; return true; }
        if (sound != null) { Played++; Status = "Splashes played: " + Played + (Refused > 0 ? " (" + Refused + " the game let go)." : "."); }
        else { Refused++; Status = "The game's sound call played nothing for the last step (" + Refused + " so far; " + Played + " played)."; }
        return sound != null;
    }
}
