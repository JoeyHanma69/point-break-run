using System.Runtime.InteropServices;
using System.Text;
namespace SurfGame.Render;

/// <summary>Minimal OpenGL 3.3 core binding for Windows. No external packages.</summary>
public static unsafe class GL
{
    const string Lib = "opengl32.dll";
    [DllImport(Lib, EntryPoint = "glClear")] public static extern void Clear(uint m);
    [DllImport(Lib, EntryPoint = "glClearColor")] public static extern void ClearColor(float r, float g, float b, float a);
    [DllImport(Lib, EntryPoint = "glEnable")] public static extern void Enable(uint c);
    [DllImport(Lib, EntryPoint = "glDisable")] public static extern void Disable(uint c);
    [DllImport(Lib, EntryPoint = "glBlendFunc")] public static extern void BlendFunc(uint s, uint d);
    [DllImport(Lib, EntryPoint = "glDepthMask")] public static extern void DepthMask(byte b);
    [DllImport(Lib, EntryPoint = "glPolygonOffset")] public static extern void PolygonOffset(float f, float u);
    [DllImport(Lib, EntryPoint = "glViewport")] public static extern void Viewport(int x, int y, int w, int h);
    [DllImport(Lib, EntryPoint = "glGenTextures")] public static extern void GenTextures(int n, uint* t);
    [DllImport(Lib, EntryPoint = "glDeleteTextures")] public static extern void DeleteTextures(int n, uint* t);
    [DllImport(Lib, EntryPoint = "glBindTexture")] public static extern void BindTexture(uint t, uint id);
    [DllImport(Lib, EntryPoint = "glTexImage2D")] public static extern void TexImage2D(uint t, int l, int ifmt, int w, int h, int b, uint fmt, uint type, void* p);
    [DllImport(Lib, EntryPoint = "glTexParameteri")] public static extern void TexParameteri(uint t, uint p, int v);
    [DllImport(Lib, EntryPoint = "glDrawArrays")] public static extern void DrawArrays(uint m, int f, int c);
    [DllImport(Lib, EntryPoint = "glDrawElements")] public static extern void DrawElements(uint m, int c, uint t, void* p);
    [DllImport(Lib, EntryPoint = "glDrawBuffer")] public static extern void DrawBuffer(uint b);
    [DllImport(Lib, EntryPoint = "glReadBuffer")] public static extern void ReadBuffer(uint b);
    [DllImport(Lib, EntryPoint = "glReadPixels")] public static extern void ReadPixels(int x, int y, int w, int h, uint f, uint t, void* p);
    [DllImport(Lib, EntryPoint = "glGetError")] public static extern uint GetError();
    [DllImport(Lib, EntryPoint = "glFinish")] public static extern void Finish();
    [DllImport(Lib, EntryPoint = "glGetString")] static extern nint GetStringPtr(uint n);
    public static string GetString(uint n) => Marshal.PtrToStringAnsi(GetStringPtr(n)) ?? "";

    public static delegate* unmanaged<uint, void> ActiveTexture, BindVertexArray, EnableVertexAttribArray, CompileShader, LinkProgram, UseProgram, GenerateMipmap;
    public static delegate* unmanaged<int, uint*, void> GenBuffers, GenVertexArrays, GenFramebuffers, DeleteFramebuffers, GenRenderbuffers, DeleteRenderbuffers;
    public static delegate* unmanaged<uint, uint, void> BindBuffer, AttachShader, BindFramebuffer, BindRenderbuffer, VertexAttribDivisor;
    public static delegate* unmanaged<uint, nint, void*, uint, void> BufferData;
    public static delegate* unmanaged<uint, int, uint, byte, int, void*, void> VertexAttribPointer;
    public static delegate* unmanaged<uint, int, int, int, void> DrawArraysInstanced;
    public static delegate* unmanaged<uint, uint> CreateShader, CheckFramebufferStatus;
    public static delegate* unmanaged<uint> CreateProgram;
    public static delegate* unmanaged<uint, int, byte**, int*, void> ShaderSource;
    public static delegate* unmanaged<uint, uint, int*, void> GetShaderiv, GetProgramiv;
    public static delegate* unmanaged<uint, int, int*, byte*, void> GetShaderInfoLog, GetProgramInfoLog;
    public static delegate* unmanaged<uint, byte*, int> GetUniformLocation;
    public static delegate* unmanaged<int, int, void> Uniform1i;
    public static delegate* unmanaged<int, float, void> Uniform1f;
    public static delegate* unmanaged<int, float, float, void> Uniform2f;
    public static delegate* unmanaged<int, float, float, float, void> Uniform3f;
    public static delegate* unmanaged<int, int, byte, float*, void> UniformMatrix4fv;
    public static delegate* unmanaged<uint, uint, uint, uint, int, void> FramebufferTexture2D;
    public static delegate* unmanaged<uint, uint, uint, uint, void> FramebufferRenderbuffer;
    public static delegate* unmanaged<uint, int, uint, int, int, void> RenderbufferStorageMultisample;
    public static delegate* unmanaged<int, int, int, int, int, int, int, int, uint, uint, void> BlitFramebuffer;
    public static delegate* unmanaged<uint, int, byte**, uint, void> TransformFeedbackVaryings;
    public static delegate* unmanaged<uint, uint, uint, void> BindBufferBase;
    public static delegate* unmanaged<uint, void> BeginTransformFeedback;
    public static delegate* unmanaged<void> EndTransformFeedback;
    public static delegate* unmanaged<uint, nint, nint, void*, void> GetBufferSubData;
    public static delegate* unmanaged<int, uint*, void> GenQueries;
    public static delegate* unmanaged<uint, uint, void> BeginQuery;
    public static delegate* unmanaged<uint, void> EndQuery;
    public static delegate* unmanaged<uint, uint, ulong*, void> GetQueryObjectui64v;
    static delegate* unmanaged<int, int> SwapInterval;

