// The kitchen and the bar.

import "./icons.js";
import "./words.js";
import { may } from "../../shared/api.js";
import { data, refresh } from "./data.js";
import { visitors } from "./visitors.js";

const kitchenPage = { name: "kitchen", title: "kitchen", isAlone: true, load: () => import("../../react/restaurant/kitchen.js").then(file => file.page) };

export function open(site) {
  data.site = site;

  // Some only see what has to be prepared, and could not answer a guest. Nobody is signed in on a display.
  return { refresh, pages: [kitchenPage], ...may("orders.take") ? visitors : {} };
}
