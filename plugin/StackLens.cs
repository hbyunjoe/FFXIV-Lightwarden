using System;

namespace Lightwarden;

// (plugin 0.93) the stacked depth of field's lens: which point of the aperture each frame's camera goes to, and what that does to
// the game's camera matrices. No game access here, so a test program builds this file on its own.
//
// A thin lens seen one ray bundle at a time: a pinhole camera at a point of the lens, its view moved across the lens and its
// projection shifted back (an off-centre frustum) so the plane in focus lands where it does for the lens's centre. A point at
// distance d then moves on screen by the lens offset x (1/S - 1/d) x the focal length in pixels; the frames' average is the
// lens's blur, with what's behind edges and through soft edges really seen.
internal static class StackLens
{
    // ---- the R2 sequence (Roberts 2018, the plastic number's Kronecker sequence): any run of consecutive points is spread evenly
    // over the unit square, so whichever run of frames the render lets through to the sum covers the lens evenly too
    private const double Plastic = 1.32471795724474602596;
    private const double R2a = 1.0 / Plastic, R2b = 1.0 / (Plastic * Plastic);
    public static void R2(long i, out double u, out double v)
    {
        u = Frac(0.5 + R2a * i);
        v = Frac(0.5 + R2b * i);
    }
    private static double Frac(double x) => x - Math.Floor(x);

    // (1.161) the even pattern: a sunflower of n points (Vogel 1979), point k at the radius share (k + 1/2) / n of the area and
    // the golden angle k x 137.5 degrees round. The most even spread of n points on a disc: no rows (R2's, bent into a circle,
    // left rows and crowding near the middle). Any n frames in a row are the whole sunflower (k = i mod n), so whichever
    // n frames the render lets through to the sum are all of it.
    private const double GoldenTurn = 0.38196601125010515;   // 2 - the golden ratio: the golden angle in turns
    public static void Sunflower(long i, int n, out double u, out double v)
    {
        var k = (long)(((i % n) + n) % n);
        u = (k + 0.5) / n;
        v = Frac(0.5 + GoldenTurn * k);
    }

    // ---- the aperture, as Lightwarden DoF (2.3) draws its bokeh: radius 1 toward each angle phi, a polygon of Blades sides
    // inscribed in the circle with its blades rounded toward it by Curve, turned by Rotation degrees; its light weighted by the
    // soap bubble's rim and the onion rings. The points are drawn with the density of that light (the angle by R(phi)^2, the
    // radius share q by Rim(q) q), so every frame counts the same in the sum.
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
            // the cumulative shares, by the midpoint rule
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

        // Lightwarden_DoF.fx's BladeR: the aperture's radius toward phi (radians, the bokeh's own space) for a circle of radius 1
        public double BladeR(double phi)
        {
            if (Blades < 3) return 1.0;
            var seg = 2.0 * Math.PI / Blades;
            var t = phi - Rotation * Math.PI / 180.0;
            var a = t - seg * Math.Floor(t / seg) - 0.5 * seg;   // from the middle of the nearest edge
            var straight = Math.Cos(0.5 * seg) / Math.Cos(a);
            return straight + (1.0 - straight) * Curve;
        }

        // Lightwarden_DoF.fx's Rim: the bokeh's brightness at q (0 its middle, 1 its edge)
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

        // the i-th point, in the bokeh's own space as Lightwarden DoF's gather draws it (x right, y down on screen; the far
        // background's bokeh has this shape), inside the shape's radius 1 (before the anamorphic squeeze)
        public void Point(long i, out double x, out double y) => Point(i, 0, out x, out y);

        // (1.161) n > 0: the even pattern of n points (Sunflower), else R2
        public void Point(long i, int n, out double x, out double y)
        {
            double u, v;
            if (n > 0) Sunflower(i, n, out u, out v); else R2(i, out u, out v);
            var phi = Inverse(angCdf, v) * 2.0 * Math.PI;
            var q = Inverse(radCdf, u);   // the radius share, with the density Rim(q) q (the q: a ring's area)
            var r = q * BladeR(phi);
            x = r * Math.Cos(phi);
            y = r * Math.Sin(phi);
        }
    }

    // ---- the camera at a point of the lens. The game's matrices (row vectors: clip = view position x P; FFXIV's camera looks
    // down its -z, P's M34 = -1, reversed infinite depth) after its SetMatrices made them:
    //   view: moved by (ax, ay) metres along the camera's own right and up: M41 -= ax, M42 -= ay;
    //   projection: shifted back so the plane at distance S stays put: M31 += ax M11 M34 / S, M32 += ay M22 M34 / S.
    // A point at distance d then moves on screen (pixels, x right, y down) by (ax, -ay) x f (1/S - 1/d), f the focal length in
    // pixels (M11 x the width / 2): the far background by +(ax, -ay) f / S, which is the bokeh's own shape when (ax, -ay) is
    // the aperture's point (x / squeeze, y) x the far blur radius K x S / f.

    // the aperture's radius (m) for Lightwarden DoF's blur radius at infinity K (pixels of a picture `width` wide), the focus S
    // (m) and the projection's M11 (f = M11 x width / 2)
    public static double ApertureRadius(double kOverWidth, double focus, double m11) =>
        m11 > 1e-6 && double.IsFinite(m11) ? 2.0 * kOverWidth * focus / m11 : 0.0;

    // the lens offset (m, the camera's right and up) for an aperture point and that radius
    public static void Offset(double px, double py, double radius, double anamorphic, out float ax, out float ay)
    {
        ax = (float)(radius * px / Math.Max(anamorphic, 1.0));
        ay = (float)(-radius * py);
    }

    // a projection Lightwarden can shift: a perspective one, w = -z (M34 -1; M14 M24 M44 0), finite and positive scales
    public static unsafe bool Perspective(float* p) =>
        float.IsFinite(p[0]) && float.IsFinite(p[5]) && p[0] > 1e-4f && p[5] > 1e-4f && MathF.Abs(p[11] + 1f) < 1e-3f
        && p[3] == 0f && p[7] == 0f && p[15] == 0f;

    public static unsafe void ShiftView(float* v, float ax, float ay)
    {
        v[12] -= ax;   // M41
        v[13] -= ay;   // M42
    }

    public static unsafe void ShiftProjection(float* p, float ax, float ay, float focus)
    {
        p[8] += ax * p[0] * p[11] / focus;   // M31 += ax M11 M34 / S
        p[9] += ay * p[5] * p[11] / focus;   // M32 += ay M22 M34 / S
    }

    // the share of Lightwarden DoF's own blur each frame keeps: about the gap between neighbouring points of the lens
    public static float Share(float smoothing, int frames) =>
        frames > 0 ? Math.Clamp(smoothing / MathF.Sqrt(frames), 0f, 1f) : 1f;

    // (1.161) with the even pattern: Lightwarden DoF 4.3 draws each frame's own blur soft-edged (a cone, not a flat disc), which
    // needs 5/3 of the radius to fill between the points (1.2 -> 2.0 of the gap's scale). Tested: a bright point's bokeh at 1024
    // frames goes from 29 % to 5 % unevenness (from 55 % to 7 % at 32 frames), its edge as sharp
    public const float EvenShareScale = 5f / 3f;
    public static float ShareEven(float smoothing, int frames) => Share(smoothing * EvenShareScale, frames);
}
