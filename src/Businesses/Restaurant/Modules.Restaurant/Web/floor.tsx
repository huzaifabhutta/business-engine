// The tables for whoever takes orders.

import type { Page } from "@screens/frame/pages";
import { FloorPage } from "./floor/FloorPage";
import { JoinPage } from "./join/JoinPage";

export const floorPage: Page = { name: "tables", content: () => <FloorPage /> };
export const joinPage: Page = { name: "join", content: ([orderId]) => <JoinPage orderId={orderId ?? null} /> };
