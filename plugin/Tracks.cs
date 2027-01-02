using System.Diagnostics;
using System.IO.MemoryMappedFiles;
using System.Numerics;
using System.Runtime.InteropServices;
using Dalamud.Bindings.ImGui;
using Dalamud.Hooking;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;
using SceneObjectType = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.ObjectType;

namespace Lightwarden;

internal sealed unsafe class StepHook : IDisposable
{
    internal struct Took { public nint Who; public Vector3 At; public uint Ground; public bool Print; public long Tick; }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate nint StepDelegate(nint who, nint bone, nint foot, float* at, nint wet, nint ground, nint noLook, nint noPrint, nint noVfx);

    private readonly Hook<StepDelegate>? hook;
    private readonly object gate = new();
    private readonly Took[] took = new Took[128];
    private int count;
    private bool enabled;
    private volatile bool listen, everywhere, ours;
    public long Calls;
    public string Status { get; private set; } = "";
    public bool Installed => hook != null;

    public const uint Sand = 3, Powder = 9, Snow = 11;
    public static bool Loose(uint ground) => ground is Sand or Powder or Snow;

    public StepHook(IGameInteropProvider interop, GameSelfTest selfTest)
    {
        if (!selfTest.Ok(GameFeature.Footsteps)) { Status = selfTest.Off(GameFeature.Footsteps); return; }
        try
        {
            var at = selfTest.Live("feet.step");
            if (at == 0) throw new InvalidOperationException("the game's footsteps weren't found.");
            hook = interop.HookFromAddress<StepDelegate>(at, Detour);
            Status = "Ready";
        }
        catch (Exception ex) { hook?.Dispose(); hook = null; Status = "Not installed: " + ex.Message; }
    }

    /// <summary>Every frame: whether to listen at all; whether steps on other ground count too (our own snow lies on it); whether the game's flat prints on snow and sand stay out.</summary>
    public void Set(bool on, bool anyGround, bool instead)
    {
        everywhere = anyGround; ours = on && instead; listen = on;
        if (hook == null || on == enabled) return;
        if (on) hook.Enable(); else { hook.Disable(); lock (gate) count = 0; }
        enabled = on;
    }

    /// <summary>The steps since the last call.</summary>
    public void Take(List<Took> into)
    {
        into.Clear();
        lock (gate) { for (var i = 0; i < count; i++) into.Add(took[i]); count = 0; }
    }

    private nint Detour(nint who, nint bone, nint foot, float* at, nint wet, nint ground, nint noLook, nint noPrint, nint noVfx)
    {
        try
        {
            if (listen)
            {
                var g = (uint)ground;
                var loose = Loose(g);
                Calls++;
                if (who != 0 && at != null)
                {
                    var t = new Took { Who = who, At = new Vector3(at[0], at[1], at[2]), Ground = g, Print = (byte)noPrint == 0, Tick = Environment.TickCount64 };
                    lock (gate) if (count < took.Length) took[count++] = t;
                }
                if (loose && ours) noPrint = 1;
            }
        }
        catch {   }
        return hook!.Original(who, bone, foot, at, wet, ground, noLook, noPrint, noVfx);
    }

    public void Dispose()
    {
        listen = false; ours = false;
        try { hook?.Disable(); } catch { }
        hook?.Dispose();
    }
}

internal sealed unsafe class TracksPage : IDisposable
{
    public const string MappingName = "Local\\Lightwarden.Tracks.v1";
    private const int Size = 4096, StepsAt = 64, OutAt = 3584;
    private const uint Magic = 0x4B54574Cu;
    public const int Steps = 64;

    [StructLayout(LayoutKind.Sequential)]
    internal struct Step { public Vector3 At; public float Yaw, Length, Side, Depth, Hard, Kind, Id, Round, Pad; }

    private MemoryMappedFile? file;
    private MemoryMappedViewAccessor? view;
    private byte* ptr;
    private bool failed, said;
    private uint head;
    public string Error { get; private set; } = "";

