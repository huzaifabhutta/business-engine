// What stands in the table of a report, in words of the reader.

import { count, rupees, toPaisa, toThousandths } from "../../../Pages/shared/amounts.js";
import { nameOf } from "../../../Pages/shared/names.js";
import type { Answer } from "../shared/engine";
import { dayText } from "../shared/text";
import { isKnown, t, type Word } from "../shared/words";

export type Table = Answer<"RunReport">;
export type Column = Table["columns"][number];
export type Value = Table["rows"][number][number];

/** A column with its place in each row. */
export type Placed = Column & { place: number };

// These hold IDs, which mean nothing to a person. With several places, they come back as names.
const hiddenColumns = ["SiteId", "VariantId"];

export const columnsOf = ({ columns }: Table): Placed[] => columns.map((column, place) => ({ ...column, place })).filter(c => !hiddenColumns.includes(c.name));

export const isNumber = ({ kind }: Column): boolean => ["Money", "Quantity", "Percent", "Minutes"].includes(kind);

// One bill can have several items, so their numbers of bills say nothing together.
export const isSummed = ({ name, kind }: Column): boolean => name !== "OnBills" && (kind === "Money" || kind === "Quantity");

export const reportTitle = (name: string): string => isKnown(`report.${name}`) ? t(`report.${name}` as Word) : name;
export const columnTitle = ({ name }: Column): string => isKnown(`column.${name}`) ? t(`column.${name}` as Word) : name;

export function cellText(value: Value, { name, kind }: Column): string {
  if (value === null) return "–";
  const text = String(value);
  switch (kind) {
    case "Money": return rupees(toPaisa(text) ?? 0);
    case "Quantity": return many(text);
    case "Percent": return `${count(text)}%`;
    case "Minutes": return t("minutes", { count: count(text) });
    case "Date": return dayText(text);
    case "Person": return nameOf(text) ?? "–";
    case "Text": return wordOf(name, text);
  }
}

// Thousands are easier to read apart.
const many = (amount: string | number) => String(count(amount)).replace(/\B(?<!\.\d*)(?=(\d{3})+(?!\d))/g, ",");

function wordOf(column: string, text: string): string {
  if (column === "PaymentMethod") return t(`method.${text.split(".")[1]}` as Word);
  if (column === "Weekday") return t(`weekday.${text}` as Word);
  if (column === "Exception") return t(`exception.${text}` as Word);
  return column === "Channel" && isKnown(text) ? t(text as Word) : text;
}

/** Counted in whole paisa, or in thousandths. A quantity can be below zero after returns. */
export function sumOf(rows: Table["rows"], { place, kind }: Placed): number {
  const whole = (text: string) => kind === "Money" ? toPaisa(text) ?? 0 : text.startsWith("-") ? -(toThousandths(text.slice(1)) ?? 0) : toThousandths(text) ?? 0;
  return rows.reduce((all, row) => all + whole(String(row[place] ?? 0)), 0);
}

export const sumText = (rows: Table["rows"], column: Placed): string =>
  column.kind === "Money" ? rupees(sumOf(rows, column)) : many(sumOf(rows, column) / 1000);

// What a report is about. The first of these that it has stands above it.
const leads = ["Profit", "Net", "Total", "Amount", "NotReceived", "CancelledOrders", "Finished"];
const leadsOf: Record<string, string> = { Tax: "Tax", DailyClosing: "Expected" };

/** The column whose sum matters most, or null if no sum says anything. */
export function leadOf(report: string, table: Table): Placed | null {
  const columns = columnsOf(table).filter(isSummed);
  return [leadsOf[report], ...leads].map(name => columns.find(c => c.name === name)).find(c => c !== undefined) ?? null;
}

/** The column with this name. A report without it is a mistake in the program. */
export function columnNamed(table: Table, name: string): Placed {
  const column = columnsOf(table).find(c => c.name === name);
  if (!column) throw new Error(`The report has no column "${name}".`);
  return column;
}
