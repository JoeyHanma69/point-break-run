using System.Numerics;
using SurfGame.Sim;
namespace SurfGame.Render;

/// <summary>
/// The falling body: fifteen joints joined by rods, thrown off the board, rolled by the breaking wave and floated back up.
/// Runs on its own small steps and only ever reads the game frame.
/// </summary>
sealed class Ragdoll
{
    const int Hip = 0, HipA = 1, Chest = 3, ShA = 4, Head = 6, KneeA = 7, AnkA = 9, ElbA = 11, HandA = 13, Count = 15; const float H = 1 / 120f;
    readonly Vector3[] p = new Vector3[Count], q = new Vector3[Count]; readonly List<(int A, int B, float Min, float Max)> rods = new();
    static readonly float[] Lift = [1.5f, .5f, .5f, 4.5f, 2.5f, 2.5f, 7f, -1.5f, -1.5f, -2.5f, -2.5f, 0, 0, 0, 0];
    float debt, churn; Vector3 front = Vector3.UnitX;
    public float Age; public Vector3 Centre => (p[Hip] + p[Chest]) * .5f;

    public void Start(Skeleton k, Vector3 velocity, Vector3 fwd, Vector3 side, string why)
    {
        p[Hip] = k.Hip; p[Chest] = k.Chest; p[Head] = k.Head;
        for (int i = 0; i < 2; i++) { p[HipA + i] = k.HipJ[i]; p[ShA + i] = k.Shoulder[i]; p[KneeA + i] = k.Knee[i]; p[AnkA + i] = k.Ankle[i]; p[ElbA + i] = k.Elbow[i]; p[HandA + i] = k.Hand[i]; }
        // Three ways to go: thrown forward by the lip, catapulted over the rail, or toppling slowly off the back.
        Vector3 top, feet;
        if (why.Contains("curl")) { top = new(2.2f, 1.6f, 5.4f); feet = new(-.6f, 3.6f, -1.4f); churn = 1; }
        else if (why.Contains("sideways")) { top = fwd * 2.2f + side * 2.6f + new Vector3(0, 2.2f, 1.2f); feet = -fwd * 1.4f - side * 1.2f + new Vector3(0, 3.8f, 0); churn = .85f; }
        else { top = -fwd * .9f + new Vector3(0, 1.2f, 2.4f); feet = fwd * .9f + new Vector3(0, 2.8f, -.5f); churn = .55f; }
        float low = MathF.Min(p[AnkA].Y, p[AnkA + 1].Y), tall = MathF.Max(.5f, p[Head].Y - low);
        for (int i = 0; i < Count; i++) q[i] = p[i] - (velocity + Vector3.Lerp(feet, top, Math.Clamp((p[i].Y - low) / tall, 0, 1)) + (i == HandA ? 1.3f : i == HandA + 1 ? -1.3f : 0) * fwd) * H;
        rods.Clear(); debt = Age = 0;
        void Rod(int a, int b, float lo = 1, float hi = 1) { float l = Vector3.Distance(p[a], p[b]); rods.Add((a, b, l * lo, l * hi)); }
        void Limb(int a, int b, float len) => rods.Add((a, b, len, len)); void Apart(int a, int b, float min) => rods.Add((a, b, min, 99));
        Rod(Hip, HipA); Rod(Hip, HipA + 1); Rod(HipA, HipA + 1); Limb(Hip, Chest, .42f); Rod(Chest, ShA); Rod(Chest, ShA + 1); Rod(ShA, ShA + 1); Rod(Chest, Head); Apart(Head, Hip, .60f);
        for (int i = 0; i < 2; i++)
        {
            rods.Add((HipA + i, Chest, .40f, .47f)); rods.Add((Hip, ShA + i, .46f, .53f)); rods.Add((HipA + i, ShA + i, .40f, .56f)); rods.Add((Head, ShA + i, .22f, .32f));
            Limb(HipA + i, KneeA + i, .425f); Limb(KneeA + i, AnkA + i, .425f); Limb(ShA + i, ElbA + i, .272f); Limb(ElbA + i, HandA + i, .272f);
            Apart(HipA + i, AnkA + i, .34f); Apart(ShA + i, HandA + i, .17f); Apart(KneeA + i, Chest, .27f); Apart(ElbA + i, Hip, .20f); Apart(HandA + i, Hip, .20f); Apart(HandA + i, Chest, .20f); Apart(HandA + i, Head, .18f); Apart(AnkA + i, Hip, .36f);
        }
        Apart(KneeA, KneeA + 1, .15f); Apart(AnkA, AnkA + 1, .14f);
    }

