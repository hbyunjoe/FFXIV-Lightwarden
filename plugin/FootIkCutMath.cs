using System.Numerics;

namespace Lightwarden;

// (1.63 F) "Feet on the ground in cutscenes": the rules alone, with no game memory, so they can be tested on their own
// (tests/feetcut163). FootIkCut.cs feeds them the cutscene's poses, the camera and the collision and writes the answer back
// through the gameplay foot IK's leg solver (FootIkMath.cs's LegIk).
//
// The research write-up's six rules (ideas/viability-lip-sync-and-movement-2026-11-12.md, "Foot IK in cutscenes"):
//  1. feet only: nothing here moves the body; a foot's ankle goes up or down, the foot tilts, the knee follows (LegIk);
//  2. small corrections only, and only on planted feet (CutFoot below: how "planted" is told without the gameplay states);
//  3. the cutscene's own actors, chosen by the camera (CutView);
//  4. a reset at every camera cut (CutFoot.Reset, called by FootIkCut on the cut counter), easing in within a shot;
//  5. the ground from the collision (FootIkCut's rays);
//  6. GPose and everything that isn't a cutscene left alone (Plugin.cs decides; FootIkCut only runs when told).

/// <summary>(1.63 F) The cutscene feet's limits and timings.</summary>
internal static class CutFeetRules
{
    public const float DefaultMax = 0.06f, MinMax = 0.02f, MaxMax = 0.15f;   // the largest correction (m): the slider's default and range
    public const int DefaultChars = 6, MaxChars = 12;                           // characters followed (nearest the camera first)
    public const float Range = 25f;                                            // m from the camera
    public const float BodyRadius = 1.0f;                                      // a character counts as in view if a 1 m ball round its middle is
    public const float Window = 0.10f;          // s: a planted foot has stayed still this long ...
    public const float StillAcross = 0.015f;    // ... within this across the ground (m; 0.15 m/s at most over the window)
    public const float StillUp = 0.010f;        // ... and this up or down (m)
    public const float StepAcross = 0.25f;      // m/s: the ankle's speed across the ground over the last frame: above, moving now
    public const float StepUp = 0.15f;          // m/s: ... and up or down
    public const float BodyWalk = 0.30f;        // m/s: the hips moving across the ground faster than this: the character walks (its feet in
                                                // their steps, even the one standing for a moment): no foot of it is planted
    public const float Teleport = 0.30f;        // m in one frame: the actor was moved (a new place in the scene): start again
    public const float FlatPitch = 0.14f;       // rad (8 degrees): a sole tilted more than this in the character's own frame isn't flat
                                                // on the ground (on tiptoe, on its heel, pushing off): left alone
    public const float EaseIn = 0.12f;          // s: a planted foot's correction comes in over this
    // (1.200) A track that begins at a camera cut (a new actor in the new shot, the cutscene's first frame, or every actor with "Start
    // afresh at every camera cut"): for its first moments the window and the ease are short, so the feet are on the ground about
    // 0.1 s into the shot, while the eye is still finding the picture, instead of sliding down for a quarter of a second.
    public const float QuickFor = 0.30f;        // s from the track's start: after this the usual window and ease
    public const float QuickWindow = 0.03f;     // s: still this long (two frames at 30 a second, three at 60)
    public const float QuickEaseIn = 0.05f;     // s
    public const float EaseOut = 0.06f;         // s: and goes out over this once the foot isn't planted
    public const float FollowRate = 0.25f;      // m/s: how fast a planted foot's correction may change (the ground under it, a slow shuffle)
    public const float PitchRate = 1.5f;        // rad/s: and its tilt
    public const float MaxPitch = FootPlan.MaxPitch;   // 25 degrees, as in gameplay
    public const int RayRefresh = 30;           // frames: a ray whose point hasn't moved is cast again after this many
    public const float RayMoved = 0.01f;        // m: a ray is cast again when its point moved more than this
    public const float RayAbove = 0.35f, RayLength = 0.7f;   // the rays start this far over the sole and go this far down (short ones)

    public static float ClampMax(float max) => float.IsFinite(max) ? Math.Clamp(max, MinMax, MaxMax) : DefaultMax;
}

