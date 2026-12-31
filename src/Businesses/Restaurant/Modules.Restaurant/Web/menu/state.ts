// The menu as the restaurant pages keep it, with types.

import { useReducer } from "react";
import { useChanges } from "@screens/shared/changes";
import { type Answer, may, onSite, type Site } from "@screens/shared/engine";
import { toPaisa } from "@pages/shared/amounts.js";
import { data, findSoldOut, placeOf, refresh } from "../../Pages/data.js";
import type { Category, Item, Modifier, Size } from "../connection";

export const categories = (): Category[] => data.groups;
export const items = (): Item[] => data.dishes;
export const modifiers = (): Modifier[] => data.extras;

/** The first one is for whatever says nothing about it. */
export const taxCategories = (): string[] => (data.site as Site | null)?.taxCategories ?? [];

type Gone = Answer<"ListSoldOut">[number];

/** What somebody marked: the whole item, or exactly this size. */
export const findGone = (item: Item, size?: Size): Gone | undefined => findSoldOut(item, size);

/** The kitchen station that prepares a category. Undefined if there is none. */
export const stationOf = (category: Category): { name: string } | undefined => placeOf(category.groupId);

export const seesCosts = (): boolean => may("restaurant.manage-costs");

/** Only the site itself knows what is there at the moment. */
export const seesAvailability = (): boolean => onSite();

export const nextPosition = (list: { position: number }[]): number => Math.max(0, ...list.map(one => one.position)) + 1;
export const paisaOf = (price: string | number): number => toPaisa(price) ?? 0;

/** Draws again after each change, and gives what reads the menu again after an own one. */
export function useMenu(): () => Promise<void> {
  const [, draw] = useReducer((count: number) => count + 1, 0);
  useChanges(type => { if (type === null || !type.startsWith("order.")) draw(); });
  return async () => {
    await refresh(null);
    draw();
  };
}

/** Finds by every word in the code or in one of the names. */
export function matches(text: string): (one: { code?: string; name: string; attributes?: Record<string, string> }) => boolean {
  const words = text.toLowerCase().split(/\s+/).filter(word => word);
  return ({ code = "", name, attributes }) => words.every(word => `${code} ${name} ${attributes?.["second-name"] ?? ""}`.toLowerCase().includes(word));
}
