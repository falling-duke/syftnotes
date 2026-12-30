// The home page's two rooms: a lecture hall from the back row, and a meeting from the end of the table, both with your
// laptop in front of you and the app on it. The same people and furniture move from one to the other.
// Metres, with the top of your desk at 0; flat colours, a tone each for tops, fronts and sides.
import { BoxGeometry, BufferAttribute, BufferGeometry, CanvasTexture, CylinderGeometry, Euler, ExtrudeGeometry, Group, LinearFilter, LinearMipmapLinearFilter, Mesh, PerspectiveCamera, PlaneGeometry, Quaternion, Scene, ShaderMaterial, Shape, Texture, TorusGeometry, Vector3 } from "./three/three.module.min.js";

const INK = "#16131d", PAPER = "#ffffff", LILAC = "#cdbdff", SKY = "#a3daf2", CORAL = "#ff6e4e", MUSTARD = "#ffc943";
const SKIN = ["#f2d0b1", "#c98d63", "#8d5a3b", "#e3b48d", "#5f3b2a"], HAIR = ["#332a3b", "#6b4231", "#1d1922", "#b9743d", "#dcb673"];
// Who's there: each one's hair and skin, how the hair is worn, what they have on, and whether they wear glasses.
const SHORT = 0, LONG = 1, BUN = 2, TAIL = 3, CAP = 4, SHIRT = 0, HOODIE = 1, STRIPES = 2;
const LOOKS = [
  [3, 0, LONG, HOODIE], [2, 4, BUN, SHIRT], [0, 1, SHORT, STRIPES], [1, 3, SHORT, HOODIE], [4, 0, TAIL, STRIPES], [0, 2, SHORT, SHIRT, 1],
  [2, 1, LONG, HOODIE], [1, 2, SHORT, SHIRT, 1], [3, 3, CAP, HOODIE], [2, 0, SHORT, STRIPES], [0, 4, TAIL, SHIRT],
];
const rgb = (hex) => [1, 3, 5].map((i) => parseInt(hex.slice(i, i + 2), 16) / 255);
const shade = (hex, by) => "#" + rgb(hex).map((v) => Math.round(v * by * 255).toString(16).padStart(2, "0")).join("");
const clamp = (x) => Math.min(1, Math.max(0, x));
const ease = (x) => (x < 0.5 ? 4 * x * x * x : 1 - Math.pow(-2 * x + 2, 3) / 2);
const mix = (a, b, p) => a + (b - a) * p;

