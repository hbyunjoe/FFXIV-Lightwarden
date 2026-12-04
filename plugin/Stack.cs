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

// (plugin 0.93, add-on 0.98, Lightwarden_DoF.fx 3.1) the stacked depth of field for GPose stills (Camera page, "Take").
//
// Each frame the game's camera goes to another point of the lens: a hook on the render camera's SetMatrices (the function every
// camera's matrices are made by each frame: it copies the view the scene camera made, builds the projection from the field of
// view and the near plane, and works out the camera's position, Origin; RVA 0x261160 in the 2026-10-16 build, found by
// ffxiv-vr's signature of a call to it) moves the current camera's view across the lens after the game has made it, moves Origin
// with it, and shifts the projection back so the plane in focus stays still on screen (StackLens). Lightwarden_DoF.fx adds the
// frames up and shows the sum, then holds it until the camera moves.
//
// (plugin 0.95) The game makes the current camera's matrices twice a frame (an independent review's disassembly of the
// 2026-10-16 build): the camera manager's update (0x420FF0) runs the current camera's own update (0x41FDE0: Scene.Camera.ViewMatrix
// +0xA0 remade from Position and LookAtVector, then SetMatrices(its render camera, &that view)), and then calls SetMatrices again
// (0x4213CD) with a view of its own, made from the render camera's view (inverted, its own offset and turn applied, inverted back).
// 0.93-0.94.2 shifted the view on both calls: the second view, made from the first one we shifted, isn't bit for bit what we wrote,
// so it was shifted again, and the render camera's view ended at twice the lens's offset while the projection had its shift back
// once: every frame slid the plane in focus as far as the distance, the sum blurred evenly (the user's first stack, 2026-11-02).
// Now the view is moved only on the call handed the scene camera's own view (remade every frame: the one source), in both places it
// lives (the render camera's copy and the scene camera's view, so the two agree for anything reading either), Origin with them;
// any other call for this camera (the manager's) carries that point already, so it gets only the projection's shift back, for the
// same point. The scene camera's Position and LookAtVector (what the game works from, and what "the camera moved" is judged by
// here) are still never touched. The view's position before our shift (its base) is kept: a scene view handed in again exactly as
// we left it (a second call in a frame, or a frame whose update didn't remake it) is shifted from that base, never twice; with no
// plan, such a view is put back.
//
// Phases: Waiting (Take pressed: until the camera has been still for 8 frames and a fresh reading of Lightwarden DoF's focus has
// arrived; the plan is made from that reading then), WarmUp (the lens moving, 4 frames before the DoF is told to add: the render
// may be frames behind the game), Run (the frames added up, as many as asked), Tail (6 more frames on new points of the lens
// while the DoF is told to hold, so every frame it might still add is one of them), Hold (the camera back at the lens's centre,
// the result shown until the camera moves). Any frame the DoF adds is from its own point of the lens: a point added twice would
// leave a bright dot in the middle of every bokeh. A plan the plugin's update hasn't renewed for a few frames isn't applied (if
// the update ever stops, the camera goes back to normal by itself).
internal sealed unsafe class LensStack : IDisposable
{
    // a call of the render camera's SetMatrices (from ffxiv-vr, Oct 2026; one match in the 2026-10-16 build, at RVA 0x25F36B), followed
    // to the function itself. (plugin 1.23) Found by the game-memory self-test: probe camera.set_matrices (this signature) and
    // camera.set_matrices_fn (the function's own start, which must be where the call goes; 7.58 0x261050, Oct 16 build 0x261160)
    public const string Signature = "E8 ?? ?? ?? ?? 0F 10 43 ?? C6 83";
    public static readonly int[] FrameCounts = { 32, 64, 128, 256, 512, 1024 };
    private const int WarmUpFrames = 4, TailFrames = 6, StillFrames = 8, PlanStaleFrames = 3;

    public enum Phase { Idle, Waiting, WarmUp, Run, Tail, Hold }

    private delegate void SetMatricesDelegate(nint renderCamera, nint view);
    private readonly IGameInteropProvider interop;
    private readonly GameSelfTest selfTest;
    private Hook<SetMatricesDelegate>? hook;   // (kept after Dispose: its OriginalDisposeSafe stays callable)
    private bool hookTried;
    private volatile bool disposed;

    // what the hook reads (made whole on the main thread, swapped in at once; null: the lens at its centre)
    private sealed class Plan
    {
        public StackLens.Aperture Aperture = null!;
        public double KOverWidth;   // Lightwarden DoF's blur radius at infinity, over the picture's width
        public float Focus;         // m
        public float Width;         // the picture's width (pixels), for the diagnostics
        public int Even;            // (1.161) the even pattern's point count (the stack's frames), 0 R2
        public volatile uint Renewed;   // the frame the plugin's update last renewed it at (a stale plan isn't applied)
    }
    private volatile Plan? plan;

