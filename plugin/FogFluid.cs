using System.Globalization;
using System.Numerics;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using CharacterStruct = FFXIVClientStructs.FFXIV.Client.Game.Character.Character;
using GameObjectKind = FFXIVClientStructs.FFXIV.Client.Game.Object.ObjectKind;
using SceneObjectType = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.ObjectType;

namespace Lightwarden;

// (plugin 1.80 FM, add-on 1.80) "The mist moves round you (fluid)" (Sky & Fog tab, under "The weather's fog, mist and drift"): the
// add-on (fog_fluid.hpp) moves the air near the ground in a flat fluid simulation 48 m across round you, and the ground mist with it.
// Here, every frame update: the player (his mount's size while mounted) and the nearest characters as discs (where they stand, how
// fast they go, how wide they are, how high their feet are), sent with the settings under their own sequence (AtmosBridge
// .PublishFogFluid: 808-855 and the discs at 1920-2039). Their velocities are worked out here from frame to frame (smoothed over a few
// frames; a jump of more than 5 m is a teleport: no velocity). Paused in GPose (the game's time stands still there). A teleport of the
// player (more than 8 m in one frame) or a new zone is counted: the add-on starts the air from rest.
public sealed partial class Plugin
{
    internal const uint FogFluidAddonMinor = 180;
    internal const uint FogFluid2AddonMinor = 181;   // (plugin 1.81 FM) stage 2: the scenery, the banks, the fine ground fog
    private const float FogFluidReach = 26f;      // characters farther than this from you (x or z, m) aren't sent: the window is 48 m
    private const float FogFluidRadiusK = 0.6f;   // a disc's radius: the character's hitbox radius x this (a player's 0.5 m: 0.3 m)
    private const float FogFluidMountR = 1.0f;    // a mount's disc when its own hitbox radius isn't a sane size (m)
    private bool fogFluidBroken;
    private uint fogFluidResets, fogFluidZone = uint.MaxValue;
    private long fogFluidLastTs;
    private Vector3 fogFluidLastPlayer;
    private bool fogFluidHavePlayer;
    private readonly Dictionary<ulong, (Vector3 Pos, Vector2 Vel, long Frame)> fogFluidTrack = new();
    private readonly List<(float D2, AtmosBridge.FluidDisc Disc)> fogFluidCands = new();
    private long fogFluidFrameNo;
    private bool fogFluidFirst;   // (this frame: disc 0 is the player's own)

    internal bool FogFluidAsked => LwOn && config.Fog && config.FogWeather && config.FogFluid && AddonMinorNow >= FogFluidAddonMinor && !fogFluidBroken
        && IndoorKeep(0) > 0f;   // ((1.132) not where the weather's fog is left out: an inn room)

