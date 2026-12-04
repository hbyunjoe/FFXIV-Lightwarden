using System.Numerics;

namespace Lightwarden;

// (1.71 TL; its own file in 1.205) Picking what is under the pointer on the picture, as the GPose autofocus's middle mouse does
// (GposeAf.cs): the button's gestures (PickInput), what a pick finds there (PickFind: a face, a hand, or a point in the world) and the
// camera's projection it uses (PickCam). No game types here.

/// <summary>(1.71 TL) The middle button's gestures, from its state sampled every frame of the UI (the plugin's draw).</summary>
internal sealed class PickInput
{
    public const double ClickSeconds = 0.25;   // a click: let go within this ...
    public const float ClickPixels = 6f;       // ... having moved less than this (ImGui's own drag threshold)
    public const double DoubleSeconds = 0.30;  // a double click: the next press within this of a click's press (ImGui's own) ...
    public const float DoublePixels = 6f;      // ... and this near it (ImGui's own)

    public enum Kind : byte { Press = 1, Hold = 2, Click = 3, Release = 4, Double = 5 }

    /// <summary>A gesture: its time (s), where (px, and 0-1 of the screen from the top left), and the press it belongs to (a cut
    /// drops the rest of the press it falls in).</summary>
    public readonly record struct Gesture(Kind Kind, double T, Vector2 Px, Vector2 Uv, int Press);

    /// <summary>A press on the picture is held and counts.</summary>
    public bool Down { get; private set; }
    /// <summary>... and is past a click (held longer, or moved): the focus follows the pointer.</summary>
    public bool Holding { get; private set; }
    /// <summary>The presses counted (each gesture carries its press's number).</summary>
    public int Press { get; private set; }
    private double pressT, clickT = double.NegativeInfinity;
    private Vector2 pressPx, clickPx;
    private bool wasDown, clickWas, pressDouble;

    /// <summary>One sample: the time (s), the button, the pointer (px), the screen's size (px), and whether the pointer is on the
    /// picture (inside the game's window and not over one of Dalamud's windows). The gestures it makes are added to `into`.</summary>
    public void Step(double t, bool down, Vector2 px, Vector2 screen, bool onPicture, List<Gesture> into)
    {
        var uv = screen.X > 0f && screen.Y > 0f ? new Vector2(px.X / screen.X, px.Y / screen.Y) : new Vector2(-1f, -1f);
        if (down && !wasDown)
        {
            if (!onPicture) clickWas = false;   // a press on a window isn't ours (nor half of a double click)
            else
            {
                // a double click's second press is a press of its own too: the override hands the shot back on it, and drops the rest
                // of it, when there is something to hand back; when there isn't (the first click did nothing), it's an ordinary press
                var dbl = clickWas && t - clickT <= DoubleSeconds && Vector2.Distance(px, clickPx) <= DoublePixels;
                Down = true; Holding = false; pressT = t; pressPx = px; clickWas = false; pressDouble = dbl;
                into.Add(new Gesture(dbl ? Kind.Double : Kind.Press, t, px, uv, ++Press));
            }
        }
        else if (down && Down && !Holding && (t - pressT > ClickSeconds || Vector2.Distance(px, pressPx) >= ClickPixels))
        {
            Holding = true;
            into.Add(new Gesture(Kind.Hold, t, px, uv, Press));
        }
        else if (!down && wasDown && Down)
        {
            var click = !Holding && t - pressT <= ClickSeconds && Vector2.Distance(px, pressPx) < ClickPixels;
            var at = click ? pressPx : px;
            into.Add(new Gesture(click ? Kind.Click : Kind.Release, t, at,
                screen.X > 0f && screen.Y > 0f ? new Vector2(at.X / screen.X, at.Y / screen.Y) : uv, Press));
            clickWas = click && !pressDouble; clickT = pressT; clickPx = pressPx;   // (a third click starts afresh)
        }
        if (!down) { Down = false; Holding = false; }
        wasDown = down;
    }

    /// <summary>Not taking picks now: nothing counts, and a press held now never will.</summary>
    public void Idle(bool down) { Down = false; Holding = false; clickWas = false; wasDown = down; }
}

internal enum PickKind : byte { None = 0, Face = 1, Hand = 2, Point = 3 }

