using System.Numerics;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.Havok.Animation.Rig;
using RenderSkeleton = FFXIVClientStructs.FFXIV.Client.Graphics.Render.Skeleton;

namespace Lightwarden;

internal sealed unsafe partial class FootIk
{
    private readonly record struct Torso(int Center, int Hips, int Lower, int Upper, int Neck, int ArmL, int ArmR);
    private Torso torso;
    private MotionTuning tuning;
    private MotionTuning effective;
    private MotionInputs inputs;
    private MotionResponse response;
    private LandingTrack forecastL, forecastR;
    private FootOffset stepL, stepR;
    private MotionDrive drive;
    private MotionPose motion;
    private MotionPlant leftPlant, rightPlant;
    private StopShuffle shuffle;
    private PushOff push;
    private TurnPlant pivot;
    private StandingTurn standing;
    private Footwork footwork;
    private StrideOffsets stride;
    private float peakRoll, peakStair;
    private GaitBlend gait;
    private int stillSteps;
    private float landingPeak, hillPeak;
    private bool descending;
    private int pivotFoot = -1;
    private int pivotCount;
    private PivotStatus pivotStatus;
    private float peakPivot, peakGrip, peakLead;
    private Quaternion lastNeck, lastArmL, lastArmR;
    private bool wroteNeck, wroteArms;
    private float peakHeel;
    private int pushFoot = -1;
    private ShuffleContacts shuffleContacts;
    private string lastStep = "";
    private nint motionActor, motionSkeleton, motionPose;
    private BoneMap? motionMap;
    private uint motionZone, motionEntity;
    private long motionFrame = -1, appliedFrame = -1;
    private string motionReason = "Off";
    private float lastHold;
    private float lastStopBend, lastStopDown;
    private bool countingStop;
    private bool wroteBody;
    private Vector3 lastCenter;
    private Quaternion lastHips, lastLower, lastUpper;

    internal string MotionReport()
    {
        lock (gate)
        {
            if (motionReason != "Active") return motionReason;
            var result = $"Active   Lean {motion.Bank:0.0}°   Pitch {motion.Pitch:0.0}°   Hips {motion.Hip:0.0}°   Dip {motion.Compression:P0}   Foot hold {lastHold:0.0} cm";
            if (inputs.Options.Probe)
                result += $"\nFitted landings   Left {forecastL.Landings}   Right {forecastR.Landings}";
            if (inputs.Restricted || response.Gain < .999f)
                result += $"\nMovement strength   {response.Gain:P0}" + (inputs.Ability ? "   Ability playing" : "");
            if (inputs.Options.Wind > 0) result += $"\nWind lean   {response.Breeze.Length():0.0} deg";
            if (inputs.Options.ReadSurface)
                result += "\nLast moving step   " + (inputs.Surface < 0 ? "Waiting for a match" : ShuffleSounds.Label(inputs.Surface));
            if (tuning.Push > 0 && pushFoot >= 0)
                result += $"\nLast start   {(pushFoot == 0 ? "Left" : "Right")} foot   Extra heel lift {peakHeel:0.0} cm";
            if (tuning.Pivot > 0)
            {
                if (pivotCount == 0) result += "\nPivot   Waiting for a sharp running turn";
                else
                {
                    result += $"\nLast pivot #{pivotCount}   ";
                    if (pivotFoot >= 0)
                        result += $"{(pivotFoot == 0 ? "Left" : "Right")} foot   Hip dip {peakPivot:0.0} cm   Anchor correction {peakGrip:0.0} cm";
                    result += pivotStatus switch
                    {
                        PivotStatus.Waiting => "No contact sample",
                        PivotStatus.FeetHigh => "No low foot in time",
                        PivotStatus.Uneven => pivotFoot < 0 ? "Uneven or missing ground" : "   Lost ground",
                        PivotStatus.Lifted => "   Released on lift",
                        PivotStatus.Reached => "   Reach limit",
                        _ => ""
                    };
                }
            }
            if (tuning.Head > 0)
                result += torso.Neck < 0 ? "\nHead paused for this rig" : $"\nHead lead   Peak {peakLead:0.0} deg";
            if (tuning.Still > 0) result += $"\nTurns in place   {stillSteps}";
            if (tuning.Roll > 0) result += $"\nFoot roll   Peak {peakRoll:0.0} deg";
            if (tuning.Stairs > 0) result += $"\nStairs   Peak extra lift {peakStair:0.0} cm";
            if (tuning.Counter > 0 && motion.Travel > 0) result += $"\nStride   Hip turn {stride.Hip:0.0} deg";
            if (tuning.Balance > 0 && drive.Speed < .15f && MathF.Abs(stride.Side) > .001f)
                result += $"\nIdle weight   {(stride.Side > 0 ? "Left" : "Right")}";
            if (tuning.Blend > 0) result += $"\nGait changes blended   {gait.Changes}";
            if (tuning.Impact > 0 && landingPeak > 0) result += $"\nLast landing   Hip dip {landingPeak:0.0} cm";
            if (tuning.Stride > 0 && hillPeak > 0)
                result += $"\nLast slope   {(descending ? "Downhill" : "Uphill")}   Peak extra lift {hillPeak:0.0} cm";
            if (tuning.WeightedStops && (lastStopBend > 0 || lastStopDown > 0))
                result += $"\nLast stop   Back lean {lastStopBend:0.0}°   Hip dip {lastStopDown:0.0} cm";
            if (tuning.WeightedStops && tuning.Shuffle && lastStep.Length != 0) result += "\n" + lastStep;
            return result;
        }
    }

