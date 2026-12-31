import * as THREE from 'three';
import type { WalkView } from '../../application/walk';
import { ANIMALS, GRASS, LAND, TREES, mixRgb, ramp, rgb, type Rgb } from '../../content/palette';
import { SPECIES } from '../../domain/fauna';
import { Atlas, type Cell } from '../atlas/atlas';
import { frameOf } from '../atlas/animals';
import { LANDMARK_LOOKS } from '../atlas/landmarks';
import { COMMON } from './common.glsl';
import type { SharedUniforms } from './shared';

const VERTEX = /* glsl */ `
${COMMON}
attribute vec4 cell;   // atlas rectangle
attribute vec4 place;  // x, foot y, z, sway
attribute vec2 size;   // signed width, height
attribute vec3 crown;
attribute vec3 trunk;
attribute vec3 ember;
varying vec2 vUv; varying vec3 vWorld; varying vec3 vCrown; varying vec3 vTrunk; varying vec3 vEmber; varying float vFx;
void main() {
  vec2 c = position.xy;
  vec3 w = vec3(place.x + c.x * abs(size.x), place.y + c.y * size.y, place.z);
  float up = c.y * c.y * place.w;
  w.x += up * size.y * (0.012 * sin(uTime * 1.15 + place.x * 0.35) + 0.005 * sin(uTime * 2.7 + place.x + c.y * 3.0));
  vUv = vec2(mix(cell.x, cell.z, size.x < 0.0 ? 0.5 - c.x : c.x + 0.5), mix(cell.w, cell.y, c.y));
  vWorld = w; vCrown = crown; vTrunk = trunk; vEmber = ember;
  vFx = curtain(vec3(place.xyz));
  gl_Position = projectionMatrix * viewMatrix * vec4(w, 1.0);
}`;

const FRAGMENT = /* glsl */ `
${COMMON}
uniform sampler2D uAtlas;
varying vec2 vUv; varying vec3 vWorld; varying vec3 vCrown; varying vec3 vTrunk; varying vec3 vEmber; varying float vFx;
void main() {
  vec4 s = texture2D(uAtlas, vUv);
  if (s.a < 0.3) discard;
  vec3 m = s.rgb / s.a;
  float light = traits(vFx).x;
  float front = smoothstep(3.0, 6.0, vWorld.z);
  vec3 albedo = mix(vTrunk, vCrown, m.g) * (0.52 + 0.62 * m.r);
  vec3 c = illuminate(albedo, m.r * (1.0 - 0.62 * front), light, vWorld);
  c = haze(c, light, vWorld.z);
  c = mix(c, vEmber * (0.8 + 0.3 * m.r), m.b * (0.35 + 0.65 * nightAt(light)) * step(0.01, vEmber.r + vEmber.b));
  gl_FragColor = vec4(finish(c, vFx), smoothstep(0.3, 0.62, s.a));
}`;

const SHADOW_VERTEX = /* glsl */ `
${COMMON}
attribute vec4 place; // x, z, half width, darkness
varying vec2 vUv; varying float vDark;
void main() {
  vUv = position.xy * 2.0;
  vec3 w = vec3(place.x + vUv.x * place.z, 0.0, place.y + vUv.y * place.z * 0.42);
  w.y = heightAt(w.x) + rise(w.z) + 0.05;
  vDark = place.w * (1.0 - 0.55 * nightAt(traits(curtain(w)).x));
  gl_Position = projectionMatrix * viewMatrix * vec4(w, 1.0);
}`;
const SHADOW_FRAGMENT = /* glsl */ `
varying vec2 vUv; varying float vDark;
void main() { float d = length(vUv); if (d > 1.0) discard; gl_FragColor = vec4(0.05, 0.06, 0.13, vDark * smoothstep(1.0, 0.15, d)); }`;

const MAX = 640;
const WHITE: Rgb = [1, 1, 1];
const BLACK: Rgb = [0, 0, 0];

