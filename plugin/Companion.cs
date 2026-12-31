using System;
using System.IO.MemoryMappedFiles;
using System.Numerics;
using System.Threading;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Keys;
using Dalamud.IoC;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Common.Component.BGCollision;

namespace Lightwarden;

internal sealed unsafe class Companion : IDisposable
{
    public const string MappingName = "Local\\Lightwarden.Companion.v1";
    private const int Size = 4096, OutAt = 2048;
    private const uint Magic = 0x544D574Cu;
    public const int Kept = 8;

    public readonly record struct Frame(bool Want, uint Zone, Vector3 Player, float Facing, float Head, Vector3 Camera, float Dt, float Side, float Over, float Wander,
        bool Still);

    public Vector3 Place { get; private set; }
    public float Much { get; private set; }
    private Vector3 vel, went, stood;
    private float yaw, pitch, roll, flap, face, head;
    private double time;
    private bool there;
    private uint zone;
    private float blocked;
    private readonly Vector4[] places = new Vector4[Kept], cams = new Vector4[Kept];
    private uint count;
    public float WingsUp { get; private set; } = 0.5f;
    public float WingsLow { get; private set; } = -0.15f;
    /// <summary>The way it is turned.</summary>
    public (Vector3 Right, Vector3 Up, Vector3 Fwd) Turned
    {
        get
        {
            var q = Quaternion.CreateFromYawPitchRoll(yaw, pitch, roll);
            return (Vector3.Transform(-Vector3.UnitX, q), Vector3.Transform(Vector3.UnitY, q), Vector3.Transform(Vector3.UnitZ, q));
        }
    }

    private static float Turn(float from, float to, float k)
    {
        var d = MathF.IEEERemainder(to - from, MathF.Tau);
        return MathF.IEEERemainder(from + d * k, MathF.Tau);
    }

