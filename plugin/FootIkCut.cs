using System.Numerics;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.FFXIV.Common.Component.BGCollision;
using FFXIVClientStructs.Havok.Animation.Rig;
using CharacterBase = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.CharacterBase;
using SceneObjectType = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.ObjectType;

namespace Lightwarden;

// (1.63 F) "Feet on the ground in cutscenes" (Characters tab, Feet; off by default): the gameplay foot IK's cutscene mode, with
// the research write-up's six rules (FootIkCutMath.cs has them and the arithmetic). The gameplay path (FootIk.cs: Frame, SolveAll)
// is untouched and still never runs in cutscenes; this runs only when the plugin says the game is in a cutscene (Plugin.cs).
//
// Where: the same hook as the gameplay feet (the framework's animation task, found by the game-memory self-test's probe
// anim.update, made by FootIk.EnsureHook, allowed by GameFeature.FootIk's verdict); its detour calls CutSolveAll instead of SolveAll
// while this mode is active. The rays are cast here in the plugin's frame update (the game's thread), as the gameplay ones are.
//
// Each frame (CutFrame, the plugin's update):
//  - a camera cut (the plugin's cut counter changed) forgets every foot's track (rule 4): nothing eases in from the last shot;
//    (1.69.1) only with the plugin's "Start afresh at every camera cut" (off by default);
//  - who: characters drawn (their draw object visible, the model not hidden), on a human skeleton with the leg bones (the playable
//    races' skeleton; TryPose and MapOf as in gameplay), upright, with a 1 m ball round their middle in the camera's view and
//    within 25 m of it; the nearest to the camera first, up to "Characters" (6); one that leaves the set eases out, then goes;
//  - two short rays a foot (under the heel and the toe: from 0.35 m over the sole, 0.7 m down), cast again only when the foot
//    moved more than 1 cm or every 30 frames.
// In the game's animation update (CutSolveAll): each followed foot as the animation posed it, its track and its gap to the ground
// (CutFoot), and a planted foot within the limit moved up or down and tilted (thigh, knee and foot turned, as in gameplay; no
// body lowering; (1.200) the skirt's chains follow the thigh as in gameplay).
internal sealed unsafe partial class FootIk
{
    private volatile bool cutActive;
    private readonly Dictionary<nint, CutChara> cutChars = new();
    private readonly List<(nint Key, float D)> cutPick = new();
    private readonly List<nint> cutGone = new();
    private uint cutLastCount;
    private int cutOnWorldNow;                     // (1.201) feet whose ground came from the world's models, this frame and the last
    public int CutOnWorld { get; private set; }
    private long cutAtFrame = long.MinValue / 2;   // (1.200) the frame of the last camera cut (the counter changed) or the cutscene's first
    private bool cutHaveCount;
    private float cutMax = CutFeetRules.DefaultMax;
    private long cutSolvedFrame = -1;
    private int cutFeetNow, cutCharsNow, cutPlantedNow, cutMovingNow, cutFarNow, cutNoGroundNow, cutRaysNow;
    private float cutLargestNow;

    /// <summary>(1.63 F) For the window and the capture report.</summary>
    public string CutStatus { get; private set; } = "Off.";
    public int CutFollowed { get; private set; }
    public int CutFeet { get; private set; }        // feet corrected last frame
    public int CutChars { get; private set; }       // characters with a foot corrected last frame
    public float CutLargest { get; private set; }   // the largest ankle move last frame (m)
    public int CutPlanted { get; private set; }     // feet found planted (within the limit) last frame
    public int CutMoving { get; private set; }      // feet moving (a step) last frame
    public int CutFar { get; private set; }         // feet farther from the ground than the limit, or not flat
    public int CutNoGround { get; private set; }    // feet with no ground found under them (yet)
    public int CutRays { get; private set; }        // rays cast last frame
    public long CutResets { get; private set; }     // camera cuts that reset the feet
    public long CutSolved { get; private set; }     // characters whose legs were written
    public int CutKeptOf { get; private set; }      // of last frame's writes checked at this frame's start ...
    public int CutKeptOk { get; private set; }      // ... how many were still in the pose (nothing after us re-posed the legs)

