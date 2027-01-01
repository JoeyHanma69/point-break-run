using System.Diagnostics;
using SurfGame.Render;
using SurfGame.Sim;
namespace SurfGame;

/// <summary>Command-line checks: --verify, --bench and --shots FOLDER.</summary>
static class Checks
{
    static IEnumerable<(string, VisualSettings)> Setups()
    {
        yield return ("all off", new(false)); yield return ("all on", new(true)); { var v = new VisualSettings(false); v.SetFlat(); yield return ("flat shapes", v); }
        for (int i = 0; i < VisualSettings.Count; i++) { var v = new VisualSettings(false); v[i] = true; yield return ("only " + VisualSettings.Names[i], v); }
        for (int i = 0; i < VisualSettings.Count; i++) { var v = new VisualSettings(true); v[i] = false; yield return ("all but " + VisualSettings.Names[i], v); }
    }

    /// <summary>Same inputs under every toggle setup must give a bit-identical game: position, speed, camera, score.</summary>
    /// <param name="part">Optional: which share of the setups to run, for example 0 2 and 1 2 side by side.</param>
    public static int Verify(params int[] part)
    {
        int which = part.Length == 2 ? part[0] : 0, of = part.Length == 2 ? part[1] : 1;
        var r = new Renderer(); int bad = 0; ulong? want = null;
        foreach (var (name, v) in Setups().Where((_, n) => n % of == which))
        {
            var sim = new Simulation(); var rnd = new Random(5); var bot = new Bot(); ulong hash = 14695981039346656037; var seen = new HashSet<Phase>(); int top = 0;
            for (int i = 0; i < 120 * 60; i++)
            {
                var f = sim.Snapshot(); seen.Add(f.Phase); top = Math.Max(top, f.Score);
                var input = bot.Next(f);
                if (i % 1200 > 800 && f.Phase == Phase.Riding) input = input with { Steer = rnd.Next(3) - 1, Jump = rnd.Next(40) > 0 };
                sim.Step(input);
                foreach (char c in sim.Snapshot().ToString()) hash = (hash ^ c) * 1099511628211;
                if (i % 60 == 0) r.Draw(sim.Snapshot(), v, 320, 180, true, true, false, true);
            }
            uint err = GL.GetError(); want ??= hash; bool ok = hash == want && err == 0; if (!ok) bad++;
            Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {hash:X16}  gl={err}  top={top}  phases={string.Join(",", seen.Order())}  {name}");
        }
        Console.WriteLine(bad == 0 ? "Gameplay identical under every setup" : $"{bad} setups differ");
        return bad;
    }

    public static int Bench()
    {
        var r = new Renderer(); Console.WriteLine(GL.GetString(0x1F01));
        var setups = new List<(string, VisualSettings)> { ("all off", new(false)), ("all on", new(true)) };
        for (int k = 10; k < VisualSettings.Count; k++) { var q = new VisualSettings(true); q[k] = false; setups.Add(("without " + VisualSettings.Names[k], q)); }
        var old = new VisualSettings(true); old[19] = old[20] = false; setups.Insert(2, ("without water light and clouds", old));
        foreach (var (name, v) in setups)
        {
            var sim = new Simulation(); var bot = new Bot(); var t = new Stopwatch();
            for (int i = 0; i < 170; i++) { for (int s = 0; s < 2; s++) sim.Step(bot.Next(sim.Snapshot())); if (i == 50) { GL.Finish(); t.Start(); } r.Draw(sim.Snapshot(), v, 1920, 1080, true, true, false, true); }
            GL.Finish(); Console.WriteLine($"{t.Elapsed.TotalMilliseconds / 120:0.00} ms per frame at 1920x1080  {name}");
        }
        // Bot rides from different start moments: is the game actually rideable?
        var g = new Simulation(); var b = new Bot(); Phase was = Phase.Ready;
        for (int i = 0; i < 120 * 200; i++) { g.Step(b.Next(g.Snapshot())); var f = g.Snapshot(); if (f.Phase != was && f.Phase == Phase.Finished) Console.WriteLine($"bot ride {f.RideTime:0.0}s score {f.Score} {f.Message}"); was = f.Phase; }
        return 0;
    }

