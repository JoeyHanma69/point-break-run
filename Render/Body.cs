using System.Numerics;
namespace SurfGame.Render;

/// <summary>Joint positions plus one oriented frame per bone.</summary>
sealed class Skeleton
{
    public const int Bones = 15;
    public Vector3 Hip, Chest, Head, Axis, Front, Look, U;
    public Vector3[] HipJ = new Vector3[2], Knee = new Vector3[2], Ankle = new Vector3[2], Toe = new Vector3[2], Shoulder = new Vector3[2], Elbow = new Vector3[2], Hand = new Vector3[2], KneeDir = new Vector3[2], Grip = new Vector3[2];
    public readonly Matrix4x4[] Frame = new Matrix4x4[Bones]; readonly Vector3[] bendTo = new Vector3[2];

    static Vector3 N(Vector3 v) => Vector3.Normalize(v);
    static Matrix4x4 Basis(Vector3 o, Vector3 y, Vector3 hint)
    {
        y = N(y); var z = N(Vector3.Cross(hint, y)); var x = Vector3.Cross(y, z);
        return new(x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0, o.X, o.Y, o.Z, 1);
    }
    /// <summary>Two-bone reach: places the knee or elbow so both halves keep their length.</summary>
    static Vector3 Bend(Vector3 a, Vector3 c, float len, Vector3 pole)
    {
        var d = c - a; float l = MathF.Min(d.Length(), len * 1.995f); d = N(d); pole = N(pole - d * Vector3.Dot(pole, d));
        return a + d * l * .5f + pole * MathF.Sqrt(len * len - l * l * .25f);
    }

    /// <summary>
    /// Surf stance: feet across the stringer over the fins and mid-board, knees bent and tucked in, hips low
    /// and back, chest turned toward the nose, front arm leading, eyes down the line.
    /// </summary>
    public void Pose(Vector3 root, Vector3 w, Vector3 u, Vector3 s, float crouch, float lean, float lift, float sway)
    {
        Vector3 At(float along, float up, float side) => root + w * along + u * up + s * side;
        var f = -s; U = u; float c = Math.Clamp(crouch, 0, 1); // f: chest side, toward the wave
        Ankle[0] = At(.33f, .108f, .035f); Ankle[1] = At(-.43f, .108f, .035f);
        Toe[0] = N(f * .80f + w * .60f); Toe[1] = N(f + w * .06f);
        Hip = At(-.075f - .03f * c, .82f - .32f * c, .06f + .13f * c - lean * .06f);
        var hipLine = N(w * .97f + f * -.10f); HipJ[0] = Hip + hipLine * .088f - u * .02f; HipJ[1] = Hip - hipLine * .088f - u * .02f;
        KneeDir[0] = N(f + u * .25f + w * .22f); KneeDir[1] = N(f * .85f + u * .2f + w * .52f); // back knee drops in
        var spine = N(u * (1 - .34f * c) + f * (.14f + .46f * c) + w * (.10f + .12f * c)); Chest = Hip + spine * .42f;
        Axis = N(w * .90f + s * (.34f + .12f * lift) + u * (-.10f + sway)); Axis = N(Axis - spine * Vector3.Dot(Axis, spine) * .8f);
        Front = N(Vector3.Cross(Axis, spine)); if (Vector3.Dot(Front, f) < 0) Front = -Front;
        var neck = N(spine * .55f + u * .75f + w * .10f); Head = Chest + spine * .125f + neck * .135f + Front * .02f; Look = N(w * .93f + f * .28f - u * .10f);
        Shoulder[0] = Chest + Axis * .172f + spine * .045f; Shoulder[1] = Chest - Axis * .172f + spine * .045f;
        Hand[0] = Shoulder[0] + N(w * .90f + u * (-.20f + lift * .9f - lean * .22f + sway * 2) + f * (.34f + lean * .3f)) * .485f;
        Hand[1] = Shoulder[1] + N(-w * .74f + u * (.10f + lift + lean * .2f - sway) + s * (.10f - lean * .3f)) * .455f;
        var pole = new[] { N(-u + s * .45f), N(-u * .9f + s * .5f - w * .15f) };
        bendTo[0] = pole[0]; bendTo[1] = pole[1];
        Frame[0] = Basis(Hip, N(u + spine * .6f), hipLine); Frame[1] = Basis(Chest, spine, Axis); Frame[2] = Basis(Head, neck, Look);
        for (int i = 0; i < 2; i++)
        {
            Knee[i] = Bend(HipJ[i], Ankle[i], .425f, KneeDir[i]); Elbow[i] = Bend(Shoulder[i], Hand[i], .272f, pole[i]);
            Grip[i] = N(N(Hand[i] - Elbow[i]) + u * .12f);
            Frame[3 + i] = Basis(HipJ[i], Knee[i] - HipJ[i], KneeDir[i]); Frame[5 + i] = Basis(Knee[i], Ankle[i] - Knee[i], KneeDir[i]); Frame[7 + i] = Basis(Ankle[i], u, Toe[i]);
            Frame[9 + i] = Basis(Shoulder[i], Elbow[i] - Shoulder[i], pole[i]); Frame[11 + i] = Basis(Elbow[i], Hand[i] - Elbow[i], pole[i]); Frame[13 + i] = Basis(Hand[i], Grip[i], pole[i]);
        }
    }

