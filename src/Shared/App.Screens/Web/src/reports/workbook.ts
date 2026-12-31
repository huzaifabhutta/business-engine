// Writes a table as a file for Excel. Such a file is a ZIP file with a few pages of XML in it, which needs no library.

import type { Column } from "./table";

export type Cell = string | number | null;

export interface Sheet {
  title: string;

  /** The first column stands on the right, as in Urdu. */
  isRightToLeft: boolean;
  columns: { title: string; kind: Column["kind"] }[];

  /** Numbers are numbers, days are texts such as "2026-12-28", and the rest is text. */
  rows: Cell[][];

  /** Which columns are added up below the table, and the word in front of them. */
  sums: { word: string; columns: number[] } | null;
}

const Head = 1;
const Text = 2;
const styles: Record<Column["kind"], number> = { Money: 3, Quantity: 4, Percent: 5, Minutes: 6, Date: 7, Text, Person: Text };

// A total looks like the cells above it, in bold.
const BoldFrom = 6;
const FirstDay = Date.UTC(1899, 11, 30);
const ADay = 86_400_000;

export function writeWorkbook(sheet: Sheet): Blob {
  const files: Record<string, string> = {
    "[Content_Types].xml": `<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/><Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/><Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/></Types>`,
    "_rels/.rels": `<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/></Relationships>`,
    "xl/workbook.xml": `<workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><sheets><sheet name="${escape(sheetName(sheet.title))}" sheetId="1" r:id="rId1"/></sheets></workbook>`,
    "xl/_rels/workbook.xml.rels": `<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/><Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/></Relationships>`,
    "xl/styles.xml": writeStyles(),
    "xl/worksheets/sheet1.xml": writeSheet(sheet),
  };
  const encoder = new TextEncoder();
  const parts = Object.entries(files).map(([name, text]) => ({ name: encoder.encode(name), content: encoder.encode(`<?xml version="1.0" encoding="UTF-8" standalone="yes"?>\n${text}`) }));
  return new Blob([zip(parts)], { type: "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" });
}

function writeSheet({ isRightToLeft, columns, rows, sums }: Sheet): string {
  const widths = columns.map(({ title, kind }, i) => {
    const longest = Math.max(title.length, ...rows.map(row => String(row[i] ?? "").length));
    return `<col min="${i + 1}" max="${i + 1}" width="${Math.min(50, Math.max(kind === "Date" || kind === "Money" ? 14 : 8, longest + 3))}" customWidth="1"/>`;
  });
  const row = (number: number, cells: string[]) => `<row r="${number}">${cells.join("")}</row>`;
  const data = [
    row(1, columns.map(({ title }, i) => writeText(`${letterOf(i)}1`, title, Head))),
    ...rows.map((values, n) => row(n + 2, columns.map(({ kind }, i) => writeCell(`${letterOf(i)}${n + 2}`, values[i] ?? null, kind)))),
  ];
  const last = rows.length + 1;
  if (sums) {
    const total = last + 1;
    data.push(row(total, columns.map(({ kind }, i) => {
      const at = `${letterOf(i)}${total}`;
      if (i === 0 && !sums.columns.includes(0)) return writeText(at, sums.word, Text + BoldFrom);
      if (!sums.columns.includes(i)) return "";

      // Added up as whole paisa or thousandths, because decimal numbers in a browser are not exact.
      const value = rows.reduce((sum, values) => sum + Math.round(Number(values[i] ?? 0) * 1000), 0) / 1000;
      return `<c r="${at}" s="${styles[kind] + BoldFrom}"><f>SUM(${letterOf(i)}2:${letterOf(i)}${last})</f><v>${value}</v></c>`;
    })));
  }

  return `<worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><sheetViews><sheetView workbookViewId="0"${isRightToLeft ? ` rightToLeft="1"` : ""}><pane ySplit="1" topLeftCell="A2" activePane="bottomLeft" state="frozen"/></sheetView></sheetViews><cols>${widths.join("")}</cols><sheetData>${data.join("")}</sheetData><pageSetup orientation="landscape" paperSize="9" fitToHeight="0"/></worksheet>`;
}

function writeCell(at: string, value: Cell, kind: Column["kind"]): string {
  if (value === null) return "";
  if (kind === "Date") return `<c r="${at}" s="${styles.Date}"><v>${(Date.parse(`${value}T00:00:00Z`) - FirstDay) / ADay}</v></c>`;
  return typeof value === "number" ? `<c r="${at}" s="${styles[kind]}"><v>${value}</v></c>` : writeText(at, value, Text);
}

