// One item: its sizes, what is added to it, and how many.

import { rupees, toPaisa } from "../../shared/amounts.js";
import { h, show } from "../../shared/dom.js";
import { colorOf, names } from "../../shared/parts.js";
import { addToCart, priceOf } from "./cart.js";
import { back, picture, say, stepper } from "./parts.js";
import { t } from "./words.js";

const LongestNote = 200;

export function itemPage(guest, { head, page, foot }, itemId) {
  const entry = guest.offer.catalog.entries.find(e => e.itemId === itemId);
  const group = guest.offer.catalog.groups.find(g => g.groupId === entry.groupId);
  const open = entry.variants.filter(v => !v.isSoldOut);
  let [variant, quantity] = [open[0] ?? entry.variants[0], 1];
  const [chosen, wishes] = [new Set(), new Set()];
  const options = () => entry.options.filter(o => chosen.has(o.optionId));

  head.className = `guest-head guest-item-head${colorOf(group?.color)}`;
  show(head, back(guest), h("h1", {}, names(entry.name, entry.secondName)));

  const note = h("textarea", { rows: 2, placeholder: t("note-example"), maxlength: LongestNote, "aria-label": t("note") });
  const amount = h("div", {});
  const quick = guest.offer.wishesFor(group);
  show(page,
    picture(entry, "guest-item-large"),
    entry.description && h("p", { class: "guest-words" }, h("bdi", {}, entry.description)),
    entry.variants.length > 1 && h("fieldset", {}, h("legend", {}, t("size")), h("div", { class: "segments guest-sizes" }, entry.variants.map(v => h("label", {},
      h("input", { type: "radio", name: "size", checked: v === variant, disabled: v.isSoldOut, onchange: () => { variant = v; draw(); } }),
      h("span", {}, h("bdi", {}, v.name), h("b", {}, v.isSoldOut ? t("sold-out") : rupees(toPaisa(v.price)))))))),
    entry.options.length + quick.length > 0 && h("fieldset", { class: "guest-options" }, h("legend", {}, t("extras")),
      quick.map(wish => option(wishes, wish, t(wish))),
      entry.options.map(o => option(chosen, o.optionId, h("bdi", {}, o.name), toPaisa(o.price) !== 0 && h("small", {}, rupees(toPaisa(o.price), "+"))))),
    h("label", { class: "field guest-note" }, h("span", {}, t("note")), note),
    h("fieldset", {}, h("legend", {}, t("quantity")), amount));
  draw();

  function option(among, key, ...content) {
    return h("label", { class: "check" },
      h("input", { type: "checkbox", onchange: event => { if (event.target.checked) among.add(key); else among.delete(key); draw(); } }), h("span", {}, content));
  }

  function draw() {
    show(amount, stepper(quantity, by => { quantity = Math.min(99, Math.max(1, quantity + by)); draw(); }));
    show(foot, h("button", { type: "button", class: "guest-go", disabled: open.length === 0, onclick: add },
      h("span", {}, t(open.length === 0 ? "sold-out" : "add")), h("span", {}, rupees(priceOf(variant, options()) * quantity))));
  }

  function add() {
    const words = [...quick.filter(wish => wishes.has(wish)).map(wish => t(wish)), note.value.trim()].filter(Boolean).join(", ");
    addToCart(entry, variant, options(), quantity, words.slice(0, LongestNote) || null);
    guest.home();
    say(t("added", { item: entry.name }));
  }
}
