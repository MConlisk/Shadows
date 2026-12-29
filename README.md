# Shadows

A side-on survival, crafting and building game where the world is a combination lock.

Twelve dials describe a dimension: its light, air, grass, trees, growth, hills, crags, caves, water, soil, stone and ore.
Each goes round in a circle of sixteen, so there are 281,474,976,710,656 dimensions. Choose a dial, hold it and walk, and the land ahead
changes click by click: you are walking through shadow. To the right the dial turns counterclockwise, and to the left it turns clockwise. Let go
and you stay where you are, to dig, build and make the place your own.

The town is at the top of every dial. Half way round all twelve of them, as far from it as anyone can go, is the heart of the darkness. There is one for the whole
world, and its corruption spreads toward the town for as long as anyone is playing. Go down there together and drive it back:

![The heart of the darkness, black and streaked with green, throwing lightning over land that glows violet](docs/darkness.png)

Dials turn one at a time, so there is no going straight to a combination. But snap a place, and it turns into a card for your deck. Everyone starts with one of the town:

![Somebody's cards, fanned out: a sunset in front, and the town, their stronghold and three more places behind it](docs/cards.png)

Hold a card up and walk, left or right, and shadow brings you to the dimension on it:

![Somebody walking with the card of the town held up, out of a purple dawn and into the light of day](docs/walking.png)

You see only what your character can see. Walls, hills and shut doors hide what is behind them, people and beasts too:

![The same yard, seen by somebody indoors and by somebody outside](docs/sight.png)

Whatever you have seen stays in the fog as a blurred picture of how it was, until you see it again:

![On the way down into a cave, with the trees outside blurred](docs/fog.png)

Whatever you build shows in the dimensions around it, a little more worn with every click. Here it is cut open, to show the inside:

![A stronghold, then a cave with timbers, a smaller cave, a hill, and flat land](docs/echoes.png)

Play alone, or together. Everyone starts in the same town, where there is work to be had: beasts to hunt and things to
fetch. Each job done widens the land you may claim.

![The town, with its huntmaster, lamplighter and quartermaster](docs/town.png)

Rowan's house, on claimed land. Sorrel and Ash are here, and a tusker is after them. Rowan is two clicks away in shadow, so you can see through them:

![Three players and a tusker near a house, one of the players faded](docs/together.png)

Everything is made at a bench, and every bench can be upgraded. Tools, weapons, armor and building supplies go from wood
and stone through copper, iron, silver and gold to crystal:

![A workshop with five benches, on claimed land](docs/workshop.png)

![The advanced work bench: tools in ten grades, and what the next level costs](docs/making.png)

Team up, and set your claim stones side by side. They hold their land as one stronghold, and a raider who breaks one stone
takes only the land it added:

![A team of four, what each of their claim stones adds, and somebody else who would like to join](docs/team.png)

Chests keep what you don't want to carry. Two set down side by side become one, with twice the room:

![A double chest, open over the house it stands in](docs/storage.png)

Builders make buildings that move: elevators, carts, drawbridges, gates, windmills and revolving doors, set off by buttons and by detectors that watch for friends or
strangers. The wire that joins them shows only to a builder with a wire cutter in hand:

![A drawbridge on its way up, a windmill going round, an elevator, and the wire that joins it all](docs/works.png)

Coal, wind, sun and water power the lamps and elevators, carts run on coal, and a windmill grinds stone into sand:

![An elevator setting off, with a coal burner alight beside it](docs/power.png)

Four rows of ten things are always at your fingertips, arranged however you like: one for building, say, one for fighting and one
for machines:

![What somebody carries, sorted into rows for Shift, Ctrl and Alt](docs/rows.png)

Before you set out, decide how you look. Everyone else sees you that way, and you can change it whenever you like:

![Choosing hair, a beard, clothes and their colors for somebody called Hazel](docs/creator.png)

Be a fighter, a warden, a smith or a builder. You learn from hunting and from jobs, and what you put your points into decides
how much you can carry, and which gear you can use and make:

![A smith, with points to spend](docs/character.png)

Written in C# on .NET 10 with [MonoGame](https://monogame.net). It is early: see [where it stands](docs/design.md#where-it-stands).

## Play

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download), then:

```
dotnet run -c Release --project src/Shadows.Game
```

[The manual](docs/manual.html) explains the whole game, from your first hour to buildings that move. Open it in a browser: it is in the `docs`
folder here, and in the one that goes out with the game.

Choose what your world is, then **Play alone** or **Play, and let others join you**. Or **Join someone** in theirs.

