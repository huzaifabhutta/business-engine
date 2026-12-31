// The menu, the floor plan, the kitchens and the QR codes, and what the reports are called in a restaurant.

import "./icons.js";
import "./words.js";
import { data, hasDisplay, hasTables, refresh } from "./data.js";
import { live } from "./live.js";
import { visitors } from "./visitors.js";

// They are made with React, and only loaded for whoever opens them.
const menuPage = { name: "menu", title: "menu", needs: "items.manage", load: () => import("../../react/restaurant/menu.js").then(file => file.menuPage) };
const planPage = { name: "plan", title: "plan", needs: "restaurant.manage-tables", load: () => import("../../react/restaurant/plan.js").then(file => file.planPage) };
const placesPage = { name: "places", title: "places", needs: "restaurant.manage-tables", load: () => import("../../react/restaurant/places.js").then(file => file.placesPage) };

// Rarely needed, so it is behind a button of the floor plan and not in the navigation. While its module is off, nobody has its own permission. The page still has to say how to switch it on.
const codesPage = site => ({
  name: "codes", tabOf: () => "plan", needs: site.modules.includes("selfordering") ? "selfordering.manage-codes" : "restaurant.manage-tables",
  load: () => import("../../react/restaurant/codes.js").then(file => file.codesPage),
});

export function open(site) {
  data.site = site;
  return {
    refresh,
    ...visitors,

    // Only a table has a code.
    setup: [menuPage, ...(hasTables() ? [planPage] : []), placesPage, ...(hasTables() ? [codesPage(site)] : [])],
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
    profitReport: { name: "restaurant.profit-by-dish", needs: "restaurant.manage-costs", page: "menu", unsold: "restaurant.dish-hardly-sold" },
    activities: {
      items: ["restaurant.import-menu", "restaurant.save-dish", "restaurant.save-extra", "restaurant.save-menu-group", "restaurant.save-costs"],
      orders: ["restaurant.finish-kitchen-ticket", "restaurant.serve-tickets", "restaurant.free-table"],
      settings: ["restaurant.save-area", "restaurant.save-table", "restaurant.arrange-area", "restaurant.save-place", "selfordering.save-spot", "selfordering.replace-code", "selfordering.choose-acceptance"],
    },
    live,
  };
}