    /// <summary>The current pose in blendable form.</summary>
    public Rig ToRig()
    {
        var spine = N(Chest - Hip); var r = new Rig { Hip = Hip, Up = U, Spine = spine, HipLine = N(HipJ[0] - HipJ[1]), Axis = Axis, Neck = N(Head - Chest - spine * .125f - Front * .02f), Look = Look };
        for (int i = 0; i < 2; i++) { r.Hand[i] = Hand[i] - Shoulder[i]; r.Ankle[i] = Ankle[i]; r.Toe[i] = Toe[i]; r.FootUp[i] = U; r.KneeDir[i] = KneeDir[i]; r.Pole[i] = bendTo[i]; }
        return r;
    }

    /// <summary>Places every bone from a rig. Arms and legs never stretch past their length.</summary>
    public void Pose(Rig r)
    {
        static Vector3 Within(Vector3 d, float max) { float l = d.Length(); return l > max ? d * (max / l) : d; }
        U = r.Up; Hip = r.Hip; var spine = r.Spine; Chest = r.Chest; Axis = r.Axis; Front = N(Vector3.Cross(spine, Axis)); Look = r.Look; Head = Chest + spine * .125f + r.Neck * .135f + Front * .02f;
        Frame[0] = Basis(Hip, N(U + spine * .6f), r.HipLine); Frame[1] = Basis(Chest, spine, Axis); Frame[2] = Basis(Head, r.Neck, Look);
        for (int i = 0; i < 2; i++)
        {
            HipJ[i] = Hip + r.HipLine * (i == 0 ? .088f : -.088f) - U * .02f; Ankle[i] = HipJ[i] + Within(r.Ankle[i] - HipJ[i], .846f); Shoulder[i] = r.Shoulder(i); Hand[i] = Shoulder[i] + Within(r.Hand[i], .541f);
            KneeDir[i] = r.KneeDir[i]; Toe[i] = r.Toe[i]; var pole = bendTo[i] = r.Pole[i];
            Knee[i] = Bend(HipJ[i], Ankle[i], .425f, KneeDir[i]); Elbow[i] = Bend(Shoulder[i], Hand[i], .272f, pole); Grip[i] = N(N(Hand[i] - Elbow[i]) + U * .12f);
            Frame[3 + i] = Basis(HipJ[i], Knee[i] - HipJ[i], KneeDir[i]); Frame[5 + i] = Basis(Knee[i], Ankle[i] - Knee[i], KneeDir[i]); Frame[7 + i] = Basis(Ankle[i], r.FootUp[i], Toe[i]);
            Frame[9 + i] = Basis(Shoulder[i], Elbow[i] - Shoulder[i], pole); Frame[11 + i] = Basis(Elbow[i], Hand[i] - Elbow[i], pole); Frame[13 + i] = Basis(Hand[i], Grip[i], pole);
        }
    }
}

