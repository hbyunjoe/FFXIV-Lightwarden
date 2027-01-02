using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace Lightwarden;

internal static class Ui
{
    public static string Page = "";
    public static bool Pg(string page) => Page.Length == 0 || Page == page;

    public static bool ShowExp;
    public static int ExpHidden, ExpSeen;
    public static bool Exp(bool on)
    {
        ExpSeen++;
        if (!on && Seek is { } s && SeekFrames > 4 && s.Top == Top && s.Sub == Sub) opened.Add(Top + "|" + Sub);
        if (on || ShowExp || opened.Contains(Top + "|" + Sub)) return true;
        ExpHidden++;
        return false;
    }
    public static bool ExpFoot(ref bool show)
    {
        SectionEnds();
        if (ExpSeen == 0) return false;
        ImGui.Separator();
        var label = show || ExpHidden == 0 ? "Show every option###lwexp"
                                           : $"Show every option ({ExpHidden} hidden on this page)###lwexp";
        whole = true;
        var ch = Checkbox(label, ref show);
        if (ImGui.IsItemHovered()) Tip("All the finer adjustments, in their places on every page. The search above finds them all the same, and one that you change stays in view.");
        if (ch) ShowExp = show;
        return ch;
    }

    private static readonly HashSet<string> pinned = new();
    private static readonly HashSet<string> opened = new();

    private static bool whole = true;
    private static bool hid;
    private static (string Text, string? Tip)? waits;
    private static string section = "";
    private static int drawn;
    private static readonly Dictionary<string, int> drawnWas = new();
    public static HashSet<string> Kept = new();
    private static bool sought;
    private static bool All => whole || sought || ShowExp || Indexing;
    private static void SectionEnds() { if (section.Length > 0 && !All) drawnWas[section] = drawn; section = ""; drawn = 0; waits = null; hid = false; sought = false; }
    private static void Drawn() { hid = false; drawn++; if (waits is { } w) { waits = null; HeadingNow(w.Text, w.Tip); } }
    /// <summary>What a page draws without the wrappers.</summary>
    public static bool Gone => hid && !All;
    /// <summary>A part of a page whose options all belong there (a ReShade effect's own).</summary>
    public readonly ref struct Part
    {
        private readonly bool was;
        public Part() { was = whole; if (!All) Drawn(); whole = true; }
        public void Dispose() { whole = was; hid = false; }
    }
    /// <summary>After an option.</summary>
    private static void Changed(string label, bool r)
    {
        if (!r || Indexing || whole || UiMain.Labels.Contains(label) || Kept.Contains(label)) return;
        Kept = new HashSet<string>(Kept) { label };
    }

    /// <summary>One of the finer options, not to be drawn now.</summary>
    private static bool Skip(string label)
    {
        if (Indexing) { hid = false; return false; }
        var shows = whole || sought ? !UiFine.Labels.Contains(label) : UiMain.Labels.Contains(label) || Kept.Contains(label);
        if (ShowExp) { hid = false; if (!shows) ExpSeen++; return false; }
        if (!shows && Seek is { } s && s.Top == Top && s.Sub == Sub && (Same(s.Label, label) || s.Path.Any(h => Same(h, label)))) pinned.Add(label);
        if (shows || pinned.Contains(label)) { Drawn(); return false; }
        hid = true;
        ExpSeen++;
        ExpHidden++;
        var at = ImGui.GetCursorScreenPos();
        var beside = at.Y < ImGui.GetItemRectMax().Y - 1f && at.X > ImGui.GetItemRectMin().X;
        ImGui.Dummy(Vector2.Zero);
        if (!beside) ImGui.SetCursorScreenPos(at);
        return true;
    }

    public static void Tip(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        ImGui.BeginTooltip();
        ImGui.PushTextWrapPos(ImGui.GetFontSize() * 46f);
        ImGui.TextUnformatted(text);
        ImGui.PopTextWrapPos();
        ImGui.EndTooltip();
    }

    /// <summary>One thing the search can find.</summary>
    public sealed record Hit(string Top, string Sub, string[] Path, string Label, string Shown, string Under, string Kind);

    public static string Top = "", Sub = "";
    private static readonly List<string> path = new();
    private static readonly List<bool> treeOpen = new();
    private static string lastBox = "";
    public static bool Indexing;
    public static List<Hit> Index = new();
    private static readonly HashSet<string> indexed = new();
    public static Hit? Seek;
    public static int SeekFrames;
    private static string flashKey = "";
    private static long flashUntil;

    /// <summary>A page starts.</summary>
    public static void At(string top, string sub)
    {
        Top = top; Sub = sub;
        path.Clear(); treeOpen.Clear(); lastBox = "";
        SectionEnds();
        whole = top.Length == 0 || UiMain.Whole.Contains(sub.Length > 0 ? top + " > " + sub : top);
    }

    public static void IndexBegin() { Index = new List<Hit>(); indexed.Clear(); }

