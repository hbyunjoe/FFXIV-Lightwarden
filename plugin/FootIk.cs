using System.Numerics;
using Dalamud.Hooking;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.FFXIV.Common.Component.BGCollision;
using FFXIVClientStructs.Havok.Animation.Rig;
using FFXIVClientStructs.Havok.Common.Base.Math.QsTransform;
using CharacterBase = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.CharacterBase;
using SceneObjectType = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.ObjectType;
using RenderSkeleton = FFXIVClientStructs.FFXIV.Client.Graphics.Render.Skeleton;
using GameObjectKind = FFXIVClientStructs.FFXIV.Client.Game.Object.ObjectKind;

namespace Lightwarden;

internal sealed unsafe partial class FootIk : IDisposable
{
    private delegate void AnimUpdateDelegate(nint a1, nint a2);
    private Hook<AnimUpdateDelegate>? hook;
    private bool tried;
    public string Status { get; private set; } = "Not started";
    public bool Failed { get; private set; }

    /// <summary>(plugin 1.23) The game-memory self-test, set by the plugin before the first frame.</summary>
    public GameSelfTest? SelfTest;
    private const string AnimSig = "48 89 5C 24 ?? 48 89 74 24 ?? 57 48 83 EC 30 F3 0F 10 81 ?? ?? ?? ?? 48 8B FA";

    public const float StandSpeed = 0.3f, WalkSpeed = 1.0f;
    public const float RayAbove = 0.9f, RayLength = 1.6f;
    public const int MaxOthers = 10;
    public const float OthersRange = 20f;

    private volatile bool active;
    private bool others;
    private bool walking, screenOn;
    private float skirtFollow = 0.7f;
    private long frame;
    private float frameDt = 1f / 60f;
    private int frameThread = -1;
    private long solvedFrame = -1;
    private int callsThisFrame;
    private GameObject* player;
    private bool playerAloft;

    public int Characters { get; private set; }
    public int Adjusting { get; private set; }
    public float LargestLift { get; private set; }
    public float LargestDrop { get; private set; }
    public int RaysLastFrame { get; private set; }
    public int CallsPerFrame { get; private set; }
    public bool OffThread { get; private set; }
    public int KeptOf { get; private set; }
    public int KeptOk { get; private set; }
    public float SkeletonGap { get; private set; }
    public long Solved { get; private set; }
    public int WalkingNow { get; private set; }
    public int FeetOnScreen { get; private set; }
    public int ScreenKnown => cache.FoundCount;
    public int QueriesLastFrame { get; private set; }
    public uint ScreenStatus => bridge.Status;
    public bool ScreenMask { get; private set; }
    public long ScreenAnswers => bridge.AnswersRead;
    public long ScreenUnmasked { get; private set; }

    private readonly GroundCache cache = new();
    private readonly FeetBridge bridge = new();
    private readonly List<GroundCache.Query> queries = new();
    private readonly float[] qbuf = new float[FeetBridge.MaxQueries * 4];
    private readonly float[] abuf = new float[FeetBridge.MaxQueries * 2];
    private sealed class Batch { public uint Id; public int Count; public readonly long[] Keys = new long[FeetBridge.MaxQueries]; }
    private readonly Batch[] batches = { new(), new(), new(), new(), new(), new(), new(), new() };
    private uint batchId;
    private int walkingNow, feetOnScreen;
    internal WorldGround? World;
    internal bool WorldOn;
    internal float RollStrength;
    internal bool SoftKnee;
    internal bool Emotes;
    private int feetOnWorld;
    public int FeetOnWorld { get; private set; }
    /// <summary>Where the followed characters stand (gameplay's and a cutscene's), this frame.</summary>
    internal readonly List<Vector3> GroundPoints = new();

    private static float SideOf(Vector3 normal, Vector3 heelToToe)
    {
        heelToToe.Y = 0f;
        var l = heelToToe.Length();
        return l > 1e-4f ? LegIk.SideRise(normal, LegIk.Right(heelToToe / l)) : 0f;
    }

    private float SeenGround(float x, float z, float collision, float agree, bool screenOn, out bool seen, out bool fromWorld)
        => SeenGround(x, z, collision, Vector3.UnitY, agree, screenOn, out seen, out fromWorld, out _);
    private float SeenGround(float x, float z, float collision, Vector3 collisionNormal, float agree, bool screenOn, out bool seen, out bool fromWorld,
                             out Vector3 normal)
    {
        seen = false; fromWorld = false; normal = collisionNormal;
        if (WorldOn && World != null && World.Ground(x, z, collision, out var h, out var wn))
        {
            seen = true; fromWorld = true;
            if (MathF.Abs(h - collision) <= agree) return collision;
            normal = wn;
            return h;
        }
        if (!screenOn) return collision;
        var g = cache.GroundOr(x, z, collision, (int)frame, agree, out seen);
        if (g != collision) normal = Vector3.UnitY;
        return g;
    }

    private readonly object gate = new();
    private readonly Dictionary<nint, Chara> chars = new();
    private readonly Dictionary<nint, (int Count, BoneMap? Map)> maps = new();
    private readonly List<(nint Key, float D2)> pick = new();
    private long pickedAt = long.MinValue;
    private readonly HashSet<nint> want = new();
    private readonly List<nint> gone = new();
    private float largestLift, largestDrop, gap;
    private int adjusting;

    private sealed class BoneMap
    {
        public int Count;
        public readonly int[] Thigh = new int[2], Knee = new int[2], Foot = new int[2], Toe = new int[2];
        public readonly int[] SkirtF = { -1, -1 }, SkirtS = { -1, -1 };
        public float StandAnkle;
        public float RestAlong;
        public float LegLength;
        public float StandToe = float.NaN;
        public Vector3 Forward = Vector3.UnitZ;
    }