    // ---- the hook's own (it runs in the game's camera update)
    private Plan? lastPlan;        // the plan the frame tracking below belongs to
    private long applied;          // frames with their own point of the lens (Interlocked)
    private uint lastFrame;
    private bool haveFrame;
    private long index;            // the R2 point
    private bool wrote;            // the last call shifted the matrices
    private nint wroteCam;         // ... of this render camera
    private float wroteM31, wroteM41, wroteM42; // what it wrote (the projection's M31, the view's M41 M42), to see whether they're changed after
    private float wroteWidth;
    // (0.95) the view as we left it: its position shifted (M41, M42), the base it was shifted from, its rotation (a view handed in
    // exactly so is ours: shifted again from the base, or put back)
    private bool shiftHeld;
    private float shiftedV41, shiftedV42, shiftedV43, baseV41, baseV42;
    private SceneCamera* shiftedSc;   // (0.95) the scene camera whose view we moved, and its render camera (put back through them)
    private nint shiftedRc;
    private readonly float[] shiftedRot = new float[9];
    private bool havePoint;        // a point of the lens was put on the view in this plan (pointAx, pointAy: its offset; pointCam:
    private float pointAx, pointAy; // the render camera it was put on). Cleared whenever the view is put back
    private nint pointCam;
    private long sceneViewShifts;  // calls handed the scene camera's own view: the view moved (Interlocked)
    private long otherCalls;       // other calls for the current camera (the manager's): the projection's shift only (Interlocked)
    private long changedAfter;     // calls where they had been changed since (Interlocked)
    private float changedPx;       // the last such change of the projection's shift, in pixels
    private long changedView;      // ... of which the view's position changed
    private long sameFrameCalls;   // calls for the current camera within one frame (the same point applied again)
    private long skippedFrames;    // frames the game didn't make the current camera's matrices in while the lens stepped (each one
                                   // drawn with the last frame's point: a point twice in the sum)
    private long notPerspective;
    private long stale;            // calls with a plan the plugin's update hadn't renewed (not applied)
    private volatile string hookError = "";
    public float LastAx, LastAy;   // the last offset applied (m)

    // ---- the main thread's
    public Phase Now { get; private set; } = Phase.Idle;
    public string Message { get; private set; } = "";   // why it stopped, or why it can't start
    public uint Epoch { get; private set; } = (uint)(Environment.TickCount64 & 0xFFFF) + 1;
    public int Frames { get; private set; }             // the frames this stack takes
    public float Share { get; private set; }            // the share of the DoF's own blur each frame keeps
    public bool Even { get; private set; }              // (1.161) this stack's lens points are the even pattern
    public float Focus { get; private set; }
    public double ApertureMm { get; private set; }      // the lens's radius as last applied (mm, for the window)
    public long Done => Now == Phase.Run || Now == Phase.Tail || Now == Phase.Hold ? Math.Min(Applied - runFrom, Frames) : 0;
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
    private int stillTicks, waitTicks, ticksWithout;
    private uint readingsAtTake;
    private Vector3 lastPos, lastLook, beginPos, beginLook;
    private float lastFov, beginFov;
    public float DriftMm { get; private set; }   // the scene camera's largest move from where the stack began (mm; 0 expected)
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

    // the current camera, if the camera manager's index is in range (as GameDof.cs reads it)
    private static SceneCamera* Current()
    {
        var mgr = SceneCameraManager.Instance();
        if (mgr == null || mgr->CameraIndex < 0 || mgr->CameraIndex >= 14) return null;
        return mgr->CurrentCamera;
    }

