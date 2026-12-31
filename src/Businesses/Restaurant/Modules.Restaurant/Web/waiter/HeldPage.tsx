import { rupees, toPaisa } from "@pages/shared/amounts.js";
import { dateAndTime } from "@screens/shared/text";
import { useChanges } from "@screens/shared/changes";
import { ask, send } from "@screens/shared/engine";
import { ActionButton } from "@screens/shared/Form";
import { say } from "@screens/shared/messages";
import { useAnswer } from "@screens/shared/useAnswer";
import { t } from "../connection";

/** The cash of a waiter: from which guests it is, and whether a counter knows that it comes. */
export function HeldPage() {
  const [own, readAgain] = useAnswer(() => ask("ReadOwnCash"));
  useChanges(change => change === null || /^(cash|sale|invoice)\./.test(change) ? readAgain() : null);
  if (!own) return null;
  const amount = toPaisa(own.amount) ?? 0;

  // What was missing when cash was handed over before.
  const rest = amount - own.payments.reduce((sum, payment) => sum + (toPaisa(payment.amount) ?? 0), 0);
  const offer = async () => {
    await send("OfferCash", {});
    await readAgain();
    say(t("waiter.offered"));
  };
  return (
    <div className="hand">
      <div className="hand-body">
        <p className="hand-change"><span>{t("held")}</span><strong>{rupees(amount)}</strong></p>
        {own.offeredAt && amount > 0 && <p className="warning">{t("waiter.waiting")}</p>}
        <ul className="hand-lines held">
          {own.payments.map(({ saleId, notes, invoiceNumber, amount: paid, paidAt }) => (
            <li key={saleId}><b>{notes.find(note => note.label === "Table")?.value ?? notes[0]?.value ?? invoiceNumber}</b><span>{dateAndTime(paidAt).split(" ")[1]}</span><strong>{rupees(toPaisa(paid) ?? 0)}</strong></li>
          ))}
          {rest > 0 && <li><b>{t("waiter.earlier")}</b><span /><strong>{rupees(rest)}</strong></li>}
        </ul>
        {amount === 0 && <p className="hand-note">{t("waiter.holds-none")}</p>}
      </div>
      {amount > 0 && !own.offeredAt && (
        <div className="hand-foot"><div className="hand-actions"><ActionButton className="dark" run={offer}>{t("waiter.hand-over")}</ActionButton></div></div>
      )}
    </div>
  );
}