/// <summary>(1.71 TL) What's under the pointer (PickFind), or the subject kept sharp.</summary>
internal struct PickTarget
{
    public PickKind Kind;
    public byte NoneWhy;     // Kind None: 1 no depth map from this camera, 2 nothing drawn there (the sky), 3 off the picture
    public byte Hand;        // Kind Hand: 0 left, 1 right
    public bool Edge;        // Kind Point: a neighbouring tile's surface, clearly nearer, taken at its tile's edge
    public int Char;         // its index in this frame's characters (-1 none)
    public int Id, Name;     // the character's object index + 1 (0 unknown) and its names index (-1 none)
    public Vector3 Root;     // ... where it stood (found again by name and place when Id is 0, as the director does)
    public Vector3 P;        // the world point: the nearer eye, the hand, the surface
    public float Z;          // its focus distance (m along the view, as the director's: the front of the eye for a face)
    public float Off;        // the point's own distance less Z (a face's eye front), kept for the moments it isn't seen
    public Vector2 Uv;       // on the screen (0-1 from the top left)
    public float Size;       // its zone's radius on the screen (a share of the frame's height), for the marker

    public static PickTarget Nothing(byte why) => new() { Kind = PickKind.None, NoneWhy = why, Char = -1, Name = -1 };
}

/// <summary>(1.71 TL) The game's own projection: a world point on the screen (0-1 from the top left); false when it can't be read.
/// Points behind the camera are left out by the callers (their distance along the view), not by this.</summary>
internal delegate bool PickProject(Vector3 world, out Vector2 uv);

/// <summary>(1.71 TL) The camera now: distances along its view (as the director's Focus), and the game's projection (which rolls).</summary>
internal readonly struct PickCam
{
    public readonly Vector3 Pos, Fwd;
    public readonly float TanH, Aspect;     // tan(half the vertical field of view); width / height
    public readonly PickProject Project;

    public PickCam(Vector3 pos, Vector3 look, float fov, float aspect, PickProject project)
    {
        Pos = pos;
        var f = look - pos;
        Fwd = f.LengthSquared() > 1e-8f ? Vector3.Normalize(f) : Vector3.UnitZ;
        TanH = MathF.Tan(0.5f * Math.Clamp(fov, 0.01f, 3f));
        Aspect = aspect > 0.3f && aspect < 5f ? aspect : 16f / 9f;
        Project = project;
    }

    /// <summary>A point's distance along the view (m).</summary>
    public float Z(Vector3 p) => Vector3.Dot(p - Pos, Fwd);
    /// <summary>A size (m) at distance z as a share of the frame's height.</summary>
    public float Frac(float size, float z) => size / (2f * MathF.Max(z, 0.01f) * TanH);
    /// <summary>The distance between two screen points (0-1) in frame heights.</summary>
    public float Apart(Vector2 a, Vector2 b) { var dx = (a.X - b.X) * Aspect; var dy = a.Y - b.Y; return MathF.Sqrt(dx * dx + dy * dy); }
}

/// <summary>(1.71 TL) What's under the pointer: a face, a hand, the nearest surface in the depth map's tile, or nothing.</summary>
internal static class PickFind
{
    public const float FaceSize = 0.22f;      // a face's height (m), as the director's face size
    public const float FaceReach = 0.5f;      // the pointer within half of it of the eyes, the head bone or the line between them
    public const float HandReach = 0.12f;     // ... within this of a hand (m at the hand)
    public const float EdgeBand = 0.25f;      // the pointer within this share of its tile's side from the next tile: that one counts too
    public const float ClearlyNearer = 0.8f;  // ... and is taken when its nearest surface is under this x the tile's own
    public const float PointSize = 0.012f;    // a point's marker (a share of the frame's height)

