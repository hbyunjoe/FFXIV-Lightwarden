using System;
using FFXIVClientStructs.FFXIV.Client.Graphics.PostEffect;
using FFXIVClientStructs.FFXIV.Client.Graphics.Render;

namespace Lightwarden;

public sealed unsafe partial class Plugin
{
    private int dlssSizeWant = int.MinValue, dlssSizeTries;
    private bool sizeWasHeld;
    private long dlssSizeSince, dlssSizeTriedAt, dlssSizeFollowUntil;
    /// <summary>The last thing the size change did or found, for the page (empty: nothing to say).</summary>
    internal string DlssSizeLiveNote = "";

    /// <summary>The render height the game draws at this frame (the word before the one it's heading for).</summary>
    private static ushort RenderHeightNow(RenderTargetManager* rtm) => *(ushort*)((byte*)&rtm->RenderHeight - 2);
    /// <summary>The game's own mark that its render height is in force (the byte after the limits; read only).</summary>
    private static byte RenderHeightMark(RenderTargetManager* rtm) => *((byte*)&rtm->MinRenderHeight + 2);
    private long dlssMarkSince, dlssMarkTriedAt, dlssOffSince;
    private int dlssMarkTries;
    private bool dlssOffSaid;

    /// <summary>With the size picked in force.</summary>
    private void DlssSizeSettle(GraphicsConfig* gc, Dlss* d, RenderTargetManager* rtm, long t)
    {
        if (gc == null || d == null || rtm == null || gc->GraphicsRezoUpscaleType != 2 || d->QueriedOutputWidth == 0)
        { dlssMarkSince = 0; dlssOffSince = 0; return; }
        var a = d->Applied;
        var h = RenderHeightNow(rtm);
        if (a.MaxHeight is < 200 or > 16384 || h <= 200) { dlssMarkSince = 0; dlssOffSince = 0; return; }
        if (!gc->DynamicRezoActive)
        {
            dlssMarkSince = 0;
            if (rtm->MaxRenderHeight == a.MaxHeight) { dlssOffSince = 0; dlssOffSaid = false; return; }
            if (dlssOffSince == 0) { dlssOffSince = t; return; }
            if (t - dlssOffSince < 1000 || dlssOffSaid) return;
            dlssOffSaid = true;
            Log.Warning($"Lightwarden: DLSS render size: with dynamic resolution off the game still draws at height {h} (its "
                + $"limits {rtm->MinRenderHeight} to {rtm->MaxRenderHeight}, heading for {rtm->RenderHeight}, mark "
                + $"{RenderHeightMark(rtm)}) while its DLSS runs {a.OutputWidth} x {a.OutputHeight} from {a.OptimalWidth} x "
                + $"{a.OptimalHeight} (heights {a.MinHeight} to {a.MaxHeight}): nothing written; a restart puts it right.");
            return;
        }
        dlssOffSince = 0; dlssOffSaid = false;
        var settled = rtm->MaxRenderHeight == a.MaxHeight && rtm->MinRenderHeight == a.MinHeight && rtm->RenderHeight == h
                      && rtm->MinRenderHeight == rtm->MaxRenderHeight && h == rtm->MaxRenderHeight && h < a.OutputHeight;
        if (!settled) { dlssMarkSince = 0; return; }
        if (RenderHeightMark(rtm) != 0)
        {
            if (dlssMarkTries > 0)
                Log.Information($"Lightwarden: DLSS render size: the game's mark for its render height is set again (after {dlssMarkTries} "
                    + $"nudge(s); height {h}).");
            dlssMarkSince = 0; dlssMarkTries = 0;
            return;
        }
        if (dlssMarkSince == 0) { dlssMarkSince = t; return; }
        if (t - dlssMarkSince < 500 || dlssMarkTries >= 3 || (dlssMarkTries > 0 && t - dlssMarkTriedAt < 1000)) return;
        rtm->RenderHeight = (ushort)(h - 1);
        dlssMarkTriedAt = t;
        ++dlssMarkTries;
        Log.Information($"Lightwarden: DLSS render size: the game's mark for its render height is clear (height {h}, limits "
            + $"{rtm->MinRenderHeight} to {rtm->MaxRenderHeight}): its height nudged once so its own update sets it (try {dlssMarkTries}).");
    }

