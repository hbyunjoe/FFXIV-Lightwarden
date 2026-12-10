using System.Numerics;

namespace Lightwarden;

/// <summary>A character as the autofocus sees it (FocusScene fills these each frame).</summary>
internal struct FocusChar
{
    public int Name;
    public byte Kind, Race, Source;
    public byte Flags;
    public float Height;
    public Vector3 Root, Head, EyeL, EyeR, Fwd;
    public int Id;
    public Vector3 HandL, HandR, HeadB, Pelvis;
    public Vector3 HandWL, HandWR;
}

internal sealed class FocusDirector
{
    public sealed class Settings
    {
        public float FClose = 2.0f, FMedium = 2.8f, FFull = 4.0f, FWide = 8.0f;
        public float FHoldTwo = 5.6f;
        public float RackSeconds = 0.8f;
        public bool AuthoredHint = true;
        public bool Listener = true;
        public float SensorMm = 36f;
        public bool FollowAuthoredRacks = true;
        public bool AuthoredWhenNoFace = true;
        public bool SnapAfterNoFace = true;
        public bool CloseUps = true;
        public float Freedom = 0f;
        public bool Actor = false;
        public float ActorSpeed = 0.35f;
        public bool RowRack = false;
        public float RowChance = 0.35f;
        public int Seed = 0;
        public bool UseDepth = false;
        public bool DepthHidden = true;
        public bool DepthObjects = true;
        public bool DepthHeld = true;
        public bool DepthShown = false;
        public bool TargetHint = false;
        public bool Fixes0991 = true;
        public bool Calm = true;
        public bool CalmActor = true;
        public bool CalmWinner = true;
        public bool CalmDepthFollow = true;
        public bool CalmNoSnaps = true;
        public bool CalmFNumber = true;
        public bool CalmDepthHysteresis = true;
        public bool CalmRackLength = true;
        public bool CalmEmptyAir = true;
        public bool HintFixes = true;
    }

    public const float RackMoved = 0.22f;
    public const float OffFace = 0.35f;
    public const double OffFaceSeconds = 0.3;
    public const double ShotSettleSeconds = 0.15;
    public const double NoFaceSnapSeconds = 0.6;
    public const double SwingSettleSeconds = 0.25;
    public const float NearestFace = 0.1f;
    public const float EyeFront = 0.005f;
    public const float EyeZone = 0.010f;
    public const float EyeSpacing = 0.057f;
    public const float FMaxEye = 22f;
    public const double NewSceneGap = 1.0;
    public const float LocationJump = 100f;
    public const float SceneStops = 0.5f;
    public const float HeadWeight = 1.5f;
    public const float WalkAllowance = 0.6f;
    public const double ActorLeadSeconds = 0.2;
    public const double ActorHoldSeconds = 1.5;
    public const double RowShotSeconds = 2.0;
    public const double RowQuietSeconds = 1.0;
    public const float RowApart = 3f;
    public const float RowRackScale = 2f;
    public const float HiddenBy = 0.85f;
    public const float ObjectBand = 0.12f;
    public const double HeldStartSeconds = 0.3, PointEndSeconds = 0.4, PointStartSeconds = 0.4;
    public const double FirstMapSeconds = 0.3;
    public const float StandingSlope = 1.6f;
    public const float TargetHintWindow = 0.08f;

    public enum Reason : byte { None = 0, Speaker = 1, Listener = 2, Face = 3, TwoFaces = 4, Authored = 5, Hint = 6, AuthoredRack = 7, Actor = 8, RowRack = 9, Object = 10, Held = 11, Shown = 12 }

    public Settings Set = new();

    public bool Valid { get; private set; }
    public float Focus { get; private set; }
    public float FNumber { get; private set; }
    public Vector3 Point { get; private set; }
    public int SubjectName { get; private set; } = -1;
    public Reason Why { get; private set; }
    public int Shot { get; private set; }
    public bool CutNow { get; private set; }
    public float TargetFocus { get; private set; }
    public float Score { get; private set; }
    private int fx;
    public int CalmBits { get; private set; }
    private bool aimObjOn; private double aimObjShot = double.NaN; private Vector3 aimObjP;
    private bool calmAimActed;
    private double lastChangeT = -1e9, actorTakeT = -1e9;
    private int heldTrackKey = -1, heldTrackHand = -1, shownTrackKey = -1, shownTrackHand = -1;
    private float heldRatio = 1f, shownRatio = 1f;
    private bool objTrack; private Vector3 objTrackP; private float objConfZ;
    private int lastHolder = -3; private float lastPointTarget = 1f;
    private float tanHNow = 0.5f, aspectNow = 16f / 9f;
    public float FShot { get; private set; }
    public float Stops { get; private set; }
    public float SceneStopsNow => sceneDraw * MathF.Min(SceneStops, MathF.Max(Set.Freedom, 0f));
    public float EyeF { get; private set; }
    public bool EyeBinds { get; private set; }
    public int Scenes { get; private set; }
    /// <summary>Each input character's action this frame (m/s, walking taken off); 0 without its body points.</summary>
    public readonly float[] CharAct = new float[32];
    public bool DepthOk { get; private set; }
    public int HiddenNow { get; private set; }
    public float ObjectDist { get; private set; }
    public int ObjectTiles { get; private set; }
    public float CutDist { get; private set; }
    public readonly byte[] CharHidden = new byte[32];

    public struct Input
    {
        public double T;
        public bool Cut;
        public Vector3 CamPos, CamLook;
        public float FoV, Aspect;
        public bool DofOn, Authored;
        public float AuthFocus, AuthF;
        public int Speaker;
        public int Text;
        public bool Swing;
        public float Night;
        public DepthMap? Depth;
    }

    private struct Cand
    {
        public int Index;
        public Vector3 P;
        public float Z, Sx, Sy, FaceFrac, Facing, Score;
        public bool InFrame, IsSpeaker;
        public float F, Zone;
        public bool Hidden;
    }
    private readonly Cand[] cands = new Cand[32];
    private int nCand;

    private int curName = -1;
    private Vector3 curRoot;
    private bool haveCur;
    private int pendName = -1;
    private Vector3 pendRoot;
    private double pendSince;
    private int lastSpeaker = -1, lastText = -1;
    private double lineSince = -1e9;
    private float inv = 0f;
    private float rackFrom, rackDur = 1f;
    private double rackStart = -1e9;
    private float fNow, fTarget;
    private int shotNow, shotPend;
    private double shotPendSince, cutAt = -1e9;
    private double mapCutAt = -1;
    private bool started;
    private bool holdTwo, lastHoldTwo;
    private double lastT;
    private float authRef;
    private float authPrev;
    private double offFaceSince = -1;
    private bool followAuth;
    private bool authNoFace;
    private double lastFaceT = -1e9;
    private bool lastValid;
    private double swingUntil = -1e9;
    private float lastAuthRaw;
    private float lastTargetDist = -1f;
    private bool offSubject;
    private double seenT = -1e9;
    private Vector3 seenCam, seenFwd;
    private float sceneDraw;
    private Random? rng;
    private readonly Vector3[] placeAt = new Vector3[8];
    private readonly float[] placeDraw = new float[8];
    private int nPlaces, placeNext;
    private float camSpeed, camTurn;
    private float ctxNow;
    private double ctxPendSince = -1;
    private float lastEyeNeed;
    private double authMovedT = -1e9;
    private struct Track
    {
        public int Key, Id, Name, Seen;
        public double T;
        public Vector3 Root, Pelvis, HandL, HandR, HeadB;
        public bool Body, HaveAct;
        public float Act, Loco;
        public Vector3 HandWL, HandWR;
        public float HandSpeed;
    }
    private readonly Track[] tracks = new Track[48];
    private int nTracks, nextKey = 1, frameNo;
    private readonly int[] charKey = new int[32];
    private readonly int[] charSlot = new int[32];
    private int actorKey = -1, actorPend = -1;
    private double actorPendSince, actorUntil = -1e9;
    private double rowShot = double.NaN;
    private double rowAt = -1;
    private int rowKey = -1;
    private double lastTalkT = -1e9;
    private readonly int[] rowIdx = new int[32], rowGrp = new int[32];
    private bool heldOn, shownOn, objOn;
    private double heldSince = -1, heldLost = -1, shownSince = -1, shownLost = -1, objSince = -1, objLost = -1;
    private Vector3 heldP, shownP, objP;
    private float heldZ, shownZ, objZ;
    private int heldName = -1, shownName = -1;
    private int lastPointKind = -1;
    private bool pointHeld;

