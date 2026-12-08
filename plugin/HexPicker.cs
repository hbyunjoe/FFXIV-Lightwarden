// Lightwarden (plugin 1.43) - hex tiling's texture picker.
//
// The add-on judges and remembers the scenery's textures; it can't show them. On request (a counter in the performance region) it
// writes two files ((1.207.2) in Lightwarden's data folder, %LOCALAPPDATA%\Lightwarden; next to the game before, and still with an
// add-on before 1.207.2): Lightwarden-hex-pick.bmp, a sheet of 64 x 64 thumbnails of the textures drawn lately (16
// across, no gaps), and Lightwarden-hex-pick.txt, one line per thumbnail (its place in the add-on's table, its id's low bits, its
// pick, the judge's answer, its size and scores). This class asks for the sheet, loads it as one texture, draws the thumbnails
// as a grid and sends a pick back (another counter and a word) when one is clicked. The add-on keeps the picks (by the texture's
// content, in Lightwarden-hex-textures.txt in the same folder): nothing of them is in the plugin's settings.
// (plugin 1.82 SS) A second mark, "sparkles" (Sparkle on snow and sand): the same picker opened from the sparkle's options draws in its
// sparkle mode, where a click marks or unmarks a texture to sparkle (gold border; the word: bit 14 set, bit 12 on). The add-on's list
// has an 11th column for it (0 or 1; older add-ons write ten).
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Textures.TextureWraps;

namespace Lightwarden;

internal sealed class HexPicker : IDisposable
{
    internal struct Entry { public uint Slot, IdLow, Pick, W, H; public bool Natural, Sparkle; public float Cut, Uneven, Lined, Repeat; }   // ((1.82 SS) Sparkle)

    private readonly object gate = new();
    private readonly Queue<uint> commands = new();   // picks waiting to be sent, one a frame
    private int sheetReq;                            // the counter the add-on watches
    private uint cmdSeq, cmd;                        // the last pick sent
    private uint loadedSerial;                       // the add-on's sheet this list is from
    private bool asked;                              // a sheet has been asked for and hasn't arrived
    private Entry[] entries = Array.Empty<Entry>();
    private IDalamudTextureWrap? sheet;
    private int cols = 16, cell = 64, sheetW = 1, sheetH = 1;
    private string error = "";

    internal uint SheetReq => (uint)Volatile.Read(ref sheetReq);
    /// <summary>For the framework's update: the pick to publish this frame (the last one again when nothing new waits).</summary>
    internal void NextCommand(out uint seq, out uint word)
    {
        lock (gate)
        {
            if (commands.Count > 0) { cmd = commands.Dequeue(); cmdSeq++; }
            seq = cmdSeq; word = cmd;
        }
    }
    internal void Request() { Interlocked.Increment(ref sheetReq); asked = true; }