    private sealed class Chara
    {
        public uint EntityId;
        public ushort Index;
        public StepState? Steps;
        public readonly FootPlan Plan = new();
        public bool Eligible;
        public float SpeedWeight, Speed;
        public Vector3 LastPos;
        public bool HavePos;
        public readonly Vector3[] RayAt = new Vector3[5];
        public readonly float[] Ground = new float[5];
        public readonly Vector3[] Normal = { Vector3.UnitY, Vector3.UnitY, Vector3.UnitY, Vector3.UnitY, Vector3.UnitY };
        public readonly int[] RayAge = new int[5];
        public readonly bool[] RayDone = new bool[5];
        public float SpanL, SpanR;
        public bool HaveRays;
        public Vector2 Vel;
        public Vector2 Grad;
        public float Moving;
        public readonly Vector3[] PrevAt = new Vector3[5];
        public bool HavePrevAt;
        public readonly Vector3[] FootW = new Vector3[2];
        public readonly float[] FootSpeed = { float.NaN, float.NaN };
        public long FootWFrame = -10;
        public GroundCache.Region Region, PlannedWay;
        public long PlannedAt;
        public bool WantsQueries;
        public bool Wrote;
        public nint WrotePose;
        public int WroteBone;
        public Quaternion WroteRot;
        public long WroteFrame;
    }

    internal const int FeetHookLength = 10;
    /// <summary>(V) When the hook was made through earlier copies' leftovers.</summary>
    public string LeftoverNote { get; private set; } = "";

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    private static extern bool ReadProcessMemory(nint process, nint address, void* buffer, nuint size, out nuint read);

    /// <summary>(V) Our own process's memory, read so that a bad address fails instead of faulting (HookLeftover's reader).</summary>
    internal static unsafe bool ReadSelf(long address, Span<byte> dst)
    {
        if (address < 0x10000 || dst.Length == 0) return false;
        fixed (byte* p = dst)
            return ReadProcessMemory(-1, (nint)address, p, (nuint)dst.Length, out var got) && got == (nuint)dst.Length;
    }

    private bool EnsureHook(IGameInteropProvider interop, ISigScanner scanner)
    {
        if (hook != null) return true;
        if (tried) return false;
        tried = true;
        try
        {
            if (hkaPose.Addresses.AccessBoneModelSpace.Value == 0 || hkaPose.Addresses.GetSyncedPoseModelSpace.Value == 0
                || hkaPose.Addresses.GetSyncedPoseLocalSpace.Value == 0 || BGCollisionModule.Addresses.RaycastMaterialFilter.Value == 0)
            { Status = "The game's pose or collision functions weren't found (a patch?): off."; return false; }
            var at = SelfTest?.Live("anim.update") ?? 0;
            if (at == 0) { Status = SelfTest?.Off(GameFeature.FootIk) ?? "The game's animation update wasn't found (a patch?): off."; return false; }
            var b = (byte*)at;
            var hookedBefore = b[0] == 0xE9 || (b[0] == 0xFF && b[1] == 0x25) || b[0] == 0xEB || b[0] == 0x68 || b[0] == 0x50
                || (b[0] == 0x48 && b[1] == 0xB8) || (b[0] == 0x49 && (b[1] == 0xBA || b[1] == 0xBB));
            ReadOnlySpan<byte> head = new byte[] { 0x48, 0x89, 0x5C, 0x24, 0x08, 0x48, 0x89, 0x74, 0x24, 0x10, 0x57, 0x48, 0x83, 0xEC, 0x30 };
            var leftover = "";
            if (!hookedBefore)
            {
                var v = HookLeftover.Check(ReadSelf, (long)at, head, FeetHookLength, out var depth, out var lwhy);
                if (v == HookLeftoverVerdict.Ours) { hookedBefore = true; leftover = $" (through {depth} hook(s) left by earlier copies of the plugin after rebuilds)"; }
                else if (v == HookLeftoverVerdict.NotVerified)
                {
                    Status = $"The game's animation update starts with a jump that couldn't be verified as this plugin's own leftover from a rebuild ({lwhy}): "
                        + "off. A restart of the game mends it.";
                    Plugin.Log.Warning("Lightwarden: feet: " + Status);
                    return false;
                }
            }
            if (!hookedBefore)
                for (var i = 0; i < head.Length; i++)
                    if (b[i] != head[i])
                    {
                        var found = new System.Text.StringBuilder();
                        for (var k = 0; k < 16; k++) found.Append(b[k].ToString("X2")).Append(k < 15 ? " " : "");
                        Status = $"The game's animation update isn't as expected (byte {i}; found {found}; a patch or another hook?): off until the game restarts.";
                        Plugin.Log.Warning("Lightwarden: feet: " + Status);
                        return false;
                    }
            var jumps = false;
            for (var i = 0x20; i < 0x80 && !jumps; i++)
                if (b[i] == 0xE9 && b[i - 1] == 0x5F) jumps = true;
            if (!jumps) { Status = "The game's animation update couldn't be confirmed (no tail call; a patch?): off."; return false; }
            hook = interop.HookFromAddress<AnimUpdateDelegate>(at, Detour);
            hook.Enable();
            Status = "Ready.";
            LeftoverNote = leftover;
            Plugin.Log.Information($"Lightwarden: feet: the game's animation update at +0x{(long)(at - (nint)System.Diagnostics.Process.GetCurrentProcess().MainModule!.BaseAddress):X} hooked"
                + (leftover.Length > 0 ? leftover + "." : hookedBefore ? " (after another hook already on it)." : "."));
            return true;
        }
        catch (Exception ex)
        {
            hook?.Dispose();
            hook = null;
            Status = "Not available: " + ex.Message;
            Plugin.Log.Error(ex, "Lightwarden: feet: the hook couldn't be made; off.");
            return false;
        }
    }

    private void Fail(Exception ex)
    {
        if (Failed) return;
        Failed = true;
        active = false;
        cutActive = false;
        Status = "Stopped after an error (see dalamud.log); off for this session.";
        Plugin.Log.Error(ex, "Lightwarden: feet: failed; off for this session.");
    }

    private static bool IsCharacterKind(GameObject* o)
    {
        var k = o->ObjectKind;
        return k == GameObjectKind.Pc || k == GameObjectKind.BattleNpc || k == GameObjectKind.EventNpc
            || k == GameObjectKind.Companion || k == GameObjectKind.Retainer;
    }

