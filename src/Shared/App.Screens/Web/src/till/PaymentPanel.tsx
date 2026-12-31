// Taking money for any kind of business.

import { type ReactNode, useEffect, useRef, useState } from "react";
import { rupees } from "../../../Pages/shared/amounts.js";
import { ActionButton } from "../shared/Form";
import { t } from "../shared/words";
import { AccountForm } from "./AccountForm";
import { CashForm } from "./CashForm";
import { DigitalForm } from "./DigitalForm";
import { DiscountSheet, nameOf, textOf } from "./discount";
import { type Bill, type BillNow, isDigital, type Method, type Part, type Payments, useBill } from "./payment";
import { SharesForm } from "./SharesForm";

type Kind = "cash" | "digital" | "shares" | "account";

interface PaymentPanelProps {
  bill: Bill;

  /** Changes when the prices have to be read again. */
  version?: string;

  /** Without a drawer, a device shows what is to be paid and takes nothing. */
  canTake: boolean;

  /** Whether a customer can also pay later, and who it is, if that is known. */
  hasCredit?: boolean;
  customerId?: string | null;

  /** Gets the payments, the change to give back in paisa, the discount, and who pays later. */
  finish: (payments: Payments, change: number, billDiscount: string, contactId: string | null) => Promise<unknown>;

  /** Prints the invoice before the money is there. */
  issue?: ((payments: Payments, billDiscount: string) => Promise<unknown>) | null;
}

/** What each way of paying needs. */
export interface WayProps {
  bill: BillNow;

  /** The button that prints the invoice first, or nothing. */
  invoiceButton: (parts: Part[], due: number, isOff?: boolean) => ReactNode;
  replaced: (methods: Method[]) => ReactNode;
  pay: (parts: Part[], change?: number, contactId?: string | null) => Promise<unknown>;
}

export function PaymentPanel({ bill: asked, version, canTake, hasCredit = false, customerId = null, finish, issue }: PaymentPanelProps) {
  const bill = useBill(asked, version);
  const [chosen, setChosen] = useState<Kind | null>(() => {
    const [first, ...others] = bill.planned;
    return !canTake || !first ? null : others.length > 0 ? "shares" : isDigital(first.method) ? "digital" : "cash";
  });
  const panel = useRef<HTMLDivElement>(null);
  useEffect(() => { if (bill.isReady) panel.current?.querySelector<HTMLInputElement>("input:not([type=radio])")?.focus({ preventScroll: true }); }, [chosen, bill.isReady]);
  if (!bill.isReady) return <section className="pay" />;

  const choice = (kind: "cash" | "digital", method: Method) => (
    <button type="button" aria-pressed={chosen === kind} onClick={() => { if (canTake) setChosen(kind); }}>
      <span>{t(`pay.${kind}`)}</span><strong>{rupees(bill.dueFor([method]))}</strong><small>{t("pay.tax", { amount: rupees(bill.taxFor([method])) })}</small>
    </button>
  );
  const way: WayProps = {
    bill,
    pay: (parts, change = 0, contactId = null) => finish(bill.paymentsOf(parts), change, textOf(bill.off), contactId),

    // Nobody needs an invoice first if everything was paid before.
    invoiceButton: (parts, due, isOff = false) => issue && due > 0 &&
      <ActionButton disabled={isOff} run={() => issue(bill.paymentsOf(parts), textOf(bill.off))}>{t("pay.print-invoice")}</ActionButton>,
    replaced: methods => bill.isReplaced(methods) && <p className="warning">{t("pay.invoice-replaced")}</p>,
  };
  return (
    <section className={chosen ? "pay chosen" : "pay"}>
      <div className="pay-totals">{choice("cash", "Cash")}{choice("digital", "Card")}</div>
      {canTake && !bill.invoice && <DiscountLine bill={bill} asked={asked} />}
      <div ref={panel} className="pay-panel">
        {!canTake ? <p className="hint">{t("pay.not-here")}</p>
          : chosen === "cash" ? <CashForm {...way} />
          : chosen === "digital" ? <DigitalForm {...way} />
          : chosen === "shares" ? <SharesForm {...way} />
          : chosen === "account" ? <AccountForm {...way} customerId={customerId} />
          : (
            <div className="pay-buttons">
              <button type="button" onClick={() => setChosen("shares")}>{t("pay.shares")}</button>
              {hasCredit && <button type="button" onClick={() => setChosen("account")}>{t("pay.account")}</button>}
            </div>
          )}
      </div>
    </section>
  );
}

/** The discount on a bill, and the way to one. */
export function DiscountLine({ bill, asked: { subjectId, place } }: { bill: BillNow; asked: Bill }) {
  const [isOpen, setOpen] = useState(false);
  return (
    <div className="pay-discount">
      {bill.discount
        ? <><span>{nameOf(bill.discount)}</span><strong>{rupees(bill.off, "−")}</strong><ActionButton run={() => bill.setDiscount(null)}>{t("discount.remove")}</ActionButton></>
        : <button type="button" onClick={() => setOpen(true)}>{t("discount")}</button>}
      {isOpen && <DiscountSheet subjectId={subjectId} place={place} subtotal={bill.subtotal} ask={bill.priceWith} isPossible={bill.isPossible} onChosen={bill.setDiscount} onClose={() => setOpen(false)} />}
    </div>
  );
}
