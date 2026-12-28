# Shadows

A side-on survival, crafting and building game where the world is a combination lock.

Twelve dials describe a dimension: its light, air, grass, trees, growth, hills, crags, caves, water, soil, stone and ore.
Each has sixteen notches, so there are 281,474,976,710,656 dimensions. Hold a dial while you walk and the land ahead
changes notch by notch: you are walking through shadow. Let go and you stay where you are, to dig, build and make
the place your own.

Whatever you build shows in the dimensions around it, a little more worn with every click:

![A stronghold, then a cave with timbers, a smaller cave, a hill, and flat land](docs/echoes.png)

![Walking through shadow, with other people fading into view](docs/shadow.png)

Written in C# on .NET 10 with [MonoGame](https://monogame.net). It is early: see [where it stands](docs/design.md#where-it-stands).

## Play

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download), then:

```
dotnet run -c Release --project src/Shadows.Game
```

| | |
|---|---|
| A D, Space, Shift | walk, jump, run |
| Q E | choose a dial |
| **R F, held while walking** | **turn it up or down: walk through shadow** |
| Left click, right click, 1 to 9 | dig, build, choose what to build with |
| C, then right click | set down your claim stone: the land around it is yours. Dig it up to move it |
| T | practice strangers, standing in for other players |
| H, F3, F11, Esc | help, speed, full screen, save and leave |

Once you hold land, the number under each dial says how far to turn it to get home.

To look at any dimension without touching your save:

```
dotnet run -c Release --project src/Shadows.Game -- --visit 5F93-A9B5-9AF4 1000
```

To see somebody else's stronghold, or its echo up to five clicks away, and try to break in (nothing is saved here either):

```
dotnet run -c Release --project src/Shadows.Game -- --example 2
```

## What is where

| | | Ships |
|---|---|---|
| `src/Shadows.Core` | The rules and the land. No engine, no network, no files. A server will run this same code. | yes |
| `src/Shadows.Game` | The MonoGame client: drawing, keys, saves. | yes |
| `tests/Shadows.Core.Tests` | Tests for the rules, with a player that walks out through shadow and dials its way home. | no |
| `tools/Shadows.Atlas` | Draws dimensions as pictures, for judging the land by eye. | no |
| `prototypes/walking-in-shadow` | The browser game that came first. Kept to play with, in no build. | no |
| `docs/design.md` | What the game is meant to be, and why it is built this way. | no |

```
dotnet test
```
