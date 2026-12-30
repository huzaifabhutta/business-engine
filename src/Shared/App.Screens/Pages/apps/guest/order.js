// What the guest has chosen, before it is sent.

import { rupees } from "../../shared/amounts.js";
import { h, openSheet } from "../../shared/dom.js";
import { changeQuantity, isSending, prepare, readCart } from "./cart.js";
import { stepper } from "./parts.js";
import { t } from "./words.js";

let redraw = null;

// The offer may have changed while it is open.
export const refreshOrder = () => redraw?.();

export function openOrder(readOffer, isOpen, changed, send) {
  openSheet(t("your-order"), close => {
    const place = h("div", { class: "guest-order" });
    redraw = () => {
      // Filled before it is shown, and no longer needed once it is gone.
      if (!place.isConnected && place.childElementCount) return void (redraw = null);
      const lines = readCart(readOffer());
      if (!lines.length) { redraw = null; return void setTimeout(close); }
      const total = rupees(lines.reduce((sum, l) => sum + l.paisa, 0));
      place.replaceChildren(
        h("ul", { class: "guest-lines" }, lines.map(l => h("li", { class: l.isGone ? "gone" : null },
          h("div", {}, h("strong", {}, h("bdi", {}, l.name)), l.line.note && h("small", {}, h("bdi", {}, l.line.note)),
            l.isGone ? h("small", { class: "warning-text" }, t("gone")) : h("small", { class: l.hasNewPrice ? "warning-text" : null }, l.hasNewPrice && `${t("new-price")}: `, rupees(l.paisa))),
          l.isGone
            ? h("button", { type: "button", class: "quiet round", "aria-label": t("remove", { item: l.name }), onclick: () => change(l.line, -l.line.quantity) }, "✕")
            : stepper(l.line.quantity, by => change(l.line, by), isSending())))),
        h("p", { class: "hint" }, t("tax")),
        h("button", { type: "button", class: "main wide guest-add", disabled: isSending() || !isOpen() || lines.some(l => l.isGone), onclick: () => { prepare(readOffer()); close(); send(); } },
          isOpen() ? [h("span", {}, t("send")), h("span", {}, total)] : t("closed")));
    };
    redraw();
    return place;

    function change(line, by) {
      changeQuantity(line, by);
      changed();
      redraw?.();
    }
  });
}
