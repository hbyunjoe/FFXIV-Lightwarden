using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace Lightwarden;

internal sealed class StormMixer
{
    public const int Rate = 48000;
    private readonly float[] start, loop;
    private readonly int startN, loopN;
    private int at = -1, begin, cut;
    private double headA, headB, turn;
    private float much, loud, under, startLoud = 1f;
    private float la, lb, ra, rb;

    /// <summary>What is wanted.</summary>
    public volatile float Loop, Loud = 1f, Shelter;

    public StormMixer(float[] start, float[] loop)
    {
        this.start = start; this.loop = loop; startN = start.Length / 2; loopN = loop.Length / 2;
        headB = loopN * 0.37;
    }
    public void Begin() => Interlocked.Exchange(ref begin, 1);
    public void Cut() => Interlocked.Exchange(ref cut, 1);
    public void Late() => Interlocked.Exchange(ref begin, 0);
    public bool Silent => Volatile.Read(ref at) < 0 && much < 1e-4f && (loopN < 2 || !(Loop > 0f)) && Volatile.Read(ref begin) == 0;

    private static float Ease(float rate) => 1f - MathF.Exp(-1f / (rate * Rate));
    private static readonly float kMuch = Ease(1.0f), kLoud = Ease(0.25f), kUnder = Ease(0.45f), kLow = 1f - MathF.Exp(-MathF.Tau * 620f / Rate);

    /// <summary>The next frames (two numbers each), laid over nothing.</summary>
    public void Render(Span<float> to)
    {
        if (Interlocked.Exchange(ref begin, 0) != 0 && startN > 0) { at = 0; startLoud = 1f; Interlocked.Exchange(ref cut, 0); }
        var fade = Volatile.Read(ref cut) != 0;
        float wantMuch = loopN > 1 ? Clean(Loop, 1f) : 0f, wantLoud = Clean(Loud, 4f), wantUnder = Clean(Shelter, 1f);
        for (var i = 0; i + 1 < to.Length; i += 2)
        {
            much += (wantMuch - much) * kMuch; loud += (wantLoud - loud) * kLoud; under += (wantUnder - under) * kUnder;
            float l = 0f, r = 0f;
            if (at >= 0)
            {
                if (fade) startLoud -= 1f / (0.5f * Rate);
                if (at >= startN || startLoud <= 0f) { at = -1; Interlocked.Exchange(ref cut, 0); }
                else { l = start[2 * at] * startLoud; r = start[2 * at + 1] * startLoud; at++; }
            }
            if (much > 1e-5f)
            {
                turn += 1.0 / (71.0 * Rate); if (turn >= 1.0) turn -= 1.0;
                var x = 0.25f * MathF.PI * (1f - MathF.Cos((float)(turn * Math.Tau)));
                float ga = MathF.Cos(x) * much, gb = MathF.Sin(x) * much;
                Read(headA, ga, ref l, ref r); Read(headB, gb, ref l, ref r);
                headA += 1.0; if (headA >= loopN) headA -= loopN;
                headB += 0.965; if (headB >= loopN) headB -= loopN;
            }
            la += (l - la) * kLow; lb += (la - lb) * kLow; ra += (r - ra) * kLow; rb += (ra - rb) * kLow;
            var g = loud * (1f - 0.42f * under);
            to[i] = (l + (lb - l) * under) * g; to[i + 1] = (r + (rb - r) * under) * g;
        }
        if (at < 0) Interlocked.Exchange(ref cut, 0);
    }
    private void Read(double p, float g, ref float l, ref float r)
    {
        var i = (int)p; var f = (float)(p - i); var j = i + 1 < loopN ? i + 1 : 0;
        l += (loop[2 * i] + (loop[2 * j] - loop[2 * i]) * f) * g;
        r += (loop[2 * i + 1] + (loop[2 * j + 1] - loop[2 * i + 1]) * f) * g;
    }
    private static float Clean(float x, float most) => float.IsFinite(x) ? Math.Clamp(x, 0f, most) : 0f;

