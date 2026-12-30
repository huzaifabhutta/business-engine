// Bills that have no number of the tax authority yet: what the manager has to decide, and what is sent by itself.

import * as api from "./api.js";
import { rupees, toPaisa } from "./amounts.js";
import { goTo } from "./applications.js";
import { action, field, h, openSheet, say, show } from "./dom.js";
import { dateAndTime } from "./parts.js";
import { explain, isKnown, t } from "./words.js";

const problem = error => say(explain(error), "bad");
const isOpenQuestion = bill => bill.status !== "Pending";
const roles = ["Manager", "Owner"];

// In the header, so that a manager notices it on every page. Hidden for a business that sends nothing.
export function taxState() {
  if (!roles.includes(api.person().role)) return { stop: () => {} };
  const button = h("button", { type: "button", class: "quiet copy", hidden: true, onclick: () => goTo("tax") });
  const read = async () => {
    const backlog = await api.ask("ReadTaxBacklog");
    const count = backlog.invoices.filter(isOpenQuestion).length;
    button.hidden = !backlog.isConnected && backlog.invoices.length === 0;
    button.className = `quiet copy ${count ? "late" : "good"}`;
    button.setAttribute("aria-label", `${t("tax")}: ${count ? t("tax.count", { count }) : t("tax.none")}`);
    show(button, t("tax.short"), " ", h("bdi", {}, count || "✓"));
  };
  read().catch(() => {});
  const timer = setInterval(() => read().catch(() => {}), 15000);
  return { button, update: type => type === null || type === "tax.result" ? read() : null, stop: () => clearInterval(timer) };
}

export function taxPage() {
  return {
    name: "tax",
    roles,
    open(page) {
      const decide = h("div", { class: "rows" });
      const waiting = h("div", { class: "rows" });
      const waitingTitle = h("h1", {}, t("tax.waiting"));
      show(page,
        h("section", {}, h("h1", {}, t("tax")), h("p", { class: "hint" }, t("tax.explain")), decide),
        h("section", {}, waitingTitle, h("p", { class: "hint" }, t("tax.waiting-explain")), waiting));
      const update = async () => {
        const backlog = await api.ask("ReadTaxBacklog");
        const open = backlog.invoices.filter(isOpenQuestion);
        const others = backlog.invoices.filter(bill => !isOpenQuestion(bill));
        show(decide, open.length === 0 && h("p", { class: "empty" }, t(backlog.isConnected ? "tax.none" : "tax.not-connected")), open.map(bill => row(bill, update)));
        show(waitingTitle, t("tax.waiting"), " ", h("bdi", {}, backlog.waitingCount));
        show(waiting, others.length === 0 && h("p", { class: "empty" }, t("tax.none-waiting")), others.map(bill => row(bill, update)));
      };
      update().catch(problem);
      return { update: type => type === null || /^(sale|return|tax)\./.test(type) ? update() : null };
    },
  };
}

function row(bill, update) {
  return h("div", { class: "row" },
    h("div", {}, h("strong", { dir: "ltr" }, bill.invoiceNumber), bill.kind === "CreditNote" && [" ", h("span", { class: "badge" }, t("bills.return"))],
      h("small", {}, h("bdi", {}, dateAndTime(bill.completedAt)), " · ", h("bdi", {}, rupees(toPaisa(bill.total))),
        bill.originalInvoiceNumber && [" · ", t("tax.belongs-to"), " ", h("bdi", {}, bill.originalInvoiceNumber)]),
      h("span", { class: "reason" }, reasonOf(bill))),
    isOpenQuestion(bill) && h("div", { class: "choices" },
      h("button", { type: "button", onclick: () => enterNumber(bill, update) }, t("tax.enter")),
      h("button", { type: "button", onclick: () => sendAgain(bill, update) }, t("tax.again"))));
}

// Our own reasons have a code. Everything else are the words of the tax authority, which nobody translates.
function reasonOf(bill) {
  if (!bill.reason) return t("tax.soon");
  if (isKnown(`tax:${bill.reason}`)) return t(`tax:${bill.reason}`);
  return [t("tax.answer"), " ", h("bdi", {}, bill.reason)];
}

const facts = bill => h("p", { class: "total" }, h("bdi", {}, bill.invoiceNumber), h("strong", {}, rupees(toPaisa(bill.total))));

function enterNumber(bill, update) {
  const number = h("input", { required: true, maxlength: 40, autocomplete: "off", autocapitalize: "characters", spellcheck: "false", dir: "ltr" });
  openSheet(t("tax.enter"), close => h("form", { onsubmit: action(async () => {
    await api.send("EnterTaxNumber", { documentId: bill.documentId, taxNumber: number.value.trim() });
    close();
    say(t("tax.entered"));
    await update();
  }, problem) }, facts(bill), h("p", {}, t("tax.enter-explain")), field(t("tax.number"), number), h("button", { class: "main" }, t("tax.save"))));
}

function sendAgain(bill, update) {
  const isUncertain = bill.status === "Uncertain";
  openSheet(t("tax.again"), close => h("form", { onsubmit: action(async () => {
    await api.send("SendInvoiceAgain", { documentId: bill.documentId });
    close();
    say(t("tax.sent-again"));
    await update();
  }, problem) }, facts(bill), h("p", { class: isUncertain ? "warning" : null }, t(isUncertain ? "tax.again-uncertain" : "tax.again-refused")),
  h("button", { class: isUncertain ? "danger" : "main" }, t(isUncertain ? "tax.not-there" : "tax.again"))));
}
