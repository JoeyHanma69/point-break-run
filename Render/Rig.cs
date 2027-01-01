using System.Numerics;
namespace SurfGame.Render;

/// <summary>
/// Everything needed to place the skeleton, in a form that can be blended: paddling into standing, falling into swimming.
/// Hands are measured from the shoulders. Index 0 is the front (or right-hand) limb, 1 the back (or left-hand) one.
/// </summary>
sealed class Rig
{
    public Vector3 Hip, Up, Spine, HipLine, Axis, Neck, Look;
    public readonly Vector3[] Hand = new Vector3[2], Ankle = new Vector3[2], Toe = new Vector3[2], FootUp = new Vector3[2], KneeDir = new Vector3[2], Pole = new Vector3[2];

    static Vector3 N(Vector3 v) => v.LengthSquared() > 1e-12f ? Vector3.Normalize(v) : Vector3.UnitY;
    public Vector3 Chest => Hip + Spine * .42f;
    public Vector3 Shoulder(int i) => Chest + Axis * (i == 0 ? .172f : -.172f) + Spine * .045f;
    public void Reach(int i, Vector3 target, float weight = 1) => Hand[i] = Vector3.Lerp(Hand[i], target - Shoulder(i), weight);

    public static Rig Mix(Rig a, Rig b, float t)
    {
        if (t <= 0) return a; if (t >= 1) return b;
        // Directions that point opposite ways are steered around instead of through zero.
        Vector3 D(Vector3 p, Vector3 q, Vector3 aside) => N(Vector3.Lerp(p, q, t) + aside * (MathF.Max(0, -Vector3.Dot(p, q)) * 2 * t * (1 - t)));
        var r = new Rig { Hip = Vector3.Lerp(a.Hip, b.Hip, t), Up = D(a.Up, b.Up, b.Look) };
        r.Spine = D(a.Spine, b.Spine, b.Look); r.HipLine = D(a.HipLine, b.HipLine, b.Look); r.Axis = D(a.Axis, b.Axis, b.Look); r.Axis = N(r.Axis - r.Spine * Vector3.Dot(r.Axis, r.Spine));
        r.Neck = D(a.Neck, b.Neck, b.Look); r.Look = D(a.Look, b.Look, b.Up);
        for (int i = 0; i < 2; i++)
        {
            r.Hand[i] = Vector3.Lerp(a.Hand[i], b.Hand[i], t); r.Ankle[i] = Vector3.Lerp(a.Ankle[i], b.Ankle[i], t); r.Toe[i] = D(a.Toe[i], b.Toe[i], -b.Up);
            r.FootUp[i] = D(a.FootUp[i], b.FootUp[i], b.Look); r.KneeDir[i] = D(a.KneeDir[i], b.KneeDir[i], b.Look); r.Pole[i] = D(a.Pole[i], b.Pole[i], -b.Look);
        }
        return r;
    }

