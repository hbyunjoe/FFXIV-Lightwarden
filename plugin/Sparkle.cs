using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using CharacterBase = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.CharacterBase;
using CharacterStruct = FFXIVClientStructs.FFXIV.Client.Game.Character.Character;
using GameObjectKind = FFXIVClientStructs.FFXIV.Client.Game.Object.ObjectKind;
using SceneObjectType = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.ObjectType;

namespace Lightwarden;

// (plugin 1.82 SS, add-on 1.82) Two options from his list of Nov 18:
// - "Sparkle on snow and sand" (Water & Surfaces tab, under "Snow on surfaces"): the add-on (sparkle.hpp, Lightwarden-Sparkle.hlsl) adds glints
//   fixed in the world on Lightwarden's snow and on the scenery textures he marks in the hex tiling's picker (its second mark, "sparkles";
//   the same picker, opened from here, the add-on keeps the marks with the picks). Nothing changes while the camera and the sun are still.
// - "Steps ripple the puddles" (under "Wet surfaces in rain"): every frame update the player's and the nearest characters' feet (their
//   bones, read as capsule shadows reads them: no hook) go through StepRule (StepRipples.cs); each foot that comes down is a step, and the
//   last seven (the player's first) go to the add-on, which rings the puddles there (the wet pass's LW_SS build).
// Both go out every frame update (also while off: the add-on then knows a 1.81 plugin runs, with them off): AtmosBridge.PublishSparkle.
public sealed partial class Plugin
{
    internal const uint SparkleAddonMinor = 182;
    internal const uint SparkleTagAddonMinor = 291;   // (1.199) "Marks without a second draw": the add-on 1.191
    private const float StepsReach = 15f;     // characters farther than this from you (x or z, m) aren't followed
    private const int StepsOthers = 5;        // ... nor more than this many besides you (the nearest)
    private const double StepsKeep = 1.5;     // s: a step is sent this long after its foot came down (the add-on's rings last 1.4 s)
    private bool sparkleBroken;
    internal bool sparkleView;                // "Show where it can sparkle" (not saved)
    private long sparkleLastTs;
    private long stepsFrameNo;
    private sealed class StepChara { public readonly StepFoot L = new(), R = new(); public Vector3 Root; public bool HaveRoot; public long Frame; }
    private readonly Dictionary<ulong, StepChara> stepCharas = new();
    private readonly List<(double Time, bool Player, AtmosBridge.StepSent S)> stepRecent = new();
    private readonly List<(float D2, int Index)> stepCands = new();
    private readonly Dictionary<nint, (int Count, int[] Index, nint[] Name)> stepBones = new();
    // (1.92) "Splash in puddles" (StepSplash.cs): the game's shallow-water step at your foot where it comes down in a puddle
    private readonly StepSplash stepSplash = new();
    private float stepSplashLastPuddle = float.NaN;   // how much puddle was under your last step (0..1)
    private static readonly string[] StepBoneNames = { "j_asi_d_l", "j_asi_e_l", "j_asi_d_r", "j_asi_e_r" };   // the ankles and toes
    internal uint StepsSentLast { get; private set; }

    internal bool SparkleAsked => LwOn && config.Sparkle && AddonMinorNow >= SparkleAddonMinor && !sparkleBroken;
    internal bool StepsAsked => LwOn && config.Wet && config.StepRipples && AddonMinorNow >= SparkleAddonMinor && !sparkleBroken && Gm(GameFeature.Characters);

