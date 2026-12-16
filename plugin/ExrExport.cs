using System;
using System.Diagnostics;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.ImGuiFileDialog;

namespace Lightwarden;

internal sealed class ExrBridge : IDisposable
{
    public const string MappingName = @"Local\Lightwarden.Exr.v1";
    private const int Size = 64;
    public const uint Magic = 0x5845574Cu, Version = 1;
    private const int OffMagic = 0, OffVersion = 4, OffRequest = 8, OffFlags = 12;
    private const int OffDone = 32, OffResult = 36, OffWidth = 40, OffHeight = 44, OffMs = 48, OffBusy = 52, OffLayers = 56;
    private const int OffLiveBuf = 28, OffLiveScene = 60;
    public const uint FlagLayers = 1, LayerDepth = 1, LayerNormals = 2;
    public const uint ResultOk = 1, ResultNoFolder = 2, ResultCopy = 3, ResultRead = 4, ResultWrite = 5, ResultNoSize = 6,
        ResultMemory = 7;

    private readonly MemoryMappedFile file;
    private readonly MemoryMappedViewAccessor view;

    public ExrBridge()
    {
        file = MemoryMappedFile.CreateOrOpen(MappingName, Size, MemoryMappedFileAccess.ReadWrite);
        view = file.CreateViewAccessor(0, Size, MemoryMappedFileAccess.ReadWrite);
        view.Write(OffMagic, Magic);
        view.Write(OffVersion, Version);
        Thread.MemoryBarrier();
    }

    private uint Read(int at) { var v = view.ReadUInt32(at); Thread.MemoryBarrier(); return v; }

    /// <summary>Asks for one; returns its number (never 0).</summary>
    public uint Ask(uint flags)
    {
        var next = Math.Max(Read(OffRequest), Read(OffDone)) + 1u;
        if (next == 0) next = 1;
        view.Write(OffFlags, flags);
        Thread.MemoryBarrier();
        view.Write(OffRequest, next);
        Thread.MemoryBarrier();
        return next;
    }

    public bool Done(uint request, out uint result, out uint width, out uint height, out uint ms, out uint layers)
    {
        result = width = height = ms = layers = 0;
        if (Read(OffDone) != request) return false;
        result = Read(OffResult); width = Read(OffWidth); height = Read(OffHeight); ms = Read(OffMs); layers = Read(OffLayers);
        return true;
    }

    public bool Busy(uint request) => Read(OffBusy) == request;

    /// <summary>The light buffer's size and the part of it an export saves, as the add-on last saw them (0: not yet).</summary>
    public (uint bw, uint bh, uint sw, uint sh) Live()
    {
        var b = Read(OffLiveBuf);
        var sc = Read(OffLiveScene);
        return (b & 0xFFFF, b >> 16, sc & 0xFFFF, sc >> 16);
    }

    public void Dispose()
    {
        try { view.Dispose(); } catch { }
        try { file.Dispose(); } catch { }
    }
}

public sealed partial class Plugin
{
    private ExrBridge? exr;
    private readonly FileDialogManager exrDialogs = new();
    private uint exrWaiting;
    private DateTime exrAskedAt, exrBusySince;
    private string exrName = "";
    private string exrDest = "";
    private volatile bool exrMoving;
    private sealed record ExrNote(string Text, bool Bad);
    private volatile ExrNote exrNote = new("", false);
    private bool exrAskedLayers;
    private uint exrLate;
    private string exrLateName = "", exrLateDest = "";
    private bool exrLateLayers;
    private string? exrPickedFolder;

    private static string ExrDefaultFolder()
        => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Lightwarden EXR");

    private string ExrFolderNow() => config.ExrFolder.Length > 0 ? config.ExrFolder : ExrDefaultFolder();

    private static string ExrLocalFile(uint request)
        => Path.Combine(Environment.GetEnvironmentVariable("LOCALAPPDATA") ?? "", "Lightwarden", "exr", $"lw-{request}.exr");

