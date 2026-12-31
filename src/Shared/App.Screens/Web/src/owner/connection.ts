// What an owner can ask and do over the internet, and the words of these pages, with types.

import type { words } from "../../../Pages/apps/owner/words.js";
import * as api from "../../../Pages/shared/api.js";
import type { Commands, Queries } from "../../generated/online";
import { connect } from "../shared/engine";
import { t as say, type Word } from "../shared/words";

export const { ask, send, sendTo } = connect<Commands, Queries>();

export type Answer<Name extends keyof Queries> = Queries[Name]["gives"];
export type Command<Name extends keyof Commands> = Commands[Name]["asks"];
export type OwnerWord = keyof typeof words;
export const t = say as (key: OwnerWord | Word, values?: Record<string, string | number>) => string;

/** Somebody is signed in now. "isVisitor" is for support, which changes nothing. */
export const begin = (answer: Commands["SignInWithPassword"]["gives"], isVisitor = false): void => api.enter(answer, isVisitor);

/** Whether this browser already speaks a language that somebody chose. */
export const hasLanguage = (): boolean => Boolean(api.recall("language"));