    // the frame update: the settings and the steps to the add-on
    private unsafe void SparkleFrame()
    {
        var ts = Stopwatch.GetTimestamp();
        var dt = sparkleLastTs == 0 ? 0f : (float)((ts - sparkleLastTs) / (double)Stopwatch.Frequency);
        sparkleLastTs = ts;
        var now = ts / (double)Stopwatch.Frequency;
        ++stepsFrameNo;
        var player = Vector3.Zero;
        var havePlayer = false;
        Span<AtmosBridge.StepSent> list = stackalloc AtmosBridge.StepSent[AtmosBridge.StepsMax];
        var n = 0;
        var steps = StepsAsked && state != "GPose";
        if (steps)
        {
            var mgr = GameObjectManager.Instance();
            if (mgr != null)
            {
                var objects = mgr->Objects.IndexSorted;
                var pl = objects.Length > 0 ? objects[0].Value : null;
                if (pl != null)
                {
                    player = pl->Position;
                    havePlayer = float.IsFinite(player.X) && float.IsFinite(player.Y) && float.IsFinite(player.Z);
                }
                if (havePlayer)
                {
                    // you and the nearest characters on foot within reach
                    stepCands.Clear();
                    for (var i = 0; i < objects.Length; i++)
                    {
                        var go = objects[i].Value;
                        if (go == null || go->DrawObject == null) continue;
                        if (((int)go->RenderFlags & (int)VisibilityFlags.Model) != 0) continue;
                        if (go->DrawObject->Object.GetObjectType() != SceneObjectType.CharacterBase) continue;
                        var k = go->ObjectKind;
                        if (i != 0 && k != GameObjectKind.Pc && k != GameObjectKind.EventNpc && k != GameObjectKind.Retainer && k != GameObjectKind.BattleNpc) continue;
                        if (k == GameObjectKind.Pc && ((CharacterStruct*)go)->Mount.MountObject != null) continue;   // (riding: no steps)
                        var p = go->Position;
                        if (!float.IsFinite(p.X) || !float.IsFinite(p.Y) || !float.IsFinite(p.Z)) continue;
                        var dx = p.X - player.X; var dz = p.Z - player.Z;
                        if (i != 0 && (MathF.Abs(dx) > StepsReach || MathF.Abs(dz) > StepsReach || MathF.Abs(p.Y - player.Y) > 6f)) continue;
                        stepCands.Add((i == 0 ? -1f : dx * dx + dz * dz, i));
                    }
                    stepCands.Sort((a, b) => a.D2.CompareTo(b.D2));
                    var taken = 0;
                    foreach (var (_, i) in stepCands)
                    {
                        if (taken > StepsOthers) break;
                        var go = objects[i].Value;
                        var chara = (CharacterBase*)go->DrawObject;
                        if (chara->GetModelType() != CharacterBase.ModelType.Human) continue;
                        if (!FeetOf(chara, out var al, out var tl, out var ar, out var tr)) continue;
                        taken++;
                        var key = ((ulong)go->EntityId << 32) | (uint)i;
                        if (!stepCharas.TryGetValue(key, out var sc)) stepCharas[key] = sc = new StepChara();
                        var root = go->Position;
                        var body = sc.HaveRoot && sc.Frame == stepsFrameNo - 1 && dt > 1e-4f
                            ? new Vector2(root.X - sc.Root.X, root.Z - sc.Root.Z).Length() / dt : 0f;
                        if (sc.Frame != stepsFrameNo - 1) { sc.L.Reset(); sc.R.Reset(); }
                        sc.Root = root; sc.HaveRoot = true; sc.Frame = stepsFrameNo;
                        for (var f = 0; f < 2; f++)
                        {
                            var ankle = f == 0 ? al : ar; var toe = f == 0 ? tl : tr;
                            var low = ankle.Y < toe.Y ? ankle : toe;   // (the lower of the heel and the toe: the foot's height)
                            if (!StepRule.Step(f == 0 ? sc.L : sc.R, low, root.Y, body, dt, now, out var weight)) continue;
                            var at = (ankle + toe) * 0.5f;
                            stepRecent.Add((now, i == 0, new AtmosBridge.StepSent { X = at.X, Y = root.Y, Z = at.Z, Weight = weight, TickMs = Environment.TickCount64 }));
                            if (i == 0 && config.StepSplash && go->ObjectKind == GameObjectKind.Pc) SplashAt(go, at, root.Y, body, now);   // (1.92)
                        }
                    }
                }
            }
            // the steps still ringing: yours first, then the newest
            stepRecent.RemoveAll(e => now - e.Time > StepsKeep || now < e.Time);
            if (stepRecent.Count > 64) stepRecent.RemoveRange(0, stepRecent.Count - 64);
            foreach (var e in stepRecent.OrderByDescending(e => e.Player).ThenByDescending(e => e.Time))
            {
                if (n >= AtmosBridge.StepsMax) break;
                if (MathF.Abs(e.S.X - player.X) > 320f || MathF.Abs(e.S.Z - player.Z) > 320f || MathF.Abs(e.S.Y - player.Y) > 5f) continue;
                list[n++] = e.S;
            }
            // forget characters not seen for a while
            if ((stepsFrameNo & 255) == 0)
            {
                List<ulong>? gone = null;
                foreach (var (key, v) in stepCharas) if (stepsFrameNo - v.Frame > 120) (gone ??= new()).Add(key);
                if (gone != null) foreach (var key in gone) stepCharas.Remove(key);
                List<nint>? oldSkel = null;
                if (stepBones.Count > 256) foreach (var key in stepBones.Keys) (oldSkel ??= new()).Add(key);
                if (oldSkel != null) foreach (var key in oldSkel) stepBones.Remove(key);
            }
        }
        else { stepCharas.Clear(); stepRecent.Clear(); }
        StepsSentLast = (uint)n;
        var on = SparkleAsked;
        atmos.PublishSparkle(on, config.SparkleOnSnow && config.Snow, config.SparkleOnPicked, sparkleView, config.SparkleTag, config.SparkleStrength, config.SparkleDensity,
            config.SparkleSize, 1f - Math.Clamp(float.IsFinite(ovCover) ? ovCover : 0f, 0f, 1f), steps && havePlayer, player, list[..(steps && havePlayer ? n : 0)]);
    }

