using System.Numerics;
using SurfGame.Sim;
namespace SurfGame.Render;

/// <summary>
/// The visible breaking wave. Each metre along the crest is a real cross-section:
/// back, crest, thrown lip (top and underside), hollow face, trough.
/// Wherever the surfer can be, the face is exactly Wave.H, so the board always sits on the water.
/// The lip noise is fixed to the reef (world x), so every metre of coast breaks differently.
/// </summary>
sealed class WaveShape
{
    const float Step = .055f, PileStep = .17f; const int Stations = 416, Outer = 26, Inner = 20, Ring = Outer + Inner, PileX = 180, PileZ = 62;
    readonly float[] lip = new float[Stations * Ring * 7], pile = new float[PileX * PileZ * 7];
    readonly Vector3[] lipP = new Vector3[Stations * Ring], pileP = new Vector3[PileX * PileZ];
    public readonly Mesh Lip, Pile;

    public WaveShape()
    {
        Lip = new(lip, Geometry.GridIndex(Stations, Ring), 3, 3, 1);
        Pile = new(pile, Geometry.GridIndex(PileX, PileZ), 3, 3, 1);
    }

    /// <summary>Wave.H, hollowed into a tube well behind the point where the surfer would already be caught.</summary>
    public static float Surface(float rel, float z)
    {
        float h = Wave.H(rel, z);
        if (rel > -2 || z < .3f || z > 6) return h;
        return h - 1.35f * Wave.Smooth(-2, -7, rel) * Wave.Smooth(-24, -12, rel) * Wave.Smooth(.3f, 2f, z) * Wave.Smooth(6f, 2.8f, z);
    }

    /// <summary>Top of the drawn water, including the tumbling white water pile. Valid after Update.</summary>
    public float Top(float rel, float z)
    {
        float h = Surface(rel, z), i = (rel - pileP[0].X) / PileStep, j = (z - .8f) / PileStep; if (i < 0 || j < 0 || i >= PileX - 1 || j >= PileZ - 1) return h;
        int a = (int)i, b = (int)j; float s = i - a, t = j - b; float Y(int x, int y) => pileP[x * PileZ + y].Y;
        return MathF.Max(h, (Y(a, b) * (1 - s) + Y(a + 1, b) * s) * (1 - t) + (Y(a, b + 1) * (1 - s) + Y(a + 1, b + 1) * s) * t);
    }

    public void Update(float curl, float time)
    {
        float first = MathF.Floor((curl - 14.5f) / Step) * Step;
        Parallel.For(0, Stations, i => Section(first + i * Step, curl, time, lipP.AsSpan(i * Ring, Ring)));
        Fill(lipP, lip, Stations, Ring, j => j < Outer ? j / (Outer - 1f) : 1 - (j - Outer) / (Inner - 1f));
        Lip.Upload(lip, lip.Length);

        float pf = MathF.Floor((curl - 30) / PileStep) * PileStep;
        Parallel.For(0, PileX, i =>
        {
            float x = pf + i * PileStep, rel = x - curl;
            float n = Noise.P(x * .21f, 4.2f), grow = Wave.Smooth(-1.2f, -8, rel + n * 1.6f), fade = Wave.Smooth(-30, -20, rel);
            for (int j = 0; j < PileZ; j++)
            {
                float z = .8f + j * PileStep, reach = 6.2f + 3.4f * Wave.Smooth(-2, -16, rel) + n * .9f;
                float env = grow * fade * Wave.Smooth(reach + 1.2f, reach - 2.6f, z) * Wave.Smooth(.8f, 3.4f, z);
                float b = Noise.Billow(x * .42f, time * .55f, (z - time * 1.1f) * .42f, 4);
                float rise = env * (.35f + 2.7f * b) - .22f * (1 - MathF.Min(1, env * 5));
                float push = env * (b - .3f) * .9f;
                pileP[i * PileZ + j] = new(rel + push * .5f, Surface(rel, z) + rise, z + push);
            }
        });
        Fill(pileP, pile, PileX, PileZ, _ => 2);
        Pile.Upload(pile, pile.Length);
    }

    static void Section(float x, float curl, float time, Span<Vector3> o)
    {
        float rel = x - curl, top = Wave.H(rel, 0);
        float n1 = Noise.P(x * .19f, 1.3f), n2 = Noise.P(x * .83f, 7.7f), n3 = Noise.P(x * 2.3f, 3.1f, time * .5f), n4 = Noise.P(x * 6.1f, 9.4f, time * .8f);
        float n5 = Noise.P(x * 11f, 2.4f, time), tear = Noise.Ridged(x * .55f, 21.5f, time * .15f, 3); tear = Wave.Smooth(.62f, .95f, tear);
        float a = Wave.Smooth(7.5f, -2.5f, rel + n1 * 1.5f + n2 * .45f);
        float reach = 5.5f * (1 + .17f * n1 + .08f * n2);
        // The free edge: long scallops, short fingers and torn notches.
        float end = MathF.Max(.001f, a * (1 + (.09f * n2 + .10f * n3 + .075f * n4 + .04f * n5 - .13f * tear) * MathF.Min(1, a * 2.2f)));
        float loft = .55f + .35f * n1, body = MathF.Min(1, a * 3), show = Wave.Smooth(0, .10f, a) * Wave.Smooth(-14.4f, -11.5f, rel);
        var join = new Vector3(rel, Surface(rel, 1.15f) - .01f, 1.15f);

        for (int j = 0; j < Ring; j++)
        {
            bool under = j >= Outer; float u = under ? 1 - (j - Outer) / (Inner - 1f) : j / (Outer - 1f), s = end * u;
            float dy = loft - (top + 1f) * 2.5f * MathF.Pow(s, 1.5f), len = MathF.Sqrt(reach * reach + dy * dy);
            var p = new Vector3(rel - .6f * s, top + loft * s - (top + 1f) * MathF.Pow(s, 2.5f), reach * s);
            var nrm = new Vector3(0, reach / len, -dy / len);
            p += nrm * (Noise.P(x * 1.15f, s * 3.2f - time * .5f, 2.2f) * .16f * u * body);
            if (under)
            {
                p -= nrm * ((.05f + .50f * (1 - MathF.Pow(u, .6f)) + .05f * n3 * u) * body);
                p = Vector3.Lerp(join, p, Wave.Smooth(0, .42f, u));
            }
            float zr = under ? 1.15f - .55f * u : .60f * u;
            o[j] = Vector3.Lerp(new(rel, Surface(rel, zr) - .03f, zr), p, show);
        }
    }

    static void Fill(Vector3[] p, float[] d, int nx, int nz, Func<int, float> tag)
    {
        Parallel.For(0, nx, i =>
        {
            for (int j = 0; j < nz; j++)
            {
                int k = i * nz + j;
                var ex = p[Math.Min(i + 1, nx - 1) * nz + j] - p[Math.Max(i - 1, 0) * nz + j]; var ez = p[i * nz + Math.Min(j + 1, nz - 1)] - p[i * nz + Math.Max(j - 1, 0)];
                var n = Vector3.Cross(ez, ex); n = n.LengthSquared() > 1e-14f ? Vector3.Normalize(n) : Vector3.UnitY; int q = k * 7;
                d[q] = p[k].X; d[q + 1] = p[k].Y; d[q + 2] = p[k].Z; d[q + 3] = n.X; d[q + 4] = n.Y; d[q + 5] = n.Z; d[q + 6] = tag(j);
            }
        });
    }
}
