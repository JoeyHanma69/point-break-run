using System.Numerics;
using SurfGame.Sim;
namespace SurfGame.Render;

/// <summary>Draws a Frame. It only ever receives a copy of the state, so it has no way to alter the game.</summary>
public sealed unsafe class Renderer
{
    const uint Tex2D = 0x0DE1, Fb = 0x8D40, ReadFb = 0x8CA8, DrawFb = 0x8CA9, Color0 = 0x8CE0, DepthAt = 0x8D00, Rb = 0x8D41;
    static readonly Vector3 HighSun = Vector3.Normalize(new(.40f, .40f, -.82f));
    /// <summary>Ten degrees up, along the direction the game camera faces on average.</summary>
    public static readonly Vector3 LowSun = Direction(42, 10);
    static Vector3 Direction(float side, float height) { float a = side * MathF.PI / 180, e = height * MathF.PI / 180; return new(MathF.Cos(a) * MathF.Cos(e), MathF.Sin(e), -MathF.Sin(a) * MathF.Cos(e)); }
    const int ShadowSize = 2048, Levels = 6;

    readonly Prog water, solid, skyP, spray, wake, bloom, final, waterP, wakeP, solidP;
    readonly Mesh plainWater, shapedWater, cube, capsule, board, dots, wakeMesh, empty;
    readonly uint noise, heights, shadowTex, shadowFb; readonly Hud hud = new();
    readonly Surfer surfer = new(); readonly Spray fx = new(); readonly WaveShape shape = new(); readonly List<Coast.Part> coast; readonly Materials materials = new(); float wet = .55f; readonly Particles particles = new();
    int w, h; bool msaa;
    uint sceneFb, sceneTex, msFb, msColor, msDepth, depthRb, outFb, outTex, depthFb, depthTex; readonly uint[] bFb = new uint[Levels], bTex = new uint[Levels];
    float lastTime = -1, flow = Wave.Flow;
    public RectangleF[] ToggleRows => hud.Rows; public RectangleF StartButton => hud.Start;
    /// <summary>The opening scene being shown, if any, and how far the picture is faded to dark.</summary>
    public Opening? Scene; public float Veil;

    public Renderer()
    {
        water = new("water", Shaders.WaterVs, Shaders.WaterFs); solid = new("solid", Shaders.SolidVs, Shaders.SolidFs);
        skyP = new("sky", Shaders.QuadVs, Shaders.SkyFs); spray = new("spray", Shaders.SprayVs, Shaders.SprayFs);
        wake = new("wake", Shaders.WakeVs, Shaders.WakeFs); bloom = new("bloom", Shaders.QuadVs, Shaders.BloomFs); final = new("final", Shaders.QuadVs, Shaders.FinalFs);
        waterP = new("water material", Shaders.WaterVs, PbrShaders.WaterFs); wakeP = new("wake material", Shaders.WakeVs, PbrShaders.WakeFs); solidP = new("solid material", Shaders.SolidVs, PbrShaders.SolidFs);
        plainWater = Geometry.Water(false); shapedWater = Geometry.Water(true); cube = Geometry.Cube(); capsule = Geometry.Capsule(); board = Geometry.Board(); coast = Coast.Create();
        dots = new([], null, 4, 4); dots.Instanced(); wakeMesh = new([], null, 3, 3); empty = new(new float[9], null, 3);
        (noise, heights) = Geometry.NoiseTexture();
        shadowTex = Texture(ShadowSize, ShadowSize, 0x81A6, 0x1902, 0x2601); GL.TexParameteri(Tex2D, 0x884C, 0x884E); GL.TexParameteri(Tex2D, 0x884D, 0x0203);
        uint f; GL.GenFramebuffers(1, &f); shadowFb = f; GL.BindFramebuffer(Fb, f); GL.FramebufferTexture2D(Fb, DepthAt, Tex2D, shadowTex, 0); GL.DrawBuffer(0); GL.ReadBuffer(0); Check();
        GL.BindFramebuffer(Fb, 0);
    }

