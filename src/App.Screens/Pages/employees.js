// Who works here, and as what. The same page on site and online. PINs are only set on site, so that nobody can open a till from far away.

import * as api from "./api.js";
import { action, field, h, openSheet, say, show } from "./dom.js";
import { avatar } from "./parts.js";
import { explain, t } from "./words.js";

const problem = error => say(explain(error), "bad");
const roles = ["Operator", "Manager", "Owner"];

/** "isOnSite" adds the PINs. "whenChanged" reads the new list. */
export function employeesPage(site, { isOnSite, whenChanged }) {
  let render = () => {};
  let isManagedOnline = false;
  return {
    name: "staff",
    title: "staff",
    roles: ["Owner"],
    open(page) {
      const update = async () => {
        // Changes made here would be refused then, so the buttons are not shown at all.
        isManagedOnline = isOnSite && (await api.ask("ReadSiteProfile")).isManagedOnline;
        render();
      };
      render = () => show(page,
        !isManagedOnline && h("div", { class: "actions" }, h("button", { type: "button", class: "main", onclick: () => edit(null) }, t("staff.new"))),
        isManagedOnline && h("p", { class: "hint" }, t("refused:settings.managed-in-cloud")),
        h("section", {}, h("h1", {}, t("staff")), h("div", { class: "rows" }, site.staff.map(user => row(user, !isManagedOnline)))),
        !isOnSite && h("p", { class: "hint" }, t("staff.pin-at-site")));
      update().catch(problem);
      return { update: type => type === null || type === "settings.applied" ? update() : null };
    },
  };

  function row(user, canEdit) {
    return h("div", { class: "row employee" },
      h("div", { class: "person" }, avatar(user.name), h("div", {}, h("strong", {}, h("bdi", {}, user.name)), h("small", {}, t(`role.${user.role}`)))),
      h("div", { class: "choices" }, isOnSite && h("button", { type: "button", "aria-label": `${t("staff.new-pin")}: ${user.name}`, onclick: () => choosePin(user) }, t("staff.new-pin")),
      canEdit && h("button", { type: "button", "aria-label": `${t("edit")}: ${user.name}`, onclick: () => edit(user) }, t("edit"))));
  }

  async function done(close, words) {
    close();
    say(t(words));
    await whenChanged();
    render();
  }

  function edit(user) {
    const name = h("input", { required: true, maxlength: 40, value: user?.name ?? "", autocomplete: "off", dir: "auto" });
    const pin = !user && isOnSite ? pinInput() : null;
    const userId = user?.userId ?? api.newId();
    const isMe = userId === api.person().userId;
    const role = roles.map(r => ({ value: r, input: h("input", { type: "radio", name: "role", value: r, checked: r === (user?.role ?? "Operator"), disabled: isMe }) }));
    openSheet(user?.name ?? t("staff.new"), close => [
      h("form", { onsubmit: action(async () => {
        await api.send("SaveStaffMember", { userId, name: name.value.trim(), role: role.find(r => r.input.checked).value });
        // If only the PIN is refused, the person is there already. Saving again then only repeats what is the same.
        if (pin) await api.send("SetPin", { userId, pin: pin.value });
        await done(close, isOnSite ? "saved" : "staff.saved");
      }, problem) }, field(t("name"), name),
      h("fieldset", {}, h("legend", {}, t("staff.role")), h("div", { class: "segments" }, role.map(r => h("label", {}, r.input, h("span", {}, t(`role.${r.value}`), h("small", {}, t(`role.${r.value}.explain`))))))),
      pin && field(t("sign-in.pin"), pin, t("staff.pin-hint")),
      h("button", { class: "main" }, t("save"))),
      user && !isMe && h("button", { type: "button", class: "danger", onclick: () => { close(); remove(user); } }, t("staff.remove")),
    ]);
  }

  function choosePin(user) {
    const pin = pinInput();
    openSheet(user.name, close => h("form", { onsubmit: action(async () => {
      await api.send("SetPin", { userId: user.userId, pin: pin.value });
      close();
      say(t("saved"));
    }, problem) }, field(t("staff.new-pin"), pin, t("staff.pin-hint")), h("button", { class: "main" }, t("save"))));
  }

  function remove(user) {
    openSheet(user.name, close => h("form", { onsubmit: action(async () => {
      await api.send("RemoveStaffMember", { userId: user.userId });
      await done(close, isOnSite ? "saved" : "staff.saved");
    }, problem) }, h("p", {}, t("staff.remove-sure")), h("button", { class: "danger" }, t("staff.remove"))));
  }
}

const pinInput = () => h("input", { required: true, inputmode: "numeric", pattern: "[0-9]{4,8}", maxlength: 8, autocomplete: "off", dir: "ltr" });