interface Sprite {
  readonly cell: Cell;
  readonly x: number;
  readonly y: number;
  readonly z: number;
  readonly width: number;
  readonly height: number;
  readonly sway: number;
  readonly crown: Rgb;
  readonly trunk: Rgb;
  readonly ember: Rgb;
}

const instanced = (count: number, sizes: Readonly<Record<string, number>>): THREE.InstancedBufferGeometry => {
  const g = new THREE.InstancedBufferGeometry();
  g.setAttribute('position', new THREE.Float32BufferAttribute([-0.5, 0, 0, 0.5, 0, 0, -0.5, 1, 0, 0.5, 1, 0], 3));
  g.setIndex([0, 1, 2, 2, 1, 3]);
  for (const [name, size] of Object.entries(sizes)) {
    const a = new THREE.InstancedBufferAttribute(new Float32Array(count * size), size);
    a.setUsage(THREE.DynamicDrawUsage);
    g.setAttribute(name, a);
  }
  g.instanceCount = 0;
  return g;
};

const put = (g: THREE.BufferGeometry, name: string, i: number, values: readonly number[]): void => {
  const a = g.getAttribute(name);
  (a.array as Float32Array).set(values, i * a.itemSize);
};

const TREE_LOOK = TREES.crown.map((crown, i) => ({ crown: rgb(crown), trunk: rgb(TREES.trunk[i] ?? '#000000'), ember: rgb(TREES.glow[i] ?? '#000000') }));
const COAT = ANIMALS.coat.map((coat, i) => ({ crown: rgb(coat), trunk: rgb(ANIMALS.mark[i] ?? '#000000'), ember: rgb(ANIMALS.glow[i] ?? '#000000') }));
const LAMP = rgb('#ffcf7a');

/** Trees, stones, animals and landmarks: one texture, one draw call, sorted back to front. */
export class Sprites {
  readonly group = new THREE.Group();
  private readonly geometry = instanced(MAX, { cell: 4, place: 4, size: 2, crown: 3, trunk: 3, ember: 3 });
  private readonly shadows = instanced(MAX, { place: 4 });
  private plants: Sprite[] = [];
  private plantRevision = -1;

  constructor(
    shared: SharedUniforms,
    private readonly atlas: Atlas,
    anisotropy: number,
  ) {
    const texture = new THREE.CanvasTexture(atlas.canvas);
    texture.premultiplyAlpha = true;
    texture.flipY = false;
    texture.anisotropy = anisotropy;
    texture.colorSpace = THREE.NoColorSpace;

    const shadowMesh = new THREE.Mesh(
      this.shadows,
      new THREE.ShaderMaterial({ uniforms: shared.all, vertexShader: SHADOW_VERTEX, fragmentShader: SHADOW_FRAGMENT, transparent: true, depthWrite: false, side: THREE.DoubleSide }),
    );
    const mesh = new THREE.Mesh(
      this.geometry,
      new THREE.ShaderMaterial({ uniforms: { ...shared.all, uAtlas: { value: texture } }, vertexShader: VERTEX, fragmentShader: FRAGMENT, transparent: true, side: THREE.DoubleSide }),
    );
    shadowMesh.renderOrder = -45;
    mesh.renderOrder = 10;
    mesh.frustumCulled = shadowMesh.frustumCulled = false;
    this.group.add(shadowMesh, mesh);
  }

  update(view: WalkView, walkerX: number): void {
    if (view.plantRevision !== this.plantRevision) {
      this.plantRevision = view.plantRevision;
      this.plants = this.plantSprites(view);
    }
    const all = [...this.plants, ...this.animalSprites(view), ...this.landmarkSprites(view)].sort((a, b) => a.z - b.z).slice(0, MAX - 1);
    all.forEach((s, i) => this.write(s, i));
    this.geometry.instanceCount = all.length;
    for (const name of ['cell', 'place', 'size', 'crown', 'trunk', 'ember']) this.geometry.getAttribute(name).needsUpdate = true;

    let n = 0;
    put(this.shadows, 'place', n++, [walkerX - 0.15, 0, 0.75, 0.42]);
    for (const s of all) {
      const grounded = s.y - view.groundAt(s.x, s.z);
      if (grounded > 5) continue;
      const wide = Math.abs(s.width) * (s.sway > 0 ? 0.3 : 0.36) * (1 - grounded * 0.12);
      put(this.shadows, 'place', n++, [s.x - wide * 0.3, s.z + 0.05, wide, 0.4 / (1 + grounded)]);
    }
    this.shadows.instanceCount = n;
    this.shadows.getAttribute('place').needsUpdate = true;
  }

