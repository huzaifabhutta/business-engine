// One order: the menu on one side, and what was ordered on the other.

import { useEffect, useRef, useState } from "react";
import { count, lineTotal, rupees, toPaisa, toThousandths } from "@pages/shared/amounts.js";
import { nameOf } from "@pages/shared/names.js";
import { colorOf, secondNameOf } from "@pages/shared/parts.js";
import { may } from "@screens/shared/engine";
import { ActionButton } from "@screens/shared/Form";
import { say } from "@screens/shared/messages";
import { data, findOrder, hasTables, isShown, isSoldOut, totalOf } from "../../Pages/data.js";
import { addLine, changeLine, createLine, hasChanges, keepDrafts, removeLine } from "../../Pages/draft.js";
import { type Category, type Item, type Modifier, t } from "../connection";
import { isSent, saveOrder } from "../orders/approve";
import { LineSheet } from "../orders/LineSheet";
import { openCancel } from "../orders/openCancel";
import { attributesIn, type Draft, goTo, type Line, linesIn, type OpenOrder, titleIn, useOrder } from "../orders/order";
import { ItemSheet } from "./ItemSheet";
import { Names } from "./Names";

/** The part of the menu that was open last on this device. */
let lastGroup: string | null = null;

// Without tables, somebody can still ask where the guests will eat. By phone, that is clear already.
const places = ["dine-in", "takeaway"] as const;

/** The page that shows an order among others. */
const listOf = (draft: Draft): string => hasTables() && attributesIn(draft).table ? "tables" : "others";

export function OrderPage({ orderId }: { orderId: string }) {
  // Remembered, because an order that was cancelled or joined can no longer say whether it had a table.
  const home = useRef<string | null>(null);
  const leave = () => home.current ? goTo(home.current) : location.replace("#/");
  const { draft, order, draw } = useOrder(orderId, leave);
  const [isBasketOpen, setBasketOpen] = useState(false);
  const isInvoiced = Boolean(order?.invoice);

  // Nothing in it can change while its invoice is waiting for payment.
  useEffect(() => { if (isInvoiced) location.replace(`#/pay/${orderId}`); }, [isInvoiced, orderId]);
  if (!draft || isInvoiced) return null;
  home.current = listOf(draft);
  return (
    <>
      <Menu draft={draft} draw={draw} />
      <Basket draft={draft} draw={draw} leave={leave} />
      <button type="button" className="toggle main" aria-expanded={isBasketOpen} onClick={() => setBasketOpen(!isBasketOpen)}>
        {isBasketOpen ? t("show-menu") : `${t("show-order")} · ${rupees(totalOf(linesIn(draft)))}`}
      </button>
    </>
  );
}

function Menu({ draft, draw }: { draft: Draft; draw: () => void }) {
  const [text, setText] = useState("");
  const [open, setOpen] = useState<{ item: Item; modifiers: Modifier[] } | null>(null);
  const items = (data.dishes as Item[]).filter(isShown);
  const groups = (data.groups as Category[]).filter(group => group.isActive && items.some(item => item.groupId === group.groupId));
  if (!groups.some(group => group.groupId === lastGroup)) lastGroup = groups[0]?.groupId ?? null;
  const words = text.toLowerCase().split(/\s+/).filter(word => word);
  const found = words.length > 0
    ? items.filter(item => words.every(word => `${item.code} ${item.name} ${secondNameOf(item) ?? ""}`.toLowerCase().includes(word)))
    : items.filter(item => item.groupId === lastGroup);

  const choose = (item: Item) => {
    const modifiers = (data.extras as Modifier[]).filter(one => one.isActive && one.groupIds.includes(item.groupId));
    if (item.sizes.length > 1 || modifiers.length > 0) { setOpen({ item, modifiers }); return; }
    addLine(draft, createLine(item, item.sizes[0], [], 1, null));
    draw();
  };
  const lines = linesIn(draft);
  return (
    <section className="choice-side">
      <input type="search" autoComplete="off" placeholder={t("find-dish")} aria-label={t("find-dish")} value={text} onChange={event => setText(event.target.value)} />
      <div className={words.length > 0 ? "groups searching" : "groups"}>
        {groups.map(group => (
          <button key={group.groupId} type="button" className={colorOf(group.color).trim() || undefined} aria-pressed={group.groupId === lastGroup} onClick={() => { lastGroup = group.groupId; setText(""); draw(); }}>
            <Names name={group.name} second={group.secondName ?? null} />
          </button>
        ))}
      </div>
      <div className="sale-items">
        {found.map(item => (
          <ItemButton key={item.itemId} item={item} color={groups.find(group => group.groupId === item.groupId)?.color} choose={() => choose(item)}
            ordered={lines.filter(line => line.itemId === item.itemId).reduce((sum, line) => sum + (toThousandths(line.quantity) ?? 0), 0)} />
        ))}
        {found.length === 0 && <p className="empty">{items.length > 0 ? t("nothing-found") : <>{t("empty-menu")} {may("items.manage") && t("empty-menu-owner")}</>}</p>}
      </div>
      {open && <ItemSheet {...open} onAdd={line => { addLine(draft, line); draw(); }} onClose={() => setOpen(null)} />}
    </section>
  );
}

