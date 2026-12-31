// What the staff of the branches wait for. Somebody stands beside a customer, so it is read again every few seconds.

import { useChanges } from "../shared/changes";
import { useAnswer } from "../shared/useAnswer";
import { type Answer, ask } from "./connection";

export type SiteQuestion = Answer<"ListOwnerQuestions">[number];

const LookEvery = 4000;
let last: SiteQuestion[] = [];

// A phone in a pocket asks nothing.
const read = async (): Promise<SiteQuestion[]> => {
  if (document.visibilityState === "visible") last = await ask("ListOwnerQuestions");
  return last;
};

export function useQuestions(): SiteQuestion[] | null {
  const [questions, readAgain] = useAnswer(read, LookEvery, { isQuiet: true });
  useChanges(readAgain);
  return questions;
}
