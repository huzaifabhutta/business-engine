import "./words.js";
import { data, refresh } from "./data.js";
import { floorPage, othersPage } from "./floor.js";
import { kitchenPage } from "./kitchen.js";
import { menuPage } from "./menu.js";
import { orderPage } from "./order.js";
import { planPage } from "./plan.js";

export function restaurant(site) {
  data.site = site;
  return { refresh, pages: [floorPage, othersPage, kitchenPage, orderPage, menuPage, planPage] };
}