    public static int Shots(string dir)
    {
        Directory.CreateDirectory(dir); var r = new Renderer(); var sim = new Simulation(); var bot = new Bot();
        var on = new VisualSettings(true); var off = new VisualSettings(false); var flat = new VisualSettings(false); flat.SetFlat();
        void Run(double sec) { for (int i = 0; i < sec * 120; i++) { sim.Step(bot.Next(sim.Snapshot())); if (i % 2 == 0) r.Draw(sim.Snapshot(), on, 1600, 900, false, false, false, true); } }
        void Snap(string n, VisualSettings v, bool hud = false) { r.Draw(sim.Snapshot(), v, 1600, 900, hud, hud, false, true); r.Save(Path.Combine(dir, n + ".png")); }
        for (int i = 0; i < 5; i++)
        {
            Run(i == 0 ? 4 : 3.3); Snap($"{i}_after", on, i == 0); Snap($"{i}_flat", flat, i == 0); var f = sim.Snapshot(); Console.WriteLine($"{i} {f.Phase} rel={f.Pos.X - f.Curl:0.0} z={f.Pos.Z:0.0} v={f.Speed:0.0} head={f.Heading:0.00}");
            if (i is 0 or 2) Snap($"{i}_before", off, i == 0);
            if (i == 2) for (int k = 0; k < VisualSettings.Count; k++) { var v = new VisualSettings(false); v[k] = true; Snap($"only_{k + 1}", v); }
        }
        void Drive(SimInput input, double sec, string name)
        {
            for (int i = 0; i < sec * 120; i++) { sim.Step(input); if (i % 2 == 0) r.Draw(sim.Snapshot(), on, 1600, 900, false, false, false, true); }
            Snap(name, on); Snap(name + "_flat", flat); var f = sim.Snapshot(); Console.WriteLine($"{name} {f.Phase} y={f.Pos.Y:0.0} score={f.Score} {f.LastPopup.Text}");
        }
        Drive(new(1, false, false, false, false), .35, "carve"); Drive(new(0, false, false, true, false), .5, "crouch");
        Drive(default, .4, "air"); Drive(new(1, false, false, false, false), .75, "spin"); Drive(new(-1, false, true, false, false), 2, "stall"); Drive(new(0, false, true, false, false), 1.5, "wipe");
        Console.WriteLine($"gl={GL.GetError()}"); return 0;
    }

    /// <summary>Material inspection: moves only the drawn copy of the frame, never the game camera.</summary>
    public static int CloseUps(string dir)
    {
        Directory.CreateDirectory(dir); var r = new Renderer(); var on = new VisualSettings(true); var nomat = new VisualSettings(true); for (int k = 10; k < 14; k++) nomat[k] = false;
        var g = new Simulation(); var bot = new Bot(); for (int i = 0; i < 120 * 11; i++) { g.Step(bot.Next(g.Snapshot())); if (i % 4 == 0) r.Draw(g.Snapshot(), on, 320, 180, false, false, false, true); }
        var z = g.Snapshot(); System.Numerics.Vector3 V(float x, float y, float q) => new(x, y, q); var air = z with { Phase = Phase.Air, Pos = z.Pos + V(0, 6, 0) };
        void Look(string name, Frame f, System.Numerics.Vector3 from, System.Numerics.Vector3 to) { r.Draw(f with { CamPos = from, CamTarget = to }, on, 1200, 900, false, false, false, true); r.Save(Path.Combine(dir, name + ".png")); }
        Look("cu_back", z, z.Pos + V(-1.5f, 1.5f, 2.2f), z.Pos + V(0, .85f, 0)); Look("cu_suit", z, z.Pos + V(-.5f, 1.4f, 1.6f), z.Pos + V(.05f, .95f, .1f));
        Look("cu_deck", z, z.Pos + V(-.5f, 1.0f, 1.0f), z.Pos + V(0, .05f, 0)); Look("cu_under", air, z.Pos + V(-1.4f, 5.4f, 1.2f), z.Pos + V(0, 6.1f, 0));
        foreach (var (n, o) in new[] { ("cu_board1", V(.75f, .75f, -.35f)), ("cu_board2", V(-.2f, .75f, -.85f)), ("cu_board3", V(.5f, .5f, .75f)) }) Look(n, z, z.Pos + o, z.Pos + V(.12f, .1f, -.05f));
        Look("cu_lip", z, V(z.Curl + 7, 3.4f, 15), V(z.Curl - 3, 2.4f, 2)); Look("cu_water", z, V(z.Pos.X - 2, 2.2f, 11), V(z.Pos.X + 6, .5f, 4));
        Look("cu_coast", z, V(z.Pos.X, 14, -5), V(z.Pos.X + 90, 14, -190)); Look("cu_rock", z, V(z.Pos.X + 75, 9, -110), V(z.Pos.X + 120, 12, -230)); Look("cu_far", z, V(z.Pos.X, 25, 5), V(z.Pos.X + 200, 0, 30));
        foreach (var (n, v) in new[] { ("mat_off", nomat), ("mat_on", on) }) { r.Draw(z, v, 1600, 900, false, false, false, true); r.Save(Path.Combine(dir, n + ".png")); }
        Console.WriteLine($"gl={GL.GetError()}"); return 0;
    }

