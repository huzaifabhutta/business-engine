// Finding a sale again, to print its receipt once more or to pay something back.

import { type ReactNode, useEffect, useRef, useState } from "react";
import { count, rupees, toThousandths } from "../../../Pages/shared/amounts.js";
import { nameOf } from "../../../Pages/shared/names.js";
import { type Answer, ask, may, type Site } from "../shared/engine";
import { useChanges } from "../shared/changes";
import { sayProblem } from "../shared/messages";
import { Sheet } from "../shared/Sheet";
import { dateAndTime } from "../shared/text";
import { useAnswer } from "../shared/useAnswer";
import { t, type Word } from "../shared/words";
import { paisa } from "./payment";
import { showReceipt } from "./receipt";
import { ReturnSheet } from "./ReturnSheet";

export type Sale = Answer<"ListSales">[number];

export interface SalesOptions {
  /** Whether receipts can be given out again. */
  hasReceipts?: boolean;

  /** The day to begin with. At the counter, no day means the one that is open. An owner wants the last one with a sale. */
  findDay?: (() => Promise<string>) | null;
}

const isReturn = (sale: Sale): boolean => sale.kind === "CreditNote";
const placeOf = (sale: Sale): string => (sale.notes ?? []).map(note => `${t(`receipt.${note.label}` as Word)} ${note.value}`).join(", ");
const amountOf = (sale: Sale): string => rupees((isReturn(sale) ? -1 : 1) * paisa(sale.total));
const methodsOf = (sale: Sale): string => [...new Set(sale.payments.map(p => t(`method.${p.method}`)))].join(", ");

/** What of a line was not paid back yet, in thousandths. */
export const leftOf = (line: Sale["lines"][number]): number => (toThousandths(line.quantity) ?? 0) - (toThousandths(line.returned) ?? 0);

// The credit note of an invoice that nobody paid gave nothing back.
function signOf(sale: Sale, sales: Sale[]): string | null {
  const state = isReturn(sale) ? sales.find(one => one.documentId === sale.originalDocumentId)?.state : sale.state;
  return state === "Cancelled" ? t("bills.cancelled") : state === "Due" ? t("pay.awaiting") : isReturn(sale) ? t("bills.return") : null;
}

export function SalesPage({ site, hasReceipts = true, findDay = null }: { site: Site } & SalesOptions) {
  const [day, setDay] = useState<string | null>(null);
  const [text, setText] = useState("");
  const [open, setOpen] = useState<{ sale: Sale; isReturning: boolean } | null>(null);
  const isDayKnown = useRef(findDay === null);

  const [answer, readAgain] = useAnswer(async () => {
    let of = day;
    if (!isDayKnown.current && findDay) {
      of = await findDay();
      isDayKnown.current = true;
      setDay(of);
    }
    return { day: of, sales: await ask("ListSales", { businessDate: of }) };
  }, undefined, { about: day ?? "" });
  useChanges(change => change === null || /^(sale|receipt|order)\./.test(change) ? readAgain().catch(sayProblem) : null);

  // While another day is on its way, nobody should take the sales of the last one for it.
  const sales = answer?.day === day ? answer.sales : null;
  const typed = text.trim().toLowerCase();
  const found = sales?.filter(sale => [sale.invoiceNumber, placeOf(sale), nameOf(sale.operatorId) ?? "", ...sale.lines.map(line => line.name)].some(part => part.toLowerCase().includes(typed)));
  const close = () => setOpen(null);
  return (
    <section>
      <div className="filters">
        <input type="search" placeholder={t("bills.find")} aria-label={t("bills.find")} autoComplete="off" dir="auto" value={text} onChange={event => setText(event.target.value)} />
        {may("receipts.old") && <DateField label={t("bills.day")} value={day} onChange={setDay} />}
      </div>
      <div className="rows">
        {found?.length === 0 && <p className="empty">{t(sales?.length ? "bills.not-found" : "bills.none")}</p>}
        {found?.map(sale => <SaleRow key={sale.documentId} sale={sale} sign={signOf(sale, sales!)} open={() => setOpen({ sale, isReturning: false })} />)}
      </div>
      {open && !open.isReturning && <SaleSheet sale={open.sale} site={site} hasReceipts={hasReceipts} giveBack={() => setOpen({ ...open, isReturning: true })} onClose={close} />}
      {open?.isReturning && <ReturnSheet sale={open.sale} staff={site.staff} onClose={close} />}
    </section>
  );
}

/** A day, or none. The browser tells only of whole dates. */
function DateField({ label, value, onChange }: { label: string; value: string | null; onChange: (day: string | null) => void }) {
  const field = useRef<HTMLInputElement>(null);
  useEffect(() => { if (field.current && field.current.value !== (value ?? "")) field.current.value = value ?? ""; }, [value]);
  return <input ref={field} type="date" aria-label={label} defaultValue={value ?? ""} onChange={event => onChange(event.target.value || null)} />;
}

function SaleRow({ sale, sign, open }: { sale: Sale; sign: string | null; open: () => void }) {
  const place = placeOf(sale);
  const methods = methodsOf(sale);
  return (
    <button type="button" className="row bill" onClick={open}>
      <div>
        <strong dir="ltr">{sale.invoiceNumber}</strong>{sign && <> <span className="badge">{sign}</span></>}
        <small>{place && `${place} · `}<bdi>{dateAndTime(sale.completedAt)}</bdi> · {nameOf(sale.operatorId) ?? "–"}{methods && ` · ${methods}`}</small>
      </div>
      <strong>{amountOf(sale)}</strong>
    </button>
  );
}

function SaleSheet({ sale, site, hasReceipts, giveBack, onClose }: { sale: Sale; site: Site; hasReceipts: boolean; giveBack: () => void; onClose: () => void }) {
  // Nobody pays back what was never paid. An invoice of this kind is cancelled at its order.
  const isPaid = !sale.state || sale.state === "Paid";
  const canReturn = !isReturn(sale) && isPaid && site.isStation && sale.lines.some(line => leftOf(line) > 0);
  const lines: ReactNode = sale.lines.map(line => (
    <li key={line.lineId}>
      <span>{`${count(line.quantity)} × ${line.name}`}{(toThousandths(line.returned) ?? 0) > 0 && <small>{t("bills.returned", { count: count(line.returned) })}</small>}</span>
      <span>{rupees(paisa(line.total))}</span>
    </li>
  ));
  return (
    <Sheet title={<bdi>{sale.invoiceNumber}</bdi>} onClose={onClose}>
      <ul className="plain bill-lines">{lines}</ul>
      <p className="total"><span>{t("pay.total")}</span><strong>{amountOf(sale)}</strong></p>
      <div className="sheet-foot">
        {canReturn && <button type="button" className="danger" onClick={giveBack}>{t("bills.take-back")}</button>}
        {hasReceipts && <button type="button" className="main" onClick={() => { onClose(); showReceipt(sale.documentId, { home: "bills", isAgain: true }); }}>{t("bills.receipt-again")}</button>}
      </div>
    </Sheet>
  );
}
