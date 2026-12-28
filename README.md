# Shadows

A side-on survival, crafting and building game where the world is a combination lock.

Twelve dials describe a dimension: its light, air, grass, trees, growth, hills, crags, caves, water, soil, stone and ore.
Each has sixteen notches, so there are 281,474,976,710,656 dimensions. Hold a dial while you walk and the land ahead
changes notch by notch: you are walking through shadow. Let go and you stay where you are, to dig, build and make
the place your own.

Whatever you build shows in the dimensions around it, a little more worn with every click:

![A stronghold, then a cave with timbers, a smaller cave, a hill, and flat land](docs/echoes.png)

Play alone, or together. Everyone starts in the same town, where there is work to be had: beasts to hunt and things to
fetch. Each job done widens the land you may claim.

![The town, with its huntmaster, lamplighter and quartermaster](docs/town.png)

Rowan's house, on claimed land. Sorrel is here, fighting a tusker. Rowan is two clicks away in shadow, so you can see through them:

![Three players near a house, one of them faded](docs/together.png)

Written in C# on .NET 10 with [MonoGame](https://monogame.net). It is early: see [where it stands](docs/design.md#where-it-stands).

## Play

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download), then:

```
dotnet run -c Release --project src/Shadows.Game
```

Choose **Play alone**, **Play, and let others join you**, or **Join someone**. [Playing together](docs/hosting.md) says how to host
on your own computer or on a server online.

| | |
|---|---|
| A D, Space, Shift | walk, jump, run |
| Q E | choose a dial |
| **R F, held while walking** | **turn it up or down: walk through shadow** |
| Left click, right click, 1 to 9 or wheel | dig, build, choose what is in your hand |
| X | draw your blade, or put it away. With it in hand, left click swings it |
| C, then right click | set down your claim stone: the land around it is yours. Dig it up to move it |
| V | talk to whoever is beside you in town, for work or advice. Talking to them again hands in what you have done |
| B | show the way home, or to town: the number under each dial says how far to turn it |
| Enter | speak to everyone |
| H, F3, F11, Esc | help, speed, full screen, save and leave |

Beasts live where the dials say they do, and stay out of town. If you fall you wake at your claim stone, or in town if
you haven't set one, with everything you were carrying.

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
| `src/Shadows.Core` | The rules and the land. No engine, no network, no files. | yes |
| `src/Shadows.Net` | Joins players to a world: the host, the guest, and what they say to each other. | yes |
| `src/Shadows.Game` | The MonoGame client: drawing, keys, words. Holds a host of its own when the world is on this computer. | yes |
| `src/Shadows.Server` | A host with no window, for a machine online. | yes |
| `tests/` | Tests for the rules and the network, with players that walk out through shadow and dial their way home. | no |
| `tools/Shadows.Atlas` | Draws dimensions as pictures, for judging the land by eye. | no |
| `prototypes/walking-in-shadow` | The browser game that came first. Kept to play with, in no build. | no |
| `docs/hosting.md` | How to host a world and join one. | no |
| `docs/design.md` | What the game is meant to be, and why it is built this way. | no |

```
dotnet test
```

To try two players on one computer, give the second a folder of its own to be someone else in:

```
dotnet run -c Release --project src/Shadows.Game -- --host
dotnet run -c Release --project src/Shadows.Game -- --join localhost --profile /tmp/someone-else --name Birch
```
