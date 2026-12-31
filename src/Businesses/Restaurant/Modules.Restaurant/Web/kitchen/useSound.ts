import { useEffect, useReducer } from "react";
import { isSilenced, isSoundOn, turnSound, wake } from "@pages/shared/sound.js";

/** Whether new orders are heard. A browser stays silent until somebody touched the page. */
export function useSound(): { isOn: boolean; isSilent: boolean; turn: () => void } {
  const [, draw] = useReducer((times: number) => times + 1, 0);
  useEffect(() => {
    const touched = () => { if (isSilenced()) void wake().then(draw); };
    window.addEventListener("click", touched);
    void wake().then(draw);
    return () => window.removeEventListener("click", touched);
  }, []);
  return { isOn: isSoundOn(), isSilent: isSilenced(), turn: () => void turnSound(!isSoundOn()).then(draw) };
}
