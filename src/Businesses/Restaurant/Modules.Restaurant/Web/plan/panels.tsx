// What stands beside the room: things to add, or the details of the one that was chosen.

import { type ReactNode, useId, useRef, useState } from "react";
import { type Area, type PartKind, type RoomPart, t, type Table } from "../connection";
import { blockOf, chairsOf, findPlace, type Thing } from "../room/geometry";
import { inArea, type Plan } from "./draft";

const Models: { word: "model.small" | "model.square" | "model.long" | "model.round"; seats: number; shape: "Straight" | "Round" }[] = [
  { word: "model.small", seats: 2, shape: "Straight" }, { word: "model.square", seats: 4, shape: "Straight" },
  { word: "model.long", seats: 8, shape: "Straight" }, { word: "model.round", seats: 6, shape: "Round" },
];
const Parts: PartKind[] = ["Wall", "Door", "Counter", "Kitchen"];
const MostSeats = 40;

interface AddPanelProps {
  plan: Plan;
  area: Area;
  update: (next: Partial<Plan>, typing?: string) => void;
  addTable: (seats: number, shape: "Straight" | "Round") => void;
  addPart: (kind: PartKind) => void;
}

export function AddPanel({ plan, area, update, addTable, addPart }: AddPanelProps) {
  const active = plan.areas.filter(a => a.isActive);
  const place = active.indexOf(area);
  const isEmpty = inArea(plan, area.areaId).tables.length === 0;
  const isNameUsed = (name: string) => active.some(a => a !== area && a.name.toLowerCase() === name.toLowerCase());

  // The areas keep the numbers they had, in the new order.
  const move = (by: number) => {
    const order = [...active];
    order.splice(place + by, 0, ...order.splice(place, 1));
    const positions = new Map(order.map((a, i) => [a.areaId, i + 1]));
    update({ areas: plan.areas.map(a => ({ ...a, position: positions.get(a.areaId) ?? a.position + order.length })).sort((a, b) => a.position - b.position) });
  };
  return (
    <>
      <h2>{t("plan.add-table")}</h2>
      <div className="models">
        {Models.map(({ word, seats, shape }) => (
          <button key={word} type="button" onClick={() => addTable(seats, shape)}><Model seats={seats} shape={shape} />{t(word)}</button>
        ))}
      </div>
      <h2>{t("plan.add-part")}</h2>
      <div className="pairs">{Parts.map(kind => <button key={kind} type="button" onClick={() => addPart(kind)}>{t(`part.${kind}`)}</button>)}</div>
      <p className="hint">{t("plan.help")}</p>
      <h2>{t("area")}</h2>
      <NameField label={t("name")} name={area.name} problemOf={name => isNameUsed(name) ? t("refused:restaurant.name-used") : null}
        save={(name, typing) => update({ areas: plan.areas.map(a => a === area ? { ...a, name } : a) }, typing)} />
      <div className="pairs">
        <button type="button" disabled={place === 0} onClick={() => move(-1)}>{t("plan.earlier")}</button>
        <button type="button" disabled={place === active.length - 1} onClick={() => move(1)}>{t("plan.later")}</button>
      </div>
      <button type="button" className="quiet" disabled={!isEmpty} onClick={() => update({ areas: plan.areas.map(a => a === area ? { ...a, isActive: false } : a) })}>{t("plan.switch-off")}</button>
      {!isEmpty && <p className="hint">{t("plan.switch-off-hint")}</p>}
    </>
  );
}

interface ThingPanelProps {
  copy: () => void;
  remove: () => void;
  close: () => void;
}

interface TablePanelProps extends ThingPanelProps {
  table: Table;
  plan: Plan;
  put: (next: Thing, typing?: string) => void;
  say: (note: string) => void;
}

export function TablePanel({ table, plan, put, say, copy, remove, close }: TablePanelProps) {
  const place = table.place ?? { x: 0, y: 0, shape: "Straight" as const, isTurned: false };
  const here = inArea(plan, table.areaId);
  if (!table.place) {
    const find = () => {
      const placed = findPlace({ ...table, place }, [...here.tables, ...here.parts]);
      if (placed) put(placed);
      else say(t("plan.full"));
    };
    return (
      <Panel title={t("table", { name: table.name })} close={close}>
        <button type="button" className="main" onClick={find}>{t("plan.put-in-room")}</button>
        <button type="button" className="danger" onClick={remove}>{t("plan.remove-table")}</button>
      </Panel>
    );
  }
  const isNameUsed = (name: string) => plan.tables.some(o => o !== table && o.name.toLowerCase() === name.toLowerCase());
  return (
    <Panel title={t("table", { name: table.name })} close={close}>
      <NameField label={t("plan.table-name")} name={table.name} problemOf={name => isNameUsed(name) ? t("refused:restaurant.name-used") : null} save={(name, typing) => put({ ...table, name }, typing)} />
      <Stepper label={t("seats-count")} value={table.seats} least={1} most={MostSeats} less={t("plan.seat-less")} more={t("plan.seat-more")} step={1} change={seats => put({ ...table, seats })} />
      <div className="pairs" role="group" aria-label={t("plan.shape")}>
        <button type="button" aria-pressed={place.shape === "Straight"} onClick={() => put({ ...table, place: { ...place, shape: "Straight" } })}>{t("plan.straight")}</button>
        <button type="button" aria-pressed={place.shape === "Round"} onClick={() => put({ ...table, place: { ...place, shape: "Round", isTurned: false } })}>{t("plan.round")}</button>
      </div>
      <div className="pairs">
        <button type="button" disabled={place.shape === "Round"} onClick={() => put({ ...table, place: { ...place, isTurned: !place.isTurned } })}>{t("plan.turn")}</button>
        <button type="button" onClick={copy}>{t("plan.copy")}</button>
      </div>
      <button type="button" className="danger" onClick={remove}>{t("plan.remove-table")}</button>
    </Panel>
  );
}

