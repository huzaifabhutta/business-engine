// The menu as a file for Excel, and such a file as rows for the engine. Both have the same columns.

import { tell } from "@pages/shared/words.js";
import { secondNameOf } from "@pages/shared/parts.js";
import { download, titleOf } from "@screens/reports/export";
import type { SheetRow } from "@screens/reports/readWorkbook";
import type { MenuProblem, MenuRow, RoomWord } from "../connection";
import { t } from "../connection";
import { categories, items } from "./state";

type Column = MenuProblem["column"];

// The order in which people read it.
const words: Record<Column, RoomWord | "name" | "is-shown"> = {
  Category: "part", CategorySecondName: "menu.category-second-name", Code: "code", Name: "name", SecondName: "second-name", Size: "size", Price: "price", TaxCategory: "tax-category", IncludesTax: "includes-tax",
  IsActive: "is-shown",
};
const fields = {
  Category: "category", CategorySecondName: "categorySecondName", Code: "code", Name: "name", SecondName: "secondName", Size: "size", Price: "price", TaxCategory: "taxCategory", IncludesTax: "includesTax",
  IsActive: "isActive",
} as const satisfies Record<Column, keyof MenuRow>;
const columns = Object.keys(words) as Column[];

export const columnName = (column: Column): string => t(words[column]);

/** One row for each size. An empty menu gives a file with only the names of the columns, to be filled in. */
export async function exportMenu(): Promise<void> {
  const today = new Date().toLocaleDateString("en-CA");
  const yesOrNo = (is: boolean) => t(is ? "yes" : "no");
  download(today, today, {
    title: titleOf(t("menu")), isRightToLeft: document.dir === "rtl", sums: null,
    columns: columns.map(column => ({ title: columnName(column), kind: column === "Price" ? "Money" : "Text" })),
    rows: categories().flatMap(category => items().filter(item => item.groupId === category.groupId).flatMap(item => item.sizes.map(size => [
      category.name, category.secondName ?? null, item.code, item.name, secondNameOf(item), size.name ?? null, Number(size.price), item.taxCategory, yesOrNo(item.includesTax), yesOrNo(item.isActive),
    ]))),
  });
}

const clean = (title: string) => title.trim().toLowerCase();

/** Reads the names of the columns in both languages, in any order. Null if the first row has none of them. */
export function toRows(sheet: SheetRow[]): { rows: MenuRow[]; ignored: string[] } | null {
  const [head, ...body] = sheet;
  if (!head) return null;
  const found = head.cells.map(title => columns.find(column => ["en", "ur"].some(language => clean(tell(language, {}, words[column])) === clean(title))));
  if (!found.includes("Name") && !found.includes("Code")) return null;
  const rows = body.map(({ number, cells }) => {
    const row: MenuRow = { number };
    found.forEach((column, i) => { if (column && cells[i]) row[fields[column]] = cells[i]; });
    return row;
  });
  return { rows: rows.filter(row => Object.keys(row).length > 1), ignored: head.cells.filter((title, i) => title && !found[i]) };
}
