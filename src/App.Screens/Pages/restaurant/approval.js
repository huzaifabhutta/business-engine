// What the kitchen has already started is only taken away with a reason. A waiter also needs a manager, who types their PIN on
// the waiter's tablet. The manager is signed in for this one change and never sees another page.

import * as api from "../api.js";
import { action, field, h, openSheet, say } from "../dom.js";
import { explain, t } from "../words.js";
import { data } from "./data.js";

const isManager = person => person.role === "Manager" || person.role === "Owner";
export const needsApproval = error => error.code === "permission.missing" || error.code === "order.reason-missing";

// "work" gets a way to send and the reason. It may be called again if the first try failed.
export function askForApproval(work, onProblem, givenReason = "") {
  // Managers first, because they are in the building more often than the owner.
  const managers = data.site.staff.filter(isManager).sort((a, b) => a.role.localeCompare(b.role));
  const needsPin = !isManager(api.person());
  const reason = h("input", { required: true, maxlength: 200, value: givenReason, autocomplete: "off" });
  const who = h("select", {}, managers.map(m => h("option", { value: m.userId }, m.name)));
  const pin = h("input", { type: "password", inputmode: "numeric", required: true, maxlength: 8, autocomplete: "off", dir: "ltr" });

  openSheet(t("approval"), close => h("form", { onsubmit: action(async () => {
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
  h("p", {}, t("approval-explain")), field(t("approval-why"), reason),
  needsPin && h("div", { class: "pair" }, field(t("role.Manager"), who), field(t("sign-in.pin"), pin)),
  h("button", { class: "danger" }, t("approval-go"))));
}