    /// <summary>Once a frame. hit.</summary>
    public void Step(in Frame f, Func<Vector3, Vector3, float, float>? hit = null)
    {
        var dt = float.IsFinite(f.Dt) ? Math.Clamp(f.Dt, 0f, 0.1f) : 0f;
        var ok = float.IsFinite(f.Player.LengthSquared()) && float.IsFinite(f.Facing) && float.IsFinite(f.Camera.LengthSquared());
        var want = f.Want && ok;
        Much += ((want ? 1f : 0f) - Much) * (1f - MathF.Exp(-dt * (want ? 4f : 7f)));
        if (!want && Much < 0.01f) { Much = 0f; there = false; return; }
        if (!ok) return;
        time += dt;
        var h = Math.Clamp(float.IsFinite(f.Head) ? f.Head : 1.5f, 0.4f, 6f);
        head = !there ? h : head + (h - head) * (1f - MathF.Exp(-dt * 3f));
        face = !there ? f.Facing : Turn(face, f.Facing, 1f - MathF.Exp(-dt * 1.8f));
        var top = f.Player + new Vector3(0f, head, 0f);
        Vector3 fwd = new(MathF.Sin(face), 0f, MathF.Cos(face)), right = new(-fwd.Z, 0f, fwd.X);
        var t = (float)(time % 3600.0);
        var w = f.Still ? 0f : Math.Clamp(f.Wander, 0f, 2f);
        var roam = new Vector3(0.20f * MathF.Sin(0.43f * t) + 0.08f * MathF.Sin(1.13f * t + 1f), 0.09f * MathF.Sin(0.9f * t) + 0.035f * MathF.Sin(2.3f * t + 2f),
            0.18f * MathF.Cos(0.37f * t + 2f)) * w;
        var fast = there && dt > 1e-4f && zone == f.Zone ? (f.Player - stood) / dt : default;
        stood = f.Player;
        if (fast.LengthSquared() > 60f * 60f) fast = default;
        went += (fast - went) * (1f - MathF.Exp(-dt * 5f));
        var home = top + right * f.Side + new Vector3(0f, f.Over, 0f) - fwd * 0.35f + roam + went * 0.2f;
        if (hit != null)
        {
            home = Room(top, home, 0.30f, hit);
            var clear = !there || Vector3.DistanceSquared(Room(top, Place, 0.05f, hit), Place) < 0.01f;
            blocked = clear ? 0f : blocked + dt;
            if (blocked > 0.35f) home = Room(top, top + new Vector3(0f, 0.35f, 0f), 0.15f, hit);
        }
        if (!there || zone != f.Zone || Vector3.DistanceSquared(Place, home) > 30f * 30f)
        {
            Place = home; vel = went = default; there = true; zone = f.Zone; Much = Math.Min(Much, 0.05f); count = 0; blocked = 0f; yaw = face; pitch = roll = 0f;
        }
        var n = Math.Max(1, (int)MathF.Ceiling(dt * 120f));
        var step = dt / n;
        var was = vel;
        for (var i = 0; i < n && step > 0f; i++)
        {
            var off = home - Place;
            var pull = 2.5f + 6f * Math.Clamp((off.Length() - 0.4f) / 2.2f, 0f, 1f) + (blocked > 0.35f ? 2f : 0f);
            vel += (off * (pull * pull) - vel * (2f * pull)) * step;
            Place += vel * step;
        }
        if (!float.IsFinite(Place.LengthSquared()) || !float.IsFinite(vel.LengthSquared())) { Place = home; vel = default; }
        var flat = new Vector2(vel.X, vel.Z);
        var go = flat.Length();
        var way = go > 0.6f ? MathF.Atan2(vel.X, vel.Z) : face + 0.5f * w * MathF.Sin(0.31f * t);
        yaw = Turn(yaw, way, 1f - MathF.Exp(-dt * (go > 0.6f ? 5f : 1.5f)));
        var side = new Vector3(-MathF.Cos(yaw), 0f, MathF.Sin(yaw));
        var bend = dt > 0f ? Vector3.Dot((vel - was) / dt, side) : 0f;
        pitch += (Math.Clamp(go / 8f, 0f, 1f) * 0.42f - pitch) * (1f - MathF.Exp(-dt * 4f));
        roll += (Math.Clamp(bend * 0.05f, -0.35f, 0.35f) - roll) * (1f - MathF.Exp(-dt * 4f));
        var busy = Math.Clamp(go / 6f + MathF.Max(vel.Y, 0f) * 0.35f, 0f, 1f);
        flap = (flap + dt * MathF.Tau * (0.85f + 1.55f * busy)) % MathF.Tau;
        var wide = 0.20f + 0.24f * busy;
        WingsUp = 0.50f + wide * MathF.Sin(flap);
        WingsLow = -0.16f + 0.8f * wide * MathF.Sin(flap - 0.7f);
        if (count == 0) for (var i = 0; i < Kept; i++) { places[i] = new Vector4(Place, 0f); cams[i] = new Vector4(f.Camera, 0f); }
        for (var i = Kept - 1; i > 0; i--) { places[i] = places[i - 1]; cams[i] = cams[i - 1]; }
        places[0] = new Vector4(Place, count & 0xFFFFFFu); cams[0] = new Vector4(f.Camera, 0f);
        count++;
    }
    private static Vector3 Room(Vector3 a, Vector3 b, float keep, Func<Vector3, Vector3, float, float> hit)
    {
        var d = b - a;
        var l = d.Length();
        if (!(l > 1e-3f)) return a;
        d /= l;
        var far = hit(a, d, l + keep);
        return far >= l + keep ? b : a + d * Math.Clamp(far - keep, 0f, l);
    }

    private MemoryMappedFile? file;
    private MemoryMappedViewAccessor? view;
    private byte* ptr;
    private bool failed, said;
    public string Error { get; private set; } = "";

    public readonly record struct Word(bool Body, bool Robe, bool Ring, bool People, bool Scenery, float Range, float Near, float Scale, float Bright, Vector3 Colour);

