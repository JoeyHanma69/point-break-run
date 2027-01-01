using System.Numerics;
namespace SurfGame.Sim;

public enum Phase { Ready, Riding, Air, Wipeout, Finished }

public readonly record struct SimInput(float Steer, bool Pump, bool Stall, bool Jump, bool Restart);

public readonly record struct Popup(string Text, int Points, float Born);

/// <summary>Read-only copy of the game state. This is all the renderer ever receives.</summary>
public readonly record struct Frame
{
    public Phase Phase { get; init; }
    public float Time { get; init; }
    public float RideTime { get; init; }
    public float PhaseTime { get; init; }
    public Vector3 Pos { get; init; }
    public float Heading { get; init; }
    public float Speed { get; init; }
    public float Lean { get; init; }
    public float Crouch { get; init; }
    public float Curl { get; init; }
    public Vector3 CamPos { get; init; }
    public Vector3 CamTarget { get; init; }
    public int Score { get; init; }
    public int Best { get; init; }
    public int Combo { get; init; }
    public string Message { get; init; }
    public Popup LastPopup { get; init; }

    public static Frame Lerp(in Frame a, in Frame b, float t)
    {
        if (b.Time < a.Time || Vector3.DistanceSquared(a.Pos, b.Pos) > 9) return b;
        return b with
        {
            Time = a.Time + (b.Time - a.Time) * t,
            Pos = Vector3.Lerp(a.Pos, b.Pos, t),
            Heading = a.Heading + Simulation.Wrap(b.Heading - a.Heading) * t,
            Lean = a.Lean + (b.Lean - a.Lean) * t,
            Crouch = a.Crouch + (b.Crouch - a.Crouch) * t,
            Curl = a.Curl + (b.Curl - a.Curl) * t,
            CamPos = Vector3.Lerp(a.CamPos, b.CamPos, t),
            CamTarget = Vector3.Lerp(a.CamTarget, b.CamTarget, t),
        };
    }
}

/// <summary>
/// Controls, physics, camera path and scoring. Fixed step, deterministic, and with no
/// reference to anything in SurfGame.Render.
/// Heading 0 points down the line (+x). Positive heading points down the face (+z).
/// </summary>
public sealed class Simulation
{
    public const float Dt = 1f / 120f;
    public const float RideLength = 75f;

    Phase phase; float time, rideTime, phaseTime;
    float x, y, z, v, heading, lean, crouch, curl, charge;
    float vx, vy, vz, airTime, airSpin, turnSum;
    bool jumpWas;
    float score, comboUntil; int combo, best;
    string message = ""; Popup popup;
    Vector3 cam, look;

    public Simulation() => Reset(Phase.Ready);

    void Reset(Phase p)
    {
        phase = p; time = rideTime = phaseTime = 0;
        curl = 0; x = 9; z = 4; y = Wave.H(9, 4); v = 10; heading = 0.1f;
        lean = crouch = charge = airTime = airSpin = turnSum = vx = vy = vz = 0;
        score = comboUntil = 0; combo = 1; message = ""; popup = new("", 0, -99);
        cam = CamGoal(); look = LookGoal();
    }

    public static float Wrap(float a) => a - MathF.Tau * MathF.Round(a / MathF.Tau);
    static float Ease(float from, float to, float rate) => from + (to - from) * (1 - MathF.Exp(-rate * Dt));
    float CurlSpeed => 7.6f + 1.6f * MathF.Min(1, rideTime / 60) + 0.7f * MathF.Sin(rideTime * 0.45f);

    void Go(Phase p, string msg = "") { phase = p; phaseTime = 0; message = msg; }