/// <summary>(1.63 F) Rule 3: who the camera sees.</summary>
internal static class CutView
{
    /// <summary>Whether a ball (centre p, radius r) is in the camera's view (vertical field of view fovY in radians, width over height
    /// aspect) and within maxDist of it; dist is the distance from the camera to p.</summary>
    public static bool InView(Vector3 cam, Vector3 look, float fovY, float aspect, Vector3 p, float r, float maxDist, out float dist)
    {
        dist = Vector3.Distance(cam, p);
        if (!float.IsFinite(dist) || dist > maxDist + r) return false;
        if (dist <= r) return true;   // (the camera inside the ball: right next to it)
        var f = look - cam;
        if (!(f.LengthSquared() > 1e-8f) || !float.IsFinite(f.X + f.Y + f.Z)) return false;
        f = Vector3.Normalize(f);
        if (!(fovY > 0.01f && fovY < 3.1f) || !(aspect > 0.1f && aspect < 10f)) return false;
        // the camera's right and up (the world's up as the reference; a camera looking straight down has no roll to go by)
        var right = Vector3.Cross(Vector3.UnitY, f);
        if (right.LengthSquared() < 1e-8f) right = Vector3.UnitX;
        right = Vector3.Normalize(right);
        var up = Vector3.Cross(f, right);
        var d = p - cam;
        var z = Vector3.Dot(d, f);
        if (z < -r) return false;
        var ty = MathF.Tan(fovY * 0.5f);
        var tx = ty * aspect;
        // each side plane, pushed out by the ball's radius
        var cy = 1f / MathF.Sqrt(1f + ty * ty);
        var cx = 1f / MathF.Sqrt(1f + tx * tx);
        var x = Vector3.Dot(d, right);
        var y = Vector3.Dot(d, up);
        return MathF.Abs(x) - z * tx <= r / cx && MathF.Abs(y) - z * ty <= r / cy;
    }
}

/// <summary>
/// (1.63 F) One foot of a cutscene's actor, once a frame (rule 2). The animation is authored, so the gameplay states (standing,
/// walking, jumping, sitting) mean nothing; the foot's own track decides. It is planted when, all at once:
///  - its ankle has stayed within 1.5 cm across the ground and 1 cm up and down for the last 0.1 s (the window), and moved less
///    than 0.25 m/s across and 0.15 m/s up or down since the last frame (a step starting is caught on its first frame);
///  - its sole lies flat in the character's own frame (within 8 degrees: not on tiptoe, on its heel or pushing off);
///  - the ground under its heel (the collision) is within the largest correction of its sole, up or down;
///  - the character's hips aren't moving across the ground faster than 0.3 m/s (walking: a foot stands still between its steps).
/// While it is planted its correction (the ankle up or down onto the ground, the foot tilted to the slope) follows the ground and
/// eases in over 0.12 s. Once it isn't, the correction is frozen as it was and eased out over 0.06 s: the animation's own motion
/// (a step lifting the foot) is kept exactly, with a fading constant offset no bigger than the limit, so a step is never held
/// down. A reset (a camera cut, a new actor) forgets the track: no foot is corrected until it has been still for the window again.
/// </summary>
internal sealed class CutFoot
{
    public enum Why : byte { None, Settling, Moving, NotFlat, Far, NoGround, Planted }

    private const int Cap = 64;
    private readonly float[] ht = new float[Cap], hx = new float[Cap], hy = new float[Cap], hz = new float[Cap];
    private int head, count;
    private float now;

    public float Weight { get; private set; }
    public float Shift { get; private set; }   // the correction before its weight (m, up positive)
    public float Pitch { get; private set; }   // the tilt before its weight (rad, toe up positive)
    public Why State { get; private set; }

    public struct Input
    {
        public float Dt;
        public Vector3 Ankle;          // the animated ankle in the world (before any correction)
        public float SoleHeel, SoleToe; // the sole's height under the ankle and under the toe (world y; the reference pose's ankle and toe heights below them)
        public float Span;             // heel to toe across the ground (m)
        public float GHeel, GToe;      // the collision under them (world y; NaN: nothing found)
        public float Max;              // the largest correction (m)
        public float Body;             // the hips' speed across the ground (m/s, smoothed; 0 or NaN: not known)
        public bool Quick;             // (1.200) the track began at a camera cut (CutFeetRules.QuickFor)
    }

    public void Reset()
    {
        head = 0; count = 0; now = 0f;
        Weight = 0f; Shift = 0f; Pitch = 0f; State = Why.None;
    }

    /// <summary>The time the track covers now (s).</summary>
    public float Covered => count > 1 ? now - ht[(head - count + 1 + Cap) % Cap] : 0f;

    private void Push(Vector3 p)
    {
        head = (head + 1) % Cap;
        ht[head] = now; hx[head] = p.X; hy[head] = p.Y; hz[head] = p.Z;
        if (count < Cap) count++;
    }

    /// <summary>Whether the ankle has stayed still for the window (its range across and up over the samples within it).</summary>
    private bool StillForWindow(float window = CutFeetRules.Window)
    {
        if (count < 2) return false;
        float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
        var covered = 0f;
        for (var k = 0; k < count; k++)
        {
            var i = (head - k + Cap) % Cap;
            var age = now - ht[i];
            if (age > window + 1e-5f) { covered = window; break; }
            covered = age;
            minX = MathF.Min(minX, hx[i]); maxX = MathF.Max(maxX, hx[i]);
            minY = MathF.Min(minY, hy[i]); maxY = MathF.Max(maxY, hy[i]);
            minZ = MathF.Min(minZ, hz[i]); maxZ = MathF.Max(maxZ, hz[i]);
        }
        if (covered < window - 1e-4f) return false;   // (not tracked long enough yet: after a cut or a new actor)
        var across = MathF.Sqrt((maxX - minX) * (maxX - minX) + (maxZ - minZ) * (maxZ - minZ));
        return across <= CutFeetRules.StillAcross && maxY - minY <= CutFeetRules.StillUp;
    }