    /// <summary>Once a frame while there is one, and once after it went.</summary>
    public void Publish(in Word w)
    {
        var on = Much > 0f;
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
        *(uint*)(ptr + 12) = (on ? 1u : 0u) | (w.Body ? 2u : 0u) | (w.Robe ? 0u : 4u) | (w.Ring ? 0u : 8u) | (w.People ? 16u : 0u) | (w.Scenery ? 32u : 0u);
        *(ulong*)(ptr + 16) = (ulong)Environment.TickCount64;
        *(float*)(ptr + 24) = w.Range; *(float*)(ptr + 28) = w.Near;
        *(float*)(ptr + 32) = w.Scale; *(float*)(ptr + 36) = (float)(time % 3600.0); *(float*)(ptr + 40) = Much; *(float*)(ptr + 44) = w.Bright;
        *(Vector3*)(ptr + 48) = w.Colour; *(float*)(ptr + 60) = 1f;
        var (r, u, f) = Turned;
        *(Vector4*)(ptr + 64) = new Vector4(r, WingsUp); *(Vector4*)(ptr + 80) = new Vector4(u, WingsLow); *(Vector4*)(ptr + 96) = new Vector4(f, 0f);
        for (var i = 0; i < Kept; i++) { ((Vector4*)(ptr + 112))[i] = places[i]; ((Vector4*)(ptr + 240))[i] = cams[i]; }
        Thread.MemoryBarrier();
        Volatile.Write(ref *seqPtr, seq + 2);
    }
    /// <summary>What the add-on says.</summary>
    public uint Status(out uint frames)
    {
        frames = ptr == null ? 0u : Volatile.Read(ref *(uint*)(ptr + OutAt));
        return ptr == null ? 0u : *(uint*)(ptr + OutAt + 4);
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
        Much = 0f;
        if (ptr != null) Publish(default);
        Close();
    }
}

public sealed partial class Plugin
{
    internal const uint CompanionAddon = 30940;
    internal readonly Companion companion = new();
    private bool companionBroken;
    private long companionTs;
    private OwnLightSetting? mateLight;
    private float mateHead = 1.6f;
    private static readonly string[] MateWhen = { "Always", "After dark, and indoors" };
    private readonly bool[] mateKeyWas = new bool[2];

    private void MateKeys(Configuration c)
    {
        bool Pressed(int i, int key, int mods)
        {
            var down = key > 0 && Keys[(VirtualKey)key] && Keys[VirtualKey.CONTROL] == ((mods & 1) != 0) && Keys[VirtualKey.SHIFT] == ((mods & 2) != 0)
                && Keys[VirtualKey.MENU] == ((mods & 4) != 0);
            var now = down && !mateKeyWas[i];
            mateKeyWas[i] = down;
            return now;
        }
        var turn = Pressed(0, c.MateKeyOn, c.MateKeyOnMods);
        var next = Pressed(1, c.MateKeyWhen, c.MateKeyWhenMods);
        if (!turn && !next || !Client.IsLoggedIn) return;
        if (turn) c.Mate = !c.Mate;
        else if (!c.Mate) c.Mate = true;
        else c.MateWhen = (Math.Clamp(c.MateWhen, 0, MateWhen.Length - 1) + 1) % MateWhen.Length;
        MarkConfigChanged();
    }

    /// <summary>Whether it is called for here and now, by its own rule (not whether it is drawn yet).</summary>
    private bool MateWanted(Configuration c)
    {
        if (!c.Mate || !LwOn || companionBroken || !Client.IsLoggedIn || Client.IsPvP || Objects[0] == null) return false;
        if (Conditions[ConditionFlag.BetweenAreas] || Conditions[ConditionFlag.BetweenAreas51] || state is "Loading" or "Not logged in") return false;
        if (state == "Cutscene" && !c.MateScenes) return false;
        if (!c.MateMount && (Conditions[ConditionFlag.Mounted] || Conditions[ConditionFlag.RidingPillion])) return false;
        if (c.MateWhen != 1) return true;
        return !ovReadOk || !WeatherFx.OpenPlace(OvercastZoneUse(ovPlaceZone)) || ovHours < 5.75f || ovHours > 18.25f;
    }

    /// <summary>Whether scenery is to cast shadows from it by the add-on's own cube (without rays).</summary>
    internal bool MateShapes => config.Mate && config.MateScenery && companion.Much > 0f && AddonMinorNow >= CompanionAddon
        && (companion.Status(out _) & 0x100u) != 0u;

