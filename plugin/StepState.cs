namespace Lightwarden;

// (plugin 0.99.2) One character's step smoothing (StepSmoother, Steps.cs): the arithmetic alone, with no game memory, so it can be
// tested on its own (steps-test.cs). Heights in metres, times in seconds.
//
// X is the offset taken out of the model's height (the drawn height = the real height + X): a step of the real height (dy within
// one update) is taken out at once (X -= dy: the drawn height doesn't move), then X eases back to 0 on a critically damped spring
// (no overshoot), around the drift that the pace of steps one after another calls for (Feed: so the body rises with stairs
// instead of lagging behind them).
//
// (1.207.2) A seat's raise (a sauna bench or a chair with /sit, Empyreum, a community report with frame logs): the game moves the
// character 0.5 m up in one frame and cancels it in its own DrawOffset.Y (-0.5 m), so the model doesn't move; on standing, the
// other way. Taken out as a step too, it was cancelled twice, and the game's write equalled ours to the bit, so it was taken for
// ours: on standing the stale base (-0.5) was written back once the spring settled and the body stayed half a metre in the floor
// until the next seat. Now our writes carry Sig (0.3 mm, unseen), so the game writing the very value ours would have is still
// seen as the game's (TakeBase: its base, ours dropped); and a move the game has just cancelled in its own offset is not a step.
internal sealed class StepState
{
    public const float MinStep = 0.1f, MaxSideways = 4f, StairsWindow = 0.35f, FeedTau = 0.3f;
    public const float Sig = 3e-4f;     // (1.207.2) added to what we write, so a write of the game's own is told from ours

    public uint EntityId;
    public ushort Index;
    public float LastY, LastX, LastZ;   // the game object's position when last seen
    public float FrameY;                // ... at the last frame
    public float StepSum;               // steps taken out since the last frame
    public float Vy;                    // the height's own speed (m/s), steps left out, smoothed
    public float X, V;                  // the offset taken out, and its speed
    public float Feed;                  // the pace of steps one after another the same way (m/s, eased)
    public float FeedNow;               // ... this frame's steps counted toward it
    public float Base;                  // the game's own DrawOffset.Y
    public float Written;               // what was last written there
    public bool Have;                   // an offset of ours is in (Written = Base + X)
    public long StepFrame = -100;       // the frame of the last step taken out, its size, its time
    public float StepSize;
    public double StepTime = -100;
    public bool StepCounted;
    public double Interval = 1.0;       // between the last two steps one after another
    public float IkDrop;                // (0.99.3) the foot IK's lowering of the body (m, <= 0: FootIk.cs), written with X
    public float GameMoved;             // (1.207.2) the game's own DrawOffset.Y changes not yet matched to a move (TakeBase)
    public long GameMovedFrame = -100;  // ... the frame of the last of them

    public StepState(float x, float y, float z, float baseY)
    {
        LastX = x; LastY = y; LastZ = z; FrameY = y; Base = baseY; Written = baseY;
    }

    public enum Change { None, Moved, Candidate, Jump, Continuous }

    /// <summary>The least height change taken for a step: 0.1 m, or what 6.5 m/s moves in a frame (at a run up a steep slope, or a
    /// jump's first frame, a low frame rate moves the height more than 0.1 m a frame without any step).</summary>
    public static float MinStepAt(float frameDt) => MathF.Max(MinStep, 6.5f * frameDt);

    /// <summary>What the move to (x, y, z) since last seen looks like: a candidate step (the caller checks the character is on the
    /// ground, then calls Step), a jump in position (a teleport or a drop: our offset goes), a second big change the same way in
    /// the very next frame (a jump, a fall or a slope going on, not a step: the step before is let go too), or an ordinary move.</summary>
    public Change Look(float x, float y, float z, float frameDt, float maxStep, long frame, out float dy)
    {
        dy = y - LastY;
        if (dy == 0f && x == LastX && z == LastZ) return Change.None;
        var side = MathF.Sqrt((x - LastX) * (x - LastX) + (z - LastZ) * (z - LastZ));
        var ady = MathF.Abs(dy);
        if (ady > maxStep || side > MaxSideways) return Change.Jump;
        // a step: at least MinStepAt at once, and more than three frames of the height's own speed (jumps, falls and slopes move a
        // little every frame)
        if (ady >= MinStepAt(frameDt) && ady > 3f * MathF.Abs(Vy) * frameDt + 0.05f)
        {
            if (StepFrame == frame - 1 && (dy > 0f) == (StepSize > 0f)) { StepFrame = frame; StepSize = dy; return Change.Continuous; }
            return Change.Candidate;
        }
        return Change.Moved;
    }

    public void Remember(float x, float y, float z) { LastX = x; LastY = y; LastZ = z; }

    public void Drop() { X = 0f; V = 0f; Feed = 0f; }

