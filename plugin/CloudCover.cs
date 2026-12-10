using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Lightwarden;

/// <summary>One of the game's cloud draws of last frame, as the add-on measured it.</summary>
public readonly record struct CloudCoverDraw(
    int Layer,
    bool NotPow2,
    bool CantMeasure,
    bool Pending,
    bool KonstUnread,
    int Id,
    int Width, int Height, int Mip,
    float Mean,
    float Upper, float Middle, float Lower,
    float Above,
    float Light,
    float Konst,
    int Indices)
{
    public bool Measured => !CantMeasure && !Pending;
}

public static class CloudCover
{
    public const uint AddonMinor = 156;
    public const int Bytes = 68;
    public const uint FlagRead = 16u;
    public const uint StRead = 1u << 11, StPending = 1u << 12, StFailed = 1u << 13, StMore = 1u << 14;
    public const string FileName = "Lightwarden-cloud-cover.csv";
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static string LayerName(int layer) => layer == 1 ? "the band" : layer == 2 ? "the second layer" : "an unknown layer";
    private static string LayerWord(int layer) => layer == 1 ? "band" : layer == 2 ? "second" : "?";

    /// <summary>The report's sequence (bumped by the add-on when what the draws show changes).</summary>
    public static uint Seq(ReadOnlySpan<byte> b) => b.Length >= 4 ? BinaryPrimitives.ReadUInt32LittleEndian(b) : 0u;

    /// <summary>The 68 bytes from 3884 decoded.</summary>
    public static CloudCoverDraw[] Decode(ReadOnlySpan<byte> b)
    {
        if (b.Length < Bytes) return Array.Empty<CloudCoverDraw>();
        var list = new List<CloudCoverDraw>(4);
        for (var i = 0; i < 4; ++i)
        {
            var kind = b[4 + i];
            var layer = kind & 3;
            if (layer == 0) break;
            var size = b[12 + i];
            var mean = BinaryPrimitives.ReadUInt16LittleEndian(b.Slice(20 + 2 * i));
            var konst = BinaryPrimitives.ReadUInt16LittleEndian(b.Slice(28 + 2 * i));
            var li = BinaryPrimitives.ReadUInt32LittleEndian(b.Slice(52 + 4 * i));
            var id = b[8 + i];
            var k = (float)BitConverter.UInt16BitsToHalf(konst);
            list.Add(new CloudCoverDraw(
                layer, (kind & 0x10) != 0, (kind & 0x20) != 0, (kind & 0x40) != 0, (kind & 0x80) != 0, id,
                id == 0 ? 0 : 1 << (size & 15), id == 0 ? 0 : 1 << (size >> 4), b[16 + i],
                mean / 65535f, b[36 + i] / 255f, b[40 + i] / 255f, b[44 + i] / 255f, b[48 + i] / 255f, (li & 0xFF) / 255f,
                float.IsFinite(k) ? k : 0f, (int)(li >> 8)));
        }
        return list.ToArray();
    }

    /// <summary>Our clouds' cover beside the game's.</summary>
    public readonly record struct Ours(float? Cover, string From, float Offset, float? Now);

