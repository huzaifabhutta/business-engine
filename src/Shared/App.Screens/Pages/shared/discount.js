// A discount on the whole bill, in percent or rupees. The engine knows how much someone may give alone. Above that, a manager
// approves it with their PIN before the guest hears the total.

import * as api from "./api.js";
import { toPaisa } from "./amounts.js";
import { askForApproval } from "./approval.js";
import { action, field, h, hush, openSheet, say } from "./dom.js";
import { currentLanguage, t } from "./words.js";

/** The amount in paisa, or nothing if it is not possible for this bill. */
export function amountOf({ isPercent, value }, subtotal) {
  const number = toPaisa(value.replace(/,/g, ""));
  if (number === null) return null;
  const amount = isPercent ? Math.round(subtotal * number / 10000) : number;
  return amount > 0 && amount <= subtotal ? amount : null;
}

// Between Urdu words, the number still stands before its sign.
export const nameOf = ({ isPercent, value }) => isPercent ? `${t("discount")} ${document.dir === "rtl" ? `\u2066${value}%\u2069` : `${value}%`}` : t("discount");

// "ask" prices the sale with an amount. "use" gets the discount that counts from now on.
export function openDiscount({ subjectId, subtotal, ask, isPossible, use, problem }) {
  const kinds = ["percent", "amount"].map((kind, i) => ({ kind, input: h("input", { type: "radio", name: "discount-kind", checked: i === 0 }) }));
  const value = h("input", { inputmode: "decimal", required: true, maxlength: 12, autocomplete: "off", dir: "ltr" });
  const refuse = () => { value.focus(); say(t("discount.invalid"), "bad"); };
  openSheet(t("discount"), close => h("form", { onsubmit: action(async () => {
    const discount = { isPercent: kinds[0].input.checked, value: value.value.trim() };
    const amount = amountOf(discount, subtotal);
    if (amount === null) return refuse();
    const price = await ask(amount);
    if (!isPossible(price)) return refuse();
    hush();
    if (!price.approvalNeeded) {
      close();
      return use(discount);
    }
    const { staff } = await api.readSite(currentLanguage());
    close();
    askForApproval({
      staff, needs: "sales.large-discount", onProblem: problem, isDanger: false,
      words: { title: "discount.approval", explain: "discount.approval-explain", why: "discount.approval-why", go: "discount.approval-go" },
      work: async (send, reason) => {
        await send("ApproveDiscount", { subjectId, amount: price.approvalNeeded, reason });
        await use(discount);
      },
    });
  }, problem) },
  h("div", { class: "segments" }, kinds.map(({ kind, input }) => h("label", {}, input, h("span", {}, t(`discount.${kind}`))))),
  field(t("discount.value"), value),
  h("button", { class: "main" }, t("discount.apply"))));
  value.focus();
}
