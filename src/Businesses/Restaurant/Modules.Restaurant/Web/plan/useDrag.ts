import { type PointerEvent, type RefObject, useRef, useState } from "react";
import { blockOf, clashes, moveTo, Step, stickToWall, type Thing, Width } from "../room/geometry";

const isDoor = (thing: Thing): boolean => "kind" in thing && thing.kind === "Door";
const round = (value: number): number => Math.round(value / Step) * Step;

/** Lets a finger or the mouse move something. "whenPlaced" gets it where it was let go, with whether it can stay there. */
export function useDrag(room: RefObject<HTMLDivElement | null>, others: Thing[], whenPlaced: (thing: Thing, fits: boolean) => void) {
  const [moving, setMoving] = useState<{ thing: Thing; fits: boolean } | null>(null);
  const start = useRef<{ x: number; y: number; scale: number; thing: Thing; now: Thing | null } | null>(null);

  const handlersOf = (thing: Thing) => ({
    onPointerDown(event: PointerEvent<HTMLElement>) {
      if (event.button !== 0 || !room.current) return;
      event.currentTarget.setPointerCapture(event.pointerId);
      start.current = { x: event.clientX, y: event.clientY, scale: Width / room.current.getBoundingClientRect().width, thing, now: null };
    },
    onPointerMove(event: PointerEvent<HTMLElement>) {
      const from = start.current;
      const block = blockOf(from?.thing ?? thing);
      if (!from || !block) return;
      const [dx, dy] = [(event.clientX - from.x) * from.scale, (event.clientY - from.y) * from.scale];

      // A finger is never quite still.
      if (!from.now && Math.hypot(dx, dy) < 6) return;
      const next = isDoor(from.thing)
        ? { ...from.thing, ...stickToWall(block.x + block.width / 2 + dx, block.y + block.height / 2 + dy) } as Thing
        : moveTo(from.thing, round(block.x + dx), round(block.y + dy));
      from.now = next;
      setMoving({ thing: next, fits: !clashes(next, others) });
    },
    onPointerUp() {
      const now = start.current?.now;
      start.current = null;
      setMoving(null);
      if (now) whenPlaced(now, !clashes(now, others));
    },
    onPointerCancel() {
      start.current = null;
      setMoving(null);
    },
  });
  return { moving, handlersOf };
}