    internal void ConfigureMotion(nint actor, uint zone, MotionTuning settings, string pause, MotionInputs context = default)
    {
        lock (gate)
        {
            if (actor == 0 || actor != motionActor || zone != motionZone)
                ResetMotion(actor == 0 ? pause : "Waiting for the local pose");
            motionActor = actor;
            motionZone = zone;
            inputs = context;
            if (settings.Push <= 0 && tuning.Push > 0) ClearPush();
            if (settings.Pivot <= 0 && tuning.Pivot > 0) ClearPivot();
            if (settings.Head <= 0) peakLead = 0;
            if (settings.Still <= 0) { standing = default; stillSteps = 0; }
            if (settings.Blend <= 0) gait = default;
            if (settings.Impact <= 0) landingPeak = 0;
            if (settings.Stride <= 0) hillPeak = 0;
            if (settings.Roll <= 0) peakRoll = 0;
            if (settings.Stairs <= 0) peakStair = 0;
            if (settings.Refine != tuning.Refine) leftPlant = rightPlant = default;
            if (!settings.Shuffle || !settings.WeightedStops)
            {
                shuffle = default;
                lastStep = "";
            }
            if (!settings.WeightedStops && tuning.WeightedStops) ClearStopReading();
            if (!settings.Sound || !settings.Shuffle || !settings.WeightedStops) shuffleContacts = default;
            tuning = settings;
        }
    }

    internal void SetMotionSurface(uint entity, int surface)
    {
        lock (gate)
            if (motionActor != 0 && motionEntity == entity && motionFrame == frame)
                inputs = inputs with { Surface = surface };
    }

    internal bool TakeShuffleStep(uint entity, out ShuffleCue cue)
    {
        lock (gate)
        {
            return shuffleContacts.Take(frame, System.Diagnostics.Stopwatch.GetTimestamp(), out cue) &&
                motionActor != 0 && motionEntity == entity && tuning.Sound && shuffle.Active;
        }
    }

    internal (int Epoch, bool Moving, bool Braking) ShuffleWindow(uint entity)
    {
        lock (gate)
        {
            if (motionFrame != frame || motionActor == 0 || motionEntity != entity || (!tuning.Sound && !inputs.Options.ReadSurface))
                return (drive.Epoch, false, false);
            bool braking = motion.Stop.Phase > 0 && motion.Stop.Fade >= 1;
            return (drive.Epoch, motion.Travel > 0 && !braking, braking);
        }
    }

