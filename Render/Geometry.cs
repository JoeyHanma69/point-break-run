using System.Numerics;
using SurfGame.Sim;
namespace SurfGame.Render;

/// <summary>All meshes and textures are generated here; the game ships no art files.</summary>
static unsafe class Geometry
{
    static List<float> Axis(float lo, float hi, float step, float far)
    {
        var l = new List<float>();
        for (float v = lo; v <= hi + 1e-3f; v += step) l.Add(v);
        for (float s = step, v = hi; v < far; ) { s *= 1.075f; v += s; l.Add(v); }
        for (float s = step, v = lo; v > -far; ) { s *= 1.075f; v -= s; l.Insert(0, v); }
        return l;
    }

    public static uint[] GridIndex(int nx, int nz)
    {
        var id = new uint[(nx - 1) * (nz - 1) * 6]; int k = 0;
        for (int i = 0; i < nx - 1; i++) for (int j = 0; j < nz - 1; j++)
        {
            uint a = (uint)(i * nz + j), b = a + (uint)nz;
            id[k++] = a; id[k++] = b; id[k++] = a + 1; id[k++] = a + 1; id[k++] = b; id[k++] = b + 1;
        }
        return id;
    }

    public const float Thickest = 40;
    /// <summary>
    /// Metres of water that sunlight crosses to reach this part of the surface: the length of the wave body
    /// just below this height, measured level, along the direction of the low sun. Short at the crest, long at the base.
    /// </summary>
    static float Thickness(float x, float z)
    {
        if (MathF.Abs(x) > 270 || MathF.Abs(z) > 30) return Thickest;
        float level = Wave.H(x, z) - .15f, dx = Renderer.LowSun.X, dz = Renderer.LowSun.Z, flat = MathF.Sqrt(dx * dx + dz * dz), total = 0; dx /= flat; dz /= flat;
        for (int side = -1; side < 2; side += 2)
        {
            float above = .15f;
            for (float s = .25f; ; s += .25f)
            {
                float now = Wave.H(x + dx * s * side, z + dz * s * side) - level;
                if (now <= 0) { total += s - .25f * now / (now - above); break; }
                if (s >= Thickest) return Thickest; above = now;
            }
        }
        return MathF.Min(total, Thickest);
    }

    /// <summary>Same triangles as GridIndex, ordered from the camera side (high z) backwards, so the wave hides the sea behind it before that sea is shaded.</summary>
    static uint[] NearFirst(int nx, int nz)
    {
        var grid = GridIndex(nx, nz); var id = new uint[grid.Length]; int k = 0;
        for (int j = nz - 2; j >= 0; j--) for (int i = 0; i < nx - 1; i++) { Array.Copy(grid, (i * (nz - 1) + j) * 6, id, k, 6); k += 6; }
        return id;
    }

    /// <summary>Baked straight from Wave.H, so what you see is what the board rides on.</summary>
    public static Mesh Water(bool shaped)
    {
        var xs = Axis(-18, 26, 0.25f, 4200); var zs = Axis(-5, 13, 0.2f, 4200);
        var d = new float[xs.Count * zs.Count * 8];
        Parallel.For(0, xs.Count, i => { int k = i * zs.Count * 8; float x = xs[i]; foreach (float z in zs)
        {
            const float e = .05f; Func<float, float, float> h = shaped ? WaveShape.Surface : Wave.H;
            var n = Vector3.Normalize(new(-(h(x + e, z) - h(x - e, z)) / (2 * e), 1, -(h(x, z + e) - h(x, z - e)) / (2 * e)));
            d[k++] = x; d[k++] = h(x, z); d[k++] = z; d[k++] = n.X; d[k++] = n.Y; d[k++] = n.Z; d[k++] = -1; d[k++] = Thickness(x, z);
        } });
        return new(d, NearFirst(xs.Count, zs.Count), 3, 3, 1, 1);
    }

