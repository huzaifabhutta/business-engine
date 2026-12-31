// The figures: the dashboard, all reports, and what stands out. Only loaded for whoever may see them.

import { DashboardPage } from "./dashboard/DashboardPage";
import type { Business, Page } from "./frame/pages";
import { InsightsPage } from "./reports/InsightsPage";
import { ReportsPage } from "./reports/ReportsPage";
import type { Site } from "./shared/engine";

/** What a kind of business says about its figures. */
export type Guide = Pick<Business, "hiddenReports" | "insteadOf" | "reportSubjects" | "profitReport" | "live">;

export const dashboardPage = (site: Site, guide: Guide): Page =>
  ({ name: "dashboard", title: "dashboard", roles: ["Manager", "Owner"], content: ([date]) => <DashboardPage site={site} guide={guide} date={date ?? null} /> });

export const reportsPage = (site: Site, guide: Guide): Page =>
  ({ name: "reports", title: "reports", roles: ["Manager", "Owner"], content: ([name, from, to]) => <ReportsPage site={site} guide={guide} name={name ?? null} from={from} to={to} /> });

export const insightsPage = (guide: Guide): Page =>
  ({ name: "findings", title: "findings", roles: ["Manager", "Owner"], content: ([weeks, to]) => <InsightsPage guide={guide} weeks={weeks === "1" ? 1 : 4} to={to ?? null} /> });
