using System.Globalization;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using GameObjectKind = FFXIVClientStructs.FFXIV.Client.Game.Object.ObjectKind;
using SceneObjectType = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.ObjectType;

namespace Lightwarden;

public sealed partial class Plugin
{
    internal const uint CharaBudgetLimitsAddonMinor = 204;
    internal const float CharaBudgetMountSize = 3f, CharaBudgetOrnamentSize = 1.5f;
    private readonly Dictionary<uint, int> charaBudgetByEntity = new();
    private readonly Dictionary<int, int> charaBudgetByIndex = new();
    internal bool CharaBudgetLimits => AddonMinorNow >= CharaBudgetLimitsAddonMinor;
    internal const uint CharaBudgetAddonMinor = 152;
    internal const uint CharaBudgetMirrorAddonMinor = 154;
    internal const float CharaBudgetRadius = 1.5f;
    private readonly CharaBudget charaBudget = new();
    private long charaBudgetLastTs;
    private uint charaBudgetZone = uint.MaxValue, charaBudgetEpoch;
    private bool charaBudgetBroken;
    private readonly List<CharaBudget.Cand> charaBudgetCands = new();
    internal const uint CharaBudgetSizeStatusBit = 16384u;
    internal const float CharaBudgetPersonHeight = 1.7f;
    internal const int CharaBudgetMinSizeLo = 2, CharaBudgetMinSizeHi = 25;
    private const float CharaBudgetUsualFov = 0.78f;
    private float charaBudgetFarSent;
    private bool charaBudgetSizeKnown;
    private float charaBudgetFov;
    internal bool CharaBudgetBySizeWanted => config.CharaBudgetBySize;
    internal bool CharaBudgetSizeKnown => charaBudgetSizeKnown;
    internal bool CharaBudgetBySizeOn => CharaBudgetBySizeWanted && CharaBudgetSizeKnown;

    internal bool CharaBudgetAsked => LwOn && AddonMinorNow >= CharaBudgetAddonMinor
        && (config.CharaBudget > 0 || (config.CharaBudgetThick > 0 && CharaBudgetLimits) || CharaBudgetRays > 0
            || CharaBudgetForYou
            || CharaBudgetForMaps
            || CharaBudgetBySizeOn);
    internal int CharaBudgetRays => CharaBudgetLimits && RtWantsWorld && rtChara ? Math.Clamp(RtCharaNumber, 0, CharaBudget.Max) : 0;
    internal bool CharaBudgetForYou => CharaBudgetLimits && RtWantsWorld && rtChara && (rtCharaYou || rtCharaCol);
    internal bool CharaBudgetForMaps => CharaBudgetLimits && config.GiLamps && config.GiLampsCharaMaps && AddonMinorNow >= 40029;
    internal int CharaBudgetListForYou => rtCharaNear || rtCharaCol ? CharaBudget.Max : 6;
    internal bool CharaBudgetSuspended => (state == "Cutscene" || state == "GPose") && !config.CharaBudgetScenes;

