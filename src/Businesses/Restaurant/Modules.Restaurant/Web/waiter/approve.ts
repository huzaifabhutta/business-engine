import { askForApproval, needsApproval } from "@pages/shared/approval.js";
import type { send } from "@screens/shared/engine";
import { say } from "@screens/shared/messages";
import { data, readOrders } from "../../Pages/data.js";
import { dropDraft, save } from "../../Pages/draft.js";
import { t } from "../connection";
import { type Draft, goHome, sayOrderProblem, siteNow } from "./order";

/** Sends as another person who approves it, or as this one. */
type Send = typeof send;
type Work = (send?: Send, reason?: string) => Promise<void>;

/** What a kitchen has already started is only taken away with a reason and a manager. */
async function withApproval(draft: Draft, work: Work, givenReason?: string): Promise<void> {
  try { await work(undefined, givenReason); } catch (problem) {
    if (!needsApproval(problem)) throw problem;
    askForApproval({
      staff: siteNow().staff, needs: "orders.cancel-started", work, givenReason, onProblem: (error: unknown) => sayOrderProblem(draft, error),
      words: { title: "approval", explain: "approval-explain", why: "approval-why", go: "approval-go" },
    });
  }
}

/** Once there is a kitchen or a bar, saving an order also tells them. */
export const isSent = (): boolean => (data.places as { isActive: boolean }[]).some(place => place.isActive);

/** Saves what was typed. "whenSaved" also runs if a manager had to approve it first. */
export const saveOrder = (draft: Draft, whenSaved: () => void): Promise<void> => withApproval(draft, async (send, reason) => {
  const isMerged = await (save as (draft: Draft, send?: Send, reason?: string) => Promise<boolean>)(draft, send, reason);
  say(t(isMerged ? "order-merged" : isSent() ? "order-sent" : "order-saved"));
  whenSaved();
}).catch(problem => sayOrderProblem(draft, problem));

export const cancelOrder = (draft: Draft, reason: string, send: Send): Promise<void> => withApproval(draft, async (sendAs = send, why = reason) => {
  draft.isLeaving = true;
  try {
    await sendAs("ChangeFulfilment", { orderId: draft.orderId, status: "Cancelled", cashHolderId: null, reason: why });
  } catch (problem) { draft.isLeaving = false; throw problem; }
  await readOrders();
  goHome();
  dropDraft(draft);
  say(t("order-cancelled"));
}, reason);
