import { useSyncExternalStore } from "react";

/** Whether the window is as described, for example "(min-width: 700px)". For what a style sheet alone cannot do. */
export function useMedia(description: string): boolean {
  return useSyncExternalStore(
    changed => {
      const media = matchMedia(description);
      media.addEventListener("change", changed);
      return () => media.removeEventListener("change", changed);
    },
    () => matchMedia(description).matches);
}
