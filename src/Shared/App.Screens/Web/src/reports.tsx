// The figures: the dashboard, all reports, and what stands out. Only loaded for whoever may see them.

import { ActivityPage } from "./activity/ActivityPage";
import { DashboardPage } from "./dashboard/DashboardPage";
import type { Business, Page } from "./frame/pages";
import { InsightsPage } from "./reports/InsightsPage";
import { ReportsPage } from "./reports/ReportsPage";
import type { Site } from "./shared/engine";

/** What a kind of business says about its figures. */
export type Guide = Pick<Business, "hiddenReports" | "insteadOf" | "reportSubjects" | "profitReport" | "live" | "activities" | "placeOf">;

export const dashboardPage = (site: Site, guide: Guide): Page =>
  ({ name: "dashboard", title: "dashboard", content: ([date]) => <DashboardPage site={site} guide={guide} date={date ?? null} /> });

export const reportsPage = (site: Site, guide: Guide): Page =>
  ({ name: "reports", title: "reports", content: ([name, from, to, compared]) => <ReportsPage site={site} guide={guide} name={name ?? null} from={from} to={to} compared={compared} /> });

export const insightsPage = (guide: Guide): Page =>
  ({ name: "findings", title: "findings", content: ([weeks, to]) => <InsightsPage guide={guide} weeks={weeks === "1" ? 1 : 4} to={to ?? null} /> });

export const activityPage = (site: Site, guide: Guide): Page =>
  ({ name: "activity", title: "activity", content: args => <ActivityPage site={site} guide={guide} args={args} /> });