    /// <summary>
    /// Moves the view by a quarter pixel at a time and measures how much each pixel jumps beyond what a 3x supersampled
    /// picture does. Extra jumping is shimmer. The control run switches texture filtering off.
    /// </summary>
    public static int Shimmer(string? map)
    {
        const int W = 1280, H = 720, Steps = 6; var r = new Renderer(); var g = new Simulation(); var bot = new Bot(); for (int i = 0; i < 120 * 11; i++) g.Step(bot.Next(g.Snapshot()));
        var f = g.Snapshot(); var v = new VisualSettings(true); v[2] = false; v[8] = false; // no particles, no film grain
        float quarter = (f.CamTarget - f.CamPos).Length() * MathF.Tan(27 * MathF.PI / 180) * 2 / H / 4;
        var heat = new float[2][];
        double[] Flicker(int scale)
        {
            var sum = heat[scale == 1 ? 0 : 1] = new float[W * H];
            float[]? last = null; double far = 0, near = 0; int nf = 0, nn = 0;
            for (int s = 0; s < Steps; s++)
            {
                r.Draw(f with { CamTarget = f.CamTarget + new System.Numerics.Vector3(quarter * s, quarter * s * .6f, 0) }, v, W * scale, H * scale, false, false, false, true); var a = r.Brightness(scale);
                if (last != null) for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { double d = a[y * W + x] - last[y * W + x]; sum[y * W + x] += (float)(d * d); if (y > H * .42 && y < H * .72) { far += d * d; nf++; } else if (y < H * .42) { near += d * d; nn++; } }
                last = a;
            }
            return [Math.Sqrt(far / nf), Math.Sqrt(near / nn)];
        }
        foreach (bool filter in new[] { true, false })
        {
            r.Filtering(filter); var one = Flicker(1); var reference = Flicker(3);
            if (filter && map != null)
            {
                using var bmp = new Bitmap(W, H);
                for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { int c = Math.Clamp((int)((MathF.Sqrt(heat[0][y * W + x]) - MathF.Sqrt(heat[1][y * W + x])) * 5), 0, 255); bmp.SetPixel(x, H - 1 - y, Color.FromArgb(c, c, c)); }
                bmp.Save(map);
            }
            Console.WriteLine($"{(filter ? "distance fading on " : "filtering off      ")} far band: {one[0]:0.00} (supersampled {reference[0]:0.00}, excess {one[0] / reference[0] - 1:P0})   near: {one[1]:0.00} (supersampled {reference[1]:0.00}, excess {one[1] / reference[1] - 1:P0})");
        }
        return 0;
    }

