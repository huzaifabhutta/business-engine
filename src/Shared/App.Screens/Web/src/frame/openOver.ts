import type { ReactNode } from "react";
import { createRoot } from "react-dom/client";

/** Opens something over any page, also over one that is not made with React. It is gone once "close" was called. */
export function openOver(content: (close: () => void) => ReactNode): void {
  const root = createRoot(document.createElement("div"));
  root.render(content(() => root.unmount()));
}
