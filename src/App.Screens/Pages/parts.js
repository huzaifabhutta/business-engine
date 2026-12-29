// Small parts that several pages use.

import { h } from "./dom.js";
import { t } from "./words.js";

export function stepper(amount, less, more) {
  return h("div", { class: "stepper", dir: "ltr" },
    h("button", { type: "button", "aria-label": t("less"), onclick: less }, "−"), amount,
    h("button", { type: "button", "aria-label": t("more"), onclick: more }, "+"));
}

// The first letter in a circle. The colour is always the same for a name, so that people find themselves sooner. It means nothing else.
export function avatar(name) {
  const [letter] = name.trim();
  const colour = [...name].reduce((sum, one) => sum + one.codePointAt(0), 0) % 6;
  return h("span", { class: `avatar colour-${colour}`, "aria-hidden": "true" }, letter?.toUpperCase());
}

// Digits and order are the same in both languages, because people compare them with other papers.
export function dateAndTime(time) {
  const date = new Date(time);
  const two = number => String(number).padStart(2, "0");
  return `${two(date.getDate())}-${two(date.getMonth() + 1)}-${date.getFullYear()} ${two(date.getHours())}:${two(date.getMinutes())}`;
}

// From 2026-12-28, as the engine writes it.
export const dayText = day => day.split("-").reverse().join("-");

export function addDays(day, count) {
  const date = new Date(`${day}T00:00:00Z`);
  date.setUTCDate(date.getUTCDate() + count);
  return date.toISOString().slice(0, 10);
}
