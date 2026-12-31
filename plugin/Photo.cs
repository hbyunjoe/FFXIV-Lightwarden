using System;
using System.Diagnostics;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.ClientState.Keys;
using FFXIVClientStructs.FFXIV.Client.Graphics.PostEffect;
using FFXIVClientStructs.FFXIV.Client.Graphics.Render;

namespace Lightwarden;

internal sealed class PictureBridge : IDisposable
{
    public const string MappingName = @"Local\Lightwarden.Picture.v1";
    private const int Size = 128;
    private const uint Magic = 0x4350574Cu, Version = 1;
    public const uint Picture = 1, Exr = 2, FlagHdr = 1, FlagSum = 2, FlagLayers = 4;
    private readonly MemoryMappedFile file;
    private readonly MemoryMappedViewAccessor view;

    public PictureBridge()
    {
        file = MemoryMappedFile.CreateOrOpen(MappingName, Size, MemoryMappedFileAccess.ReadWrite);
        view = file.CreateViewAccessor(0, Size, MemoryMappedFileAccess.ReadWrite);
        view.Write(0, Magic); view.Write(4, Version);
        Thread.MemoryBarrier();
    }
    private uint Read(int at) { var v = view.ReadUInt32(at); Thread.MemoryBarrier(); return v; }

    /// <summary>Asks for one; returns its number (never 0).</summary>
    public uint Ask(uint kinds, uint flags, uint format, uint quality, float clean)
    {
        var next = Math.Max(Read(8), Read(64)) + 1u;
        if (next == 0) next = 1;
        view.Write(12, kinds); view.Write(16, flags); view.Write(20, format); view.Write(24, quality); view.Write(28, 0u); view.Write(32, clean);
        Thread.MemoryBarrier();
        view.Write(8, next);
        Thread.MemoryBarrier();
        return next;
    }
    public void Cancel(uint request) => view.Write(28, request);
    public bool Busy(uint request) => Read(84) == request;
    /// <summary>What became of its grain (package 233).</summary>
    public uint Cleaned() => Read(108);
    /// <summary>What it is at.</summary>
    public (uint Step, uint Done, uint Of) Stage() { var v = Read(88); return (v & 255u, v >> 8 & 255u, v >> 16); }
    public bool Done(uint request, out uint result, out uint w, out uint h, out uint ms, out uint wrote, out uint error)
    {
        result = w = h = ms = wrote = error = 0;
        if (Read(64) != request) return false;
        result = Read(68); w = Read(72); h = Read(76); ms = Read(80); wrote = Read(92); error = Read(96);
        return true;
    }
    /// <summary>Whether the output is HDR now; how many frames the add-on has counted (0: it isn't there).</summary>
    public (bool Hdr, uint Frames) Live() => ((Read(100) & 1u) != 0u, Read(104));
    public void Dispose()
    {
        try { view.Dispose(); } catch { }
        try { file.Dispose(); } catch { }
    }
}

public sealed unsafe partial class Plugin
{
    internal const uint PictureAddon = 40002, CleanAddon = 40003, WebpAddon = 40013;
    private enum PicStep { None, Full, Sum, Save }
    private PictureBridge? pic;
    private PicStep picStep;
    private uint picKinds, picRequest;
    private int picScale = 1, picFrames;
    private bool picSum, picHdr, picPlain, picLens, picNear, picClean, picTake, picRelease, picKeyDown, picBegun, picStackHeld, picWriting;
    private uint picFormat;
    private const int WebpMost = 16383;
    private static bool PicWebpFits(int scale) { var (w, h) = ScreenSize(); return w * scale <= WebpMost && h * scale <= WebpMost; }
    private Vector2 picScreen;
    private long picAt;
    private int picStill;
    private string picName = "", picDest = "";
    private volatile bool picMoving;
    private volatile ExrNote picNote = new("", false);
    private void PicSay(string m, bool bad = false) => picNote = new ExrNote(m, bad);

