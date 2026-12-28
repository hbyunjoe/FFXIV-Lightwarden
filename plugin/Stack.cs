using System;
using System.Numerics;
using System.Threading;
using Dalamud.Hooking;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.System.Framework;
using RenderCamera = FFXIVClientStructs.FFXIV.Client.Graphics.Render.Camera;
using SceneCamera = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.Camera;
using SceneCameraManager = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.CameraManager;

namespace Lightwarden;

internal sealed unsafe class LensStack : IDisposable
{
    public const string Signature = "E8 ?? ?? ?? ?? 0F 10 43 ?? C6 83";
    public static readonly int[] FrameCounts = { 32, 64, 128, 256, 512, 1024 };
    private const int WarmUpFrames = 4, TailFrames = 6, StillFrames = 8, PlanStaleFrames = 3;

    public enum Phase { Idle, Waiting, WarmUp, Run, Tail, Hold }

    private delegate void SetMatricesDelegate(nint renderCamera, nint view);
    private readonly IGameInteropProvider interop;
    private readonly GameSelfTest selfTest;
    private Hook<SetMatricesDelegate>? hook;
    private bool hookTried;
    private volatile bool disposed;

    private sealed class Plan
    {
        public StackLens.Aperture Aperture = null!;
        public double KOverWidth;
        public float Focus;
        public float Width;
        public float SubX, SubY;
        public int Even;
        public volatile uint Renewed;
    }
    private volatile Plan? plan;

    private Plan? lastPlan;
    private long applied;
    private uint lastFrame;
    private bool haveFrame;
    private long index;
    private bool wrote;
    private nint wroteCam;
    private float wroteM31, wroteM41, wroteM42;
    private float wroteWidth;
    private bool shiftHeld;
    private float shiftedV41, shiftedV42, shiftedV43, baseV41, baseV42;
    private SceneCamera* shiftedSc;
    private nint shiftedRc;
    private readonly float[] shiftedRot = new float[9];
    private float subAx, subAy;
    private bool havePoint;
    private float pointAx, pointAy;
    private nint pointCam;
    private long sceneViewShifts;
    private long otherCalls;
    private long changedAfter;
    private float changedPx;
    private long changedView;
    private long sameFrameCalls;
    private long skippedFrames;
    private long notPerspective;
    private long stale;
    private volatile string hookError = "";
    public float LastAx, LastAy;

    public Phase Now { get; private set; } = Phase.Idle;
    public string Message { get; private set; } = "";
    public uint Epoch { get; private set; } = (uint)(Environment.TickCount64 & 0xFFFF) + 1;
    public int Frames { get; private set; }
    public float Share { get; private set; }
    public bool Even { get; private set; }
    public bool Render { get; private set; }
    public bool LensClosed { get; private set; }
    public bool Photo { get; private set; }
    public bool Plain { get; private set; }
    private uint renderSent;
    private int readyTicks;
    public float Focus { get; private set; }
    public double ApertureMm { get; private set; }
    public long Done => Now != Phase.Run && Now != Phase.Tail && Now != Phase.Hold ? 0 : Render ? Math.Min(renderSent, Frames) : Math.Min(Applied - runFrom, Frames);
    public string HookStatus { get; private set; } = "not installed (it's installed the first time the stack is on in GPose)";
    public string HookError => hookError;
    public bool HookReady => hook != null && hookError.Length == 0 && !disposed;
    public long Applied => Interlocked.Read(ref applied);
    public long ChangedAfter => Interlocked.Read(ref changedAfter);
    public long ChangedView => Interlocked.Read(ref changedView);
    public float ChangedPx => changedPx;
    public long SameFrameCalls => Interlocked.Read(ref sameFrameCalls);
    public long NotPerspective => Interlocked.Read(ref notPerspective);
    public long SkippedFrames => Interlocked.Read(ref skippedFrames);
    public long StaleCalls => Interlocked.Read(ref stale);
    public long SceneViewShifts => Interlocked.Read(ref sceneViewShifts);
    public long OtherCalls => Interlocked.Read(ref otherCalls);