    private sealed class CutChara
    {
        public uint EntityId;
        public ushort Index;
        public nint Draw;
        public bool Wanted;
        public readonly CutFoot[] Feet = { new(), new() };
        // each foot as the hook last saw it (the animation's, before any correction): the ankle and toe in the world
        public readonly Vector3[] AnkleW = new Vector3[2], ToeW = new Vector3[2];
        public readonly float[] SoleH = new float[2];
        public bool HaveAnim;
        public long AnimFrame;
        // the hips (between the thighs) in the world, and their speed across the ground (smoothed over 0.1 s)
        public Vector3 HipW;
        public float HipSpeed;
        public bool HaveHip;
        public bool HaveHipSpeed;   // (1.200) a first speed measured (the smoothing starts from it, not from 0)
        public bool Quick;          // (1.200) its tracks began at a camera cut: a short window and ease for their first moments
        // the last write (checked at the next frame's start: still there?)
        public bool Wrote;
        public nint WrotePose;
        public int WroteBone;
        public Quaternion WroteRot;
        public long WroteFrame;
        // the rays: 0 left heel, 1 left toe, 2 right heel, 3 right toe
        public readonly Vector3[] RayAt = new Vector3[4];
        public readonly float[] Ground = { float.NaN, float.NaN, float.NaN, float.NaN };
        public readonly int[] RayAge = new int[4];
        public readonly bool[] RayDone = new bool[4];

        public void Reset()
        {
            Feet[0].Reset(); Feet[1].Reset();
            HaveAnim = false;
            HaveHip = false; HipSpeed = 0f; HaveHipSpeed = false; Quick = false;
            for (var i = 0; i < 4; i++) { RayDone[i] = false; Ground[i] = float.NaN; RayAge[i] = 0; }
        }
    }

