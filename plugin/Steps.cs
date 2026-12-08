using System.Text;
using Dalamud.Hooking;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.FFXIV.Common.Component.BGCollision;
using GameObjectKind = FFXIVClientStructs.FFXIV.Client.Game.Object.ObjectKind;

namespace Lightwarden;

// (plugin 0.99.2) Characters: steps and feet (the complete-package plan, section G), stage 1: the body's height smoothed.
//
// The game snaps a character's height when it steps onto something with collision (running across a chair: up 0.45 m in one
// frame, and back down), and the model goes with it. Here the drawn model's height eases after such a step instead (about
// 0.15 s), while the character itself (its position, the server's, the camera) is untouched.
//
// How the game places the model (ffxiv_dx11.exe of 2026-10-20, read 2026-11-03): GameObject.SetDrawOffset writes DrawOffset
// (+0xE0) and hands over to one function (here "the draw position"), which sets the draw object's position to the game
// object's position (+0xB0), plus a height of its own, plus DrawOffset turned by the facing (y as it is), and marks the draw
// object's transform as changed. GameObject.SetPosition calls the same function, and so do some 20 other places. Hooking it,
// a step is taken out at the moment the game moves the model (DrawOffset.Y lowered by the step before the game adds it), so
// the step never shows, not even for a frame; each frame after, the offset eases back to the game's own (a critically
// damped spring: no overshoot) and the draw position is redone (standing still, the game doesn't redo it).
//
// A step: the height changing within one update by 0.1 m or more (or what 6.5 m/s moves in a frame, at low frame rates) up to
// 0.7 m, more than three frames of the height's own speed (so jumps, falls and slopes, which move a little every frame, pass
// through), on the ground (not jumping by the game's own test, not mounted, riding, dead or crafting). Larger changes (teleports,
// drops), and moving more than 4 m sideways at once, pass at once. If a step turns out to be the start of a jump, a fall or a
// steep slope (the next update moves that way again by a step's worth, or faster than 1.5 m/s), it is let go. Steps one after another the same way (stairs, if the game steps up them) feed their pace forward, so the body rises
// with them instead of lagging behind, and never more than 2 cm above them: modelled in steps-model.py (a chair: back within 5 %
// after 0.17 s at 60 fps, no overshoot; running up stairs of 0.18 m: the body 13 cm under the newest step at most, 4 cm on
// average, 2 cm over at most; walking: 2 cm under on average).
//
// Off in cutscenes, GPose and loading screens (everything put back as the game had it); only when the game-memory self-test allows it (plugin 1.23; the verified game build before).
internal sealed unsafe class StepSmoother : IDisposable
{
    private delegate void DrawPositionDelegate(GameObject* obj);
    private Hook<DrawPositionDelegate>? hook;
    private bool tried;
    public string Status { get; private set; } = "Not started";
    public bool Failed { get; private set; }

    // settings for this frame (from the plugin's update): (0.99.3) followed: you, and others when either the smoothing or the foot
    // IK wants them; steps taken out only with the smoothing on (and others' only with its own option)
    private bool active, others, smooth, smoothOthers;
    private float omega = 31.6f, maxStep = 0.7f;
    private int frameThread = -1;
    private bool iterating;   // Frame's loop is running (a draw position redone there that came back through the hook adds no character)
    private long frame;
    private float frameDt = 1f / 60f;
    private GameObject* player;
    private bool playerAloft;   // the local player flying, diving or swimming (from the game's conditions)

    // statistics for the window
    public int Smoothing { get; private set; }
    public long StepsTaken { get; private set; }
    public float Largest { get; private set; }
    public long JumpsLetGo { get; private set; }
    public int Tracked => states.Count;

    private readonly Dictionary<nint, StepState> states = new();
    private readonly List<nint> drop = new();
    private const int MaxStates = 512;
    private double clock;

    private bool EnsureHook(IGameInteropProvider interop)
    {
        if (hook != null) return true;
        if (tried) return false;
        tried = true;
        try
        {
            var sdo = GameObject.Addresses.SetDrawOffset.Value;
            if (sdo == 0) { Status = "The game's SetDrawOffset wasn't found (a patch?): off."; return false; }
            // SetDrawOffset: three movss into +0xE0/+0xE4/+0xE8, w = 0, then a jump to the draw position
            ReadOnlySpan<byte> expect = new byte[]
            {
                0xF3, 0x0F, 0x11, 0x89, 0xE0, 0x00, 0x00, 0x00, 0xF3, 0x0F, 0x11, 0x91, 0xE4, 0x00, 0x00, 0x00,
                0xF3, 0x0F, 0x11, 0x99, 0xE8, 0x00, 0x00, 0x00, 0xC7, 0x81, 0xEC, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0xE9,
            };
            var b = (byte*)sdo;
            for (var i = 0; i < expect.Length; i++)
                if (b[i] != expect[i]) { Status = $"The game's SetDrawOffset isn't as expected (byte {i}; a patch?): off."; return false; }
            var target = sdo + 39 + *(int*)(b + 35);
            // ... and SetPosition calls the same function
            var sp = GameObject.Addresses.SetPosition.Value;
            var found = false;
            if (sp != 0)
                for (var i = 0; i < 64 && !found; i++)
                    if (((byte*)sp)[i] == 0xE8 && sp + i + 5 + *(int*)((byte*)sp + i + 1) == target) found = true;
            if (!found) { Status = "The game's draw position couldn't be confirmed (SetPosition doesn't call it; a patch?): off."; return false; }
            hook = interop.HookFromAddress<DrawPositionDelegate>(target, Detour);
            hook.Enable();
            Status = "Ready.";
            Plugin.Log.Information($"Lightwarden: steps: the game's draw position at +0x{(long)(target - (nint)System.Diagnostics.Process.GetCurrentProcess().MainModule!.BaseAddress):X} hooked.");
            return true;
        }
        catch (Exception ex)
        {
            hook?.Dispose();
            hook = null;
            Status = "Not available: " + ex.Message;
            Plugin.Log.Error(ex, "Lightwarden: steps: the hook couldn't be made; off.");
            return false;
        }
    }

