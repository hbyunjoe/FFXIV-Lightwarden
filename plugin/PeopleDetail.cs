using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.FFXIV.Client.Graphics.Scene;
using GraphicsConfig = FFXIVClientStructs.FFXIV.Client.Graphics.Render.GraphicsConfig;
using SceneObject = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.Object;
using SceneObjectType = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.ObjectType;

namespace Lightwarden;

internal sealed unsafe class PeopleDetail
{
    private const string ChoiceStarts = "48 89 5C 24 08 57 48 83 EC 40 48 83 3D ?? ?? ?? ?? 00 48 8B D9 48 8B 05 ?? ?? ?? ?? 0F 29 74 24 30 0F 28 F1 0F B6 78 0F";
    private const int ChoiceSize = 269;
    private const ulong ChoiceSum = 0xD53DF63586971B3C;
    private static readonly int[] ChoiceAddresses = [13, 24, 43, 53, 146, 159, 167, 175];
    private const int Asked = 0x8A;
    private const byte Nobody = 0xFF;
    private const float Half = 7.5f, Few = 25f;
    public const int CrowdOn = 30, CrowdOff = 22;

    private bool tried;
    private bool found;
    private bool crowd;
    private readonly Dictionary<nint, byte> ours = new();
    private readonly HashSet<nint> seen = new();
    private readonly List<nint> gone = new();
    private uint turn;

    public string Problem { get; private set; } = "";
    public bool Running { get; private set; }
    public int People { get; private set; }
    /// <summary>Of all characters drawn, weapons and mounts too.</summary>
    public readonly int[] Many = new int[4];

    public bool Found(ISigScanner scanner)
    {
        if (tried) return found;
        tried = true;
        try
        {
            var at = (byte*)scanner.ScanText(ChoiceStarts);
            if (!SunTurns.Same(scanner, at, ChoiceSize, ChoiceAddresses, ChoiceSum)) throw new InvalidOperationException("the way a character's version is picked isn't the one that was read");
            found = true;
        }
        catch (Exception ex) { Problem = ex.Message; }
        return found;
    }

    /// <summary>Each frame update, on the game's main thread.</summary>
    public void Frame(bool want, Vector3 camera, float from)
    {
        if (!want || !found) { if (Running || ours.Count != 0) Rest(); return; }
        if ((turn++ & 3u) != 0u) return;
        Look(camera, Math.Clamp(from, 3f, 15f), true);
        Running = true;
    }

    /// <summary>Everyone back to the game's own choice.</summary>
    public void Rest()
    {
        if (ours.Count != 0) Look(Vector3.Zero, 0f, true);
        ours.Clear(); Running = false; crowd = false;
        Array.Clear(Many); People = 0;
    }

    /// <summary>From 0: all numbers of ours taken back.</summary>
    public void Look(Vector3 camera, float from, bool write)
    {
        Array.Clear(Many);
        var mgr = GameObjectManager.Instance();
        if (mgr == null) return;
        var objects = mgr->Objects.IndexSorted;
        var people = 0;
        for (var i = 0; i < objects.Length; i++)
        {
            var go = objects[i].Value;
            if (go != null && go->DrawObject != null && Shown(go) && go->ObjectKind is ObjectKind.Pc or ObjectKind.EventNpc or ObjectKind.BattleNpc or ObjectKind.Retainer) people++;
        }
        People = people;
        crowd = people >= (crowd ? CrowdOff : CrowdOn);
        var scale = from > 0f && crowd ? Half * 2f / from : 1f;
        seen.Clear();
        for (var i = 0; i < objects.Length; i++)
        {
            var go = objects[i].Value;
            if (go == null || go->DrawObject == null) continue;
            var draw = go->DrawObject;
            if (draw->Object.GetObjectType() != SceneObjectType.CharacterBase) continue;
            var shown = Shown(go);
            var its = i is 0 or 1 or 2 || i == 201 || !shown ? 1f : scale;
            One((CharacterBase*)draw, camera, its, write, shown);
            var child = draw->Object.ChildObject;
            var n = 0;
            for (var c = child; c != null && n < 16; n++)
            {
                if (c->GetObjectType() == SceneObjectType.CharacterBase) One((CharacterBase*)c, camera, its, write, shown);
                c = c->NextSiblingObject;
                if (c == child) break;
            }
        }
        if (!write) return;
        gone.Clear();
        foreach (var p in ours.Keys) if (!seen.Contains(p)) gone.Add(p);
        foreach (var p in gone) ours.Remove(p);
    }

    private static bool Shown(GameObject* go) => ((int)go->RenderFlags & (int)VisibilityFlags.Model) == 0;

