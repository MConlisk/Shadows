import * as THREE from 'three';
import { RULES, type WalkView } from '../../application/walk';
import { GRASS, LAND, LIGHT, WALKER, rgb } from '../../content/palette';

const five = (hexes: readonly string[]): THREE.IUniform<THREE.Vector3[]> => ({ value: hexes.map((h) => new THREE.Vector3(...rgb(h))) });
const four = (): THREE.IUniform<THREE.Vector4> => ({ value: new THREE.Vector4() });

/** Uniforms every material shares by reference: written once per frame, seen everywhere. */
export class SharedUniforms {
  private readonly texels = new Uint16Array(RULES.columns * 2 * 4);
  private readonly texture: THREE.DataTexture;
  private seen = '';
  readonly all;

  constructor() {
    this.texture = new THREE.DataTexture(this.texels, RULES.columns, 2, THREE.RGBAFormat, THREE.HalfFloatType);
    this.texture.wrapS = THREE.RepeatWrapping;
    this.texture.magFilter = this.texture.minFilter = THREE.LinearFilter;
    this.all = {
      uField: { value: this.texture },
      uEye: four(),
      uSpan: four(),
      uTime: { value: 0 },
      uHush: four(),
      uLantern: four(),
      uFlame: { value: new THREE.Vector3(...rgb(WALKER.flame)) },
      uEdge: { value: new THREE.Vector2() },
      uTop: five(LIGHT.top),
      uMid: five(LIGHT.mid),
      uLow: five(LIGHT.low),
      uSun: five(LIGHT.sun),
      uTint: five(LIGHT.tint),
      uShade: five(LIGHT.shade),
      uRoot: five(GRASS.root),
      uTip: five(GRASS.tip),
      uFlower: five(GRASS.flower),
      uSoil: five(LAND.soil),
      uRidge: five(LAND.ridge),
    } satisfies Record<string, THREE.IUniform>;
  }

  update(view: WalkView, eyeY: number): void {
    const { field, heights, horizon } = view;
    this.all.uEye.value.set(horizon.center, eyeY, horizon.halfWidth, horizon.depth);
    this.all.uSpan.value.set(field.lo, field.hi, heights.lo, heights.hi);
    this.all.uTime.value = view.time;
    const stamp = `${field.revision}:${heights.revision}`;
    if (stamp !== this.seen) {
      this.seen = stamp;
      this.upload(view);
    }
  }

  /** Both strips keep column c at slot c mod capacity, so they share one wrapping texture. */
  private upload({ field, heights }: WalkView): void {
    const half = THREE.DataUtils.toHalfFloat;
    const row = RULES.columns * 4;
    for (let i = 0; i < RULES.columns; i++) {
      const f = i * field.channels;
      for (let c = 0; c < 4; c++) this.texels[i * 4 + c] = half(field.data[f + c] ?? 0);
      this.texels[row + i * 4] = half(field.data[f + 4] ?? 0);
      this.texels[row + i * 4 + 1] = half(heights.data[i] ?? 0);
    }
    this.texture.needsUpdate = true;
  }
}
