// What the guest can choose from, like a printed offer: the name on one side and the price on the other.

import { rupees, toPaisa } from "../../shared/amounts.js";
import { h, show } from "../../shared/dom.js";
import { colorOf, names } from "../../shared/parts.js";
import { countOf, isSending, readCart } from "./cart.js";
import { pieces, picture } from "./parts.js";
import { stateOf } from "./table.js";
import { other, speak, t } from "./words.js";

// Gives what shows again how many of each item the guest has chosen, and how far their orders are.
export function catalogPage(guest, { head, page, foot }) {
  const { offer } = guest;
  const { groups, entries } = offer.catalog;
  const sections = groups.map(g => ({ id: g.groupId, name: g.name, secondName: g.secondName, color: g.color, entries: entries.filter(e => e.groupId === g.groupId) }));
  const rest = entries.filter(e => !groups.some(g => g.groupId === e.groupId));
  if (rest.length) sections.push({ id: "other", name: groups.length ? t("other") : null, entries: rest });

  show(head,
    h("div", {}, h("h1", { dir: "auto" }, offer.business), h("span", { class: "badge", dir: "auto" }, offer.spot)),
    h("button", { type: "button", class: "quiet", lang: other(), onclick: () => { speak(other(), { isChoice: true }); guest.draw(); } }, t("other-language")));

  const search = h("input", { type: "search", placeholder: t("find"), "aria-label": t("find"), autocomplete: "off", oninput: () => draw() });
  const chips = h("nav", { class: "guest-groups", "aria-label": t("catalog") }, sections.filter(s => s.name).map(s =>
    h("button", { type: "button", dir: "auto", "data-group": s.id, class: colorOf(s.color).trim() || null, onclick: () => {
      search.value = "";
      draw();
      document.getElementById(`group-${s.id}`).scrollIntoView();
      pressed = s.id;
      mark();
    } }, names(s.name, s.secondName))));

  // A short part near the end never reaches the top, so whoever pressed its name sees it marked until they scroll on.
  let pressed = null;
  let counts = new Map();
  const letGo = () => { pressed = null; mark(); };
  page.addEventListener("wheel", letGo, { passive: true });
  page.addEventListener("touchmove", letGo, { passive: true });
  page.addEventListener("scroll", mark, { passive: true });
  const hasPictures = entries.some(e => e.pictureKey);
  const list = h("div", { class: hasPictures ? "guest-catalog with-pictures" : "guest-catalog" });
  show(page, chips, h("div", { class: "guest-search" }, search), list);
  draw();
  return () => { drawCounts(); drawFoot(); };

  // The last part whose beginning has reached the top.
  function mark() {
    const edge = chips.getBoundingClientRect().bottom + 24;
    const seen = [...list.querySelectorAll("section")].filter((section, i) => i === 0 || section.getBoundingClientRect().top <= edge).at(-1);
    const now = pressed ?? seen?.id.slice("group-".length);
    for (const chip of chips.children) {
      const isNow = chip.dataset.group === now;
      if (isNow === chip.hasAttribute("aria-current")) continue;
      chip.toggleAttribute("aria-current", isNow);
      if (isNow) chips.scrollTo({ left: chip.offsetLeft - (chips.clientWidth - chip.clientWidth) / 2 });
    }
  }

  function drawCounts() {
    for (const [itemId, place] of counts) {
      const count = countOf(itemId);
      place.hidden = count === 0;
      place.textContent = count;
    }
  }

  function drawFoot() {
    const lines = readCart(guest.offer);
    const paisa = lines.reduce((sum, l) => sum + l.paisa, 0);
    show(foot,
      isSending() ? h("p", { class: "guest-sending", role: "status" }, t("sending"))
        : lines.length > 0 && h("button", { type: "button", class: "guest-go", onclick: () => guest.go("order") }, h("span", {}, `${t("review")}, ${pieces(lines)}`), h("span", {}, rupees(paisa))),
      h("button", { type: "button", class: "guest-go second", onclick: () => guest.go("table") }, h("span", {}, t("table")), h("span", {}, stateOf(guest.state))));
  }

  function draw() {
    const wanted = search.value.trim().toLowerCase();
    const shown = sections.map(s => ({ ...s, entries: s.entries.filter(e => `${e.name} ${e.secondName ?? ""}`.toLowerCase().includes(wanted)) })).filter(s => s.entries.length);
    counts = new Map(entries.map(e => [e.itemId, h("b", { class: "guest-count" })]));
    show(list, shown.length
      ? shown.map(s => h("section", { id: `group-${s.id}` }, s.name && h("h2", { class: colorOf(s.color).trim() || null }, names(s.name, s.secondName)), h("ul", {}, s.entries.map(e => h("li", {}, item(e))))))
      : h("p", { class: "empty" }, t("nothing-found")));
    drawCounts();
    mark();
  }

  // The first price is the one of the smallest size. The largest one stands below it, so nobody has to open an item to compare.
  function item(entry) {
    const open = entry.variants.filter(v => !v.isSoldOut);
    const [first, last] = [open[0], open.at(-1)];
    const price = h("span", { class: "guest-item-price" }, open.length === 0 ? t("sold-out")
      : [rupees(toPaisa(first.price)), open.length > 1 && h("small", {}, h("bdi", {}, last.name), " ", rupees(toPaisa(last.price)))]);
    return h("button", { type: "button", class: "guest-item", disabled: open.length === 0, onclick: () => guest.go("item", { itemId: entry.itemId }) },
      h("span", { class: "guest-item-text" }, h("span", { class: "guest-item-name" }, counts.get(entry.itemId), names(entry.name, entry.secondName)), entry.description && h("small", {}, h("bdi", {}, entry.description)), hasPictures && price),
      hasPictures ? picture(entry, null) : price);
  }
}