    private static bool NameIs(hkaBone* bones, int i, ReadOnlySpan<byte> name)
    {
        var p = (byte*)((nint)bones[i].Name.StringAndFlag & ~(nint)1);
        if (p == null) return false;
        for (var k = 0; k < name.Length; k++) if (p[k] != name[k]) return false;
        return p[name.Length] == 0;
    }

    private static readonly byte[][] SkirtNames = { "j_sk_f_a_l"u8.ToArray(), "j_sk_f_a_r"u8.ToArray(), "j_sk_s_a_l"u8.ToArray(), "j_sk_s_a_r"u8.ToArray() };

    private static readonly byte[][] LegNames =
    {
        "j_asi_a_l"u8.ToArray(), "j_asi_b_l"u8.ToArray(), "j_asi_d_l"u8.ToArray(), "j_asi_e_l"u8.ToArray(),
        "j_asi_a_r"u8.ToArray(), "j_asi_b_r"u8.ToArray(), "j_asi_d_r"u8.ToArray(), "j_asi_e_r"u8.ToArray(),
    };

    private BoneMap? MapOf(hkaSkeleton* sk)
    {
        var key = (nint)sk;
        var n = sk->Bones.Length;
        if (maps.TryGetValue(key, out var e) && e.Count == n)
        {
            if (e.Map == null) return null;
            if (n > 0 && NameIs(sk->Bones.Data, e.Map.Foot[0], LegNames[2])) return e.Map;
        }
        if (maps.Count > 256) maps.Clear();
        return Build();

        BoneMap? Build()
        {
            BoneMap? r = null;
            try
            {
                if (n < 8 || n > 4096 || sk->Bones.Data == null || sk->ParentIndices.Length != n || sk->ParentIndices.Data == null
                    || sk->ReferencePose.Length != n || sk->ReferencePose.Data == null) { maps[key] = (n, null); return null; }
                var idx = new int[8];
                for (var j = 0; j < 8; j++) idx[j] = -1;
                for (var i = 0; i < n; i++)
                    for (var j = 0; j < 8; j++)
                        if (idx[j] < 0 && NameIs(sk->Bones.Data, i, LegNames[j])) idx[j] = i;
                for (var j = 0; j < 8; j++) if (idx[j] < 0) { maps[key] = (n, null); return null; }
                var parents = sk->ParentIndices.Data;
                for (var f = 0; f < 2; f++)
                {
                    if (!IsAncestor(parents, n, idx[f * 4 + 0], idx[f * 4 + 1]) || !IsAncestor(parents, n, idx[f * 4 + 1], idx[f * 4 + 2])
                        || parents[idx[f * 4 + 3]] != idx[f * 4 + 2]) { maps[key] = (n, null); return null; }
                }
                var model = new (Vector3 P, Quaternion R, Vector3 S)[n];
                for (var i = 0; i < n; i++)
                {
                    var l = sk->ReferencePose.Data[i];
                    var lp = new Vector3(l.Translation.X, l.Translation.Y, l.Translation.Z);
                    var lr = new Quaternion(l.Rotation.X, l.Rotation.Y, l.Rotation.Z, l.Rotation.W);
                    var ls = new Vector3(l.Scale.X, l.Scale.Y, l.Scale.Z);
                    int p = parents[i];
                    if (p < 0 || p >= i) model[i] = (lp, lr, ls);
                    else
                    {
                        var (pp, pr, ps) = model[p];
                        model[i] = (pp + Vector3.Transform(lp * ps, pr), Quaternion.Normalize(pr * lr), ps * ls);
                    }
                }
                r = new BoneMap { Count = n };
                for (var f = 0; f < 2; f++)
                {
                    r.Thigh[f] = idx[f * 4 + 0]; r.Knee[f] = idx[f * 4 + 1]; r.Foot[f] = idx[f * 4 + 2]; r.Toe[f] = idx[f * 4 + 3];
                }
                for (var i = 0; i < n; i++)
                {
                    if (r.SkirtF[0] < 0 && NameIs(sk->Bones.Data, i, SkirtNames[0])) r.SkirtF[0] = i;
                    else if (r.SkirtF[1] < 0 && NameIs(sk->Bones.Data, i, SkirtNames[1])) r.SkirtF[1] = i;
                    else if (r.SkirtS[0] < 0 && NameIs(sk->Bones.Data, i, SkirtNames[2])) r.SkirtS[0] = i;
                    else if (r.SkirtS[1] < 0 && NameIs(sk->Bones.Data, i, SkirtNames[3])) r.SkirtS[1] = i;
                }
                for (var f = 0; f < 2; f++)
                {
                    if (r.SkirtF[f] >= 0 && (IsAncestor(parents, n, r.Thigh[0], r.SkirtF[f]) || IsAncestor(parents, n, r.Thigh[1], r.SkirtF[f]))) r.SkirtF[f] = -1;
                    if (r.SkirtS[f] >= 0 && (IsAncestor(parents, n, r.Thigh[0], r.SkirtS[f]) || IsAncestor(parents, n, r.Thigh[1], r.SkirtS[f]))) r.SkirtS[f] = -1;
                }
                var leg = 0f;
                var stand = 0f;
                for (var f = 0; f < 2; f++)
                {
                    leg += Vector3.Distance(model[r.Thigh[f]].P, model[r.Knee[f]].P) + Vector3.Distance(model[r.Knee[f]].P, model[r.Foot[f]].P);
                    stand += model[r.Foot[f]].P.Y;
                }
                r.LegLength = leg * 0.5f;
                r.StandAnkle = stand * 0.5f;
                r.StandToe = (model[r.Toe[0]].P.Y + model[r.Toe[1]].P.Y) * 0.5f;
                var fw = Vector3.Zero;
                for (var f = 0; f < 2; f++) fw += model[r.Toe[f]].P - model[r.Foot[f]].P;
                fw.Y = 0f;
                var fwOk = fw.Length() > 1e-4f && float.IsFinite(fw.X + fw.Z);
                if (fwOk) r.Forward = Vector3.Normalize(fw);
                r.RestAlong = Vector3.Dot((model[r.Foot[0]].P + model[r.Foot[1]].P) * .5f, r.Forward);
                if (!fwOk || !(r.LegLength > 0.05f) || !float.IsFinite(r.StandAnkle) || r.StandAnkle > 0.5f * r.LegLength) r = null;
            }
            catch { r = null; }
            maps[key] = (n, r);
            return r;
        }
    }

