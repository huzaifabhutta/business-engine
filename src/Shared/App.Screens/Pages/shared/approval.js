// Some changes need a reason and somebody who may do them, who types their PIN on the device of the person that asks. They are signed in
// for this one change and never sees another page.

import * as api from "./api.js";
import { action, field, h, openSheet, say } from "./dom.js";
import { explain, t } from "./words.js";

// Managers first, and owners last, because they are not always in the building.
const rank = ({ role }) => role === "Manager" ? 0 : role === "Owner" ? 2 : 1;

export const needsApproval = error => ["permission.missing", "order.reason-missing", "return.reason-missing"].includes(error.code);

// "needs" is the permission. "work" gets a way to send and the reason. It may be called again if the first try failed. "words" are the keys of the texts.
export function askForApproval({ staff, needs, words, work, onProblem, givenReason = "", isDanger = true }) {
  const helpers = staff.filter(person => api.may(needs, person)).sort((a, b) => rank(a) - rank(b));
  const needsPin = !api.may(needs);
  const reason = h("input", { required: true, maxlength: 200, value: givenReason, autocomplete: "off" });
  const who = h("select", {}, helpers.map(one => h("option", { value: one.userId }, one.name)));
  const pin = h("input", { type: "password", inputmode: "numeric", required: true, maxlength: 8, autocomplete: "off", dir: "ltr" });

  openSheet(t(words.title), close => h("form", { onsubmit: action(async () => {
    if (!needsPin) {
      await work(api.send, reason.value.trim());
    } else {
      const result = await api.withHelpOf(who.value, pin.value, send => work(send, reason.value.trim())).finally(() => { pin.value = ""; });
      if (result.status !== "SignedIn") {
        pin.focus();
        return say(t(result.status === "Locked" ? "approval-locked" : "sign-in.wrong"), "bad");
      }
    }
    close();
  }, error => {
    if (error instanceof api.NoConnection || needsApproval(error)) return say(explain(error), "bad");
    document.querySelector("dialog[open]")?.close();
    onProblem(error);
  }) },
  h("p", {}, t(words.explain)), field(t(words.why), reason),
  needsPin && h("div", { class: "pair" }, field(t("column.Approver"), who), field(t("sign-in.pin"), pin)),
  h("button", { class: isDanger ? "danger" : "main" }, t(words.go))));
}
