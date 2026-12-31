// The payment of one order, at the counter or away from it. A lost answer never makes a second sale.

import { useEffect, useRef, useState } from "react";
import { useChanges } from "@screens/shared/changes";
import { ask, codeOf, newId, send } from "@screens/shared/engine";
import { say, sayProblem } from "@screens/shared/messages";
import type { Bill, Payments } from "@screens/till/payment";
import { showReceipt } from "@screens/till/receipt";
import { findOrder, readOrders, start, titleOf } from "../../Pages/data.js";
import { t } from "../connection";
import { goHome, goTo, type OpenOrder } from "./order";

const find = (orderId: string) => findOrder(orderId) as OpenOrder | undefined;

/** Finds the sale that a payment became although its answer got lost, or null if it never arrived. */
export type FindPaid = (saleId: string, invoiceId: string | undefined) => Promise<string | null>;

/** At the counter, everybody sees the sales of the day. */
export const amongSales: FindPaid = async (saleId, invoiceId) => {
  const sales = await ask("ListSales", { businessDate: null });
  return sales.find(sale => sale.documentId === saleId || (sale.documentId === invoiceId && sale.state === "Paid"))?.documentId ?? null;
};

/** Away from the counter, people only see what they took themselves. */
export const amongOwnCash: FindPaid = async (saleId, invoiceId) => {
  const isThere = await ask("ReadTaxResult", { documentId: saleId }).then(() => true, () => false);
  if (isThere || !invoiceId) return isThere ? saleId : null;

  // The printed invoice was paid as it is.
  const { payments } = await ask("ReadOwnCash");
  return payments.some(payment => payment.saleId === invoiceId) ? invoiceId : null;
};

/** The order that a guest's own bill was taken from, so that the next guest can pay. */
const restOf = new Map<string, string>();

export function usePayment(orderId: string, findPaid: FindPaid) {
  const [order, setOrder] = useState(() => find(orderId));

  // Counts what went wrong. The prices are read again then, because the reason can be in them.
  const [failures, setFailures] = useState(0);

  // One sale for as long as the page is open. If an answer got lost, paying again finds the finished sale. For an invoice that is
  // already printed, it is the one that takes its place if the guest pays another way.
  const [saleId] = useState(newId);
  const known = useRef(order);
  const isLeaving = useRef(false);
  const triedChange = useRef<number | null>(null);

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
      const found = triedChange.current === null ? null : await findPaid(saleId, before?.invoice?.saleId);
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
    setFailures(count => count + 1);
    readOrders().then(check).catch(() => { /* The page looks again when the connection is back. */ });
  };

  /** Does something with the order that ends this page, unless it fails. */
  const leaveWith = async (change: number | null, work: (now: OpenOrder) => Promise<void>): Promise<void> => {
    const now = known.current;
    if (!now) return;
    isLeaving.current = true;
    triedChange.current = change;
    try { await work(now); } catch (problem) { failed(problem); }
  };

  const pay = (payments: Payments, change: number, billDiscount = "0", contactId: string | null = null) => leaveWith(change, async now => {
    const paid = now.invoice ? await send("ReceiveInvoicePayment", { saleId: now.invoice.saleId, payments, replacementId: saleId, contactId })
      : await send("CompleteSale", { sale: { saleId, orderId, lines: now.content.lines, billDiscount, payments, contactId } });
    await readOrders().catch(() => {});
    showPaid(paid.saleId);
  });

  /** The invoice can be on the table before the money is there. */
  const printInvoice = (payments: Payments, billDiscount = "0") => leaveWith(null, async now => {
    await send("IssueInvoice", { sale: { saleId, orderId, lines: now.content.lines, billDiscount, payments, contactId: null } });
    await readOrders().catch(() => {});
    showReceipt(saleId, { home: start() });
  });

  /** So that the order can be changed again. */
  const cancelInvoice = (reason: string) => leaveWith(null, async now => {
    await send("CancelInvoice", { saleId: now.invoice!.saleId, reason });
    await readOrders();
    goTo("order", orderId);
    say(t("pay.invoice-cancelled"));
  });

  /** Takes the dishes of one guest out of the order. They become a bill of their own, and its payment opens. */
  const split = async (parts: { lineId: string; quantity: string; newLineId: string }[], newOrderId: string): Promise<void> => {
    const now = known.current;
    if (!now) return;
    isLeaving.current = true;
    try {
      await send("SplitOrder", { orderId, basedOn: now.version, newOrderId, lines: parts });
      await readOrders();
      restOf.set(newOrderId, orderId);
      goTo("pay", newOrderId);
    } catch (problem) { isLeaving.current = false; throw problem; }
  };

  const bill: Bill | null = order ? { subjectId: orderId, lines: order.content.lines, advances: order.content.advances ?? [], invoice: order.invoice ?? null, place: titleOf(order) } : null;
  return { order, bill, version: `${order?.version} ${order?.invoice?.saleId} ${failures}`, pay, printInvoice, cancelInvoice, split, failed };
}

export type Payment = ReturnType<typeof usePayment>;