    private void ExrSay(string m, bool bad) => exrNote = new ExrNote(m, bad);

    private void ExrAsk()
    {
        if (exrWaiting != 0 || exrMoving) return;
        try
        {
            exr ??= new ExrBridge();
            exrDest = ExrFolderNow();
            exrName = "Lightwarden " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss") + ".exr";
            exrAskedLayers = config.ExrLayers;
            exrWaiting = exr.Ask(exrAskedLayers ? ExrBridge.FlagLayers : 0u);
            exrAskedAt = DateTime.UtcNow;
            exrBusySince = DateTime.MinValue;
            ExrSay("Saving...", false);
        }
        catch (Exception e)
        {
            exrWaiting = 0;
            ExrSay("Couldn't ask the add-on: " + e.Message, true);
        }
    }

    private void ExrFrame()
    {
        if (exr == null) return;
        if (exrLate != 0 && !exrMoving && exr.Done(exrLate, out var lr, out var lw, out var lh, out var lms, out var ll))
        {
            var late = exrLate;
            exrLate = 0;
            if (lr == ExrBridge.ResultOk)
                ExrMove(late, exrLateDest, exrLateName, lw, lh, lms, " (it arrived late)" + ExrLayersNote(ll, exrLateLayers));
        }
        if (exrWaiting == 0) return;
        var req = exrWaiting;
        if (!exr.Done(req, out var result, out var w, out var h, out var ms, out var layers))
        {
            var now = DateTime.UtcNow;
            if (exr.Busy(req)) { if (exrBusySince == DateTime.MinValue) exrBusySince = now; }
            if (exrBusySince == DateTime.MinValue && (now - exrAskedAt).TotalSeconds > 5)
            {
                ExrGiveUp();
                ExrSay("Nothing came back yet. It saves only while Lightwarden Tonemap runs in place of the game's tonemap: "
                    + "ReShade's "
                    + "effects on, Lightwarden Tonemap ticked, not \"The game's own picture\", and add-on 1.208 or later. "
                    + "If it turns up later it's still moved to your folder.", true);
            }
            else if (exrBusySince != DateTime.MinValue && (now - exrBusySince).TotalSeconds > 60)
            {
                ExrGiveUp();
                ExrSay("The add-on started but didn't finish within a minute. If it turns up later it's still moved to your "
                    + "folder.", true);
            }
            return;
        }
        exrWaiting = 0;
        if (result != ExrBridge.ResultOk)
        {
            ExrSay(result switch
            {
                ExrBridge.ResultNoFolder => "The add-on has no folder to write in (LOCALAPPDATA isn't set).",
                ExrBridge.ResultNoSize => "The picture had no usable size.",
                ExrBridge.ResultMemory => "Not enough memory for the copy.",
                ExrBridge.ResultRead => "The picture couldn't be read back from the graphics card.",
                ExrBridge.ResultWrite => "The file couldn't be written in %LOCALAPPDATA%\\Lightwarden\\exr.",
                _ => $"The add-on couldn't save it (code {result}).",
            }, true);
            return;
        }
        ExrMove(req, exrDest, exrName, w, h, ms, ExrLayersNote(layers, exrAskedLayers));
    }

    private static string ExrLayersNote(uint layers, bool asked)
    {
        if (!asked) return "";
        if ((layers & ExrBridge.LayerDepth) != 0 && (layers & ExrBridge.LayerNormals) != 0) return ", with depth and normals";
        if ((layers & ExrBridge.LayerDepth) != 0) return ", with depth (the normals weren't there this frame)";
        return " (depth and normals couldn't be made this frame: the beauty alone)";
    }

    private void ExrGiveUp()
    {
        exrLate = exrWaiting;
        exrLateDest = exrDest;
        exrLateName = exrName;
        exrLateLayers = exrAskedLayers;
        exrWaiting = 0;
    }