    private void MateFrame()
    {
        mateLight = null;
        if (companionBroken) return;
        try
        {
            var now = System.Diagnostics.Stopwatch.GetTimestamp();
            var dt = companionTs == 0 ? 0f : (float)((now - companionTs) / (double)System.Diagnostics.Stopwatch.Frequency);
            companionTs = now;
            var c = config;
            MateKeys(c);
            var want = MateWanted(c);
            if (!want && companion.Much <= 0f) { companion.Publish(default); return; }
            var me = Objects[0];
            var at = me?.Position ?? default;
            if (haveSnapshot && current.HasLens && state is not ("Cutscene" or "GPose"))
            {
                var h = current.CameraLookAt.Y - at.Y;
                if (h is > 0.4f and < 5f) mateHead = h;
            }
            var camera = haveSnapshot && current.HasLens ? current.CameraOrigin : at;
            companion.Step(new Companion.Frame(want && me != null, ovPlaceZone, at, me?.Rotation ?? 0f, mateHead, camera, dt, Lim(c.MateSide, -2f, 2f), Lim(c.MateOver, -1f, 2.5f),
                Lim(c.MateWander, 0f, 2f), state == "GPose"), BGCollisionModule.Addresses.RaycastMaterialFilter.Value == 0 ? null : MateHit);
            var size = Lim(c.MateSize, 0.1f, 1.5f);
            var col = Vector3.Clamp(new Vector3(Lim(c.MateR, 0f, 1f), Lim(c.MateG, 0f, 1f), Lim(c.MateB, 0f, 1f)), Vector3.Zero, Vector3.One);
            var top = MathF.Max(col.X, MathF.Max(col.Y, col.Z));
            col = top > 1e-3f ? col / top : Vector3.One;
            var range = Lim(c.MateRange, 2f, 40f) + 0.0137f;
            companion.Publish(new Companion.Word(c.MateBody, c.MateRobe, c.MateRing, c.MatePeople, c.MateScenery, range, 0.05f, size, Lim(c.MateGlow, 0f, 2f), col));
            if (companion.Much > 0.01f && AddonMinorNow >= CompanionAddon)
            {
                var heart = companion.Place + companion.Turned.Up * (0.10f * size);
                mateLight = new OwnLightSetting
                {
                    X = heart.X, Y = heart.Y, Z = heart.Z, R = col.X, G = col.Y, B = col.Z, Brightness = Lim(c.MateBright, 0f, 40f) * companion.Much, Range = range, Fading = 1,
                    Core = 1f, Shadows = c.MatePeople,
                };
            }
        }
        catch (Exception ex)
        {
            companionBroken = true; mateLight = null;
            Log.Error(ex, "Lightwarden: Forgiven Curiosity failed; off for this session.");
        }
    }
    private static float Lim(float x, float lo, float hi) => float.IsFinite(x) ? Math.Clamp(x, lo, hi) : lo;
    private static float MateHit(Vector3 from, Vector3 way, float length)
        => BGCollisionModule.RaycastMaterialFilter(from, way, out var h, length) && float.IsFinite(h.Distance) ? h.Distance : length;

