import type { Sketch } from '../domain/quest';

export const INTRO = {
  title: 'Shadows',
  lines: [
    'Your grandmother went walking one evening, and the evening went with her.',
    'She left a lantern and a sketchbook. Five drawings, none of anywhere nearby.',
  ],
  note: 'You don’t travel to a place. You walk, and change your mind about the world, until the world agrees.',
} as const;

export const SKETCHES: readonly Sketch[] = [
  {
    id: 'gate',
    title: 'The gate',
    landmark: 'gate',
    traits: { light: 1, grass: 1 },
    clues: { light: 'Late sun, the colour of honey.', grass: 'Grass gone to straw.' },
    found: ['The gate is hers: the same crooked latch as the one at home. There is no orchard behind it.'],
    note: 'First one’s easy. Want it a little, walk a little. And when the birds go quiet, don’t just run. Something follows walkers. I call it the Hush, and it only knows the world it found you in. Give it a different one.',
  },
  {
    id: 'bell',
    title: 'The bell',
    landmark: 'bell',
    traits: { light: 2, grass: 2, land: 2 },
    clues: { light: 'The sky was blushing.', grass: 'Red to the ankle. Not poppies, all of it.', land: 'Hills with their tops cut off.' },
    found: ['The bell has no rope. Stand close and it hums, the same note she used to hum over the washing-up.'],
    note: 'Slept under this one. It rang once in the night, and in the morning the hills had moved. I don’t think the two were related.',
  },
  {
    id: 'lighthouse',
    title: 'The lighthouse',
    landmark: 'lighthouse',
    traits: { light: 3, grass: 3, trees: 2, animals: 2 },
    clues: { light: 'The hour after sunset, stuck there.', grass: 'Grass like good cutlery.', trees: 'Every tree had let go of its leaves.', animals: 'Long birds, always leaving.' },
    found: ['A lighthouse, and no sea. The lamp is still warm.'],
    note: 'I stayed here a winter. The cranes bring news, if you let them get bored of you.',
  },
  {
    id: 'stair',
    title: 'The stair',
    landmark: 'stair',
    traits: { light: 4, land: 3, trees: 3, animals: 3 },
    clues: { light: 'Stars, and plenty of them.', land: 'Snow on the high ground.', trees: 'You could shelter under one. You could eat one, too. Don’t.', animals: 'Small wings, all lit up.' },
    found: ['Forty-one steps, up to nothing. On the top one she has scratched a line: your height, at nine years old.'],
    note: 'I kept meaning to turn round. But you can’t go back to a place, only on to one that’s very like it.',
  },
  {
    id: 'house',
    title: 'The house',
    landmark: 'house',
    traits: { light: 3, grass: 0, land: 0, trees: 0, animals: 0 },
    clues: { light: 'I never did get the sky right.', grass: 'Green. Just green.', land: 'Flat enough to see who’s coming.', trees: 'The oaks.', animals: 'Deer in the evenings.' },
    found: ['The oaks, the deer, the porch step that wobbles. Everything is as you left it, except the sky, which is violet, and the kitchen light, which is on.', '“You took your time,” she says, and moves over on the bench.'],
    note: 'The rest of the pages are blank. They’re yours.',
  },
];
