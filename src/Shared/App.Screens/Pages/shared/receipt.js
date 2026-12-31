// A receipt on the screen, and on paper: from the printer of this device, or else from the browser. Each time it is given out is
// counted by the engine, so a second one says that it is a copy.

import * as api from "./api.js";
import { drawPicture } from "./base64.js";
import { count, fromPaisa, rupees, toPaisa } from "./amounts.js";
import { action, h, say, show } from "./dom.js";
import { dateAndTime } from "./parts.js";
import { explain, t, tell } from "./words.js";

const problem = error => say(explain(error), "bad");
const given = new Map();
const afterwards = new Map();

// What the next page says besides the receipt: an amount to hand over, and where to go from there. "isKept" is for a customer who
// already has the invoice, so nothing is given out again unless somebody asks for it.
/**
 * @param {string} documentId
 * @param {{ amount?: number, amountTitle?: string, next?: object | null, home?: string | null, isAgain?: boolean, isKept?: boolean }} options
 */
export function showReceipt(documentId, { amount = 0, amountTitle = "pay.change", next = null, home = null, isAgain = false, isKept = false } = {}) {
  afterwards.set(documentId, { amount, amountTitle, next, home, isKept });
  if (isAgain || isKept) given.delete(documentId);
  location.hash = `#/receipt/${documentId}`;
}

// Without it, a receipt is still complete.
async function readLogo() {
  try {
    const { logo } = await api.ask("ReadReceiptDesign");
    return logo && await drawPicture(logo);
  } catch {
    return null;
  }
}

const pause = time => new Promise(go => setTimeout(go, time));

// The tax authority usually answers within a second. Nobody at the counter waits longer than 5 seconds for it,
// with a second of them left for a slow computer to save the sale and draw the receipt, and hardly at all
// when it is already known why there is no answer.
async function waitForTax(readTax, documentId, isOpen) {
  const start = Date.now();
  let patience = 4000;
  while (isOpen() && Date.now() - start < patience) {
    const result = await Promise.race([readTax(documentId).catch(() => null), pause(patience - (Date.now() - start))]);
    if (result?.status !== "Pending") return;
    if (result.message) patience = 1000;
    await pause(Math.min(200, Math.max(0, patience - (Date.now() - start))));
  }
}

// The cloud gives out only copies, so it has a way of its own to take one, and there is no tax number to wait for. A device with a printer
// gets each receipt from there as soon as it is given out.
export function receiptPage(start, {
  take = documentId => api.send("IssueReceipt", { documentId, medium: "Paper" }),
  readTax = documentId => api.ask("ReadTaxResult", { documentId }),
  ownPrinter = async () => null,
} = {}) {
  const homeOf = documentId => afterwards.get(documentId)?.home ?? start;
  return {
    name: "receipt",
    tabOf: ([documentId]) => homeOf(documentId).split("/")[0],
    open(page, [documentId]) {
      const { amount = 0, amountTitle, next, isKept } = afterwards.get(documentId) ?? {};
      const place = h("div", {});
      let isOpen = true;
      const issue = async () => {
        const comesByItself = Boolean(await ownPrinter().catch(() => null));
        const [receipt, logo] = await Promise.all([take(documentId), readLogo()]);
        given.set(documentId, { receipt, logo, isPrinted: comesByItself, comesByItself });
        show(place, draw(given.get(documentId)));
      };
      const print = action(async () => {
        await first;
        if (!given.has(documentId) || given.get(documentId).isPrinted) await issue();
        if (given.get(documentId).comesByItself) return;
        given.get(documentId).isPrinted = true;
        window.print();
      }, problem);
      const go = hash => () => { location.hash = hash; };
      show(page,
        h("section", { class: "receipt-side" },
          amount > 0 && h("p", { class: "change" }, h("span", {}, t(amountTitle)), h("strong", {}, rupees(amount))),
          h("button", { type: "button", onclick: print }, t("receipt.print")),
          next && h("button", { type: "button", class: "main", onclick: go(next.hash) }, next.title),
          h("button", { type: "button", class: next ? null : "main", onclick: go(`#/${homeOf(documentId)}`) }, t("receipt.done"))),
        place);
      const first = showFirst().catch(error => { show(place, h("p", { class: "empty" }, t("receipt.missing"))); problem(error); });
      return { close: () => { isOpen = false; }, update: type => type === null || type === "tax.result" ? addNumber() : null };

      async function showFirst() {
        if (!given.has(documentId)) {
          if (isKept) return show(place, h("p", { class: "empty" }, t("receipt.kept")));
          show(place, h("p", { class: "empty" }, t("receipt.waiting")));
          if (readTax) await waitForTax(readTax, documentId, () => isOpen);
          if (!isOpen) return;
          if (!given.has(documentId)) return issue();
        }
        show(place, draw(given.get(documentId)));
        await addNumber();
      }

      // The number came after the receipt appeared. As long as it is not on paper, it is still the same receipt.
      async function addNumber() {
        const shown = given.get(documentId);
        if (!readTax || !shown || shown.isPrinted || shown.receipt.taxResult.taxNumber) return;
        const taxResult = await readTax(documentId);
        if (!isOpen || shown.isPrinted || given.get(documentId) !== shown) return;
        shown.receipt = { ...shown.receipt, taxResult };
        show(place, draw(shown));
      }
    },
  };
}

