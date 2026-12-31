// A report as a file for Excel, in the language of the reader.

import { database } from "../shared/engine";
import { t } from "../shared/words";
import { cellText, columnsOf, columnTitle, isNumber, isSummed, reportTitle, type Table } from "./table";
import { type Cell, type Sheet, writeWorkbook } from "./workbook";

/** Gives the reader a file. Its name is the title and the period. */
export function download(from: string, to: string, sheet: Sheet): void {
  const link = document.createElement("a");
  link.href = URL.createObjectURL(writeWorkbook(sheet));
  link.download = `${sheet.title.replace(/[\\/:*?"<>|]/g, " ")} ${from === to ? from : `${from} - ${to}`}.xlsx`;
  link.click();

  // The browser may still be reading it.
  setTimeout(() => URL.revokeObjectURL(link.href), 60_000);
}

/** Otherwise nobody could tell a file with test sales from one with real ones. */
export const titleOf = (title: string): string => database()?.isTest ? `${t("environment.sandbox")} ${title}` : title;

export function downloadReport(name: string, from: string, to: string, table: Table): void {
  const columns = columnsOf(table);
  const title = titleOf(reportTitle(name));
  const summed = columns.flatMap((column, i) => isSummed(column) ? [i] : []);
  download(from, to, {
    title, isRightToLeft: document.dir === "rtl",
    columns: columns.map(column => ({ title: columnTitle(column), kind: column.kind })),
    rows: table.rows.map(row => columns.map((column): Cell => {
      const value = row[column.place];
      if (value === null || value === undefined) return null;
      if (isNumber(column)) return Number(value);
      return column.kind === "Date" ? String(value) : cellText(value, column);
    })),
    sums: summed.length > 0 && table.rows.length > 1 ? { word: t("pay.total"), columns: summed } : null,
  });
}