    static void Tri(List<float> l, Vector3 a, Vector3 b, Vector3 c, Vector3 col)
    {
        var n = Vector3.Cross(b - a, c - a); n = n.LengthSquared() > 1e-14f ? Vector3.Normalize(n) : Vector3.UnitY;
        foreach (var p in (ReadOnlySpan<Vector3>)[a, b, c]) l.AddRange([p.X, p.Y, p.Z, n.X, n.Y, n.Z, col.X, col.Y, col.Z]);
    }
    static void Quad(List<float> l, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 col) { Tri(l, a, b, c, col); Tri(l, a, c, d, col); }

    public static Mesh Cube()
    {
        var l = new List<float>();
        foreach (var n in (ReadOnlySpan<Vector3>)[Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitX, -Vector3.UnitY, -Vector3.UnitZ])
        {
            var u = new Vector3(n.Y, n.Z, n.X); var w = Vector3.Cross(n, u);
            Quad(l, (n - u - w) * .5f, (n + u - w) * .5f, (n + u + w) * .5f, (n - u + w) * .5f, Vector3.One);
        }
        return new(l.ToArray(), null, 3, 3, 3);
    }

    /// <summary>Unit capsule: aPos is the direction on the sphere, aNrm.x says which end it belongs to.</summary>
    public static Mesh Capsule()
    {
        const int seg = 20, rings = 14; var d = new List<float>();
        for (int r = 0; r < rings; r++) for (int s = 0; s <= seg; s++)
        {
            int half = rings / 2; bool end = r >= half;
            float lat = end ? (r - half) / (half - 1f) * MathF.PI / 2 : (r / (half - 1f) - 1) * MathF.PI / 2;
            float a = s * MathF.Tau / seg;
            d.AddRange([MathF.Cos(lat) * MathF.Cos(a), MathF.Sin(lat), MathF.Cos(lat) * MathF.Sin(a), end ? 1 : 0, 0, 0, 1, 1, 1]);
        }
        return new(d.ToArray(), GridIndex(rings, seg + 1), 3, 3, 3);
    }

    static float Curve(float t, params (float T, float V)[] k)
    {
        int i = 0; while (i < k.Length - 2 && t > k[i + 1].T) i++;
        float Slope(int j) => j <= 0 || j >= k.Length - 1 ? (k[Math.Min(j + 1, k.Length - 1)].V - k[Math.Max(j - 1, 0)].V) / (k[Math.Min(j + 1, k.Length - 1)].T - k[Math.Max(j - 1, 0)].T) : (k[j + 1].V - k[j - 1].V) / (k[j + 1].T - k[j - 1].T);
        float h = k[i + 1].T - k[i].T, u = (t - k[i].T) / h, u2 = u * u, u3 = u2 * u;
        return k[i].V * (2 * u3 - 3 * u2 + 1) + Slope(i) * h * (u3 - 2 * u2 + u) + k[i + 1].V * (3 * u2 - 2 * u3) + Slope(i + 1) * h * (u3 - u2);
    }

    /// <summary>Emits a smooth surface patch with one flat colour per cell.</summary>
    static void Patch(List<float> l, int nu, int nv, Func<float, float, Vector3> at, Func<float, float, Vector3> paint, bool flip = false)
    {
        Vector3 Normal(float u, float v)
        {
            const float e = .004f; var n = Vector3.Cross(at(u, MathF.Min(1, v + e)) - at(u, MathF.Max(0, v - e)), at(MathF.Min(1, u + e), v) - at(MathF.Max(0, u - e), v));
            n = n.LengthSquared() > 1e-16f ? Vector3.Normalize(n) : Vector3.UnitY; return flip ? -n : n;
        }
        for (int i = 0; i < nu; i++) for (int j = 0; j < nv; j++)
        {
            var c = paint((i + .5f) / nu, (j + .5f) / nv);
            foreach (var (a, b) in (ReadOnlySpan<(int, int)>)[(0, 0), (1, 0), (1, 1), (0, 0), (1, 1), (0, 1)])
            { float u = (i + a) / (float)nu, v = (j + b) / (float)nv; var p = at(u, v); var n = Normal(u, v); l.AddRange([p.X, p.Y, p.Z, n.X, n.Y, n.Z, c.X, c.Y, c.Z]); }
        }
    }

