// Puts a React page into the frame of the program, which also holds pages without React.

import { createContext, type ReactNode, useContext, useEffect, useEffectEvent } from "react";
import { createRoot } from "react-dom/client";

/** The type of what changed, or null if anything can have changed. */
export type Change = string | null;
type Listener = (change: Change) => unknown;

const Listeners = createContext<Set<Listener>>(new Set());

export interface OpenPage {
  update(change: Change): Promise<unknown>;
  close(): void;

  /** The whole program is drawn again, for example in another language. */
  release(): void;
}

/** Opens a page in a place. The frame tells it what changed, and closes it when another page opens. */
export function mount(place: HTMLElement, page: ReactNode): OpenPage {
  const listeners = new Set<Listener>();
  const root = createRoot(place);
  root.render(<Listeners value={listeners}>{page}</Listeners>);
  const close = () => root.unmount();
  return { update: change => Promise.all([...listeners].map(listener => listener(change))), close, release: close };
}

/** Runs whenever something changed, here or on another device. */
export function useChanges(run: Listener): void {
  const listeners = useContext(Listeners);
  const listener = useEffectEvent(run);
  useEffect(() => {
    const mine: Listener = change => listener(change);
    listeners.add(mine);
    return () => void listeners.delete(mine);
  }, [listeners]);
}
