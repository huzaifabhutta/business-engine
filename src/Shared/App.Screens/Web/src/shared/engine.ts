// The engine with types. It is the same connection and the same session as that of the other pages.

import * as api from "../../../Pages/shared/api.js";
import { currentLanguage } from "../../../Pages/shared/words.js";
import type { Commands, Queries, Site } from "../../generated/engine";

export type { Site };
export type Person = Site["staff"][number];
export type Role = Person["role"];
export type Answer<Name extends keyof Queries> = Queries[Name]["gives"];
export type Command<Name extends keyof Commands> = Commands[Name]["asks"];

/** Asks the engine. A query without questions needs no second argument. */
export const ask = <Name extends keyof Queries>(name: Name, ...query: Queries[Name]["asks"] extends Record<string, never> ? [] : [Queries[Name]["asks"]]): Promise<Answer<Name>> =>
  api.ask(name, query[0] ?? {});

/** Sends a change. The same change never happens twice, even if it is sent again. */
export const send = <Name extends keyof Commands>(name: Name, command: Commands[Name]["asks"]): Promise<Commands[Name]["gives"]> => api.send(name, command);

interface Operations { [name: string]: { asks: unknown; gives: unknown } }

/** The same connection for the operations of one kind of business, with its own types. */
export const connect = <Commands extends { [Name in keyof Commands]: Operations[string] }, Queries extends { [Name in keyof Queries]: Operations[string] }>() => ({
  ask: <Name extends keyof Queries & string>(name: Name, ...query: Queries[Name]["asks"] extends Record<string, never> ? [] : [Queries[Name]["asks"]]): Promise<Queries[Name]["gives"]> => api.ask(name, query[0] ?? {}),
  send: <Name extends keyof Commands & string>(name: Name, command: Commands[Name]["asks"]): Promise<Commands[Name]["gives"]> => api.send(name, command),

  /** Sends a change to another site of the business. */
  sendTo: <Name extends keyof Commands & string>(siteId: string, name: Name, command: Commands[Name]["asks"]): Promise<Commands[Name]["gives"]> => api.send(name, command, undefined, siteId),
});

export const newId: () => string = api.newId;
export const person = (): { userId: string; name: string; role: Role; code: string | null } | null => api.person();
/** Whether the person who is signed in may do something. */
export const may = (permission: string): boolean => api.may(permission);

/** Why the engine did not do something. */
export interface Refusal extends Error {
  code: string;
  details: Record<string, unknown>;
}

/** The code of a refusal, or null if there was no answer at all. */
export const codeOf = (problem: unknown): string | null => problem instanceof api.Refused ? (problem as Refusal).code : null;
export const damaged: string = api.damaged;

export const database = (): { isTest: boolean; otherDatabase: number | null } | null => api.database();
export const otherDatabase = (): string | null => api.otherDatabase();

/** Null as long as the site is not set up. */
export const findSite = (): Promise<object | null> => api.findSite();
export const readSite = (): Promise<Site> => api.readSite(currentLanguage());
export const introduce = (name: string): Promise<void> => api.introduce(name);
export const signIn = (user: Person, pin: string): Promise<Commands["SignIn"]["gives"]> => api.signIn(user, pin);

/** False for an owner who came in over the internet. That browser is no device of the site. */
export const onSite = (): boolean => api.onSite();

export const deviceId = (): string => api.device().deviceId;
