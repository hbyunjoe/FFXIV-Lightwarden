using System;

namespace Lightwarden;

internal static class StackLens
{
    private const double Plastic = 1.32471795724474602596;
    private const double R2a = 1.0 / Plastic, R2b = 1.0 / (Plastic * Plastic);
    public static void R2(long i, out double u, out double v)
    {
        u = Frac(0.5 + R2a * i);
        v = Frac(0.5 + R2b * i);
    }
    private static double Frac(double x) => x - Math.Floor(x);

    private const double GoldenTurn = 0.38196601125010515;
    public static void Sunflower(long i, int n, out double u, out double v)
    {
        var k = (long)(((i % n) + n) % n);
        u = (k + 0.5) / n;
        v = Frac(0.5 + GoldenTurn * k);
    }

    public sealed class Aperture
    {
        private const int NA = 2048, NQ = 1024;
        private readonly double[] angCdf = new double[NA + 1];
        private readonly double[] radCdf = new double[NQ + 1];
        public readonly int Blades;
        public readonly double Rotation, Curve, Bubble, Rings, Anamorphic;

        public Aperture(int blades, double rotationDeg, double curve, double bubble, double rings, double anamorphic)
        {
            Blades = blades >= 3 && blades <= 64 ? blades : 0;
            Rotation = double.IsFinite(rotationDeg) ? rotationDeg : 0.0;
            Curve = double.IsFinite(curve) ? Math.Clamp(curve, 0.0, 1.0) : 0.3;
            Bubble = double.IsFinite(bubble) ? Math.Clamp(bubble, 0.0, 1.0) : 0.0;
            Rings = double.IsFinite(rings) ? Math.Clamp(rings, 0.0, 1.0) : 0.0;
            Anamorphic = double.IsFinite(anamorphic) ? Math.Clamp(anamorphic, 1.0, 4.0) : 1.0;
            angCdf[0] = 0.0;
            for (var k = 0; k < NA; ++k)
            {
                var r = BladeR((k + 0.5) / NA * 2.0 * Math.PI);
                angCdf[k + 1] = angCdf[k] + r * r;
            }
            for (var k = 0; k <= NA; ++k) angCdf[k] /= angCdf[NA];
            radCdf[0] = 0.0;
            for (var k = 0; k < NQ; ++k)
            {
                var q = (k + 0.5) / NQ;
                radCdf[k + 1] = radCdf[k] + Math.Max(Rim(q), 1e-6) * q;
            }
            for (var k = 0; k <= NQ; ++k) radCdf[k] /= radCdf[NQ];
        }

        public double BladeR(double phi)
        {
            if (Blades < 3) return 1.0;
            var seg = 2.0 * Math.PI / Blades;
            var t = phi - Rotation * Math.PI / 180.0;
            var a = t - seg * Math.Floor(t / seg) - 0.5 * seg;
            var straight = Math.Cos(0.5 * seg) / Math.Cos(a);
            return straight + (1.0 - straight) * Curve;
        }

        public double Rim(double q)
        {
            if (Bubble <= 0.0 && Rings <= 0.0) return 1.0;
            q = Math.Clamp(q, 0.0, 1.0);
            var q6 = q * q * q; q6 *= q6;
            return (1.0 + (0.3 + 2.8 * q6 - 1.0) * Bubble) * (1.0 + Rings * 0.7 * Math.Sin(q * 25.13));
        }

        private static double Inverse(double[] cdf, double u)
        {
            var n = cdf.Length - 1;
            int lo = 0, hi = n;
            while (hi - lo > 1)
            {
                var mid = (lo + hi) >> 1;
                if (cdf[mid] <= u) lo = mid; else hi = mid;
            }
            var span = cdf[hi] - cdf[lo];
            var f = span > 0.0 ? (u - cdf[lo]) / span : 0.5;
            return (lo + Math.Clamp(f, 0.0, 1.0)) / n;
        }

        public void Point(long i, out double x, out double y) => Point(i, 0, out x, out y);

        public void Point(long i, int n, out double x, out double y)
        {
            double u, v;
            if (n > 0) Sunflower(i, n, out u, out v); else R2(i, out u, out v);
            var phi = Inverse(angCdf, v) * 2.0 * Math.PI;
            var q = Inverse(radCdf, u);
            var r = q * BladeR(phi);
            x = r * Math.Cos(phi);
            y = r * Math.Sin(phi);
        }
    }

    public static double ApertureRadius(double kOverWidth, double focus, double m11) =>
        m11 > 1e-6 && double.IsFinite(m11) ? 2.0 * kOverWidth * focus / m11 : 0.0;

    public static void Offset(double px, double py, double radius, double anamorphic, out float ax, out float ay)
    {
        ax = (float)(radius * px / Math.Max(anamorphic, 1.0));
        ay = (float)(-radius * py);
    }

    public static unsafe bool Perspective(float* p) =>
        float.IsFinite(p[0]) && float.IsFinite(p[5]) && p[0] > 1e-4f && p[5] > 1e-4f && MathF.Abs(p[11] + 1f) < 1e-3f
        && p[3] == 0f && p[7] == 0f && p[15] == 0f;

    public static unsafe void ShiftView(float* v, float ax, float ay)
    {
        v[12] -= ax;
        v[13] -= ay;
    }

    public static unsafe void ShiftProjection(float* p, float ax, float ay, float focus)
    {
        p[8] += ax * p[0] * p[11] / focus;
        p[9] += ay * p[5] * p[11] / focus;
    }

    public static float Share(float smoothing, int frames) =>
        frames > 0 ? Math.Clamp(smoothing / MathF.Sqrt(frames), 0f, 1f) : 1f;

    public const float EvenShareScale = 5f / 3f;
    public static float ShareEven(float smoothing, int frames) => Share(smoothing * EvenShareScale, frames);
}
