using System.Numerics;
using SurfGame.Sim;
namespace SurfGame.Render;

/// <summary>
/// Spray and mist that live entirely on the graphics card. Each frame a vertex shader moves every particle and writes the
/// result to a second buffer (transform feedback, core in OpenGL 3.3); nothing is read back. The processor only decides how
/// many to release and hands over where the board and the wave are. Drawing only: nothing here reaches the simulation.
/// </summary>
sealed unsafe class Particles
{
    public enum Kind { Rail, Takeoff, Landing, Fall, Lip, Impact, LeftHand, RightHand }
    public const int Kinds = 8, Floats = 12, Drops = 16384, Mists = 4096;

    /// <summary>A ring of particles in two buffers that swap roles every frame.</summary>
    sealed class Pool
    {
        public readonly int Size; readonly uint[] buf = new uint[2], move = new uint[2], show = new uint[2]; int front, next;
        public readonly float[] Debt = new float[Kinds], Burst = new float[Kinds]; public readonly int[] First = new int[Kinds], Number = new int[Kinds];
        public Pool(int size)
        {
            Size = size;
            for (int i = 0; i < 2; i++)
            {
                uint b; GL.GenBuffers(1, &b); buf[i] = b;
                for (int pass = 0; pass < 2; pass++)
                {
                    uint a; GL.GenVertexArrays(1, &a); (pass == 0 ? move : show)[i] = a; GL.BindVertexArray(a); GL.BindBuffer(0x8892, b);
                    for (uint k = 0; k < 3; k++) { GL.EnableVertexAttribArray(k); GL.VertexAttribPointer(k, 4, 0x1406, 0, Floats * 4, (void*)(nint)(k * 16)); GL.VertexAttribDivisor(k, (uint)pass); }
                }
            }
            Clear();
        }
        public void Clear()
        {
            var zero = new float[Size * Floats]; fixed (float* p = zero) foreach (uint b in buf) { GL.BindBuffer(0x8892, b); GL.BufferData(0x8892, zero.Length * 4, p, 0x88EA); }
            Array.Clear(Debt); Array.Clear(Burst); next = 0;
        }
        /// <summary>Hands out the next slots of the ring to every source that is due.</summary>
        public void Share(ReadOnlySpan<float> rate, float dt)
        {
            for (int k = 0; k < Kinds; k++)
            {
                Debt[k] += rate[k] * dt + Burst[k]; Burst[k] = 0; int n = Math.Min((int)Debt[k], Size / 4); Debt[k] -= (int)Debt[k];
                First[k] = next; Number[k] = n; next = (next + n) % Size;
            }
        }
        public void Step()
        {
            GL.BindVertexArray(move[front]); GL.BindBufferBase(0x8C8E, 0, buf[1 - front]);
            GL.BeginTransformFeedback(0); GL.DrawArrays(0, 0, Size); GL.EndTransformFeedback(); GL.BindBufferBase(0x8C8E, 0, 0); front = 1 - front;
        }
        public void Draw() { GL.BindVertexArray(show[front]); GL.DrawArraysInstanced(5, 0, 4, Size); }
        public float[] Read() { var d = new float[Size * Floats]; GL.BindBuffer(0x8892, buf[front]); fixed (float* p = d) GL.GetBufferSubData(0x8892, 0, d.Length * 4, p); return d; }
    }

    readonly Prog move, draw; readonly Pool drops = new(Drops), mist = new(Mists);
    Vector3 lastPos; float lastHeading, lastTime = -99, turn; Phase last; int frame;
    /// <summary>Strength of the turn, from -1 to 1 or a little beyond: sideways pull on the board, about 3 g being 1.</summary>
    public float Turn => turn;
    /// <summary>For tests only: switches off the thinning in front of the surfer.</summary>
    public bool Thin = true;
    /// <summary>How many of each kind were released by the last update: drops, then mist.</summary>
    public (int[] Drops, int[] Mist) Released => (drops.Number, mist.Number);

    public Particles()
    {
        move = new("particle motion", ParticleShaders.MoveVs, "out vec4 o; void main(){ o=vec4(0.); }", "oA", "oB", "oC");
        draw = new("particles", ParticleShaders.DrawVs, ParticleShaders.DrawFs);
    }

    public void Clear() { drops.Clear(); mist.Clear(); turn = 0; last = Phase.Ready; lastTime = -99; }