    static uint Texture(int w, int h, int ifmt, uint fmt, int filter)
    {
        uint t; GL.GenTextures(1, &t); GL.BindTexture(Tex2D, t); GL.TexImage2D(Tex2D, 0, ifmt, w, h, 0, fmt, 0x1406, null);
        GL.TexParameteri(Tex2D, 0x2801, filter); GL.TexParameteri(Tex2D, 0x2800, filter); GL.TexParameteri(Tex2D, 0x2802, 0x812F); GL.TexParameteri(Tex2D, 0x2803, 0x812F);
        return t;
    }
    static void Check() { uint s = GL.CheckFramebufferStatus(Fb); if (s != 0x8CD5) throw new InvalidOperationException($"Framebuffer incomplete: 0x{s:X}"); }
    static uint Target(uint tex) { uint f; GL.GenFramebuffers(1, &f); GL.BindFramebuffer(Fb, f); GL.FramebufferTexture2D(Fb, Color0, Tex2D, tex, 0); return f; }
    static uint Buffer(uint fmt, uint at, int w, int h, int samples) { uint r; GL.GenRenderbuffers(1, &r); GL.BindRenderbuffer(Rb, r); GL.RenderbufferStorageMultisample(Rb, samples, fmt, w, h); GL.FramebufferRenderbuffer(Fb, at, Rb, r); return r; }

    void Resize(int nw, int nh)
    {
        if (nw == w && nh == h) return;
        if (w > 0)
        {
            uint* t = stackalloc uint[3 + Levels], f = stackalloc uint[4 + Levels], r = stackalloc uint[] { msColor, msDepth, depthRb };
            t[0] = sceneTex; t[1] = outTex; t[2] = depthTex; f[0] = sceneFb; f[1] = msFb; f[2] = outFb; f[3] = depthFb;
            for (int i = 0; i < Levels; i++) { t[3 + i] = bTex[i]; f[4 + i] = bFb[i]; }
            GL.DeleteFramebuffers(4 + Levels, f); GL.DeleteTextures(3 + Levels, t); GL.DeleteRenderbuffers(3, r);
        }
        w = nw; h = nh;
        sceneTex = Texture(w, h, 0x881A, 0x1908, 0x2601); sceneFb = Target(sceneTex); depthRb = Buffer(0x81A6, DepthAt, w, h, 0); Check();
        uint m; GL.GenFramebuffers(1, &m); msFb = m; GL.BindFramebuffer(Fb, m); msColor = Buffer(0x881A, Color0, w, h, 4); msDepth = Buffer(0x81A6, DepthAt, w, h, 4); Check();
        outTex = Texture(w, h, 0x8058, 0x1908, 0x2601); outFb = Target(outTex); Check();
        depthTex = Texture(w, h, 0x81A6, 0x1902, 0x2600); uint d; GL.GenFramebuffers(1, &d); depthFb = d; GL.BindFramebuffer(Fb, d); GL.FramebufferTexture2D(Fb, DepthAt, Tex2D, depthTex, 0); GL.DrawBuffer(0); GL.ReadBuffer(0); Check();
        for (int i = 0; i < Levels; i++) { bTex[i] = Texture(Math.Max(1, w >> (i + 1)), Math.Max(1, h >> (i + 1)), 0x8C3A, 0x1907, 0x2601); bFb[i] = Target(bTex[i]); Check(); }
    }

    Prog Common(Prog p, in Frame f, VisualSettings v, Matrix4x4 vp, Matrix4x4 svp) => p.Use().Set("uVP", vp).Set("uShadowVP", svp).Set("uCam", f.CamPos).Set("uSun", v.LowSun ? LowSun : HighSun).Set("uKey", v.Warm ? new Vector3(5.6f, 2.85f, 1.0f) : new Vector3(3.6f, 2.65f, 1.75f))
        .Set("uDusk", v.Dusk).Set("uAir", v.Air).Set("uWarm", v.Warm).Set("uThru", v.Through).Set("uCloud", v.Clouds).Set("uRim", 0)
        .Set("uTime", f.Time).Set("uCurl", f.Curl).Set("uFlow", flow).Set("uSky", v.Sky).Set("uLight", v.Light).Set("uFoam", v.Foam).Set("uWater", v.Water).Set("uNoise", 0).Set("uShadowMap", 1);

    /// <summary>False when a sphere lies wholly outside one of the side planes of the view.</summary>
    static bool InView(Matrix4x4 m, Vector3 c, float radius)
    {
        bool Inside(float a, float b, float d, float e) => a * c.X + b * c.Y + d * c.Z + e > -radius * MathF.Sqrt(a * a + b * b + d * d);
        return Inside(m.M14 + m.M11, m.M24 + m.M21, m.M34 + m.M31, m.M44 + m.M41) && Inside(m.M14 - m.M11, m.M24 - m.M21, m.M34 - m.M31, m.M44 - m.M41)
            && Inside(m.M14 + m.M12, m.M24 + m.M22, m.M34 + m.M32, m.M44 + m.M42) && Inside(m.M14 - m.M12, m.M24 - m.M22, m.M34 - m.M32, m.M44 - m.M42) && Inside(m.M14, m.M24, m.M34, m.M44);
    }

