// What an application is made of.

import type { ReactNode } from "react";
import type { GroupActions } from "../activity/actions";
import type { Entry } from "../dashboard/entry";
import type { Printing } from "../settings/Printers";
import type { Change } from "../shared/changes";
import { t, type Word } from "../shared/words";

export interface Page {
  /** Its address. */
  name: string;

  /** What the navigation says. Without a title, it is not there. */
  title?: Word | null;

  /** Its drawing, if that is not the one of its name. */
  icon?: string;

  /** It needs the whole screen, so the frame has no line at the side. The page itself shows the FrameTools somewhere. */
  isAlone?: boolean;

  /** The permission that it needs. */
  needs?: string;

  /** What it does belongs to the computer of the site, so it is not there over the internet. */
  isOnlyOnSite?: boolean;

  /** The entry of the navigation that it belongs to, if that is another one. */
  tabOf?: (args: string[]) => string;

  /** What it shows, for the rest of its address. */
  content?: (args: string[]) => ReactNode;

  /** Brings the page itself. Its files are only loaded for whoever opens it. */
  load?: () => Promise<Page>;

  /** What stands around the content. */
  around?: (content: ReactNode) => ReactNode;
}

/** What a kind of business says about the parts that it can do without. */
export interface PartGuide {
  /** The page that shows what is still open in a part. */
  places: Record<string, string | undefined>;

  /** Another part that a part cannot do without. */
  needs: Record<string, string | undefined>;
}

/** One figure about this moment, with the page that shows more. */
export interface Tile {
  name: string;
  value: string;
  isLate?: boolean;
  page: string;
}

/** What goes on in a kind of business at this moment. */
export interface Live {
  concerns: (change: string) => boolean;
  read: () => Promise<unknown>;
  tiles: () => Tile[];
  attention: () => Entry[];
}

/** What a kind of business adds to an application. */
export interface Business {
  pages: Page[];
  setup: Page[];

  /** The page to go back to after a sale. */
  home: string | null;

  /** On which page an order is paid. */
  payAt?: ((orderId: string) => string) | null;
  refresh: (change: Change) => Promise<unknown>;

  /** Whether customers order on their own phones. */
  takesOrders?: boolean;
  placeOf: (order: { attributes?: Record<string, string> | null }) => string | null | undefined;

  /** Reports that say nothing here, or nothing more than another one. */
  hiddenReports?: string[];

  /** The report to open for another one. */
  insteadOf?: Record<string, string>;

  /** Where the reports of its modules stand in the list. */
  reportSubjects?: Record<string, string>;

  /** What its modules write into the activity log, by group. */
  activities?: GroupActions;

  /** The report that says what each item earns, the permission that it needs, the page with prices and costs, and the finding about what nobody buys. */
  profitReport?: { name: string; needs: string; page: string; unsold: string };
  live?: Live;

  /** Where it prints, and which changes of it matter for that. */
  printing: Printing;
  partGuide: PartGuide;
}

const Settings = "settings";

// The devices if there are any, because they need somebody most often.
const entryOf = (pages: Page[]): Page => pages.find(p => p.name === Settings) ?? pages[0]!;

/** Puts pages behind one entry of the navigation. "pages" are those that this person may open, and each shows the way to the others. */
export const behindSettings = (pages: Page[]): Page[] => pages.map(page => ({
  ...page,
  title: page === entryOf(pages) ? Settings : null,
  icon: Settings,
  tabOf: () => entryOf(pages).name,
  around: content => (
    <>
      {pages.length > 1 && (
        <nav className="tabs" aria-label={t(Settings)}>
          {pages.map(p => <a key={p.name} href={`#/${p.name}`} aria-current={p === page ? "page" : undefined}>{t(p.name === Settings ? "devices" : p.title as Word)}</a>)}
        </nav>
      )}
      <div className="setup">{content}</div>
    </>
  ),
}));