/// <summary>
/// One continuous skin. Muscles and bones are rounded shapes merged with a smooth minimum, turned into a mesh
/// once with surface nets, then bent on the GPU with up to four bones per vertex.
/// </summary>
static class Body
{
    readonly record struct Prim(Vector3 A, Vector3 B, float R1, float R2, int Bone, float K, Vector3 FlatDir, float Flat, bool Open, bool Band = false)
    {
        public float Dist(Vector3 p)
        {
            float scale = 1;
            if (Flat < 1) { var m = (A + B) * .5f; p += FlatDir * Vector3.Dot(p - m, FlatDir) * (1 / Flat - 1); scale = .5f + .5f * Flat; }
            var d = B - A; float l2 = d.LengthSquared(), t = l2 > 0 ? Math.Clamp(Vector3.Dot(p - A, d) / l2, 0, 1) : 0;
            float r = ((p - A - d * t).Length() - (R1 + (R2 - R1) * t)) * scale;
            if (Band) return MathF.Max(r, MathF.Max(Vector3.Dot(p - B, d), Vector3.Dot(A - p, d)) / MathF.Sqrt(l2));
            return Open ? MathF.Max(r, Vector3.Dot(p - B, d) / MathF.Sqrt(l2)) : r; // open: cut flat at B, for hems
        }
    }

    static float Field(List<Prim> prims, Vector3 p)
    {
        float d = 1;
        foreach (var q in prims) { float e = q.Dist(p), h = MathF.Max(q.K - MathF.Abs(d - e), 0) / q.K; d = MathF.Min(d, e) - h * h * q.K * .25f; }
        return d;
    }

