# Design

**This is for whoever works on the game, and it gives everything away.** How shadow works is for players to find out. Nothing that they read says anything about it: not the game, not the
manual, not the page about the project. In particular the dials are never mentioned to them. A test reads all of it and checks.

## The game

- Survival, crafting and building, for many players at once.
- You **find** a dimension, then **claim** land in it and build a stronghold there.
- Everyone starts in a town, where people have work for them: mostly hunting beasts and gathering things.
- There are two modes. In **hardcore** you drop everything when you die, and your stronghold can be attacked. In **normal**
  you keep your things, and your claim stone protects your stronghold.
- Things are made at workstations, and workstations can be upgraded to make better things.
- Players can team up, and set their claim stones side by side to hold a bigger stronghold together.
- Anyone can host a world, on their own computer or on a server online. There is no official server.
- Whatever is built shows in the dimensions around it, less like itself with every click.
- Dimensions work like a combination lock. With enough dials and enough notches there are more than anyone could use up.
- To walk through shadow you choose a dial and walk. To the right it turns counterclockwise, and to the left clockwise. Only one dial turns at a time, and there
  is no way to set them all to a combination. Q and E choose a dial for one turn; once it has turned and the new dimension has taken the whole view, a ripple
  shows what has come into view and walking turns nothing more until another dial is chosen.
- You can snap a dimension. The image turns into a **card**, which goes into your deck. To travel there you take out your cards, flip through them to its image, and
  hold that one while you walk, left or right. Everyone starts with a card of the town.
- Every dial is a full circle of 16 ticks. The town's dimension is the **top**, number 1 on all of them. Eight ticks round every dial is the furthest away there is,
  and past it you are on your way back up. That opposite dimension is where **the darkness** lives, the end game boss that everyone is trying to stop.
- There is one darkness for the whole world. It is a corruption that spreads toward the town. It is mostly shaders, with a part to aim for that is mostly black, with bright green lightning
  streaks and a dark purple glow, and whatever is near it lights up as it would under a black light.
- Neighbouring dimensions differ slightly. The further you walk through shadow, the stranger the ground becomes.
- You can walk without shifting. That is how you gather and build.
- Players aren't told about the dials, or how any of this works. The screen is kept clean, and everything there is to read is in a menu.
- Nothing ends the game. The darkness takes 24 hours to get to the town. Then it kills everyone and leaves the worlds in ruins, shrinks back to its origin and starts over. Beating it sends it back too.
- What people build stays, but a building that nobody comes to in a round decays a step, using the same steps that it goes through one click after another in shadow. A visit in a round stops that round's decay and clears its stale count, but does not undo steps already lost.
  Whoever holds the land can repair it at their claim stone, back to how it was. So only a base that nobody comes back to dissolves.
- The corruption has dials of its own, one beside each of the usual ones. It takes every dimension a piece at a time, a click of one dial after another.
- What it takes it changes. Bandits it has got into look nothing like the others and raid from further off, the dead get up in ruins, and any ore becomes one that the best of everything is made from.
- There are rabbits, mice, birds and butterflies in every dimension. They hurt nobody who leaves them alone, until the corruption gets into them.
- Cards can be traded, once a cryptographer has made a copy that can. Vendors like that wander, and stay with whoever has a place for them, for a couple of hours.
- Every dimension has several kinds of country, though none has them all. A seed made with the world decides all that is left to chance.
- Every dimension is made from its combination and the seed of the world alone, is a decent size, and has caves and land of its own.
- Other players can be seen, faded, up to four clicks away along any dial.
- What your character can't see, you can't see either.

## A combination is a place on a map, not a random seed

The obvious way to turn settings into a world is to use them as the random seed. That would break the game: seeds next
to each other give worlds with nothing in common, so one click would replace everything.

Instead a world has one seed for all of its dimensions, chosen when it is made, and the dials are **coordinates**. Every pattern in the land is a cut
through a larger pattern, and each click slides the cut a little way along. In one world the same combination is always the same
land, on every computer. Average movement of the ground, measured by the tests:

| Clicks apart | Squares the ground moves |
|---|---|
| 1 | 1.0 |
| 4 | 2.0 |
| 12 | 4.1 |
| 40 | 9.9 |

Averages hide cliffs, so a second test looks at single columns: for one click, 99 in 100 move less than 5.5 squares.
That is what keeps a player one click away standing on your ground and not above it. The taller a pattern is, the slower
it slides, which is why each one in `Survey` has a pace of its own.

Light, Grass and Stone also choose colours, and Trees the kinds of tree, but every dial moves the ground.

## Kinds of country

![Six kinds of country: dunes with cactus, snow and pines, giant fungus, a marsh, red badlands and crystals](country.png)

There are ten kinds, in five pairs of opposites. A dimension has one of each pair, and where it is half way between the two a little of both, so it has about five kinds and never all ten. How much there is of each depends on the
dials, so one click makes hardly any difference and many clicks bring other country. Where a kind lies does not depend on them: wherever there is a wood, it is in the same stretch of the world, so what is there one click away is nearly
always the same.

- A kind of country changes how tall and rough the ground is, how deep the earth is and what it is made of, what grows, how much water and metal there is, and the colors of the sky, the grass and the haze.
- Where two meet they run into each other over a stretch of ground, so there is never a cliff where one ends.
- The town always stands in a meadow, and there is always burnt land where the darkness lives. Those two are opposites in every world, so there is no burnt land near the town. Which of the others are opposites is different in each.
- `Country` holds the numbers for each, one line apiece, and `Climate` says which lies where.

A seed is at most ten digits, so that one person can read it out to another. It also decides what the town's people ask for, which vendors come and what they have, and the order in which the darkness
takes things. The fights and the beasts are left to real chance.

### Under the ground

The world goes down three folds of 1024 rows each. In the lower half of the first fold each stretch of a dimension is one of three deep countries: crystal caves, where the walls of the old caves are lined with crystal; a giant geode, a crystal shell round a hollow; or a deep ocean held under a roof of rock. The second fold is all caverns: giant crystal caverns with crystal spires and linings, flooded caverns with water in their lower half, or dry caverns. The bottom fold is a roof of rock laced with tunnels of air and of lava, over a deep lake of lava with islands of obsidian. Lava cannot be dug and burns whoever is in it; it can be swum in and built across. Obsidian is hard rock and takes a gold pick.

## Round dials

A dial joins up with itself: from the sixteenth tick to the first is a click like any other. So everything a dial changes has to come round again. What there can be more or less
of, such as hills or water, is most at one tick and least at the one across from it, an even eighth more or less with every click. Colors and trees go round in a ring.

The cut that each click slides through the land has to come back too. If all the patterns turned back at the same tick, three clicks one way would
be the same place as three clicks the other. So each pattern turns at a tick of its own, and a test holds the two ways round apart.

Mountains are the exception. They are so tall that they could only slide very slowly, and half way round a dial they would hardly have changed. So there are several ranges
on top of each other, and every dial goes round between having more of one and having it upside down, peaks for valleys. Where the darkness lives, most of the town's hills
are valleys.

| | Number on every dial | Clicks from the town |
|---|---|---|
| The town, at the top | 1 | 0 |
| The darkness, across from it | 9 | 96, which is as far as there is |

Every dial has its dark end at 9: no light at all, ash for grass, dead trees, black glass for rock. Beasts are stronger the further you are from town, and the rarest metals are down there. So
the way to the darkness needs no wall or gate. It gets worse with every click, whichever dials you turn first.

## Walking through shadow

One rule, kept from the prototype: **nothing changes while you look at it.** A column of land settles into a dimension as
it comes into sight and stays there until it is out of sight. So for a while you can see several dimensions at once, side
by side, and you walk from one into the next.

