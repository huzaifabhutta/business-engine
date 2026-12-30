// What the guest can choose from, like a printed offer: the name on one side and the price on the other.

import { rupees, toPaisa } from "../../shared/amounts.js";
import { h, openSheet, show } from "../../shared/dom.js";
import { colorOf, names } from "../../shared/parts.js";
import { addToCart, countOf, priceOf } from "./cart.js";
import { say, stepper } from "./parts.js";
import { t } from "./words.js";

const LongestNote = 200;

// Gives what shows again how many of each item the guest has chosen.
export function catalogPage(page, offer, changed) {
  const { groups, entries } = offer.catalog;
  const sections = groups.map(g => ({ id: g.groupId, name: g.name, secondName: g.secondName, color: g.color, entries: entries.filter(e => e.groupId === g.groupId) }));
  const rest = entries.filter(e => !groups.some(g => g.groupId === e.groupId));
  if (rest.length) sections.push({ id: "other", name: groups.length ? t("other") : null, entries: rest });

  const search = h("input", { type: "search", placeholder: t("find"), "aria-label": t("find"), autocomplete: "off", oninput: () => draw() });
  const chips = h("nav", { class: "guest-groups", "aria-label": t("catalog") }, sections.filter(s => s.name).map(s =>
    h("button", { type: "button", dir: "auto", "data-group": s.id, onclick: () => {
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
  return drawCounts;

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

  function item(entry) {
    const open = entry.variants.filter(v => !v.isSoldOut);
    const prices = (open.length ? open : entry.variants).map(v => toPaisa(v.price));
    const [lowest, highest] = [Math.min(...prices), Math.max(...prices)];
    const price = h("span", { class: "guest-item-price" }, open.length === 0 ? t("sold-out") : lowest === highest ? rupees(lowest) : t("from", { price: rupees(lowest) }));
    return h("button", { type: "button", class: "guest-item", disabled: open.length === 0, onclick: () => choose(entry, open, changed) },
      h("span", { class: "guest-item-text" }, h("span", { class: "guest-item-name" }, counts.get(entry.itemId), names(entry.name, entry.secondName)), entry.description && h("small", {}, h("bdi", {}, entry.description)), hasPictures && price),
      hasPictures ? picture(entry, null) : price);
  }
}

// Only loaded when it is about to be seen. A picture that is missing leaves no hole.
const picture = (entry, name) => entry.pictureKey && h("img", { src: `/v1/pictures/${entry.pictureKey}`, alt: "", loading: "lazy", class: name, onerror: event => event.target.remove() });

function choose(entry, variants, changed) {
  let [variant, quantity] = [variants[0], 1];
  const chosen = new Set();
  openSheet(entry.name, close => {
    const foot = h("div", { class: "sheet-foot" });
    const note = h("textarea", { rows: 2, maxlength: LongestNote, placeholder: t("note-example") });
    const options = () => entry.options.filter(o => chosen.has(o.optionId));
    drawFoot();
    return [
      picture(entry, "guest-item-large"),
      entry.description && h("p", {}, h("bdi", {}, entry.description)),
      entry.variants.length > 1 && h("fieldset", {}, h("legend", {}, t("size")), h("div", { class: "segments" }, entry.variants.map(v => h("label", {},
        h("input", { type: "radio", name: "size", checked: v === variant, disabled: v.isSoldOut, onchange: () => { variant = v; drawFoot(); } }),
        h("span", {}, h("bdi", {}, v.name), h("small", {}, v.isSoldOut ? t("sold-out") : rupees(toPaisa(v.price)))))))),
      entry.options.length > 0 && h("fieldset", {}, h("legend", {}, t("extras")), entry.options.map(o => h("label", { class: "check" },
        h("input", { type: "checkbox", onchange: event => { if (event.target.checked) chosen.add(o.optionId); else chosen.delete(o.optionId); drawFoot(); } }),
        h("bdi", {}, o.name), toPaisa(o.price) !== 0 && h("small", {}, rupees(toPaisa(o.price), "+"))))),
      h("label", { class: "field" }, h("span", {}, t("note")), note),
      foot,
    ];

    function drawFoot() {
      foot.replaceChildren(
        stepper(quantity, by => { quantity = Math.min(99, Math.max(1, quantity + by)); drawFoot(); }),
        h("button", { type: "button", class: "main guest-add", onclick: () => {
          addToCart(entry, variant, options(), quantity, note.value.trim() || null);
          close();
          changed();
          say(t("added", { item: entry.name }));
        } }, h("span", {}, t("add")), h("span", {}, rupees(priceOf(variant, options()) * quantity))));
    }
  });
}