function ItemButton({ item, color, ordered, choose }: { item: Item; color: string | null | undefined; ordered: number; choose: () => void }) {
  const isGone = item.sizes.every(size => isSoldOut(item, size));
  return (
    <button type="button" className={`sale-item${colorOf(color)}`} disabled={isGone} onClick={choose}>
      <strong><Names name={item.name} second={secondNameOf(item)} /></strong><span>{isGone ? t("sold-out") : priceOf(item)}</span>
      {ordered > 0 && <b className="sale-item-count">{count(ordered / 1000)}</b>}
    </button>
  );
}

function priceOf(item: Item): string {
  const lowest = rupees(Math.min(...item.sizes.map(size => toPaisa(size.price) ?? 0)));
  return item.sizes.length > 1 ? t("from", { price: lowest }) : lowest;
}

function Basket({ draft, draw, leave }: { draft: Draft; draw: () => void; leave: () => void }) {
  const [open, setOpen] = useState<Line | null>(null);
  const lines = linesIn(draft);
  const isChanged = hasChanges(draft);
  const waiter = nameOf(attributesIn(draft).waiter) as string | undefined;
  const address = ((findOrder(draft.orderId) as OpenOrder | undefined)?.content ?? draft).fulfilment?.address;

  // What is not saved yet would be lost on the next page.
  const goOn = (page: string) => () => isChanged ? say(t("save-first"), "bad") : goTo(page, draft.orderId);
  return (
    <section className="basket" aria-live="polite">
      <div>
        <div className="basket-head">
          <button type="button" className="quiet round" aria-label={t("back")} onClick={leave}>←</button>
          <div><h1>{titleIn(draft)}</h1><small>{[waiter && t("served-by", { name: waiter }), address].filter(part => part).join(" · ")}</small></div>
        </div>
        {!hasTables() && draft.isNew && places.some(place => place === draft.channel) && (
          <div className="groups basket-choice">{places.map(place => <button key={place} type="button" aria-pressed={place === draft.channel} onClick={() => { draft.channel = place; keepDrafts(); draw(); }}>{t(place)}</button>)}</div>
        )}
      </div>
      <ul className="lines">{lines.map(line => <LineRow key={line.lineId} draft={draft} line={line} draw={draw} open={() => setOpen(line)} />)}</ul>
      {lines.length === 0 && <p className="empty">{t("order-empty")}</p>}
      <div className="basket-foot">
        <p className="total"><span>{t("total")}</span><strong>{rupees(totalOf(lines))}</strong></p>
        <div className={draft.isNew ? "alone" : "pair"}>
          <ActionButton className={isChanged || draft.isNew ? "main" : undefined} disabled={lines.length === 0 || !isChanged} run={() => saveOrder(draft, draw, leave)}>{t(isSent() ? "send-order" : "save-order")}</ActionButton>
          {!draft.isNew && <button type="button" className={isChanged ? undefined : "main"} disabled={lines.length === 0} onClick={goOn("pay")}>{t("pay")}</button>}
        </div>
        {!draft.isNew && (
          <div className={hasTables() ? "pair" : "alone"}>
            {hasTables() && <button type="button" onClick={goOn("join")}>{t("move")}</button>}
            <button type="button" onClick={() => openCancel(draft, leave)}>{t("cancel-order")}</button>
          </div>
        )}
      </div>
      {open && <LineSheet draft={draft} line={open} onClose={() => { setOpen(null); draw(); }} />}
    </section>
  );
}

function LineRow({ draft, line, draw, open }: { draft: Draft; line: Line; draw: () => void; open: () => void }) {
  // Only for what was not sent yet. Taking away what the kitchen may have begun needs more than a tap.
  const step = (by: number) => () => {
    const quantity = (toThousandths(line.quantity) ?? 0) + by * 1000;
    if (quantity > 0) changeLine(draft, line.lineId, { quantity: count(quantity / 1000) }); else removeLine(draft, line.lineId);
    draw();
  };
  return (
    <li className={line.isNew || draft.edited[line.lineId] ? "new" : undefined}>
      <button type="button" onClick={open}>
        <span className="line-count">{count(line.quantity)}</span>
        <span className="line-name">{line.name}
          {line.attributes?.note && <small>{line.attributes.note}</small>}
          {line.isNew && <small>{rupees(lineTotal(line))} · <span className="is-new">{t("new-line")}</span></small>}
          {line.isNew && isSoldOut(line, { sizeId: line.variantId }) && <small className="is-gone">{t("sold-out")}</small>}
        </span>
        {!line.isNew && <span className="line-total">{rupees(lineTotal(line))}</span>}
      </button>
      {line.isNew && (
        <div className="line-steps" dir="ltr">
          <button type="button" aria-label={`${t("less")}: ${line.name}`} onClick={step(-1)}>−</button>
          <button type="button" aria-label={`${t("more")}: ${line.name}`} onClick={step(1)}>+</button>
        </div>
      )}
    </li>
  );
}
