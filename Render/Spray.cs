using System.Numerics;
using SurfGame.Sim;
namespace SurfGame.Render;

/// <summary>Visual-only particles and board wake. Uses its own random source and never touches the simulation.</summary>
sealed class Spray
{
    struct Dot { public Vector3 P, V; public float Life, Max, Size, Grow, Alpha, Drag; }
    readonly Dot[] dots = new Dot[5000]; int count; readonly Random rnd = new(1);
    readonly float[] buf = new float[5000 * 8];
    readonly List<(Vector3 P, Vector3 S, float Born, float Str)> trail = new();
    readonly float[] wake = new float[400 * 6 * 6];
    float lipDebt, railDebt, trailNext; Phase last;
    float R(float a, float b) => a + (b - a) * (float)rnd.NextDouble();

    void Add(Vector3 p, Vector3 v, float life, float size, float grow, float alpha, float drag)
    { if (count < dots.Length) dots[count++] = new() { P = p, V = v, Life = life, Max = life, Size = size, Grow = grow, Alpha = alpha, Drag = drag }; }

    public void Clear() { count = 0; trail.Clear(); trailNext = -999; }

    public void Update(in Frame f, Surfer s, float dt, Opening? scene = null)
    {
        if (dt <= 0) return; dt = MathF.Min(dt, .05f);
        for (int i = 0; i < count; i++)
        {
            ref var d = ref dots[i]; d.Life -= dt;
            if (d.Life <= 0) { dots[i--] = dots[--count]; continue; }
            d.V.Y -= 9.8f * dt * (d.Drag > 1.5f ? .25f : 1); d.V += (new Vector3(0, 0, -3.5f) - d.V) * MathF.Min(1, d.Drag * dt); d.P += d.V * dt; d.Size += d.Grow * dt;
        }
        // Lip: mist feathering off the crest, and the explosion where it lands.
        lipDebt += dt * 420;
        for (; lipDebt > 1; lipDebt--)
        {
            float k = R(0, 1);
            if (k < .42f) { float rel = R(-6, 9), a = R(.4f, 1); Add(new(f.Curl + rel, Wave.H(rel, 0) + .05f, R(-.3f, .5f)), new(R(-1, 2), R(.8f, 2.8f) * a, R(-3, 0)), R(.5f, 1.3f), R(.04f, .13f), .35f, .30f, 1.6f); }
            else if (k < .86f) { float rel = R(-9, .5f), z = R(3.2f, 6.5f); Add(new(f.Curl + rel, Wave.H(rel, z) + .2f, z), new(R(-1, 3), R(1.5f, 5.5f), R(-1, 3.5f)), R(.5f, 1.2f), R(.05f, .20f), .55f, .34f, 1.7f); }
            else { float rel = R(-10, 0), z = R(1, 7); Add(new(f.Curl + rel, Wave.H(rel, z) + .3f, z), new(R(0, 4), R(3, 7), R(-1, 4)), R(.6f, 1.2f), R(.010f, .026f), 0, .85f, .3f); }
        }
        // Rail spray thrown to the outside of the turn.
        if (f.Phase == Phase.Riding)
        {
            float turn = MathF.Abs(f.Lean), power = turn * turn * f.Speed / 10;
            railDebt += dt * (60 + 2300 * power);
            for (; railDebt > 1; railDebt--)
            {
                float outw = -MathF.Sign(f.Lean); var p = f.Pos + s.Fwd * R(-.85f, -.1f) + s.Side * outw * R(0, .2f) + Vector3.UnitY * .05f;
                var v = s.Fwd * f.Speed * R(.15f, .5f) + s.Side * outw * R(1, 5.5f) * (.25f + power) + s.Up * R(.6f, 4.2f) * (.3f + power);
                if (rnd.Next(3) == 0) Add(p, v, R(.25f, .6f), R(.03f, .08f), .42f, .10f, 1.4f); else Add(p, v, R(.35f, .85f), R(.005f, .017f), 0, .8f, .3f);
            }
        }
        // Paddling: a little splash wherever a hand is at the surface.
        if (scene is { Paddling: > 0 })
            for (int i = 0; i < 2; i++)
            {
                var hand = s.Hand(i); float deep = Wave.H(hand.X - f.Curl, hand.Z) - hand.Y; if (deep < -.02f || deep > .28f) continue;
                for (int n = 0; n < 2; n++) if (R(0, 1) < dt * 55) Add(hand + new Vector3(R(-.06f, .06f), deep + .02f, R(-.06f, .06f)), new Vector3(R(-.5f, .5f), R(.5f, 1.7f), R(-.5f, .5f) - Wave.Flow * .6f) - s.Fwd * .5f, R(.25f, .5f), R(.005f, .013f), 0, .8f, .3f);
            }
        if (f.Phase != last && (f.Phase == Phase.Wipeout || (last == Phase.Air && f.Phase == Phase.Riding)))
            for (int i = 0; i < (f.Phase == Phase.Wipeout ? 420 : 150); i++)
                Add(f.Pos + new Vector3(R(-.6f, .6f), .1f, R(-.4f, .4f)), new(R(-3, 7), R(1, 6.5f), R(-3, 4)), R(.4f, 1.1f), i % 4 == 0 ? R(.05f, .12f) : R(.006f, .02f), i % 4 == 0 ? .55f : 0, i % 4 == 0 ? .16f : .8f, i % 4 == 0 ? 1.5f : .3f);
        last = f.Phase;
        // Wake samples drift with the water, so the trail climbs the face as the wave passes under it.
        if (trail.Count > 0 && f.Time < trail[^1].Born) { trail.Clear(); trailNext = 0; }
        if (f.Time >= trailNext && (f.Phase is Phase.Riding or Phase.Air || scene is { Screen: Scenes.Paddle }))
        { trail.Add((f.Pos - s.Fwd * .6f, s.Side, f.Time, f.Phase == Phase.Air ? 0 : f.Phase == Phase.Ready ? .22f + .4f * scene!.Standing : .62f + .5f * MathF.Abs(f.Lean))); trailNext = f.Time + .033f; }
        while (trail.Count > 0 && f.Time - trail[0].Born > 4.5f) trail.RemoveAt(0);
    }

