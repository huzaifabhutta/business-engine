// The tables for whoever takes orders.

import type { Page } from "@screens/frame/pages";
import { FloorPage } from "./floor/FloorPage";

export const floorPage: Page = { name: "tables", content: () => <FloorPage /> };
