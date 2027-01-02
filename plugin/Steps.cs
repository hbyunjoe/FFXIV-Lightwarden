using System.Text;
using Dalamud.Hooking;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.FFXIV.Common.Component.BGCollision;
using GameObjectKind = FFXIVClientStructs.FFXIV.Client.Game.Object.ObjectKind;

namespace Lightwarden;

internal sealed unsafe class StepSmoother : IDisposable
{
    private delegate void DrawPositionDelegate(GameObject* obj);
    private Hook<DrawPositionDelegate>? hook;
    private bool tried;
    public string Status { get; private set; } = "Not started";
    public bool Failed { get; private set; }

    private bool active, others, smooth, smoothOthers;
    private float omega = 31.6f, maxStep = 0.7f;
    private int frameThread = -1;
    private bool iterating;
    private long frame;
    private float frameDt = 1f / 60f;
    private GameObject* player;
    private bool playerAloft;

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
            ReadOnlySpan<byte> expect = new byte[]
            {
                0xF3, 0x0F, 0x11, 0x89, 0xE0, 0x00, 0x00, 0x00, 0xF3, 0x0F, 0x11, 0x91, 0xE4, 0x00, 0x00, 0x00,
                0xF3, 0x0F, 0x11, 0x99, 0xE8, 0x00, 0x00, 0x00, 0xC7, 0x81, 0xEC, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0xE9,
            };
            var b = (byte*)sdo;
            for (var i = 0; i < expect.Length; i++)
                if (b[i] != expect[i]) { Status = $"The game's SetDrawOffset isn't as expected (byte {i}; a patch?): off."; return false; }
            var target = sdo + 39 + *(int*)(b + 35);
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
            if (s != null) states.Remove(key);
            if (states.Count >= MaxStates) return;
            states[key] = new StepState(x, y, z, o->DrawOffset.Y) { EntityId = o->EntityId, Index = o->ObjectIndex };
            return;
        }
        s.TakeBase(o->DrawOffset.Y, frame);
        switch (s.Look(x, y, z, frameDt, maxStep, frame, out var dy))
        {
            case StepState.Change.Jump: s.Drop(); break;
            case StepState.Change.Continuous: if (s.X != 0f) JumpsLetGo++; s.Drop(); break;
            case StepState.Change.Candidate:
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
        if (w.HasValue) o->DrawOffset.Y = w.Value;
    }

    private void Put(GameObject* o, StepState s)
    {
        var w = s.ToWrite();
        if (!w.HasValue) return;
        o->DrawOffset.Y = w.Value;
        hook!.Original(o);
    }

    /// <summary>The state of a character followed (its offsets; the foot IK puts its drop there), or null.</summary>
    public StepState? StateOf(GameObject* o)
    {
        if (o == null || !states.TryGetValue((nint)o, out var s) || s.EntityId != o->EntityId || s.Index != o->ObjectIndex) return null;
        return s;
    }

    /// <summary>The state of a character, made now if it has none yet (the foot IK's characters standing still: the game may not move them, so the hook never met them); null while off, full, or for a character this frame doesn't follow.</summary>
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

    /// <summary>Once a frame, on the game's thread (the plugin's frame update).</summary>
    public void Frame(IGameInteropProvider interop, bool on, bool smoothOn, bool smoothOthersToo, bool othersToo, float settle, float largest, float dt, bool aloft, bool sinkOn = false)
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
            omega = 4.74f / Math.Clamp(float.IsFinite(settle) ? settle : 0.15f, 0.05f, 0.5f);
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
                var o = s.Index < objects.Length ? objects[s.Index].Value : null;
                if (o == null || (nint)o != key || o->EntityId != s.EntityId) { drop.Add(key); continue; }
                if (!others && o != player)
                {
                    if (s.Have) { s.Drop(); s.TakeBase(o->DrawOffset.Y, frame); Put(o, s); }
                    drop.Add(key);
                    continue;
                }
                s.TakeBase(o->DrawOffset.Y, frame);
                if (s.X != 0f && !(smooth && (smoothOthers || o == player))) s.Drop();
                if (s.Advance(o->Position.Y, clock, frame, dt, omega, maxStep)) JumpsLetGo++;
                if (!sinkOn) s.SinkTo = 0f;
                s.EaseSink(dt);
                if (s.X != 0f || s.IkDrop != 0f || s.Sink != 0f || s.Have)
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

    /// <summary>(package 347) The ground under a character gives by so much (m, <= 0) from now on; eased in.</summary>
    public void Sink(GameObject* o, float to) { var s = Ensure(o); if (s != null) s.SinkTo = to; }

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
                    if (MathF.Abs(o->DrawOffset.Y - s.Written) <= 1e-4f) o->DrawOffset.Y = s.Base;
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
