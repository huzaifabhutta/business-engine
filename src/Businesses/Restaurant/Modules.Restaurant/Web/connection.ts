// The engine and the words of this kind of business, with types.

import { type Answer, connect } from "@screens/shared/engine";
import { t as say } from "@screens/shared/words";
import type { Commands, Queries } from "@generated/restaurant";
import type { Commands as CodeCommands, Queries as CodeQueries } from "@generated/selfordering";
import { words } from "../Pages/words.js";

/** The restaurant itself, and the codes on its tables. */
export const { ask, send } = connect<Commands & CodeCommands, Queries & CodeQueries>();

type Menu = Queries["restaurant.ReadMenu"]["gives"];
export type Category = Menu["groups"][number];
export type Dish = Menu["dishes"][number];
export type Size = Dish["sizes"][number];
export type Modifier = Menu["extras"][number];

/** A dish on the menu together with the item of the engine. */
export type Item = Dish & Answer<"ListItems">[number];
export type Place = Queries["restaurant.ListPlaces"]["gives"][number];
export type Spot = CodeQueries["selfordering.ListSpots"]["gives"][number];
export type Code = CodeQueries["selfordering.DrawCodes"]["gives"][number];
export type MenuRow = Queries["restaurant.CheckMenuRows"]["asks"]["rows"][number];
export type MenuCheck = Queries["restaurant.CheckMenuRows"]["gives"];
export type MenuProblem = MenuCheck["problems"][number];
export type StartingMenu = Queries["restaurant.ListStartingMenus"]["gives"][number];

export type TablePlan = Queries["restaurant.ListTables"]["gives"];
export type Area = TablePlan["areas"][number];
export type Table = TablePlan["tables"][number];
export type PaidTable = Queries["restaurant.ListPaidTables"]["gives"][number];
export type TablePlace = NonNullable<Table["place"]>;
export type RoomPart = NonNullable<TablePlan["parts"]>[number];
export type PartKind = RoomPart["kind"];

export type RoomWord = keyof typeof words;
export const t = say as (key: RoomWord | Parameters<typeof say>[0], values?: Record<string, string | number>) => string;
