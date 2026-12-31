import { askForApproval, needsApproval, type Send } from "@screens/till/approval";
import { send } from "@screens/shared/engine";
import { say } from "@screens/shared/messages";
import { data, readOrders } from "../../Pages/data.js";
import { dropDraft, save } from "../../Pages/draft.js";
import { t } from "../connection";
import { type Draft, goHome, sayOrderProblem, siteNow } from "./order";

type Work = (send?: Send, reason?: string) => Promise<void>;

/** What a kitchen has already started is only taken away with a reason and a manager. */
async function withApproval(draft: Draft, work: Work, leave: () => void, givenReason?: string): Promise<void> {
  try { await work(undefined, givenReason); } catch (problem) {
    if (!needsApproval(problem)) throw problem;
    askForApproval({
      staff: siteNow().staff, needs: "orders.cancel-started", work, givenReason, onProblem: error => sayOrderProblem(draft, error, leave),
      words: { title: t("approval"), explain: t("approval-explain"), why: t("approval-why"), go: t("approval-go") },
    });
  }
}

/** Once there is a kitchen or a bar, saving an order also tells them. */
export const isSent = (): boolean => (data.places as { isActive: boolean }[]).some(place => place.isActive);

/** Saves what was typed. "whenSaved" also runs if a manager had to approve it first. */
export const saveOrder = (draft: Draft, whenSaved: () => void, leave = goHome): Promise<void> => withApproval(draft, async (send, reason) => {
  const isMerged = await (save as (draft: Draft, send?: Send, reason?: string) => Promise<boolean>)(draft, send, reason);
  say(t(isMerged ? "order-merged" : isSent() ? "order-sent" : "order-saved"));
  whenSaved();
}, leave).catch(problem => sayOrderProblem(draft, problem, leave));

export const cancelOrder = (draft: Draft, reason: string, leave = goHome): Promise<void> => withApproval(draft, async (sendAs = send, why = reason) => {
  draft.isLeaving = true;
  try {
    await sendAs("ChangeFulfilment", { orderId: draft.orderId, status: "Cancelled", cashHolderId: null, reason: why });
  } catch (problem) { draft.isLeaving = false; throw problem; }
  await readOrders();
  leave();
  dropDraft(draft);
  say(t("order-cancelled"));
}, leave, reason);