    /// <summary>What's under the pointer (0-1 from the top left), in order: a face, a hand, the nearest surface in the depth map's
    /// tile. mapOk: the map is from (about) this camera (DepthMap.Matches); closeUps: the director's close-up rule (the eye's front).</summary>
    public static PickTarget Pick(in PickCam cam, Vector2 uv, ReadOnlySpan<FocusChar> chars, DepthMap? map, bool mapOk, bool closeUps)
    {
        if (!(uv.X >= 0f && uv.X <= 1f && uv.Y >= 0f && uv.Y <= 1f)) return PickTarget.Nothing(3);
        var useMap = mapOk && map != null && map.W > 0 && map.H > 0 && map.Min.Length == map.W * map.H && map.Max.Length == map.Min.Length;
        var tile = useMap ? TileAt(map!, uv) : -1;
        var best = PickTarget.Nothing(0);
        var bestScore = float.MaxValue;
        // 1. a face: the nearest to the pointer for its size (as the director, faces from 10 cm with close-ups, else 20 cm)
        var minZ = closeUps ? FocusDirector.NearestFace : 0.2f;
        for (var k = 0; k < chars.Length; k++)
        {
            ref readonly var c = ref chars[k];
            if (c.Source == 0) continue;
            var eye = NearerEye(c, cam.Pos);
            var z = cam.Z(eye);
            if (z < minZ) continue;
            var mid = 0.5f * (c.EyeL + c.EyeR);
            if (!(cam.Z(mid) > 0.05f) || !cam.Project(mid, out var um)) continue;
            var uh = um;
            if (cam.Z(c.Head) > 0.05f && cam.Project(c.Head, out var hu)) uh = hu;
            var reach = FaceReach * cam.Frac(FaceSize, z);
            var d = ToSegment(cam, uv, um, uh);
            if (!(d <= reach)) continue;
            if (tile >= 0 && Covered(map!, tile, eye)) continue;
            var score = d / reach;
            if (score >= bestScore) continue;
            bestScore = score;
            best = new PickTarget { Kind = PickKind.Face, Char = k, Id = c.Id, Name = c.Name, Root = c.Root, P = eye, Size = reach };
            best.Z = FaceFocus(c, eye, z, closeUps);
            best.Off = z - best.Z;
            best.Uv = cam.Project(eye, out var ue) ? ue : um;
        }
        if (best.Kind != PickKind.None) return best;
        // 2. a hand (what it holds)
        for (var k = 0; k < chars.Length; k++)
        {
            ref readonly var c = ref chars[k];
            if ((c.Flags & 2) == 0) continue;
            for (var h = 0; h < 2; h++)
            {
                var hp = h == 0 ? c.HandWL : c.HandWR;
                var z = cam.Z(hp);
                if (!(z > 0.05f) || !cam.Project(hp, out var uh)) continue;
                var reach = cam.Frac(HandReach, z);
                var d = cam.Apart(uv, uh);
                if (!(d <= reach)) continue;
                if (tile >= 0 && Covered(map!, tile, hp)) continue;
                var score = d / reach;
                if (score >= bestScore) continue;
                bestScore = score;
                best = new PickTarget { Kind = PickKind.Hand, Hand = (byte)h, Char = k, Id = c.Id, Name = c.Name, Root = c.Root, P = hp, Uv = uh, Size = reach };
                best.Z = HandFocus(hp, z, map, useMap);
                best.Off = z - best.Z;
            }
        }
        if (best.Kind != PickKind.None) return best;
        // 3. the nearest surface in the tile under the pointer (a clearly nearer neighbour's at its edge)
        if (!useMap) return PickTarget.Nothing(1);
        var m = map!;
        var w = m.W; var hh = m.H;
        var fx = uv.X * w; var fy = uv.Y * hh;
        var tx = Math.Clamp((int)fx, 0, w - 1); var ty = Math.Clamp((int)fy, 0, hh - 1);
        var own = m.Min[ty * w + tx];
        var pick = own > 0f ? ty * w + tx : -1;
        var pz = own > 0f ? own : float.MaxValue;
        var ex = fx - tx; var ey = fy - ty;
        var sx = ex < EdgeBand ? -1 : ex > 1f - EdgeBand ? 1 : 0;
        var sy = ey < EdgeBand ? -1 : ey > 1f - EdgeBand ? 1 : 0;
        var edge = false;
        for (var j = 0; j < 3; j++)
        {
            var dx = j == 1 ? 0 : sx; var dy = j == 0 ? 0 : sy;
            if (dx == 0 && dy == 0) continue;
            var nx = tx + dx; var ny = ty + dy;
            if (nx < 0 || ny < 0 || nx >= w || ny >= hh) continue;
            var n = m.Min[ny * w + nx];
            if (n > 0f && (own <= 0f || n < ClearlyNearer * own) && n < pz) { pick = ny * w + nx; pz = n; edge = true; }
        }
        if (pick < 0) return PickTarget.Nothing(2);
        // the point: on the pointer's ray at that depth, through the map's own camera (a neighbour's: its nearest point to the pointer)
        var qx = uv.X * 2f - 1f; var qy = 1f - uv.Y * 2f;
        if (edge)
        {
            int px = pick % w, py = pick / w;
            qx = Math.Clamp(qx, px * 2f / w - 1f, (px + 1) * 2f / w - 1f);
            qy = Math.Clamp(qy, 1f - (py + 1) * 2f / hh, 1f - py * 2f / hh);
        }
        var p = m.CamPos + pz * (m.Fwd + qx * m.TanX * m.Right + qy * m.TanY * m.Up);
        var zc = cam.Z(p);
        if (!(zc > 0.05f)) return PickTarget.Nothing(2);
        return new PickTarget
        {
            Kind = PickKind.Point, Edge = edge, Char = -1, Name = -1, P = p, Z = zc, Size = PointSize,
            Uv = cam.Project(p, out var up) ? up : uv,
        };
    }