    private void CharaBudgetFrame()
    {
        var now = System.Diagnostics.Stopwatch.GetTimestamp();
        var dt = charaBudgetLastTs == 0 ? 0f : (float)((now - charaBudgetLastTs) / (double)System.Diagnostics.Stopwatch.Frequency);
        charaBudgetLastTs = now;
        if (config.CharaBudgetBySize && !charaBudgetSizeKnown && (atmos.CharaBudgetStatusNow() & CharaBudgetSizeStatusBit) != 0) charaBudgetSizeKnown = true;
        if (haveSnapshot && current.HasLens && current.FoV > 0.05f && current.FoV < 3f) charaBudgetFov = current.FoV;
        var zone = ZoneNow;
        if (zone != charaBudgetZone) { charaBudgetZone = zone; charaBudgetEpoch++; charaBudget.Reset(); }
        var asked = CharaBudgetAsked && !charaBudgetBroken;
        Span<Vector3> pos = stackalloc Vector3[CharaBudget.Max];
        Span<float> slack = stackalloc float[CharaBudget.Max];
        Span<byte> rank = stackalloc byte[CharaBudget.Max], size = stackalloc byte[CharaBudget.Max], tag = stackalloc byte[CharaBudget.Max];
        var n = 0;
        var limits = CharaBudgetLimits;
        var limGear = Math.Clamp(config.CharaBudget, 0, CharaBudget.Max);
        var limThick = limits ? Math.Clamp(config.CharaBudgetThick, 0, CharaBudget.Max) : 0;
        var limRays = CharaBudgetRays;
        if (asked)
        {
            try
            {
                GatherCharaBudget(charaBudgetCands, limits);
                n = charaBudget.Choose(charaBudgetCands, Math.Max(Math.Max(Math.Max(limGear, limThick), limRays), CharaBudgetForMaps ? CharaBudget.Max : CharaBudgetForYou ? CharaBudgetListForYou : 0), dt);
                for (var i = 0; i < n; i++)
                {
                    var pk = charaBudget.Picked[i];
                    pos[i] = pk.Pos; slack[i] = pk.Slack;
                    rank[i] = (byte)Math.Clamp(pk.Rank, 0, CharaBudget.Max - 1); size[i] = (byte)Math.Clamp((int)MathF.Ceiling(pk.Size), 0, 15); tag[i] = pk.Tag;
                }
            }
            catch (Exception ex)
            {
                charaBudgetBroken = true; n = 0; asked = false;
                Log.Error(ex, "Lightwarden: the character budget failed; every character is drawn in full for this session.");
            }
        }
        else charaBudget.Reset();
        var forYouOnly = asked && CharaBudgetSuspended && (CharaBudgetForYou || CharaBudgetForMaps);
        if (forYouOnly) { limGear = 0; limThick = 0; limRays = 0; }
        var sizeFar = asked && CharaBudgetBySizeOn && !CharaBudgetSuspended ? CharaBudgetSizeFar(config.CharaBudgetMinSize) : 0f;
        charaBudgetFarSent = sizeFar;
        atmos.PublishCharaBudget(asked, asked && (!CharaBudgetSuspended || forYouOnly), asked && charaBudget.HasPlayer, n, charaBudgetEpoch, CharaBudgetRadius, pos, slack,
            asked && !forYouOnly && config.CharaBudgetMirror && (config.CharaBudget > 0 || sizeFar > 0f)
                && AddonMinorNow >= CharaBudgetMirrorAddonMinor,
            limits, limGear, limThick, rank, size, tag, limRays, sizeFar);
    }

    /// <summary>(Dec 14) The size rule's distance.</summary>
    internal float CharaBudgetSizeFar(int pct)
    {
        var share = Math.Clamp(pct, CharaBudgetMinSizeLo, CharaBudgetMinSizeHi) / 100f;
        var fov = charaBudgetFov > 0f ? charaBudgetFov : CharaBudgetUsualFov;
        var d = CharaBudgetPersonHeight / (2f * share * MathF.Tan(0.5f * fov));
        return float.IsFinite(d) ? Math.Clamp(d, 2f, 500f) : 0f;
    }