// A text in the cell itself is never read as a formula, whatever a guest or an employee is called.
const writeText = (at: string, text: string, style: number) => `<c r="${at}" s="${style}" t="inlineStr"><is><t xml:space="preserve">${escape(text)}</t></is></c>`;

function writeStyles(): string {
  // "General" shows a whole number without a point after it, which no pattern for up to three decimals can.
  const formats = [0, 0, 49, 4, 0, 164, 0, 165];
  const plain = formats.map((format, i) => `<xf numFmtId="${format}" fontId="${i === Head ? 1 : 0}" fillId="0" borderId="0" xfId="0" applyNumberFormat="1" applyFont="1"/>`);
  const bold = formats.slice(Text).map(format => `<xf numFmtId="${format}" fontId="1" fillId="0" borderId="0" xfId="0" applyNumberFormat="1" applyFont="1"/>`);
  return `<styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><numFmts count="2"><numFmt numFmtId="164" formatCode="General&quot;%&quot;"/><numFmt numFmtId="165" formatCode="dd\\-mm\\-yyyy"/></numFmts><fonts count="2"><font><sz val="11"/><name val="Calibri"/></font><font><b/><sz val="11"/><name val="Calibri"/></font></fonts><fills count="2"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill></fills><borders count="1"><border/></borders><cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs><cellXfs count="${plain.length + bold.length}">${plain.join("")}${bold.join("")}</cellXfs></styleSheet>`;
}

function letterOf(column: number): string {
  const letter = String.fromCharCode(65 + column % 26);
  return column < 26 ? letter : letterOf(Math.floor(column / 26) - 1) + letter;
}

// Excel opens no sheet with one of these in its name, or with a longer one.
const sheetName = (title: string) => title.replace(/[\\/?*[\]:]/g, " ").slice(0, 31);

const escape = (text: string) => text.replace(/[\u0000-\u0008\u000b\u000c\u000e-\u001f\ufffe\uffff]/g, "").replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;").replace(/"/g, "&quot;");

interface Part { name: Uint8Array; content: Uint8Array }

// Stored as they are. A report is small, and every program reads that.
function zip(parts: Part[]): ArrayBuffer {
  const LocalHead = 30;
  const ListHead = 46;
  const EndHead = 22;
  const size = parts.reduce((sum, { name, content }) => sum + LocalHead + ListHead + 2 * name.length + content.length, EndHead);
  const bytes = new Uint8Array(size);
  const view = new DataView(bytes.buffer);
  let at = 0;
  const write = (values: [number, 2 | 4][]) => {
    for (const [value, length] of values) {
      if (length === 2) view.setUint16(at, value, true); else view.setUint32(at, value, true);
      at += length;
    }
  };
  const put = (data: Uint8Array) => { bytes.set(data, at); at += data.length; };

  // The names are UTF-8, and the time is the first that such a file knows.
  const facts = ({ name, content }: Part): [number, 2 | 4][] => [[20, 2], [0x0800, 2], [0, 2], [0, 2], [0x21, 2], [checksum(content), 4], [content.length, 4], [content.length, 4], [name.length, 2], [0, 2]];
  const starts = parts.map(part => {
    const start = at;
    write([[0x04034b50, 4], ...facts(part)]);
    put(part.name);
    put(part.content);
    return start;
  });
  const list = at;
  parts.forEach((part, i) => {
    write([[0x02014b50, 4], [20, 2], ...facts(part), [0, 2], [0, 2], [0, 2], [0, 4], [starts[i]!, 4]]);
    put(part.name);
  });
  write([[0x06054b50, 4], [0, 2], [0, 2], [parts.length, 2], [parts.length, 2], [at - list, 4], [list, 4], [0, 2]]);
  return bytes.buffer;
}

const table = Array.from({ length: 256 }, (_, n) => {
  let value = n;
  for (let bit = 0; bit < 8; bit++) value = value & 1 ? 0xedb88320 ^ (value >>> 1) : value >>> 1;
  return value >>> 0;
});

// CRC-32, which a ZIP file has for each part.
const checksum = (data: Uint8Array) => (data.reduce((sum, byte) => table[(sum ^ byte) & 0xff]! ^ (sum >>> 8), 0xffffffff) ^ 0xffffffff) >>> 0;