    /// <summary>The label as shown.</summary>
    public static string Shown(string label)
    {
        var i = label.IndexOf("##", StringComparison.Ordinal);
        return (i >= 0 ? label[..i] : label).Trim();
    }

    private static void Note(string label, string kind)
    {
        if (!Indexing) return;
        var shown = Shown(label);
        if (shown.Length < 2) return;
        var key = Top + "|" + Sub + "|" + label;
        if (!indexed.Add(key)) return;
        Index.Add(new Hit(Top, Sub, path.ToArray(), label, shown, kind == "box" ? "" : lastBox, kind));
    }

    private static string Id(string label) { var i = label.IndexOf("##", StringComparison.Ordinal); return i >= 0 ? label[i..] : label; }
    private static bool Same(string a, string b) => a == b || (a.Contains("##") && Id(a) == Id(b));
    private static bool Here(string label) => Seek is { } s && s.Top == Top && s.Sub == Sub && Same(s.Label, label);

    private static void After(string label)
    {
        if (Indexing || (Seek == null && flashUntil == 0)) return;
        var key = Top + "|" + Sub + "|" + Id(label);
        if (Here(label))
        {
            ImGui.SetScrollHereY(0.3f);
            flashKey = key;
            flashUntil = Environment.TickCount64 + 2000;
            Seek = null;
        }
        if (flashUntil != 0 && flashKey == key)
        {
            var left = flashUntil - Environment.TickCount64;
            if (left <= 0) { flashUntil = 0; return; }
            var a = Math.Clamp(left / 600f, 0f, 1f);
            var pad = new Vector2(3f, 2f);
            ImGui.GetWindowDrawList().AddRect(ImGui.GetItemRectMin() - pad, ImGui.GetItemRectMax() + pad,
                ImGui.GetColorU32(new Vector4(1f, 0.78f, 0.25f, a)), 3f, ImDrawFlags.None, 2f);
        }
    }

    private static void OpenIfNeeded(string label)
    {
        if (Indexing) { ImGui.SetNextItemOpen(true, ImGuiCond.Always); return; }
        if (Seek is { } s && s.Top == Top && s.Sub == Sub && (Same(s.Label, label) || s.Path.Any(h => Same(h, label))))
            ImGui.SetNextItemOpen(true, ImGuiCond.Always);
    }

    /// <summary>Called once a frame.</summary>
    public static void SeekTick()
    {
        if (Seek == null) return;
        if (++SeekFrames > 90) Seek = null;
    }

    /// <summary>Tab item flags.</summary>
    public static ImGuiTabItemFlags TabFlags(string top, string sub) =>
        Seek is { } s && s.Top == top && (sub.Length == 0 || s.Sub == sub) ? ImGuiTabItemFlags.SetSelected : ImGuiTabItemFlags.None;

    public static bool Checkbox(string label, ref bool v)
    {
        if (Skip(label)) return false;
        Note(label, "box");
        var r = ImGui.Checkbox(label, ref v);
        if (Indexing) { var s = Shown(label); if (s.Length > 1) lastBox = s; }
        Changed(label, r);
        After(label);
        return r;
    }

    public static bool SliderFloat(string label, ref float v, float vMin, float vMax, string? format = null, ImGuiSliderFlags flags = ImGuiSliderFlags.None)
    {
        if (Skip(label)) return false;
        Note(label, "slider");
        var r = format == null ? ImGui.SliderFloat(label, ref v, vMin, vMax, flags: flags) : ImGui.SliderFloat(label, ref v, vMin, vMax, format, flags);
        Changed(label, r);
        After(label);
        return r;
    }

    public static bool SliderInt(string label, ref int v, int vMin, int vMax, string? format = null, ImGuiSliderFlags flags = ImGuiSliderFlags.None)
    {
        if (Skip(label)) return false;
        Note(label, "slider");
        var r = format == null ? ImGui.SliderInt(label, ref v, vMin, vMax, flags: flags) : ImGui.SliderInt(label, ref v, vMin, vMax, format, flags);
        Changed(label, r);
        After(label);
        return r;
    }

    public static bool Combo(string label, ref int current, string[] items, int popupMaxHeightInItems = -1)
    {
        if (Skip(label)) return false;
        Note(label, "list");
        var r = ImGui.Combo(label, ref current, items, popupMaxHeightInItems);
        Changed(label, r);
        After(label);
        return r;
    }

    public static bool Combo(string label, ref int current, string itemsSeparatedByZeros, int popupMaxHeightInItems = -1)
    {
        if (Skip(label)) return false;
        Note(label, "list");
        var r = ImGui.Combo(label, ref current, itemsSeparatedByZeros, popupMaxHeightInItems);
        Changed(label, r);
        After(label);
        return r;
    }

    public static bool BeginCombo(string label, string previewValue, ImGuiComboFlags flags = ImGuiComboFlags.None)
    {
        if (Skip(label)) return false;
        Note(label, "list");
        var r = ImGui.BeginCombo(label, previewValue, flags);
        if (!r) After(label);
        return r;
    }