    private void ResetMotion(string reason)
    {
        response = default;
        forecastL = forecastR = default;
        stepL = stepR = default;
        drive.Reset();
        ResetSteps();
        motion = default;
        ClearPush();
        ClearPivot();
        peakLead = 0;
        shuffle = default;
        shuffleContacts = default;
        lastStep = "";
        leftPlant = rightPlant = default;
        motionSkeleton = motionPose = 0;
        motionMap = null;
        wroteBody = false;
        motionFrame = appliedFrame = -1;
        lastHold = 0;
        ClearStopReading();
        motionReason = reason;
    }

    private void ResetSteps()
    {
        footwork = default;
        stride = default;
        peakRoll = peakStair = 0;
        standing = default;
        gait = default;
        stillSteps = 0;
        hillPeak = landingPeak = 0;
    }

    private void ClearPivot()
    {
        pivot = default;
        pivotFoot = -1;
        pivotCount = 0;
        pivotStatus = default;
        peakPivot = peakGrip = 0;
    }

    private void ClearPush()
    {
        push = default;
        peakHeel = 0;
        pushFoot = -1;
    }

    private void ClearStopReading()
    {
        countingStop = false;
        lastStopBend = lastStopDown = 0;
    }

    private void ObserveMotion(GameObject* o, Chara c)
    {
        if (motionActor == 0 || o != player) return;
        if ((nint)o != motionActor || (!walking && inputs.Options.Independent <= 0) || playerAloft ||
            (((Character*)o)->Mode != CharacterModes.Normal &&
                !(inputs.AnimationLock && ((Character*)o)->Mode == CharacterModes.AnimLock)))
        {
            ResetMotion("Paused for this character state");
            return;
        }

        if (motionFrame != frame - 1 || motionEntity != o->EntityId)
            ResetMotion("Waiting for movement");
        motionEntity = o->EntityId;
        var jumping = ((Character*)o)->IsJumping();
        if (!jumping && (!c.Eligible || !c.HaveRays))
        {
            ResetMotion("Waiting for solid ground");
            return;
        }

        int epoch = drive.Epoch;
        effective = response.Step(inputs, tuning, walking, frameDt, drive.Speed);
        if (inputs.Restricted)
        {
            shuffleContacts = default;
            shuffle = default;
            push = default;
            pivot = default;
            standing = default;
            footwork = default;
            gait = default;
        }
        motion = drive.Step(N(o->Position), frameDt, jumping, c.Plan.Planted[0] - c.Plan.Planted[1], effective);
        if (drive.Epoch != epoch || jumping)
        {
            forecastL = forecastR = default;
            stepL = stepR = default;
        }
        if (drive.Epoch != epoch || jumping || (motion.Travel == 0 && motion.Stop.Brace == 0))
            leftPlant = rightPlant = default;
        if (drive.Epoch != epoch)
        {
            ResetSteps();
            ClearPush();
            ClearPivot();
            peakLead = 0;
            ClearStopReading();
            lastStep = "";
        }
        if (drive.Push.Time <= 0) push = default;
        if (drive.Pivot.Time <= 0) pivot = default;
        else if (drive.Pivot.Time == frameDt)
        {
            pivot = default;
            pivotCount++;
            pivotFoot = -1;
            pivotStatus = PivotStatus.Waiting;
            peakPivot = peakGrip = 0;
        }
        if (motion.Stop.Phase == 0) shuffle = default;
        if (drive.Epoch != epoch || jumping || motion.Stop.Phase == 0 || motion.Stop.Fade < 1)
            shuffleContacts = default;
        if (motion.Stop.Mix <= 0) countingStop = false;
        motionFrame = frame;
        lastHold = 0;
        motionReason = jumping ? "Airborne" : "Waiting for the animation";
    }