    /// <summary>Frames where a rule decided.</summary>
    public int RuleFollowFrames { get; private set; }
    public int RuleNoFaceFrames { get; private set; }
    public int RuleSnaps { get; private set; }
    /// <summary>Frames the eye's need set the f-number; times focus went to whoever acts; racks along a row.</summary>
    public int RuleEyeFrames { get; private set; }
    public int RuleActorTakeovers { get; private set; }
    public int RuleRowRacks { get; private set; }
    /// <summary>Frames focused on an object at the cutscene's distance, on what a character holds, on an object held up; frames with a face hidden behind something.</summary>
    public int RuleObjectFrames { get; private set; }
    public int RuleHeldFrames { get; private set; }
    public int RuleShownFrames { get; private set; }
    public int RuleHiddenFrames { get; private set; }

    public void Reset()
    {
        Valid = false; haveCur = false; curName = pendName = -1; started = false; nCand = 0;
        Shot = shotNow = 0; SubjectName = -1; Why = Reason.None;
        followAuth = false; authNoFace = false; offFaceSince = -1; authRef = 0f; authPrev = 0f; lastValid = false;
        actorKey = actorPend = -1; rowKey = -1; rowAt = -1; EyeF = 0f; EyeBinds = false; Stops = 0f;
        heldOn = shownOn = objOn = false; heldSince = shownSince = objSince = -1; lastPointKind = -1; DepthOk = false; mapCutAt = -1; pointHeld = false;
        aimObjOn = false; CalmBits = 0;
        Array.Clear(CharAct);
        Array.Clear(CharHidden);
    }

