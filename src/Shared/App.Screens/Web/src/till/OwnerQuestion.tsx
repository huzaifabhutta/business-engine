// An owner somewhere else can allow a discount too. Until they answer, a manager can still do it here with a PIN.

import { useEffect, useEffectEvent, useRef, useState } from "react";
import { type Answer, ask, newId, send } from "../shared/engine";
import { ActionButton } from "../shared/Form";
import { say } from "../shared/messages";
import { clockTime } from "../shared/text";
import { t } from "../shared/words";

type Question = Answer<"ReadOwnerQuestion">;

/** What the owners are asked. */
export interface Asked {
  subjectId: string;
  amount: string;

  /** Where the customer is, as the staff call it. */
  place?: string | null;
}

interface OwnerQuestionProps {
  asked: Asked;

  /** The reason that was typed, or null after asking for one. */
  readReason: () => string | null;
  whenApproved: () => Promise<unknown>;
}

// The answer comes over the internet, and the customer waits at the table.
const LookEvery = 1500;

export function OwnerQuestion({ asked, readReason, whenApproved }: OwnerQuestionProps) {
  const [question, setQuestion] = useState<Question | null>(null);
  const waiting = useRef<string | null>(null);

  // Whoever closes the sheet does not wait any more.
  useEffect(() => () => { if (waiting.current) void send("WithdrawQuestion", { questionId: waiting.current }).catch(() => { /* It ends by itself. */ }); }, []);

  const over = useEffectEvent(async (now: Question) => {
    if (waiting.current !== now.questionId) return;
    waiting.current = null;
    setQuestion(null);
    const name = now.answeredBy ?? "";
    if (now.state === "Approved") { await whenApproved(); say(t("owners.approved", { name })); return; }
    say(now.state === "Declined" ? t("owners.declined", { name }) : t(now.state === "NobodyThere" ? "owners.nobody" : "owners.ended"), "bad");
  });

  const questionId = question?.questionId;
  useEffect(() => {
    if (!questionId) return undefined;
    const timer = setInterval(() => {
      ask("ReadOwnerQuestion", { questionId }).then(now => now.state === "Waiting" ? undefined : over(now)).catch(() => { /* It looks again. */ });
    }, LookEvery);
    return () => clearInterval(timer);
  }, [questionId]);

  if (question) return (
    <div className="owner-question" role="status">
      <p>{t("owners.waiting", { time: clockTime(question.endsAt) })}</p>
      <ActionButton run={async () => {
        waiting.current = null;
        await send("WithdrawQuestion", { questionId: question.questionId });
        setQuestion(null);
      }}>{t("owners.withdraw")}</ActionButton>
    </div>
  );
  return (
    <ActionButton run={async () => {
      const reason = readReason();
      if (reason === null) return;
      const sent = await send("AskOwners", { questionId: newId(), reason, place: asked.place ?? null, subjectId: asked.subjectId, amount: asked.amount });
      waiting.current = sent.questionId;
      setQuestion(sent);
    }}>{t("owners.ask")}</ActionButton>
  );
}
