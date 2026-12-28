import type { TraitId } from '../domain/traits';

export interface TraitCopy {
  readonly label: string;
  /** Names of the five stops, from home to strangest. */
  readonly stops: readonly [string, string, string, string, string];
  /** How each stop reads inside a sentence about a dimension. */
  readonly phrases: readonly [string, string, string, string, string];
}

export const TRAIT_COPY: Readonly<Record<TraitId, TraitCopy>> = {
  light: { label: 'Light', stops: ['Gold', 'Amber', 'Rose', 'Violet', 'Starlit'], phrases: ['gold light', 'amber light', 'rose light', 'violet light', 'starlight'] },
  grass: { label: 'Grass', stops: ['Green', 'Straw', 'Crimson', 'Silver', 'Azure'], phrases: ['green grass', 'straw grass', 'crimson grass', 'silver grass', 'azure grass'] },
  land: { label: 'Land', stops: ['Meadow', 'Downs', 'Mesa', 'Alpine', 'Shattered'], phrases: ['open meadow', 'rolling downs', 'mesas', 'high snow', 'broken ground'] },
  trees: { label: 'Trees', stops: ['Oak', 'Pine', 'Bare', 'Fungal', 'Crystal'], phrases: ['oaks', 'pines', 'bare trees', 'giant mushrooms', 'crystal trees'] },
  animals: { label: 'Animals', stops: ['Deer', 'Hares', 'Cranes', 'Moths', 'Sky whales'], phrases: ['deer', 'hares', 'cranes', 'lit moths', 'sky whales'] },
};