    public void Update(in Input i, ReadOnlySpan<FocusChar> chars)
    {
        fx = !Set.Calm ? 0 : (Set.CalmActor ? 1 : 0) | (Set.CalmWinner ? 2 : 0) | (Set.CalmDepthFollow ? 4 : 0) | (Set.CalmNoSnaps ? 8 : 0)
            | (Set.CalmFNumber ? 16 : 0) | (Set.CalmDepthHysteresis ? 32 : 0) | (Set.CalmRackLength ? 64 : 0) | (Set.CalmEmptyAir ? 128 : 0);
        calmAimActed = false;
        var dtSeen = i.T - seenT;
        if (dtSeen > NewSceneGap || dtSeen < 0) { nPlaces = 0; NewPlace(i.CamPos); }
        else if (i.Cut && Vector3.Distance(i.CamPos, seenCam) > LocationJump)
        {
            var found = -1; var bestD = LocationJump;
            for (var p = 0; p < nPlaces; p++) { var dd = Vector3.Distance(placeAt[p], i.CamPos); if (dd <= bestD) { bestD = dd; found = p; } }
            if (found >= 0) sceneDraw = placeDraw[found]; else NewPlace(i.CamPos);
        }
        var prevCam = seenCam; var prevFwd = seenFwd;
        seenT = i.T; seenCam = i.CamPos;

        CutNow = i.Cut || !started;
        var fwd = i.CamLook - i.CamPos;
        if (fwd.LengthSquared() < 1e-8f || !(i.FoV > 0.01f && i.FoV < 3f)) { Reset(); return; }
        fwd = Vector3.Normalize(fwd);
        seenFwd = fwd;
        var right = Vector3.Cross(Vector3.UnitY, fwd);
        right = right.LengthSquared() > 1e-8f ? Vector3.Normalize(right) : Vector3.UnitX;
        var up = Vector3.Cross(fwd, right);
        var tanH = MathF.Tan(0.5f * i.FoV);
        var aspect = i.Aspect > 0.3f && i.Aspect < 5f ? i.Aspect : 16f / 9f;
        tanHNow = tanH; aspectNow = aspect;
        var map = Set.UseDepth ? i.Depth : null;
        var mapOk = map != null && map.Matches(i.CamPos, fwd, tanH);
        DepthOk = mapOk; HiddenNow = 0; ObjectDist = 0f; ObjectTiles = 0;
        Array.Clear(CharHidden);

        if (CutNow) { cutAt = i.T; lastChangeT = i.T; }
        var firstMap = mapOk && !CutNow && mapCutAt != cutAt && i.T - cutAt <= FirstMapSeconds;
        if (mapOk && !CutNow) mapCutAt = cutAt;
        if (i.Swing) swingUntil = i.T + SwingSettleSeconds;
        var swinging = !CutNow && i.T <= swingUntil;
        var atDefault = MathF.Abs(i.AuthFocus - 3.0f) <= 0.02f && MathF.Abs(lastAuthRaw - 3.0f) <= 0.02f;
        var targetDist = (i.CamLook - i.CamPos).Length();
        var onTarget = MathF.Abs(i.AuthFocus - targetDist) <= 0.002f * MathF.Max(targetDist, 0.5f);
        var targetRound = MathF.Abs(targetDist - MathF.Round(targetDist * 4f) * 0.25f) < 0.001f && (CutNow || MathF.Abs(targetDist - lastTargetDist) < 0.0005f);
        var at5 = Set.Fixes0991 && MathF.Abs(i.AuthFocus - 5.0f) <= 0.002f && (!onTarget || (Set.HintFixes && targetRound));
        lastAuthRaw = i.AuthFocus;
        var authOk = i.Authored && i.DofOn && i.AuthFocus > 0.1f && !atDefault && !at5;
        var cutDist = authOk ? i.AuthFocus : targetDist > 0.15f && targetDist < 300f && MathF.Abs(targetDist - 3f) > 0.02f ? targetDist : 0f;
        CutDist = cutDist;
        var wasFollow = followAuth;
        if (!authOk || CutNow || i.T - cutAt < ShotSettleSeconds || authRef <= 0f)
        {
            authRef = authOk ? i.AuthFocus : 0f; followAuth = false; offFaceSince = -1;
        }
        var authLast = authPrev;
        authPrev = authOk ? i.AuthFocus : 0f;
        if (authOk && authLast > 0f && dtSeen > 0 && dtSeen <= 0.25 && MathF.Abs(MathF.Log(i.AuthFocus / authLast)) > 0.08f * (float)dtSeen) authMovedT = i.T;
        if (i.Speaker != lastSpeaker || (i.Text != lastText && i.Text >= 0)) lineSince = i.T;
        lastSpeaker = i.Speaker; lastText = i.Text;
        var speakerSettled = i.Speaker >= 0 && i.T - lineSince >= 0.25;
        if (i.Text >= 0 || i.Speaker >= 0) lastTalkT = i.T;

        if (CutNow || !(dtSeen > 0 && dtSeen <= 0.25)) { camSpeed = 0f; camTurn = 0f; }
        else
        {
            var a = 1f - MathF.Exp(-(float)dtSeen / 0.3f);
            camSpeed += (Vector3.Distance(i.CamPos, prevCam) / (float)dtSeen - camSpeed) * a;
            var turn = MathF.Acos(Math.Clamp(Vector3.Dot(fwd, prevFwd), -1f, 1f)) * 180f / MathF.PI;
            camTurn += (turn / (float)dtSeen - camTurn) * a;
        }

        UpdateTracks(i, chars);

        nCand = 0;
        var minZ = Set.CloseUps ? NearestFace : 0.2f;
        for (var k = 0; k < chars.Length && k < charKey.Length && nCand < cands.Length; k++)
        {
            ref readonly var c = ref chars[k];
            if (c.Source == 0) continue;
            var p = Vector3.DistanceSquared(c.EyeL, i.CamPos) <= Vector3.DistanceSquared(c.EyeR, i.CamPos) ? c.EyeL : c.EyeR;
            var v = p - i.CamPos;
            var z = Vector3.Dot(v, fwd);
            if (z < minZ) continue;
            ref var d = ref cands[nCand++];
            d = default;
            d.Index = k; d.P = p; d.Z = z;
            d.Sx = Vector3.Dot(v, right) / (z * tanH * aspect);
            d.Sy = Vector3.Dot(v, up) / (z * tanH);
            d.InFrame = MathF.Abs(d.Sx) < 0.97f && MathF.Abs(d.Sy) < 0.97f;
            d.FaceFrac = 0.22f / (2f * z * tanH);
            var dir = Vector3.Normalize(v);
            var cf = c.Fwd.LengthSquared() > 1e-6f ? Vector3.Normalize(c.Fwd) : -dir;
            d.Facing = Vector3.Dot(cf, -dir);
            if (Set.Fixes0991 && !d.InFrame && MathF.Abs(d.Sx) < 0.97f && d.Sy >= 0.97f && d.Sy - 0.636f * d.FaceFrac < 0.97f && d.FaceFrac >= 0.3f && d.Facing >= 0.35f)
                d.InFrame = true;
            d.IsSpeaker = i.Speaker >= 0 && c.Name == i.Speaker;
            d.F = z;
            if (Set.CloseUps)
            {
                var s = 1f;
                if (c.Source == 1)
                {
                    var spacing = Vector3.Distance(c.EyeL, c.EyeR);
                    if (spacing > 0.02f && spacing < 0.15f) s = Math.Clamp(spacing / EyeSpacing, 0.5f, 1.6f);
                }
                d.F = MathF.Max(z - EyeFront * s, 0.5f * NearestFace);
                d.Zone = EyeZone * s;
            }
            if (mapOk && Set.DepthHidden && d.InFrame && map!.Tile(p, out var ti, out var mz))
            {
                var far = map.Max[ti];
                if (far > 0f && far < HiddenBy * mz - 0.1f)
                {
                    d.InFrame = false; d.Hidden = true; HiddenNow++;
                    if (k < CharHidden.Length) CharHidden[k] = 1;
                }
            }
        }
        if (HiddenNow > 0) RuleHiddenFrames++;
        var mapCut = firstMap && HiddenNow > 0;

        var ots = -1;
        if (Set.Listener && speakerSettled)
        {
            for (var a = 0; a < nCand; a++)
            {
                ref var s = ref cands[a];
                if (!s.IsSpeaker) continue;
                var nearFrame = MathF.Abs(s.Sx) < 1.4f && MathF.Abs(s.Sy) < 1.6f;
                if (!nearFrame || !(s.Facing < 0.35f || !s.InFrame)) continue;
                for (var b = 0; b < nCand; b++)
                {
                    ref var l = ref cands[b];
                    if (b == a || l.IsSpeaker || !l.InFrame || l.Facing < 0.4f || l.Z < s.Z * 1.3f) continue;
                    if (Set.Fixes0991 && l.FaceFrac < 0.04f) continue;
                    if (ots < 0 || l.FaceFrac > cands[ots].FaceFrac) ots = b;
                }
            }
        }

        var best = -1; var second = -1;
        var authHint = Set.AuthoredHint && i.Authored && i.DofOn && i.AuthFocus > 0.1f && MathF.Abs(i.AuthFocus - 3.0f) > 0.02f && !at5;
        var hintDist = i.AuthFocus;
        var targetHint = false;
        if (!authHint && Set.AuthoredHint && Set.TargetHint && !authOk && cutDist > 0f && !targetRound) { authHint = true; hintDist = cutDist; targetHint = true; }
        lastTargetDist = targetDist;
        var hintBoost = authHint;
        var hintWin = 0.25f;
        if (targetHint && Set.HintFixes)
        {
            hintWin = TargetHintWindow;
            if (speakerSettled)
                for (var a = 0; a < nCand; a++)
                    if (cands[a].IsSpeaker && cands[a].InFrame && cands[a].Facing >= 0.35f) { hintBoost = false; break; }
        }
        for (var a = 0; a < nCand; a++)
        {
            ref var d = ref cands[a];
            if (!d.InFrame) continue;
            ref readonly var c = ref chars[d.Index];
            var score = MathF.Sqrt(Math.Clamp(d.FaceFrac / 0.12f, 0.02f, 2.0f));
            score *= Facing(d.Facing);
            var place = 1f - 0.35f * d.Sx * d.Sx - 0.2f * d.Sy * d.Sy;
            if (MathF.Abs(d.Sx) > 0.85f || MathF.Abs(d.Sy) > 0.85f) place *= 0.6f;
            score *= MathF.Max(place, 0.2f);
            if ((c.Flags & 1) == 0) score *= 0.5f;
            if (c.Kind is 8 or 9 or 15) score *= 0.4f;
            if (NameEmpty(c, i) && c.Kind != 1) score *= 0.45f;
            if (d.IsSpeaker) score *= !speakerSettled ? 1.3f : d.Facing >= 0.35f ? 2.0f : d.Facing > -0.2f ? 1.25f : 1.0f;
            if (Set.Fixes0991 && d.IsSpeaker && speakerSettled && d.Facing < 0.35f && d.FaceFrac >= 0.2f && ots < 0) score *= 2f;
            if (a == ots) score *= 2.4f;
            if (hintBoost)
            {
                var rel = MathF.Abs(d.Z - hintDist) / MathF.Max(hintDist, 0.3f);
                score *= 1f + 1.5f * MathF.Exp(-(rel / hintWin) * (rel / hintWin));
            }
            if (haveCur && !CutNow && !mapCut && IsCur(c)) score *= 1.5f;
            d.Score = score;
            if (best < 0 || score > cands[best].Score) { second = best; best = a; }
            else if (second < 0 || score > cands[second].Score) second = a;
        }

        if (Set.FollowAuthoredRacks && authOk && authRef > 0f && !CutNow)
        {
            var away = true; var anyFace = false; var nearing = false;
            for (var a = 0; a < nCand; a++)
            {
                if (!cands[a].InFrame) continue;
                anyFace = true;
                if (MathF.Abs(cands[a].Z - i.AuthFocus) / MathF.Max(i.AuthFocus, 0.3f) < OffFace) away = false;
                if (authLast > 0f && MathF.Abs(MathF.Log(i.AuthFocus / cands[a].Z)) < MathF.Abs(MathF.Log(authLast / cands[a].Z)) - 1e-4f) nearing = true;
            }
            var racked = MathF.Abs(MathF.Log(i.AuthFocus / authRef)) > RackMoved;
            if (followAuth)
            {
                if (!away || !anyFace) { followAuth = false; authRef = i.AuthFocus; offFaceSince = -1; }
            }
            else if (racked && away && anyFace && !nearing)
            {
                if (offFaceSince < 0) offFaceSince = i.T;
                if (i.T - offFaceSince >= OffFaceSeconds) followAuth = true;
            }
            else offFaceSince = -1;
        }
        else if (!Set.FollowAuthoredRacks) { followAuth = false; offFaceSince = -1; }

        int chosen = -1;
        var hold = false;
        if (best >= 0 && cands[best].Score > 0.06f)
        {
            ref readonly var bc = ref chars[cands[best].Index];
            if (CutNow || mapCut || !haveCur || IsCur(bc)) { chosen = best; pendName = -1; }
            else
            {
                var curIdx = -1;
                for (var a = 0; a < nCand; a++) if (cands[a].InFrame && IsCur(chars[cands[a].Index])) curIdx = a;
                if (curIdx < 0)
                {
                    var same = pendName == bc.Name && Vector3.Distance(pendRoot, bc.Root) < 1.5f;
                    if (!same) { pendName = bc.Name; pendRoot = bc.Root; pendSince = i.T; }
                    if (cands[best].Score >= 0.3f && (i.T - pendSince >= 0.4 || swinging || SpeakerNow(best, speakerSettled, i.T))) { chosen = best; pendName = -1; }
                    else { hold = true; pendRoot = bc.Root; }
                }
                else
                {
                    var same = pendName == bc.Name && Vector3.Distance(pendRoot, bc.Root) < 1.5f;
                    if (!same) { pendName = bc.Name; pendRoot = bc.Root; pendSince = i.T; }
                    var story = cands[best].IsSpeaker || best == ots;
                    var fix2 = (fx & 2) != 0 && !story;
                    chosen = SpeakerNow(best, speakerSettled, i.T)
                        || i.T - pendSince >= (fix2 ? 1.0 : 0.4) && (!fix2 || cands[best].Score >= 1.1f * cands[curIdx].Score) ? best : curIdx;
                    if (chosen == best) pendName = -1; else pendRoot = bc.Root;
                }
            }
        }

        var actorIdx = -1;
        var speakerSeen = false;
        if (i.Speaker >= 0)
        {
            if (ots >= 0) speakerSeen = true;
            else for (var a = 0; a < nCand; a++) if (cands[a].IsSpeaker && cands[a].InFrame) speakerSeen = true;
        }
        var actorBlocked = !Set.Actor || CutNow || speakerSeen || followAuth || i.T - authMovedT < 1.0;
        if (actorBlocked) { actorKey = -1; actorPend = -1; }
        else
        {
            float e1 = 0f, e2 = 0f; var a1 = -1;
            for (var a = 0; a < nCand; a++)
            {
                ref var d = ref cands[a];
                if (!d.InFrame || d.Score < 0.1f) continue;
                ref readonly var c = ref chars[d.Index];
                if (c.Kind is 8 or 9 or 15 || (c.Flags & 2) == 0) continue;
                var e = d.Index < CharAct.Length ? CharAct[d.Index] : 0f;
                if (e > e1) { e2 = e1; e1 = e; a1 = a; } else if (e > e2) e2 = e;
            }
            var fix1 = (fx & 1) != 0;
            var leader = a1 >= 0 && e1 >= Set.ActorSpeed && e1 >= 2f * e2 + 0.05f && (!fix1 || cands[a1].FaceFrac >= 0.05f) ? charKey[cands[a1].Index] : -1;
            if (leader > 0 && leader == actorPend)
            {
                if (i.T - actorPendSince >= (fix1 ? 0.5 : ActorLeadSeconds) && (!fix1 || actorKey == leader || i.T - lastChangeT >= 1.0))
                {
                    if (actorKey != leader) { actorKey = leader; RuleActorTakeovers++; actorTakeT = i.T; }
                    actorUntil = fix1 ? Math.Max(i.T + ActorHoldSeconds, actorTakeT + 2.5) : i.T + ActorHoldSeconds;
                }
            }
            else { actorPend = leader; actorPendSince = i.T; }
            if (actorKey > 0)
            {
                if (i.T <= actorUntil) for (var a = 0; a < nCand; a++) if (cands[a].InFrame && charKey[cands[a].Index] == actorKey) actorIdx = a;
                if (actorIdx < 0) actorKey = -1;
            }
        }
        if (actorIdx >= 0) { chosen = actorIdx; hold = false; pendName = -1; }

        var heldCond = false; var shownCond = false; var objCond = false;
        int heldHandNow = -1, shownKeyNow = -1, shownHandNow = -1; float heldRatioNow = 1f, shownRatioNow = 1f; var heldKeyFound = -1;
        if (mapOk && !followAuth && !CutNow)
        {
            var bestCentre = float.MaxValue; var heldKeyNow = -1;
            if (Set.DepthHeld || Set.DepthShown)
            {
                for (var k = 0; k < chars.Length && k < charKey.Length; k++)
                {
                    ref readonly var c = ref chars[k];
                    if ((c.Flags & 2) == 0 || c.Source == 0 || c.Kind is 8 or 9 or 15) continue;
                    var eye = 0.5f * (c.EyeL + c.EyeR);
                    var toCam = i.CamPos - eye;
                    if (toCam.LengthSquared() < 1e-6f || c.Fwd.LengthSquared() < 1e-6f) continue;
                    var cfw = Vector3.Normalize(c.Fwd);
                    var facing = Vector3.Dot(cfw, Vector3.Normalize(toCam));
                    var faceIdx = -1;
                    for (var a = 0; a < nCand; a++) if (cands[a].Index == k) faceIdx = a;
                    for (var hnd = 0; hnd < 2; hnd++)
                    {
                        var h = hnd == 0 ? c.HandWL : c.HandWR;
                        var vh = h - i.CamPos;
                        var zh = Vector3.Dot(vh, fwd);
                        if (!(zh > 0.15f)) continue;
                        var hx = Vector3.Dot(vh, right) / (zh * tanH * aspect);
                        var hy = Vector3.Dot(vh, up) / (zh * tanH);
                        if (!map!.Tile(h, out var ht, out var mz)) continue;
                        if ((fx & 4) != 0 && zh > 0.22f / (2f * 0.04f * tanH)) continue;
                        var near = map.Min[ht];
                        if (!(near > 0f) || near < 0.8f * mz) continue;
                        var focusZ = near <= mz && near >= 0.85f * mz ? zh * near / mz : zh;
                        if (Set.DepthHeld && facing < 0.35f && MathF.Abs(hx) < 0.65f && MathF.Abs(hy) < 0.75f)
                        {
                            var look = Vector3.Dot(cfw, Vector3.Normalize(h - eye));
                            var flat = new Vector3(cfw.X, 0f, cfw.Z);
                            var front = flat.LengthSquared() > 1e-6f ? Vector3.Dot(h - c.Pelvis, Vector3.Normalize(flat)) : 0f;
                            var centre = hx * hx + hy * hy;
                            if ((fx & 4) != 0 && heldOn && charKey[k] == heldTrackKey && hnd == heldTrackHand) centre -= 10f;
                            if (look > 0.5f && front > 0.1f && centre < bestCentre)
                            {
                                heldCond = true; bestCentre = centre; heldKeyNow = charKey[k];
                                heldP = h; heldZ = focusZ; heldName = c.Name;
                                heldHandNow = hnd; heldRatioNow = zh > 0.05f ? focusZ / zh : 1f;
                            }
                        }
                        if (Set.DepthShown && facing >= 0.35f && faceIdx >= 0 && cands[faceIdx].InFrame && MathF.Abs(hx) < 0.6f && MathF.Abs(hy) < 0.7f
                            && !(speakerSettled && c.Name == i.Speaker) && h.Y > c.Pelvis.Y + 0.2f && zh < 0.85f * cands[faceIdx].Z - 0.1f
                            && HandSpeed(k) < 0.5f && NeedF(cands[faceIdx].F, focusZ, tanH, aspect) > MathF.Max(fNow, 1f)
                            && (!shownCond || focusZ < shownZ))
                        {
                            shownCond = true; shownP = h; shownZ = focusZ; shownName = c.Name;
                            shownKeyNow = charKey[k]; shownHandNow = hnd; shownRatioNow = zh > 0.05f ? focusZ / zh : 1f;
                        }
                    }
                }
                heldKeyFound = heldKeyNow;
                if (heldCond)
                    for (var a = 0; a < nCand; a++)
                        if (cands[a].InFrame && cands[a].Facing >= 0.35f && cands[a].Score >= 0.3f && charKey[cands[a].Index] != heldKeyNow) { heldCond = false; break; }
            }
            if (Set.DepthObjects && cutDist > 0f)
            {
                var faceAt = false;
                for (var a = 0; a < nCand; a++) if (cands[a].InFrame && MathF.Abs(cands[a].Z - cutDist) / MathF.Max(cutDist, 0.3f) < OffFace) faceAt = true;
                for (var a = 0; a < nCand; a++) if (cands[a].InFrame && cands[a].Score >= 0.3f && cands[a].Z <= cutDist) faceAt = true;
                if (!faceAt && FindObject(map!, cutDist, out var n, out var cx, out var cy, out var oz, out var bw, out var bh))
                {
                    var share = n / (float)(map!.W * map.H);
                    if (share <= 0.4f && bw <= 0.6f * map.W && bh <= 0.8f * map.H && MathF.Abs(cx) < 0.7f && MathF.Abs(cy) < 0.75f)
                    {
                        ObjectTiles = n; ObjectDist = oz;
                        var place = MathF.Max(1f - 0.35f * cx * cx - 0.2f * cy * cy, 0.2f);
                        var objScore = MathF.Sqrt(Math.Clamp(share / 0.05f, 0.02f, 2f)) * place * 2.5f * (objOn ? 1.5f : 1f);
                        var faceScore = best >= 0 ? cands[best].Score : 0f;
                        var speakerFacing = false;
                        for (var a = 0; a < nCand; a++) if (cands[a].InFrame && cands[a].IsSpeaker && speakerSettled && cands[a].Facing >= 0.35f) speakerFacing = true;
                        if (objScore > faceScore && !speakerFacing)
                        {
                            objCond = true;
                            objP = map.CamPos + oz * (map.Fwd + cx * map.TanX * map.Right + cy * map.TanY * map.Up);
                            objZ = MathF.Max(Vector3.Dot(objP - i.CamPos, fwd), 0.05f);
                        }
                    }
                }
            }
        }
        if (CutNow) { heldOn = shownOn = objOn = false; heldSince = shownSince = objSince = -1; }
        var fix32 = (fx & 32) != 0;
        if (fix32 && speakerSettled)
            for (var a = 0; a < nCand; a++)
                if (cands[a].InFrame && cands[a].IsSpeaker && cands[a].Facing >= 0.35f)
                {
                    if (!heldCond && heldOn) { heldOn = false; heldSince = -1; }
                    if (!shownCond && shownOn) { shownOn = false; shownSince = -1; }
                    if (!objCond && objOn) { objOn = false; objSince = -1; }
                    break;
                }
        var wasHeld = heldOn; var wasShown = shownOn; var wasObj = objOn;
        var holderSpeaks = speakerSettled && i.Speaker >= 0;
        Step(ref heldOn, ref heldSince, ref heldLost, heldCond, i.T, fix32 ? 0.5 : HeldStartSeconds, fix32 && !(holderSpeaks && heldName == i.Speaker) ? 0.8 : PointEndSeconds, firstMap);
        Step(ref shownOn, ref shownSince, ref shownLost, shownCond, i.T, fix32 ? 0.6 : PointStartSeconds, fix32 && !(holderSpeaks && shownName == i.Speaker) ? 0.8 : PointEndSeconds, false);
        Step(ref objOn, ref objSince, ref objLost, objCond, i.T, fix32 ? 0.7 : PointStartSeconds, fix32 ? 0.8 : PointEndSeconds, i.T - cutAt < 0.5 || best < 0);
        if ((fx & 4) != 0)
        {
            if (heldCond && heldKeyFound > 0)
            {
                if (!wasHeld || heldKeyFound != heldTrackKey || heldHandNow != heldTrackHand) { heldTrackKey = heldKeyFound; heldTrackHand = heldHandNow; heldRatio = heldRatioNow; }
                else heldRatio += (heldRatioNow - heldRatio) * 0.25f;
            }
            if (heldOn && FollowHand(chars, heldTrackKey, heldTrackHand, i.CamPos, fwd, out var hp, out var hz)) { heldP = hp; heldZ = hz * heldRatio; }
            if (shownCond && shownKeyNow > 0)
            {
                if (!wasShown || shownKeyNow != shownTrackKey || shownHandNow != shownTrackHand) { shownTrackKey = shownKeyNow; shownTrackHand = shownHandNow; shownRatio = shownRatioNow; }
                else shownRatio += (shownRatioNow - shownRatio) * 0.25f;
            }
            if (shownOn && FollowHand(chars, shownTrackKey, shownTrackHand, i.CamPos, fwd, out var sp2, out var sz2)) { shownP = sp2; shownZ = sz2 * shownRatio; }
            if (!objOn) objTrack = false;
            else
            {
                if (!objTrack) { objTrackP = objP; objTrack = true; objConfZ = MathF.Max(Vector3.Dot(objP - i.CamPos, fwd), 0.05f); }
                else if (objCond)
                {
                    var zp = Vector3.Dot(objTrackP - i.CamPos, fwd);
                    var zm = Vector3.Dot(objP - i.CamPos, fwd);
                    if (zp > 0.05f && MathF.Abs(zm - zp) <= 0.15f * zp) { objTrackP += (objP - objTrackP) * 0.15f; objConfZ = zp; }
                }
                var zk = Vector3.Dot(objTrackP - i.CamPos, fwd);
                if (!(zk > objConfZ / 1.5f && zk < objConfZ * 1.5f))
                {
                    if (objCond) { objTrackP = objP; objConfZ = MathF.Max(Vector3.Dot(objP - i.CamPos, fwd), 0.05f); }
                    else { objOn = false; objSince = -1; objTrack = false; }
                }
                if (objTrack) { objP = objTrackP; objZ = MathF.Max(Vector3.Dot(objTrackP - i.CamPos, fwd), 0.05f); }
            }
        }
        var pointKind = heldOn ? 0 : shownOn ? 1 : objOn && actorIdx < 0 ? 2 : -1;

        var rowNow = -1; var rowStart = false;
        if (CutNow || !Set.RowRack || actorIdx >= 0 || followAuth || pointKind >= 0 || i.T - lastTalkT < RowQuietSeconds) { rowKey = -1; rowAt = -1; }
        else if (rowKey > 0)
        {
            for (var a = 0; a < nCand; a++) if (cands[a].InFrame && charKey[cands[a].Index] == rowKey) rowNow = a;
            if (rowNow < 0) rowKey = -1;
        }
        else if (chosen >= 0 && !hold && i.T - cutAt >= RowShotSeconds)
        {
            var other = second >= 0 && second != chosen ? second : best != chosen ? best : -1;
            if (rowShot != cutAt)
            {
                if (RowNext(chosen, lastHoldTwo ? other : -1, tanH, aspect) >= 0)
                {
                    rng ??= Set.Seed != 0 ? new Random(Set.Seed) : new Random();
                    rowShot = cutAt;
                    rowAt = rng.NextDouble() < Set.RowChance ? i.T + 0.3 + 0.9 * rng.NextDouble() : -1;
                }
            }
            else if (rowAt >= 0 && i.T >= rowAt)
            {
                rowAt = -1;
                var n = RowNext(chosen, lastHoldTwo ? other : -1, tanH, aspect);
                if (n >= 0) { rowKey = charKey[cands[n].Index]; rowNow = n; rowStart = true; RuleRowRacks++; }
            }
        }
        if (rowNow >= 0) { chosen = rowNow; hold = false; pendName = -1; }

        float target; Reason why;
        holdTwo = false;
        var needTwo = 0f;
        var eyeNeed = 0f;
        var snap = mapCut;
        var wasNoFace = authNoFace;
        authNoFace = false;
        if (best < 0 && haveCur && !CutNow && Valid && !mapCut) hold = true;
        if (CutNow || pointKind >= 0) pointHeld = false;
        else if (lastPointKind >= 0 && Valid && !followAuth) pointHeld = true;
        if (pointHeld && (chosen < 0 || hold || cands[chosen].Score < 0.3f)) hold = true;
        var usedFollow = false; var usedChosen = false; var usedPoint = false;
        var authBranch = false;
        if (followAuth && Valid && !CutNow)
        {
            usedFollow = true;
            target = i.AuthFocus; why = Reason.AuthoredRack; SubjectName = -1; Score = 0f;
            Point = i.CamPos + fwd * target;
            if (!wasFollow) StartRack(i.T, target, 0.5f);
            RuleFollowFrames++;
        }
        else if (pointKind >= 0)
        {
            usedPoint = true;
            target = MathF.Max(pointKind == 0 ? heldZ : pointKind == 1 ? shownZ : objZ, 0.05f);
            Point = pointKind == 0 ? heldP : pointKind == 1 ? shownP : objP;
            why = pointKind == 0 ? Reason.Held : pointKind == 1 ? Reason.Shown : Reason.Object;
            SubjectName = pointKind == 0 ? heldName : pointKind == 1 ? shownName : -1; Score = 0f;
            haveCur = false;
            var holderNow = pointKind == 0 ? heldName : pointKind == 1 ? shownName : -2;
            if ((fx & 4) != 0 && !CutNow && pointKind == lastPointKind && Valid
                && (holderNow != lastHolder || MathF.Abs(MathF.Log(target / MathF.Max(lastPointTarget, 0.05f))) > 0.15f))
                StartRack(i.T, target, 0.75f);
            lastHolder = holderNow; lastPointTarget = target;
            if (!CutNow && pointKind != lastPointKind)
            {
                if (firstMap || !lastValid) snap = true;
                else StartRack(i.T, target, pointKind == 1 ? 0.75f : 1f);
            }
            if (Set.CloseUps) eyeNeed = MathF.Max(NeedF(target, target - 0.015f, tanH, aspect), NeedF(target, target + 0.015f, tanH, aspect));
            if (pointKind == 0) RuleHeldFrames++; else if (pointKind == 1) RuleShownFrames++; else RuleObjectFrames++;
        }
        else if (hold && Valid && !CutNow && Set.AuthoredWhenNoFace && authOk && (best < 0 || cands[best].Score < 0.3f))
        {
            target = i.AuthFocus; why = Reason.Authored; SubjectName = -1; Score = 0f;
            Point = i.CamPos + fwd * target;
            if (!wasNoFace) StartRack(i.T, target);
            authNoFace = true;
            RuleNoFaceFrames++;
            authBranch = true;
        }
        else if (hold && Valid && !CutNow)
        {
            target = TargetFocus; why = Why;
            needTwo = lastHoldTwo ? fTarget : 0f; holdTwo = lastHoldTwo;
            eyeNeed = lastEyeNeed;
        }
        else if (chosen >= 0)
        {
            usedChosen = true;
            ref var d = ref cands[chosen];
            ref readonly var c = ref chars[d.Index];
            var changed = !haveCur || !IsCur(c) || wasFollow || wasNoFace || offSubject;
            pointHeld = false;
            curName = c.Name; curRoot = c.Root; haveCur = true;
            target = d.F;
            Point = d.P;
            SubjectName = c.Name;
            why = chosen == rowNow ? Reason.RowRack : chosen == actorIdx ? Reason.Actor : chosen == ots ? Reason.Listener : d.IsSpeaker && speakerSettled ? Reason.Speaker
                : hintBoost && MathF.Abs(d.Z - hintDist) / MathF.Max(hintDist, 0.3f) < hintWin ? Reason.Hint : Reason.Face;
            Score = d.Score;
            if (changed) lastChangeT = i.T;
            if (changed && !CutNow)
            {
                if (Set.SnapAfterNoFace && (!lastValid || i.T - lastFaceT >= NoFaceSnapSeconds)) { snap = true; RuleSnaps++; }
                else StartRack(i.T, target, rowStart ? RowRackScale : actorIdx >= 0 ? 0.75f : swinging ? 0.5f : 1f);
            }

            var other = second >= 0 && second != chosen ? second : best != chosen ? best : -1;
            if (other >= 0 && chars[cands[other].Index].Name == c.Name) other = -1;
            if (Set.FHoldTwo > 0f && other >= 0 && actorIdx < 0 && rowNow < 0
                && cands[other].Score >= 0.7f * d.Score && cands[other].Facing > 0f && d.Facing > 0f)
            {
                var zn = MathF.Min(d.F, cands[other].F); var zf = MathF.Max(d.F, cands[other].F);
                var s = 2f * zn * zf / (zn + zf);
                var need = NeedF(s, zf, tanH, aspect);
                if (need <= Set.FHoldTwo)
                {
                    target = s; holdTwo = true; why = Reason.TwoFaces; needTwo = need;
                    if (Set.CloseUps)
                    {
                        var zone = MathF.Max(d.Zone, cands[other].Zone);
                        eyeNeed = MathF.Max(NeedF(s, zn - zone, tanH, aspect), NeedF(s, zf + zone, tanH, aspect));
                    }
                }
            }
            if (!holdTwo && Set.CloseUps) eyeNeed = MathF.Max(NeedF(target, target - d.Zone, tanH, aspect), NeedF(target, target + d.Zone, tanH, aspect));
            if (holdTwo != lastHoldTwo && !changed && !CutNow) StartRack(i.T, target);
        }
        else if (authHint || (i.Authored && i.DofOn && i.AuthFocus > 0.1f && !at5))
        {
            target = authHint ? hintDist : i.AuthFocus; why = Reason.Authored; haveCur = false; SubjectName = -1;
            Point = i.CamPos + fwd * target; Score = 0f;
            if (!CutNow && lastPointKind >= 0) StartRack(i.T, target);
            authBranch = true;
        }
        else
        {
            Valid = false; Why = Reason.None; haveCur = false; SubjectName = -1; Shot = 0; started = true; nCand = 0; shotNow = 0;
            TargetFocus = 0f; lastT = i.T; lastHoldTwo = false;
            CalmBits = fx;
            lastValid = false; offSubject = false;
            lastEyeNeed = 0f; EyeF = 0f; EyeBinds = false; Stops = 0f; lastPointKind = -1;
            return;
        }
        if ((fx & 128) != 0 && authBranch && mapOk)
        {
            var orig = target; var fn = fNow > 0f ? fNow : Set.FWide;
            var empty = NothingSharp(map!, orig, fn, tanH, aspect);
            if (empty && aimObjOn && aimObjShot == cutAt)
            {
                var z = Vector3.Dot(aimObjP - i.CamPos, fwd);
                if (z > 0.05f) { target = z; Point = aimObjP; calmAimActed = true; }
                else aimObjOn = false;
            }
            else if (empty && AimSurface(map!, out var ap))
            {
                var z = Vector3.Dot(ap - i.CamPos, fwd);
                if (z > 0.05f)
                {
                    aimObjOn = true; aimObjShot = cutAt; aimObjP = ap; target = z; Point = ap; calmAimActed = true;
                    if (!CutNow) { if (firstMap || !lastValid) snap = true; else StartRack(i.T, target); }
                }
            }
            else if (!empty && aimObjOn) { aimObjOn = false; if (!CutNow) StartRack(i.T, orig); }
        }
        else if (aimObjOn && (CutNow || !authBranch)) aimObjOn = false;
        if ((fx & 8) != 0 && snap && !CutNow && lastValid && inv > 0f && i.T - cutAt > 0.5) { snap = false; StartRack(i.T, target, 0.4f); }
        TargetFocus = target;
        eyeNeed = MathF.Min(eyeNeed, FMaxEye);
        lastEyeNeed = eyeNeed;
        if (usedFollow || authNoFace || usedPoint) offSubject = true; else if (usedChosen) offSubject = false;
        if (usedChosen || usedFollow || usedPoint || (best >= 0 && cands[best].Score >= 0.3f)) lastFaceT = i.T;
        lastPointKind = usedPoint ? pointKind : -1;

        var shot = usedPoint ? ShotOf(0.22f / (2f * target * tanH))
            : hold || usedFollow ? (shotNow > 0 ? shotNow : 4) : chosen >= 0 ? ShotOf(cands[chosen].FaceFrac) : 4;
        if (CutNow || snap || shotNow == 0 || i.T - cutAt < 0.3) { shotNow = shot; shotPend = shot; }
        else if (shot != shotNow)
        {
            if (shot != shotPend) { shotPend = shot; shotPendSince = i.T; }
            else if (i.T - shotPendSince >= 1.0) shotNow = shot;
        }
        else shotPend = shot;
        Shot = shotNow;
        var fShot = shotNow switch { 1 => Set.FClose, 2 => Set.FMedium, 3 => Set.FFull, _ => Set.FWide };
        FShot = fShot;

        var stops = 0f;
        if (Set.Freedom > 0f)
        {
            var ctx = 0f;
            var busy = 0; var bestScore = best >= 0 ? cands[best].Score : 0f; var run = 0f;
            for (var a = 0; a < nCand; a++)
            {
                ref var d = ref cands[a];
                if (!d.InFrame) continue;
                if (d.Score >= 0.25f * bestScore && d.FaceFrac >= 0.02f) busy++;
                if (d.Score >= 0.1f && d.Index < charSlot.Length && charSlot[d.Index] >= 0) run = MathF.Max(run, tracks[charSlot[d.Index]].Loco);
            }
            if (busy >= 3) ctx += MathF.Min(busy - 2, 3) / 3f;
            ctx += 0.5f * SmoothStep(1.2f, 3f, run);
            ctx += 0.5f * MathF.Max(SmoothStep(1.5f, 5f, camSpeed), SmoothStep(25f, 80f, camTurn));
            if (CutNow || snap || i.T - cutAt < 0.3) { ctxNow = ctx; ctxPendSince = -1; }
            else if (MathF.Abs(ctx - ctxNow) >= 1f / 6f)
            {
                if (ctxPendSince < 0) ctxPendSince = i.T;
                else if (i.T - ctxPendSince >= 1.0) { ctxNow = ctx; ctxPendSince = -1; }
            }
            else ctxPendSince = -1;
            stops = Math.Clamp(SceneStopsNow - 0.5f * Math.Clamp(i.Night, 0f, 1f) + ctxNow, -Set.Freedom, Set.Freedom);
        }
        Stops = stops;
        var fBase = stops != 0f ? fShot * MathF.Pow(2f, 0.5f * stops) : fShot;
        fTarget = holdTwo ? MathF.Max(fBase, needTwo) : fBase;
        var eyeBinds = eyeNeed > fTarget;
        if (eyeBinds) { fTarget = eyeNeed; RuleEyeFrames++; }
        EyeF = eyeNeed; EyeBinds = eyeBinds;
        var dt = (float)Math.Clamp(i.T - lastT, 0.0, 0.25);
        if (CutNow || snap || fNow <= 0f) fNow = fTarget;
        else if ((fx & 16) != 0 && !(why == Reason.Speaker && eyeBinds && fTarget > fNow))
        {
            var step = (MathF.Log(fTarget) - MathF.Log(fNow)) * (1f - MathF.Exp(-dt / 0.6f));
            var lim = 0.5f * MathF.Log(2f) * 1.5f * dt;
            fNow = MathF.Exp(MathF.Log(fNow) + Math.Clamp(step, -lim, lim));
        }
        else fNow = MathF.Exp(MathF.Log(fNow) + (MathF.Log(fTarget) - MathF.Log(fNow)) * (1f - MathF.Exp(-dt / (eyeBinds && fTarget > fNow ? 0.2f : 0.6f))));
        FNumber = fNow;

        var invT = 1f / MathF.Max(target, 0.05f);
        if (CutNow || snap || inv <= 0f) { inv = invT; rackStart = -1e9; }
        else
        {
            var p = (float)Math.Clamp((i.T - rackStart) / rackDur, 0.0, 1.0);
            var e = p * p * p * (p * (p * 6f - 15f) + 10f);
            inv = rackFrom + (invT - rackFrom) * e;
        }
        Focus = 1f / inv;
        Why = why;
        CalmBits = fx | (calmAimActed ? 256 : 0);
        lastHoldTwo = holdTwo;
        lastT = i.T;
        Valid = true;
        lastValid = true;
        started = true;
    }

