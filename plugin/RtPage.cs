using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Bindings.ImGui;

namespace Lightwarden;

public sealed partial class Plugin
{
    internal int rtLevel = -1;
    private long rtLevelAt;
    private int rtLevelNow = RtLevels.Own;
    /// <summary>The level the switches are at, looked up a few times a second while a page shows it.</summary>
    internal int RtLevelNow()
    {
        var now = Environment.TickCount64;
        if (now >= rtLevelAt) { rtLevelAt = now + 300; rtLevelNow = RtLevels.Now(this); }
        return rtLevelNow;
    }
    internal void RtLevelPick(int level)
    {
        rtView = (int)RtBridge.ViewNone;
        RtLevels.Set(this, level);
        rtLevel = level;
        rtLevelAt = 0;
        rtMaster = true;
    }

    /// <summary>At the start, once the switches are read.</summary>
    private void RtLevelStart()
    {
        if (rtLevel is < RtLevels.Low or > RtLevels.Ultra) rtLevel = RtLevels.High;
        RtLevels.Set(this, rtLevel);
    }

    /// <summary>What ray tracing is at, in one line; warn.</summary>
    internal string RtSays(out bool warn)
    {
        warn = false;
        if (!rtMaster)
        {
            if (!rtHeldBack) return "";
            warn = true;
            return "It starts off this time: the last game with it on ended badly, before the rays had run for a minute, or lost the graphics card. Pick a quality to go on.";
        }
        if (!config.Enabled) return "Lightwarden is off.";
        if (!LwOn) return "It rests: the game's own picture is shown.";
        if (RtRests) return "It rests here: \"Path tracing\" is unticked for what you're doing (Simple page, \"Lightwarden in\").";
        warn = true;
        if (rt.Error.Length > 0) return "It can't run: the memory shared with the add-on couldn't be made (" + rt.Error + ").";
        if (AddonMinorNow == 0) return "It can't run: the ReShade add-on isn't running.";
        if (AddonMinorNow < MadeForAddon) return NeedsAddon;
        var answers = RtRead(out var r);
        warn = false;
        if (!answers) return "Waiting for the ReShade add-on.";
        var st = r.WorldStatus;
        var why = (st >> 8) & 255u;
        if ((st & 15u) == 3u || why != 0u) { warn = true; return "It stopped: " + RtWorldWhyText(why, r.WorldError) + ". It stays stopped until the game restarts."; }
        if (!config.Gi || !config.Ao) { warn = rtGi; if (rtGi) return "The bounced light needs \"Global illumination\" and \"Ambient occlusion\" on (Simple page): " + (config.Gi ? "the second is off." : config.Ao ? "the first is off." : "both are off."); }
        if ((st & 32u) != 0u) return "Getting this place ready: its models are being read. The game's own shadows show until then.";
        var being = RtLightLines().Any(l => l.Contains(": being made", StringComparison.Ordinal));
        if (being) return "Getting ready: its shaders are being made (the first time for up to a few minutes).";
        return (st & 15u) == 2u ? "Running." + RtCostText() : "Starting.";
    }
    private string RtCostText()
    {
        if (!config.GpuMeter || bridge is not { } b || AddonMinorNow < RtMeterAddon) return "";
        var ms = b.ProfMs(10);
        return ms > 0f && float.IsFinite(ms) ? $" {ms:0.0} ms of your card's time a frame." : "";
    }

    /// <summary>The card's own network for the rays' light.</summary>
    internal (string Name, string Why) RtNetwork() =>
        Card.Vendor == 0u || NvidiaNetworks ? ("Ray Reconstruction", "")
        : ("Ray Reconstruction", Card.Nvidia ? "It needs an RTX card. Our own filters do its work." : "It's NVIDIA's, for RTX cards. Our own filters do its work.");

    /// <summary>NVIDIA's networks run here.</summary>
    internal bool NvidiaNetworks => Card.Rtx;

    /// <summary>(Package 315) AMD's Ray Regeneration in place of NVIDIA's Ray Reconstruction (RX 9000 cards; the dry run on any).</summary>
    internal bool RtRegenOn => rtRegen && Card.Rx9000 || rtRegenDry;