    /// <summary>Lighting before and after, from the real game camera at several moments of one ride, plus close views.</summary>
    public static int Light(string dir)
    {
        Directory.CreateDirectory(dir); var r = new Renderer(); var on = new VisualSettings(true); var old = new VisualSettings(true); for (int k = 21; k < 24; k++) old[k] = false;
        var g = new Simulation(); var bot = new Bot(); var yaw = new List<double>(); int shot = 0; Frame z = default;
        for (int i = 0; i <= 120 * 62; i++)
        {
            g.Step(bot.Next(g.Snapshot())); var f = g.Snapshot(); var d = f.CamTarget - f.CamPos; if (f.Phase != Phase.Ready) yaw.Add(Math.Atan2(-d.Z, d.X) * 180 / Math.PI);
            if (i % (120 * 12) > 120 * 11 - 90 && i % 3 == 0) r.Draw(f, on, 320, 180, false, false, false, true);
            if (i % (120 * 12) == 120 * 11) { Snap($"ride{shot}", f, on); Snap($"ride{shot++}_before", f, old); if (shot == 1) z = f; }
        }
        for (int k = 14; k < VisualSettings.Count; k++) { var v = new VisualSettings(true); v[k] = false; Snap("without_" + VisualSettings.Names[k].Replace(' ', '_'), z, v); }
        System.Numerics.Vector3 V(float x, float y, float q) => new(x, y, q);
        Snap("near", z with { CamPos = z.Pos + V(-2.2f, 1.3f, 2.6f), CamTarget = z.Pos + V(0, .9f, 0) }, on); Snap("near_norim", z with { CamPos = z.Pos + V(-2.2f, 1.3f, 2.6f), CamTarget = z.Pos + V(0, .9f, 0) }, NoRim());
        Snap("up", z with { CamPos = V(z.Pos.X, 9, 12), CamTarget = V(z.Pos.X + 10, 14, 2) }, on); Snap("coast", z with { CamPos = V(z.Pos.X, 14, -5), CamTarget = V(z.Pos.X + 90, 14, -150) }, on);
        yaw.Sort(); Console.WriteLine($"camera faces {yaw[yaw.Count / 20]:0}..{yaw[yaw.Count / 2]:0}..{yaw[yaw.Count * 19 / 20]:0} degrees (5%, median, 95%)  gl={GL.GetError()}"); return 0;
        void Snap(string n, Frame f, VisualSettings v) { r.Draw(f, v, 1600, 900, false, false, false, true); r.Save(Path.Combine(dir, n + ".png")); }
        static VisualSettings NoRim() { var v = new VisualSettings(true); v[18] = false; return v; }
    }

