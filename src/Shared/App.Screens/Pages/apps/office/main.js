// The Back Office: the figures, the offer, employees and settings.

import { behindSettings, runApplication } from "../../react/application.js";
import { may } from "../../shared/api.js";
import { billsPage } from "../../shared/bills.js";
import { receiptPage } from "../../shared/receipt.js";

// Most people never open such a page, so its files are only loaded for whoever does.
const settings = (name, needs, open) => ({ name, title: name, needs, load: () => import("../../react/settings.js").then(open) });
const figures = (name, open) => ({ name, title: name, needs: "reports.view", load: () => import("../../react/reports.js").then(open) });

runApplication("office", ({ site, business, begin, readSite }) => [
  figures("dashboard", file => file.dashboardPage(site, business)), figures("reports", file => file.reportsPage(site, business)), figures("findings", file => file.insightsPage(business)),
  { ...billsPage(site), needs: "receipts.old" }, receiptPage("bills"), { name: "tax", needs: "tax.manage", load: () => import("../../react/tax.js").then(file => file.taxPage) }, ...business.setup,
  { name: "customers", title: "customers", needs: "customers.manage", load: () => import("../../react/customers.js").then(file => file.customersPage(site)) },
  { name: "activity", title: "activity", needs: "activity.view", load: () => import("../../react/reports.js").then(file => file.activityPage(site, business)) },
  ...behindSettings([
    settings("profile", "settings.change", file => file.profilePage(begin)),
    settings("staff", "settings.change", file => file.employeesPage(site, { isOnSite: true, whenChanged: readSite })),
    settings("modules", "settings.change", file => file.modulesPage(business.partGuide)),
    settings("settings", "devices.manage", file => file.devicesPage(business.printing)),
  ].filter(page => may(page.needs))),
]);
