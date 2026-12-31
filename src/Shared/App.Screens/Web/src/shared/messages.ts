// The one short message at the edge of the screen, for old and new pages.

import { hush as empty, say as show } from "../../../Pages/shared/dom.js";
import { explain } from "./words";

export const say = (text: string, kind: "good" | "bad" = "good"): void => show(text, kind);
export const sayProblem = (problem: unknown): void => show(explain(problem), "bad");

/** What was wrong is right now. */
export const hush = (): void => empty();