    private const int GposeActorIndex = 201;
    private unsafe void GatherCharaBudget(List<CharaBudget.Cand> into, bool owned)
    {
        into.Clear();
        charaBudgetByEntity.Clear(); charaBudgetByIndex.Clear();
        var mgr = GameObjectManager.Instance();
        if (mgr == null) return;
        var objects = mgr->Objects.IndexSorted;
        static bool Drawn(GameObject *o) => o != null && o->DrawObject != null && ((int)o->RenderFlags & (int)VisibilityFlags.Model) == 0
                                            && o->DrawObject->Object.GetObjectType() == SceneObjectType.CharacterBase;
        var you = 0;
        if (state == "GPose" && objects.Length > GposeActorIndex && !Drawn(objects[0].Value) && Drawn(objects[GposeActorIndex].Value)) you = GposeActorIndex;
        var places = Bodies.Places(objects);
        foreach (var i in places)
        {
            if (i >= objects.Length) break;
            var go = objects[i].Value;
            if (go == null) continue;
            var draw = go->DrawObject;
            if (draw == null) continue;
            if (((int)go->RenderFlags & (int)VisibilityFlags.Model) != 0) continue;
            if (draw->Object.GetObjectType() != SceneObjectType.CharacterBase) continue;
            var k = go->ObjectKind;
            var counts = k == GameObjectKind.Pc || k == GameObjectKind.EventNpc || k == GameObjectKind.Retainer
                || (k == GameObjectKind.BattleNpc && go->SubKind != 2 && go->SubKind != 3);
            if (i != you && !counts) continue;
            Vector3 p = draw->Object.Position;
            if (owned)
            {
                charaBudgetByIndex[i] = into.Count;
                if (go->EntityId != 0 && go->EntityId != 0xE0000000u) charaBudgetByEntity[go->EntityId] = into.Count;
            }
            into.Add(new CharaBudget.Cand { Id = ((ulong)go->EntityId << 32) | (uint)i, Pos = p, Player = i == you, Counts = counts || i == you,
                Size = owned ? CharaBudgetSizeOf(go->HitboxRadius) : 0f });
        }
        if (!owned) return;
        foreach (var i in places)
        {
            if (i >= objects.Length) break;
            var go = objects[i].Value;
            if (go == null) continue;
            var k = go->ObjectKind;
            var slotted = k == GameObjectKind.Mount || k == GameObjectKind.Companion || k == GameObjectKind.Ornament;
            if (!slotted && !(k == GameObjectKind.BattleNpc && (go->SubKind == 2 || go->SubKind == 3))) continue;
            var draw = go->DrawObject;
            if (draw == null) continue;
            if (((int)go->RenderFlags & (int)VisibilityFlags.Model) != 0) continue;
            if (draw->Object.GetObjectType() != SceneObjectType.CharacterBase) continue;
            int at;
            if (slotted) { if ((i & 1) == 0 || !charaBudgetByIndex.TryGetValue(i - 1, out at)) continue; }
            else if (!charaBudgetByEntity.TryGetValue(go->OwnerId, out at)) continue;
            Vector3 p = draw->Object.Position;
            var own = CharaBudgetSizeOf(go->HitboxRadius);
            if (k == GameObjectKind.Mount || k == GameObjectKind.Ornament)
            {
                var c = into[at];
                var reach = (k == GameObjectKind.Mount ? CharaBudgetMountSize : CharaBudgetOrnamentSize) + own + Vector3.Distance(p, c.Pos);
                if (float.IsFinite(reach) && reach > c.Size) { c.Size = reach; into[at] = c; }
            }
            else into.Add(new CharaBudget.Cand { Id = ((ulong)go->EntityId << 32) | (uint)i | 0x8000_0000ul, Pos = p, Owner = into[at].Id, Size = own });
        }
    }

    private static float CharaBudgetSizeOf(float hitbox) => float.IsFinite(hitbox) ? Math.Clamp(hitbox - 0.5f, 0f, 15f) : 0f;