    private static bool IsAncestor(short* parents, int n, int a, int b)
    {
        for (int i = b, guard = 0; i >= 0 && i < n && guard < 64; i = parents[i], guard++)
            if (i == a) return true;
        return false;
    }

    private bool TryPose(GameObject* o, out RenderSkeleton* skel, out hkaPose* pose, out BoneMap? map, out CharacterBase* cb)
    {
        skel = null; pose = null; map = null; cb = null;
        var d = o->DrawObject;
        if (d == null || d->Object.GetObjectType() != SceneObjectType.CharacterBase) return false;
        cb = (CharacterBase*)d;
        if (cb->GetModelType() != CharacterBase.ModelType.Human) return false;
        skel = cb->Skeleton;
        if (skel == null || skel->PartialSkeletonCount < 1 || skel->PartialSkeletons == null) return false;
        pose = skel->PartialSkeletons[0].GetHavokPose(0);
        if (pose == null || pose->Skeleton == null) return false;
        map = MapOf(pose->Skeleton);
        if (map == null) return false;
        if (pose->ModelPose.Data == null || pose->ModelPose.Length < map.Count || pose->LocalPose.Length < map.Count) return false;
        return true;
    }

    private static Vector3 V(in FFXIVClientStructs.Havok.Common.Base.Math.Vector.hkVector4f v) => new(v.X, v.Y, v.Z);
    private static Vector3 N(in FFXIVClientStructs.FFXIV.Common.Math.Vector3 v) => new(v.X, v.Y, v.Z);
    private static Quaternion N(in FFXIVClientStructs.FFXIV.Common.Math.Quaternion q) => new(q.X, q.Y, q.Z, q.W);
    private static Quaternion Q(in FFXIVClientStructs.Havok.Common.Base.Math.Quaternion.hkQuaternionf q) => new(q.X, q.Y, q.Z, q.W);

    private static void SetRot(hkQsTransformf* t, Quaternion q)
    {
        q = Quaternion.Normalize(q);
        t->Rotation.X = q.X; t->Rotation.Y = q.Y; t->Rotation.Z = q.Z; t->Rotation.W = q.W;
    }

    private static Vector3 ToWorld(RenderSkeleton* s, Vector3 p) => N(s->Transform.Position) + Vector3.Transform(p * N(s->Transform.Scale), N(s->Transform.Rotation));

    private static bool Standing(hkaPose* pose, BoneMap map)
    {
        var d = pose->ModelPose.Data;
        if (!(map.LegLength > 1e-3f)) return false;
        for (var f = 0; f < 2; f++)
        {
            var hip = d[map.Thigh[f]].Translation.Y;
            var ankle = d[map.Foot[f]].Translation.Y;
            if (!float.IsFinite(hip + ankle)) return false;
            if (hip - ankle < StandingHip * map.LegLength || MathF.Abs(ankle - map.StandAnkle) > StandingAnkle * map.LegLength) return false;
        }
        return true;
    }
    public const float StandingHip = 0.78f, StandingAnkle = 0.12f;

    private static float Ray(float x, float bodyY, float z) => Ray(x, bodyY, z, out _);
    private static float Ray(float x, float bodyY, float z, out Vector3 normal)
    {
        normal = Vector3.UnitY;
        var o = new Vector3(x, bodyY + RayAbove, z);
        if (BGCollisionModule.RaycastMaterialFilter(o, new Vector3(0f, -1f, 0f), out var hit, RayLength) && float.IsFinite(hit.Point.Y))
        {
            Vector3 n = hit.Normal;
            if (float.IsFinite(n.X + n.Y + n.Z) && n.Y > 0.5f) normal = Vector3.Normalize(n);
            return hit.Point.Y;
        }
        return float.NaN;
    }