    /// <summary>A picture's frames are being added up, or its sum is held for it (the stack goes by it: Plugin.cs).</summary>
    private bool PicSums => picSum && picStep is PicStep.Sum or PicStep.Save;
    /// <summary>(Package 324) Such a picture is larger than the screen.</summary>
    private bool PicFiner => picScale > 1 && picSum && picStep is PicStep.Sum or PicStep.Save;
    private uint PicFlags(bool plain) => (plain ? 8u : 0u) | 16u | (picNear ? 32u : 0u) | (picClean ? 64u : 0u) | (uint)picScale << 8;
    internal bool PicBusy => picStep != PicStep.None || picMoving;

    private static readonly int[] PicCounts = { 0, 64, 128, 256, 512, 1024, 2048, 4096 };
    private static int PicTotal(int count, int scale) => Math.Max(Math.Max(count, 64), 16 * scale * scale);
    private static readonly string[] PicSdrKinds = { "PNG", "JPG", "BMP", "WebP" }, PicHdrKinds = { "PNG (HDR10)", "JXR (Windows' own HDR pictures)" };

    private static (int W, int H) ScreenSize()
    {
        var d = FFXIVClientStructs.FFXIV.Client.Graphics.Kernel.Device.Instance();
        return d == null ? (0, 0) : ((int)d->Width, (int)d->Height);
    }
    private static bool PicFits(int scale) { var (w, h) = ScreenSize(); return (long)w * h * scale * scale * 16 <= 2040L << 20; }

    /// <summary>Why frames can't be added up here ("" they can).</summary>
    private string PicSumWhy()
    {
        if (state != "GPose") return "only in GPose, where the scene stands still";
        if (!LwOn) return "Lightwarden is off";
        if (!Gm(GameFeature.Stack) || stackBroken) return "the camera can't be moved in this version of the game yet";
        var gc = GraphicsConfig.Instance();
        var st = atmos.TryReadCamera(out var rd) ? rd.DlssStatus : 0u;
        if (gc == null || gc->GraphicsRezoUpscaleType != 2 || (st & 1u) == 0) return "it needs NVIDIA DLSS as the upscaler, here (Tools > Upscaling) and in the game's settings";
        return "";
    }

    internal void PicAsk(uint kinds)
    {
        if (PicBusy || exrWaiting != 0 || exrMoving) return;
        if (AddonMinorNow < PictureAddon)
        {
            if (kinds == PictureBridge.Exr) ExrAsk(); else PicSay(NeedsAddon, true);
            return;
        }
        if (!LwOn && kinds == PictureBridge.Exr) { PicSay("An EXR is of Lightwarden's light: it is off now.", true); return; }
        if (lensStack.Now is not (LensStack.Phase.Idle or LensStack.Phase.Hold)) { PicSay("The stacked depth of field is adding its frames up: try again once it is done.", true); return; }
        try { pic ??= new PictureBridge(); } catch (Exception e) { PicSay("The memory shared with the add-on couldn't be made: " + e.Message, true); return; }
        var c = config;
        exrNote = new ExrNote("", false);
        picKinds = kinds;
        picScale = Math.Clamp(c.PicSize, 1, 4);
        var count = PicCounts[Math.Clamp(c.PicFrames, 0, PicCounts.Length - 1)];
        var held = lensStack.Now == LensStack.Phase.Hold;
        picPlain = !(RtWantsWorld && rtGi && AddonMinorNow >= RtRenderAddon);
        picClean = c.PicClean && !picPlain && AddonMinorNow >= CleanAddon && ExtraFiles.Have(ExtraSet.Oidn);
        picSum = state == "GPose" && (picScale > 1 || count > 0 && (!held || picClean));
        if (picSum && PicSumWhy() is { Length: > 0 } why)
        {
            if (picScale > 1) { PicSay($"{picScale}x can't be taken: {why}.", true); return; }
            picSum = false;
        }
        if (!picSum) picScale = 1;
        while (picScale > 1 && !PicFits(picScale)) picScale--;
        picFrames = PicTotal(count, picScale);
        picClean = picClean && picSum;
        picLens = held && !lensStack.LensClosed;
        picNear = (kinds & PictureBridge.Exr) != 0 && c.ExrLayers;
        picHdr = c.PicHdr && pic.Live().Hdr;
        picFormat = picHdr ? c.PicFormatHdr == 1 ? 3u : 0u : c.PicFormat != 3 ? (uint)Math.Clamp(c.PicFormat, 0, 2) : AddonMinorNow >= WebpAddon && PicWebpFits(picScale) ? 4u : 0u;
        var (w, h) = ScreenSize();
        picScreen = new Vector2(w, h);
        picDest = ExrFolderNow();
        picName = "Lightwarden " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss") + (picScale > 1 ? $" {picScale}x" : "");
        picRequest = 0; picBegun = false; picStill = 0; picStackHeld = false;
        PicTo(gposeKept ? PicStep.Full : picSum ? PicStep.Sum : PicStep.Save);
    }

