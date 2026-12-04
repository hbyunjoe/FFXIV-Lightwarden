using System.Numerics;

namespace Lightwarden;

// (plugin 1.160) "Focus in GPose": face / eye autofocus, as a modern camera's. No game types here.
// Auto: every character with eyes in frame scores by face size, facing the camera and nearness to the centre; the best one wins
// (the one held now counts 1.35x, and a challenger must keep winning for 0.4 s), and the focus goes on its nearer eye's front.
// The middle mouse (PickInput's gestures, read in the plugin's draw): a click picks what's under it with PickFind
// (a face, a hand, else the nearest surface in the depth map's tile) and locks it: a face or a hand is tracked, a surface stays at
// its place in the world, and the sky (or no depth map) becomes a point on the screen that the shader reads. A click is taken only
// once a double click can no longer follow it, so a double click (back to auto) never racks to the first click's subject.
// A press held and let go picks where it was let go. The published focus moves in 1/distance with the rack time.
internal sealed class GposeAf
{
    public const float Hold = 1.35f;           // the face held now counts this much more
    public const double SwitchSeconds = 0.4;   // a challenger must keep winning this long
    public const double LostSeconds = 0.5;     // auto: no face this long, the centre of the picture instead
    public const double MarkSeconds = 1.5;     // the mark on a new subject
    public const float CentreArea = 0.03f;     // the point read on the screen (a share of the height)

    public enum Lock : byte { Auto = 0, Face = 1, Hand = 2, Spot = 3, Screen = 4 }

    public Lock State { get; private set; }
    /// <summary>Published as a distance (m along the view)...</summary>
    public bool Valid { get; private set; }
    public float Focus { get; private set; }
    /// <summary>... or as a point on the screen (0-1), read by the shader.</summary>
    public bool UsePoint { get; private set; }
    public Vector2 PointUv { get; private set; }
    /// <summary>What it focuses on now, for the mark and the status (Kind None: nothing).</summary>
    public PickKind Kind { get; private set; }
    public int Name { get; private set; } = -1;
    public Vector2 MarkUv { get; private set; } = new(-1f, -1f);
    public float MarkSize { get; private set; }
    public double MarkUntil { get; private set; }
    public bool Lost { get; private set; }       // locked, and not seen now (the last focus is held)

    // auto's choice and its challenger
    private int autoId, autoName = -1, chalId, chalName = -1;
    private Vector3 autoRoot;
    private double chalSince, autoSeen = double.NegativeInfinity;
    // the lock
    private int lockId, lockName = -1;
    private Vector3 lockRoot, spot;
    private byte lockHand;
    private Vector2 screenUv;
    // a click waiting for the double click's time
    private bool pending;
    private Vector2 pendingUv;
    private double pendingT;
    private int dropPress = -1;     // a double click's own press: its let-go isn't a click
    // the published distance (1/m), moving toward the target
    private float inv;
    private bool haveInv;
    private double lastT = double.NaN;

    public void Reset()
    {
        State = Lock.Auto; Valid = false; UsePoint = false; Kind = PickKind.None; Name = -1; Lost = false;
        MarkUv = new Vector2(-1f, -1f); MarkUntil = 0;
        autoId = 0; autoName = -1; chalId = 0; chalName = -1; autoSeen = double.NegativeInfinity;
        lockId = 0; lockName = -1; pending = false; dropPress = -1; haveInv = false; lastT = double.NaN;
    }