    private void NewPlace(Vector3 at)
    {
        rng ??= Set.Seed != 0 ? new Random(Set.Seed) : new Random();
        sceneDraw = rng.NextSingle() * 2f - 1f;
        Scenes++;
        var slot = nPlaces < placeAt.Length ? nPlaces++ : placeNext++ % placeAt.Length;
        placeAt[slot] = at; placeDraw[slot] = sceneDraw;
    }

    private void UpdateTracks(in Input i, ReadOnlySpan<FocusChar> chars)
    {
        frameNo++;
        for (var t = 0; t < nTracks; t++)
            if (!(i.T - tracks[t].T <= 2.0) || i.T < tracks[t].T) { tracks[t] = tracks[--nTracks]; t--; }
        Array.Clear(CharAct);
        var n = Math.Min(chars.Length, charKey.Length);
        for (var k = n; k < charKey.Length; k++) { charKey[k] = 0; charSlot[k] = -1; }
        for (var k = 0; k < n; k++)
        {
            ref readonly var c = ref chars[k];
            var slot = -1; var bestD = float.MaxValue;
            for (var t = 0; t < nTracks; t++)
            {
                ref var tr = ref tracks[t];
                if (tr.Seen == frameNo) continue;
                var dd = Vector3.DistanceSquared(tr.Root, c.Root);
                if (c.Id > 0) { if (tr.Id != c.Id) continue; dd = 0f; }
                else if (tr.Id > 0 || tr.Name != c.Name || dd > 1f) continue;
                if (dd < bestD) { bestD = dd; slot = t; }
            }
            if (slot < 0)
            {
                if (nTracks < tracks.Length) slot = nTracks++;
                else { slot = 0; for (var t = 1; t < nTracks; t++) if (tracks[t].T < tracks[slot].T) slot = t; }
                tracks[slot] = new Track { Key = nextKey++, T = double.NaN };
                if (nextKey > 1 << 30) nextKey = 1;
            }
            ref var r = ref tracks[slot];
            r.Seen = frameNo;
            charKey[k] = r.Key; charSlot[k] = slot;
            var body = (c.Flags & 2) != 0;
            var dt = i.T - r.T;
            if (dt > 0 && dt <= 0.25)
            {
                var both = body && r.Body;
                var moved = Vector3.Distance(both ? r.Pelvis : r.Root, both ? c.Pelvis : c.Root);
                if (moved >= 1f) r.Loco = 0f;
                if (!i.Cut)
                {
                    if (moved < 1f) r.Loco += (moved / (float)dt - r.Loco) * (1f - MathF.Exp(-(float)dt / 0.4f));
                    if (both)
                    {
                        var dl = Vector3.Distance(c.HandL, r.HandL); var dr = Vector3.Distance(c.HandR, r.HandR); var dh = Vector3.Distance(c.HeadB, r.HeadB);
                        var dw = MathF.Max(Vector3.Distance(c.HandWL, r.HandWL), Vector3.Distance(c.HandWR, r.HandWR));
                        if (dw < 0.5f) r.HandSpeed += (dw / (float)dt - r.HandSpeed) * (1f - MathF.Exp(-(float)dt / 0.2f));
                        if (dl < 0.25f && dr < 0.25f && dh < 0.25f)
                        {
                            var raw = MathF.Min(MathF.Max(MathF.Max(dl, dr), HeadWeight * dh) / (float)dt, 4f);
                            r.Act += (raw - r.Act) * (1f - MathF.Exp(-(float)dt / 0.25f));
                            r.HaveAct = true;
                        }
                    }
                }
            }
            else { r.Act = 0f; r.Loco = 0f; r.HaveAct = false; r.HandSpeed = 0f; }
            r.T = i.T; r.Root = c.Root; r.Body = body; r.Name = c.Name; r.Id = c.Id;
            if (body) { r.Pelvis = c.Pelvis; r.HandL = c.HandL; r.HandR = c.HandR; r.HeadB = c.HeadB; r.HandWL = c.HandWL; r.HandWR = c.HandWR; }
            if (r.HaveAct && body) CharAct[k] = MathF.Max(0f, r.Act - WalkAllowance * r.Loco);
        }
    }

