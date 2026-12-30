// The bars between tables that stand together.

import type { Table } from "../connection";
import { type Block, blockOf } from "../room/geometry";

export interface Link { x1: number; y1: number; x2: number; y2: number }

const Farthest = 130;
const Beside = 22;
const middle = (b: Block): [number, number] => [b.x + b.width / 2, b.y + b.height / 2];
const between = (a: Block, b: Block): number => {
  const [[x1, y1], [x2, y2]] = [middle(a), middle(b)];
  return Math.hypot(x1 - x2, y1 - y2);
};

/** The shortest way to connect some tables of a room. Only neighbours: a bar across others would look as if they belong to it. */
export function linksOf(together: Table[], all: Table[]): Link[] {
  const blocks = together.map(blockOf).filter(b => b !== null);
  const others = all.filter(t => !together.includes(t)).map(blockOf).filter(b => b !== null);
  const [done, rest] = [blocks.slice(0, 1), blocks.slice(1)];
  const found: [Block, Block][] = [];
  while (rest.length > 0) {
    const [nearest] = done.flatMap(a => rest.map((b): [Block, Block] => [a, b])).sort((one, other) => between(...one) - between(...other));
    found.push(nearest!);
    done.push(nearest![1]);
    rest.splice(rest.indexOf(nearest![1]), 1);
  }
  return found.filter(([a, b]) => gapOf(a, b) <= Farthest && !others.some(o => isCrossed(a, b, o))).map(([a, b]) => {
    const [[x1, y1], [x2, y2]] = [middle(a), middle(b)];
    return { x1, y1, x2, y2 };
  });
}

const gapOf = (a: Block, b: Block): number => Math.max(a.x - b.x - b.width, b.x - a.x - a.width, a.y - b.y - b.height, b.y - a.y - a.height);

function isCrossed(a: Block, b: Block, other: Block): boolean {
  const [[x1, y1], [x2, y2]] = [middle(a), middle(b)];
  return Array.from({ length: 21 }, (_, i) => [x1 + (x2 - x1) * i / 20, y1 + (y2 - y1) * i / 20] as const)
    .some(([x, y]) => x > other.x - Beside && x < other.x + other.width + Beside && y > other.y - Beside && y < other.y + other.height + Beside);
}
