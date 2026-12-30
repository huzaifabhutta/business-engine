// The engine with types. It is the same connection and the same session as that of the other pages.

import * as api from "../../../Pages/api.js";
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

export const newId: () => string = api.newId;
export const person = (): { userId: string; name: string; role: Role } => api.person();
export const deviceId = (): string => api.device().deviceId;