    /// <summary>The list's lines as the add-on writes them (the first line: "sheet N count M cols C cell S").</summary>
    internal static bool Parse(string text, out Entry[] list, out int cols, out int cell)
    {
        list = Array.Empty<Entry>(); cols = 16; cell = 64;
        var lines = text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        if (lines.Length == 0) return false;
        var head = lines[0].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (head.Length < 8 || head[0] != "sheet" || !int.TryParse(head[3], out var count) || !int.TryParse(head[5], out cols) || !int.TryParse(head[7], out cell)) return false;
        if (count < 0 || count > 4096 || cols < 1 || cols > 64 || cell < 8 || cell > 256 || lines.Length < count + 1) return false;
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        var o = new Entry[count];
        for (var i = 0; i < count; ++i)
        {
            var f = lines[i + 1].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (f.Length < 10) return false;
            if (!uint.TryParse(f[0], out o[i].Slot) || !uint.TryParse(f[1], out o[i].IdLow) || !uint.TryParse(f[2], out o[i].Pick) ||
                !uint.TryParse(f[4], out o[i].W) || !uint.TryParse(f[5], out o[i].H)) return false;
            o[i].Natural = f[3] == "1";
            float.TryParse(f[6], inv, out o[i].Cut); float.TryParse(f[7], inv, out o[i].Uneven);
            float.TryParse(f[8], inv, out o[i].Lined); float.TryParse(f[9], inv, out o[i].Repeat);
            o[i].Sparkle = f.Length > 10 && f[10] == "1";   // (1.82 SS)
        }
        list = o;
        return true;
    }
    /// <summary>A 24-bit BMP's pixels as RGBA, top row first.</summary>
    internal static byte[]? BmpToRgba(byte[] b, out int w, out int h)
    {
        w = h = 0;
        if (b.Length < 54 || b[0] != 'B' || b[1] != 'M' || BitConverter.ToInt16(b, 28) != 24) return null;
        var off = BitConverter.ToInt32(b, 10); w = BitConverter.ToInt32(b, 18); h = BitConverter.ToInt32(b, 22);
        if (w <= 0 || h <= 0 || w > 16384 || h > 16384) return null;
        var row = (w * 3 + 3) & ~3;
        if (off < 54 || (long)off + (long)row * h > b.Length) return null;
        var o = new byte[w * h * 4];
        for (var y = 0; y < h; ++y)
        {
            var src = off + (h - 1 - y) * row; var dst = y * w * 4;
            for (var x = 0; x < w; ++x) { o[dst + 4 * x] = b[src + 3 * x + 2]; o[dst + 4 * x + 1] = b[src + 3 * x + 1]; o[dst + 4 * x + 2] = b[src + 3 * x]; o[dst + 4 * x + 3] = 255; }
        }
        return o;
    }
    private void Load(uint serial)
    {
        try
        {
            // (1.207.2) the data folder's list (an add-on 1.207.2 writes it there) or the game folder's (an older add-on's, or one whose
            // data folder couldn't be written): of those whose first line names this sheet, the newest, else the newest found (the
            // add-on's sheets count from 1 again each session, so an old list in the other folder can name this one too)
            string? dir = null, text = null;
            var bestNamed = false;
            var bestAt = DateTime.MinValue;
            foreach (var d in new[] { LwData.Folder, GameDir.Folder })
            {
                if (d.Length == 0) continue;
                var p = Path.Combine(d, "Lightwarden-hex-pick.txt");
                if (!File.Exists(p)) continue;
                var t = File.ReadAllText(p);
                var named = t.StartsWith($"sheet {serial} ", StringComparison.Ordinal);
                var at = File.GetLastWriteTimeUtc(p);
                if (dir == null || (named && !bestNamed) || (named == bestNamed && at > bestAt)) { dir = d; text = t; bestNamed = named; bestAt = at; }
            }
            if (dir == null || text == null) { error = "The add-on's list wasn't found (in " + LwData.Shown + " or next to the game)."; return; }
            if (!Parse(text, out var list, out var c, out var s)) { error = "The add-on's list couldn't be read."; return; }
            var rgba = BmpToRgba(File.ReadAllBytes(Path.Combine(dir, "Lightwarden-hex-pick.bmp")), out var w, out var h);
            if (rgba == null) { error = "The add-on's sheet of thumbnails couldn't be read."; return; }
            var wrap = Plugin.Textures.CreateFromRaw(RawImageSpecification.Rgba32(w, h), rgba, "Lightwarden hex picker");
            sheet?.Dispose();
            sheet = wrap; entries = list; cols = c; cell = s; sheetW = w; sheetH = h; error = "";
        }
        catch (Exception e) { error = "The add-on's files couldn't be read: " + e.Message; }
        finally { loadedSerial = serial; asked = false; }
    }

