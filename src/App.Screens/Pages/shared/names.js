// The names of everyone who works here or did before, because old bills and reports only know their IDs.

import * as api from "./api.js";

let names = new Map();

export async function readNames() {
  names = new Map((await api.ask("ListStaffNames")).map(s => [s.userId, s.name]));
}

export const nameOf = userId => names.get(userId);
