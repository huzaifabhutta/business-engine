// The Back Office for an owner, who can be anywhere. The same pages as at the site, but without a counter.

import * as api from "../../shared/api.js";
import { billsPage } from "../../shared/bills.js";
import { findingsPage } from "../../shared/findings.js";
import { receiptPage } from "../../shared/receipt.js";
import { reportsPage } from "../../shared/reports.js";
import { runForOwner } from "../../react/owner.js";
import { accessPage } from "./access.js";
import { enter } from "./door.js";
import { moneyPage } from "./money.js";
import { nightPage } from "./night.js";
import "./words.js";

runForOwner({
  enter,
  pagesOf: ({ sites, site, business, isVisitor, begin, goTo }) => [
    nightPage(sites, goTo, business.insteadOf), findingsPage(business.insteadOf), moneyPage(sites), reportsPage(business.hiddenReports),
    billsPage(site, { hasReceipts: !isVisitor, findDay: async () => (await api.ask("ReadNight", { date: null })).date }), ...business.setup,

    // Only loaded for whoever opens it, because an owner often looks at the day over mobile data.
    { name: "staff", title: "staff", load: () => import("../../react/settings.js").then(file => file.employeesPage(site, { isOnSite: false, whenChanged: begin })) },
    ...(isVisitor ? [] : [accessPage(site)]),
    receiptPage("bills", { take: documentId => api.send("CopyReceipt", { documentId }), readTax: null }),
  ],
});
