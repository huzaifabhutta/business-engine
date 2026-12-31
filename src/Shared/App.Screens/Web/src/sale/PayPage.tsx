import { useEffect, useLayoutEffect, useRef, useState } from "react";
import { rupees } from "../../../Pages/shared/amounts.js";
import { paymentPanel } from "../../../Pages/shared/pay.js";
import { showReceipt } from "../../../Pages/shared/receipt.js";
import { type Answer, ask, codeOf, type Command, send } from "../shared/engine";
import { sayProblem } from "../shared/messages";
import { t } from "../shared/words";
import { type Basket, choiceOf, clear, setPrices, totalOf, useBasket } from "./basket";
import { priceNow, readOffer } from "./offer";

type SaleLines = Answer<"PrepareLines">;
type Payments = Command<"CompleteSale">["sale"]["payments"];

const goBack = () => { location.hash = "#/sale"; };

/** The bill of the shared sale, and its payment. */
export function PayPage({ canTake, hasCredit }: { canTake: boolean; hasCredit: boolean }) {
  // What is paid stays the same, also when the basket is emptied afterwards.
  const [basket] = useState(useBasket());
  const [lines, setLines] = useState<SaleLines | null>(null);
  useEffect(() => {
    if (basket.lines.length === 0) { goBack(); return; }
    let isOpen = true;
    ask("PrepareLines", { choices: basket.lines.map(choiceOf) }).then(found => { if (isOpen) setLines(found); }, async problem => {
      if (!isOpen) return;
      sayProblem(problem);

      // Somebody changed the offer meanwhile. The basket shows how it is now.
      if (codeOf(problem)?.startsWith("choice.")) {
        const offer = await readOffer();
        setPrices(line => priceNow(offer, line));
      }
      goBack();
    }).catch(sayProblem);
    return () => { isOpen = false; };
  }, [basket]);
  return (
    <>
      <section className="basket">
        <div className="basket-head"><button type="button" className="quiet round" aria-label={t("back")} onClick={goBack}>←</button><h1>{t("sale")}</h1></div>
        <ul className="lines plain-lines">
          {basket.lines.map(l => <li key={l.lineId}><span className="line-count">{l.quantity}</span><span className="line-name">{l.name}</span><span className="line-total">{rupees(l.price * l.quantity)}</span></li>)}
        </ul>
        <div className="basket-foot"><p className="total"><span>{t("sale.subtotal")}</span><strong>{rupees(totalOf(basket.lines))}</strong></p></div>
      </section>
      {lines && <Payment basket={basket} lines={lines} canTake={canTake} hasCredit={hasCredit} />}
    </>
  );
}

/** The panel that every kind of business uses. It draws itself. */
function Payment({ basket: { saleId }, lines, canTake, hasCredit }: { basket: Basket; lines: SaleLines; canTake: boolean; hasCredit: boolean }) {
  const place = useRef<HTMLDivElement>(null);
  useLayoutEffect(() => {
    const finish = async (payments: Payments, change: number, billDiscount: string, contactId: string | null) => {
      try {
        await send("CompleteSale", { sale: { saleId, orderId: null, lines, billDiscount, payments, contactId } });
      } catch (problem) {
        if (codeOf(problem) !== "sale.exists") throw problem;

        // It was paid before, and that answer got lost. The basket may have changed since, so the receipt shows what was really sold.
        clear();
        sayProblem(problem);
        showReceipt(saleId);
        return;
      }
      clear();
      showReceipt(saleId, { amount: change });
    };
    place.current!.replaceChildren(paymentPanel({ subjectId: saleId, lines, canTake, finish, problem: sayProblem, hasCredit }));
  }, [saleId, lines, canTake, hasCredit]);
  return <div ref={place} className="hosted" />;
}