    /// <summary>One frame; out the ankle's move (world m, up positive) and the foot's tilt (rad), weights in. dt 0 (a second call in
    /// one frame) changes nothing and gives the last answer.</summary>
    public void Update(in Input inp, out float shift, out float pitch)
    {
        var max = CutFeetRules.ClampMax(inp.Max);
        var dt = inp.Dt;
        if (!float.IsFinite(dt) || dt < 0f) dt = 0f;
        dt = MathF.Min(dt, 0.25f);
        if (dt > 0f)
        {
            if (!float.IsFinite(inp.Ankle.X + inp.Ankle.Y + inp.Ankle.Z)) { Reset(); shift = 0f; pitch = 0f; return; }
            var moving = false;
            if (count > 0)
            {
                var dx = inp.Ankle.X - hx[head];
                var dy = inp.Ankle.Y - hy[head];
                var dz = inp.Ankle.Z - hz[head];
                var across = MathF.Sqrt(dx * dx + dz * dz);
                if (across > CutFeetRules.Teleport || MathF.Abs(dy) > CutFeetRules.Teleport) Reset();   // (moved in the scene: a new start)
                else moving = across / dt > CutFeetRules.StepAcross || MathF.Abs(dy) / dt > CutFeetRules.StepUp;
            }
            if (inp.Body > CutFeetRules.BodyWalk) moving = true;   // (walking: the foot standing between its steps too)
            now += dt;
            Push(inp.Ankle);
            var quick = inp.Quick && now <= CutFeetRules.QuickFor;   // (1.200)
            var still = !moving && StillForWindow(quick ? CutFeetRules.QuickWindow : CutFeetRules.Window);
            var gapH = inp.SoleHeel - inp.GHeel;
            var near = float.IsFinite(gapH) && MathF.Abs(gapH) <= max;
            var own = inp.Span > 0.04f && float.IsFinite(inp.SoleToe) ? MathF.Atan2(inp.SoleToe - inp.SoleHeel, inp.Span) : 0f;
            var flat = float.IsFinite(own) && MathF.Abs(own) <= CutFeetRules.FlatPitch;
            if (!float.IsFinite(gapH)) State = Why.NoGround;
            else if (moving) State = Why.Moving;
            else if (!near) State = Why.Far;
            else if (!flat) State = Why.NotFlat;
            else if (!still) State = Why.Settling;
            else State = Why.Planted;
            if (State == Why.Planted)
            {
                // the ankle onto the ground under it; then the toe onto the ground under it (a tilt), where that is within the limit too
                var targetShift = -gapH;
                var targetPitch = 0f;
                // (1.200) The tilt was dropped whenever the toe's own gap was over the limit, so on a slope with the heel just inside
                // it the foot stayed level and its toe hung over the ground or stood in it. Now, as in gameplay (FootPlan.Ground):
                // the ground's rise from heel to toe is a slope's (not a step or an edge under the toe), and the tilt moves the toe
                // by no more than the limit on top of the ankle's move.
                var gapT = inp.SoleToe - inp.GToe;
                var rise = inp.GToe - inp.GHeel;
                if (inp.Span > 0.04f && float.IsFinite(gapT) && MathF.Abs(rise) <= inp.Span * MathF.Tan(CutFeetRules.MaxPitch) + 0.02f)
                {
                    var most = MathF.Min(CutFeetRules.MaxPitch, MathF.Atan2(max, inp.Span));
                    targetPitch = Math.Clamp(-MathF.Atan2(gapT - gapH, inp.Span), -most, most);
                }
                if (Weight <= 0f) { Shift = targetShift; Pitch = targetPitch; }   // (from nothing: the weight eases it in)
                else
                {
                    Shift = LegIk.Approach(Shift, targetShift, CutFeetRules.FollowRate * dt);
                    Pitch = LegIk.Approach(Pitch, targetPitch, CutFeetRules.PitchRate * dt);
                }
                Weight = MathF.Min(1f, Weight + dt / (quick ? CutFeetRules.QuickEaseIn : CutFeetRules.EaseIn));
            }
            else
            {
                // frozen, fading: the animation's own motion is kept
                Weight = MathF.Max(0f, Weight - dt / CutFeetRules.EaseOut);
                if (Weight <= 0f) { Shift = 0f; Pitch = 0f; }
            }
            Shift = Math.Clamp(Shift, -max, max);
            Pitch = Math.Clamp(Pitch, -CutFeetRules.MaxPitch, CutFeetRules.MaxPitch);
            if (!float.IsFinite(Shift) || !float.IsFinite(Pitch) || !float.IsFinite(Weight)) { Reset(); shift = 0f; pitch = 0f; return; }
        }
        shift = Math.Clamp(Shift * Weight, -max, max);   // (the limit of this call, whatever an earlier one allowed)
        pitch = Pitch * Weight;
    }
}
