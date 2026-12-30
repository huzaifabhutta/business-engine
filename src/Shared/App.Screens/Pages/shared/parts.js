// Small parts that several pages use.

import { h } from "./dom.js";
import { t } from "./words.js";

export function stepper(amount, less, more) {
  return h("div", { class: "stepper", dir: "ltr" },
    h("button", { type: "button", "aria-label": t("less"), onclick: less }, "−"), amount,
    h("button", { type: "button", "aria-label": t("more"), onclick: more }, "+"));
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

// The name in the other language stands below. Whoever reads Urdu sees the Urdu one first.
export function names(name, second) {
  if (!second) return h("bdi", {}, name);
  const other = h("bdi", { lang: /[\u0600-\u06ff]/.test(second) ? "ur" : null, dir: "auto" }, second);
  const both = document.documentElement.lang === "ur" ? [other, h("bdi", {}, name)] : [h("bdi", {}, name), other];
  both[1].className = "other-name";
  return h("span", { class: "names" }, both);
}

export const secondNameOf = item => item?.attributes?.["second-name"] ?? null;

/** The class for the colour of a group, or nothing. */
export const colorOf = color => color ? ` color color-${color.toLowerCase()}` : "";