    // a character's ankles and toes in the world (left then right), from its pose as the game left it (capsule shadows' way: the model
    // space from the live pose, the draw object's position, turn and scale x its two scale factors); false if they can't be read
    private unsafe bool FeetOf(CharacterBase* chara, out Vector3 al, out Vector3 tl, out Vector3 ar, out Vector3 tr)
    {
        al = tl = ar = tr = default;
        var sk = chara->Skeleton;
        if (sk == null || sk->PartialSkeletonCount < 1 || sk->PartialSkeletons == null) return false;
        var pose = (nint)sk->PartialSkeletons[0].GetHavokPose(0);
        if (pose == 0) return false;
        var hk = *(nint*)pose;   // hkaPose.Skeleton (hkaSkeleton*)
        if (hk == 0) return false;
        var bones = *(nint*)(hk + 0x28);
        var count = *(int*)(hk + 0x30);
        if (bones == 0 || count <= 0 || count > 4096) return false;
        // the four bones by name, once per skeleton (checked against the names' places every frame)
        if (!stepBones.TryGetValue(hk, out var b) || b.Count != count || !Same(b))
        {
            b = (count, new int[4], new nint[4]);
            for (var k = 0; k < 4; k++) b.Index[k] = -1;
            for (var i = 0; i < count; i++)
            {
                var name = CapsuleShadows.NamePtr(bones, i);
                if (name == 0) continue;
                for (var k = 0; k < 4; k++)
                    if (b.Index[k] < 0 && CapsuleShadows.NameIs((byte*)name, StepBoneNames[k])) { b.Index[k] = i; b.Name[k] = name; break; }
            }
            stepBones[hk] = b;
        }
        for (var k = 0; k < 4; k++) if (b.Index[k] < 0) return false;
        var parents = *(nint*)(hk + 0x18);
        var parentCount = *(int*)(hk + 0x20);
        Span<Vector3> m = stackalloc Vector3[4];
        for (var k = 0; k < 4; k++)
        {
            if (!CapsuleShadows.ModelOf(pose, parents, parentCount, b.Index[k], 0, out var q)) return false;
            m[k] = q.T;
        }
        var obj = &chara->DrawObject.Object;
        Vector3 pos = obj->Position;
        Quaternion rot = obj->Rotation;
        Vector3 objScale = obj->Scale;
        var factor = *(float*)((nint)chara + 0x2A0) * *(float*)((nint)chara + 0x2A4);
        if (!float.IsFinite(factor) || factor <= 0f || factor > 10f) factor = 1f;
        var scl = objScale * factor;
        var lenRot = rot.LengthSquared();
        if (!(lenRot > 0.5f && lenRot < 2f) || !float.IsFinite(scl.X + scl.Y + scl.Z)) return false;
        rot = Quaternion.Normalize(rot);
        Span<Vector3> w = stackalloc Vector3[4];
        for (var k = 0; k < 4; k++)
        {
            w[k] = pos + Vector3.Transform(scl * m[k], rot);
            if (!float.IsFinite(w[k].X) || !float.IsFinite(w[k].Y) || !float.IsFinite(w[k].Z) || Vector3.DistanceSquared(w[k], pos) > 25f) return false;
        }
        al = w[0]; tl = w[1]; ar = w[2]; tr = w[3];
        return true;

        bool Same((int Count, int[] Index, nint[] Name) e)
        {
            for (var k = 0; k < 4; k++) if (e.Index[k] >= 0 && CapsuleShadows.NamePtr(bones, e.Index[k]) != e.Name[k]) return false;
            return true;
        }
    }

