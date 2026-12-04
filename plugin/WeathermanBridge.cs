using System;

namespace Lightwarden;

// (plugin 1.27, the overnight queue's item e) Weatherman 2.0's drawn weather.
// Weatherman 2.0 changes only what's drawn. It patches the game's environment rendering to load its weather id as an immediate in
// place of EnvManager's (its MemoryManager.cs, RenderWeatherPatch). So EnvManager's weather bytes keep the zone's real weather, and
// Lightwarden's weather-driven parts followed that (captures-2026-11-10.md, step 6):
//   - under Weatherman's Rain, wet streets said "dry";
//   - at Wachunpelo, stage 3 fog kept Snow's settings under every weather drawn.
// (1.27.1) 1.27.0 asked Weatherman over its IPC ("Weatherman.IsWeatherCustom", "Weatherman.GetDisplayedWeather"; ECommons' EzIPC
// names them "<InternalName>.<method>"). GetDisplayedWeather only exists since Weatherman's Aug 18, 2026 update, and the user's
// captures of Nov 10 showed 1.27.0 never following (six Weatherman weathers in Kozama'uka all read as the real Showers). So the
// first source now is the patched instruction itself: the game's load of the weather it draws (movzx edx, byte [rax+26h], the
// self-test's probe env.weather_draw), whose 4 bytes are either the game's own or Weatherman's "mov dl, <weather>; nop; nop". That's
// what the game draws, whatever Weatherman's version. The IPC stays as the fallback when the self-test can't vouch for that
// instruction (after a game patch). Read 4 times a second; the IPC, while Weatherman isn't loaded, every 5 s.
// tests\weatherman1271 checks this against Weatherman's own source and the 7.58 exe's bytes.
internal sealed class WeathermanBridge
{
    internal const string IsCustomIpc = "Weatherman.IsWeatherCustom", DisplayedIpc = "Weatherman.GetDisplayedWeather";
    internal static readonly TimeSpan AskEvery = TimeSpan.FromMilliseconds(250), RetryAfter = TimeSpan.FromSeconds(5);
    /// <summary>(1.27.1) DecodePatch's answers that aren't a weather: the game's own instruction (nothing patched), or bytes that are
    /// neither the game's nor Weatherman's (or no instruction to read).</summary>
    internal const int PatchOriginal = -1, PatchUnknown = -2;
    private readonly Func<bool> isCustom;
    private readonly Func<byte> displayed;
    private readonly Func<int>? readPatch;
    private readonly Func<DateTime> now;
    private DateTime nextAsk = DateTime.MinValue;

    /// <summary>The weather Weatherman draws now: a Weather sheet row, or -1 (not patched, Weatherman not loaded, or its weather not
    /// set).</summary>
    public int Weather { get; private set; } = -1;
    /// <summary>(1.27.1) Where Weather came from: "its patch" (the game's code), "its IPC", or "" (the game's own weather).</summary>
    public string Source { get; private set; } = "";
    /// <summary>Times Weatherman couldn't be asked over its IPC (not loaded, or an error), and the last error's type.</summary>
    public int Failures { get; private set; }
    public string LastError { get; private set; } = "";

    /// <summary>readPatch: (1.27.1) the patched instruction's 4 bytes decoded (DecodePatch), or null when the self-test can't vouch for
    /// the instruction (then only the IPC).</summary>
    public WeathermanBridge(Func<bool> isCustom, Func<byte> displayed, Func<DateTime>? now = null, Func<int>? readPatch = null)
    {
        this.isCustom = isCustom;
        this.displayed = displayed;
        this.now = now ?? (() => DateTime.UtcNow);
        this.readPatch = readPatch;
    }

    /// <summary>Looks when it's time (see AskEvery, RetryAfter); returns Weather.</summary>
    public int Poll()
    {
        var t = now();
        if (t < nextAsk) return Weather;
        nextAsk = t + AskEvery;
        // (1.27.1) the instruction Weatherman patches: what the game draws
        var p = readPatch != null ? readPatch() : PatchUnknown;
        if (p >= 0) { Weather = p; Source = "its patch"; return Weather; }
        if (p == PatchOriginal) { Weather = -1; Source = ""; return Weather; }
        // the instruction not readable or not recognised: Weatherman's own answer
        try
        {
            Weather = isCustom() ? displayed() : -1;
            Source = Weather >= 0 ? "its IPC" : "";
        }
        catch (Exception ex)
        {
            Weather = -1;
            Source = "";
            Failures++;
            LastError = ex.GetType().Name;
            nextAsk = t + RetryAfter;
        }
        return Weather;
    }

    /// <summary>(1.27.1) The 4 bytes at the game's load of the weather it draws, as a little-endian uint: the game's own instruction
    /// (movzx edx, byte [rax+26h]: 0F B6 50 26) gives PatchOriginal; Weatherman's (mov dl, w; nop; nop: B2 w 90 90) gives w; anything
    /// else PatchUnknown.</summary>
    public static int DecodePatch(uint v) =>
        v == 0x2650B60Fu ? PatchOriginal : (v & 0xFFFF00FFu) == 0x909000B2u ? (int)((v >> 8) & 0xFFu) : PatchUnknown;


    /// <summary>The weather to follow: Weatherman's while it sets one, else the game's own.</summary>
    public static int Pick(int real, int weatherman) => weatherman >= 0 && weatherman <= 255 ? weatherman : real;
}