    /// <summary>Each frame update.</summary>
    private void DlssSizeLiveTick()
    {
        var c = config;
        if (SizeHeld || !c.DlssControls && !sizeWasHeld && atmos.TryReadCamera(out var left) && (left.DlssStatus & 9u) == 9u) sizeWasHeld = true;
        if (!(c.DlssControls && c.DlssSizeLive) && !sizeWasHeld || AddonMinorNow < DlssCtlAddonMinor) { dlssSizeWant = int.MinValue; DlssSizeLiveNote = ""; return; }
        if (!atmos.TryReadCamera(out var rd)) return;
        var st = rd.DlssStatus;
        if ((st & 1u) == 0 || (st & 2u) == 0 || (st & 16u) == 0) return;
        var want = SizeAsked;
        var now = (st & 8u) != 0 ? (int)((st >> 24) & 0xFFu) : 0;
        var t = Environment.TickCount64;
        if (want != dlssSizeWant) { dlssSizeWant = want; dlssSizeSince = t; dlssSizeTries = 0; }
        try
        {
            var gc = GraphicsConfig.Instance();
            var pem = PostEffectManager.Instance();
            var rtm = RenderTargetManager.Instance();
            var d = pem != null ? pem->Dlss : null;
            if (t < dlssSizeFollowUntil && gc != null && d != null && rtm != null && gc->GraphicsRezoUpscaleType == 2 && gc->DynamicRezoActive
                && d->QueriedOutputWidth != 0 && d->Applied.MaxHeight is >= 200 and <= 16384 && rtm->MaxRenderHeight != d->Applied.MaxHeight)
            {
                var h = RenderHeightNow(rtm);
                if (h > 200 && rtm->RenderHeight == h) rtm->RenderHeight = (ushort)(h - 1);
            }
            if (want == now)
            {
                if (dlssSizeTries > 0 && (d == null || rtm == null || rtm->MaxRenderHeight == d->Applied.MaxHeight))
                {
                    DlssSizeLiveNote = "the render size changed while playing";
                    Log.Information($"Lightwarden: DLSS render size: now {(now == 0 ? "the game's own" : now + " %")}, changed while playing"
                        + (d != null ? $" (rendering {d->Applied.OptimalWidth} x {d->Applied.OptimalHeight})." : "."));
                    dlssSizeTries = 0;
                }
                DlssSizeSettle(gc, d, rtm, t);
                if (!SizeHeld && dlssMarkSince == 0) sizeWasHeld = false;
                return;
            }
            if (t - dlssSizeSince < 1000 || dlssSizeTries >= 3 || (dlssSizeTries > 0 && t - dlssSizeTriedAt < 3000)) return;
            if (gc == null || d == null || rtm == null) { DlssSizeLiveNote = "the game has no DLSS set up now"; return; }
            if (gc->GraphicsRezoUpscaleType != 2) { DlssSizeLiveNote = "NVIDIA DLSS isn't the game's upscaling now"; return; }
            if (!gc->DynamicRezoActive) { DlssSizeLiveNote = "waiting: the game's dynamic resolution isn't active now"; return; }
            uint qw = d->QueriedOutputWidth, qh = d->QueriedOutputHeight;
            if (qw == 0) return;
            var a = d->Applied;
            var hNow = RenderHeightNow(rtm);
            var sane = qw is >= 640 and <= 16384 && qh is >= 360 and <= 16384 && a.OutputWidth == qw && a.OutputHeight == qh
                       && a.OptimalWidth is > 0 && a.OptimalWidth <= qw && a.OptimalHeight is > 0 && a.OptimalHeight <= qh
                       && rtm->MaxRenderHeight == a.MaxHeight && rtm->MinRenderHeight == a.MinHeight
                       && hNow > 200 && hNow <= qh && rtm->RenderHeight >= rtm->MinRenderHeight && rtm->RenderHeight <= rtm->MaxRenderHeight;
            dlssSizeTriedAt = t;
            ++dlssSizeTries;
            if (!sane)
            {
                dlssSizeTries = 3;
                DlssSizeLiveNote = "the game's DLSS record doesn't look as expected, so it's left alone (" + ReportThis + ")";
                Log.Warning($"Lightwarden: DLSS render size: the game's record isn't as expected (asked for {qw} x {qh}; runs "
                    + $"{a.OutputWidth} x {a.OutputHeight} from {a.OptimalWidth} x {a.OptimalHeight}, heights {a.MinHeight} to {a.MaxHeight}; the manager's "
                    + $"{rtm->MinRenderHeight} to {rtm->MaxRenderHeight}, heading for {rtm->RenderHeight}, now {hNow}): nothing written.");
                return;
            }
            d->QueriedOutputWidth = 0;
            if (rtm->RenderHeight == hNow) rtm->RenderHeight = (ushort)(hNow - 1);
            dlssSizeFollowUntil = t + 3000;
            dlssMarkSince = 0; dlssMarkTries = 0;
            DlssSizeLiveNote = "asked the game to take the new size";
            Log.Information($"Lightwarden: DLSS render size: {(want == 0 ? "the game's own" : want + " %")} picked, {(now == 0 ? "the game's own" : now + " %")} in "
                + $"force: the game is made to ask DLSS for its sizes again (try {dlssSizeTries}; the picture {qw} x {qh}, rendering "
                + $"{a.OptimalWidth} x {a.OptimalHeight}, the height now {hNow}).");
        }
        catch (Exception e)
        {
            dlssSizeTries = 3;
            DlssSizeLiveNote = "the change failed (" + ReportThis + ")";
            Log.Error(e, "Lightwarden: DLSS render size while playing");
        }
    }