    /// <summary>The status lines (the clouds' section).</summary>
    public static string[] StatusLines(uint addonMinor, bool on, bool answered, uint status, IReadOnlyList<CloudCoverDraw> draws, Ours ours)
    {
        if (addonMinor < AddonMinor)
            return new[] { string.Format(Inv, "Needs the ReShade add-on 1.56 (this one is 1.{0:00}): nothing is read.", addonMinor % 100) };
        if (!on) return new[] { "Off." };
        if (!answered || (status & StRead) == 0) return new[] { "Asked for; the add-on hasn't answered yet." };
        var lines = new List<string>();
        var oursText = ours.Cover is float oc
            ? string.Format(Inv, "ours for this weather {0:0.00} ({1}, offset {2:+0.00;-0.00;+0}{3})", oc, ours.From, ours.Offset,
                ours.Now is float on2 ? string.Format(Inv, ", {0:0.00} now", on2) : ", our clouds off")
            : "ours: none in this weather";
        if ((status & StFailed) != 0) lines.Add("The add-on's measuring pass failed to build (ReShade.log): nothing is measured.");
        if (draws.Count == 0)
        {
            lines.Add("The game drew no clouds last frame (indoors, a loading screen, or its sky has none here); " + oursText + ".");
            return lines.ToArray();
        }
        lines.Add(string.Format(Inv, "The game's own cover, last frame: {0} cloud draw{1}{2}; {3}.", draws.Count, draws.Count == 1 ? "" : "s",
            (status & StMore) != 0 ? " (more than 4: the first 4 listed)" : "", oursText));
        for (var i = 0; i < draws.Count; ++i)
        {
            var d = draws[i];
            var sb = new StringBuilder();
            sb.Append(Inv, $"{i + 1}. {LayerName(d.Layer)}");
            if (d.Id != 0) sb.Append(Inv, $", {(d.NotPow2 ? "about " : "")}{d.Width} x {d.Height} (texture {d.Id}, mip {d.Mip})");
            if (d.CantMeasure) sb.Append(": can't be measured");
            else if (d.Pending) sb.Append(": being measured");
            else sb.Append(Inv, $": cover {d.Mean:0.000}, thirds {d.Upper:0.00} / {d.Middle:0.00} / {d.Lower:0.00} (upper / middle / lower), "
                + $"above 0.5 {d.Above:0.00}, light {d.Light:0.00}");
            sb.Append(d.KonstUnread ? ", constant not read yet" : string.Format(Inv, ", constant {0:0.00}", d.Konst));
            sb.Append(Inv, $", {d.Indices} indices.");
            lines.Add(sb.ToString());
        }
        return lines.ToArray();
    }

    public static string Header()
    {
        var sb = new StringBuilder("date_time,zone_id,zone_name,weather_id,weather_name,eorzea_time,ours_cover,ours_from,ours_offset,ours_now,draws_more_than_4");
        for (var i = 1; i <= 4; ++i)
            sb.Append(Inv, $",d{i}_layer,d{i}_texture,d{i}_width,d{i}_height,d{i}_mip,d{i}_mean,d{i}_upper,d{i}_middle,d{i}_lower,d{i}_above_half,d{i}_light,d{i}_constant,d{i}_indices");
        return sb.ToString();
    }

    private static string Quote(string s)
        => s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) < 0 ? s : "\"" + s.Replace("\"", "\"\"") + "\"";

    /// <summary>One line of the log (no line end).</summary>
    public static string Line(DateTime local, uint zone, string zoneName, int weather, string weatherName, float eorzeaHours, Ours ours, bool more,
                              IReadOnlyList<CloudCoverDraw> draws)
    {
        var h = float.IsFinite(eorzeaHours) ? ((eorzeaHours % 24f) + 24f) % 24f : 0f;
        var hh = (int)h; var mm = Math.Min((int)((h - hh) * 60f), 59);
        var sb = new StringBuilder();
        sb.Append(local.ToString("yyyy-MM-dd HH:mm:ss", Inv)).Append(',').Append(zone.ToString(Inv)).Append(',').Append(Quote(zoneName ?? ""))
          .Append(',').Append(weather.ToString(Inv)).Append(',').Append(Quote(weatherName ?? "")).Append(',')
          .Append(string.Format(Inv, "{0:00}:{1:00}", hh, mm)).Append(',')
          .Append(ours.Cover is float c ? c.ToString("0.000", Inv) : "").Append(',').Append(Quote(ours.From ?? "")).Append(',')
          .Append(ours.Offset.ToString("0.000", Inv)).Append(',').Append(ours.Now is float n ? n.ToString("0.000", Inv) : "").Append(',')
          .Append(more ? "1" : "0");
        for (var i = 0; i < 4; ++i)
        {
            if (i >= draws.Count) { sb.Append(',', 13); continue; }
            var d = draws[i];
            var m = d.Measured;
            sb.Append(',').Append(LayerWord(d.Layer)).Append(',').Append(d.Id.ToString(Inv)).Append(',').Append(d.Width.ToString(Inv))
              .Append(',').Append(d.Height.ToString(Inv)).Append(',').Append(d.Mip.ToString(Inv))
              .Append(',').Append(m ? d.Mean.ToString("0.0000", Inv) : "").Append(',').Append(m ? d.Upper.ToString("0.000", Inv) : "")
              .Append(',').Append(m ? d.Middle.ToString("0.000", Inv) : "").Append(',').Append(m ? d.Lower.ToString("0.000", Inv) : "")
              .Append(',').Append(m ? d.Above.ToString("0.000", Inv) : "").Append(',').Append(m ? d.Light.ToString("0.000", Inv) : "")
              .Append(',').Append(d.KonstUnread ? "" : d.Konst.ToString("0.000", Inv)).Append(',').Append(d.Indices.ToString(Inv));
        }
        return sb.ToString();
    }

    /// <summary>What the "new or changed" rule compares.</summary>
    public static string MeasureKey(IReadOnlyList<CloudCoverDraw> draws, bool withKonst = true)
    {
        var sb = new StringBuilder();
        foreach (var d in draws)
        {
            sb.Append(Inv, $"{d.Layer}:{d.Id}:{(d.CantMeasure ? "x" : d.Pending ? "p" : string.Format(Inv, "{0:0.0000}:{1:0.000}:{2:0.000}:{3:0.000}:{4:0.000}:{5:0.000}", d.Mean, d.Upper, d.Middle, d.Lower, d.Above, d.Light))}");
            if (withKonst) sb.Append(d.KonstUnread ? ":k?" : string.Format(Inv, ":{0:0.000}", d.Konst));
            sb.Append(';');
        }
        return sb.ToString();
    }
}

