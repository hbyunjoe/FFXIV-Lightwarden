using System.Numerics;

namespace Lightwarden;

// (plugin 0.99.3) Characters: steps and feet, stage 2 (standing foot IK): the arithmetic alone, with no game memory, so it can be
// tested on its own (footik-test.cs). FootIk.cs feeds it the game's pose and the collision rays and writes its answers back.
//
// Spaces: the leg solve works in the skeleton's model space (y up, the skeleton's own units); the ground, the shifts and the body's
// drop are in world metres (the game object's frame: y up). A shift becomes model units by the skeleton's scale (y).

/// <summary>The two-bone leg (thigh, knee, ankle) and small quaternion helpers.</summary>
internal static class LegIk
{
    /// <summary>The shortest rotation taking direction a to direction b (identity for zero-length input).</summary>
    public static Quaternion FromTo(Vector3 a, Vector3 b)
    {
        var la = a.Length();
        var lb = b.Length();
        if (!(la > 1e-9f) || !(lb > 1e-9f)) return Quaternion.Identity;
        a /= la;
        b /= lb;
        var d = Vector3.Dot(a, b);
        if (d > 0.9999995f) return Quaternion.Identity;
        if (d < -0.9999995f)
        {
            // half a turn about any axis square to a
            var axis = Vector3.Cross(MathF.Abs(a.X) < 0.9f ? Vector3.UnitX : Vector3.UnitY, a);
            axis = Vector3.Normalize(axis);
            return new Quaternion(axis, 0f);
        }
        var c = Vector3.Cross(a, b);
        var s = MathF.Sqrt((1f + d) * 2f);
        return Quaternion.Normalize(new Quaternion(c / s, s * 0.5f));
    }

