// (plugin 1.92) "Splash in puddles": where your foot comes down in one of Lightwarden's puddles, the game's own shallow-water step sound
// plays at the foot, on top of the normal step. No hook, and nothing the game reads is changed.
//
// How the game plays a step (the 7.58 exe, read by disassembly; the 1.82 round's probe and this round's): each step formats
// "sound/foot/foot/fs_<ground>_<m|f>_<r|f>_<shoes|boots>.scd" and plays it through the sound manager's generic call, which Dalamud's game
// library (FFXIVClientStructs, kept up to date for each patch) names SoundManager.PlaySound: the library's own signature for it is the
// call inside the game's step-sound function. Three of the game's ground types are "water". The letters: m only for a male who isn't a
// Lalafell, f otherwise; r in rain, showers and thunderstorms, f otherwise. The arguments here are the ones the game's step passes:
// volume 1, no fade in, the foot's place, the speed from the game's own table by race and sex, sound 0 of the file running and 1 walking
// (as far as the code shows), released by itself, the player's own volume category, no note, positional.
//
// Checked before the first call (off with a reason if any fails, for the session): the library found the function; its first bytes are
// the ones of the 7.58 build (the volume, a float, put by; the manager's "off" byte read), so a function that isn't this one can't be
// called by mistake; the sound file is in the game's data. Each call: the manager is there and on, and its "step sounds" byte (0x248,
// which the game's step tests) is set where the library's fields beside it are still where they were.
//
// The puddles: the game knows nothing of them, so PuddlePattern below is the wet pass's own pattern (Lightwarden-Wet.hlsl: Hash21, Noise,
// Fbm, the "puddles" block) in single floats, the same operations in the same order, with the values the plugin sends the add-on.
using System;
using System.Collections.Generic;
using System.Text;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Sound;
using InteropGenerator.Runtime;

namespace Lightwarden;

/// <summary>The wet pass's puddle pattern, on the plugin's side (flat ground near the camera: the shader's share for the ground's
/// tilt and for distance are 1 there).</summary>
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

    /// <summary>How much puddle (0..1) at world x, z: wet = the even film as sent (the rain ramp x "How wet"), puddles = "Puddles",
    /// size = "Puddle size (m)", each as SharedBridge sends it.</summary>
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

/// <summary>The splash's sound: the game's shallow-water step, played through the game's own sound call.</summary>
internal sealed unsafe class StepSplash
{
    public const float InPuddle = 0.5f;         // how much puddle under the foot makes a splash
    private const double MinGap = 0.12;         // s between two splashes
    private const int StepsOnOffset = 0x248;    // the sound manager's byte the game's step tests before it plays (7.58)
    private const int WindowBytesOffset = 0x24A; // ... and where the library has the three named bytes right after it (7.58)
    private const int OffByteOffset = 0x31;     // the manager's "off" byte (the library's Disabled)

    // the game's own speeds by race (1 Hyur and 4 Miqo'te: 1), male then female (the 7.58 exe's table)
    private static readonly (byte Race, float Male, float Female)[] Speeds =
        { (2, 0.87f, 0.87f), (3, 1.38f, 1.45f), (5, 0.73f, 0.73f), (6, 0.81f, 1.13f), (7, 0.76f, 0.76f), (8, 0.94f, 0.82f) };

    public string Status { get; private set; } = "No step in a puddle yet.";
    public bool Broken { get; private set; }     // a check failed: off for this session
    public long Played { get; private set; }
    public long Refused { get; private set; }    // the game's call gave nothing back (its own volume rules, or no free voice)
    private bool checkedFn, fnOk;
    private double lastPlay = -1e9;
    private readonly Dictionary<string, byte[]?> paths = new();   // the file's path with its ending zero, or null: not in the game's data

    public static float SpeedOf(byte race, byte sex)
    {
        foreach (var s in Speeds) if (s.Race == race) return sex != 0 ? s.Female : s.Male;
        return 1f;
    }

    public static string PathOf(byte race, byte sex, bool rain)
        => "sound/foot/foot/fs_water_" + (race == 3 || sex != 0 ? 'f' : 'm') + "_" + (rain ? 'r' : 'f') + "_shoes.scd";

    /// <summary>The function's first bytes, as the 7.58 build has them: movss [rsp+18h], xmm2 at its start (the volume is the third
    /// argument and a float), and cmp byte ptr [rcx+31h], 0 within the first 32 bytes (it tests the manager's "off" byte first).</summary>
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

    private byte[]? PathBytes(byte race, byte sex, bool rain, IDataManager data)
    {
        var path = PathOf(race, sex, rain);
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

    /// <summary>Something threw on the way: off for the session.</summary>
    public void Fail(Exception ex) { Broken = true; Status = "Off: stopped after an error (" + ex.GetType().Name + "; see dalamud.log)."; }

    /// <summary>A step of yours in a puddle (on the game's own thread, from the frame update): plays the splash. volume 0..1.</summary>
    public bool Play(float x, float y, float z, bool running, byte race, byte sex, bool rain, float volume, double now, IDataManager data)
    {
        if (Broken) return false;
        if (now - lastPlay < MinGap && now >= lastPlay) return false;
        if (!float.IsFinite(x) || !float.IsFinite(y) || !float.IsFinite(z) || !(volume > 0f)) return false;
        if (!FunctionOk()) { Broken = true; return false; }
        var sm = SoundManager.Instance();
        if (sm == null) { Status = "The game's sound manager isn't there (yet)."; return false; }
        if (sm->Disabled) { Status = "The game's sound is off."; return false; }
        // the byte the game's own step tests: read only while the library's named bytes beside it are still where they were
        if ((byte*)&sm->PlaySoundsWhenWindowInactive - (byte*)sm == WindowBytesOffset && *((byte*)sm + StepsOnOffset) == 0)
        {
            Status = "The game isn't playing step sounds now (its own switch).";
            return false;
        }
        // the rain's file, or the fine weather's where the game has no rain one; neither: off
        var path = PathBytes(race, sex, rain, data) ?? PathBytes(race, sex, !rain, data);
        if (path == null)
        {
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
        if (sound != null) { Played++; Status = "Splashes played: " + Played + (Refused > 0 ? " (" + Refused + " the game let go)." : "."); }
        else { Refused++; Status = "The game's sound call played nothing for the last step (" + Refused + " so far; " + Played + " played)."; }
        return sound != null;
    }
}
