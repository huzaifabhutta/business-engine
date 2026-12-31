// The application of an owner on the internet.

import { createRoot } from "react-dom/client";
import * as api from "../../Pages/shared/api.js";
import type { Page } from "./frame/pages";
import { officePages } from "./office/pages";
import { AlertsPage } from "./owner/AlertsPage";
import { BranchesPage } from "./owner/BranchesPage";
import { ask, type OwnerWord, send } from "./owner/connection";
import { OwnerApplication, type OwnerParts } from "./owner/OwnerApplication";
import { NightPage } from "./owner/NightPage";
import type { Site } from "./shared/engine";
import { speak, type Word } from "./shared/words";
import { receiptPage, salesPage } from "./till/pages";

export function runForOwner(): void {
  speak(api.recall("language") ?? "en");
  createRoot(document.getElementById("app")!).render(<OwnerApplication pagesOf={pagesOf} />);
}

/** What only an owner has over the internet, and the same Back Office as at the site. */
function pagesOf(parts: OwnerParts): Page[] {
  const [today, ...office] = officePagesOf(parts);

  // On a phone, the first four stand at the bottom, and the others behind "More".
  return [
    { ...today!, title: "reports.today" }, alertsPage(parts), ...(parts.sites.length > 1 ? [branchesPage(parts)] : []), nightPage(parts),
    moneyPage(parts), ...office, ...(parts.isVisitor ? [] : [accessPage(parts.site)]),
  ];
}

const officePagesOf = (parts: OwnerParts): Page[] =>
  officePages(parts, {
    sales: salesPage(parts.site, { hasReceipts: !parts.isVisitor, findDay: async () => (await ask("ReadNight", { date: null })).date }),

    // The cloud gives out only copies.
    receipt: receiptPage("bills", { take: documentId => send("CopyReceipt", { documentId }), readTax: null, hasPrinter: async () => false }),
  });

// These words exist only in this application.
const page = (name: OwnerWord, more: Partial<Page>): Page => ({ name, title: name as Word, ...more });

const alertsPage = ({ site, business, sites, isVisitor, goTo }: OwnerParts): Page =>
  page("alerts", { content: () => <AlertsPage site={site} guide={business} sites={sites} isVisitor={isVisitor} goTo={goTo} /> });

const branchesPage = ({ goTo }: OwnerParts): Page => page("branches", { content: ([date]) => <BranchesPage date={date ?? null} goTo={goTo} /> });

const nightPage = ({ sites, goTo, business }: OwnerParts): Page =>
  page("night", { content: ([day]) => <NightPage day={day ?? null} sites={sites} goTo={goTo} instead={business.insteadOf} /> });

// Only loaded for whoever opens it, because an owner often looks at the day over mobile data.
const moneyPage = ({ sites }: OwnerParts): Page => page("money", {
  load: async () => {
    const { methods, MoneyPage } = await import("./owner/MoneyPage");
    return page("money", { content: ([method, from, to, state]) => <MoneyPage method={methods.find(one => one === method) ?? "Card"} from={from ?? null} to={to ?? null} chosen={state ?? null} sites={sites} /> });
  },
});

const accessPage = (site: Site): Page => page("access", {
  load: async () => {
    const { AccessPage } = await import("./owner/AccessPage");
    return page("access", { content: () => <AccessPage site={site} /> });
  },
});