    /// <summary>Once a frame in GPose. rackSeconds: how long a change of subject takes; closeUps: the eye's front, not its bone.</summary>
    public void Update(double t, in PickCam cam, ReadOnlySpan<FocusChar> chars, DepthMap? map, bool mapOk,
        ReadOnlySpan<PickInput.Gesture> gestures, float rackSeconds, bool closeUps)
    {
        var dt = double.IsNaN(lastT) ? 0.0 : Math.Clamp(t - lastT, 0.0, 0.25);
        lastT = t;
        foreach (var g in gestures)
        {
            if (g.Press == dropPress && g.Kind != PickInput.Kind.Double) continue;
            switch (g.Kind)
            {
                case PickInput.Kind.Click: pending = true; pendingUv = g.Uv; pendingT = g.T; break;
                case PickInput.Kind.Release: pending = false; Pick(t, cam, g.Uv, chars, map, mapOk, closeUps); break;
                case PickInput.Kind.Double:
                    pending = false; dropPress = g.Press;
                    if (State != Lock.Auto) { State = Lock.Auto; autoId = 0; autoName = -1; MarkUntil = t + MarkSeconds; }
                    break;
            }
        }
        if (pending && t - pendingT > PickInput.DoubleSeconds + 0.02)
        {
            pending = false;
            Pick(t, cam, pendingUv, chars, map, mapOk, closeUps);
        }

        float target = 0f;
        var point = false;
        Lost = false;
        switch (State)
        {
            case Lock.Face:
            case Lock.Hand:
            {
                var k = Find(chars, lockId, lockName, lockRoot);
                if (k >= 0)
                {
                    ref readonly var c = ref chars[k];
                    lockRoot = c.Root;
                    if (State == Lock.Face && c.Source != 0)
                    {
                        var eye = PickFind.NearerEye(c, cam.Pos);
                        var z = cam.Z(eye);
                        if (z > 0.05f)
                        {
                            target = PickFind.FaceFocus(c, eye, z, closeUps);
                            Mark(cam, eye, cam.Frac(PickFind.FaceSize, z) * PickFind.FaceReach, PickKind.Face, c.Name);
                        }
                    }
                    else if (State == Lock.Hand && (c.Flags & 2) != 0)
                    {
                        var hp = lockHand == 0 ? c.HandWL : c.HandWR;
                        var z = cam.Z(hp);
                        if (z > 0.05f)
                        {
                            target = PickFind.HandFocus(hp, z, map, mapOk && map != null);
                            Mark(cam, hp, cam.Frac(PickFind.HandReach, z), PickKind.Hand, c.Name);
                        }
                    }
                }
                if (target <= 0f) { Lost = true; target = haveInv ? 1f / inv : 0f; }
                break;
            }
            case Lock.Spot:
            {
                var z = cam.Z(spot);
                if (z > 0.05f) { target = z; Mark(cam, spot, PickFind.PointSize, PickKind.Point, -1); }
                else { Lost = true; target = haveInv ? 1f / inv : 0f; }
                break;
            }
            case Lock.Screen:
                point = true; PointUv = screenUv; MarkUv = screenUv; MarkSize = PickFind.PointSize; Kind = PickKind.Point; Name = -1;
                break;
            default:
            {
                var k = Best(t, cam, chars, map, mapOk);
                if (k >= 0)
                {
                    ref readonly var c = ref chars[k];
                    var eye = PickFind.NearerEye(c, cam.Pos);
                    var z = cam.Z(eye);
                    target = PickFind.FaceFocus(c, eye, z, closeUps);
                    Mark(cam, eye, cam.Frac(PickFind.FaceSize, z) * PickFind.FaceReach, PickKind.Face, c.Name);
                    autoSeen = t;
                }
                else if (t - autoSeen < LostSeconds && haveInv) target = 1f / inv;   // a moment without the face: held
                else
                {
                    point = true; PointUv = new Vector2(0.5f, 0.5f); Kind = PickKind.None; Name = -1; MarkUv = new Vector2(-1f, -1f);
                }
                break;
            }
        }

        UsePoint = point;
        if (point || !(target > 0f) || !float.IsFinite(target))
        {
            Valid = false; haveInv = false;   // the next distance starts where it is (the shader's point has no distance here)
            if (!point) { UsePoint = true; PointUv = new Vector2(0.5f, 0.5f); }
            return;
        }
        var want = 1f / target;
        if (!haveInv || dt <= 0.0) { inv = haveInv ? inv : want; haveInv = true; }
        else
        {
            var tau = Math.Max(rackSeconds, 0.02f) / 3f;   // most of the way (95 %) in the rack time
            inv += (want - inv) * (float)(1.0 - Math.Exp(-dt / tau));
        }
        Valid = true;
        Focus = Math.Clamp(1f / Math.Max(inv, 1e-4f), 0.05f, 10000f);
    }

