// Taking orders at tables, for takeaway and by phone, and their payment.

import "./icons.js";
import "./words.js";
import { data, hasTables, refresh, start } from "./data.js";
import { newOrderPage, othersPage } from "./floor.js";
import { orderPage } from "./order.js";
import { payPage } from "./pay.js";
import { visitors } from "./visitors.js";

// It is made with React. What it needs is read once the page is opened.
const floor = () => import("../../react/restaurant/floor.js");
const floorPage = { name: "tables", title: "tables", load: () => floor().then(file => file.floorPage) };
const joinPage = { name: "join", tabOf: () => "tables", load: () => floor().then(file => file.joinPage) };

export function workplace(site) {
  data.site = site;
  return {
    refresh,
    home: start(),
    payAt: orderId => `#/pay/${orderId}`,
    pages: [...(hasTables() ? [floorPage, joinPage, othersPage] : [newOrderPage, { ...othersPage, title: "open-orders" }]), orderPage, payPage],
    ...visitors,
  };
}
