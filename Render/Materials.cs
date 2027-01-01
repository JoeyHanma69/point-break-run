using System.Numerics;
namespace SurfGame.Render;

/// <summary>
/// Procedural material textures, baked once at start-up.
/// Bump maps store slope (r, g), squared slope (b) and one extra channel (a). Averaging r, g, b in the mip chain
/// lets the shader recover how much bump detail was lost with distance and turn it into roughness, so it cannot sparkle.
/// </summary>
sealed unsafe class Materials
{
    public readonly uint Ripple, Lace, Rock, Strata, Board, BoardWear, Knit;

    public Materials()
    {
        uint a = 0, b = 0, c = 0, d = 0, e = 0;
        float[] ripple = [], lace = [], rock = [], strata = [], knit = [], board = [], wear = [];
        Parallel.Invoke(() => ripple = MakeRipple(512), () => lace = MakeLace(512), () => rock = MakeRock(512), () => strata = MakeStrata(256, 1024), () => knit = MakeKnit(128), () => (board, wear) = MakeBoard(2048, 512));
        a = Upload(ripple, 512, 512); b = Upload(lace, 512, 512, 0x881A); c = Upload(rock, 512, 512); d = Upload(strata, 256, 1024); e = Upload(knit, 128, 128);
        (Ripple, Lace, Rock, Strata, Knit) = (a, b, c, d, e); Board = Upload(board, 2048, 512); BoardWear = Upload(wear, 2048, 512);
    }

    /// <summary>Test hook: turning filtering off shows how much the distance fading matters.</summary>
    public void Filtering(bool on)
    {
        foreach (uint t in (ReadOnlySpan<uint>)[Ripple, Lace, Rock, Strata, Board, BoardWear, Knit]) { GL.BindTexture(0x0DE1, t); GL.TexParameteri(0x0DE1, 0x2801, on ? 0x2703 : 0x2601); }
    }

    public void Bind()
    {
        uint unit = 0x84C2; foreach (uint t in (ReadOnlySpan<uint>)[Ripple, Lace, Rock, Strata, Board, BoardWear, Knit]) { GL.ActiveTexture(unit++); GL.BindTexture(0x0DE1, t); }
        GL.ActiveTexture(0x84C0);
    }
    public static Prog Samplers(Prog p) => p.Set("uRipple", 2).Set("uLace", 3).Set("uRock", 4).Set("uStrata", 5).Set("uBoard", 6).Set("uWear", 7).Set("uKnit", 8).Set("uHeight", 9);

    static uint Upload(float[] px, int w, int h, int format = 0x881A)
    {
        uint t; GL.GenTextures(1, &t); GL.BindTexture(0x0DE1, t);
        fixed (float* p = px) GL.TexImage2D(0x0DE1, 0, format, w, h, 0, 0x1908, 0x1406, p);
        GL.GenerateMipmap(0x0DE1); GL.TexParameteri(0x0DE1, 0x2801, 0x2703); GL.TexParameteri(0x0DE1, 0x2800, 0x2601); GL.TexParameteri(0x0DE1, 0x84FE, 4);
        return t;
    }