    private void Pick(double t, in PickCam cam, Vector2 uv, ReadOnlySpan<FocusChar> chars, DepthMap? map, bool mapOk, bool closeUps)
    {
        var tg = PickFind.Pick(cam, uv, chars, map, mapOk, closeUps);
        switch (tg.Kind)
        {
            case PickKind.Face: State = Lock.Face; lockId = tg.Id; lockName = tg.Name; lockRoot = tg.Root; break;
            case PickKind.Hand: State = Lock.Hand; lockId = tg.Id; lockName = tg.Name; lockRoot = tg.Root; lockHand = tg.Hand; break;
            case PickKind.Point: State = Lock.Spot; spot = tg.P; break;
            default:
                if (tg.NoneWhy == 3) return;   // off the picture
                State = Lock.Screen; screenUv = uv; break;
        }
        MarkUntil = t + MarkSeconds;
    }

    // the character again: by its object index, else by name nearest where it stood (as the director finds it)
    private static int Find(ReadOnlySpan<FocusChar> chars, int id, int name, Vector3 root)
    {
        var best = -1; var bestD = 1.5f;
        for (var k = 0; k < chars.Length; k++)
        {
            if (id != 0 && chars[k].Id == id) return k;
            if (id != 0 || chars[k].Name != name) continue;
            var d = Vector3.Distance(chars[k].Root, root);
            if (d < bestD) { bestD = d; best = k; }
        }
        return best;
    }

    // auto: the best face in frame (or -1)
    private int Best(double t, in PickCam cam, ReadOnlySpan<FocusChar> chars, DepthMap? map, bool mapOk)
    {
        var useMap = mapOk && map != null && map.W > 0 && map.H > 0 && map.Max.Length == map.W * map.H;
        int best = -1, held = -1;
        float bestS = 0f, heldS = 0f;
        for (var k = 0; k < chars.Length; k++)
        {
            ref readonly var c = ref chars[k];
            if (c.Source == 0) continue;
            var eye = PickFind.NearerEye(c, cam.Pos);
            var z = cam.Z(eye);
            if (z < 0.1f || !cam.Project(0.5f * (c.EyeL + c.EyeR), out var u)) continue;
            if (u.X < 0.03f || u.X > 0.97f || u.Y < 0.03f || u.Y > 0.97f) continue;
            if (useMap && PickFind.Covered(map!, PickFind.TileAt(map!, u), eye)) continue;
            var size = cam.Frac(PickFind.FaceSize, z);
            var toCam = cam.Pos - c.Head;
            var facing = c.Fwd.LengthSquared() > 1e-6f && toCam.LengthSquared() > 1e-6f
                ? Vector3.Dot(Vector3.Normalize(c.Fwd), Vector3.Normalize(toCam)) : 0.5f;
            var fw = 0.3f + 0.7f * Math.Clamp((facing + 0.3f) / 1.3f, 0f, 1f);
            var dx = (u.X - 0.5f) * cam.Aspect; var dy = u.Y - 0.5f;
            var cw = 1f / (1f + 3f * (dx * dx + dy * dy));
            var s = MathF.Pow(size, 0.75f) * fw * cw;
            var isHeld = autoId != 0 ? c.Id == autoId : autoName >= 0 && c.Name == autoName && Vector3.Distance(c.Root, autoRoot) < 1.5f;
            if (isHeld) { held = k; heldS = s * Hold; }
            if (s > bestS) { bestS = s; best = k; }
        }
        if (best < 0) return -1;
        if (held < 0 || best == held) { Take(t, chars[best], held < 0); return best; }
        if (bestS <= heldS) { chalId = 0; chalName = -1; autoRoot = chars[held].Root; return held; }
        // a challenger: it must keep winning
        ref readonly var b = ref chars[best];
        if (b.Id != chalId || b.Name != chalName) { chalId = b.Id; chalName = b.Name; chalSince = t; }
        if (t - chalSince >= SwitchSeconds) { Take(t, b, true); return best; }
        autoRoot = chars[held].Root;
        return held;
    }

    private void Take(double t, in FocusChar c, bool isNew)
    {
        if (isNew) MarkUntil = t + MarkSeconds;
        autoId = c.Id; autoName = c.Name; autoRoot = c.Root; chalId = 0; chalName = -1;
    }

    private void Mark(in PickCam cam, Vector3 p, float size, PickKind kind, int name)
    {
        Kind = kind; Name = name; MarkSize = size;
        MarkUv = cam.Project(p, out var u) ? u : new Vector2(-1f, -1f);
    }
}
