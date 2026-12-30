// The words with types: a key that is in no list stops the build.

import * as words from "../../../Pages/words.js";

export type Word = keyof ReturnType<typeof words.allWords>;

export const t = (key: Word, values?: Record<string, string | number>): string => words.t(key, values);

/** Says in plain words why something did not work. */
export const explain = (problem: unknown): string => words.explain(problem);
