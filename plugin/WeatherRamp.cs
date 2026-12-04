// (plugin 1.80.1 WX) One ramp for a weather change, that every weather-driven value of Lightwarden's follows together.
//
// What the game does (ffxiv_dx11.exe 7.58: the environment's update at RVA 0x741C0, its timer at 0x87AE0, the weather manager's update at
// 0xE14520): when the weather it asks for (EnvManager + 0x27) changes, the environment starts a transition toward it (+ 0x26 the weather it
// blends toward, + 0x14 its length in seconds, copied from + 0x28, + 0x18 the time into it, + 0x1C its progress 0..1) and blends its whole
// look (its lights, ambient, fog, sky colours) linearly over that time; at the end + 0x14, + 0x18 and + 0x1C go back to 0 (+ 0x1C is 1
// after a change made at once). A change asked for while one runs waits for it to end. The weather manager sets + 0x27 and + 0x28
// together, from the weather source's fade length (20 s in the paths read: the weather override and the reset to Fair Skies). So the
// weather number the plugin reads flips as the game's transition starts.
//
// Until 1.80.1 each of Lightwarden's weather-driven values had a clock of its own (the clouds' cover an exponential ease of 6.7 s, their
// profile a 40 s smoothstep, the overcast cover by weather 8 s, the game's reading 3 s and 8 s, the fog's per-weather values 6 s), none of
// them the game's. Now, with "Weather changes: one ramp" on, each goes from where it was when the change began to the new weather's value by
// the same eased progress: the game's own while its transition can be read and runs toward this weather, else a fixed span (Weatherman's
// weather, which the game doesn't blend, or a change the game made at once).
//
// No game types here: Plugin.cs reads the game (ReadWeatherTransition) and hands the readings in; tests/wx1801 runs this on its own.
using System;

namespace Lightwarden;

/// <summary>(1.80.1 WX) The game's weather transition as read this frame: EnvManager + 0x14 its length (s; 0 when none runs), + 0x18 the
/// time into it (s), + 0x1C its progress (0..1), + 0x26 the weather it blends toward, + 0x27 the weather asked for. Read: the plugin could
/// read them (the self-test vouches for the fields) and they were sound.</summary>
public struct WeatherTransition
{
    public bool Read;
    public float Length, Elapsed, Progress;
    public int Target, Asked;
}

public sealed class WeatherRamp
{
    public const float FixedSeconds = 20f;     // the span when the game's own transition can't be followed (the game's own fades read: 20 s)
    public const float WaitSeconds = 0.5f;     // how long a new weather waits for the game's transition toward it to start (the same frame, or the next)
    public const float BusyWaitSeconds = 30f;  // ... or longer while the game finishes a transition toward another weather first
    public const float ShortestGame = 1f;      // a game transition shorter than this counts as an instant change (the fixed span then)
    /// <summary>The overcast cover following the clouds trails their cover by this ease (s) during a ramp, shortening to nothing as the
    /// ramp ends (TrailShare): his mapping takes only the top of the cover's range (0.6 to 0.95), so the light starts partway through the
    /// ramp; the ease rounds that start off and keeps the light behind the clouds, and the light still lands with them.</summary>
    public const float FollowLagSeconds = 1f;

    /// <summary>A change is under way (this frame's values go by Eased). True on the frame the progress reaches 1 as well, so every value
    /// lands exactly on its target; false from the next.</summary>
    public bool Active { get; private set; }
    /// <summary>This step began a ramp: each value takes its "from" now (where it was).</summary>
    public bool Started { get; private set; }
    public float Progress { get; private set; } = 1f;   // 0..1, linear
    public float Eased => Ease(Progress);               // 0..1: linear with its ends rounded (Ease)
    public int From { get; private set; } = -1;
    public int To { get; private set; } = -1;
    /// <summary>The ramp goes by the game's own transition (else by the clock, over Seconds).</summary>
    public bool FollowsGame { get; private set; }
    public bool Waiting { get; private set; }            // waiting for the game's transition to start (the values haven't moved yet)
    public float Seconds { get; private set; }           // the span in use (the game's length, or FixedSeconds)
    public float Elapsed { get; private set; }           // seconds since the weather changed (while waiting), then since the ramp began to move
    public int Changes { get; private set; }             // ramps begun so far (the status)
    public bool LastFollowedGame { get; private set; }   // how the last ramp ran (the status after it ends)
    public float LastSeconds { get; private set; }

    private int last = -1;
    private bool have, finishing;

    /// <summary>This frame's share of the way for a value trailing its target by FollowLagSeconds x (1 - Eased): a 1 s ease at the start,
    /// none at the end.</summary>
    public float TrailShare(float dt) => !(dt > 0f) ? 0f : 1f - MathF.Exp(-dt / MathF.Max(FollowLagSeconds * (1f - Eased), 1e-3f));

