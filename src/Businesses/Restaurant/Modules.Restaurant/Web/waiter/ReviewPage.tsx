import { useState } from "react";
import { count, lineTotal, rupees, toPaisa, toThousandths } from "@pages/shared/amounts.js";
import { ActionButton, Check, Field, Form, SendButton } from "@screens/shared/Form";
import { Sheet } from "@screens/shared/Sheet";
import { data, extrasOf, hasTables, isSoldOut, totalOf } from "../../Pages/data.js";
import { changeLine, createLine, keepDrafts, removeLine } from "../../Pages/draft.js";
import { type Category, type Modifier, type RoomWord, t } from "../connection";
import { isSent, saveOrder } from "./approve";
import { Head } from "./Head";
import { type Draft, goTo, itemOf, type Line, titleIn, useOrder } from "./order";
import { Steps } from "./Steps";

// What guests say most. Everything else is typed.
const forFood: RoomWord[] = ["note-example", "quick.no-chilli", "quick.well-done", "quick.parcel"];
const forDrinks: RoomWord[] = ["quick.less-sugar", "quick.no-ice", "quick.with-food"];

// Only the name of a category tells it. If it is wrong, the wish can still be typed.
const drinks = /drink|beverage|juice|tea|chai|coffee|shake|lassi|dessert|sweet|ice|مشروب|چائے|جوس|میٹھ|لسی/i;

const places = ["dine-in", "takeaway"] as const;

/** What is new, before the kitchen gets it. */
export function ReviewPage({ orderId }: { orderId: string }) {
  const { draft, draw } = useOrder(orderId);
  const [open, setOpen] = useState<Line | null>(null);
  if (!draft) return null;
  const lines = draft.added;
  return (
    <div className="hand">
      <Head title={titleIn(draft)} back={() => goTo("choose", orderId)}><small>{rupees(totalOf(lines))}</small></Head>
      <div className="hand-body">
        {!hasTables() && draft.isNew && places.some(place => place === draft.channel) && (
          <div className="hand-places">{places.map(place => <button key={place} type="button" aria-pressed={place === draft.channel} onClick={() => { draft.channel = place; keepDrafts(); draw(); }}>{t(place)}</button>)}</div>
        )}
        {lines.map(line => <NewLine key={line.lineId} draft={draft} line={line} draw={draw} open={() => setOpen(line)} />)}
        {lines.length === 0 && <p className="hand-note">{t("waiter.nothing-new")}</p>}
      </div>
      <div className="hand-foot">
        <div className="hand-actions">
          <button type="button" onClick={() => goTo("choose", orderId)}>{t("show-menu")}</button>
          <ActionButton className="main" disabled={lines.length === 0} run={() => saveOrder(draft, () => goTo("order", orderId))}>{t(isSent() ? "waiter.send" : "save-order")}</ActionButton>
        </div>
      </div>
      {open && <WishSheet draft={draft} line={open} onClose={() => { setOpen(null); draw(); }} />}
    </div>
  );
}

const wishesOf = (line: Line): string[] => (line.attributes?.note ?? "").split(", ").filter(wish => wish);

function setNote(draft: Draft, line: Line, note: string): void {
  const { note: _, ...others } = line.attributes ?? {};
  const attributes = note ? { ...others, note } : others;
  changeLine(draft, line.lineId, { attributes: Object.keys(attributes).length > 0 ? attributes : null });
}

function NewLine({ draft, line, draw, open }: { draft: Draft; line: Line; draw: () => void; open: () => void }) {
  const quantity = toThousandths(line.quantity) ?? 0;
  const step = (by: number) => () => {
    if (quantity + by > 0) changeLine(draft, line.lineId, { quantity: count((quantity + by) / 1000) }); else removeLine(draft, line.lineId);
    draw();
  };
  const category = (data.groups as Category[]).find(group => group.groupId === itemOf(line.itemId)?.groupId);
  const quick = (drinks.test(`${category?.name} ${category?.secondName ?? ""}`) ? forDrinks : forFood).map(key => t(key));
  const wishes = wishesOf(line);
  const typed = wishes.filter(wish => !quick.includes(wish)).join(", ");
  const toggle = (wish: string) => {
    setNote(draft, line, (wishes.includes(wish) ? wishes.filter(one => one !== wish) : [...wishes, wish]).join(", "));
    draw();
  };
  return (
    <section className="new-line">
      <div>
        <p><strong><bdi>{line.name}</bdi></strong><small>{rupees(lineTotal(line))}{typed && <> · <bdi>{typed}</bdi></>}</small>
          {isSoldOut(line, { sizeId: line.variantId }) && <small className="is-gone">{t("sold-out")}</small>}</p>
        <Steps count={count(line.quantity)} name={line.name} less={step(-1000)} more={step(1000)} />
      </div>
      <div className="wishes">
        {quick.map(wish => <button key={wish} type="button" aria-pressed={wishes.includes(wish)} onClick={() => toggle(wish)}>{wish}</button>)}
        <button type="button" onClick={open}>{t("waiter.more")}</button>
      </div>
    </section>
  );
}

/** Anything else that guests wish, and what is added for money. */
function WishSheet({ draft, line, onClose }: { draft: Draft; line: Line; onClose: () => void }) {
  const item = itemOf(line.itemId);
  const size = item?.sizes.find(one => one.sizeId === line.variantId);
  const offered = (data.extras as Modifier[]).filter(extra => extra.isActive && item && extra.groupIds.includes(item.groupId));
  const chosen: string[] = extrasOf(line);
  return (
    <Sheet title={line.name} onClose={onClose}>
      <Form onSend={async values => {
        const note = values.text("note");
        if (item && size && offered.length > 0) {
          const { lineId: _, quantity: __, ...change } = createLine(item, size, offered.filter(extra => values.isOn(extra.extraId)), 1, note) as Line;
          changeLine(draft, line.lineId, change);
        } else setNote(draft, line, note);
        onClose();
      }}>
        {size && offered.length > 0 && (
          <fieldset>
            <legend>{t("extras")}</legend>
            {offered.map(extra => <Check key={extra.extraId} name={extra.extraId} defaultChecked={chosen.includes(extra.extraId)}>{extra.name}{toPaisa(extra.price) ? ` · ${rupees(toPaisa(extra.price) ?? 0, "+ ")}` : ""}</Check>)}
          </fieldset>
        )}
        <Field label={t("note")}><input name="note" maxLength={200} autoComplete="off" defaultValue={line.attributes?.note ?? ""} /></Field>
        <SendButton>{t("save")}</SendButton>
      </Form>
    </Sheet>
  );
}
