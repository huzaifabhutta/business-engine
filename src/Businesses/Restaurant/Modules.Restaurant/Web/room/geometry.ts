// The rules of a drawn room, with the same numbers as Room.cs. The engine checks them again when a room is saved.

import type { RoomPart, Table, TablePlace } from "../connection";

export const Width = 960;
export const Height = 590;

/** Everything moves in steps of this size, so that tables stand in line without much care. */
export const Step = 12;

const Chairs = 19;
const Shared = 14;
const Depth = 76;

export interface Block { x: number; y: number; width: number; height: number }

/** Something that stands in a room. A table without a place is not in the drawing. */
export type Thing = Table | RoomPart;

export const isTable = (thing: Thing): thing is Table => "tableId" in thing;
export const idOf = (thing: Thing): string => isTable(thing) ? thing.tableId : thing.partId;

export function sizeOf(seats: number, { shape, isTurned }: Pick<TablePlace, "shape" | "isTurned">): Pick<Block, "width" | "height"> {
  if (shape === "Round") {
    const across = Math.min(72 + seats * 5, 500);
    return { width: across, height: across };
  }
  const length = Math.max(Depth, Math.ceil(seats / 2) * 50 - 4);
  return isTurned ? { width: Depth, height: Math.min(length, 500) } : { width: Math.min(length, 850), height: Depth };
}

export function blockOf(thing: Thing): Block | null {
  if (!isTable(thing)) return thing;
  if (!thing.place) return null;
  return { x: thing.place.x, y: thing.place.y, ...sizeOf(thing.seats, thing.place) };
}

const spaceOf = (thing: Thing): number => isTable(thing) ? Chairs : 0;
const isDoor = (thing: Thing): boolean => !isTable(thing) && thing.kind === "Door";

/** Whether something is outside the room, or in the way of something else there. "extra" is space that would only be nice. */
export function clashes(thing: Thing, others: Thing[], extra = 0): boolean {
  const block = blockOf(thing);
  if (!block) return false;
  const space = spaceOf(thing);
  const [right, bottom] = [block.x + block.width, block.y + block.height];
  if (isDoor(thing) ? block.x < 0 || block.y < 0 || right > Width || bottom > Height
    : block.x - space < 18 || block.y - space < 12 || right + space > Width - 18 || bottom + space > Height - 12) return true;

  return others.some(other => {
    const near = idOf(other) === idOf(thing) ? null : blockOf(other);
    if (!near || !isTable(thing) && !isTable(other) && (isDoor(thing) || isDoor(other))) return false;
    const gap = Math.max(0, space + spaceOf(other) - Shared) + extra;
    return block.x < near.x + near.width + gap && near.x < right + gap && block.y < near.y + near.height + gap && near.y < bottom + gap;
  });
}

export const moveTo = <T extends Thing>(thing: T, x: number, y: number): T =>
  isTable(thing) ? { ...thing, place: { ...(thing.place ?? { shape: "Straight", isTurned: false }), x, y } } : { ...thing, x, y };

/** The first free place, row by row. If there is enough space, nobody has to squeeze through. */
export function findPlace<T extends Thing>(thing: T, others: Thing[]): T | null {
  for (const extra of [40, 16, 0]) {
    for (let y = 36; y <= 540; y += Step) {
      for (let x = 42; x <= 900; x += Step) {
        const moved = moveTo(thing, x, y);
        if (!clashes(moved, others, extra)) return moved;
      }
    }
  }
  return null;
}

/** The next free place in one direction, also beyond something that stands in the way. */
export function stepOn<T extends Thing>(thing: T, dx: number, dy: number, others: Thing[]): T | null {
  const from = blockOf(thing);
  if (!from) return null;
  if (isDoor(thing)) {
    const moved = { ...thing, ...stickToWall(from.x + from.width / 2 + dx * Step, from.y + from.height / 2 + dy * Step) };
    return moved;
  }
  for (let steps = 1; steps <= Width / Step; steps++) {
    const moved = moveTo(thing, from.x + dx * steps * Step, from.y + dy * steps * Step);
    if (!clashes(moved, others)) return moved;
  }
  return null;
}

export const DoorSize = 62;

/** A door belongs into the nearest outer wall. "x" and "y" are where its middle should be. */
export function stickToWall(x: number, y: number): Pick<Block, "x" | "y"> {
  const walls: [number, "left" | "right" | "top" | "bottom"][] = [[x, "left"], [Width - x, "right"], [y, "top"], [Height - y, "bottom"]];
  const wall = walls.sort(([one], [other]) => one - other)[0]![1];
  const along = (middle: number, least: number, most: number) => Math.max(least, Math.min(most, Math.round((middle - DoorSize / 2) / Step) * Step));
  if (wall === "left" || wall === "right") return { x: wall === "left" ? 16 : Width - 16 - DoorSize, y: along(y, 36, 480) };
  return { x: along(x, 36, 852), y: wall === "top" ? 10 : Height - 14 - DoorSize };
}

export const wallOf = (door: Block): "left" | "right" | "top" | "bottom" =>
  door.y <= 10 ? "top" : door.y >= Height - 14 - DoorSize ? "bottom" : door.x < Width / 2 ? "left" : "right";

/** Where the chairs of a table stand, in the units of the room. */
export function chairsOf(table: Table): (Block & { turn?: string })[] {
  const block = blockOf(table);
  if (!block || !table.place) return [];
  const { x, y, width, height } = block;
  if (table.place.shape === "Round") {
    const [cx, cy] = [x + width / 2, y + height / 2];
    return Array.from({ length: table.seats }, (_, i) => ({ x: cx - 15, y: y - 17, width: 30, height: 12, turn: `rotate(${360 / table.seats * i} ${cx} ${cy})` }));
  }
  const first = Math.ceil(table.seats / 2);
  return Array.from({ length: table.seats }, (_, i) => {
    const isFirst = i < first;
    const along = ((isFirst ? i : i - first) + .5) / (isFirst ? first : table.seats - first);
    return table.place!.isTurned
      ? { x: isFirst ? x - 17 : x + width + 5, y: y + height * along - 15, width: 12, height: 30 }
      : { x: x + width * along - 15, y: isFirst ? y - 17 : y + height + 5, width: 30, height: 12 };
  });
}