    /// <summary>(1.63 F) Once a frame, on the game's thread, after Frame: whether the cutscene feet run, who, and their rays. on: the
    /// option, a cutscene (not GPose, not a loading screen) and the self-test's verdict (Plugin.cs); idle: why not, for the window.</summary>
    /// (1.69.1) resetAtCuts: the plugin's "Start afresh at every camera cut" (off by default: the cut counter is a prediction, and the
    /// game's cutscene characters mostly stand where they stood; an actor that is moved still starts again by itself, CutFeetRules.Teleport).
    public void CutFrame(IGameInteropProvider interop, ISigScanner scanner, bool on, string idle, uint cutCount, bool haveCamera,
                         Vector3 cam, Vector3 look, float fovY, float aspect, int maxChars, float maxCorrection, bool resetAtCuts = false)
    {
        if (!on || Failed || active)
        {
            if (cutActive || cutChars.Count > 0) CutRelease();
            cutHaveCount = false;
            CutStatus = Failed ? Status : active ? "Waiting: the gameplay feet are running." : idle;
            return;
        }
        if (!EnsureHook(interop, scanner))
        {
            if (cutActive || cutChars.Count > 0) CutRelease();
            CutStatus = Status;
            return;
        }
        try
        {
            lock (gate)
            {
                CutFeet = cutFeetNow; CutChars = cutCharsNow; CutLargest = cutLargestNow; CutPlanted = cutPlantedNow;
                CutMoving = cutMovingNow; CutFar = cutFarNow; CutNoGround = cutNoGroundNow; CutRays = cutRaysNow;
                cutFeetNow = cutCharsNow = cutPlantedNow = cutMovingNow = cutFarNow = cutNoGroundNow = cutRaysNow = 0;
                cutLargestNow = 0f;
                CutOnWorld = cutOnWorldNow; cutOnWorldNow = 0;   // (1.201)
                cutMax = CutFeetRules.ClampMax(maxCorrection);
                CutCheckKept();
                if (!haveCamera)
                {
                    CutReleaseLocked();
                    cutHaveCount = false;
                    CutStatus = "Waiting: no camera this frame.";
                    return;
                }
                // rule 4: a camera cut forgets every foot's track (so nothing eases in from the last shot's ground)
                // (1.69.1) only when asked: by default the tracks carry over a cut (he, Nov 14: the cuts are predicted, the characters static)
                if (!cutHaveCount || cutCount != cutLastCount) cutAtFrame = frame;   // (1.200)
                if (!cutHaveCount || (resetAtCuts && cutCount != cutLastCount))
                {
                    foreach (var (_, c) in cutChars) { c.Reset(); c.Quick = true; }   // ((1.200) a start at a cut: quick)
                    if (cutHaveCount) CutResets++;
                }
                cutLastCount = cutCount;
                cutHaveCount = true;
                var mgr = GameObjectManager.Instance();
                if (mgr == null) { CutReleaseLocked(); CutStatus = "Waiting: no characters."; return; }
                var objects = mgr->Objects.IndexSorted;
                // rule 3: who the camera sees, the nearest first
                cutPick.Clear();
                for (var i = 0; i < objects.Length; i++)
                {
                    var o = objects[i].Value;
                    if (o == null || o->DrawObject == null || !o->DrawObject->IsVisible) continue;
                    if (((int)o->RenderFlags & (int)VisibilityFlags.Model) != 0) continue;   // (a hidden copy: the overworld one)
                    if (o->DrawObject->Object.GetObjectType() != SceneObjectType.CharacterBase) continue;
                    if (((CharacterBase*)o->DrawObject)->GetModelType() != CharacterBase.ModelType.Human) continue;
                    var p = N(o->DrawObject->Object.Position);
                    if (!float.IsFinite(p.X + p.Y + p.Z)) continue;
                    if (CutView.InView(cam, look, fovY, aspect, p + new Vector3(0f, 0.9f, 0f), CutFeetRules.BodyRadius, CutFeetRules.Range, out var d))
                        cutPick.Add(((nint)o, d));
                }
                cutPick.Sort((a, b) => a.D.CompareTo(b.D));
                var cap = Math.Clamp(maxChars, 1, CutFeetRules.MaxChars);
                foreach (var (_, c) in cutChars) c.Wanted = false;
                for (var i = 0; i < cutPick.Count && i < cap; i++)
                {
                    var key = cutPick[i].Key;
                    var o = (GameObject*)key;
                    if (cutChars.TryGetValue(key, out var c) && (c.EntityId != o->EntityId || c.Index != o->ObjectIndex || c.Draw != (nint)o->DrawObject))
                    {
                        cutChars.Remove(key);   // (the slot holds someone else now)
                        c = null;
                    }
                    if (c == null)
                    {
                        c = new CutChara { EntityId = o->EntityId, Index = o->ObjectIndex, Draw = (nint)o->DrawObject };
                        cutChars[key] = c;
                        // (1.200) new in the picture within a few frames of a cut (the counter is a prediction): a quick start,
                        // and its feet's places read now, from the pose as the game left it, so its rays are cast this frame
                        // (they waited for the animation hook's first sight of it, a frame later)
                        c.Quick = frame - cutAtFrame <= 6;
                        CutSeed(o, c);
                    }
                    c.Wanted = true;
                    Vector3 at = o->Position;
                    if (float.IsFinite(at.X + at.Y + at.Z)) GroundPoints.Add(at);   // (1.201) the world's models round it are read
                }
                // gone: the object no longer there (or someone else), or out of the set with nothing left to ease out
                cutGone.Clear();
                foreach (var (key, c) in cutChars)
                {
                    var o = c.Index < objects.Length ? objects[c.Index].Value : null;
                    if (o == null || (nint)o != key || o->EntityId != c.EntityId || (nint)o->DrawObject != c.Draw) cutGone.Add(key);
                    else if (!c.Wanted && c.Feet[0].Weight <= 0f && c.Feet[1].Weight <= 0f) cutGone.Add(key);
                }
                foreach (var k in cutGone) cutChars.Remove(k);
                CutFollowed = 0;
                foreach (var (_, c) in cutChars)
                {
                    if (c.Wanted) CutFollowed++;
                    CutRaysFor(c);
                }
                cutActive = true;
                CutStatus = "Ready.";
            }
        }
        catch (Exception ex) { Fail(ex); CutRelease(); }
    }

