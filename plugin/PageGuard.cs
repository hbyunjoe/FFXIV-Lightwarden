using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Dalamud.Bindings.ImGui;

namespace Lightwarden;

internal static unsafe class PageGuard
{
    private struct Mark
    {
        public ImGuiWindow* Window;
        public ImGuiTabBar* TabBar;
        public ImGuiTable* Table;
        public int Windows, TreeDepth, Ids, ItemWidths, WrapPos;
        public int Groups, Disabled, Colors, StyleVars, ItemFlags, Focus, Fonts;
    }

    private static readonly HashSet<string> Said = new();
    private static bool off;

    private static Mark Take()
    {
        var g = ImGui.GetCurrentContext();
        var w = g.CurrentWindow;
        return new Mark
        {
            Window = w.Handle, TabBar = g.CurrentTabBar.Handle, Table = g.CurrentTable.Handle,
            Windows = g.CurrentWindowStack.Size, TreeDepth = w.DC.TreeDepth, Ids = w.IDStack.Size,
            ItemWidths = w.DC.ItemWidthStack.Size, WrapPos = w.DC.TextWrapPosStack.Size,
            Groups = g.GroupStack.Size, Disabled = g.DisabledStackSize, Colors = g.ColorStack.Size, StyleVars = g.StyleVarStack.Size,
            ItemFlags = g.ItemFlagsStack.Size, Focus = g.FocusScopeStack.Size, Fonts = g.FontStack.Size,
        };
    }

    private static void Unwind(ImGuiTable* table, ImGuiTabBar* tabBar, int tree, int ids, int groups, int disabled, int colors,
                               int styleVars, int itemFlags, int focus, int fonts)
    {
        var g = ImGui.GetCurrentContext();
        var w = g.CurrentWindow;
        for (var n = 0; n < 16 && g.CurrentTable.Handle != null && g.CurrentTable.Handle != table &&
                        (g.CurrentTable.OuterWindow.Handle == w.Handle || g.CurrentTable.InnerWindow.Handle == w.Handle); n++)
            ImGui.EndTable();
        for (var n = 0; n < 16 && g.CurrentTabBar.Handle != null && g.CurrentTabBar.Handle != tabBar; n++)
            ImGui.EndTabBar();
        w = g.CurrentWindow;
        for (var n = 0; n < 256 && w.DC.TreeDepth > tree; n++) ImGui.TreePop();
        for (var n = 0; n < 64 && g.GroupStack.Size > groups; n++) ImGui.EndGroup();
        for (var n = 0; n < 256 && w.IDStack.Size > ids; n++) ImGui.PopID();
        for (var n = 0; n < 64 && g.DisabledStackSize > disabled; n++) ImGui.EndDisabled();
        if (g.ColorStack.Size > colors) ImGui.PopStyleColor(g.ColorStack.Size - colors);
        for (var n = 0; n < 64 && g.ItemFlagsStack.Size > itemFlags; n++) ImGuiP.PopItemFlag();
        if (g.StyleVarStack.Size > styleVars) ImGui.PopStyleVar(g.StyleVarStack.Size - styleVars);
        for (var n = 0; n < 64 && g.FocusScopeStack.Size > focus; n++) ImGuiP.PopFocusScope();
        for (var n = 0; n < 16 && g.FontStack.Size > fonts; n++) ImGui.PopFont();
    }

