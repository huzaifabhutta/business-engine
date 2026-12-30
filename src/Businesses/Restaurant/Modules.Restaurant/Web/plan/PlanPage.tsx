// The floor plan for an owner or manager: rooms, tables, walls and doors, arranged with a finger, the mouse or the keyboard.

import { type CSSProperties, type KeyboardEvent, useEffect, useRef, useState } from "react";
import { newId } from "@screens/shared/engine";
import { useChanges } from "@screens/shared/changes";
import { ActionButton } from "@screens/shared/Form";
import { say, sayProblem } from "@screens/shared/messages";
import { ask, type PartKind, t, type Table } from "../connection";
import { blockOf, clashes, DoorSize, findPlace, idOf, isTable, stepOn, stickToWall, type Thing } from "../room/geometry";
import { placeOf, Room, TableName, tableStyle } from "../room/Room";
import { begin, change, type Draft, inArea, isChanged, keep, type Plan, recall, save, undo, withThing, without } from "./draft";
import { AddPanel, PartPanel, TablePanel } from "./panels";
import { useDrag } from "./useDrag";

const Directions: Record<string, [number, number]> = { ArrowLeft: [-1, 0], ArrowRight: [1, 0], ArrowUp: [0, -1], ArrowDown: [0, 1] };
const PartSizes: Record<PartKind, [number, number]> = { Wall: [10, 170], Door: [DoorSize, DoorSize], Counter: [200, 70], Kitchen: [200, 110] };

export function PlanPage() {
  const [draft, setDraft] = useState<Draft | null>(null);
  const [chosen, setChosen] = useState<string | null>(null);
  const [areaId, setAreaId] = useState<string | null>(null);
  const [note, setNote] = useState("");
  const [isFromBefore, setFromBefore] = useState(false);
  const [isSaving, setSaving] = useState(false);

  const show = (next: Draft) => {
    keep(next);
    setDraft(next);
  };
  const read = async () => show(begin(await ask("restaurant.ListTables")));
  useEffect(() => {
    const kept = recall();
    if (kept) {
      setFromBefore(true);
      setDraft(kept);
    } else read().catch(sayProblem);
  }, []);

  // What somebody else changes is shown at once, but never over the own changes.
  useChanges(type => {
    if (draft && !isChanged(draft) && (type === null || type === "settings.received" || /^restaurant\.(save-area|save-table|arrange-area)$/.test(type))) return read();
  });
  if (!draft) return null;

  const { now } = draft;
  const areas = now.areas.filter(a => a.isActive);
  const area = areas.find(a => a.areaId === areaId) ?? areas[0] ?? null;
  const update = (next: Partial<Plan>, typing?: string) => {
    setNote("");
    show(change(draft, next, typing));
  };
  const goBack = () => {
    setNote("");
    show(undo(draft));
  };
  const discard = async () => {
    await read();
    setFromBefore(false);
    setChosen(null);
    setNote("");
  };
  const send = async () => {
    setSaving(true);
    try { show(await save(draft, show)); } finally { setSaving(false); }
    setFromBefore(false);
    setChosen(null);
    say(t("saved"));
  };
  const onKeyDown = (event: KeyboardEvent) => {
    if (!(event.ctrlKey || event.metaKey) || event.key.toLowerCase() !== "z" || event.target instanceof HTMLInputElement) return;
    event.preventDefault();
    goBack();
  };

  return (
    <div className="floor-plan" onKeyDown={onKeyDown} inert={isSaving}>
      <div className="plan-head">
        <div className="groups" role="group" aria-label={t("plan.areas")}>
          {areas.map(a => <button key={a.areaId} type="button" aria-pressed={a === area} onClick={() => { setAreaId(a.areaId); setChosen(null); setNote(""); }}>{a.name}</button>)}
          <button type="button" onClick={() => {
            const next = { areaId: newId(), name: nextAreaName(now), position: Math.max(0, ...now.areas.map(a => a.position)) + 1, isActive: true };
            setAreaId(next.areaId);
            setChosen(null);
            update({ areas: [...now.areas, next] });
          }}>{t("new-area")}</button>
        </div>
        <div className="actions">
          <button type="button" onClick={() => { location.hash = "#/codes"; }}>{t("codes")}</button>
          <button type="button" disabled={draft.history.length === 0} onClick={goBack}>{t("plan.undo")}</button>
          <ActionButton run={discard} disabled={!isChanged(draft)}>{t("plan.discard")}</ActionButton>
          <ActionButton className="main" run={send} disabled={!isChanged(draft)}>{t("save")}</ActionButton>
        </div>
      </div>
      {isFromBefore && isChanged(draft) && <p className="warning">{t("plan.from-before")}</p>}
      {area
        ? <Arranged key={area.areaId} plan={now} area={area} chosen={chosen} choose={setChosen} note={note} say={setNote} update={update} />
        : <p className="empty">{t("plan.no-area")}</p>}
      <UnusedAreas plan={now} update={update} />
    </div>
  );
}

interface ArrangedProps {
  plan: Plan;
  area: Plan["areas"][number];
  chosen: string | null;
  choose: (id: string | null) => void;
  note: string;
  say: (note: string) => void;
  update: (next: Partial<Plan>, typing?: string) => void;
}

