import "./words.js";
import { t } from "../../shared/words.js";
import { codesPage } from "./codes.js";
import { data, refresh } from "./data.js";
import { floorPage, othersPage } from "./floor.js";
import { kitchenPage } from "./kitchen.js";
import { menuPage } from "./menu.js";
import { orderPage } from "./order.js";
import { payPage } from "./pay.js";
import { planPage } from "./plan.js";

export function restaurant(site) {
  data.site = site;
  return {
    refresh,
    home: "tables",
    pages: [floorPage, othersPage, kitchenPage, orderPage, payPage],
    setup: [menuPage, planPage, codesPage],

    // Where an order from a phone comes from, as the staff call it.
    placeOf({ attributes }) {
      const table = data.tables.find(one => one.tableId === attributes?.table);
      return table ? t("table", { name: table.name }) : null;
    },

    printing: () => data.places.filter(p => p.isActive && p.hasPrinter).map(p => p.name),

    // The report by dish says the same without the extras in the name. Nothing on this menu is counted in stock yet.
    hiddenReports: ["SalesByItem", "Stock"],
    insteadOf: { SalesByItem: "restaurant.sales-by-dish" },
  };
}
