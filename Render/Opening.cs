using System.Numerics;
using SurfGame.Sim;
namespace SurfGame.Render;

public enum Scenes { Title, Welcome, Paddle, Done }

/// <summary>
/// What plays before the ride: title card, welcome page, then the paddle-out that ends exactly on the game's first frame.
/// It makes its own frames to draw. The player's game is not stepped until the screen is Done.
/// </summary>
public sealed class Opening
{
    public const float Length = 14, TitleTime = 6.5f; const int Rate = 120, Steps = (int)(Length * Rate); const float StandUp = 11.9f;
    static readonly Vector3[] path = new Vector3[Steps + 1]; static readonly float[] strokes = new float[Steps + 1];
    readonly Simulation backdrop = new(); readonly Bot bot = new(); readonly Frame first; double owed; Scenes? next; float veilSpeed = -1.6f;

    public Scenes Screen { get; private set; } public float Clock { get; private set; } public float Veil { get; private set; } = 1; public Frame Frame { get; private set; }
    public bool Active => Screen != Scenes.Done;
    /// <summary>Water speed past the camera: still while waiting, the game's own speed otherwise.</summary>
    internal float Flow => Screen == Scenes.Welcome ? 0 : Wave.Flow;
    internal float Standing => Screen switch { Scenes.Welcome => 0, Scenes.Paddle => S(StandUp + .5f, StandUp + 1.0f, Clock), _ => 1 };
    internal float Paddling => Screen == Scenes.Paddle ? Power(Clock) * (1 - S(StandUp - .1f, StandUp, Clock)) * S(.9f, 1.4f, Clock) : 0;

    static float S(float a, float b, float x) => Wave.Smooth(a, b, x);
    static float Power(float t) => 1 - S(4.9f, 5.5f, t) * S(7.2f, 6.7f, t);
    static float Heading(float t) => -.75f + 1.5f * S(6.9f, 9f, t) - .65f * S(StandUp + .2f, 13.7f, t);

    static Opening()
    {
        // Worked backwards from the first frame of the ride, so the join is exact.
        var p = new Vector3(9, 0, 4); path[Steps] = p;
        for (int i = Steps - 1; i >= 0; i--)
        {
            float t = (i + .5f) / Rate, ride = S(StandUp - .3f, Length, t);
            float vx = 1.1f * (1 - S(5, 5.6f, t) * S(7.4f, 6.8f, t)) + 1.3f * S(9, 11, t) + 7.6f * ride;
            float vz = -5f + 1.0f * S(4.9f, 5.6f, t) + 1.5f * S(7, 9, t) + 1.1f * S(9.5f, 11.6f, t) + 3.0f * S(StandUp, 13f, t) - 1.2f * S(13, 14, t);
            p.X -= vx / Rate; p.Z -= vz / Rate; path[i] = p;
        }
        for (int i = 1; i <= Steps; i++) { float t = i / (float)Rate; strokes[i] = strokes[i - 1] + MathF.Tau * Power(t) * (.72f + .85f * S(8.8f, 10, t)) / Rate; }
    }

    public Opening(Scenes start = Scenes.Title)
    {
        first = new Simulation().Snapshot(); Screen = start; backdrop.Step(new(0, false, false, false, true)); for (int i = 0; i < 240; i++) backdrop.Step(bot.Next(backdrop.Snapshot())); Compose();
    }

    /// <summary>Any key: on to the next screen, through a short fade.</summary>
    public void Advance() { if (next == null && Active) { next = Screen + 1; veilSpeed = Screen == Scenes.Paddle ? 5 : 3; } }

