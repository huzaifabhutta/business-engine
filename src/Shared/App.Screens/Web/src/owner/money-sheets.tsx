// What an owner decides about settlements.

import { fromPaisa, rupees, toPaisa } from "../../../Pages/shared/amounts.js";
import { ActionButton, Field, Form, SendButton } from "../shared/Form";
import { say } from "../shared/messages";
import { Sheet } from "../shared/Sheet";
import { dayText } from "../shared/text";
import { send, t } from "./connection";
import { ArrivalText, type Expected, InvoiceText, type Method, money, type Received, type Settlements, termsText } from "./MoneyPage";

interface SheetProps {
  info: Settlements;
  method: Method;
  sites: { siteId: string; name: string }[];
  onClose: () => void;
  whenDone: () => Promise<void>;

  /** A settlement as it is now, after something was done. */
  find: (settlementId: string) => Received | undefined;
}

type AboutOne = SheetProps & { received: Received };

const ShownOthers = 20;
const Largest = 1e11;

/** People type amounts as they are printed, with commas. More than a billion is a mistake. */
function readAmount(text: string): number | null {
  const paisa = toPaisa(text.replaceAll(",", ""));
  return paisa === null || Math.abs(paisa) > Largest ? null : paisa;
}

/** A person decides. If nothing fits, the open payments with the nearest amount come first. */
export function DecideSheet({ received, info, sites, onClose, whenDone }: AboutOne) {
  const { settlementId, candidates } = received;
  const far = (one: Expected) => Math.abs((toPaisa(one.amount) ?? 0) - (toPaisa(received.amount) ?? 0));
  const others = info.expected.filter(one => one.status !== "Matched" && !candidates.some(c => c.documentId === one.documentId && c.position === one.position))
    .toSorted((one, other) => far(one) - far(other));
  const done = async () => {
    onClose();
    say(t("money.saved"));
    await whenDone();
  };
  const choice = (one: Pick<Expected, "documentId" | "position" | "amount" | "siteId" | "invoiceNumber" | "date" | "reference">) => (
    <ActionButton key={`${one.documentId} ${one.position}`} className="row choice" run={async () => {
      await send("MatchSettlement", { settlementId, documentId: one.documentId, position: one.position });
      await done();
    }}><div><strong>{money(one.amount)}</strong><InvoiceText payment={one} sites={sites} /></div></ActionButton>
  );
  return (
    <Sheet title={money(received.amount)} onClose={onClose}>
      <p><ArrivalText received={received} /></p>
      {candidates.length > 0 && <section><h1>{t("money.which-bill")}</h1><div className="rows">{candidates.map(choice)}</div></section>}
      {others.length > 0 && (
        <details open={candidates.length === 0}><summary>{t("money.other-bills")}</summary><div className="rows">{others.slice(0, ShownOthers).map(choice)}</div></details>
      )}
      <Form onSend={async values => {
        await send("SetSettlementAside", { settlementId, reason: values.text("reason") });
        await done();
      }}>
        <Field label={t("money.what")} hint={t("money.what-hint")}><input name="reason" required minLength={3} maxLength={200} autoComplete="off" /></Field>
        <SendButton className="">{t("money.set-aside")}</SendButton>
      </Form>
    </Sheet>
  );
}

export function MatchedSheet({ received, onClose, whenDone, find }: AboutOne) {
  const { settlementId, payment, amount, matchedBy, lastDecision } = received;
  if (!payment) return null;
  const kept = (toPaisa(payment.amount) ?? 0) - (toPaisa(amount) ?? 0);
  return (
    <Sheet title={money(amount)} onClose={onClose}>
      <p><ArrivalText received={received} /></p>
      <dl>
        <dt>{t("money.bill")}</dt><dd><bdi>{payment.invoiceNumber}</bdi></dd>
        <dt>{t("column.BusinessDate")}</dt><dd><bdi>{dayText(payment.date)}</bdi></dd>
        <dt>{t("column.Amount")}</dt><dd>{money(payment.amount)}</dd>
        {kept !== 0 && <><dt>{t("money.kept")}</dt><dd>{rupees(kept)}</dd></>}
      </dl>
      <p className="hint">{matchedBy === "Person" || matchedBy === null ? t("money.by-person", { name: lastDecision?.person ?? "" }) : t(`money.by-${matchedBy}`)}</p>
      <ActionButton className="danger" run={async () => {
        await send("UndoSettlementMatch", { settlementId });
        onClose();
        await whenDone();

        // When only one other bill was possible, the money belongs to that one now.
        const now = find(settlementId)?.payment;
        say(now ? t("money.moved", { number: now.invoiceNumber }) : t("money.undone"));
      }}>{t("money.undo")}</ActionButton>
    </Sheet>
  );
}