    /// <summary>What ray reconstruction (or AMD's) is at, as the add-on says it ("" nothing to say).</summary>
    internal string RtNetworkSays(string whose = "Ray reconstruction")
    {
        foreach (var l in RtLightLines())
        {
            var t = l.Trim();
            if (!t.StartsWith(whose, StringComparison.OrdinalIgnoreCase)) continue;
            var i = t.IndexOf(": ", StringComparison.Ordinal);
            return i > 0 ? t[(i + 2)..] : t;
        }
        return "";
    }

    private sealed partial class BridgeWindow
    {
        private static readonly string[] RtLevelChoices = { "Off", "Low", "Medium", "High", "Ultra" };

        /// <summary>The one choice, on its own page and on the Simple page.</summary>
        internal static void DrawRtLevel(Plugin p, string id, float width)
        {
            var level = p.RtLevelNow();
            var at = !p.rtMaster ? 0 : level + 1;
            ImGui.SetNextItemWidth(width);
            if (Ui.BeginCombo("Path tracing" + id, at == 0 ? "Off" : RtLevels.Names[level]))
            {
                for (var i = 0; i < RtLevelChoices.Length; i++)
                {
                    if (ImGui.Selectable(RtLevelChoices[i] + "##rtlevel" + i + id, i == at)) { if (i == 0) p.rtMaster = false; else { p.RtLevelPick(i - 1); p.ActivityRaysMine(); } }
                    if (ImGui.IsItemHovered()) Ui.Tip(i == 0 ? "The picture as Lightwarden draws it without rays." : RtLevels.What[i - 1]);
                }
                ImGui.EndCombo();
            }
            if (ImGui.IsItemHovered())
                Ui.Tip("Shadows, reflections, water and bounced light from rays through the whole zone, not from what the screen shows. It needs a card with ray tracing (DirectX 12)."
                    + "\nCost: Heavy. On an RTX 4090 about 8 ms a frame at Ultra (2293 x 960 up to 3440 x 1440), and 2 to 4 GB of video memory."
                    + (at > 0 && level < RtLevels.Own ? "\nNow: " + RtLevels.What[level] : at > 0 ? "\nNow: switches of your own." : ""));
            var says = p.RtSays(out var warn);
            if (says.Length == 0) return;
            if (warn) WarnText(says);
            else { ImGui.PushTextWrapPos(0f); ImGui.TextDisabled(says); ImGui.PopTextWrapPos(); }
        }

        /// <summary>NVIDIA's or AMD's network in one box, by the card's own name for it.</summary>
        internal static void DrawRtNetwork(Plugin p, string id)
        {
            if (Card.Rx9000) { DrawRegen(p, id); return; }
            var (name, why) = p.RtNetwork();
            ImGui.BeginDisabled(!p.rtMaster || why.Length > 0);
            var on = p.rtRr && why.Length == 0;
            if (Ui.Checkbox(name + id, ref on)) { p.rtRr = on; if (on) p.DlssAgain(); }
            ImGui.EndDisabled();
            if (ImGui.IsItemHovered(RtGreyedToo)) Ui.Tip("NVIDIA's trained network takes the noise out of the rays' light and brings the picture to your screen's size in one go, in DLSS's place. "
                + "It needs NVIDIA DLSS as the upscaler, here and in the game's settings.\nCost: about as much as our own filters and DLSS together.");
            if (why.Length > 0 && p.rtMaster) { ImGui.PushTextWrapPos(0f); ImGui.TextDisabled(why); ImGui.PopTextWrapPos(); }
            if (why.Length > 0 || !on || !p.rtMaster) return;
            if (!DrawExtra(p, ExtraSet.Rr, id)) { ImGui.TextDisabled("Until then Lightwarden's own filters do its work."); return; }
            if (!p.LwOn) return;
            var says = p.RtNetworkSays();
            if (says.StartsWith("waiting", StringComparison.Ordinal) || says.StartsWith("stopped", StringComparison.Ordinal)) NoteText(name + ": " + says);
        }