    // (1.200) a new actor's ankles, toes and soles from the pose as the game left it (the frame update's thread, as the gameplay
    // feet read theirs for their rays): only so that its first rays are cast now. The hook's own reading replaces them this frame.
    private void CutSeed(GameObject* o, CutChara c)
    {
        if (!TryPose(o, out var skel, out var pose, out var map, out _) || !float.IsFinite(map!.StandToe)) return;
        var sy = skel->Transform.Scale.Y;
        if (!(sy > 0.05f && sy < 20f)) return;
        var data = pose->ModelPose.Data;   // (TryPose has checked it and its length)
        for (var f = 0; f < 2; f++)
        {
            var aw = ToWorld(skel, V(data[map.Foot[f]].Translation));
            var tw = ToWorld(skel, V(data[map.Toe[f]].Translation));
            if (!float.IsFinite(aw.X + aw.Y + aw.Z + tw.X + tw.Y + tw.Z)) return;
            c.AnkleW[f] = aw; c.ToeW[f] = tw; c.SoleH[f] = aw.Y - map.StandAnkle * sy;
        }
        c.HaveAnim = true;
        c.AnimFrame = frame;
    }

    // rule 5: the collision under each heel and toe, where the hook last saw them (cast again only when they moved)
    private void CutRaysFor(CutChara c)
    {
        if (!c.Wanted || !c.HaveAnim || c.AnimFrame < frame - 2) return;
        for (var f = 0; f < 2; f++)
            for (var j = 0; j < 2; j++)
            {
                var i = f * 2 + j;
                var p = j == 0 ? c.AnkleW[f] : c.ToeW[f];
                var startY = c.SoleH[f] + CutFeetRules.RayAbove;
                if (!float.IsFinite(p.X + p.Z + startY)) { c.Ground[i] = float.NaN; continue; }
                var r = c.RayAt[i];
                var moved = MathF.Abs(p.X - r.X) + MathF.Abs(p.Z - r.Z) > CutFeetRules.RayMoved || MathF.Abs(startY - r.Y) > 0.02f;
                if (c.RayDone[i] && !moved && ++c.RayAge[i] <= CutFeetRules.RayRefresh) continue;
                var o = new Vector3(p.X, startY, p.Z);
                c.Ground[i] = BGCollisionModule.RaycastMaterialFilter(o, new Vector3(0f, -1f, 0f), out var hit, CutFeetRules.RayLength)
                              && float.IsFinite(hit.Point.Y) ? hit.Point.Y : float.NaN;
                c.RayAt[i] = o;
                c.RayAge[i] = 0;
                c.RayDone[i] = true;
                cutRaysNow++;
            }
    }

    // in the game's animation update (the detour, the gate held)
    private void CutSolveAll()
    {
        var mgr = GameObjectManager.Instance();
        if (mgr == null) return;
        var objects = mgr->Objects.IndexSorted;
        var dt = cutSolvedFrame == frame ? 0f : frameDt;   // (a second call in one frame moves no track on)
        cutSolvedFrame = frame;
        foreach (var (key, c) in cutChars)
        {
            var o = c.Index < objects.Length ? objects[c.Index].Value : null;
            if (o == null || (nint)o != key || o->EntityId != c.EntityId || (nint)o->DrawObject != c.Draw) continue;
            CutSolve(o, c, dt);
        }
    }

