import { useEffect, useReducer, useRef, useState } from "react";
import { count } from "@pages/shared/amounts.js";
import { keep, recall } from "@pages/shared/api.js";
import { untilReleased } from "@pages/shared/dom.js";
import { ring } from "@pages/shared/sound.js";
import { useChanges } from "@screens/shared/changes";
import { Icon } from "@screens/shared/Icon";
import { sayProblem } from "@screens/shared/messages";
import { dateAndTime } from "@screens/shared/text";
import { useAnswer } from "@screens/shared/useAnswer";
import { changesCooking } from "../../Pages/cooking.js";
import { data } from "../../Pages/data.js";
import { openSoldOut, soldOutWords } from "../../Pages/sold-out.js";
import { ask, type Place, send, t } from "../connection";
import { DishName, type Language, languages } from "./DishName";
import { Job, ReadyJob } from "./Job";
import { RecallSheet } from "./RecallSheet";
import { byOrder, type Crossed, finishedOnes, isCrossed, keepCrossed, openOnes, readCrossed, type Ticket, titleOf, totalsOf } from "./tickets";
import { useSound } from "./useSound";

/** Where finished food waits for the waiters. No station has this ID. */
const Pass = "pass";
const lastServed = 10;

const screens = (): Place[] => (data.places as Place[]).filter(place => place.isActive && place.hasScreen);

/** What one station has to make, or what is ready for the guests. */
export function KitchenPage() {
  const [, draw] = useReducer((times: number) => times + 1, 0);

  // Each screen hangs in one place, so it remembers which, and what it shows there.
  const [chosen, setChosen] = useState(() => recall("place") as string | null);
  const [language, setLanguage] = useState(() => languages.find(one => one === recall("kitchen-language")) ?? "both");
  const [crossed, setCrossed] = useState(readCrossed);
  const [served, setServed] = useState<Ticket[][]>([]);
  const [isRecalling, setRecalling] = useState(false);
  const sound = useSound();
  const places = screens();
  const isPass = chosen === Pass;
  const here = places.find(place => place.placeId === chosen) ?? places[0];
  const placeId = isPass ? null : here?.placeId ?? null;

  // Nothing moves under a finger, or it would press something else.
  const [shown, readStation] = useAnswer(async () => {
    const tickets = placeId ? await ask("restaurant.ListKitchenTickets", { placeId }) : [];
    await untilReleased();
    return { placeId, tickets };
  }, undefined, { about: placeId ?? "" });
  const [all, readAll] = useAnswer(async () => {
    const tickets = await ask("restaurant.ListUnservedTickets");
    await untilReleased();
    return tickets;
  });
  const readAgain = async () => { await Promise.all([readStation(), readAll()]); };
  useRing(shown);
  useEffect(() => {
    const timer = setInterval(() => void untilReleased().then(draw), 20_000);
    return () => clearInterval(timer);
  }, []);
  useChanges(type => {
    draw();
    if (changesCooking(type)) readAgain().catch(sayProblem);
  });
  if (!here) return <p className="empty">{t("no-places")}</p>;

  const isHere = shown?.placeId === placeId;
  const tickets = isHere ? shown.tickets : [];
  const [ready, open] = [byOrder((all ?? []).filter(ticket => ticket.doneAt)), (all ?? []).filter(ticket => !ticket.doneAt)];
  const recallable = isPass ? served : finishedOnes(tickets).map(ticket => [ticket]);
  const choose = (id: string) => { keep("place", id); setChosen(id); };
  const changeLanguage = () => {
    const next: Language = languages[(languages.indexOf(language) + 1) % languages.length]!;
    keep("kitchen-language", next);
    setLanguage(next);
  };

  const finish = async (ticket: Ticket, isDone: boolean) => {
    await send("restaurant.FinishKitchenTicket", { number: ticket.number, isDone });

    // A ticket that comes back begins again.
    setCrossed(now => keepCrossed({ ...now, [ticket.number]: [] }));
    await readAgain();
  };
  const cross = (ticket: Ticket, line: number) => {
    const before: Crossed = crossed;
    const lines = isCrossed(crossed, ticket, line) ? crossed[ticket.number]!.filter(one => one !== line) : [...crossed[ticket.number] ?? [], line];
    setCrossed(keepCrossed({ ...crossed, [ticket.number]: lines }));
    if (lines.length === ticket.lines.length) finish(ticket, true).catch(problem => { setCrossed(keepCrossed(before)); sayProblem(problem); });
  };
  const serve = async (theirs: Ticket[], isServed: boolean) => {
    await send("restaurant.ServeTickets", { numbers: theirs.map(ticket => ticket.number), isServed });
    setServed(now => isServed ? [theirs, ...now].slice(0, lastServed) : now.filter(one => one !== theirs));
    await readAll();
  };
  return (
    <div className="kitchen">
      <div className="kitchen-main">
        {sound.isSilent && <p className="sound-hint">{t("sound-touch")}</p>}
        <div className="jobs">
          {isPass ? ready.map(theirs => <ReadyJob key={theirs[0]!.orderId} tickets={theirs} language={language} serve={() => serve(theirs, true)} />)
            : openOnes(tickets).map(ticket => <Job key={ticket.number} ticket={ticket} language={language} isCrossed={line => isCrossed(crossed, ticket, line)} cross={line => cross(ticket, line)} finish={() => finish(ticket, true)} />)}
        </div>
        {isPass ? all && ready.length === 0 && <p className="empty">{t("kitchen.none-ready")}</p>
          : isHere && openOnes(tickets).length === 0 && <p className="empty">{t("kitchen-empty")}</p>}
      </div>
      {isPass ? <InProgress open={open} ready={ready} /> : <ToMake tickets={tickets} crossed={crossed} language={language} />}
      <div className="kitchen-foot">
        <div className="groups">
          {places.map(place => <button key={place.placeId} type="button" aria-pressed={!isPass && place === here} onClick={() => choose(place.placeId)}>{place.name}</button>)}
          <button type="button" aria-pressed={isPass} onClick={() => choose(Pass)}>{t("kitchen.pass")}{ready.length > 0 && <b>{ready.length}</b>}</button>
        </div>
        <div className="kitchen-tools">
          <button type="button" onClick={changeLanguage}>{t(`kitchen.language-${language}`)}</button>
          <button type="button" className="with-icon" aria-pressed={sound.isOn} onClick={sound.turn}><Icon name={sound.isOn ? "sound" : "silent"} />{t(sound.isOn ? "sound-on" : "sound-off")}</button>
          <button type="button" onClick={openSoldOut}>{soldOutWords()}</button>
          <button type="button" disabled={recallable.length === 0} onClick={() => setRecalling(true)}>{t("bring-back")}</button>
          <span>{dateAndTime(Date.now()).split(" ").slice(1).join(" ")}</span>
        </div>
      </div>
      {isRecalling && <RecallSheet jobs={recallable} recall={([first, ...others]) => isPass ? serve([first!, ...others], false) : finish(first!, false)} onClose={() => setRecalling(false)} />}
    </div>
  );
}

