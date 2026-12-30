// The floor plan in the settings.

import type { Page } from "@screens/frame/pages";
import { PlanPage } from "./plan/PlanPage";

export const planPage: Page = { name: "plan", content: () => <PlanPage /> };