    // ---- the Water & Surfaces tab: under "Snow on surfaces"
    private static bool DrawSparkle(Plugin p, Configuration c)
    {
        var changed = false;
        ImGui.Separator();
        ImGui.TextUnformatted("Sparkle on snow and sand");
        changed |= ImGui.Checkbox("Sparkle on snow and sand##spark", ref c.Sparkle);
        if (ImGui.IsItemHovered()) Ui.Tip("Pin-point glints on sunlit snow and sand, fixed in the world, merging into a sheen far off.\nCost: about 0.6 ms where "
            + "it shows (up to 1.2).");
        if (!c.Sparkle) return changed;
        ImGui.Indent();
        ImGui.SetNextItemWidth(220);
        changed |= ImGui.SliderFloat("Strength##spark", ref c.SparkleStrength, 0f, 4f, "%.2f");
        if (ImGui.IsItemHovered()) Ui.Tip("How bright a glint is at its peak (1: eight times the light on the ground, enough to show as a white "
            + "point), and how bright the far sheen is.");
        ImGui.SetNextItemWidth(220);
        changed |= ImGui.SliderFloat("Density##spark", ref c.SparkleDensity, 0f, 1f, "%.2f");
        if (ImGui.IsItemHovered()) Ui.Tip("How many glints near you: 0 one place every 12 cm, 1 every 1.5 cm (0.5: every 4 cm). Farther away "
            + "they thin out on the ground so they stay apart on the screen.");
        ImGui.SetNextItemWidth(220);
        changed |= ImGui.SliderFloat("Size##spark", ref c.SparkleSize, 0.5f, 3f, "%.2f");
        if (ImGui.IsItemHovered()) Ui.Tip("How big a glint looks (1: about 1.5 pixels across, never less). Bigger glints are fewer, so they "
            + "keep their room.");
        changed |= ImGui.Checkbox("On Lightwarden's snow##spark", ref c.SparkleOnSnow);
        if (ImGui.IsItemHovered()) Ui.Tip("Where \"Snow settles\" lays snow (it needs that option on, and snow lying).");
        changed |= ImGui.Checkbox("On the textures I mark##spark", ref c.SparkleOnPicked);
        if (ImGui.IsItemHovered()) Ui.Tip("On the ground textures you mark in the picker below (sand, snowy ground, frost). A mark is kept by "
            + "the texture's picture, beside the hex tiling's picks, so it holds after a restart and wherever the game uses it.");
        if (c.SparkleOnPicked && ImGui.TreeNode("Mark textures to sparkle##sparkpick"))
        {
            p.atmos.TryReadPom(out var pr);
            if (p.AddonMinorNow >= SparkleAddonMinor) p.hexPicker.Draw(pr.HexSheetSerial, false, true);
            else ImGui.TextDisabled("Needs the ReShade add-on 1.82 (not seen yet).");
            ImGui.TreePop();
        }
        if (ShowRefinements && c.SparkleOnPicked)   // (1.199; add-on 1.191)
        {
            changed |= ImGui.Checkbox("Marks without a second draw##spark", ref c.SparkleTag);
            if (ImGui.IsItemHovered()) Ui.Tip("Marked ground is noted while the game draws it, in place of drawing it a second time just for the marks. "
                + "The look is meant to be the same; a few marked surfaces (grass-like ones, or ground with other ground drawn right on it) "
                + "can lose their sparkle.\nCost: saves a little (about 0.1 ms at most where it was tried, Dec 3). Needs add-on 1.191.");
            if (c.SparkleTag && p.AddonMinorNow != 0 && p.AddonMinorNow < SparkleTagAddonMinor)
                ImGui.TextDisabled($"Needs the ReShade add-on 1.191 (installed: {AddonVer(p.AddonMinorNow)}): the marks are drawn the older way.");
        }
        ImGui.Checkbox("Show where it can sparkle (not saved)##spark", ref p.sparkleView);
        if (ImGui.IsItemHovered()) Ui.Tip("A test view: where a glint can appear is tinted blue (in the light there), the glints drawn as usual.");
        if (ImGui.SmallButton("Reset##spark"))
        {
            c.SparkleStrength = Defaults.SparkleStrength; c.SparkleDensity = Defaults.SparkleDensity; c.SparkleSize = Defaults.SparkleSize;
            c.SparkleOnSnow = Defaults.SparkleOnSnow; c.SparkleOnPicked = Defaults.SparkleOnPicked; c.SparkleTag = Defaults.SparkleTag; changed = true;
        }
        ImGui.PushTextWrapPos(0f);
        ImGui.TextDisabled(p.SparkleStatusText());
        ImGui.PopTextWrapPos();
        ImGui.Unindent();
        return changed;
    }