    // the frame update: the discs and the settings to the add-on (also while off: it then knows a 1.80 plugin runs, with the fluid off)
    private unsafe void FogFluidFrame()
    {
        var now = System.Diagnostics.Stopwatch.GetTimestamp();
        var dt = fogFluidLastTs == 0 ? 0f : (float)((now - fogFluidLastTs) / (double)System.Diagnostics.Stopwatch.Frequency);
        fogFluidLastTs = now;
        ++fogFluidFrameNo;
        var asked = FogFluidAsked;
        var discsOnly = !asked && DustAsked && !dustBroken;   // (1.89) the sand and snow's powder takes the characters from here too
        Span<AtmosBridge.FluidDisc> discs = stackalloc AtmosBridge.FluidDisc[AtmosBridge.FluidDiscMax];
        if (!asked && !discsOnly)
        {
            fogFluidTrack.Clear(); fogFluidHavePlayer = false;
            atmos.PublishFogFluid(false, false, false, false, false, 1f, 15f, 0f, Vector3.Zero, discs[..0], fogFluidResets);
            atmos.PublishFogFluid2(false, false, false, false, 2f, 1.5f, 0.6f, 1f);   // (1.81 FM)
            return;
        }
        var zone = ZoneNow;
        if (zone != fogFluidZone) { if (fogFluidZone != uint.MaxValue) fogFluidResets++; fogFluidZone = zone; fogFluidTrack.Clear(); fogFluidHavePlayer = false; }
        var n = 0;
        var havePlayer = false;
        fogFluidFirst = false;
        var anchor = Vector3.Zero;
        fogFluidCands.Clear();
        var mgr = GameObjectManager.Instance();
        if (mgr != null)
        {
            var objects = mgr->Objects.IndexSorted;
            var pl = objects.Length > 0 ? objects[0].Value : null;
            if (pl != null)
            {
                anchor = pl->Position;
                havePlayer = float.IsFinite(anchor.X) && float.IsFinite(anchor.Y) && float.IsFinite(anchor.Z);
            }
            // (plugin 1.121) the window's size (characters sent as much farther) and its edge's softness
            var fsz = float.IsFinite(config.FogFluidSize) ? Math.Clamp(config.FogFluidSize, 1f, 2f) : 1f;
            var fsoft = float.IsFinite(config.FogFluidEdgeSoft) ? Math.Clamp(config.FogFluidEdgeSoft, 0f, 1f) : 0f;
            atmos.FogFluidSizeWord = 0x80000000u | (uint)MathF.Round((fsz - 1f) * 100f) | (uint)MathF.Round(fsoft * 255f) << 8;
            if (havePlayer)
            {
                // a teleport: the air starts from rest (the add-on also watches for jumps; this catches the ones between its frames)
                if (fogFluidHavePlayer && Vector2.Distance(new Vector2(anchor.X, anchor.Z), new Vector2(fogFluidLastPlayer.X, fogFluidLastPlayer.Z)) > 8f) fogFluidResets++;
                fogFluidLastPlayer = anchor; fogFluidHavePlayer = true;
                for (var i = 0; i < objects.Length; i++)
                {
                    var go = objects[i].Value;
                    if (go == null) continue;
                    var draw = go->DrawObject;
                    if (draw == null) continue;
                    if (((int)go->RenderFlags & (int)VisibilityFlags.Model) != 0) continue;
                    if (draw->Object.GetObjectType() != SceneObjectType.CharacterBase) continue;
                    var k = go->ObjectKind;
                    if (i != 0 && k != GameObjectKind.Pc && k != GameObjectKind.EventNpc && k != GameObjectKind.Retainer && k != GameObjectKind.BattleNpc) continue;
                    var p = go->Position;
                    if (!float.IsFinite(p.X) || !float.IsFinite(p.Y) || !float.IsFinite(p.Z)) continue;
                    var dx = p.X - anchor.X; var dz = p.Z - anchor.Z;
                    if (i != 0 && (MathF.Abs(dx) > FogFluidReach * fsz || MathF.Abs(dz) > FogFluidReach * fsz || MathF.Abs(p.Y - anchor.Y) > 12f)) continue;
                    // its velocity from the last frame it was seen (smoothed: ~60 ms), none after a jump
                    var key = ((ulong)go->EntityId << 32) | (uint)i;
                    var vel = Vector2.Zero;
                    if (fogFluidTrack.TryGetValue(key, out var tr) && tr.Frame == fogFluidFrameNo - 1 && dt > 1e-4f)
                    {
                        var step = new Vector2(p.X - tr.Pos.X, p.Z - tr.Pos.Z);
                        var raw = step.Length() > 5f ? Vector2.Zero : step / dt;
                        vel = tr.Vel + (raw - tr.Vel) * (1f - MathF.Exp(-dt / 0.06f));
                        if (step.Length() > 5f) vel = Vector2.Zero;
                    }
                    fogFluidTrack[key] = (p, vel, fogFluidFrameNo);
                    // its size: its hitbox radius x FogFluidRadiusK; a mount's (while mounted) at least FogFluidMountR
                    var hr = go->HitboxRadius;
                    var r = float.IsFinite(hr) && hr > 0.1f ? Math.Clamp(hr * FogFluidRadiusK, 0.25f, 4f) : 0.3f;
                    if (k == GameObjectKind.Pc)
                    {
                        var mount = ((CharacterStruct*)go)->Mount.MountObject;
                        if (mount != null)
                        {
                            var mr = ((GameObject*)mount)->HitboxRadius;
                            r = MathF.Max(r, float.IsFinite(mr) && mr >= 0.8f && mr <= 3f ? mr : FogFluidMountR);
                        }
                    }
                    var d = new AtmosBridge.FluidDisc { X = p.X, Y = p.Y, Z = p.Z, Vx = vel.X, Vz = vel.Y, R = r };
                    if (i == 0) { discs[0] = d; n = 1; anchor = p; }
                    else fogFluidCands.Add((dx * dx + dz * dz, d));
                }
                // (his own disc first when his model is drawn; in a cutscene that hides him the window stays on his place and the others
                // still push it)
                fogFluidCands.Sort((a, b) => a.D2.CompareTo(b.D2));
                foreach (var c in fogFluidCands) { if (n >= AtmosBridge.FluidDiscMax) break; discs[n++] = c.Disc; }
                fogFluidFirst = n > 0 && discs[0].X == anchor.X && discs[0].Z == anchor.Z;
            }
            // forget what wasn't seen for a while
            if ((fogFluidFrameNo & 255) == 0)
            {
                List<ulong>? gone = null;
                foreach (var (key, v) in fogFluidTrack) if (fogFluidFrameNo - v.Frame > 120) (gone ??= new()).Add(key);
                if (gone != null) foreach (var key in gone) fogFluidTrack.Remove(key);
            }
        }
        atmos.PublishFogFluid(asked, asked && config.FogFluidView, state == "GPose", havePlayer, havePlayer && fogFluidFirst, config.FogFluidStrength, config.FogFluidClose,
            config.FogFluidCurl, anchor, discs[..(havePlayer ? n : 0)], fogFluidResets);
        // (1.81 FM) stage 2 (an add-on before 1.81 doesn't read these bytes)
        var two = asked && AddonMinorNow >= FogFluid2AddonMinor;
        var keepFine = IndoorKeep(1);   // (1.132) in an inn room: how much of the fine ground fog is kept
        atmos.PublishFogFluid2(two && config.FogFluidScenery, two && config.FogFluidBanks, two && config.FogFine && keepFine > 0f, config.FogFineCompare,
            config.FogFineDensity * keepFine, config.FogFineHeight, config.FogFineWisps, config.FogFineBright,
            config.FogFineHalf && AddonMinorNow >= FogFineHalfAddonMinor);   // (1.107)
    }

