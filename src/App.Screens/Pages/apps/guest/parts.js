// Small parts of the pages for guests.

import { h } from "../../shared/dom.js";
import { t } from "./words.js";

export const stepper = (quantity, change, isLocked = false) => h("div", { class: "stepper", dir: "ltr" },
  h("button", { type: "button", "aria-label": t("less"), disabled: isLocked, onclick: () => change(-1) }, "−"),
  h("span", { class: "amount" }, quantity),
  h("button", { type: "button", "aria-label": t("more"), disabled: isLocked, onclick: () => change(1) }, "+"));


let place = null;

// Shown over an open sheet too, also in browsers that know no newer way than to stand inside of it.
export function say(text, kind = "good") {
  place?.remove();
  const mine = h("div", { class: `guest-message ${kind}`, role: "status" }, text);
  place = mine;
  (document.querySelector("dialog[open]") ?? document.body).append(mine);
  setTimeout(() => mine.remove(), kind === "bad" ? 9000 : 5000);
}

export const timeText = time => {
  const date = new Date(time);
  return `${String(date.getHours()).padStart(2, "0")}:${String(date.getMinutes()).padStart(2, "0")}`;
};
