// Taking orders at tables, for takeaway and by phone, and their payment.

import "./icons.js";
import "./words.js";
import { data, findOrder, hasTables, refresh, start } from "./data.js";
import { attributesOf, findDraft } from "./draft.js";
import { visitors } from "./visitors.js";

// They are made with React. What they need is read once a page is opened.
const floor = () => import("../../react/restaurant/floor.js");
const till = () => import("../../react/restaurant/till.js");
const page = (name, more) => ({ name, ...more, load: () => till().then(file => file.pages[name]) });
const floorPage = { name: "tables", title: "tables", load: () => floor().then(file => file.floorPage) };
const joinPage = { name: "join", tabOf: () => "tables", load: () => floor().then(file => file.joinPage) };

// The page that shows an order among others. Without tables, a new one is a page of its own.
const listOf = attributes => hasTables() && attributes?.table ? "tables" : "others";
const orderPage = page("order", { tabOf([orderId]) {
  const draft = findDraft(orderId);
  return !draft || (!hasTables() && draft.isNew) ? start() : listOf(attributesOf(draft));
} });
const payPage = page("pay", { tabOf: ([orderId]) => listOf(findOrder(orderId)?.content.attributes) });

export function workplace(site) {
  data.site = site;
  return {
    refresh,
    home: start(),
    payAt: orderId => `#/pay/${orderId}`,
    pages: [...(hasTables() ? [floorPage, joinPage, page("others", { title: "others" })] : [page("new", { title: "new-order" }), page("others", { title: "open-orders" })]), orderPage, payPage],
    ...visitors,
  };
}