    // ---- tileable noise helpers ----
    static float Hash(int x, int y, int s) { uint h = (uint)(x * 374761393 + y * 668265263 + s * 1440662683); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffffff) / 16777216f; }
    static int M(int a, int n) => ((a % n) + n) % n;
    static float Perlin(float u, float v, int px, int py, int s)
    {
        float x = u * px, y = v * py; int i = (int)MathF.Floor(x), j = (int)MathF.Floor(y); x -= i; y -= j;
        float G(int a, int b, float fx, float fy) { float t = Hash(M(a, px), M(b, py), s) * MathF.Tau; return MathF.Cos(t) * fx + MathF.Sin(t) * fy; }
        float p = x * x * x * (x * (x * 6 - 15) + 10), q = y * y * y * (y * (y * 6 - 15) + 10);
        float a0 = G(i, j, x, y), b0 = G(i + 1, j, x - 1, y), c0 = G(i, j + 1, x, y - 1), d0 = G(i + 1, j + 1, x - 1, y - 1);
        float l0 = a0 + (b0 - a0) * p, l1 = c0 + (d0 - c0) * p; return (l0 + (l1 - l0) * q) * 1.41f;
    }
    static float Fbm(float u, float v, int per, int oct, int s) { float r = 0, w = .5f; for (int o = 0; o < oct; o++) { r += Perlin(u, v, per, per, s + o) * w; w *= .5f; per *= 2; } return r; }
    static float RidgedT(float u, float v, int per, int oct, int s) { float r = 0, w = .5f, k = 1; for (int o = 0; o < oct; o++) { float n = 1 - MathF.Abs(Perlin(u, v, per, per, s + o)); n *= n * k; k = Math.Clamp(n * 1.6f, 0, 1); r += n * w; w *= .5f; per *= 2; } return r; }
    /// <summary>Distances to the nearest and second nearest scattered point, in cells.</summary>
    static (float F1, float F2) Cells(float u, float v, int n, int s)
    {
        float x = u * n, y = v * n; int i = (int)MathF.Floor(x), j = (int)MathF.Floor(y); float a = 9, b = 9;
        for (int p = -1; p < 2; p++) for (int q = -1; q < 2; q++)
        {
            float dx = i + p + Hash(M(i + p, n), M(j + q, n), s) - x, dy = j + q + Hash(M(i + p, n), M(j + q, n), s + 99) - y, d = MathF.Sqrt(dx * dx + dy * dy);
            if (d < a) { b = a; a = d; } else if (d < b) b = d;
        }
        return (a, b);
    }
    /// <summary>Turns a height map in metres into slopes and squared slope.</summary>
    static float[] Slopes(float[] h, int w, int hgt, float metresU, float metresV, Func<int, float> extra)
    {
        var o = new float[w * hgt * 4];
        Parallel.For(0, hgt, y => { for (int x = 0; x < w; x++)
        {
            int k = y * w + x; float a = (h[y * w + (x + 1) % w] - h[y * w + (x + w - 1) % w]) * w / (2 * metresU), b = (h[(y + 1) % hgt * w + x] - h[(y + hgt - 1) % hgt * w + x]) * hgt / (2 * metresV);
            o[k * 4] = a; o[k * 4 + 1] = b; o[k * 4 + 2] = a * a + b * b; o[k * 4 + 3] = extra(k);
        } });
        return o;
    }

    /// <summary>Sum of 72 tileable wavelets with a wind-driven spread. a = height.</summary>
    static float[] MakeRipple(int n)
    {
        var rnd = new Random(9); var w = new (float Kx, float Ky, float A, float P)[72];
        for (int i = 0; i < w.Length; i++)
        {
            float k = 4f * MathF.Pow(13f, i / 71f), t = .5f + ((float)rnd.NextDouble() + (float)rnd.NextDouble() - 1) * 1.7f; int kx = (int)MathF.Round(k * MathF.Cos(t)), ky = (int)MathF.Round(k * MathF.Sin(t));
            float l = MathF.Max(1, MathF.Sqrt(kx * kx + ky * ky)); w[i] = (kx * MathF.Tau, ky * MathF.Tau, .034f / MathF.Pow(l, 1.12f), (float)rnd.NextDouble() * MathF.Tau);
        }
        var h = new float[n * n];
        Parallel.For(0, n, y => { for (int x = 0; x < n; x++) { float s = 0, u = x / (float)n, v = y / (float)n; foreach (var q in w) { float c = .5f + .5f * MathF.Sin(q.Kx * u + q.Ky * v + q.P); s += q.A * (MathF.Pow(c, 1.6f) * 2 - .85f); } h[y * n + x] = s; } });
        return Slopes(h, n, n, 1, 1, k => h[k] * 6 + .5f); // slopes are for a tile one unit wide
    }

    /// <summary>r = large lace cells, g = small cells (0 on a strand, 1 in a hole), b = bubbles, a = soft noise.</summary>
    static float[] MakeLace(int n)
    {
        var o = new float[n * n * 4];
        Parallel.For(0, n, y => { for (int x = 0; x < n; x++)
        {
            float u = x / (float)n, v = y / (float)n, wx = Fbm(u, v, 5, 4, 3) * .085f, wy = Fbm(u, v, 5, 4, 23) * .085f; int k = (y * n + x) * 4;
            var a = Cells(u + wx, v + wy, 7, 1); var b = Cells(u + wx * 1.3f, v + wy * 1.3f, 19, 2); var c = Cells(u, v, 58, 3); float f = Fbm(u, v, 6, 5, 40);
            // Strands thicken and thin along their length, and some break.
            o[k] = Math.Clamp((a.F2 - a.F1) * 1.25f + MathF.Max(0, f) * .30f, 0, 1); o[k + 1] = Math.Clamp((b.F2 - b.F1) * 1.25f + MathF.Max(0, -f) * .35f, 0, 1);
            o[k + 2] = Math.Clamp(c.F1 * 1.3f, 0, 1); o[k + 3] = Math.Clamp(f * 1.2f + .5f, 0, 1);
        } });
        return o;
    }

    /// <summary>Weathered rock, 8 m tile: broken faces, cracks and grain. a = cavity (0 deep, 1 raised).</summary>
    static float[] MakeRock(int n)
    {
        var h = new float[n * n]; var cav = new float[n * n];
        Parallel.For(0, n, y => { for (int x = 0; x < n; x++)
        {
            float u = x / (float)n, v = y / (float)n, wx = Fbm(u, v, 4, 4, 7) * .10f, wy = Fbm(u, v, 4, 4, 17) * .10f; var c = Cells(u + wx, v + wy, 6, 5); var c2 = Cells(u + wx, v + wy, 17, 6);
            float crack = 1 - MathF.Min(1, (c.F2 - c.F1) * 9), crack2 = 1 - MathF.Min(1, (c2.F2 - c2.F1) * 6), r = RidgedT(u, v, 5, 6, 60), g = Fbm(u, v, 48, 3, 80);
            h[y * n + x] = .38f * r - .16f * crack - .05f * crack2 + .035f * g + .10f * c.F1; cav[y * n + x] = Math.Clamp(.35f + r * .75f - crack * .55f - crack2 * .22f + g * .25f, 0, 1);
        } });
        return Slopes(h, n, n, 8, 8, k => cav[k]);
    }

    /// <summary>Bedding planes. v runs up through 26 m of rock in uneven beds; u is 60 m along the cliff. a = bed tone.</summary>
    static float[] MakeStrata(int w, int hgt)
    {
        var rnd = new Random(21); var top = new List<float>(); var tone = new List<float>(); var hard = new List<float>(); float at = 0;
        while (at < 1) { at += (rnd.NextDouble() < .35 ? .006f + .012f * (float)rnd.NextDouble() : .022f + .06f * (float)rnd.NextDouble()); top.Add(at); tone.Add((float)rnd.NextDouble()); hard.Add((float)rnd.NextDouble()); }
        for (int i = 0; i < top.Count; i++) top[i] /= at;
        var h = new float[w * hgt]; var t = new float[w * hgt];
        Parallel.For(0, hgt, y => { for (int x = 0; x < w; x++)
        {
            float u = x / (float)w, v = (y + .5f) / hgt; v += .010f * Perlin(u, v, 4, 3, 1) + .0035f * Perlin(u, v, 17, 9, 2); v -= MathF.Floor(v);
            int i = 0; while (i < top.Count - 1 && v > top[i]) i++; float lo = i == 0 ? 0 : top[i - 1], span = top[i] - lo, f = (v - lo) / span, edge = MathF.Min(f, 1 - f) * span * 26; // metres to the joint
            float round = 1 - MathF.Exp(-edge * 7), chip = Perlin(u, v, 40, 90, 5) * .5f + .5f;
            h[y * w + x] = (.18f + .34f * hard[i]) * round + .05f * chip; t[y * w + x] = Math.Clamp(tone[i] * .85f + .10f * Perlin(u, v, 9, 200, 6), 0, 1) * (.30f + .70f * round);
        } });
        return Slopes(h, w, hgt, 60, 26, k => t[k]);
    }

    /// <summary>Neoprene jersey, 5 cm tile: rows of knit loops. a = loop height.</summary>
    static float[] MakeKnit(int n)
    {
        var h = new float[n * n];
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
        { float u = x / (float)n * 16, v = y / (float)n * 16, s = MathF.Sin(u * MathF.Tau), z = MathF.Sin((v + .22f * MathF.Abs(s)) * MathF.Tau); h[y * n + x] = .00030f * (.5f + .5f * z) * (.55f + .45f * MathF.Abs(s)); }
        return Slopes(h, n, n, .05f, .05f, k => h[k] / .0003f);
    }

    /// <summary>
    /// One unwrapped 1.9 x 0.5 m sheet for the whole board.
    /// First map: slopes, a = wax coverage. Second map: r = scratches, g = dings, b = grime, a = wax bead height.
    /// </summary>
    static (float[], float[]) MakeBoard(int w, int hgt)
    {
        const float L = 1.9f, W = .5f; var h = new float[w * hgt]; var wax = new float[w * hgt]; var wear = new float[w * hgt * 4]; var rnd = new Random(33);
        float R(float a, float b) => a + (b - a) * (float)rnd.NextDouble();
        float X(int x) => (x + .5f) / w * L - L / 2; float Z(int y) => (y + .5f) / hgt * W - W / 2;
        void Area(float cx, float cz, float r, Action<int, float, float> f)
        {
            int x0 = Math.Max(0, (int)((cx - r + L / 2) / L * w)), x1 = Math.Min(w - 1, (int)((cx + r + L / 2) / L * w)), y0 = Math.Max(0, (int)((cz - r + W / 2) / W * hgt)), y1 = Math.Min(hgt - 1, (int)((cz + r + W / 2) / W * hgt));
            for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) f(y * w + x, X(x) - cx, Z(y) - cz);
        }
        Parallel.For(0, hgt, y => { for (int x = 0; x < w; x++)
        {
            float px = X(x), pz = Z(y), u = (px + L / 2) / L, v = (pz + W / 2) / W; int k = y * w + x;
            // Wax rubbed on in circles, thick between the feet and worn thin under them.
            float area = Smooth(-.60f, -.48f, px) * Smooth(.62f, .46f, px) * Smooth(.21f, .15f, MathF.Abs(pz));
            float feet = MathF.Exp(-(Sq((px - .33f) / .13f) + Sq(pz / .09f))) + MathF.Exp(-(Sq((px + .43f) / .12f) + Sq(pz / .09f)));
            float swirl = .5f + .5f * MathF.Sin(MathF.Sqrt(Sq((px * 5.3f - MathF.Round(px * 5.3f))) + Sq((pz * 7.7f - MathF.Round(pz * 7.7f)))) * 46 + Noise.P(px * 9, pz * 9) * 4);
            float cover = Math.Clamp(area * (.80f + .55f * Noise.P(px * 7, pz * 7, 3) + .35f * Noise.P(px * 22, pz * 22, 5) + .16f * swirl - .50f * feet), 0, 1); cover = Smooth(.25f, .62f, cover);
            float bead = Bead(px * 125, pz * 125); wax[k] = cover * (.55f + .45f * bead); h[k] += cover * (.00022f + .00075f * bead); wear[k * 4 + 3] = bead * cover;
            wear[k * 4 + 2] = Math.Clamp(.5f + .7f * Noise.P(px * 3.1f, pz * 6, 9) + .3f * Noise.P(px * 14, pz * 14, 4), 0, 1);
        } });
        // Heel and knee pressure dents, clustered where the surfer stands.
        for (int i = 0; i < 46; i++)
        {
            float cx = i < 18 ? .30f + R(-.17f, .17f) : i < 32 ? -.36f + R(-.14f, .2f) : R(-.7f, .65f), cz = R(-.15f, .15f), r = R(.014f, .034f), deep = R(.0012f, .0030f), sx = R(.75f, 1.3f);
            Area(cx, cz, r * 1.8f, (k, dx, dz) => { float q = (dx * dx * sx + dz * dz / sx) / (r * r), d = MathF.Exp(-q * 1.6f) - .16f * MathF.Exp(-Sq(MathF.Sqrt(q) - 1.25f) * 14); h[k] -= deep * d; wear[k * 4 + 1] = MathF.Max(wear[k * 4 + 1], d); });
            if (i % 11 == 0) for (int s = 0; s < 6; s++) Line(cx, cz, R(0, 6.28f), r * R(.8f, 1.7f), .0007f, .9f, .0002f); // star cracks in the glass
        }
        for (int i = 0; i < 150; i++) Line(R(-.9f, .9f), R(-.23f, .23f), (rnd.NextDouble() < .7 ? R(-.22f, .22f) : R(0, 3.14f)), R(.02f, .20f), R(.0005f, .0011f), R(.25f, 1), .00010f);
        void Line(float ax, float az, float dir, float len, float half, float strength, float deep)
        {
            float bend = R(-.6f, .6f); int steps = (int)(len / .0006f);
            for (int s = 0; s < steps; s++)
            {
                float t = s / (float)steps, a = dir + bend * t; ax += MathF.Cos(a) * .0006f; az += MathF.Sin(a) * .0006f; float fade = strength * MathF.Min(1, MathF.Min(t, 1 - t) * 6);
                Area(ax, az, half * 2.2f, (k, dx, dz) => { float d = fade * MathF.Exp(-(dx * dx + dz * dz) / (half * half)); if (d > wear[k * 4]) { h[k] -= deep * (d - wear[k * 4]); wear[k * 4] = d; } });
            }
        }
        return (Slopes(h, w, hgt, L, W, k => wax[k]), wear);
        static float Sq(float v) => v * v;
        static float Smooth(float a, float b, float v) => Sim.Wave.Smooth(a, b, v);
        static float Bead(float x, float y)
        {
            int i = (int)MathF.Floor(x), j = (int)MathF.Floor(y); float best = 9;
            for (int p = -1; p < 2; p++) for (int q = -1; q < 2; q++) best = MathF.Min(best, Sq(i + p + .15f + .7f * Hash(i + p, j + q, 1) - x) + Sq(j + q + .15f + .7f * Hash(i + p, j + q, 2) - y));
            return MathF.Sqrt(MathF.Max(0, 1 - best * 2.6f));
        }
    }
}
