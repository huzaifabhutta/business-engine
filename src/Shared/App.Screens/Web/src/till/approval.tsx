// Some changes need a reason and somebody who may do them, who types their PIN on the device of the person that asks. They are signed in
// for this one change and never sees another page.

import { useRef } from "react";
import * as api from "../../../Pages/shared/api.js";
import { openOver } from "../frame/openOver";
import { codeOf, may, type Person, type send } from "../shared/engine";
import { Field, Form, SendButton } from "../shared/Form";
import { say, sayProblem } from "../shared/messages";
import { Sheet } from "../shared/Sheet";
import { t } from "../shared/words";
import { type Asked, OwnerQuestion } from "./OwnerQuestion";

/** Sends as somebody else, or as the person who is signed in. */
export type Send = typeof send;

export interface Approval {
  staff: Person[];

  /** The permission that the change needs. */
  needs: string;
  words: { title: string; explain: string; why: string; go: string };

  /** It may run again if the first try failed. */
  work: (send: Send, reason: string) => Promise<unknown>;
  onProblem?: (problem: unknown) => void;
  givenReason?: string;
  isDanger?: boolean;

  /** What an owner somewhere else can be asked instead, and what happens after they allowed it. */
  afar?: { asked: Asked; whenApproved: () => Promise<unknown> } | null;
}

const codes = ["permission.missing", "order.reason-missing", "return.reason-missing"];
export const needsApproval = (problem: unknown): boolean => codes.includes(codeOf(problem) ?? "");

export const askForApproval = (approval: Approval): void => openOver(close => <ApprovalSheet {...approval} onClose={close} />);

// Managers first, and owners last, because they are not always in the building.
const rank = ({ role }: Person): number => role === "Manager" ? 0 : role === "Owner" ? 2 : 1;

function ApprovalSheet({ staff, needs, words, work, onProblem = sayProblem, givenReason, isDanger = true, afar, onClose }: Approval & { onClose: () => void }) {
  const pin = useRef<HTMLInputElement>(null);
  const why = useRef<HTMLInputElement>(null);
  const needsPin = !may(needs);
  const helpers = staff.filter(person => api.may(needs, person)).sort((one, two) => rank(one) - rank(two));
  const approve = async (who: string, typed: string, reason: string): Promise<boolean> => {
    if (!needsPin) { await work(api.send, reason); return true; }
    const result = await api.withHelpOf(who, typed, (sendAs: Send) => work(sendAs, reason)).finally(() => { if (pin.current) pin.current.value = ""; });
    if (result.status === "SignedIn") return true;
    pin.current?.focus();
    say(t(result.status === "Locked" ? "approval-locked" : "sign-in.wrong"), "bad");
    return false;
  };
  return (
    <Sheet title={words.title} onClose={onClose}>
      <Form onSend={async values => { if (await approve(values.text("who"), values.exact("pin"), values.text("reason"))) onClose(); }} onProblem={problem => {
        if (problem instanceof api.NoConnection || needsApproval(problem)) { sayProblem(problem); return; }
        onClose();
        onProblem(problem);
      }}>
        <p>{words.explain}</p>
        <Field label={words.why}><input ref={why} name="reason" required maxLength={200} defaultValue={givenReason} autoComplete="off" /></Field>
        {needsPin && (
          <div className="pair">
            <Field label={t("column.Approver")}><select name="who">{helpers.map(one => <option key={one.userId} value={one.userId}>{one.name}</option>)}</select></Field>
            <Field label={t("sign-in.pin")}><input ref={pin} name="pin" type="password" inputMode="numeric" required maxLength={8} autoComplete="off" dir="ltr" /></Field>
          </div>
        )}
        <SendButton className={isDanger ? "danger" : "main"}>{words.go}</SendButton>
        {needsPin && afar && (
          <OwnerQuestion asked={afar.asked} readReason={() => why.current?.reportValidity() ? why.current.value.trim() : null}
            whenApproved={async () => { onClose(); await afar.whenApproved(); }} />
        )}
      </Form>
    </Sheet>
  );
}
