import { useCallback, useEffect, useLayoutEffect, useRef, useState } from "react";
import * as api from "../../../Pages/shared/api.js";
import { openBusiness } from "../../../Pages/shared/applications.js";
import { readNames } from "../../../Pages/shared/names.js";
import { person, readSite, type Site } from "../shared/engine";
import { explain, t, takeWordsOf, type Word } from "../shared/words";
import type { Change } from "../shared/changes";
import { LanguageButton } from "./Frame";
import type { Business, Page } from "./pages";
import { type Work, Workplace } from "./Workplace";

/** A branch that this person can open. Only the cloud knows them. */
interface Branch {
  siteId: string;
  name: string;
  isOwner: boolean;
}

export interface OwnerParts {
  sites: Branch[];
  site: Site;
  business: Business;

  /** Support looks at the business, and changes nothing. */
  isVisitor: boolean;
  begin: () => void;

  /** Another branch. */
  goTo: (siteId: string, hash: string) => void;
}

interface OwnerApplicationProps {
  /** Signing in over the internet. It draws itself into a place. */
  enter: (place: HTMLElement, whenReady: () => void) => void;
  pagesOf: (parts: OwnerParts) => Page[];
}

type State = { at: "beginning" } | { at: "door"; id: number } | { at: "problem"; text: string } | { at: "work"; work: Work };

const TryAgainAfter = 5000;
const LookEvery = 60_000;

/** The pages of an owner, who can be anywhere. The same as at the site, but without a counter. */
export function OwnerApplication({ enter, pagesOf }: OwnerApplicationProps) {
  const [state, setState] = useState<State>({ at: "beginning" });
  const turn = useRef(0);
  const running = useRef<Work | null>(null);

  const begin = useCallback(() => {
    const mine = ++turn.current;
    running.current?.over.abort();
    running.current = null;
    if (!person()?.code || location.hash.startsWith("#/join/")) { setState({ at: "door", id: mine }); return; }
    const goTo = (siteId: string, hash: string) => { api.moveTo(siteId); location.hash = hash; begin(); };
    const leave = () => void api.signOut().catch(() => {}).then(begin);
    prepare().then(work => {
      if (mine !== turn.current) return;
      running.current = work;
      setState({ at: "work", work });
    }, problem => {
      // Whoever was signed out is at the door already.
      if (mine !== turn.current || !person()) return;
      setState({ at: "problem", text: explain(problem) });
      setTimeout(() => { if (mine === turn.current) begin(); }, TryAgainAfter);
    });

    async function prepare(): Promise<Work> {
      const branches: Branch[] = await api.ask("ListSites");
      const sites = branches.filter(b => b.isOwner);
      const site = await readSite();
      takeWordsOf(site);
      document.title = site.businessName;
      const isVisitor = api.person().isVisitor === true;
      const business: Business = await openBusiness("office", site);
      return {
        id: mine, over: new AbortController(), leave, pages: pagesOf({ sites, site, business, isVisitor, begin, goTo }),
        person: site.staff.find(user => user.userId === person()?.userId)?.name,
        place: sites.length > 1
          ? <select aria-label={t("owner.which" as Word)} defaultValue={api.device().siteId} onChange={event => goTo(event.target.value, location.hash)}>{sites.map(s => <option key={s.siteId} value={s.siteId}>{s.name}</option>)}</select>
          : <strong className="business">{site.businessName}</strong>,
        tools: <LanguageButton whenChanged={begin} />,
        alerts: isVisitor && <p className="visitor">{t("owner.visitor" as Word)}</p>,
        prepare: () => Promise.all([readNames(), business.refresh(null)]),
        refresh: change => business.refresh(change),
        listen: look,
      };
    }
  }, [pagesOf]);

  useEffect(() => {
    api.onSignedOut(begin);
    begin();
    const read = () => { if (location.hash.startsWith("#/join/") && running.current) begin(); };
    window.addEventListener("hashchange", read);
    return () => window.removeEventListener("hashchange", read);
  }, [begin]);

  switch (state.at) {
    case "beginning": return null;
    case "door": return <OwnerDoor key={state.id} enter={enter} whenReady={begin} />;
    case "problem": return (
      <main className="start"><div className="start-card">
        <h1>{state.text}</h1>
        <button type="button" className="quiet" onClick={() => void api.signOut().catch(() => {}).then(begin)}>{t("sign-out")}</button>
      </div></main>
    );
    case "work": return <Workplace key={state.work.id} work={state.work} />;
  }
}

function OwnerDoor({ enter, whenReady }: { enter: OwnerApplicationProps["enter"]; whenReady: () => void }) {
  const place = useRef<HTMLDivElement>(null);
  useLayoutEffect(() => enter(place.current!, whenReady), [enter, whenReady]);
  return <div ref={place} className="hosted" />;
}

// The cloud does not call. Whoever looks at the page again wants to see what is new.
function look(changed: (change: Change) => void): () => void {
  const read = () => changed(null);
  const lookAgain = () => { if (document.visibilityState === "visible") read(); };
  api.onChanged(read);
  const timer = setInterval(lookAgain, LookEvery);
  document.addEventListener("visibilitychange", lookAgain);
  return () => {
    api.onChanged(() => {});
    clearInterval(timer);
    document.removeEventListener("visibilitychange", lookAgain);
  };
}