    internal string SparkleStatusText()
    {
        var minor = AddonMinorNow;
        if (minor == 0) return "Add-on not detected.";
        if (minor < SparkleAddonMinor) return $"Needs the ReShade add-on 1.82 (installed: {AddonVer(minor)}).";
        if (sparkleBroken) return "Stopped after an error (see dalamud.log) for this session.";
        var st = atmos.SparkleStatus;
        if ((st & 1u) == 0) return "Waiting for the add-on to take it up.";
        if ((st & 4u) != 0) return "Its shader or targets failed (see ReShade.log, Lightwarden-Sparkle-errors.txt).";
        var marks = st >> 16;
        var from = new List<string>();
        if ((st & 8u) != 0) from.Add($"{marks} draw(s) of marked textures");
        if ((st & 16u) != 0) from.Add("Lightwarden's snow");
        // (1.199; add-on 1.191) "Marks without a second draw": how the marks were made last frame
        var how = (st & 64u) != 0 ? " The marks came from the game's own draws (no second draw)." : "";
        if ((st & 128u) != 0) how += " Some marked draws couldn't be noted that way and got no sparkle.";
        if ((st & 2u) != 0) return "Drawn last frame, on " + string.Join(" and ", from) + "." + how;
        return ((st >> 8) & 15u) switch
        {
            2 => "Nothing to sparkle on screen now (no marked texture drawn, no snow lying)." + (from.Count > 0 ? " Seen: " + string.Join(", ", from) + "." : ""),
            3 => "Not drawn: the game's sun pass wasn't seen lately (a loading screen, the title?).",
            4 => "Not drawn: the sun pass's targets weren't the light buffers (dynamic resolution?).",
            5 => "Not drawn: the sky's clear share is 0 now (rain, falling snow, a full overcast), so there is no sun to glint in.",   // (1.190; add-on 1.179)
            6 => "Not drawn: its shader or states couldn't be made (see ReShade.log).",
            7 => "Not drawn: something earlier skips the game's sun pass (a light-buffer test?).",
            8 => "Not drawn: the marks noted in the game's own draws couldn't be read at the sun pass (another depth buffer there)." + how,   // (1.199)
            _ => "Not drawn last frame.",
        };
    }

