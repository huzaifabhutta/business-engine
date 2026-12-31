// Whoever serves guests without a counter: with a tablet the same pages as at the till, and on a phone pages for one hand.

import { may } from "../../shared/api.js";
import { data, hasTables } from "./data.js";
import { workplace } from "./workplace.js";

// The screen and not the window, so that nothing changes when somebody turns the phone.
const LargestPhone = 600;
const isPhone = () => Math.min(screen.width, screen.height) < LargestPhone;

const waiter = () => import("../../react/restaurant/waiter.js");
const page = (name, more) => ({ name, ...more, load: () => waiter().then(file => file.pages[name]) });

export function open(site) {
  const work = workplace(site);
  if (!isPhone()) return work;
  const tab = () => hasTables() ? "tables" : "others";
  const mine = [
    page("order", { tabOf: tab }), page("choose", { tabOf: tab }), page("review", { tabOf: tab }), page("pay", { tabOf: tab }),
    ...(hasTables() ? [page("tables", { title: "tables" })] : []),
    ...(data.site.parts.includes("collecting") ? [page("held", { title: "held", needs: "payments.collect" })] : []),
  ];
  const others = work.pages.filter(one => !mine.some(two => two.name === one.name)).map(one => one.name === "join" ? { ...one, title: "join-tables", tabOf: undefined } : one);

  // In the order in which they are needed.
  const rank = ["tables", "new", "join", "others", "held"];
  const place = ({ name }) => rank.includes(name) ? rank.indexOf(name) : rank.length;
  return { ...work, pages: [...mine, ...others].sort((one, two) => place(one) - place(two)) };
}