    private void PicTo(PicStep s)
    {
        picStep = s; picAt = Environment.TickCount64; picBegun = picWriting = false;
        switch (s)
        {
            case PicStep.Full: PicSay("Going to full size..."); break;
            case PicStep.Sum: picTake = true; PicSay("Getting ready: keep the camera still..."); break;
            case PicStep.Save: PicSay("Saving..."); break;
        }
    }
    private void PicEnd(string say, bool bad)
    {
        if (picStackHeld || picStep == PicStep.Sum) picRelease = true;
        picStep = PicStep.None; picStackHeld = false;
        PicSay(say, bad);
    }
    internal void PicCancel()
    {
        if (picStep == PicStep.None) return;
        if (picRequest != 0) pic?.Cancel(picRequest);
        PicEnd("Given up.", false);
    }

    private void PicFrame()
    {
        GposeSizeTick();
        var key = config.PicHotkey && Keys[VirtualKey.F8] && Keys[VirtualKey.CONTROL] && Keys[VirtualKey.SHIFT];
        if (key && !picKeyDown) PicAsk(PictureBridge.Picture);
        picKeyDown = key;
        if (picStep == PicStep.None) return;
        var now = Environment.TickCount64;
        if (state != "GPose" && (picSum || picStep == PicStep.Full)) { if (picRequest != 0) pic?.Cancel(picRequest); PicEnd("Stopped: GPose ended.", true); return; }
        switch (picStep)
        {
            case PicStep.Full:
                picStill = SceneSmaller() ? 0 : picStill + 1;
                if (picStill >= 45) PicTo(picSum ? PicStep.Sum : PicStep.Save);
                else if (now - picAt > 5000) { Log.Information("Lightwarden: a picture: the game stayed at its smaller size; taken as it is."); PicTo(picSum ? PicStep.Sum : PicStep.Save); }
                break;
            case PicStep.Sum:
            {
                var ls = lensStack;
                if (ls.Now != LensStack.Phase.Idle && ls.Photo) picBegun = true;
                if (!picBegun && now - picAt < 1500) { picTake = true; break; }
                if (picBegun && ls.Now == LensStack.Phase.Hold && ls.Photo) { picStackHeld = true; PicTo(PicStep.Save); break; }
                if (ls.Now == LensStack.Phase.Idle || !picBegun)
                {
                    picStep = PicStep.None;
                    PicSay("It couldn't be taken: " + (ls.Message.Length > 0 ? ls.Message.Replace("stopped: ", "").Replace("can't take: ", "") : "the frames weren't added up") + ".", true);
                    break;
                }
                if (ls.Now is LensStack.Phase.Run or LensStack.Phase.Tail) PicSay($"Adding frames up: {ls.Done} of {ls.Frames}. Keep the camera still.");
                break;
            }
            case PicStep.Save:
                if (picRequest == 0)
                {
                    if (!picSum && picKinds == PictureBridge.Exr) { picStep = PicStep.None; PicSay(""); ExrAsk(); break; }
                    var flags = (picHdr ? PictureBridge.FlagHdr : 0u) | (picSum ? PictureBridge.FlagSum : 0u) | (picNear ? PictureBridge.FlagLayers : 0u);
                    picRequest = pic!.Ask(picKinds, flags, picFormat, (uint)Math.Clamp(config.PicQuality, 50, 100), Math.Clamp(config.PicCleanHow, 0f, 1f));
                    break;
                }
                if (pic!.Done(picRequest, out var result, out var w, out var h, out _, out var wrote, out var error)) { PicDone(result, w, h, wrote, error); break; }
                if (pic.Busy(picRequest))
                {
                    var (at, done, of) = pic.Stage();
                    if (at == 2u)
                    {
                        if (picStackHeld) { picStackHeld = false; picRelease = true; picSum = false; }
                        picWriting = true;
                        PicSay("Writing the file...");
                    }
                    else if (at == 3u) PicSay($"Denoising: {done} %. Keep the camera still.");
                    else if (of > 1u) PicSay($"The effects, part by part: {done} of {of}...");
                    if (now - picAt > 300000) { pic.Cancel(picRequest); PicEnd("The add-on started but didn't finish.", true); }
                }
                else if (now - picAt > 6000) { pic.Cancel(picRequest); PicEnd("Nothing came back from the ReShade add-on: ReShade's effects have to be on.", true); }
                break;
        }
    }