    /// <summary>Once a frame, on the game's thread (the plugin's update, after the step smoothing's).</summary>
    public void Frame(IGameInteropProvider interop, ISigScanner scanner, bool on, bool othersToo, float skirt, float dt, bool aloft, StepSmoother steps,
                      bool walk = false, bool screen = false)
    {
        skirtFollow = float.IsFinite(skirt) ? Math.Clamp(skirt, 0f, 1f) : 0.7f;
        GroundPoints.Clear();
        frame++;
        frameThread = Environment.CurrentManagedThreadId;
        if (!float.IsFinite(dt) || dt <= 0f) dt = 1f / 60f;
        frameDt = MathF.Min(dt, 0.25f);
        CallsPerFrame = callsThisFrame;
        callsThisFrame = 0;
        if (!on || Failed || !EnsureHook(interop, scanner))
        {
            if (active || chars.Count > 0) Release();
            active = false;
            if (bridge.Open || cache.Count > 0) { try { lock (gate) StopScreen(); } catch (Exception ex) { Plugin.Log.Error(ex, "Lightwarden: feet: stopping the ground from the screen failed."); } }
            return;
        }
        try
        {
            lock (gate)
            {
                others = othersToo;
                playerAloft = aloft;
                walking = walk;
                var screenWas = screenOn;
                screenOn = screen;
                if (screenWas && !screen) StopScreen();
                LargestLift = largestLift; LargestDrop = largestDrop; Adjusting = adjusting; SkeletonGap = gap;
                largestLift = 0f; largestDrop = 0f; adjusting = 0; gap = 0f;
                WalkingNow = walkingNow; FeetOnScreen = feetOnScreen; FeetOnWorld = feetOnWorld;
                walkingNow = 0; feetOnScreen = 0; feetOnWorld = 0;
                if (screenOn) ReadAnswers();
                var mgr = GameObjectManager.Instance();
                if (mgr == null) { ReleaseLocked(); return; }
                var objects = mgr->Objects.IndexSorted;
                player = objects.Length > 0 ? objects[0].Value : null;
                if (player == null) { ReleaseLocked(); return; }
                RaysLastFrame = 0;
                CheckKept(objects);
                want.Clear();
                want.Add((nint)player);
                var look = !others || frame - pickedAt is < 0 or >= 6;
                if (others && !look) foreach (var key in chars.Keys) want.Add(key);
                if (others && look)
                {
                    pickedAt = frame;
                    pick.Clear();
                    var pp = N(player->Position);
                    for (var i = 1; i < objects.Length; i++)
                    {
                        var o = objects[i].Value;
                        if (o == null || !IsCharacterKind(o) || o->DrawObject == null || !o->DrawObject->IsVisible) continue;
                        var d2 = Vector3.DistanceSquared(N(o->Position), pp);
                        if (d2 < OthersRange * OthersRange && float.IsFinite(d2)) pick.Add(((nint)o, d2));
                    }
                    pick.Sort((a, b) => a.D2.CompareTo(b.D2));
                    for (var i = 0; i < pick.Count && i < MaxOthers; i++) want.Add(pick[i].Key);
                }
                gone.Clear();
                foreach (var (key, c) in chars)
                {
                    var o = c.Index < objects.Length ? objects[c.Index].Value : null;
                    if (o == null || (nint)o != key || o->EntityId != c.EntityId || !want.Contains(key))
                    {
                        if (c.Steps != null && o != null && (nint)o == key && o->EntityId == c.EntityId) c.Steps.IkDrop = 0f;
                        gone.Add(key);
                    }
                }
                foreach (var k in gone)
                {
                    chars.Remove(k);
                    if (!look && k != (nint)player) want.Remove(k);
                }
                foreach (var key in want)
                {
                    var o = (GameObject*)key;
                    if (!chars.TryGetValue(key, out var c))
                    {
                        c = new Chara { EntityId = o->EntityId, Index = o->ObjectIndex };
                        chars[key] = c;
                    }
                    Prepare(o, c, steps);
                    if (o == player && motionActor != 0)
                    {
                        ObserveMotion(o, c);
                        ReadLanding(ref forecastL, c);
                        ReadLanding(ref forecastR, c);
                    }
                    Vector3 at = o->Position;
                    if ((WorldOn || o == player || !PredictionWorld) && float.IsFinite(at.X + at.Y + at.Z))
                        GroundPoints.Add(at);
                }
                Characters = chars.Count;
                if (screenOn) SendQueries();
                active = true;
            }
        }
        catch (Exception ex) { Fail(ex); Release(); }
    }

    private void Prepare(GameObject* o, Chara c, StepSmoother steps)
    {
        c.Steps = steps.Ensure(o);
        var pos = N(o->Position);
        if (!float.IsFinite(pos.X + pos.Y + pos.Z)) { c.Eligible = false; c.HaveRays = false; return; }
        if (c.HavePos)
        {
            var dx = pos.X - c.LastPos.X;
            var dz = pos.Z - c.LastPos.Z;
            var dist = MathF.Sqrt(dx * dx + dz * dz);
            if (dist > 4f || MathF.Abs(pos.Y - c.LastPos.Y) > 1.5f) { c.Plan.Reset(); c.Speed = 0f; c.Vel = default; c.Grad = default; c.HavePrevAt = false; }
            else
            {
                var k = 1f - MathF.Exp(-frameDt / 0.1f);
                c.Speed += (dist / frameDt - c.Speed) * k;
                c.Vel += (new Vector2(dx, dz) / frameDt - c.Vel) * k;
                if (dist > 0.005f)
                {
                    var g = new Vector2(dx, dz) / dist * Math.Clamp((pos.Y - c.LastPos.Y) / dist, -1.5f, 1.5f);
                    c.Grad += (g - c.Grad) * (1f - MathF.Exp(-frameDt / 0.25f));
                }
                if (!float.IsFinite(c.Speed + c.Vel.X + c.Vel.Y + c.Grad.X + c.Grad.Y)) { c.Speed = 0f; c.Vel = default; c.Grad = default; }
            }
        }
        c.LastPos = pos;
        c.HavePos = true;
        c.SpeedWeight = 1f - LegIk.SmoothStep(StandSpeed, WalkSpeed, c.Speed);
        c.Moving = walking ? LegIk.SmoothStep(StandSpeed, WalkSpeed, c.Speed) : 0f;
        c.WantsQueries = false;
        var ch = (Character*)o;
        var m = ch->Mode;
        var emote = Emotes && (m == CharacterModes.EmoteLoop || m == CharacterModes.InPositionLoop || m == CharacterModes.Performance);
        var eligible = (m == CharacterModes.Normal || m == CharacterModes.Carrying || m == CharacterModes.AnimLock || emote)
                       && !ch->IsJumping() && !(o == player && playerAloft);
        c.HaveRays = false;
        if (!TryPose(o, out var skel, out var pose, out var map, out _)) { c.Eligible = false; return; }
        var t = skel->Transform;
        var up = Vector3.Transform(Vector3.UnitY, N(t.Rotation));
        if (!(up.Y > 0.995f) || !(t.Scale.Y > 0.05f && t.Scale.Y < 20f)) eligible = false;
        if (eligible && emote && !Standing(pose, map!)) eligible = false;
        if (!eligible && c.Plan.W <= 0f) { c.Eligible = false; return; }
        var model = pose->ModelPose.Data;
        Span<Vector3> at = stackalloc Vector3[5];
        at[0] = pos;
        for (var f = 0; f < 2; f++)
        {
            at[1 + f * 2] = ToWorld(skel, V(model[map!.Foot[f]].Translation));
            at[2 + f * 2] = ToWorld(skel, V(model[map.Toe[f]].Translation));
        }
        for (var i = 1; i < 5; i++)
        {
            var cur = at[i];
            if (c.HavePrevAt && float.IsFinite(c.PrevAt[i].X + c.PrevAt[i].Z))
            {
                var d = cur - c.PrevAt[i];
                d.Y = 0f;
                if (d.Length() < 0.3f) at[i] = cur + d;
            }
            c.PrevAt[i] = cur;
        }
        c.HavePrevAt = true;
        for (var i = 0; i < 5; i++)
        {
            var p = at[i];
            if (!float.IsFinite(p.X + p.Z)) { c.Eligible = false; return; }
            var r = c.RayAt[i];
            var moved = MathF.Abs(p.X - r.X) + MathF.Abs(p.Z - r.Z) > 0.015f || MathF.Abs(pos.Y - r.Y) > 0.01f;
            if (!c.RayDone[i] || moved || ++c.RayAge[i] > 30)
            {
                c.Ground[i] = Ray(p.X, pos.Y, p.Z, out c.Normal[i]);
                c.RayAt[i] = new Vector3(p.X, pos.Y, p.Z);
                c.RayAge[i] = 0;
                c.RayDone[i] = true;
                RaysLastFrame++;
            }
        }
        c.SpanL = Horizontal(at[2] - at[1]);
        c.SpanR = Horizontal(at[4] - at[3]);
        if (!float.IsFinite(c.Ground[0]) || MathF.Abs(c.Ground[0] - pos.Y) > 0.25f) eligible = false;
        c.HaveRays = float.IsFinite(c.Ground[0]);
        c.Eligible = eligible;
        if (screenOn && eligible)
        {
            var s = Math.Clamp(map!.LegLength * t.Scale.Y / 0.9f, 0.4f, 1.6f);
            var moving = c.Speed > StandSpeed && c.Vel.Length() > 0.1f;
            var heading = moving ? Vector2.Normalize(c.Vel) : new Vector2(MathF.Sin(o->Rotation), MathF.Cos(o->Rotation));
            if (float.IsFinite(heading.X + heading.Y))
            {
                c.Region = new GroundCache.Region
                {
                    C = new Vector2(pos.X, pos.Z), F = heading,
                    Back = (moving ? 0.35f : 0.5f) * s,
                    Ahead = moving ? MathF.Max(0.6f * s, 0.45f * c.Speed) + 0.3f * s : 0.6f * s,
                    Half = (moving ? 0.25f : 0.4f) * s,
                    G0 = c.Ground[0], Slope = Vector2.Dot(c.Grad, heading), Range = 0.4f,
                };
                c.WantsQueries = true;
            }
        }
    }