    private static bool FindTorso(hkaSkeleton* sk, BoneMap map, out Torso rig)
    {
        rig = default;
        int n = map.Count;
        if (sk == null || sk->Bones.Length != n || sk->ParentIndices.Length != n ||
            sk->Bones.Data == null || sk->ParentIndices.Data == null) return false;
        var bones = sk->Bones.Data;
        int root = -1, center = -1, hips = -1, lower = -1, upper = -1;
        int chest = -1, neck = -1, shoulderL = -1, shoulderR = -1, armL = -1, armR = -1;
        for (int i = 0; i < n; i++)
        {
            if (NameIs(bones, i, "n_root"u8)) root = i;
            else if (NameIs(bones, i, "n_hara"u8)) center = i;
            else if (NameIs(bones, i, "j_kosi"u8)) hips = i;
            else if (NameIs(bones, i, "j_sebo_a"u8)) lower = i;
            else if (NameIs(bones, i, "j_sebo_b"u8)) upper = i;
            else if (NameIs(bones, i, "j_sebo_c"u8)) chest = i;
            else if (NameIs(bones, i, "j_kubi"u8)) neck = i;
            else if (NameIs(bones, i, "j_sako_l"u8)) shoulderL = i;
            else if (NameIs(bones, i, "j_sako_r"u8)) shoulderR = i;
            else if (NameIs(bones, i, "j_ude_a_l"u8)) armL = i;
            else if (NameIs(bones, i, "j_ude_a_r"u8)) armR = i;
        }
        var p = sk->ParentIndices.Data;
        if (root < 0 || center < 0 || hips < 0 || lower < 0 || upper < 0 ||
            p[center] != root || p[hips] != center || p[lower] != center || p[upper] != lower ||
            p[map.Thigh[0]] != hips || p[map.Thigh[1]] != hips) return false;
        if (neck < 0 || chest < 0 || p[neck] != chest || p[chest] != upper) neck = -1;
        if (chest < 0 || p[chest] != upper || shoulderL < 0 || shoulderR < 0 || armL < 0 || armR < 0 ||
            p[shoulderL] != chest || p[shoulderR] != chest || p[armL] != shoulderL || p[armR] != shoulderR)
            armL = armR = -1;
        rig = new(center, hips, lower, upper, neck, armL, armR);
        return true;
    }

    private static bool UnitRotation(Quaternion q) => q.LengthSquared() is > .98f and < 1.02f;

    private static void RotatePart(hkaPose* pose, int bone, Quaternion change)
    {
        var t = pose->AccessBoneModelSpace(bone, hkaPose.PropagateOrNot.Propagate);
        if (t != null) SetRot(t, change * Q(t->Rotation));
    }

