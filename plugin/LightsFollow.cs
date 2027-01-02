using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Dalamud.Bindings.ImGui;
using Newtonsoft.Json.Linq;

namespace Lightwarden;

public sealed partial class Plugin
{
    private const string LightsLook = "2.2.3";
    private bool lightsFollowDone;
    private static string LightsUndoFile => LwData.Folder.Length > 0 ? Path.Combine(LwData.Folder, "Lightwarden-lights-undo.json") : "";

    private static JObject OldLights()
    {
        using var s = typeof(Plugin).Assembly.GetManifestResourceStream("Lightwarden.ShippedLightsOld.json.gz") ?? throw new FileNotFoundException("the earlier looks' light edits aren't in this build");
        using var z = new GZipStream(s, CompressionMode.Decompress);
        using var r = new StreamReader(z);
        return JObject.Parse(r.ReadToEnd());
    }

    /// <summary>Each frame update.</summary>
    private void LightsFollowTick()
    {
        if (lightsFollowDone || config.FirstLook == 1 || SweepRunning || presetPlan != null) return;
        lightsFollowDone = true;
        if (config.LightsFollow) LightsFollowNow();
    }

    private void LightsFollowNow()
    {
        if (config.LightsLookTaken == LightsLook) return;
        try
        {
            var json = ShippedPresets.All.FirstOrDefault(x => x.name == "Default")?.json;
            if (json == null || PresetCore.FromJson(json).Zones is not { } now) return;
            LightsMerge m;
            lock (settingsLock)
            {
                m = PresetCore.FollowLights(config, now, LightsLook, OldLights, config.LightsLookTaken);
                if (m.From.Length == 0) return;
                config.LightsLookTaken = LightsLook;
                PresetAfter(config);
            }
            if (m.Added + m.Changed + m.Removed > 0)
            {
                config.LightsNews = Summary(m.Added, m.Changed, m.Removed, m.Kept);
                try { if (LightsUndoFile.Length > 0) File.WriteAllText(LightsUndoFile, m.Undo.ToString(Newtonsoft.Json.Formatting.None)); }
                catch (Exception e) { Log.Warning($"Lightwarden: no undo for the light edits' update ({e.Message})."); }
                lightSettingsDirty = true;
                zoneEditsDirty = true;
                Log.Information($"Lightwarden: the Default look's light edits, {m.From}'s to {LightsLook}'s: {config.LightsNews}");
            }
            MarkConfigChanged();
        }
        catch (Exception e) { Log.Error(e, "Lightwarden: the Default look's new light edits couldn't be brought in"); }
    }

    private static string Summary(int added, int changed, int removed, int kept)
    {
        var parts = new List<string>();
        if (added > 0) parts.Add($"{added:N0} new");
        if (changed > 0) parts.Add($"{changed:N0} changed");
        if (removed > 0) parts.Add($"{removed:N0} back to the game's");
        return string.Join(", ", parts) + (kept > 0 ? $"; {kept:N0} of your own kept" : "") + ".";
    }

    private void LightsUndo()
    {
        try
        {
            var o = JObject.Parse(File.ReadAllText(LightsUndoFile));
            int n;
            lock (settingsLock) { n = PresetCore.UnfollowLights(config, o); PresetAfter(config); }
            lightSettingsDirty = true;
            zoneEditsDirty = true;
            try { File.Delete(LightsUndoFile); } catch {   }
            PresetSay($"{n:N0} light edits are as they were before the update.");
        }
        catch (Exception e)
        {
            Log.Error(e, "Lightwarden: the light edits' update couldn't be undone");
            PresetSay("The light edits couldn't be put back (" + e.GetType().Name + ").", true);
        }
        config.LightsNews = "";
        MarkConfigChanged();
    }

    /// <summary>The line after an update, on the Presets page.</summary>
    private static void DrawLightsNews(Plugin p, Configuration c)
    {
        if (c.LightsNews.Length == 0) return;
        ImGui.TextUnformatted("The Default look's light edits were updated: " + c.LightsNews);
        ImGui.SameLine();
        if (ImGui.SmallButton("Undo##lwlights")) p.LightsUndo();
        if (ImGui.IsItemHovered()) Ui.Tip("Puts those lights back as they were before the update. What you changed since stays.");
        ImGui.SameLine();
        if (ImGui.SmallButton("Hide##lwlights")) { c.LightsNews = ""; p.MarkConfigChanged(); }
    }

    private static void DrawLightsFollow(Plugin p, Configuration c)
    {
        if (Ui.Checkbox("Keep the Default look's light edits up to date##lwpresets", ref c.LightsFollow))
        {
            if (c.LightsFollow) p.LightsFollowNow();
            p.MarkConfigChanged();
        }
        if (ImGui.IsItemHovered()) Ui.Tip("An update of Lightwarden then brings the look's new light edits in by itself, if you have its light edits. Lights you changed yourself stay as "
            + "you set them, and a line here offers an Undo.");
    }
}
