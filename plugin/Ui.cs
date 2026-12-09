using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace Lightwarden;

// (plugin 1.133.1) Every option's tooltip goes through here, so all of them wrap at the same width. ImGui's own SetTooltip doesn't
// wrap: a long description was one line as wide as its text. Help() (Plugin.cs) wraps its own, narrower.
// (1.207.4) The window's search: every checkbox, slider, combo, collapsing header and tree node goes through the wrappers below
// (the same arguments as ImGui's), which do nothing extra in the window but two things. While the index is built (a hidden window
// draws each page once, with a copy of the settings where every box is ticked, so options under a box are found too) each one
// notes its label and where it is: the tab, the page, the headers it sits under and the last box before it. And when a result
// is picked, the tabs are selected, its headers opened, the window scrolled to it and a frame flashed round it.
internal static class Ui
{
    // (1.134) the page being drawn ("" = all of a function); a part of a tab's function is drawn when its page is
    public static string Page = "";
    public static bool Pg(string page) => Page.Length == 0 || Page == page;

    // (1.134) experimental options: drawn when on, or when "Show experimental options" is ticked; counted for the page's foot
    public static bool ShowExp;
    public static int ExpHidden, ExpSeen;
    public static bool Exp(bool on)
    {
        ExpSeen++;
        if (on || ShowExp) return true;
        ExpHidden++;
        return false;
    }
    public static bool ExpFoot(ref bool show)
    {
        if (ExpSeen == 0) return false;
        ImGui.Separator();
        var label = show || ExpHidden == 0 ? "Show experimental options###lwexp"
                                           : $"Show experimental options ({ExpHidden} hidden on this page)###lwexp";
        var ch = Checkbox(label, ref show);
        if (ImGui.IsItemHovered()) Tip("Options marked \"(experimental)\" are hidden while they are off. Tick this to show them all, in place, on every page.");
        if (ch) ShowExp = show;
        return ch;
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

    // ---------------------------------------------------------------------------------------------------------------- search
    /// <summary>One thing the search can find: its tab and page, the headers to open, its label, and the box it sits under.</summary>
    public sealed record Hit(string Top, string Sub, string[] Path, string Label, string Shown, string Under, string Kind);

    public static string Top = "", Sub = "";          // the tab and page being drawn
    private static readonly List<string> path = new();   // the collapsing header and tree nodes it sits under (their full labels)
    private static readonly List<bool> treeOpen = new();   // per TreeNode call that returned true: whether it added to the path
    private static string lastBox = "";                  // the last checkbox's label on this page, shown with the sliders after it
    public static bool Indexing;                         // the hidden window's pass
    public static List<Hit> Index = new();
    private static readonly HashSet<string> indexed = new();
    public static Hit? Seek;                             // a picked result, until it's reached (or 90 frames)
    public static int SeekFrames;
    private static string flashKey = "";
    private static long flashUntil;

    /// <summary>A page starts: where it is, and nothing above it yet.</summary>
    public static void At(string top, string sub)
    {
        Top = top; Sub = sub;
        path.Clear(); treeOpen.Clear(); lastBox = "";
    }

    public static void IndexBegin() { Index = new List<Hit>(); indexed.Clear(); }

    /// <summary>The label as shown: without its "##id" part.</summary>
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

    // the same item: by its "##id" part when it has one (a label's words can change, its id doesn't)
    private static string Id(string label) { var i = label.IndexOf("##", StringComparison.Ordinal); return i >= 0 ? label[i..] : label; }
    private static bool Same(string a, string b) => a == b || (a.Contains("##") && Id(a) == Id(b));
    private static bool Here(string label) => Seek is { } s && s.Top == Top && s.Sub == Sub && Same(s.Label, label);

    // after an item: the picked one scrolled to and flashed
    private static void After(string label)
    {
        if (Indexing || (Seek == null && flashUntil == 0)) return;   // (nothing to do on an ordinary frame: no strings made)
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

    // a header or node the picked result sits under is opened; in the index pass every one is
    private static void OpenIfNeeded(string label)
    {
        if (Indexing) { ImGui.SetNextItemOpen(true, ImGuiCond.Always); return; }
        if (Seek is { } s && s.Top == Top && s.Sub == Sub && (Same(s.Label, label) || s.Path.Any(h => Same(h, label))))
            ImGui.SetNextItemOpen(true, ImGuiCond.Always);
    }

    /// <summary>Called once a frame: a pick that wasn't reached in time is dropped (it may be under a box that's off).</summary>
    public static void SeekTick()
    {
        if (Seek == null) return;
        if (++SeekFrames > 90) Seek = null;
    }

    /// <summary>Tab item flags: selected while a picked result is on that tab.</summary>
    public static ImGuiTabItemFlags TabFlags(string top, string sub) =>
        Seek is { } s && s.Top == top && (sub.Length == 0 || s.Sub == sub) ? ImGuiTabItemFlags.SetSelected : ImGuiTabItemFlags.None;

    // ------------------------------------------------------------------------------------- the wrappers (ImGui's own arguments)
    public static bool Checkbox(string label, ref bool v)
    {
        Note(label, "box");
        var r = ImGui.Checkbox(label, ref v);
        if (Indexing) { var s = Shown(label); if (s.Length > 1) lastBox = s; }
        After(label);
        return r;
    }

    public static bool SliderFloat(string label, ref float v, float vMin, float vMax, string? format = null, ImGuiSliderFlags flags = ImGuiSliderFlags.None)
    {
        Note(label, "slider");
        var r = format == null ? ImGui.SliderFloat(label, ref v, vMin, vMax, flags: flags) : ImGui.SliderFloat(label, ref v, vMin, vMax, format, flags);
        After(label);
        return r;
    }

    public static bool SliderInt(string label, ref int v, int vMin, int vMax, string? format = null, ImGuiSliderFlags flags = ImGuiSliderFlags.None)
    {
        Note(label, "slider");
        var r = format == null ? ImGui.SliderInt(label, ref v, vMin, vMax, flags: flags) : ImGui.SliderInt(label, ref v, vMin, vMax, format, flags);
        After(label);
        return r;
    }

    public static bool Combo(string label, ref int current, string[] items, int popupMaxHeightInItems = -1)
    {
        Note(label, "list");
        var r = ImGui.Combo(label, ref current, items, popupMaxHeightInItems);
        After(label);
        return r;
    }

    public static bool Combo(string label, ref int current, string itemsSeparatedByZeros, int popupMaxHeightInItems = -1)
    {
        Note(label, "list");
        var r = ImGui.Combo(label, ref current, itemsSeparatedByZeros, popupMaxHeightInItems);
        After(label);
        return r;
    }

    public static bool BeginCombo(string label, string previewValue, ImGuiComboFlags flags = ImGuiComboFlags.None)
    {
        Note(label, "list");
        var r = ImGui.BeginCombo(label, previewValue, flags);
        if (!r) After(label);   // (open, the current window is its list: the frame and the scroll would go there)
        return r;
    }

    public static bool CollapsingHeader(string label, ImGuiTreeNodeFlags flags = ImGuiTreeNodeFlags.None)
    {
        // (a collapsing header has no end: it is the section until the next one)
        path.Clear(); treeOpen.Clear();
        Note(label, "section");
        OpenIfNeeded(label);
        var r = ImGui.CollapsingHeader(label, flags);
        After(label);
        path.Add(label);
        return r;
    }

    public static bool TreeNode(string label)
    {
        Note(label, "section");
        OpenIfNeeded(label);
        var r = ImGui.TreeNode(label);
        After(label);
        if (r) { path.Add(label); treeOpen.Add(true); }
        return r;
    }

    public static bool TreeNodeEx(string label, ImGuiTreeNodeFlags flags = ImGuiTreeNodeFlags.None)
    {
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

    /// <summary>(1.207.4) A heading line between groups of a page, in place of nesting them: found by the search too.</summary>
    public static void Heading(string text, string? tip = null)
    {
        ImGui.Spacing();
        Note(text, "section");
        ImGui.TextColored(new Vector4(0.95f, 0.8f, 0.45f, 1f), Shown(text));
        if (tip != null && ImGui.IsItemHovered()) Tip(tip);   // (its own tooltip: the line under it would be the item hovered after)
        After(text);
        ImGui.Separator();
        lastBox = "";
    }
}
