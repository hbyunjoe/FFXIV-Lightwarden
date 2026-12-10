using System;

namespace Lightwarden;

/// <summary>The game's weather transition as read this frame.</summary>
public struct WeatherTransition
{
    public bool Read;
    public float Length, Elapsed, Progress;
    public int Target, Asked;
}

public sealed class WeatherRamp
{
    public const float FixedSeconds = 20f;
    public const float WaitSeconds = 0.5f;
    public const float BusyWaitSeconds = 30f;
    public const float ShortestGame = 1f;
    /// <summary>The overcast cover following the clouds trails their cover by this ease (s) during a ramp, shortening to nothing as the ramp ends (TrailShare).</summary>
    public const float FollowLagSeconds = 1f;

    /// <summary>A change is under way (this frame's values go by Eased).</summary>
    public bool Active { get; private set; }
    /// <summary>This step began a ramp.</summary>
    public bool Started { get; private set; }
    public float Progress { get; private set; } = 1f;
    public float Eased => Ease(Progress);
    public int From { get; private set; } = -1;
    public int To { get; private set; } = -1;
    /// <summary>The ramp goes by the game's own transition (else by the clock, over Seconds).</summary>
    public bool FollowsGame { get; private set; }
    public bool Waiting { get; private set; }
    public float Seconds { get; private set; }
    public float Elapsed { get; private set; }
    public int Changes { get; private set; }
    public bool LastFollowedGame { get; private set; }
    public float LastSeconds { get; private set; }

    private int last = -1;
    private bool have, finishing;

    /// <summary>This frame's share of the way for a value trailing its target by FollowLagSeconds x (1 - Eased).</summary>
    public float TrailShare(float dt) => !(dt > 0f) ? 0f : 1f - MathF.Exp(-dt / MathF.Max(FollowLagSeconds * (1f - Eased), 1e-3f));

    /// <summary>The share of each end of the ramp spent getting up to pace and slowing down (Ease).</summary>
    public const float EaseEnds = 0.1f;

    /// <summary>The ramp's curve.</summary>
    public static float Ease(float t)
    {
        if (!float.IsFinite(t)) return 1f;
        t = Math.Clamp(t, 0f, 1f);
        const float r = EaseEnds, v = 1f / (1f - EaseEnds);
        if (t < r) return v * t * t / (2f * r);
        if (t > 1f - r) { var u = 1f - t; return 1f - v * u * u / (2f * r); }
        return v * (t - 0.5f * r);
    }

    /// <summary>The game's transition runs toward this weather, as Lightwarden's own weather (not Weatherman's), long enough to follow.</summary>
    public static bool GameRunsToward(in WeatherTransition g, int weather) =>
        g.Read && g.Target == weather && g.Asked == weather && g.Length >= ShortestGame && g.Progress < 1f;

    /// <summary>The ramp applies (the option was on as it began, and still is).</summary>
    public bool Applies { get; private set; }

    /// <summary>One frame. weather.</summary>
    public void Step(int weather, bool ok, bool snap, in WeatherTransition game, float dt, bool enabled = true)
    {
        Started = false;
        if (!float.IsFinite(dt) || dt < 0f) dt = 0f;
        if (snap)
        {
            Active = false; finishing = false; Waiting = false; Progress = 1f; Applies = false;
            have = ok; last = ok ? weather : -1;
            return;
        }
        if (!ok)
        {
            if (Active) { Active = false; finishing = false; Waiting = false; Progress = 1f; Applies = false; }
            return;
        }
        if (finishing) { Active = false; finishing = false; Applies = false; }
        if (!have) { have = true; last = weather; return; }
        if (!enabled) Applies = false;
        if (weather != last)
        {
            From = last; To = weather; last = weather;
            Active = true; Started = true; finishing = false; Applies = enabled;
            Progress = 0f; Elapsed = 0f; Changes++;
            FollowsGame = GameRunsToward(game, weather);
            Waiting = !FollowsGame;
            Seconds = FollowsGame ? game.Length : FixedSeconds;
            dt = 0f;
        }
        if (!Active) return;
        Elapsed += dt;
        if (Waiting)
        {
            var busy = game.Read && game.Length > 0f && game.Progress < 1f && game.Target != To && game.Asked == To;
            if (GameRunsToward(game, To)) { Waiting = false; FollowsGame = true; Seconds = game.Length; Elapsed = 0f; }
            else if (Elapsed >= (busy ? BusyWaitSeconds : WaitSeconds)) { Waiting = false; FollowsGame = false; Seconds = FixedSeconds; Elapsed = 0f; }
        }
        if (!Waiting)
        {
            if (FollowsGame)
            {
                if (GameRunsToward(game, To)) Progress = Math.Max(Progress, Math.Clamp(game.Progress, 0f, 1f));
                else if (game.Read && game.Asked == To && game.Target == To && !(game.Length > 0f)) Progress = 1f;
                else
                {
                    FollowsGame = false;
                    if (!(Seconds >= ShortestGame)) Seconds = FixedSeconds;
                    Elapsed = Progress * Seconds;
                }
                if (FollowsGame && Progress < 1f && Elapsed > 2f * Math.Max(Seconds, FixedSeconds) + 5f)
                {
                    FollowsGame = false; Seconds = FixedSeconds; Elapsed = Progress * Seconds;
                }
            }
            if (!FollowsGame) Progress = Math.Min(1f, Math.Max(Progress, Elapsed / Math.Max(Seconds, ShortestGame)));
        }
        if (Progress >= 1f)
        {
            Progress = 1f; finishing = true;
            LastFollowedGame = FollowsGame; LastSeconds = Seconds;
        }
    }
}

/// <summary>One weather-driven value through a ramp.</summary>
public struct RampedValue
{
    private float from;
    private bool have;
    /// <summary>No ramp applies this frame.</summary>
    public void Reset() => have = false;
    public float Step(float current, float target, WeatherRamp r)
    {
        if (r == null || !r.Active || !r.Applies) { have = false; return current; }
        if (r.Started || !have) { from = float.IsFinite(current) ? current : target; have = true; }
        if (!float.IsFinite(target)) return current;
        return from + (target - from) * r.Eased;
    }
}
