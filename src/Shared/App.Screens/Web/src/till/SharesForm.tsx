import { useState } from "react";
import { fromPaisa, rupees, shareEqually } from "../../../Pages/shared/amounts.js";
import { Form, SendButton } from "../shared/Form";
import { Stepper } from "../shared/Stepper";
import { t } from "../shared/words";
import { digital, type Method, type Part, typedAmount } from "./payment";
import type { WayProps } from "./PaymentPanel";

const [Fewest, Most] = [2, 20];
const methods = ["Cash", ...digital] as const;

interface Share {
  method: Method;

  /** What somebody typed. Null follows the others. */
  typed: string | null;
}

/** One bill with several payments. Amounts that nobody typed share what is left, so they always add up. */
export function SharesForm({ bill, pay, invoiceButton, replaced }: WayProps) {
  const [shares, setShares] = useState<Share[]>(() => bill.planned.length > 1 ? bill.planned.map(p => ({ method: p.method, typed: p.amount })) : Array.from({ length: Fewest }, () => ({ method: "Cash", typed: null })));
  const due = bill.dueFor(shares.map(share => share.method));
  const parts = divide(shares, due);
  const isComplete = parts !== null && parts.every(part => part.amount > 0) && parts.reduce((sum, part) => sum + part.amount, 0) === due;
  const step = (by: number) => () => setShares(now => Array.from({ length: Math.min(Most, Math.max(Fewest, now.length + by)) }, (_, i) => now[i] ?? { method: "Cash", typed: null }));
  const change = (index: number, part: Partial<Share>) => setShares(now => now.map((share, i) => i === index ? { ...share, ...part } : share));
  return (
    <Form onSend={async () => { if (isComplete) await pay(parts); }}>
      <div className="total"><span>{t("pay.how-many")}</span><Stepper count={shares.length} less={step(-1)} more={step(1)} /></div>
      <div className="shares">
        {shares.map(({ method, typed }, i) => (
          <div key={i} className="share">
            <span>{i + 1}</span>
            <input inputMode="decimal" autoComplete="off" dir="ltr" aria-label={t("pay.share", { number: i + 1 })} value={typed ?? fromPaisa(parts?.[i]?.amount ?? 0)}
              onChange={event => change(i, { typed: event.target.value.trim() || null })} />
            <select aria-label={t("pay.share-method", { number: i + 1 })} value={method} onChange={event => change(i, { method: event.target.value as Method })}>
              {methods.map(one => <option key={one} value={one}>{t(`method.${one}`)}</option>)}
            </select>
          </div>
        ))}
      </div>
      <p className="total"><span>{t("pay.total")}</span><strong>{rupees(due)}</strong></p>
      <p className="hint">{t("pay.mixed-hint")}</p>
      {replaced(shares.map(share => share.method))}
      <div className="pay-buttons">{invoiceButton(parts ?? [], bill.dueFor(["Card"]), !isComplete)}<SendButton disabled={!isComplete}>{t("pay.finish")}</SendButton></div>
    </Form>
  );
}

/** The amount of each share, or null if somebody typed something that is no amount. */
function divide(shares: Share[], due: number): Part[] | null {
  const typed = shares.map(share => share.typed === null ? 0 : typedAmount(share.typed));
  if (typed.some(amount => amount === null)) return null;
  const left = due - typed.reduce<number>((sum, amount) => sum + amount!, 0);
  const open = shares.filter(share => share.typed === null).length;
  const equal: number[] = left > 0 && open > 0 ? shareEqually(left, open) : [];
  return shares.map(({ method, typed: text }, i) => ({ method, amount: text === null ? equal.shift() ?? 0 : typed[i]! }));
}
