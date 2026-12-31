// How many dishes cannot be ordered at the moment, and the way to the list of them.

import { h } from "../../shared/dom.js";
import { t } from "../../shared/words.js";
import { data, isShown, isSoldOut } from "./data.js";

export function soldOutWords() {
  const count = data.dishes.filter(isShown).filter(d => d.sizes.some(s => isSoldOut(d, s))).length;
  return count ? `${t("availability")} · ${count}` : t("availability");
}

/** The list is made with React, and only loaded for whoever opens it. */
export const openSoldOut = () => import("../../react/restaurant/availability.js").then(file => file.openAvailability());

export const soldOutButton = () => h("button", { type: "button", onclick: openSoldOut }, soldOutWords());
