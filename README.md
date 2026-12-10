# Frostbite Run (MonoGame / Visual Studio)

![Level 7, Blizzard Ridge](docs/gameplay.png)

## Download
**[Download the Windows installer (64-bit)](https://github.com/willowbrown/FrostbiteRun/releases/latest/download/FrostbiteRun-Setup.exe)**, run it and start Frostbite Run from the Start menu. Nothing else needs to be installed. Prefer no installer? Get the [portable zip](https://github.com/willowbrown/FrostbiteRun/releases/latest/download/FrostbiteRun-win-x64.zip), unzip it anywhere and run `FrostbiteRun.exe`. (Windows may show "Windows protected your PC": click **More info**, then **Run anyway**.)

**Mac:** download the disk image for your Mac, [Apple Silicon](https://github.com/willowbrown/FrostbiteRun/releases/latest/download/FrostbiteRun-macOS-AppleSilicon.dmg) (M1 and later) or [Intel](https://github.com/willowbrown/FrostbiteRun/releases/latest/download/FrostbiteRun-macOS-Intel.dmg), open it and drag **Frostbite Run** onto Applications. The first time, right-click the app and choose **Open**, because it isn't signed with an Apple developer certificate. (Zips: [Apple Silicon](https://github.com/willowbrown/FrostbiteRun/releases/latest/download/FrostbiteRun-macOS-AppleSilicon.zip), [Intel](https://github.com/willowbrown/FrostbiteRun/releases/latest/download/FrostbiteRun-macOS-Intel.zip).)

All releases are on the [releases page](https://github.com/willowbrown/FrostbiteRun/releases).

![Title screen and level select](docs/title.png)

A snowy side-scroller with twelve levels, each harder than the last (four themes, three tints each). Gaps widen, platforms shrink, floor spikes, ceiling icicles and exploding snowflakes multiply. `LevelGen.cs` builds them, and `LevelVerifier.cs` is a bot that proves each one is beatable (`FrostbiteRun.exe --verify report.txt`). Plain C# on .NET 10 + MonoGame (DesktopGL).
All art is generated in code, so there are no assets or content pipeline.

## Open and run
1. Open `FrostbiteRun.slnx` in Visual Studio 2026.
2. Press **F5**. NuGet restores MonoGame automatically on first build.

Or from a terminal: `dotnet run --project FrostbiteRun`

## Controls
| Key | Action |
|---|---|
| Arrows / A D | Move |
| Space / W / Up | Jump (press again in mid-air to double jump) |
| R | Restart level |
| 1-9, 0, -, = | Jump to level 1-12 |
| PageUp / PageDown | Next / previous level |
| H | Adaptive AI on / off |
| Esc | Back to the title screen / level select (Esc there quits) |

## Program icon
`FrostbiteRun\FrostbiteRun.ico` is the exe's icon (set by `ApplicationIcon` in the csproj). It is drawn in code by `IconMaker.cs`; to change the art, edit it and run `FrostbiteRun.exe --icon FrostbiteRun\FrostbiteRun.ico`.
The same art is embedded as `Icon.bmp` and used for the window's title-bar / taskbar icon (the `--icon` command regenerates both files).
Publish with: `dotnet publish FrostbiteRun\FrostbiteRun.csproj -c Release -r win-x64 --self-contained false -o publish`

## Title screen
The game opens on a level select grid: each tile shows the level's colours, name and difficulty pips, and the backdrop changes to the highlighted level. Choose with the arrow keys, mouse, D-pad or stick, and start with Enter / Space / click / A. Finished levels are marked DONE and saved to `%AppData%\FrostbiteRun\progress.txt`; all levels are open from the start.

## Adaptive AI
`Director.cs` watches how you play and keeps a "heat" value (shown top-left as AI: CALM / WARY / HUNTING / RELENTLESS). It rises while you stay alive and keep moving, and when you finish levels with few deaths; it drops when you die. Higher heat means exploding snowflakes come more often, fall faster and are aimed where you are running to, and ceiling icicles drop earlier, faster and lead your movement. Press H to turn it off.
| Esc | Quit |

## Sound
Every sound is synthesised in code at startup (no audio files): jump and double-jump chirps, landing thud,
footsteps in snow, ice cracking before an icicle drops, icicle shatter, snowflake explosions and pops,
a stab when you hit a spike or the pit, a falling **dying wail with a splat** when you die, and jingles for
finishing a level and winning. World sounds are quieter and panned by distance from the camera.
Press **M** to mute; the volume is in Controller setup (Back / F1) and is saved.

## Controller (Xbox, PlayStation, Switch Pro and most other pads)
| Control | Action |
|---|---|
| Left stick / D-pad | Move |
| A (rebindable) | Jump, press again in mid-air to double jump |
| Y (rebindable) | Restart level |
| LB / RB | Previous / next level |
| Start or A | Confirm on the death / win screens |
| Back / Select (or F1) | Open **Controller setup** |

**Controller setup** (Back or F1) shows the detected controller and lets you rebind Jump and Restart,
adjust the stick dead zone, turn death rumble on/off, reset to defaults, and test the pad live
(buttons, both sticks, triggers). Settings are saved to `%AppData%\FrostbiteRun\controls.json`.
The first connected controller is used; plug it in any time.

## Levels
1. **Frozen Forest** - pines, starry night, gentle intro
2. **Crystal Cavern** - stalactites, glowing crystals, narrow ledges
3. **Blizzard Ridge** - strong wind, lots of exploding snowflakes, climbing ridge
4. **Aurora Peak** - aurora sky, everything at once

Reach the flag at the end of each level.

## Hazards
- **Glowing orange snowflakes** explode on contact (white ones are scenery).
- **Floor icicles** are not solid: walk or run through them, but landing on a tip kills you.
- **Ceiling icicles** shake, then drop.
- **The gaps between platforms are floored with icicles** - falling in kills you.
- Deaths splatter blood that stays on the ground.

## Code map (`FrostbiteRun/`)
- `LevelDef.cs` - layout of each level (edit the `G / L / Sp / Ic` lines to redesign one)
- `Level.cs` - builds, simulates and draws a level (themed backgrounds, pit, hazards, camera)
- `Player.cs` - movement, double jump, collision
- `Entities.cs` - falling icicles, exploding snowflakes, particles
- `Gfx.cs` - generated textures, drawing helpers, built-in pixel font
- `FrostbiteGame.cs` - window, input, level flow, HUD

Command-line options for automated checks: `--level N --x X --run --kill --frames F --shot file.png`

## License
MIT, see [LICENSE](LICENSE).
