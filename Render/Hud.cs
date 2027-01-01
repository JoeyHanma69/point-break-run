using System.Drawing.Imaging;
using System.Drawing.Text;
using SurfGame.Sim;
namespace SurfGame.Render;

sealed unsafe class Hud
{
    const int Cell = 80, Cols = 16; const float Em = 48;
    readonly float[] adv = new float[128]; readonly uint tex; readonly Prog prog; readonly Mesh mesh;
    float[] buf = new float[8 * 6 * 600]; int k; float scale;
    public RectangleF Start { get; private set; }
    public RectangleF[] Rows { get; } = new RectangleF[VisualSettings.Count];

    public Hud()
    {
        prog = new("hud", Shaders.HudVs, Shaders.HudFs); mesh = new([], null, 2, 2, 4);
        using var bmp = new Bitmap(Cell * Cols, Cell * 6, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp)) using (var font = new Font("Bahnschrift", Em, FontStyle.Regular, GraphicsUnit.Pixel))
        {
            g.Clear(Color.Black); g.TextRenderingHint = TextRenderingHint.AntiAlias;
            for (int c = 32; c < 127; c++)
            {
                string s = ((char)c).ToString(); int i = c - 32;
                g.DrawString(s, font, Brushes.White, i % Cols * Cell + 8, i / Cols * Cell + 8, StringFormat.GenericTypographic);
                adv[c] = c == 32 ? Em * .28f : g.MeasureString(s, font, 999, StringFormat.GenericTypographic).Width;
            }
        }
        var d = bmp.LockBits(new(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        uint t; GL.GenTextures(1, &t); tex = t; GL.BindTexture(0x0DE1, t);
        GL.TexImage2D(0x0DE1, 0, 0x8058, bmp.Width, bmp.Height, 0, 0x80E1, 0x1401, (void*)d.Scan0); bmp.UnlockBits(d);
        GL.GenerateMipmap(0x0DE1); GL.TexParameteri(0x0DE1, 0x2801, 0x2703);
    }

    void Quad(float x, float y, float w, float h, float u0, float v0, float u1, float v1, uint col, float a)
    {
        if (k + 48 > buf.Length) Array.Resize(ref buf, buf.Length * 2);
        float r = (col >> 16 & 255) / 255f, g = (col >> 8 & 255) / 255f, b = (col & 255) / 255f;
        void V(float px, float py, float u, float v) { buf[k++] = px; buf[k++] = py; buf[k++] = u; buf[k++] = v; buf[k++] = r; buf[k++] = g; buf[k++] = b; buf[k++] = a; }
        V(x, y, u0, v0); V(x + w, y, u1, v0); V(x, y + h, u0, v1); V(x, y + h, u0, v1); V(x + w, y, u1, v0); V(x + w, y + h, u1, v1);
    }
    void Box(float x, float y, float w, float h, uint col, float a) => Quad(x * scale, y * scale, w * scale, h * scale, -1, -1, -1, -1, col, a);
    float Width(string s, float size) { float w = 0; foreach (char c in s) w += adv[c < 127 ? c : '?'] * size / Em; return w; }
    void Text(string s, float x, float y, float size, uint col = 0xFFFFFF, float a = 1, float align = 0)
    {
        x -= Width(s, size) * align; float q = size / Em; const float W = Cell * Cols, H = Cell * 6;
        for (int pass = 0; pass < 2; pass++)
        {
            float cx = x + (pass == 0 ? size * .05f : 0), cy = y + (pass == 0 ? size * .06f : 0);
            foreach (char ch in s)
            {
                int c = ch < 127 ? ch : '?', i = c - 32; float gx = i % Cols * Cell, gy = i / Cols * Cell;
                Quad((cx - 8 * q) * scale, (cy - 8 * q) * scale, Cell * q * scale, Cell * q * scale, gx / W, gy / H, (gx + Cell) / W, (gy + Cell) / H, pass == 0 ? 0x06222Eu : col, pass == 0 ? a * .55f : a);
                cx += adv[c] * q;
            }
        }
    }

    /// <summary>Title card, welcome page and the captions of the paddle-out.</summary>
    void Opening(Opening o, float W)
    {
        static float In(float a, float b, float t) => Wave.Smooth(a, b, t);
        float t = o.Clock; Start = default;
        if (o.Screen == Scenes.Title)
        {
            for (int i = 0; i < 24; i++) Box(0, i * 20, W, 20, 0x06222E, .62f * (1 - i / 24f) * In(.2f, 1.2f, t));
            const string name = "POINT BREAK RUN"; const float size = 150, gap = 10; float x = W / 2 - (Width(name, size) + gap * (name.Length - 1)) / 2;
            for (int i = 0; i < name.Length; i++) { float a = In(.5f + i * .07f, 1.3f + i * .07f, t); Text(name[i].ToString(), x, 150 + 26 * (1 - a), size, 0xFFFFFF, a); x += Width(name[i].ToString(), size) + gap; }
            float line = In(1.6f, 2.6f, t); Box(W / 2 - 330 * line, 336, 660 * line, 3, 0xFFC24A, .9f);
            Text("One wave. Seventy-five seconds. Stay ahead of the curl.", W / 2, 362, 36, 0xFFFFFF, In(2.2f, 3.0f, t), .5f);
            Text("Press any key", W / 2, 985, 34, 0xFFFFFF, In(3, 3.6f, t) * (.65f + .35f * MathF.Sin(t * 3)), .5f); return;
        }
        if (o.Screen == Scenes.Welcome)
        {
            float a = In(.1f, .9f, t), x = 96 - 40 * (1 - a), y = 150; Box(0, 0, 790, 1080, 0x06222E, .62f * a);
            Text("Welcome to", x, y, 40, 0xFFC24A, a); Text("Point Break Run", x, y + 44, 84, 0xFFFFFF, a);
            Text("Paddle out, catch the big one and ride it for 75 seconds.", x, y + 164, 25, 0xD8ECF2, a); Text("Stay close to the breaking curl for more points, but do not", x, y + 198, 25, 0xD8ECF2, a); Text("let it catch you. Turns, airs and spins build your combo.", x, y + 232, 25, 0xD8ECF2, a);
            string[,] keys = { { "A / D", "Carve up and down, spin in the air" }, { "W", "Pump for speed" }, { "S", "Stall" }, { "Space", "Hold, then release to jump" }, { "R   P", "Restart, pause" }, { "Esc", "Quit" } };
            for (int i = 0; i < keys.GetLength(0); i++) { Text(keys[i, 0], x, y + 312 + i * 46, 28, 0xFFC24A, a); Text(keys[i, 1], x + 140, y + 312 + i * 46, 28, 0xFFFFFF, a); }
            float glow = .5f + .5f * MathF.Sin(t * 3), top = y + 640; Start = new(x * scale, top * scale, 420 * scale, 92 * scale);
            Box(x - 4 - 3 * glow, top - 4 - 3 * glow, 428 + 6 * glow, 100 + 6 * glow, 0xFFFFFF, (.25f + .25f * glow) * a); Box(x, top, 420, 92, 0xE8842A, a);
            Text("Start", x + 34, top + 18, 54, 0xFFFFFF, a); Text("Space", x + 386, top + 33, 28, 0xFFFFFF, .85f * a, 1); return;
        }
        float bars = 92 * In(0, .8f, t) * In(SurfGame.Render.Opening.Length, SurfGame.Render.Opening.Length - 1, t); Box(0, 0, W, bars, 0, 1); Box(0, 1080 - bars, W, bars, 0, 1);
        void Say(string s, float from, float to) => Text(s, W / 2, 1080 - 176, 46, 0xFFFFFF, In(from, from + .4f, t) * In(to, to - .4f, t), .5f);
        Say("Paddle out", .9f, 4.2f); Say("Here comes the big one", 5.4f, 8.2f); Say("Paddle!", 9.0f, 11.3f); Say("Stand up", 11.7f, 13.2f);
        Text("Space  skip", W - 48, 1080 - 60, 24, 0xD8ECF2, .8f * In(1, 1.6f, t) * In(13, 12.5f, t), 1);
    }

    public void Draw(in Frame f, VisualSettings v, int w, int h, bool panel, bool paused, Opening? scene = null, float veil = 0)
    {
        k = 0; scale = h / 1080f; float W = w / scale;
        if (scene != null) { Array.Clear(Rows); Opening(scene, W); if (paused) Text("Paused", W / 2, 440, 76, 0xFFFFFF, 1, .5f); } else Game(f, v, W, panel, paused);
        if (veil > 0) Box(0, 0, W, 1080, 0x03090D, veil);
        GL.Disable(0x0B71); GL.Enable(0x0BE2); GL.BlendFunc(0x0302, 0x0303);
        GL.ActiveTexture(0x84C0); GL.BindTexture(0x0DE1, tex); prog.Use().Set("uSize", w, h).Set("uTex", 0);
        mesh.Upload(buf, k); mesh.Draw();
    }

    void Game(in Frame f, VisualSettings v, float W, bool panel, bool paused)
    {
        Text(f.Score.ToString("N0"), 48, 36, 68); Text($"Best {Math.Max(f.Best, f.Score):N0}", 50, 112, 26, 0xD8ECF2);
        if (f.Combo > 1) Text($"x{f.Combo}", 50, 150, 44, 0xFFC24A);
        Text($"{f.Speed * 3.6f:0} km/h", 48, 1080 - 92, 44); 
        float left = Math.Clamp(1 - f.RideTime / Simulation.RideLength, 0, 1); Box(50, 1080 - 34, 260, 6, 0x06222E, .5f); Box(50, 1080 - 34, 260 * left, 6, 0xFFFFFF, .9f);
        float age = f.Time - f.LastPopup.Born;
        if (age < 1.8f && f.LastPopup.Points > 0)
        {
            float a = Math.Clamp((1.8f - age) * 2, 0, 1), y = 230 - 14 * MathF.Min(1, age * 6);
            Text(f.LastPopup.Text, W / 2, y, 50, 0xFFFFFF, a, .5f); Text($"+{f.LastPopup.Points:N0}", W / 2, y + 60, 36, 0xFFC24A, a, .5f);
        }
        string? title = paused ? "Paused" : f.Phase == Phase.Ready ? "Point Break Run" : f.Phase is Phase.Finished or Phase.Wipeout ? f.Message : null;
        if (title != null)
        {
            Text(title, W / 2, 120, 76, 0xFFFFFF, 1, .5f);
            string sub = paused ? "Press P to continue" : f.Phase == Phase.Ready ? "Press Space to drop in" : f.Phase == Phase.Finished ? $"{f.Score:N0} points.  Press Space to go again" : "";
            Text(sub, W / 2, 214, 34, 0xFFFFFF, 1, .5f);
            if (f.Phase == Phase.Ready && !paused)
            {
                Text("A / D  carve up and down the face      W  pump      S  stall", W / 2, 930, 26, 0xD8ECF2, 1, .5f);
                Text("Hold and release Space  jump      Hit the lip fast to launch, A / D to spin", W / 2, 968, 26, 0xD8ECF2, 1, .5f);
            }
        }
        if (panel)
        {
            float x = W - 372, y = 36; Box(x - 16, y - 12, 356, VisualSettings.Count * 34 + 72, 0x06222E, .42f);
            for (int i = 0; i < VisualSettings.Count; i++, y += 34)
            {
                Rows[i] = new((x - 16) * scale, (y - 5) * scale, 356 * scale, 34 * scale);
                Text(i > 20 ? "=[]\\".Substring(i - 21, 1) : i > 18 ? $"F{i - 8}" : i > 9 ? $"F{i - 9}" : i == 9 ? "-" : $"{i + 1}", x, y, 23, 0xFFC24A); Text(VisualSettings.Names[i], x + 42, y, 23, 0xFFFFFF, v[i] ? 1 : .55f);
                Text(v[i] ? "On" : "Off", x + 324, y, 23, v[i] ? 0x8CF0C8u : 0xFFFFFFu, v[i] ? 1 : .55f, 1);
            }
            Text("0  all    F  flat colours", x, y + 8, 21, 0xD8ECF2); Text("H  hide", x + 324, y + 8, 21, 0xD8ECF2, 1, 1);
        }
        else Array.Clear(Rows);
    }
}
