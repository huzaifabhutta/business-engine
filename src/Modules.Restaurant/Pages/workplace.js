// Taking orders at tables, for takeaway and by phone, and their payment.

import "./icons.js";
import "./words.js";
import { data, refresh } from "./data.js";
import { floorPage, othersPage } from "./floor.js";
import { orderPage } from "./order.js";
import { payPage } from "./pay.js";
import { visitors } from "./visitors.js";

export function workplace(site) {
  data.site = site;
  return {
    refresh,
    home: "tables",
    pages: [floorPage, othersPage, orderPage, payPage],
    ...visitors,
  };
}
