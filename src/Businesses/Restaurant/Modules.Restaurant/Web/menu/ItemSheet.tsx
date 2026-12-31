import { useState } from "react";
import { count, fromPaisa, toPaisa } from "@pages/shared/amounts.js";
import { secondNameOf } from "@pages/shared/parts.js";
import { newId, send as sendToEngine } from "@screens/shared/engine";
import { Check, Field, Form, SendButton } from "@screens/shared/Form";
import { say } from "@screens/shared/messages";
import { Sheet } from "@screens/shared/Sheet";
import { usePresentation } from "@screens/items/usePresentation";
import { data } from "../../Pages/data.js";
import { type Item, send, t } from "../connection";
import { categories, items, nextPosition, seesCosts, taxCategories } from "./state";

interface ItemSheetProps {
  item: Item | null;

  /** The category for a new item. */
  groupId: string | null;
  costs: Map<string, string>;
  onClose: () => void;
  onSaved: () => Promise<unknown>;
}

/** What somebody typed for one size. */
interface Line { sizeId: string; name: string; price: string; cost: string }

const plain = (amount: string | undefined) => amount === undefined ? "" : count(amount);
const read = (typed: string): number | null => {
  const paisa = toPaisa(typed.replaceAll(",", ""));
  return paisa !== null && paisa >= 0 ? paisa : null;
};

export function ItemSheet({ item, groupId, costs, onClose, onSaved }: ItemSheetProps) {
  // The same ID for each try, so that a second one never adds a second item.
  const [itemId] = useState(() => item?.itemId ?? newId());
  const [lines, setLines] = useState<Line[]>(() => item?.sizes.map(s => ({ sizeId: s.sizeId, name: s.name ?? "", price: plain(s.price), cost: plain(costs.get(s.sizeId)) })) ?? [emptyLine()]);
  const change = (sizeId: string, next: Partial<Line>) => setLines(lines.map(line => line.sizeId === sizeId ? { ...line, ...next } : line));
  const presentation = usePresentation(item?.itemId ?? null);
  const allTaxCategories = [...new Set([...item ? [item.taxCategory] : [], ...taxCategories()])];
  return (
    <Sheet title={item?.name ?? t("new-dish")} onClose={onClose}>
      <Form onSend={async values => {
        const prices = lines.map(line => read(line.price));
        const typedCosts = lines.map(line => line.cost.trim() === "" ? null : read(line.cost));
        if (prices.includes(null) || lines.some((line, i) => line.cost.trim() !== "" && typedCosts[i] === null)) return say(t("price-wrong"), "bad");
        await sendToEngine("SaveItem", { item: {
          itemId, code: values.text("code"), name: values.text("name"), unit: item?.unit ?? "piece", taxCategory: values.text("tax-category"),

          // The engine treats a price below that of the item as a discount, so the item has the lowest of all sizes.
          price: fromPaisa(Math.min(...prices as number[])), priceBasis: values.isOn("includes-tax") ? "IncludesTax" : "ExcludesTax",
          isStockTracked: item?.isStockTracked ?? false, isActive: true, attributes: { ...item?.attributes, "second-name": values.text("second-name") },
        } });
        const group = values.text("group");
        await send("restaurant.SaveDish", { dish: {
          itemId, groupId: group, position: item?.groupId === group ? item.position : nextPosition(items().filter(i => i.groupId === group)), isActive: item === null || values.isOn("active"),
          sizes: lines.map((line, i) => ({ sizeId: line.sizeId, name: line.name.trim() || null, price: fromPaisa(prices[i]!) })),
        } });

        // An empty cost is not zero: nobody knows it.
        const newCosts = lines.flatMap(({ sizeId }, i) => {
          const before = costs.get(sizeId);
          return typedCosts[i] === (before === undefined ? null : toPaisa(before)) ? [] : [{ sizeId, cost: typedCosts[i] == null ? null : fromPaisa(typedCosts[i]) }];
        });
        if (seesCosts() && newCosts.length > 0) await send("restaurant.SaveCosts", { itemId, costs: newCosts });
        await presentation.save(itemId);
        await onSaved();
        onClose();
        say(t("saved"));
      }}>
        <Field label={t("name")}><input name="name" required maxLength={60} defaultValue={item?.name} autoComplete="off" /></Field>
        <Field label={t("second-name")}><input name="second-name" maxLength={60} defaultValue={secondNameOf(item) ?? ""} autoComplete="off" dir="auto" /></Field>
        <div className="pair">
          <Field label={t("part")}>
            <select name="group" defaultValue={item?.groupId ?? groupId ?? undefined}>{categories().map(c => <option key={c.groupId} value={c.groupId}>{c.name}</option>)}</select>
          </Field>
          <Field label={t("code")}><input name="code" required maxLength={20} defaultValue={item?.code ?? nextCode()} autoComplete="off" dir="ltr" /></Field>
        </div>
        <fieldset>
          <legend>{t("sizes")}</legend>
          <div className="sizes">
            {lines.map(line => (
              <div key={line.sizeId} className="size-row">
                <input maxLength={60} value={line.name} placeholder={t("size")} aria-label={t("size")} autoComplete="off" onChange={event => change(line.sizeId, { name: event.target.value })} />
                <input required inputMode="decimal" dir="ltr" maxLength={12} value={line.price} placeholder="0" aria-label={t("price")} autoComplete="off" onChange={event => change(line.sizeId, { price: event.target.value })} />
                <button type="button" className="quiet round" aria-label={t("remove")} disabled={lines.length === 1} onClick={() => setLines(lines.filter(l => l !== line))}>✕</button>
                {seesCosts() && (
                  <label className="cost">
                    <span>{t("cost")}{marginOf(line)}</span>
                    <input inputMode="decimal" dir="ltr" maxLength={12} value={line.cost} autoComplete="off" onChange={event => change(line.sizeId, { cost: event.target.value })} />
                  </label>
                )}
              </div>
            ))}
          </div>
          <small>{t("sizes-hint")}</small>
          {seesCosts() && <small>{t("cost-hint")}</small>}
          <button type="button" onClick={() => setLines([...lines, emptyLine()])}>{t("add-size")}</button>
        </fieldset>
        <div className="pair">
          <Field label={t("tax-category")}><select name="tax-category" defaultValue={item?.taxCategory}>{allTaxCategories.map(c => <option key={c}>{c}</option>)}</select></Field>
          <Check name="includes-tax" defaultChecked={item?.includesTax ?? false}>{t("includes-tax")}</Check>
        </div>
        {presentation.fields}
        {item && <Check name="active" defaultChecked={item.isActive}>{t("is-shown")}</Check>}
        <SendButton>{t("save")}</SendButton>
      </Form>
    </Sheet>
  );
}

const emptyLine = (): Line => ({ sizeId: newId(), name: "", price: "", cost: "" });

/** The part of the price that remains, as in the report. Nothing before both are typed. */
function marginOf({ price, cost }: Line): string {
  const [sold, spent] = [read(price), cost.trim() === "" ? null : read(cost)];
  return sold && spent !== null ? ` · ${t("menu.margin", { percent: Math.round((sold - spent) / sold * 100) })}` : "";
}

function nextCode(): string {
  const codes = Array.from(data.items.values() as Iterable<Item>, item => item.code);
  return String(Math.max(0, ...codes.filter(code => /^\d{1,6}$/.test(code)).map(Number)) + 1);
}
