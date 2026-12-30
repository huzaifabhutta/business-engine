import type { CSSProperties, ReactNode, Ref } from "react";
import { type Table, t, type RoomPart } from "../connection";
import type { Link } from "../join/links";
import { type Block, blockOf, chairsOf, Height, wallOf, Width } from "./geometry";

interface RoomProps {
  tables: Table[];
  parts: RoomPart[];

  /** Bars between tables that stand together, each with the state of their order. */
  links?: (Link & { tone: string })[];

  /** Shows the points that things move along. */
  isEdited?: boolean;
  room?: Ref<HTMLDivElement>;

  /** What can be pressed. It stands on top of the drawing, placed with "placeOf". */
  children: ReactNode;
}

/** One room from above. It is never mirrored, because the real one is not either. */
export function Room({ tables, parts, links = [], isEdited, room, children }: RoomProps) {
  return (
    <div ref={room} className="room" dir="ltr">
      <svg viewBox={`0 0 ${Width} ${Height}`} aria-hidden="true">
        {isEdited && (
          <>
            <defs><pattern id="room-points" width="24" height="24" patternUnits="userSpaceOnUse"><circle cx="12" cy="12" r="1.3" className="room-point" /></pattern></defs>
            <rect x="20" y="14" width={Width - 40} height={Height - 28} fill="url(#room-points)" />
          </>
        )}
        <rect x="20" y="14" width={Width - 40} height={Height - 28} className="room-walls" />
        {parts.map(part => <Part key={part.partId} part={part} />)}
        {links.map(({ tone, ...ends }, i) => <line key={i} {...ends} className={`room-link ${tone}`} />)}
        <g className="room-chairs">
          {tables.flatMap(table => chairsOf(table).map(({ turn, ...chair }, i) => <rect key={`${table.tableId}-${i}`} {...chair} rx="5" transform={turn} />))}
        </g>
      </svg>
      {children}
    </div>
  );
}

/** Puts a button where something stands. */
export const placeOf = ({ x, y, width, height }: Block): CSSProperties => ({ "--x": x, "--y": y, "--w": width, "--h": height }) as CSSProperties;

/** A table with its number, and what else should be read on it. */
export function tableStyle(table: Table): { className: string; style: CSSProperties } {
  return { className: table.place?.shape === "Round" ? "round-table" : "", style: placeOf(blockOf(table)!) };
}

/** Numbers are read from far away. A name needs more room. */
export const TableName = ({ name }: { name: string }) => <span className={name.length > 4 ? "table-name long-name" : "table-name"}>{name}</span>;

function Part({ part }: { part: RoomPart }) {
  const { x, y, width, height } = part;
  if (part.kind === "Door") return <Door {...part} />;
  if (part.kind === "Wall") return <rect x={x} y={y} width={width} height={height} className="room-wall" />;
  const isUpright = height > width;
  const [cx, cy] = [x + width / 2, y + height / 2];
  return (
    <>
      <rect x={x} y={y} width={width} height={height} className="room-fixture" />
      <text x={cx} y={cy} textAnchor="middle" dominantBaseline="central" transform={isUpright && width < 100 ? `rotate(-90 ${cx} ${cy})` : undefined}>{t(part.kind === "Counter" ? "part.Counter" : "part.Kitchen")}</text>
    </>
  );
}

/** A gap in the wall, and the way that the door swings into the room. */
function Door(door: Block) {
  const { x, y, width: size } = door;
  switch (wallOf(door)) {
    case "left": return <><rect x="14" y={y} width="12" height={size} className="room-gap" /><path d={`M20 ${y + size}H${20 + size}A${size} ${size} 0 0 0 20 ${y}`} className="room-door" /></>;
    case "right": return <><rect x={Width - 26} y={y} width="12" height={size} className="room-gap" /><path d={`M${Width - 20} ${y + size}H${Width - 20 - size}A${size} ${size} 0 0 1 ${Width - 20} ${y}`} className="room-door" /></>;
    case "top": return <><rect x={x} y="8" width={size} height="12" className="room-gap" /><path d={`M${x} 14V${14 + size}A${size} ${size} 0 0 0 ${x + size} 14`} className="room-door" /></>;
    case "bottom": return <><rect x={x} y={Height - 20} width={size} height="12" className="room-gap" /><path d={`M${x} ${Height - 14}V${Height - 14 - size}A${size} ${size} 0 0 1 ${x + size} ${Height - 14}`} className="room-door" /></>;
  }
}
