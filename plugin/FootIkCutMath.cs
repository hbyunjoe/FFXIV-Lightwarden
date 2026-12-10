using System.Numerics;

namespace Lightwarden;

/// <summary>The cutscene feet's limits and timings.</summary>
internal static class CutFeetRules
{
    public const float DefaultMax = 0.06f, MinMax = 0.02f, MaxMax = 0.15f;
    public const int DefaultChars = 6, MaxChars = 12;
    public const float Range = 25f;
    public const float BodyRadius = 1.0f;
    public const float Window = 0.10f;
    public const float StillAcross = 0.015f;
    public const float StillUp = 0.010f;
    public const float StepAcross = 0.25f;
    public const float StepUp = 0.15f;
    public const float BodyWalk = 0.30f;
    public const float Teleport = 0.30f;
    public const float FlatPitch = 0.14f;
    public const float EaseIn = 0.12f;
    public const float QuickFor = 0.30f;
    public const float QuickWindow = 0.03f;
    public const float QuickEaseIn = 0.05f;
    public const float EaseOut = 0.06f;
    public const float FollowRate = 0.25f;
    public const float PitchRate = 1.5f;
    public const float MaxPitch = FootPlan.MaxPitch;
    public const int RayRefresh = 30;
    public const float RayMoved = 0.01f;
    public const float RayAbove = 0.35f, RayLength = 0.7f;

    public static float ClampMax(float max) => float.IsFinite(max) ? Math.Clamp(max, MinMax, MaxMax) : DefaultMax;
}

/// <summary>Rule 3: who the camera sees.</summary>
internal static class CutView
{
    /// <summary>Whether a ball (centre p, radius r) is in the camera's view (vertical field of view fovY in radians, width over height aspect) and within maxDist of it; dist is the distance from the camera to p.</summary>
    public static bool InView(Vector3 cam, Vector3 look, float fovY, float aspect, Vector3 p, float r, float maxDist, out float dist)
    {
        dist = Vector3.Distance(cam, p);
        if (!float.IsFinite(dist) || dist > maxDist + r) return false;
        if (dist <= r) return true;
        var f = look - cam;
        if (!(f.LengthSquared() > 1e-8f) || !float.IsFinite(f.X + f.Y + f.Z)) return false;
        f = Vector3.Normalize(f);
        if (!(fovY > 0.01f && fovY < 3.1f) || !(aspect > 0.1f && aspect < 10f)) return false;
        var right = Vector3.Cross(Vector3.UnitY, f);
        if (right.LengthSquared() < 1e-8f) right = Vector3.UnitX;
        right = Vector3.Normalize(right);
        var up = Vector3.Cross(f, right);
        var d = p - cam;
        var z = Vector3.Dot(d, f);
        if (z < -r) return false;
        var ty = MathF.Tan(fovY * 0.5f);
        var tx = ty * aspect;
        var cy = 1f / MathF.Sqrt(1f + ty * ty);
        var cx = 1f / MathF.Sqrt(1f + tx * tx);
        var x = Vector3.Dot(d, right);
        var y = Vector3.Dot(d, up);
        return MathF.Abs(x) - z * tx <= r / cx && MathF.Abs(y) - z * ty <= r / cy;
    }
}

/// <summary>One foot of a cutscene's actor, once a frame (rule 2).</summary>
internal sealed class CutFoot
{
    public enum Why : byte { None, Settling, Moving, NotFlat, Far, NoGround, Planted }

    private const int Cap = 64;
    private readonly float[] ht = new float[Cap], hx = new float[Cap], hy = new float[Cap], hz = new float[Cap];
    private int head, count;
    private float now;

    public float Weight { get; private set; }
    public float Shift { get; private set; }
    public float Pitch { get; private set; }
    public Why State { get; private set; }

    public struct Input
    {
        public float Dt;
        public Vector3 Ankle;
        public float SoleHeel, SoleToe;
        public float Span;
        public float GHeel, GToe;
        public float Max;
        public float Body;
        public bool Quick;
    }

    public void Reset()
    {
        head = 0; count = 0; now = 0f;
        Weight = 0f; Shift = 0f; Pitch = 0f; State = Why.None;
    }

    /// <summary>The time the track covers now (s).</summary>
    public float Covered => count > 1 ? now - ht[(head - count + 1 + Cap) % Cap] : 0f;

    private void Push(Vector3 p)
    {
        head = (head + 1) % Cap;
        ht[head] = now; hx[head] = p.X; hy[head] = p.Y; hz[head] = p.Z;
        if (count < Cap) count++;
    }

