// What the guest has chosen, before it is sent.

import { rupees, toPaisa } from "../../shared/amounts.js";
import { h, show } from "../../shared/dom.js";
import { ask } from "./api.js";
import { changeQuantity, choicesOf, isSending, prepare, readCart } from "./cart.js";
import { back, pieces, stepper } from "./parts.js";
import { t } from "./words.js";

// Somebody who presses + four times asks once.
const Rest = 350;

// The offer may have changed while it is open.
export function orderPage(guest, { head, page, foot }) {
  let [price, priced, timer] = [null, null, null];
  show(head, h("div", {}, h("h1", {}, t("your-order")), h("span", { class: "badge", dir: "auto" }, guest.offer.spot)), back(guest));
  return draw;

  function draw() {
    const lines = readCart(guest.offer);

    // The last line was taken away here, or the order was sent.
    if (!lines.length) { show(page, h("p", { class: "empty" }, t("empty"))); show(foot); return; }
    const canSend = !isSending() && guest.canOrder && !lines.some(l => l.isGone);
    askPrice(lines);
    show(page,
      h("ul", { class: "guest-lines" }, lines.map(l => h("li", { class: l.isGone ? "gone" : null },
        h("div", {}, h("strong", {}, h("bdi", {}, l.name)), h("span", { class: "guest-item-price" }, l.isGone ? "" : rupees(l.paisa))),
        l.line.note && h("small", {}, h("bdi", {}, l.line.note)),
        l.isGone && h("small", { class: "warning-text" }, t("gone")), l.hasNewPrice && h("small", { class: "warning-text" }, t("new-price")),
        l.isGone
          ? h("button", { type: "button", "aria-label": t("remove", { item: l.name }), onclick: () => change(l.line, -l.line.quantity) }, t("remove-short"))
          : stepper(l.line.quantity, by => change(l.line, by), isSending())))),
      h("div", { class: "guest-totals" },
        total(t("subtotal"), lines.reduce((sum, l) => sum + l.paisa, 0)),
        price && total(t("total-cash"), toPaisa(price.cash), toPaisa(price.cashTax)),
        price && total(t("total-digital"), toPaisa(price.digital), toPaisa(price.digitalTax)),
        h("p", { class: "hint" }, t(price ? "pay-staff" : "tax"))));
    show(foot, h("button", { type: "button", class: "guest-go pay", disabled: !canSend, onclick: () => { prepare(guest.offer); guest.submit(); } },
      h("span", {}, t(isSending() ? "sending" : "send")), h("span", {}, pieces(lines))));
  }

  // The tax depends on more than this page knows, so the same calculation as for the bill says it.
  function askPrice(lines) {
    const choices = lines.some(l => l.isGone) ? null : choicesOf(guest.offer);
    const wanted = JSON.stringify(choices);
    if (wanted === priced) return;
    [price, priced] = [null, wanted];
    clearTimeout(timer);
    if (!choices) return;
    timer = setTimeout(async () => {
      const answer = await ask("price", { choices }).catch(() => null);
      if (wanted !== priced || !page.isConnected) return;
      price = answer;
      draw();
    }, Rest);
  }

  function change(line, by) {
    changeQuantity(line, by);
    if (readCart(guest.offer).length) draw(); else guest.home();
  }
}

const total = (words, paisa, tax = 0) => h("p", {}, h("span", {}, words, tax > 0 && h("small", {}, t("tax-in", { amount: rupees(tax) }))), h("strong", {}, rupees(paisa)));
