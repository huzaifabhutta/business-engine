// Small parts that several pages use.

import { h } from "./dom.js";
import { t } from "./words.js";

export function stepper(amount, less, more) {
  return h("div", { class: "stepper", dir: "ltr" },
    h("button", { type: "button", "aria-label": t("less"), onclick: less }, "−"), amount,
    h("button", { type: "button", "aria-label": t("more"), onclick: more }, "+"));
}