    private void Fail(Exception ex)
    {
        if (Failed) return;
        Failed = true;
        active = false;
        Status = "Stopped after an error (see dalamud.log); off for this session.";
        Plugin.Log.Error(ex, "Lightwarden: steps: failed; off for this session.");
    }

    private static bool IsCharacterKind(GameObject* o)
    {
        var k = o->ObjectKind;
        return k == GameObjectKind.Pc || k == GameObjectKind.BattleNpc || k == GameObjectKind.EventNpc
            || k == GameObjectKind.Companion || k == GameObjectKind.Retainer;
    }

    // on its feet: not jumping (the game's own test), not mounted, riding, dead, crafting or gathering; the player not flying,
    // diving or swimming
    private bool Grounded(GameObject* o)
    {
        var c = (Character*)o;
        var m = c->Mode;
        if (!(m == CharacterModes.Normal || m == CharacterModes.EmoteLoop || m == CharacterModes.Carrying || m == CharacterModes.InPositionLoop
              || m == CharacterModes.AnimLock || m == CharacterModes.Performance)) return false;
        if (o == player && playerAloft) return false;
        return !c->IsJumping();
    }

    private void Detour(GameObject* o)
    {
        if (active && o != null && Environment.CurrentManagedThreadId == frameThread)
        {
            try { Before(o); }
            catch (Exception ex) { Fail(ex); }
        }
        hook!.Original(o);
    }

    // just before the game sets the draw position: a step since last time is taken out of the offset
    private void Before(GameObject* o)
    {
        if (!IsCharacterKind(o)) return;
        if (!others && o != player) return;
        var y = o->Position.Y;
        var x = o->Position.X;
        var z = o->Position.Z;
        if (!float.IsFinite(y) || !float.IsFinite(x) || !float.IsFinite(z)) return;
        var key = (nint)o;
        if (!states.TryGetValue(key, out var s) || s.EntityId != o->EntityId || s.Index != o->ObjectIndex)
        {
            if (iterating) return;
            if (s != null) states.Remove(key);   // (another character in the same slot: the old one's offset went with it)
            if (states.Count >= MaxStates) return;
            states[key] = new StepState(x, y, z, o->DrawOffset.Y) { EntityId = o->EntityId, Index = o->ObjectIndex };
            return;
        }
        s.TakeBase(o->DrawOffset.Y, frame);
        switch (s.Look(x, y, z, frameDt, maxStep, frame, out var dy))
        {
            case StepState.Change.Jump: s.Drop(); break;   // a teleport or a drop: at once
            case StepState.Change.Continuous: if (s.X != 0f) JumpsLetGo++; s.Drop(); break;   // a jump, fall or slope going on
            case StepState.Change.Candidate:
                // (1.207.2) a seat's raise the game has just cancelled in its own offset (StepState's header): nothing to take out.
                // (When the game cancels it only after this, TakeBase sees its write next time and ours goes.)
                if (s.GameCancels(dy, frame)) break;
                if (smooth && (smoothOthers || o == player) && Grounded(o))
                {
                    s.Step(dy, clock, frame, maxStep);
                    StepsTaken++;
                    if (MathF.Abs(dy) > Largest) Largest = MathF.Abs(dy);
                }
                break;
        }
        s.Remember(x, y, z);
        var w = s.ToWrite();
        if (w.HasValue) o->DrawOffset.Y = w.Value;   // (the draw position adds it: x and z turned by the facing, y as it is)
    }

    // our offset (or the game's own again) into DrawOffset.Y, and the draw position now (as SetDrawOffset does: standing still the
    // game doesn't redo it)
    private void Put(GameObject* o, StepState s)
    {
        var w = s.ToWrite();
        if (!w.HasValue) return;
        o->DrawOffset.Y = w.Value;
        hook!.Original(o);
    }