    /// <summary>The picker, inside the hex tiling box's section. `serial`: the add-on's count of sheets written. (1.82 SS) sparkle: its
    /// sparkle mode (opened from "Sparkle on snow and sand": a click marks a texture to sparkle).</summary>
    internal void Draw(uint serial, bool automatic, bool sparkle = false)
    {
        if (serial != loadedSerial) Load(serial);
        if (ImGui.Button("Refresh the list##hexpick") || (sheet == null && !asked && error.Length == 0)) Request();
        ImGui.SameLine();
        ImGui.TextDisabled(asked ? "asking the add-on..." : $"{entries.Length} scenery textures drawn around you in the last seconds");
        if (error.Length > 0) ImGui.TextDisabled(error);
        if (sheet == null || entries.Length == 0) return;
        ImGui.PushTextWrapPos(0f);
        if (sparkle)   // (1.82 SS) the sparkle mode's own words
            ImGui.TextDisabled("Click a texture to make it sparkle in sunlight wherever it is used (gold border); click again to stop. Marked "
                + "and hex-tiled ones are listed first. A texture that is blended with another in the same ground sparkles on both, less "
                + "where the other is darker.");
        else
        ImGui.TextDisabled("Click a texture to hex-tile it wherever it is used (green border); click again to stop."
            + (automatic ? " Right-click: never tile it, whatever the judge says (red). Yellow: tiled by the judge." : "")
            + " Picked ones are listed first, then the ones the judge takes for natural ground.");
        ImGui.PopTextWrapPos();
        const float size = 72f;
        var perRow = Math.Max(1, (int)((ImGui.GetContentRegionAvail().X + 4f) / (size + 4f)));
        var draw = ImGui.GetWindowDrawList();
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(4f, 4f));
        for (var i = 0; i < entries.Length; ++i)
        {
            ref var e = ref entries[i];
            var cx = i % cols; var cy = i / cols;
            var uv0 = new Vector2(cx * cell / (float)sheetW, cy * cell / (float)sheetH);
            var uv1 = new Vector2((cx + 1) * cell / (float)sheetW, (cy + 1) * cell / (float)sheetH);
            if (i % perRow != 0) ImGui.SameLine();
            ImGui.Image(sheet.Handle, new Vector2(size, size), uv0, uv1);
            var min = ImGui.GetItemRectMin(); var max = ImGui.GetItemRectMax();
            var col = e.Pick == 1 ? 0xFF40D040u : e.Pick == 2 ? 0xFF4040E0u : automatic && e.Natural ? 0xFF30D0E0u : 0u;
            if (col != 0u) draw.AddRect(min, max, col, 0f, ImDrawFlags.None, sparkle ? 1f : 3f);
            // (1.82 SS) the second mark: gold, inside the first's border (thick in the sparkle mode)
            if (e.Sparkle) draw.AddRect(min + new Vector2(3f, 3f), max - new Vector2(3f, 3f), 0xFF30C8FFu, 0f, ImDrawFlags.None, sparkle ? 3f : 1.5f);
            if (sparkle && ImGui.IsItemClicked(ImGuiMouseButton.Left))
            {
                e.Sparkle = !e.Sparkle;
                lock (gate) commands.Enqueue((e.Slot & 0xFFFu) | (e.Sparkle ? 0x1000u : 0u) | 0x4000u | ((e.IdLow & 0xFFFFu) << 16));
            }
            var left = !sparkle && ImGui.IsItemClicked(ImGuiMouseButton.Left); var right = !sparkle && automatic && ImGui.IsItemClicked(ImGuiMouseButton.Right);
            if (left || right)
            {
                e.Pick = left ? (e.Pick == 1 ? 0u : 1u) : (e.Pick == 2 ? 0u : 2u);
                // every thumbnail of the same picture follows at the next refresh; this one now
                lock (gate) commands.Enqueue((e.Slot & 0xFFFu) | (e.Pick << 12) | ((e.IdLow & 0xFFFFu) << 16));
            }
            if (ImGui.IsItemHovered())
            {
                ImGui.BeginTooltip();
                ImGui.Image(sheet.Handle, new Vector2(256f, 256f), uv0, uv1);
                ImGui.TextUnformatted($"{e.W} x {e.H}" + (e.Pick == 1 ? ": picked, hex-tiled" : e.Pick == 2 ? ": never tiled" : automatic && e.Natural ? ": tiled by the judge" : ": as the game lays it")
                    + (e.Sparkle ? "; sparkles" : ""));   // ((1.82 SS) the second mark)
                ImGui.TextDisabled($"the judge: {(e.Natural ? "natural" : "not natural")} (cut {e.Cut:0.00}, uneven {e.Uneven:0.00}, lined {e.Lined:0.00}, repeat {e.Repeat:0.00})");
                ImGui.EndTooltip();
            }
        }
        ImGui.PopStyleVar();
    }

    public void Dispose() { sheet?.Dispose(); sheet = null; }
}