    private static void Restore(in Mark m)
    {
        var g = ImGui.GetCurrentContext();
        for (var n = 0; n < 32 && g.CurrentWindowStack.Size > m.Windows; n++)
        {
            var size = g.CurrentWindowStack.Size;
            var top = g.CurrentWindowStack[size - 1];
            var s = top.StackSizesOnBegin;
            Unwind(null, m.TabBar, 0, 1, s.SizeOfGroupStack, s.SizeOfDisabledStack, s.SizeOfColorStack, s.SizeOfStyleVarStack,
                   s.SizeOfItemFlagsStack, s.SizeOfFocusScopeStack, s.SizeOfFontStack);
            if (g.CurrentWindowStack.Size < size) continue;
            var flags = g.CurrentWindow.Flags;
            if ((flags & ImGuiWindowFlags.Popup) != 0) ImGui.EndPopup();
            else if ((flags & ImGuiWindowFlags.ChildWindow) != 0) ImGui.EndChild();
            else ImGui.End();
        }
        if (g.CurrentWindow.Handle != m.Window) return;
        Unwind(m.Table, m.TabBar, m.TreeDepth, m.Ids, m.Groups, m.Disabled, m.Colors, m.StyleVars, m.ItemFlags, m.Focus, m.Fonts);
        var w = g.CurrentWindow;
        for (var n = 0; n < 64 && w.DC.ItemWidthStack.Size > m.ItemWidths; n++) ImGui.PopItemWidth();
        for (var n = 0; n < 64 && w.DC.TextWrapPosStack.Size > m.WrapPos; n++) ImGui.PopTextWrapPos();
    }

    private static bool Open(in Mark m)
    {
        var g = ImGui.GetCurrentContext();
        return g.CurrentWindowStack.Size != m.Windows || g.CurrentWindow.Handle != m.Window;
    }

    /// <summary>Draws a page; on an error, ImGui's state put back as it was before the page and the error returned (else null).</summary>
    public static Exception? Try(Func<bool> draw, out bool changed, out bool leftOpen)
    {
        changed = false; leftOpen = false;
        if (off) { changed = draw(); return null; }
        Mark m;
        try { m = Take(); }
        catch (Exception e)
        {
            off = true;
            Plugin.Log.Warning(e, "Lightwarden: the pages' guard can't read ImGui's state here: off for this session.");
            changed = draw();
            return null;
        }
        try
        {
            changed = draw();
            if (Open(m))
            {
                leftOpen = true;
                try { Restore(m); }
                catch (Exception r) { Plugin.Log.Warning(r, "Lightwarden: ending a window a page left open failed."); }
            }
            return null;
        }
        catch (Exception e)
        {
            try { Restore(m); }
            catch (Exception r) { Plugin.Log.Warning(r, "Lightwarden: putting the window back after a page's error failed."); }
            return e;
        }
    }

    /// <summary>Draws one page (where: its tab and name, for the message and the log).</summary>
    public static bool Draw(string where, Func<bool> draw)
    {
        var e = Try(draw, out var changed, out var leftOpen);
        if (leftOpen && Said.Add(where + "|open"))
            Plugin.Log.Warning($"Lightwarden: the page {where} left a window of its own open (a list or box begun and not ended); "
                + "it was ended for it and the rest of the window draws as before (said once).");
        if (e == null) return changed;
        var at = Where(e);
        var key = where + "|" + e.GetType().FullName + "|" + at;
        if (Said.Add(key))
            Plugin.Log.Error(e, $"Lightwarden: the page {where} hit an error ({at}); the page shows it and the rest of the window "
                + "draws as before (said once).");
        ImGui.PushTextWrapPos(0f);
        ImGui.TextColored(Ui.WarnColour, $"This page hit an error and stopped here: {e.GetType().Name}: {Trim(e.Message)} ({at}). "
            + "The other pages and tabs still work. Please report it on GitHub with a screenshot of this line, or with dalamud.log.");
        ImGui.PopTextWrapPos();
        return false;
    }

    private static string Where(Exception e)
    {
        try
        {
            foreach (var f in new StackTrace(e, true).GetFrames())
            {
                var m = f.GetMethod();
                if (m?.DeclaringType?.Namespace?.StartsWith("Lightwarden", StringComparison.Ordinal) != true) continue;
                var file = f.GetFileName();
                var line = f.GetFileLineNumber();
                var type = m.DeclaringType.Name;
                var plus = type.IndexOf('+');
                var name = $"in {(plus >= 0 ? type[(plus + 1)..] : type)}.{m.Name}";
                return file != null && line > 0 ? $"{name}, {Path.GetFileName(file)} line {line}" : name;
            }
        }
        catch {   }
        return "where: see the log";
    }

    private static string Trim(string s) => s.Length > 200 ? s[..200] + "..." : s;
}
