import { openOver } from "@screens/frame/openOver";
import { Field, Form, SendButton } from "@screens/shared/Form";
import { Sheet } from "@screens/shared/Sheet";
import { t } from "../connection";
import { cancelOrder } from "./approve";
import type { Draft } from "./order";

/**
 * Asks why an order is cancelled. It lies over the page and is no part of it: if the answer gets lost, the page of the order can close,
 * and whoever asked must still be able to press again.
 */
export const openCancel = (draft: Draft, leave?: () => void): void => openOver(close => (
  <Sheet title={t("cancel-order")} onClose={close}>
    <Form onSend={async values => { await cancelOrder(draft, values.text("reason"), leave); close(); }}>
      <Field label={t("cancel-why")}><input name="reason" required maxLength={200} autoComplete="off" autoFocus /></Field>
      <SendButton className="danger">{t("cancel-order")}</SendButton>
    </Form>
  </Sheet>
));
