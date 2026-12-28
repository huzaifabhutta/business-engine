// A receipt on the screen, and on paper from the browser. Each time it is given out is counted by the engine, so a second one
// says that it is a copy.

import * as api from "./api.js";
import { count, fromPaisa, rupees, toPaisa } from "./amounts.js";
import { action, h, say, show } from "./dom.js";
import { explain, t, tell } from "./words.js";

const problem = error => say(explain(error), "bad");
const given = new Map();
const afterwards = new Map();

// What the next page says besides the receipt: the change to give back, and where to go from there.
export function showReceipt(documentId, { change = 0, next = null, isAgain = false } = {}) {
  afterwards.set(documentId, { change, next });
  if (isAgain) given.delete(documentId);
  location.hash = `#/receipt/${documentId}`;
}

export function receiptPage(home) {
  return {
    name: "receipt",
    tabOf: () => home,
    open(page, [documentId]) {
      const { change = 0, next } = afterwards.get(documentId) ?? {};
      const place = h("div", {});
      const issue = async () => {
        given.set(documentId, { receipt: await api.send("IssueReceipt", { documentId, medium: "Paper" }), isPrinted: false });
        show(place, draw(given.get(documentId).receipt));
      };
      const print = action(async () => {
        if (!given.has(documentId) || given.get(documentId).isPrinted) await issue();
        given.get(documentId).isPrinted = true;
        window.print();
      }, problem);
      const go = hash => () => { location.hash = hash; };
      show(page,
        h("section", { class: "receipt-side" },
          change > 0 && h("p", { class: "change" }, h("span", {}, t("pay.change")), h("strong", {}, rupees(change))),
          h("button", { type: "button", onclick: print }, t("receipt.print")),
          next && h("button", { type: "button", class: "main", onclick: go(next.hash) }, next.title),
          h("button", { type: "button", class: next ? null : "main", onclick: go(`#/${home}`) }, t("receipt.done"))),
        place);
      if (given.has(documentId)) show(place, draw(given.get(documentId).receipt));
      else issue().catch(error => { show(place, h("p", { class: "empty" }, t("receipt.missing"))); problem(error); });
    },
  };
}

// In the words and the language of the receipt, which stay as they were on the day of the sale. A module can add notes of its own.
function draw(receipt) {
  const word = name => receipt.labels[name] ?? tell(receipt.language, receipt.labels, `receipt.${name}`);
  const row = (name, value, kind = null) => h("div", { class: kind }, h("span", {}, name), h("span", { dir: "ltr" }, value));
  const taxes = new Map();
  for (const line of receipt.lines) taxes.set(line.taxRatePercent, (taxes.get(line.taxRatePercent) ?? 0) + toPaisa(line.tax));
  return h("article", { class: "receipt", lang: receipt.language, dir: receipt.language === "ur" ? "rtl" : "ltr" },
    h("h1", {}, receipt.header.businessName),
    h("p", {}, receipt.header.siteName), receipt.header.address && h("p", {}, receipt.header.address),
    receipt.header.taxRegistration && h("p", {}, word("TaxRegistration"), " ", h("bdi", {}, receipt.header.taxRegistration)),
    receipt.isTestMode && h("p", { class: "stamp" }, word("TestMode")),
    receipt.kind === "CreditNote" && h("p", { class: "stamp" }, word("CreditNote")),
    receipt.copyNumber > 1 && h("p", { class: "stamp" }, word("Duplicate"), " ", receipt.copyNumber),
    h("div", { class: "receipt-rows" },
      row(word("InvoiceNumber"), receipt.invoiceNumber),
      row(word("CompletedAt"), dateAndTime(receipt.completedAt)),
      row(word("Operator"), receipt.header.operatorName),
      receipt.notes.map(note => row(word(note.label), note.value))),
    h("div", { class: "receipt-rows receipt-lines" }, receipt.lines.map(line => [
      row(line.name, fromPaisa(toPaisa(line.total) - toPaisa(line.tax))),
      h("small", {}, h("bdi", { dir: "ltr" }, `${count(line.quantity)} × ${fromPaisa(toPaisa(line.unitPrice))}`),
        toPaisa(line.discount) > 0 && [" · ", word("Discount"), " ", h("bdi", {}, fromPaisa(toPaisa(line.discount)))]),
    ])),
    h("div", { class: "receipt-rows" },
      row(word("Net"), fromPaisa(toPaisa(receipt.net))),
      [...taxes].map(([rate, tax]) => row([word("Tax"), ` ${count(rate)}%`], fromPaisa(tax))),
      row(word("Total"), rupees(toPaisa(receipt.total)), "receipt-total"),
      receipt.payments.map(p => row(word(`PaymentMethod.${p.method}`), fromPaisa(toPaisa(p.amount))))),
    receipt.taxResult.taxNumber && h("p", {}, word("TaxNumber"), " ", h("bdi", {}, receipt.taxResult.taxNumber)),
    h("p", {}, word(`TaxStatus.${receipt.taxResult.status}`)));
}

// Digits and order are the same in both languages, because people compare them with other papers.
export function dateAndTime(time) {
  const date = new Date(time);
  const two = number => String(number).padStart(2, "0");
  return `${two(date.getDate())}-${two(date.getMonth() + 1)}-${date.getFullYear()} ${two(date.getHours())}:${two(date.getMinutes())}`;
}