    /// <summary>A .wav (16, 24 or 32 bits, or floats; one channel or more) as two channels at 48 kHz.</summary>
    public static float[] ReadWav(string path)
    {
        if (new FileInfo(path).Length > 200L << 20) throw new InvalidDataException("larger than 200 MB");
        var b = File.ReadAllBytes(path);
        if (b.Length < 44 || BitConverter.ToUInt32(b, 0) != 0x46464952u || BitConverter.ToUInt32(b, 8) != 0x45564157u) throw new InvalidDataException("not a .wav file");
        int kind = 0, ch = 0, rate = 0, bits = 0, from = 0, bytes = 0;
        for (long p = 12; p + 8 <= b.Length;)
        {
            var id = BitConverter.ToUInt32(b, (int)p); long n = BitConverter.ToUInt32(b, (int)p + 4); var q = (int)p + 8;
            if (id == 0x20746D66u && n >= 16 && q + 16 <= b.Length)
            {
                kind = BitConverter.ToUInt16(b, q); ch = BitConverter.ToUInt16(b, q + 2); rate = BitConverter.ToInt32(b, q + 4); bits = BitConverter.ToUInt16(b, q + 14);
                if (kind == 0xFFFE && n >= 26 && q + 26 <= b.Length) kind = BitConverter.ToUInt16(b, q + 24);
            }
            else if (id == 0x61746164u) { from = q; bytes = (int)Math.Min(n, b.Length - q); break; }
            p += 8 + n + (n & 1);
        }
        var size = bits / 8;
        if (from == 0 || ch is < 1 or > 8 || rate is < 8000 or > 384000 || !(kind == 1 && bits is 16 or 24 or 32 || kind == 3 && bits == 32))
            throw new InvalidDataException($"kind {kind}, {ch} channels, {rate} Hz, {bits} bits: not one this can read");
        var frames = bytes / (size * ch);
        if (frames < 2) throw new InvalidDataException("empty");
        float At(int frame, int c)
        {
            var q = from + (frame * ch + Math.Min(c, ch - 1)) * size;
            var v = kind == 3 ? BitConverter.ToSingle(b, q) : bits == 16 ? BitConverter.ToInt16(b, q) / 32768f
                : bits == 24 ? ((b[q] << 8 | b[q + 1] << 16 | b[q + 2] << 24) >> 8) / 8388608f : BitConverter.ToInt32(b, q) / 2147483648f;
            return float.IsFinite(v) ? Math.Clamp(v, -4f, 4f) : 0f;
        }
        var many = (int)Math.Min((long)frames * Rate / rate, 48000L * 600);
        var o = new float[many * 2];
        for (var i = 0; i < many; i++)
        {
            var p = (double)i * rate / Rate; var j = Math.Min((int)p, frames - 1); var f = (float)(p - j); var k = Math.Min(j + 1, frames - 1);
            for (var c = 0; c < 2; c++) o[2 * i + c] = At(j, c) + (At(k, c) - At(j, c)) * f;
        }
        return o;
    }

    private static readonly int[] Steps =
    {
        7, 8, 9, 10, 11, 12, 13, 14, 16, 17, 19, 21, 23, 25, 28, 31, 34, 37, 41, 45, 50, 55, 60, 66, 73, 80, 88, 97, 107, 118, 130, 143, 157, 173, 190, 209, 230, 253, 279, 307, 337, 371,
        408, 449, 494, 544, 598, 658, 724, 796, 876, 963, 1060, 1166, 1282, 1411, 1552, 1707, 1878, 2066, 2272, 2499, 2749, 3024, 3327, 3660, 4026, 4428, 4871, 5358, 5894, 6484, 7132,
        7845, 8630, 9493, 10442, 11487, 12635, 13899, 15289, 16818, 18500, 20350, 22385, 24623, 27086, 29794, 32767,
    };
    private static readonly int[] Turns = { -1, -1, -1, -1, 2, 4, 6, 8 };

