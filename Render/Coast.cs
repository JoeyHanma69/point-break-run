using System.Numerics;
using SurfGame.Sim;
namespace SurfGame.Render;

/// <summary>Headland cliffs, sea stacks and distant islands, all from ridged-noise heightfields fixed in world space.</summary>
static class Coast
{
    /// <summary>A piece of coast with a bounding sphere, so pieces outside the view can be skipped.</summary>
    public readonly record struct Part(Mesh Mesh, int First, int Count, Vector3 Centre, float Radius, bool Palm = false);

    static readonly Vector3 Rock = new(.36f, .28f, .21f), Pale = new(.48f, .39f, .29f), Wet = new(.13f, .115f, .105f), Grass = new(.17f, .27f, .085f);

    static Vector3 Paint(Vector3 p, Vector3 n, float grassFrom)
    {
        if (p.Y < 2.2f + Noise.P(p.X * .12f, 3, p.Z * .12f) * 1.6f) return Wet;
        if (n.Y > .70f && p.Y > grassFrom) return Grass;
        return Noise.P(p.X * .008f, p.Y * .21f, p.Z * .008f) > .10f ? Pale : Rock; // strata
    }

    static IEnumerable<Part> Build(int nx, int nz, Func<int, int, Vector3> at, float grassFrom, int block = 10000)
    {
        var p = new Vector3[nx * nz]; Parallel.For(0, nx, i => { for (int j = 0; j < nz; j++) p[i * nz + j] = at(i, j); });
        var d = new float[nx * nz * 9]; var nm = new Vector3[nx * nz];
        Parallel.For(0, nx, i =>
        {
            for (int j = 0; j < nz; j++)
            {
                int k = i * nz + j;
                var ex = p[Math.Min(i + 1, nx - 1) * nz + j] - p[Math.Max(i - 1, 0) * nz + j]; var ez = p[i * nz + Math.Min(j + 1, nz - 1)] - p[i * nz + Math.Max(j - 1, 0)];
                var n = Vector3.Cross(ez, ex); nm[k] = n.LengthSquared() > 1e-10f ? Vector3.Normalize(n) : Vector3.Zero;
            }
        });
        float facing = nm.Sum(v => v.Y) < 0 ? -1 : 1;
        Parallel.For(0, nx, i =>
        {
            for (int j = 0; j < nz; j++)
            {
                int k = i * nz + j, q = k * 9; var n = nm[k] * facing; var c = Paint(p[k], n, grassFrom);
                (d[q], d[q + 1], d[q + 2], d[q + 3], d[q + 4], d[q + 5], d[q + 6], d[q + 7], d[q + 8]) = (p[k].X, p[k].Y, p[k].Z, n.X, n.Y, n.Z, c.X, c.Y, c.Z);
            }
        });
        // Blocks along x, each ordered from the sea inwards so near rock hides far rock before it is shaded.
        var id = Geometry.GridIndex(nx, nz); var keep = new List<uint>(id.Length); var ranges = new List<(int, int, Vector3, float)>();
        for (int from = 0; from < nx - 1; from += block)
        {
            int first = keep.Count; Vector3 lo = new(1e9f), hi = new(-1e9f);
            for (int j = 0; j < nz - 1; j++) for (int i = from; i < Math.Min(from + block, nx - 1); i++) for (int t = (i * (nz - 1) + j) * 6, e = t + 6; t < e; t += 3)
            {
                if (p[id[t]].Y <= -1.5f && p[id[t + 1]].Y <= -1.5f && p[id[t + 2]].Y <= -1.5f) continue;
                for (int c = 0; c < 3; c++) { keep.Add(id[t + c]); lo = Vector3.Min(lo, p[id[t + c]]); hi = Vector3.Max(hi, p[id[t + c]]); }
            }
            if (keep.Count > first) ranges.Add((first, keep.Count - first, (lo + hi) / 2, Vector3.Distance(lo, hi) / 2));
        }
        var mesh = new Mesh(d, keep.ToArray(), 3, 3, 3);
        return ranges.Select(q => new Part(mesh, q.Item1, q.Item2, q.Item3, q.Item4)).ToList();
    }

    static float Cliff(float x, float z)
    {
        float shore = -225 + 60 * Noise.P(x * .0043f, 2.5f) + 24 * Noise.P(x * .014f, 8.5f);
        float r = Noise.Ridged(x * .019f, 4.4f, z * .019f, 6);
        float inland = shore - z + (r - .42f) * 46;
        float top = (47 + 26 * Noise.P(x * .0052f, 6.6f)) * Wave.Smooth(-.32f, .02f, Noise.P(x * .0031f, 12.4f) + .12f);
        float h = top * (.78f * Wave.Smooth(0, 11, inland) + .22f * Wave.Smooth(8, 80, inland));
        return h * (.74f + .46f * r) + 5 * Noise.P(x * .02f, 1.5f, z * .02f) * Wave.Smooth(8, 40, inland) - 3;
    }

