// The menu, the floor plan, the kitchens and the QR codes, and what the reports are called in a restaurant.

import "./icons.js";
import "./words.js";
import { codesPage } from "./codes.js";
import { data, hasDisplay, hasTables, refresh } from "./data.js";
import { live } from "./live.js";
import { menuPage } from "./menu.js";
import { placesPage } from "./places.js";
import { visitors } from "./visitors.js";

// It is made with React, and only loaded for whoever opens it.
const planPage = { name: "plan", title: "plan", needs: "restaurant.manage-tables", load: () => import("../../react/restaurant/plan.js").then(file => file.planPage) };

export function open(site) {
  data.site = site;
  return {
    refresh,
    ...visitors,

    // Only a table has a code.
    setup: [menuPage, ...(hasTables() ? [planPage] : []), placesPage, ...(hasTables() ? [codesPage] : [])],
    printing: { places: () => data.places.filter(p => p.isActive && (p.hasPrinter || !hasDisplay())).map(p => p.name), changes: ["restaurant.save-place"] },

    // Only a table has a code for guests to scan.
    partGuide: { places: { "restaurant.tables": "tables", "restaurant.display": "kitchen" }, needs: { selfordering: "restaurant.tables" } },

    // The report by dish says the same without the extras in the name. Nothing on this menu is counted in stock yet.
    hiddenReports: ["SalesByItem", "Stock"],
    insteadOf: { SalesByItem: "restaurant.sales-by-dish" },
    reportSubjects: {
      "restaurant.sales-by-table": "sales", "restaurant.sales-by-waiter": "sales", "restaurant.sales-by-dish": "items", "restaurant.profit-by-dish": "items",
      "restaurant.kitchen-times": "operations", "restaurant.cancelled-by-waiter": "operations",
    },
    profitReport: { name: "restaurant.profit-by-dish", needs: "restaurant.manage-costs" },
    activities: {
      items: ["restaurant.save-dish", "restaurant.save-extra", "restaurant.save-menu-group", "restaurant.save-costs"],
      orders: ["restaurant.finish-kitchen-ticket"],
      settings: ["restaurant.save-area", "restaurant.save-table", "restaurant.arrange-area", "restaurant.save-place", "selfordering.save-spot", "selfordering.replace-code", "selfordering.choose-acceptance"],
    },
    live,
  };
}