    /// <summary>Its own page: Light &amp; Shadow > Forgiven Curiosity.</summary>
    private bool DrawMate(Configuration c)
    {
        var changed = false;
        Ui.Heading("Forgiven Curiosity##mate");
        changed |= Ui.Checkbox("Forgiven Curiosity, a companion that lights your way##mate", ref c.Mate);
        if (ImGui.IsItemHovered()) Ui.Tip("A small winged being floats beside you and carries a light. Only you see it. Not in PvP.\nCost: its light's, as any lamp's, and "
            + "about 0.05 ms for its body (a guess).");
        if (!c.Mate) return changed | DrawMateKeys(c);
        ImGui.Indent();
        if (AddonMinorNow < CompanionAddon) ImGui.TextDisabled(NeedsAddon);
        var when = Math.Clamp(c.MateWhen, 0, MateWhen.Length - 1);
        ImGui.SetNextItemWidth(220);
        if (Ui.Combo("When##mate", ref when, MateWhen)) { c.MateWhen = when; changed = true; }
        if (ImGui.IsItemHovered()) Ui.Tip("After dark: from 18:15 to 5:45 where there is a sky, and at any hour in dungeons, inns and houses.");
        changed |= Ui.Checkbox("In cutscenes too##mate", ref c.MateScenes);
        if (ImGui.IsItemHovered()) Ui.Tip("Off: it goes as a cutscene starts, and comes back after it.");
        changed |= Ui.Checkbox("While you ride a mount too##mate", ref c.MateMount);
        if (ImGui.IsItemHovered()) Ui.Tip("Off: it goes as you mount, and comes back when you are on foot again.");
        Ui.Heading("Its light##mate");
        var col = new Vector3(c.MateR, c.MateG, c.MateB);
        if (ImGui.ColorEdit3("Colour##mate", ref col, ImGuiColorEditFlags.NoInputs | ImGuiColorEditFlags.PickerHueWheel))
        {
            c.MateR = col.X; c.MateG = col.Y; c.MateB = col.Z; changed = true;
        }
        changed |= Ui.SliderFloat("Brightness##mate", ref c.MateBright, 0f, 40f, "%.1f");
        if (ImGui.IsItemHovered()) Ui.Tip("In the same measure as your own lights.");
        changed |= Ui.SliderFloat("Reach##mate", ref c.MateRange, 2f, 40f, "%.0f m");
        if (ImGui.IsItemHovered()) Ui.Tip("How far its light goes.\nCost: a longer reach lights more of the picture.");
        changed |= Ui.Checkbox("Characters cast shadows from it##mate", ref c.MatePeople);
        if (ImGui.IsItemHovered()) Ui.Tip("You too, since it is so near.\nCost: as any lamp with characters' shadows.");
        changed |= Ui.Checkbox("Scenery casts shadows from it##mate", ref c.MateScenery);
        if (ImGui.IsItemHovered()) Ui.Tip("With path tracing, by its rays. Without it, by a shadow map of its own that is drawn again as it moves; needs \"Soft lamp "
            + "shadows\" (Lamp shadows page).\nCost: none with path tracing; without it 0.3 to 1 ms in a crowded place while it moves (a guess).");
        Ui.Heading("Its body##mate");
        changed |= Ui.Checkbox("Its body is seen##mate", ref c.MateBody);
        if (ImGui.IsItemHovered()) Ui.Tip("Off: its light alone. Its body is drawn with \"Lightwarden's fog: haze, mist and light shafts\" (Fog tab): with that off, only its light is "
            + "there.");
        if (c.MateBody)
        {
            changed |= Ui.SliderFloat("Size##mate", ref c.MateSize, 0.1f, 1.5f, "%.2f m");
            if (ImGui.IsItemHovered()) Ui.Tip("From its heart to the tip of a wing.");
            changed |= Ui.SliderFloat("Glow##mate", ref c.MateGlow, 0f, 2f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("How bright its body is. Its light on the world has its own slider.");
            changed |= Ui.Checkbox("Its ring##mate", ref c.MateRing);
            ImGui.SameLine();
            changed |= Ui.Checkbox("Its robe##mate", ref c.MateRobe);
        }
        Ui.Heading("Where it keeps to##mate");
        changed |= Ui.SliderFloat("To your right##mate", ref c.MateSide, -2f, 2f, "%.2f m");
        if (ImGui.IsItemHovered()) Ui.Tip("Under 0: to your left.");
        changed |= Ui.SliderFloat("Over your head##mate", ref c.MateOver, -1f, 2.5f, "%.2f m");
        changed |= Ui.SliderFloat("How much it wanders##mate", ref c.MateWander, 0f, 2f, "%.2f");
        if (ImGui.IsItemHovered()) Ui.Tip("0: it stays at its place. In GPose it hovers on the spot.");
        ImGui.TextDisabled(MateText());
        ImGui.Unindent();
        return changed | DrawMateKeys(c);
    }
    private static bool DrawMateKeys(Configuration c)
    {
        Ui.Heading("Its keys##mate");
        var changed = KeyRow("On and off##matekey", ref c.MateKeyOn, ref c.MateKeyOnMods, "Ticks and unticks it. Works with this window "
            + "closed, and says on the screen what it did. Keys pressed while typing in the chat count too, so a modifier is wise.");
        changed |= KeyRow("The next \"When\"##matekey", ref c.MateKeyWhen, ref c.MateKeyWhenMods, "Goes through the choices of \"When\", one a "
            + "press. While it is off, the first press brings it back.");
        return changed;
    }
    private string MateText()
    {
        if (companionBroken) return "Stopped for this session: see the log (/xllog), and " + ReportThis + ".";
        if (companion.Error.Length > 0) return "The memory shared with the add-on couldn't be made: " + companion.Error;
        if (companion.Much <= 0f) return "Not here now.";
        var st = companion.Status(out _);
        var s = ownLights.Broken ? "Its light stopped after an error (see the Dalamud log)" : !ownLights.HasMate ? "Its light is made once the place has settled" : "Here, with its light";
        if ((st & 2u) != 0u) s += "; the add-on couldn't make its body (ReShade.log)";
        var cube = st >> 8;
        if (config.MateScenery && (cube & 1u) != 0u)
            s += (cube & 4u) != 0u ? "; no memory for its shadow map" : (cube & 2u) != 0u ? $"; {cube >> 4} parts of the scenery can cast its shadows" : "; the shapes round you aren't read yet";
        return s + ".";
    }
}
