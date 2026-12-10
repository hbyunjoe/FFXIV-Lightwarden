namespace Lightwarden;

internal static class RoofCamera
{
    public const int EnvOffset = 0x8F0;
    public const int Floats = 32;

    public static bool Rows(ReadOnlySpan<float> f, System.Numerics.Vector3 cam, float[] rows)
    {
        if (f.Length < Floats || rows.Length < 12) return false;
        var m = new double[4, 4];
        for (var r = 0; r < 3; r++) for (var c = 0; c < 3; c++) m[r, c] = f[4 * r + c];
        for (var c = 0; c < 3; c++) m[3, c] = f[12 + c];
        m[3, 3] = 1.0;
        var p = new double[4, 4];
        for (var r = 0; r < 4; r++) for (var c = 0; c < 4; c++) p[r, c] = f[16 + 4 * r + c];
        for (var r = 0; r < 4; r++) for (var c = 0; c < 4; c++) if (!double.IsFinite(m[r, c]) || !double.IsFinite(p[r, c])) return false;
        if (!float.IsFinite(cam.X) || !float.IsFinite(cam.Y) || !float.IsFinite(cam.Z)) return false;
        for (var a = 0; a < 3; a++)
            for (var b = 0; b < 3; b++)
                if (Math.Abs(m[a, 0] * m[b, 0] + m[a, 1] * m[b, 1] + m[a, 2] * m[b, 2] - (a == b ? 1.0 : 0.0)) > 0.02) return false;
        if (Math.Abs(p[0, 3]) > 1e-5 || Math.Abs(p[1, 3]) > 1e-5 || Math.Abs(p[2, 3]) > 1e-5 || Math.Abs(p[3, 3] - 1.0) > 1e-5) return false;
        var w = new double[4, 3];
        for (var r = 0; r < 4; r++)
            for (var c = 0; c < 3; c++)
            {
                var s = 0.0;
                for (var k = 0; k < 4; k++) s += m[r, k] * p[k, c];
                w[r, c] = s;
            }
        double[] scale = { 0.5, -0.5, 1.0 }, bias = { 0.5, 0.5, 0.0 };
        var o = new float[12];
        for (var i = 0; i < 3; i++)
        {
            double gx = scale[i] * w[0, i], gy = scale[i] * w[1, i], gz = scale[i] * w[2, i];
            var at = bias[i] + scale[i] * (cam.X * w[0, i] + cam.Y * w[1, i] + cam.Z * w[2, i] + w[3, i]);
            var len = Math.Sqrt(gx * gx + gy * gy + gz * gz);
            if (!(len >= 1.0 / 1000.0 && len <= 1.0 / 5.0) || !double.IsFinite(at) || at < -0.5 || at > 1.5) return false;
            if (i == 2 && !(-gy / len >= 0.2)) return false;
            o[4 * i] = (float)gx; o[4 * i + 1] = (float)gy; o[4 * i + 2] = (float)gz; o[4 * i + 3] = (float)at;
        }
        Array.Copy(o, rows, 12);
        return true;
    }
}
