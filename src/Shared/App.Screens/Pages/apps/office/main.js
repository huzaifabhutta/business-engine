// The Back Office: reports, the offer, employees and settings.

import { behindSettings, runApplication } from "../../react/application.js";
import { billsPage } from "../../shared/bills.js";
import { receiptPage } from "../../shared/receipt.js";
import { taxPage } from "../../shared/tax.js";

// Most people never open such a page, so its files are only loaded for whoever does.
const settings = (name, roles, open) => ({ name, title: name, roles, load: () => import("../../react/settings.js").then(open) });

runApplication("office", ({ site, business, role, begin, readSite }) => [
  { name: "reports", title: "reports", load: () => import("../../shared/reports.js").then(file => file.reportsPage(business.hiddenReports)) },
  { name: "findings", title: "findings", load: () => import("../../shared/findings.js").then(file => file.findingsPage(business.insteadOf)) },
  billsPage(site), receiptPage("bills"), taxPage(), ...business.setup,
  ...behindSettings([
    settings("profile", ["Owner"], file => file.profilePage(begin)),
    settings("staff", ["Owner"], file => file.employeesPage(site, { isOnSite: true, whenChanged: readSite })),
    settings("modules", ["Owner"], file => file.modulesPage(business.partGuide)),
    settings("settings", ["Manager", "Owner"], file => file.devicesPage(business.printing)),
  ].filter(page => page.roles.includes(role))),
]);
