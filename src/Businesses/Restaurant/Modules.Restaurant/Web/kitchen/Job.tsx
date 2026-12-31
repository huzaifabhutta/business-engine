import type { ReactNode } from "react";
import { count } from "@pages/shared/amounts.js";
import { nameOf } from "@pages/shared/names.js";
import { ActionButton } from "@screens/shared/Form";
import { minutesSince } from "../../Pages/data.js";
import { t } from "../connection";
import { DishName, type Language } from "./DishName";
import { ageOf, isCancelled, type Ticket, type TicketLine, titleOf } from "./tickets";

const Line = ({ line, language }: { line: TicketLine; language: Language }) => (
  <><b>{count(line.quantity)}</b><span><DishName line={line} language={language} />{line.note && <em>{line.note}</em>}</span></>
);

function Head({ ticket, minutes, children }: { ticket: Ticket; minutes: number; children?: ReactNode }) {
  const waiter = nameOf(ticket.waiterId) as string | null;
  return <div className="job-head"><div><h2>{titleOf(ticket)}</h2>{waiter && <small>{waiter}</small>}</div><span>{children}<b>{t("minutes", { count: minutes })}</b></span></div>;
}

interface JobProps {
  ticket: Ticket;
  language: Language;
  isCrossed: (line: number) => boolean;
  cross: (line: number) => void;
  finish: () => Promise<void>;
}

/** One ticket of a station. A finished item is crossed off with one touch, and the last one finishes the ticket. */
export function Job({ ticket, language, isCrossed, cross, finish }: JobProps) {
  const age = ageOf(ticket);
  const mustStop = isCancelled(ticket);
  return (
    <article className={`job ${mustStop ? "cancelled" : age ?? ""}`} data-ticket={ticket.number}>
      <Head ticket={ticket} minutes={minutesSince(ticket.sentAt)}>{age && <strong>{t(age)}</strong>}</Head>
      {mustStop && <p className="job-stop">{t("do-not-make")}</p>}
      <ul>
        {ticket.lines.map((line, i) => (
          <li key={i}>{mustStop ? <Line line={line} language={language} />
            : <button type="button" aria-pressed={isCrossed(i)} onClick={() => cross(i)}><Line line={line} language={language} /></button>}</li>
        ))}
      </ul>
      <ActionButton className={mustStop ? "danger" : "main"} run={finish}>{t(mustStop ? "understood" : "done")}</ActionButton>
    </article>
  );
}

/** Everything that is ready for the same guests. */
export function ReadyJob({ tickets, language, serve }: { tickets: Ticket[]; language: Language; serve: () => Promise<void> }) {
  const [first] = tickets;
  if (!first) return null;
  return (
    <article className="job ready" data-ticket={first.number}>
      <Head ticket={first} minutes={Math.max(...tickets.map(ticket => minutesSince(ticket.doneAt!)))} />
      <ul>{tickets.flatMap(ticket => ticket.lines.map((line, i) => <li key={`${ticket.number}-${i}`}><Line line={line} language={language} /></li>))}</ul>
      <ActionButton className="dark" run={serve}>{t(first.guests.table ? "waiter.mark-served" : "kitchen.hand-over")}</ActionButton>
    </article>
  );
}