// In the words and the language of the receipt, which stay as they were on the day of the sale. A module can add notes of its own.
function draw({ receipt, logo }) {
  const word = name => receipt.labels[name] ?? tell(receipt.language, receipt.labels, `receipt.${name}`);
  const row = (name, value, kind = null) => h("div", { class: kind }, h("span", {}, name), h("span", { dir: "ltr" }, value));
  const taxes = new Map();
  for (const line of receipt.lines) taxes.set(line.taxRatePercent, (taxes.get(line.taxRatePercent) ?? 0) + toPaisa(line.tax));
  return h("article", { class: "receipt", lang: receipt.language, dir: receipt.language === "ur" ? "rtl" : "ltr" },
    logo, h("h1", {}, receipt.header.businessName),
    h("p", {}, receipt.header.siteName), receipt.header.address && h("p", {}, receipt.header.address),
    receipt.header.taxRegistration && h("p", {}, word("TaxRegistration"), " ", h("bdi", {}, receipt.header.taxRegistration)),
    receipt.isTestMode && h("p", { class: "stamp" }, word("TestMode")),
    receipt.kind === "CreditNote" && h("p", { class: "stamp" }, word("CreditNote")),
    receipt.copyNumber > 1 && h("p", { class: "stamp" }, word("Duplicate"), " ", receipt.copyNumber),
    h("div", { class: "receipt-rows" },
      row(word("InvoiceNumber"), receipt.invoiceNumber),
      row(word("CompletedAt"), dateAndTime(receipt.completedAt)),
      row(word("Operator"), receipt.header.operatorName),
      receipt.customerName && row(word("Customer"), receipt.customerName),
      receipt.notes.map(note => row(word(note.label), note.value))),
    h("div", { class: "receipt-rows receipt-lines" }, receipt.lines.map(line => [
      row(line.name, fromPaisa(toPaisa(line.total) - toPaisa(line.tax))),
      line.secondName && h("small", {}, h("bdi", {}, line.secondName)),
      h("small", {}, h("bdi", { dir: "ltr" }, `${count(line.quantity)} × ${fromPaisa(toPaisa(line.unitPrice))}`),
        toPaisa(line.discount) > 0 && [" · ", word("Discount"), " ", h("bdi", {}, fromPaisa(toPaisa(line.discount)))]),
    ])),
    h("div", { class: "receipt-rows" },
      row(word("Net"), fromPaisa(toPaisa(receipt.net))),
      [...taxes].map(([rate, tax]) => row([word("Tax"), ` ${count(rate)}%`], fromPaisa(tax))),
      row(word("Total"), rupees(toPaisa(receipt.total)), "receipt-total"),
      receipt.due ? row(`${word("Due")} · ${[...new Set(receipt.payments.map(p => word(`PaymentMethod.${p.method}`)))].join(", ")}`, fromPaisa(toPaisa(receipt.due)), "receipt-due")
        : receipt.payments.map(p => row(word(`PaymentMethod.${p.method}`), fromPaisa(toPaisa(p.amount))))),
    receipt.taxResult.taxNumber && h("p", {}, word("TaxNumber"), " ", h("bdi", {}, receipt.taxResult.taxNumber)),
    h("p", {}, word(`TaxStatus.${receipt.taxResult.status}`)),
    receipt.labels.Closing && h("p", { class: "receipt-closing" }, receipt.labels.Closing));
}
