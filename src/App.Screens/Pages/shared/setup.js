// The pages behind "Settings". The navigation has one entry for all of them, and each shows the way to the others.

import { h } from "./dom.js";
import { t } from "./words.js";

const Entry = "settings";

/** Puts pages behind one entry of the navigation. "pages" are those that this person may open. */
export function behindSettings(pages) {
  return pages.map(page => ({
    ...page,
    title: page.name === Entry ? Entry : null,
    tabOf: () => Entry,
    open(place, args) {
      const content = h("div", { class: "setup" });
      place.append(...(pages.length > 1 ? [links(pages, page.name)] : []), content);
      return page.open(content, args);
    },
  }));
}

const links = (pages, current) => h("nav", { class: "tabs", "aria-label": t(Entry) },
  pages.map(p => h("a", { href: `#/${p.name}`, "aria-current": p.name === current ? "page" : null }, t(p.name === Entry ? "devices" : p.title))));