    private void PicDone(uint result, uint w, uint h, uint wrote, uint error)
    {
        var req = picRequest;
        if (result != 1u)
        {
            PicEnd("It couldn't be saved: " + result switch
            {
                2u => "the add-on has no folder to write in (LOCALAPPDATA isn't set)",
                3u => "the picture's size changed on the way",
                4u => "it couldn't be read back from the graphics card",
                5u => error != 0u ? $"the file couldn't be written (Windows says 0x{error:X8})" : "the file couldn't be written",
                6u => "no finished picture came by. ReShade's effects have to be on, with \"Effects before the UI\" (Tools > ReShade)",
                7u => "there isn't enough memory for one this large. Take it a size smaller",
                8u => "the frames that were added up are gone (did the camera move?)",
                9u => "given up",
                10u => "the screen's format isn't one it knows",
                _ => $"code {result}",
            } + ".", true);
            return;
        }
        var grain = picClean ? pic?.Cleaned() ?? 0u : 0u;
        var grainNote = grain < 2u ? "" : " It couldn't be denoised: " + grain switch
        {
            3u => "Intel's files didn't start",
            4u => "there isn't enough memory for one this large",
            5u => "the frames couldn't be read back from the graphics card",
            6u => "Intel's denoiser failed (ReShade.log says why)",
            7u => "it was stopped",
            _ => $"code {grain}",
        } + ".";
        PicEnd("Moving it to its folder...", false);
        var folder = Path.Combine(Environment.GetEnvironmentVariable("LOCALAPPDATA") ?? "", "Lightwarden", "exr");
        var exr = (wrote & 2u) != 0u;
        var ending = exr ? ".exr" : picFormat switch { 1u => ".jpg", 2u => ".bmp", 3u => ".jxr", 4u => ".webp", _ => ".png" };
        var src = Path.Combine(folder, "pic-" + req + ending);
        var (dir, name, scale) = (picDest, picName, picScale);
        var more = ((wrote & 4u) != 0u ? ", HDR" : (wrote & 24u) == 24u ? ", with depth and normals" : "") + (grain == 1u ? ", denoised" : "");
        picMoving = true;
        Task.Run(() =>
        {
            try
            {
                Directory.CreateDirectory(dir);
                var dest = Path.Combine(dir, name + ending);
                for (var i = 2; File.Exists(dest); i++) dest = Path.Combine(dir, $"{name} ({i}){ending}");
                File.Move(src, dest);
                PicSay($"Saved {Path.GetFileName(dest)}: {w} x {h}{more}, {new FileInfo(dest).Length / (1024.0 * 1024.0):0.0} MB.{grainNote}", grainNote.Length > 0);
            }
            catch (Exception e) { PicSay($"Saved, but it couldn't be moved to {dir} ({e.Message}). It's in {folder}.", true); }
            finally { picMoving = false; }
        });
    }