    /// <summary>One sound out of Lightwarden-sounds.bin (two channels at 48 kHz, packed as IMA ADPCM in blocks of 1,024 frames, one channel after the other).</summary>
    public static float[] ReadPack(string path, string name)
    {
        const int Block = 1024, Bytes = 4 + Block / 2;
        if (new FileInfo(path).Length > 100L << 20) throw new InvalidDataException("larger than 100 MB");
        var b = File.ReadAllBytes(path);
        if (b.Length < 12 || BitConverter.ToUInt32(b, 0) != 0x4E53574Cu || BitConverter.ToUInt32(b, 4) != 1u) throw new InvalidDataException("not a file of Lightwarden's sounds");
        var many = Math.Min(BitConverter.ToUInt32(b, 8), 64u);
        for (var i = 0; i < many && 12 + 44 * (i + 1) <= b.Length; i++)
        {
            var h = 12 + 44 * i;
            if (System.Text.Encoding.ASCII.GetString(b, h, 24).TrimEnd('\0') != name) continue;
            uint rate = BitConverter.ToUInt32(b, h + 24), ch = BitConverter.ToUInt32(b, h + 28), frames = BitConverter.ToUInt32(b, h + 32), at = BitConverter.ToUInt32(b, h + 36), size = BitConverter.ToUInt32(b, h + 40);
            var blocks = (frames + Block - 1) / Block;
            if (rate != Rate || ch != 2 || frames < 2 || (long)at + size > b.Length || (long)blocks * 2 * Bytes > size) throw new InvalidDataException("its sound \"" + name + "\" isn't whole");
            var o = new float[frames * 2];
            for (var k = 0u; k < blocks; k++)
                for (var c = 0u; c < 2; c++)
                {
                    var q = (int)(at + (k * 2 + c) * Bytes);
                    int v = BitConverter.ToInt16(b, q), step = Math.Min((int)b[q + 2], 88);
                    for (var n = 0; n < Block; n++)
                    {
                        var x = n % 2 == 0 ? b[q + 4 + n / 2] & 15 : b[q + 4 + n / 2] >> 4;
                        int s = Steps[step], d = s >> 3;
                        if ((x & 4) != 0) d += s;
                        if ((x & 2) != 0) d += s >> 1;
                        if ((x & 1) != 0) d += s >> 2;
                        v = Math.Clamp((x & 8) != 0 ? v - d : v + d, -32768, 32767);
                        step = Math.Clamp(step + Turns[x & 7], 0, 88);
                        var to = ((long)k * Block + n) * 2 + c;
                        if (to < o.Length) o[to] = v / 32768f;
                    }
                }
            return o;
        }
        return Array.Empty<float>();
    }
}

/// <summary>Windows' side.</summary>
internal sealed unsafe class StormSound : IDisposable
{
    private const int Frames = 1200, Buffers = 4;
    [StructLayout(LayoutKind.Sequential)] private struct Header { public nint Data; public uint Length, Recorded; public nint User; public uint Flags, Loops; public nint Next, Reserved; }
    [StructLayout(LayoutKind.Sequential, Pack = 2)] private struct Format { public ushort Tag, Channels; public uint Rate, BytesASecond; public ushort Block, Bits, Extra; }
    [DllImport("winmm.dll")] private static extern uint waveOutOpen(out nint h, uint device, in Format f, nint callback, nint instance, uint flags);
    [DllImport("winmm.dll")] private static extern uint waveOutPrepareHeader(nint h, Header* p, uint size);
    [DllImport("winmm.dll")] private static extern uint waveOutUnprepareHeader(nint h, Header* p, uint size);
    [DllImport("winmm.dll")] private static extern uint waveOutWrite(nint h, Header* p, uint size);
    [DllImport("winmm.dll")] private static extern uint waveOutReset(nint h);
    [DllImport("winmm.dll")] private static extern uint waveOutClose(nint h);

    public readonly StormMixer Mixer;
    private readonly AutoResetEvent ev = new(false);
    private readonly object gate = new();
    private Thread? thread;
    private volatile bool stop;
    private long again;
    private int fails;
    public string Error { get; private set; } = "";
    public bool Playing => thread != null;

    public StormSound(StormMixer m) => Mixer = m;

    /// <summary>Once a frame: a thread as soon as there is something to hear.</summary>
    public void Wake()
    {
        if (Mixer.Silent || stop) return;
        lock (gate)
        {
            if (thread != null || Environment.TickCount64 < again) return;
            thread = new Thread(Run) { IsBackground = true, Name = "Lightwarden sound" };
            thread.Start();
        }
    }

