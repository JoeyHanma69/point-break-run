using System.Diagnostics;
using SurfGame.Render;
using SurfGame.Sim;
namespace SurfGame;

sealed class GameWindow : Form
{
    public readonly HashSet<Keys> Down = new(); public readonly Queue<Keys> Pressed = new(); public Point? Clicked;
    public GameWindow()
    {
        Text = "Point Break Run"; ClientSize = new(1280, 720); StartPosition = FormStartPosition.CenterScreen; KeyPreview = true; MinimumSize = new(640, 400);
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.Opaque, true);
    }
    protected override bool ProcessCmdKey(ref Message m, Keys k) { if (k is Keys.Left or Keys.Right or Keys.Up or Keys.Down or Keys.Space) { OnKeyDown(new(k)); return true; } return base.ProcessCmdKey(ref m, k); }
    protected override void OnKeyDown(KeyEventArgs e) { if (Down.Add(e.KeyCode)) Pressed.Enqueue(e.KeyCode); }
    protected override void OnKeyUp(KeyEventArgs e) => Down.Remove(e.KeyCode);
    protected override void OnLostFocus(EventArgs e) => Down.Clear();
    protected override void OnMouseDown(MouseEventArgs e) => Clicked = e.Location;
}

static class Program
{
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool ShowWindow(nint hwnd, int cmd);

    [STAThread]
    static int Main(string[] args)
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        bool Has(string s) => args.Contains(s);
        try
        {
            using var win = new GameWindow();
            GL.Init(win.Handle);
            if (Has("--verify")) return Checks.Verify(args.SkipWhile(a => a != "--verify").Skip(1).Select(int.Parse).ToArray());
            if (Has("--opening")) return Checks.Opening(args[^1]);
            if (Has("--clip")) return Checks.Clip(args[^1]);
            if (Has("--falls")) return Checks.Falls(args[^1]);
            if (Has("--shots")) return Checks.Shots(args[^1]);
            if (Has("--profile")) return Checks.Profile();
            if (Has("--light")) return Checks.Light(args[^1]);
            if (Has("--closeups")) return Checks.CloseUps(args[^1]);
            if (Has("--shimmer")) return Checks.Shimmer(args[^1].EndsWith(".png") ? args[^1] : null);
            if (Has("--spray")) return Checks.Spray(args[^1]);
            if (Has("--bench")) return Checks.Bench();
            Play(win, Has("--demo"));
            return 0;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(e);
            if (args.Length == 0) MessageBox.Show(e.Message, "Point Break Run could not start");
            return 1;
        }
    }

    static void Play(GameWindow win, bool demo)
    {
        Opening? opening = demo ? null : new(); float veil = opening == null ? 0 : 1; bool spaceFree = true;
        var sim = new Simulation(); var bot = new Bot(); var visuals = new VisualSettings(); var renderer = new Renderer();
        Frame prev = sim.Snapshot(), cur = prev; bool panel = true, paused = false; double debt = 0; bool restart = false;
        // 9 = restore, in case the launcher asked for a minimised start.
        win.Show(); ShowWindow(win.Handle, 9); win.Activate(); var clock = Stopwatch.StartNew(); double last = 0;
        while (win.Visible)
        {
            Application.DoEvents(); if (!win.Visible) break;
            while (win.Pressed.TryDequeue(out var k))
            {
                if (opening != null && k != Keys.Escape && k != Keys.P && (opening.Screen == Scenes.Title || k is Keys.Space or Keys.Enter)) { paused = false; opening.Advance(); continue; }
                if (k >= Keys.D1 && k <= Keys.D9) visuals[k - Keys.D1] ^= true;
                else if (k is Keys.OemMinus or Keys.Subtract) visuals[9] ^= true;
                else if (k >= Keys.F1 && k <= Keys.F9) visuals[10 + (k - Keys.F1)] ^= true;
                else if (k is Keys.F11 or Keys.F12) visuals[19 + (k - Keys.F11)] ^= true; // F10 belongs to Windows
                else if (k is Keys.Oemplus) visuals[21] ^= true; else if (k is Keys.OemOpenBrackets) visuals[22] ^= true; else if (k is Keys.OemCloseBrackets) visuals[23] ^= true; else if (k is Keys.OemPipe or Keys.OemBackslash) visuals[24] ^= true;
                else if (k == Keys.F) visuals.SetFlat();
                else if (k is Keys.D0) visuals.SetAll(!visuals.AllOn);
                else if (k == Keys.H) panel = !panel;
                else if (k == Keys.P) paused = !paused;
                else if (k == Keys.R) restart = opening == null;
                else if (k == Keys.Escape) { win.Close(); return; }
            }
            if (win.Clicked is { } c) { win.Clicked = null; if (opening != null) { if (opening.Screen == Scenes.Title || (opening.Screen == Scenes.Welcome && renderer.StartButton.Contains(c))) opening.Advance(); } else for (int i = 0; i < VisualSettings.Count; i++) if (renderer.ToggleRows[i].Contains(c)) visuals[i] ^= true; }
            double now = clock.Elapsed.TotalSeconds; double step = !paused && win.WindowState != FormWindowState.Minimized ? Math.Min(now - last, .1) : 0; last = now;
            if (opening != null)
            {
                opening.Update(step); veil = opening.Veil;
                // The ride begins through the normal restart, and the Space that skipped the opening is not taken as a jump.
                if (!opening.Active || (!visuals.Opening && opening.Screen != Scenes.Title)) { opening = null; restart = true; spaceFree = false; debt = Simulation.Dt; }
            }
            else { debt += step; veil = MathF.Max(0, veil - 2 * (float)step); }
            if (!win.Down.Contains(Keys.Space)) spaceFree = true;
            while (debt >= Simulation.Dt)
            {
                bool D(Keys a, Keys b) => win.Down.Contains(a) || win.Down.Contains(b);
                var input = new SimInput((D(Keys.D, Keys.Right) ? 1 : 0) - (D(Keys.A, Keys.Left) ? 1 : 0), D(Keys.W, Keys.Up), D(Keys.S, Keys.Down), spaceFree && win.Down.Contains(Keys.Space), restart);
                bool began = restart; prev = cur; sim.Step(demo ? bot.Next(cur) : input); cur = sim.Snapshot(); if (began) prev = cur; restart = false; debt -= Simulation.Dt;
            }
            if (win.WindowState == FormWindowState.Minimized) { Thread.Sleep(30); continue; }
            renderer.Scene = opening; renderer.Veil = veil;
            renderer.Draw(opening?.Frame ?? Frame.Lerp(prev, cur, (float)(debt / Simulation.Dt)), visuals, win.ClientSize.Width, win.ClientSize.Height, true, panel, paused);
            GL.Present();
        }
    }
}