    private void CutSolve(GameObject* o, CutChara c, float dt)
    {
        if (!TryPose(o, out var skel, out var pose, out var map, out _) || !float.IsFinite(map!.StandToe)) { c.Reset(); return; }
        var t = skel->Transform;
        var sy = t.Scale.Y;
        var up = Vector3.Transform(Vector3.UnitY, N(t.Rotation));
        if (!(sy > 0.05f && sy < 20f) || !(up.Y > 0.995f)) { c.Reset(); return; }   // (upright and a sane size, as in gameplay)
        var model = pose->GetSyncedPoseModelSpace();
        if (model == null || model->Data == null || model->Length < map.Count) return;
        var mp = model->Data;
        Span<Vector3> H = stackalloc Vector3[2], K = stackalloc Vector3[2], A = stackalloc Vector3[2], Tt = stackalloc Vector3[2];
        Span<Quaternion> footRot = stackalloc Quaternion[2];
        for (var f = 0; f < 2; f++)
        {
            H[f] = V(mp[map.Thigh[f]].Translation);
            K[f] = V(mp[map.Knee[f]].Translation);
            A[f] = V(mp[map.Foot[f]].Translation);
            Tt[f] = V(mp[map.Toe[f]].Translation);
            footRot[f] = Q(mp[map.Foot[f]].Rotation);
            if (!float.IsFinite(H[f].X + H[f].Y + H[f].Z + K[f].X + K[f].Y + K[f].Z + A[f].X + A[f].Y + A[f].Z + Tt[f].X + Tt[f].Y + Tt[f].Z)) return;
        }
        // the hips' speed across the ground (a walking character's standing foot isn't planted)
        var hip = ToWorld(skel, (H[0] + H[1]) * 0.5f);
        if (dt > 0f)
        {
            var dh = Horizontal(hip - c.HipW);
            if (!c.HaveHip || dh > CutFeetRules.Teleport || !float.IsFinite(dh)) { c.HipSpeed = 0f; c.HaveHipSpeed = false; }
            else if (!c.HaveHipSpeed) { c.HipSpeed = dh / dt; c.HaveHipSpeed = true; }   // ((1.200) the first measure as it is: a walker is known at once)
            else c.HipSpeed += (dh / dt - c.HipSpeed) * (1f - MathF.Exp(-dt / 0.1f));
            if (!float.IsFinite(c.HipSpeed)) c.HipSpeed = 0f;
            c.HipW = hip;
            c.HaveHip = float.IsFinite(hip.X + hip.Z);
        }
        var any = false;
        var counted = false;
        for (var f = 0; f < 2; f++)
        {
            var aw = ToWorld(skel, A[f]);
            var tw = ToWorld(skel, Tt[f]);
            var soleH = aw.Y - map.StandAnkle * sy;
            var soleT = tw.Y - map.StandToe * sy;
            if (dt > 0f)
            {
                c.AnkleW[f] = aw; c.ToeW[f] = tw; c.SoleH[f] = soleH;
                c.HaveAnim = true;
                c.AnimFrame = frame;
            }
            // the ground found where this heel and toe are now (a ray cast at a point more than 3 cm away is someone else's ground: none)
            var gh = c.Ground[f * 2];
            var gt = c.Ground[f * 2 + 1];
            if (!c.RayDone[f * 2] || Horizontal(c.RayAt[f * 2] - aw) > 0.03f) gh = float.NaN;
            if (!c.RayDone[f * 2 + 1] || Horizontal(c.RayAt[f * 2 + 1] - tw) > 0.03f) gt = float.NaN;
            if (!c.Wanted) { gh = float.NaN; gt = float.NaN; }   // (out of the set: eased out)
            // (1.201) the ground as the world's own models have it there (a stair's real tread, a carpet): cutscenes had the
            // collision's alone. Within 2 cm of the collision's, the collision's is kept, as in gameplay on flat ground.
            if (WorldOn && World != null)
            {
                var onWorld = false;
                if (float.IsFinite(gh) && World.Ground(aw.X, aw.Z, gh, out var wh, out _)) { if (MathF.Abs(wh - gh) > GroundCache.Agree) gh = wh; onWorld = true; }
                if (float.IsFinite(gt) && World.Ground(tw.X, tw.Z, gt, out var wt, out _)) { if (MathF.Abs(wt - gt) > GroundCache.Agree) gt = wt; onWorld = true; }
                if (onWorld && dt > 0f) cutOnWorldNow++;
            }
            var inp = new CutFoot.Input
            {
                Dt = dt, Ankle = aw, SoleHeel = soleH, SoleToe = soleT, Span = Horizontal(tw - aw), GHeel = gh, GToe = gt, Max = cutMax,
                Body = c.HipSpeed, Quick = c.Quick || frame - cutAtFrame <= 12,   // ((1.200) or any track that starts just after a cut)
            };
            var foot = c.Feet[f];
            foot.Update(inp, out var shift, out var pitch);
            if (dt > 0f)
            {
                switch (foot.State)
                {
                    case CutFoot.Why.Planted: cutPlantedNow++; break;
                    case CutFoot.Why.Moving: cutMovingNow++; break;
                    case CutFoot.Why.Far: case CutFoot.Why.NotFlat: cutFarNow++; break;
                    case CutFoot.Why.NoGround: cutNoGroundNow++; break;
                }
            }
            if (MathF.Abs(shift) < 0.0005f && MathF.Abs(pitch) < 0.001f) continue;
            // the ankle's target straight up or down in model space (the character stands upright), in model units; the knee bends
            // toward the character's forward (the skeleton's reference pose), as in gameplay
            var target = A[f] + new Vector3(0f, shift / sy, 0f);
            if (!LegIk.Solve(H[f], K[f], A[f], target, map.Forward, out var q1, out var q2, out _, out _, SoftKnee)) continue;   // ((1.202) the softer knee here too)
            var fwd = Tt[f] - A[f];
            fwd.Y = 0f;
            var tilt = LegIk.Pitch(fwd, pitch);
            var th = pose->AccessBoneModelSpace(map.Thigh[f], hkaPose.PropagateOrNot.Propagate);
            if (th == null) continue;
            SetRot(th, q1 * Q(th->Rotation));
            var kn = pose->AccessBoneModelSpace(map.Knee[f], hkaPose.PropagateOrNot.Propagate);
            if (kn != null) SetRot(kn, q2 * Q(kn->Rotation));
            var ft = pose->AccessBoneModelSpace(map.Foot[f], hkaPose.PropagateOrNot.Propagate);
            if (ft != null) SetRot(ft, tilt * footRot[f]);
            // (1.200) the skirt's chains on this side turn with the thigh, as in gameplay (FootIk.cs; "Skirts follow the legs"): a
            // knee lifted by a correction no longer comes through a long robe
            if (skirtFollow > 0f && MathF.Abs(q1.W) < 0.9997f)   // (a turn of 2.8 degrees or more)
            {
                FollowSkirt(pose, map.SkirtF[f], q1, skirtFollow);
                FollowSkirt(pose, map.SkirtS[f], q1, skirtFollow * 0.5f);
            }
            any = true;
            if (dt > 0f)
            {
                cutFeetNow++;
                if (!counted) { cutCharsNow++; counted = true; }
                cutLargestNow = MathF.Max(cutLargestNow, MathF.Abs(shift));
            }
        }
        if (!any) return;
        // both spaces in sync again, as the animation leaves the pose
        pose->GetSyncedPoseLocalSpace();
        var after = pose->GetSyncedPoseModelSpace();
        CutSolved++;
        if (dt > 0f && after != null && after->Data != null && after->Length >= map.Count)
        {
            c.Wrote = true;
            c.WrotePose = (nint)pose;
            c.WroteBone = map.Thigh[MathF.Abs(c.Feet[0].Shift * c.Feet[0].Weight) >= MathF.Abs(c.Feet[1].Shift * c.Feet[1].Weight) ? 0 : 1];
            c.WroteRot = Q(after->Data[c.WroteBone].Rotation);
            c.WroteFrame = frame;
        }
    }