    private bool DrawPictures()
    {
        var c = config;
        var changed = false;
        if (exrPickedFolder != null) { c.ExrFolder = exrPickedFolder; exrPickedFolder = null; changed = true; }
        Ui.Heading("Pictures##pic");
        var old = AddonMinorNow < PictureAddon;
        if (!old) try { pic ??= new PictureBridge(); } catch {   }
        try { exr ??= new ExrBridge(); } catch {   }
        var hdr = !old && pic != null && pic.Live().Hdr;
        var busy = PicBusy || exrWaiting != 0 || exrMoving;
        ImGui.BeginDisabled(busy || old);
        if (ImGui.Button("Take picture##pic")) PicAsk(PictureBridge.Picture);
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            Ui.Tip("Saves the finished picture as you see it, without the game's UI or any window.\nCost: none until pressed.");
        ImGui.SameLine();
        ImGui.BeginDisabled(busy);
        if (ImGui.Button("Export EXR##exr")) PicAsk(PictureBridge.Exr);
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            Ui.Tip("Saves the light before Lightwarden's tonemap as a 16-bit float EXR, nothing clipped, for grading elsewhere. The bloom, diffusion and halation are in it; "
                + "the tonemap, lens and grade aren't. The depth of field is in it with \"The effects on the light after it\" on, and whenever frames are added up.\nCost: none until pressed.");
        if (picStep != PicStep.None && !picWriting) { ImGui.SameLine(); if (ImGui.Button("Give up##pic")) PicCancel(); }
        var (sw, sh) = ScreenSize();
        ImGui.BeginDisabled(old);
        ImGui.SetNextItemWidth(260);
        if (Ui.BeginCombo("Size##pic", c.PicSize <= 1 ? $"The screen's ({sw} x {sh})" : $"{c.PicSize}x ({sw * c.PicSize} x {sh * c.PicSize})"))
        {
            for (var i = 1; i <= 4; i++)
            {
                var fits = i == 1 || PicFits(i);
                ImGui.BeginDisabled(!fits);
                if (ImGui.Selectable((i == 1 ? $"The screen's ({sw} x {sh})" : $"{i}x ({sw * i} x {sh * i})" + (fits ? "" : ", too large for the card")) + "##picsize" + i, i == c.PicSize)) { c.PicSize = i; changed = true; }
                ImGui.EndDisabled();
            }
            ImGui.EndCombo();
        }
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            Ui.Tip("Over 1x, in GPose, many frames are added up on a finer grid, each with the camera a part of a pixel further. The game's textures are read as finely, so what is on the surfaces "
                + "gets as sharp as the edges. The window keeps its size, so ReShade has nothing to compile."
                + "\nCost: a few seconds a picture. On a 3440 x 1440 screen the sum takes 0.4 GB of video memory at 2x and 1.6 GB at 4x; nearly twice that for an EXR with depth and normals.");
        ImGui.SetNextItemWidth(260);
        var n = Math.Clamp(c.PicFrames, 0, PicCounts.Length - 1);
        var size = Math.Clamp(c.PicSize, 1, 4);
        string Frames(int i)
        {
            if (i == 0 && size == 1) return "One, as it is on the screen";
            var all = PicTotal(PicCounts[i], size);
            return (i == 0 ? $"As few as the size needs ({all})" : $"{all} added up") + (size > 1 ? $", {all / (size * size)} for each pixel" : "");
        }
        if (Ui.BeginCombo("Frames##pic", Frames(n)))
        {
            for (var i = 0; i < PicCounts.Length; i++)
                if ((i == 0 || i == n || PicTotal(PicCounts[i], size) == PicCounts[i]) && ImGui.Selectable(Frames(i) + "##picframes" + i, i == n)) { c.PicFrames = i; changed = true; }
            ImGui.EndCombo();
        }
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            Ui.Tip("In GPose: more frames give smoother edges and less grain. With path tracing on they are its full render (every ray new, more bounces, no filters). "
                + "Over 1x they are shared out: at 4x each pixel gets a sixteenth of them.");
        if (state == "GPose" && (c.PicSize > 1 || n > 0) && PicSumWhy() is { Length: > 0 } why) NoteText("Frames can't be added up here: " + why + ".");
        else if (state != "GPose" && (c.PicSize > 1 || n > 0)) ImGui.TextDisabled("(outside GPose: one frame, at the screen's size)");
        var rays = RtWantsWorld && rtGi;
        ImGui.BeginDisabled(!rays || AddonMinorNow < CleanAddon);
        changed |= Ui.Checkbox("Denoise##picclean", ref c.PicClean);
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            Ui.Tip("With path tracing on: once all frames are added up, Intel's Open Image Denoise takes out the grain that is left. Fine textures stay, since only what the frames themselves "
                + "show to be grain goes.\nCost: some seconds a picture. At 4x it takes about 5 GB of memory while it works, and the sum a quarter more video memory.");
        if (rays && !old && AddonMinorNow < CleanAddon) ImGui.TextDisabled(NeedsAddon);
        if (c.PicClean && rays && AddonMinorNow >= CleanAddon)
        {
            ImGui.Indent();
            if (BridgeWindow.DrawExtra(this, ExtraSet.Oidn, "pic"))
            {
                ImGui.SetNextItemWidth(220);
                changed |= Ui.SliderFloat("Strength##picclean", ref c.PicCleanHow, 0f, 1f, "%.2f");
                if (ImGui.IsItemHovered()) Ui.Tip("1: all of the grain. Less leaves some of it, like film.");
                if (size == 1 && n == 0) ImGui.TextDisabled("(one frame, as it is on the screen: there is nothing to denoise)");
            }
            ImGui.Unindent();
        }
        if (hdr)
        {
            changed |= Ui.Checkbox("As an HDR picture##pic", ref c.PicHdr);
            if (ImGui.IsItemHovered()) Ui.Tip("For HDR screens, as bright as yours shows it. Off: the picture an SDR screen would get, drawn for it by the same effects.");
        }
        var asHdr = hdr && c.PicHdr;
        ImGui.SetNextItemWidth(260);
        if (asHdr) changed |= Ui.Combo("File##pichdr", ref c.PicFormatHdr, PicHdrKinds); else changed |= Ui.Combo("File##pic", ref c.PicFormat, PicSdrKinds);
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            Ui.Tip(asHdr ? "PNG (HDR10): 16 bits, for browsers, Photoshop and Lightroom. JXR: what Windows' own HDR screenshots are, for its Photos app."
                : "PNG: nothing lost. JPG: much smaller. WebP: smaller still for the same look, or nothing lost at quality 100. BMP: nothing lost and not packed at all, for programs that "
                    + "take nothing else.");
        if (!asHdr && c.PicFormat is 1 or 3)
        {
            ImGui.SetNextItemWidth(260);
            changed |= Ui.SliderInt((c.PicFormat == 3 ? "WebP" : "JPG") + " quality##pic", ref c.PicQuality, 50, 100);
            if (c.PicFormat == 3 && ImGui.IsItemHovered()) Ui.Tip("100: nothing is lost, and the file is usually smaller than a PNG.\nCost: some seconds and about 2 GB of memory for a 4x picture at 100.");
        }
        if (!asHdr && c.PicFormat == 3 && AddonMinorNow < WebpAddon) ImGui.TextDisabled(NeedsAddon + " Until then it is a PNG.");
        else if (!asHdr && c.PicFormat == 3 && !PicWebpFits(state == "GPose" ? size : 1)) ImGui.TextDisabled($"(WebP ends at {WebpMost} pixels a side: at this size it will be a PNG)");
        changed |= Ui.Checkbox("Ctrl+Shift+F8 takes a picture##pic", ref c.PicHotkey);
        ImGui.EndDisabled();
        changed |= Ui.Checkbox("Depth and normals in the EXR too##exr", ref c.ExrLayers);
        if (ImGui.IsItemHovered())
            Ui.Tip("Adds the depth (metres from the camera) and the world's normals as layers \"depth\" and \"normal\". The file is about 2.5x larger.");
        if (ImGui.Button("Choose folder##exr"))
        {
            var start = ExrFolderNow();
            if (!Directory.Exists(start)) start = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
            exrDialogs.OpenFolderDialog("Where pictures go", (ok, path) => { if (ok && !string.IsNullOrEmpty(path)) exrPickedFolder = path; }, start);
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
            catch { PicSay("The folder couldn't be opened.", true); }
        }
        if (c.ExrFolder.Length > 0)
        {
            ImGui.SameLine();
            if (ImGui.SmallButton("Default##exr")) { c.ExrFolder = ""; changed = true; }
            if (ImGui.IsItemHovered()) Ui.Tip("Back to " + ExrDefaultFolder());
        }
        ImGui.TextDisabled("To: " + ExrFolderNow());
        if (old) NoteText(AddonMinorNow == 0 ? "The ReShade add-on isn't running." : NeedsAddon);
        foreach (var note in new[] { picNote, exrNote })
            if (note.Text.Length > 0)
            {
                ImGui.PushTextWrapPos(0f);
                if (note.Bad) ImGui.TextColored(Ui.WarnColour, note.Text); else ImGui.TextDisabled(note.Text);
                ImGui.PopTextWrapPos();
            }
        exrDialogs.Draw();
        return changed;
    }

