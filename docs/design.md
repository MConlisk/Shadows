# Design

## The game

- Survival, crafting and building, for many players at once.
- You **find** a dimension, then **claim** it and build a stronghold there.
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
- You can only claim a dimension when it is all you can see.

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

Working: finding, shifting, digging, building, felling trees, claiming, seeing others (stand-ins), light, caves, saving.

Not started: networking, crafting, tools, hunger and danger, animals, flowing water, falling sand, sound.

## Still to decide

These are placeholders until they are chosen properly:

- **What a claim protects.** For now anyone can walk through a claimed dimension, and only its holder can change it.
- **How many claims each.** For now, one.
- **Who hosts.** One shared universe on a server, or worlds that friends host for each other.