    public void Step(in SimInput input)
    {
        time += Dt; phaseTime += Dt;
        if (input.Restart) { Reset(Phase.Riding); jumpWas = input.Jump; return; }
        bool released = jumpWas && !input.Jump;
        bool pressed = !jumpWas && input.Jump;
        jumpWas = input.Jump;

        switch (phase)
        {
            case Phase.Ready: if (pressed) Go(Phase.Riding); break;
            case Phase.Riding: Ride(input, released); break;
            case Phase.Air: Fly(input); break;
            case Phase.Wipeout:
                x += v * 0.4f * Dt; v = Ease(v, 0, 1.5f); curl += CurlSpeed * MathF.Exp(-phaseTime) * Dt;
                y = Wave.H(x - curl, z) - 0.3f;
                if (phaseTime > 2.2f) End(message);
                break;
            case Phase.Finished:
                if (pressed && phaseTime > 0.6f) { Reset(Phase.Riding); return; }
                break;
        }
        if (time > comboUntil) combo = 1;
        cam = Vector3.Lerp(cam, CamGoal(), 1 - MathF.Exp(-6 * Dt));
        look = Vector3.Lerp(look, LookGoal(), 1 - MathF.Exp(-9 * Dt));
        cam.Y = MathF.Max(cam.Y, Wave.H(cam.X - curl, cam.Z) + 1.1f);
    }

    void End(string msg) { best = Math.Max(best, (int)score); Go(Phase.Finished, msg); }

    void AdvanceRide()
    {
        rideTime += Dt; curl += CurlSpeed * Dt;
        if (rideTime >= RideLength) { Award("Full ride", 1000); End("You rode it all the way"); }
    }

    void Ride(in SimInput input, bool released)
    {
        float rel = x - curl;
        var slope = Wave.Slope(rel, z);
        float steep = MathF.Max(0, -slope.Y);
        var dir = new Vector2(MathF.Cos(heading), MathF.Sin(heading));

        // Steering, with a gentle return to trim and a nudge back down from the lip.
        float grip = Math.Clamp(v / 8f, 0.35f, 1.15f);
        float rate = input.Steer * 2.7f * grip * (input.Pump ? 0.75f : 1f);
        if (MathF.Abs(input.Steer) < 0.1f)
            rate = (0.12f + (z < 1.8f ? 0.5f : 0) - heading) * 1.4f;
        heading = Math.Clamp(heading + rate * Dt, -2.7f, 2.7f);
        lean = Ease(lean, input.Steer * grip, 7);

        // Speed: gravity along the board, push from the steep face, drag.
        float pocket = 1 + 0.35f * Wave.Smooth(14, 2, rel);
        float drag = 0.042f * (input.Stall ? 3f : 1f);
        float accel = 5.9f * -Vector2.Dot(slope, dir) + 6f * steep * pocket
                    + (input.Pump ? 2.2f * steep : 0) - drag * v * v - 0.25f;
        v = Math.Clamp(v + accel * Dt, 0, 17);
        x += v * dir.X * Dt;
        z += (v * dir.Y - 1.5f * steep) * Dt;
        y = Wave.H(x - curl, z);

        if (input.Jump) charge = MathF.Min(1, charge + Dt / 0.5f);
        crouch = Ease(crouch, input.Jump ? 0.5f + 0.5f * charge : input.Pump ? 0.75f : 0.3f + 0.3f * MathF.Abs(lean), 9);

        score += (6 + 14 * Wave.Smooth(14, 3, rel)) * combo * Dt;
        TrackTurn(rate);
        AdvanceRide();
        if (phase != Phase.Riding) return;

        float climb = -v * MathF.Sin(heading);
        if (z < 0.7f && climb > 3.2f)
            Launch(MathF.Max(v * MathF.Cos(heading), CurlSpeed), 1.8f + 0.55f * climb + 2f * charge, 2.3f);
        else if (released)
            Launch(v * dir.X, 2.6f + 3f * charge, v * dir.Y);
        else if (x - curl < -1.5f) Go(Phase.Wipeout, "Caught by the curl");
        else if (z < -2.6f) End("Out over the back");
        else if (v < 2.2f) Go(Phase.Wipeout, "Lost all your speed");
        if (!input.Jump) charge = 0;
    }

