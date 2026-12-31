// A report as a file for Excel, in the language of the reader.

import { database } from "../shared/engine";
import { t } from "../shared/words";
import { cellText, columnsOf, columnTitle, isNumber, isSummed, reportTitle, type Table } from "./table";
import { type Cell, writeWorkbook } from "./workbook";

export function downloadReport(name: string, from: string, to: string, table: Table): void {
  const columns = columnsOf(table);

  // Otherwise nobody could tell such a file from one with real sales.
  const title = database()?.isTest ? `${t("environment.sandbox")} ${reportTitle(name)}` : reportTitle(name);
  const summed = columns.flatMap((column, i) => isSummed(column) ? [i] : []);
  const file = writeWorkbook({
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
  const link = document.createElement("a");
  link.href = URL.createObjectURL(file);
  link.download = `${title.replace(/[\\/:*?"<>|]/g, " ")} ${from === to ? from : `${from} - ${to}`}.xlsx`;
  link.click();

  // The browser may still be reading it.
  setTimeout(() => URL.revokeObjectURL(link.href), 60_000);
}
