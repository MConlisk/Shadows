# Rule book

Read this before any work on the game, every time. These rules come from the owner of the game. Where a comment, a test or
another document here says something else, the rule wins. New rules go at the end, as the owner gives them.

## 1. Saves don't have to last

Nobody has played this game yet, so the save system does not have to be legacy compliant. Until there is a release number,
saves do not need to be worried about.

- Change what a save holds whenever that helps. Don't write code to read older saves, or tests for it.
- When what a save holds changes, raise `Version` in `src/Shadows.Core/Play/SavedRealm.cs`. A save from any other version is
  refused and set aside, never misread.
- Kinds of things (tiles, parts, items) can be put in another order or taken out. That changes what a save holds.

## 2. The version has three numbers

The format is `#.##.##`:

| Number | What it counts | Now |
|---|---|---|
| first, one digit | release | 0: there is none yet |
| second, two digits | beta | 00: there is none yet |
| third, two digits | alpha | 01: being worked on |

**The game is at version 0.00.01.** Always write all five digits. Every build takes the number from `Directory.Build.props`, so when it changes,
change it there and here.
