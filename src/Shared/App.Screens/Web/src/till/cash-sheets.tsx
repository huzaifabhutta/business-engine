// Everything that is entered about the cash of a drawer.

import { useState } from "react";
import { fromPaisa, rupees } from "../../../Pages/shared/amounts.js";
import { type Answer, codeOf, type Command, deviceId, send } from "../shared/engine";
import { Field, Form, SendButton } from "../shared/Form";
import { say } from "../shared/messages";
import { Sheet } from "../shared/Sheet";
import { t } from "../shared/words";
import { paisa, typedAmount } from "./payment";

type Day = Answer<"ReadOpenDay">;
export type Holder = Day["holders"][number];
export type Person = NonNullable<Day["held"]>[number];
export type MoveKind = Command<"MoveCash">["kind"];

const notes = [5000, 1000, 500, 100, 50, 20, 10, 5, 2, 1];
const sayWrong = () => say(t("cash.amount-wrong"), "bad");

const AmountInput = ({ name }: { name: string }) => <input name={name} required inputMode="decimal" autoComplete="off" dir="ltr" />;
const ReasonInput = () => <input name="reason" required maxLength={200} autoComplete="off" />;

export function MoveSheet({ kind, onSaved, onClose }: { kind: MoveKind; onSaved: () => Promise<unknown>; onClose: () => void }) {
  const isFloat = kind === "OpeningFloat";
  return (
    <Sheet title={t(`cash.${kind}`)} onClose={onClose}>
      <Form onSend={async values => {
        const amount = typedAmount(values.text("amount"));
        if (!amount) return sayWrong();
        await send("MoveCash", { holderId: deviceId(), kind, amount: fromPaisa(amount), reason: isFloat ? null : values.text("reason") });
        onClose();
        say(t("saved"));
        await onSaved();
      }}>
        <p className="hint">{t(`cash.${kind}-hint`)}</p>
        <Field label={t("cash.amount")}><AmountInput name="amount" /></Field>
        {!isFloat && <Field label={t("devices.reason")}><ReasonInput /></Field>}
        <SendButton>{t("save")}</SendButton>
      </Form>
    </Sheet>
  );
}

export function DrawerSheet({ onClose }: { onClose: () => void }) {
  return (
    <Sheet title={t("cash.open-drawer")} onClose={onClose}>
      <Form onSend={async values => { await send("OpenDrawer", { reason: values.text("reason") }); onClose(); }}>
        <p className="hint">{t("cash.open-drawer-hint")}</p>
        <Field label={t("devices.reason")}><ReasonInput /></Field>
        <SendButton>{t("cash.open-drawer")}</SendButton>
      </Form>
    </Sheet>
  );
}

/** Unlike a drawer, the person knows the amount already. So the counter sees it too, and enters what is really there. */
export function ReceiveSheet({ person, whenDone, onClose }: { person: Person; whenDone: () => Promise<unknown>; onClose: () => void }) {
  return (
    <Sheet title={t("cash.receive-from", { name: person.name })} onClose={onClose}>
      <Form onSend={async values => {
        const received = typedAmount(values.text("received"));
        if (!received) return sayWrong();
        try {
          const rest = paisa(await send("ReceiveCash", { userId: person.userId, held: person.amount, received: fromPaisa(received) }));
          say(rest === 0 ? t("cash.received-all", { amount: rupees(received), name: person.name }) : t("cash.received-part", { amount: rupees(received), rest: rupees(rest), name: person.name }));
          onClose();
        } catch (problem) {
          // The amount on this sheet is an old one.
          if (codeOf(problem) === "cash.held-changed") onClose();
          throw problem;
        } finally {
          await whenDone();
        }
      }}>
        <p className="hint">{t("cash.receive-hint")}</p>
        <p className="result-amount">{`${t("cash.held-amount")}: `}<bdi>{rupees(paisa(person.amount))}</bdi></p>
        <Field label={t("cash.received-amount")}><AmountInput name="received" /></Field>
        <SendButton>{t("cash.receive")}</SendButton>
      </Form>
    </Sheet>
  );
}

/** The total, or how many there are of each banknote and coin. */
export function CountSheet({ holder, before, onCounted, onClose }: { holder: Holder; before: number | undefined; onCounted: (amount: number) => void; onClose: () => void }) {
  const [total, setTotal] = useState(before === undefined ? "" : fromPaisa(before));
  const [pieces, setPieces] = useState<Record<number, string>>({});
  const change = (note: number, text: string) => {
    const next = { ...pieces, [note]: text };
    const counts = notes.map(one => /^\d{0,5}$/.test((next[one] ?? "").trim()) ? Number((next[one] ?? "").trim()) : NaN);
    const sum = counts.reduce((all, piece, i) => all + piece * notes[i]!, 0);
    setPieces(next);
    setTotal(Number.isNaN(sum) ? "" : String(sum));
  };
  return (
    <Sheet title={`${t("cash.count")}: ${holder.name}`} onClose={onClose}>
      <Form onSend={async () => {
        const amount = typedAmount(total);
        if (amount === null) return sayWrong();
        onCounted(amount);
        onClose();
      }}>
        <p className="hint">{t("cash.count-hint")}</p>
        <div className="count-notes">
          {notes.map(note => <label key={note}><span>{rupees(note * 100)} ×</span><input inputMode="numeric" autoComplete="off" dir="ltr" aria-label={rupees(note * 100)} value={pieces[note] ?? ""} onChange={event => change(note, event.target.value)} /></label>)}
        </div>
        <Field label={t("cash.counted-total")}><input required inputMode="decimal" autoComplete="off" dir="ltr" value={total} onChange={event => setTotal(event.target.value)} /></Field>
        <SendButton>{t("cash.count-done")}</SendButton>
      </Form>
    </Sheet>
  );
}