    private long beginApplied, runFrom, tailFrom, lastSeenApplied, notPerspectiveAtBegin;
    private int stillTicks, waitTicks, ticksWithout, renderWhole;
    private uint readingsAtTake;
    private Vector3 lastPos, lastLook, beginPos, beginLook;
    private float lastFov, beginFov;
    public float DriftMm { get; private set; }
    private bool havePose;
    private bool hotkeyDown;

    public LensStack(IGameInteropProvider interop, GameSelfTest selfTest)
    {
        this.interop = interop;
        this.selfTest = selfTest;
    }

    private void EnsureHook()
    {
        if (hookTried || disposed) return;
        hookTried = true;
        try
        {
            if (!selfTest.Ok(GameFeature.Stack)) throw new InvalidOperationException(selfTest.WhyOff(GameFeature.Stack));
            var address = selfTest.Live("camera.set_matrices");
            if (address == 0) throw new InvalidOperationException("the render camera's SetMatrices wasn't found");
            hook = interop.HookFromAddress<SetMatricesDelegate>(address, Detour);
            hook.Enable();
            HookStatus = $"ready (the render camera's SetMatrices at RVA 0x{selfTest.Rva("camera.set_matrices"):X})";
        }
        catch (Exception ex)
        {
            hook?.Dispose();
            hook = null;
            HookStatus = "not found: " + ex.Message;
        }
    }

    private static SceneCamera* Current()
    {
        var mgr = SceneCameraManager.Instance();
        if (mgr == null || mgr->CameraIndex < 0 || mgr->CameraIndex >= 14) return null;
        return mgr->CurrentCamera;
    }

    private void Detour(nint cam, nint view)
    {
        var h = hook;
        if (wrote && cam == wroteCam)
        {
            wrote = false;
            try
            {
                var rc = (RenderCamera*)cam;
                var p = (float*)&rc->ProjectionMatrix;
                var v = (float*)&rc->ViewMatrix;
                if (p[8] != wroteM31 || v[12] != wroteM41 || v[13] != wroteM42)
                {
                    Interlocked.Increment(ref changedAfter);
                    if (v[12] != wroteM41 || v[13] != wroteM42) Interlocked.Increment(ref changedView);
                    if (p[8] != wroteM31) changedPx = MathF.Abs(p[8] - wroteM31) * 0.5f * wroteWidth;
                }
            }
            catch { }
        }
        h!.OriginalDisposeSafe(cam, view);
        if (disposed) return;
        var p0 = hookError.Length == 0 ? plan : null;
        try
        {
            if (p0 != null) Apply(cam, view, p0);
            else Unshift(cam, view);
        }
        catch (Exception ex)
        {
            hookError = ex.Message.Length > 0 ? ex.Message : ex.GetType().Name;
            plan = null;
            try { Unshift(cam, view); } catch { }
            try { Plugin.Log.Error(ex, "Lightwarden: the stacked depth of field's camera hook failed; it's off for this session."); } catch { }
        }
    }

    private static float* SceneView(SceneCamera* sc, nint view) => sc != null && view == (nint)(&sc->ViewMatrix) ? (float*)view : null;

    private bool IsOurs(float* v)
    {
        if (!shiftHeld || v[12] != shiftedV41 || v[13] != shiftedV42 || v[14] != shiftedV43) return false;
        for (var k = 0; k < 3; ++k)
            if (v[k] != shiftedRot[k] || v[4 + k] != shiftedRot[3 + k] || v[8 + k] != shiftedRot[6 + k]) return false;
        return true;
    }

    private static Vector3 Eye(float* v) => new(
        -(v[12] * v[0] + v[13] * v[1] + v[14] * v[2]),
        -(v[12] * v[4] + v[13] * v[5] + v[14] * v[6]),
        -(v[12] * v[8] + v[13] * v[9] + v[14] * v[10]));

