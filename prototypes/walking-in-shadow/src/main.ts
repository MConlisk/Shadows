import '@fontsource/alegreya-sans/latin-400.css';
import '@fontsource/alegreya-sans/latin-700.css';
import '@fontsource/nanum-pen-script/latin-400.css';
import './style.css';
import { Atlas } from './adapters/atlas/atlas';
import { Soundscape } from './adapters/audio/soundscape';
import { Controls } from './adapters/input/controls';
import { LocalSlot } from './adapters/storage/localSlot';
import { Stage } from './adapters/three/stage';
import { Hud } from './adapters/ui/hud';
import { PostcardPainter } from './adapters/ui/postcard';
import { Game } from './application/game';
import { parseWalk } from './application/savedWalk';
import { Walk } from './application/walk';
import { SKETCHES } from './content/story';
import { ShadowsError } from './domain/errors';

/** The layout of the land. One seed for everyone, so two players can meet in the same shadow. */
const WORLD_SEED = 20261;

const element = <T extends HTMLElement>(id: string): T => document.getElementById(id) as T;

/** The only place that knows which parts the game is made of. */
const begin = (): void => {
  const slot = new LocalSlot('shadows.walk');
  const text = slot.read();
  const saved = text === null ? null : parseWalk(text);
  if (saved && !saved.ok) console.warn(`Saved walk is ${saved.error}; starting a new one.`);

  const walk = new Walk(WORLD_SEED, SKETCHES, saved?.ok ? saved.value : null);
  const atlas = new Atlas();
  const canvas = element<HTMLCanvasElement>('stage');
  const stage = new Stage(canvas, atlas);
  const sound = new Soundscape();
  const controls = new Controls(canvas, () => sound.wake());
  const hud = new Hud(controls, new PostcardPainter(atlas), sound);
  const game = new Game({ walk, input: controls, lens: stage, presenters: [stage, hud, sound], slot });
  hud.connect(game.dispatch);

  addEventListener('visibilitychange', () => {
    if (document.hidden) {
      game.save();
      sound.sleep();
    } else sound.wake();
  });

  const loop = (now: number): void => {
    game.frame(now);
    requestAnimationFrame(loop);
  };
  if (new URLSearchParams(location.search).has('debug')) {
    // For screenshots and tests: hold the clock and drive the game by hand.
    Object.assign(window, { shadows: { walk, game, controls, atlas, paint: () => [stage, hud].forEach((p) => p.present(walk, 1 / 60)) } });
    if (!new URLSearchParams(location.search).has('hold')) requestAnimationFrame(loop);
  } else requestAnimationFrame(loop);
  element('opening').hidden = true;
};

// Let the first words paint before the heavy drawing starts.
requestAnimationFrame(() =>
  setTimeout(() => {
    try {
      begin();
    } catch (error) {
      console.error(error);
      element('opening').textContent =
        error instanceof ShadowsError && error.code === 'rendering-unavailable'
          ? 'This browser can’t draw the game: it needs WebGL 2. Try a recent version of Chrome, Firefox, Edge or Safari.'
          : 'Something went wrong while drawing the world. Reload the page to try again.';
    }
  }, 0),
);
