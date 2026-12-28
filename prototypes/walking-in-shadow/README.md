# Shadows

> The browser prototype for [Shadows](../../README.md). It answered its question (walking between dimensions is fun), and is kept to play with. It is not part of the game that ships.

A side scroller where you walk between dimensions. Pick a trait of the world (its light, grass, land, trees or animals), want it different, and walk. Nothing changes while you look at it. It changes past the edge of sight, and by the time you get there you are somewhere else.

This is the **prototype**, in HTML5 and three.js. Its job is to answer one question: is walking between dimensions fun? If it is, the game moves to C# and MonoGame.

## Play

```
npm install
npm run dev        # play while you edit
npm run build      # writes the whole game to one file: dist/index.html
npm run check      # types, tests, build
```

| | Keyboard | Touch |
| --- | --- | --- |
| Walk | `A` `D` or `←` `→` | Hold the left or right half of the picture |
| Run | `Shift` | Hold near its edge |
| Choose a trait | `W` `S`, `↑` `↓` or `1` to `5` | Tap an arrow beside it |
| Bring it home / make it stranger | Hold `Q` / `E` | Tap `‹` / `›`; tap again to stop |
| Journal | `J` | Tap Journal |

## How it works

- **A dimension** is a point on five axes. Each runs from 0, just like home, to 1, as strange as it gets, with five named stops. That makes 5⁵ = 3,125 dimensions, each with its own name.
- **Wanting only works on the move.** Distance walked is what shifts a trait. On each track the ring is the world being made past the edge of sight, and the dot is where you stand.
- **What you see stays as it is.** What you leave behind is forgotten: turn back and you get whatever you want now, not what was there.
- **Finding places.** Each of the five sketches pins down some traits. Match them and the place appears ahead.
- **The Hush** notices walkers who shift a lot. It outruns anyone, but only in a world it has learned. Change the world enough and it loses you.
- **The journal** keeps every dimension you have walked and can set you on the way back to any of them.

## Tuning

| To change | Look in |
| --- | --- |
| Walking speed, how fast the world shifts, embers | `RULES` in `src/application/walk.ts` |
| How often the Hush comes, how fast it is, how easily it loses you | `HUSH_RULES` in `src/domain/hush.ts` |
| Sketches, clues, story | `src/content/story.ts` |
| Every colour | `src/content/palette.ts` |
| Names of traits and stops | `src/content/traits.ts` |

## Layout

```
src/domain        the rules, as plain functions and small classes; imports nothing outside itself
src/application   one walk (Walk), the loop (Game), and the ports they talk through
src/content       words and colours
src/adapters      three.js, interface, input, sound, storage, and the painted sprite sheet
src/main.ts       the only file that knows which parts are plugged together
```

A test fails if the domain or application layers import three.js, touch the browser, or reach into an adapter. The tests also include a bot (`tests/autopilot.ts`) that plays the whole story, so a rule change that makes the game unwinnable shows up straight away.

## Moving to C# and MonoGame

- **Port as it stands:** `src/domain`, `src/application`, and the data in `src/content`. `Walk.step(dt, intent)` fits MonoGame's `Update`, and reading a `WalkView` fits `Draw`. The random numbers use 32-bit integer arithmetic, so in C# they need `uint` and `unchecked`.
- **Rewrite:** everything in `src/adapters`. The shaders are GLSL and become HLSL effects. The idea worth keeping is `curtain` in `common.glsl.ts`: every pixel takes its dimension from its column of the screen, so sky, hills and grass all change together.
- **Check early:** ground and grass read the land from a texture inside the vertex shader. Confirm that works on the MonoGame platform you target, or move that lookup to the CPU.
- **Port the tests first.** They describe the rules more exactly than this page does.