    private void ReadAnswers()
    {
        if (!bridge.TryRead(out var b, out var n, abuf)) return;
        ScreenMask = (bridge.AnswerFlags & 1u) != 0;
        if (!ScreenMask) { ScreenUnmasked++; return; }
        var batch = batches[b % (uint)batches.Length];
        if (batch.Id != b) return;
        var count = Math.Min(n, batch.Count);
        for (var i = 0; i < count; i++) cache.Answer(batch.Keys[i], abuf[i * 2], abuf[i * 2 + 1], (int)frame);
    }

    private void PlanWay(Chara c, int budget)
    {
        ref readonly var r = ref c.Region;
        ref readonly var w = ref c.PlannedWay;
        var since = unchecked((int)(frame - c.PlannedAt));
        var stands = Vector2.DistanceSquared(r.C, w.C) < 1e-4f && Vector2.Dot(r.F, w.F) > 0.9995f && MathF.Abs(r.Back - w.Back) < 0.01f && MathF.Abs(r.Ahead - w.Ahead) < 0.01f
                     && MathF.Abs(r.Half - w.Half) < 0.01f && MathF.Abs(r.G0 - w.G0) < 0.01f && MathF.Abs(r.Slope - w.Slope) < 0.01f;
        if (c.PlannedAt != 0 && since > 0 && since < (stands ? 6 + (c.Index & 3) : 2)) return;
        var added = cache.Plan(r, (int)frame, queries, budget, FeetBridge.MaxQueries);
        c.PlannedAt = added >= budget || queries.Count >= FeetBridge.MaxQueries ? 0 : frame;
        c.PlannedWay = r;
    }

    private void SendQueries()
    {
        queries.Clear();
        cache.BeginPlan();
        if (player != null && chars.TryGetValue((nint)player, out var me) && me.WantsQueries) PlanWay(me, 700);
        if (others)
            for (var i = 0; i < pick.Count && i < MaxOthers && queries.Count < FeetBridge.MaxQueries; i++)
                if (chars.TryGetValue(pick[i].Key, out var c) && c.WantsQueries) PlanWay(c, 160);
        if (player != null) cache.Evict(new Vector2(player->Position.X, player->Position.Z), (int)frame);
        QueriesLastFrame = queries.Count;
        if (queries.Count == 0) { bridge.Write(true, 0, default); return; }
        if (++batchId == 0) batchId = 1;
        var slot = batches[batchId % (uint)batches.Length];
        slot.Id = batchId;
        slot.Count = queries.Count;
        for (var i = 0; i < queries.Count; i++)
        {
            var q = queries[i];
            slot.Keys[i] = q.Key;
            qbuf[i * 4 + 0] = q.X; qbuf[i * 4 + 1] = q.Z; qbuf[i * 4 + 2] = q.Top; qbuf[i * 4 + 3] = q.Bottom;
        }
        bridge.Write(true, batchId, qbuf.AsSpan(0, queries.Count * 4));
    }

    private void StopScreen()
    {
        if (bridge.Open) bridge.Write(false, 0, default);
        if (cache.Count > 0) cache.Clear();
        QueriesLastFrame = 0;
    }

    private static float Horizontal(Vector3 d) => MathF.Sqrt(d.X * d.X + d.Z * d.Z);