    private void Unshift(nint cam, nint view)
    {
        havePoint = false;
        if (!shiftHeld) return;
        if (cam == shiftedRc)
        {
            var rc = (RenderCamera*)cam;
            var v = (float*)&rc->ViewMatrix;
            if (IsOurs(v)) { v[12] = baseV41; v[13] = baseV42; rc->Origin = Eye(v); }
        }
        PutBackSceneView();
        shiftHeld = false;
    }

    private void PutBackSceneView()
    {
        var sc = shiftedSc;
        if (sc == null) return;
        if (!Listed(sc)) { shiftedSc = null; return; }
        var sv = (float*)&sc->ViewMatrix;
        if (IsOurs(sv)) { sv[12] = baseV41; sv[13] = baseV42; }
    }

    private static bool Listed(SceneCamera* sc)
    {
        if (sc == null) return false;
        var mgr = SceneCameraManager.Instance();
        if (mgr == null) return false;
        foreach (var c in mgr->Cameras) if (c.Value == sc) return true;
        return false;
    }

    private void Apply(nint cam, nint view, Plan p)
    {
        var sc = Current();
        if (sc == null || (nint)sc->RenderCamera != cam) return;
        var fw = Framework.Instance();
        var frame = fw != null ? fw->FrameCounter : 0u;
        if (frame - p.Renewed > PlanStaleFrames) { Interlocked.Increment(ref stale); Unshift(cam, view); return; }
        var rc = (RenderCamera*)cam;
        var proj = (float*)&rc->ProjectionMatrix;
        var proj2 = (float*)&rc->ProjectionMatrix2;
        if (!StackLens.Perspective(proj)) { Interlocked.Increment(ref notPerspective); Unshift(cam, view); return; }
        if (!ReferenceEquals(p, lastPlan)) { lastPlan = p; haveFrame = false; havePoint = false; }
        var v = (float*)&rc->ViewMatrix;
        var sv = SceneView(sc, view);
        float ax, ay;
        if (sv != null)
        {
            var newFrame = !haveFrame || frame != lastFrame;
            if (newFrame)
            {
                if (haveFrame && frame - lastFrame > 1u && frame - lastFrame < 1000u) Interlocked.Add(ref skippedFrames, frame - lastFrame - 1u);
                haveFrame = true;
                lastFrame = frame;
                ++index;
                Interlocked.Increment(ref applied);
            }
            else Interlocked.Increment(ref sameFrameCalls);
            subAx = p.SubX * ((float)((0.5 + index * 0.7548776662466927) % 1.0) - 0.5f);
            subAy = p.SubY * ((float)((0.5 + index * 0.5698402909980532) % 1.0) - 0.5f);
            p.Aperture.Point(index, p.Even, out var bx, out var by);
            var radius = StackLens.ApertureRadius(p.KOverWidth, p.Focus, proj[0]);
            StackLens.Offset(bx, by, radius, p.Aperture.Anamorphic, out ax, out ay);
            float b41 = v[12], b42 = v[13];
            if (IsOurs(v)) { b41 = baseV41; b42 = baseV42; }
            if (shiftHeld && shiftedSc != sc) PutBackSceneView();
            var n41 = b41 - ax; var n42 = b42 - ay;
            ax = b41 - n41; ay = b42 - n42;
            v[12] = n41; v[13] = n42;
            sv[12] = n41; sv[13] = n42;
            rc->Origin = Eye(v);
            Interlocked.Increment(ref sceneViewShifts);
            shiftHeld = true;
            shiftedSc = sc; shiftedRc = cam;
            baseV41 = b41; baseV42 = b42; shiftedV41 = n41; shiftedV42 = n42; shiftedV43 = v[14];
            for (var k = 0; k < 3; ++k) { shiftedRot[k] = v[k]; shiftedRot[3 + k] = v[4 + k]; shiftedRot[6 + k] = v[8 + k]; }
            havePoint = true; pointAx = ax; pointAy = ay; pointCam = cam;
            ApertureMm = radius * 1000.0;
        }
        else
        {
            if (!havePoint || cam != pointCam) return;
            ax = pointAx; ay = pointAy;
            Interlocked.Increment(ref otherCalls);
        }
        StackLens.ShiftProjection(proj, ax, ay, p.Focus);
        if (StackLens.Perspective(proj2)) StackLens.ShiftProjection(proj2, ax, ay, p.Focus);
        if (p.SubX > 0f)
        {
            proj[8] += subAx; proj[9] += subAy;
            if (StackLens.Perspective(proj2)) { proj2[8] += subAx; proj2[9] += subAy; }
        }
        LastAx = ax; LastAy = ay;
        wroteM31 = proj[8];
        wroteM41 = v[12];
        wroteM42 = v[13];
        wroteWidth = p.Width;
        wroteCam = cam;
        wrote = true;
    }