    /// <summary>Shortboard, 1.86 m: tapered outline, nose and tail lift, domed deck, single concave, foiled rails, three raked fins.</summary>
    public static Mesh Board()
    {
        var l = new List<float>(); const float len = 1.86f;
        Vector3 white = new(.88f, .87f, .82f), red = new(.90f, .25f, .10f), amber = new(.95f, .60f, .12f), dark = new(.10f, .11f, .13f), wood = new(.34f, .24f, .15f);
        // t runs tail (0) to nose (1).
        static float Half(float t) => t > .93f ? .098f * MathF.Pow(MathF.Max(0, (1 - t) / .07f), .62f)
            : Curve(t, (0, .070f), (.03f, .100f), (.12f, .152f), (.30f, .216f), (.52f, .243f), (.70f, .219f), (.84f, .160f), (.93f, .098f), (1, .035f));
        static float Rocker(float t) => .150f * MathF.Pow(MathF.Max(0, (t - .45f) / .55f), 2.5f) + .052f * MathF.Pow(MathF.Max(0, (.42f - t) / .42f), 2.2f);
        static float Thick(float t) => .032f * Curve(t, (0, .34f), (.12f, .70f), (.40f, 1), (.62f, .98f), (.88f, .62f), (1, .16f));
        static Vector3 Skin(float t, float v, int side)
        {
            float u = v * 2 - 1, a = MathF.Sin(u * MathF.PI / 2), edge = MathF.Sqrt(MathF.Max(0, 1 - a * a)), h = Thick(t);
            float y = side > 0 ? h * MathF.Pow(edge, .72f) : -h * .72f * MathF.Pow(edge, .5f) + .007f * (1 - a * a) * MathF.Sin(MathF.PI * t);
            return new((t - .5f) * len, Rocker(t) + y, a * Half(t));
        }
        Vector3 Deck(float t, float v)
        {
            if (t > .035f && t < .185f && MathF.Abs(v * 2 - 1) < .62f) return dark; // traction pad
            if (MathF.Abs(v - .5f) < .01f) return wood;
            float s = t; return s > .70f && s < .745f ? red : s > .76f && s < .78f ? amber : white;
        }
        Patch(l, 96, 41, (t, v) => Skin(t, v, 1), Deck);
        Patch(l, 96, 40, (t, v) => Skin(t, v, -1), (t, v) => MathF.Abs(v * 2 - 1) > .62f ? red : white, true);
        Patch(l, 2, 24, (q, v) => Vector3.Lerp(Skin(0, v, -1), Skin(0, v, 1), q), (_, _) => white);
        Patch(l, 6, 24, (q, v) => { float t = .036f + .022f * q; var p = Skin(t, v * .7f + .15f, 1); p.Y += .022f * MathF.Sin(MathF.PI * MathF.Pow(q, 1.6f)); return p; }, (_, _) => dark); // kick

        // Fins: curved leading edge, raked tip, foiled thickness. The side pair toes in and leans out.
        void Fin(float x, float z, float size, float toe, float cant)
        {
            float t0 = x / len + .5f, foot = Rocker(t0) - Thick(t0) * .55f;
            Vector3 At(float q, float v, int s)
            {
                float lead = .058f - .118f * MathF.Pow(q, 1.5f) - .008f * q, trail = -.056f - .052f * MathF.Pow(q, .85f) + .030f * MathF.Sin(MathF.PI * q) * (1 - q), close = MathF.Sqrt(MathF.Max(0, 1 - MathF.Pow(q, 5)));
                float mid = (lead + trail) / 2, cx = mid + (v - .5f) * (trail - lead) * -1 * MathF.Max(.02f, close), foil = .0046f * (1 - .75f * q) * MathF.Pow(MathF.Sin(MathF.PI * MathF.Pow(1 - v, .7f)), .8f) * s;
                float px = cx * size, py = -.118f * q * size, pz = foil + -py * cant; float c = MathF.Cos(toe), sn = MathF.Sin(toe);
                return new(x + px * c - pz * sn, foot + py, z + px * sn + pz * c);
            }
            Patch(l, 12, 10, (q, v) => At(q, v, 1), (_, _) => dark); Patch(l, 12, 10, (q, v) => At(q, v, -1), (_, _) => dark, true);
        }
        Fin(-.795f, 0, 1f, 0, 0); Fin(-.625f, .128f, 1.02f, -.055f, .12f); Fin(-.625f, -.128f, 1.02f, .055f, -.12f);
        return new(l.ToArray(), null, 3, 3, 3);
    }