    /// <summary>Where the water carries the body: beside the board, or out in front of the white water when the lip has landed.</summary>
    public static Vector3 Flushed(in Frame f) { float broken = Wave.Smooth(1.5f, -2.5f, f.Pos.X - f.Curl); return new(f.Pos.X + .7f + 3.3f * broken, f.Pos.Y, MathF.Max(f.Pos.Z + 1.3f, 7.0f * broken)); }

    public void Step(float dt, in Frame f, Vector3 drift, Func<float, float, float> surface, Vector3 leash)
    {
        debt = MathF.Min(debt + dt, .1f);
        for (; debt >= H; debt -= H)
        {
            Age += H; var c = Centre; float roll = churn * Wave.Smooth(2.6f, .5f, Age), pull = Wave.Smooth(.3f, 1.2f, Age); var home = Flushed(f) - c; home.Y = 0; float high = surface(c.X - f.Curl, c.Z) + .16f - c.Y, hold = Wave.Smooth(4.2f, 2.8f, Age) * Math.Clamp(1 + high * 3, 0, 1);
            for (int i = 0; i < Count; i++)
            {
                float sub = Math.Clamp((surface(p[i].X - f.Curl, p[i].Z) - p[i].Y) / .22f + .15f, 0, 1), k = i * 1.7f; var v = (p[i] - q[i]) / H;
                var swirl = Vector3.Cross(new Vector3(6.5f, 0, 1.5f), p[i] - c) * roll + new Vector3(MathF.Sin(Age * 9 + k), .7f * MathF.Sin(Age * 11 + k * 2), MathF.Sin(Age * 8 + k * 3)) * (1.7f * roll + .10f);
                var a = new Vector3(0, -9.8f, 0) + home * (4 * pull) + Vector3.UnitY * (hold * (9.8f * .8f + 22 * Math.Clamp(high, -.1f, .6f)));
                a += Vector3.UnitY * (sub * (9.8f + Lift[i] * (1 - .8f * roll))) + (drift + swirl - v) * (sub * 4.2f);
                v += a * H; float fast = v.Length(); if (fast > 14) v *= 14 / fast; q[i] = p[i]; p[i] += v * H;
            }
            var fr = Vector3.Cross(p[Chest] - p[Hip], p[HipA] - p[HipA + 1]); if (fr.LengthSquared() > 1e-8f) front = Vector3.Normalize(fr);
            for (int n = 0; n < 10; n++)
            {
                foreach (var (x, y, lo, hi) in rods)
                {
                    var d = p[y] - p[x]; float l = d.Length(); if (l < 1e-5f) continue; float want = Math.Clamp(l, lo, hi); if (want == l) continue;
                    d *= (l - want) / l * .5f; p[x] += d; p[y] -= d;
                }
                for (int i = 0; i < 2; i++)
                {
                    // Knees only fold backwards.
                    float bend = Vector3.Dot(p[KneeA + i] - (p[HipA + i] + p[AnkA + i]) * .5f, front); if (bend < .01f) { var d = front * ((.01f - bend) * .5f); p[KneeA + i] += d; p[AnkA + i] -= d * .5f; p[HipA + i] -= d * .5f; }
                }
                var cord = p[AnkA + 1] - leash; float reach = cord.Length(); if (reach > 2.4f) p[AnkA + 1] -= cord * ((reach - 2.4f) / reach * .3f);
            }
        }
    }

    public Rig ToRig()
    {
        static Vector3 N(Vector3 v) => v.LengthSquared() > 1e-10f ? Vector3.Normalize(v) : Vector3.UnitY;
        var spine = N(p[Chest] - p[Hip]); var axis = p[ShA] - p[ShA + 1]; axis = N(axis - spine * Vector3.Dot(axis, spine)); var chest = Vector3.Cross(spine, axis); var neck = N(p[Head] - p[Chest] - spine * .125f - chest * .02f);
        var r = new Rig { Hip = p[Hip], Spine = spine, Up = spine, HipLine = N(p[HipA] - p[HipA + 1]), Axis = axis, Neck = neck, Look = N(chest - neck * Vector3.Dot(chest, neck)) };
        for (int i = 0; i < 2; i++)
        {
            var knee = N(p[KneeA + i] - (p[HipA + i] + p[AnkA + i]) * .5f + front * .06f); var shin = N(p[KneeA + i] - p[AnkA + i]);
            r.Hand[i] = p[HandA + i] - r.Shoulder(i); r.Ankle[i] = p[AnkA + i]; r.KneeDir[i] = knee; r.Pole[i] = N(p[ElbA + i] - (p[ShA + i] + p[HandA + i]) * .5f - chest * .05f);
            r.FootUp[i] = N(shin + knee * .55f); r.Toe[i] = N(knee - shin * .55f);
        }
        return r;
    }
}
