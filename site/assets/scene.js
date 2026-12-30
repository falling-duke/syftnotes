// The home page's room, drawn with three.js (assets/three, served from this site). You're in a lecture, or in a meeting
// at work, with the app open on your laptop (room.js). It all stays where it is and the page's scrolling moves it on: you
// lean in, the room fades until there's only the laptop, and then it goes through what the app does, one thing at a time,
// the words and the laptop's screen changing together. What's on the screen are the app's own pictures.
// site.js loads this once the page has. If it can't run it throws, or calls back, and the page is the still one.
import { WebGLRenderer } from "./three/three.module.min.js";
import { makeRoom } from "./room.js?v=5";

const DROP = 0.12;                  // from your seat, how much lower the laptop is than the middle, so there's wall behind the words
const LEAN = 0.8;                   // how much of a screen you scroll to lean in, where the words stay put
const EASE = 130;                   // how soon everything catches up with the scrolling (ms), so a mouse wheel's steps don't show
const SETTLE = 160;                 // how long after the scrolling stops it finishes a change it was in the middle of
const TURN = 1100, WRITE = 1900;    // changing rooms, and each line the laptop writes down in the opening
const REST = 3500, SLOW = 1400;     // people move for this long after you do something, and slow down for this long

const clamp = (x) => Math.min(1, Math.max(0, x));
const ease = (x) => x * x * (3 - 2 * x);
const mix = (a, b, p) => a + (b - a) * p;
const follow = (value, to, gone) => (Math.abs(to - value) < 0.0005 ? to : value + (to - value) * (1 - Math.exp(-gone / EASE)));

/**
 * Starts it in the story. `failed` puts the page back to the still one; `turn` asks the page to change rooms, which
 * comes back here through the `place` this returns.
 */
