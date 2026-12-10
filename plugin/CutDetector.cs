using System.Numerics;

namespace Lightwarden;

internal sealed class CutDetector
{
    public const float MoveDistance = 0.5f;
    public const float TurnDegrees = 12f;
    public const float FoVDegrees = 1.5f;
    public const float FineMoveDistance = 0.25f, FineTurnDegrees = 5f, FineFoVDegrees = 1.0f;

    public bool SwingsNotCuts = true;
    /// <summary>The finer floors (FineMoveDistance, ...), for cutscenes.</summary>
    public bool Fine;

    /// <summary>Cuts counted (the camera-cut counter the add-on and the effects see).</summary>
    public uint Count { get; private set; }
    /// <summary>Frames that jumped as much as a cut but carried on the camera's own motion (not counted).</summary>
    public uint Swings { get; private set; }
    /// <summary>This frame was one of those (the autofocus takes the face a swing lands on at once).</summary>
    public bool LastWasSwing { get; private set; }

    private bool have;
    private int steps;
    private Vector3 lastPos, lastDir;
    private float lastFov;
    private Vector3 move1, move2, axis1;
    private float turn1, turn2, zoom1, zoom2;

    /// <summary>No camera this frame (no snapshot or lens).</summary>
    public void Reset() { have = false; steps = 0; LastWasSwing = false; }

    /// <summary>One frame of the camera; true when it cut this frame.</summary>
    public bool Update(Vector3 origin, Vector3 lookAt, float fov)
    {
        if (!float.IsFinite(origin.X) || !float.IsFinite(origin.Y) || !float.IsFinite(origin.Z) || !float.IsFinite(lookAt.X)
            || !float.IsFinite(lookAt.Y) || !float.IsFinite(lookAt.Z) || !float.IsFinite(fov)) { Reset(); return false; }
        var toTarget = lookAt - origin;
        var direction = toTarget.LengthSquared() > 1e-8f ? Vector3.Normalize(toTarget) : lastDir;
        var cut = false;
        LastWasSwing = false;
        if (have)
        {
            var moveFloor = Fine ? FineMoveDistance : MoveDistance;
            var turnFloor = Fine ? FineTurnDegrees : TurnDegrees;
            var fovFloor = Fine ? FineFoVDegrees : FoVDegrees;
            var move = origin - lastPos;
            var moved = Vector3.Distance(origin, lastPos) > moveFloor;
            var turnCos = Math.Clamp(Vector3.Dot(direction, lastDir), -1f, 1f);
            var turn = MathF.Acos(turnCos);
            var turned = turn * 180f / MathF.PI > turnFloor;
            var zoom = fov - lastFov;
            var zoomed = MathF.Abs(fov - lastFov) * 180f / MathF.PI > fovFloor;
            var big = moved || turned || zoomed;
            if (big && SwingsNotCuts && steps > 0)
            {
                var offMove = Vector3.Distance(move, move1);
                var offTurn = Off(direction, turn1);
                var offZoom = MathF.Abs(zoom - zoom1);
                if (steps > 1)
                {
                    offMove = MathF.Min(offMove, Vector3.Distance(move, 2f * move1 - move2));
                    offTurn = MathF.Min(offTurn, Off(direction, MathF.Max(2f * turn1 - turn2, 0f)));
                    offZoom = MathF.Min(offZoom, MathF.Abs(zoom - (2f * zoom1 - zoom2)));
                }
                var jump = (offMove > moveFloor && offMove > 0.5f * move.Length())
                        || (offTurn * 180f / MathF.PI > turnFloor && offTurn > 0.5f * turn)
                        || (offZoom * 180f / MathF.PI > fovFloor && offZoom > 0.5f * MathF.Abs(zoom));
                if (!jump) { big = false; LastWasSwing = true; unchecked { Swings++; } }
            }
            if (big)
            {
                unchecked { Count++; }
                cut = true;
            }
            var axis = Vector3.Cross(lastDir, direction);
            var len = axis.Length();
            move2 = move1; turn2 = turn1; zoom2 = zoom1;
            move1 = move; zoom1 = zoom;
            if (len > 1e-7f && turn > 1e-6f) { axis1 = axis / len; turn1 = turn; }
            else turn1 = 0f;
            steps = Math.Min(steps + 1, 2);
        }
        lastPos = origin;
        lastDir = direction;
        lastFov = fov;
        have = true;
        return cut;
    }

    private float Off(Vector3 direction, float angle)
    {
        var pred = angle > 0f ? Vector3.Normalize(Vector3.Transform(lastDir, Quaternion.CreateFromAxisAngle(axis1, angle))) : lastDir;
        return MathF.Acos(Math.Clamp(Vector3.Dot(direction, pred), -1f, 1f));
    }
}