    /// <summary>(0.99.3) The state of a character followed (its offsets; the foot IK puts its drop there), or null.</summary>
    public StepState? StateOf(GameObject* o)
    {
        if (o == null || !states.TryGetValue((nint)o, out var s) || s.EntityId != o->EntityId || s.Index != o->ObjectIndex) return null;
        return s;
    }

    /// <summary>(0.99.3) The state of a character, made now if it has none yet (the foot IK's characters standing still: the game
    /// may not move them, so the hook never met them); null while off, full, or for a character this frame doesn't follow.</summary>
    public StepState? Ensure(GameObject* o)
    {
        if (!active || iterating || o == null || (!others && o != player)) return null;
        var s = StateOf(o);
        if (s != null) return s;
        if (states.Count >= MaxStates) return null;
        var p = o->Position;
        if (!float.IsFinite(p.X) || !float.IsFinite(p.Y) || !float.IsFinite(p.Z)) return null;
        states.Remove((nint)o);
        s = new StepState(p.X, p.Y, p.Z, o->DrawOffset.Y) { EntityId = o->EntityId, Index = o->ObjectIndex };
        states[(nint)o] = s;
        return s;
    }

    /// <summary>Once a frame, on the game's thread (the plugin's frame update). on: the smoothing or the foot IK wants the draw
    /// offsets; smoothOn: steps are taken out (smoothOthersToo: others' too); othersToo: others are followed at all.</summary>
    public void Frame(IGameInteropProvider interop, bool on, bool smoothOn, bool smoothOthersToo, bool othersToo, float settle, float largest, float dt, bool aloft)
    {
        frame++;
        frameThread = Environment.CurrentManagedThreadId;
        if (!float.IsFinite(dt) || dt <= 0f) dt = 1f / 60f;
        dt = MathF.Min(dt, 0.25f);
        frameDt = dt;
        clock += dt;
        if (!on || Failed || !EnsureHook(interop))
        {
            if (active || states.Count > 0) ReleaseAll();
            active = false;
            Smoothing = 0;
            return;
        }
        try
        {
            others = othersToo;
            smooth = smoothOn;
            smoothOthers = smoothOthersToo;
            omega = 4.74f / Math.Clamp(float.IsFinite(settle) ? settle : 0.15f, 0.05f, 0.5f);   // (1 + w t) e^(-w t) = 5 % at w t = 4.74
            maxStep = Math.Clamp(float.IsFinite(largest) ? largest : 0.7f, 0.2f, 1.2f);
            playerAloft = aloft;
            var mgr = GameObjectManager.Instance();
            if (mgr == null) { ReleaseAll(); return; }
            var objects = mgr->Objects.IndexSorted;
            player = objects.Length > 0 ? objects[0].Value : null;
            active = true;
            var n = 0;
            drop.Clear();
            iterating = true;
            foreach (var (key, s) in states)
            {
                // still the same character in its slot? (otherwise its memory may be gone: never touched again)
                var o = s.Index < objects.Length ? objects[s.Index].Value : null;
                if (o == null || (nint)o != key || o->EntityId != s.EntityId) { drop.Add(key); continue; }
                if (!others && o != player)
                {
                    if (s.Have) { s.Drop(); s.TakeBase(o->DrawOffset.Y, frame); Put(o, s); }
                    drop.Add(key);
                    continue;
                }
                s.TakeBase(o->DrawOffset.Y, frame);
                if (s.X != 0f && !(smooth && (smoothOthers || o == player))) s.Drop();   // (the smoothing off for it: the game's height)
                if (s.Advance(o->Position.Y, clock, frame, dt, omega, maxStep)) JumpsLetGo++;
                if (s.X != 0f || s.IkDrop != 0f || s.Have)
                {
                    Put(o, s);
                    if (s.X != 0f) n++;
                }
            }
            iterating = false;
            foreach (var k in drop) states.Remove(k);
            Smoothing = n;
        }
        catch (Exception ex) { iterating = false; Fail(ex); ReleaseAll(); }
    }

    /// <summary>Every offset back to the game's own, and forgotten (off, cutscenes, GPose, loading, unloading).</summary>
    public void ReleaseAll()
    {
        active = false;
        try
        {
            var mgr = GameObjectManager.Instance();
            if (mgr != null && hook != null)
            {
                var objects = mgr->Objects.IndexSorted;
                foreach (var (key, s) in states)
                {
                    if (!s.Have) continue;
                    var o = s.Index < objects.Length ? objects[s.Index].Value : null;
                    if (o == null || (nint)o != key || o->EntityId != s.EntityId) continue;
                    if (MathF.Abs(o->DrawOffset.Y - s.Written) <= 1e-4f) o->DrawOffset.Y = s.Base;   // (unless someone else changed it since)
                    hook.Original(o);
                }
            }
        }
        catch (Exception ex) { Plugin.Log.Error(ex, "Lightwarden: steps: putting the offsets back failed."); }
        states.Clear();
        Smoothing = 0;
    }


    public void Dispose()
    {
        ReleaseAll();
        hook?.Disable();
        hook?.Dispose();
        hook = null;
    }
}

