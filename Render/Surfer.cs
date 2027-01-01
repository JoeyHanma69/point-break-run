using System.Numerics;
using SurfGame.Sim;
namespace SurfGame.Render;

readonly record struct Part(Vector3 A, Vector3 B, float R, Vector3 Color);

/// <summary>Turns a frame into a posed skeleton and board. The box surfer and the skinned surfer share the pose.</summary>
sealed class Surfer
{
    public Matrix4x4 BoardModel; public Vector3 Fwd, Up, Side;
    public readonly List<Part> Plain = new(), Leash = new();
    public readonly Matrix4x4[] Skin = new Matrix4x4[Skeleton.Bones];
    public readonly Mesh Body, Shorts;
    readonly Motion motion = new(); readonly Ragdoll doll = new(); bool falling; Vector3 lastPos, speed, swimFront; float lastTime = -99;
    public Vector3 Middle => pose.Chest;
    public Vector3 Head => pose.Head; public Vector3 Feet => (pose.Ankle[0] + pose.Ankle[1]) / 2;
    public Vector3 Hand(int i) => pose.Hand[i];
    public string Report() => $"head {pose.Head.Y - lastPos.Y:0.00} m above board height, {Vector3.Distance(pose.Head, pose.Hip):0.00} m head to hip, {Vector3.Distance(pose.Hip, lastPos):0.0} m from start of fall";
    readonly Skeleton pose = new(); readonly Matrix4x4[] restInverse = new Matrix4x4[Skeleton.Bones];

    public Surfer()
    {
        // The skin is built in a half-crouch, so most poses only bend it a little.
        pose.Pose(Vector3.Zero, Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, .45f, 0, 0, 0);
        for (int i = 0; i < Skeleton.Bones; i++) Matrix4x4.Invert(pose.Frame[i], out restInverse[i]);
        (Body, Shorts) = Render.Body.Create(pose);
    }

    /// <summary>The board is thrown clear, rolls over once and settles on the water.</summary>
    void LooseBoard(in Frame f, float t, Func<float, float, float> surface)
    {
        float k = Wave.Smooth(0, 1.3f, t), hop = 4 * k * (1 - k); var at = Vector3.Lerp(f.Pos, Ragdoll.Flushed(f) + new Vector3(-1.5f, 0, -.8f), k); float top = surface(at.X - f.Curl, at.Z), e = .5f;
        at.Y = (top + .04f) * k + (f.Pos.Y + .3f) * (1 - k) + 1.15f * hop;
        var n = Vector3.Normalize(new Vector3(surface(at.X - e - f.Curl, at.Z) - surface(at.X + e - f.Curl, at.Z), 2 * e, surface(at.X - f.Curl, at.Z - e) - surface(at.X - f.Curl, at.Z + e)) * new Vector3(.6f, 1, .6f));
        float yaw = f.Heading + 1.1f * k + .12f * MathF.Sin(f.Time * .6f) * k; var w = new Vector3(MathF.Cos(yaw), 0, MathF.Sin(yaw)); w = Vector3.Normalize(w - n * Vector3.Dot(w, n));
        w = Vector3.Normalize(w + n * (.9f * hop + .05f * MathF.Sin(f.Time * 1.9f))); var s = Vector3.Normalize(Vector3.Cross(w, n)); var turn = Quaternion.CreateFromAxisAngle(w, MathF.Tau * k); s = Vector3.Transform(s, turn); var u = Vector3.Cross(s, w);
        Fwd = w; Up = u; Side = s; BoardModel = new(w.X, w.Y, w.Z, 0, u.X, u.Y, u.Z, 0, s.X, s.Y, s.Z, 0, at.X, at.Y, at.Z, 1);
    }

