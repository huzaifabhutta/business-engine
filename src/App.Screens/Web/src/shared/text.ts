// How dates and names are written, the same as on the other pages.

import * as parts from "../../../Pages/shared/parts.js";

/** From 2026-12-28, as the engine writes it, to 28-12-2026. */
export const dayText: (day: string) => string = parts.dayText;
export const dateAndTime: (time: string | number) => string = parts.dateAndTime;

/** The end of the ID of a device. People compare it by eye, so that a manager approves the right one. */
export const shortCode = (id: string): string => id.slice(-4).toUpperCase();
