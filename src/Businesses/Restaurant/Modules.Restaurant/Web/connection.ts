// The engine and the words of this kind of business, with types.

import { connect } from "@screens/shared/engine";
import { t as say } from "@screens/shared/words";
import type { Commands, Queries } from "@generated/restaurant";
import { words } from "../Pages/words.js";

export const { ask, send } = connect<Commands, Queries>();

export type TablePlan = Queries["restaurant.ListTables"]["gives"];
export type Area = TablePlan["areas"][number];
export type Table = TablePlan["tables"][number];
export type TablePlace = NonNullable<Table["place"]>;
export type RoomPart = NonNullable<TablePlan["parts"]>[number];
export type PartKind = RoomPart["kind"];

export type RoomWord = keyof typeof words;
export const t = say as (key: RoomWord | Parameters<typeof say>[0], values?: Record<string, string | number>) => string;
