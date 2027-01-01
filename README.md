# Point Break Run

Third-person surfing game in C# with OpenGL 3.3. No packages or art files; needs the .NET 10 SDK on Windows.

![Demo](docs/demo.gif)

*Title card, a ride, and a wipeout. The clip is recorded from the game itself.*

## Play it now

**[Download the latest Windows build](https://github.com/JoeyHanma69/point-break-run/releases/latest)**, unzip it and run `SurfGame.exe`. Nothing to install: the build is self-contained, so the .NET runtime is bundled in. 64-bit Windows 10/11. (SmartScreen may warn about an unrecognised app, because the build is not code-signed.)

## Build from source

Needs the .NET 10 SDK on Windows.

    dotnet run -c Release

The game opens with a title card and a welcome page. Press Start and the surfer paddles out, sees the big wave, turns, paddles into it and stands up. The ride starts on the exact frame where the paddle-out ends.

| Title card | Paddling out |
| --- | --- |
| ![Title card](docs/title.jpg) | ![Paddling out](docs/paddle.jpg) |
| **The big one arrives** | **Wipeout** |
| ![The wave](docs/wave.jpg) | ![Wipeout](docs/fall.jpg) |

## Controls

| Key | Action |
| --- | --- |
| A / D or Left / Right | Carve up / down the face, spin in the air |
| W or Up | Pump |
| S or Down | Stall |
| Hold and release Space | Jump |
| R, P, Esc | Restart, pause, quit |
| 1 to 9 and -, or click a row | Toggle one visual upgrade |
| F1 to F4 | Toggle water, rock, wetsuit and board materials |
| F5 to F9 | Toggle low sun, sunset sky, haze into sky, warm and cool light, surfer rim light |
| F11, F12 | Toggle light through water, lit clouds |
| =, [, ] | Toggle moving surfer, full body falls, opening scenes (from the next screen on) |
| \\ | Toggle GPU spray and mist |
| Any key, Space, Enter | Next screen; skip the paddle-out |
| 0 | All upgrades on / off |
| F | Flat colours: generated shapes on, shading effects off and materials off |
| H | Hide the toggle panel |

The rock, wetsuit and board materials show only while the matching shape (7, 6 and -) is on.
The water material brings its own water shading and foam, so while it is on, 1 has no effect and 2 only controls the board wake.
The GPU spray and mist replace the older spray, so while they are on, 3 has no effect.

## License

MIT. See [LICENSE](LICENSE). You may use, copy, change and redistribute the code,
including for your own projects, as long as you keep the copyright and licence
notice.

## Security

Found a crash or a memory-safety problem in the unsafe interop code? See
[SECURITY.md](SECURITY.md) for how to report it privately. The game runs locally,
reads no files you do not give it, and makes no network connections.

## Legal

- The game is provided "as is", with no warranty of any kind, as stated in the
  licence. You play it at your own risk.
- It is a work of fiction for entertainment. The break, the coast and the surfer
  are invented and are not based on any real place, event or person.
- It is not affiliated with, sponsored by or endorsed by any company or brand.
- **On reverse engineering:** this is open source. The full source is published
  here and the MIT licence lets anyone read, build and modify it, so reverse
  engineering cannot be, and is not, prevented. If you need a closed build whose
  internals are hidden, this project does not provide one.

## Layout

- `Sim/` holds controls, physics, camera path and scoring. It uses nothing from `Render/`.
- `Render/` holds everything visual. It receives a read-only `Frame` copy of the game state.

- `Render/Opening.cs` holds the title card, welcome page and paddle-out. The game itself is not stepped while they play.
- `Render/Rig.cs` holds blendable body poses, `Render/Motion.cs` the surfer's movement while riding, `Render/Ragdoll.cs` the falling body.
- `Render/Particles.cs` releases spray and mist and `Render/ParticleShaders.cs` moves and draws them on the graphics card.
- `Render/Materials.cs` generates the textures at start-up; `Render/PbrShaders.cs` holds the material shaders.

## Checks

- `dotnet run -c Release -- --verify` plays the same inputs under every toggle setup and compares the full game state. Add `0 2` and `1 2` to run it as two halves side by side.
- `dotnet run -c Release -- --bench` measures frame time.
- `dotnet run -c Release -- --profile` measures GPU time per drawing pass.
- `dotnet run -c Release -- --shots FOLDER` saves before and after images.
- `dotnet run -c Release -- --opening FOLDER` saves the opening scenes and checks that they join the game exactly.
- `dotnet run -c Release -- --falls FOLDER` saves the three kinds of fall step by step.
- `dotnet run -c Release -- --closeups FOLDER` saves material close-ups.
- `dotnet run -c Release -- --light FOLDER` saves lighting before and after images from the game camera.
- `dotnet run -c Release -- --spray FOLDER` saves old and new spray side by side and measures how the particles behave.
- `dotnet run -c Release -- --shimmer` compares frame-to-frame flicker with a supersampled reference.
- `dotnet run -c Release -- --demo` lets the bot play.
