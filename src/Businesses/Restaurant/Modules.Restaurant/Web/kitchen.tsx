// The screen of a kitchen station, on the wall and pressed with one finger.

import type { Page } from "@screens/frame/pages";
import { KitchenPage } from "./kitchen/KitchenPage";

export const page: Page = { name: "kitchen", content: () => <KitchenPage /> };