        private const int RtRegenView = 9;
        private static void DrawRegen(Plugin p, string id)
        {
            var says = p.rtMaster && p.rtRegen && p.LwOn ? p.RtNetworkSays("Ray Regeneration") : "";
            ImGui.BeginDisabled(!p.rtMaster);
            if (Ui.Checkbox("Ray Regeneration" + id, ref p.rtRegen) && !p.rtRegen && p.rtGiView == RtRegenView) p.rtGiView = 0;
            ImGui.EndDisabled();
            if (ImGui.IsItemHovered(RtGreyedToo)) Ui.Tip("AMD's trained network takes the noise out of the rays' light; your upscaler comes after it as ever. For RX 9000 cards with Windows 11. "
                + "It was made without such a card: tell us how it looks.\nCost: by AMD's own numbers about 2.5 ms (RX 9070 XT, 1440p, upscaler on Quality)." + (says.Length > 0 ? "\nNow: " + says + "." : ""));
            if (!p.rtMaster || !p.rtRegen) return;
            if (id == "##rt2")
            {
                ImGui.Indent();
                Ui.Checkbox("Reflections too" + id, ref p.rtRegenRefl);
                if (ImGui.IsItemHovered()) Ui.Tip("Off: Lightwarden's own filters steady the reflections, and it has the bounced light alone.\nCost: about a fifth of it.");
                if (p.rtRegenRefl)
                {
                    Ui.Checkbox("Both in one go##rtregenone", ref p.rtRegenOne);
                    if (ImGui.IsItemHovered()) Ui.Tip("AMD's network runs once for the bounced light and the reflections together, not once for each. The bounced light then shows a frame later, moved along with what it lies on. "
                        + "Untick it if that light flickers or smears.\nCost: saves about 1.5 ms (RX 9070 XT, 1440p, upscaler on Quality), three times as much at 4K.");
                }
                var show = p.rtGiView == RtRegenView;
                if (Ui.Checkbox("Show what it is given (test)##rtregenshow", ref show)) p.rtGiView = show ? RtRegenView : 0;
                if (ImGui.IsItemHovered()) Ui.Tip("AMD's own picture of all it gets from Lightwarden, in place of the game's. A screenshot of it says what is wrong if the light flickers or smears.");
                ImGui.Unindent();
            }
            if (!DrawExtra(p, ExtraSet.Regen, id)) { ImGui.TextDisabled("Until then Lightwarden's own filters do its work."); return; }
            if (says.StartsWith("waiting", StringComparison.Ordinal) || says.StartsWith("stopped", StringComparison.Ordinal)) NoteText("Ray Regeneration: " + says + ".");
        }

