// The kitchen and the bar.

import "./icons.js";
import "./words.js";
import { may } from "../../shared/api.js";
import { data, refresh } from "./data.js";
import { kitchenPage } from "./kitchen.js";
import { visitors } from "./visitors.js";

export function open(site) {
  data.site = site;

  // Some only see what has to be prepared, and could not answer a guest. Nobody is signed in on a display.
  return { refresh, pages: [kitchenPage], ...may("orders.take") ? visitors : {} };
}