    [StructLayout(LayoutKind.Sequential)]
    struct Pfd
    {
        public ushort Size, Version; public uint Flags; public byte PixelType, ColorBits, R, Rs, G, Gs, B, Bs, A, As,
        Acc, Ar, Ag, Ab, Aa, Depth, Stencil, Aux, Layer, Reserved; public uint LayerMask, VisibleMask, DamageMask;
    }
    [DllImport("gdi32.dll")] static extern int ChoosePixelFormat(nint dc, ref Pfd p);
    [DllImport("gdi32.dll")] static extern bool SetPixelFormat(nint dc, int f, ref Pfd p);
    [DllImport("gdi32.dll")] static extern bool SwapBuffers(nint dc);
    [DllImport("user32.dll")] static extern nint GetDC(nint hwnd);
    [DllImport(Lib)] static extern nint wglCreateContext(nint dc);
    [DllImport(Lib)] static extern bool wglMakeCurrent(nint dc, nint rc);
    [DllImport(Lib)] static extern bool wglDeleteContext(nint rc);
    [DllImport(Lib, CharSet = CharSet.Ansi)] static extern nint wglGetProcAddress(string n);
    static nint dc;

    static nint P(string n)
    {
        nint p = wglGetProcAddress(n);
        return p != 0 ? p : throw new InvalidOperationException($"OpenGL function missing: {n}");
    }

