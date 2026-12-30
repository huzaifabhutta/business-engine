// Some changes need a reason and a manager, who types their PIN on the device of the person that asks. The manager is signed in
// for this one change and never sees another page.

import * as api from "./api.js";
import { action, field, h, openSheet, say } from "./dom.js";
import { explain, t } from "./words.js";

export const isManager = person => person.role === "Manager" || person.role === "Owner";
export const needsApproval = error => ["permission.missing", "order.reason-missing", "return.reason-missing"].includes(error.code);

// "work" gets a way to send and the reason. It may be called again if the first try failed. "words" are the keys of the texts.
export function askForApproval({ staff, words, work, onProblem, givenReason = "", isDanger = true }) {
  // Managers first, because they are in the building more often than the owner.
  const managers = staff.filter(isManager).sort((a, b) => a.role.localeCompare(b.role));
  const needsPin = !isManager(api.person());
  const reason = h("input", { required: true, maxlength: 200, value: givenReason, autocomplete: "off" });
  const who = h("select", {}, managers.map(m => h("option", { value: m.userId }, m.name)));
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
  needsPin && h("div", { class: "pair" }, field(t("role.Manager"), who), field(t("sign-in.pin"), pin)),
  h("button", { class: isDanger ? "danger" : "main" }, t(words.go))));
}
