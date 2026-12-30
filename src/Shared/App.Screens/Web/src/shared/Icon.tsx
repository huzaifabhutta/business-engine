import { drawingOf } from "../../../Pages/shared/icons.js";

/** One of our own drawings. Words always stand beside it or in its label. */
export const Icon = ({ name }: { name: string }) => <svg viewBox="0 0 24 24" className="icon" aria-hidden="true"><path d={drawingOf(name)} /></svg>;
