import { useState } from "react";
import { count, toThousandths } from "@pages/shared/amounts.js";
import { Field, Form, SendButton } from "@screens/shared/Form";
import { Sheet } from "@screens/shared/Sheet";
import { Stepper } from "@screens/shared/Stepper";
import { changeLine, removeLine } from "../../Pages/draft.js";
import { t } from "../connection";
import type { Draft, Line } from "./order";

/** Another quantity or note, or nothing of it any more. It is only sent with the order. */
export function LineSheet({ draft, line, onClose }: { draft: Draft; line: Line; onClose: () => void }) {
  const [quantity, setQuantity] = useState(toThousandths(line.quantity) ?? 1000);
  return (
    <Sheet title={line.name} onClose={onClose}>
      <Form onSend={async values => {
        const { note: before = "", ...others } = line.attributes ?? {};
        const note = values.text("note");
        const attributes = note ? { ...others, note } : others;
        const change: Partial<Line> = {};
        if (quantity !== toThousandths(line.quantity)) change.quantity = count(quantity / 1000);
        if (note !== before) change.attributes = Object.keys(attributes).length > 0 ? attributes : null;
        if (Object.keys(change).length > 0) changeLine(draft, line.lineId, change);
        onClose();
      }}>
        <Field label={t("note")}><input name="note" maxLength={200} defaultValue={line.attributes?.note ?? ""} autoComplete="off" /></Field>
        <Stepper count={count(quantity / 1000)} less={() => setQuantity(Math.max(1000, quantity - 1000))} more={() => setQuantity(quantity + 1000)} />
        <div className="pair">
          <button type="button" className="danger" onClick={() => { removeLine(draft, line.lineId); onClose(); }}>{t("remove")}</button>
          <SendButton>{t("change")}</SendButton>
        </div>
      </Form>
    </Sheet>
  );
}
