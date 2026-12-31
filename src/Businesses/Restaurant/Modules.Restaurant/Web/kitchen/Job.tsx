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

/** "14 min", or "3 h 5 min" after the first hour. */
const timeOf = (minutes: number) => minutes < 60 ? t("minutes", { count: minutes }) : t("kitchen.hours", { hours: Math.floor(minutes / 60), minutes: minutes % 60 });

function Head({ ticket, minutes, station, children }: { ticket: Ticket; minutes: number; station?: string | undefined; children?: ReactNode }) {
  const about = [nameOf(ticket.waiterId) as string | null, station].filter(part => part).join(" · ");
  return <div className="job-head"><h3>{titleOf(ticket)}</h3>{about && <small>{about}</small>}<span className="job-time">{children}{timeOf(minutes)}</span></div>;
}

interface JobProps {
  ticket: Ticket;

  /** Which station makes it, where a screen shows more than one. */
  station: string | undefined;
  language: Language;
  isCrossed: (line: number) => boolean;
  cross: (line: number) => void;
  finish: () => Promise<void>;
}

/** One ticket of a station. A finished item is crossed off with one touch, and the last one finishes the ticket. */
export function Job({ ticket, station, language, isCrossed, cross, finish }: JobProps) {
  const age = ageOf(ticket);
  const mustStop = isCancelled(ticket);
  return (
    <article className={`job ${mustStop ? "cancelled" : age ?? ""}`} data-ticket={ticket.number}>
      <Head ticket={ticket} minutes={minutesSince(ticket.sentAt)} station={station}>{age === "late" && `${t(age)} · `}</Head>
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

interface ReadyJobProps {
  /** What is ready for the same guests. */
  tickets: Ticket[];

  /** Everything that guests still wait for, to say whether more is coming for these. */
  all: Ticket[];
  language: Language;
  serve: () => Promise<void>;
}

export function ReadyJob({ tickets, all, language, serve }: ReadyJobProps) {
  const [first] = tickets;
  if (!first) return null;
  const lines = (some: Ticket[]) => some.reduce((sum, ticket) => sum + ticket.lines.length, 0);
  const theirs = all.filter(ticket => ticket.orderId === first.orderId);
  const isMissing = theirs.some(ticket => !ticket.doneAt);
  return (
    <article className="job ready" data-ticket={first.number}>
      <Head ticket={first} minutes={Math.max(...tickets.map(ticket => minutesSince(ticket.doneAt!)))} />
      {isMissing && <p className="job-rest">{t("kitchen.of", { done: lines(theirs.filter(ticket => ticket.doneAt)), all: lines(theirs) })}</p>}
      <ul>{tickets.flatMap(ticket => ticket.lines.map((line, i) => <li key={`${ticket.number}-${i}`}><Line line={line} language={language} /></li>))}</ul>
      <ActionButton className="dark" run={serve}>{t(first.guests.table ? "waiter.mark-served" : "kitchen.hand-over")}</ActionButton>
    </article>
  );
}