    /// <summary>The budget's state in words, for its section.</summary>
    internal string CharaBudgetStatusText()
    {
        if (config.CharaBudget <= 0 && (config.CharaBudgetThick <= 0 || !CharaBudgetLimits) && !CharaBudgetBySizeOn)
            return CharaBudgetBySizeWanted ? "The size rule needs a newer ReShade add-on (this one doesn't know it): every character gets every "
                + "extra draw."
                : config.CharaBudgetThick > 0 ? "The number for real thickness needs the ReShade add-on 1.104: every character gets every extra draw."
                : "All: every character gets every extra draw, as before.";
        if (AddonMinorNow < CharaBudgetAddonMinor) return $"Needs the ReShade add-on 1.52 (this one is 1.{AddonMinorNow % 100:00}): every character is drawn in full.";
        if (!config.Enabled) return "Lightwarden is off.";
        if (charaBudgetBroken) return "Stopped after an error (see dalamud.log): every character is drawn in full for this session.";
        if (CharaBudgetSuspended) return $"Not applied in {(state == "GPose" ? "GPose" : "cutscenes")} (tick the box below to apply it there too): every character is drawn in full.";
        if (!atmos.TryReadCharaBudget(out var r)) return "The add-on hasn't answered yet.";
        var inv = CultureInfo.InvariantCulture;
        var listed = charaBudget.Characters;
        var owned = charaBudget.Count - charaBudget.Characters;
        var matched = System.Numerics.BitOperations.PopCount(r.Matched);
        string why;
        if ((r.Status & 4u) != 0) why = "Applied";
        else if ((r.Status & 2u) == 0) why = (r.Status & 512u) != 0 ? "Not applied: the add-on hasn't had the list lately" : "Not applied yet";
        else if ((r.Status & 4096u) != 0 || !charaBudget.HasPlayer) why = "Not applied (every character drawn in full): no player found";
        else if ((r.Status & 1024u) != 0) why = "Waiting: none of the four features drew a character last frame";
        else if ((r.Status & 32u) != 0) why = "Not applied (every character drawn in full): the characters' bones haven't been read yet (or the game doesn't write them where the add-on looks)";
        else if ((r.Status & 64u) != 0) why = "Not applied (every character drawn in full): the camera's copy is missing";
        else if ((r.Status & 256u) != 0) why = "Not applied (every character drawn in full): the bones read don't sit in the world's space (the camera seems far from you)";
        else if ((r.Status & 128u) != 0) why = "Not applied (every character drawn in full): no draw's bones matched your own position"
            + (r.PlayerDist >= 0f ? string.Format(inv, " (the nearest was {0:0.0} m away across, {1:+0.0;-0.0} m up)", r.PlayerDist, r.PlayerDy) : "");
        else why = (r.Status & 8u) != 0 ? "Checking (your bones matched; applied after a few frames)" : "Not applied";
        string F(int f) => $"{r.Given[f]}/{r.Left[f]}";
        return $"{why}. {listed} character(s) listed"
            + (owned > 0 ? $" and {owned} of their minions, pets or chocobos" : "")
            + $", {matched} of them found in the draws; draws given / left out last frame: gear "
            + $"reflections {F(0)}, older gear's metal {F(1)}, real thickness {F(2)}, the lamps' character maps {F(3)}"
            + (r.Unknown > 0 ? $"; {r.Unknown} draw(s) not yet known (given)" : "")
            + (r.PlayerDist >= 0f ? string.Format(inv, "; your bones {0:0.00} m from your position", r.PlayerDist) : "")
            + (charaBudgetFarSent > 0f ? string.Format(inv, "; anyone farther than {0:0} m from the camera left out for their size", charaBudgetFarSent)
                : "") + ".";
    }