export function PartPanel({ part, put, copy, remove, close }: ThingPanelProps & { part: RoomPart; put: (next: Thing) => void }) {
  const { width, height } = part;
  const isUpright = height >= width;
  return (
    <Panel title={t(`part.${part.kind}`)} close={close}>
      {part.kind === "Door" ? <p className="hint">{t("plan.door-hint")}</p> : (
        <>
          <Stepper label={t("plan.length")} value={Math.max(width, height)} least={48} most={860} less={t("plan.shorter")} more={t("plan.longer")} step={24}
            change={length => put(isUpright ? { ...part, height: length } : { ...part, width: length })} />
          <div className="pairs">
            <button type="button" onClick={() => put({ ...part, width: height, height: width })}>{t("plan.turn")}</button>
            <button type="button" onClick={copy}>{t("plan.copy")}</button>
          </div>
        </>
      )}
      <button type="button" className="danger" onClick={remove}>{t("plan.remove")}</button>
    </Panel>
  );
}

const Panel = ({ title, close, children }: { title: string; close: () => void; children: ReactNode }) => (
  <>
    <div className="panel-head"><h2>{title}</h2><button type="button" className="quiet" onClick={close}>{t("plan.close")}</button></div>
    {children}
  </>
);

interface NameFieldProps {
  label: string;
  name: string;
  problemOf: (name: string) => string | null;
  save: (name: string, typing: string) => void;
}

/** A name counts while it is typed. One that cannot be stays in the field with the reason, and until it is better, the thing keeps the name it had. */
function NameField({ label, name, problemOf, save }: NameFieldProps) {
  const [typed, setTyped] = useState(name);
  const [known, setKnown] = useState(name);
  const start = useRef({ name, count: 0 });
  const hint = useId();
  if (known !== name) {
    setKnown(name);
    setTyped(name);
  }
  const problem = typed.trim() === "" ? t("refused:restaurant.name-invalid") : problemOf(typed.trim());
  const take = (text: string) => {
    setTyped(text);
    const clean = text.trim();
    const next = clean === "" || problemOf(clean) ? start.current.name : clean;
    if (next === name) return;
    setKnown(next);
    save(next, `${hint}${start.current.count}`);
  };
  return (
    <form className="field" onSubmit={event => event.preventDefault()}>
      <label><span>{label}</span>
        <input value={typed} maxLength={60} autoComplete="off" aria-invalid={problem !== null} aria-describedby={hint}
          onFocus={() => { start.current = { name, count: start.current.count + 1 }; }} onChange={event => take(event.target.value)} />
      </label>
      <small id={hint} role="status">{problem}</small>
    </form>
  );
}

interface StepperProps { label: string; value: number; least: number; most: number; step: number; less: string; more: string; change: (value: number) => void }

const Stepper = ({ label, value, least, most, step, less, more, change }: StepperProps) => (
  <div className="plan-count" role="group" aria-label={label}>
    <span>{label}</span>
    <button type="button" aria-label={less} disabled={value <= least} onClick={() => change(Math.max(least, value - step))}>−</button>
    <strong aria-live="polite">{value}</strong>
    <button type="button" aria-label={more} disabled={value >= most} onClick={() => change(Math.min(most, value + step))}>+</button>
  </div>
);

function Model({ seats, shape }: { seats: number; shape: "Straight" | "Round" }) {
  const table: Table = { tableId: "", areaId: "", name: "", seats, isActive: true, place: { x: 20, y: 20, shape, isTurned: false } };
  const { x, y, width, height } = blockOf(table)!;
  return (
    <svg viewBox={`0 0 ${width + 40} ${height + 40}`} aria-hidden="true">
      {chairsOf(table).map(({ turn, ...chair }, i) => <rect key={i} {...chair} rx="5" transform={turn} />)}
      <rect x={x} y={y} width={width} height={height} rx={shape === "Round" ? width / 2 : 4} className="model-top" />
    </svg>
  );
}
