// (plugin 1.31) Wet streets from the game's own wetness, and the first drops: the parts with no game or window in them, so they can be
// run on their own (Base\analysis\round-1310\tests\wetcourse131).
using System;

namespace Lightwarden;

internal static class WetCourse
{
    // ---- whether it rains, told from the game's own wetness. The game raises it over tens of seconds of rain and lowers it over a
    // minute or two after; it holds at 1 while the rain goes on and at 0 when dry (captures of 2026-11-10). So: rising, it rains;
    // falling, it has stopped; steady at full, it rains; steady at dry, it doesn't; steady in between (the add-on reports the same
    // value for a while), as it was.
    internal sealed class Trend
    {
        public const float Window = 0.5f;      // seconds between the two readings compared
        public const float Step_ = 0.002f;     // a change over that window smaller than this is steady
        public const float Full = 0.98f, Dry = 0.02f;
        private float held, since;
        private bool have, raining;

        public void Reset() { have = false; raining = false; since = 0f; }

        /// <summary>The game's wetness now and the seconds since the last call: whether it rains.</summary>
        public bool Step(float wet, float dt)
        {
            if (!float.IsFinite(wet)) return raining;
            wet = Math.Clamp(wet, 0f, 1f);
            if (!have)
            {
                // the first reading: full says rain, anything else waits for a direction
                have = true; held = wet; since = 0f;
                raining = wet >= Full;
                return raining;
            }
            since += Math.Max(dt, 0f);
            var d = wet - held;
            if (d > Step_) { raining = true; held = wet; since = 0f; }
            else if (d < -Step_) { raining = false; held = wet; since = 0f; }
            else if (since >= Window)
            {
                // steady for the window: full or dry decide, in between it stays as it was
                if (wet >= Full) raining = true;
                else if (wet <= Dry) raining = false;
                held = wet; since = 0f;
            }
            return raining;
        }
    }

    // ---- the first drops. While it's getting wetter the ground shows drops' spots first (all of them there by level DropsFull) and the
    // even film comes in after (from FilmFrom, the level itself from FilmFull). Drying, the spots fade out over a few seconds and the
    // film follows the level down; it never rises once the rain has stopped (rain that stops while only spots are out leaves the ground
    // as dry as it looked), and never falls while it's getting wetter. Both are eased, so a change of direction doesn't jump: the film
    // at most FilmRate a second, the spots DropsRate coming and DropsDryRate going.
    public const float DropsFull = 0.6f, FilmFrom = 0.35f, FilmFull = 0.85f;
    public const float FilmRate = 0.25f, DropsRate = 0.5f, DropsDryRate = 0.15f;

    internal static float FilmTarget(float level, bool wetter)
    {
        level = Math.Clamp(level, 0f, 1f);
        if (!wetter) return level;
        // the level itself, held back at first: none below FilmFrom, all of it from FilmFull (never more than the level)
        var t = Math.Clamp((level - FilmFrom) / (FilmFull - FilmFrom), 0f, 1f);
        return level * (t * t * (3f - 2f * t));
    }
    internal static float DropsTarget(float level, bool wetter) => wetter ? Math.Clamp(Math.Clamp(level, 0f, 1f) / DropsFull, 0f, 1f) : 0f;

    /// <summary>One step: the level now (0..1), whether it's getting wetter, the seconds since the last step; the film and the spots' share, eased.</summary>
    internal static void Drops(float level, bool wetter, float dt, ref float film, ref float drops)
    {
        if (!float.IsFinite(level)) level = 0f;
        level = Math.Clamp(level, 0f, 1f);
        dt = Math.Clamp(dt, 0f, 1f);
        if (!float.IsFinite(film)) film = 0f;
        if (!float.IsFinite(drops)) drops = 0f;
        if (level <= 0f) { film = 0f; drops = 0f; return; }   // dry: nothing at all
        // arriving where it's already wet through (a zone or a login in the rain): the film at once, no spots. A shower's own course
        // can't get here, it passes the lower levels first and leaves spots or film behind
        if (film <= 0f && drops <= 0f && level >= FilmFull) { film = level; return; }
        var held = Math.Min(film, level);                      // the film as it is, never over the level
        var ft = wetter ? Math.Max(FilmTarget(level, true), held) : held;
        film = Toward(film, ft, FilmRate * dt);
        drops = Toward(drops, DropsTarget(level, wetter), (wetter ? DropsRate : DropsDryRate) * dt);
    }

    private static float Toward(float v, float target, float step)
    {
        if (!float.IsFinite(v)) v = 0f;
        return v < target ? Math.Min(target, v + step) : Math.Max(target, v - step);
    }
}
