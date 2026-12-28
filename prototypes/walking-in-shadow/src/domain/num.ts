/** Small numeric vocabulary shared by the whole domain. Pure and allocation-free. */

export const clamp = (v: number, lo: number, hi: number): number => (v < lo ? lo : v > hi ? hi : v);
export const clamp01 = (v: number): number => clamp(v, 0, 1);
export const lerp = (a: number, b: number, t: number): number => a + (b - a) * t;
export const smoothstep = (lo: number, hi: number, v: number): number => {
  const t = clamp01((v - lo) / (hi - lo));
  return t * t * (3 - 2 * t);
};
/** Moves `from` toward `to` without ever stepping further than `maxStep`. */
export const approach = (from: number, to: number, maxStep: number): number =>
  Math.abs(to - from) <= maxStep ? to : from + Math.sign(to - from) * maxStep;
/** Frame-rate independent exponential easing factor. */
export const easing = (rate: number, dt: number): number => 1 - Math.exp(-rate * dt);
export const mod = (n: number, m: number): number => ((n % m) + m) % m;
