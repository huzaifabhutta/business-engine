// The pages of the counter, for every application that has them. Each one is only loaded for whoever opens it.

import type { Business, Page } from "../frame/pages";
import type { Site } from "../shared/engine";
import { afterwardsOf } from "./receipt";
import type { Source } from "./ReceiptPage";
import type { SalesOptions } from "./SalesPage";

export const salesPage = (site: Site, options: SalesOptions = {}): Page => ({
  name: "bills", title: "bills",
  load: async () => { const { SalesPage } = await import("./SalesPage"); return { name: "bills", content: () => <SalesPage site={site} {...options} /> }; },
});

/** "start" is the page to go back to if nothing else was said. */
export const receiptPage = (start: string | null, source?: Source): Page => ({
  name: "receipt",
  tabOf: ([documentId = ""]) => (afterwardsOf(documentId).home ?? start ?? "").split("/")[0]!,
  load: async () => {
    const { atTheSite, ReceiptPage } = await import("./ReceiptPage");
    return { name: "receipt", content: ([documentId = ""]) => <ReceiptPage documentId={documentId} start={start ?? ""} source={source ?? atTheSite} /> };
  },
});

export const cashPage = ({ payAt = null }: Business): Page => ({
  name: "cash", title: "cash",
  load: async () => { const { CashPage } = await import("./CashPage"); return { name: "cash", content: () => <CashPage payAt={payAt} /> }; },
});