    public static void Init(nint hwnd)
    {
        dc = GetDC(hwnd);
        var pfd = new Pfd { Size = (ushort)sizeof(Pfd), Version = 1, Flags = 0x25, ColorBits = 32, Depth = 24, Stencil = 8 };
        if (!SetPixelFormat(dc, ChoosePixelFormat(dc, ref pfd), ref pfd)) throw new InvalidOperationException("No usable pixel format");
        nint temp = wglCreateContext(dc);
        wglMakeCurrent(dc, temp);
        var create = (delegate* unmanaged<nint, nint, int*, nint>)P("wglCreateContextAttribsARB");
        int* attribs = stackalloc int[] { 0x2091, 3, 0x2092, 3, 0x9126, 1, 0 };
        nint rc = create(dc, 0, attribs);
        if (rc == 0) throw new InvalidOperationException("OpenGL 3.3 is not available");
        wglMakeCurrent(dc, rc); wglDeleteContext(temp);

        ActiveTexture = (delegate* unmanaged<uint, void>)P("glActiveTexture");
        BindVertexArray = (delegate* unmanaged<uint, void>)P("glBindVertexArray");
        EnableVertexAttribArray = (delegate* unmanaged<uint, void>)P("glEnableVertexAttribArray");
        CompileShader = (delegate* unmanaged<uint, void>)P("glCompileShader");
        LinkProgram = (delegate* unmanaged<uint, void>)P("glLinkProgram");
        UseProgram = (delegate* unmanaged<uint, void>)P("glUseProgram");
        GenerateMipmap = (delegate* unmanaged<uint, void>)P("glGenerateMipmap");
        GenBuffers = (delegate* unmanaged<int, uint*, void>)P("glGenBuffers");
        GenVertexArrays = (delegate* unmanaged<int, uint*, void>)P("glGenVertexArrays");
        GenFramebuffers = (delegate* unmanaged<int, uint*, void>)P("glGenFramebuffers");
        DeleteFramebuffers = (delegate* unmanaged<int, uint*, void>)P("glDeleteFramebuffers");
        GenRenderbuffers = (delegate* unmanaged<int, uint*, void>)P("glGenRenderbuffers");
        DeleteRenderbuffers = (delegate* unmanaged<int, uint*, void>)P("glDeleteRenderbuffers");
        BindBuffer = (delegate* unmanaged<uint, uint, void>)P("glBindBuffer");
        AttachShader = (delegate* unmanaged<uint, uint, void>)P("glAttachShader");
        BindFramebuffer = (delegate* unmanaged<uint, uint, void>)P("glBindFramebuffer");
        BindRenderbuffer = (delegate* unmanaged<uint, uint, void>)P("glBindRenderbuffer");
        VertexAttribDivisor = (delegate* unmanaged<uint, uint, void>)P("glVertexAttribDivisor");
        BufferData = (delegate* unmanaged<uint, nint, void*, uint, void>)P("glBufferData");
        VertexAttribPointer = (delegate* unmanaged<uint, int, uint, byte, int, void*, void>)P("glVertexAttribPointer");
        DrawArraysInstanced = (delegate* unmanaged<uint, int, int, int, void>)P("glDrawArraysInstanced");
        CreateShader = (delegate* unmanaged<uint, uint>)P("glCreateShader");
        CheckFramebufferStatus = (delegate* unmanaged<uint, uint>)P("glCheckFramebufferStatus");
        CreateProgram = (delegate* unmanaged<uint>)P("glCreateProgram");
        ShaderSource = (delegate* unmanaged<uint, int, byte**, int*, void>)P("glShaderSource");
        GetShaderiv = (delegate* unmanaged<uint, uint, int*, void>)P("glGetShaderiv");
        GetProgramiv = (delegate* unmanaged<uint, uint, int*, void>)P("glGetProgramiv");
        GetShaderInfoLog = (delegate* unmanaged<uint, int, int*, byte*, void>)P("glGetShaderInfoLog");
        GetProgramInfoLog = (delegate* unmanaged<uint, int, int*, byte*, void>)P("glGetProgramInfoLog");
        GetUniformLocation = (delegate* unmanaged<uint, byte*, int>)P("glGetUniformLocation");
        Uniform1i = (delegate* unmanaged<int, int, void>)P("glUniform1i");
        Uniform1f = (delegate* unmanaged<int, float, void>)P("glUniform1f");
        Uniform2f = (delegate* unmanaged<int, float, float, void>)P("glUniform2f");
        Uniform3f = (delegate* unmanaged<int, float, float, float, void>)P("glUniform3f");
        UniformMatrix4fv = (delegate* unmanaged<int, int, byte, float*, void>)P("glUniformMatrix4fv");
        FramebufferTexture2D = (delegate* unmanaged<uint, uint, uint, uint, int, void>)P("glFramebufferTexture2D");
        FramebufferRenderbuffer = (delegate* unmanaged<uint, uint, uint, uint, void>)P("glFramebufferRenderbuffer");
        RenderbufferStorageMultisample = (delegate* unmanaged<uint, int, uint, int, int, void>)P("glRenderbufferStorageMultisample");
        BlitFramebuffer = (delegate* unmanaged<int, int, int, int, int, int, int, int, uint, uint, void>)P("glBlitFramebuffer");
        TransformFeedbackVaryings = (delegate* unmanaged<uint, int, byte**, uint, void>)P("glTransformFeedbackVaryings");
        BindBufferBase = (delegate* unmanaged<uint, uint, uint, void>)P("glBindBufferBase");
        BeginTransformFeedback = (delegate* unmanaged<uint, void>)P("glBeginTransformFeedback");
        EndTransformFeedback = (delegate* unmanaged<void>)P("glEndTransformFeedback");
        GetBufferSubData = (delegate* unmanaged<uint, nint, nint, void*, void>)P("glGetBufferSubData");
        GenQueries = (delegate* unmanaged<int, uint*, void>)P("glGenQueries");
        BeginQuery = (delegate* unmanaged<uint, uint, void>)P("glBeginQuery");
        EndQuery = (delegate* unmanaged<uint, void>)P("glEndQuery");
        GetQueryObjectui64v = (delegate* unmanaged<uint, uint, ulong*, void>)P("glGetQueryObjectui64v");
        SwapInterval = (delegate* unmanaged<int, int>)wglGetProcAddress("wglSwapIntervalEXT");
        if (SwapInterval != null) SwapInterval(1);
    }

    public static void Present() => SwapBuffers(dc);
}

