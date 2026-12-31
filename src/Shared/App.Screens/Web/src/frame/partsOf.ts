import { person, type Site } from "../shared/engine";

/** Whatever decides which pages there are. When it changes, an application begins again with others. */
export const partsOf = ({ modules, parts = [], staff }: Site): string => [...modules, ...parts, ...staff.find(one => one.userId === person()?.userId)?.permissions ?? []].join();
