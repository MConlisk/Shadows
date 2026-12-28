import * as THREE from 'three';
import type { WalkView } from '../../application/walk';
import { reachAt } from '../../domain/horizon';
import { COMMON } from './common.glsl';
import type { SharedUniforms } from './shared';

const SKY_FRAGMENT = /* glsl */ `
${COMMON}
uniform float uAspect;
varying vec2 vNdc;

float disc(vec2 p, float r) { float d = length(p) - r; return clamp(0.5 - d / fwidth(d), 0.0, 1.0); }

void main() {
  float fx = uEye.x + vNdc.x * uEye.z;
  float L = traits(fx).x;
  float y = vNdc.y;
  float h = clamp(y, 0.0, 1.0);
  vec2 p = vec2(vNdc.x * uAspect, y);
  vec3 low = ramp(uLow, L), mid = ramp(uMid, L), top = ramp(uTop, L), sun = ramp(uSun, L);

  vec3 c = mix(low, mid, smoothstep(0.0, 0.46, h));
  c = mix(c, top, smoothstep(0.26, 1.0, h));

  // Stars, then aurora, behind everything else in the sky.
  float dark = smoothstep(0.5, 0.95, L);
  if (dark > 0.0) {
    vec2 sp = (p + vec2(uEye.x * 0.0012, 0.0)) * 34.0;
    vec2 cell = floor(sp);
    float r = h21(cell);
    vec2 at = fract(sp) - 0.5 - (vec2(h21(cell + 3.1), h21(cell + 8.7)) - 0.5) * 0.7;
    float star = smoothstep(0.11 * r * r + 0.03, 0.0, length(at)) * step(0.62, r);
    star *= 0.65 + 0.35 * sin(uTime * (1.0 + r * 2.0) + r * 40.0);
    c += sun * star * dark * smoothstep(0.02, 0.35, h);
    float a = smoothstep(0.78, 1.0, L);
    float wave = 0.42 + 0.22 * n1(p.x * 1.3 + uTime * 0.03) + 0.05 * sin(p.x * 5.0 + uTime * 0.2);
    float veil = smoothstep(wave - 0.03, wave + 0.02, y) * exp(-max(0.0, y - wave) * 5.5);
    veil *= 0.55 + 0.45 * n1(p.x * 16.0 + uTime * 0.25);
    c += mix(vec3(0.25, 0.95, 0.68), vec3(0.55, 0.36, 1.0), smoothstep(0.0, 0.35, y - wave)) * veil * a * 0.42;
  }

  // The sun goes down as the light turns; the moon comes up on the other side.
  vec2 sunAt = vec2(0.5 * uAspect, 0.0);
  float Ls = traits(uEye.x + 0.5 * uEye.z).x;
  sunAt.y = mix(0.74, -0.2, smoothstep(0.0, 0.72, Ls));
  float ds = length(p - sunAt);
  float day = 1.0 - smoothstep(0.55, 0.75, Ls);
  c += sun * (exp(-ds * 3.2) * 0.38 + exp(-ds * 11.0) * 0.3) * day;
  c = mix(c, max(sun, c + 0.1), disc(p - sunAt, 0.085) * day);
  float Lm = traits(uEye.x - 0.46 * uEye.z).x;
  vec2 moonAt = vec2(-0.46 * uAspect, mix(-0.16, 0.56, smoothstep(0.52, 1.0, Lm)));
  float risen = smoothstep(0.52, 0.66, Lm);
  float dm = length(p - moonAt);
  c += sun * exp(-dm * 5.0) * 0.24 * risen;
  float moon = disc(p - moonAt, 0.115);
  float face = 0.9 + 0.1 * n2((p - moonAt) * 24.0) - 0.16 * smoothstep(0.45, 0.7, n2((p - moonAt) * 13.0 + 5.0));
  c = mix(c, sun * face * mix(vec3(1.0), low, 0.18), moon * risen);

  // Two-tone clouds with cut edges.
  vec2 cp = vec2(p.x * 0.95 + uEye.x * 0.0035 + uTime * 0.005, y * 3.6);
  float n = fbm(cp * 1.25);
  float band = smoothstep(0.03, 0.24, y) * smoothstep(1.05, 0.55, y);
  float body = smoothstep(0.545, 0.585, n * band + 0.02);
  float core = smoothstep(0.60, 0.65, fbm(cp * 1.25 + vec2(0.05, 0.16)) * band + 0.02);
  vec3 lit = mix(sun, low, 0.25), under = mix(mid, low, 0.45);
  c = mix(c, mix(lit, under, core * 0.75), body * mix(0.72, 0.2, dark));

  // The edge of sight shimmers while the world out there is being changed.
  float edge = uEdge.y * exp(-pow((fx - uEdge.x) / 2.6, 2.0));
  c += sun * edge * (0.13 + 0.12 * n1(y * 9.0 + uTime * 2.2));

  gl_FragColor = vec4(finish(c, fx), 1.0);
}`;

