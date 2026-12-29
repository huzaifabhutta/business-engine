import "./words.js";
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
    setup: [menuPage, planPage],
    printing: () => data.places.filter(p => p.isActive && p.hasPrinter).map(p => p.name),

    // The report by dish says the same without the extras in the name. Nothing on this menu is counted in stock yet.
    hiddenReports: ["SalesByItem", "Stock"],
  };
}
