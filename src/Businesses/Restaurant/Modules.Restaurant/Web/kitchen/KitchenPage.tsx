import { useEffect, useReducer, useRef, useState } from "react";
import { keep, recall } from "@pages/shared/api.js";
import { untilReleased } from "@pages/shared/dom.js";
import { ring } from "@pages/shared/sound.js";
import { useChanges } from "@screens/shared/changes";
import { sayProblem } from "@screens/shared/messages";
import { useAnswer } from "@screens/shared/useAnswer";
import { changesCooking } from "../../Pages/cooking.js";
import { data } from "../../Pages/data.js";
import { ask, type Place, send, t } from "../connection";
import { languages } from "./DishName";
import { Job, ReadyJob } from "./Job";
import { KitchenMenu } from "./KitchenMenu";
import { AllStations, byOrder, type Crossed, isCrossed, keepCrossed, openOnes, readCrossed, type Ticket } from "./tickets";
import { useSound } from "./useSound";

const screens = (): Place[] => (data.places as Place[]).filter(place => place.isActive && place.hasScreen);

/** A board with two columns: what is being made, and what is ready for the guests. A phone shows one of them at a time. */
export function KitchenPage() {
  const [, draw] = useReducer((times: number) => times + 1, 0);

  // Each screen hangs in one place, so it remembers which, and what it shows there. A new one shows everything, so that no order is missed.
  const [chosen, setChosen] = useState(() => recall("place") as string | null);
  const [language, setLanguage] = useState(() => languages.find(one => one === recall("kitchen-language")) ?? "both");
  const [crossed, setCrossed] = useState(readCrossed);
  const [column, setColumn] = useState<"cooking" | "ready">("cooking");
  const [isMenuOpen, setMenuOpen] = useState(false);
  const sound = useSound();
  const places = screens();
  const here = places.length === 1 ? places[0] : places.find(place => place.placeId === chosen);
  const shownIds = (here ? [here] : places).map(place => place.placeId);
  const about = shownIds.join();

  // Nothing moves under a finger, or it would press something else.
  const [shown, readStations] = useAnswer(async () => {
    const tickets = (await Promise.all(shownIds.map(placeId => ask("restaurant.ListKitchenTickets", { placeId })))).flat();
    await untilReleased();
    return { about, tickets: tickets.sort((one, two) => one.number - two.number) };
  }, undefined, { about });
  const [unserved, readUnserved] = useAnswer(async () => {
    const tickets = await ask("restaurant.ListUnservedTickets");
    await untilReleased();
    return tickets;
  });
  const readAgain = async () => { await Promise.all([readStations(), readUnserved()]); };
  useRing(shown);
  useEffect(() => {
    const timer = setInterval(() => void untilReleased().then(draw), 20_000);
    return () => clearInterval(timer);
  }, []);
  useChanges(type => {
    draw();
    if (changesCooking(type)) readAgain().catch(sayProblem);
  });

  const isHere = shown?.about === about;
  const tickets = isHere ? shown.tickets : [];
  const cooking = openOnes(tickets);
  const ready = byOrder((unserved ?? []).filter(ticket => ticket.doneAt && shownIds.includes(ticket.placeId)));
  const stationOf = (ticket: Ticket) => here ? undefined : places.find(place => place.placeId === ticket.placeId)?.name;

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
    await readAgain();
  };
  const tab = (name: typeof column, count: number) => (
    <button type="button" aria-pressed={column === name} onClick={() => setColumn(name)}>{t(name === "ready" ? "kitchen.pass" : name)} <b>{count}</b></button>
  );
  return (
    <div className="kitchen">
      <div className="kitchen-top">
        <h1>{places.length === 0 ? t("kitchen") : here?.name ?? t("kitchen.all")}</h1>
        <button type="button" onClick={() => setMenuOpen(true)}>{t("menu")}</button>
      </div>
      {sound.isSilent && <p className="sound-hint">{t("sound-touch")}</p>}
      {places.length === 0 ? <p className="empty">{t("no-places")}</p> : (
        <>
          <div className="kitchen-tabs">{tab("cooking", cooking.length)}{tab("ready", ready.length)}</div>
          <div className="board" data-column={column}>
            <section className="board-cooking">
              <h2>{t("cooking")} <b>{cooking.length}</b></h2>
              <div className="jobs">
                {cooking.map(ticket => (
                  <Job key={ticket.number} ticket={ticket} station={stationOf(ticket)} language={language} isCrossed={line => isCrossed(crossed, ticket, line)}
                    cross={line => cross(ticket, line)} finish={() => finish(ticket, true)} />
                ))}
                {isHere && cooking.length === 0 && <p className="empty">{t("kitchen-empty")}</p>}
              </div>
            </section>
            <section className="board-ready">
              <h2>{t("kitchen.pass")} <b>{ready.length}</b></h2>
              <div className="jobs">
                {ready.map(theirs => <ReadyJob key={theirs[0]!.orderId} tickets={theirs} all={unserved ?? []} language={language} serve={() => serve(theirs, true)} />)}
                {unserved && ready.length === 0 && <p className="empty">{t("kitchen.none-ready")}</p>}
              </div>
            </section>
          </div>
        </>
      )}
      {isMenuOpen && (
        <KitchenMenu places={places} chosen={here?.placeId ?? AllStations} language={language} sound={sound} tickets={tickets} crossed={crossed}
          choose={id => { keep("place", id); setChosen(id); }} setLanguage={next => { keep("kitchen-language", next); setLanguage(next); }}
          recall={([first, ...others]) => first!.servedAt && first!.kind !== "Cancelled" ? serve([first!, ...others], false) : finish(first!, false)}
          onClose={() => setMenuOpen(false)} />
      )}
    </div>
  );
}

/** Sounds once for what is new. Whatever was there when these stations were opened makes no sound. */
function useRing(shown: { about: string; tickets: Ticket[] } | null): void {
  const heard = useRef<{ about: string; numbers: Set<number> } | null>(null);
  useEffect(() => {
    if (!shown) return;
    const before = heard.current?.about === shown.about ? heard.current.numbers : null;
    if (before && shown.tickets.some(ticket => !ticket.doneAt && !before.has(ticket.number))) ring();
    heard.current = { about: shown.about, numbers: new Set([...before ?? [], ...shown.tickets.map(ticket => ticket.number)]) };
  }, [shown]);
}
