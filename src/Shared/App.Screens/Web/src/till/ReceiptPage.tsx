// A receipt on the screen, and on paper: from the printer of this device, or else from the browser. Each time it is given out is
// counted by the engine, so a second one says that it is a copy.

import { useCallback, useEffect, useRef, useState } from "react";
import { flushSync } from "react-dom";
import { rupees } from "../../../Pages/shared/amounts.js";
import { ownPrinter } from "../../../Pages/shared/printers.js";
import { type Answer, ask, send } from "../shared/engine";
import { useChanges } from "../shared/changes";
import { ActionButton } from "../shared/Form";
import { sayProblem } from "../shared/messages";
import { t, type Word } from "../shared/words";
import { Paper, type Receipt } from "./Paper";
import { readPicture } from "./receipt-picture";
import { afterwardsOf, givenOut, giveOut, type Given } from "./receipt";

type TaxResult = Answer<"ReadTaxResult">;

/** How a receipt gets here. The cloud gives out only copies, so there is no tax number to wait for and no printer. */
export interface Source {
  take: (documentId: string) => Promise<Receipt>;
  readTax: ((documentId: string) => Promise<TaxResult>) | null;
  hasPrinter: () => Promise<boolean>;
}

export const atTheSite: Source = {
  take: documentId => send("IssueReceipt", { documentId, medium: "Paper" }),
  readTax: documentId => ask("ReadTaxResult", { documentId }),
  hasPrinter: async () => Boolean(await ownPrinter()),
};

const pause = (time: number) => new Promise<null>(goOn => { setTimeout(goOn, time, null); });

// The tax authority usually answers within a second. Nobody at the counter waits longer than 5 seconds for it,
// with a second of them left for a slow computer to save the sale and draw the receipt, and hardly at all
// when it is already known why there is no answer.
async function waitForTax(readTax: () => Promise<TaxResult>, isOpen: () => boolean): Promise<void> {
  const start = Date.now();
  const left = () => Math.max(0, patience - (Date.now() - start));
  let patience = 4000;
  while (isOpen() && left() > 0) {
    const result = await Promise.race([readTax().catch(() => null), pause(left())]);
    if (result?.status !== "Pending") return;
    if (result.message) patience = 1000;
    await pause(Math.min(200, left()));
  }
}

async function issue(documentId: string, { take, hasPrinter }: Source): Promise<Given<Receipt>> {
  const comesByItself = await hasPrinter().catch(() => false);
  const [receipt, logo] = await Promise.all([take(documentId), ask("ReadReceiptDesign").then(design => readPicture(design.logo), () => null)]);
  const one = { receipt, logo, isPrinted: comesByItself, comesByItself };
  giveOut(documentId, one);
  return one;
}

export function ReceiptPage({ documentId, start, source }: { documentId: string; start: string; source: Source }) {
  const { amount = 0, amountTitle = "pay.change", next, home, isKept } = afterwardsOf(documentId);
  const [shown, setShown] = useState<Receipt | null>(null);
  const [note, setNote] = useState<Word | null>(isKept ? "receipt.kept" : "receipt.waiting");
  const isOpen = useRef(true);
  const first = useRef<Promise<void>>(Promise.resolve());

  // The number came after the receipt appeared. As long as it is not on paper, it is still the same receipt.
  const addNumber = useCallback(async () => {
    const one = givenOut<Receipt>(documentId);
    if (!source.readTax || !one || one.isPrinted || one.receipt.taxResult.taxNumber) return;
    const taxResult = await source.readTax(documentId);
    if (!isOpen.current || one.isPrinted || givenOut(documentId) !== one) return;
    one.receipt = { ...one.receipt, taxResult };
    setShown(one.receipt);
  }, [documentId, source]);
  useChanges(change => change === null || change === "tax.result" ? addNumber() : null);

  useEffect(() => {
    isOpen.current = true;
    first.current = showFirst().catch(problem => {
      if (!isOpen.current) return;
      setNote("receipt.missing");
      sayProblem(problem);
    });
    return () => { isOpen.current = false; };

    async function showFirst() {
      const before = givenOut<Receipt>(documentId);
      if (before) { setShown(before.receipt); await addNumber(); return; }
      if (isKept) return;
      if (source.readTax) await waitForTax(() => source.readTax!(documentId), () => isOpen.current);
      if (!isOpen.current) return;
      const { receipt } = givenOut<Receipt>(documentId) ?? await issue(documentId, source);
      if (isOpen.current) setShown(receipt);
    }
  }, [documentId, source, isKept, addNumber]);

  const print = async () => {
    await first.current;
    const before = givenOut<Receipt>(documentId);
    const one = before && !before.isPrinted ? before : await issue(documentId, source);

    // It must be on the page before the browser prints that.
    flushSync(() => setShown(one.receipt));
    if (one.comesByItself) return;
    one.isPrinted = true;
    window.print();
  };
  return (
    <>
      <section className="receipt-side">
        {amount > 0 && <p className="change"><span>{t(amountTitle)}</span><strong>{rupees(amount)}</strong></p>}
        <ActionButton run={print}>{t("receipt.print")}</ActionButton>
        {next && <button type="button" className="main" onClick={() => { location.hash = next.hash; }}>{next.title}</button>}
        <button type="button" className={next ? undefined : "main"} onClick={() => { location.hash = `#/${home ?? start}`; }}>{t("receipt.done")}</button>
      </section>
      <div>{shown ? <Paper receipt={shown} logo={givenOut(documentId)?.logo ?? null} /> : note && <p className="empty">{t(note)}</p>}</div>
    </>
  );
}