    public static (Mesh Skin, Mesh Shorts) Create(Skeleton k)
    {
        Vector3 skin = new(.56f, .27f, .14f), shorts = new(.75f, .10f, .07f), trim = new(.92f, .86f, .74f), hair = new(.055f, .032f, .02f);
        var data = new List<float>(); var index = new List<uint>(); List<Prim> g = new();
        void C(Vector3 a, Vector3 b, float r1, float r2, int bone, float blend = .03f, Vector3 fd = default, float fl = 1, bool open = false) => g.Add(new(a, b, r1, r2, bone, blend, fd, fl, open));
        void S(Vector3 a, float r, int bone, float blend = .03f) => C(a, a, r, r, bone, blend);
        static Vector3 L(Vector3 a, Vector3 b, float t) => Vector3.Lerp(a, b, t);
        Vector3 up = Vector3.Normalize(k.Chest - k.Hip), ax = k.Axis, fr = k.Front, look = k.Look, nk = Vector3.Normalize(k.U + up * .5f), ear = Vector3.Normalize(Vector3.Cross(look, nk));

        // Trunk, with hips under the shorts so a wetsuit has a full body to cover
        C(k.HipJ[1], k.HipJ[0], .098f, .098f, 0, .06f, fr, .92f); C(k.Hip, k.Hip + up * .08f, .108f, .110f, 0, .06f, fr, .78f);
        foreach (int s in new[] { 0, 1 }) S(L(k.Hip, k.HipJ[s], .8f) - fr * .043f - k.U * .015f, .068f, 0, .05f);
        C(k.Hip + up * .05f, k.Hip + up * .19f, .118f, .108f, 0, .05f, fr, .74f); C(k.Hip + up * .23f, k.Chest - up * .02f, .110f, .138f, 1, .07f, fr, .72f);
        C(k.Chest - ax * .095f + up * .04f, k.Chest + ax * .095f + up * .04f, .084f, .084f, 1, .06f, fr, .86f);
        foreach (int s in new[] { 1, -1 })
        {
            S(k.Chest + ax * (.064f * s) + fr * .056f + up * .005f, .060f, 1, .035f); // chest
            C(k.Chest + ax * (.098f * s) - up * .03f - fr * .02f, k.Chest + ax * (.066f * s) - up * .19f - fr * .02f, .050f, .034f, 1, .045f); // lats
            C(k.Chest + ax * (.055f * s) + up * .02f - fr * .062f, k.Chest + ax * (.09f * s) - up * .04f - fr * .058f, .040f, .036f, 1, .035f); // shoulder blades
            C(k.Chest + up * .125f - fr * .01f, k.Chest + ax * (.125f * s) + up * .075f - fr * .01f, .042f, .036f, 1, .05f); // traps
        }
        C(k.Chest + up * .08f, L(k.Chest + up * .125f, k.Head, .62f), .054f, .049f, 1, .045f);
        // Head
        C(k.Head + nk * .035f - look * .026f, k.Head + nk * .032f + look * .020f, .081f, .076f, 2, .02f); C(k.Head - nk * .035f + look * .018f, k.Head - nk * .070f + look * .052f, .056f, .030f, 2, .045f);
        C(k.Head + nk * .008f + look * .090f, k.Head - nk * .020f + look * .104f, .009f, .013f, 2, .014f); C(k.Head + nk * .022f + look * .082f - ear * .03f, k.Head + nk * .022f + look * .082f + ear * .03f, .013f, .013f, 2, .02f);
        foreach (int s in new[] { 1, -1 }) C(k.Head + ear * (.079f * s) + nk * .012f, k.Head + ear * (.076f * s) - nk * .016f, .019f, .013f, 2, .01f, ear, .5f);
        for (int i = 0; i < 2; i++)
        {
            // Leg: thigh, kneecap, calf muscle, shin, heel, instep, toes
            Vector3 h = k.HipJ[i], n = k.Knee[i], a = k.Ankle[i], kd = k.KneeDir[i], toe = k.Toe[i], side = Vector3.Normalize(Vector3.Cross(toe, k.U)), shin = Vector3.Normalize(a - n);
            var kn = Vector3.Normalize(kd - shin * Vector3.Dot(kd, shin));
            C(h, n, .088f, .054f, 3 + i, .04f); C(L(h, n, .35f) + kn * .022f, L(h, n, .82f) + kn * .014f, .062f, .042f, 3 + i, .04f); S(n + kn * .014f, .047f, 5 + i, .035f);
            C(n, a, .046f, .031f, 5 + i, .035f); C(L(n, a, .16f) - kn * .022f, L(n, a, .46f) - kn * .012f, .044f, .032f, 5 + i, .035f);
            C(a - toe * .040f - k.U * .044f, a + toe * .055f - k.U * .036f, .031f, .034f, 7 + i, .035f); C(a, a + toe * .085f - k.U * .040f, .032f, .029f, 7 + i, .035f);
            C(a + toe * .05f - k.U * .049f, a + toe * .125f - k.U * .052f, .034f, .032f, 7 + i, .03f, k.U, .62f);
            for (int t = 0; t < 5; t++) { float o = (t - 2) * .0155f; int big = i == 0 ? 0 : 4; C(a + toe * .13f + side * o - k.U * .056f, a + toe * (.172f - .006f * MathF.Abs(t - big)) + side * o * 1.1f - k.U * .059f, .012f, t == big ? .0125f : .0095f, 7 + i, .010f); }
            // Arm: deltoid, biceps, elbow, forearm, palm, fingers, thumb
            Vector3 sh = k.Shoulder[i], e = k.Elbow[i], w = k.Hand[i], gd = k.Grip[i], flat = Vector3.Normalize(Vector3.Cross(Vector3.Cross(gd, k.U), gd)), across = Vector3.Normalize(Vector3.Cross(gd, flat));
            C(sh, L(sh, e, .30f), .058f, .047f, 9 + i, .045f); C(L(sh, e, .2f), e, .043f, .035f, 9 + i, .035f); C(L(sh, e, .38f) + k.U * .012f, L(sh, e, .68f) + k.U * .010f, .038f, .034f, 9 + i, .03f);
            C(e, L(e, w, .30f), .034f, .040f, 11 + i, .03f); C(L(e, w, .30f), w, .040f, .024f, 11 + i, .03f);
            C(w, w + gd * .062f, .027f, .036f, 13 + i, .025f, flat, .52f);
            for (int t = 0; t < 4; t++) { float o = (t - 1.5f) * .0175f; var b = w + gd * .080f + across * o; C(b, b + gd * (.066f - .007f * MathF.Abs(t - 1.4f)) + across * o * .35f - flat * .012f, .0100f, .0078f, 13 + i, .008f); }
            C(w + gd * .02f + w0(across, i) * .022f, w + gd * .066f + w0(across, i) * .056f, .0125f, .0092f, 13 + i, .012f);
        }
        static Vector3 w0(Vector3 v, int i) => i == 0 ? v : -v;
        Polygonise(g, k, .0088f, data, index, _ => skin);
        MakeHair();
        var body = new Mesh(data.ToArray(), index.ToArray(), 3, 3, 3, 4, 4, 3); data.Clear(); index.Clear();

        // Boardshorts: their own shell with a cut hem, so cloth stands off the leg.
        g = new(); C(k.HipJ[1], k.HipJ[0], .112f, .112f, 0, .05f, fr, .92f); C(k.Hip, k.Hip + up * .085f, .122f, .117f, 0, .05f, fr, .80f, true);
        foreach (int s in new[] { 0, 1 }) { S(L(k.Hip, k.HipJ[s], .8f) - fr * .045f - k.U * .015f, .078f, 0, .05f); C(k.HipJ[s], L(k.HipJ[s], k.Knee[s], .66f), .104f, .092f, 3 + s, .045f, default, 1, true); }
        Polygonise(g, k, .0098f, data, index, _ => shorts);

        // Waistband and hems are separate raised bands, so their edges stay clean.
        g = new() { new(k.Hip + up * .066f, k.Hip + up * .090f, .1225f, .1205f, 0, .004f, fr, .80f, false, true) };
        for (int s = 0; s < 2; s++) g.Add(new(Vector3.Lerp(k.HipJ[s], k.Knee[s], .615f), Vector3.Lerp(k.HipJ[s], k.Knee[s], .668f), .0965f, .0955f, 3 + s, .004f, default, 1, false, true));
        Polygonise(g, k, .0070f, data, index, _ => trim);

        return (body, new(data.ToArray(), index.ToArray(), 3, 3, 3, 4, 4, 3));

        // Wind-swept hair
        void MakeHair()
        {
        g = new(); var rnd = new Random(4); float R(float a, float b) => a + (b - a) * (float)rnd.NextDouble();
        C(k.Head + nk * .052f - look * .034f, k.Head + nk * .062f + look * .010f, .084f, .070f, 2, .02f); C(k.Head + nk * .02f - look * .05f, k.Head - nk * .045f - look * .058f, .066f, .040f, 2, .03f);
        for (int i = 0; i < 34; i++)
        {
            float t = R(-2.2f, 2.2f), h = R(-.02f, .10f); var o = Vector3.Normalize(-look * MathF.Cos(t) + ear * MathF.Sin(t) + nk * (h * 9)); var b = k.Head + nk * .035f - look * .022f + o * .076f;
            C(b, b + Vector3.Normalize(o * .5f - look * .8f - nk * .35f) * R(.022f, .05f), .017f, .006f, 2, .014f);
        }
        Polygonise(g, k, .0075f, data, index, _ => hair);
        }
    }