    public void Update(double dt)
    {
        Clock += (float)dt; Veil = Math.Clamp(Veil + veilSpeed * (float)dt, 0, 1);
        if (next == null && Screen == Scenes.Title && Clock > TitleTime) Advance();
        if (next is { } n && Veil >= 1) { Screen = n; Clock = 0; next = null; veilSpeed = -2; }
        if (Screen == Scenes.Paddle && Clock >= Length) { Screen = Scenes.Done; next = null; veilSpeed = -2; }
        if (Screen == Scenes.Title) for (owed += dt; owed >= Simulation.Dt; owed -= Simulation.Dt) backdrop.Step(bot.Next(backdrop.Snapshot()));
        Compose();
    }
    /// <summary>For tests: jump to a moment of the current screen.</summary>
    public void Seek(float t) { Clock = t; Veil = 0; Compose(); }

    void Compose()
    {
        if (Screen == Scenes.Title)
        {
            var f = backdrop.Snapshot(); float k = S(0, TitleTime, Clock); var p = f.Pos;
            Frame = f with { CamPos = new(p.X - 3.4f + 1.4f * k, 1.5f + .5f * k, p.Z * .3f + 8.2f - 1.0f * k), CamTarget = new(p.X + 2.6f, p.Y * .5f + 1.55f, p.Z * .6f - 1f) }; return;
        }
        if (Screen == Scenes.Done) { Frame = first; return; }
        bool wait = Screen == Scenes.Welcome; float t = wait ? 0 : Math.Clamp(Clock, 0, Length), at = t * Rate; int i = Math.Min((int)at, Steps - 1);
        var pos = Vector3.Lerp(path[i], path[i + 1], at - i); float s = t / Length, rel = 9 + 190 * (1 - s) * (1 - s), curl = pos.X - rel, head = Heading(t);
        pos.Y = Wave.H(rel, pos.Z) + (1 - S(StandUp, StandUp + 1, t)) * .02f * MathF.Sin(Clock * 1.9f);
        Vector3 cam, look;
        if (wait) { float a = .5f * MathF.Sin(Clock * .11f); cam = pos + new Vector3(-.9f + a, 1.15f + .06f * MathF.Sin(Clock * .5f), 3.9f); look = pos + new Vector3(-1.15f, .75f, 0); }
        else
        {
            var keys = new (float T, Vector3 Cam, Vector3 Look)[] { (0, new(1.7f, .85f, 2.6f), new(-.3f, .35f, -.3f)), (4.6f, new(.9f, 1.15f, 3.9f), new(-.5f, .75f, -1.6f)), (7.5f, new(-2.4f, 1.7f, 6.6f), new(-.1f, 1.3f, -3f)), (10.5f, new(-4.6f, 1.5f, 7.0f), new(2.2f, .9f, -1.5f)), (Length, first.CamPos - first.Pos, first.CamTarget - first.Pos) };
            int k = 0; while (k < keys.Length - 2 && t > keys[k + 1].T) k++; float q = S(keys[k].T, keys[k + 1].T, t); cam = pos + Vector3.Lerp(keys[k].Cam, keys[k + 1].Cam, q); look = pos + Vector3.Lerp(keys[k].Look, keys[k + 1].Look, q);
        }
        cam.Y = MathF.Max(cam.Y, Wave.H(cam.X - curl, cam.Z) + .7f);
        Frame = first with { Time = wait ? Clock : Clock - Length, Pos = pos, Heading = head, Curl = curl, Speed = 2, CamPos = cam, CamTarget = look };
    }

    internal Rig Body(Rig standing, Vector3 root, Vector3 w, Vector3 u, Vector3 s)
    {
        var sit = Rig.Sit(root, w, u, s, Clock); if (Screen != Scenes.Paddle) return sit;
        float t = Clock; int i = Math.Clamp((int)(t * Rate), 0, Steps);
        var lie = Rig.Mix(sit, Rig.Prone(root, w, u, s, strokes[i], S(4.9f, 5.7f, t) * S(8.6f, 7.4f, t), Power(t)), S(.1f, 1.2f, t)); if (t < StandUp - .25f) return lie;
        var push = Rig.PushUp(root, w, u, s, S(StandUp + .1f, StandUp + .5f, t));
        return Rig.Mix(Rig.Mix(lie, push, S(StandUp - .2f, StandUp + .1f, t)), standing, Standing);
    }
}
