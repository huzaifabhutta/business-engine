// The Back Office: reports, the offer, employees and settings.

import { later, runApplication } from "../../shared/application.js";
import { billsPage } from "../../shared/bills.js";
import { receiptPage } from "../../shared/receipt.js";
import { behindSettings } from "../../shared/setup.js";
import { taxPage } from "../../shared/tax.js";

const settings = (name, roles, open) => later({ name, title: name, roles }, () => import("../../react/settings.js").then(open));

runApplication("office", ({ site, business, role, begin, readSite }) => [
  later({ name: "reports", title: "reports" }, () => import("../../shared/reports.js").then(file => file.reportsPage(business.hiddenReports))),
  later({ name: "findings", title: "findings" }, () => import("../../shared/findings.js").then(file => file.findingsPage(business.insteadOf))),
  billsPage(site), receiptPage("bills"), taxPage(), ...business.setup,
  ...behindSettings([
    settings("profile", ["Owner"], file => file.profilePage(begin)),
    settings("staff", ["Owner"], file => file.employeesPage(site, { isOnSite: true, whenChanged: readSite })),
    settings("settings", ["Manager", "Owner"], file => file.devicesPage(business.printing)),
  ].filter(page => page.roles.includes(role))),
]);