    /// <summary>
    /// Two-bone IK in model space. H the hip (the thigh bone's position), K the knee, A the ankle; T where the ankle should go;
    /// fwd the character's forward (the way knees bend; 0.99.4.2: the skeleton's reference pose's, not the foot's now). The knee keeps the side it bends to now (its
    /// plane turned with the leg). Out: qThigh and qKnee, the rotations to put in front of the thigh's and then the knee's model
    /// rotations (R' = q R, each about its own joint; the knee's after the thigh's has moved it), where the ankle ends up (T, or
    /// as near as the leg reaches), and whether the target was out of reach. False: a degenerate leg (nothing to do).
    /// </summary>
    /// <summary>(1.202) soft: "Softer knees at full stretch". A target farther from the hip than the animation has the ankle, and
    /// in the last 2.5 % of the leg's reach, is neared ever more slowly instead of being followed until the knee locks straight and
    /// stops dead (a pop going down stairs or off a kerb). The leg never gets straighter than the animation made it unasked: where
    /// the animation's own leg is already past that point, the easing starts from there.</summary>
    public const float SoftFrom = 0.975f;
    public static bool Solve(Vector3 H, Vector3 K, Vector3 A, Vector3 T, Vector3 fwd,
                             out Quaternion qThigh, out Quaternion qKnee, out Vector3 reached, out bool clamped, bool soft = false)
    {
        qThigh = Quaternion.Identity;
        qKnee = Quaternion.Identity;
        reached = A;
        clamped = false;
        var l1 = Vector3.Distance(H, K);
        var l2 = Vector3.Distance(K, A);
        if (!(l1 > 1e-4f) || !(l2 > 1e-4f) || !float.IsFinite(l1 + l2)) return false;
        var ah = A - H;
        var ahl = ah.Length();
        if (!(ahl > 1e-5f)) return false;
        var ahn = ah / ahl;
        // the target's distance, kept within what the leg can do
        var d = T - H;
        var dl = d.Length();
        var maxR = (l1 + l2) * 0.9995f;
        var minR = MathF.Abs(l1 - l2) + 0.002f * (l1 + l2);
        if (!(dl > 1e-6f)) { d = ahn; dl = 1f; T = H + ahn * minR; dl = minR; clamped = true; }
        else if (soft && dl > MathF.Max(SoftFrom * (l1 + l2), ahl) && MathF.Max(SoftFrom * (l1 + l2), ahl) < maxR - 1e-5f)
        {
            // (1.202) from s (where the easing starts) the reach left, maxR - s, is neared as 1 - e^-x: the same slope as before
            // at s, never past maxR
            var s = MathF.Max(SoftFrom * (l1 + l2), ahl);
            var room = maxR - s;
            var eased = s + room * (1f - MathF.Exp(-(dl - s) / room));
            clamped = dl > maxR;
            T = H + d * (eased / dl); dl = eased;
        }
        else if (dl > maxR) { T = H + d * (maxR / dl); dl = maxR; clamped = true; }
        else if (dl < minR) { T = H + d * (minR / dl); dl = minR; clamped = true; }
        var a = (T - H) / dl;
        // the side the knee bends to: its offset from the hip-ankle line now, turned with the leg from the old hip-ankle line to the
        // new one. (0.99.4.1) Knees bend forward: a leg the animation has straight, or a hair past it, has an offset of a few mm in any
        // direction (a running stride's back leg as it pushes off), and going by it bent the knee backward or sideways (downhill, where
        // the ground behind lifts that foot: the user's "teleport", 2026-11-03 19:31). So the character's forward (fwd; 0.99.4.2: from
        // the skeleton's reference pose, not the foot's way now, which points down and back in a running swing), square to the
        // hip-ankle line, decides: any backward part of the offset is dropped, and forward is added up to 15 % of the thigh, less as
        // the animation's own bend grows (a knee clearly bent keeps its own plane: outward in a wide stance)
        var kp = (K - H) - ahn * Vector3.Dot(K - H, ahn);
        var fp = fwd - ahn * Vector3.Dot(fwd, ahn);
        var fpl = fp.Length();
        if (fpl > 1e-4f)
        {
            var fpn = fp / fpl;
            var back = Vector3.Dot(kp, fpn);
            if (back < 0f) kp -= fpn * back;
            var need = 0.15f * l1 - kp.Length();
            if (need > 0f) kp += fpn * need;
        }
        if (kp.Length() < 1e-4f) kp = Vector3.Cross(ahn, MathF.Abs(ahn.X) < 0.9f ? Vector3.UnitX : Vector3.UnitY);
        var b = Vector3.Transform(kp, FromTo(ahn, a));
        b -= a * Vector3.Dot(b, a);
        var bl = b.Length();
        if (!(bl > 1e-6f)) return false;
        b /= bl;
        // the knee's new place: l1 from the hip, l2 from the target, on that side
        var u = (l1 * l1 - l2 * l2 + dl * dl) / (2f * dl);
        var h = MathF.Sqrt(MathF.Max(l1 * l1 - u * u, 0f));
        var K2 = H + a * u + b * h;
        qThigh = FromTo(K - H, K2 - H);
        var A1 = H + Vector3.Transform(A - H, qThigh);   // the ankle once the thigh has turned
        qKnee = FromTo(A1 - K2, T - K2);
        reached = K2 + Vector3.Transform(A1 - K2, qKnee);
        if (!float.IsFinite(reached.X + reached.Y + reached.Z)) { qThigh = qKnee = Quaternion.Identity; reached = A; return false; }
        return true;
    }

    /// <summary>The rotation that pitches a foot pointing along fwd (horizontal, model space) by pitch radians (up positive).</summary>
    public static Quaternion Pitch(Vector3 fwd, float pitch)
    {
        fwd.Y = 0f;
        var l = fwd.Length();
        if (!(l > 1e-5f) || !float.IsFinite(pitch) || MathF.Abs(pitch) < 1e-5f) return Quaternion.Identity;
        fwd /= l;
        return FromTo(fwd, fwd + Vector3.UnitY * MathF.Tan(pitch));
    }

    /// <summary>(1.202) A foot's tilt on its ground: pitched as Pitch does, then rolled about its own forward so its sole lies on
    /// ground that rises to one side. side: the ground's rise per metre toward the foot's right (the way Right(fwd) points), as a
    /// tangent; fwd level, model space.</summary>
    public static Quaternion Tilt(Vector3 fwd, float pitch, float side)
    {
        var p = Pitch(fwd, pitch);
        fwd.Y = 0f;
        var l = fwd.Length();
        if (!(l > 1e-5f) || !float.IsFinite(side) || MathF.Abs(side) < 1e-4f) return p;
        var right = Right(fwd / l);
        return FromTo(Vector3.UnitY, Vector3.Normalize(Vector3.UnitY - right * side)) * p;
    }
    /// <summary>A level direction's right-hand side (level, length 1).</summary>
    public static Vector3 Right(Vector3 fwdLevel) => Vector3.Normalize(Vector3.Cross(Vector3.UnitY, fwdLevel));
    /// <summary>The ground's rise per metre toward right, from its normal (both in one space; right level). 0: a wall or no normal.</summary>
    public static float SideRise(Vector3 normal, Vector3 right)
    {
        if (!float.IsFinite(normal.X + normal.Y + normal.Z) || !(normal.Y > 0.5f)) return 0f;
        return -Vector3.Dot(normal, right) / normal.Y;
    }