    /// <summary>Title card, welcome page and paddle-out at fixed moments, and a test that the last frame joins the game.</summary>
    public static int Opening(string dir)
    {
        Directory.CreateDirectory(dir); var r = new Renderer(); var v = new VisualSettings(true);
        void Run(Scenes s, params float[] at)
        {
            var o = new Opening(s); r.Scene = o; float t = 0;
            foreach (float stop in at) { for (; t < stop - 1e-4f; t += 1 / 60f) { o.Update(1 / 60.0); if (stop - t < .5f || ((int)(t * 60) & 7) == 0) r.Draw(o.Frame, v, 320, 180, false, false, false, true); } o.Seek(stop); r.Veil = 0; r.Draw(o.Frame, v, 1600, 900, true, false, false, true); r.Save(Path.Combine(dir, $"{s}_{stop:00.0}.png".ToLower()));
                if (s == Scenes.Title) continue; var m = o.Frame.Pos; r.Draw(o.Frame with { CamPos = m + new System.Numerics.Vector3(1.9f, 1.1f, 1.9f), CamTarget = m + new System.Numerics.Vector3(0, .4f, 0) }, v, 1200, 675, false, false, false, true); r.Save(Path.Combine(dir, $"near_{s}_{stop:00.0}.png".ToLower())); }
            if (s == Scenes.Paddle) { var a = o.Frame; var b = new Simulation().Snapshot(); Console.WriteLine($"join: position {(a.Pos - b.Pos).Length():0.0000} camera {(a.CamPos - b.CamPos).Length():0.0000} target {(a.CamTarget - b.CamTarget).Length():0.0000} heading {a.Heading - b.Heading:0.0000} curl {a.Curl - b.Curl:0.0000}"); }
        }
        Run(Scenes.Title, 1.2f, 5f); Run(Scenes.Welcome, 3f); Run(Scenes.Paddle, .7f, 2.2f, 2.8f, 5.8f, 8f, 10f, 11.5f, 12.1f, 12.5f, 13f, Render.Opening.Length);
        r.Scene = null; var g = new Simulation(); g.Step(new(0, false, false, false, true));
        for (int i = 0; i < 480; i++)
        {
            g.Step(i < 110 ? new(1, false, false, false, false) : i < 190 ? new(-1, true, false, false, false) : i < 270 ? new(0, true, false, false, false) : i < 330 ? new(0, false, false, true, false) : default); var f = g.Snapshot(); if (i % 2 == 0) r.Draw(f, v, 320, 180, false, false, false, true);
            if (i % 40 == 39) { r.Draw(f with { CamPos = f.Pos + new System.Numerics.Vector3(-1.7f, 1.3f, 2.3f), CamTarget = f.Pos + new System.Numerics.Vector3(0, .75f, 0) }, v, 1200, 675, false, false, false, true); r.Save(Path.Combine(dir, $"ride_{i:000}.png")); }
        }
        Console.WriteLine($"gl={GL.GetError()}"); return 0;
    }

    /// <summary>The three ways to fall, in steps, seen from the game camera. Also checks that the body stays in one piece.</summary>
    public static int Falls(string dir)
    {
        Directory.CreateDirectory(dir); var r = new Renderer(); var v = new VisualSettings(true);
        foreach (string kind in new[] { "curl", "sideways", "speed" })
        {
            var g = new Simulation(); g.Step(new(0, false, false, false, true)); float t = 0; int shot = 0; Frame held = default; float[] at = [.1f, .35f, .7f, 1.1f, 1.7f, 2.5f, 4.5f, 7f];
            for (int i = 0; i < 120 * 60 && t < 7.1f; i++)
            {
                var f = g.Snapshot(); bool down = f.Phase is Phase.Wipeout or Phase.Finished || held.Time > 0;
                // Running out of speed is rare on this wave, so that one is staged on a copy of a normal frame.
                if (kind == "speed" && i == 200) { held = f with { Phase = Phase.Wipeout, Message = "Lost all your speed", Speed = 2 }; down = true; }
                SimInput n = kind switch { "curl" => new(f.Pos.Z > 5 ? -1 : 0, false, true, false, false), "sideways" => f.Phase == Phase.Air ? new(1, false, false, false, false) : new(0, true, false, i % 120 > 60 && i > 60, false), _ => default };
                if (held.Time > 0) held = held with { Time = held.Time + Simulation.Dt, PhaseTime = t }; else g.Step(down ? default : n);
                if (down) t += Simulation.Dt; var show = held.Time > 0 ? held : g.Snapshot();
                if (i % 2 == 0) r.Draw(show, v, 320, 180, false, false, false, true);
                if (!down || shot >= at.Length || t < at[shot]) continue;
                r.Draw(show, v, 1200, 675, false, false, false, true); r.Save(Path.Combine(dir, $"{kind}_{shot}.png")); var m = r.BodyMiddle;
                r.Draw(show with { CamPos = m + new System.Numerics.Vector3(-1.6f, .9f, 2.6f), CamTarget = m }, v, 1200, 675, false, false, false, true); r.Save(Path.Combine(dir, $"near_{kind}_{shot++}.png"));
            }
            Console.WriteLine($"{kind}: {r.BodyReport()}");
        }
        Console.WriteLine($"gl={GL.GetError()}"); return 0;
    }