    public void Update(in Frame f, Surfer s, float dt, bool shaped, float flow, Opening? scene)
    {
        if (dt <= 0) return; bool fresh = f.Time - lastTime > .25f; dt = MathF.Min(dt, .05f);
        var from = fresh ? f.Pos : lastPos; var v = (f.Pos - from) / dt; if (v.Length() > 25) { v = default; from = f.Pos; }
        // How hard the board is turning is measured from its path: speed times rate of turn is the sideways pull.
        float pull = fresh || f.Phase != Phase.Riding || last != Phase.Riding ? 0 : f.Speed * Simulation.Wrap(f.Heading - lastHeading) / dt / 30;
        turn += (Math.Clamp(pull, -1.4f, 1.4f) - turn) * (1 - MathF.Exp(-dt * 16)); if (f.Phase != Phase.Riding) turn = 0;

        Span<float> d = stackalloc float[Kinds], m = stackalloc float[Kinds]; float hard = MathF.Abs(turn);
        d[(int)Kind.Rail] = 6500 * hard; m[(int)Kind.Rail] = 480 * hard;
        d[(int)Kind.Lip] = 260; m[(int)Kind.Lip] = 520; d[(int)Kind.Impact] = 420; m[(int)Kind.Impact] = 210;
        if (scene is { Paddling: > 0 }) for (int i = 0; i < 2; i++) { var h = s.Hand(i); float deep = Wave.H(h.X - f.Curl, h.Z) - h.Y; if (deep is > -.02f and < .28f) d[(int)Kind.LeftHand + i] = 110; }

        // Bursts. Each grows with how fast the board leaves or meets the water.
        void Burst(Kind k, float strength, int dropCount, int mistCount) { drops.Burst[(int)k] += dropCount * strength; mist.Burst[(int)k] += mistCount * strength; power[(int)k] = strength; }
        if (f.Phase != last)
        {
            if (f.Phase == Phase.Air) Burst(Kind.Takeoff, Math.Clamp(v.Y / 6, .45f, 1.3f), 900, 90);
            else if (f.Phase == Phase.Riding && last == Phase.Air) Burst(Kind.Landing, Math.Clamp(-fall / 7, .45f, 1.4f), 1100, 110);
            else if (f.Phase == Phase.Riding && f.RideTime < .2f) Burst(Kind.Takeoff, .4f, 900, 90); // dropping in at the start
            else if (f.Phase == Phase.Wipeout) Burst(Kind.Fall, 1, 1700, 170);
        }
        fall = v.Y; last = f.Phase; drops.Share(d, dt); mist.Share(m, dt);

        move.Use().Set("uNoise", 0).Set("uDt", dt).Set("uTime", f.Time).Set("uCurl", f.Curl).Set("uFlow", flow).Set("uShape", shaped).Set("uFrame", ++frame).Set("uTurn", turn).Set("uSpeed", f.Speed)
            .Set("uFrom", from).Set("uTo", f.Pos).Set("uVel", v).Set("uFwd", s.Fwd).Set("uSide", s.Side).Set("uUp", s.Up).Set("uHand[0]", s.Hand(0)).Set("uHand[1]", s.Hand(1));
        GL.Enable(0x8C89);
        foreach (var p in new[] { drops, mist })
        {
            move.Set("uMist", p == mist).Set("uSize", p.Size); for (int k = 0; k < Kinds; k++) move.Set(names[k], new Vector3(p.First[k], p.Number[k], power[k]));
            p.Step();
        }
        GL.Disable(0x8C89); lastPos = f.Pos; lastHeading = f.Heading; lastTime = f.Time;
    }
    float fall; readonly float[] power = new float[Kinds]; static readonly string[] names = Enumerable.Range(0, Kinds).Select(i => $"uFrom8[{i}]").ToArray();

    /// <summary>Mist first, then the bright drops over it. Expects premultiplied blending and a copy of the scene depth.</summary>
    /// <param name="mark">Names the pass being timed.</param>
    /// <param name="common">Sets the uniforms every scene shader shares.</param>
    public void Draw(Action<string> mark, Func<Prog, Prog> common, Vector3 right, Vector3 up, Vector3 fwd, Surfer s, int w, int h, float pixel)
    {
        mark("mist"); common(draw).Set("uRight", right).Set("uUp", up).Set("uView", fwd).Set("uHead", s.Head).Set("uFeet", s.Feet).Set("uThin", Thin ? 1f : 0f).Set("uDepth", 10).Set("uScreen", w, h).Set("uPixel", pixel);
        draw.Set("uMist", 1); mist.Draw(); mark("drops"); draw.Set("uMist", 0); drops.Draw();
    }

    /// <summary>For tests only: copies the particles back. Twelve numbers each: position, age, velocity, life, size, growth, opacity, seed.</summary>
    public (float[] Drops, float[] Mist) Read() => (drops.Read(), mist.Read());
}
