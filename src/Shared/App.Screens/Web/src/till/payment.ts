// What is still to be paid, for each way of paying. What is owed in cash and digitally is known before anyone chooses, because the tax
// can depend on it. The engine works out both totals. This only divides them.

import { fromPaisa, lineTotal, toPaisa } from "../../../Pages/shared/amounts.js";
import { ask, type Command } from "../shared/engine";
import { say } from "../shared/messages";
import { useAnswer } from "../shared/useAnswer";
import { t } from "../shared/words";
import { amountOf, type Discount, type Prices } from "./discount";

export type Payments = Command<"CompleteSale">["sale"]["payments"];
export type Method = Payments[number]["method"];
export type SaleLines = Command<"CompleteSale">["sale"]["lines"];

/** One part of a payment, in paisa. */
export interface Part {
  method: Method;
  amount: number;
  reference?: string | null;
}

/** An invoice that was printed before the money was there. */
export interface PrintedInvoice {
  saleId: string;
  total: string;
  payments: Payments;
}

export interface Bill {
  /** The order, or the sale if there is no order. */
  subjectId: string;
  lines: SaleLines;
  advances?: Payments;
  invoice?: PrintedInvoice | null;

  /** Where the customer is, as the staff call it. */
  place?: string | null;
}

/** Everything that is paid with a card, a transfer or a phone. */
export const digital = ["Card", "Raast", "Wallet"] as const;
export const isDigital = (method: Method): boolean => method !== "Cash" && method !== "CustomerCredit";
export const paisa = (amount: string): number => toPaisa(amount) ?? 0;

/** What people type, with or without commas. */
export const typedAmount = (text: string): number | null => toPaisa(text.replace(/,/g, ""));

// By order or sale, so that nobody types it again after a look at another page.
const discounts = new Map<string, Discount>();

/** The prices of a bill. They are read again when "version" changes. */
export function useBill({ subjectId, lines, advances = [], invoice = null }: Bill, version = "") {
  const subtotal = lines.reduce((sum, line) => sum + lineTotal(line), 0);
  const paid = advances.reduce((sum, a) => sum + paisa(a.amount), 0);

  // What was paid before cannot be more than the bill.
  const isPossible = (prices: Prices): boolean => [prices.cash, prices.digital].every(total => paisa(total.total) >= paid);
  const priceWith = (amount: number): Promise<Prices> =>
    invoice ? ask("PriceInvoice", { saleId: invoice.saleId }) : ask("PriceSale", { lines, subjectId, billDiscount: fromPaisa(amount) });

  const [answer, readAgain] = useAnswer(async () => {
    const discount = invoice ? undefined : discounts.get(subjectId);
    const off = discount ? amountOf(discount, subtotal) : 0;
    const prices = off === null ? null : await priceWith(off);
    if (prices && (off === 0 || (isPossible(prices) && !prices.approvalNeeded))) return { prices, discount: discount ?? null, off: off ?? 0 };

    // The order is not the one that the discount was for.
    discounts.delete(subjectId);
    say(t("discount.again"), "bad");
    return { prices: await priceWith(0), discount: null, off: 0 };
  }, undefined, { about: version });

  const totalFor = (methods: Method[]) => answer && ([...advances.map(a => a.method), ...methods].every(isDigital) ? answer.prices.digital : answer.prices.cash);

  return {
    isReady: answer !== null,
    subtotal, priceWith, isPossible, invoice,
    discount: answer?.discount ?? null,
    off: answer?.off ?? 0,
    setDiscount: (discount: Discount | null): Promise<void> => {
      if (discount) discounts.set(subjectId, discount); else discounts.delete(subjectId);
      return readAgain();
    },

    /** What is still to be paid after the advance payments. */
    dueFor: (methods: Method[]): number => paisa(totalFor(methods)?.total ?? "0") - paid,
    taxFor: (methods: Method[]): number => paisa(totalFor(methods)?.tax ?? "0"),

    /** The tax can be another one than on the printed invoice. */
    isReplaced: (methods: Method[]): boolean => invoice !== null && paisa(totalFor(methods)?.total ?? "0") !== paisa(invoice.total),

    /** What the customer said when the invoice was printed. Most of them pay that way. */
    planned: invoice?.payments.slice(advances.length) ?? [],

    /** With what was paid before. Nothing is paid for what is free. */
    paymentsOf: (parts: Part[]): Payments =>
      [...advances, ...parts.filter(p => p.amount > 0).map(p => ({ method: p.method, amount: fromPaisa(p.amount), reference: p.reference || null }))],
  };
}

export type BillNow = ReturnType<typeof useBill>;