  private write(s: Sprite, i: number): void {
    const { width: W, height: H } = Atlas;
    const inset = 2.5;
    put(this.geometry, 'cell', i, [(s.cell.x + inset) / W, (s.cell.y + inset) / H, (s.cell.x + s.cell.size - inset) / W, (s.cell.y + s.cell.size - inset) / H]);
    put(this.geometry, 'place', i, [s.x, s.y, s.z, s.sway]);
    put(this.geometry, 'size', i, [s.width, s.height]);
    put(this.geometry, 'crown', i, s.crown);
    put(this.geometry, 'trunk', i, s.trunk);
    put(this.geometry, 'ember', i, s.ember);
  }

  private plantSprites(view: WalkView): Sprite[] {
    return Array.from(view.plants, (p): Sprite => {
      const { x, z, scale } = p;
      const y = view.groundAt(x, z);
      const width = p.mirrored ? -scale : scale;
      // A plant keeps the colours of the land it first appeared in.
      const grass = view.field.sample(x, 1);
      const land = view.field.sample(x, 2);
      if (p.kind === 'tree') {
        const look = TREE_LOOK[p.species] ?? { crown: WHITE, trunk: WHITE, ember: BLACK };
        // Oaks take after the grass around them, and no two trees are quite the same colour.
        const kin = p.species === 0 ? 0.34 : p.species === 1 ? 0.14 : 0;
        const own = 0.9 + 0.2 * ((Math.abs(x * 7.31) % 1) as number);
        const crown = mixRgb(look.crown, ramp(GRASS.tip, grass), kin);
        return { cell: this.atlas.tree(p.species, p.variant), x, y: y - 0.12, z, width, height: scale, sway: p.species === 4 ? 0 : 1, crown: [crown[0] * own, crown[1] * own, crown[2] * own], trunk: look.trunk, ember: look.ember };
      }
      if (p.kind === 'boulder') return { cell: this.atlas.boulder, x, y: y - 0.1, z, width: width * 1.25, height: scale, sway: 0, crown: ramp(GRASS.root, grass), trunk: ramp(LAND.soil, land), ember: BLACK };
      return { cell: this.atlas.bush, x, y: y - 0.1, z, width, height: scale, sway: 0.8, crown: mixRgb(ramp(GRASS.root, grass), ramp(GRASS.tip, grass), 0.45), trunk: ramp(GRASS.root, grass), ember: BLACK };
    });
  }

  private animalSprites(view: WalkView): Sprite[] {
    return view.animals.map((a) => {
      const look = COAT[SPECIES.indexOf(a.species)] ?? { crown: WHITE, trunk: BLACK, ember: BLACK };
      const y = view.groundAt(a.x, a.z) + a.altitude - (a.altitude > 0 ? a.scale / 2 : 0.04);
      return { cell: this.atlas.animal(a.species, frameOf(a.species, a.gait)), x: a.x, y, z: a.z, width: a.facing * a.scale, height: a.scale, sway: 0, ...look };
    });
  }

  private landmarkSprites(view: WalkView): Sprite[] {
    const l = view.landmark;
    if (!l) return [];
    const look = LANDMARK_LOOKS[l.kind];
    return [{ cell: this.atlas.landmark(l.kind), x: l.x, y: view.groundAt(l.x, l.z) - 0.25, z: l.z, width: look.size, height: look.size, sway: 0, crown: rgb(look.stone), trunk: rgb(look.timber), ember: LAMP }];
  }
}