    public void Pose(in Frame f, VisualSettings v, Func<float, float, float> surface, Opening? scene)
    {
        float dt = f.Time - lastTime; bool jump = dt < 0 || dt > 1; lastTime = f.Time; if (jump) { motion.Reset(); dt = 0; speed = default; }
        if (dt > 0) speed = (f.Pos - lastPos) / dt; lastPos = f.Pos; if (speed.Length() > 20) speed = default;
        float rel = f.Pos.X - f.Curl;
        var n = f.Phase == Phase.Air ? Vector3.Normalize(new(0, 1, .15f)) : Wave.Normal(rel, f.Pos.Z);
        var flat = new Vector3(MathF.Cos(f.Heading), 0, MathF.Sin(f.Heading));
        var fw = Vector3.Normalize(flat - n * Vector3.Dot(flat, n)); var sd = Vector3.Cross(fw, n);
        bool down = f.Phase == Phase.Wipeout || (f.Phase == Phase.Finished && f.Speed < 3);
        float roll = f.Lean * .62f;
        if (f.Phase == Phase.Air) fw = Vector3.Normalize(fw + n * .22f);
        Up = Vector3.Normalize(n * MathF.Cos(roll) + sd * MathF.Sin(roll)); Fwd = fw; Side = Vector3.Normalize(Vector3.Cross(Fwd, Up)); Up = Vector3.Cross(Side, Fwd);
        Vector3 u = Up, s = Side, w = Fwd;
        var root = f.Pos + n * (.07f + MathF.Abs(roll) * .10f);
        BoardModel = new(w.X, w.Y, w.Z, 0, u.X, u.Y, u.Z, 0, s.X, s.Y, s.Z, 0, root.X, root.Y, root.Z, 1);
        if (down)
        {
            float t = f.Phase == Phase.Finished ? 9 : f.PhaseTime, q = MathF.Tau * Wave.Smooth(0, 1.2f, t); BoardModel.M42 += .34f;
            // One tumble, then treading water next to the floating board.
            root = f.Pos + new Vector3(.8f, .35f + MathF.Max(0, 1.8f * t - 2f * t * t) - 1.0f * Wave.Smooth(.5f, 1.4f, t) + .05f * MathF.Sin(f.Time * 2), 1.1f);
            w = new(MathF.Cos(q), MathF.Sin(q), 0); u = new(-MathF.Sin(q), MathF.Cos(q), 0); s = Vector3.UnitZ;
        }
        bool fall = down && v.Falls;
        if (fall && (!falling || jump))
        {
            if ((pose.Hip - f.Pos).Length() > 3) pose.Pose(f.Pos, Fwd, Up, Side, f.Crouch, f.Lean, 0, 0);
            doll.Start(pose, new(Math.Clamp(speed.X, -9, 9) * .7f, Math.Clamp(speed.Y, -3, 1), Math.Clamp(speed.Z, -5, 5) * .6f), Fwd, Side, f.Message); swimFront = default;
        }
        falling = fall;
        if (fall)
        {
            LooseBoard(f, doll.Age, surface);
            doll.Step(dt, f, f.Phase == Phase.Wipeout ? new Vector3(speed.X, 0, 0) : default, surface, Vector3.Transform(new Vector3(-.80f, .055f, 0), BoardModel));
            var rig = doll.ToRig(); float swim = Wave.Smooth(2.3f, 3.9f, doll.Age);
            if (swim > 0)
            {
                if (swimFront == default) { var flatten = Vector3.Cross(rig.Spine, rig.Axis) * new Vector3(1, 0, 1); swimFront = flatten.Length() > .2f ? Vector3.Normalize(flatten) : Vector3.UnitX; }
                var c = doll.Centre; c.Y = surface(c.X - f.Curl, c.Z); rig = Rig.Mix(rig, Rig.Tread(c, swimFront, f.Time), swim);
            }
            pose.Pose(rig); u = pose.U;
        }
        else
        {
        pose.Pose(root, w, u, s, f.Crouch, f.Lean, f.Phase == Phase.Air ? .28f : 0, MathF.Sin(f.Time * 2.3f) * .02f);
        if (v.Moving && !down) { motion.Update(f, dt); var rig = pose.ToRig(); motion.Apply(rig, f, root, w, u, s); pose.Pose(rig); }
        if (scene != null && scene.Standing < 1) pose.Pose(scene.Body(pose.ToRig(), root, w, u, s));
        }
        for (int i = 0; i < Skeleton.Bones; i++) Skin[i] = restInverse[i] * pose.Frame[i];

        Vector3 skin = new(.56f, .27f, .14f), shorts = new(.75f, .10f, .07f), cord = new(.05f, .05f, .06f); var k = pose;
        Plain.Clear(); Leash.Clear();
        void P(Vector3 a, Vector3 b, float r, Vector3 col) => Plain.Add(new(a, b, r, col));
        P(k.Hip - u * .08f, Vector3.Lerp(k.Hip, k.Chest, .25f), .15f, shorts); P(Vector3.Lerp(k.Hip, k.Chest, .25f), k.Chest + u * .08f, .16f, skin); P(k.Head - u * .1f, k.Head + u * .12f, .10f, skin);
        for (int i = 0; i < 2; i++) { P(k.HipJ[i], k.Knee[i], .07f, shorts); P(k.Knee[i], k.Ankle[i], .055f, skin); P(k.Shoulder[i], k.Elbow[i], .045f, skin); P(k.Elbow[i], k.Hand[i], .04f, skin); }

        // Leash: a slack cord from the tail plug to a cuff on the back ankle.
        Vector3 a0 = Vector3.Transform(new Vector3(-.80f, .055f, 0), BoardModel), a1 = k.Ankle[1] + (fall || scene != null ? Vector3.Zero : u * .035f - k.Toe[1] * .036f), prev = a0;
        for (int i = 1; i <= 12; i++)
        {
            float t = i / 12f; var p = Vector3.Lerp(a0, a1, t) + (Side * .10f * MathF.Sin(t * 6.283f) + Side * .05f) * MathF.Sin(t * MathF.PI) - Vector3.UnitY * (down ? .12f : .015f) * MathF.Sin(t * MathF.PI);
            Leash.Add(new(prev, p, .0055f, cord)); prev = p;
        }
        var shin = Vector3.Normalize(k.Knee[1] - k.Ankle[1]); Leash.Add(new(k.Ankle[1] + shin * .025f, k.Ankle[1] + shin * .055f, .037f, cord));
    }
}