    private void ExrMove(uint req, string dir, string name, uint w, uint h, uint ms, string note)
    {
        var src = ExrLocalFile(req);
        exrMoving = true;
        ExrSay($"Moving it to {dir}...", false);
        Task.Run(() =>
        {
            try
            {
                Directory.CreateDirectory(dir);
                var dest = Path.Combine(dir, name);
                for (var i = 2; File.Exists(dest); i++)
                    dest = Path.Combine(dir, Path.GetFileNameWithoutExtension(name) + $" ({i}).exr");
                File.Move(src, dest);
                var mb = new FileInfo(dest).Length / (1024.0 * 1024.0);
                ExrSay($"Saved {Path.GetFileName(dest)}{note}: {w}x{h}, {mb:0} MB, written in {ms} ms.", false);
            }
            catch (Exception e)
            {
                ExrSay($"Saved, but it couldn't be moved to {dir} ({e.Message}). It's in {Path.GetDirectoryName(src)}.", true);
            }
            finally { exrMoving = false; }
        });
    }

    private bool DrawExrExport()
    {
        var changed = false;
        if (exrPickedFolder != null)
        {
            config.ExrFolder = exrPickedFolder;
            exrPickedFolder = null;
            changed = true;
        }
        ImGui.Separator();
        try { exr ??= new ExrBridge(); } catch {   }
        var busy = exrWaiting != 0 || exrMoving;
        if (busy) ImGui.BeginDisabled();
        if (ImGui.Button("Export EXR##exr")) ExrAsk();
        if (busy) ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            Ui.Tip("Saves the picture before Lightwarden's tonemap as a 16-bit float EXR: linear light, nothing clipped, for grading "
                + "elsewhere. Lightwarden Light and the pre-tonemap bloom, diffusion and halation are in it; depth of field, lens, "
                + "grade and UI aren't.\nCost: none until pressed; a short hitch while it's copied.");
        ImGui.SameLine();
        if (ImGui.Button("Choose folder##exr"))
        {
            var start = ExrFolderNow();
            if (!Directory.Exists(start)) start = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
            exrDialogs.OpenFolderDialog("Where EXR files go",
                (ok, path) => { if (ok && !string.IsNullOrEmpty(path)) exrPickedFolder = path; }, start);
        }
        ImGui.SameLine();
        if (ImGui.Button("Open folder##exr"))
        {
            try
            {
                var d = ExrFolderNow();
                Directory.CreateDirectory(d);
                Process.Start(new ProcessStartInfo { FileName = d, UseShellExecute = true });
            }
            catch { ExrSay("The folder couldn't be opened.", true); }
        }
        if (config.ExrFolder.Length > 0)
        {
            ImGui.SameLine();
            if (ImGui.SmallButton("Default##exr")) { config.ExrFolder = ""; changed = true; }
            if (ImGui.IsItemHovered()) Ui.Tip("Back to " + ExrDefaultFolder());
        }
        changed |= Ui.Checkbox("Depth and normals too##exr", ref config.ExrLayers);
        if (ImGui.IsItemHovered())
            Ui.Tip("Adds the same frame's depth (metres from the camera) and world normals as layers \"depth\" and \"normal\". "
                + "The file is about 2.5x larger.\nCost: none until Export; then one small pass.");
        ImGui.TextDisabled("To: " + ExrFolderNow());
        if (exr != null)
        {
            var (bw, bh, sw, sh) = exr.Live();
            if (bw > 0 && sw > 0 && (sw < bw || sh < bh))
                Ui.Warn($"Upscaling is on: an export is the render size ({sw}x{sh} of {bw}x{bh}), before the upscaler and not "
                    + "anti-aliased. For stills, use DLAA or 100 % render size.");
        }
        var n = exrNote;
        if (n.Text.Length > 0)
        {
            ImGui.PushTextWrapPos(0f);
            if (n.Bad) ImGui.TextColored(Ui.WarnColour, n.Text);
            else ImGui.TextDisabled(n.Text);
            ImGui.PopTextWrapPos();
        }
        exrDialogs.Draw();
        return changed;
    }
}
