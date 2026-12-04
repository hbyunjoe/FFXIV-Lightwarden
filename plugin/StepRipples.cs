// (plugin 1.82 SS) Steps ripple the puddles: when a foot comes down. No game types here: Sparkle.cs reads the feet's bones and hands the
// positions in, so this file runs on its own (the round's test, steps181).
//
// A foot, frame by frame: its height above the character's own ground (its position's height) and its speed across the ground, in the
// world. Planted: within 2.5 cm of the lowest it has been lately and nearly still (under 0.5 m/s, or under a third of the body's speed when
// the body moves faster); in its swing: 5 cm above that, or moving fast (over 1.2 m/s, or 1.3 x the body's speed). It comes down when it
// goes from its swing to planted, at most once in 0.2 s; its weight grows with how fast it swung (0.3 to 1: a walk's about 0.6). The lowest height creeps up
// 5 cm a second, so it follows slopes, stairs and animations that sit lower or higher. A frame longer than 0.25 s, or a jump of more than
// 20 m/s (a teleport, a cut), starts the foot over.
using System;
using System.Numerics;

namespace Lightwarden;

internal sealed class StepFoot
{
    public float Lowest = float.NaN;    // the lowest height lately (m above the character's ground)
    public Vector3 Last;
    public bool HaveLast;
    public bool Swing;                  // in its swing since it was last planted
    public float Peak;                  // the swing's fastest (m/s across the ground)
    public double LastDown = -1e9;      // when it last came down (s)
    public void Reset() { HaveLast = false; Swing = false; Peak = 0f; Lowest = float.NaN; }
}

internal static class StepRule
{
    public const float PlantedAbove = 0.025f, SwingAbove = 0.05f;   // m above the lowest
    public const float PlantedSpeed = 0.5f, SwingSpeed = 1.2f;      // m/s across the ground (or the body's share below)
    public const float PlantedShare = 0.35f, SwingShare = 1.3f;     // x the body's speed
    public const float Creep = 0.05f;                              // m/s: how fast the lowest follows the foot up
    public const double MinGap = 0.2;                              // s between two steps of one foot
    public const float Teleport = 20f;                             // m/s across the ground

    /// <summary>One frame of one foot (world position, the character's ground height and speed across the ground, the frame's time and
    /// the time now in seconds): true when it has just come down, with its weight (0.3..1).</summary>
    public static bool Step(StepFoot f, Vector3 foot, float ground, float bodySpeed, float dt, double now, out float weight)
    {
        weight = 0f;
        if (!float.IsFinite(foot.X) || !float.IsFinite(foot.Y) || !float.IsFinite(foot.Z) || !float.IsFinite(ground)) { f.Reset(); return false; }
        var h = foot.Y - ground;
        if (!f.HaveLast || !(dt > 0f) || dt > 0.25f)
        {
            f.Last = foot; f.HaveLast = true; f.Swing = false; f.Peak = 0f; f.Lowest = h;
            return false;
        }
        var d = foot - f.Last;
        f.Last = foot;
        var speed = MathF.Sqrt(d.X * d.X + d.Z * d.Z) / dt;
        if (speed > Teleport) { f.Swing = false; f.Peak = 0f; f.Lowest = h; return false; }
        f.Lowest = float.IsFinite(f.Lowest) ? MathF.Min(h, f.Lowest + Creep * dt) : h;
        var body = float.IsFinite(bodySpeed) ? MathF.Max(bodySpeed, 0f) : 0f;
        var planted = h < f.Lowest + PlantedAbove && speed < MathF.Max(PlantedSpeed, PlantedShare * body);
        var swing = h > f.Lowest + SwingAbove || speed > MathF.Max(SwingSpeed, SwingShare * body);
        if (swing) { f.Swing = true; f.Peak = MathF.Max(f.Peak, speed); return false; }
        if (!planted || !f.Swing) return false;
        f.Swing = false;
        var peak = f.Peak;
        f.Peak = 0f;
        if (now - f.LastDown < MinGap) return false;
        f.LastDown = now;
        weight = Math.Clamp(0.3f + peak / 12f, 0.3f, 1f);
        return true;
    }
}
