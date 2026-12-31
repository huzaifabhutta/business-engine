import { useState } from "react";
import { lineTotal, rupees, toPaisa } from "@pages/shared/amounts.js";
import { Field, Form, SendButton } from "@screens/shared/Form";
import { Sheet } from "@screens/shared/Sheet";
import { Stepper } from "@screens/shared/Stepper";
import { isSoldOut } from "../../Pages/data.js";
import { createLine } from "../../Pages/draft.js";
import { type Item, type Modifier, t } from "../connection";
import type { Line } from "../orders/order";

interface ItemSheetProps {
  item: Item;

  /** What can be added to it. */
  modifiers: Modifier[];
  onAdd: (line: Line) => void;
  onClose: () => void;
}

/** Which size of an item, what is added to it, how many, and a note for the kitchen. */
export function ItemSheet({ item, modifiers, onAdd, onClose }: ItemSheetProps) {
  const [sizeId, setSizeId] = useState(() => item.sizes.find(size => !isSoldOut(item, size))?.sizeId);
  const [chosen, setChosen] = useState<string[]>([]);
  const [quantity, setQuantity] = useState(1);
  const [note, setNote] = useState("");
  const size = item.sizes.find(one => one.sizeId === sizeId);
  if (!size) return null;
  const create = () => createLine(item, size, modifiers.filter(one => chosen.includes(one.extraId)), quantity, note.trim()) as Line;
  return (
    <Sheet title={item.name} onClose={onClose}>
      <Form onSend={async () => { onAdd(create()); onClose(); }}>
        {item.sizes.length > 1 && (
          <fieldset>
            <legend>{t("size")}</legend>
            <div className="segments">
              {item.sizes.map(one => {
                const isGone = isSoldOut(item, one);
                return (
                  <label key={one.sizeId}><input type="radio" name="size" checked={one === size} disabled={isGone} onChange={() => setSizeId(one.sizeId)} />
                    <span>{one.name}<small>{isGone ? t("sold-out") : rupees(toPaisa(one.price) ?? 0)}</small></span></label>
                );
              })}
            </div>
          </fieldset>
        )}
        {modifiers.length > 0 && (
          <fieldset>
            <legend>{t("extras")}</legend>
            <div className="segments">
              {modifiers.map(({ extraId, name, price }) => (
                <label key={extraId}><input type="checkbox" checked={chosen.includes(extraId)} onChange={event => setChosen(event.target.checked ? [...chosen, extraId] : chosen.filter(id => id !== extraId))} />
                  <span>{name}{(toPaisa(price) ?? 0) > 0 && <small>{rupees(toPaisa(price) ?? 0, "+ ")}</small>}</span></label>
              ))}
            </div>
          </fieldset>
        )}
        <Field label={t("note")}><input maxLength={200} placeholder={t("note-example")} autoComplete="off" value={note} onChange={event => setNote(event.target.value)} /></Field>
        <div className="sheet-foot">
          <Stepper count={quantity} less={() => setQuantity(Math.max(1, quantity - 1))} more={() => setQuantity(quantity + 1)} />
          <SendButton>{t("add")} · {rupees(lineTotal(create()))}</SendButton>
        </div>
      </Form>
    </Sheet>
  );
}
