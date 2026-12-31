// The way of selling for every kind of business that has none of its own.

import type { Page } from "./frame/pages";
import { PayPage } from "./sale/PayPage";
import { SalePage } from "./sale/SalePage";

export const salePage: Page = { name: "sale", content: () => <SalePage /> };

/** Without a drawer, a device shows what is to be paid and takes nothing. */
export const payPage = (canTake: boolean, hasCredit: boolean): Page => ({ name: "pay", content: () => <PayPage canTake={canTake} hasCredit={hasCredit} /> });
