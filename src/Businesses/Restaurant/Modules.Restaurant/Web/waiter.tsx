// Taking orders and payments beside the guests, on a phone and with one hand.

import type { Page } from "@screens/frame/pages";
import { HeldPage } from "./waiter/HeldPage";
import { HomePage } from "./waiter/HomePage";
import { MenuPage } from "./waiter/MenuPage";
import { OrderPage } from "./waiter/OrderPage";
import { PayPage } from "./waiter/PayPage";
import { ReviewPage } from "./waiter/ReviewPage";

/** The pages by their address. All but the first and the last one are about one order. */
export const pages: Record<string, Page> = {
  tables: { name: "tables", content: () => <HomePage /> },
  order: { name: "order", content: ([orderId = ""]) => <OrderPage orderId={orderId} /> },
  choose: { name: "choose", content: ([orderId = ""]) => <MenuPage orderId={orderId} /> },
  review: { name: "review", content: ([orderId = ""]) => <ReviewPage orderId={orderId} /> },
  pay: { name: "pay", content: ([orderId = ""]) => <PayPage orderId={orderId} /> },
  held: { name: "held", content: () => <HeldPage /> },
};