| Your world | If you fall | Your stronghold |
|---|---|---|
| **Normal** | you keep all you carry | your claim stone protects it: nobody but you and your team can break anything on its land |
| **Hardcore** | all you carry stays where you fell, for anyone to take | can be broken into, chests and all, one claim stone at a time |

You have one world of each kind, and can go back and forth between them. [Playing together](docs/hosting.md) says how to host
on your own computer or on a server online.

| | |
|---|---|
| A D, Space, Shift | walk, jump, run |
| W S | up and down a ladder |
| Q E | choose a dial |
| **R, held while walking** | **turn it, and walk through shadow: right is counterclockwise, left is clockwise** |
| N | snap the place you are in. The picture turns into a card, and goes into your deck |
| **F** | **take out your cards. Q and E flip through them, and Enter or a click holds one up. Then walk, either way, to the dimension on it. F or Esc puts it away** |
| Left click, right click | dig, build |
| 1 to 9, 0 or wheel | choose what is in your hand. The number of what you hold already empties it, to dig |
| Shift, Ctrl or Alt, held | the same keys choose from three more rows of ten |
| T | make things, at whatever benches are near. U upgrades a bench, Tab goes to the next one, Shift makes five |
| X | take out your weapon, or put it away. With it in hand, left click swings it |
| C, then right click | set down your claim stone: the land around it is yours. Dig it up to move it. Set beside a teammate's, it adds to theirs |
| Right click on a chest, or V beside one | open it, or a coal burner, a grinder or a cart, to put in what it runs on. Click a thing to move a pile of it across, right click to move one, Shift and click to move them all |
| Right click on a button, or V near one | press it. A builder can right click a detector to change what it looks for |
| Left click and right click, with a wire cutter in hand | lay wire, take it up. Point at wire to see how much power is on it |
| Right click on a generator | see how much power it makes, or why it doesn't |
| S, held while building | keep a block from joining whatever moves beside it |
| V | in town, talk to whoever is beside you, for work or advice. Talking to them again hands in what you have done |
| G | in a normal world, be let out of someone else's land |
| P | your team, and who else is here. Ask someone to team up, or say yes to them. L there leaves the team |
| B | show the way home, or to town: under each dial is which way to walk with it, and for how many clicks |
| K | what you are: choose your class and how you look, and spend the points each level brings. L there changes how you look |
| I | what you carry, and your four rows. Drag a thing to the place you want it, or point at it and press its number. Drag it out to put a pile of it down, with Shift for all. Right click puts down one |
| Z | pick up whatever is lying here |
| Enter | speak to everyone |
| H, F3, F11, Esc | help, speed, full screen, save and leave |

To begin, cut down a few trees with your bare hands, press T, and make a work bench. The best tool you are able to use for whatever
you dig is used by itself, and so is the best armor. To use or make anything of metal you have to be good enough: press K.
[Everything that can be made](docs/design.md#making-things) is listed
in the design notes.

Beasts live where the dials say they do, and stay out of town. If you fall you wake at your claim stone, or in town if
you haven't set one.

To look at any dimension without touching your save:

```
dotnet run -c Release --project src/Shadows.Game -- --visit 5F93-A9B5-9AF4 1000
```

To try buildings that move, as a builder with parts to spare (nothing is saved):

```
dotnet run -c Release --project src/Shadows.Game -- --yard
```

To fight the heart of the darkness, armed for it and with most of the world corrupted already (nothing is saved):

```
dotnet run -c Release --project src/Shadows.Game -- --darkness
```

To see somebody else's stronghold, or its echo up to five clicks away (nothing is saved here either):

```
dotnet run -c Release --project src/Shadows.Game -- --example 2
```

Add `--mode hardcore` and make it `--example 0` to try breaking in.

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
| `docs/manual.html` | The manual for players, with the pictures it shows. Its tables are tested against the rules. | yes |
| `docs/hosting.md` | How to host a world and join one. | no |
| `docs/design.md` | What the game is meant to be, and why it is built this way. | no |
| `CLAUDE.md` | The rule book: what Claude reads before it works on the game. | no |

```
dotnet test
```

To make a release, with everything in it that it needs to run, and the manual in its `docs` folder:

```
dotnet publish src/Shadows.Game -c Release -r win-x64 --self-contained -o artifacts/Shadows
```

For Linux use `linux-x64`, and for a Mac `osx-arm64`, or `osx-x64` if it is an older one. Zip up the folder it makes, `artifacts/Shadows`, and it is ready to give to people.

To try two players on one computer, give the second a folder of its own to be someone else in:

```
dotnet run -c Release --project src/Shadows.Game -- --host
dotnet run -c Release --project src/Shadows.Game -- --join localhost --profile /tmp/someone-else --name Birch
```