const HILLS_FRAGMENT = /* glsl */ `
${COMMON}
uniform vec4 uLayer;  // wavelength, height, haze, seed
uniform vec2 uExtra;  // forest fringe, floating islands
varying vec3 vWorld;

float ridged(float x) { return 1.0 - abs(2.0 * n1(x) - 1.0); }

float ridge(float x, float land) {
  float h = 0.0, w;
  w = stop(land, 0.0); if (w > 0.0) h += w * (0.15 + 0.13 * n1(x * 0.7) + 0.03 * n1(x * 2.9));
  w = stop(land, 1.0); if (w > 0.0) h += w * (0.22 + 0.3 * n1(x * 0.6 + 4.0) + 0.05 * n1(x * 1.9));
  w = stop(land, 2.0); if (w > 0.0) { float a = n1(x * 0.75 + 9.0); h += w * (0.18 + 0.36 * smoothstep(0.45, 0.52, a) + 0.22 * smoothstep(0.69, 0.73, a) + 0.012 * n1(x * 14.0)); }
  w = stop(land, 3.0); if (w > 0.0) { float a = pow(ridged(x * 0.62 + 2.0), 1.35); h += w * (0.13 + 0.62 * a + 0.2 * a * ridged(x * 2.1) + 0.07 * ridged(x * 6.3) * a); }
  w = stop(land, 4.0); if (w > 0.0) { float a = n1(x * 0.9 + 6.0); h += w * (0.12 + 0.36 * mix(a, floor(a * 5.0) / 5.0, 0.85) + 0.05 * ridged(x * 5.0)); }
  return h;
}

/** Rock that has let go of the ground. x: covered, y: how lit, z: grassy top */
vec3 island(vec2 q, float amount) {
  vec3 found = vec3(0.0);
  float squash = uLayer.x / uLayer.y;
  float cell = floor(q.x / 0.95);
  for (float i = -1.0; i <= 1.0; i++) {
    float id = cell + i;
    float r1 = h11(id + uLayer.w), r2 = h11(id * 1.7 + 3.0 + uLayer.w), r3 = h11(id * 2.3 + 11.0 + uLayer.w);
    float w = (0.12 + 0.2 * r3) * amount;
    float dx = (q.x - (id + 0.5 + (r1 - 0.5) * 0.6) * 0.95) / w;
    if (abs(dx) >= 1.0) continue;
    float lid = 0.55 + 0.32 * r2 + 0.014 * sin(uTime * 0.45 + r1 * 6.3) + 0.012 * n1(q.x * 24.0);
    float keel = lid - w * squash * 0.95 * (1.0 - pow(abs(dx), 1.25)) * (0.55 + 0.6 * n1(q.x * 15.0 + id));
    float px = fwidth(q.y);
    float inside = clamp((lid - q.y) / px + 0.5, 0.0, 1.0) * clamp((q.y - keel) / px + 0.5, 0.0, 1.0);
    if (inside > found.x) found = vec3(inside, 0.45 + 0.4 * dx, step(lid - 0.022, q.y));
  }
  return found;
}

void main() {
  float fx = curtain(vWorld);
  vec4 t = traits(fx);
  float light = t.x, land = t.z;
  float x = vWorld.x / uLayer.x + uLayer.w * 7.0;
  float y = vWorld.y / uLayer.y;
  float h = ridge(x, land);
  float wooded = uExtra.x * (1.0 - 0.75 * stop(land, 2.0)) * (1.0 - 0.6 * stop(land, 4.0));
  h += wooded * (0.02 + 0.055 * pow(n1(x * 42.0), 1.6) + 0.03 * n1(x * 95.0));

  float cover = clamp((h - y) / fwidth(y) + 0.5, 0.0, 1.0);
  vec3 isle = uExtra.y > 0.0 ? island(vec2(x, y), smoothstep(0.76, 1.0, land)) : vec3(0.0);
  if (cover + isle.x < 0.004) discard;

  float e = 0.012;
  float slope = (ridge(x + e, land) - ridge(x - e, land)) / (2.0 * e);
  float lit = clamp(0.56 - slope * 0.42, 0.08, 1.0);
  float deep = max(0.0, h - y);
  float grassy = 0.62 * stop(land, 0.0) + 0.55 * stop(land, 1.0) + 0.12 * stop(land, 2.0) + 0.05 * stop(land, 3.0) + 0.12 * stop(land, 4.0);
  vec3 rock = ramp(uRidge, land);
  vec3 turf = mix(ramp(uRoot, t.y), ramp(uTip, t.y), 0.5);
  vec3 albedo = mix(rock, turf, grassy);

  float mesa = stop(land, 2.0);
  albedo *= 1.0 + mesa * 0.13 * sin(y * 95.0 + n1(x * 3.0) * 5.0);
  float alpine = stop(land, 3.0);
  float facet = n1(x * 7.0 + deep * 9.0) - n1(x * 5.0 - deep * 11.0 + 3.0);
  lit = clamp(lit + alpine * facet * 0.4, 0.05, 1.0);
  float snow = alpine * smoothstep(0.02, -0.01, deep - 0.2 * (0.35 + n1(x * 11.0)) * smoothstep(0.25, 0.6, h));
  albedo = mix(albedo, vec3(0.95, 0.97, 1.0), snow);
  albedo = mix(albedo, turf * 0.62, uExtra.x * 0.65 * (1.0 - snow) * (1.0 - mesa * 0.7));

  if (isle.x > cover) { albedo = mix(rock * 0.9, turf, isle.z); lit = isle.y; cover = isle.x; }

  vec3 c = illuminate(albedo, lit, light, vec3(vWorld.xy, -300.0));
  float mist = uLayer.z + (1.0 - uLayer.z) * 0.5 * smoothstep(0.3, 0.02, y);
  c = mix(c, airColour(light), isle.x > 0.5 && y > h ? uLayer.z : mist);
  gl_FragColor = vec4(finish(c, fx), cover);
}`;

