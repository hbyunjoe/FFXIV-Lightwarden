using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Conditions;

namespace Lightwarden;

public sealed partial class Plugin
{
    internal const string OwnPickPrefix = "own>";
    private readonly OwnLights ownLights = new();
    private readonly Dictionary<string, OwnLightSetting> ownMine = new(StringComparer.Ordinal);
    private string ownDeleteAsk = "";
    private string ownDeleteFor = "";

    private void OwnLightsFrame()
    {
        try
        {
            var leaving = !Client.IsLoggedIn || Conditions[ConditionFlag.BetweenAreas] || Conditions[ConditionFlag.BetweenAreas51]
                || Conditions[ConditionFlag.LoggingOut] || lastState == "Loading" || lastState == "Not logged in";
            var want = LwOn && !sceneLightsBroken && Gm(GameFeature.SceneLights);
            ownMine.Clear();
            if (want && !leaving && config.LightEditsOn)
            {
                var prefix = SceneLights.ZoneKey(SettingsZoneNow(), "own:");
                lock (settingsLock)
                    foreach (var (k, v) in config.OwnLights)
                        if (k.StartsWith(prefix, StringComparison.Ordinal) && v != null) ownMine[k] = v.Copy();
            }
            MateFrame();
            if (want && !leaving && mateLight != null) ownMine[OwnLights.MateKey] = mateLight;
            sceneLights.IsOwn ??= ownLights.IsOwn;
            ownLights.Frame(want, leaving, ZoneNow, ownMine);
        }
        catch (Exception e) { Log.Error(e, "Lightwarden: your own lights' update failed"); }
    }

    private OwnLightSetting? OwnGet(string key)
    {
        lock (settingsLock) return config.OwnLights.TryGetValue(key, out var s) ? s : null;
    }

    private void OwnSet(string key, OwnLightSetting s)
    {
        bool added;
        lock (settingsLock)
        {
            added = !config.OwnLights.ContainsKey(key);
            config.OwnLights[key] = s;
        }
        if (added) zoneEditsDirty = true;
        MarkConfigChanged();
    }

    private void OwnLightToggle(string key)
    {
        var s = OwnGet(key);
        if (s == null) return;
        var n = s.Copy();
        n.Off = !n.Off;
        OwnSet(key, n);
    }

    private string OwnLightLabel(string key)
    {
        var s = OwnGet(key);
        if (s == null) return "";
        var d = Objects[0] is { } me ? Vector3.Distance(me.Position, new Vector3(s.X, s.Y, s.Z)) : 0f;
        return string.Format(CultureInfo.InvariantCulture, "your {0}, {1:0} m, range {2:0} m   click: edit, right-click: {3}",
            s.Spot ? "spotlight" : "light", d, s.Range, s.Off ? "on" : "off");
    }

    private void OwnLightMarks(ImDrawListPtr dl, Vector2 mouse, uint zone, ref float bestD, ref string? bestOwn, ref Vector2 bestOwnS,
        uint cDark, uint cOn, uint cOff, uint cSel)
    {
        var prefix = SceneLights.ZoneKey(zone, "own:");
        var cMine = ImGui.GetColorU32(new Vector4(0.75f, 0.45f, 1f, 0.95f));
        List<(string, Vector3, bool)> marks = new();
        lock (settingsLock)
            foreach (var (k, s) in config.OwnLights)
                if (k.StartsWith(prefix, StringComparison.Ordinal) && s != null) marks.Add((k, new Vector3(s.X, s.Y, s.Z), s.Off));
        var me = Objects[0]?.Position ?? Vector3.Zero;
        foreach (var (k, pos, off) in marks)
        {
            if (Vector3.Distance(pos, me) > 80f || !GameGui.WorldToScreen(pos, out var sp)) continue;
            dl.AddRect(sp - new Vector2(7f, 7f), sp + new Vector2(7f, 7f), cDark, 2f, ImDrawFlags.None, 3f);
            if (off) dl.AddRect(sp - new Vector2(6f, 6f), sp + new Vector2(6f, 6f), cOff, 2f, ImDrawFlags.None, 2f);
            else dl.AddRectFilled(sp - new Vector2(5f, 5f), sp + new Vector2(5f, 5f), cMine, 2f);
            if (lightPickKey == OwnPickPrefix + k) dl.AddCircle(sp, 12f, cSel, 24, 2.5f);
            var d = Vector2.Distance(sp, mouse);
            if (d < bestD) { bestD = d; bestOwn = k; bestOwnS = sp; }
        }
    }