    public struct Input
    {
        public bool Allowed;
        public bool HaveReading;
        public AtmosBridge.StackReading Reading;
        public uint AddonMinor;
        public bool CameraNoDof;
        public bool TakePressed, ReleasePressed, Hotkey;
        public int FramesIndex;
        public float Smoothing;
        public bool Even;
        public bool Render;
        public bool Closed;
        public int PicFrames; public bool PicPlain; public float ScreenW, ScreenH;
    }

    public static string Unready(in AtmosBridge.StackReading r, bool have, uint addonMinor, bool cameraNoDof)
    {
        if (addonMinor < 98) return "it needs add-on 0.98 (installed: 0." + addonMinor + ")";
        if (!have) return "waiting for the add-on to answer";
        if ((r.Status & 4u) == 0) return "Lightwarden_DoF.fx 3.1 isn't loaded (it adds the frames up)";
        if ((r.Status & 64u) == 0) return "Lightwarden DoF isn't on in ReShade";
        if ((r.Status & 16u) != 0) return "Lightwarden DoF's focus texture isn't the expected kind (an older Lightwarden_DoF.fx?)";
        if ((r.Status & 1u) == 0) return "Lightwarden DoF's focus not found yet";
        if ((r.Status & 2u) == 0 || r.Readings == 0) return "Lightwarden DoF's focus not read yet";
        if (cameraNoDof) return "Lightwarden's camera has depth of field off in this mode (Camera page)";
        if (!(float.IsFinite(r.Focus) && r.Focus > 0.05f) || !(float.IsFinite(r.K) && r.K > 0.05f) || !(float.IsFinite(r.Width) && r.Width > 0f))
            return "no depth of field to stack (Lightwarden DoF's blur is 0)";
        return "";
    }

