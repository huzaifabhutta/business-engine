// What guests want who order on their own phone: orders that somebody has to look at, and calls. A line on every page, until all are answered.

import { useRef, useState } from "react";
import { count, lineTotal, rupees } from "../../../Pages/shared/amounts.js";
import { dateAndTime } from "../../../Pages/shared/parts.js";
import { useChanges } from "../shared/changes";
import { type Answer, ask, type Command, send } from "../shared/engine";
import { ActionButton, Field, Form, SendButton } from "../shared/Form";
import { Sheet } from "../shared/Sheet";
import { useAnswer } from "../shared/useAnswer";
import { isKnown, t, type Word } from "../shared/words";
import type { Business } from "./pages";

type Request = Answer<"ListRequests">[number];
type Reply = (isAccepted: boolean, reason: string | null) => Promise<unknown>;

interface Wishes {
  requests: Answer<"ListRequests">;
  calls: Answer<"ListCalls">;
}

// In case a change was missed.
const AskEvery = 20_000;

const openOf = ({ requests }: Wishes) => requests.filter(r => r.isAccepted === null).length;

export function GuestLine({ placeOf }: { placeOf: Business["placeOf"] }) {
  const newest = useRef<Wishes>({ requests: [], calls: [] });
  const [wishes, readAgain] = useAnswer(async () => {
    const [requests, calls] = await Promise.all([ask("ListRequests"), ask("ListCalls")]);
    return newest.current = { requests, calls };
  }, AskEvery, { isQuiet: true });
  const [isOpen, setOpen] = useState(false);
  useChanges(change => change === null || /^(request|call)\./.test(change) ? readAgain() : null);
  if (!wishes) return null;

  const answer = async (sending: Promise<unknown>) => {
    // Somebody else may have been quicker.
    try { await sending; } finally { await readAgain(); }

    // Whoever answered the last one goes on with their work. If somebody else did, the sheet stays and says so.
    if (openOf(newest.current) + newest.current.calls.length === 0) setOpen(false);
  };
  const { requests, calls } = wishes;
  const open = openOf(wishes);
  return (
    <>
      {open + calls.length > 0 && (
        <button type="button" className="guest-line" onClick={() => setOpen(true)}>
          {open > 0 && <span>{t("guests.orders", { count: open })}</span>}
          {calls.length > 0 && <span>{t("guests.calls", { count: calls.length })}</span>}
          <span className="guest-answer">{t("guests.look")}</span>
        </button>
      )}
      {isOpen && (
        <Sheet title={t("guests.title")} onClose={() => setOpen(false)}>
          <div className="guest-list">
            {requests.length + calls.length === 0 && <p className="empty">{t("guests.none")}</p>}
            {calls.map(call => (
              <section key={call.callId} className="guest-card call">
                <h3><bdi>{call.place}</bdi></h3>
                <p>{isKnown(`call.${call.topic}`) ? t(`call.${call.topic}` as Word) : call.topic} · <bdi>{clock(call.calledAt)}</bdi></p>
                {isKnown(`call.${call.topic}-explain`) && <p>{t(`call.${call.topic}-explain` as Word)}</p>}
                <div className="actions"><ActionButton className="main" run={() => answer(send("EndCall", { callId: call.callId }))}>{t(isKnown(`guests.end-${call.topic}`) ? `guests.end-${call.topic}` as Word : "guests.going")}</ActionButton></div>
              </section>
            ))}
            {requests.map(request => (
              <RequestCard key={request.content.orderId} request={request} place={placeOf(request.content) ?? t("guests.elsewhere")}
                reply={(isAccepted, reason) => answer(send("AnswerRequest", { orderId: request.content.orderId, isAccepted, reason } satisfies Command<"AnswerRequest">))} />
            ))}
          </div>
        </Sheet>
      )}
    </>
  );
}

function RequestCard({ request: { content, requestedAt, isAccepted }, place, reply }: { request: Request; place: string; reply: Reply }) {
  const [isRefusing, setRefusing] = useState(false);
  return (
    <section className="guest-card">
      <h3><bdi>{place}</bdi></h3>
      <p className="hint"><bdi>{clock(requestedAt)}</bdi></p>
      <ul className="plain">
        {content.lines.map(l => (
          <li key={l.lineId}>
            <span className="line-count">{count(l.quantity)}</span>
            <span className="line-name"><bdi>{l.name}</bdi>{l.attributes?.note && <small><bdi>{l.attributes.note}</bdi></small>}</span>
            <span>{rupees(lineTotal(l))}</span>
          </li>
        ))}
      </ul>
      {isAccepted !== null ? <p className="hint">{t("guests.confirming")}</p>
        : isRefusing ? (
          <Form onSend={values => reply(false, values.text("reason"))}>
            <Field label={t("guests.why")}><input name="reason" required maxLength={200} autoComplete="off" autoFocus placeholder={t("guests.why-example")} /></Field>
            <div className="actions"><SendButton className="danger">{t("guests.refuse")}</SendButton><button type="button" onClick={() => setRefusing(false)}>{t("cancel")}</button></div>
          </Form>
        ) : (
          <div className="actions">
            <ActionButton className="main" run={() => reply(true, null)}>{t("guests.accept")}</ActionButton>
            <button type="button" onClick={() => setRefusing(true)}>{t("guests.refuse")}</button>
          </div>
        )}
    </section>
  );
}

const clock = (time: string): string => dateAndTime(time).split(" ")[1] ?? "";