    private void DrawOwnLightPanel(string key, Vector2 near)
    {
        var s0 = OwnGet(key);
        if (s0 == null || !key.StartsWith(SceneLights.ZoneKey(SettingsZoneNow(), "own:"), StringComparison.Ordinal))
        {
            lightPickKey = "";
            ownDeleteAsk = "";
            return;
        }
        var s = s0.Copy();
        var open = true;
        if (lightPickPlace) { ImGui.SetNextWindowPos(near + new Vector2(18f, 18f)); lightPickPlace = false; }
        var set = false;
        const ImGuiWindowFlags flags = ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoSavedSettings
            | ImGuiWindowFlags.NoCollapse;
        if (ImGui.Begin("Your light###lwownlight", ref open, flags))
        {
            ImGui.TextDisabled(ownLights.Status.Length > 0 ? ownLights.Status
                : "Made when the zone has settled; saved for this zone.");
            if (ImGui.Button(s.Off ? "On##own" : "Off##own", new Vector2(60f, 0f))) { s.Off = !s.Off; set = true; }
            ImGui.SameLine();
            var kind = s.Spot ? 1 : 0;
            if (ImGui.RadioButton("Point##own", ref kind, 0)) { s.Spot = false; set = true; }
            ImGui.SameLine();
            if (ImGui.RadioButton("Spot##own", ref kind, 1)) { s.Spot = true; set = true; }
            var col = new Vector3(s.R, s.G, s.B);
            if (ImGui.ColorEdit3("Colour##own", ref col, ImGuiColorEditFlags.NoInputs | ImGuiColorEditFlags.PickerHueWheel))
            {
                var m = MathF.Max(MathF.Max(col.X, col.Y), col.Z);
                col = m > 1e-4f ? col / m : Vector3.One;
                s.R = col.X; s.G = col.Y; s.B = col.Z; set = true;
            }
            ImGui.SetNextItemWidth(220f);
            if (ImGui.SliderFloat("Brightness##own", ref s.Brightness, 0f, OwnLightSetting.BrightMax, "%.1f",
                    ImGuiSliderFlags.Logarithmic))
                set = true;
            ImGui.SetNextItemWidth(220f);
            if (ImGui.SliderFloat("Range (m)##own", ref s.Range, OwnLightSetting.RangeMin, OwnLightSetting.RangeMax, "%.1f",
                    ImGuiSliderFlags.Logarithmic)) set = true;
            ImGui.SetNextItemWidth(220f);
            if (ImGui.Combo("Falloff##own", ref s.Fading, "Slow\0Like real light\0Fast\0")) set = true;
            if (ImGui.IsItemHovered()) Ui.Tip("How quickly it gets dimmer with distance. Its range still ends it.\nCost: none.");
            ImGui.SetNextItemWidth(220f);
            if (ImGui.SliderFloat("Full brightness up to (m)##own", ref s.Core, OwnLightSetting.CoreMin, OwnLightSetting.CoreMax, "%.1f",
                    ImGuiSliderFlags.Logarithmic)) set = true;
            if (ImGui.IsItemHovered()) Ui.Tip("This close it is as bright as it gets; from there on it falls off. More of it lights a wider place evenly.\nCost: none.");
            if (s.Spot)
            {
                ImGui.SetNextItemWidth(220f);
                if (ImGui.SliderFloat("Cone##own", ref s.Cone, 5f, 160f, "%.0f deg")) set = true;
                ImGui.SetNextItemWidth(220f);
                if (ImGui.SliderFloat("Soft edge##own", ref s.Edge, OwnLightSetting.EdgeMin, OwnLightSetting.EdgeMax, "%.1f deg",
                        ImGuiSliderFlags.Logarithmic)) set = true;
                if (ImGui.IsItemHovered()) Ui.Tip("How far outside its cone it fades to nothing.\nCost: none.");
                ImGui.SetNextItemWidth(220f);
                if (ImGui.SliderFloat("Turn##own", ref s.Turn, -180f, 180f, "%.0f deg")) set = true;
                ImGui.SetNextItemWidth(220f);
                if (ImGui.SliderFloat("Tilt##own", ref s.Tilt, -90f, 90f, "%.0f deg")) set = true;
            }
            if (ImGui.Checkbox("Shadows##own", ref s.Shadows)) set = true;
            if (ImGui.IsItemHovered())
                Ui.Tip("It casts shadows of scenery and characters.\nCost: the game's own shadow maps for this light.");
            var pos = new Vector3(s.X, s.Y, s.Z);
            ImGui.SetNextItemWidth(260f);
            if (ImGui.DragFloat3("Where##own", ref pos, 0.02f, -WhereMax, WhereMax, "%.2f", ImGuiSliderFlags.AlwaysClamp))
            {
                s.X = pos.X; s.Y = pos.Y; s.Z = pos.Z; set = true;
            }
            if (ImGui.IsItemHovered()) Ui.Tip("Drag to move it (x and z across, y up). Saved for this zone.");
            if (ImGui.Button("Move to me##own") && Objects[0] is { } me)
            {
                s.X = me.Position.X; s.Y = me.Position.Y + 2.2f; s.Z = me.Position.Z; set = true;
            }
            ImGui.SameLine();
            if (ImGui.Button("Copy##own"))
            {
                var c = s.Copy();
                c.X += 1f;
                var nk = NewOwnKey();
                OwnSet(nk, c);
                lightPickKey = OwnPickPrefix + nk;
            }
            if (ImGui.IsItemHovered()) Ui.Tip("A copy of it, a metre over, picked to edit.");
            ImGui.SameLine();
            var asked = ownDeleteAsk == key;
            if (ImGui.Button(asked ? "Really delete##own" : "Delete##own"))
            {
                if (asked)
                {
                    lock (settingsLock) config.OwnLights.Remove(key);
                    zoneEditsDirty = true;
                    MarkConfigChanged();
                    lightPickKey = "";
                    ownDeleteAsk = "";
                    ImGui.End();
                    return;
                }
                ownDeleteAsk = key;
            }
        }
        ImGui.End();
        if (set) OwnSet(key, s);
        if (!open) { lightPickKey = ""; ownDeleteAsk = ""; }
    }

