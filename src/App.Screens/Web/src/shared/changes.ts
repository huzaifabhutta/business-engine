import { createContext, useContext, useEffect, useEffectEvent } from "react";

/** The type of what changed, or null if anything can have changed. */
export type Change = string | null;
export type Listener = (change: Change) => unknown;

/** Whoever wants to know what changed, as long as they are on the screen. */
export const Listeners = createContext<Set<Listener>>(new Set());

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
