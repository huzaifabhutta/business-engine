// What stands in the details of an entry, in words of the reader.

import { count, rupees, toPaisa } from "../../../Pages/shared/amounts.js";
import type { Answer } from "../shared/engine";
import { dayText } from "../shared/text";
import { isKnown, t, type Word } from "../shared/words";

export type Entry = Answer<"SearchActivity">["entries"][number];
type Fact = Entry["facts"][number];

const money = (text: string) => rupees(toPaisa(text) ?? 0);
const percent = (text: string) => `${count(text)}%`;
const yesOrNo = (text: string) => t(text === "true" ? "yes" : "no");

/** Words of the engine have words for people in one of these lists. */
const wordIn = (...lists: string[]) => (text: string) => {
  const list = lists.find(name => isKnown(name + text));
  return list === undefined ? text : t((list + text) as Word);
};

// Whatever is not here means nothing to a person, and stays out.
const values: Record<string, (text: string) => string> = {
  invoiceNumber: String, original: String, replaced: String, creditNote: String, quantity: count, unitPrice: money, price: money, cost: money, amount: money, limit: money, discount: money, net: money, tax: money,
  total: money, due: money, expected: money, counted: money, difference: money, change: count, kind: wordIn("cash.", "activity.value."), method: wordIn("method."), role: wordIn("role."),
  from: wordIn("activity.value."), to: wordIn("activity.value."), availability: wordIn("activity.value."), state: wordIn("activity.value."), status: wordIn("activity.value."), given: wordIn("permission."),
  taken: wordIn("permission."), module: wordIn("part."), part: wordIn("part."), isOn: yesOrNo, isActive: yesOrNo, isAccepted: yesOrNo, hasLogo: yesOrNo, group: String, groups: String,
  added: count, secondName: String, reason: String, approvedBy: String, businessDate: dayText, startsOn: dayText, percent, operatorDiscountPercent: percent, businessName: String, siteName: String, address: String,
  taxRegistration: String, closingLine: String, language: wordIn("activity.value."), topic: String, visitor: String, stationCode: String, number: String, seats: count, name: String, value: String,
};

/** The lines below an entry. A name that is above them already is not said again. */
export const factTexts = (entry: Entry): string[] => entry.facts
  .filter(({ name, now, before }) => name in values && !((name === "name" || name === "invoiceNumber") && (now ?? before) === entry.subject && before === null))
  .map(textOf);

function textOf({ name, of, before, now }: Fact): string {
  const show = (text: string) => values[name]?.(text) ?? text;
  const label = isKnown(`fact.${name}`) ? t(`fact.${name}` as Word) : name;
  const title = of === null ? label : `${of} · ${label}`;
  if (before === null) return `${title}: ${show(now ?? "")}`;
  return now === null ? t("activity.removed", { name: title, before: show(before) }) : `${title}: ${show(before)} ${document.dir === "rtl" ? "←" : "→"} ${show(now)}`;
}
