// Who else can look at the business over the internet: other owners, and support for one day.

import * as api from "../../shared/api.js";
import { action, h, openSheet, say, show } from "../../shared/dom.js";
import { dateAndTime } from "../../shared/parts.js";
import { explain, t } from "../../shared/words.js";

const problem = error => say(explain(error), "bad");

export function accessPage(site) {
  return {
    name: "access",
    title: "access",
    open(page) {
      const support = h("div", { class: "facts" });
      show(page,
        h("section", {}, h("h1", {}, t("access.owners")), h("div", { class: "rows" }, site.staff.filter(s => s.role === "Owner").map(ownerRow)), h("p", { class: "hint" }, t("access.owners-hint"))),
        h("section", {}, h("h1", {}, t("support")), h("p", {}, t("support.explain")), support));
      read().catch(problem);
      return { update: read };

      async function read() {
        const info = await api.ask("ReadSupport");
        show(support,
          info.allowedUntil
            ? [h("p", { class: "warning" }, t("support.allowed"), " ", h("bdi", {}, dateAndTime(info.allowedUntil))),
              h("button", { type: "button", class: "danger", onclick: action(async () => { await api.send("EndSupport", {}); await read(); say(t("support.ended")); }, problem) }, t("support.end"))]
            : h("button", { type: "button", onclick: action(allow, problem) }, t("support.allow")),
          info.visits.length > 0 && [h("h2", {}, t("support.visits")), h("div", { class: "rows" }, info.visits.map(v =>
            h("div", { class: "row" }, h("div", {}, h("strong", {}, v.visitor), h("small", {}, h("bdi", {}, dateAndTime(v.startedAt)))), h("bdi", {}, v.reason))))]);
      }

      async function allow() {
        const { code } = await api.send("AllowSupport", {});
        openSheet(t("support"), () => [h("p", {}, t("support.read-out")), h("p", { class: "support-code" }, code), h("p", { class: "hint" }, t("support.once"))]);
        await read();
      }
    },
  };
}

function ownerRow(user) {
  const isMe = user.userId === api.person().userId;
  return h("div", { class: "row" }, h("strong", {}, user.name),
    isMe ? h("span", {}, t("access.you")) : h("button", { type: "button", onclick: action(() => invite(user), problem) }, t("access.invite")));
}

async function invite(user) {
  const { link, endsAt } = await api.send("InviteOwner", { userId: user.userId });
  const address = h("input", { readonly: true, value: location.origin + link, dir: "ltr", "aria-label": t("access.link") });
  openSheet(user.name, () => [h("p", {}, t("access.send")), address,
    h("button", { type: "button", class: "main", onclick: action(async () => {
      address.select();
      await navigator.clipboard.writeText(address.value);
      say(t("access.copied"));
    }, problem) }, t("access.copy")),
    h("p", { class: "hint" }, t("access.ends"), " ", h("bdi", {}, dateAndTime(endsAt)))]);
}
