// The days that a report is about, and the days that it is compared with.

import { addDays } from "../../../Pages/shared/parts.js";
import type { Word } from "../shared/words";
import type { Period } from "./Periods";

export const comparisons = ["previous", "week", "year", "none"] as const;
export type Comparison = typeof comparisons[number];
export const isComparison = (text: string | undefined): text is Comparison => comparisons.some(one => one === text);

const Week = 7;

/** With both days. */
export const lengthOf = ({ from, to }: Period): number => Math.round((Date.parse(to) - Date.parse(from)) / 86_400_000) + 1;

const shift = ({ from, to }: Period, days: number): Period => ({ from: addDays(from, days), to: addDays(to, days) });

// 29 February has no day a year before, so the last one of that month stands for it.
const yearBefore = (day: string) => `${Number(day.slice(0, 4)) - 1}${day.slice(4) === "-02-29" ? "-02-28" : day.slice(4)}`;

/** Nobody has sold a whole day at noon, so today alone is compared only on request. */
export const usualComparison = (period: Period, today: string): Comparison => period.from >= today ? "none" : "previous";

export function earlier(period: Period, comparison: Comparison): Period | null {
  switch (comparison) {
    case "previous": return shift(period, -lengthOf(period));
    case "week": return shift(period, -Week);
    case "year": return { from: yearBefore(period.from), to: yearBefore(period.to) };
    case "none": return null;
  }
}

/** For a longer period, the week before would be a part of the period itself. For a whole week it is the period before. */
export const possible = (period: Period): Comparison[] => comparisons.filter(one => one !== "week" || lengthOf(period) < Week);

/** The usual periods. */
export function usualPeriods(today: string): [Word, Period][] {
  const month = `${today.slice(0, 8)}01`;
  const lastOfBefore = addDays(month, -1);
  return [
    ["reports.today", { from: today, to: today }], ["reports.yesterday", shift({ from: today, to: today }, -1)], ["reports.week", { from: addDays(today, -6), to: today }],
    ["reports.month", { from: month, to: today }], ["reports.last-month", { from: `${lastOfBefore.slice(0, 8)}01`, to: lastOfBefore }],
  ];
}

export const isSame = (a: Period, b: Period): boolean => a.from === b.from && a.to === b.to;
