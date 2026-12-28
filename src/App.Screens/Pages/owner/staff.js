// Who works at the site, and as what. A PIN is only set there, so that nobody can open the counter from far away.

import * as api from "../api.js";
import { action, field, h, openSheet, say, show } from "../dom.js";
import { explain, t } from "../words.js";

const problem = error => say(explain(error), "bad");
const roles = ["Operator", "Manager", "Owner"];

export function staffPage(site, whenChanged) {
  const saved = close => {
    close();
    say(t("staff.saved"));
    whenChanged();
  };

  return {
    name: "staff",
    title: "staff",
    open(page) {
      show(page,
        h("div", { class: "actions" }, h("button", { type: "button", class: "main", onclick: () => edit(null) }, t("staff.new"))),
        h("section", {}, h("div", { class: "rows" }, site.staff.map(user => h("button", { type: "button", class: "row", onclick: () => edit(user) },
          h("strong", {}, user.name), h("span", {}, t(`role.${user.role}`))))),
        h("p", { class: "hint" }, t("staff.pin-at-site"))));
    },
  };

  function edit(user) {
    const name = h("input", { required: true, maxlength: 40, value: user?.name ?? "", autocomplete: "off" });
    const userId = user?.userId ?? api.newId();
    const isMe = userId === api.person().userId;
    const role = roles.map(r => ({ value: r, input: h("input", { type: "radio", name: "role", value: r, checked: r === (user?.role ?? "Operator"), disabled: isMe }) }));
    openSheet(user?.name ?? t("staff.new"), close => [
      h("form", { onsubmit: action(async () => {
        await api.send("SaveStaffMember", { userId, name: name.value.trim(), role: role.find(r => r.input.checked).value });
        saved(close);
      }, problem) }, field(t("name"), name),
      h("fieldset", {}, h("legend", {}, t("staff.role")), h("div", { class: "segments" }, role.map(r => h("label", {}, r.input, h("span", {}, t(`role.${r.value}`)))))),
      h("button", { class: "main" }, t("save"))),
      user && !isMe && h("button", { type: "button", class: "danger", onclick: () => { close(); remove(user); } }, t("staff.remove")),
    ]);
  }

  function remove(user) {
    openSheet(user.name, close => h("form", { onsubmit: action(async () => {
      await api.send("RemoveStaffMember", { userId: user.userId });
      saved(close);
    }, problem) }, h("p", {}, t("staff.remove-sure")), h("button", { class: "danger" }, t("staff.remove"))));
  }
}