    /// <summary>A step of dy taken out (the drawn height stays where it was).</summary>
    public void Step(float dy, double clock, long frame, float maxStep)
    {
        X = Math.Clamp(X - dy, -maxStep, maxStep);
        StepSum += dy;
        // stairs: a step the same way within StairsWindow of the last one counts toward the pace (the first of them too)
        if (clock - StepTime <= StairsWindow && (dy > 0f) == (StepSize > 0f))
        {
            FeedNow += dy + (StepCounted ? 0f : StepSize);
            StepCounted = true;
            Interval = Math.Max(clock - StepTime, 1e-3);
        }
        else StepCounted = false;
        StepFrame = frame; StepSize = dy; StepTime = clock;
    }

    /// <summary>Once a frame (y: the real height now): the height's speed, a step that was the start of a jump or a fall let go,
    /// the stairs' pace, and the spring. True when a jump start was let go.</summary>
    public bool Advance(float y, double clock, long frame, float dt, float omega, float maxStep)
    {
        var letGo = false;
        if (float.IsFinite(y))
        {
            var raw = (y - FrameY - StepSum) / dt;
            if (!float.IsFinite(raw)) raw = 0f;
            // the update after a step went on the same way, fast: it was a jump or a fall starting, not a step. (raw is the last
            // update's: a step taken in frame f's update shows here at f + 2)
            if (StepFrame == frame - 2 && MathF.Abs(raw) > 1.5f && (raw > 0f) == (StepSize > 0f) && X != 0f) { Drop(); letGo = true; }
            Vy += (Math.Clamp(raw, -60f, 60f) - Vy) * (1f - MathF.Exp(-dt / 0.1f));
            FrameY = y;
        }
        StepSum = 0f;
        // the stairs' pace, eased; once the steps stop (none for 1.5 x their interval) it fades quickly
        var feedTau = FeedNow == 0f && clock - StepTime > 1.5 * Interval ? 0.08f : FeedTau;
        Feed += (FeedNow / dt - Feed) * (1f - MathF.Exp(-dt / feedTau));
        FeedNow = 0f;
        if (MathF.Abs(Feed) < 1e-3f && clock - StepTime > 1.0) Feed = 0f;
        if (X != 0f || V != 0f)
        {
            // exact step of the critically damped spring around its resting point under the pace's drift
            var rest = 2f * Feed / omega;
            var yy = X - rest;
            var c = V + omega * yy;
            var e = MathF.Exp(-omega * dt);
            X = (yy + c * dt) * e + rest;
            V = (V - omega * c * dt) * e;
            // never more than 2 cm above the real height after steps up (nor below it after steps down): the pace carried on at the
            // top of a flight of stairs would float the body over it
            if (StepSize > 0f && X > 0.02f) { X = 0.02f; V = MathF.Min(V, 0f); }
            else if (StepSize < 0f && X < -0.02f) { X = -0.02f; V = MathF.Max(V, 0f); }
            if (MathF.Abs(X) < 0.002f && MathF.Abs(V) < 0.02f && MathF.Abs(Feed) < 0.05f) { X = 0f; V = 0f; }
            if (!float.IsFinite(X) || !float.IsFinite(V)) { X = 0f; V = 0f; }
            X = Math.Clamp(X, -maxStep, maxStep);
        }
        return letGo;
    }

    /// <summary>The game's own offset (cur: DrawOffset.Y now): while ours isn't in, whatever is there; while it is, a change since
    /// our write is someone else's (the game's own use, another plugin): theirs becomes the base and ours is dropped.</summary>
    public void TakeBase(float cur, long frame)
    {
        if (!Have) { GameMove(cur - Base, frame); Base = cur; }
        else if (MathF.Abs(cur - Written) > 1e-4f) { GameMove(cur - Base, frame); Base = cur; Drop(); Have = false; }
    }

    private void GameMove(float d, long frame)
    {
        if (d == 0f || !float.IsFinite(d)) return;
        if (frame - GameMovedFrame > 2) GameMoved = 0f;
        GameMoved += d;
        GameMovedFrame = frame;
    }

    /// <summary>(1.207.2) The height's change dy is one the game cancelled itself in its own offset (within the last two frames,
    /// the other way, to 2 cm): a seat's raise, the model not moving. Not a step; counted as one for the height's speed.</summary>
    public bool GameCancels(float dy, long frame)
    {
        if (frame - GameMovedFrame > 2 || MathF.Abs(GameMoved) < MinStep || MathF.Abs(GameMoved + dy) > 0.02f) return false;
        GameMoved = 0f;
        StepSum += dy;
        return true;
    }

    /// <summary>What DrawOffset.Y should be now, or null to leave it alone. (0.99.3) The foot IK's drop goes in with X.</summary>
    public float? ToWrite()
    {
        var t = X + IkDrop;
        if (t == 0f && !Have) return null;
        var w = t == 0f ? Base : Base + t + Sig;
        Written = w;
        Have = t != 0f;
        return w;
    }

    /// <summary>(0.99.3) What of ours is in DrawOffset.Y now (the smoothing's offset and the foot IK's drop, as last written).</summary>
    public float Applied => Have ? Written - Base - Sig : 0f;
}
