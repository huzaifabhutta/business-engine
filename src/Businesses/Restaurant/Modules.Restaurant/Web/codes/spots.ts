// A table as the module for guest orders knows it.

import type { Site } from "@screens/shared/engine";
import { tell } from "@pages/shared/words.js";
import { data } from "../../Pages/data.js";
import { ask, type Code, send, type Spot, type Table, t } from "../connection";

export const Module = "selfordering";
export const takesGuestOrders = (): boolean => (data.site as Site | null)?.modules.includes(Module) ?? false;
export const activeTables = (): Table[] => (data.tables as Table[]).filter(table => table.isActive);

const namesOf = (table: Table): string[] => ["en", "ur"].map(language => tell(language, {}, "table", { name: table.name }));

// The next one who prints may speak the other language. That is no reason to change it.
const isSame = ({ spot }: Spot, table: Table): boolean => namesOf(table).includes(spot.name) && spot.isActive === table.isActive;

const save = (table: Table) => send("selfordering.SaveSpot", { spot: { spotId: table.tableId, name: t("table", { name: table.name }), channel: "dine-in", attributes: { table: table.tableId }, isActive: table.isActive } });

/** A code belongs to the table and not to its name. So after a new name, the old paper still works, and guests see the new name. */
export async function keepSpot(table: Table): Promise<void> {
  if (!takesGuestOrders()) return;
  const spots = await ask("selfordering.ListSpots");
  if (spots.some(s => s.spot.spotId === table.tableId && !isSame(s, table))) await save(table);
}

/** The codes of all tables, or of one. Tables that never had a code get one now. */
export async function drawCodes(tableId: string | null, address: string): Promise<Code[]> {
  const known = new Map((await ask("selfordering.ListSpots")).map(s => [s.spot.spotId, s]));
  const wanted = activeTables().filter(table => tableId === null || table.tableId === tableId);
  for (const table of wanted) {
    const spot = known.get(table.tableId);
    if (!spot || !isSame(spot, table)) await save(table);
  }

  const codes = await ask("selfordering.DrawCodes", { address: `${address}/order`, spotId: tableId });
  return codes.filter(code => wanted.some(table => table.tableId === code.spotId));
}
