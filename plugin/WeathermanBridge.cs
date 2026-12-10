using System;

namespace Lightwarden;

internal sealed class WeathermanBridge
{
    internal const string IsCustomIpc = "Weatherman.IsWeatherCustom", DisplayedIpc = "Weatherman.GetDisplayedWeather";
    internal static readonly TimeSpan AskEvery = TimeSpan.FromMilliseconds(250), RetryAfter = TimeSpan.FromSeconds(5);
    /// <summary>DecodePatch's answers that aren't a weather.</summary>
    internal const int PatchOriginal = -1, PatchUnknown = -2;
    private readonly Func<bool> isCustom;
    private readonly Func<byte> displayed;
    private readonly Func<int>? readPatch;
    private readonly Func<DateTime> now;
    private DateTime nextAsk = DateTime.MinValue;

    /// <summary>The weather Weatherman draws now.</summary>
    public int Weather { get; private set; } = -1;
    /// <summary>Where Weather came from.</summary>
    public string Source { get; private set; } = "";
    /// <summary>Times Weatherman couldn't be asked over its IPC (not loaded, or an error), and the last error's type.</summary>
    public int Failures { get; private set; }
    public string LastError { get; private set; } = "";

    /// <summary>ReadPatch: (1.27.1) the patched instruction's 4 bytes decoded (DecodePatch), or null when the self-test can't vouch for the instruction (then only the IPC).</summary>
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
        var p = readPatch != null ? readPatch() : PatchUnknown;
        if (p >= 0) { Weather = p; Source = "its patch"; return Weather; }
        if (p == PatchOriginal) { Weather = -1; Source = ""; return Weather; }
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

    /// <summary>The 4 bytes at the game's load of the weather it draws, as a little-endian uint.</summary>
    public static int DecodePatch(uint v) =>
        v == 0x2650B60Fu ? PatchOriginal : (v & 0xFFFF00FFu) == 0x909000B2u ? (int)((v >> 8) & 0xFFu) : PatchUnknown;

    /// <summary>The weather to follow.</summary>
    public static int Pick(int real, int weatherman) => weatherman >= 0 && weatherman <= 255 ? weatherman : real;
}
