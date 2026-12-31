// A page of blocks that a person can move, resize, hide and add.

import { type PointerEvent, type ReactNode, useEffect, useLayoutEffect, useRef, useState } from "react";
import { t, type Word } from "../shared/words";
import { alter, canArrange, type Layout, type Place, put, step, widths } from "./layout";

export function EditButton({ layout }: { layout: Layout }) {
  return !layout.isEditing && canArrange() && <button type="button" onClick={layout.begin}>{t("layout.edit")}</button>;
}

/** Stands at the top of the page as long as somebody arranges it. */
export function EditBar({ layout: { isEditing, reset, cancel, save } }: { layout: Layout }) {
  const [isSaving, setSaving] = useState(false);
  const saveOnce = async () => { setSaving(true); await save(); setSaving(false); };
  return isEditing && (
    <div className="edit-bar" role="region" aria-label={t("layout.edit")}>
      <p>{t("layout.editing")}</p>
      <div>
        <button type="button" className="quiet" onClick={reset}>{t("layout.reset")}</button>
        <button type="button" className="quiet" onClick={cancel}>{t("cancel")}</button>
        <button type="button" disabled={isSaving} onClick={saveOnce}>{t("save")}</button>
      </div>
    </div>
  );
}

interface BlocksProps {
  layout: Layout;

  /** By the name of the block. Without one, there is nothing to show at the moment. */
  contents: Record<string, ReactNode>;
}

export function Blocks({ layout, contents }: BlocksProps) {
  const { places, parts, isEditing, change } = layout;
  const page = useRef<HTMLDivElement>(null);
  const pressed = useRef<HTMLElement | null>(null);
  const [said, tell] = useState("");
  const drag = useDrag(page, (name, beside, isAfter) => arranged(name, put(places, name, beside, isAfter)));
  const titleOf = (name: string) => parts.find(part => part.name === name)?.title ?? name;
  const shown = places.filter(place => !place.isHidden && (isEditing || contents[place.name]));

  // Its button moves with the block, and the browser forgets then where the person was.
  useLayoutEffect(() => { pressed.current?.focus(); pressed.current = null; });

  function arranged(name: string, next: Place[]) {
    change(next);
    const visible = next.filter(place => !place.isHidden);
    tell(t("layout.at", { name: titleOf(name), place: visible.findIndex(place => place.name === name) + 1, count: visible.length }));
  }

  return (
    <>
      {shown.length === 0 && !isEditing && <p className="empty">{t("layout.empty")}</p>}
      <div ref={page} className={isEditing ? "blocks editing" : "blocks"}>
        {shown.map(({ name, width }, i) => (
          <div key={name} className={`block wide-${width}`} data-block={name} {...drag.look(name)}>
            {isEditing && (
              <div className="block-head">
                <span className="handle" aria-hidden="true" {...drag.handle(name)}>⋮⋮</span>
                <b>{titleOf(name)}</b>
                <div>
                  {([-1, 1] as const).map(by => (
                    <button key={by} type="button" className="round" aria-label={t(by === -1 ? "layout.up" : "layout.down", { name: titleOf(name) })} disabled={i + by < 0 || i + by === shown.length}
                      onClick={event => { const next = step(places, name, by); if (next) { pressed.current = event.currentTarget; arranged(name, next); } }}>{by === -1 ? "↑" : "↓"}</button>
                  ))}
                  <select aria-label={t("layout.width", { name: titleOf(name) })} value={width} onChange={event => change(alter(places, name, { width: Number(event.target.value) }))}>
                    {widths.map(one => <option key={one} value={one}>{t(`layout.width.${one}` as Word)}</option>)}
                  </select>
                  <button type="button" aria-label={t("layout.hide-one", { name: titleOf(name) })} onClick={() => { change(alter(places, name, { isHidden: true })); tell(t("layout.hidden", { name: titleOf(name) })); }}>{t("layout.hide")}</button>
                </div>
              </div>
            )}
            <div className="block-content" inert={isEditing}>{contents[name] || <p className="empty">{t("layout.nothing")}</p>}</div>
          </div>
        ))}
      </div>
      {isEditing && <Library layout={layout} onAdd={name => arranged(name, [...places.filter(place => place.name !== name), { ...places.find(place => place.name === name)!, isHidden: false }])} />}
      {isEditing && <p className="unseen" aria-live="polite">{said}</p>}
    </>
  );
}

