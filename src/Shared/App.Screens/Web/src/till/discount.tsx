// A discount on the whole bill, in percent or rupees. The engine knows how much someone may give alone. Above that, somebody with the
// permission approves it before the customer hears the total.

import { useRef } from "react";
import { fromPaisa, toPaisa } from "../../../Pages/shared/amounts.js";
import { type Answer, readSite } from "../shared/engine";
import { Field, Form, SendButton } from "../shared/Form";
import { hush, say, sayProblem } from "../shared/messages";
import { Sheet } from "../shared/Sheet";
import { t } from "../shared/words";
import { askForApproval } from "./approval";

export interface Discount {
  isPercent: boolean;
  value: string;
}

export type Prices = Pick<Answer<"PriceSale">, "cash" | "digital" | "approvalNeeded">;

/** The amount in paisa, or null if it is not possible for this bill. */
export function amountOf({ isPercent, value }: Discount, subtotal: number): number | null {
  const number = toPaisa(value.replace(/,/g, ""));
  if (number === null) return null;
  const amount = isPercent ? Math.round(subtotal * number / 10000) : number;
  return amount > 0 && amount <= subtotal ? amount : null;
}

/** Between Urdu words, the number still stands before its sign. */
export const nameOf = ({ isPercent, value }: Discount): string =>
  isPercent ? `${t("discount")} ${document.dir === "rtl" ? `\u2066${value}%\u2069` : `${value}%`}` : t("discount");

interface DiscountSheetProps {
  /** The order, or the sale if there is no order. */
  subjectId: string;
  place?: string | null;
  subtotal: number;

  /** Prices the bill with an amount off. */
  ask: (amount: number) => Promise<Prices>;
  isPossible: (prices: Prices) => boolean;

  /** Gets the discount that counts from now on. */
  onChosen: (discount: Discount) => Promise<unknown>;
  onClose: () => void;
}

export function DiscountSheet({ subjectId, place, subtotal, ask, isPossible, onChosen, onClose }: DiscountSheetProps) {
  const field = useRef<HTMLInputElement>(null);
  const refuse = () => { field.current?.focus(); say(t("discount.invalid"), "bad"); };
  return (
    <Sheet title={t("discount")} onClose={onClose}>
      <Form onSend={async values => {
        const discount = { isPercent: values.text("kind") === "percent", value: values.text("value") };
        const amount = amountOf(discount, subtotal);
        if (amount === null) return refuse();
        const prices = await ask(amount);
        if (!isPossible(prices)) return refuse();
        hush();
        const { approvalNeeded } = prices;
        if (!approvalNeeded) { onClose(); await onChosen(discount); return; }
        const { staff, canAskOwners } = await readSite();
        onClose();
        askForApproval({
          staff, needs: "sales.large-discount", isDanger: false,
          afar: canAskOwners ? { asked: { subjectId, amount: approvalNeeded, place }, whenApproved: () => onChosen(discount) } : null,
          words: { title: t("discount.approval"), explain: t("discount.approval-explain"), why: t("discount.approval-why"), go: t("discount.approval-go") },
          work: async (send, reason) => {
            await send("ApproveDiscount", { subjectId, amount: approvalNeeded, reason });
            await onChosen(discount);
          },
        });
      }} onProblem={sayProblem}>
        <div className="segments">
          {(["percent", "amount"] as const).map(kind => <label key={kind}><input type="radio" name="kind" value={kind} defaultChecked={kind === "percent"} /><span>{t(`discount.${kind}`)}</span></label>)}
        </div>
        <Field label={t("discount.value")}><input ref={field} name="value" inputMode="decimal" required maxLength={12} autoComplete="off" dir="ltr" autoFocus /></Field>
        <SendButton>{t("discount.apply")}</SendButton>
      </Form>
    </Sheet>
  );
}

/** For the engine, which wants "0.00" for nothing. */
export const textOf = (amount: number | null): string => fromPaisa(amount ?? 0);
