// The kitchen and the bar.

import "./icons.js";
import "./words.js";
import { data, refresh, refreshKitchen } from "./data.js";
import { kitchenPage } from "./kitchen.js";
import { visitors } from "./visitors.js";

export function open(site) {
  data.site = site;

  // A display may only read what has to be prepared, and nobody stands there who could answer a guest.
  return site.isDisplay ? { refresh: refreshKitchen, pages: [kitchenPage] } : { refresh, pages: [kitchenPage], ...visitors };
}
