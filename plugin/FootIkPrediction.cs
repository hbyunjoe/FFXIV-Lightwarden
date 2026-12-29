using System.Numerics;

namespace Lightwarden;

internal sealed unsafe partial class FootIk
{
    internal bool PredictionWorld;
    private struct Nearby(FootIk host) : IFootGround
    {
        public bool Read(Vector2 at, float near, out float y)
        {
            y = float.NaN;
            if (host.PredictionWorld && host.World is { Ready: true } world &&
                world.Ground(at.X, at.Y, near, out y, out var normal))
                return normal.Y >= .65f && float.IsFinite(y);
            return host.screenOn && host.cache.TryGround(at.X, at.Y, near, (int)host.frame, out y)
                && float.IsFinite(y);
        }
    }

    private void ReadLanding(ref LandingTrack track, Chara c)
    {
        if (!track.Pending) return;
        var q = track.Request;
        if (appliedFrame != frame - 1 || !walking || !c.Eligible || !c.HaveRays || drive.Airborne ||
            !inputs.Options.Probe || inputs.Restricted || (!PredictionWorld && !screenOn))
        {
            track.Answer(default);
            return;
        }
        var dest = q.Target;
        var v = dest - new Vector2(c.LastPos.X, c.LastPos.Z);
        var approx = c.Ground[0] + Math.Clamp(Vector2.Dot(c.Grad, v), -1.6f, 1.6f);
        if (!(v.LengthSquared() <= 16 && float.IsFinite(approx))) { track.Answer(default); return; }
        float collision = Ray(dest.X, approx, dest.Y);
        RaysLastFrame++;
        var reader = new Nearby(this);
        track.Answer(FootPlacement.Fit(ref reader, q, collision));
    }

    private void PredictFoot(int f, Vector3 ankle, Vector3 ball, Chara c, float leg, float dt,
        ref FootPlan.Foot foot)
    {
        ref var track = ref (f == 0 ? ref forecastL : ref forecastR);
        ref var offset = ref (f == 0 ? ref stepL : ref stepR);
        var opt = inputs.Options;
        if ((!opt.Probe && response.StepHeight == 0 && !track.Active && offset == default) ||
            drive.Airborne || motionFrame != frame || drive.Settling || appliedFrame != frame - 1 ||
            inputs.Restricted || response.Gain < .001f || drive.Push.Time > 0 || drive.Pivot.Time > 0 || motion.Stop.Phase > 0)
        {
            offset = track.Release(dt);
            return;
        }
        offset = track.Update(dt, drive.Speed, drive.TravelDirection, new(c.LastPos.X,c.LastPos.Z),
            new(ankle.X, ankle.Z), new(ball.X - ankle.X,ball.Z - ankle.Z), leg, c.Ground[0],
            walking ? opt.Prediction : 0, response.StepHeight, ref foot, walking ? opt.Adaptive : 0);
    }
}
