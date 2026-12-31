// Brings in the file of a bank or wallet. A person sees how it was understood before anything is saved.

import { useRef, useState } from "react";
import { ActionButton, Field } from "../shared/Form";
import { say, sayProblem } from "../shared/messages";
import { Sheet } from "../shared/Sheet";
import { dayText } from "../shared/text";
import { type Answer, ask, send, t } from "./connection";
import { type Method, money } from "./MoneyPage";

type Preview = Answer<"ReadStatement">;
type Layout = Preview["layout"];
type Column = "dateColumn" | "amountColumn" | "referenceColumn";

const Largest = 5_000_000;
const orders = ["DayFirst", "MonthFirst"] as const;

interface ImportSheetProps { method: Method; onClose: () => void; whenDone: () => Promise<void> }

export function ImportSheet({ method, onClose, whenDone }: ImportSheetProps) {
  const [text, setText] = useState("");
  const [preview, setPreview] = useState<Preview | null>(null);

  // What was chosen last, also while the answer about it is on its way. Only the last answer counts.
  const [layout, setLayout] = useState<Layout | null>(null);
  const asked = useRef(0);
  const look = async (content: string, wanted: Layout | null) => {
    const mine = ++asked.current;
    const answer = await ask("ReadStatement", { method, text: content, layout: wanted });
    if (mine !== asked.current) return;
    setPreview(answer);
    setLayout(answer.layout);
  };
  const take = async (file: File | undefined) => {
    asked.current++;
    setPreview(null);
    if (!file) return;
    if (file.size > Largest) { say(t("refused:statement.too-long"), "bad"); return; }
    const bytes = new Uint8Array(await file.arrayBuffer());
    if (isSpreadsheet(bytes)) { say(t("money.excel"), "bad"); return; }
    const content = readText(bytes);
    setText(content);
    await look(content, null);
  };
  const change = (part: Partial<Layout>) => {
    if (!layout) return;
    const next = { ...layout, ...part };
    setLayout(next);
    look(text, next).catch(sayProblem);
  };
  const bringIn = async () => {
    const { added } = await send("ImportSettlements", { method, text, layout: layout! });
    onClose();
    say(t("money.imported", { count: added }));
    await whenDone();
  };
  const column = (name: Column, label: string, isOptional = false) => (
    <Field label={label}>
      <select value={layout?.[name] ?? ""} onChange={event => change({ [name]: event.target.value === "" ? null : Number(event.target.value) })}>
        {(isOptional || layout?.[name] === null) && <option value="">{t(isOptional ? "money.no-column" : "money.choose-column")}</option>}
        {preview?.headings.map((heading, index) => <option key={index} value={index}>{heading.trim() || t("money.column", { number: index + 1 })}</option>)}
      </select>
    </Field>
  );
  const added = preview ? preview.count - preview.known : 0;
  return (
    <Sheet title={t("money.import")} onClose={onClose}>
      <p className="hint">{t("money.import-hint")}</p>
      <Field label={t("money.file")}><input type="file" accept=".csv,.txt,text/csv,text/plain" onChange={event => { take(event.target.files?.[0]).catch(sayProblem); }} /></Field>
      {preview && layout && (
        <div className="fields">
          {column("dateColumn", t("money.date-column"))}
          <Field label={t("money.date-order")}>
            <select value={layout.dateOrder} onChange={event => change({ dateOrder: event.target.value as Layout["dateOrder"] })}>{orders.map(one => <option key={one} value={one}>{t(`money:${one}`)}</option>)}</select>
          </Field>
          {column("amountColumn", t("money.amount-column"))}
          {column("referenceColumn", t("money.reference-column"), true)}
          {preview.first.length > 0 && <FirstLines lines={preview.first} />}
          <Findings preview={preview} />
          <ActionButton className="main" disabled={added === 0 || layout !== preview.layout} run={bringIn}>{t("money.bring-in", { count: added })}</ActionButton>
        </div>
      )}
    </Sheet>
  );
}

const FirstLines = ({ lines }: { lines: Preview["first"] }) => (
  <div className="report">
    <table>
      <thead><tr><th>{t("money.date")}</th><th className="number">{t("column.Amount")}</th><th>{t("column.Reference")}</th></tr></thead>
      <tbody>{lines.map((line, index) => <tr key={index}><td><bdi>{dayText(line.date)}</bdi></td><td className="number">{money(line.amount)}</td><td><bdi>{line.reference ?? "–"}</bdi></td></tr>)}</tbody>
    </table>
  </div>
);

const Findings = ({ preview: { count, total, known, withoutAmount, problemCount, problems } }: { preview: Preview }) => (
  <ul className="plain">
    <li><strong>{t("money.found", { count, amount: money(total) })}</strong></li>
    {known > 0 && <li>{t("money.known", { count: known })}</li>}
    {withoutAmount > 0 && <li>{t("money.without-amount", { count: withoutAmount })}</li>}
    {problemCount > 0 && <li className="warning">{t("money.left-out", { count: problemCount })}<ul className="plain">{problems.map(({ number, problem }) => <li key={number}>{t(`money:${problem}`, { line: number })}</li>)}</ul></li>}
  </ul>
);

// An Excel file is a packed folder, or begins with the sign of the old format.
const isSpreadsheet = (bytes: Uint8Array): boolean => (bytes[0] === 0x50 && bytes[1] === 0x4b) || (bytes[0] === 0xd0 && bytes[1] === 0xcf);

function readText(bytes: Uint8Array): string {
  if (bytes[0] === 0xff && bytes[1] === 0xfe) return new TextDecoder("utf-16le").decode(bytes);
  if (bytes[0] === 0xfe && bytes[1] === 0xff) return new TextDecoder("utf-16be").decode(bytes);
  try { return new TextDecoder("utf-8", { fatal: true }).decode(bytes); } catch { return new TextDecoder("windows-1252").decode(bytes); }
}
