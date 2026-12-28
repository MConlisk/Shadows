# Design

## The game

- Survival, crafting and building, for many players at once.
- You **find** a dimension, then **claim** land in it and build a stronghold there.
- Players can fight each other, and no base is safe for ever.
- Whatever is built shows in the dimensions around it, less like itself with every click.
- Dimensions work like a combination lock. With enough dials and enough notches there are more than anyone could use up.
- Neighbouring dimensions differ slightly. The further you walk through shadow, the stranger the ground becomes.
- You can walk without shifting. That is how you gather and build.
- Every dimension is made from its combination alone, is a decent size, and has caves and land of its own.
- Other players can be seen, faded, up to four clicks away along any dial.

## A combination is a place on a map, not a random seed

The obvious way to turn settings into a world is to use them as the random seed. That would break the game: seeds next
to each other give worlds with nothing in common, so one click would replace everything.

Instead there is one fixed seed for everybody, and the dials are **coordinates**. Every pattern in the land is a cut
through a larger pattern, and each click slides the cut a little way along. The same combination is still always the same
land, on every computer. Average movement of the ground, measured by the tests:

| Clicks apart | Squares the ground moves |
|---|---|
| 1 | 0.8 |
| 4 | 1.9 |
| 12 | 3.6 |
| 40 | 9.5 |

![The same stretch of land, at home and then 1, 4, 12 and 40 clicks away](clicks.png)

*The same 1,200 columns at home, then 1, 4, 12 and 40 clicks away.*

Averages hide cliffs, so a second test looks at single columns: for one click, 99 in 100 move less than 5.5 squares.
That is what keeps a player one click away standing on your ground and not above it. Tall mountains need the most care,
and are why each pattern in `Survey` slides at its own pace.

Light, Grass and Stone also choose colours, and Trees the kinds of tree, but every dial moves the ground.

## Walking through shadow

One rule, kept from the prototype: **nothing changes while you look at it.** A column of land settles into a dimension as
it comes into sight and stays there until it is out of sight. So for a while you can see several dimensions at once, side
by side, and you walk from one into the next.

- A dial turns one notch for every 12 new columns that come into sight. Pacing on the spot does nothing.
- Sight is 48 columns each way for everyone. A wide monitor sees no further, so it shifts no slower.
- Digging and building change the dimension of the column they happen in, even in the middle of a shift.
- You can only set down a claim stone when one dimension is all you can see.

## Claims

A claim is a block, the claim stone. Everyone has exactly one: it is standing somewhere, or it is in their hands. If
anyone breaks it, it goes back to its owner, wherever they are, and the land is wild again.

The one rule everything else follows from: **claimed land belongs to a single dimension, and shadow can't get into it.**

Without it no wall would be worth building. A raider would go one click sideways, where nobody guards the wall, walk to
where the vault is, turn the dial back and be standing inside. So if the border between two dimensions would fall inside
a claim, it waits and falls at the claim's far edge. You can still walk to a claim from anywhere, but you arrive outside
it and have to deal with its walls. A test plays that raider, with a claim and without one.

- Only the holder can build on claimed land.
- Anyone can dig there, but others take six times as long. Breaking in is always possible and never quick.
- A claim starts 24 squares wide on each side of the stone and can grow to 256. `ClaimBook.Grow` does it; quests will call it.
- Growth belongs to the player and not to the stone, so it isn't lost when the stone is broken or moved.
- Several people can hold land in one dimension, but claims never overlap, and growth stops where a neighbour's begins.

## Echoes: how a build shows in other dimensions

| Clicks away | What is there |
|---|---|
| 0 | what was built |
| 1 | the same building |
| 2 | a cave in a mound, with some of the woodwork and panelling left |
| 3 | a smaller cave, bare stone |
| 4 | a hill |
| 5 | the land as it always was |

![The same stronghold from no clicks away to five](echoes.png)

There are 24 neighbours one click away, and thousands within four. Copying a house into all of them would be hopeless, so
**nothing is copied**. The house is stored once, where it was built. When a column of land is made in some other
dimension, the game asks "has anyone built here, four clicks away or less?" and, if so, wears the building down by that
many clicks and lays it over the land. An echo is worked out when somebody looks and forgotten when they leave.

`Building` does the wearing down:

1. **Find the building.** Placed squares that touch or nearly touch are one building. Fewer than eight is not a building,
   and digging alone never is, so mines and stray steps leave nothing behind.
2. **Find the rooms.** Open squares with a roof above and something to either side are indoors, and gaps in the walls of a
   room are its doors.
3. **Find the hill.** Heap earth as high as the walls and let it slope away at each side.
4. **Wear it.** One click: the squares as they are. Two: fill the hill, hollow out the rooms with ragged ceilings, keep a
   little under half of the woodwork. Three: a lower hill, and rooms that have closed in from the sides and above. Four:
   the hill, lower still. Doors are always carved through to the open air, so a cave can be walked into.

What follows from that:

- Everyone sees the same echo, and it changes the moment the building does.
- An echo is worth nothing dug up. Otherwise one wall would be 24 walls' worth of stone.
- You can dig, build in or claim an echo. That changes that dimension only, and the real building never feels it.
- Echoes don't have echoes, and none appears on claimed land.
- Where two echoes meet, the nearer one in shadow covers the other.

## Size

A dimension is 4,096 squares round and 1,024 from sky to bedrock, and joins up with itself. Running, that is a bit over
four minutes without stopping.

## Saving, and later the network

Land is never saved, because it can always be made again. Only changed squares are, at five bytes each. An untouched
dimension costs nothing, which is what makes 281 trillion of them possible.

That only works if every computer makes exactly the same land. The generator uses only arithmetic that rounds the same
everywhere, and a test holds its fingerprint. If the land must change, `Land.Version` goes up and old saves are refused
instead of being dropped into the wrong hills.

Everything a player does passes through one small `Intent` value, so a server can run the same rules and have the last
word. `IStrangers` is where the network plugs in; the practice strangers behind the T key use it now.

## Where it stands

Working: finding, shifting, digging, building, felling trees, claim stones, breaking in, echoes, seeing others
(stand-ins), light, caves, saving.

Not started: networking, fighting, quests, crafting, tools, hunger and danger, animals, flowing water, falling sand, sound.

## Still to decide

These are placeholders until they are chosen properly:

- **How strong a claim is.** Six times slower to dig, 24 squares each side, growing to 256. All guesses until people raid.
- **What quests there are,** and how much land each is worth.
- **Who hosts.** One shared universe on a server, or worlds that friends host for each other.