export function makeRoom({ page }) {
  const scene = new Scene(), camera = new PerspectiveCamera(36, 1, 0.05, 60);
  // The room fades to the page's colour as you lean in, and leaves the laptop.
  const fade = { value: 0 }, paper = { value: rgb(page) };

  // A block's rounded edge faces away from the middle of its own curve; worked out for each pixel, the tones meet in
  // clean lines however few sides the block has. Each part of a model has its own turn and one of the model's inks;
  // stripes go round whatever has the first of them, in the second.
  const LIGHT = "vec3(.34, .8, .49)";
  const flat = (inks, stripes = 0) => new ShaderMaterial({
    uniforms: { uInks: { value: Array.from({ length: 8 }, (_, i) => rgb(inks[i] || inks[0])).flat() }, uStripes: { value: stripes }, uFade: fade, uPage: paper },
    vertexShader: `uniform vec3 uInks[8]; attribute vec3 aAt, aCore; attribute vec4 aTurn; attribute float aInk;
      varying vec3 vAt, vCore, vInk, vOther, vX, vY, vZ;
      vec3 turned(vec3 v) { return mat3(modelMatrix) * (v + 2. * cross(aTurn.xyz, cross(aTurn.xyz, v) + aTurn.w * v)); }
      void main() {
        int ink = int(aInk + .5);
        vAt = aAt; vCore = aCore; vInk = uInks[ink]; vOther = ink == 0 ? uInks[1] : vInk;
        vX = turned(vec3(1., 0., 0.)); vY = turned(vec3(0., 1., 0.)); vZ = turned(vec3(0., 0., 1.));
        gl_Position = projectionMatrix * viewMatrix * modelMatrix * vec4(position, 1.);
      }`,
    fragmentShader: `uniform vec3 uPage; uniform float uFade, uStripes; varying vec3 vAt, vCore, vInk, vOther, vX, vY, vZ;
      void main() {
        vec3 n = vCore.x < 0. ? vAt : vAt - clamp(vAt, -vCore, vCore);
        float lit = dot(normalize(vX * n.x + vY * n.y + vZ * n.z), ${LIGHT});
        vec3 ink = uStripes > 0. && fract(vAt.y * uStripes) > .62 ? vOther : vInk;
        gl_FragColor = vec4(mix(ink * (lit > .66 ? 1. : lit > .3 ? .94 : lit > -.1 ? .86 : .78), uPage, uFade), 1.);
      }`,
  });
  // What something keeps the light off, on whatever it stands on: the thing itself, pressed flat along the light. On your
  // desk it stops at the desk's edges (half its width, and its back).
  const edge = { value: [99, -99] }, anywhere = { value: [99, -99] };
  const pressed = (ink, on) => new ShaderMaterial({
    uniforms: { uInk: { value: rgb(ink) }, uEdge: on, uFade: fade, uPage: paper },
    vertexShader: `varying vec3 vOn;
      void main() {
        vec3 light = ${LIGHT} * mat3(modelMatrix), at = position - light * max(position.y, 0.) / light.y;
        vec4 on = modelMatrix * vec4(at.x, .0015, at.z, 1.);
        vOn = on.xyz;
        gl_Position = projectionMatrix * viewMatrix * on;
      }`,
    fragmentShader: `uniform vec3 uInk, uPage; uniform vec2 uEdge; uniform float uFade; varying vec3 vOn;
      void main() {
        if (abs(vOn.x) > uEdge.x || vOn.z < uEdge.y) discard;
        gl_FragColor = vec4(mix(uInk, uPage, uFade), 1.);
      }`,
  });
  /** A picture on a flat surface, or one turning into another. */
  const shown = (first, second = first, swap = { value: 0 }) => new ShaderMaterial({
    uniforms: { uOne: { value: first }, uTwo: { value: second }, uSwap: swap, uFade: fade, uPage: paper },
    vertexShader: "varying vec2 vAt; void main() { vAt = uv; gl_Position = projectionMatrix * modelViewMatrix * vec4(position, 1.); }",
    fragmentShader: "uniform sampler2D uOne, uTwo; uniform vec3 uPage; uniform float uFade, uSwap; varying vec2 vAt; void main() { gl_FragColor = vec4(mix(vAt.x < uSwap * 1.002 - .001 ? texture2D(uTwo, vAt).rgb : texture2D(uOne, vAt).rgb, uPage, uFade), 1.); }",
  });

  /** A block with every edge rounded, its middle at 0. */
  function block(w, h, d, r = 0.05) {
    const b = Math.min(r, w / 2, h / 2, d / 2) * 0.98, x = w / 2 - b, y = h / 2 - b, c = Math.min(b, x, y) * 0.9, s = new Shape(), round = r > 0.04 ? 3 : 1;
    s.moveTo(-x + c, -y).lineTo(x - c, -y).quadraticCurveTo(x, -y, x, -y + c).lineTo(x, y - c).quadraticCurveTo(x, y, x - c, y)
      .lineTo(-x + c, y).quadraticCurveTo(-x, y, -x, y - c).lineTo(-x, -y + c).quadraticCurveTo(-x, -y, -x + c, -y);
    const g = new ExtrudeGeometry(s, { depth: d - 2 * b, bevelEnabled: true, bevelThickness: b, bevelSize: b, bevelSegments: round, curveSegments: round }).translate(0, 0, -(d / 2 - b));
    g.userData.core = new Vector3(x - c, y - c, d / 2 - b);
    return g;
  }
  const plate = (w, h, d) => new BoxGeometry(w, h, d).toNonIndexed();
  const drum = (top, bottom, h, sides = 24) => new CylinderGeometry(top, bottom, h, sides).toNonIndexed();
  const ring = (r, thick, sides = 18, turn = Math.PI * 2) => new TorusGeometry(r, thick, 6, sides, turn).toNonIndexed();

  /** Shapes put together into one, so that each thing in the room is drawn in one go. A part is a shape or another model,
      the number of its ink, where it is and how it's turned. */
  function model(...parts) {
    const count = parts.reduce((sum, [part]) => sum + part.attributes.position.count, 0), g = new BufferGeometry(), to = {};
    for (const [name, size] of [["position", 3], ["aAt", 3], ["aCore", 3], ["aTurn", 4], ["aInk", 1]])
      g.setAttribute(name, (to[name] = new BufferAttribute(new Float32Array(count * size), size)));
    const v = new Vector3(), q = new Quaternion(), own = new Quaternion(), e = new Euler();
    let i = 0;
    for (const [part, ink = 0, x = 0, y = 0, z = 0, rx = 0, ry = 0, rz = 0] of parts) {
      const has = part.attributes, core = part.userData.core;
      q.setFromEuler(e.set(rx, ry, rz));
      for (let k = 0; k < has.position.count; k++, i++) {
        v.fromBufferAttribute(has.position, k).applyQuaternion(q);
        to.position.setXYZ(i, v.x + x, v.y + y, v.z + z);
        v.fromBufferAttribute(has.aAt || (core ? has.position : has.normal), k); // with no curve of its own, which way it faces
        to.aAt.setXYZ(i, v.x, v.y, v.z);
        if (has.aCore) v.fromBufferAttribute(has.aCore, k); else if (core) v.copy(core); else v.set(-1, 0, 0);
        to.aCore.setXYZ(i, v.x, v.y, v.z);
        if (has.aTurn) own.fromBufferAttribute(has.aTurn, k).premultiply(q); else own.copy(q);
        to.aTurn.setXYZW(i, own.x, own.y, own.z, own.w);
        to.aInk.setX(i, has.aInk ? has.aInk.getX(k) : ink);
      }
    }
    return g;
  }
  const made = (shape, inks, stripes) => new Mesh(shape, flat(inks, stripes));
  /** Something that stands on a desk, with its shadow. */
  function stood(shape, inks, on = anywhere) {
    const what = new Group();
    what.add(made(shape, inks), new Mesh(shape, pressed("#dfdcd5", on)));
    return what;
  }
  const add = (to, what, x = 0, y = 0, z = 0) => {
    what.position.set(x, y, z);
    to.add(what);
    return what;
  };

  // Where each thing is in class (a) and at work (b): x, y, z, turn, size. One with no place in a room shrinks away.
  const things = [];
  function place(what, a, b, late = 0) {
    scene.add(what);
    things.push({ what, a: a || [...b.slice(0, 4), 0], b: b || [...a.slice(0, 4), 0], late });
    return what;
  }

  // --- people ----------------------------------------------------------------------------------------------------------
  const TOP = 0, TRIM = 1, FACE = 2, NOSE = 3, HAIRS = 4, DARK = 5, EXTRA = 6, LIPS = 7;
  const kept = {}, once = (name, make) => kept[name] || (kept[name] = make());
  const sleeve = block(0.125, 0.46, 0.13, 0.06), hand = block(0.085, 0.1, 0.1, 0.041), cuff = block(0.118, 0.04, 0.122, 0.018);
  // An arm from its shoulder: down by the side, or bent with the hand on the desk.
  const hanging = model([sleeve, TOP, 0, -0.19, 0], [cuff, TRIM, 0, -0.4, 0], [hand, FACE, 0, -0.45, 0]);
  const pointing = model([hanging], [block(0.022, 0.13, 0.022, 0.01), EXTRA, 0, -0.53, -0.02, 0.4]);
  const bent = model([block(0.125, 0.32, 0.13, 0.06), TOP, 0, -0.12, -0.045, 0.35], [block(0.11, 0.34, 0.115, 0.05), TOP, 0, -0.165, -0.23, 2.086],
    [cuff, TRIM, 0, -0.1, -0.345, 2.086], [hand, FACE, 0, -0.07, -0.4, 1.75]);
  const torso = (wears, legs, armsToo) => once(`torso ${wears} ${legs} ${armsToo}`, () => model(
    [block(0.42, 0.58, 0.27, 0.12), TOP, 0, 0.29, 0], [block(0.13, 0.12, 0.13, 0.05), FACE, 0, 0.6, 0],
    ...(wears === HOODIE ? [[block(0.29, 0.17, 0.13, 0.06), TRIM, 0, 0.51, 0.125, 0.25], [block(0.25, 0.09, 0.22, 0.04), TRIM, 0, 0.57, 0.01]]
      : [[block(0.2, 0.06, 0.2, 0.028), TRIM, 0, 0.58, 0]]),
    ...(legs ? [-1, 1].flatMap((side) => [[block(0.16, 0.8, 0.18, 0.06), DARK, side * 0.1, -0.36, 0], [block(0.15, 0.09, 0.27, 0.04), EXTRA, side * 0.1, -0.76, -0.04]]) : []),
    ...(armsToo ? [[bent, 0, -0.235, 0.5], [bent, 0, 0.235, 0.5]] : [])));
  const head_ = (worn, glasses) => once(`head ${worn} ${glasses}`, () => {
    const parts = [[block(0.26, 0.29, 0.26, 0.11), FACE, 0, 0.145, 0], [block(0.036, 0.052, 0.045, 0.016), NOSE, 0, 0.112, -0.135]];
    for (const side of [-1, 1]) {
      parts.push([block(0.056, 0.015, 0.02, 0.007), HAIRS, side * 0.058, 0.196, -0.127, 0, 0, side * -0.08]);
      if (worn !== LONG) parts.push([block(0.035, 0.075, 0.055, 0.017), NOSE, side * 0.134, 0.135, 0.012]);
      if (glasses) parts.push([ring(0.037, 0.0055), DARK, side * 0.058, 0.15, -0.142], [block(0.008, 0.01, 0.15, 0.003), DARK, side * 0.134, 0.16, -0.07]);
    }
    if (glasses) parts.push([block(0.03, 0.009, 0.01, 0.003), DARK, 0, 0.156, -0.144]);
    const nape = [block(0.21, 0.13, 0.12, 0.05), HAIRS, 0, 0.075, 0.08], back = [block(0.3, 0.27, 0.2, 0.1), HAIRS, 0, 0.18, 0.055];
    if (worn === CAP) parts.push([block(0.31, 0.17, 0.31, 0.084), EXTRA, 0, 0.262, 0.003], [block(0.23, 0.024, 0.18, 0.011), EXTRA, 0, 0.215, -0.2, -0.12], [block(0.034, 0.02, 0.034, 0.009), TRIM, 0, 0.35, 0], [block(0.27, 0.16, 0.18, 0.07), HAIRS, 0, 0.14, 0.055], nape);
    else parts.push([block(0.3, 0.17, 0.3, 0.084), HAIRS, 0, 0.25, 0.005], [block(0.2, 0.06, 0.07, 0.029), HAIRS, 0.03, 0.262, -0.128, 0.1, 0, -0.12]);
    if (worn === SHORT) parts.push(back, nape);
    if (worn === LONG) parts.push([block(0.3, 0.36, 0.18, 0.09), HAIRS, 0, 0.13, 0.07], [block(0.115, 0.36, 0.11, 0.05), HAIRS, -0.09, -0.05, 0.095, 0, 0, -0.05], [block(0.12, 0.42, 0.12, 0.055), HAIRS, 0.012, -0.08, 0.112], [block(0.105, 0.33, 0.11, 0.05), HAIRS, 0.1, -0.035, 0.09, 0, 0, 0.06]);
    if (worn === BUN) parts.push(back, [ring(0.05, 0.018, 14), TRIM, 0, 0.335, 0.085, 1.2], [block(0.17, 0.15, 0.17, 0.074), HAIRS, 0, 0.39, 0.105]);
    if (worn === TAIL) parts.push(back, [block(0.075, 0.06, 0.06, 0.027), TRIM, 0, 0.225, 0.165], [block(0.12, 0.2, 0.11, 0.054), HAIRS, 0, 0.17, 0.215, -0.45], [block(0.1, 0.28, 0.095, 0.046), HAIRS, 0, 0.01, 0.235, 0.06]);
    return model(...parts);
  });
  const eyes_ = model(...[-1, 1].map((side) => [block(0.027, 0.046, 0.02, 0.009), DARK, side * 0.058])), mouth_ = model([block(0.075, 0.03, 0.02, 0.009), LIPS]);
  const people = [];
  /** Someone sitting (or, with legs, standing), their seat at 0, facing away from you. Those whose faces you'll see can
      blink and talk, and the ones near you move their hands. */
  function person(n, top, { stands = false, near = stands } = {}) {
    const who = new Group(), head = new Group(), [hair, skin, worn, wears, glasses] = LOOKS[n % LOOKS.length], stripes = wears === STRIPES ? 11 : 0;
    const inks = [top, top === PAPER ? "#dcd8cf" : stripes ? PAPER : shade(top, 0.86), SKIN[skin], shade(SKIN[skin], 0.88), HAIR[hair], INK, stands ? PAPER : [CORAL, SKY, MUSTARD][n % 3], "#7a3238"];
    who.add(made(torso(wears, stands, !near), inks, stripes));
    const one = { who, head, n, arms: [] };
    if (near) for (const side of [-1, 1]) one.arms.push(add(who, made(!stands ? bent : side < 0 ? pointing : hanging, inks, stripes), side * 0.235, 0.5, 0));
    head.add(made(head_(worn, glasses), inks));
    if (near) {
      one.eyes = add(head, made(eyes_, inks), 0, 0.15, -0.128);
      one.mouth = add(head, made(mouth_, inks), 0, 0.055, -0.124);
    }
    add(who, head, 0, 0.6, 0);
    people.push(one);
    return who;
  }

  // --- things on desks -------------------------------------------------------------------------------------------------
  // Laptops with a page of notes or a slide on them, a notebook someone's writing in, a bottle, and a cup to go.
  const line = (w, x, y, ink) => [plate(w, 0.009, 0.001), ink, x, y, 0.0085];
  const openLaptop = (...page) => model([block(0.37, 0.016, 0.25, 0.007), 0, 0, 0.008, 0.07], [plate(0.31, 0.001, 0.1), 1, 0, 0.0165, 0.04], [plate(0.12, 0.001, 0.065), 2, 0, 0.0165, 0.145],
    [model([block(0.37, 0.245, 0.013, 0.006), 0, 0, 0.1225, 0], [plate(0.35, 0.22, 0.001), 1, 0, 0.125, 0.0068], [plate(0.342, 0.212, 0.001), 3, 0, 0.125, 0.0076], ...page), 0, 0, 0.012, -0.055, -0.27]);
  const laptops = [
    openLaptop(line(0.13, -0.08, 0.2, 1), ...[0.17, 0.152, 0.134, 0.104, 0.086, 0.068, 0.05].map((y, i) => line([0.25, 0.27, 0.19, 0.26, 0.24, 0.27, 0.12][i], -0.145 + [0.125, 0.135, 0.095, 0.13, 0.12, 0.135, 0.06][i], y, 2))),
    openLaptop([plate(0.342, 0.212, 0.001), 4, 0, 0.125, 0.008], line(0.16, -0.06, 0.195, 3), [plate(0.12, 0.1, 0.001), 5, -0.08, 0.11, 0.0085], ...[0.15, 0.13, 0.11, 0.09].map((y) => line(0.12, 0.08, y, 3))),
  ];
  const laptopInks = (ink) => ["#cfccc4", "#2b2734", "#bdbab2", "#fdfcfa", ink, INK];
  const openBook = model([block(0.36, 0.014, 0.26, 0.006), 0, 0, 0.007], [block(0.168, 0.012, 0.245, 0.005), 1, -0.0865, 0.018, 0], [block(0.168, 0.012, 0.245, 0.005), 1, 0.0865, 0.018, 0],
    ...[-0.08, -0.05, -0.02, 0.01, 0.04, 0.07].flatMap((z, i) => [[plate(0.12, 0.001, 0.006), 2, -0.09, 0.0245, z], ...(i < 3 ? [[plate(i === 2 ? 0.06 : 0.12, 0.001, 0.006), 2, i === 2 ? 0.056 : 0.086, 0.0245, z]] : [])]),
    [block(0.012, 0.012, 0.15, 0.005), 3, 0.11, 0.03, 0.06, 0, -0.6]);
  const bookInks = (ink) => [ink, PAPER, "#b9b4c4", INK];
  const bottle = model([drum(0.036, 0.036, 0.17), 0, 0, 0.085, 0], [drum(0.02, 0.036, 0.03), 0, 0, 0.185, 0], [drum(0.024, 0.024, 0.04), 1, 0, 0.215, 0], [drum(0.0368, 0.0368, 0.03), 2, 0, 0.1, 0]);
  const cup = model([drum(0.042, 0.032, 0.12), 0, 0, 0.06, 0], [drum(0.0415, 0.0365, 0.05), 1, 0, 0.066, 0], [drum(0.045, 0.045, 0.014), 2, 0, 0.126, 0], [drum(0.036, 0.04, 0.012), 2, 0, 0.138, 0]);

  // --- the lecture hall ------------------------------------------------------------------------------------------------
  const seats = [];
  const tops = [LILAC, MUSTARD, SKY, CORAL, PAPER, SKY, MUSTARD, LILAC, CORAL, SKY, LILAC, MUSTARD, PAPER, CORAL, SKY, LILAC, MUSTARD, CORAL];
  const row = (k) => ({ z: -1.75 - k * 1.45, y: -0.62 - k * 0.27 });
  const around = [[-1.6, -2.35, -1.25], [1.62, -1.55, 1.2], [-1.6, -3.5, -1.4], [1.62, -2.7, 1.35], [1.62, -3.85, 1.5]];
  const chair = model([block(0.5, 0.5, 0.07, 0.03), 0, 0, 0.3, 0.22], [block(0.4, 0.36, 0.02, 0.009), 1, 0, 0.32, 0.262], [block(0.5, 0.07, 0.5, 0.03), 0, 0, -0.05, 0], [block(0.07, 0.8, 0.07, 0.03), 0, 0, -0.45, 0],
    ...[-1, 1].flatMap((side) => [[block(0.05, 0.04, 0.3, 0.018), 0, side * 0.27, 0.17, 0.05], [block(0.035, 0.2, 0.04, 0.016), 0, side * 0.27, 0.07, 0.12]]),
    ...[0, 1, 2, 3, 4].flatMap((i) => { const a = i * 1.2566, x = Math.sin(a), z = Math.cos(a); return [[block(0.05, 0.04, 0.28, 0.018), 0, x * 0.14, -0.86, z * 0.14, 0, a], [drum(0.03, 0.03, 0.03, 12), 1, x * 0.27, -0.91, z * 0.27, 0, a, Math.PI / 2]]; }));
  let n = 0;
  for (let k = 0; k < 4; k++) {
    const { z, y } = row(k), wide = 7.6 + k * 1.1, legs = [-2, -1, 0, 1, 2].map((i) => [block(0.05, 0.64, 0.4, 0.02), 2, (i * (wide - 0.3)) / 4, -0.35, 0]);
    place(made(model([block(wide, 0.06, 0.52, 0.03), 0], [block(wide, 0.62, 0.05, 0.02), 1, 0, -0.32, -0.2], ...legs), [PAPER, "#e4e1da", "#d6d2ca"]), [0.4, y + 0.36, z, 0, 1], [0.4, -1.6, z, 0, 0], k * 0.05);
    for (let i = 0; i < 5 + (k % 2); i++, n++) {
      if ((n * 7) % 11 === 3) continue; // an empty seat here and there
      const x = 0.4 + (i - (4 + (k % 2)) / 2) * (1.32 + k * 0.05) + Math.sin(n * 5.1) * 0.08, at = around[seats.length], on = y + 0.391;
      const who = person(n, tops[n % tops.length], { near: !!at || k === 0 });
      place(who, [x, y, z + 0.62, Math.sin(n * 2.3) * 0.12, 1], at ? [at[0], -0.4, at[1], at[2], 1.06] : null, 0.05 + (n % 6) * 0.05);
      if (at) place(made(chair, [INK, "#2c2836"]), null, [at[0], -0.4, at[1], at[2], 1.06], 0.1);
      seats.push(who);
      if (n % 2) place(stood(laptops[n % 4 === 1 ? 0 : 1], laptopInks([SKY, LILAC, MUSTARD][n % 3])), [x, on, z - 0.02, Math.sin(n) * 0.1, 1], null, 0.05);
      else place(stood(openBook, bookInks([LILAC, SKY, MUSTARD][n % 3])), [x + 0.03, on, z + 0.04, 0.12, 1], null, 0.05);
      if (n % 3 === 0) place(stood(bottle, [[SKY, CORAL, LILAC][k % 3], INK, PAPER]), [x + 0.38, on, z - 0.04, 0, 1.1], null, 0.05);
      if (n % 5 === 1) place(stood(cup, [PAPER, "#c79a6b", INK]), [x - 0.36, on, z, 0, 1.1], null, 0.05);
    }
  }
  const lecturer = person(7, CORAL, { stands: true });
  place(lecturer, [-1.75, -0.95, -8.1, Math.PI - 0.25, 1.32], [-1.6, -0.28, -5.35, Math.PI - 0.35, 1.12], 0.1);
  // The lectern, its microphone and the lecturer's papers.
  place(made(model([block(0.62, 1.15, 0.42, 0.03), 0, 0, 0.575, 0], [block(0.74, 0.06, 0.52, 0.025), 1, 0, 1.18, 0.02, 0.2], [block(0.5, 0.8, 0.02, 0.009), 1, 0, 0.6, 0.212],
    [plate(0.3, 0.006, 0.22), 2, 0.05, 1.22, 0.03, 0.2], [block(0.016, 0.26, 0.016, 0.007), 3, -0.24, 1.32, 0, -0.35], [block(0.04, 0.07, 0.04, 0.019), 3, -0.24, 1.45, -0.05, -0.35]),
  ["#d9a679", "#c48f62", PAPER, INK]), [-3.05, -1.95, -8.1, 0.2, 1.2], null, 0.1);

  // The board: chalk in class, with its ledge; at work a screen on the wall.
  const swap = { value: 0 };
  const wall = new Group();
  wall.add(made(model([block(5.6, 2.5, 0.1, 0.05), 0], [plate(5.6, 2.5, 0.001), 1, -0.16, -0.16, -0.06]), [INK, "#e3e1da"]));
  add(wall, new Mesh(new PlaneGeometry(5.36, 2.26), shown(drawn(1424, 600, board), drawn(1424, 600, plan), swap)), 0, 0, 0.056);
  place(wall, [1.35, 0.78, -9, 0, 1], [0.55, 0.92, -6.1, 0, 0.62], 0.15);
  place(made(model([block(5.2, 0.05, 0.16, 0.02), 0, 0, 0, 0], [block(0.13, 0.03, 0.03, 0.013), 1, 0.7, 0.04, 0.02, 0, 0.3], [block(0.1, 0.03, 0.03, 0.013), 2, 0.95, 0.04, 0.03, 0, -0.2], [block(0.12, 0.03, 0.03, 0.013), 3, 1.3, 0.04, 0.02], [block(0.24, 0.08, 0.1, 0.02), 4, 1.95, 0.065, 0.01]),
    ["#3a3546", PAPER, MUSTARD, CORAL, "#8a8594"]), [1.35, -0.5, -8.87, 0, 1], null, 0.1);
  // On a wide screen there's more wall to the right of it: a clock, a door and the windows; at work, notes stuck up.
  const second = made(model([plate(0.012, 0.3, 0.004), 0, 0, 0.1, 0]), [CORAL]), clock = new Group();
  clock.add(made(model([drum(0.36, 0.36, 0.06, 32), 0, 0, 0, 0, Math.PI / 2], [drum(0.32, 0.32, 0.01, 32), 1, 0, 0, 0.03, Math.PI / 2],
    ...Array.from({ length: 12 }, (_, i) => [plate(0.014, i % 3 ? 0.03 : 0.06, 0.002), 0, Math.sin(i * 0.5236) * 0.27, Math.cos(i * 0.5236) * 0.27, 0.036, 0, 0, -i * 0.5236]),
    [plate(0.026, 0.16, 0.004), 0, -0.065, 0.03, 0.038, 0, 0, 1.1], [plate(0.018, 0.24, 0.004), 0, 0.03, 0.115, 0.04, 0, 0, -0.25]), [INK, PAPER]));
  add(clock, second, 0, 0, 0.044);
  place(clock, [5.05, 1.45, -9, 0, 1], [3.1, 1.75, -6.2, 0, 0.75], 0.1);
  place(made(model([block(1.3, 2.7, 0.08, 0.02), 0, 0, 1.35, 0], [block(1.12, 2.55, 0.06, 0.02), 1, 0, 1.3, 0.03], [plate(0.3, 0.9, 0.01), 2, 0.25, 1.75, 0.062], [block(0.16, 0.035, 0.05, 0.015), 3, -0.4, 1.2, 0.09]),
    ["#d9d6ce", LILAC, "#e8f5fb", INK]), [6.6, -1.95, -9, 0, 1], null, 0.1);
  const pane = model([block(1.7, 1.9, 0.08, 0.02), 0], [plate(1.54, 1.74, 0.01), 1, 0, 0, 0.04], [plate(0.3, 1.74, 0.002), 2, 0.2, 0, 0.047], [plate(0.12, 1.74, 0.002), 2, 0.48, 0, 0.047], [plate(0.06, 1.74, 0.03), 0, 0, 0, 0.05], [plate(1.54, 0.06, 0.03), 0, 0, 0.2, 0.05], [block(1.9, 0.07, 0.2, 0.02), 0, 0, -0.98, 0.08]);
  for (const x of [8.7, 10.8]) place(made(pane, [PAPER, SKY, "#bfe5f6"]), [x, 1, -9, 0, 1], null, 0.1);
  place(made(model(...[[0, 0, 1], [0.34, 0.03, 2], [0.68, -0.02, 3], [0.02, -0.34, 3], [0.35, -0.33, 4], [0.69, -0.36, 1], [0.36, -0.68, 2]].flatMap(([x, y, ink], i) => [[plate(0.28, 0.28, 0.006), ink, x, y, 0, 0, 0, Math.sin(i * 4) * 0.07], [plate(0.18, 0.014, 0.002), 0, x, y + 0.04, 0.005], [plate(0.12, 0.014, 0.002), 0, x - 0.03, y - 0.01, 0.005]])),
    [INK, MUSTARD, SKY, LILAC, CORAL]), null, [3.7, 0.95, -6.2, 0, 1], 0.3);

  // --- the meeting room ------------------------------------------------------------------------------------------------
  place(made(model([block(2.5, 0.07, 5.4, 0.03), 0, 0, -0.045, -1.7], [block(2.42, 0.05, 5.32, 0.02), 1, 0, -0.1, -1.7], [block(0.5, 1.2, 3.2, 0.1), 1, 0, -0.75, -1.9], [block(0.24, 0.004, 0.14, 0.001), 2, 0, -0.009, -2.6], [plate(0.05, 0.002, 0.05), 3, -0.05, -0.006, -2.6], [plate(0.05, 0.002, 0.05), 3, 0.05, -0.006, -2.6]),
    [PAPER, "#d9d6ce", "#bdbab2", INK]), [0, -1.4, -0.4, 0, 0], [0, 0, 0, 0, 1], 0);
  const folder = model([block(0.3, 0.016, 0.4, 0.007), 0, 0, 0.008, 0], [plate(0.27, 0.004, 0.37), 1, 0.012, 0.017, 0.012, 0, 0.03], ...[-0.13, -0.09, -0.05, -0.01, 0.03].map((z, i) => [plate(i === 4 ? 0.1 : 0.2, 0.001, 0.008), i ? 2 : 3, i === 4 ? -0.04 : 0.01, 0.02, z, 0, 0.03]));
  for (const [x, z, c, turn] of [[-0.85, -1.2, SKY, 0.15], [0.8, -2.0, LILAC, -0.2], [-0.8, -3.0, MUSTARD, 0.1]])
    place(stood(folder, [c, PAPER, "#b9b4c4", INK]), null, [x, 0, z, turn, 1], 0.3);
  [[0.84, -1.3], [-0.84, -2.25], [0.84, -3.75]].forEach(([x, z], i) => place(stood(laptops[i % 2], laptopInks([LILAC, MUSTARD, SKY][i])), null, [x, 0, z, x > 0 ? Math.PI / 2 + 0.1 : -Math.PI / 2 - 0.1, 1.15], 0.3));
  for (const [x, z, what, ...inks] of [[0.55, -1.75, cup, PAPER, "#c79a6b", INK], [-0.55, -1.72, bottle, SKY, INK, PAPER], [-0.5, -3.55, cup, PAPER, "#c79a6b", INK], [0.5, -3.3, bottle, LILAC, INK, PAPER]])
    place(stood(what, inks), null, [x, 0, z, 0, 1.15], 0.35);
  const leaf = (l, lean, turn, ink) => { const up = l / 2; return [block(0.15, l, 0.07, 0.034), ink, Math.sin(lean) * -up * Math.cos(turn), 0.44 + Math.cos(lean) * up, Math.sin(lean) * up * Math.sin(turn), 0, turn, lean]; };
  place(made(model([drum(0.24, 0.18, 0.44), 0, 0, 0.22, 0], [drum(0.265, 0.265, 0.07), 0, 0, 0.42, 0], [drum(0.225, 0.225, 0.01), 3, 0, 0.457, 0],
    ...[[0.95, 0.08, 0], [0.8, 0.42, 0.3], [0.82, -0.42, 0.1], [0.7, 0.5, 1.9], [0.72, -0.5, 1.4], [1.05, -0.16, 0.6], [0.6, 0.75, 0.9], [0.58, -0.78, 0.4]].map(([l, lean, turn], i) => leaf(l, lean, turn, 1 + (i % 2)))),
  [CORAL, "#4f9d77", "#3f8564", "#4a2c20"]), null, [2.55, -1.4, -5.2, 0, 1.3], 0.25);
  // The floor, and the skirting where it meets the wall.
  add(scene, made(model([plate(40, 0.01, 24), 0], [block(40, 0.13, 0.04, 0.015), 1, 0, 0.065, -12]), ["#e9e7e0", "#f0eee8"]), 0, -1.405, 5.7);

  // --- your desk: the laptop, a mug, a notebook and a phone ---------------------------------------------------------------
  place(made(model([block(9, 0.08, 1.7, 0.03), 0, 0, -0.045, 0.45]), [PAPER]), [0, 0, 0, 0, 1], [0, -1.3, 0.9, 0, 0], 0);
  const W = 1.02, H = W / 1.6, tall = H + 0.09, lean = 0.24;
  const laptop = add(scene, stood(model([block(1.1, 0.028, 0.74, 0.013), 0, 0, 0.014, 0.06], [block(0.9, 0.024, 0.03, 0.011), 1, 0, 0.034, -0.292],
    [model([block(1.1, tall, 0.024, 0.011), 1, 0, tall / 2, 0], [drum(0.005, 0.005, 0.002, 10), 2, 0, tall - 0.021, 0.0125, Math.PI / 2]), 0, 0, 0.026, -0.29, -lean]), ["#cbc8c0", INK, "#4b4658"], edge));
  const deck = add(laptop, new Mesh(new PlaneGeometry(1.08, 0.7), shown(drawn(1620, 1050, keys))), 0, 0.0285, 0.07);
  deck.rotation.x = -Math.PI / 2;
  const lid = add(laptop, new Group(), 0, 0.026, -0.29);
  lid.rotation.x = -lean;
  // Its screen: one picture of the app fading into the next, or to white (uBlank) while the room changes.
  const display = { uOne: { value: null }, uTwo: { value: null }, uSwap: { value: 0 }, uBlank: { value: 0 } };
  const screen = add(lid, new Mesh(new PlaneGeometry(W, H), new ShaderMaterial({
    uniforms: display,
    vertexShader: "varying vec2 vAt; void main() { vAt = uv; gl_Position = projectionMatrix * modelViewMatrix * vec4(position, 1.); }",
    fragmentShader: "uniform sampler2D uOne, uTwo; uniform float uSwap, uBlank; varying vec2 vAt; void main() { gl_FragColor = vec4(mix(mix(texture2D(uOne, vAt).rgb, texture2D(uTwo, vAt).rgb, uSwap), vec3(.98), uBlank), 1.); }",
  })), 0, tall / 2 + 0.005, 0.0135);
  laptop.traverse(({ material }) => { if (material && material.uniforms.uFade && !material.uniforms.uEdge) material.uniforms.uFade = { value: 0 }; }); // its shadow fades
  place(stood(model([drum(0.085, 0.075, 0.19, 32), 0, 0, 0.095, 0], [drum(0.074, 0.074, 0.002, 32), 1, 0, 0.1905, 0], [drum(0.068, 0.068, 0.002, 32), 2, 0, 0.192, 0], [ring(0.052, 0.013, 14, Math.PI), 0, 0.075, 0.1, 0, 0, 0, -Math.PI / 2]), [CORAL, shade(CORAL, 0.78), "#4a2c20"], edge),
    [0.86, 0, -0.02, 0.5, 1], [0.84, 0, -0.1, 0.5, 1]);
  place(stood(model([block(0.42, 0.028, 0.54, 0.012), 0, 0, 0.014, 0], [block(0.2, 0.004, 0.1, 0.0015), 1, 0.03, 0.029, -0.12], [plate(0.13, 0.001, 0.01), 2, 0.02, 0.0318, -0.13], [plate(0.09, 0.001, 0.01), 2, 0, 0.0318, -0.105],
    ...Array.from({ length: 11 }, (_, i) => [ring(0.017, 0.004, 10), 3, -0.2, 0.016, -0.225 + i * 0.045]), [block(0.024, 0.024, 0.36, 0.011), 2, 0.1, 0.042, 0.06, 0, 0.3], [block(0.026, 0.026, 0.07, 0.012), 4, 0.052, 0.042, 0.2145, 0, 0.3], [block(0.008, 0.01, 0.1, 0.003), 3, 0.075, 0.058, 0.165, 0, 0.3]),
  [LILAC, PAPER, INK, "#8a8594", CORAL], edge), [-0.98, 0, 0.12, 0.18, 1], [-0.92, 0, 0.1, 0.12, 0.9]);

  /** The app's pictures and the ones drawn below, as they are: no colour changed on the way. */
  function texture(source) {
    const t = source instanceof HTMLCanvasElement ? new CanvasTexture(source) : new Texture(source);
    t.generateMipmaps = true;
    t.minFilter = LinearMipmapLinearFilter;
    t.magFilter = LinearFilter;
    t.anisotropy = 8;
    t.needsUpdate = true;
    return t;
  }
  function drawn(w, h, draw) {
    const canvas = document.createElement("canvas");
    canvas.width = w;
    canvas.height = h;
    draw(canvas.getContext("2d"), w, h);
    return texture(canvas);
  }
  function words(c, text, x, y, size, colour, weight = 700) {
    c.font = `${weight} ${size}px "Atkinson Hyperlegible Next", sans-serif`;
    c.fillStyle = colour;
    c.fillText(text, x, y);
  }
  function strokes(c, colour, thick, ...paths) {
    c.lineWidth = thick;
    c.lineCap = c.lineJoin = "round";
    c.strokeStyle = colour;
    for (const [from, ...to] of paths) {
      c.beginPath();
      c.moveTo(...from);
      to.forEach((p) => (p.length > 2 ? c.bezierCurveTo(...p) : c.lineTo(...p)));
      c.stroke();
    }
  }
  /** The lecture the laptop is recording, on the board: a planetary gear set, and how much slower it turns. */
  function board(c, w, h) {
    c.fillStyle = "#1f1b29";
    c.fillRect(0, 0, w, h);
    words(c, "Planetary gears", 84, 128, 64, "#f6f4ef", 600);
    strokes(c, "#6d667d", 6, [[86, 152], [540, 148]]);
    words(c, "1 + R ÷ S = 4", 84, 296, 118, MUSTARD);
    words(c, "ring 54 teeth, sun 18", 84, 388, 50, "#b9b4c4", 500);
    words(c, "4 turns in, 1 turn out", 84, 492, 50, "#8f889e", 500);
    // A gear, or the ring's inside: its teeth step between two circles, one of them pointing along `turn`.
    const gear = (x, y, r, teeth, turn, colour) => {
      c.beginPath();
      for (let i = 0; i < teeth; i++) for (const [out, at] of [[-8, -0.3], [7, -0.14], [7, 0.14], [-8, 0.3]]) {
        const a = turn + ((i + at) / teeth) * Math.PI * 2;
        c.lineTo(x + Math.cos(a) * (r + out), y + Math.sin(a) * (r + out));
      }
      c.closePath();
      c.lineWidth = 7;
      c.lineJoin = "round";
      c.strokeStyle = colour;
      c.stroke();
    };
    const circle = (x, y, r, colour, thick) => {
      c.beginPath();
      c.arc(x, y, r, 0, 7);
      c.lineWidth = thick;
      c.strokeStyle = colour;
      c.stroke();
    };
    const x = 1160, y = 290, r = 75, up = -Math.PI / 2;
    circle(x, y, r * 3 + 32, "#f6f4ef", 8);
    gear(x, y, r * 3, 54, up, "#f6f4ef");
    for (let i = 0; i < 3; i++) {
      const a = up + (i * Math.PI * 2) / 3, px = x + Math.cos(a) * r * 2, py = y + Math.sin(a) * r * 2;
      strokes(c, LILAC, 9, [[x, y], [px, py]]);
      gear(px, py, r, 18, a, SKY);
      circle(px, py, 18, SKY, 7);
    }
    c.fillStyle = "#1f1b29";
    c.beginPath();
    c.arc(x, y, r - 10, 0, 7);
    c.fill();
    gear(x, y, r, 18, up + Math.PI / 18, MUSTARD);
    circle(x, y, 20, MUSTARD, 8);
    strokes(c, CORAL, 9, [[x - 34, y + 28], [x - 58, y - 8, x - 38, y - 48, x + 6, y - 46]], [[x - 12, y - 62], [x + 10, y - 46], [x - 8, y - 28]]);
  }
  /** And the meeting's plan, on the screen: the days it has left, and what happens on them. */
  function plan(c, w, h) {
    c.fillStyle = PAPER;
    c.fillRect(0, 0, w, h);
    words(c, "Website launch", 84, 132, 88, INK, 800);
    const day = (i) => 84 + i * 180;
    ["Mon 9", "Tue 10", "Wed 11", "Thu 12", "Fri 13", "Mon 16", "Tue 17"].forEach((name, i) => {
      if (i) strokes(c, "#e4e2dc", 4, [[day(i) - 10, 176], [day(i) - 10, 566]]);
      words(c, name, day(i) + 8, 210, 34, "#8a8794", 600);
    });
    [["Copy", CORAL, 1, 3], ["Testing", SKY, 3, 2], ["Email", MUSTARD, 4, 2], ["Live", INK, 6, 1]].forEach(([name, colour, from, days], i) => {
      c.fillStyle = colour;
      c.beginPath();
      c.roundRect(day(from), 236 + i * 84, days * 180 - 20, 72, 20);
      c.fill();
      words(c, name, day(from) + 26, 287 + i * 84, 44, colour === INK ? PAPER : INK, 700);
    });
  }
  /** The top of your laptop: its keys, the holes for the speakers and the trackpad. */
  function keys(c, w, h) {
    c.fillStyle = "#cbc8c0";
    c.fillRect(0, 0, w, h);
    c.fillStyle = "#2b2734";
    c.beginPath();
    c.roundRect(150, 70, 1320, 500, 22);
    c.fill();
    const wide = { "⇥": 1.5, "⇪": 1.8, "⇧": 2.3, "⏎": 1.8, "⌫": 1.6, "⌘": 1.3 };
    ["` 1 2 3 4 5 6 7 8 9 0 - = ⌫", "⇥ Q W E R T Y U I O P [ ] \\", "⇪ A S D F G H J K L ; ' ⏎", "⇧ Z X C V B N M , . / ⇧", "fn ⌃ ⌥ ⌘ _ ⌘ ⌥ ◀ ▲ ▶"].forEach((text, i) => {
      const names = text.split(" "), of = (name) => (name === "_" ? 0 : wide[name] || 1), sum = names.reduce((all, name) => all + of(name), 0), space = 6.2;
      const unit = names.includes("_") ? 1296 / (sum + space) : 1296 / sum;
      let x = 162;
      for (const name of names) {
        const size = (of(name) || space) * unit;
        c.fillStyle = "#413b4e";
        c.beginPath();
        c.roundRect(x + 4, 86 + i * 94, size - 8, 84, 12);
        c.fill();
        c.textAlign = "center";
        if (/^[A-Z0-9]$/.test(name)) words(c, name, x + size / 2, 140 + i * 94, 34, "#d9d5e2", 600);
        c.textAlign = "left";
        x += size;
      }
    });
    c.fillStyle = "#a5a299";
    for (const left of [62, 1500]) for (let i = 0; i < 4; i++) for (let k = 0; k < 24; k++) {
      c.beginPath();
      c.arc(left + i * 20, 84 + k * 20.5, 4.5, 0, 7);
      c.fill();
    }
    c.fillStyle = "#bfbcb4";
    c.strokeStyle = "#a9a69d";
    c.lineWidth = 5;
    c.beginPath();
    c.roundRect(530, 625, 560, 370, 26);
    c.fill();
    c.stroke();
  }

  const talkers = [lecturer, seats[1], seats[2]];

  // --- the camera ------------------------------------------------------------------------------------------------------
  const seat = new Vector3(), middle = new Vector3(), facing = new Quaternion(), turn = new Quaternion(), out = new Vector3();
  scene.updateMatrixWorld(true);
  screen.getWorldQuaternion(facing);
  let view = { w: 1, h: 1, seat: { x: 0, drop: 0 }, close: { x: 0, y: 0, w: 1 } };

  return {
    scene, camera, display, picture: texture,
    /** The canvas. From your seat, where across it the laptop is, and how much lower (of the height) than its middle; and
        close up, the middle of the laptop's screen and how wide it is. */
    size(w, h, seat, close) {
      view = { w, h, seat, close };
      camera.aspect = w / h;
    },
    /** The room as it is at a moment: how far from class (0) to work (1), how near the laptop (0 to 1), which part of its
        screen fills the width it has close up (the middle and the width, of the whole), and how much people are moving. */
    show({ at, near, seconds, look, lively }) {
      fade.value = clamp((near - 0.25) / 0.45);
      for (const { what, a, b, late } of things) {
        const p = ease(clamp((at * 1.45 - late) / 1));
        what.position.set(mix(a[0], b[0], p), mix(a[1], b[1], p) + Math.sin(p * Math.PI) * 0.18 * (a[4] && b[4] ? 1 : 0), mix(a[2], b[2], p));
        what.rotation.y = mix(a[3], b[3], p);
        const s = mix(a[4], b[4], p);
        what.visible = s > 0.01 && fade.value < 1;
        what.scale.setScalar(Math.max(s, 0.001));
      }
      swap.value = ease(clamp((at - 0.35) / 0.3));
      const there = ease(clamp(at * 1.45)), speaking = Math.floor((seconds - 0.1) / 2.6) % 3;
      edge.value = [mix(4.5, 1.25, there), mix(-0.4, -4.4, there)];
      second.rotation.z = -Math.floor(seconds) * 0.10472;
      people.forEach(({ who, head, arms, eyes, mouth, n }) => {
        const talks = at < 0.5 ? who === lecturer : who === talkers[speaking];
        head.rotation.set(talks ? Math.sin(seconds * 7) * 0.05 : 0.06 + Math.sin(seconds * 0.5 + n) * 0.05, Math.sin(seconds * 0.4 + n * 2) * 0.16, 0);
        if (!eyes) return;
        eyes.scale.y = (seconds * 0.27 + n * 0.37) % 1 < 0.035 ? 0.12 : 1;
        mouth.scale.set(talks ? 0.8 : 1, talks ? mix(0.35, 0.5 + Math.abs(Math.sin(seconds * 9)) * 1.1, lively) : 0.35, 1);
        if (who === lecturer) arms[0].rotation.set(0, 0, -1.75 + Math.sin(seconds * 1.7) * 0.16); // at the board
        else arms.forEach((arm, i) => (arm.rotation.x = Math.max(0, Math.sin(seconds * 0.6 + n * 1.7)) * Math.sin(seconds * 11 + i * 2) * 0.045)); // typing, now and then
      });

      // From your seat, with wall above the laptop for the words, to in front of its screen, a little to one side.
      const narrow = clamp((1.25 - view.w / view.h) / 0.6), wide = 2 * Math.tan((camera.fov * Math.PI) / 360);
      camera.setViewOffset(view.w, view.h, view.w / 2 - mix(view.seat.x, view.close.x, near), view.h / 2 - mix(view.h * (0.5 + view.seat.drop), view.close.y, near), view.w, view.h);
      camera.up.set(0, 1, 0);
      seat.set(mix(-0.12, 0.05, at), mix(1.32, 1.42, at) + narrow * 0.12, mix(2.45, 2.75, at) + narrow * 0.7);
      camera.position.copy(seat);
      camera.lookAt(mix(0.1, 0.02, at), mix(0.42, 0.36, at), -1.2);
      turn.copy(camera.quaternion);
      screen.localToWorld(middle.set((look[0] - 0.5) * W, (0.5 - look[1]) * H, 0));
      out.set(-0.035, 0.01, 1).normalize().applyQuaternion(facing);
      camera.position.copy(middle).addScaledVector(out, (look[2] * W * view.h) / view.close.w / wide);
      camera.lookAt(middle);
      camera.position.lerp(seat, 1 - near);
      camera.quaternion.slerp(turn, 1 - near);
      camera.updateMatrixWorld();
    },
  };
}