    // (1.92) "Splash in puddles": your step came down at `at`; in a puddle (the wet pass's own pattern, with what the add-on was sent),
    // the game's shallow-water step plays there. Its own try: a fault here turns only the splash off
    private unsafe void SplashAt(GameObject* go, Vector3 at, float ground, float bodySpeed, double now)
    {
        if (stepSplash.Broken) return;
        try
        {
            var puddle = PuddlePattern.At(at.X, at.Z, wetFilm * Math.Clamp(config.WetStrength, 0f, 1f), config.WetPuddles, config.WetPuddleSize);
            stepSplashLastPuddle = puddle;
            if (puddle < StepSplash.InPuddle) return;
            var looks = ((CharacterStruct*)go)->DrawData.CustomizeData;
            stepSplash.Play(at.X, ground, at.Z, bodySpeed > 3.5f, looks.Race, looks.Sex, wetWeather is 7 or 8 or 10, config.StepSplashVolume, now, Data);   // (the game's own rule for its rain steps: rain, showers, thunderstorms)
        }
        catch (Exception ex)
        {
            stepSplash.Fail(ex);
            Log.Error(ex, "Lightwarden: the splash in puddles failed; off for this session.");
        }
    }

    internal string StepSplashStatusText()
    {
        if (!StepsAsked) return "Waits for the steps above to run.";
        var under = float.IsFinite(stepSplashLastPuddle)
            ? string.Format(CultureInfo.InvariantCulture, " Under your last step: {0:0} % puddle (a splash from {1:0} %).", stepSplashLastPuddle * 100f, StepSplash.InPuddle * 100f) : "";
        return stepSplash.Status + (stepSplash.Broken ? "" : under);
    }

    // ---- under "Rings where drops land" (DrawWet)
    private static bool DrawStepRipples(Plugin p, Configuration c)
    {
        var changed = ImGui.Checkbox("Steps ripple the puddles##wet", ref c.StepRipples);
        if (ImGui.IsItemHovered()) Ui.Tip("Rings spread in puddles where you and nearby characters step. Needs add-on 1.82.\nCost: nothing measurable.");
        if (c.StepRipples)
        {
            ImGui.Indent();
            ImGui.PushTextWrapPos(0f);
            ImGui.TextDisabled(p.StepRipplesStatusText());
            ImGui.PopTextWrapPos();
            // (1.92) the game's shallow-water step on top of the normal one
            changed |= ImGui.Checkbox("Splash in puddles##wet", ref c.StepSplash);
            if (ImGui.IsItemHovered()) Ui.Tip("Your own steps in puddles play the game's shallow-water sound.\nCost: none.");
            if (c.StepSplash)
            {
                ImGui.Indent();
                ImGui.SetNextItemWidth(220);
                changed |= ImGui.SliderFloat("Splash volume##wet", ref c.StepSplashVolume, 0.05f, 1f, "%.2f");
                if (ImGui.IsItemHovered()) Ui.Tip("1 = as loud as the game plays its own steps in water. Default 0.8.");
                ImGui.PushTextWrapPos(0f);
                ImGui.TextDisabled(p.StepSplashStatusText());
                ImGui.PopTextWrapPos();
                ImGui.Unindent();
            }
            ImGui.Unindent();
        }
        return changed;
    }

    internal string StepRipplesStatusText()
    {
        var minor = AddonMinorNow;
        if (minor == 0) return "Add-on not detected.";
        if (minor < SparkleAddonMinor) return $"Needs the ReShade add-on 1.82 (installed: {AddonVer(minor)}).";
        if (sparkleBroken) return "Stopped after an error (see dalamud.log) for this session.";
        if (!Gm(GameFeature.Characters)) return "Off: " + selfTest.WhyOff(GameFeature.Characters) + ".";
        var st = atmos.SparkleStatus;
        var rings = (st >> 12) & 15u;
        var inv = CultureInfo.InvariantCulture;
        if ((st & 1u) == 0) return "Waiting for the add-on to take it up.";
        if ((st & 32u) != 0) return string.Format(inv, "Rings in the puddles last frame ({0} step(s) ringing; {1} sent).", rings, StepsSentLast);
        return rings > 0 ? string.Format(inv, "{0} step(s) ringing, but no puddle drawn last frame (dry, or the wet pass didn't run).", rings)
                         : "No steps lately (or none came down in a puddle's reach).";
    }
}