    public static bool CollapsingHeader(string label, ImGuiTreeNodeFlags flags = ImGuiTreeNodeFlags.None)
    {
        path.Clear(); treeOpen.Clear();
        if (Skip(label)) return false;
        Note(label, "section");
        OpenIfNeeded(label);
        var r = ImGui.CollapsingHeader(label, flags);
        After(label);
        path.Add(label);
        return r;
    }

    public static bool TreeNode(string label)
    {
        if (Skip(label)) return false;
        Note(label, "section");
        OpenIfNeeded(label);
        var r = ImGui.TreeNode(label);
        After(label);
        if (r) { path.Add(label); treeOpen.Add(true); }
        return r;
    }

    public static bool TreeNodeEx(string label, ImGuiTreeNodeFlags flags = ImGuiTreeNodeFlags.None)
    {
        if (Skip(label)) return false;
        Note(label, "section");
        OpenIfNeeded(label);
        var r = ImGui.TreeNodeEx(label, flags);
        After(label);
        if (r && (flags & ImGuiTreeNodeFlags.NoTreePushOnOpen) == 0) { path.Add(label); treeOpen.Add(true); }
        return r;
    }

    public static void TreePop()
    {
        ImGui.TreePop();
        if (treeOpen.Count > 0) { treeOpen.RemoveAt(treeOpen.Count - 1); if (path.Count > 0) path.RemoveAt(path.Count - 1); }
    }

    /// <summary>Every warning's colour.</summary>
    public static readonly Vector4 WarnColour = new(1f, 0.36f, 0.32f, 1f);

    /// <summary>(Dec 13, his ask) a note about a setting to match in the game (the upscaler), not a fault.</summary>
    public static readonly Vector4 NoteColour = new(1f, 0.9f, 0.3f, 1f);

    /// <summary>A warning line, wrapped, in WarnColour.</summary>
    public static void Warn(string text)
    {
        ImGui.PushTextWrapPos(0f);
        ImGui.TextColored(WarnColour, text);
        ImGui.PopTextWrapPos();
    }

    /// <summary>A heading line between groups of a page, in place of nesting them.</summary>
    public static void Heading(string text, string? tip = null)
    {
        if (whole && !ShowExp && !Indexing && UiFine.Labels.Contains(text)) { Skip(text); return; }
        SectionEnds();
        section = Top + "|" + Sub + "|" + text;
        if (Here(text) && !Indexing) opened.Add(section);
        sought = opened.Contains(section);
        if (!All && !(drawnWas.TryGetValue(section, out var n) && n > 0)) { waits = (text, tip); hid = true; return; }
        HeadingNow(text, tip);
    }
    private static void HeadingNow(string text, string? tip)
    {
        ImGui.Spacing();
        Note(text, "section");
        ImGui.TextColored(new Vector4(0.95f, 0.8f, 0.45f, 1f), Shown(text));
        if (tip != null && ImGui.IsItemHovered()) Tip(tip);
        After(text);
        ImGui.Separator();
        lastBox = "";
    }

    public static void SameLine(float at = 0f, float spacing = -1f) { if (!Gone) ImGui.SameLine(at, spacing); }
    public static void Separator() { if (!Gone) ImGui.Separator(); }
    public static void Spacing() { if (!Gone) ImGui.Spacing(); }
    private static bool Long(string t) { var left = ImGui.GetContentRegionAvail().X; return left > 160f && ImGui.CalcTextSize(t).X > left; }
    public static void TextDisabled(string t)
    {
        if (Gone) return;
        var wrap = Long(t);
        if (wrap) ImGui.PushTextWrapPos(0f);
        ImGui.TextDisabled(t);
        if (wrap) ImGui.PopTextWrapPos();
    }
    public static void TextUnformatted(string t)
    {
        if (Gone) return;
        var wrap = Long(t);
        if (wrap) ImGui.PushTextWrapPos(0f);
        ImGui.TextUnformatted(t);
        if (wrap) ImGui.PopTextWrapPos();
    }
    public static void TextWrapped(string t) { if (!Gone) ImGui.TextWrapped(t); }
    public static void TextColored(Vector4 c, string t) { if (!Gone) ImGui.TextColored(c, t); }
    public static void BulletText(string t) { if (!Gone) ImGui.BulletText(t); }
    /// <summary>A section's own reset ("Reset GI") stays where the section does; a plain "Reset" goes with its option.</summary>
    private static bool Own(string label) => drawn > 0 && label.StartsWith("Reset ", StringComparison.Ordinal);
    public static bool SmallButton(string label) => (!Gone || Own(label)) && ImGui.SmallButton(label);
    public static bool Button(string label) => !Gone && ImGui.Button(label);
    public static bool Button(string label, Vector2 size) => !Gone && ImGui.Button(label, size);
    public static bool RadioButton(string label, bool on)
    {
        if (Skip(label)) return false;
        var r = ImGui.RadioButton(label, on);
        Changed(label, r);
        return r;
    }
    /// <summary>An option made without the wrappers above (a list with its own rows, a colour).</summary>
    public static bool Shows(string label) => !Skip(label);
}