- Q and E choose a dial, and walking turns it: one notch for every 12 columns, counterclockwise to the right and clockwise to the left. So pacing on the spot does
  nothing. A choice is good for one notch only: once it has turned, it stops turning until the whole view is the new dimension. Then a ripple runs over the picture
  (`Warp`), and walking turns nothing more until another dial is chosen.
- Choosing another dial starts it from its own notch. A click that was half made is lost.
- Sight is 48 columns each way for everyone. A wide monitor sees no further, so it shifts no slower.
- Digging and building change the dimension of the column they happen in, even in the middle of a shift.
- You can only set down a claim stone when one dimension is all you can see.

## Cards

A card is a dimension and the place in it where you stood when you snapped it, with a picture of what you saw. Hold one up and walk, and shadow takes you there.

![Somebody's cards, fanned out: a meadow in front, and four more places behind it](cards.png)

- Whichever way you walk, every 3 columns turn some dial a click toward the card, where a dial held by itself takes 12. The furthest there is to go is 96 clicks, which is 288 columns. Dials that
  are right already are left alone, so nobody can overshoot, and turning back doesn't undo anything.
- Of all the clicks that would bring you nearer, the one that comes next is the one that has the ground go on most nearly level. Otherwise so many of them so quickly would put a cliff in the way
  every few steps. In 60 trips to places picked at random it was as easy to walk with a card as without one.
- It is the same rule as ever: nothing changes while you look at it, and shadow can't get into a claim. **So a card is no way past anyone's walls.** Whoever once stood where your vault is comes out
  over the border, like everybody else.
- You come out in the right dimension, wherever in it you happen to be. The card in hand gets a gold rim, and nothing says how far it is to the very spot. When that
  dimension has taken the whole view, the same ripple runs over the picture.
- The hand that holds a card can't dig, build or fight, and everyone sees you hold it.
- Everyone starts with one of the town, which can't be thrown away. With it, nobody is ever lost. There is room for eleven more.
- They cost nothing, and you keep them when you fall, in hardcore too.
- The world keeps where a card goes, and your own computer keeps its picture. If that is lost, it is painted afresh from the land.

Without them, the only way anywhere is one dial at a time.

**A card can only be traded once it is sealed.** A cryptographer makes a copy, for something that is a little trouble to come by. The copy is a thing like any other: it can be carried, laid
down, kept in a chest or lost in a hardcore world. It is really only a number, and the world keeps what each number means. Whoever has one can break the seal, which puts the card in their deck and uses the copy
up. What is on it is told only to whoever carries it or has it in front of them, since it may well be somebody's stronghold.

## The darkness

![The heart of the darkness, black and streaked with green, throwing lightning over land that glows violet](darkness.png)

**It has twelve dials of its own,** one beside each of those that open a dimension. In a new world each covers one notch, the one at the bottom. Every 15 minutes that anyone is playing, one of them turns a click and covers
a notch more on either side. Whatever a dial decides in a dimension, its grass or its trees or its water, is corrupted once that dimension's own dial stands on a covered notch.

So it takes every dimension there is at once, one piece at a time. Those furthest from the town have lost nearly all of theirs before those near it have lost any, and the town's own twelve pieces are the
last to go. That is 96 clicks, or 24 hours of play. While nobody is playing, it waits.

- The dials turn in an order that is different in every world, though none gets more than a click ahead of another.
- While one is turning, what it takes in a dimension goes from one place in it both ways round, starting furthest from where the town would be. So there is an edge that you can walk up to and watch come nearer.
- All of it follows from the seed and one number, how many clicks there have been. That is all there is to save and send, however many dimensions it is in.
- Players are told none of it. They hear that the grass is going black here, and they see it.

| A place that has lost | |
|---|---|
| one or two pieces | is no harm to anybody |
| more | takes health from whoever is there, up to 2 a second when there is nothing left, whatever they wear, unless they are within 7 squares of a lamp that is lit. The land there looks as it always did, so anyone can see where they are safe |
| half of them | can't be claimed |

Nobody is harmed in the town, or whoever had only just come would have nowhere to be. In a normal world nobody is harmed on claimed land either. It goes black there as it does everywhere, and what is built on it
[wears](#what-it-wears-down) when nobody comes to it.

**It gets into whatever it is near.** Where it does any harm, so does whatever lives there: [bandits](#bandits), [small animals](#small-ones) and [the dead in ruins](#the-dead). And once it has the ore of a dimension,
all of it is one ore, umbrite, black and green, whatever it was before.

![The same vein of iron, before and after](umbrite.png)

- The best of everything is made of umbrite, and it is found nowhere else but in the chests of ruins that the dead are guarding. So sooner or later everybody has to go where the darkness is.
- It takes a crystal pick to break. Tools and weapons of it take bone, which beasts with bones leave, instead of wood.
- Ore that anybody has put down stays what it is, and so does what is in a chest. When the darkness is beaten, what is still in the ground turns back.
- None of that is saved. It follows from how far the corruption reaches, as everything about it does.

**The heart** hangs at the bottom of every dial, half way round from where the town would be. It is what there is to aim for.

- It follows whoever is nearest, too high to reach. Marks show where lightning is about to come down, one of them where you stand. A roof stops it.
- After three bursts it is spent, and sinks to the ground for five seconds. That is the time to strike.
- The worse it is hurt, the more lightning there is and the quicker it comes. Left alone it mends, in about four minutes.
- **Hurting it drives the corruption back**, by 24 clicks for all the health it has. So even a fight that is lost buys the town time.
- One fighter with the best gear needs a bit over two minutes, if they never miss a chance.

**It comes in rounds,** and there is no end to them. Two things end a round:

| | It has all twelve pieces of the town | Somebody beats its heart |
|---|---|---|
| people | all of them fall, wherever they are, and wake at home. They keep what they carry or drop it, as the mode has it | come to no harm |
| the land | is laid waste: most of the grass goes and many of the trees. It grows back over the first 24 clicks of the next round, 6 hours of play | is as it was |
| what was built | every building nobody came to wears one step | the same |
| the next round | begins at once | begins after 15 minutes with none of it anywhere |

Either way the corruption draws back over some 6 seconds, bandits and beasts out in the open are gone, and everyone sees a few words about it while the game goes on behind them. How many times it has been beaten and
how many times it has had the town is kept, and is in the menu.

- It was a world with an end before this: beaten or lost, it was over for good. Somebody who only wants to build would have lost everything after a day whatever they did, and whoever joined late would never have had a chance. Now nobody
  is ever too late, and nothing that anybody looks after is lost.
- Which land is laid waste follows from the seed, and how much of it has grown back from how far the corruption has got at its furthest. So that is not saved either.

### What it wears down

Every building has one state: what it was built as, its decay, and a count of how many rounds it has gone without a visit (`BuildingState`). The steps of decay are those of an [echo](#echoes-how-a-build-shows-in-other-dimensions), and it is the same code that draws them:
a building that has decayed *n* steps looks where it stands as its echo does *n* clicks away, and its echoes show at *n* plus how many clicks away they are.

When a round ends, every building that nobody came to during that round wears one step further. A visit is when somebody stands in the building or right beside where it stood. A building that is still fresh gets no state until a round ends
without a visit. A building that has a state has its stale count set to 0 when somebody visits it, and does not decay that round. Each round without a visit raises its stale count by one and its decay by one. A visit does not lower decay;
only mending does.

| Steps gone | What there is where it stood |
|---|---|
| once | the building itself, and everything in it works. It has soot and cracks on it |
| twice | a cave in a mound, with some of the timbers |
| three times | a smaller cave |
| four times | the mound |
| five times | nothing |

- Every building that has begun to wear has one `BuildingState`. While it still stands, its edits stay in the land and its state keeps what it was built as. From the second step on, it has fallen: its edits are taken out of the land and everything it was is kept in that state:
  every square, what was on its walls, and the machines that ran there. Hosts send that state along with the other changes, all but the machines, so everybody can work out for themselves what is to be seen of it and what it takes to mend it.
- Editing a building that still stands keeps its state, even if the edit changes its tiles or moves its corner. If all of it is dug away, its state is dropped.
- Claim stones and chests never wear, or a round would rob people of what they had put away. What was in a burner, a grinder or a chest on a cart is left in a heap at the foot of the claim stone.
- A mine isn't a building, and nor is anything of fewer than 8 squares. They stay as they are. So do ruins, holds and the town.

**Mending** is done at the claim stone, by anybody whose land it is. It costs 1 wood and 1 stone for every 20 squares and each step, from what they carry and then from the chests on that land. For a building that still stands, the squares are counted from what stands now;
for one that has fallen, they are counted from its state. It is the same whatever the thing was built of: the idea is that it is a chore and never a loss. It comes back square for square as it was. Whatever has been put there since is handed to whoever mends it, but for claim stones and chests, which stay.

To look at it, start the game with `--worn 2`, or any number of rounds from 0 to 5. With `--corrupted` as well, the town falls a few seconds after you arrive.

![What two rounds have left of a stronghold, and the same place once it is mended](mending.png)

### How it is drawn

It is drawn by shaders, written in GLSL in `Look/Shaders`: the sky over it, what it does to land, the heart and the lightning. MonoGame would have them compiled by a tool that needs Windows, so
`Look/Shader.cs` packs them the way MonoGame reads them when the game starts. On a computer that can't run one, that part is drawn plainly.

To look at it without playing for hours, start the game with `--darkness`.

![The town with its sky and its grass gone black](taken.png)

## A clean screen

What is on the screen over the world is as little as can be, and is said with a picture wherever one will do: the belt, a globe for health with a bar beside it for experience and one for load, and the keys that would do something
here, drawn as keys. Whatever is picked up or made shows as a picture with a number. A line of words is left for what can't be drawn. Esc opens a menu, and everything there is to
read is in that: jobs, everything that has been said, what the world is like, the keys. The panels that keys open can be reached from it as well.

Someone new is shown four keys, for walking, jumping, digging and the menu, and each goes away once they have used it (`Lessons`). Nobody is given a page to read before they begin.

The game starts over the whole screen, and F11 or `--window` puts it in a window. The world goes on in ticks, 60 a second, and is drawn as often as the screen can show it, with you and the view somewhere between the last two ticks.

![The menu, open at the page where you choose what shows on the screen](menu.png)

**Each thing that can be on the screen can be taken off it.** They are in `Shown`, one line each, and the ones that are on to begin with in `Shows.Usual`. The profile keeps them by name, so there can be more of them at any time.

What somebody has in mind when they press Q or E shows as a small picture over their head while they walk it through shadow, and for a moment after. There are no words for it. That is as much of a hint as there is.

## What you can see

Only what your character can see is drawn: whatever a straight line from their eyes comes to with nothing in the way.

![The same yard, seen by somebody indoors and by somebody outside](sight.png)

| | |
|---|---|
| Stops the eye | earth, rock, walls and floors, a shut door, a drawbridge that is up, a platform or a cart on its way past |
| Doesn't | glass, water, trees, ladders, lamps, furniture, a door that somebody stands in, the sails of a windmill |

- Walls and rock show the side of them that you can see. The light goes a little way in behind it, but only ever onto more of
  the same, so it never gives away ore or a cave.
- Beasts, people, their names and whatever lies about are hidden with the land they stand on.
- What is out of sight is not the same as what is dark. A cave can be in full view and still too dark to make out.
- Within arm's length, a wire cutter finds wire inside walls and under floors.

`Eyeshot` works it out afresh for each picture, by going along four lines to each square, one to near each of its corners. So a
square can be seen in part, and edges are soft. It takes 2 to 3 ms.

### What you have seen

![On the way down into an old mine, with the room above blurred and grey](fog.png)

Whatever is out of sight hangs in the fog as a dim, blurred picture of how you last saw it. It is a memory and not a view:

- It doesn't change until you see the place again. If somebody breaks your wall while you are away, the fog still shows it whole.
- No people, beasts or things lying about are in it, as they won't have waited.
- What was too dark to make out isn't remembered. A cave you walked through with a lamp is.
- Something that moves is only ever in one place. If you see an elevator upstairs, you no longer remember it downstairs.
- Each dimension is remembered by itself. A click away is somewhere you haven't been.
- It is yours alone. A team doesn't share what its members have seen, and not even the host is sent it.
- It is kept between visits, for each world by itself, on your own computer.
- There is room for as much as two whole dimensions. After that, places you only passed through are forgotten first.

`Recollection` holds it, at three bytes a square, and `Fog` draws it.

## Claims

A claim is a block, the claim stone. Everyone has exactly one: it is standing somewhere, or it is in their hands. If
anyone breaks it, it goes back to its owner, wherever they are, and the land is wild again.

The one rule everything else follows from: **claimed land belongs to a single dimension, and shadow can't get into it.**

Without it no wall would be worth building. A raider would go one click sideways, where nobody guards the wall, walk to
where the vault is, turn the dial back and be standing inside. So if the border between two dimensions would fall inside
a claim, it waits and falls at the claim's far edge. You can still walk to a claim from anywhere, but you arrive outside
it and have to deal with its walls. A test plays that raider, with a claim and without one.

- Only the holder, and the holder's [team](#teams), can build on claimed land.
- In a normal world only they can dig there either. In a hardcore one anyone can, but others take six times as long:
  breaking in is always possible and never quick.
- A claim starts 24 squares wide on each side of the stone and can grow to 256. Finishing quests is what makes it grow.
- Growth belongs to the player and not to the stone, so it isn't lost when the stone is broken or moved.
- Several people can hold land in one dimension, but claims never overlap, and growth stops where a neighbour's begins.
- With your claim stone in hand, green lights show where the land would end if you set it down where you are pointing.

## Teams

P shows who else is here. Ask someone to team up, and when they say yes you are a team.

![A team of four, whose claim stones hold 303 squares together](team.png)

**Claim stones that touch are one stronghold.** Where a stone is set decides where its land goes, and its owner's level
decides how much there is:

| Set | What it adds |
|---|---|
| to the east of the others | all its land on the east: twice what it holds on each side when it stands alone |
| to the west | the same, on the west |
| above, below or between them | its usual land on each side |
| where one side has no room left | all of it on the other side |

So stones in a row hold exactly what they would hold apart, and the team chooses which way to grow. Corners count as touching.

**Break one stone, and only the land it added is lost.** What each stone adds is settled when it is set down, and only its
owner's jobs change it. The land shrinks from the edge by that much, and the other stones keep all of theirs, even
if the one that is gone stood between them. A test builds strongholds at random, breaks
any one of the stones, and checks.

- Everyone in a team can build, dig, and open doors and chests on the land of any of them. They can't hurt each other.
- Nobody can take up a teammate's stone. Only its owner can, or in a hardcore world somebody from outside who breaks it.
- Whoever has no stone standing wakes at the team's stronghold.
- Everyone in the team who is playing hears of it when a stone is broken or a chest is robbed.
- A team has at most 8 people, and nobody is in two. Whoever asked first leads it. Anyone in it can ask others in, anyone can
  leave, and only the leader can send someone away. When the leader goes, whoever has been in it longest leads it.
- Whoever leaves takes their stone with them if it stood with the others, and its land is wild again. A stone that stands alone stays.
- A stronghold can be half as wide as its dimension at most, which leaves room for others, and for getting there.
- The stones of one stronghold stand within 8 columns. Otherwise a team could stretch its land across a dimension by taking up one stone after
  another and setting it down further along.
- The only teams a guest is told about are their own. Of everyone else they learn only whether they have one.

## Two modes

| | Normal | Hardcore |
|---|---|---|
| When you fall | you keep all you carry | it all stays where you fell, and whoever picks it up has it |
| Your land, and your team's | nobody else can break anything on it | anyone can break in, slowly |
| Your chests | nobody else can open or break them | nobody else can open them, but anyone can break them, slowly |
| Fighting other people | anywhere but the town and claimed land | anywhere but the town |
| Everything else, and how much you can carry | the same | the same |

The mode belongs to the **world** and not to the player. If each player chose, someone in normal mode could raid people who could
never raid them back. It is chosen when a world is made and never changes, so nobody can wake up to find their walls stopped
counting.

- A claim stone is never dropped. Everyone always has theirs.
- Leaving the game as you fall saves nothing: your things are on the ground already.
- Nobody owns what has been dropped. Things lie there until someone picks them up, or until there are
  [too many heaps](#who-you-are), when the oldest goes.
- Where nothing can be broken, somebody could be walled in. So in a normal world anyone on someone else's land can press G and
  be put down outside it.

## Who you are

Someone new is asked two things before anything else: what they are, and how they look. Both can wait: Esc puts them off, and K asks again.

![Four classes to choose from, each shown as the person choosing would look](classes.png)

**How you look is another combination.** Twelve features, each one digit: which of two figures you are, skin, ears, hair and its color, hat, top and trousers and their colors, and a cape. That is
tens of billions of ways to look, in eight bytes. It changes nothing about what you can do, so you can change it as often as you like, and everyone sees it at once.

![Choosing how to look](creator.png)

- The rules know only how many choices each feature has. `Wardrobe`, in the game, puts the layers for them on top of each other and dyes them, so a new hat is one more name and one more layer.
- Armor is drawn over all of it, in the color of its metal, so that you can see what you are up against.
- The game remembers how you last chose to look, and starts from that in the next world. How whoever has never chosen
  looks is worked out from their name, so it is the same on every screen.

After that, K shows four attributes, and what each does for you now:

| | What it is for | Gear it lets you use |
|---|---|---|
| Strength | how much you can carry: 300, and 100 more for each point | swords |
| Agility | striking sooner, by 2% a point | spears, boots |
| Toughness | health, 5 a point | helms, mail |
| Skill | what you can make | picks, axes, shovels |

And these are the four classes. You choose one, once:

| | Starts with | What nobody else can make |
|---|---|---|
| Fighter | 3 more strength, 1 more toughness | enhanced metal swords and spears |
| Warden | 3 more toughness, 1 more strength | enhanced metal armor |
| Smith | 3 more skill, 1 more strength | enhanced metal tools |
| Builder | 3 more agility, 1 more skill | bound brick |

![A smith, with points to spend](character.png)

**Attributes decide what you can use and what you can make.** Everyone starts at 3 in each. Wood, stone and hide ask for nothing. Copper asks
for 4, enhanced copper for 5, iron for 6, and so on up to 15 for enhanced umbrite: skill to make it, and the attribute in
the table to use it. What you carry and can't use is only weight.

**Your class decides what you can make best.** Anyone with the skill can work every metal plain, and each metal opens the
next, so whoever plays alone can still reach the bottom of the mine. The enhanced kind of each belongs to one class, so
there is a reason to know a smith. Whoever is good enough can *use* the best of everything, whoever made it. A test plays each class
alone from bare hands and checks that it gets everything but the other three's best.

**You learn by hunting and by doing jobs.** Everyone who drew blood learns from a beast, more from a stronger one. Each level brings
2 points, which can't be taken back, and the last level is 15. That is 28 points, and no attribute goes past 15, so nobody
is ever good at all four.

**There is a limit to what you can carry, and it is the same in both modes.** Everything weighs something: a square of wood 2,
of stone 4, of gold 6, a pick 8, a bench 20. The thin bar under your health fills as you load up, and I shows the rest.

- What is too much lies at your feet, and so does whatever you put down. Z picks things up again, gear first.
- Nothing lying about is anybody's, in either mode. That is also how you give somebody something.
- Digging goes on when you are full, and what you dig stays behind you in heaps.
- Nothing you make weighs more than what went into it, so a bench never leaves you overloaded. No recipe, upgrade or job
  asks for more than the weakest can carry.
- One person's heaps in a world are never more than 20, and everyone's together 500. Past that their oldest is lost for good, so
  that nobody can bury what others dropped by throwing dirt about. Whoever digs on for long while full loses what they left first.

**It is all worked out from a few numbers,** in `Character.cs` and `Grades`, and the panels say what they find there. To change
how strong anyone gets, or what a class is good at, change it in that one place.

## Making things

T shows what can be made at any bench within five squares, and at each bench everything it will ever make, so you can see
what the next level is for before paying for it.

| Bench | Made at | Levels | Makes |
|---|---|---|---|
| Work bench | by hand, 12 wood | 3 | picks, axes and shovels of wood, stone, enhanced stone; chests; and the other benches |
| Advanced work bench | work bench, level 3 | 12 | the same in copper, enhanced copper, iron, enhanced iron, and so on through silver, gold, crystal and umbrite |
| Weapon bench | work bench | 7 | swords and spears. Level 1 is wood and stone, then one metal a level, with its enhanced kind |
| Armor bench | work bench | 7 | helms, mail and boots. Level 1 is hide, then one metal a level, with its enhanced kind |
| Builder's bench | work bench | 3 | ladders, doors, lamps and back walls; then brick, glass, buttons, wire and the wire cutter; then bound brick, [everything that moves](#buildings-that-move) and [what powers it](#power) |

- A bench is upgraded where it stands, and keeps its level when it is dug up and moved.
- You can work at someone else's bench, if they let you in, but not upgrade it on their land unless you are in their team.
- Enhancing takes half as much again of the metal, and coal. Hide takes shell instead.
- Hide, meat, bone and paper money come from beasts: tuskers, hounds and rabbits leave hide and meat, snails and husks leave shell, and skeletons and other bony beasts leave bone. Wisps and slimes leave a
  dust that makes better lamps. Meat makes lamps burn and bone makes buttons at a builder's bench. Plant fiber is in the grass: digging up turf that was always there gives one.

**Each metal opens the next.** The pick decides how far down the list you can go:

| To break | Takes at least |
|---|---|
| Coal | a wooden pick |
| Copper, deepstone | a stone pick |
| Iron | a copper pick |
| Silver | an iron pick |
| Gold | a silver pick |
| Crystal, obsidian | a gold pick |
| Umbrite | a crystal pick |

That is only for rock that was always there. Whatever a person has placed can be dug by anyone who may dig there, with bare hands if
need be, or a newcomer could be walled in with deepstone for good.

**There is nothing to equip.** The best tool you are able to use for whatever you dig is used by itself, and the best of each piece of armor is worn.
A weapon has to be in your hand, because swinging and digging are the same button.

**Gear is worked out, not listed.** A grade is one line of numbers in `Grades` and the recipes follow from it, so a new metal is
one more line and one more level on each bench. A test starts with bare hands and nothing else, and checks that
everything in the game can be reached.

Doors open to whoever holds the land and to their team, and on wild land to anyone. Beasts can't open them. In echoes a door wears down to an
opening like any other. Ladders hold you where you stop, and a hole one square wide is enough to climb through.

## Keeping things

A chest is made at a work bench from 10 wood and wants a floor to stand on. It has 20 places, and each takes a pile of up to
100 of one thing.

![A double chest, open over the house it stands in](storage.png)

**Two side by side become one,** with 40 places. A third beside them stands alone until it has a neighbour of its own. It
is in the land itself which half is which, so everyone sees the same pairs and nothing has to be worked out again.

- A chest opens to whoever may build where it stands, just as a door does: on claimed land its holder and their team, and on wild land anyone.
- Anyone else has to dig it up. In a normal world they can't, and in a hardcore one it takes them six times as long. Its
  holder and their team are told, if they are playing.
- Digging up a chest gives you what was in it, and what you can't carry lies at your feet. Dig up half of a double one and the other half keeps all it has room for, so
  a raider after everything has to break both.
- If a border runs between two halves, both are on the claimed side of it. Two chests with a border between them never join.
- Chests don't echo. Otherwise anyone passing in shadow could see where the treasure is.
- What is in a chest is told only to whoever has it open. A changed copy of the game can't look inside the rest.

Whatever is done to chests and to things lying about, by however many people and in any order, there is as much of everything afterwards as before.
A test has three people fill, empty, join and break them, and drop things and pick them up, at random, on land that is claimed and given up under them, and counts.

### Four rows of ten

What you use is kept to hand in four rows of ten places. The number keys and the wheel choose from the last row, and from the first while Shift
is held, the second with Ctrl and the third with Alt.

![What somebody carries, sorted into rows for Shift, Ctrl and Alt](rows.png)

- **A place is for a kind of thing,** and not for so many of it. When you run out it stays, faded, and is there again when you have more. Only
  benches and parts for builders, which are set down once, give up a place that you didn't choose for them.
- **New things find a place by themselves,** in the last row while there is room there. Whatever you have moved or taken off is
  yours to decide, and is never moved or put back for you.
- A better weapon takes the place of the one before it, wherever you keep that.
- An empty place is for empty hands, which dig with the best tool you have. So does pressing the number of what you hold already.
- They are kept with you in the world and not on the computer you play from, so they are the same wherever you join from.

Shift makes you run as well, so the first row shows whenever you do.

## Buildings that move

Only builders can put these up. Anyone who may build on the land can use them once they are there.

![A drawbridge on its way up, a windmill with a grinder, and the wire that joins them](works.png)

**Wire joins everything.** It is laid with a wire cutter, which nobody but a builder can use, and it can be seen only while the cutter is in
your hand: left click lays it, right click takes it up. It lies in front of whatever is on the wall, and runs through solid blocks too, so it can be hidden. Wire
that touches wire is all one wire.

| On the walls | What it does |
|---|---|
| Back wall | something to hang the rest on, where there is no cave or room behind. Anyone can make it |
| Button | sets off its wire when somebody right clicks it |
| Detector | does the same by itself while there is someone within five squares. A builder can right click it to change what it looks for: anybody, friends, strangers or beasts |
| Lamp | wired, it is lit while its wire is on and has [power](#power). Without wire it burns by itself, always |

| What moves | On | What it does |
|---|---|---|
| Platform | wall track, up and down or along | goes to wherever its track is wired: an elevator |
| Cart | ground track, up and down steps | the same along the ground. Each square of it follows the ground by itself |
| Drawbridge | a wall rotator | swings a quarter round, flat against the wall, whichever way there is room, and back |
| Gate or hatch | a floor rotator, on a floor or a ceiling | what stands on it turns like a door, and what lies beside it like a hatch. Open, it is edge on and in nobody's way |
| Wheel | a wall spinner | goes round and round flat against the wall while its wire is on: a windmill. Up to 10 squares from the middle |
| Revolving door | a floor spinner, on a floor or a ceiling | goes round and round as a gate turns, while its wire is on |

Rotators turn a quarter round and back. **Spinners keep going** for as long as they are switched on, and then go on to where they were built before they stop. So a building
is never left askew, and squares that are built on are always squares. While they go nobody bumps into them, as with everything that is turning.

**Anything can be built on them.** A block put on a rotator, a spinner, a platform or a cart, or against whatever one of the first two turns, goes with it: the square you point at is outlined in
gold when it would. Hold S to build there without joining. Chests and benches can ride on carts and platforms, and a chest opens wherever it has stopped. One machine carries up to 80 blocks.

**A button is a call, not a direction.** Wherever a wire crosses track is a stop. Press a button on that wire and the platform comes; if it is
already there, it goes on to the next stop. So an elevator needs one wire and one button on each floor and nothing else. Lamps and everything that turns have only on and off, and every button on
their wire changes that, like the switches at the top and the bottom of a stair.

Two rules keep it safe to stand near:

- **Nothing that moves is ever inside anything.** A machine goes only into open squares, never over somebody else's land, and stops at
  whatever is in its way. What spins wants all of its circle clear before it starts, and nobody can build there until it stops. If there is no room, whoever pressed the button is told.
- **Nobody is ever crushed.** It takes along whoever stands on it, and pushes aside whoever it meets, but if that would put
  them where they don't fit it waits. Nothing that turns comes to rest on anyone standing in it.

The blocks belong to the machine and not to the land, wherever it is, so moving them never makes or loses one. A test builds and presses and digs at random, with people
getting in the way, and after every step checks that nobody is inside anything, that there is as much of everything as before, and that a save brings it all back. Machines have no echoes: in the dimensions around there is only
the building they stand in.

**Everyone sees them move at once.** Your own game runs the machine you ride and doesn't wait to be told where it is, by the same code as the host, a tick at a time and right
after you have moved. The host only has to say when something sets off, stops or is held up.

`--yard` starts you in a house with all of it in, and parts to build more.

## Power

Lamps on a wire and elevators need power, and carts need coal. Drawbridges, gates and everything that spins need neither.

![Somebody on an elevator at the bottom of its shaft, with a coal burner alight beside it](power.png)

| Makes power | How much | Where |
|---|---|---|
| Coal burner | 12 | anywhere, with coal in it. One coal lasts two minutes |
| Water wheel | 6 | in water, or right beside it |
| Wind generator | 4 | five squares or more above the ground, with nothing solid over it: on a roof |
| Solar panel | 3 | with nothing over it but glass, in a dimension where the sun is up: Light 7 or less |

| Takes | How much |
|---|---|
| Lamp on a wire | 1, while it is switched on |
| Elevator | 4, while it moves |
| Cart | one coal for every 100 squares |

**Touching is enough.** A generator powers every wire that runs through its square or past any side of it. Several wires that touch one generator
share its power and still have a button each, so one burner can light a whole house room by room.

- When there isn't enough, some lamps are lit and the rest stay dark, and an elevator doesn't set off. Whoever pressed the button is told what is missing.
- **Coal is only burnt when it is needed.** Wind, sun and water come first, and a burner takes on what they can't. Nobody has to turn it off, and it burns nothing
  while there is nobody in the dimension.
- A cart pays for its whole way before it sets off, so it never stops half way for want of coal. Called back early, it gets the rest back.
- Point at wire with the cutter in hand to see how much power there is on it. Right click a generator and it says what it makes, or why it doesn't.
- A lamp with no wire burns by itself. So does one that rides on something.

**A windmill turns a grinder.** Join a grinder by wire to a wall spinner with sails built on it, out in the open. Every block of the sails helps: a windmill with 24 of them
grinds one load a second. It goes on while you are away.

| Goes in | Comes out |
|---|---|
| 1 stone | 1 sand |
| 4 deepstone | 1 iron |
| 1 wood | 2 plant fiber |
| 1 crystal | 3 glow dust |

The list is `Grinding.All`, one line each. A test checks that nothing comes out heavier than it went in, and that nothing can be made back into what it was ground from.

Burners, grinders and carts are opened with a right click like a chest, on the same terms, and take only what they can use. Dug up, they give back what was in them.

Which lamps are lit is worked out by everyone from what is on the walls, so the host only has to say when a generator starts or stops.

## Echoes: how a build shows in other dimensions

| Clicks away | What is there |
|---|---|
| 0 | what was built |
| 1 | the same building |
| 2 | a cave in a mound, with some of the woodwork and panelling left |
| 3 | a smaller cave, bare stone |
| 4 | a hill |
| 5 | the land as it always was |

![A stronghold, and its echoes from one click away to five](echoes.png)

*Cut open to show the inside. A player would see only the outside of it from here.*

There are 24 neighbours one click away, and thousands within four. Copying a house into all of them would be hopeless, so
**nothing is copied**. The house is stored once, where it was built. When a column of land is made in some other
dimension, the game asks "has anyone built here, four clicks away or less?" and, if so, lays the building's echo over the
land at its decay plus that many clicks. An echo is worked out when somebody looks and forgotten when they leave.

Decay at home uses the same ladder and the same state. A building shows at home at its decay; in another dimension it shows at its decay plus how many clicks away that is. At level 1 a building that still stands stays real in its own dimension
and only gets worn marks. From level 2 on it is drawn by the same code as an echo. At level 5 or more nothing is drawn. Because home and every echo read the same building and state, editing a building updates all of its echoes at once,
whether it is fresh or decayed.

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

## The town

Everyone starts at the top of every dial, on the most level stretch of dry land there is in that dimension. The town is part of the land and not
something built on it: it is never saved or sent, can be redrawn in a later version, and nobody can dig, build or claim there. It
casts echoes like any other building, so whoever comes home through shadow meets a hill, then caves, then its empty twin.

- **Marrow**, the huntmaster, wants beasts hunted.
- **Tansy**, the quartermaster, wants things gathered.
- **Wick**, the lamplighter, gives advice, starting with what is most use to you now. Even Wick doesn't say how shadow works.

Marrow and Tansy each have three jobs to choose from, and you can hold three at once. The offers are worked out from
your name and how many you have finished, so they stay the same until you finish one. The more you have done, the
more is asked, the further from town it has to be done, and the more land it earns. Lamps come with every job, and so does experience.

## Vendors

![A tinker, with four things to trade and what they want for each](vendor.png)

There are five callings: prospector, trapper, gardener, tinker, and the cryptographer who seals cards. The first four have four deals each, a different four each time.

- **They stay with whoever has a room for them:** on claimed land, shut in on every side, with a door and a lamp, 24 squares of air or more, and 6 wide by 4 tall somewhere. Nobody marks one out. The game looks behind every door
  on claimed land every 20 seconds.
- An empty room finds somebody in 20 minutes on average. They stay two hours of play, more or less a sixth. **Nobody is told** when they come or go, so it is worth keeping an eye on them.
- One room, one vendor, and never two of a kind on the same land while there are others.
- Every 35 minutes or so one passes through the town, and stays eight. So whoever has no house yet can meet a cryptographer too, with luck.
- They take paper money, which beasts and bandits leave behind, and only paper money. A test goes round every deal there is, to see that nobody can trade in circles and end up with more.

## Ruins

![A hall deep in a fortress, with a chest in it and fire coming out of the floor](fortress.png)

Everybody who built these is gone. What there is in a dimension follows from its combination and the seed, as the land does, so nothing about it is saved or sent but what has been found, taken and broken.

| | How far from the town | Share | |
|---|---|---|---|
| Fountain | anywhere | 28% | on the surface, with one small chest and no traps |
| Shrine | 1 click | 25% | a ladder down between the stones, a room or two |
| Watchtower | 2 clicks | 22% | three or four floors and a cellar |
| Mine | 3 clicks | 14% | 126 squares down on a cart, with two stops and two stores on the way, to a cavern full of silver, gold or crystal |
| Fortress | 5 clicks | 11% | four or five floors under what is left of a keep, each to be crossed from end to end, and a vault at the end of the last |
| Demon fortress | under the bottom fold | 14% of free lots | five or six floors of a keep of black glass on an island of obsidian, with more traps and fourteen of the dead |
| Kingdom of chaos | under the bottom fold, only where the darkness lives | one | the halls of the kingdom on an island, with pillars of obsidian, three or four floors and eighteen of the dead |
| Throne of darkness | under the bottom fold, only where the darkness lives | one | the throne room on an island of its own, two or three floors and ten of the dead |

A dimension is divided into eight lots, and each has a ruin in it with a chance of 16%, if there is level ground in it to stand on. Whatever kind is too near to the town for what it is becomes a fountain. That comes to a bit more than one in a dimension, and none in a
quarter of them. The next dimension over has others, in other places. Below the surface ruins, a lot with nothing else in it may hold a demon fortress in the bottom fold, and the dimension the darkness lives in always has the kingdom of chaos and the throne of darkness, each in a lot of its own.

- **Nothing breaks old stone.** Not a pick, not a raider, not the owner of any claim. Every outer wall is two thick, and doors are only gaps in it. Partitions and rubble inside are old brick, which can be dug.
- **Shadow can't get into one.** It is the same rule that keeps it out of [claims](#claims), and the same code: a border that would fall inside a ruin waits for its far edge. So whoever is outside stays outside until they
  use the door, and whoever is inside stays in that dimension until they have left.
- **None can be claimed,** and nothing can be claimed so near to one that it would be shut in.
- **Nobody gets stuck.** Every floor can be reached and left on foot, without digging and without anything in your hands, and each ruin can be walked past on the surface from both sides. A test does both in every kind, in many dimensions.

### Traps

| | What sets it off | Warning | Then | Harm | Again after |
|---|---|---|---|---|---|
| Spikes | being stood on | 0.4 s | up for 0.9 s | 18 | 0.7 s |
| Dart thrower | somebody level with it, within 18 squares, that it can see | it lights up for 0.35 s | one dart | 13 | 1.5 s |
| Fire vent | somebody within 4 squares | it glows for 0.7 s | 5 squares of fire for 1.2 s | 15 | 1.4 s |
| Loose stone | somebody under it | dust for 0.45 s | a stone falls | 26 | 4 s |

They hurt more the further from the town, as beasts do. None ever stops working, but a pick takes one to pieces. Only people set them off, and only people are hurt.

### Hoards

What is in a chest is worked out the first time somebody opens it, from the seed and where it is. It is there once, for whoever comes first. The further from the town and the deeper in a ruin, the better: copper and iron near by, and gear of gold and crystal at the
other end, a good while before anybody could make it. The best also hold crystal, and any that the dead are guarding hold more of everything, and umbrite. More than a third of the good ones have a sealed card to another mine or fortress, 3 to 9 clicks on, so that finding one can lead to the next.

![Somebody riding a cart down a steep track into an old mine](mine.png)

A mine's track, buttons and cart are ordinary builder's parts. They are put there the first time that anyone comes near, and from then on they are saved like any others. The cart has 12 coal in it, enough for a few rounds.

### The dead

![A hall in a ruin with black along its ceiling, a ghast in the air, and two skeletons after somebody](haunted.png)

Once the corruption does harm in the middle of a ruin, whoever died in there gets up to guard it. Fountains have two of them, shrines three, watchtowers four, mines nine and fortresses twelve. A demon fortress has fourteen, the kingdom of chaos eighteen and the throne of darkness ten. One in three is a ghast.

| | Health | Harm | |
|---|---|---|---|
| Skeleton | 48 | 14 | goes for whoever is within 26 squares and about on the same floor, on foot, with a rusty sword |
| Ghast | 36 | 12 | goes through anything. It keeps 8 or 9 squares off and throws cold fire, which walls do stop, and every few seconds comes straight at whoever it is after |

- The first of them is beside the best chest, and the others are as far from each other as there is room for. None is so close to the way in that nobody could get through it.
- Each goes back to its place. None goes further than 36 squares from the ruin.
- **Whoever is brought down stays down,** and is saved as that. When the last one is, whoever did it is told that it is quiet in there.
- They get stronger with distance, as beasts do. The huntmaster asks for them as for any beast.

## Bandits

![Somebody among the bandits of a hold and their chief](hold.png)

They live in holds: two gate towers with archers on them, two yards, and a hall with the chief in it on top of a cellar full of chests. Stone and wood, so anybody can dig their way in. A quarter of shadow belongs to them, in patches four notches wide on every dial.
In such a patch up to a third of the dimensions have a hold, wherever there is level ground for one, and hardly any outside them do. There is none less than 4 clicks from the town.

| | Health | Harm | |
|---|---|---|---|
| Bandit | 42 | 12 | a sword, better the further from the town |
| Archer | 30 | 10 | an arrow every 1.7 s. One on a tower stays there, and one on a raid backs away from whoever comes near |
| Chief | 150 | 19 | in the hall, and no blow knocks them back |

- They get stronger with distance, as beasts do.
- **Corrupted ones are harder:** 1.9 times the health, 1.6 times the harm and a fifth faster. Their hold sends two more on a raid. They are corrupted once the darkness has taken more than two pieces of their dimension.
- **And they look it.** All of one is black, with thorns, violet edges and green cracks that glow in the dark. Its sword is black too. Nothing else is needed to tell which kind is at the gate.
- Whoever has been killed in a hold stays dead. **When the chief is dead the hold has fallen for good,** and the land can be claimed.

**A raid comes only from the same dimension or from one click away, and a corrupted one from up to three.** Setting down a claim stone says so if there are bandits that near, without saying how near that is. So where to settle is a choice, and so is going to deal with them first.
A place that had none may come to have some, as the corruption reaches a hold two or three clicks off. Then whoever lives there is told, and has at least ten minutes.

- It comes only while somebody of the stronghold's team is at home: after 10 to 20 minutes there, and then every 20 to 40. Nobody is robbed while they are away.
- Three to ten come: one, one to four more for how wide the land is, one for everybody at home, and two if they are corrupted. They come from out of sight on one side, and the team is told from which.
- **In a hardcore world** they are after the chests. They climb what they can, and break what they can't, at the pace of anybody else breaking into a claim. A wooden house holds them up for about 17 seconds, and a chest under the floor for
  about 30. They take up to three piles of up to 40 each, and run.
- What they get away with is put in the chests of their hold, and whoever goes there can have it back. Kill one before they get away and they drop it.
- **In a normal world** the claim stone protects everything as it always does. So all they can do is fight, and they give up after 75 seconds rather than 150.
- The leader carries a sealed card of the way to their hold.

![Bandits running into somebody's stronghold, with an archer on the hill behind them](raid.png)

![Black, thorny bandits with green cracks in them running into somebody's stronghold](tainted.png)

To look at either without looking for one, start the game with `--ruin fortress` (or `mine`, `watchtower`, `shrine`, `fountain`, `hold`) or with `--raided`. Add `--corrupted` to see what the darkness makes of it.

## Beasts

Where a beast lives depends on the country and the light:

| | Where | |
|---|---|---|
| Tusker | open country and mountains, where the sun is up | charges in a straight line: step aside |
| Gloamhound | out in the open, where it is down | fast, and leaps |
| Wisp | woods, marshes and fungus woods | flies |
| Husk | burnt land, crystals, or very deep | slow, and very hard to stop |
| Snail | caves, anywhere, and hot sand | small, and rolls when it is after you |
| Slime | marshes, fungus woods and caves | hops |

- They follow the first rule too: none appears where anyone is looking. They walk in from past the edge of sight.
- They can't walk in shadow, so walking on through it is always a way out.
- None starts on claimed land, and none sets foot in the town or comes within 80 squares of it. Somebody who has just started has nothing but bare hands, and has to be able to cut wood in peace. What the darkness has got into keeps to no such rule, and nor do bandits, but for the town itself.
- They are stronger the further you are from town.
- A kill counts for everyone who drew blood, and each of them gets what the beast leaves, and learns from it.

### Small ones

![The same meadow with rabbits, mice, birds and butterflies in it, before and after the darkness](animals.png)

Rabbits, mice, birds and butterflies are in every dimension, by day and by night, on claimed land and in the town as well. Rabbits stay above ground, and over water there are only the two that fly.

- **They start nothing.** Rabbits, mice and birds make off when anybody comes near, and butterflies take no notice. Whoever hurts one has it after them from then on, and only them.
- There are up to six round everybody. The next to come is of whichever kind there are fewest of, so nobody has to go looking for any of them. One that nobody has seen for long makes room for another.
- They leave a little hide, meat, bone, paper money, plant fiber or glow dust, so there is something to be had even where there are no beasts.
- **Where the corruption does harm it has got into them too.** Those are black and thorny like corrupted bandits, take 4 times as much to bring down, hit 2.5 times as hard and go for anybody they see. They are fewer, three at most, and
  none come onto claimed land or into the town.
- A detector set to look for beasts takes no notice of one that means no harm, or a gate would never stay shut.

## Fighting

A weapon hits what is in front of it, in your own dimension, with no wall between. The same goes for people, except in town, and
in a normal world except on claimed land. Teammates can't hurt each other. Whoever falls lies still for a few seconds, then wakes at their claim stone, or
at their team's if they carry theirs, or in town.

A sword is quicker, and a spear reaches further. Two people in the same grade of sword and armor take about ten blows to settle it, whatever
the grade, and more if they are tough. Armor that is worth 100 halves a blow, and 300 quarters it, so more always helps but nobody can't be hurt.

## Playing together

**One set of rules, run in one place.** `Realm` holds a world and everyone in it. A `Host` runs it, and the game always
talks to a host, even alone, when it is a part of the same program. So there is no single-player version of anything to keep in step.

**Players only say what they want.** Each tick they send an `Intent`: walk left, dig there. The host decides what happens.
A changed copy of the game can ask for anything, but it gets nothing the rules don't allow, and it can't act
faster than time passes.

**Nobody waits for the network to move.** Your own game works out your steps at once and remembers them. When the host says
where you were at some step, the two nearly always agree exactly, because both run the same code on the same land. When
they don't, for instance because something hit you, the host is right: you are put there and the steps since are taken again. In
the tests, 30 seconds of running, jumping and shifting over a slow connection needs about eight corrections, one for each
blow taken.

**The combination stays secret.** Guests are told only about dimensions within six clicks of what they can see, and
forget them again at fourteen. Their own and their team's strongholds are the exception: those they always know. Sending
everything would be simpler, but then a changed copy of the game could list every stronghold and how to reach it.

**Little is sent.** Land is made at both ends, so only changes travel: about 3 to 5 KB a second for each player. It goes over
TCP, because all of it matters and has to arrive in order, and one TCP port is the easiest thing to open on a home router.

**People are keys.** There is nobody to run accounts, so each player has a key pair, and proves it is theirs on each new
connection in a way that is no use on any other. A host's own key is remembered the first time and must be the same after that, as
with SSH.

16 players wandering among 40 strongholds cost the host about 1 ms of each 16 ms tick.

## Pictures

People, beasts, ground, trees, houses, furniture and the boards that panels are made of come out of art packs: a set by GandalfHardcore, and
Legacy Fantasy – High Forest by Anokolisa. They may be used in a game and changed to fit it, but not handed on by themselves. So neither they nor what is made of them is in the repository, and the game says so if it is built without them.

`tools/Shadows.Art` reads the zip files as they came, cuts out what the game uses and packs it into three large pictures (`land`, `life` and `glass`), and one file of the layers that people are put together from (`people.bin`). What
the packs don't have is made there from what they do: a skeleton out of a person, a spear out of a stick, a snail that rolls out of one that crawls. What they have nothing like is painted there: giant mushrooms, crystals, dead trees,
cacti, ore, ladders, glass, the anvil, the armor stand and the claim stone. Rabbits, mice, birds and butterflies are painted in `Menagerie`, and light, weather, water and the darkness are drawn as the game runs.

- A square of land is 8 units, and there are 2 pixels to a unit, so 16 pixels to a square, as in the packs.
- People are sheets of 80 by 64 cells: standing, walking, running, jumping, falling, striking and dying. Each layer of clothes is a sheet of the same shape. A guise, once put together, is kept for as long as it is on the screen.
- Grass, leaves, rock and earth are gray in the big picture and take their color from the `Palette` of the dimension, which is what makes one land blue and the next one gold.
- Ground is chosen by which of its eight neighbors are open, so edges and corners come out right whatever somebody digs.
- Roofs are built in steps and drawn as slopes (`Roofs`).

## Size

A dimension is 4,096 squares round and 1,024 from sky to bedrock, and joins up with itself. Running, that is a bit over
four minutes without stopping.

## Saving

Land is never saved, because it can always be made again. Only changed squares are, at five bytes each. An untouched
dimension costs nothing, which is what makes 281 trillion of them possible. The seed of the world is kept with them.

That only works if every computer makes exactly the same land. The generator uses only arithmetic that rounds the same
everywhere, and a test holds its fingerprint. If the land must change, `Land.Version` goes up and old saves are refused
instead of being dropped into the wrong hills.

A save holds everyone who has played there, and not only whoever is there now. Someone who only looked in and left is forgotten.

A save from any other version of the game isn't opened. It is set aside under another name and a new world is begun, so nothing is lost. Nobody has played the game yet, so
until there is a release a save may change whenever that helps, and nothing is written to read the old ones.

## Where it stands

Working: finding, shifting, kinds of country, cards, trading them, vendors, the darkness, its rounds, decay and mending, ruins, traps, mine carts, the dead who guard them, bandits, raids, umbrite, small animals, the menu, digging, building, felling trees, claim stones, breaking in, echoes, light, caves, the town,
quests, beasts, fighting, seeing only what can be seen, benches, tools, weapons, armor, doors and ladders, chests, choosing how you look, attributes, classes, a limit to what you can carry, four rows to arrange it in, teams, wire, buttons, detectors and
everything they move, power, windmills that grind, both modes, hosting, joining, talking, saving.

Not started: hunger, flowing water, falling sand, sound.

Known limits:

- A host saves the whole world at once. A very large one would pause for a moment every 30 seconds.
- Whoever runs a host can see and change anything in its world. Join people you trust to be fair.
- What is out of sight is hidden by the game and not by the host, which still says where everyone nearby is. A changed copy of the game
  could show it.
- What you have seen is written down when you leave. If the game crashes, whatever you saw since you came in is forgotten.
- There is no list of hosts to browse. Addresses are passed on by hand.

## Still to decide

These are placeholders until they are chosen properly:

- **How far it is to the darkness.** Each press of Q or E turns a dial after 12 columns of walking, then 96 more for the new dimension to take the whole view: 108 columns to a click, about 7 seconds at a run or 11 at a walk. So the 96 clicks are about 11 minutes at a run or 17 at a walk. That is `Curtain.ColumnsPerClick` and `Curtain.Reach`.
- **How the darkness works.** That there is one, that it is a corruption, how its heart looks, that it has dials of its own and takes every dimension piece by piece, that it takes 24 hours, kills everyone once it has the town, leaves the worlds in
  ruins and starts over, and that beating it sends it back too was chosen. In what order it takes things, that hurting the heart drives it back, what it does to people and land, what is left of land laid waste and how fast that grows back, the quiet after it is beaten, and how the fight goes are guesses.
- **How builds decay.** That they decay one step at a time, using the same steps as an echo, that a visit stops a building wearing for that round, and that it can be repaired at the claim stone with materials, was chosen. That only what nobody comes back to is gone, that the first step is only for show, that
  chests and claim stones last, that it is the same in both modes, that nobody is harmed on claimed land in a normal world, and what mending costs are guesses.
- **How cards work.** That you snap them, flip through them, walk either way with one in hand and start with one of the town was chosen. Twelve at most, no cost, how fast they
  take you, and that you come out in the right dimension but not at the very spot are guesses.
- **How vendors work.** That a cryptographer makes a card that can be traded, that vendors wander, that they stay with whoever has a place for them, and only a couple of hours, was chosen. What a room has to be, the other four callings, what they
  trade and for what, that a sealed card is a copy and is used up, and that one passes through the town are guesses.
- **What ruins there are.** That there are some in various dimensions, with traps that work and grand loot, that nothing breaks their outer walls, that shadow always leaves you outside, and the fountain, the mine with its cart and the fortress were chosen. The shrine and the
  watchtower, how many there are and where, the four traps, what is in the chests and that it is there once, that a ruin can't be claimed, and that inner walls can be dug are guesses. That ruins can be corrupted, and that skeletons and ghasts guard those, was chosen. How many there are, how they fight, and that they stay down are guesses.
- **How bandits live.** That they have strongholds and raid, only from 0 or 1 click away, that they are harder once corrupted, that they look different then, and that those come from as far as 3 clicks away was chosen. How often they come and how many, that they come only while somebody is home, that they can't break in or steal in a normal world, that what
  they take is in their hold, that there are none near the town, that a hold falls with its chief, and every number are guesses.
- **What kinds of country there are.** That each dimension has several and none has to have them all was chosen. Which ten, what each is like and which is whose opposite are guesses.
- **What is on the screen.** That it is clean, that there is a menu, that everything can be taken off, and that there is no more text than there has to be was chosen. Which things show to begin with is a guess.
- **What each tick of each dial is.** That it is round, with the town on top and the darkness across from it, was chosen. Where each thing is most, and the colors, are guesses.
- **How strong a claim is.** In hardcore, six times slower to dig. 24 squares each side, growing to 256. All guesses until people raid.
- **What everything costs to make,** how much better each grade is, and what the metals after iron are. The order of the first four
  levels was chosen; the rest carries it on.
- **What the attributes and classes are.** That strength sets how much you can carry, that attributes decide what you can use and
  make, and that class decides what you can make as well, was chosen. The other three attributes, the four classes, how they grow
  and every number are guesses. That only builders make the parts that move was chosen too.
- **How teams work.** That stones set side by side make one stronghold, that its size comes from how they are arranged and the level of
  each, and that a broken stone costs only its own share, was chosen. Which way each adds its land, 8 to a team, half a dimension at most, who can
  send others away, and that doors and chests open to the whole team are guesses.
- **How buildings move.** The wire cutter and who may use it, wire of copper and plant fiber, the two kinds of track and the two of rotator, what each turns, and that some go a quarter round and back while others keep going, were chosen.
  That a platform stops where wire crosses its track, that spinners need their wire to be on and finish the round when it goes off, what a detector can look for and how far, that anyone can make a back wall, how fast it all goes and
  what it costs are guesses.
- **How power works.** Coal, wind, sun and water for lamps and elevators, fuel for carts, and a grinder turned by the wind were chosen. That a generator only has to
  touch a wire, how much each makes and takes, that the fuel is coal, that drawbridges and gates need none, and what the grinder makes of what are guesses.
- **What can be seen.** That only what your character can see is drawn was chosen, and so were the blurred picture of what they saw
  before and that everyone has only their own. What stops the eye, how far the light goes into a wall, how blurred the picture is, and that no people or beasts are in it are guesses.
- **What is to hand.** Four rows of ten, with Shift, Ctrl, Alt and nothing, was chosen. Where new things go by themselves is a guess.
- **How much land each quest is worth,** and how many it takes. Now 3 to 12 squares each side a quest, up to 256.
- **What umbrite is.** That corrupted ore becomes another ore, needed late in the game, was chosen. Its name, that every kind of ore turns into the same one, that it takes a crystal pick, that its tools take bone, and that it turns back are guesses.
- **The small animals.** Which four, that there are some everywhere, that they attack only whoever attacked them, and that corrupted ones attack anybody was chosen. How many, how strong and what they leave are guesses.
- **The beasts.** Their kinds, names, strength and homes. Whether the corruption should get into those too.