    /// <summary>Characters tab.</summary>
    private static bool DrawCharaBudget(Plugin p, Configuration c)
    {
        var changed = false;
        Ui.Heading("Characters drawn in full");
        Help("Four options draw every character again: gear reflections and older gear's metal (Surfaces), real thickness "
            + "(Shadows) and the lamps' character maps (GI). In a crowd they cost the most of anything. With a number here, "
            + "only you and the nearest others get those draws; the rest keep the game's own reflection and the guessed "
            + "thickness, and cast no shadow in the lamps' maps. A mount, minion or pet goes with its owner.\nCost: saves "
            + "several ms in a crowd.\nUntil the add-on has found your character in the draws, everyone is drawn in full; the "
            + "line below says why.");
        ImGui.PushTextWrapPos(0f);
        ImGui.TextDisabled(p.CharaBudgetStatusText());
        ImGui.PopTextWrapPos();
        static string Label(int v) => v == 0 ? "All" : v == 1 ? "1 (just you)" : $"{v} (you and the {v - 1} nearest)";
        var v = Math.Clamp(c.CharaBudget, 0, CharaBudget.Max);
        if (Ui.SliderInt("Gear reflections for##cbud", ref v, 0, CharaBudget.Max, Label(v), ImGuiSliderFlags.AlwaysClamp))
        {
            c.CharaBudget = Math.Clamp(v, 0, CharaBudget.Max);
            changed = true;
        }
        if (ImGui.IsItemHovered()) Ui.Tip("Who gets gear reflections, older gear's metal and lamp shadows on characters: everyone, just you, or you and the "
            + "nearest few. Lower saves the most in crowds.");
        var t = Math.Clamp(c.CharaBudgetThick, 0, CharaBudget.Max);
        if (!p.CharaBudgetLimits) ImGui.BeginDisabled();
        if (Ui.SliderInt("Real thickness for##cbudt", ref t, 0, CharaBudget.Max, Label(t), ImGuiSliderFlags.AlwaysClamp))
        {
            c.CharaBudgetThick = Math.Clamp(t, 0, CharaBudget.Max);
            changed = true;
        }
        if (!p.CharaBudgetLimits) ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) Ui.Tip("Who gets real thickness for contact shadows: everyone, just you, or you and the nearest few. Others keep the guessed "
            + "thickness.");
        if (c.CharaBudget > 0 && c.CharaBudgetThick > 0 && p.CharaBudgetLimits)
        {
            ImGui.PushTextWrapPos(0f);
            ImGui.TextDisabled("Twelve entries in all: your own minion, pet or chocobo always takes one, the others' take what is left.");
            ImGui.PopTextWrapPos();
        }
        changed |= DrawCharaBudgetBySize(p, c);
        changed |= Ui.Checkbox("Also in cutscenes and GPose##cbud", ref c.CharaBudgetScenes);
        if (ImGui.IsItemHovered()) Ui.Tip("Off: in cutscenes and GPose every character is drawn in full, whatever the numbers above.");
        changed |= Ui.Checkbox("Leave the others out of the water's mirror too##cbud", ref c.CharaBudgetMirror);
        if (ImGui.IsItemHovered()) Ui.Tip("On: anyone without gear reflections (beyond the number, or too small on screen) isn't drawn again in still "
            + "water's mirror either. Saves a millisecond or two by the water in a crowd.");
        if (Ui.ShowExp || c.PeopleSimpler) changed |= DrawPeopleDetail(p, c);
        ImGui.Separator();
        return changed;
    }

    /// <summary>(Dec 14) The size rule's switch and size ((Dec 18) both builds').</summary>
    private static bool DrawCharaBudgetBySize(Plugin p, Configuration c)
    {
        var changed = Ui.Checkbox("Leave out characters small on screen##cbsize", ref c.CharaBudgetBySize);
        if (ImGui.IsItemHovered()) Ui.Tip("On: anyone who looks smaller than the size below gets none of these extra draws, whatever the numbers "
            + "above. You always keep yours.\nCost: saves GPU and CPU time in crowds, the most when many are far away.");
        if (!c.CharaBudgetBySize) return changed;
        ImGui.Indent();
        if (!p.CharaBudgetSizeKnown)
        {
            ImGui.PushTextWrapPos(0f);
            ImGui.TextDisabled("Needs a newer ReShade add-on (this one doesn't know the size rule): nobody is left out for their size.");
            ImGui.PopTextWrapPos();
        }
        var v = Math.Clamp(c.CharaBudgetMinSize, CharaBudgetMinSizeLo, CharaBudgetMinSizeHi);
        var shown = string.Format(CultureInfo.InvariantCulture, "{0}%% (someone beyond about {1:0} m)", v, p.CharaBudgetSizeFar(v));
        if (Ui.SliderInt("Smallest on screen##cbsize", ref v, CharaBudgetMinSizeLo, CharaBudgetMinSizeHi, shown, ImGuiSliderFlags.AlwaysClamp))
        {
            c.CharaBudgetMinSize = Math.Clamp(v, CharaBudgetMinSizeLo, CharaBudgetMinSizeHi);
            changed = true;
        }
        if (ImGui.IsItemHovered()) Ui.Tip("How tall someone of average height must look, as a share of the screen's height, to keep the extra "
            + "draws. Higher leaves out more and saves more. The distance is where that is with your camera's field of view.");
        ImGui.Unindent();
        return changed;
    }
}