    void DrawRider(VisualSettings v, bool shadowPass)
    {
        // Physically based program for whichever parts have their material switched on.
        Prog Pick(bool material, int kind) => material && !shadowPass ? solidP.Use().Set("uMat", kind) : solid.Use();
        var q = Pick(v.Board && v.BoardMat, 3).Set("uCapsule", 0).Set("uSuit", 0).Set("uTint", Vector3.One);
        if (v.Board) { q.Set("uModel", surfer.BoardModel).Set("uGloss", 1f); board.Draw(); }
        else { q.Set("uGloss", 0f).Set("uModel", Matrix4x4.CreateScale(1.8f, .06f, .46f) * surfer.BoardModel).Set("uTint", new Vector3(.85f, .85f, .8f)); cube.Draw(); }
        if (v.Surfer)
        {
            q = Pick(v.Wetsuit, 2).Set("uTint", Vector3.One).Set("uCapsule", 2).Set("uGloss", .5f).Set("uSuit", v.Wetsuit).Set("uWet", wet).Set("uRim", v.Rim);
            for (int i = 0; i < Skeleton.Bones; i++) q.Set(BoneNames[i], surfer.Skin[i]);
            surfer.Body.Draw(); if (!v.Wetsuit) surfer.Shorts.Draw();
            q = Pick(v.Wetsuit, 4).Set("uSuit", 0).Set("uCapsule", 1).Set("uGloss", .3f);
            foreach (var p in surfer.Leash) { q.Set("uA", p.A).Set("uB", p.B).Set("uR1", p.R).Set("uTint", p.Color); capsule.Draw(); }
            q.Set("uCapsule", 0).Set("uRim", 0); solid.Use().Set("uRim", 0); solidP.Use().Set("uRim", 0); return;
        }
        solid.Use().Set("uCapsule", 0).Set("uSuit", 0);
        solid.Set("uGloss", 0f).Set("uRim", v.Rim);
        foreach (var p in surfer.Plain)
        {
            var y = Vector3.Normalize(p.B - p.A); var x = Vector3.Normalize(Vector3.Cross(y, MathF.Abs(y.Y) < .95f ? Vector3.UnitY : Vector3.UnitX)); var z = Vector3.Cross(x, y); var c = (p.A + p.B) / 2;
            float len = Vector3.Distance(p.A, p.B), r = p.R * 2; x *= r; y *= len; z *= r;
            solid.Set("uModel", new Matrix4x4(x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0, c.X, c.Y, c.Z, 1)).Set("uTint", p.Color); cube.Draw();
        }
        solid.Set("uRim", 0);
    }
    static readonly string[] BoneNames = Enumerable.Range(0, Skeleton.Bones).Select(i => $"uBones[{i}]").ToArray();

    /// <summary>GPU nanoseconds per drawing pass, filled only while a test asks for it.</summary>
    public Dictionary<string, double>? Timings; readonly List<(string Name, uint Query)> marks = new(); readonly Stack<uint> spare = new();
    void Mark(string? pass)
    {
        if (Timings == null) return;
        if (marks.Count > 0) GL.EndQuery(0x88BF);
        if (pass != null) { if (!spare.TryPop(out uint q)) GL.GenQueries(1, &q); GL.BeginQuery(0x88BF, q); marks.Add((pass, q)); return; }
        foreach (var (name, q) in marks) { ulong ns; GL.GetQueryObjectui64v(q, 0x8866, &ns); Timings[name] = Timings.GetValueOrDefault(name) + ns; spare.Push(q); }
        marks.Clear();
    }

