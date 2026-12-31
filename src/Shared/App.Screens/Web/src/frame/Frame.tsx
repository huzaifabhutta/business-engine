// The frame around every page: where to go, and who is signed in. The pages stand at the side, and at the bottom of a narrow screen.

import { createContext, type ReactNode, useContext, useState } from "react";
import { usable } from "../../../Pages/shared/applications.js";
import { Avatar } from "../shared/Avatar";
import { Icon } from "../shared/Icon";
import { Sheet } from "../shared/Sheet";
import { changeLanguage, t, type Word } from "../shared/words";
import { EnvironmentBar, EnvironmentMark } from "./EnvironmentBar";
import type { Page } from "./pages";

// So many fit at the bottom of a phone, and at the side of a low screen. If there are more, the last place opens the others.
const MostOnPhone = 5;
const MostAtSide = 11;

const Tools = createContext<ReactNode>(null);

/** What the frame offers beside its pages, such as the way out. For a page that stands alone. */
export const FrameTools = () => useContext(Tools);

interface FrameProps {
  /** Where this is, such as the name of the business. */
  place: ReactNode;
  person: string | undefined;
  tools: ReactNode;
  leave: (() => void) | null;
  alerts: ReactNode;

  /** Whether the open page has the whole screen. */
  isAlone?: boolean | undefined;
  pages: Page[];

  /** The entry of the open page. */
  current: string | undefined;
  children: ReactNode;
}

export function Frame({ place, person, tools, leave, alerts, isAlone, pages, current, children }: FrameProps) {
  const all = (
    <>
      {tools}
      {leave && <button type="button" className="quiet leave" aria-label={t("sign-out")} onClick={leave}><Icon name="leave" /><span>{t("sign-out")}</span></button>}
    </>
  );
  const work = <div className="work"><EnvironmentBar />{alerts}{children}</div>;

  // Such a page shows this behind a button, where the way out needs to say for whom.
  const alone = <>{person && <p className="signed-in"><Avatar name={person} /><strong><bdi>{person}</bdi></strong></p>}{all}</>;
  if (isAlone) return <div className="frame alone"><Tools value={alone}>{work}</Tools></div>;
  return (
    <div className="frame">
      <header>
        {place}
        <Navigation pages={pages.filter(p => p.title)} current={current} />
        <div className="who">
          {person && <span className="person"><Avatar name={person} /><strong><bdi>{person}</bdi></strong></span>}
          <EnvironmentMark />
          {all}
        </div>
      </header>
      {work}
    </div>
  );
}

function Navigation({ pages, current }: { pages: Page[]; current: string | undefined }) {
  const [isMoreOpen, setMoreOpen] = useState(false);
  const first = pages.length > MostOnPhone ? pages.slice(0, MostOnPhone - 1) : pages;
  const others = pages.slice(first.length);

  // Those are behind the last place on a wide screen too. "near" is what stands beside it there already.
  const far = pages.length > MostAtSide ? pages.slice(MostAtSide - 1) : [];
  const distance = (page: Page) => far.includes(page) ? "far" : "near";
  const more = ["more", far.length > 0 && "wide", others.some(p => p.name === current) && "current", !far.some(p => p.name === current) && "near"].filter(Boolean).join(" ");
  const link = ({ name, title, icon = name }: Page, className?: string, onClick?: () => void) => (
    <a key={name} href={`#/${name}`} className={className} aria-current={name === current ? "page" : undefined} onClick={onClick}><Icon name={icon} /><span>{t(title as Word)}</span></a>
  );

  // Where there is only one page, there is nothing to choose.
  return (
    <nav hidden={pages.length < 2}>
      {first.map(p => link(p))}
      {others.map(p => link(p, `other ${distance(p)}`))}
      {others.length > 0 && (
        <button type="button" className={more} onClick={() => setMoreOpen(true)}><Icon name="more" /><span>{t("more-pages")}</span></button>
      )}
      {isMoreOpen && (
        <Sheet title={t("more-pages")} onClose={() => setMoreOpen(false)}>
          <nav className="other-pages">{others.map(p => link(p, distance(p), () => setMoreOpen(false)))}</nav>
        </Sheet>
      )}
    </nav>
  );
}

export function ApplicationsButton() {
  const [isOpen, setOpen] = useState(false);
  const all = usable();
  if (all.length < 2) return null;
  return (
    <>
      <button type="button" className="quiet applications" aria-label={t("applications")} onClick={() => setOpen(true)}><Icon name="applications" /><span>{t("applications")}</span></button>
      {isOpen && (
        <Sheet title={t("applications")} onClose={() => setOpen(false)}>
          <nav className="other-pages">
            {all.map(a => <a key={a.name} href={a.address} aria-current={a.isOpen ? "true" : undefined}><Icon name={a.name} /><span>{t(a.title as Word)}</span></a>)}
          </nav>
        </Sheet>
      )}
    </>
  );
}

export const LanguageButton = ({ whenChanged }: { whenChanged: () => void }) =>
  <button type="button" className="quiet language" onClick={() => { changeLanguage(); whenChanged(); }}>{t("language")}</button>;