    private int RowNext(int cur, int other, float tanH, float aspect)
    {
        var n = 0;
        for (var a = 0; a < nCand; a++)
        {
            ref var d = ref cands[a];
            if (!d.InFrame || d.Score < 0.12f || d.Facing < -0.3f) continue;
            if ((uint)d.Index < (uint)charKey.Length && charKey[d.Index] <= 0) continue;
            rowIdx[n++] = a;
        }
        if (n < 3 || fNow <= 0f) return -1;
        for (var j = 1; j < n; j++)
        {
            var x = rowIdx[j]; var m = j - 1;
            while (m >= 0 && cands[rowIdx[m]].F > cands[x].F) { rowIdx[m + 1] = rowIdx[m]; m--; }
            rowIdx[m + 1] = x;
        }
        var groups = 1; rowGrp[0] = 0;
        for (var j = 1; j < n; j++)
        {
            var za = cands[rowIdx[j - 1]].F; var zb = cands[rowIdx[j]].F;
            var apart = MathF.Min(NeedF(za, zb, tanH, aspect), NeedF(zb, za, tanH, aspect)) >= RowApart * fNow;
            if (apart) groups++;
            rowGrp[j] = groups - 1;
        }
        if (groups < 3) return -1;
        int gc = -1, go = -1;
        for (var j = 0; j < n; j++) { if (rowIdx[j] == cur) gc = rowGrp[j]; if (rowIdx[j] == other) go = rowGrp[j]; }
        if (gc < 0) return -1;
        var lo = go >= 0 ? Math.Min(gc, go) : gc; var hi = go >= 0 ? Math.Max(gc, go) : gc;
        var gn = hi + 1 < groups ? hi + 1 : lo - 1;
        if (gn < 0) return -1;
        var pick = -1;
        for (var j = 0; j < n; j++) if (rowGrp[j] == gn && (pick < 0 || cands[rowIdx[j]].Score > cands[pick].Score)) pick = rowIdx[j];
        return pick;
    }