    /// <param name="offscreen">Keep the image for ReadPixels instead of drawing to the window.</param>
    public void Draw(in Frame f, VisualSettings v, int width, int height, bool hudOn, bool panel, bool paused, bool offscreen = false)
    {
        Resize(Math.Max(1, width), Math.Max(1, height)); msaa = v.Post || v.AnyShape;
        flow = Scene?.Flow ?? Wave.Flow; if (v.Wave) shape.Update(f.Curl, f.Time); surfer.Pose(f, v, v.Wave ? shape.Top : Wave.H, Scene);
        float dt = f.Time - lastTime; if (dt < 0 || dt > 1) { fx.Clear(); particles.Clear(); } else { fx.Update(f, surfer, dt, Scene); GL.ActiveTexture(0x84C0); GL.BindTexture(Tex2D, noise); Mark("particle motion"); particles.Update(f, surfer, dt, v.Wave, flow, Scene); Soak(f, dt); } lastTime = f.Time;

        var view = Matrix4x4.CreateLookAt(f.CamPos, f.CamTarget, Vector3.UnitY); const float fov = 54 * MathF.PI / 180; float aspect = w / (float)h;
        var vp = view * Matrix4x4.CreatePerspectiveFieldOfView(fov, aspect, .25f, 6000);
        var fwd = Vector3.Normalize(f.CamTarget - f.CamPos); var right = Vector3.Normalize(Vector3.Cross(fwd, Vector3.UnitY)); var up = Vector3.Cross(right, fwd);
        var c = f.Pos + new Vector3(0, 0, 1); var svp = Matrix4x4.CreateLookAt(c + (v.LowSun ? LowSun : HighSun) * 40, c, Vector3.UnitY) * Matrix4x4.CreateOrthographic(26, 26, 1, 90);

        Mark("shadow map"); GL.Enable(0x0B71); GL.Disable(0x0BE2); GL.DepthMask(1);
        materials.Bind(); GL.ActiveTexture(0x84C9); GL.BindTexture(Tex2D, heights); GL.ActiveTexture(0x84C1); GL.BindTexture(Tex2D, 0); GL.ActiveTexture(0x84C0); GL.BindTexture(Tex2D, noise);
        if (v.Light)
        {
            GL.BindFramebuffer(Fb, shadowFb); GL.Viewport(0, 0, ShadowSize, ShadowSize); GL.Clear(0x100);
            Common(solid, f, v, svp, svp).Set("uDepth", 1); DrawRider(v, true);
            if (v.Wave) { Common(water, f, v, svp, svp); shape.Lip.Draw(); }
        }
        GL.ActiveTexture(0x84C1); GL.BindTexture(Tex2D, shadowTex); GL.ActiveTexture(0x84C0);

        GL.BindFramebuffer(Fb, msaa ? msFb : sceneFb); GL.Viewport(0, 0, w, h); GL.Clear(0x4100);
        Mark("surfer and board"); Common(solid, f, v, vp, svp).Set("uDepth", 0); Materials.Samplers(Common(solidP, f, v, vp, svp)); DrawRider(v, false);
        Mark("water");
        // Water first: it hides the feet of the cliffs, so their costly pixels are skipped.
        Materials.Samplers(Common(v.WaterMat ? waterP : water, f, v, vp, svp)).Set("uShape", v.Wave); (v.Wave ? shapedWater : plainWater).Draw(); if (v.Wave) { shape.Lip.Draw(); shape.Pile.Draw(); }
        Mark("rock");
        if (v.Coast)
        {
            var c2 = (v.RockMat ? solidP : solid).Use().Set("uCapsule", 0).Set("uSuit", 0).Set("uModel", Matrix4x4.CreateTranslation(0, 0, -flow * .35f * f.Time)).Set("uGloss", 0f).Set("uTint", Vector3.One);
            if (v.RockMat) c2.Set("uMat", 1);
            var drift = new Vector3(0, 0, -flow * .35f * f.Time);
            foreach (var part in coast)
            {
                if (part.Palm) { if (v.RockMat) c2.Set("uMat", 4); part.Mesh.Draw(); }
                else if (InView(vp, part.Centre + drift, part.Radius)) part.Mesh.DrawRange(part.First, part.Count);
            }
        }
        Mark("sky"); float th = MathF.Tan(fov / 2); GL.Enable(0x0B71); GL.DepthMask(0);
        Common(skyP, f, v, vp, svp).Set("uF", fwd).Set("uR", right * th * aspect).Set("uU", up * th); empty.Draw();
        Mark("wake and spray"); GL.Enable(0x0BE2); GL.BlendFunc(0x0302, 0x0303);
        if (v.Foam) { GL.Enable(0x8037); GL.PolygonOffset(-2, -2); fx.UploadWake(wakeMesh, f, v.Wave); Materials.Samplers(Common(v.WaterMat ? wakeP : wake, f, v, vp, svp)); wakeMesh.Draw(); GL.Disable(0x8037); }
        if (v.Spray && !v.Particles) { fx.Upload(dots, f.CamPos, f.Curl); Common(spray, f, v, vp, svp).Set("uRight", right).Set("uUp", up); dots.DrawQuads(); }
        if (v.Particles)
        {
            // The particles need to know what lies behind them, so they get a copy of the depth drawn so far.
            Mark("depth copy"); uint target = msaa ? msFb : sceneFb; GL.BindFramebuffer(ReadFb, target); GL.BindFramebuffer(DrawFb, depthFb); GL.BlitFramebuffer(0, 0, w, h, 0, 0, w, h, 0x100, 0x2600);
            GL.BindFramebuffer(Fb, target); GL.ActiveTexture(0x84CA); GL.BindTexture(Tex2D, depthTex); GL.ActiveTexture(0x84C0); GL.BlendFunc(1, 0x0303);
            var frame = f; particles.Draw(Mark, p => Common(p, frame, v, vp, svp), right, up, fwd, surfer, w, h, MathF.Tan(fov / 2) * 2 / h);
        }
        GL.Disable(0x0BE2); GL.Disable(0x0B71);

        Mark("resolve and bloom"); if (msaa) { GL.BindFramebuffer(ReadFb, msFb); GL.BindFramebuffer(DrawFb, sceneFb); GL.BlitFramebuffer(0, 0, w, h, 0, 0, w, h, 0x4000, 0x2600); }
        if (v.Post)
        {
            bloom.Use().Set("uTex", 0);
            for (int i = 0; i < Levels; i++) Pass(bFb[i], i == 0 ? sceneTex : bTex[i - 1], i == 0 ? 0 : 1, i, 1f / Math.Max(1, w >> i), 1f / Math.Max(1, h >> i));
            GL.Enable(0x0BE2); GL.BlendFunc(1, 1);
            for (int i = Levels - 2; i >= 0; i--) Pass(bFb[i], bTex[i + 1], 2, i, 1f / Math.Max(1, w >> (i + 2)), 1f / Math.Max(1, h >> (i + 2)));
            GL.Disable(0x0BE2);
        }
        Mark("final"); GL.BindFramebuffer(Fb, offscreen ? outFb : 0); GL.Viewport(0, 0, w, h);
        GL.ActiveTexture(0x84C1); GL.BindTexture(Tex2D, bTex[0]); GL.ActiveTexture(0x84C0); GL.BindTexture(Tex2D, sceneTex);
        final.Use().Set("uTex", 0).Set("uBloom", 1).Set("uPost", v.Post).Set("uTime", f.Time); empty.Draw();
        if (hudOn) hud.Draw(f, v, w, h, panel, paused, Scene, Veil);
        Mark(null);
    }