    /// <summary>Spray: pictures with the older and the new particles, and measurements of how the new ones behave.</summary>
    public static int Spray(string dir)
    {
        Directory.CreateDirectory(dir); var r = new Renderer(); var on = new VisualSettings(true); var old = new VisualSettings(true); old[24] = false; var p = r.Particles; int bad = 0;
        void Say(bool ok, string text) { if (!ok) bad++; Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {text}"); }
        void Snap(string n, Frame f, VisualSettings v) { r.Draw(f, v, 1600, 900, false, false, false, true); r.Save(Path.Combine(dir, n + ".png")); }
        void Both(string n, Frame f) { Snap(n + "_old", f, old); Snap(n + "_new", f, on); var q = f with { CamPos = f.Pos + new System.Numerics.Vector3(-2.6f, 1.5f, 4.2f), CamTarget = f.Pos + new System.Numerics.Vector3(0, .6f, 0) }; Snap(n + "_near", q, on); }

        // One ride on fixed inputs: carve hard both ways, jump, land, then fall.
        var sim = new Simulation(); var bot = new Bot(); sim.Step(new(0, false, false, false, true)); Phase was = Phase.Ready; float since = 0, held = 0; int frame = 0;
        var turns = new List<(float Hard, int Drops, int Mist)>(); var perFrame = new List<(int D, int M)>(); var bursts = new Dictionary<string, int>(); bool sane = true; int under = 0, liveDrops = 0, liveMist = 0; var done = new HashSet<string>();
        for (int i = 0; i < 120 * 34; i++)
        {
            var f = sim.Snapshot(); float t = i / 120f; var input = bot.Next(f);
            if (t > 9 && f.Phase == Phase.Riding) input = t % 5 < .5f ? new(0, true, false, false, false) : t % 5 < 1 ? new(0, false, false, true, false) : input;
            if (t > 27 && f.Phase == Phase.Riding) input = new(f.Pos.Z > 5 ? -1 : 0, false, true, false, false);
            sim.Step(input); f = sim.Snapshot(); since = f.Phase == was ? since + Simulation.Dt : 0;
            if (i % 2 == 1)
            {
                r.Draw(f, on, 320, 180, false, false, false, true); frame++; var (d, m) = p.Released; perFrame.Add((d.Sum(), m.Sum()));
                held = MathF.Abs(p.Turn) > .5f ? held + 1 / 60f : 0; if (f.Phase == Phase.Riding && since > .3f) turns.Add((MathF.Abs(p.Turn), d[0], m[0]));
                for (int k = 1; k < 4; k++) if (d[k] > 0) { string n = ((Particles.Kind)k).ToString(); bursts[n] = Math.Max(bursts.GetValueOrDefault(n), d[k]); }
                if (frame % 20 == 0)
                {
                    var (a, b) = p.Read(); sane &= a.All(float.IsFinite) && b.All(float.IsFinite); int nd = 0, nm = 0;
                    for (int k = 0; k < a.Length; k += Particles.Floats) if (a[k + 7] > 0) { nd++; if (a[k + 1] < WaveShape.Surface(a[k] - f.Curl, a[k + 2]) - .15f) under++; }
                    for (int k = 0; k < b.Length; k += Particles.Floats) if (b[k + 7] > 0) nm++;
                    liveDrops = Math.Max(liveDrops, nd); liveMist = Math.Max(liveMist, nm);
                }
            }
            void Once(string n, bool when) { if (when && done.Add(n)) Both(n, f); }
            if (t > 2)
            {
                bool riding = f.Phase == Phase.Riding && since > .5f; Once("straight", riding && MathF.Abs(p.Turn) < .05f); Once("turn_up", riding && held > .3f && p.Turn < 0); Once("turn_down", riding && held > .25f && p.Turn > 0);
                Once("takeoff", f.Phase == Phase.Air && since > .12f); Once("landing", t > 9 && f.Phase == Phase.Riding && since is > .12f and < .2f); Once("fall", f.Phase == Phase.Wipeout && since > .2f);
            }
            was = f.Phase;
        }
        Console.WriteLine($"pictures: {string.Join(", ", done)}");
        var hard = turns.Where(x => x.Hard > .02f).ToArray(); double mx = hard.Average(x => x.Hard), my = hard.Average(x => x.Drops), c = hard.Sum(x => (x.Hard - mx) * (x.Drops - my)) / Math.Sqrt(hard.Sum(x => Math.Pow(x.Hard - mx, 2)) * hard.Sum(x => Math.Pow(x.Drops - my, 2)));
        Say(c > .98, $"rail spray follows the turn: correlation {c:0.000} over {hard.Length} frames, hardest turn {hard.Max(x => x.Hard):0.00}, most drops in a frame {hard.Max(x => x.Drops)}");
        foreach (string n in new[] { "Takeoff", "Landing", "Fall" }) Say(bursts.GetValueOrDefault(n) > 200, $"{n} burst: {bursts.GetValueOrDefault(n)} drops");
        int Window(Func<(int D, int M), int> pick, int frames) { int best = 0, sum = 0; for (int i = 0; i < perFrame.Count; i++) { sum += pick(perFrame[i]); if (i >= frames) sum -= pick(perFrame[i - frames]); best = Math.Max(best, sum); } return best; }
        int wd = Window(x => x.D, 67), wm = Window(x => x.M, 151); Say(wd < Particles.Drops && wm < Particles.Mists, $"room for everything: {wd} of {Particles.Drops} drops and {wm} of {Particles.Mists} mist released within one lifetime; alive at once {liveDrops} and {liveMist}");
        Say(sane, "all numbers finite"); Say(under == 0, $"drops left alive under water: {under}");

        // Follow single particles through the air.
        void Follow(bool mist)
        {
            float[] Now() { var q = p.Read(); return mist ? q.Mist : q.Drops; }
            var f = sim.Snapshot(); float t0 = f.Time + 100; var a = new float[0]; for (int i = 0; i < 90; i++) r.Draw(f with { Time = t0 + i / 60f }, on, 320, 180, false, false, false, true); a = Now();
            for (int i = 90; i < 108; i++) r.Draw(f with { Time = t0 + i / 60f }, on, 320, 180, false, false, false, true); var b = Now(); double fall = 0, slow = 0, grow = 0; int n = 0;
            for (int k = 0; k < a.Length; k += Particles.Floats)
            {
                // Same particle in both readings, released from the crest and still high in the air.
                if (a[k + 7] <= 0 || b[k + 7] != a[k + 7] || b[k + 11] != a[k + 11] || a[k + 3] > .25f || b[k + 1] < WaveShape.Surface(b[k] - f.Curl, b[k + 2]) + .4f) continue;
                n++; fall += a[k + 5] - b[k + 5]; slow += (b[k + 4] - .3f) / (Math.Abs(a[k + 4] - .3f) < .2f ? float.NaN : a[k + 4] - .3f) is var q && double.IsNaN(q) ? .5 : q; grow += b[k + 8] / a[k + 8];
            }
            fall /= n; slow /= n; grow /= n; if (mist) Say(n > 20 && fall < 1.6 && slow < .6 && grow > 1.2, $"mist: loses {fall:0.0} m/s upward in 0.3 s, keeps {slow:P0} of its sideways speed, grows {grow:0.0} times ({n} followed)");
            else Say(n > 20 && fall > 2.5 && Math.Abs(grow - 1) < .01, $"drops: fall {fall:0.0} m/s faster after 0.3 s, size unchanged ({n} followed)");
        }
        Follow(false); Follow(true);

        // How much particles change the picture on the wetsuit itself, with and without the thinning. Only what is in front of
        // the surfer can show there. Repainting the suit finds which pixels belong to it.
        var g = new Simulation(); g.Step(new(0, false, false, false, true)); var gb = new Bot(); var off = new VisualSettings(true); off[2] = off[24] = off[8] = on[8] = false; var bare = new VisualSettings(true); bare[2] = bare[24] = bare[8] = bare[12] = false; double with = 0, without = 0; int shots = 0;
        for (int i = 0; i < 120 * 14; i++)
        {
            g.Step(gb.Next(g.Snapshot())); if (i % 2 == 0) continue; var f = g.Snapshot(); r.Draw(f, on, 320, 180, false, false, false, true); if (i < 240 || p.Turn > -.3f || i % 10 != 1) continue;
            float[] Look(VisualSettings v, bool thin) { p.Thin = thin; r.Draw(f, v, 1280, 720, false, false, false, true); p.Thin = true; return r.Brightness(1); }
            float[] clear = Look(off, true), other = Look(bare, true), thinned = Look(on, true), full = Look(on, false); shots++;
            for (int k = 0; k < clear.Length; k++) if (Math.Abs(other[k] - clear[k]) > 3) { with += Math.Abs(thinned[k] - clear[k]); without += Math.Abs(full[k] - clear[k]); }
        }
        Say(shots > 3 && with < without * .35, $"on the surfer, spray in front changes the picture {with / without:P0} as much as it would without thinning ({shots} pictures in turns towards the camera)");
        uint err = GL.GetError(); Say(err == 0, $"gl={err}"); return bad;
    }

    /// <summary>A short demo for the README: title card, a bot ride, then a wipeout. Frames only; a script makes the GIF.</summary>
    public static int Clip(string dir)
    {
        Directory.CreateDirectory(dir); var r = new Renderer(); var v = new VisualSettings(true); const int W = 960, H = 540; int n = 0;
        void Shot(Frame f, bool text = false) { r.Draw(f, v, W, H, text, false, false, true); r.Save(Path.Combine(dir, $"clip_{n++:0000}.png")); }
        // Title card, with the name faded in over the moving backdrop.
        var o = new Opening(Scenes.Title); r.Scene = o;
        for (int i = 0; i < 40; i++) { o.Update(1 / 12.0); if (i >= 16) Shot(o.Frame, true); }
        r.Scene = null;
        // Bot ride, then a jump spun too far, which lands sideways.
        var sim = new Simulation(); sim.Step(new(0, false, false, false, true)); var bot = new Bot(); bool falling = false; int fell = 0;
        for (int i = 0; i < 120; i++)
        {
            for (int k = 0; k < 10; k++)
            {
                var f = sim.Snapshot(); bool down = f.Phase is Phase.Wipeout or Phase.Finished;
                SimInput inp = i < 66 && !falling ? bot.Next(f) : down ? default : f.Phase == Phase.Air ? new(1, false, false, false, false) : new(0, true, false, i % 10 < 7, false);
                sim.Step(inp);
            }
            var s2 = sim.Snapshot(); if (s2.Phase is Phase.Wipeout or Phase.Finished) { falling = true; fell++; }
            Shot(s2); if (fell > 36) break;
        }
        Console.WriteLine($"{n} frames  gl={GL.GetError()}"); return 0;
    }

    /// <summary>GPU time per drawing pass with everything on, sampled across a whole ride.</summary>
    public static int Profile()
    {
        var r = new Renderer(); var v = new VisualSettings(true); var sim = new Simulation(); var bot = new Bot(); var t = new Stopwatch(); int frames = 0;
        for (int i = 0; i < 120 * 60; i++)
        {
            sim.Step(bot.Next(sim.Snapshot())); if (i < 600 || i % 40 >= 4) continue;
            if (i % 40 == 1) r.Timings ??= new(); // warmed up
            var f = sim.Snapshot(); t.Start(); r.Draw(f, v, 1920, 1080, true, true, false, true); t.Stop(); if (r.Timings != null) frames++; else t.Reset();
        }
        foreach (var (name, ns) in r.Timings!) Console.WriteLine($"{ns / frames / 1e6,6:0.00} ms  {name}");
        Console.WriteLine($"{r.Timings.Values.Sum() / frames / 1e6,6:0.00} ms  GPU total   ({t.Elapsed.TotalMilliseconds / frames:0.00} ms processor and GPU together, {frames} frames)"); return 0;
    }
}