    public void Upload(Mesh m, Vector3 cam, float curl)
    {
        Array.Sort(dots, 0, count, Comparer<Dot>.Create((a, b) => Vector3.DistanceSquared(b.P, cam).CompareTo(Vector3.DistanceSquared(a.P, cam))));
        int k = 0;
        for (int i = 0; i < count; i++)
        {
            ref var d = ref dots[i]; float t = d.Life / d.Max, a = d.Alpha * MathF.Min(1, t * 2) * MathF.Min(1, (1 - t) * 10);
            a *= Math.Clamp((d.P.Y - Wave.H(d.P.X - curl, d.P.Z)) / (d.Size * 1.3f + .01f), 0, 1); // fade out at the waterline
            buf[k++] = d.P.X; buf[k++] = d.P.Y; buf[k++] = d.P.Z; buf[k++] = d.Size; buf[k++] = d.V.X; buf[k++] = d.V.Y; buf[k++] = d.V.Z; buf[k++] = a;
        }
        m.Upload(buf, k);
    }

    public void UploadWake(Mesh m, in Frame f, bool shaped)
    {
        Func<float, float, float> height = shaped ? WaveShape.Surface : Wave.H;
        int k = 0; Vector3 pl = default, pr = default; float pa = 0, ps = 0; const int cols = 1;
        for (int i = 0; i < trail.Count; i++)
        {
            var t = trail[i]; float age = f.Time - t.Born, half = .16f + .42f * MathF.Sqrt(age) * cols; var side = Vector3.Normalize(new Vector3(t.S.X, 0, t.S.Z) + new Vector3(1e-4f, 0, 0));
            var c = t.P - Vector3.UnitZ * Wave.Flow * age; Vector3 l = c - side * half, r = c + side * half;
            float lift = .05f; l.Y = height(l.X - f.Curl, l.Z) + lift; r.Y = height(r.X - f.Curl, r.Z) + lift;
            if (i > 0 && k + 36 <= wake.Length)
            {
                void V(Vector3 p, float e, float a, float st) { wake[k++] = p.X; wake[k++] = p.Y; wake[k++] = p.Z; wake[k++] = e; wake[k++] = a; wake[k++] = st; }
                V(pl, -1, pa, ps); V(pr, 1, pa, ps); V(l, -1, age, t.Str); V(l, -1, age, t.Str); V(pr, 1, pa, ps); V(r, 1, age, t.Str);
            }
            pl = l; pr = r; pa = age; ps = t.Str;
        }
        m.Upload(wake, k);
    }
}