    /// <summary>How wet the surfer looks. Spray and falls soak the suit, wind dries it. Drawing only.</summary>
    void Soak(in Frame f, float dt)
    {
        float goal = f.Phase is Phase.Wipeout or Phase.Finished ? 1 : f.Phase == Phase.Air ? .35f : Math.Clamp(.38f + .55f * MathF.Abs(f.Lean) + .35f * Wave.Smooth(9, 3, f.Pos.X - f.Curl), 0, 1);
        wet += (goal - wet) * (1 - MathF.Exp(-dt * (goal > wet ? 2.2f : .22f)));
    }

    void Pass(uint fb, uint src, int mode, int level, float px, float py)
    {
        GL.BindFramebuffer(Fb, fb); GL.Viewport(0, 0, Math.Max(1, w >> (level + 1)), Math.Max(1, h >> (level + 1)));
        GL.BindTexture(Tex2D, src); bloom.Set("uMode", mode).Set("uPx", px, py); empty.Draw();
    }

    internal Particles Particles => particles;
    public Vector3 BodyMiddle => surfer.Middle;
    public string BodyReport() => surfer.Report();
    public void Filtering(bool on) => materials.Filtering(on);

    /// <summary>Brightness of the last offscreen frame, box-averaged down by a whole factor.</summary>
    public float[] Brightness(int factor)
    {
        GL.BindFramebuffer(Fb, outFb); var px = new byte[w * h * 4]; fixed (byte* p = px) GL.ReadPixels(0, 0, w, h, 0x80E1, 0x1401, p); GL.BindFramebuffer(Fb, 0);
        int ow = w / factor, oh = h / factor, fw = w; var o = new float[ow * oh];
        Parallel.For(0, oh, y => { for (int x = 0; x < ow; x++) { float s = 0; for (int j = 0; j < factor; j++) for (int i = 0; i < factor; i++) { int k = ((y * factor + j) * fw + x * factor + i) * 4; s += px[k] * .07f + px[k + 1] * .72f + px[k + 2] * .21f; } o[y * ow + x] = s / (factor * factor); } });
        return o;
    }

    /// <summary>Saves the last offscreen frame.</summary>
    public void Save(string path)
    {
        GL.BindFramebuffer(Fb, outFb);
        using var bmp = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppRgb);
        var d = bmp.LockBits(new(0, 0, w, h), System.Drawing.Imaging.ImageLockMode.WriteOnly, bmp.PixelFormat);
        GL.ReadPixels(0, 0, w, h, 0x80E1, 0x1401, (void*)d.Scan0); bmp.UnlockBits(d);
        bmp.RotateFlip(RotateFlipType.RotateNoneFlipY); bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png); GL.BindFramebuffer(Fb, 0);
    }
}
