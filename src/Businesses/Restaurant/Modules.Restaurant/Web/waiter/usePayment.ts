// The payment of one order, away from the counter or at it. A lost answer never makes a second sale.

import { useEffect, useRef, useState } from "react";
import { fromPaisa, toPaisa } from "@pages/shared/amounts.js";
import { showReceipt } from "@pages/shared/receipt.js";
import { useChanges } from "@screens/shared/changes";
import { type Answer, ask, codeOf, type Command, newId, send } from "@screens/shared/engine";
import { say, sayProblem } from "@screens/shared/messages";
import { useAnswer } from "@screens/shared/useAnswer";
import { findOrder, readOrders, start } from "../../Pages/data.js";
import { t } from "../connection";
import { goHome, type OpenOrder } from "./order";

type Payments = Command<"CompleteSale">["sale"]["payments"];
type Prices = Pick<Answer<"PriceSale">, "cash" | "digital">;
export type Method = Payments[number]["method"];

const isDigital = (method: Method): boolean => method !== "Cash" && method !== "CustomerCredit";
const paisa = (amount: string): number => toPaisa(amount) ?? 0;
const find = (orderId: string) => findOrder(orderId) as OpenOrder | undefined;

/** The sale that this payment became, or null if it never arrived. Then somebody else ended the order. */
async function findPaid(invoiceId: string | undefined, saleId: string): Promise<string | null> {
  const isThere = await ask("ReadTaxResult", { documentId: saleId }).then(() => true, () => false);
  if (isThere) return saleId;
  if (!invoiceId) return null;

  // The printed invoice was paid as it is. Whoever took the cash finds it in their own list.
  const { payments } = await ask("ReadOwnCash");
  return payments.some(payment => payment.saleId === invoiceId) ? invoiceId : null;
}

/** The order that a guest's own bill was taken from, so that the next guest can pay. */
const restOf = new Map<string, string>();

export function usePayment(orderId: string) {
  const [order, setOrder] = useState(() => find(orderId));

  // One sale for as long as the page is open. If an answer got lost, paying again finds the finished sale. For an invoice that is
  // already printed, it is the one that takes its place if the guest pays another way.
  const [saleId] = useState(newId);
  const known = useRef(order);
  const isLeaving = useRef(false);
  const triedChange = useRef<number | null>(null);
  const [price] = useAnswer<Prices | null>(async () => {
    const now = find(orderId);
    if (!now) return null;
    return now.invoice ? ask("PriceInvoice", { saleId: now.invoice.saleId }) : ask("PriceSale", { lines: now.content.lines, subjectId: orderId, billDiscount: "0" });
  }, undefined, { about: `${order?.version} ${order?.invoice?.saleId}` });

  const showPaid = (documentId: string) => {
    const rest = find(restOf.get(orderId) ?? "");
    showReceipt(documentId, {
      amount: triedChange.current ?? 0, home: start(), isKept: documentId === known.current?.invoice?.saleId,
      next: rest ? { title: t("pay.next-guest"), hash: `#/pay/${rest.content.orderId}` } : null,
    });
  };

  const check = async () => {
    if (isLeaving.current) return;
    const [before, now] = [known.current, find(orderId)];
    if (!now) {
      // It can be this very payment, whose answer got lost. Then the guest still gets the change and the receipt.
      const found = triedChange.current === null ? null : await findPaid(before?.invoice?.saleId, saleId);
      if (isLeaving.current) return;
      isLeaving.current = true;
      if (found) { showPaid(found); return; }
      say(t("order-gone"), "bad");
      goHome();
      return;
    }

    // The answer to our own invoice got lost.
    if (now.invoice?.saleId === saleId) { isLeaving.current = true; showReceipt(saleId); return; }
    if (now.version !== before?.version || now.invoice?.saleId !== before?.invoice?.saleId) say(t("pay.order-changed"), "bad");
    known.current = now;
    setOrder(now);
  };
  useChanges(change => change === null || change.startsWith("order.") ? check() : null);
  useEffect(() => {
    if (!known.current) location.replace(`#/${start()}`);
    return () => { isLeaving.current = true; };
  }, []);

  const failed = (problem: unknown) => {
    isLeaving.current = false;

    // Somebody else already noted the money.
    if (codeOf(problem) === "invoice.settled") triedChange.current = null;
    sayProblem(problem);
    readOrders().then(check).catch(() => { /* The page looks again when the connection is back. */ });
  };

  const advances: Payments = order?.content.advances ?? [];
  const totalFor = (method: Method) => price && ([...advances.map(a => a.method), method].every(isDigital) ? price.digital : price.cash);
  const paid = advances.reduce((sum, a) => sum + paisa(a.amount), 0);
  const dueFor = (method: Method): number | null => { const total = totalFor(method); return total && paisa(total.total) - paid; };
  const taxFor = (method: Method): number | null => { const total = totalFor(method); return total && paisa(total.tax); };

  /** The tax can be another one than on the printed invoice. */
  const isReplaced = (method: Method): boolean => {
    const total = totalFor(method);
    return Boolean(order?.invoice && total && paisa(total.total) !== paisa(order.invoice.total));
  };

  const paymentsOf = (method: Method, reference: string | null): Payments => {
    const due = dueFor(method) ?? 0;
    return due > 0 ? [...advances, { method, amount: fromPaisa(due), reference }] : advances;
  };
  const draftOf = (now: OpenOrder, payments: Payments) => ({ saleId, orderId, lines: now.content.lines, billDiscount: "0", payments, contactId: null });

  const pay = async (method: Method, reference: string | null, change: number): Promise<void> => {
    const now = known.current;
    if (!now || !price) return;
    isLeaving.current = true;
    triedChange.current = change;
    const payments = paymentsOf(method, reference);
    try {
      const done = now.invoice ? await send("ReceiveInvoicePayment", { saleId: now.invoice.saleId, payments, replacementId: saleId, contactId: null })
        : await send("CompleteSale", { sale: draftOf(now, payments) });
      await readOrders().catch(() => {});
      showPaid(done.saleId);
    } catch (problem) { failed(problem); }
  };

  /** The invoice can be on the table before the money is there. */
  const printInvoice = async (method: Method): Promise<void> => {
    const now = known.current;
    if (!now || !price) return;
    isLeaving.current = true;
    triedChange.current = null;
    try {
      await send("IssueInvoice", { sale: draftOf(now, paymentsOf(method, null)) });
      await readOrders().catch(() => {});
      showReceipt(saleId, { home: start() });
    } catch (problem) { failed(problem); }
  };

  /** Takes the dishes of one guest out of the order. They become a bill of their own, and its payment opens. */
  const split = async (parts: { lineId: string; quantity: string; newLineId: string }[], newOrderId: string): Promise<void> => {
    const now = known.current;
    if (!now) return;
    isLeaving.current = true;
    try {
      await send("SplitOrder", { orderId, basedOn: now.version, newOrderId, lines: parts });
      await readOrders();
      restOf.set(newOrderId, orderId);
      location.hash = `#/pay/${newOrderId}`;
    } catch (problem) { isLeaving.current = false; throw problem; }
  };
  return { order, dueFor, taxFor, isReplaced, isReady: price !== null, pay, printInvoice, split, failed };
}

export type Payment = ReturnType<typeof usePayment>;
