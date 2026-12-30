import { type KeyboardEvent, useRef, useState } from "react";
import { rupees } from "../../../Pages/shared/amounts.js";
import { useChanges } from "../shared/changes";
import { say, sayProblem } from "../shared/messages";
import { useAnswer } from "../shared/useAnswer";
import { t } from "../shared/words";
import { add, type Basket, clear, step, totalOf, useBasket } from "./basket";
import { ChooseSheet } from "./ChooseSheet";
import { type Entry, find, isGone, nameOf, type Offer, paisa, priceOf, readOffer } from "./offer";

// None of these says anything about what is offered.
const other = /^(order|sale|job|request|call|cash|tax|device)\./;

/** Selling over a counter: find something by its name or its code, and take the payment. */
export function SalePage() {
  const [offer, readAgain] = useAnswer(readOffer);
  const [text, setText] = useState("");
  const [group, setGroup] = useState<string | null>(null);
  const [chosen, setChosen] = useState<Entry | null>(null);
  const [isBasketOpen, setBasketOpen] = useState(false);
  const search = useRef<HTMLInputElement>(null);
  const basket = useBasket();
  useChanges(change => change === null || !other.test(change) ? readAgain().catch(sayProblem) : null);

  const choose = (entry: Entry) => {
    const [variant] = entry.variants;
    if (entry.variants.length > 1 || entry.options.length > 0 || !variant) { setChosen(entry); return; }
    add({ itemId: entry.itemId, variantId: variant.variantId, optionIds: [], name: nameOf(entry, variant, []), quantity: 1, price: priceOf(variant, []) });
  };

  // A scanner types the code and presses Enter.
  const enter = (event: KeyboardEvent<HTMLInputElement>) => {
    if (event.key !== "Enter" || !offer || !text.trim()) return;
    event.preventDefault();
    const code = text.trim().toLowerCase();
    const found = find(offer, text);
    const entry = offer.entries.find(e => e.code.toLowerCase() === code) ?? (found.length === 1 ? found[0] : undefined);
    if (!entry) { say(t("sale.not-found"), "bad"); search.current?.select(); return; }
    setText("");
    if (isGone(entry)) say(`${entry.name}: ${t("sale.unavailable")}`, "bad"); else choose(entry);
  };
  return (
    <>
      <section className="choice-side">
        <input ref={search} type="search" autoComplete="off" autoFocus placeholder={t("sale.search")} aria-label={t("sale.search")} value={text} onChange={event => setText(event.target.value)} onKeyDown={enter} />
        <Groups groups={offer?.groups ?? []} current={group} isSearching={text.trim() !== ""} onChoose={id => { setGroup(id); setText(""); }} />
        <div className="sale-items">{offer && <Entries offer={offer} text={text} group={group} basket={basket} onChoose={choose} />}</div>
      </section>
      <BasketSide basket={basket} />
      <button type="button" className="toggle main" aria-expanded={isBasketOpen} onClick={() => setBasketOpen(!isBasketOpen)}>
        {isBasketOpen ? t("sale.add-items") : `${t("sale.view")} · ${rupees(totalOf(basket.lines))}`}
      </button>
      {chosen && <ChooseSheet entry={chosen} onClose={() => { setChosen(null); search.current?.focus({ preventScroll: true }); }} />}
    </>
  );
}

function Groups({ groups, current, isSearching, onChoose }: { groups: Offer["groups"]; current: string | null; isSearching: boolean; onChoose: (id: string | null) => void }) {
  if (groups.length === 0) return <div hidden />;
  return (
    <div className={isSearching ? "groups searching" : "groups"}>
      <button type="button" aria-pressed={current === null} onClick={() => onChoose(null)}>{t("sale.all")}</button>
      {groups.map(g => <button key={g.groupId} type="button" aria-pressed={g.groupId === current} onClick={() => onChoose(g.groupId)}>{g.name}</button>)}
    </div>
  );
}

function Entries({ offer, text, group, basket, onChoose }: { offer: Offer; text: string; group: string | null; basket: Basket; onChoose: (entry: Entry) => void }) {
  const isSearching = text.trim() !== "";
  const shown = isSearching ? find(offer, text) : offer.entries.filter(e => group === null || e.groupId === group);
  if (shown.length === 0) return <p className="empty">{t(offer.entries.length > 0 ? "sale.not-found" : "sale.nothing-offered")}</p>;
  return shown.map(entry => {
    const count = basket.lines.filter(l => l.itemId === entry.itemId).reduce((sum, l) => sum + l.quantity, 0);
    return (
      <button key={entry.itemId} type="button" className="sale-item" disabled={isGone(entry)} onClick={() => onChoose(entry)}>
        <strong>{entry.name}</strong><span>{isGone(entry) ? t("sale.unavailable") : priceText(entry)}</span>{count > 0 && <b className="sale-item-count">{count}</b>}
      </button>
    );
  });
}

function priceText({ variants }: Entry): string {
  const prices = variants.map(v => paisa(v.price));
  const lowest = Math.min(...prices);
  return prices.every(p => p === lowest) ? rupees(lowest) : t("sale.from", { price: rupees(lowest) });
}

function BasketSide({ basket: { lines } }: { basket: Basket }) {
  return (
    <section className="basket" aria-live="polite">
      <div className="basket-head sale-head"><h1>{t("sale")}</h1></div>
      <ul className="lines">
        {lines.map(l => (
          <li key={l.lineId}>
            <div className="line"><span className="line-count">{l.quantity}</span><span className="line-name">{l.name}<small>{rupees(l.price * l.quantity)}</small></span></div>
            <div className="line-steps" dir="ltr">
              <button type="button" aria-label={`${t("less")}: ${l.name}`} onClick={() => step(l.lineId, -1)}>−</button>
              <button type="button" aria-label={`${t("more")}: ${l.name}`} onClick={() => step(l.lineId, 1)}>+</button>
            </div>
          </li>
        ))}
      </ul>
      {lines.length === 0 && <p className="empty">{t("sale.empty")}</p>}
      <div className="basket-foot">
        <p className="total"><span>{t("sale.subtotal")}</span><strong>{rupees(totalOf(lines))}</strong></p>
        <div className="alone"><button type="button" className="main" disabled={lines.length === 0} onClick={() => { location.hash = "#/pay"; }}>{t("pay")}</button></div>
        <button type="button" disabled={lines.length === 0} onClick={clear}>{t("sale.clear")}</button>
      </div>
    </section>
  );
}