    /// <summary>(1.81 FM) The line about stage 2 under "The mist moves round you (fluid)".</summary>
    private static string FogFluid2StatusText(Plugin p, Configuration c, AtmosBridge a)
    {
        if (!c.Enabled || !c.Fog || !c.FogWeather || !c.FogFluid || !(c.FogFluidScenery || c.FogFluidBanks || c.FogFine)) return "";
        if (p.AddonMinorNow < FogFluid2AddonMinor) return $"Stage 2: needs the ReShade add-on 1.81 (this one is 1.{p.AddonMinorNow % 100:00}).";
        var st = a.FogFluid2Status;
        if ((st & 32u) != 0) return "Stage 2: its shaders failed (see ReShade.log, Lightwarden-Fog-errors.txt): stage 1 only.";
        if ((st & 64u) != 0) return "Stage 2: its textures (8 MB of video memory) couldn't be made: stage 1 only.";
        if ((st & 1u) == 0) return "Stage 2: not taken up yet (it runs with the mist's air).";
        var parts = new List<string>();
        if (c.FogFluidScenery) parts.Add((st & 2u) != 0 ? "learning the scenery from the screen" : (st & 8u) != 0
            ? "the scenery held as it was (the game's surface types not found this frame)" : "the scenery not looked at last frame");
        if (c.FogFluidBanks || (c.FogFine && c.FogFineWisps > 0f)) parts.Add((st & 16u) != 0 ? "the air carrying the banks and wisps" : "the air not stepped last frame");
        if (c.FogFine) parts.Add((st & 4u) != 0 ? "the fine ground fog drawn" : "the fine ground fog not drawn last frame (no ground mist now, or the fog not drawn)");
        var inv = CultureInfo.InvariantCulture;
        var gf = a.FogFluidGpuFine; var gs = a.FogFluidGpuScenery;
        var cost = gf >= 0f || gs >= 0f ? string.Format(inv, " On the graphics card: the scenery {0:0.000} ms, the fog's draw with the fine fog {1:0.000} ms (the whole draw).",
            Math.Max(gs, 0f), Math.Max(gf, 0f)) : "";
        return "Stage 2: " + string.Join("; ", parts) + "." + cost;
    }

    /// <summary>(1.80 FM) The line under "The mist moves round you (fluid)".</summary>
    private static string FogFluidStatusText(Plugin p, Configuration c, AtmosBridge a)
    {
        if (!c.Enabled || !c.Fog || !c.FogWeather || !c.FogFluid) return "";
        if (p.AddonMinorNow < FogFluidAddonMinor) return $"The mist's air: needs the ReShade add-on 1.80 (this one is 1.{p.AddonMinorNow % 100:00}).";
        if (p.fogFluidBroken) return "The mist's air: stopped after an error (see dalamud.log): the mist as before for this session.";
        var st = a.FogFluidStatus;
        if ((st & 1u) == 0) return "The mist's air: waiting for the add-on to take it up.";
        if ((st & 32u) != 0) return "The mist's air: its shaders failed (see ReShade.log, Lightwarden-Fog-errors.txt): the mist as before.";
        if ((st & 64u) != 0) return "The mist's air: its textures (10 MB of video memory) couldn't be made: the mist as before.";
        if ((st & 2u) == 0) return "The mist's air: not taken up yet.";
        var inv = CultureInfo.InvariantCulture;
        var steps = a.FogFluidSteps;
        string what;
        if ((st & 16u) != 0) what = "paused (GPose: the game's time stands still), the mist held as it is";
        else if ((st & 256u) != 0) what = "waiting for your position";
        else if ((st & 12u) == 0) what = "not drawn last frame (no ground mist now, or Lightwarden's fog not drawn)";
        else what = $"running, {steps & 0xFFu} step(s) last frame, {(steps >> 8) & 0xFFu} character(s) pushing it";
        if ((st & 128u) != 0) what += "; started from rest a moment ago (a teleport, a cut, a new zone)";
        var gs = a.FogFluidGpuSolve; var gm = a.FogFluidGpuMarch;
        var cost = gs >= 0f ? string.Format(inv, " On the graphics card: the air {0:0.000} ms, the fog's march that reads it {1:0.000} ms (the whole march).", gs, gm)
            : " (Turn on the GPU meter in Diagnostics to see its cost.)";
        return "The mist's air: " + what + "; 48 m round you in 9.4 cm cells." + cost;
    }
}
