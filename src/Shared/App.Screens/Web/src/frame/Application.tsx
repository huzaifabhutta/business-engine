import { useCallback, useEffect, useRef, useState } from "react";
import * as api from "../../../Pages/shared/api.js";
import { hasApplication, mayUse, openBusiness, setPages } from "../../../Pages/shared/applications.js";
import { untilReleased } from "../../../Pages/shared/dom.js";
import { readNames } from "../../../Pages/shared/names.js";
import { may, person, readSite, type Site } from "../shared/engine";
import { sayProblem } from "../shared/messages";
import { Door } from "./Door";
import { ApplicationsButton, LanguageButton } from "./Frame";
import { GuestLine } from "./GuestLine";
import type { Business, Page } from "./pages";
import { CopySign, HealthLine, PrinterLine, TaxSign } from "./Signs";
import { type Work, Workplace } from "./Workplace";

/** What the pages of an application are made from. */
export interface Parts {
  site: Site;
  business: Business;

  /** Draws everything again. */
  begin: () => void;
  readSite: () => Promise<void>;
}

const TryAgainAfter = 5000;

// Whatever decides which pages there are.
const partsOf = ({ modules, parts = [], staff }: Site) => [...modules, ...parts, ...staff.find(one => one.userId === person()?.userId)?.permissions ?? []].join();

/** An application at a site: signing in, the frame around its pages, and what changed elsewhere. */
export function Application({ name, pagesOf }: { name: string; pagesOf: (parts: Parts) => Page[] }) {
  const [work, setWork] = useState<Work | null>(null);

  // Each door has a number of its own. While its answer is on the way, the last work can still be seen.
  const [door, setDoor] = useState<number | null>(0);
  const turn = useRef(0);
  const running = useRef<Work | null>(null);
  const isAtTheDoor = useRef(!person());

  const begin = useCallback(() => {
    isAtTheDoor.current = !person();
    running.current?.over.abort();
    running.current = null;
    setDoor(++turn.current);
  }, []);

  // The answer to signing out and the open connection both say it. The second one must not interrupt whoever signs in by then.
  const goToTheDoor = useCallback(() => { if (!isAtTheDoor.current) begin(); }, [begin]);
  useEffect(() => { api.onSignedOut(goToTheDoor); }, [goToTheDoor]);

  const whenShown = useCallback(() => setWork(null), []);
  const whenReady = useCallback((site: Site) => {
    // Someone can sign out or change the language while the pages still load. What was begun before must not go on then.
    const mine = turn.current;
    enter().catch(problem => {
      if (mine !== turn.current) return;
      sayProblem(problem);
      setTimeout(() => { if (mine === turn.current) begin(); }, TryAgainAfter);
    });

    async function enter() {
      const business: Business = await openBusiness(name, site);
      if (!mayUse(name, site) || (!site.isDisplay && !hasApplication(name))) { location.replace("/"); return; }
      await untilReleased();
      if (mine !== turn.current) return;
      isAtTheDoor.current = false;
      if (!site.isDisplay) api.keep("application", name);
      const readAgain = async () => { Object.assign(site, await readSite()); };
      const pages = pagesOf({ site, business, begin, readSite: readAgain }).filter(p => !p.needs || may(p.needs));
      setPages(pages.map(p => p.name));

      // Nobody signed in on a display, so there is nobody who could do something about the signs.
      const next: Work = {
        id: mine, pages, person: person()?.name, over: new AbortController(),
        place: <strong className="business">{site.businessName}</strong>,
        tools: <><ApplicationsButton />{may("tax.manage") && <TaxSign />}{may("orders.take") && <CopySign />}<LanguageButton whenChanged={begin} /></>,
        alerts: !site.isDisplay && <>{may("orders.take") && <HealthLine />}<PrinterLine />{business.takesOrders && may("orders.take") && <GuestLine placeOf={business.placeOf} />}</>,
        leave: site.isDisplay ? null : () => void api.signOut().catch(() => {}).then(goToTheDoor),
        prepare: () => Promise.all([readNames(), business.refresh(null)]),
        async refresh(change) {
          if (change === null || change === "settings.applied") {
            const before = partsOf(site);
            await readAgain();

            // Other pages are there now, so it begins again. What nobody saved yet is kept.
            if (partsOf(site) !== before) { if (mine === turn.current) begin(); return; }
            await readNames();
          }
          await business.refresh(change);
        },

        // New settings from the internet can be about anything.
        listen: (changed, connected) => api.listen((type: string | null) => changed(type === "settings.received" ? null : type), connected),
      };
      running.current = next;
      setWork(next);
      setDoor(null);
    }
  }, [name, pagesOf, begin, goToTheDoor]);

  return (
    <>
      {work && <Workplace key={work.id} work={work} />}
      {door !== null && <Door key={door} whenShown={whenShown} whenReady={whenReady} />}
    </>
  );
}
