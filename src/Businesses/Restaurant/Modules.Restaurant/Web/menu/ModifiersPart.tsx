import { useState } from "react";
import { count, fromPaisa, rupees, toPaisa } from "@pages/shared/amounts.js";
import { newId } from "@screens/shared/engine";
import { Check, Field, Form, SendButton } from "@screens/shared/Form";
import { say } from "@screens/shared/messages";
import { Sheet } from "@screens/shared/Sheet";
import { type Modifier, send, t } from "../connection";
import type { PartProps } from "./ItemsPart";
import { categories, modifiers, paisaOf } from "./state";

export function ModifiersPart({ readAgain }: PartProps) {
  const [open, setOpen] = useState<Modifier | "new" | null>(null);
  return (
    <>
      <div className="filters"><button type="button" className="main" onClick={() => setOpen("new")}>{t("new-extra")}</button></div>
      {modifiers().length === 0 ? <p className="empty">{t("menu.no-modifiers")}</p> : (
        <div className="report customers menu-table">
          <table>
            <thead><tr><th scope="col">{t("menu.modifier")}</th><th scope="col">{t("offered-with")}</th><th scope="col" className="number">{t("price")}</th></tr></thead>
            <tbody>
              {modifiers().map(m => (
                <tr key={m.extraId} className={m.isActive ? undefined : "off"}>
                  <th scope="row"><button type="button" className="link" onClick={() => setOpen(m)}>{m.name}</button>{!m.isActive && <span className="badge">{t("hidden")}</span>}</th>
                  <td className="wraps">{categories().filter(c => m.groupIds.includes(c.groupId)).map(c => c.name).join(", ")}</td>
                  <td className="number">{rupees(paisaOf(m.price))}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {open && <ModifierSheet modifier={open === "new" ? null : open} onClose={() => setOpen(null)} onSaved={readAgain} />}
    </>
  );
}

function ModifierSheet({ modifier, onClose, onSaved }: { modifier: Modifier | null; onClose: () => void; onSaved: () => Promise<void> }) {
  const [extraId] = useState(() => modifier?.extraId ?? newId());
  return (
    <Sheet title={modifier?.name ?? t("new-extra")} onClose={onClose}>
      <Form onSend={async values => {
        const price = toPaisa(values.text("price").replaceAll(",", ""));
        if (price === null || price < 0) return say(t("price-wrong"), "bad");
        await send("restaurant.SaveExtra", { extra: {
          extraId, name: values.text("name"), price: fromPaisa(price), isActive: values.isOn("active"), groupIds: categories().filter(c => values.isOn(c.groupId)).map(c => c.groupId),
        } });
        await onSaved();
        onClose();
        say(t("saved"));
      }}>
        <Field label={t("name")}><input name="name" required maxLength={60} defaultValue={modifier?.name} autoComplete="off" /></Field>
        <Field label={t("price")}><input name="price" required inputMode="decimal" dir="ltr" maxLength={12} placeholder="0" defaultValue={modifier ? count(modifier.price) : ""} autoComplete="off" /></Field>
        <fieldset>
          <legend>{t("offered-with")}</legend>
          <div className="segments">
            {categories().map(c => <label key={c.groupId}><input type="checkbox" name={c.groupId} defaultChecked={modifier?.groupIds.includes(c.groupId) ?? false} /><span>{c.name}</span></label>)}
          </div>
        </fieldset>
        <Check name="active" defaultChecked={modifier?.isActive ?? true}>{t("is-shown")}</Check>
        <SendButton>{t("save")}</SendButton>
      </Form>
    </Sheet>
  );
}
