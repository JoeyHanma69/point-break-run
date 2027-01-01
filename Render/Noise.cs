namespace SurfGame.Render;

/// <summary>Gradient noise and the fractal variants used to shape geometry.</summary>
static class Noise
{
    static float Grad(int x, int y, int z, float fx, float fy, float fz)
    {
        uint h = (uint)(x * 374761393 + y * 668265263 + z * 1440662683); h = (h ^ (h >> 13)) * 1274126177; h ^= h >> 16;
        float u = (h & 15) < 8 ? fx : fy, v = (h & 15) < 4 ? fy : (h & 15) is 12 or 14 ? fx : fz;
        return ((h & 1) == 0 ? u : -u) + ((h & 2) == 0 ? v : -v);
    }

    /// <summary>Roughly -1 to 1.</summary>
    public static float P(float x, float y = 0.37f, float z = 0.71f)
    {
        int i = (int)MathF.Floor(x), j = (int)MathF.Floor(y), k = (int)MathF.Floor(z); x -= i; y -= j; z -= k;
        float u = x * x * x * (x * (x * 6 - 15) + 10), v = y * y * y * (y * (y * 6 - 15) + 10), w = z * z * z * (z * (z * 6 - 15) + 10);
        static float L(float a, float b, float t) => a + (b - a) * t;
        return L(L(L(Grad(i, j, k, x, y, z), Grad(i + 1, j, k, x - 1, y, z), u), L(Grad(i, j + 1, k, x, y - 1, z), Grad(i + 1, j + 1, k, x - 1, y - 1, z), u), v),
                 L(L(Grad(i, j, k + 1, x, y, z - 1), Grad(i + 1, j, k + 1, x - 1, y, z - 1), u), L(Grad(i, j + 1, k + 1, x, y - 1, z - 1), Grad(i + 1, j + 1, k + 1, x - 1, y - 1, z - 1), u), v), w);
    }

    /// <summary>Ridged multifractal, 0 to about 1: sharp crests, and each octave is strongest on the ridges of the last.</summary>
    public static float Ridged(float x, float y, float z, int octaves)
    {
        float sum = 0, amp = .5f, weight = 1, total = 0;
        for (int o = 0; o < octaves; o++)
        {
            float r = 1 - MathF.Abs(P(x, y, z)); r *= r * weight; weight = Math.Clamp(r * 1.8f, 0, 1);
            sum += r * amp; total += amp; amp *= .5f; x = x * 2.03f + 17.1f; y = y * 2.03f + 5.3f; z = z * 2.03f + 9.7f;
        }
        return sum / total;
    }

    /// <summary>Rounded lumps with sharp creases between them, 0 to about 1. Used for churning whitewater.</summary>
    public static float Billow(float x, float y, float z, int octaves)
    {
        float sum = 0, amp = .55f;
        for (int o = 0; o < octaves; o++) { sum += MathF.Min(1, MathF.Abs(P(x, y, z)) * 1.7f) * amp; amp *= .48f; x = x * 2.1f + 3.1f; y = y * 2.1f + 8.3f; z = z * 2.1f + 1.7f; }
        return sum;
    }
}
