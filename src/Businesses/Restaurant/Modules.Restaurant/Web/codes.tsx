// The codes on the tables, which guests scan to order on their own phone.

import type { Page } from "@screens/frame/pages";
import { CodeList } from "./codes/CodeList";
import { CodePrint } from "./codes/CodePrint";
import { CodesOff } from "./codes/CodesOff";
import { takesGuestOrders } from "./codes/spots";

export const codesPage: Page = {
  name: "codes",
  content: ([printed, tableId]) => !takesGuestOrders() ? <CodesOff /> : printed === "print" ? <CodePrint key={tableId} tableId={tableId ?? null} /> : <CodeList />,
};