/// <summary>A linked shader program with cached uniform lookups.</summary>
public sealed unsafe class Prog
{
    readonly uint id; readonly Dictionary<string, int> loc = new();
    /// <param name="feedback">Vertex outputs to write into a buffer instead of drawing.</param>
    public Prog(string name, string vs, string fs, params string[] feedback)
    {
        id = GL.CreateProgram();
        GL.AttachShader(id, Compile(name, 0x8B31, vs));
        GL.AttachShader(id, Compile(name, 0x8B30, fs));
        if (feedback.Length > 0)
        {
            byte** list = stackalloc byte*[feedback.Length]; for (int i = 0; i < feedback.Length; i++) list[i] = (byte*)Marshal.StringToHGlobalAnsi(feedback[i]);
            GL.TransformFeedbackVaryings(id, feedback.Length, list, 0x8C8C); for (int i = 0; i < feedback.Length; i++) Marshal.FreeHGlobal((nint)list[i]);
        }
        GL.LinkProgram(id);
        int ok; GL.GetProgramiv(id, 0x8B82, &ok);
        if (ok == 0) { byte* b = stackalloc byte[4096]; int n; GL.GetProgramInfoLog(id, 4096, &n, b); throw new InvalidOperationException($"{name} link: {Encoding.UTF8.GetString(b, n)}"); }
    }
    static uint Compile(string name, uint type, string src)
    {
        uint s = GL.CreateShader(type);
        var bytes = Encoding.UTF8.GetBytes("#version 330 core\n" + src);
        fixed (byte* p = bytes) { byte* q = p; int len = bytes.Length; GL.ShaderSource(s, 1, &q, &len); }
        GL.CompileShader(s);
        int ok; GL.GetShaderiv(s, 0x8B81, &ok);
        if (ok == 0) { byte* b = stackalloc byte[4096]; int n; GL.GetShaderInfoLog(s, 4096, &n, b); throw new InvalidOperationException($"{name} {(type == 0x8B31 ? "vertex" : "fragment")}: {Encoding.UTF8.GetString(b, n)}"); }
        return s;
    }
    int Loc(string n)
    {
        if (loc.TryGetValue(n, out int l)) return l;
        fixed (byte* p = Encoding.UTF8.GetBytes(n + "\0")) return loc[n] = GL.GetUniformLocation(id, p);
    }
    public Prog Use() { GL.UseProgram(id); return this; }
    public Prog Set(string n, int v) { GL.Uniform1i(Loc(n), v); return this; }
    public Prog Set(string n, bool v) => Set(n, v ? 1 : 0);
    public Prog Set(string n, float v) { GL.Uniform1f(Loc(n), v); return this; }
    public Prog Set(string n, float a, float b) { GL.Uniform2f(Loc(n), a, b); return this; }
    public Prog Set(string n, System.Numerics.Vector3 v) { GL.Uniform3f(Loc(n), v.X, v.Y, v.Z); return this; }
    public Prog Set(string n, System.Numerics.Matrix4x4 m) { GL.UniformMatrix4fv(Loc(n), 1, 0, (float*)&m); return this; }
}

/// <summary>Vertex array with float attributes and optional indices.</summary>
public sealed unsafe class Mesh
{
    readonly uint vao, vbo; readonly int stride; int count; readonly bool indexed;
    public Mesh(float[] data, uint[]? index, params int[] layout)
    {
        uint a, b; GL.GenVertexArrays(1, &a); GL.GenBuffers(1, &b); vao = a; vbo = b;
        GL.BindVertexArray(vao); GL.BindBuffer(0x8892, vbo);
        stride = layout.Sum(); int off = 0;
        for (uint i = 0; i < layout.Length; i++)
        {
            GL.EnableVertexAttribArray(i);
            GL.VertexAttribPointer(i, layout[i], 0x1406, 0, stride * 4, (void*)(nint)(off * 4));
            off += layout[i];
        }
        Upload(data, data.Length);
        if (index == null) return;
        indexed = true; count = index.Length;
        uint e; GL.GenBuffers(1, &e); GL.BindBuffer(0x8893, e);
        fixed (uint* p = index) GL.BufferData(0x8893, index.Length * 4, p, 0x88E4);
    }
    public void Upload(float[] data, int floats)
    {
        GL.BindBuffer(0x8892, vbo);
        fixed (float* p = data) GL.BufferData(0x8892, floats * 4, p, 0x88E8);
        if (!indexed) count = floats / stride;
    }
    /// <summary>Draws part of an indexed mesh.</summary>
    public void DrawRange(int first, int n) { GL.BindVertexArray(vao); GL.DrawElements(4, n, 0x1405, (void*)((nint)first * 4)); }
    public int Count => count;
    public void Instanced() { GL.BindVertexArray(vao); for (uint i = 0; i < 4; i++) GL.VertexAttribDivisor(i, 1); }
    public void Draw(uint mode = 4)
    {
        if (count == 0) return;
        GL.BindVertexArray(vao);
        if (indexed) GL.DrawElements(mode, count, 0x1405, null); else GL.DrawArrays(mode, 0, count);
    }
    public void DrawQuads() { if (count == 0) return; GL.BindVertexArray(vao); GL.DrawArraysInstanced(5, 0, 4, count); }
}
