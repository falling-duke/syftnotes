// Every page works without this. It draws a line under the header once the page scrolls, marks the download for the
// computer you're on, and starts the home page's room (scene.js).
(function () {
  var root = document.documentElement;
  var head = document.querySelector(".site-head");
  if (head) {
    var onScroll = function () { head.classList.toggle("scrolled", window.scrollY > 8); };
    window.addEventListener("scroll", onScroll, { passive: true });
    onScroll();
  }

  // The room is in class or at work: everything in the story that says which has data-says. The switch picks one.
  var story = document.querySelector("[data-story]");
  if (story) {
    var scene = null, choices = story.querySelectorAll("[data-to]");
    var turn = function (toWork) {
      story.dataset.place = toWork ? "work" : "class";
      story.querySelectorAll("[data-says]").forEach(function (el) { el.hidden = el.dataset.says !== story.dataset.place; });
      choices.forEach(function (b) { b.setAttribute("aria-pressed", String(b.dataset.to === story.dataset.place)); });
      if (scene) scene.place(toWork);
    };
    choices.forEach(function (b) { b.addEventListener("click", function () { turn(b.dataset.to === "work"); }); });
    story.querySelector("[data-switch]").hidden = false;
    var linked = document.getElementById(location.hash.slice(1));
    turn(!!linked && !!linked.closest("[data-says='work']")); // a link to one thing opens in its own room

    // The scene comes after everything else, and not at all for someone saving data or a computer that can't draw 3D
    // quickly. Whatever goes wrong, taking "moves" off leaves the still page.
    var still = function () { scene = null; root.classList.remove("moves"); };
    var draws = function () {
      var gl = document.createElement("canvas").getContext("webgl2", { failIfMajorPerformanceCaveat: true });
      var lose = gl && gl.getExtension("WEBGL_lose_context");
      if (lose) lose.loseContext();
      return !!gl;
    };
    var saving = navigator.connection && navigator.connection.saveData;
    if (saving || (root.classList.contains("moves") && !draws())) still();
    var load = function () {
      if (!saving) story.querySelectorAll(".room").forEach(function (picture) { picture.loading = "eager"; }); // the other room, ready for the switch
      if (!root.classList.contains("moves")) return;
      import("./scene.js?v=4").then(function (s) { return s.start(story, { failed: still, turn: turn }); }).then(function (s) { scene = s; }).catch(still);
    };
    if (document.readyState === "complete") load(); else window.addEventListener("load", load);
  }

  var ua = navigator.userAgent || "";
  var platform = (navigator.userAgentData && navigator.userAgentData.platform) || navigator.platform || "";
  var mobile = /iPhone|iPad|iPod|Android/i.test(ua) || (/Mac/.test(platform) && navigator.maxTouchPoints > 1);
  var os = mobile ? null : /Mac/i.test(platform) ? "mac" : /Win/i.test(platform) ? "windows" : /Linux|X11/i.test(platform + " " + ua) ? "linux" : null;
  var hero = document.querySelector("[data-hero-downloads]");
  var next = document.querySelector("[data-next]");
  // It doesn't run on a phone, so a phone gets the link to send over instead of files it can't open.
  if (mobile && hero && next) {
    hero.querySelectorAll(".btn").forEach(function (b) { b.hidden = true; });
    next.textContent = "Syft Notes runs on your laptop. Open syftnotes.com there to download it.";
    next.hidden = false;
    var send = hero.querySelector("[data-send]");
    send.hidden = !navigator.share;
    send.addEventListener("click", function () { navigator.share({ title: "Syft Notes", url: "https://syftnotes.com/" }).catch(function () {}); });
  }
  if (!os) return;
  document.querySelectorAll("[data-for-os='" + os + "']").forEach(function (el) { el.classList.add("here"); });
  // In the hero there is one big button, for this computer (the Mac and Windows files serve every chip; Linux has one per
  // processor, and an ARM computer says aarch64 or arm). The others are a small line away. A click says what's next.
  if (!hero || !next) return;
  var mine = hero.querySelector("[data-os='" + os + "']");
  if (os === "linux") mine.href = "https://github.com/falling-duke/syftnotes/releases/latest/download/SyftNotes-linux-" + (/aarch64|arm/i.test(platform + " " + ua) ? "arm64" : "x64") + ".AppImage";
  hero.querySelectorAll(".btn").forEach(function (b) { b.hidden = b !== mine; });
  mine.classList.remove("btn-quiet");
  mine.classList.add("btn-primary");
  var other = document.querySelector("[data-other-downloads]");
  other.querySelector("[data-other='" + os + "']").hidden = true;
  other.hidden = false;
  var then = {
    dmg: "Downloading. When it's done, open Syft-Notes.dmg, drag Syft Notes onto Applications and open it.",
    exe: "Downloading. When it's done, run SyftNotes-win-x64-Setup.exe and Syft Notes opens by itself. If Windows says it protected your PC, click More info, then Run anyway.",
    AppImage: "Downloading. When it's done, allow the file to run (in its Properties) and open it. Syft Notes adds itself to your applications menu."
  };
  document.querySelectorAll("a[href*='/releases/latest/download/']").forEach(function (a) {
    a.addEventListener("click", function () {
      var says = a.closest("section").querySelector("[data-next]");
      says.textContent = then[a.href.split(".").pop()];
      says.hidden = false;
    });
  });
})();
