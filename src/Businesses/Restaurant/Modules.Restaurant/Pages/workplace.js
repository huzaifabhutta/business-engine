// Taking orders at tables, for takeaway and by phone, and their payment.

import "./icons.js";
import "./words.js";
import { data, refresh } from "./data.js";
import { othersPage } from "./floor.js";
import { orderPage } from "./order.js";
import { payPage } from "./pay.js";
import { visitors } from "./visitors.js";

// It is made with React. What it needs is read once the page is opened.
const floorPage = { name: "tables", title: "tables", load: () => import("../../react/restaurant/floor.js").then(file => file.floorPage) };

export function workplace(site) {
  data.site = site;
  return {
    refresh,
    home: "tables",
    pages: [floorPage, othersPage, orderPage, payPage],
    ...visitors,
  };
}