    public static List<Part> Create()
    {
        var all = new List<Part>();
        const float x0 = -160, dx = 2.7f, z0 = -118, dz = 2.3f;
        var headland = Build(900, 150, (i, j) =>
        {
            float x = x0 + i * dx, z = z0 - j * dz, h = Cliff(x, z);
            // Ledges: rock layers stick out or cut in by height, which a plain heightfield cannot do.
            float ledge = h > -1 ? 2.6f * Noise.P(x * .035f, h * .20f, z * .035f) + 1.1f * Noise.P(x * .11f, h * .55f, z * .11f) : 0;
            return new(x + ledge * .4f, h, z + ledge);
        }, 13, 45);

        var rnd = new Random(12); float R(float a, float b) => a + (b - a) * (float)rnd.NextDouble();
        for (float x = 95; x < 1700; x += R(75, 165))
            for (int k = rnd.Next(1, 4); k > 0; k--)
            {
                float cx = x + R(-28, 28), cz = R(-165, -78), rad = R(6.5f, 13), peak = rad * R(2.0f, 3.3f), seed = R(0, 500), lean = R(-.10f, .10f), taper = R(.18f, .55f), tilt = R(-.22f, .22f);
                const int rings = 60, arc = 76;
                all.AddRange(Build(rings, arc, (i, j) =>
                {
                    float q = i / (rings - 1f) * 1.25f, t = j * MathF.Tau / (arc - 1), c = MathF.Cos(t), s = MathF.Sin(t);
                    float ridge = Noise.Ridged(seed + c * q * .95f, seed * .7f, s * q * .95f, 3), fine = Noise.Ridged(seed + c * q * 2.6f, seed, s * q * 2.6f, 3);
                    float edge = q + (ridge - .45f) * -.30f - (fine - .4f) * .07f + Noise.P(c * 1.1f + seed, s * 1.1f) * .22f;
                    float h = peak * (.62f * Wave.Smooth(1.0f, .80f, edge) + .38f * Wave.Smooth(.86f, taper, edge)) * (.80f + .24f * ridge + .05f * fine + tilt * c * q) - 2;
                    float notch = 1 - .24f * MathF.Exp(-(h - 1.2f) * (h - 1.2f) / 5f) + .15f * Noise.P(c * 1.3f + seed, h * .22f, s * 1.3f) + .07f * Noise.P(c * 2.6f + seed, h * .7f, s * 2.6f);
                    return new(cx + c * q * rad * notch + lean * h, h, cz + s * q * rad * notch);
                }, peak * .55f));
            }

        all.AddRange(headland); // after the stacks that stand in front of it
        foreach (var (cx, cz, r, peak, seed) in new[] { (900f, -1500f, 620f, 330f, 3), (2100, -1250, 760, 420, 11), (3300, -900, 700, 360, 5), (-300, -2100, 700, 300, 23), (2900, -2600, 900, 520, 8), (1500, -2700, 800, 380, 14) })
            all.AddRange(Build(130, 130, (i, j) =>
            {
                float x = (i / 129f * 2 - 1) * r * 1.2f, z = (1 - j / 129f * 2) * r * 1.2f, q = MathF.Sqrt(x * x + z * z) / r + .3f * Noise.P(x * 2.2f / r + seed, 5, z * 2.2f / r);
                return new(cx + x, peak * MathF.Pow(MathF.Max(0, 1 - q), 1.3f) * (.40f + 1.15f * Noise.Ridged(x * 2.6f / r + seed * 7, 3, z * 2.6f / r, 6)) - 6, cz + z);
            }, 20));

        // Palms along the cliff tops.
        var l = new List<float>();
        for (int i = 0; i < 260; i++)
        {
            float x = R(-120, 2200), z = R(-400, -170), h = Cliff(x, z);
            if (h < 24 || MathF.Abs(Cliff(x + 3, z) - h) > 2 || MathF.Abs(Cliff(x, z + 3) - h) > 2 || Noise.P(x * .02f, 9, z * .02f) < 0) continue;
            Geometry.Palm(l, rnd, new(x, h - .6f, z), R(7, 12));
        }
        var palms = new Mesh(l.ToArray(), null, 3, 3, 3); all.Add(new(palms, 0, palms.Count, default, 1e9f, true));
        return all;
    }
}