    void Launch(float sx, float sy, float sz)
    {
        vx = sx; vy = sy; vz = sz; airTime = airSpin = turnSum = charge = 0; y += 0.05f;
        Go(Phase.Air);
    }

    void Fly(in SimInput input)
    {
        airTime += Dt; vy -= 9.8f * Dt;
        x += vx * Dt; y += vy * Dt; z += vz * Dt;
        float travel = MathF.Atan2(vz, vx);
        float spin = MathF.Abs(input.Steer) > 0.1f ? input.Steer * 5.8f : Wrap(travel - heading) * 3.2f;
        heading += spin * Dt; airSpin += spin * Dt;
        lean = Ease(lean, input.Steer * 0.4f, 6);
        crouch = Ease(crouch, 0.85f, 8);
        AdvanceRide();
        if (phase != Phase.Air || y > Wave.H(x - curl, z)) return;

        y = Wave.H(x - curl, z);
        if (MathF.Abs(Wrap(heading - travel)) > 1.05f) { v = 6; Go(Phase.Wipeout, "Landed sideways"); return; }
        heading = Wrap(heading);
        v = Math.Clamp(MathF.Sqrt(vx * vx + vz * vz), 6, 15);
        if (airTime > 0.45f)
        {
            int turns = (int)MathF.Round(MathF.Abs(airSpin) / MathF.Tau);
            Award(turns > 0 ? $"Air {turns * 360}" : "Air", 120 + 160 * airTime + 400 * turns);
        }
        Go(Phase.Riding);
    }

    void TrackTurn(float rate)
    {
        if (MathF.Abs(rate) > 1f && (turnSum == 0 || MathF.Sign(rate) == MathF.Sign(turnSum))) { turnSum += rate * Dt; return; }
        float size = MathF.Abs(turnSum);
        if (size > 1f && v > 5)
            Award(MathF.Abs(heading) > 1.7f ? "Cutback" : z < 2.8f ? "Snap" : turnSum < 0 ? "Bottom turn" : "Carve", size * v * 8);
        turnSum = 0;
    }

    void Award(string name, float points)
    {
        int p = (int)points * combo;
        score += p; popup = new(combo > 1 ? $"{name}  x{combo}" : name, p, time);
        combo = Math.Min(combo + 1, 5); comboUntil = time + 5;
    }

    Vector3 CamGoal() => new(x - 5.6f, y * 0.55f + 2.5f, z * 0.6f + 8.6f);
    Vector3 LookGoal() => new(x + 2.2f, y * 0.85f + 1.1f, z * 0.9f);

    public Frame Snapshot() => new()
    {
        Phase = phase, Time = time, RideTime = rideTime, PhaseTime = phaseTime, Pos = new(x, y, z),
        Heading = heading, Speed = v, Lean = lean, Crouch = crouch, Curl = curl,
        CamPos = cam, CamTarget = look, Score = (int)score, Best = best, Combo = combo,
        Message = message, LastPopup = popup,
    };
}

/// <summary>Plays the game through the normal inputs. Used for the demo and the checks.</summary>
public sealed class Bot
{
    bool climbing; int tick;
    public SimInput Next(in Frame f)
    {
        tick++;
        if (f.Phase is Phase.Ready or Phase.Finished) return new(0, false, false, tick % 60 < 10, false);
        if (f.Phase != Phase.Riding) return default;
        float rel = f.Pos.X - f.Curl;
        if (f.Pos.Z > 6.2f) climbing = true;
        if (f.Pos.Z < 2.4f) climbing = false;
        float goal = climbing ? (rel > 7 && f.Speed > 8 ? -1.15f : -0.6f) : (rel > 13 ? 1.0f : 0.55f);
        return new(Math.Clamp((goal - f.Heading) * 3, -1, 1), rel < 8, rel > 16, false, false);
    }
}
