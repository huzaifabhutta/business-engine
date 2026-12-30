import { useEffect, useReducer } from "react";
import { useChanges } from "@screens/shared/changes";
import { untilReleased } from "@pages/shared/dom.js";
import { changesCooking, readCooking } from "../../Pages/cooking.js";
import { keepDrafts } from "../../Pages/draft.js";

const HalfMinute = 30_000;

/** Draws the page again after each change, and every half minute because the minutes go on. Never under a finger, or it would press something else. */
export function useFloor(): () => void {
  const [, drawNow] = useReducer((count: number) => count + 1, 0);
  const draw = () => void untilReleased().then(drawNow);

  // Without news from the kitchen, everything else still works.
  const cook = () => void readCooking().then(draw, () => {});
  useEffect(() => {
    keepDrafts();
    cook();
    const timer = setInterval(draw, HalfMinute);
    return () => clearInterval(timer);
  }, []);
  useChanges(type => {
    draw();
    if (changesCooking(type)) cook();
  });
  return drawNow;
}