const LAYERS = [
  { z: -225, wavelength: 66, height: 62, haze: 0.74, seed: 1.3, fringe: 0, islands: 1 },
  { z: -140, wavelength: 44, height: 35, haze: 0.56, seed: 2.9, fringe: 0, islands: 1 },
  { z: -85, wavelength: 30, height: 18, haze: 0.38, seed: 5.1, fringe: 0.35, islands: 0 },
  { z: -50, wavelength: 21, height: 9.5, haze: 0.24, seed: 8.7, fringe: 1, islands: 0 },
] as const;

/** Sky and four ranges of hills, all computed per pixel so any land can melt into any other. */
export class Backdrop {
  readonly group = new THREE.Group();
  private readonly aspect = { value: 1 };
  private readonly hills: readonly THREE.Mesh[];

  constructor(shared: SharedUniforms) {
    const sky = new THREE.Mesh(
      new THREE.PlaneGeometry(2, 2),
      new THREE.ShaderMaterial({
        uniforms: { ...shared.all, uAspect: this.aspect },
        vertexShader: 'varying vec2 vNdc; void main() { vNdc = position.xy; gl_Position = vec4(position.xy, 1.0, 1.0); }',
        fragmentShader: SKY_FRAGMENT,
        depthTest: false,
        depthWrite: false,
      }),
    );
    sky.frustumCulled = false;
    sky.renderOrder = -100;
    this.group.add(sky);

    this.hills = LAYERS.map((l, i) => {
      const mesh = new THREE.Mesh(
        new THREE.PlaneGeometry(1, 1),
        new THREE.ShaderMaterial({
          uniforms: {
            ...shared.all,
            uLayer: { value: new THREE.Vector4(l.wavelength, l.height, l.haze, l.seed) },
            uExtra: { value: new THREE.Vector2(l.fringe, l.islands) },
          },
          vertexShader: 'varying vec3 vWorld; void main() { vec4 w = modelMatrix * vec4(position, 1.0); vWorld = w.xyz; gl_Position = projectionMatrix * viewMatrix * w; }',
          fragmentShader: HILLS_FRAGMENT,
          transparent: true,
          depthWrite: false,
        }),
      );
      mesh.position.z = l.z;
      mesh.renderOrder = -90 + i;
      mesh.frustumCulled = false;
      this.group.add(mesh);
      return mesh;
    });
  }

  update(view: WalkView, aspect: number): void {
    this.aspect.value = aspect;
    LAYERS.forEach((l, i) => {
      const mesh = this.hills[i];
      if (!mesh) return;
      const bottom = -l.height * 0.35 - 4;
      const tall = l.height * 1.15 - bottom;
      mesh.scale.set(reachAt(view.horizon, l.z) * 2.02, tall, 1);
      mesh.position.x = view.horizon.center;
      mesh.position.y = bottom + tall / 2;
    });
  }
}
