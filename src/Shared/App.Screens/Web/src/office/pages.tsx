// The one list of the Back Office pages. It opens at a site and over the internet, where only what the computer of the site does itself is missing.

import { behindSettings, type Business, type Page } from "../frame/pages";
import { may, onSite, type Site } from "../shared/engine";
import type { Word } from "../shared/words";
import { receiptPage, salesPage } from "../till/pages";

export interface OfficeParts {
  site: Site;
  business: Business;

  /** Draws everything again. */
  begin: () => void;
  readSite: () => Promise<void>;
}

/** The sales are found and given out again in another way over the internet. */
export interface SellingPages { sales: Page; receipt: Page }

// Most people never open such a page, so its files are only loaded for whoever does.
const page = (name: string, needs: string, load: () => Promise<Page>, title: Word | null = name as Word): Page => ({ name, title, needs, load });
const figures = (name: string, open: (file: typeof import("../reports")) => Page, needs = "reports.view") => page(name, needs, async () => open(await import("../reports")));
const settings = (name: string, needs: string, open: (file: typeof import("../settings")) => Page) => page(name, needs, async () => open(await import("../settings")));

/** The pages that this person may open here. */
export function officePages({ site, business, begin, readSite }: OfficeParts, { sales, receipt }: SellingPages = { sales: salesPage(site), receipt: receiptPage("bills") }): Page[] {
  const pages: Page[] = [
    figures("dashboard", file => file.dashboardPage(site, business)), figures("reports", file => file.reportsPage(site, business)), figures("findings", file => file.insightsPage(business)),
    { ...sales, needs: "receipts.old" }, receipt,
    { ...page("tax", "tax.manage", async () => (await import("../tax")).taxPage, null), isOnlyOnSite: true },
    ...business.setup,
    page("customers", "customers.manage", async () => (await import("../customers")).customersPage(site)),
    figures("activity", file => file.activityPage(site, business), "activity.view"),
    ...behindSettings([
      settings("profile", "settings.change", file => file.profilePage(begin)),
      settings("staff", "settings.change", file => file.employeesPage(site, readSite)),
      settings("modules", "settings.change", file => file.modulesPage(business.partGuide)),
      { ...settings("settings", "devices.manage", file => file.devicesPage(business.printing)), isOnlyOnSite: true },
    ].filter(canOpen)),
  ];
  return pages.filter(canOpen);
}

const canOpen = ({ needs, isOnlyOnSite }: Page): boolean => (!needs || may(needs)) && (!isOnlyOnSite || onSite());