    private void One(CharacterBase* c, Vector3 camera, float scale, bool write, bool count)
    {
        var key = (nint)c;
        if (!seen.Add(key)) return;
        var number = (byte*)c + Asked;
        var had = *number;
        var isOurs = ours.TryGetValue(key, out var wrote) && wrote == had;
        if (had != Nobody && !isOurs) { if (count && had < 3) Many[had]++; ours.Remove(key); return; }
        FFXIVClientStructs.FFXIV.Common.Math.SphereBounds s = default;
        c->DrawObject.ComputeSphereBounds(&s);
        var ball = *(Vector4*)&s;
        var middle = new Vector3(ball.X, ball.Y, ball.Z);
        var r = ball.W;
        if (!float.IsFinite(r) || r < 0f || r > 200f || !float.IsFinite(middle.X + middle.Y + middle.Z)) { if (write && isOurs) { *number = Nobody; ours.Remove(key); } return; }
        var far = Vector3.Distance(middle, camera);
        int Version(float d) => d > Few * (1f + r) ? 2 : d > Half * (1f + r) ? 1 : 0;
        var own = Version(far);
        var ask = Version(far * scale);
        if (isOurs && had < 3 && ask < had && Version(far * scale * 1.08f) >= had) ask = had;
        var to = scale > 1f && ask > own ? (byte)ask : Nobody;
        if (count) { Many[Math.Max(own, scale > 1f ? ask : 0)]++; if (to != Nobody) Many[3]++; }
        if (!write) return;
        if (to != had) *number = to;
        if (to == Nobody) ours.Remove(key); else ours[key] = to;
    }

    /// <summary>The game's own options that decide how much is drawn, as it has them now.</summary>
    public static string Options()
    {
        var g = GraphicsConfig.Instance();
        if (g == null) return "not known";
        static string On(bool v) => v ? "on" : "off";
        return $"low-detail models on distant objects {On(g->LodType)}, on shadows {On(g->ShadowBgLOD)}, occlusion culling {On(g->OcclusionCulling)}, grass {g->GrassQuality}, parallax occlusion {On(g->ParallaxOcclusion)}, "
            + $"tessellation {On(g->Tessellation)}, translucent lighting {On(g->TranslucentQuality)}, reflections {g->ReflectionType}, shadow cascades {g->ShadowCascadeCountType}, shadow size {g->ShadowTextureSizeType}";
    }
}

public sealed partial class Plugin
{
    private readonly PeopleDetail peopleDetail = new();

    private void PeopleDetailFrame()
    {
        var want = LwOn && config.PeopleSimpler && haveSnapshot && state != "GPose" && state != "Cutscene" && peopleDetail.Found(Scanner);
        peopleDetail.Frame(want, haveSnapshot ? current.CameraOrigin : Vector3.Zero, config.PeopleSimplerFrom);
    }
    private void PeopleDetailEnd() => peopleDetail.Rest();

    private string PeopleDetailText()
    {
        if (!config.PeopleSimpler) return "off";
        if (peopleDetail.Problem.Length > 0) return "not with this version of the game: " + peopleDetail.Problem;
        if (state is "GPose" or "Cutscene") return "rests in GPose and cutscenes";
        if (!peopleDetail.Running) return "in a moment";
        var m = peopleDetail.Many;
        if (m[3] == 0 && peopleDetail.People < PeopleDetail.CrowdOn) return $"{peopleDetail.People} people here; it begins at {PeopleDetail.CrowdOn}";
        return $"{peopleDetail.People} people; of them, their weapons and mounts {m[0]} whole, {m[1]} with about half of their triangles, {m[2]} with fewer; {m[3]} of these by this option";
    }

    private static bool DrawPeopleDetail(Plugin p, Configuration c)
    {
        var changed = Ui.Checkbox("People farther away in simpler models##pdet", ref c.PeopleSimpler);
        if (ImGui.IsItemHovered()) Ui.Tip("Every character's model comes in three versions, and the game takes the simpler ones only from about 15 m and 50 m on. While 30 people or more are around you, "
            + "this takes them from the distance below on; you yourself, GPose and cutscenes stay as they are.\nCost: none, it saves; the most in a full plaza.");
        if (!c.PeopleSimpler) return changed;
        ImGui.Indent();
        changed |= Ui.SliderFloat("From##pdet", ref c.PeopleSimplerFrom, 4f, 14f, "%.0f m", ImGuiSliderFlags.AlwaysClamp);
        if (ImGui.IsItemHovered()) Ui.Tip("From here on someone has the model with about half of the triangles, and from three times as far the simplest one. Nearer saves more; farther changes less of the picture.");
        ImGui.PushTextWrapPos(0f);
        ImGui.TextDisabled("Now: " + p.PeopleDetailText() + ".");
        ImGui.PopTextWrapPos();
        ImGui.Unindent();
        return changed;
    }
}