export async function start(story, { failed, turn }) {
  const root = document.documentElement, find = (what) => story.querySelector(what);
  const stage = find(".scene"), opening = find(".opening"), tour = find(".tour"), panel = find(".tour-in");
  // What it does in each room, in order: the pictures (the first has a few, as the words get written down), and the part
  // of them that a phone shows.
  const lists = ["class", "work"].map((place) => [...tour.querySelectorAll(`[data-says="${place}"] li`)].map((li) => ({
    li, shots: li.dataset.shots.split(" "), look: li.dataset.look.split(" ").map((n) => n / 100),
  })));

  // A computer that would draw this without its graphics gets the still page.
  const renderer = new WebGLRenderer({ alpha: true, antialias: true, powerPreference: "low-power", failIfMajorPerformanceCaveat: true });
  const canvas = renderer.domElement;
  canvas.setAttribute("aria-hidden", "true");
  await document.fonts.load('700 20px "Atkinson Hyperlegible Next"'); // for the board
  const room = makeRoom({ page: getComputedStyle(root).getPropertyValue("--page").trim() }), display = room.display;

  const side = matchMedia("(min-width: 861px) and (min-aspect-ratio: 11/10)"); // the words beside the laptop, not under it
  let work = story.dataset.place === "work" ? 1 : 0, at = work, near = 0, step = 0, written = 0;
  let top = 0, lean = 1, range = 1, onScreen = true, seconds = 3.4, stirred = performance.now(), scrolled = 0;
  let asked = 0, before = 0, drawn = 0, slow = 0, frames = 0, ratio = Math.min(2, window.devicePixelRatio || 1);

  // --- the laptop's screen ---------------------------------------------------------------------------------------------
  const pictures = new Map();
  function picture(name) {
    if (!pictures.has(name)) {
      const one = {}, img = new Image();
      pictures.set(name, one);
      img.src = name;
      one.ready = img.decode().then(() => {
        one.picture = room.picture(img);
        renderer.initTexture(one.picture);
        again();
      }, () => {});
    }
    return pictures.get(name);
  }
  /** This room's pictures, and the first of the other's, ready for the switch. */
  const gather = () => [...lists[work].flatMap(({ shots }) => shots), lists[1 - work][0].shots[0]].forEach(picture);
  function screen() {
    const list = lists[at < 0.5 ? 0 : 1], i = Math.min(Math.floor(step), list.length - 1), { shots } = list[i], last = shots.length - 1;
    const line = Math.min(Math.floor(written), last), next = step > i ? list[i + 1].shots[0] : shots[Math.min(line + 1, last)];
    const one = picture(shots[line]).picture, two = picture(next).picture;
    if (one) display.uOne.value = one;
    display.uTwo.value = two || display.uOne.value;
    // To the next thing as the page scrolls, or to the next line it writes down.
    display.uSwap.value = step > i ? ease(step - i) : ease(clamp((written - line - 0.88) / 0.12));
    display.uBlank.value = ease(1 - Math.abs(2 * at - 1));
  }

  // --- where everything is ---------------------------------------------------------------------------------------------
  function size() {
    const box = stage.getBoundingClientRect(), W = box.width, H = box.height;
    renderer.setPixelRatio(ratio);
    renderer.setSize(W, H, false);
    if (side.matches) {
      const inner = opening.parentElement.getBoundingClientRect(), left = lists[work][0].li.getBoundingClientRect().right - box.left, right = inner.right - box.left;
      room.size(W, H, { x: W / 2 + inner.width * 0.26, drop: DROP }, { x: mix(left, right, 0.52), y: H * 0.385, w: Math.min((right - left) * 0.82, H * 0.76) });
      top = story.getBoundingClientRect().top + scrollY - parseFloat(getComputedStyle(stage).top);
      lean = H * LEAN;
      range = story.offsetHeight - H - lean;
    } else {
      room.size(W, H, { x: W * 0.45, drop: 0 }, { x: W / 2, y: H * 0.46, w: W });
      top = 0;
      lean = tour.getBoundingClientRect().top + scrollY - parseFloat(getComputedStyle(panel).top);
      range = tour.offsetHeight - panel.offsetHeight;
    }
    before = 0;
  }
  /** Where the page is scrolled to: how near the laptop, and which thing (2.5 is half way from the third to the fourth).
      Each thing holds still for most of its share of the page. */
  function read(now) {
    const many = lists[work].length, y = scrollY - top, x = clamp((y - lean) / range) * many - 0.5, i = Math.floor(x);
    const thing = Math.min(many - 1, Math.max(0, i + ease(clamp((x - i - 0.3) / 0.4))));
    return [ease(clamp(y / (lean * 0.94))), now - scrolled > SETTLE ? Math.round(thing) : thing];
  }
  function draw(lively) {
    const list = lists[work], i = Math.min(Math.floor(step), list.length - 1), next = list[Math.min(i + 1, list.length - 1)].look;
    const look = side.matches ? [0.5, 0.5, 1] : list[i].look.map((v, k) => mix(v, next[k], ease(step - i)));
    screen();
    room.show({ at, near, seconds, look, lively });
    renderer.render(room.scene, room.camera);
    // The words. Beside the laptop, the opening's give way to the first thing's, and each thing's to the next one's.
    const arrived = side.matches ? clamp((near - 0.72) / 0.28) : 1, there = clamp(1 - 2 * Math.abs(work - at));
    list.forEach(({ li }, k) => {
      const off = k - step;
      li.style.opacity = clamp(1 - 2.3 * Math.abs(off)) * arrived * there;
      li.style.transform = side.matches ? `translateY(${off * 3}rem)` : "";
    });
    cells.style.opacity = arrived;
    cells.inert = !arrived;
    [...cells.children].forEach((cell, k) => cell.setAttribute("aria-current", k === Math.round(step)));
    opening.style.opacity = side.matches ? clamp(1 - near * 2.6) : "";
    opening.style.transform = side.matches ? `translateY(${near * -4}rem)` : "";
    opening.inert = side.matches && near > 0.35;
  }
  function frame(now) {
    asked = 0;
    const gone = before ? Math.min(60, now - before) : 16, [toNear, toStep] = read(now), last = lists[work][0].shots.length - 1;
    const lively = near < 1 ? clamp((REST + SLOW - (now - stirred)) / SLOW) : 0, writing = near < 1 && at === work && written < last;
    const moving = near !== toNear || step !== toStep || at !== work || now - scrolled < SETTLE + 40;
    // While only the people move, every other frame will do.
    if (!moving && now - drawn < 30) return again();
    if (moving && before && now - before < 250) pace(now - before);
    before = drawn = now;
    near = follow(near, toNear, gone);
    step = follow(step, toStep, gone);
    if (at !== work) {
      const was = at < 0.5;
      at = work > at ? Math.min(work, at + gone / TURN) : Math.max(work, at - gone / TURN);
      if (was !== at < 0.5) written = 0;
    } else if (writing) written = Math.min(last, written + gone / WRITE);
    seconds += (gone / 1000) * lively;
    draw(lively);
    if (moving || lively || writing) again(); // nothing is drawn while nothing moves
    else before = 0;
  }
  function again() { if (!asked && onScreen && !document.hidden) asked = requestAnimationFrame(frame); }
  function stir() { stirred = performance.now(); again(); }
  function stop() { cancelAnimationFrame(asked); asked = before = 0; }

  /** If it can't keep up, it's drawn with fewer pixels, and if that doesn't do it, not at all. (30 a second is what a
      phone saving its battery allows, so that's keeping up.) */
  function pace(ms) {
    slow += ms;
    if (++frames < 45) return;
    const mean = slow / frames;
    slow = frames = 0;
    if (mean < 40) return;
    if (ratio > 1) { ratio = 1; size(); } else if (mean > 60) end();
  }

  // --- going to one ----------------------------------------------------------------------------------------------------
  // A cell for each thing, under the words: where you are, and a way to any of them.
  const cells = document.createElement("div");
  cells.className = "cells";
  function go(i, behavior) {
    scrollTo({ top: top + lean + ((i + 0.5) / lists[work].length) * range, behavior });
    stir();
  }
  function count() {
    cells.replaceChildren(...lists[work].map(({ li }, i) => {
      const cell = document.createElement("a");
      cell.href = `#${li.id}`;
      cell.setAttribute("aria-label", li.querySelector("h3").textContent);
      cell.addEventListener("click", (event) => { event.preventDefault(); go(i, "smooth"); });
      return cell;
    }));
  }
  /** A link to one thing, in whichever room it's in. */
  const linked = () => lists.forEach((list, place) => {
    const i = list.findIndex(({ li }) => `#${li.id}` === location.hash);
    if (i < 0) return;
    if (place !== work) turn(place === 1);
    go(i, "instant");
  });

  const less = matchMedia("(prefers-reduced-motion: reduce)");
  const listeners = new AbortController(), listen = (what, name, does) => what.addEventListener(name, does, { signal: listeners.signal, passive: true });
  const seen = new IntersectionObserver(([entry]) => {
    onScreen = entry.isIntersecting;
    if (onScreen) stir(); else stop();
  });
  const sized = new ResizeObserver(() => { size(); if (onScreen) { draw(0); again(); } });

  function end() {
    stop();
    onScreen = false;
    seen.disconnect();
    sized.disconnect();
    listeners.abort();
    canvas.remove();
    cells.remove();
    renderer.dispose();
    opening.inert = false;
    [opening, ...lists.flat().map(({ li }) => li)].forEach((el) => el.removeAttribute("style"));
    root.classList.remove("playing");
    failed();
  }

  const first = picture(lists[work][0].shots[0]);
  await first.ready;
  if (!first.picture) throw new Error("no picture for the laptop");
  count();
  panel.append(cells);
  size();
  [near, step] = read(performance.now());
  draw(0);
  if (renderer.getContext().getError() || renderer.getContext().isContextLost()) { end(); return null; }
  stage.append(canvas);
  root.classList.add("playing");
  gather();
  seen.observe(stage);
  sized.observe(stage);
  listen(window, "scroll", () => { scrolled = performance.now(); stir(); });
  listen(document, "visibilitychange", () => (document.hidden ? stop() : stir()));
  listen(canvas, "webglcontextlost", end);
  listen(less, "change", () => less.matches && end());
  listen(window, "hashchange", linked);
  linked();
  stir();
  return {
    /** Changes rooms. */
    place(toWork) {
      work = toWork ? 1 : 0;
      gather();
      count();
      stir();
    },
  };
}
