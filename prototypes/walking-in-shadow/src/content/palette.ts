/** Every colour in the world, authored once as sRGB and shared by the shaders, the postcards and the interface. */
type Five = readonly [string, string, string, string, string];

export const LIGHT = {
  /*            gold       amber      rose       violet     starlit */
  top: ['#3f93c9', '#5f86bd', '#4b4a93', '#1d1a52', '#050a1e'] as Five,
  mid: ['#9ad6e6', '#f0b878', '#dd7390', '#6a43a8', '#0f3152'] as Five,
  low: ['#fdf0c4', '#ffdf92', '#ffbd9c', '#d291df', '#3a8d97'] as Five,
  sun: ['#fffbe3', '#fff0bd', '#ffe0b8', '#f6dcff', '#eafcff'] as Five,
  tint: ['#fff6dc', '#ffdc9e', '#ffbfa9', '#c9a4f0', '#86bdd6'] as Five,
  shade: ['#5d8597', '#86605f', '#67447c', '#372a6e', '#10244a'] as Five,
} as const;

export const GRASS = {
  /*            green      straw      crimson    silver     azure */
  root: ['#24613a', '#8a6426', '#5f1a30', '#3f5a68', '#0f2f73'] as Five,
  tip: ['#9bcb55', '#f4d575', '#ea5f4f', '#e2f0ef', '#45d3ff'] as Five,
  flower: ['#fff6e0', '#e2562f', '#ffc652', '#7cc4ff', '#ffa8f3'] as Five,
} as const;

export const LAND = {
  /*            meadow     downs      mesa       alpine     shattered */
  soil: ['#94714a', '#857a55', '#c06a40', '#8493a3', '#6a5a8c'] as Five,
  ridge: ['#5c9a6c', '#6b9a6e', '#c2603f', '#7387a3', '#574a80'] as Five,
} as const;

export const TREES = {
  /*             oak        pine       bare       fungal     crystal */
  crown: ['#5c9a3e', '#2f7159', '#d8683a', '#d94f66', '#8ce4ee'] as Five,
  trunk: ['#5b4233', '#4b362c', '#6e5d5e', '#e8d9c2', '#6377c8'] as Five,
  glow: ['#000000', '#000000', '#000000', '#ffd98c', '#a9efff'] as Five,
} as const;

export const ANIMALS = {
  /*            deer       hares      cranes     moths      sky whales */
  coat: ['#bd7a40', '#c8b196', '#f7f4ec', '#ffe9b4', '#5a7cba'] as Five,
  mark: ['#5a3a28', '#7d6853', '#2f3547', '#c98a4a', '#2f4378'] as Five,
  glow: ['#000000', '#000000', '#000000', '#ffdf92', '#8feaff'] as Five,
} as const;

export const WALKER = {
  coat: '#26324f',
  coatLight: '#3a4a70',
  hood: '#2f3d5f',
  skin: '#d9a77f',
  boot: '#3a2a26',
  trouser: '#4a4350',
  scarf: '#f0482f',
  bag: '#a8763e',
  brass: '#c9a04e',
  flame: '#ffc766',
} as const;

export const HUSH = { body: '#15151c', limb: '#1d1d26', face: '#e9e6dd', veil: '#2b2b36' } as const;

export type Rgb = readonly [number, number, number];

export const rgb = (hex: string): Rgb => {
  const n = Number.parseInt(hex.slice(1), 16);
  return [((n >> 16) & 255) / 255, ((n >> 8) & 255) / 255, (n & 255) / 255];
};
export const mixRgb = (a: Rgb, b: Rgb, t: number): Rgb => [a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t];
export const css = (c: Rgb): string => `rgb(${c.map((v) => Math.round(Math.min(1, Math.max(0, v)) * 255)).join(' ')})`;

/** Colour of a five-stop ramp at t in [0, 1]. The GLSL `ramp` is the same function. */
export const ramp = (five: readonly string[], t: number): Rgb => {
  const s = Math.min(1, Math.max(0, t)) * 4;
  const i = Math.min(3, Math.floor(s));
  return mixRgb(rgb(five[i] ?? '#000000'), rgb(five[i + 1] ?? '#000000'), s - i);
};