    private void Run()
    {
        nint h = 0;
        var size = (uint)sizeof(Header);
        var mem = (byte*)Marshal.AllocHGlobal(Buffers * (sizeof(Header) + Frames * 8));
        var head = (Header*)mem; var data = mem + Buffers * sizeof(Header);
        for (var i = 0; i < Buffers; i++) head[i] = default;
        var bad = false;
        try
        {
            var f = new Format { Tag = 3, Channels = 2, Rate = StormMixer.Rate, BytesASecond = StormMixer.Rate * 8, Block = 8, Bits = 32 };
            var e = waveOutOpen(out h, uint.MaxValue, f, ev.SafeWaitHandle.DangerousGetHandle(), 0, 0x50000u);
            var plain = e != 0;
            if (plain)
            {
                f = new Format { Tag = 1, Channels = 2, Rate = StormMixer.Rate, BytesASecond = StormMixer.Rate * 4, Block = 4, Bits = 16 };
                e = waveOutOpen(out h, uint.MaxValue, f, ev.SafeWaitHandle.DangerousGetHandle(), 0, 0x50000u);
            }
            if (e != 0) { h = 0; bad = true; Error = $"no sound device (winmm {e})"; return; }
            var mix = new float[Frames * 2];
            for (var i = 0; i < Buffers; i++)
            {
                head[i].Data = (nint)(data + i * Frames * 8); head[i].Length = (uint)(Frames * f.Block);
                if (waveOutPrepareHeader(h, &head[i], size) != 0) { bad = true; Error = "its buffers were refused"; return; }
                head[i].Flags |= 1u;
            }
            var quiet = 0; var last = Environment.TickCount64;
            Error = "";
            while (!stop)
            {
                for (var i = 0; i < Buffers; i++)
                {
                    if ((Volatile.Read(ref head[i].Flags) & 1u) == 0u) continue;
                    Mixer.Render(mix);
                    quiet = Mixer.Silent ? quiet + 1 : 0;
                    if (plain) { var s = (short*)head[i].Data; for (var k = 0; k < mix.Length; k++) s[k] = (short)Math.Clamp(MathF.Round(mix[k] * 32767f), -32768f, 32767f); }
                    else { var s = (float*)head[i].Data; for (var k = 0; k < mix.Length; k++) s[k] = Math.Clamp(mix[k], -1f, 1f); }
                    head[i].Flags &= ~1u;
                    e = waveOutWrite(h, &head[i], size);
                    if (e != 0) { bad = true; Error = $"the sound device went away (winmm {e})"; return; }
                    last = Environment.TickCount64;
                }
                if (quiet > 5 * StormMixer.Rate / Frames) return;
                if (Environment.TickCount64 - last > 3000) { bad = true; Error = "the sound device stands still"; return; }
                ev.WaitOne(100);
            }
        }
        catch (Exception x) { bad = true; Error = x.Message; }
        finally
        {
            if (h != 0)
            {
                waveOutReset(h);
                for (var i = 0; i < Buffers; i++) if (head[i].Data != 0) waveOutUnprepareHeader(h, &head[i], size);
                if (waveOutClose(h) != 0) mem = null;
            }
            if (mem != null) Marshal.FreeHGlobal((nint)mem);
            lock (gate)
            {
                fails = bad ? Math.Min(fails + 1, 6) : 0;
                again = Environment.TickCount64 + (bad ? 1000L << fails : 0L);
                thread = null;
            }
        }
    }

    public void Dispose()
    {
        stop = true;
        Thread? t;
        lock (gate) t = thread;
        ev.Set();
        t?.Join(2000);
    }
}

public sealed partial class Plugin
{
    private StormSound? storm;
    private System.Threading.Tasks.Task<StormSound?>? stormReads;
    private string stormWhy = "";
    private bool stormBegun, stormRayBroken;
    private float stormFront = -1f, stormShelter, stormLoud = 1f;
    private long stormAskedAt;

    /// <summary>The file of sounds that came with the add-on that runs, or one beside the game ("" none).</summary>
    private string StormPack()
    {
        foreach (var d in new[] { Path.GetDirectoryName(Volatile.Read(ref homeLook).Running) ?? "", GameDir.Folder })
            if (d.Length > 0 && Path.Combine(d, "Lightwarden-sounds.bin") is var p && File.Exists(p)) return p;
        return "";
    }