    static float Hash(int x, int y) { uint h = (uint)(x * 374761393 + y * 668265263); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffffff) / 16777215f; }
    public static void Palm(List<float> l, Random rnd, Vector3 b, float h)
    {
        float dir = (float)rnd.NextDouble() * 6.28f, bend = h * .28f; var p0 = b; var bark = new Vector3(.17f, .12f, .08f);
        var lean = new Vector3(MathF.Cos(dir), 0, MathF.Sin(dir));
        for (int i = 1; i <= 6; i++)
        {
            float t = i / 6f; var p1 = b + lean * bend * t * t + Vector3.UnitY * h * t; float r = .24f - .11f * t;
            for (int s = 0; s < 5; s++)
            {
                float a0 = s * 1.2566f, a1 = a0 + 1.2566f;
                Vector3 u = new(MathF.Cos(a0) * r, 0, MathF.Sin(a0) * r), w = new(MathF.Cos(a1) * r, 0, MathF.Sin(a1) * r);
                Quad(l, p0 + u, p0 + w, p1 + w, p1 + u, bark);
            }
            p0 = p1;
        }
        int count = 15;
        for (int f = 0; f < count; f++)
        {
            float a = f * 6.283f / count + (float)rnd.NextDouble() * .3f, len = h * (.36f + .1f * (float)rnd.NextDouble()), up = .25f + .55f * (f % 3) / 2f;
            Vector3 o = new(MathF.Cos(a), 0, MathF.Sin(a)), side = new(-o.Z, 0, o.X), prev = p0;
            var col = Vector3.Lerp(new(.04f, .10f, .02f), new(.12f, .19f, .04f), (float)rnd.NextDouble());
            for (int s = 1; s <= 6; s++)
            {
                float t = s / 6f, wa = .55f * MathF.Sin(MathF.PI * MathF.Min(1, (t - .1667f) * .8f + .2f)), wb = s == 6 ? 0 : .55f * MathF.Sin(MathF.PI * MathF.Min(1, t * .8f + .2f));
                var q = p0 + o * len * t + Vector3.UnitY * (up * len * t - len * 1.05f * t * t);
                var droop = Vector3.UnitY * -.35f;
                Quad(l, prev, q, q + (side + droop) * wb, prev + (side + droop) * wa, col);
                Quad(l, prev, prev + (-side + droop) * wa, q + (-side + droop) * wb, q, col);
                prev = q;
            }
        }
    }

    /// <summary>Tileable texture: xy = slope, z = height, w = web-shaped foam pattern.</summary>
    /// <summary>Colour texture, plus its height channel alone in a smaller format that reads faster.</summary>
    public static (uint Noise, uint Height) NoiseTexture()
    {
        const int n = 512; var h = new float[n * n]; var px = new float[n * n * 4];
        static float Grad(int ix, int iy, float fx, float fy, int per, int o)
        {
            float a = Hash(((ix % per) + per) % per + o * 57, ((iy % per) + per) % per + o * 131) * MathF.Tau;
            return MathF.Cos(a) * fx + MathF.Sin(a) * fy;
        }
        static float Perlin(float x, float y, int per, int o)
        {
            int i = (int)MathF.Floor(x), j = (int)MathF.Floor(y); float u = x - i, v = y - j;
            float s = u * u * u * (u * (u * 6 - 15) + 10), t = v * v * v * (v * (v * 6 - 15) + 10);
            float a = Grad(i, j, u, v, per, o), b = Grad(i + 1, j, u - 1, v, per, o), c = Grad(i, j + 1, u, v - 1, per, o), d = Grad(i + 1, j + 1, u - 1, v - 1, per, o);
            return a + (b - a) * s + (c - a + (a - b - c + d) * s) * t;
        }
        Parallel.For(0, n, y =>
        {
            for (int x = 0; x < n; x++)
            {
                float sum = 0, w = .5f; int per = 6;
                for (int o = 0; o < 6; o++) { sum += Perlin(x * per / (float)n, y * per / (float)n, per, o) * w; w *= .52f; per *= 2; }
                h[y * n + x] = sum;
            }
        });
        const int cells = 14;
        Parallel.For(0, n, y =>
        {
            for (int x = 0; x < n; x++)
            {
                int k = (y * n + x) * 4; float c = h[y * n + x];
                float gx = h[y * n + (x + 1) % n] - h[y * n + (x + n - 1) % n], gy = h[(y + 1) % n * n + x] - h[(y + n - 1) % n * n + x];
                float u = x * cells / (float)n + c * 1.6f, v = y * cells / (float)n + gx * 6, f1 = 9, f2 = 9; int cx = (int)MathF.Floor(u), cy = (int)MathF.Floor(v);
                for (int i = -1; i < 2; i++) for (int j = -1; j < 2; j++)
                {
                    int wx = (cx + i + cells * 2) % cells, wy = (cy + j + cells * 2) % cells;
                    float dx = cx + i + Hash(wx + 900, wy) - u, dy = cy + j + Hash(wx, wy + 700) - v, q = MathF.Sqrt(dx * dx + dy * dy);
                    if (q < f1) { f2 = f1; f1 = q; } else if (q < f2) f2 = q;
                }
                px[k] = gx * 22; px[k + 1] = gy * 22; px[k + 2] = Math.Clamp(c * 1.25f + .5f, 0, 1); px[k + 3] = Math.Clamp(1 - (f2 - f1) * 1.5f, 0, 1);
            }
        });
        uint t; GL.GenTextures(1, &t); GL.BindTexture(0x0DE1, t);
        fixed (float* p = px) GL.TexImage2D(0x0DE1, 0, 0x881A, n, n, 0, 0x1908, 0x1406, p);
        GL.GenerateMipmap(0x0DE1);
        GL.TexParameteri(0x0DE1, 0x2801, 0x2703); GL.TexParameteri(0x0DE1, 0x2800, 0x2601); GL.TexParameteri(0x0DE1, 0x84FE, 8);
        var tall = new float[n * n]; for (int i = 0; i < tall.Length; i++) tall[i] = px[i * 4 + 2];
        uint g; GL.GenTextures(1, &g); GL.BindTexture(0x0DE1, g);
        fixed (float* p = tall) GL.TexImage2D(0x0DE1, 0, 0x822A, n, n, 0, 0x1903, 0x1406, p);
        GL.GenerateMipmap(0x0DE1);
        GL.TexParameteri(0x0DE1, 0x2801, 0x2703); GL.TexParameteri(0x0DE1, 0x2800, 0x2601); GL.TexParameteri(0x0DE1, 0x84FE, 8);
        return (t, g);
    }
}