    private bool dlssJmHeld;
    private float dlssJmGame;

    /// <summary>The game's numbers behind the camera's jitter.</summary>
    internal static bool DlssJitterNumbers(out float jm, out float rezo, out int hNow, out int hMax, out int resH)
    {
        jm = rezo = 0f; hNow = hMax = resH = 0;
        var gc = GraphicsConfig.Instance();
        var rtm = RenderTargetManager.Instance();
        if (gc == null || rtm == null) return false;
        jm = gc->JitterMultiplier; rezo = gc->GraphicsRezoScale;
        hNow = RenderHeightNow(rtm);
        hMax = rtm->MaxRenderHeight; resH = (int)rtm->Resolution_Height;
        return float.IsFinite(jm) && jm is > 0.01f and < 16f && float.IsFinite(rezo) && rezo is > 0.2f and < 1.01f
               && resH is >= 200 and <= 16384 && hNow is >= 200 and <= 16384 && hNow <= resH + resH / 50 && hMax >= hNow && hMax <= 16384;
    }
    /// <summary>How much of the jitter DLSS is told the camera really moves by, with a multiplier of jm (1: all of it).</summary>
    internal static float DlssJitterShare(float jm, float rezo, int hNow, int hMax, int resH)
    {
        var r = (float)hNow / hMax * rezo;
        return ((jm - 0.001f) * r * r + 0.001f) * hNow / resH;
    }
    /// <summary>The multiplier at which the camera moves by what DLSS is told.</summary>
    internal static float DlssJitterNeed(float rezo, int hNow, int hMax, int resH)
    {
        var r = (float)hNow / hMax * rezo;
        return Math.Clamp(((float)resH / hNow - 0.001f) / (r * r) + 0.001f, 0.05f, 12f);
    }

    /// <summary>Each frame update.</summary>
    private void DlssJitterTick()
    {
        var gc = GraphicsConfig.Instance();
        var on = config.DlssJitterMatch && gc != null && gc->GraphicsRezoUpscaleType == 2;
        if (!on) { DlssJitterRelease(); return; }
        if (!dlssJmHeld)
        {
            if (!DlssJitterNumbers(out var jm0, out _, out _, out _, out _)) return;
            dlssJmGame = jm0; dlssJmHeld = true;
            Log.Information($"Lightwarden: DLSS jitter test on: the game's jitter multiplier was {jm0:0.###}.");
        }
        if (!DlssJitterNumbers(out _, out var rezo, out var hNow, out var hMax, out var resH)) return;
        gc->JitterMultiplier = DlssJitterNeed(rezo, hNow, hMax, resH);
    }
    private void DlssJitterRelease()
    {
        if (!dlssJmHeld) return;
        dlssJmHeld = false;
        var gc = GraphicsConfig.Instance();
        if (gc == null) return;
        gc->JitterMultiplier = dlssJmGame;
        Log.Information($"Lightwarden: DLSS jitter test off: the game's jitter multiplier back at {dlssJmGame:0.###}.");
    }

    /// <summary>The jitter's state in words, for the page.</summary>
    internal string DlssJitterText()
    {
        if (!DlssJitterNumbers(out var jm, out var rezo, out var hNow, out var hMax, out var resH)) return "the game's numbers aren't readable now";
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        var gc = GraphicsConfig.Instance();
        if (gc == null || gc->GraphicsRezoUpscaleType != 2) return "NVIDIA DLSS isn't the game's upscaling now";
        var share = DlssJitterShare(jm, rezo, hNow, hMax, resH);
        var s = "the camera moves by " + (100f * share).ToString("0", inv) + " % of the jitter DLSS is told (multiplier "
              + jm.ToString("0.###", inv) + ", scale " + rezo.ToString("0.###", inv) + ", render height " + hNow + " of " + hMax + ", divided by " + resH + ")";
        if (dlssJmHeld) s += "; the game's own multiplier was " + dlssJmGame.ToString("0.###", inv);
        return s;
    }
}
