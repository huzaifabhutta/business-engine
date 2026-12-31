// Which receipt is shown next, and what the page says beside it.

import type { Word } from "../shared/words";

export interface Afterwards {
  /** An amount to hand over, and what it is. */
  amount?: number;
  amountTitle?: Word;

  /** Where to go on, if there is something left to do. */
  next?: { title: string; hash: string } | null;

  /** The page to go back to. */
  home?: string | null;

  /** The customer already has the invoice, so nothing is given out again unless somebody asks for it. */
  isKept?: boolean;
}

const afterwards = new Map<string, Afterwards>();

/** Each receipt that was given out here, so that a look at another page does not make a copy. */
const given = new Map<string, Given>();

export interface Given<Receipt = unknown> {
  receipt: Receipt;
  logo: ImageBitmap | null;
  isPrinted: boolean;

  /** It comes out of the printer of this device. */
  comesByItself: boolean;
}

export const givenOut = <Receipt>(documentId: string): Given<Receipt> | undefined => given.get(documentId) as Given<Receipt> | undefined;
export const giveOut = (documentId: string, one: Given): void => void given.set(documentId, one);
export const afterwardsOf = (documentId: string): Afterwards => afterwards.get(documentId) ?? {};

/** Opens the page of a receipt. "isAgain" is for a copy that somebody asks for. */
export function showReceipt(documentId: string, { isAgain = false, ...next }: Afterwards & { isAgain?: boolean } = {}): void {
  afterwards.set(documentId, next);
  if (isAgain || next.isKept) given.delete(documentId);
  location.hash = `#/receipt/${documentId}`;
}