/** The blocks that are not on the page. */
function Library({ layout: { places, parts }, onAdd }: { layout: Layout; onAdd: (name: string) => void }) {
  const hidden = parts.filter(part => places.some(place => place.name === part.name && place.isHidden));
  return (
    <section className="block-library">
      <h2>{t("layout.add")}</h2>
      {hidden.length === 0 && <p>{t("layout.all-shown")}</p>}
      <div>{hidden.map(({ name, title, isExtra }) => (
        <button key={name} type="button" onClick={() => onAdd(name)}><span>+ {title}</span>{isExtra && <small>{t("layout.from-insights")}</small>}</button>
      ))}</div>
    </section>
  );
}

interface Drag { name: string; pointer: number; startX: number; startY: number; x: number; y: number; over: string | null; isAfter: boolean }

const NearEdge = 72;

/** Moves a block with the mouse or a finger. It only changes place when it is let go, so that nothing jumps underneath it. */
function useDrag(page: React.RefObject<HTMLDivElement | null>, drop: (name: string, beside: string, isAfter: boolean) => void) {
  const [drag, setDrag] = useState<Drag | null>(null);
  const latest = useRef(drag);
  useEffect(() => { latest.current = drag; });
  const name = drag?.name;

  // Near an edge the page moves along, also while the finger rests.
  useEffect(() => {
    if (!name) return;
    const scroller = page.current?.closest<HTMLElement>(".page");
    const timer = setInterval(() => {
      const now = latest.current;
      if (!scroller || !now) return;
      const { top, bottom } = scroller.getBoundingClientRect();
      const by = now.y < top + NearEdge ? -12 : now.y > bottom - NearEdge ? 12 : 0;
      const before = scroller.scrollTop;
      if (by !== 0) scroller.scrollTop += by;
      const moved = scroller.scrollTop - before;
      if (moved !== 0) setDrag(old => old && find({ ...old, startY: old.startY - moved }));
    }, 20);
    const stop = (event: KeyboardEvent) => { if (event.key === "Escape") setDrag(null); };
    addEventListener("keydown", stop);
    return () => { clearInterval(timer); removeEventListener("keydown", stop); };
  }, [name, page]);

  const move = (event: PointerEvent) => { if (drag?.pointer === event.pointerId) setDrag(find({ ...drag, x: event.clientX, y: event.clientY })); };
  return {
    handle: (block: string) => ({
      onPointerDown: (event: PointerEvent<HTMLElement>) => {
        if (event.button !== 0) return;
        event.preventDefault();
        event.currentTarget.setPointerCapture(event.pointerId);
        const { clientX: x, clientY: y } = event;
        setDrag({ name: block, pointer: event.pointerId, startX: x, startY: y, x, y, over: null, isAfter: false });
      },
      onPointerMove: move,
      onPointerUp: () => { if (drag?.over) drop(drag.name, drag.over, drag.isAfter); setDrag(null); },
      onPointerCancel: () => setDrag(null),
    }),
    look: (block: string) => drag?.name === block ? { "data-lifted": true, style: { translate: `${drag.x - drag.startX}px ${drag.y - drag.startY}px` } }
      : drag?.over === block ? { "data-drop": drag.isAfter ? "after" : "before" } : {},
  };
}

/** Which block is underneath, and on which side of it. The one that is moved lets the pointer through. */
function find(drag: Drag): Drag {
  const block = document.elementFromPoint(drag.x, drag.y)?.closest<HTMLElement>("[data-block]");
  if (!block || block.dataset.block === drag.name) return { ...drag, over: null };
  const { left, top, width, height } = block.getBoundingClientRect();
  const isRow = width > block.parentElement!.clientWidth * .9;
  const isLaterSide = isRow ? drag.y > top + height / 2 : (drag.x > left + width / 2) !== (document.documentElement.dir === "rtl");
  return { ...drag, over: block.dataset.block!, isAfter: isLaterSide };
}