export function AsideSheet({ received, onClose, whenDone }: AboutOne) {
  return (
    <Sheet title={money(received.amount)} onClose={onClose}>
      <p><ArrivalText received={received} /></p>
      <p><bdi>{received.lastDecision?.reason}</bdi></p>
      <p className="hint">{t("money.by-person", { name: received.lastDecision?.person ?? "" })}</p>
      <ActionButton run={async () => {
        await send("BringSettlementBack", { settlementId: received.settlementId });
        onClose();
        await whenDone();
      }}>{t("money.bring-back")}</ActionButton>
    </Sheet>
  );
}

/** For an owner who has no file. */
export function EnterSheet({ info, method, onClose, whenDone }: SheetProps) {
  return (
    <Sheet title={t("money.enter")} onClose={onClose}>
      <Form onSend={async values => {
        const amount = readAmount(values.text("amount"));
        if (amount === null) { say(t("refused:settlement.amount-missing"), "bad"); return; }
        await send("EnterSettlement", { method, date: values.text("date"), amount: fromPaisa(amount), reference: values.text("reference") || null });
        onClose();
        say(t("money.saved"));
        await whenDone();
      }}>
        <Field label={t("money.date")}><input name="date" type="date" required defaultValue={info.today} /></Field>
        <Field label={t("column.Amount")}><input name="amount" required inputMode="decimal" autoComplete="off" dir="ltr" /></Field>
        <Field label={t("money.reference")} hint={t("money.reference-hint")}><input name="reference" maxLength={60} autoComplete="off" dir="ltr" /></Field>
        <SendButton>{t("save")}</SendButton>
      </Form>
    </Sheet>
  );
}

export function TermsSheet({ info, method, onClose, whenDone }: SheetProps) {
  const now = info.terms[0] ?? { feePercent: "0", fixedFee: "0", normalDays: 3 };
  return (
    <Sheet title={t("money.terms")} onClose={onClose}>
      <p className="hint">{t("money.terms-hint")}</p>
      <Form onSend={async values => {
        const [fee, feePercent] = [readAmount(values.text("fixed")), values.text("percent")];
        if (fee === null || !/^\d{1,2}(\.\d{1,4})?$/.test(feePercent)) { say(t("refused:settlement.fee-invalid"), "bad"); return; }
        await send("SaveSettlementTerms", { method, startsOn: values.text("starts"), feePercent, fixedFee: fromPaisa(fee), normalDays: Number(values.text("days")) });
        onClose();
        say(t("money.saved"));
        await whenDone();
      }}>
        <Field label={t("money.starts")}><input name="starts" type="date" required defaultValue={info.today} /></Field>
        <div className="pair">
          <Field label={t("money.percent")}><input name="percent" required inputMode="decimal" autoComplete="off" dir="ltr" defaultValue={Number(now.feePercent)} /></Field>
          <Field label={t("money.fixed")}><input name="fixed" required inputMode="decimal" autoComplete="off" dir="ltr" defaultValue={Number(now.fixedFee)} /></Field>
        </div>
        <Field label={t("money.days")}><input name="days" type="number" required min={0} max={30} defaultValue={now.normalDays} /></Field>
        <SendButton>{t("save")}</SendButton>
      </Form>
      {info.terms.length > 0 && <ul className="plain">{info.terms.map(term => <li key={term.startsOn}>{termsText(term)}</li>)}</ul>}
    </Sheet>
  );
}