    private readonly bool[] objBand = new bool[64 * 64];
    private readonly int[] objStack = new int[64 * 64], objLabel = new int[64 * 64];
    private bool FindObject(DepthMap map, float dist, out int n, out float cx, out float cy, out float oz, out int bw, out int bh)
    {
        n = 0; cx = cy = oz = 0f; bw = bh = 0;
        var w = map.W; var h = map.H; var count = w * h;
        if (count > objBand.Length) return false;
        for (var t = 0; t < count; t++)
        {
            var mn = map.Min[t];
            objBand[t] = mn > 0f && MathF.Abs(mn - dist) <= ObjectBand * dist;
        }
        var cont = StandingSlope * 2f * MathF.Atan(map.TanY) / h;
        for (var t = 0; t < count; t++)
        {
            objLabel[t] = 0;
            if (!objBand[t]) continue;
            var y = t / w; var z0 = map.Min[t]; var tol = cont * z0;
            var standing = (y > 0 && map.Min[t - w] > 0f && MathF.Abs(map.Min[t - w] - z0) <= tol)
                           || (y < h - 1 && map.Min[t + w] > 0f && MathF.Abs(map.Min[t + w] - z0) <= tol);
            if (!standing) objLabel[t] = -1;
        }
        var label = 0; var bestScore = 0f;
        for (var t0 = 0; t0 < count; t0++)
        {
            if (!objBand[t0] || objLabel[t0] != 0) continue;
            label++;
            int sp = 0, m = 0, xMin = w, xMax = -1, yMin = h, yMax = -1;
            float sx = 0f, sy = 0f, sz = 0f;
            objStack[sp++] = t0; objLabel[t0] = label;
            while (sp > 0)
            {
                var t = objStack[--sp];
                m++;
                var q = map.Ndc(t);
                sx += q.X; sy += q.Y; sz += map.Min[t];
                int x = t % w, y = t / w;
                if (x < xMin) xMin = x; if (x > xMax) xMax = x; if (y < yMin) yMin = y; if (y > yMax) yMax = y;
                for (var e = 0; e < 4; e++)
                {
                    var nx = x + (e == 0 ? -1 : e == 1 ? 1 : 0); var ny = y + (e == 2 ? -1 : e == 3 ? 1 : 0);
                    if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    var u = ny * w + nx;
                    if (!objBand[u] || objLabel[u] != 0) continue;
                    objLabel[u] = label; objStack[sp++] = u;
                }
            }
            if (m < 2) continue;
            var mx = sx / m; var my = sy / m;
            var score = m * MathF.Max(1f - 0.35f * mx * mx - 0.2f * my * my, 0.2f);
            if (score > bestScore) { bestScore = score; n = m; cx = mx; cy = my; oz = sz / m; bw = xMax - xMin + 1; bh = yMax - yMin + 1; }
        }
        return n >= 2;
    }

