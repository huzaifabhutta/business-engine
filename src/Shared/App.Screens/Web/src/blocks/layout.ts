// How a person arranged a page: the order of its blocks, how wide each is, and which are hidden. The engine keeps it for the person, not for the device.

import { useState } from "react";
import * as api from "../../../Pages/shared/api.js";
import { type Answer, ask, send } from "../shared/engine";
import { say, sayProblem } from "../shared/messages";
import { useAnswer } from "../shared/useAnswer";
import { t } from "../shared/words";

/** In sixths of the page. */
export const widths = [2, 3, 4, 6] as const;

/** A block that a page can show. */
export interface Part {
  name: string;
  title: string;
  width: typeof widths[number];

  /** It only appears for whoever adds it. */
  isExtra?: boolean;
}

export type Place = NonNullable<Answer<"ReadPageLayout">["blocks"]>[number];

/** What a later version adds appears by itself, after what the person arranged. */
function arrange(parts: Part[], saved: Place[] | null): Place[] {
  const known = (saved ?? []).filter(place => parts.some(part => part.name === place.name));
  const added = parts.filter(part => !known.some(place => place.name === part.name));
  return [...known, ...added.map(({ name, width, isExtra }) => ({ name, width, isHidden: isExtra === true }))];
}

export interface Layout {
  page: string;
  parts: Part[];
  places: Place[];
  isEditing: boolean;

  /** Shows it like this until it is saved. */
  change: (places: Place[]) => void;
  begin: () => void;
  reset: () => void;
  cancel: () => void;
  save: () => Promise<void>;
}

/** Null until it is known, so that no block moves while somebody reads. */
export function useLayout(page: string, parts: Part[]): Layout | null {
  // Without an answer the original page is better than none.
  const [saved, readAgain] = useAnswer<Answer<"ReadPageLayout">>(() => ask("ReadPageLayout", { page }).catch(() => ({ blocks: null })));
  const [draft, setDraft] = useState<Place[] | null>(null);
  if (!saved) return null;

  const original = arrange(parts, null);
  const places = draft ?? arrange(parts, saved.blocks);
  const save = async () => {
    try {
      const isOriginal = JSON.stringify(places) === JSON.stringify(original);
      await send("SavePageLayout", { page, blocks: isOriginal ? null : places });
      await readAgain();
      setDraft(null);
      say(t("layout.saved"));
    } catch (problem) { sayProblem(problem); }
  };
  return { page, parts, places, isEditing: draft !== null, change: setDraft, begin: () => setDraft(places), reset: () => setDraft(original), cancel: () => setDraft(null), save };
}

/** Support that was let in only looks. */
export const canArrange = (): boolean => api.person()?.isVisitor !== true;

/** Puts a block before or after another one. */
export function put(places: Place[], name: string, beside: string, isAfter: boolean): Place[] {
  const moved = places.find(place => place.name === name);
  if (!moved || name === beside) return places;
  const others = places.filter(place => place !== moved);
  const at = others.findIndex(place => place.name === beside) + (isAfter ? 1 : 0);
  return [...others.slice(0, at), moved, ...others.slice(at)];
}

/** One place up or down among those that are shown, or null at the end. */
export function step(places: Place[], name: string, by: 1 | -1): Place[] | null {
  const shown = places.filter(place => !place.isHidden);
  const other = shown[shown.findIndex(place => place.name === name) + by];
  return other ? put(places, name, other.name, by === 1) : null;
}

export const alter = (places: Place[], name: string, change: Partial<Place>): Place[] => places.map(place => place.name === name ? { ...place, ...change } : place);