    /// <summary>
    /// Wetsuit pattern in rest pose, in metres. x: distance inside the nearest cuff (negative is bare skin),
    /// y: how close a folding joint is, z: distance inside a coloured panel (0 is a seam).
    /// </summary>
    static Vector3 Suit(Skeleton k, Vector3 p, int bone)
    {
        var up = Vector3.Normalize(k.Chest - k.Hip); var neck = Vector3.Normalize(k.Head - k.Chest - up * .1f); int i = bone >= 3 ? (bone - 3) % 2 : 0;
        static float Along(Vector3 a, Vector3 b, Vector3 p) => Vector3.Dot(p - a, Vector3.Normalize(b - a));
        float cuff = .15f, fold = MathF.Exp(-MathF.Abs(Vector3.Dot(p - k.Hip, up) - .13f) / .05f) * .6f, panel = Vector3.Dot(p - k.Chest, up) + .02f;
        if (bone is 1 or 2) cuff = -Vector3.Dot(p - (k.Chest + up * .125f + neck * .050f), neck);
        else if (bone is >= 3 and <= 8)
        {
            float knee = Along(k.Knee[i], k.Ankle[i], p), len = Vector3.Distance(k.Knee[i], k.Ankle[i]);
            if (bone >= 5) cuff = bone >= 7 ? Vector3.Dot(p - k.Ankle[i], k.U) - .045f : MathF.Min(len - .045f - knee, Vector3.Dot(p - k.Ankle[i], k.U) - .045f);
            else knee = Along(k.HipJ[i], k.Knee[i], p) - Vector3.Distance(k.HipJ[i], k.Knee[i]);
            fold = MathF.Exp(-Vector3.Distance(p, k.Knee[i]) / .07f); panel = bone >= 7 ? -.1f : .115f - MathF.Abs(knee - .01f);
        }
        else if (bone >= 9)
        {
            if (bone >= 11) cuff = -Along(k.Hand[i], k.Hand[i] + Vector3.Normalize(k.Hand[i] - k.Elbow[i]), p) - .022f;
            fold = MathF.Exp(-Vector3.Distance(p, k.Elbow[i]) / .055f); panel = bone >= 11 ? -.1f : .085f - Along(k.Shoulder[i], k.Elbow[i], p);
        }
        return new(Math.Clamp(cuff, -.15f, .15f), fold, Math.Clamp(panel, -.1f, .1f));
    }