    private void Detour(nint cam, nint view)
    {
        var h = hook;
        // were the matrices changed after the last frame's shift (by the game's antialiasing jitter, another plugin)? Before the
        // game makes them again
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
            else Unshift(cam, view);   // no plan (or the hook stopped after an error): a view still as we left it is put back
        }
        catch (Exception ex)
        {
            hookError = ex.Message.Length > 0 ? ex.Message : ex.GetType().Name;
            plan = null;
            try { Unshift(cam, view); } catch { }
            try { Plugin.Log.Error(ex, "Lightwarden: the stacked depth of field's camera hook failed; it's off for this session."); } catch { }
        }
    }

    // the scene camera's own view, when that's what the game handed in (its update's call), else null
    private static float* SceneView(SceneCamera* sc, nint view) => sc != null && view == (nint)(&sc->ViewMatrix) ? (float*)view : null;

    // whether the render camera's view (as the game just copied it in) is the one we left: its position exactly as shifted, its
    // rotation the same
    private bool IsOurs(float* v)
    {
        if (!shiftHeld || v[12] != shiftedV41 || v[13] != shiftedV42 || v[14] != shiftedV43) return false;
        for (var k = 0; k < 3; ++k)
            if (v[k] != shiftedRot[k] || v[4 + k] != shiftedRot[3 + k] || v[8 + k] != shiftedRot[6 + k]) return false;
        return true;
    }

    // the camera's position for a view (row vectors: a world point p goes to p R + t, so the eye is -t R^T)
    private static Vector3 Eye(float* v) => new(
        -(v[12] * v[0] + v[13] * v[1] + v[14] * v[2]),
        -(v[12] * v[4] + v[13] * v[5] + v[14] * v[6]),
        -(v[12] * v[8] + v[13] * v[9] + v[14] * v[10]));

    // the views put back to the base we shifted from, wherever they still hold our move: the render camera's copy (when this call is
    // for it and the game handed in the view we left) and (0.95, review) the scene camera's own view whichever call this is, through
    // the camera we moved, current or not: a frame may have only the manager's call, and the next may hand the scene view in again
    // unremade, which must then be the base (not ours, shifted again, or left as it was)
    private void Unshift(nint cam, nint view)
    {
        // (0.95) no point on the view from here on: a later call that isn't the scene camera's own (with none of its own before it)
        // gets no shear either, so the projection never carries a point the view doesn't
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

    // the moved scene camera's view, if it still holds our move exactly (a view the game remade since is left alone), and only while
    // the camera manager still lists that camera (review: one it no longer lists may be gone; never read)
    private void PutBackSceneView()
    {
        var sc = shiftedSc;
        if (sc == null) return;
        if (!Listed(sc)) { shiftedSc = null; return; }
        var sv = (float*)&sc->ViewMatrix;
        if (IsOurs(sv)) { sv[12] = baseV41; sv[13] = baseV42; }
    }

    // whether a scene camera is one of the camera manager's (its fixed list of cameras)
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
        if (sc == null || (nint)sc->RenderCamera != cam) return;   // only the camera the picture is drawn from
        var fw = Framework.Instance();
        var frame = fw != null ? fw->FrameCounter : 0u;
        // a plan the plugin's update hasn't renewed lately: left alone (the update stopped, or an error stopped it)
        if (frame - p.Renewed > PlanStaleFrames) { Interlocked.Increment(ref stale); Unshift(cam, view); return; }
        var rc = (RenderCamera*)cam;
        var proj = (float*)&rc->ProjectionMatrix;
        var proj2 = (float*)&rc->ProjectionMatrix2;
        if (!StackLens.Perspective(proj)) { Interlocked.Increment(ref notPerspective); Unshift(cam, view); return; }
        // a new plan: its own frame tracking
        if (!ReferenceEquals(p, lastPlan)) { lastPlan = p; haveFrame = false; havePoint = false; }
        var v = (float*)&rc->ViewMatrix;
        var sv = SceneView(sc, view);
        float ax, ay;
        if (sv != null)
        {
            // the scene camera's own view (its update's call, remade every frame): a new point of the lens once a frame (another call
            // handed it within the frame gets the same one)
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
            p.Aperture.Point(index, p.Even, out var bx, out var by);
            var radius = StackLens.ApertureRadius(p.KOverWidth, p.Focus, proj[0]);
            StackLens.Offset(bx, by, radius, p.Aperture.Anamorphic, out ax, out ay);
            // the view's position before any shift of ours: as handed in, or (handed back exactly as we left it: a second call this
            // frame, or a frame whose update didn't remake it) the base we shifted it from, so it's never shifted twice
            float b41 = v[12], b42 = v[13];
            if (IsOurs(v)) { b41 = baseV41; b42 = baseV42; }
            // (0.95, review) the current camera changed mid-stack: the camera we moved before gets its view back first (its record is
            // about to be this one's)
            if (shiftHeld && shiftedSc != sc) PutBackSceneView();
            // the camera moved by (ax, ay) along its own right and up: M41 -= ax, M42 -= ay from the base (StackLens.ShiftView's
            // rule), in the render camera's copy and in the scene camera's view; Origin with them
            var n41 = b41 - ax; var n42 = b42 - ay;
            // (0.95) the move the view really got (the float subtraction rounds), so the projection's shift matches it exactly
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
            // another view for this camera (the camera manager's own call later in the frame, made from the render camera's view we
            // moved; or the render camera's own view handed back): it carries the point already, so the view and Origin stay as the
            // game made them; only the projection, made afresh, gets that point's shift back. None yet in this plan: nothing to match.
            if (!havePoint || cam != pointCam) return;   // (0.95) and only on the render camera that point was put on
            ax = pointAx; ay = pointAy;
            Interlocked.Increment(ref otherCalls);
        }
        // both projections, made afresh by every call, get the shift back for the plane in focus
        StackLens.ShiftProjection(proj, ax, ay, p.Focus);
        if (StackLens.Perspective(proj2)) StackLens.ShiftProjection(proj2, ax, ay, p.Focus);
        LastAx = ax; LastAy = ay;
        wroteM31 = proj[8];
        wroteM41 = v[12];
        wroteM42 = v[13];
        wroteWidth = p.Width;
        wroteCam = cam;
        wrote = true;
    }

    // ---- once a frame (the plugin's update)
    public struct Input
    {
        public bool Allowed;        // on, in GPose, the self-test allowing it (1.23; the game build verified before)
        public bool HaveReading;
        public AtmosBridge.StackReading Reading;
        public uint AddonMinor;
        public bool CameraNoDof;    // Lightwarden's camera wants no depth of field (the DoF's own passes are skipped)
        public bool TakePressed, ReleasePressed, Hotkey;
        public int FramesIndex;
        public float Smoothing;
        public bool Even;           // (1.161) the even lens pattern
    }

    // whether the DoF's reading lets a stack start: its focus read this last second, Lightwarden DoF 3.1 on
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
        if (pl != null) pl.Renewed = frame;   // (the hook applies a plan only while this keeps renewing it)

        // the camera moved: the scene camera's own position, aim and zoom (the stack moves only the render camera's matrices); from
        // one frame to the next, and while the lens steps, from where it began too (a slow drift)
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
            // (the plan is made at the end of Waiting, from a reading of Lightwarden DoF's own focus taken after this press: a
            // reading taken during a stack holds the stack's focus and a fraction of its blur)
            var why = Unready(i.Reading, i.HaveReading, i.AddonMinor, i.CameraNoDof);
            if (why.Length > 0) Message = "can't take: " + why;
            else if (!haveNow) Message = "can't take: the camera isn't readable";
            else
            {
                plan = null;
                Frames = FrameCounts[Math.Clamp(i.FramesIndex, 0, FrameCounts.Length - 1)];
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
                // six readings since the press: the newest a copy of a frame drawn after it (the readback runs three frames behind,
                // and copies the texture as the last frame left it)
                var fresh = i.HaveReading && i.Reading.Readings >= readingsAtTake + 6u;
                if (stillTicks >= StillFrames && fresh)
                {
                    var why = Unready(i.Reading, i.HaveReading, i.AddonMinor, i.CameraNoDof);
                    if (why.Length > 0) { Stop("can't take: " + why); break; }
                    var r = i.Reading;
                    Focus = r.Focus;
                    unchecked { Epoch = (Epoch + 1) & 0xFFFFFFu; }
                    if (Epoch == 0) Epoch = 1;
                    beginApplied = Applied;
                    lastSeenApplied = beginApplied;
                    beginPos = lastPos; beginLook = lastLook; beginFov = lastFov;   // (this frame's, read above)
                    DriftMm = 0f;
                    notPerspectiveAtBegin = NotPerspective;
                    ticksWithout = 0;
                    Interlocked.Exchange(ref changedAfter, 0);   // (the diagnostics count this stack's)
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
                if (Now == Phase.WarmUp && a - beginApplied >= WarmUpFrames) { Now = Phase.Run; runFrom = a; }
                else if (Now == Phase.Run && a - runFrom >= Frames) { Now = Phase.Tail; tailFrom = a; }
                else if (Now == Phase.Tail && a - tailFrom >= TailFrames) { Now = Phase.Hold; plan = null; }
                break;
            }
            case Phase.Hold:
                if (moving) Stop("");
                break;
        }
        return Now == Phase.Run ? 1u : Now == Phase.Tail || Now == Phase.Hold ? 2u : 0u;
    }

    private void Stop(string why)
    {
        plan = null;
        Now = Phase.Idle;
        Message = why;
    }

    // the plugin's update failed: the lens back at its centre at once, nothing more until Lightwarden reloads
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
        // (0.95, review) the scene camera's view put back if it still holds our move (the game remakes it every frame in practice;
        // this covers one that isn't)
        try { if (shiftHeld) { PutBackSceneView(); shiftHeld = false; } } catch { }
    }
}
