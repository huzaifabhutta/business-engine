import { secondNameOf } from "@pages/shared/parts.js";
import { data } from "../../Pages/data.js";
import type { TicketLine } from "./tickets";

/** In which language a screen names the dishes. Not everybody in a kitchen reads the same one. */
export const languages = ["both", "en", "ur"] as const;
export type Language = (typeof languages)[number];

export function DishName({ line, language }: { line: TicketLine; language: Language }) {
  const item = data.items.get(line.itemId ?? "");
  const second = item && secondNameOf(item) as string | null;
  if (!second || language === "en") return <bdi>{line.name}</bdi>;

  // The size has only one name.
  const size = line.name.startsWith(item.name) ? line.name.slice(item.name.length).replace(/^,/, "") : "";
  const urdu = <span className="other-name" lang="ur" dir="rtl">{second}{size && <bdi lang="en">{size}</bdi>}</span>;
  return language === "ur" ? urdu : <><bdi>{line.name}</bdi>{urdu}</>;
}
