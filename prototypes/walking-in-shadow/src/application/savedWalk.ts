import { isDimensionId, type DimensionId } from '../domain/dimension';
import { err, ok, type Result } from '../domain/errors';
import { TRAITS, mapTraits, type TraitVector } from '../domain/traits';

/** What survives closing the game. */
export interface SavedWalk {
  readonly version: 1;
  readonly begun: boolean;
  readonly chapter: number;
  readonly embers: number;
  readonly heading: TraitVector;
  readonly refuge: TraitVector;
  readonly journal: readonly DimensionId[];
}

export type SaveProblem = 'unreadable' | 'from-a-newer-version' | 'malformed';

type Json = Readonly<Record<string, unknown>>;
const isRecord = (v: unknown): v is Json => typeof v === 'object' && v !== null && !Array.isArray(v);
const isUnit = (v: unknown): v is number => typeof v === 'number' && v >= 0 && v <= 1;
const isCount = (v: unknown): v is number => typeof v === 'number' && Number.isInteger(v) && v >= 0;
const isVector = (v: unknown): v is TraitVector => isRecord(v) && TRAITS.every((t) => isUnit(v[t]));

/**
 * Older saves step forward one version at a time before they are validated.
 * To change the schema: bump the version, then add the step that turns the previous shape into the new one.
 */
const MIGRATIONS: Readonly<Record<number, (old: Json) => Json>> = {};
const CURRENT = 1;

export const serialiseWalk = (walk: SavedWalk): string => JSON.stringify(walk);

export const parseWalk = (text: string): Result<SavedWalk, SaveProblem> => {
  let raw: unknown;
  try {
    raw = JSON.parse(text);
  } catch {
    return err('unreadable');
  }
  if (!isRecord(raw) || !isCount(raw['version'])) return err('malformed');
  if (raw['version'] > CURRENT) return err('from-a-newer-version');

  let data: Json = raw;
  for (let v = raw['version']; v < CURRENT; v++) {
    const migrate = MIGRATIONS[v];
    if (!migrate) return err('malformed');
    data = migrate(data);
  }

  const { begun, chapter, embers, heading, refuge, journal } = data;
  if (typeof begun !== 'boolean' || !isCount(chapter) || !isCount(embers)) return err('malformed');
  if (!isVector(heading) || !isVector(refuge)) return err('malformed');
  if (!Array.isArray(journal) || !journal.every(isDimensionId)) return err('malformed');
  return ok({
    version: CURRENT,
    begun,
    chapter,
    embers,
    heading: mapTraits((t) => heading[t]),
    refuge: mapTraits((t) => refuge[t]),
    journal,
  });
};
