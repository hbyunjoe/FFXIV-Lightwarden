using Dalamud.Bindings.ImGui;

namespace Lightwarden;

// (plugin 1.133.1) Every option's tooltip goes through here, so all of them wrap at the same width. ImGui's own SetTooltip doesn't
// wrap: a long description was one line as wide as its text. Help() (Plugin.cs) wraps its own, narrower.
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
        var ch = ImGui.Checkbox(label, ref show);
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
}
