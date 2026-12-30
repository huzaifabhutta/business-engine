// The menu, the floor plan and the QR codes, and what the reports are called in a restaurant.

import "./icons.js";
import "./words.js";
import { codesPage } from "./codes.js";
import { data, refresh } from "./data.js";
import { menuPage } from "./menu.js";
import { planPage } from "./plan.js";
import { visitors } from "./visitors.js";

export function open(site) {
  data.site = site;
  return {
    refresh,
    ...visitors,
    setup: [menuPage, planPage, codesPage],
    printing: { places: () => data.places.filter(p => p.isActive && p.hasPrinter).map(p => p.name), changes: ["restaurant.save-place"] },

    // The report by dish says the same without the extras in the name. Nothing on this menu is counted in stock yet.
    hiddenReports: ["SalesByItem", "Stock"],
    insteadOf: { SalesByItem: "restaurant.sales-by-dish" },
  };
}