    // whether last frame's writes were still in the pose at its end (as the gameplay feet's CheckKept)
    private void CutCheckKept()
    {
        var mgr = GameObjectManager.Instance();
        if (mgr == null) return;
        var objects = mgr->Objects.IndexSorted;
        int of = 0, ok = 0;
        foreach (var (key, c) in cutChars)
        {
            if (!c.Wrote || c.WroteFrame != frame - 1) continue;
            c.Wrote = false;
            var o = c.Index < objects.Length ? objects[c.Index].Value : null;
            if (o == null || (nint)o != key || o->EntityId != c.EntityId || (nint)o->DrawObject != c.Draw) continue;
            if (!TryPose(o, out _, out var pose, out var map, out _) || (nint)pose != c.WrotePose || c.WroteBone >= map!.Count) continue;
            of++;
            if (MathF.Abs(Quaternion.Dot(Q(pose->ModelPose.Data[c.WroteBone].Rotation), c.WroteRot)) > 0.99999f) ok++;
        }
        if (of > 0) { CutKeptOf = of; CutKeptOk = ok; }
    }

    private void CutReleaseLocked()
    {
        cutChars.Clear();
        CutFollowed = 0;
        cutActive = false;
    }

    /// <summary>(1.63 F) Off (out of the cutscene, the option off): the legs need nothing back, the game poses them afresh every frame.</summary>
    public void CutRelease()
    {
        try { lock (gate) CutReleaseLocked(); }
        catch (Exception ex) { Plugin.Log.Error(ex, "Lightwarden: feet in cutscenes: releasing failed."); }
    }
}