    public void Publish(bool on, bool show, float life, Vector3 player, uint zone, List<Step> steps)
    {
        if (!on && !said || failed) return;
        if (ptr == null)
        {
            try
            {
                file = MemoryMappedFile.CreateOrOpen(MappingName, Size, MemoryMappedFileAccess.ReadWrite);
                view = file.CreateViewAccessor(0, Size, MemoryMappedFileAccess.ReadWrite);
                byte* p = null;
                view.SafeMemoryMappedViewHandle.AcquirePointer(ref p);
                ptr = p;
                head = *(uint*)(ptr + 48);
            }
            catch (Exception ex) { failed = true; Error = ex.Message; Close(); return; }
        }
        said = on;
        var seqPtr = (uint*)(ptr + 8);
        var seq = Volatile.Read(ref *seqPtr);
        if ((seq & 1u) != 0) seq++;
        Volatile.Write(ref *seqPtr, seq + 1);
        Thread.MemoryBarrier();
        *(uint*)ptr = Magic; *(uint*)(ptr + 4) = 1u;
        *(uint*)(ptr + 12) = (on ? 1u : 0u) | (show ? 2u : 0u);
        *(ulong*)(ptr + 16) = (ulong)Environment.TickCount64;
        *(float*)(ptr + 24) = life; *(float*)(ptr + 28) = 0f;
        *(Vector3*)(ptr + 32) = player; *(uint*)(ptr + 44) = zone;
        if (on) foreach (var s in steps) { ((Step*)(ptr + StepsAt))[head & (Steps - 1)] = s; head++; }
        *(uint*)(ptr + 48) = head;
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }
    /// <summary>What the add-on says.</summary>
    public uint Status(out uint live, out uint drawn, out uint why)
    {
        live = drawn = why = 0u;
        if (ptr == null) return 0u;
        live = *(uint*)(ptr + OutAt + 4); drawn = *(uint*)(ptr + OutAt + 8); why = *(uint*)(ptr + OutAt + 12);
        return *(uint*)(ptr + OutAt);
    }
    private void Close()
    {
        if (ptr != null) { try { view?.SafeMemoryMappedViewHandle.ReleasePointer(); } catch { } }
        ptr = null;
        try { view?.Dispose(); } catch { }
        try { file?.Dispose(); } catch { }
        view = null; file = null;
    }
    public void Dispose()
    {
        if (ptr != null) Publish(false, false, 60f, default, 0u, new List<Step>());
        Close();
    }
}

public sealed partial class Plugin
{
    internal const uint TracksAddon = 40117;
    private StepHook? stepHook;
    private readonly TracksPage tracksPage = new();
    private readonly List<StepHook.Took> tracksTook = new();
    private readonly List<TracksPage.Step> tracksNew = new();
    private readonly Dictionary<nint, (Vector3 At, long Tick)> tracksLast = new();
    private bool tracksBroken, tracksView;
    private uint tracksMine = uint.MaxValue;
    private uint tracksCount;
    private const float TracksReach = 30f;

    private bool TracksOn => LwOn && config.Footprints && !tracksBroken && AddonMinorNow >= TracksAddon && (stepHook?.Installed ?? false);

