import { toPaisa } from "../../../Pages/shared/amounts.js";
import type { Answer, Site } from "../shared/engine";
import { may } from "../shared/engine";

export type Account = Answer<"ReadCustomer">;
export type Customer = Account["customer"];

/** Whether customers can buy on credit here. */
export const hasCredit = (site: Site): boolean => site.parts?.includes("credit") === true;

/** Who sees everyone, with what they bought and owe. Others find one customer at a time. */
export const canManage = (): boolean => may("customers.manage");

/** An amount as the engine writes it. */
export const paisaOf = (amount: string): number => toPaisa(amount) ?? 0;
