using System;

namespace Lightwarden;

internal static class WetCourse
{
    internal sealed class Trend
    {
        public const float Window = 0.5f;
        public const float Step_ = 0.002f;
        public const float Full = 0.98f, Dry = 0.02f;
        private float held, since;
        private bool have, raining;

        public void Reset() { have = false; raining = false; since = 0f; }

        /// <summary>The game's wetness now and the seconds since the last call.</summary>
        public bool Step(float wet, float dt)
        {
            if (!float.IsFinite(wet)) return raining;
            wet = Math.Clamp(wet, 0f, 1f);
            if (!have)
            {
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
                if (wet >= Full) raining = true;
                else if (wet <= Dry) raining = false;
                held = wet; since = 0f;
            }
            return raining;
        }
    }

    public const float DropsFull = 0.6f, FilmFrom = 0.35f, FilmFull = 0.85f;
    public const float FilmRate = 0.25f, DropsRate = 0.5f, DropsDryRate = 0.15f;

    internal static float FilmTarget(float level, bool wetter)
    {
        level = Math.Clamp(level, 0f, 1f);
        if (!wetter) return level;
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
        if (level <= 0f) { film = 0f; drops = 0f; return; }
        if (film <= 0f && drops <= 0f && level >= FilmFull) { film = level; return; }
        var held = Math.Min(film, level);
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