    /// <summary>Lying on the board, one arm pulling through the water while the other swings forward.</summary>
    public static Rig Prone(Vector3 root, Vector3 w, Vector3 u, Vector3 s, float stroke, float raise, float power)
    {
        float roll = MathF.Sin(stroke) * .16f * power;
        var r = new Rig { Hip = root + w * -.20f + u * .155f, Up = N(w + u * .1f), HipLine = N(s + u * roll * .5f), Look = N(w + u * (.02f + .25f * raise)) };
        r.Spine = N(w + u * (.24f + .55f * raise)); r.Axis = N(s + u * roll); r.Axis = N(r.Axis - r.Spine * Vector3.Dot(r.Axis, r.Spine)); r.Neck = N(w * .55f + u * .85f);
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? 1 : -1, a = stroke + i * MathF.PI, sin = MathF.Sin(a), cos = MathF.Cos(a);
            r.Hand[i] = w * (.45f * cos + .05f) + u * (sin > 0 ? -.46f * sin : -.24f * sin) + s * (side * (.13f + .12f * MathF.Abs(sin)));
            r.Ankle[i] = root + w * -1.03f + u * (.15f + .05f * power * MathF.Sin(stroke * 1.5f + i * MathF.PI)) + s * (side * .085f);
            r.Toe[i] = N(-w - u * .1f); r.FootUp[i] = N(-u + w * .1f); r.KneeDir[i] = -u; r.Pole[i] = N(u * .8f + s * side * .7f - w * .1f);
            r.Reach(i, root + w * .24f + u * .09f + s * side * .21f, raise); // both hands on the deck while looking up
        }
        return r;
    }

    /// <summary>Hands planted beside the ribs, chest and hips pushed clear of the board.</summary>
    public static Rig PushUp(Vector3 root, Vector3 w, Vector3 u, Vector3 s, float hips)
    {
        var r = Prone(root, w, u, s, 0, .75f, 0); r.Hip += u * (.12f + .30f * hips) + w * .05f; r.Spine = N(w + u * (.62f - .25f * hips));
        for (int i = 0; i < 2; i++) { float side = i == 0 ? 1 : -1; r.Reach(i, root + w * .26f + u * .09f + s * side * .20f); r.Pole[i] = N(-w * .8f + u * .3f + s * side * .5f); }
        return r;
    }

    /// <summary>Sitting astride the board, legs hanging in the water, looking about.</summary>
    public static Rig Sit(Vector3 root, Vector3 w, Vector3 u, Vector3 s, float time)
    {
        float breath = MathF.Sin(time * 1.7f), turn = .55f * MathF.Sin(time * .43f) + .25f * MathF.Sin(time * .97f + 1);
        var r = new Rig { Hip = root + w * -.12f + u * .165f, Up = u, HipLine = s, Spine = N(u + w * (.10f + .02f * breath) + s * .04f * MathF.Sin(time * .8f)), Look = N(w + s * turn + u * .03f) };
        r.Axis = N(s - w * turn * .35f); r.Axis = N(r.Axis - r.Spine * Vector3.Dot(r.Axis, r.Spine)); r.Neck = N(u + w * .12f);
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? 1 : -1, k = time * 1.5f + i * 2.4f;
            r.Ankle[i] = root + w * (.14f + .11f * MathF.Sin(k)) + u * (-.45f + .03f * MathF.Cos(k)) + s * side * (.33f + .04f * MathF.Cos(k));
            r.Toe[i] = N(w - u * .35f); r.FootUp[i] = N(u + w * .35f); r.KneeDir[i] = N(w + u * .5f + s * side * .35f); r.Pole[i] = N(-w * .5f - u * .3f + s * side);
            r.Reach(i, root + w * (.17f + .02f * breath) + u * .22f + s * side * (.20f + .01f * breath));
        }
        return r;
    }

    /// <summary>Upright in the water, head clear, arms sculling and legs kicking.</summary>
    public static Rig Tread(Vector3 surface, Vector3 front, float time)
    {
        Vector3 u = Vector3.UnitY, s = Vector3.Cross(front, u); float bob = .035f * MathF.Sin(time * 2.1f);
        var r = new Rig { Hip = surface - u * (.27f - bob), Up = u, HipLine = s, Spine = N(u + front * (.16f + .03f * MathF.Sin(time * 2.1f))), Look = N(front + s * .35f * MathF.Sin(time * .7f) + u * .06f), Neck = u };
        r.Axis = N(s + front * .14f * MathF.Sin(time * 2.6f)); r.Axis = N(r.Axis - r.Spine * Vector3.Dot(r.Axis, r.Spine));
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? 1 : -1, k = time * 4.2f + i * MathF.PI, a = time * 3.1f;
            r.Hand[i] = front * (.27f + .10f * MathF.Sin(a)) + s * side * (.36f + .12f * MathF.Cos(a)) + u * (-.17f + .06f * MathF.Sin(a * 2 + i));
            r.Ankle[i] = r.Hip - u * (.62f + .10f * MathF.Sin(k)) + front * (-.10f + .22f * MathF.Cos(k)) + s * side * .20f;
            r.Toe[i] = N(front - u * .6f); r.FootUp[i] = N(u + front * .6f); r.KneeDir[i] = N(front + s * side * .4f); r.Pole[i] = N(-u * .6f + s * side * .6f - front * .2f);
        }
        return r;
    }
}