    private bool gposeKept, gposePlay;
    private bool gposeIn;
    private long gposeSeen;
    private int gposeNudges;
    private long gposeAt;
    private bool SceneSmaller() { var st = bridge?.SceneSeen ?? 0u; return (st & (1u << 26)) != 0u; }
    private void GposeSizeTick()
    {
        try
        {
            var gc = GraphicsConfig.Instance();
            var rtm = RenderTargetManager.Instance();
            if (gc == null || rtm == null) return;
            if (state != "GPose")
            {
                gposeKept = false; gposeNudges = 0; gposeIn = false;
                if (gc->DynamicRezoActive) gposeSeen = Environment.TickCount64;
                return;
            }
            var t = Environment.TickCount64;
            if (!gposeIn) { gposeIn = true; gposePlay = t - gposeSeen < 2000; }
            var want = config.Enabled && config.GposeKeepSize && gposePlay && picStep == PicStep.None && exrWaiting == 0;
            var h = RenderHeightNow(rtm);
            if (want)
            {
                if (!gc->DynamicRezoActive)
                {
                    gc->DynamicRezoActive = true;
                    if (rtm->RenderHeight == h && h > 200) rtm->RenderHeight = (ushort)(h - 1);
                    if (!gposeKept) Log.Information($"Lightwarden: GPose keeps the render size of play (the height was {h}).");
                    gposeKept = true; gposeNudges = 0; gposeAt = t;
                    return;
                }
                if (gposeKept && RenderHeightMark(rtm) == 0 && gposeNudges < 3 && t - gposeAt > 500 && rtm->RenderHeight == h && h == rtm->MaxRenderHeight && h > 200)
                { rtm->RenderHeight = (ushort)(h - 1); ++gposeNudges; gposeAt = t; }
                return;
            }
            if (!gposeKept || !gc->DynamicRezoActive) return;
            if (RenderHeightMark(rtm) == 0)
            {
                if (t - gposeAt > 300 && rtm->RenderHeight == h && h > 200) { rtm->RenderHeight = (ushort)(h - 1); gposeAt = t; }
                return;
            }
            gc->DynamicRezoActive = false;
            if (!(config.Enabled && config.GposeKeepSize)) gposeKept = false;
        }
        catch (Exception e)
        {
            if (config.GposeKeepSize) Log.Error(e, "Lightwarden: GPose's render size: failed, and off for this session.");
            gposePlay = false; gposeKept = false;
        }
    }
    private void GposeSizeRelease()
    {
        try
        {
            var gc = GraphicsConfig.Instance();
            var rtm = RenderTargetManager.Instance();
            if (gposeKept && gc != null && rtm != null && gc->DynamicRezoActive && RenderHeightMark(rtm) != 0) gc->DynamicRezoActive = false;
            gposeKept = false;
        }
        catch { }
    }
}
