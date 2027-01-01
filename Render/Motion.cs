using System.Numerics;
using SurfGame.Sim;
namespace SurfGame.Render;

/// <summary>
/// Keeps the standing surfer moving: balance, pumping, turning the shoulders into a carve, grabbing the rail in the air,
/// soaking up landings and claiming a finished ride. Feet stay on the board. Reads the frame, changes only the pose.
/// </summary>
sealed class Motion
{
    float air, claim, rest, pump, squash, squashV, twist, twistV, lastLean, lastHeading; Vector3 lag, lagV; Phase last;

    public void Reset() { air = claim = rest = pump = squash = squashV = twist = twistV = 0; lag = lagV = default; last = Phase.Ready; }

    static float Ease(float a, float b, float rate, float dt) => a + (b - a) * (1 - MathF.Exp(-rate * dt));
    static Vector3 N(Vector3 v) => Vector3.Normalize(v);

    public void Update(in Frame f, float dt)
    {
        bool flying = f.Phase == Phase.Air, done = f.Phase == Phase.Finished;
        if (last == Phase.Air && f.Phase == Phase.Riding) squashV -= 3.0f; if (last != Phase.Air && flying) squashV += 1.4f; last = f.Phase;
        air = Ease(air, flying ? 1 : 0, flying ? 7 : 11, dt); claim = Ease(claim, done && f.RideTime >= Simulation.RideLength ? 1 : 0, 4, dt); rest = Ease(rest, done ? 1 : 0, 3, dt);
        pump = Ease(pump, f.Phase == Phase.Riding ? Wave.Smooth(.52f, .72f, f.Crouch) * Wave.Smooth(.95f, .82f, f.Crouch) : 0, 6, dt);
        float turn = dt > 0 ? Math.Clamp(Simulation.Wrap(f.Heading - lastHeading) / dt, -6, 6) : 0, roll = dt > 0 ? Math.Clamp((f.Lean - lastLean) / dt, -8, 8) : 0; lastHeading = f.Heading; lastLean = f.Lean;
        for (float left = MathF.Min(dt, .1f); left > 1e-5f; left -= 1 / 120f)
        {
            float h = MathF.Min(left, 1 / 120f);
            squashV += (-130 * squash - 13 * squashV) * h; squash += squashV * h; twistV += (70 * (turn * .11f - twist) - 11 * twistV) * h; twist += twistV * h;
            lagV += (new Vector3(-MathF.Abs(turn) * .9f, -roll * 1.1f, -turn * 1.6f) * (flying ? .5f : 1) - lag * 90 - lagV * 11) * h; lag += lagV * h;
        }
    }

    public void Apply(Rig r, in Frame f, Vector3 root, Vector3 w, Vector3 u, Vector3 s)
    {
        float t = f.Time, lean = f.Lean, hard = MathF.Abs(lean), loose = 1 - .6f * air, beat = MathF.Sin(t * 7.2f);
        r.Hip += u * (Math.Clamp(squash, -.24f, .10f) + .014f * MathF.Sin(t * 2.7f) + pump * .075f * beat - air * .10f) + w * (.022f * MathF.Sin(t * 1.3f) + pump * .035f * MathF.Cos(t * 7.2f)) + s * (.018f * MathF.Sin(t * 1.9f + 1) - lean * .05f);
        r.Spine = N(r.Spine + s * (lean * .20f + .035f * MathF.Sin(t * 1.9f)) + w * (.05f * MathF.Sin(t * 1.1f) + squash * -.5f + pump * .08f * beat));
        float a = Math.Clamp(twist, -.7f, .7f) + .07f * MathF.Sin(t * 1.5f) + pump * .10f * beat;
        r.Axis = Vector3.Transform(r.Axis, Quaternion.CreateFromAxisAngle(r.Spine, -a)); r.Axis = N(r.Axis - r.Spine * Vector3.Dot(r.Axis, r.Spine));
        r.Neck = N(r.Neck + u * .15f - s * lean * .10f); r.Look = N(r.Look + s * (lean * .55f + .12f * MathF.Sin(t * .9f)) - u * (.06f + .14f * air));
        var drag = w * lag.X + u * lag.Y + s * lag.Z;
        r.Hand[0] += (w * (.05f * MathF.Sin(t * 2.3f)) + u * (.075f * MathF.Sin(t * 1.7f) - hard * .12f) + s * (lean * .22f + .06f * MathF.Sin(t * 2.0f + 2)) + drag) * loose + (w * .10f - u * .13f) * (pump * beat);
        r.Hand[1] += (w * (.06f * MathF.Sin(t * 2.1f + 1)) + u * (.085f * MathF.Sin(t * 1.9f + 2.5f) + hard * .10f) + s * (-lean * .18f + .06f * MathF.Sin(t * 1.6f)) + drag * 1.2f) * loose + (w * .15f + u * .12f) * (pump * -beat);
        // In the air the back hand takes the toe-side rail and the front arm lifts for balance.
        float grab = air * Wave.Smooth(.10f, .30f, f.Phase == Phase.Air ? f.PhaseTime : 1);
        if (grab > .01f) { r.Hip -= u * .10f * grab; r.Spine = N(r.Spine - s * .35f * grab); r.Axis = N(r.Axis - r.Spine * Vector3.Dot(r.Axis, r.Spine)); r.Reach(1, root + w * -.02f + u * .05f - s * .25f, grab); r.Hand[0] = Vector3.Lerp(r.Hand[0], w * .22f + u * .42f - s * .12f, grab); }
        float idle = rest * (1 - claim);
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? 1 : -1;
            r.Hand[i] = Vector3.Lerp(r.Hand[i], w * side * .15f - u * (.44f + .03f * MathF.Sin(t * 1.8f + i)) - s * .12f, idle * .75f);
            r.Hand[i] = Vector3.Lerp(r.Hand[i], w * side * (.20f + .04f * MathF.Sin(t * 5)) + u * (.42f + .08f * MathF.Sin(t * 6.5f + i * .6f)) - s * .05f, claim);
        }
        r.Hip += u * (.10f * idle + claim * (.09f + .03f * MathF.Sin(t * 6.5f))); r.Look = N(r.Look + u * claim * .35f);
    }
}