    /// <summary>Whether the ankle has stayed still for the window (its range across and up over the samples within it).</summary>
    private bool StillForWindow(float window = CutFeetRules.Window)
    {
        if (count < 2) return false;
        float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
        var covered = 0f;
        for (var k = 0; k < count; k++)
        {
            var i = (head - k + Cap) % Cap;
            var age = now - ht[i];
            if (age > window + 1e-5f) { covered = window; break; }
            covered = age;
            minX = MathF.Min(minX, hx[i]); maxX = MathF.Max(maxX, hx[i]);
            minY = MathF.Min(minY, hy[i]); maxY = MathF.Max(maxY, hy[i]);
            minZ = MathF.Min(minZ, hz[i]); maxZ = MathF.Max(maxZ, hz[i]);
        }
        if (covered < window - 1e-4f) return false;
        var across = MathF.Sqrt((maxX - minX) * (maxX - minX) + (maxZ - minZ) * (maxZ - minZ));
        return across <= CutFeetRules.StillAcross && maxY - minY <= CutFeetRules.StillUp;
    }

    /// <summary>One frame; out the ankle's move (world m, up positive) and the foot's tilt (rad), weights in.</summary>
    public void Update(in Input inp, out float shift, out float pitch)
    {
        var max = CutFeetRules.ClampMax(inp.Max);
        var dt = inp.Dt;
        if (!float.IsFinite(dt) || dt < 0f) dt = 0f;
        dt = MathF.Min(dt, 0.25f);
        if (dt > 0f)
        {
            if (!float.IsFinite(inp.Ankle.X + inp.Ankle.Y + inp.Ankle.Z)) { Reset(); shift = 0f; pitch = 0f; return; }
            var moving = false;
            if (count > 0)
            {
                var dx = inp.Ankle.X - hx[head];
                var dy = inp.Ankle.Y - hy[head];
                var dz = inp.Ankle.Z - hz[head];
                var across = MathF.Sqrt(dx * dx + dz * dz);
                if (across > CutFeetRules.Teleport || MathF.Abs(dy) > CutFeetRules.Teleport) Reset();
                else moving = across / dt > CutFeetRules.StepAcross || MathF.Abs(dy) / dt > CutFeetRules.StepUp;
            }
            if (inp.Body > CutFeetRules.BodyWalk) moving = true;
            now += dt;
            Push(inp.Ankle);
            var quick = inp.Quick && now <= CutFeetRules.QuickFor;
            var still = !moving && StillForWindow(quick ? CutFeetRules.QuickWindow : CutFeetRules.Window);
            var gapH = inp.SoleHeel - inp.GHeel;
            var near = float.IsFinite(gapH) && MathF.Abs(gapH) <= max;
            var own = inp.Span > 0.04f && float.IsFinite(inp.SoleToe) ? MathF.Atan2(inp.SoleToe - inp.SoleHeel, inp.Span) : 0f;
            var flat = float.IsFinite(own) && MathF.Abs(own) <= CutFeetRules.FlatPitch;
            if (!float.IsFinite(gapH)) State = Why.NoGround;
            else if (moving) State = Why.Moving;
            else if (!near) State = Why.Far;
            else if (!flat) State = Why.NotFlat;
            else if (!still) State = Why.Settling;
            else State = Why.Planted;
            if (State == Why.Planted)
            {
                var targetShift = -gapH;
                var targetPitch = 0f;
                var gapT = inp.SoleToe - inp.GToe;
                var rise = inp.GToe - inp.GHeel;
                if (inp.Span > 0.04f && float.IsFinite(gapT) && MathF.Abs(rise) <= inp.Span * MathF.Tan(CutFeetRules.MaxPitch) + 0.02f)
                {
                    var most = MathF.Min(CutFeetRules.MaxPitch, MathF.Atan2(max, inp.Span));
                    targetPitch = Math.Clamp(-MathF.Atan2(gapT - gapH, inp.Span), -most, most);
                }
                if (Weight <= 0f) { Shift = targetShift; Pitch = targetPitch; }
                else
                {
                    Shift = LegIk.Approach(Shift, targetShift, CutFeetRules.FollowRate * dt);
                    Pitch = LegIk.Approach(Pitch, targetPitch, CutFeetRules.PitchRate * dt);
                }
                Weight = MathF.Min(1f, Weight + dt / (quick ? CutFeetRules.QuickEaseIn : CutFeetRules.EaseIn));
            }
            else
            {
                Weight = MathF.Max(0f, Weight - dt / CutFeetRules.EaseOut);
                if (Weight <= 0f) { Shift = 0f; Pitch = 0f; }
            }
            Shift = Math.Clamp(Shift, -max, max);
            Pitch = Math.Clamp(Pitch, -CutFeetRules.MaxPitch, CutFeetRules.MaxPitch);
            if (!float.IsFinite(Shift) || !float.IsFinite(Pitch) || !float.IsFinite(Weight)) { Reset(); shift = 0f; pitch = 0f; return; }
        }
        shift = Math.Clamp(Shift * Weight, -max, max);
        pitch = Pitch * Weight;
    }
}