/// <summary>The log's rules.</summary>
public sealed class CloudCoverLog
{
    public const double MinSeconds = 5.0, KonstWaitSeconds = 2.0;
    private readonly Dictionary<string, string> logged = new();
    private DateTime lastWrite = DateTime.MinValue;
    private string steadyKey = "";
    private DateTime steadySince = DateTime.MinValue;
    public bool Broken { get; private set; }
    public int Lines { get; private set; }
    public string LastError { get; private set; } = "";

    private static string Group(uint zone, int weather) => zone.ToString(CultureInfo.InvariantCulture) + "|" + weather.ToString(CultureInfo.InvariantCulture);

    /// <summary>True: a line is due now (the caller writes it, then calls Wrote, or Failed).</summary>
    public bool Due(uint zone, int weather, IReadOnlyList<CloudCoverDraw> draws, DateTime nowUtc)
    {
        if (Broken || draws.Count == 0) return false;
        foreach (var d in draws) if (d.Pending) return false;
        var bare = MeasureKeyBare(zone, weather, draws);
        if (bare != steadyKey) { steadyKey = bare; steadySince = nowUtc; }
        var konstMissing = false;
        foreach (var d in draws) konstMissing |= d.KonstUnread;
        if (konstMissing && (nowUtc - steadySince).TotalSeconds < KonstWaitSeconds) return false;
        if (logged.TryGetValue(Group(zone, weather), out var k) && k == CloudCover.MeasureKey(draws)) return false;
        if (lastWrite != DateTime.MinValue && (nowUtc - lastWrite).TotalSeconds < MinSeconds) return false;
        return true;
    }

    private static string MeasureKeyBare(uint zone, int weather, IReadOnlyList<CloudCoverDraw> draws)
        => Group(zone, weather) + "/" + CloudCover.MeasureKey(draws, withKonst: false);

    public void Wrote(uint zone, int weather, IReadOnlyList<CloudCoverDraw> draws, DateTime nowUtc)
    {
        logged[Group(zone, weather)] = CloudCover.MeasureKey(draws);
        lastWrite = nowUtc;
        Lines++;
    }

    public void Failed(string why) { Broken = true; LastError = why; }

    /// <summary>Appends the line (with the header first when the file is new or empty); never rewrites.</summary>
    public bool Append(string path, string line)
    {
        if (Broken) return false;
        try
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var fresh = !File.Exists(path) || new FileInfo(path).Length == 0;
            File.AppendAllText(path, (fresh ? CloudCover.Header() + "\r\n" : "") + line + "\r\n", new UTF8Encoding(false));
            return true;
        }
        catch (Exception ex)
        {
            Failed(ex.Message);
            return false;
        }
    }
}