    private void CheckKept(Span<FFXIVClientStructs.Interop.Pointer<GameObject>> objects)
    {
        int of = 0, ok = 0;
        foreach (var (key, c) in chars)
        {
            if (!c.Wrote || c.WroteFrame != frame - 1) continue;
            c.Wrote = false;
            var o = c.Index < objects.Length ? objects[c.Index].Value : null;
            if (o == null || (nint)o != key || o->EntityId != c.EntityId) continue;
            if (!TryPose(o, out _, out var pose, out var map, out _) || (nint)pose != c.WrotePose || c.WroteBone >= map!.Count) continue;
            of++;
            var q = Q(pose->ModelPose.Data[c.WroteBone].Rotation);
            if (MathF.Abs(Quaternion.Dot(q, c.WroteRot)) > 0.99999f) ok++;
        }
        if (of > 0) { KeptOf = of; KeptOk = ok; }
    }

    private void Detour(nint a1, nint a2)
    {
        hook!.Original(a1, a2);
        if (!active && !cutActive) return;
        callsThisFrame++;
        if (Environment.CurrentManagedThreadId != frameThread) OffThread = true;
        try
        {
            lock (gate) { if (active) SolveAll(); else if (cutActive) CutSolveAll(); }
        }
        catch (Exception ex) { Fail(ex); }
    }

    private void SolveAll()
    {
        var mgr = GameObjectManager.Instance();
        if (mgr == null) return;
        var objects = mgr->Objects.IndexSorted;
        var dt = solvedFrame == frame ? 0f : frameDt;
        solvedFrame = frame;
        foreach (var (key, c) in chars)
        {
            var o = c.Index < objects.Length ? objects[c.Index].Value : null;
            if (o == null || (nint)o != key || o->EntityId != c.EntityId) continue;
            if (!c.Eligible && c.Plan.W <= 0f && c.Plan.Drop == 0f) { if (c.Steps != null) c.Steps.IkDrop = 0f; continue; }
            Solve(o, c, dt);
        }
    }

    private void Solve(GameObject* o, Chara c, float dt)
    {
        if (!TryPose(o, out var skel, out var pose, out var map, out var cb)) { c.Plan.Reset(); if (c.Steps != null) c.Steps.IkDrop = 0f; return; }
        var t = skel->Transform;
        var sy = t.Scale.Y;
        if (!(sy > 0.05f && sy < 20f)) return;
        gap = MathF.Max(gap, Vector3.Distance(N(t.Position), N(cb->DrawObject.Object.Position)));
        var model = pose->GetSyncedPoseModelSpace();
        if (model == null || model->Data == null || model->Length < map!.Count) return;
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
        var legW = map.LegLength * sy;
        Span<FootPlan.Foot> feetIn = stackalloc FootPlan.Foot[2];
        var mv = c.Moving;
        var agree = GroundCache.AgreeFor(c.Grad.Length());
        for (var f = 0; f < 2; f++)
        {
            var aw = ToWorld(skel, A[f]);
            var tw = ToWorld(skel, Tt[f]);
            var prevOk = dt > 0f && c.FootWFrame == frame - 1 && float.IsFinite(c.FootW[f].X);
            if (dt > 0f)
            {
                c.FootSpeed[f] = prevOk ? Horizontal(aw - c.FootW[f]) / dt : float.NaN;
                if (f == 1) c.FootWFrame = frame;
            }
            var dir = aw - c.FootW[f];
            if (dt > 0f) c.FootW[f] = aw;
            var gh = c.Ground[1 + f * 2];
            var gt = c.Ground[2 + f * 2];
            var worldOn = WorldOn && World != null && World.Ready;
            var heelNormal = c.Normal[1 + f * 2];
            if (screenOn || worldOn)
            {
                gh = SeenGround(aw.X, aw.Z, gh, heelNormal, agree, screenOn, out var s1, out var w1, out heelNormal);
                gt = SeenGround(tw.X, tw.Z, gt, agree, screenOn, out var s2, out var w2);
                if (w1 || w2) { if (dt > 0f) feetOnWorld++; }
                else if (s1 || s2) feetOnScreen++;
                var sp = c.FootSpeed[f];
                if (mv > 0f && float.IsFinite(sp) && sp > FootPlan.StanceFast)
                {
                    dir.Y = 0f;
                    var dl = dir.Length();
                    if (dl > 1e-4f)
                    {
                        var p = tw + dir / dl * MathF.Min(sp * 0.06f, 0.3f);
                        var ahead = false;
                        if (worldOn && World!.Ground(p.X, p.Z, gt + (GroundCache.Window - GroundPiece.Up), out var gw, out _) && gw > gt) { gt = gw; ahead = true; }
                        if (!ahead && screenOn && cache.TryGround(p.X, p.Z, gt, (int)frame, out var ga) && ga > gt) gt = ga;
                    }
                }
            }
            var hw = ToWorld(skel, H[f]);
            feetIn[f] = new FootPlan.Foot
            {
                Valid = c.HaveRays && float.IsFinite(gh), GHeel = gh, GToe = gt, Span = Horizontal(tw - aw),
                Up = (A[f].Y - map.StandAnkle) / map.LegLength, Speed = c.FootSpeed[f],
                HipDy = hw.Y - aw.Y, HipDh = Horizontal(aw - hw), LegLen = (Vector3.Distance(H[f], K[f]) + Vector3.Distance(K[f], A[f])) * sy,
                Side = RollStrength > 0f ? SideOf(heelNormal, tw - aw) : 0f,
            };
            if (dt > 0 && motionActor != 0 && o == player && (nint)o == motionActor &&
                motionEntity == c.EntityId && Environment.CurrentManagedThreadId == frameThread &&
                (inputs.Options.Probe || inputs.Options.ReadSurface || response.StepHeight > 0 ||
                 forecastL.Active || forecastR.Active || stepL != default || stepR != default))
                PredictFoot(f, aw, tw, c, legW, dt, ref feetIn[f]);
        }
        var rootSeen = float.NaN;
        if ((screenOn || (WorldOn && World != null && World.Ready)) && c.RayDone[0] && float.IsFinite(c.Ground[0]))
            rootSeen = SeenGround(c.RayAt[0].X, c.RayAt[0].Z, c.Ground[0], agree, screenOn, out _, out _);
        var inp = new FootPlan.Input
        {
            Eligible = c.Eligible && c.HaveRays,
            SpeedWeight = c.SpeedWeight,
            ContactMotion = !walking && o == player && motionActor != 0 && inputs.Options.Independent > 0
                ? 1 - c.SpeedWeight : 0,
            Moving = mv,
            GRoot = c.Ground[0],
            GRootSeen = rootSeen,
            Roll = RollStrength,
            X = c.Steps?.X ?? 0f,
            Applied = c.Steps?.Applied ?? 0f,
            MaxLift = 0.65f * legW,
            MaxDrop = 0.4f * legW,
            Dt = dt,
            L = feetIn[0],
            R = feetIn[1],
        };
        c.Plan.Update(inp, out var plan);
        if (mv > 0.5f && c.Plan.W > 0.5f) walkingNow++;
        if (c.Steps != null) c.Steps.IkDrop = c.Plan.Drop;
        if (-c.Plan.Drop > largestDrop) largestDrop = -c.Plan.Drop;
        var any = false;
        scoped Span<Vector3> extra = default;
        var movedBody = false;
        if (motionActor != 0 && o == player && dt > 0)
        {
            extra = stackalloc Vector3[2];
            extra.Clear();
            movedBody = ApplyMotion(o, c, skel, pose, map, H, K, A, Tt, feetIn, extra, footRot);
        }
        for (var f = 0; f < 2; f++)
        {
            var shift = f == 0 ? plan.ShiftL : plan.ShiftR;
            var pitch = f == 0 ? plan.PitchL : plan.PitchR;
            var side = f == 0 ? plan.SideL : plan.SideR;
            if (MathF.Abs(shift) < 0.002f && MathF.Abs(pitch) < 0.002f && MathF.Abs(side) < 0.003f
                && (extra.IsEmpty || extra[f].LengthSquared() < 1e-6f)
                ) continue;
            var fwd = Tt[f] - A[f];
            fwd.Y = 0f;
            var target = A[f] + new Vector3(0f, shift / sy, 0f);
            if (!extra.IsEmpty) target += extra[f];
            if (!LegIk.Solve(H[f], K[f], A[f], target, map.Forward, out var q1, out var q2, out _, out _, SoftKnee)) continue;
            var tilt = LegIk.Tilt(fwd, pitch, side);
            var th = pose->AccessBoneModelSpace(map.Thigh[f], hkaPose.PropagateOrNot.Propagate);
            if (th == null) continue;
            SetRot(th, q1 * Q(th->Rotation));
            var kn = pose->AccessBoneModelSpace(map.Knee[f], hkaPose.PropagateOrNot.Propagate);
            if (kn != null) SetRot(kn, q2 * Q(kn->Rotation));
            var ft = pose->AccessBoneModelSpace(map.Foot[f], hkaPose.PropagateOrNot.Propagate);
            if (ft != null) SetRot(ft, tilt * footRot[f]);
            if (skirtFollow > 0f && MathF.Abs(q1.W) < 0.9997f)
            {
                FollowSkirt(pose, map.SkirtF[f], q1, skirtFollow);
                FollowSkirt(pose, map.SkirtS[f], q1, skirtFollow * 0.5f);
            }
            any = true;
            if (MathF.Abs(shift) > largestLift) largestLift = MathF.Abs(shift);
        }
        if (!any)
        {
            if (movedBody)
            {
                pose->GetSyncedPoseLocalSpace();
                pose->GetSyncedPoseModelSpace();
            }
            return;
        }
        pose->GetSyncedPoseLocalSpace();
        var after = pose->GetSyncedPoseModelSpace();
        adjusting++;
        Solved++;
        if (after != null && after->Data != null)
        {
            c.Wrote = true;
            c.WrotePose = (nint)pose;
            c.WroteBone = map.Thigh[MathF.Abs(plan.ShiftL) >= MathF.Abs(plan.ShiftR) ? 0 : 1];
            c.WroteRot = Q(after->Data[c.WroteBone].Rotation);
            c.WroteFrame = frame;
        }
    }