    /// <summary>The tile under a screen point (0-1 from the top left; the map's rows go from the top).</summary>
    public static int TileAt(DepthMap map, Vector2 uv)
        => Math.Clamp((int)(uv.Y * map.H), 0, map.H - 1) * map.W + Math.Clamp((int)(uv.X * map.W), 0, map.W - 1);

    /// <summary>The tile's farthest surface is clearly in front of the point: something covers it there (the director's hidden faces).</summary>
    public static bool Covered(DepthMap map, int tile, Vector3 p)
    {
        var mz = Vector3.Dot(p - map.CamPos, map.Fwd);
        var far = map.Max[tile];
        return far > 0f && far < FocusDirector.HiddenBy * mz - 0.1f;
    }

    /// <summary>The nearer eye to the camera (as the director).</summary>
    public static Vector3 NearerEye(in FocusChar c, Vector3 cam)
        => Vector3.DistanceSquared(c.EyeL, cam) <= Vector3.DistanceSquared(c.EyeR, cam) ? c.EyeL : c.EyeR;

    /// <summary>A face's focus distance as the director's: with close-ups, the front of the nearer eye (0.5 cm x the eyes' spacing /
    /// 5.7 cm in front of the eye bone), else the eye.</summary>
    public static float FaceFocus(in FocusChar c, Vector3 eye, float z, bool closeUps)
    {
        if (!closeUps) return z;
        var s = 1f;
        if (c.Source == 1)
        {
            var spacing = Vector3.Distance(c.EyeL, c.EyeR);
            if (spacing > 0.02f && spacing < 0.15f) s = Math.Clamp(spacing / FocusDirector.EyeSpacing, 0.5f, 1.6f);
        }
        return MathF.Max(z - FocusDirector.EyeFront * s, 0.5f * FocusDirector.NearestFace);
    }

    /// <summary>A hand's focus distance as the director's "what a character holds": the nearest surface in its tile when that is just
    /// in front of it (within 15 %), else the hand.</summary>
    public static float HandFocus(Vector3 hand, float z, DepthMap? map, bool useMap)
    {
        if (useMap && map != null && map.Tile(hand, out var t, out var mz))
        {
            var near = map.Min[t];
            if (near > 0f && near <= mz && near >= 0.85f * mz) return z * near / mz;
        }
        return z;
    }

    // a screen point's distance from a segment (frame heights)
    private static float ToSegment(in PickCam cam, Vector2 p, Vector2 a, Vector2 b)
    {
        var s = new Vector2(cam.Aspect, 1f);
        var pp = p * s; var aa = a * s; var ab = b * s - aa;
        var l2 = ab.LengthSquared();
        var t = l2 > 1e-12f ? Math.Clamp(Vector2.Dot(pp - aa, ab) / l2, 0f, 1f) : 0f;
        return Vector2.Distance(pp, aa + t * ab);
    }
}
