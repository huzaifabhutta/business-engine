// The slip for a payment towards the balance. Each time it is given out is counted by the engine, so a second one says that it is a copy.

import { useEffect, useState } from "react";
import { rupees, toPaisa } from "../../../Pages/shared/amounts.js";
import { ownPrinter } from "../../../Pages/shared/printers.js";
import { tell } from "../../../Pages/shared/words.js";
import { type Command, send } from "../shared/engine";
import { ActionButton } from "../shared/Form";
import { sayProblem } from "../shared/messages";
import { dateAndTime } from "../shared/text";
import { t } from "../shared/words";

type Slip = Awaited<ReturnType<typeof issue>>["slip"];

const Medium: Command<"IssuePaymentSlip">["medium"] = "Paper";

// The one that was given out when the payment was saved, so that a look at another page does not make a copy.
const given = new Map<string, { slip: Promise<Awaited<ReturnType<typeof issue>>>; isPrinted: boolean }>();

async function issue(paymentId: string) {
  const comesByItself = Boolean(await ownPrinter().catch(() => null));
  return { slip: await send("IssuePaymentSlip", { paymentId, medium: Medium }), comesByItself };
}

function give(paymentId: string) {
  const one = { slip: issue(paymentId), isPrinted: false };
  given.set(paymentId, one);
  one.slip.then(({ comesByItself }) => { one.isPrinted ||= comesByItself; }, () => given.delete(paymentId));
  return one;
}

export function SlipPage({ contactId, paymentId }: { contactId: string; paymentId: string }) {
  const [slip, setSlip] = useState<Slip | null>(null);
  useEffect(() => {
    let isOpen = true;
    (given.get(paymentId) ?? give(paymentId)).slip.then(found => { if (isOpen) setSlip(found.slip); }, sayProblem);
    return () => { isOpen = false; };
  }, [paymentId]);
  const print = async () => {
    const before = given.get(paymentId);
    const one = before && !before.isPrinted ? before : give(paymentId);
    const { slip, comesByItself } = await one.slip;
    setSlip(slip);
    if (comesByItself) return;
    one.isPrinted = true;

    // It must be on the page before the browser prints that.
    await new Promise(drawn => { setTimeout(drawn, 50); });
    window.print();
  };
  return (
    <>
      <section className="receipt-side">
        <ActionButton run={print}>{t("receipt.print")}</ActionButton>
        <button type="button" className="main" onClick={() => { location.hash = `#/customers/${contactId}`; }}>{t("receipt.done")}</button>
      </section>
      {slip && <Paper slip={slip} />}
    </>
  );
}

/** In the words and the language of the receipts. */
function Paper({ slip }: { slip: Slip }) {
  const word = (name: string): string => slip.labels[name] ?? tell(slip.language, slip.labels, `receipt.${name}`);
  const rows: [string, string][] = [
    [word("Customer"), slip.customerName], [word("CompletedAt"), dateAndTime(slip.paidAt)], [word("Operator"), slip.header.operatorName],
    ...slip.reference ? [[word("Reference"), slip.reference] satisfies [string, string]] : [],
  ];
  return (
    <article className="receipt" lang={slip.language} dir={slip.language === "ur" ? "rtl" : "ltr"}>
      <h1>{slip.header.businessName}</h1>
      <p>{slip.header.siteName}</p>
      {slip.header.address && <p>{slip.header.address}</p>}
      {slip.isTestMode && <p className="stamp">{word("TestMode")}</p>}
      <p className="stamp">{word("AccountPayment")}</p>
      {slip.copyNumber > 1 && <p className="stamp">{word("Duplicate")} {slip.copyNumber}</p>}
      <div className="receipt-rows">{rows.map(([name, value]) => <div key={name}><span>{name}</span><bdi>{value}</bdi></div>)}</div>
      <div className="receipt-rows">
        <div className="receipt-total"><span>{word(`PaymentMethod.${slip.method}`)}</span><span dir="ltr">{rupees(toPaisa(slip.amount))}</span></div>
        <div><span>{word("Balance")}</span><span dir="ltr">{rupees(toPaisa(slip.balance))}</span></div>
      </div>
    </article>
  );
}
