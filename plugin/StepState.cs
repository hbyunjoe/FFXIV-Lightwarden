namespace Lightwarden;

internal sealed class StepState
{
    public const float MinStep = 0.1f, MaxSideways = 4f, StairsWindow = 0.35f, FeedTau = 0.3f;
    public const float Sig = 3e-4f;

    public uint EntityId;
    public ushort Index;
    public float LastY, LastX, LastZ;
    public float FrameY;
    public float StepSum;
    public float Vy;
    public float X, V;
    public float Feed;
    public float FeedNow;
    public float Base;
    public float Written;
    public bool Have;
    public long StepFrame = -100;
    public float StepSize;
    public double StepTime = -100;
    public bool StepCounted;
    public double Interval = 1.0;
    public float Sink, SinkTo, SinkIn;
    public float IkDrop;
    public float GameMoved;
    public long GameMovedFrame = -100;

    public StepState(float x, float y, float z, float baseY)
    {
        LastX = x; LastY = y; LastZ = z; FrameY = y; Base = baseY; Written = baseY;
    }

    public enum Change { None, Moved, Candidate, Jump, Continuous }

    /// <summary>The least height change taken for a step.</summary>
    public static float MinStepAt(float frameDt) => MathF.Max(MinStep, 6.5f * frameDt);

    /// <summary>What the move to (x, y, z) since last seen looks like.</summary>
    public Change Look(float x, float y, float z, float frameDt, float maxStep, long frame, out float dy)
    {
        dy = y - LastY;
        if (dy == 0f && x == LastX && z == LastZ) return Change.None;
        var side = MathF.Sqrt((x - LastX) * (x - LastX) + (z - LastZ) * (z - LastZ));
        var ady = MathF.Abs(dy);
        if (ady > maxStep || side > MaxSideways) return Change.Jump;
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
        if (clock - StepTime <= StairsWindow && (dy > 0f) == (StepSize > 0f))
        {
            FeedNow += dy + (StepCounted ? 0f : StepSize);
            StepCounted = true;
            Interval = Math.Max(clock - StepTime, 1e-3);
        }
        else StepCounted = false;
        StepFrame = frame; StepSize = dy; StepTime = clock;
    }

    /// <summary>Once a frame (y: the real height now).</summary>
    public bool Advance(float y, double clock, long frame, float dt, float omega, float maxStep)
    {
        var letGo = false;
        if (float.IsFinite(y))
        {
            var raw = (y - FrameY - StepSum) / dt;
            if (!float.IsFinite(raw)) raw = 0f;
            if (StepFrame == frame - 2 && MathF.Abs(raw) > 1.5f && (raw > 0f) == (StepSize > 0f) && X != 0f) { Drop(); letGo = true; }
            Vy += (Math.Clamp(raw, -60f, 60f) - Vy) * (1f - MathF.Exp(-dt / 0.1f));
            FrameY = y;
        }
        StepSum = 0f;
        var feedTau = FeedNow == 0f && clock - StepTime > 1.5 * Interval ? 0.08f : FeedTau;
        Feed += (FeedNow / dt - Feed) * (1f - MathF.Exp(-dt / feedTau));
        FeedNow = 0f;
        if (MathF.Abs(Feed) < 1e-3f && clock - StepTime > 1.0) Feed = 0f;
        if (X != 0f || V != 0f)
        {
            var rest = 2f * Feed / omega;
            var yy = X - rest;
            var c = V + omega * yy;
            var e = MathF.Exp(-omega * dt);
            X = (yy + c * dt) * e + rest;
            V = (V - omega * c * dt) * e;
            if (StepSize > 0f && X > 0.02f) { X = 0.02f; V = MathF.Min(V, 0f); }
            else if (StepSize < 0f && X < -0.02f) { X = -0.02f; V = MathF.Max(V, 0f); }
            if (MathF.Abs(X) < 0.002f && MathF.Abs(V) < 0.02f && MathF.Abs(Feed) < 0.05f) { X = 0f; V = 0f; }
            if (!float.IsFinite(X) || !float.IsFinite(V)) { X = 0f; V = 0f; }
            X = Math.Clamp(X, -maxStep, maxStep);
        }
        return letGo;
    }

    /// <summary>The game's own offset (cur: DrawOffset.Y now).</summary>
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

    /// <summary>The height's change dy is one the game cancelled itself in its own offset (within the last two frames, the other way, to 2 cm).</summary>
    public bool GameCancels(float dy, long frame)
    {
        if (frame - GameMovedFrame > 2 || MathF.Abs(GameMoved) < MinStep || MathF.Abs(GameMoved + dy) > 0.02f) return false;
        GameMoved = 0f;
        StepSum += dy;
        return true;
    }

    /// <summary>What DrawOffset.Y should be now, or null to leave it alone.</summary>
    public float? ToWrite()
    {
        var t = X + IkDrop + Sink;
        if (t == 0f && !Have) return null;
        var w = t == 0f ? Base : Base + t + Sig;
        Written = w;
        Have = t != 0f;
        SinkIn = Have ? Sink : 0f;
        return w;
    }

    /// <summary>What of ours is in DrawOffset.Y now (the smoothing's offset and the foot IK's drop, as last written).</summary>
    public float Applied => Have ? Written - Base - Sig - SinkIn : 0f;

    /// <summary>(package 347) Once a frame.</summary>
    public void EaseSink(float dt)
    {
        if (Sink == SinkTo) return;
        Sink += (SinkTo - Sink) * (1f - MathF.Exp(-dt / 0.07f));
        if (!float.IsFinite(Sink) || MathF.Abs(Sink - SinkTo) < 2e-4f) Sink = SinkTo;
    }
}
