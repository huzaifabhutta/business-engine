// The floor plan while somebody changes it. Nothing here is shown to others before it is saved.

import * as api from "@pages/shared/api.js";
import { keepSpot } from "../../Pages/codes.js";
import { type Area, type RoomPart, send, type Table, type TablePlan } from "../connection";
import { idOf, isTable, type Thing } from "../room/geometry";

export interface Plan { areas: Area[]; tables: Table[]; parts: RoomPart[] }

export interface Draft {
  /** As everybody else sees it. */
  saved: Plan;
  now: Plan;
  history: Plan[];

  /** What is being typed. All its letters together are undone at once. */
  typing?: string | undefined;
}

const Key = "floor-plan-draft";
const LongestHistory = 100;

export const begin = ({ areas, tables, parts = [] }: TablePlan | Plan): Draft => {
  const plan = { areas, tables: tables.filter(t => t.isActive), parts };
  return { saved: plan, now: plan, history: [] };
};

export const isChanged = ({ saved, now }: Draft): boolean => JSON.stringify(saved) !== JSON.stringify(now);

export const change = (draft: Draft, next: Partial<Plan>, typing?: string): Draft => ({
  ...draft,
  now: { ...draft.now, ...next },
  history: typing && typing === draft.typing ? draft.history : [...draft.history, draft.now].slice(-LongestHistory),
  typing,
});

export const undo = (draft: Draft): Draft =>
  draft.history.length === 0 ? draft : { ...draft, now: draft.history.at(-1)!, history: draft.history.slice(0, -1), typing: undefined };

/** Puts one thing in the place of its earlier self, or adds it. */
export function withThing(plan: Plan, thing: Thing): Partial<Plan> {
  const put = <T extends Thing>(all: T[], one: T) => all.some(o => idOf(o) === idOf(one)) ? all.map(o => idOf(o) === idOf(one) ? one : o) : [...all, one];
  return isTable(thing) ? { tables: put(plan.tables, thing) } : { parts: put(plan.parts, thing) };
}

export const without = (plan: Plan, thing: Thing): Partial<Plan> =>
  isTable(thing) ? { tables: plan.tables.filter(t => t.tableId !== thing.tableId) } : { parts: plan.parts.filter(p => p.partId !== thing.partId) };

export const inArea = (plan: Plan, areaId: string): { tables: Table[]; parts: RoomPart[] } =>
  ({ tables: plan.tables.filter(t => t.areaId === areaId), parts: plan.parts.filter(p => p.areaId === areaId) });

/** The device keeps it, so that a lost connection or a closed window costs nothing. */
export function keep(draft: Draft): void {
  api.keep(Key, isChanged(draft) ? { siteId: api.device()?.siteId, saved: draft.saved, now: draft.now } : null);
}

export function recall(): Draft | null {
  const kept = api.recall(Key) as { siteId: string; saved: Plan; now: Plan } | null;
  return kept && kept.siteId === api.device()?.siteId ? { saved: kept.saved, now: kept.now, history: [] } : null;
}

const isSame = (one: unknown, other: unknown): boolean => JSON.stringify(one) === JSON.stringify(other);

/** Sends each room that changed, one after the other. "whenSaved" gets the draft after each one, so that a problem never sends the others twice. */
export async function save(draft: Draft, whenSaved: (draft: Draft) => void): Promise<Draft> {
  let done = draft;
  const keepUp = (saved: Partial<Plan>) => {
    done = { ...done, saved: { ...done.saved, ...saved }, history: [], typing: undefined };
    whenSaved(done);
  };

  for (const area of draft.now.areas) {
    const before = draft.saved.areas.find(a => a.areaId === area.areaId);
    const sendArea = async () => {
      if (isSame(before, area)) return;
      await send("restaurant.SaveArea", { area });
      keepUp({ areas: [...done.saved.areas.filter(a => a.areaId !== area.areaId), area].sort((a, b) => draft.now.areas.findIndex(o => o.areaId === a.areaId) - draft.now.areas.findIndex(o => o.areaId === b.areaId)) });
    };

    // An area must exist before its tables, and be empty before it is switched off.
    if (area.isActive) await sendArea();
    const [old, now] = [inArea(draft.saved, area.areaId), inArea(draft.now, area.areaId)];
    if (!isSame(old, now)) {
      const removed = old.tables.filter(t => now.tables.every(n => n.tableId !== t.tableId));
      await send("restaurant.ArrangeArea", { areaId: area.areaId, tables: now.tables, parts: now.parts, removed: removed.map(t => t.tableId) });
      const others = <T extends { areaId: string }>(all: T[]) => all.filter(o => o.areaId !== area.areaId);
      keepUp({ tables: [...others(done.saved.tables), ...now.tables], parts: [...others(done.saved.parts), ...now.parts] });
      for (const table of now.tables.filter(n => old.tables.some(o => o.tableId === n.tableId && o.name !== n.name))) await keepSpot(table);
      for (const table of removed) await keepSpot({ ...table, isActive: false });
    }
    if (!area.isActive) await sendArea();
  }
  return begin({ ...draft.now });
}