    /// <summary>Once a frame, after the weather effects' own step.</summary>
    private void StepStormSound(bool on, bool here)
    {
        var c = config;
        var front = here ? weatherFx.FrontAge : -1f;
        var want = on && here && c.WxSound ? Math.Clamp(weatherFx.Mix.X, 0f, 1f) * (1f - weatherFx.Snow) : 0f;
        if (storm == null)
        {
            if (stormWhy.Length > 0 || want <= 0f && stormReads == null) return;
            if (stormReads == null && !homeFailed && Volatile.Read(ref homeLook).Running.Length == 0) return;
            stormReads ??= System.Threading.Tasks.Task.Run(ReadStorm);
            if (!stormReads.IsCompleted) return;
            try { storm = stormReads.Result; } catch (Exception e) { stormWhy = (e.InnerException ?? e).Message; }
            stormReads = null;
            if (storm == null) { if (stormWhy.Length == 0) stormWhy = "Lightwarden-sounds.bin isn't beside the ReShade add-on."; return; }
        }
        var m = storm.Mixer;
        if (front >= 1.2f && front < 5f && !stormBegun && want > 0f) { stormBegun = true; m.Begin(); }
        if (front < 0f)
        {
            if (stormBegun && stormFront < 20f) m.Cut();
            stormBegun = false;
        }
        if (front < 0f || front >= 5f) m.Late();
        stormFront = front;
        m.Loop = front < 0f ? want : want * StormEase((front - 6.5f) / 4.5f);
        var now = Environment.TickCount64;
        if (now >= stormAskedAt && (want > 0f || !m.Silent)) { stormAskedAt = now + 300; stormLoud = StormGameLoud(); stormShelter = here ? StormRoof() : 0f; }
        m.Loud = c.WxSound && LwOn && state != "Cutscene" ? stormLoud * (float.IsFinite(c.WxSoundLoud) ? Math.Clamp(c.WxSoundLoud, 0f, 2f) : 1f) : 0f;
        m.Shelter = stormShelter;
        storm.Wake();
    }
    private static float StormEase(float x) { x = Math.Clamp(x, 0f, 1f); return x * x * (3f - 2f * x); }

    private StormSound? ReadStorm()
    {
        var pack = StormPack();
        float[] Of(string name)
        {
            return pack.Length > 0 ? StormMixer.ReadPack(pack, name) : Array.Empty<float>();
        }
        var start = Of("Sandstorm_start"); var loop = Of("Sandstorm_loop");
        return start.Length + loop.Length < 4 ? null : new StormSound(new StormMixer(start, loop));
    }

    /// <summary>How loud the game's own ambient sounds are now.</summary>
    private static float StormGameLoud()
    {
        try
        {
            if (GameSettings == null) return 1f;
            uint Get(Dalamud.Game.Config.SystemConfigOption o, uint none) => GameSettings.TryGet(o, out uint v) ? v : none;
            if (Get(Dalamud.Game.Config.SystemConfigOption.IsSndMaster, 0) != 0 || Get(Dalamud.Game.Config.SystemConfigOption.IsSndEnv, 0) != 0) return 0f;
            if (!SweepGameInFront() && (Get(Dalamud.Game.Config.SystemConfigOption.IsSoundAlways, 0) == 0
                                        || Get(Dalamud.Game.Config.SystemConfigOption.IsSoundEnvAlways, 0) == 0)) return 0f;
            return Math.Min(Get(Dalamud.Game.Config.SystemConfigOption.SoundMaster, 100), 100u) * 0.01f
                 * (Math.Min(Get(Dalamud.Game.Config.SystemConfigOption.SoundEnv, 100), 100u) * 0.01f);
        }
        catch { return 1f; }
    }

    /// <summary>How much of a roof there is over the camera (0..1).</summary>
    private static readonly System.Numerics.Vector3[] StormUp =
    {
        new(0f, 1f, 0f), System.Numerics.Vector3.Normalize(new(0.9f, 1f, 0f)), System.Numerics.Vector3.Normalize(new(-0.9f, 1f, 0f)),
        System.Numerics.Vector3.Normalize(new(0f, 1f, 0.9f)), System.Numerics.Vector3.Normalize(new(0f, 1f, -0.9f)),
    };
    private unsafe float StormRoof()
    {
        if (stormRayBroken || !haveSnapshot) return 0f;
        try
        {
            if (FFXIVClientStructs.FFXIV.Common.Component.BGCollision.BGCollisionModule.Addresses.RaycastMaterialFilter.Value == 0) { stormRayBroken = true; return 0f; }
            var fw = FFXIVClientStructs.FFXIV.Client.System.Framework.Framework.Instance();
            var o = current.CameraOrigin;
            if (fw == null || fw->BGCollisionModule == null || !float.IsFinite(o.LengthSquared())) return 0f;
            var hits = 0;
            foreach (var d in StormUp)
                if (FFXIVClientStructs.FFXIV.Common.Component.BGCollision.BGCollisionModule.RaycastMaterialFilter(o, d, out _, 40f)) hits++;
            return StormEase((hits * 0.2f - 0.35f) / 0.6f);
        }
        catch (Exception e)
        {
            stormRayBroken = true;
            Log.Warning(e, "Lightwarden: the rays for the dust storm's sound under a roof failed; it sounds as in the open everywhere.");
            return 0f;
        }
    }
}