function ToMake({ tickets, crossed, language }: { tickets: Ticket[]; crossed: Crossed; language: Language }) {
  const totals = totalsOf(tickets, crossed);
  return (
    <section className="kitchen-side">
      <h2>{t("to-make")}</h2>
      <ul className="to-make">{totals.map(({ line, quantity }) => <li key={line.name}><b>{count(quantity / 1000)}</b><span><DishName line={line} language={language} /></span></li>)}</ul>
    </section>
  );
}

/** Whether it is worth waiting for the rest of an order. */
function InProgress({ open, ready }: { open: Ticket[]; ready: Ticket[][] }) {
  const lines = (tickets: Ticket[]) => tickets.reduce((sum, ticket) => sum + ticket.lines.length, 0);
  return (
    <section className="kitchen-side">
      <h2>{t("cooking")}</h2>
      <ul className="in-progress">
        {byOrder(open).map(theirs => {
          const done = lines(ready.find(one => one[0]!.orderId === theirs[0]!.orderId) ?? []);
          return <li key={theirs[0]!.orderId}><span>{titleOf(theirs[0]!)}</span><b>{t("kitchen.of", { done, all: done + lines(theirs) })}</b></li>;
        })}
      </ul>
    </section>
  );
}

/** Sounds once for what is new. Whatever was there when this place was opened makes no sound. */
function useRing(shown: { placeId: string | null; tickets: Ticket[] } | null): void {
  const heard = useRef<{ placeId: string | null; numbers: Set<number> } | null>(null);
  useEffect(() => {
    if (!shown) return;
    const before = heard.current?.placeId === shown.placeId ? heard.current.numbers : null;
    if (before && shown.tickets.some(ticket => !ticket.doneAt && !before.has(ticket.number))) ring();
    heard.current = { placeId: shown.placeId, numbers: new Set([...before ?? [], ...shown.tickets.map(ticket => ticket.number)]) };
  }, [shown]);
}