    private const float WhereMax = 5000f;

    private string NewOwnKey() => SceneLights.ZoneKey(SettingsZoneNow(), "own:" + Guid.NewGuid().ToString("N")[..8]);

    internal bool DrawOwnLightsControls()
    {
        var ok = OwnLights.Available && !sceneLightsBroken && Gm(GameFeature.SceneLights) && !ownLights.Broken;
        ImGui.BeginDisabled(!ok || Objects[0] == null);
        if (ImGui.Button("Add a light here##ownadd") && Objects[0] is { } me)
        {
            var s = new OwnLightSetting { X = me.Position.X, Y = me.Position.Y + 2.2f, Z = me.Position.Z };
            var k = NewOwnKey();
            OwnSet(k, s);
            lightPick = true;
            lightPickKey = OwnPickPrefix + k;
            lightPickPlace = true;
        }
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            Ui.Tip("A real game light of yours, above you: made in this zone each time you're here, edited in its own panel "
                + "(purple marks while picking lights). Saved for this zone, and in presets with the other light edits."
                + "\nCost: as one of the game's lamps.");
        int here;
        var prefix = SceneLights.ZoneKey(SettingsZoneNow(), "own:");
        lock (settingsLock)
        {
            here = 0;
            foreach (var k in config.OwnLights.Keys) if (k.StartsWith(prefix, StringComparison.Ordinal)) here++;
        }
        ImGui.SameLine();
        var why = ownLights.Broken ? ownLights.Status : "Not available (the game's function or the scene lights are off).";
        var mine = here == 0 ? "None of yours here."
            : $"{here} of yours here" + (ownLights.Status.Length > 0 ? ": " + ownLights.Status : ".");
        ImGui.TextDisabled(!ok ? why : mine);
        if (here > 0) DrawOwnLightsList(prefix);
        return false;
    }

    private void DrawOwnLightsList(string prefix)
    {
        List<(string Key, OwnLightSetting S)> mineHere = new();
        lock (settingsLock)
            foreach (var (k, v) in config.OwnLights)
                if (k.StartsWith(prefix, StringComparison.Ordinal) && v != null) mineHere.Add((k, v));
        mineHere.Sort((a, b) => string.CompareOrdinal(a.Key, b.Key));
        var me = Objects[0]?.Position;
        var i = 0;
        foreach (var (k, s) in mineHere)
        {
            i++;
            var id = "##ownl" + k;
            if (ImGui.SmallButton((s.Off ? "On " : "Off") + id)) OwnLightToggle(k);
            ImGui.SameLine();
            if (ImGui.SmallButton("Edit" + id)) { lightPick = true; lightPickKey = OwnPickPrefix + k; lightPickPlace = true; }
            ImGui.SameLine();
            if (ImGui.SmallButton("Move to me" + id) && Objects[0] is { } p0)
            {
                var n = s.Copy();
                n.X = p0.Position.X; n.Y = p0.Position.Y + 2.2f; n.Z = p0.Position.Z;
                OwnSet(k, n);
            }
            ImGui.SameLine();
            var asked = ownDeleteAsk == k;
            if (ImGui.SmallButton((asked ? "Really delete" : "Delete") + id))
            {
                if (asked)
                {
                    lock (settingsLock) config.OwnLights.Remove(k);
                    zoneEditsDirty = true;
                    MarkConfigChanged();
                    if (lightPickKey == OwnPickPrefix + k) lightPickKey = "";
                    ownDeleteAsk = "";
                    break;
                }
                ownDeleteAsk = k;
            }
            ImGui.SameLine();
            var d = me is { } m ? Vector3.Distance(m, new Vector3(s.X, s.Y, s.Z)) : 0f;
            var what = string.Format(CultureInfo.InvariantCulture, "{0} {1}, {2:0} m away, range {3:0} m{4}",
                s.Spot ? "spotlight" : "light", i, d, s.Range, s.Off ? ", off" : "");
            if (s.Off) ImGui.TextDisabled(what); else ImGui.TextUnformatted(what);
        }
    }
}