function Arranged({ plan, area, chosen, choose, note, say, update }: ArrangedProps) {
  const room = useRef<HTMLDivElement>(null);
  const here = inArea(plan, area.areaId);
  const things: Thing[] = [...here.parts, ...here.tables];
  const thing = things.find(o => idOf(o) === chosen) ?? null;

  const put = (next: Thing, typing?: string) => clashes(next, things) ? say(t("plan.no-space")) : update(withThing(plan, next), typing);
  const { moving, handlersOf } = useDrag(room, things, (next, fits) => {
    choose(idOf(next));
    if (fits) update(withThing(plan, next));
    else say(t("plan.put-back"));
  });
  const add = (next: Thing) => {
    const placed = "kind" in next && next.kind === "Door" ? next : findPlace(next, things);
    if (!placed) return say(t("plan.full"));
    choose(idOf(placed));
    update(withThing(plan, placed));
  };
  const remove = (gone: Thing) => {
    choose(null);
    update(without(plan, gone));
    room.current?.focus();
  };
  const nextName = () => {
    const used = new Set(plan.tables.map(o => o.name));
    let next = Math.max(0, ...here.tables.map(o => /^\d{1,4}$/.test(o.name) ? Number(o.name) : 0)) + 1;
    while (used.has(`${next}`)) next++;
    return `${next}`;
  };
  const newTable = (seats: number, shape: "Straight" | "Round"): Table =>
    ({ tableId: newId(), areaId: area.areaId, name: nextName(), seats, isActive: true, place: { x: 0, y: 0, shape, isTurned: false } });
  const copy = (one: Thing) => add(isTable(one) ? { ...one, tableId: newId(), name: nextName() } : { ...one, partId: newId() });
  const onKeyDown = (event: KeyboardEvent, one: Thing) => {
    const direction = Directions[event.key];
    if (direction) {
      event.preventDefault();
      choose(idOf(one));
      const next = stepOn(one, ...direction, things);
      if (next) update(withThing(plan, next));
      else say(t("plan.no-space"));
    } else if (event.key === "Delete" || event.key === "Backspace") {
      event.preventDefault();
      remove(one);
    }
  };

  // The browser also reports a click after something was dragged. What was said about that must stay.
  const select = (one: Thing) => {
    if (idOf(one) === chosen) return;
    choose(idOf(one));
    say("");
  };

  const shown = <T extends Thing>(all: T[]) => all.map(o => moving && idOf(moving.thing) === idOf(o) ? moving.thing as T : o);
  const signOf = (one: Thing) => moving && idOf(moving.thing) === idOf(one) ? moving.fits ? "moving" : "moving misplaced" : "";
  const tables = shown(here.tables);
  const parts = shown(here.parts);
  const common = (one: Thing) => ({ type: "button" as const, "aria-pressed": idOf(one) === chosen, onClick: () => select(one), onKeyDown: (event: KeyboardEvent) => onKeyDown(event, one), ...handlersOf(one) });
  const outside = tables.filter(o => !o.place);
  return (
    <div className="plan-body">
      <section className="plan-room">
        <div className="room-window"><Room room={room} tables={tables.filter(o => o.place)} parts={parts} isEdited>
          {parts.map(part => <button key={part.partId} {...common(part)} className={`part ${signOf(part)}`} style={touchable(part)} aria-label={t(`part.${part.kind}`)} />)}
          {tables.filter(o => o.place).map(table => {
            const { className, style } = tableStyle(table);
            return (
              <button key={table.tableId} {...common(table)} className={`table free ${className} ${signOf(table)}`} style={style} data-table={table.name}
                aria-label={`${t("table", { name: table.name })}, ${t("seats", { count: table.seats })}`}>
                <TableName name={table.name} />
              </button>
            );
          })}
        </Room></div>
        <p className="plan-note" role="status">{note}</p>
        <p className="hint">{t("plan.count", { tables: here.tables.length, seats: here.tables.reduce((sum, o) => sum + o.seats, 0) })}</p>
        {outside.length > 0 && (
          <div className="actions">
            <p className="warning">{t("plan.outside")}</p>
            {outside.map(o => <button key={o.tableId} type="button" aria-pressed={o.tableId === chosen} onClick={() => choose(o.tableId)}>{o.name}</button>)}
          </div>
        )}
      </section>
      <section className="plan-panel">
        {thing === null ? <AddPanel key="add" plan={plan} area={area} update={update} addTable={(seats, shape) => add(newTable(seats, shape))} addPart={kind => {
          const [width, height] = PartSizes[kind];
          const at = kind === "Door" ? stickToWall(480, 580) : { x: 0, y: 0 };
          add({ partId: newId(), areaId: area.areaId, kind, width, height, ...at });
        }} />
          : isTable(thing) ? <TablePanel key={thing.tableId} table={thing} plan={plan} put={put} say={say} copy={() => copy(thing)} remove={() => remove(thing)} close={() => choose(null)} />
            : <PartPanel key={thing.partId} part={thing} put={put} copy={() => copy(thing)} remove={() => remove(thing)} close={() => choose(null)} />}
      </section>
    </div>
  );
}

/** A wall is thin. The finger gets a little more. */
function touchable(part: Thing): CSSProperties {
  const block = blockOf(part)!;
  const [wide, high] = [Math.max(0, 60 - block.width), Math.max(0, 60 - block.height)];
  return placeOf({ x: block.x - wide / 2, y: block.y - high / 2, width: block.width + wide, height: block.height + high });
}

function UnusedAreas({ plan, update }: { plan: Plan; update: (next: Partial<Plan>) => void }) {
  const unused = plan.areas.filter(a => !a.isActive);
  if (unused.length === 0) return null;
  return (
    <section>
      <h2>{t("plan.unused")}</h2>
      <div className="actions">
        {unused.map(a => <button key={a.areaId} type="button" onClick={() => update({ areas: plan.areas.map(o => o === a ? { ...a, isActive: true } : o) })}>{t("plan.use-again", { name: a.name })}</button>)}
      </div>
    </section>
  );
}

function nextAreaName(plan: Plan): string {
  for (let number = plan.areas.length + 1; ; number++) {
    const name = t("plan.area-name", { number });
    if (plan.areas.every(a => a.name !== name)) return name;
  }
}
