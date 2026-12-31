import { useCallback, useEffect, useRef, useState } from "react";
import * as api from "../../../Pages/shared/api.js";
import { openBusiness, setPages } from "../../../Pages/shared/applications.js";
import { readNames } from "../../../Pages/shared/names.js";
import { person, readSite, type Site } from "../shared/engine";
import { explain, takeWordsOf } from "../shared/words";
import { type Change, useChanges } from "../shared/changes";
import { dateAndTime } from "../shared/text";
import { LanguageButton } from "../frame/Frame";
import type { Business, Page } from "../frame/pages";
import { partsOf } from "../frame/partsOf";
import { type Work, Workplace } from "../frame/Workplace";
import { type Answer, ask, t } from "./connection";
import { RequestsNotice } from "./AlertsPage";
import { OwnerDoor } from "./Door";

/** A branch that this person can open. */
export type Branch = Answer<"ListSites">[number];

export interface OwnerParts {
  sites: Branch[];
  site: Site;
  business: Business;

  /** Support looks at the business, and changes nothing. */
  isVisitor: boolean;
  begin: () => void;
  readSite: () => Promise<void>;

  /** Another branch. */
  goTo: (siteId: string, hash: string) => void;
}

interface OwnerApplicationProps {
  pagesOf: (parts: OwnerParts) => Page[];
}

type State = { at: "beginning" } | { at: "door"; id: number } | { at: "problem"; text: string } | { at: "work"; work: Work };

const TryAgainAfter = 5000;
const LookEvery = 60_000;

/** The pages of an owner, who can be anywhere. The same as at the site, but without a counter. */
export function OwnerApplication({ pagesOf }: OwnerApplicationProps) {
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
      let sites = await readSites();
      const site = await readSite();
      takeWordsOf(site);
      document.title = site.businessName;
      const isVisitor = api.person().isVisitor === true;
      const business: Business = await openBusiness("office", site);
      const readAgain = async () => { Object.assign(site, await readSite()); };
      const pages = pagesOf({ sites, site, business, isVisitor, begin, readSite: readAgain, goTo });
      setPages(pages.map(p => p.name));
      const here = () => sites.find(s => s.siteId === api.device().siteId);
      return {
        id: mine, over: new AbortController(), leave, pages,
        person: site.staff.find(user => user.userId === person()?.userId)?.name,
        place: sites.length > 1
          ? <select aria-label={t("owner.which")} defaultValue={api.device().siteId} onChange={event => goTo(event.target.value, location.hash)}>{sites.map(s => <option key={s.siteId} value={s.siteId}>{s.name}</option>)}</select>
          : <strong className="business">{site.businessName}</strong>,
        tools: <LanguageButton whenChanged={begin} />,
        alerts: <>{isVisitor && <p className="visitor">{t("owner.visitor")}</p>}<RequestsNotice /><LastContact findSite={here} /></>,
        prepare: () => Promise.all([readNames(), business.refresh(null)]),
        async refresh(change) {
          const before = partsOf(site);
          [sites] = await Promise.all([readSites(), readAgain()]);

          // Another module or part means other pages, so it begins again.
          if (partsOf(site) !== before) { if (mine === turn.current) begin(); return; }
          await Promise.all([readNames(), business.refresh(change)]);
        },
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
    case "door": return <OwnerDoor key={state.id} whenReady={begin} />;
    case "problem": return (
      <main className="start"><div className="start-card">
        <h1>{state.text}</h1>
        <button type="button" className="quiet" onClick={() => void api.signOut().catch(() => {}).then(begin)}>{t("sign-out")}</button>
      </div></main>
    );
    case "work": return <Workplace key={state.work.id} work={state.work} />;
  }
}

const readSites = async (): Promise<Branch[]> => await ask("ListSites");

// A connected site says something every minute. This leaves room for a slow line, as in the engine.
const Quiet = 10 * 60_000;

/** Every figure of the site is as old as this. Nothing is said while it is connected. */
function LastContact({ findSite }: { findSite: () => Branch | undefined }) {
  const [site, setSite] = useState(findSite);
  useChanges(() => setSite(findSite()));
  if (!site || (site.lastHeardAt && Date.now() - Date.parse(site.lastHeardAt) < Quiet)) return null;
  return (
    <p className="last-contact">
      {site.lastHeardAt ? <>{t("owner.not-connected")} {t("night.heard")} <bdi>{dateAndTime(site.lastHeardAt)}</bdi></> : <>{t("night:NeverSent-explain")} <a href="#/access">{t("computer")}</a></>}
    </p>
  );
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