    private unsafe void TracksFrame()
    {
        var on = TracksOn && Client.IsLoggedIn && state != "Loading";
        var lies = config.Snow && config.FootprintsSettled ? snowLevel * config.SnowStrength : 0f;
        var st = tracksPage.Status(out _, out _, out _);
        stepHook?.Set(on, lies > 0.08f, (st & 3u) == 3u);
        tracksNew.Clear();
        var player = Vector3.Zero;
        if (on)
        {
            var mgr = GameObjectManager.Instance();
            var objects = mgr == null ? default : mgr->Objects.IndexSorted;
            var me = objects.Length > 0 ? objects[0].Value : null;
            if (me != null) player = me->Position;
            if (me == null || !Ok(player)) on = false;
            else
            {
                stepHook!.Take(tracksTook);
                var now = Environment.TickCount64;
                foreach (var t in tracksTook)
                {
                    GameObject* go = null;
                    for (var i = 0; i < objects.Length && go == null; i++) if ((nint)objects[i].Value == t.Who) go = objects[i].Value;
                    if (go == null || go->DrawObject == null || !Ok(t.At) || tracksNew.Count >= TracksPage.Steps) continue;
                    if (go == me) tracksMine = t.Ground;
                    if (now - t.Tick > 1000) continue;
                    steps.Sink(go, StepHook.Loose(t.Ground) && (t.Ground != StepHook.Sand || lies <= 0.35f) ? -0.68f * TracksDepth(t.Ground) : 0f);
                    if (!t.Print) continue;
                    var water = t.Ground is 12 or 13 or 19;
                    var kind = StepHook.Loose(t.Ground) ? t.Ground == StepHook.Sand ? 1f : 0f : -1f;
                    if (kind > 0.5f && lies > 0.35f) kind = -1f;
                    if (kind < -0.5f && (lies <= 0.08f || water)) continue;
                    if (MathF.Abs(t.At.X - player.X) > TracksReach || MathF.Abs(t.At.Z - player.Z) > TracksReach || MathF.Abs(t.At.Y - player.Y) > 20f) continue;
                    var hard = 0f;
                    if (tracksLast.TryGetValue(t.Who, out var b) && t.Tick - b.Tick is > 60 and < 900)
                        hard = Math.Clamp((new Vector2(t.At.X - b.At.X, t.At.Z - b.At.Z).Length() / ((t.Tick - b.Tick) * 0.001f) - 3f) / 2.5f, 0f, 1f);
                    tracksLast[t.Who] = (t.At, t.Tick);
                    var s = new TracksPage.Step { Kind = kind, Hard = hard, Id = (tracksCount++ * 7 + 3) % 509 };
                    if (!FootPlace(go, t.At, ref s)) continue;
                    s.Depth = kind < -0.5f ? (0.012f + 0.010f * Math.Clamp(lies, 0f, 1f)) * Math.Clamp(config.FootprintDepth, 0.3f, 2f) : TracksDepth(t.Ground);
                    s.Depth = Math.Clamp(s.Depth * Math.Clamp(MathF.Sqrt(s.Length / 0.28f), 0.7f, 1.6f), 0.004f, 0.12f);
                    tracksNew.Add(s);
                }
                if (tracksLast.Count > 400) tracksLast.Clear();
            }
        }
        else tracksTook.Clear();
        var life = Math.Clamp(config.FootprintMinutes, 0.5f, 30f) * 60f / 2.3f * (snowing ? 0.4f : 1f);
        if (state == "GPose") life = 86400f;
        tracksPage.Publish(on, tracksView, life, player, ZoneNow, tracksNew);

        static bool Ok(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
    }

    private float TracksDepth(uint ground) => (ground == StepHook.Sand ? 0.030f : ground == StepHook.Powder ? 0.050f : 0.040f) * Math.Clamp(config.FootprintDepth, 0.3f, 2f);

    private unsafe bool FootPlace(GameObject* go, Vector3 at, ref TracksPage.Step s)
    {
        var root = go->Position;
        var ob = &go->DrawObject->Object;
        if (ob->GetObjectType() == SceneObjectType.CharacterBase && ((CharacterBase*)go->DrawObject)->GetModelType() == CharacterBase.ModelType.Human
            && Gm(GameFeature.Characters) && FeetOf((CharacterBase*)go->DrawObject, out var al, out var tl, out var ar, out var tr))
        {
            var left = Flat((al + tl) * 0.5f - at) < Flat((ar + tr) * 0.5f - at);
            var ankle = left ? al : ar; var toe = left ? tl : tr;
            var way = new Vector2(toe.X - ankle.X, toe.Z - ankle.Z);
            var l = Vector3.Distance(ankle, toe);
            if (!(l > 0.02f && l < 0.6f)) return false;
            s.Yaw = way.Length() > 0.35f * l ? MathF.Atan2(way.X, way.Y) : go->Rotation;
            s.Length = Math.Clamp(2.3f * l, 0.12f, 0.60f);
            s.Side = left ? 1f : -1f;
            var mid = ankle + (toe - ankle) * 0.55f;
            var low = toe.Y - 0.085f * s.Length - (steps.StateOf(go)?.SinkIn ?? 0f);
            s.At = new Vector3(mid.X, MathF.Abs(low - root.Y) < 0.05f ? root.Y : Math.Clamp(low, root.Y - 0.5f, root.Y + 0.5f), mid.Z);
            return true;
        }
        s.Yaw = go->Rotation; s.Round = 1f; s.Side = 1f;
        s.Length = Math.Clamp(go->HitboxRadius * 0.32f, 0.12f, 0.9f);
        s.At = new Vector3(at.X, MathF.Abs(at.Y - root.Y) < 0.5f ? at.Y : root.Y, at.Z);
        return true;

        static float Flat(Vector3 v) => v.X * v.X + v.Z * v.Z;
    }

    private static readonly string[] TracksGround = { "nothing it names", "dirt", "grass", "sand", "stone", "wood", "metal", "gravel", "leaves", "powder snow", "carpet", "snow", "water", "water", "soil", "soil", "soil",
        "soil", "soil", "water", "grass", "metal" };
    private string TracksStatusText()
    {
        if (tracksBroken) return "Footprints: they failed (see the log).";
        if (AddonMinorNow < TracksAddon) return NeedsAddon;
        if (stepHook is not { Installed: true }) return "Footprints: " + (stepHook?.Status ?? "not there") ;
        var st = tracksPage.Status(out var live, out _, out _);
        if ((st & 12u) != 0) return "Footprints: the add-on couldn't make what they need (see ReShade.log).";
        var last = tracksMine == uint.MaxValue ? "no step of yours yet" : "your last step: on " + (tracksMine < TracksGround.Length ? TracksGround[tracksMine] : "ground it has no name for");
        return $"Now: {live} round you; {last}.";
    }

    private static bool DrawTracks(Plugin p, Configuration c)
    {
        var changed = false;
        Ui.Heading("Footprints");
        changed |= Ui.Checkbox("Footprints in snow and sand##tracks", ref c.Footprints);
        if (ImGui.IsItemHovered()) Ui.Tip("Feet press into snow and sand, and whoever walks there sinks in by a few centimetres. Snow breaks at the edge and is scuffed where the toes "
            + "leave; sand runs back in, a vague hollow. Mounts and beasts leave trodden places, no two alike. The game's own flat prints there stay out meanwhile.\nCost: none without prints in view, light with them (an estimate).");
        if (!c.Footprints) return changed;
        ImGui.Indent();
        ImGui.PushTextWrapPos(0f);
        Ui.TextDisabled(p.TracksStatusText());
        ImGui.PopTextWrapPos();
        ImGui.SetNextItemWidth(220);
        changed |= Ui.SliderFloat("How deep##tracks", ref c.FootprintDepth, 0.3f, 2f, "%.2f");
        if (ImGui.IsItemHovered()) Ui.Tip("1: about 4 cm in snow, 5 in powder, 3 in sand.");
        ImGui.SetNextItemWidth(220);
        changed |= Ui.SliderFloat("They last (minutes)##tracks", ref c.FootprintMinutes, 0.5f, 30f, "%.1f");
        if (ImGui.IsItemHovered()) Ui.Tip("How long until a print has filled in. Falling snow fills it more than twice as fast. They are kept about 38 m round you.");
        changed |= Ui.Checkbox("In the snow that settles too##tracks", ref c.FootprintsSettled);
        if (ImGui.IsItemHovered()) Ui.Tip("Shallow prints where \"Snow settles\" lays snow on a street or a field.");
        if (ShowRefinements)
        {
            Ui.Checkbox("Show where they press in (not saved)##tracks", ref p.tracksView);
            if (ImGui.IsItemHovered()) Ui.Tip("A test view: ground that a track has changed is tinted green.");
        }
        if (Ui.SmallButton("Reset##tracks")) { c.FootprintDepth = Defaults.FootprintDepth; c.FootprintMinutes = Defaults.FootprintMinutes; c.FootprintsSettled = Defaults.FootprintsSettled; changed = true; }
        ImGui.Unindent();
        return changed;
    }
}
