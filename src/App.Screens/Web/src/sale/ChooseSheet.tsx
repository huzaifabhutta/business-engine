import { useState } from "react";
import { rupees } from "../../../Pages/shared/amounts.js";
import { Form, SendButton } from "../shared/Form";
import { Sheet } from "../shared/Sheet";
import { t } from "../shared/words";
import { add } from "./basket";
import { type Entry, nameOf, paisa, priceOf } from "./offer";

/** Which one of an item, what to add to it, and how many. */
export function ChooseSheet({ entry, onClose }: { entry: Entry; onClose: () => void }) {
  const [variantId, setVariantId] = useState(entry.variants.find(v => !v.isSoldOut)?.variantId ?? null);
  const [optionIds, setOptionIds] = useState<string[]>([]);
  const [quantity, setQuantity] = useState(1);
  const variant = entry.variants.find(v => v.variantId === variantId);
  const options = entry.options.filter(o => optionIds.includes(o.optionId));
  if (!variant) return null;
  const price = priceOf(variant, options);
  return (
    <Sheet title={entry.name} onClose={onClose}>
      <Form onSend={async () => {
        add({ itemId: entry.itemId, variantId, optionIds: options.map(o => o.optionId), name: nameOf(entry, variant, options), quantity, price });
        onClose();
      }}>
        {entry.variants.length > 1 && (
          <fieldset>
            <legend>{t("sale.variant")}</legend>
            <div className="segments">
              {entry.variants.map(v => (
                <label key={v.variantId}>
                  <input type="radio" name="variant" checked={v.variantId === variantId} disabled={v.isSoldOut} onChange={() => setVariantId(v.variantId)} />
                  <span>{v.name}<small>{v.isSoldOut ? t("sale.unavailable") : rupees(paisa(v.price))}</small></span>
                </label>
              ))}
            </div>
          </fieldset>
        )}
        {entry.options.length > 0 && (
          <fieldset>
            <legend>{t("sale.options")}</legend>
            <div className="segments">
              {entry.options.map(o => (
                <label key={o.optionId}>
                  <input type="checkbox" checked={optionIds.includes(o.optionId)} onChange={event => setOptionIds(event.target.checked ? [...optionIds, o.optionId] : optionIds.filter(id => id !== o.optionId))} />
                  <span>{o.name}{paisa(o.price) > 0 && <small>{rupees(paisa(o.price), "+ ")}</small>}</span>
                </label>
              ))}
            </div>
          </fieldset>
        )}
        <div className="sheet-foot">
          <div className="stepper" dir="ltr">
            <button type="button" aria-label={t("less")} disabled={quantity === 1} onClick={() => setQuantity(quantity - 1)}>−</button>
            <output className="amount">{quantity}</output>
            <button type="button" aria-label={t("more")} onClick={() => setQuantity(quantity + 1)}>+</button>
          </div>
          <SendButton>{t("add")} · {rupees(price * quantity)}</SendButton>
        </div>
      </Form>
    </Sheet>
  );
}
