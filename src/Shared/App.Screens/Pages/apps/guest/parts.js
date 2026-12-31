// Small parts of the pages for guests.

import { h } from "../../shared/dom.js";
import { t } from "./words.js";

export const stepper = (quantity, change, isLocked = false) => h("div", { class: "stepper", dir: "ltr" },
  h("button", { type: "button", "aria-label": t("less"), disabled: isLocked, onclick: () => change(-1) }, "−"),
  h("span", { class: "amount" }, quantity),
  h("button", { type: "button", "aria-label": t("more"), disabled: isLocked, onclick: () => change(1) }, "+"));


// Whoever reads from right to left goes back to the right.
export const back = guest => h("button", { type: "button", class: "quiet guest-back", onclick: guest.home },
  h("span", { "aria-hidden": "true" }, document.documentElement.dir === "rtl" ? "→ " : "← "), t("catalog"));

export const pieces = lines => {
  const count = lines.reduce((sum, l) => sum + l.line.quantity, 0);
  return count === 1 ? t("piece") : t("pieces", { count });
};

// Only loaded when it is about to be seen. A picture that is missing leaves no hole.
export const picture = (entry, name) => entry.pictureKey && h("img", { src: `/v1/pictures/${entry.pictureKey}`, alt: "", loading: "lazy", class: name, onerror: event => event.target.remove() });

// Directly above the buttons, whatever their number is, so that it covers none of them.
export const messages = h("div", { class: "guest-messages" });

export function say(text, kind = "good") {
  const mine = h("p", { class: `guest-message ${kind}`, role: "status" }, text);
  messages.replaceChildren(mine);
  setTimeout(() => mine.remove(), kind === "bad" ? 9000 : 5000);
}

export const timeText = time => {
  const date = new Date(time);
  return `${String(date.getHours()).padStart(2, "0")}:${String(date.getMinutes()).padStart(2, "0")}`;
};