    /// <summary>The share of each end of the ramp spent getting up to pace and slowing down (Ease).</summary>
    public const float EaseEnds = 0.1f;

    /// <summary>The ramp's curve: linear (with the game's own blend, which is linear) at 1 / (1 - EaseEnds) of the mean pace, its first and
    /// last EaseEnds rounded (the pace rising from 0 and falling to 0 evenly): a steady start and end, at most 0.044 of the way behind the
    /// game's blend. Not a smoothstep: that runs at 1.5 x the mean pace in its middle, and the clouds' shape changing that fast (7.5% of its
    /// change a second over 20 s) leaves their one-in-four history trailing past 1.57's limit (clouds157 H3, Clouds to Thunderstorms at
    /// 60 fps: worst block 0.0986 against 0.0916); at this curve's 5.6% a second, 0.0749 (1.80.0's 40 s shape ease: 0.0796).</summary>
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

    /// <summary>The ramp applies (the option was on as it began, and still is): Active and this. Turned on during a ramp it waits for the
    /// next (no value jumps to where the ramp is); turned off, every value goes on with its own ease from where it is.</summary>
    public bool Applies { get; private set; }

    /// <summary>One frame. weather: the weather drawn (the plugin's reading: the game's, or Weatherman's while it sets one); ok: it was read
    /// this frame (else a ramp under way ends: every value goes on with its own ease from where it is); snap: a zone change, a loading screen
    /// or leaving the world (no ramp: every value takes the new weather's at once, as before); game: the game's transition; dt: seconds
    /// since the last step; enabled: the option ("Weather changes: one ramp").</summary>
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
            // a change (or another one before the last ramp ended: every value goes on from where it is)
            From = last; To = weather; last = weather;
            Active = true; Started = true; finishing = false; Applies = enabled;
            Progress = 0f; Elapsed = 0f; Changes++;
            FollowsGame = GameRunsToward(game, weather);
            Waiting = !FollowsGame;
            Seconds = FollowsGame ? game.Length : FixedSeconds;
            dt = 0f;   // (this frame's time belongs to the old weather)
        }
        if (!Active) return;
        Elapsed += dt;
        if (Waiting)
        {
            // the game may start its transition the frame after the weather number flips, or finish one toward another weather first
            var busy = game.Read && game.Length > 0f && game.Progress < 1f && game.Target != To && game.Asked == To;
            if (GameRunsToward(game, To)) { Waiting = false; FollowsGame = true; Seconds = game.Length; Elapsed = 0f; }
            else if (Elapsed >= (busy ? BusyWaitSeconds : WaitSeconds)) { Waiting = false; FollowsGame = false; Seconds = FixedSeconds; Elapsed = 0f; }
        }
        if (!Waiting)
        {
            if (FollowsGame)
            {
                if (GameRunsToward(game, To)) Progress = Math.Max(Progress, Math.Clamp(game.Progress, 0f, 1f));
                else if (game.Read && game.Asked == To && game.Target == To && !(game.Length > 0f)) Progress = 1f;   // the game's transition ended
                else
                {
                    // lost (read off, or another change in the game): the rest by the clock at the game's pace
                    FollowsGame = false;
                    if (!(Seconds >= ShortestGame)) Seconds = FixedSeconds;
                    Elapsed = Progress * Seconds;
                }
                if (FollowsGame && Progress < 1f && Elapsed > 2f * Math.Max(Seconds, FixedSeconds) + 5f)
                {
                    // the game's transition stalled (or reports what can't be): the rest by the clock at 20 s for the whole way, from where it is
                    FollowsGame = false; Seconds = FixedSeconds; Elapsed = Progress * Seconds;
                }
            }
            if (!FollowsGame) Progress = Math.Min(1f, Math.Max(Progress, Elapsed / Math.Max(Seconds, ShortestGame)));
        }
        if (Progress >= 1f)
        {
            Progress = 1f; finishing = true;   // (Active this frame: every value lands on its target; off from the next step)
            LastFollowedGame = FollowsGame; LastSeconds = Seconds;
        }
    }
}

/// <summary>(1.80.1 WX) One weather-driven value through a ramp: while a ramp runs, from where it was when the ramp began to its target now,
/// by the ramp's eased progress (a target that moves meanwhile, as the morning mist's dawn shape does, is followed); outside a ramp the
/// value as it comes (its own ease, as before).</summary>
public struct RampedValue
{
    private float from;
    private bool have;
    /// <summary>No ramp applies this frame: the next one takes its start afresh.</summary>
    public void Reset() => have = false;
    public float Step(float current, float target, WeatherRamp r)
    {
        if (r == null || !r.Active || !r.Applies) { have = false; return current; }
        if (r.Started || !have) { from = float.IsFinite(current) ? current : target; have = true; }
        if (!float.IsFinite(target)) return current;
        return from + (target - from) * r.Eased;
    }
}