        private static bool DrawRtPage(Plugin p, Configuration c)
        {
            const ImGuiSliderFlags kept = ImGuiSliderFlags.AlwaysClamp;
            const float w = 230f;
            DrawRtLevel(p, "##rtpage", w);
            ImGui.BeginDisabled(!p.rtMaster);
            Ui.Heading("What the rays do##rt2");
            var shadows = p.RtShadows;
            if (Ui.Checkbox("Shadows##rt2", ref shadows)) p.RtShadows = shadows;
            if (ImGui.IsItemHovered(RtGreyedToo)) Ui.Tip("From the sun, the moon, every lamp and every spell, as soft as each light is large. Off: the shadow maps, as without path tracing.");
            Ui.Checkbox("Reflections##rt2", ref p.rtRefl);
            if (ImGui.IsItemHovered(RtGreyedToo)) Ui.Tip("Floors, metal, glass and gear mirror what is really there, on screen or not. Off: what the screen shows, as without path tracing.");
            ImGui.BeginDisabled(!p.rtRefl);
            Ui.Checkbox("Water##rt2", ref p.rtReflWater);
            ImGui.EndDisabled();
            if (ImGui.IsItemHovered(RtGreyedToo)) Ui.Tip("Water mirrors the world the same way. Off: its mirror, as without path tracing. It goes with \"Reflections\".");
            Ui.Checkbox("Bounced light##rt2", ref p.rtGi);
            if (ImGui.IsItemHovered(RtGreyedToo)) Ui.Tip("Light that comes from walls, ground, leaves and the open sky, and the shade where it can't get to. It takes the place of the global illumination and the "
                + "ambient occlusion, which stay on for it.");
            Ui.Heading("The picture##rt2");
            DrawRtNetwork(p, "##rt2");
            DrawSizeNote(p);
            ImGui.BeginDisabled(!p.rtRr);
            ImGui.SetNextItemWidth(w);
            Ui.SliderFloat("Calmer where it is dim##rt2", ref p.rtRrCalm, 0f, 1f, p.rtRrCalm > 0f ? "%.2f" : "off", kept);
            ImGui.EndDisabled();
            if (ImGui.IsItemHovered(RtGreyedToo)) Ui.Tip("For grain that crawls in dark rooms and at night. Higher is calmer, and leaves more of a trail behind what moves in the dark.\nCost: none to measure.");
            ImGui.BeginDisabled(!p.rtRr || !p.rtRrKept || p.AddonMinorNow < RtCleanAddon);
            ImGui.SetNextItemWidth(w);
            p.rtRrClean = Math.Clamp(p.rtRrClean, 0, RtRrCleans.Length - 1);
            Ui.Combo("Filtered before ray reconstruction##rt2", ref p.rtRrClean, RtRrCleans, RtRrCleans.Length);
            ImGui.EndDisabled();
            if (ImGui.IsItemHovered(RtGreyedToo)) Ui.Tip("What NVIDIA's older filter, REBLUR, still smooths in the bounced light first. NVIDIA advises nothing: quicker, and nothing is smoothed twice, but the light "
                + "goes in grainier.\nCost: none; up to 0.5 ms less with nothing.");
            ImGui.EndDisabled();
            DrawMadeRow(p, "##rt2", w);
            ImGui.BeginDisabled(!p.rtMaster);
            Ui.Heading("To your taste##rt2");
            ImGui.SetNextItemWidth(w);
            Ui.SliderFloat("Bounced light's strength##rt2", ref p.rtGiStrength, 0f, 2f, "%.2f", kept);
            if (ImGui.IsItemHovered(RtGreyedToo)) Ui.Tip("1 is as much as the rays find.\nCost: none.");
            ImGui.SetNextItemWidth(w);
            Ui.SliderFloat("The sky's light##rt2", ref p.rtGiSky, 0f, 2f, "%.2f", kept);
            if (ImGui.IsItemHovered(RtGreyedToo)) Ui.Tip("How strongly the open sky lights what it sees. At 0 shade outdoors is much darker.\nCost: none.");
            ImGui.SetNextItemWidth(w);
            Ui.SliderFloat("The game's light in rooms##rt2", ref p.rtGiKeep, 0f, 1f, "%.2f", kept);
            if (ImGui.IsItemHovered(RtGreyedToo)) Ui.Tip("The game lights rooms and deep shade with a soft light from nowhere. At 0 only real light is left there, which is truer and darker.\nCost: none.");
            ImGui.SetNextItemWidth(w);
            Ui.SliderFloat("Fine creases##rt2", ref p.rtGiFine, 0f, 1f, "%.2f", kept);
            if (ImGui.IsItemHovered(RtGreyedToo)) Ui.Tip("Darkens the finest seams, folds and steps a little more.\nCost: next to nothing.");
            ImGui.SetNextItemWidth(w);
            Ui.SliderFloat("Softest lamp shadows on people##rt2", ref p.rtLampEdge, 0f, 3f, "%.2f", kept);
            if (ImGui.IsItemHovered(RtGreyedToo)) Ui.Tip("How soft a lamp's shadow on somebody is at the least. 0: only as soft as the lamp is large.\nCost: none to measure.");
            ImGui.SetNextItemWidth(w);
            Ui.SliderFloat("The haze takes the light of its place##rt2", ref p.rtHazeK, 0f, 1f, "%.2f", kept);
            if (ImGui.IsItemHovered(RtGreyedToo)) Ui.Tip("Greener in a wood, dark in a cave. 0: the game's one fog colour. It needs Lightwarden's fog.\nCost: none.");
            ImGui.SetNextItemWidth(w);
            Ui.SliderFloat("Thick mist lights itself##rt2", ref p.rtMistK, 0f, 2f, "%.2f", kept);
            if (ImGui.IsItemHovered(RtGreyedToo)) Ui.Tip("A lantern in thick mist gets a wide soft glow, and shafts of sun soften. 1 is as much as in real mist. It needs Lightwarden's fog.\nCost: none.");
            if (ImGui.SmallButton("These back to where they were##rt2"))
            {
                p.rtGiStrength = 1f; p.rtGiSky = 0.67f; p.rtGiKeep = 0.5f; p.rtGiFine = 0f; p.rtLampEdge = 0.3f; p.rtHazeK = 1f; p.rtMistK = 1f; p.rtRrCalm = 0f;
            }
            ImGui.EndDisabled();
            Ui.Heading("What it costs here##rt2");
            ImGui.BeginDisabled(!p.rtMaster || p.SweepRunning);
            if (ImGui.Button("Measure path tracing here (3 to 5 minutes)##rt2")) p.AskRtSweep(brief: true);
            ImGui.EndDisabled();
            if (ImGui.IsItemHovered(RtGreyedToo)) Ui.Tip("Tries every quality and switches each part off in turn. Then everything is as it was, and a table is saved to "
                + LwData.Shown + "\\reports. Stand still somewhere calm, leave the camera alone and keep the game in front.");
            if (p.RtSweepAsked && p.SweepStatus.Length > 0)
            {
                ImGui.PushTextWrapPos(0f);
                ImGui.TextDisabled(p.SweepStatus + (p.SweepFile.Length > 0 ? " Saved: " + System.IO.Path.GetFileName(p.SweepFile) : ""));
                ImGui.PopTextWrapPos();
            }
            ImGui.PushTextWrapPos(0f);
            ImGui.TextDisabled("In the chat, also from a macro: /lw pt switches path tracing on and off; /lw pt shadows, reflections, water or light one part.");
            ImGui.PopTextWrapPos();
            return false;
        }

