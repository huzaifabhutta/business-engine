// The words with types: a key that is in no list stops the build.

import * as words from "../../../Pages/shared/words.js";
import type { Site } from "../../generated/engine";

export type Word = keyof ReturnType<typeof words.allWords>;

export const t = (key: Word, values?: Record<string, string | number>): string => words.t(key, values);

/** Whether there are words for a code that the engine gave. */
export const isKnown = (key: string): boolean => words.isKnown(key);

export const speak = (language: string): void => words.speak(language);

/** Says in plain words why something did not work. */
export const explain = (problem: unknown): string => words.explain(problem);

/** From English to Urdu, or back. The device remembers it. */
export { changeLanguage } from "../../../Pages/shared/language.js";

/** The words of this kind of business, such as the one for an employee. */
export const takeWordsOf = (site: Site): void => words.speak(words.currentLanguage(), site.labels);
