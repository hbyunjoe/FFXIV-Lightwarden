using System;
using System.Numerics;
using System.Threading.Tasks;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Textures.TextureWraps;
using SceneCameraManager = FFXIVClientStructs.FFXIV.Client.Graphics.Scene.CameraManager;

namespace Lightwarden;

public sealed unsafe partial class Plugin
{
    private Task<IDalamudTextureWrap>? upright;
    private bool uprightBroken;

    /// <summary>In GPose with the camera turned by more than 45 degrees.</summary>
    private int UprightTurn()
    {
        if (!config.Enabled || !config.Upright || uprightBroken || state != "GPose") return 0;
        var m = SceneCameraManager.Instance();
        if (m == null || m->CameraIndex < 0 || m->CameraIndex >= 14) return 0;
        var cam = m->CurrentCamera;
        if (cam == null || cam->RenderCamera == null) return 0;
        Matrix4x4 v = cam->RenderCamera->ViewMatrix;
        if (!float.IsFinite(v.M21) || !float.IsFinite(v.M22) || MathF.Abs(v.M21) <= MathF.Abs(v.M22)) return 0;
        return v.M21 > 0f ? 1 : -1;
    }

    private void DrawUpright()
    {
        var turn = 0;
        try { turn = UprightTurn(); } catch (Exception) {   }
        if (turn == 0) { UprightEnd(); return; }
        try
        {
            var view = ImGui.GetMainViewport();
            upright ??= Textures.CreateFromImGuiViewportAsync(new ImGuiViewportTextureArgs { ViewportId = view.ID, AutoUpdate = true, TakeBeforeImGuiRender = true }, "Lightwarden, upright");
            if (upright.IsFaulted) throw upright.Exception!.GetBaseException();
            if (!upright.IsCompletedSuccessfully) return;
            var tall = view.Size.Y * Math.Clamp(float.IsFinite(config.UprightSize) ? config.UprightSize : 0.5f, 0.2f, 0.95f);
            var size = new Vector2(tall * view.Size.Y / Math.Max(view.Size.X, 1f), tall);
            ImGui.SetNextWindowPos(view.Pos + new Vector2(view.Size.X - size.X - 24f, 24f), ImGuiCond.FirstUseEver);
            ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero); ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 1f); ImGui.PushStyleVar(ImGuiStyleVar.WindowRounding, 0f);
            var shown = ImGui.Begin("Lightwarden, upright###lwupright", ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.AlwaysAutoResize | ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoNav | ImGuiWindowFlags.NoDocking);
            ImGui.PopStyleVar(3);
            if (shown)
            {
                var p = ImGui.GetCursorScreenPos();
                var dl = ImGui.GetWindowDrawList();
                Vector2 a = p, b = p + new Vector2(size.X, 0f), d = p + size, e = p + new Vector2(0f, size.Y);
                if (turn > 0) dl.AddImageQuad(upright.Result.Handle, a, b, d, e, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0f));
                else dl.AddImageQuad(upright.Result.Handle, a, b, d, e, new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f));
                if (config.UprightThirds)
                    for (var i = 1; i < 3; i++)
                    {
                        var x = p.X + size.X * i / 3f; var y = p.Y + size.Y * i / 3f;
                        dl.AddLine(new Vector2(x, p.Y), new Vector2(x, p.Y + size.Y), 0x60FFFFFFu);
                        dl.AddLine(new Vector2(p.X, y), new Vector2(p.X + size.X, y), 0x60FFFFFFu);
                    }
                ImGui.Dummy(size);
            }
            ImGui.End();
        }
        catch (Exception ex)
        {
            uprightBroken = true;
            Log.Warning(ex, "Lightwarden: the upright preview couldn't be shown; it stays off until the next start.");
            UprightEnd();
        }
    }

    private void UprightEnd()
    {
        var t = upright;
        if (t == null) return;
        upright = null;
        if (t.IsCompletedSuccessfully) t.Result.Dispose();
        else t.ContinueWith(static x => { if (x.IsCompletedSuccessfully) x.Result.Dispose(); else _ = x.Exception; }, TaskScheduler.Default);
    }

    private sealed partial class BridgeWindow
    {
        private static bool DrawUprightBox(Plugin p, Configuration c)
        {
            var changed = Ui.Checkbox("Upright preview when the camera lies on its side##gpup", ref c.Upright);
            if (ImGui.IsItemHovered()) Ui.Tip("For portraits: turn GPose's camera by 90 degrees, and the picture shows upright in a small window that you can drag. \"Take picture\" and \"Export EXR\" never have it; "
                + "ReShade's own screenshots do.\nCost: Almost free, and nothing while the camera is upright.");
            if (!c.Upright) return changed;
            ImGui.Indent();
            ImGui.SetNextItemWidth(220);
            changed |= Ui.SliderFloat("Size##gpup", ref c.UprightSize, 0.2f, 0.95f, "%.2f");
            if (ImGui.IsItemHovered()) Ui.Tip("Its height, as a share of the screen's.");
            ImGui.SameLine();
            changed |= Ui.Checkbox("Thirds##gpup", ref c.UprightThirds);
            if (ImGui.IsItemHovered()) Ui.Tip("Lines at a third and two thirds, for the composition.");
            if (p.uprightBroken) NoteText("It couldn't be shown (see the Dalamud log); it stays off until the next start.");
            else if (p.state != "GPose") ImGui.TextDisabled("(it shows in GPose, once the camera is turned)");
            ImGui.Unindent();
            return changed;
        }
    }
}