    private bool ApplyMotion(GameObject* o, Chara c, RenderSkeleton* skel, hkaPose* pose, BoneMap map,
        Span<Vector3> h, Span<Vector3> k, Span<Vector3> a, Span<Vector3> toe, ReadOnlySpan<FootPlan.Foot> contact,
        Span<Vector3> extra, Span<Quaternion> footRot)
    {
        if (motionActor == 0 || o != player || (nint)o != motionActor || c.EntityId != motionEntity || drive.Airborne ||
            motionFrame != frame || appliedFrame == frame || !c.Eligible || !c.HaveRays) return false;
        if (Environment.CurrentManagedThreadId != frameThread)
        {
            ResetMotion("Paused outside the framework thread");
            return false;
        }
        if (motionSkeleton != (nint)pose->Skeleton || motionPose != (nint)pose || motionMap != map)
        {
            if (motionSkeleton != 0) { ResetMotion("Waiting after a redraw"); return false; }
            if (!FindTorso(pose->Skeleton, map, out torso))
            {
                motionReason = "Unsupported torso layout";
                return false;
            }
            motionSkeleton = (nint)pose->Skeleton;
            motionPose = (nint)pose;
            motionMap = map;
        }

        var scale = N(skel->Transform.Scale);
        var rotation = N(skel->Transform.Rotation);
        var mp = pose->ModelPose.Data;
        var centerAt = V(mp[torso.Center].Translation);
        var hips = Q(mp[torso.Hips].Rotation);
        var lower = Q(mp[torso.Lower].Rotation);
        var upper = Q(mp[torso.Upper].Rotation);
        if (!(scale.X is > .05f and < 20f && scale.Z is > .05f and < 20f) ||
            !float.IsFinite(centerAt.X + centerAt.Y + centerAt.Z) ||
            !UnitRotation(rotation) || !UnitRotation(hips) || !UnitRotation(lower) || !UnitRotation(upper))
        {
            ResetMotion("Invalid rig transform");
            return false;
        }
        if (appliedFrame != frame - 1) { standing = default; gait = default; footwork = default; }
        appliedFrame = frame;
        if (wroteBody && Vector3.DistanceSquared(centerAt, lastCenter) < 1e-10f &&
            SameRotation(hips, lastHips) && SameRotation(lower, lastLower) && SameRotation(upper, lastUpper) &&
            (!wroteNeck || SameRotation(Q(mp[torso.Neck].Rotation), lastNeck)) &&
            (!wroteArms || (SameRotation(Q(mp[torso.ArmL].Rotation), lastArmL) &&
                           SameRotation(Q(mp[torso.ArmR].Rotation), lastArmR))))
        {
            leftPlant = rightPlant = default;
            standing = default;
            footwork = default;
            gait = default;
            motionReason = "Waiting for a fresh animation pose";
            return false;
        }
        wroteBody = false;
        wroteNeck = wroteArms = false;
        motionReason = "Active";
        var tuning = effective;
        float gain = response.Gain;
        if (gain <= 0) { leftPlant = rightPlant = default; gait = default; return false; }
        var leftRaw = footRot[0];
        var rightRaw = footRot[1];
        var wind = response.Lean(Vector3.Transform(map.Forward, rotation));
        float anticipate = Math.Clamp(stepL.Pelvis + stepR.Pelvis, -.018f, .018f);
        float fit = Math.Clamp(MathF.Max(stepL.Mix, stepR.Mix), 0, 1);
        bool fitted = fit > 0;
        if (fitted) tuning = tuning with { Stairs = tuning.Stairs * (1 - fit), Roll = tuning.Roll * (1 - fit), Stride = tuning.Stride * (1 - fit) };
        Span<float> stance = stackalloc float[2];
        for (int f = 0; f < 2; f++)
        {
            var foot = contact[f];
            float low = 1 - LegIk.SmoothStep(.10f, .18f, MathF.Abs(foot.Up));
            stance[f] = foot.Valid ? c.Plan.Planted[f] * low : 0;
            ref var plant = ref (f == 0 ? ref leftPlant : ref rightPlant);
            var world = plant.Correction(c.FootW[f], map.LegLength * scale.Y, foot.Speed, stance[f],
                tuning.Hold * MathF.Max(motion.Travel, motion.Stop.Brace), tuning.Refine && motion.Travel > 0);
            lastHold = MathF.Max(lastHold, world.Length() * 100);
            extra[f] = Vector3.Transform(new Vector3(world.X, 0, world.Y), Quaternion.Inverse(rotation)) / scale;
        }

        float transfer = 0;
        if (tuning.Shuffle && motion.Stop.Phase > 0)
        {
            transfer = shuffle.Plan(motion.Stop, tuning, drive.TravelDirection, rotation, map.Forward, map.RestAlong,
                map.LegLength, scale.Y, a, contact, stance, extra, footRot);
            if (shuffle.Active) lastStep = shuffle.Lead == 0 ? "Left foot braked first" : "Right foot braked first";
            else if (motion.Stop.Fade >= 1) lastStep = "Weighted stop only";
            if (tuning.Sound && shuffle.Active)
            {
                var left = c.FootW[0] + Vector3.Transform(extra[0] * scale, rotation);
                var right = c.FootW[1] + Vector3.Transform(extra[1] * scale, rotation);
                left.Y = contact[0].GHeel;
                right.Y = contact[1].GHeel;
                shuffleContacts.Observe(motion.Stop, shuffle.Lead, tuning.ShuffleSize, frame,
                    System.Diagnostics.Stopwatch.GetTimestamp(), left, right);
            }
            else shuffleContacts = default;
        }
        StartOffset launch = default;
        if (drive.Push.Time > 0 && tuning.Push > 0 && motion.Stop.Phase == 0)
        {
            bool first = !push.Active;
            launch = push.Apply(drive.Push, rotation, map.Forward, map.LegLength, scale.Y, contact,
                stance, a, toe, extra, footRot);
            if (push.Active)
            {
                if (first) { peakHeel = 0; pushFoot = push.Support; }
                peakHeel = MathF.Max(peakHeel, launch.Heel * scale.Y * 100);
            }
        }
        PivotOffset cut = default;
        if (drive.Pivot.Time > 0 && tuning.Pivot > 0 && motion.Stop.Phase == 0 && drive.Push.Time == 0)
        {
            cut = pivot.Apply(drive.Pivot, rotation, scale, map.LegLength, c.FootW, contact, stance, extra, footRot);
            if (pivot.Chosen) pivotFoot = pivot.Foot;
            if (pivot.Status != PivotStatus.Finished) pivotStatus = pivot.Status;
            peakPivot = MathF.Max(peakPivot, cut.Down * map.LegLength * scale.Y * 100);
            peakGrip = MathF.Max(peakGrip, pivot.Correction * 100);
        }
        StepOffset step = default;
        if (tuning.Still > 0 && drive.Speed < .15f && motion.Stop.Phase == 0 && !drive.Settling)
        {
            step = standing.Apply(frameDt, tuning.Still, rotation, scale, map.Forward, map.LegLength,
                c.FootW, contact, extra, footRot);
            if (standing.Started) stillSteps++;
        }
        else standing = default;

        stride = default;
        if ((tuning.Counter > 0 || tuning.Roll > 0 || tuning.Balance > 0 || tuning.Stairs > 0) &&
            !drive.Settling && motion.Stop.Phase == 0 && !standing.Active &&
            drive.Push.Time == 0 && !pivot.Chosen && cut == default)
        {
            var facing = Vector3.Transform(map.Forward, rotation);
            float alignment = drive.TravelDirection.X * facing.X + drive.TravelDirection.Y * facing.Z;
            stride = footwork.Apply(tuning, frameDt, drive.Speed, drive.Grade, alignment, map.LegLength, scale.Y,
                map.RestAlong, map.Forward, h, a, toe, contact, stance, extra, footRot);
            peakRoll = MathF.Max(peakRoll, stride.RollAngle);
            peakStair = MathF.Max(peakStair, stride.StairLift * map.LegLength * scale.Y * 100);
        }
        else footwork = default;
        HillStride hill = default;
        if (tuning.Stride > 0 && motion.Travel > 0 && launch == default && cut == default && !stride.OnStairs &&
            motion.Stop.Phase == 0 && !drive.Settling)
        {
            hill = HillStride.Apply(drive.Grade, tuning.Stride * motion.Travel, map.Forward, map.LegLength,
                scale.Y, contact, stance, extra);
            if (hill.Lift > 0)
            {
                if (descending != (drive.Grade < 0)) hillPeak = 0;
                descending = drive.Grade < 0;
                hillPeak = MathF.Max(hillPeak, hill.Lift * map.LegLength * scale.Y * 100);
            }
        }
        for (int f = 0; f < 2; f++)
        {
            var adjustment = f == 0 ? stepL : stepR;
            if (adjustment != default)
            {
                var shift = adjustment.Shift;
                extra[f] += Vector3.Transform(new Vector3(shift.X, 0, shift.Y), Quaternion.Inverse(rotation)) / scale;
                if (adjustment.Lift > 0) extra[f].Y = MathF.Max(extra[f].Y, adjustment.Lift / scale.Y);
                if (adjustment.ToeDown > 0)
                    footRot[f] = Quaternion.CreateFromAxisAngle(Vector3.Cross(Vector3.UnitY, map.Forward),
                        adjustment.ToeDown) * footRot[f];
            }
            if (gain < 1)
            {
                extra[f] *= gain;
                footRot[f] = Quaternion.Slerp(f == 0 ? leftRaw : rightRaw, footRot[f], gain);
            }
        }
        var impact = drive.Impact;
        if (impact.Down > 0)
            landingPeak = MathF.Max(landingPeak, impact.Down * map.LegLength * scale.Y * 100);

        var blend = GaitPose.Identity;
        bool arms = false;
        Quaternion armL = default, armR = default;
        if (tuning.Blend > 0 && !drive.Settling)
        {
            arms = torso.ArmL >= 0 && UnitRotation(Q(mp[torso.ArmL].Rotation)) && UnitRotation(Q(mp[torso.ArmR].Rotation));
            if (arms) { armL = Q(mp[torso.ArmL].Rotation); armR = Q(mp[torso.ArmR].Rotation); }
            var inv = Quaternion.Inverse(upper);
            var raw = new GaitPose(hips, lower, arms ? inv * armL : Quaternion.Identity,
                arms ? inv * armR : Quaternion.Identity);
            blend = gait.Step(raw, drive.Speed, drive.Reverse, frameDt, tuning.Blend);
        }
        else gait = default;
        if (gain < 1 && blend != GaitPose.Identity) blend = blend.Fade(gain);
        bool neck = (tuning.Head > 0 || wind != default) && torso.Neck >= 0 && UnitRotation(Q(mp[torso.Neck].Rotation));
        var originalNeck = neck ? Q(mp[torso.Neck].Rotation) : default;
        if (!motion.HasBody && wind == default && MathF.Abs(anticipate) < .0001f &&
            transfer == 0 && launch == default && cut == default && step == default &&
            hill == default && !stride.Body && blend == GaitPose.Identity && impact.Pitch == 0 &&
            !(neck && MathF.Abs(drive.HeadYaw) > .025f)) return false;
        var lateral = h[0] - h[1];
        lateral.Y = 0;
        if (lateral.LengthSquared() < 1e-8f) return false;
        float lateralShift = Math.Clamp(motion.Side + transfer * tuning.Transfer + launch.Side + cut.Side + step.Side + stride.Side, -.045f, .045f);
        var offset = map.LegLength * (Vector3.Normalize(lateral) * lateralShift -
            Vector3.UnitY * (motion.Compression + launch.Down + cut.Down + step.Down + hill.Down + stride.Down)
            + map.Forward * (launch.Forward - motion.Stop.Setback - impact.Back - hill.Back));
        offset.Y += anticipate / scale.Y;
        if (wind != default)
            offset += .008f * map.LegLength * (map.Forward * wind.Y + Vector3.Cross(Vector3.UnitY, map.Forward) * wind.X);
        offset *= gain;
        if (offset.LengthSquared() > 1e-10f)
        {
            var center = pose->AccessBoneModelSpace(torso.Center, hkaPose.PropagateOrNot.Propagate);
            if (center == null) return false;
            center->Translation.X += offset.X;
            center->Translation.Y += offset.Y;
            center->Translation.Z += offset.Z;
        }
        float yaw = gain * Math.Clamp(motion.Hip + cut.Yaw + step.Yaw + stride.Hip, -24f, 24f);
        if (MathF.Abs(yaw) > .001f || blend.Hips != Quaternion.Identity)
            RotatePart(pose, torso.Hips, Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw * (MathF.PI / 180f)) * blend.Hips);
        var pitch = motion.Pitch + launch.Pitch + impact.Pitch;
        var torsoPose = motion with {
            Pitch = gain * (wind == default ? MathF.Min(20, pitch) : Math.Clamp(pitch + wind.Y, -20, 20)),
            Bank = gain * (wind == default ? motion.Bank : Math.Clamp(motion.Bank + wind.X, -24, 24)),
            Chest = gain * (motion.Chest + stride.Chest) };
        var lowRotation = torsoPose.Upper(map.Forward, .55f);
        var highRotation = torsoPose.Upper(map.Forward, .45f);
        if (arms && blend != GaitPose.Identity)
        {
            var inv = Quaternion.Inverse(upper);
            RotatePart(pose, torso.ArmL, upper * blend.Left * inv);
            RotatePart(pose, torso.ArmR, upper * blend.Right * inv);
        }
        RotatePart(pose, torso.Lower, lowRotation * blend.Spine);
        RotatePart(pose, torso.Upper, highRotation);
        if (neck)
        {
            var head = tuning.Head > 0 ? RunningTurn.Neck(torsoPose, map.Forward,
                highRotation * lowRotation, tuning.Head * gain, drive.HeadYaw * gain) : Quaternion.Identity;
            if (wind != default)
                head = Quaternion.CreateFromAxisAngle(Vector3.Cross(Vector3.UnitY, map.Forward),
                    wind.Length() * .012f * gain) * head;
            RotatePart(pose, torso.Neck, head);
            peakLead = MathF.Max(peakLead, MathF.Abs(drive.HeadYaw));
        }
        var after = pose->GetSyncedPoseModelSpace();
        if (after == null || after->Data == null || after->Length < map.Count) return true;
        lastCenter = V(after->Data[torso.Center].Translation);
        lastHips = Q(after->Data[torso.Hips].Rotation);
        lastLower = Q(after->Data[torso.Lower].Rotation);
        lastUpper = Q(after->Data[torso.Upper].Rotation);
        wroteBody = Vector3.DistanceSquared(centerAt, lastCenter) >= 1e-10f ||
            !SameRotation(hips, lastHips) || !SameRotation(lower, lastLower) || !SameRotation(upper, lastUpper);
        if (!wroteBody && neck)
        {
            lastNeck = Q(after->Data[torso.Neck].Rotation);
            wroteNeck = !SameRotation(originalNeck, lastNeck);
        }
        if (!wroteBody && arms && blend != GaitPose.Identity)
        {
            lastArmL = Q(after->Data[torso.ArmL].Rotation);
            lastArmR = Q(after->Data[torso.ArmR].Rotation);
            wroteArms = !SameRotation(armL, lastArmL) || !SameRotation(armR, lastArmR);
        }
        wroteBody |= wroteNeck || wroteArms;
        if (motion.Stop.Mix > 0)
        {
            if (!countingStop) ClearStopReading();
            countingStop = true;
            lastStopBend = Math.Max(lastStopBend, -motion.Pitch);
            lastStopDown = Math.Max(lastStopDown, (centerAt.Y - lastCenter.Y) * scale.Y * 100);
        }
        for (int f = 0; f < 2; f++)
        {
            var before = a[f];
            h[f] = V(after->Data[map.Thigh[f]].Translation);
            k[f] = V(after->Data[map.Knee[f]].Translation);
            a[f] = V(after->Data[map.Foot[f]].Translation);
            toe[f] = V(after->Data[map.Toe[f]].Translation);
            float weight = stance[f];
            if ((motion.Compression > 0 || launch != default || cut != default || step != default ||
                hill != default || stride.Down > 0 || fitted || wind != default) && contact[f].Valid)
                weight = MathF.Max(weight, 1 - LegIk.SmoothStep(.10f, .18f, MathF.Abs(contact[f].Up)));
            if (shuffle.Active) weight = MathF.Max(weight, motion.Stop.Fade);
            if (stride.RollAngle > 0 && stance[f] > .02f)
                weight = MathF.Max(weight, LegIk.SmoothStep(.02f, .6f, stance[f]));
            extra[f] += (before - a[f]) * weight;
        }
        return true;
    }

    private static bool SameRotation(Quaternion a, Quaternion b)
    {
        var delta = Quaternion.Dot(a, b) < 0 ? a + b : a - b;
        return delta.LengthSquared() < 1e-10f;
    }
}