        /// <summary>What Lightwarden does about the render size while path tracing or frame generation is on.</summary>
        internal static void DrawSizeNote(Plugin p)
        {
            if (p.SizeMovesText() is { Length: > 0 } moves) NoteText(moves);
            if (p.SizeHeldText() is not { Length: > 0 } held) return;
            ImGui.PushTextWrapPos(0f); ImGui.TextDisabled(held); ImGui.PopTextWrapPos();
        }

        /// <summary>Frame generation in one box, on the Ray tracing page and the Simple page (the rest: Tools > Upscaling).</summary>
        internal static void DrawMadeRow(Plugin p, string id, float width)
        {
            var old = p.AddonMinorNow < MadeForAddon;
            ImGui.BeginDisabled(old);
            if (Ui.Checkbox("Frame Generation" + id, ref p.rtMade) && p.rtMade) p.DlssAgain();
            ImGui.EndDisabled();
            if (ImGui.IsItemHovered(RtGreyedToo)) Ui.Tip("One more frame is made between every two of the game's. It looks smoother, but the game answers no faster. It needs Borderless Windowed; its other "
                + "settings, and who makes the frames, are under Tools > Upscaling.\nCost: on an RTX 4090 at 3440 x 1440 about 3 ms for each made frame.");
            if (old) { if (p.AddonMinorNow != 0) ImGui.TextDisabled(p.NeedsAddon); return; }
            if (p.madeHeldBack && !p.rtMade) WarnText("It starts off this time: the last game with it on ended badly, before it had run for a minute. Tick it to go on.");
            MadeRoomNote(p);
            if (!p.rtMade) return;
            if (!DrawExtra(p, p.MadeFiles, id)) return;
            DrawMadeTrial(p, id);
            var text = p.MadeText(out _);
            if (text.Length > 0) { ImGui.PushTextWrapPos(0f); ImGui.TextDisabled(text); ImGui.PopTextWrapPos(); }
        }
    }
}
