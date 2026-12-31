// Reads the first sheet of a file from Excel. Nothing in it is ever carried out, and formulas only count with their last result.

const MostBytes = 5_000_000;

// A small file can unpack to a huge one. No list that a person made comes near this.
const MostUnpacked = 60_000_000;

export class UnreadableFile extends Error {}

/** One text for each cell, or an empty one. The first row of the sheet has the number 1. */
export interface SheetRow { number: number; cells: string[] }

/** Rows that have something in them. Throws UnreadableFile if it is no such file. */
export async function readWorkbook(file: Blob): Promise<SheetRow[]> {
  if (file.size > MostBytes) throw new UnreadableFile("The file is too large.");
  try {
    const read = await openZip(new Uint8Array(await file.arrayBuffer()));
    const sheet = read(await firstSheet(read)), shared = read("xl/sharedStrings.xml");
    const texts = (parse(await shared)?.getElementsByTagNameNS("*", "si") ?? []) as Iterable<Element>;
    const page = parse(await sheet);
    if (!page) throw new UnreadableFile("There is no sheet in it.");
    return readRows(page, Array.from(texts, textOf));
  } catch (problem) {
    throw problem instanceof UnreadableFile ? problem : new UnreadableFile("This is no file from Excel.", { cause: problem });
  }
}

type Read = (name: string) => Promise<string | null>;

async function firstSheet(read: Read): Promise<string> {
  const [book, links] = await Promise.all([read("xl/workbook.xml"), read("xl/_rels/workbook.xml.rels")]);
  const sheet = parse(book)?.getElementsByTagNameNS("*", "sheet")[0];
  const id = sheet && Array.from(sheet.attributes).find(a => a.localName === "id")?.value;
  const target = Array.from(parse(links)?.getElementsByTagNameNS("*", "Relationship") ?? []).find(link => link.getAttribute("Id") === id)?.getAttribute("Target");
  if (!target) throw new UnreadableFile("There is no sheet in it.");
  return target.startsWith("/") ? target.slice(1) : `xl/${target}`;
}

function parse(text: string | null): Document | null {
  if (text === null) return null;
  const page = new DOMParser().parseFromString(text, "application/xml");
  if (page.getElementsByTagName("parsererror").length > 0) throw new UnreadableFile("A part of it is damaged.");
  return page;
}

/** All pieces of a text, but not how it is pronounced, which Japanese files have beside it. */
const textOf = (element: Element): string => Array.from(element.getElementsByTagNameNS("*", "t")).filter(part => (part.parentNode as Element).localName !== "rPh").map(part => part.textContent).join("");

function readRows(page: Document, texts: string[]): SheetRow[] {
  let before = 0;
  return Array.from(page.getElementsByTagNameNS("*", "row")).map(row => {
    const number = Number(row.getAttribute("r") ?? before + 1);
    before = number;
    const cells: string[] = [];
    for (const cell of Array.from(row.getElementsByTagNameNS("*", "c"))) cells[columnOf(cell.getAttribute("r")) ?? cells.length] = readCell(cell, texts).trim();
    return { number, cells: Array.from(cells, text => text ?? "") };
  }).filter(row => row.cells.some(text => text));
}

/** "AB12" is the column 27, counted from 0. */
function columnOf(place: string | null): number | null {
  const letters = /^[A-Z]{1,3}/.exec(place ?? "")?.[0];
  return letters ? Array.from(letters).reduce((sum, letter) => sum * 26 + letter.charCodeAt(0) - 64, 0) - 1 : null;
}

function readCell(cell: Element, texts: string[]): string {
  const kind = cell.getAttribute("t") ?? "n";
  if (kind === "inlineStr") return textOf(cell);
  const value = cell.getElementsByTagNameNS("*", "v")[0]?.textContent ?? "";
  if (kind === "s") return texts[Number(value)] ?? "";

  // Excel keeps 950.1 as 950.10000000000002.
  return kind === "n" && value !== "" ? String(Number(Number(value).toPrecision(15))) : value;
}

/** Finds the parts of a ZIP file by the list at its end. */
async function openZip(bytes: Uint8Array<ArrayBuffer>): Promise<Read> {
  const view = new DataView(bytes.buffer, bytes.byteOffset, bytes.byteLength);
  const EndHead = 22;
  let end = bytes.length - EndHead;
  while (end >= 0 && view.getUint32(end, true) !== 0x06054b50) end--;
  if (end < 0) throw new UnreadableFile("This is no file from Excel.");
  const parts = new Map<string, { method: number; packed: number; at: number }>();
  let at = view.getUint32(end + 16, true);
  for (let i = 0; i < view.getUint16(end + 10, true) && view.getUint32(at, true) === 0x02014b50; i++) {
    const [name, more, note] = [view.getUint16(at + 28, true), view.getUint16(at + 30, true), view.getUint16(at + 32, true)];
    parts.set(new TextDecoder().decode(bytes.subarray(at + 46, at + 46 + name)), { method: view.getUint16(at + 10, true), packed: view.getUint32(at + 20, true), at: view.getUint32(at + 42, true) });
    at += 46 + name + more + note;
  }

  let left = MostUnpacked;
  return async name => {
    const part = parts.get(name);
    if (!part) return null;
    const start = part.at + 30 + view.getUint16(part.at + 26, true) + view.getUint16(part.at + 28, true);
    const packed = bytes.subarray(start, start + part.packed);
    if (part.method === 0) return new TextDecoder().decode(packed);
    if (part.method !== 8) throw new UnreadableFile("It is packed in an unusual way.");
    const pieces: Uint8Array<ArrayBuffer>[] = [];
    const reader = new Blob([packed]).stream().pipeThrough(new DecompressionStream("deflate-raw")).getReader();
    for (let next = await reader.read(); !next.done; next = await reader.read()) {
      left -= next.value.length;
      if (left < 0) {
        await reader.cancel();
        throw new UnreadableFile("The file is too large.");
      }

      pieces.push(next.value);
    }

    return new Blob(pieces).text();
  };
}
