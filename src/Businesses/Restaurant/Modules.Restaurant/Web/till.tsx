// Taking orders and payments at the counter, or with a tablet.

import { useEffect } from "react";
import type { Page } from "@screens/frame/pages";
import { createDraft } from "../Pages/draft.js";
import { OrderPage } from "./till/OrderPage";
import { OthersPage } from "./till/OthersPage";
import { PayPage } from "./till/PayPage";

/** Without tables, every guest who comes is a new order. */
function NewOrder() {
  useEffect(() => { location.replace(`#/order/${createDraft("dine-in").orderId}`); }, []);
  return null;
}

/** The pages by their address. */
export const pages: Record<string, Page> = {
  new: { name: "new", content: () => <NewOrder /> },
  others: { name: "others", content: () => <OthersPage /> },
  order: { name: "order", content: ([orderId = ""]) => <OrderPage orderId={orderId} /> },
  pay: { name: "pay", content: ([orderId = ""]) => <PayPage orderId={orderId} /> },
};