    private static void FollowSkirt(hkaPose* pose, int bone, Quaternion thigh, float share)
    {
        if (bone < 0 || share <= 0f) return;
        var t = pose->AccessBoneModelSpace(bone, hkaPose.PropagateOrNot.Propagate);
        if (t == null) return;
        SetRot(t, Quaternion.Slerp(Quaternion.Identity, thigh, share) * Q(t->Rotation));
    }

    /// <summary>For the overlay (the window's thread).</summary>
    public void CopyOverlay(List<(Vector3 At, float Hit)> rays, List<Vector3>? screen = null)
    {
        rays.Clear();
        screen?.Clear();
        lock (gate)
        {
            if (player == null || !chars.TryGetValue((nint)player, out var c) || !c.HaveRays) return;
            for (var i = 0; i < 5; i++) rays.Add((c.RayAt[i], c.Ground[i]));
            if (screen != null && screenOn) cache.Near(new Vector2(c.LastPos.X, c.LastPos.Z), 1.5f, screen, 1200);
        }
    }

    private void ReleaseLocked()
    {
        if (motionActor != 0) ConfigureMotion(0, 0, default, "Waiting for Foot IK");
        foreach (var (_, c) in chars) if (c.Steps != null) c.Steps.IkDrop = 0f;
        chars.Clear();
        Characters = 0;
        active = false;
    }

    /// <summary>Off (cutscenes, GPose, loading, unloading).</summary>
    public void Release()
    {
        try { lock (gate) ReleaseLocked(); }
        catch (Exception ex) { Plugin.Log.Error(ex, "Lightwarden: feet: releasing failed."); }
    }

    public void Dispose()
    {
        active = false;
        cutActive = false;
        CutRelease();
        hook?.Disable();
        Release();
        hook?.Dispose();
        hook = null;
        try { lock (gate) { StopScreen(); bridge.Dispose(); } }
        catch (Exception ex) { Plugin.Log.Error(ex, "Lightwarden: feet: closing the ground from the screen failed."); }
    }
}
