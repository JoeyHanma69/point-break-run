using System.Numerics;
namespace SurfGame.Sim;

/// <summary>
/// Wave shape, in a frame that travels with the wave. The crest is at z = 0, the
/// rideable face is z > 0 and the back is z &lt; 0. "rel" is distance ahead of the curl.
/// The shape depends only on (rel, z), so the renderer can bake it once and match physics exactly.
/// </summary>
public static class Wave
{
    public const float Height = 4.5f;
    /// <summary>Speed at which still water passes through the wave frame, toward -z.</summary>
    public const float Flow = 4f;

    public static float Smooth(float a, float b, float x)
    {
        float t = Math.Clamp((x - a) / (b - a), 0f, 1f);
        return t * t * (3 - 2 * t);
    }

    public static float Amplitude(float rel)
    {
        float a = rel > 0
            ? (1 - 0.55f * Smooth(12, 70, rel)) * (1 - Smooth(90, 260, rel))
            : (1 - 0.5f * Smooth(0, -14, rel)) * (1 - Smooth(-60, -220, rel));
        return Height * a;
    }

    public static float H(float rel, float z)
    {
        float a = Amplitude(rel);
        float front = 4.6f + 1.6f * Smooth(0, -14, rel);
        float bump = z < 0 ? MathF.Exp(-(z / 9f) * (z / 9f)) : MathF.Exp(-MathF.Pow(z / front, 1.5f));
        float d = (z - 10f) / 4f;
        return a * (bump - 0.08f * MathF.Exp(-d * d));
    }

    /// <summary>Returns (dh/dx, dh/dz).</summary>
    public static Vector2 Slope(float rel, float z)
    {
        const float e = 0.05f;
        return new((H(rel + e, z) - H(rel - e, z)) / (2 * e), (H(rel, z + e) - H(rel, z - e)) / (2 * e));
    }

    public static Vector3 Normal(float rel, float z)
    {
        var s = Slope(rel, z);
        return Vector3.Normalize(new(-s.X, 1, -s.Y));
    }
}
