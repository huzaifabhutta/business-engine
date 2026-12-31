import { useState } from "react";
import { count, rupees, toPaisa, toThousandths } from "@pages/shared/amounts.js";
import { colorOf, secondNameOf } from "@pages/shared/parts.js";
import { data, isShown, isSoldOut, totalOf } from "../../Pages/data.js";
import { addLine, changeLine, createLine, removeLine } from "../../Pages/draft.js";
import { type Category, type Item, type Size, t } from "../connection";
import { Head } from "./Head";
import { leaveMenu } from "./OrderPage";
import { type Draft, goTo, titleIn, useOrder } from "../orders/order";

/** The part of the menu that was open last on this device. */
let lastGroup: string | null = null;

/** The menu: one tap on a price adds one. The categories are below, where the thumb is. */
export function MenuPage({ orderId }: { orderId: string }) {
  const { draft, draw } = useOrder(orderId);
  const [text, setText] = useState<string | null>(null);
  if (!draft) return null;

  const items = (data.dishes as Item[]).filter(isShown);
  const groups = (data.groups as Category[]).filter(group => items.some(item => item.groupId === group.groupId));
  const group = groups.find(one => one.groupId === lastGroup) ?? groups[0];
  const words = (text ?? "").toLowerCase().split(/\s+/).filter(word => word);
  const found = words.length > 0
    ? items.filter(item => words.every(word => `${item.code} ${item.name} ${secondNameOf(item) ?? ""}`.toLowerCase().includes(word)))
    : items.filter(item => item.groupId === group?.groupId);
  const number = draft.added.reduce((sum, line) => sum + (toThousandths(line.quantity) ?? 0), 0) / 1000;
  return (
    <div className="hand">
      <Head title={titleIn(draft)} back={() => leaveMenu(draft)}>
        <button type="button" aria-pressed={text !== null} onClick={() => setText(text === null ? "" : null)}>{t("search")}</button>
      </Head>
      {text !== null && <input type="search" autoComplete="off" autoFocus placeholder={t("find-dish")} aria-label={t("find-dish")} value={text} onChange={event => setText(event.target.value)} />}
      <div className="hand-body">
        {found.map(item => <MenuItem key={item.itemId} item={item} color={colorOf(groups.find(one => one.groupId === item.groupId)?.color)} draft={draft} draw={draw} />)}
        {found.length === 0 && <p className="hand-note">{t(items.length > 0 ? "nothing-found" : "empty-menu")}</p>}
      </div>
      <div className="hand-foot">
        <div className="hand-groups">
          {groups.map(one => (
            <button key={one.groupId} type="button" className={colorOf(one.color).trim() || undefined} aria-pressed={one === group && words.length === 0}
              onClick={() => { lastGroup = one.groupId; setText(null); draw(); }}>{one.name}</button>
          ))}
        </div>
        <div className="hand-actions">
          <button type="button" className="dark between" disabled={number === 0} onClick={() => goTo("review", orderId)}>
            <span>{t("waiter.review", { count: count(number) })}</span><span>{rupees(totalOf(draft.added))}</span>
          </button>
        </div>
      </div>
    </div>
  );
}

function MenuItem({ item, color, draft, draw }: { item: Item; color: string; draft: Draft; draw: () => void }) {
  const mine = draft.added.filter(line => line.itemId === item.itemId);
  const number = mine.reduce((sum, line) => sum + (toThousandths(line.quantity) ?? 0), 0);
  const last = mine.at(-1);
  const less = () => {
    if (!last) return;
    const left = (toThousandths(last.quantity) ?? 0) - 1000;
    if (left > 0) changeLine(draft, last.lineId, { quantity: count(left / 1000) }); else removeLine(draft, last.lineId);
    draw();
  };
  const second = secondNameOf(item) as string | null;
  const priceButton = (size: Size) => {
    const isGone = isSoldOut(item, size);
    return (
      <button key={size.sizeId} type="button" className={color.trim() || undefined} disabled={isGone} aria-label={[item.name, size.name, isGone ? t("sold-out") : rupees(toPaisa(size.price) ?? 0)].filter(part => part).join(", ")}
        onClick={() => { addLine(draft, createLine(item, size, [], 1, "")); draw(); }}>
        {size.name && <small>{size.name}</small>}{isGone ? <small>{t("sold-out")}</small> : rupees(toPaisa(size.price) ?? 0)}
      </button>
    );
  };
  return (
    <div className={item.sizes.length > 2 ? "hand-item many" : "hand-item"}>
      <p><strong><bdi>{item.name}</bdi></strong>{second && <bdi className="other-name" lang="ur">{second}</bdi>}</p>
      <div>
        {number > 0 && <button type="button" className="hand-less" aria-label={`${t("less")}: ${item.name}`} onClick={less}>{count(number / 1000)}</button>}
        {item.sizes.map(priceButton)}
      </div>
    </div>
  );
}
