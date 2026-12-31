import { useCallback, useEffect, useRef, useState } from "react";
import { sayProblem } from "./messages";

/** Reads something when a page opens, again on request, and every few milliseconds if wanted. An older answer never replaces a newer one. "isQuiet" is for what nobody opened, so that a problem is not worth a message. When "about" changes, it reads again, and the last answer stays until the next one is here. */
export function useAnswer<Answer>(read: () => Promise<Answer>, every?: number, { isQuiet = false, about = "" } = {}): [answer: Answer | null, readAgain: () => Promise<void>] {
  const [answer, setAnswer] = useState<Answer | null>(null);
  const latest = useRef(read);
  const asked = useRef(0);
  const shown = useRef(0);
  useEffect(() => { latest.current = read; });

  const readAgain = useCallback(async () => {
    const mine = ++asked.current;
    const next = await latest.current();
    if (mine < shown.current) return;
    shown.current = mine;
    setAnswer(next);
  }, []);

  useEffect(() => {
    let isOpen = true;
    readAgain().catch(problem => { if (isOpen && !isQuiet) sayProblem(problem); });

    // The next time comes by itself, so a problem in between is not worth a message.
    const timer = every === undefined ? undefined : setInterval(() => readAgain().catch(() => {}), every);
    return () => { isOpen = false; clearInterval(timer); };
  }, [readAgain, every, isQuiet, about]);
  return [answer, readAgain];
}