    public uint Update(in Input i)
    {
        var fw = Framework.Instance();
        var frame = fw != null ? fw->FrameCounter : 0u;
        var pl = plan;
        if (pl != null) pl.Renewed = frame;

        var moving = false;
        var sc = i.Allowed ? Current() : null;
        var haveNow = sc != null && sc->RenderCamera != null;
        var stepping = Now == Phase.WarmUp || Now == Phase.Run || Now == Phase.Tail;
        if (haveNow)
        {
            var pos = (Vector3)sc->Position;
            var look = (Vector3)sc->LookAtVector;
            var fov = sc->RenderCamera->FoV;
            if (havePose)
                moving = Vector3.DistanceSquared(pos, lastPos) > 0.002f * 0.002f || Vector3.DistanceSquared(look, lastLook) > 0.002f * 0.002f
                         || MathF.Abs(fov - lastFov) > 0.0005f;
            if (stepping)
            {
                var drift = Vector3.Distance(pos, beginPos);
                DriftMm = MathF.Max(DriftMm, drift * 1000f);
                moving |= drift > 0.002f || Vector3.DistanceSquared(look, beginLook) > 0.002f * 0.002f || MathF.Abs(fov - beginFov) > 0.0005f;
            }
            lastPos = pos; lastLook = look; lastFov = fov;
        }
        havePose = haveNow;

        if (!i.Allowed)
        {
            if (Now != Phase.Idle) Stop(Now == Phase.Hold ? "" : "stopped: out of GPose, or the stack turned off");
            return 0u;
        }
        EnsureHook();
        if (hookError.Length != 0 && Now != Phase.Idle)
            Stop("stopped after an error in the camera's hook (see the Dalamud log); off for this session");

        var take = i.TakePressed || (i.Hotkey && !hotkeyDown);
        hotkeyDown = i.Hotkey;
        var busy = Now == Phase.Waiting || Now == Phase.WarmUp || Now == Phase.Run || Now == Phase.Tail;
        if (i.ReleasePressed && Now != Phase.Idle) { Stop(busy ? "cancelled" : ""); busy = false; }
        else if (take && !busy && HookReady)
        {
            var why = Unready(i.Reading, i.HaveReading, i.AddonMinor, i.CameraNoDof);
            var photo = i.PicFrames > 0;
            var render = i.Render || photo;
            var closed = render && (i.Closed || why.Length > 0);
            if (render) why = i.HaveReading ? "" : "waiting for the add-on to answer";
            if (why.Length > 0) Message = "can't take: " + why;
            else if (!haveNow) Message = "can't take: the camera isn't readable";
            else
            {
                plan = null;
                Photo = photo; Plain = photo && i.PicPlain; Render = render; LensClosed = closed;
                renderSent = 0u; readyTicks = 0;
                Frames = Photo ? i.PicFrames : FrameCounts[Math.Clamp(i.FramesIndex, 0, FrameCounts.Length - 1)];
                Even = i.Even;
                Share = Even ? StackLens.ShareEven(i.Smoothing, Frames) : StackLens.Share(i.Smoothing, Frames);
                readingsAtTake = i.Reading.Readings;
                Now = Phase.Waiting;
                stillTicks = 0; waitTicks = 0;
                Message = "";
            }
        }

        switch (Now)
        {
            case Phase.Waiting:
            {
                stillTicks = moving ? 0 : stillTicks + 1;
                var fresh = LensClosed || (i.HaveReading && i.Reading.Readings >= readingsAtTake + 6u);
                if (stillTicks >= StillFrames && fresh)
                {
                    var why = LensClosed ? "" : Unready(i.Reading, i.HaveReading, i.AddonMinor, i.CameraNoDof);
                    if (why.Length > 0) { Stop("can't take: " + why); break; }
                    var r = i.Reading;
                    if (LensClosed) { r.Focus = 10f; r.K = 0f; r.Width = float.IsFinite(r.Width) && r.Width > 0f ? r.Width : 1920f; r.Anamorphic = 1f; }
                    Focus = r.Focus;
                    unchecked { Epoch = (Epoch + 1) & 0xFFFFFFu; }
                    if (Epoch == 0) Epoch = 1;
                    beginApplied = Applied;
                    lastSeenApplied = beginApplied;
                    beginPos = lastPos; beginLook = lastLook; beginFov = lastFov;
                    DriftMm = 0f;
                    notPerspectiveAtBegin = NotPerspective;
                    ticksWithout = 0;
                    Interlocked.Exchange(ref changedAfter, 0);
                    Interlocked.Exchange(ref changedView, 0);
                    Interlocked.Exchange(ref skippedFrames, 0);
                    Interlocked.Exchange(ref sameFrameCalls, 0);
                    Interlocked.Exchange(ref stale, 0);
                    changedPx = 0f;
                    plan = new Plan
                    {
                        Aperture = new StackLens.Aperture((int)MathF.Round(r.Blades), r.BladeRotation, r.BladeCurve, r.Bubble, r.Rings, r.Anamorphic),
                        KOverWidth = r.K / r.Width,
                        Focus = r.Focus,
                        Width = r.Width,
                        Even = Even ? Frames : 0,
                        SubX = Photo && LensClosed && i.ScreenW > 100f ? 2f / i.ScreenW : 0f, SubY = Photo && LensClosed && i.ScreenH > 100f ? 2f / i.ScreenH : 0f,
                        Renewed = frame,
                    };
                    Now = Phase.WarmUp;
                }
                else if (++waitTicks > 600) Stop(fresh ? "stopped: the camera didn't come to rest" : "stopped: Lightwarden DoF's focus wasn't read");
                break;
            }
            case Phase.WarmUp:
            case Phase.Run:
            case Phase.Tail:
            {
                if (moving) { Stop("stopped: the camera moved"); break; }
                if (NotPerspective != notPerspectiveAtBegin) { Stop("stopped: the camera's projection isn't one the stack can shift"); break; }
                var a = Applied;
                if (a == lastSeenApplied)
                {
                    if (++ticksWithout > 20) { Stop("stopped: the game didn't make the camera's matrices for 20 frames"); break; }
                }
                else ticksWithout = 0;
                lastSeenApplied = a;
                if (Render)
                {
                    var whole = i.HaveReading && (i.Reading.Status & 256u) != 0;
                    if (i.HaveReading && (i.Reading.Status & 512u) != 0) { Stop("stopped: the render couldn't be made (ReShade.log says why)"); break; }
                    if (Now == Phase.WarmUp)
                    {
                        renderWhole = whole ? renderWhole + 1 : 0;
                        if (a - beginApplied >= WarmUpFrames && renderWhole >= WarmUpFrames)
                        {
                            Now = Phase.Run; runFrom = a; readyTicks = 0; renderSent = 0u;
                            break;
                        }
                        if (Plain && readyTicks > 300) { Stop("stopped: " + NoFrames); break; }
                        if (++readyTicks > 1800) Stop("stopped: the rays didn't get ready for it (the Path tracing page says what was missing)");
                        break;
                    }
                    if (Now == Phase.Run)
                    {
                        if (i.HaveReading && i.Reading.StateSent == 1u && i.Reading.FramesSent != renderSent) { renderSent = i.Reading.FramesSent; readyTicks = 0; }
                        if (renderSent >= (uint)Frames) { Now = Phase.Tail; tailFrom = a; }
                        else if (Plain && readyTicks > 300) Stop("stopped: " + NoFrames);
                        else if (++readyTicks > 600) Stop("stopped: no frame of the render came through any more (the Path tracing page says what was missing)");
                        break;
                    }
                }
                if (Now == Phase.WarmUp && a - beginApplied >= WarmUpFrames) { Now = Phase.Run; runFrom = a; }
                else if (Now == Phase.Run && a - runFrom >= Frames) { Now = Phase.Tail; tailFrom = a; }
                else if (Now == Phase.Tail && a - tailFrom >= TailFrames) { Now = Phase.Hold; plan = null; }
                break;
            }
            case Phase.Hold:
                if (moving) Stop("");
                break;
        }
        return Now == Phase.Run ? 1u : Now == Phase.Tail || Now == Phase.Hold ? 2u : Now == Phase.WarmUp && Render ? 3u : 0u;
    }

    private const string NoFrames = "no frame of it came through. NVIDIA DLSS has to be running in the game, and Lightwarden Tonemap in place of the game's.";

    private void Stop(string why)
    {
        plan = null;
        Now = Phase.Idle;
        Message = why;
    }

    public void Halt()
    {
        plan = null;
        Now = Phase.Idle;
    }

    public void Dispose()
    {
        disposed = true;
        plan = null;
        try { hook?.Disable(); } catch { }
        try { hook?.Dispose(); } catch { }
        try { if (shiftHeld) { PutBackSceneView(); shiftHeld = false; } } catch { }
    }
}