    /// <summary>One step of a critically damped spring toward target (x, v; omega = 4.74 / the time to within 5 %).</summary>
    public static void Spring(ref float x, ref float v, float target, float omega, float dt)
    {
        var y = x - target;
        var c = v + omega * y;
        var e = MathF.Exp(-omega * dt);
        x = (y + c * dt) * e + target;
        v = (v - omega * c * dt) * e;
        if (!float.IsFinite(x) || !float.IsFinite(v)) { x = target; v = 0f; }
    }

    public static float SmoothStep(float e0, float e1, float x)
    {
        var t = Math.Clamp((x - e0) / (e1 - e0), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    public static float Approach(float x, float target, float step) => x < target ? MathF.Min(x + step, target) : MathF.Max(x - step, target);

}

/// <summary>
/// One character's plan, once a frame: from the ground under its feet (the game's collision rays) and how its animation places
/// them, how far each foot moves up or down (world metres, relative to the body as it's drawn now), how far each foot tilts, and how
/// far the whole body should be lowered (when a foot stands over lower ground than the body's: a slope, an edge). Weights ease in
/// and out; a jump in the ground under a foot that the ground under the body doesn't share (the foot moved over an edge) is eased
/// out, so the foot is lifted, not snapped; steady changes, and jumps the body shares (the whole character stepping onto a chair:
/// the feet land on it at once while the step smoothing eases the body up), are followed exactly; the body's drop is a critically
/// damped spring.
/// </summary>
///
/// (0.99.4) Walking (stage 3, "Walking too"): while a character walks or runs, every foot follows the ground under it, standing or
/// in its swing: the animation's step (made for flat ground at the body's level) is kept, lifted or lowered by how far the ground
/// under the foot is from the ground under the body (a stair's tread against the collision's ramp, a slope's rise ahead and behind).
/// The ground's jumps under a foot ease out faster (0.07 s), the foot in its swing looks ahead (FootIk passes the higher ground
/// in front of its toe), and the body goes down to the lowest foot that's on the ground (its speed across the ground near 0: the
/// animation's stance) on a stair or a slope, as it does for a standing foot over lower ground.
internal sealed class FootPlan
{
    public const float MaxPitch = 0.4363f;      // 25 degrees
    public const float MaxRoll = 0.2618f;       // (1.202) 15 degrees: a foot's sideways tilt at most
    public const float WeightTime = 0.2f;       // the character's weight, in or out
    public const float PlantTime = 0.15f;       // each foot's planted weight
    public const float LevelSettle = 0.2f;      // a jump in the ground under a foot, eased out (to within 5 %)
    public const float LevelJump = 0.02f;       // ... a change bigger than this in one frame
    public const float PitchSettle = 0.15f;     // its pitch
    public const float DropSettle = 0.2f;       // the body's drop
    public const float PlantTimeMoving = 0.05f;   // (0.99.4) walking: each foot's weights follow the steps
    public const float LevelSettleMoving = 0.07f; // ... a jump in the ground under a foot (a stair's edge) eases out faster
    public const float PitchSettleMoving = 0.08f;
    public const float StanceSlow = 0.5f, StanceFast = 1.5f;   // (0.99.4) a walking foot's speed across the ground (m/s): on the ground below, in its swing above
    public const float SideMax = 0.5774f;      // (1.202) a ground's rise to the side counts up to this (30 degrees' tangent)
    public const float SeenUnderMax = 0.25f;   // (1.200) the screen's ground under the body counts as lower than the collision's by at most this (m)
    public const float WalkDropShare = 0.4f;   // (0.99.4) walking: the body goes down at most this share of the standing drop's limit (a stride made
                                               // for flat ground can't reach far down a steep flight; the foot behind straightens instead)

    public float W;                                    // the character's weight (0..1)
    public readonly float[] Planted = new float[2];   // each foot's planted weight (0..1)
    public readonly float[] Follow = new float[2];    // (0.99.4) how much each foot follows the ground under it (0..1): planted, or walking
    public readonly float[] Level = new float[2];                           // the ground each foot stands on, eased (world y)
    public readonly float[] LevelRaw = new float[2], Off = new float[2], OffV = new float[2];   // as found, and the jumps still easing out
    public readonly float[] PitchS = new float[2], PitchV = new float[2];  // each foot's ground pitch, smoothed (rad)
    public readonly float[] SideS = new float[2], SideV = new float[2];    // (1.202) each foot's ground's rise to its right, smoothed (a tangent)
    public readonly bool[] Started = new bool[2];
    public float Drop, DropV;                          // the body's drop (m, <= 0)
    public float RootRaw = float.NaN;                  // the ground under the body last frame (world y)

    public struct Foot
    {
        public bool Valid;        // the rays under this foot hit, and the pose was read
        public float GHeel, GToe; // the ground under the heel (ankle) and the toe (ball of the foot), world y
        public float Span;        // the heel-to-toe distance across the ground (m)
        public float Up;          // the animated ankle's height over its standing height, as a share of the leg's length
        public float Speed;       // (0.99.4) the animated ankle's speed across the ground (m/s, world; NaN: not known)
        public float HipDy, HipDh, LegLen;   // (0.99.4) the animation's hip over its ankle and across from it (m), the leg's length (m; 0: not known)
        public float Side;        // (1.202) the ground's rise per metre toward the foot's right under its heel (a tangent; 0: level or not known)
    }

    public struct Input
    {
        public bool Eligible;     // standing on the ground in gameplay (mode, not jumping, the root over what the rays hit)
        public float SpeedWeight; // 1 standing, 0 walking or faster
        public float Moving;      // (0.99.4) "Walking too": 0 standing .. 1 walking or running (0 with it off)
        public float GRoot;       // the ground under the body (world y), from the same rays
        public float Roll;        // (1.202) "Feet tilt sideways on slopes": its strength, 0 (off) to 1
        public float GRootSeen;   // (1.200) ... as the screen shows it there (a stair's tread; world y), or the same, or NaN: not known
        public float X;           // the step smoothing's offset now (m; the drawn body is this far from the real one)
        public float Applied;     // what's in the body's draw offset now (the smoothing and the drop, m)
        public float MaxLift, MaxDrop;   // m (from the leg's length and the character's scale)
        public float Dt;
        public Foot L, R;
    }

    public struct Output
    {
        public float ShiftL, ShiftR;   // move each ankle by this (world m, up positive), weights in
        public float PitchL, PitchR;   // tilt each foot by this (rad), weights in
        public float SideL, SideR;     // (1.202) ... and roll it to this rise per metre toward its right (a tangent), weights in
        public float WeightL, WeightR; // each foot's overall weight
        public float DropTarget;       // where the body's drop is heading
    }

    public void Reset()
    {
        W = 0f; Drop = 0f; DropV = 0f; RootRaw = float.NaN;
        for (var f = 0; f < 2; f++) { Planted[f] = 0f; Follow[f] = 0f; Level[f] = 0f; LevelRaw[f] = 0f; Off[f] = 0f; OffV[f] = 0f; PitchS[f] = 0f; PitchV[f] = 0f; SideS[f] = 0f; SideV[f] = 0f; Started[f] = false; }
    }

    // the ground under a foot over the body's ground, and its pitch: a slope tilts the foot (up to 25 degrees); a step under the
    // toe (more than a slope's rise) puts the foot on the higher level; a drop under the toe leaves the foot flat on the heel's ground
    public static void Ground(in Foot f, float gRoot, out float raise, out float pitch)
    {
        raise = f.GHeel - gRoot;
        pitch = 0f;
        if (!(f.Span > 0.04f) || !float.IsFinite(f.GToe)) return;
        var rise = f.GToe - f.GHeel;
        var slopeMax = f.Span * MathF.Tan(MaxPitch) + 0.02f;
        if (MathF.Abs(rise) <= slopeMax) pitch = Math.Clamp(MathF.Atan2(rise, f.Span), -MaxPitch, MaxPitch);
        else if (rise > 0f) raise = f.GToe - gRoot;
    }

    public void Update(in Input inp, out Output o)
    {
        o = default;
        var dt = Math.Clamp(float.IsFinite(inp.Dt) ? inp.Dt : 1f / 60f, 1e-4f, 0.25f);
        var mv = inp.Eligible && float.IsFinite(inp.Moving) ? Math.Clamp(inp.Moving, 0f, 1f) : 0f;
        var wTarget = inp.Eligible ? Math.Clamp(MathF.Max(inp.SpeedWeight, mv), 0f, 1f) : 0f;
        W = LegIk.Approach(W, wTarget, dt / WeightTime);
        var omegaL0 = 4.74f / (LevelSettle + (LevelSettleMoving - LevelSettle) * mv);
        var omegaP = 4.74f / (PitchSettle + (PitchSettleMoving - PitchSettle) * mv);
        var plantTime = PlantTime + (PlantTimeMoving - PlantTime) * mv;
        var dRoot = float.IsFinite(RootRaw) && float.IsFinite(inp.GRoot) ? inp.GRoot - RootRaw : 0f;
        if (float.IsFinite(inp.GRoot)) RootRaw = inp.GRoot;
        Span<float> raise = stackalloc float[2];
        Span<float> pitch = stackalloc float[2];
        Span<bool> ok = stackalloc bool[2];
        for (var f = 0; f < 2; f++)
        {
            var ft = f == 0 ? inp.L : inp.R;
            ok[f] = ft.Valid && inp.Eligible && float.IsFinite(ft.GHeel) && float.IsFinite(inp.GRoot);
            raise[f] = 0f; pitch[f] = 0f;
            if (ok[f]) Ground(ft, inp.GRoot, out raise[f], out pitch[f]);
            // planted: the animation keeps the ankle near its standing height (not a lifted foot, a kneel or a sit); (0.99.4) walking:
            // the foot hardly moving across the ground (the stance of its step), not high in the air
            var plantedTarget = 0f;
            var followTarget = 0f;
            if (ok[f])
            {
                var stand = (1f - LegIk.SmoothStep(0.10f, 0.18f, ft.Up)) * (1f - LegIk.SmoothStep(0.10f, 0.18f, -ft.Up));
                var walk = (float.IsFinite(ft.Speed) ? 1f - LegIk.SmoothStep(StanceSlow, StanceFast, ft.Speed) : stand)
                           * (1f - LegIk.SmoothStep(0.25f, 0.4f, MathF.Abs(ft.Up)));
                plantedTarget = stand + (walk - stand) * mv;
                // (0.99.4) walking: every foot follows the ground under it (its step kept over it), standing only the planted ones
                followTarget = stand + (1f - stand) * mv;
                // ground out of the leg's comfortable reach (a table top, a cliff): that foot is left as the animation has it
                var rel = (Started[f] ? Level[f] - inp.GRoot : raise[f]) - inp.X;
                if (rel > inp.MaxLift || rel < -1.5f * inp.MaxDrop) { plantedTarget = 0f; followTarget = 0f; }
            }
            Planted[f] = LegIk.Approach(Planted[f], plantedTarget, dt / plantTime);
            Follow[f] = LegIk.Approach(Follow[f], followTarget, dt / plantTime);
            if (ok[f])
            {
                var level = inp.GRoot + raise[f];   // (the ground under that foot, in the world)
                // ((1.202) the ground's rise to the foot's right: none where the foot is put on a step, or the normal isn't known)
                var side = float.IsFinite(ft.Side) && inp.Roll > 0f ? Math.Clamp(ft.Side, -SideMax, SideMax) : 0f;
                if (!Started[f]) { LevelRaw[f] = level; Off[f] = 0f; OffV[f] = 0f; PitchS[f] = pitch[f]; PitchV[f] = 0f; SideS[f] = side; SideV[f] = 0f; Started[f] = true; }
                else
                {
                    var d = level - LevelRaw[f];
                    if (MathF.Abs(d) > LevelJump && MathF.Abs(d - dRoot) > LevelJump) Off[f] -= d;   // its own jump: kept where it was, then eased out
                    // (0.99.4.1) walking, a foot slowing to land settles onto a stair's tread faster (0.025 s at landing, 0.07 s in its swing)
                    var omegaL = omegaL0;
                    if (mv > 0f)
                    {
                        var fast = float.IsFinite(ft.Speed) ? LegIk.SmoothStep(0.5f, 3.0f, ft.Speed) : 1f;
                        var settle = LevelSettle + (LevelSettleMoving * (0.35f + 0.65f * fast) - LevelSettle) * mv;
                        omegaL = 4.74f / settle;
                    }
                    LegIk.Spring(ref Off[f], ref OffV[f], 0f, omegaL, dt);
                    LegIk.Spring(ref PitchS[f], ref PitchV[f], pitch[f], omegaP, dt);
                    LegIk.Spring(ref SideS[f], ref SideV[f], side, omegaP, dt);
                    LevelRaw[f] = level;
                }
                Level[f] = LevelRaw[f] + Off[f];
            }
            else if (Planted[f] <= 0f && Follow[f] <= 0f) Started[f] = false;
        }
        // the body's drop: when a planted foot stands over lower ground than the drawn body's (a slope's lower foot, an edge), the
        // body goes down so it reaches; only while the ground under the other foot (planted or lifted for a step) is near the body's
        // level: with both feet over lower ground it's a step down, which the step smoothing eases, or a ridge the body rests on.
        // (0.99.4) Walking: as low as the most stretched leg on the ground needs, from where the animation has its hip and ankle (a
        // stair's tread below the collision's ramp, the lower side of a slope); with no hip known, to the lowest foot on the ground
        var dropTarget = 0f;
        float minRel = float.PositiveInfinity, maxRel = float.NegativeInfinity;
        var any = false;
        for (var f = 0; f < 2; f++)
        {
            if (!ok[f] || !Started[f]) continue;
            var rel = Level[f] - inp.GRoot - inp.X;
            maxRel = MathF.Max(maxRel, rel);
            if (Planted[f] < 0.5f) continue;
            minRel = MathF.Min(minRel, rel);
            any = true;
        }
        var walkTarget = 0f;
        if (mv > 0f)
        {
            var anyLeg = false;
            for (var f = 0; f < 2; f++)
            {
                if (!ok[f] || !Started[f] || Planted[f] < 0.5f) continue;
                var ft = f == 0 ? inp.L : inp.R;
                var rel = Level[f] - inp.GRoot - inp.X;   // the foot's ground under the body's own (without the drop)
                float t;
                if (ft.LegLen > 0f && float.IsFinite(ft.HipDy + ft.HipDh + ft.LegLen) && ft.HipDh < ft.LegLen)
                    t = rel - ft.HipDy + MathF.Sqrt(ft.LegLen * ft.LegLen - ft.HipDh * ft.HipDh);   // (the hip at most that high over the foot)
                else t = rel;
                walkTarget = anyLeg ? MathF.Min(walkTarget, t) : t;
                anyLeg = true;
            }
            walkTarget = Math.Clamp(MathF.Min(0f, walkTarget), -inp.MaxDrop * WalkDropShare, 0f);
        }
        if (any || mv > 0f)
        {
            var reach = any ? Math.Clamp(MathF.Min(0f, minRel), -inp.MaxDrop, 0f) : 0f;
            // (1.200) "near the body's level" is judged against the ground the screen shows under the body, where that is lower than
            // the collision's: standing on a stair's tread that lies under the collision's ramp, both feet are over lower ground
            // and so is the body, and it goes down to the tread (before, it stayed on the ramp and both legs stretched for the
            // tread). A real step down (the collision's) is still left to the step smoothing: the screen shows no lower ground
            // under the body there. At most a stair's rise.
            var seenUnder = float.IsFinite(inp.GRootSeen) && float.IsFinite(inp.GRoot) ? Math.Clamp(inp.GRootSeen - inp.GRoot, -SeenUnderMax, 0f) : 0f;
            dropTarget = ((any && maxRel - seenUnder > -0.05f ? reach : 0f) * (1f - mv) + walkTarget * mv) * W;
        }
        LegIk.Spring(ref Drop, ref DropV, dropTarget, 4.74f / DropSettle, dt);
        Drop = Math.Clamp(Drop, -inp.MaxDrop, 0f);
        if (Drop > -1e-4f && MathF.Abs(DropV) < 1e-3f && dropTarget == 0f) { Drop = 0f; DropV = 0f; }
        o.DropTarget = dropTarget;
        // each foot: from where the drawn body puts it to its ground (the drawn body is Applied away from the real one)
        for (var f = 0; f < 2; f++)
        {
            var w = W * Follow[f];
            var shift = 0f;
            var p = 0f;
            var r = 0f;
            if (w > 0f && Started[f])
            {
                shift = Math.Clamp(Level[f] - inp.GRoot - inp.Applied, -inp.MaxDrop * 1.5f, inp.MaxLift) * w;
                p = PitchS[f] * w;
                // ((1.202) the sideways tilt, as a tangent: the strength and the weight in, 15 degrees at most)
                r = Math.Clamp(SideS[f] * Math.Clamp(inp.Roll, 0f, 1f) * w, -MathF.Tan(MaxRoll), MathF.Tan(MaxRoll));
            }
            if (f == 0) { o.ShiftL = shift; o.PitchL = p; o.SideL = r; o.WeightL = w; }
            else { o.ShiftR = shift; o.PitchR = p; o.SideR = r; o.WeightR = w; }
        }
    }
}
