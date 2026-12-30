// Leads a person through trusting the main computer. Nothing here is encrypted yet, so this page never asks for anything.

import { h, show } from "../../shared/dom.js";
import { other, speak, spoken, t } from "./words.js";

const LookEvery = 3_000;

const steps = {
  android: ["android.get", "android.find", "android.install"],
  apple: ["apple.get", "apple.install", "apple.trust"],
  windows: ["windows.get", "windows.store", "windows.finish"],
};

const app = document.getElementById("app");
const state = h("p", { class: "offer-state", role: "status" });
let kind = guess();
let offer = null;
let isLooking = false;

// An iPad says that it is a Mac, but no Mac can be touched.
function guess() {
  if (/iPad|iPhone/.test(navigator.userAgent) || (/Macintosh/.test(navigator.userAgent) && navigator.maxTouchPoints > 0)) return "apple";
  return /Windows/.test(navigator.userAgent) ? "windows" : "android";
}

// The words between two | are those of the device itself.
const marked = text => text.split("|").map((part, i) => i % 2 ? h("strong", { dir: "ltr", lang: "en", class: part.includes("›") ? "path" : part.includes(" ") ? null : "whole" }, part) : part);

function draw() {
  document.title = t("title");
  const [first, ...more] = steps[kind];
  show(app, h("main", { class: "page" }, h("div", { class: "offer" },
    h("div", { class: "offer-head" }, h("h1", {}, t("title")),
      h("button", { type: "button", class: "quiet", lang: other(), onclick: () => { speak(other()); draw(); } }, t("language"))),
    h("p", {}, t("explain")),
    h("div", { class: "offer-kinds", role: "group", "aria-label": t("kind") }, Object.keys(steps).map(k =>
      h("button", { type: "button", "aria-pressed": String(k === kind), onclick: () => { kind = k; draw(); } }, t(`kind.${k}`)))),
    h("ol", { class: "steps" },
      h("li", {}, t("compare"), h("div", { class: "offer-code", dir: "ltr" }, offer.fingerprint)),
      h("li", {}, marked(t(first)), h("a", { href: "/main-computer.crt" }, t("get"))),
      more.map(step => h("li", {}, marked(t(step, offer)))),
      h("li", {}, t("return"))),
    state,
    h("p", { class: "hint" }, t("stuck")),
    kind === "android" && h("p", { class: "hint" }, t("android.note")))));
  tell("not-yet");
}

// Read out only when it changes.
function tell(key) {
  if (state.textContent !== t(key)) state.textContent = t(key);
}

async function look() {
  if (isLooking) return;
  isLooking = true;
  try {
    // The address and the code can be new, for example after the main computer was replaced.
    const answer = await fetch("/screens/offer.json", { cache: "no-store" });
    if (!answer.ok) throw new Error(`${answer.status}`);
    const now = await answer.json();
    if (now.fingerprint !== offer?.fingerprint) { offer = now; draw(); }
    offer = now;
    tell("not-yet");
    if (await isTrusted()) location.replace(offer.address);
  } catch {
    if (!offer) show(app, h("main", { class: "page" }, h("div", { class: "offer" }, state)));
    tell("no-connection");
  } finally {
    isLooking = false;
  }
}

// The browser does not tell why it fails, but it only succeeds once the certificate is trusted.
const isTrusted = () => fetch(`${offer.address}/v1/health`, { mode: "no-cors", cache: "no-store" }).then(() => true, () => false);

speak(spoken());
look();
setInterval(look, LookEvery);
document.addEventListener("visibilitychange", () => { if (!document.hidden) look(); });
