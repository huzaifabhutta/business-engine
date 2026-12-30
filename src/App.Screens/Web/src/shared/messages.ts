// The one short message at the edge of the screen, for old and new pages.

import { say as show } from "../../../Pages/shared/dom.js";
import { explain } from "./words";

export const say = (text: string): void => show(text, "good");
export const sayProblem = (problem: unknown): void => show(explain(problem), "bad");
