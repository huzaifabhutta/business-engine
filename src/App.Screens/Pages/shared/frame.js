// The frame around every page: where to go, and who is signed in. The pages stand at the side, and at the bottom of a narrow screen.

import { h, openSheet, show } from "./dom.js";
import { icon } from "./icons.js";
import { avatar } from "./parts.js";
import { t } from "./words.js";

// So many fit at the bottom of a phone. If there are more, the last place opens the others.
const MostOnPhone = 5;

export function createFrame({ place, person, tools, leave, alerts, page }) {
  const nav = h("nav", {});
  const element = h("div", { class: "frame" },
    h("header", {}, place, nav,
      h("div", { class: "who" },
        person && h("span", { class: "person" }, avatar(person), h("strong", {}, h("bdi", {}, person))),
        tools,
        leave && h("button", { type: "button", class: "quiet leave", "aria-label": t("sign-out"), onclick: leave }, icon("leave"), h("span", {}, t("sign-out"))))),
    h("div", { class: "work" }, alerts, page));

  return {
    element,

    // The page of the open tab can be another one than the open page, such as the overview for an order.
    showPages(pages, current) {
      const shown = pages.filter(p => p.title);
      const first = shown.length > MostOnPhone ? shown.slice(0, MostOnPhone - 1) : shown;
      const others = shown.filter(p => !first.includes(p));
      const link = (p, attributes) => h("a", { href: `#/${p.name}`, "aria-current": p.name === current ? "page" : null, ...attributes }, icon(p.name), h("span", {}, t(p.title)));
      // Where there is only one page, there is nothing to choose.
      nav.hidden = shown.length < 2;
      show(nav,
        first.map(p => link(p)), others.map(p => link(p, { class: "other" })),
        others.length > 0 && h("button", { type: "button", class: others.some(p => p.name === current) ? "more current" : "more", onclick: () =>
          openSheet(t("more-pages"), close => h("nav", { class: "other-pages" }, others.map(p => link(p, { onclick: close })))) }, icon("more"), h("span", {}, t("more-pages"))));
    },
  };
}