    private static void Step(ref bool on, ref double since, ref double lost, bool cond, double t, double start, double end, bool now)
    {
        if (!on)
        {
            if (cond) { if (since < 0) since = t; if (now || t - since >= start) { on = true; lost = -1; } }
            else since = -1;
        }
        else if (cond) lost = -1;
        else
        {
            if (lost < 0) lost = t;
            if (t - lost >= end) { on = false; since = -1; }
        }
    }

    private struct Surface { public int N, W, H; public float Z, Cx, Cy, Stand; public bool Compact; }
    private readonly Surface[] surfaces = new Surface[64 * 64];
    private int nSurfaces; private uint surfMap; private bool surfDone; private Vector3 surfCam;
    private readonly int[] surfLabel = new int[64 * 64], surfStack = new int[64 * 64], surfTiles = new int[64 * 64];
    private readonly float[] surfBorder = new float[4 * 64 * 64];
    private void Surfaces(DepthMap map)
    {
        if (surfDone && surfMap == map.Number && surfCam == map.CamPos) return;
        surfDone = true; surfMap = map.Number; surfCam = map.CamPos; nSurfaces = 0;
        var nextLab = 0;
        int w = map.W, h = map.H, count = w * h;
        if (count > surfLabel.Length) return;
        Array.Fill(surfLabel, -1, 0, count);
        const float tol = 0.06f;
        for (var t0 = 0; t0 < count; t0++)
        {
            if (surfLabel[t0] >= 0 || !(map.Min[t0] > 0f)) continue;
            var lab = nextLab++; int sp = 0, m = 0, nb = 0, xMin = w, xMax = -1, yMin = h, yMax = -1; float sx = 0f, sy = 0f, slz = 0f;
            surfStack[sp++] = t0; surfLabel[t0] = lab;
            while (sp > 0)
            {
                var t = surfStack[--sp]; surfTiles[m++] = t;
                int x = t % w, y = t / w;
                var lz = MathF.Log(map.Min[t]);
                var q = map.Ndc(t); sx += q.X; sy += q.Y; slz += lz;
                if (x < xMin) xMin = x; if (x > xMax) xMax = x; if (y < yMin) yMin = y; if (y > yMax) yMax = y;
                for (var e = 0; e < 4; e++)
                {
                    int nx = x + (e == 0 ? -1 : e == 1 ? 1 : 0), ny = y + (e == 2 ? -1 : e == 3 ? 1 : 0);
                    if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    var u = ny * w + nx;
                    if (surfLabel[u] >= 0) continue;
                    var zu = map.Min[u];
                    if (zu > 0f && MathF.Abs(MathF.Log(zu) - lz) < tol) { surfLabel[u] = lab; surfStack[sp++] = u; }
                }
            }
            if (m < 3) continue;
            for (var j = 0; j < m; j++)
            {
                var t = surfTiles[j]; int x = t % w, y = t / w;
                for (var e = 0; e < 4; e++)
                {
                    int nx = x + (e == 0 ? -1 : e == 1 ? 1 : 0), ny = y + (e == 2 ? -1 : e == 3 ? 1 : 0);
                    if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue;
                    var u = ny * w + nx;
                    if (surfLabel[u] == lab || nb >= surfBorder.Length) continue;
                    var zu = map.Min[u];
                    surfBorder[nb++] = zu > 0f ? MathF.Log(zu) : MathF.Log(1000f);
                }
            }
            var stand = 1f;
            if (nb > 0) { Array.Sort(surfBorder, 0, nb); stand = MathF.Exp((nb % 2 == 1 ? surfBorder[nb / 2] : 0.5f * (surfBorder[nb / 2 - 1] + surfBorder[nb / 2])) - slz / m); }
            int bw = xMax - xMin + 1, bh = yMax - yMin + 1;
            float cx = sx / m, cy = sy / m;
            ref var r = ref surfaces[nSurfaces++];
            r = new Surface { N = m, W = bw, H = bh, Z = MathF.Exp(slz / m), Cx = cx, Cy = cy, Stand = stand };
            r.Compact = m <= 0.35f * count && stand >= 1.25f && bw <= 0.6f * w && bh <= 0.85f * h && MathF.Abs(cx) < 0.85f && MathF.Abs(cy) < 0.9f
                && !(xMin == 0 && xMax == w - 1);
            if (nSurfaces >= surfaces.Length) break;
        }
    }

