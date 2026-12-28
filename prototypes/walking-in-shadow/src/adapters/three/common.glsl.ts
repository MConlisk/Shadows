import { RULES } from '../../application/walk';

/**
 * Shared by every shader. The heart of the look is `curtain`: a dimension is not a place on the ground but a column of
 * the picture, so sky, hills, trees and grass at the same spot on screen all belong to the same shadow and change
 * together as the walker moves.
 */
export const COMMON = /* glsl */ `
#define SPACING ${RULES.columnSpacing.toFixed(4)}
#define COLUMNS ${RULES.columns.toFixed(1)}
uniform sampler2D uField;
uniform vec4 uEye;      // centre x, eye y, half width, depth
uniform vec4 uSpan;     // field from, field to, heights from, heights to
uniform float uTime;
uniform vec4 uHush;     // x, strength, grey everywhere, unused
uniform vec4 uLantern;  // x, y, radius, strength
uniform vec3 uFlame;
uniform vec2 uEdge;     // where the world is being made, and how hard
uniform vec3 uTop[5]; uniform vec3 uMid[5]; uniform vec3 uLow[5]; uniform vec3 uSun[5];
uniform vec3 uTint[5]; uniform vec3 uShade[5];
uniform vec3 uRoot[5]; uniform vec3 uTip[5]; uniform vec3 uFlower[5];
uniform vec3 uSoil[5]; uniform vec3 uRidge[5];

vec3 ramp(vec3 c[5], float t) {
  float s = clamp(t, 0.0, 1.0) * 4.0;
  int i = int(min(floor(s), 3.0));
  return mix(c[i], c[i + 1], s - float(i));
}
/** Weight of one stop of a trait: 1 on the stop, fading to 0 at its neighbours. */
float stop(float t, float i) { return max(0.0, 1.0 - abs(t * 4.0 - i)); }

float h11(float p) { p = fract(p * 0.1031); p *= p + 33.33; p *= p + p; return fract(p); }
float h21(vec2 p) { vec3 q = fract(vec3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return fract((q.x + q.y) * q.z); }
float n1(float x) { float i = floor(x), f = fract(x); f = f * f * (3.0 - 2.0 * f); return mix(h11(i), h11(i + 1.0), f); }
float n2(vec2 p) {
  vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f);
  return mix(mix(h21(i), h21(i + vec2(1, 0)), f.x), mix(h21(i + vec2(0, 1)), h21(i + vec2(1, 1)), f.x), f.y);
}
float fbm(vec2 p) { return n2(p) * 0.55 + n2(p * 2.1 + 7.0) * 0.28 + n2(p * 4.3 + 3.0) * 0.17; }

vec2 fieldUv(float x, float row) { return vec2((x / SPACING + 0.5) / COLUMNS, row); }
/** light, grass, land, trees */
vec4 traits(float fx) { return texture2D(uField, fieldUv(clamp(fx, uSpan.x, uSpan.y), 0.25)); }
float heightAt(float x) { return texture2D(uField, fieldUv(clamp(x, uSpan.z, uSpan.w), 0.75)).g; }
float rise(float z) { return z < -4.0 ? (-4.0 - z) * 0.06 : z > 3.0 ? (3.0 - z) * 0.05 : 0.0; }
float curtain(vec3 w) { return uEye.x + (w.x - uEye.x) * uEye.w / (uEye.w - w.z); }

float nightAt(float light) { return smoothstep(0.45, 0.95, light); }

vec3 illuminate(vec3 albedo, float lit, float light, vec3 w) {
  vec3 c = albedo * mix(ramp(uShade, light), ramp(uTint, light) * 1.08, lit);
  vec3 d = w - vec3(uLantern.xy, 0.3);
  float pool = uLantern.w * exp(-dot(d, d) / (uLantern.z * uLantern.z));
  return c + (albedo * 0.85 + 0.06) * uFlame * pool * (0.12 + 0.95 * nightAt(light));
}
vec3 airColour(float light) { return mix(ramp(uLow, light), ramp(uMid, light), 0.4); }
vec3 haze(vec3 c, float light, float z) { return mix(c, airColour(light), 1.0 - exp(-max(0.0, 2.0 - z) * 0.013)); }

/** Last word on every pixel: whatever the Hush is near loses its colour. */
vec3 finish(vec3 c, float fx) {
  float near = uHush.y * smoothstep(21.0, 2.0, abs(fx - uHush.x));
  float g = max(near, uHush.z);
  float l = dot(c, vec3(0.3, 0.59, 0.11));
  return mix(c, vec3(l) * vec3(0.80, 0.82, 0.86) * mix(0.86, 0.72, near), g);
}
`;