    static void Polygonise(List<Prim> prims, Skeleton rest, float cell, List<float> data, List<uint> index, Func<Vector3, Vector3> paint)
    {
        Vector3 lo = new(9), hi = new(-9);
        foreach (var p in prims) { var r = new Vector3(MathF.Max(p.R1, p.R2) + .03f); lo = Vector3.Min(lo, Vector3.Min(p.A, p.B) - r); hi = Vector3.Max(hi, Vector3.Max(p.A, p.B) + r); }
        int nx = (int)((hi.X - lo.X) / cell) + 2, ny = (int)((hi.Y - lo.Y) / cell) + 2, nz = (int)((hi.Z - lo.Z) / cell) + 2; const int B = 8;
        var v = new float[nx * ny * nz]; Array.Fill(v, 1f); int I(int x, int y, int z) => (x * ny + y) * nz + z;
        Vector3 At(int x, int y, int z) => lo + new Vector3(x, y, z) * cell;
        Parallel.For(0, (nx + B - 1) / B, bx =>
        {
            for (int by = 0; by * B < ny; by++) for (int bz = 0; bz * B < nz; bz++)
            {
                float mid = Field(prims, At(bx * B + B / 2, by * B + B / 2, bz * B + B / 2)); bool far = MathF.Abs(mid) > cell * B * 1.9f + .02f;
                for (int x = bx * B; x < Math.Min(nx, bx * B + B); x++) for (int y = by * B; y < Math.Min(ny, by * B + B); y++) for (int z = bz * B; z < Math.Min(nz, bz * B + B); z++)
                    v[I(x, y, z)] = far ? mid : Field(prims, At(x, y, z));
            }
        });
        var id = new Dictionary<int, uint>(); Span<float> d = stackalloc float[Skeleton.Bones];
        for (int x = 0; x < nx - 1; x++) for (int y = 0; y < ny - 1; y++) for (int z = 0; z < nz - 1; z++)
        {
            int mask = 0; for (int c = 0; c < 8; c++) if (v[I(x + (c & 1), y + (c >> 1 & 1), z + (c >> 2))] < 0) mask |= 1 << c;
            if (mask is 0 or 255) continue;
            var sum = Vector3.Zero; int cnt = 0;
            for (int a = 0; a < 8; a++) for (int bit = 1; bit < 8; bit <<= 1)
            {
                int b = a | bit; if (b == a || ((mask >> a ^ mask >> b) & 1) == 0) continue;
                Vector3 pa = new(a & 1, a >> 1 & 1, a >> 2), pb = new(b & 1, b >> 1 & 1, b >> 2);
                float va = v[I(x + (a & 1), y + (a >> 1 & 1), z + (a >> 2))], vb = v[I(x + (b & 1), y + (b >> 1 & 1), z + (b >> 2))]; sum += Vector3.Lerp(pa, pb, va / (va - vb)); cnt++;
            }
            var p = lo + (new Vector3(x, y, z) + sum / cnt) * cell; const float e = .004f;
            var n = Vector3.Normalize(new Vector3(Field(prims, p + Vector3.UnitX * e) - Field(prims, p - Vector3.UnitX * e), Field(prims, p + Vector3.UnitY * e) - Field(prims, p - Vector3.UnitY * e), Field(prims, p + Vector3.UnitZ * e) - Field(prims, p - Vector3.UnitZ * e)) + new Vector3(1e-7f));
            id[I(x, y, z)] = (uint)(data.Count / 20); var col = paint(p);
            d.Fill(9); foreach (var q in prims) d[q.Bone] = MathF.Min(d[q.Bone], q.Dist(p));
            Span<int> bi = [0, 0, 0, 0]; Span<float> bw = [0, 0, 0, 0]; float near = 9, total = 0; foreach (float q in d) near = MathF.Min(near, q);
            for (int s = 0; s < 4; s++) { int best = 0; for (int q = 1; q < d.Length; q++) if (d[q] < d[best]) best = q; bi[s] = best; bw[s] = MathF.Exp(-(d[best] - near) * 45); if (bw[s] < .02f) bw[s] = 0; total += bw[s]; d[best] = 99; }
            var suit = Suit(rest, p, bi[0]);
            data.AddRange([p.X, p.Y, p.Z, n.X, n.Y, n.Z, col.X, col.Y, col.Z, bi[0], bi[1], bi[2], bi[3], bw[0] / total, bw[1] / total, bw[2] / total, bw[3] / total, suit.X, suit.Y, suit.Z]);
        }
        void Face(int a, int b, int c, int e2, bool flip)
        {
            if (!id.TryGetValue(a, out var i0) || !id.TryGetValue(b, out var i1) || !id.TryGetValue(c, out var i2) || !id.TryGetValue(e2, out var i3)) return;
            index.AddRange(flip ? [i0, i2, i1, i0, i3, i2] : [i0, i1, i2, i0, i2, i3]);
        }
        for (int x = 1; x < nx - 1; x++) for (int y = 1; y < ny - 1; y++) for (int z = 1; z < nz - 1; z++)
        {
            bool s = v[I(x, y, z)] < 0;
            if (s != v[I(x + 1, y, z)] < 0) Face(I(x, y - 1, z - 1), I(x, y, z - 1), I(x, y, z), I(x, y - 1, z), !s);
            if (s != v[I(x, y + 1, z)] < 0) Face(I(x - 1, y, z - 1), I(x - 1, y, z), I(x, y, z), I(x, y, z - 1), !s);
            if (s != v[I(x, y, z + 1)] < 0) Face(I(x - 1, y - 1, z), I(x, y - 1, z), I(x, y, z), I(x - 1, y, z), !s);
        }
    }
}