    private bool NothingSharp(DepthMap map, float s, float n, float tanH, float aspect)
    {
        var fl = 0.5f * Set.SensorMm / (tanH * aspect) / 1000f;
        var sm = MathF.Max(s, fl * 1.02f);
        var k = 3f * (Set.SensorMm / 1000f) / 3440f * MathF.Max(n, 0.7f) * (sm - fl) / (fl * fl);
        var lo = sm / (1f + k); var hi = k < 1f ? sm / (1f - k) : float.MaxValue;
        var count = map.W * map.H;
        for (var t = 0; t < count; t++)
        {
            var z = map.Min[t];
            if (!(z >= lo && z <= hi)) continue;
            var q = map.Ndc(t);
            if (MathF.Abs(q.X) < 0.85f && MathF.Abs(q.Y) < 0.85f) return false;
        }
        return true;
    }

    private bool AimSurface(DepthMap map, out Vector3 p)
    {
        p = default;
        Surfaces(map);
        var best = -1; var bd = 0.5f;
        for (var r = 0; r < nSurfaces; r++)
        {
            if (!surfaces[r].Compact) continue;
            var dd = MathF.Sqrt(surfaces[r].Cx * surfaces[r].Cx + surfaces[r].Cy * surfaces[r].Cy);
            if (dd < bd) { bd = dd; best = r; }
        }
        if (best < 0) return false;
        ref readonly var b = ref surfaces[best];
        p = map.CamPos + b.Z * (map.Fwd + b.Cx * map.TanX * map.Right + b.Cy * map.TanY * map.Up);
        return true;
    }

    private bool SpeakerNow(int a, bool speakerSettled, double t) => (fx & 2) != 0 && a >= 0 && cands[a].IsSpeaker && speakerSettled && t - lineSince <= 1.5
        && cands[a].InFrame && cands[a].Facing >= 0.35f;

    private bool FollowHand(ReadOnlySpan<FocusChar> chars, int key, int hand, Vector3 cam, Vector3 fwd, out Vector3 p, out float z)
    {
        p = default; z = 0f;
        if (key <= 0 || hand < 0) return false;
        for (var k = 0; k < chars.Length && k < charKey.Length; k++)
        {
            if (charKey[k] != key || (chars[k].Flags & 2) == 0) continue;
            p = hand == 0 ? chars[k].HandWL : chars[k].HandWR;
            z = Vector3.Dot(p - cam, fwd);
            return z > 0.05f;
        }
        return false;
    }

    private float HandSpeed(int k) => k < charSlot.Length && charSlot[k] >= 0 ? tracks[charSlot[k]].HandSpeed : 99f;

    private void StartRack(double t, float target, float scale = 1f)
    {
        rackFrom = inv > 0f ? inv : 1f / target;
        var from = 1f / MathF.Max(rackFrom, 1e-4f);
        var moved = MathF.Abs(MathF.Log(MathF.Max(target, 0.05f) / MathF.Max(from, 0.05f)));
        rackDur = Set.RackSeconds * scale * Math.Clamp(0.5f + 0.6f * moved, 0.5f, 1.8f);
        if ((fx & 64) != 0 && fNow > 0f)
        {
            var fl = 0.5f * Set.SensorMm / (tanHNow * aspectNow) / 1000f;
            var s = MathF.Max(target, fl * 1.05f); var zf = MathF.Max(from, 0.05f);
            var px = fl * fl * MathF.Abs(zf - s) / (zf * (s - fl)) / fNow / (Set.SensorMm / 1000f) * 3440f;
            rackDur = MathF.Max(rackDur, MathF.Min(1.875f * px / 150f, 1.6f));
        }
        rackStart = t;
    }

    private bool IsCur(in FocusChar c) => c.Name == curName && Vector3.Distance(c.Root, curRoot) < 1.5f;

    public int EmptyName = 0;
    private bool NameEmpty(in FocusChar c, in Input i) => EmptyName >= 0 && c.Name == EmptyName;

    private static float Facing(float f)
    {
        if (f >= 0.5f) return 1f;
        if (f >= 0.2f) return 0.8f + (f - 0.2f) / 0.3f * 0.2f;
        if (f >= -0.3f) return 0.4f + (f + 0.3f) / 0.5f * 0.4f;
        return 0.15f + (f + 1f) / 0.7f * 0.25f;
    }

    private static float SmoothStep(float a, float b, float x)
    {
        var t = Math.Clamp((x - a) / (b - a), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    private static int ShotOf(float faceFrac) => faceFrac >= 0.14f ? 1 : faceFrac >= 0.06f ? 2 : faceFrac >= 0.03f ? 3 : 4;

    private float NeedF(float s, float zf, float tanH, float aspect)
    {
        var flMm = 0.5f * Set.SensorMm / (tanH * aspect);
        var fl = flMm / 1000f;
        var c = Set.SensorMm / 1500f / 1000f;
        if (s <= fl * 1.01f) return 99f;
        var blur = fl * fl * MathF.Abs(zf - s) / (zf * (s - fl));
        return blur / c;
    }

    public static string Describe(Reason r) => r switch
    {
        Reason.Speaker => "the speaker",
        Reason.Listener => "the listener (over the shoulder)",
        Reason.Face => "the strongest face in frame",
        Reason.TwoFaces => "two faces held in one aperture",
        Reason.Authored => "the cutscene's own focus (no face to put it on)",
        Reason.AuthoredRack => "the cutscene's own rack onto something that isn't a face",
        Reason.Hint => "the face the cutscene's own focus is on",
        Reason.Actor => "whoever acts (moving clearly more than the others)",
        Reason.RowRack => "the next face along a row (an occasional rack)",
        Reason.Object => "an object at the cutscene's own distance",
        Reason.Held => "what a character is holding",
        Reason.Shown => "an object held up to the camera",
        _ => "nothing (the shader's own autofocus)",
    };
}
